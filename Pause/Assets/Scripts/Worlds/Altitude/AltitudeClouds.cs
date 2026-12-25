using UnityEngine;

// THE CLOUD THE DIVE PUNCHES THROUGH, AND THE CLOUDS AT THE SHIP'S HEIGHT (docs/altitude-change.md, "The descent" and
// "Clouds at the ship's height").
//
// Every bank is the WORLD'S OWN painted cloud (BackdropDirector.SoftClouds: Storm's thunderheads, Frost's snow cloud, Desert's
// dust haze, ...), borrowed from the live backdrop and never copied: no texture is made or read. The only crisp pixels are the
// dive's streaks and the whiteout's texel (a 16 x 40 atlas).
//
// THE DIVE. Three layers of soft banks lie between cruise altitude and the ground. As the dive starts they are small and far;
// as it drops they rush UP and OUTWARD past the camera, growing as they near and thinning as they pass, near layer first. At
// mid-dive the ship punches through: a world-tinted whiteout (WhiteoutDive at PunchAt), a whoosh (AltitudeSfx.Whoosh) and a
// camera kick; then crisp streaks stream off the view's edges into the low pass. The climb plays the same banks backwards
// and lighter.
//
// AT THE SHIP'S HEIGHT the same pool draws the AIR BANKS: the LINGER (the climb's banks stay below the ship and fade over
// AltitudeTuning.LingerSeconds), the CRUISE GROUPS (now and then, a few soft banks and wisps slide down past the ship) and the
// RUSH GROUPS (lighter, faster, in the gravity run). Never drawn over play (ShipPlaneOrder is under the weather), see-through
// at the ship's height, and capped with the cloud shadows (AltitudeTuning.AirCoverCap). AltitudeChange says when (AirInput).
//
// Pooled: 15 banks, 10 wisps and the whiteout are made once; a frame only moves, scales, tints and re-sprites them (no
// allocation: AltitudeChangeTest, AltitudeAirCloudsTest). Stepped with the backdrop's scaled dt: a PAUSE holds a still frame.
public sealed class AltitudeClouds
{
    // ---- timing (fractions of the move) ----
    public const float PunchAt = .5f;          // the ship breaks through: the whiteout's peak and the camera kick
    public const float WhooshAt = .36f;        // the whoosh starts here (its swell lands on the punch: .14 of 2.4 s)
    public const float WhiteoutDive = .62f, WhiteoutClimb = .4f;   // the veil's peak alpha (the ship and its shots stay readable)
    public const float WhiteoutWidth = .075f;  // its half-width (gaussian), a fraction of the move: ~.3 s at the dive's 2.4 s
    public const float PunchKick = .045f;      // CameraKick (its ceiling is .07)
    public const float ClimbKick = .02f;       // the climb's lighter bump through the deck
    public const float TrailSeconds = .7f;     // streaks keep streaming off the edges this long into the low pass
    public static float BuildSeconds => GravityRunTuning.CloudBuildSeconds;   // the build-up: wisps, then the banks thickening
    public const float BuildGrow = 1.7f;   // ... the banks rise this much toward the camera over it (and the dive starts from there)
    const float HeldWispR = .82f;              // the build-up's wisps sit this far out (of the half view): on the edges, not the play
    // How far the build-up has come: 0 .. 1 through the warning's last BuildSeconds, 1 through the dive, 0 otherwise.
    public float Build { get; private set; }
    // ---- sorting ----
    public const int UnderOrder = AltitudeVeil.Order + 3;   // -17..-15 by layer: over the backdrop and the veil's streaks, under weather (-8)
    public const int OverOrder = 48;                         // 48..51: over the ship and the elites, under floaties (75) and HUD sprites (84+)
    public const float OverAt = 2.6f;          // a bank this many times its starting size has come up past the ship
    // ---- the pool ----
    public const int LayerCount = 3;           // 0 far (lowest, passed last), 1 mid, 2 near (passed first)
    static readonly int[] PerLayer = { 6, 5, 4 };
    public const int BankCount = 15, WispCount = 10;
    const float E = .07f;                      // the perspective's near limit (a bank passes the camera at its passAt)
    // ---- the soft banks ----
    public const float SoftWidth = 1.25f;      // a bank's painted square is drawn this many times its nominal width (its soft margins)
    public const float ThinFrom = 2.2f, ThinTo = 6.2f;   // the dive: a bank fades from this many times its starting size to that
    public const float OverAlpha = .8f, FarAlpha = .85f;  // going by over the ship / the far layer (the rest: 1)
    public const float ClimbAlpha = .85f;      // the climb's banks, lighter
    // ---- the crisp streaks (the dive's mix: small, fast, near the camera) and the whiteout's texel ----
    public const int StreakW = 8, StreakH = 40, AtlasW = 16, AtlasH = 40;
    // ---- the air banks (the linger after a climb, the cruise and rush groups; AltitudeTuning has the knobs) ----
    public const float ClimbEndAppear = .7f;   // the climb leaves its banks this thick (the linger fades them on from there)
    public const int ShipPlaneOrder = AltitudeVeil.Order + 11;   // -9: at the ship's height, over the banks below and every
                                                                  // backdrop layer, under the weather (-8), the hazards and play
    public const int RushUnderOrder = GroundCannonTuning.Order - 1;   // -31: a rush group's low banks lie UNDER the ground cannons
                                                                       // (low mist over every backdrop layer: never hiding a gun)
    public const float InkShare = .35f;        // the share of a bank's painted square its cloud covers (alpha-weighted)

    struct Bank { public int layer, shape; public bool flip; public Vector2 dir; public float passAt, size, drift; }
    struct Wisp { public Vector2 dir; public float phase, life, len; }

