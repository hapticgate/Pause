using UnityEngine;

// EVERY DRONE TYPE HAS ITS OWN LOOK (user, 2026-12-15, reviewing a GIF of every drone: "all the attacks look very much the same, like
// gunner, sweeper etc are all basically the same looking"). With dust level-ups on (RunLevel.Active) a drone's body, its bullets, its
// muzzle and its hits all come from ONE ROW of this table, keyed by its DroneType (DroneBuild.TypeOf). With the flag off nothing here
// is used: the guns keep the ship's weapon colour and GunBoltArt.
//
//   COLOUR   the ring colour of the type's card in the pick screen (Resources/DronePicks/<key>), so a card reads as its drone: the drone
//            body is tinted it (FloatieBattery.LateUpdate), its notch arc too (DroneUpgradeMarks), and the card's own icon rides on the
//            drone as its badge.
//   BOLT     the bullet's silhouette, drawn here as crisp pixel art (an ASCII map per shape, outlined in ink so it reads on the bright
//            worlds), its colours baked in. Each shape is unmistakable at phone size: GUNNER twin tracers, SWEEPER a wide crescent,
//            HUNTER a dart, TWIN gold shells, PIERCE a long lance, SPLIT a crystal shard, RICOCHET a ball with a dotted trail, ARC a
//            zig-zag spark, RAPID a red-hot streak, BIG SHOT a heavy slug, CRIT a star, OVERCLOCK a double chevron, SIPHON a violet drop
//            with a dust heart, LUCKY STAR a clover, DEADEYE a gold dart, HYPERDRIVE a white-hot comet.
//   MUZZLE   how it fires (DroneLookFx.Muzzle): a pair of sparks, a fan, a red flicker, a heavy puff.
//   RETICLE  HUNTER / DEADEYE flash a lock-on reticle on the target they fire at.
//
// Variants of a bolt (cached once each, never rebuilt): MASTERY (level 6: drawn bigger with a glowing trim round the ink) and HOT
// (OVERCLOCK / HYPERDRIVE's ramp near the top: the colours run toward white). A CRIT bullet of any type flies as the gold crit star.
//
// EXTENDING (new drone types): call DroneLooks.Set(type, look) once (a static constructor or the type's own setup); a type with no row
// falls back to GUNNER's. The table grows to fit any enum value. Everything is built on first use or in Prewarm (FloatieBattery.Build):
// no allocation once warm.
public enum BoltShape { Tracer, Crescent, Dart, Shell, Lance, Shard, Orb, Zigzag, Streak, Slug, Spark, Chevron, Drop, Clover, Comet }
public enum MuzzleStyle { Pair, Fan, Flicker, Puff }

public struct DroneLook
{
    public Color colour;     // body + bullet body + its sparks (the card's ring colour)
    public Color core;       // the bullet's hot core
    public Color accent;     // a second colour some bolts carry (SIPHON's dust, LUCKY STAR's gold, OVERCLOCK's bolt yellow)
    public BoltShape bolt;
    public float scale;      // the bolt's drawn size (1: the standard; never the hit radius)
    public MuzzleStyle muzzle;
    public bool reticle;     // flashes a lock-on reticle on the target it fires at
}

public static class DroneLooks
{
    public const float BoltPixelsPerUnit = 52f;   // a bolt's art pixel: chunky like the enemies' pixel art
    public const float MasteryScale = 1.22f;
    public const float HotFrom = .6f;              // the ramp's share past which the squad's bolts run white-hot (HYPERDRIVE)
    public const int Variants = 4;                 // plain, mastery, hot, hot mastery

    static DroneLook[] table;
    static bool[] has;
    static Sprite[] bolts;                         // [type * Variants + variant]
    static Sprite critBolt, critBoltMastery;

