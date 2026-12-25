using UnityEngine;

// THE ONE TABLE: WHICH MODULE DOES WHAT ON WHICH DRONE (docs/dust-levelup.md, "Modules and drones: one table").
//
// THE RULE (user, 2026-12-24): a module either does something the pilot can SEE on the drone that holds it, or it never lands there.
// Placement (DroneBuild.CanHold / ModuleTarget), the deck (DronePickDeck), the attacks (RosterAttacks, DroneForms, the guns), the
// toughness count (DroneBuild.HiddenPowerAtoms) and the module look parts (DroneModuleLooks) all ask THIS file, so they cannot drift.
//
// A drone type has a SHAPE (how it attacks); a module ACTS on a shape or it does not (Acts). Three families of module:
//   DRONE modules   TWIN, PIERCE, BIG SHOT, SPLIT, RICOCHET, CRIT, ARC: they change the drone that holds them and nothing else
//   SQUAD modules   RAPID, OVERCLOCK, ECHO, TIME SHARD, AMPLIFIER, STARDUST SIPHON: the best flying copy counts for every drone it acts on
//   SHIP modules    LUCKY STAR, PLATING, AFTERBURNER, PHASE COIL, PAUSE CELL, TRACTOR: they change the ship, so they fit any drone
//
// GUNS KEEP THEIR OWN TABLES (ShotAtomTuning: Twin 2..6 bullets at 75%, Rapid +25% a level): nothing here changes a gun.
// EVERY OTHER DRONE IS "BASE PLUS EXTRAS": its own level sets the base (count, damage, size, period); a module adds to ONE lane and
// inside a lane everything adds:
//   COUNT  TWIN            +1 extra at 50 / 65 / 80% damage (L1-L3), +2 at 50 / 60 / 70% (L4-L6), +3 at 55% (L7)
//   SIZE   BIG SHOT        +6% a level
//   RATE   RAPID, OVERCLOCK  +8% a level each (Overclock while the finger is held), x2 at most and never under 0.1 s a beat;
//                          what a cap cannot show is paid as damage
//   POWER  AMPLIFIER +10% a level (every drone), CRIT (a share of hits x3)
// SPLIT, ARC, ECHO and (on a saw) RICOCHET are ON-HIT extras: small, and at most once every ProcGap seconds a drone.
public enum FitShape
{
    None = 0,
    Gun, Pod, Saw, Halo, Coil, Lance, Nova, Mines,                               // the forms that were in the game before the v3 roster
    Aura, Pulse, Ball, Swipe, Arms, Patrol, Shot, Homing, Lob, Summon, Turret,   // the v3 primitives (RosterAttacks)
    Beam, Lattice, Chain, Trap, Zone, Beat, Mark,
}

public static class ModuleFit
{
    // ---- the lanes' numbers (every one of them lives here) ----
    static readonly int[] extraCount = { 0, 1, 1, 1, 2, 2, 2, 3 };
    static readonly float[] extraShare = { 0f, .5f, .65f, .8f, .5f, .6f, .7f, .55f };
    public const float SizeStep = .06f, RateStep = .08f, RateCap = 1f, MinPeriod = .1f;
    // on-hit extras: how many and at what share of the hit that threw them (the total climbs every level)
    static readonly int[] splitCount = { 0, 2, 2, 3, 3, 4, 4, 5 };
    static readonly float[] splitShare = { 0f, .25f, .3f, .25f, .3f, .25f, .3f, .3f };
    static readonly int[] arcCount = { 0, 1, 1, 2, 2, 3, 3, 4 };
    static readonly float[] arcShare = { 0f, .4f, .5f, .4f, .5f, .4f, .5f, .5f };
    static readonly float[] echoShare = { 0f, .5f, .65f, .8f, .7f, .85f, 1f, .8f };
    public const float ProcGap = .35f, SplitReach = 1.5f, ArcReach = 2.2f, EchoDelay = .2f;
    // the most balls or lasers one drone flies, and balls in the whole squad: what a module asks for past these is paid as damage
    public const int MaxObjects = 7, MaxObjectsTop = 8, SquadBalls = 24;

