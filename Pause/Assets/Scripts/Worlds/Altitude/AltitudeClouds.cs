using UnityEngine;

// THE CLOUD THE DIVE PUNCHES THROUGH (docs/altitude-change.md, "The descent"; user, playtest of #615: "when descending it still
// doesnt fully feel like descending, make the descending animation last at least 2 seconds with clouds").
//
// Three layers of world-tinted cloud banks lie between the ship's cruise altitude and the ground: Storm's thunderheads, Frost's
// snow haze, Desert's dust haze, Tide's sea mist, Verdant's humid cloud, Ember's ash and smoke. As the dive starts they are
// under the ship, small and far; as it drops they rush UP and OUTWARD past the camera in perspective, each bank growing as it
// nears and thinning (a pixel dissolve, not a fade) as it goes by -- the near layer first, then the mid, then the far one, so
// the three separate as the ship falls (the parallax opens up). At the middle of the dive the ship punches through: a brief
// world-tinted whiteout (WhiteoutDive at PunchAt), a whoosh (AltitudeSfx.Whoosh, timed so its peak lands on the punch) and a
// small camera kick; then the ground is clear and wisps stream off the edges of the view into the first moment of the low
// pass. The climb plays the same banks backwards and lighter: they come down over the view, close in under the ship and are
// left below it.
//
// PIXEL ART, drawn by script: every bank is a hard-edged top-down cluster of lobes in four tones of the world's own cloud
// palette, lit from the upper left (the game's light), with ordered-dither (Bayer) edges and tone steps -- no soft airbrush,
// no alpha gradient on the art. A bank thins by stepping through four pre-dissolved drawings of itself (eroded edges, then
// chunky holes). Point filtered. One 400 x 256 atlas a world: four shapes x four dissolve levels, a wisp and a flat texel
// for the whiteout. Built one shape a frame while "DESCENDING" is up (no set-up hitch on the dive's first frame).
//
// Pooled: 15 banks, 10 wisps and the whiteout are made once with the atlas; a frame only moves, scales and re-sprites them
// (no allocation per frame: AltitudeChangeTest). Stepped with the backdrop's scaled dt and the pass's own progress: a PAUSE
// holds it as a still frame. Sorted above the backdrop and the docks while a bank is below the ship (UnderOrder, under the
// weather), and over the ship as it goes past it (OverOrder: under every HUD sprite, bullets and floaties), so the HUD stays
// readable through the whole move.
public sealed class AltitudeClouds
{
    // ---- timing (fractions of the move) ----
    public const float PunchAt = .5f;          // the ship breaks through: the whiteout's peak and the camera kick
    public const float WhooshAt = .36f;        // the whoosh starts here (its swell lands on the punch: .14 of 2.4 s)
    public const float WhiteoutDive = .62f, WhiteoutClimb = .4f;   // the veil's peak alpha (the ship and its shots stay readable)
    public const float WhiteoutWidth = .075f;  // its half-width (gaussian), a fraction of the move: ~.3 s at the dive's 2.4 s
    public const float PunchKick = .045f;      // CameraKick (its ceiling is .07)
    public const float ClimbKick = .02f;       // the climb's lighter bump through the deck
    public const float TrailSeconds = .7f;     // wisps keep streaming off the edges this long into the low pass
    public const float AppearSeconds = .6f;    // the banks condense under the ship over the last of "DESCENDING"
    // ---- sorting ----
    public const int UnderOrder = AltitudeVeil.Order + 3;   // -17..-15 by layer: over the backdrop and the veil's streaks, under weather (-8)
    public const int OverOrder = 48;                         // 48..51: over the ship and the elites, under floaties (75) and HUD sprites (84+)
    public const float OverAt = 2.6f;          // a bank this many times its starting size has come up past the ship
    // ---- the pool ----
    public const int LayerCount = 3;           // 0 far (lowest, passed last), 1 mid, 2 near (passed first)
    static readonly int[] PerLayer = { 6, 5, 4 };
    public const int BankCount = 15, WispCount = 10;
    public const int Shapes = 4, Levels = 4, CellW = 96, CellH = 64, AtlasW = 400, AtlasH = 256;
    const float E = .07f;                      // the perspective's near limit (a bank passes the camera at its passAt)

