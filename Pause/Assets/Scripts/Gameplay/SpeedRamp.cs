using System;
using UnityEngine;

// The single owner of the difficulty ramp on moveBackGround.speed.
//
// moveBackGround sits on both side walls; every instance calls Tick on its running frames and a frame guard counts only
// the first call per frame, so the ramp runs once per frame (WorldManager.ApplyDifficulty gives every instance it).
//
// THE CAP AND THE EASE. Natural speed never passes Cap (HUD 35) in any world or loop. The ramp keeps the world's rate
// up to EaseKnee, then the rate falls as the square root of what is left: a parabola reaching the cap with zero slope.
// Tick, SpeedAfter, DistanceOver and SecondsToCover all follow that curve.
//
// THE LIMIT BREAK. moveBackGround.speed is natural + Boost, the blue atom's shield boost: the only way effective speed
// passes the cap. It rises while the shield is up and settles to 0 after. Distance, score and the level clock read the
// effective speed. (docs/speed-and-loops.md)
public static class SpeedRamp
{
    // ---- tunables: the curve ----
    // The natural speed limit (moveBackGround.speed; HUD 35) ...
    public static float Cap = .35f;
    // ... and where the ramp starts easing into it (HUD 25).
    public static float EaseKnee = .25f;

    // ---- tunables: the limit break ----
    // Each blue atom caught while shielded adds this to the boost ...
    public static float BoostPerAtom = .05f;
    // ... up to this much over natural speed (HUD 45 at the cap).
    public static float MaxBoost = .10f;
    // The boost comes on / eases off at these rates (per second of flight).
    public static float BoostRisePerSecond = .25f;
    public static float BoostSettlePerSecond = .05f;

    // The cap as the HUD shows it (35).
    public static int CapHud { get { return Mathf.RoundToInt(Cap * 100f); } }

    // ---- the limit break ----

    static float boost, boostTarget;

    // What the boost adds to the natural speed right now.
    public static float Boost { get { return boost; } }
    public static float BoostTarget { get { return boostTarget; } }
    // The ramp's own speed: moveBackGround.speed without the boost.
    public static float Natural { get { return Mathf.Max(0f, moveBackGround.speed - boost); } }
    // Past the cap on the boost (the HUD read-out is above the cap's).
    public static bool LimitBroken
    {
        get { return boost > 0f && Mathf.RoundToInt(moveBackGround.speed * 100f) > CapHud; }
    }

    // A blue atom was caught (collisionDetection). Nothing while a boss
    // holds the speed (BossEncounter.SpeedLocked).
    public static void AddBoost()
    {
        if (BossEncounter.SpeedLocked || AltitudeSpeed.Held) return;   // (a boss, or the low pass, holds the speed)
        boostTarget = Mathf.Min(MaxBoost, boostTarget + BoostPerAtom);
    }

    // The shield ended: the boost eases off (Tick).
    public static void EndBoost() { boostTarget = 0f; }

    // Something else takes the speed over (a boss): the boost is gone at
    // once and the speed is left at its natural value.
    public static void CancelBoost()
    {
        moveBackGround.speed = Natural;
        boost = boostTarget = 0f;
    }

    // A new scene / run: no boost, the speed untouched.
    public static void ResetBoost() { boost = boostTarget = 0f; AfterburnerSync(); }

    // ---- THE SPEED A WORLD ENDS AT IS THE SPEED THE NEXT ONE STARTS AT ----
    // A boss forces the ship down to FightSpeed (20). When its intro starts, the speed the pilot had (limit-break boost included, never past the
    // cap) is remembered; the next world's arrival (WorldManager) starts at the HIGHER of that and what the old rules give (the ship's start
    // speed with the AFTERBURNER module on top), capped at Cap. A new run clears it and starts at the ship's normal start speed. While one is
    // pending the x2 streak is frozen (RunScore.Tick): the boss, the way out and the arrival never cost it.
    static float carried = float.NaN;
    public static bool CarryPending { get { return !float.IsNaN(carried); } }
    public static float Carried { get { return float.IsNaN(carried) ? 0f : carried; } }
    public static void Carry(float speed) { if (!CarryPending) carried = Mathf.Clamp(speed, 0f, Cap); }
    public static void ClearCarried() { carried = float.NaN; }
    // The arrival speed: max(the carried one, `arrival`) under the cap; the carry is used up.
    public static float StartWithCarry(float arrival)
    {
        float c = Carried;
        if (CarryPending) c += abPending;   // an AFTERBURNER step picked while the boss held the speed still lands
        carried = float.NaN;
        return Mathf.Min(Cap, Mathf.Max(arrival, c));
    }

