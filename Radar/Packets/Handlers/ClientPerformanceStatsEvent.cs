using VRise.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    // opClientPerformanceStats (Operation code 299) — the client periodically reports
    // performance telemetry to the server, tagged with a cluster id for server-side
    // aggregation. Live-captured across two separate zone pairs (Thetford/Willowsigh Marsh,
    // then Lymhurst Portal/Watchwood Grove) and confirmed correct all four times — it fires
    // reliably on every ordinary zone crossing, unlike opChangeCluster (portal/reconnect only)
    // or opGetClusterMapInfo (fires rarely, not consistently).
    //
    // Its one structural limitation: the id it reports is the cluster the player just LEFT,
    // one transition behind the destination (see CLUSTER_TRACKING.md). Because of that it is
    // wired up as a non-authoritative fallback (ClientPerformanceStatsRequestHandler passes
    // isAuthoritative: false to LocalPlayerHandler.ChangeCluster) — it only gets to set the
    // displayed cluster when no authoritative source (Join/ChangeCluster/GetClusterMapInfo)
    // has reported one recently, so it can't stomp a fresh correct id back to the old zone.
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
