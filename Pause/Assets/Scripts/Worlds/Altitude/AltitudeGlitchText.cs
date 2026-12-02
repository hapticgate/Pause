using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// THE DENIED CLIMB'S LIE AND THE HACK (docs/altitude-change.md "The denied climb"; user, 2026-11-30: "make sure some weird
// chars show up in screen before showing the scary messages to make it feel more hackie vibe", then "show the assending
// text first then the jibbrish then dengined").
//
// On a low boss world (the Desert, the Tide) the climb is tried and denied (AltitudePass: Stall, Locks). Its text is a
// three-beat story, all on the WorldBanner card's own spot, on the world's scaled clock (a PAUSE holds it):
//
//   ASCEND   AscendLead (1 s) before the pull-up: "ASCENDING" comes up as an ordinary climb's card (the classic banner's
//            slab and type, its own pop-in poses) and holds, so the player believes the climb is on
//   GLITCH   the pull-up starts (Stall, StallRiseSeconds .8 s): the card is hacked. "ASCENDING" corrupts letter by letter
//            (CorruptTo), then the lock line ("ASCENT DENIED" over "THE SAND HAS US" / "HULL SNAGGED") decodes in its
//            place -- every letter cycling random glyphs and locking in, left to right, title then subtitle (DecodeFrom to
//            DecodeTo) -- with the slab flickering and jolting, a red / cyan split under the type and corrupted fragments
//            flickering over the safe area on 24 fps ticks: hex ("0x7F", "0xDEAD"), error codes ("ERR#41", "SEGV", "NULL"),
//            mojibake ("Ã¶â€", "Â¿Â¶"), symbol runs ("#%&@", "×÷×") and shade bars (the ░ ▒ ▓ █ look: 25 / 50 / 75 / 100 %
//            alpha blocks, as the face has no block glyphs) in bone, red and cyan, dense at first, gone by NoiseUntil.
//            READABLE (user, playtest 2026-11-30 on the Tide: "the weird jibrish didnt show"): every fragment and bar wears a
//            thin ink keyline and a hard ink drop (Keyline: they read over the Tide's dark sea and the Desert's pale sand
//            alike, nothing behind them is dimmed); the type is NoiseFontSize (34) units, not the first cut's 26; each
//            fragment HOLDS HoldTicks ticks (half the slots turn over on every tick, so the screen still churns at 24 fps
//            but no fragment is a one-frame blip); full density runs to NoiseFullUntil; the glitch's clock takes at most
//            MaxGlitchStep a frame, so a hitch as the pull-up starts (the stall roll, the stall's sound, glyphs rasterised)
//            cannot skip the noise; and the fragments' glyphs are rasterised as "ASCENDING" comes up (Warm), not on the
//            glitch's first frame.
//   DENIED   the lock (Reveal): the exact line hands over to WorldBanner.Show (Style.Alarm: the slam), on the same frame as
//            the hit (AltitudeDenied: the impact and the klaxon, the shake, the red pulses, the music cut, the haptics)
//
// THE CARD (DangerCard; user, 2026-12-01: "for ascend denied I want something more danger feeling, and it flashing", then
// the boss card mock for "ascend and descend"): every beat is drawn on the danger card (DangerCardArt, the same component
// as DangerCard.Show). The lie is the climb's calm INFO card ("ALTITUDE // CLIMB" over "ASCENDING", teal tab); the moment
// "ASCENDING" is fully corrupted (CorruptTo) the hack takes the card over: it turns DANGER red, its kicker reads "WARNING //
// ALTITUDE LOCKED", and its tab, border and bar strobe red / blood at TagPalette.StrobeHz on the glitch's own clock (so a
// PAUSE holds it) -- the card only, never the screen -- and the danger card it hands over to carries the same strobe on.
//
// Nothing here touches the play: the cannons and the dogfighting elites keep coming through all three beats
// (AltitudePass.Hostile), and nothing dims the field -- only the card and thin fragments are drawn.
//
// GLYPHS: only what the face can draw. The banner face is Orbitron Bold, whose cmap (checked by AltitudeGlitchTest straight
// from the .ttf) has Basic Latin except '^', Latin-1 letters and a few symbols (× ÷ ¿ ¡ £ ¢ € ¶ °) -- no box drawing, no
// blocks, no ∆, ¥, © or ¼. Any other face (LegacyRuntime when Orbitron is not loaded) gets the plain ASCII pools.
// FIT: a cycling glyph is never wider than the letter it stands in for (measured advances), so a corrupting or decoding
// line is never wider than the settled one, which WorldBanner.Layout already fits inside the safe area; every fragment and
// bar is placed inside the safe area with WorldBanner.SafeMargin to spare (AltitudeGlitchTest: iPhone 15, 1080x1920,
// 1080x2520, 1080x2640, iPad).
// COST: the view (one canvas, a slab, 18 Texts, 10 Images) is built once and reused; per tick only strings and rects change.
// The keylines are mesh effects on those (no extra objects).
// Glyph advances are read once per face from its glyph info (no TextGenerator at all). No render textures.
public class AltitudeGlitchText : MonoBehaviour
{
    public enum Stage { Idle = 0, Ascend = 1, Glitch = 2 }

