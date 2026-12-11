using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.GameObjects.Harvestables;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Dungeons;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.GatedWisps;
using VRise.Radar.GameObjects.LootChests;
using VRise.Network;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    // See ClientPerformanceStatsEvent for why this is a non-authoritative FALLBACK signal —
    // reliable but reports the cluster the player just left, one transition behind.
    class ClientPerformanceStatsRequestHandler : RequestPacketHandler<ClientPerformanceStatsEvent>
    {
        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly PlayersHandler playersHandler;
        private readonly HarvestablesHandler harvestablesHandler;
        private readonly MobsHandler mobsHandler;
        private readonly DungeonsHandler dungeonsHandler;
        private readonly FishNodesHandler fishNodesHandler;
        private readonly GatedWispsHandler gatedWispsHandler;
        private readonly LootChestsHandler lootChestsHandler;

        public ClientPerformanceStatsRequestHandler(LocalPlayerHandler localPlayerHandler, PlayersHandler playersHandler, HarvestablesHandler harvestablesHandler, MobsHandler mobsHandler, DungeonsHandler dungeonsHandler, FishNodesHandler fishNodesHandler, GatedWispsHandler gatedWispsHandler, LootChestsHandler lootChestsHandler) : base(Init.PacketIndexes.ClientPerformanceStats)
        {
            this.localPlayerHandler = localPlayerHandler;
            this.playersHandler = playersHandler;
            this.harvestablesHandler = harvestablesHandler;
            this.mobsHandler = mobsHandler;
            this.dungeonsHandler = dungeonsHandler;
            this.fishNodesHandler = fishNodesHandler;
            this.gatedWispsHandler = gatedWispsHandler;
            this.lootChestsHandler = lootChestsHandler;
        }

        protected override Task OnActionAsync(ClientPerformanceStatsEvent value)
        {
            // isAuthoritative: false — see ClientPerformanceStatsEvent. LocalPlayerHandler
            // ignores this call outright while a Join/ChangeCluster/GetClusterMapInfo id is
            // still within its grace window, so this can only ever set a name when nothing
            // more trustworthy has reported one recently.
            if (localPlayerHandler.ChangeCluster(value.LocationId, null, isAuthoritative: false))
            {
                playersHandler.Clear();
                harvestablesHandler.Clear();
                mobsHandler.Clear();
                dungeonsHandler.Clear();
                fishNodesHandler.Clear();
                gatedWispsHandler.Clear();
                lootChestsHandler.Clear();
            }

            return Task.CompletedTask;
        }
    }
}
