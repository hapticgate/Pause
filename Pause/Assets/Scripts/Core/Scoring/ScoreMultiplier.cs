using System;

// The max-speed streak: hold the speed cap (HUD 35) for StreakSeconds without losing a heart and every point scored from then
// on is worth Factor times as much, until a heart is lost or the player's own speed drops below the cap. Every number is a named constant
// here (nothing else hard-codes 15 or 2).
//
// How it runs:
//   * RunScore.Tick calls Tick(dt, speed) on running frames only, with the world's own dt, so paused time (pause menu,
//     scripted freezes, the run's entry) never advances or breaks the streak. Runs that do not score never tick.
//   * "At the cap" is moveBackGround.speed (the natural ramp plus any limit-break boost) >= SpeedRamp.Cap - CapEpsilon. A
//     world change does not touch the streak; only a real speed change does.
//   * A speed the GAME forces is not the player's: while a boss holds the ship at 20 (BossEncounter.SpeedLocked: drain-in, fight,
//     outro, and from there until the next world starts: SpeedRamp.CarryPending), the low pass holds it (AltitudeSpeed.Held) or a world
//     entry runs (WorldEntry.Active), the streak is FROZEN
//     (RunScore.Tick calls Hold): x2 stays on and keeps multiplying what is scored, a building streak keeps its progress; neither
//     breaks. Losing a heart still breaks it. Back in normal flight, a speed under the cap breaks it as before.
//   * collisionDetection calls OnHeartLost when a hit costs a heart (the killing one too). Shielded / cloaked / invulnerable
//     hits cost nothing and do not break it. Healing does not extend or restore it.
//   * RunScore.BeginRun resets everything.
//   * The multiplier applies to points gained while active, through the one place RunScore adds score (RunScore.Gain);
//     earlier points are never revalued, and RunScore.Total keeps its meaning.
//
// No allocation: statics and value types only.
public static class ScoreMultiplier
{
    // ---- tunables ----
    // Seconds at the cap, without losing a heart, before the multiplier starts.
    public const float StreakSeconds = 15f;
    // What score gained while it is active is multiplied by.
    public const int Factor = 2;
    // Speed counts as "at the cap" this close under it (HUD units are 0.01).
    public const float CapEpsilon = .0005f;
    // Float slack so exactly StreakSeconds of dt steps always trips it.
    const double Slack = 1e-4;
    // HUD cue: the progress bar shows once the streak has run this long.
    public const float CueShowAfterSeconds = 2f;
    // HUD cue: the bar fills in steps of this many seconds (chunky, pixel).
    public const float CueStepSeconds = .5f;
    // HUD cue: how long the "just lost" feedback stays on screen.
    public const float LossCueSeconds = .6f;

    static double streak;
    static double secondsIn2x;
    static bool active;
    static int startedCount;
    static int lostCount;

    // ---- state ----
    public static bool Active { get { return active; } }
    // Seconds held at the cap (capped at StreakSeconds once active).
    public static float Streak { get { return (float)streak; } }
    // 0..1 toward the multiplier (1 while active).
    public static float Progress01 { get { return active ? 1f : (float)Math.Min(1d, streak / StreakSeconds); } }
    // The multiplier right now: Factor while active, else 1.
    public static int Current { get { return active ? Factor : 1; } }
    // This run's time spent at x2 (a stat for future achievements).
    public static float SecondsIn2x { get { return (float)secondsIn2x; } }
    // Times it came on / ended while active this run (the HUD plays its
    // one-shots when these change; a Reset never changes them).
    public static int StartedCount { get { return startedCount; } }
    public static int LostCount { get { return lostCount; } }

    public static bool AtCap(float speed) { return speed >= SpeedRamp.Cap - CapEpsilon; }

    public static void Reset()
    {
        streak = 0d;
        secondsIn2x = 0d;
        active = false;
        // a reset is silent: the one-shot counters are left alone
    }

    // `dt`: the world's running delta (0 / negative while frozen: nothing
    // happens). `speed`: moveBackGround.speed.
    public static void Tick(float dt, float speed)
    {
        if (dt <= 0f) return;
        if (!AtCap(speed)) { Break(); return; }
        if (active) { secondsIn2x += dt; return; }
        streak += dt;
        if (streak >= StreakSeconds - Slack)
        {
            streak = StreakSeconds;
            active = true;
            startedCount++;
        }
    }

    // A frame the game forces the speed (see the header): the streak neither builds nor breaks; only the x2 time stat runs.
    public static void Hold(float dt)
    {
        if (dt > 0f && active) secondsIn2x += dt;
    }

    public static void OnHeartLost() { Break(); }

    static void Break()
    {
        if (active) lostCount++;
        active = false;
        streak = 0d;
    }

    // THE LOW PASS ADDS TO IT. The streak cannot build or break while the low pass
    // holds the ship at 20 (RunScore.Tick), but a x2 carried into the dive keeps paying, and with the pass's own bonus (`low`,
    // RunScore.LowBonus) the two ADD: x2 + x1.5 = x3.5, not multiply. Without the x2 the pass pays x1.5 alone;
    // outside the pass (`low` <= 1) this is just Current. One combined factor, applied once (RunScore.Earn).
    public static float FactorFor(bool on, float low)
    {
        if (low <= 1f) return on ? Factor : 1f;
        return on ? Factor + low : low;
    }

    public static float FactorWith(float low) { return FactorFor(active, low); }

    // `points` earned at the combined factor (rounded). Never negative, never overflows.
    public static int Earn(int points, float low)
    {
        if (points <= 0) return 0;
        double v = Math.Round(points * (double)FactorWith(low));
        return v > int.MaxValue ? int.MaxValue : (int)v;
    }

    // `points` as earned while the multiplier is (or is not) on. Never
    // negative, never overflows.
    public static int Gain(int points)
    {
        if (points <= 0) return 0;
        if (!active) return points;
        long v = (long)points * Factor;
        return v > int.MaxValue ? int.MaxValue : (int)v;
    }

    public static float Gain(float points)
    {
        return points <= 0f ? 0f : active ? points * Factor : points;
    }
}
