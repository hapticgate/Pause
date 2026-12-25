using UnityEngine;

// EXHALE. Lifting the finger loads the guns: while a PAID pause holds the world still, every drone winds up (its own
// charge swell: RosterSprites.SetCharge, drawn from the very timers moved here), and the touch that resumes fires the whole
// squad at once.
//
// WHAT IT REALLY IS. Nothing is conjured: the wind-up brings each drone's NEXT shot forward. Over WindUpSeconds of real
// time held, a gun's cooldown (FloatieBattery.WindUp) and a data-driven drone's cadence (RosterAttacks.WindUp) run down to
// ready, and no further -- so one pause is worth AT MOST ONE shot per drone, the one it was already going to fire, fired
// together and sooner. Then every drone's cooldown starts again as after any shot.
//
//   one per paid pause   the share handed out in one pause never passes 1 (a whole cooldown), however long it is held
//   holding beats tapping  the share grows with the time held: a 0.05 s tap readies a seventh of a shot, a held breath all
//                        of it; tapping can never out-shoot holding, and every tap still costs a pause
//   paid only            only while the lift is one the resume will pay for (a pause or STASIS freeze in hand; a PERFECT
//                        lift with none left counts: its pause is lent). Never with no pauses (the world does not stop),
//                        never under a pick, a chest, the revive card, a first-time hint, a boss's entrance, a landing or a
//                        death (PauseBlink.GameFreePress): those freezes are the game's, not the pilot's
//   who                  guns (every drone that fires: DroneForms.Fires) and every roster drone with a cadence (volley,
//                        beam, chain, trap, zone, pulse, summon, turret ... the twelve primitives' own accumulator).
//                        A drone with no shot to ready -- blades, plates, the coil's arc, the lance's lock, the magnet,
//                        the sentry's turrets -- is always on and gets nothing: it has nothing to bring forward.
//
// HOW MUCH IT ADDS: at most one extra shot per drone per paid pause. A run has 5 pauses and at most 6 refunds; a drone
// fires roughly every 1 - 3 s over a 190 s world, so a full squad gains at most ~11 volleys in a whole run, well under
// 2 % of its fire -- felt at the moment of landing, not in the totals (ExhaleTest logs the exact figures).
public static class Exhale
{
    public const float WindUpSeconds = .35f;   // real seconds of holding for a full wind-up
    public const float MaxStep = .05f;         // a hitch never winds more than this at once

    static float charge;   // the share of a shot this pause has readied, 0..1
    public static float Charge { get { return charge; } }
    public static int Volleys { get; private set; }       // pauses that ended with something readied (tests, diagnostics)
    public static float LastCharge { get; private set; }  // the share the last one had

    // Tests: real seconds since the last frame (null: Time.unscaledDeltaTime).
    public static System.Func<float> DeltaOverride;

    public static void BeginRun() { charge = 0f; Volleys = 0; LastCharge = 0f; woundBattery = null; }
    static FloatieBattery woundBattery;

    // The pause became free (the upgrade queue): what was readied in it is taken back.
    public static void Revoke()
    {
        if (charge <= 0f) return;
        if (woundBattery != null) woundBattery.RestoreTimers();
        RosterAttacks.RestoreCadence();
        charge = 0f;
    }

    // Is this a pause the resume will pay for, held right now? (pure)
    public static bool WindingFor(bool runStarted, bool fingerDown, int pauses, int stasisFree, bool gameFree, bool hintFree, bool dead, bool killCam)
    {
        return runStarted && !fingerDown && (pauses > 0 || stasisFree > 0) && !gameFree && !hintFree && !dead && !killCam;
    }

    public static bool Winding
    {
        get
        {
            return WindingFor(score.RunHasStarted, TouchInput.IsPressed, score.pauseCounter, AtomFusions.StasisFreeLeft, PauseBlink.GameFreePress,
                              FirstTimeHints.FreePress, buttonClicks.playerDied, KillCam.Playing);
        }
    }

    // The share of a shot to hand out for `dt` more real seconds held, given what this pause has already had (pure).
    public static float ShareFor(float had, float dt)
    {
        if (dt <= 0f || had >= 1f) return 0f;
        return Mathf.Min(Mathf.Min(dt, MaxStep) / WindUpSeconds, 1f - had);
    }

    // FloatieBattery.Step, every frame, with the hold it just computed.
    public static void Tick(FloatieBattery battery, FloatieBattery.Hold hold)
    {
        if (hold == FloatieBattery.Hold.Frozen && Winding)
        {
            // (edit-mode suites that freeze a board are not wound up behind their backs: only a test that sets the clock is)
            float dt = DeltaOverride != null ? DeltaOverride() : Application.isPlaying ? Time.unscaledDeltaTime : 0f;
            float share = ShareFor(charge, dt);
            if (share <= 0f) return;
            // (what this pause starts from: a pause that turns out to be free gives its wind-up back)
            if (charge <= 0f) { woundBattery = battery; if (battery != null) battery.SaveTimers(); RosterAttacks.SaveCadence(); }
            charge += share;
            if (battery != null) battery.WindUp(share);
            RosterAttacks.WindUp(share);
            return;
        }
        if (charge > 0f && hold == FloatieBattery.Hold.None)
        {
            // the world runs again: what was readied fires on this very step (the timers are at zero); the next pause starts empty
            Volleys++;
            LastCharge = charge;
            charge = 0f;
        }
        else if (charge > 0f && hold != FloatieBattery.Hold.Frozen) charge = 0f;   // (a death, a transition: nothing carries)
    }
}
