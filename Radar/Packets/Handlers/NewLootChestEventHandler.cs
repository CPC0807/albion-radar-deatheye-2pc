using VRise.Network;
using System.Threading.Tasks;
using VRise.Radar.GameObjects.LootChests;

namespace VRise.Radar.Packets.Handlers
{
    public class NewLootChestEventHandler : EventPacketHandler<NewLootChestEvent>
    {
        private readonly LootChestsHandler worldChestHandler;
        private int logged;

        public NewLootChestEventHandler(LootChestsHandler worldChestHandler) : base(Init.PacketIndexes.NewLootChest)
        {
            this.worldChestHandler = worldChestHandler;
        }

        protected override Task OnActionAsync(NewLootChestEvent value)
        {
            if (logged < 60)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("LootChest", $"392 NewLootChest {value.Values}");
            }

            worldChestHandler.AddWorldChest(value.Id, value.Position, value.Name, value.EnchLvl);

            return Task.CompletedTask;
        }
    }
}
