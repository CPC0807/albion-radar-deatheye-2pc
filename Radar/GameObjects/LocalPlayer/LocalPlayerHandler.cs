using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using VRise.Radar.Dependencies.Template;
using VRise.Radar.Packets.Handlers;
using VRise.Radar.Utility;
using VRise.Tools;

namespace VRise.Radar.GameObjects.LocalPlayer
{
    [Obfuscation(Feature = "mutation", Exclude = false)]
    public class LocalPlayerHandler
    {
        public LocalPlayer localPlayer = new LocalPlayer();

        private readonly Dictionary<string, Cluster> clusterList = new Dictionary<string, Cluster>();

        // Grace window used to stop opClientPerformanceStats (a reliable-but-LAGGED signal —
        // it reports the cluster the player just LEFT, not the destination; see
        // CLUSTER_TRACKING.md) from stomping a just-confirmed correct id back to the old zone.
        // Authoritative sources (Join/ChangeCluster/GetClusterMapInfo, all of which carry the
        // real destination id with no lag) refresh this timestamp whenever they fire; a
        // non-authoritative call arriving within the window is ignored. If no authoritative
        // source fires for a while, the window lapses and ClientPerformanceStats resumes as a
        // fallback so the map name never gets stuck — that fallback role is why it isn't simply
        // removed outright, even though github.com/Nouuu/Albion-Online-OpenRadar's own
        // EventRouter.js doesn't use it: this project's passive sniffer has empirically found
        // Join/ChangeCluster don't fire reliably enough on their own for every game version.
        private DateTime lastAuthoritativeChangeUtc = DateTime.MinValue;
        private static readonly TimeSpan NonAuthoritativeGracePeriod = TimeSpan.FromSeconds(4);

        private readonly MistTracker mistTracker = new MistTracker();

        public LocalPlayerHandler(Dictionary<string, Cluster> clusterList)
        {
            this.clusterList = clusterList;
        }

