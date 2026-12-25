using System;
using System.Collections.Generic;

// The one table of leaderboards (see docs/leaderboards.md, "Adding a board").
//
// The game refers to a board by its LOGICAL id; each store has its own id for
// it (Play Console generates one, App Store Connect takes the one you type).
// A board is Enabled on a platform when THAT platform's store id is filled in
// (Android needs only its Play Games id, iOS only its Game Center id), so a
// board that exists on one store works there while the other is still pending.
// Disabled boards are skipped everywhere: no tab, no submission, nothing queued.
public enum LeaderboardSort
{
    HigherIsBetter,   // Play Console "Larger is better" / App Store Connect "High to Low"
    LowerIsBetter,    // "Smaller is better" / "Low to High"
}

// What a finished run measured, in the units the boards store.
public struct LeaderboardRunStats
{
    public long score;         // the run score (RunScore.Total)
    public float starDust;    // star dust earned in this run
    // How many worlds the run CLEARED in total, across loops: one per portal /
    // lift-off flown (RunScore.Parts.worldCount, the same event that pays the
    // world-cleared points). Entering a world is not clearing it.
    public int worldsCleared;
    // The highest run LEVEL (the HUD's LV, RunLevel.Level) the run reached; 0 = unknown (the level-ups are off, a practice run).
    // Submitted to the shared board as its `level` best (docs/leaderboards.md, "Highest level").
    public int highestLevel;
    // What the run STARTED with (captured at run start, not read at the end):
    // the ship id and its hearts. Shown beside the score on the boards.
    public int startShip;
    public int startHearts;
    // The skin the start ship wore (ShipSkins.Equipped at run start; 0 = default).
    public int startSkin;
    // The hearts the run FINISHED with (0 = died). Sampled during the run.
    public bool hasEnd;
    public int endHearts;
    // The pauses the run FINISHED with (score.pauseCounter at its end).
    public bool hasPauses;
    public int endPauses;
    // Boosters the run used (LeaderboardRunTag.Power* bits): Dust x2 or homing atoms active during real flight at any
    // point, a Hazard Clear charge fired, or a Chest Haul / Rare Finds charge spent at its start. Non-zero routes the run to the Power-Ups board ONLY, and every
    // other board then gets nothing from it.
    public int powerUps;
    // All the star dust the run earned, booster doubling included (the Power-Ups row's star dust column).
    // `starDust` above is the dust the Star Dust board ranks, without what a booster added.
    public float dustEarned;

    public bool PoweredUp { get { return powerUps != 0; } }
    // Every tag carries the run's star dust (d) and worlds (w). A normal run (the normal boards) also carries its score (r),
    // so the main leaderboard can show all three numbers from one run on any of the three boards. A powered-up run
    // (the Power-Ups board only) carries the dust it earned with the booster's doubling, and its power-ups (u).
    public string Tag
    {
        get
        {
            bool powered = PoweredUp;
            return LeaderboardRunTag.Encode(startShip, startHearts, hasEnd ? endHearts : -1, hasPauses ? endPauses : -1, startSkin,
                (long)System.Math.Round(System.Math.Max(0f, powered ? dustEarned : starDust) * 100.0),
                Math.Max(0, worldsCleared),
                powered ? powerUps : 0,
                powered ? -1 : Math.Max(0L, score));
        }
    }
}

public sealed class LeaderboardBoard
{
    public readonly string id;
    public readonly string androidId;
    public readonly string iosId;
    public readonly string displayName;
    public readonly string description;
    public readonly LeaderboardSort sort;
    readonly Func<long, string> format;
    readonly Func<LeaderboardRunStats, long> measure;
    // A value below this is never offered (the store board's lower limit: the
    // worlds board starts at 1, so a run that cleared nothing sends nothing).
    public readonly long minValue;
    // The Power-Ups board: takes ONLY runs that used a booster, and those runs take no other board.
    public readonly bool poweredUpOnly;

    public LeaderboardBoard(string id, string androidId, string iosId, string displayName, string description,
                            LeaderboardSort sort, Func<long, string> format, Func<LeaderboardRunStats, long> measure,
                            long minValue = long.MinValue, bool poweredUpOnly = false)
    {
        this.poweredUpOnly = poweredUpOnly;
        this.minValue = minValue;
        this.id = id;
        this.androidId = androidId ?? "";
        this.iosId = iosId ?? "";
        this.displayName = displayName;
        this.description = description;
        this.sort = sort;
        this.format = format;
        this.measure = measure;
    }

    // Enabled on the platform the game is running on.
    public bool Enabled { get { return EnabledOn(AchievementIds.IsIOS); } }

