using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Preview-only: the time-stopped hint chip (FirstTimeHintsRunner's PAUSED look) in a run, as stills, on Space and the
// two brightest worlds (Frost, Desert), on a 720x1280 phone and the narrowest one (480x854):
//   before -- the chip as it was: AtlasLogToast's white type, TagPalette emphasis, the two drawn bars
//   after  -- the PAUSED look at rest: the TIME STOPPED tab, the red-glow bars, the halo and accent, the red emphasis
//   glint  -- the same, mid glint (PausedOverlayAnim's idle sweep; Space, 720x1280 only)
//
//   scripts/unity-batch.sh -executeMethod TimeStopChipPreview.Run     (output: $TIMESTOP_DIR, else Builds/TimeStop)
public static class TimeStopChipPreview
{
    static readonly string[] Devices = { "and-720x1280", "and-480x854" };
    static readonly int[] WorldIds = { 0, 1, 6 };   // Space, Frost, Desert

    enum Look { Before, After, Glint }
    static Look look;
    static int world;

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("TIMESTOP_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/TimeStop";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            foreach (string d in Devices)
            {
                var device = FitDevice.Find(d);
                foreach (int w in WorldIds)
                    foreach (Look l in Enum.GetValues(typeof(Look)))
                    {
                        if (l == Look.Glint && (w != 0 || d != Devices[0])) continue;
                        look = l; world = w;
                        var screen = new FitScreen { id = "timestop-" + d + "-w" + w + "-" + l.ToString().ToLowerInvariant(), scene = "gameS1", title = "Time stopped: " + l, gameplayView = true, fullBleed = true, stage = Stage };
                        string file = Path.Combine(dir, screen.id + ".png");
                        var shot = ScreenFitRunner.Run(screen, device, file, device.h);
                        Debug.Log("[TIMESTOP] " + screen.id + " err=" + shot.error + " findings=" + shot.findings.Count);
                        foreach (var f in shot.findings) Debug.Log("[TIMESTOP]   " + (f.waived ? "WAIVED " : "") + f.kind + " " + f.element + ": " + f.detail);
                    }
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        ScreenFitScreens.WorldBase(rig, world, false);
        foreach (var legacy in new[] { "hypeText", "boostText", "goText", "paused" })
        {
            var l = SceneUtil.FindAny(legacy);
            if (l != null) l.SetActive(false);
        }
        score.pauseCounter = 5;
        buttonClicks.playerDied = false;
        int id = ShipId.Starter;
        var ship = new GameObject("~FitShip", typeof(SpriteRenderer));
        var sr = ship.GetComponent<SpriteRenderer>();
        sr.sprite = shopingShips.SpriteFor(id) ?? ShipHullArt.StockRest(id);
        sr.sortingOrder = 10;
        if (sr.sprite != null) ship.transform.localScale = Vector3.one * shopingShips.NormalizedHullScale(sr.sprite) * ShipScale.Main;
        ship.transform.position = new Vector3(0f, movePlayer.ClampPlayerY(-1.2f), 0f);

        // the first enemy closes in with the finger down: the world stops by itself and the Blink chip comes up
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        float now = 100f;
        runner.Now = () => now;
        runner.WorldRunning = () => true;
        runner.Paused = () => true;
        runner.Scripted = () => false;
        runner.Covered = () => false;
        var finger = new Vector2(rig.W * .5f, rig.H * .2f);
        rig.Sync();
        runner.Tick(now, true, finger);
        runner.SeenForTests(HintId.Blink, false);
        runner.Fire(HintId.Blink);
        if (look == Look.Before) AsBefore(runner);
        now = 100.6f;
        runner.Tick(now, true, finger);
        Canvas.ForceUpdateCanvases();
        runner.Tick(now, true, finger);
        if (look != Look.Before && runner.GlyphAnim != null)
        {
            // popped in and at rest, or (popped in, then the 1.6 s idle) a frame and a half into the glint
            runner.GlyphAnim.Advance(look == Look.Glint ? PausedOverlayAnim.Tick * 2f + 1.6f + PausedOverlayAnim.Tick * 1.5f : .6f);
        }
        Canvas.ForceUpdateCanvases();
        Rect chip = rig.PixelRect(runner.Box);
        if (runner.Tag != null && runner.Tag.gameObject.activeInHierarchy)
        {
            Rect tag = rig.PixelRect(runner.Tag.rectTransform);
            chip = Rect.MinMaxRect(chip.xMin, chip.yMin, chip.xMax, Mathf.Max(chip.yMax, tag.yMax));
            rig.AddImportant("time stopped tab", tag);
        }
        Debug.Log("[TIMESTOP] " + look + " styled=" + runner.PausedStyle + " chip=" + chip + " glyph=" +
                  (runner.Glyph != null && runner.Glyph.sprite != null ? runner.Glyph.sprite.name : "-") + " line=" + runner.Line.text + " size=" + runner.Line.fontSize + " scale=" + runner.Ui.scaleFactor);
        rig.AddImportant("hint chip", chip);
        rig.Sync();
    }

    // The chip as master drew it (the plain chip path, which this change leaves untouched): no PAUSED look.
    static void AsBefore(FirstTimeHintsRunner runner)
    {
        runner.SendMessage("Restyle", false);
        runner.Glyph.gameObject.SetActive(false);
        typeof(FirstTimeHintsRunner).GetField("pausedStyle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(runner, false);
        runner.Line.text = FirstTimeHints.Rich(FirstTimeHints.Def(HintId.Blink).line, TagPalette.Info);
        foreach (var img in runner.Box.GetComponentsInChildren<Image>(true))
            if (img.name == "BarA" || img.name == "BarB") img.enabled = true;
    }
}
