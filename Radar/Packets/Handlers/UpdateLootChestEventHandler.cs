using VRise.Network;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>Logs the first UpdateLootChest (393) events; does not change the radar yet.</summary>
    public class UpdateLootChestEventHandler : EventPacketHandler<UpdateLootChestEvent>
    {
        private int logged;

        public UpdateLootChestEventHandler() : base(Init.PacketIndexes.UpdateLootChest)
        {
        }

        protected override Task OnActionAsync(UpdateLootChestEvent value)
        {
            if (logged < 60)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("LootChest", $"393 UpdateLootChest {value.Values}");
            }

            return Task.CompletedTask;
        }
    }
}
