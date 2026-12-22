using System.Collections.Generic;
using UnityEngine;

// A RUN STARTS WITH ONE ARMED DRONE (THE SHIP'S OWN); 3 BERTHS (LIMIT BREAK 4 / 5), THE L7 LADDER AND THE ENEMY PRESSURE CURVE
// (docs/three-drone-start.md; user, 2026-12-20, amended 2026-12-21: no start picks, level-ups arm the other berths).
//
//   1  every ship has 3 berths at every colour level; a limit break's first drone step 4, the full ladder 5; the practice run 1
//   2  a run starts with exactly ONE drone armed: the ship's own signature drone at L1; no start popup; dev builds the same
//   4  with every berth filled level-up cards level what you fly (no new drone with no open berth); the run cap rule
//   5  L1 -> L7: one max-level constant, the stretched ladders never step back, L4 / L7 are the old L3 / L5, evolutions need L7
//   6  the generated per-level art loads for every level with the nearest-level fallback
//   7  the enemy pressure curve follows the ARMED drones (PlayerPower.LevelsFor): three armed meet tougher, busier enemies; a maxed ship is unchanged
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
            RunStartsWithOneDrone();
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
        Check("every ship has 3 berths at every colour level (the colours no longer unlock berths; only ONE is armed, see below)" + why, all);
        int ship0 = ShipId.FromKey("Lightning");
        Own(ship0, ShipWeaponUpgrades.MaxLevel, 1);
        bool one = DroneSquad.StartingFor(ship0) == 4 && ShipLimitBreak.Drones(ship0) == 1;
        ShotAtoms.BeginRun();
        one &= DroneSquad.Slots == 4 && DroneSquad.RunCap == 6;
        Own(ship0, ShipWeaponUpgrades.MaxLevel, 2);
        bool full = DroneSquad.StartingFor(ship0) == 5;
        ShotAtoms.BeginRun();
        full &= DroneSquad.Slots == 5 && DroneSquad.RunCap == 6;
        Check("a limit break's first drone step starts runs with 4, the full ladder with 5 (the run cap is six for everyone)", one && full);
        Check("the unbroken run: cap 6 (3 berths + 3 Recruit cards)", DroneSquad.RunCapFor(3) == 6);
        Own(ship0, 0, 2);   // (a limit break only counts at the final upgrade: a dormant save never raises the start)
        Check("a saved limit break never counts before the final upgrade (the save keys are unchanged)",
              DroneSquad.StartingFor(ship0) == 3 && ShipLimitBreak.DronesKeyPrefix == "limitDrones" && ShipLimitBreak.StartingDroneCap == 5);
        startMenu.youAreInTutorial = true;
        ShotAtoms.BeginRun();
        Check("the flagged practice run keeps its single drone", DroneSquad.Slots == 1);
        startMenu.youAreInTutorial = false;
    }

    // ---- 2 ----
    // A RUN OPENS WITH EXACTLY ONE DRONE ARMED: the ship's own signature drone at L1, nothing picked, nothing offered
    // (user, 2026-12-21: "we shouldn't be arming any drones; the ship is deployed with its default drone already armed").
    static void RunStartsWithOneDrone()
    {
        LevelUps(true);
        DeveloperUnlocks.SetEnabled(false);
        bool one = true, own = true, quiet = true, room = true, table = true;
        int ships = 0;
        string why = "";
        foreach (int ship in ShipId.All)
        {
            ships++;
            PlayerPrefs.SetInt("spawnShip", ship);
            DronePicks.BeginRun();
            ShotAtoms.BeginRun();
            DroneSquad.LightStarterNow(ship);
            var want = DroneStarters.TypeFor(ship);
            table &= want != DroneType.None && DroneStarters.For(ship).ship == ShipId.KeyOf(ship);
            bool ok = DroneSquad.ActiveCount == 1 && DroneSquad.IsActive(0);
            for (int s = 1; s < DroneSquad.Slots; s++) ok &= !DroneSquad.IsActive(s) && !DroneBuild.IsTyped(s);
            one &= ok;
            bool mine = DroneBuild.TypeOf(0) == want && DroneBuild.LevelOf(0) == 1;
            own &= mine;
            bool silent = !DronePicks.IsOpen && DronePicks.PendingCount == 0 && !DronePicks.HoldsWorld && !DronePicks.WaitingForPress && !DronePicks.TryOpen();
            quiet &= silent;
            room &= DroneBuild.HasRoom;
            if (!(ok && mine && silent) && why.Length == 0) why = " (first: " + ShipId.KeyOf(ship) + ")";
        }
        Check("every ship starts with exactly ONE armed drone, and the rest of its berths are empty" + why, one);
        Check("...that drone is the ship's own signature drone at level 1 (DroneStarters)", own);
        Check("...no pick popup is queued, open or holding the world at the start of a run", quiet);
        Check("...the empty berths wait for level-up offers (the squad has room)", room);
        Check("every ship has a signature drone in DroneStarters (one row each, " + ships + " ships)", table && ships == DroneStarters.Table.Length);
        // dev builds do not arm everything either: developer unlocks change what is owned, never the run's start
        DeveloperUnlocks.SetEnabled(true);
        ShotAtoms.BeginRun();
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        Check("with the developer unlocks on a run still starts with one drone", DroneSquad.ActiveCount == 1 && DronePicks.PendingCount == 0);
        DeveloperUnlocks.SetEnabled(false);
        // limit-broken ships hold more berths, still one armed drone
        int ship0 = ShipId.FromKey("Lightning");
        Own(ship0, ShipWeaponUpgrades.MaxLevel, 2);
        PlayerPrefs.SetInt("spawnShip", ship0);
        ShotAtoms.BeginRun();
        DroneSquad.LightStarterNow(ship0);
        Check("a limit-broken ship (5 berths) still arms only its signature drone", DroneSquad.Slots == 5 && DroneSquad.ActiveCount == 1 && DronePicks.PendingCount == 0);
        Own(ship0, 0, 0);   // (back to the unbroken save: later groups count 3 berths)
        ShotAtoms.BeginRun(3);
    }

    // ---- 4 ----
    static void AfterStart()
    {
        LevelUps(true); DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
        ShotAtoms.BeginRun(3);
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        DroneBuild.SetType(1, DroneType.Sweeper, 1); DroneBuild.SetType(2, DroneType.Hunter, 1);   // (a full squad: the level-ups filled the berths)
        int newCards = 0, level = 0, recruit = 0;
        var roll = Seeded(7);
        for (int i = 0; i < 500; i++)
            foreach (var card in DronePickDeck.Deal(i % 3 == 0 ? PickSource.EliteChest : PickSource.LevelUp, roll))
            {
                if (card.kind == PickKind.NewType && !DroneTypes.IsModule(card.type)) newCards++;   // (a new MODULE needs a socket, not a berth)
                if (card.kind == PickKind.LevelUp || card.kind == PickKind.Mastery || card.kind == PickKind.Combo) level++;
                if (card.kind == PickKind.Recruit) recruit++;
            }
        Check("with every berth filled level-up cards level what you fly (drones, modules, evolutions, Recruit): no new drone with no open berth (" + level + " level cards, " + recruit + " recruits)", newCards == 0 && level > 0);
        DroneBuild.Recruit();
        bool offers = false;
        foreach (var card in DronePickDeck.Deal(PickSource.LevelUp, Seeded(8))) offers |= card.kind == PickKind.NewType && card.slot == DroneBuild.OpenSlot();
        Check("a new drone is offered again only when a slot opens (a Recruit)", offers);
        Check("the run cap is 6 for every ship, and bosses recruit nothing (Recruit cards fill the berths)", DroneSquad.RunCap == 6 && DroneSquad.AddBossDrone() == -1);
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
        DroneBuild.AddModule(1, DroneType.Crit, DroneTypes.MaxLevel - 1);   // (the module rides on the Hunter)
        DroneTypes.Combo deadeye = default(DroneTypes.Combo);
        foreach (var cc in DroneTypes.Combos) if (cc.type == DroneType.Deadeye) deadeye = cc;
        bool below = !DroneBuild.CanFuse(deadeye, false) && !DroneBuild.CanFuse(deadeye, true);
        int offeredBelow = 0;
        var roll = Seeded(12);
        for (int i = 0; i < 200; i++) foreach (var c in DronePickDeck.Deal(PickSource.BossVault, roll)) if (c.kind == PickKind.Combo) offeredBelow++;
        DroneBuild.SetLevel(1, DroneTypes.MaxLevel); DroneBuild.SetModuleLevel(1, DroneType.Crit, DroneTypes.MaxLevel);
        bool at = DroneBuild.CanFuse(deadeye, false);
        int offeredAt = 0;
        for (int i = 0; i < 200; i++) foreach (var c in DronePickDeck.Deal(PickSource.BossVault, roll)) if (c.kind == PickKind.Combo) offeredAt++;
        Check("evolutions need the drone and its module at L7: none offered or allowed at L6 (" + offeredBelow + "), offered at L7 (" + offeredAt + ")", below && offeredBelow == 0 && at && offeredAt > 0);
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

    // ---- 10: the Atlas Log review's findings ----
    static void Review()
    {
        LevelUps(true); DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        // a Legendary jumps straight to the max level, also into an open berth
        ShotAtoms.BeginRun(4);
        DroneSquad.LightStarterNow(ShipId.FromKey("NeonComet"));
        bool legendary = true;
        var legRoll = Seeded(8);
        for (int i = 0; i < 200; i++)
            foreach (var c in DronePickDeck.Fill(new[] { PickRarity.Legendary, PickRarity.Legendary, PickRarity.Legendary }, legRoll))
                if (c.kind == PickKind.NewType) legendary &= c.to == 1;
        Check("a new item starts at L1 on any rarity (every card is +1 level)", legendary);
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
        var types = new[] { DroneType.Hunter, DroneType.Sweeper, DroneType.MissilePod, DroneType.Sentry };
        for (int i = 0; i < types.Length; i++) DroneBuild.SetType(DroneBuild.OpenSlot(), types[i], 1);
        DroneBuild.AddModule(1, DroneType.Twin, 1); DroneBuild.AddModule(2, DroneType.Pierce, 1);   // (modules ride on the drones: a squad of five, two of them carrying one)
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
