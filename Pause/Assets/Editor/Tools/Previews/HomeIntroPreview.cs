using System;
using System.IO;
using UnityEngine;

// Stills of the home intro (HomeIntro, docs/intro.md) at its key moments, on a
// phone-shaped screen through the ScreenFit rig:
//
//   scripts/unity-batch.sh -executeMethod HomeIntroPreview.Render [-previewDir <dir>] [-device <FitDevice id>] [-world <World>]
//
// Writes 01_gate_closed.png .. 08_home.png into the directory (default
// Builds/HomeIntroPreview; device and-1080x2340-notch; rolled world Frost, so
// the hand-off shows the wipe; pass -world Space for the keep-the-backdrop case).
public static class HomeIntroPreview
{
    static string Arg(string name, string fallback)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return fallback;
    }

    struct Moment
    {
        public string file;
        public float open;      // seconds after the doors open (negative: before); NaN = not used
        public float handOff;   // seconds into the hand-off; negative = no tap
        public bool finish;     // run to the end and let the home screen take over
    }

    static readonly Moment[] Moments =
    {
        new Moment { file = "01_gate_closed", open = -0.5f, handOff = -1f },
        new Moment { file = "02_doors_parting", open = 0.45f, handOff = -1f },
        new Moment { file = "03_seams_travelling", open = 1.15f, handOff = -1f },
        new Moment { file = "04_half_lit", open = 2.5f, handOff = -1f },
        new Moment { file = "05_surge", open = 3.12f, handOff = -1f },
        new Moment { file = "06_tap_to_start", open = 4.05f, handOff = -1f },
        new Moment { file = "07_mid_hand_off", open = 4.05f, handOff = 0.62f },
        new Moment { file = "08_home", open = 4.05f, handOff = 0f, finish = true },
    };

    public static void Render()
    {
        string dir = Arg("-previewDir", "Builds/HomeIntroPreview");
        var device = FitDevice.Find(Arg("-device", "and-1080x2340-notch"));
        string world = Arg("-world", "Frost");
        Directory.CreateDirectory(dir);
        foreach (var m in Moments)
        {
            var moment = m;
            var screen = new FitScreen
            {
                id = "intro-" + m.file, scene = "startS4", title = m.file, fullBleed = true,
                stage = rig =>
                {
                    PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);
                    var intro = ScreenFitScreens.IntroStage(rig, world);
                    ScreenFitScreens.IntroRunTo(intro, IntroSim.OpenAt + moment.open);
                    if (moment.handOff >= 0f)
                    {
                        intro.Tap();
                        Canvas.ForceUpdateCanvases();
                        for (float t = 0f; t < moment.handOff && !intro.Ended; t += 1f / 60f) intro.Step(1f / 60f);
                    }
                    if (moment.finish)
                    {
                        for (int i = 0; i < 600 && !intro.Ended; i++) intro.Step(1f / 60f);
                        // what TitleScreenTrafficBootstrap.Attach does at the hand-over, a few seconds on
                        var traffic = new GameObject("~TitleScreenTraffic").AddComponent<TitleScreenTraffic>();
                        traffic.plungeInterval = new Vector2(1e6f, 1e6f);
                        UnityEngine.Random.InitState(2026);
                        traffic.Init();
                        for (int i = 0; i < 30 * 6; i++) traffic.Step(1f / 30f);
                    }
                    else if (!intro.Ended) { Canvas.ForceUpdateCanvases(); intro.ApplyRows(); }
                }
            };
            using (new TestHarness.Sandbox())
            {
                var shot = ScreenFitRunner.Run(screen, device, Path.Combine(dir, m.file + ".png"), 0);
                Debug.Log("[INTROPREVIEW] " + m.file + (shot.error != null ? " ERROR " + shot.error : " ok"));
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
