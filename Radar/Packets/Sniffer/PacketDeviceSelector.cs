using VRise.Network;
using PacketDotNet;
using SharpPcap;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Windows;
using SharpPcap.LibPcap;
using VRise.Radar.Packets.Photon;
using VRise.Tools;

namespace VRise.Radar.Sniffer
{
    [Obfuscation(Feature = "mutation", Exclude = false)]
    public class PacketDeviceSelector
    {
        private readonly int gamePort;
        private PhotonParser photonParser;
        private readonly NetworkConfig networkConfig;

        // Devices currently capturing. Guarded by devicesLock (UI thread switches, capture threads read).
        private readonly List<ICaptureDevice> openDevices = new List<ICaptureDevice>();
        private readonly object devicesLock = new object();

        // Optional raw capture to a .pcap file (for replaying into PhotonParser later).
        private CaptureFileWriterDevice recorder;
        private readonly object recorderLock = new object();

        /// <summary>Set in the constructor so the settings page can reach the running sniffer.</summary>
        public static PacketDeviceSelector Instance { get; private set; }

        public PacketDeviceSelector(IPacketDispatcher dispatcher, NetworkConfig networkConfig)
        {
            this.networkConfig = networkConfig ?? new NetworkConfig();
            this.gamePort = this.networkConfig.GamePort;
            this.photonParser = new PhotonParser(dispatcher);
            Instance = this;
            // pcap_dump buffers: close the file on exit or the tail of a recording is lost.
            AppDomain.CurrentDomain.ProcessExit += (_, __) => StopRecording();

            Console.WriteLine("[PacketDeviceSelector] Using Protocol 18 PhotonParser");
        }

        public sealed class AdapterInfo
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public AdapterCategory Category { get; set; }
            public override string ToString() =>
                $"[{Category}] {(string.IsNullOrEmpty(Description) ? Name : Description)}";
        }

        /// <summary>Capture-capable adapters, most likely game adapter first (OpenRadar ranking).</summary>
        public static List<AdapterInfo> ListAdapters()
        {
            var list = CaptureDeviceList.Instance
                .OfType<ILiveDevice>()
                .Where(IsCandidate)
                .Select(d => new AdapterInfo
                {
                    Name = d.Name,
                    Description = d.Description,
                    Category = AdapterCategorizer.Categorize(d.Name, d.Description)
                });
            return AdapterCategorizer.Rank(list, a => a.Name, a => a.Description);
        }

        /// <summary>Name of the adapter being captured, or null when capturing on all of them.</summary>
        public string SelectedDeviceName => string.IsNullOrEmpty(networkConfig.CaptureDevice) ? null : networkConfig.CaptureDevice;

        private static bool IsCandidate(ILiveDevice device) =>
            device.MacAddress != null ||
            // capture loopback too
            ((device as LibPcapLiveDevice)?.Addresses?.Any(e => e.Addr.ipAddress?.Equals(IPAddress.Loopback) ?? false) ?? false);

        public void Start()
        {
            try
            {
                var devices = CaptureDeviceList.Instance;

                if (devices.Count <= 0)
                {
                    if (System.Globalization.CultureInfo.CurrentCulture.ToString() == "ru-RU")
                    {
                        MessageBox.Show("Ошибка! \nНету доступных адаптеров для прослушки!");
                        Environment.Exit(0);
                    }
                    else
                    {
                        MessageBox.Show("Error! \nThere are no listening adapters available!");
                        Environment.Exit(0);
                    }
                }

                foreach (var adapter in ListAdapters())
                    Console.WriteLine($"[PacketDeviceSelector] Adapter: {adapter} ({adapter.Name})");

                OpenDevices(SelectedDeviceName);
            }
            catch (Exception e)
            {
                ParseErrorLogger.Log("PacketDeviceSelector.Start", e);

                // Only a missing/broken Npcap means "install Npcap". Anything else (a bad
                // capture_device, an adapter that refuses promiscuous mode, ...) used to show the
                // same message and hide the real cause.
                if (!IsNpcapMissing(e))
                {
                    MessageBox.Show("Packet capture failed:\n" + e.GetType().Name + ": " + e.Message +
                                    "\n\nDetails were written to parse_errors.log.");
                    Environment.Exit(0);
                }

                if (System.Globalization.CultureInfo.CurrentCulture.ToString() == "ru-RU")
                {
                    MessageBox.Show("Установи NPCAP \nНе трогай галки при установке!");
                    Environment.Exit(0);
                }
                else
                {
                    MessageBox.Show("Install NPCAP \nDon't change the checkboxes!");
                    Environment.Exit(0);
                }
            }
        }