    // The world's cloud tones: the whiteout, the streaks and the swallow's sink (AltitudeSwallow) take them; the entry cloud deck's
    // own when it can be read (EntryClouds), else the world's script palette.
    public struct Palette { public Color32 light, mid, shadow, deep; }

    readonly string world;
    Palette pal;
    public bool FromEntryDeck { get; private set; }
    readonly Bank[] banks = new Bank[BankCount];
    readonly Wisp[] wisps = new Wisp[WispCount];
    bool prepared;
    BackdropDirector.SoftCloudArt art;
    float[] bankW, wispW;                      // each soft sprite's own width (units at scale 1)
    Color32[] pixels;
    Texture2D atlas;
    Sprite streakSprite, whiteSprite;
    Material spriteMaterial;                   // the renderers' default (the streaks, the whiteout)
    Transform root;
    SpriteRenderer[] bankSr, wispSr;
    SpriteRenderer whiteSr;
    float trail, wispClock, lastP = -1f;
    AltitudePhase lastPhase = AltitudePhase.Cruise;

    public enum AirKind : byte { None, Linger, Under, Wisp, Near }
    struct AirBank { public AirKind kind; public int shape, order; public bool flip, rush; public float x, y, vx, vy, k, alpha, yield, age, life; }
    readonly AirBank[] airBanks = new AirBank[BankCount];
    readonly System.Random airRng;
    bool airOn, lingerOn, groupOn, rushOn, crowded, wasRush;
    float cruiseWait, rushWait, groupOut, crowdClock, shadowCover;

    // What the air banks need to know (AltitudeChange fills it every frame; the default -- the tests' plain Step -- lets a
    // linger play and starts no group).
    public struct AirInput
    {
        public bool calm;                // a cruise group may show: cruise, live, no card, no boss, no warning
        public bool canStart;            // ... and a new one may start (room before the dive's warning and the boss warning)
        public bool rush;                // a rush group may show: down low in the gravity run, live, no card
        public bool rushStart;           // ... and a new one may start (room before the wind-down and the boss)
        public bool hurry;               // what lingers thins out now (the boss coming out, the run ending)
        public bool hasShip;
        public Vector3 ship;             // the ship, world space
        public CloudShadowLayer shadows; // the world's cloud shadows (null: none)
    }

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
    public Color32[] Pixels => pixels;   // the streak atlas as drawn (edit mode only; null in play)
    public BackdropDirector.SoftCloudArt SoftArt => art;
    public SpriteRenderer BankRenderer(int i) { return bankSr != null && i >= 0 && i < bankSr.Length ? bankSr[i] : null; }
    public SpriteRenderer WispRenderer(int i) { return wispSr != null && i >= 0 && i < wispSr.Length ? wispSr[i] : null; }

    // ---- the air banks (tests) ----
    public int LingerBanks { get; private set; }      // linger banks drawn this frame
    public int CruiseBanks { get; private set; }      // cruise banks drawn this frame
    public int RushBanks { get; private set; }        // rush banks drawn this frame
    public int ShipPlaneBanks { get; private set; }   // ... of them at the ship's height (ShipPlaneOrder)
    public float ShipPlaneAlpha { get; private set; } // the most opaque of those this frame
    public int TopAirOrder { get; private set; }      // the highest sorting order an air bank was drawn at this frame
    public float AirCover { get; private set; }       // the share of the view the air banks cover this frame (alpha-weighted)
    public float ShadowCover => shadowCover;          // the cloud shadows' share, as last sampled
    public bool Crowded => crowded;
    public bool Lingering => lingerOn;
    public bool GroupOn => groupOn;
    public int Groups { get; private set; }           // cruise groups started
    public int Rushes { get; private set; }           // rush groups started
    public float CruiseWait => cruiseWait;            // seconds of calm cruise to the next group
    public AirKind AirKindOf(int i) { return i >= 0 && i < BankCount ? airBanks[i].kind : AirKind.None; }
    public bool AirRush(int i) { return i >= 0 && i < BankCount && airBanks[i].kind != AirKind.None && airBanks[i].rush; }

    AltitudeClouds(string world, Palette pal)
    {
        this.world = world; this.pal = pal;
        // THE SAME WEATHER AS THE PLANETFALL: the tones are the world's entry cloud decks' own (PlanetfallDef.deck / deckDark)
        FromEntryDeck = EntryClouds.Sample(world, ref this.pal);
        airRng = new System.Random(Seed() * 13 + 5);
        cruiseWait = Range(AltitudeTuning.CruiseFirstMin, AltitudeTuning.CruiseFirstMax);
    }

    float Range(float a, float b) { return a + (float)airRng.NextDouble() * (b - a); }

    // Reads the world's entry-deck tones now (EntryClouds caches them), so the one GPU read-back happens while the world
    // preloads, not when the gravity pull's warning comes up mid-run (WorldArtPreload.Pump).
    // One stage a call (EntryClouds.Step); true once there is nothing left to do.
    public static bool WarmEntry(string world)
    {
        Palette p;
        return EntryClouds.Off || !PaletteOf(world, out p) || EntryClouds.Step(world);
    }

    // The world's clouds (null for a world with no pass: Space).
    public static AltitudeClouds For(string world)
    {
        Palette p;
        return PaletteOf(world, out p) ? new AltitudeClouds(world, p) : null;
    }