    static int Lv(int level) { return Mathf.Clamp(level, 0, DroneTypes.MaxLevel); }
    public static int Extras(int level) { return extraCount[Lv(level)]; }
    public static float ExtraShare(int level) { return extraShare[Lv(level)]; }
    public static float Size(int level) { return 1f + SizeStep * Lv(level); }
    public static int SplitShards(int level) { return splitCount[Lv(level)]; }
    public static float SplitShare(int level) { return splitShare[Lv(level)]; }
    public static int ArcJumps(int level) { return arcCount[Lv(level)]; }
    public static float ArcShare(int level) { return arcShare[Lv(level)]; }
    public static int EchoEvery(int level) { return level <= 0 ? 0 : DroneWave2Tuning.EchoEvery[Lv(level)]; }
    public static float EchoShare(int level) { return echoShare[Lv(level)]; }
    public static int PierceThrough(int level) { return Lv(level); }
    public static int Bounces(int level) { return Lv(level); }
    // PIERCE on a lance: the beam is this much wider a level (and runs through PierceThrough more enemies before it pierces by itself)
    public const float LancePierceWidth = .05f;

    // ---- shapes ----
    public static FitShape ShapeOf(DroneType t)
    {
        switch (t)
        {
            case DroneType.None: return FitShape.None;
            case DroneType.MissilePod: case DroneType.ClusterSwarm: return FitShape.Pod;
            case DroneType.OrbitBlade: return FitShape.Saw;
            case DroneType.BuzzsawHalo: return FitShape.Halo;
            case DroneType.TeslaCoil: case DroneType.StormFront: return FitShape.Coil;
            case DroneType.Lance: case DroneType.Railgun: return FitShape.Lance;
            case DroneType.NovaPulse: return FitShape.Nova;
            case DroneType.MineLayer: return FitShape.Mines;
            case DroneType.Vanguard: return FitShape.Gun;   // (it keeps the Picket's gun: DroneWave2.IsGun)
            case DroneType.Warhawk: return FitShape.Gun;    // (... and so does the fusion made from it and a Deadeye: it had no attack at all)
        }
        var row = DroneTypes.Row(t);
        if (row.cls == DroneClass.Shot || row.cls == DroneClass.Perk) return FitShape.None;
        var s = row.spec;
        switch (s.kind)
        {
            case AtKind.None: return FitShape.Gun;
            case AtKind.Aura: return FitShape.Aura;
            case AtKind.Pulse: return FitShape.Pulse;
            case AtKind.Ball: return FitShape.Ball;
            case AtKind.Blade: return s.pattern == 0 ? FitShape.Swipe : s.pattern == 2 ? FitShape.Patrol : FitShape.Arms;
            case AtKind.Volley: return s.pattern == 2 ? FitShape.Homing : s.pattern == 3 ? FitShape.Lob : FitShape.Shot;
            case AtKind.Summon: return FitShape.Summon;
            case AtKind.Turret: return FitShape.Turret;
            case AtKind.Beam: return s.pattern == 2 ? FitShape.Lattice : FitShape.Beam;
            case AtKind.Chain: return FitShape.Chain;
            case AtKind.Trap: return FitShape.Trap;
            case AtKind.Zone: return FitShape.Zone;
            case AtKind.Support: return (s.fx & AtFx.Mark) != 0 ? FitShape.Mark : FitShape.Beat;
        }
        return FitShape.None;
    }

    public static bool IsDroneModule(DroneType m)
    {
        switch (m)
        {
            case DroneType.Twin: case DroneType.Pierce: case DroneType.BigShot: case DroneType.Split: case DroneType.Ricochet: case DroneType.Crit: case DroneType.Arc: return true;
        }
        return false;
    }
    public static bool IsSquadModule(DroneType m)
    {
        switch (m)
        {
            case DroneType.Rapid: case DroneType.Overclock: case DroneType.Echo: case DroneType.TimeShard: case DroneType.Amplifier: case DroneType.Siphon: return true;
        }
        return false;
    }

    // Does the shape deal damage of its own (a Beacon and a marking support do not)?
    public static bool Damages(FitShape s) { return s != FitShape.None && s != FitShape.Nova && s != FitShape.Mark; }
    // Has it a body in the squad's formation (a saw is out of it: nothing to hang a shard from)?
    public static bool HasBody(FitShape s) { return s != FitShape.None && s != FitShape.Saw && s != FitShape.Halo; }
    static bool Projectile(FitShape s) { return s == FitShape.Shot || s == FitShape.Homing || s == FitShape.Summon || s == FitShape.Turret; }

    // THE TABLE. Does module m change what a drone of this shape does?
    public static bool Acts(FitShape s, DroneType m)
    {
        if (s == FitShape.None || !DroneTypes.IsModule(m)) return false;
        switch (m)
        {
            case DroneType.Twin: case DroneType.BigShot: return s != FitShape.Mark;
            case DroneType.Crit: case DroneType.Split: case DroneType.Arc: return Damages(s);
            case DroneType.Pierce: return s == FitShape.Gun || s == FitShape.Lance || Projectile(s);
            case DroneType.Ricochet: return s == FitShape.Gun || s == FitShape.Saw || s == FitShape.Halo || s == FitShape.Shot || s == FitShape.Turret;
            case DroneType.Rapid: case DroneType.Overclock: return s != FitShape.Mark;
            case DroneType.Echo: case DroneType.Amplifier: case DroneType.Siphon: return Damages(s);
            case DroneType.TimeShard: return HasBody(s);
        }
        return true;   // the ship modules
    }
    public static bool Acts(DroneType drone, DroneType m) { return Acts(ShapeOf(drone), m); }

