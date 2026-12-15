using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// Diagnostic, more detailed than <see cref="EventValueDump"/>: arrays up to 12 items, small byte
    /// arrays in hex, dictionaries expanded, Int64 values that look like ticks with their local time.
    /// </summary>
    public static class EventValueDetail
    {
        /// <summary>All values except 252, arrays up to 12 items, .NET tick values also as local time.</summary>
        public static string Format(Dictionary<byte, object> parameters)
        {
            return string.Join(" ", parameters.Where(p => p.Key != 252).OrderBy(p => p.Key)
                .Select(p => $"[{p.Key}]={Describe(p.Value, 0)}"));
        }

        private static string Describe(object value, int depth)
        {
            switch (value)
            {
                case null: return "null";
                case string s: return "\"" + s + "\"";
                case long l: return Ticks(l);
                case float f: return f.ToString("0.##");
                case byte[] bytes when bytes.Length > 12: return $"Byte[{bytes.Length}]";
                case byte[] bytes: return "Byte{" + BitConverter.ToString(bytes) + "}";
                case IDictionary dict when depth < 2:
                    return "{" + string.Join(",", dict.Keys.Cast<object>().Take(12)
                        .Select(k => $"{Describe(k, depth + 1)}:{Describe(dict[k], depth + 1)}")) + (dict.Count > 12 ? ",..." : "") + "}";
                case Array array when depth < 2:
                    return $"{value.GetType().GetElementType()?.Name}[{array.Length}]{{" + string.Join(",", array.Cast<object>().Take(12)
                        .Select(v => Describe(v, depth + 1))) + (array.Length > 12 ? ",..." : "") + "}";
                case Array array: return $"{value.GetType().GetElementType()?.Name}[{array.Length}]";
                default: return value.ToString();
            }
        }

        /// <summary>Int64 that looks like DateTime ticks (years 2020-2040) gets the local time added.</summary>
        private static string Ticks(long l)
        {
            if (l > 637134336000000000L && l < 643445856000000000L)
                return $"{l}({new DateTime(l, DateTimeKind.Utc).ToLocalTime():HH:mm:ss})";
            return l.ToString();
        }
    }
}
