using VRise.Network;
using System;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    // OpenRadar: EventCodes.FishingFinished (357) -> FishingHandler.fishingEnd, id in [0].
    public class FishingFinishedEvent : BaseEvent
    {
        public FishingFinishedEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = Convert.ToInt32(parameters[0]);
        }

        public int Id { get; }
    }
}