    // ---- timing ----
    public const float AscendLead = 1f;         // "ASCENDING" is up this long before the pull-up starts
    // the glitch, seconds from the pull-up; it is clean by Seconds and holds clean until the lock (StallRiseSeconds)
    public const float CorruptTo = .2f;         // "ASCENDING" is fully corrupted by here ...
    public const float DecodeFrom = .24f;       // ... the lock line's letters begin locking in ...
    public const float DecodeTo = .64f;         // ... and the last is in here
    public const float NoiseFullUntil = .3f;    // the fragments: full density until here, thinning to none at NoiseUntil
    public const float NoiseUntil = .6f;
    public const float Seconds = .7f;           // the glitch's length (the lock comes at StallRiseSeconds .8)
    public const float GiveUpAfter = 2f;        // a lock that never comes: hand over anyway this long into the glitch
    public const float Fps = 24f;
    public const int HoldTicks = 2;             // a fragment / bar stays put this many ticks (staggered: half turn over each tick)
    public const float MaxGlitchStep = 1f / 20f;   // the glitch's clock never jumps more than this in one frame (a hitch)

    // ---- the look, canvas units (WorldBanner's: 800x1200 Expand reference) ----
    public const int NoiseSlots = 12, BarSlots = 10;
    public const int NoiseFontSize = 34;
    // the fragments' keyline (units): a thin ink outline and a hard ink drop, as the card's type wears a heavier one
    public static readonly Vector2 KeylineDistance = new Vector2(2f, -2f), KeylineDrop = new Vector2(3f, -4f);
    public const float GhostOffset = 6f;        // the red / cyan split at its widest
    public const float SlabJolt = 6f;           // the slab's sideways jolt at its widest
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

    // One line set laid out on the card: the lines, their sizes and places, and per letter what may stand in for it.
    public sealed class CardLines
    {
        public string Message;
        public WorldBanner.Fit Fit;
        public string[] Lines;                  // [title (may hold a wrapped "\n"), sub] or [title]
        public int[] Sizes;
        public float[] Y;                       // the lines' centres from the card's, units
        public float[] Heights;
        public float[] FinalWidth;              // units, at rest
        public char[][] Candidates;             // per char of the lines, flattened: glyphs no wider than it (null: kept)
        public float[] At;                      // per flattened char: when it locks in (decode) or breaks (corrupt)
    }

    public sealed class Plan
    {
        public string Message;                  // the lock line
        public WorldBanner.Fit Fit;             // ... laid out as the alarm banner will be
        public CardLines Source;                    // "ASCENDING" (null: the pull-up came with no card up)
        public CardLines Target;                    // the lock line
        public Vector2 Screen;
        public string Decode;
        public string[] Noise;
        public System.Func<char, float> Advance;   // em
        public int Seed;
        public Frame Frame = new Frame();
        // (the target's, for the tests)
        public string[] Lines => Target.Lines;
        public int[] Sizes => Target.Sizes;
        public float[] FinalWidth => Target.FinalWidth;
    }

