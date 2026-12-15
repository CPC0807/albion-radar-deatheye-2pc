using VRise.Network;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.PowerCores;
using System;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// Event 284: keeps the power cores of the zone map (with their unlock time) and alerts the first
    /// time a core is seen, wherever it is in the zone.
    /// </summary>
    public class LocalTreasuresUpdateEventHandler : EventPacketHandler<LocalTreasuresUpdateEvent>
    {
        private readonly LocalPlayerHandler localPlayerHandler;
        private int logged;

        public LocalTreasuresUpdateEventHandler(LocalPlayerHandler localPlayerHandler) : base(Init.PacketIndexes.LocalTreasuresUpdate)
        {
            this.localPlayerHandler = localPlayerHandler;
        }

        protected override Task OnActionAsync(LocalTreasuresUpdateEvent value)
        {
            string cluster = localPlayerHandler.localPlayer?.CurrentCluster?.Id;

            // Diagnostic until [2]/[3] (rarity?) are known.
            if (logged < 40)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("MapMarkers", $"284 zone={cluster} {value.Values}");
            }

            foreach (var entry in value.Entries)
            {
                if (entry.Type != "POWERCORE" || entry.Id <= 0)
                    continue;

                bool isNew = PowerCoreMarkers.Update(cluster, entry.Id, entry.Position, entry.UnlockUtc);
                if (!isNew)
                    continue;

                string unlock = entry.UnlockUtc == null ? "open" : entry.UnlockUtc.Value.ToLocalTime().ToString("HH:mm:ss");
                VRise.Tools.ParseErrorLogger.LogWarning("PowerCore",
                    $"map core {entry.Id} in {cluster} at ({entry.Position.X:0},{entry.Position.Y:0}) unlocks {unlock}, alert");
                PowerCoreAlerts.Notify("map:" + entry.Id, -1, "POWER CORE ON MAP");
            }

            return Task.CompletedTask;
        }
    }
}
