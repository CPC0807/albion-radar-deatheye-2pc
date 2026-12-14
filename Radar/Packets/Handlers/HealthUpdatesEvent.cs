using VRise.Network;
using System;
using System.Collections;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// HealthUpdates (event 7): several health changes of one entity in one packet.
    /// Same fields as HealthUpdate (6) but as arrays: [0] Int64 id (one entity), [1] Int32[],
    /// [2] Single[] deltas, [3] Single[] current HP, [4..7] arrays (confirmed live 2026-12-14).
    /// The last entry of [3] is the newest health. A missing or empty [3] is ignored, not a death.
    /// </summary>
    public class HealthUpdatesEvent : BaseEvent
    {
        public HealthUpdatesEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = parameters.TryGetValue(0, out object id) ? Convert.ToInt32(id) : 0;

            if (parameters.TryGetValue(3, out object current) && current != null)
            {
                if (current is IList list)
                {
                    if (list.Count > 0)
                    {
                        Health = Convert.ToInt32(list[list.Count - 1]);
                        HasHealth = true;
                    }
                }
                else
                {
                    Health = Convert.ToInt32(current);
                    HasHealth = true;
                }
            }

            Died = HasHealth && Health <= 0;
        }

        public int Id { get; }

        /// <summary>Newest current health, valid only when <see cref="HasHealth"/>.</summary>
        public int Health { get; }

        public bool HasHealth { get; }

        public bool Died { get; }
    }
}
