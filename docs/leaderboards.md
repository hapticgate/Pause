# Leaderboards

Season 3 (1.5.0) uses NEW native boards: the checklist is "Season 3 console checklist" below. Older status text follows (it describes the Season 2 boards, now history).

Status (as of 2026-12-07, Season 2): **live on Android once the Play Games project is published** (the boards exist as drafts in the `me.hapticgate.pause` project,
Cloud project 528367766818; Review and publish is still to do; that sentence predates the launch: on 2026-12-07 the game is public on both stores and the code submits to the Season 2 boards, which `docs/season-2-boards.md` records as created and published in Play Console, not verifiable by command). **iOS: both boards have an id** (Season 2: `me.hapticgate.pause.top_score` and `boosted_runs`; Season 3 replaced them with `_s3` boards), and both exist in App Store Connect (created 2026-11-20 / 2026-11-21); Game Center achievements are live too (`AchievementIds.IosIdsConfirmed = true`).

**2026-10: the Top Speed board is retired.** Speed is now capped at HUD 35 (`SpeedRamp.Cap`,
`docs/speed-and-loops.md`), so a best speed ranks nothing. The board is gone from the table, nothing
is submitted to it, and a value an older build left queued under `top_speed` is dropped the next time
the queue is sent. See "Top Speed (retired)" below.

**2026-11-08: the native boards are just two, Top Score and Boosted (Power-Ups).** The native Star Dust (`run_star_dust`) and Worlds
(`furthest_world`) boards are retired: nothing is submitted, queued, backfilled or read back for them on Play Games or Game Center. Dust,
worlds, ship, hearts and pauses are metadata on those rows (the score tag already carries them). Only the shared Firebase board can still
be sorted by dust or worlds. The old Play Console boards can't be deleted: after the release they are **hidden in Play Console** and left
unused (see "Retired Star Dust and Worlds boards" below). Board ids and `Season` are unchanged; the new boards and the Season bump come
later, after release. (They came with Season 2, see "Season reset" below.)

## Shared board

A cross-platform Firebase board (live on Android and iOS builds, SDK imported and rules deployed; rows from both platforms were on the board when read on 2026-12-07; dormant in the Editor and Mac) sits next to the store boards: see `docs/shared-leaderboard.md`.

## Architecture

All code is in `Pause/Assets/Scripts/Core/Leaderboards/`, and the panel is in `Scripts/UI/Leaderboard/`.

| Piece | Role |
|---|---|
| `ILeaderboardPlatform` | One store: `Submit`, `LoadTopScores(board, timeScope, count)`, `LoadPlayerCentered`, `LoadPlayerScore`, `ShowNativeUI(board or null = all)`, `IsAvailable`, `IsSignedIn`, `SignIn`. Takes platform ids. Each callback fires exactly once. |
| `PlayGamesLeaderboards` | Android. GPGS v2: `ReportScore`, `LoadScores` with `LeaderboardStart.TopScores` / `PlayerCentered`, the `Public` collection and a `LeaderboardTimeSpan`, plus `LoadUsers` for names. |
| `GameCenterLeaderboards` | iOS. `Social.ReportScore`, and `Social.CreateLeaderboard()` with `userScope` / `timeScope` / `range`, then `LoadScores`. It shows the native screen with `GameCenterPlatform.ShowLeaderboardUI`. Game Center has no "around me" query, so player-centered loads read the player's rank first. |
| `NullLeaderboards` | Editor, Mac and everything else. Never available. |
| `FakeLeaderboards` | Tests and previews. Runs in memory, with switches for signed-out, failing and deferred (loading) states. `Demo()` gives sample data. |
| `LeaderboardPlatforms.CreateForPlatform()` | Picks the platform from `Application.platform`, the same way `PlayerAccounts` does. |
| `LeaderboardBoards` | **The board table**: logical id, Android id, iOS id, name, description, sort order, formatter and run metric. |
| `LeaderboardService` | The submission pipeline, the loading done for the panel, and native UI. `Instance` can be swapped out in tests. |
| `LeaderboardRunTracker` | Added at runtime when `gameS1` loads. It tracks the run score (`RunScore.Total`), star dust, the worlds cleared (`RunScore.Parts.worldCount`) and the pauses left (`score.pauseCounter`), and calls `SubmitRun` when the run ends. No gameplay script or scene references it. |
| Power-Ups board | See "Power-Ups board" below: boosted runs only, ranked by score, columns in the tag. |
| `LeaderboardPanel` | The in-game panel, opened by the home screen's Leaderboard button (`startMenu` calls `LeaderboardPanel.OpenHome`; the old Options → LeaderBoard button, `leaderboard.pull_up_leaderboard`, is gone and its slot is CREDITS). It's built at runtime on its own overlay canvas, so `leaderboardS3.unity` is unchanged. |

