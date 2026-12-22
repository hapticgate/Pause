using System;
using UnityEngine;

// HOW A HOSTILE SHOT LOOKS AND MOVES IN ITS OWN WORLD (docs/world-attacks-design.md 0.4).
//
// A skin is DATA, looked up by the shot's own world and kind -- never by the code that fired it -- so the whole
// roster and elite set is re-themed by art alone. EliteShot.Launch asks ShotSkins.For(world, kind); the answer says:
//
//   frames       the sprite pair (a, b) swapped at FrameFps, stepped like the other hostile things (never an
//                atom's smooth breath). b == a: one still frame.
//   drawScale    drawn size over the shot's nominal size; the HIT RADIUS never changes
//   motion       flags for the projectile behaviours of plan phase 1f (Streak, Shatter, Flutter, Slash, Roll, Burst)
//   trail/impact ids into the world's fx atlas (AttackArt), "" = none
//   sound ids    AttackAudio cue keys (plan phase 1h), "" = silent
//
// THE DEFAULT IS THE PROCEDURAL SHOT. Every (world, kind) resolves to the skin built from EliteFxArt, frames a == b,
// drawScale 1, no motion flags. A world's themed skins take over once ShotSkins.Enable(world) is called
// (EnableDeliveredWorlds enables every world at load), and then only the kinds the world's art covers (AttackArt
// supplies cells; the rest keep the procedural skin).
[Flags]
public enum ShotMotion
{
    None = 0,
    Streak = 1,    // very fast slug with a long trail
    Shatter = 2,   // splits into chips at a fuse or on a rail
    Flutter = 4,   // sinusoidal sideways flutter + spin
    Slash = 8,     // thin crescent crossing the lane on its row
    Roll = 16,     // a lobbed heavy log: lands, rolls, bounces off the rails
    Burst = 32,    // a lobbed pod that opens into a lingering cloud
}

public sealed class ShotSkin
{
    public int world;
    public EliteShots.Kind kind;
    public Sprite a, b;                 // never null once built (b == a for a still skin)
    public float drawScale = 1f;
    public float frameFps = 10f;        // EliteArt.Tick-ish: 8..12 fps for a two-frame skin
    public ShotMotion motion = ShotMotion.None;
    public string trail = "", impact = "", special = "";    // AttackArt fx cells ("" none)
    public string soundFire = "", soundImpact = "";         // AttackAudio cue keys ("" silent)
    public bool procedural = true;      // true: the EliteFxArt sprite, tinted by the game as today

    public bool TwoFrames => b != null && b != a;

    // The frame to show `age` seconds after launch.
    public Sprite FrameAt(float age)
    {
        if (!TwoFrames) return a;
        return (Mathf.FloorToInt(age * frameFps) & 1) == 0 ? a : b;
    }
}

public static class ShotSkins
{
    // every world has its own row
    public const int Worlds = 8;   // space, frost, verdant, ember, tide, storm, desert, spire (EnemyRoster.WorldKeys)
    public static readonly string[] WorldKeys = { "space", "frost", "verdant", "ember", "tide", "storm", "desert", "spire" };

