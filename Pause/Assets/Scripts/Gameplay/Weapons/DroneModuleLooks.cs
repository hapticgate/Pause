using UnityEngine;

// MODULES CHANGE HOW A DRONE LOOKS (user, 2026-12-20: "if mods change attack, the look of drones can change and it can be sensible").
// When something changes what a drone's shots DO, a small thin pixel detail appears ON the drone and says so, readable at phone size:
//
//   FROST     an icy rim (a crystal on each flank) and a frost-blue core spark
//   BURN      two small flame vents at the rear (a 2-frame flicker) and an ember core spark
//   GRAVITY   (no part: a ring round the drone read as a halo, user "why does all the drones have a halo"; the Gravity drone has its own art)
//   ECHO      a faint ghost afterimage trail: two pale-violet copies of the drone's own drawing, trailing behind it
//   PIERCE    a long white needle barrel: it grows with the level
//   TWIN      a second barrel: two short gold barrels flanking the nose
//   SPLIT     a forked tip: two lime prongs splaying off the nose
//   CRIT      a gold glint (a four-point star that twinkles) on the upper shoulder
//   ARC       a blue-white lightning fleck that blinks on the lower right
//   RICOCHET  a teal bounce fleck (a V) on the upper left
//
// WHERE THE LOOK COMES FROM (MaskOf): the per-drone shot atoms (TWIN, PIERCE, SPLIT, RICOCHET, ARC), and with dust level-ups on the
// drone's own type (FROST ROUNDS, BURN, GRAVITY, ECHO, CRIT / DEADEYE and the fusions that carry one: GLACIER, NAPALM, CHRONO, STORM, RAILGUN,
// BUZZSAW, CLUSTER). It reads what is flying, so it always agrees with what the drone does, and a module that goes away takes its look with it.
//
// STACKING: a drone with several shows the first MaxShown of them in Priority order (the effects that change the whole shot first: GRAVITY,
// FROST, BURN, ECHO, then the barrel shapes, then the flecks), each in its OWN place round the drone, and only one core spark (the highest
// priority's). Nothing covers the body but the 2-3 px core spark; there are no outlines or borders and no pink (every colour is cold or warm
// but never magenta), thin low-glow pixel parts at most Alpha opaque.
//
// DONE LIKE THE MARKS (DroneUpgradeMarks): placed in WORLD space every LateUpdate, after the drones, rotated with the drone's aim, sized off the
// drawn drone (never under MinUnits), dimmed round the back of the flow, hidden for a knocked-out / folded drone. Every sprite is built once
// (Prewarm), every renderer pooled per drone: a frame allocates nothing.
[System.Flags]
public enum ModuleLook
{
    None = 0,
    Gravity = 1, Frost = 2, Burn = 4, Echo = 8, Pierce = 16, Twin = 32, Split = 64, Crit = 128, Arc = 256, Ricochet = 512,
}

[DefaultExecutionOrder(501)]
public sealed class DroneModuleLooks : MonoBehaviour
{
    public const int MaxShown = 4;                    // modules drawn at once on one drone (priority order)
    public const float MinUnits = .27f;               // a drone is never treated as smaller than this (world units)
    public const float Alpha = .92f;
    public const float MinNeedle = .035f;             // the needle is one opaque pixel column: never thinner than this on screen (world units)
    public const string HolderName = "~DroneModuleLooks";

    // Stacking priority, first wins.
    public static readonly ModuleLook[] Priority =
    {
        ModuleLook.Gravity, ModuleLook.Frost, ModuleLook.Burn, ModuleLook.Echo, ModuleLook.Pierce,
        ModuleLook.Twin, ModuleLook.Split, ModuleLook.Crit, ModuleLook.Arc, ModuleLook.Ricochet,
    };

    // ---- what a drone carries ----