    // The type the drone on a slot flies as far as modules go (an OPEN drone is a Picket: a gun).
    public static DroneType TypeAt(int slot)
    {
        if (slot < 0 || slot >= DroneSquad.Slots) return DroneType.None;
        var t = DroneBuild.TypeOf(slot);
        if (DroneBuild.IsOpenGunner(slot)) return DroneType.Gunner;
        if (t == DroneType.None) return DroneSquad.IsActive(slot) ? DroneType.Gunner : DroneType.None;
        return t;
    }
    public static FitShape ShapeAt(int slot) { return ShapeOf(TypeAt(slot)); }
    public static bool ActsOn(int slot, DroneType m) { return Acts(ShapeAt(slot), m); }

    // Does m act on ANY flying drone (a squad module's effect: its holder does not matter)?
    public static bool ActsInSquad(DroneType m)
    {
        for (int i = 0; i < DroneSquad.Slots; i++) if (DroneSquad.IsActive(i) && ActsOn(i, m)) return true;
        return false;
    }

    // IS A MODULE HELD ON A SLOT ALIVE? A drone module: it acts on that drone. A squad module: it acts on some flying drone. A ship module: always.
    public static bool Alive(int slot, DroneType m)
    {
        if (IsDroneModule(m)) return ActsOn(slot, m);
        if (IsSquadModule(m)) return ActsOn(slot, m) || ActsInSquad(m);
        return DroneTypes.IsModule(m);
    }

    // ---- what a drone's sockets give it (cached: rebuilt only when the build or the squad changes) ----
    public struct Mods
    {
        public FitShape shape;
        public int twin, pierce, big, split, ricochet, crit, arc;   // the level of each DRONE module that acts on this drone (0: none, or it cannot act)
        public int extra; public float share;                       // TWIN on a non-gun: extra objects and each one's share of the damage
        public float size;                                          // BIG SHOT on a non-gun: x size
        public float critChance;
    }
    static readonly Mods[] cache = new Mods[DroneSquad.Capacity];
    static int seenBuild = -1, seenSquad = -1, seenRun = -1;
    static int rapid, overclock, echo;

    public static void Invalidate() { seenBuild = -1; }

    static void Refresh()
    {
        int run = RunLevel.Active ? 1 : 0;
        if (seenBuild == DroneBuild.Version && seenSquad == DroneSquad.Version && seenRun == run) return;
        seenBuild = DroneBuild.Version; seenSquad = DroneSquad.Version; seenRun = run;
        for (int s = 0; s < cache.Length; s++)
        {
            var m = new Mods { size = 1f };
            if (run == 1 && s < DroneSquad.Slots && DroneSquad.IsActive(s))
            {
                m.shape = ShapeAt(s);
                m.twin = Held(s, m.shape, DroneType.Twin); m.pierce = Held(s, m.shape, DroneType.Pierce); m.big = Held(s, m.shape, DroneType.BigShot);
                m.split = Held(s, m.shape, DroneType.Split); m.ricochet = Held(s, m.shape, DroneType.Ricochet); m.crit = Held(s, m.shape, DroneType.Crit);
                m.arc = Held(s, m.shape, DroneType.Arc);
                if (m.shape != FitShape.Gun) { m.extra = Extras(m.twin); m.share = ExtraShare(m.twin); m.size = Size(m.big); }
                m.critChance = Damages(m.shape) ? DroneBuild.CritChance(s) : 0f;
            }
            cache[s] = m;
        }
        rapid = run == 1 ? DroneBuild.ActiveModuleLevel(DroneType.Rapid) : 0;
        overclock = run == 1 ? DroneBuild.ActiveModuleLevel(DroneType.Overclock) : 0;
        echo = run == 1 ? DroneBuild.ActiveModuleLevel(DroneType.Echo) : 0;
    }
    static int Held(int slot, FitShape shape, DroneType m) { return Acts(shape, m) ? DroneBuild.ModuleLevelOn(slot, m) : 0; }

