using UnityEngine;

// WAVE 2's own drawings (DroneWave2): crisp neon pixel art, built once in code at a point filter and cached (no per-frame
// work, nothing allocated after the first call). Every new type has its own silhouette and colour so none of them reads as
// another: a spinning SAW (Orbit Blade), an amber HEX PLATE (Shield Warden), a violet ORB that swells (Nova Pulse), a
// crackling electric RING (Tesla Coil), a white-hot LANE and BEAM (Lance), red-nosed MISSILES (Missile Pod), spiked red
// MINES (Mine Layer), and a BADGE on each gun drone that has a job of its own (magnet, cross, snowflake, flame, swirl,
// hourglass, echo chevrons, pod, turret). Sprite.Create()d sprites can die with an editor scene change: a stale one is rebuilt.
public static class DroneWave2Art
{
    public const float PixelsPerUnit = 64f;

    // ---- the palette (neon, the Bastion sample's dark ink outline) ----
    public static readonly Color32 Ink = new Color32(14, 16, 28, 255);
    public static readonly Color32 White = new Color32(255, 255, 255, 255);
    public static readonly Color32 SawCyan = new Color32(96, 240, 255, 255);
    public static readonly Color32 SawSteel = new Color32(70, 120, 190, 255);
    public static readonly Color32 SawDeep = new Color32(36, 58, 110, 255);
    public static readonly Color32 PlateGold = new Color32(255, 196, 64, 255);
    public static readonly Color32 PlateAmber = new Color32(214, 120, 30, 255);
    public static readonly Color32 PlateDeep = new Color32(120, 58, 18, 255);
    public static readonly Color32 NovaPink = new Color32(255, 110, 230, 255);
    public static readonly Color32 NovaViolet = new Color32(150, 70, 255, 255);
    public static readonly Color32 CoilBlue = new Color32(120, 200, 255, 255);
    public static readonly Color32 MineRed = new Color32(255, 70, 70, 255);
    public static readonly Color32 MineDark = new Color32(70, 40, 50, 255);
    public static readonly Color32 Flame = new Color32(255, 150, 40, 255);
    public static readonly Color32 FlameHot = new Color32(255, 236, 120, 255);
    public static readonly Color32 Ice = new Color32(170, 236, 255, 255);
    public static readonly Color32 Grav = new Color32(176, 110, 255, 255);
    public static readonly Color32 Medic = new Color32(90, 255, 140, 255);
    public static readonly Color32 Magnet = new Color32(255, 64, 160, 255);   // (rose: clear of the mine layer's red)
    public static readonly Color32 Echo = new Color32(200, 180, 255, 255);
    public static readonly Color32 Shard = new Color32(120, 255, 236, 255);

    static Sprite saw, plate, orb, ring, ringDashed, lane, beam, missile, mine, pool, hole, flame, frost, spark;
    static readonly Sprite[] badges = new Sprite[DroneTypes.Count];

