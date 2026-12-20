using UnityEngine;
using UnityEditor.SceneManagement;

// EVERY SHIP STARTS WITH ITS OWN SIGNATURE DRONE (DroneStarters; user, 2026-12-20).
//
//   1  the table: one row per ship, the ship -> drone mapping as approved, a v3 key, name, line and art each
//   2  in a dust level-up run the first drone is the ship's own drone at level 1, typed (not an open Gunner), lit with no coin
//   3  the wave-2 flag: a mapped wave-2 type flies only with the flag on, else its wave-1 fallback
//   4  the old starter offer is gone: no starter coin, the deck never deals the held starter type, a build reset clears it
//   5  a run without the dust level-ups keeps a plain level-1 STRAIGHT gun; the dock drones start empty as before
//   6  the Space Dock card shows the starter drone (icon, name, line) for every ship
public static class DroneStartersTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[STARTERS] PASS  " : "[STARTERS] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    // ship key, today's type, v3 key
    static readonly object[][] Expected =
    {
        new object[] { "NeonComet", DroneType.Gunner, "picket" },
        new object[] { "VoltViper", DroneType.TeslaCoil, "thunderhead" },
        new object[] { "SolarFang", DroneType.Burn, "solarmortar" },
        new object[] { "CrimsonHalo", DroneType.Lance, "lancer" },
        new object[] { "IonLancer", DroneType.Lance, "prismring" },
        new object[] { "JadePhantom", DroneType.FrostRounds, "cryocaster" },
        new object[] { "GoldWarden", DroneType.Sentry, "sentry" },
        new object[] { "Lightning", DroneType.Hunter, "falcon" },
        new object[] { "Ligher", DroneType.NovaPulse, "corona" },
        new object[] { "Paranoid", DroneType.Gravity, "singularity" },
        new object[] { "Ninja", DroneType.OrbitBlade, "sawmoon" },
        new object[] { "Saboteur", DroneType.MineLayer, "minelayer" },
        new object[] { "UFO", DroneType.Magnet, "scavenger" },
        new object[] { "Dove", DroneType.Sweeper, "tailgunner" },
        new object[] { "Turtle", DroneType.Ricochet, "pinball" },
        new object[] { "Paragon", DroneType.MissilePod, "missilepod" },
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Table();
            Runs();
            Flag();
            NoOffer();
            Legacy();
            Dock();
            Honest();
            Codex_();
            TypedSlot();
        }
        finally
        {
            RunLevel.ForceForTests = false; RunLevel.ForceOffForTests = true;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[STARTERS] failures: " + fails);
        return fails;
    }

    static void LevelUps(bool on) { RunLevel.ForceForTests = on; RunLevel.ForceOffForTests = !on; }

    static void Table()
    {
        Check("the table has one row per ship (" + DroneStarters.Table.Length + " rows, " + ShipId.Count + " ships)", DroneStarters.Table.Length == ShipId.Count && Expected.Length == ShipId.Count);
        bool all = true, art = true, words = true;
        string why = "";
        foreach (var row in Expected)
        {
            int ship = ShipId.FromKey((string)row[0]);
            var e = DroneStarters.For(ship);
            bool ok = ship != ShipId.None && e.ship == (string)row[0] && e.type == (DroneType)row[1] && e.v3Key == (string)row[2];
            if (!ok) why += " " + row[0];
            all &= ok;
            art &= DroneStarters.Icon(ship) != null;
            words &= e.v3Name.Length > 0 && e.line.Length > 0 && e.fallback != DroneType.None && !DroneTypes.IsWave2(e.fallback) && !DroneTypes.IsCombo(e.fallback);
        }
        Check("every ship's signature drone is the approved one, with its v3 key" + why, all);
        Check("every starter has its art (Resources/StarterDrones/<v3 key>)", art);
        bool shortLines = true;
        foreach (var e in DroneStarters.Table) shortLines &= (e.v3Name.Length + 2 + e.line.Length) <= 30;
        Check("every row has a name, a short flavour and a wave-1 fallback", words);
        foreach (var e in DroneStarters.Table) shortLines &= e.fallbackLine.Length > 0 && (DroneTypes.Name(e.fallback).Length + 2 + e.fallbackLine.Length) <= 30;
        Check("name + line (and the fallback's name + line) fit the card's one 11-unit line (30 characters)", shortLines);
        Check("an unknown ship id falls back to Neon Comet's row", DroneStarters.For(999).ship == "NeonComet" && DroneStarters.For(0).ship == "NeonComet");
    }

    // A fresh dust level-up run: the wave-2 flag on, every ship's own drone.
    static void Runs()
    {
        LevelUps(true); DroneWave2.ForceForTests = true;
        bool typed = true, lit = true, level1 = true, dock = true, coins = true;
        string why = "";
        foreach (int ship in ShipId.All)
        {
            ShotAtoms.BeginRun(3);
            bool before = DroneSquad.ActiveCount == 0 && !DroneSquad.StarterLit;
            bool did = DroneSquad.LightStarterNow(ship);
            var want = DroneStarters.For(ship).type;
            typed &= before && did && DroneBuild.TypeOf(0) == want && DroneBuild.IsTyped(0) && !DroneBuild.IsOpenGunner(0);
            lit &= DroneSquad.IsActive(0) && DroneSquad.ActiveCount == 1 && DroneBuild.ActiveType(0) == want;
            level1 &= DroneBuild.LevelOf(0) == 1 && DroneSquad.CoreLevel(0) >= 1;
            dock &= DroneBuild.IsEmpty(1) && DroneBuild.IsEmpty(2) && DroneBuild.OpenSlot() == 1 && !DroneSquad.IsActive(1);
            coins &= Object.FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None).Length == 0;
            if (!(typed && lit && level1 && dock && coins) && why.Length == 0) why = " (first failure: ship " + ship + ")";
        }
        Check("every ship's first drone is its own typed drone, not an open Gunner" + why, typed);
        Check("...flying at once (drone 1 active, the only one)", lit);
        Check("...at level 1", level1);
        Check("...while the extra dock drones start empty as before (room for new types)", dock);
        Check("...with no coin anywhere", coins);

        // levels up through the normal picks
        ShotAtoms.BeginRun(1);
        DroneSquad.LightStarterNow(ShipId.FromKey("Turtle"));
        var cards = DronePickDeck.Deal(PickSource.LevelUp, () => .5f);
        bool levelCard = false;
        foreach (var c in cards) levelCard |= c.kind == PickKind.LevelUp && c.slot == 0 && c.type == DroneType.Ricochet && c.from == 1;
        Check("a single-drone ship's picks level its signature drone (Turtle's Pinball L1 -> L2)", levelCard);
        DronePickDeck.Apply(new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Ricochet, slot = 0, from = 1, to = 2 });
        Check("...and the level sticks", DroneBuild.LevelOf(0) == 2 && DroneBuild.TypeOf(0) == DroneType.Ricochet && ShotAtoms.Level(0, ShotAtom.Ricochet) == 2);

        // limit break: the extra dock drones are still empty berths; a 5-drone dock lights only drone 1
        ShotAtoms.BeginRun(DroneSquad.LimitStartingSlots);
        DroneSquad.LightStarterNow(ShipId.FromKey("Paragon"));
        int empties = 0;
        for (int s = 1; s < DroneSquad.Slots; s++) if (DroneBuild.IsEmpty(s)) empties++;
        Check("a limit-broken ship (5 dock drones) lights only its signature drone; the other four berths are empty", DroneSquad.Slots == DroneSquad.LimitStartingSlots && empties == DroneSquad.LimitStartingSlots - 1 && DroneSquad.ActiveCount == 1);

        // nothing is saved: a new run clears the build and relights for the ship flown then
        ShotAtoms.BeginRun(3);
        Check("a new run clears the last run's starter (nothing carries over, nothing is saved)", !DroneSquad.StarterLit && DroneBuild.TypeOf(0) == DroneType.None && DroneSquad.ActiveCount == 0);
        DroneSquad.LightStarterNow(ShipId.FromKey("SolarFang"));
        Check("...and relights as the next ship's drone", DroneBuild.TypeOf(0) == DroneType.Burn);
    }

    static void Flag()
    {
        LevelUps(true);
        bool on = true, off = true;
        foreach (int ship in ShipId.All)
        {
            var e = DroneStarters.For(ship);
            DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
            on &= DroneStarters.TypeFor(ship) == e.type;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
            var got = DroneStarters.TypeFor(ship);
            off &= got == (DroneTypes.IsWave2(e.type) ? e.fallback : e.type) && !DroneTypes.IsWave2(got);
            ShotAtoms.BeginRun(3);
            DroneSquad.LightStarterNow(ship);
            off &= DroneBuild.TypeOf(0) == got && DroneSquad.IsActive(0);
        }
        Check("with drone_wave2 ON every ship flies its mapped type", on);
        Check("with drone_wave2 OFF a wave-2 starter flies its wave-1 fallback and the rest are unchanged", off);
        int wave1 = 0;
        foreach (var row in Expected) if (!DroneTypes.IsWave2((DroneType)row[1])) wave1++;
        Check("the wave-1 starters (Neon Comet, Lightning, Dove, Turtle) never depend on the flag", wave1 == 4);
        DroneWave2.ForceOffForTests = false;
    }

    static void NoOffer()
    {
        LevelUps(true); DroneWave2.ForceForTests = true;
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(1);
        // the deck never offers a type the squad already holds, so the starter's own type is never dealt as a new card
        bool dealtOwned = false;
        var roll = new System.Random(7);
        for (int i = 0; i < 400; i++)
            foreach (var c in DronePickDeck.Deal(i % 3 == 0 ? PickSource.EliteChest : PickSource.LevelUp, () => (float)roll.NextDouble()))
                dealtOwned |= c.kind == PickKind.NewType && c.type == DroneType.Gunner;
        Check("the starter's own type is never dealt as a new card (400 deals)", !dealtOwned);
        Check("a plain 'open Gunner' starter no longer exists: slot 0 is not open, so the first new type needs an empty dock berth", !DroneBuild.IsOpenGunner(0) && DroneBuild.OpenSlot() == 1);
        Check("the starter flag resets with the run", DroneSquad.StarterLit && ResetsWithRun());
        Check("a drone core is still a normal pickup (random cores keep working)", CodexCatalogue.DroneCoreId(DroneMode.Straight) != null);
    }
    static bool ResetsWithRun() { ShotAtoms.BeginRun(3); return !DroneSquad.StarterLit; }

    static void Legacy()
    {
        LevelUps(false);
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(ShipId.FromKey("VoltViper"));
        Check("without the dust level-ups drone 1 is the plain level-1 STRAIGHT gun (no build to type)",
              DroneSquad.IsActive(0) && DroneSquad.Mode(0) == DroneMode.Straight && DroneSquad.CoreLevel(0) == 1 && DroneBuild.TypeOf(0) == DroneType.None && DroneSquad.ActiveCount == 1);
        Check("...and DroneSquad.LightStarter stays out of the tutorial", NotInTutorial());
    }
    static bool NotInTutorial()
    {
        ShotAtoms.BeginRun(3);
        bool was = startMenu.youAreInTutorial;
        startMenu.youAreInTutorial = true;
        DroneSquad.LightStarter();
        bool ok = !DroneSquad.StarterLit && DroneSquad.ActiveCount == 0;
        startMenu.youAreInTutorial = was;
        return ok;
    }

    static void Dock()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var anchor = new GameObject("~Anchor").transform;
        var popup = DockPopup.Create(null, font, null);
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        LevelUps(true); DroneWave2.ForceForTests = true;
        bool names = true, lines = true, icons = true, owned = true;
        foreach (int ship in ShipId.All)
        {
            var e = DroneStarters.For(ship);
            popup.Show(ship, anchor, .3f, false, false, 100f, 0f);
            names &= popup.StarterRowVisible && popup.StarterNameText == e.v3Name;
            lines &= popup.StarterLineText == e.line;
            icons &= popup.StarterIconShown != null;
            popup.Show(ship, anchor, .3f, true, false, 0f, 0f);
            owned &= popup.StarterNameText == e.v3Name;
        }
        Check("the dock card names every ship's starter drone, bought or not (drone_wave2 on: the v3 drone)", names && owned);
        Check("...with its one line", lines);
        Check("...and its picture", icons);
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
        popup.Show(1, anchor, .3f, false, false, 0f, 0f);
        Check("the card makes room for the row (preview " + DockPopup.PreviewHeight + " tall, row at " + DockPopup.StarterRowTop + ")", DockPopup.PreviewHeight >= DockPopup.StarterRowTop + DockPopup.StarterRowHeight);
        Object.DestroyImmediate(popup.gameObject);
    }

    // The card shows what will really fly, never a drone the run will not have.
    static void Honest()
    {
        LevelUps(true);
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
        bool ok = true, icons = true;
        string why = "";
        foreach (int ship in ShipId.All)
        {
            var e = DroneStarters.For(ship);
            var flies = DroneStarters.TypeFor(ship);
            var shown = DroneStarters.Display(ship);
            bool want = flies == e.type ? shown.name == e.v3Name && shown.line == e.line : shown.name == DroneTypes.Name(flies) && shown.line == e.fallbackLine;
            icons &= shown.icon != null;
            if (!want) why += " " + e.ship;
            ok &= want;
        }
        Check("drone_wave2 OFF: the card names the drone that flies (Saboteur: CRIT, Volt Viper: ARC, Paragon: SPLIT; Neon Comet keeps PICKET)" + why,
              ok && DroneStarters.Display(ShipId.FromKey("Saboteur")).name == "CRIT" && DroneStarters.Display(ShipId.FromKey("VoltViper")).name == "ARC" &&
              DroneStarters.Display(ShipId.FromKey("Paragon")).name == "SPLIT" && DroneStarters.Display(1).name == "PICKET");
        Check("...with that drone's picture", icons);
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        Check("drone_wave2 ON: the card names the v3 drone again", DroneStarters.Display(ShipId.FromKey("Saboteur")).name == "MINELAYER");
        LevelUps(false);
        Check("without the dust level-ups every ship flies the plain STRAIGHT gun and the card says so", DroneStarters.Display(ShipId.FromKey("Paragon")).name == "GUNNER" && DroneStarters.Display(ShipId.FromKey("Paragon")).line == "STRAIGHT SHOTS");
        DroneWave2.ForceForTests = false;
    }

    // The starter was the only drone core a dust level-up run could catch: lighting it still discovers the Codex core entry.
    static void Codex_()
    {
        LevelUps(true); DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.DeleteKey(Codex.PrefsKey);
        Codex.Reload();
        string id = CodexCatalogue.DroneCoreId(DroneSquad.StarterMode);
        bool before = Codex.IsDiscovered(id);
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(1);
        Check("lighting the starter discovers the STRAIGHT core's Codex entry (it is still reachable)", !before && Codex.IsDiscovered(id));
        PlayerPrefs.DeleteKey(Codex.PrefsKey);
        Codex.Reload();
    }

    // A slot a pick already typed is never written over by the starter.
    static void TypedSlot()
    {
        LevelUps(true); DroneWave2.ForceForTests = true;
        ShotAtoms.BeginRun(3);
        DroneBuild.SetType(0, DroneType.Sentry, 3);
        DroneSquad.LightStarterNow(ShipId.FromKey("Saboteur"));
        Check("a drone typed before the starter lit keeps its type and level (Sentry L3), the starter takes the next open slot (MINELAYER)",
              DroneBuild.TypeOf(0) == DroneType.Sentry && DroneBuild.LevelOf(0) == 3 && DroneBuild.TypeOf(1) == DroneType.MineLayer && DroneBuild.LevelOf(1) == 1);
        ShotAtoms.BeginRun(1);
        DroneBuild.SetType(0, DroneType.Hunter, 2);
        int core = DroneSquad.CoreLevel(0);
        DroneSquad.LightStarterNow(1);
        Check("with no room the squad is left exactly as the pick made it", DroneBuild.TypeOf(0) == DroneType.Hunter && DroneBuild.LevelOf(0) == 2 && DroneSquad.CoreLevel(0) == core && DroneSquad.Slots == 1);
        ShotAtoms.BeginRun(3);
        DroneBuild.SetType(0, DroneType.Gunner, 1);
        DroneSquad.LightStarterNow(1);
        Check("the starter's own type already held on drone 1: no duplicate, nothing overwritten", DroneBuild.TypeOf(0) == DroneType.Gunner && DroneBuild.SlotOf(DroneType.Gunner) == 0 && DroneBuild.IsEmpty(1));
        DroneWave2.ForceForTests = false;
    }
}
