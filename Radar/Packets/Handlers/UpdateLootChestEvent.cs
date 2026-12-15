using VRise.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// UpdateLootChest (event 393). Layout unknown: [0] Int64 is probably the chest id. Only logged,
    /// to find out whether it says a chest was already opened (by anyone).
    /// </summary>
    public class UpdateLootChestEvent : BaseEvent
    {
        public UpdateLootChestEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Values = EventValueDump.Format(parameters);
        }

        /// <summary>Diagnostic: parameter values for parse_errors.log.</summary>
        public string Values { get; }
    }
}
