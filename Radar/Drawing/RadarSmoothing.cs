using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace VRise.Radar.Drawing
{
    public enum SmoothKind
    {
        Player,
        Mob,
        Harvestable,
        Dungeon,
        FishNode,
        GatedWisp,
        LootChest,
        Map,
    }

    /// <summary>
    /// Draw-side position smoothing for the radar overlay. Position updates arrive in bursts
    /// (one Move per entity every few hundred ms, and the local player's own Move requests), so
    /// drawing the raw value makes dots jump. Each frame, the drawn position of every entity
    /// relative to the local player moves a fraction t of the way toward the latest value.
    ///
    /// Same method as OpenRadar (web/scripts/utils/RadarRenderer.js update(): t = min(1, dt/100ms),
    /// DrawingUtils.js interpolateEntity: lerp of the relative position). Unlike B's disabled
    /// GlobalTimer, nothing here writes to the shared game-state objects: the smoothed values
    /// live only in this class, owned by the radar overlay thread.
    ///
    /// Not thread-safe by design: only RadarOverlay's draw thread calls it.
    /// </summary>
    public static class RadarSmoothing
    {
        // OpenRadar's constant: a full catch-up takes ~100 ms of frame time.
        private const double CatchUpMs = 100.0;

        // Farther than this from the drawn position = teleport/zone change: snap, don't glide.
        private const float SnapDistance = 30f;

        public static bool Enabled { get; set; } = true;

        private struct Entry
        {
            public Vector2 Drawn;
            public int Frame;
        }

        private static readonly Dictionary<(SmoothKind, int), Entry> entries = new Dictionary<(SmoothKind, int), Entry>();
        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private static double lastFrameMs = -1;
        private static float t = 1f;
        private static int frame;

        /// <summary>Call once at the start of every radar frame.</summary>
        public static void BeginFrame()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            t = lastFrameMs < 0 ? 1f : (float)Math.Min(1.0, (now - lastFrameMs) / CatchUpMs);
            lastFrameMs = now;
            frame++;
        }

        /// <summary>Call once at the end of every radar frame: forgets entities not drawn this frame.</summary>
        public static void EndFrame()
        {
            if (entries.Count == 0) return;
            List<(SmoothKind, int)> stale = null;
            foreach (var kv in entries)
            {
                if (kv.Value.Frame != frame)
                    (stale ?? (stale = new List<(SmoothKind, int)>())).Add(kv.Key);
            }
            if (stale != null)
                foreach (var key in stale) entries.Remove(key);
        }

        /// <summary>
        /// Returns the position to draw for this entity, given its current raw position relative to
        /// the local player.
        /// </summary>
        public static Vector2 Relative(SmoothKind kind, int id, Vector2 rawRelative)
        {
            if (!Enabled || !IsFinite(rawRelative))
                return rawRelative;

            var key = (kind, id);
            Vector2 drawn;
            if (!entries.TryGetValue(key, out var entry) ||
                Vector2.Distance(entry.Drawn, rawRelative) > SnapDistance)
            {
                drawn = rawRelative;
            }
            else
            {
                drawn = Vector2.Lerp(entry.Drawn, rawRelative, t);
            }

            entries[key] = new Entry { Drawn = drawn, Frame = frame };
            return drawn;
        }

        private static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        /// <summary>BeginFrame with a fixed step instead of the measured frame time (tests).</summary>
        public static void BeginFrame(float fixedStep)
        {
            BeginFrame();
            t = Math.Max(0f, Math.Min(1f, fixedStep));
        }
    }
}