    public bool EnabledOn(bool ios) { return (ios ? iosId : androidId).Length > 0; }

    // The id for the given store, or null when the board can't be used there.
    public string PlatformId(bool ios)
    {
        if (!EnabledOn(ios)) return null;
        return ios ? iosId : androidId;
    }

    public string PlatformId() { return PlatformId(AchievementIds.IsIOS); }

    public bool IsBetter(long candidate, long than)
    {
        return sort == LeaderboardSort.HigherIsBetter ? candidate > than : candidate < than;
    }

    public string Format(long value) { return format != null ? format(value) : value.ToString(); }

    // The value of a row written in `season` (LeaderboardEntry.season; 0 = unknown / this season). Only the worlds count reads a
    // season: its loop label depends on how many worlds a pass held when the row was written (LeaderboardBoards.WorldsPerLoopFor).
    public string Format(long value, int season)
    {
        return id == LeaderboardBoards.FurthestWorld ? LeaderboardBoards.FormatWorlds(value, season) : Format(value);
    }

    public long Measure(LeaderboardRunStats run) { return measure(run); }
}

public static class LeaderboardBoards
{
    // The leaderboard "season": bumped together with NEW store board ids, in the same release (docs/leaderboards.md,
    // "Season reset"). When the stored season is behind this, the device forgets its submitted / pending scores and local
    // bests once (LeaderboardService.MigrateSeason), so nothing from the old boards is offered to the new ones.
    // Season 1 is where every existing player already is: no stored season counts as 1, so 1 changes nothing.
    // Generation 4 is game Season 3 (SeasonConfig): its ids are SeasonConfig.PlayGamesBoardIds / GameCenterBoardIds,
    // new Play Games and Game Center boards (docs/leaderboards.md, "Season 3 console checklist"; generation 3 was Season 2,
    // docs/season-2-boards.md). Season2Migration does the device wipe for saves from an earlier season (MigrateSeason
    // then finds the stamp in place).
    public const int CurrentSeason = SeasonConfig.LeaderboardGeneration;
    public const int FirstSeason = 1;
    static int? overrideSeason;
    public static int Season { get { return overrideSeason ?? CurrentSeason; } }
    // Tests: pretend the constant has this value (null: the real one again).
    public static void OverrideSeasonForTests(int? season) { overrideSeason = season; }

    public const string TopScore = "top_score";
    // RETIRED native boards (2026-11-08). The Star Dust and Worlds boards no longer exist in `All`: nothing is submitted,
    // queued, backfilled or read back for them on Play Games or Game Center, and the old store boards are simply left
    // unused (they can't be deleted; hide them in Play Console). The two ids live on as (1) the column ids of the shared
    // Firebase board and of the panel's DUST / WORLDS headers (SharedOnlyColumns below) and (2) the names the device
    // migration drops from the saved queues (LeaderboardService.MigrateRetiredBoards).
    public const string RunStarDust = "run_star_dust";
    public const string FurthestWorld = "furthest_world";
    // Runs that used a booster (Dust x2 / Hazard Clear), ranked by run score. Its star dust, worlds and power-ups
    // columns ride in the score tag. Store ids: SeasonConfig (new boards every season).
    public const string BoostedRuns = "boosted_runs";

    // The board the game used to have for speed. Speed is capped now
    // (SpeedRamp.Cap), so there is nothing to rank: the board is gone from
    // the table, nothing is submitted to it, and a value an older build left
    // in the offline queue under this id is dropped the next time the queue
    // is sent (LeaderboardService.Flush). The store-side board has to be
    // retired in the consoles (docs/leaderboards.md).
    public const string RetiredSpeedBoard = "top_speed";

    // The table. Order is tab order: the primary board first.
    public static LeaderboardBoard[] All { get { return overrideAll ?? table; } }

    // Tests: a table of their own (null: the real one again).
    static LeaderboardBoard[] overrideAll;
    public static void OverrideForTests(LeaderboardBoard[] boards) { overrideAll = boards; }

    // Column descriptors for the panel's DUST and WORLDS headers and for the shared board. They are NOT native boards:
    // both store ids are empty, so they are never Enabled / Usable and never in `All`. Get() still finds them.
    public static readonly LeaderboardBoard DustColumn = new LeaderboardBoard(RunStarDust, "", "", "Star Dust",
        "Most star dust collected in a single run.", LeaderboardSort.HigherIsBetter, FormatHundredths,
        run => (long)Math.Round(run.starDust * 100.0), 1);
    public static readonly LeaderboardBoard WorldsColumn = new LeaderboardBoard(FurthestWorld, "", "", "Worlds",
        "Most worlds cleared in a single run, across loops.", LeaderboardSort.HigherIsBetter, FormatWorlds,
        run => Math.Max(0, run.worldsCleared), 1);
    public static readonly LeaderboardBoard[] SharedOnlyColumns = { DustColumn, WorldsColumn };