    static Texture2D Tex(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    static Sprite Make(Color32[] px, int w, int h, Vector2 pivot)
    {
        var t = Tex(w, h);
        t.SetPixels32(px);
        t.Apply(false, true);
        var s = Sprite.Create(t, new Rect(0, 0, w, h), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    // An ink outline one pixel round every opaque pixel (on the clear ones).
    static void Outline(Color32[] px, int w, int h)
    {
        var src = (Color32[])px.Clone();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (src[y * w + x].a > 0) continue;
                bool edge = false;
                for (int dy = -1; dy <= 1 && !edge; dy++)
                    for (int dx = -1; dx <= 1 && !edge; dx++)
                    {
                        if ((dx != 0 && dy != 0)) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        edge = src[ny * w + nx].a > 200;
                    }
                if (edge) px[y * w + x] = Ink;
            }
    }

    // ---- ORBIT BLADE: a 24 px circular saw, eight raked teeth, a steel body, a cyan rim and a white hub (spun in code) ----
    public static Sprite Saw
    {
        get
        {
            if (saw != null) return saw;
            const int S = 24;
            var px = new Color32[S * S];
            float c = (S - 1) * .5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + .5f;           // 0..1
                    float tooth = Mathf.Repeat(a * 8f, 1f);                          // a raked saw tooth: steep front, long back
                    float outer = 8.2f + 3.2f * (1f - tooth);
                    if (r > outer) continue;
                    Color32 col;
                    if (r > outer - 1.3f) col = SawCyan;                             // the sharpened rim
                    else if (r < 2.2f) col = White;                                  // the hub
                    else if (r < 3.4f) col = Ink;                                    // the hub's ring
                    else if (r > 5.6f && r < 6.6f && Mathf.Repeat(a * 8f + .5f, 1f) < .35f) col = Ink;   // the cut-outs
                    else col = r < 5f ? SawSteel : SawDeep;
                    px[y * S + x] = col;
                }
            Outline(px, S, S);
            saw = Make(px, S, S, new Vector2(.5f, .5f));
            return saw;
        }
    }

    // ---- SHIELD WARDEN: an elongated hex plate (26 x 11), a gold face with a honeycomb seam, amber bevel, ink rim ----
    public static Sprite Plate
    {
        get
        {
            if (plate != null) return plate;
            const int W = 26, H = 11;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // a hexagon: flat top and bottom, pointed ends
                    float cy = (H - 1) * .5f, dy = Mathf.Abs(y - cy), cx = (W - 1) * .5f, dx = Mathf.Abs(x - cx);
                    if (dx > cx - dy * .9f) continue;
                    Color32 col = y >= H - 3 ? PlateGold : y <= 1 ? PlateDeep : PlateAmber;
                    // the honeycomb: a seam every 6 px, staggered by row
                    int seam = (x + (y > cy ? 3 : 0)) % 6;
                    if (seam == 0 && y > 1 && y < H - 2) col = PlateDeep;
                    if (y == H - 2 && x % 3 == 1) col = White;   // a glint along the top edge
                    px[y * W + x] = col;
                }
            Outline(px, W, H);
            plate = Make(px, W, H, new Vector2(.5f, .5f));
            return plate;
        }
    }

