using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Space level 1, 60 s of flight on the real spawn director (the same seeds), with the run's first-level mine rules off ("before")
// and on ("after", FirstLevelMines): counts the laser mines that came (by instance) over several seeds and writes the frame of
// the busiest moment of seed 0 for each, 1080x2520.
//
//   scripts/unity-batch.sh -executeMethod FirstLevelMinesPreview.Run    (writes to $MINES_DIR, else Builds/FirstLevelMinesPreview)
public static class FirstLevelMinesPreview
{
    const int W = 1080, H = 2520, Seeds = 8;
    const float Seconds = 60f;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("MINES_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/FirstLevelMinesPreview";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            try { Capture(dir); }
            catch (System.Exception e) { Debug.LogError("[L1MINES] FAIL " + e); EditorApplication.Exit(1); }
            finally { FirstLevelMines.ActiveOverride = null; EnemyThreat.ForceShooting = false; ScreenInfo.ClearOverride(); BossRails.Reset(); PlayField.Reset(); EnemyDensityProbe.Clear(); EnemyDensityProbe.RestoreView(); }
        }
        EditorApplication.Exit(0);
    }

    static void Capture(string dir)
    {
        EditorSceneLoader.Open("gameS1");
        EnemyThreat.ForceShooting = true;
        var d = FitDevice.Find("flip7-1080x2520");
        ScreenInfo.ClearOverride();
        ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios);
        BossRails.Reset(); PlayField.Reset();
        WorldPainter.Apply(WorldManager.Worlds[0]);
        EnemyDensityProbe.SetView(W, H);
        var cam = Camera.main;
        var rt = new RenderTexture(W, H, 24);
        var png = new Texture2D(W, H, TextureFormat.RGB24, false);
        foreach (bool after in new[] { false, true })
        {
            FirstLevelMines.ActiveOverride = after;
            int total = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                EnemyDensityProbe.Clear();
                buttonClicks.playerDied = false;
                score.pauseCounter = 0;
                LoopDifficulty.Reset();
                FirstFlightRamp.Reset();
                Random.InitState(9100 + seed);
                var board = EnemyDensityProbe.NewBoard();
                var ship = new GameObject("~MineShip").transform;
                ship.position = new Vector3(0f, -3f, 0f);
                var seen = new HashSet<int>();
                int peak = 0;
                for (float t = 0f; t < Seconds; t += EnemyDensityProbe.Dt)
                {
                    float hud = Mathf.Min(SpeedRamp.CapHud, EnemyDensityProbe.ReferenceHudPerSecond * t);
                    moveBackGround.speed = hud / 100f;
                    EnemyDensityProbe.Elapsed.SetValue(board, t);
                    EnemyDensityProbe.StepBoard(board, ship, t, hud * .3f);
                    var live = Object.FindObjectsByType<RailMineMount>(FindObjectsSortMode.None);
                    foreach (var m in live) seen.Add(m.GetInstanceID());
                    if (seed == 0 && t > 20f)
                    {
                        int inView = 0;
                        foreach (var m in live) if (m.transform.position.y < CameraFit.ViewTop && m.transform.position.y > CameraFit.ViewBottom) inView++;
                        if (inView > peak)
                        {
                            peak = inView;
                            cam.targetTexture = rt;
                            cam.Render();
                            var old = RenderTexture.active;
                            RenderTexture.active = rt;
                            png.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                            png.Apply();
                            RenderTexture.active = old;
                            cam.targetTexture = null;
                            File.WriteAllBytes(Path.Combine(dir, (after ? "after" : "before") + "-space-level1-mines.png"), png.EncodeToPNG());
                            Debug.Log("[L1MINES] " + (after ? "after " : "before") + " frame at " + t.ToString("F1") + " s with " + inView + " mine(s) in view");
                        }
                    }
                }
                Debug.Log("[L1MINES] " + (after ? "after " : "before") + " seed " + seed + ": " + seen.Count + " mines in " + Seconds + " s");
                total += seen.Count;
                Object.DestroyImmediate(ship.gameObject);
                EnemyDensityProbe.Clear();
            }
            string line = (after ? "after " : "before") + ": " + total + " mines over " + Seeds + " x " + Seconds + " s = " + (total / (float)Seeds).ToString("F1") + " per 60 s";
            Debug.Log("[L1MINES] " + line);
            File.AppendAllText(Path.Combine(dir, "mine-counts.txt"), line + "\n");
        }
    }
}