    // The modules drone `slot` is shooting with now.
    public static ModuleLook MaskOf(int slot)
    {
        var m = ModuleLook.None;
        if (slot < 0) return m;
        if (RunLevel.Active)
        {
            // A PART IS DRAWN ONLY FOR A MODULE THAT ACTS ON THIS DRONE (the one table, ModuleFit.For: a level there is a module in a socket that
            // changes what the drone does). The parts used to follow the shot atoms, which were written for any drone: a Pinball wore TWIN's
            // second barrel while firing nothing extra.
            var fit = ModuleFit.For(slot);
            // (a shot atom is only ever written for a gun, DroneBuild.Apply: one that is set acts too)
            if (fit.twin > 0 || ShotAtoms.Level(slot, ShotAtom.Twin) > 0) m |= ModuleLook.Twin;
            if (fit.pierce > 0 || ShotAtoms.Level(slot, ShotAtom.Pierce) > 0) m |= ModuleLook.Pierce;
            if (fit.split > 0 || ShotAtoms.Level(slot, ShotAtom.Split) > 0) m |= ModuleLook.Split;
            if (fit.ricochet > 0 || ShotAtoms.Level(slot, ShotAtom.Ricochet) > 0) m |= ModuleLook.Ricochet;
            if (fit.arc > 0 || ShotAtoms.Level(slot, ShotAtom.Arc) > 0) m |= ModuleLook.Arc;
        }
        else
        {
            if (ShotAtoms.Level(slot, ShotAtom.Twin) > 0) m |= ModuleLook.Twin;
            if (ShotAtoms.Level(slot, ShotAtom.Pierce) > 0) m |= ModuleLook.Pierce;
            if (ShotAtoms.Level(slot, ShotAtom.Split) > 0) m |= ModuleLook.Split;
            if (ShotAtoms.Level(slot, ShotAtom.Ricochet) > 0) m |= ModuleLook.Ricochet;
            if (ShotAtoms.Level(slot, ShotAtom.Arc) > 0) m |= ModuleLook.Arc;
        }
        if (!RunLevel.Active) return m;
        // the wave-2 types only change the shot while wave 2 is on (FloatieBattery.Fire's Wave2Mods): never advertise an effect that is not there.
        // (BUZZSAW HALO never shows its RICOCHET: its body is out of formation, so no drone of it is drawn.)
        if (DroneWave2.Active) switch (DroneBuild.ActiveType(slot))
        {
            case DroneType.FrostRounds: m |= ModuleLook.Frost; break;
            case DroneType.Burn: m |= ModuleLook.Burn; break;
            case DroneType.Gravity: m |= ModuleLook.Gravity; break;
            case DroneType.StormFront: m |= ModuleLook.Arc; break;
            case DroneType.Railgun: m |= ModuleLook.Pierce; break;
            case DroneType.ClusterSwarm: m |= ModuleLook.Split; break;
        }
        if (DroneWave2.Active && DroneBuild.HoldsModule(slot, DroneType.Echo) && ModuleFit.ActsOn(slot, DroneType.Echo)) m |= ModuleLook.Echo;   // (ECHO is a module on the drone now)
        if (DroneBuild.CritChance(slot) > 0f && ModuleFit.ActsOn(slot, DroneType.Crit)) m |= ModuleLook.Crit;
        return m;
    }

    // The level of `module` on drone `slot` (1 when it is there and has no level of its own).
    public static int LevelOf(int slot, ModuleLook module)
    {
        // a module a FUSION carries (RAILGUN's Pierce, STORM CROWN's Arc ...) keeps the level it had at the fusion (DroneBuild.PartBLevel):
        // the fused slot's own atom is cleared
        int fused = RunLevel.Active && DroneTypes.IsCombo(DroneBuild.TypeOf(slot)) ? DroneBuild.PartBLevel(slot) : 0;
        switch (module)
        {
            // (the level of the module in the socket: a gun's is its shot atom, any other drone's is read from the build)
            case ModuleLook.Twin: return Mathf.Max(1, AtomOrModule(slot, ShotAtom.Twin, DroneType.Twin));
            case ModuleLook.Pierce: return Mathf.Max(1, AtomOrModule(slot, ShotAtom.Pierce, DroneType.Pierce), fused);
            case ModuleLook.Split: return Mathf.Max(1, AtomOrModule(slot, ShotAtom.Split, DroneType.Split), fused);
            case ModuleLook.Ricochet: return Mathf.Max(1, AtomOrModule(slot, ShotAtom.Ricochet, DroneType.Ricochet), fused);
            case ModuleLook.Arc: return Mathf.Max(1, AtomOrModule(slot, ShotAtom.Arc, DroneType.Arc), fused);
        }
        if (RunLevel.Active)
        {
            // a module's part grows with the module's own level on this drone
            if (module == ModuleLook.Crit) return Mathf.Max(Mathf.Max(1, DroneBuild.ModuleLevelOn(slot, DroneType.Crit)), fused);
            if (module == ModuleLook.Echo) return Mathf.Max(1, DroneBuild.ModuleLevelOn(slot, DroneType.Echo));
        }
        if (fused > 0) return fused;
        return RunLevel.Active ? Mathf.Max(1, DroneBuild.LevelOf(slot)) : 1;
    }

    static int AtomOrModule(int slot, ShotAtom atom, DroneType module)
    {
        return Mathf.Max(ShotAtoms.Level(slot, atom), RunLevel.Active ? DroneBuild.ModuleLevelOn(slot, module) : 0);
    }

    // The Crit glint's opacity at twinkle phase 0..1 (never past Alpha).
    public static float GlintAlpha(float twinkle) { return Mathf.Lerp(.55f, Alpha, Mathf.Clamp01(twinkle)); }

    // The part of `mask` that is drawn: the first MaxShown modules in Priority order.
    public static ModuleLook Visible(ModuleLook mask)
    {
        var v = ModuleLook.None;
        int n = 0;
        for (int i = 0; i < Priority.Length && n < MaxShown; i++)
            if ((mask & Priority[i]) != 0) { v |= Priority[i]; n++; }
        return v;
    }

    // 0.85 (level 1) .. 1.25 (level 5 and up): how big a module's part is drawn.
    public static float Strength(int level) { return Mathf.Lerp(.85f, 1.25f, Mathf.Clamp01((level - 1) / 4f)); }

    // ---- the parts (positions and sizes in x the drone's drawn size; +y is the nose) ----

