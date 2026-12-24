using UnityEngine;
using UnityEngine.UI;

// THE PAUSE'S x2 WINDOW IS SHOWN (ScoreHud.PauseWindow), and a blink that takes several says so (BlinkWords).
//   1. Pure: the bar's steps, when the plate is drawn, the words.
//   2. Built on the read-out's shape: the plate is a child of the pause count (the strip keeps its seven parts), shows only
//      in the slim line while the window runs, drains in steps, moves the ULT lamp out of its way, and redraws nothing on
//      a frame where nothing changed.
//   3. On 480x854, 720x1280, 1080x2520, 948x1048 and 1100x800: inside the safe area, clear of the hearts, the pause count,
//      ULT, the level deck, Replay / Home and the boosters.
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites PauseWindowCueTest
public static class PauseWindowCueTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[X2CUE] PASS  " : "[X2CUE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        var leftWas = ScoreHud.WindowLeftSource;
        try
        {
            Pure();
            Built();
            Screens();
        }
        finally { ScoreHud.WindowLeftSource = leftWas; BlinkWords.Hook = null; }
        Debug.Log("[X2CUE] failures: " + fails);
        return fails;
    }

    static void Pure()
    {
        Check("the window is the score rule's own 5 s", Mathf.Approximately(RunScore.PauseBonusSeconds, 5f));
        Check("the bar is full at 5 s, empty at 0 and steps a quarter second at a time (" + ScoreHud.WindowFillFor(4.9f) + ", " + ScoreHud.WindowFillFor(2.5f) + ", " + ScoreHud.WindowFillFor(.1f) + ")",
              ScoreHud.WindowFillFor(5f) == 1f && ScoreHud.WindowFillFor(0f) == 0f && ScoreHud.WindowFillFor(-1f) == 0f &&
              ScoreHud.WindowFillFor(4.9f) == 1f && Mathf.Approximately(ScoreHud.WindowFillFor(2.5f), .5f) && Mathf.Approximately(ScoreHud.WindowFillFor(.1f), .05f));
        int steps = 0; float last = -1f;
        for (float t = 5f; t > 0f; t -= 1f / 60f) { float f = ScoreHud.WindowFillFor(t); if (f != last) { steps++; last = f; } }
        Check("5 s at 60 fps redraws the bar " + steps + " times, not 300", steps <= 21);
        Check("drawn only while the window runs AND the slim line is up", ScoreHud.WindowShownFor(3f, 1f) && !ScoreHud.WindowShownFor(0f, 1f) && !ScoreHud.WindowShownFor(3f, 0f));
        Check("the word is short: \"" + ScoreHud.PauseWindowWord + "\"", ScoreHud.PauseWindowWord.Length <= 8);

        Check("blink words: nothing for one, DOUBLE, TRIPLE, QUAD, then PAUSE x5",
              BlinkWords.For(0) == "" && BlinkWords.For(1) == "" && BlinkWords.For(2) == "DOUBLE" && BlinkWords.For(3) == "TRIPLE" && BlinkWords.For(4) == "QUAD" &&
              BlinkWords.For(5) == "PAUSE x5" && BlinkWords.For(999) == "PAUSE x" + BlinkWords.MaxNamed);
        Check("... the same string object every time (built once)", ReferenceEquals(BlinkWords.For(7), BlinkWords.For(7)));
        bool pinkFree = true;
        for (int w = 1; w < WorldCue.Worlds; w++) pinkFree &= !WorldCue.IsPink(BlinkWords.Colour(w));
        Check("... in the world's cue colour, no pink outside Space", pinkFree);
        string word = null; Vector3 at = Vector3.zero;
        BlinkWords.Hook = (w, p, c) => { word = w; at = p; };
        BlinkWords.ResetCounts();
        BlinkWords.Show(1, Vector3.zero);
        bool quiet = word == null && BlinkWords.Shown == 0;
        BlinkWords.Show(3, new Vector3(1f, 2f, 0f));
        Check("one kill says nothing; three say TRIPLE above the landing, clear of the hull (" + at + ")", quiet && word == "TRIPLE" && at.y >= 2f + 1f && BlinkWords.Shown == 1);
        BlinkWords.Hook = null;
        string fx = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/TeleportFx.cs"));
        Check("TeleportFx says it only on a paid blink's strike", fx.IndexOf("BlinkWords.Show(") > fx.IndexOf("!PauseBlink.Damages(kind)"));
    }

    static void Built()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        Check("the HUD face loads", font != null);
        if (font == null) return;
        var root = new GameObject("~X2Canvas", typeof(RectTransform), typeof(Canvas));
        var flyingWas = ScoreHud.FlyingSource; var blockedWas = ScoreHud.FadeBlocked;
        var shownWas = ScoreHud.LampShownSource; var readyWas = ScoreHud.LampReadySource;
        int pausesWas = score.pauseCounter;
        try
        {
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = new GameObject("Model Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.sizeDelta = new Vector2(351f, 91f);
            var rows = new GameObject("PanelTexts", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            rows.SetParent(panel, false);
            rows.sizeDelta = new Vector2(323f, 73f);
            rows.anchoredPosition = new Vector2(6f, -4.5f);
            var vlg = rows.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f; vlg.childControlWidth = vlg.childControlHeight = true; vlg.childForceExpandWidth = vlg.childForceExpandHeight = true;
            System.Func<string, string, Text> row = (name, text) =>
            {
                var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(rows, false);
                t.font = font; t.fontSize = ScoreHud.FontSize; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.text = text;
                return t;
            };
            var speed = row("SpeedText", "SPEED  60");
            row(ScoreHud.LoopRowName, "PAUSES  5");
            score.pauseCounter = 4;
            var hud = ScoreHud.Attach(root, speed);
            ScoreHud.AttachStatusRow(root, speed);
            Check("the plate is built as a child of the pause count: the strip keeps its seven parts",
                  hud != null && hud.PauseWindowPlate != null && hud.PauseWindowPlate.transform.parent == hud.PausesText.transform && hud.StatusStrip.childCount == 7);
            if (hud == null || hud.PauseWindowPlate == null) return;
            ScoreHud.AttachStatusRow(root, speed);
            Check("attaching again builds no second plate", hud.PausesText.transform.childCount == 1);
            Check("nothing in it takes a touch", !hud.PauseWindowPlate.raycastTarget && !hud.PauseWindowBar.raycastTarget && !hud.PauseWindowText.raycastTarget);
            Check("it reads \"" + hud.PauseWindowText.text + "\", " + hud.PauseWindowWidth + " x " + ScoreHud.WindowPlateHeight + " units, bar " + ScoreHud.WindowBarHeight + " units: thin",
                  hud.PauseWindowText.text == ScoreHud.PauseWindowWord && hud.PauseWindowWidth > 30f && hud.PauseWindowWidth < 110f && ScoreHud.WindowBarHeight <= 3f &&
                  ScoreHud.WindowPlateHeight < ScoreHud.PauseIconUnits);

            bool flying = false; float left = 0f;
            ScoreHud.FlyingSource = () => flying;
            ScoreHud.FadeBlocked = () => false;
            ScoreHud.LampShownSource = () => true;
            ScoreHud.LampReadySource = () => true;
            ScoreHud.WindowLeftSource = () => left;
            float now = 100f;
            System.Action<float> run = seconds => { for (float t = 0f; t < seconds; t += .02f) { now += .02f; hud.TickStatus(now); hud.TickBoardFade(now, .02f); hud.TickPauseWindow(); } };
            run(.3f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
            run(.1f);
            Check("paused, no window: not drawn", !hud.PauseWindowShown && !hud.PauseWindowPlate.enabled);
            left = 4f;
            run(.1f);
            Check("paused with the window still in hand (the board is up): not drawn, the board's rows are untouched", !hud.PauseWindowShown && !hud.PauseWindowPlate.enabled);
            float ultPaused = hud.UltimateLamp.rectTransform.anchoredPosition.x;
            flying = true; left = 0f;
            run(.5f);
            float ultLine = hud.UltimateLamp.rectTransform.anchoredPosition.x;
            Check("flying with no window: not drawn, ULT sits right after the pauses", hud.LineAmount == 1f && !hud.PauseWindowShown && ultLine < ultPaused);
            left = 5f;
            run(.1f);
            Check("flying inside the window: drawn at full, the bar full", hud.PauseWindowShown && hud.PauseWindowPlate.enabled && hud.PauseWindowBar.fillAmount == 1f &&
                  hud.PauseWindowPlate.canvasRenderer.GetAlpha() == 1f);
            float ultShifted = hud.UltimateLamp.rectTransform.anchoredPosition.x;
            Check("... and ULT has moved right by the plate and its gap (" + ultLine + " -> " + ultShifted + ")", Mathf.Abs(ultShifted - ultLine - (hud.PauseWindowWidth + ScoreHud.WindowGap)) < .01f);
            // the plate against the pause count and the lamp, in the strip's own space
            var corners = new Vector3[4];
            System.Func<RectTransform, Rect> rect = rt =>
            {
                rt.GetWorldCorners(corners);
                Vector3 a = hud.StatusStrip.InverseTransformPoint(corners[0]), c = hud.StatusStrip.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
            };
            Rect plate = rect(hud.PauseWindowPlate.rectTransform), count = rect(hud.PausesText.rectTransform), lamp = rect(hud.UltimateLamp.rectTransform), heart = rect(hud.HeartsText.rectTransform);
            Rect icon = rect(hud.PausesIcon.rectTransform);
            Check("the plate starts after the pause number and ends before ULT; it covers neither, nor the hearts (" + count.xMax.ToString("0.#") + " < " + plate.xMin.ToString("0.#") + " .. " + plate.xMax.ToString("0.#") + " < " + lamp.xMin.ToString("0.#") + ")",
                  plate.xMin >= count.xMax - 2.01f && plate.xMax <= lamp.xMin + .01f && plate.xMin > icon.xMax && plate.xMin > heart.xMax);
            Check("... and stays inside the strip's band (it never reaches down into the level deck)", plate.yMin >= rect(hud.StatusStrip).yMin - .01f && plate.yMax <= rect(hud.StatusStrip).yMax + .01f);
            left = 2.4f;
            run(.04f);
            Check("2.4 s left: the bar at half (" + hud.PauseWindowBar.fillAmount + ")", Mathf.Approximately(hud.PauseWindowBar.fillAmount, .5f));
            // nothing changed: nothing is redrawn
            Canvas.ForceUpdateCanvases();
            bool dirtied = false;
            UnityEngine.Events.UnityAction onDirty = () => dirtied = true;
            hud.PauseWindowBar.RegisterDirtyVerticesCallback(onDirty); hud.PauseWindowText.RegisterDirtyVerticesCallback(onDirty); hud.PauseWindowPlate.RegisterDirtyVerticesCallback(onDirty);
            for (int i = 0; i < 10; i++) hud.TickPauseWindow();
            hud.PauseWindowBar.UnregisterDirtyVerticesCallback(onDirty); hud.PauseWindowText.UnregisterDirtyVerticesCallback(onDirty); hud.PauseWindowPlate.UnregisterDirtyVerticesCallback(onDirty);
            Check("ten frames with the same step redraw nothing", !dirtied);
            long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 200; i++) hud.TickPauseWindow(); });
            Check("... and allocate nothing (" + bytes + " B)", bytes <= 0);
            left = 0f;
            run(.04f);
            Check("the window ends: gone, ULT closes up again", !hud.PauseWindowShown && !hud.PauseWindowPlate.enabled && Mathf.Abs(hud.UltimateLamp.rectTransform.anchoredPosition.x - ultLine) < .01f);
            left = 3f; flying = false;
            run(.3f);
            Check("a lift inside the window: the board returns and the plate goes with the line", hud.LineAmount == 0f && !hud.PauseWindowPlate.enabled);
        }
        finally
        {
            ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas;
            ScoreHud.LampShownSource = shownWas; ScoreHud.LampReadySource = readyWas;
            ScoreHud.WindowLeftSource = null;
            score.pauseCounter = pausesWas;
            Object.DestroyImmediate(root);
        }
    }

    // ---- 3. on real screens ----

    public static readonly string[] Devices = { "and-480x854", "and-720x1280", "flip7-1080x2520", "flip7-cover-948x1048", "desk-1100x800" };

    static void Screens()
    {
        var flyingWas = ScoreHud.FlyingSource; var blockedWas = ScoreHud.FadeBlocked;
        var shownWas = ScoreHud.LampShownSource; var readyWas = ScoreHud.LampReadySource;
        int pausesWas = score.pauseCounter;
        try
        {
            foreach (var id in Devices)
            {
                var device = FitDevice.Find(id);
                string bad = "not staged";
                var screen = new FitScreen { id = "pause-window", scene = "gameS1", gameplayView = true, stage = rig => bad = Stage(rig, device) };
                var shot = ScreenFitRunner.Run(screen, device, null, 0);
                Check(id + " (" + device.w + "x" + device.h + "): the x2 plate is inside the safe area, on the slim line, clear of hearts, pauses, ULT, the level deck, Replay / Home and the boosters" +
                      (shot.error != null ? " -- " + shot.error : bad != null ? " (" + bad + ")" : ""), shot.error == null && bad == null);
            }
        }
        finally
        {
            score.pauseCounter = pausesWas;
            ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas;
            ScoreHud.LampShownSource = shownWas; ScoreHud.LampReadySource = readyWas;
            ScoreHud.WindowLeftSource = null;
        }
    }

    // The worst case: two-digit hearts and pauses, ULT lit, the window running.
    public static string Stage(ScreenFitRig rig, FitDevice device)
    {
        ScreenFitScreens.WorldBase(rig, 1, false);
        score.pauseCounter = 15;
        ScoreHud.FlyingSource = () => true;
        ScoreHud.FadeBlocked = () => false;
        ScoreHud.LampShownSource = () => true;
        ScoreHud.LampReadySource = () => true;
        ScoreHud.WindowLeftSource = () => 3.3f;
        var hud = Object.FindFirstObjectByType<ScoreHud>();
        if (hud == null) return "no board";
        if (hud.PauseWindowPlate == null) return "no plate";
        float t = 500f;
        for (int i = 0; i < 20; i++) { t += .05f; hud.TickStatus(t); hud.TickBoardFade(t, .05f); hud.TickPauseWindow(); }
        hud.TickStatus(t + 2f);
        hud.TickPauseWindow();
        Canvas.ForceUpdateCanvases();
        rig.Sync();
        if (!hud.PauseWindowShown) return "the plate is not shown";

        Vector2 size = ScreenInfo.Size;
        var band = TopBand.FrameFor(ScreenInfo.SafeArea, size);
        Rect board = rig.PixelRect(hud.BoardPanel);
        Rect plate = rig.PixelRect(hud.PauseWindowPlate.rectTransform);
        if (!device.Safe.Contains(new Vector2(plate.xMin + 1f, plate.center.y)) || !device.Safe.Contains(new Vector2(plate.xMax - 1f, plate.center.y))) return "outside the safe area " + plate;
        if (plate.center.y < board.yMax - board.height * .34f) return "not on the line at the board's top " + plate + " of " + board;
        if (PauseQuickActions.ScreenRectFor(band, size).Overlaps(plate)) return "under Replay / Home " + plate;
        for (int i = 0; i < BoosterHud.MaxSlots; i++)
            if (BoosterHud.SlotRect(band, ScreenInfo.SafeArea, size, board, i).Overlaps(plate)) return "under booster slot " + i;
        // the figures it must never cover (a count's box is the row's height: its drawn part is the middle)
        foreach (var icon in new[] { hud.HeartsIcon.rectTransform, hud.PausesIcon.rectTransform })
            if (rig.PixelRect(icon).Overlaps(plate)) return "over " + icon.name;
        Rect pauses = rig.PixelRect(hud.PausesText.rectTransform), hearts = rig.PixelRect(hud.HeartsText.rectTransform), lamp = rig.PixelRect(hud.UltimateLamp.rectTransform);
        if (plate.xMin < pauses.xMax - 3f * rig.PixelRect(hud.BoardPanel).width / 351f) return "over the pause number " + plate + " vs " + pauses;
        if (plate.xMin < hearts.xMax) return "over the hearts";
        if (plate.xMax > lamp.xMin + 1f) return "over ULT " + plate + " vs " + lamp;
        var level = Object.FindFirstObjectByType<LevelBarHud>();
        if (level != null)
        {
            if (level.Back != null && level.Back.enabled && rig.PixelRect(level.Back.rectTransform).Overlaps(plate)) return "over the level bar";
            if (level.Plate != null && level.Plate.enabled && rig.PixelRect(level.Plate.rectTransform).Overlaps(plate)) return "over the LV plate";
        }
        var strip = Object.FindFirstObjectByType<ShotAtomHud>();
        if (strip != null && strip.isActiveAndEnabled)
        {
            var rt = strip.transform as RectTransform;
            if (rt != null && rt.rect.width > 0f && rig.PixelRect(rt).Overlaps(plate)) return "over the upgrade line";
        }
        return null;
    }
}
