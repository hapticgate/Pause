using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Transient centre-screen announcement ("FROST", "PORTAL OPEN", "ASCENT DENIED\nTHE SAND HAS US").
// Self-building so it needs no scene wiring.
//
// Styled as an Akira title card (docs/art-style.md): BONE type with an INK
// outline over a title slab in the message's TagPalette role (DeathPanel/dp_slab
// and its palette swaps): INFO's indigo / teal for worlds, portals, landings and
// the altitude calls, WARN's amber for ENTER THE PORTAL, REWARD's gold for the
// LOW PASS tally, and DANGER's red only for the locked climb (Style.Alarm), whose
// slab strobes red / blood at TagPalette.StrobeHz while it is up (the slab only,
// never the screen; its clock holds while the world is frozen). Flipbook timing
// rather than a fade: the slab snaps in with an overshoot, the word pops in a
// tick later, holds, and the card wipes off. Every pose is held on 24 fps
// ticks. Unscaled time throughout: the banner must still animate while the
// world is frozen at timeScale 0.
//
// FIT (Layout, pure; AltitudeBannerFitTest): the card is laid out in its own
// canvas units, 800x1200 reference with Expand (one unit is the same size it
// always was, so a short banner looks exactly as before), and every pose of
// its intro -- the slab's 1.12 overshoot, the word's 1.35 pop, the alarm's
// slam and jitter -- stays inside the safe area with SafeMargin units to
// spare. A message too wide for that shrinks its type, down to MinFontSize,
// then wraps onto a second line, then shrinks again (to HardMinFontSize).
// "TITLE\nsubtitle" is an explicit two-line card: the second line is set
// smaller (SubRatio) under the first.
//
// STYLES: Classic (the default) as above; Alarm slams in big and glitches for
// four ticks (visibility flicker + a few units of horizontal jitter) before it
// settles, and glitches out. With ReducedMotion on, the alarm keeps its slam
// but drops the flicker and the jitter.
public class WorldBanner : MonoBehaviour
{
    public enum Style { Classic = 0, Alarm = 1 }

    // ---- the card's metrics, canvas units ----
    public static readonly Vector2 Reference = new Vector2(800f, 1200f);   // CanvasScaler-style Expand reference
    public const int BaseFontSize = 56;
    public const int MinFontSize = 30;          // the readable floor before a long message wraps
    public const int HardMinFontSize = 20;      // only a message too long even on two lines goes under the floor
    public const float SubRatio = .6f;          // the second line of "TITLE\nsubtitle"
    public const int MinSubFontSize = 18;
    public const float MinSlabWidth = 420f;
    public const float SlabPad = 140f;          // slab width = text width + this (at the base size)
    public const float SlabHeight = 88f;        // a one-line card's slab
    public const float SlabVPad = 28f;          // a taller card's slab: text block + this
    public const float CardY = 170f;            // above the screen's centre
    public const float SafeMargin = 20f;        // kept clear inside the safe area at every intro pose
    const float TextPad = 8f;                   // the outline + cel drop shadow around the type
    const float ItalicOverhang = .12f;          // of the size: the slanted last glyph past its advance
    const float LineGap = .08f;                 // of the title's size, between title and subtitle

    // No game setting asks for reduced motion yet (OPTIONS has SOUND / MUSIC /
    // VIBRATION only): this is the switch the alarm style reads, for when one
    // does (or for tests).
    public static bool ReducedMotion;

    // One flipbook pose: slab scale x / y, slab x offset, type scale, type x offset, ticks held, shown.
    public struct Pose
    {
        public float slab, slabY, x, text, textX;
        public int ticks;
        public bool shown;
        public Pose(float slab, float slabY, float x, float text, float textX, int ticks, bool shown = true)
        {
            this.slab = slab; this.slabY = slabY; this.x = x; this.text = text; this.textX = textX; this.ticks = ticks; this.shown = shown;
        }
    }

