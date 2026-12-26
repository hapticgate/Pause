using System.Collections.Generic;
using UnityEngine;

// Seasons: the ONE config spot (docs/season-2-boards.md, docs/season-3-board.md). The one-time reset that uses it is
// Season2Migration (the class keeps its Season 2 name: it is the generic "season reset" and runs once per season).
//
// Two different numbers are called "season" in this project:
//   CurrentSeason          the GAME season (economy: purchases, atlas log song pay ids, IAP ledger, refund markers): 1 =
//                          before Season 2, 2 = 1.2.0 - 1.4.x, 3 = 2.0.0 (planned as 1.5.0; the economy resets again, 65% refund).
//   LeaderboardGeneration  the set of store boards (LeaderboardBoards.CurrentSeason, docs/leaderboards.md
//                          "Season reset"). Generation 2 is the board set Season 1 shipped on (the scoring-system
//                          reset of 2026-11), game Season 2 is generation 3 and game Season 3 is generation 4: each
//                          season gets NEW Play Games and Game Center boards (store boards cannot be wiped). The shared
//                          (Firestore) board has its own season, BoardSeason, below.
public static class SeasonConfig
{
    public const int CurrentSeason = 3;

    // The version code of the release that ships Season 3 (2.0.0, AndroidBundleVersionCode 10043; 10041 shipped as
    // 1.4.0). A save whose last-run version code is at or above it is already in Season 3; a save below it that has
    // data is reset once (Season2Migration). THE RELEASE STEP MUST CONFIRM THIS (release-android step 3): if the
    // release ends up with another code, set this to that code in the same version-bump PR. BuildScript refuses a
    // release build whose bundleVersionCode is below it. iOS CFBundleVersion defaults to the same number.
    // 10043 went to TestFlight with Season 3 in it, so it stays the threshold although the release is a later code: a save
    // last run on 10043 is already reset, and raising this would count it as Season 2 if its season stamp were lost.
    public const int Season3VersionCode = 10043;

    // HISTORY: the version code of the release that shipped Season 2 (its reset ran for saves below it).
    public const int Season2VersionCode = 10035;

    // Store-board generation for Season 3 (LeaderboardBoards.CurrentSeason follows it): the Season 3 store boards
    // (PlayGamesBoardIds / GameCenterBoardIds), and the stamp that resets the device's score records once
    // (Season2Migration.WipeLocalScores, LeaderboardService.MigrateSeason). Bumped together with new native board ids.
    public const int LeaderboardGeneration = 4;

    // SEASON 2 ONLY (history): share of all star dust ever spent that came back, in percent, rounded down. Season 2
    // predates the IAP ledger, so it refunded everything at one rate. It still applies to a Season 1 save migrating
    // late, so it must not change.
    public const int RefundPercent = 65;

    // EVERY LATER RESET (SeasonRefund; Season 3 is the first): real-money star dust spent comes back at 100%, the rest
    // of the spend (dust earned in play, the dust offer's bonus included) at this rate, rounded down. A save with no
    // IAP ledger entries (everyone's Season 1 history) therefore gets exactly floor(spent x 65 / 100), Season 2's
    // formula. Premium (real-money) ships are kept.
    public const int EarnedRefundPercent = 65;

    // ---- native store board ids: NEW boards every season (platform boards can't be wiped per player) ----

    // Season 1's store boards (history). Old builds keep writing to them; the store's own leaderboard screen still lists them.
    // (Game Center had only these boards through Season 2: iOS first shipped with 1.2.0, in Season 2.)
    public static class Season1BoardIds
    {
        public const string PlayTopScore = "CgkIopqxqbAPEAIQRA";
        public const string PlayBoostedRuns = "CgkIopqxqbAPEAIQQg";
        public const string GameCenterTopScore = AchievementIds.IosPrefix + "top_score";
        public const string GameCenterBoostedRuns = AchievementIds.IosPrefix + "boosted_runs";
    }

    // Season 2's Play Games boards (history): "Top Score (Season 2)" and "Power-Ups (Season 2)". Its Game Center boards are
    // Season1BoardIds.GameCenter*. 1.4.x writes to these; the store's own screens still list them.
    public static class Season2BoardIds
    {
        public const string PlayTopScore = "CgkIopqxqbAPEAIQRQ";
        public const string PlayBoostedRuns = "CgkIopqxqbAPEAIQRg";
        public const string GameCenterTopScore = Season1BoardIds.GameCenterTopScore;
        public const string GameCenterBoostedRuns = Season1BoardIds.GameCenterBoostedRuns;
    }

