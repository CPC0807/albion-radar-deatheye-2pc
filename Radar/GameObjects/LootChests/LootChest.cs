using System;
using System.Numerics;
using System.Reflection;

namespace VRise.Radar.GameObjects.LootChests
{
    [Obfuscation(Feature = "mutation", Exclude = false)]
    public class LootChest
    {
        public LootChest(int id, Vector2 position, string name, int charge)
        {
            Id = id;
            Position = position;
            Name = name;
            Charge = charge;
        }

        public int Id { get; set; }
        public Vector2 Position { get; set; }
        public string Name { get; set; }
        public int Charge { get; set; }

        // Last time any packet about this entity arrived (creation counts). Used by
        // StaleEntityCleaner to drop entities whose Leave event was missed.
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }
}
