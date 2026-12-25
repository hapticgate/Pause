using UnityEngine;

// THE CHEST / VAULT OPENING (RunLevel.Active): something inside the box knocks to get out, it cracks along its seam and
// breaks apart (ChestMonster: the knocks and the flying pieces), then its pick opens (DronePicks waits for it; the world is held for free, with no PAUSED
// overlay; a tap skips straight to the cards).
//
//   CHARGE     uneven knocks from inside (still between them), the lid bulging, light guttering through the seam, dust spitting out
//   CRACK      the seam splits
//   BURST      the box breaks into pieces that fly off, with the celebration (ChestCelebration)
//   (the doors, lightning and ring below are the fallback drawing for a build without the generated box frames)
// UNDER RANDOM UPGRADES an elite chest does the same IN FLIGHT: small, following the ship, under the enemies and shots, on the
// world's clock, with no hold on the world and no press taken.
//   HOLD       the light breathes; short forks keep skittering in and around the opening
//   HAND-OFF   one last pulse, into the card reveal
//
// THE LIGHT COMES OUT OF THE OPENING (user: "it looks like the box opening is under the light"): the dark space, the
// glow, the beam and its core are drawn BEHIND the doors, so the door edges overlap the light, and a one-pixel rim
// light rides each door's inner edge. The lightning, the ring and the sparks are pixel art drawn procedurally into one
// small texture on the sprite's own pixel grid (no asset; one buffer reused, nothing allocated per frame), in the
// game's palette. The boss vault is the same opening, bigger: a longer charge, more bolts and sparks, a wider ring.
//
// THE LIGHT IS EXACTLY AS TALL AS THE GAP (user, 2026-12-14: "can we have the light match the height of the box top and
// bottom open gap"; "the light is too big outside the box"). THE GAP IS THE OPENING BETWEEN THE TWO DOOR PANELS, INSIDE
// THE FRAME -- not the sprite's outline. It is MEASURED FROM THE SPRITE'S PIXELS (ChestGap.Measure, kept as ChestGap.Chest / Vault): the art draws each door
// panel's inner edge as a glowing magenta column, and the rows those two columns run over are the opening's height
// (inside the frame's top and bottom bars, under the rim and the antennae). The light starts at that top row and ends
// at that bottom row at every moment, and is never wider than the dark space between the slid-apart panels: its
// flicker changes brightness and the core's width, never its ends. Everything is laid out in the sprite's own pixels under one scaled
// root, so the beam sits on the art's pixel grid at any drawn size and on any device.
public struct ChestGap
{
    public int seam;          // the first column of the right half (sprite px from the left)
    public int bottom, top;   // the gap's rows (sprite px from the bottom), inclusive
    public int width, height; // the sprite's size, px
    public bool ok;
    public bool inner;        // measured from the door panels' glowing edges (false: the silhouette's, art with no glowing seam)
    public int Rows { get { return top - bottom + 1; } }

    // THE MEASURED OPENINGS, sprite px (as HudSkin.BoardClearPx is for the board's frames): what Measure reads from each
    // box's PNG -- the seam between the two glowing panel edges (columns 62 and 65 of both), and the rows those edges run
    // over. Kept as a table so a device's texture compression can never move them; DustLevelUpTest re-measures both PNGs
    // and checks this table. Re-measure after changing the art.
    public static readonly ChestGap Chest = new ChestGap { seam = 64, bottom = 24, top = 98, width = 128, height = 128, ok = true, inner = true };
    public static readonly ChestGap Vault = new ChestGap { seam = 64, bottom = 25, top = 100, width = 128, height = 128, ok = true, inner = true };
    public static ChestGap For(PickSource source) { return source == PickSource.BossVault ? Vault : Chest; }

    static bool Magenta(Color32 p) { return p.a > 0 && p.r > 140 && p.g < 100 && p.r > 2 * p.g && p.b > 90; }

    // `px`: the texture's pixels (row 0 at the bottom), `stride` its width; the sprite is the w x h rect at (x0, y0).
    public static ChestGap Measure(Color32[] px, int stride, int x0, int y0, int w, int h)
    {
        var g = new ChestGap { width = w, height = h, seam = w / 2, bottom = 0, top = h - 1 };
        if (px == null || w < 4 || h < 2) return g;
        // THE ART'S OWN SPLIT LINE: the two glowing (magenta) columns down the middle of the box are the door panels' facing
        // inner edges, with the dark channel between them. The seam is the middle of that channel, so neither door keeps a
        // strip of the other's glow.
        var counts = new int[w];
        int most = 0, from = Mathf.Max(1, w / 2 - 6), to = Mathf.Min(w - 1, w / 2 + 6);
        for (int x = from; x <= to; x++)
        {
            for (int y = 0; y < h; y++) if (Magenta(px[(y0 + y) * stride + x0 + x])) counts[x]++;
            most = Mathf.Max(most, counts[x]);
        }
        int a = -1, b = -1;
        for (int x = from; x <= to; x++)
        {
            if (most == 0 || counts[x] * 2 < most) continue;
            if (a < 0) a = x;
            b = x;
        }
        if (a >= 0) g.seam = (a + b + 1) / 2;
        // the frame's silhouette at the seam (the outer limit, and the fallback for art with no glowing seam)
        int lb, lt, rb, rt;
        if (!Span(px, stride, x0 + g.seam - 1, y0, h, false, out lb, out lt) || !Span(px, stride, x0 + g.seam, y0, h, false, out rb, out rt)) return g;
        g.bottom = Mathf.Max(lb, rb); g.top = Mathf.Min(lt, rt);
        // THE INNER OPENING: the rows the door panels' glowing edges run over -- inside the frame's top and bottom bars,
        // never the rim or the antennae. Where BOTH panel edges glow (so the light is never past either door).
        int ab, at, bb, bt;
        if (a >= 0 && Span(px, stride, x0 + a, y0, h, true, out ab, out at) && Span(px, stride, x0 + b, y0, h, true, out bb, out bt))
        {
            g.inner = true;
            g.bottom = Mathf.Max(g.bottom, Mathf.Max(ab, bb));
            g.top = Mathf.Min(g.top, Mathf.Min(at, bt));
        }
        g.ok = g.top > g.bottom;
        return g;
    }

