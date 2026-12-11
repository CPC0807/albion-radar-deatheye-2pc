using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VRise.Radar.Sniffer
{
    public enum AdapterCategory
    {
        Ethernet = 0,
        WiFi = 1,
        ExitLag = 2,
        Vpn = 3,
        Virtual = 4,
        Other = 5,
    }

    /// <summary>
    /// Classifies capture adapters by name/description so the list can show the likely right one
    /// first. Rules and ranking ported from OpenRadar internal/capture/categorize.go.
    /// </summary>
    public static class AdapterCategorizer
    {
        // Order matters: Virtual first overrides Wi-Fi/Ethernet substrings; ExitLag before VPN.
        private static readonly (AdapterCategory Category, Regex Rule)[] Rules =
        {
            (AdapterCategory.Virtual, new Regex(@"virtualbox|vmware|hyper-v|virtual switch|vethernet|teredo|loopback pseudo|software loopback|wi-fi direct|mobile hotspot|\bdocker\d|\bbr-|\bvirbr\d|\bvmnet\d|\bveth|\blo\b", RegexOptions.Compiled)),
            (AdapterCategory.ExitLag, new Regex(@"exit\s*lag", RegexOptions.Compiled)),
            (AdapterCategory.Vpn, new Regex(@"vpn|wireguard|wintun|tap-windows|openvpn|\btun\d|\btap\d|\bwg\d|\bppp\d", RegexOptions.Compiled)),
            (AdapterCategory.WiFi, new Regex(@"wi-?fi|wireless|802\.11|\bwlan\d|\bwlp\d|\bwifi\d", RegexOptions.Compiled)),
            (AdapterCategory.Ethernet, new Regex(@"ethernet|gigabit|family controller|\beth\d|\benp\d|\beno\d|\bens\d", RegexOptions.Compiled)),
        };

        public static AdapterCategory Categorize(string name, string description)
        {
            if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(description))
                return AdapterCategory.Other;

            string hay = ((name ?? "") + " " + (description ?? "")).ToLowerInvariant();
            foreach (var (category, rule) in Rules)
            {
                if (rule.IsMatch(hay))
                    return category;
            }
            return AdapterCategory.Other;
        }

        /// <summary>Stable sort: category rank, then adapters with a description first.</summary>
        public static List<T> Rank<T>(IEnumerable<T> items, System.Func<T, string> name, System.Func<T, string> description)
        {
            return items
                .Select((item, index) => (item, index))
                .OrderBy(x => (int)Categorize(name(x.item), description(x.item)))
                .ThenBy(x => string.IsNullOrEmpty(description(x.item)) ? 1 : 0)
                .ThenBy(x => x.index)
                .Select(x => x.item)
                .ToList();
        }
    }
}
