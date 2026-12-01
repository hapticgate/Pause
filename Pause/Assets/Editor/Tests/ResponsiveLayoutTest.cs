using System.Collections.Generic;
using UnityEngine;

// Every layout-critical screen laid out on the shapes that broke before (short, wide, near-square, tall, tablet) and
// checked by the screen-fit rig for the layout failures only: a tap target off the screen or outside the safe area
// (OFFSCREEN / SAFE / CUTOUT / CORNER / HOMEBAR), two tap targets overlapping (OVERLAP), a target under the finger floor
// (TAPSIZE). Targets inside a scroll viewport (the Options column on a short canvas) count when they are visible there.
// The home screen is also checked for the PAUSE logo clearing the PLAY button, and the run HUD's "x1.5 LOW" tag for sitting on
// the right, clear of the drone coins and every other HUD piece (LowTagClear).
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
    // Follow-up queue: Shop, death / leaderboard / options, home, pause / toasts / dialogs, then the Codex.
    public static readonly string[] WideKnown =
    {
        "home", "codex-grid", "codex-detail", "shop", "options", "options-start-world", "leaderboard", "leaderboard-settings",
        "credits", "game-paused", "game-death", "coldopen-hold", "coldopen-tap", "coldopen-pause",
    };

    static FitDevice Dev(string id, int w, int h, float pxPerPt, int top)
    {
        return new FitDevice { id = id, name = id, w = w, h = h, pxPerPt = pxPerPt, top = top, cornerRadius = 60 };
    }

    // Screens whose layout is a function of the screen's shape.
    static readonly string[] Screens =
    {
        "home", "home-signin", "codex-grid", "codex-detail", "shop", "options", "options-start-world", "leaderboard", "leaderboard-settings",
        "credits", "dock", "dock-popup-owned", "game-paused", "game-death",
        // the first flight (ColdOpen over the home intro, then the portal into the run) replaced the tutorial scene
        // and its complete panel: its three beats, SKIP on each
        "coldopen-hold", "coldopen-tap", "coldopen-pause",
    };

    // Known limit, not yet solved: the six-row home column and the ship card at 2.625 px/dp on a ~800-unit-tall canvas
    // cannot keep finger-sized rows AND the logo / card on screen (see the PR). Skipped on that one shape only.
    static bool Known(FitDevice d, string screen)
    {
        return d.id == "r-cover-948x1048-dense" && (screen == "home" || screen == "home-signin" || screen == "dock-popup-owned");
    }

    // A modal card sits over the dock's PLAY button by design.
    static bool Modal(ScreenFitRig.Finding f)
    {
        return f.kind == "OVERLAP" && f.element.Contains("~DockPopup") && f.element.Contains("Canvas/PlayButton");
    }

    static readonly HashSet<string> LayoutKinds = new HashSet<string> { "OFFSCREEN", "SAFE", "CUTOUT", "CORNER", "HOMEBAR", "OVERLAP", "TAPSIZE", "PROPORTION", "DOCKLOT" };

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
        try { Layouts(); }
        finally { Application.logMessageReceived -= OnLog; }
        Check("no screen on any device overflows a dynamic font's atlas (" + overflows + " overflows" + (overflows > 0 ? ": " + overflowAt.Trim() : "") + ")", overflows == 0);
        Debug.Log("[RESPLAY] failures: " + fails);
        return fails;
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
        LowTagClear();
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

    // ---- the "x1.5 LOW" tag (ScoreHud.LowTag) -----------------------------------------------------------------
    //
    // It used to hang under the read-out's left edge, over the drone coins. On every device in the matrix and the wide
    // desktop windows, with and without the rails, under every world's board frame: its slot (the 1.4x punch included)
    // is inside the safe area and the band, on the right-hand side (centre right of the lane's middle, wholly right of or
    // below the coin row and its pips), and overlaps none of: the read-out and its painted frame, any coin slot or mode pip
    // (one row at every drone count, both rows), the Replay / Home buttons, the boss chip (reserved, up or not) and every
    // booster slot. All rects are built here from the HUD pieces' own layout code, not from ScoreHud's obstacle list.
    static void LowTagClear()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        Check("low tag: the HUD face (Orbitron Bold) loads for measuring", font != null);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        string label = ScoreHud.LowTagLabel(AltitudeTuning.LowScoreMultiplier);
        var devices = new List<FitDevice>(Devices);
        devices.AddRange(WideDevices);
        int cases = 0;
        foreach (var d in devices)
        {
            int bad = 0;
            string firstBad = null;
            var spots = new HashSet<string>();
            using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
            {
                var screen = new Vector2(d.w, d.h);
                Rect safe = d.Safe;
                float hs = UiScale.Apply(HudStyler.ScaleWithScreenSize(screen, new Vector2(800f, 600f), UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f),
                                         UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits);
                var size = new Vector2((WorldBanner.Measure(font, label, ScoreHud.LowTagFontSize, hs) + ScoreHud.LowTagPadUnits) * hs, ScoreHud.LowTagHeightUnits * hs);
                foreach (float rail in new[] { 0f, BossRails.InnerEdge })
                for (int world = 0; world < HudSkin.WorldCount; world++)
                {
                    var band = TopBand.FrameFor(safe, screen, rail, d.Cutouts, world);
                    Rect hud = HudStyler.HudScreenRect(band, screen, hs, new Vector2(351f, 131f + ScoreHud.RowStep));
                    ScoreHud.LowTagSpot spot;
                    Rect slot = ScoreHud.LowTagSlot(band, safe, screen, hud, world, size, out spot);
                    Rect rest = ScoreHud.LowTagRestRect(slot, size);
                    spots.Add(spot.ToString());
                    cases++;

                    var others = new List<KeyValuePair<string, Rect>>();
                    others.Add(new KeyValuePair<string, Rect>("read-out", Rect.MinMaxRect(hud.xMin, hud.yMin - HudStyler.BoardVisibleBottomPx(hud, world), hud.xMax, hud.yMax)));
                    var row = ShotAtomHud.Compute(band, safe, screen, hud, world, 1);
                    float coinsRight = float.MinValue, coinsBottom = float.MaxValue;
                    for (int i = 0; i < ShotAtomHud.Columns; i++)
                    {
                        Rect c = ShotAtomHud.SlotRect(row, i);
                        others.Add(new KeyValuePair<string, Rect>("coin " + i, c));
                        coinsRight = Mathf.Max(coinsRight, c.xMax); coinsBottom = Mathf.Min(coinsBottom, c.yMin);
                    }
                    for (int p = 0; p < DroneSquad.MaxSlots; p++)
                    {
                        Rect c = ShotAtomHud.PipRect(row, screen, p);
                        others.Add(new KeyValuePair<string, Rect>("pip " + p, c));
                        coinsRight = Mathf.Max(coinsRight, c.xMax); coinsBottom = Mathf.Min(coinsBottom, c.yMin);
                    }
                    others.Add(new KeyValuePair<string, Rect>("replay", PauseQuickActions.ButtonScreenRect(band, screen, 0)));
                    others.Add(new KeyValuePair<string, Rect>("home", PauseQuickActions.ButtonScreenRect(band, screen, 1)));
                    others.Add(new KeyValuePair<string, Rect>("quick actions", PauseQuickActions.ScreenRectFor(band, screen)));
                    others.Add(new KeyValuePair<string, Rect>("boss chip", BossWarningHud.ComputeLayout(safe, screen, hud, band).chip));
                    for (int b = 0; b < BoosterHud.MaxSlots; b++)
                        others.Add(new KeyValuePair<string, Rect>("booster " + b, BoosterHud.SlotRect(band, safe, screen, hud, b)));

                    string why = null;
                    foreach (var o in others)
                        if (o.Value.width > 0f && o.Value.height > 0f && slot.Overlaps(o.Value)) { why = "overlaps " + o.Key + " " + o.Value; break; }
                    if (why == null && !(slot.xMin >= safe.xMin - .5f && slot.xMax <= safe.xMax + .5f && slot.yMin >= safe.yMin - .5f && slot.yMax <= safe.yMax + .5f))
                        why = "outside the safe area " + safe;
                    if (why == null && !(slot.xMin >= band.left - .5f && slot.xMax <= band.right + .5f))
                        why = "outside the band " + band.left + ".." + band.right;
                    if (why == null && !(slot.center.x >= (band.left + band.right) * .5f))
                        why = "not on the right-hand side (centre " + slot.center.x + ")";
                    if (why == null && !(slot.xMin >= coinsRight || slot.yMax <= coinsBottom))
                        why = "neither right of the coins (" + coinsRight + ") nor below them (" + coinsBottom + ")";
                    if (why == null && !(rest.xMin >= slot.xMin - .01f && rest.xMax <= slot.xMax + .01f && rest.yMin >= slot.yMin - .01f && rest.yMax <= slot.yMax + .01f))
                        why = "rest rect " + rest + " outside its slot";
                    if (why != null) { bad++; if (firstBad == null) firstBad = "rail " + rail + " world " + world + " " + spot + " slot " + slot + ": " + why; }
                }
            }
            Check("low tag @ " + d.id + ": on the right, clear of the coins, pips, read-out, Replay/Home, boss chip and boosters, in the safe area (" +
                  string.Join("/", new List<string>(spots).ToArray()) + ")" + (firstBad != null ? " FIRST BAD " + firstBad : ""), bad == 0);
        }
        Check("low tag: " + cases + " layouts checked", cases > 0);
    }

    // ---- the modal cards (FLIGHT COMPLETE, the ship offer, the upgrade offer) ----------------------------------
    //
    // On every device in the matrix and on wide desktop windows: staged, no tap off the safe area or overlapping or
    // under the finger floor (the generic checks), and the card's frame is never wider than PopupFit.MaxWidthPx on
    // tablets / wide windows (what a tall phone draws, in physical terms) and the cap does not bind on phone aspects
    // (the card is exactly what the width / height fit gave it before).
    public static readonly string[] PopupScreens = { "game-death", "game-ship-offer", "game-upgrade-offer" };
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