    // Google Play Games, Season 3: "Top Score (Season 3)" and "Power-Ups (Season 3)", created and published in Play Console
    // on 2026-12-20 (docs/leaderboards.md, "Season 3 console checklist").
    public static class PlayGamesBoardIds
    {
        public const string TopScore = "CgkIopqxqbAPEAIQRw";
        public const string BoostedRuns = "CgkIopqxqbAPEAIQSA";
    }

    // Game Center, Season 3: new boards (the iOS app is live, so Season 2's boards hold scores), created in App Store Connect with
    // EXACTLY these ids (scripts/appstoreconnect/asc.py leaderboards --apply makes them).
    public static class GameCenterBoardIds
    {
        public const string TopScore = AchievementIds.IosPrefix + "top_score_s3";
        public const string BoostedRuns = AchievementIds.IosPrefix + "boosted_runs_s3";
    }

    // The Game Center boards above exist in App Store Connect. ReleaseProblems refuses an iOS release build while this is false.
    public static readonly bool GameCenterBoardsCreated = true;

    // ---- the shared (Firebase) board: one set of collections for every season ----
    //
    // Season 2 keeps writing to the same collections Season 1 used, one row per player. Each row carries the season
    // that wrote it (`season`; a row without the field is Season 1). A Season 2 client's FIRST Season 2 write replaces
    // the player's Season 1 row (even with a lower score); later writes are best-of within the season; a write from an
    // older season never replaces a newer row (firebase/firestore.rules enforces both). Since Season 3 the season the
    // shared board writes and shows is BoardSeason (below), not CurrentSeason.
    public const string SharedMain = "main";
    public const string SharedPower = "power";

    public static string SharedCollection(SharedTable table) { return table == SharedTable.Power ? SharedPower : SharedMain; }

    // ---- the SCOREBOARD season (shared board only; docs/season-3-board.md) ----
    //
    // BoardSeason is the season the shared board's rows are written in and the season its live view shows. It is a
    // separate number from CurrentSeason (the economy's), so a later scoreboard-only season could move it alone. In
    // Season 3 (2.0.0) both are 3. What the shared board does:
    //   * every write from this build carries `season: 3`; the rules (seasonOk) let it replace the player's older row
    //     once, and never let an older build (1.4.x writes `season: 2`) write over a Season 3 row;
    //   * the live view (S3) reads `main` / `power` with no season filter, ranked by score: a player who has not played
    //     Season 3 keeps their Season 2 row on it, badged "S2", until their first Season 3 score replaces it;
    //   * Season 2 (and the Season 1 rows still in it) is kept as a FROZEN ARCHIVE: `s2_main` / `s2_power`, copied once
    //     from `main` / `power` before 2.0.0 goes live (firebase/copy-season2-archive.js). Read-only to every client
    //     except the owner's DELETE MY DATA.
    //   * the device forgets its shared-board queue / submitted record once (SharedLeaderboardService.MigrateBoardSeason).
    // The native Play Games / Game Center boards are new in Season 3 too (LeaderboardGeneration 4, ids above).
    // (CurrentSeason, the economy's, is 3 as well; the two numbers are still separate: BoardSeason is the shared
    // board's, CurrentSeason the economy's.)
    public const int BoardSeason = 3;
    // The season the archive holds (its rows are Season 2, or Season 1 rows that never played Season 2).
    public const int ArchiveSeason = 2;
    public const string SharedArchiveMain = "s2_main";
    public const string SharedArchivePower = "s2_power";

    // The seasons the board can show, in switch order: the live season first (the default), then the archive.
    public static readonly int[] BoardSeasons = { BoardSeason, ArchiveSeason };

    public static bool IsArchive(int season) { return season != BoardSeason; }

    // The collection one season's view of a table reads: the live collection for BoardSeason, else the archive.
    public static string SharedCollection(SharedTable table, int season)
    {
        if (!IsArchive(season)) return SharedCollection(table);
        return table == SharedTable.Power ? SharedArchivePower : SharedArchiveMain;
    }

    // Every collection a player's row can be in, for DELETE MY DATA (the Season 2 archive included).
    public static readonly string[] AllSharedCollections = { SharedMain, SharedPower, SharedArchiveMain, SharedArchivePower };

    // The short tag of a season ("S1"): the shared board's past-season row badge. A row with no season is Season 1.
    public static string SeasonTag(int season) { return "S" + (season <= 0 ? 1 : season); }

    // The board's season caption ("SEASON 3").
    public static string SeasonLabel(int season) { return "SEASON " + (season <= 0 ? 1 : season); }

