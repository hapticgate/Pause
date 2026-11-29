using System.Collections.Generic;
using UnityEngine;

// Season 2: the ONE config spot (docs/season-2-boards.md). The one-time migration that uses it is Season2Migration.
//
// Two different numbers are called "season" in this project:
//   CurrentSeason          the GAME season (economy + scoreboard): 1 = everything before this release, 2 = now.
//   LeaderboardGeneration  the set of store boards (LeaderboardBoards.CurrentSeason, docs/leaderboards.md
//                          "Season reset"). Generation 2 is the board set Season 1 shipped on (the scoring-system
//                          reset of 2026-11), so game Season 2 is board generation 3. Generation 3 keeps the same
//                          store board ids as generation 2 (the owner's choice); only the device records and the
//                          shared (Firestore) board start fresh.
public static class SeasonConfig
{
    public const int CurrentSeason = 2;

    // The version code of the release that ships Season 2. A save whose last-run version code is BELOW this (or that
    // has no version marker but does have save data: every existing player) is migrated once; a save at or above it
    // is untouched. 10035 is the AndroidBundleVersionCode (ProjectSettings.asset, version 1.2.0), so the Season 2 release is
    // 10035. THE RELEASE STEP MUST CONFIRM THIS (release-android step 3): if the release ends up with another code,
    // set this to that code in the same version-bump PR. BuildScript refuses a release build whose
    // bundleVersionCode is below it. iOS CFBundleVersion defaults to the same number (BuildScript.IosReleaseBuildNumber).
    public const int Season2VersionCode = 10035;

    // Store-board generation for Season 2 (LeaderboardBoards.CurrentSeason follows it). The store board ids did not
    // change (Season 2 reuses Season 1's boards), but the generation still moves to 3: it is the stamp that resets the
    // device's score records once and marks a save as Season 2 (Season2Migration.EffectiveSeason).
    public const int LeaderboardGeneration = 3;

    // Share of all star dust ever spent that comes back, in percent, rounded down.
    public const int RefundPercent = 65;

    // ---- Season 2 store board ids: the SAME boards as Season 1 (the owner's choice, docs/season-2-boards.md) ----
    //
    // No new Play Console / App Store Connect boards: Season 2 keeps posting to the Top Score and Power-Ups boards
    // Season 1 used. Those boards keep each player's best score, so the store's own screen is not reset. What is
    // reset is the device (Season2Migration.WipeLocalScores: local bests, queues and submitted marks) and the
    // in-game shared board (new collections, SharedMain / SharedPower below).

    // Season 1's store boards. Kept by name for history and tests; Season 2 reuses them.
    public static class Season1BoardIds
    {
        public const string PlayTopScore = "CgkIopqxqbAPEAIQRA";
        public const string PlayBoostedRuns = "CgkIopqxqbAPEAIQQg";
        public const string GameCenterTopScore = AchievementIds.IosPrefix + "top_score";
        public const string GameCenterBoostedRuns = AchievementIds.IosPrefix + "boosted_runs";
    }

    // Google Play Games (Play Console ids).
    public static class PlayGamesBoardIds
    {
        public const string TopScore = Season1BoardIds.PlayTopScore;
        public const string BoostedRuns = Season1BoardIds.PlayBoostedRuns;
    }

    // Game Center (App Store Connect ids).
    public static class GameCenterBoardIds
    {
        public const string TopScore = Season1BoardIds.GameCenterTopScore;
        public const string BoostedRuns = Season1BoardIds.GameCenterBoostedRuns;
    }

    // The Game Center boards above exist in App Store Connect (they are Season 1's, live since 2026-11).
    public static readonly bool GameCenterBoardsCreated = true;

    // The shared (Firebase) board is our own server: Season 2 writes to its own collections (firebase/firestore.rules).
    public const string SharedMain = "s2_main";
    public const string SharedPower = "s2_power";
    public const string Season1SharedMain = "main";
    public const string Season1SharedPower = "power";

    public static string SharedCollection(SharedTable table) { return table == SharedTable.Power ? SharedPower : SharedMain; }

    // Every collection a player's row can be in (Season 1 too), for DELETE MY DATA.
    public static readonly string[] AllSharedCollections = { SharedMain, SharedPower, Season1SharedMain, Season1SharedPower };

    // ---- placeholders and the release gate ----

    public const string PlaceholderPrefix = "PLACEHOLDER_";

    public static bool IsPlaceholder(string id) { return string.IsNullOrEmpty(id) || id.StartsWith(PlaceholderPrefix); }

    // What still blocks a store release (BuildScript calls this before a release build; empty = ready).
    public static List<string> ReleaseProblems(bool ios, int versionCode)
    {
        var problems = new List<string>();
        if (versionCode < Season2VersionCode)
            problems.Add("version code " + versionCode + " is below SeasonConfig.Season2VersionCode " + Season2VersionCode
                         + ": this build would not count as Season 2 (fix one of the two)");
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
    // this build's code is not readable at runtime, so it is Season2VersionCode: this code only ships in Season 2
    // builds, which are at or above it.
    public static int RunningVersionCode
    {
        get
        {
            if (runningVersionCode.HasValue) return runningVersionCode.Value;
            int code = Season2VersionCode;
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

    public const string PopupTitle = "SEASON 2";
    public const string PopupMessage = "Welcome to Season 2! Your stardust has been refunded and the scoreboard has been reset for the new season.";
    public const string PopupButton = "LET'S GO";
    // The small line under the refund: what else started fresh (Season2Migration.ResetToStock), and what did not.
    public const string PopupNote = "YOUR JOURNEY STARTS AGAIN FROM SPACE. SHIPS, COLOURS, BOOSTERS AND THE CODEX START FRESH. ACHIEVEMENTS ARE KEPT.";

    public static string RefundLine(long amount)
    {
        return "+" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " STARDUST REFUNDED";
    }
}
