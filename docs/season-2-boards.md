# Season 2: boards, version gate and the one-time migration

Code: `Pause/Assets/Scripts/Core/SeasonConfig.cs` (the one config spot), `Core/Season2Migration.cs` (the migration),
`UI/Season2Popup.cs` (the message), test `Editor/Tests/Season2MigrationTest.cs`.

**A release is blocked until steps 1 to 3 are done.** `BuildScript.BuildAndroidRelease` refuses to build while a
`SeasonConfig.PlayGamesBoardIds` id is still a `PLACEHOLDER_...`, and `BuildIOSRelease` refuses while
`SeasonConfig.GameCenterBoardsCreated` is `false`. Both refuse a version code below `SeasonConfig.Season2VersionCode`.
Until the ids are filled, a dev build on Android submits to the placeholder ids: Play Games refuses them, so the
scores stay queued on the device and go out once a build with the real ids is installed.

## What you need to do

### 1. Play Console: two new leaderboards (Android)

Play Console > Pause > Grow users > Play Games Services > Setup and management > Leaderboards > **Add leaderboard**,
twice. Copy each setting from the Season 1 board it replaces (open the old one next to it):

| New board | Copy from (Season 1) | Name | Score format | Ordering | Limits |
|---|---|---|---|---|---|
| Season 2 Top Score | `CgkIopqxqbAPEAIQRA` "Top Score" | `Top Score` | Numeric, 0 decimals | Larger is better | lower limit 1 |
| Season 2 Power-Ups | `CgkIopqxqbAPEAIQQg` "Power-Ups" | `Power-Ups` | Numeric, 0 decimals | Larger is better | lower limit 1 |

Same icon as the old board. Do not reuse or delete the old boards. Rename them to `Top Score (Season 1)` and
`Power-Ups (Season 1)`; older builds still write to them, and the Play Games "all leaderboards" screen keeps showing
them as history.

Then **Get resources** (top of the Leaderboards page). Copy the two new ids (they start with `CgkI`) into
`SeasonConfig.cs`:

```csharp
public static class PlayGamesBoardIds
{
    public const string TopScore = "CgkI...";      // Season 2 Top Score
    public const string BoostedRuns = "CgkI...";   // Season 2 Power-Ups
}
```

Then **Review and publish** the Play Games Services changes. Leaderboards stay drafts until they are published, and
only testers see drafts.

### 2. App Store Connect: two new leaderboards (iOS)

App Store Connect > Apps > Pause > Services (Features on older layouts) > Game Center > Leaderboards > **+** >
**Classic leaderboard**, twice. Type these **Leaderboard IDs exactly** (the game already uses them):

| Reference name | Leaderboard ID | Score format | Submission type | Sort | Range |
|---|---|---|---|---|---|
| `Top Score (Season 2)` | `me.hapticgate.pause.s2_top_score` | Integer | Best score | High to Low | 1 to 9,999,999,999 |
| `Power-Ups (Season 2)` | `me.hapticgate.pause.s2_boosted_runs` | Integer | Best score | High to Low | 1 to 9,999,999,999 |

Copy the localization (display name `Top Score` / `Power-Ups`, formatting, image) from the Season 1 boards
`me.hapticgate.pause.top_score` and `me.hapticgate.pause.boosted_runs`. Add both new boards to the app version you
submit (Game Center section of the version page). Leave the Season 1 boards as they are.

Then set `public static readonly bool GameCenterBoardsCreated = true;` in `SeasonConfig.cs`.

### 3. Firebase: deploy the rules and indexes (shared board)

The shared board is our own Firestore, so Season 2 uses new collections: `s2_main` and `s2_power`
(`SeasonConfig.SharedMain` / `SharedPower`). `main` and `power` stay as Season 1: readable, and writable for older builds.
`firebase/firestore.rules` and `firebase/firestore.indexes.json` already have the Season 2 blocks. Deploy them
**before** the release goes live:

```bash
cd firebase
npx firebase deploy --only firestore:rules,firestore:indexes --project <your project id>
```

Wait until the four new composite indexes show **Enabled** (Firebase console > Firestore > Indexes); a sorted tab
fails until then. If the website reads the top scores, point it at `s2_main` (keep `main` for a Season 1 page).

### 4. The release itself

* `SeasonConfig.Season2VersionCode` is `10035` (the current `AndroidBundleVersionCode` 10034, + 1). In
  release-android step 3, **confirm it**: if the release gets another version code, set the constant to that code
  in the same version-bump PR. The build refuses a version code below the constant.
* iOS: `CFBundleVersion` defaults to the Android version code (`BuildScript.IosReleaseBuildNumber`), so it is
  at or above the threshold too.
* Check after install on a test device with an old save: the Season 2 message shows on the home screen with the
  refunded amount, the ships and colours are stock, the dock balance went up, the leaderboard is empty.
* A developer build has **SIMULATE SEASON 2** in Options (developer mode on). It runs the migration on a fake Season 1
  save, never on the real progress, logs `[Season2] SIMULATED ...` and shows the message.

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
shared queues, submitted marks and caches. Season 2 also submits to new board ids.

Reset (a fresh start): the codex's discovery records, that is every enemy, elite, boss, hazard, pickup and atom
discovered, every song heard and backdrop seen, their NEW marks and tab dots, the killed-by / hurt-by tallies, the
combo (fusion) log and its dot, and the last-stand replay (the kill cam of a best score, which resets). The worlds
go back to Space, as on a fresh install: worlds reached, the world a run resumes in, and the START WORLD pick with
its one-time hint. What unlocks from worlds reached re-locks with it:
* the START WORLD setting in the dock (it unlocks once Frost is reached);
* the codex's Worlds entries and the portal entry;
* the title screen's backdrop worlds (only worlds reached are shown);
* each planetfall plays again as a first arrival.
No world or world unlock is sold for real money, so none of this is kept.

Kept: the star dust balance (the refund is added to it), Paragon and Remove Ads (real money), dust-pack purchase
tokens, the tutorial flag, achievements (unlocks, claims, counters, and the achievements tab's "seen" marks; a
"world reached" or codex achievement stays unlocked, so already-claimed dust is not paid again), play time,
settings, sign-in and account links, and the shared-board sharing switch and name. The codex reward marks
(`codexPaid`, `codexBackPaid`) are kept as well, because they stop an entry from paying its star dust twice. An
entry paid in Season 1 pays nothing when it is found again. An entry found but never collected has its reward to
collect again once it is found again. Codex entries that read live progress follow it: Ships (the starter and Paragon after the reset), Worlds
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
| Season 2, refund granted | Season 1 (an old device uploaded again) | Season 2 wins the economy, selections, scores, codex and worlds: the Season 1 side is reset first, so it adds only what is kept (achievements, codex reward marks, Paragon, Remove Ads). No refund. |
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
* The native "all leaderboards" screen keeps listing the Season 1 boards. That is the Season 1 history.