    static readonly Pose[] ClassicIntro =
    {
        new Pose(.35f, 1f, -120f, 0f, -60f, 1),
        new Pose(1.12f, 1f, 12f, 0f, 6f, 1),      // overshoot
        new Pose(.97f, 1f, 0f, 1.35f, 0f, 2),     // the word pops big
        new Pose(1f, 1f, 0f, .94f, 0f, 2),
        new Pose(1f, 1f, 0f, 1f, 0f, 0),
    };
    static readonly Pose[] ClassicOutro =
    {
        new Pose(1.04f, 1f, -8f, 1.06f, -4f, 1),  // anticipation: lean back
        new Pose(.7f, 1f, 140f, 1f, 70f, 1),      // smear off to the right
        new Pose(.25f, 1f, 320f, 0f, 160f, 1),
    };
    // The alarm: slams in oversized, then four glitch ticks (blink + jitter) and it holds.
    static readonly Pose[] AlarmIntro =
    {
        new Pose(1.14f, 1.3f, 0f, 1.14f, 0f, 1),            // slam
        new Pose(.97f, 1f, 6f, .97f, 6f, 1, false),         // glitch: out, jolted right
        new Pose(1.04f, 1f, -5f, 1.04f, -5f, 1),
        new Pose(1f, 1f, 4f, 1f, 4f, 1, false),
        new Pose(1f, 1f, -2f, 1f, -2f, 1),
        new Pose(1f, 1f, 0f, 1f, 0f, 0),
    };
    static readonly Pose[] AlarmIntroCalm =
    {
        new Pose(1.14f, 1.3f, 0f, 1.14f, 0f, 1),
        new Pose(.97f, 1f, 0f, .97f, 0f, 1),
        new Pose(1.04f, 1f, 0f, 1.04f, 0f, 1),
        new Pose(1f, 1f, 0f, 1f, 0f, 0),
    };
    static readonly Pose[] AlarmOutro =
    {
        new Pose(1.03f, 1f, 0f, 1.03f, 0f, 1),
        new Pose(1f, 1f, 5f, 1f, 5f, 1, false),
        new Pose(1f, 1f, -4f, 1f, -4f, 1),
        new Pose(1f, .3f, 0f, 0f, 0f, 1),                   // collapses to a line
    };
    static readonly Pose[] AlarmOutroCalm =
    {
        new Pose(1.03f, 1f, 0f, 1.03f, 0f, 1),
        new Pose(1f, .6f, 0f, .6f, 0f, 1),
        new Pose(1f, .3f, 0f, 0f, 0f, 1),
    };

    public static Pose[] IntroFor(Style style) { return style == Style.Alarm ? (ReducedMotion ? AlarmIntroCalm : AlarmIntro) : ClassicIntro; }
    public static Pose[] OutroFor(Style style) { return style == Style.Alarm ? (ReducedMotion ? AlarmOutroCalm : AlarmOutro) : ClassicOutro; }

    // ---- the layout, pure ----

    // A laid-out card. Canvas units unless named Px; screen px have their origin bottom-left.
    public struct Fit
    {
        public Rect CardScreenRect;     // the card's largest footprint over its intro (slab and type, with outline), screen px
        public float Scale;             // screen px per canvas unit
        public int FontSize;            // the title's (canvas units: Text.fontSize)
        public int SubFontSize;         // the second line's; 0 when there is none
        public float FontPx { get { return FontSize * Scale; } }
        public float SubFontPx { get { return SubFontSize * Scale; } }
        public int Lines;               // title lines (1, or 2 when it wrapped) + the subtitle
        public string Title;            // as set on the title Text ("\n" where it wrapped)
        public string Subtitle;         // null when none
        public Vector2 Slab;            // the slab's size at rest
        public float TextWidth;         // the widest line at rest
        public float TitleY, SubY;      // the lines' centres from the card's
        public float TitleHeight, SubHeight;
        public Vector2 CardOffset;      // the card's anchoredPosition from the screen's centre
        public float HalfRoom;          // the widest half-extent a pose may reach from the card's centre
        public Rect SafeRect;           // the safe area it was fitted to, screen px (a card's: the safe area inside the lane)
        public bool Fits;               // every intro pose is inside SafeRect with SafeMargin to spare
        // ---- the danger card (DangerCard / LayoutCard): Slab is the whole card; the type sits right of its tab ----
        public bool IsCard;
        public string Kicker;           // the small line over the title ("WARNING // BOSS")
        public int KickerSize;
        public float KickerY;           // its centre from the card's
        public float KickerWidth;       // at rest, units
        public float TabWidth;          // the left tab (the warning triangle), inside the card
        public float ContentX;          // the type column's centre from the card's (right of the tab)
        public float ContentWidth;      // the type column's width (the bar's)
        public float BarY, BarHeight;   // the timer bar under the title
    }

