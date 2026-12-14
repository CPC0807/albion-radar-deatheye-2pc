using VRise.Network;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Players;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    public class HealthUpdatesEventHandler : EventPacketHandler<HealthUpdatesEvent>
    {
        private readonly PlayersHandler playerHandler;
        private readonly MobsHandler mobHandler;

        public HealthUpdatesEventHandler(PlayersHandler playerHandler, MobsHandler mobHandler) : base(Init.PacketIndexes.HealthUpdates)
        {
            this.playerHandler = playerHandler;
            this.mobHandler = mobHandler;
        }

        protected override Task OnActionAsync(HealthUpdatesEvent value)
        {
            if (!value.HasHealth)
                return Task.CompletedTask;

            playerHandler.UpdateHealth(value.Id, value.Health);
            if (value.Died)
                mobHandler.Remove(value.Id);
            else
                mobHandler.UpdateHealth(value.Id, value.Health);

            return Task.CompletedTask;
        }
    }
}
