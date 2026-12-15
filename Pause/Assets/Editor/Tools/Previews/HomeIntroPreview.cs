using System;
using System.IO;
using UnityEngine;

// Stills of the home intro (HomeIntro, docs/intro.md) at its key moments, on a
// phone-shaped screen through the ScreenFit rig:
//
//   scripts/unity-batch.sh -executeMethod HomeIntroPreview.Render [-previewDir <dir>] [-device <FitDevice id>] [-world <World>]
//
// Writes 01_mark.png .. 08_home.png into the directory (default
// Builds/HomeIntroPreview; device and-1080x2340-notch; rolled world Frost;
// pass -world Space for the moon).
//
// The whole sequence as numbered frames (for a GIF / contact sheet):
//
//   scripts/unity-batch.sh -executeMethod HomeIntroPreview.Frames -previewDir <dir> [-fps 30] [-height 1170]
//       [-path home|coldopen] [-world <World>] [-device <id>]
//
// home: the cold start to TAP TO START, a tap, the hand-off to the home screen. coldopen: the same to TAP TO
// START on a first launch (Space), then the cold open's first seconds (the PAUSE bars dropping).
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
        new Moment { file = "01_mark", open = -0.3f, handOff = -1f },
        new Moment { file = "02_folding", open = 0.35f, handOff = -1f },
        new Moment { file = "03_bars_landing", open = 0.7f, handOff = -1f },
        new Moment { file = "04_half_lit", open = 1.95f, handOff = -1f },
        new Moment { file = "05_surge", open = 2.62f, handOff = -1f },
        new Moment { file = "06_tap_to_start", open = 3.55f, handOff = -1f },
        new Moment { file = "07_mid_hand_off", open = 3.55f, handOff = 0.62f },
        new Moment { file = "08_home", open = 3.55f, handOff = 0f, finish = true },
    };

    public static void Frames()
    {
        string dir = Arg("-previewDir", "Builds/HomeIntroFrames");
        var device = FitDevice.Find(Arg("-device", "and-1080x2340-notch"));
        string path = Arg("-path", "home");
        bool coldOpen = path == "coldopen";
        string world = Arg("-world", coldOpen ? "Space" : "Frost");
        float fps = float.Parse(Arg("-fps", "30"), System.Globalization.CultureInfo.InvariantCulture);
        int height = int.Parse(Arg("-height", "1170"));
        Directory.CreateDirectory(dir);
        float dt = 1f / fps;
        int n = 0;
        var dueWas = HomeIntro.PlayDue;
        var firstWas = HomeIntro.FirstLaunch;
        var doneWas = ColdOpen.Completed;
        var loadWas = ColdOpen.LoadRun;
        var skipWas = ColdOpen.SkipOverride;
        using (new TestHarness.Sandbox())
        {
            ScreenFitRunner.Run(new FitScreen { id = "intro-frames", scene = "startS4", title = "frames", fullBleed = false, stage = rig =>
            {
                PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);
                ColdOpen.SkipOverride = coldOpen ? false : (bool?)null;   // a first launch: no SKIP
                HomeIntro.PlayDue = () => coldOpen;
                HomeIntro.FirstLaunch = () => coldOpen;
                ColdOpen.Completed = () => { };
                ColdOpen.LoadRun = () => { };
                var intro = ScreenFitScreens.IntroStage(rig, world);
                Action shoot = () =>
                {
                    rig.Sync();
                    if (!intro.Ended) { Canvas.ForceUpdateCanvases(); intro.ApplyRows(); }
                    var tex = rig.Capture(height, false);
                    File.WriteAllBytes(Path.Combine(dir, "f" + (n++).ToString("0000") + ".png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                };
                shoot();
                while (intro.Sim.stage != IntroSim.Stage.Ready) { intro.Step(dt); shoot(); }
                for (float t = 0f; t < .9f; t += dt) { intro.Step(dt); shoot(); }
                intro.Tap();
                if (coldOpen)
                {
                    var open = intro.ColdOpen;
                    for (float t = 0f; t < 2.6f && open != null; t += dt) { intro.Step(dt); open.Step(dt); shoot(); }
                }
                else
                {
                    for (int i = 0; i < 600 && !intro.Ended; i++) { intro.Step(dt); shoot(); }
                    for (float t = 0f; t < .6f; t += dt) shoot();
                }
            } }, device, null, 0);
        }
        HomeIntro.PlayDue = dueWas; HomeIntro.FirstLaunch = firstWas; ColdOpen.Completed = doneWas; ColdOpen.LoadRun = loadWas;
        ColdOpen.SkipOverride = skipWas;
        Debug.Log("[INTROFRAMES] " + n + " frames of " + path + " at " + fps + " fps -> " + dir);
        UnityEditor.EditorApplication.Exit(0);
    }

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