    public static bool IsRetiredNative(string id) { return id == RunStarDust || id == FurthestWorld; }

    static readonly LeaderboardBoard[] table =
    {
        // The primary board. Season 3 ids (SeasonConfig.PlayGamesBoardIds / GameCenterBoardIds). Earlier seasons are kept as history
        // in SeasonConfig.Season1BoardIds / Season2BoardIds (CgkIopqxqbAPEAIQRQ, then CgkIopqxqbAPEAIQRA, before it CgkIopqxqbAPEAIQPg).
        new LeaderboardBoard(TopScore,
            SeasonConfig.PlayGamesBoardIds.TopScore,
            SeasonConfig.GameCenterBoardIds.TopScore,
            "Top Score",
            "Best score in a single run.",
            LeaderboardSort.HigherIsBetter,
            FormatScore,
            run => run.score,
            1),   // a 0-score run is never offered

        // Powered-up runs only (docs/leaderboards.md, "Power-Ups board"). Live on Android and iOS. Game Center carries no score
        // tag, so on iOS other players' rows show the score only (the own row is filled from the device record).
        new LeaderboardBoard(BoostedRuns,
            SeasonConfig.PlayGamesBoardIds.BoostedRuns,    // "Power-Ups (Season 3)" (Season 2: CgkIopqxqbAPEAIQRg, Season 1: CgkIopqxqbAPEAIQQg)
            SeasonConfig.GameCenterBoardIds.BoostedRuns,   // me.hapticgate.pause.boosted_runs_s3 (BEST_SCORE, high to low)
            "Power-Ups",
            "Best score in a run that used a booster or a paid Rez revive.",
            LeaderboardSort.HigherIsBetter,
            FormatScore,
            run => run.score,
            1,
            true),
    };

    public static LeaderboardBoard Get(string id)
    {
        foreach (var b in All) if (b.id == id) return b;
        foreach (var b in SharedOnlyColumns) if (b.id == id) return b;
        return null;
    }

    public static List<LeaderboardBoard> Enabled()
    {
        var list = new List<LeaderboardBoard>();
        foreach (var b in All) if (b.Enabled) list.Add(b);
        return list;
    }

    public static string FormatScore(long v)
    {
        return v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string FormatHundredths(long v)
    {
        return (v / 100) + "." + Math.Abs(v % 100).ToString("00");
    }

    // Worlds in one full pass: Space, Frost, Verdant, Ember, Tide, Storm, Desert = 7, and Spire = 8 from Season 3, when it
    // goes live (WorldManager.SpireLive; user 2026-12-20: Spire counts as world 8). The stored number is the raw count of worlds
    // cleared, so only its LABEL depends on the pass length, and a row keeps the scale of the season that wrote it: Seasons 1 and 2
    // (shipped players, 7 worlds a pass) always read 7; Season 3 on reads the live chain. Season 0 (no tag: a native board, the
    // local best) is this season's.
    public const int LastSevenWorldSeason = 2;
    public static int WorldsPerLoopFor(int season)
    {
        if (season >= 1 && season <= LastSevenWorldSeason) return 7;
        return WorldManager.SpireFlipped ? 8 : 7;
    }
    // This season's pass length (the live game: LoopRules, a run's own loop).
    public static int WorldsPerLoop { get { return WorldsPerLoopFor(0); } }

    // The loop a run that cleared `worlds` worlds is on: with 7 worlds a pass, 1 for 0..7, 2 for 8..14, 3 for 15..21
    // (clearing the 7th still reads LOOP 1); with Spire live 1 for 0..8, 2 for 9..16, 3 for 17..24.
    public static int LoopOfWorlds(long worlds) { return LoopOfWorlds(worlds, 0); }
    public static int LoopOfWorlds(long worlds, int season)
    {
        int per = WorldsPerLoopFor(season);
        if (worlds <= per) return 1;
        return (int)((worlds - 1) / per) + 1;
    }

    // "LOOP 2 \u00B7 WORLDS 8". WORLD (singular) for exactly 1, WORLDS otherwise.
    public const string WorldsSeparator = " \u00B7 ";
    public static string FormatWorlds(long worlds) { return FormatWorlds(worlds, 0); }
    public static string FormatWorlds(long worlds, int season)
    {
        if (worlds < 0) worlds = 0;
        return "LOOP " + LoopOfWorlds(worlds, season) + WorldsSeparator + (worlds == 1 ? "WORLD " : "WORLDS ") + worlds;
    }
}
