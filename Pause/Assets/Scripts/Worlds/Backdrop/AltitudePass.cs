using UnityEngine;

// One planet visit's ALTITUDE CHANGE as a plain state machine (AltitudeTuning; docs/altitude-change.md). No Unity objects:
// AltitudeChange feeds it the game's situation and applies what it says; the tests drive it directly.
//
//   Cruise --(level clock reaches the plan's dive minus the warning, a stretch still fits before the boss)--> Warn
//   Warn   --(WarnSeconds of flight)--> Dive --(DiveSeconds)--> Low
//   Low    --(WindDownSeconds before the climb: WIND-DOWN, "ASCENDING" -- the cannons stop, the elites break off)
//          --(the plan's climb second, or ClimbLeadSeconds before the boss, or a forced climb)--> Climb --(ClimbSeconds)--> Done
//          The climb ends as the boss warning comes up ("we raise up and see the boss incoming").
//   LOW BOSS worlds (AltitudeTuning.LowBoss: Desert, Tide): the pass comes later (the plan's dive) and never climbs out.
//          LowBossAttemptLead before the boss the climb is TRIED AND DENIED: "ASCENDING" (the threats keep coming), then
//          Stall -- the pull-up starts (StallRiseSeconds, up to StallDepth of the way; the screen is hacked), locks
//          (Locks: the jolt, "ASCENT DENIED", the alarm) and the ship drops back (StallDropSeconds) to Low. The boss warning
//          (15 s on these worlds) then plays DOWN LOW with the pass still running -- cannons, elites, the shower, x1.5 --
//          until the boss comes out of the ground (bossRunning): PassOver, the threats stand down, the fight is flown low.
//          After the boss the lock breaks: a forced climb (Restores: "ALTITUDE RESTORED", a barrel roll) and the way out.
//
// Every move is timed by the dt it is stepped with, which is the backdrop's SCALED time: a PAUSE (timeScale 0) mid-dive
// holds the zoom exactly where it is, and the dive carries on from there when the world runs again.
public enum AltitudePhase { Cruise, Warn, Dive, Low, Climb, Done, Stall }

public struct AltitudeInput
{
    public bool live;          // a run's planet level with this feature on (false: menus, tutorial, Space, the switch off)
    public float levelClock;   // WorldManager.LevelClockSeconds
    public float secondsLeft;  // WorldManager.SecondsLeftInWorld (+inf when unknown)
    public bool blocked;       // nothing may START now (an entry, a transition, the boss, a portal, a death, a cinematic)
    public bool forceClimb;    // low altitude must end now (the boss or its warning, a portal, a world change)
    public bool bossNear;      // the boss warning is up or the fight is on (a LOW BOSS world stays down through both)
    public bool bossRunning;   // the boss encounter itself has begun (its entrance, the fight, its outro)
}

public class AltitudePass
{
    public AltitudePhase Phase { get; private set; }
    public float PhaseTime { get; private set; }
    public float Scale { get; private set; } = 1f;   // how much larger the ground plane is drawn than at cruise
    public float LowScale { get; private set; } = 1f;
    public AltitudeTuning.Plan Plan { get; private set; }
    public bool Forced { get; private set; }          // the running climb was forced (shorter)
    public int Warnings { get; private set; }         // times the warning came up this visit (0 or 1)
    public int Dives { get; private set; }            // dives started this visit (the barrel roll, the rumble and the music go by these)
    public int Climbs { get; private set; }           // climbs started this visit
    public int WindDowns { get; private set; }        // wind-downs started this visit (0 or 1): the "ASCENDING" cue
    public int Stalls { get; private set; }           // denied climbs started (low boss worlds: 0 or 1)
    public int Locks { get; private set; }            // ... and the moment each was locked out (the jolt)
    // LOW BOSS (AltitudeTuning.LowBoss: the Dune-Eater, the Iron Kraken): the scheduled climb is cancelled -- the ship stays down
    // through the boss warning, the intro and the fight, and only a forced climb (the portal, the way out) brings it back up.
    public bool StaysLow { get; private set; }
    // THE WIND-DOWN (the last WindDownSeconds of the hold): the threats stand down. True from then to the end of the visit.
    public bool WindDown { get; private set; }
    // The reward window has closed: the climb is done (or, staying low, the second it would have ended). The x1.5 and the
    // shower run from reaching Low until this.
    public bool PassOver { get; private set; }
    public bool ReachedLow { get; private set; }
    public bool Rewarding => ReachedLow && !PassOver && !Standby;
    // The threats (cannons, dogfighting elites) are live: down low, before the wind-down. On a LOW BOSS world they never stand
    // down before the boss: the bombardment and the elites carry on through "ASCENDING", the hack, the denied climb and the
    // warning (user, 2026-11-30: "continue to get bombarded and elites showing up"), until the boss comes out of the ground.
    public bool Hostile => !PassOver && !Standby && (StaysLow ? Phase == AltitudePhase.Low || Phase == AltitudePhase.Stall : Phase == AltitudePhase.Low && !WindDown);
    // LOW BOSS worlds: the denied climb's beat is on (from "ASCENDING" to the drop back; the threats carry on through it),
    // the climb has been denied (Locked), and the lock has broken after the boss (Restores).
    public bool Beat { get; private set; }
    public bool Locked { get; private set; }
    public int Restores { get; private set; }
    float climbFrom = 1f;

