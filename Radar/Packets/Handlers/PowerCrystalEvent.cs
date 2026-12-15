using VRise.Network;
using System;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// Power crystal / core events (486 NewPowerCrystalObject, 487 MinimapCrystalPositionMarker,
    /// 488 CarryPowerCrystalUpdate, 489-491 PickupPowerCrystal*). Their layouts are not known yet:
    /// only [0] is read (as the alert key) and all values are kept for parse_errors.log.
    /// </summary>
    public class PowerCrystalEvent : BaseEvent
    {
        public PowerCrystalEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Key = parameters.TryGetValue(0, out object first) && first != null ? Convert.ToString(first) : "";
            Values = EventValueDump.Format(parameters);

            // 486 [6]: the player who carried the core before it hit the ground (dropped it or died).
            // Seen live: [6]=1444 with NewLoot [2]=1444 (the dead player's bag), and [6]=1463 after
            // 488 [0]=1463 [1]=-1 (carrier let go). A core that drops from a player is not a spawn.
            PreviousCarrier = ReadLong(parameters, 6, 0);

            // 486 [3]: index into ao-bin-dumps/carriables.xml. Live: 9 = HELL_DUNGEON_SOUL (a Depths
            // soul dropped by a killed player). The event is shared by every carriable, so only the
            // hideout core types (open world 1, Avalon 2) alert. [4]: rarity 0-3.
            CarriableType = (int)ReadLong(parameters, 3, -1);
            Rarity = (int)ReadLong(parameters, 4, -1);
            Param2 = ReadLong(parameters, 2, 0);

            // [7]: True on a core nobody has carried yet (unlock event, or still untouched when seen).
            Fresh = parameters.TryGetValue(7, out object fresh) && fresh is bool b && b;
        }

        /// <summary>[2] as a number, 0 if missing; for 491 PickupPowerCrystalFinished the core id.</summary>
        public long Param2 { get; }

        /// <summary>486 [7]: true if nobody has carried this core yet.</summary>
        public bool Fresh { get; }

        private static long ReadLong(Dictionary<byte, object> parameters, byte index, long fallback)
        {
            if (!parameters.TryGetValue(index, out object value) || value == null)
                return fallback;
            try { return Convert.ToInt64(value); }
            catch (Exception) { return fallback; }
        }

        /// <summary>486 [3]: carriables.xml index of the object, -1 if missing.</summary>
        public int CarriableType { get; }

        /// <summary>486 [4]: rarity 0 green, 1 blue, 2 purple, 3 gold; -1 if missing.</summary>
        public int Rarity { get; }

        /// <summary>[0] as text, used to avoid alerting twice for the same core.</summary>
        public string Key { get; }

        /// <summary>486 [6]: id of the player who carried this core before, 0 if none (a fresh spawn).</summary>
        public long PreviousCarrier { get; }

        /// <summary>Diagnostic: parameter values for parse_errors.log.</summary>
        public string Values { get; }
    }
}
