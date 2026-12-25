using UnityEngine;

// THE KILLING HIT IN SLOW MOTION (docs/upgrade-queue.md). The clock only: moveBackGround, the one owner of
// Time.timeScale in flight, steps it and writes what it returns. About a second of real time at Slow while the boss breaks
// apart; then back to full speed, or, with something queued, down into the freeze that the drain holds.
public static class BossSlowMo
{
    public const float EaseInSeconds = .15f, HoldUntil = 1f, EaseOutSeconds = .2f, Slow = .2f;
    public const float Seconds = HoldUntil + EaseOutSeconds;
    const float MaxStep = .05f;   // a hitch never skips the moment

    static float clock = -1f;
    static bool decided, toFreeze;

    public static bool Running { get { return clock >= 0f; } }
    // Nothing can hurt the ship from the killing hit on: the frame before the outro, the slow motion and the drain. Not the
    // one hit the revive card is holding, replayed on END RUN (ReviveOffer.DeclineArmed): it landed before the kill.
    public static bool ShieldsShip { get { return (Running || UpgradeQueue.Draining || BossEncounter.KillPending) && !ReviveOffer.DeclineArmed; } }
    public static int Begun { get; private set; }

    public static void Begin()
    {
        if (startMenu.youAreInTutorial || buttonClicks.playerDied) return;
        clock = 0f; decided = false; toFreeze = false; lastFrame = int.MinValue; Begun++;
    }

    public static void Reset() { clock = -1f; decided = toFreeze = false; lastFrame = int.MinValue; }

    // moveBackGround sits on both side walls and every one of them asks: the clock steps once a frame and each gets that
    // frame's scale (as SpeedRamp.Tick). Stepped by every wall it ran twice as fast as docs/upgrade-queue.md says.
    public static System.Func<int> FrameOverride;   // tests: the frame counter
    static int lastFrame = int.MinValue;
    static float lastScale = 1f;

    public static float Tick(float dt)
    {
        int frame = FrameOverride != null ? FrameOverride() : Time.frameCount;
        if (frame == lastFrame) return lastScale;
        lastFrame = frame;
        return lastScale = Step(dt);
    }

    // Time.timeScale at `t` real seconds in (pure).
    public static float ScaleAt(float t, bool freeze)
    {
        if (t < EaseInSeconds) return Mathf.Lerp(1f, Slow, Mathf.Clamp01(t / EaseInSeconds));
        if (t < HoldUntil) return Slow;
        return Mathf.Lerp(Slow, freeze ? 0f : 1f, Mathf.Clamp01((t - HoldUntil) / EaseOutSeconds));
    }

    // `dt` real seconds more; the time scale for this frame.
    public static float Step(float dt)
    {
        if (clock < 0f) return 1f;
        clock += Mathf.Clamp(dt, 0f, MaxStep);
        if (!decided && clock >= HoldUntil) { decided = true; toFreeze = UpgradeQueue.HasDrain; }
        if (clock < Seconds - 1e-4f) return ScaleAt(clock, toFreeze);
        clock = -1f;
        return toFreeze && UpgradeQueue.BeginDrain() ? 0f : 1f;
    }
}
