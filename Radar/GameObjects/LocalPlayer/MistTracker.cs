using System;

namespace VRise.Radar.GameObjects.LocalPlayer
{
    /// <summary>Result of resolving a Mists cluster id.</summary>
    public sealed class MistResolution
    {
        public string OriginId { get; set; }
        public string OriginName { get; set; }
        public bool? Lethal { get; set; }
        public ClusterColor Color { get; set; }
        public string DisplayName { get; set; }
    }

    /// <summary>
    /// Works out which open-world zone a Mists instance was entered from, and whether it is
    /// lethal, so the radar can name it ("Mist of X") and pick the right PvP colour instead of
    /// treating every Mist the same.
    ///
    /// Ported from OpenRadar's web/scripts/core/EventRouter.js (applyMapChange,
    /// consumePendingMistChoice, resolveMistOriginId, the MistsUseStaticEntrance branch of
    /// onRequest) and web/scripts/data/ZonesDatabase.js (setMistOverride). Differences:
    ///  * Colour: B only has City / Default / Black, no "red". OpenRadar turns a Mist entered
    ///    from a red zone into black; that rule cannot be expressed here (red and yellow zones
    ///    are both Default in clusters.json), so only an explicit lethal choice or a Black
    ///    origin gives Black.
    ///  * OpenRadar lets a Mist inherit "safe" from a safe origin, which silences threat alerts.
    ///    Mists allow PvP, so here a Mist is never City: it stays Default (B's previous
    ///    behaviour for every Mist) unless it resolves to Black.
    ///  * No persistence across app restarts (OpenRadar keeps it in sessionStorage).
    ///  * OpenRadar also treats MistsPlayerJoinedInfo [2]/[3] as a map change; B's handler
    ///    reads that event differently ([5] = time cycle) and its event code differs from
    ///    OpenRadar's (519 vs 521), so that path is not ported.
    /// Not thread-safe: LocalPlayerHandler calls it under lock(localPlayer).
    /// </summary>
    public sealed class MistTracker
    {
        // Same values as OpenRadar (MIST_CHOICE_TTL_MS / MIST_CHAIN_TTL_MS).
        public static readonly TimeSpan ChoiceTtl = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan ChainTtl = TimeSpan.FromMinutes(30);

        private const string PlainMistPrefix = "@MISTS@";
        private const string AbbeyPrefix = "@MISTSDUNGEON@";

        private DateTime? pendingChoiceAt;
        private bool pendingChoiceLethal;

        private string activeMistId;
        private string activeOriginId;
        private bool? activeLethal;
        private DateTime activeAt;

        public static bool IsPlainMist(string id) =>
            id != null && id.StartsWith(PlainMistPrefix, StringComparison.Ordinal);

        public static bool IsAbbey(string id) =>
            id != null && id.StartsWith(AbbeyPrefix, StringComparison.Ordinal);

        /// <summary>The player used a static Mists entrance (lethal or not).</summary>
        public void RecordEntranceChoice(bool lethal, DateTime now)
        {
            pendingChoiceAt = now;
            pendingChoiceLethal = lethal;
        }

        /// <summary>
        /// Called on every cluster change. Returns null for non-Mists clusters (and forgets
        /// all Mists state, like OpenRadar's clearAllMistOverrides).
        /// </summary>
        /// <param name="lookup">Resolves an open-world cluster id to (name, colour), or null.</param>
        public MistResolution OnClusterChanged(string previousId, string newId,
            Func<string, Tuple<string, ClusterColor>> lookup, DateTime now)
        {
            bool plain = IsPlainMist(newId);
            bool abbey = IsAbbey(newId);

            if (!plain && !abbey)
            {
                pendingChoiceAt = null;
                ClearActive();
                return null;
            }

            bool chainFresh = activeMistId != null && now - activeAt <= ChainTtl;
            string originId = null;
            bool? lethal = null;

            if (plain)
            {
                lethal = ConsumeChoice(now);

                if (IsAbbey(previousId))
                {
                    // Leaving a Knightfall Abbey back into its Mist: same origin as before.
                    if (chainFresh)
                    {
                        originId = activeOriginId;
                        lethal = lethal ?? activeLethal;
                    }
                }
                else if (IsPlainMist(previousId))
                {
                    // Mist -> Mist: carry the origin over.
                    if (activeMistId == previousId)
                    {
                        originId = activeOriginId;
                        lethal = lethal ?? activeLethal;
                    }
                }
                else if (!string.IsNullOrEmpty(previousId))
                {
                    originId = previousId;
                }

                activeMistId = newId;
                activeOriginId = originId;
                activeLethal = lethal;
                activeAt = now;
            }
            else if (chainFresh)
            {
                // Entering an Abbey: inherit from the Mist it was entered from. Does not
                // replace the active Mist, so leaving the Abbey can restore it.
                originId = activeOriginId;
                lethal = activeLethal;
            }

            return Resolve(originId, lethal, abbey, lookup);
        }

        private bool? ConsumeChoice(DateTime now)
        {
            if (pendingChoiceAt == null)
                return null;

            bool fresh = now - pendingChoiceAt.Value <= ChoiceTtl;
            pendingChoiceAt = null;
            return fresh ? pendingChoiceLethal : (bool?)null;
        }

        private void ClearActive()
        {
            activeMistId = null;
            activeOriginId = null;
            activeLethal = null;
        }

        private static MistResolution Resolve(string originId, bool? lethal, bool abbey,
            Func<string, Tuple<string, ClusterColor>> lookup)
        {
            var origin = string.IsNullOrEmpty(originId) ? null : lookup(originId);
            string originName = origin?.Item1;

            ClusterColor color;
            if (lethal == true) color = ClusterColor.Black;
            else if (lethal == false) color = ClusterColor.Default;
            else color = origin?.Item2 == ClusterColor.Black ? ClusterColor.Black : ClusterColor.Default;

            string displayName = abbey
                ? (originName != null ? $"Knightfall Abbey (Mist of {originName})" : "Knightfall Abbey")
                : (originName != null ? $"Mist of {originName}" : "Mists Dungeon");

            return new MistResolution
            {
                OriginId = origin != null ? originId : null,
                OriginName = originName,
                Lethal = lethal,
                Color = color,
                DisplayName = displayName
            };
        }
    }
}
