using VRise.Network;
using VRise.Radar.GameObjects.LootChests;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    public class NewLootEventHandler : EventPacketHandler<NewLootEvent>
    {
        private readonly LootChestsHandler lootChestsHandler;

        // Diagnostic: the first events are written to parse_errors.log to confirm what [3] holds.
        private int logged;

        public NewLootEventHandler(LootChestsHandler lootChestsHandler) : base(Init.PacketIndexes.NewLoot)
        {
            this.lootChestsHandler = lootChestsHandler;
        }

        protected override Task OnActionAsync(NewLootEvent value)
        {
            if (logged < 30)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("NewLoot", value.Values);
            }

            if (value.HasPosition)
                lootChestsHandler.AddLootBag(value.Id, value.Position, value.Name);

            return Task.CompletedTask;
        }
    }
}