    // ---- AFTERBURNER (the module): a pick or level-up raises the flight speed AT ONCE, not just at the next world ----
    // The step is the module's gain (RosterModules.AfterburnerBonus) of the ship's start speed (the same maths ShipStartSpeed.EquippedSpeed
    // uses for a world's start); it eases in over AfterburnerEaseSeconds, never past the cap, and waits while a boss / the low pass / an entry
    // holds the speed. A world's start (SetNatural) and a new run already include the bonus, so they drop what is pending.
    public const float AfterburnerEaseSeconds = .8f;
    static float abSeen = float.NaN, abPending, abRate;
    public static float AfterburnerPending { get { return abPending; } }
    static void AfterburnerSync() { abSeen = RosterModules.AfterburnerBonus; abPending = 0f; abRate = 0f; }
    // Pure core (tests drive it): the natural speed after one frame. `bonusNow`: the module's bonus now; `hud`: the ship's start speed (HUD).
    public static float AfterburnerStep(float natural, float dt, float bonusNow, float hud, bool locked, float cap)
    {
        if (float.IsNaN(abSeen)) abSeen = bonusNow;   // (a drop, the chip knocked out, never lowers it: the step is paid once, it cannot be farmed)
        if (bonusNow > abSeen)
        {
            abPending += hud / 100f * (bonusNow - abSeen);
            abRate = abPending / AfterburnerEaseSeconds;
            abSeen = bonusNow;
        }
        if (locked || abPending <= 0f || dt <= 0f) return natural;
        float step = Mathf.Min(abPending, abRate * dt);
        abPending = abPending - step < 1e-6f ? 0f : abPending - step;
        return Mathf.Min(natural + step, Mathf.Max(natural, cap));
    }
    public static void AfterburnerReset() { abSeen = float.NaN; abPending = 0f; abRate = 0f; }

    // Sets the natural speed (a run's start, a portal's arrival), never past
    // the cap; a boost in progress rides on top of it.
    public static void SetNatural(float natural)
    {
        boost = Mathf.Min(boost, Mathf.Max(0f, moveBackGround.speed));
        AfterburnerSync();
        HitSlowdown.Clear();   // a start or arrival speed replaces any hit ease
        moveBackGround.speed = Mathf.Clamp(natural, 0f, Cap) + boost;
    }

    static float StepBoost(float dt)
    {
        if (boost < boostTarget) return Mathf.Min(boostTarget, boost + BoostRisePerSecond * dt);
        if (boost > boostTarget) return Mathf.Max(boostTarget, boost - BoostSettlePerSecond * dt);
        return boost;
    }

    // ---- the curve ----

    // A world's cap: never past Cap, whatever a wall was given.
    static float CapOf(float max) { return Mathf.Min(max, Cap); }
    // Where the ease into `cap` starts.
    static float KneeOf(float cap) { return Mathf.Max(0f, cap - Mathf.Max(0f, Cap - EaseKnee)); }

    // The ramp rate at `speed` for a world whose base rate is `rate`.
    public static float RateAt(float speed, float rate)
    {
        float cap = Cap, knee = KneeOf(cap);
        if (speed >= cap) return 0f;
        if (speed <= knee || cap <= knee) return rate;
        return rate * Mathf.Sqrt((cap - speed) / (cap - knee));
    }

    // Seconds the ease takes from the knee to the cap ...
    static float EaseSeconds(float rate, float cap, float knee) { return 2f * (cap - knee) / rate; }
    // ... how far into it `v` is ...
    static float EaseClock(float v, float rate, float cap, float knee)
    {
        return EaseSeconds(rate, cap, knee) * (1f - Mathf.Sqrt(Mathf.Clamp01((cap - v) / (cap - knee))));
    }
    // ... the speed at a reading of that clock ...
    static float EaseSpeed(float clock, float rate, float cap, float knee)
    {
        float k = 1f - Mathf.Clamp01(clock / EaseSeconds(rate, cap, knee));
        return cap - (cap - knee) * k * k;
    }
    // ... and the distance flown between two readings.
    static float EaseDistance(float from, float to, float rate, float cap, float knee)
    {
        float T = EaseSeconds(rate, cap, knee);
        float a = 1f - Mathf.Clamp01(from / T), b = 1f - Mathf.Clamp01(to / T);
        return cap * (to - from) - (cap - knee) * T / 3f * (a * a * a - b * b * b);
    }

    // `speed` after `dt` seconds of ramp toward the cap (a speed already at
    // or over it is left alone).
    public static float Advance(float speed, float rate, float dt)
    {
        if (dt <= 0f || rate <= 0f) return speed;
        return Mathf.Max(speed, SpeedAfter(speed, rate, Cap, dt));
    }

    // Test hooks: edit-mode tests can't advance Time.frameCount or set
    // Time.deltaTime.
    public static Func<int> FrameOverride;
    public static Func<float> DeltaOverride;

    static int lastFrame = int.MinValue;

    static int Frame => FrameOverride != null ? FrameOverride() : Time.frameCount;
    static float Delta => DeltaOverride != null ? DeltaOverride() : Time.deltaTime;

