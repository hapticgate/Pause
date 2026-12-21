# Season 3 (1.5.0): a fresh scoreboard and a one-time economy reset with a star dust refund

The first half of this page is the scoreboard (the shared Firestore board). **The second half, "The economy reset", is the
one-time reset of purchases and records with a refund, exactly like Season 2** (`SeasonConfig.CurrentSeason` is now 3).

Code: `Pause/Assets/Scripts/Core/SeasonConfig.cs` (`BoardSeason`, `ArchiveSeason`, the archive collections),
`Core/Leaderboards/Shared/SharedLeaderboardService.cs` (`MigrateBoardSeason`, the season-best backfill, per-season
reads), `FirebaseSharedBoard.cs` (the unfiltered live query and the archive), `UI/Leaderboard/LeaderboardFullView.cs`
(the S3 | S2 switch). Firebase: `firebase/firestore.rules`, `firebase/firestore.indexes.json`,
`firebase/copy-season2-archive.js`. Tests: `SharedLeaderboardTest` (Seasons), `LeaderboardSettingsTest` (Seasons),
`firebase/rules.test.js`, `firebase/copy-season2-archive.test.js`, `firebase/test-vectors.json`.

**On the scoreboard side, Season 3 resets the in-game (shared, Firestore) leaderboard.** The economy reset is below.

