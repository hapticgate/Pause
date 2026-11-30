using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// THE SYSTEM GETS HACKED, before the denied climb's banner (docs/altitude-change.md "The denied climb"; user, 2026-11-30:
// "make sure some weird chars show up in screen before showing the scary messages to make it feel more hackie vibe").
//
// The lock slams shut (AltitudeChange: AltitudePass.Locks) and the hit plays at once (AltitudeDenied). The lock line
// ("ASCENT DENIED\nTHE SAND HAS US", "ASCENT DENIED\nHULL SNAGGED") does not come straight up: for Seconds (.72) the screen
// is corrupted first, and only then does WorldBanner slam the card in (Style.Alarm), on the very spot the text decoded on.
//
//   0.00 - 0.50  NOISE   corrupted fragments flicker all over the safe area on 24 fps ticks: hex ("0x7F", "0xDEAD"),
//                        error codes ("ERR#41", "SEGV", "NULL"), mojibake ("Ã¶â€", "Â¿Â¶") and symbol runs ("#%&@", "×÷×"),
//                        with shade blocks (the ░ ▒ ▓ █ look: bars at 25 / 50 / 75 / 100 % alpha, since the font has no block
//                        glyphs) in bone, red and cyan; dense at first, thinning out to nothing by NoiseUntil
//   0.00 - 0.62  DECODE  the message itself, at the banner's own size and place (WorldBanner.Layout, Alarm), every letter
//                        cycling through random glyphs and locking in one by one, left to right, title then subtitle,
//                        between DecodeFrom and DecodeTo; a red / cyan ghost split jitters under it and closes up as it settles
//   0.62 - 0.72  CLEAN   the exact message, still; then it hands over to WorldBanner.Show(message) (the callback)
//
// GLYPHS: only what the face can draw. The banner face is Orbitron Bold, whose cmap (checked by AltitudeGlitchTest straight
// from the .ttf) has Basic Latin except '^', Latin-1 letters and a few symbols (× ÷ ¿ ¡ £ ¢ € ¶ °) -- no box drawing, no
// blocks, no ∆, ¥, © or ¼. Any other face (LegacyRuntime when Orbitron is not loaded) gets the plain ASCII pools.
// FIT: a cycling glyph is never wider than the letter it stands in for (measured advances), so a decoding line is never
// wider than the settled one, which WorldBanner.Layout already fits inside the safe area; every noise fragment and bar is
// placed inside the safe area with WorldBanner.SafeMargin to spare (AltitudeGlitchTest: iPhone 15, 1080x1920, 1080x2520,
// 1080x2640, iPad).
// COST: the view (one canvas, 18 Texts, 10 Images) is built once and reused; per tick only strings and rects change. The
// glyph advances are measured once per face with one TextGenerator (disposed at once). No render textures.
//
// Unscaled time (the banner's): stepped by AltitudeChange.Step with its real dt, so it lands even under a PAUSE or a death,
// exactly as the banner would have.
public class AltitudeGlitchText : MonoBehaviour
{
    // ---- timing, seconds from the lock ----
    public const float Seconds = .72f;
    public const float NoiseUntil = .5f;
    public const float NoiseFullUntil = .18f;   // full density until here, thinning to none at NoiseUntil
    public const float DecodeFrom = .16f;
    public const float DecodeTo = .62f;
    public const float Fps = 24f;

    // ---- the look, canvas units (WorldBanner's: 800x1200 Expand reference) ----
    public const int NoiseSlots = 12, BarSlots = 10;
    public const int NoiseFontSize = 26;
    public const float GhostOffset = 6f;        // the red / cyan split at its widest
    public const float Margin = WorldBanner.SafeMargin;
    const float TextPad = 8f;                   // outline + cel shadow (WorldBanner's)
    const float ItalicOverhang = .12f;