    // What the modules in a slot's sockets would be for a drone of another shape (FusionPower: the fusion a drone is about to become).
    public static Mods ModsAs(int slot, DroneType asType)
    {
        var m = new Mods { size = 1f, shape = ShapeOf(asType) };
        if (slot < 0 || slot >= DroneSquad.Slots) return m;
        m.twin = Held(slot, m.shape, DroneType.Twin); m.pierce = Held(slot, m.shape, DroneType.Pierce); m.big = Held(slot, m.shape, DroneType.BigShot);
        m.split = Held(slot, m.shape, DroneType.Split); m.ricochet = Held(slot, m.shape, DroneType.Ricochet); m.crit = Held(slot, m.shape, DroneType.Crit);
        m.arc = Held(slot, m.shape, DroneType.Arc);
        if (m.shape != FitShape.Gun) { m.extra = Extras(m.twin); m.share = ExtraShare(m.twin); m.size = Size(m.big); }
        m.critChance = Damages(m.shape) && m.crit > 0 ? DroneTypes.CritChance[Mathf.Clamp(m.crit, 0, DroneTypes.MasteryLevel)] : 0f;
        return m;
    }

    static readonly Mods none = new Mods { size = 1f };
    public static Mods For(int slot)
    {
        if (slot < 0 || slot >= cache.Length) return none;
        Refresh();
        return cache[slot];
    }

    // THE RATE LANE of every drone that is not a gun: +8% a level of RAPID, +8% a level of OVERCLOCK while the finger is held (its ramp).
    public static float RateBonus
    {
        get
        {
            Refresh();
            float r = RateStep * rapid;
            if (overclock > 0)
            {
                float ramp = overclock >= DroneTypes.FromOld(4) ? DroneTypes.OverclockFastRampSeconds : DroneTypes.OverclockRampSeconds;
                r += RateStep * overclock * Mathf.Clamp01(DroneBuild.HeldSeconds / ramp);
            }
            return r;
        }
    }
    // The rate lane's two halves for a drone with a period: x how much faster it really beats (x2 at most, never under MinPeriod),
    // and x the damage that pays for what the cap could not show.
    public static void Rate(float period, out float faster, out float paid)
    {
        float want = 1f + RateBonus;
        faster = Mathf.Min(want, 1f + RateCap);
        if (period > 0f) faster = Mathf.Min(faster, Mathf.Max(1f, period / MinPeriod));
        paid = want / Mathf.Max(1f, faster);
    }
    // ... for a drone with no beat of its own to speed up (a coil zaps what crosses its ring, a mine waits): the whole lane is paid as damage.
    public static float RatePaid { get { return 1f + RateBonus; } }
    public static int SquadEcho { get { Refresh(); return echo; } }

    // ---- the words (the pick card, the pause panel): what THIS module does on THAT drone ----
    static string Pct(float f) { return Mathf.RoundToInt(f * 100f).ToString(); }
    // What the drone's attack is called: one of them, or several.
    public static string Noun(FitShape s, bool many)
    {
        switch (s)
        {
            case FitShape.Gun: return many ? "BULLETS" : "BULLET";
            case FitShape.Pod: case FitShape.Homing: return many ? "MISSILES" : "MISSILE";
            case FitShape.Saw: case FitShape.Halo: return many ? "BLADES" : "BLADE";
            case FitShape.Coil: case FitShape.Chain: return many ? "BOLTS" : "BOLT";
            case FitShape.Lance: case FitShape.Beam: case FitShape.Lattice: return many ? "BEAMS" : "BEAM";
            case FitShape.Nova: case FitShape.Aura: case FitShape.Pulse: return many ? "RINGS" : "RING";
            case FitShape.Mines: case FitShape.Trap: return many ? "MINES" : "MINE";
            case FitShape.Ball: return many ? "BALLS" : "BALL";
            case FitShape.Swipe: return many ? "SWIPES" : "SWIPE";
            case FitShape.Arms: return many ? "LASERS" : "LASER";
            case FitShape.Patrol: return many ? "SAWS" : "SAW";
            case FitShape.Lob: return many ? "SHELLS" : "SHELL";
            case FitShape.Summon: return many ? "PODS" : "POD";
            case FitShape.Zone: return many ? "FIELDS" : "FIELD";
            case FitShape.Beat: return many ? "STRIKES" : "STRIKE";
        }
        return many ? "SHOTS" : "SHOT";
    }