    enum Art { FrostRim, FrostCore, BurnVentA, BurnVentB, BurnCore, Needle, Barrel, Prong, Glint, Zig, Bounce, Ring, Ghost }

    struct PartDef
    {
        public ModuleLook module;
        public Art art;
        public float x, y, w, h, rot;
        public bool core;       // only the highest-priority visible core is drawn
        public bool grows;     // the needle: its length follows the level
        public bool flip;       // drawn mirrored (the right-hand twin of a one-sided sprite)
        public int order;       // sorting relative to the drone's body
    }

    static PartDef[] defs = BuildDefs();   // (the generated-art layout, GenDefs, replaces it in Prewarm when the sprites are in Resources)
    public static int PartCount { get { return defs.Length; } }

    static PartDef D(ModuleLook m, Art a, float x, float y, float w, float h, float rot = 0f, int order = 1, bool core = false, bool grows = false, bool flip = false)
    {
        return new PartDef { module = m, art = a, x = x, y = y, w = w, h = h, rot = rot, order = order, core = core, grows = grows, flip = flip };
    }

    static PartDef[] BuildDefs()
    {
        return new[]
        {
            D(ModuleLook.Frost,   Art.FrostRim, -.52f, .02f, .17f, .27f),
            D(ModuleLook.Frost,   Art.FrostRim, .52f,  .02f, .17f, .27f),
            D(ModuleLook.Frost,   Art.FrostCore, 0f,   0f,   .15f, .15f, 0f, 2, core: true),
            D(ModuleLook.Burn,    Art.BurnVentA, -.24f, -.42f, .17f, .23f),
            D(ModuleLook.Burn,    Art.BurnVentB, .24f,  -.42f, .17f, .23f),
            D(ModuleLook.Burn,    Art.BurnCore, 0f,    0f,   .15f, .15f, 0f, 2, core: true),
            D(ModuleLook.Echo,    Art.Ghost,    0f,    -.30f, 1f,   1f,  0f, -4),
            D(ModuleLook.Echo,    Art.Ghost,    0f,    -.58f, 1f,   1f,  0f, -5),
            D(ModuleLook.Pierce,  Art.Needle,   0f,    .45f, .07f, .5f, 0f, 1, false, true),
            D(ModuleLook.Twin,    Art.Barrel,   -.17f, .56f, .1f,  .3f),
            D(ModuleLook.Twin,    Art.Barrel,   .17f,  .56f, .1f,  .3f),
            D(ModuleLook.Split,   Art.Prong,    -.28f, .53f, .1f,  .3f,  28f),
            D(ModuleLook.Split,   Art.Prong,    .28f,  .53f, .1f,  .3f,  -28f),
            D(ModuleLook.Crit,    Art.Glint,    -.42f, .44f, .22f, .22f),
            D(ModuleLook.Arc,     Art.Zig,      .42f,  -.30f, .17f, .26f),
            D(ModuleLook.Ricochet, Art.Bounce,  -.50f, .30f, .23f, .14f),
        };
    }

    // The layout for the GENERATED parts (64 px sprites: each a small mounted module, bigger than the code-drawn flecks, one sprite per module).
    static PartDef[] GenDefs()
    {
        return new[]
        {
            D(ModuleLook.Frost,   Art.FrostRim,  -.56f, .06f,  .38f, .38f, 12f),
            D(ModuleLook.Frost,   Art.FrostRim,  .56f,  .06f,  .38f, .38f, -12f, 1, false, false, true),
            D(ModuleLook.Burn,    Art.BurnVentA, -.26f, -.50f, .36f, .36f),
            D(ModuleLook.Burn,    Art.BurnVentB, .26f,  -.50f, .36f, .36f),
            D(ModuleLook.Echo,    Art.Ghost,     0f,    -.30f, 1f,   1f,  0f, -4),
            D(ModuleLook.Echo,    Art.Ghost,     0f,    -.58f, 1f,   1f,  0f, -5),
            D(ModuleLook.Pierce,  Art.Needle,    0f,    .6f,   .5f,  .5f,  0f, 1, false, true),
            D(ModuleLook.Twin,    Art.Barrel,    0f,    .62f,  .46f, .46f, 55f),
            D(ModuleLook.Split,   Art.Prong,     0f,    .62f,  .4f,  .4f),
            D(ModuleLook.Crit,    Art.Glint,     -.46f, .46f,  .36f, .36f),
            D(ModuleLook.Arc,     Art.Zig,       .5f,   -.28f, .34f, .34f),
            D(ModuleLook.Ricochet, Art.Bounce,   -.55f, .30f,  .28f, .28f),
        };
    }

    // ---- art: tiny pixel maps, built once (point filtered, colours baked) ----
    // a main, b light, c dark, d accent, w white