        public bool ChangeCluster(string id, DynamicClusterData dynamicClusterData = null, bool isAuthoritative = true)
        {
            lock (localPlayer)
            {
                // Null/empty id means Protocol 18 didn't hand us a usable cluster id
                // (either missing key or unrecognized type). Leaving DisplayName at
                // its previous value beats clobbering it with null, and returning
                // false prevents the caller from clearing entity state on a no-op.
                if (string.IsNullOrEmpty(id))
                {
                    Console.WriteLine("[ChangeCluster] received null/empty id — ignoring");
                    return false;
                }

                if (isAuthoritative)
                {
                    lastAuthoritativeChangeUtc = DateTime.UtcNow;
                }
                else if (DateTime.UtcNow - lastAuthoritativeChangeUtc < NonAuthoritativeGracePeriod)
                {
                    Console.WriteLine($"[ChangeCluster] ignoring non-authoritative id='{id}' — inside grace window after a trusted update");
                    return false;
                }

                if (localPlayer.CurrentCluster.Id == id)
                    return false;

                Console.WriteLine($"[ChangeCluster] id='{id}' (prev='{localPlayer.CurrentCluster.Id ?? "<null>"}')");
                string previousId = localPlayer.CurrentCluster.Id;
                localPlayer.CurrentCluster.Id = id;
                var mist = mistTracker.OnClusterChanged(previousId, id, LookupCluster, DateTime.UtcNow);

                // 先檢查是否是特殊副本（迷霧、修道院等）
                bool isSpecialInstance = id.Contains("@");
                string[] temp = null;

                if (isSpecialInstance)
                {
                    temp = id.Split('@');
                }

                // 如果不是特殊副本，從 clusters.json 讀取資訊
                string resolvedKey = !isSpecialInstance ? ResolveClusterKey(id) : null;
                if (resolvedKey != null)
                {
                    Cluster cluster = clusterList[resolvedKey];

                    localPlayer.DynamicClusterData = null;
                    localPlayer.CurrentCluster.DisplayName = cluster.DisplayName;
                    localPlayer.CurrentCluster.ClusterColor = cluster.ClusterColor;
                }
                else if (!isSpecialInstance)
                {
                    localPlayer.CurrentCluster.ClusterColor = ClusterColor.Unknown;
                    localPlayer.CurrentCluster.DisplayName = "Unknown";
                    // Kept as a persistent log (not just Console) — this is the one signal
                    // worth a permanent trail: if a real cluster id keeps showing up here,
                    // it's a genuine gap in jsons/clusters.json (or a "TNL-" style id whose
                    // prefix ResolveClusterKey doesn't try) worth backfilling from a fresher
                    // ao-bin-dumps/cluster/world.json.
                    ParseErrorLogger.LogWarning("LocalPlayerHandler.ChangeCluster",
                        $"id='{id}' NOT FOUND in clusterList (count={clusterList?.Count.ToString() ?? "<null list>"})");
                }

                // 處理特殊副本（迷霧、修道院等）
                if (isSpecialInstance)
                {
                    if (temp.Length < 3 || string.IsNullOrEmpty(temp[1]) || string.IsNullOrEmpty(temp[2]))
                    {
                        localPlayer.CurrentCluster.Subtype = ClusterSubtype.Unknown;
                        localPlayer.CurrentCluster.LobbyID = string.Empty;
                        localPlayer.CurrentCluster.ClusterColor = ClusterColor.Unknown;
                        localPlayer.CurrentCluster.DisplayName = "Unknown Instance";
                    }
                    else
                    {
                        switch (temp[1])
                        {
                            case "MISTS":
                                localPlayer.CurrentCluster.DisplayName = mist?.DisplayName ?? "Mists Dungeon";
                                localPlayer.CurrentCluster.Subtype = ClusterSubtype.Mist;
                                // 迷霧是 PVP 區域；從黑區進入或選了致命入口時為黑區
                                localPlayer.CurrentCluster.ClusterColor = mist?.Color ?? ClusterColor.Default;
                                break;

                            case "MISTSDUNGEON":
                                localPlayer.CurrentCluster.DisplayName = mist?.DisplayName ?? "Knightfall Abbey";
                                localPlayer.CurrentCluster.Subtype = ClusterSubtype.Abbey;
                                // 迷霧修道院是 PVP 區域；沿用所屬迷霧的顏色
                                localPlayer.CurrentCluster.ClusterColor = mist?.Color ?? ClusterColor.Default;
                                break;

                            default:
                                localPlayer.CurrentCluster.DisplayName = $"{temp[1]} Instance";
                                localPlayer.CurrentCluster.Subtype = ClusterSubtype.Unknown;
                                localPlayer.CurrentCluster.ClusterColor = ClusterColor.Unknown;
                                break;
                        }
                    }

                    if (temp.Length >= 3 && localPlayer.CurrentCluster.LobbyID != temp[2])
                    {
                        localPlayer.CurrentCluster.LobbyID = temp[2];
                        localPlayer.DynamicClusterData = dynamicClusterData;
                        UpdateChests();
                    }
                }
                else
                {
                    localPlayer.CurrentCluster.Subtype = ClusterSubtype.Unknown;
                    localPlayer.CurrentCluster.LobbyID = string.Empty;
                }

                return true;
            }
        }

        // clusters.json mixes two key conventions: most Royal-Continent zones are a bare
        // zero-padded 4-digit id ("0004", "0203"), but ~400 entries — the procedurally
        // named road/Avalonian zones (e.g. "TNL-399" = "Setent-In-Qinsum") — use a "TNL-"
        // prefix with NO leading zero on the number. opChangeCluster on the wire only ever
        // sends the bare padded number either way, so a direct lookup misses every TNL-
        // zone. Confirmed via live capture while walking a road route between two named
        // cities: ids "0399"/"0405" arrived, and clusters.json only had "TNL-399" (the
        // "0405" side isn't in this data dump at all — a genuine content gap, not a bug).
        private Tuple<string, ClusterColor> LookupCluster(string id)
        {
            string key = ResolveClusterKey(id);
            if (key == null) return null;
            Cluster c = clusterList[key];
            return Tuple.Create(c.DisplayName, c.ClusterColor);
        }

        // MistsUseStaticEntrance request: the next Mists cluster within 30 s uses this choice.
        public void RecordMistEntranceChoice(bool lethal)
        {
            lock (localPlayer)
                mistTracker.RecordEntranceChoice(lethal, DateTime.UtcNow);
        }

