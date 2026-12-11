using VRise.Network;
using System;
using System.Collections.Generic;
using System.Linq;

namespace VRise.Radar.Packets.Handlers
{
    // evPartyPlayerJoined (Event code 232 — per github.com/Nouuu/Albion-Online-OpenRadar's
    // internal/photon/eventcodes package). NOT yet live-capture-verified against this
    // project's own wire format the way NewCharacter/ChangeCluster/etc. were (see
    // CLUSTER_TRACKING.md for what that verification process looks like). The player Id is
    // assumed to sit at key 0, matching every other simple Id-carrying event already in
    // jsons/offsets.json (Mounted, HealthUpdateEvent, ChangeFlaggingFinished, ...), but this
    // dumps every key/type on the first packet — same pattern as NewCharacterEvent — so a
    // wrong guess is easy to spot and fix in jsons/offsets.json without touching code.
    public class PartyPlayerJoinedEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.PartyPlayerJoined;

        public PartyPlayerJoinedEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            if (!_dumpedOnce)
            {
                _dumpedOnce = true;
                Console.WriteLine("[PartyPlayerJoinedEvent] ===== FIRST packet received — dumping keys (verify jsons/offsets.json!) =====");
                foreach (var kvp in parameters.OrderBy(p => p.Key))
                {
                    string typeName = kvp.Value?.GetType().Name ?? "null";
                    string val = kvp.Value is Array arr ? $"Array[{arr.Length}]" : kvp.Value?.ToString() ?? "null";
                    if (val.Length > 40) val = val.Substring(0, 40) + "...";
                    Console.WriteLine($"[PartyPlayerJoinedEvent]   Key {kvp.Key}: {typeName} = {val}");
                }
                Console.WriteLine("[PartyPlayerJoinedEvent] ==============================================================================");
            }

            Id = parameters.TryGetValue(offsets[0], out var raw) && raw != null
                ? Convert.ToInt32(raw)
                : -1;
        }

        private static bool _dumpedOnce;

        public int Id { get; }
    }
}
