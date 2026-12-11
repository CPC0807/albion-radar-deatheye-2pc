using VRise.Network;
using System;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    class HealthUpdateEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.HealthUpdateEvent;

        public HealthUpdateEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = Convert.ToInt32(parameters[offsets[0]]);

            Health = parameters.ContainsKey(offsets[1]) ? Convert.ToInt32(parameters[offsets[1]]) : 0;
            // OpenRadar MobsHandler.updateMobHealth: current HP missing or <= 0 means the entity died.
            Died = !parameters.ContainsKey(offsets[1]) || Health <= 0;
        }

        public int Id { get; }

        public int Health { get; }

        public bool Died { get; }
    }
}
