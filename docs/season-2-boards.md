# Season 2: boards, version gate and the one-time migration

> History. Season 3 (1.5.0) replaced these native boards with new ones (`LeaderboardGeneration` 4): see `docs/leaderboards.md`,
> "Season 3 console checklist". The ids below are Season 2's (`SeasonConfig.Season2BoardIds`).

Code: `Pause/Assets/Scripts/Core/SeasonConfig.cs` (the one config spot), `Core/Season2Migration.cs` (the migration),
`UI/Season2Popup.cs` (the message), test `Editor/Tests/Season2MigrationTest.cs`.

**Season 2 has its own Play Games boards; Game Center keeps its boards; the in-game shared (Firestore) board keeps
each player's row and tags it with a season.**

| Board | Play Games (Season 2) | Play Games (Season 1, history) | Game Center |
|---|---|---|---|
| Top Score | `CgkIopqxqbAPEAIQRQ` "Top Score (Season 2)" | `CgkIopqxqbAPEAIQRA` | `me.hapticgate.pause.top_score` |
| Power-Ups | `CgkIopqxqbAPEAIQRg` "Power-Ups (Season 2)" | `CgkIopqxqbAPEAIQQg` | `me.hapticgate.pause.boosted_runs` |

`SeasonConfig.PlayGamesBoardIds` holds the new Play Games ids (created and published in Play Console);
`SeasonConfig.Season1BoardIds` keeps the Season 1 ids for history. `GameCenterBoardIds` are the existing boards
(`Season1BoardIds.GameCenter*`), and `GameCenterBoardsCreated` is `true`: **the iOS app has never been released
(1.1.6 never left "Prepare for Submission"), so it launches with 1.2.0 and its Game Center boards never held a
score.** They already start empty, so no new Game Center boards are needed. The release gate in `BuildScript`
(`SeasonConfig.ReleaseProblems`) still runs: a placeholder Play id, `GameCenterBoardsCreated` false, or a version code
below `SeasonConfig.Season2VersionCode` blocks a release build.

What that means:
* **Play Games is reset by new boards.** Season 2 runs go only to the Season 2 boards; older builds keep writing to
  the Season 1 boards, which stay in Play Console as history (the native screen lists both).
