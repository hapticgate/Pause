using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;

// Home-screen stills, one per unlocked world (and a second variant each): the
// real menu scene (laid out like a phone, see Run) with MenuBackdrop behind the title traffic and the menu.
//
//   MENU_PREVIEW_DIR=<dir> Unity -batchmode -quit -projectPath Pause -executeMethod MenuBackdropPreview.Run
//   MENU_PREVIEW_DEVICES=flip7-1080x2520,flip7-cover-948x1048   (several devices; each into its own <w>x<h> folder)
//   MENU_PREVIEW_PAIR=1       two frames ~0.5 s apart per backdrop (_a / _b), to show the blinking and drifting loops
//   MENU_PREVIEW_PERF=<file>  per backdrop: build + pre-roll ms, average Step ms and bytes, alive vs the tiles-only backdrop
//   MENU_PREVIEW_TILES_ONLY=1 the original tiles-only backdrop (before / after comparisons)
public static class MenuBackdropPreview
{
    // Lays the screen out exactly like a device: the ScreenFit rig fakes the
    // device's pixel size / safe area / density (ScreenInfo), sets the
    // canvas the way CanvasScaler + UiScaleFloor do there and runs
    // startMenu.LayoutHome, so logo and buttons are where a phone puts them.
    //   MENU_PREVIEW_DEVICE  FitDevice id (default iphone-13, 1170x2532)
    //   MENU_PREVIEW_HEIGHT  frame height in px (default: the device's)
    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/MenuBackdropPreview";
        string deviceId = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_DEVICE");
        string devices = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_DEVICES");
        var ids = string.IsNullOrEmpty(devices) ? new[] { string.IsNullOrEmpty(deviceId) ? "iphone-13" : deviceId } : devices.Split(',');
        bool pair = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_PAIR") == "1";
        string perfFile = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_PERF");
        bool aliveWas = MenuBackdrop.Alive;
        MenuBackdrop.Alive = System.Environment.GetEnvironmentVariable("MENU_PREVIEW_TILES_ONLY") != "1";
        int height = 0;
        int.TryParse(System.Environment.GetEnvironmentVariable("MENU_PREVIEW_HEIGHT"), out height);
        Directory.CreateDirectory(dir);
        var perf = new StringBuilder();
        var dueWas = MenuBackdropSelection.ColdOpenDue;
        bool spireWas = WorldManager.SpireEnabled;
        WorldManager.SpireEnabled = true;   // (the editor has Spire off by default: the menu offers it in the player)
        MenuBackdropSelection.ColdOpenDue = () => false;   // (a fresh sandbox has not passed the tutorial: the menu is calm until it has)
        using (var sandbox = new TestHarness.Sandbox())
        {
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);
            foreach (string id in ids)
            {
                var device = FitDevice.Find(id.Trim());
                EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
                var screen = ScreenFitScreens.Find("home");
                string outDir = ids.Length > 1 || pair ? Path.Combine(dir, device.w + "x" + device.h) : dir;
                Directory.CreateDirectory(outDir);
                using (var rig = new ScreenFitRig(device, screen.MinHalfWidth))
                {
                    UiScaleFloor.AttachScene();
                    rig.Sync();
                    screen.stage(rig);
                    rig.Sync();
                    var traffic = Object.FindFirstObjectByType<TitleScreenTraffic>();

                    var bgo = new GameObject("~MenuBackdrop");
                    var mb = bgo.AddComponent<MenuBackdrop>();
                    var picks = new List<MenuBackdropSelection.Pick>();
                    MenuBackdropSelection.Candidates(WorldManager.Worlds.Length - 1, picks);
                    var shown = new Dictionary<string, int>();
                    foreach (var p in picks)
                    {
                        int n;
                        shown.TryGetValue(p.world, out n);
                        if (n >= 2) continue;
                        shown[p.world] = n + 1;
                        var sw = Stopwatch.StartNew();
                        if (!mb.Build(p)) continue;
                        double buildMs = sw.Elapsed.TotalMilliseconds;
                        string stem = "home_" + p.world.ToLower() + (p.variant > 0 ? "_v" + p.variant : "");
                        // 6 s of play first (the loops are all up), timed: the per-frame cost of the backdrop
                        sw.Restart();
                        for (int i = 0; i < 30 * 6; i++)
                        {
                            mb.Step(1f / 30f);
                            traffic.Step(1f / 30f);
                            foreach (var book in traffic.GetComponentsInChildren<ShipFlameFlipbook>()) book.Step(1f / 30f);
                        }
                        if (pair)
                        {
                            Save(rig, height, Path.Combine(outDir, stem + "_a.png"));
                            for (int i = 0; i < 15; i++)
                            {
                                mb.Step(1f / 30f);
                                traffic.Step(1f / 30f);
                                foreach (var book in traffic.GetComponentsInChildren<ShipFlameFlipbook>()) book.Step(1f / 30f);
                            }
                            Save(rig, height, Path.Combine(outDir, stem + "_b.png"));
                        }
                        else Save(rig, height, Path.Combine(outDir, stem + ".png"));
                        if (perfFile != null)
                        {
                            // the backdrop's own Step, alone, over 600 frames
                            var set = mb.Set;
                            sw.Restart();
                            for (int i = 0; i < 600; i++) mb.Step(1f / 60f);
                            double stepMs = sw.Elapsed.TotalMilliseconds / 600.0;
                            int pieces = 0, active = 0;
                            foreach (var r in mb.GetComponentsInChildren<SpriteRenderer>(true)) { pieces++; if (r.gameObject.activeInHierarchy && r.enabled) active++; }
                            var names = new Dictionary<string, int>();
                            foreach (var r in mb.GetComponentsInChildren<SpriteRenderer>(true))
                                if (r.gameObject.activeInHierarchy && r.enabled && r.sprite != null) { int c; names.TryGetValue(r.sprite.name, out c); names[r.sprite.name] = c + 1; }
                            var sb = new StringBuilder();
                            foreach (var kv in names) sb.Append(' ').Append(kv.Key).Append('x').Append(kv.Value);
                            perf.AppendLine("   sprites:" + sb);
                            perf.AppendLine(device.w + "x" + device.h + " " + p + " " + (MenuBackdrop.Alive ? "alive" : "tiles") + ": build+preroll " + buildMs.ToString("F1") + " ms (" + MenuBackdrop.PreRollTicks + " ticks), Step avg " + stepMs.ToString("F3") + " ms, renderers " + pieces + " (active " + active + "), pools " + set.PieceCount);
                        }
                    }
                    traffic.Shutdown();
                }
            }
        }
        MenuBackdropSelection.ColdOpenDue = dueWas;
        WorldManager.SpireEnabled = spireWas;
        MenuBackdrop.Alive = aliveWas;
        if (perfFile != null) File.WriteAllText(perfFile, perf.ToString());
        EditorApplication.Exit(0);
    }

    static void Save(ScreenFitRig rig, int height, string path)
    {
        var tex = rig.Capture(height, false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
