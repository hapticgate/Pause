using UnityEngine;

// One planet visit's ALTITUDE CHANGE as a plain state machine (AltitudeTuning; docs/altitude-change.md). No Unity objects:
// AltitudeChange feeds it the game's situation and applies what it says; the tests drive it directly.
//
//   Cruise --(level clock reaches the plan's dive minus the warning, a stretch still fits before the boss)--> Warn
//   Warn   --(WarnSeconds of flight)--> Dive --(DiveSeconds)--> Low
//   Low    --(the plan's climb second, or ClimbLeadSeconds before the boss, or a forced climb)--> Climb --(ClimbSeconds)--> Done
//   Warn / Dive with a forced climb: Done at once / Climb from wherever the dive got to.
//
// Every move is timed by the dt it is stepped with, which is the backdrop's SCALED time: a PAUSE (timeScale 0) mid-dive
// holds the zoom exactly where it is, and the dive carries on from there when the world runs again.
public enum AltitudePhase { Cruise, Warn, Dive, Low, Climb, Done }

public struct AltitudeInput
{
    public bool live;          // a run's planet level with this feature on (false: menus, tutorial, Space, the switch off)
    public float levelClock;   // WorldManager.LevelClockSeconds
    public float secondsLeft;  // WorldManager.SecondsLeftInWorld (+inf when unknown)
    public bool blocked;       // nothing may START now (an entry, a transition, the boss, a portal, a death, a cinematic)
    public bool forceClimb;    // low altitude must end now (the boss or its warning, a portal, a world change)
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
    float climbFrom = 1f;

    public void Begin(string world)
    {
        Plan = AltitudeTuning.For(world);
        LowScale = AltitudeTuning.LowScale(world);
        Phase = AltitudePhase.Cruise;
        PhaseTime = 0f;
        Scale = 1f;
        Forced = false;
        Warnings = 0;
        climbFrom = 1f;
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

    public bool Moving => Phase == AltitudePhase.Dive || Phase == AltitudePhase.Climb;
    // How far through the running dive / climb (0..1); 0 otherwise.
    public float MoveProgress
    {
        get
        {
            if (Phase == AltitudePhase.Dive) return Mathf.Clamp01(PhaseTime / AltitudeTuning.DiveSeconds);
            if (Phase == AltitudePhase.Climb) return Mathf.Clamp01(PhaseTime / ClimbDuration);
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
                if (i.levelClock >= Plan.climbAt) { Go(AltitudePhase.Done); break; }   // (arrived past the window: no pass this visit)
                if (i.levelClock >= Plan.diveAt - AltitudeTuning.WarnSeconds && i.secondsLeft > AltitudeTuning.MinSecondsLeftToDive)
                {
                    Go(AltitudePhase.Warn);
                    Warnings++;
                    warned = true;
                }
                break;
            case AltitudePhase.Warn:
                if (!i.live || i.forceClimb) { Go(AltitudePhase.Done); break; }
                PhaseTime += dt;
                if (PhaseTime >= AltitudeTuning.WarnSeconds) Go(AltitudePhase.Dive);
                break;
            case AltitudePhase.Dive:
                if (!i.live || i.forceClimb) { StartClimb(true); break; }
                PhaseTime += dt;
                Scale = Blend(1f, LowScale, Ease(PhaseTime / AltitudeTuning.DiveSeconds));
                if (PhaseTime >= AltitudeTuning.DiveSeconds) { Go(AltitudePhase.Low); Scale = LowScale; }
                break;
            case AltitudePhase.Low:
                Scale = LowScale;
                PhaseTime += dt;
                if (!i.live || i.forceClimb) StartClimb(true);
                else if (i.levelClock >= Plan.climbAt || i.secondsLeft <= AltitudeTuning.ClimbLeadSeconds) StartClimb(false);
                break;
            case AltitudePhase.Climb:
                PhaseTime += dt;
                if (!Forced && (!i.live || i.forceClimb))
                {
                    // speed the rest up: re-base the climb on where it is now
                    climbFrom = Scale; PhaseTime = 0f; Forced = true;
                }
                Scale = Blend(climbFrom, 1f, Ease(PhaseTime / ClimbDuration));
                if (PhaseTime >= ClimbDuration) { Go(AltitudePhase.Done); Scale = 1f; }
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
        Go(AltitudePhase.Climb);
    }

    void Go(AltitudePhase p) { Phase = p; PhaseTime = 0f; }
}