* **Game Center starts empty** because iOS ships for the first time with this release.
* **The in-game shared board keeps its rows.** It is our own Firestore, so instead of new collections every row says
  which season wrote it (step 3). A player's first Season 2 run replaces their Season 1 row; a player who never plays
  Season 2 keeps their row and score, shown with an **S1** badge. (The panel's **ALL / S2 / S1** filter was removed on 2026-11-29; every season is in one order.)
* **The device's own score records** (local bests, queues, submitted marks) are wiped once
  (`Season2Migration.WipeLocalScores`, board generation 3), so nothing from Season 1 is offered to a Season 2 board.

## What you need to do

### 1. Play Console (Android): done

"Top Score (Season 2)" (`CgkIopqxqbAPEAIQRQ`) and "Power-Ups (Season 2)" (`CgkIopqxqbAPEAIQRg`) are created and
published, and their ids are in `SeasonConfig.PlayGamesBoardIds`. Keep the Season 1 boards; you may rename them to
"(Season 1)".

### 2. App Store Connect (iOS): nothing

Keep `me.hapticgate.pause.top_score` and `me.hapticgate.pause.boosted_runs`. iOS has never been released, so they
hold no scores and Season 2 is their first season.

### 3. Firebase: deploy the rules and indexes (shared board)

The shared board keeps **one set of collections for every season**: `main` and `power` (`SeasonConfig.SharedMain` /
`SharedPower`), one row per player. The `s2_main` / `s2_power` split is retired (it never shipped; the rules close
those names like any other collection). Each row now carries an optional `season` int:

* A row written by an older build (1.1.x and before) has no `season` and reads as **Season 1**.
* Every write from this build carries `season: 2` (`SeasonConfig.CurrentSeason`).
* **The first Season 2 write for a player replaces the row**, even when it is lower than their Season 1 best
  (`SharedBoardMerge.Apply`; the device also ignores a Season 1 submitted record, so that first run is always sent).
* **Later Season 2 writes are best-of** within the season, as before.
* **A write without `season`, or with a lower one, never replaces a higher-season row.** An old 1.1.x client still
  in the wild is a Season 1 writer: the rules refuse its write over a Season 2 row (and its own client merge would
  just keep trying; it is refused every time, parks after 8 refusals, and never changes the row). The Season 2 client
  also refuses to write over a newer-season row itself.
* Players who never play Season 2 keep their row, score and name; the panel shows them with an **S1** badge on the
  ship cell. Season 2 rows have no badge.

`firebase/firestore.rules` enforces it server-side (`seasonOk`): on an update, `season` (absent = 1) may not go down,
and a lower best is allowed only when `season` goes up; otherwise every best must improve, as before. `season` is
optional on create and update (old clients), an int 1..99 when present. Everything else (owner-only writes, the doc
shape, platform tied to the sign-in provider, the 15 s interval, public reads with `limit <= 25`) is unchanged.
`firebase/test-vectors.json` has the season cases (checked by the emulator test and by `SharedLeaderboardTest`).

(The season filter described in this paragraph and the next was removed from the game on 2026-11-29: the client no
longer runs `season` queries and `FirebaseSharedBoard.ScanCap` is gone. The six season indexes stay in
`firebase/firestore.indexes.json`, deployed and READY when read on 2026-12-07, but unused by the game.)

The season filter's S2 view is `where season == 2` plus the tab's order, which needs six new composite indexes
(`season` + `score`, `season` + `dust` + `score`, `season` + `worlds` + `score`, on `main` and `power`). The S1 view
cannot be a query (Firestore cannot match a missing field), so it reads the unfiltered order and keeps the Season 1
rows, scanning at most 100 rows a load (`FirebaseSharedBoard.ScanCap`). Deploy both **before** the release goes live:

```bash
cd firebase
npx firebase deploy --only firestore:rules,firestore:indexes --project <your project id>
```

Wait until the six new composite indexes show **Enabled** (Firebase console > Firestore > Indexes); the S2 filter
fails until then (ALL and S1 work at once). The website keeps reading `main`: it now shows both seasons mixed; filter
on `season == 2` for a Season 2 page (rows without `season` are Season 1).

### 4. The release itself

* `SeasonConfig.Season2VersionCode` is `10035` (the current `AndroidBundleVersionCode` 10034, + 1). In
  release-android step 3, **confirm it**: if the release gets another version code, set the constant to that code
  in the same version-bump PR. The build refuses a version code below the constant.
* iOS: `CFBundleVersion` defaults to the Android version code (`BuildScript.IosReleaseBuildNumber`), so it is
  at or above the threshold too.
* Check after install on a test device with an old save: the Season 2 message shows on the home screen with the
  refunded amount, the ships and colours are stock, the dock balance went up, the in-game (shared) leaderboard still
  lists the player's Season 1 row with an S1 badge until their first Season 2 run replaces it (the SEASON chip that
  cycled ALL / S2 / S1 was removed on 2026-11-29). Play Games shows the new Season 2 boards (empty at first) next to the Season 1 ones.

## How it works

### Who is migrated

At launch (`LeaderboardRunTracker.Init`, before the leaderboards or the cloud save read anything):

| Device save | Result |
|---|---|
| stamped season 2, or last version code at or above `Season2VersionCode` | untouched |
| no marker (every current player: the marker is new) **and** save data (progress or the finished tutorial) | migrated once, message flagged |
| last version code below the threshold, with save data | migrated once, message flagged |
| no save data (fresh install) | stamped season 2, no refund, no message |

The device keeps `season_current`, `season_lastVersionCode` and `season_s2Refunded`. The cloud save carries the same
three markers (`ProgressSnapshot.season`, `lastVersionCode`, `season2Refunded`). A blob without the `season` field,
which every save written before Season 2 is, reads as Season 1. Older builds drop the new fields when they rewrite a
blob, but they keep `leaderboardSeason` (merged by max since 2026-11-26). Board generation 3 there still marks the save
as Season 2, with the refund already granted.

### What resets and what is kept

Reset (bought with star dust): every dust ship (the starter stays), every colour and Special (Paragon's too: they
cost 50,000 dust each), and with them the weapon level, skin hearts and drone slots they unlock. The flown ship goes
back to the starter (an owned Paragon stays flown if it was) and every hull to its stock colour. Boosters (Dust x2,
Hazard Clear, Homing Atoms, Atom Rush) go to 0 held. Scores: best score, best speed, the route bests, the native and
shared queues, submitted marks and caches. Play Games gets new boards; Game Center's never held a score (see the top).

