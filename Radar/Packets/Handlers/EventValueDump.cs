using System;
using System.Collections.Generic;
using System.Linq;

namespace VRise.Radar.Packets.Handlers
{
    /// <summary>
    /// Diagnostic for events whose parameter meaning is not yet confirmed: renders the
    /// parameter values (arrays as type and length, short arrays in full) on one line.
    /// </summary>
    internal static class EventValueDump
    {
        public static string Format(Dictionary<byte, object> parameters)
        {
            return string.Join(" ", parameters.Where(p => p.Key != 252).OrderBy(p => p.Key)
                .Select(p => $"[{p.Key}]={Describe(p.Value)}"));
        }

        private static string Describe(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string s: return "\"" + s + "\"";
                case byte[] bytes: return $"Byte[{bytes.Length}]";
                case float[] floats when floats.Length <= 4: return "(" + string.Join(",", floats.Select(f => f.ToString("0.##"))) + ")";
                case Array array when array.Length <= 4: return value.GetType().GetElementType()?.Name + "{" + string.Join(",", array.Cast<object>()) + "}";
                case Array array: return $"{value.GetType().GetElementType()?.Name}[{array.Length}]";
                default: return value.ToString();
            }
        }
    }
}