    // ---- the card's metrics, canvas units at the base title size (they scale with the title) ----
    public const float CardTab = 66f, CardMinTab = 44f;     // the warning tab
    public const float CardPadX = 30f, CardMinPadX = 18f;   // the type column's side padding
    public const float CardPadY = 16f, CardMinPadY = 10f;   // top and bottom padding
    public const int KickerBase = 24, MinKickerSize = 18;
    public const float CardGap = 6f, CardBarGap = 10f, CardBar = 7f, CardMinBar = 4f;
    public const float MinCardWidth = 380f;

    // Lays `message` out for the screen ScreenInfo describes now.
    public static Fit Layout(string message, Style style = Style.Classic)
    {
        return Layout(message, style, ScreenInfo.Size, ScreenInfo.SafeArea, BannerFont());
    }

    public static float ScaleFor(Vector2 screen)
    {
        if (screen.x <= 0f || screen.y <= 0f) return 1f;
        return Mathf.Min(screen.x / Reference.x, screen.y / Reference.y);
    }

    // (`scale`: the canvas's own scale when it is known -- the live banner's, which a scale floor may have raised; 0: the
    // 800x1200 Expand scale for `screen`)
    public static Fit Layout(string message, Style style, Vector2 screen, Rect safe, Font font, float scale = 0f)
    {
        return Layout(message, style, screen, safe, font, scale, null, false);
    }

    // The danger card (DangerCard): `kicker` over `message` ("TITLE" or "TITLE\nsub") beside the warning tab, a timer bar
    // under it; fitted like the banner (shrink, wrap, shrink), every intro pose inside the safe area.
    public static Fit LayoutCard(string kicker, string message, Style style, Vector2 screen, Rect safe, Font font, float scale = 0f)
    {
        return Layout(message, style, screen, safe, font, scale, kicker ?? "", true);
    }

    static Fit Layout(string message, Style style, Vector2 screen, Rect safe, Font font, float scale, string kicker, bool card)
    {
        float s = scale > 0f ? scale : ScaleFor(screen);
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, screen.x, screen.y);
        // A danger card keeps every pose inside the visible lane too (TopBand.LaneRect: between the drawn rails), so on a
        // wide window it never sits under a rail; the banner's classic slab keeps the whole safe area.
        if (card) safe = TopBand.LaneRect(safe, screen);
        var poses = IntroFor(style);

        string text = message ?? "";
        string title = text, sub = null;
        int nl = text.IndexOf('\n');
        if (nl >= 0) { title = text.Substring(0, nl); sub = text.Substring(nl + 1).Replace('\n', ' '); if (sub.Length == 0) sub = null; }

        float lineK = LineFactor(font);
        // Widths at the base size; every other size scales them (one glyph request per Show, no atlas churn).
        float subBase = sub != null ? Measure(font, sub, BaseFontSize, s) : 0f;
        string[] lines = { title };
        float[] lineBase = { Measure(font, title, BaseFontSize, s) };
        float kickerBase = card ? Measure(font, kicker, KickerBase, s) : 0f;

        // Horizontal room: the card is centred on the safe area's (a card: the lane's) centre line.
        float halfRoom = safe.width * .5f / s - SafeMargin;
        float vRoom = safe.height / s - 2f * SafeMargin;

        Fit best = default(Fit);
        for (int pass = 0; pass < 3; pass++)
        {
            int floor = pass == 2 ? HardMinFontSize : MinFontSize;
            for (int f = BaseFontSize; f >= floor; f--)
            {
                var fit = Measure(lines, lineBase, sub, subBase, f, lineK, poses, card, kickerBase);
                best = fit;
                if (fit.HalfRoom <= halfRoom && 2f * VExtent(fit, poses) <= vRoom) { best.Fits = true; goto placed; }
            }
            if (pass == 0)
            {
                // Too wide at the floor: wrap the title at the space that balances its two lines best.
                string[] split = Wrap(title, font, s);
                if (split == null) pass = 1;    // (one word: nothing to wrap; straight to the hard floor)
                else { lines = split; lineBase = new[] { Measure(font, split[0], BaseFontSize, s), Measure(font, split[1], BaseFontSize, s) }; }
            }
        }
    placed:
        best.Scale = s;
        best.Title = string.Join("\n", lines);
        best.Subtitle = sub;
        best.Kicker = card ? kicker : null;
        best.Lines = lines.Length + (sub != null ? 1 : 0);
        best.SafeRect = safe;

