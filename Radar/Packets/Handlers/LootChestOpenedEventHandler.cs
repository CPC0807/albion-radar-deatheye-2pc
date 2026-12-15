using VRise.Network;
using VRise.Radar.GameObjects.LootChests;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    public class LootChestOpenedEventHandler : EventPacketHandler<LootChestOpenedEvent>
    {
        private readonly LootChestsHandler lootChestsHandler;
        private int logged;

        public LootChestOpenedEventHandler(LootChestsHandler lootChestsHandler) : base(Init.PacketIndexes.LootChestOpened)
        {
            this.lootChestsHandler = lootChestsHandler;
        }

        protected override Task OnActionAsync(LootChestOpenedEvent value)
        {
            bool removed = value.Id > 0 && lootChestsHandler.RemoveChest(value.Id);

            if (logged < 40)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("LootChest", $"394 LootChestOpened removed={removed} {value.Values}");
            }

            return Task.CompletedTask;
        }
    }
}