Sign-in still belongs to `CloudSync`/`IPlayerAccount`. The interactive sign-in is `AccountLink.SignIn`
(this panel's SIGN IN through `SocialBridge.Authenticate`).
`SocialBridge.SignedIn` is raised on every successful sign-in, and the service flushes its queue when it
fires. While the player is signed out in Pause (`AccountLink.Disconnected`, Pause's own disconnect, now without a UI),
`LeaderboardService.SignedIn` is false: nothing is sent, and the panel shows its signed-out state.

### Boards

The table order is the panel's tab order: **Top Score** is the primary board and comes first. The table (`LeaderboardBoards.All`) holds **two** boards, Top Score and Boosted. The panel's DUST and WORLDS columns are descriptors in `LeaderboardBoards.SharedOnlyColumns` (no store ids, so never enabled, submitted or queued).

| Logical id | Name | Android id | iOS id | Sort | Format | Status |
|---|---|---|---|---|---|---|
| `top_score` | Top Score | "Top Score (Season 3)" (`CgkIopqxqbAPEAIQRw`, `SeasonConfig.PlayGamesBoardIds`; Season 2 was `CgkIopqxqbAPEAIQRQ`, Season 1 `CgkIopqxqbAPEAIQRA`) | `me.hapticgate.pause.top_score_s3` (Seasons 1-2: `me.hapticgate.pause.top_score`) | higher is better | integer with thousands separators (`RunScore.Total`, see `Scripts/Core/Scoring/ScoreRules.cs`) | enabled on Android and iOS |
| ~~`top_speed`~~ | ~~Top Speed~~ | (retired) | (retired) | | | **retired** (2026-10, the speed cap): not in the table, `LeaderboardBoards.RetiredSpeedBoard` only names it so old queues drop it |
| ~~`run_star_dust`~~ | ~~Star Dust~~ | ~~`CgkIopqxqbAPEAIQPw`~~ | (never created) | | | **retired native board** (2026-11-08): not in `All`. The id survives only as the DUST column / shared-board id (`LeaderboardBoards.DustColumn`, no store ids, never enabled) and as the name the device migration drops |
| ~~`furthest_world`~~ | ~~Worlds~~ | ~~`CgkIopqxqbAPEAIQQA`~~ (console name "Furthest Loop") | (never created) | | | **retired native board** (2026-11-08), same as above (`WorldsColumn`) |
| `boosted_runs` | **Boosted** (Power-Ups board) | "Power-Ups (Season 3)" (`CgkIopqxqbAPEAIQSA`; Season 2 was `CgkIopqxqbAPEAIQRg`, Season 1 `CgkIopqxqbAPEAIQQg`) | `me.hapticgate.pause.boosted_runs_s3` (ASC reference name "Boosted (Season 3)", BEST_SCORE, high to low, integer; Seasons 1-2: `me.hapticgate.pause.boosted_runs`) | higher is better | integer with thousands separators (`RunScore.Total`) | enabled on Android and iOS |

**Worlds cleared (value and label; used for the shared board and the row cells now).** The submitted number is the TOTAL worlds the run cleared, across loops (one loop = the 7-world cycle).
A world is *cleared* when its portal / planetfall / the last world's lift-off is flown, the same event that pays the world-cleared points
(`WorldManager.Advance` -> `RunScore.OnWorldCleared`; counted in `RunScore.Parts.worldCount`, only while the run is scoring). Entering a
world is not clearing it, so the achievement counters (`OnWorldEntered`, `OnWorldCleared`, `OnLoop`) are untouched. A run that cleared 0 is
never offered (`LeaderboardBoard.minValue` = 1, the store board's lowest score).

The label is derived from the stored number alone (`LeaderboardBoards.FormatWorlds`): `LOOP L · WORLDS N` with
`L = max(1, ceil(N / W))` (`WorldsPerLoop` W = 7, and 8 once Spire is live from Season 3 (`WorldManager.SpireLive`; user 2026-12-20: Spire counts as world 8), pinned to the live world count by a test; a row keeps the scale of the season that wrote it: `LeaderboardBoards.WorldsPerLoopFor(season)` is 7 for Seasons 1 and 2, whatever the live chain, and the live chain for Season 3 on, and the row cell passes the row's season (`LeaderboardBoard.Format(value, season)`). The stored value is the raw count of worlds cleared, so nothing is migrated) and the word
`WORLD` when N == 1, `WORLDS` otherwise: 1 -> `LOOP 1 · WORLD 1`, 2 -> `LOOP 1 · WORLDS 2`, 5 -> `LOOP 1 · WORLDS 5`,
7 -> `LOOP 1 · WORLDS 7` (loop 1 complete), 8 -> `LOOP 2 · WORLDS 8`, 14 -> `LOOP 2 · WORLDS 14`, 15 -> `LOOP 3 · WORLDS 15`. With Spire live (W = 8): the Worlds count runs 1..8 on a first pass, 8 -> `LOOP 1 · WORLDS 8` (loop 1 complete), 9 -> `LOOP 2 · WORLDS 9`, 17 -> `LOOP 3 · WORLDS 17`; the store-side `furthest_world` range (retired native board, never created) would be 1..8 if it were ever revived. The panel
draws the two halves on two lines (no dot glyph needed). Rank is the number itself (higher is better; ties are the store's order).

*Local migration.* `LeaderboardService.MigrateRetiredBoards` (run at every `Install`, replacing the old `MigrateWorldsBoard`) removes the device's
queued and confirmed marks for `run_star_dust` and `furthest_world` from both score tables. A mark is only a "this device already sent it" note
or a queued send; with no usable board they would never go out, and `Flush` would also drop a stale queue entry for an unusable board. Local bests are per route
(score), not per board, so nothing else needs dropping. `SyncNow`, the account backfill and `Offer` all go through `Usable(board)`, so the retired
ids are refused everywhere. The worlds / dust numbers of past runs still reach the shared board through the score tag of the Top Score mark.

*Store clamp.* The Play Console board has no highest limit (lowest 1). Should a store board ever carry an upper limit, a value above it is refused: the read-back shows the old value, the client keeps the
value queued and the local best, retries with the usual backoff, and after `MaxRejectedSends` (8) refused sends logs a warning and stops sending that
board for the session (opening the panel or the next launch tries once more). Nothing crashes and no other board is affected.

A board is **enabled on a platform when that platform's id is filled in** (`LeaderboardBoard.EnabledOn`): Android needs only its Play Games id,
iOS only its Game Center id. A board with no id on the running platform gets no header or tab, nothing submitted and nothing queued.

### Submission rules

* **Which boards:** a boosted run feeds only the Power-Ups board, any other run only the other boards (see "Power-Ups board").
* **When:** at run end. That covers death, and also leaving a run early (Menu/Replay/Back) or
  backgrounding the app, but in those cases only when the run beat the local best score
  (`BestScore`). (The best speed and the old `leaderboard_highest_speed_reached`
  call are gone with the speed board.)
* **Improvement only:** an offer is dropped unless it beats both the last value this device submitted
  to that board and the value already waiting to be sent.
* **Queue:** accepted offers are saved straight away in PlayerPrefs under
  `LeaderboardService.PendingKey` (`leaderboards_pendingScores`). The queue holds one best value per
  board. The last submitted values are kept under `LeaderboardService.SubmittedKey`. Both are
  **device-local** and deliberately left out of the cloud save, because the store already keeps each
  player's best.
* **Debounce:** the queue is sent `DebounceSeconds` (2 s, unscaled) after the last offer. It's also sent
  as soon as sign-in succeeds. A send that fails stays queued for the next sign-in or offer. If a better
  score arrives while a send is in flight, it is kept and sent afterwards.
* **Confirm before done:** the Play Games plugin answers "ok" to a submit at once, even when the server
  later refuses the score. So after every send the player's own entry is read back
  (`LeaderboardService.Judge`) and the value only moves from the queue to `SubmittedKey` once the board
  holds it or better. A refused or unreadable result stays queued and is retried with growing delays
  (`BackoffSeconds`: 3, 10, 30, 90, then 300 s).
* **Account binding and backfill:** `BoundPlayerKey` records which store player the submitted marks
  belong to. On the first Flush for a new player, marks of another player are dropped, marks of an
  unknown owner (written by older builds) go back into the queue, and the saved best score
  (`RunScore.SavedBest`) is offered once. Blocked while developer mode or the
  tutorial is active (nothing sent, binding left for later). Star dust and Worlds have no saved
  best besides the marks, so only marks cover them.
* **Silent sign-in on resume:** `LeaderboardRunner.OnApplicationFocus` retries a failed launch sign-in
  (`AccountLink.RetrySilentOnResume`, at most once a minute, never after SIGN OUT) and flushes the queue.
* **Never from developer mode or the tutorial.** Nothing is offered while `DeveloperUnlocks.Enabled` is
  on, because unlocked ships and a picked start world aren't fair. Nothing is offered from practice runs
  either: the tutorial scene, a tutorial replay, or any run before the tutorial is done. That's the same
  rule as `score.PaysRealDust`. Queued scores from earlier real runs are still sent.
* **Non-blocking:** every store call is async and fire-and-forget. Gameplay never waits on one.

### Panel states

The states are signed out (with a one-tap interactive sign-in), loading, empty, error/offline (with
retry), unavailable (no store on this device), no boards configured, and populated. Populated shows the
top 10, a "your rank" row that appears even outside the top 10 (Kaneda red), and **VIEW ALL**, which
opens the store's own screen. The panel follows `docs/art-style.md`: flat chamfered cel plates,
`INK` contours, one hard offset shadow, the red title slab, and Orbitron with an ink stroke.

## Power-Ups board

A second native board (the fourth when it was added), **Boosted** (logical id `boosted_runs`; this page calls it the Power-Ups board), holds the runs that used a paid **booster**. It is the other half of an exclusive split:

* A run that used a booster is submitted **only** to Power-Ups. Any other run is submitted **only** to Top Score (its dust and worlds ride in the tag). Paragon runs follow the same split as every other ship.
* "Booster" means the Shop boosters (`Boosters.cs`) **Dust x2**, **Hazard Clear**, **Homing Atoms**, **Chest Haul** and **Rare Finds** (Atom Rush is not one of them). Ship powers, ultimates, in-run pickups and the double-dust ad are not boosters.
* **Chest Haul and Rare Finds** (bits 16 and 32) count for any run that spent the charge. The score tag keeps `u` at 1..15 and writes these two in their own letter `c` (1 = Haul, 2 = Finds), which older builds skip.
* **The shared (Firebase) Power-Ups board does not take them yet.** The deployed `firestore.rules` accept `run.powerUps` 1..15 only, so the client sends only those bits (`LeaderboardRunTag.SharedPowerAll`): a run whose only boosts are Haul / Finds appears on the store's native Power-Ups board but not on the shared one; with another booster or a Rez too it appears on both, without the Haul / Finds icons. It never reaches a main board. To close this: widen the rule to 1..63, deploy, then raise `SharedPowerAll` to `PowerAll`.
* A run counts as boosted when Dust x2 was active on at least one unfrozen frame of real flight (`Boosters.RunDustUsed`, set in `Boosters.Tick`, so it stays set when the time runs out mid-run), or when a Hazard Clear charge fired (`HazardClear.UsedThisRun > 0`), or when Homing Atoms time was spent the same way (`Boosters.RunHomingUsed`). Owning booster time or a held charge does not count. `LeaderboardRunTracker` latches the bits for the run (`powerUps`: 1 = Dust x2, 2 = Clear, 4 = Homing) at every sample, so they cannot reset mid-run.
* A **paid Rez revive** (docs/revive-rez.md) counts like a booster: `LeaderboardRunTag.PowerRevive` (bit 8) makes the run `PoweredUp`, so it goes only to Power-Ups (row label `REZ`). An **ad revive** adds nothing and stays on the normal boards.
* Routing lives in `LeaderboardService.SubmitRun`: `board.poweredUpOnly != run.PoweredUp` skips the board. The live "NEW RECORD" popup (`NewRecordTracker.Poll`) applies the same split.
* **Live on Android and iOS:** `LeaderboardBoards` has the Play Console id (through `SeasonConfig`: `CgkIopqxqbAPEAIQRg` for Season 2, `CgkIopqxqbAPEAIQQg` in Season 1) and the Game Center id `me.hapticgate.pause.boosted_runs`, so the board is Usable on both and a boosted run submits to it on either store. A board with an empty id on a store is still not Usable there and does **not** fall back to the normal boards (tested with a table that has no id). On iOS Game Center has no score tag, so other players' rows show the score only and the own row is filled from the device record (same as Top Score).

**Ranking and columns.** Ranked by run score (`RunScore.Total`), higher is better. Play Games keeps one sort value per board, so the row's other columns ride in the score tag (`LeaderboardRunTag`): `s<ship>h<hearts>e<end>p<pauses>k<skin>` as before, then `d<star dust in hundredths>w<worlds cleared>u<bits>`, e.g. `s7h4e2p3k2d123456w12u3` (every normal-board tag now also carries `d`, `w` and `r`, see "Unified panel"). The columns therefore show the stats of the player's **best-scoring powered-up run**, not separate bests for dust and worlds. Star dust is everything the run earned, booster doubling included (the Star Dust board still ranks dust without the booster's share). Longest tag an in-range run writes: 32 characters (dust clamps at 999,999,999 hundredths, worlds at 9999); the widest string the parser accepts is 42; the Play Games limit is 64 (`PowerUpsLeaderboardTest` pins both). Old tags keep parsing (no columns) and a reader that predates the fields skips them. (Normal-board tags used to carry none of `d`, `w`, `u`; they now carry `d`, `w`, `r` and still never `u`.)

**Panel.** The second tab, **Power-Ups** (behaviour unchanged by the unified panel). Rows show rank, ship, name, `DUST n` over `WORLDS n` (dust reads 999, 1.2K, 12K, 1M; worlds stop at 99), the score (column narrowed to 150 units) and, under it, the power-ups used (`DUST x2`, `CLEAR` or `BOTH`). Hearts and pauses ride on the run line under the name (see "Run line" below); there is no room for side-by-side columns at the narrowest phone (the tab name is short for the same reason). A row with no tag data shows only rank, name and score. Type is 16 units or more, tabs keep their 100-unit tap target, and the screen-fit sheets cover the tab on every test device.

**Local bests, one per route.** `RunScore.SavedBest` banks every ranked run, boosted or not (score rules are unchanged), so the tracker does not use it for leaderboard decisions. `LeaderboardService.LocalBest(false)` (normal, key `leaderboards_bestNormal`, seeded once from the saved best before any boosted run can raise it) and `LocalBest(true)` (key `leaderboards_bestBoosted`, starts at 0) are device-local. A run left early (Menu, Replay, Back, backgrounded) is submitted only when it beats **its own route's** best, so a boosted score never raises the bar for normal runs and a normal best never blocks a boosted run. Death always offers, and the service keeps only improvements. The one-time backfill on account bind offers the normal best to Top Score, never the saved best. A run backgrounded before its first booster is used queues its pre-booster score on the normal boards (an honest unboosted score); once a booster is used, the run's final score goes only to Power-Ups.

*Limits.* After a reinstall, with only the cloud save restored, the normal best is read from `RunScore.SavedBest` (the key is device-local), which could include a boosted score from another device until the first normal run seeds it. Game Center cannot store the columns (see iOS todo in the tracker, section 7): rows of other players are blank there and the player's own row is filled from the device record. (An earlier version of this note said the board had no iOS id and stayed off on iOS; it has the Game Center id `me.hapticgate.pause.boosted_runs`, see above.)

### Play Console: create the Power-Ups board

Play Console, Pause, Play Games Services, Setup and management, Leaderboards, **Add leaderboard**:

* **Name:** Boosted (the game shows its own name on the tab; keep it short, two tabs share the width)
* **Description:** Best score in a run that used Dust x2 or Hazard Clear.
* **Ordering:** Larger is better
* **Score format:** Numeric, 0 decimal places
* **Limits:** lowest 1, no highest limit (no score cap; the game never offers 0). The console board is still an unpublished draft.
* **Tamper protection:** On
* Save, **Get resources**, paste the id into the Android id of the `BoostedRuns` row in `LeaderboardBoards.cs` (done: `CgkIopqxqbAPEAIQQg`), run `AllTests.RunAll`, and publish the Play Games changes. (These steps made the Season 1 board. The store ids now live in `SeasonConfig.cs`, and the Season 2 board is `CgkIopqxqbAPEAIQRg`.)

## Unified panel (two tabs, sortable columns)

The panel has **two tabs**: **MAIN** (non-boosted runs) and **POWER-UPS** (the Boosted board above). MAIN is one table with three columns, **SCORE** (default), **DUST**, **WORLDS**. **Native mode** (Play Games / Game Center fallback) has one store board behind MAIN (Top Score), so it ranks by score only: the DUST and WORLDS headers are drawn **disabled** (greyed, taps ignored, `Button.interactable` false) with the note "SORT DUST / WORLDS ON THE SHARED BOARD" (`LeaderboardPanel.NativeSortNote`, shrunk to 16 units if needed) under the tabs; rows still show dust, worlds, ship, hearts and pauses from the tag. **Shared mode** is unchanged: all three headers sort (one Firebase column each).

* **Sorting loads a board.** Tapping a header calls `SelectBoard(<that column's board>)`: the panel loads THAT store board and shows its real ranks. Rows are never re-sorted on the client (a page is only the top 10 of one stat, so that could show a wrong #1). The active header is marked (red plate with an ink shadow, bone type; the others are card-coloured). A newer tap supersedes an older load (`request` token), so a late answer is ignored. The MAIN tab remembers its last sort across a visit to Power-Ups. The native UI ("VIEW ALL") opens the currently selected board.
* **Each row shows three numbers from one run.** The score tag carries them: every normal-board run writes `d<dust hundredths>w<worlds>r<run score>` after `k` (e.g. `s7h4e2p3k2d123456w12r987654`), whichever of the three boards the row is on, so a row on the Dust or Worlds board knows its score. Powered-up runs still write `d`, `w`, `u` and no `r` (their score is the board value). `r` is capped at 9,999,999,999 (`LeaderboardRunTag.MostScore`). Worst case with every field at its real maximum (`u` and `r` together, which a real run never does) is under 50 characters; the widest string the parser accepts is 53; Play Games allows 64 (`UnifiedLeaderboardTest` pins the maxed normal and Power-Ups runs). Old tags parse (no `r`, `HasRunScore` false); a reader that predates `r` skips it.
* **A sorted cell is the board's own value; the other two come from the tag.** No tag (an old row, or a store that keeps none) shows the board's own value and a dash (`-`) in the other cells. **No backfill, no merging rows across boards.** A tie that carries the run columns replaces an older tag without them (`Supersedes`), so a tied personal best gains its columns; the player's own row is also filled from the device-kept record of the same value (`FillOwnTag`).
* **Cells.** SCORE: full number (`9,000`), compact (`1.2M`) only if the full one does not fit at 16 units. DUST: whole dust in the compact form the Power-Ups rows use (`999`, `1.2K`, `12K`, `1M`). WORLDS: a plain number (no `LOOP L . WORLDS N`). Three 100-unit columns, right-aligned, on the right of the row. Row: rank, ship, name, cells. **Hearts and pauses are not side columns:** with three 100-unit columns the name column at 626.7 units is 546.7 - 130 - 14 - 6 - 300 = 96.7, so two more columns would leave the name about 5 units. They sit on a **run line** under the name instead (below). Type is 16 units or more everywhere. Rows are 52 units on a 58 step so the ten rows still fit the design height under the new 100-unit header band.
* **Tap targets.** Tabs: 80 art + 2 x 10 touch margin. Headers: 48 art + 2 x 26 touch margin = 100 units tall, and each is as wide as its 100-unit column. The ScreenFit `leaderboard` sheet stages every board on every test device and checks the headers, the cells (whole, in their column, aligned, 16 units or more) and the rows on each sort and on the Power-Ups tab.
* **Platforms.** Same on Android and iOS: SCORE live, DUST and WORLDS disabled. **iOS:** Top Score and Boosted both have an id (the POWER-UPS tab shows); Game Center returns no tag for other players, so their rows have only the score (dashes in the other cells) and the own row is filled from the device record. The old plan to give Dust and Worlds Game Center ids is dropped.
* **Tests:** `UnifiedLeaderboardTest` (tags, panel, season), plus the updated `LeaderboardTest` / `PowerUpsLeaderboardTest`.

### Shared board seasons (SEASON chip, S1 badge)

**Season 3 (1.5.0): see `docs/season-3-board.md`** (the scoreboard, and since the economy reset also a second one-time reset with a refund; native boards unchanged). The shared board has its own season number
(`SeasonConfig.BoardSeason = 3`); the panel and VIEW ALL show the Season 3 board by default ("SEASON 3" under the
tabs), and VIEW ALL's **S3 | S2** switch shows the frozen Season 2 archive, where Season 1 rows keep the S1 badge. The
paragraphs below are the Season 2 history.

Shared mode only. The shared board keeps one row per player across seasons, tagged with the season that wrote it
(`docs/season-2-boards.md`, step 3), so the panel:

* **SEASON chip (removed 2026-11-29; kept here as history).** There is no season filter any more: every season's rows are in one order, the `season` equality queries are gone, and `SharedLeaderboardService.Install` forgets the stored filter and its cached pages (`ForgetSeasonFilter`). As it was: the tab row ends in a 150-unit chip (tab height, 80 art + 2 x 10 touch margin, like the tabs) with
  "SEASON" small over the filter in cyan: **ALL** (default), **S2**, **S1**. A tap moves to the next filter and reloads
  (`LeaderboardPanel.NextSeasonFilter` / `SetSeasonFilter`); the choice is kept between opens
  (`SharedLeaderboardService.SeasonFilter`). The tabs share what is left of the row. Each filter has its own cached
  page (`SharedLeaderboardService.CacheKey(table, column, season)`; ALL keeps the old key), and an own upload drops
  every filter's pages. Ranks count within the filter; the own row shows only when it is in the filter (else "NO SCORE
  YET"). The native panel has no chip.
* **S1 badge.** A row written in an earlier season (`LeaderboardEntry.season` below `SeasonConfig.CurrentSeason`)
  carries a small violet "S1" plate (34 x 22 units, 16-unit type) over the ship cell's lower-right corner, so it takes
  no width from the name column (96.7 units at 320 dp, nothing to spare). Current-season rows have no badge.
* **Checks.** `LeaderboardSettingsTest` (chip, cycling, persistence, badges, per-filter cache), `SharedLeaderboardTest`
  (merge, rules mirror, filtered reads), and the ScreenFit `leaderboard-shared` sheet, which stages two in five rows as
  Season 1 and checks the chip and the badges on every device under ALL, S2 and S1. (Written for the chip; since its
  removal on 2026-11-29 the chip and filter parts no longer apply.)

## Season 3 console checklist

Season 3 (2.0.0, version code 10043) resets every board, like Season 2 did. Platform boards cannot be wiped, so Play Games and
Game Center get NEW boards. The shared Firebase board and the device records reset in code (nothing to click). Old seasons stay
viewable: Play Games and Game Center list every board of the game in their own screens, and the in-game board has an S3 | S2 switch.
**Status (2026-12-20): the store boards are created.** The Play Games ids are in `SeasonConfig.PlayGamesBoardIds`
(`CgkIopqxqbAPEAIQRw` Top Score, `CgkIopqxqbAPEAIQSA` Power-Ups) and `GameCenterBoardsCreated` is `true`. The steps below are what was done
and how to redo or verify them; `SeasonConfig.ReleaseProblems` (BuildScript) still refuses a release build if an id turns back into a
`PLACEHOLDER_...` or the flag into `false`.

| Where it resets | How |
|---|---|
| Play Games boards | new boards "Top Score (Season 3)" / "Power-Ups (Season 3)" (`SeasonConfig.PlayGamesBoardIds`) |
| Game Center boards | new boards `me.hapticgate.pause.top_score_s3` / `boosted_runs_s3` (`SeasonConfig.GameCenterBoardIds`) |
| Shared Firebase board | `BoardSeason` 3 (writes carry `season: 3`; the view shows every player's latest row, Season 3 rows first and then a Season 2 row badged S2 until its owner plays Season 3; each row's time label is the player's last login, "SEEN 3D"; Season 2 is also the frozen S2 archive, see `docs/season-3-board.md`) |
| Device score records (local bests, queues, submitted marks) | wiped once at launch: `LeaderboardGeneration` 4 via `Season2Migration.WipeLocalScores` / `LeaderboardService.MigrateSeason` |

### 1. Play Console: Play Games Services, Leaderboards (account "hapticgate", app Pause)

Create two leaderboards (**Add leaderboard**), both with: **Score format** Numeric, 0 decimal places; **Ordering** Larger is better;
**Limits** none (no lowest, no highest); **Tamper protection** On; icon optional.

| # | Name (exact) | Goes into code |
|---|---|---|
| 1 | `Top Score (Season 3)` | `SeasonConfig.PlayGamesBoardIds.TopScore` |
| 2 | `Power-Ups (Season 3)` | `SeasonConfig.PlayGamesBoardIds.BoostedRuns` |

For each: Save, **Get resources**, copy the generated `CgkI...` id into the constant above (done), then **Publish** the Play Games Services changes. Optionally rename the Season 2 boards
"Top Score (Season 2)" / "Power-Ups (Season 2)" (`CgkIopqxqbAPEAIQRQ` / `CgkIopqxqbAPEAIQRg`) so players can tell them apart: keep
them, do not delete or hide them (1.4.x still writes to them, and they are Season 2's standings).

### 2. App Store Connect: Game Center, Leaderboards

Easiest: `python3 -I scripts/appstoreconnect/asc.py leaderboards --apply` creates both with the right settings (idempotent). By hand:
**Features > Game Center > Leaderboards > + > Classic leaderboard > Single leaderboard**, twice:

| # | Reference name | Leaderboard ID (EXACT, cannot change later) | Score format | Submission | Sort | en-US display name |
|---|---|---|---|---|---|---|
| 1 | Top Score (Season 3) | `me.hapticgate.pause.top_score_s3` | Integer | Best score | High to low | Top Score (Season 3) |
| 2 | Boosted (Season 3) | `me.hapticgate.pause.boosted_runs_s3` | Integer | Best score | High to low | Boosted (Season 3) |

No score range. Leave the existing `me.hapticgate.pause.top_score` and `boosted_runs` boards alone (Season 1/2 history; 1.4.x writes
to them). The ids are in code; the board is not usable on iOS until it exists in App Store Connect, hence `SeasonConfig.GameCenterBoardsCreated`.

### 3. Code after the consoles (done)

* `SeasonConfig.PlayGamesBoardIds.TopScore` / `BoostedRuns`: the two `CgkI...` ids from step 1.
* `SeasonConfig.GameCenterBoardsCreated = true`.
* Tests need no edit: they compare against the constants, and `ReleaseReadinessTest` runs the strict real-id check.

### 4. Firebase (shared board): see `docs/season-3-board.md` (rules + indexes, then `copy-season2-archive.js` before the rollout).

### What a player sees

A 1.5.0 player: native boards and the in-game board all start empty, scores go only to the Season 3 boards. A 1.4.x player keeps
writing to the Season 2 boards (Play Games, Game Center) and Season 2 shared rows, none of which reach the Season 3 boards.

## Highest level (LV)

The shared board also stores the **highest run level** a player reached: the HUD's **LV** (`RunLevel.Level`, the dust level-ups; a run starts at LV 1 and each full XP bar adds one), not the world reached (`worlds` / `furthest_world` is unchanged). Field: `level` on the Firebase row (`docs/shared-leaderboard.md`, "Highest level"). The native Play Games / Game Center boards are not touched.

* **Per run.** `LeaderboardRunTracker` keeps the highest `RunLevel.Level` it sampled while `RunLevel.Active` (`LeaderboardRunStats.highestLevel`). It survives the next scene's `RunLevel.BeginRun` like the other cached stats. With the level-ups off (the flag off, a practice run, the tutorial) it stays 0 = unknown, never a made-up LV 1. A run left early (Menu, Replay, Back, backgrounded) is offered only when it beats the local best score, like its score, so its level counts only then; a run that ends on FLIGHT COMPLETE always counts.
* **Best across runs.** `SharedRun.level` (clamped to 0..`SharedBoardLimits.MaxLevel` = 99) is merged into `SharedDoc.level` by `SharedDoc.Offer`: the best of every run, whether or not the run beat a score. The device keeps it in the same records as the bests (season best, pending, submitted), so it needs no key of its own, and a season change starts it again with the rest.
* **Submit.** It rides on the row's next write (`FirebaseSharedBoard.DocToDict` sends `level` only when above 0). A run that beats only the level (a long run with a low score) is still queued (`OfferCandidate`): it goes up with the run's own, lower, bests, which the merge never lets lower a stored best. `SharedBoardMerge.Apply` never lowers a stored level. Both tables (`main`, `power`) keep their own.
* **Panel.** VIEW ALL (`LeaderboardFullView`) has a LEVEL cell on the second line, after PAUSES. The Power-Ups table's rows get a third line for the boosters (the longest label, DUST x2 + CLEAR + HOMING, needs the full row width), so its rows are one line taller (`RowHeight`; the view rebuilds when the table changes). Rows from before the field show a dash. The compact panel rows have no room for another number (the name column is about 97 units at the narrowest phone) and are unchanged. The cell follows the full view's layout, so every aspect ratio, the Flip 7 cover and wide / short screens are covered by its existing scale and safe-area rules.
* **Rules.** `level` is optional, an int 0..99, never lower inside a season, started again by a season-up write. Deploy (after the PR merges, before the build that sends the field goes out; no index changes): `cd firebase && npx firebase deploy --only firestore:rules --project euphoric-glass-511212-m2` (the project id as in `docs/force-update.md`).
* **Tests.** `SharedLeaderboardTest.Level` (model, merge, rules mirror, service, old rows and old caches), `LeaderboardTest.LevelReached` (the tracker), `LeaderboardSettingsTest` (row model, view cells, dash), `firebase/rules.test.js` and `test-vectors.json` (emulator, also read by the C# mirror).

## Season reset (history: Season 2; Season 3 is above)

**Game Season 3 (1.5.0) is board generation 4** (new Play Games and Game Center boards, see "Season 3 console checklist" above; `LeaderboardBoards.CurrentSeason` follows `SeasonConfig.LeaderboardGeneration`). Below is how **game Season 2 (2026-11), board generation 3,** went: new Play Games boards "Top Score (Season 2)" `CgkIopqxqbAPEAIQRQ` and "Power-Ups (Season 2)" `CgkIopqxqbAPEAIQRg` (Season 1's `CgkIopqxqbAPEAIQRA` / `CgkIopqxqbAPEAIQQg` stay as history), the existing Game Center boards `me.hapticgate.pause.top_score` / `boosted_runs` (iOS first ships with 1.2.0, so they start empty), a one-time wipe of the device's score records, a one-time reset of purchases and records with a 65% star dust refund, and a season tag on the shared board's rows (same collections; see "Shared board seasons" above). See `docs/season-2-boards.md`. "Season 2" in the paragraphs after this one is board generation 2.

A leaderboard "season" is a set of store boards. The plan for a fresh start with no carryover and only the latest build able to see it: **new store boards with new ids**; old builds keep writing to the old boards and cannot see the new ones (there is no force-update; true when written, a forced-update gate exists from 1.2.2, `docs/force-update.md`). Season 2 is live: it shipped with the new Top Score board `CgkIopqxqbAPEAIQRA` (Season 1 board `CgkIopqxqbAPEAIQPg` is renamed "Top Score (Season 1)" and retired; the Power-Ups board kept its id because it had no scores).

* `LeaderboardBoards.CurrentSeason = 2` (`FirstSeason = 1`). This version identifies a leaderboard generation, not an app release or build number. Installing another build on the same scoreboard generation preserves scores.
* `NewBestReset.Run()` migrates saves from the old scoring system once, using `scores.resetV2`. An existing Season 2-or-newer stamp also proves the save has the current scoreboard, so a missing reset flag is repaired without clearing scores. A new personal best written by the current scorer stamps the scoring format too.
* `LeaderboardService.MigrateSeason()` preserves current-system scores when repairing a missing Season 2 stamp. Explicit future leaderboard-season changes retain their separate queue/best migration; normal releases do not bump this number. Downgrades leave a newer saved season alone.
* Cloud progress stores additive `scoreSystemVersion` and `leaderboardSeason` fields. Capture/restore and merges preserve the format marker, so a reinstall followed by cloud restore does not run the legacy wipe again. Scores in matching formats merge by maximum; a legacy-format cloud record cannot replace a new-format record. Older builds ignore the additive fields. Old cloud snapshots without a marker cannot identify which scoring format produced their record.
* Native pending/submitted tables and per-route bests remain device-local. A complete uninstall that removes device data still needs an account/cloud restore to recover its personal best; a normal update keeps PlayerPrefs. This change cannot recover a score already deleted without another saved copy.

## Run line (ship, hearts, pauses)

Every MAIN and Power-Ups row, shared and native, shows the run's start ship (icon after the rank, in the skin it wore), and under the name a **run line**: the HUD heart + the start hearts (`Hearts` slot) and a two-bar pause glyph + the pauses left at the end (`Pauses` slot), 18 units (16 minimum), two fixed slots of 46 units so they line up row to row. The name takes the top 58 % of the 52-unit row, the run line the rest; the platform mark moves up level with the name. The slots live inside the name column's width (96.7 units at 320 dp), so the numbers and the name lose nothing. An unknown value (no tag, store with no tag, hearts 0, no `p` part) shows a dash (a missing ship shows a dash in the ship slot, `ShipNone`); a real 0 pauses shows `0`. Paragon (ship 16) shows like any other ship. The CJK name FitWaiver on `leaderboard-shared` (iphone-16pm, flip7-cover) stays: 6 extra units of room before the cut did not clear it, so the root cause is still open.

## Start ship, start hearts and Paragon

* **Row layout (the Power-Ups-era layout; the MAIN tab now shows columns instead of the badges, see "Unified panel"):** rank, the start ship's hull art in the skin it wore (`ShipHullArt.Get(ship, skin, 0, 0)`; stock when the tag has no skin), the name, the HUD heart (`Vfx/lifeHeart`) with the start hearts count, a two-bar pause glyph with the pauses the run ended with, then the value (on the Worlds board on two lines: `LOOP L` over `WORLDS N`). Fit at the narrowest panel (320 dp phone, e.g. and-480x854: 626.7 units, Inner 546.7): name column 546.7 - 130 - 14 - 170 - 6 - 2 x 66 = 94.7 units; badge and value type never under 16 units = 7.7 dp (0.48 units per dp there), names 20+ units. An entry with no data (an older score, or a store that keeps no tag) shows nothing in those slots.
* **Capture:** `LeaderboardRunTracker.Start` records `ShipId.Equipped()` and `ShipLives.Max(ship)` at run start (never re-read at the end) in `LeaderboardRunStats.startShip/startHearts`.
* **Carrying it:** `LeaderboardRunTag` encodes `s<ship>h<start hearts>e<end hearts>p<pauses left>k<skin>` (e.g. `s7h4e2p3k2`; `k` is the equipped skin index at run start, left out for the default skin, and read as default when the ship has no such skin; every part after `h` is optional, older `s7h4` / `s7h4e2` tags still read, and a reader skips `<letter><digits>` fields it does not know, so the tag can grow). `p` is `score.pauseCounter` when the run ended (0..99; an older tag has none and its row shows no pauses badge, never a 0). Android sends it as the Play Games score tag and reads it back from every row. Unity's Game Center API has no score context, so iOS rows of other players stay blank; the player's own row is filled from the device-local `submittedScores` record (which now keeps the tag) when the stored value equals the submitted one. `ScoreTable.Entry.tag` is additive: old queues load with an empty tag.
* **Paragon ranks like every other ship** (since 2026-12-08, when it was no longer stronger than the rest of the roster). A Paragon run saves a best, counts toward score and loop achievements, is submitted to the native and shared boards, and its tag (`s16...`) is written and read like any other. `PremiumShips.IsPremium` still drives what is not about ranking: real-money ownership, dust and skin prices, the Season 2 reset, and adaptive difficulty being off for it. Builds before this change refused Paragon runs everywhere (`RunScore.Unranked`, the premium checks in `LeaderboardService`, the `CHEAT SHIP` labels); none of that is left.

## Adaptive difficulty and score comparability

Spawn density adapts to the pilot (`docs/adaptive-difficulty.md`): enemies x0.75..x1.25 of the old rate. The bound is
what keeps scores comparable: elites, bosses, hit points, speed and per-kill points never adapt, ease can lower the
enemy rate by at most 25% and is not rewarded with extra score, and the premium Paragon ship and the
tutorial are off. The developer flag is ignored by boards anyway (developer runs never reach them).

## Adding a board

1. Create the leaderboard in **both** consoles (see below).
2. In Play Console, use *Get resources* to copy the generated id, then add or refresh it in
   the `LeaderboardBoards` row (the generated `StringHolder` was removed with the achievements rewrite).
3. Add one `LeaderboardBoard` row to `LeaderboardBoards.All`, giving it a logical id constant, both ids,
   a name, a description, the sort order, a formatter and the metric taken from
   `LeaderboardRunStats`. If the metric needs a new number, add the field and fill it in
   `LeaderboardRunTracker.Stats()`.
4. (Leaderboard store ids live in `SeasonConfig` and are read by the `LeaderboardBoards` rows; `AchievementIds` is for achievements.)
5. Run `AllTests.RunAll`. `LeaderboardTest` checks the id rules.

To turn on one of the placeholders, just fill in its two empty strings. Top Score and Boosted have both ids in.

## Store setup (what you need to do)

### Google Play Console (Play Games Services)

1. Go to Play Console → *Pause* → **Play Games Services → Setup and management → Leaderboards**.
2. **Create Top Score** (the primary board). Choose **Add leaderboard**:
   * **Name:** Top Score
   * **Score format:** Numeric, **0 decimal places**
   * **Ordering:** Larger is better
   * **Icon:** optional (the game's icon is fine)
   * **Limits:** no lowest and no highest limit (as set in the console today; the game never offers a 0 score)
   * **Tamper protection:** **On**
   * Save, then **Get resources** and copy the generated id (it looks like `CgkI3eXNjrQcEAIQ..`).
     Paste it into the empty Android id of the `TopScore` row in
     `Pause/Assets/Scripts/Core/Leaderboards/LeaderboardBoards.cs`. Don't reuse the
     speed board's id: it is a different metric. The board turns on, and becomes the first tab, as soon
     as that string is filled in. Run `AllTests.RunAll`.
3. **Boosted (Power-Ups)** is the only other native board (`CgkIopqxqbAPEAIQQg` in Season 1, a draft until published; `CgkIopqxqbAPEAIQRg` in Season 2). Numeric, 0 decimals, larger is better, tamper protection on.
   Do **not** create Star Dust or Worlds boards: they are retired (below).
4. Copy each new id (*Get resources*) into `LeaderboardBoards`.
5. **Publish** the Play Games Services changes. Until they're published, only the tester accounts
   listed in *Testers* can see the boards.

### App Store Connect (Game Center)

1. Go to App Store Connect → *Pause* → **Features → Game Center**. Make sure Game Center is enabled
   for the app version (the Xcode capability is added by `IOSCapabilitiesPostProcess`).
2. **Create Top Score** first. Under **Leaderboards**, choose **+** → **Classic leaderboard** →
   *Single leaderboard*:
   * **Reference name:** Top Score
   * **Leaderboard ID:** `me.hapticgate.pause.top_score` (**exactly** this; the id can't be changed later)
   * **Score format type:** Integer
   * **Score submission type:** Best score
   * **Sort order:** High to low
   * **Score range** (optional): none, to match Google Play (no score cap)
   * Add an **English localization**: display name "Top Score", format "Integer", suffix " pts" (or none).
   The game already sends to this id; nothing needs changing in code for iOS. (The board stays off in
   the game until the Play Console id is in too, because a board is enabled per platform by that platform's own id.)
3. Game Center gets exactly two boards: Top Score (`me.hapticgate.pause.top_score`) and Boosted (`me.hapticgate.pause.boosted_runs`, reference name "Boosted", Best Score, High to Low, Integer, en-US name "Boosted"). Both are created (`asc.py leaderboards --apply` is idempotent for both). Do not create `run_star_dust` or `furthest_world` leaderboards.
4. No attach step: the Game Center items in "Prepare for Submission" ship with the version submission. Sandbox/TestFlight accounts can use them before release.

## Retired Star Dust and Worlds boards (Play Console)

The native Star Dust (`CgkIopqxqbAPEAIQPw`) and Worlds (`CgkIopqxqbAPEAIQQA`, console name "Furthest Loop") boards stop receiving scores with
this change. Play Console cannot delete a published leaderboard, so **after the release is live, hide both boards in Play Console** (Play Games
Services -> Leaderboards -> the board -> hide / unlist) and leave them unused. Builds from before this change keep writing to them until players update;
that is harmless. The game never reads them back. The new boards and the Season bump (docs "Season reset") are a later PR, after release; they will be
Top Score + Power-Ups only.

## Top Speed (retired)

The game no longer has a speed board, and the old Play Games / Game Center projects (`me.sinaserati.Pause`) are gone. Do not create a speed
leaderboard in the new `me.hapticgate.pause` projects; there is nothing to retire.

## Verified vs. not verifiable yet

**Verified here** (editor tests in `LeaderboardTest`, run through `AllTests.RunAll`, plus Mac, Android
and iOS-project builds):

* Registry rules: unique ids, enabled boards have an id on the running platform, placeholders are disabled and skipped,
  Top Score is first and becomes the first tab once its Play Console id is in (`ScoringTest`).
* Submission: improvement only, debounce, one best pending value per board, persisted and surviving a
  relaunch, a failed send stays queued, flushed exactly once on sign-in, and nothing sent from
  developer mode or the tutorial.
* Panel: every state rendered from the Fake, the safe-area fit at eight screen shapes, the Options
  LeaderBoard button opens it, VIEW ALL calls `ShowNativeUI` for the selected board, and Back closes
  it.
* The GPGS and Game Center code compiles for Android and iOS.

**Not verifiable without signed store builds and configured consoles:**

* Scores actually landing on Play Games / Game Center, and what the store returns (names, ranks,
  `PlayerScore` for unranked players, public vs. private Play Games profiles).
* Callback threading of GPGS v2 loads on a device. The plugin dispatches them to the game thread.
* The native leaderboard screens.
* How the store treats out-of-range or tampered scores.
* Account switches: the "last submitted" marks are per device, not per account. A second account on
  the same device only submits once it beats the first account's best. That's harmless, because the
  store keeps each account's best anyway, but it's worth knowing.
