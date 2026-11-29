using UnityEngine;

// Every hit slows the ship, and they stack down to a floor.
//
// The user's words: "when the player is hit they lose speed and they can keep
// losing speed until they reach 5 if they keep getting hit with a lot of
// health floor is 5".
//
// THE RULE. Each hit that costs a heart takes HitLossHud (5) off the live
// natural speed, hit after hit, down to FloorHud (5). Never below it; a ship
// already at or under it is left alone (a hit never raises a speed either).
// HUD units: SPEED 15 is moveBackGround.speed .15. The normal ramp (SpeedRamp)
// carries on from the reduced speed, so the speed is earned back; nothing
// resets to the start speed. ScoreRules.SpeedTierHud reads the live speed, so
// the score's speed multiplier drops with it.
//
// THE EASE. The drop is eased in over EaseSeconds (SpeedRamp.Tick calls Step)
// so the world doesn't jerk; hits during an ease add to the target (floored).
// The HUD's SPEED number flashes red (FlashAt, HudStyler).
//
// WHAT COUNTS. The same event as a lost heart (collisionDetection's unshielded
// branch, where ScoreMultiplier.OnHeartLost fires). Shield, Cloak, post-hit
// i-frames and a Hazard Clear save are no hit. Not in the tutorial, not on the
// killing hit, not while a boss holds the speed (BossEncounter.SpeedLocked) or
// a world entry runs (WorldEntry.Active); the next world's arrival sets the
// start speed as ever (SpeedRamp.SetNatural clears a pending ease).
public static class HitSlowdown
{
    public const int HitLossHud = 5;
    public const int FloorHud = 5;
    public const float EaseSeconds = .4f;

    static float target = -1f;   // natural speed an ease in progress is heading to (-1: none)
    static float flashAt = -100f;

    public static bool Easing { get { return target >= 0f; } }
    public static float Target { get { return target; } }
    // Time.unscaledTime of the last hit that cut the speed (the HUD flash).
    public static float FlashAt { get { return flashAt; } }

    public static void BeginRun() { Clear(); flashAt = -100f; }
    public static void Clear() { target = -1f; }

    // The natural speed after one hit from `natural` (pure).
    public static float After(float natural)
    {
        float floor = FloorHud / 100f;
        if (natural <= floor) return natural;
        return Mathf.Max(floor, natural - HitLossHud / 100f);
    }

    // A heart was lost (collisionDetection).
    public static void OnHit()
    {
        if (startMenu.youAreInTutorial || BossEncounter.SpeedLocked || WorldEntry.Active) return;
        float from = Easing ? target : SpeedRamp.Natural;
        float to = After(from);
        if (to >= from) return;
        target = to;
        flashAt = Time.unscaledTime;
    }

    // One frame of the ease: natural speed falls toward the target at
    // HitLossHud per EaseSeconds. Returns the new natural speed.
    public static float Step(float natural, float dt)
    {
        if (!Easing) return natural;
        float n = Mathf.Max(target, natural - HitLossHud / 100f / EaseSeconds * dt);
        if (n <= target) Clear();
        return Mathf.Min(natural, n);
    }
}