Reset (a fresh start): the atlas log's discovery records, that is every enemy, elite, boss, hazard, pickup and atom
discovered, every song heard and backdrop seen, their NEW marks and tab dots, the killed-by / hurt-by tallies, the
combo (fusion) log and its dot, and the last-stand replay (the kill cam of a best score, which resets). The worlds
go back to Space, as on a fresh install: worlds reached, the world a run resumes in, and the START WORLD pick with
its one-time hint. What unlocks from worlds reached re-locks with it:
* the START WORLD setting in the dock (it unlocks once Frost is reached);
* the atlas log's Worlds entries and the portal entry;
* the title screen's backdrop worlds (only worlds reached are shown);
* each planetfall plays again as a first arrival.
No world or world unlock is sold for real money, so none of this is kept.

Kept: the star dust balance (the refund is added to it), Paragon and Remove Ads (real money), dust-pack purchase
tokens, the tutorial flag, achievements (unlocks, claims, counters, and the achievements tab's "seen" marks; a
"world reached" or atlas log achievement stays unlocked, so already-claimed dust is not paid again), play time,
settings, sign-in and account links, and the shared-board sharing switch and name. The atlas log reward marks
(`codexPaid`, `codexBackPaid`) are kept as well, because they stop an entry from paying its star dust twice. An
entry paid in Season 1 pays nothing when it is found again. An entry found but never collected has its reward to
collect again once it is found again. Atlas Log entries that read live progress follow it: Ships (the starter and Paragon after the reset), Worlds
(reset with the worlds), and the Pilot's Log (always open).

The message's small line says: "YOUR JOURNEY STARTS AGAIN FROM SPACE. SHIPS, COLOURS, BOOSTERS AND THE CODEX START
FRESH. ACHIEVEMENTS ARE KEPT."

### Refund

The game has no reliable lifetime "dust spent" total. The `spent` achievement counter misses boosters, purchases made
outside the menus, and everything bought before it existed. So the refund is computed from what the save owns, at
today's prices:

```
spent  = sum of shopingShips.Prices[id] for each owned dust ship   (starter and Paragon: 0)
       + sum of ShipSkins.PriceOf(id, skin) for each owned skin      (first colour 50, Paragon 50,000)
       + (Dust x2 bought, legacy + 5 min) x 600 + Hazard Clear bought x 200
       + (Homing bought, legacy + 5 min) x 1,000 + Atom Rush bought x 500
refund = floor(spent x 65 / 100)          balance = balance + refund
```

The dev console logs it as
`[Season2] migrated this device ...: dust A -> B (+R = 65% of S spent: ships .., skins .., boosters ..); ships [..] -> [..]; ...`.

### Cloud merges (once per account)

`CloudSync.Reconcile` merges through `Season2Migration.Merge`:

| Local | Cloud | Result |
|---|---|---|
| Season 2 | Season 2 | the usual `ProgressMerge` rules; `season2Refunded` ORed |
| fresh device | Season 1 | merged as Season 1, then migrated once (refund, message) |
| Season 2, migrated on this device at launch | Season 1 (same account) | the Season 1 merge that save would have had is replayed: the cloud side's dust delta, plus 65% of what only the cloud side owned |
| Season 2, refund granted | Season 1 (an old device uploaded again) | Season 2 wins the economy, selections, scores, atlas log and worlds: the Season 1 side is reset first, so it adds only what is kept (achievements, atlas log reward marks, Paragon, Remove Ads). No refund. |
| Season 2, never had Season 1 data | Season 1 account | separate histories: both balances, one refund |

`season2Refunded` is never cleared and merges by OR, so no device and no merge can grant the refund twice.

## Risks and limits

* A build older than 2026-11-26 (before `leaderboardSeason` existed), still installed on a second device, can
  rewrite the cloud save without any Season 2 marker. A Season 2 device then treats it as Season 1 and strips it
  (no refund: its own `season2Refunded` stays). A brand-new device restoring that blob would migrate it again. That
  needs three things at once, so it is unlikely; force-updating old builds would close it.
* Old builds also union their Season 1 ships, codex and worlds back into the cloud save when they merge. A Season 2
  device then strips them again, but the old device itself still shows them.
* The last-stand replay is a file on the device, so a Season 1 replay on a device that never runs the Season 2 build
  is not touched.
* Prices are today's tables. Ships 03-15 were rescaled once, so a very early buyer's refund follows the new price.
* The shared board's S1 filter is the unfiltered order with the Season 1 rows kept (100 rows scanned at most per
  load), so a Season 1 row far below many Season 2 rows may not show under S1; it still shows under ALL. (No longer
  applies: the filter was removed on 2026-11-29.)
* An old build that has never synced can still CREATE a new Season 1 row for a player with no row yet (it is shown
  with the S1 badge, and replaced by that player's first Season 2 run).
