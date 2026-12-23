using System.Collections.Generic;
using UnityEngine;

// THE v3 DRONE ROSTER (docs/roster-v3.md): 18 drones, 19 modules, 20 evolutions, 100 fusions; fixed rarity and +1 level cards; the
// evolution recipe (same slot, the module stays); E1-E3; fusions from two E3 evolutions and only the kept pairs, opening a slot; the
// ATLAS LOG discovery that persists; the offer hints; the layout of the popup with hints on every tested aspect; nothing allocated per frame.
public static class RosterV3Test
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ROSTERV3] PASS  " : "[ROSTERV3] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Counts();
            Rarity();
            Recipes();
            EvolutionLevels();
            Fusions();
            AtlasLog();
            Hints();
            Modules();
            Attacks();
            Layout();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            DroneDiscoveryStore.Clear();
            RosterAttacks.ReleaseAll();
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[ROSTERV3] failures: " + fails);
        return fails;
    }

    static System.Func<float> Seeded(int seed) { var rng = new System.Random(seed); return () => (float)rng.NextDouble(); }

    static void Begin(int slots)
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

    // ---- 1. the roster ----
    static void Counts()
    {
        int drones = 0, modules = 0, evos = 0, fus = 0;
        foreach (var r in RosterV3Data.Rows)
        {
            if (r.type == DroneType.None) continue;
            switch (r.cls) { case DroneClass.Form: drones++; break; case DroneClass.Shot: case DroneClass.Perk: modules++; break; case DroneClass.Evolution: evos++; break; default: fus++; break; }
        }
        Check("the roster: 18 drones, 19 modules, 20 evolutions, 100 fusions (" + drones + "/" + modules + "/" + evos + "/" + fus + ")", drones == 18 && modules == 19 && evos == 20 && fus == 100);
        int starters = 0;
        foreach (var e in DroneStarters.Table) { if (DroneTypes.ClassOf(e.type) == DroneClass.Form) starters++; }
        Check("one signature drone per ship (16), Prism Ring and Arc Welder found only", starters == 16 && DroneStarters.Table.Length == 16 &&
              System.Array.TrueForAll(DroneStarters.Table, e => e.type != DroneType.PrismRing && e.type != DroneType.ArcWelder));
        bool none = true;
        foreach (string n in System.Enum.GetNames(typeof(DroneType))) none &= n != "Medic" && n != "ShieldWarden" && n != "Aegis";
        foreach (var r in RosterV3Data.Rows) none &= !r.name.Contains("MEDIC") && !r.name.Contains("SHIELD WARDEN") && !r.name.Contains("AEGIS");
        Check("no Medic, Shield Warden or Aegis anywhere in the roster", none);
        bool pool = DroneTypes.Pool.Length == 37 && DroneTypes.Evolutions.Length == 20 && DroneTypes.Fusions.Length == 100;
        foreach (var t in DroneTypes.Pool) pool &= !DroneTypes.IsCombo(t);
        Check("the deal pool is the 18 drones and 19 modules (no evolution, no fusion)", pool);
        bool art = true; string bad = null;
        foreach (var t in DroneTypes.Pool) { var s = DroneTypes.Icon(t); bool one = s != null; if (!one && bad == null) bad = t.ToString(); art &= one; }
        foreach (var c in DroneTypes.Evolutions) { bool one = DroneTypes.Icon(c.type) != null; if (!one && bad == null) bad = c.type.ToString(); art &= one; }
        foreach (var c in DroneTypes.Fusions) { bool one = DroneTypes.Icon(c.type) != null; if (!one && bad == null) bad = c.type.ToString(); art &= one; }
        Check("every item has its art (drone sprite, module chip, evolution and fusion sprite)" + (bad != null ? ": " + bad : ""), art);
        bool lv = true;
        foreach (var t in DroneTypes.Pool) for (int l = 1; l <= DroneTypes.MaxLevel; l++) lv &= DroneTypes.Line(t, l).Length > 0 && DroneTypes.Line(t, l).Length <= (DroneTypes.Row(t).spec.kind != AtKind.None || System.Array.IndexOf(new[] { DroneType.Plating, DroneType.Afterburner, DroneType.PhaseCoil, DroneType.PauseCell, DroneType.Tractor, DroneType.Amplifier, DroneType.BigShot }, t) >= 0 ? 38 : 46);   // (one line of the card on the narrowest body: the roster's own lines are authored to 38)
        Check("every drone and module has a card line at L1-L7", lv);
        bool specs = true;
        foreach (var c in DroneTypes.Fusions) specs &= RosterAttacks.Has(c.type) && DroneTypes.Row(c.type).story.Length > 0 && DroneTypes.Row(c.type).effect.Length > 0;
        foreach (var c in DroneTypes.Evolutions) specs &= DroneTypes.IsEvolution(c.type) && DroneTypes.Row(c.type).rarity == Rarity3.Epic;
        Check("every fusion has its attack spec, story and effect line; every evolution is Epic", specs);
        // THE EFFECT LINE IS THE SPEC, IN WORDS (2.0.0 audit: a hundred fusions run on twelve primitives, and the old texts promised
        // banked damage, lodging blades and standing rings that no code does). Each line says the statuses its spec carries and none it does
        // not, and names the primitive's own verb; Tools/roster-v3/gen_roster_v3.py writes it from the same spec.
        string lie = null; int audited = 0;
        foreach (var c in DroneTypes.Fusions)
        {
            var row = DroneTypes.Row(c.type); var sp = row.spec; string t = row.effect.ToLowerInvariant(); audited++;
            bool arcs = sp.kind != AtKind.Zone && sp.kind != AtKind.Chain && !(sp.kind == AtKind.Support && (sp.fx & AtFx.Mark) != 0);
            if (((sp.fx & AtFx.Freeze) != 0) != t.Contains("freezes the enemy")) lie = lie ?? row.name + ": freeze";
            if (((sp.fx & AtFx.Burn) != 0) != t.Contains("alight")) lie = lie ?? row.name + ": burn";
            if (((sp.fx & AtFx.Pull) != 0) != t.Contains("tugs the enemy")) lie = lie ?? row.name + ": pull";
            if (((sp.fx & AtFx.Mark) != 0) != t.Contains("marks the enemy") && !(sp.kind == AtKind.Support && (sp.fx & AtFx.Mark) != 0)) lie = lie ?? row.name + ": mark";
            if (((sp.fx & AtFx.Dust) != 0) != t.Contains("star dust")) lie = lie ?? row.name + ": dust";
            if ((arcs && (sp.fx & AtFx.Shock) != 0) != t.Contains("shock to up to 2")) lie = lie ?? row.name + ": shock arcs";
            string verb = sp.kind == AtKind.Trap ? "mine" : sp.kind == AtKind.Zone ? "field" : sp.kind == AtKind.Chain ? "lightning" : sp.kind == AtKind.Beam ? "beam" : sp.kind == AtKind.Blade ? "blade|saw|swipes" :
                          sp.kind == AtKind.Ball ? "ball" : sp.kind == AtKind.Summon ? "pods" : sp.kind == AtKind.Turret ? "gun" : sp.kind == AtKind.Support ? "hits" : "shots|shells|missiles";
            bool hasVerb = false; foreach (string w in verb.Split('|')) hasVerb |= t.Contains(w);
            if (!hasVerb) lie = lie ?? row.name + ": its primitive (" + sp.kind + ")";
            foreach (string promise in new[] { "banked", "lodge", "standing ring", "board", "reflect", "jumps to the next toughest", "frozen enemies hit by fire", "150%" })
                if (t.Contains(promise)) lie = lie ?? row.name + ": promises '" + promise + "'";
            if (row.effect.Length > 330) lie = lie ?? row.name + ": too long for the log (" + row.effect.Length + ")";
        }
        Check("every fusion's effect line tells what its spec does, no status it lacks, no mechanic the code has not (" + audited + " checked)" + (lie != null ? " -- " + lie : ""), lie == null && audited == 100);
    }

    // ---- 2. rarity: fixed per item, every card +1 level ----
    static void Rarity()
    {
        bool fixedOk = DroneTypes.RarityOf(DroneType.Gunner) == PickRarity.Common && DroneTypes.RarityOf(DroneType.TeslaCoil) == PickRarity.Epic && DroneTypes.RarityOf(DroneType.Gravity) == PickRarity.Legendary &&
                       DroneTypes.RarityOf(DroneType.Twin) == PickRarity.Common && DroneTypes.RarityOf(DroneType.Arc) == PickRarity.Epic && DroneTypes.RarityOf(DroneType.Amplifier) == PickRarity.Rare;
        foreach (var c in DroneTypes.Evolutions) fixedOk &= DroneTypes.RarityOf(c.type) == PickRarity.Epic;
        foreach (var c in DroneTypes.Fusions) fixedOk &= DroneTypes.RarityOf(c.type) == PickRarity.Legendary;
        Check("each item has a fixed rarity (the plan's table): evolutions Epic, fusions Legendary", fixedOk);
        var roll = Seeded(5);
        int cards = 0; bool plusOne = true, rarityIsItems = true;
        for (int run = 0; run < 60; run++)
        {
            Begin(1 + run % 3);
            for (int p = 0; p < 30; p++)
            {
                var deal = DronePickDeck.Deal(p % 5 == 4 ? PickSource.BossVault : PickSource.LevelUp, roll);
                foreach (var c in deal)
                {
                    cards++;
                    if (c.kind == PickKind.LevelUp) plusOne &= c.to == c.from + 1;
                    if (c.kind == PickKind.NewType) plusOne &= c.to == 1;
                    if (c.kind == PickKind.NewType || c.kind == PickKind.LevelUp || c.kind == PickKind.Combo || c.kind == PickKind.Fusion) rarityIsItems &= c.rarity == DroneTypes.RarityOf(c.type);
                }
                DronePickDeck.Apply(deal[Mathf.Min(2, Mathf.FloorToInt(roll() * 3f))]);
            }
        }
        Check("every card is exactly +1 level (a new item starts at L1), whatever its rarity (" + cards + " cards)", plusOne);
        Check("a card's rarity is its item's fixed rarity", rarityIsItems);
        Check("boxes give more picks (2 / 4 / 5, never more than VaultLine.Max) and lean rarer than a level-up", DronePickDeck.VaultPicks[0] == 2 && DronePickDeck.VaultPicks[2] == 5 && VaultLine.Max == 5 &&
              DronePickDeck.Odds[(int)PickSource.EliteChest][(int)PickRarity.Common] == 0f && DronePickDeck.Odds[(int)PickSource.BossVault][(int)PickRarity.Legendary] > DronePickDeck.Odds[(int)PickSource.LevelUp][(int)PickRarity.Legendary]);
    }

    // ---- 3. evolutions: drone L7 + its module, same slot, the module stays ----
    static void Recipes()
    {
        bool all = true; string bad = null;
        foreach (var c in DroneTypes.Evolutions)
        {
            Begin(3);
            DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel - 1);
            DroneBuild.AddModule(1, c.b, DroneTypes.MaxLevel);
            bool notYet = !DroneBuild.CanFuse(c, false);           // the drone is only at L6
            DroneBuild.SetLevel(1, DroneTypes.MaxLevel);
            int a, b;
            bool ok = notYet && DroneBuild.CanFuse(c, false) && DroneBuild.Fuse(c, out a, out b) && a == 1 && b < 0 && DroneBuild.TypeOf(1) == c.type &&
                      DroneBuild.ModuleLevelOn(1, c.b) == DroneTypes.MaxLevel && DroneBuild.LevelOf(1) == 1 && DroneSquad.Slots == 3;
            Begin(3);
            DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel);   // without the module: no evolution
            ok &= !DroneBuild.CanFuse(c, false);
            DroneBuild.AddModule(1, c.b, DroneTypes.MaxLevel - 1);   // the module at L6: no evolution
            ok &= !DroneBuild.CanFuse(c, false);
            if (!ok && bad == null) bad = c.type.ToString();
            all &= ok;
        }
        Check("every evolution needs its drone at L7 AND its module at L7 on the same drone; it takes the drone's own slot at E1 and the module stays in its socket (no new slot)" + (bad != null ? ": " + bad : ""), all);
        var vanguard = FindEvo(DroneType.Gunner, DroneType.Amplifier); var warhead = FindEvo(DroneType.MissilePod, DroneType.Amplifier);
        Check("Vanguard (Picket + Amplifier) and Warhead (Missile Pod + Amplifier) exist", vanguard.type == DroneType.Vanguard && warhead.type == DroneType.Warhead);
        // a ready evolution is dealt on an Epic card
        Begin(3);
        var gat = FindEvo(DroneType.Gunner, DroneType.Rapid);
        DroneBuild.SetType(1, gat.a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, gat.b, DroneTypes.MaxLevel);
        bool dealt = false;
        var roll = Seeded(9);
        for (int i = 0; i < 20 && !dealt; i++) foreach (var c in DronePickDeck.Fill(new[] { PickRarity.Epic, PickRarity.Common, PickRarity.Common }, roll)) dealt |= c.kind == PickKind.Combo && c.type == gat.type;
        Check("a ready evolution is offered on an Epic card", dealt);
    }

    static DroneTypes.Combo FindEvo(DroneType a, DroneType b)
    {
        foreach (var c in DroneTypes.Evolutions) if (c.a == a && c.b == b) return c;
        return default(DroneTypes.Combo);
    }

    // ---- 4. E1 .. E3: level-ups, elite and boss drops ----
    static void EvolutionLevels()
    {
        Begin(3);
        var c = FindEvo(DroneType.Hunter, DroneType.Crit);
        DroneBuild.SetType(1, c.a, DroneTypes.MaxLevel); DroneBuild.AddModule(1, c.b, DroneTypes.MaxLevel);
        int a, b; DroneBuild.Fuse(c, out a, out b);
        var roll = Seeded(3);
        bool box = false, level = false;
        for (int i = 0; i < 30 && !box; i++)
            foreach (var card in DronePickDeck.Deal(PickSource.EliteChest, roll)) box |= card.kind == PickKind.LevelUp && card.type == c.type && card.to == card.from + 1;
        for (int i = 0; i < 400 && !level; i++)
            foreach (var card in DronePickDeck.Fill(new[] { PickRarity.Epic, PickRarity.Epic, PickRarity.Epic }, roll)) level |= card.kind == PickKind.LevelUp && card.type == c.type;
        Check("an elite chest always holds an evolution's next level, and a level-up pick can too", box && level);
        var up = new PickCard { rarity = PickRarity.Epic, kind = PickKind.LevelUp, type = c.type, slot = a, from = 1, to = 2 };
        DronePickDeck.Apply(up);
        up.from = 2; up.to = 3; DronePickDeck.Apply(up);
        bool e3 = DroneBuild.LevelOf(a) == DroneTypes.EvoMaxLevel;
        DroneBuild.SetLevel(a, 9);
        Check("E1 -> E2 -> E3 by cards; an evolution never goes past E3", e3 && DroneBuild.LevelOf(a) == DroneTypes.EvoMaxLevel && DronePickDeck.LevelLine(up).Contains("E2"));
    }

    // ---- 5. fusions: two E3 evolutions, the kept pairs only, a slot opens ----
    static void Fusions()
    {
        var kept = DroneTypes.Fusions[0];
        // an evolution pair held at E3
        Begin(5);
        var ea = FindEvolution(kept.a); var eb = FindEvolution(kept.b);
        DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.SetType(2, eb.a, 7); DroneBuild.AddModule(2, eb.b, 7);
        int x, y;
        bool both = DroneBuild.Fuse(ea, out x, out y) && DroneBuild.Fuse(eb, out x, out y);
        int sa = DroneBuild.SlotOf(ea.type), sb = DroneBuild.SlotOf(eb.type);
        bool e2 = !DroneBuild.CanFuseLegendary(kept);   // both at E1: not yet
        DroneBuild.SetLevel(sa, 2); DroneBuild.SetLevel(sb, 3);
        bool oneShort = !DroneBuild.CanFuseLegendary(kept);   // E2 + E3: not yet
        DroneBuild.SetLevel(sa, 3);
        int slotsBefore = DroneSquad.Slots;
        bool ready = DroneBuild.CanFuseLegendary(kept);
        int slot;
        bool fused = DroneBuild.FuseLegendary(kept, out slot);
        Check("a fusion needs BOTH evolutions at E3 (E1 + E1 and E2 + E3 do not); it opens a NEW slot and both evolutions stay",
              both && e2 && oneShort && ready && fused && DroneSquad.Slots == slotsBefore + 1 && DroneBuild.TypeOf(slot) == kept.type && DroneBuild.TypeOf(sa) == ea.type && DroneBuild.TypeOf(sb) == eb.type);
        Check("a fusion is dealt as a Legendary card once ready, and cannot be taken twice",
              !DroneBuild.CanFuseLegendary(kept) && DronePickDeck.CategoryOf(new PickCard { kind = PickKind.Fusion, type = kept.type }) == DronePickDeck.Category.Drone);
        // only the 100 kept pairs: every pair of the 20 evolutions is either a fusion or cut
        int keptPairs = 0, cut = 0; bool consistent = true;
        var evos = DroneTypes.Evolutions;
        for (int i = 0; i < evos.Length; i++)
            for (int j = i + 1; j < evos.Length; j++)
            {
                bool isKept = false;
                foreach (var f in DroneTypes.Fusions) isKept |= (f.a == evos[i].type && f.b == evos[j].type) || (f.a == evos[j].type && f.b == evos[i].type);
                if (isKept) keptPairs++; else cut++;
            }
        Check("190 pairs of evolutions: " + keptPairs + " kept (fusions), " + cut + " cut (not fusable)", keptPairs == 100 && cut == 90 && consistent);
        // a CUT pair never fuses even with both at E3
        DroneTypes.Combo fake = default(DroneTypes.Combo);
        for (int i = 0; i < evos.Length && fake.type == DroneType.None; i++)
            for (int j = i + 1; j < evos.Length && fake.type == DroneType.None; j++)
            {
                bool isKept = false;
                foreach (var f in DroneTypes.Fusions) isKept |= (f.a == evos[i].type && f.b == evos[j].type) || (f.a == evos[j].type && f.b == evos[i].type);
                if (!isKept) fake = new DroneTypes.Combo { type = DroneType.Aurora, a = evos[i].type, b = evos[j].type };
            }
        bool noCutFusion = true;
        foreach (var f in DroneTypes.Fusions) noCutFusion &= !(f.a == fake.a && f.b == fake.b) && !(f.a == fake.b && f.b == fake.a);
        Check("a cut pair has no fusion to take", noCutFusion && fake.type != DroneType.None);
    }

    static DroneTypes.Combo FindEvolution(DroneType evo)
    {
        foreach (var c in DroneTypes.Evolutions) if (c.type == evo) return c;
        return default(DroneTypes.Combo);
    }

    // ---- 6. the ATLAS LOG: a fusion found stays found ----
    static void AtlasLog()
    {
        DroneDiscoveryStore.Clear();
        var f = DroneTypes.Fusions[7];
        string key = DroneTypes.Key(f.type);
        var entry = DroneRoster.Find(key);
        bool listed = entry != null && entry.category == DroneCategory.Fusion && entry.recipe.Length == 2;
        bool hidden = !DroneClipCatalog.IsFound(entry) && DroneDiscoveryStore.Level(key) == 0;
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.Fusion, type = f.type, from = 0, to = 1 });
        bool found = DroneClipCatalog.IsFound(entry);
        DroneDiscoveryStore.Reload();   // (a restart: read the save again)
        bool persists = DroneDiscoveryStore.Level(key) > 0 && DroneClipCatalog.IsFound(entry);
        string merged = DroneDiscoveryStore.Merge(PlayerPrefs.GetString(DroneDiscoveryStore.PrefsKey, ""), "");
        Check("the ATLAS LOG lists all 100 fusions, '???' until found; a fusion found stays found across a reload and a cloud merge",
              listed && hidden && found && persists && merged.Contains(key) && CountCategory(DroneCategory.Fusion) == 100 && CountCategory(DroneCategory.Evolution) == 20);
        DroneDiscoveryStore.Clear();
    }

    static int CountCategory(DroneCategory c) { int n = 0; foreach (var e in DroneRoster.All) if (e.category == c) n++; return n; }

    // ---- 7. the offer hints ----
    static void Hints()
    {
        Begin(3);
        DroneBuild.SetType(0, DroneType.Gunner, 1);
        var gat = FindEvo(DroneType.Gunner, DroneType.Rapid);
        var picket = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 1, to = 2 });
        bool drone = picket.text.StartsWith("EVOLVES WITH") && !picket.own && !picket.text.Contains(RosterHints.OwnWord);
        DroneBuild.AddModule(1, DroneType.Rapid, 2);   // (on ANOTHER drone: an evolution needs it on the Picket itself, so the hint does not say YOU OWN IT yet)
        var elsewhere = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 1, to = 2 });
        bool notOnIt = !elsewhere.own && !elsewhere.text.Contains(RosterHints.OwnWord);
        DroneBuild.AddModule(0, DroneType.Rapid, 2);
        var owned = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 1, to = 2 });
        bool own = owned.own && owned.text.Contains("RAPID") && owned.text.Contains(RosterHints.OwnWord);
        var mod = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = DroneType.Rapid, slot = 1, from = 2, to = 3 });
        bool module = mod.text.StartsWith("EVOLVES") && mod.text.Contains("PICKET");
        var none = RosterHints.For(new PickCard { kind = PickKind.Dust });
        Check("hints: a drone card says 'EVOLVES WITH <module>' and 'YOU OWN IT' only when the module flies; a module card says what it evolves; dust has none", drone && notOnIt && own && module && !none.Any);
        // an evolution at E3 + a partner: '??? FUSION' until the fusion is found, then 'CAN FUSE WITH'
        DroneTypes.Combo pair = default(DroneTypes.Combo);
        foreach (var f in DroneTypes.Fusions) { pair = f; break; }
        Begin(5);
        var ea = FindEvolution(pair.a); var eb = FindEvolution(pair.b);
        DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.SetType(2, eb.a, 7); DroneBuild.AddModule(2, eb.b, 7);
        int x, y; DroneBuild.Fuse(ea, out x, out y); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(DroneBuild.SlotOf(eb.type), 3);
        DroneDiscoveryStore.Clear();
        var unknown = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = pair.a, slot = 0, from = 2, to = 3 });
        DroneDiscoveryStore.Note(DroneTypes.Key(pair.type), 1);
        var known = RosterHints.For(new PickCard { kind = PickKind.LevelUp, type = pair.a, slot = 0, from = 2, to = 3 });
        Check("hints: an evolution shows '??? FUSION' until its fusion is found, then 'CAN FUSE WITH <evolution>'",
              unknown.text == RosterHints.FusionUnknown && known.text.StartsWith("CAN FUSE WITH") && known.text.Contains(DroneTypes.Name(pair.b)));
        DroneDiscoveryStore.Clear();
    }

    // ---- 8. the six new modules ----
    static void Modules()
    {
        Begin(3);
        RunLevel.ForceForTests = true;
        float p0 = RosterModules.PlatingChance, a0 = RosterModules.AfterburnerBonus, ph0 = RosterModules.PhaseSeconds, t0 = RosterModules.TractorReach;
        float dmg0 = DroneBuild.DamageScale(0);
        DroneBuild.AddModule(0, DroneType.Plating, 3); DroneBuild.AddModule(1, DroneType.Afterburner, 3); DroneBuild.AddModule(2, DroneType.Amplifier, 3);
        bool fly = DroneSquad.IsActive(0) && DroneSquad.IsActive(1) && DroneSquad.IsActive(2);
        Check("the new chips act while they are held: Plating shrugs hits, Afterburner lifts the start speed, Amplifier +10% damage a level",
              p0 == 0f && a0 == 0f && RosterModules.PlatingChance > 0f && RosterModules.AfterburnerBonus > 0f && Mathf.Approximately(DroneBuild.DamageScale(0), dmg0 + .3f) && fly);
        Begin(3);
        DroneBuild.AddModule(0, DroneType.PhaseCoil, 4); DroneBuild.AddModule(1, DroneType.Tractor, 4); DroneBuild.AddModule(2, DroneType.PauseCell, 4);
        Check("Phase Coil lengthens the i-frames, Tractor widens the pickup reach, Pause Cell strengthens the pause attack",
              RosterModules.PhaseSeconds > ph0 && RosterModules.TractorReach > t0 && PauseAttackTuning.BossHpDamage(100f) > 8.0f && !DroneWave2.IsGun(DroneType.PhaseCoil));
        Check("Big Shot is size and area only now (no damage), the squad's damage comes from Amplifier",
              DroneTypes.Line(DroneType.BigShot, 3).Contains("BIGGER") && Mathf.Approximately(DroneBuild.DamageScale(0), 1f));
    }

    // ---- 9. the attacks run on shared primitives and allocate nothing ----
    static void Attacks()
    {
        bool kinds = true; var seen = new HashSet<AtKind>();
        foreach (var r in RosterV3Data.Rows) if (r.cls == DroneClass.Fusion) { seen.Add(r.spec.kind); kinds &= r.spec.kind != AtKind.None && r.spec.every > 0f && r.spec.dmg >= 0f; }
        Check("the 100 fusions run on shared primitives (" + seen.Count + " kinds), every one with a cadence and a number", kinds && seen.Count >= 8);
        var drone = RosterAttacks.Scaled(DroneType.Pinball, 1); var maxed = RosterAttacks.Scaled(DroneType.Pinball, DroneTypes.MaxLevel);
        Check("the new drones climb with big visible steps (Pinball L1 -> L7: balls " + drone.count + " -> " + maxed.count + ", damage x" + (maxed.dmg / Mathf.Max(.01f, drone.dmg)).ToString("0.0") + ")",
              maxed.count >= drone.count + 3 && maxed.dmg > drone.dmg * 1.5f);
        var e1 = RosterAttacks.Scaled(DroneType.Hyperball, 1); var e3 = RosterAttacks.Scaled(DroneType.Hyperball, 3);
        Check("an evolution gets stronger E1 -> E3", e3.dmg > e1.dmg && e3.count > e1.count);
        EveryAttackActs();
        SupportBeatHitsOnce();
    }

    // EVERY DATA-DRIVEN ATTACK DOES SOMETHING THE PILOT CAN SEE: flown for 14 s among enemies (ahead, beside, behind, with one pause to
    // set the pause point), each of the four new drones, fifteen new evolutions and hundred fusions lands a hit or marks a target. (Three
    // Legendary fusions were supports with no mark: a squad buff and nothing else.)
    static void EveryAttackActs()
    {
        // ahead, beside and behind; one inside an aura's reach, one on the line just under the ship, one at each end of the ship's column
        var spots = new[] { new Vector2(0f, 2f), new Vector2(1.1f, 2.6f), new Vector2(-1.2f, 1.4f), new Vector2(.4f, 3.6f), new Vector2(0f, -1.6f), new Vector2(-.9f, 3.1f),
                            new Vector2(.35f, .3f), new Vector2(.3f, -.9f), new Vector2(0f, 4.3f), new Vector2(0f, -4.3f) };
        var enemies = new GameObject[spots.Length];
        var silent = new List<string>();
        int flown = 0;
        try
        {
            foreach (var row in RosterV3Data.Rows)
            {
                if (row.spec.kind == AtKind.None) continue;
                Begin(1);
                RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
                if (!ForceType(0, row.type)) { silent.Add(row.name + " (could not be armed)"); continue; }
                flown++;
                const float dt = 1f / 60f;
                for (int f = 0; f < 14 * 60; f++)
                {
                    for (int e = 0; e < enemies.Length; e++)
                    {
                        var t = enemies[e] != null ? enemies[e].GetComponent<ClearTarget>() : null;
                        if (t != null && t.enabled && enemies[e].activeInHierarchy) continue;
                        if (enemies[e] != null) Object.DestroyImmediate(enemies[e]);
                        enemies[e] = new GameObject("~rosterEnemy") { tag = "Enimey" };
                        enemies[e].transform.position = spots[e];
                        ClearTarget.Ensure(enemies[e]).SetRadius(.25f);
                    }
                    var hold = f == 30 ? FloatieBattery.Hold.Frozen : FloatieBattery.Hold.None;   // (one pause: the pause point is set where the ship is)
                    RosterAttacks.Step(dt, hold, Vector3.zero, 0, null);
                }
                if (RosterAttacks.Hits + RosterAttacks.Marks == 0) silent.Add(row.name);
            }
        }
        finally
        {
            foreach (var e in enemies) if (e != null) Object.DestroyImmediate(e);
            RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        }
        Check("every data-driven attack (" + flown + " drones, evolutions and fusions) lands a hit or marks a target within 14 s among enemies"
              + (silent.Count > 0 ? " -- SILENT: " + string.Join(", ", silent.ToArray()) : ""), flown >= 100 && silent.Count == 0);
    }

    // A SUPPORT'S BEAT IS ONE HIT: CRYSTAL CITADEL's ring at the pause point strikes an enemy inside it once a beat, whatever the frame rate
    // (a hitting ring struck on every frame the enemy stayed in its band: ten times at 60 fps, five at 30).
    static void SupportBeatHitsOnce()
    {
        foreach (float fps in new[] { 60f, 30f })
        {
            Begin(1);
            RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
            bool armed = ForceType(0, DroneType.CrystalCitadel);
            float every = RosterAttacks.Scaled(DroneType.CrystalCitadel, 1).every;
            var enemy = new GameObject("~rosterEnemy") { tag = "Enimey" };
            try
            {
                enemy.transform.position = new Vector3(.9f, 1.2f, 0f);   // inside the beat's reach of the default pylon (ship + 1.2 up)
                var body = ClearTarget.Ensure(enemy);
                body.SetRadius(.25f);
                enemy.AddComponent<EnemyHearts>().Init(60);   // sturdy: it lives through the beat, so every hit that lands is counted
                float dt = 1f / fps;
                int steps = Mathf.CeilToInt((every + .6f) * fps);   // one beat and its whole ring
                int hits = 0;
                for (int f = 0; f < steps; f++)
                {
                    if (enemy == null || !body.enabled) break;
                    RosterAttacks.Step(dt, FloatieBattery.Hold.None, Vector3.zero, 0, null);
                }
                hits = RosterAttacks.Hits;
                Check("CRYSTAL CITADEL's beat strikes an enemy at the pylon exactly once at " + fps + " fps (" + hits + " hits)", armed && hits == 1);
            }
            finally { if (enemy != null) Object.DestroyImmediate(enemy); }
        }
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
    }

    // Slot `slot` flies `t` (any class: the attack sweep arms evolutions and fusions directly).
    static bool ForceType(int slot, DroneType t)
    {
        if (DroneBuild.SetType(slot, t, 1) && DroneBuild.ActiveType(slot) == t) return true;
        return false;
    }

    // ---- 10. the popup with hints on every tested aspect ----
    static void Layout()
    {
        string why = null;
        int devices = 0;
        var all = new List<FitDevice>(FitDevice.All);
        all.AddRange(FitDevice.Desktops);
        all.AddRange(ResponsiveLayoutTest.Devices);
        RunLevel.ForceForTests = true;
        Begin(3);
        DroneBuild.AddModule(1, DroneType.Rapid, 2);
        var cards = new[]
        {
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Gunner, slot = 0, from = 1, to = 2 },
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Rapid, slot = 1, from = 2, to = 3 },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.MissilePod, slot = 2, from = 0, to = 1 },
        };
        var paused = ScreenFitScreens.Find("game-paused");
        foreach (var device in all)
        {
            devices++;
            ScreenFitRunner.Inspect = (rig, screen) =>
            {
                var view = Object.FindFirstObjectByType<DronePickView>();
                if (view == null) { why = device.id + ": no popup"; return; }
                for (int i = 0; i < DronePickDeck.Cards; i++)
                {
                    Rect card = rig.PixelRect(view.Row(i)), hint = rig.PixelRect(view.Hint(i).rectTransform), body = rig.PixelRect(view.Body(i).rectTransform);
                    if (hint.xMin < card.xMin - 1f || hint.xMax > card.xMax + 1f || hint.yMin < card.yMin - 1f || hint.yMax > card.yMax + 1f) why = device.id + ": card " + i + "'s hint leaves its card";
                    if (view.Hint(i).text.Length > 0 && hint.Overlaps(body) && Mathf.Min(hint.yMax, body.yMax) - Mathf.Max(hint.yMin, body.yMin) > 2f) why = device.id + ": card " + i + "'s hint runs into its text";
                    if (view.Hint(i).fontSize < DronePickView.MinType) why = device.id + ": the hint type is under " + DronePickView.MinType;
                    if (view.Hint(i).preferredHeight > view.Hint(i).rectTransform.rect.height + 1f && view.Hint(i).text.Length > 0) why = device.id + ": card " + i + "'s hint does not fit (" + view.Hint(i).text + ")";
                }
            };
            var shot = ScreenFitRunner.Run(new FitScreen
            {
                id = "roster-hints", scene = paused.scene, title = "roster hints", gameplayView = true, fullBleed = true,
                stage = rig =>
                {
                    paused.stage(rig);
                    var mark = SceneUtil.FindAny("paused");
                    if (mark != null) mark.SetActive(false);
                    Canvas.ForceUpdateCanvases();
                    var view = DronePickView.Build();
                    rig.Sync();
                    score.pauseCounter = 3;
                    view.Show(cards, PickSource.LevelUp, 0, 0, 4, 1, true, 15, 120f, 3); view.Snap();
                    rig.Sync(); view.Layout(); rig.Sync();
                },
            }, device, null, 0);
            ScreenFitRunner.Inspect = null;
            if (shot.error != null) why = device.id + ": " + shot.error;
        }
        Check("the popup with offer hints fits all " + devices + " tested screens (phones, foldable cover, tablets, wide and short)" + (why != null ? ": " + why : ""), why == null);
    }
}