    // A CLIMB visit (Spire: ClimbPass): the pass starts low and rises through bands; ClimbPass drives these fields (DriveClimb) and
    // Step is not used. Everything that reads the pass (the cannons, the clouds, the ship's shadow and roll, the speed hold) is unchanged.
    public bool Climb { get; private set; }
    // The speed the band holds the ship to (ClimbPass.SpeedCap; AltitudeSpeed).
    public float ClimbSpeedCap { get; private set; } = float.PositiveInfinity;
    // The climb is at its crown (the last band, no punch under way): the speed hold is let go there.
    public bool ClimbAtCrown { get; private set; }
    // A climb visit with no live level (an entry, a menu, the tutorial): nothing threatens and nothing pays.
    public bool Standby { get; private set; }

    public void Begin(string world)
    {
        Climb = false;
        Standby = false;
        ClimbSpeedCap = float.PositiveInfinity;
        ClimbAtCrown = false;
        Plan = AltitudeTuning.For(world);
        LowScale = AltitudeTuning.LowScale(world);
        Phase = AltitudePhase.Cruise;
        PhaseTime = 0f;
        Scale = 1f;
        Forced = false;
        Warnings = 0;
        Dives = Climbs = WindDowns = Stalls = Locks = 0;
        StaysLow = AltitudeTuning.LowBoss(world);
        WindDown = PassOver = ReachedLow = Beat = Locked = false;
        Restores = 0;
        climbFrom = 1f;
    }

    // A climb visit's start: the ship is already low (the roots), threats live; the first frame of the level is the first of the pass.
    public void BeginClimb(string world)
    {
        Begin(world);
        Climb = true;
        Phase = AltitudePhase.Low;
        ReachedLow = true;
        Scale = LowScale;
        ClimbSpeedCap = ClimbTuning.SpeedCapOf(ClimbTuning.Roots);
    }

    // Mirrors the climb state machine into the pass. Roots: Low (the cannons while not warned); a punch: Climb (the clouds, the roll, the
    // whoosh); the city and the crown: Done (cruise-style air: clouds at the ship's height drift by), with the ground at the band's scale.
    public void DriveClimb(ClimbPass c, bool live)
    {
        if (!Climb || c == null) return;
        Standby = !live;
        Scale = c.Scale;
        ClimbSpeedCap = c.SpeedCap;
        ClimbAtCrown = c.AtCrown;
        // the cues: every warn counts as a wind-down ("ASCENDING"), every punch as a climb (the roll, the dust vacuum)
        if (c.Warnings > WindDowns) WindDowns = c.Warnings;
        WindDown = c.Band > ClimbTuning.Roots || c.Warning || c.Punching;   // the threats stand down at the first warn, for good
        if (c.Punching)
        {
            if (Phase != AltitudePhase.Climb) { Climbs++; Go(AltitudePhase.Climb); }
            Forced = c.Forced;
            PhaseTime = c.PunchTime;
            return;
        }
        PassOver = c.Band > ClimbTuning.Roots;   // the low pass is over once the ship is out of the roots (the tally, the end of x1.5)
        var settled = c.Band == ClimbTuning.Roots ? AltitudePhase.Low : AltitudePhase.Done;
        if (Phase != settled) Go(settled);
    }

    // 0 at cruise .. 1 at low altitude (in log zoom, so it reads as height).
    public float Depth
    {
        get
        {
            if (LowScale <= 1.0001f) return 0f;
            return Mathf.Clamp01(Mathf.Log(Mathf.Max(1f, Scale)) / Mathf.Log(LowScale));
        }
    }

    public bool Moving => Phase == AltitudePhase.Dive || Phase == AltitudePhase.Climb || Phase == AltitudePhase.Stall;
    // How far through the running dive / climb (0..1); 0 otherwise.
    public float MoveProgress
    {
        get
        {
            if (Phase == AltitudePhase.Dive) return Mathf.Clamp01(PhaseTime / AltitudeTuning.DiveSeconds);
            if (Phase == AltitudePhase.Climb) return Mathf.Clamp01(PhaseTime / ClimbDuration);
            if (Phase == AltitudePhase.Stall) return Mathf.Clamp01(PhaseTime / (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds));
            return 0f;
        }
    }
    float ClimbDuration => Forced ? AltitudeTuning.ForcedClimbSeconds : AltitudeTuning.ClimbSeconds;

