using UnityEngine;

// THE GROUND CANNONS of the altitude change's low pass (docs/altitude-change.md): every knob and the 18 cannon types.
//
// Distant cannons on the ground shoot UP at the ship. A shell starts tiny at the muzzle and GROWS as it climbs toward the
// camera (CannonShells.Scale); only its full-size, near end can hit (CannonShells.Lethal) -- the far, small part of the
// flight is harmless. The cannons are scenery: the ship never targets or shoots them; they are dodged.
//
// A CANNON is a base on its emplacement pad and a TURRET drawn apart from it. TRACKING types (a tank turret, a flak gun: the
// long-barrelled ones, CannonDef.Tracks) turn their barrel after the ship; FIXED types (mortars, tube batteries) never turn.
//
// THE TELEGRAPH is motion, in order:
//   AIM    (trackers, AimSeconds) the barrel SWINGS onto the ship: its aim point -- a laser dot in the ship's row -- chases the
//          ship at TrackSpeed, slower than any ship flies, so moving sideways always leaves it behind (CannonAim).
//   LOCK   (trackers, LockSeconds) the dot stops dead where it is and turns into a lock bracket, the muzzle glows: the shot
//          will go THERE -- where the ship was at the lock (or where the lagging dot had got to), never a lead.
//          (A fixed type CHARGES instead, ChargeSeconds: its glow builds, and it lobs at where the ship is as it fires.)
//   FIRE   the barrel kicks back, a MUZZLE FLASH at its tip, and from that instant a RETICLE in the play layer where each
//          shell will arrive -- a ring that closes onto the landing disc as the shell grows, the landing shadow filling in --
//          for the whole flight (1.0 s at the very least, MinFlight).
//
// 3 TYPES PER WORLD, each with its own shell and its own pattern (Pattern):
//   Heavy    one big shell on the ship.                       Dodge: step out of the one wide disc.
//   Flak     one shell that SPLITS half-way into a cluster.   Dodge: leave the cluster (its discs show from the launch).
//   Volley   three shells in a row, one after another.        Dodge: step past the end of the row.
//   Walk     shells walking across the lane toward the ship.  Dodge: step out ahead of (or behind) the walk.
//   Curtain  a row across the whole lane with ONE gap.        Dodge: fly to the gap.
//   Ring     a ring of shells around the ship.                Dodge: hold still in the middle.
//   Tracker  one shell whose reticle FOLLOWS, then locks.     Dodge: keep moving, step out after the lock.
public enum CannonPattern { Heavy, Flak, Volley, Walk, Curtain, Ring, Tracker }

public sealed class CannonDef
{
    public string world;        // "Frost" ...
    public int index;           // 1..3 (the art: Altitude/<world>_cannon_<index>, _shell_<index>)
    public string name;
    public CannonPattern pattern;
    public int shells;          // shells (fragments for Flak; the Curtain fills the lane)
    public float radius;        // a shell's hit radius at full size (world units)
    public float flight;        // seconds from the muzzle to arrival (first loop)
    public float stagger;       // seconds between shells (Volley, Walk)
    public float spread;        // spacing / cluster radius (world units)
    public GroundClass on;      // the ground it stands on in the world's story (a quay, a rooftop, a ledge, a ridge)
    public GroundClass alt;     // ... and where it may stand when a stretch of the loop has none of that (None: nowhere else)
    public GroundClass altNear; // ... but only right beside this ground (Verdant: a bunker in the jungle EDGE, by a clearing or the city)
    public Color glow;          // the reticle's and the flash's tint
    // A TRACKING type: its turret swings onto the ship, locks and fires at the locked point. The long guns track; the mortars
    // and tube batteries (rows, curtains, rings: patterns laid across the lane) are fixed.
    public bool Tracks => pattern == CannonPattern.Heavy || pattern == CannonPattern.Tracker || pattern == CannonPattern.Flak;
    public string Art => "Altitude/" + world.ToLowerInvariant() + "_cannon_" + index;
    public string BaseArt => Art + "_base";       // 128 x 128: the mount, no barrel
    public string TurretArt => Art + "_turret";   // 4 x 192: idle, aiming, locked, fire (recoil); drawn pointing up, pivot at the cell's centre; the long barrel overhangs the base
    public string PadArt => "Altitude/" + world.ToLowerInvariant() + "_pad";   // 192 x 192: the emplacement footprint, soft-edged, of the ground's own material
    public string AfloatPadArt => PadArt + "_afloat";   // ... and, where the world has one (Tide), the moored floating platform a cannon on water stands on
    public string ShellArt => "Altitude/" + world.ToLowerInvariant() + "_shell_" + index;
    public string FlashArt => "Altitude/" + world.ToLowerInvariant() + "_flash";
}