    // ---- NOVA PULSE: a 15 px orb, white core, pink, violet rim, a dithered halo (it swells with what it soaks) ----
    public static Sprite Orb
    {
        get
        {
            if (orb != null) return orb;
            const int S = 15;
            var px = new Color32[S * S];
            float c = (S - 1) * .5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 7.2f) continue;
                    Color32 col;
                    if (r < 1.8f) col = White;
                    else if (r < 3.6f) col = NovaPink;
                    else if (r < 5.4f) col = NovaViolet;
                    else if (((x + y) & 1) == 0) col = new Color32(NovaViolet.r, NovaViolet.g, NovaViolet.b, 150);
                    else continue;
                    px[y * S + x] = col;
                }
            orb = Make(px, S, S, new Vector2(.5f, .5f));
            return orb;
        }
    }

    // A white ring, 2 px thick, 64 px across (tinted: the nova's burst, the coil's field, the magnet's reach, a black hole's rim).
    public static Sprite Ring { get { if (ring == null) ring = MakeRing(false); return ring; } }
    // The same, broken into crackling dashes (the Tesla Coil: spun and flickered in code).
    public static Sprite RingDashed { get { if (ringDashed == null) ringDashed = MakeRing(true); return ringDashed; } }

    // ---- every wave-2 drone's own-colour halo: a 3 px ring and a soft fill, 32 px (drawn near 1:1, so it stays crisp) ----
    static Sprite halo;
    public static Sprite Halo
    {
        get
        {
            if (halo != null) return halo;
            const int S = 32;
            var px = new Color32[S * S];
            float c = (S - 1) * .5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 15.5f) continue;
                    px[y * S + x] = r >= 12.5f ? White : r >= 11.5f ? new Color32(255, 255, 255, 150) : new Color32(255, 255, 255, 84);
                }
            halo = Make(px, S, S, new Vector2(.5f, .5f));
            return halo;
        }
    }

    static Sprite MakeRing(bool dashed)
    {
        const int S = 64;
        var px = new Color32[S * S];
        float c = (S - 1) * .5f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < 29.5f || r > 31.5f) continue;
                if (dashed)
                {
                    float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + .5f;
                    float d = Mathf.Repeat(a * 14f, 1f);
                    if (d > .62f) continue;
                    // a zig-zag: the dash jumps a pixel in or out half way
                    if (d > .3f && r < 30.5f) continue;
                    if (d <= .3f && r > 30.5f) continue;
                }
                px[y * S + x] = White;
            }
        return Make(px, S, S, new Vector2(.5f, .5f));
    }

    // ---- LANCE: the lane (a faint 3 px column, brighter at the bottom) and the beam (a 7 px white-hot core, cyan edges) ----
    public static Sprite Lane
    {
        get
        {
            if (lane != null) return lane;
            const int W = 3, H = 32;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                byte a = (byte)Mathf.RoundToInt(255f * (1f - y / (float)H) * .9f);
                px[y * W + 1] = new Color32(255, 255, 255, a);
                if (y % 4 == 0) { px[y * W] = new Color32(255, 255, 255, (byte)(a / 2)); px[y * W + 2] = new Color32(255, 255, 255, (byte)(a / 2)); }
            }
            lane = Make(px, W, H, new Vector2(.5f, 0f));
            return lane;
        }
    }

    public static Sprite Beam
    {
        get
        {
            if (beam != null) return beam;
            const int W = 7, H = 4;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int d = Mathf.Abs(x - 3);
                    px[y * W + x] = d == 0 ? White : d == 1 ? new Color32(220, 255, 255, 255) : d == 2 ? new Color32(80, 230, 255, 230) : new Color32(40, 120, 255, 120);
                }
            beam = Make(px, W, H, new Vector2(.5f, 0f));
            return beam;
        }
    }

    // ---- MISSILE POD: a 5 x 11 micro-missile, white nose, grey body, red fins, an orange tail flame ----
    static readonly string[] missileMap =
    {
        "..w..",
        ".wwg.",
        ".ggg.",
        ".grg.",
        ".ggg.",
        "rgggr",
        "r.g.r",
        "..y..",
        ".yoy.",
        "..o..",
        "..o..",
    };

    public static Sprite Missile { get { if (missile == null) missile = FromMap(missileMap, new Vector2(.5f, .65f), true); return missile; } }

    // ---- MINE LAYER: an 11 px spiked mine, dark shell, a red eye (it blinks in code) ----
    static readonly string[] mineMap =
    {
        ".....r.....",
        "....kdk....",
        "..r.kdk.r..",
        "...kdddk...",
        ".kkdrrrdkk.",
        "rddrRRRrddr",
        ".kkdrrrdkk.",
        "...kdddk...",
        "..r.kdk.r..",
        "....kdk....",
        ".....r.....",
    };

    public static Sprite Mine { get { if (mine == null) mine = FromMap(mineMap, new Vector2(.5f, .5f), true); return mine; } }

    // ---- NAPALM FIELD: a 24 px burning pool, dithered at its rim ----
    public static Sprite Pool
    {
        get
        {
            if (pool != null) return pool;
            const int S = 24;
            var px = new Color32[S * S];
            float c = (S - 1) * .5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c, dy = (y - c) * 1.25f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float wob = 10.5f + 1.2f * Mathf.Sin(Mathf.Atan2(dy, dx) * 5f);
                    if (r > wob) continue;
                    Color32 col = r < wob * .35f ? FlameHot : r < wob * .7f ? Flame : new Color32(200, 60, 20, 255);
                    if (r > wob - 2f && ((x + y) & 1) == 1) col = new Color32(200, 60, 20, 140);
                    px[y * S + x] = col;
                }
            pool = Make(px, S, S, new Vector2(.5f, .5f));
            return pool;
        }
    }

    // ---- GRAVITY: a 15 px black hole, an ink centre and a violet rim ----
    public static Sprite Hole
    {
        get
        {
            if (hole != null) return hole;
            const int S = 15;
            var px = new Color32[S * S];
            float c = (S - 1) * .5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 7.2f) continue;
                    px[y * S + x] = r < 4.2f ? new Color32(6, 4, 14, 255) : r < 5.4f ? Grav : new Color32(Grav.r, Grav.g, Grav.b, 110);
                }
            hole = Make(px, S, S, new Vector2(.5f, .5f));
            return hole;
        }
    }

    // ---- BURN: a 5 x 7 flame (an enemy alight; flickered by flipping in code) ----
    static readonly string[] flameMap =
    {
        "..o..",
        ".oo..",
        ".oyo.",
        "oyyo.",
        "oyHyo",
        "oyHyo",
        ".ooo.",
    };
    public static Sprite FlameSprite { get { if (flame == null) flame = FromMap(flameMap, new Vector2(.5f, 0f), false); return flame; } }

    // ---- FROST: a 9 px snowflake (an enemy slowed) ----
    static readonly string[] frostMap =
    {
        "....i....",
        "..i.i.i..",
        "...iii...",
        ".i..i..i.",
        "iiiiIiiii",
        ".i..i..i.",
        "...iii...",
        "..i.i.i..",
        "....i....",
    };
    public static Sprite Frost { get { if (frost == null) frost = FromMap(frostMap, new Vector2(.5f, .5f), false); return frost; } }

    // A 3 px white spark (zaps, missile trails, shard glints).
    public static Sprite Spark
    {
        get
        {
            if (spark != null) return spark;
            var px = new Color32[9];
            px[1] = px[3] = px[5] = px[7] = new Color32(255, 255, 255, 170);
            px[4] = White;
            spark = Make(px, 3, 3, new Vector2(.5f, .5f));
            return spark;
        }
    }

    // ---- the badges: a 9 x 9 mark worn on a gun drone that has a job of its own (the type at a glance) ----
    static readonly string[] magnetMap = { ".........", ".mm...mm.", ".mm...mm.", ".mm...mm.", ".mm...mm.", ".mmm.mmm.", "..mmmmm..", "...mmm...", "........." };
    static readonly string[] medicMap = { ".........", "...ggg...", "...gWg...", ".gggWggg.", ".gWWWWWg.", ".gggWggg.", "...gWg...", "...ggg...", "........." };
    static readonly string[] snowMap = { "....i....", ".i..i..i.", "..i.i.i..", "...iIi...", "iiiIIIiii", "...iIi...", "..i.i.i..", ".i..i..i.", "....i...." };
    static readonly string[] fireMap = { "....o....", "...oo....", "...oyo...", "..oyyo...", "..oyHyo..", ".oyHHyo..", ".oyHHyo..", "..oyyo...", "...oo...." };
    static readonly string[] swirlMap = { ".........", "..vvvv...", ".v....v..", ".v.vv..v.", ".v.v.v.v.", ".v..vv.v.", "..v....v.", "...vvvv..", "........." };
    static readonly string[] glassMap = { ".sssssss.", "..sWWWs..", "..sWWWs..", "...sWs...", "....s....", "...s.s...", "..s.W.s..", "..sWWWs..", ".sssssss." };
    static readonly string[] echoMap = { ".........", "e...e....", ".e...e...", "..e...e..", "...e...e.", "..e...e..", ".e...e...", "e...e....", "........." };
    static readonly string[] podMap = { ".........", "..r...r..", ".rwr.rwr.", ".rgr.rgr.", ".rgr.rgr.", ".ggg.ggg.", ".g.g.g.g.", ".........", "........." };
    static readonly string[] turretMap = { ".........", "....w....", "....w....", "...www...", "..wwwww..", ".wwwwwww.", ".ww...ww.", ".w.....w.", "........." };

    // The badge of a type (null: none; a form that is its own drawing needs none).
    public static Sprite Badge(DroneType t)
    {
        int i = (int)t;
        if (i <= 0 || i >= badges.Length) return null;
        if (badges[i] != null) return badges[i];
        string[] map = null;
        switch (t)
        {
            case DroneType.Magnet: map = magnetMap; break;
            case DroneType.Medic: map = medicMap; break;
            case DroneType.FrostRounds: map = snowMap; break;
            case DroneType.Burn: map = fireMap; break;
            case DroneType.Gravity: map = swirlMap; break;
            case DroneType.TimeShard: case DroneType.ChronoLoop: map = glassMap; break;
            case DroneType.Echo: map = echoMap; break;
            case DroneType.MissilePod: case DroneType.ClusterSwarm: map = podMap; break;
            case DroneType.Sentry: map = turretMap; break;
        }
        if (map == null) return null;
        badges[i] = FromMap(map, new Vector2(.5f, .5f), true);
        return badges[i];
    }

    static Color32 Key(char k)
    {
        switch (k)
        {
            case 'w': return White;
            case 'W': return White;
            case 'g': return k == 'g' ? new Color32(150, 160, 175, 255) : White;
            case 'r': return MineRed;
            case 'R': return new Color32(255, 200, 200, 255);
            case 'k': return Ink;
            case 'd': return MineDark;
            case 'y': return FlameHot;
            case 'H': return White;
            case 'o': return Flame;
            case 'i': return Ice;
            case 'I': return White;
            case 'm': return Magnet;
            case 'v': return Grav;
            case 's': return Shard;
            case 'e': return Echo;
        }
        return new Color32(0, 0, 0, 0);
    }

    static Sprite FromMap(string[] map, Vector2 pivot, bool outline)
    {
        int h = map.Length, w = map[0].Length;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char k = map[h - 1 - y][x];   // row 0 of the map is the top
                if (k == '.') continue;
                var c = Key(k);
                // the medic's cross: green body, white heart of the cross
                if (k == 'g' && map == medicMap) c = Medic;
                px[y * w + x] = c;
            }
        // an ink rim (padded by one pixel so it has room)
        if (outline)
        {
            int W = w + 2, H = h + 2;
            var padded = new Color32[W * H];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) padded[(y + 1) * W + x + 1] = px[y * w + x];
            Outline(padded, W, H);
            return Make(padded, W, H, new Vector2((pivot.x * w + 1) / W, (pivot.y * h + 1) / H));
        }
        return Make(px, w, h, pivot);
    }

    // The colour a type's drone body takes (its own, so no two read alike).
    public static Color BodyColour(DroneType t)
    {
        switch (t)
        {
            case DroneType.Sentry: return new Color(1f, .85f, .35f);
            case DroneType.NovaPulse: case DroneType.GlacierPulse: return t == DroneType.GlacierPulse ? (Color)Ice : (Color)NovaPink;
            case DroneType.MissilePod: case DroneType.ClusterSwarm: return new Color(1f, .45f, .35f);
            case DroneType.Lance: case DroneType.Railgun: return new Color(.75f, 1f, 1f);
            case DroneType.TeslaCoil: case DroneType.StormCrown: return CoilBlue;
            case DroneType.MineLayer: case DroneType.NapalmField: return new Color(1f, .35f, .3f);
            case DroneType.Magnet: return Magnet;
            case DroneType.Medic: return Medic;
            case DroneType.FrostRounds: return Ice;
            case DroneType.Burn: return Flame;
            case DroneType.Gravity: return Grav;
            case DroneType.TimeShard: case DroneType.ChronoLoop: return Shard;
            case DroneType.Echo: return Echo;
        }
        return Color.white;
    }

    // The tint a type's bullets fly in (Color.clear: the squad's usual).
    public static Color BulletColour(DroneType t)
    {
        switch (t)
        {
            case DroneType.FrostRounds: return new Color(.6f, .95f, 1f);
            case DroneType.Burn: return new Color(1f, .55f, .15f);
            case DroneType.Gravity: return new Color(.7f, .45f, 1f);
            case DroneType.Magnet: return new Color(1f, .45f, .5f);
            case DroneType.Medic: return new Color(.45f, 1f, .6f);
            case DroneType.Sentry: return new Color(1f, .85f, .35f);
            case DroneType.TimeShard: case DroneType.ChronoLoop: return new Color(.5f, 1f, .95f);
            case DroneType.Echo: return new Color(.8f, .72f, 1f);
        }
        return Color.clear;
    }
}
