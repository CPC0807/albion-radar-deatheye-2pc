using VRise.Network;
using VRise.Radar.Utility;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// NewLoot (event 98), a loot bag on the ground: [0] Int64 id, [3] String name, [4] Single[2]
    /// position (types seen live 2026-12-14). What the name holds (victim or mob) is not confirmed yet.
    /// </summary>
    public class NewLootEvent : BaseEvent
    {
        public NewLootEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = parameters.TryGetValue(0, out object id) ? Convert.ToInt32(id) : 0;
            Name = parameters.TryGetValue(3, out object name) ? name as string ?? "" : "";
            HasPosition = parameters.TryGetValue(4, out object pos) && pos is float[] p && p.Length >= 2;
            Position = HasPosition ? Additions.fromFArray((float[])pos) : Vector2.Zero;
            Values = EventValueDump.Format(parameters);
        }

        public int Id { get; }

        public string Name { get; }

        public bool HasPosition { get; }

        public Vector2 Position { get; }

        /// <summary>Diagnostic: parameter values for parse_errors.log.</summary>
        public string Values { get; }
    }
}
