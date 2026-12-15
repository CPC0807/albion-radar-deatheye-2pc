using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Xml;
using VRise.Settings;

namespace VRise.Radar.GameObjects.PowerCores
{
    /// <summary>
    /// Alert state for power cores (Roads of Avalon, powercrystals.xml HIDEOUT_TUNNEL): plays the chime
    /// and keeps the banner text the radar overlay draws. Called from the packet thread, read by the
    /// overlay thread, so all state is behind one lock.
    /// </summary>
    public static class PowerCoreAlerts
    {
        /// <summary>The same key does not alert again within this window.</summary>
        public static readonly TimeSpan SameKeyWindow = TimeSpan.FromMinutes(10);

        /// <summary>No two chimes closer than this (486 and 487 for one core arrive together).</summary>
        public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(20);

        /// <summary>How long the banner stays on the radar.</summary>
        public static readonly TimeSpan BannerTime = TimeSpan.FromMinutes(3);

        private static readonly object sync = new object();
        private static readonly Dictionary<string, DateTime> lastByKey = new Dictionary<string, DateTime>();
        private static DateTime lastAlertUtc = DateTime.MinValue;
        private static DateTime bannerUntilUtc = DateTime.MinValue;
        private static DateTime bannerLocalTime;
        private static SoundPlayer player;
        private static string bannerRarity = "";
        private static string bannerHeadline = DefaultHeadline;
        private const string DefaultHeadline = "POWER CORE SPAWNED";
        private static List<string> carriableNames = new List<string>();

        /// <summary>
        /// carriables.xml indexes of the hideout power cores, which event 486 sends in [3]:
        /// HIDEOUT_OPENWORLD (black zone open world, 1) and HIDEOUT_TUNNEL (Roads of Avalon, 2) in the
        /// current dump. LoadCarriables reads them from the file.
        /// </summary>
        private static int[] coreTypes = { 1, 2 };

        /// <summary>True if a 486 [3] value is a hideout power core (open world or Avalon).</summary>
        public static bool IsPowerCore(int type) => Array.IndexOf(coreTypes, type) >= 0;

        /// <summary>Reads the carriable order from ao-bin-dumps/carriables.xml. Keeps the default on failure.</summary>
        public static void LoadCarriables(string path)
        {
            try
            {
                var doc = new XmlDocument();
                doc.Load(path);
                var names = new List<string>();
                foreach (XmlNode node in doc.DocumentElement.ChildNodes)
                {
                    if (node is XmlElement element && element.HasAttribute("uniquename"))
                        names.Add(element.GetAttribute("uniquename"));
                }

                var found = new List<int>();
                foreach (string name in new[] { "HIDEOUT_OPENWORLD", "HIDEOUT_TUNNEL" })
                {
                    int index = names.IndexOf(name);
                    if (index >= 0)
                        found.Add(index);
                }
                if (found.Count > 0)
                    coreTypes = found.ToArray();
                carriableNames = names;
            }
            catch (Exception e)
            {
                VRise.Tools.ParseErrorLogger.Log("PowerCoreAlerts.LoadCarriables", e);
            }
        }

        /// <summary>carriables.xml name for a 486 [3] value, for the log.</summary>
        public static string CarriableName(int type)
        {
            var names = carriableNames;
            return type >= 0 && type < names.Count ? $"{type} {names[type]}" : $"type {type}";
        }

        /// <summary>Rarity 0-3 as text for the banner.</summary>
        public static string RarityName(int rarity)
        {
            switch (rarity)
            {
                case 0: return "GREEN";
                case 1: return "BLUE";
                case 2: return "PURPLE";
                case 3: return "GOLD";
                default: return "";
            }
        }

        /// <summary>
        /// Decides whether an event with this key alerts now, and records it if so. Pure apart from
        /// the shared state, so it can be tested without sound or config.
        /// </summary>
        public static bool ShouldAlert(string key, DateTime nowUtc, int rarity = -1)
        {
            lock (sync)
            {
                if (lastByKey.TryGetValue(key, out DateTime last) && nowUtc - last < SameKeyWindow)
                    return false;
                lastByKey[key] = nowUtc;

                if (lastByKey.Count > 500)
                    lastByKey.Clear();

                if (nowUtc - lastAlertUtc < Cooldown)
                    return false;

                lastAlertUtc = nowUtc;
                bannerUntilUtc = nowUtc + BannerTime;
                bannerLocalTime = nowUtc.ToLocalTime();
                bannerRarity = RarityName(rarity);
                bannerHeadline = DefaultHeadline;
                return true;
            }
        }

        /// <summary>
        /// Alerts for a power core event unless disabled or already alerted for this key.
        /// headline replaces "POWER CORE SPAWNED" on the banner (e.g. a core seen on the map).
        /// </summary>
        public static void Notify(string key, int rarity = -1, string headline = null)
        {
            if (!ConfigHandler.Source.config.PowerCoreAlert)
                return;

            if (!ShouldAlert(key, DateTime.UtcNow, rarity))
                return;

            if (headline != null)
            {
                lock (sync)
                    bannerHeadline = headline;
            }

            PlayChime();
        }

        /// <summary>Plays the chime (asynchronous, does not block the caller).</summary>
        private static void PlayChime()
        {
            try
            {
                if (player == null)
                    player = new SoundPlayer(new MemoryStream(PowerCoreChime.Wav));
                player.Play(); // asynchronous, does not block the packet thread
            }
            catch (Exception e)
            {
                VRise.Tools.ParseErrorLogger.Log("PowerCoreAlerts.Play", e);
            }
        }

        /// <summary>Banner text while the banner is up, otherwise null.</summary>
        public static string BannerText(DateTime nowUtc)
        {
            lock (sync)
            {
                if (nowUtc >= bannerUntilUtc)
                    return null;
                return bannerRarity.Length > 0
                    ? $"{bannerRarity} {bannerHeadline}  {bannerLocalTime:HH:mm:ss}"
                    : $"{bannerHeadline}  {bannerLocalTime:HH:mm:ss}";
            }
        }

        public static void Reset()
        {
            lock (sync)
            {
                lastByKey.Clear();
                lastAlertUtc = DateTime.MinValue;
                bannerUntilUtc = DateTime.MinValue;
                bannerHeadline = DefaultHeadline;
            }
        }
    }
}