        private static bool IsNpcapMissing(Exception e)
        {
            for (var ex = e; ex != null; ex = ex.InnerException)
            {
                if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                    return true;
                if (ex is TypeInitializationException && ex.InnerException == null)
                    return true;
                if (ex.Message.IndexOf("wpcap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ex.Message.IndexOf("npcap", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Switches capture to one adapter (by pcap name), or to every candidate adapter when
        /// <paramref name="deviceName"/> is null/empty, without restarting the radar. The choice is
        /// saved to network_config.json. Returns false (and keeps the old capture) if the adapter
        /// is gone or cannot be opened.
        /// </summary>
        public bool SwitchDevice(string deviceName)
        {
            lock (devicesLock)
            {
                if (!string.IsNullOrEmpty(deviceName) &&
                    !CaptureDeviceList.Instance.OfType<ILiveDevice>().Any(d => d.Name == deviceName))
                    return false;

                CloseDevices();
                try
                {
                    OpenDevices(deviceName);
                }
                catch (Exception ex)
                {
                    ParseErrorLogger.Log("PacketDeviceSelector.SwitchDevice", ex);
                    CloseDevices();
                    OpenDevices(SelectedDeviceName); // back to the previous choice
                    return false;
                }

                networkConfig.CaptureDevice = deviceName ?? "";
                networkConfig.Save();
                return true;
            }
        }

        private void OpenDevices(string deviceName)
        {
            lock (devicesLock)
            {
                // Fresh list: CaptureDeviceList.Instance is cached; New() rescans (hot-plugged adapters).
                var devices = CaptureDeviceList.New().OfType<ILiveDevice>().Where(IsCandidate).ToList();
                var selected = string.IsNullOrEmpty(deviceName)
                    ? devices
                    : devices.Where(d => d.Name == deviceName).ToList();

                if (!string.IsNullOrEmpty(deviceName) && selected.Count == 0)
                {
                    ParseErrorLogger.LogWarning("PacketDeviceSelector",
                        $"configured capture_device '{deviceName}' not found; capturing on all adapters");
                    selected = devices;
                }

                foreach (var device in selected)
                    PacketEvent(device);

                Console.WriteLine($"[PacketDeviceSelector] Capturing on {openDevices.Count} adapter(s)" +
                                  (string.IsNullOrEmpty(deviceName) ? " (all)" : $" ({deviceName})"));
            }
        }

        private void CloseDevices()
        {
            lock (devicesLock)
            {
                foreach (var device in openDevices)
                {
                    try
                    {
                        device.OnPacketArrival -= Device_OnPacketArrival;
                        device.StopCapture();
                        device.Close();
                    }
                    catch (Exception ex)
                    {
                        ParseErrorLogger.Log("PacketDeviceSelector.CloseDevices", ex);
                    }
                }
                openDevices.Clear();
            }
        }

        private void PacketEvent(ICaptureDevice device)
        {
            if (!device.Started)
            {
                device.Open(new DeviceConfiguration()
                {
                    Mode = DeviceModes.DataTransferUdp | DeviceModes.Promiscuous | DeviceModes.MaxResponsiveness,
                    ReadTimeout = 5
                });

                device.Filter = $"udp and port {gamePort}";
                device.OnPacketArrival += Device_OnPacketArrival;
                device.StartCapture();
                openDevices.Add(device);
            }
        }

        public bool IsRecording
        {
            get { lock (recorderLock) return recorder != null; }
        }

        /// <summary>Starts writing every captured game packet to a .pcap file. Returns the path.</summary>
        public string StartRecording(string directory = "captures")
        {
            lock (recorderLock)
            {
                if (recorder != null) return recorder.Name;

                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, $"albion_{DateTime.Now:yyyyMMdd_HHmmss}.pcap");
                var writer = new CaptureFileWriterDevice(path);
                // Link type of the first open adapter (Ethernet for every Npcap adapter in practice).
                var link = openDevices.FirstOrDefault()?.LinkType ?? LinkLayers.Ethernet;
                writer.Open(new DeviceConfiguration { LinkLayerType = link });
                recorder = writer;
                Console.WriteLine($"[PacketDeviceSelector] Recording to {path}");
                return path;
            }
        }

        public void StopRecording()
        {
            lock (recorderLock)
            {
                if (recorder == null) return;
                try { recorder.Close(); }
                catch (Exception ex) { ParseErrorLogger.Log("PacketDeviceSelector.StopRecording", ex); }
                Console.WriteLine($"[PacketDeviceSelector] Recording stopped: {recorder.Name}");
                recorder = null;
            }
        }

        /// <summary>
        /// Feeds a recorded .pcap file through the same parser and handlers as live traffic.
        /// Returns the number of game packets replayed. Used by tests and for offline debugging.
        /// </summary>
        public static int Replay(string pcapPath, PhotonParser parser, int gamePort)
        {
            int count = 0;
            using (var reader = new CaptureFileReaderDevice(pcapPath))
            {
                reader.Open();
                reader.Filter = $"udp and port {gamePort}";
                while (reader.GetNextPacket(out PacketCapture capture) == GetPacketStatus.PacketRead)
                {
                    var raw = capture.GetPacket();
                    var udp = Packet.ParsePacket(raw.LinkLayerType, raw.Data).Extract<UdpPacket>();
                    if (udp?.PayloadData == null || udp.PayloadData.Length == 0) continue;
                    parser.ReceivePacket(udp.PayloadData);
                    count++;
                }
            }
            return count;
        }

        private void Device_OnPacketArrival(object sender, PacketCapture e)
        {
            try
            {
                var packet = Packet.ParsePacket(e.GetPacket().LinkLayerType, e.GetPacket().Data).Extract<UdpPacket>();

                if (packet != null && packet.PayloadData != null && packet.PayloadData.Length > 0)
                {
                    // Use our custom Protocol 18 PhotonParser instead of Albion.Network's Protocol 16 parser
                    if (recorder != null)
                    {
                        lock (recorderLock)
                            recorder?.Write(e.GetPacket());
                    }

                    photonParser.ReceivePacket(packet.PayloadData);
                    return;
                }
            }
            // Catch EVERYTHING. This callback runs on the libpcap capture thread;
            // any escaping exception terminates packet capture for the whole session.
            catch (Exception ex)
            {
                ParseErrorLogger.Log("PacketDeviceSelector.OnPacketArrival", ex);
            }
        }
    }
}