    static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }

    public static readonly Color HotOrange = Hex(0xFF8A3A);
    public static readonly Color CritGold = Hex(0xFFD23A);
    public static readonly Color DustGold = Hex(0xFFC857);
    public static readonly Color LuckyGreen = Hex(0x5CFF7A);
    public static readonly Color MasteryGold = Hex(0xFFD54A);
    static readonly Color32 Ink = new Color32(14, 10, 26, 235);

    static DroneLook L(int colour, int core, int accent, BoltShape bolt, float scale, MuzzleStyle muzzle, bool reticle = false)
    {
        return new DroneLook { colour = Hex(colour), core = Hex(core), accent = Hex(accent), bolt = bolt, scale = scale, muzzle = muzzle, reticle = reticle };
    }

    static void EnsureTable()
    {
        if (table != null) return;
        int n = 0;
        foreach (int v in System.Enum.GetValues(typeof(DroneType))) n = Mathf.Max(n, v + 1);
        table = new DroneLook[n]; has = new bool[n]; bolts = new Sprite[n * Variants];
        //                        colour    core      accent
        Put(DroneType.Gunner,     L(0x3AA8FF, 0xE6F6FF, 0x9AD8FF, BoltShape.Tracer, 1f, MuzzleStyle.Pair));
        Put(DroneType.Sweeper,    L(0xC6F04A, 0xFBFFE0, 0xE8FF9A, BoltShape.Crescent, 1f, MuzzleStyle.Fan));
        Put(DroneType.Hunter,     L(0x3DFF8C, 0xE8FFF0, 0xA8FFC8, BoltShape.Dart, 1f, MuzzleStyle.Pair, reticle: true));
        Put(DroneType.Twin,       L(0xFFC21A, 0xFFF6C8, 0xFFE27A, BoltShape.Shell, 1f, MuzzleStyle.Pair));
        Put(DroneType.Pierce,     L(0x6CC8FF, 0xFFFFFF, 0xC8ECFF, BoltShape.Lance, 1f, MuzzleStyle.Pair));
        Put(DroneType.Split,      L(0x9BE832, 0xF4FFD8, 0xD8FF7A, BoltShape.Shard, 1f, MuzzleStyle.Pair));
        Put(DroneType.Ricochet,   L(0xFF6A2A, 0xFFF0D8, 0xFFB27A, BoltShape.Orb, 1f, MuzzleStyle.Pair));
        Put(DroneType.Arc,        L(0xA070FF, 0xF4EEFF, 0xD2BCFF, BoltShape.Zigzag, 1f, MuzzleStyle.Pair));
        Put(DroneType.Rapid,      L(0xFF3A2E, 0xFFF2D0, 0xFF9A6A, BoltShape.Streak, 1f, MuzzleStyle.Flicker));
        Put(DroneType.BigShot,    L(0xFF8C1A, 0xFFF0C0, 0xFFC070, BoltShape.Slug, 1.1f, MuzzleStyle.Puff));
        Put(DroneType.Crit,       L(0xFF9A2A, 0xFFFBE0, 0xFFD23A, BoltShape.Spark, 1f, MuzzleStyle.Pair));
        Put(DroneType.Overclock,  L(0xA65CFF, 0xFFE860, 0xFFE860, BoltShape.Chevron, 1f, MuzzleStyle.Flicker));
        Put(DroneType.Siphon,     L(0x9A6CFF, 0xF2ECFF, 0xFFC857, BoltShape.Drop, 1f, MuzzleStyle.Pair));
        Put(DroneType.LuckyStar,  L(0x5CFF7A, 0xFFF6B0, 0xFFD54A, BoltShape.Clover, 1f, MuzzleStyle.Pair));
        Put(DroneType.Deadeye,    L(0xFFD23A, 0xFFFFFF, 0xFFF0A0, BoltShape.Dart, 1.25f, MuzzleStyle.Puff, reticle: true));
        Put(DroneType.Hyperdrive, L(0xFFE36A, 0xFFFFFF, 0xFFF6D0, BoltShape.Comet, 1.1f, MuzzleStyle.Flicker));
    }

    static void Put(DroneType t, DroneLook look)
    {
        int i = (int)t;
        if (i >= table.Length)
        {
            System.Array.Resize(ref table, i + 1); System.Array.Resize(ref has, i + 1); System.Array.Resize(ref bolts, (i + 1) * Variants);
        }
        table[i] = look; has[i] = true;
        for (int v = 0; v < Variants; v++) bolts[i * Variants + v] = null;
    }

    // A new type's row (or a change to one): its bolts are redrawn on next use.
    public static void Set(DroneType t, DroneLook look) { EnsureTable(); Put(t, look); }

    public static bool Has(DroneType t) { EnsureTable(); int i = (int)t; return i > 0 && i < has.Length && has[i]; }

    // The type's row; GUNNER's for None or a type with no row (an OPEN drone is a Gunner).
    public static DroneLook For(DroneType t)
    {
        EnsureTable();
        int i = (int)t;
        return i > 0 && i < has.Length && has[i] ? table[i] : table[(int)DroneType.Gunner];
    }

    // (a wave-2 type is drawn by DroneWave2Art: its card ring takes that colour)
    public static Color ColourOf(DroneType t) { return DroneTypes.IsWave2(t) && !Has(t) ? DroneWave2Art.BodyColour(t) : For(t).colour; }

    // The look a drone flies with: its build's type (an open slot is a Gunner). None when dust level-ups are off.
    public static DroneType LookOf(int slot)
    {
        if (!RunLevel.Active) return DroneType.None;
        var t = DroneBuild.TypeOf(slot);
        return t == DroneType.None ? DroneType.Gunner : t;
    }

    public static bool IsMastery(int slot) { return RunLevel.Active && DroneBuild.IsTyped(slot) && DroneBuild.LevelOf(slot) >= DroneTypes.MasteryLevel; }

    // OVERCLOCK / HYPERDRIVE's ramp, 0 (cold: just paused, or neither held) .. 1 (the top).
    public static float Heat
    {
        get
        {
            if (!RunLevel.Active) return 0f;
            int hyper = DroneBuild.ActiveLevel(DroneType.Hyperdrive), over = DroneBuild.ActiveLevel(DroneType.Overclock);
            if (hyper <= 0 && over <= 0) return 0f;
            float max = hyper > 0 ? DroneTypes.HyperdriveMax : DroneTypes.OverclockMax[Mathf.Clamp(over, 0, DroneTypes.MasteryLevel)];
            return max > 1f ? Mathf.Clamp01((DroneBuild.FireRate - 1f) / (max - 1f)) : 0f;
        }
    }
    public static bool HyperHeld { get { return RunLevel.Active && DroneBuild.ActiveLevel(DroneType.Hyperdrive) > 0; } }

    // ---- the bolts ----

    // The bolt of `t` (variant: mastery and / or white-hot). Built once, kept.
    public static Sprite Bolt(DroneType t, bool mastery, bool hot)
    {
        EnsureTable();
        int i = (int)t;
        if (i <= 0 || i >= has.Length || !has[i]) i = (int)DroneType.Gunner;
        int v = (mastery ? 1 : 0) + (hot ? 2 : 0);
        int k = i * Variants + v;
        if (bolts[k] != null) return bolts[k];
        var look = table[i];
        bolts[k] = Draw(Map(look.bolt), PivotOf(look.bolt), look.colour, look.core, look.accent, mastery, hot, "bolt_" + ((DroneType)i) + "_" + v);
        return bolts[k];
    }

    // A crit of any drone: the gold crit star.
    public static Sprite CritBolt(bool mastery)
    {
        if (mastery ? critBoltMastery != null : critBolt != null) return mastery ? critBoltMastery : critBolt;
        var s = Draw(CritMap, 4, CritGold, new Color(1f, 1f, .92f), Color.white, mastery, false, "bolt_crit" + (mastery ? "_m" : ""));
        if (mastery) critBoltMastery = s; else critBolt = s;
        return s;
    }

    public static void Prewarm()
    {
        EnsureTable();
        for (int i = 1; i < has.Length; i++)
        {
            if (!has[i]) continue;
            // (every variant, hot ones too: OVERCLOCK / HYPERDRIVE's ramp turns any type's bolt white-hot in mid-fight)
            Bolt((DroneType)i, false, false); Bolt((DroneType)i, true, false);
            Bolt((DroneType)i, false, true); Bolt((DroneType)i, true, true);
        }
        CritBolt(false); CritBolt(true);
        DroneLookFx.Prewarm();
    }

    // ---- the pixel maps: row 0 is the TIP (the bolt flies up); '.' empty, 1 dark, 2 body, 3 light, 4 core, 5 accent, 6 tail, 7 faint tail.
    // Each map's pivot row (the head's middle: a bullet is placed by its head) is PivotOf(shape). ----
    static readonly string[] TracerMap =
    {
        ".4...4.",
        ".4...4.",
        "343.343",
        "343.343",
        "232.232",
        "232.232",
        ".2...2.",
        ".6...6.",
        ".6...6.",
        ".7...7.",
        ".7...7.",
    };
    static readonly string[] CrescentMap =
    {
        "....444....",
        "..3344433..",
        ".232...232.",
        "22.......22",
        "2.........2",
    };
    static readonly string[] DartMap =
    {
        "...4...",
        "...4...",
        "..343..",
        "..343..",
        ".23432.",
        ".23432.",
        "2223222",
        "22.2.22",
        "2..2..2",
        "...6...",
        "...6...",
        "...7...",
    };
    static readonly string[] ShellMap =
    {
        ".343.",
        "34443",
        "34443",
        "23432",
        "23332",
        "22322",
        "11111",
        ".6.6.",
        ".7.7.",
    };
    static readonly string[] LanceMap =
    {
        "..4..",
        "..4..",
        ".343.",
        "34443",
        ".343.",
        ".343.",
        ".232.",
        ".232.",
        ".232.",
        "..2..",
        "..2..",
        "..2..",
        "..6..",
        "..6..",
        "..6..",
        "..6..",
        "..7..",
        "..7..",
        "..7..",
    };
    static readonly string[] ShardMap =
    {
        "...4...",
        "..344..",
        "..3442.",
        ".33422.",
        ".334222",
        "3344221",
        ".33422.",
        "..3422.",
        "..342..",
        "...2...",
        "...6...",
    };
    static readonly string[] OrbMap =
    {
        "..333..",
        ".34443.",
        "3444443",
        "3444443",
        "2344432",
        ".23332.",
        "..222..",
        ".......",
        "...6...",
        "...6...",
        ".......",
        "...7...",
        ".......",
        "...7...",
    };
    static readonly string[] ZigzagMap =
    {
        "...44.",
        "..443.",
        ".443..",
        ".3443.",
        "..344.",
        "...34.",
        "..343.",
        ".343..",
        ".34...",
        "..3...",
        "..2...",
        "..6...",
        "..6...",
        "..7...",
    };
    static readonly string[] StreakMap =
    {
        ".4.",
        "444",
        "343",
        "343",
        "343",
        ".3.",
        ".3.",
        ".2.",
        ".2.",
        ".2.",
        ".6.",
        ".6.",
        ".6.",
        ".7.",
        ".7.",
        ".7.",
    };
    static readonly string[] SlugMap =
    {
        "...333...",
        "..33443..",
        ".3344443.",
        ".3344443.",
        "334444433",
        "234444432",
        "233444332",
        "223333322",
        "222222222",
        "111111111",
        ".1.6.6.1.",
        "...6.6...",
        "...7.7...",
    };
    static readonly string[] SparkMap =
    {
        "...4...",
        "...3...",
        "..343..",
        ".34443.",
        "..343..",
        "...3...",
        "...2...",
        "...6...",
        "...6...",
        "...7...",
    };
    static readonly string[] ChevronMap =
    {
        "...4...",
        "..454..",
        ".45.54.",
        "45...54",
        "3.....3",
        "...4...",
        "..454..",
        ".45.54.",
        "45...54",
        "3.....3",
    };
    static readonly string[] DropMap =
    {
        "...4...",
        "..343..",
        "..343..",
        ".33433.",
        ".25552.",
        "2255522",
        "2225222",
        ".22222.",
        "..222..",
        "...6...",
        "...7...",
    };
    static readonly string[] CloverMap =
    {
        ".33...33.",
        "3443.3443",
        "3444.4443",
        ".3445443.",
        "...555...",
        ".3445443.",
        "3444.4443",
        "3443.3443",
        ".33...33.",
        "....6....",
        "....7....",
    };
    static readonly string[] CometMap =
    {
        "..4..",
        ".444.",
        "44444",
        "44444",
        "34443",
        ".343.",
        ".343.",
        ".232.",
        ".232.",
        "..2..",
        "..2..",
        "..6..",
        "..6..",
        "..6..",
        "..7..",
        "..7..",
    };
    static readonly string[] CritMap =
    {
        "....4....",
        "....4....",
        "...343...",
        "..34443..",
        "443444344",
        "..34443..",
        "...343...",
        "....3....",
        "....6....",
        "....6....",
        "....7....",
    };

    static int PivotOf(BoltShape s)
    {
        switch (s)
        {
            case BoltShape.Crescent: return 1;
            case BoltShape.Tracer: case BoltShape.Shell: case BoltShape.Streak: case BoltShape.Chevron: return 2;
            case BoltShape.Dart: case BoltShape.Lance: case BoltShape.Orb: case BoltShape.Zigzag: case BoltShape.Spark: case BoltShape.Comet: return 3;
            default: return 4;   // Shard, Slug, Drop, Clover
        }
    }

    static string[] Map(BoltShape s)
    {
        switch (s)
        {
            case BoltShape.Crescent: return CrescentMap;
            case BoltShape.Dart: return DartMap;
            case BoltShape.Shell: return ShellMap;
            case BoltShape.Lance: return LanceMap;
            case BoltShape.Shard: return ShardMap;
            case BoltShape.Orb: return OrbMap;
            case BoltShape.Zigzag: return ZigzagMap;
            case BoltShape.Streak: return StreakMap;
            case BoltShape.Slug: return SlugMap;
            case BoltShape.Spark: return SparkMap;
            case BoltShape.Chevron: return ChevronMap;
            case BoltShape.Drop: return DropMap;
            case BoltShape.Clover: return CloverMap;
            case BoltShape.Comet: return CometMap;
            default: return TracerMap;
        }
    }

    // The map's opaque pixels in the type's colours, a 1 px ink keyline round them; MASTERY adds a 1 px glow trim of the body colour
    // outside the ink. HOT runs every colour toward white.
    public static Sprite Draw(string[] map, int pivotRow, Color colour, Color core, Color accent, bool mastery, bool hot, string name)
    {
        int mh = map.Length, mw = 0;
        for (int r = 0; r < mh; r++) mw = Mathf.Max(mw, map[r].Length);
        pivotRow = Mathf.Clamp(pivotRow, 0, mh - 1);
        int pad = mastery ? 2 : 1;
        int w = mw + pad * 2, h = mh + pad * 2;
        var px = new Color32[w * h];
        var solid = new bool[w * h];
        Color dark = Color.Lerp(colour, Color.black, .45f), light = Color.Lerp(colour, Color.white, .45f);
        for (int r = 0; r < mh; r++)
        {
            string row = map[r];
            for (int c = 0; c < row.Length; c++)
            {
                char ch = row[c];
                Color col; float a = 1f;
                switch (ch)
                {
                    case '1': col = dark; break;
                    case '2': col = colour; break;
                    case '3': col = light; break;
                    case '4': col = core; break;
                    case '5': col = accent; break;
                    case '6': col = colour; a = .6f; break;
                    case '7': col = colour; a = .3f; break;
                    default: continue;
                }
                if (hot) col = Color.Lerp(col, Color.white, ch == '4' ? .3f : .55f);
                int x = c + pad, y = h - 1 - (r + pad);
                px[y * w + x] = new Color(col.r, col.g, col.b, a);
                if (a >= 1f) solid[y * w + x] = true;
            }
        }
        // the ink keyline: every empty pixel touching a solid one (4-neighbours)
        var inked = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (solid[i] || px[i].a > 0) continue;
                if ((x > 0 && solid[i - 1]) || (x < w - 1 && solid[i + 1]) || (y > 0 && solid[i - w]) || (y < h - 1 && solid[i + w]))
                { px[i] = Ink; inked[i] = true; }
            }
        if (mastery)
        {
            Color trim = MasteryGold;   // the gold of the drone's Mastery star, whatever the bolt's own colour
            var t32 = new Color32((byte)(trim.r * 255f), (byte)(trim.g * 255f), (byte)(trim.b * 255f), 150);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (px[i].a > 0) continue;
                    if ((x > 0 && inked[i - 1]) || (x < w - 1 && inked[i + 1]) || (y > 0 && inked[i - w]) || (y < h - 1 && inked[i + w])) px[i] = t32;
                }
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.SetPixels32(px);
        tex.Apply(false, false);   // (kept readable: a few hundred bytes each, and the tests read the drawings)
        float pivotY = (h - 1 - (pivotRow + pad) + .5f) / h;
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, pivotY), BoltPixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }
}