public static class GroundCannonTuning
{
    // ---- when they fire ----
    public const float FirstVolleySeconds = 1.6f;   // after the ship reaches low altitude
    public const float VolleyGapSeconds = 4.2f;     // from one volley's start to the next (five in a 21.6 s pass)
    public const float MinVolleyGapSeconds = 3.2f;  // ... however far the run has looped
    public const float EliteTurnSeconds = 2.4f;     // with an elite in the fight: after a volley has landed, the cannons wait at least this long (the elites' turn)
    public const float ChargeSeconds = .6f;         // a FIXED type's glow before the muzzle flash
    public const float AimSeconds = .9f;            // a TRACKER swings onto the ship for this long ...
    public const float LockSeconds = .35f;          // ... then holds its lock this long before it fires
    public const float IdleTrackSpeed = 1.2f;       // an idle tracker's aim point drifts after the ship (u/s): it looks alive, it never keeps up
    public const float TurretTurnRate = 200f;       // deg/s: the turret's own turn toward its aim point (the aim point's speed is the real cap)
    public const float MuzzleOffset = .66f;         // a tracker's muzzle tip, from the turret's pivot, in cannon widths along the barrel (84 px of a 128 px base)
    public const float FlashSeconds = .14f;
    public const float BreatherSeconds = .5f;       // after an elite's attack (or its last shot) before a cannon may charge

    // ---- the shell ----
    public const float StartScale = .12f;           // its drawn size at the muzzle, x its full size
    public const float GrowPower = 2.2f;            // size = Start + (1 - Start) * h^GrowPower: small for long, then it swells
    public const float FullSize = .9f;              // "full size": only from here to arrival can it hit
    public const float LingerSeconds = .07f;        // it can still hit this long after arrival (the impact frame)
    public const float BurstSeconds = .18f;         // then it bursts past the camera, harmless
    public const float MinFlight = 1f;              // no shell ever arrives sooner than this after its reticle shows
    public const float LoopFlightStep = .015f, MinFlightScale = .72f;   // later loops: flights x (1 - step x (factor - 1)), not under this
    public const float TrackLockShare = .55f;       // a Tracker's reticle follows until this share of the flight
    public const float TrackSpeed = 2f;             // ... at this speed (u/s): slower than any ship walks
    public const float FlakSplitShare = .5f;        // a Flak shell splits this far through its flight

    // ---- fairness: the budget every volley is checked against before it is fired (CannonShells.Budget) ----
    public const float ShipRadius = .28f;           // the pilot's circle (DodgeBot.ShipRadius, PatternSim.ShipRadius)
    public const float BudgetMargin = .1f;          // extra clearance the budget demands round every shell
    public const float BudgetSpeed = 3.2f;          // the walker the budget flies (u/s; the fairness test walks 3.5, DodgeBot 7)
    public const float BudgetReaction = .25f;       // it starts moving this long after the reticles show
    public const float CurtainGap = 1.5f;           // the gap a Curtain leaves (ship 0.56 + margins)
    public const int MaxShells = 14;

