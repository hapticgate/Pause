using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// DUST LEVEL-UPS (FeatureFlags.DustLevelUp, ON by default since 1.5.0; docs/dust-levelup.md):
//
//   1  the flag is ON by default (players always get it; a developer's OFF override turns it off in developer mode only);
//      with it off (the sandbox's RunLevel.ForceOffForTests pin): nothing of it runs -- coins still drop, no dust drops, no
//      chest, no pick, the guns' rate and the knock-out as before
//   2  the dust drop table: an ordinary enemy's cluster is mostly one 1, more rarely a 3, sometimes two or three pieces;
//      an elite drops its 5s; a boss its own; rocks, mines and hazards drop nothing; no trails, trickle or crumbs
//   3  the XP curve: 6 for the first level, growing; a full bar levels up, carries the overflow and queues one pick each
//   4  rarity: each source's odds, within bands over seeded rolls; nothing in the run changes them
//   5  the elite chest: its chance (12%), and at least one Epic in every chest pick
//   6  one type per drone, a full squad only levels up; room only through Recruit or a fusion; all at L5 pays dust and a
//      Legendary offers a Mastery; the build is written through to the guns
//   7  the pick's flow: it holds the world for free, a reroll costs a pause and the run's dust (doubling, no ceiling), a
//      banish takes a type out, a vault holds 1/3/5
//   8  the economy: a simulated run earns about what it did before; the level-up times (printed)
//   9  the board: the level bar and LV plate inside the frame's clear inside on every device and world, clear of the speed
//      figure and the SPD badge; the pick's cards inside the safe area on every device
//  10  (PAUSE_DUSTLEVEL_STILLS=<dir>) the before / after stills
public static class DustLevelUpTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DUSTLEVEL] PASS  " : "[DUSTLEVEL] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        RandomUpgrades.Enabled = false;   // these are the card flow's tests (RandomUpgradesTest has the random one)
        DroneChestPickup.BoxesGift = false;   // (these suites test the chests' own pick path; PickPopupTest covers the gifts)
        try
        {
            FlagOff();
            DropTable();
            PooledBursts();
            Curve();
            Rarity();
            Chest();
            ChestOpening();
            SquadRules();
            WriteThrough();
            Flow();
            PickScreenSettles();
            LiveCatch();
            Onboarding();
            LevelAchievements();
            Economy();
            Board();
            string stills = System.Environment.GetEnvironmentVariable("PAUSE_DUSTLEVEL_STILLS");
            if (!string.IsNullOrEmpty(stills)) Stills(stills);
        }
        finally
        {
            DroneChestPickup.BoxesGift = true;
            RunLevel.ForceForTests = false;
            DronePicks.ClockOverride = null;
            PrefabPool.ForceInEditMode = false; PrefabPool.ForceDeferred = false;
            PrefabPool.ClearAndDestroy();
            PrefabPool.Clear();
            FirstFlightRamp.Reset();
            foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
            if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
            FirstTimeHints.Runner = null;
            Achievements.ForceReal = null;
            AchievementStores.Current = null;
            AchievementStore.ResetAll();
            foreach (string k in LevelUpAchievements.FlagKeys()) PlayerPrefs.DeleteKey(k);
            DustStreak.Clock = null;
            DustDrops.SpawnOverride = null; DustDrops.PourOverride = null; DustDrops.BitOverride = null; DustDrops.Roll = null; DronePicks.Roll = null;
            ScreenFitRunner.Inspect = null;
            FeatureFlags.ClearForTests();
            FeatureFlags.Apply();
            buttonClicks.playerDied = false;
            startMenu.youAreInTutorial = false;
            ShotAtomDrops.ResetSeams();
            FloatieBullets.ReleaseAll();
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[DUSTLEVEL] failures: " + fails);
        return fails;
    }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    static void On(int slots = 3)
    {
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetString("HasDoneTut", "true");
        ShotAtoms.BeginRun(slots);
        ShotAtoms.OverchargeEvery = 0;
    }

    static GameObject Thing(string name, string tag)
    {
        var go = new GameObject(name);
        go.tag = tag;
        return go;
    }

    // ---- 1. flag off ------------------------------------------------------------------------------------

    static void FlagOff()
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = false;
        FeatureFlags.ClearForTests();
        // the default (1.5.0: ON for every player), without the sandbox's old-rules pin
        RunLevel.ForceOffForTests = false;
        startMenu.youAreInTutorial = false;
        Check("the flag is registered, ON by default, in the 1.5.0 group",
              FeatureFlags.DustLevelUp == FeatureFlags.Find("dust_levelup") && FeatureFlags.DustLevelUp.Default && !FeatureFlags.DustLevelUp.Pushed &&
              FeatureFlags.DustLevelUp.Group == FeatureFlags.Group150 && System.Array.IndexOf(FeatureFlags.Groups, FeatureFlags.DustLevelUp.Group) >= 0);
        Check("default: RunLevel is on, and active in a real run", RunLevel.On && RunLevel.Active);
        // the developer page's OFF override (players never get it: overrides apply only in developer mode)
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        bool setOff = FeatureFlags.Set(FeatureFlags.DustLevelUp, false);
        bool devOff = !RunLevel.On && !RunLevel.Active;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        FeatureFlags.Apply();
        bool playerOn = RunLevel.On;
        FeatureFlags.ClearForTests();
        Check("the page's OFF override turns it off in developer mode; a saved OFF is ignored for players (they get the default, on)",
              setOff && devOff && playerOn && RunLevel.On);

        // ---- the old path (a developer's OFF override): the same pin the sandbox gives every other suite ----
        RunLevel.ForceOffForTests = true;
        Check("pinned off: RunLevel is off", !RunLevel.On && !RunLevel.Active);
        ShotAtoms.BeginRun(3);
        ShotAtomDrops.ResetSeams();
        int pieces = 0;
        DustDrops.SpawnOverride = (s, p) => pieces++;
        var enemy = Thing("enemyShip", "Enimey");
        bool dustDrop = DustDrops.OnEnemyKilled(enemy), eliteDust = DustDrops.OnEliteKilled(Vector3.zero), bossDust = DustDrops.OnBossDestroyed(Vector3.zero);
        Check("off: no enemy, elite or boss dust drop", !dustDrop && !eliteDust && !bossDust && pieces == 0 && DustDrops.Clusters == 0);
        Check("off: an elite never drops a chest (even on a winning roll), a boss no vault",
              !DroneChestPickup.OnEliteKilled(Vector3.zero, 0f) && !DroneChestPickup.OnBossDestroyed(Vector3.zero) && DroneChestPickup.ChestsDropped == 0);
        DronePicks.Queue(PickSource.LevelUp);
        Check("off: nothing queues a pick, and the world is never held or a press freed by one",
              DronePicks.PendingCount == 0 && DronePicks.QueueVault(0f) == 0 && !DronePicks.OpenNext() && !DronePicks.HoldsWorld && !DronePicks.FreePress && !DronePicks.PressOnCard);
        int elitesBefore = ShotAtomDrops.Elites;
        bool coin = ShotAtomDrops.OnEliteKilled(new Vector3(0f, 2f, 0f), 0f);
        Check("off: a killed elite still earns its upgrade coin (the random coin drops are as before)", coin && ShotAtomDrops.Elites == elitesBefore + 1);
        ShotAtoms.BeginRun(1);
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.SetHeldForTests(30f);
        Check("off: the guns' rate has no overclock term", Mathf.Approximately(DroneBuild.FireRate, 1f));
        bool lost;
        int core = DroneSquad.CoreLevel(0);
        DroneSquad.KnockOut(0, out lost);
        Check("off: a knocked-out level-2 drone loses one core level and stays (as before)", core == 2 && !lost && DroneSquad.CoreLevel(0) == 1 && DroneSquad.IsActive(0));
        startMenu.youAreInTutorial = true;
        RunLevel.ForceForTests = true;
        Check("on, but a flagged practice run: not active (the old rules)", RunLevel.On && !RunLevel.Active);
        startMenu.youAreInTutorial = false;
        RunLevel.ForceForTests = false;

        // a saved ON override: with the default on it changes nothing, in or out of developer mode
        RunLevel.ForceOffForTests = false;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        bool set = FeatureFlags.Set(FeatureFlags.DustLevelUp, true);
        bool on = RunLevel.On;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        FeatureFlags.Apply();
        bool still = RunLevel.On;
        FeatureFlags.ClearForTests();
        Check("a saved ON override: on in developer mode and for players alike", set && on && still && RunLevel.On);
        RunLevel.ForceOffForTests = true;   // (back to the sandbox's pin: the rest of this suite turns the new rules on itself)

        // the gates are where the old paths are (source pins, as DustEconomyTest does)
        string col = File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs");
        string spawn = File.ReadAllText("Assets/Scripts/Gameplay/Pickups/spawnGoodStuff.cs");
        string sc = File.ReadAllText("Assets/Scripts/Core/score.cs");
        Check("off paths untouched: kill crumbs, the star values, the blue atom's dust, the trails and the flight trickle are each behind RunLevel.Active",
              col.Contains("if (RunLevel.Active) DustDrops.OnEnemyKilled(target);") && col.Contains("else if (player != null) player.awardKillDust(player.enemyDustValue);") &&
              col.Contains("awardDust(smallStarValue);") && col.Contains("void starCaught(DustSize size, GameObject piece)\n    {\n        if (!RunLevel.Active) return;") && col.Contains("if (!RunLevel.Active) awardDust(blueAtomValue);") &&
              spawn.Contains("bool trails = !RunLevel.Active;") && spawn.Contains("if (trails && smStarTimer <= 0)") && spawn.Contains("if(trails && midStarTimer <= 0)") &&
              sc.Contains("PortalPressure.EarningsClosed ? 0f : ScoreRules.FlightDust") && sc.Contains("if (RunLevel.Active) earned = 0f;"));
        Object.DestroyImmediate(enemy);
        DustDrops.SpawnOverride = null;
    }

    // ---- 2. the drop table --------------------------------------------------------------------------------

    static void DropTable()
    {
        const int N = 200000;
        var roll = Seeded(11);
        var bySize = new int[24];
        long q1 = 0, q2 = 0, q3 = 0, ones = 0, twos = 0, threes = 0, fours = 0, fives = 0, quarters = 0;
        for (int i = 0; i < N; i++)
        {
            var c = DustDrops.RollEnemy(roll);
            bySize[Mathf.Min(23, c.Pieces)]++;
            q1 += c.q1; q2 += c.q2; q3 += c.q3; ones += c.ones; twos += c.twos; threes += c.threes; fours += c.fours; fives += c.fives; quarters += c.Quarters;
        }
        float all = q1 + q2 + q3 + ones + twos + threes + fours + fives, mean = all / N, value = quarters * .25f / N;
        bool sizes = true;
        for (int n = 0; n < bySize.Length; n++)
        {
            int k = n - DustDropTuning.ClusterMin;
            float want = k >= 0 && k < DustDropTuning.ClusterChance.Length ? DustDropTuning.ClusterChance[k] : 0f;
            sizes &= Mathf.Abs(bySize[n] / (float)N - want) < .01f;
        }
        float[] mix = { q1 / all, q2 / all, q3 / all, ones / all, twos / all, threes / all, fours / all };
        bool mixOk = fives == 0;
        for (int i = 0; i < 7; i++) mixOk &= Mathf.Abs(mix[i] - DustDropTuning.EnemyMix[i]) < .006f;
        Debug.Log("[DUSTLEVEL] ENEMY CLUSTER over " + N + " seeded kills: " + mean.ToString("0.00") + " pieces a kill (it was 5.75, and 3.9 before that), worth " + value.ToString("0.00") +
                  " a kill (it was 7.24); mix 0.25: " + (mix[0] * 100f).ToString("0.0") + "%  0.5: " + (mix[1] * 100f).ToString("0.0") + "%  0.75: " + (mix[2] * 100f).ToString("0.0") +
                  "%  1: " + (mix[3] * 100f).ToString("0.0") + "%  2: " + (mix[4] * 100f).ToString("0.0") + "%  3: " + (mix[5] * 100f).ToString("0.0") + "%  4: " + (mix[6] * 100f).ToString("0.0") + "%");
        Check("an ordinary enemy pours a cluster of 8-16 pieces, " + mean.ToString("0.0") + " on average: twice the 5.75 it was", sizes && Mathf.Abs(mean - 11.76f) < .06f && mean > 5.75f * 1.9f);
        Check("... mostly fractions (0.25 / 0.5 / 0.75 are " + ((mix[0] + mix[1] + mix[2]) * 100f).ToString("0") + "% of the pieces), with the odd 1, 2 and 3 and, rarely, a 4; never a 5", mixOk && mix[0] + mix[1] + mix[2] > .75f && mix[0] > mix[1] && mix[1] > mix[2]);
        Check("... and the whole cluster is worth what it was: " + value.ToString("0.00") + " a kill against 7.24 (more dust poured, no more paid)", Mathf.Abs(value - 7.24f) < 7.24f * .04f);
        Check("face values: 0.25 / 0.5 / 0.75 are 1 / 2 / 3 quarters; a 1, a 3 and a 5 are worth 1 / 3 / 5 experience",
              DustBitPickup.Face(1) == .25f && DustBitPickup.Face(2) == .5f && DustBitPickup.Face(3) == .75f && new DustDrops.Cluster { q1 = 4 }.Quarters == 4 && new DustDrops.Cluster { q1 = 1, q2 = 1, q3 = 1, ones = 1, threes = 1, fives = 1 }.Quarters == 42 &&
              RunLevel.PointsOf(DustSize.Small) == 1 && RunLevel.PointsOf(DustSize.Medium) == 3 && RunLevel.PointsOf(DustSize.Large) == 5);
        var e = DustDrops.Elite(); var b = DustDrops.Boss();
        Check("an elite pours " + e.Pieces + " pieces: " + e.fives + " 5s, a 4, a 2 and " + e.Bits + " fractions (" + (e.Quarters * .25f) + " experience, as before)", e.fives == 4 && e.fours == 1 && e.twos == 1 && e.ones == 0 && e.threes == 0 && e.Bits == 11 && e.Pieces == 17 && e.Quarters == 120);
        Check("a boss pours a big burst to fly through: " + b.Pieces + " pieces, " + b.fives + " 5s, " + b.fours + " 4s, " + b.threes + " 3s, " + b.twos + " 2s and " + b.ones + " 1s among " + b.Bits + " fractions (" + (b.Quarters * .25f) + " experience; it was 134 in 90 pieces)",
              b.Pieces == 112 && b.Bits == 55 && b.Bits > b.ones && b.Quarters == 540);
        var tableLine = new System.Text.StringBuilder();
        bool growsOk = true;
        int worldsN = WorldManager.LiveWorldCount;
        for (int k = 0; k < worldsN * 2; k++)
        {
            var c = DustDrops.Boss(k);
            tableLine.Append(k == 0 ? "" : " | ").Append("boss ").Append(k + 1).Append(": x").Append(DustDropTuning.BossScale(k).ToString("0.00")).Append(" ").Append(c.Pieces).Append(" pieces (")
                     .Append(c.Bits).Append(" fractions/").Append(c.ones).Append("/").Append(c.threes).Append("/").Append(c.fives).Append(") xp ").Append((c.Quarters * .25f).ToString("0.#"));
            if (k > 0) growsOk &= c.Pieces >= DustDrops.Boss(k - 1).Pieces;
        }
        Debug.Log("[DUSTLEVEL] BOSS DROPS " + tableLine);
        Check("the boss burst grows 15% for every boss destroyed before it in the run, to x2 at most: 112 pieces, then " + DustDrops.Boss(1).Pieces + ", " + DustDrops.Boss(2).Pieces + " ... " + DustDrops.Boss(20).Pieces,
              growsOk && DustDrops.Boss(1).Pieces > 112 && Mathf.Approximately(DustDropTuning.BossScale(1), 1.15f) && DustDrops.Boss(20).Pieces == 224 && DustDrops.Boss(7).Pieces == 224 && DustDrops.Boss(6).Pieces < 224);

        // a destroyed hazard: a small cluster
        {
            var hr = Seeded(14);
            long hp = 0, hq = 0, hBits = 0, hFives = 0, hThrees = 0;
            int hMin = int.MaxValue, hMax = 0;
            for (int i = 0; i < N; i++)
            {
                var c = DustDrops.RollHazard(hr);
                hp += c.Pieces; hq += c.Quarters; hBits += c.Bits; hFives += c.fives; hThrees += c.threes;
                hMin = Mathf.Min(hMin, c.Pieces); hMax = Mathf.Max(hMax, c.Pieces);
            }
            float hMean = hp / (float)N, hValue = hq * .25f / N;
            Debug.Log("[DUSTLEVEL] HAZARD CLUSTER over " + N + " seeded hazards: " + hMean.ToString("0.00") + " pieces (it was 1.50), worth " + hValue.ToString("0.00") + " (it was 1.65); fractions " + (hBits * 100f / hp).ToString("0") + "%");
            Check("a destroyed hazard (a rock, a mine) pours a small cluster of 3-6 pieces, nearly all fractions, never a 3 or a 5, worth about what it was (" + hValue.ToString("0.00") + ")",
                  hMin == 3 && hMax == 6 && Mathf.Abs(hMean - 4.05f) < .03f && hFives == 0 && hThrees == 0 && hBits > hp * .9f && Mathf.Abs(hValue - 1.65f) < .15f);
        }

        // the perks and the low pass add to the cluster, on average exactly
        float basePieces = mean;
        long sp = 0, lp3 = 0, lp1 = 0, lpAll = 0, rp = 0;
        roll = Seeded(12);
        for (int i = 0; i < N; i++) sp += DustDrops.RollEnemy(roll, siphon: 1f).Pieces;
        for (int i = 0; i < N; i++) { var c = DustDrops.RollEnemy(roll, lucky: .42f); lp3 += c.threes; lp1 += c.ones; lpAll += c.Pieces; }
        for (int i = 0; i < N; i++) rp += DustDrops.RollEnemy(roll, rate: AltitudeTuning.LowDustRate).Pieces;
        Check("STARDUST SIPHON L5 doubles a drone kill's pieces (" + (sp / (float)N).ToString("0.00") + " vs " + basePieces.ToString("0.00") + ")", Mathf.Abs(sp / (float)N - 2f * basePieces) < .06f);
        float lucky3 = lp3 / (float)lpAll, want3 = DustDropTuning.EnemyMix[DustDropTuning.MixThree] + DustDropTuning.EnemyMix[3] * Mathf.Min(1f, .42f * DustDropTuning.LuckyEnemyScale);
        Check("LUCKY STAR L5 turns 42% of the 1s into 3s (3s " + (lucky3 * 100f).ToString("0.0") + "% of pieces), and adds no piece", Mathf.Abs(lucky3 - want3) < .006f && Mathf.Abs(lpAll / (float)N - basePieces) < .04f);
        Check("the low pass (x" + AltitudeTuning.LowDustRate + ") adds pieces at its rate", Mathf.Abs(rp / (float)N - AltitudeTuning.LowDustRate * basePieces) < .06f);

        // enemy deaths only
        ShotFeelTest.FreshScene();
        On();
        var spawned = new List<DustSize>();
        DustDrops.SpawnOverride = (s, p) => spawned.Add(s);
        DustDrops.Roll = Seeded(13);
        var enemy = Thing("enemyShip", "Enimey");
        var rock = Thing("rock", "Astr");
        var mine = Thing("mine", "Enimey");
        var boss = Thing("BossSpace", "Enimey");
        bool e1 = DustDrops.OnEnemyKilled(enemy);
        int afterEnemy = spawned.Count;
        bool r1 = DustDrops.OnEnemyKilled(rock);
        int afterRock = spawned.Count - afterEnemy;
        bool m1 = DustDrops.OnEnemyKilled(mine);
        int afterMine = spawned.Count - afterEnemy - afterRock;
        bool b1 = DustDrops.OnEnemyKilled(boss);
        var bystander = Thing("pickupOrProp", "pickUp");
        bool p1 = DustDrops.OnEnemyKilled(bystander);
        Object.DestroyImmediate(bystander);
        Check("a killed enemy spills its cluster where it died (" + afterEnemy + " pieces); a destroyed rock (" + afterRock + ") and mine (" + afterMine + ") drop their small ones; a boss's body through this path, and anything that is not an enemy or a hazard, drop nothing",
              e1 && afterEnemy >= 8 && afterEnemy <= 16 && r1 && afterRock >= 3 && afterRock <= 6 && m1 && afterMine >= 3 && afterMine <= 6 && !b1 && !p1 && DustDrops.HazardClusters == 2 &&
              DustDrops.IsHazard(rock) && DustDrops.IsHazard(mine) && !DustDrops.IsHazard(enemy) && !DustDrops.IsHazard(boss));
        string colSrc = File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs");
        Check("hazard dust only comes from the pilot's own kills: the one call is in AwardDestroyedTarget, after the hostile-fire return (a hazard that leaves the screen or expires never reaches it)",
              colSrc.IndexOf("if (RunLevel.Active) DustDrops.OnEnemyKilled(target);") > colSrc.IndexOf("if (FriendlyFire.HostileKillInProgress && !FriendlyFire.HostileFireAwardsPlayerCredit) return;") &&
              colSrc.Split(new[] { "DustDrops.OnEnemyKilled(" }, System.StringSplitOptions.None).Length == 2);
        spawned.Clear();
        bool el = DustDrops.OnEliteKilled(Vector3.zero);
        Check("a killed elite drops its 5s and 1s among its fractions", el && spawned.Count == DustDrops.Elite().Pieces && spawned.FindAll(s => s == DustSize.Large).Count == DustDropTuning.EliteFives);
        spawned.Clear();
        var burstAt = new List<Vector3>();
        DustDrops.SpawnOverride = (s, p) => { spawned.Add(s); burstAt.Add(p); };
        bool bd = DustDrops.OnBossDestroyed(new Vector3(0f, 2f, 0f));
        float far = 0f;
        foreach (var p in burstAt) far = Mathf.Max(far, Vector3.Distance(p, new Vector3(0f, 2f, 0f)));
        DustDrops.SpawnOverride = (s, p) => spawned.Add(s);
        Check("a destroyed boss pours " + spawned.Count + " pickups out of its own body (every one starts on the spot it died: " + far.ToString("0.000") + " units off at most): nothing is paid until they are caught",
              bd && spawned.Count == DustDrops.Boss().Pieces && far < .001f && DustDrops.BossesThisRun == 1);
        spawned.Clear();
        buttonClicks.playerDied = true;
        bool dead = DustDrops.OnEnemyKilled(enemy) || DustDrops.OnEliteKilled(Vector3.zero);
        buttonClicks.playerDied = false;
        Check("nothing drops once the ship is dead", !dead && spawned.Count == 0);
        int coinsBefore = ShotAtomDrops.Elites + ShotAtomDrops.Enemies + ShotAtomDrops.Bosses;
        bool coin = ShotAtomDrops.OnEliteKilled(Vector3.zero, 0f) || ShotAtomDrops.OnEnemyKilled(enemy, 0f) || ShotAtomDrops.RollEnemyDrop(Vector3.zero, 0f) || ShotAtomDrops.OnBossDestroyed(Vector3.zero);
        Check("on: no random upgrade coin drops from enemies, elites or bosses", !coin && ShotAtomDrops.Pending == 0 && ShotAtomDrops.Elites + ShotAtomDrops.Enemies + ShotAtomDrops.Bosses == coinsBefore);
        foreach (var go in new[] { enemy, rock, mine, boss }) Object.DestroyImmediate(go);
        DustDrops.SpawnOverride = null; DustDrops.Roll = null;
        string fx = File.ReadAllText("Assets/Scripts/Gameplay/Elites/EliteFx.cs"), be = File.ReadAllText("Assets/Scripts/Bosses/BossEncounter.cs");
        Check("elites and bosses pay no dust straight to the balance when on (EliteRewards, BossEncounter route to DustDrops and the chest / vault)",
              fx.Contains("DustDrops.OnEliteKilled(ship.Position, share); DroneChestPickup.OnEliteKilled(ship.Position);") && fx.Contains("else LastDust = score.AwardRewardDust(def.Dust, share);") &&
              be.Contains("DustDrops.OnBossDestroyed(at); DroneChestPickup.OnBossDestroyed(at);"));
    }

    // ---- 2b. a boss burst builds nothing: the dust comes out of pools filled at run start --------------------------------------

    static GameObject StarTemplate(string name)
    {
        var go = new GameObject(name, typeof(SpriteRenderer), typeof(CircleCollider2D));
        go.tag = "pickUp";
        go.SetActive(false);   // clones stay inert
        return go;
    }

    static void PooledBursts()
    {
        ShotFeelTest.FreshScene();
        PrefabPool.ClearAndDestroy();
        PrefabPool.Clear();
        PrefabPool.ForceInEditMode = true;
        On(3);
        var host = new GameObject("~dustSpawner");
        var spawner = host.AddComponent<spawnGoodStuff>();
        spawner.smStar = StarTemplate("smStar1");
        spawner.medStar = StarTemplate(PickupArt.MediumStar);
        spawner.midStar = StarTemplate("LargeStar1");
        spawner.Atom = StarTemplate("atom3a");
        spawner.redAtom = StarTemplate("pauseAtom");
        spawner.cooldownAtom = StarTemplate("cooldownAtom");
        spawner.magnetAtom = StarTemplate(MagnetPull.ObjectName);
        typeof(spawnGoodStuff).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(spawner, null);
        // THE WARM-UP IS SPREAD OVER FRAMES: Start builds only the ordinary few (no dust pool deeper than the old ones), then
        // each frame builds pieces under a ~2 ms budget until the pools are full
        {
            int builtInStart = PrefabPool.Created;
            int startSmall = PrefabPool.FreeCount(spawner.smStar), startBits = PrefabPool.FreeCount(DustBitPickup.Key(1));
            int warmFrames = 0, warmWorst = 0, firstFrame = 0;
            double worstMs = 0;
            var clock = new System.Diagnostics.Stopwatch();
            while (spawner.DustWarming && warmFrames < 5000)
            {
                int before = PrefabPool.Created;
                clock.Restart();
                spawner.StepDustWarm();
                clock.Stop();
                int built = PrefabPool.Created - before;
                if (warmFrames == 0) firstFrame = built;
                warmWorst = Mathf.Max(warmWorst, built);
                worstMs = System.Math.Max(worstMs, clock.Elapsed.TotalMilliseconds);
                warmFrames++;
            }
            int total = 3 * spawnGoodStuff.DustPrewarmBit + spawnGoodStuff.DustPrewarmTwo + spawnGoodStuff.DustPrewarmFour + spawnGoodStuff.DustPrewarmSmall + spawnGoodStuff.DustPrewarmMedium + spawnGoodStuff.DustPrewarmLarge;
            Debug.Log("[DUSTLEVEL] WARM-UP: Start built " + builtInStart + ", then " + spawner.DustWarmedPieces + " pieces over " + warmFrames + " frames, at most " + warmWorst +
                      " (" + worstMs.ToString("0.0") + " ms) in one");
            Check("the dust pools warm up over warmFrames, not in Start: Start built " + builtInStart + " objects (" + startSmall + " ones, " + startBits + " fractions idle), then " +
                  spawner.DustWarmedPieces + " pieces over " + warmFrames + " frames under a " + spawnGoodStuff.DustWarmBudgetMs + " ms budget (the first frame " + firstFrame + ")",
                  builtInStart < 40 && startSmall <= 12 && startBits == 0 && warmFrames > 1 && firstFrame < total / 4 && !spawner.DustWarming && !spawner.StepDustWarm());
        }
        int small = PrefabPool.FreeCount(spawner.smStar), medium = PrefabPool.FreeCount(spawner.medStar), large = PrefabPool.FreeCount(spawner.midStar);
        int bits = PrefabPool.FreeCount(DustBitPickup.Key(1)), bits2 = PrefabPool.FreeCount(DustBitPickup.Key(2)), bits3 = PrefabPool.FreeCount(DustBitPickup.Key(3));
        var capped = DustDrops.Boss(99);
        Check("run start fills the dust pools: " + bits + " of each fraction, " + small + " ones, " + medium + " threes, " + large + " fives idle -- more than the biggest boss burst (" + capped.q1 + " of each fraction, " +
              capped.ones + " / " + capped.threes + " / " + capped.fives + ") plus the ordinary shower",
              bits == spawnGoodStuff.DustPrewarmBit && bits2 == bits && bits3 == bits && small == spawnGoodStuff.DustPrewarmSmall && medium == spawnGoodStuff.DustPrewarmMedium && large == spawnGoodStuff.DustPrewarmLarge &&
              PrefabPool.FreeCount(DustBitPickup.Key(8)) == spawnGoodStuff.DustPrewarmTwo && PrefabPool.FreeCount(DustBitPickup.Key(16)) == spawnGoodStuff.DustPrewarmFour &&
              spawnGoodStuff.DustPrewarmTwo >= capped.twos + 20 && spawnGoodStuff.DustPrewarmFour >= capped.fours + 10 &&
              capped.Pieces == 224 && bits >= capped.q1 + 40 && small >= capped.ones + 40 && medium >= capped.threes + 16 && large >= capped.fives + 8);

        // ---- THE POUR: every piece starts on the death point, then sprays out of it ----
        {
            var death = new Vector3(.83f, 1.47f, 0f);
            // a pooled piece that was last used far away, small and turned: reuse must not bring any of that back
            var dirty = spawner.DropStar(DustSize.Small, new Vector3(-2f, -3f, 0f));
            var dirtyPour = DustPourPiece.Ensure(dirty);
            dirtyPour.Begin(DustPour.Roll(DustPour.Body.Enemy, 0f, 3, 6, Seeded(70)));
            var dirtyBit = spawner.DropBit(1, new Vector3(2f, -3f, 0f));
            var dirtyBitPour = DustPourPiece.Ensure(dirtyBit);
            dirtyBitPour.Begin(DustPour.Roll(DustPour.Body.Enemy, DustDrops.Weight(1), 2, 6, Seeded(69)));
            for (int i = 0; i < 9; i++) dirtyBitPour.Step(1f / 60f);
            Pooled.Destroy(dirtyBit);
            for (int i = 0; i < 12; i++) dirtyPour.Step(1f / 60f);   // (mid-flight: moved, scaled, turned, its ghost out)
            Pooled.Destroy(dirty);
            PrefabPool.Flush();
            // the dying enemy's own footprint is still on the spot (what used to send the dust to a random place in the lane)
            var enemy = Thing("enemyShip", "Enimey");
            enemy.transform.position = death;
            SpawnFootprint.Attach(enemy, new Vector2(.6f, .6f), SpawnLayer.Enemy);
            var neighbour = Thing("enemyShip", "Enimey");
            neighbour.transform.position = death + new Vector3(.5f, .2f, 0f);
            SpawnFootprint.Attach(neighbour, new Vector2(.6f, .6f), SpawnLayer.Enemy);
            DustDrops.Roll = Seeded(71);
            bool dropped = DustDrops.OnEnemyKilled(enemy);
            var pieces = new List<DustPourPiece>();
            foreach (var pp in Object.FindObjectsByType<DustPourPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (pp.Pouring) pieces.Add(pp);
            const float Pixel = .01f;   // a screen pixel is about a hundredth of a unit
            float worstStart = 0f;
            bool unseen = true, reusedDirty = false;
            foreach (var pp in pieces)
            {
                worstStart = Mathf.Max(worstStart, Vector3.Distance(pp.transform.position, death));
                unseen &= pp.transform.localScale == Vector3.zero && !pp.GetComponent<Collider2D>().enabled && pp.transform.localRotation == Quaternion.identity && !pp.Ghost.enabled;
                reusedDirty |= pp == dirtyPour || pp == dirtyBitPour;
            }
            Check("FRAME 0: all " + pieces.Count + " pieces of a kill are EXACTLY on the death point (" + worstStart.ToString("0.0000") + " units off at most, a pixel is " + Pixel + "), with the dead enemy's and a neighbour's footprints still on it, " +
                  "a reused pooled piece included; unseen and uncatchable until their turn",
                  dropped && pieces.Count >= 8 && pieces.Count <= 16 && worstStart <= Pixel && unseen && reusedDirty);
            // then they pour: outward over time, each to its own place, the stream ticking
            float spreadEarly = 0f, spreadLate = 0f, highest = 0f;
            int outAt100ms = 0;
            for (int f = 1; f <= 90; f++)
            {
                float mean = 0f;
                foreach (var pp in pieces) { pp.Step(1f / 60f); mean += Vector3.Distance(pp.transform.position, death); highest = Mathf.Max(highest, pp.transform.position.y - death.y); }
                mean /= pieces.Count;
                if (f == 9) spreadEarly = mean;
                if (f == 30) spreadLate = mean;
                if (f == 6) foreach (var pp in pieces) if (DustPour.Out(pp.Flight, pp.Age)) outAt100ms++;
            }
            bool landed = true;
            float worstLand = 0f, farthest = 0f;
            foreach (var pp in pieces)
            {
                worstLand = Mathf.Max(worstLand, Vector3.Distance(pp.transform.position, death + (Vector3)pp.Flight.land));
                farthest = Mathf.Max(farthest, pp.Flight.land.magnitude);
                landed &= !pp.Pouring && pp.GetComponent<Collider2D>().enabled && pp.transform.localRotation == Quaternion.identity && !pp.Ghost.enabled && pp.transform.localScale.x > 0f;
            }
            Check("... they pour out of it in a ticking stream (" + outAt100ms + " of " + pieces.Count + " out after 100 ms), spray up (" + highest.ToString("0.00") + " units at the highest) and outward over time (mean " +
                  spreadEarly.ToString("0.00") + " units off at 150 ms, " + spreadLate.ToString("0.00") + " at 500 ms), and each settles on its own place in a loose ring within " + farthest.ToString("0.00") +
                  " units: upright, full size, catchable, its trail gone",
                  outAt100ms >= 1 && outAt100ms < pieces.Count && spreadLate > spreadEarly && spreadEarly > 0f && highest > .2f && landed && worstLand < .001f && farthest <= .55f && farthest > .1f);
            foreach (var pp in pieces) Pooled.Destroy(pp.gameObject);
            PrefabPool.Flush();
            Object.DestroyImmediate(enemy); Object.DestroyImmediate(neighbour);

            // the formula itself, for every body
            var pr = Seeded(72);
            bool pure = true, bigLast = true, bitsLow = true;
            string rhythm = "";
            foreach (DustPour.Body body in System.Enum.GetValues(typeof(DustPour.Body)))
            {
                var c = body == DustPour.Body.Boss ? DustDrops.Boss(0) : body == DustPour.Body.Elite ? DustDrops.Elite() : body == DustPour.Body.Enemy ? new DustDrops.Cluster { q1 = 4, q2 = 3, q3 = 2, ones = 2, threes = 1 } : new DustDrops.Cluster { q1 = 2, q2 = 1, ones = 1 };
                int n = c.Pieces, wavesSeen = 1;
                float lastDelay = -1f, pourFor = 0f, bigDone = 0f, smallDone = 0f, bigApex = 0f, smallApex = 0f, bitDone = 0f, bitApex = 0f, bitFlight = 0f, oneFlight = 0f;
                for (int k = 0; k < n; k++)
                {
                    int e4 = c.Bits + c.ones, e8 = e4 + c.twos, e12 = e8 + c.threes, e16 = e12 + c.fours;
                    int worth = k < c.q1 ? 1 : k < c.q1 + c.q2 ? 2 : k < c.Bits ? 3 : k < e4 ? 4 : k < e8 ? 8 : k < e12 ? 12 : k < e16 ? 16 : 20;
                    var size = DustDrops.SizeOf(worth);
                    var l = DustPour.Roll(body, DustDrops.Weight(worth), k, n, pr);
                    if (worth < 4) { bitDone = Mathf.Max(bitDone, l.delay + l.flight); bitApex += l.apex / Mathf.Max(1, c.Bits); bitFlight += l.flight / Mathf.Max(1, c.Bits); }
                    if (worth == 4) oneFlight += l.flight / Mathf.Max(1, c.ones);
                    pure &= DustPour.Offset(l, 0f) == Vector2.zero && DustPour.Offset(l, l.delay) == Vector2.zero && DustPour.Scale(l, l.delay) == 0f &&
                            (DustPour.Offset(l, l.Done + 1f) - l.land).sqrMagnitude < 1e-10f && DustPour.Scale(l, l.Done + 1f) == 1f && DustPour.Angle(l, l.Done) == 0f &&
                            DustPour.Offset(l, l.delay + l.flight * .5f).y > l.land.y * .5f + l.apex * .9f && l.delay >= lastDelay - 1e-5f;
                    if (lastDelay >= 0f && l.delay - lastDelay > .15f) wavesSeen++;   // (a beat, not a tick of the stream)
                    lastDelay = l.delay; pourFor = Mathf.Max(pourFor, l.delay);
                    if (worth >= 4 && size == DustSize.Large) { bigDone = Mathf.Max(bigDone, l.Done); bigApex += l.apex / Mathf.Max(1, c.fives); }
                    if (worth == 4) { smallDone = Mathf.Max(smallDone, l.Done); smallApex += l.apex / Mathf.Max(1, c.ones); }
                }
                if (c.fives > 0) bigLast &= bigDone > smallDone && bigApex > smallApex * 1.4f;
                // the fractions fly lower and quicker than a 1
                if (c.Bits > 0 && c.ones > 0) bitsLow &= bitApex < smallApex * .8f && bitFlight < oneFlight * .85f;
                rhythm += body + ": " + n + " pieces over " + pourFor.ToString("0.00") + " s in " + wavesSeen + " wave(s); ";
                pure &= body == DustPour.Body.Boss ? wavesSeen == 3 && pourFor > .5f && pourFor < 1.1f : body == DustPour.Body.Elite ? wavesSeen == 2 && pourFor > .25f && pourFor < .8f : wavesSeen == 1 && pourFor < .3f;
            }
            Debug.Log("[DUSTLEVEL] POUR " + rhythm);
            Check("the pour's formula: on the spot until its turn, an arc above the straight line, one soft bounce, then exactly its place; " + rhythm, pure);
            Check("the 5s fly higher and land last (the prize): an elite's and a boss's big pieces settle after every 1", bigLast);
            Check("the fractions fly lower and quicker than a 1, so the shower lands first and the prizes after it", bitsLow);
            DustDrops.Roll = Seeded(61);
        }

        // ordinary traffic already in the air, then the capped burst
        DustDrops.Roll = Seeded(61);
        for (int i = 0; i < 6; i++) DustDrops.Drop(DustDrops.RollEnemy(DustDrops.Roll), new Vector3(i - 3f, 2f, 0f), DustDropTuning.Spread);
        DustDrops.Drop(DustDrops.Elite(), Vector3.zero, DustDropTuning.EliteSpread);
        { int g = 0; while (DustDrops.HeldPieces > 0 && g++ < 50) DustDrops.Pump(); DustDrops.Pump(); }
        DustDrops.CapInEditMode = true;
        int created = PrefabPool.Created, reused = PrefabPool.Reused, inUse = PrefabPool.InUse, objects = Object.FindObjectsByType<PooledObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        DustDrops.Drop(capped, new Vector3(0f, 3f, 0f), DustDropTuning.BossSpread);
        // (no more than MaxActivationsPerFrame switch on in one frame: the rest of the burst follows over the next frames)
        int heldAtOnce = DustDrops.HeldPieces, pumps = 0;
        while (DustDrops.HeldPieces > 0 && pumps++ < 50) DustDrops.Pump();
        Check("a capped boss burst activates at most " + DustDrops.MaxActivationsPerFrame + " pieces in its frame (" + heldAtOnce + " held), the rest over " + pumps + " frames", heldAtOnce >= 224 - DustDrops.MaxActivationsPerFrame && pumps <= 8);
        DustDrops.CapInEditMode = false;
        int objectsAfter = Object.FindObjectsByType<PooledObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Check("A CAPPED BOSS BURST (224 pieces, fractions and the 2s and 4s included) BUILDS NO NEW PICKUP OBJECT: every piece is a pooled one reused (" + (PrefabPool.Reused - reused) + " reused, " + (PrefabPool.Created - created) + " created, " +
              DustDrops.HeldPieces + " held back), with the ordinary shower and an elite's cluster already in the air",
              PrefabPool.Created == created && PrefabPool.Reused - reused == 224 && PrefabPool.InUse - inUse == 224 && objectsAfter == objects && DustDrops.HeldPieces == 0);

        // a fraction off a warm pool allocates nothing (the three factories are made once, not a closure per piece)
        {
            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                var warm = spawner.DropBit(2, Vector3.zero);
                Pooled.Destroy(warm);
                PrefabPool.Flush();
                GameObject got = null;
                long bytes = TestHarness.AllocatedBytes(() => { got = spawner.DropBit(2, Vector3.zero); });
                Check("DropBit on a warm pool allocates nothing (" + bytes + " B; was a closure and a delegate a piece)", bytes == 0 && got != null);
                Pooled.Destroy(got);
                PrefabPool.Flush();
                foreach (int wq in new[] { 8, 16 })
                {
                    Pooled.Destroy(spawner.DropBit(wq, Vector3.zero));
                    PrefabPool.Flush();
                    GameObject got2 = null;
                    long bytes2 = TestHarness.AllocatedBytes(() => { got2 = spawner.DropBit(wq, Vector3.zero); });
                    Check("... and a " + (wq / 4) + " off its own warm pool allocates nothing (" + bytes2 + " B)", bytes2 == 0 && got2 != null);
                    Pooled.Destroy(got2);
                    PrefabPool.Flush();
                }
            }
            else Check("the allocation meter sees allocations", false);
        }

        // every piece caught or gone: all of them go back to the pool, none destroyed
        int discarded = PrefabPool.Discarded;
        // (the templates are inactive, so their clones are too: every pooled object is asked; one already idle ignores it)
        foreach (var po in Object.FindObjectsByType<PooledObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Pooled.Destroy(po.gameObject);
        PrefabPool.Flush();
        Check("... and when they are caught or leave the screen the surplus is kept pooled, none destroyed (" + PrefabPool.FreeCount(spawner.smStar) + " ones idle, cap " + spawnGoodStuff.DustCapSmall + ")",
              PrefabPool.Discarded == discarded && PrefabPool.FreeCount(spawner.smStar) == small && PrefabPool.FreeCount(spawner.medStar) == medium && PrefabPool.FreeCount(spawner.midStar) == large &&
              PrefabPool.FreeCount(DustBitPickup.Key(1)) == bits && PrefabPool.FreeCount(DustBitPickup.Key(2)) == bits && PrefabPool.FreeCount(DustBitPickup.Key(3)) == bits && PrefabPool.FreeCount(DustBitPickup.Key(8)) == spawnGoodStuff.DustPrewarmTwo && PrefabPool.FreeCount(DustBitPickup.Key(16)) == spawnGoodStuff.DustPrewarmFour &&
              PrefabPool.CapOf(DustBitPickup.Key(1)) == spawnGoodStuff.DustCapBit && PrefabPool.CapOf(DustBitPickup.Key(8)) == spawnGoodStuff.DustCapTwo && PrefabPool.CapOf(DustBitPickup.Key(16)) == spawnGoodStuff.DustCapFour &&
              PrefabPool.CapOf(spawner.smStar) == spawnGoodStuff.DustCapSmall && PrefabPool.CapOf(spawner.Atom) == PrefabPool.MaxFreePerKey);

        // should a pool ever run dry (three capped bursts in the air at once): at most a few are built a frame, the rest follow
        DustDrops.Pump();
        created = PrefabPool.Created;
        for (int i = 0; i < 3; i++) DustDrops.Drop(capped, new Vector3(0f, 3f, 0f), DustDropTuning.BossSpread);
        int builtAtOnce = PrefabPool.Created - created, heldNow = DustDrops.HeldPieces, frames = 0, worstFrame = 0;
        while (DustDrops.HeldPieces > 0 && frames < 400)
        {
            int before = PrefabPool.Created;
            DustDrops.Pump();
            worstFrame = Mathf.Max(worstFrame, PrefabPool.Created - before);
            frames++;
        }
        Check("a dry pool never spikes: three capped bursts at once built " + builtAtOnce + " that frame (at most " + DustDrops.MaxBuildsPerFrame + "), held " + heldNow + " pieces, and released them over " + frames +
              " frames, never more than " + worstFrame + " built in one; no piece lost",
              builtAtOnce <= DustDrops.MaxBuildsPerFrame && heldNow > 0 && worstFrame <= DustDrops.MaxBuildsPerFrame && DustDrops.HeldPieces == 0 && PrefabPool.InUse == 3 * 224);
        Check("flag off: the pools are the old small ones (12 trail stars, the 48 cap)", System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Pickups/spawnGoodStuff.cs").Contains("else PrefabPool.Prewarm(smStar, 12, SpecFor(smStar).dress);") && PrefabPool.MaxFreePerKey == 48);
        DustDrops.Roll = null;
        Object.DestroyImmediate(host);
        PrefabPool.ClearAndDestroy();
        PrefabPool.Clear();
        PrefabPool.ForceInEditMode = false;
        foreach (var name in new[] { "smStar1", PickupArt.MediumStar, "LargeStar1", "atom3a", "pauseAtom", "cooldownAtom", MagnetPull.ObjectName })
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t != null && t.name.StartsWith(name)) Object.DestroyImmediate(t.gameObject);
    }

    // ---- 3. the XP curve -------------------------------------------------------------------------------------

    static void Curve()
    {
        int[] want = { 10, 23, 40, 61, 86, 115, 148, 200, 270, 364, 492, 664, 896, 1209, 1633 };
        bool table = true, grows = true, steep = true;
        var line = new System.Text.StringBuilder();
        for (int l = 1; l <= 15; l++)
        {
            table &= RunLevel.Need(l) == want[l - 1];
            if (l > 1) grows &= RunLevel.Need(l) > RunLevel.Need(l - 1);
            if (l > RunLevel.SteepFrom) steep &= RunLevel.Need(l) >= RunLevel.Need(l - 1) * 1.3f;
            line.Append("LV").Append(l).Append(">").Append(l + 1).Append(": ").Append(RunLevel.Need(l)).Append(l < 15 ? "  " : "");
        }
        Debug.Log("[DUSTLEVEL] XP CURVE " + line);
        Check("the curve: 10 23 40 61 86 115 148, then x1.35 a level (200 270 364 ...)", table && grows);
        Check("a gentle start (10 for the first level), much harder past level " + RunLevel.SteepFrom + ": every level there needs at least 30% more than the one before, level 15 is " +
              (RunLevel.Need(15) / RunLevel.Need(1)) + "x level 1", steep && RunLevel.Need(1) == 10 && RunLevel.Need(15) > 100 * RunLevel.Need(1));
        Check("totals: level 2 at 10, level 8 at 483, level 11 at " + RunLevel.TotalFor(11), RunLevel.TotalFor(1) == 0 && RunLevel.TotalFor(2) == 10 && RunLevel.TotalFor(8) == 483 && RunLevel.TotalFor(11) > 1300);

        On();
        Check("a new run starts at level 1 with an empty bar", RunLevel.Level == 1 && RunLevel.Xp == 0 && RunLevel.Fill == 0f && DronePicks.PendingCount == 0);
        int ups = 0;
        for (int i = 0; i < 9; i++) ups += RunLevel.OnDustCaught(DustSize.Small);
        Check("nine 1s: 9 / 10, no level yet", ups == 0 && RunLevel.Level == 1 && RunLevel.Xp == 9 && Mathf.Approximately(RunLevel.Fill, .9f) && DronePicks.PendingCount == 0);
        ups = RunLevel.OnDustCaught(DustSize.Medium);
        Check("a 3 fills the bar: level 2, the overflow (2) carries, ONE pick is queued", ups == 1 && RunLevel.Level == 2 && RunLevel.Xp == 2 && RunLevel.LevelUps == 1 && DronePicks.PendingCount == 1);
        ups = RunLevel.AddXp(21 + 40 + 4);
        Check("a big catch can level twice: each level queues its own pick", ups == 2 && RunLevel.Level == 4 && RunLevel.Xp == 4 && DronePicks.PendingCount == 3);
        Check("a level-up pick opens on the Enemy odds", DronePicks.OpenNext() && DronePicks.Source == PickSource.LevelUp && DronePicks.IsOpen);
        ShotAtoms.BeginRun(3);
        Check("the level is the run's: a new run is level 1 again, nothing queued or open", RunLevel.Level == 1 && RunLevel.Xp == 0 && RunLevel.TotalXp == 0 && DronePicks.PendingCount == 0 && !DronePicks.IsOpen);
    }

    // ---- 4. rarity ----------------------------------------------------------------------------------------------

    static void Rarity()
    {
        const int N = 400000;
        string[] names = { "level-up (Enemy)", "elite chest (Elite)", "boss vault (Boss)" };
        for (int s = 0; s < 3; s++)
        {
            var roll = Seeded(100 + s);
            var n = new int[4];
            for (int i = 0; i < N; i++) n[(int)DronePickDeck.RollRarity((PickSource)s, roll())]++;
            var odds = DronePickDeck.Odds[s];
            bool ok = true;
            string got = "";
            for (int r = 0; r < 4; r++)
            {
                float pct = n[r] * 100f / N;
                // within 5% of the odd, or .1 of a point for the small ones; a zero odd never happens
                ok &= odds[r] == 0f ? n[r] == 0 : Mathf.Abs(pct - odds[r]) <= Mathf.Max(.1f, odds[r] * .05f);
                got += (r > 0 ? " / " : "") + pct.ToString("0.00");
            }
            Check(names[s] + ": " + got + " over " + N + " seeded rolls, for " + odds[0] + " / " + odds[1] + " / " + odds[2] + " / " + odds[3], ok);
        }
        Check("the odds are the plan's table and each sums to 100",
              DronePickDeck.Odds[0][0] == 72f && DronePickDeck.Odds[0][1] == 23.5f && DronePickDeck.Odds[0][2] == 4f && DronePickDeck.Odds[0][3] == .5f &&
              DronePickDeck.Odds[1][0] == 0f && DronePickDeck.Odds[1][1] == 55f && DronePickDeck.Odds[1][2] == 38f && DronePickDeck.Odds[1][3] == 7f &&
              DronePickDeck.Odds[2][2] == 80f && DronePickDeck.Odds[2][3] == 20f);

        // purely random: the same rolls give the same rarities whatever the run looks like
        On();
        var a = DronePickDeck.RollRarities(PickSource.LevelUp, Seeded(7));
        RunLevel.AddXp(500);
        for (int i = 0; i < 12; i++) { DronePicks.Roll = Seeded(900 + i); if (DronePicks.OpenNext()) DronePicks.Choose(0); }
        DronePicks.Roll = null;
        var b = DronePickDeck.RollRarities(PickSource.LevelUp, Seeded(7));
        Check("nothing in the run moves the odds: level " + RunLevel.Level + " with " + DroneBuild.Picks + " picks taken rolls the same rarities from the same rolls", a[0] == b[0] && a[1] == b[1] && a[2] == b[2] && DroneBuild.Picks > 0);
    }

    // ---- 5. the elite chest ----------------------------------------------------------------------------------------

    static void Chest()
    {
        const int N = 200000;
        var roll = Seeded(21);
        int chests = 0;
        for (int i = 0; i < N; i++) if (DronePickDeck.RollEliteChest(roll())) chests++;
        float pct = chests * 100f / N;
        Check("an elite drops a chest " + pct.ToString("0.00") + "% of the time over " + N + " seeded kills (EliteChestChance " + DronePickDeck.EliteChestChance + ", five points over the old 12%)",
              Mathf.Abs(pct - DronePickDeck.EliteChestChance * 100f) < .3f && Mathf.Approximately(DronePickDeck.EliteChestChance, .17f));
        Check("not every time, and not never: a roll under the chance drops, one at it does not", DronePickDeck.RollEliteChest(.1699f) && !DronePickDeck.RollEliteChest(.17f) && !DronePickDeck.RollEliteChest(.99f));

        roll = Seeded(22);
        int noEpic = 0, lifted = 0, legendary = 0, commons = 0;
        for (int i = 0; i < 50000; i++)
        {
            var r = DronePickDeck.RollRarities(PickSource.EliteChest, roll);
            int epics = 0;
            foreach (var x in r) { if (x >= PickRarity.Epic) epics++; if (x == PickRarity.Legendary) legendary++; if (x == PickRarity.Common) commons++; }
            if (epics == 0) noEpic++;
            if (epics == 1) lifted++;
        }
        Check("every chest pick has at least one Epic or better among its three cards (50,000 seeded chests, " + noEpic + " without); the others stay on the Elite odds (no Common, " + legendary + " Legendary cards)",
              noEpic == 0 && commons == 0 && legendary > 0 && lifted > 0);
        roll = Seeded(23);
        int levelNoEpic = 0;
        for (int i = 0; i < 2000; i++)
        {
            var r = DronePickDeck.RollRarities(PickSource.LevelUp, roll);
            if (r[0] < PickRarity.Epic && r[1] < PickRarity.Epic && r[2] < PickRarity.Epic) levelNoEpic++;
        }
        Check("the guarantee is the chest's alone: a level-up pick usually has no Epic (" + levelNoEpic + " of 2000)", levelNoEpic > 1500);

        // the pickup: dropped, caught, one chest pick whose dealt cards honour the promise
        ShotFeelTest.FreshScene();
        On();
        bool none = DroneChestPickup.OnEliteKilled(Vector3.zero, .5f);
        bool drop = DroneChestPickup.OnEliteKilled(new Vector3(0f, 1f, 0f), .05f);
        var chest = Object.FindFirstObjectByType<DroneChestPickup>();
        Check("a losing roll drops nothing; a winning one drops the chest pickup (the Bastion art, smaller than the vault)",
              !none && drop && chest != null && chest.source == PickSource.EliteChest && DroneChestPickup.ChestsDropped == 1 && chest.CompareTag("pickUp") &&
              chest.GetComponent<SpriteRenderer>().sprite != null && DroneChestPickup.ChestUnits < DroneChestPickup.VaultUnits &&
              Mathf.Abs(chest.GetComponent<SpriteRenderer>().bounds.size.x - DroneChestPickup.CarriedUnits(PickSource.EliteChest)) < .02f);
        int queued = chest != null ? chest.Open() : 0;
        DronePicks.Roll = Seeded(24);
        bool opened = DronePicks.OpenNext();
        bool epic = false;
        if (opened) foreach (var c in DronePicks.Cards) epic |= c.rarity >= PickRarity.Epic;
        Check("catching it opens one pick, from the chest, with an Epic card in it", queued == 1 && opened && DronePicks.Source == PickSource.EliteChest && epic && Object.FindFirstObjectByType<DroneChestPickup>() == null);
        DronePicks.Choose(0);
        bool vault = DroneChestPickup.OnBossDestroyed(new Vector3(0f, 2f, 0f));
        var v = Object.FindFirstObjectByType<DroneChestPickup>();
        Check("a destroyed boss drops the vault", vault && v != null && v.source == PickSource.BossVault && Mathf.Abs(v.GetComponent<SpriteRenderer>().bounds.size.x - DroneChestPickup.VaultUnits) < .02f);
        if (v != null) Object.DestroyImmediate(v.gameObject);
        DronePicks.Roll = null;
    }

    // ---- 5b. the opening: the light is exactly as tall as the gap ---------------------------------------------------------------

    static void ChestOpening()
    {
        ShotFeelTest.FreshScene();
        foreach (var source in new[] { PickSource.EliteChest, PickSource.BossVault })
        {
            string name = source == PickSource.BossVault ? "vault" : "chest";
            var sprite = Resources.Load<Sprite>(source == PickSource.BossVault ? DroneChestPickup.VaultSprite : DroneChestPickup.ChestSprite);
            var gap = ChestGap.For(source);
            // the same measurement, made here straight from the PNG (row 0 at the bottom, as Unity loads it)
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes("Assets/Art/Resources/DronePicks/" + name + ".png"));
            var px = tex.GetPixels32();
            int W = tex.width, H = tex.height;
            var measured = ChestGap.Measure(px, W, 0, 0, W, H);
            Object.DestroyImmediate(tex);
            System.Func<int, int, bool> glows = (x, y) => { var c = px[y * W + x]; return c.a > 0 && c.r > 140 && c.g < 100 && c.r > 2 * c.g && c.b > 90; };
            System.Func<int, bool, int[]> span = (x, glow) => { int b = -1, t = -1; for (int y = 0; y < H; y++) if (glow ? glows(x, y) : px[y * W + x].a > 0) { if (b < 0) b = y; t = y; } return new[] { b, t }; };
            // the two glowing columns nearest the middle: the door panels' facing inner edges
            int most = 0, ga = -1, gb = -1;
            var count = new int[W];
            for (int x = W / 2 - 6; x <= W / 2 + 6; x++) { for (int y = 0; y < H; y++) if (glows(x, y)) count[x]++; most = Mathf.Max(most, count[x]); }
            for (int x = W / 2 - 6; x <= W / 2 + 6; x++) if (count[x] * 2 >= most) { if (ga < 0) ga = x; gb = x; }
            int[] ea = span(ga, true), eb = span(gb, true), outerL = span(gap.seam - 1, false), outerR = span(gap.seam, false);
            int innerBottom = Mathf.Max(ea[0], eb[0]), innerTop = Mathf.Min(ea[1], eb[1]);
            int outerBottom = Mathf.Max(outerL[0], outerR[0]), outerTop = Mathf.Min(outerL[1], outerR[1]);
            Check(name + ": the split is down the middle of the art's own seam: the two glowing panel edges are columns " + ga + " and " + gb + ", the seam is x " + gap.seam + " (of " + W + "), so each door keeps its own edge and no strip of the other's",
                  gap.ok && gap.inner && gap.width == W && gap.height == H && gb > ga && gap.seam == (ga + gb + 1) / 2 && gap.seam > ga && gap.seam <= gb);
            Check(name + ": THE OPENING IS THE DOOR PANELS' INNER EDGES, INSIDE THE FRAME: rows " + gap.bottom + ".." + gap.top + " (measured from the glowing edges), against the box's outline at the seam " + outerBottom + ".." + outerTop +
                  " (ChestGap's table; Measure reads " + measured.bottom + ".." + measured.top + " from the PNG): " + (gap.bottom - outerBottom) + " px in from the bottom bar, " + (outerTop - gap.top) + " px in from the top bar and rim",
                  gap.bottom == innerBottom && gap.top == innerTop && measured.ok && measured.inner && measured.seam == gap.seam && measured.bottom == gap.bottom && measured.top == gap.top &&
                  measured.width == gap.width && measured.height == gap.height && sprite != null && Mathf.RoundToInt(sprite.rect.width) == W && gap.bottom >= outerBottom + 3 && gap.top <= outerTop - 3 && gap.Rows > H / 2);

            string why = null;
            int poses = 0, litCharge = 0, litBurst = 0, litHold = 0, maxSlide = 0;
            bool shook = false;
            foreach (float units in new[] { source == PickSource.BossVault ? DroneChestPickup.VaultUnits : DroneChestPickup.ChestUnits, .31f, 1.9f, 3.33f })
            {
                var home = new Vector3(.37f, -1.21f, 0f);
                var o = DroneChestOpening.Build(source, home, units);
                var st = o.Timing;
                float pxU = o.PixelUnits, eps = pxU * .01f;
                if (o.Beam.sortingOrder >= o.Left.sortingOrder || o.Core.sortingOrder >= o.Left.sortingOrder || o.Dark.sortingOrder >= o.Left.sortingOrder || o.Glow.sortingOrder >= o.Left.sortingOrder)
                    why = "the light is not drawn behind the doors";
                for (float t = 0f; t <= st.Total + .001f; t += .02f)
                {
                    o.Pose(t);
                    int slide = o.SlideAt(t);
                    maxSlide = Mathf.Max(maxSlide, slide);
                    poses++;
                    shook |= (o.transform.position - home).sqrMagnitude > 1e-10f;
                    if (t > .05f && t < st.CrackAt - .02f) litCharge += o.FxPixelsLit;
                    if (t > st.BurstAt + .02f && t < st.HoldAt) litBurst += o.FxPixelsLit;
                    if (t > st.HoldAt + .02f && t < st.HandOffAt) litHold += o.FxPixelsLit;
                    if (slide > 0 && (o.transform.position - home).sqrMagnitude > 1e-10f) why = "the box shakes after it opened at t " + t.ToString("0.00");
                    if (slide == 0) { if (o.Beam.enabled || o.Core.enabled || o.Dark.enabled || o.Glow.enabled) why = "light with the doors shut at " + t; continue; }
                    // THE INNER OPENING, at this size: its rows, and the dark space between the two slid-apart doors
                    float bottomY = o.transform.position.y + (gap.bottom - gap.height * .5f) * pxU, topY = o.transform.position.y + (gap.top + 1 - gap.height * .5f) * pxU;
                    float doorL = o.Left.bounds.max.x, doorR = o.Right.bounds.min.x;
                    foreach (var light in new[] { o.Dark, o.Glow, o.Beam, o.Mid, o.Core })
                    {
                        Bounds b = light.bounds;
                        // on every axis: exactly the opening's rows, and never over either door
                        if (Mathf.Abs(b.max.y - topY) > eps || Mathf.Abs(b.min.y - bottomY) > eps)
                            why = light.name + " at " + units + " units, t " + t.ToString("0.00") + ": rows " + b.min.y.ToString("0.0000") + ".." + b.max.y.ToString("0.0000") + " are not the opening's " + bottomY.ToString("0.0000") + ".." + topY.ToString("0.0000");
                        if (b.min.x < doorL - eps || b.max.x > doorR + eps) why = light.name + " overlaps a door at t " + t.ToString("0.00");
                        float wpx = b.size.x / pxU;
                        if (Mathf.Abs(wpx - Mathf.Round(wpx)) > .01f) why = light.name + " is " + wpx.ToString("0.00") + " px wide (not on the pixel grid)";
                    }
                    float gapPx = (doorR - doorL) / pxU;
                    if (Mathf.Abs(gapPx - 2 * slide) > .01f) why = "the doors are " + gapPx.ToString("0.00") + " px apart, not " + 2 * slide;
                    if (Mathf.Abs(o.Dark.bounds.size.x / pxU - 2 * slide) > .01f) why = "the dark space does not fill the gap at t " + t.ToString("0.00");
                    // settled open, before the last pulse: dark space on each side of the light, so both door edges read
                    // the core is a core, never the whole gap: the light keeps its falloff to the very end
                    if (o.Core.bounds.size.x >= o.Beam.bounds.size.x - eps && slide > DroneChestOpening.EdgeDarkPx + 2) why = "the core fills the beam at t " + t.ToString("0.00") + " (a flat block)";
                    if (slide == DroneChestOpening.SlidePx)
                    {
                        float leftDark = (o.Beam.bounds.min.x - doorL) / pxU, rightDark = (doorR - o.Beam.bounds.max.x) / pxU;
                        if (Mathf.Abs(leftDark - DroneChestOpening.EdgeDarkPx) > .01f || Mathf.Abs(rightDark - DroneChestOpening.EdgeDarkPx) > .01f)
                            why = "open: " + leftDark.ToString("0.0") + " / " + rightDark.ToString("0.0") + " px of dark beside the light, not " + DroneChestOpening.EdgeDarkPx + " on each side";
                    }
                }
                if (o.SlideAt(st.Total) != DroneChestOpening.SlidePx) why = "the doors do not settle at " + DroneChestOpening.SlidePx + " px";
                Object.DestroyImmediate(o.gameObject);
            }
            Check(name + ": at four drawn sizes and every 20 ms (" + poses + " poses) the dark space, glow, beam and core are BEHIND the doors, cover exactly the inner opening's rows, never overlap a door and sit on the sprite's pixel grid" +
                  (why != null ? " -- " + why : ""), why == null);
            Check(name + ": it charges (the box shakes, " + litCharge + " lightning pixels along the seam and frame), the doors kick to " + maxSlide + " px and settle at " + DroneChestOpening.SlidePx +
                  ", it bursts (" + litBurst + " pixels of bolts, ring and sparks) and the forks keep skittering through the hold (" + litHold + ")",
                  shook && litCharge > 0 && litBurst > litCharge && litHold > 0 && maxSlide == DroneChestOpening.SlidePx + DroneChestOpening.KickPx);
        }
        // NO SPRITE LEFT BEHIND: the door halves are cut once per box and shared; each opening's own lightning sprite and
        // texture go with it (three sprites a box used to stay behind, never destroyed)
        {
            foreach (var source in new[] { PickSource.EliteChest, PickSource.BossVault })
            {
                var warm = DroneChestOpening.Build(source, Vector3.zero, 1f);
                if (warm != null) { warm.SendMessage("OnDestroy"); Object.DestroyImmediate(warm.gameObject); }
            }
            int sprites = Resources.FindObjectsOfTypeAll<Sprite>().Length, textures = Resources.FindObjectsOfTypeAll<Texture2D>().Length, cuts = DroneChestOpening.DoorCuts;
            bool shared = true;
            Sprite firstLeft = null;
            for (int n = 0; n < 20; n++)
            {
                var o = DroneChestOpening.Build(n % 2 == 0 ? PickSource.EliteChest : PickSource.BossVault, Vector3.zero, 1f);
                if (o == null) { shared = false; break; }
                o.Pose(.5f);
                var left = o.transform.Find("Left").GetComponent<SpriteRenderer>().sprite;
                if (n == 0) firstLeft = left; else if (n % 2 == 0) shared &= left == firstLeft;
                o.SendMessage("OnDestroy");   // (edit mode sends no OnDestroy to a plain MonoBehaviour: what play does when the opening ends)
                Object.DestroyImmediate(o.gameObject);
            }
            int spritesAfter = Resources.FindObjectsOfTypeAll<Sprite>().Length, texturesAfter = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            Check("20 openings leave no sprite or texture behind (" + sprites + " -> " + spritesAfter + " sprites, " + textures + " -> " + texturesAfter + " textures) and share one cut of each box's doors (" +
                  (DroneChestOpening.DoorCuts - cuts) + " new cuts)",
                  shared && spritesAfter == sprites && texturesAfter == textures && DroneChestOpening.DoorCuts == cuts);
        }
        var cs = DroneChestOpening.ChestStyle; var vs = DroneChestOpening.VaultStyle;
        Check("the whole opening takes " + cs.Total.ToString("0.00") + " s (chest) / " + vs.Total.ToString("0.00") + " s (vault): the vault's is the bigger one (a longer charge, more forks and sparks, a wider ring)",
              cs.Total >= 1.2f && cs.Total <= 1.8f && vs.Total >= 1.2f && vs.Total <= 2f && vs.charge > cs.charge && vs.forks > cs.forks && vs.sparks > cs.sparks && vs.ringPx > cs.ringPx);
        string src = File.ReadAllText("Assets/Scripts/Gameplay/Progression/DroneChestOpening.cs");
        Check("a new tap skips it straight to the cards; a crackle on the charge, a boom and a light haptic on the crack",
              DroneChestOpening.FlashSeconds <= .12f && DroneChestOpening.BloomSeconds <= .1f && src.Contains("Finished(t, style.Total, tap, buttonClicks.playerDied)") && src.Contains("ChestOpenAudio.Play(") && !src.Contains("IntroAudio.PlayBars") && !src.Contains("collisionDetection.PlayExplosion") && src.Contains("Haptics.Play(Haptics.Pulse.Light);"));
        On();
        // THE OPENING IS SEEN (user, 2026-12-22): its full length plays, a tap in the first half second cannot skip it, a later new tap can,
        // and it hands off to the reward cards (the pick waits on Playing == 0)
        foreach (var st in new[] { cs, vs })
        {
            bool full = true, noEarlySkip = true;
            for (float t = 0f; t < st.Total - .001f; t += .01f)
            {
                bool ends = DroneChestOpening.Finished(t, st.Total, false, false);
                full &= !ends;                                                              // runs to its end with no input
                if (t <= .5f) noEarlySkip &= !DroneChestOpening.Finished(t, st.Total, true, false);   // a new press in the first 0.5 s does nothing
            }
            Check("the opening (" + st.Total.ToString("0.00") + " s) is not over before its end, a new tap cannot skip it in the first 0.5 s",
                  full && noEarlySkip && DroneChestOpening.Finished(st.Total, st.Total, false, false) && DroneChestOpening.SkipAfter >= .5f);
            Check("a deliberate tap after " + DroneChestOpening.SkipAfter.ToString("0.00") + " s skips it; the ship dying ends it", 
                  DroneChestOpening.Finished(DroneChestOpening.SkipAfter + .02f, st.Total, true, false) && DroneChestOpening.Finished(.1f, st.Total, false, true));
        }
        // the nine frames follow the beats: shut through the first of the charge, every frame shown, the last one through the hand-off
        {
            DroneChestOpening.ResetForRun();
            var o = DroneChestOpening.Play(PickSource.EliteChest, Vector3.zero, 1f);
            bool framesMode = o != null && o.PlaysFrames;
            bool inOrder = true, seen9 = true; int last = -1; var seen = new bool[DroneChestOpening.BoxFrameCount];
            if (framesMode)
            {
                for (float t = 0f; t <= cs.Total; t += .005f) { int fi = o.FrameIndex(t); inOrder &= fi >= last; last = fi; seen[fi] = true; }
                foreach (bool b in seen) seen9 &= b;
                Check("the crate's 9 frames play in order, all seen, frame 0 shut at the start and the last one held at the hand-off",
                      inOrder && seen9 && o.FrameIndex(0f) == 0 && o.FrameIndex(cs.HandOffAt + .01f) == DroneChestOpening.BoxFrameCount - 1 && o.PopAt(0f) == 1f && Mathf.Approximately(o.PopAt(1f), o.PopPeak) && o.PopPeak >= 1f);
                Check("the crate swells to about a third of the view's width at its peak (30% chest, 34% vault of its box, the crate body about 78% of that)",
                      Mathf.Abs(DroneChestOpening.PeakFor(PickSource.EliteChest, DroneChestPickup.ChestUnits, 5.6f) * DroneChestPickup.ChestUnits / 5.6f - .30f) < .005f &&
                      Mathf.Abs(DroneChestOpening.PeakFor(PickSource.BossVault, DroneChestPickup.VaultUnits, 5.6f) * DroneChestPickup.VaultUnits / 5.6f - .34f) < .005f);
                Check("the opening holds the world while it plays and hands it back after (the cards come next)", DroneChestOpening.Playing == 1 && DronePicks.HoldsWorld);
            }
            if (o != null) { Object.DestroyImmediate(o.gameObject); }
            DroneChestOpening.ResetForRun();
        }
        On();
        Check("no opening on screen: nothing held; the pick waits while one plays", DroneChestOpening.Playing == 0 && !DronePicks.HoldsWorld);
    }

    // ---- 6. one type per drone, the full squad ----------------------------------------------------------------------------

    static bool Invariants(out string why)
    {
        why = null;
        var seen = new HashSet<DroneType>();
        for (int s = 0; s < DroneSquad.Slots; s++)
        {
            if (!DroneBuild.IsTyped(s)) continue;
            var t = DroneBuild.TypeOf(s);
            if (!seen.Add(t)) { why = DroneTypes.Name(t) + " held twice"; return false; }
            int l = DroneBuild.LevelOf(s);
            if (l < 1 || l > DroneTypes.MasteryLevel) { why = "level " + l; return false; }
        }
        // MODULES: at most Sockets a drone, never the same one twice on a drone, levels 1..MaxLevel, and a drone's shot atoms are its shot modules
        for (int s = 0; s < DroneSquad.Slots; s++)
        {
            int atoms = 0, shotModules = 0;
            for (int k = 0; k < DroneBuild.Sockets; k++)
            {
                var m = DroneBuild.ModuleAt(s, k);
                if (m == DroneType.None) { if (DroneBuild.ModuleLevelAt(s, k) != 0) { why = "a level on an empty socket"; return false; } continue; }
                if (!DroneTypes.IsModule(m)) { why = DroneTypes.Name(m) + " in a socket"; return false; }
                int l = DroneBuild.ModuleLevelAt(s, k);
                if (l < 1 || l > DroneTypes.MaxLevel) { why = DroneTypes.Name(m) + " at level " + l; return false; }
                for (int j = 0; j < k; j++) if (DroneBuild.ModuleAt(s, j) == m) { why = DroneTypes.Name(m) + " twice on drone " + s; return false; }
                ShotAtom atom;
                // (2026-12-24: only a GUN has shot atoms -- its volley is their one reader. Every other drone reads its modules through the one
                //  table, ModuleFit, and carries none; and no module sits in a socket where it does nothing.)
                if (ModuleFit.ShapeAt(s) == FitShape.Gun && DroneTypes.AtomOf(m, out atom) && (int)atom < ShotAtomTuning.PerDroneAtoms) shotModules++;
                if (!ModuleFit.Alive(s, m)) { why = DroneTypes.Name(m) + " does nothing on drone " + s + " (" + DroneTypes.Name(DroneBuild.TypeOf(s)) + ")"; return false; }
            }
            for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++) if (ShotAtoms.Level(s, (ShotAtom)a) > 0) atoms++;
            if (atoms != shotModules) { why = "drone " + s + " carries " + atoms + " shot atoms for " + shotModules + " shot modules"; return false; }
        }
        return true;
    }

    static void SquadRules()
    {
        ShotFeelTest.FreshScene();
        // random play: many runs, every card legal, the invariants after every pick
        int runs = 300, picks = 0, fullDeals = 0, fullNew = 0, roomDeals = 0, roomNoNew = 0, dup = 0, badStep = 0, commonRecruit = 0, broken = 0, recruits = 0, fusions = 0, dustCards = 0, masteries = 0, noOp = 0;
        string firstWhy = null;
        for (int run = 0; run < runs; run++)
        {
            On(1 + run % 3);
            var roll = Seeded(1000 + run);
            DroneSquad.CollectCore(DroneMode.Straight);   // the starter
            for (int p = 0; p < 45; p++)
            {
                var source = p % 11 == 10 ? PickSource.BossVault : p % 7 == 6 ? PickSource.EliteChest : PickSource.LevelUp;
                DroneBuild.Sync();
                bool full = DroneBuild.Full;
                bool unowned = false;
                foreach (var t in DroneTypes.Pool) unowned |= !DroneBuild.Owns(t) && !DroneBuild.IsBanished(t) && !DroneTypes.IsModule(t);   // (an unheld DRONE type: modules take sockets, not slots)
                var cards = DronePickDeck.Deal(source, roll);
                bool anyNew = false;
                for (int i = 0; i < cards.Length; i++)
                {
                    var c = cards[i];
                    bool newDrone = c.kind == PickKind.NewType && !DroneTypes.IsModule(c.type);
                    anyNew |= c.kind == PickKind.NewType;
                    if (newDrone && (DroneBuild.Owns(c.type) || !DroneBuild.IsOpen(c.slot))) fullNew++;
                    if (c.kind == PickKind.NewType && DroneTypes.IsModule(c.type) && (c.slot != -1 || !DroneBuild.CanPlaceModule(c.type))) fullNew++;   // (a new module card: no drone yet, and a socket is free for it)
                    if (c.kind == PickKind.LevelUp && DroneTypes.IsModule(c.type) && (c.slot < 0 || DroneBuild.ModuleLevelOn(c.slot, c.type) != c.from)) fullNew++;   // (a module level-up names its copy)
                    if (c.kind == PickKind.Recruit && c.rarity < PickRarity.Rare) commonRecruit++;
                    if (c.kind == PickKind.LevelUp && c.rarity != PickRarity.Legendary && c.to != c.from + 1) badStep++;
                    if (c.kind == PickKind.Dust) dustCards++;
                    // every card is a real step: never a no-op level line
                    if ((c.kind == PickKind.LevelUp || c.kind == PickKind.Mastery) && c.to <= c.from) noOp++;
                    if (c.kind == PickKind.NewType && c.to < 1) noOp++;
                    for (int j = 0; j < i; j++)
                        if (c.kind != PickKind.Dust && cards[j].kind != PickKind.Dust && c.kind != PickKind.Recruit && cards[j].kind != PickKind.Recruit && c.type == cards[j].type) dup++;
                }
                bool newDroneCard = false;
                foreach (var cc in cards) newDroneCard |= cc.kind == PickKind.NewType && !DroneTypes.IsModule(cc.type);
                if (full) { fullDeals++; if (newDroneCard) fullNew++; }
                else if (unowned) { roomDeals++; if (!anyNew) roomNoNew++; }
                var pick = cards[Mathf.Min(cards.Length - 1, Mathf.FloorToInt(roll() * cards.Length))];
                var r = DronePickDeck.Apply(pick);
                if (!r.ok) broken++;
                if (pick.kind == PickKind.Recruit) recruits++;
                if (pick.kind == PickKind.Combo) fusions++;
                if (pick.kind == PickKind.Mastery) masteries++;
                picks++;
                string why;
                if (!Invariants(out why)) { broken++; if (firstWhy == null) firstWhy = why; }
            }
        }
        Debug.Log("[DUSTLEVEL] random play: " + runs + " runs, " + picks + " picks, " + fullDeals + " deals to a full squad, " + roomDeals + " with room, " + recruits + " recruits, " +
                  fusions + " fusions, " + masteries + " masteries, " + dustCards + " dust cards");
        Check("each drone slot holds exactly one drone type, no drone type is held twice, levels stay 1..7, every drone carries at most 2 modules (never the same one twice) and its shot atoms are its shot modules, every card applied" + (firstWhy != null ? ": " + firstWhy : ""), broken == 0);
        Check("a full squad is never dealt a new DRONE (" + fullDeals + " deals), a new drone only ever lands on an empty or open slot, a new module has a free socket and a level-up names its copy", fullDeals > 500 && fullNew == 0);
        Check("with room there is always at least one new-type card (" + roomDeals + " deals)", roomDeals > 500 && roomNoNew == 0);
        Check("no two cards of a pick are the same upgrade; every card is exactly +1 level; Recruit is a Rare item (never on a Common card)", dup == 0 && badStep == 0 && commonRecruit == 0);
        Check("no card is ever a no-op: a level-up always ends above where it starts (a Legendary's goes straight to L5, a Mastery to the sixth), in " + picks * 3 + " cards dealt", noOp == 0);
        Check("the run reached recruits", recruits > 0);

        // the rules one by one, on a squad of 3
        On(3);
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        Check("the starter is an OPEN Gunner; the two dock slots are empty: there is room", DroneBuild.IsOpen(0) && DroneBuild.TypeOf(0) == DroneType.Gunner && DroneBuild.IsEmpty(1) && DroneBuild.IsEmpty(2) && DroneBuild.OpenSlot() == 1);
        bool a = DroneBuild.SetType(1, DroneType.Hunter, DroneTypes.ComboPartLevel), b = DroneBuild.SetType(2, DroneType.Sweeper, 3), c2 = DroneBuild.SetType(0, DroneType.Gunner, 1);
        bool mods = DroneBuild.AddModule(1, DroneType.Crit, DroneTypes.ComboPartLevel) && DroneBuild.AddModule(0, DroneType.Twin, 1);
        Check("three new drone types land on the three slots; the squad is full; the modules ride in sockets and took no slot", a && b && c2 && mods && DroneBuild.Full && DroneBuild.OpenSlot() < 0 && DroneBuild.SlotOf(DroneType.Gunner) == 0 &&
              DroneBuild.SlotOf(DroneType.Twin) == 0 && DroneBuild.SlotOf(DroneType.Crit) == 1);
        Check("a drone type the squad holds can't be added again, a typed slot can't take a new type, and a module can't be typed into a slot", !DroneBuild.SetType(0, DroneType.Hunter, 1) && !DroneBuild.SetType(0, DroneType.Magnet, 1) && !DroneBuild.SetType(1, DroneType.Twin, 1));
        int newCards = 0, levelCards = 0, recruitCards = 0, comboCards = 0, epicDeals = 0, epicWithCombo = 0;
        var roll2 = Seeded(31);
        for (int i = 0; i < 3000; i++)
        {
            var cards = DronePickDeck.Deal(i % 3 == 0 ? PickSource.EliteChest : PickSource.LevelUp, roll2);
            bool epic = false, combo = false;
            foreach (var card in cards)
            {
                if (card.kind == PickKind.NewType && !DroneTypes.IsModule(card.type)) newCards++;
                if (card.kind == PickKind.LevelUp) levelCards++;
                if (card.kind == PickKind.Recruit) recruitCards++;
                if (card.kind == PickKind.Combo) { comboCards++; combo = true; }
                epic |= card.rarity >= PickRarity.Epic;
            }
            if (epic) { epicDeals++; if (combo) epicWithCombo++; }
        }
        Check("FULL SQUAD: 3000 picks, no new drone; only level-ups, new modules for the free sockets, Recruit (Rare+) and the evolution (" + levelCards + " / " + recruitCards + " / " + comboCards + ")", newCards == 0 && levelCards > 0 && recruitCards > 0);
        Check("Hunter L3 + Crit L3: every pick with an Epic or better card offers the DEADEYE fusion (" + epicWithCombo + " of " + epicDeals + ")", epicDeals > 100 && epicWithCombo == epicDeals);
        var fuse = new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 1, otherSlot = -1, partA = DroneType.Hunter, partB = DroneType.Crit, to = 1 };
        var fr = DronePickDeck.Apply(fuse);
        Check("the evolution: the HUNTER becomes a DEADEYE (E1) in its own slot and the CRIT module stays in its socket: no new room",
              fr.ok && fr.slot == 1 && fr.otherSlot < 0 && DroneBuild.TypeOf(1) == DroneType.Deadeye && DroneBuild.ModuleLevelOn(1, DroneType.Crit) == DroneTypes.ComboPartLevel && DroneBuild.LevelOf(1) == 1 &&
              !DroneBuild.HasRoom && !DroneBuild.Owns(DroneType.Hunter) && DroneSquad.Mode(1) == DroneMode.Aimed && DroneSquad.CoreLevel(1) == DroneTypes.ComboPartLevel);
        DroneBuild.SetLevel(1, DroneTypes.EvoMaxLevel);
        var afterFusion = DronePickDeck.Deal(PickSource.LevelUp, Seeded(32));
        bool offersNew = true;
        foreach (var card in afterFusion) offersNew &= card.kind != PickKind.NewType || DroneTypes.IsModule(card.type);
        Check("... and with no freed berth the next pick offers no new drone", offersNew);
        DroneBuild.SetLevel(2, DroneTypes.MaxLevel);
        DroneBuild.SetLevel(0, DroneTypes.MaxLevel);
        Check("full again", DroneBuild.Full);
        int slots = DroneSquad.Slots;
        var rec = DronePickDeck.Apply(new PickCard { rarity = PickRarity.Rare, kind = PickKind.Recruit, slot = -1 });
        Check("RECRUIT: a new drone joins as an open Gunner (" + slots + " -> " + DroneSquad.Slots + "): room for one more type",
              rec.ok && DroneSquad.Slots == slots + 1 && rec.slot == slots && DroneBuild.IsOpen(rec.slot) && DroneSquad.IsActive(rec.slot) && DroneSquad.Mode(rec.slot) == DroneMode.Straight && DroneBuild.HasRoom);
        // to the run cap, everything maxed
        var fill = new[] { DroneType.MissilePod, DroneType.Sentry, DroneType.Lance, DroneType.Burn, DroneType.Corona, DroneType.TeslaCoil };
        int f = 0;
        DroneBuild.SetType(DroneBuild.OpenSlot(), fill[f++], DroneTypes.MaxLevel);
        while (DroneBuild.CanRecruit) { DroneBuild.Recruit(); DroneBuild.SetType(DroneBuild.OpenSlot(), fill[f++], DroneTypes.MaxLevel); }
        // every module at the max level and every socket full (with the five that no evolution needs, so nothing is left waiting to be made)
        var quiet = new[] { DroneType.Plating, DroneType.Afterburner, DroneType.PhaseCoil, DroneType.PauseCell, DroneType.Tractor };
        int q = 0;
        for (int s2 = 0; s2 < DroneSquad.Slots; s2++)
        {
            for (int k = 0; k < DroneBuild.Sockets; k++) if (DroneBuild.ModuleAt(s2, k) != DroneType.None) DroneBuild.SetModuleLevel(s2, DroneBuild.ModuleAt(s2, k), DroneTypes.MaxLevel);
            while (DroneBuild.HasFreeSocket(s2)) { DroneBuild.AddModule(s2, quiet[q++ % quiet.Length], DroneTypes.MaxLevel); }
        }
        Check("at the run cap (" + DroneSquad.RunCap + " drones), every drone typed and at L7, every socket full at L7: no Recruit, no room, ALL MAXED", DroneSquad.Slots == DroneSquad.RunCap && !DroneBuild.CanRecruit && DroneBuild.Full && DroneBuild.AllMaxed);
        var roll3 = Seeded(33);
        int dust = 0, other = 0, mastery = 0, legend = 0;
        for (int i = 0; i < 400; i++)
        {
            foreach (var card in DronePickDeck.Fill(new[] { PickRarity.Common, PickRarity.Rare, PickRarity.Epic }, roll3)) { if (card.kind == PickKind.Dust) dust++; else other++; }
            foreach (var card in DronePickDeck.Fill(new[] { PickRarity.Legendary }, roll3)) { legend++; if (card.kind == PickKind.Mastery && card.to == DroneTypes.MasteryLevel) mastery++; }
        }
        Check("ALL MAXED: Common, Rare and Epic cards pay star dust (" + dust + " cards); the Mastery is retired (" + mastery + " of " + legend + ")", dust == 1200 && other == 0 && mastery == 0);
        score.paysRealDust = false; score.tutorialCurrency = 0f;
        var paid = DronePickDeck.Apply(new PickCard { rarity = PickRarity.Epic, kind = PickKind.Dust, slot = -1, dust = 18f });
        Check("a dust card pays its star dust (18)", paid.ok && Mathf.Approximately(score.tutorialCurrency, 18f));
        int ms = DroneBuild.SlotOf(DroneType.Sentry);
        var m = DronePickDeck.Apply(new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Sentry, slot = ms, from = DroneTypes.MaxLevel, to = DroneTypes.MasteryLevel });
        Check("the Mastery is retired: a level past the max is held at the max", m.ok && DroneBuild.LevelOf(ms) == DroneTypes.MaxLevel);
        Check("a maxed module takes no more levels: its level-up card is refused", !DronePickDeck.Apply(new PickCard { kind = PickKind.LevelUp, type = DroneType.Plating, slot = -1, from = DroneTypes.MaxLevel, to = DroneTypes.MaxLevel + 1 }).ok);

        // a Legendary with nothing at L5: straight to L5
        On(2);
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.SetType(1, DroneType.Sweeper, 1); DroneBuild.SetType(0, DroneType.Hunter, 2);
        bool legOk = true;
        var legRoll = Seeded(34);
        for (int i = 0; i < 100; i++)
        {
            var leg = DronePickDeck.Fill(new[] { PickRarity.Legendary, PickRarity.Legendary }, legRoll);
            foreach (var lc in leg) legOk &= (lc.kind == PickKind.LevelUp && lc.to == lc.from + 1) || (lc.kind == PickKind.NewType && lc.to == 1) || lc.kind == PickKind.Recruit;
            legOk &= leg[0].type != leg[1].type || leg[0].kind == PickKind.Recruit;
        }
        Check("a Legendary roll is still one level: +1 on an item of the nearest rarity (or a new item at L1), never a jump or a Mastery", legOk);

        // limit break overcharge: every 3rd pick also lifts the lowest drone
        On(3);
        ShotAtoms.OverchargeEvery = 3;
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DronePickDeck.Apply(new PickCard { kind = PickKind.NewType, type = DroneType.Twin, slot = 1, to = 1 });
        DronePickDeck.Apply(new PickCard { kind = PickKind.NewType, type = DroneType.Arc, slot = 2, to = 2 });
        var third = DronePickDeck.Apply(new PickCard { kind = PickKind.LevelUp, type = DroneType.Arc, slot = 2, from = 2, to = 3 });
        Check("LIMIT BREAK overcharge: the 3rd pick also gives +1 level to the lowest module (Twin 1 -> 2)", third.overcharged && third.bonusSlot == 1 && third.bonusType == DroneType.Twin && DroneBuild.ModuleLevelOn(1, DroneType.Twin) == 2 && DroneBuild.ModuleLevelOn(2, DroneType.Arc) == 3);
        ShotAtoms.OverchargeEvery = 0;
    }

    // ---- 6b. the build reaches the guns -------------------------------------------------------------------------------------

    static void WriteThrough()
    {
        ShotFeelTest.FreshScene();
        On(3);
        for (int k = 0; k < 3; k++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.SetType(0, DroneType.Gunner, 1); DroneBuild.SetType(1, DroneType.Hunter, 1);
        DroneBuild.AddModule(1, DroneType.Twin, 3);
        Check("a HUNTER with a TWIN L3 module: its own TWIN atom at 3, no other atom, still an aimed gun; the other drones carry none", ShotAtoms.Level(1, ShotAtom.Twin) == 3 && ShotAtoms.Level(1, ShotAtom.Pierce) == 0 && ShotAtoms.Level(1, ShotAtom.Arc) == 0 &&
              DroneSquad.Mode(1) == DroneMode.Aimed && DroneSquad.CoreLevel(1) == 1 && DroneSquad.IsActive(1) && ShotAtoms.Level(0, ShotAtom.Twin) == 0 && ShotAtoms.Level(2, ShotAtom.Twin) == 0);
        DroneBuild.SetType(2, DroneType.Sweeper, 2);
        Check("a SWEEPER L2: the SWEEP mode at core level 2 (+25% fire rate)", DroneSquad.Mode(2) == DroneMode.Alternating && DroneSquad.CoreLevel(2) == 2 && Mathf.Approximately(DroneSquad.RateBonus(2), DroneSquad.RunRateStep));
        DroneBuild.AddModule(0, DroneType.Rapid, 2);
        Check("a RAPID L2 module speeds the whole squad (the shared RAPID level 2)", ShotAtoms.Level(ShotAtom.Rapid) == 2 && Mathf.Approximately(ShotAtoms.RapidBonus(), ShotAtomTuning.RapidBonus[2]));
        DroneBuild.SetLevel(2, DroneTypes.MaxLevel);
        Check("SWEEPER to L5: core level 5 (+100%)", DroneSquad.CoreLevel(2) == DroneTypes.MaxLevel && Mathf.Approximately(DroneSquad.RateBonus(2), 1f));
        bool lost;
        DroneSquad.KnockOut(2, out lost);
        bool outNow = !DroneSquad.IsActive(2) && DroneSquad.IsKnockedOut(2);
        bool keepsPlace = !DroneBuild.IsOpen(2) && DroneBuild.Full;
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds + .1f);
        Check("a knocked-out drone sits out its timer and comes back with its type and level (never a level lost); its place is not 'room'",
              lost && outNow && keepsPlace && DroneSquad.IsActive(2) && DroneSquad.Mode(2) == DroneMode.Alternating && DroneSquad.CoreLevel(2) == DroneTypes.MaxLevel && DroneBuild.LevelOf(2) == DroneTypes.MaxLevel);

        On(3);
        for (int k = 0; k < 3; k++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.AddModule(1, DroneType.BigShot, DroneTypes.MaxLevel); DroneBuild.AddModule(2, DroneType.Crit, DroneTypes.MaxLevel); DroneBuild.AddModule(0, DroneType.Overclock, 1);
        Check("BIG SHOT L5 doubles its drone's SIZE only (no damage: that is AMPLIFIER now); CRIT L5 is 30% on its drone only", Mathf.Approximately(DroneBuild.SizeScale(1), 2f) && DroneBuild.DamageScale(1) == 1f && DroneBuild.SizeScale(2) == 1f && DroneBuild.DamageScale(0) == 1f &&
              Mathf.Approximately(DroneBuild.CritChance(2), .30f) && DroneBuild.CritChance(1) == 0f);
        DroneBuild.SetHeldForTests(0f);
        float cold = DroneBuild.FireRate, coolCold = FloatieTuning.Cooldown(1, 0, false);
        DroneBuild.SetHeldForTests(DroneTypes.OverclockRampSeconds * .5f);
        float half = DroneBuild.FireRate;
        DroneBuild.SetHeldForTests(60f);
        float hot = DroneBuild.FireRate, coolHot = FloatieTuning.Cooldown(1, 0, false);
        DroneBuild.TickHold(0f, true);
        Check("OVERCLOCK L1: x1 on a pause, ramping to x1.5 while the finger holds (" + cold + " / " + half + " / " + hot + "); the guns' cooldown follows; a pause resets it",
              Mathf.Approximately(cold, 1f) && Mathf.Approximately(half, 1.25f) && Mathf.Approximately(hot, 1.5f) && Mathf.Approximately(coolHot, coolCold / 1.5f) && Mathf.Approximately(DroneBuild.FireRate, 1f));
        // the guns: a BIG SHOT bullet carries the damage, a CRIT drone's crit over many volleys
        var rig = ShotFeelTest.MakeShip(1, 0, 3, false);
        rig.battery.Refresh();
        Random.InitState(5);
        FloatieBattery.Crits = 0;
        float bigDamage = 0f, bigHeavy = 0f;
        int critShots = 0;
        for (int i = 0; i < 400; i++)
        {
            FloatieBullets.ReleaseAll();
            if (rig.battery.Fire(1)) foreach (var bl in FloatieBullets.All) if (bl.Active && bl.Source == 1) { bigDamage = bl.Applied.damage; bigHeavy = bl.Applied.heavy; }
            FloatieBullets.ReleaseAll();
            if (rig.battery.Fire(2)) critShots++;
        }
        float critRate = critShots > 0 ? FloatieBattery.Crits / (float)critShots : 0f;
        Check("fired: the BIG SHOT drone's bullet is x2 in SIZE (" + bigHeavy + ") with no extra damage (" + bigDamage + "), the CRIT drone crits " + (critRate * 100f).ToString("0") + "% of " + critShots + " shots (30%)",
              Mathf.Approximately(bigDamage, 1f) && Mathf.Approximately(bigHeavy, 2f) && critShots == 400 && Mathf.Abs(critRate - .30f) < .07f);
        ShotFeelTest.Teardown(rig);
        DroneBuild.SetModuleLevel(0, DroneType.Overclock, 3);
        Check("perks read their module's level: SIPHON and LUCKY STAR are 0 without their module", DroneBuild.SiphonBonus == 0f && DroneBuild.LuckyChance == 0f);
        On(2);
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DroneBuild.AddModule(1, DroneType.Siphon, 4); DroneBuild.AddModule(0, DroneType.LuckyStar, DroneTypes.MaxLevel);
        Check("SIPHON L4 (the old L3) +55% drone-kill dust, LUCKY STAR L7 (the old L5) 42% of 1s as 3s (Lucky Star no longer touches how often anything drops)",
              Mathf.Approximately(DroneBuild.SiphonBonus, .55f) && Mathf.Approximately(DroneBuild.LuckyChance, .42f));
        // enemies get tougher with the squad: the build feeds PlayerPower (hearts) and ShotAtoms.PowerLevel (spawn pressure)
        On(3);
        HeartTierRun.BeginRun();
        float overrideWas = PlayerPower.Override;
        PlayerPower.Override = -1f;
        for (int k = 0; k < 3; k++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        float p0 = PlayerPower.Levels; int c0 = ShotAtoms.PowerLevel;
        DroneBuild.AddModule(1, DroneType.BigShot, DroneTypes.MaxLevel);
        float p1 = PlayerPower.Levels; int c1 = ShotAtoms.PowerLevel;
        DroneBuild.AddModule(2, DroneType.Siphon, 4);
        float p2 = PlayerPower.Levels;
        DroneBuild.SetType(0, DroneType.Hunter, DroneTypes.MaxLevel);
        float p3 = PlayerPower.Levels; int c3 = ShotAtoms.PowerLevel;
        DroneBuild.SetLevel(0, DroneTypes.MasteryLevel);
        float p4 = PlayerPower.Levels;
        PlayerPower.Override = overrideWas;
        HeartTierRun.Live = false;
        Debug.Log("[DUSTLEVEL] POWER fresh " + p0.ToString("0.000") + " / creep " + c0 + "; + BIG SHOT L5 drone " + p1.ToString("0.000") + " / " + c1 + "; + SIPHON L4 drone " + p2.ToString("0.000") +
                  "; + HUNTER L5 " + p3.ToString("0.000") + " / " + c3 + "; HUNTER Mastery " + p4.ToString("0.000"));
        Check("a BIG SHOT L7 module raises PlayerPower by its 7 atom levels (it is no drone: no drone weight, no core), and the spawn pressure too",
              Mathf.Abs(p1 - p0 - DroneTypes.MaxLevel * HeartTierTuning.WAtom) < 1e-4f && c1 > c0);
        Check("a perk module counts half its levels (SIPHON L4 = 2 atom levels)", Mathf.Abs(p2 - p1 - 2f * HeartTierTuning.WAtom) < 1e-4f);
        Check("a form's levels are core levels, a fifth and a Mastery included (HUNTER L5, then L6)", Mathf.Abs(p3 - p2 - (DroneTypes.MaxLevel - 1) * HeartTierTuning.WCore) < 1e-4f && Mathf.Abs(p4 - p3) < 1e-4f && c3 > c1);   // (the Mastery is retired: a level past L7 is held)
        Check("fusions count the part they hide plus " + DroneBuild.FusionPowerBonus, DroneBuild.FusionPowerBonus == 2 && DroneBuild.PerkPowerShare == .5f);

        bool everyLine = true;
        foreach (var t in DroneTypes.Pool) for (int l = 1; l <= 6; l++) everyLine &= DroneTypes.Line(t, l).Length > 0 && DroneTypes.Icon(t) != null;
        foreach (var c in DroneTypes.Combos) everyLine &= DroneTypes.Line(c.type, 5).Length > 0 && DroneTypes.Icon(c.type) != null;
        Check("every type has an icon and a line for each level (" + DroneTypes.Pool.Length + " types + " + DroneTypes.Combos.Length + " fusions)", everyLine && DroneTypes.Pool.Length == 37);
    }

    // ---- 7. the pick's flow ----------------------------------------------------------------------------------------------

    static void Flow()
    {
        ShotFeelTest.FreshScene();
        On(3);
        DroneSquad.CollectCore(DroneMode.Straight);
        score.pauseCounter = 2;
        DronePicks.Roll = Seeded(41);
        Check("nothing queued: the world is not held", !DronePicks.HoldsWorld && !DronePicks.FreePress && !DronePicks.OpenNext());
        RunLevel.AddXp(RunLevel.Need(1));
        bool opened = DronePicks.OpenNext();
        Check("a level-up's pick opens: three cards, the world held, any press free (no pause is spent on it)",
              opened && DronePicks.IsOpen && DronePicks.Cards.Length == 3 && DronePicks.HoldsWorld && DronePicks.FreePress && DronePicks.PendingCount == 0);
        Check("only one pick at a time", !DronePicks.OpenNext());
        // REROLL: one pause AND star dust THIS RUN collected; the dust cost doubles with every reroll of the run, no ceiling
        Check("the reroll's dust cost is 15, 30, 60, 120, 240, 480, 960 ... doubling with no ceiling (" + DronePicks.RerollCostFor(12) + " for the 13th); only an int overflow is guarded (" + DronePicks.RerollCostFor(500) + ")",
              DronePicks.RerollCostFor(0) == 15 && DronePicks.RerollCostFor(1) == 30 && DronePicks.RerollCostFor(2) == 60 && DronePicks.RerollCostFor(3) == 120 &&
              DronePicks.RerollCostFor(4) == 240 && DronePicks.RerollCostFor(5) == 480 && DronePicks.RerollCostFor(6) == 960 && DronePicks.RerollCostFor(12) == 15 * 4096 &&
              DronePicks.RerollCostFor(20) > DronePicks.RerollCostFor(19) && DronePicks.RerollCostFor(500) > 0 && DronePicks.RerollCostFor(500) >= DronePicks.RerollCostFor(26) &&
              DronePicks.RerollBaseCost == 15 && DronePicks.RerollCostGrowth == 2 && DronePicks.RerollPauseCost == 1);
        var rar = (PickRarity[])DronePicks.Rarities.Clone();
        score.pauseCounter = 2;
        score.paysRealDust = false; score.tutorialCurrency = 10f;
        bool poor = DronePicks.RerollHasPause && !DronePicks.RerollHasDust && !DronePicks.CanReroll && !DronePicks.Reroll();
        Check("2 pauses but only 10 dust collected: the first reroll (15) is refused -- no dust taken, and NO PAUSE taken either", poor && Mathf.Approximately(score.tutorialCurrency, 10f) && score.pauseCounter == 2 && DronePicks.Rerolls == 0);
        score.tutorialCurrency = 50f;
        bool rerolled = DronePicks.CanReroll && DronePicks.Reroll();
        Check("with 50 collected: REROLL takes ONE PAUSE (2 -> " + score.pauseCounter + ") AND 15 of the run's dust (50 -> " + score.tutorialCurrency + "), and deals the same three rarities again",
              rerolled && Mathf.Approximately(score.tutorialCurrency, 35f) && score.pauseCounter == 1 && DronePicks.Rerolls == 1 && Mathf.Approximately(DronePicks.RerollDustSpent, 15f) && DronePicks.RerollPausesSpent == 1 &&
              DronePicks.Cards[0].rarity == rar[0] && DronePicks.Cards[1].rarity == rar[1] && DronePicks.Cards[2].rarity == rar[2]);
        bool second = DronePicks.RerollCost == 30 && DronePicks.Reroll();
        Check("the second costs 30 and the LAST pause (1 -> " + score.pauseCounter + ", 35 -> " + score.tutorialCurrency + "): the last pause may be spent, as on a resume",
              second && Mathf.Approximately(score.tutorialCurrency, 5f) && score.pauseCounter == 0 && DronePicks.Rerolls == 2);
        score.tutorialCurrency = 1000f;
        bool noPause = !DronePicks.RerollHasPause && DronePicks.RerollHasDust && !DronePicks.CanReroll && !DronePicks.Reroll();
        Check("0 pauses: blocked however much dust the run has (1000) -- nothing taken", noPause && Mathf.Approximately(score.tutorialCurrency, 1000f) && score.pauseCounter == 0 && DronePicks.Rerolls == 2);
        score.pauseCounter = 3; score.tutorialCurrency = 5f;
        Check("pauses back but the third (60) is more than the 5 collected: blocked, never below zero, the pauses untouched",
              DronePicks.RerollCost == 60 && !DronePicks.CanReroll && !DronePicks.Reroll() && Mathf.Approximately(score.tutorialCurrency, 5f) && score.pauseCounter == 3);
        string scoreSrc = File.ReadAllText("Assets/Scripts/Core/score.cs");
        Check("the pause goes through the pause's own bookkeeping (the HUD's counter, the out-of-pauses flash, the pause achievements, the refund meter)",
              scoreSrc.Contains("public static bool SpendPauseForPick()") && scoreSrc.Contains("OutOfPausesFlash.OnPauseSpent(before, pauseCounter);\n        AchievementTracker.OnPauseSpent();\n        PowerUpRefund.OnPauseSpent();\n        return true;"));
        score.pauseCounter = 0;
        score.tutorialCurrency = 100f;
        // a real run: only what the run earned moves; the saved wallet and anything granted (a purchase, a claim) do not
        {
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
            int run = StarDustLedger.BeginRun(true);
            score.paysRealDust = true; score.totalCurrency = 1000f;
            score.AwardStarDust(40f);
            StarDustLedger.Grant(500f);   // bought mid-run
            float earnedBefore = StarDustLedger.Earned;
            bool paid = score.SpendRunDust(25f);
            bool tooMuch = score.SpendRunDust(9999f);
            float left = StarDustLedger.Earned;
            float took = StarDustLedger.SpendEarned(9999f);
            StarDustLedger.Commit(run);
            Check("a real run: 25 comes off the run's take-home (" + earnedBefore + " -> " + left + "), a cost over it is refused, and draining it stops at zero; the saved wallet and the 500 bought mid-run are untouched (saved " +
                  StarDustLedger.Saved + ")",
                  paid && !tooMuch && Mathf.Approximately(earnedBefore, 40f) && Mathf.Approximately(left, 15f) && Mathf.Approximately(took, 15f) && StarDustLedger.Earned == 0f &&
                  Mathf.Approximately(StarDustLedger.Saved, 1500f));
            StarDustLedger.EndRun(run);
            score.paysRealDust = false; score.tutorialCurrency = 100f; score.totalCurrency = 0f;
        }
        int ban = -1;
        for (int i = 0; i < 3; i++) if (DronePicks.Cards[i].Banishable) ban = i;
        var gone = ban >= 0 ? DronePicks.Cards[ban].type : DroneType.None;
        bool banished = ban >= 0 && DronePicks.Banish(ban);
        bool neverAgain = true;
        var roll = Seeded(42);
        for (int i = 0; i < 300; i++) foreach (var c in DronePickDeck.Deal(PickSource.LevelUp, roll)) neverAgain &= c.type != gone || c.kind == PickKind.Dust;
        Check("BANISH: the card's type (" + DroneTypes.Name(gone) + ") is out for the run, the card is dealt again, " + DroneBuild.BanishesLeft + " banishes left",
              banished && DroneBuild.IsBanished(gone) && DroneBuild.BanishesLeft == DroneBuild.BanishesPerRun - 1 && DronePicks.Cards[ban].type != gone && neverAgain);
        DronePicks.TickFinger(false);
        DronePicks.TickFinger(true);    // the tap on a card
        bool onCard = DronePicks.PressOnCard;
        var taken = DronePicks.Cards[0];
        score.pauseCounter = 2;
        var result = DronePicks.Choose(0);
        DronePicks.TickFinger(false);   // lifts
        Check("a pick or a chest opening is not a pause: the PAUSED slam and icon stay off while it holds the world",
              File.ReadAllText("Assets/Scripts/UI/moveStarsBackground.cs").Contains("if (DronePicks.HoldsWorld) show = false;"));
        Check("a tap takes ONE card: it is applied, the pick closes, the world is the pilot's again", onCard && result.ok && !DronePicks.IsOpen && !DronePicks.HoldsWorld && DronePicks.Taken == 1 && DroneBuild.Picks == 1 &&
              DronePicks.LastTaken.type == taken.type);
        score.pauseCounter = 2;
        bool freeWaiting = DronePicks.FreePress && !DronePicks.PressOnCard;
        bool safeBefore = PlayerInvuln.Active;
        DronePicks.TickFinger(true);    // the press that flies on
        Check("the press that flies on opens the level-up window (0.25 s, the burst's), the pick itself and the wait before it do not",
              !safeBefore && PlayerInvuln.Active && Mathf.Approximately(PlayerInvuln.LevelUpSafeRemaining, PlayerInvuln.LevelUpSafeSeconds));
        PlayerInvuln.Reset();
        bool freeHeld = DronePicks.FreePress && !DronePicks.PressOnCard;
        DronePicks.TickFinger(false);
        Check("the press that flies on after the pick is free too, then presses cost a pause again", freeWaiting && freeHeld && !DronePicks.FreePress);

        // the vault: 1 / 3 / 5 picks, on the Boss odds
        int n1 = 0, n3 = 0, n5 = 0;
        var vr = Seeded(43);
        for (int i = 0; i < 100000; i++) { int n = DronePickDeck.RollVaultPicks(vr()); if (n == 2) n1++; else if (n == 4) n3++; else if (n == 5) n5++; }
        Check("a vault holds 2, 4 or 5 picks: " + (n1 / 1000f).ToString("0.0") + " / " + (n3 / 1000f).ToString("0.0") + " / " + (n5 / 1000f).ToString("0.0") + "% (70 / 25 / 5)",
              n1 + n3 + n5 == 100000 && Mathf.Abs(n1 / 1000f - 70f) < 1f && Mathf.Abs(n3 / 1000f - 25f) < 1f && Mathf.Abs(n5 / 1000f - 5f) < .5f);
        int queued = DronePicks.QueueVault(.8f);
        bool allBoss = true;
        int seq = 0;
        while (DronePicks.OpenNext())
        {
            seq++;
            allBoss &= DronePicks.Source == PickSource.BossVault && DronePicks.VaultIndex == seq && DronePicks.VaultOf == 4;
            DronePicks.Choose(seq % 3);
        }
        Check("a 4-pick vault opens four picks one after another", queued == 4 && seq == 4 && allBoss);
        Check("the cards use the catch line's notation and the palette's rarity colours",
              DronePickDeck.LevelLine(new PickCard { kind = PickKind.LevelUp, from = 2, to = 4 }) == "LV 2" + DroneUpgradeView.Arrow + "4" &&
              DronePickDeck.LevelLine(new PickCard { kind = PickKind.NewType, to = 2 }) == "NEW" + DroneUpgradeView.Dot + "LV 2" &&
              DronePickDeck.Meta(new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Crit, slot = 1 }) == "RARE" + DroneUpgradeView.Dot + "SHOT" + DroneUpgradeView.Dot + "ON DRONE 2" &&
              DronePickDeck.Meta(new PickCard { rarity = PickRarity.Rare, kind = PickKind.LevelUp, type = DroneType.Hunter, slot = 1 }) == "RARE" + DroneUpgradeView.Dot + "DRONE" + DroneUpgradeView.Dot + "DRONE 2" &&
              DronePickDeck.Meta(new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Crit, slot = -1 }) == "RARE" + DroneUpgradeView.Dot + "SHOT" + DroneUpgradeView.Dot + "RANDOM DRONE" &&
              DronePickDeck.RarityColour(PickRarity.Common) == TagPalette.Neutral && DronePickDeck.RarityColour(PickRarity.Rare) == TagPalette.Info &&
              DronePickDeck.RarityColour(PickRarity.Epic) == AkiraPalette.VioletHi && DronePickDeck.RarityColour(PickRarity.Legendary) == TagPalette.Reward);
        Check("the REROLL button's note: where the cost comes from, or why it is greyed out",
              DronePickView.RerollNote(3, 15, 212.7f) == "1 PAUSE (3 LEFT) + 15 OF THIS RUN'S 212 STAR DUST" && DronePickView.RerollNote(2, 30, 12f) == "NOT ENOUGH STAR DUST THIS RUN: 12 OF 30" &&
              DronePickView.RerollNote(0, 15, 999f) == "NO PAUSES LEFT TO REROLL");
        Check("heading words", DronePickView.HeadFor(PickSource.LevelUp, 0, 0, 4) == "LEVEL 4" && DronePickView.HeadFor(PickSource.EliteChest, 0, 0, 4) == "ELITE CHEST" &&
              DronePickView.HeadFor(PickSource.BossVault, 2, 3, 4) == "BOSS VAULT  2 / 3");
        DronePicks.Roll = null;
    }

    // ---- 7a. level-ups never interrupt the first flight's teaching -----------------------------------------------------------

    static FirstTimeHintsRunner Hints(System.Func<float> now)
    {
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        runner.Now = now;
        runner.WorldRunning = () => true;
        runner.Scripted = () => false;
        runner.Covered = () => false;
        runner.Paused = () => false;
        return runner;
    }

    // Lets a chip that is up run out (its reading time, then the gap after it).
    static void RunOut(FirstTimeHintsRunner runner, ref float clock)
    {
        for (int i = 0; i < 400 && (runner.Showing || runner.Queued > 0); i++) { clock += .1f; runner.Tick(clock, true, Vector2.zero); }
        clock += FirstTimeHints.GapSeconds + .1f;
        runner.Tick(clock, true, Vector2.zero);
    }

    static void Onboarding()
    {
        ShotFeelTest.FreshScene();
        float clock = 100f;
        // ---- a fresh save: the first real run after the cold open ----
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        On(3);
        score.RunHasStarted = true;
        score.paysRealDust = false;
        FirstFlightRamp.Reset();
        FirstFlightRamp.Arm();
        FirstFlightRamp.BeginRun(true);
        float rampSeconds = 20f;
        FirstFlightRamp.SecondsOverride = () => rampSeconds;
        var runner = Hints(() => clock);
        runner.Tick(clock, true, Vector2.zero);
        Check("a fresh save's first run is the eased one (FirstFlightRamp), and the level-up hint is owed", FirstFlightRamp.Active && FirstFlightRamp.Easing && DronePicks.IntroDue && FirstTimeHints.Applies(HintId.LevelUp));
        float flight = 500f;
        DronePicks.ClockOverride = () => flight;
        // dust counts for less while the first flight is eased
        for (int i = 0; i < 10; i++) RunLevel.OnDustCaught(DustSize.Small);
        Check("in the eased stretch dust counts " + RunLevel.FirstFlightXpShare + " of its experience: ten 1s are 3, not 10 (the fraction carries, the bar still creeps)", RunLevel.FirstFlightSlow && RunLevel.Xp == 3 && RunLevel.Level == 1);
        for (int i = 0; i < 90; i++) RunLevel.OnDustCaught(DustSize.Small);
        bool oneUp = RunLevel.Level == 2 && RunLevel.LevelUps == 1 && RunLevel.Xp == 20 && DronePicks.PendingCount == 1;
        for (int i = 0; i < 400; i++) RunLevel.OnDustCaught(i % 9 == 0 ? DustSize.Large : DustSize.Small);
        Check("a hundred 1s (30 experience) is ONE level-up; however much more is caught in the ramp, no second one is earned: the bar waits a point short of full (" + RunLevel.Xp + " / " + RunLevel.Need(2) + ")",
              oneUp && RunLevel.Level == 2 && RunLevel.LevelUps == RunLevel.FirstFlightLevelUps && RunLevel.Xp == RunLevel.Need(2) - 1 && DronePicks.PendingCount == 1);
        bool opened = false;
        for (int i = 0; i < 50; i++) { clock += .1f; flight += .1f; runner.Tick(clock, true, Vector2.zero); opened |= DronePicks.TryOpen(); }
        Check("20 s into it: the bar fills (level " + RunLevel.Level + ") but NO pick opens and nothing holds the world -- the one pick is banked",
              !opened && !DronePicks.IsOpen && !DronePicks.HoldsWorld && !DronePicks.FreePress && DronePicks.PendingCount == 1 && DronePicks.HeldForOnboarding && !runner.Showing);
        // a first-time hint comes up inside the ramp: still nothing
        runner.Fire(HintId.MineLaser);   // (a live first-time hint; star dust's was retired in the tutorial trim)
        Check("... a first-time hint chip is up (the rail mine's): still banked", runner.Showing && !DronePicks.TryOpen() && DronePicks.PendingCount == 1);
        RunOut(runner, ref clock);
        // the ramp is over
        rampSeconds = FirstFlightRamp.RampSeconds + 1f;
        Check("the eased stretch is over (" + FirstFlightRamp.RampSeconds + " s) and no chip is up: the onboarding no longer holds the pick; dust is back to its full experience",
              !FirstFlightRamp.Easing && FirstFlightRamp.Active && !runner.Showing && !DronePicks.HeldForOnboarding && !RunLevel.FirstFlightSlow);
        bool openedAtOnce = DronePicks.TryOpen();
        Check("the first pick ever is introduced: the one-time chip \"" + FirstTimeHints.Plain(FirstTimeHints.Def(HintId.LevelUp).line) + "\" shows first, in the standard hint chip, and the pick waits for it",
              !openedAtOnce && runner.Showing && runner.Shown == HintId.LevelUp && FirstTimeHints.Seen(HintId.LevelUp) && !DronePicks.IsOpen && DronePicks.PendingCount == 1 &&
              FirstTimeHints.Def(HintId.LevelUp).selfPause == 0f && FirstTimeHints.Plain(FirstTimeHints.Def(HintId.LevelUp).line) == "Level up! Pick one upgrade");
        RunOut(runner, ref clock);
        bool first = DronePicks.TryOpen();
        bool firstOk = first && DronePicks.IsOpen && DronePicks.Source == PickSource.LevelUp && DronePicks.PendingCount == 0;
        DronePicks.Choose(0);
        Check("then the banked pick opens: one pick, not a row of them", firstOk && DroneBuild.Picks == 1);
        // the rest of the first run: never two pick screens in a row
        RunLevel.AddXp(RunLevel.Need(2) + RunLevel.Need(3) + RunLevel.Need(4));
        int waiting = DronePicks.PendingCount;
        bool backToBack = DronePicks.TryOpen();
        flight += DronePicks.FirstRunPickGap - .5f;
        bool early = DronePicks.TryOpen();
        var opensAt = new List<float>();
        float closedAt = flight - (DronePicks.FirstRunPickGap - .5f);
        float smallestGap = float.MaxValue;
        for (int i = 0; i < 4000 && DronePicks.PendingCount > 0; i++)
        {
            flight += .1f;
            if (!DronePicks.TryOpen()) continue;
            smallestGap = Mathf.Min(smallestGap, flight - closedAt);
            opensAt.Add(flight);
            DronePicks.Choose(0);
            closedAt = flight;
            if (DronePicks.TryOpen()) smallestGap = 0f;   // (the very next frame: never)
        }
        Check("the rest of the FIRST run: " + waiting + " picks waiting (three level-ups) open one at a time, never back to back -- the smallest gap between two is " + smallestGap.ToString("0.0") +
              " s of flight (at least " + DronePicks.FirstRunPickGap + "), and none is lost",
              waiting == 3 && !backToBack && !early && opensAt.Count == 3 && smallestGap >= DronePicks.FirstRunPickGap - .01f && DronePicks.PendingCount == 0);
        // ... but a box's reward never waits for that gap, and goes ahead of a banked level-up
        RunLevel.AddXp(RunLevel.Need(RunLevel.Level));
        DronePicks.QueueVault(.8f);
        int banked = DronePicks.PendingCount;
        bool boxNow = DronePicks.TryOpen();
        Check("a vault's reward opens at once inside the first run's gap, ahead of the banked level-up (" + DronePicks.Source + ")",
              boxNow && DronePicks.IsOpen && DronePicks.Source == PickSource.BossVault && DronePicks.PendingCount == banked - 1);
        for (int i = 0; i < 4000 && DronePicks.PendingCount > 0; i++)
        {
            flight += .1f;
            if (DronePicks.IsOpen) DronePicks.Choose(0);
            else DronePicks.TryOpen();
        }
        if (DronePicks.IsOpen) DronePicks.Choose(0);
        FirstFlightRamp.Reset();

        // ---- a later run: a pick never stacks on a hint chip ----
        On(3);
        score.RunHasStarted = true;
        Check("a later run is not eased, and the level-up hint is not owed again", !FirstFlightRamp.Active && !FirstFlightRamp.Easing && !DronePicks.IntroDue);
        runner = Hints(() => clock);
        runner.Tick(clock, true, Vector2.zero);
        runner.SeenForTests(HintId.Elite, false);
        runner.Fire(HintId.Elite);
        RunLevel.AddXp(RunLevel.Need(1));
        bool whileChip = DronePicks.TryOpen();
        Check("a hint chip is on screen when the level-up lands: no pick opens over it", runner.Showing && !whileChip && !DronePicks.IsOpen && DronePicks.PendingCount == 1 && DronePicks.HeldForOnboarding);
        RunOut(runner, ref clock);
        Check("... the chip gone, the pick opens", DronePicks.TryOpen() && DronePicks.IsOpen);
        DronePicks.Choose(0);

        // ---- an ordinary run, every hint seen: unchanged ----
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        Object.DestroyImmediate(runner.gameObject);
        FirstTimeHints.Runner = null;
        On(3);
        score.RunHasStarted = true;
        RunLevel.AddXp(RunLevel.Need(1));
        Check("an ordinary run (no tutorial, every hint seen): the pick opens on the first frame after the level-up, as before", !DronePicks.HeldForOnboarding && !DronePicks.IntroDue && DronePicks.TryOpen() && DronePicks.IsOpen);
        DronePicks.Choose(0);
        // ... at the normal pace, and with no spacing
        On(3);
        score.RunHasStarted = true;
        for (int i = 0; i < 10; i++) RunLevel.OnDustCaught(DustSize.Small);
        bool fullPace = !RunLevel.FirstFlightSlow && RunLevel.Level == 2 && RunLevel.Xp == 0;
        RunLevel.AddXp(RunLevel.Need(2) + RunLevel.Need(3));
        bool a1 = DronePicks.TryOpen(); DronePicks.Choose(0);
        bool a2 = DronePicks.TryOpen(); DronePicks.Choose(0);
        bool a3 = DronePicks.TryOpen(); DronePicks.Choose(0);
        Check("a second run levels at the normal pace (ten 1s are level 2) and its picks open as before, one straight after another when several are due",
              fullPace && a1 && a2 && a3 && !DronePicks.FirstRunGapHolds && RunLevel.Level == 4 && DronePicks.PendingCount == 0);
        startMenu.youAreInTutorial = true;
        int queuedBefore = DronePicks.PendingCount;
        DronePicks.Queue(PickSource.LevelUp);
        Check("a flagged practice run: nothing levels or queues at all (RunLevel.Active is false)", !RunLevel.Active && DronePicks.PendingCount == queuedBefore && !DronePicks.TryOpen());
        startMenu.youAreInTutorial = false;
        RunLevel.ForceForTests = false;
        Check("flag off: the level-up hint is nobody's (it counts as seen, so it never fires and never keeps the hint runner alive)", !FirstTimeHints.Applies(HintId.LevelUp));
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        score.RunHasStarted = false;
        DronePicks.ClockOverride = null;
    }

    // ---- 7b. the live catch: the ship's own collision handler -------------------------------------------------------------------

    static GameObject Star(string name)
    {
        var go = new GameObject(name + "(Clone)", typeof(CircleCollider2D));
        go.tag = "pickUp";
        return go;
    }

    static void LiveCatch()
    {
        float[] got = new float[2];
        int[] xp = new int[2];
        for (int pass = 0; pass < 2; pass++)
        {
            ShotFeelTest.FreshScene();
            if (pass == 1) On(3);
            else { RunLevel.ForceForTests = false; ShotAtoms.BeginRun(3); }
            score.paysRealDust = false; score.tutorialCurrency = 0f;
            var rig = ShotAtomsTest.SpawnShip();
            foreach (string n in new[] { "smStar1", PickupArt.MediumStar, "LargeStar1" })
            {
                rig.trigger(Star(n).GetComponent<Collider2D>());
                if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
            }
            got[pass] = score.tutorialCurrency; xp[pass] = RunLevel.TotalXp;
            if (pass == 1)
            {
                Check("on: catching a 1, a 3 and a 5 pays the wallet " + DustDropTuning.WalletShare + " of what those pickups pay (0.5 + 0.75 + 1 -> " + got[1] + ") and the level 9 experience (9 of the 10 the first level needs)",
                      Mathf.Abs(got[1] - 2.25f * DustDropTuning.WalletShare) < 1e-4f && xp[1] == 9 && RunLevel.Level == 1 && RunLevel.Xp == 9 && DronePicks.PendingCount == 0);
                rig.trigger(Star("smStar1").GetComponent<Collider2D>());
                if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
                Check("... one more 1 fills the bar: level 2, one pick queued", RunLevel.Level == 2 && RunLevel.Xp == 0 && DronePicks.PendingCount == 1);
                // FRACTIONS: four 0.25s are exactly a 1, to the level and to the wallet
                {
                    // (the wallet read from zero each time, so the two payments are compared bit for bit)
                    int q0 = RunLevel.TotalQuarters;
                    score.tutorialCurrency = 0f;
                    rig.trigger(Star("smStar1").GetComponent<Collider2D>());
                    float oneWallet = score.tutorialCurrency;
                    int oneQuarters = RunLevel.TotalQuarters - q0;
                    q0 = RunLevel.TotalQuarters; score.tutorialCurrency = 0f;
                    float afterThree = -1f;
                    for (int i = 0; i < 4; i++)
                    {
                        var bitGo = DustBitPickup.Build(1, Vector3.one, null);
                        rig.trigger(bitGo.GetComponent<Collider2D>());
                        if (i == 2) afterThree = score.tutorialCurrency;
                    }
                    Check("four 0.25s are EXACTLY a 1: " + (RunLevel.TotalQuarters - q0) + " quarters to the level (a 1 is " + oneQuarters + "), and the wallet is paid exactly what one caught 1 pays (" +
                          score.tutorialCurrency.ToString("R") + " = " + oneWallet.ToString("R") + "), on the fourth piece (nothing before it: " + afterThree + ")",
                          RunLevel.TotalQuarters - q0 == 4 && oneQuarters == 4 && score.tutorialCurrency == oneWallet && Mathf.Approximately(oneWallet, .5f * DustDropTuning.WalletShare) && afterThree == 0f && DustDrops.BankedQuarters == 0);
                    // a 0.5 and a 0.75: five quarters, one whole 1 paid, one quarter left in the bank for the run's end
                    score.tutorialCurrency = 0f; q0 = RunLevel.TotalQuarters;
                    rig.trigger(DustBitPickup.Build(2, Vector3.one, null).GetComponent<Collider2D>());
                    rig.trigger(DustBitPickup.Build(3, Vector3.one, null).GetComponent<Collider2D>());
                    bool five = RunLevel.TotalQuarters - q0 == 5 && score.tutorialCurrency == oneWallet && DustDrops.BankedQuarters == 1;
                    float owed = DustDrops.TakeBankedWallet();
                    Check("a 0.5 and a 0.75 are five quarters: a whole 1 is paid and the odd quarter waits in the bank; the run's end pays it as a quarter of a 1 (" + owed + ")",
                          five && Mathf.Approximately(owed, oneWallet / 4f) && DustDrops.BankedQuarters == 0 && DustDrops.TakeBankedWallet() == 0f);
                    // 1,000 mixed fractions: the level's count is exact, whatever the order
                    q0 = RunLevel.TotalQuarters;
                    int expect = 0;
                    for (int i = 0; i < 1000; i++) { int qq = 1 + i % 3; expect += qq; RunLevel.OnQuartersCaught(qq); }
                    Check("1,000 mixed fractions add up exactly (" + (RunLevel.TotalQuarters - q0) + " quarters = " + ((RunLevel.TotalQuarters - q0) * .25f) + " experience): no drift", RunLevel.TotalQuarters - q0 == expect && expect == 1999);
                    string st = File.ReadAllText("Assets/Scripts/Core/score.cs");
                    Check("the bank's remainder is paid when the run settles", st.Contains("float owed = DustDrops.TakeBankedWallet(); if (owed > 0f) AwardStarDust(owed);"));
                    // the whole 2 and 4: the level gets 8 / 16 quarters, the wallet by face value (a 2 is two 1s, a 4 four 1s), the bank untouched
                    score.tutorialCurrency = 0f; q0 = RunLevel.TotalQuarters;
                    rig.trigger(DustBitPickup.Build(8, Vector3.one, null).GetComponent<Collider2D>());
                    bool twoPaid = RunLevel.TotalQuarters - q0 == 8 && Mathf.Approximately(score.tutorialCurrency, oneWallet * 2f) && DustDrops.BankedQuarters == 0;
                    score.tutorialCurrency = 0f; q0 = RunLevel.TotalQuarters;
                    rig.trigger(DustBitPickup.Build(16, Vector3.one, null).GetComponent<Collider2D>());
                    bool fourPaid = RunLevel.TotalQuarters - q0 == 16 && Mathf.Approximately(score.tutorialCurrency, oneWallet * 4f) && DustDrops.BankedQuarters == 0;
                    Check("a caught 2 pays the level 8 quarters and the wallet two 1s' worth; a 4 pays 16 quarters and four 1s' worth", twoPaid && fourPaid);
                }
                DustStreak.Reset();
                foreach (string n3 in new[] { "smStar1", "smStar1", "smStar1" }) rig.trigger(Star(n3).GetComponent<Collider2D>());
                Check("... and each catch ticked the streak, the pitch a semitone higher each time (x" + DustStreak.LastPitch.ToString("0.000") + " on the third)",
                      DustStreak.Streak == 3 && Mathf.Approximately(DustStreak.LastPitch, Mathf.Pow(2f, 2f / 12f)));
                Check("... at 65 % of its old loudness (2.0.0: .28 -> " + DustStreak.BaseGain + ", .4 -> " + DustStreak.BigGain + "), the one gain a star's catch has",
                      Mathf.Approximately(DustStreak.BaseGain, .28f * .65f) && Mathf.Approximately(DustStreak.BigGain, .4f * .65f));
                int pendingBefore = DronePicks.PendingCount;
                var chest = DroneChestPickup.Spawn(PickSource.EliteChest, rig.ship.transform.position);
                rig.trigger(chest.GetComponent<Collider2D>());
                Check("on: flying into the elite chest queues its pick", DronePicks.PendingCount == pendingBefore + 1 && DroneChestPickup.Opened == 1);
                // a kill: no crumb to the balance, a cluster dropped
                int pieces = 0;
                DustDrops.SpawnOverride = (sz, at) => pieces++;
                float before = score.tutorialCurrency;
                var enemy = Thing("enemyShip", "Enimey");
                collisionDetection.AwardDestroyedTarget(enemy);
                Check("on: a kill pays nothing straight to the balance and drops its dust (" + pieces + " pieces)", Mathf.Approximately(score.tutorialCurrency, before) && pieces >= 8 && DustDrops.Clusters == 1);
                DustDrops.SpawnOverride = null;
                Object.DestroyImmediate(enemy);
            }
            else
            {
                float before = score.tutorialCurrency;
                var enemy = Thing("enemyShip", "Enimey");
                collisionDetection.AwardDestroyedTarget(enemy);
                Check("off: the same three stars pay 0.5 + 0.75 + 1, no experience, no pick; a kill pays its 0.072 crumb and drops nothing",
                      Mathf.Approximately(got[0], 2.25f) && xp[0] == 0 && RunLevel.Level == 1 && DronePicks.PendingCount == 0 &&
                      Mathf.Abs(score.tutorialCurrency - before - .072f) < 1e-4f && DustDrops.Clusters == 0);
                Object.DestroyImmediate(enemy);
            }
            Object.DestroyImmediate(rig.ship);
        }
        RunLevel.ForceForTests = false;
    }

    // ---- 7c. the achievements: in game only, hidden with the flag off ------------------------------------------------------------

    static bool Has(string id) { return AchievementStore.IsUnlocked(AchievementCatalog.Find(id)); }

    static void LevelAchievements()
    {
        ShotFeelTest.FreshScene();
        AchievementStore.ResetAll();
        foreach (string k in LevelUpAchievements.FlagKeys()) PlayerPrefs.DeleteKey(k);
        var fake = new FakeAchievementStore { available = true };
        AchievementStores.Current = fake;
        Achievements.ForceReal = true;
        var ids = LevelUpAchievements.Ids;
        bool defs = ids.Length == 24, inGame = true;
        foreach (string id in ids)
        {
            var d = AchievementCatalog.Find(id);
            defs &= d != null && d.hook.Length > 0;
            inGame &= d != null && !AchievementCatalog.InStores(d) && !AchievementIds.IsReportable(d, true) && !AchievementIds.IsReportable(d, false) &&
                      !new PlayGamesAchievementStore().CanReport(d) && !new GameCenterAchievementStore().CanReport(d) && System.Array.IndexOf(AchievementCatalog.StoreDefs, d) < 0;
        }
        Check("24 dust level-up achievements, each in the catalogue with its hook", defs);
        Check("every one is IN GAME ONLY: not a store achievement, no reportable id on either platform, refused by both real stores", inGame);

        // flag off: hidden, uncounted, unearnable
        RunLevel.ForceForTests = false;
        FeatureFlags.ClearForTests();
        bool anyActive = false, anyUnlocked = false;
        foreach (string id in ids)
        {
            var d = AchievementCatalog.Find(id);
            anyActive |= AchievementCatalog.IsActive(d);
            anyUnlocked |= AchievementStore.Unlock(d);
        }
        AchievementStore.SetCounter(LevelUpAchievements.CPieces, 60000);
        AchievementStore.SetCounter(LevelUpAchievements.CBestLevel, 20);
        int listed = 0;
        foreach (var sec in AtlasLogAchievementsView.BuildSections()) foreach (var d in sec.defs) if (LevelUpAchievements.Owns(d.id)) listed++;
        Check("flag off: none is active, listed in the Atlas Log tab, counted or unlockable (even with its counter past the target)",
              !anyActive && !anyUnlocked && listed == 0 && AchievementCatalog.ActiveCount == AchievementCatalog.BaseCount && AchievementStore.UnlockedCount == 0 && !Has("dust_pieces_500") && !Has("lvl_run_15"));
        AchievementStore.ResetAll();

        // flag on
        On(3);
        listed = 0;
        foreach (var sec in AtlasLogAchievementsView.BuildSections()) foreach (var d in sec.defs) if (LevelUpAchievements.Owns(d.id)) listed++;
        Check("flag on: the 22 live ones are active and listed in the Atlas Log tab, the 2 retired Mastery ones are not (" + AchievementCatalog.ActiveCount + " live)", listed == 22 && AchievementCatalog.ActiveCount == AchievementCatalog.Count - AchievementCatalog.RetiredCount);

        // the run level
        RunLevel.AddXp(RunLevel.TotalFor(5));
        bool l5 = Has("lvl_run_5") && !Has("lvl_run_10");
        RunLevel.AddXp(RunLevel.TotalFor(15) - RunLevel.TotalFor(5));
        Check("run level 5, then 10 and 15 (the best level reached is a lifetime counter: " + AchievementStore.Counter(LevelUpAchievements.CBestLevel) + ")",
              l5 && Has("lvl_run_10") && Has("lvl_run_15") && AchievementStore.Counter(LevelUpAchievements.CBestLevel) == 15);

        // pieces and the streak, through the ship's own catch
        On(3);
        float clock = 100f;
        DustStreak.Clock = () => clock;
        DustStreak.Reset();
        score.paysRealDust = false;
        var rig = ShotAtomsTest.SpawnShip();
        AchievementStore.SetCounter(LevelUpAchievements.CPieces, 490);
        for (int i = 0; i < 14; i++) { clock += .2f; rig.trigger(Star("smStar1").GetComponent<Collider2D>()); }
        bool before15 = !Has(LevelUpAchievements.Streak) && Has("dust_pieces_500");
        clock += .2f; rig.trigger(Star("smStar1").GetComponent<Collider2D>());
        bool at15 = Has(LevelUpAchievements.Streak);
        clock += 5f; rig.trigger(Star("smStar1").GetComponent<Collider2D>());
        Check("500 pieces caught (506 now); 15 in one unbroken streak is Perfect Pitch (not at 14), and a gap starts the streak over",
              before15 && at15 && AchievementStore.Counter(LevelUpAchievements.CPieces) == 506 && DustStreak.Streak == 1 && !Has("dust_pieces_5000"));

        // the boss burst: every piece but one is not enough
        var burst = new List<GameObject>();
        for (int i = 0; i < 5; i++) burst.Add(Star(i == 0 ? "LargeStar1" : "smStar1"));
        DustDrops.TrackBurstForTests(burst);
        for (int i = 0; i < 4; i++) rig.trigger(burst[i].GetComponent<Collider2D>());
        bool notYet = !Has(LevelUpAchievements.BossSweep) && DustDrops.BurstLeft == 1;
        rig.trigger(burst[4].GetComponent<Collider2D>());
        Check("Clean Sweep: only when the last piece of the boss's burst is caught", notYet && Has(LevelUpAchievements.BossSweep));

        // the chest and the cards
        var chest = DroneChestPickup.Spawn(PickSource.EliteChest, rig.ship.transform.position);
        rig.trigger(chest.GetComponent<Collider2D>());
        bool opened = Has(LevelUpAchievements.ChestFirst);
        DronePicks.BeginRun();
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        System.Action<PickCard, PickSource> take = (card, source) => { DronePickDeck.Apply(card); LevelUpAchievements.OnCardTaken(card, source); };
        take(new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Hunter, slot = 1, to = 2 }, PickSource.LevelUp);
        bool rare = Has(LevelUpAchievements.CardRare) && !Has(LevelUpAchievements.CardEpic) && !Has(LevelUpAchievements.ChestEpic);
        take(new PickCard { rarity = PickRarity.Epic, kind = PickKind.NewType, type = DroneType.Crit, slot = 2, to = 3 }, PickSource.EliteChest);
        bool epic = Has(LevelUpAchievements.CardEpic) && Has(LevelUpAchievements.ChestEpic);
        take(new PickCard { rarity = PickRarity.Legendary, kind = PickKind.LevelUp, type = DroneType.Hunter, slot = 1, from = 2, to = DroneTypes.MaxLevel }, PickSource.BossVault);
        Check("Salvage Rights on the first chest; Blue Ribbon, Epic Find (and Purple Haul, from the chest), Gold Standard; a drone at L5 is Top of the Class",
              opened && rare && epic && Has(LevelUpAchievements.CardLegendary) && Has(LevelUpAchievements.DroneL5));

        // fusions
        take(new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 1, otherSlot = 2, partA = DroneType.Hunter, partB = DroneType.Crit, to = 5 }, PickSource.LevelUp);
        bool first = Has(LevelUpAchievements.FusionFirst) && !Has("lvl_fusion_all") && AchievementStore.Counter(LevelUpAchievements.CFusions) == 1;
        take(new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 1, otherSlot = 2, partA = DroneType.Hunter, partB = DroneType.Crit, to = 5 }, PickSource.LevelUp);
        bool sameAgain = AchievementStore.Counter(LevelUpAchievements.CFusions) == 1;
        DroneBuild.SetType(2, DroneType.Hunter, DroneTypes.ComboPartLevel); DroneBuild.SetType(0, DroneType.Crit, DroneTypes.ComboPartLevel);
        foreach (var cc in DroneTypes.Combos) if (cc.type != DroneType.Deadeye) PlayerPrefs.SetInt(LevelUpAchievements.FusionFlagKey(cc.type), 1);   // (every other evolution, over earlier runs)
        take(new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 2, otherSlot = 0, partA = DroneType.Hunter, partB = DroneType.Crit, to = 1 }, PickSource.LevelUp);
        Check("Better Together on the first fusion; Fusion Reactor once every fusion has been done (the same one twice counts once)",
              first && sameAgain && Has("lvl_fusion_all") && AchievementStore.Counter(LevelUpAchievements.CFusions) == DroneTypes.Combos.Length);

        // reroll, banish
        AchievementStore.SetCounter(LevelUpAchievements.CRerolls, 9); AchievementStore.SetCounter(LevelUpAchievements.CBanishes, 9);
        On(3);
        DroneSquad.CollectCore(DroneMode.Straight);
        score.pauseCounter = 3;
        score.paysRealDust = false; score.tutorialCurrency = 500f;
        DronePicks.Roll = Seeded(71);
        RunLevel.AddXp(RunLevel.Need(1));
        DronePicks.OpenNext();
        bool rr = DronePicks.Reroll();
        int ban = -1;
        for (int i = 0; i < 3; i++) if (DronePicks.Cards[i].Banishable) ban = i;
        bool bb = ban >= 0 && DronePicks.Banish(ban);
        Check("the 10th reroll is Second Opinion, the 10th banish Not In My Squad", rr && bb && Has("lvl_reroll_10") && Has("lvl_banish_10"));
        DronePicks.Choose(0);
        DronePicks.Roll = null;

        // recruit to the cap, a full squad at L5, the dust cards, the Masteries
        On(1);
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        var fill = new[] { DroneType.Hunter, DroneType.Sweeper, DroneType.MissilePod, DroneType.Sentry, DroneType.Lance, DroneType.Burn };
        int f = 0;
        take(new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = fill[f++], slot = 0, to = DroneTypes.MaxLevel }, PickSource.LevelUp);
        bool fullEarly = Has(LevelUpAchievements.RecruitFull) || Has(LevelUpAchievements.SquadL5);
        while (DroneBuild.CanRecruit)
        {
            take(new PickCard { rarity = PickRarity.Rare, kind = PickKind.Recruit, slot = -1 }, PickSource.LevelUp);
            bool last = !DroneBuild.CanRecruit;
            if (last) fullEarly |= Has(LevelUpAchievements.SquadL5);   // the last recruit is still an open Gunner
            take(new PickCard { rarity = PickRarity.Common, kind = PickKind.NewType, type = fill[f++], slot = DroneBuild.OpenSlot(), to = DroneTypes.MaxLevel }, PickSource.LevelUp);
        }
        Check("Full House when the squad reaches its cap (" + DroneSquad.Slots + "); Dream Team only once every one of them is at L5", !fullEarly && Has(LevelUpAchievements.RecruitFull) && Has(LevelUpAchievements.SquadL5));
        AchievementStore.SetCounter(LevelUpAchievements.CMaxedDust, 8);
        take(new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 6f }, PickSource.LevelUp);
        bool overflow = Has(LevelUpAchievements.MaxedDustFirst) && !Has("lvl_maxed_dust_10");
        take(new PickCard { rarity = PickRarity.Common, kind = PickKind.Dust, slot = -1, dust = 6f }, PickSource.LevelUp);
        Check("Overflow on the first star dust card of a maxed squad, Dust Dividend on the 10th", overflow && Has("lvl_maxed_dust_10"));
        take(new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Hunter, slot = DroneBuild.SlotOf(DroneType.Hunter), from = DroneTypes.MaxLevel, to = DroneTypes.MasteryLevel }, PickSource.BossVault);
        foreach (var t in DroneTypes.Pool) PlayerPrefs.SetInt(LevelUpAchievements.MasteryFlagKey(t), t == DroneType.Sweeper ? 0 : 1);   // (every other type, over earlier runs)
        take(new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = DroneType.Sweeper, slot = DroneBuild.SlotOf(DroneType.Sweeper), from = DroneTypes.MaxLevel, to = DroneTypes.MasteryLevel }, PickSource.BossVault);
        Check("Mastered and Grand Master are RETIRED: a Mastery card (even every type's) unlocks neither", !Has(LevelUpAchievements.MasteryFirst) && !Has(LevelUpAchievements.MasteryAll));

        int unlocked = 0;
        foreach (string id in ids) if (Has(id)) unlocked++;
        Check("every unlock condition fired: " + unlocked + " of 24 (all but the 5,000 and 50,000 piece counts and the 2 retired Mastery ones)", unlocked == 20 && !Has("dust_pieces_5000") && !Has("dust_pieces_50000"));
        AchievementStore.SetCounter(LevelUpAchievements.CPieces, 50000);
        Check("... and those two at their counts", Has("dust_pieces_5000") && Has("dust_pieces_50000"));

        // nothing reached a platform
        AchievementSync.FlushReports();
        var resent = AchievementSync.ResyncAll();
        bool sent = false;
        foreach (var r in fake.reports) sent |= LevelUpAchievements.Owns(r.Key);
        foreach (var r in resent) sent |= LevelUpAchievements.Owns(r.Key);
        Check("NOTHING REACHED A PLATFORM: 24 unlocks, counters moving, a flush and a full resync, and the signed-in (fake) store was sent none of them (" + fake.reports.Count + " reports in all)",
              !sent && AchievementSync.PendingReports == 0);

        // progress persists: it is in PlayerPrefs, in the account's sync keys, and a new run does not touch it
        var sync = AchievementStore.SyncKeys();
        bool keys = sync.Contains(AchievementStore.CounterKey(LevelUpAchievements.CPieces)) && sync.Contains(AchievementStore.CounterKey(LevelUpAchievements.CBestLevel)) &&
                    sync.Contains(AchievementCatalog.Find("lvl_run_5").unlockedKey) && sync.Contains(AchievementCatalog.Find("lvl_run_5").claimedKey) &&
                    sync.Contains(LevelUpAchievements.MasteryFlagKey(DroneType.Twin)) && sync.Contains(LevelUpAchievements.FusionFlagKey(DroneType.Deadeye));
        ShotAtoms.BeginRun(3);
        Check("progress persists: the counters, unlocks and flags are saved (PlayerPrefs) and synced with the account, and a new run keeps them (best level " +
              AchievementStore.Counter(LevelUpAchievements.CBestLevel) + ", run level back to " + RunLevel.Level + ")",
              keys && PlayerPrefs.GetInt(AchievementStore.CounterKey(LevelUpAchievements.CPieces), 0) == 50000 && AchievementStore.Counter(LevelUpAchievements.CBestLevel) == 15 &&
              RunLevel.Level == 1 && Has("lvl_run_15") && PlayerPrefs.GetInt(LevelUpAchievements.MasteryFlagKey(DroneType.Twin), 0) == 1);

        // the usual guard: a practice or developer run earns nothing
        AchievementStore.ResetAll();
        Achievements.ForceReal = false;
        RunLevel.AddXp(RunLevel.TotalFor(6));
        LevelUpAchievements.OnPieceCaught(20);
        LevelUpAchievements.OnEliteChestOpened();
        Check("a practice or developer run earns none of them (the Achievements guard)", AchievementStore.UnlockedCount == 0 && AchievementStore.Counter(LevelUpAchievements.CPieces) == 0);

        // claiming pays the usual reward
        Achievements.ForceReal = true;
        var warm = AchievementCatalog.Find("lvl_run_5");
        AchievementStore.Unlock(warm);
        Check("claimed like any other: Warming Up pays " + warm.Reward + " star dust (the catalogue's reward curve), nothing purchasable", AchievementStore.IsClaimable(warm) && warm.Reward == AchievementCatalog.RewardFor(5, AchievementTier.Bronze));

        Object.DestroyImmediate(rig.ship);
        AchievementStores.Current = null;
        Achievements.ForceReal = null;
        AchievementStore.ResetAll();
        foreach (string k in LevelUpAchievements.FlagKeys()) PlayerPrefs.DeleteKey(k);
        DustStreak.Clock = null;
        RunLevel.ForceForTests = false;
    }

    // ---- 8. the economy --------------------------------------------------------------------------------------------------

    // The sim's catch model (assumptions, as DustEconomyTest's star counts are): the share of dropped pieces a pilot reaches.
    // Today's trails: the model catches 45-80 of the ~130 small stars a 120 s level releases (about half). An enemy's dust
    // lands where the guns are pointing, so a little more of it is reached.
    const float KillCatch = .55f, EliteCatch = .70f, BossCatch = .80f, BossDestroyed = .70f;
    // Hazards the pilot destroys (rocks, mines), as a share of the enemy kills: the old model counted no dust from them worth
    // modelling (a 0.072 crumb each), so this is an assumption of its own.
    const float HazardShare = .40f;
    const float W1 = .5f * DustDropTuning.WalletShare, W3 = .75f * DustDropTuning.WalletShare, W5 = 1f * DustDropTuning.WalletShare;

    static float spareWallet; static int sparePieces;
    // What a pilot who reaches `rate` of a cluster's pieces catches: its worth in QUARTERS, and (added to `wallet`) what it
    // pays -- a fraction its share of a 1's, as the quarter bank pays it.
    static int Catch(DustDrops.Cluster c, float rate, System.Func<float> roll, ref float wallet, ref int pieces)
    {
        int q = 0;
        for (int i = 0; i < c.q1; i++) if (roll() < rate) { q += 1; wallet += W1 * .25f; pieces++; }
        for (int i = 0; i < c.q2; i++) if (roll() < rate) { q += 2; wallet += W1 * .5f; pieces++; }
        for (int i = 0; i < c.q3; i++) if (roll() < rate) { q += 3; wallet += W1 * .75f; pieces++; }
        for (int i = 0; i < c.ones; i++) if (roll() < rate) { q += 4; wallet += W1; pieces++; }
        for (int i = 0; i < c.twos; i++) if (roll() < rate) { q += 8; wallet += W1 * 2f; pieces++; }
        for (int i = 0; i < c.threes; i++) if (roll() < rate) { q += 12; wallet += W3; pieces++; }
        for (int i = 0; i < c.fours; i++) if (roll() < rate) { q += 16; wallet += W1 * 4f; pieces++; }
        for (int i = 0; i < c.fives; i++) if (roll() < rate) { q += 20; wallet += W5; pieces++; }
        return q;
    }

    struct RunSim { public float before, after; public List<float> levelTimes; public int kills, elites, hazards, piecesCaught, beforePickups; }

    // One modelled run: `worlds` levels of TODAY'S length (WorldManager.BaselineWorldSeconds, 190 s since #640), each ending
    // in its boss. The pickup / kill / elite RATES are DustEconomyTest's (its seeded counts per 120 s of play, scaled to the
    // level's length), so both sides of the comparison see the same play.
    const float ModelSeconds = 120f;
    static int Scaled(System.Random rng, int lo, int hi, float scale)
    {
        float want = rng.Next(lo, hi) * scale;
        int whole = Mathf.FloorToInt(want);
        return whole + (rng.NextDouble() < want - whole ? 1 : 0);
    }
    // The model flies the run's first level with the first-level hazard cut (FirstLevelHazards): the shipped rules. Off: the old play.
    static bool SimFirstLevelCut = true;

    static RunSim Simulate(int seed, int worlds)
    {
        var rng = new System.Random(seed);
        System.Func<float> roll = () => (float)rng.NextDouble();
        var sim = new RunSim { levelTimes = new List<float>() };
        const float dt = 1f / 60f, levelSeconds = WorldManager.BaselineWorldSeconds, scale = levelSeconds / ModelSeconds;
        long scorePoints = 0;
        int level = 1, xp = 0, bossesDown = 0;
        for (int w = 0; w < worlds; w++)
        {
            for (int f = 0; f < levelSeconds * 60f; f++) sim.before += ScoreRules.FlightDust(.10f + .23f * f / (levelSeconds * 60f), dt);
            int small = Scaled(rng, 45, 80, scale), large = Scaled(rng, 8, 18, scale), blue = Scaled(rng, 0, 3, scale), kills = Scaled(rng, 25, 55, scale), elites = Scaled(rng, 0, 2, scale);
            int medium = Mathf.RoundToInt(small * spawnGoodStuff.MediumShare);
            sim.before += (small - medium) * .5f + medium * .75f + large * 1f + blue * 2f;
            sim.before += kills * ScoreRules.RewardDust(.12f) + elites * ScoreRules.RewardDust(ScoreRules.EliteDownDust);
            sim.kills += kills; sim.elites += elites;
            sim.beforePickups += small + large + blue;
            // after: the same kills, spread evenly over the level, each dropping its cluster; a piece is caught or not.
            // A caught piece pays the wallet the pickup's own value (0.5 / 0.75 / 1) and the level its face value.
            var events = new List<KeyValuePair<float, int>>();
            // the run's first level fields FirstLevelHazards.Scale of the enemies and rocks (the 'before' side keeps the old play)
            int killsAfter = w == 0 && SimFirstLevelCut ? Mathf.RoundToInt(kills * FirstLevelHazards.Scale) : kills;
            for (int k = 0; k < killsAfter; k++)
            {
                float t = w * levelSeconds + (k + (float)rng.NextDouble()) * levelSeconds / killsAfter;
                var c = DustDrops.RollEnemy(roll);
                int got = 0;
                got += Catch(c, KillCatch, roll, ref sim.after, ref sim.piecesCaught);
                if (got > 0) events.Add(new KeyValuePair<float, int>(t + 1.5f, got));   // (about 1.5 s to fall to the ship)
            }
            int hazards = Mathf.RoundToInt(killsAfter * HazardShare);
            sim.hazards += hazards;
            for (int k = 0; k < hazards; k++)
            {
                float t = w * levelSeconds + (k + (float)rng.NextDouble()) * levelSeconds / hazards;
                var c = DustDrops.RollHazard(roll);
                int got = 0;
                got += Catch(c, KillCatch, roll, ref sim.after, ref sim.piecesCaught);
                if (got > 0) events.Add(new KeyValuePair<float, int>(t + 1.5f, got));
            }
            for (int e = 0; e < elites; e++)
            {
                int got = 0;
                var c = DustDrops.Elite();
                got += Catch(c, EliteCatch, roll, ref sim.after, ref sim.piecesCaught);
                events.Add(new KeyValuePair<float, int>(w * levelSeconds + 30f + (levelSeconds - 60f) * (float)rng.NextDouble(), got));
            }
            if (roll() < BossDestroyed)
            {
                int got = 0;
                var b = DustDrops.Boss(bossesDown++);
                got += Catch(b, BossCatch, roll, ref sim.after, ref sim.piecesCaught);
                events.Add(new KeyValuePair<float, int>((w + 1) * levelSeconds, got));
            }
            events.Sort((x, y) => x.Key.CompareTo(y.Key));
            foreach (var ev in events)
            {
                xp += ev.Value;
                while (xp >= 4 * RunLevel.Need(level)) { xp -= 4 * RunLevel.Need(level); level++; sim.levelTimes.Add(ev.Key); }   // (experience in quarters)
            }
            scorePoints += (long)((1200 + rng.Next(0, 400)) * scale);
        }
        float bonus = ScoreRules.ScoreDustBonus(scorePoints);
        sim.before += bonus; sim.after += bonus;
        return sim;
    }

    static void Economy()
    {
        const int Runs = 400, Worlds = 4;
        float before = 0f, after = 0f, first = 0f, firstMin = float.MaxValue, firstMax = 0f;
        int inBand = 0;
        var perLevel = new float[40];
        var perLevelN = new int[40];
        float ups = 0f, piecesCaught = 0f, pickupsBefore = 0f, xpTotal = 0f;
        for (int r = 0; r < Runs; r++)
        {
            var sim = Simulate(5000 + r, Worlds);
            before += sim.before; after += sim.after;
            ups += sim.levelTimes.Count; piecesCaught += sim.piecesCaught; pickupsBefore += sim.beforePickups;
            if (sim.levelTimes.Count > 0)
            {
                float t = sim.levelTimes[0];
                first += t; firstMin = Mathf.Min(firstMin, t); firstMax = Mathf.Max(firstMax, t);
                if (t <= 20f) inBand++;
            }
            for (int i = 0; i < sim.levelTimes.Count && i < perLevel.Length; i++) { perLevel[i] += sim.levelTimes[i]; perLevelN[i]++; }
        }
        before /= Runs; after /= Runs; first /= Runs; ups /= Runs;
        float ratio = after / before;
        Debug.Log("[DUSTLEVEL] ECONOMY dust per " + Worlds + "-level run (" + WorldManager.BaselineWorldSeconds + " s levels, " + (Worlds * WorldManager.BaselineWorldSeconds / 60f).ToString("0.0") + " min), " + Runs + " seeded runs: BEFORE " + before.ToString("0.0") + " (trails, blue atoms, flight trickle, kill crumbs, elite rewards, score bonus), AFTER " +
                  after.ToString("0.0") + " (enemy, elite and boss drops caught, score bonus): x" + ratio.ToString("0.000") + "  [catch model: kills " + KillCatch + ", elites " + EliteCatch + ", boss " + BossCatch + " x " + BossDestroyed + " destroyed]");
        var times = new System.Text.StringBuilder();
        float prev = 0f;
        for (int i = 0; i < perLevel.Length && perLevelN[i] >= Runs / 2; i++)
        {
            float t = perLevel[i] / perLevelN[i];
            times.Append("L").Append(i + 2).Append(" @").Append(t.ToString("0")).Append("s (+").Append((t - prev).ToString("0")).Append(") ");
            prev = t;
        }
        Debug.Log("[DUSTLEVEL] LEVEL-UP TIMES (mean, the levels at least half the runs reach): " + times);
        Debug.Log("[DUSTLEVEL] first level-up: mean " + first.ToString("0.0") + " s (min " + firstMin.ToString("0.0") + ", max " + firstMax.ToString("0.0") + ", " + inBand + " of " + Runs + " runs within 20 s), " + ups.ToString("0.0") + " level-ups a run");
        {
            // BEFORE / AFTER the first-level hazard cut (FirstLevelHazards, x0.65): the first level-up and the level-ups of the first level
            foreach (bool cut in new[] { false, true })
            {
                SimFirstLevelCut = cut;
                float firstUp = 0f, inFirstLevel = 0f, firstMaxT = 0f;
                for (int r = 0; r < Runs; r++)
                {
                    var s = Simulate(5000 + r, Worlds);
                    if (s.levelTimes.Count > 0) { firstUp += s.levelTimes[0]; firstMaxT = Mathf.Max(firstMaxT, s.levelTimes[0]); }
                    foreach (float lt in s.levelTimes) if (lt <= WorldManager.BaselineWorldSeconds) inFirstLevel++;
                }
                Debug.Log("[L1HAZ] dust model, first level " + (cut ? "WITH" : "without") + " the x" + FirstLevelHazards.Scale + " hazard cut: first level-up mean " + (firstUp / Runs).ToString("0.0") + " s (slowest " + firstMaxT.ToString("0.0") + " s), level-ups inside the first level " + (inFirstLevel / Runs).ToString("0.0") + " a run");
            }
            SimFirstLevelCut = true;
        }
        Debug.Log("[DUSTLEVEL] PICKUPS a run: " + (pickupsBefore / Runs).ToString("0") + " stars and atoms caught before, " + (piecesCaught / Runs).ToString("0") + " dust pieces caught after (" +
                  (piecesCaught / Runs / (Worlds * WorldManager.BaselineWorldSeconds)).ToString("0.00") + " a second)");
        Check("the take-home per run stays about where it was: " + after.ToString("0") + " against " + before.ToString("0") + " before the feature (x" + ratio.ToString("0.00") + ") and within 15% of the 385 it was before the thicker shower",
              ratio > .92f && ratio < 1.23f && after > 385f * .9f && after < 385f * 1.15f);
        Check("the first level-up comes early (mean " + first.ToString("0.0") + " s: 6 experience is the first kills' dust)", first >= 4f && first <= 20f && inBand > Runs * .9f);
        Check("then it slows: " + ups.ToString("0.0") + " level-ups in a " + Worlds + "-level run (not one every few seconds, not a handful)", ups >= 8f && ups <= 14f);
        Debug.Log("[DUSTLEVEL] MODEL a level: " + (Runs > 0 ? "hazards destroyed are " + HazardShare + " of the enemy kills; a caught piece pays the wallet " + W1 + " / " + W3 + " / " + W5 : ""));
        // the FIRST-EVER run: the eased ramp thins the kills (40% rising to normal over 75 s), dust counts 0.3 of its
        // experience there with one level-up at most, the intro chip comes first, and picks are 20 s apart
        {
            float firstPick = 0f, picksOpened = 0f, banked = 0f, levels = 0f;
            for (int r = 0; r < Runs; r++)
            {
                var rng = new System.Random(9000 + r);
                System.Func<float> roll = () => (float)rng.NextDouble();
                float levelSeconds = WorldManager.BaselineWorldSeconds, scale = levelSeconds / ModelSeconds, ramp = FirstFlightRamp.RampSeconds;
                var ev = new List<KeyValuePair<float, int>>();
                for (int w = 0; w < Worlds; w++)
                {
                    int kills = Scaled(rng, 25, 55, scale), hazards = Mathf.RoundToInt(kills * HazardShare);
                    for (int k = 0; k < kills + hazards; k++)
                    {
                        float t = w * levelSeconds + (float)rng.NextDouble() * levelSeconds;
                        if (t < ramp && roll() > Mathf.Lerp(FirstFlightRamp.StartRate, 1f, FirstFlightRamp.K(t))) continue;   // (not spawned yet: the eased ramp)
                        if (k >= kills && t < FirstFlightRamp.HazardAt) continue;                                               // (hazards are held back)
                        var c = k < kills ? DustDrops.RollEnemy(roll) : DustDrops.RollHazard(roll);
                        int got = 0;
                        got += Catch(c, KillCatch, roll, ref spareWallet, ref sparePieces);
                        if (got > 0) ev.Add(new KeyValuePair<float, int>(t + 1.5f, got));
                    }
                }
                ev.Sort((x, y) => x.Key.CompareTo(y.Key));
                int level = 1, xp = 0, runUps = 0, upsInRamp = 0;
                float carry = 0f, lastClosed = -100f, firstAt = -1f;
                var due = new Queue<float>();
                int opened = 0;
                foreach (var e in ev)
                {
                    bool slow = e.Key < ramp;
                    int pts = e.Value;
                    if (slow) { carry += pts * RunLevel.FirstFlightXpShare; pts = Mathf.FloorToInt(carry + 1e-4f); carry -= pts; }
                    xp += pts;
                    while (xp >= 4 * RunLevel.Need(level))
                    {
                        if (slow && runUps >= RunLevel.FirstFlightLevelUps) { xp = 4 * (RunLevel.Need(level) - 1); break; }
                        xp -= 4 * RunLevel.Need(level); level++; runUps++; if (slow) upsInRamp++;
                        due.Enqueue(e.Key);
                    }
                    // picks open one at a time: after the ramp, the intro chip's ~4 s before the first, then 20 s apart
                    while (due.Count > 0)
                    {
                        float at = Mathf.Max(Mathf.Max(due.Peek(), ramp + (opened == 0 ? 4f : 0f)), lastClosed + DronePicks.FirstRunPickGap);
                        if (at > e.Key) break;
                        due.Dequeue(); opened++; lastClosed = at;
                        if (firstAt < 0f) firstAt = at;
                    }
                }
                firstPick += firstAt; picksOpened += opened; banked += upsInRamp; levels += runUps;
            }
            firstPick /= Runs; picksOpened /= Runs; banked /= Runs; levels /= Runs;
            Debug.Log("[DUSTLEVEL] FIRST-EVER RUN (" + Runs + " seeded runs): " + banked.ToString("0.00") + " level-up banked in the 75 s ramp, the first pick opens at " + firstPick.ToString("0") + " s, " +
                      levels.ToString("0.0") + " level-ups and " + picksOpened.ToString("0.0") + " level-up picks opened in a " + Worlds + "-level run (a later run: " + ups.ToString("0.0") + ")");
            Check("a first-ever run banks at most one level-up in the ramp (" + banked.ToString("0.00") + " on average), and its first pick opens after the ramp (" + firstPick.ToString("0") + " s)",
                  banked <= 1.0001f && firstPick >= FirstFlightRamp.RampSeconds && firstPick < 140f && picksOpened >= 5f);
        }
        Check("a stream of small pieces: at least as many pickups caught a run as before (" + (piecesCaught / Runs).ToString("0") + " vs " + (pickupsBefore / Runs).ToString("0") + ")", piecesCaught >= pickupsBefore);
    }

    // ---- 9. the board and the cards, on every device --------------------------------------------------------------------------

    static Rect In(RectTransform rt, RectTransform space)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        Vector3 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    static bool Inside(Rect outer, Rect inner, float margin)
    {
        return inner.xMin >= outer.xMin + margin - .01f && inner.xMax <= outer.xMax - margin + .01f && inner.yMin >= outer.yMin + margin - .01f && inner.yMax <= outer.yMax - margin + .01f;
    }

    static List<FitDevice> AllDevices()
    {
        var devices = new List<FitDevice>(FitDevice.All);
        devices.AddRange(FitDevice.Desktops);
        devices.AddRange(ResponsiveLayoutTest.Devices);
        return devices;
    }

    // THE PICK SCREEN SETTLES: DronePickRunner calls Show every frame the pick is open. Once the cards have landed nothing on
    // it is touched again -- no mesh dirtied (the plates' pixelsPerUnitMultiplier used to be set every frame, which uGUI
    // dirties even unchanged), no word re-formatted, nothing allocated -- until what it shows changes.
    static void PickScreenSettles()
    {
        var view = DronePickView.Build();
        var cards = SampleCards();
        for (int f = 0; f < 3; f++) { view.Show(cards, PickSource.LevelUp, 0, 0, 4, 7, true, 15, 212.4f, 3); view.Snap(); Canvas.ForceUpdateCanvases(); }
        int dirty = 0;
        UnityEngine.Events.UnityAction count = () => dirty++;
        var graphics = view.Ui.GetComponentsInChildren<Graphic>(true);
        foreach (var g in graphics) g.RegisterDirtyVerticesCallback(count);
        var words = new List<string>();
        foreach (var t in view.Texts) words.Add(t.text);
        long bytes = -1, control;
        if (TestHarness.AllocMeterWorks(out control))
            bytes = TestHarness.AllocatedBytes(() => { for (int f = 0; f < 30; f++) { view.Show(cards, PickSource.LevelUp, 0, 0, 4, 7, true, 15, 212.4f, 3); view.Animate(60f); } });
        else for (int f = 0; f < 30; f++) { view.Show(cards, PickSource.LevelUp, 0, 0, 4, 7, true, 15, 212.4f, 3); view.Animate(60f); }
        int i = 0, changed = 0;
        foreach (var t in view.Texts) { if (!ReferenceEquals(t.text, words[i])) changed++; i++; }
        Check("a settled pick screen, shown again every frame: no mesh dirtied (" + dirty + " of " + graphics.Length + " graphics), no word re-made (" + changed + "), " + bytes + " B allocated",
              dirty == 0 && changed == 0 && bytes == 0);
        // what it shows still follows: more dust collected changes the note, a reroll's cost the button
        view.Show(cards, PickSource.LevelUp, 0, 0, 4, 7, true, 30, 260f, 2);
        Check("... and a change still lands: the note and the cost follow (" + view.RerollCost.text + ")",
              view.RerollCost.text == "30" && System.Linq.Enumerable.Contains(System.Linq.Enumerable.Select(view.Texts, t => t.text), DronePickView.RerollNote(2, 30, 260f)) && dirty > 0);
        foreach (var g in graphics) g.UnregisterDirtyVerticesCallback(count);
        Object.DestroyImmediate(view.Ui.gameObject);
    }

    static PickCard[] SampleCards()
    {
        return new[]
        {
            new PickCard { rarity = PickRarity.Rare, kind = PickKind.NewType, type = DroneType.Siphon, slot = 1, from = 0, to = 2 },
            new PickCard { rarity = PickRarity.Common, kind = PickKind.LevelUp, type = DroneType.Twin, slot = 0, from = 2, to = 3 },
            new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = DroneType.Deadeye, slot = 1, otherSlot = 2, partA = DroneType.Hunter, partB = DroneType.Crit, to = 1 },
        };
    }

    // The widest words the screen can show: the longest title, the longest line of any type or fusion, the longest tags.
    static PickCard[] WorstCards()
    {
        DroneType longName = DroneType.Gunner, longBody = DroneType.Gunner;
        int bodyLevel = 1;
        foreach (var t in DroneTypes.Pool)
        {
            if (DroneTypes.Name(t).Length > DroneTypes.Name(longName).Length) longName = t;
            for (int l = 1; l <= DroneTypes.MasteryLevel; l++)
                if (DroneTypes.Line(t, l).Length > DroneTypes.Line(longBody, bodyLevel).Length) { longBody = t; bodyLevel = l; }
        }
        var fusion = DroneTypes.Combos[0];
        foreach (var c in DroneTypes.Combos)
            if (DronePickDeck.Body(new PickCard { kind = PickKind.Combo, type = c.type, partA = c.a, partB = c.b, to = 5 }).Length >
                DronePickDeck.Body(new PickCard { kind = PickKind.Combo, type = fusion.type, partA = fusion.a, partB = fusion.b, to = 5 }).Length) fusion = c;
        return new[]
        {
            new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Mastery, type = longName, slot = 9, from = DroneTypes.MaxLevel, to = DroneTypes.MasteryLevel },
            new PickCard { rarity = PickRarity.Legendary, kind = PickKind.LevelUp, type = longBody, slot = 9, from = 1, to = 5 },
            new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Combo, type = fusion.type, slot = 8, otherSlot = 9, partA = fusion.a, partB = fusion.b, to = 5 },
        };
    }

    static readonly TextGenerator fitGenerator = new TextGenerator();
    // Does every character of `t` fit its box at MinType or more (as it will be drawn)?
    static bool Fits(Text t, out string why)
    {
        why = null;
        if (string.IsNullOrEmpty(t.text)) return true;
        var settings = t.GetGenerationSettings(t.rectTransform.rect.size);
        fitGenerator.Invalidate();
        fitGenerator.Populate(t.text, settings);
        int shown = fitGenerator.characterCountVisible, size = t.resizeTextForBestFit ? Mathf.RoundToInt(fitGenerator.fontSizeUsedForBestFit / Mathf.Max(.0001f, settings.scaleFactor)) : t.fontSize;
        if (shown < t.text.Length) why = "\"" + t.text + "\" is cut off (" + shown + " of " + t.text.Length + " characters) in " + t.rectTransform.rect.size;
        else if (size < DronePickView.MinType) why = "\"" + t.text + "\" is drawn at " + size + ", under " + DronePickView.MinType;
        return why == null;
    }

    // The paused game screen with the flag on: the bar on the board. `withPick`: the pick's cards over it.
    static FitScreen Screen(string id, bool withPick, System.Action<ScreenFitRig> extra = null, PickCard[] cards = null, bool canReroll = true, int rerollCost = 15, int rerollPauses = 3)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = id, scene = paused.scene, title = id, gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                paused.stage(rig);
                // (a pick or an opening is not a pause: moveStarsBackground keeps the PAUSED slam and wordmark off while it holds the world)
                if (withPick) { var pausedMark = SceneUtil.FindAny("paused"); if (pausedMark != null) pausedMark.SetActive(false); }
                Canvas.ForceUpdateCanvases();
                var levelBar = Object.FindFirstObjectByType<LevelBarHud>();
                if (levelBar != null) levelBar.Refresh(0f, true);
                if (extra != null) extra(rig);
                if (!withPick) return;
                var view = DronePickView.Build();
                rig.Sync();
                score.pauseCounter = 3;
                view.Show(cards ?? SampleCards(), PickSource.LevelUp, 0, 0, 4, 1, canReroll, rerollCost, canReroll ? Mathf.Max(212f, rerollCost) : 86f, rerollPauses);
                view.Snap();
                rig.Sync();
                view.Layout();
                view.Snap();
                Canvas.ForceUpdateCanvases();
            },
        };
    }

    static void SetLevel(int level, int xp)
    {
        RunLevel.BeginRun();
        DroneBuild.BeginRun();
        RunLevel.AddXp(RunLevel.TotalFor(level) + xp);
        DronePicks.BeginRun();
        RunLevel.LevelledAt = -1f;   // at rest: no level-up flash
    }

    static void Board()
    {
        Check("the worst-case plate words fit: LV 99", LevelBarHud.LabelFor(99) == "LV 99");
        ScreenFitScreens.ForgetStripChecks();
        foreach (var device in AllDevices())
        {
            // --- the bar on the board, every world's frame ---
            RunLevel.ForceForTests = true;
            SetLevel(12, RunLevel.Need(12) - 1);
            string barWhy = null;
            int worldsChecked = 0;
            ScreenFitRunner.Inspect = (rig, screen) =>
            {
                var bar = Object.FindFirstObjectByType<LevelBarHud>();
                var styler = Object.FindFirstObjectByType<HudStyler>();
                var hud = styler != null ? styler.GetComponent<ScoreHud>() : null;
                if (bar == null || hud == null || hud.BoardPanel == null) { barWhy = "no level bar on the board"; return; }
                var row = (RectTransform)bar.transform;
                var speed = bar.GetComponent<Text>();
                bar.Label.text = LevelBarHud.LabelFor(99);
                speed.text = ResumeSpeedRow.SpeedLabelPrefix + "99";   // (the HUD speed is two digits: SpeedRamp.Cap is 35, a boost adds a few)
                if (hud.SpeedBadge != null) hud.SpeedBadge.text = "SPD x2.5";
                Canvas.ForceUpdateCanvases();
                int worldWas = PlayerPrefs.GetInt(WorldManager.PrefsCurrentWorld, 0);
                for (int w = 0; w < HudSkin.WorldCount; w++)
                {
                    // each world's own frame art, as StatusStripClear checks the strip: every half unit of the bar and the
                    // plate (grown by a 1-unit margin) on the frame's flat inside, read from the PNG
                    PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, w);
                    HudStyler.StylePanel(hud.BoardPanel);
                    Canvas.ForceUpdateCanvases();
                    bar.Refresh(0f, true);   // (its LateUpdate, in a run: the bar's ends follow the frame)
                    var frame = hud.BoardPanel.Find(HudStyler.SkinFrameName);
                    var img = frame != null ? frame.GetComponent<Image>() : null;
                    if (img == null || img.sprite == null) { barWhy = "world " + w + ": no frame art"; continue; }
                    Rect barRect = In(bar.Back.rectTransform, img.rectTransform), plate = In(bar.Plate.rectTransform, img.rectTransform);
                    barRect = Rect.MinMaxRect(barRect.xMin - 1f, barRect.yMin - 1f, barRect.xMax + 1f, barRect.yMax + 1f);
                    plate = Rect.MinMaxRect(plate.xMin - 1f, plate.yMin - 1f, plate.xMax + 1f, plate.yMax + 1f);
                    string why;
                    if (!StatusStripClear.OnInside(img, barRect, out why)) barWhy = "world " + w + ": the bar is " + why;
                    else if (!StatusStripClear.OnInside(img, plate, out why)) barWhy = "world " + w + ": the LV plate is " + why;
                    Rect clear = ScoreHud.ClearInFrame(img, HudSkin.BoardClearPx(w));
                    if (!Inside(clear, barRect, 0f) || !Inside(clear, plate, 0f)) barWhy = "world " + w + ": outside HudSkin.BoardClearPx's rectangle " + clear + " (bar " + barRect + ", plate " + plate + ")";
                    worldsChecked++;
                }
                PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, worldWas);
                HudStyler.StylePanel(hud.BoardPanel);
                Canvas.ForceUpdateCanvases();
                bar.Refresh(0f, true);
                Rect plateRow = In(bar.Plate.rectTransform, row), barRow = In(bar.Back.rectTransform, row);
                float speedRight = row.rect.xMin + speed.preferredWidth;
                if (plateRow.xMin < speedRight + 2f) barWhy = "the LV plate (x " + plateRow.xMin.ToString("0.0") + ") touches SPEED 99 (to " + speedRight.ToString("0.0") + ")";
                if (hud.SpeedBadge != null)
                {
                    Rect badge = In(hud.SpeedBadge.rectTransform, row);
                    float badgeLeft = badge.xMax - hud.SpeedBadge.preferredWidth;
                    if (plateRow.xMax > badgeLeft - 2f) barWhy = "the LV plate (to " + plateRow.xMax.ToString("0.0") + ") touches SPD x2.5 (from " + badgeLeft.ToString("0.0") + ")";
                }
                if (bar.Label.preferredWidth > LevelBarHud.PlateWidth - 2f) barWhy = "LV 99 (" + bar.Label.preferredWidth.ToString("0.0") + ") does not fit its plate";
                // the glyphs of the speed figure sit under the bar's strip, clear of it
                float glyphTop = row.rect.center.y + speed.fontSize * .5f;
                if (barRow.yMin < glyphTop - 1.5f) barWhy = "the bar (from y " + barRow.yMin.ToString("0.0") + ") runs into the speed figure (to " + glyphTop.ToString("0.0") + ")";
                if (bar.Label.fontSize < 16) barWhy = "LV type under 16";
                Rect plateBox = In(bar.Plate.rectTransform, row);
                if (plateBox.yMax > barRow.yMin - .5f) barWhy = "the LV plate (to y " + plateBox.yMax.ToString("0.0") + ") touches the bar (from " + barRow.yMin.ToString("0.0") + ")";
            };
            StatusStripClear.LastSummary = null; StatusStripClear.LastProblems = -1;
            var shot = ScreenFitRunner.Run(Screen("dust-level-board", false), device, null, 0);
            ScreenFitRunner.Inspect = null;
            // (the screen's other findings on desktop windows are the paused screen's own, flag on or off: only what names the
            // level bar's pieces counts here)
            int strip = 0;
            string firstFinding = null;
            if (shot.findings != null)
                foreach (var f in shot.findings)
                {
                    if (f.kind == "STRIP") strip++;
                    string words = f.element + " " + f.detail;
                    if (f.waived || !(words.Contains("LV ") || words.Contains("Level"))) continue;
                    if (firstFinding == null) firstFinding = f.kind + " " + words;
                }
            Check(device.id + " (" + device.w + "x" + device.h + "): the level bar and LV 99 plate are inside every world's frame (" + worldsChecked + "), clear of SPEED 99 and SPD x2.5; the status strip still clears" +
                  (barWhy != null ? " -- " + barWhy : "") + (shot.error != null ? " -- " + shot.error : "") + (firstFinding != null ? " -- " + firstFinding : ""),
                  barWhy == null && shot.error == null && firstFinding == null && worldsChecked == HudSkin.WorldCount && strip == 0 && StatusStripClear.LastProblems == 0);

            // --- the pick's cards ---
            string pickWhy = null;
            ScreenFitRunner.Inspect = (rig, screen) =>
            {
                var view = Object.FindFirstObjectByType<DronePickView>();
                if (view == null) { pickWhy = "no pick on screen"; return; }
                Rect safe = rig.device.Safe;
                for (int i = 0; i < DronePickDeck.Cards; i++)
                {
                    Rect r = rig.PixelRect(view.Row(i));
                    if (r.xMin < safe.xMin - 1f || r.xMax > safe.xMax + 1f || r.yMin < safe.yMin - 1f || r.yMax > safe.yMax + 1f) pickWhy = "card " + i + " " + r + " leaves the safe area " + safe;
                    for (int j = 0; j < i; j++) if (rig.PixelRect(view.Row(j)).Overlaps(r)) pickWhy = "cards " + j + " and " + i + " overlap";
                }
                Rect head = rig.PixelRect(view.Head.rectTransform), re = rig.PixelRect(view.RerollBox);
                if (head.yMax > safe.yMax + 1f) pickWhy = "the heading leaves the safe area";
                if (re.yMin < safe.yMin - 1f || re.xMin < safe.xMin - 1f || re.xMax > safe.xMax + 1f) pickWhy = "the reroll button leaves the safe area";
                if (re.Overlaps(rig.PixelRect(view.Row(DronePickDeck.Cards - 1)))) pickWhy = "the reroll button overlaps the last card";
                if (view.RowHeight < DronePickView.RowMin - .01f) pickWhy = "rows under " + DronePickView.RowMin;
                // every line of type: inside its card / button / the screen, whole, and never under the smallest standard size
                foreach (var t in view.Texts)
                {
                    string fitWhy;
                    if (!Fits(t, out fitWhy)) pickWhy = fitWhy;
                    Rect tr = rig.PixelRect(t.rectTransform);
                    if (tr.xMin < safe.xMin - 1f || tr.xMax > safe.xMax + 1f || tr.yMin < safe.yMin - 1f || tr.yMax > safe.yMax + 1f) pickWhy = "\"" + t.text + "\" leaves the safe area";
                }
                for (int i = 0; i < DronePickDeck.Cards; i++)
                {
                    Rect card = rig.PixelRect(view.Row(i));
                    foreach (var t in new[] { view.Name(i), view.Body(i) })
                    {
                        Rect tr = rig.PixelRect(t.rectTransform);
                        if (tr.xMin < card.xMin - 1f || tr.xMax > card.xMax + 1f || tr.yMin < card.yMin - 1f || tr.yMax > card.yMax + 1f) pickWhy = "card " + i + ": \"" + t.text + "\" leaves its card";
                    }
                    if (!ThemedButton.IsThemed(view.RowPlate(i), view.Name(i))) pickWhy = "card " + i + " is not the themed plate and label";
                }
                Rect rb = rig.PixelRect(view.RerollBox);
                foreach (var g in new Graphic[] { view.RerollLabel, view.RerollPauseIcon, view.RerollPauses, view.RerollCost, view.RerollIcon })
                {
                    Rect gr = rig.PixelRect(g.rectTransform);
                    if (gr.xMin < rb.xMin - 1f || gr.xMax > rb.xMax + 1f || gr.yMin < rb.yMin - 1f || gr.yMax > rb.yMax + 1f) pickWhy = "the reroll button's " + g.name + " leaves the button";
                }
                if (!ThemedButton.IsThemed(view.RerollPlate, view.RerollLabel) || view.RerollIcon.sprite != StarDustArt.Get(DustSize.Large) || view.RerollCost.text != "61440" ||
                    view.RerollPauseIcon.sprite == null || view.RerollPauseIcon.sprite != DronePickView.PauseBars() || !view.RerollPauseIcon.sprite.name.StartsWith("pausedGlow") ||
                    Mathf.Abs(view.RerollPauseIcon.rectTransform.rect.height - view.RerollIcon.rectTransform.rect.height * DronePickView.PauseBarsScale) > .01f || view.RerollPauseIcon.color.a != view.RerollIcon.color.a || view.RerollPauses.text != "1")
                    pickWhy = "REROLL is not the themed button with the PAUSED red bars and 1, the star dust icon and its cost, the two icons the same size and shade";
                // the pieces sit left to right without touching: REROLL, the pause and its 1, the dust and its cost
                // (the bars' sprite is padded: what is DRAWN of it is what must not touch its neighbours, as StatusStripClear reads the board's icons)
                Rect barsBox = rig.PixelRect(view.RerollPauseIcon.rectTransform), drawnShare = ScoreHud.DrawnShare(view.RerollPauseIcon.sprite);
                Rect barsDrawn = new Rect(barsBox.x + drawnShare.x * barsBox.width, barsBox.y + drawnShare.y * barsBox.height, drawnShare.width * barsBox.width, drawnShare.height * barsBox.height);
                Rect dustBox = rig.PixelRect(view.RerollIcon.rectTransform);
                if (barsDrawn.height < dustBox.height * .7f || barsDrawn.height > dustBox.height * 1.3f) pickWhy = "the pause bars are drawn " + barsDrawn.height.ToString("0") + " px tall beside a " + dustBox.height.ToString("0") + " px dust icon";
                Rect[] pieces = { rig.PixelRect(view.RerollLabel.rectTransform), barsDrawn, rig.PixelRect(view.RerollPauses.rectTransform),
                                  rig.PixelRect(view.RerollIcon.rectTransform), rig.PixelRect(view.RerollCost.rectTransform) };
                for (int k = 1; k < pieces.Length; k++) if (pieces[k].xMin < pieces[k - 1].xMax - .5f) pickWhy = "the reroll button's pieces overlap (" + k + ")";
            };
            var pick = ScreenFitRunner.Run(Screen("dust-level-pick", true, null, WorstCards(), true, 61440), device, null, 0);   // (the 13th reroll's cost: five digits)
            ScreenFitRunner.Inspect = null;
            Check(device.id + ": the pick's cards, heading and REROLL button are inside the safe area and clear of each other; with the longest title, line and fusion every line of type is whole, inside its card or button, at 16 or more, on the themed plates; REROLL shows the pause icon with 1 and the dust icon with a five-digit cost, nothing touching" + (pickWhy != null ? " -- " + pickWhy : "") +
                  (pick.error != null ? " -- " + pick.error : ""), pickWhy == null && pick.error == null);
        }
        ScreenFitScreens.ForgetStripChecks();
        RunLevel.ForceForTests = false;
        // flag off: the board carries no bar at all
        bool none = true;
        ScreenFitRunner.Inspect = (rig, screen) => none = Object.FindFirstObjectByType<LevelBarHud>() == null;
        ScreenFitRunner.Run(ScreenFitScreens.Find("game-paused"), FitDevice.All[0], null, 0);
        ScreenFitRunner.Inspect = null;
        ScreenFitScreens.ForgetStripChecks();
        Check("flag off: the board has no level bar or LV plate (it is exactly the board as before)", none);
    }

    // ---- 10. stills ------------------------------------------------------------------------------------------------------------

    static void Stills(string dir)
    {
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("pixel-8") ?? FitDevice.All[0];
        foreach (var d in FitDevice.All) if (d.w == 1080 && d.h == 2400) { device = d; break; }
        RunLevel.ForceForTests = false;
        ScreenFitRunner.Run(ScreenFitScreens.Find("game-paused"), device, Path.Combine(dir, "dust-levelup-board-BEFORE-flag-off.png"), 1600);
        RunLevel.ForceForTests = true;
        SetLevel(4, 11);
        ScreenFitRunner.Run(Screen("dust-level-board", false), device, Path.Combine(dir, "dust-levelup-board-AFTER-level-bar-LV4.png"), 1600);
        // the bar on its own: partly filled, and the moment it fills and levels up (the flash and the plate's punch), on a
        // tall phone and on the narrowest device
        foreach (var d in new[] { device, FitDevice.Find("and-480x854") })
        {
            if (d == null) continue;
            SetLevel(3, 8);
            ScreenFitRunner.Run(Screen("dust-level-board", false), d, Path.Combine(dir, "bar-" + d.id + "-1-partly-filled.png"), 1600);
            SetLevel(3, RunLevel.Need(3) - 1);
            ScreenFitRunner.Run(Screen("dust-level-board", false), d, Path.Combine(dir, "bar-" + d.id + "-2-nearly-full.png"), 1600);
            SetLevel(4, 0);
            ScreenFitRunner.Run(Screen("dust-level-board", false, rig =>
            {
                var bar = Object.FindFirstObjectByType<LevelBarHud>();
                RunLevel.LevelledAt = 100f;
                if (bar != null) bar.Refresh(100.08f, true);
            }), d, Path.Combine(dir, "bar-" + d.id + "-3-level-up-flash.png"), 1600);
        }
        SetLevel(4, 2);
        ScreenFitRunner.Run(Screen("dust-level-pick", true, null, WorstCards(), false, 240), FitDevice.Find("and-480x854") ?? device, Path.Combine(dir, "dust-levelup-pick-worst-case-longest-text-480x854-reroll-greyed.png"), 1708);
        ScreenFitRunner.Run(Screen("dust-level-pick", true, null, null, true, 480), FitDevice.Find("and-480x854") ?? device, Path.Combine(dir, "dust-levelup-reroll-480x854-pause-plus-dust-480.png"), 1708);
        ScreenFitRunner.Run(Screen("dust-level-pick", true, null, null, false, 15, 0), device, Path.Combine(dir, "dust-levelup-reroll-greyed-no-pauses.png"), 1600);
        ScreenFitRunner.Run(Screen("dust-level-pick", true), device, Path.Combine(dir, "dust-levelup-pick-1-of-3-card-screen.png"), 1600);
        SetLevel(3, 5);
        ScreenFitRunner.Run(Screen("dust-level-chest", false, rig =>
        {
            // an elite's drop: its three 5s and the chest; beside it, for size, a boss's vault and an ordinary cluster
            Rect view = rig.WorldView;
            Sprite("DronePicks/chest", new Vector3(-.9f, view.center.y + 1.2f, 0f), DroneChestPickup.ChestUnits);
            Sprite("DronePicks/vault", new Vector3(1.0f, view.center.y + 1.3f, 0f), DroneChestPickup.VaultUnits);
            for (int i = 0; i < 3; i++) Dust(DustSize.Large, new Vector3(-.9f, view.center.y + 1.2f, 0f) + Quaternion.Euler(0f, 0f, 120f * i + 30f) * Vector3.up * .55f);
            Dust(DustSize.Small, new Vector3(-.2f, view.center.y - .2f, 0f));
            Dust(DustSize.Small, new Vector3(.9f, view.center.y - .5f, 0f));
            Dust(DustSize.Medium, new Vector3(1.25f, view.center.y - .3f, 0f));
        }), device, Path.Combine(dir, "dust-levelup-elite-chest-and-boss-vault-in-world.png"), 1600);
        // the board's pause count with its icon (the PAUSED red bars), at a few counts; flag off: the board every player has
        RunLevel.ForceForTests = false;
        foreach (int pauses in new[] { 5, 3, 1, 0 })
        {
            int n = pauses;
            ScreenFitRunner.Run(new FitScreen
            {
                id = "board-pauses-" + n, scene = ScreenFitScreens.Find("game-paused").scene, title = "board", gameplayView = true, fullBleed = true,
                stage = rig =>
                {
                    ScreenFitScreens.Find("game-paused").stage(rig);
                    score.pauseCounter = n;
                    var styler = Object.FindFirstObjectByType<HudStyler>();
                    var hud = styler != null ? styler.GetComponent<ScoreHud>() : null;
                    if (hud != null) { hud.TickStatus(15.5f); Canvas.ForceUpdateCanvases(); hud.TickStatus(16f); }
                },
            }, device, Path.Combine(dir, "board-pause-count-" + n + ".png"), 1600);
        }
        RunLevel.ForceForTests = true;
        // a busy moment: five enemies, two rocks and an elite destroyed at once, each dropping its real cluster where it died
        SetLevel(5, 40);
        ScreenFitRunner.Run(Screen("dust-level-busy", false, rig =>
        {
            var pausedIcon = SceneUtil.FindAny("paused");
            if (pausedIcon != null) pausedIcon.SetActive(false);
            Rect view = rig.WorldView;
            float cy = view.center.y;
            DustDrops.PourOverride = (sz, at, l) => Dust(sz, at + (Vector3)l.land);   // (where each piece settles)
            DustDrops.BitOverride = (q, at, l) => Bit(q, at + (Vector3)l.land);
            DustDrops.Roll = Seeded(5);
            var killed = new List<GameObject>();
            foreach (var at in new[] { new Vector3(-1.5f, cy + 2.2f), new Vector3(.2f, cy + 2.7f), new Vector3(1.5f, cy + 1.6f), new Vector3(-.7f, cy + .9f), new Vector3(1f, cy + .1f) })
            { var e = Thing("enemyShip", "Enimey"); e.transform.position = at; killed.Add(e); DustDrops.OnEnemyKilled(e); }
            foreach (var at in new[] { new Vector3(-1.7f, cy - .3f), new Vector3(.1f, cy + 1.7f) })
            { var r = Thing("rock", "Astr"); r.transform.position = at; killed.Add(r); DustDrops.OnEnemyKilled(r); }
            DustDrops.OnEliteKilled(new Vector3(-.4f, cy - 1.3f, 0f));
            DustDrops.PourOverride = null; DustDrops.BitOverride = null; DustDrops.Roll = null;
            foreach (var g in killed) Object.DestroyImmediate(g);
        }), device, Path.Combine(dir, "dust-levelup-busy-kill-moment-denser-drops.png"), 1600);
        // the pour, frame by frame: an ordinary kill, an elite and a boss, every 50 ms
        {
            string pourDir = Path.Combine(dir, "pour-frames");
            Directory.CreateDirectory(pourDir);
            int pf = 0;
            for (float t = 0f; t <= 1.851f; t += .05f, pf++)
            {
                float at = t;
                ScreenFitRunner.Run(Screen("dust-level-pour", false, rig =>
                {
                    var pausedIcon = SceneUtil.FindAny("paused");
                    if (pausedIcon != null) pausedIcon.SetActive(false);
                    float cy = rig.WorldView.center.y;
                    DustDrops.Roll = Seeded(8);
                    DustDrops.PourOverride = (sz, death, l) =>
                    {
                        float k = DustPour.Scale(l, at);
                        if (k <= 0f) return;
                        if (DustPour.Airborne(l, at) && at - l.delay > DustPour.GhostLag)
                        {
                            var ghost = Dust(sz, death + (Vector3)DustPour.Offset(l, at - DustPour.GhostLag));
                            var gs = ghost.GetComponent<SpriteRenderer>(); var gc = gs.color; gc.a = .45f; gs.color = gc; gs.sortingOrder = 7;
                        }
                        var piece = Dust(sz, death + (Vector3)DustPour.Offset(l, at));
                        piece.transform.localScale *= k;
                        piece.transform.localRotation = Quaternion.Euler(0f, 0f, DustPour.Angle(l, at));
                    };
                    DustDrops.BitOverride = (q, death, l) =>
                    {
                        float k = DustPour.Scale(l, at);
                        if (k <= 0f) return;
                        var piece = Bit(q, death + (Vector3)DustPour.Offset(l, at));
                        piece.transform.localScale *= k;
                        piece.transform.localRotation = Quaternion.Euler(0f, 0f, DustPour.Angle(l, at));
                    };
                    var e = Thing("enemyShip", "Enimey"); e.transform.position = new Vector3(-1.55f, cy + 1.9f, 0f);
                    DustDrops.OnEnemyKilled(e);
                    DustDrops.OnEliteKilled(new Vector3(1.3f, cy + 1.7f, 0f));
                    DustDrops.OnBossDestroyed(new Vector3(0f, cy - 1.1f, 0f));
                    DustDrops.PourOverride = null; DustDrops.BitOverride = null; DustDrops.Roll = null;
                    Object.DestroyImmediate(e);
                }), device, Path.Combine(pourDir, "p_" + pf.ToString("00") + ".png"), 1600);
            }
        }
        // the opening, frame by frame (both boxes side by side, enlarged): every 50 ms to the end of the longer one
        string framesDir = Path.Combine(dir, "opening-frames");
        Directory.CreateDirectory(framesDir);
        float longest = Mathf.Max(DroneChestOpening.ChestStyle.Total, DroneChestOpening.VaultStyle.Total);
        int frame = 0;
        for (float t = 0f; t <= longest + .051f; t += .05f, frame++)
        {
            float at = t;
            ScreenFitRunner.Run(Screen("dust-level-opening", false, rig =>
            {
                // (the staged screen's PAUSED label is the still's own: in a run an opening or a pick never shows it)
                var pausedIcon = SceneUtil.FindAny("paused");
                if (pausedIcon != null) pausedIcon.SetActive(false);
                Rect view = rig.WorldView;
                DroneChestOpening.Build(PickSource.EliteChest, new Vector3(-1.15f, view.center.y + 1.2f, 0f), 1.7f).Pose(at);
                DroneChestOpening.Build(PickSource.BossVault, new Vector3(1.05f, view.center.y + 1.2f, 0f), 1.9f).Pose(at);
                DroneChestOpening.Build(PickSource.EliteChest, new Vector3(-1.15f, view.center.y - 1.3f, 0f), DroneChestPickup.ChestUnits).Pose(at);
                DroneChestOpening.Build(PickSource.BossVault, new Vector3(1.05f, view.center.y - 1.3f, 0f), DroneChestPickup.VaultUnits).Pose(at);
            }), device, Path.Combine(framesDir, "f_" + frame.ToString("00") + ".png"), 2400);
        }
        RunLevel.ForceForTests = false;
        ScreenFitScreens.ForgetStripChecks();
        Debug.Log("[DUSTLEVEL] stills written to " + dir);
    }

    static void Sprite(string path, Vector3 at, float units)
    {
        var go = new GameObject("~still", typeof(SpriteRenderer));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>(path);
        sr.sortingOrder = 9;
        go.transform.position = at;
        if (sr.sprite != null) go.transform.localScale = Vector3.one * units / sr.sprite.bounds.size.x;
    }

    // A staged fraction (1 / 2 / 3 quarters), at the small star's own size a pixel.
    static GameObject Bit(int quarters, Vector3 at)
    {
        var go = new GameObject("~bit", typeof(SpriteRenderer));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = DustBitPickup.Art(quarters);
        sr.sortingOrder = 8;
        go.transform.position = at;
        var one = StarDustArt.Get(DustSize.Small);
        if (sr.sprite != null && one != null) go.transform.localScale = Vector3.one * (.24f / one.bounds.size.x);
        return go;
    }

    static GameObject Dust(DustSize size, Vector3 at)
    {
        var go = new GameObject("~dust", typeof(SpriteRenderer));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = StarDustArt.Get(size);
        sr.sortingOrder = 8;
        go.transform.position = at;
        // (staged at about the pickups' in-run sizes)
        float units = size == DustSize.Large ? .40f : size == DustSize.Medium ? .32f : .24f;
        if (sr.sprite != null) go.transform.localScale = Vector3.one * units / sr.sprite.bounds.size.x;
        return go;
    }
}
