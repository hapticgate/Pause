using UnityEngine;

// THE LOW PASS FLIES SLOW (docs/altitude-change.md "Speed"; user, 2026-11-30: "player loses its max speed and brought down to
// 20 ... and when they fly back up they go back to their original speed before decend"). The speed is the one the pilot
// reads on the HUD: moveBackGround.speed x 100, capped at 35 (SpeedRamp.Cap); 20 is AltitudeTuning.LowSpeed, the same 20 a
// boss fight holds (BossConfig.FightSpeed).
//
//   the dive    the ship's speed as it was on the dive's first frame is STORED (a blue atom's boost is let go first; a ship
//               already under 20 keeps its own speed), and the speed eases down to 20 over the dive
//   down low    held at 20: the ramp does not run (moveBackGround), a blue atom adds no boost (SpeedRamp.AddBoost), a hit's
//               slowdown does not apply, and the max-speed x2 streak is paused as it is -- it neither builds nor breaks
//               (RunScore.Tick). A boss fight down low (Desert, Tide) holds its own 20: this stands aside for it
//   the climb   eases back to EXACTLY the stored speed, and the ramp carries on from there. On a low boss world that is the
//               climb after the win ("ALTITUDE RESTORED")
//
// THE LEVEL IS NO LONGER FOR IT: the level's distance and clock (WorldManager.Tick, SecondsLeftInWorld) go on being flown
// at the stored speed while this holds (LevelSpeed, LevelNatural), so the boss comes when it always did; only what the pilot
// sees and feels -- the scroll, the HUD figure, the score's speed multiplier -- is slow.
//
// Written only on frames the world runs (a PAUSE holds it). Nothing is written while a boss owns the speed.
public static class AltitudeSpeed
{
    // Off: the pass leaves the speed alone (the geometry tests fly the ground at their own fixed speeds).
    public static bool Enabled = true;
    public static bool Held { get; private set; }
    public static float Stored { get; private set; }     // moveBackGround.speed on the dive's first frame
    public static float Low => Mathf.Min(Stored, AltitudeTuning.LowSpeed);
    public static int Holds { get; private set; }
    public static int Restores { get; private set; }

    // The speed the LEVEL is flown at: the stored one while the pass holds the ship slow, else `speed`.
    public static float LevelSpeed(float speed) { return Held ? Stored : speed; }
    // ... and the ramp's own (no boost), for the level clock's reckoning.
    public static float LevelNatural => Held ? Stored : SpeedRamp.Natural;

    // One frame (AltitudeChange.Step), dt scaled.
    public static void Step(AltitudePass pass, float dt)
    {
        if (!Held)
        {
            if (!Enabled || pass.Phase != AltitudePhase.Dive || dt <= 0f || BossEncounter.SpeedLocked) return;
            SpeedRamp.CancelBoost();
            HitSlowdown.Clear();
            Stored = moveBackGround.speed;
            Held = true;
            Holds++;
        }
        if (dt <= 0f || BossEncounter.Running || BossEncounter.SpeedLocked) return;
        switch (pass.Phase)
        {
            case AltitudePhase.Dive:
                moveBackGround.speed = Mathf.Lerp(Stored, Low, AltitudePass.Ease(pass.MoveProgress));
                break;
            case AltitudePhase.Climb:
                moveBackGround.speed = Mathf.Lerp(Low, Stored, AltitudePass.Ease(pass.MoveProgress));
                break;
            case AltitudePhase.Done:
            case AltitudePhase.Cruise:
            case AltitudePhase.Warn:
                RestoreNow();
                break;
            default:
                moveBackGround.speed = Low;      // low, and a denied climb
                break;
        }
    }

    // Back to exactly the stored speed, now (the climb is over; DESCENT RUSH LOOP plays the pass again).
    public static void RestoreNow()
    {
        if (!Held) return;
        Held = false;
        HitSlowdown.Clear();
        moveBackGround.speed = Stored;
        Restores++;
    }

    // The visit is over (another world, another scene, another run): the hold is let go. In play the speed is left to
    // whoever starts what comes next (a run's start, a world's arrival: they set their own); a test gets it back.
    public static void Drop()
    {
        if (Held && !Application.isPlaying) moveBackGround.speed = Stored;
        Held = false;
    }

    public static void ResetCounters() { Holds = 0; Restores = 0; }
}
