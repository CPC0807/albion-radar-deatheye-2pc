using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace VRise.Radar.GameObjects.PowerCores
{
    /// <summary>A power core on the zone map (event 284 LocalTreasuresUpdate, type "POWERCORE").</summary>
    public sealed class PowerCoreMarker
    {
        public int Id { get; set; }
        public string Cluster { get; set; }
        public Vector2 Position { get; set; }

        /// <summary>When the core can be picked up (284 [7]); null if the map gave no time (already open).</summary>
        public DateTime? UnlockUtc { get; set; }

        public bool PreUnlockAlerted { get; set; }
    }

    /// <summary>
    /// Power cores the zone map shows, with their unlock time: known as soon as the zone is entered,
    /// however far away the core is. Written on the packet thread, read by the overlay thread and the
    /// 1 s timer that plays the "unlocks in 1 minute" chime; all state behind one lock.
    /// </summary>
    public static class PowerCoreMarkers
    {
        /// <summary>The second chime comes this long before the unlock.</summary>
        public static readonly TimeSpan PreUnlockWarning = TimeSpan.FromMinutes(1);

        /// <summary>An unlocked core stays listed this long (it is usually taken quickly).</summary>
        public static readonly TimeSpan KeepAfterUnlock = TimeSpan.FromMinutes(5);

        private static readonly object sync = new object();
        private static readonly Dictionary<int, PowerCoreMarker> markers = new Dictionary<int, PowerCoreMarker>();
        private static Timer timer;

        /// <summary>Current zone id; set by Init. Markers of other zones are kept but not shown.</summary>
        public static Func<string> CurrentCluster { get; set; } = () => null;

        /// <summary>
        /// Adds or updates a core. Returns true the first time this core id is seen (alert), false for
        /// a repeat (the map is sent again on every zone entry).
        /// </summary>
        public static bool Update(string cluster, int id, Vector2 position, DateTime? unlockUtc)
        {
            lock (sync)
            {
                if (markers.TryGetValue(id, out PowerCoreMarker known))
                {
                    known.Cluster = cluster;
                    known.Position = position;
                    if (unlockUtc != null)
                        known.UnlockUtc = unlockUtc;
                    return false;
                }

                markers[id] = new PowerCoreMarker { Id = id, Cluster = cluster, Position = position, UnlockUtc = unlockUtc };
                return true;
            }
        }

        /// <summary>The core was picked up (491) or is gone.</summary>
        public static void Remove(int id)
        {
            lock (sync)
                markers.Remove(id);
        }

        public static void Clear()
        {
            lock (sync)
                markers.Clear();
        }

        /// <summary>Cores of the current zone, soonest unlock first; drops cores unlocked long ago.</summary>
        public static List<PowerCoreMarker> Current(DateTime nowUtc)
        {
            string cluster = CurrentCluster();
            lock (sync)
            {
                foreach (int id in markers.Values.Where(m => m.UnlockUtc != null && nowUtc - m.UnlockUtc.Value > KeepAfterUnlock)
                    .Select(m => m.Id).ToList())
                    markers.Remove(id);

                return markers.Values.Where(m => cluster != null && m.Cluster == cluster)
                    .OrderBy(m => m.UnlockUtc ?? DateTime.MinValue)
                    .Select(m => new PowerCoreMarker { Id = m.Id, Cluster = m.Cluster, Position = m.Position, UnlockUtc = m.UnlockUtc })
                    .ToList();
            }
        }

        /// <summary>
        /// Cores of the current zone that unlock within <see cref="PreUnlockWarning"/> and were not
        /// warned yet; marks them warned.
        /// </summary>
        public static List<PowerCoreMarker> TakeDuePreUnlock(DateTime nowUtc)
        {
            string cluster = CurrentCluster();
            lock (sync)
            {
                var due = markers.Values.Where(m => !m.PreUnlockAlerted && m.UnlockUtc != null && cluster != null && m.Cluster == cluster
                    && m.UnlockUtc.Value > nowUtc && m.UnlockUtc.Value - nowUtc <= PreUnlockWarning).ToList();
                foreach (var m in due)
                    m.PreUnlockAlerted = true;
                return due;
            }
        }

        /// <summary>"unlocks in 18:32", "unlocks in 1:05:10" or "OPEN".</summary>
        public static string Countdown(PowerCoreMarker marker, DateTime nowUtc)
        {
            if (marker.UnlockUtc == null || marker.UnlockUtc.Value <= nowUtc)
                return "OPEN";
            TimeSpan left = marker.UnlockUtc.Value - nowUtc;
            return left.TotalHours >= 1
                ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}"
                : $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
        }

        /// <summary>Starts the 1 s timer for the "unlocks in 1 minute" chime. Safe to call twice.</summary>
        public static void StartTimer()
        {
            lock (sync)
            {
                if (timer == null)
                    timer = new Timer(_ => Tick(), null, 1000, 1000);
            }
        }

        private static void Tick()
        {
            try
            {
                foreach (var m in TakeDuePreUnlock(DateTime.UtcNow))
                {
                    VRise.Tools.ParseErrorLogger.LogWarning("PowerCore", $"core {m.Id} unlocks in 1 minute, alert");
                    PowerCoreAlerts.Notify("pre:" + m.Id, -1, "POWER CORE UNLOCKS IN 1 MIN");
                }
            }
            catch (Exception e)
            {
                VRise.Tools.ParseErrorLogger.Log("PowerCoreMarkers.Tick", e);
            }
        }
    }
}