    // The first and last row of column `x` that is opaque (or, `glow`: magenta).
    static bool Span(Color32[] px, int stride, int x, int y0, int h, bool glow, out int bottom, out int top)
    {
        bottom = -1; top = -1;
        for (int y = 0; y < h; y++)
        {
            var p = px[(y0 + y) * stride + x];
            if (glow ? !Magenta(p) : p.a == 0) continue;
            if (bottom < 0) bottom = y;
            top = y;
        }
        return bottom >= 0;
    }
}

public sealed class DroneChestOpening : MonoBehaviour
{
    // ---- timing and size, by box ----
    public struct Style
    {
        public float charge, crack, burst, hold, handOff;
        public int forks, sparks, ringPx;
        public bool cyan;   // the vault's bolts carry a second (cyan) colour
        public float Total { get { return charge + crack + burst + hold + handOff; } }
        public float CrackAt { get { return charge; } }
        public float BurstAt { get { return charge + crack; } }
        public float HoldAt { get { return charge + crack + burst; } }
        public float HandOffAt { get { return charge + crack + burst + hold; } }
    }
    // (user, 2026-12-22: "show the chest opening, it skips too quickly"; later "shake a bit like there is a monster inside then break open":
    // the charge is the knocking, the vault's longer and heavier. Rewards follow at once: the hold after the break is short.)
    public static readonly Style ChestStyle = new Style { charge = .90f, crack = .10f, burst = .35f, hold = .20f, handOff = .05f, forks = 3, sparks = 14, ringPx = 58 };
    public static readonly Style VaultStyle = new Style { charge = 1.15f, crack = .10f, burst = .40f, hold = .25f, handOff = .05f, forks = 6, sparks = 28, ringPx = 86, cyan = true };
    public static Style StyleOf(PickSource source) { return source == PickSource.BossVault ? VaultStyle : ChestStyle; }

    public const int SlidePx = 14;       // each door at rest, sprite px (of the 128 px art): the halves read as apart
    public const int KickPx = 4;         // the overshoot of the kick
    public const int EdgeDarkPx = 3;     // dark space left between each door's inner edge and the light
    public const int FxMargin = 48;      // the lightning texture reaches this many px past the sprite on every side
    public const float FxTicksPerSecond = 20f;   // the lightning is redrawn this often (a new jagged shape each tick)
    public const float SkipAfter = .55f;         // a deliberate NEW tap may skip only after this (a re-grab of the ship in the first half second can not)
    public const float TapGap = .08f;           // a finger must have been up this long before its next press is a tap
    public const float PopSeconds = .28f;        // the crate swells from its drawn size to PopScale as it charges (it is small in flight)
    public const float PopScale = 2f;            // fallback swell when there is no camera to size against
    public const float ChestPeakWidth = .30f, VaultPeakWidth = .34f;   // at its peak the crate is this share of the view's width
    public const float PeakViewHeight = .2f;     // ... and never more than this share of its height (wide, short screens)
    public const float FlightScale = 1.15f;      // in flight it stays small
    public const float ArriveEase = .16f;        // an opening begun away from its spot (touched early) slides there
    public const int FrozenOrder = 21, FlightOrder = -2;   // in flight: under the ship, enemies and every shot

    // Whether the opening ends now: its full length, or a NEW tap after SkipAfter, or the ship died. Pure (tests).
    public static bool Finished(float t, float total, bool newPress, bool playerDied) { return playerDied || t >= total || (newPress && t > SkipAfter); }
    public const float BloomSeconds = .07f;      // the hand-off's last moment: the only time the light blooms toward white
    public const float FlashSeconds = .1f;       // the burst's screen tint: a flash, not a held tint
    public const float FlashAlpha = .1f;
    // (palette colours only)
    static readonly Color BeamColour = Color.Lerp(AkiraPalette.Magenta, AkiraPalette.Bone, .45f), CoreColour = AkiraPalette.Bone, DarkColour = AkiraPalette.Night0;
    static readonly Color32 BoltHot = AkiraPalette.Bone, BoltMagenta = AkiraPalette.Magenta, BoltCyan = AkiraPalette.Cyan;

