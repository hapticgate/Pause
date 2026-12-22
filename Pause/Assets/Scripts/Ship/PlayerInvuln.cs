using UnityEngine;

// Post-hit invulnerability ("i-frames"): losing a heart (a non-fatal hit)
// leaves the ship untouchable for PostHitInvulnSeconds while it blinks back
// into existence. The single clock for it lives here.
//
//   Damage   collisionDetection ignores every hazard (enemies, rocks, mines,
//            boss shots, elites) while Active: no heart is lost and nothing
//            is rammed or destroyed -- the ship passes through harmlessly, so
//            the window can't be farmed for kills. Pickups still collect.
//   Clock    world time: collisionDetection.turnTextsOff ticks it with
//            Time.deltaTime on running-world frames only, beside Cloak, so
//            the game's pause (timeScale 0) freezes it and the resume
//            slow-mo drains it in scaled time.
//   Stacking independent of the blue-atom shield (invTimer) and Cloak
//            (cloakTimer): the ship is safe while any of them runs, i.e. for
//            the longer of the two. Under a shield the shield takes the
//            hits (and still destroys what it touches); this clock neither
//            shortens nor stretches the shield, nor the shield it.
//   Visual   the hull's alpha (lifeControler reads HullAlpha): a fast
//            rematerialise flicker fading in, then a strobe that slows
//            toward the end and finishes on a ghost half-beat, so the snap
//            back to solid when it ends reads as a final flash. Hearts,
//            the floatie and the shield are other renderers and stay put.
//   Fatal    the last heart starts nothing: the death sequence is untouched.
public static class PlayerInvuln
{
    public const float PostHitInvulnSeconds = 2f;

    // Blink shape.
    public const float RematerialiseSeconds = .25f;
    public const float RematerialiseHz = 30f;
    public const float StartBlinkHz = 14f;   // strobe slows from this...
    public const float EndBlinkHz = 4f;      // ...to this at the end
    public const float GhostAlpha = .18f;

    static float remaining;
    // THE PAUSE-JUMP SAFE WINDOW (PauseAttackTuning.SafeSeconds, flag enemy_hp_bars): the ship is untouchable for a quarter of a second after the
    // resume, with a faint flicker, so it can get back in position. It runs on UNSCALED time of running frames only (the frozen pause does not
    // spend it, the resume slow-mo does not stretch it), beside the post-hit clock: the ship is safe while either runs.
    static float pauseSafe;
    // THE LEVEL-UP SAFE WINDOW (LevelUpBurst): a quarter second of invulnerability from the press that flies on after a pick, whatever the
    // enemy_hp_bars flag says. Unscaled time of running frames like the pause-jump window, no flicker (the burst ring is its cue).
    public const float LevelUpSafeSeconds = .25f;
    static float levelUpSafe;
    static bool levelUpFresh;   // the frame that opens the window is not drained: its hitch (the burst's first paint, a sound loading) must not eat the quarter second

    // World seconds of post-hit invulnerability left (0 when off).
    public static float Remaining { get { return remaining; } }
    public static bool Active { get { return remaining > 0f || pauseSafe > 0f || levelUpSafe > 0f; } }
    public static float LevelUpSafeRemaining { get { return levelUpSafe; } }

    // The world resumes after a pick: start the window (never shortens one running).
    public static void BeginLevelUpSafe() { levelUpSafe = Mathf.Max(levelUpSafe, LevelUpSafeSeconds); levelUpFresh = true; }
    // Seconds of the pause-jump window left (0 when off).
    public static float PauseSafeRemaining { get { return pauseSafe; } }
    public static bool PauseSafeActive { get { return pauseSafe > 0f; } }

    // A pause jump just landed: start the window (never shortens one running). A no-op with the flag off.
    public static void BeginPauseSafe()
    {
        if (!PauseAttackTuning.Active) return;
        pauseSafe = Mathf.Max(pauseSafe, PauseAttackTuning.SafeSeconds + RosterModules.PhaseSeconds);
    }

    // Runs the pause window down by real (unscaled) time of a running-world frame; clamps at zero.
    public static void TickUnscaled(float dt)
    {
        if (dt <= 0f) return;
        if (pauseSafe > 0f) pauseSafe = Mathf.Max(0f, pauseSafe - dt);
        if (levelUpSafe > 0f)
        {
            if (levelUpFresh) levelUpFresh = false;
            else levelUpSafe = Mathf.Max(0f, levelUpSafe - dt);
        }
    }

    // A heart was lost (not the last): start, or refresh, the window.
    public static void BeginPostHit() { Begin(PostHitInvulnSeconds + RosterModules.PhaseSeconds); }

    // Never shortens a window already running.
    public static void Begin(float seconds)
    {
        remaining = Mathf.Max(remaining, Mathf.Min(seconds, PostHitInvulnSeconds + RosterModules.PhaseSeconds));
    }

    // Runs the clock down by world (scaled) time; clamps at zero.
    public static void Tick(float dt)
    {
        if (remaining > 0f && dt > 0f) remaining = Mathf.Max(0f, remaining - dt);
    }

    public static void Reset() { remaining = 0f; pauseSafe = 0f; levelUpSafe = 0f; levelUpFresh = false; }

    // The hull's alpha this frame. Solid when off, and while the blue-atom
    // shield is up (the bubble already says "protected").
    public static float HullAlpha
    {
        get
        {
            if (!Active || collisionDetection.atomCheck) return 1f;
            if (remaining <= 0f && pauseSafe <= 0f) return 1f;   // only the level-up window: the hull stays solid
            if (remaining <= 0f) return PauseSafeAlpha(PauseAttackTuning.SafeSeconds - pauseSafe);   // only the quiet pause window: a faint flicker
            return Alpha(PostHitInvulnSeconds - remaining);
        }
    }

    // Blink alpha `elapsed` world seconds into the window. Pure (tests).
    public static float Alpha(float elapsed)
    {
        const float D = PostHitInvulnSeconds;
        if (elapsed < 0f || elapsed >= D) return 1f;

        if (elapsed < RematerialiseSeconds)
        {
            // Blinking back into existence: a fast flicker fading in.
            float k = elapsed / RematerialiseSeconds;
            bool lit = Frac(elapsed * RematerialiseHz) < .5f;
            return lit ? k : GhostAlpha * k;
        }

        // Strobe whose frequency eases linearly from StartBlinkHz to
        // EndBlinkHz; phase is its integral, a whole number of cycles at D,
        // so the last half-beat is the ghost one and the end snaps solid.
        float phase = elapsed * (StartBlinkHz + (EndBlinkHz - StartBlinkHz) * elapsed / (2f * D));
        return Frac(phase) < .5f ? 1f : GhostAlpha;
    }

    // The faint flicker of the pause-jump window, `elapsed` seconds in: the hull dips to FlickerLow and back at FlickerHz, never near invisible. Pure (tests).
    public static float PauseSafeAlpha(float elapsed)
    {
        if (elapsed < 0f || elapsed >= PauseAttackTuning.SafeSeconds) return 1f;
        return Frac(elapsed * PauseAttackTuning.FlickerHz) < .5f ? 1f : PauseAttackTuning.FlickerLow;
    }

    // Strobe frequency at `elapsed` (for tests: it slows toward the end).
    public static float BlinkHz(float elapsed)
    {
        return Mathf.Lerp(StartBlinkHz, EndBlinkHz, Mathf.Clamp01(elapsed / PostHitInvulnSeconds));
    }

    static float Frac(float x) { return x - Mathf.Floor(x); }
}
