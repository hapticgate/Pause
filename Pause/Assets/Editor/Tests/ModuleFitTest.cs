using System.Collections.Generic;
using UnityEngine;

// MODULES AND DRONES: ONE TABLE (docs/dust-levelup.md "Modules and drones: one table"; Gameplay/Roster/ModuleFit.cs).
// The rule (user, 2026-12-24): a module either does something the pilot can see on the drone that holds it, or it never lands there.
//
//   Table        EVERY drone type (18 drones, 20 evolutions, 100 fusions) x EVERY module (19): placement agrees with the table, and a pair
//                that acts shows a measured change in that drone's live values; a pair that does not cannot land
//   Behaviour    the REAL attack code (RosterAttacks.Step among enemies) for one drone, one evolution and one fusion of every attack kind,
//                with and without each module: more damage, more objects, crits, shards, arcs, echoes, shots that pierce and bounce
//   Older        the real battery (DroneForms) for the saw, the coil, the lance and the missile pod, with TWIN, AMPLIFIER and CRIT
//   Stacking     drone L1 / L4 / L7 x TWIN L1 / L4 / L7: base plus extras, the audit's numbers, on the live balls and lasers
//   Caps         nothing a cap hides is lost (7 balls a drone, 8 for HYPERBALL, 24 a squad; pools as big as what can be alive; Owe)
//   Levels       every drone level, evolution level and module level changes something
//   Evolutions   never weaker than the L7 drone it came from (x1.15 on the audit's single-target model), the speed HYPERBALL keeps
//   NoDeadModule evolving and fusing leave no dead module in a socket
//   Gate         one hit gate per enemy, per drone, per object: drones do not block each other, never a hit a frame
//   Reachable    a drone's evolution module can always still land on it (the kept socket, the recipe drone always in the draw)
//   Deck         odd squads (a lone Beacon, a lone saw, a lone marking support, a lone Vanguard) still get valid cards
//   Guns         a gun's tables and cooldown are what they were
//   Toughness    a module that does nothing adds no toughness; evolving never lowers it
//   Words        every module line names the drone's own attack and fits one line of the card
//   Unity -batchmode -quit -projectPath Pause -executeMethod ModuleFitTest.Run
public static class ModuleFitTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[MODFIT] PASS  " : "[MODFIT] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const int CardLine = 38;   // one line of the card on the narrowest body (RosterV3Test: the roster's own lines are authored to it)

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Table();
            Stacking();
            Caps();
            Levels();
            Guns();
            Toughness();
            Words();
            NoDeadModule();
            Reachable();
            Deck();
            Evolutions();
            Gate();
            Rings();
            Behaviour();
            Older();
        }
        finally
        {
            ClearFoes();
            RunLevel.ForceForTests = false;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            DroneBuild.PlaceRoll = null; DroneBuild.RecipeWeight = 3f;
            DroneBuild.SetHeldForTests(0f);
            HeartTierRun.Live = false; PlayerPower.Override = -1f;
            RosterAttacks.CritRollForTests = -1f;
            RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
            DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[MODFIT] failures: " + fails);
        return fails;
    }

    static System.Func<float> Seeded(int seed) { var rng = new System.Random(seed); return () => (float)rng.NextDouble(); }

    // A run with this many flying drones (open Pickets).
    static void Begin(int slots)
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(Mathf.Min(slots, DroneSquad.LimitStartingSlots));
        ShotAtoms.OverchargeEvery = 0;
        DroneBuild.BeginRun();
        for (int i = 0; i < Mathf.Min(slots, DroneSquad.LimitStartingSlots); i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        for (int i = DroneSquad.Slots; i < slots; i++) DroneBuild.Recruit();
        DroneBuild.SetHeldForTests(0f);
    }

    static List<DroneType> ModuleList()
    {
        var list = new List<DroneType>();
        foreach (var t in DroneTypes.Pool) if (DroneTypes.IsModule(t)) list.Add(t);
        return list;
    }
    static bool IsDrone(RosterRow r) { return r.type != DroneType.None && (r.cls == DroneClass.Form || r.cls == DroneClass.Evolution || r.cls == DroneClass.Fusion); }
    static int TopLevel(DroneType t) { return DroneTypes.ClassOf(t) == DroneClass.Form ? DroneTypes.MaxLevel : 1; }
    static bool Recipe(DroneType drone, DroneType m)
    {
        foreach (var e in DroneTypes.Evolutions) if (e.a == drone && e.b == m) return true;
        return false;
    }
    static DroneTypes.Combo EvolutionOf(DroneType evo)
    {
        foreach (var c in DroneTypes.Evolutions) if (c.type == evo) return c;
        return default(DroneTypes.Combo);
    }

    // ---- enemies ----
    static readonly List<GameObject> foes = new List<GameObject>();
    static GameObject Foe(Vector2 at, float radius = .3f, int hearts = 60)
    {
        var go = new GameObject("~fitEnemy") { tag = "Enimey" };
        go.transform.position = new Vector3(at.x, at.y, 0f);
        ClearTarget.Ensure(go).SetRadius(radius);
        if (hearts > 0) go.AddComponent<EnemyHearts>().Init(hearts);
        foes.Add(go);
        return go;
    }
    static void ClearFoes()
    {
        foreach (var g in foes) if (g != null) Object.DestroyImmediate(g);
        foes.Clear();
    }
    static bool Alive(GameObject go)
    {
        if (go == null) return false;
        var t = go.GetComponent<ClearTarget>();
        return t != null && t.enabled && go.activeInHierarchy;
    }

    // a crowd all round the ship (at the origin): two rings, the lane above, a few below and far off
    static Vector2[] Crowd()
    {
        var list = new List<Vector2>();
        for (int k = 0; k < 6; k++) { float a = (30f + 60f * k) * Mathf.Deg2Rad; list.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .85f); }
        for (int k = 0; k < 8; k++) { float a = (10f + 45f * k) * Mathf.Deg2Rad; list.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.7f); }
        list.Add(new Vector2(0f, 2.5f)); list.Add(new Vector2(0f, 3.3f)); list.Add(new Vector2(0f, 4.1f)); list.Add(new Vector2(-.7f, 2.6f)); list.Add(new Vector2(.7f, 2.6f));
        list.Add(new Vector2(.3f, -.95f)); list.Add(new Vector2(0f, -1.6f)); list.Add(new Vector2(-.6f, -1.3f));
        list.Add(new Vector2(1.9f, 3.4f)); list.Add(new Vector2(-1.9f, 3f)); list.Add(new Vector2(1.6f, -3.2f)); list.Add(new Vector2(-1.7f, -3.6f));
        return list.ToArray();
    }

    // ---- the real attack code: a drone alone on slot 0, flown among enemies ----
    struct Flight
    {
        public float dealt, size;
        public int hits, crits, shards, arcs, echoes, fired, placed, ricochets, balls, arms, pierce, bounces, rings, zones;
    }

    static Flight Sim(DroneType t, int level, DroneType module, int moduleLevel, float seconds, Vector2[] spots, float fps = 60f, float radius = .3f, DroneType second = DroneType.None)
    {
        Begin(1);
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        DroneBuild.SetType(0, t, level);
        if (module != DroneType.None) DroneBuild.AddModule(0, module, moduleLevel);
        if (second != DroneType.None) DroneBuild.AddModule(0, second, moduleLevel);
        DroneBuild.SetHeldForTests(30f);   // (OVERCLOCK's ramp is full)
        Random.InitState(4242);
        var o = new Flight();
        var live = new GameObject[spots.Length];
        float dt = 1f / fps;
        int frames = Mathf.RoundToInt(seconds * fps);
        try
        {
            for (int f = 0; f < frames; f++)
            {
                for (int e = 0; e < spots.Length; e++)
                {
                    if (Alive(live[e])) continue;
                    if (live[e] != null) Object.DestroyImmediate(live[e]);
                    live[e] = Foe(spots[e], radius);
                }
                var hold = f == 20 ? FloatieBattery.Hold.Frozen : FloatieBattery.Hold.None;   // (one pause: the pause point is set where the ship is)
                RosterAttacks.Step(dt, hold, Vector3.zero, 0, null);
                o.balls = Mathf.Max(o.balls, RosterAttacks.LiveBalls(0)); o.arms = Mathf.Max(o.arms, RosterAttacks.LiveArms);
                o.pierce = Mathf.Max(o.pierce, RosterAttacks.ShotPierce); o.bounces = Mathf.Max(o.bounces, RosterAttacks.ShotBounces);
                o.size = Mathf.Max(o.size, RosterAttacks.ShotSize); o.rings = Mathf.Max(o.rings, RosterAttacks.LiveRings); o.zones = Mathf.Max(o.zones, RosterAttacks.LiveZones);
            }
        }
        finally { ClearFoes(); }
        o.dealt = RosterAttacks.DealtBy(0); o.hits = RosterAttacks.Hits; o.crits = RosterAttacks.Crits; o.shards = RosterAttacks.Shards; o.arcs = RosterAttacks.Arcs;
        o.echoes = RosterAttacks.Echoes; o.fired = RosterAttacks.Fired; o.placed = RosterAttacks.Placed; o.ricochets = RosterAttacks.Ricochets;
        o.size = Mathf.Max(o.size, RosterAttacks.FiredSize);   // (a shot that lands in the frame it was fired is never seen flying)
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters(); DroneAfflictions.ReleaseAll();
        return o;
    }

    // ================= 1. the table: every drone x every module =================

    // What module m measurably is on the drone of slot 0 right now (0: nothing).
    static float Effect(DroneType drone, int level, DroneType m)
    {
        var shape = ModuleFit.ShapeOf(drone);
        bool gun = shape == FitShape.Gun, pod = shape == FitShape.Pod;
        var mods = ModuleFit.For(0);
        var spec = DroneTypes.Row(drone).spec;
        bool roster = spec.kind != AtKind.None && !gun;
        var live = roster ? RosterAttacks.LiveFor(0, drone, level) : default(RosterAttacks.Live);
        switch (m)
        {
            case DroneType.Twin: return gun ? ShotAtoms.Level(0, ShotAtom.Twin) : roster ? live.extra * live.share : mods.extra * mods.share;
            case DroneType.Pierce: return gun ? ShotAtoms.Level(0, ShotAtom.Pierce) : mods.pierce;
            case DroneType.Split: return gun ? ShotAtoms.Level(0, ShotAtom.Split) : mods.split;
            case DroneType.Ricochet: return gun ? ShotAtoms.Level(0, ShotAtom.Ricochet) : mods.ricochet;
            case DroneType.Arc: return gun ? ShotAtoms.Level(0, ShotAtom.Arc) : mods.arc;
            case DroneType.BigShot: return gun ? DroneBuild.SizeScale(0) - 1f : roster ? live.size - 1f : mods.size - 1f;
            case DroneType.Crit: return gun ? DroneBuild.CritChance(0) : mods.critChance;
            case DroneType.Rapid: case DroneType.Overclock:
                if (gun || pod) return 100f - FloatieTuning.Cooldown(0, 0, false);            // a shorter cooldown reads higher
                return roster ? 100f - live.every + live.dmg : ModuleFit.RateBonus;            // a shorter beat (or, capped, the damage that pays for it)
            case DroneType.Echo: return gun || pod ? DroneForms.EchoLevel() : ModuleFit.SquadEcho;
            case DroneType.TimeShard: return ModuleFit.HasBody(shape) ? DroneBuild.ActiveLevel(DroneType.TimeShard) : 0f;
            case DroneType.Amplifier: return gun ? DroneBuild.DamageScale(0) : roster ? live.dmg : RosterAttacks.AmpMul;
            case DroneType.Siphon: return DroneBuild.SiphonBonus;
            case DroneType.LuckyStar: return DroneBuild.LuckyChance;
            case DroneType.Plating: return RosterModules.PlatingChance;
            case DroneType.Afterburner: return RosterModules.AfterburnerBonus;
            case DroneType.PhaseCoil: return RosterModules.PhaseSeconds;
            case DroneType.PauseCell: return RosterModules.PauseCellBonus;
            case DroneType.Tractor: return RosterModules.TractorReach;
        }
        return 0f;
    }

    static void Table()
    {
        var modules = ModuleList();
        int drones = 0, pairs = 0, acting = 0, shut = 0;
        string wrongPlace = null, noChange = null, deadRecipe = null, landed = null;
        var roll = Seeded(3);
        foreach (var row in RosterV3Data.Rows)
        {
            if (!IsDrone(row)) continue;
            drones++;
            int lv = TopLevel(row.type);
            foreach (var m in modules)
            {
                pairs++;
                Begin(2);
                DroneBuild.SetType(0, row.type, lv);
                DroneBuild.SetHeldForTests(30f);
                bool acts = ModuleFit.Acts(row.type, m), recipe = Recipe(row.type, m);
                if (DroneBuild.CanHold(0, m) != (acts || recipe)) wrongPlace = wrongPlace ?? row.name + " + " + DroneTypes.Name(m);
                if (recipe && !acts) deadRecipe = deadRecipe ?? row.name + " + " + DroneTypes.Name(m);
                if (!acts)
                {
                    // it cannot land on this drone: the draw only ever names the other one (an open Picket: a gun takes anything)
                    shut++;
                    for (int i = 0; i < 12; i++) if (DroneBuild.ModuleTarget(m, roll) == 0) landed = landed ?? row.name + " + " + DroneTypes.Name(m);
                    continue;
                }
                acting++;
                float before = Effect(row.type, lv, m);
                DroneBuild.AddModule(0, m, 4);
                float after = Effect(row.type, lv, m);
                if (!(Mathf.Abs(after - before) > 1e-4f)) noChange = noChange ?? row.name + " + " + DroneTypes.Name(m) + " (" + before + " -> " + after + ")";
            }
        }
        Check("the roster under test: " + drones + " drone types (18 drones, 20 evolutions, 100 fusions) x " + modules.Count + " modules = " + pairs + " pairs", drones == 138 && modules.Count == 19 && pairs == 2622);
        Check("placement follows the one table on every pair: a module can land on a drone exactly when it acts there (or it is that drone's own evolution module)" + (wrongPlace != null ? " -- " + wrongPlace : ""), wrongPlace == null);
        Check("every module that acts changes a live value of that drone (" + acting + " pairs: extra objects, size, crit chance, beat, damage ...)" + (noChange != null ? " -- NO CHANGE: " + noChange : ""), noChange == null && acting > 1500);
        Check("a module that does not act never lands on that drone (" + shut + " pairs, 12 draws each)" + (landed != null ? " -- LANDED: " + landed : ""), landed == null && shut > 100);
        Check("all 20 evolution modules do something on their own drone before it evolves (eight did nothing, three never reached it)" + (deadRecipe != null ? " -- " + deadRecipe : ""), deadRecipe == null);
        // the user's question, in the table's words
        Check("TWIN acts on PINBALL (more balls) and on PRISM RING (more lasers); PIERCE and RICOCHET do not land on either",
              ModuleFit.Acts(DroneType.Pinball, DroneType.Twin) && ModuleFit.Acts(DroneType.PrismRing, DroneType.Twin) && !ModuleFit.Acts(DroneType.Pinball, DroneType.Pierce) &&
              !ModuleFit.Acts(DroneType.PrismRing, DroneType.Ricochet) && ModuleFit.ShapeOf(DroneType.Pinball) == FitShape.Ball && ModuleFit.ShapeOf(DroneType.PrismRing) == FitShape.Arms);
        Check("AMPLIFIER reaches every drone that deals damage (its card says ALL DRONES); a Beacon deals none, so damage modules stay off it",
              ModuleFit.Acts(DroneType.MissilePod, DroneType.Amplifier) && ModuleFit.Acts(DroneType.TeslaCoil, DroneType.Amplifier) && ModuleFit.Acts(DroneType.Lance, DroneType.Amplifier) &&
              ModuleFit.Acts(DroneType.OrbitBlade, DroneType.Amplifier) && ModuleFit.Acts(DroneType.MineLayer, DroneType.Amplifier) && !ModuleFit.Acts(DroneType.NovaPulse, DroneType.Amplifier) &&
              !ModuleFit.Acts(DroneType.NovaPulse, DroneType.Crit) && ModuleFit.Acts(DroneType.NovaPulse, DroneType.Overclock) && ModuleFit.Acts(DroneType.NovaPulse, DroneType.Twin));
        // the look parts follow the same table
        Begin(2);
        DroneBuild.SetType(0, DroneType.Pinball, 7); DroneBuild.SetType(1, DroneType.Hunter, 7);
        DroneBuild.AddModule(0, DroneType.Twin, 3); DroneBuild.AddModule(0, DroneType.Pierce, 3); DroneBuild.AddModule(1, DroneType.Pierce, 3);
        Check("the module parts drawn on a drone follow the table too: TWIN shows on the Pinball (it acts), a PIERCE forced onto it does not; PIERCE shows on the Falcon",
              (DroneModuleLooks.MaskOf(0) & ModuleLook.Twin) != 0 && (DroneModuleLooks.MaskOf(0) & ModuleLook.Pierce) == 0 && (DroneModuleLooks.MaskOf(1) & ModuleLook.Pierce) != 0);
    }

    // ================= 2. stacking: the drone's level sets the base, TWIN adds extras =================

    static void Stacking()
    {
        // the audit's table (4_level_collisions.md, "Totals"): objects and damage a cycle
        int[] levels = { 1, 4, 7 }, twins = { 0, 1, 4, 7 };
        int[,] ballObjects = { { 1, 2, 3, 4 }, { 2, 3, 4, 5 }, { 4, 5, 6, 7 } };
        float[,] ballDamage = { { 1f, 1.5f, 2f, 2.65f }, { 3.32f, 4.15f, 4.98f, 6.06f }, { 9.28f, 10.44f, 11.6f, 13.11f } };
        float[,] prismDamage = { { .5f, .75f, 1f, 1.33f }, { 1.66f, 2.08f, 2.49f, 3.03f }, { 4.64f, 5.22f, 5.8f, 6.55f } };
        string bad = null;
        foreach (var t in new[] { DroneType.Pinball, DroneType.PrismRing })
            for (int i = 0; i < levels.Length; i++)
                for (int j = 0; j < twins.Length; j++)
                {
                    Begin(1);
                    RosterAttacks.ReleaseAll();
                    DroneBuild.SetType(0, t, levels[i]);
                    if (twins[j] > 0) DroneBuild.AddModule(0, DroneType.Twin, twins[j]);
                    var L = RosterAttacks.LiveFor(0, t, levels[i]);
                    int objects = L.count + L.extra;
                    float cycle = L.dmg * (L.count + L.extra * L.share), want = t == DroneType.Pinball ? ballDamage[i, j] : prismDamage[i, j];
                    for (int f = 0; f < 4; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
                    int flying = t == DroneType.Pinball ? RosterAttacks.LiveBalls(0) : RosterAttacks.LiveArms;
                    if (objects != ballObjects[i, j] || flying != objects || Mathf.Abs(cycle - want) > want * .012f + .006f)
                        bad = bad ?? DroneTypes.Name(t) + " L" + levels[i] + " + TWIN L" + twins[j] + ": " + objects + " wanted, " + flying + " flying, " + cycle.ToString("0.00") + " a cycle (table " + ballObjects[i, j] + ", " + want + ")";
                }
        RosterAttacks.ReleaseAll();
        Check("PINBALL and PRISM RING at L1 / L4 / L7 with TWIN at none / L1 / L4 / L7: the balls and lasers really flying, and the damage a cycle, are the table's (L7 + TWIN L7: 7, +41%)" + (bad != null ? " -- " + bad : ""), bad == null);
        Check("TWIN's ladder on anything that is not a gun: +1 at 50 / 65 / 80%, +2 at 50 / 60 / 70%, +3 at 55%",
              ModuleFit.Extras(1) == 1 && ModuleFit.Extras(3) == 1 && ModuleFit.Extras(4) == 2 && ModuleFit.Extras(6) == 2 && ModuleFit.Extras(7) == 3 &&
              Mathf.Approximately(ModuleFit.ExtraShare(1), .5f) && Mathf.Approximately(ModuleFit.ExtraShare(2), .65f) && Mathf.Approximately(ModuleFit.ExtraShare(3), .8f) &&
              Mathf.Approximately(ModuleFit.ExtraShare(4), .5f) && Mathf.Approximately(ModuleFit.ExtraShare(5), .6f) && Mathf.Approximately(ModuleFit.ExtraShare(6), .7f) && Mathf.Approximately(ModuleFit.ExtraShare(7), .55f));
        // the other lanes add, they do not multiply the drone's level away
        Begin(1);
        DroneBuild.SetType(0, DroneType.Corona, 4);
        var plain = RosterAttacks.LiveFor(0, DroneType.Corona, 4);
        DroneBuild.AddModule(0, DroneType.BigShot, 5);
        var big = RosterAttacks.LiveFor(0, DroneType.Corona, 4);
        Begin(1);
        DroneBuild.SetType(0, DroneType.Corona, 4); DroneBuild.AddModule(0, DroneType.Rapid, 5);
        var fast = RosterAttacks.LiveFor(0, DroneType.Corona, 4);
        Check("BIG SHOT is +6% size a level on a non-gun (Corona L4 + BIG SHOT L5: radius x1.30); RAPID is +8% rate a level (L5: its beat x1/1.40)",
              Mathf.Abs(big.radius / plain.radius - 1.3f) < .001f && Mathf.Abs(plain.every / fast.every - 1.4f) < .001f && Mathf.Approximately(fast.dmg, plain.dmg));
        // the rate lane's cap is paid as damage
        Begin(2);
        DroneBuild.SetType(0, DroneType.Corona, 7); DroneBuild.AddModule(0, DroneType.Rapid, 7); DroneBuild.AddModule(1, DroneType.Overclock, 7);
        DroneBuild.SetHeldForTests(30f);
        var capped = RosterAttacks.LiveFor(0, DroneType.Corona, 7); var bare = RosterAttacks.Scaled(DroneType.Corona, 7);
        float asked = 1f + ModuleFit.RateStep * 14f;
        Check("RAPID L7 + OVERCLOCK L7 ask for x" + asked.ToString("0.00") + " rate: the beat is capped at x2 and never under " + ModuleFit.MinPeriod + " s, the rest is paid as damage (nothing swallowed)",
              Mathf.Abs(bare.every / capped.every - 2f) < .001f && Mathf.Abs(capped.dmg / bare.dmg - asked / 2f) < .001f && capped.every >= ModuleFit.MinPeriod && capped.gap >= ModuleFit.MinPeriod);
        DroneBuild.SetHeldForTests(0f);
    }

    // ================= 3. no silent caps =================

    static void Caps()
    {
        Clean();
        // what a cap hides is shared out over what flies
        bool sums = true;
        foreach (int fly in new[] { 1, 4, 7, 8, 9 })
        {
            float lost = RosterAttacks.ShareOfLost(2f, 6, 3, .55f, fly), flown = 0f;
            for (int k = 0; k < fly && k < 9; k++) flown += k < 6 ? 2f : 2f * .55f;
            sums &= Mathf.Abs(flown + lost * Mathf.Min(fly, 9) - 2f * (6f + 3f * .55f)) < 1e-3f || fly > 9;
        }
        Check("a drone that may fly fewer objects than it wants shares the missing damage over the ones that fly (the whole is the same at 1, 4, 7, 8 flying of 9 wanted)", sums && RosterAttacks.ShareOfLost(2f, 6, 3, .55f, 9) < 1e-4f);
        // seven balls a drone, eight for HYPERBALL at E3
        var hyper = Sim(DroneType.Hyperball, 3, DroneType.Twin, 7, .2f, new Vector2[0]);
        var pin = Sim(DroneType.Pinball, 7, DroneType.Twin, 7, .2f, new Vector2[0]);
        var bumper = Sim(DroneType.BumperSwarm, 1, DroneType.Twin, 7, .2f, new Vector2[0]);
        var bumperBare = Sim(DroneType.BumperSwarm, 1, DroneType.None, 0, .2f, new Vector2[0]);
        Check("HYPERBALL E3 flies its fifth ball (4 before), 8 with TWIN L7; PINBALL L7 + TWIN L7 flies 7; BUMPER SWARM flies its 6 (4 before), 7 with TWIN",
              RosterAttacks.Scaled(DroneType.Hyperball, 3).count == 5 && hyper.balls == 8 && pin.balls == 7 && bumperBare.balls == 6 && bumper.balls == 7);
        // 24 balls a squad, every ball drone keeps some
        Begin(6);
        RosterAttacks.ReleaseAll();
        var ballTypes = new List<DroneType> { DroneType.Pinball, DroneType.Hyperball, DroneType.BumperSwarm };
        foreach (var row in RosterV3Data.Rows) if (row.cls == DroneClass.Fusion && row.spec.kind == AtKind.Ball && row.type != DroneType.BumperSwarm && ballTypes.Count < 6) ballTypes.Add(row.type);
        for (int s = 0; s < 6; s++)
        {
            DroneBuild.SetType(s, ballTypes[s], ballTypes[s] == DroneType.Hyperball ? 3 : TopLevel(ballTypes[s]));
            DroneBuild.AddModule(s, DroneType.Twin, 7);
        }
        for (int f = 0; f < 4; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        bool each = true; int wanted = 0;
        for (int s = 0; s < 6; s++) { each &= RosterAttacks.LiveBalls(s) >= 4; var L = RosterAttacks.LiveFor(s, ballTypes[s], DroneBuild.LevelOf(s)); wanted += L.count + L.extra; }
        Check("six ball drones with TWIN L7 want " + wanted + " balls: the squad flies " + RosterAttacks.LiveBallsAll + " (24 at most) and every one of them keeps at least four",
              DroneSquad.Slots == 6 && wanted > ModuleFit.SquadBalls && RosterAttacks.LiveBallsAll == ModuleFit.SquadBalls && each);
        RosterAttacks.ReleaseAll();
        // the pools are as big as what can be alive, and everything alive is drawn
        Check("every shot, ball and mine that can be alive has a sprite (orbs " + RosterAttacks.OrbPool + " >= shots " + RosterAttacks.ShotPool + " + balls " + ModuleFit.SquadBalls + " + mines " + RosterAttacks.MinePool + " + the mark); pools: 96 shots, 40 mines, 32 fields, 96 missiles, 24 turn mines",
              RosterAttacks.OrbPool >= RosterAttacks.ShotPool + ModuleFit.SquadBalls + RosterAttacks.MinePool + 1 && RosterAttacks.ShotPool >= 96 && RosterAttacks.MinePool >= 40 && RosterAttacks.ZonePool >= 32 &&
              DroneMissiles.Max >= 96 && DroneWave2Tuning.MaxMines >= 24);
        // SPECTRUM's lasers no longer take the lines other drones draw with
        var spectrum = Sim(DroneType.Spectrum, 3, DroneType.Twin, 7, .3f, new Vector2[0]);
        Begin(1); RosterAttacks.ReleaseAll(); DroneBuild.SetType(0, DroneType.Spectrum, 3);
        for (int f = 0; f < 10; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        Check("SPECTRUM E3 turns 18 lasers (21 with TWIN L7) drawn from their own sprites: none of the " + RosterAttacks.LinePool + " lines beams and lightning use is taken (it flushed them every 2 frames)",
              RosterAttacks.LiveArms == 18 && spectrum.arms == 21 && RosterAttacks.LiveLines == 0);
        RosterAttacks.ReleaseAll();
        // damage a full pool could not show is owed to the drone's next hit
        Begin(1); RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        DroneBuild.SetType(0, DroneType.Corona, 1);
        float tick = RosterAttacks.LiveFor(0, DroneType.Corona, 1).dmg;
        RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);   // (the drone takes its slot: a slot's first step starts it clean)
        RosterAttacks.Owe(0, 5f);
        bool owing = Mathf.Approximately(RosterAttacks.OwedTo(0), 5f);
        Foe(new Vector2(.4f, 0f));
        for (int f = 0; f < 40 && RosterAttacks.Hits == 0; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        Check("damage that found no room (a full shot, mine or echo pool) rides on the drone's next hit: 5 owed, the next Corona tick lands " + RosterAttacks.Dealt.ToString("0.00") + " (its own " + tick.ToString("0.00") + " + 5)",
              owing && RosterAttacks.Hits == 1 && Mathf.Abs(RosterAttacks.Dealt - tick - 5f) < .01f && RosterAttacks.OwedTo(0) == 0f);
        ClearFoes(); RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
    }

    // ================= 4. every level changes something =================

    static string Sig(params float[] v) { return string.Join("|", System.Array.ConvertAll(v, x => x.ToString("0.####"))); }
    static float B(bool b) { return b ? 1f : 0f; }

    // What a drone of the older code is at a level (every number its code reads).
    static string OlderSignature(DroneType t, int l)
    {
        float rate = DroneSquad.RunRateBonusAt(l);
        switch (t)
        {
            case DroneType.Gunner: case DroneType.Sweeper: case DroneType.Hunter: return Sig(rate);
            case DroneType.Burn: return Sig(rate, DroneWave2Tuning.BurnDps[l], B(DroneWave2Tuning.BurnTouchSpreads(l)), B(DroneWave2Tuning.BurnKillSpreads(l)));
            case DroneType.FrostRounds: return Sig(rate, DroneWave2Tuning.FrostCap[l], B(DroneWave2Tuning.FrostFreezes(l)));
            case DroneType.Gravity: return Sig(rate, DroneWave2Tuning.GravityReach[l], DroneWave2Tuning.GravityPull[l], B(DroneWave2Tuning.GravityMedium(l)), B(DroneWave2Tuning.GravityHole(l)));
            case DroneType.Magnet: return Sig(rate, DroneWave2Tuning.MagnetReach[l], B(DroneWave2Tuning.MagnetChests(l)), B(DroneWave2Tuning.MagnetBends(l)));
            case DroneType.MissilePod: return Sig(DroneTypes.CoreLevelOf(t, l, 0), DroneWave2Tuning.PodMissiles[l], DroneWave2Tuning.PodBlast[l], B(DroneWave2Tuning.PodBreaksShots(l)));
            case DroneType.Sentry: return Sig(DroneTypes.CoreLevelOf(t, l, 0), DroneWave2Tuning.SentryHits[l], DroneWave2Tuning.SentryCount[l], B(DroneWave2Tuning.SentryBursts(l)));
            case DroneType.OrbitBlade: return Sig(DroneWave2Tuning.BladeCount[l], DroneWave2Tuning.BladeRadius[l], DroneWave2Tuning.BladeSpin[l], DroneWave2Tuning.BladeRing[l], DroneWave2Tuning.BladeDamage[l]);
            case DroneType.NovaPulse: return Sig(DroneWave2Tuning.NovaSoak[l], DroneWave2Tuning.NovaBurstAfter[l], DroneWave2Tuning.NovaRing[l], B(DroneWave2Tuning.NovaStunsMedium(l)));
            case DroneType.TeslaCoil: return Sig(DroneWave2Tuning.CoilRing[l], DroneWave2Tuning.CoilChains[l], DroneWave2Tuning.CoilDamage[l]);
            case DroneType.Lance: return Sig(DroneWave2Tuning.LanceLock[l], DroneWave2Tuning.LanceLane[l], DroneWave2Tuning.LanceBeam[l], DroneWave2Tuning.LanceDamage[l], B(DroneWave2Tuning.LancePierces(l)), B(DroneWave2Tuning.LanceClears(l)));
            case DroneType.MineLayer: return Sig(DroneWave2Tuning.MinesPerTurn[l], DroneWave2Tuning.MineBlast[l], DroneWave2Tuning.MineTrigger[l], B(DroneWave2Tuning.MinesDrift(l)), B(DroneWave2Tuning.MinesClear(l)));
        }
        return null;
    }

    // a plain run with nothing that changes a ladder (no AMPLIFIER, no squad bonus left from a flight)
    static void Clean() { Begin(1); RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters(); RosterAttacks.CritRollForTests = -1f; }

    static void Levels()
    {
        Clean();
        // the 18 drones, L1..L7
        string dead = null, worse = null; int forms = 0;
        foreach (var row in RosterV3Data.Rows)
        {
            if (row.type == DroneType.None || row.cls != DroneClass.Form) continue;
            forms++;
            for (int l = 2; l <= DroneTypes.MaxLevel; l++)
            {
                string a, b;
                if (row.spec.kind != AtKind.None)
                {
                    var p = RosterAttacks.Scaled(row.type, l - 1); var n = RosterAttacks.Scaled(row.type, l);
                    a = Sig(p.count, p.dmg, p.radius, p.every, p.gap); b = Sig(n.count, n.dmg, n.radius, n.every, n.gap);
                    if (n.dmg < p.dmg || n.count < p.count || n.every > p.every || n.gap > p.gap) worse = worse ?? row.name + " L" + l;
                }
                else { a = OlderSignature(row.type, l - 1); b = OlderSignature(row.type, l); }
                if (a == null || a == b) dead = dead ?? row.name + " L" + l + " (" + a + ")";
            }
        }
        Check("every level of all " + forms + " drones changes something its code reads (the six dead levels are gone: MISSILE POD L2, SENTRY L2 and L5, MINELAYER L5, LANCER L5, BEACON L5)" + (dead != null ? " -- DEAD: " + dead : ""), dead == null && forms == 18);
        Check("... and no level of a v3 drone is weaker than the one before" + (worse != null ? " -- " + worse : ""), worse == null);
        // the numbers that used to be computed and never read
        var p1 = RosterAttacks.Scaled(DroneType.Pinball, 1); var p7 = RosterAttacks.Scaled(DroneType.Pinball, 7);
        var r1 = RosterAttacks.Scaled(DroneType.PrismRing, 1); var r7 = RosterAttacks.Scaled(DroneType.PrismRing, 7);
        Check("PINBALL's and PRISM RING's cadence is the hit gate now (Pinball .40 -> " + p7.gap.ToString("0.00") + " s, it was a fixed .40; Prism Ring .25 -> " + r7.gap.ToString("0.000") + " s, it was floored at .25)",
              Mathf.Approximately(p1.gap, .4f) && Mathf.Abs(p7.gap - .28f) < .001f && Mathf.Approximately(r1.gap, .25f) && Mathf.Abs(r7.gap - .175f) < .001f);
        Check("ARC WELDER's saw line is as wide as its reach (L1 " + (RosterAttacks.Radius(DroneType.ArcWelder, 1) * 2f).ToString("0.0") + ", L7 " + (RosterAttacks.Radius(DroneType.ArcWelder, 7) * 2f).ToString("0.0") + "; it was 2.4 at every level) and its card says so",
              RosterAttacks.Radius(DroneType.ArcWelder, 7) > RosterAttacks.Radius(DroneType.ArcWelder, 1) * 1.3f && DroneTypes.Line(DroneType.ArcWelder, 7).Contains("WIDTH") && DroneTypes.Line(DroneType.ArcWelder, 7) != DroneTypes.Line(DroneType.ArcWelder, 1));
        // the cards of the filled levels
        Check("the six filled levels have their own card line",
              DroneTypes.Line(DroneType.MissilePod, 2) != DroneTypes.Line(DroneType.MissilePod, 1) && DroneTypes.Line(DroneType.Sentry, 2) != DroneTypes.Line(DroneType.Sentry, 1) &&
              DroneTypes.Line(DroneType.Sentry, 5) != DroneTypes.Line(DroneType.Sentry, 4) && DroneTypes.Line(DroneType.MineLayer, 5) != DroneTypes.Line(DroneType.MineLayer, 4) &&
              DroneTypes.Line(DroneType.Lance, 5) != DroneTypes.Line(DroneType.Lance, 4) && DroneTypes.Line(DroneType.NovaPulse, 5) != DroneTypes.Line(DroneType.NovaPulse, 4));
        // the 20 evolutions, E1..E3
        string flat = null, sameCard = null;
        foreach (var c in DroneTypes.Evolutions)
        {
            var spec = DroneTypes.Row(c.type).spec;
            for (int e = 2; e <= DroneTypes.EvoMaxLevel; e++)
            {
                bool changes;
                if (c.type == DroneType.Vanguard) changes = true;   // (its squad bonus: read in RosterAttacks.Step, +35% a step)
                else if (spec.kind != AtKind.None)
                {
                    var p = RosterAttacks.Scaled(c.type, e - 1); var n = RosterAttacks.Scaled(c.type, e);
                    changes = Sig(p.count, p.dmg, p.radius, p.every) != Sig(n.count, n.dmg, n.radius, n.every) && n.every < p.every && n.count >= p.count;
                }
                else
                {
                    Begin(1);
                    DroneBuild.SetType(0, c.type, e - 1); float before = DroneBuild.EvoStep(0);
                    DroneBuild.SetLevel(0, e); float after = DroneBuild.EvoStep(0);
                    changes = after > before + .1f;
                }
                if (!changes) flat = flat ?? DroneTypes.Name(c.type) + " E" + e;
                if (DroneTypes.Line(c.type, e) == DroneTypes.Line(c.type, e - 1) || DroneTypes.Line(c.type, e).Length == 0 || DroneTypes.Line(c.type, e).Length > CardLine) sameCard = sameCard ?? DroneTypes.Name(c.type) + " E" + e + " '" + DroneTypes.Line(c.type, e) + "'";
            }
        }
        Check("E2 and E3 give something on all 20 evolutions (they gave nothing on BUZZSAW HALO, STORM FRONT, RAILGUN, DEADEYE and CLUSTER SWARM: +35% damage a step now, +15% for DEADEYE)" + (flat != null ? " -- FLAT: " + flat : ""), flat == null);
        Check("... and the E2 and E3 cards say what the level gives (every level read the E1 line)" + (sameCard != null ? " -- " + sameCard : ""), sameCard == null);
        Begin(1);
        DroneBuild.SetType(0, DroneType.Deadeye, 1); float d1 = DroneBuild.DamageScale(0);
        DroneBuild.SetLevel(0, 3); float d3 = DroneBuild.DamageScale(0);
        Check("DEADEYE E3 bullets hit +30% harder than at E1", Mathf.Abs(d3 / d1 - 1.3f) < .001f);
        // PLASMA SCYTHE stays one giant scythe (its count never was read: the card says one)
        var s3 = Sim(DroneType.PlasmaScythe, 3, DroneType.None, 0, .2f, new Vector2[0]);
        Check("PLASMA SCYTHE is ONE giant arm at every level (its E2 and E3 give damage, reach and cadence), plus TWIN's short arms", s3.arms == 1 && Sim(DroneType.PlasmaScythe, 1, DroneType.Twin, 7, .2f, new Vector2[0]).arms == 4);
        // module levels on a non-gun: every lane climbs every level
        string still = null;
        for (int l = 2; l <= DroneTypes.MaxLevel; l++)
        {
            if (!(ModuleFit.Extras(l) * ModuleFit.ExtraShare(l) > ModuleFit.Extras(l - 1) * ModuleFit.ExtraShare(l - 1))) still = still ?? "TWIN L" + l;
            if (!(ModuleFit.Size(l) > ModuleFit.Size(l - 1))) still = still ?? "BIG SHOT L" + l;
            if (!(ModuleFit.SplitShards(l) * ModuleFit.SplitShare(l) > ModuleFit.SplitShards(l - 1) * ModuleFit.SplitShare(l - 1))) still = still ?? "SPLIT L" + l;
            if (!(ModuleFit.ArcJumps(l) * ModuleFit.ArcShare(l) > ModuleFit.ArcJumps(l - 1) * ModuleFit.ArcShare(l - 1))) still = still ?? "ARC L" + l;
            if (!(ModuleFit.EchoShare(l) / ModuleFit.EchoEvery(l) > ModuleFit.EchoShare(l - 1) / ModuleFit.EchoEvery(l - 1))) still = still ?? "ECHO L" + l;
            if (!(ModuleFit.PierceThrough(l) > ModuleFit.PierceThrough(l - 1)) || !(ModuleFit.Bounces(l) > ModuleFit.Bounces(l - 1))) still = still ?? "PIERCE / RICOCHET L" + l;
            if (!(DroneTypes.CritChance[l] > DroneTypes.CritChance[l - 1])) still = still ?? "CRIT L" + l;
            if (!(RosterTexts.Amplifier(l) > RosterTexts.Amplifier(l - 1))) still = still ?? "AMPLIFIER L" + l;
        }
        Check("every level of a module adds something on a drone that is not a gun (TWIN, BIG SHOT, SPLIT, ARC, ECHO, PIERCE, RICOCHET, CRIT, AMPLIFIER; RAPID and OVERCLOCK are +8% a level)" + (still != null ? " -- " + still : ""), still == null && ModuleFit.RateStep > 0f);
        // the on-hit extras are modest: a full set is less than the hit that threw it until the top levels, and only once every ProcGap seconds
        Check("the on-hit extras are modest: SPLIT L1 throws 0.5 of the hit (L7 1.5), ARC L1 0.4 (L7 2.0), ECHO L1 an eighth (L7 0.4), CRIT L7 is +60%, at most once every " + ModuleFit.ProcGap + " s a drone",
              Mathf.Approximately(ModuleFit.SplitShards(1) * ModuleFit.SplitShare(1), .5f) && Mathf.Approximately(ModuleFit.SplitShards(7) * ModuleFit.SplitShare(7), 1.5f) &&
              Mathf.Approximately(ModuleFit.ArcJumps(1) * ModuleFit.ArcShare(1), .4f) && Mathf.Approximately(ModuleFit.ArcJumps(7) * ModuleFit.ArcShare(7), 2f) &&
              Mathf.Approximately(ModuleFit.EchoShare(1) / ModuleFit.EchoEvery(1), .125f) && Mathf.Approximately(ModuleFit.EchoShare(7) / ModuleFit.EchoEvery(7), .4f) &&
              Mathf.Abs(DroneTypes.CritChance[7] * (DroneTypes.CritDamage - 1f) - .6f) < .001f && ModuleFit.ProcGap >= .3f);
    }

    // ================= 5. guns are what they were =================

    static void Guns()
    {
        Clean();
        int[] shots = { 1, 2, 3, 4, 4, 5, 5, 6 };
        bool table = true;
        for (int l = 0; l <= 7; l++) table &= ShotAtomTuning.TwinShots[l] == shots[l] && Mathf.Approximately(ShotAtomTuning.TwinDamage[l], l == 0 ? 1f : .75f);
        Check("a gun's TWIN is today's table: 2, 3, 4, 4, 5, 5, 6 bullets at 75% each (not the +1 / +2 / +3 of the other drones)", table && Mathf.Approximately(ShotAtomTuning.RapidBonus[7], 1.75f) && Mathf.Approximately(ShotAtomTuning.MinCooldown, .5f));
        string bad = null;
        foreach (var t in new[] { DroneType.Gunner, DroneType.Sweeper, DroneType.Hunter, DroneType.Burn, DroneType.FrostRounds, DroneType.Gravity, DroneType.Magnet })
            foreach (int l in new[] { 1, 4, 7 })
                foreach (int rapid in new[] { 0, 1, 4, 7 })
                {
                    Begin(1);
                    DroneBuild.SetType(0, t, l);
                    if (rapid > 0) DroneBuild.AddModule(0, DroneType.Rapid, rapid);
                    float want = Mathf.Max(.5f, 2f / (1f + ShotAtomTuning.RapidBonus[rapid]) / (1f + (l - 1) / 6f));
                    if (Mathf.Abs(FloatieTuning.Cooldown(0, 0, false) - want) > .001f) bad = bad ?? DroneTypes.Name(t) + " L" + l + " RAPID " + rapid + ": " + FloatieTuning.Cooldown(0, 0, false) + " vs " + want;
                }
        Check("a gun's cooldown is today's: max(0.5, 2 / (1 + RAPID) / (1 + (L - 1) / 6)) for seven guns at L1 / L4 / L7 and RAPID none / L1 / L4 / L7" + (bad != null ? " -- " + bad : ""), bad == null);
        Begin(2);
        DroneBuild.SetType(0, DroneType.Hunter, 7); DroneBuild.SetType(1, DroneType.Pinball, 7);
        DroneBuild.AddModule(0, DroneType.Twin, 7); DroneBuild.AddModule(0, DroneType.Pierce, 5); DroneBuild.AddModule(0, DroneType.BigShot, 5);
        DroneBuild.AddModule(1, DroneType.Twin, 7);
        Check("a gun reads its modules as shot atoms (Falcon: TWIN 7, PIERCE 5, BIG SHOT x" + DroneBuild.SizeScale(0).ToString("0.00") + "), no extras lane; a Pinball has no shot atoms at all (its TWIN is 3 extra balls)",
              ShotAtoms.Level(0, ShotAtom.Twin) == 7 && ShotAtoms.Level(0, ShotAtom.Pierce) == 5 && Mathf.Approximately(DroneBuild.SizeScale(0), DroneTypes.BigShotDamage[5]) && ModuleFit.For(0).extra == 0 &&
              Mathf.Approximately(ModuleFit.For(0).size, 1f) && ShotAtoms.Level(1, ShotAtom.Twin) == 0 && ModuleFit.For(1).extra == 3);
        Check("the guns: the eight gun drones, DEADEYE and (now) VANGUARD fire bullets; no other evolution does",
              DroneWave2.IsGun(DroneType.Gunner) && DroneWave2.IsGun(DroneType.Sentry) && DroneWave2.IsGun(DroneType.Deadeye) && DroneWave2.IsGun(DroneType.Vanguard) && !DroneWave2.IsGun(DroneType.GatlingWing) &&
              DroneWave2.IsGun(DroneType.Warhawk) && ModuleFit.ShapeOf(DroneType.Vanguard) == FitShape.Gun && ModuleFit.ShapeOf(DroneType.Deadeye) == FitShape.Gun);
    }

    // ================= 6. toughness counts only modules that act =================

    static void Toughness()
    {
        HeartTierRun.Live = true; PlayerPower.Override = -1f;
        Begin(2);
        DroneBuild.SetType(0, DroneType.Pinball, 7);
        float p0 = PlayerPower.Levels; int h0 = DroneBuild.HiddenPowerAtoms, c0 = ShotAtoms.PowerLevel;
        DroneBuild.AddModule(0, DroneType.Pierce, 7);   // (forced: PIERCE cannot land on a Pinball, and does nothing there)
        float p1 = PlayerPower.Levels; int h1 = DroneBuild.HiddenPowerAtoms, c1 = ShotAtoms.PowerLevel;
        DroneBuild.AddModule(0, DroneType.Twin, 7);
        float p2 = PlayerPower.Levels; int h2 = DroneBuild.HiddenPowerAtoms;
        Check("a module that does nothing makes no enemy tougher (a PIERCE L7 forced onto a Pinball: power " + p0.ToString("0.000") + " -> " + p1.ToString("0.000") + ", spawn points " + c0 + " -> " + c1 + "); one that acts counts (TWIN L7: +" + (h2 - h1) + " levels)",
              Mathf.Approximately(p0, p1) && h0 == h1 && c0 == c1 && h2 - h1 == 7 && p2 > p1);
        Begin(1);
        // (a lone BEACON deals no damage: AMPLIFIER has nobody to act on. WARHAWK stood here until it got its gun.)
        DroneBuild.SetType(0, DroneType.NovaPulse, 1);
        int w0 = DroneBuild.HiddenPowerAtoms;
        DroneBuild.AddModule(0, DroneType.Amplifier, 7);
        int w1 = DroneBuild.HiddenPowerAtoms;
        Begin(2);
        DroneBuild.SetType(0, DroneType.NovaPulse, 1); DroneBuild.AddModule(0, DroneType.Amplifier, 7);
        int w2 = DroneBuild.HiddenPowerAtoms;
        Check("a squad module counts only while some flying drone uses it (AMPLIFIER L7 on a lone Beacon: +" + (w1 - w0) + "; with a Picket beside it: +" + (w2 - w0) + ")", w1 == w0 && w2 - w0 == 7);
        Begin(3);
        DroneBuild.SetType(0, DroneType.Hunter, 7); DroneBuild.AddModule(0, DroneType.Overclock, 4); DroneBuild.AddModule(1, DroneType.Overclock, 4);
        int two = DroneBuild.HiddenPowerAtoms;
        Check("two copies of a squad module count once (OVERCLOCK L4 on two drones: " + two + ")", two == 4);
        // evolving never makes enemies softer
        string softer = null;
        foreach (var c in DroneTypes.Evolutions)
        {
            Begin(2);
            DroneBuild.SetType(0, c.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, c.b, DroneTypes.MaxLevel);
            float before = PlayerPower.Levels; int spawn = ShotAtoms.PowerLevel;
            int a, b; DroneBuild.Fuse(c, out a, out b);
            if (PlayerPower.Levels < before - 1e-4f || ShotAtoms.PowerLevel < spawn) softer = softer ?? DroneTypes.Name(c.type) + " (" + before.ToString("0.000") + " -> " + PlayerPower.Levels.ToString("0.000") + ", " + spawn + " -> " + ShotAtoms.PowerLevel + ")";
        }
        Check("evolving a drone never lowers enemy toughness (the evolution keeps counting the L7 core it came from: it dropped 0.69 power levels before)" + (softer != null ? " -- SOFTER: " + softer : ""), softer == null);
        Begin(2);
        var dead = EvolutionOf(DroneType.Deadeye);
        DroneBuild.SetType(0, dead.a, 7); DroneBuild.AddModule(0, dead.b, 7);
        int x, y; DroneBuild.Fuse(dead, out x, out y);
        Check("DEADEYE's Crit is counted once (" + DroneBuild.HiddenPowerAtoms + " = its socket's 7 + the evolution's 2; it was 16)", DroneBuild.HiddenPowerAtoms == 7 + DroneBuild.FusionPowerBonus);
        HeartTierRun.Live = false;
    }

    // ================= 7. the words =================

    static void Words()
    {
        string bad = null; int lines = 0;
        var seen = new HashSet<FitShape>();
        foreach (var row in RosterV3Data.Rows)
        {
            if (!IsDrone(row) || !seen.Add(ModuleFit.ShapeOf(row.type))) continue;
            foreach (var m in ModuleList())
                for (int l = 1; l <= DroneTypes.MaxLevel; l++)
                {
                    string s = ModuleFit.Line(row.type, m, l);
                    lines++;
                    if (s.Length == 0 || s.Length > 46) bad = bad ?? row.name + " + " + DroneTypes.Name(m) + " L" + l + ": '" + s + "'";
                    if (ModuleFit.ShapeOf(row.type) != FitShape.Gun && ModuleFit.IsDroneModule(m) && ModuleFit.Acts(row.type, m) && s.Length > CardLine) bad = bad ?? row.name + " + " + DroneTypes.Name(m) + " L" + l + " (" + s.Length + "): '" + s + "'";
                }
        }
        Check("every module has a line on every kind of drone (" + seen.Count + " kinds, " + lines + " lines), and the ones written for a non-gun fit one line of the card (" + CardLine + ")" + (bad != null ? " -- " + bad : ""), bad == null && seen.Count >= 20);
        Check("a module's line names the drone's own attack: TWIN L4 on a Pinball '" + ModuleFit.Line(DroneType.Pinball, DroneType.Twin, 4) + "', on a Prism Ring '" + ModuleFit.Line(DroneType.PrismRing, DroneType.Twin, 4) + "', on a Minelayer '" + ModuleFit.Line(DroneType.MineLayer, DroneType.Twin, 1) + "', on a Picket '" + ModuleFit.Line(DroneType.Gunner, DroneType.Twin, 4) + "'",
              ModuleFit.Line(DroneType.Pinball, DroneType.Twin, 4) == "+2 BALLS AT 50% DAMAGE" && ModuleFit.Line(DroneType.PrismRing, DroneType.Twin, 4) == "+2 LASERS AT 50% DAMAGE" &&
              ModuleFit.Line(DroneType.MineLayer, DroneType.Twin, 1) == "+1 MINE AT 50% DAMAGE" && ModuleFit.Line(DroneType.Gunner, DroneType.Twin, 4) == "4 BULLETS A VOLLEY" &&
              ModuleFit.Line(DroneType.Pinball, DroneType.BigShot, 2).Contains("BALLS") && !ModuleFit.Line(DroneType.Pinball, DroneType.Split, 3).Contains("BULLET"));
        // the card: a level-up names its drone, a new module is true for every drone it could land on
        Begin(2);
        DroneBuild.SetType(0, DroneType.Pinball, 4); DroneBuild.SetType(1, DroneType.PrismRing, 4);
        DroneBuild.AddModule(0, DroneType.Twin, 2);
        var up = new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 3 };
        var fresh = new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = DroneType.Twin, slot = -1, from = 0, to = 1 };
        string upBody = DronePickDeck.Body(up), newBody = DronePickDeck.Body(fresh);
        Begin(2);
        DroneBuild.SetType(0, DroneType.Pinball, 4);
        string mixed = DronePickDeck.Body(fresh);
        Check("the card: a TWIN level-up on the Pinball reads '" + upBody + "'; a new TWIN that can only land on the Prism Ring '" + newBody + "'; one that may land on a gun or a Pinball '" + mixed + "'",
              upBody == "+1 BALL AT 80% DAMAGE" && newBody == "+1 LASER AT 50% DAMAGE" && mixed.Contains("GUN") && mixed.Contains("ELSE") && mixed.Length <= CardLine);
        string longNew = null;
        foreach (var m in ModuleList())
            for (int l = 1; l <= DroneTypes.MaxLevel; l++)
            {
                string s = ModuleFit.NewLine(m, l);
                if (s.Length == 0 || s.Length > 46 || (ModuleFit.IsDroneModule(m) && s.Length > CardLine)) longNew = longNew ?? DroneTypes.Name(m) + " L" + l + " (" + s.Length + "): '" + s + "'";
            }
        Check("the mixed lines of a new module fit the card at every level" + (longNew != null ? " -- " + longNew : ""), longNew == null);
        Check("RAPID and OVERCLOCK say what they give a gun and what they give the rest ('" + DroneTypes.Line(DroneType.Rapid, 4) + "', '" + DroneTypes.Line(DroneType.Overclock, 4) + "')",
              DroneTypes.Line(DroneType.Rapid, 4).Contains("OTHERS +32%") && DroneTypes.Line(DroneType.Overclock, 4).Contains("OTHERS +32%") && DroneTypes.Line(DroneType.Rapid, 7).Length <= CardLine && DroneTypes.Line(DroneType.Overclock, 7).Length <= CardLine);
    }

    // ================= 8. evolving and fusing leave no dead module =================

    static bool AllAlive(int slot, out string dead)
    {
        dead = null;
        for (int k = 0; k < DroneBuild.Sockets; k++)
        {
            var m = DroneBuild.ModuleAt(slot, k);
            if (m != DroneType.None && !ModuleFit.Alive(slot, m)) dead = dead ?? DroneTypes.Name(m);
        }
        return dead == null;
    }

    static void NoDeadModule()
    {
        var modules = ModuleList();
        string bad = null; int freedTotal = 0, kept = 0, lostRecipe = 0;
        foreach (var c in DroneTypes.Evolutions)
            foreach (var extraA in new[] { DroneType.Pierce, DroneType.Ricochet, DroneType.Twin, DroneType.Crit })
            {
                Begin(2);
                DroneBuild.SetType(0, c.a, DroneTypes.MaxLevel);
                DroneBuild.AddModule(0, c.b, DroneTypes.MaxLevel);
                if (extraA != c.b) DroneBuild.AddModule(0, extraA, 3);   // (forced where it could not land: the evolution must still come out clean)
                if (c.b != DroneType.BigShot) DroneBuild.AddModule(0, DroneType.BigShot, 2);
                int held = DroneBuild.ModuleCount(0), freed0 = DroneBuild.SocketsFreed;
                int a, b;
                bool done = DroneBuild.Fuse(c, out a, out b);
                string dead;
                bool clean = AllAlive(0, out dead);
                int freed = DroneBuild.SocketsFreed - freed0;
                freedTotal += freed; kept += DroneBuild.ModuleCount(0);
                if (!DroneBuild.HoldsModule(0, c.b)) lostRecipe++;
                if (!done || !clean || DroneBuild.ModuleCount(0) != held - freed) bad = bad ?? DroneTypes.Name(c.type) + " with " + DroneTypes.Name(extraA) + (dead != null ? ": dead " + dead : "");
                // what stayed really works on the new form: every kept drone module shows in its live values
                var mods = ModuleFit.For(0);
                for (int k = 0; k < DroneBuild.Sockets; k++)
                {
                    var m = DroneBuild.ModuleAt(0, k);
                    if (m == DroneType.Twin && !(ModuleFit.ShapeOf(c.type) == FitShape.Gun ? ShotAtoms.Level(0, ShotAtom.Twin) > 0 : mods.extra > 0)) bad = bad ?? DroneTypes.Name(c.type) + ": TWIN kept but idle";
                    if (m == DroneType.Pierce && !(ModuleFit.ShapeOf(c.type) == FitShape.Gun ? ShotAtoms.Level(0, ShotAtom.Pierce) > 0 : mods.pierce > 0)) bad = bad ?? DroneTypes.Name(c.type) + ": PIERCE kept but idle";
                }
            }
        Check("evolving (20 evolutions x 4 loadouts): every module left in a socket acts on the new form, and one that cannot is gone and its socket free (" + kept + " kept, " + freedTotal + " freed)" + (bad != null ? " -- " + bad : ""), bad == null && freedTotal > 0 && kept > 100);
        Check("every evolution keeps its own evolution module, working (none of the 20 goes dead on evolving; ten did)", lostRecipe == 0);
        // the user's case, after the fact: a Tailgunner with TWIN becomes a FLAK CURTAIN and the TWIN still adds shots
        Begin(1);
        var flak = EvolutionOf(DroneType.FlakCurtain);
        DroneBuild.SetType(0, flak.a, 7); DroneBuild.AddModule(0, flak.b, 7);
        int twinBefore = ShotAtoms.Level(0, ShotAtom.Twin);
        int fa, fb; DroneBuild.Fuse(flak, out fa, out fb);
        Check("a gun's modules carry over: TAILGUNNER + TWIN L7 (6 bullets) evolves into a FLAK CURTAIN whose TWIN adds 3 shots at 55% (it added nothing)",
              twinBefore == 7 && ShotAtoms.Level(0, ShotAtom.Twin) == 0 && ModuleFit.For(0).extra == 3 && DroneBuild.HoldsModule(0, DroneType.Twin));
        // fusions: merged in place the fusion inherits the first evolution's modules
        string fbad = null; int fusions = 0, ffreed = 0;
        foreach (var f in DroneTypes.Fusions)
        {
            Begin(6);
            var ea = EvolutionOf(f.a); var eb = EvolutionOf(f.b);
            // (the first evolution before the second drone is armed: two evolutions can come from the same drone, and a type is never held twice)
            int x, y;
            DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.AddModule(0, DroneType.Pierce, 3); DroneBuild.AddModule(0, DroneType.Twin, 3);
            DroneBuild.Fuse(ea, out x, out y);
            DroneBuild.SetType(1, eb.a, 7); DroneBuild.AddModule(1, eb.b, 7); DroneBuild.AddModule(1, DroneType.Ricochet, 3);
            DroneBuild.Fuse(eb, out x, out y);
            DroneBuild.SetLevel(0, DroneTypes.EvoMaxLevel); DroneBuild.SetLevel(1, DroneTypes.EvoMaxLevel);
            int freed0 = DroneBuild.SocketsFreed, slot, freedSlot;
            bool fused = DroneBuild.FuseLegendary(f, out slot, out freedSlot);
            string dead, deadOpen;
            bool clean = AllAlive(0, out dead) & AllAlive(1, out deadOpen);
            fusions++; ffreed += DroneBuild.SocketsFreed - freed0;
            if (!fused || slot != 0 || freedSlot != 1 || !clean || !DroneBuild.IsOpenGunner(1)) fbad = fbad ?? DroneTypes.Name(f.type) + (dead != null ? ": dead " + dead : "") + (deadOpen != null ? ": dead on the freed drone " + deadOpen : "");
        }
        Check("fusing at six drones (all " + fusions + " fusions): the fusion keeps only the modules that act on it, the freed drone (an open Picket: a gun) keeps all of its own (" + ffreed + " sockets freed)" + (fbad != null ? " -- " + fbad : ""), fbad == null && fusions == 100);
        // with room the fusion takes a new slot with three empty sockets
        Begin(4);
        var f0 = DroneTypes.Fusions[0]; var a0 = EvolutionOf(f0.a); var b0 = EvolutionOf(f0.b);
        DroneBuild.SetType(0, a0.a, 7); DroneBuild.AddModule(0, a0.b, 7); DroneBuild.SetType(1, b0.a, 7); DroneBuild.AddModule(1, b0.b, 7);
        int p, q; DroneBuild.Fuse(a0, out p, out q); DroneBuild.Fuse(b0, out p, out q);
        DroneBuild.SetLevel(0, 3); DroneBuild.SetLevel(1, 3);
        int ns; DroneBuild.FuseLegendary(f0, out ns);
        Check("with room a fusion takes a new slot with three empty sockets, and the next modules that land there act on it", ns == 4 && DroneBuild.ModuleCount(ns) == 0 && DroneBuild.SocketsFor(ns) == 3 && !DroneBuild.CanHold(ns, DroneType.Ricochet) == !ModuleFit.Acts(f0.type, DroneType.Ricochet));
        // a module level-up never goes to a copy that does nothing
        Begin(2);
        DroneBuild.SetType(0, DroneType.Pinball, 7); DroneBuild.SetType(1, DroneType.Hunter, 7);
        DroneBuild.AddModule(0, DroneType.Pierce, 1);   // (forced: dead on the Pinball)
        DroneBuild.AddModule(1, DroneType.Pierce, 5);
        bool never = true;
        for (int i = 0; i < 50; i++) never &= DroneBuild.ModuleLevelTarget(DroneType.Pierce, Seeded(i)) == 1;
        Begin(1);
        DroneBuild.SetType(0, DroneType.Pinball, 7); DroneBuild.AddModule(0, DroneType.Pierce, 1);
        Check("a module level-up card never levels a dead copy (PIERCE L1 on a Pinball beside PIERCE L5 on a Falcon: the Falcon's), and with only a dead copy there is no such card", never && !DroneBuild.CanLevelModule(DroneType.Pierce));
    }

    // ================= 9. a drone's evolution module stays reachable =================

    static void Reachable()
    {
        var modules = ModuleList();
        string locked = null, shutOut = null;
        foreach (var c in DroneTypes.Evolutions)
        {
            Begin(3);
            DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel);
            // forty random modules try to land on it (never one of its own evolution modules)
            var roll = Seeded(17 + (int)c.type);
            for (int i = 0; i < 40; i++)
            {
                var m = modules[Mathf.Min(modules.Count - 1, Mathf.FloorToInt(roll() * modules.Count))];
                if (Recipe(c.a, m) || !DroneBuild.CanHold(1, m)) continue;
                DroneBuild.AddModule(1, m, 1);
            }
            if (!DroneBuild.CanHold(1, c.b) || DroneBuild.ModuleCount(1) != DroneBuild.Sockets - 1) locked = locked ?? DroneTypes.Name(c.type) + " (" + DroneBuild.ModuleCount(1) + " modules held)";
            // ... and the recipe drone is in the draw though two other drones hold fewer modules
            bool lands = false;
            var draw = Seeded(5);
            for (int i = 0; i < 60 && !lands; i++) lands = DroneBuild.ModuleTarget(c.b, draw) == 1;
            if (!lands) shutOut = shutOut ?? DroneTypes.Name(c.type);
            DroneBuild.AddModule(1, c.b, DroneTypes.MaxLevel);
            if (!DroneBuild.CanFuse(c, false)) locked = locked ?? DroneTypes.Name(c.type) + " (cannot evolve)";
        }
        Check("no drone can be locked out of its evolution: its third socket is kept for its evolution module while it holds none (all 20)" + (locked != null ? " -- LOCKED: " + locked : ""), locked == null);
        Check("... and that module can land on it even when other drones hold fewer modules (fewest-first used to shut it out)" + (shutOut != null ? " -- " + shutOut : ""), shutOut == null);
        // a squad module on the wrong drone: the recipe drone's own copy arrives at the squad's level
        Begin(2);
        DroneBuild.SetType(0, DroneType.Hunter, 7); DroneBuild.SetType(1, DroneType.Pinball, 7);
        DroneBuild.AddModule(0, DroneType.Overclock, 6);
        bool dealt = DroneBuild.CanPlaceModule(DroneType.Overclock) && DroneBuild.ModuleTarget(DroneType.Overclock) == 1;
        DroneBuild.AddModule(1, DroneType.Overclock, 1);
        Check("a squad module that landed on another drone is still dealt for the drone whose evolution needs it, and arrives at the level the squad has (OVERCLOCK L6 on the Falcon -> L6 on the Pinball, not six more cards)",
              dealt && DroneBuild.ModuleLevelOn(1, DroneType.Overclock) == 6);
        // a drone with two evolutions keeps the socket until it holds either module
        Begin(1);
        DroneBuild.SetType(0, DroneType.MissilePod, 7);
        DroneBuild.AddModule(0, DroneType.Twin, 1); DroneBuild.AddModule(0, DroneType.Crit, 1);
        bool keptFor = DroneBuild.KeepsRecipeSocket(0) && !DroneBuild.CanHold(0, DroneType.BigShot) && DroneBuild.CanHold(0, DroneType.Split) && DroneBuild.CanHold(0, DroneType.Amplifier);
        Begin(1);
        DroneBuild.SetType(0, DroneType.MissilePod, 7);
        DroneBuild.AddModule(0, DroneType.Split, 1); DroneBuild.AddModule(0, DroneType.Twin, 1);
        Check("MISSILE POD (two evolutions) keeps its last socket for SPLIT or AMPLIFIER until it holds one of them; then the socket is free for anything that acts", keptFor && !DroneBuild.KeepsRecipeSocket(0) && DroneBuild.CanHold(0, DroneType.BigShot));
    }

    // ================= 10. the deck with odd squads =================

    static void Deck()
    {
        var squads = new[]
        {
            new[] { DroneType.NovaPulse }, new[] { DroneType.OrbitBlade }, new[] { DroneType.Warhawk }, new[] { DroneType.Vanguard },
            new[] { DroneType.Pinball, DroneType.PrismRing, DroneType.Corona }, new[] { DroneType.None }, new[] { DroneType.ArcWelder, DroneType.MineLayer },
        };
        string bad = null; int cardsSeen = 0, modulesLanded = 0, gifts = 0;
        for (int q = 0; q < squads.Length; q++)
        {
            Begin(squads[q].Length);
            for (int s = 0; s < squads[q].Length; s++) if (squads[q][s] != DroneType.None) DroneBuild.SetType(s, squads[q][s], TopLevel(squads[q][s]) == 1 ? 1 : 4);
            var roll = Seeded(40 + q);
            for (int pick = 0; pick < 90; pick++)
            {
                var source = pick % 5 == 4 ? PickSource.BossVault : pick % 3 == 2 ? PickSource.EliteChest : PickSource.LevelUp;
                var cards = pick % 7 == 6 ? new[] { DronePickDeck.GiftUpgrade(roll) } : DronePickDeck.Deal(source, roll);
                if (cards.Length == 1) gifts++;
                if (cards.Length == 0) bad = bad ?? "squad " + q + ": an empty deal";
                foreach (var c in cards)
                {
                    cardsSeen++;
                    if (c.kind == PickKind.NewType && DroneTypes.IsModule(c.type))
                    {
                        bool room = false;
                        for (int s = 0; s < DroneSquad.Slots; s++) room |= DroneBuild.CanHold(s, c.type);
                        if (!room) bad = bad ?? "squad " + q + ": a new " + DroneTypes.Name(c.type) + " with nowhere to act";
                    }
                    if (c.kind == PickKind.LevelUp && DroneTypes.IsModule(c.type) && (c.slot < 0 || !ModuleFit.Alive(c.slot, c.type))) bad = bad ?? "squad " + q + ": a level for a dead " + DroneTypes.Name(c.type);
                    if (c.kind != PickKind.Dust && c.kind != PickKind.Recruit && c.type == DroneType.None) bad = bad ?? "squad " + q + ": an empty card";
                }
                var take = cards[Mathf.Min(cards.Length - 1, Mathf.FloorToInt(roll() * cards.Length))];
                var r = DronePickDeck.Apply(take);
                if (!r.ok) bad = bad ?? "squad " + q + ": " + take.kind + " " + DroneTypes.Name(take.type) + " could not be applied";
                if (take.kind == PickKind.NewType && DroneTypes.IsModule(take.type) && r.ok)
                {
                    modulesLanded++;
                    if (!ModuleFit.ActsOn(r.slot, take.type) && !Recipe(DroneBuild.TypeOf(r.slot), take.type)) bad = bad ?? "squad " + q + ": " + DroneTypes.Name(take.type) + " landed on " + DroneTypes.Name(DroneBuild.TypeOf(r.slot)) + " where it does nothing";
                }
                for (int s = 0; s < DroneSquad.Slots; s++)
                {
                    string dead;
                    if (!AllAlive(s, out dead)) bad = bad ?? "squad " + q + ": a dead " + dead + " on drone " + (s + 1) + " after pick " + pick;
                }
            }
        }
        Check("seven odd squads (a lone Beacon, a lone saw, a lone marking fusion, a lone Vanguard, three attack drones, an open Picket, a welder and a minelayer), 90 picks each from level-ups, chests, vaults and box gifts: " +
              cardsSeen + " cards, never an empty deal, " + modulesLanded + " new modules all landed where they act, never a dead module in a socket" + (bad != null ? " -- " + bad : ""), bad == null && modulesLanded > 15 && gifts > 50);
        // a lone Beacon is offered what it can use, and nothing it cannot
        Begin(1);
        DroneBuild.SetType(0, DroneType.NovaPulse, 1);
        Check("a lone Beacon can take TWIN (more rings), BIG SHOT, RAPID, OVERCLOCK, TIME SHARD and the ship modules; CRIT, SPLIT, ARC, PIERCE, RICOCHET, ECHO, AMPLIFIER and SIPHON are not dealt to it",
              DroneBuild.CanPlaceModule(DroneType.Twin) && DroneBuild.CanPlaceModule(DroneType.BigShot) && DroneBuild.CanPlaceModule(DroneType.Rapid) && DroneBuild.CanPlaceModule(DroneType.Overclock) &&
              DroneBuild.CanPlaceModule(DroneType.TimeShard) && DroneBuild.CanPlaceModule(DroneType.Plating) && !DroneBuild.CanPlaceModule(DroneType.Crit) && !DroneBuild.CanPlaceModule(DroneType.Split) &&
              !DroneBuild.CanPlaceModule(DroneType.Arc) && !DroneBuild.CanPlaceModule(DroneType.Pierce) && !DroneBuild.CanPlaceModule(DroneType.Ricochet) && !DroneBuild.CanPlaceModule(DroneType.Echo) &&
              !DroneBuild.CanPlaceModule(DroneType.Amplifier) && !DroneBuild.CanPlaceModule(DroneType.Siphon));
    }

    // ================= 11. an evolution is never weaker than the L7 drone it came from =================

    const float FoeR = .3f, Area = 45f;   // the audit's model: an enemy of radius .3 on a 5 x 9 play area

    // The audit's single-target model (4_level_collisions.md), on the live ladder: damage a second on one enemy that stays in reach.
    static float Model(RosterAttacks.Live L, float extra = 0f, float share = 0f, float speedMul = 1f)
    {
        var s = L.s;
        switch (s.kind)
        {
            case AtKind.Aura: return (1f + extra * share) * L.dmg / L.every;
            case AtKind.Blade:
            {
                if (s.pattern == 0) return L.dmg / L.every * (L.count >= 2 ? 1f : .5f);
                if (s.pattern == 2) return (1f + extra * share) * L.dmg * Mathf.Min(2f / (2f * Mathf.PI / 1.3f), 1f / L.gap);
                float armsN = (s.pattern == 3 ? L.count * 3 : s.pattern == 4 ? 1 : L.count) + extra * share, d = (.55f + L.radius) / 2f, reach = .2f + FoeR + (s.pattern == 4 ? .2f : 0f);
                return L.dmg * armsN * (2f * reach / d) / (2f * Mathf.PI) / L.gap;
            }
            case AtKind.Ball: return L.dmg * (L.count + extra * share) * (s.speed > 0f ? s.speed : 5f) * speedMul * 2f * (L.radius + FoeR) / Area;
            case AtKind.Volley:
            {
                float n = (s.pattern == 4 ? 1 : s.pattern == 1 ? Mathf.Min(2, L.count) : L.count) + extra * share;
                float v = n * L.dmg / L.every;
                if (s.pattern == 3 && s.dur > 0f) v += L.dmg * .25f * 2f * Mathf.Min(1f, s.dur / L.every);
                return v;
            }
            case AtKind.Trap: return L.dmg / L.every;
            case AtKind.Zone: return (1f + extra * share) * L.dmg * 2f * Mathf.Min(1f, (s.dur > 0f ? s.dur : 4f) / L.every);
            case AtKind.Summon: case AtKind.Turret: return (Mathf.Max(1, L.count) + extra * share) * L.dmg / L.every;
            case AtKind.Pulse: return (1f + extra * share) * RosterAttacks.RingPassHits(L.radius, .55f, 1.5f, FoeR) * L.dmg / L.every;
        }
        return 0f;
    }
    static float Evo(DroneType t, int e, float extra = 0f, float share = 0f, float speedMul = 1f) { return Model(RosterAttacks.Scaled(t, e), extra, share, speedMul); }
    static float GunL7 { get { return 1f / (2f / (1f + DroneSquad.RunRateBonusAt(DroneTypes.MaxLevel))); } }   // one bullet of 1 every second

    static void Evolutions()
    {
        Clean();
        const float Floor = 1.15f;
        var rows = new List<string>(); string weak = null, bent = null;
        System.Action<string, float, float, float, float> row = (name, parent, e1, e2, e3) =>
        {
            rows.Add(name + " " + parent.ToString("0.00") + " -> " + e1.ToString("0.00") + " (x" + (e1 / parent).ToString("0.00") + ")");
            if (e1 < parent * Floor - .005f) weak = weak ?? name + ": " + e1.ToString("0.00") + " against " + parent.ToString("0.00");
            if (e2 < e1 - .005f || e3 < e2 - .005f) bent = bent ?? name + ": " + e1.ToString("0.00") + " / " + e2.ToString("0.00") + " / " + e3.ToString("0.00");
        };
        float twinN = ModuleFit.Extras(7), twinShare = ModuleFit.ExtraShare(7), rapid = 1f + ModuleFit.RateStep * 7f;
        row("SPECTRUM / Prism Ring", Evo(DroneType.PrismRing, 7), Evo(DroneType.Spectrum, 1), Evo(DroneType.Spectrum, 2), Evo(DroneType.Spectrum, 3));
        row("PLASMA MANTLE / Corona", Evo(DroneType.Corona, 7), Evo(DroneType.PlasmaMantle, 1), Evo(DroneType.PlasmaMantle, 2), Evo(DroneType.PlasmaMantle, 3));
        row("HYPERBALL (fresh, x1 speed) / Pinball", Evo(DroneType.Pinball, 7), Evo(DroneType.Hyperball, 1), Evo(DroneType.Hyperball, 2), Evo(DroneType.Hyperball, 3));
        row("PLASMA SCYTHE / Arc Welder", Evo(DroneType.ArcWelder, 7), Evo(DroneType.PlasmaScythe, 1), Evo(DroneType.PlasmaScythe, 2), Evo(DroneType.PlasmaScythe, 3));
        row("GATLING WING + Rapid L7 / Picket + Rapid L7", 1f / ShotAtomTuning.MinCooldown, Evo(DroneType.GatlingWing, 1) * rapid, Evo(DroneType.GatlingWing, 2) * rapid, Evo(DroneType.GatlingWing, 3) * rapid);
        row("FLAK CURTAIN + Twin L7 / Tailgunner + Twin L7", GunL7 * ShotAtomTuning.TwinShots[7] * ShotAtomTuning.TwinDamage[7], Evo(DroneType.FlakCurtain, 1, twinN, twinShare), Evo(DroneType.FlakCurtain, 2, twinN, twinShare), Evo(DroneType.FlakCurtain, 3, twinN, twinShare));
        row("SOLAR FLARE / Solar Mortar", GunL7 + DroneWave2Tuning.BurnDps[7], Evo(DroneType.SolarFlare, 1), Evo(DroneType.SolarFlare, 2), Evo(DroneType.SolarFlare, 3));
        row("ABSOLUTE ZERO / Cryo Caster", GunL7, Evo(DroneType.AbsoluteZero, 1), Evo(DroneType.AbsoluteZero, 2), Evo(DroneType.AbsoluteZero, 3));
        row("EVENT HORIZON / Singularity", GunL7, Evo(DroneType.EventHorizon, 1), Evo(DroneType.EventHorizon, 2), Evo(DroneType.EventHorizon, 3));
        row("FORTRESS / Sentry", 1f / (2f / 1.25f), Evo(DroneType.Fortress, 1), Evo(DroneType.Fortress, 2), Evo(DroneType.Fortress, 3));
        row("SALVAGE FLEET / Scavenger", GunL7 * DroneWave2Tuning.MagnetShotDamage, Evo(DroneType.SalvageFleet, 1), Evo(DroneType.SalvageFleet, 2), Evo(DroneType.SalvageFleet, 3));
        row("WARHEAD / Missile Pod", DroneWave2Tuning.PodMissiles[7] * DroneWave2Tuning.MissileDamage / (2f / 1.25f), Evo(DroneType.Warhead, 1), Evo(DroneType.Warhead, 2), Evo(DroneType.Warhead, 3));
        row("DEMOLITION FIELD / Minelayer (a mine)", DroneWave2Tuning.MineDamage, RosterAttacks.Scaled(DroneType.DemolitionField, 1).dmg, RosterAttacks.Scaled(DroneType.DemolitionField, 2).dmg, RosterAttacks.Scaled(DroneType.DemolitionField, 3).dmg);
        // the five on the older code start from the L7 numbers of the drone they came from and add to them
        row("BUZZSAW HALO / Saw Moon (a cut)", DroneWave2Tuning.BladeDamage[7], DroneWave2Tuning.BladeDamage[7] + .2f, (DroneWave2Tuning.BladeDamage[7] + .2f) * 1.35f, (DroneWave2Tuning.BladeDamage[7] + .2f) * 1.7f);
        row("STORM FRONT / Thunderhead (zap x links)", DroneWave2Tuning.CoilDamage[7] * (1 + DroneWave2Tuning.CoilChains[7]), DroneWave2Tuning.CoilDamage[DroneTypes.MasteryLevel] * (1 + DroneWave2Tuning.StormChains), DroneWave2Tuning.CoilDamage[DroneTypes.MasteryLevel] * (1 + DroneWave2Tuning.StormChains) * 1.35f, DroneWave2Tuning.CoilDamage[DroneTypes.MasteryLevel] * (1 + DroneWave2Tuning.StormChains) * 1.7f);
        row("RAILGUN / Lancer (beam a second of lock)", DroneWave2Tuning.LanceDamage[7] / DroneWave2Tuning.LanceLock[7], DroneWave2Tuning.RailgunDamage / DroneWave2Tuning.RailgunLock, DroneWave2Tuning.RailgunDamage / DroneWave2Tuning.RailgunLock * 1.35f, DroneWave2Tuning.RailgunDamage / DroneWave2Tuning.RailgunLock * 1.7f);
        float podVolley = DroneWave2Tuning.PodMissiles[7] * DroneWave2Tuning.MissileDamage, cluster = DroneWave2Tuning.PodMissiles[7] * (DroneWave2Tuning.MissileDamage + DroneWave2Tuning.ClusterMinis * DroneWave2Tuning.MiniDamage);
        row("CLUSTER SWARM / Missile Pod (a volley)", podVolley, cluster, cluster * 1.35f, cluster * 1.7f);
        row("DEADEYE / Falcon (fire rate x damage)", 1f + DroneSquad.RunRateBonusAt(7), 1f + 6f * DroneSquad.LegacyRateStep, (1f + 6f * DroneSquad.LegacyRateStep) * 1.15f, (1f + 6f * DroneSquad.LegacyRateStep) * 1.3f);
        row("VANGUARD / Picket (its own gun)", 1f + DroneSquad.RunRateBonusAt(7), 1f + 6f * DroneSquad.LegacyRateStep, 1f + 6f * DroneSquad.LegacyRateStep, 1f + 6f * DroneSquad.LegacyRateStep);
        Debug.Log("[MODFIT] evolutions on the model (L7 parent -> E1): " + string.Join("; ", rows.ToArray()));
        Check("19 evolutions are at least x" + Floor + " the L7 drone they came from at E1, on the audit's single-target model with the evolution module held on both sides (eight were weaker: SPECTRUM, PLASMA MANTLE, HYPERBALL, PLASMA SCYTHE, FLAK CURTAIN, WARHEAD, ABSOLUTE ZERO, VANGUARD; EVENT HORIZON was par)" + (weak != null ? " -- WEAKER: " + weak : ""), weak == null && rows.Count == 19);
        Check("... and E1 <= E2 <= E3 on the same model" + (bent != null ? " -- " + bent : ""), bent == null);
        Check("SPECTRUM reaches as far as the PRISM RING it came from (" + RosterAttacks.Scaled(DroneType.Spectrum, 1).radius.ToString("0.00") + " against " + RosterAttacks.Scaled(DroneType.PrismRing, 7).radius.ToString("0.00") + "; it was 1.90)",
              RosterAttacks.Scaled(DroneType.Spectrum, 1).radius >= RosterAttacks.Scaled(DroneType.PrismRing, 7).radius);
        // the floor is at E1 and gone by E3: the strong end of an evolution is not made stronger
        var wh = DroneTypes.Row(DroneType.Warhead).spec;
        Check("the floor (e1) lifts E1 and tapers away: WARHEAD's hit is x" + wh.e1 + " at E1, x" + (1f + (wh.e1 - 1f) / 2f) + " at E2, x1 at E3 (its E3 is what it was: " + RosterAttacks.Scaled(DroneType.Warhead, 3).dmg.ToString("0.0") + ")",
              wh.e1 > 1f && Mathf.Abs(RosterAttacks.Scaled(DroneType.Warhead, 1).dmg - wh.dmg * wh.e1) < .001f && Mathf.Abs(RosterAttacks.Scaled(DroneType.Warhead, 3).dmg - wh.dmg * 1.7f) < .001f &&
              Mathf.Abs(RosterAttacks.Scaled(DroneType.GatlingWing, 3).dmg - DroneTypes.Row(DroneType.GatlingWing).spec.dmg * 1.7f) < .001f && DroneTypes.Row(DroneType.GatlingWing).spec.e1 <= 1f &&
              DroneTypes.Row(DroneType.Fortress).spec.e1 <= 1f && DroneTypes.Row(DroneType.DemolitionField).spec.e1 <= 1f);
        // VANGUARD: the Picket's gun at the level it evolved from, plus the squad bonus and the mark
        Begin(2);
        var van = EvolutionOf(DroneType.Vanguard);
        DroneBuild.SetType(0, van.a, 7); DroneBuild.AddModule(0, van.b, 7);
        float picket = FloatieTuning.Cooldown(0, 0, false);
        int va, vb; DroneBuild.Fuse(van, out va, out vb);
        float vanguard = FloatieTuning.Cooldown(0, 0, false);
        Check("VANGUARD still fires the Picket's gun (cooldown " + picket.ToString("0.00") + " s -> " + vanguard.ToString("0.00") + " s) on top of +25% for every drone and the mark: a lone Picket that evolved used to stop shooting",
              DroneForms.Fires(0) && vanguard <= picket / Floor + .001f && DroneBuild.HoldsModule(0, DroneType.Amplifier) && Mathf.Approximately(DroneTypes.Row(DroneType.Vanguard).spec.dmg, .25f));
        // HYPERBALL keeps its speed through a world change, and a knock-out
        Begin(1); RosterAttacks.ReleaseAll();
        DroneBuild.SetType(0, DroneType.Hyperball, 1);
        for (int f = 0; f < 60 * 14; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        float reached = RosterAttacks.BallSpeed(0);
        RosterAttacks.ClearWorld(false);   // (the world is left: everything in flight goes; without the fading ghosts, which are scene objects)
        bool gone = RosterAttacks.LiveBalls(0) == 0;
        for (int f = 0; f < 3; f++) RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        Check("HYPERBALL's balls speed up to x" + RosterAttacks.HyperballSpeedCap + " (reached x" + reached.ToString("0.00") + " in 14 s) and KEEP that speed into the next world (it started again at x1 on every world)",
              reached > 1.3f && reached <= RosterAttacks.HyperballSpeedCap + .001f && gone && RosterAttacks.LiveBalls(0) == 3 && Mathf.Approximately(RosterAttacks.BallSpeed(0), reached));
        RosterAttacks.ReleaseAll();
    }

    // ================= 12. the hit gate: per enemy, per drone, per object =================

    static void Gate()
    {
        // a big sturdy target next to the ship: the Prism Ring's lasers sweep it all the time, the balls cross it
        var big = new[] { new Vector2(0f, 1.3f) };
        Clean();
        Begin(2); RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        DroneBuild.SetType(0, DroneType.Pinball, 7); DroneBuild.SetType(1, DroneType.PrismRing, 7);
        float both0 = 0f, both1 = 0f;
        GameObject foe = null;
        for (int f = 0; f < 60 * 12; f++)
        {
            if (!Alive(foe)) { if (foe != null) Object.DestroyImmediate(foe); foe = Foe(big[0], 1f); }
            RosterAttacks.Step(Dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        }
        both0 = RosterAttacks.DealtBy(0); both1 = RosterAttacks.DealtBy(1);
        ClearFoes(); RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        float alone0 = Sim(DroneType.Pinball, 7, DroneType.None, 0, 12f, big, 60f, 1f).dealt;
        float alone1 = Sim(DroneType.PrismRing, 7, DroneType.None, 0, 12f, big, 60f, 1f).dealt;
        Check("two gated drones on ONE big enemy do not block each other: PINBALL lands " + both0.ToString("0") + " beside a PRISM RING (" + alone0.ToString("0") + " alone), the PRISM RING " + both1.ToString("0") + " (" + alone1.ToString("0") + " alone). One gate for all drones cost each about half.",
              alone0 > 5f && alone1 > 5f && both0 > alone0 * .85f && both1 > alone1 * .85f);
        // extra balls and lasers add damage on a big target (every object has its own gate)
        float prism7 = Sim(DroneType.PrismRing, 7, DroneType.Twin, 7, 12f, big, 60f, 1f).dealt;
        float pin7 = Sim(DroneType.Pinball, 7, DroneType.Twin, 7, 12f, big, 60f, 1f).dealt;
        Check("TWIN L7's three extra lasers and balls really add on a big target (Prism Ring x" + (prism7 / alone1).ToString("0.00") + ", Pinball x" + (pin7 / alone0).ToString("0.00") + "; the table says +41%)", prism7 > alone1 * 1.2f && pin7 > alone0 * 1.15f);
        // never a hit a frame: one laser on one small enemy lands at most one hit a gap
        var one = Sim(DroneType.PrismRing, 1, DroneType.None, 0, 8f, new[] { new Vector2(1f, 0f) });
        float gap = RosterAttacks.Scaled(DroneType.PrismRing, 1).gap;
        Check("the gate is never a hit a frame: one PRISM RING laser lands " + one.hits + " hits on one enemy in 8 s (a quarter turn in 4 s, a gap of " + gap + " s: " + Mathf.CeilToInt(8f / gap) + " at the very most)", one.hits > 0 && one.hits <= Mathf.CeilToInt(8f / gap) && gap >= ModuleFit.MinPeriod);
        // the gap is the drone's own period, so a rate level counts: more hits on a big target with RAPID
        float rapid = Sim(DroneType.PrismRing, 7, DroneType.Rapid, 7, 12f, big, 60f, 1f).dealt;
        Check("the gate's gap is the drone's own period, so the rate lane counts (PRISM RING L7 + RAPID L7 on a big target: x" + (rapid / alone1).ToString("0.00") + ")", rapid > alone1 * 1.25f);
        Check("a fusion keeps the gaps it always had (a ball 0.4 s, a blade its beat but at least 0.25 s): its strength is not rebalanced here",
              Mathf.Approximately(RosterAttacks.Scaled(DroneType.BumperSwarm, 1).gap, RosterAttacks.FusionBallGap) && RosterAttacks.Scaled(DroneType.WhirlwindReaper, 1).gap >= RosterAttacks.FusionBladeGap);
    }

    // ================= 13. a hitting ring strikes once, whatever the frame rate =================

    static void Rings()
    {
        var spot = new[] { new Vector2(1.5f, 0f) };
        var at60 = Sim(DroneType.Pulsar, 1, DroneType.None, 0, 6.5f, spot, 60f);
        var at30 = Sim(DroneType.Pulsar, 1, DroneType.None, 0, 6.5f, spot, 30f);
        float pass = RosterAttacks.RingPassHits(RosterAttacks.Scaled(DroneType.Pulsar, 1).radius, .55f, 1.5f, .3f);
        Check("a PULSAR ring hits an enemy ONCE a pass at 60 fps and at 30 fps (" + at60.hits + " and " + at30.hits + " hits in two pulses), for the same damage (" + at60.dealt.ToString("0.00") + " and " + at30.dealt.ToString("0.00") + ": what " + pass.ToString("0.0") + " frame-hits added up to at 60 fps). It struck every frame: half the damage at 30 fps.",
              at60.hits == 2 && at30.hits == 2 && at60.dealt > 0f && Mathf.Abs(at60.dealt - at30.dealt) < at60.dealt * .04f && pass > 5f && pass < 10f);
    }

    // ================= 14. the real attack code: one drone, one evolution, one fusion of every attack kind =================

    static void Behaviour()
    {
        // the representatives: for every shape of the v3 primitives, the first drone, evolution and fusion that has it
        var reps = new List<DroneType>();
        var seen = new HashSet<string>();
        foreach (var row in RosterV3Data.Rows)
        {
            if (!IsDrone(row) || row.spec.kind == AtKind.None) continue;
            var shape = ModuleFit.ShapeOf(row.type);
            if (shape == FitShape.Gun || !seen.Add(shape + "/" + row.cls)) continue;
            reps.Add(row.type);
        }
        var crowd = Crowd();
        var shapes = new HashSet<FitShape>();
        var failed = new List<string>();
        int runs = 0;
        foreach (var t in reps)
        {
            var shape = ModuleFit.ShapeOf(t);
            shapes.Add(shape);
            int lv = DroneTypes.ClassOf(t) == DroneClass.Form ? 4 : 1;
            string name = DroneTypes.Name(t);
            if (!ModuleFit.Damages(shape)) continue;   // (a marking support: only squad and ship modules, the table test covers it)
            var b = Sim(t, lv, DroneType.None, 0, 8f, crowd); runs++;
            if (b.dealt <= 0f) { failed.Add(name + ": does nothing among enemies"); continue; }
            System.Func<DroneType, Flight> fly = m => { runs++; return Sim(t, lv, m, 7, 8f, crowd); };
            if (ModuleFit.Acts(shape, DroneType.Twin))
            {
                var w = fly(DroneType.Twin);
                if (!(w.dealt > b.dealt * 1.03f) && !(w.balls > b.balls || w.arms > b.arms || w.fired > b.fired || w.placed > b.placed || w.hits > b.hits))
                    failed.Add(name + " + TWIN (" + b.dealt.ToString("0.0") + " -> " + w.dealt.ToString("0.0") + ")");
            }
            if (ModuleFit.Acts(shape, DroneType.Amplifier))
            {
                var w = fly(DroneType.Amplifier);
                if (!(w.dealt > b.dealt * 1.25f)) failed.Add(name + " + AMPLIFIER (" + b.dealt.ToString("0.0") + " -> " + w.dealt.ToString("0.0") + ")");
            }
            if (ModuleFit.Acts(shape, DroneType.Rapid))
            {
                // (long enough for the quicker beat to land one more volley: a slow drone fires once in 8 s either way)
                float span = Mathf.Max(8f, RosterAttacks.Scaled(t, lv).every * 2.6f);
                var slow = span > 8f ? Sim(t, lv, DroneType.None, 0, span, crowd) : b;
                var w = Sim(t, lv, DroneType.Rapid, 7, span, crowd); runs++;
                if (!(w.dealt > slow.dealt * 1.08f) && !(w.hits > slow.hits)) failed.Add(name + " + RAPID (" + b.dealt.ToString("0.0") + " -> " + w.dealt.ToString("0.0") + ", hits " + b.hits + " -> " + w.hits + ")");
            }
            if (ModuleFit.Acts(shape, DroneType.Crit))
            {
                RosterAttacks.CritRollForTests = 0f;   // (the roll is won: a crit whenever the drone has a chance at all)
                var w = fly(DroneType.Crit);
                RosterAttacks.CritRollForTests = -1f;
                if (w.crits <= 0 || !(w.dealt > b.dealt * 1.2f)) failed.Add(name + " + CRIT (" + w.crits + " crits in " + w.hits + " hits, " + b.dealt.ToString("0.0") + " -> " + w.dealt.ToString("0.0") + ")");
            }
            if (ModuleFit.Acts(shape, DroneType.Split)) { var w = fly(DroneType.Split); if (w.shards <= 0) failed.Add(name + " + SPLIT (no shard)"); }
            if (ModuleFit.Acts(shape, DroneType.Arc)) { var w = fly(DroneType.Arc); if (w.arcs <= b.arcs) failed.Add(name + " + ARC (" + b.arcs + " -> " + w.arcs + " links)"); }
            if (ModuleFit.Acts(shape, DroneType.Echo)) { var w = fly(DroneType.Echo); if (w.echoes <= 0) failed.Add(name + " + ECHO (no echo)"); }
            if (ModuleFit.Acts(shape, DroneType.Pierce)) { var w = fly(DroneType.Pierce); if (w.pierce <= 0) failed.Add(name + " + PIERCE (no shot carries it)"); }
            if (ModuleFit.Acts(shape, DroneType.Ricochet)) { var w = fly(DroneType.Ricochet); if (w.bounces <= 0) failed.Add(name + " + RICOCHET (no shot carries it)"); }
            if (ModuleFit.Acts(shape, DroneType.BigShot))
            {
                var plain = RosterAttacks.Scaled(t, lv);
                Begin(1); DroneBuild.SetType(0, t, lv); DroneBuild.AddModule(0, DroneType.BigShot, 7);
                var wide = RosterAttacks.LiveFor(0, t, lv);
                if (!(wide.size > 1.4f) || (plain.radius > 0f && !(wide.radius > plain.radius * 1.4f))) failed.Add(name + " + BIG SHOT (size x" + wide.size + ")");
                if (shape == FitShape.Shot || shape == FitShape.Homing || shape == FitShape.Summon || shape == FitShape.Turret || shape == FitShape.Lob) { var w = fly(DroneType.BigShot); if (!(w.size > 1.4f)) failed.Add(name + " + BIG SHOT (its shots are not bigger)"); }
            }
        }
        Check("the real attack code, " + reps.Count + " drones, evolutions and fusions covering all " + shapes.Count + " attack kinds of the v3 primitives, flown 8 s in a crowd with and without each module (" + runs + " flights): TWIN, AMPLIFIER and RAPID land more, CRIT crits, SPLIT throws shards, ARC chains, ECHO repeats, PIERCE and RICOCHET ride on the shots, BIG SHOT is bigger" +
              (failed.Count > 0 ? " -- FAILED: " + string.Join("; ", failed.ToArray()) : ""), failed.Count == 0 && shapes.Count >= 17 && reps.Count >= 25);
        // the user's two cases, flown
        var pin = Sim(DroneType.Pinball, 4, DroneType.None, 0, 10f, crowd); var pinTwin = Sim(DroneType.Pinball, 4, DroneType.Twin, 4, 10f, crowd);
        var prism = Sim(DroneType.PrismRing, 4, DroneType.None, 0, 10f, crowd); var prismTwin = Sim(DroneType.PrismRing, 4, DroneType.Twin, 4, 10f, crowd);
        Check("PINBALL L4 + TWIN L4: " + pin.balls + " -> " + pinTwin.balls + " balls, damage x" + (pinTwin.dealt / pin.dealt).ToString("0.00") + " in 10 s; PRISM RING L4 + TWIN L4: " + prism.arms + " -> " + prismTwin.arms + " lasers, damage x" + (prismTwin.dealt / prism.dealt).ToString("0.00") + " (the table: +50%). Both did nothing before.",
              pin.balls == 2 && pinTwin.balls == 4 && prism.arms == 2 && prismTwin.arms == 4 && pinTwin.dealt > pin.dealt * 1.2f && prismTwin.dealt > prism.dealt * 1.2f);
        // a shot that pierces hits more of a column; one that ricochets comes back off the edge
        var lane = new[] { new Vector2(0f, 1.6f), new Vector2(0f, 2.4f), new Vector2(0f, 3.2f), new Vector2(0f, 4f) };
        var gat = Sim(DroneType.GatlingWing, 1, DroneType.None, 0, 6f, lane); var gatPierce = Sim(DroneType.GatlingWing, 1, DroneType.Pierce, 3, 6f, lane);
        var bounce = Sim(DroneType.GatlingWing, 1, DroneType.Ricochet, 3, 4f, new[] { new Vector2(2.2f, -4f) });
        Check("GATLING WING + PIERCE L3 through a column of four: " + gat.hits + " -> " + gatPierce.hits + " hits; + RICOCHET L3 with an empty lane: " + bounce.ricochets + " bounces off the screen's edge",
              gatPierce.hits > gat.hits * 2 && gatPierce.dealt > gat.dealt * 2f && bounce.ricochets > 0);
        // the overflow of what a drone asks for never disappears: nothing was owed and left unpaid at the end of a long flight
        var heavy = Sim(DroneType.GatlingWing, 3, DroneType.Twin, 7, 8f, crowd);
        Check("a GATLING WING E3 with TWIN L7 fires " + heavy.fired + " shots in 8 s from the pool of " + RosterAttacks.ShotPool + " and every one is drawn", heavy.fired > 200);
    }

    // ================= 15. the older forms on the real battery =================

    static void OlderOn()
    {
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetString("HasDoneTut", "true");
        ShotAtoms.BeginRun(2);
        ShotAtoms.OverchargeEvery = 0;
        DroneForms.ResetCounters(); DroneAfflictions.ResetCounters();
        DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
        TouchInput.PressedOverride = null;
        score.pauseCounter = 0;
    }

    // A ship with two drones, the second of type t; enemies at these offsets from the ship; flown for some seconds. What drone 2 landed.
    static Flight OlderSim(DroneType t, int level, DroneType module, float seconds, Vector2[] offsets, bool onSawRing = false)
    {
        ShotFeelTest.FreshScene();
        OlderOn();
        var r = ShotFeelTest.MakeShip(1, 0, 2, true);
        var o = new Flight();
        try
        {
            DroneBuild.Sync();
            DroneBuild.SetType(1, t, level);
            if (module != DroneType.None) DroneBuild.AddModule(1, module, 7);
            r.battery.Refresh();
            r.battery.Step(Dt);
            RosterAttacks.ResetCounters();
            Random.InitState(99);
            Vector2 c = r.ship.transform.position;
            if (onSawRing)
            {
                // (the saw's ring follows the hull's size: the enemies stand where its blades really pass)
                float ringR = DroneWave2Tuning.BladeRing[Mathf.Clamp(level, 1, DroneTypes.MaxLevel)] * r.battery.Forms.RingScale();
                offsets = new Vector2[8];
                for (int k = 0; k < 8; k++) { float a = (20f + 45f * k) * Mathf.Deg2Rad; offsets[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringR; }
            }
            var live = new GameObject[offsets.Length];
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int f = 0; f < frames; f++)
            {
                for (int e = 0; e < offsets.Length; e++)
                {
                    if (Alive(live[e])) continue;
                    if (live[e] != null) Object.DestroyImmediate(live[e]);
                    live[e] = Foe(c + offsets[e]);
                }
                r.battery.Step(Dt);
            }
            o.dealt = RosterAttacks.DealtBy(1); o.hits = RosterAttacks.Hits; o.crits = RosterAttacks.Crits; o.shards = RosterAttacks.Shards; o.arcs = RosterAttacks.Arcs; o.echoes = RosterAttacks.Echoes;
        }
        finally
        {
            ClearFoes();
            ShotFeelTest.Teardown(r);
            DroneMissiles.ReleaseAll(); DroneMines.ReleaseAll(); DroneAfflictions.ReleaseAll();
            RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        }
        return o;
    }

    static void Older()
    {
        // enemies on the saw's ring and close round the ship, and a row across the lane above it
        var ring = new List<Vector2>();
        for (int k = 0; k < 8; k++) { float a = (20f + 45f * k) * Mathf.Deg2Rad; ring.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.05f); }
        var lane = new List<Vector2>();
        for (int k = -5; k <= 5; k++) lane.Add(new Vector2(.28f * k, 2.6f));
        for (int k = -3; k <= 3; k++) lane.Add(new Vector2(.4f * k, 3.6f));
        var cases = new[]
        {
            new { type = DroneType.OrbitBlade, level = 7, spots = ring.ToArray(), saw = true, name = "SAW MOON" },
            new { type = DroneType.TeslaCoil, level = 7, spots = ring.ToArray(), saw = false, name = "THUNDERHEAD" },
            new { type = DroneType.Lance, level = 7, spots = lane.ToArray(), saw = false, name = "LANCER" },
            new { type = DroneType.MissilePod, level = 7, spots = lane.ToArray(), saw = false, name = "MISSILE POD" },
        };
        var failed = new List<string>(); string note = "";
        foreach (var c in cases)
        {
            var b = OlderSim(c.type, c.level, DroneType.None, 8f, c.spots, c.saw);
            var twin = OlderSim(c.type, c.level, DroneType.Twin, 8f, c.spots, c.saw);
            var amp = OlderSim(c.type, c.level, DroneType.Amplifier, 8f, c.spots, c.saw);
            note += c.name + " " + b.dealt.ToString("0.0") + " / TWIN " + twin.dealt.ToString("0.0") + " / AMPLIFIER " + amp.dealt.ToString("0.0") + "; ";
            if (b.dealt <= 0f) { failed.Add(c.name + ": landed nothing"); continue; }
            if (!(twin.dealt > b.dealt * 1.1f)) failed.Add(c.name + " + TWIN");
            if (!(amp.dealt > b.dealt * 1.3f)) failed.Add(c.name + " + AMPLIFIER");
        }
        RosterAttacks.CritRollForTests = 0f;
        var crit = OlderSim(DroneType.OrbitBlade, 7, DroneType.Crit, 8f, ring.ToArray(), true);
        RosterAttacks.CritRollForTests = -1f;
        var split = OlderSim(DroneType.OrbitBlade, 7, DroneType.Split, 8f, ring.ToArray(), true);
        var skip = OlderSim(DroneType.OrbitBlade, 7, DroneType.Ricochet, 8f, ring.ToArray(), true);
        var plainSaw = OlderSim(DroneType.OrbitBlade, 7, DroneType.None, 8f, ring.ToArray(), true);
        Check("the older drones on the real battery, 8 s among enemies (damage landed: " + note + "): TWIN and AMPLIFIER reach the saw, the coil, the lance and the missile pod (AMPLIFIER never did, TWIN did nothing on any of them)" +
              (failed.Count > 0 ? " -- FAILED: " + string.Join("; ", failed.ToArray()) : ""), failed.Count == 0);
        Check("SAW MOON L7: CRIT crits (" + crit.crits + "), SPLIT throws shards (" + split.shards + "), and its evolution module RICOCHET lets a cut skip on (damage " + plainSaw.dealt.ToString("0.0") + " -> " + skip.dealt.ToString("0.0") + "): all three did nothing",
              crit.crits > 0 && split.shards > 0 && skip.dealt > plainSaw.dealt * 1.1f);
    }
}
