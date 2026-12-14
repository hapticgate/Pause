using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Preview-only: the pull-back ultimate (1.3.0) as three stills on a small phone, side by side in one sheet:
//   1. the cold open's second lesson: PULL BACK, the charge at the ship's nose, the demonstration mid-snap
//   2. a run in PULL BACK with two charges banked: the indicator's two full pips, and the "PULL BACK TO FIRE" chip
//   3. Options (the player's build): the ULTIMATE row
//
//   scripts/unity-batch.sh -executeMethod PullBackPreview.Run     (output: $PULLBACK_DIR, else Builds/PullBack)
public static class PullBackPreview
{
    const string Device = "and-720x1280";

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("PULLBACK_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/PullBack";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find(Device);
        var screens = new[]
        {
            new FitScreen { id = "1-tutorial-pull-back", scene = "startS4", title = "Cold open: PULL BACK", fullBleed = true, stage = Tutorial },
            new FitScreen { id = "2-hud-two-charges", scene = "gameS1", title = "Two charges banked", gameplayView = true, fullBleed = true, stage = Hud },
            new FitScreen { id = "3-options-ultimate", scene = "leaderboardS3", title = "Options: ULTIMATE", fullBleed = true, stage = Options },
        };
        var files = new string[screens.Length];
        using (new TestHarness.Sandbox())
        {
            for (int i = 0; i < screens.Length; i++)
            {
                files[i] = Path.Combine(dir, screens[i].id + ".png");
                var shot = ScreenFitRunner.Run(screens[i], device, files[i], device.h);
                Debug.Log("[PULLPREVIEW] " + screens[i].id + " err=" + shot.error + " findings=" + shot.findings.Count);
                foreach (var f in shot.findings) Debug.Log("[PULLPREVIEW]   " + (f.waived ? "WAIVED " : "") + f.kind + " " + f.element + ": " + f.detail);
                DeveloperUnlocks.TestAvailableOverride = null;
            }
        }
        Sheet(files, Path.Combine(dir, "pullback-sheet.png"));
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Tutorial(ScreenFitRig rig)
    {
        // the slingshot most of the way down its drag: the fingertip pressed, the band stretched, the ship pulled back
        float phase = (ColdOpenSim.PullHoldSeconds + ColdOpenSim.PullDragSeconds * .8f) / ColdOpenSim.PullLoopSeconds;
        ScreenFitScreens.ColdOpenPullStage(rig, false, phase);
    }

    static void Hud(ScreenFitRig rig)
    {
        var styler = ScreenFitScreens.WorldBase(rig, 0, false);
        foreach (var legacy in new[] { "hypeText", "boostText", "goText" })
        {
            var l = SceneUtil.FindAny(legacy);
            if (l != null) l.SetActive(false);
        }
        UltimateSettings.Forced = UltimateMode.PullBack;
        score.pauseCounter = 0;
        buttonClicks.playerDied = false;
        int id = ShipId.Starter;
        PlayerPrefs.SetInt("spawnShip", id);
        var ship = new GameObject("~FitShip", typeof(SpriteRenderer));
        var sr = ship.GetComponent<SpriteRenderer>();
        sr.sprite = shopingShips.SpriteFor(id) ?? ShipHullArt.StockRest(id);
        sr.sortingOrder = 10;
        if (sr.sprite != null) ship.transform.localScale = Vector3.one * shopingShips.NormalizedHullScale(sr.sprite) * ShipScale.Main;
        ship.transform.position = new Vector3(0f, movePlayer.ClampPlayerY(-1.2f), 0f);
        var c = ship.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = ship.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        c.SetBanked(2);
        for (int i = 0; i < 40; i++) { c.Step(1f / 60f); c.Indicator.Step(1f / 60f, 1f / 60f); c.Wing.Step(1f / 60f); }

        // the hint chip of a first charge
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        runner.Now = () => 100f;
        runner.WorldRunning = () => false;
        runner.Scripted = () => false;
        runner.Covered = () => false;
        rig.Sync();
        runner.Tick(100f, false, new Vector2(rig.W * .5f, rig.H * .2f));
        runner.SeenForTests(HintId.PullBack, false);
        runner.Fire(HintId.PullBack);
        runner.Now = () => 100.6f;
        runner.Tick(100.6f, false, new Vector2(rig.W * .5f, rig.H * .2f));
        Canvas.ForceUpdateCanvases();
        runner.Tick(100.6f, false, new Vector2(rig.W * .5f, rig.H * .2f));
        rig.AddImportant("hint chip", rig.PixelRect(runner.Box));
        rig.AddImportant("left wing ammo", rig.PixelRect(c.Wing.Ammo(0)));
        rig.AddImportant("right wing ammo", rig.PixelRect(c.Wing.Ammo(1)));
        rig.Sync();
    }

    static void Options(ScreenFitRig rig)
    {
        UltimateSettings.Forced = null;
        foreach (string k in UltimateSettings.AllKeys) PlayerPrefs.DeleteKey(k);
        UltimateSettings.Reload();
        PlayerPrefs.DeleteKey("HasDoneTut");
        UltimateSettings.Resolve();          // a new pilot: PULL BACK
        ScreenFitScreens.StagePlayerOptions(rig);
        var row = GameObject.Find(UltimateOptions.RowName);
        if (row == null) rig.Fail("PLACE", "ULTIMATE row", "the row was not built");
        else rig.AddImportant("ULTIMATE row", rig.PixelRect((RectTransform)row.transform));
    }

    // The stills side by side on the game's ink, a small gap between them.
    static void Sheet(string[] files, string path)
    {
        const int gap = 12;
        var shots = new Texture2D[files.Length];
        int w = gap, h = 0;
        for (int i = 0; i < files.Length; i++)
        {
            if (!File.Exists(files[i])) continue;
            shots[i] = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            shots[i].LoadImage(File.ReadAllBytes(files[i]));
            w += shots[i].width + gap;
            h = Mathf.Max(h, shots[i].height);
        }
        if (h == 0) return;
        var sheet = new Texture2D(w, h + 2 * gap, TextureFormat.RGBA32, false);
        var fill = new Color32[sheet.width * sheet.height];
        Color32 ink = new Color32(10, 12, 24, 255);
        for (int i = 0; i < fill.Length; i++) fill[i] = ink;
        sheet.SetPixels32(fill);
        int x = gap;
        foreach (var s in shots)
        {
            if (s == null) continue;
            sheet.SetPixels32(x, gap + (h - s.height), s.width, s.height, s.GetPixels32());
            x += s.width + gap;
            UnityEngine.Object.DestroyImmediate(s);
        }
        sheet.Apply();
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Debug.Log("[PULLPREVIEW] sheet " + path + " " + sheet.width + "x" + sheet.height);
        UnityEngine.Object.DestroyImmediate(sheet);
    }
}
