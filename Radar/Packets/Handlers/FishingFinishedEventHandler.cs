using VRise.Network;
using VRise.Radar.GameObjects.FishNodes;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    public class FishingFinishedEventHandler : EventPacketHandler<FishingFinishedEvent>
    {
        private readonly FishNodesHandler fishNodesHandler;

        public FishingFinishedEventHandler(FishNodesHandler fishNodesHandler) : base(Init.PacketIndexes.FishingFinished)
        {
            this.fishNodesHandler = fishNodesHandler;
        }

        protected override Task OnActionAsync(FishingFinishedEvent value)
        {
            // Removing an id that is not a fishing node is a no-op.
            fishNodesHandler.Remove(value.Id);
            return Task.CompletedTask;
        }
    }
}
