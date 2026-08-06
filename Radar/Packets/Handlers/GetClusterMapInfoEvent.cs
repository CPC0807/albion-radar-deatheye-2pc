using Albion.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    // opGetClusterMapInfo (Operation code 197) — the client sends this Request asking
    // the server for map info about a cluster. Live capture (standing still in Thetford,
    // then walking to Willowsigh Marsh and back) shows key 0 holds the current cluster id
    // as a plain string ("0000" while in Thetford) — a much cleaner and more reliable
    // "where am I right now" signal than opChangeCluster ever was (that one turned out to
    // fire for unrelated hideout/tunnel interactions, not ordinary zone-to-zone movement).
    public class GetClusterMapInfoEvent : BaseOperation
    {
        byte[] offsets = Init.PacketOffsets.GetClusterMapInfo;

        public GetClusterMapInfoEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            LocationId = parameters.TryGetValue(offsets[0], out var raw) && raw is string s && !string.IsNullOrWhiteSpace(s)
                ? s
                : null;
        }

        public string LocationId { get; }
    }
}