    // The line of module m at a level on a drone of type drone (a gun, or no drone known: the module's own line).
    public static string Line(DroneType drone, DroneType m, int level)
    {
        int l = Lv(level);
        var s = ShapeOf(drone);
        if (s == FitShape.None || s == FitShape.Gun || !Acts(s, m)) return DroneTypes.Line(m, level);
        switch (m)
        {
            case DroneType.Twin: return "+" + Extras(l) + " " + Noun(s, Extras(l) > 1) + " AT " + Pct(ExtraShare(l)) + "% DAMAGE";
            case DroneType.BigShot: return SizeWords(s) + " +" + Pct(Size(l) - 1f) + "%";
            case DroneType.Split: return "HITS THROW " + SplitShards(l) + " SHARDS AT " + Pct(SplitShare(l)) + "%";
            case DroneType.Arc: return s == FitShape.Coil ? "ZAPS CHAIN TO " + ArcJumps(l) + " MORE" : "HITS ARC TO " + ArcJumps(l) + " MORE AT " + Pct(ArcShare(l)) + "%";
            case DroneType.Pierce: return s == FitShape.Lance ? "BEAM +" + Pct(LancePierceWidth * l) + "% WIDER, THROUGH " + PierceThrough(l) + " MORE" : Noun(s, true) + " PASS THROUGH " + PierceThrough(l) + (l == 1 ? " ENEMY" : " ENEMIES");
            case DroneType.Ricochet: return s == FitShape.Saw || s == FitShape.Halo ? "CUTS SKIP TO " + Extras(l) + " MORE AT " + Pct(ExtraShare(l)) + "%" : Noun(s, true) + " BOUNCE " + Bounces(l) + (l == 1 ? " TIME" : " TIMES");
        }
        return DroneTypes.Line(m, level);
    }
    static string SizeWords(FitShape s)
    {
        switch (s)
        {
            case FitShape.Ball: return "BALLS BIGGER";
            case FitShape.Arms: case FitShape.Swipe: return "REACHES FARTHER";
            case FitShape.Patrol: return "SAW LINE WIDER";
            case FitShape.Aura: case FitShape.Pulse: case FitShape.Coil: return "RING WIDER";
            case FitShape.Nova: return "SOAK AND RING WIDER";
            case FitShape.Beam: case FitShape.Lattice: return "BEAM WIDER";
            case FitShape.Lance: return "BEAM AND LANE WIDER";
            case FitShape.Chain: return "LIGHTNING JUMPS FARTHER";
            case FitShape.Mines: case FitShape.Trap: case FitShape.Pod: case FitShape.Lob: return "BLASTS WIDER";
            case FitShape.Zone: return "FIELD WIDER";
            case FitShape.Saw: case FitShape.Halo: return "BLADES BIGGER";
            case FitShape.Beat: return "STRIKES WIDER";
        }
        return "SHOTS BIGGER, HIT WIDER";
    }

    // A NEW module card names no drone yet (it lands on a random one): the line that is true for every drone it could land on.
    // Only guns could take it: the gun's line. One kind of other drone: that drone's line. A mix: the two in one.
    public static string NewLine(DroneType m, int level)
    {
        if (!IsDroneModule(m)) return DroneTypes.Line(m, level);
        bool gun = false;
        DroneType only = DroneType.None; int kinds = 0;
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            if (!DroneBuild.CanHold(i, m)) continue;
            var t = TypeAt(i);
            if (ShapeOf(t) == FitShape.Gun) gun = true; else if (only != t) { only = t; kinds++; }
        }
        if (kinds == 0) return DroneTypes.Line(m, level);
        if (!gun && kinds == 1) return Line(only, m, level);
        int l = Lv(level);
        switch (m)
        {
            case DroneType.Twin: return (gun ? "GUN: " + ShotAtomTuning.TwinShots[l] + " BULLETS. ELSE " : "") + "+" + Extras(l) + " ATTACK AT " + Pct(ExtraShare(l)) + "%";
            case DroneType.BigShot: return "ITS ATTACK IS +" + Pct(Size(l) - 1f) + "% BIGGER" + (gun ? ", GUN +" + Pct(DroneTypes.BigShotDamage[l] - 1f) + "%" : "");
            case DroneType.Split: return "HITS THROW " + (gun ? ShotAtomTuning.SplitShards[l] + " SHARDS (GUN), ELSE " + SplitShards(l) : SplitShards(l) + " SHARDS");
            case DroneType.Arc: return "HITS ARC TO " + (gun ? ShotAtomTuning.ArcJumps[l] + " MORE (GUN), ELSE " + ArcJumps(l) : ArcJumps(l) + " MORE");
            case DroneType.Pierce: return "ITS ATTACK PASSES THROUGH " + PierceThrough(l) + " MORE";
            case DroneType.Ricochet: return "ITS ATTACK BOUNCES ON, UP TO " + Bounces(l) + (l == 1 ? " TIME" : " TIMES");
        }
        return DroneTypes.Line(m, level);
    }
}