    struct Bank { public int layer, shape; public bool flip; public Vector2 dir; public float passAt, size, drift; }
    struct Wisp { public Vector2 dir; public float phase, life, len; }

    public struct Palette
    {
        public Color32 light, mid, shadow, deep, accent;
        public float accentChance;   // share of pixels (light tones for Storm, dark ones for Ember) drawn in the accent
        public bool accentOnDark;
        public float stretch;        // lobes spread this much wider than tall (haze lies flat)
        public float lobes;          // lobe count (a thunderhead is a few big ones, a haze many small)
        public float rough;          // rim noise
        public float holes;          // extra dissolve (thin haze is more holes than cloud)
    }

    readonly string world;
    readonly Palette pal;
    readonly Bank[] banks = new Bank[BankCount];
    readonly Wisp[] wisps = new Wisp[WispCount];
    Color32[] pixels;
    float[] density;
    int built = -1;                            // shapes drawn into `pixels` so far (-1: not started)
    Texture2D atlas;
    Sprite[] cells;                            // [shape * Levels + level]
    Sprite wispSprite, whiteSprite;
    Transform root;
    SpriteRenderer[] bankSr, wispSr;
    SpriteRenderer whiteSr;
    float trail, wispClock, lastP = -1f;
    AltitudePhase lastPhase = AltitudePhase.Cruise;

    // ---- what it shows (tests) ----
    public bool Ready => root != null;
    public Transform Root => root;
    public int VisibleBanks { get; private set; }
    public int VisibleWisps { get; private set; }
    public int LayersSeen { get; private set; }   // bit per layer with a bank on screen this frame
    public int OverBanks { get; private set; }    // banks drawn over the ship this frame
    public float Whiteout { get; private set; }
    public int Punches { get; private set; }
    public int Whooshes { get; private set; }
    public Color32 Light => pal.light;
    public Palette Colors => pal;
    public Texture2D Atlas => atlas;
    public Color32[] Pixels => pixels;   // the atlas as drawn (edit mode only; null in play)
    public SpriteRenderer BankRenderer(int i) { return bankSr != null && i >= 0 && i < bankSr.Length ? bankSr[i] : null; }

    AltitudeClouds(string world, Palette pal) { this.world = world; this.pal = pal; }

    // The world's clouds (null for a world with no pass: Space).
    public static AltitudeClouds For(string world)
    {
        Palette p;
        return PaletteOf(world, out p) ? new AltitudeClouds(world, p) : null;
    }

