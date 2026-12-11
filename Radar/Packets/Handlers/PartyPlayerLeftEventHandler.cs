using VRise.Network;
using VRise.Radar.GameObjects.Players;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    class PartyPlayerLeftEventHandler : EventPacketHandler<PartyPlayerLeftEvent>
    {
        private readonly PartyHandler partyHandler;

        public PartyPlayerLeftEventHandler(PartyHandler partyHandler) : base(Init.PacketIndexes.PartyPlayerLeft)
        {
            this.partyHandler = partyHandler;
        }

        protected override Task OnActionAsync(PartyPlayerLeftEvent value)
        {
            if (value.Id >= 0)
                partyHandler.Remove(value.Id);

            return Task.CompletedTask;
        }
    }
}
