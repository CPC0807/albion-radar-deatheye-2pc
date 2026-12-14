using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Numerics;
using System.Threading;
using VRise.Radar.GameObjects.Dungeons;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.GatedWisps;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.LootChests;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Players;
using VRise.Tools;

namespace VRise.Radar.Utility
{
    /// <summary>
    /// Periodically drops entities whose Leave event was missed (packet loss while sniffing
    /// passively), which otherwise stay on the radar until the next zone change.
    ///
    /// Idea taken from OpenRadar (web/scripts/utils/Utils.js cleanupStaleEntities and each
    /// handler's cleanupStaleEntities / enforceMaxSize), with one deliberate difference:
    /// OpenRadar removes anything not updated for 5 minutes. Idle mobs and AFK players send
    /// no packets but are still there, so here an entity is only removed when it is BOTH
    /// stale AND farther than <see cref="KeepRadius"/> from the local player. A missed Leave
    /// almost always happens while walking away, so the ghost ends up far from us.
    /// </summary>
    public sealed class StaleEntityCleaner : IDisposable
    {
        public static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

        // Same TTLs as OpenRadar (STALE_ENTITY_MAX_AGE / STATIC_ENTITY_MAX_AGE).
        public static readonly TimeSpan MovingEntityTtl = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan StaticEntityTtl = TimeSpan.FromMinutes(30);

        // Same radius HarvestablesHandler.RemoveHarvestables already uses as "out of view".
        public const float KeepRadius = 70f;

        // Hard caps (least recently seen dropped first). Higher than OpenRadar's 50 players /
        // 500 mobs: those are browser-side limits, and large fights easily exceed 50 players.
        public const int MaxPlayers = 300;
        public const int MaxMobs = 1000;
        public const int MaxStatic = 500;

        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly PlayersHandler playersHandler;
        private readonly MobsHandler mobsHandler;
        private readonly DungeonsHandler dungeonsHandler;
        private readonly FishNodesHandler fishNodesHandler;
        private readonly GatedWispsHandler gatedWispsHandler;
        private readonly LootChestsHandler lootChestsHandler;
        private Timer timer;

        public StaleEntityCleaner(LocalPlayerHandler localPlayerHandler, PlayersHandler playersHandler,
            MobsHandler mobsHandler, DungeonsHandler dungeonsHandler, FishNodesHandler fishNodesHandler,
            GatedWispsHandler gatedWispsHandler, LootChestsHandler lootChestsHandler)
        {
            this.localPlayerHandler = localPlayerHandler;
            this.playersHandler = playersHandler;
            this.mobsHandler = mobsHandler;
            this.dungeonsHandler = dungeonsHandler;
            this.fishNodesHandler = fishNodesHandler;
            this.gatedWispsHandler = gatedWispsHandler;
            this.lootChestsHandler = lootChestsHandler;
        }

        public void Start()
        {
            timer = new Timer(_ => RunOnce(), null, Interval, Interval);
        }

        public void RunOnce()
        {
            try
            {
                Vector2 local;
                lock (localPlayerHandler.localPlayer)
                    local = localPlayerHandler.localPlayer.Position;

                var now = DateTime.UtcNow;

                int players = Clean(playersHandler.playersList, p => p.LastSeenUtc, p => p.Position,
                    local, now, MovingEntityTtl, MaxPlayers);
                int mobs = Clean(mobsHandler.mobsList, m => m.LastSeenUtc, m => m.Position,
                    local, now, MovingEntityTtl, MaxMobs);
                int dungeons = Clean(dungeonsHandler.dungeonsList, d => d.LastSeenUtc, d => d.Position,
                    local, now, StaticEntityTtl, MaxStatic);
                int fish = Clean(fishNodesHandler.fishNodesList, f => f.LastSeenUtc, f => f.Position,
                    local, now, StaticEntityTtl, MaxStatic);
                int wisps = Clean(gatedWispsHandler.gatedWispsList, w => w.LastSeenUtc, w => w.Position,
                    local, now, StaticEntityTtl, MaxStatic);
                int chests = Clean(lootChestsHandler.lootChestsList, c => c.LastSeenUtc, c => c.Position,
                    local, now, StaticEntityTtl, MaxStatic);
                int bags = Clean(lootChestsHandler.lootBagsList, b => b.LastSeenUtc, b => b.Position,
                    local, now, StaticEntityTtl, MaxStatic);

                if (players + mobs + dungeons + fish + wisps + chests + bags > 0)
                {
                    Console.WriteLine($"[StaleEntityCleaner] removed players={players} mobs={mobs} " +
                                      $"dungeons={dungeons} fish={fish} wisps={wisps} chests={chests} bags={bags}");
                }
            }
            catch (Exception ex)
            {
                // Runs on a ThreadPool timer thread: an escaping exception would kill the process.
                ParseErrorLogger.Log("StaleEntityCleaner", ex);
            }
        }

        /// <summary>
        /// Removes entries that are stale and out of range, then trims to <paramref name="maxCount"/>
        /// by dropping the least recently seen. Locks the dictionary like the handlers do.
        /// Returns the number of entries removed.
        /// </summary>
        public static int Clean<T>(ConcurrentDictionary<int, T> dict, Func<T, DateTime> lastSeen,
            Func<T, Vector2> position, Vector2 localPosition, DateTime now, TimeSpan ttl, int maxCount)
        {
            int removed = 0;
            lock (dict)
            {
                foreach (var kvp in dict.ToArray())
                {
                    if (now - lastSeen(kvp.Value) < ttl)
                        continue;

                    // NaN distance (undecodable position) counts as "far".
                    float distance = Vector2.Distance(position(kvp.Value), localPosition);
                    if (distance <= KeepRadius)
                        continue;

                    if (dict.TryRemove(kvp.Key, out _))
                        removed++;
                }

                int excess = dict.Count - maxCount;
                if (excess > 0)
                {
                    foreach (var kvp in dict.ToArray().OrderBy(e => lastSeen(e.Value)).Take(excess))
                    {
                        if (dict.TryRemove(kvp.Key, out _))
                            removed++;
                    }
                }
            }
            return removed;
        }

        public void Dispose()
        {
            timer?.Dispose();
            timer = null;
        }
    }
}
