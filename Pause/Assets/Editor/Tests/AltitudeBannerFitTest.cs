using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// THE ALTITUDE BANNERS FIT THE SCREEN (docs/altitude-change.md, WorldBanner): every banner the altitude change shows --
// "DESCENDING", "ASCENDING", "ALTITUDE RESTORED", both low-boss worlds' denied-climb line (alarm style, with and without
// reduced motion) and a worst-case low-pass tally (9-digit score, 4-digit dust) -- is laid out by WorldBanner.Layout so
// that the card, slab border and type included, at every pose of its intro (the 1.12 overshoot, the 1.35 pop, the
// alarm's slam and jitter), stays inside the safe area with WorldBanner.SafeMargin to spare, on an iPhone 15 (its real
// insets), 1080x1920, 1080x2520, 1080x2640, an iPad (portrait) and a landscape-ish 2400x1080. The type stays at or above
// the readable floor and grows with the screen; the "x1.5 LOW" score tag stays inside the safe area, on the right, clear of the drone coins; and a short
// classic banner ("FROST") keeps its old size on 1080x1920 (56 units, the 88-unit slab, text + 140 wide, 170 up).
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeBannerFitTest.Run
public static class AltitudeBannerFitTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BANNERFIT] PASS  " : "[BANNERFIT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    struct Device
    {
        public string name;
        public int w, h;
        public Rect safe;
        public float dpi;
        public bool ios;
        public Device(string name, int w, int h, Rect safe, float dpi, bool ios) { this.name = name; this.w = w; this.h = h; this.safe = safe; this.dpi = dpi; this.ios = ios; }
    }

    static readonly Device[] Devices =
    {
        // iPhone 15: 393x852 pt @3x; safe area insets 59 pt top (Dynamic Island), 34 pt bottom (home indicator).
        new Device("iPhone 15 1179x2556", 1179, 2556, new Rect(0, 102, 1179, 2556 - 177 - 102), 460f, true),
        new Device("1080x1920", 1080, 1920, new Rect(0, 0, 1080, 1920), 420f, false),
        new Device("1080x2520", 1080, 2520, new Rect(0, 0, 1080, 2520 - 96), 400f, false),
        new Device("1080x2640", 1080, 2640, new Rect(0, 63, 1080, 2640 - 63 - 120), 400f, false),
        // iPad Pro 12.9": 1024x1366 pt @2x; 24 pt status bar, 20 pt home indicator.
        new Device("iPad 2048x2732", 2048, 2732, new Rect(0, 40, 2048, 2732 - 48 - 40), 264f, true),
        new Device("landscape 2400x1080", 2400, 1080, new Rect(96, 0, 2400 - 192, 1080), 400f, false),
    };

    struct Case
    {
        public string text;
        public WorldBanner.Style style;
        public Case(string text, WorldBanner.Style style) { this.text = text; this.style = style; }
    }

    static List<Case> Banners()
    {
        var list = new List<Case>
        {
            new Case(AltitudeTuning.WarnBanner, WorldBanner.Style.Classic),
            new Case(AltitudeTuning.AscendBanner, WorldBanner.Style.Classic),
            new Case(AltitudeTuning.RestoredBanner, WorldBanner.Style.Classic),
            new Case(AltitudeChange.TallyLine(123456789L, 9999), WorldBanner.Style.Classic),
        };
        foreach (string w in new[] { "Desert", "Tide" })
            list.Add(new Case(AltitudeTuning.LockBanner(w), AltitudeChange.BannerStyle(AltitudeTuning.LockBanner(w))));
        return list;
    }

    static Font font;

    public static int Execute()
    {
        fails = 0;
        bool savedReduced = WorldBanner.ReducedMotion;
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        try
        {
            Check("the banner face (Orbitron Bold) loads for measuring", font != null);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Copy();
            foreach (var screen in Devices)
            {
                WorldBanner.ReducedMotion = false;
                AllFit(screen);
                WorldBanner.ReducedMotion = true;
                AllFit(screen);
                WorldBanner.ReducedMotion = false;
                LowTag(screen);
            }
            Scales();
            Classic();
        }
        finally
        {
            WorldBanner.ReducedMotion = savedReduced;
        }
        Debug.Log("[BANNERFIT] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    static WorldBanner.Fit LayoutOn(Device screen, string text, WorldBanner.Style style)
    {
        using (ScreenInfo.Override(screen.w, screen.h, screen.safe, null, screen.dpi, screen.ios))
            return WorldBanner.Layout(text, style, ScreenInfo.Size, ScreenInfo.SafeArea, font);
    }

    static string Show(string s) { return s.Replace("\n", " / "); }

    // The copy: short, two lines where it is long, and the alarm only on the denied climb.
    static void Copy()
    {
        Check("tally is two lines: '" + Show(AltitudeChange.TallyLine(12345, 87)) + "'", AltitudeChange.TallyLine(12345, 87) == "LOW PASS\n+12,345  87 DUST");
        Check("Desert's denied climb: '" + Show(AltitudeTuning.LockBanner("Desert")) + "'", AltitudeTuning.LockBanner("Desert") == "ASCENT DENIED\nTHE SAND HAS US");
        Check("Tide's denied climb: '" + Show(AltitudeTuning.LockBanner("Tide")) + "'", AltitudeTuning.LockBanner("Tide") == "ASCENT DENIED\nHULL SNAGGED");
        Check("the lock banners come up in the alarm style",
              AltitudeChange.BannerStyle(AltitudeTuning.LockBanner("Desert")) == WorldBanner.Style.Alarm && AltitudeChange.BannerStyle(AltitudeTuning.LockBanner("Tide")) == WorldBanner.Style.Alarm);
        Check("every other altitude banner stays classic",
              AltitudeChange.BannerStyle(AltitudeTuning.WarnBanner) == WorldBanner.Style.Classic && AltitudeChange.BannerStyle(AltitudeTuning.AscendBanner) == WorldBanner.Style.Classic &&
              AltitudeChange.BannerStyle(AltitudeTuning.RestoredBanner) == WorldBanner.Style.Classic && AltitudeChange.BannerStyle(AltitudeChange.TallyLine(1, 1)) == WorldBanner.Style.Classic);
        int hidden = 0, jitter = 0;
        foreach (var p in WorldBanner.IntroFor(WorldBanner.Style.Alarm)) { if (!p.shown) hidden++; if (p.x != 0f) jitter++; }
        Check("the alarm glitches: " + hidden + " blink ticks, " + jitter + " jitter ticks", hidden >= 2 && jitter >= 3 && jitter <= 4);
        WorldBanner.ReducedMotion = true;
        hidden = 0; jitter = 0;
        foreach (var p in WorldBanner.IntroFor(WorldBanner.Style.Alarm)) { if (!p.shown) hidden++; if (p.x != 0f || p.textX != 0f) jitter++; }
        foreach (var p in WorldBanner.OutroFor(WorldBanner.Style.Alarm)) { if (!p.shown) hidden++; if (p.x != 0f || p.textX != 0f) jitter++; }
        Check("reduced motion: the alarm keeps its slam but drops the flicker and jitter", hidden == 0 && jitter == 0 && WorldBanner.IntroFor(WorldBanner.Style.Alarm)[0].slab > 1f);
        WorldBanner.ReducedMotion = false;
    }

    static void AllFit(Device screen)
    {
        foreach (var c in Banners())
        {
            var fit = LayoutOn(screen, c.text, c.style);
            string tag = screen.name + (WorldBanner.ReducedMotion ? " (reduced motion)" : "") + " '" + Show(c.text) + "' " + c.style + ": ";
            float m = WorldBanner.SafeMargin * fit.Scale - .5f;
            Rect safe = screen.safe;
            Rect r = fit.CardScreenRect;
            Check(tag + "card " + r + " inside the safe area " + safe + " with margin",
                  fit.Fits && r.xMin >= safe.xMin + m && r.xMax <= safe.xMax - m && r.yMin >= safe.yMin + m && r.yMax <= safe.yMax - m);
            // Independently of Layout's own sums: every intro pose's slab and type, in px.
            Rect worst = PoseHull(fit, WorldBanner.IntroFor(c.style));
            Check(tag + "every intro pose (overshoot, pop" + (c.style == WorldBanner.Style.Alarm ? ", slam, jitter" : "") + ") " + worst + " is inside the card rect and the safe area",
                  worst.xMin >= r.xMin - .5f && worst.xMax <= r.xMax + .5f && worst.yMin >= r.yMin - .5f && worst.yMax <= r.yMax + .5f &&
                  worst.xMin >= safe.xMin + m && worst.xMax <= safe.xMax - m);
            Check(tag + "type " + fit.FontSize + " units (" + fit.FontPx.ToString("0") + " px) at or above the floor " + WorldBanner.MinFontSize,
                  fit.FontSize >= WorldBanner.MinFontSize && fit.FontPx >= WorldBanner.MinFontSize * fit.Scale - .01f);
            bool two = c.text.Contains("\n");
            if (two)
                Check(tag + "two lines, the second smaller (" + fit.SubFontSize + " < " + fit.FontSize + ")", fit.Lines == 2 && fit.Subtitle != null && fit.SubFontSize < fit.FontSize && fit.SubFontSize >= WorldBanner.MinSubFontSize);
            else
                Check(tag + "one line (" + fit.Lines + ")", fit.Lines == 1);
        }
    }

    // The px rect covering the slab and the type at every pose (the type with its outline / cel shadow pad).
    static Rect PoseHull(WorldBanner.Fit fit, WorldBanner.Pose[] poses)
    {
        float s = fit.Scale;
        Vector2 c = new Vector2(fit.CardScreenRect.center.x, fit.CardScreenRect.center.y);
        float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        float block = fit.TitleHeight + (fit.SubHeight > 0f ? fit.FontSize * .08f + fit.SubHeight : 0f);
        foreach (var p in poses)
        {
            float x = WorldBanner.ClampOffset(fit, p.slab, p.x);
            float hw = p.slab * fit.Slab.x * .5f, hh = p.slabY * fit.Slab.y * .5f;
            xMin = Mathf.Min(xMin, c.x + (x - hw) * s); xMax = Mathf.Max(xMax, c.x + (x + hw) * s);
            yMin = Mathf.Min(yMin, c.y - hh * s); yMax = Mathf.Max(yMax, c.y + hh * s);
            if (p.text <= 0f) continue;
            float tw = p.text * (fit.TextWidth * .5f + 8f), th = p.text * (block * .5f + 8f);
            xMin = Mathf.Min(xMin, c.x + (p.textX - tw) * s); xMax = Mathf.Max(xMax, c.x + (p.textX + tw) * s);
            yMin = Mathf.Min(yMin, c.y - th * s); yMax = Mathf.Max(yMax, c.y + th * s);
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    // The type grows with the screen: an iPad's banners are set bigger in px than a 1080-wide phone's.
    static void Scales()
    {
        Device phone = Devices[1], pad = Devices[4];
        foreach (var c in Banners())
        {
            var a = LayoutOn(phone, c.text, c.style);
            var b = LayoutOn(pad, c.text, c.style);
            Check("'" + Show(c.text) + "' scales with the screen: " + a.FontPx.ToString("0") + " px on " + phone.name + ", " + b.FontPx.ToString("0") + " px on " + pad.name,
                  b.Scale > a.Scale && b.FontPx > a.FontPx);
        }
        var narrow = LayoutOn(phone, "ALTITUDE RESTORED", WorldBanner.Style.Classic);
        var wide = LayoutOn(phone, "DESCENDING", WorldBanner.Style.Classic);
        Check("a longer line shrinks its type rather than overflow (" + narrow.FontSize + " vs " + wide.FontSize + ")", narrow.FontSize <= wide.FontSize && narrow.Fits);
        var huge = LayoutOn(phone, "A VERY LONG ANNOUNCEMENT THAT WOULD NEVER FIT ON ONE LINE", WorldBanner.Style.Classic);
        Check("a very long message wraps onto a second line (" + huge.Lines + " lines, " + huge.FontSize + " units) and still fits", huge.Lines == 2 && huge.Fits && huge.Title.Contains("\n"));
    }

    // A short classic banner looks the same as before the fit: 56 units, an 88-unit slab text + 140 (min 420) wide, 170 up.
    static void Classic()
    {
        var phone = Devices[1];
        foreach (string word in new[] { "FROST", "PORTAL OPEN" })
        {
            var fit = LayoutOn(phone, word, WorldBanner.Style.Classic);
            float s = 1080f / 800f;
            float width = Mathf.Max(420f, WorldBanner.Measure(font, word, 56, s) + 140f);
            Check("'" + word + "' on 1080x1920 keeps its size: " + fit.FontSize + " units, slab " + fit.Slab + " (was " + width.ToString("0.#") + " x 88), offset " + fit.CardOffset,
                  fit.FontSize == 56 && Mathf.Abs(fit.Scale - s) < 1e-4f && Mathf.Abs(fit.Slab.x - width) < .01f && Mathf.Approximately(fit.Slab.y, 88f) &&
                  fit.Lines == 1 && Mathf.Abs(fit.CardOffset.x) < .01f && Mathf.Abs(fit.CardOffset.y - 170f) < .01f && fit.Fits);
        }
    }

    // "x1.5 LOW" (ScoreHud.LowTag) sits on the HUD's right-hand side (ScoreHud.LowTagSlot): its slot, the punch's 1.4x pose
    // included, stays inside the safe area and the band, right of the lane's middle, and clear of the drone coins and pips.
    static void LowTag(Device screen)
    {
        using (ScreenInfo.Override(screen.w, screen.h, screen.safe, null, screen.dpi, screen.ios))
        {
            var size = new Vector2(screen.w, screen.h);
            var band = TopBand.FrameFor(screen.safe, size);
            float hs = UiScale.Apply(HudStyler.ScaleWithScreenSize(size, new Vector2(800f, 600f), UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f),
                                     UiScaleFloor.SceneTapUnits, UiScaleFloor.SceneTextUnits);
            var hudSize = new Vector2(351f, 131f + ScoreHud.RowStep);
            Rect read = HudStyler.HudScreenRect(band, size, hs, hudSize);
            string label = ScoreHud.LowTagLabel(AltitudeTuning.LowScoreMultiplier);
            var tag = new Vector2((WorldBanner.Measure(font, label, ScoreHud.LowTagFontSize, hs) + ScoreHud.LowTagPadUnits) * hs, ScoreHud.LowTagHeightUnits * hs);
            ScoreHud.LowTagSpot spot;
            Rect slot = ScoreHud.LowTagSlot(band, screen.safe, size, read, 0, tag, out spot);
            Rect coins = ScoreHud.LowTagDroneBlock(band, screen.safe, size, read, 0);
            Rect safe = screen.safe;
            Check(screen.name + ": the '" + label + "' tag's slot " + slot + " (" + spot + ") stays inside the safe area " + safe + " and the band",
                  slot.xMin >= safe.xMin && slot.xMax <= safe.xMax && slot.yMin >= safe.yMin && slot.yMax <= safe.yMax &&
                  slot.xMin >= band.left - .5f && slot.xMax <= band.right + .5f);
            Check(screen.name + ": the tag is on the right (centre " + slot.center.x.ToString("0") + " past the band's middle) and clear of the drone coins " + coins,
                  slot.center.x >= (band.left + band.right) * .5f && !slot.Overlaps(coins));
        }
    }
}