    // ---- on the ground ----
    // SCALE FROM THE WORLD, not from the ship: an emplacement is a ground object of the backdrop -- about house-sized or
    // smaller, never bigger than the buildings painted around it (StructureSize, measured on each world's tiles) -- and, like
    // every prop, it is drawn GroundScale x its size: small early in the dive, full size down low, shrinking on the climb.
    // It reads by its outline, its long barrel and its muzzle flash, not by being big; the SHELLS are what grows toward you.
    // Sizes are in px of the 896 px ground tile, measured on each world's tiles (the story variants where there is one):
    // the median "house-sized" painted structure, the largest of that kind (a small warehouse, a ruin, a rig), and the cannon's
    // base -- about one house, a small warehouse at most.
    //                                   Frost  Verdant  Ember  Tide  Storm  Desert
    static readonly float[] HousePx = {  27f,   42f,     60f,   50f,  77f,   50f };
    static readonly float[] LargePx = {  45f,   62f,     118f,  75f,  95f,   73f };
    static readonly float[] BasePx =  {  27f,   35f,     44f,   40f,  44f,   40f };   // ("smaller is better": one ordinary house; the user's sizes)
    static readonly string[] SizedWorlds = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    static int SizeIndex(string world) { return System.Array.IndexOf(SizedWorlds, world); }
    public const float TileGroundUnits = 7.3f;      // the 896 px ground tile's width in ground units (TileZoom .98 of a 7.44 u view)
    public const float PixelUnits = TileGroundUnits / 896f;
    public static float StructurePixels(string world) { int i = SizeIndex(world); return i >= 0 ? HousePx[i] : 0f; }
    public static float LargestPixels(string world) { int i = SizeIndex(world); return i >= 0 ? LargePx[i] : 0f; }
    public static float BasePixels(string world) { int i = SizeIndex(world); return i >= 0 ? BasePx[i] : 44f; }
    public static float StructureSize(string world) { return StructurePixels(world) * PixelUnits; }
    // A cannon's base, drawn width in ground units on `world` (x the ground scale down low): .22 (Frost) .. .36 (Ember, Storm).
    public static float SizeFor(string world) { return BasePixels(world) * PixelUnits; }
    public const float MaxSize = .37f;              // the largest base on any world (placement margins)
    public const float ShipWidth = .78f;            // the flown hull's width in play (shopingShips.ReferenceHullSize x ShipScale.Main)
    public const float MaxOfStructure = 1.05f, MinOfStructure = .5f;   // a base is between these shares of its world's median house-sized structure, and never over its largest
    public const float MinSpacing = 2f;             // ground units between any two cannons: a battery here, another there, never a clump
    public const float PadScale = 1.5f;             // its emplacement pad, x the cannon's width (the pad art is 192 px to the base's 128)
    public const float Core = .75f;                 // its footprint (GroundPlanner.HalfX) as a share of Size: the pad's solid part
    // GROUNDED: a contact shadow down-right of the base (the backdrops' light is upper-left), and the whole emplacement drawn
    // at the ground's own grade -- Dim x the variant's brightness (a night variant draws darker), never brighter than painted.
    public const float ShadowAlpha = .28f, ShadowOffset = .1f;
    public const float Dim = .82f, MinDim = .45f;
    public const float MaxDrawnLuminance = .66f;    // as drawn, a cannon stays under the backdrops' set-piece ceiling (WorldBackdropTest)
    public const int Pool = 6;                      // cannons alive at once at the very most (the ground crawls: one stays in view ~30 s)
    public const float FireFromY = .08f, FireToY = .88f;   // a cannon fires only between these shares of the view's upper half
    public const int Order = AltitudeVeil.Order - 7;       // the pad; shadow +1, base +2, turret +3, flash +4: on the ground, over every backdrop layer, under the ship's shadow and the veil
    public const int ReticleOrder = AltitudeVeil.Order + 1;
    public const int ShellFarOrder = AltitudeVeil.Order - 2, ShellNearOrder = 40;
    public const float ShellNearFrom = .4f;         // from this share of its flight a shell is drawn over the play layer

    static readonly Color Ice = new Color(.55f, .92f, 1f), Leaf = new Color(.62f, 1f, .42f), Fire = new Color(1f, .55f, .2f),
                          Sea = new Color(.3f, .95f, .85f), Neon = new Color(1f, .4f, .95f), Sand = new Color(1f, .82f, .4f);
    const GroundClass Land = GroundClass.Land, Water = GroundClass.Water, Clearing = GroundClass.Open | GroundClass.Built,
                      Deck = GroundClass.Built | GroundClass.Canopy,     // (Tide: its painted city, rooftops and breakwaters; v3 marks them C)
                      Dune = GroundClass.Water | GroundClass.Open | GroundClass.Built;   // (the Desert's mask: C is painted feature, never stood on)
    const GroundClass None = GroundClass.None;

    static CannonDef D(string world, int index, string name, CannonPattern p, int shells, float radius, float flight, float stagger, float spread, GroundClass on, GroundClass alt, Color glow)
    {
        return new CannonDef { world = world, index = index, name = name, pattern = p, shells = shells, radius = radius, flight = flight, stagger = stagger, spread = spread, on = on, alt = alt, glow = glow };
    }