    // One frame of flight: the natural speed climbs the curve toward `max`
    // (never past Cap) and the boost moves toward its target. Returns false
    // when another caller already ticked this frame.
    public static bool Tick(float ratePerSecond, float max)
    {
        int frame = Frame;
        if (frame == lastFrame) return false;
        lastFrame = frame;

        float dt = Delta;
        // (someone zeroed the speed under a boost: the boost goes with it)
        boost = Mathf.Min(boost, Mathf.Max(0f, moveBackGround.speed));
        float natural = moveBackGround.speed - boost;
        float cap = CapOf(max);
        float abBonus = RosterModules.AfterburnerBonus;   // (the ship's start speed is read only when the module just grew: no per-frame work)
        natural = AfterburnerStep(natural, dt, abBonus, abBonus > abSeen ? ShipStartSpeed.EquippedHud() : 0f, BossEncounter.SpeedLocked || AltitudeSpeed.Held || WorldEntry.Active, cap);
        if (natural < cap && dt > 0f && ratePerSecond > 0f)
            natural = Mathf.Min(Mathf.Max(natural, SpeedAfter(natural, ratePerSecond, cap, dt)), cap);
        natural = HitSlowdown.Step(natural, dt);   // a hit's eased slowdown (HitSlowdown)
        boost = StepBoost(dt);
        moveBackGround.speed = natural + boost;
        return true;
    }

    public static void ResetFrameGuard()
    {
        lastFrame = int.MinValue;
    }

    // ---- the ramp as a curve (pure; WorldManager measures worlds with it) ----
    // Speed starts at v0, climbs `rate` per second to the knee, eases into
    // the cap (min(max, Cap)) and holds. A start at or above the cap holds
    // where it is (the ramp never lowers a speed).

    // Speed after `seconds` on the curve.
    public static float SpeedAfter(float v0, float rate, float max, float seconds)
    {
        float v = Mathf.Max(0f, v0), cap = CapOf(max), knee = KneeOf(cap);
        if (seconds <= 0f || rate <= 0f || v >= cap) return v;
        if (v < knee)
        {
            float tk = (knee - v) / rate;
            if (seconds <= tk) return v + rate * seconds;
            v = knee;
            seconds -= tk;
        }
        if (cap <= knee) return cap;
        return EaseSpeed(EaseClock(v, rate, cap, knee) + seconds, rate, cap, knee);
    }

    // Distance (speed x seconds) flown in `seconds`.
    public static float DistanceOver(float v0, float rate, float max, float seconds)
    {
        if (seconds <= 0f) return 0f;
        float v = Mathf.Max(0f, v0), cap = CapOf(max), knee = KneeOf(cap), d = 0f;
        if (rate <= 0f || v >= cap) return v * seconds;
        if (v < knee)
        {
            float tk = (knee - v) / rate;
            if (seconds <= tk) return v * seconds + .5f * rate * seconds * seconds;
            d = v * tk + .5f * rate * tk * tk;
            v = knee;
            seconds -= tk;
        }
        if (cap <= knee) return d + cap * seconds;
        float T = EaseSeconds(rate, cap, knee), c0 = EaseClock(v, rate, cap, knee);
        float left = T - c0;
        if (seconds <= left) return d + EaseDistance(c0, c0 + seconds, rate, cap, knee);
        return d + EaseDistance(c0, T, rate, cap, knee) + cap * (seconds - left);
    }

    // Seconds needed to fly `distance` (the inverse of DistanceOver).
    // Infinity when the speed is and stays zero.
    public static float SecondsToCover(float v0, float rate, float max, float distance)
    {
        if (distance <= 0f) return 0f;
        float v = Mathf.Max(0f, v0), cap = CapOf(max), knee = KneeOf(cap), t = 0f;
        if (rate <= 0f || v >= cap) return v > 0f ? distance / v : float.PositiveInfinity;
        if (v < knee)
        {
            float tk = (knee - v) / rate;
            float dk = v * tk + .5f * rate * tk * tk;
            if (distance <= dk) return (-v + Mathf.Sqrt(v * v + 2f * rate * distance)) / rate;
            distance -= dk;
            t = tk;
            v = knee;
        }
        if (cap <= knee) return cap > 0f ? t + distance / cap : float.PositiveInfinity;
        float T = EaseSeconds(rate, cap, knee), c0 = EaseClock(v, rate, cap, knee);
        float whole = EaseDistance(c0, T, rate, cap, knee);
        if (distance >= whole) return t + (T - c0) + (distance - whole) / cap;
        // inside the ease: distance grows with the clock (bisection, no allocation)
        float lo = c0, hi = T;
        for (int i = 0; i < 40; i++)
        {
            float mid = .5f * (lo + hi);
            if (EaseDistance(c0, mid, rate, cap, knee) < distance) lo = mid; else hi = mid;
        }
        return t + .5f * (lo + hi) - c0;
    }
}
