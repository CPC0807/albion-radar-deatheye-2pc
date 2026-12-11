using System;
using VRise.Protocol;
using VRise.Radar.Packets.Photon;
using VRise.Network;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;

namespace VRise.Radar.Packets.Handlers
{
    // opChangeCluster, Operation code 41 (cross-checked against albiondata-client's
    // client/operations.go) — a BaseOperation, handled here as a Response.
    //
    // What this does and doesn't fire for (learned the hard way over a long live-capture
    // session, cross-checked against github.com/Nouuu/Albion-Online-OpenRadar's own
    // Protocol18 test fixtures):
    //  - Portal / travel-point transitions (a real reconnect to a new zone server) DO
    //    fire this Response with the new cluster id at key 0 — matches OpenRadar's
    //    documented "Real code 41 (ChangeCluster): ... [0] as a string field containing
    //    the new mapId". We only ever observed it once, at character spawn, but that's
    //    consistent with not having live-tested an actual portal transition.
    //  - Ordinary open-world walking between adjacent zones (same Photon session, no
    //    reconnect) does NOT fire this — confirmed extensively. Requests carrying this
    //    same opcode(41) turned out to be an unrelated thing entirely: proximity to a
    //    hideout/tunnel entrance, with garbage-for-our-purposes ids. That Request-side
    //    handler was removed; see JoinResponseOperationHandler (opJoin/2, authoritative,
    //    aligned with OpenRadar's EventRouter.js) and ClientPerformanceStatsRequestHandler
    //    (opClientPerformanceStats/299, non-authoritative fallback) for what actually tracks
    //    the player's cluster during ordinary zone-to-zone movement — see CLUSTER_TRACKING.md.
    public class ChangeClusterEvent : BaseOperation
    {
        byte[] offsets = Init.PacketOffsets.ChangeCluster;

        public ChangeClusterEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            // Response shape (the only one this class handles — see the class comment):
            // LocationId string sits at key 0 directly, e.g. (0:String, 255:Int2, 253:Short).
            // key 1 is checked as a secondary fallback purely for robustness against a
            // future protocol shuffle; it isn't expected to hold anything for this opcode.
            LocationId = ExtractLocationId(parameters, offsets[0], offsets[1]);
            Type = parameters.ContainsKey(offsets[1]) ? parameters[offsets[1]] as string : "NULL";
            DynamicClusterData = parameters.ContainsKey(offsets[2]) && parameters[offsets[2]] is byte[]
                ? ReadClusterData(parameters[offsets[2]] as byte[])
                : null;

#if DEBUG
            Console.WriteLine($"[ChangeCluster] LocationId='{LocationId ?? "<null>"}' Type='{Type}' rawKey{offsets[0]}Type={(parameters.ContainsKey(offsets[0]) ? parameters[offsets[0]]?.GetType().Name ?? "null" : "<missing>")}");
#endif
        }

        // Protocol 18 may box the cluster id as string, numeric (Int16/Int32/Int64), or byte[].
        // Accept any of these, then fall back to the recursive ExtractLocation helper
        // (same pattern as JoinResponseOperation). Null-return keeps clusterList lookup
        // miss behavior intact at the handler layer.
        //
        // jsons/clusters.json keys its purely-numeric cluster ids as fixed 4-digit,
        // zero-padded strings (e.g. "0004", "0214" — 85 of the 438 numeric entries have
        // a leading zero). A bare int.ToString() on a numeric LocationId (e.g. 4) yields
        // "4", which never matches "0004" in clusterList — that mismatch is what made the
        // radar's map name show "Unknown" for every zone with a numeric id under 1000,
        // even though ChangeCluster itself was being received and parsed correctly.
        private static string ExtractLocationId(Dictionary<byte, object> parameters, byte key, byte secondaryKey)
        {
            // Plain-string check on both candidate keys first — this is the common case for
            // both the Request shape (string at key 1) and the Response shape (string at
            // key 0), and must win before any numeric fallback runs on the wrong key.
            if (parameters.TryGetValue(key, out var directValue) && directValue is string directString
                && !string.IsNullOrWhiteSpace(directString))
                return directString;

            if (parameters.TryGetValue(secondaryKey, out var secondaryValue) && secondaryValue is string secondaryString
                && !string.IsNullOrWhiteSpace(secondaryString))
                return secondaryString;

            if (parameters.TryGetValue(key, out var raw) && raw != null)
            {
                if (raw is string s && !string.IsNullOrWhiteSpace(s)) return s;
                if (raw is short i16) return i16.ToString("D4");
                if (raw is ushort u16) return u16.ToString("D4");
                if (raw is int i32) return i32.ToString("D4");
                if (raw is uint u32) return u32.ToString("D4");
                if (raw is long i64) return i64.ToString("D4");
                if (raw is ulong u64) return u64.ToString("D4");
                if (raw is byte b) return b.ToString("D4");
                if (raw is sbyte sb) return sb.ToString("D4");
                if (raw is byte[] bytes)
                {
                    try
                    {
                        var text = System.Text.Encoding.UTF8.GetString(bytes).Trim('\0', ' ');
                        if (!string.IsNullOrWhiteSpace(text)) return text;
                    }
                    catch { }
                }
            }

            var fallback = PhotonProtocolHelper.ExtractLocation(parameters, key);
            if (!string.IsNullOrEmpty(fallback)) return fallback;

            return null;
        }

