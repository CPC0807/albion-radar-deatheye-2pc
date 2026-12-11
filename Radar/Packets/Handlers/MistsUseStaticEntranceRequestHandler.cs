using VRise.Network;
using System;
using System.Threading.Tasks;
using VRise.Radar.GameObjects.LocalPlayer;

namespace VRise.Radar.Packets.Handlers
{
    public class MistsUseStaticEntranceRequestHandler : RequestPacketHandler<MistsUseStaticEntranceRequest>
    {
        private readonly LocalPlayerHandler localPlayerHandler;

        public MistsUseStaticEntranceRequestHandler(LocalPlayerHandler localPlayerHandler)
            : base(Init.PacketIndexes.MistsUseStaticEntrance)
        {
            this.localPlayerHandler = localPlayerHandler;
        }

        protected override Task OnActionAsync(MistsUseStaticEntranceRequest value)
        {
            if (value.IsEntranceUse)
            {
                Console.WriteLine($"[Mists] static entrance used, lethal={value.Lethal}");
                localPlayerHandler.RecordMistEntranceChoice(value.Lethal);
            }
            return Task.CompletedTask;
        }
    }
}
