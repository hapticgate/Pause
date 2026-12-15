# Season 3: the shared scoreboard starts fresh (1.5.0)

Code: `Pause/Assets/Scripts/Core/SeasonConfig.cs` (`BoardSeason`, `ArchiveSeason`, the archive collections),
`Core/Leaderboards/Shared/SharedLeaderboardService.cs` (`MigrateBoardSeason`, the season-best backfill, per-season
reads), `FirebaseSharedBoard.cs` (the `season == 3` query and the archive), `UI/Leaderboard/LeaderboardFullView.cs`
(the S3 | S2 switch). Firebase: `firebase/firestore.rules`, `firebase/firestore.indexes.json`,
`firebase/copy-season2-archive.js`. Tests: `SharedLeaderboardTest` (Seasons), `LeaderboardSettingsTest` (Seasons),
`firebase/rules.test.js`, `firebase/copy-season2-archive.test.js`, `firebase/test-vectors.json`.

**Season 3 is a scoreboard season only.** It resets the in-game (shared, Firestore) leaderboard and nothing else.

| What | Season 3 |
|---|---|
| Shared board (in-game, Firestore) | fresh: every player starts Season 3 with no score on it |
| Season 2 scores | kept, frozen, in the S2 view (VIEW ALL's S3 / S2 switch) |
| Lifetime rounds played | stay lifetime (carried over into the Season 3 row) |
| Progress, star dust, ships, colours, boosters, codex, worlds, achievements, tutorial | untouched |
| `SeasonConfig.CurrentSeason` (the game season: economy, codex song pay ids, IAP ledger, cloud-save markers, `Season2Migration`) | stays **2** |
| Native Play Games / Game Center boards | untouched (`LeaderboardGeneration` stays 3) |

`SeasonConfig.CurrentSeason` couples the economy reset with the scoreboard (bumping it would re-open the codex songs'
star dust, move the IAP ledger's season and the refund markers), so Season 3 has its own number:
`SeasonConfig.BoardSeason = 3`, read only by the shared board.

## How it works

### Writes

* Every write from 1.5.0 carries `season: 3`. The rules (unchanged for `main` / `power`) already let a higher season
  replace a row once, even lower (`seasonOk`), and never let a lower one write over it. So a player's **first Season 3
  score replaces their Season 2 row** in `main` / `power`; later Season 3 writes are best-of.
* **1.4.x and older clients** write `season: 2` (or nothing: Season 1). Over a Season 3 row they are refused by the
  rules (the old client parks after 8 refusals; its own merge refuses too). They can still create or improve a Season 2
  row for a player who has not played 1.5.0: that row is not on the Season 3 board (the S3 view filters `season == 3`).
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

* **S3** (the default everywhere): `main` / `power` `where season == 3`, ordered by the tab's number (the season
  composite indexes, deployed since Season 2 and READY). The own row shows only when it is a Season 3 row: a player
  with no Season 3 score has none ("NO SCORE YET" in VIEW ALL).
* **S2**: the frozen archive `s2_main` / `s2_power`, unfiltered (its Season 1 rows have no `season` field; they keep
  the S1 badge there). Own row from the archive.
* Each season has its own cached page: the live one keeps the key it always had (`sharedlb_cache_<t>_<c>`), the archive
  adds `_a2`.
* **UI.** The panel shows the S3 board and says `SEASON 3` on the line under the tabs (with the age or the Power-Ups
  note after a `·`). VIEW ALL adds an **S3 | S2** switch at the end of the tab row (two 96-unit plates, the tabs'
  80 + 2 x 10 touch target, the selected one lit). It opens on S3 every time. The status line reads `SEASON 3`, or
  `SEASON 2 · FINAL STANDINGS`.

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
Filter on `season == 3` for a Season 3 page; read `s2_main` for the Season 2 standings.

DELETE MY DATA deletes the player's rows in all four collections (`SeasonConfig.AllSharedCollections`); the rules let
only the owner delete their own archive row.

## Next season

Bump `SeasonConfig.BoardSeason`, add the archive of the season it ends (collections, rules block, indexes, copy
script, `BoardSeasons`), and run the copy before the release. Leave `CurrentSeason` alone unless the economy resets too.
