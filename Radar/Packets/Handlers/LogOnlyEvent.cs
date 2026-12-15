using VRise.Network;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>An event whose layout is still being worked out: only its values are kept, for the log.</summary>
    public class LogOnlyEvent : BaseEvent
    {
        public LogOnlyEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Values = EventValueDetail.Format(parameters);
        }

        public string Values { get; }
    }
}