| What | Season 3 |
|---|---|
| Shared board (in-game, Firestore) | never empty: every player's latest row. **Every Season 3 row ranks above every older (S2 / S1) row**; each group is ordered by the tab's number, and the ranks run on (#1..n for Season 3, then the older rows). A player who has not played Season 3 keeps their Season 2 row, badged **S2**, below all Season 3 rows until their first Season 3 score replaces it (then the badge is gone) |
| Season 2 final standings | also kept, frozen, in the S2 view (VIEW ALL's S3 / S2 switch): it still holds the Season 2 score of players who have since moved to Season 3 |
| Lifetime rounds played | stay lifetime (carried over into the Season 3 row) |
| Progress, star dust, ships, colours, boosters, codex, worlds | reset once by the economy reset below (refunded) |
| Achievements, Remove Ads, Paragon, dust packs bought, settings, sign-in | kept (see below) |
| `SeasonConfig.CurrentSeason` (the game season: economy, atlas log song pay ids, IAP ledger, cloud-save markers, `Season2Migration`) | **3** |
| Native Play Games / Game Center boards | NEW boards, empty (`LeaderboardGeneration` 4; the owner creates them: `docs/leaderboards.md`, "Season 3 console checklist"). Season 2's boards stay in the stores as history |
| Device score records (local bests, queues, submitted marks) | wiped once (`Season2Migration.WipeLocalScores`) |

`SeasonConfig.CurrentSeason` (the economy's) and `SeasonConfig.BoardSeason` (the shared board's, read only by it) are
separate numbers that happen to both be 3 now; a later scoreboard-only season can move `BoardSeason` alone again.

## How it works

### Writes

* Every write from 1.5.0 carries `season: 3`. The rules (unchanged for `main` / `power`) already let a higher season
  replace a row once, even lower (`seasonOk`), and never let a lower one write over it. So a player's **first Season 3
  score replaces their Season 2 row** in `main` / `power`; later Season 3 writes are best-of.
* **1.4.x and older clients** write `season: 2` (or nothing: Season 1). Over a Season 3 row they are refused by the
  rules (the old client parks after 8 refusals; its own merge refuses too). They can still create or improve a Season 2
  row for a player who has not played 1.5.0: that row stays on the Season 3 board, badged S2, and follows their 1.4.x improvements until they play 1.5.0.
* `rounds` is lifetime: the season-up write carries the server's count over (`SharedBoardMerge.Apply`, `roundsOk`).

### The device, once (`SharedLeaderboardService.MigrateBoardSeason`, from `Install` at launch)

Stamped by `sharedlb_board_season = 3`. It clears the device's shared-board **queue** (`sharedlb_pending`: a queued
Season 2 run must not go up as a Season 3 score), its **record of the server row** (`sharedlb_submitted`) and the
cached pages. It keeps the unsent rounds (`sharedlb_rounds`: lifetime) and the uid binding.

**Backfill.** SYNC NOW, or a new Firebase uid, used to queue the device's native marks and saved best. Those keep
their bests across seasons (the native boards are not reset), so they would put a Season 2 score on the Season 3 board.
The backfill now offers only `sharedlb_season_best`: the best runs this device finished in the board season (recorded
for every run that passes the usual gates, whatever the sharing switch says).

### Reads

* **S3** (the default everywhere): `main` / `power`. Every player is on it once. Season 3 rows show plainly; a row from an
  older season (S2, or S1 with no `season` field) shows the small **S2** / **S1** badge (`LeaderboardPanel.PastSeason`, the
  badge style the board already had, no new frames). **Ranking (changed with the last-seen PR): Season 3 rows first, then every
  older row**, each group ordered by the tab's own number (score; dust or worlds, then score, then document id). The rank
  numbers run on across the two groups (S3 rows #1..n, then the S2 / S1 rows n+1...), so a Season 2 row never outranks a
  Season 3 row however high its old score was. "YOUR RANK" is the rank in the same order (the own row's place among the rows
  held; an own row off the first page has no number, as before). Season 1 rows have no `season` field and no query can order
  by a missing field, so the order is two queries with **no schema change and no new index**:
  group 1 = `where season == 3` ordered by the tab (the existing `season,score` / `season,dust,score` / `season,worlds,score`
  composites in `firestore.indexes.json`: required, do not prune them); group 2 = the unfiltered query ordered by the tab, skipping the
  Season 3 rows client-side (a few extra reads, one per Season 3 row, only on the first page of the older rows;
  `FirebaseSharedBoard.CollectGroup`). A page that crosses the boundary just continues with the next group. The cursor carries
  the row's season (`SharedCursor.season`) so the next page starts in the right group (`SharedBoardLimits.RankGroup`).
  The own row is the player's Season 2 row (badged, in the older group) until their first Season 3 score replaces it.
* **S2**: the frozen archive `s2_main` / `s2_power`, unfiltered (its Season 1 rows have no `season` field; they keep
  the S1 badge there). Own row from the archive.
* Each season has its own cached page: the live one keeps the key it always had (`sharedlb_cache_<t>_<c>`), the archive
  adds `_a2`.
* **UI.** The panel shows the S3 board (S2 rows badged) and says `SEASON 3` on the line under the tabs (with the age or the Power-Ups
  note after a `·`). VIEW ALL adds an **S3 | S2** switch at the end of the tab row (two 96-unit plates, the tabs'
  80 + 2 x 10 touch target, the selected one lit). It opens on S3 every time. The status line reads `SEASON 3`, or
  `SEASON 2 · FINAL STANDINGS`. The **S3 | S2 switch is kept**: S2 is the frozen final standings, the only place a player who
  has moved on to Season 3 still shows their Season 2 score (and Season 1-only rows keep their S1 badge there).
* **Rules: unchanged.** `main` / `power` already held every player's row; `seasonOk` still lets a Season 3 write replace
  a Season 2 row once and never lets a 1.4.x write (`season: 2`) overwrite a Season 3 row.

## Firebase: what to deploy and run (nothing is deployed by the PR)

Order relative to the 1.5.0 release:

1. **Before 1.5.0 is live anywhere** (any time after merge): deploy the rules and indexes.

   ```bash
   cd firebase
   npx firebase deploy --only firestore:rules,firestore:indexes --project <project id>
   ```

   The rules change only adds the two read-only archive collections; `main` / `power` are unchanged, so 1.4.x keeps
   working exactly as before. Indexes: four new composites on `s2_main` / `s2_power` (`dust,score` and
   `worlds,score`); wait for **Enabled**. The S3 view's `season` indexes already exist.

2. **Just before the 1.5.0 rollout starts** (after step 1 is fine, before any 1.5.0 player writes): copy the archive.

   ```bash
   cd firebase
   gcloud auth application-default login            # an account with Firestore access to the project
   node copy-season2-archive.js --project <project id>          # dry run: counts, writes nothing
   node copy-season2-archive.js --project <project id> --apply  # the copy
   ```

   It copies every row of `main` / `power` whose season is 1 or 2 into `s2_main` / `s2_power`, field for field, and
   skips rows already in Season 3. It never deletes. Running it again later is safe: it refreshes the rows still in
   Season 2 (a 1.4.x client may improve them) and keeps the archived copy of every player who moved to Season 3.

3. Release 1.5.0. Optionally run step 2's `--apply` once more a few days in, to pick up late 1.4.x Season 2 scores.

What happens out of order:

* **Rules deployed after 1.5.0 ships:** the S2 view is refused (permission denied): VIEW ALL shows "CAN'T REACH THE
  RANKINGS" with RETRY on S2. S3 and all uploads work (they need nothing new).
* **Indexes not yet Enabled:** S2's DUST and WORLDS sorts fail the same way until they are; S2 SCORE works.
* **Copy run after 1.5.0 players started writing:** every player whose first Season 3 score is already in has lost
  their Season 2 row from `main` / `power`, so it is not in the archive. Run the copy before the rollout.
* **Copy never run:** the S2 view is an empty board ("NO SCORES YET").

The website reads `main`: it now shows Season 3 rows and the Season 2 rows of players who have not played 1.5.0, mixed.
`main` now holds every player's latest row (Season 3, or Season 2 until they play it): filter on `season == 3` for Season 3 rows only; read `s2_main` for the Season 2 standings.

DELETE MY DATA deletes the player's rows in all four collections (`SeasonConfig.AllSharedCollections`); the rules let
only the owner delete their own archive row.

## Next season

Bump `SeasonConfig.BoardSeason`, add the archive of the season it ends (collections, rules block, indexes, copy
script, `BoardSeasons`), and run the copy before the release. Leave `CurrentSeason` alone unless the economy resets too
(then follow "The economy reset" below: bump `CurrentSeason` and `SeasonXVersionCode`, nothing else in the migration).

---

## The economy reset (Season 3 = a second Season 2)

Code: `Core/Season2Migration.cs` (the class keeps its Season 2 name; it is the one-time season reset and runs once per
season), `Core/SeasonConfig.cs` (`CurrentSeason`, `Season3VersionCode`, `EarnedRefundPercent`, the message),
`Billing/IapDustLedger.cs` (`SeasonRefund`), `UI/Season2Popup.cs` (the message), `CloudSave/ProgressSnapshot.cs`
(`refundedSeason`). Tests: `Season2MigrationTest` (the Season 3 cases: `Season3Reset`, `Season3FreshInstall`,
`Season3CrashMidReset`, `Season3CloudMerges`, `Season3Refund`), `IapDustLedgerTest`, `AtlasLogPayoutTest`
(songs re-open), `DustOfferTest` (the policy constants). The Season 2 rules, tables and risks in
`docs/season-2-boards.md` apply unchanged; this section is what differs.

### Who is reset, once

At launch (`LeaderboardRunTracker.Init` -> `Season2Migration.RunAtBoot`, before anything reads progress):

| Device | Result |
|---|---|
| stamped season 3, or last version code at or above `SeasonConfig.Season3VersionCode` (10042 = 1.5.0) | untouched |
| stamped season 2 (or none: Season 1), last version code below 10042, with save data | reset once, refund, message |
| no save data (a fresh install) | stamped season 3, no refund, no message |

A Season 1 save that skipped Season 2 goes straight to Season 3 with one refund (computed on what it owns). The cloud
save carries `season`, `lastVersionCode`, `refundedSeason` (new; `season2Refunded` is Season 2's mark and stays set
forever, so only `refundedSeason >= 3` says Season 3's refund was paid) and `iapResetSeason`. `CloudSync.Reconcile`
merges through the same `Season2Migration.Merge` as in Season 2 (table in `season-2-boards.md`, read "Season 1" as
"Season 2" and "Season 2" as "Season 3"): a reinstall that restores a Season 2 cloud save is reset once; a Season 3 save is
never reset again; an old device uploading its Season 2 save later is stripped to what is kept and gets no second refund.

### What resets, what is kept

Reset (the same list as Season 2, `Season2Migration.ResetToStock` and friends): every dust ship (the starter stays),
every colour and Special with the weapon level, hearts and drone slots they unlock, **the limit-break steps (extra
hearts / dock drones)**, the flown ship (back to the starter; an owned Paragon stays flown), the boosters, best score and
speed and the score records / queues / caches, the atlas log's discoveries (so **every atlas log song's star dust re-opens**: its
pay id is tagged `@s3`, `AtlasLogPayout.SongPayId`), worlds back to Space, the tutorial (the cold open and the
first-time hints play again, as in Season 2).

Kept (real money and what is not progress): **Paragon, Remove Ads, every dust pack bought** (`IapDustLedger`, lifetime
unchanged, `iapResetSeason` moves to 3 so the next reset counts packs from zero), the star dust balance (the refund is
added), achievements and their claims, the atlas log reward marks (an entry already paid pays nothing twice), settings,
play time, sign-in, the shared-board name and sharing switch.

Drones and modules in 1.5.0 are run-time (picked in a run, never saved), so nothing was bought with star dust there;
the dust-bought drone progress that exists is the **limit-break drone slots**, which the reset takes back and
refunds like the rest. A later 1.5.x feature that sells something for star dust must add it to
`Season2Migration.SpentOf` and `ResetToStock` before it ships.

### Refund formula

```
spent    = owned dust ships + owned colours + limit-break steps + boosters bought, at today's price tables (unchanged)
money    = min(spent, dust bought with real money since the last reset)        (IapDustLedger.SinceResetDust)
refund   = money x 100%  +  floor((spent - money) x 65 / 100)                  (SeasonRefund.For)
balance  = balance + refund
```

A save with no dust packs in the ledger gets exactly Season 2's `floor(spent x 65 / 100)`. Real-money dust that was
spent comes back in full (the `SeasonRefund` policy the dust offer shipped with); `SeasonConfig.EarnedRefundPercent` was
60 in that policy and is **65** here, so the rate the user asked for is the one constant. Premium ships (Paragon) cost
no dust and are kept. The `Spent` breakdown and the formula are logged on the device:
`[Season2] migrated this device ...: dust A -> B (+R = 100% of the real-money dust + 65% of the rest of S spent ...)`.

### Exactly once, crash safe

* `RunAtBoot` **journals first**: the pre-reset save (`season_s1Backup`, the copy the cloud merge replays later) and
  `season_migrationPending = 1` are written to disk before anything changes. Everything after is computed from that copy
  and applied as absolute values, so a launch that dies at any point replays the same reset from the journal and ends in
  the same state: the refund is never lost and never paid twice. The pending mark is cleared in the same save as the
  stamp (`season_current = 3`, `season_refundedSeason = 3`).
* The refund mark merges by max across devices and is never lowered; a device on an account switch takes the incoming
  account's value (`CloudSync`). Reinstall without a cloud save has nothing to refund (no data).
* Known limit (as in Season 2): a build older than the IAP ledger (1.3.x and before) that rewrites a Season 3 cloud blob
  drops `refundedSeason` and `iapResetSeason`; a brand-new device restoring only that blob would reset it once more.
  Later builds keep both.

### Known limits (reviewed, accepted)

* **A 1.4 client on another phone can write over a Season 3 cloud save.** The cloud schema is unchanged, so 1.4 reads and
  re-uploads the save (its merge unions its Season 2 ships and scores back in). Same limit as Season 2; the refund cannot
  be paid twice (`iapResetSeason` 3 counts as settlement evidence even when 1.4 drops `refundedSeason`), but the stale
  purchases can return until that phone updates. Closing it needs a schema bump that makes 1.4 read-only (a product call:
  1.4 would stop syncing) or the forced-update gate.
* **A phone that took its Season 2 refund but whose cloud copy is still Season 1** is replayed against Season 3 as one
  "previous season": the retired Season 1 ships are charged against the newer balance and refunded at 65%. Needs the
  cloud save untouched since Season 1; not worth a per-season journal.
* A message pending for account A is dropped (not shown to B) when a sign-in switches to account B; A's balance already
  holds the refund.

### The message

The Season 2 popup is reused (`Season2Popup`: shown on the home screen once the cloud has settled, never again once
dismissed): "SEASON 3", "Welcome to Season 3! Your stardust has been refunded and the scoreboard has been reset for the new
season.", the amber line "+N STARDUST REFUNDED" with the amount, and the small note (journey restarts from Space, ships,
colours, upgrades, boosters and Atlas Log start fresh, achievements are kept). `Season2Popup.ShowBreakdown` (the line-by-line
view) stays available for previews.

### Native boards: new boards, the owner creates them

Like Season 2, Season 3 resets the store boards with NEW boards (`SeasonConfig.LeaderboardGeneration` 4): Play Games
"Top Score (Season 3)" / "Power-Ups (Season 3)" and Game Center `me.hapticgate.pause.top_score_s3` / `boosted_runs_s3`
(iOS is live now, so unlike Season 2 its boards need replacing too). The exact console steps are in
`docs/leaderboards.md`, "Season 3 console checklist". They were created on 2026-12-20 and their ids are in `SeasonConfig`; `SeasonConfig.ReleaseProblems` refuses a release build if
an id is ever a `PLACEHOLDER_` string again or `GameCenterBoardsCreated` is false. The device's own score
records are wiped by the reset like in Season 2 (`WipeLocalScores`, `LeaderboardService.MigrateSeason`), so nothing from
Season 2 is offered to a Season 3 board. Old boards stay in the stores' own screens; 1.4.x keeps writing to them.

### Release step

`SeasonConfig.Season3VersionCode` is **10042** (1.5.0, `AndroidBundleVersionCode`). If the release ships with another
code, set the constant to it in the version-bump PR (`BuildScript` refuses a build below it). The `release-android`
skill's Season 2 line still says Season2VersionCode: it is Season3VersionCode now.