    static readonly string[] FrostRimMap = { ".b.", "bab", "bab", "cac", ".c." };
    static readonly string[] PlusMap = { ".b.", "bab", ".b." };
    static readonly string[] VentAMap = { "ccc", "bab", ".a.", ".d." };
    static readonly string[] VentBMap = { "ccc", ".b.", "aba", ".a." };
    static readonly string[] NeedleMap = { "b", "b", "a", "a", "a", "a", "c" };
    static readonly string[] BarrelMap = { "cbc", "cac", "cac", "cac", "cac" };
    static readonly string[] GlintMap = { "..b..", "..a..", "bawab", "..a..", "..b.." };
    static readonly string[] ZigMap = { "..b", ".ba", "ba.", ".ba", "ba." };
    static readonly string[] BounceMap = { "b...b", ".a.a.", "..a.." };

    static readonly Color FrostA = Hex(0x8CE6FF), FrostB = Hex(0xD8F6FF), FrostC = Hex(0x4C9CD8);
    static readonly Color BurnA = Hex(0xFF8A2A), BurnB = Hex(0xFFD060), BurnC = Hex(0x5A3A2A), BurnD = Hex(0xFF5A1A);
    static readonly Color NeedleA = Hex(0xE8F8FF), NeedleB = Color.white, NeedleC = Hex(0x9CC8E0);
    static readonly Color TwinA = Hex(0xFFC21A), TwinB = Hex(0xFFF0A0), TwinC = Hex(0xA87A10);
    static readonly Color SplitA = Hex(0x9BE832), SplitB = Hex(0xE8FF9A), SplitC = Hex(0x5E9A1C);
    static readonly Color GlintA = Hex(0xFFD23A), GlintB = Hex(0xFFE98A);
    static readonly Color ArcA = Hex(0x9CC0FF), ArcB = Color.white;
    static readonly Color BounceA = Hex(0x2FD9B8), BounceB = Hex(0xC8FFF0);
    static readonly Color RingA = Hex(0x4A2C9C), RingB = Hex(0x8A6CE8);
    public static readonly Color EchoTint = Hex(0xD2C4FF);

    // the parts' base colours, by module (what a test or a designer reads)
    public static Color ColourOf(ModuleLook m)
    {
        switch (m)
        {
            case ModuleLook.Gravity: return RingA;
            case ModuleLook.Frost: return FrostA;
            case ModuleLook.Burn: return BurnA;
            case ModuleLook.Echo: return EchoTint;
            case ModuleLook.Pierce: return NeedleA;
            case ModuleLook.Twin: return TwinA;
            case ModuleLook.Split: return SplitA;
            case ModuleLook.Crit: return GlintA;
            case ModuleLook.Arc: return ArcA;
            case ModuleLook.Ricochet: return BounceA;
        }
        return Color.white;
    }

