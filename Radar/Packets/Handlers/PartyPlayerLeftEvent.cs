using VRise.Network;
using System;
using System.Collections.Generic;
using System.Linq;

namespace VRise.Radar.Packets.Handlers
{
    // evPartyPlayerLeft (Event code 235 — per github.com/Nouuu/Albion-Online-OpenRadar's
    // internal/photon/eventcodes package). See PartyPlayerJoinedEvent for the same offset
    // caveat: key 0 is a best guess for the player Id pending live-capture verification,
    // with a first-packet key dump to make correcting it quick if needed.
    public class PartyPlayerLeftEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.PartyPlayerLeft;

        public PartyPlayerLeftEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            if (!_dumpedOnce)
            {
                _dumpedOnce = true;
                Console.WriteLine("[PartyPlayerLeftEvent] ===== FIRST packet received — dumping keys (verify jsons/offsets.json!) =====");
                foreach (var kvp in parameters.OrderBy(p => p.Key))
                {
                    string typeName = kvp.Value?.GetType().Name ?? "null";
                    string val = kvp.Value is Array arr ? $"Array[{arr.Length}]" : kvp.Value?.ToString() ?? "null";
                    if (val.Length > 40) val = val.Substring(0, 40) + "...";
                    Console.WriteLine($"[PartyPlayerLeftEvent]   Key {kvp.Key}: {typeName} = {val}");
                }
                Console.WriteLine("[PartyPlayerLeftEvent] =============================================================================");
            }

            Id = parameters.TryGetValue(offsets[0], out var raw) && raw != null
                ? Convert.ToInt32(raw)
                : -1;
        }

        private static bool _dumpedOnce;

        public int Id { get; }
    }
}