        private string ResolveClusterKey(string id)
        {
            if (clusterList == null || string.IsNullOrEmpty(id))
                return null;

            if (clusterList.ContainsKey(id))
                return id;

            if (id.Length > 0 && id.All(char.IsDigit) && int.TryParse(id, out int numericId))
            {
                string tnlKey = "TNL-" + numericId;
                if (clusterList.ContainsKey(tnlKey))
                    return tnlKey;
            }

            return null;
        }

        private void UpdateChests()
        {
            try
            {
                var clusterData = localPlayer.DynamicClusterData;
                
                // we need to know cluster color to get the correct chest, but it is TODO
                
                if (clusterData != null)
                {
                    var chests = new List<string>();

                    clusterData.TemplateInstances?
                        .ForEach(instance =>
                        {
                            // dirty, but should work

                            var template = TemplateData.GetTemplate("DEAD", instance.TemplateName) ??
                                           TemplateData.GetTemplate("RED", instance.TemplateName) ??
                                           TemplateData.GetTemplate("GREEN", instance.TemplateName) ??
                                           TemplateData.GetTemplate("NONE", instance.TemplateName);

                            if (template != null)
                            {
                                var foundChests = template.TilesRoot?.LayerGroups?
                                    .Where(layerGroup => layerGroup.Layers != null)
                                    .SelectMany(layerGroup => layerGroup.Layers)
                                    .Where(layer => layer.Tiles != null && instance.Layers.Contains(layer.Id))
                                    .SelectMany(layer => layer.Tiles!)
                                    .Select(tile => GetChest(tile.Name))
                                    .Where(e => e != null)
                                    .ToList();
                                
                                if (foundChests != null)
                                {
                                    chests.AddRange(foundChests);
                                }
                            }
                        });
                    
                    localPlayer.Chests = chests;
                }
            }
            catch (Exception)
            {
                Console.Error.WriteLine("Can't update chests");
            }
        }

        private static string GetChest(string name)
        {
            var type = name.Contains("BOOKCHEST")
                ? "Book"
                : name.Contains("LOOTCHEST")
                    ? "Loot"
                    : null;

            if (type == null)
            {
                return null;
            }

            var rarity = name.Contains("_LEGENDARY")
                ? "Legendary"
                : name.Contains("_RARE")
                    ? "Rare"
                    : name.Contains("_UNCOMMON")
                        ? "Uncommon"
                        : name.Contains("_STANDARD")
                            ? "Standard"
                            : "Unknown";

            return type + " - " + rarity;
        }

        public void UpdateClusterObjectives(Dictionary<int, ClusterObjective> clusterObjectives)
        {
            lock (localPlayer)
            {
                localPlayer.CurrentCluster.ClusterObjectives = clusterObjectives;
            }
        }

        public void UpdateClusterTimeCycle(DateTime timeCycle)
        {
            lock (localPlayer)
            {
                localPlayer.CurrentCluster.TimeCycle = timeCycle;
            }
        }

        public void UpdateInfo(int id, string nickname, string guild, string alliance, Faction faction,
            Vector2 position)
        {
            lock (localPlayer)
            {
                localPlayer.Id = id;
                localPlayer.Nickname = nickname;
                localPlayer.Guild = guild.Length > 1 ? guild : "!!!!";
                localPlayer.Alliance = alliance.Length > 1 ? alliance : "!!!!";

                localPlayer.Faction = faction;

                localPlayer.IsStanding = true;
                localPlayer.Position = position;
            }
        }

        public void Move(Vector2 position, Vector2 newPosition, float speed, DateTime time)
        {
            lock (localPlayer)
            {
                localPlayer.IsStanding = (localPlayer.Position - position).Magnitude() <= 0.05;
                localPlayer.Position = position;
                localPlayer.Speed = speed;
                localPlayer.Time = time;
                localPlayer.NewPosition = newPosition;
            }
        }

        public void SetFaction(int id, Faction faction)
        {
            lock (localPlayer)
            {
                if (localPlayer.Id == id)
                    localPlayer.Faction = faction;
            }
        }

        public void SyncPosition()
        {
            lock (localPlayer)
            {
                if (localPlayer.IsStanding) return;

                Vector2 posDiff = localPlayer.Position - localPlayer.NewPosition;

                if (posDiff == Vector2.Zero) return;

                localPlayer.Position -= posDiff * (float)((DateTime.UtcNow - localPlayer.Time).TotalSeconds /
                                                          (posDiff.Magnitude() / (localPlayer.Speed / 10)));
            }
        }
    }
}