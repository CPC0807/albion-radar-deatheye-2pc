using System.Numerics;
using System.Collections.Generic;
using System.Reflection;
using System.Collections.Concurrent;

namespace VRise.Radar.GameObjects.LootChests
{
    [Obfuscation(Feature = "mutation", Exclude = false)]
    public class LootChestsHandler
    {
        public ConcurrentDictionary<int, LootChest> lootChestsList = new ConcurrentDictionary<int, LootChest>();
        public ConcurrentDictionary<int, LootBag> lootBagsList = new ConcurrentDictionary<int, LootBag>();

        public void AddWorldChest(int id, Vector2 position, string name, int enchLvl)
        {
            lock (lootChestsList)
            {
                if (lootChestsList.ContainsKey(id))
                    lootChestsList.TryRemove(id, out LootChest w);

                lootChestsList.TryAdd(id, new LootChest(id, position, name, GetCharge(name, enchLvl)));
            }
        }

        public void AddLootBag(int id, Vector2 position, string name)
        {
            lock (lootBagsList)
                lootBagsList[id] = new LootBag(id, position, name);
        }

        /// <summary>Removes the chest or loot bag with this id (Leave).</summary>
        public void Remove(int id)
        {
            RemoveChest(id);
            lock (lootBagsList)
                lootBagsList.TryRemove(id, out LootBag b);
        }

        /// <summary>Removes a chest only; returns whether one was removed.</summary>
        public bool RemoveChest(int id)
        {
            lock (lootChestsList)
                return lootChestsList.TryRemove(id, out LootChest h);
        }

        public void Clear()
        {
            lock (lootChestsList)
                lootChestsList.Clear();
            lock (lootBagsList)
                lootBagsList.Clear();
        }

        public int GetCharge(string name, int enchLvl)
        {
            if (enchLvl > 0) return enchLvl;

            string[] temp = name.Split('_');

            switch (temp[temp.Length - 2])
            {
                case "STANDARD":
                    return 1;

                case "UNCOMMON":
                    return 2;

                case "RARE":
                    return 3;

                case "LEGENDARY":
                    return 4;
            }

            return 0;
        }
    }
}