    // ---- glyph pools (every character here is in Orbitron Bold's cmap; AltitudeGlitchTest reads the .ttf) ----
    public const string DecodeGlyphs = "ABCDEFGHJKLMNOPQRSTUVWXYZ0123456789#$%&@?!<>/\\|[]{}=+*~_:;.,'\"×÷ÆŒßÃÂÊÑÖÜ¿¡£¢€¶°";
    public const string DecodeAscii = "ABCDEFGHJKLMNOPQRSTUVWXYZ0123456789#$%&@?!<>/\\|[]{}=+*~_:;.,'\"";
    public static readonly string[] NoiseTokens =
    {
        "0x7F", "0xDEAD", "0xFF", "0x00", "ERR#41", "ERR#0", "NULL", "SEGV", "SYS!", "Ã¶â€", "Â¿Â¶", "Ã¢Ã¨", "â€œ",
        "¿¿¿", "<!>", "#%&@", "|||", "€£¢", "×÷×", "[??]", "{0}", "0b1101", "...", "///", "LOCK", "DENY", "Ñ¶Ö", "°°°",
    };
    public static readonly string[] NoiseAscii =
    {
        "0x7F", "0xDEAD", "0xFF", "0x00", "ERR#41", "ERR#0", "NULL", "SEGV", "SYS!", "<!>", "#%&@", "|||", "[??]", "{0}",
        "0b1101", "...", "///", "LOCK", "DENY", "$%#!", "~~~", "@@", "<<>>", "*/*",
    };
    const string Hex = "0123456789ABCDEF";

    // Which pools a face gets: Orbitron's own, else plain ASCII.
    public static bool UsesOrbitronPools(Font font) { return font != null && font.name.StartsWith("Orbitron"); }

    // ---- one run, precomputed (pure: tests build it for any screen) ----
    public sealed class Plan
    {
        public string Message;
        public WorldBanner.Fit Fit;
        public Vector2 Screen;
        public string Decode;                   // the pool
        public string[] Noise;
        public System.Func<char, float> Advance;   // em
        public string[] Lines;                  // [title (may hold a wrapped "\n"), sub or null]
        public int[] Sizes;                     // their font sizes
        public float[] FinalWidth;              // units, at rest
        public char[][] Candidates;             // per char of each line, flattened (title then sub): glyphs no wider than it
        public float[] LockAt;                  // per flattened char
        public int Seed;
        public Frame Frame = new Frame();
    }

    public sealed class Frame
    {
        public float T;
        public bool TextShown;
        public string Title, Sub;
        public float Ghost;                     // the split this tick, units
        public readonly string[] Noise = new string[NoiseSlots];
        public readonly bool[] NoiseOn = new bool[NoiseSlots];
        public readonly Rect[] NoisePx = new Rect[NoiseSlots];
        public readonly bool[] BarOn = new bool[BarSlots];
        public readonly Rect[] BarPx = new Rect[BarSlots];
        public readonly float[] BarAlpha = new float[BarSlots];
        public readonly int[] BarColor = new int[BarSlots];
    }

    public static Plan Prepare(string message, Vector2 screen, Rect safe, Font font, int seed)
    {
        var p = new Plan { Message = message ?? "", Screen = screen, Seed = seed };
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, screen.x, screen.y);
        p.Fit = WorldBanner.Layout(p.Message, WorldBanner.Style.Alarm, screen, safe, font);
        bool orb = UsesOrbitronPools(font);
        p.Decode = orb ? DecodeGlyphs : DecodeAscii;
        p.Noise = orb ? NoiseTokens : NoiseAscii;
        p.Lines = p.Fit.Subtitle != null ? new[] { p.Fit.Title, p.Fit.Subtitle } : new[] { p.Fit.Title };
        p.Sizes = p.Fit.Subtitle != null ? new[] { p.Fit.FontSize, p.Fit.SubFontSize } : new[] { p.Fit.FontSize };
        var table = Advances(font, p.Decode + string.Concat(p.Noise) + p.Message);
        p.Advance = c => table.TryGetValue(c, out float a) ? a : .8f;