    // The ease every move uses: smootherstep (zero speed and zero acceleration at both ends: no jolt in or out).
    public static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    // Log-space blend of two zoom scales (equal steps read as equal changes of height).
    public static float Blend(float from, float to, float t)
    {
        return Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(1e-4f, from)), Mathf.Log(Mathf.Max(1e-4f, to)), t));
    }

    // Returns true on the frame the warning comes up (AltitudeChange shows the banner).
    public bool Step(float dt, in AltitudeInput i)
    {
        dt = Mathf.Max(0f, dt);
        bool warned = false;
        if (!Plan.Valid || LowScale <= 1.0001f) { Scale = 1f; return false; }   // (Space: no ground, no pass)
        switch (Phase)
        {
            case AltitudePhase.Cruise:
                if (!i.live || i.blocked || i.forceClimb) break;
                // (arrived past the window: no pass this visit -- but a low boss world still goes down for its boss, however late)
                if (!StaysLow && i.levelClock >= Plan.climbAt) { Go(AltitudePhase.Done); break; }
                if (i.levelClock >= Plan.diveAt - AltitudeTuning.WarnSeconds &&
                    i.secondsLeft > (StaysLow ? AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f : AltitudeTuning.MinSecondsLeftToDive))
                {
                    Go(AltitudePhase.Warn);
                    Warnings++;
                    warned = true;
                }
                break;
            case AltitudePhase.Warn:
                if (!i.live || i.forceClimb) { Go(AltitudePhase.Done); break; }
                PhaseTime += dt;
                if (PhaseTime >= AltitudeTuning.WarnSeconds) { Go(AltitudePhase.Dive); Dives++; }
                break;
            case AltitudePhase.Dive:
                if (!i.live || i.forceClimb) { StartClimb(true); break; }
                PhaseTime += dt;
                Scale = Blend(1f, LowScale, Ease(PhaseTime / AltitudeTuning.DiveSeconds));
                if (PhaseTime >= AltitudeTuning.DiveSeconds) { Go(AltitudePhase.Low); Scale = LowScale; ReachedLow = true; }
                break;
            case AltitudePhase.Low:
                Scale = LowScale;
                PhaseTime += dt;
                if (!i.live || i.forceClimb) { StartClimb(true); break; }
                if (!StaysLow)
                {
                    bool climbDue = i.levelClock >= Plan.climbAt || i.secondsLeft <= AltitudeTuning.ClimbLeadSeconds;
                    bool windDue = climbDue || i.levelClock >= Plan.climbAt - AltitudeTuning.WindDownSeconds ||
                                   i.secondsLeft <= AltitudeTuning.ClimbLeadSeconds + AltitudeTuning.WindDownSeconds;
                    if (windDue && !WindDown) { WindDown = true; WindDowns++; }
                    if (climbDue) StartClimb(false);
                    break;
                }
                // a LOW BOSS world
                if (i.bossRunning) { if (!PassOver) { PassOver = true; WindDown = true; Beat = false; } break; }   // it is coming out of the ground
                if (Locked || i.bossNear) break;                       // (denied already, or the warning is up: no attempt now)
                if (i.secondsLeft <= AltitudeTuning.LowBossAttemptLead + AltitudeTuning.WindDownSeconds && !Beat) { Beat = true; WindDowns++; }
                if (i.secondsLeft <= AltitudeTuning.LowBossAttemptLead) { Beat = true; Stalls++; Go(AltitudePhase.Stall); }   // the climb is tried ...
                break;
            case AltitudePhase.Stall:
            {
                // ... and denied: up StallDepth of the way, locked, dropped back
                if (!i.live || i.forceClimb) { StartClimb(true); break; }
                float rise = AltitudeTuning.StallRiseSeconds, drop = AltitudeTuning.StallDropSeconds;
                float before = PhaseTime;
                PhaseTime += dt;
                float top = Blend(LowScale, 1f, AltitudeTuning.StallDepth);
                if (PhaseTime < rise) Scale = Blend(LowScale, top, Ease(PhaseTime / rise));
                else
                {
                    if (before < rise) Locks++;
                    float u = Mathf.Clamp01((PhaseTime - rise) / drop);
                    Scale = Blend(top, LowScale, 1f - (1f - u) * (1f - u));   // (drops hard, settles)
                }
                if (PhaseTime >= rise + drop) { Go(AltitudePhase.Low); Scale = LowScale; Beat = false; Locked = true; }
                break;
            }
            case AltitudePhase.Climb:
                PhaseTime += dt;
                if (!Forced && (!i.live || i.forceClimb))
                {
                    // speed the rest up: re-base the climb on where it is now
                    climbFrom = Scale; PhaseTime = 0f; Forced = true;
                }
                Scale = Blend(climbFrom, 1f, Ease(PhaseTime / ClimbDuration));
                if (PhaseTime >= ClimbDuration) { Go(AltitudePhase.Done); Scale = 1f; PassOver = true; }
                break;
            case AltitudePhase.Done:
                Scale = 1f;
                break;
        }
        return warned;
    }

    void StartClimb(bool forced)
    {
        climbFrom = Mathf.Max(1f, Scale);
        Forced = forced;
        WindDown = true;
        Beat = false;
        if (StaysLow && ReachedLow && PassOver) Restores++;   // the lock breaks after the boss
        Climbs++;
        Go(AltitudePhase.Climb);
    }

    void Go(AltitudePhase p) { Phase = p; PhaseTime = 0f; }
}
