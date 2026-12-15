using VRise.Network;
using System;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// LootChestOpened (event 394): [0] Int64 chest id, [1] Int64 timestamp (.NET ticks),
    /// confirmed live 2026-12-14. The chest is removed from the radar once opened.
    /// </summary>
    public class LootChestOpenedEvent : BaseEvent
    {
        public LootChestOpenedEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            if (parameters.TryGetValue(0, out object id))
            {
                long value = Convert.ToInt64(id);
                if (value > 0 && value <= int.MaxValue)
                    Id = (int)value;
            }
            Values = EventValueDump.Format(parameters);
        }

        /// <summary>Chest object id, 0 when missing or out of range.</summary>
        public int Id { get; }

        /// <summary>Diagnostic: parameter values for parse_errors.log.</summary>
        public string Values { get; }
    }
}
