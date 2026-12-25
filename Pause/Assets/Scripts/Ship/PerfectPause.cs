using UnityEngine;

// PERFECT PAUSE. Lift the finger in the last instant before a hit that would really have landed, and the pause is not
// spent: the slam reads PERFECT!! with no "-1", and the blink that follows is a paid one (PauseBlink: the full pause
// attack, the x2 window).
//
// HOW IT KNOWS. While the pilot steers (movePlayer calls Track every steering frame) the few threats near the hull are
// remembered with where they were, so at the lift each one's REAL velocity is known (a falling rock, an aimed shot, a
// chaser: measured, not assumed). The lift is PERFECT when one of them, flying on as it was, would touch the hull within
// Window seconds -- and not when the ship could not have been hurt anyway (a shield, a cloak, post-hit or scripted
// invulnerability). Pickups and scenery are never threats (ShipTargets.IsThreat).
//
// IT CANNOT BE FARMED
//   * the threat must be on course: its closest approach inside the window is under OnCourse of the two radii
//   * each enemy / shot gives ONE perfect (remembered for MemorySeconds: a pooled body may come back as another enemy)
//   * Cooldown seconds between perfects
//   * a perfect pause feeds no power-up refund (it was not spent)
//
//   * WITH NO PAUSES a lift costs nothing and does not stop the world, so tapping would be a free test for a threat. There
//     the finger must have been down ZeroPauseHold seconds before the lift, and every refused lift starts the Cooldown.
//     (With pauses left a tap that misses spends one.)
//
// WITH NO PAUSES LEFT a lift does not stop the world. A PERFECT lift does: one pause is lent for this lift and taken
// back by the resume, so the count stays at 0. It is the same skill, the pilot who is out of pauses needs the save most,
// and the guards above are the same -- so it is the one way to stop time again, never a way to bank pauses.
//
// No allocation: fixed arrays, one pass over ClearTarget.Hazards per steering frame (a distance test; the tag is only
// asked of the few within NearRadius).
public static class PerfectPause
{
    public const string Caption = "PERFECT!!";
    public const float Window = .14f;          // s before the hit
    public const float OnCourse = .9f;         // of (threat radius + hull radius): a graze past the wingtip is not a hit
    public const float HullRadius = .28f;      // the secret powers' own hull radius (SecretPowerController)
    public const float NearRadius = 2.2f;      // threats this close are tracked
    public const float Cooldown = 1.5f;        // s between two perfects
    public const float ZeroPauseHold = .5f;    // with no pauses: s the finger must have been down before the lift
    public const float MemorySeconds = 12f;    // a threat that gave a perfect gives no other for this long
    public const int MaxTracked = 16, MaxRemembered = 8;

    // ---- the tracker ----
    static readonly int[] ids = new int[MaxTracked], lastIds = new int[MaxTracked];
    static readonly Vector2[] at = new Vector2[MaxTracked], lastAt = new Vector2[MaxTracked];
    static readonly float[] radii = new float[MaxTracked];
    static readonly Vector2[] velocity = new Vector2[MaxTracked];
    static readonly bool[] measured = new bool[MaxTracked];
    static int count, lastCount;
    static int trackedFrame = -100;
    static Vector2 shipAt;

    // ---- the guards ----
    static readonly int[] usedIds = new int[MaxRemembered];
    static readonly float[] usedAt = new float[MaxRemembered];
    static int usedNext;
    static float lastPerfectAt = -100f;
    static float refusedAt = -100f;      // the last refused lift with no pauses
    static bool down;                    // the finger has been seen down (NotePress) since the last lift
    static float downAt;                 // ... first at this time

    // ---- this lift ----
    static bool evaluated, armed, lent, taken;
    static int pressFrame = -1;

    // Tests: the frame counter and the clock (null: Time.frameCount / Time.unscaledTime), and "can the ship be hurt".
    public static System.Func<int> FrameOverride;
    public static System.Func<float> ClockOverride;
    public static System.Func<bool> VulnerableOverride;
    static int Frame { get { return FrameOverride != null ? FrameOverride() : Time.frameCount; } }
    static float Now { get { return ClockOverride != null ? ClockOverride() : Time.unscaledTime; } }