        int n = 0;
        foreach (var l in p.Lines) n += l.Length;
        p.Candidates = new char[n][];
        p.LockAt = new float[n];
        p.FinalWidth = new float[p.Lines.Length];
        int k = 0, letters = 0;
        foreach (var l in p.Lines) foreach (char c in l) if (Scrambles(c)) letters++;
        int li = 0;
        for (int L = 0; L < p.Lines.Length; L++)
        {
            float w = 0f;
            foreach (char c in p.Lines[L])
            {
                if (c != '\n') w += p.Advance(c) * p.Sizes[L];
                if (Scrambles(c))
                {
                    float a = p.Advance(c);
                    var list = new List<char>();
                    foreach (char g in p.Decode) if (g != c && p.Advance(g) <= a + 1e-4f) list.Add(g);
                    if (list.Count == 0) list.Add(c);
                    p.Candidates[k] = list.ToArray();
                    // left to right, title then subtitle, each a hair early or late
                    float u = letters > 1 ? li / (float)(letters - 1) : 1f;
                    float jitter = (Hash(seed, li, 977) % 100 / 100f - .5f) * .06f;
                    p.LockAt[k] = Mathf.Clamp(DecodeFrom + (DecodeTo - DecodeFrom) * u + jitter, DecodeFrom, DecodeTo);
                    li++;
                }
                else p.LockAt[k] = 0f;
                k++;
            }
            // (a wrapped title: the widest of its lines)
            if (p.Lines[L].IndexOf('\n') >= 0)
            {
                w = 0f;
                foreach (var part in p.Lines[L].Split('\n')) w = Mathf.Max(w, Width(p, part, p.Sizes[L]));
            }
            p.FinalWidth[L] = w;
        }
        return p;
    }

    static bool Scrambles(char c) { return c != ' ' && c != '\n'; }

    public static float Width(Plan p, string line, int size)
    {
        float w = 0f, best = 0f;
        foreach (char c in line)
        {
            if (c == '\n') { best = Mathf.Max(best, w); w = 0f; continue; }
            w += p.Advance(c) * size;
        }
        return Mathf.Max(best, w);
    }

    // Every glyph's advance in em, as Text draws it (BoldAndItalic), measured once per face.
    static Font measuredFont;
    static readonly Dictionary<char, float> measured = new Dictionary<char, float>();
    const int MeasureSize = 100;

    static Dictionary<char, float> Advances(Font font, string chars)
    {
        if (font != measuredFont) { measured.Clear(); measuredFont = font; }
        var want = new List<char>();
        foreach (char c in chars) if (c != '\n' && !measured.ContainsKey(c) && !want.Contains(c)) want.Add(c);
        if (want.Count == 0) return measured;
        if (font == null) { foreach (char c in want) measured[c] = c == ' ' ? .3f : .8f; return measured; }
        string s = new string(want.ToArray());
        var settings = new TextGenerationSettings
        {
            font = font, fontSize = MeasureSize, fontStyle = FontStyle.BoldAndItalic, lineSpacing = 1f, richText = false,
            scaleFactor = 1f, textAnchor = TextAnchor.MiddleLeft, horizontalOverflow = HorizontalWrapMode.Overflow,
            verticalOverflow = VerticalWrapMode.Overflow, generationExtents = Vector2.zero, pivot = new Vector2(0f, .5f),
            color = Color.white, generateOutOfBounds = true, updateBounds = false, alignByGeometry = false, resizeTextForBestFit = false,
        };
        // (one generator for the whole set, let go at once: never one per frame)
        using (var g = new TextGenerator(s.Length))
        {
            g.Populate(s, settings);
            var info = g.characters;
            for (int i = 0; i < want.Count; i++)
                measured[want[i]] = i < info.Count ? info[i].charWidth / MeasureSize : .8f;
        }
        return measured;
    }

    // ---- the frame at time t (pure) ----

    public static float NoiseDensity(float t)
    {
        if (t < 0f || t >= NoiseUntil) return 0f;
        if (t <= NoiseFullUntil) return 1f;
        return 1f - (t - NoiseFullUntil) / (NoiseUntil - NoiseFullUntil);
    }

    public static int TickAt(float t) { return Mathf.FloorToInt(Mathf.Max(0f, t) * Fps); }

    public static Frame Compose(Plan p, float t)
    {
        var f = p.Frame;
        f.T = t;
        int tick = TickAt(t);
        // the message: cycling, then locked in
        int k = 0;
        f.Title = DecodeLine(p, 0, t, tick, ref k);
        f.Sub = p.Lines.Length > 1 ? DecodeLine(p, 1, t, tick, ref k) : null;
        // a few blink ticks while it is still all noise
        f.TextShown = t >= DecodeFrom || Hash(p.Seed, tick, 31) % 4 != 0;
        float settle = Mathf.Clamp01((t - DecodeFrom) / (DecodeTo - DecodeFrom));
        f.Ghost = t >= DecodeTo ? 0f : GhostOffset * (1f - settle) * (Hash(p.Seed, tick, 57) % 2 == 0 ? 1f : -.6f);

        float s = p.Fit.Scale;
        Rect safe = p.Fit.SafeRect;
        float dens = NoiseDensity(t);
        for (int i = 0; i < NoiseSlots; i++)
        {
            uint h = Hash(p.Seed, tick, 101 + i);
            bool on = dens > 0f && (i + 1) / (float)NoiseSlots <= dens + .001f && h % 7 != 0;
            f.NoiseOn[i] = on;
            if (!on) { f.Noise[i] = ""; continue; }
            string txt = NoiseText(p, h);
            f.Noise[i] = txt;
            float w = NoisePadWidth(p, txt) * s, hgt = NoiseFontSize * 1.3f * s;
            f.NoisePx[i] = Place(safe, s, w, hgt, h);
        }
        for (int i = 0; i < BarSlots; i++)
        {
            uint h = Hash(p.Seed, tick, 301 + i);
            bool on = dens > 0f && (i + 1) / (float)BarSlots <= dens + .001f && h % 5 != 0;
            f.BarOn[i] = on;
            if (!on) continue;
            float w = (30f + h % 230) * s, hgt = (h >> 8) % 3 == 0 ? 4f * s : NoiseFontSize * .9f * s;   // a block run, or a tear line
            f.BarPx[i] = Place(safe, s, w, hgt, h >> 3);
            f.BarAlpha[i] = .25f * (1 + (int)((h >> 12) % 4));   // ░ ▒ ▓ █
            f.BarColor[i] = (int)((h >> 16) % 3);
        }
        return f;
    }

    // A noise fragment's footprint, units: its advances plus the italic overhang and a hair each side.
    public static float NoisePadWidth(Plan p, string txt) { return Width(p, txt, NoiseFontSize) + 2f * TextPad + ItalicOverhang * NoiseFontSize; }

    static string DecodeLine(Plan p, int L, float t, int tick, ref int k)
    {
        string line = p.Lines[L];
        var buf = new char[line.Length];
        for (int i = 0; i < line.Length; i++, k++)
        {
            char c = line[i];
            if (!Scrambles(c) || t >= p.LockAt[k]) { buf[i] = c; continue; }
            var cands = p.Candidates[k];
            buf[i] = cands[Hash(p.Seed, tick, 1000 + k) % (uint)cands.Length];
        }
        return new string(buf);
    }

    static string NoiseText(Plan p, uint h)
    {
        if (h % 3 == 0)
        {
            // fresh hex: 0x + 2 or 4 digits
            int n = (h >> 4) % 2 == 0 ? 2 : 4;
            var b = new char[n + 2];
            b[0] = '0'; b[1] = 'x';
            for (int i = 0; i < n; i++) b[i + 2] = Hex[(int)((h >> (6 + 4 * i)) & 15)];
            return new string(b);
        }
        return p.Noise[(h >> 2) % (uint)p.Noise.Length];
    }

    // A w x h px rect somewhere in the safe area, Margin units clear of its edges.
    static Rect Place(Rect safe, float s, float w, float h, uint seed)
    {
        float m = Margin * s;
        float x0 = safe.xMin + m, x1 = safe.xMax - m - w, y0 = safe.yMin + m, y1 = safe.yMax - m - h;
        if (x1 < x0) { w = Mathf.Max(0f, safe.width - 2f * m); x1 = x0; }
        if (y1 < y0) { h = Mathf.Max(0f, safe.height - 2f * m); y1 = y0; }
        float u = (seed % 1009) / 1008f, v = ((seed / 1009) % 1013) / 1012f;
        return new Rect(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), w, h);
    }

    public static uint Hash(int a, int b, int c)
    {
        unchecked
        {
            uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u ^ (uint)c * 0xC2B2AE3Du;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }
    }

    // ---- the run ----

    static Plan plan;
    static float clock = -1f;
    static int shownTick = -1;
    static System.Action<string> done;

    public static bool Active => clock >= 0f;
    public static float Clock => clock;
    public static Plan Current => plan;
    public static int Runs { get; private set; }
    public static int Finished { get; private set; }
    public static string LastHandedOver { get; private set; }
    // Tests: the face to lay out with (null: the banner's).
    public static Font FontOverride;

    // Corrupt the screen, then call `then(message)` (WorldBanner.Show) Seconds later.
    public static void Play(string message, System.Action<string> then)
    {
        Runs++;
        Font font = FontOverride != null ? FontOverride : WorldBanner.OrbitronOrBuiltin();
        plan = Prepare(message, ScreenInfo.Size, ScreenInfo.SafeArea, font, 7919 * Runs + 13);
        done = then;
        clock = 0f;
        shownTick = -1;
        Draw();
    }

    // One frame, real (unscaled) seconds.
    public static void Step(float dt)
    {
        if (clock < 0f || dt <= 0f) return;
        clock += dt;
        if (clock >= Seconds) { Finish(); return; }
        Draw();
    }

    static void Finish()
    {
        clock = -1f;
        Hide();
        Finished++;
        var then = done;
        done = null;
        string msg = plan != null ? plan.Message : null;
        LastHandedOver = msg;
        if (then != null) then(msg);
    }

    // Let go without handing over (a new visit, a scene change, tests).
    public static void Reset()
    {
        clock = -1f;
        done = null;
        Hide();
    }

    public static void ResetCounters() { Runs = 0; Finished = 0; LastHandedOver = null; }

    // ---- the view: built once, reused ----

    static AltitudeGlitchText view;
    Canvas canvas;
    Text title, sub, titleRed, titleCyan, subRed, subCyan;
    readonly Text[] noise = new Text[NoiseSlots];
    readonly Image[] bars = new Image[BarSlots];
    RectTransform root;

    static void Draw()
    {
        int tick = TickAt(clock);
        if (tick == shownTick) return;
        shownTick = tick;
        var f = Compose(plan, clock);
        if (!Application.isPlaying) return;
        if (view == null) view = Build();
        view.Apply(plan, f);
    }

    static void Hide()
    {
        if (view != null && view.root != null) view.root.gameObject.SetActive(false);
    }

    static AltitudeGlitchText Build()
    {
        var go = new GameObject("~AltitudeGlitch", typeof(Canvas), typeof(CanvasScaler));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 601;   // WorldBanner's 600: the card takes this spot as it hands over
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        var v = go.AddComponent<AltitudeGlitchText>();
        v.canvas = c;
        var r = new GameObject("Root", typeof(RectTransform));
        r.transform.SetParent(go.transform, false);
        v.root = (RectTransform)r.transform;
        v.root.anchorMin = v.root.anchorMax = v.root.pivot = new Vector2(.5f, .5f);
        Font font = FontOverride != null ? FontOverride : WorldBanner.OrbitronOrBuiltin();
        for (int i = 0; i < BarSlots; i++)
        {
            var b = new GameObject("Bar" + i, typeof(Image));
            b.transform.SetParent(v.root, false);
            var img = b.GetComponent<Image>();
            img.raycastTarget = false;
            v.bars[i] = img;
        }
        for (int i = 0; i < NoiseSlots; i++) v.noise[i] = MakeText("Noise" + i, v.root, font, NoiseFontSize, false);
        v.titleCyan = MakeText("TitleCyan", v.root, font, WorldBanner.BaseFontSize, false);
        v.titleRed = MakeText("TitleRed", v.root, font, WorldBanner.BaseFontSize, false);
        v.title = MakeText("Title", v.root, font, WorldBanner.BaseFontSize, true);
        v.subCyan = MakeText("SubCyan", v.root, font, WorldBanner.BaseFontSize, false);
        v.subRed = MakeText("SubRed", v.root, font, WorldBanner.BaseFontSize, false);
        v.sub = MakeText("Sub", v.root, font, WorldBanner.BaseFontSize, true);
        v.root.gameObject.SetActive(false);
        return v;
    }

    static Text MakeText(string name, RectTransform parent, Font font, int size, bool outlined)
    {
        var go = outlined ? new GameObject(name, typeof(Text), typeof(Outline)) : new GameObject(name, typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.BoldAndItalic;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = false;
        t.text = "";
        if (outlined)
        {
            var o = go.GetComponent<Outline>();
            o.effectColor = AkiraPalette.Ink;
            o.effectDistance = new Vector2(3, -3);
        }
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        return t;
    }

    static readonly Color[] BarColors = { AkiraPalette.Bone, AkiraPalette.Red, AkiraPalette.Cyan };

    void Apply(Plan p, Frame f)
    {
        float s = Mathf.Max(.0001f, p.Fit.Scale);
        canvas.scaleFactor = s;
        GetComponent<CanvasScaler>().scaleFactor = s;
        root.gameObject.SetActive(true);
        Vector2 half = p.Screen * .5f;
        // the message on the card's spot
        Vector2 card = p.Fit.CardOffset;
        Line(title, titleRed, titleCyan, f.Title, p.Fit.FontSize, card + new Vector2(0f, p.Fit.TitleY), p.Fit.TitleHeight, f);
        bool hasSub = f.Sub != null;
        sub.gameObject.SetActive(hasSub); subRed.gameObject.SetActive(hasSub); subCyan.gameObject.SetActive(hasSub);
        if (hasSub) Line(sub, subRed, subCyan, f.Sub, p.Fit.SubFontSize, card + new Vector2(0f, p.Fit.SubY), p.Fit.SubHeight, f);
        // the noise
        for (int i = 0; i < NoiseSlots; i++)
        {
            var t = noise[i];
            t.enabled = f.NoiseOn[i];
            if (!f.NoiseOn[i]) continue;
            t.text = f.Noise[i];
            t.color = BarColors[(i + TickAt(f.T)) % BarColors.Length];
            Put(t.rectTransform, f.NoisePx[i], half, s);
        }
        for (int i = 0; i < BarSlots; i++)
        {
            var b = bars[i];
            b.enabled = f.BarOn[i];
            if (!f.BarOn[i]) continue;
            var col = BarColors[f.BarColor[i]];
            col.a = f.BarAlpha[i];
            b.color = col;
            Put(b.rectTransform, f.BarPx[i], half, s);
        }
    }

    void Line(Text main, Text red, Text cyan, string text, int size, Vector2 at, float height, Frame f)
    {
        var size2 = new Vector2(1600f, height + 20f);
        Set(main, text, size, size2, f.TextShown);
        Set(red, text, size, size2, f.TextShown);
        Set(cyan, text, size, size2, f.TextShown);
        main.color = AkiraPalette.Bone;
        red.color = new Color(AkiraPalette.Red.r, AkiraPalette.Red.g, AkiraPalette.Red.b, .85f);
        cyan.color = new Color(AkiraPalette.Cyan.r, AkiraPalette.Cyan.g, AkiraPalette.Cyan.b, .7f);
        main.rectTransform.anchoredPosition = at;
        red.rectTransform.anchoredPosition = at + new Vector2(f.Ghost, 0f);
        cyan.rectTransform.anchoredPosition = at - new Vector2(f.Ghost, 0f);
        red.enabled = cyan.enabled = f.TextShown && f.Ghost != 0f;
    }

    static void Set(Text t, string text, int size, Vector2 box, bool shown)
    {
        t.enabled = shown;
        t.text = text;
        t.fontSize = Mathf.Max(1, size);
        t.rectTransform.sizeDelta = box;
    }

    static void Put(RectTransform rt, Rect px, Vector2 half, float s)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(px.width / s, px.height / s);
        rt.anchoredPosition = new Vector2((px.center.x - half.x) / s, (px.center.y - half.y) / s);
    }

    // The fit's half-extent a decoding line may reach from the card's centre, units (tests).
    public static float LineHalfExtent(Plan p, int line, float width)
    {
        return width * .5f + TextPad + ItalicOverhang * p.Sizes[line] + GhostOffset;
    }
}