    static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }

    static Sprite[] sprites;

    public static Sprite SpriteOf(int art) { Prewarm(); return sprites[art]; }

    // ONE TEXTURE for every code-drawn part (the sprites are rects of it), so all the module looks batch into a single draw.
    static Texture2D atlas;
    static readonly System.Collections.Generic.List<Pending> pending = new System.Collections.Generic.List<Pending>();
    struct Pending { public Art art; public string name; public Color32[] px; public int w, h; }

    public static void Prewarm()
    {
        if (sprites != null) return;
        sprites = new Sprite[13];
        pending.Clear();
        Queue(Art.FrostRim, FrostRimMap, "frost_rim", FrostA, FrostB, FrostC, FrostA);
        Queue(Art.FrostCore, PlusMap, "frost_core", FrostA, FrostB, FrostC, FrostA);
        Queue(Art.BurnVentA, VentAMap, "burn_vent_a", BurnA, BurnB, BurnC, BurnD);
        Queue(Art.BurnVentB, VentBMap, "burn_vent_b", BurnA, BurnB, BurnC, BurnD);
        Queue(Art.BurnCore, PlusMap, "burn_core", BurnD, BurnB, BurnC, BurnA);
        Queue(Art.Needle, NeedleMap, "pierce_needle", NeedleA, NeedleB, NeedleC, NeedleA);
        Queue(Art.Barrel, BarrelMap, "twin_barrel", TwinA, TwinB, TwinC, TwinA);
        Queue(Art.Prong, BarrelMap, "split_prong", SplitA, SplitB, SplitC, SplitA);
        Queue(Art.Glint, GlintMap, "crit_glint", GlintA, GlintB, GlintA, Color.white);
        Queue(Art.Zig, ZigMap, "arc_fleck", ArcA, ArcB, ArcA, ArcB);
        Queue(Art.Bounce, BounceMap, "ricochet_fleck", BounceA, BounceB, BounceA, BounceA);
        QueueRing();
        // pack them in one row, a transparent pixel between two
        int W = 1, H = 1;
        foreach (var q in pending) { W += q.w + 1; H = Mathf.Max(H, q.h + 2); }
        var all = new Color32[W * H];
        atlas = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "drone_module_looks" };
        atlas.hideFlags = HideFlags.HideAndDontSave;
        int x0 = 1;
        var rects = new Rect[pending.Count];
        for (int n = 0; n < pending.Count; n++)
        {
            var q = pending[n];
            for (int y = 0; y < q.h; y++) for (int x = 0; x < q.w; x++) all[(y + 1) * W + x0 + x] = q.px[y * q.w + x];
            rects[n] = new Rect(x0, 1, q.w, q.h);
            x0 += q.w + 1;
        }
        atlas.SetPixels32(all);
        atlas.Apply(false, false);   // (kept readable: it is tiny, and the tests read the drawings)
        for (int n = 0; n < pending.Count; n++)
        {
            var sp = Sprite.Create(atlas, rects[n], new Vector2(.5f, .5f), 16f, 0, SpriteMeshType.FullRect);
            sp.name = pending[n].name;
            sp.hideFlags = HideFlags.HideAndDontSave;
            sprites[(int)pending[n].art] = sp;
        }
        pending.Clear();
        sprites[(int)Art.Ghost] = null;   // (the drone's own drawing)
        LoadGenerated();
    }

    // GENERATED ART (Retro Diffusion / PixelLab, Assets/Art/Resources/ModuleParts/<name>.png, 64 px) replaces the code-drawn parts when it is all there:
    // the pieces are packed into ONE texture here (so every module look batches into one draw) and the layout switches to GenDefs. With a piece
    // missing, the code-drawn fallback above stays.
    public const string ResourceRoot = "ModuleParts/";
    public static bool Generated { get; private set; }
    public static int GeneratedParts { get; private set; }   // how many sprites came from generated art
    static Sprite[][] frames;                                 // [art] -> its animation frames (null: one still sprite)

    static readonly string[][] GenNames =
    {
        new[] { "frost" },                                    // FrostRim
        null,                                                 // FrostCore (code-drawn only)
        new[] { "burn_0", "burn_1", "burn_2", "burn_1" },     // BurnVentA
        new[] { "burn_0", "burn_1", "burn_2", "burn_1" },     // BurnVentB
        null,                                                 // BurnCore
        new[] { "pierce" },                                   // Needle
        new[] { "twin" },                                     // Barrel
        new[] { "split" },                                    // Prong
        new[] { "crit_0", "crit_1", "crit_0", "crit_2" },     // Glint
        new[] { "arc_0", "arc_1", "arc_2", "arc_1" },         // Zig
        new[] { "ricochet" },                                 // Bounce
        new[] { "gravity" },                                  // Ring
        null,                                                 // Ghost
    };

    static void LoadGenerated()
    {
        Generated = false; GeneratedParts = 0;
        frames = new Sprite[13][];
        for (int i = 0; i < 13; i++) if (sprites[i] != null) frames[i] = new[] { sprites[i] };
        // the fallback burn vents flicker between their two drawings
        frames[(int)Art.BurnVentA] = new[] { sprites[(int)Art.BurnVentA], sprites[(int)Art.BurnVentB] };
        frames[(int)Art.BurnVentB] = frames[(int)Art.BurnVentA];
        // ONE prebuilt atlas texture (module_parts.png, sliced at import): no pixel is read or copied at runtime
        var made = new System.Collections.Generic.Dictionary<string, Sprite>();
        foreach (var sp in Resources.LoadAll<Sprite>(ResourceRoot + "module_parts")) made[sp.name] = sp;
        for (int i = 0; i < GenNames.Length; i++)
            if (GenNames[i] != null) foreach (var n in GenNames[i]) if (!made.ContainsKey(n)) return;   // a piece missing: the code-drawn parts stay
        for (int i = 0; i < GenNames.Length; i++)
        {
            if (GenNames[i] == null) continue;
            var list = new System.Collections.Generic.List<Sprite>();
            foreach (var n in GenNames[i]) list.Add(made[n]);
            frames[i] = list.ToArray();
            sprites[i] = list[0];
        }
        GeneratedParts = made.Count;
        Generated = true;
        defs = GenDefs();
        // (the code-drawn cores have no generated twin: the generated parts carry their own colour)
        sprites[(int)Art.FrostCore] = null; sprites[(int)Art.BurnCore] = null;
    }

    static void Queue(Art art, string[] map, string name, Color a, Color b, Color c, Color d)
    {
        int h = map.Length, w = 0;
        for (int r = 0; r < h; r++) w = Mathf.Max(w, map[r].Length);
        var px = new Color32[w * h];
        for (int r = 0; r < h; r++)
            for (int x = 0; x < map[r].Length; x++)
            {
                Color col;
                switch (map[r][x])
                {
                    case 'a': col = a; break;
                    case 'b': col = b; break;
                    case 'c': col = c; break;
                    case 'd': col = d; break;
                    case 'w': col = Color.white; break;
                    default: continue;
                }
                px[(h - 1 - r) * w + x] = col;
            }
        pending.Add(new Pending { art = art, name = name, px = px, w = w, h = h });
    }

    // A 24 px dashed ring, 2 px thick: 16 dashes of the dark indigo, the leading pixel of each lighter, so it reads on a black sky.
    static void QueueRing()
    {
        const int n = 24;
        var px = new Color32[n * n];
        float c = (n - 1) * .5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < 9.6f || r > 11.6f) continue;
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 360f;
                float u = Mathf.Repeat(ang, 22.5f);
                if (u > 14f) continue;                                   // the gap between two dashes
                px[y * n + x] = u < 4f ? (Color32)RingB : (Color32)RingA;
            }
        pending.Add(new Pending { art = Art.Ring, name = "gravity_ring", px = px, w = n, h = n });
    }

    // ---- the component ----

    sealed class Mark
    {
        public GameObject root;
        public SpriteRenderer[] parts;
        public bool shown;
        public ModuleLook visible = ModuleLook.None;
        // ECHO's trail: the drone's last poses (a short ring, filled every HistoryStep s), so the ghosts follow where it WAS
        public readonly Vector3[] histPos = new Vector3[HistoryLen];
        public readonly Quaternion[] histRot = new Quaternion[HistoryLen];
        public int head, filled;
        public float clock;
    }
    public const int HistoryLen = 8;
    public const float HistoryStep = .04f;     // s between two remembered poses: the ghosts trail by 3 and 6 of them (.12 s, .24 s)
    public const float GhostBehind = .14f;     // x the drone's size, down its own axis, on top of the lag (so a still drone still shows a trail)

    // THE LAND POP: when a module lands on a drone its chip (the pick card's own square art, no frame of ours) pops onto the drone:
    // it swells in past its size, holds, then shrinks away. One renderer per drone, built the first time a module lands on it.
    public const float PopIn = .16f, PopHold = .55f, PopOut = .25f, PopSize = .95f;   // seconds, then x the drone's size
    public const float PopSeconds = PopIn + PopHold + PopOut;
    sealed class Pop { public SpriteRenderer chip; public float start = -100f; public DroneType type; }
    readonly Pop[] pops = new Pop[DroneSquad.Capacity];
    FloatieBattery battery;
    GameObject holder;
    readonly Mark[] marks = new Mark[DroneSquad.Capacity];

    public static DroneModuleLooks Current { get; private set; }

    public static DroneModuleLooks Attach(FloatieBattery battery)
    {
        if (battery == null) return null;
        Prewarm();
        var m = battery.GetComponent<DroneModuleLooks>();
        if (m == null) m = battery.gameObject.AddComponent<DroneModuleLooks>();
        m.battery = battery;
        m.Prebuild();   // the flying drones' renderer pools now, at setup (not all ten slots: 17 parts each join the kill-cam walk)
        Current = m;
        return m;
    }

    void Prebuild()
    {
        // only the drones flying now (a later one is built the first time it carries a module, while the pick popup holds the world still)
        for (int i = 0; i < marks.Length && i < Mathf.Max(DroneSquad.Slots, battery.Count); i++) if (marks[i] == null) marks[i] = Build(i);
    }

    void OnEnable() { if (battery != null) Current = this; }
    void OnDisable() { Hide(); }
    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (holder == null) return;
        if (Application.isPlaying) Destroy(holder); else DestroyImmediate(holder);
    }

    // ---- tests ----
    public bool Shown(int slot) { return slot >= 0 && slot < marks.Length && marks[slot] != null && marks[slot].shown; }
    // The modules drawn on drone `slot` now (None while it is hidden).
    public ModuleLook VisibleOn(int slot) { return Shown(slot) ? marks[slot].visible : ModuleLook.None; }
    // How many parts of the drone are on screen.
    public int ActiveParts(int slot)
    {
        if (!Shown(slot)) return 0;
        int n = 0;
        foreach (var r in marks[slot].parts) if (r.gameObject.activeSelf) n++;
        return n;
    }
    // The renderers of a module's parts that are on (the test reads their sprite, colour, order and place).
    public int PartsOf(int slot, ModuleLook module, SpriteRenderer[] into)
    {
        int n = 0;
        if (!Shown(slot)) return 0;
        for (int i = 0; i < defs.Length; i++)
            if (defs[i].module == module && marks[slot].parts[i].gameObject.activeSelf && n < into.Length) into[n++] = marks[slot].parts[i];
        return n;
    }
    public bool PopActive(int slot) { return slot >= 0 && slot < pops.Length && pops[slot] != null && pops[slot].chip != null && pops[slot].chip.gameObject.activeSelf; }
    public DroneType PopType(int slot) { return slot >= 0 && slot < pops.Length && pops[slot] != null ? pops[slot].type : DroneType.None; }
    public SpriteRenderer PartAt(int slot, int index) { return Shown(slot) ? marks[slot].parts[index] : null; }
    public static ModuleLook ModuleOfPart(int index) { return defs[index].module; }

    void LateUpdate() { Step(Time.deltaTime); }

    // A module landed on drone `slot`: its chip pops onto it (a thin pixel chip, no outline). Unscaled time: the pick holds the world still.
    public void PopChip(int slot, DroneType module, float now)
    {
        if (slot < 0 || slot >= pops.Length || !DroneTypes.IsModule(module)) return;
        var chip = DroneTypes.Icon(module);
        if (chip == null) return;
        var p = pops[slot] ?? (pops[slot] = new Pop());
        if (p.chip == null)
        {
            if (holder == null) holder = new GameObject(HolderName);
            p.chip = new GameObject("Pop" + (slot + 1), typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            p.chip.transform.SetParent(holder.transform, false);
        }
        p.type = module; p.start = now; p.chip.sprite = chip;
        p.chip.gameObject.SetActive(true);
        StepPop(slot, now);
    }
    public static void PopOn(int slot, DroneType module)
    {
        var c = Current;
        if (c != null) c.PopChip(slot, module, Time.unscaledTime);
    }
    // The pop's scale at `age` seconds (0 = nothing): swells to 1.25 and settles to 1, holds, then shrinks away.
    public static float PopScale(float age)
    {
        if (age < 0f || age >= PopSeconds) return 0f;
        if (age < PopIn) return Mathf.Lerp(.2f, 1.25f, age / PopIn);
        if (age < PopIn + PopHold) return Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((age - PopIn) / .12f));
        return Mathf.Lerp(1f, 0f, (age - PopIn - PopHold) / PopOut);
    }
    void StepPop(int slot, float now)
    {
        var p = pops[slot];
        if (p == null || p.chip == null || !p.chip.gameObject.activeSelf) return;
        var sr = slot < battery.Count ? battery.DroneRenderer(slot) : null;
        float k = PopScale(now - p.start);
        if (k <= 0f || sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) { p.chip.gameObject.SetActive(false); return; }
        float size = Mathf.Max(DroneUpgradeMarks.DroneSize(sr), MinUnits);
        Vector3 at = sr.bounds.center; at.z = sr.transform.position.z;
        var b = p.chip.sprite.bounds.size;
        var tr = p.chip.transform;
        tr.position = at + new Vector3(0f, size * .15f, 0f);
        tr.rotation = Quaternion.identity;
        float s = PopSize * size * k / Mathf.Max(.0001f, Mathf.Max(b.x, b.y));
        tr.localScale = new Vector3(s, s, 1f);
        p.chip.color = new Color(1f, 1f, 1f, Alpha);
        p.chip.sortingOrder = sr.sortingOrder + 6;
    }

    void Hide()
    {
        for (int i = 0; i < pops.Length; i++) if (pops[i] != null && pops[i].chip != null) pops[i].chip.gameObject.SetActive(false);
        for (int i = 0; i < marks.Length; i++)
            if (marks[i] != null && marks[i].root != null) { marks[i].root.SetActive(false); marks[i].shown = false; }
    }

    // One frame (public: edit-mode tests step it).
    public void Step(float dt)
    {
        if (battery == null) { battery = GetComponent<FloatieBattery>(); if (battery == null) return; }
        bool gone = battery.CurrentHold == FloatieBattery.Hold.Dead || battery.CurrentHold == FloatieBattery.Hold.Transition;
        float popNow = Time.unscaledTime;
        for (int slot = 0; slot < marks.Length; slot++)
        {
            if (pops[slot] != null) StepPop(slot, popNow);
            var sr = slot < battery.Count ? battery.DroneRenderer(slot) : null;
            bool want = !gone && sr != null && sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite != null &&
                        DroneSquad.IsActive(slot) && !(slot == 0 && battery.MainDroneBusy) &&
                        !(DroneWave2.Active && DroneForms.OutOfFlow(slot));   // (a deployed sentry / orbiting blade: body hidden, so are its parts)
            ModuleLook vis = want ? Visible(MaskOf(slot)) : ModuleLook.None;
            if (!want || vis == ModuleLook.None)
            {
                if (marks[slot] != null && marks[slot].shown) { marks[slot].root.SetActive(false); marks[slot].shown = false; marks[slot].visible = ModuleLook.None; }
                continue;
            }
            if (marks[slot] == null) marks[slot] = Build(slot);
            Place(marks[slot], slot, sr, vis, dt);
        }
    }

    Mark Build(int slot)
    {
        if (holder == null) holder = new GameObject(HolderName);
        var m = new Mark { root = new GameObject("Drone" + (slot + 1)) };
        m.root.transform.SetParent(holder.transform, false);
        m.parts = new SpriteRenderer[defs.Length];
        for (int i = 0; i < defs.Length; i++)
        {
            var r = new GameObject("Part" + i + "_" + defs[i].module, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            r.transform.SetParent(m.root.transform, false);
            r.sprite = sprites[(int)defs[i].art];
            r.gameObject.SetActive(false);
            m.parts[i] = r;
        }
        m.root.SetActive(false);
        return m;
    }

    // Remembers the drone's pose every HistoryStep (a new / reappearing drone starts with its current pose everywhere: no trail yet).
    static void Remember(Mark m, SpriteRenderer sr, float dt, bool fresh)
    {
        Vector3 pos = sr.transform.position; Quaternion rot = sr.transform.rotation;
        if (fresh || m.filled == 0)
        {
            for (int i = 0; i < HistoryLen; i++) { m.histPos[i] = pos; m.histRot[i] = rot; }
            m.head = 0; m.filled = HistoryLen; m.clock = 0f;
            return;
        }
        m.clock += Mathf.Max(0f, dt);
        while (m.clock >= HistoryStep)
        {
            m.clock -= HistoryStep;
            m.head = (m.head + 1) % HistoryLen;
            m.histPos[m.head] = pos; m.histRot[m.head] = rot;
        }
    }

    void Place(Mark m, int slot, SpriteRenderer sr, ModuleLook vis, float dt)
    {
        bool fresh = !m.shown;
        if (!m.shown) { m.root.SetActive(true); m.shown = true; }
        Remember(m, sr, dt, fresh);
        m.visible = vis;
        float drawn = DroneUpgradeMarks.DroneSize(sr);
        float size = Mathf.Max(drawn, MinUnits);
        Vector3 centre = sr.bounds.center;
        centre.z = sr.transform.position.z;
        m.root.transform.SetPositionAndRotation(centre, sr.transform.rotation);
        float t = Time.time;
        // which core spark: the first visible core in priority order
        ModuleLook coreOwner = ModuleLook.None;
        for (int i = 0; i < Priority.Length && coreOwner == ModuleLook.None; i++)
            if ((vis & Priority[i]) != 0 && (Priority[i] == ModuleLook.Frost || Priority[i] == ModuleLook.Burn)) coreOwner = Priority[i];
        int ghost = 0;
        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var r = m.parts[i];
            bool on = (vis & d.module) != 0 && (!d.core || d.module == coreOwner);
            if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
            if (!on) continue;
            float k = Strength(LevelOf(slot, d.module));
            float alpha = Alpha;
            float w = d.w, h = d.h, y = d.y, rot = d.rot;
            Sprite sprite = sprites[(int)d.art];
            Color col = Color.white;
            switch (d.art)
            {
                case Art.Ghost:
                    // the drone's own drawing, pale violet, trailing behind it (the same rotation, the same scale)
                    sprite = sr.sprite;
                    col = EchoTint;
                    alpha = ghost == 0 ? .26f : .13f;
                    ghost++;
                    break;
                case Art.Ring:
                    rot = -(t * 18f + slot * 40f);
                    alpha = .85f;
                    break;
                case Art.Needle:
                    {
                        float lv = Mathf.Clamp01((LevelOf(slot, ModuleLook.Pierce) - 1) / 4f);
                        if (Generated) { w = h = Mathf.Lerp(.5f, .85f, lv); y = .38f + h * .5f; }   // (a square sprite: it grows both ways)
                        else { h = Mathf.Lerp(.34f, .72f, lv); y = .45f + h * .5f; }
                        break;
                    }
                case Art.BurnVentA: case Art.BurnVentB:
                    k = Strength(LevelOf(slot, ModuleLook.Burn));
                    break;
                case Art.Glint:
                    {
                        float tw = .5f + .5f * Mathf.Sin(t * 5f + slot * 1.7f);   // twinkles: a star that swells and shrinks
                        k *= Mathf.Lerp(.7f, 1.15f, tw);
                        alpha = GlintAlpha(tw);
                        break;
                    }
                case Art.Zig:
                    alpha = Mathf.Repeat(t * 3.1f + slot * .37f, 1f) < .7f ? Alpha : .25f;   // a flickering electric fleck
                    break;
                case Art.FrostCore: case Art.BurnCore:
                    alpha = .6f + .15f * Mathf.Sin(t * 4f + slot);
                    break;
            }
            // animated parts: the frame by time (a vent flickers, a glint twinkles, an arc crackles), offset per drone and side
            var fr = frames != null ? frames[(int)d.art] : null;
            if (fr != null && fr.Length > 1)
            {
                float rate = d.art == Art.Glint ? 6f : d.art == Art.Zig ? 11f : 9f;
                sprite = fr[((int)(t * rate) + slot + (d.x > 0f ? 1 : 0)) % fr.Length];
            }
            if (d.art != Art.Ghost && d.art != Art.Ring) { if (d.art == Art.Needle) { if (!Generated) w *= k; } else { w *= k; h *= k; } }
            if (d.art == Art.Needle && !Generated) w = Mathf.Max(w * size, MinNeedle) / size;
            var tr = r.transform;
            tr.localPosition = new Vector3(d.x * size, y * size, 0f);
            tr.localRotation = Quaternion.Euler(0f, 0f, rot);
            if (r.sprite != sprite) r.sprite = sprite;
            if (d.art == Art.Ghost)
            {
                // the drone's own drawing (its pivot may not be its middle), at where it WAS (3 / 6 remembered poses ago), a little further down its own axis
                int lag = ghost == 1 ? 3 : 6;
                int hi = (m.head - lag + HistoryLen * 2) % HistoryLen;
                Quaternion hr = m.histRot[hi];
                tr.localScale = new Vector3(sr.transform.lossyScale.x, sr.transform.lossyScale.y, 1f);
                tr.rotation = hr;
                Vector3 wp = m.histPos[hi] + hr * new Vector3(0f, -GhostBehind * size * ghost, 0f);
                wp.z = sr.transform.position.z;
                tr.position = wp;
            }
            else
            {
                var b = sprite.bounds.size;
                tr.localScale = new Vector3((d.flip ? -1f : 1f) * w * size / Mathf.Max(.0001f, b.x), h * size / Mathf.Max(.0001f, b.y), 1f);
            }
            r.color = new Color(col.r, col.g, col.b, alpha);
            r.sortingOrder = sr.sortingOrder + d.order;
        }
    }
}
