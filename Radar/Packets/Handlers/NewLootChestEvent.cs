using VRise.Network;
using VRise.Radar.Utility;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace VRise.Radar.Packets.Handlers
{
    public class NewLootChestEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.NewLootChest;

        public NewLootChestEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            try
            {
                Id = parameters.ContainsKey(offsets[0]) ? Convert.ToInt32(parameters[offsets[0]]) : 0;
                Position = parameters.ContainsKey(offsets[1]) && parameters[offsets[1]] is float[] pos
                    ? Additions.fromFArray(pos)
                    : Vector2.Zero;
                Name = parameters.ContainsKey(offsets[2]) ? parameters[offsets[2]] as string ?? "UNKNOWN" : "UNKNOWN";
                // OpenRadar ChestsHandler.js: Mists chests carry the real name at [4].
                if (Name.IndexOf("mist", StringComparison.OrdinalIgnoreCase) >= 0
                    && parameters.TryGetValue(4, out object mistName) && mistName is string s && s.Length > 0)
                    Name = s;
                EnchLvl = 0;
                Values = EventValueDump.Format(parameters);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NewLootChestEvent] Error parsing packet: {ex.Message}");
                Name = "UNKNOWN";
            }
        }

        public int Id { get; }
        public Vector2 Position { get; }
        public string Name { get; }
        public int EnchLvl { get; }

        /// <summary>Diagnostic: parameter values for parse_errors.log (looking for an "already opened" flag).</summary>
        public string Values { get; }
    }
}