    // The lift now held was a perfect one (until the press that follows it has been through one whole frame).
    public static bool Armed { get { return armed; } }
    // A pause is lent for this lift (no pauses were left): the HUD does not count it (PauseSlam.ShownPauses).
    public static int Lent { get { return armed && lent && !taken ? 1 : 0; } }
    public static int Count { get; private set; }          // perfects this run (tests, the death panel's facts)
    public static int Tracked { get { return count; } }
    public static Vector2 LastThreatAt { get; private set; }     // the dodged body, where it was at the lift
    public static float LastThreatRadius { get; private set; }
    public static int Rolls { get; private set; }          // rolls the perfects started (one each, none over a roll already running)
    public static int LastRollDirection { get; private set; } = 1;   // +1 rolls left (the threat was on the right)

    public static void BeginRun()
    {
        count = lastCount = 0;
        trackedFrame = -100;
        for (int i = 0; i < MaxRemembered; i++) { usedIds[i] = 0; usedAt[i] = -100f; }
        usedNext = 0;
        lastPerfectAt = refusedAt = -100f;
        down = false;
        evaluated = armed = lent = taken = false;
        pressFrame = -1;
        Count = 0;
        Rolls = 0;
    }

    // Can a hit land on the ship right now? (collisionDetection's own refusals.)
    public static bool Vulnerable
    {
        get
        {
            if (VulnerableOverride != null) return VulnerableOverride();
            return !collisionDetection.Invulnerable && !PlayerInvuln.Active && !SecretPowerController.Ghosted && !BossEncounter.ShieldsShip &&
                   !Planetfall.ShieldsShip && !Liftoff.ShieldsShip && !PortalArrival.ShieldsShip && !OrbitSling.ShieldsShip && !BossSlowMo.ShieldsShip;
        }
    }

    // movePlayer, every frame the finger steers the ship. `dt` real seconds since the last frame.
    public static void Track(Vector2 ship, float dt)
    {
        int frame = Frame;
        if (frame == trackedFrame) return;
        bool fresh = frame - trackedFrame <= 2 && dt > 1e-5f;
        // last frame's samples become the reference
        lastCount = fresh ? count : 0;
        for (int i = 0; i < lastCount; i++) { lastIds[i] = ids[i]; lastAt[i] = at[i]; }
        trackedFrame = frame;
        shipAt = ship;
        count = 0;
        var live = ClearTarget.Hazards;
        float near2 = NearRadius * NearRadius;
        for (int i = 0; i < live.Count && count < MaxTracked; i++)
        {
            var t = live[i];
            if (t == null) continue;
            Vector2 p = t.transform.position;
            float dx = p.x - ship.x, dy = p.y - ship.y;
            if (dx * dx + dy * dy > near2) continue;
            if (!ShipTargets.IsThreat(t)) continue;
            // (an elite still on its way in or out can be shot but not flown into: no hit would land)
            if (t.Elite != null && !t.Elite.ContactLive) continue;
            int id = t.gameObject.GetInstanceID();
            ids[count] = id; at[count] = p; radii[count] = t.Radius;
            measured[count] = false;
            for (int j = 0; j < lastCount; j++)
                if (lastIds[j] == id) { velocity[count] = (p - lastAt[j]) / dt; measured[count] = true; break; }
            count++;
        }
    }

    // Seconds until a body at `p` moving at `v` first comes within `reach` of the origin; negative if it never does within `window` (pure).
    public static float TimeToTouch(Vector2 p, Vector2 v, float reach, float window)
    {
        float c = Vector2.Dot(p, p) - reach * reach;
        if (c <= 0f) return 0f;   // touching already
        float a = Vector2.Dot(v, v), b = Vector2.Dot(p, v);
        if (a < 1e-8f || b >= 0f) return -1f;   // still, or moving away
        float disc = b * b - a * c;
        if (disc < 0f) return -1f;              // passes by
        float t = (-b - Mathf.Sqrt(disc)) / a;
        return t <= window ? t : -1f;
    }

    static bool Used(int id, float now)
    {
        for (int i = 0; i < MaxRemembered; i++) if (usedIds[i] == id && now - usedAt[i] < MemorySeconds) return true;
        return false;
    }

