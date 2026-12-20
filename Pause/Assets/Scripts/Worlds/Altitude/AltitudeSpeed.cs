using UnityEngine;

// THE LOW PASS FLIES SLOW (docs/altitude-change.md "Speed"; user, 2026-11-30: "player loses its max speed and brought down to
// 20 ... and when they fly back up they go back to their original speed before decend"). The speed is the one the pilot
// reads on the HUD: moveBackGround.speed x 100, capped at 35 (SpeedRamp.Cap); 20 is AltitudeTuning.LowSpeed, the same 20 a
// boss fight holds (BossConfig.FightSpeed).
//
//   the dive    the ship's speed as it was on the dive's first frame is STORED (a blue atom's boost is let go first), and the
//               speed eases to 20 over the dive -- down from a fast ship's, UP from a slow one's. (It used to leave a ship under
//               20 at its own speed: a DESCENT RUSH pass, a few seconds into the level, then flew a stock ship -- start HUD 0,
//               the ramp a third of a point a second -- at HUD 2 for the whole pass, with the ramp held off. User, 2026-11-30:
//               "speed is at 2 vs 20?")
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
    // the speed down low: 20, whatever the ship came down with (the climb gives back the stored one, exactly)
    public static float Low => AltitudeTuning.LowSpeed;
    public static int Holds { get; private set; }
    public static int Restores { get; private set; }

    // The speed the LEVEL is flown at: the stored one while the pass holds the ship slow, else `speed`.
    public static float LevelSpeed(float speed) { return Held ? Stored : speed; }
    // ... and the ramp's own (no boost), for the level clock's reckoning.
    public static float LevelNatural => Held ? Stored : SpeedRamp.Natural;

    // One frame (AltitudeChange.Step), dt scaled.
    public static void Step(AltitudePass pass, float dt)
    {
        if (pass.Climb) { StepClimb(pass, dt); return; }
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

    // A CLIMB visit (Spire; ClimbPass): the whole level is "held", but Stored is not frozen -- it is the NATURAL speed, advanced along the
    // world's own ramp every frame, and the ship is flown at min(natural, the band's cap) (roots 20, the city 28, then free). The level
    // goes on at the natural speed (LevelSpeed / LevelNatural read Stored), so the boss comes when it always does whatever the caps are.
    // At the crown the hold is let go and the ordinary ramp takes over from exactly the natural speed.
    static void StepClimb(AltitudePass pass, float dt)
    {
        if (pass.Standby || !AltitudeTuning.Enabled) { if (Held) RestoreNow(); return; }   // (no live level / the switch off: the ship flies free)
        if (!Held)
        {
            if (!Enabled || dt <= 0f || BossEncounter.SpeedLocked || pass.ClimbAtCrown) return;
            SpeedRamp.CancelBoost();
            HitSlowdown.Clear();
            Stored = moveBackGround.speed;
            Held = true;
            Holds++;
        }
        if (dt <= 0f || BossEncounter.Running || BossEncounter.SpeedLocked) return;
        Stored = SpeedRamp.Advance(Stored, WorldManager.AppliedRate, dt);
        if (pass.ClimbAtCrown) { RestoreNow(); return; }
        moveBackGround.speed = Mathf.Min(Stored, pass.ClimbSpeedCap);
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
