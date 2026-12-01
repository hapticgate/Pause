using System;
using System.IO;
using UnityEngine;

// Preview-only: the new pilot's flow as stills, one phone (the tutorial flow pass: the warm blink, the exit gateway,
// the first-time hint): frozen at TAP PAST IT, the blink across the curtain (its flash and the shatter, two frames on),
// PAUSE with the pips, the exit gateway open with the ship diving, the first hint chip in the run.
//   SHOWCASE_DIR = output folder
public static class TutorialFlowCapture
{
    const float Dt = 1f / 60f;

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR") ?? "Builds/TutorialFlow";
        Directory.CreateDirectory(dir);
        var d = FitDevice.Find("and-1080x2340-notch");
        var screens = new[]
        {
            new FitScreen { id = "1-tap-past-it", scene = "startS4", title = "frozen: TAP PAST IT", fullBleed = true, stage = r => ScreenFitScreens.ColdOpenStage(r, 1) },
            new FitScreen { id = "2-blink", scene = "startS4", title = "the blink across the curtain", fullBleed = true, stage = r => Blink(r) },
            new FitScreen { id = "3-pause", scene = "startS4", title = "PAUSE, the pips", fullBleed = true, stage = r => ScreenFitScreens.ColdOpenStage(r, 2) },
            new FitScreen { id = "4-exit-gateway", scene = "startS4", title = "the exit gateway", fullBleed = true, stage = r => Exit(r) },
        };
        using (new TestHarness.Sandbox())
        {
            foreach (var s in screens)
            {
                var shot = ScreenFitRunner.Run(s, d, Path.Combine(dir, s.id + ".png"), 0);
                Debug.Log("[FLOWSTRIP] " + s.id + " err=" + shot.error);
            }
            var hint = Array.Find(ScreenFitScreens.All, x => x.id == "game-hint");
            if (hint != null)
            {
                var shot = ScreenFitRunner.Run(hint, d, Path.Combine(dir, "5-first-hint.png"), 0);
                Debug.Log("[FLOWSTRIP] 5-first-hint err=" + shot.error);
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Step(ColdOpen open, int frames)
    {
        var intro = UnityEngine.Object.FindFirstObjectByType<HomeIntro>();
        for (int i = 0; i < frames; i++) { if (intro != null) intro.Step(Dt); open.Step(Dt); }
    }

    // Frozen at TAP PAST IT, then the tap on the ring: the run's blink flash at both ends, two frames on.
    static void Blink(ScreenFitRig rig)
    {
        var open = ScreenFitScreens.ColdOpenStage(rig, 1);
        var done = ColdOpen.Completed;
        ColdOpen.Completed = () => { };
        try
        {
            var sim = open.Sim;
            Vector3 o = open.transform.position;
            sim.Press(sim.RingPoint);
            TeleportFx.Play(o + (Vector3)sim.lastBlinkFrom, o + (Vector3)sim.lastBlinkTo);   // (play mode plays it from the Blink cue)
            Step(open, 2);
        }
        finally { ColdOpen.Completed = done; }
        rig.Sync();
    }

    // Past PAUSE, into the way out: the gateway fully open at the ship, the ship halfway into it.
    static void Exit(ScreenFitRig rig)
    {
        var open = ScreenFitScreens.ColdOpenStage(rig, 2);
        var done = ColdOpen.Completed;
        var load = ColdOpen.LoadRun;
        ColdOpen.Completed = () => { };
        ColdOpen.LoadRun = () => { };
        try
        {
            for (int i = 0; i < 600 && !open.Exiting; i++) Step(open, 1);
            Step(open, Mathf.RoundToInt(.65f / Dt));
        }
        finally { ColdOpen.Completed = done; ColdOpen.LoadRun = load; }
        rig.Sync();
    }
}
