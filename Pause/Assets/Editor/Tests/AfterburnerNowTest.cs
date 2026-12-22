using UnityEngine;

// AFTERBURNER works at once: a pick or level-up raises the flight speed by the module's step (the same share of the ship's start speed a
// world start gets), eased in over SpeedRamp.AfterburnerEaseSeconds, never past the cap, held while a boss / the low pass / an entry holds
// the speed, and the next world's start keeps the bonus (ShipStartSpeed.EquippedSpeed).
//   Unity -batchmode -quit -projectPath Pause -executeMethod AfterburnerNowTest.Run
public static class AfterburnerNowTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[AFTERBURNER] PASS  " : "[AFTERBURNER] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        const float dt = 1f / 60f, cap = .35f, hud = 35f;
        SpeedRamp.AfterburnerReset();
        float n = .20f;
        n = SpeedRamp.AfterburnerStep(n, dt, 0f, hud, false, cap);
        Check("no module: the speed is untouched", n == .20f && SpeedRamp.AfterburnerPending == 0f);

        float step = hud / 100f * RosterTexts.Afterburner(1);
        n = SpeedRamp.AfterburnerStep(n, dt, RosterTexts.Afterburner(1), hud, false, cap);
        Check("a pick: the speed rises on the very next frame, not at the next world", n > .20f && n < .20f + step);
        for (float t = dt; t < SpeedRamp.AfterburnerEaseSeconds + .1f; t += dt) n = SpeedRamp.AfterburnerStep(n, dt, RosterTexts.Afterburner(1), hud, false, cap);
        Check("... eased in over ~" + SpeedRamp.AfterburnerEaseSeconds + " s to the full step (" + (n - .20f).ToString("F4") + " of " + step.ToString("F4") + ")", Mathf.Abs(n - (.20f + step)) < 1e-4f && SpeedRamp.AfterburnerPending == 0f);

        float before = n;
        n = SpeedRamp.AfterburnerStep(n, dt, RosterTexts.Afterburner(2), hud, false, cap);
        for (float t = dt; t < 1f; t += dt) n = SpeedRamp.AfterburnerStep(n, dt, RosterTexts.Afterburner(2), hud, false, cap);
        Check("a level-up adds only the new step", Mathf.Abs(n - before - step) < 1e-4f);

        // never past the cap
        SpeedRamp.AfterburnerReset();
        float m = .345f;
        m = SpeedRamp.AfterburnerStep(m, dt, 0f, hud, false, cap);
        for (float t = 0f; t < 2f; t += dt) m = SpeedRamp.AfterburnerStep(m, dt, RosterTexts.Afterburner(7), hud, false, cap);
        Check("never past the cap (" + m + ")", m <= cap + 1e-6f);

        // held by a boss / low pass / entry, applied when it lets go
        SpeedRamp.AfterburnerReset();
        float h = .20f;
        h = SpeedRamp.AfterburnerStep(h, dt, 0f, hud, true, cap);
        for (int i = 0; i < 120; i++) h = SpeedRamp.AfterburnerStep(h, dt, RosterTexts.Afterburner(1), hud, true, cap);
        Check("picked while a boss holds the speed: nothing moves, the step waits", h == .20f && SpeedRamp.AfterburnerPending > 0f);
        for (float t = 0f; t < 1f; t += dt) h = SpeedRamp.AfterburnerStep(h, dt, RosterTexts.Afterburner(1), hud, false, cap);
        Check("... and lands when the lock ends", Mathf.Abs(h - (.20f + step)) < 1e-4f);

        // the chip knocked out and back: the step is paid once, never twice (no farming)
        SpeedRamp.AfterburnerReset();
        float f = .20f;
        f = SpeedRamp.AfterburnerStep(f, dt, 0f, hud, false, cap);
        for (float t = 0f; t < 1.2f; t += dt) f = SpeedRamp.AfterburnerStep(f, dt, RosterTexts.Afterburner(3), hud, false, cap);
        float paid = f;
        for (float t = 0f; t < 1f; t += dt) f = SpeedRamp.AfterburnerStep(f, dt, 0f, hud, false, cap);
        for (float t = 0f; t < 1.2f; t += dt) f = SpeedRamp.AfterburnerStep(f, dt, RosterTexts.Afterburner(3), hud, false, cap);
        Check("a chip knocked out and back adds the step only once (" + paid.ToString("F4") + " -> " + f.ToString("F4") + ")", Mathf.Abs(f - paid) < 1e-5f);

        // a new run / a world start already has the bonus: nothing pending
        SpeedRamp.AfterburnerReset();
        SpeedRamp.AfterburnerStep(.2f, dt, RosterTexts.Afterburner(1), hud, true, cap);
        SpeedRamp.ResetBoost();
        Check("a world start (ResetBoost / SetNatural) drops what is pending (the start speed has it)", SpeedRamp.AfterburnerPending == 0f);

        Check("the card says it works now and at every world start", RosterTexts.Line(DroneType.Afterburner, 1).Contains("NOW") && RosterTexts.Line(DroneType.Afterburner, 1).Contains("WORLD START"));
        SpeedRamp.AfterburnerReset();
        Debug.Log("[AFTERBURNER] failures: " + fails);
        return fails;
    }
}
