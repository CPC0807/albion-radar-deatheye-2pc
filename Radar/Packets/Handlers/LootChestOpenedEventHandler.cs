using VRise.Network;
using VRise.Radar.GameObjects.LootChests;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    public class LootChestOpenedEventHandler : EventPacketHandler<LootChestOpenedEvent>
    {
        private readonly LootChestsHandler lootChestsHandler;

        public LootChestOpenedEventHandler(LootChestsHandler lootChestsHandler) : base(Init.PacketIndexes.LootChestOpened)
        {
            this.lootChestsHandler = lootChestsHandler;
        }

        protected override Task OnActionAsync(LootChestOpenedEvent value)
        {
            if (value.Id > 0)
                lootChestsHandler.RemoveChest(value.Id);

            return Task.CompletedTask;
        }
    }
}