    static Color32 C(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

    // Each world's cloud, from its own sky (the backdrops' palettes; docs/altitude-change.md lists them).
    public static bool PaletteOf(string world, out Palette p)
    {
        p = new Palette { stretch = 1f, lobes = 7f, rough = .22f, holes = 0f };
        switch (world)
        {
            case "Storm":   // thunderheads: big bruised lobes, a few lightning-lit rims
                p.light = C(0xb9bfe0); p.mid = C(0x7a80b0); p.shadow = C(0x4a4f80); p.deep = C(0x2a2d52);
                p.accent = C(0xd8f4ff); p.accentChance = .05f; p.lobes = 5f; p.rough = .18f; break;
            case "Frost":   // snow haze: bright, blue-shadowed
                p.light = C(0xf6faff); p.mid = C(0xd6e4f3); p.shadow = C(0xa6bdd9); p.deep = C(0x7690b5);
                p.accent = C(0xffffff); p.accentChance = 0f; p.stretch = 1.25f; p.lobes = 8f; break;
            case "Desert":  // dust haze: flat, thin, ochre
                p.light = C(0xf2dcae); p.mid = C(0xdcb880); p.shadow = C(0xb48a58); p.deep = C(0x80603c);
                p.accent = C(0xfff0cc); p.accentChance = 0f; p.stretch = 1.6f; p.lobes = 10f; p.rough = .3f; p.holes = .12f; break;
            case "Tide":    // sea mist: cool, grey-green
                p.light = C(0xeaf5f3); p.mid = C(0xc0dadc); p.shadow = C(0x8db4ba); p.deep = C(0x5e8891);
                p.accent = C(0xffffff); p.accentChance = 0f; p.stretch = 1.4f; p.lobes = 9f; p.rough = .26f; p.holes = .08f; break;
            case "Verdant": // humid cloud: soft green-grey, heavy
                p.light = C(0xeff7e6); p.mid = C(0xc8ddc0); p.shadow = C(0x96b696); p.deep = C(0x627f67);
                p.accent = C(0xffffff); p.accentChance = 0f; p.lobes = 7f; break;
            case "Ember":   // ash and smoke, embers glinting in the dark folds
                p.light = C(0x958a82); p.mid = C(0x645a55); p.shadow = C(0x403736); p.deep = C(0x262120);
                p.accent = C(0xff7a2a); p.accentChance = .035f; p.accentOnDark = true; p.lobes = 8f; p.rough = .3f; break;
            default: return false;
        }
        return true;
    }

    // ---- building (one shape a frame while the warning is up; Ensure finishes it at once if it must) ----

    public void Prepare()
    {
        if (built >= 0) return;
        built = 0;
        pixels = new Color32[AtlasW * AtlasH];
        density = new float[CellW * CellH];
        var rng = new System.Random(Seed());
        // the banks: the near layer passes first (it is nearest the ship), the far layer last
        int b = 0;
        for (int layer = 0; layer < LayerCount; layer++)
            for (int k = 0; k < PerLayer[layer]; k++, b++)
            {
                float a = (k + (float)rng.NextDouble() * .8f) / PerLayer[layer] * Mathf.PI * 2f + layer * .9f;
                float r = Mathf.Lerp(.12f, .7f, (float)rng.NextDouble());
                banks[b] = new Bank
                {
                    layer = layer,
                    shape = (b * 3 + layer) % Shapes,
                    flip = rng.Next(2) == 0,
                    dir = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .75f),
                    passAt = (layer == 2 ? .40f : layer == 1 ? .51f : .62f) + ((float)rng.NextDouble() - .5f) * .08f,
                    size = (layer == 2 ? 1.9f : layer == 1 ? 1.5f : 1.15f) * Mathf.Lerp(.85f, 1.15f, (float)rng.NextDouble()),
                    drift = ((float)rng.NextDouble() - .5f) * .5f,
                };
            }
        for (int i = 0; i < WispCount; i++)
        {
            // off the left and right edges mostly, a few up and down
            float side = (i & 1) == 0 ? 0f : Mathf.PI;
            float a = side + ((float)rng.NextDouble() - .5f) * (i % 5 == 4 ? 2.6f : 1.3f);
            wisps[i] = new Wisp { dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), phase = (float)rng.NextDouble(), life = Mathf.Lerp(.32f, .5f, (float)rng.NextDouble()), len = Mathf.Lerp(.9f, 1.6f, (float)rng.NextDouble()) };
        }
    }

    int Seed() { int h = 17; foreach (char c in world) h = h * 31 + c; return h; }

    // One step of the build (the warning's frames): a shape's four dissolve levels, or the finish.
    public void BuildStep()
    {
        if (built < 0) Prepare();
        if (root != null) return;
        if (built < Shapes) { DrawShape(built++); return; }
        Finish();
    }

    // Everything at once (the dive came without a warning's frames: a forced pass, a test).
    public void Ensure()
    {
        if (built < 0) Prepare();
        while (root == null) BuildStep();
    }

    static readonly float[] Bayer =
    {
        0f / 16, 8f / 16, 2f / 16, 10f / 16,
        12f / 16, 4f / 16, 14f / 16, 6f / 16,
        3f / 16, 11f / 16, 1f / 16, 9f / 16,
        15f / 16, 7f / 16, 13f / 16, 5f / 16,
    };
    static float Dither(int x, int y) { return Bayer[(y & 3) * 4 + (x & 3)] + 1f / 32f; }

    static float Hash(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
    }

    static float Noise(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx);
        float b = Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    float D(int x, int y)
    {
        if (x < 0 || y < 0 || x >= CellW || y >= CellH) return -1f;
        return density[y * CellW + x];
    }

    // A top-down cluster of lobes: the density field, then its four dissolve levels in four dithered tones.
    void DrawShape(int s)
    {
        int seed = Seed() * 7 + s * 131;
        var rng = new System.Random(seed);
        int n = Mathf.Max(3, Mathf.RoundToInt(pal.lobes + rng.Next(-1, 2)));
        var lx = new float[n]; var ly = new float[n]; var lr = new float[n];
        float aspect = CellW / (float)CellH;
        for (int i = 0; i < n; i++)
        {
            // lobes round a core, the big ones near it
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float r = i == 0 ? 0f : Mathf.Lerp(.08f, .28f, (float)rng.NextDouble());
            lx[i] = .5f + Mathf.Cos(a) * r * Mathf.Min(1.3f, pal.stretch);
            ly[i] = .5f + Mathf.Sin(a) * r * aspect / pal.stretch * .8f;
            lr[i] = Mathf.Lerp(.11f, .2f, (float)rng.NextDouble()) * (1.25f - .9f * r) * (5f / Mathf.Max(3f, pal.lobes)) * .75f + .04f;
            // every lobe (and its rough rim) inside the cell: a cloud is never cut flat by its cell
            float ry = lr[i] / pal.stretch * 1.15f / aspect;
            if (ry > .3f) { lr[i] *= .3f / ry; ry = .3f; }
            if (lr[i] > .3f) { ry *= .3f / lr[i]; lr[i] = .3f; }
            lx[i] = Mathf.Clamp(lx[i], lr[i] + .12f, 1f - lr[i] - .12f);
            ly[i] = Mathf.Clamp(ly[i], ry + .16f, 1f - ry - .16f);
        }
        for (int y = 0; y < CellH; y++)
            for (int x = 0; x < CellW; x++)
            {
                float u = (x + .5f) / CellW, v = (y + .5f) / CellH;
                float d = -1f;
                for (int i = 0; i < n; i++)
                {
                    float dx = (u - lx[i]) / lr[i], dy = (v - ly[i]) * aspect / (lr[i] / pal.stretch * 1.15f);
                    d = Mathf.Max(d, 1f - dx * dx - dy * dy);
                }
                d += (Noise(x / 8f, y / 8f, seed) - .5f) * pal.rough * 1.6f + (Noise(x / 3f, y / 3f, seed + 9) - .5f) * pal.rough * .5f;
                // never into the cell's border: a cut cloud has a straight edge
                int edge = Mathf.Min(Mathf.Min(x, CellW - 1 - x), Mathf.Min(y, CellH - 1 - y));
                if (edge < 4) d -= (4 - edge) * .6f;
                density[y * CellW + x] = d;
            }
        for (int level = 0; level < Levels; level++)
        {
            float t = .02f + level * .1f + pal.holes * .5f, band = .12f;
            int ox = level * CellW, oy = s * CellH;
            for (int y = 0; y < CellH; y++)
                for (int x = 0; x < CellW; x++)
                {
                    float d = density[y * CellW + x];
                    float dz = Dither(x, y);
                    bool on = d > t + band || (d > t && dz < (d - t) / band);
                    // thinning: chunky holes open up (2 x 2 blocks), more each level, more in a thin haze
                    if (on && level + pal.holes * 6f > .5f && Noise(x / 2.5f, y / 2.5f, seed + 31 + level) < (level * .2f + pal.holes) * (1.1f - Mathf.Clamp01(d)))
                        on = false;
                    var px = new Color32(0, 0, 0, 0);
                    if (on)
                    {
                        // lit from the upper left: denser toward the lower right is the lit side
                        float g = D(x + 3, y - 3) - D(x - 3, y + 3);
                        float lit = .45f + 2.2f * g + .7f * (Mathf.Clamp01(d) - .35f);
                        int tone = Mathf.Clamp(Mathf.FloorToInt(lit * 3f + dz - .5f), 0, 3);
                        px = tone == 3 ? pal.light : tone == 2 ? pal.mid : tone == 1 ? pal.shadow : pal.deep;
                        if (pal.accentChance > 0f && (pal.accentOnDark ? tone <= 1 : tone >= 2) && Hash(x, y, seed + 77) < pal.accentChance) px = pal.accent;
                    }
                    pixels[(oy + y) * AtlasW + ox + x] = px;
                }
        }
    }

    // The wisp (an 8 x 40 dithered streak) and the whiteout's texel, the texture, the sprites and the pool.
    void Finish()
    {
        const int WX = 384, WW = 8, WH = 40;
        for (int y = 0; y < WH; y++)
            for (int x = 0; x < WW; x++)
            {
                float v = (y + .5f) / WH;
                float w = 3.4f * Mathf.Pow(Mathf.Sin(Mathf.PI * v), .7f) * (1f - .35f * v);   // a head and a thinning tail
                float off = Mathf.Abs(x + .5f - WW * .5f);
                float dz = Dither(x, y);
                bool on = off < w - 1f || (off < w && dz < w - off);
                pixels[y * AtlasW + WX + x] = on ? (off < w * .45f ? pal.light : pal.mid) : new Color32(0, 0, 0, 0);
            }
        for (int y = 0; y < 4; y++) for (int x = 396; x < 400; x++) pixels[y * AtlasW + x] = new Color32(255, 255, 255, 255);
        atlas = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, false) { name = "AltitudeClouds_" + world, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        atlas.SetPixels32(pixels);
        // (in play no readable copy is kept; edit mode keeps the drawing for the tests: Pixels)
        atlas.Apply(false, Application.isPlaying);
        if (Application.isPlaying) pixels = null;
        density = null;
        cells = new Sprite[Shapes * Levels];
        for (int s = 0; s < Shapes; s++)
            for (int l = 0; l < Levels; l++)
                cells[s * Levels + l] = Sprite.Create(atlas, new Rect(l * CellW, s * CellH, CellW, CellH), new Vector2(.5f, .5f), CellW, 0, SpriteMeshType.FullRect);
        wispSprite = Sprite.Create(atlas, new Rect(WX, 0, WW, WH), new Vector2(.5f, .5f), WH, 0, SpriteMeshType.FullRect);
        whiteSprite = Sprite.Create(atlas, new Rect(396, 0, 4, 4), new Vector2(.5f, .5f), 4, 0, SpriteMeshType.FullRect);

        root = new GameObject("~AltitudeClouds").transform;
        var wb = WorldBackdrop.Instance;
        if (wb != null) root.SetParent(wb.transform, false);
        bankSr = new SpriteRenderer[BankCount];
        for (int i = 0; i < BankCount; i++) bankSr[i] = Part("Bank" + i, UnderOrder + banks[i].layer);
        wispSr = new SpriteRenderer[WispCount];
        for (int i = 0; i < WispCount; i++) { wispSr[i] = Part("Wisp" + i, OverOrder + 2); wispSr[i].sprite = wispSprite; }
        whiteSr = Part("Whiteout", OverOrder + 3);
        whiteSr.sprite = whiteSprite;
    }

    SpriteRenderer Part(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    // ---- one frame ----

    // `centre` / half sizes: the view (the root rides the backdrop's root, which follows the camera).
    public void Step(float dt, AltitudePass pass, Vector3 centre, float halfW, float halfH)
    {
        VisibleBanks = VisibleWisps = LayersSeen = OverBanks = 0;
        Whiteout = 0f;
        var phase = pass.Phase;
        // the dive's low rumble: from the grab, rising in level and pitch into the whoosh at the punch, then cut away
        if (phase == AltitudePhase.Dive)
        {
            float q = pass.MoveProgress, r = AltitudePass.Ease(Mathf.Clamp01(q / PunchAt));
            float level = q < PunchAt ? .25f + .75f * r : 1f - Mathf.Clamp01((q - PunchAt) / .12f);
            AltitudeSfx.Pull(level, Mathf.Lerp(AltitudeSfx.PullPitchLow, AltitudeSfx.PullPitchHigh, r));
        }
        else if (AltitudeSfx.PullLevel > 0f) AltitudeSfx.Pull(0f, 1f);
        if (phase == AltitudePhase.Warn && root == null) { BuildStep(); return; }
        bool diving = phase == AltitudePhase.Dive, climbing = phase == AltitudePhase.Climb;
        bool warnTail = phase == AltitudePhase.Warn && pass.PhaseTime > AltitudeTuning.WarnSeconds - AppearSeconds;
        if (lastPhase == AltitudePhase.Dive && phase == AltitudePhase.Low) trail = TrailSeconds;
        if (phase != AltitudePhase.Low) { if (!diving) trail = 0f; }
        else if (dt > 0f) trail = Mathf.Max(0f, trail - dt);
        bool active = diving || climbing || warnTail || trail > 0f;
        if (!active)
        {
            lastPhase = phase; lastP = -1f;
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            return;
        }
        if (root == null) Ensure();
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        root.position = new Vector3(centre.x, centre.y, 0f);
        wispClock += dt;

        float p = diving || climbing ? pass.MoveProgress : warnTail || phase == AltitudePhase.Warn ? 0f : 1f;
        // where the camera is among the banks: 0 above them all (cruise) .. 1 below them all (low); the climb runs it back
        float e = climbing ? 1f - p : diving ? p : warnTail ? 0f : 1f;
        // condensing in under the ship (the warning's last moment), and fading out under it at the end of a climb
        float appear = warnTail ? Mathf.Clamp01((pass.PhaseTime - (AltitudeTuning.WarnSeconds - AppearSeconds)) / AppearSeconds)
                     : climbing ? Mathf.Clamp01((1f - p) / .14f) : 1f;
        int appearLevel = appear >= 1f ? 0 : appear > .66f ? 1 : appear > .33f ? 2 : 3;
        float whitePeak = climbing ? WhiteoutClimb : WhiteoutDive;

        // the events: the whoosh just ahead of the punch, the kick on it (the dive; the climb only whooshes)
        if ((diving || climbing) && dt > 0f && lastP >= 0f)
        {
            if (lastP < WhooshAt && p >= WhooshAt) { Whooshes++; AltitudeSfx.Whoosh(climbing ? .7f : 1f); }
            if (lastP < PunchAt && p >= PunchAt) { Punches++; CameraKick.Kick(diving ? PunchKick : ClimbKick); }
        }
        if (diving || climbing) lastP = p; else lastP = -1f;
        lastPhase = phase;

        for (int i = 0; i < BankCount; i++)
        {
            var b = banks[i];
            var sr = bankSr[i];
            float ahead = b.passAt - e;
            if (ahead <= 0f || (!diving && !climbing && !warnTail)) { sr.enabled = false; continue; }
            float rel = (b.passAt + E) / (ahead + E);   // its size now over its size at cruise: 1 / its distance
            int level = rel < 2.2f ? 0 : rel < 3.1f ? 1 : rel < 4.3f ? 2 : rel < 6.2f ? 3 : 4;
            level = Mathf.Max(level, appearLevel);
            if (level >= Levels) { sr.enabled = false; continue; }
            bool over = rel >= OverAt;
            float k = b.size * rel;
            // out from the view's centre as it nears (perspective), drifting a little with the flight
            float x = b.dir.x * halfW * rel + b.drift * e, y = b.dir.y * halfH * rel - .5f * e;
            float hx = k * .5f, hy = k * CellH / (float)CellW * .5f;
            if (x - hx > halfW || x + hx < -halfW || y - hy > halfH || y + hy < -halfH) { sr.enabled = false; continue; }
            sr.sprite = cells[b.shape * Levels + level];
            sr.flipX = b.flip;
            sr.sortingOrder = over ? OverOrder + b.layer : UnderOrder + b.layer;
            sr.color = new Color(1f, 1f, 1f, over ? .85f : b.layer == 0 ? .85f : 1f);
            var t = sr.transform;
            t.localPosition = new Vector3(x, y, 0f);
            t.localScale = new Vector3(k, k, 1f);
            sr.enabled = true;
            VisibleBanks++;
            LayersSeen |= 1 << b.layer;
            if (over) OverBanks++;
        }

        // the whiteout: the moment inside the cloud
        float wd = (p - PunchAt) / WhiteoutWidth;
        Whiteout = diving || climbing ? whitePeak * Mathf.Exp(-wd * wd) : 0f;
        if (Whiteout > .01f)
        {
            whiteSr.color = new Color(pal.light.r / 255f, pal.light.g / 255f, pal.light.b / 255f, Whiteout);
            whiteSr.transform.localPosition = Vector3.zero;
            whiteSr.transform.localScale = new Vector3(2f * halfW + 1f, 2f * halfH + 1f, 1f);
            whiteSr.enabled = true;
        }
        else whiteSr.enabled = false;

        // the wisps: streaming off the edges once the ship is through, into the first moment of the low pass (the climb has
        // them before the punch, as it rises into the deck)
        float wispOn = diving ? Mathf.Clamp01((p - PunchAt + .05f) / .12f)
                     : climbing ? Mathf.Clamp01((PunchAt + .05f - p) / .12f) * Mathf.Clamp01(p / .1f) * .8f
                     : phase == AltitudePhase.Low ? trail / TrailSeconds : 0f;
        for (int i = 0; i < WispCount; i++)
        {
            var w = wisps[i];
            var sr = wispSr[i];
            if (wispOn <= .01f) { sr.enabled = false; continue; }
            float u = Mathf.Repeat(wispClock / w.life + w.phase, 1f);
            Vector2 d = w.dir;
            float r = Mathf.Lerp(.45f, 1.25f, u);
            var t = sr.transform;
            t.localPosition = new Vector3(d.x * halfW * r, d.y * halfH * r * .8f, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            float len = w.len * (.6f + .9f * u);
            t.localScale = new Vector3(.9f, len, 1f);
            sr.color = new Color(1f, 1f, 1f, wispOn * (1f - u) * .9f);
            sr.enabled = true;
            VisibleWisps++;
        }
    }

    // Everything back (the pass is over, the world changed, the scene went).
    public void Release()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null;
        if (cells != null) foreach (var s in cells) if (s != null) BossUtil.Kill(s);
        if (wispSprite != null) BossUtil.Kill(wispSprite);
        if (whiteSprite != null) BossUtil.Kill(whiteSprite);
        if (atlas != null) BossUtil.Kill(atlas);
        cells = null; wispSprite = whiteSprite = null; atlas = null;
        bankSr = wispSr = null; whiteSr = null;
        pixels = null; density = null;
        built = -1;
    }
}
