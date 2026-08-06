# Cluster (Map) Tracking — How the Radar Knows Where You Are

## Summary

The overlay's top-left map name is driven by `LocalPlayerHandler.ChangeCluster(id)`
([Radar/GameObjects/LocalPlayer/LocalPlayerHandler.cs](Radar/GameObjects/LocalPlayer/LocalPlayerHandler.cs)),
fed by **three independent packet sources**, registered together in
[Radar/Init.cs](Radar/Init.cs). None of them alone covers every situation — that's
by design, not an oversight.

| Source | Photon code | Fires on | Gives correct id? |
|---|---|---|---|
| `ChangeClusterEventHandler` | Response, opChangeCluster (41) | Zone-server reconnects: portals, travel points | Yes, immediately |
| `GetClusterMapInfoRequestHandler` | Request, opGetClusterMapInfo (197) | Inconsistent — not every session | Yes, when it fires |
| `ClientPerformanceStatsRequestHandler` | Request, opClientPerformanceStats (299) | Every ordinary zone-to-zone walk | Reports the zone you just **left**, one transition behind |

## Why three sources, and why the lag on #3

This took a long live-capture session to pin down, because the same numeric
opcode can mean different things depending on message direction, and the game
updates its wire format often enough that hardcoded event/operation codes drift.

- **opChangeCluster (41) as a Response** does carry the new cluster id at
  parameter key `0` — but only fires for a genuine reconnect to a different
  zone server (portals, black-zone travel points, hellgates). It never fires
  for simply walking across an open-world border into an adjacent tile, since
  that stays on the same Photon session.
- **opChangeCluster (41) as a Request** looked promising at first (it fires
  reliably, with a string parameter) but turned out to be an unrelated use of
  the same opcode: the client reporting proximity to a hideout/tunnel entrance.
  Using it for "current cluster" actively mislabeled the map and wrongly wiped
  the radar's entity lists. That handler existed briefly and was removed —
  if you're tempted to re-add it, don't; see git history for
  `ChangeClusterRequestHandler.cs`.
- **opGetClusterMapInfo (197)** does carry the correct id at key `0` when it
  fires, but empirically doesn't fire every session or on every transition —
  kept as a harmless bonus signal, not something to depend on.
- **opClientPerformanceStats (299)** is the client's periodic
  performance-telemetry report, and it happens to tag itself with a cluster id
  at key `0` — likely for server-side aggregation, not as a deliberate
  "current zone" API. It fires reliably right at every zone crossing, which
  makes it the only source that actually tracks ordinary walking. Its one
  structural limitation: the id it reports is the cluster the player just
  **left**, not the one just entered (confirmed by cross-referencing multiple
  zone pairs, e.g. reporting "Lymhurst Portal" right after arriving at
  "Watchwood Grove", and vice versa on the way back). There is no companion
  field carrying the destination — the full parameter table was dumped and
  checked. Closing that one-transition gap would require correlating the
  player's live position against per-zone world geometry, which doesn't work
  here: each Albion cluster has its own local coordinate system (see
  `ao-bin-dumps/cluster/world.json`'s `@origin`/`@size` per cluster), so a
  raw coordinate isn't comparable across zones without already knowing which
  zone you're in — chicken-and-egg. A real fix would need a Photon proxy
  (MITM) rather than passive sniffing; see the "Known Constraints" section of
  https://github.com/Nouuu/Albion-Online-OpenRadar, an actively maintained
  reference implementation that hits the same wall.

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
