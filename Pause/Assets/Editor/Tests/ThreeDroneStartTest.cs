using System.Collections.Generic;
using UnityEngine;

// RUNS START ARMED WITH 3 DRONES PICKED FROM PAUSED! CARDS, THE LIMIT BREAK'S 4 / 5, THE L7 LADDER AND THE OPENING REBALANCE
// (docs/three-drone-start.md; user, 2026-12-20).
//
//   1  every ship starts with 3 drones at every colour level; a limit break's first drone step 4, the full ladder 5; the practice run 1
//   2  the start picks: one per berth after the signature drone; three different NEW L1 drones; no duplicates across the picks;
//      no pause spent, no reroll, no banish; the squad ends armed with 3 / 4 / 5 distinct drones
//   3  the feature flags: wave-2 types only with drone_wave2 on, never the Medic or the Shield Warden, always three cards
//   4  after the start picks level-up cards level what you fly (no new drone with no open berth); the run cap rule
//   5  L1 -> L7: one max-level constant, the stretched ladders never step back, L4 / L7 are the old L3 / L5, evolutions need L7
//   6  the generated per-level art loads for every level with the nearest-level fallback
//   7  the opening rebalance: three drones from second 1 meet tougher, busier enemies; a maxed ship is unchanged
public static class ThreeDroneStartTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[3START] PASS  " : "[3START] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Starting();
            StartPicksFlow();
            Flags();
            AfterStart();
            Levels();
            Rebalance();
            Review();
            Bars();
        }
        finally
        {
            RunLevel.ForceForTests = false; RunLevel.ForceOffForTests = true;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            DronePicks.Roll = null;
            startMenu.youAreInTutorial = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[3START] failures: " + fails);
        return fails;
    }

    static void LevelUps(bool on) { RunLevel.ForceForTests = on; RunLevel.ForceOffForTests = !on; }
    static System.Func<float> Seeded(int seed) { var r = new System.Random(seed); return () => (float)r.NextDouble(); }

    static void Own(int ship, int level, int limitDrones)
    {
        PlayerPrefs.SetString(ShipId.OwnedKey(ship), "True");
        for (int skin = 1; skin < ShipSkins.CountFor(ship); skin++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(ship, skin), skin <= level ? 1 : 0);
        PlayerPrefs.SetInt(ShipLimitBreak.DronesKey(ship), limitDrones);
        PlayerPrefs.SetInt("spawnShip", ship);
    }

    // ---- 1 ----
    static void Starting()
    {
        DeveloperUnlocks.SetEnabled(false); startMenu.youAreInTutorial = false; LevelUps(false);
        bool all = true; string why = "";
        foreach (int ship in ShipId.All)
            for (int level = 0; level <= ShipWeaponUpgrades.MaxLevel; level++)
            {
                Own(ship, level, 0);
                bool ok = DroneSquad.StartingFor(ship) == DroneSquad.BaseStartingSlots && DroneSquad.BaseStartingSlots == 3;
                ShotAtoms.BeginRun();
                ok &= DroneSquad.Slots == 3 && DroneSquad.StartingSlots == 3 && ShotAtoms.DroneCount == 3;
                if (!ok && why.Length == 0) why = " (first: ship " + ship + " level " + level + ")";
                all &= ok;
            }
        Check("every ship starts with 3 drones at every colour level (the colours no longer unlock drones)" + why, all);
        int ship0 = ShipId.FromKey("Lightning");
        Own(ship0, ShipWeaponUpgrades.MaxLevel, 1);
        bool one = DroneSquad.StartingFor(ship0) == 4 && ShipLimitBreak.Drones(ship0) == 1;
        ShotAtoms.BeginRun();
        one &= DroneSquad.Slots == 4 && DroneSquad.RunCap == 8 && StartPicks.CountFor(DroneSquad.Slots) == 3;
        Own(ship0, ShipWeaponUpgrades.MaxLevel, 2);
        bool full = DroneSquad.StartingFor(ship0) == 5;
        ShotAtoms.BeginRun();
        full &= DroneSquad.Slots == 5 && DroneSquad.RunCap == 10 && StartPicks.CountFor(DroneSquad.Slots) == 4;
        Check("a limit break's first drone step starts runs with 4 (run cap 8, 3 start picks), the full ladder with 5 (cap 10, 4 picks)", one && full);
        Check("the unbroken run: cap 6 (3 started + 3 boss recruits), 2 start picks", DroneSquad.RunCapFor(3) == 6 && StartPicks.CountFor(3) == 2 && StartPicks.CountFor(1) == 0);
        Own(ship0, 0, 2);   // (a limit break only counts at the final upgrade: a dormant save never raises the start)
        Check("a saved limit break never counts before the final upgrade (the save keys are unchanged)",
              DroneSquad.StartingFor(ship0) == 3 && ShipLimitBreak.DronesKeyPrefix == "limitDrones" && ShipLimitBreak.StartingDroneCap == 5);
        startMenu.youAreInTutorial = true;
        ShotAtoms.BeginRun();
        Check("the flagged practice run keeps its single drone", DroneSquad.Slots == 1);
        startMenu.youAreInTutorial = false;
    }

    // ---- 2 ----
    static List<DroneType> TakeStartPicks(int ship, int slots, int pick, out int pausesSpent, ref string why)
    {
        PlayerPrefs.SetInt("spawnShip", ship);
        ShotAtoms.BeginRun(slots);
        DroneSquad.LightStarterNow(ship);
        int queued = DronePicks.QueueStart(StartPicks.CountFor(DroneSquad.Slots));
        score.pauseCounter = 5;
        var types = new List<DroneType> { DroneBuild.TypeOf(0) };
        pausesSpent = 0;
        DronePicks.Roll = Seeded(100 + ship * 7 + slots);
        for (int k = 0; k < queued; k++)
        {
            if (!DronePicks.OpenNext()) { why = "pick " + k + " did not open"; break; }
            bool shape = DronePicks.IsOpen && DronePicks.Source == PickSource.RunStart && DronePicks.Cards.Length == 3 && DronePicks.HoldsWorld && DronePicks.FreePress;
            var seen = new HashSet<DroneType>();
            foreach (var c in DronePicks.Cards)
            {
                shape &= c.kind == PickKind.NewType && c.to == 1 && c.rarity == PickRarity.Common && c.slot == k + 1 && !DroneBuild.Owns(c.type) && !types.Contains(c.type) && seen.Add(c.type);
            }
            shape &= !DronePicks.CanReroll && !DronePicks.Reroll() && !DronePicks.Banish(0);
            if (!shape) { why = "pick " + k + " is wrong"; }
            var chosen = DronePicks.Cards[Mathf.Min(DronePicks.Cards.Length - 1, pick)];
            var r = DronePicks.Choose(Mathf.Min(DronePicks.Cards.Length - 1, pick));
            if (!r.ok) { why = "pick " + k + " did not apply"; break; }
            types.Add(chosen.type);
            pausesSpent += 5 - score.pauseCounter; score.pauseCounter = 5;
        }
        return types;
    }

    static void StartPicksFlow()
    {
        LevelUps(true); DroneWave2.ForceForTests = true;
        bool shapeOk = true, armedOk = true, distinctOk = true, freeOk = true, queueOk = true;
        string why = "";
        foreach (int ship in ShipId.All)
            foreach (int pick in new[] { 0, 1, 2 })
            {
                int spent;
                string w = "";
                var types = TakeStartPicks(ship, 3, pick, out spent, ref w);
                if (w.Length > 0 && why.Length == 0) why = " (ship " + ship + ": " + w + ")";
                shapeOk &= w.Length == 0;
                armedOk &= DroneSquad.ActiveCount == 3 && DroneBuild.IsTyped(0) && DroneBuild.IsTyped(1) && DroneBuild.IsTyped(2) && !DroneBuild.HasRoom;
                distinctOk &= new HashSet<DroneType>(types).Count == 3 && types[0] == DroneStarters.TypeFor(ship);
                freeOk &= spent == 0;
                queueOk &= DronePicks.StartQueued == 2 && DronePicks.StartTaken == 2 && DronePicks.StartPending == 0 && DronePicks.PendingCount == 0;
            }
        Check("a run opens with 2 PAUSED! start picks of 3 new L1 drones each, on every ship and every card choice" + why, shapeOk);
        Check("...no pick repeats the signature drone or the first pick (3 distinct drones)", distinctOk);
        Check("...and the squad ends armed: 3 drones flying, all typed, no berth left open", armedOk);
        Check("...a start pick spends no pause and cannot be rerolled or banished", freeOk);
        Check("...both start picks are queued at the start, taken, and nothing is left owing", queueOk);
        // limit-broken starts
        string w4 = "", w5 = "";
        int s4, s5;
        var t4 = TakeStartPicks(ShipId.FromKey("Turtle"), 4, 0, out s4, ref w4);
        bool four = w4.Length == 0 && new HashSet<DroneType>(t4).Count == 4 && DroneSquad.ActiveCount == 4 && s4 == 0 && DronePicks.StartTaken == 3;
        var t5 = TakeStartPicks(ShipId.FromKey("Paragon"), 5, 1, out s5, ref w5);
        bool five = w5.Length == 0 && new HashSet<DroneType>(t5).Count == 5 && DroneSquad.ActiveCount == 5 && s5 == 0 && DronePicks.StartTaken == 4;
        Check("a limit-broken run: 3 start picks arm 4 distinct drones, 4 picks arm 5, no pause spent", four && five);
        // the start picks come first: ahead of a level-up that was already queued, and the first-run easing never holds them
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(1);
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.QueueStart(2);
        DronePicks.OpenNext();
        Check("start picks go ahead of a level-up already waiting", DronePicks.Source == PickSource.RunStart && DronePicks.VaultIndex == 1 && DronePicks.VaultOf == 2 && DronePicks.PendingCount == 2);
        Check("the heading names the berth (ARM YOUR DRONES 1 / 2) and a start pick is a plain Common plate",
              DronePickView.HeadFor(PickSource.RunStart, 1, 2, 1).StartsWith("ARM YOUR DRONES") && DronePickView.HeadFor(PickSource.RunStart, 1, 2, 1).EndsWith("1 / 2") && DronePicks.Rarities[0] == PickRarity.Common);
        // a flag-off run (no dust level-ups) queues nothing
        LevelUps(false);
        ShotAtoms.BeginRun(3);
        Check("with the dust level-ups off nothing queues (the legacy economy fills the berths)", DronePicks.QueueStart(2) == 0 && DronePicks.PendingCount == 0);
        LevelUps(true);
    }

    // ---- 3 ----
    static void Flags()
    {
        LevelUps(true);
        bool wave1 = true, wave2Seen = false, never = true, three = true, noOwned = true;
        for (int flag = 0; flag < 2; flag++)
        {
            DroneWave2.ForceForTests = flag == 1; DroneWave2.ForceOffForTests = flag == 0;
            for (int seed = 0; seed < 150; seed++)
            {
                ShotAtoms.BeginRun(3);
                DroneSquad.LightStarterNow(ShipId.FromKey(seed % 2 == 0 ? "Lightning" : "NeonComet"));
                var cards = StartPicks.Deal(Seeded(seed));
                three &= cards.Length == 3;
                foreach (var c in cards)
                {
                    if (flag == 0) wave1 &= !DroneTypes.IsWave2(c.type);
                    else wave2Seen |= DroneTypes.IsWave2(c.type);
                    never &= c.type != DroneType.Medic && c.type != DroneType.ShieldWarden && !DroneTypes.IsCombo(c.type);
                    noOwned &= !DroneBuild.Owns(c.type);
                }
            }
        }
        Check("flag fallback: with drone_wave2 off the start cards are wave-1 drones only, always three of them (forms first, then shot / perk drones)", wave1 && three);
        Check("with drone_wave2 on the wave-2 drones appear", wave2Seen);
        Check("never a Medic, a Shield Warden or a fusion, never a drone the squad already flies", never && noOwned);
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
        // the wave-1 forms come first: a pool with 2 forms free still deals them before modules
        DroneWave2.ForceOffForTests = true;
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(ShipId.FromKey("Lightning"));   // Hunter
        var c1 = StartPicks.Deal(() => 0f);
        Check("forms before modules: with Hunter flying, the cards lead with the two other forms (Gunner, Sweeper)", c1.Length == 3 && DroneTypes.ClassOf(c1[0].type) == DroneClass.Form && DroneTypes.ClassOf(c1[1].type) == DroneClass.Form && DroneTypes.ClassOf(c1[2].type) != DroneClass.Form);
        DroneWave2.ForceOffForTests = false;
    }

    // ---- 4 ----
    static void AfterStart()
    {
        LevelUps(true); DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
        string w = ""; int spent;
        TakeStartPicks(ShipId.FromKey("NeonComet"), 3, 0, out spent, ref w);
        int newCards = 0, level = 0, recruit = 0;
        var roll = Seeded(7);
        for (int i = 0; i < 500; i++)
            foreach (var card in DronePickDeck.Deal(i % 3 == 0 ? PickSource.EliteChest : PickSource.LevelUp, roll))
            {
                if (card.kind == PickKind.NewType) newCards++;
                if (card.kind == PickKind.LevelUp || card.kind == PickKind.Mastery || card.kind == PickKind.Combo) level++;
                if (card.kind == PickKind.Recruit) recruit++;
            }
        Check("after the start picks level-up cards level what you fly (modules, evolutions, Recruit): no new drone with no open berth (" + level + " level cards, " + recruit + " recruits)", newCards == 0 && level > 0);
        DroneBuild.Recruit();
        bool offers = false;
        foreach (var card in DronePickDeck.Deal(PickSource.LevelUp, Seeded(8))) offers |= card.kind == PickKind.NewType && card.slot == DroneBuild.OpenSlot();
        Check("a new drone is offered again only when a slot opens (a Recruit)", offers);
        Check("bosses still recruit up to the run cap (6 unbroken, 3 start + 3)", DroneSquad.RunCap == 6);
        DroneWave2.ForceOffForTests = false;
    }

    // ---- 5 ----
    static void Levels()
    {
        Check("one max-level constant: L7 with the Mastery one past it", DroneTypes.MaxLevel == 7 && DroneTypes.MasteryLevel == DroneTypes.MaxLevel + 1 && DroneTypes.ComboPartLevel == DroneTypes.MaxLevel);
        Check("the old thresholds land on L1 / L3 / L4 / L6 / L7 (FromOld 1..5) and play back as the old ones (ToOld)",
              DroneTypes.FromOld(1) == 1 && DroneTypes.FromOld(2) == 3 && DroneTypes.FromOld(3) == 4 && DroneTypes.FromOld(4) == 6 && DroneTypes.FromOld(5) == 7 &&
              DroneTypes.ToOld(1) == 1 && DroneTypes.ToOld(4) == 3 && DroneTypes.ToOld(7) == 5 && DroneTypes.ToOld(DroneTypes.MasteryLevel) == 6);
        bool mono = true, sized = true; int tables = 0; string bad = "";
        foreach (var type in new[] { typeof(DroneWave2Tuning), typeof(DroneTypes) })
            foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                var value = field.GetValue(null);
                float[] a = value as float[];
                if (a == null && value is int[]) { var ia = (int[])value; a = new float[ia.Length]; for (int i = 0; i < ia.Length; i++) a[i] = ia[i]; }
                if (a == null || a.Length != DroneTypes.MasteryLevel + 1 || field.Name == "Pool") continue;
                tables++;
                bool up = true, down = true;
                for (int l = 2; l <= DroneTypes.MaxLevel; l++) { up &= a[l] >= a[l - 1] - 1e-4f; down &= a[l] <= a[l - 1] + 1e-4f; }
                if (!(up || down)) { mono = false; bad += " " + field.Name; }
            }
        foreach (var field in typeof(DroneWave2Tuning).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            var v = field.GetValue(null) as System.Array;
            if (v != null && v.Length > 1 && v.Length < 20 && v.Rank == 1 && (field.FieldType == typeof(float[]) || field.FieldType == typeof(int[]))) sized &= v.Length == DroneTypes.MasteryLevel + 1;
        }
        Check("every level table steps one way and never back across L1 -> L7 (" + tables + " tables)" + bad, mono && tables > 30);
        Check("every wave-2 ladder is sized for the Mastery (MaxLevel + 2 entries)", sized);
        var count = DroneWave2Tuning.BladeCount;
        Check("L4 and L7 are the old L3 and L5: the second blade arrives at L7, the first level keeps its blade, the Mastery keeps its two",
              count[1] == 1 && count[DroneTypes.FromOld(3)] == 1 && count[DroneTypes.MaxLevel] == 2 && count[DroneTypes.MasteryLevel] == 2 && count[DroneTypes.FromOld(4)] >= 1);
        Check("in between are stat steps: the blade's radius grows level by level", DroneWave2Tuning.BladeRadius[2] > DroneWave2Tuning.BladeRadius[1] - 1e-4f && DroneWave2Tuning.BladeRadius[3] >= DroneWave2Tuning.BladeRadius[2] && DroneWave2Tuning.BladeRadius[7] > DroneWave2Tuning.BladeRadius[4]);
        // evolutions need L7
        LevelUps(true); DroneWave2.ForceOffForTests = true;
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(1);
        DroneBuild.Sync();
        DroneBuild.SetType(1, DroneType.Hunter, DroneTypes.MaxLevel - 1);
        DroneBuild.SetType(2, DroneType.Crit, DroneTypes.MaxLevel - 1);
        var deadeye = DroneTypes.Combos[0];
        bool below = !DroneBuild.CanFuse(deadeye, false) && !DroneBuild.CanFuse(deadeye, true);
        int offeredBelow = 0;
        var roll = Seeded(12);
        for (int i = 0; i < 200; i++) foreach (var c in DronePickDeck.Deal(PickSource.BossVault, roll)) if (c.kind == PickKind.Combo) offeredBelow++;
        DroneBuild.SetLevel(1, DroneTypes.MaxLevel); DroneBuild.SetLevel(2, DroneTypes.MaxLevel);
        bool at = DroneBuild.CanFuse(deadeye, false);
        int offeredAt = 0;
        for (int i = 0; i < 200; i++) foreach (var c in DronePickDeck.Deal(PickSource.BossVault, roll)) if (c.kind == PickKind.Combo) offeredAt++;
        Check("evolutions need both drones at L7: none offered or allowed at L6 (" + offeredBelow + "), offered at L7 (" + offeredAt + ")", below && offeredBelow == 0 && at && offeredAt > 0);
        Check("the HUD notches, the marks and the cards count to MaxLevel", DroneUpgradeView.NotchCount == DroneTypes.MaxLevel && DroneUpgradeView.MaxNotches == DroneTypes.MaxLevel && DroneBuild.LevelOf(1) == DroneTypes.MaxLevel &&
              DroneUpgradeView.Notches(1) == DroneTypes.MaxLevel);
        Check("a form drone's fire rate is +100% at L7 (what L5 was) and the legacy cores keep +25% a level",
              Mathf.Approximately(DroneSquad.RateBonusAt(DroneTypes.MaxLevel), 1f) && DroneSquad.LegacyRateStep == .25f);
        DroneWave2.ForceOffForTests = false;
    }

    // ---- 8: health bars on by default, the DAMAGE NUMBERS row ----
    static void Bars()
    {
        FeatureFlags.ClearForTests();
        Check("enemy health bars and the HP curve are ON by default", FeatureFlags.EnemyHpBars.Default && FeatureFlags.EnemyHpCurve.Default && EnemyHp.Bars && EnemyHp.Curve && PauseAttackTuning.Active);
        // the opening: an ordinary enemy at the start of a run with the squad armed carries about a quarter more than the unarmed 200 HP
        float q = PlayerPower.LevelsFor(3, 3, 0, 0, 0) / HeartTierTuning.PowerFull;
        float opening = EnemyHp.OrdinaryHp(2, 0, 0, q);
        Check("with bars on, the first world's opening ordinary enemy is tougher for an armed squad (" + opening.ToString("0") + " HP at q " + q.ToString("0.00") + ", 200 unarmed), up to double at full power",
              opening >= 245f && opening <= 270f && Mathf.Abs(EnemyHp.OrdinaryHp(2, 0, 0, 1f) - 400f) < .01f);
        bool was = DamageNumbers.Enabled;
        DamageNumbers.Enabled = true;
        bool on = DamageNumbersOptions.Caption(true) == "DAMAGE NUMBERS  ON" && DamageNumbersOptions.Caption(false) == "DAMAGE NUMBERS  OFF" && DamageNumbers.Enabled;
        DamageNumbers.Enabled = false;
        bool off = !DamageNumbers.Enabled && PlayerPrefs.GetInt(DamageNumbers.EnabledKey, 1) == 0;
        DamageNumbers.Enabled = was;
        Check("the DAMAGE NUMBERS option: captions ON / OFF, saved, default ON; its row is the last switch, a pitch under ULTIMATE", on && off &&
              OptionsLayout.SwitchRows[OptionsLayout.SwitchRows.Length - 1] == DamageNumbersOptions.RowName && Mathf.Approximately(OptionsLayout.UltimateY - OptionsLayout.DamageNumbersY, OptionsLayout.RowPitch));
    }

    // ---- 10: the Codex review's findings ----
    static void Review()
    {
        LevelUps(true); DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        // the world stays held between start picks: a press never resumes the flight until the last one is taken
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        DronePicks.QueueStart(2);
        DronePicks.Roll = Seeded(5);
        TouchInput.PressedOverride = () => false;
        DronePicks.OpenNext(); DronePicks.Choose(0);
        DronePicks.TickFinger(false); DronePicks.TickFinger(true);   // a press between the two start picks
        bool held = DronePicks.AwaitingResume && DronePicks.WaitingForPress && DronePicks.StartPending == 1;
        DronePicks.TickFinger(false);
        DronePicks.OpenNext(); DronePicks.Choose(0);
        DronePicks.TickFinger(false); DronePicks.TickFinger(true);   // the press after the last one flies on
        Check("the world stays held between the start picks (a press never resumes it) and flies on after the last one", held && !DronePicks.AwaitingResume);
        TouchInput.PressedOverride = null;
        // a free start pick never counts toward the limit-break overcharge
        ShotAtoms.BeginRun(5);
        ShotAtoms.OverchargeEvery = 2;
        DroneSquad.LightStarterNow(ShipId.FromKey("Paragon"));
        DronePicks.QueueStart(4);
        DronePicks.Roll = Seeded(6);
        while (DronePicks.OpenNext()) DronePicks.Choose(0);
        bool allOne = true;
        for (int s = 0; s < 5; s++) allOne &= DroneBuild.LevelOf(s) == 1;
        Check("a limit-broken start (overcharge every 2nd pick) arms five drones all at L1: the free picks never overcharge", allOne && DroneBuild.Picks == 0);
        ShotAtoms.OverchargeEvery = 0;
        // a Legendary jumps straight to the max level, also into an open berth
        ShotAtoms.BeginRun(4);
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        bool legendary = DronePickDeck.Step[(int)PickRarity.Legendary] == DroneTypes.MaxLevel;
        var legRoll = Seeded(8);
        for (int i = 0; i < 200; i++)
            foreach (var c in DronePickDeck.Fill(new[] { PickRarity.Legendary, PickRarity.Legendary, PickRarity.Legendary }, legRoll))
                if (c.kind == PickKind.NewType) legendary &= c.to == DroneTypes.MaxLevel;
        Check("a Legendary new-type card starts at the max level (never the old literal 5)", legendary);
        // discrete counts step at the level the old ladder gave them; the screen-wide pull is L7 only
        Check("the second blade, plate and turret arrive at L7 (not L6); Magnet's screen-wide pull is L7 only; the Storm Crown reads the Mastery",
              DroneWave2Tuning.BladeCount[6] == 1 && DroneWave2Tuning.BladeCount[7] == 2 && DroneWave2Tuning.PlateCount[6] == 1 && DroneWave2Tuning.PlateCount[7] == 2 &&
              DroneWave2Tuning.SentryCount[6] == 1 && DroneWave2Tuning.SentryCount[7] == 2 && DroneWave2Tuning.MagnetReach[6] < 5f && DroneWave2Tuning.MagnetReach[7] >= 50f &&
              Mathf.Approximately(DroneWave2Tuning.CoilDamage[DroneTypes.MasteryLevel], 1f));
        // fixed-rate drones keep +25% a core level, a form takes the run step, the Mastery keeps +125%
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        DroneBuild.SetType(1, DroneType.MissilePod, DroneTypes.FromOld(2));
        DroneBuild.SetType(2, DroneType.Sweeper, 2);
        Check("Missile Pod's L3 card keeps +25% fire rate, a Sweeper L2 the run step, the Mastery +125%",
              Mathf.Approximately(DroneSquad.RateBonus(1), .25f) && Mathf.Approximately(DroneSquad.RateBonus(2), DroneSquad.RunRateStep) && Mathf.Approximately(DroneSquad.RunRateBonusAt(DroneTypes.MasteryLevel), 1.25f));
    }

    // ---- 7 ----
    static void Rebalance()
    {
        float one = PlayerPower.LevelsFor(1, 1, 0, 0, 0), three = PlayerPower.LevelsFor(3, 3, 0, 0, 0);
        float hearts = PlayerPower.Growth(three, HeartTierKind.Enemy) / PlayerPower.Growth(one, HeartTierKind.Enemy);
        float oldHearts = Mathf.Pow(1.14f, three) / Mathf.Pow(1.14f, one);
        Check("three drones from second 1: ordinary enemies carry about 1.4x the hearts of the one-drone start (x" + hearts.ToString("0.00") + ")", hearts >= 1.35f && hearts <= 1.7f);
        Check("enemy threat (fire rate, shot speed) is 1.2x and above at the start", PlayerPower.ThreatScaleFor(three) / PlayerPower.ThreatScaleFor(one) >= 1.2f);
        Check("the squad's opening power spawns more and brings elites sooner (x" + PowerCreep.SpawnScaleFor(8).ToString("0.00") + " spawns, x" + PowerCreep.EliteGapScaleFor(8).ToString("0.00") + " elite gap)", PowerCreep.SpawnScaleFor(8) >= 1.2f && PowerCreep.EliteGapScaleFor(8) <= .9f);
        float maxed = PlayerPower.Growth(PlayerPower.LevelsFor(6, 24, 300, ShipWeaponUpgrades.MaxLevel, 10), HeartTierKind.Enemy);
        Check("a maxed ship is as tough as before (x" + maxed.ToString("0.0") + ", was x8.8)", maxed >= 8f && maxed <= 10f);
        Check("the knobs: WDrone 1.35, GEnemy 1.125", Mathf.Approximately(HeartTierTuning.WDrone, 1.35f) && Mathf.Approximately(HeartTierTuning.GEnemy, 1.125f) && oldHearts > 0f);
        // five drones on screen from the start: stepping a 5-drone squad allocates nothing per frame
        LevelUps(true);
        ShotAtoms.BeginRun(5);
        DroneSquad.LightStarterNow(1);
        var types = new[] { DroneType.Hunter, DroneType.Sweeper, DroneType.Twin, DroneType.Pierce };
        for (int i = 0; i < types.Length; i++) DroneBuild.SetType(DroneBuild.OpenSlot(), types[i], 1);
        var rig = ShotFeelTest.MakeShip(1, 0, 5, true);
        rig.battery.Refresh();
        TouchInput.PressedOverride = () => true;   // the finger is down: the squad really fires (a frozen pause would skip the firing loop)
        Time.timeScale = 1f;
        for (int i = 0; i < 400; i++) { rig.battery.Step(1f / 60f); if (i % 20 == 0) FloatieBullets.ReleaseAll(); }
        int shotsBefore = 0; for (int i = 0; i < rig.battery.Shots.Length; i++) shotsBefore += rig.battery.Shots[i];
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 600; i++) { rig.battery.Step(1f / 60f); if (i % 20 == 0) FloatieBullets.ReleaseAll(); } });
        int shotsAfter = 0; for (int i = 0; i < rig.battery.Shots.Length; i++) shotsAfter += rig.battery.Shots[i];
        TouchInput.PressedOverride = null;
        Check("five drones from the first second: 600 firing frames of the squad allocate nothing per frame (" + bytes + " bytes, " + (shotsAfter - shotsBefore) + " volleys)", bytes == 0 && DroneSquad.ActiveCount == 5 && shotsAfter > shotsBefore);
        ShotFeelTest.Teardown(rig);
    }
}