    static Color32 C(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

    // Each world's cloud tones, from its own sky (the fallback when the entry deck cannot be read).
    public static bool PaletteOf(string world, out Palette p)
    {
        p = default;
        switch (world)
        {
            case "Storm":   p.light = C(0xb9bfe0); p.mid = C(0x7a80b0); p.shadow = C(0x4a4f80); p.deep = C(0x2a2d52); break;   // thunderheads
            case "Frost":   p.light = C(0xf6faff); p.mid = C(0xd6e4f3); p.shadow = C(0xa6bdd9); p.deep = C(0x7690b5); break;   // snow cloud
            case "Desert":  p.light = C(0xf2dcae); p.mid = C(0xdcb880); p.shadow = C(0xb48a58); p.deep = C(0x80603c); break;   // dust haze
            case "Spire":   p.light = C(0xe6ecfb); p.mid = C(0xb4c2e4); p.shadow = C(0x7d8fbd); p.deep = C(0x4b5b88); break;   // cobalt-white cloud sea over the tower
            case "Tide":    p.light = C(0xeaf5f3); p.mid = C(0xc0dadc); p.shadow = C(0x8db4ba); p.deep = C(0x5e8891); break;   // sea mist
            case "Verdant": p.light = C(0xeff7e6); p.mid = C(0xc8ddc0); p.shadow = C(0x96b696); p.deep = C(0x627f67); break;   // spore cloud
            case "Ember":   p.light = C(0x958a82); p.mid = C(0x645a55); p.shadow = C(0x403736); p.deep = C(0x262120); break;   // ash and smoke
            default: return false;
        }
        return true;
    }

    // The live backdrop's director for this world (its soft cloud art), if it is up.
    static BackdropDirector DirectorOf(string world)
    {
        var set = AltitudeChange.Set;
        if (set == null || set.Spec.world != world) set = WorldBackdrop.Instance != null ? WorldBackdrop.Instance.Current : null;
        return set != null && set.Spec.world == world ? set.Director : null;
    }

    // ---- building ----

    public void Prepare()
    {
        if (prepared) return;
        prepared = true;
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
                    shape = b * 3 + layer,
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

    // One step of the build (the warning's frames, the cruise's run-up): everything is small now, so one step does it.
    public void BuildStep()
    {
        if (!prepared) Prepare();
        if (root == null) Finish();
    }

    // Everything at once (the dive came without a warning's frames: a forced pass, a test).
    public void Ensure() { BuildStep(); }

    static readonly float[] Bayer =
    {
        0f / 16, 8f / 16, 2f / 16, 10f / 16,
        12f / 16, 4f / 16, 14f / 16, 6f / 16,
        3f / 16, 11f / 16, 1f / 16, 9f / 16,
        15f / 16, 7f / 16, 13f / 16, 5f / 16,
    };
    static float Dither(int x, int y) { return Bayer[(y & 3) * 4 + (x & 3)] + 1f / 32f; }

    // The soft art (borrowed from the live backdrop), the crisp streak (an 8 x 40 dithered streak) and the whiteout's texel, the
    // texture, the sprites and the pool.
    void Finish()
    {
        var director = DirectorOf(world);
        art = director != null ? director.SoftClouds : default;
        bankW = Widths(art.banks);
        wispW = Widths(art.wisps);

        pixels = new Color32[AtlasW * AtlasH];
        for (int y = 0; y < StreakH; y++)
            for (int x = 0; x < StreakW; x++)
            {
                float v = (y + .5f) / StreakH;
                float w = 3.4f * Mathf.Pow(Mathf.Sin(Mathf.PI * v), .7f) * (1f - .35f * v);   // a head and a thinning tail
                float off = Mathf.Abs(x + .5f - StreakW * .5f);
                float dz = Dither(x, y);
                bool on = off < w - 1f || (off < w && dz < w - off);
                pixels[y * AtlasW + x] = on ? (off < w * .45f ? pal.light : pal.mid) : new Color32(0, 0, 0, 0);
            }
        for (int y = 0; y < 4; y++) for (int x = AtlasW - 4; x < AtlasW; x++) pixels[y * AtlasW + x] = new Color32(255, 255, 255, 255);
        atlas = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, false) { name = "AltitudeClouds_" + world, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        atlas.SetPixels32(pixels);
        // (in play no readable copy is kept; edit mode keeps the drawing for the tests: Pixels)
        atlas.Apply(false, Application.isPlaying);
        if (Application.isPlaying) pixels = null;
        streakSprite = Sprite.Create(atlas, new Rect(0, 0, StreakW, StreakH), new Vector2(.5f, .5f), StreakH, 0, SpriteMeshType.FullRect);
        whiteSprite = Sprite.Create(atlas, new Rect(AtlasW - 4, 0, 4, 4), new Vector2(.5f, .5f), 4, 0, SpriteMeshType.FullRect);

        root = new GameObject("~AltitudeClouds").transform;
        var wb = WorldBackdrop.Instance;
        if (wb != null) root.SetParent(wb.transform, false);
        bankSr = new SpriteRenderer[BankCount];
        for (int i = 0; i < BankCount; i++)
        {
            bankSr[i] = Part("Bank" + i, UnderOrder + banks[i].layer);
            if (art.bankMaterial != null) bankSr[i].sharedMaterial = art.bankMaterial;
        }
        wispSr = new SpriteRenderer[WispCount];
        for (int i = 0; i < WispCount; i++) { wispSr[i] = Part("Wisp" + i, OverOrder + 2); wispSr[i].sprite = streakSprite; }
        whiteSr = Part("Whiteout", OverOrder + 3);
        whiteSr.sprite = whiteSprite;
        spriteMaterial = whiteSr.sharedMaterial;
    }

    static float[] Widths(Sprite[] sprites)
    {
        if (sprites == null || sprites.Length == 0) return null;
        var w = new float[sprites.Length];
        for (int i = 0; i < sprites.Length; i++) w[i] = sprites[i] != null ? Mathf.Max(1e-4f, sprites[i].bounds.size.x) : 1f;
        return w;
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

    // A renderer's look, set only when it changes (a frame re-sprites without dirtying what already matches).
    static void Look(SpriteRenderer sr, Sprite s, Material m)
    {
        if (sr.sprite != s) sr.sprite = s;
        if (m != null && sr.sharedMaterial != m) sr.sharedMaterial = m;
    }

    // A soft bank of `shape` drawn `width` units wide (its painted square) at local (x, y) in `tint` x `alpha`.
    void DrawBank(SpriteRenderer sr, int shape, bool wisp, bool flip, float x, float y, float width, Color tint, float alpha, int order)
    {
        var sprites = wisp ? art.wisps : art.banks;
        var widths = wisp ? wispW : bankW;
        int i = shape % sprites.Length;
        Look(sr, sprites[i], wisp ? (art.wispMaterial != null ? art.wispMaterial : spriteMaterial) : (art.bankMaterial != null ? art.bankMaterial : spriteMaterial));
        sr.flipX = flip;
        sr.sortingOrder = order;
        sr.color = new Color(tint.r, tint.g, tint.b, alpha * tint.a);
        var t = sr.transform;
        float s = width / widths[i];
        t.localPosition = new Vector3(x, y, 0f);
        t.localScale = new Vector3(s, s, 1f);
        sr.enabled = true;
    }

    bool HasWispArt => art.wisps != null && art.wisps.Length > 0;

    // ---- one frame ----

    // `centre` / half sizes: the view (the root rides the backdrop's root, which follows the camera).
    public void Step(float dt, AltitudePass pass, Vector3 centre, float halfW, float halfH) { Step(dt, pass, centre, halfW, halfH, default); }

    // ... with the air banks' situation (AltitudeChange: may a group show / start, the ship, the cloud shadows).
    public void Step(float dt, AltitudePass pass, Vector3 centre, float halfW, float halfH, in AirInput air)
    {
        VisibleBanks = VisibleWisps = LayersSeen = OverBanks = 0;
        LingerBanks = CruiseBanks = RushBanks = ShipPlaneBanks = 0;
        ShipPlaneAlpha = 0f; AirCover = 0f;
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
        // THE BUILD-UP (GravityRunTuning.CloudBuild*): over the last CloudBuildSeconds of the warning the cover comes in under
        // the ship -- wisps first, then the banks condensing (alpha rising) and rising toward the camera -- and only once it is
        // full does the pull start and the board sink into it. Monotonic, frame by frame (GravityRunTest).
        bool warnTail = phase == AltitudePhase.Warn && pass.PhaseTime > AltitudeTuning.WarnSeconds - BuildSeconds;
        float build = phase == AltitudePhase.Warn ? Mathf.Clamp01((pass.PhaseTime - (AltitudeTuning.WarnSeconds - BuildSeconds)) / BuildSeconds) : 1f;
        Build = phase == AltitudePhase.Warn ? build : phase == AltitudePhase.Dive ? 1f : 0f;
        if (lastPhase == AltitudePhase.Dive && phase == AltitudePhase.Low) trail = TrailSeconds;
        if (phase != AltitudePhase.Low) { if (!diving) trail = 0f; }
        else if (dt > 0f) trail = Mathf.Max(0f, trail - dt);
        bool active = diving || climbing || warnTail || trail > 0f;
        if (!active)
        {
            // the climb is over: its banks stay below the ship and drift away (the linger); at cruise and down low in the rush,
            // now and then a group drifts by at the ship's height
            if (lastPhase == AltitudePhase.Climb && root != null) BeginLinger(halfW, halfH);
            lastPhase = phase; lastP = -1f;
            AirStep(dt, centre, halfW, halfH, air);
            return;
        }
        if (airOn) EndAir();   // (the dive's and the climb's banks take the pool back)
        if (root == null) Ensure();
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        root.position = new Vector3(centre.x, centre.y, 0f);
        wispClock += dt;

        float p = diving || climbing ? pass.MoveProgress : warnTail || phase == AltitudePhase.Warn ? 0f : 1f;
        // where the camera is among the banks: 0 above them all (cruise) .. 1 below them all (low); the climb runs it back
        float e = climbing ? 1f - p : diving ? p : warnTail ? 0f : 1f;
        // condensing in under the ship (the warning's last moment), and thinning under it at the end of a climb (to the linger's
        // starting thickness: the linger takes them on from there)
        float bankBuild = Mathf.Clamp01((build - GravityRunTuning.CloudBankFrom) / (1f - GravityRunTuning.CloudBankFrom));
        float appear = warnTail || phase == AltitudePhase.Warn ? AltitudePass.Ease(bankBuild)
                     : climbing ? Mathf.Max(ClimbEndAppear, Mathf.Clamp01((1f - p) / .14f)) : 1f;
        // the banks rise toward the camera through the build-up and the dive
        float grow = phase == AltitudePhase.Warn ? 1f + (BuildGrow - 1f) * AltitudePass.Ease(build) : diving ? BuildGrow : 1f;
        float whitePeak = climbing ? WhiteoutClimb : WhiteoutDive;

        // the events: the whoosh just ahead of the punch, the kick on it (the dive; the climb only whooshes)
        if ((diving || climbing) && dt > 0f && lastP >= 0f)
        {
            if (lastP < WhooshAt && p >= WhooshAt) { Whooshes++; AltitudeSfx.Whoosh(climbing ? .7f : 1f); }
            if (lastP < PunchAt && p >= PunchAt) { Punches++; CameraKick.Kick(diving ? PunchKick : ClimbKick); }
        }
        if (diving || climbing) lastP = p; else lastP = -1f;
        lastPhase = phase;

        bool soft = art.Ok;
        for (int i = 0; i < BankCount; i++)
        {
            var b = banks[i];
            var sr = bankSr[i];
            float ahead = b.passAt - e;
            if (!soft || ahead <= 0f || (!diving && !climbing && !warnTail) || (warnTail && bankBuild <= 0f)) { sr.enabled = false; continue; }
            float rel = (b.passAt + E) / (ahead + E);   // its size now over its size at cruise: 1 / its distance
            // thinning as it goes by (the soft art's own alpha: no dissolve steps)
            float thin = 1f - Mathf.SmoothStep(0f, 1f, (rel - ThinFrom) / (ThinTo - ThinFrom));
            if (thin <= .01f) { sr.enabled = false; continue; }
            bool over = rel >= OverAt;
            float drawn = rel * grow;
            float k = b.size * drawn;
            // out from the view's centre as it nears (perspective), drifting a little with the flight
            float x = b.dir.x * halfW * drawn + b.drift * e, y = b.dir.y * halfH * drawn - .5f * e;
            float h = k * SoftWidth * .5f;
            if (x - h > halfW || x + h < -halfW || y - h > halfH || y + h < -halfH) { sr.enabled = false; continue; }
            float alpha = (over ? OverAlpha : b.layer == 0 ? FarAlpha : 1f) * appear * thin * (climbing ? ClimbAlpha : 1f);
            DrawBank(sr, b.shape, false, b.flip, x, y, k * SoftWidth, art.bankTint, alpha, over ? OverOrder + b.layer : UnderOrder + b.layer);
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

        // THE BUILD-UP'S WISPS: the world's soft wisps held still at the view's edges -- they come in, they do not stream --
        // through the warning and the first moment of the pull, then they thin out as the dive's own banks take over
        float held = phase == AltitudePhase.Warn ? GravityRunTuning.CloudWispPeak * AltitudePass.Ease(Mathf.Clamp01(build / GravityRunTuning.CloudWispShare))
                   : diving ? GravityRunTuning.CloudWispPeak * (1f - Mathf.Clamp01((p - GravityRunTuning.CloudWispHold) / GravityRunTuning.CloudWispFade)) : 0f;
        if (held > .005f)
        {
            bool softWisp = HasWispArt || soft;
            for (int i = 0; i < WispCount; i++)
            {
                var w = wisps[i];
                var sr = wispSr[i];
                Vector2 d = w.dir;
                float x = d.x * halfW * HeldWispR, y = d.y * halfH * HeldWispR * .8f;
                if (softWisp)
                {
                    // (spread down both edges, one apart from the next: the soft art stacked on itself would read as a blob)
                    x = ((i & 1) == 0 ? 1f : -1f) * halfW * HeldWispR;
                    y = (Mathf.Lerp(-.8f, .8f, (i >> 1) / (WispCount / 2 - 1f)) + (w.phase - .5f) * .12f) * halfH;
                    sr.transform.localRotation = Quaternion.identity;
                    // (under play: they come in under the ship, the fight still on the board)
                    DrawBank(sr, i, HasWispArt, (i & 2) != 0, x, y, halfW * Mathf.Lerp(.75f, 1.05f, w.phase), HasWispArt ? art.wispTint : art.bankTint, held, ShipPlaneOrder);
                }
                else
                {
                    Look(sr, streakSprite, spriteMaterial);
                    var t = sr.transform;
                    t.localPosition = new Vector3(x, y, 0f);
                    t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                    t.localScale = new Vector3(.9f, w.len, 1f);
                    sr.flipX = false;
                    sr.sortingOrder = OverOrder + 2;
                    sr.color = new Color(1f, 1f, 1f, held);
                    sr.enabled = true;
                }
                VisibleWisps++;
            }
            return;
        }
        // THE STREAKS (the mix's crisp part): small, fast pixel streaks streaming off the edges once the ship is through, into
        // the first moment of the low pass (the climb has them before the punch, as it rises into the deck)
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
            Look(sr, streakSprite, spriteMaterial);
            sr.flipX = false;
            sr.sortingOrder = OverOrder + 2;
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

    // ---- the air banks ----

    // The climb is over: every bank it left on the view stays below the ship and drifts away.
    void BeginLinger(float halfW, float halfH)
    {
        float fall = AltitudeTuning.LingerFall * 2f * halfH, drift = AltitudeTuning.LingerDrift * 2f * halfW, wind = airRng.Next(2) == 0 ? -1f : 1f;
        bool any = false;
        for (int i = 0; i < BankCount; i++)
        {
            var b = banks[i];
            float par = AltitudeTuning.LingerParallax[b.layer];
            float d = Mathf.Clamp(b.drift / .25f, -1f, 1f);
            float life = AltitudeTuning.LingerSeconds * (b.layer == 2 ? AltitudeTuning.LingerNearShare : b.layer == 1 ? (1f + AltitudeTuning.LingerNearShare) * .5f : 1f);
            airBanks[i] = new AirBank
            {
                kind = AirKind.Linger, shape = b.shape, flip = b.flip, order = UnderOrder + b.layer,
                x = b.dir.x * halfW, y = b.dir.y * halfH, k = b.size,
                // a shared breeze and each bank's own pace across it; the near layer slides fastest (parallax)
                vx = (wind * .5f + d * .5f) * drift * par, vy = -fall * par,
                alpha = (b.layer == 0 ? FarAlpha : 1f) * ClimbAlpha * ClimbEndAppear, yield = 1f, age = 0f, life = life,
            };
            any = true;
        }
        lingerOn = any && art.Ok;
        groupOn = rushOn = false; groupOut = 0f; crowded = false; crowdClock = 0f;
        airOn = lingerOn;
    }

    // A cruise group: a few banks under the ship, a thin wisp layer at its height and now and then a near bank it flies through,
    // all entering from the top of the view and sliding down past it with the world (the nearer, the faster).
    void StartGroup(float halfW, float halfH, float shipX)
    {
        for (int i = 0; i < BankCount; i++) airBanks[i].kind = AirKind.None;
        float wind = (airRng.Next(2) == 0 ? -1f : 1f) * Range(.02f, .05f) * 2f * halfW;
        float cx = Range(-.45f, .45f) * halfW;
        int n = 0;
        int under = 3 + airRng.Next(2), wisps = 2 + airRng.Next(2);
        bool near = airRng.NextDouble() < AltitudeTuning.CruiseNearChance;
        for (int j = 0; j < under && n < BankCount; j++, n++)
        {
            float k = Range(.6f, .85f) * halfW;   // (sized to the view: a cloud bank, not a puff)
            airBanks[n] = NewAir(AirKind.Under, cx + Range(-.55f, .55f) * halfW, halfH + k * .5f + j * Range(.2f, .35f) * halfH, k,
                                 wind * .6f, -2f * halfH / AltitudeTuning.CruiseUnderCross, UnderOrder + 1, AltitudeTuning.CruiseUnderAlpha, false);
        }
        for (int j = 0; j < wisps && n < BankCount; j++, n++)
        {
            float k = Range(.65f, .9f) * halfW;
            airBanks[n] = NewAir(AirKind.Wisp, Range(-.7f, .7f) * halfW, halfH + k * .5f + Range(0f, .7f) * halfH, k,
                                 wind, -2f * halfH / AltitudeTuning.CruiseWispCross, ShipPlaneOrder, AltitudeTuning.CruiseWispAlpha, false);
        }
        if (near && n < BankCount)
        {
            float k = Range(.95f, 1.2f) * halfW;
            airBanks[n] = NewAir(AirKind.Near, Mathf.Clamp(shipX + Range(-.3f, .3f) * halfW, -halfW * .6f, halfW * .6f), halfH + k * .5f + Range(.3f, .8f) * halfH, k,
                                 wind * 1.4f, -2f * halfH / AltitudeTuning.CruiseNearCross, ShipPlaneOrder, AltitudeTuning.CruiseNearAlpha, false);
            n++;
        }
        groupOn = n > 0; rushOn = false; groupOut = 0f; lingerOn = false; crowded = false; crowdClock = 0f;
        airOn = groupOn;
        Groups++;
    }

    // A rush group (the gravity run, down low): lighter and faster than a cruise group -- two or three banks sliding by under the
    // ship, now and then a thin wisp at its height -- the speed of the run, never a wall over the fight.
    void StartRush(float halfW, float halfH)
    {
        for (int i = 0; i < BankCount; i++) airBanks[i].kind = AirKind.None;
        float wind = (airRng.Next(2) == 0 ? -1f : 1f) * Range(.03f, .07f) * 2f * halfW;
        int n = 0;
        int under = 2 + airRng.Next(2);
        float side = airRng.Next(2) == 0 ? -1f : 1f;   // (the group keeps to one side of the lane)
        for (int j = 0; j < under && n < BankCount; j++, n++)
        {
            float k = Range(.55f, .8f) * halfW;
            airBanks[n] = NewAir(AirKind.Under, side * Range(.25f, .75f) * halfW, halfH + k * .5f + j * Range(.3f, .5f) * halfH, k,
                                 wind * .6f, -2f * halfH / AltitudeTuning.RushUnderCross, RushUnderOrder, AltitudeTuning.RushUnderAlpha, true);
        }
        if (airRng.NextDouble() < AltitudeTuning.RushWispChance && n < BankCount)
        {
            float k = Range(.7f, .95f) * halfW;
            airBanks[n] = NewAir(AirKind.Wisp, -side * Range(.2f, .6f) * halfW, halfH + k * .5f + Range(.1f, .5f) * halfH, k,
                                 wind, -2f * halfH / AltitudeTuning.RushWispCross, ShipPlaneOrder, AltitudeTuning.RushWispAlpha, true);
            n++;
        }
        rushOn = n > 0; groupOn = false; groupOut = 0f; lingerOn = false; crowded = false; crowdClock = 0f;
        airOn = rushOn;
        Rushes++;
    }

    AirBank NewAir(AirKind kind, float x, float y, float k, float vx, float vy, int order, float alpha, bool rush)
    {
        return new AirBank
        {
            kind = kind, shape = airRng.Next(16), flip = airRng.Next(2) == 0, order = order, rush = rush,
            x = x, y = y, k = k, vx = vx, vy = vy, alpha = Mathf.Min(alpha, order >= ShipPlaneOrder ? AltitudeTuning.ShipPlaneAlphaCap : 1f), yield = 1f,
        };
    }

    void EndAir()
    {
        for (int i = 0; i < BankCount; i++) airBanks[i].kind = AirKind.None;
        airOn = lingerOn = groupOn = rushOn = false; groupOut = 0f;
    }

    // Is a cloud shadow on the ship (its core, a little wide: a bank gets out of the way before the two meet)?
    static bool ShadowOnShip(CloudShadowLayer shadows, Vector3 ship, float alphaMin, float margin)
    {
        if (shadows == null) return false;
        for (int i = 0; i < shadows.Count; i++)
        {
            if (!shadows.IsActive(i)) continue;
            var sr = shadows.Renderer(i);
            if (sr == null || !sr.enabled || sr.color.a < alphaMin) continue;
            var b = sr.bounds;
            if (Mathf.Abs(ship.x - b.center.x) < b.extents.x * .72f + margin && Mathf.Abs(ship.y - b.center.y) < b.extents.y * .72f + margin) return true;
        }
        return false;
    }
    public const float ShadowOnShipAlpha = .02f, ShadowOnShipMargin = .5f;   // (the tests check the meeting with .05 and no margin)
    public static bool ShadowOnShip(CloudShadowLayer shadows, Vector3 ship) { return ShadowOnShip(shadows, ship, .05f, 0f); }

    void AirStep(float dt, Vector3 centre, float halfW, float halfH, in AirInput a)
    {
        LingerBanks = CruiseBanks = RushBanks = ShipPlaneBanks = 0;
        ShipPlaneAlpha = 0f; AirCover = 0f; TopAirOrder = int.MinValue;
        // the cruise clock (start to start) runs only through calm cruise, the rush clock only through the rush; the pool is made
        // a moment ahead of the first group
        if (a.calm && dt > 0f) cruiseWait -= dt;
        if (a.rush && !wasRush) rushWait = Range(AltitudeTuning.RushFirstMin, AltitudeTuning.RushFirstMax);
        wasRush = a.rush;
        if (a.rush && dt > 0f) rushWait -= dt;
        if (((a.calm && cruiseWait <= 1.5f) || (a.rush && rushWait <= 1.5f)) && root == null) BuildStep();
        if (root != null && art.Ok && !airOn && dt > 0f)
        {
            if (a.canStart && a.calm && cruiseWait <= 0f)
            {
                // (the cloud shadows already cover most of the room the two layers share: a little later)
                float shadowsNow = a.shadows != null ? a.shadows.Coverage() : 0f;
                if (shadowsNow > AltitudeTuning.AirCoverResume - .12f) cruiseWait = 3f;
                else
                {
                    StartGroup(halfW, halfH, a.hasShip ? a.ship.x - centre.x : 0f);
                    cruiseWait = Range(AltitudeTuning.CruiseEveryMin, AltitudeTuning.CruiseEveryMax);
                }
            }
            else if (a.rushStart && a.rush && rushWait <= 0f)
            {
                float shadowsNow = a.shadows != null ? a.shadows.Coverage() : 0f;
                if (shadowsNow > AltitudeTuning.AirCoverResume - .12f) rushWait = 2f;
                else
                {
                    StartRush(halfW, halfH);
                    rushWait = Range(AltitudeTuning.RushEveryMin, AltitudeTuning.RushEveryMax);
                }
            }
        }
        if (!airOn || root == null)
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            return;
        }
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        root.position = new Vector3(centre.x, centre.y, 0f);
        whiteSr.enabled = false;
        for (int i = 0; i < WispCount; i++) wispSr[i].enabled = false;
        // a card, the boss or the warning comes (a cruise group), the wind-down or a card (a rush group): it thins out fast
        if (((groupOn && !a.calm) || (rushOn && !a.rush)) && dt > 0f) groupOut = Mathf.Min(1f, groupOut + dt / AltitudeTuning.CruiseOutSeconds);
        Vector2 ship = new Vector2(a.ship.x - centre.x, a.ship.y - centre.y);
        bool shadowNear = a.hasShip && ShadowOnShip(a.shadows, a.ship, ShadowOnShipAlpha, ShadowOnShipMargin);
        bool shadowOnShip = shadowNear && ShadowOnShip(a.shadows, a.ship);
        // the two layers together: the shadows' cover is sampled four times a second (its own crowd guard's pace)
        if (dt > 0f && (crowdClock -= dt) <= 0f) { crowdClock = .25f; shadowCover = a.shadows != null ? a.shadows.Coverage() : 0f; }
        float view = 4f * halfW * halfH, full = 0f;
        bool alive = false;
        for (int i = 0; i < BankCount; i++)
        {
            ref AirBank b = ref airBanks[i];
            var sr = bankSr[i];
            if (b.kind == AirKind.None) { sr.enabled = false; continue; }
            if (dt > 0f)
            {
                b.x += b.vx * dt; b.y += b.vy * dt;
                b.age += dt * (b.kind == AirKind.Linger && a.hurry ? Mathf.Max(1f, b.life / AltitudeTuning.LingerHurrySeconds) : 1f);
            }
            float h = b.k * SoftWidth * .5f;
            // fading away: the linger over its life, a group as it is let go (the soft art's own alpha: no dissolve steps)
            float fade = b.kind == AirKind.Linger ? 1f - Mathf.SmoothStep(0f, 1f, b.age / b.life) : 1f - groupOut;
            if (fade <= .01f || b.y + h < -halfH - .2f) { b.kind = AirKind.None; sr.enabled = false; continue; }
            alive = true;
            // out of the way: the cap on the two layers together, and never on the ship while a cloud shadow is on it too
            float sx = Mathf.Abs(ship.x - b.x), sy = Mathf.Abs(ship.y - b.y);
            float core = h * .8f;   // (its soft square, most of it: the painted cloud and its haze)
            bool nearShip = a.hasShip && sx < core + AltitudeTuning.AirShipMargin && sy < core + AltitudeTuning.AirShipMargin;
            float target = crowded || (nearShip && shadowNear) ? 0f : 1f;
            b.yield = Mathf.MoveTowards(b.yield, target, dt * AltitudeTuning.AirYieldPerSecond);
            // (the ship darting under both at once: the bank goes at once, it never sits on the ship in a shadow)
            if (shadowOnShip && sx < core && sy < core) b.yield = 0f;
            float inView = Mathf.Clamp01((Mathf.Min(halfW, b.x + h) - Mathf.Max(-halfW, b.x - h)) / (2f * h)) *
                           Mathf.Clamp01((Mathf.Min(halfH, b.y + h) - Mathf.Max(-halfH, b.y - h)) / (2f * h));
            float ink = 4f * h * h * InkShare * inView / view * fade;
            full += ink;
            bool wisp = b.kind == AirKind.Wisp && HasWispArt;
            float alpha = b.alpha * b.yield * fade;
            if (inView <= 0f || alpha < .01f) { sr.enabled = false; continue; }
            DrawBank(sr, b.shape, wisp, b.flip, b.x, b.y, b.k * SoftWidth, wisp ? art.wispTint : art.bankTint, alpha, b.order);
            VisibleBanks++;
            AirCover += ink * b.yield;
            TopAirOrder = Mathf.Max(TopAirOrder, b.order);
            if (b.kind == AirKind.Linger) LingerBanks++; else if (b.rush) RushBanks++; else CruiseBanks++;
            if (b.order >= ShipPlaneOrder) { ShipPlaneBanks++; ShipPlaneAlpha = Mathf.Max(ShipPlaneAlpha, alpha); }
        }
        // (hysteresis on the banks' full cover, not their faded one, so the guard never flickers)
        if (shadowCover + full > AltitudeTuning.AirCoverCap) crowded = true;
        else if (shadowCover + full < AltitudeTuning.AirCoverResume) crowded = false;
        if (!alive) EndAir();
    }

    // Everything back (the pass is over, the world changed, the scene went). The soft art is the backdrop's: only borrowed.
    public void Release()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null;
        if (streakSprite != null) BossUtil.Kill(streakSprite);
        if (whiteSprite != null) BossUtil.Kill(whiteSprite);
        if (atlas != null) BossUtil.Kill(atlas);
        streakSprite = whiteSprite = null; atlas = null;
        bankSr = wispSr = null; whiteSr = null;
        pixels = null;
        art = default; bankW = wispW = null; spriteMaterial = null;
        prepared = false;
        EndAir();
    }
}

// The planetfall's cloud decks, read once a world (a GPU downsample of the imported textures: they are not CPU-readable) for
// AltitudeClouds: its four tones (luminance bands of the bright and the deep deck).
public static class EntryClouds
{
    public const int SwatchW = 256, SwatchH = 128;
    struct Entry { public bool ok; public AltitudeClouds.Palette pal; }
    static readonly System.Collections.Generic.Dictionary<string, Entry> cache = new System.Collections.Generic.Dictionary<string, Entry>();
    public static int Reads { get; private set; }
    public static bool Off;                  // tests: the script palette (the before of a before/after)

    public static bool Sample(string world, ref AltitudeClouds.Palette pal)
    {
        if (Off) return false;
        Entry e;
        if (!cache.TryGetValue(world, out e))
        {
            while (!Step(world)) { }   // asked for before the warm finished (or never warmed): the rest of it, now
            e = cache[world];
        }
        if (!e.ok) return false;
        pal = e.pal;
        return true;
    }

    static PlanetfallDef DefOf(string world)
    {
        foreach (var d in PlanetfallCatalog.All) if (d != null && d.folder != null && d.folder.Contains("/" + world + "/")) return d;
        return null;
    }

    // The read in STAGES, one a call (the warm runs one a frame): the bright deck's pixels, the dark deck's, then each deck's
    // sort and its two tones. All in one frame it was a 20 ms hitch under the boss's entrance (1.3 MB of sort keys).
    public const int Stages = 4;
    static string reading;
    static int stage;
    static Entry partial;
    static Color32[] brightPx, darkPx;

    // One stage of `world`'s read. True once it is cached (found or not).
    public static bool Step(string world)
    {
        if (cache.ContainsKey(world)) return true;
        if (reading != world) { reading = world; stage = 0; partial = new Entry(); brightPx = darkPx = null; }
        switch (stage++)
        {
            case 0:
            case 1:
                var def = DefOf(world);
                if (def == null || !SystemInfo.supportsRenderTextures) return Done(world);
                var deck = Resources.Load<Texture2D>(def.folder + (stage == 1 ? def.deck : def.deckDark));
                var px = deck != null ? Pixels(deck) : null;
                if (px == null) return Done(world);
                if (stage == 1) brightPx = px; else darkPx = px;
                return false;
            case 2:
                Bands(brightPx, .86f, .97f, .40f, .58f, out partial.pal.light, out partial.pal.mid);
                return false;
            default:
                Bands(darkPx, .55f, .72f, .12f, .30f, out partial.pal.shadow, out partial.pal.deep);
                Reads++;
                partial.ok = true;
                return Done(world);
        }
    }

    static bool Done(string world)
    {
        cache[world] = partial;
        reading = null;
        brightPx = darkPx = null;
        return true;
    }

    static float Lum(Color32 c) { return (.299f * c.r + .587f * c.g + .114f * c.b) / 255f; }

    // The deck's two tones off one sort by luminance.
    static void Bands(Color32[] px, float lo1, float hi1, float lo2, float hi2, out Color32 first, out Color32 second)
    {
        var order = new int[px.Length];
        var keys = new float[px.Length];
        for (int i = 0; i < px.Length; i++) { order[i] = i; keys[i] = Lum(px[i]); }
        System.Array.Sort(keys, order);
        first = Band(px, order, lo1, hi1);
        second = Band(px, order, lo2, hi2);
    }

    // The mean colour of the pixels between two luminance quantiles.
    static Color32 Band(Color32[] px, int[] order, float lo, float hi)
    {
        int a = Mathf.Clamp((int)(lo * px.Length), 0, px.Length - 1), z = Mathf.Clamp((int)(hi * px.Length), a + 1, px.Length);
        float r = 0f, g = 0f, bl = 0f;
        for (int i = a; i < z; i++) { var c = px[order[i]]; r += c.r; g += c.g; bl += c.b; }
        int n = z - a;
        return new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 255);
    }

    static Color32[] Pixels(Texture2D tex)
    {
        var rt = RenderTexture.GetTemporary(SwatchW, SwatchH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        try
        {
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(SwatchW, SwatchH, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, SwatchW, SwatchH), 0, 0);
            t.Apply(false);
            var px = t.GetPixels32();
            if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            return px;
        }
        catch (System.Exception ex) { Debug.LogException(ex); return null; }
        finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
    }

    public static void Clear() { cache.Clear(); reading = null; brightPx = darkPx = null; }
}
