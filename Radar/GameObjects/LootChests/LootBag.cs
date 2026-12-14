using System;
using System.Numerics;

namespace VRise.Radar.GameObjects.LootChests
{
    /// <summary>A loot bag on the ground (NewLoot, event 98). Removed by Leave like other objects.</summary>
    public class LootBag
    {
        public LootBag(int id, Vector2 position, string name)
        {
            Id = id;
            Position = position;
            Name = name;
        }

        public int Id { get; }
        public Vector2 Position { get; }
        public string Name { get; }

        // Used by StaleEntityCleaner, like the other entity types.
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }
}