    // THE SHOW: from the box starting to open until its cards are up. No PAUSED! word, board, buttons or cards in it (the world
    // is held for free, DronePicks.HoldsWorld), and no gap after it: a finger lifted during the show spends nothing.
    static bool handOver;   // the opening is over and the pick has not opened yet (the same frame, or the next)
    public static bool Showing
    {
        get
        {
            if (Playing > 0) return true;
            if (handOver && !(DronePicks.BoxPending && DronePicks.CanOpen)) handOver = false;
            return handOver;
        }
    }
    public static void HandedOver() { handOver = false; }
    // THE GENERATED OPENING (Resources/PickLootbox/<box>_0..8: a 9-frame animation per box -- normal, rare, elite, legendary, boss): when the
    // frames are in the project the box plays them across the opening's length instead of drawing the doors and lightning (that drawing
    // stays as the fallback, and for the stills).
    public const string BoxArt = "PickLootbox/";
    public const int BoxFrameCount = 9;
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> boxFrames = new System.Collections.Generic.Dictionary<string, Sprite[]>();
    public static string ArtName(PickSource source, BoxTier tier)
    {
        if (source == PickSource.BossVault) return "boss";
        return tier == BoxTier.Rare ? "rare" : tier == BoxTier.Elite ? "elite" : tier == BoxTier.Legendary ? "legendary" : "normal";
    }
    public static Sprite[] FramesFor(string name)
    {
        Sprite[] f;
        if (boxFrames.TryGetValue(name, out f)) return f;
        f = new Sprite[BoxFrameCount];
        for (int i = 0; i < f.Length; i++) { f[i] = Resources.Load<Sprite>(BoxArt + name + "_" + i); if (f[i] == null) { f = null; break; } }
        boxFrames[name] = f;
        return f;
    }
    // TINTED PER WORLD: the crate's strap and core lock are neutral white. Each frame comes as two sprites cut in advance: the
    // crate with those pixels cleared (<box>_<n>) and just those pixels (<box>_<n>_tint, still shaded); the second is drawn over the
    // first with the world's cue colour as its sprite colour (Space: its magenta, as the shipped box; never pink elsewhere). No pixel is
    // read at run time.
    public static Color TintFor(int world) { return world <= 0 ? AkiraPalette.Magenta : WorldCue.Trace(world); }
    public static Sprite[] TintFramesFor(string name)
    {
        if (FramesFor(name) == null) return null;
        Sprite[] f;
        if (tintFrames.TryGetValue(name, out f)) return f;
        f = new Sprite[BoxFrameCount];
        for (int i = 0; i < f.Length; i++) { f[i] = Resources.Load<Sprite>(BoxArt + name + "_" + i + "_tint"); if (f[i] == null) { f = null; break; } }
        tintFrames[name] = f;
        return f;
    }
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> tintFrames = new System.Collections.Generic.Dictionary<string, Sprite[]>();

    SpriteRenderer frameSr, tintSr;
    Sprite[] frames, tintLayer;
    public bool PlaysFrames { get { return frameSr != null; } }
    // The 9 frames follow the beats: the shut crate (frame 0) and its first crack (1) share the charge, then 2..8 run across the
    // crack and burst (the last, open frame stays through the hold and the hand-off). Never a frame skipped by the clock.
    public int FrameIndex(float t)
    {
        if (t < style.charge * .68f) return 0;   // (the bigger knock splits it)
        if (t < style.charge) return 1;
        float span = Mathf.Max(.01f, style.HoldAt - style.charge);   // 2..8 over the crack and burst; the open crate (8) holds through the glow and hand-off
        return Mathf.Clamp(2 + Mathf.FloorToInt((t - style.charge) / span * (BoxFrameCount - 2)), 2, BoxFrameCount - 1);
    }
    // The crate's scale and shake at `t` (pure; the caller applies them).
    public float PopAt(float t) { float k = Mathf.Clamp01(t / PopSeconds); return 1f + (popPeak - 1f) * (1f - (1f - k) * (1f - k)); }
    float popPeak = PopScale;
    public float PopPeak { get { return popPeak; } }
    // The swell that makes a crate drawn `units` wide span PeakWidth of a view `viewWidth` wide (the 62 / 95 hundredths of a unit it
    // flies at are a thumbnail; the opening must be seen).
    public static float PeakFor(PickSource source, float units, float viewWidth)
    {
        if (viewWidth <= 0f || units <= 0f) return PopScale;
        return Mathf.Max(1f, (source == PickSource.BossVault ? VaultPeakWidth : ChestPeakWidth) * viewWidth / units);
    }
    // Sized against the view: PeakFor, held to PeakViewHeight of its height; small in flight.
    public static float PeakOnView(PickSource source, float units, Rect view, bool flight)
    {
        if (flight) return FlightScale;
        float peak = PeakFor(source, units, view.width);
        return units > 0f && view.height > 0f ? Mathf.Max(1f, Mathf.Min(peak, PeakViewHeight * view.height / units)) : peak;
    }
    // Reduced effects (screen effects off): smaller knocks, no spat bits, slower pieces.
    static bool Calm { get { return !HitFeedback.Enabled; } }
    Vector3 baseScale;

    public static int Playing { get; private set; }   // openings on screen (DronePicks waits; the world is held)
    public static int InFlight { get; private set; }  // chests breaking open in flight (RANDOM UPGRADES): nothing is held
    public static bool Busy { get { return Playing > 0 || InFlight > 0; } }

    bool flight;
    float flightAge, riding;
    Vector3 from;
    ChestMonsterFx monster;
    int knocks;
    public bool Flight { get { return flight; } }
    public ChestMonsterFx Monster { get { return monster; } }

    SpriteRenderer left, right, beam, mid, core, dark, glow, rimLeft, rimRight, fx, flash;
    Texture2D fxTex;
    Sprite fxSprite;   // the lightning's sprite over fxTex: this opening's own, destroyed with it
    Color32[] fxBuf;
    int fxSize, fxTick = -1;
    ChestGap gap;
    Style style;
    PickSource source;
    Vector3 home;
    float ppu, startedAt;
    System.Action done;
    bool counted, wasDown, boomed;
    float upSince = -1f;
    float pressAt = -1f;   // when the press that may become a skip tap landed
    public const float TapSeconds = .3f;
    ChestCelebration celebration;
    bool rare;
    public ChestCelebration Celebration { get { return celebration; } }

