using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.GameObjects.Harvestables;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Dungeons;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.GatedWisps;
using VRise.Radar.GameObjects.LootChests;
using Albion.Network;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    // See ClientPerformanceStatsEvent for why this is the reliable "current cluster"
    // signal for ordinary zone-to-zone movement.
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
            if (localPlayerHandler.ChangeCluster(value.LocationId))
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
