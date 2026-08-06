using Albion.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    // opClientPerformanceStats (Operation code 299) — the client periodically reports
    // performance telemetry to the server, tagged with the current cluster for server-side
    // aggregation. Live-captured across two separate zone pairs (Thetford/Willowsigh Marsh,
    // then Lymhurst Portal/Watchwood Grove) and confirmed correct all four times — this is
    // the reliable "current cluster" signal for ordinary open-world movement that
    // opChangeCluster (hideout/tunnel interactions) and opGetClusterMapInfo (fires rarely,
    // not consistently) both failed to be.
    public class ClientPerformanceStatsEvent : BaseOperation
    {
        byte[] offsets = Init.PacketOffsets.ClientPerformanceStats;

        public ClientPerformanceStatsEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            LocationId = parameters.TryGetValue(offsets[0], out var raw) && raw is string s && !string.IsNullOrWhiteSpace(s)
                ? s
                : null;
        }

        public string LocationId { get; }
    }
}