    // What each world's painted shots atlas covers. An empty cell of a sheet is transparent -- never a skin -- so a kind outside its
    // world's list keeps the procedural shot. null: the whole sheet (Verdant's 16 cells; its sigC is the pod husk, not an orb).
    // Orb is the sigC pair, drawn OrbDrawScale x its size.
    static readonly EliteShots.Kind[][] Covers =
    {
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Shard, EliteShots.Kind.Shell, EliteShots.Kind.Orb },   // space: neon darts, Warden shell, Bile Mite shard, mine
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Shard, EliteShots.Kind.Orb },                          // frost: ice lance, hail, cryo urchin
        null,                                                                                                 // verdant
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Slag, EliteShots.Kind.Glob, EliteShots.Kind.Orb },    // ember: fire bolt, slag (+ the glob in the air), magma bomb
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Shard, EliteShots.Kind.Orb },                          // tide: water bolt, nautilus pearl, foam mine
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Orb },                                                  // storm: arc bolt, static ball
        new[] { EliteShots.Kind.Bolt, EliteShots.Kind.Shard, EliteShots.Kind.Orb },                          // desert: heat lance, glass shard, sand canister
        new EliteShots.Kind[0],                                                                               // spire: the procedural pointed shots in its cobalt cue (no painted shots atlas)
    };
    public const float OrbDrawScale = 1.15f;   // a painted orb is drawn 1.15 x its size (its hit radius .4 x size is unchanged)
    public static bool Covered(int world, EliteShots.Kind kind)
    {
        if (world < 0 || world >= Covers.Length) return false;
        var c = Covers[world];
        if (c == null) return kind != EliteShots.Kind.Orb && kind != EliteShots.Kind.Slab;
        return System.Array.IndexOf(c, kind) >= 0;
    }
    // The worlds whose shots atlas paints its landed pool (cells 8 / 9): Verdant's own, Ember's kiln pool, Tide's tide pool,
    // Storm's static cloud (the Anvil Cloud's landed glob) and Desert's quicksand. The pool's hit radius is unchanged.
    public static readonly bool[] PoolWorlds = { false, false, true, true, true, true, true, false };
    static bool CoversPool(int world) => world >= 0 && world < PoolWorlds.Length && PoolWorlds[world];

    static readonly ShotSkin[] procedural = new ShotSkin[Worlds * 16];
    static readonly ShotSkin[] themed = new ShotSkin[Worlds * 16];
    static readonly bool[] enabled = new bool[Worlds];
    // tests: skins that replace whatever the table says for (world, kind)
    static readonly ShotSkin[] overrides = new ShotSkin[Worlds * 16];

    // The worlds whose shots atlas is delivered and approved: themed from the first frame of a real run (Verdant). A runtime-only hook, so
    // edit-mode tests keep the procedural default until they call Enable themselves.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EnableDeliveredWorlds() { for (int w = 0; w < Worlds; w++) Enable(w); }   // every world's set is delivered

    public static bool Enabled(int world) => world >= 0 && world < Worlds && enabled[world];

    // A phase's wiring commit calls this once the world's art is in Resources/Attacks/<World>/.
    public static void Enable(int world, bool on = true)
    {
        if (world < 0 || world >= Worlds) return;
        enabled[world] = on;
    }

    // THE WORLD'S PAINTED SHOT CELLS, READ IN ITS CALM START (ArtWarm.Begin): one kind a frame. Their outlines are built when a shot of
    // that size first fires; the pixels they are built from come back from the GPU, which must never happen in a fight (ShotOutline).
    // Queued again on every entry to the world (`visit`): a step whose pixels are still kept costs a dictionary look-up.
    static int warmVisit;
    public static void QueueWarm(int world)
    {
        if (world < 0 || world >= Worlds || !enabled[world]) return;
        int visit = ++warmVisit;
        for (int k = 0; k < 16; k++)
        {
            var kind = (EliteShots.Kind)k;
            if (!System.Enum.IsDefined(typeof(EliteShots.Kind), kind) || !Covered(world, kind)) continue;
            FirstUseWarm.Add("shot:pixels:" + world + ":" + k + ":" + visit, () => WarmPixels(world, kind));
        }
        // the cells no kind's skin holds: a landed glob's pool (two frames) and the world's painted slab (the Desert's boulder)
        if (CoversPool(world)) FirstUseWarm.Add("shot:pixels:" + world + ":pool:" + visit, () => WarmPoolPixels(world));
        FirstUseWarm.Add("shot:pixels:" + world + ":slab:" + visit, () => WarmSlabPixels(world));
    }

    public static bool WarmPoolPixels(int world)
    {
        Sprite b;
        var a = PoolSprite(world, out b);
        bool ok = ShotOutline.WarmPixels(a);
        if (b != null && b != a) ok &= ShotOutline.WarmPixels(b);
        return ok;
    }

    public static bool WarmSlabPixels(int world)
    {
        var s = Slab(world);
        return s != null && ShotOutline.WarmPixels(s.a);
    }

    // True when the skin is painted and its cells' pixels are at hand.
    public static bool WarmPixels(int world, EliteShots.Kind kind)
    {
        var s = For(world, kind);
        if (s == null || s.procedural) return false;
        bool ok = ShotOutline.WarmPixels(s.a);
        if (s.TwoFrames) ok &= ShotOutline.WarmPixels(s.b);
        return ok;
    }

    public static int WorldOf(EliteDef d)
    {
        if (d == null) return 0;
        return Mathf.Clamp(d.WorldIndex, 0, Worlds - 1);
    }

    public static ShotSkin For(EliteDef d, EliteShots.Kind kind) => For(WorldOf(d), kind);

    // Never null. The procedural skin unless the world is enabled and its art covers `kind`.
    public static ShotSkin For(int world, EliteShots.Kind kind)
    {
        world = Mathf.Clamp(world, 0, Worlds - 1);
        int k = (int)kind;
        var o = overrides[(world) * 16 + (k)];
        if (o != null) return o;
        if (enabled[world])
        {
            var t = themed[(world) * 16 + (k)];
            // (runtime-made sprites can be unloaded with a scene: a stale skin is built again)
            if (t == null || t.a == null || t.b == null)
            {
                // (a kind the art does not cover is not cached: the procedural skin answers, and art that arrives later is found)
                t = BuildThemed(world, kind);
                if (t == null) return Procedural(world, kind);
                themed[(world) * 16 + (k)] = t;
            }
            return t;
        }
        return Procedural(world, kind);
    }

    // Today's shot for (world, kind): the EliteFxArt drawing, one frame, drawn at its nominal size.
    public static ShotSkin Procedural(int world, EliteShots.Kind kind)
    {
        world = Mathf.Clamp(world, 0, Worlds - 1);
        int k = (int)kind;
        var s = procedural[(world) * 16 + (k)];
        if (s == null) s = procedural[(world) * 16 + (k)] = new ShotSkin { world = world, kind = kind, drawScale = 1f, procedural = true };
        // EliteFxArt rebuilds a sprite the editor or a scene change unloaded; the skin follows it
        if (s.a == null || s.b == null) s.a = s.b = FallbackSprite(kind);
        return s;
    }

    // A world's slab (EliteFxArt.SlabFor): per world over all seven (For / Procedural clamp to this class's five slots, which put the
    // Desert on Tide's): Frost's ice chunk, the Desert's sandstone boulder. EliteShot.Launch uses it for a procedural slab skin.
    static readonly ShotSkin[] slabSkins = new ShotSkin[8];
    public const string BoulderFile = "boulder";
    public static ShotSkin Slab(int world)
    {
        int w = Mathf.Clamp(world, 0, slabSkins.Length - 1);
        var s = slabSkins[w];
        if (s == null) s = slabSkins[w] = new ShotSkin { world = w, kind = EliteShots.Kind.Slab, drawScale = 1f, procedural = true };
        if (s.a == null || s.b == null || s.a.texture == null)
        {
            // the Desert's painted sandstone boulder (desert_attack_boulder.png), drawn 1.15 x its size; else the rock art
            var painted = AttackArt.Cell(w, BoulderFile, 0, 0);
            s.a = s.b = painted != null ? painted : EliteFxArt.SlabFor(w);
            s.drawScale = painted != null ? OrbDrawScale : 1f;
        }
        return s;
    }

    // The EliteFxArt drawing a kind has always used (a landed glob swaps to Pool in EliteShot.Land).
    public static Sprite FallbackSprite(EliteShots.Kind kind)
    {
        switch (kind)
        {
            case EliteShots.Kind.Shard: return EliteFxArt.Shard;
            case EliteShots.Kind.Slag: return EliteFxArt.Slag;
            case EliteShots.Kind.Shell: return EliteFxArt.Shell;
            case EliteShots.Kind.Glob: return EliteFxArt.Slag;
            case EliteShots.Kind.Slab: return EliteFxArt.Slab;
            case EliteShots.Kind.Orb: return EliteFxArt.Orb;
            default: return EliteFxArt.Bolt;
        }
    }

    // The sprite a landed pool wears: the world's pool cell when themed, else today's puddle.
    public static Sprite PoolSprite(int world, out Sprite b)
    {
        world = Mathf.Clamp(world, 0, Worlds - 1);
        b = null;
        if (enabled[world] && CoversPool(world))
        {
            var art = AttackArt.ShotCell(world, AttackArt.ShotCellName.PoolA);
            if (art != null)
            {
                b = AttackArt.ShotCell(world, AttackArt.ShotCellName.PoolB);
                return art;
            }
        }
        return EliteFxArt.Pool;
    }

    // Themed skin from the world's shots atlas (AttackArt.ShotCell), or null when its art does not cover the kind.
    static ShotSkin BuildThemed(int world, EliteShots.Kind kind)
    {
        if (!Covered(world, kind)) return null;
        AttackArt.ShotCellName a, b;
        float scale = AttackArt.ThemedDrawScale;
        switch (kind)
        {
            case EliteShots.Kind.Bolt: a = AttackArt.ShotCellName.BoltA; b = AttackArt.ShotCellName.BoltB; break;
            case EliteShots.Kind.Shard: a = AttackArt.ShotCellName.ShardA; b = AttackArt.ShotCellName.ShardB; break;
            case EliteShots.Kind.Shell: a = AttackArt.ShotCellName.ShellA; b = AttackArt.ShotCellName.ShellB; break;
            case EliteShots.Kind.Slag: a = AttackArt.ShotCellName.SlagA; b = AttackArt.ShotCellName.SlagB; break;
            case EliteShots.Kind.Glob: a = AttackArt.ShotCellName.SlagA; b = AttackArt.ShotCellName.SlagB; break;   // (the glob in the air; the landed pool is PoolSprite)
            case EliteShots.Kind.Orb: a = AttackArt.ShotCellName.SigCA; b = AttackArt.ShotCellName.SigCB; scale = OrbDrawScale; break;
            default: return null;   // slabs are the world's own rock / ice (Slab)
        }
        // a missing atlas or cell is null, never an exception: the caller then draws the procedural skin
        var sa = AttackArt.ShotCell(world, a);
        if (sa == null || sa.texture == null) return null;
        var sb = AttackArt.ShotCell(world, b);
        if (sb == null || sb.texture == null) sb = sa;   // (Unity's null check, not ??: a destroyed sprite is not a C# null)
        return new ShotSkin { world = world, kind = kind, a = sa, b = sb, drawScale = scale, procedural = false };
    }

    // ---- tests -----------------------------------------------------------------

    public static void Override(int world, EliteShots.Kind kind, ShotSkin skin) { overrides[Mathf.Clamp(world, 0, Worlds - 1) * 16 + (int)kind] = skin; }

    public static void ResetForTests()
    {
        for (int w = 0; w < Worlds; w++)
        {
            enabled[w] = false;
            for (int k = 0; k < 16; k++) { overrides[(w) * 16 + (k)] = null; themed[(w) * 16 + (k)] = null; }
        }
        for (int i = 0; i < slabSkins.Length; i++) slabSkins[i] = null;
    }
}