    // The 18. Materials follow the world: ice, vines and seeds, fire, water, neon and lightning, sand and glass. WHERE each
    // stands follows the world's story: Frost on Port Halvard's quays and the headland (built or open ground, never the leads);
    // Verdant in the clearings, else an overgrown bunker in the jungle edge (never on a road, a rail or a bridge; never the river); Ember on the lava-rock crust (never the lava);
    // Tide on a rooftop, a breakwater or a quay edge -- and only where a stretch has none, afloat on a moored gun platform
    // (its own pad: pontoon, mooring lines, foam), never loose in the channel; Storm on a
    // platform or a rig deck; Desert on a dune ridge or the flats beside the ruins (never on a painted feature).
    public static readonly CannonDef[] All =
    {
        D("Frost",   1, "Icicle Lance",         CannonPattern.Heavy,   1, .62f, 1.9f, 0f,   0f,    Clearing, Land,  Ice),
        D("Frost",   2, "Hail Battery",         CannonPattern.Flak,    4, .34f, 2.0f, 0f,   .82f,  Clearing, Land,  Ice),
        D("Frost",   3, "Rime Mortars",         CannonPattern.Volley,  3, .42f, 1.5f, .3f,  .9f,   Clearing, Land,  Ice),
        D("Verdant", 1, "Seed Mortar",          CannonPattern.Tracker, 1, .5f,  2.4f, 0f,   0f,    Clearing, Land,  Leaf),
        D("Verdant", 2, "Spore Burst",          CannonPattern.Flak,    5, .32f, 2.1f, 0f,   .88f,  Clearing, Land,  Leaf),
        D("Verdant", 3, "Thorn Vine",           CannonPattern.Walk,    4, .36f, 1.4f, .26f, .8f,   Clearing, Land,  Leaf),
        D("Ember",   1, "Magma Mortar",         CannonPattern.Heavy,   1, .66f, 2.0f, 0f,   0f,    Land,     None,  Fire),
        D("Ember",   2, "Cinder Flak",          CannonPattern.Flak,    4, .34f, 1.9f, 0f,   .8f,   Land,     None,  Fire),
        D("Ember",   3, "Slag Triple",          CannonPattern.Volley,  3, .42f, 1.4f, .26f, .9f,   Land,     None,  Fire),
        D("Tide",    1, "Depth Charge Thrower", CannonPattern.Ring,    6, .34f, 1.9f, 0f,   1.25f, Deck,     Water, Sea),
        D("Tide",    2, "Water Spout",          CannonPattern.Heavy,   1, .62f, 1.8f, 0f,   0f,    Deck,     Water, Sea),
        D("Tide",    3, "Brine Battery",        CannonPattern.Curtain, 8, .36f, 2.0f, 0f,   .72f,  Deck,     Water, Sea),
        D("Storm",   1, "Tesla Coil",           CannonPattern.Volley,  3, .4f,  1.4f, .22f, .9f,   GroundClass.Built, Land, Neon),
        D("Storm",   2, "Ball Lightning",       CannonPattern.Tracker, 1, .5f,  2.3f, 0f,   0f,    GroundClass.Built, Land, Neon),
        D("Storm",   3, "Neon Flak",            CannonPattern.Flak,    3, .36f, 1.9f, 0f,   .78f,  GroundClass.Built, Land, Neon),
        D("Desert",  1, "Sand Mortar",          CannonPattern.Heavy,   1, .64f, 1.9f, 0f,   0f,    Dune,     None,  Sand),
        D("Desert",  2, "Glass Flak",           CannonPattern.Flak,    5, .32f, 2.0f, 0f,   .86f,  Dune,     None,  Sand),
        D("Desert",  3, "Dune Battery",         CannonPattern.Walk,    4, .36f, 1.4f, .26f, .8f,   Dune,     None,  Sand),
    };

    // Verdant's mask marks roads, rails and bridges Built like its ruins, so nothing stands on Built there (never on a road):
    // a clearing (the school field, a car-park corner), else an overgrown bunker in the jungle edge.
    static GroundCannonTuning()
    {
        foreach (var d in All)
            if (d.world == "Verdant") { d.on = GroundClass.Open; d.alt = GroundClass.Canopy; d.altNear = GroundClass.Open | GroundClass.Built; }
    }

    public const int PerWorld = 3;

    public static CannonDef For(string world, int index)
    {
        foreach (var d in All) if (d.world == world && d.index == index) return d;
        return null;
    }

    public static int Count(string world)
    {
        int n = 0;
        foreach (var d in All) if (d.world == world) n++;
        return n;
    }

    // Flights shorten on later loops (LoopDifficulty.Current, the boss patterns' LoopFactor), never under MinFlight.
    public static float FlightScale(float loopFactor)
    {
        return Mathf.Max(MinFlightScale, 1f - LoopFlightStep * (Mathf.Max(1f, loopFactor) - 1f));
    }

    public static float VolleyGap(float loopFactor)
    {
        return Mathf.Max(MinVolleyGapSeconds, VolleyGapSeconds / Mathf.Sqrt(Mathf.Max(1f, loopFactor)));
    }

    // The ground rule a cannon is placed by: its story ground, or (alt) the ground it falls back to.
    public static PieceRule Rule(CannonDef d, bool alt = false)
    {
        return alt ? new PieceRule(d.alt, .85f, Core, d.altNear) : new PieceRule(d.on, .85f, Core);
    }

    // How a cannon is drawn on `set`'s ground: Dim x the variant's brightness share (a night variant draws darker), never over 1.
    public static float DimFor(BackdropSet set)
    {
        if (set == null) return Dim;
        float vb = set.Spec.VariantBrightness(set.Variant);
        return Mathf.Clamp(Dim * Mathf.Min(1f, vb), MinDim, 1f);
    }
}