    // The threat (its index in the tracker) that makes a lift RIGHT NOW perfect, or -1. Reads the last tracked frame.
    public static int ThreatOnCourse()
    {
        if (Frame - trackedFrame > 2) return -1;   // the ship was not being steered just now
        float now = Now;
        for (int i = 0; i < count; i++)
        {
            if (!measured[i] || Used(ids[i], now)) continue;
            float reach = (radii[i] + HullRadius) * OnCourse;
            if (TimeToTouch(at[i] - shipAt, velocity[i], reach, Window) >= 0f) return i;
        }
        return -1;
    }

    // The finger just lifted (movePlayer; PauseSlam asks too, whichever runs first). Once per lift. True: PERFECT.
    public static bool OnLift()
    {
        if (evaluated) return armed;
        evaluated = true;
        armed = lent = taken = false;
        pressFrame = -1;
        bool wasDown = down;
        down = false;
        if (!score.RunHasStarted || buttonClicks.playerDied || KillCam.Playing) return false;
        // (the queue's forced hold at zero pauses is not one of the game's freezes: a perfect lift lends its pause as ever)
        if ((PauseBlink.GameFreePress && !UpgradeQueue.ForcedHold) || FirstTimeHints.FreePress) return false;   // the game's own freezes are not the pilot's timing
        float now = Now;
        bool broke = score.pauseCounter <= 0 && AtomFusions.StasisFreeLeft <= 0;
        bool held = wasDown && now - downAt >= ZeroPauseHold;
        int i = now - Mathf.Max(lastPerfectAt, refusedAt) < Cooldown || (broke && !held) || !Vulnerable ? -1 : ThreatOnCourse();
        if (i < 0)
        {
            if (broke) refusedAt = now;   // (a tapping finger keeps itself out)
            return false;
        }
        usedIds[usedNext] = ids[i]; usedAt[usedNext] = now;
        usedNext = (usedNext + 1) % MaxRemembered;
        lastPerfectAt = now;
        armed = true;
        Count++;
        // THE SHIP ROLLS (the altitude change's barrel roll, quicker, on real time: AltitudeShipFx.BeginPerfectRoll), away from
        // what it dodged: a threat on the right rolls it left. Only a look -- no shield, no hit-area change -- and never a
        // second roll over one already running (the dive's, the climb's).
        LastRollDirection = at[i].x - shipAt.x >= 0f ? 1 : -1;
        LastThreatAt = at[i]; LastThreatRadius = radii[i];   // (the PERFECT!! word keeps off it: PauseSlam)
        if (AltitudeShipFx.BeginPerfectRoll(LastRollDirection)) Rolls++;
        if (broke)
        {
            // none left: the world would not stop. One pause is lent for this lift; the resume takes it back.
            score.pauseCounter = 1;
            lent = true;
        }
        return true;
    }

    // The upgrade queue took something in this pause: the pause is free, so a lent pause goes straight back and nothing is
    // left armed for the resume.
    public static void Refund()
    {
        if (!armed) return;
        if (lent && !taken && score.pauseCounter > 0) score.pauseCounter--;
        armed = lent = taken = false;
        pressFrame = -1;
    }

    // score.pauseCounterFunction: the resume of a perfect lift spends nothing. True when it was one (`wasLent`: take the lent pause back).
    public static bool TakeForResume(out bool wasLent)
    {
        wasLent = false;
        if (!armed || taken) return false;
        taken = true;
        wasLent = lent;
        return true;
    }

    // score.Update, every frame the finger is down: the perfect stays armed for the whole first frame of the press (score and
    // movePlayer both read it, in either order), then it is over. A lent pause that no resume took back (the press was one of
    // the game's free ones) is taken back here, so it can never be kept.
    public static void NotePress()
    {
        evaluated = false;
        if (!down) { down = true; downAt = Now; }
        if (!armed) return;
        int frame = Frame;
        if (pressFrame < 0) { pressFrame = frame; return; }
        if (frame == pressFrame) return;
        if (lent && !taken && score.pauseCounter > 0) score.pauseCounter--;
        armed = lent = taken = false;
        pressFrame = -1;
    }
}