        // Place it: CardY above the screen's centre, nudged to keep every pose inside the safe area vertically.
        float halfX = best.HalfRoom, halfY = VExtent(best, poses);
        float cx = safe.center.x;
        float cy = screen.y * .5f + CardY * s;
        float lo = safe.yMin + (SafeMargin + halfY) * s, hi = safe.yMax - (SafeMargin + halfY) * s;
        cy = lo <= hi ? Mathf.Clamp(cy, lo, hi) : safe.center.y;
        best.CardOffset = new Vector2((cx - screen.x * .5f) / s, (cy - screen.y * .5f) / s);
        best.CardScreenRect = new Rect(cx - halfX * s, cy - halfY * s, 2f * halfX * s, 2f * halfY * s);
        return best;
    }

    // The card at title size `f`: slab, text block, and its widest half-extent over `poses`.
    static Fit Measure(string[] lines, float[] lineBase, string sub, float subBase, int f, float lineK, Pose[] poses,
                       bool card = false, float kickerBase = 0f)
    {
        var fit = new Fit();
        fit.FontSize = f;
        fit.SubFontSize = sub != null ? Mathf.Max(MinSubFontSize, Mathf.RoundToInt(f * SubRatio)) : 0;
        float k = f / (float)BaseFontSize, ks = fit.SubFontSize / (float)BaseFontSize;
        float tw = 0f;
        foreach (float w in lineBase) tw = Mathf.Max(tw, w * k);
        if (sub != null) tw = Mathf.Max(tw, subBase * ks);
        fit.TextWidth = tw;

        fit.TitleHeight = lines.Length * f * lineK;
        fit.SubHeight = sub != null ? fit.SubFontSize * lineK : 0f;
        float gap = sub != null ? f * LineGap : 0f;
        float block = fit.TitleHeight + gap + fit.SubHeight;
        fit.TitleY = block * .5f - fit.TitleHeight * .5f;
        fit.SubY = -block * .5f + fit.SubHeight * .5f;

        float slabW, slabH;
        if (card)
        {
            // [tab | kicker / title (/ sub) / bar], the type centred in its column
            fit.IsCard = true;
            fit.KickerSize = Mathf.Max(MinKickerSize, Mathf.RoundToInt(KickerBase * k));
            fit.KickerWidth = kickerBase * fit.KickerSize / KickerBase;
            fit.TabWidth = Mathf.Max(CardMinTab, CardTab * k);
            float padX = Mathf.Max(CardMinPadX, CardPadX * k), padY = Mathf.Max(CardMinPadY, CardPadY * k);
            float kickerH = fit.KickerSize * lineK, gapK = CardGap * k, gapB = CardBarGap * k;
            fit.BarHeight = Mathf.Max(CardMinBar, CardBar * k);
            float column = Mathf.Max(tw + 2f * (TextPad + ItalicOverhang * f), fit.KickerWidth + 2f * TextPad);
            slabW = Mathf.Max(MinCardWidth, fit.TabWidth + column + 2f * padX);
            slabH = padY + kickerH + gapK + block + gapB + fit.BarHeight + padY;
            fit.ContentWidth = slabW - fit.TabWidth - 2f * padX;
            fit.ContentX = fit.TabWidth * .5f;
            float top = slabH * .5f;
            fit.KickerY = top - padY - kickerH * .5f;
            float blockTop = top - padY - kickerH - gapK;
            fit.TitleY = blockTop - fit.TitleHeight * .5f;
            fit.SubY = blockTop - block + fit.SubHeight * .5f;
            fit.BarY = blockTop - block - gapB - fit.BarHeight * .5f;
        }
        else
        {
            float pad = Mathf.Max(90f, SlabPad * k);
            slabW = Mathf.Max(MinSlabWidth, tw + pad);
            slabH = lines.Length == 1 && sub == null ? SlabHeight : Mathf.Max(SlabHeight, block + SlabVPad);
        }
        fit.Slab = new Vector2(slabW, slabH);

        float textHalf = tw * .5f + TextPad + ItalicOverhang * f;
        float half = 0f;
        foreach (var p in poses)
        {
            half = Mathf.Max(half, p.slab * slabW * .5f + Mathf.Abs(p.x));
            if (p.text > 0f) half = Mathf.Max(half, p.text * textHalf + Mathf.Abs(p.textX) + fit.ContentX);
        }
        fit.HalfRoom = half;
        return fit;
    }

    static float VExtent(Fit fit, Pose[] poses)
    {
        float block = fit.TitleHeight + (fit.SubHeight > 0f ? fit.FontSize * LineGap + fit.SubHeight : 0f);
        // (on the card the block sits off-centre: its far edge from the card's centre)
        float reach = fit.IsCard ? Mathf.Max(Mathf.Abs(fit.TitleY + fit.TitleHeight * .5f), Mathf.Abs(fit.SubHeight > 0f ? fit.SubY - fit.SubHeight * .5f : fit.TitleY - fit.TitleHeight * .5f)) + TextPad
                                 : block * .5f + TextPad;
        float half = 0f;
        foreach (var p in poses)
        {
            half = Mathf.Max(half, p.slabY * fit.Slab.y * .5f);
            half = Mathf.Max(half, p.text * reach);
        }
        return half;
    }

    static string[] Wrap(string title, Font font, float s)
    {
        string[] best = null;
        float bestW = float.MaxValue;
        for (int i = 0; i < title.Length; i++)
        {
            if (title[i] != ' ') continue;
            string a = title.Substring(0, i).TrimEnd(), b = title.Substring(i + 1).TrimStart();
            if (a.Length == 0 || b.Length == 0) continue;
            float w = Mathf.Max(Measure(font, a, BaseFontSize, s), Measure(font, b, BaseFontSize, s));
            if (w < bestW) { bestW = w; best = new[] { a, b }; }
        }
        return best;
    }

    static float LineFactor(Font font)
    {
        return font != null && font.fontSize > 0 && font.lineHeight > 0 ? font.lineHeight / (float)font.fontSize : 1.25f;
    }

    // A line's width in canvas units at `size`: the sum of its glyphs' advances at that size, as a legacy Text lays a line
    // out. One glyph request at the size itself, whatever the screen's scale.
    public static float Measure(Font font, string line, int size, float s)
    {
        if (string.IsNullOrEmpty(line)) return 0f;
        if (font == null) return line.Length * size * .8f;
        font.RequestCharactersInTexture(line, size, FontStyle.BoldAndItalic);
        float width = 0f;
        for (int i = 0; i < line.Length; i++)
        {
            CharacterInfo info;
            width += font.GetCharacterInfo(line[i], out info, size, FontStyle.BoldAndItalic) ? info.advance : size * .6f;
        }
        return width;
    }

    // ---- the live card ----

    static WorldBanner instance;
    Text label, sub;
    Image slab;
    Sprite[] slabs;                 // per TagPalette.Role (Danger, Warn, Info, Reward, Rare, Neutral)
    TagPalette.Role role = TagPalette.Role.Info;
    float strobeClock;
    DangerCardArt art;              // the danger card's pieces (DangerCard), over the slab and under the type
    bool cardMode;
    DangerCard.Effect effect;
    string fullTitle;
    float cardClock, cardSeconds;
    RectTransform card, type;
    Canvas canvas;
    CanvasScaler scaler;
    Coroutine running;
    Fit current;

    public static void Show(string message, float seconds = 2.5f, Style style = Style.Classic)
    {
        Show(message, seconds, style, DefaultRole(style));
    }

    public static void Show(string message, float seconds, Style style, TagPalette.Role role)
    {
        if (instance == null) instance = Build();
        instance.Play(message, seconds, style, role);
    }

    // What a banner means when its caller does not say: the alarm is danger, everything else information.
    public static TagPalette.Role DefaultRole(Style style) { return style == Style.Alarm ? TagPalette.Role.Danger : TagPalette.Role.Info; }

    // The live card's role and slab, and whether its slab is in the strobe's dim pose (tests, the screen-fit tool).
    public static TagPalette.Role ShownRole { get { return instance != null ? instance.role : TagPalette.Role.Info; } }
    public static Sprite ShownSlab { get { return instance != null && instance.slab != null ? instance.slab.sprite : null; } }
    public static Color ShownSlabColor { get { return instance != null && instance.slab != null ? instance.slab.color : Color.clear; } }
    public static Color ShownSlabTint { get { return instance != null && instance.slab != null ? instance.slab.canvasRenderer.GetColor() : Color.white; } }

    // ---- the danger card (DangerCard.Show) ----
    public static void ShowCard(string kicker, string message, float seconds, Style style, TagPalette.Role role, DangerCard.Effect effect)
    {
        if (instance == null) instance = Build();
        instance.PlayCard(kicker, message, seconds, style, role, effect);
    }

    // A banner or a danger card is on screen (its coroutine is running): the first-time hints wait for it.
    public static bool Showing { get { return instance != null && instance.running != null; } }
    public static bool CardUp { get { return instance != null && instance.cardMode && instance.card != null && instance.card.gameObject.activeInHierarchy; } }
    public static DangerCardArt CardArt { get { return instance != null ? instance.art : null; } }
    public static Fit Current { get { return instance != null ? instance.current : default(Fit); } }
    public static string ShownTitle { get { return instance != null && instance.label != null ? instance.label.text : ""; } }

    // The card's footprint while it is up, screen px (origin bottom-left);
    // empty when hidden. The codex toast drops in under it rather than over
    // it (on a short phone the toast, below a stacked read-out, reaches it).
    // Its largest intro pose, so it covers the whole card at every pose.
    public static Rect ScreenRect
    {
        get
        {
            if (instance == null || instance.card == null || !instance.card.gameObject.activeInHierarchy) return default(Rect);
            return instance.current.CardScreenRect;
        }
    }

    static Font BannerFont()
    {
        // (looked up each time: no font is kept in a static across scenes)
        if (instance != null && instance.label != null && instance.label.font != null) return instance.label.font;
        return OrbitronOrBuiltin();
    }

    static WorldBanner Build()
    {
        var root = new GameObject("~WorldBanner",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;

        // The scenes' own scaler (800x1200, Expand), as it always was; the card is fitted at whatever scale the canvas
        // ends up with (Run / ShowAtRest hand Layout the canvas's scale).
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var cardGo = new GameObject("Card", typeof(RectTransform));
        cardGo.transform.SetParent(root.transform, false);
        var cardRt = (RectTransform)cardGo.transform;
        cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(640, 110);
        cardRt.anchoredPosition = new Vector2(0, CardY);

        var slabGo = new GameObject("Slab", typeof(Image));
        slabGo.transform.SetParent(cardRt, false);
        var slabImage = slabGo.GetComponent<Image>();
        slabImage.raycastTarget = false;
        var slabRt = (RectTransform)slabGo.transform;
        slabRt.anchorMin = slabRt.anchorMax = slabRt.pivot = new Vector2(0.5f, 0.5f);
        slabRt.sizeDelta = new Vector2(640, SlabHeight);

        var cardArt = DangerCardArt.Build(cardRt, OrbitronOrBuiltin());
        cardArt.Show(false);

        var typeGo = new GameObject("Type", typeof(RectTransform));
        typeGo.transform.SetParent(cardRt, false);
        var typeRt = (RectTransform)typeGo.transform;
        typeRt.anchorMin = typeRt.anchorMax = typeRt.pivot = new Vector2(0.5f, 0.5f);
        typeRt.sizeDelta = new Vector2(760, 110);
        typeRt.anchoredPosition = new Vector2(0, -2);

        var banner = root.AddComponent<WorldBanner>();
        banner.label = BuildText("Label", typeRt, BaseFontSize);
        banner.sub = BuildText("Sub", typeRt, Mathf.RoundToInt(BaseFontSize * SubRatio));
        banner.slab = slabImage;
        banner.art = cardArt;
        var roles = (TagPalette.Role[])System.Enum.GetValues(typeof(TagPalette.Role));
        banner.slabs = new Sprite[roles.Length];
        foreach (var r in roles) banner.slabs[(int)r] = Resources.Load<Sprite>(TagPalette.Slab(r));
        banner.SetRole(TagPalette.Role.Info);
        banner.card = cardRt;
        banner.type = typeRt;
        banner.canvas = canvas;
        banner.scaler = scaler;
        cardGo.SetActive(false);
        return banner;
    }

    static Text BuildText(string name, RectTransform parent, int size)
    {
        var textGo = new GameObject(name, typeof(Text), typeof(Outline), typeof(Shadow));
        textGo.transform.SetParent(parent, false);

        var text = textGo.GetComponent<Text>();
        text.font = OrbitronOrBuiltin();
        text.fontSize = size;
        text.fontStyle = FontStyle.BoldAndItalic;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = AkiraPalette.Bone;
        text.raycastTarget = false;
        text.lineSpacing = 1f;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;   // Layout has already broken the lines
        text.verticalOverflow = VerticalWrapMode.Overflow;

        var outline = textGo.GetComponent<Outline>();
        outline.effectColor = AkiraPalette.Ink;
        outline.effectDistance = new Vector2(3, -3);
        // A hard ink cel drop under the outline, like the guide's UI type.
        var shadow = textGo.GetComponent<Shadow>();
        shadow.effectColor = AkiraPalette.Ink;
        shadow.effectDistance = new Vector2(5, -6);

        var rt = textGo.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(760, 110);
        text.text = "";
        return text;
    }

    // The scenes use Orbitron Bold (the guide's UI face); borrow it from any
    // Text already loaded, else fall back to the built-in font.
    public static Font OrbitronOrBuiltin()
    {
        foreach (var f in Resources.FindObjectsOfTypeAll<Font>())
            if (f != null && f.name.StartsWith("Orbitron")) return f;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Play(string message, float seconds, Style style, TagPalette.Role role)
    {
        if (running != null) StopCoroutine(running);
        SetRole(role);
        cardMode = false;
        running = StartCoroutine(Run(message, seconds, style, null));
    }

    void PlayCard(string kicker, string message, float seconds, Style style, TagPalette.Role r, DangerCard.Effect fx)
    {
        if (running != null) StopCoroutine(running);
        SetRole(r);
        cardMode = true;
        effect = fx;
        art.Tone(r);
        running = StartCoroutine(Run(message, seconds, style, kicker ?? ""));
    }

    // The slab in `role`'s colours (its sprite, or a flat fill where the sprite is missing), at the strobe's lit pose.
    void SetRole(TagPalette.Role r)
    {
        role = r;
        strobeClock = 0f;
        var sprite = slabs != null ? slabs[(int)r] : null;
        slab.sprite = sprite;
        slab.color = sprite != null ? Color.white : TagPalette.SlabFallback(r);
        slab.canvasRenderer.SetColor(Color.white);
    }

    // A danger banner's slab (or card's tab, border and bar) strobes red / blood (TagPalette.StrobeTint) on a clock that
    // holds while the world is frozen; a card's timer bar drains over its hold, and a typing title types.
    void TickStrobe(float unscaledDt)
    {
        float dt = TagPalette.StrobeDt(unscaledDt);
        if (cardMode) TickCard(dt);
        if (role != TagPalette.Role.Danger) return;
        strobeClock += dt;
        if (cardMode) art.Strobe(TagPalette.StrobeOn(strobeClock));
        else slab.canvasRenderer.SetColor(TagPalette.StrobeTint(strobeClock));
    }

    bool holding;
    float holdClock;

    void TickCard(float dt)
    {
        cardClock += dt;
        if (holding) holdClock += dt;
        art.Bar(holding && cardSeconds > 0f ? 1f - holdClock / cardSeconds : 1f);
        if (effect == DangerCard.Effect.TypeOn) TypeOn(cardClock);
    }

    // The title types in left to right (the rest held invisible, so the line never shifts), jolting a few units a tick.
    void TypeOn(float t)
    {
        if (string.IsNullOrEmpty(fullTitle)) return;
        float k = Mathf.Clamp01(t / DangerCard.TypeOnSeconds);
        int n = Mathf.RoundToInt(fullTitle.Length * k);
        string want = n >= fullTitle.Length ? fullTitle : fullTitle.Substring(0, n) + "<color=#00000000>" + fullTitle.Substring(n) + "</color>";
        label.supportRichText = n < fullTitle.Length;
        if (label.text != want) label.text = want;
        int tick = Mathf.FloorToInt(t * 24f);
        float jx = k < 1f ? ((tick * 7) % 5 - 2) * DangerCard.TypeJitter * .5f : 0f;
        var lrt = label.rectTransform;
        lrt.anchoredPosition = new Vector2(jx, current.TitleY);
    }

    // The card put up at its rest pose with `message`, fitted to the screen as Show fits it, with no coroutine (the screen-fit
    // tool and tests, which run in edit mode).
    void ShowAtRest(string message)
    {
        ShowAtRestAs(message, (int)Style.Classic, (int)TagPalette.Role.Info, 0f);
    }

    // The danger card at rest (ints: the tools call it by reflection): `strobeSeconds` into its strobe, the bar at `bar01`,
    // `typed01` of a typing title in.
    void ShowCardAtRest(string kicker, string message, int style, int role, float strobeSeconds, float bar01)
    {
        SetRole((TagPalette.Role)role);
        art.Tone((TagPalette.Role)role);
        card.gameObject.SetActive(true);
        Lay(LayoutCard(kicker, message, (Style)style, ScreenInfo.Size, ScreenInfo.SafeArea, label.font, canvas.scaleFactor));
        Apply(new Pose(1f, 1f, 0f, 1f, 0f, 0));
        art.Bar(bar01);
        if ((TagPalette.Role)role == TagPalette.Role.Danger) art.Strobe(TagPalette.StrobeOn(strobeSeconds));
    }

    // ... in a given style and role, `strobeSeconds` into a danger card's strobe (ints: the tools call it by reflection).
    void ShowAtRestAs(string message, int style, int role, float strobeSeconds)
    {
        SetRole((TagPalette.Role)role);
        card.gameObject.SetActive(true);
        Lay(Layout(message, (Style)style, ScreenInfo.Size, ScreenInfo.SafeArea, label.font, canvas.scaleFactor));
        Apply(new Pose(1f, 1f, 0f, 1f, 0f, 0));
        TickStrobeTo(strobeSeconds);
    }

    void TickStrobeTo(float seconds)
    {
        if (role != TagPalette.Role.Danger) return;
        strobeClock = seconds;
        slab.canvasRenderer.SetColor(TagPalette.StrobeTint(strobeClock));
    }

    void Lay(Fit fit)
    {
        current = fit;
        cardMode = fit.IsCard;
        if (fit.IsCard) art.Lay(fit);
        art.Show(false);
        fullTitle = fit.Title;
        label.supportRichText = false;
        card.anchoredPosition = fit.CardOffset;
        card.sizeDelta = new Vector2(fit.HalfRoom * 2f, fit.Slab.y);
        slab.rectTransform.sizeDelta = fit.Slab;

        label.fontSize = fit.FontSize;
        label.text = fit.Title;
        var lrt = label.rectTransform;
        lrt.sizeDelta = new Vector2(fit.TextWidth + 80f, fit.TitleHeight + 20f);
        lrt.anchoredPosition = new Vector2(0f, fit.TitleY);

        bool hasSub = fit.Subtitle != null;
        sub.gameObject.SetActive(hasSub);
        sub.fontSize = Mathf.Max(1, fit.SubFontSize);
        sub.text = hasSub ? fit.Subtitle : "";
        var srt = sub.rectTransform;
        srt.sizeDelta = new Vector2(fit.TextWidth + 80f, fit.SubHeight + 20f);
        srt.anchoredPosition = new Vector2(0f, fit.SubY);
    }

    IEnumerator Run(string message, float seconds, Style style, string kicker)
    {
        // (the canvas's scale is its scaler's -- 800x1200 Expand, and any scale floor on top: the card is fitted at THAT scale)
        var fit = kicker != null ? LayoutCard(kicker, message, style, ScreenInfo.Size, ScreenInfo.SafeArea, label.font, canvas.scaleFactor)
                                 : Layout(message, style, ScreenInfo.Size, ScreenInfo.SafeArea, label.font, canvas.scaleFactor);
        card.gameObject.SetActive(true);
        Lay(fit);
        cardClock = holdClock = 0f;
        cardSeconds = seconds;
        holding = false;
        if (cardMode) { art.Bar(1f); TickCard(0f); }

        yield return Poses(IntroFor(style));
        holding = true;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            TickStrobe(Time.unscaledDeltaTime);
            yield return null;
        }
        holding = false;
        yield return Poses(OutroFor(style));

        label.text = "";
        sub.text = "";
        art.Show(false);
        card.gameObject.SetActive(false);
        cardMode = false;
        running = null;
    }

    IEnumerator Poses(Pose[] poses)
    {
        foreach (var p in poses)
        {
            Apply(p);
            float hold = p.ticks / 24f;
            for (float t = 0; t < hold; t += Time.unscaledDeltaTime)
            {
                TickStrobe(Time.unscaledDeltaTime);
                yield return null;
            }
        }
    }

    // The largest x offset a pose of slab scale `scale` may take and stay inside the safe area: the intro always fits,
    // the outro's smear is held at the edge rather than run off it.
    public static float ClampOffset(Fit fit, float scale, float x)
    {
        float room = Mathf.Max(0f, fit.SafeRect.width * .5f / Mathf.Max(fit.Scale, .0001f) - SafeMargin - scale * fit.Slab.x * .5f);
        return Mathf.Clamp(x, -room, room);
    }

    void Apply(Pose p)
    {
        var s = slab.rectTransform;
        float x = ClampOffset(current, p.slab, p.x);
        s.localScale = new Vector3(p.slab, p.slabY, 1f);
        s.anchoredPosition = new Vector2(x, 0f);
        type.localScale = new Vector3(p.text, p.text, 1f);
        type.anchoredPosition = new Vector2(p.textX + (cardMode ? current.ContentX : 0f), -2f);
        if (cardMode)
        {
            art.Root.localScale = s.localScale;
            art.Root.anchoredPosition = s.anchoredPosition;
            art.Show(p.shown);
        }
        slab.enabled = p.shown && !cardMode;
        label.enabled = p.shown;
        sub.enabled = p.shown;
    }
}
