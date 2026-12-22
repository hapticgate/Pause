using System.IO;
using UnityEngine;

// Review frames for the drone strip's fade: the run's HUD (score board + drone strip) while FLYING and while PAUSED, each with the
// BEFORE look (the strip faded with the board, what master did) and the AFTER look (the strip stays full).
//   DRONEFADE_DIR    output folder (default /private/tmp/pause-drone-hud-fade)
//   DRONEFADE_DEVICES comma list of FitDevice ids (default flip7-1080x2520)
//   scripts/unity-batch.sh -executeMethod DroneHudFadeCapture.Run
public static class DroneHudFadeCapture
{
    static bool flying, oldLook;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("DRONEFADE_DIR") ?? "/private/tmp/pause-drone-hud-fade";
        string ids = System.Environment.GetEnvironmentVariable("DRONEFADE_DEVICES") ?? "flip7-1080x2520";
        Directory.CreateDirectory(dir);
        var flyingWas = ScoreHud.FlyingSource;
        var blockedWas = ScoreHud.FadeBlocked;
        try
        {
            foreach (string id in ids.Split(','))
            {
                var tops = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Vector2Int, Color[]>>();
                foreach (bool old in new[] { true, false })
                    foreach (bool fly in new[] { true, false })
                    {
                        flying = fly; oldLook = old;
                        using var sandbox = new TestHarness.Sandbox();
                        var device = FitDevice.Find(id);
                        var screen = new FitScreen { id = "drone-hud-fade", scene = "gameS1", gameplayView = true, stage = Stage };
                        string name = id + "_" + (old ? "before" : "after") + "_" + (fly ? "playing" : "paused") + ".png";
                        var result = ScreenFitRunner.Run(screen, device, Path.Combine(dir, name), 0);
                        if (result.error != null) throw new System.Exception(result.error);
                        Debug.Log("[DRONEFADE] wrote " + name);
                        var full = new Texture2D(2, 2);
                        full.LoadImage(File.ReadAllBytes(Path.Combine(dir, name)));
                        int h = Mathf.Min(full.height, Mathf.RoundToInt(full.height * (full.height > 2000 ? .4f : .65f)));
                        tops.Add(new System.Collections.Generic.KeyValuePair<Vector2Int, Color[]>(new Vector2Int(full.width, h), full.GetPixels(0, full.height - h, full.width, h)));
                        Object.DestroyImmediate(full);
                    }
                // one sheet per device: before playing | before paused | after playing | after paused
                int sw = 0, sh = 0;
                foreach (var tx in tops) { sw += tx.Key.x + 12; sh = Mathf.Max(sh, tx.Key.y); }
                var sheet = new Texture2D(sw, sh);
                var bg = new Color[sw * sh]; for (int i = 0; i < bg.Length; i++) bg[i] = new Color(.15f, .15f, .15f);
                sheet.SetPixels(bg);
                int x = 0;
                foreach (var tx in tops) { sheet.SetPixels(x, sh - tx.Key.y, tx.Key.x, tx.Key.y, tx.Value); x += tx.Key.x + 12; }
                File.WriteAllBytes(Path.Combine(dir, "sheet_" + id + "_beforePlaying_beforePaused_afterPlaying_afterPaused.png"), sheet.EncodeToPNG());
            }
        }
        finally { ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas; }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        DroneUpgradePreview.Stage(rig);
        var board = ScoreHud.Current != null ? ScoreHud.Current : Object.FindFirstObjectByType<ScoreHud>();
        var strip = ShotAtomHud.Instance != null ? ShotAtomHud.Instance : Object.FindFirstObjectByType<ShotAtomHud>();
        bool fly = flying;
        ScoreHud.FlyingSource = () => fly;
        ScoreHud.FadeBlocked = () => false;
        if (board != null)
        {
            // settle the board's own fade (the same ticks the game runs)
            float t = 500f;
            for (int i = 0; i < 20; i++) { t += .05f; board.TickBoardFade(t, .05f, ShipLives.Left, false); }
        }
        if (strip != null)
        {
            strip.ApplyFadeForTest();
            strip.ClearPulsesForTest();   // the staged TWIN catch's flash would show the strip full
            strip.ApplyFadeForTest();
            if (oldLook && fly) strip.ForceAlphaForTest(ScoreHud.FlyingAlpha);   // BEFORE: the strip faded with the board
        }
        rig.Sync();
    }
}