    public sealed class Frame
    {
        public Stage Stage;
        public float T;
        public bool TextShown;
        public bool Target;                     // the lock line is up (else "ASCENDING")
        public string Title, Sub;
        public int TitleSize, SubSize;
        public float TitleY, SubY;              // units from the card's centre
        public float TextScale = 1f, TextX;
        public bool SlabShown;
        public bool SlabDanger;                 // the hack has the card: the danger slab (else the climb's info slab)
        public bool SlabDim;                    // the danger strobe's blood pose this tick
        public Vector2 Slab;                    // units, at rest
        public Vector2 SlabScale = Vector2.one;
        public float SlabX;
        public float Ghost;                     // the split this tick, units
        public readonly string[] Noise = new string[NoiseSlots];
        public readonly bool[] NoiseOn = new bool[NoiseSlots];
        public readonly Rect[] NoisePx = new Rect[NoiseSlots];
        public readonly int[] NoiseColor = new int[NoiseSlots];
        public readonly bool[] BarOn = new bool[BarSlots];
        public readonly Rect[] BarPx = new Rect[BarSlots];
        public readonly float[] BarAlpha = new float[BarSlots];
        public readonly int[] BarColor = new int[BarSlots];
    }

    public static Plan Prepare(string message, string source, Vector2 screen, Rect safe, Font font, int seed)
    {
        var p = new Plan { Message = message ?? "", Screen = screen, Seed = seed };
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, screen.x, screen.y);
        bool orb = UsesOrbitronPools(font);
        p.Decode = orb ? DecodeGlyphs : DecodeAscii;
        p.Noise = orb ? NoiseTokens : NoiseAscii;
        var table = Advances(font, p.Decode + string.Concat(p.Noise) + p.Message + (source ?? ""));
        p.Advance = c => table.TryGetValue(c, out float a) ? a : .8f;
        p.Fit = WorldBanner.LayoutCard(AltitudeTuning.LockKickerFor(p.Message), p.Message, WorldBanner.Style.Alarm, screen, safe, font);
        p.Target = Lay(p, p.Message, p.Fit, DecodeFrom, DecodeTo, true);
        if (!string.IsNullOrEmpty(source))
            p.Source = Lay(p, source, WorldBanner.LayoutCard(AltitudeTuning.ClimbKicker, source, WorldBanner.Style.Classic, screen, safe, font), 0f, CorruptTo, false);
        return p;
    }

    static CardLines Lay(Plan p, string message, WorldBanner.Fit fit, float from, float to, bool leftToRight)
    {
        var t = new CardLines { Message = message, Fit = fit };
        bool sub = fit.Subtitle != null;
        t.Lines = sub ? new[] { fit.Title, fit.Subtitle } : new[] { fit.Title };
        t.Sizes = sub ? new[] { fit.FontSize, fit.SubFontSize } : new[] { fit.FontSize };
        t.Y = sub ? new[] { fit.TitleY, fit.SubY } : new[] { fit.TitleY };
        t.Heights = sub ? new[] { fit.TitleHeight, fit.SubHeight } : new[] { fit.TitleHeight };
        int n = 0, letters = 0;
        foreach (var l in t.Lines) { n += l.Length; foreach (char c in l) if (Scrambles(c)) letters++; }
        t.Candidates = new char[n][];
        t.At = new float[n];
        t.FinalWidth = new float[t.Lines.Length];
        int k = 0, li = 0;
        for (int L = 0; L < t.Lines.Length; L++)
        {
            foreach (char c in t.Lines[L])
            {
                if (Scrambles(c))
                {
                    float a = p.Advance(c);
                    var list = new List<char>();
                    foreach (char g in p.Decode) if (g != c && p.Advance(g) <= a + 1e-4f) list.Add(g);
                    if (list.Count == 0) list.Add(c);
                    t.Candidates[k] = list.ToArray();
                    // decoding: left to right, a hair early or late; corrupting: in a scattered order
                    float u = leftToRight ? (letters > 1 ? li / (float)(letters - 1) : 1f) : (Hash(p.Seed, li, 433) % 1000) / 999f;
                    float jitter = leftToRight ? (Hash(p.Seed, li, 977) % 100 / 100f - .5f) * .06f : 0f;
                    t.At[k] = Mathf.Clamp(from + (to - from) * u + jitter, from, to);
                    li++;
                }
                k++;
            }
            t.FinalWidth[L] = Width(p, t.Lines[L], t.Sizes[L]);
        }
        return t;
    }

    static bool Scrambles(char c) { return c != ' ' && c != '\n'; }

    // A line's width in units at `size` (the widest of its own lines when it holds a "\n").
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

    // Every glyph's advance in em, as Text draws it (BoldAndItalic), read once per face.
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
        // (no TextGenerator: glyph info straight from the face, as WorldBanner.Measure does -- a generator measuring in the
        // Editor's software GL was the full lane's native crash)
        string s = new string(want.ToArray());
        font.RequestCharactersInTexture(s, MeasureSize, FontStyle.BoldAndItalic);
        foreach (char c in want)
        {
            CharacterInfo info;
            measured[c] = font.GetCharacterInfo(c, out info, MeasureSize, FontStyle.BoldAndItalic) ? info.advance / (float)MeasureSize : .6f;
        }
        return measured;
    }

    // ---- the frame at time t of a stage (pure) ----

    public static float NoiseDensity(float t)
    {
        if (t < 0f || t >= NoiseUntil) return 0f;
        if (t <= NoiseFullUntil) return 1f;
        return 1f - (t - NoiseFullUntil) / (NoiseUntil - NoiseFullUntil);
    }

    public static int TickAt(float t) { return Mathf.FloorToInt(Mathf.Max(0f, t) * Fps); }

    // The ordinary climb card's pop-in, held at rest after (WorldBanner's classic intro poses).
    static WorldBanner.Pose AscendPose(float t)
    {
        var poses = WorldBanner.IntroFor(WorldBanner.Style.Classic);
        int tick = TickAt(t), acc = 0;
        foreach (var pose in poses)
        {
            if (pose.ticks <= 0 || tick < acc + pose.ticks) return pose;
            acc += pose.ticks;
        }
        return poses[poses.Length - 1];
    }

    public static Frame Compose(Plan p, Stage stage, float t)
    {
        var f = p.Frame;
        f.Stage = stage;
        f.T = t;
        int tick = TickAt(t);
        f.Ghost = 0f;
        f.SlabX = 0f;
        f.TextX = 0f;
        f.TextScale = 1f;
        f.SlabScale = Vector2.one;
        f.SlabDanger = stage == Stage.Glitch && t >= CorruptTo;
        f.SlabDim = f.SlabDanger && !TagPalette.StrobeOn(t - CorruptTo);
        if (stage == Stage.Ascend && p.Source != null)
        {
            // "ASCENDING", an ordinary climb's card
            var pose = AscendPose(t);
            Set(f, p.Source, false, p.Source.Lines[0], null);
            f.SlabShown = pose.shown;
            f.TextShown = pose.shown && pose.text > 0f;
            f.SlabScale = new Vector2(pose.slab, pose.slabY);
            f.SlabX = WorldBanner.ClampOffset(p.Source.Fit, pose.slab, pose.x);
            f.TextScale = pose.text;
            f.TextX = pose.textX;
            Quiet(f);
            return f;
        }
        if (stage != Stage.Glitch) { f.SlabShown = f.TextShown = false; f.Title = f.Sub = null; Quiet(f); return f; }

        // the hack: "ASCENDING" breaks up, then the lock line decodes in its place
        int k = 0;
        if (p.Source != null && t < CorruptTo)
        {
            string a = Corrupt(p, p.Source, 0, t, tick, ref k);
            Set(f, p.Source, false, a, null);
        }
        else
        {
            string title = Decode(p, p.Target, 0, t, tick, ref k);
            string sub = p.Target.Lines.Length > 1 ? Decode(p, p.Target, 1, t, tick, ref k) : null;
            Set(f, p.Target, true, title, sub);
        }
        bool settled = t >= DecodeTo;
        uint h = Hash(p.Seed, tick, 31);
        f.TextShown = settled || h % 5 != 0;              // a few blink ticks
        f.SlabShown = settled || h % 4 != 1;
        float settle = Mathf.Clamp01(t / DecodeTo);
        float side = Hash(p.Seed, tick, 57) % 2 == 0 ? 1f : -.6f;
        f.Ghost = settled ? 0f : GhostOffset * (1f - settle * .7f) * side;
        f.SlabX = settled ? 0f : WorldBanner.ClampOffset(f.Target ? p.Target.Fit : p.Source.Fit, 1f, SlabJolt * (1f - settle) * -side);

        float s = p.Fit.Scale;
        Rect safe = p.Fit.SafeRect;
        float dens = NoiseDensity(t);
        for (int i = 0; i < NoiseSlots; i++)
        {
            uint hh = Hash(p.Seed, Life(tick, i), 101 + i);
            bool on = dens > 0f && (i + 1) / (float)NoiseSlots <= dens + .001f && hh % 7 != 0;
            f.NoiseOn[i] = on;
            if (!on) { f.Noise[i] = ""; continue; }
            string txt = NoiseText(p, hh);
            f.Noise[i] = txt;
            f.NoiseColor[i] = (int)((hh >> 20) % 3);
            f.NoisePx[i] = Place(safe, s, NoisePadWidth(p, txt) * s, NoiseFontSize * 1.3f * s, hh);
        }
        for (int i = 0; i < BarSlots; i++)
        {
            uint hh = Hash(p.Seed, Life(tick, i), 301 + i);
            bool on = dens > 0f && (i + 1) / (float)BarSlots <= dens + .001f && hh % 5 != 0;
            f.BarOn[i] = on;
            if (!on) continue;
            float w = (30f + hh % 230) * s, hgt = (hh >> 8) % 3 == 0 ? 4f * s : NoiseFontSize * .9f * s;   // a block run, or a tear line
            f.BarPx[i] = Place(safe, s, w, hgt, hh >> 3);
            f.BarAlpha[i] = .25f * (1 + (int)((hh >> 12) % 4));   // ░ ▒ ▓ █
            f.BarColor[i] = (int)((hh >> 16) % 3);
        }
        return f;
    }

    // Which life slot `i` is in at `tick`: it holds HoldTicks ticks, the slots staggered so half of them turn over each tick.
    public static int Life(int tick, int i) { return (tick + i % HoldTicks) / HoldTicks; }

    static void Set(Frame f, CardLines t, bool target, string title, string sub)
    {
        f.Target = target;
        f.Title = title;
        f.Sub = sub;
        f.TitleSize = t.Sizes[0];
        f.TitleY = t.Y[0];
        f.SubSize = t.Sizes.Length > 1 ? t.Sizes[1] : 0;
        f.SubY = t.Y.Length > 1 ? t.Y[1] : 0f;
        f.Slab = t.Fit.Slab;
    }

    static void Quiet(Frame f)
    {
        for (int i = 0; i < NoiseSlots; i++) f.NoiseOn[i] = false;
        for (int i = 0; i < BarSlots; i++) f.BarOn[i] = false;
    }

    // A noise fragment's footprint, units: its advances plus the italic overhang and a hair each side.
    public static float NoisePadWidth(Plan p, string txt) { return Width(p, txt, NoiseFontSize) + 2f * TextPad + ItalicOverhang * NoiseFontSize; }

    // The lock line: a letter cycles glyphs until its At, then is itself.
    static string Decode(Plan p, CardLines t, int L, float time, int tick, ref int k)
    {
        k = 0;
        for (int j = 0; j < L; j++) k += t.Lines[j].Length;
        string line = t.Lines[L];
        var buf = new char[line.Length];
        for (int i = 0; i < line.Length; i++, k++)
        {
            char c = line[i];
            if (!Scrambles(c) || time >= t.At[k]) { buf[i] = c; continue; }
            var cands = t.Candidates[k];
            buf[i] = cands[Hash(p.Seed, tick, 1000 + k) % (uint)cands.Length];
        }
        return new string(buf);
    }

    // "ASCENDING": a letter is itself until its At, then cycles glyphs.
    static string Corrupt(Plan p, CardLines t, int L, float time, int tick, ref int k)
    {
        k = 0;
        string line = t.Lines[L];
        var buf = new char[line.Length];
        for (int i = 0; i < line.Length; i++, k++)
        {
            char c = line[i];
            if (!Scrambles(c) || time < t.At[k]) { buf[i] = c; continue; }
            var cands = t.Candidates[k];
            buf[i] = cands[Hash(p.Seed, tick, 3000 + k) % (uint)cands.Length];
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

    // The half-extent a line may reach from the card's centre, units (tests).
    public static float LineHalfExtent(int size, float width)
    {
        return width * .5f + TextPad + ItalicOverhang * size + GhostOffset;
    }

    // ---- the run ----

    static Plan plan;
    static Stage stage;
    static float clock;
    static int shownTick = -1;
    static System.Action<string> done;

    public static Stage Current => stage;
    public static bool Active => stage != Stage.Idle;
    public static bool Glitching => stage == Stage.Glitch;
    public static float Clock => clock;
    public static Plan CurrentPlan => plan;
    public static int Ascends { get; private set; }
    public static int Runs { get; private set; }         // glitches started
    public static int Finished { get; private set; }     // hand-overs
    public static string LastHandedOver { get; private set; }
    // Tests: the face to lay out with (null: the banner's).
    public static Font FontOverride;

    static Font Face() { return FontOverride != null ? FontOverride : WorldBanner.OrbitronOrBuiltin(); }

    // THE LIE: "ASCENDING" (`source`) comes up as a climb's card; `message` is what it will turn into.
    public static void Ascend(string source, string message)
    {
        Ascends++;
        plan = Prepare(message, source, ScreenInfo.Size, ScreenInfo.SafeArea, Face(), 7919 * (Ascends + Runs) + 13);
        stage = Stage.Ascend;
        clock = 0f;
        shownTick = -1;
        done = null;
        Draw();
    }

    // THE HACK: the pull-up has started. `then(message)` is called at the lock (Reveal).
    public static void Corrupt(string message, System.Action<string> then)
    {
        Runs++;
        if (plan == null || stage != Stage.Ascend || plan.Message != message)
            plan = Prepare(message, null, ScreenInfo.Size, ScreenInfo.SafeArea, Face(), 7919 * (Ascends + Runs) + 13);
        stage = Stage.Glitch;
        clock = 0f;
        shownTick = -1;
        done = then;
        Draw();
    }

    // THE DENIAL: the lock. The exact line goes to the banner now (if the glitch is still decoding, it snaps clean).
    public static void Reveal()
    {
        if (stage != Stage.Glitch) return;
        Finish();
    }

    // One frame, the world's scaled seconds.
    public static void Step(float dt)
    {
        if (stage == Stage.Idle || dt <= 0f) return;
        clock += stage == Stage.Glitch ? Mathf.Min(dt, MaxGlitchStep) : dt;
        if (stage == Stage.Glitch && clock >= GiveUpAfter) { Finish(); return; }
        if (stage == Stage.Ascend && clock >= AscendLead + GiveUpAfter) { Reset(); return; }   // (the pull-up never came)
        Draw();
    }

    static void Finish()
    {
        stage = Stage.Idle;
        Hide();
        Finished++;
        var then = done;
        done = null;
        string msg = plan != null ? plan.Message : null;
        LastHandedOver = msg;
        if (then != null) then(msg);
    }

    // Let go without handing over (a new visit, a scene change, a death, a way out, tests).
    public static void Reset()
    {
        stage = Stage.Idle;
        done = null;
        Hide();
    }

    public static void ResetCounters() { Ascends = 0; Runs = 0; Finished = 0; LastHandedOver = null; }

    // ---- the view: built once, reused ----

    static AltitudeGlitchText view;
    // Tests: draw the view in edit mode too (play draws it always).
    public static bool ViewInEditMode;
    public static AltitudeGlitchText View => view;
    public Canvas ViewCanvas => canvas;
    public RectTransform ViewRoot => root;
    public Text[] NoiseTexts => noise;
    public Image[] BarImages => bars;
    Plan warmed;
    Canvas canvas;
    CanvasScaler scaler;
    DangerCardArt art;
    bool artDanger, artLaid;
    WorldBanner.Fit artFit;
    public DangerCardArt Card => art;
    RectTransform card, type;
    Text title, sub, titleRed, titleCyan, subRed, subCyan;
    readonly Text[] noise = new Text[NoiseSlots];
    readonly Image[] bars = new Image[BarSlots];
    RectTransform root;

    static void Draw()
    {
        int tick = TickAt(clock);
        if (tick == shownTick) return;
        shownTick = tick;
        var f = Compose(plan, stage, clock);
        if (!Application.isPlaying && !ViewInEditMode) return;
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
        var v = go.AddComponent<AltitudeGlitchText>();
        v.canvas = c;
        v.scaler = go.GetComponent<CanvasScaler>();
        v.scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        v.root = NewRect("Root", go.transform);
        Font font = Face();
        for (int i = 0; i < BarSlots; i++)
        {
            var b = new GameObject("Bar" + i, typeof(Image));
            b.transform.SetParent(v.root, false);
            var img = b.GetComponent<Image>();
            img.raycastTarget = false;
            Keyline(b, false);
            v.bars[i] = img;
        }
        for (int i = 0; i < NoiseSlots; i++)
        {
            v.noise[i] = MakeText("Noise" + i, v.root, font, NoiseFontSize, false);
            Keyline(v.noise[i].gameObject, true);
        }
        v.card = NewRect("Card", v.root);
        v.art = DangerCardArt.Build(v.card, font);
        v.art.Tone(TagPalette.Role.Info);
        v.type = NewRect("Type", v.card);
        v.titleCyan = MakeText("TitleCyan", v.type, font, WorldBanner.BaseFontSize, false);
        v.titleRed = MakeText("TitleRed", v.type, font, WorldBanner.BaseFontSize, false);
        v.title = MakeText("Title", v.type, font, WorldBanner.BaseFontSize, true);
        v.subCyan = MakeText("SubCyan", v.type, font, WorldBanner.BaseFontSize, false);
        v.subRed = MakeText("SubRed", v.type, font, WorldBanner.BaseFontSize, false);
        v.sub = MakeText("Sub", v.type, font, WorldBanner.BaseFontSize, true);
        v.root.gameObject.SetActive(false);
        return v;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        return rt;
    }

    static Text MakeText(string name, RectTransform parent, Font font, int size, bool outlined)
    {
        var go = outlined ? new GameObject(name, typeof(Text), typeof(Outline), typeof(Shadow)) : new GameObject(name, typeof(Text));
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
            // WorldBanner's: an ink outline and a hard ink cel drop
            var o = go.GetComponent<Outline>();
            o.effectColor = AkiraPalette.Ink;
            o.effectDistance = new Vector2(3, -3);
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = AkiraPalette.Ink;
            sh.effectDistance = new Vector2(5, -6);
        }
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        return t;
    }

    // A fragment's or bar's keyline: a thin ink outline (and, on type, a hard ink drop), so it reads over any ground without
    // anything behind it being dimmed.
    static void Keyline(GameObject go, bool drop)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = AkiraPalette.Ink;
        o.effectDistance = KeylineDistance;
        if (!drop) return;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = AkiraPalette.Ink;
        sh.effectDistance = KeylineDrop;
    }

    // The fragments' glyphs at the size they are drawn, rasterised once per run (as "ASCENDING" comes up), not as a hitch
    // on the glitch's first frame.
    void Warm(Plan p, float s)
    {
        var face = noise[0] != null ? noise[0].font : null;
        if (face == null || !face.dynamic) return;
        int px = Mathf.Max(1, Mathf.RoundToInt(NoiseFontSize * s));
        face.RequestCharactersInTexture(p.Decode + string.Concat(p.Noise) + Hex + "x", px, FontStyle.BoldAndItalic);
    }

    static readonly Color[] BarColors = { AkiraPalette.Bone, TagPalette.Danger, AkiraPalette.Cyan };

    void Apply(Plan p, Frame f)
    {
        float s = Mathf.Max(.0001f, p.Fit.Scale);
        scaler.scaleFactor = s;
        canvas.scaleFactor = s;
        root.gameObject.SetActive(true);
        if (warmed != p) { warmed = p; Warm(p, s); }
        Vector2 half = p.Screen * .5f;
        // the card, on the banner's spot
        var fit = f.Target || p.Source == null ? p.Target.Fit : p.Source.Fit;
        card.anchoredPosition = fit.CardOffset;
        // the danger card: the climb's calm info card until the hack takes it (SlabDanger), then red and strobing
        if (artFit.Slab != fit.Slab || artFit.Kicker != fit.Kicker || artFit.ContentX != fit.ContentX || artDanger != f.SlabDanger || !artLaid)
        {
            artFit = fit;
            artLaid = true;
            artDanger = f.SlabDanger;
            art.Tone(f.SlabDanger ? TagPalette.Role.Danger : TagPalette.Role.Info);
            art.Lay(fit);
            if (f.SlabDanger) art.SetKicker(AltitudeTuning.LockKickerFor(p.Message), fit.ContentWidth);
        }
        art.Show(f.SlabShown);
        art.Strobe(!f.SlabDim);
        art.Bar(1f);
        var srt = art.Root;
        srt.localScale = new Vector3(f.SlabScale.x, f.SlabScale.y, 1f);
        srt.anchoredPosition = new Vector2(f.SlabX, 0f);
        type.localScale = new Vector3(f.TextScale, f.TextScale, 1f);
        type.anchoredPosition = new Vector2(f.TextX + fit.ContentX, -2f);
        Line(title, titleRed, titleCyan, f.Title, f.TitleSize, f.TitleY, f);
        bool hasSub = f.Sub != null;
        sub.gameObject.SetActive(hasSub); subRed.gameObject.SetActive(hasSub); subCyan.gameObject.SetActive(hasSub);
        if (hasSub) Line(sub, subRed, subCyan, f.Sub, f.SubSize, f.SubY, f);
        // the fragments
        for (int i = 0; i < NoiseSlots; i++)
        {
            var t = noise[i];
            t.enabled = f.NoiseOn[i];
            if (!f.NoiseOn[i]) continue;
            t.text = f.Noise[i];
            t.color = BarColors[f.NoiseColor[i]];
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

    void Line(Text main, Text red, Text cyan, string text, int size, float y, Frame f)
    {
        var box = new Vector2(1600f, size * 1.6f + 20f);
        Set(main, text, size, box, f.TextShown);
        Set(red, text, size, box, f.TextShown && f.Ghost != 0f);
        Set(cyan, text, size, box, f.TextShown && f.Ghost != 0f);
        main.color = AkiraPalette.Bone;
        red.color = AkiraPalette.WithAlpha(TagPalette.Danger, .85f);
        cyan.color = new Color(AkiraPalette.Cyan.r, AkiraPalette.Cyan.g, AkiraPalette.Cyan.b, .7f);
        main.rectTransform.anchoredPosition = new Vector2(0f, y);
        red.rectTransform.anchoredPosition = new Vector2(f.Ghost, y);
        cyan.rectTransform.anchoredPosition = new Vector2(-f.Ghost, y);
    }

    static void Set(Text t, string text, int size, Vector2 box, bool shown)
    {
        t.enabled = shown;
        t.text = text ?? "";
        t.fontSize = Mathf.Max(1, size);
        t.rectTransform.sizeDelta = box;
    }

    static void Put(RectTransform rt, Rect px, Vector2 half, float s)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(px.width / s, px.height / s);
        rt.anchoredPosition = new Vector2((px.center.x - half.x) / s, (px.center.y - half.y) / s);
    }
}
