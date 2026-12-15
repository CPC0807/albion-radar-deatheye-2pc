using VRise.Network;
using VRise.Radar.GameObjects.PowerCores;
using System.Threading.Tasks;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// One instance per power crystal event code. Codes that mean "a core appeared" alert; all of
    /// them write their first values to parse_errors.log until the layouts are known.
    /// </summary>
    public class PowerCrystalEventHandler : EventPacketHandler<PowerCrystalEvent>
    {
        private readonly int code;
        private readonly string name;
        private readonly bool alerts;
        private int logged;

        public PowerCrystalEventHandler(int code, string name, bool alerts) : base(code)
        {
            this.code = code;
            this.name = name;
            this.alerts = alerts;
        }

        protected override Task OnActionAsync(PowerCrystalEvent value)
        {
            if (logged < 30)
            {
                logged++;
                VRise.Tools.ParseErrorLogger.LogWarning("PowerCrystal", $"{code} {name} {value.Values}");
            }

            // 491 [2]: the core that was picked up; it is no longer waiting on the map.
            if (code == Init.PacketIndexes.PickupPowerCrystalFinished && value.Param2 > 0 && value.Param2 <= int.MaxValue)
                PowerCoreMarkers.Remove((int)value.Param2);

            if (!alerts)
                return Task.CompletedTask;

            // 486 is shared by every carriable (Depths souls, keys, wisps, ...): only hideout power cores
            // (black zone open world and Roads of Avalon) alert.
            if (!PowerCoreAlerts.IsPowerCore(value.CarriableType))
            {
                VRise.Tools.ParseErrorLogger.LogWarning("PowerCrystal",
                    $"{code} object {value.Key} is {PowerCoreAlerts.CarriableName(value.CarriableType)}, not a core, no alert");
                return Task.CompletedTask;
            }

            // A core dropped by a player (killed or let go) is not a new spawn: no chime.
            if (value.PreviousCarrier > 0)
            {
                VRise.Tools.ParseErrorLogger.LogWarning("PowerCrystal",
                    $"{code} core {value.Key} dropped by player {value.PreviousCarrier}, no alert");
                return Task.CompletedTask;
            }

            // [7]=True marks a core nobody has carried yet: set on the unlock (spawn) event and on a core
            // that was already lying there when it came into view. A core a carrier put down has no [7]
            // and no [6] (live 2026-12-16: 11803 right after 488 [0]=11782 [1]=-1), so it is skipped too.
            if (!value.Fresh)
            {
                VRise.Tools.ParseErrorLogger.LogWarning("PowerCrystal",
                    $"{code} core {value.Key} put down by a carrier (no [7]), no alert");
                return Task.CompletedTask;
            }

            VRise.Tools.ParseErrorLogger.LogWarning("PowerCrystal", $"{code} core {value.Key} spawned, alert");
            PowerCoreAlerts.Notify(code + ":" + value.Key, value.Rarity);

            return Task.CompletedTask;
        }
    }
}
