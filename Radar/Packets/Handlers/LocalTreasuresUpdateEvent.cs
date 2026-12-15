using VRise.Network;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// LocalTreasuresUpdate (event 284, name from OpenRadar EventCodes.js): the points the zone map
    /// shows, sent on zone entry. Parallel arrays, confirmed live 2026-12-16:
    /// [4] ids (Int16[] or Int32[]), [5] Single[] x,y pairs, [6] Int64[] ticks (seen/updated),
    /// [7] Int64[] unlock time in ticks (0 = none), [8] String[] type ("POWERCORE", "CHEST",
    /// "RESOURCE_T6", "DRAGON_AREA_ENTRANCE_LARGE", ...). [2]/[3] are not known yet (rarity?).
    /// </summary>
    public class LocalTreasuresUpdateEvent : BaseEvent
    {
        public sealed class Entry
        {
            public int Id;
            public string Type;
            public Vector2 Position;
            public DateTime? UnlockUtc;
        }

        public LocalTreasuresUpdateEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Values = EventValueDump.Format(parameters);

            var types = parameters.TryGetValue(8, out object t) ? t as string[] : null;
            var ids = parameters.TryGetValue(4, out object i) ? i as Array : null;
            var positions = parameters.TryGetValue(5, out object p) ? p as float[] : null;
            var unlocks = parameters.TryGetValue(7, out object u) ? u as long[] : null;
            if (types == null)
                return;

            for (int n = 0; n < types.Length; n++)
            {
                var entry = new Entry { Type = types[n] ?? "" };
                try
                {
                    if (ids != null && n < ids.Length)
                        entry.Id = Convert.ToInt32(ids.GetValue(n));
                }
                catch (Exception) { entry.Id = 0; }
                if (positions != null && 2 * n + 1 < positions.Length)
                    entry.Position = new Vector2(positions[2 * n], positions[2 * n + 1]);
                if (unlocks != null && n < unlocks.Length && unlocks[n] > 0 && unlocks[n] < DateTime.MaxValue.Ticks)
                    entry.UnlockUtc = new DateTime(unlocks[n], DateTimeKind.Utc);
                Entries.Add(entry);
            }
        }

        public List<Entry> Entries { get; } = new List<Entry>();

        /// <summary>Diagnostic: parameter values for parse_errors.log.</summary>
        public string Values { get; }
    }
}
