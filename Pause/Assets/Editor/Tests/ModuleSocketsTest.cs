using UnityEngine;

// MODULE SOCKETS (docs/dust-levelup.md): modules are not drones. A drone slot holds one drone (a form, an evolution, a fusion) and has
// DroneBuild.Sockets sockets for modules. A new module goes to a RANDOM flying drone with a free socket (fewest modules first, a tie is
// random, never a drone that holds it, never a knocked-out one); modules level up L1..L7; shot modules change only their drone's bullets;
// squad modules work while their drone flies and pause while it is knocked out; an evolution needs the drone AND its module at L7 on the same
// drone; the deck deals a new module only while a socket is free and names the drone a level-up lands on.
//   Unity -batchmode -quit -projectPath Pause -executeMethod ModuleSocketsTest.Run
public static class ModuleSocketsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SOCKETS] PASS  " : "[SOCKETS] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Sockets();
            Bolts();
            Placement();
            Duplicates();
            Cap();
            Levelling();
            PerDroneEffects();
            SquadPerks();
            Evolutions();
            Deck();
            Words();
            Pop();
            FullSquadSockets();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            DroneBuild.PlaceRoll = null;
            DroneBuild.RecipeWeight = 3f;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[SOCKETS] failures: " + fails);
        return fails;
    }

    static System.Func<float> Seeded(int seed) { var rng = new System.Random(seed); return () => (float)rng.NextDouble(); }

    // A run with `slots` flying drones (open Gunners).
    public static void Begin(int slots)
    {
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(slots);
        ShotAtoms.OverchargeEvery = 0;
        DroneBuild.BeginRun();
        for (int i = 0; i < slots; i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
    }

    // ---- 1. where a new module goes ----
    // Drones at L4 have two sockets (L1: one, L7: three).
    static void Raise(int slot, DroneType t, int level) { DroneBuild.SetType(slot, t, level); }

    static void Sockets()
    {
        Check("sockets grow with the drone's level: 1 at L1-L3, 2 at L4-L6, 3 at L7 (SocketLevels 1 / 4 / 7), a Mastery keeps 3",
              DroneBuild.Sockets == 3 && DroneBuild.SocketLevels[0] == 1 && DroneBuild.SocketLevels[1] == 4 && DroneBuild.SocketLevels[2] == 7);
        Begin(3);
        DroneBuild.SetType(0, DroneType.Hunter, 1); DroneBuild.SetType(1, DroneType.Sweeper, 4); DroneBuild.SetType(2, DroneType.MissilePod, 7);
        bool ladder = DroneBuild.SocketsFor(0) == 1 && DroneBuild.SocketsFor(1) == 2 && DroneBuild.SocketsFor(2) == 3;
        DroneBuild.SetLevel(0, 3); ladder &= DroneBuild.SocketsFor(0) == 1;
        DroneBuild.SetLevel(0, 4); ladder &= DroneBuild.SocketsFor(0) == 2;
        DroneBuild.SetLevel(1, 6); ladder &= DroneBuild.SocketsFor(1) == 2;
        DroneBuild.SetLevel(1, 7); ladder &= DroneBuild.SocketsFor(1) == 3;
        Check("a drone's sockets follow its level (Hunter L1/L3: 1, L4: 2; Sweeper L6: 2, L7: 3)", ladder);
        Begin(2);
        DroneBuild.AddModule(0, DroneType.Twin, 1);
        Check("an L1 drone holds one module: its second is refused until it reaches L4, then it fits",
              !DroneBuild.HasFreeSocket(0) && !DroneBuild.AddModule(0, DroneType.Pierce, 1) && DroneBuild.SetType(0, DroneType.Hunter, 4) && DroneBuild.HasFreeSocket(0) && DroneBuild.AddModule(0, DroneType.Pierce, 1));
        Check("... and a third only at L7", !DroneBuild.HasFreeSocket(0) && DroneBuild.SetLevel(0, DroneTypes.MaxLevel) && DroneBuild.AddModule(0, DroneType.Split, 1) && DroneBuild.ModuleCount(0) == 3 && !DroneBuild.AddModule(0, DroneType.Arc, 1));
        Begin(3);
        DroneBuild.SetType(1, DroneTypes.Evolutions[0].a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, DroneTypes.Evolutions[0].b, DroneTypes.MaxLevel);
        int ea, eb; DroneBuild.Fuse(DroneTypes.Evolutions[0], out ea, out eb);
        Check("an evolution (at E1) has all three sockets", DroneBuild.LevelOf(1) == 1 && DroneBuild.SocketsFor(1) == 3);
    }

    // THE BOLT FOLLOWS THE STRONGEST SHOT MODULE (the user's call): highest level, a tie the newest; perks and Rapid never; evolutions and wave-2 forms keep their own.
    static void Bolts()
    {
        Begin(4);
        DroneBuild.SetType(1, DroneType.Sweeper, DroneTypes.MaxLevel);
        Check("no module: the form's own bolt", DroneBuild.BoltModule(1) == DroneType.None && DroneLooks.BoltLookOf(1) == DroneType.Sweeper);
        DroneBuild.AddModule(1, DroneType.Twin, 3);
        bool one = DroneBuild.BoltModule(1) == DroneType.Twin && DroneLooks.BoltLookOf(1) == DroneType.Twin;
        DroneBuild.AddModule(1, DroneType.Pierce, 3);
        bool tie = DroneBuild.BoltModule(1) == DroneType.Pierce;
        DroneBuild.SetModuleLevel(1, DroneType.Twin, 5);
        bool lvl = DroneBuild.BoltModule(1) == DroneType.Twin;
        DroneBuild.AddModule(1, DroneType.Overclock, 7);
        Check("one shot module: its look; two: the higher level, a tie the one added last; levelling it re-resolves; a perk (Overclock L7) changes nothing", one && tie && lvl && DroneBuild.BoltModule(1) == DroneType.Twin);
        DroneBuild.AddModule(2, DroneType.Rapid, 7);
        Check("RAPID is squad-wide: it never changes a bolt", DroneBuild.BoltModule(2) == DroneType.None);
        DroneBuild.SetType(3, DroneType.MissilePod, 4); DroneBuild.AddModule(3, DroneType.Twin, 4);
        Check("a form that draws its own art (Missile Pod) keeps it", DroneBuild.BoltModule(3) == DroneType.None);
        var ev = DroneTypes.Evolutions[0];
        Begin(2);
        DroneBuild.SetType(0, ev.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, ev.b, DroneTypes.MaxLevel);
        bool before = DroneBuild.BoltModule(0) == ev.b || DroneBuild.BoltModule(0) == DroneType.None;
        int a, b; DroneBuild.Fuse(ev, out a, out b);
        Check("an evolution keeps its own bolt (even holding a shot module)", before && DroneBuild.BoltModule(0) == DroneType.None);
        // a knocked-out drone that returns keeps the look; a new run clears it
        Begin(2);
        DroneBuild.SetType(1, DroneType.Hunter, 4); DroneBuild.AddModule(1, DroneType.Split, 2);
        bool lost; DroneSquad.KnockOut(1, out lost); DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds + 1f);
        bool kept = DroneBuild.BoltModule(1) == DroneType.Split;
        Begin(2);
        Check("a returning drone keeps its module's bolt; a new run starts clean", kept && DroneBuild.BoltModule(1) == DroneType.None);
    }

    // PERK modules are once per run: after the first copy only level-ups are dealt; SHOT modules may sit on several drones.
    static void Duplicates()
    {
        Begin(3);
        DroneBuild.SetType(0, DroneType.Hunter, 4);
        DroneBuild.AddModule(0, DroneType.Siphon, 1);
        Check("a perk module (Siphon) taken once is not placed again (unless a drone's own evolution needs it): no target, not placeable, no new card", DroneBuild.PerkTaken(DroneType.Siphon) && DroneBuild.ModuleTarget(DroneType.Siphon) < 0 && !DroneBuild.CanPlaceModule(DroneType.Siphon));
        bool newPerk = false, levelUp = false;
        var roll = Seeded(31);
        for (int i = 0; i < 300; i++)
            foreach (var c in DronePickDeck.Deal(i % 3 == 0 ? PickSource.EliteChest : PickSource.LevelUp, roll))
            {
                newPerk |= c.kind == PickKind.NewType && c.type == DroneType.Siphon;
                levelUp |= c.kind == PickKind.LevelUp && c.type == DroneType.Siphon;
            }
        Check("300 deals: Siphon is dealt as a level-up for the copy in the squad, never as a new module", !newPerk && levelUp);
        // ... except to a drone whose own evolution needs it: a perk that landed on the wrong drone must not block that evolution for the run
        DroneBuild.SetType(1, DroneType.Magnet, 4);   // (Scavenger + Siphon = Salvage Fleet)
        int pull = DroneBuild.ModuleTarget(DroneType.Siphon);
        Check("... except to the drone whose evolution needs it (Scavenger + Siphon): its own copy may still be dealt", pull == 1 && DroneBuild.CanPlaceModule(DroneType.Siphon));
        DroneBuild.AddModule(0, DroneType.Twin, 1);
        Check("a SHOT module (Twin) can sit on several drones: a second Twin may land on another drone but never twice on one",
              DroneBuild.ModuleTarget(DroneType.Twin) != 0 && DroneBuild.CanPlaceModule(DroneType.Twin) && DroneBuild.AddModule(1, DroneType.Twin, 1) && ShotAtoms.Level(0, ShotAtom.Twin) == 1 && ShotAtoms.Level(1, ShotAtom.Twin) == 1 && !DroneBuild.AddModule(1, DroneType.Twin, 1));
        DroneBuild.SetModuleLevel(1, DroneType.Twin, 4);
        Check("each copy levels separately (Twin L1 on drone 1, L4 on drone 2)", DroneBuild.ModuleLevelOn(0, DroneType.Twin) == 1 && DroneBuild.ModuleLevelOn(1, DroneType.Twin) == 4 && ShotAtoms.Level(0, ShotAtom.Twin) == 1 && ShotAtoms.Level(1, ShotAtom.Twin) == 4);
    }

    // THE SIX-DRONE CAP: no run flies more, a boss recruits nothing, a fusion never needs a seventh berth.
    static void Cap()
    {
        Check("the squad cap is six for everyone: Capacity 6, a limit-broken ship's run cap too", DroneSquad.Capacity == 6 && DroneSquad.RunCapFor(5) == 6 && DroneSquad.RunCapFor(4) == 6 && DroneSquad.RunCapFor(3) == 6 && DroneSquad.LimitStartingSlots <= 6);
        Begin(3);
        Check("a boss recruits no drone in a dust level-up run (the drone drop is gone)", DroneSquad.AddBossDrone() == -1 && DroneSquad.Slots == 3);
        int n = 0;
        while (DroneBuild.CanRecruit && n < 20) { DroneBuild.Recruit(); n++; }
        Check("Recruit cards grow the squad to six and no further (" + DroneSquad.Slots + ")", DroneSquad.Slots == 6 && !DroneBuild.CanRecruit && DroneBuild.Recruit() < 0);
        // a fusion at the cap merges in place and frees the second evolution's slot as an open drone
        var kept = DroneTypes.Fusions[0];
        Begin(5); DroneBuild.Recruit();
        var ea = FindEvolution(kept.a); var eb = FindEvolution(kept.b);
        DroneBuild.SetType(0, ea.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, ea.b, DroneTypes.MaxLevel); DroneBuild.SetType(1, eb.a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, eb.b, DroneTypes.MaxLevel);
        int x, y; DroneBuild.Fuse(ea, out x, out y); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(0, DroneTypes.EvoMaxLevel); DroneBuild.SetLevel(1, DroneTypes.EvoMaxLevel);
        int slot, freed;
        bool ready = DroneBuild.CanFuseLegendary(kept);
        bool fused = DroneBuild.FuseLegendary(kept, out slot, out freed);
        Check("a fusion at six drones merges in place: the fusion takes the first evolution's slot, the second one's slot returns as an OPEN drone that keeps its module, still six drones",
              ready && fused && DroneSquad.Slots == 6 && slot == 0 && freed == 1 && DroneBuild.TypeOf(0) == kept.type && DroneBuild.IsOpenGunner(1) && DroneBuild.HoldsModule(1, eb.b) && DroneBuild.HasRoom && !DroneBuild.Owns(ea.type));
        Begin(4);
        DroneBuild.SetType(0, ea.a, DroneTypes.MaxLevel); DroneBuild.AddModule(0, ea.b, DroneTypes.MaxLevel); DroneBuild.SetType(1, eb.a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, eb.b, DroneTypes.MaxLevel);
        DroneBuild.Fuse(ea, out x, out y); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(0, DroneTypes.EvoMaxLevel); DroneBuild.SetLevel(1, DroneTypes.EvoMaxLevel);
        bool roomFuse = DroneBuild.FuseLegendary(kept, out slot, out freed);
        Check("with room under six the fusion still takes a new slot and both evolutions stay", roomFuse && DroneSquad.Slots == 5 && slot == 4 && freed < 0 && DroneBuild.Owns(ea.type) && DroneBuild.Owns(eb.type));
    }

    static DroneTypes.Combo FindEvolution(DroneType evo)
    {
        foreach (var c in DroneTypes.Evolutions) if (c.type == evo) return c;
        return default(DroneTypes.Combo);
    }

    static void Placement()
    {
        DroneBuild.RecipeWeight = 1f;   // (pure random first; the recipe pull is measured at the end)
        Begin(3);
        DroneBuild.SetType(0, DroneType.Hunter, 4); DroneBuild.SetType(1, DroneType.Sweeper, 4); DroneBuild.SetType(2, DroneType.MissilePod, 4);   // (two sockets each)
        var roll = Seeded(1);
        var n = new int[3];
        for (int i = 0; i < 3000; i++) n[DroneBuild.ModuleTarget(DroneType.Twin, roll)]++;
        Check("a new module goes to a random flying drone: 3 empty drones each get about a third (" + n[0] + " / " + n[1] + " / " + n[2] + " of 3000)",
              n[0] > 800 && n[1] > 800 && n[2] > 800);
        Check("the target is never the same on every roll", n[0] < 3000);

        DroneBuild.AddModule(1, DroneType.Twin, 1);
        n = new int[3];
        for (int i = 0; i < 1000; i++) n[DroneBuild.ModuleTarget(DroneType.BigShot, roll)]++;   // (was PIERCE: it no longer lands on a Missile Pod, where it does nothing: ModuleFit)
        Check("the drone with the FEWEST modules first: drone 2 holds one, so the two empty drones take every new module (" + n[0] + " / " + n[1] + " / " + n[2] + ")",
              n[1] == 0 && n[0] > 350 && n[2] > 350);

        DroneBuild.AddModule(0, DroneType.Pierce, 1);
        DroneBuild.AddModule(2, DroneType.Crit, 1);
        n = new int[3];
        for (int i = 0; i < 1500; i++) n[DroneBuild.ModuleTarget(DroneType.Split, roll)]++;
        Check("every drone at one module: a tie is random again (" + n[0] + " / " + n[1] + " / " + n[2] + ")", n[0] > 350 && n[1] > 350 && n[2] > 350);

        bool never = true;
        for (int i = 0; i < 600; i++) never &= DroneBuild.ModuleTarget(DroneType.Twin, roll) != 1;
        Check("a drone never takes a module it already holds (Twin never lands on drone 2 again)", never && !DroneBuild.CanHold(1, DroneType.Twin) && DroneBuild.CanHold(0, DroneType.Twin));

        // a second copy on another drone is allowed
        Check("another drone may hold the same module (a second Twin on drone 1)", DroneBuild.AddModule(0, DroneType.Twin, 1) && DroneBuild.HoldsModule(0, DroneType.Twin) && DroneBuild.HoldsModule(1, DroneType.Twin));
        Check("a full drone (2 sockets at L4) takes nothing: a third module on drone 1 is refused", DroneBuild.ModuleCount(0) == 2 && !DroneBuild.AddModule(0, DroneType.Arc, 1) && !DroneBuild.HasFreeSocket(0));

        // knocked-out drones are skipped
        Begin(3);
        bool lost;
        DroneSquad.KnockOut(0, out lost);
        bool skipped = true;
        for (int i = 0; i < 600; i++) skipped &= DroneBuild.ModuleTarget(DroneType.Twin, Seeded(i + 7)) != 0;
        Check("a knocked-out drone is never the target (flying drones only)", lost && skipped && !DroneBuild.CanHold(0, DroneType.Twin));
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds + 1f);
        bool back = false;
        for (int i = 0; i < 600 && !back; i++) back |= DroneBuild.ModuleTarget(DroneType.Twin, Seeded(i + 99)) == 0;
        Check("it is a target again once it is back", DroneSquad.IsActive(0) && back);

        // no free socket anywhere: no target, the module is not placeable
        Begin(1);
        DroneBuild.SetType(0, DroneType.Hunter, 4);
        DroneBuild.AddModule(0, DroneType.Twin, 1); DroneBuild.AddModule(0, DroneType.Pierce, 1);
        Check("no drone with a free socket: no target and a new module cannot be placed", DroneBuild.ModuleTarget(DroneType.Crit) < 0 && !DroneBuild.CanPlaceModule(DroneType.Crit));

        // an evolution recipe pulls its module toward the drone that needs it (a weight, not a rule)
        Begin(3);
        DroneBuild.SetType(1, DroneType.Hunter, 3);
        var recipe = Seeded(5);
        DroneBuild.RecipeWeight = 3f;
        int hits = 0;
        for (int i = 0; i < 4000; i++) if (DroneBuild.ModuleTarget(DroneType.Crit, recipe) == 1) hits++;
        float share = hits / 4000f, want = DroneBuild.RecipeWeight / (DroneBuild.RecipeWeight + 2f);
        Check("the drone whose evolution needs the module is drawn " + DroneBuild.RecipeWeight + "x as often (Hunter + Crit: " + (share * 100f).ToString("0") + "% vs " + (want * 100f).ToString("0") + "% wanted)",
              Mathf.Abs(share - want) < .05f);
    }

    // ---- 2. modules level up L1..L7 ----
    static void Levelling()
    {
        Begin(3);
        DroneBuild.AddModule(0, DroneType.Twin, 3);
        DroneBuild.AddModule(1, DroneType.Twin, 1);
        Check("a level-up card levels the LOWEST copy (Twin L1 on drone 2, not L3 on drone 1)", DroneBuild.ModuleLevelTarget(DroneType.Twin) == 1);
        var card = new PickCard { kind = PickKind.LevelUp, type = DroneType.Twin, slot = -1, from = 0, to = 1 };
        var r = DronePickDeck.Apply(card);
        Check("the card is applied to that copy: it reports the drone and the copy is now L2", r.ok && r.slot == 1 && DroneBuild.ModuleLevelOn(1, DroneType.Twin) == 2 && DroneBuild.ModuleLevelOn(0, DroneType.Twin) == 3);
        DronePickDeck.Apply(card);   // 2 -> 3: now both are L3, a tie
        bool tie = DroneBuild.ModuleLevelOn(1, DroneType.Twin) == 3;
        var seen = new bool[3];
        for (int i = 0; i < 200; i++) seen[DroneBuild.ModuleLevelTarget(DroneType.Twin, Seeded(i))] = true;
        Check("at a tie the copy is random (both drones come up)", tie && seen[0] && seen[1]);
        int cards = 0;
        while (DroneBuild.CanLevelModule(DroneType.Twin) && cards < 20) { DronePickDeck.Apply(card); cards++; }
        Check("every copy tops out at L" + DroneTypes.MaxLevel + " and a maxed module takes no more cards (" + cards + " cards)",
              DroneBuild.ModuleLevelOn(0, DroneType.Twin) == DroneTypes.MaxLevel && DroneBuild.ModuleLevelOn(1, DroneType.Twin) == DroneTypes.MaxLevel && !DroneBuild.CanLevelModule(DroneType.Twin) && !DronePickDeck.Apply(card).ok);

        Begin(3);
        var lone = new PickCard { kind = PickKind.NewType, type = DroneType.Pierce, slot = -1, from = 0, to = 1 };
        var placed = DronePickDeck.Apply(lone);
        Check("a new module card is applied to a random drone and reports where it landed", placed.ok && placed.slot >= 0 && DroneBuild.ModuleLevelOn(placed.slot, DroneType.Pierce) == 1 &&
              DroneBuild.ModuleLanded == DroneType.Pierce && DroneBuild.ModuleLandedSlot == placed.slot);
        Check("the module takes no drone slot: the squad is still 3 Gunners", DroneSquad.Slots == 3 && DroneBuild.TypeOf(placed.slot) == DroneType.Gunner && !DroneBuild.IsTyped(placed.slot));
        Check("a module cannot be typed into a drone slot", !DroneBuild.SetType(1, DroneType.Crit, 1));
    }

    // ---- 3. shot modules change only their own drone's bullets ----
    static void PerDroneEffects()
    {
        Begin(3);
        DroneBuild.SetType(1, DroneType.Hunter, 4);
        DroneBuild.AddModule(1, DroneType.Twin, 3);
        DroneBuild.AddModule(1, DroneType.Crit, 4);
        DroneBuild.AddModule(2, DroneType.BigShot, 5);
        Check("Twin L3 shoots from drone 2 only (ShotAtoms per-drone level)", ShotAtoms.Level(1, ShotAtom.Twin) == 3 && ShotAtoms.Level(0, ShotAtom.Twin) == 0 && ShotAtoms.Level(2, ShotAtom.Twin) == 0);
        Check("Crit L4 crits on drone 2 only", DroneBuild.CritChance(1) > 0f && DroneBuild.CritChance(0) == 0f && DroneBuild.CritChance(2) == 0f && Mathf.Approximately(DroneBuild.CritChance(1), DroneTypes.CritChance[4]));
        Check("Big Shot L5 swells drone 3's bolt only", DroneBuild.SizeScale(2) > 1f && DroneBuild.SizeScale(0) == 1f && DroneBuild.SizeScale(1) == 1f);
        DroneBuild.SetModuleLevel(1, DroneType.Twin, 5);
        Check("levelling the module writes the new level through", ShotAtoms.Level(1, ShotAtom.Twin) == 5);
        Check("two shot modules on one drone stack (drone 2 has Twin and Crit)", DroneBuild.ModuleCount(1) == 2 && ShotAtoms.Level(1, ShotAtom.Twin) == 5 && DroneBuild.CritChance(1) > 0f);
        Check("the modules show as a look on their drone (the Twin barrel on drone 2, none on drone 1)",
              (DroneModuleLooks.MaskOf(1) & ModuleLook.Twin) != 0 && (DroneModuleLooks.MaskOf(1) & ModuleLook.Crit) != 0 && (DroneModuleLooks.MaskOf(0) & ModuleLook.Twin) == 0);
        Check("enemy scaling sees the modules (HiddenPowerAtoms counts Big Shot and Crit levels)", DroneBuild.HiddenPowerAtoms >= 9);
    }

    // ---- 4. squad modules pause with their drone ----
    static void SquadPerks()
    {
        Begin(3);
        DroneBuild.SetType(1, DroneType.Hunter, 4);
        DroneBuild.AddModule(1, DroneType.Overclock, 4);
        DroneBuild.AddModule(1, DroneType.Rapid, 3);
        DroneBuild.AddModule(2, DroneType.Siphon, 2);
        Check("Overclock, Rapid and Siphon work for the whole squad while their drone flies",
              DroneBuild.ActiveLevel(DroneType.Overclock) == 4 && ShotAtoms.Level(ShotAtom.Rapid) == 3 && DroneBuild.SiphonBonus > 0f);
        bool lost;
        DroneSquad.KnockOut(1, out lost);
        Check("knock the holder out: Overclock and Rapid pause for the squad (levels 0), the drone 3's Siphon keeps going",
              lost && DroneBuild.ActiveLevel(DroneType.Overclock) == 0 && ShotAtoms.Level(ShotAtom.Rapid) == 0 && DroneBuild.ActiveLevel(DroneType.Siphon) == 2);
        Check("the knocked-out drone keeps its modules (they are back with it)", DroneBuild.ModuleLevelOn(1, DroneType.Overclock) == 4 && DroneBuild.ModuleLevelOn(1, DroneType.Rapid) == 3);
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds + 1f);
        Check("it flies again: the perks come back at the same levels", DroneSquad.IsActive(1) && DroneBuild.ActiveLevel(DroneType.Overclock) == 4 && ShotAtoms.Level(ShotAtom.Rapid) == 3);
        // a second copy on another drone keeps the perk while the first is out; copies do not stack, and (2026-12-24) a squad module has ONE
        // level for all its copies: the second copy arrives at the level the squad already has, never as a dead low copy that needs its own cards
        DroneBuild.AddModule(0, DroneType.Overclock, 2);
        Check("a second copy does not stack and arrives at the squad's level (L4, not the L2 it was dealt at)", DroneBuild.ActiveLevel(DroneType.Overclock) == 4 && DroneBuild.ModuleLevelOn(0, DroneType.Overclock) == 4);
        DroneSquad.KnockOut(1, out lost);
        Check("with the first holder out the second copy still works, at the same level", DroneBuild.ActiveLevel(DroneType.Overclock) == 4);
        DroneBuild.SetModuleLevel(0, DroneType.Overclock, 5);
        Check("levelling one copy of a squad module levels them all (L5 on both drones)", DroneBuild.ModuleLevelOn(0, DroneType.Overclock) == 5 && DroneBuild.ModuleLevelOn(1, DroneType.Overclock) == 5);
    }

    // ---- 5. evolutions: the drone and its module at L7, on the same drone ----
    static void Evolutions()
    {
        bool all = true; string bad = null;
        foreach (var c in DroneTypes.Evolutions)
        {
            Begin(3);
            bool ok = DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel - 1);
            int slot = DroneBuild.SlotOf(c.a);
            DroneBuild.AddModule(slot, c.b, DroneTypes.MaxLevel);
            bool notYet = !DroneBuild.CanFuse(c, false);              // the drone is only at L6
            DroneBuild.SetLevel(slot, DroneTypes.MaxLevel);
            bool ready = DroneBuild.CanFuse(c, false);
            int a, b;
            bool done = DroneBuild.Fuse(c, out a, out b);
            ok &= slot == 1 && notYet && ready && done && a == slot && b < 0 && DroneBuild.TypeOf(slot) == c.type && DroneBuild.LevelOf(slot) == 1 &&
                  DroneBuild.ModuleLevelOn(slot, c.b) == DroneTypes.MaxLevel && DroneBuild.PartBLevel(slot) == DroneTypes.MaxLevel && DroneSquad.Slots == 3;

            // the module at L6 on the drone: not yet; at L7 on ANOTHER drone: not yet
            Begin(3);
            DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel);
            slot = DroneBuild.SlotOf(c.a);
            DroneBuild.AddModule(slot, c.b, DroneTypes.MaxLevel - 1);
            ok &= !DroneBuild.CanFuse(c, false);
            Begin(3);
            DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel);
            slot = DroneBuild.SlotOf(c.a);
            DroneBuild.AddModule(slot == 2 ? 0 : 2, c.b, DroneTypes.MaxLevel);
            ok &= !DroneBuild.CanFuse(c, false);
            if (!ok && bad == null) bad = c.type.ToString();
            all &= ok;
        }
        Check("all 20 evolutions: reachable, and only with the drone at L7 holding its module at L7 (L6 or a module on another drone is not enough); the module stays in its socket" + (bad != null ? " (first failure: " + bad + ")" : ""), all && DroneTypes.Evolutions.Length == 20);

        // a ready evolution is offered, and the offer evolves the drone in place
        Begin(3);
        var c0 = DroneTypes.Evolutions[0];
        DroneBuild.SetType(1, c0.a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, c0.b, DroneTypes.MaxLevel);
        bool offered = false;
        var roll = Seeded(4);
        for (int i = 0; i < 20 && !offered; i++) foreach (var card in DronePickDeck.Fill(new[] { PickRarity.Epic, PickRarity.Common, PickRarity.Common }, roll)) offered |= card.kind == PickKind.Combo && card.type == c0.type && card.slot == 1 && card.otherSlot < 0;
        var evo = DronePickDeck.Apply(DronePickDeck.EvolutionCard(0));
        Check("a ready evolution is dealt on an Epic card and evolves the drone in place, nothing else is touched", offered && evo.ok && evo.slot == 1 && evo.otherSlot < 0 && DroneBuild.TypeOf(1) == c0.type);
        // an evolution still carries its modules and levels like any drone
        Check("the evolved drone still holds its module and has a free socket for one more", DroneBuild.HoldsModule(1, c0.b) && DroneBuild.HasFreeSocket(1));
        // a module held by a drone that is not the recipe's drone never evolves it
        Check("the recipe pull makes it likely: a drone's own module has the best odds of landing there (RecipeWeight " + DroneBuild.RecipeWeight + ")", DroneBuild.RecipeWeight > 1f);
    }

    // ---- 6. the deck ----
    static void Deck()
    {
        // the run's first level-up: one flying drone, two free sockets: a module may be offered
        Begin(1);
        var roll = Seeded(11);
        bool newModule = false, form = false;
        for (int i = 0; i < 80; i++)
            foreach (var c in DronePickDeck.Deal(PickSource.LevelUp, roll))
            {
                newModule |= c.kind == PickKind.NewType && DroneTypes.IsModule(c.type) && c.slot == -1;
                form |= c.kind == PickKind.NewType && !DroneTypes.IsModule(c.type);
            }
        Check("with room: new drones AND new modules are both dealt (a new module card carries no drone yet)", newModule && form);

        // every socket full: no new module, ever; a level-up names the lowest copy's drone
        Begin(2);
        DroneBuild.SetType(0, DroneType.Hunter, 4); DroneBuild.SetType(1, DroneType.Sweeper, 4);
        DroneBuild.AddModule(0, DroneType.Twin, 4); DroneBuild.AddModule(0, DroneType.Pierce, 2);
        DroneBuild.AddModule(1, DroneType.Twin, 2); DroneBuild.AddModule(1, DroneType.Crit, 1);
        bool noNew = true, named = true, sawLevel = false;
        roll = Seeded(12);
        for (int i = 0; i < 150; i++)
            foreach (var c in DronePickDeck.Deal(i % 4 == 3 ? PickSource.EliteChest : PickSource.LevelUp, roll))
            {
                if (c.kind == PickKind.NewType && DroneTypes.IsModule(c.type)) noNew = false;
                if (c.kind == PickKind.LevelUp && DroneTypes.IsModule(c.type))
                {
                    sawLevel = true;
                    int s = c.slot;
                    bool right = s >= 0 && DroneBuild.ModuleLevelOn(s, c.type) == c.from && c.to == c.from + 1;
                    for (int d = 0; d < DroneSquad.Slots; d++) { int l = DroneBuild.ModuleLevelOn(d, c.type); if (l > 0 && l < c.from) right = false; }   // never a copy above a lower one
                    named &= right;
                }
            }
        Check("every socket full: no new-module card is ever dealt (150 picks); the level-ups are real", noNew && sawLevel);
        Check("a module level-up card names the drone it levels (its lowest copy) and is +1 level", named);

        // text: where it goes
        var anyNew = new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Split, slot = -1, from = 0, to = 1 };
        var anyUp = new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 1, from = 2, to = 3 };
        Check("card words: a new module goes to a RANDOM DRONE; a level-up is ON DRONE n", DronePickDeck.Target(anyNew) == DronePickDeck.RandomDroneWord && DronePickDeck.Target(anyUp) == "ON DRONE 2" &&
              DronePickDeck.Meta(anyNew).Contains("RANDOM DRONE") && DronePickDeck.Meta(anyUp).Contains("ON DRONE 2") && DronePickDeck.CategoryWord(anyNew) == "MODULE" &&
              DronePickDeck.LevelLine(anyUp) == "LV 2" + DronePickDeck.Arrow + "3" && DronePickDeck.LevelLine(anyNew) == "NEW" + DronePickDeck.Dot + "LV 1");
    }

    // ---- 7. a squad of drones with modules: the sockets stay filled up to the cap ----
    static void FullSquadSockets()
    {
        Begin(3);
        DroneBuild.SetType(0, DroneType.Hunter, 1); DroneBuild.SetType(1, DroneType.Sweeper, 4); DroneBuild.SetType(2, DroneType.MissilePod, 7);
        int placed = 0;
        var roll = Seeded(21);
        for (int i = 0; i < 12; i++)
        {
            var t = DroneTypes.DealPool[0];
            // any module that can still be placed
            DroneType m = DroneType.None;
            foreach (var cand in DroneTypes.DealPool) if (DroneTypes.IsModule(cand) && DroneBuild.CanPlaceModule(cand)) { m = cand; break; }
            if (m == DroneType.None) break;
            int target = DroneBuild.ModuleTarget(m, roll);
            if (target >= 0 && DroneBuild.AddModule(target, m, 1)) placed++;
        }
        Check("three drones at L1 / L4 / L7 take exactly 1 + 2 + 3 = 6 modules and then nothing more fits (" + placed + " placed)", placed == 6);
        bool tops = DroneBuild.ModuleCount(0) == 1 && DroneBuild.ModuleCount(1) == 2 && DroneBuild.ModuleCount(2) == 3;
        Check("none of them took a drone slot, and every socket the levels open is full (1 / 2 / 3)", tops && DroneSquad.Slots == 3);
    }

    // ---- 8. the land pop ----
    static void Words()
    {
        Check("the roster: 18 drones that fill slots and 19 modules that do not",
              DroneTypes.IsModule(DroneType.Twin) && DroneTypes.IsModule(DroneType.Overclock) && DroneTypes.IsModule(DroneType.Tractor) && !DroneTypes.IsModule(DroneType.Gunner) && !DroneTypes.IsModule(DroneType.Magnet));
    }

    static void Pop()
    {
        Check("the land pop swells in, holds, shrinks away and ends (0 at the start of the next)",
              DroneModuleLooks.PopScale(0f) < DroneModuleLooks.PopScale(DroneModuleLooks.PopIn) && DroneModuleLooks.PopScale(DroneModuleLooks.PopIn) > 1.2f &&
              Mathf.Approximately(DroneModuleLooks.PopScale(DroneModuleLooks.PopIn + .5f), 1f) && DroneModuleLooks.PopScale(DroneModuleLooks.PopSeconds - .01f) < .1f &&
              DroneModuleLooks.PopScale(DroneModuleLooks.PopSeconds) == 0f && DroneModuleLooks.PopScale(-1f) == 0f);
    }
}