        public string LocationId { get; }

        public string Type { get; }

        public DynamicClusterData DynamicClusterData { get; }


        private static DynamicClusterData ReadClusterData(byte[] data)
        {
            try
            {
                var clusterData = new DynamicClusterData();

                using var ms = new MemoryStream(data);
                using var reader = new BinaryReader(ms);

                clusterData.Type = reader.ReadByte();

                if (clusterData.Type == 1)
                {
                    clusterData.ClusterId = reader.ReadString();
                    clusterData.ClusterName = reader.ReadString();
                    clusterData.UnknownVector1 = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    clusterData.UnknownVector2 = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    reader.ReadBytes(0x2B); // unknown
                    clusterData.TemplateInstances = new List<TemplateInstance>();

                    for (int templateInstancesCount = reader.ReadInt32(), i = 0;
                         i < templateInstancesCount;
                         ++i)
                    {
                        var layers = new List<string>();

                        var templateInstanceId = reader.ReadString();
                        var templateName = reader.ReadString();
                        var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                        var rotation = reader.ReadSingle();
                        reader.ReadBytes(1); // unknown

                        for (int layersCount = reader.ReadInt32(), j = 0;
                             j < layersCount;
                             ++j)
                        {
                            layers.Add(reader.ReadString());
                        }

                        clusterData.TemplateInstances.Add(new TemplateInstance
                        {
                            TemplateInstanceId = templateInstanceId,
                            TemplateName = templateName,
                            Position = position,
                            Rotation = rotation,
                            Layers = layers
                        });
                    }

                    clusterData.ClusterName = reader.ReadString();
                    clusterData.ClusterType = reader.ReadString();
                    clusterData.Level = reader.ReadByte();
                    reader.ReadBytes(2); // unknown

                    clusterData.Exits = new List<DynamicExit>();
                    for (var i = 0; i < 2; ++i)
                    {
                        clusterData.Exits.Add(new DynamicExit
                        {
                            Str1 = reader.ReadString(),
                            Str2 = reader.ReadString(),
                            Str3 = reader.ReadString(),
                            Str4 = reader.ReadString()
                        });
                    }

                    return clusterData;
                }
            }
            catch (Exception)
            {
                Console.Error.WriteLine("Can't read cluster data");
            }

            return null;
        }
    }

    public class DynamicClusterData
    {
        public byte Type;
        public string ClusterId;
        public string LongClusterId;
        public Vector2 UnknownVector1;
        public Vector2 UnknownVector2;
        public List<TemplateInstance> TemplateInstances;
        public string ClusterName;
        public string ClusterType;
        public byte Level;
        public byte UnknownByte3;
        public List<DynamicExit> Exits;

        public bool HasNextFloor => Exits?.Count == 2 && !string.IsNullOrWhiteSpace(Exits[1].Str1);
    }

    public class DynamicExit
    {
        public string Str1;
        public string Str2;
        public string Str3;
        public string Str4;
    }

    public class TemplateInstance
    {
        public string TemplateInstanceId;
        public string TemplateName;
        public Vector3 Position;
        public float Rotation;
        public List<string> Layers;
    }
}