# Cluster (Map) Tracking — How the Radar Knows Where You Are

## Summary

The overlay's top-left map name is driven by `LocalPlayerHandler.ChangeCluster(id, dynamicClusterData, isAuthoritative)`
([Radar/GameObjects/LocalPlayer/LocalPlayerHandler.cs](Radar/GameObjects/LocalPlayer/LocalPlayerHandler.cs)),
fed by **four packet sources**, registered together in [Radar/Init.cs](Radar/Init.cs).
The design is a hybrid: it borrows the "trust the Response opcodes that carry the
destination id" priority model from
[github.com/Nouuu/Albion-Online-OpenRadar](https://github.com/Nouuu/Albion-Online-OpenRadar)'s
`web/scripts/core/EventRouter.js`, but keeps this project's own live-capture-verified
fallback signal instead of dropping it — see "Why opClientPerformanceStats is still here"
below for why the pure OpenRadar approach regressed to a permanent "Unknown" map name here.

| Source | Photon code | Authoritative? | Fires on | Gives correct id? |
|---|---|---|---|---|
| `JoinResponseOperationHandler` | Response, opJoin (2) | Yes | Character login, and (per OpenRadar) every cluster-to-cluster transition | Yes, immediately — carries the **destination** id |
| `ChangeClusterEventHandler` | Response, opChangeCluster (41) | Yes | Zone-server reconnects: portals, travel points | Yes, immediately |
| `GetClusterMapInfoRequestHandler` | Request, opGetClusterMapInfo (197) | Yes | Inconsistent — not every session | Yes, when it fires |
| `ClientPerformanceStatsRequestHandler` | Request, opClientPerformanceStats (299) | **No — fallback only** | Every ordinary zone-to-zone walk | Reports the zone you just **left**, one transition behind |

## Priority mechanism: authoritative vs. fallback

`LocalPlayerHandler` tracks `lastAuthoritativeChangeUtc` and a `NonAuthoritativeGracePeriod`
(currently 4 seconds):

- Calls from the three **authoritative** sources always apply immediately and refresh that
  timestamp.
- Calls from the **non-authoritative** `ClientPerformanceStats` source are ignored outright
  while now `−` `lastAuthoritativeChangeUtc` is inside the grace period — i.e. right after an
  authoritative source has just confirmed the real destination cluster. Once the grace period
  lapses (no authoritative source has fired for a while), `ClientPerformanceStats` is trusted
  again as a fallback so the displayed name never gets permanently stuck.

This directly targets the original bug report: `ClientPerformanceStats`'s lagged "previous
zone" id was winning a race against the correct, fresh id from Join/ChangeCluster whenever it
happened to arrive afterward on the wire (handler dispatch order across different opcodes is
not guaranteed). Now it structurally can't win that race for several seconds after a trusted
update.

## Why opClientPerformanceStats is still here

An earlier revision removed `opClientPerformanceStats` entirely, matching OpenRadar's
`EventRouter.js` (which drives its map purely off `Join`/`ChangeCluster` Responses and never
references `OperationCodes.ClientPerformanceStats`). In live testing here that regressed the
overlay's map name to a permanent **"Unknown"** — i.e. in this project's environment, Join/
ChangeCluster/GetClusterMapInfo alone were not firing reliably enough to ever populate a
cluster id. `opClientPerformanceStats` was restored as the documented fallback (see the
original findings below), but now demoted to non-authoritative so it can supplement instead
of fight the correct sources.

- **opClientPerformanceStats (299)** is the client's periodic performance-telemetry report,
  and it happens to tag itself with a cluster id at key `0` — likely for server-side
  aggregation, not as a deliberate "current zone" API. It fires reliably right at every zone
  crossing, which makes it the only source empirically confirmed (via live capture across
  two separate zone pairs, e.g. Thetford/Willowsigh Marsh and Lymhurst Portal/Watchwood
  Grove) to track ordinary walking in this project's testing. Its one structural limitation:
  the id it reports is the cluster the player just **left**, not the one just entered. There
  is no companion field carrying the destination — the full parameter table was dumped and
  checked. Closing that one-transition gap would require correlating the player's live
  position against per-zone world geometry, which doesn't work here: each Albion cluster has
  its own local coordinate system (see `ao-bin-dumps/cluster/world.json`'s `@origin`/`@size`
  per cluster), so a raw coordinate isn't comparable across zones without already knowing
  which zone you're in — chicken-and-egg. A real fix would need a Photon proxy (MITM) rather
  than passive sniffing; see the "Known Constraints" section of the OpenRadar repo above, an
  actively maintained reference implementation that hits the same wall.
- **opChangeCluster (41) as a Response** does carry the new cluster id at parameter key `0` —
  but only fires for a genuine reconnect to a different zone server (portals, black-zone
  travel points, hellgates) in this project's own capture sessions; empirically it wasn't
  enough on its own for ordinary open-world walking here. (OpenRadar's own EventRouter.js
  treats it as a secondary confirmation alongside Join, not the sole source, for the same
  reason.)
- **opChangeCluster (41) as a Request** looked promising at first (it fires reliably, with a
  string parameter) but turned out to be an unrelated use of the same opcode: the client
  reporting proximity to a hideout/tunnel entrance. Using it for "current cluster" actively
  mislabeled the map and wrongly wiped the radar's entity lists. That handler existed briefly
  and was removed — if you're tempted to re-add it, don't; see git history for
  `ChangeClusterRequestHandler.cs`.
- **opGetClusterMapInfo (197)** does carry the correct id at key `0` when it fires, but
  empirically doesn't fire every session or on every transition — kept as a harmless bonus
  authoritative signal, not something to depend on alone.

If a future game update makes Join/ChangeCluster fire reliably enough on their own (matching
what OpenRadar's source implies should already be true), `ClientPerformanceStats` can likely
be dropped again — but do that by shortening `NonAuthoritativeGracePeriod` toward "always
suppressed" and confirming the map name never regresses to "Unknown" over a long live session
first, rather than deleting the handler outright.

## `LocalPlayerHandler.ResolveClusterKey` — id format quirks

`jsons/clusters.json` mixes two key conventions:

- Most Royal Continent zones: a bare, zero-padded 4-digit id (`"0004"`, `"0203"`).
- ~400 procedurally-named road/Avalonian zones: a `"TNL-"` prefix with **no**
  leading zero on the number (`"TNL-399"` = "Setent-In-Qinsum").

The wire protocol only ever sends the bare padded number. `ResolveClusterKey`
tries the id as-is first, then retries with a `"TNL-"` prefix (stripping the
padding) before giving up and showing "Unknown". A genuine "Unknown" after
that means the id isn't in `jsons/clusters.json` under either format — that's
a data-completeness gap (the game adds zones faster than static dumps get
refreshed), not a code bug. `web/ao-bin-dumps/zones.json` from the OpenRadar
project above is a fresher alternative source worth diffing against if this
becomes a recurring complaint.

If the map name is showing "Unknown" **for every single zone**, that's a different symptom
than the data-completeness gap above — it means none of the four sources in the table are
ever resolving a valid id at all. Check for `[ChangeCluster] id='...' NOT FOUND in
clusterList` (via `ParseErrorLogger`) vs. `[ChangeCluster] ignoring non-authoritative id=...`
vs. no `[ChangeCluster]` log lines whatsoever in the console — each points at a different
layer (data gap, grace-window suppression working as intended, or packets never reaching the
handlers at all) and needs a fresh live capture to diagnose further.

## KeySync (unrelated tangent, worth remembering)

While chasing this, `jsons/indexes.json`'s `"KeySync"` entry was found stale
(`598`, which now maps to `evJournalAchievementProgressUpdate` — an achievement
tracker, not a XOR key) and corrected to `600` (`evKeySync`, verified against
both a Go stringer-generated index table and OpenRadar's own constant). The
fix is harmless to keep, but it did **not** restore player/mob position
decryption — that event's payload appears to travel through Photon's own
encrypted channel (`flags == 1` in `PhotonParser.ReceivePacket`), which this
passive sniffer deliberately skips. Getting real-time coordinates would need
the same Photon-proxy approach called out above, not a different event code.