    // ---- placeholders and the release gate ----

    public const string PlaceholderPrefix = "PLACEHOLDER_";

    public static bool IsPlaceholder(string id) { return string.IsNullOrEmpty(id) || id.StartsWith(PlaceholderPrefix); }

    // What still blocks a store release (BuildScript calls this before a release build; empty = ready).
    public static List<string> ReleaseProblems(bool ios, int versionCode)
    {
        var problems = new List<string>();
        if (versionCode < Season3VersionCode)
            problems.Add("version code " + versionCode + " is below SeasonConfig.Season3VersionCode " + Season3VersionCode
                         + ": this build would not count as Season 3 (fix one of the two)");
        if (!ios)
        {
            if (IsPlaceholder(PlayGamesBoardIds.TopScore)) problems.Add("SeasonConfig.PlayGamesBoardIds.TopScore is a placeholder");
            if (IsPlaceholder(PlayGamesBoardIds.BoostedRuns)) problems.Add("SeasonConfig.PlayGamesBoardIds.BoostedRuns is a placeholder");
        }
        else if (!GameCenterBoardsCreated)
            problems.Add("SeasonConfig.GameCenterBoardsCreated is false (create " + GameCenterBoardIds.TopScore + " and "
                         + GameCenterBoardIds.BoostedRuns + " in App Store Connect first)");
        return problems;
    }

    // ---- the running build's version code ----

    static int? runningVersionCode;

    // Android: the installed package's versionCode. Elsewhere (Editor, iOS: Unity has no API for CFBundleVersion)
    // this build's code is not readable at runtime, so it is Season3VersionCode: this code only ships in Season 3
    // builds, which are at or above it.
    public static int RunningVersionCode
    {
        get
        {
            if (runningVersionCode.HasValue) return runningVersionCode.Value;
            int code = Season3VersionCode;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                using (var info = pm.Call<AndroidJavaObject>("getPackageInfo", activity.Call<string>("getPackageName"), 0))
                {
                    int read = info.Get<int>("versionCode");
                    if (read > 0) code = read;
                }
            }
            catch (System.Exception e) { Debug.Log("[Season2] version code unreadable (" + e.Message + "); using " + code); }
#endif
            runningVersionCode = code;
            return code;
        }
    }

    // Tests: pretend this build has that version code (null: read it again).
    public static void OverrideRunningVersionCodeForTests(int? code) { runningVersionCode = code; }

    // ---- the message ----

    public const string PopupTitle = "SEASON 3";
    public const string PopupMessage = "Welcome to Season 3! Your stardust has been refunded and the scoreboard has been reset for the new season.";
    public const string PopupButton = "LET'S GO";
    // The small line under the refund: what else started fresh (Season2Migration.ResetToStock), and what did not.
    public const string PopupNote = "YOUR JOURNEY STARTS AGAIN FROM SPACE. SHIPS, COLOURS, UPGRADES, BOOSTERS AND THE ATLAS LOG START FRESH. ACHIEVEMENTS ARE KEPT.";

    // ---- the line-by-line refund (SeasonRefund.Breakdown; Season2Popup.ShowBreakdown) ----
    public const string BreakdownTitle = "NEW SEASON";
    public const string BreakdownMessage = "Welcome to the new season! Everything you bought with stardust has been refunded. Here is how:";
    public const string BreakdownNote = "SHIPS BOUGHT WITH MONEY ARE KEPT, NOT REFUNDED. COLOURS, DUST SHIPS AND BOOSTERS START FRESH.";

    static string N(long v) { return v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); }

    // "PURCHASED STAR DUST  2,500 x 100%  +2,500"
    public static string PurchasedLine(SeasonRefund.Breakdown b)
    {
        return "PURCHASED STAR DUST  " + N(b.purchasedSpent) + " x " + SeasonRefund.PurchasedPercent + "%  +" + N(b.purchasedRefund);
    }

    // "EARNED STAR DUST SPENT  10,000 x 65%  +6,500"
    public static string EarnedLine(SeasonRefund.Breakdown b)
    {
        return "EARNED STAR DUST SPENT  " + N(b.earnedSpent) + " x " + b.earnedPercent + "%  +" + N(b.earnedRefund);
    }

    // "TOTAL  +8,500 STAR DUST"
    public static string TotalLine(SeasonRefund.Breakdown b) { return "TOTAL  +" + N(b.Total) + " STAR DUST"; }

    public static string RefundLine(long amount)
    {
        return "+" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " STAR DUST REFUNDED";
    }
}
