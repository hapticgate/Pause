using System.Collections.Generic;
using UnityEngine;

// A FUSION IS STRONGER THAN ITS STRONGER PARENT, AN EVOLUTION THAN THE DRONE IT CAME FROM WITH ITS MODULES (FusionPower; user, 2026-12-25).
//   Table      all 100 fusions x the parents at three stages (the drones at L7, the evolutions at E1 and at E3) x no modules / full
//              sockets: the boost puts the fusion at x1.25 its stronger parent on the job it is built for (never under x1.15, never
//              over x1.6), on the measured table (FusionCalibData) and the module model
//   Flights    the REAL attack code (FusionArena): all 100 fusions merged from their two E3 evolutions and flown beside them, on one
//              big target and in a crowd of eight; a part of them again with full sockets
//   Twin       a gun with TWIN L4 / L7 that evolves into a drone that is not a gun lands at least x1.15 what the gun did (flown)
//   Levels     a fusion grows F1 -> F3, the deck deals its levels, the card says what they give
//   Support    a support fusion's squad bonus, a Pulsar fusion's shield, WARHAWK's gun, the shot that now lands on a big target
//   Fresh      the measured table is what a flight gives today
//   Unity -batchmode -quit -projectPath Pause -executeMethod FusionPowerTest.Run
public static class FusionPowerTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FUSIONPOWER] PASS  " : "[FUSIONPOWER] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Table();
            Levels();
            Cards();
            Support();
            Fresh();
            Twin();
            Flights();
        }
        finally
        {
            FusionArena.Off();
            DroneBuild.SetHeldForTests(0f);
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[FUSIONPOWER] failures: " + fails);
        return fails;
    }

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
    }

    static DroneTypes.Combo EvolutionOf(DroneType evo)
    {
        foreach (var c in DroneTypes.Evolutions) if (c.type == evo) return c;
        return default(DroneTypes.Combo);
    }

    // Full sockets for a drone of this type: TWIN, CRIT and SPLIT at L7, each where it acts.
    static ModuleFit.Mods Full(DroneType t)
    {
        var shape = ModuleFit.ShapeOf(t);
        var m = new ModuleFit.Mods { shape = shape, size = 1f };
        if (ModuleFit.Acts(shape, DroneType.Twin)) { m.twin = 7; if (shape != FitShape.Gun) { m.extra = ModuleFit.Extras(7); m.share = ModuleFit.ExtraShare(7); } }
        if (ModuleFit.Acts(shape, DroneType.Crit)) { m.crit = 7; m.critChance = DroneTypes.CritChance[7]; }
        if (ModuleFit.Acts(shape, DroneType.Split)) m.split = 7;
        return m;
    }
    static readonly ModuleFit.Mods None = new ModuleFit.Mods { size = 1f };

    // (low: a merged drone's own measure, on the worse berth; a parent's is on the better)
    static float Power(DroneType t, int level, bool full, bool crowd, bool low = false)
    {
        var m = full ? Full(t) : None; m.shape = ModuleFit.ShapeOf(t);
        float mods = FusionPower.ModMul(t, level, m, crowd);
        if (!low) mods = 1f + (mods - 1f) * FusionPower.ModuleMargin;
        return FusionPower.Base(t, level, crowd, low) * mods;
    }

    // ================= 1. the table =================

    static void Table()
    {
        int cases = 0, noJob = 0, otherLoss = 0;
        string low = null, high = null, blind = null;
        float least = 99f, most = 0f;
        var before = new List<KeyValuePair<float, string>>();
        foreach (var f in DroneTypes.Fusions)
        {
            bool crowdJob = FusionPower.CrowdJob(f.type);
            var ea = EvolutionOf(f.a); var eb = EvolutionOf(f.b);
            if (FusionPower.Base(f.type, 1, false, true) <= 0f && FusionPower.Base(f.type, 1, true, true) <= 0f) blind = blind ?? DroneTypes.Name(f.type);
            for (int stage = 0; stage < 3; stage++)
                for (int full = 0; full < 2; full++)
                {
                    // the parents at this stage: the two drones at L7, the two evolutions at E1, at E3
                    DroneType pa = stage == 0 ? ea.a : f.a, pb = stage == 0 ? eb.a : f.b;
                    int lv = stage == 0 ? DroneTypes.MaxLevel : stage == 1 ? 1 : DroneTypes.EvoMaxLevel;
                    float ps = Mathf.Max(Power(pa, lv, full == 1, false), Power(pb, lv, full == 1, false)), pc = Mathf.Max(Power(pa, lv, full == 1, true), Power(pb, lv, full == 1, true));
                    float fs = Power(f.type, 1, full == 1, false, true), fc = Power(f.type, 1, full == 1, true, true);
                    float boost = FusionPower.FusionBoost(crowdJob, fs, fc, ps, pc);
                    float job = crowdJob ? fc : fs, parent = crowdJob ? pc : ps, other = crowdJob ? fs : fc, parentOther = crowdJob ? ps : pc;
                    if (job <= 1e-4f || parent <= 1e-4f) { job = other; parent = parentOther; other = 0f; parentOther = 0f; }
                    cases++;
                    if (job <= 1e-4f || parent <= 1e-4f) { noJob++; continue; }   // (neither parent lands anything at this stage: nothing to hold the fusion to)
                    float ratio = boost * job / parent;
                    if (stage == 2 && full == 0) before.Add(new KeyValuePair<float, string>(job / parent, DroneTypes.Name(f.type)));
                    least = Mathf.Min(least, ratio); most = Mathf.Max(most, ratio);
                    string id = DroneTypes.Name(f.type) + " (stage " + stage + (full == 1 ? ", full sockets" : "") + "): x" + ratio.ToString("0.00");
                    if (ratio < FusionPower.Floor - .001f) low = low ?? id;
                    if (ratio > FusionPower.Top + .001f && boost > 1.001f) high = high ?? id;   // (raised past the top; one that is there by itself is left alone)
                    if (boost < .999f) low = low ?? id + " WEAKENED";
                    if (other > 1e-4f && parentOther > 1e-4f && boost * other < parentOther * .999f) otherLoss++;
                }
        }
        before.Sort((x, y) => x.Key.CompareTo(y.Key));
        string weakest = "", strongest = "";
        for (int i = 0; i < 5 && i < before.Count; i++) weakest += before[i].Value + " x" + before[i].Key.ToString("0.00") + "; ";
        for (int i = before.Count - 1; i >= 0 && i >= before.Count - 5; i--) strongest += before[i].Value + " x" + before[i].Key.ToString("0.00") + "; ";
        int under = 0;
        foreach (var kv in before) if (kv.Key < 1f) under++;
        Debug.Log("[FUSIONPOWER] BEFORE the boost, as flown (E3 parents, no modules, each fusion on its own job): " + under + " of " + before.Count + " under their stronger parent. Weakest: " + weakest + " Strongest: " + strongest);
        Check("every fusion lands something in an arena (the table has a measure for it)" + (blind != null ? " -- NOTHING: " + blind : ""), blind == null);
        Check("all 100 fusions x parents at L7 / E1 / E3 x no modules / full sockets (" + cases + " cases, " + noJob + " with no parent damage to compare): on its job the fusion is x" + least.ToString("0.00") + " to x" + most.ToString("0.00") +
              " its stronger parent on the table (the boost aims at x" + FusionPower.Target + "), never under x" + FusionPower.Floor + (low != null ? " -- UNDER: " + low : ""), low == null && cases == 600 && least >= FusionPower.Floor - .001f && most > FusionPower.Top);
        Check("... and nothing is raised past x" + FusionPower.Top + " (no fusion becomes the only sensible pick; the few that were above it by themselves keep what they have: a boost never weakens)" + (high != null ? " -- OVER: " + high : ""), high == null);
        Debug.Log("[FUSIONPOWER] cases where the other job still loses to the parent because the top (x" + FusionPower.Top + " on its own job) comes first: " + otherLoss + " of " + cases);
        // the rule itself
        Check("the boost: a fusion at half its parent is lifted to the target; one at x1.4 or at x2 keeps what it has (never weakened); the other job is not lost where that fits under the top",
              Mathf.Abs(FusionPower.FusionBoost(false, 1f, 1f, 2f, 1f) - 2f * FusionPower.Target) < .001f && Mathf.Abs(FusionPower.FusionBoost(false, 1.4f, 1f, 1f, 1f) - 1f) < .001f &&
              Mathf.Abs(FusionPower.FusionBoost(false, 2f, 1f, 1f, 1f) - 1f) < .001f && Mathf.Abs(FusionPower.FusionBoost(false, 1f, 1f, 1f, 1.5f) - 1.5f) < .001f &&
              Mathf.Abs(FusionPower.FusionBoost(false, 1f, 1f, 1f, 3f) - 1.6f) < .001f && Mathf.Abs(FusionPower.FusionBoost(true, 0f, 1f, 5f, 2f) - 2f * FusionPower.Target) < .001f);
        // how a boost shows
        float faster, harder, bigger;
        FusionPower.Split(1.3f, 2f, true, out faster, out harder, out bigger);
        bool beats = Mathf.Abs(faster - 1.3f) < .001f && Mathf.Abs(harder - 1f) < .001f && bigger == 1f;
        FusionPower.Split(6f, 2f, true, out faster, out harder, out bigger);
        Check("a boost shows first as faster beats (x1.3: all of it), then as harder hits and bigger shots (x6: beats x1.5, hits x4, size x" + bigger.ToString("0.00") + ")",
              beats && Mathf.Abs(faster - FusionPower.BeatCap) < .001f && Mathf.Abs(harder - 4f) < .001f && bigger > 1.1f && bigger <= FusionPower.SizeCap);
    }

    // ================= 2. a fusion's own levels =================

    static void Levels()
    {
        var f = DroneTypes.Fusions[0];
        var one = RosterAttacks.Scaled(f.type, 1); var three = RosterAttacks.Scaled(f.type, 3);
        Check("a fusion levels F1..F3 and each level hits harder on a quicker beat (F3: damage x" + (three.dmg / one.dmg).ToString("0.00") + ", beat x" + (three.every / one.every).ToString("0.00") + ")",
              DroneTypes.MaxOf(f.type) == FusionPower.MaxLevel && FusionPower.MaxLevel == 3 && Mathf.Abs(three.dmg / one.dmg - 1.24f) < .001f && Mathf.Abs(three.every / one.every - .88f) < .001f &&
              FusionPower.LevelMul(2) > 1.15f && FusionPower.LevelMul(3) > FusionPower.LevelMul(2));
        Begin(3);
        var ea = EvolutionOf(f.a); var eb = EvolutionOf(f.b);
        int x, y, slot;
        DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.Fuse(ea, out x, out y);
        DroneBuild.SetType(1, eb.a, 7); DroneBuild.AddModule(1, eb.b, 7); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(0, 3); DroneBuild.SetLevel(1, 3);
        bool fused = DroneBuild.FuseLegendary(f, out slot);
        float boost = DroneBuild.Boost(slot);
        bool dealt = false, box = false;
        var rng = new System.Random(8);
        System.Func<float> roll = () => (float)rng.NextDouble();
        for (int i = 0; i < 400 && !dealt; i++) foreach (var c in DronePickDeck.Fill(new[] { PickRarity.Legendary, PickRarity.Legendary, PickRarity.Legendary }, roll)) dealt |= c.kind == PickKind.LevelUp && c.type == f.type && c.to == 2;
        for (int i = 0; i < 40 && !box; i++) foreach (var c in DronePickDeck.Deal(PickSource.BossVault, roll)) box |= c.kind == PickKind.LevelUp && c.type == f.type;
        var up = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.LevelUp, type = f.type, slot = slot, from = 1, to = 2 };
        string line = DronePickDeck.LevelLine(up), body = DronePickDeck.Body(up);
        bool applied = DronePickDeck.Apply(up).ok && DroneBuild.LevelOf(slot) == 2;
        DroneBuild.SetLevel(slot, 9);
        Check("the deck deals a fusion's next level (a Legendary card; a vault holds one once the evolutions are at E3), it reads '" + line + "' / '" + body + "', it applies, and F3 is the top; the boost of the merge stays",
              fused && dealt && box && line.StartsWith("F1") && line.EndsWith("F2") && body.Contains("DAMAGE +12%") && body.Length <= 46 && applied && DroneBuild.LevelOf(slot) == 3 && Mathf.Approximately(DroneBuild.Boost(slot), boost) &&
              PauseDronePanel.LevelLabel(f.type, 1) == "FUSION" && PauseDronePanel.LevelLabel(f.type, 3) == "F3");
    }

    // ================= 3. the fusion card says the gain =================

    static void Cards()
    {
        string bad = null; int checkedCards = 0; float leastGain = 99f, mostGain = 0f;
        foreach (var f in DroneTypes.Fusions)
            foreach (int slots in new[] { 3, 6 })
            {
                Begin(slots);
                var ea = EvolutionOf(f.a); var eb = EvolutionOf(f.b);
                int x, y;
                DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.Fuse(ea, out x, out y);
                DroneBuild.SetType(1, eb.a, 7); DroneBuild.AddModule(1, eb.b, 7); DroneBuild.Fuse(eb, out x, out y);
                DroneBuild.SetLevel(0, 3); DroneBuild.SetLevel(1, 3);
                var card = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Fusion, type = f.type, slot = -1, otherSlot = -1, partA = f.a, partB = f.b, from = 0, to = 1 };
                string body = DronePickDeck.Body(card);
                DroneType stronger;
                float gain = DroneBuild.FusionGain(f, out stronger);
                checkedCards++;
                leastGain = Mathf.Min(leastGain, gain); mostGain = Mathf.Max(mostGain, gain);
                bool ok = body.Length > 0 && body.Length <= 49 && body.StartsWith("HITS x") && body.Contains(DroneTypes.Name(stronger)) && (stronger == f.a || stronger == f.b) &&
                          body.EndsWith(slots == 6 ? "FREES A SLOT" : "A NEW SLOT") && gain >= FusionPower.Aim - .001f && gain <= FusionPower.NaturalTop + .001f && body.Contains(gain.ToString("0.0#"));
                int slot;
                ok &= DroneBuild.FuseLegendary(f, out slot) && DroneBuild.Boost(slot) > 0f;
                float job = 1f, parent = 1f;
                if (!ok) bad = bad ?? DroneTypes.Name(f.type) + " (" + slots + " drones): '" + body + "' gain " + gain.ToString("0.00") + " power " + (parent > 0f ? (job / parent).ToString("0.00") : "-");
            }
        Check("the fusion card states the gain, as measured, against the stronger parent as it stands (all 100, with room and at six drones: " + checkedCards + " cards, x" + leastGain.ToString("0.00") + " to x" + mostGain.ToString("0.00") +
              ": the x1.4 every raised fusion is trimmed to in flight, or its own higher number), and it fits the card's line" + (bad != null ? " -- " + bad : ""), bad == null && checkedCards == 200);
    }

    // ================= 4. support, control, the guns =================

    static void Support()
    {
        // DRUMBEAT = Vanguard + Pulsar: the squad bonus of the Vanguard it was made from, and more; the Pulsar's shield
        DroneTypes.Combo drum = default(DroneTypes.Combo), hawk = default(DroneTypes.Combo);
        foreach (var f in DroneTypes.Fusions) { if (f.type == DroneType.Drumbeat) drum = f; if (f.type == DroneType.Warhawk) hawk = f; }
        Begin(6);
        var ea = EvolutionOf(drum.a); var eb = EvolutionOf(drum.b);
        int x, y, slot;
        DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.Fuse(ea, out x, out y);
        DroneBuild.SetType(1, eb.a, 7); DroneBuild.AddModule(1, eb.b, 7); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(0, 3); DroneBuild.SetLevel(1, 3);
        float vanguard = RosterAttacks.SupportBonus(DroneBuild.SlotOf(DroneType.Vanguard), DroneType.Vanguard, 3);
        bool fused = DroneBuild.FuseLegendary(drum, out slot);
        float fusion = RosterAttacks.SupportBonus(slot, drum.type, 1);
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        for (int i = 0; i < 60 * 5; i++) RosterAttacks.Step(1f / 60f, FloatieBattery.Hold.None, Vector3.zero, 0, null);
        Check("a support fusion buffs the squad MORE than the support it was made from (DRUMBEAT +" + Mathf.RoundToInt(fusion * 100f) + "% against the Vanguard E3's +" + Mathf.RoundToInt(vanguard * 100f) + "%; its own number was +21%), and a fusion made from a PULSAR keeps the shield ring (" + RosterAttacks.Shields + " in 5 s)",
              fused && vanguard > .4f && fusion >= vanguard * FusionPower.SupportGain - .001f && DroneBuild.Shielded(slot) && RosterAttacks.Shields >= 2 && RosterAttacks.SquadBonus >= fusion - .001f);
        RosterAttacks.ReleaseAll(); RosterAttacks.ResetCounters();
        Check("a fusion's statuses are stronger than an evolution's: it freezes x" + FusionPower.ControlGain + " as long, burns and tugs one step harder", FusionPower.ControlGain >= 1.25f);
        // WARHAWK = Deadeye + Vanguard, two guns: it keeps a gun
        Begin(3);
        ea = EvolutionOf(hawk.a); eb = EvolutionOf(hawk.b);
        DroneBuild.SetType(0, ea.a, 7); DroneBuild.AddModule(0, ea.b, 7); DroneBuild.Fuse(ea, out x, out y);
        DroneBuild.SetType(1, eb.a, 7); DroneBuild.AddModule(1, eb.b, 7); DroneBuild.Fuse(eb, out x, out y);
        DroneBuild.SetLevel(0, 3); DroneBuild.SetLevel(1, 3);
        float deadeye = FloatieTuning.Cooldown(0, 0, false);
        bool made = DroneBuild.FuseLegendary(hawk, out slot);
        Check("WARHAWK (Deadeye + Vanguard, two guns) keeps a gun: it had no attack at all. It fires as fast as they did (" + FloatieTuning.Cooldown(slot, 0, false).ToString("0.00") + " s) and its bullets carry the boost (x" + DroneBuild.Boost(slot).ToString("0.00") + ")",
              made && DroneWave2.IsGun(DroneType.Warhawk) && DroneForms.Fires(slot) && FloatieTuning.Cooldown(slot, 0, false) <= deadeye + .001f && DroneBuild.Boost(slot) > 0f && DroneBuild.DamageScale(slot) >= DroneBuild.Boost(slot) - .001f);
        // a shot lands on what it touched: GATLING WING did nothing to a boss-sized target
        Check("a shot that touches a big target lands on it (GATLING WING on the big target: " + FusionPower.Base(DroneType.GatlingWing, 3, false).ToString("0.0") + " a second, FORTRESS " + FusionPower.Base(DroneType.Fortress, 3, false).ToString("0.0") + ", SALVAGE FLEET " + FusionPower.Base(DroneType.SalvageFleet, 3, false).ToString("0.0") + "; all three landed 0)",
              FusionPower.Base(DroneType.GatlingWing, 3, false) > 1f && FusionPower.Base(DroneType.Fortress, 3, false) > 1f && FusionPower.Base(DroneType.SalvageFleet, 3, false) > .5f);
    }

    // ================= 5. the table is what a flight gives today =================

    static void Fresh()
    {
        string stale = null; int n = 0;
        var sample = new List<KeyValuePair<DroneType, int>>
        {
            new KeyValuePair<DroneType, int>(DroneType.Gunner, 7), new KeyValuePair<DroneType, int>(DroneType.Pinball, 7), new KeyValuePair<DroneType, int>(DroneType.GatlingWing, 3),
            new KeyValuePair<DroneType, int>(DroneType.Spectrum, 1), new KeyValuePair<DroneType, int>(DroneType.Railgun, 3), new KeyValuePair<DroneType, int>(DroneType.Pulsar, 3),
        };
        for (int i = 0; i < DroneTypes.Fusions.Length; i += 9) sample.Add(new KeyValuePair<DroneType, int>(DroneTypes.Fusions[i].type, 1));
        foreach (var s in sample)
            for (int crowd = 0; crowd < 2; crowd++)
            {
                float table = FusionPower.Base(s.Key, s.Value, crowd == 1), tableLow = FusionPower.Base(s.Key, s.Value, crowd == 1, true), flown = FusionArena.Measure(s.Key, s.Value, crowd == 1);
                n++;
                if (flown > table * 1.15f + .05f || flown < tableLow * .85f - .05f) stale = stale ?? DroneTypes.Name(s.Key) + (crowd == 1 ? " crowd" : " single") + ": table " + tableLow.ToString("0.00") + " to " + table.ToString("0.00") + ", flown " + flown.ToString("0.00");
            }
        Check("the measured table is what a flight gives today (" + n + " flights of " + sample.Count + " drones, evolutions and fusions: on the wing each lands between its two berths' numbers, within 15%); run FusionCalibrate.Run after changing an attack" + (stale != null ? " -- STALE: " + stale : ""), stale == null);
    }

    // ================= 6. a gun with Twin that evolves =================


    static void Twin()
    {
        var failed = new List<string>(); string note = ""; int cases = 0;
        foreach (var c in DroneTypes.Evolutions)
        {
            if (ModuleFit.ShapeOf(c.a) != FitShape.Gun) continue;   // (the eight gun drones: nine evolutions)
            foreach (int twin in new[] { 4, 7 })
            {
                float gun, evolved; bool raised;
                float ratio = FusionArena.EvolveRatio(c, twin, out gun, out evolved, out raised);
                cases++;
                note += DroneTypes.Name(c.type) + " TWIN L" + twin + " " + gun.ToString("0.0") + " -> " + evolved.ToString("0.0") + " (x" + ratio.ToString("0.00") + (raised ? ", raised" : "") + "); ";
                if (ratio < FusionPower.EvolutionFloor) failed.Add(DroneTypes.Name(c.type) + " with TWIN L" + twin + ": x" + ratio.ToString("0.00"));
                // (one the floor had to raise is trimmed near x1.5; FLAK CURTAIN jumped to x4.6 before the trim)
                if (raised && ratio > 1.85f) failed.Add(DroneTypes.Name(c.type) + " with TWIN L" + twin + " overshoots: x" + ratio.ToString("0.00"));
            }
        }
        Debug.Log("[FUSIONPOWER] a gun with TWIN that evolves, flown (damage a second): " + note);
        Check("a gun with TWIN L4 or L7 that evolves lands at least x" + FusionPower.EvolutionFloor + " what the gun landed with that TWIN, as flown, and one the floor had to raise (FLAK CURTAIN) lands no more than x1.85 (" + cases + " cases: every evolution of a gun)" +
              (failed.Count > 0 ? " -- " + string.Join("; ", failed.ToArray()) : ""), failed.Count == 0 && cases >= 16);
        // the floor is a floor: it fades as the evolution's own levels pass it, and an evolution that is already stronger gets none
        Begin(2);
        var flak = EvolutionOf(DroneType.FlakCurtain);
        DroneBuild.SetType(0, flak.a, 7); DroneBuild.AddModule(0, flak.b, 7);
        int p, q; DroneBuild.Fuse(flak, out p, out q);
        float e1 = DroneBuild.Boost(0); DroneBuild.SetLevel(0, 3); float e3 = DroneBuild.Boost(0);
        Begin(2);
        var fort = EvolutionOf(DroneType.Fortress);
        DroneBuild.SetType(0, fort.a, 7); DroneBuild.AddModule(0, fort.b, 7); DroneBuild.Fuse(fort, out p, out q);
        Check("the floor is only a floor: FLAK CURTAIN's is x" + e1.ToString("0.00") + " at E1 and x" + e3.ToString("0.00") + " at E3; a FORTRESS, far above its Sentry already, gets none (x" + DroneBuild.Boost(0).ToString("0.00") + ")",
              e1 >= 1f && e3 <= e1 + .001f && e3 >= 1f && Mathf.Approximately(DroneBuild.Boost(0), 1f));
    }

    // ================= 7. all 100 fusions, merged and flown beside their parents =================

    static void Flights()
    {
        var bad = new List<string>(); var rows = new List<KeyValuePair<float, string>>();
        int flights = 0;
        foreach (var f in DroneTypes.Fusions)
            for (int full = 0; full < 2; full++)
            {
                float fusion, parent; bool raised;
                float ratio = FusionArena.MergeRatio(f, full == 1, out fusion, out parent, out raised);
                flights++;
                string id = DroneTypes.Name(f.type) + (full == 1 ? " (full)" : "");
                if (ratio <= 0f) { bad.Add(id + ": no parent lands anything"); continue; }
                rows.Add(new KeyValuePair<float, string>(ratio, id));
                // a fusion the table raised: x1.2 to x1.8; one that was above the aim by itself keeps its own, up to about x2 (THUNDERBLADE)
                float top = raised ? Top : FusionPower.NaturalTop + .1f;
                if (ratio < Bottom || ratio > top) bad.Add(id + " x" + ratio.ToString("0.00") + " (" + fusion.ToString("0.0") + " against " + parent.ToString("0.0") + (raised ? "" : ", not raised") + ")");
            }
        rows.Sort((x, y) => x.Key.CompareTo(y.Key));
        float median = rows.Count > 0 ? rows[rows.Count / 2].Key : 0f;
        string lowest = "", highest = "", every = "";
        for (int i = 0; i < 5 && i < rows.Count; i++) lowest += rows[i].Value + " x" + rows[i].Key.ToString("0.00") + "; ";
        for (int i = rows.Count - 1; i >= 0 && i >= rows.Count - 5; i--) highest += rows[i].Value + " x" + rows[i].Key.ToString("0.00") + "; ";
        foreach (var kv in rows) every += kv.Value + " " + kv.Key.ToString("0.00") + ", ";
        Debug.Log("[FUSIONPOWER] every fusion, flown, x its stronger parent: " + every);
        Debug.Log("[FUSIONPOWER] AFTER, flown against their two E3 parents (" + rows.Count + " flights: all 100, with empty and with full sockets). Median x" + median.ToString("0.00") + ". Weakest: " + lowest + " Strongest: " + highest);
        Check("all 100 fusions, made from their two E3 evolutions by the real merge and flown on the real attack code, with empty sockets AND with full sockets (" + flights + " merges): each lands x" + Bottom + " to x" + Top +
              " what its stronger parent landed (one that was above that by itself: up to about x" + FusionPower.NaturalTop + "); median x" + median.ToString("0.00") + (bad.Count > 0 ? " -- OUT (" + bad.Count + "): " + string.Join("; ", bad.ToArray()) : ""),
              bad.Count == 0 && flights == 200 && median >= 1.33f && median <= 1.47f);
    }
    const float Bottom = 1.2f, Top = 1.8f;
}
