using UnityEngine;

// DESCENT RUSH (Options > developer section; docs/altitude-change.md), the altitude change's counterpart of BOSS RUSH
// (BossDev): a developer-mode way to play each world's low pass without flying the level up to it.
//
//   ON    a few seconds into each world's level (BossConfig.DevRushAfterSeconds) the level jumps to just before the pass's
//         warning: "DESCENDING", the dive, the low pass (cannons, elites, the shower, x1.5), the wind-down and the climb, then
//         the boss warning and the boss -- and on Desert and Tide the denied climb, the 15 s warning down low, the low boss
//         fight and "ALTITUDE RESTORED" after the win. Then the portal and the next world, where it does the same. A world
//         without a pass (Space) goes straight to its boss, as BOSS RUSH does.
//   LOOP  the same, but when the pass is over (back at cruise; on a low boss world, after the denied climb) the level is
//         wound back and the pass plays again, and again: just the descent segment, until the switch is turned off.
//
// The world to start in is the developer section's own START picker. Like BOSS RUSH it exists only in developer mode
// (DeveloperUnlocks.Enabled: editor, development and PAUSE_DEV builds, never a release build), and a developer-mode run
// never saves a best score, posts to a leaderboard or unlocks an achievement (score.cs, Achievements.Real).
public static class DescentDev
{
    public const string RushKey = "developerDescentRush";
    public const int RushOff = 0, RushOn = 1, RushLoop = 2;
    public const float LeadSeconds = 1f;      // the level lands this long before the pass's warning

    public static int RushMode => Mathf.Clamp(PlayerPrefs.GetInt(RushKey, 0), RushOff, RushLoop);
    public static bool RushEnabled => DeveloperUnlocks.Enabled && RushMode != RushOff;
    public static bool LoopEnabled => DeveloperUnlocks.Enabled && RushMode == RushLoop;

    // One rush at a time: switching DESCENT RUSH on switches BOSS RUSH off (BossDev.RushEnabled also yields to it).
    public static void SetRushMode(int mode)
    {
        mode = Mathf.Clamp(mode, RushOff, RushLoop);
        PlayerPrefs.SetInt(RushKey, mode);
        if (mode != RushOff) PlayerPrefs.SetInt(BossDev.RushKey, BossDev.RushOff);
        PlayerPrefs.Save();
    }

    public static int NextRushMode(int mode) { return (mode + 1) % (RushLoop + 1); }

    public static string RushLabel(int mode)
    {
        return "DESCENT RUSH  " + (mode == RushLoop ? "LOOP" : mode == RushOn ? "ON" : "OFF");
    }

    // Tests: the level jump and the boss trigger caught instead of made.
    public static System.Action<float> SkipOverride;
    public static System.Func<bool> BossOverride;
    public static int Skips { get; private set; }
    public static int Replays { get; private set; }

    static float clock;
    static string skippedWorld;

    // The level clock the rush jumps to in `world` (just before its pass's warning), or -1 for a world without a pass.
    public static float TargetClock(string world)
    {
        var plan = AltitudeTuning.For(world);
        return plan.Valid ? plan.diveAt - AltitudeTuning.WarnSeconds - LeadSeconds : -1f;
    }

    // One frame (AltitudeChange.Step), dt scaled. True when the level clock was moved this frame: the input the caller read
    // before it is stale (a pass restarted at Cruise and stepped with the OLD clock, past its climb, went straight back to
    // Done -- the replay never played), so AltitudeChange.Step reads it again.
    public static bool Tick(AltitudePass pass, string world, in AltitudeInput input, float dt)
    {
        if (DevActions.TickPull(pass, world, input)) return true;   // (FEATURE FLAGS > START GRAVITY PULL NOW, armed)
        if (!RushEnabled || string.IsNullOrEmpty(world)) { clock = 0f; skippedWorld = null; return false; }
        if (!input.live || input.blocked || input.bossNear || input.forceClimb) return false;
        float target = TargetClock(world);
        if (target < 0f)
        {
            // no pass here (Space): on to its boss, like BOSS RUSH
            clock += dt;
            if (clock >= BossConfig.DevRushAfterSeconds) { clock = 0f; if (BossOverride != null) BossOverride(); else BossDev.TriggerNow(); }
            return false;
        }
        // LOOP: the pass is over -- wind the level back and play it again
        if (LoopEnabled && skippedWorld == world && (pass.Phase == AltitudePhase.Done || (pass.StaysLow && pass.Locked && pass.Phase == AltitudePhase.Low)))
        {
            Replays++;
            AltitudeChange.DevRestartPass();
            Skip(target);
            return true;
        }
        if (skippedWorld == world || pass.Phase != AltitudePhase.Cruise || input.levelClock >= target) { clock = 0f; return false; }
        clock += dt;
        if (clock < BossConfig.DevRushAfterSeconds) return false;
        clock = 0f;
        skippedWorld = world;
        Skip(target);
        return true;
    }

    static void Skip(float levelClock)
    {
        Skips++;
        if (SkipOverride != null) { SkipOverride(levelClock); return; }
        var wm = WorldManager.Instance;
        if (wm != null) wm.DevSetLevelClock(levelClock);
    }

    public static void Reset() { clock = 0f; skippedWorld = null; }
    public static void ResetCounters() { Skips = 0; Replays = 0; }
}
