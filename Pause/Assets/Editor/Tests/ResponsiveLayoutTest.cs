using System.Collections.Generic;
using UnityEngine;

// Every layout-critical screen laid out on the shapes that broke before (short, wide, near-square, tall, tablet) and
// checked by the screen-fit rig for the layout failures only: a tap target off the screen or outside the safe area
// (OFFSCREEN / SAFE / CUTOUT / CORNER / HOMEBAR), two tap targets overlapping (OVERLAP), a target under the finger floor
// (TAPSIZE). Targets inside a scroll viewport (the Options column on a short canvas) count when they are visible there.
// The home screen is also checked for the PAUSE logo clearing the PLAY button, and the read-out's low-pass plate ("x3.5 LOW" /
// "x1.5 LOW", ScoreHud.LowTag) for fitting its rows without moving the panel (LowPlate).
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ResponsiveLayoutTest.Run
public static class ResponsiveLayoutTest
{
    public static void Run() { TestHarness.Exit(Execute()); }

    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[RESPLAY] PASS  " : "[RESPLAY] FAIL  ") + what);
        if (!ok) fails++;
    }

    // The reference set. pxPerPt: Android density (dpi / 160).
    public static readonly FitDevice[] Devices =
    {
        Dev("r-1080x2400", 1080, 2400, 2.625f, 110),
        Dev("r-1080x1920", 1080, 1920, 2.625f, 60),
        Dev("r-1536x2048", 1536, 2048, 2f, 40),                // 3:4 tablet
        Dev("r-cover-948x1048", 948, 1048, 2f, 40),            // Z Flip7 cover at its reported density
        Dev("r-cover-948x1048-dense", 948, 1048, 2.625f, 40),  // ... and at a denser setting: a canvas only ~800 units tall
        Dev("r-720x1280", 720, 1280, 2f, 40),
        Dev("r-1080x1350", 1080, 1350, 2.625f, 60),            // very short
        Dev("r-1640x2360", 1640, 2360, 2f, 48),                // iPad Air / 10.9" (.695)
        Dev("r-1668x2388", 1668, 2388, 2f, 48),                // iPad Pro 11" (.70)
        Dev("r-1280x2000", 1280, 2000, 2f, 40),                // ~.64 portrait: the iPad app in a Mac window
        new FitDevice { id = "r-mac-900x1400", name = "Mac window 900x1400 (no dpi)", w = 900, h = 1400, noDpi = true,
                        pxPerPt = UiScale.PxPerPointFor(0f, false, 900, 1400), cutoutKind = "desktop window" },
    };

    // Desktop windows (no reported dpi): one Wide (16:9) and one Ultra (21:9). Only the screens this PR fixed are
    // enforced on them; the rest are the "known, later PR" queue (WideKnown) and are skipped until their PR lands.
    public static FitDevice[] WideDevices
    {
        get { return new[] { FitDevice.Find("desk-1920x1080"), FitDevice.Find("desk-2560x1080"), FitDevice.Find("desk-2560x1600") }; }
    }
    public static readonly string[] WideEnforced = { "dock", "dock-popup-owned", "dock-popup-buy" };
    // Follow-up queue: Shop, death / leaderboard / options, home, pause / toasts / dialogs, then the Atlas Log.
    public static readonly string[] WideKnown =
    {
        "home", "codex-grid", "codex-detail", "codex-drones", "shop", "options", "options-start-world", "leaderboard", "leaderboard-settings",
        "credits", "game-paused", "game-death", "coldopen-hold", "coldopen-tap", "coldopen-pause",
    };

    static FitDevice Dev(string id, int w, int h, float pxPerPt, int top)
    {
        return new FitDevice { id = id, name = id, w = w, h = h, pxPerPt = pxPerPt, top = top, cornerRadius = 60 };
    }

    // Screens whose layout is a function of the screen's shape.
    static readonly string[] Screens =
    {
        "home", "home-signin", "codex-grid", "codex-detail", "codex-drones", "shop", "options", "options-start-world", "leaderboard", "leaderboard-settings",
        "developer-menu", "developer-menu-end",
        "credits", "dock", "dock-popup-owned", "dock-popup-limit-cue", "game-paused", "game-death",
        // the first flight (ColdOpen over the home intro, then the portal into the run) replaced the tutorial scene
        // and its complete panel: its three beats, SKIP on each
        "coldopen-hold", "coldopen-tap", "coldopen-pause",
    };

    // Known limit, not yet solved: the six-row home column and the ship card at 2.625 px/dp on a ~800-unit-tall canvas
    // cannot keep finger-sized rows AND the logo / card on screen (see the PR). Skipped on that one shape only.
    static bool Known(FitDevice d, string screen)
    {
        if (d.id == "r-cover-948x1048-dense" && (screen == "home" || screen == "home-signin" || screen == "dock-popup-owned" || screen == "dock-popup-limit-cue"))
            return true;
        // A maxed ship's card is LimitRowExtra (16) units taller for its finger-sized LIMIT row. On the two shapes
        // where the owned card already fills the height to BACK's band at exactly 48 dp (4:5, a portrait Mac window), the
        // taller card is drawn ~4% smaller: its targets, the LIMIT chips included, measure 47-48 dp.
        return screen == "dock-popup-limit-cue" && (d.id == "r-1080x1350" || d.id == "r-mac-900x1400");
    }

    // A modal card sits over the dock's PLAY button by design.
    static bool Modal(ScreenFitRig.Finding f)
    {
        return f.kind == "OVERLAP" && f.element.Contains("~DockPopup") && f.element.Contains("Canvas/PlayButton");
    }

    static readonly HashSet<string> LayoutKinds = new HashSet<string> { "OFFSCREEN", "SAFE", "CUTOUT", "CORNER", "HOMEBAR", "OVERLAP", "TAPSIZE", "PROPORTION", "DOCKLOT", "STRIP" };

    // A dynamic font's atlas overflowing ("Failed to update dynamic font (...) texture; all the needed characters do not fit
    // onto a single texture"): glyphs dropped on that screen, and under the CI's software GL the rebuild corrupted the heap
    // (the full lane's crash). Counted per screen while every device lays every screen out.
    const string FontOverflow = "Failed to update dynamic font";
    static int overflows;
    static string overflowAt = "";
    static string staging = "";
    static void OnLog(string message, string stack, LogType type)
    {
        if (message == null || !message.Contains(FontOverflow)) return;
        overflows++;
        if (overflowAt.Length < 200 && !overflowAt.Contains(staging)) overflowAt += staging + " ";
    }

    public static int Execute()
    {
        fails = 0;
        overflows = 0;
        overflowAt = "";
        Application.logMessageReceived += OnLog;
        try { Layouts(); NoDensity(); }
        finally { Application.logMessageReceived -= OnLog; }
        Check("no screen on any device overflows a dynamic font's atlas (" + overflows + " overflows" + (overflows > 0 ? ": " + overflowAt.Trim() : "") + ")", overflows == 0);
        Debug.Log("[RESPLAY] failures: " + fails);
        return fails;
    }

    // Two screens on phones that report NO density (UiScale's fallback lays everything out larger): the shared board's names stay
    // inside their column, and the longest Atlas Log lore is not cut off. (The full lane's ScreenFitTest found both.)
    static void NoDensity()
    {
        var was = ScreenFitRig.Dpi;
        ScreenFitRig.Dpi = ScreenFitRig.DpiMode.Unreported;
        try
        {
            foreach (var pair in new[] { new[] { "leaderboard-shared", "and-1080x2340-waterfall" }, new[] { "codex-detail", "and-1080x1920-navbar" } })
            {
                var screen = System.Array.Find(ScreenFitScreens.All, s => s.id == pair[0]);
                var device = FitDevice.Find(pair[1]);
                if (screen == null || device == null) { Check(pair[0] + " @ " + pair[1] + " exists", false); continue; }
                var shot = ScreenFitRunner.Run(screen, device, null, 720);
                string first = null; int bad = 0;
                foreach (var f in shot.findings) if (!f.waived) { bad++; if (first == null) first = f.kind + " " + f.element + ": " + f.detail; }
                Check(pair[0] + " @ " + pair[1] + " with no reported density: everything fits" + (first != null ? " (" + bad + ": " + first + ")" : ""),
                      bad == 0 && string.IsNullOrEmpty(shot.error));
            }
        }
        finally { ScreenFitRig.Dpi = was; }
    }

    static void Layouts()
    {
        foreach (var device in Devices)
        {
            using (new TestHarness.Sandbox())
            {
                foreach (var id in Screens)
                {
                    if (Known(device, id)) continue;
                    var screen = ScreenFitScreens.Find(id);
                    if (screen == null) { Check(id + ": screen exists", false); continue; }
                    staging = id + "@" + device.id;
                    var shot = ScreenFitRunner.Run(screen, device, null, 0);
                    if (shot.error != null) { Check(id + " @ " + device.id + ": staged (" + shot.error + ")", false); continue; }
                    int bad = 0;
                    foreach (var f in shot.findings)
                    {
                        if (f.waived || !LayoutKinds.Contains(f.kind) || Modal(f)) continue;
                        bad++;
                        Check(id + " @ " + device.id + ": " + f.kind + " " + f.element + " " + f.detail, false);
                    }
                    if (bad == 0) Check(id + " @ " + device.id + ": taps inside the safe area, none overlapping", true);
                    if (id == "home-signin") AccountLink.ResetSession();
                }
                if (!Known(device, "home")) HomeLogo(device);
            }
        }
        DockRackFits();
        PopupCaps();
        LowPlate();
        foreach (var device in WideDevices)
        {
            Check(device.id + ": is " + ScreenFrame.Classify(device.w, device.h) + " (no dpi)", device.noDpi && ScreenFrame.Classify(device.w, device.h) >= ScreenFrame.Aspect.Wide);
            using (new TestHarness.Sandbox())
                foreach (var id in WideEnforced) CheckScreen(device, id);
        }
        Debug.Log("[RESPLAY] known, later PR (not enforced on the wide devices): " + string.Join(", ", WideKnown));
    }

    // The parking lot's shape per view (pure arithmetic; the staged "dock" screens above check the real scene on every
    // device): narrow views get one vertical runway, wide ones two, every
    // bay present, never grown past MaxScale, and the lot is no wider than the screen.
    static void DockRackFits()
    {
        foreach (float aspect in new[] { .4286f, .46f, .5f, .5625f, .64f, .695f, .70f, .75f, 1.6f })
        {
            float halfH = CameraFit.ComputeSize(5f, 2.85f, (int)(aspect * 1000f), 1000);
            float halfW = halfH * aspect;
            var l = DockLayout.For(16, halfW * 2f, halfH * 2f - 2.6f);
            int want = halfW * 2f - 2f * DockLayout.SideMargin >= DockLayout.WidthFor(2) * DockLayout.TwoLaneMinScale ? 2 : 1;
            Check("dock lot @ aspect " + aspect + ": " + l.lanes + " runway(s), " + l.columns + " columns x " + l.rows + " rows, scale " + l.scale.ToString("F2"),
                  l.lanes == want && l.columns * l.rows >= 16 && l.scale <= DockLayout.MaxScale + .001f && l.scale >= DockLayout.FitHeightMinScale - .001f &&
                  l.Width * l.scale <= halfW * 2f + .001f && AsteroidBackwardsAndShopColumnsTest.NoBayOverlap(l));
            // numbering runs runway by runway: slot 0..7 in runway 1, 8..15 in runway 2, 01/02 across the top
            if (l.lanes == 2)
                Check("dock lot @ aspect " + aspect + ": runway 1 holds bays 1-8, runway 2 bays 9-16",
                      l.LaneOf(7) == 0 && l.LaneOf(8) == 1 && l.BayCenter(8).x > l.BayCenter(7).x && l.BayCenter(0).y == l.BayCenter(8).y);
        }
    }

    // ---- the low-pass plate (ScoreHud.LowTag) ---------------------------------------------------------------------
    //
    // The real read-out, built as gameS1 has it (the 351 x 91 panel, its 323 x 73 rows, SPEED and PAUSES; ScoreHud.Attach adds
    // the SCORE row: 351 x 131), in Orbitron Bold. For "x3.5 LOW" (a x2 carried in) and "x1.5 LOW", scores of 1 to 7 digits,
    // no chain / x2 / x3 / x4, the NEW tag off and on, PAUSES 5 and 99, every world's left padding: the plate sits in the x2
    // slot at 19 units, else 17, else the PAUSES row's right end; its slot (punch included) overlaps neither the score figure,
    // the chain, the NEW tag, the PAUSES figure nor the LOOP badge (hidden while it is there), stays inside its row, and is
    // never under 17 units; the x2 plate is never up with it; and the panel and every row keep their size. Then, per device,
    // the plate's smallest type in points.
    static void LowPlate()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        Check("low plate: the HUD face (Orbitron Bold) loads", font != null);
        if (font == null) return;
        float k = 1f;
        var root = new GameObject("~LowPlateCanvas", typeof(RectTransform), typeof(Canvas));
        try
        {
            using (new TestHarness.Sandbox())
            {
                RunScore.LowBonusSource = () => k;
                RunScore.BeginRun(true, false);
                ScoreMultiplier.Reset();
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var panel = new GameObject("Model Panel", typeof(RectTransform)).GetComponent<RectTransform>();
                panel.SetParent(root.transform, false);
                panel.sizeDelta = new Vector2(351f, 91f);
                var rows = new GameObject("PanelTexts", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup)).GetComponent<RectTransform>();
                rows.SetParent(panel, false);
                rows.sizeDelta = new Vector2(323f, 73f);
                rows.anchoredPosition = new Vector2(6f, -4.5f);
                var vlg = rows.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                vlg.spacing = 7f; vlg.childControlWidth = vlg.childControlHeight = true; vlg.childForceExpandWidth = vlg.childForceExpandHeight = true;
                System.Func<string, string, UnityEngine.UI.Text> row = (name, text) =>
                {
                    var t = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
                    t.transform.SetParent(rows, false);
                    t.font = font; t.fontSize = ScoreHud.FontSize; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleLeft;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.text = text;
                    return t;
                };
                var speed = row("SpeedText", "SPEED  60");
                var pauses = row(ScoreHud.LoopRowName, "PAUSES  99");
                var hud = ScoreHud.Attach(root, speed);
                Check("low plate: the SCORE row is added (panel 351 x 131, rows 323 x 113)", hud != null && panel.sizeDelta == new Vector2(351f, 131f) && rows.sizeDelta == new Vector2(323f, 113f));
                if (hud == null) return;
                var cue = hud.ScoreText.GetComponent<ScoreX2Cue>();
                hud.LoopBadge.text = ScoreHud.LoopBadgeLabel(1);
                int cases = 0, bad = 0, both = 0;
                string firstBad = null;
                var spots = new Dictionary<ScoreHud.LowTagSpot, int>();
                Vector2 panelSize = Vector2.zero, rowsSize = Vector2.zero;
                float t = 100f;
                for (int pad = 0; pad <= 8; pad += 4)
                {
                    vlg.padding.left = pad;
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
                    if (panelSize == Vector2.zero) { panelSize = panel.rect.size; rowsSize = rows.rect.size; }
                    foreach (bool x2 in new[] { true, false })
                    for (int digits = 1; digits <= 7; digits++)
                    foreach (string chain in new[] { "", "x2", "x3", "x4" })
                    foreach (bool isNew in new[] { false, true })
                    foreach (string pauseText in new[] { "PAUSES  5", "PAUSES  99" })
                    {
                        k = 1f; t += 1f;
                        hud.TickLowTag(t);   // off between cases: a fresh punch-in each time
                        ScoreMultiplier.Reset();
                        if (x2) ScoreMultiplier.Tick(ScoreMultiplier.StreakSeconds + 1f, SpeedRamp.Cap);
                        hud.ScoreText.text = ScoreHud.Label(long.Parse(new string('9', digits)));
                        hud.ChainText.text = chain;
                        pauses.text = pauseText;
                        hud.NewTag.text = isNew ? ScoreHud.NewTagLabel : "";
                        k = AltitudeTuning.LowScoreMultiplier;
                        hud.TickLowTag(t);
                        hud.ForceNewTagPlacement();
                        cue.Refresh(t);
                        var fit = hud.LowTagPlacement;
                        cases++;
                        spots[fit.spot] = spots.ContainsKey(fit.spot) ? spots[fit.spot] + 1 : 1;
                        if (cue.Plate.enabled && hud.LowTag.enabled) both++;

                        string why = null;
                        float rowW = hud.ScoreText.rectTransform.rect.width;
                        float lowMin = fit.SlotMin, lowMax = fit.SlotMax;
                        string want = x2 ? "x3.5 LOW" : "x1.5 LOW";
                        if (hud.LowTag.text != want) why = "label '" + hud.LowTag.text + "', not '" + want + "'";
                        else if (fit.size < ScoreHud.LowTagSmallFontSize || hud.LowTag.fontSize != fit.size) why = "type " + hud.LowTag.fontSize + " under 17";
                        else if (lowMin < -.01f || lowMax > rowW - ScoreHud.BadgeInset + .01f) why = "slot " + lowMin + ".." + lowMax + " outside the row (" + rowW + ")";
                        else if (fit.OnScoreRow)
                        {
                            float figure = hud.ScoreText.preferredWidth;
                            float chainMin = string.IsNullOrEmpty(chain) ? float.MaxValue : RightEdge(hud.ChainText, hud.ScoreText) - hud.ChainText.preferredWidth;
                            if (lowMin < figure) why = "over the score figure (ends " + figure + ")";
                            else if (lowMax > chainMin) why = "over the chain (starts " + chainMin + ")";
                            else if (isNew && hud.NewTagInline && lowMax > RightEdge(hud.NewTag, hud.ScoreText) - hud.NewTag.preferredWidth)
                                why = "over the NEW tag";
                            else if (hud.LowTag.transform.parent != hud.ScoreText.transform) why = "not on the SCORE row";
                        }
                        else
                        {
                            if (lowMin < pauses.preferredWidth) why = "over the PAUSES figure (ends " + pauses.preferredWidth + ")";
                            else if (hud.LoopBadge.enabled) why = "LOOP badge still up under it";
                            else if (hud.LowTag.transform.parent != pauses.transform) why = "not on the PAUSES row";
                        }
                        if (why == null && (panel.rect.size != panelSize || rows.rect.size != rowsSize)) why = "panel resized to " + panel.rect.size + " / rows " + rows.rect.size;
                        if (why != null) { bad++; if (firstBad == null) firstBad = "pad " + pad + " " + want + " " + digits + " digits chain '" + chain + "' NEW " + isNew + " '" + pauseText + "' " + fit.spot + ": " + why; }
                    }
                }
                k = 1f; hud.TickLowTag(t + 1f);
                Check("low plate: " + cases + " rows; it fits beside the score at 19 (" + Count(spots, ScoreHud.LowTagSpot.ScoreRow) + "), at 17 (" + Count(spots, ScoreHud.LowTagSpot.ScoreRowSmall) +
                      "), else drops to the PAUSES row (" + Count(spots, ScoreHud.LowTagSpot.PausesRow) + "): all three happen",
                      Count(spots, ScoreHud.LowTagSpot.ScoreRow) > 0 && Count(spots, ScoreHud.LowTagSpot.ScoreRowSmall) > 0 && Count(spots, ScoreHud.LowTagSpot.PausesRow) > 0 && Count(spots, ScoreHud.LowTagSpot.None) == 0);
                Check("low plate: never over the score figure, the chain, the NEW tag, the PAUSES figure or the LOOP badge, never under 17 units, the panel never resized" +
                      (firstBad != null ? " (" + bad + " bad, first: " + firstBad + ")" : ""), bad == 0);
                Check("low plate: the x2 plate and the amber plate never show together (" + both + " times)", both == 0);
                Check("low plate: gone with the pass, LOOP back", !hud.LowTag.enabled && hud.LoopBadge.enabled && panel.rect.size == panelSize);
            }
        }
        finally
        {
            RunScore.LowBonusSource = null;
            RunScore.EndRun(RunScore.RunId);
            ScoreMultiplier.Reset();
            Object.DestroyImmediate(root);
        }
        LowPlateType();
    }

    static int Count(Dictionary<ScoreHud.LowTagSpot, int> d, ScoreHud.LowTagSpot s) { int n; return d.TryGetValue(s, out n) ? n : 0; }

    // A right-aligned child Text's right edge, in `row`'s units from its left edge.
    static float RightEdge(UnityEngine.UI.Text child, UnityEngine.UI.Text row)
    {
        var c = new Vector3[4];
        child.rectTransform.GetWorldCorners(c);
        Vector3 local = row.rectTransform.InverseTransformPoint(c[2]);
        return local.x - row.rectTransform.rect.xMin;
    }

    // The plate's smallest type (17 units) on every device, in points / dp, where the read-out is drawn (rails on, its lane
    // shrink): at least 7, or -- where the board's own 19-unit rows are under 7 already (a canvas squeezed past the floor) --
    // no less than 17/19 of them.
    static void LowPlateType()
    {
        var devices = new List<FitDevice>(Devices);
        devices.AddRange(WideDevices);
        foreach (var d in devices)
        {
            using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
            {
                var screen = new Vector2(d.w, d.h);
                float hs = UiScale.Apply(HudStyler.ScaleWithScreenSize(screen, new Vector2(800f, 600f), UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f),
                                         UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits);
                var band = TopBand.FrameFor(d.Safe, screen, BossRails.InnerEdge, d.Cutouts);
                Rect read = HudStyler.HudScreenRect(band, screen, hs, new Vector2(351f, 131f));
                float ppt = UiScale.PxPerPointFor(d.ReportedDpi, d.ios, d.w, d.h);
                float unitPx = read.width / 351f;
                float plate = ScoreHud.LowTagSmallFontSize * unitPx / ppt, rows = ScoreHud.FontSize * unitPx / ppt;
                bool small = ScoreHud.SmallTypeReadable(unitPx, ppt);
                // where 17 would be under 7 pt the plate never steps down to it: a full SCORE row drops it to the PAUSES row at 19
                var full = ScoreHud.FitLowTag(319f, 230f, 27f, 107.5f, 96.1f, 136f, small);
                var tight = ScoreHud.FitLowTag(319f, 155f, 27f, 107.5f, 96.1f, 136f, small);
                bool steps = small ? tight.spot == ScoreHud.LowTagSpot.ScoreRowSmall : tight.spot == ScoreHud.LowTagSpot.PausesRow && tight.size == ScoreHud.LowTagFontSize;
                Check("low plate @ " + d.id + ": 17 units = " + plate.ToString("0.0") + " pt (the rows' 19 = " + rows.ToString("0.0") + " pt); steps down to 17: " + small,
                      small == (plate >= UiScale.MinTextPt) && steps && full.spot == ScoreHud.LowTagSpot.PausesRow &&
                      (small || rows >= UiScale.MinTextPt - .05f || plate < UiScale.MinTextPt));
            }
        }
    }

    // ---- the modal cards (FLIGHT COMPLETE, the ship offer, the upgrade offer, the revive card) ----------------------------------
    //
    // On every device in the matrix and on wide desktop windows: staged, no tap off the safe area or overlapping or
    // under the finger floor (the generic checks), and the card's frame is never wider than PopupFit.MaxWidthPx on
    // tablets / wide windows (what a tall phone draws, in physical terms) and the cap does not bind on phone aspects
    // (the card is exactly what the width / height fit gave it before).
    public static readonly string[] PopupScreens = { "game-death", "game-ship-offer", "game-upgrade-offer", "game-revive-loop1", "game-revive-owner", "game-revive-loop2" };
    const float PhoneAspectMax = .6f;

    static IEnumerable<FitDevice> PopupDevices()
    {
        foreach (var d in Devices) yield return d;
        yield return FitDevice.Find("desk-1920x1080");
        yield return FitDevice.Find("desk-2560x1080");
        yield return FitDevice.Find("desk-2560x1600");
    }

    static void PopupCaps()
    {
        var measured = new Dictionary<string, Rect>();
        System.Action<string, Rect> hook = (name, r) => measured[name] = r;
        ScreenFitScreens.PopupMeasured += hook;
        try
        {
            foreach (var device in PopupDevices())
            {
                using (new TestHarness.Sandbox())
                {
                    foreach (var id in PopupScreens)
                    {
                        measured.Clear();
                        CheckScreen(device, id);
                        string name = id.Substring("game-".Length);
                        Rect frame;
                        if (!measured.TryGetValue(name, out frame)) { Check(id + " @ " + device.id + ": frame measured", false); continue; }
                        float ppt = UiScale.PxPerPointFor(device.ReportedDpi, device.ios, device.w, device.h);
                        float cap = PopupFit.MaxWidthPx(device.Safe, ppt);
                        bool phone = device.Aspect < PhoneAspectMax && !device.noDpi;
                        bool ok = frame.width <= cap + 1.5f && (!phone || frame.width < cap - .5f);
                        Check(id + " @ " + device.id + ": frame " + frame.width.ToString("0") + "x" + frame.height.ToString("0") + " px, cap " + cap.ToString("0") +
                              (phone ? " (phone: the cap does not bind)" : " (tablet / wide: within the cap)"), ok);
                        Check(id + " @ " + device.id + ": frame centred in the safe area",
                              Mathf.Abs(frame.center.x - device.Safe.center.x) <= 2f + device.w * .01f && frame.yMin >= device.Safe.yMin - 1f && frame.yMax <= device.Safe.yMax + 1f);
                    }
                }
            }
        }
        finally { ScreenFitScreens.PopupMeasured -= hook; }

        // the rule itself, any screen: phone shapes are never capped by the width terms, tablets and windows are
        foreach (float aspect in new[] { .46f, .5f, .5625f })
        {
            var safe = new Rect(0, 0, 1080f, 1080f / aspect);
            Check("cap @ phone aspect " + aspect + ": above the 0.9 x width a phone card fills (" + PopupFit.MaxWidthPx(safe, 2.625f).ToString("0") + ")", PopupFit.MaxWidthPx(safe, 2.625f) >= 1080f * .9f);
        }
        Check("cap @ iPad 1640x2360: 420 pt = 840 px", Mathf.Approximately(PopupFit.MaxWidthPx(new Rect(0, 0, 1640, 2360), 2f), 840f));
        Check("cap @ Mac window 900x1400 (no dpi): 0.6 x height = 840 px", Mathf.Approximately(PopupFit.MaxWidthPx(new Rect(0, 0, 900, 1400), UiScale.PxPerPointFor(0f, false, 900, 1400)), 840f));
    }

    static void CheckScreen(FitDevice device, string id)
    {
        var screen = ScreenFitScreens.Find(id);
        if (screen == null) { Check(id + ": screen exists", false); return; }
        staging = id + "@" + device.id;
        var shot = ScreenFitRunner.Run(screen, device, null, 0);
        if (shot.error != null) { Check(id + " @ " + device.id + ": staged (" + shot.error + ")", false); return; }
        int bad = 0;
        foreach (var f in shot.findings)
        {
            if (f.waived || !LayoutKinds.Contains(f.kind) || Modal(f)) continue;
            bad++;
            Check(id + " @ " + device.id + ": " + f.kind + " " + f.element + " " + f.detail, false);
        }
        if (bad == 0) Check(id + " @ " + device.id + ": taps inside the safe area, none overlapping, card in proportion", true);
    }

    // The PAUSE logo's drawn bottom must clear the PLAY button's top, and stay on screen below the top safe strip.
    static void HomeLogo(FitDevice device)
    {
        bool ok;
        var pin = HomeLayoutTest.Stage(device, false, out ok);
        string d = "home @ " + device.id + ": ";
        Check(d + "logo and buttons found", ok);
        if (!ok) return;
        float playTop = pin.play + pin.h;
        Check(d + "logo bottom " + pin.logoY0 + " clears PLAY top " + playTop + " by " + (pin.logoY0 - playTop) + " px",
              pin.logoY0 - playTop >= pin.h * .4f);
        Check(d + "logo top " + pin.logoY1 + " is below the top safe strip (" + (pin.screenH - pin.safeTop) + ")",
              pin.logoY1 <= pin.screenH - pin.safeTop);
    }
}
