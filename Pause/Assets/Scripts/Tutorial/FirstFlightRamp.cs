using UnityEngine;

// FIRST FLIGHT's gentle start (docs/tutorial.md): the first real run after the cold open does not open at the
// normal intensity. In World 1 of that run only, the spawn director is eased in:
//
//   - enemies arrive one at a time and far apart at first (the spawn rate and the number of threats allowed on the
//     board both start low), and both rise smoothly to the normal curve over RampSeconds;
//   - the things a first-time hint has to introduce are held back until there is room for that hint to land alone:
//     the asteroid field and world hazards, rail mines (and their lasers), then elites.
//
// THE CALM ARRIVAL IS NOT TOUCHED. enmiesOnBoard's own opening rule stays exactly as it is: 8 s with nothing spawning
// (skipped by a ship that launches at SPEED 10+), then the board filling one slot at a time, opening heavy first. The
// ramp is added on top and its clock only runs while the spawn director is spawning (Advance, from its spawn step):
// it starts where the calm window ends, or at once for a fast ship.
//
// It is not a separate mode. It multiplies into the spawn director's own roll (enmiesOnBoard.RollWith, next to the
// adaptive flow and the power creep), lowers EnemyDensity's own threat ceiling, and adds a "not yet" to the gates the
// directors already have; at RampSeconds every factor is exactly 1 and every gate is open. The boss clock is untouched.
//
// WHICH RUN: the cold open's end (ColdOpen.MarkDone: passed or skipped; a fresh install, a Season 2 restart, an
// Options > Tutorial replay) leaves a saved mark; the next real run takes it (BeginRun) and is the eased one. Any
// later run -- a Replay after a death, PLAY from the menu -- is today's run, unchanged.
public static class FirstFlightRamp
{
    // ---- tuning (everything in one place; seconds are seconds of spawning in World 1: from the calm window's end) ----
    //
    // RampSeconds 75: the normal Space level reaches its "Asteroid field" phase at ~70 s and its boss warning at
    // 160 s (boss at 190 s), so by 75 s the run is on the normal curve with 85 s of ordinary play before the warning.
    public const float RampSeconds = 75f;
    // The spawn rate against normal at the first second: 40 %. With the warm-up phase's 2.4 - 3.4 s enemy interval
    // that is one enemy every ~7 s at the start (the blink hint's enemy), ~4.7 s at 30 s, normal from 75 s.
    public const float StartRate = .4f;
    // Threats allowed on the board at once at the first second (normal: 11). 1 = a new enemy only comes once the
    // board is clear: singles, no formations. ~1.5 at 10 s, ~4.5 at 30 s, ~10 at 60 s, normal from 75 s.
    public const float StartThreats = 1f;
    // What is held back, and until when (each after the hint before it has had its time; a chip lasts its reading time,
    // 3 - 4.2 s, then .8 s of air before the next: FirstTimeHints.DwellSeconds, GapSeconds):
    public const float HazardAt = 25f;   // the asteroid field and world hazards (40 s until the star dust and shot atom chips were retired, 2026-12-14)
    public const float MineAt = 50f;     // rail mines and their lasers: the aim-line hint gets a clear board (normal: from 0 s)
    public const float EliteAt = 85f;    // elites: last, on the normal curve, 75 s before the boss warning (normal: from 60 s in the run's first world, 45 s in later ones: EliteDirector)

    public const string PrefsKey = "first_flight_ramp_due";
    public enum Held { Hazard, Mine, Elite }

    public static bool Active { get; private set; }
    // Tests: the ramp's clock (seconds), instead of the world's level clock.
    public static System.Func<float> SecondsOverride;

    // The cold open just ended: the next real run is the eased one.
    public static void Arm()
    {
        if (PlayerPrefs.GetInt(PrefsKey, 0) == 1) return;
        PlayerPrefs.SetInt(PrefsKey, 1);
        PrefsSaver.MarkDirty();
    }

    public static bool Armed { get { return PlayerPrefs.GetInt(PrefsKey, 0) == 1; } }

    // A run begins (score.Awake). The mark is taken by the first REAL run, and only that run is eased.
    public static void BeginRun(bool realRun)
    {
        Active = false;
        clock = 0f;
        if (!realRun || !Armed) return;
        PlayerPrefs.DeleteKey(PrefsKey);
        PrefsSaver.MarkDirty();
        Active = true;
    }

    public static void Reset() { Active = false; SecondsOverride = null; clock = 0f; }

    static float clock;

    // One step of the spawn director's spawning (enmiesOnBoard.spawn: only after its calm window, never while a boss or
    // a transition suspends it): the ramp's clock.
    public static void Advance(float dt)
    {
        if (Active && dt > 0f && InWorldOne) clock += dt;
    }

    // World 1 on the first pass (boards without a world -- probes, tests -- count as it).
    static bool InWorldOne { get { return WorldManager.Instance == null || (WorldManager.SpawnWorld == 0 && RunLoop.Index == 0); } }

    // Seconds into the ramp, or RampSeconds and over when nothing is eased (not the first run, not World 1, a later loop).
    public static float Seconds
    {
        get
        {
            if (!Active) return float.MaxValue;
            if (SecondsOverride != null) return SecondsOverride();
            return InWorldOne ? clock : float.MaxValue;
        }
    }

    public static bool Easing { get { return Seconds < RampSeconds; } }

    // 0 at the first second .. 1 from RampSeconds on (smoothstep: no kink at either end).
    public static float K(float seconds)
    {
        float x = Mathf.Clamp01(seconds / RampSeconds);
        return x * x * (3f - 2f * x);
    }

    // The spawn rate against normal at `seconds` (pure), and right now.
    public static float RateAt(float seconds) { return Mathf.Lerp(StartRate, 1f, K(seconds)); }
    public static float RateScale { get { float s = Seconds; return s >= RampSeconds ? 1f : RateAt(s); } }

    // The threat ceiling at `seconds` for a normal ceiling of `normal` (pure), and right now.
    public static float ThreatsAt(float seconds, float normal)
    {
        if (seconds >= RampSeconds || normal <= StartThreats) return normal;
        return Mathf.Lerp(StartThreats, normal, K(seconds));
    }
    public static float Threats(float normal) { float s = Seconds; return s >= RampSeconds ? normal : ThreatsAt(s, normal); }

    public static float OpensAt(Held what)
    {
        switch (what)
        {
            case Held.Hazard: return HazardAt;
            case Held.Mine: return MineAt;
            default: return EliteAt;
        }
    }

    // May `what` appear yet? Always, outside the eased run.
    public static bool Allows(Held what) { return Seconds >= OpensAt(what); }
}
