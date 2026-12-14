using UnityEngine;

// DUST LEVEL-UPS (FeatureFlags.DustLevelUp, ON by default since 1.5.0; docs/dust-levelup.md).
//
// With the flag on, a run has a LEVEL. Star dust drops only from enemy deaths (DustDrops); every piece caught is worth its
// face value in experience (1 / 3 / 5; the wallet gets the pickup's usual value), and the experience fills the level bar on the score board
// (LevelBarHud). A full bar is a level-up: the bar empties (the overflow carries), the level goes up one and a
// pick-1-of-3 drone upgrade opens (DronePicks, PickSource.LevelUp, the Enemy odds). The level is the run's: BeginRun
// puts it back to 1.
//
// THE CURVE (Need): experience to go from `level` to the next. A gentle start, then a real grind:
//   levels 1..SteepFrom   FirstNeed + EarlyStep x k + EarlyCurve x k^2  (k = level - 1):  10 23 40 61 86 115 148
//   past SteepFrom        the level before x LateGrowth (x1.35 a level):  200 270 364 491 663 896 1209 1632 ...
// (Scaled up with the thicker shower of 2026-12-14 -- about 1.65x the experience a second -- so the levels arrive when
// they did: the first within the first ten seconds, the middle ones about one a minute, and from level 8 each takes
// minutes.) DustLevelUpTest prints the curve and the simulated arrival times.
public static class RunLevel
{
    // The flag itself (the dev page, tests).
    public static bool On { get { return ForceForTests || (!ForceOffForTests && FeatureFlags.On(FeatureFlags.DustLevelUp)); } }
    // Editor tests and still captures only (ScreenFit switches developer mode, and with it every flag override, off).
    public static bool ForceForTests;
    // Editor tests only: the OLD rules (the flag's off path) whatever the default. The test sandbox sets it for every suite,
    // so the suites written for the economy before 1.5.0 (trails, the trickle, random coins and drone drops) never depend
    // on the default; DustLevelUpTest and the suites about the new rules turn ForceForTests on (it wins) or clear this.
    public static bool ForceOffForTests;
    // The new economy and levelling run: the flag on, in a real or developer run (a flagged practice run keeps the old rules).
    public static bool Active { get { return On && !startMenu.youAreInTutorial; } }

    public const int FirstNeed = 10, EarlyStep = 11, EarlyCurve = 2;
    public const int SteepFrom = 7;            // the last level on the gentle curve
    public const float LateGrowth = 1.35f;     // x a level past it

    public static int Need(int level)
    {
        int k = Mathf.Clamp(level, 1, SteepFrom) - 1;
        int need = FirstNeed + EarlyStep * k + EarlyCurve * k * k;
        if (level <= SteepFrom) return need;
        return Mathf.RoundToInt(need * Mathf.Pow(LateGrowth, level - SteepFrom));
    }

    // Total dust caught to REACH `level` from a fresh run (level 1 = 0).
    public static int TotalFor(int level)
    {
        int sum = 0;
        for (int l = 1; l < level; l++) sum += Need(l);
        return sum;
    }

    public static int Level { get; private set; } = 1;
    // EXPERIENCE IS COUNTED IN QUARTERS (a 0.25 piece is one): four 0.25s are exactly a 1, with nothing to drift.
    public static int XpQuarters { get; private set; }      // toward the next level
    public static int TotalQuarters { get; private set; }   // caught this run
    public static int Xp { get { return XpQuarters / 4; } }             // whole points toward the next level
    public static int TotalXp { get { return TotalQuarters / 4; } }
    public static float XpExact { get { return XpQuarters * .25f; } }
    public static int LevelUps { get; private set; }    // this run
    public static int Version { get; private set; }     // bumped on every change (the bar redraws on it)
    public static float Fill { get { return Mathf.Clamp01(XpQuarters / (4f * Need(Level))); } }
    // Unscaled time of the latest level-up (the bar's flash); negative: none this run.
    public static float LevelledAt { get; set; } = -1f;

    public static void BeginRun()
    {
        Level = 1; XpQuarters = 0; TotalQuarters = 0; LevelUps = 0; LevelledAt = -1f; carry = 0f;
        Version++;
    }

    // The experience of one caught piece: its face value.
    public static int PointsOf(DustSize size) { return DustDropTuning.Points(size); }

    // THE FIRST-EVER RUN LEVELS SLOWLY (user, 2026-12-14: "just slow down the first time ever play and tutoral"). While the
    // first real run after the cold open is still eased (FirstFlightRamp.Easing: its 75 s in World 1), a caught piece
    // counts FirstFlightXpShare of its experience (the fraction carries, so the bar still creeps with every catch), and
    // at most FirstFlightLevelUps level-up can be earned: past that the bar waits just short of full until the easing
    // ends. The wallet is not touched (collisionDetection pays it as ever). A flagged practice run levels nothing at all
    // (Active is false). Every later run: the full pace.
    public const float FirstFlightXpShare = .3f;
    public const int FirstFlightLevelUps = 1;
    static float carry;
    public static bool FirstFlightSlow { get { return FirstFlightRamp.Easing; } }

    // A piece of star dust was caught (collisionDetection). Returns the level-ups it caused (each queued a pick).
    public static int OnDustCaught(DustSize size) { return OnQuartersCaught(4 * PointsOf(size)); }

    // ... or any piece, by its worth in quarters (a fraction is 1, 2 or 3).
    public static int OnQuartersCaught(int quarters)
    {
        if (quarters <= 0) return 0;
        if (!FirstFlightSlow) return AddQuarters(quarters);
        carry += quarters * FirstFlightXpShare;
        int whole = Mathf.FloorToInt(carry + 1e-4f);
        carry -= whole;
        Version++;   // (the bar's own redraw; the whole quarters land below)
        return AddQuarters(whole);
    }

    public static int AddXp(int points) { return AddQuarters(4 * points); }

    public static int AddQuarters(int quarters)
    {
        if (quarters <= 0) return 0;
        XpQuarters += quarters; TotalQuarters += quarters;
        int ups = 0;
        while (XpQuarters >= 4 * Need(Level))
        {
            // the first flight's one level-up is taken: the bar waits, a point short of full
            if (FirstFlightSlow && LevelUps >= FirstFlightLevelUps) { XpQuarters = 4 * (Need(Level) - 1); break; }
            XpQuarters -= 4 * Need(Level);
            Level++; LevelUps++; ups++;
            LevelledAt = Time.unscaledTime;
            DronePicks.Queue(PickSource.LevelUp);
            LevelUpAchievements.OnLevel(Level);
        }
        Version++;
        return ups;
    }
}
