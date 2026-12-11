using VRise.Network;
using VRise.Radar.GameObjects.Players;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    class PartyPlayerJoinedEventHandler : EventPacketHandler<PartyPlayerJoinedEvent>
    {
        private readonly PartyHandler partyHandler;

        public PartyPlayerJoinedEventHandler(PartyHandler partyHandler) : base(Init.PacketIndexes.PartyPlayerJoined)
        {
            this.partyHandler = partyHandler;
        }

        protected override Task OnActionAsync(PartyPlayerJoinedEvent value)
        {
            if (value.Id >= 0)
                partyHandler.Add(value.Id);

            return Task.CompletedTask;
        }
    }
}