    public SpriteRenderer Left { get { return left; } }
    public SpriteRenderer Right { get { return right; } }
    public SpriteRenderer Beam { get { return beam; } }
    public SpriteRenderer Core { get { return core; } }
    public SpriteRenderer Mid { get { return mid; } }
    public SpriteRenderer Dark { get { return dark; } }
    public SpriteRenderer Glow { get { return glow; } }
    public SpriteRenderer Fx { get { return fx; } }
    public ChestGap Gap { get { return gap; } }
    public Style Timing { get { return style; } }
    public int FxPixelsLit { get; private set; }   // lightning / ring / spark pixels in the last drawing (tests)
    // World size of one sprite pixel at this opening's scale.
    public float PixelUnits { get { return transform.lossyScale.y / ppu; } }

    static Sprite white;
    public static Sprite WhiteSprite() { return White(); }
    static Sprite White()
    {
        if (white == null) white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(.5f, .5f), Texture2D.whiteTexture.width, 0, SpriteMeshType.FullRect);
        return white;
    }

    // The box at `at`, drawn `units` wide, closed (Pose(0)).
    public static DroneChestOpening Build(PickSource source, Vector3 at, float units)
    {
        var sprite = Resources.Load<Sprite>(source == PickSource.BossVault ? DroneChestPickup.VaultSprite : DroneChestPickup.ChestSprite);
        if (sprite == null) return null;
        var go = new GameObject(source == PickSource.BossVault ? "~VaultOpening" : "~ChestOpening");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * (units / sprite.bounds.size.x);
        var o = go.AddComponent<DroneChestOpening>();
        o.source = source; o.style = StyleOf(source); o.home = at;
        o.gap = ChestGap.For(source);
        o.ppu = sprite.pixelsPerUnit;
        var g = o.gap;
        var tex = sprite.texture;
        Rect r = sprite.rect;
        // BEHIND the doors: the dark space, the glow, the beam, its core
        o.dark = Layer(go.transform, "Dark", White(), 15); o.dark.color = DarkColour;
        o.glow = Layer(go.transform, "Glow", White(), 16);
        o.beam = Layer(go.transform, "Beam", White(), 17); o.beam.color = BeamColour;
        o.mid = Layer(go.transform, "Mid", White(), 18);
        o.core = Layer(go.transform, "Core", White(), 20); o.core.color = CoreColour;
        // the two halves, each pivoted on the seam, so a slide of n px is n px of the art (cut once per box and kept: every
        // opening of the same box shares them)
        Sprite doorL, doorR;
        Doors(source, sprite, g, out doorL, out doorR);
        o.left = Layer(go.transform, "Left", doorL, 21);
        o.right = Layer(go.transform, "Right", doorR, 21);
        // a one-pixel rim light on each door's inner edge (it rides the door)
        o.rimLeft = Layer(o.left.transform, "Rim", White(), 22);
        o.rimRight = Layer(o.right.transform, "Rim", White(), 22);
        // the lightning, the ring and the sparks: one texture on the sprite's pixel grid, FxMargin past it on every side
        o.fxSize = Mathf.Max(g.width, g.height) + 2 * FxMargin;
        o.fxTex = new Texture2D(o.fxSize, o.fxSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        o.fxBuf = new Color32[o.fxSize * o.fxSize];
        o.fxSprite = Sprite.Create(o.fxTex, new Rect(0f, 0f, o.fxSize, o.fxSize), new Vector2(.5f, .5f), o.ppu, 0, SpriteMeshType.FullRect);
        o.fx = Layer(go.transform, "Lightning", o.fxSprite, 23);
        o.flash = Layer(go.transform, "Flash", White(), 24);
        o.Pose(0f);
        return o;
    }

    // The box's two door halves, cut from its art once and kept for the session (per box: the chest's, the vault's). A box
    // whose art was reloaded since is cut again.
    static readonly Sprite[] doorLeft = new Sprite[2], doorRight = new Sprite[2];
    public static int DoorCuts { get; private set; }   // tests: how many times the doors were cut
    static void Doors(PickSource source, Sprite art, ChestGap g, out Sprite left, out Sprite right)
    {
        int k = source == PickSource.BossVault ? 1 : 0;
        var tex = art.texture;
        if (doorLeft[k] == null || doorRight[k] == null || doorLeft[k].texture != tex)
        {
            Rect r = art.rect;
            float ppu = art.pixelsPerUnit;
            doorLeft[k] = Sprite.Create(tex, new Rect(r.x, r.y, g.seam, r.height), new Vector2(1f, .5f), ppu, 0, SpriteMeshType.FullRect);
            doorRight[k] = Sprite.Create(tex, new Rect(r.x + g.seam, r.y, r.width - g.seam, r.height), new Vector2(0f, .5f), ppu, 0, SpriteMeshType.FullRect);
            doorLeft[k].hideFlags = doorRight[k].hideFlags = HideFlags.DontSave;
            DoorCuts++;
        }
        left = doorLeft[k]; right = doorRight[k];
    }

    static SpriteRenderer Layer(Transform parent, string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite; sr.sortingOrder = order;
        return sr;
    }

    // Each door's slide at `seconds`, in whole sprite px: shut through the charge, kicked past SlidePx at the crack, settled.
    public int SlideAt(float seconds)
    {
        float t = seconds - style.CrackAt;
        if (t <= 0f) return 0;
        float k = Mathf.Clamp01(t / style.crack);
        if (k < 1f) return Mathf.Max(1, Mathf.RoundToInt(k * k * (3f - 2f * k) * (SlidePx + KickPx)));   // the kick
        float settle = Mathf.Clamp01((t - style.crack) / .1f);
        return SlidePx + Mathf.RoundToInt((1f - settle) * KickPx);
    }

    // The three charge pulses, faster each time: 0..1 brightness of the seam at `seconds`.
    public float ChargePulse(float seconds)
    {
        if (seconds <= 0f || seconds >= style.charge) return 0f;
        float u = seconds / style.charge;
        float phase = u * u * 3f;   // three pulses, each shorter than the last
        float f = phase - Mathf.Floor(phase);
        return (f < .5f ? f * 2f : (1f - f) * 2f) * (.45f + .55f * u);
    }

    static int Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (int)((h ^ (h >> 16)) & 0x7fffffff); } }
    static float Rand(int a, int b) { return (Hash(a, b) % 10000) / 10000f; }

    // The opening `seconds` in. Everything is a function of the time alone (the same frame every time for a given t).
    public void Pose(float seconds)
    {
        float t = Mathf.Clamp(seconds, 0f, style.Total);
        int tick = Mathf.FloorToInt(t * FxTicksPerSecond);
        int slide = SlideAt(t);
        float seamX = (gap.seam - gap.width * .5f) / ppu;
        // CHARGE: the box shakes a pixel or two (never once it is open)
        Vector3 shake = Vector3.zero;
        if (t > 0f && t < style.charge)
        {
            float amp = t / style.charge > .5f ? 2f : 1f;
            shake = new Vector3(Mathf.Round((Rand(tick, 11) - .5f) * 2f * amp), Mathf.Round((Rand(tick, 12) - .5f) * 2f * amp), 0f) * PixelUnits;
        }
        transform.position = home + shake;
        left.transform.localPosition = new Vector3(seamX - slide / ppu, 0f, 0f);
        right.transform.localPosition = new Vector3(seamX + slide / ppu, 0f, 0f);

        // THE OPENING'S OWN ROWS: from the bottom row's bottom edge to the top row's top edge, never past either
        float y0 = (gap.bottom - gap.height * .5f) / ppu, y1 = (gap.top + 1 - gap.height * .5f) / ppu;
        bool open = slide > 0;
        float breathe = .5f + .5f * Mathf.Sin(t * 26f);
        // A GLOWING BEAM THROUGHOUT, never a flat block: a bone core, a lighter band round it, the magenta beam, and a soft
        // magenta tint out to the door edges. Only the hand-off's last BloomSeconds bloom toward white, and the core never
        // fills the gap.
        float bloom = Mathf.Clamp01((t - (style.Total - BloomSeconds)) / BloomSeconds);
        int lightHalf = slide <= EdgeDarkPx + 1 ? slide : slide - EdgeDarkPx;
        int midHalf = Mathf.Clamp(Mathf.RoundToInt(lightHalf * (.62f + .18f * bloom)) + (tick % 2 == 0 ? 1 : 0), 1, lightHalf);
        int coreHalf = open ? Mathf.Clamp(Mathf.RoundToInt(lightHalf * (.30f + .25f * bloom)) + (breathe > .5f ? 1 : 0), 1, Mathf.Max(1, midHalf - 1)) : 0;
        dark.enabled = glow.enabled = beam.enabled = mid.enabled = core.enabled = open;
        if (open)
        {
            Place(dark, seamX, y0, y1, slide * 2);
            Place(glow, seamX, y0, y1, slide * 2);
            Place(beam, seamX, y0, y1, lightHalf * 2);
            Place(mid, seamX, y0, y1, midHalf * 2);
            Place(core, seamX, y0, y1, coreHalf * 2);
            float crackFlash = 1f - Mathf.Clamp01((t - style.CrackAt) / (style.crack + .04f));
            float hot = Mathf.Max(.5f * crackFlash, .55f * bloom);
            beam.color = Color.Lerp(Color.Lerp(AkiraPalette.Magenta, BeamColour, .35f + .25f * breathe), CoreColour, hot * .5f);
            mid.color = Color.Lerp(BeamColour, CoreColour, .25f + .2f * breathe + hot * .4f);
            var gc = Color.Lerp(AkiraPalette.Magenta, BeamColour, breathe); gc.a = .16f + .12f * breathe + .3f * bloom;
            glow.color = gc;
        }
        // the rim light on the doors' inner edges: the seam's glow while it charges, the light's spill once open
        float rim = open ? .55f + .25f * breathe : ChargePulse(t);
        var rc = Color.Lerp(AkiraPalette.Magenta, AkiraPalette.Bone, open ? .5f : rim); rc.a = Mathf.Clamp01(rim);
        rimLeft.enabled = rimRight.enabled = rim > .02f;
        rimLeft.color = rimRight.color = rc;
        PlaceLocal(rimLeft, -.5f / ppu, y0, y1, 1);
        PlaceLocal(rimRight, .5f / ppu, y0, y1, 1);

        // BURST: a brief flash over the screen (FlashSeconds), nothing held
        float f = t >= style.BurstAt ? 1f - Mathf.Clamp01((t - style.BurstAt) / FlashSeconds) : 0f;
        flash.enabled = f > .01f;
        if (flash.enabled)
        {
            var fc = Color.Lerp(AkiraPalette.Magenta, AkiraPalette.Bone, .6f); fc.a = FlashAlpha * f;
            flash.color = fc;
            flash.transform.localScale = Vector3.one * (60f / Mathf.Max(.0001f, transform.lossyScale.x));   // (far past any screen)
        }
        DrawFx(t, tick, slide);
    }

    void Place(SpriteRenderer sr, float x, float y0, float y1, int widthPx)
    {
        sr.transform.localPosition = new Vector3(x, (y0 + y1) * .5f, 0f);
        sr.transform.localScale = new Vector3(widthPx / ppu, y1 - y0, 1f);   // (the white sprite is 1 x 1 unit)
    }
    void PlaceLocal(SpriteRenderer sr, float x, float y0, float y1, int widthPx) { Place(sr, x, y0, y1, widthPx); }

    // ---- the lightning texture: pixels on the sprite's grid; (0, 0) of the sprite is (FxMargin, FxMargin) here ----

    void Px(int x, int y, Color32 c)
    {
        x += FxMargin; y += FxMargin;
        if (x < 0 || y < 0 || x >= fxSize || y >= fxSize) return;
        int i = y * fxSize + x;
        if (fxBuf[i].a >= c.a && fxBuf[i].a > 0 && c.a < 255) return;   // (a glow pixel never dims a bolt's own)
        if (fxBuf[i].a == 0) FxPixelsLit++;
        fxBuf[i] = c;
    }

    public const byte BoltGlowAlpha = 110;

    // A jagged pixel bolt from (x0, y0) to (x1, y1), TWO sprite px thick so it holds up at the box's real size: a hot
    // bone core, a full-colour pixel beside it, and a dim glow pixel on each outer side; `seed` picks its shape.
    void Bolt(int x0, int y0, int x1, int y1, int seed, Color32 colour, int jitter)
    {
        int dx = x1 - x0, dy = y1 - y0, steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
        if (steps == 0) { Px(x0, y0, BoltHot); return; }
        bool tall = Mathf.Abs(dy) >= Mathf.Abs(dx);
        int ax = tall ? 1 : 0, ay = tall ? 0 : 1;   // across the bolt
        var halo = colour; halo.a = BoltGlowAlpha;
        int off = 0;
        for (int i = 0; i <= steps; i++)
        {
            if (i % 3 == 0) off = Mathf.Clamp(off + (Hash(seed, i) % 3) - 1, -jitter, jitter);
            int edge = Mathf.Min(i, steps - i);   // (the ends are pinned)
            int o = Mathf.Clamp(off, -edge, edge);
            int x = x0 + dx * i / steps + ax * o, y = y0 + dy * i / steps + ay * o;
            Px(x - ax, y - ay, halo);
            Px(x + 2 * ax, y + 2 * ay, halo);
            Px(x + ax, y + ay, colour);
            Px(x, y, BoltHot);
        }
    }

    void Ring(int cx, int cy, int r, Color32 c)
    {
        int x = r, y = 0, err = 1 - r;
        while (x >= y)
        {
            Px(cx + x, cy + y, c); Px(cx - x, cy + y, c); Px(cx + x, cy - y, c); Px(cx - x, cy - y, c);
            Px(cx + y, cy + x, c); Px(cx - y, cy + x, c); Px(cx + y, cy - x, c); Px(cx - y, cy - x, c);
            y++;
            if (err < 0) err += 2 * y + 1; else { x--; err += 2 * (y - x) + 1; }
        }
    }

    void DrawFx(float t, int tick, int slide)
    {
        if (fxBuf == null) return;
        if (tick == fxTick && t > 0f) return;   // a new jagged shape each tick, held between
        fxTick = tick;
        System.Array.Clear(fxBuf, 0, fxBuf.Length);
        FxPixelsLit = 0;
        int cx = gap.seam, cy = (gap.bottom + gap.top) / 2, rows = gap.Rows;
        Color32 second = style.cyan ? BoltCyan : BoltMagenta;
        if (t > 0f && t < style.CrackAt)
        {
            // CHARGE: arcs along the seam, and across the frame, more of them as it builds
            float u = t / style.charge;
            int arcs = 1 + Mathf.FloorToInt(u * style.forks);
            for (int i = 0; i < arcs; i++)
            {
                int ya = gap.bottom + Hash(tick, 20 + i) % rows, len = 6 + Hash(tick, 30 + i) % 14;
                Bolt(cx - 1 + Hash(tick, 40 + i) % 2, ya, cx - 1 + Hash(tick, 50 + i) % 2, Mathf.Min(gap.top, ya + len), tick * 7 + i, BoltMagenta, 2);
            }
            for (int i = 0; i < 1 + arcs / 2; i++)
            {
                int side = Hash(tick, 60 + i) % 2 == 0 ? -1 : 1;
                int ya = gap.bottom + Hash(tick, 70 + i) % rows, reach = 10 + Hash(tick, 80 + i) % (gap.width / 3);
                Bolt(cx, ya, cx + side * reach, ya + (Hash(tick, 90 + i) % 17) - 8, tick * 13 + i, i % 2 == 0 ? BoltMagenta : second, 2);
            }
        }
        else if (t >= style.CrackAt && t < style.HandOffAt)
        {
            if (t < style.BurstAt + style.burst)
            {
                // BURST: bolts from the gap to the frame's four corners (and, the vault, to its sides), a ring, sparks
                float b = Mathf.Clamp01((t - style.BurstAt) / style.burst);
                if (t >= style.BurstAt)
                {
                    int inset = 6;
                    int[] ex = { inset, gap.width - 1 - inset, inset, gap.width - 1 - inset, 2, gap.width - 3 };
                    int[] ey = { gap.height - 1 - inset - 14, gap.height - 1 - inset - 14, inset + 14, inset + 14, cy, cy };
                    int bolts = style.cyan ? 6 : 4;
                    for (int i = 0; i < bolts; i++)
                        if (b < .75f || Hash(tick, 100 + i) % 2 == 0)
                            Bolt(cx + (ex[i] < cx ? -slide : slide), cy + (ey[i] - cy) / 3, ex[i], ey[i], tick * 17 + i, i % 2 == 0 ? BoltMagenta : second, 3);
                    int r = 6 + Mathf.RoundToInt(b * (style.ringPx - 6));
                    Ring(cx, cy, r, BoltHot);
                    if (b < .7f) Ring(cx, cy, r + 1, BoltMagenta);
                    if (style.cyan && b > .15f) Ring(cx, cy, Mathf.Max(4, r - 9), BoltCyan);
                    // sparks: thrown out of the gap, each on its own heading
                    for (int i = 0; i < style.sparks; i++)
                    {
                        float ang = Rand(i, 201) * Mathf.PI * 2f, speed = 30f + Rand(i, 202) * (style.ringPx + 20f);
                        float life = .5f + .5f * Rand(i, 203);
                        if (b > life) continue;
                        int sx = cx + Mathf.RoundToInt(Mathf.Cos(ang) * speed * b), sy = cy + Mathf.RoundToInt(Mathf.Sin(ang) * speed * b * 1.2f);
                        Px(sx, sy, i % 3 == 0 ? BoltHot : i % 3 == 1 ? BoltMagenta : second);
                        if (i % 4 == 0) Px(sx + 1, sy, BoltMagenta);
                    }
                }
            }
            // HOLD (and through the burst): short forks skitter in and around the opening
            for (int i = 0; i < style.forks; i++)
            {
                int side = Hash(tick, 300 + i) % 2 == 0 ? -1 : 1;
                int ya = gap.bottom + 2 + Hash(tick, 310 + i) % Mathf.Max(1, rows - 4), len = 5 + Hash(tick, 320 + i) % 9;
                int xa = cx + side * (Hash(tick, 330 + i) % Mathf.Max(1, slide));
                Bolt(xa, ya, xa + side * (slide + len), ya + (Hash(tick, 340 + i) % 11) - 5, tick * 23 + i, i % 2 == 0 ? BoltMagenta : second, 2);
            }
        }
        fxTex.SetPixels32(fxBuf);
        fxTex.Apply(false);
    }

    // In a run: plays, then calls `done` (the pick is queued by then; this only ends the wait).
    public static DroneChestOpening Play(PickSource source, Vector3 at, float units, System.Action done = null, BoxTier tier = BoxTier.Normal, bool inFlight = false)
    {
        string artName = ArtName(source, tier);
        var art = TintFramesFor(artName) != null ? FramesFor(artName) : null;
        var o = art != null ? BuildFrames(source, at, units, art, TintFramesFor(artName), TintFor(WorldManager.CurrentIndex), inFlight) : Build(source, at, units);
        if (o == null) { if (done != null) done(); return null; }
        o.done = done;
        o.rare = tier != BoxTier.Normal;
        o.flight = inFlight && o.PlaysFrames;
        if (o.PlaysFrames && !o.flight)
        {
            var cam = Camera.main;
            var view = cam != null && cam.orthographic ? new Vector2(cam.orthographicSize * 2f * cam.aspect, cam.orthographicSize * 2f) : new Vector2(6f, 10f);
            o.celebration = ChestCelebration.Begin(source, o.rare, o.transform.position, units * o.popPeak, view, o.style.Total - o.style.CrackAt);
        }
        if (Application.isPlaying) ChestOpenAudio.Play(source, o.rare, o.style.CrackAt);
        o.startedAt = Time.unscaledTime;
        o.counted = true;
        o.wasDown = TouchInput.IsPressed;
        if (o.flight) InFlight++; else Playing++;
        o.Step(0f);
        return o;
    }

    // The box as the generated 9-frame animation (one sprite, stepped through the opening's length).
    static DroneChestOpening BuildFrames(PickSource source, Vector3 at, float units, Sprite[] art, Sprite[] tintArt, Color tint, bool flight)
    {
        // the swell sizes against the camera's view; the crate sits just above the ship, wholly inside the view
        float peak = flight ? FlightScale : PopScale;
        Vector3 came = at;
        var cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            Rect view = ChestMonster.View;
            peak = PeakOnView(source, units, view, flight);
            float half = units * peak * .5f;
            var ship = ChestMonster.Ship;
            if (ship != null)
            {
                Vector2 rest = ChestMonster.Rest(ship.position, ChestMonster.ShipHalf, half, view);
                at = new Vector3(rest.x, rest.y, at.z);
            }
            else
            {
                at.x = Mathf.Clamp(at.x, view.xMin + half, Mathf.Max(view.xMin + half, view.xMax - half));
                at.y = Mathf.Clamp(at.y, view.yMin + half, Mathf.Max(view.yMin + half, view.yMax - half));
                came = at;
            }
        }
        var go = new GameObject(source == PickSource.BossVault ? "~VaultOpening" : "~ChestOpening");
        go.transform.position = at;
        float native = art[0].bounds.size.x;
        go.transform.localScale = Vector3.one * (native > 0f ? units / native : 1f);
        var o = go.AddComponent<DroneChestOpening>();
        o.source = source; o.style = StyleOf(source); o.home = at; o.from = came;
        o.gap = ChestGap.For(source);
        o.ppu = art[0].pixelsPerUnit;
        o.frames = art;
        o.baseScale = go.transform.localScale;
        o.popPeak = peak;
        o.frameSr = go.AddComponent<SpriteRenderer>();
        o.frameSr.sprite = art[0];
        int order = flight ? FlightOrder - 3 : FrozenOrder;
        o.frameSr.sortingOrder = order;
        o.tintLayer = tintArt;
        o.tintSr = new GameObject("Tint").AddComponent<SpriteRenderer>();
        o.tintSr.transform.SetParent(go.transform, false);
        o.tintSr.sprite = tintArt[0];
        o.tintSr.color = tint;   // the strap and core lock: shaded white, multiplied by the world's colour
        o.tintSr.sortingOrder = order + 1;
        o.monster = new ChestMonsterFx(source, go.transform, art[0], tintArt[0], o.gap, tint, o.style.charge, o.style.BurstAt, o.style.Total - .03f, order, Calm);
        return o;
    }

    void Update()
    {
        if (!counted) return;
        if (!flight) { Step((Time.unscaledTime - startedAt) * UpgradeQueue.Speed); return; }   // (the drain's later boxes are brisker)
        ChestOpenAudio.SetPaused(Time.timeScale <= 0f);
        flightAge += Mathf.Min(Time.deltaTime, .05f);
        Step(flightAge);
    }

    // One frame of the opening at `t` seconds in (Update's own body; the captures seek with it).
    public void Step(float t)
    {
        if (!counted) return;
        // the crackle as it charges, the boom and a pulse on the burst, a light tick on the crack
        // (the sound is ChestOpenAudio's: one authored clip synced to this timeline, started with the opening)
        var table = ChestMonster.ThumpsOf(source);
        while (!flight && knocks < table.Length && t >= table[knocks].at * style.charge) { knocks++; Haptics.Play(Haptics.Pulse.Light); }
        if (!boomed && t >= style.CrackAt) { boomed = true; Haptics.Play(Haptics.Pulse.Light); }
        if (celebration != null) celebration.Step(t - style.CrackAt);
        if (frameSr != null)
        {
            // swell, then the knocks from inside: a jump, a turn and the lid bulging, still between them
            float pop = flight ? Mathf.Lerp(1f, popPeak, Mathf.Clamp01(t / PopSeconds)) : PopAt(t);
            var kick = ChestMonster.At(source, t, style.charge);
            float calm = Calm ? .4f : 1f;
            float bulge = kick.bulge * calm;
            transform.localScale = new Vector3(baseScale.x * pop * (1f - bulge * .35f), baseScale.y * pop * (1f + bulge), 1f);
            transform.rotation = Quaternion.Euler(0f, 0f, kick.turn * calm);
            Vector3 spot = home;
            var ship = flight ? ChestMonster.Ship : null;
            if (ship != null)
            {
                Vector2 rest = ChestMonster.Rest(ship.position, ChestMonster.ShipHalf, baseScale.x * frames[0].bounds.size.x * popPeak * .5f, ChestMonster.View);
                spot = new Vector3(rest.x, rest.y, home.z);
            }
            if (!flight) spot = Vector3.Lerp(from, home, Mathf.SmoothStep(0f, 1f, t / ArriveEase));
            float px = baseScale.x * pop / ppu;
            Vector2 jump = kick.px * (px * calm);
            transform.position = spot + new Vector3(jump.x, jump.y + bulge * baseScale.y * pop * frames[0].bounds.size.y * .5f, 0f);   // (the bulge keeps its base where it was)
            int fi = FrameIndex(t);
            if (frameSr.sprite != frames[fi]) frameSr.sprite = frames[fi];
            if (tintSr.sprite != tintLayer[fi]) tintSr.sprite = tintLayer[fi];
            // broken: the whole crate is gone, its pieces fly
            frameSr.enabled = tintSr.enabled = t < style.BurstAt;
            if (monster != null) monster.Step(t);
        }
        else Pose(t);
        if (flight)
        {
            if (t >= style.Total || buttonClicks.playerDied) Finish();
            return;
        }
        // a tap skips straight to the cards: down AND up again. A finger that lifts, or lifts and settles back to fly on,
        // lets the box play to its end.
        bool down = TouchInput.IsPressed;
        // a NEW press is one after the finger was UP for a moment: a touch that flickers for a frame while steering is not a tap
        if (!down && wasDown) upSince = t;
        bool newPress = down && !wasDown && t - upSince >= TapGap;
        if (newPress) pressAt = t;
        bool tap = !down && wasDown && pressAt >= 0f && t - pressAt <= TapSeconds;
        if (!down) pressAt = -1f;
        wasDown = down;
        if (!Finished(t, style.Total, tap, buttonClicks.playerDied)) return;
        if (t < style.Total - .01f && Application.isPlaying) ChestOpenAudio.StopAll();
        Finish();
    }

    // It stops counting the moment it ends (not when the object goes): the cards take over in the same frame.
    void Release()
    {
        if (!counted) return;
        counted = false;
        if (flight) { InFlight = Mathf.Max(0, InFlight - 1); ChestOpenAudio.SetPaused(false); }
        else { Playing = Mathf.Max(0, Playing - 1); handOver = Playing == 0; }
    }

    void Finish()
    {
        Release();
        var d = done; done = null;
        if (d != null) d();
        if (Application.isPlaying) Destroy(gameObject);
    }

    void OnDestroy()
    {
        // the opening's own lightning sprite and its texture go with it (the door halves are shared, kept)
        if (fxSprite != null) { if (Application.isPlaying) Destroy(fxSprite); else DestroyImmediate(fxSprite); }
        if (fxTex != null) { if (Application.isPlaying) Destroy(fxTex); else DestroyImmediate(fxTex); }
        if (celebration != null) { celebration.Release(); celebration = null; }
        if (monster != null) { monster.Release(); monster = null; }
        Release();
    }

    public static void ResetForRun() { Playing = 0; InFlight = 0; handOver = false; ChestCelebration.ResetPool(); ChestMonsterFx.ResetPool(); }
}
