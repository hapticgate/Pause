using System.Collections.Generic;
using UnityEditor.SceneManagement;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// The star-dust boosters (Boosters, HazardClear, BoosterHud / BoosterHudSource):
//   1  the pure stacking rule (booster + rewarded ad capped at 3x)
//   2  PRICES: simulated typical dust in 10 minutes of play; the multiplier's extra dust over one purchase (5 minutes) stays under 70% of its price
//   3  buying: pay once, extension, limits, restart safety, no buying inside a run
//   4  the clock: ticks only on unfrozen real-run frames; practice runs never tick or multiply
//   5  what it multiplies (pickups, rewards, flight) and what it must not (claims, purchases, score, leaderboard dust)
//   6  hazard clear: what it removes, what it leaves, and that it pays no score, kills, dust or achievements
//   6b the AUTOMATIC save: a hit that would cost a heart spends a charge instead (collisionDetection), never when nothing was lost
//   7  cloud save: capture / apply round trip and the merge rules
//   8  the active-booster column (not a control): its slots on every ScreenFit device never meet the HUD, the Shop icons
//      drawn crisp, countdowns frozen with the world, icons come and go as boosters start / run out / are switched off
//   9  homing atoms: buying (1,000, 5 minutes, the hour cap), the clock, the cloud counters, and the flight itself --
//      a still ship is reached, a late side-step or a teleport makes it miss, a miss is final, star dust never homes
//   10 the Shop's ON/OFF switch: off freezes the time left and stops every effect, survives a restart, on resumes, buying switches on;
//      Hazard Clear off never auto-fires
//   11 legacy 10-minute purchases keep their 10 minutes next to the new 5-minute ones (prefs and cloud)
//   13 ATOM RUSH (500 dust, a charge spent when a real run starts): shop entry, buying, per-run use only, consumption, cloud counters, the HUD indicator
//   12 the read-only API the HUD reads (IsTimed / Owns / IsOn / IsActive / SecondsLeft / ChargesLeft / Changed)
//   14..17 CHEST HAUL and RARE FINDS: the charges (as Atom Rush), the box counts and the rarity odds over many rolls (alone and
//      together, unchanged without them), the prices and the Shop's odds view
public static class BoostersTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BOOSTERS] PASS  " : "[BOOSTERS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly string[] Keys = Boosters.AllKeys;

    static void Reset(float dust)
    {
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, dust);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Boosters.AdDoubled = false;
        Boosters.TestDelta = null;
        Boosters.Reload();
        Boosters.ResetRun();
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Stacking();
            Prices();
            Buying();
            Clock();
            Multiplies();
            Clearing();
            AutoSave();
            Cloud();
            Control();
            Homing();
            Switch();
            Legacy();
            ReadApi();
            AtomRush();
            ChestBoostCharges();
            ChestBoostCounts();
            ChestBoostRarity();
            ChestBoostShop();
        }
        finally
        {
            TouchInput.PressedOverride = null;
            Boosters.TestDelta = null;
            Boosters.AdDoubled = false;
            moveItemEnmInStrightLine.HomingTargetOverride = null;
            startMenu.youAreInTutorial = false;
            buttonClicks.playerDied = false;
            DronePicks.Roll = null;
            RunLevel.ForceForTests = false;
            RandomMode.InRun = false;
            Boosters.ResetRun();
            RunScore.EndRun(RunScore.RunId);
            StarDustLedger.EndRun(StarDustLedger.RunId);
            foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
            Boosters.Reload();
        }
        Debug.Log("[BOOSTERS] failures: " + fails);
        return fails;
    }

    // ---- 1 ----
    static void Stacking()
    {
        Check("multiplier: none 1x, booster 2x, ad 2x, both 3x (never 4x)",
              Boosters.DustMultiplier(false, false) == 1f && Boosters.DustMultiplier(true, false) == 2f &&
              Boosters.DustMultiplier(false, true) == 2f && Boosters.DustMultiplier(true, true) == 3f);
        Check("the cap is 3", Boosters.MaxDustMultiplier == 3f);
    }

    // ---- 2 ----
    // Same model as DustEconomyTest.Run: levels of 120 s at 60 fps, speed .10 -> .33, seeded pickup / kill / elite counts.
    static float SimulatedDust(int seed, int worlds)
    {
        var rng = new System.Random(seed);
        float total = 0f;
        const float dt = 1f / 60f;
        for (int w = 0; w < worlds; w++)
        {
            for (int f = 0; f < 120 * 60; f++) total += ScoreRules.FlightDust(.10f + .23f * f / (120f * 60f), dt);
            int small = rng.Next(45, 80), large = rng.Next(8, 18), blue = rng.Next(0, 3), kills = rng.Next(25, 55), elites = rng.Next(0, 2);
            total += small * .5f + large * 1f + blue * 2f;                       // pickups: full value
            total += kills * ScoreRules.RewardDust(.12f);                       // kill crumbs
            total += elites * ScoreRules.RewardDust(ScoreRules.EliteDownDust);  // elites
        }
        return total;   // the end-of-run score bonus is excluded: the booster does not multiply it
    }

    static void Prices()
    {
        float sum = 0f;
        const int seeds = 12;
        for (int s = 1; s <= seeds; s++) sum += SimulatedDust(s * 7919 + 5, 5);   // 5 levels x 120 s = 10 minutes
        float per10 = sum / seeds;
        float extra = per10 * (Boosters.DustBoosterSeconds / 600f) * (Boosters.DustMultiplier(true, false) - 1f);   // what the doubling adds over one purchase
        float flawless = extra * 1.35f;                                                // adaptive difficulty's best case (docs/adaptive-difficulty.md)
        float cap = Boosters.MaxPaybackShare * Boosters.DustBoosterPrice;
        Debug.Log(string.Format("[BOOSTERS] 10 min of play: {0:F0} dust; one purchase of x2 adds {1:F0} ({2:P0} of the {3:F0} price); flawless {4:F0} ({5:P0})",
            per10, extra, extra / Boosters.DustBoosterPrice, Boosters.DustBoosterPrice, flawless, flawless / Boosters.DustBoosterPrice));
        Check("the dust multiplier pays back less than 70% of its price over one purchase (typical)", extra < cap);
        Check("... and also for a flawless run (x1.35 income)", flawless < cap);
        Check("the multiplier is a net cost: the extra never reaches the price", flawless < Boosters.DustBoosterPrice);

        float run = 0f;
        for (int s = 1; s <= seeds; s++) run += SimulatedDust(s * 104729 + 3, 4);
        run /= seeds;
        Debug.Log("[BOOSTERS] a typical 4-level run earns " + run.ToString("F0") + " dust; a hazard clear costs " + Boosters.HazardClearPrice);
        Check("a hazard clear costs about one typical run's earnings (0.5x to 1.5x)", Boosters.HazardClearPrice > .5f * run && Boosters.HazardClearPrice < 1.5f * run);
        Check("prices sit far under a ship (Gold Warden 12,000)", Boosters.DustBoosterPrice * 10f < 12000f);
        Check("5 minutes per purchase (Dust x2 and Homing Atoms)", Boosters.DustBoosterSeconds == 300f && Boosters.HomingSeconds == 300f);
    }

    // ---- 3 ----
    static void Buying()
    {
        Reset(1000f);
        var r = Boosters.BuyDustBooster();
        Check("buying the multiplier takes the price once and adds 5 minutes",
              r == Boosters.BuyResult.Bought && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 1000f - Boosters.DustBoosterPrice) &&
              Boosters.BoughtDust == 1 && Mathf.Approximately(Boosters.RemainingSeconds, 300f) && Boosters.DustActive && Boosters.AnyActive);
        Boosters.Reload();   // a restart right after the purchase
        Check("a restart keeps it: same balance, same time, no second charge",
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 400f) && Boosters.BoughtDust == 1 && Mathf.Approximately(Boosters.RemainingSeconds, 300f));
        Check("not enough dust: nothing changes", Boosters.BuyDustBooster() == Boosters.BuyResult.NotEnoughDust &&
              PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey) == 400f && Boosters.BoughtDust == 1 && !Boosters.CanBuy(Boosters.Kind.DustMultiplier));

        Reset(10000f);
        Boosters.BuyDustBooster();
        Boosters.TestDelta = 100f;
        PlayerPrefs.SetInt(Boosters.DustUsedMsKey, 100000);   // 100 s spent
        Boosters.Reload();
        Boosters.BuyDustBooster();
        Check("buying while active stacks: 200 s left + 300 s = 500 s", Mathf.Approximately(Boosters.RemainingSeconds, 500f) && Boosters.BoughtDust == 2);
        Reset(100000f);
        int ok = 0;
        while (Boosters.BuyDustBooster() == Boosters.BuyResult.Bought && ok < 20) ok++;
        Check("stored time stops at an hour (12 purchases)", ok == 12 && Mathf.Approximately(Boosters.RemainingSeconds, Boosters.MaxStoredSeconds));

        Reset(5000f);
        Check("a hazard charge costs 200 and is held", Boosters.BuyHazardClear() == Boosters.BuyResult.Bought && Boosters.ClearCharges == 1 &&
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 5000f - Boosters.HazardClearPrice));
        Check("holding charges does NOT count as an active booster (ads stay on)", !Boosters.AnyActive);
        Boosters.Reload();
        Check("charges survive a restart", Boosters.ClearCharges == 1);
        Reset(100000f);
        int bought = 0;
        while (Boosters.BuyHazardClear() == Boosters.BuyResult.Bought && bought < 30) bought++;
        Check("at most 9 charges are held", bought == Boosters.MaxClearCharges && Boosters.ClearCharges == 9);

        Reset(5000f);
        StarDustLedger.BeginRun(true);
        Check("no buying inside a run", Boosters.BuyDustBooster() == Boosters.BuyResult.RunInProgress && Boosters.BuyHazardClear() == Boosters.BuyResult.RunInProgress);
        StarDustLedger.EndRun(StarDustLedger.RunId);

        Reset(5000f);
        Check("shop API: names, text and prices", Boosters.Name(Boosters.Kind.DustMultiplier).Length > 0 && Boosters.Description(Boosters.Kind.HazardClear).Length > 0 &&
              Boosters.Price(Boosters.Kind.DustMultiplier) == Boosters.DustBoosterPrice && Boosters.Status(Boosters.Kind.DustMultiplier) == "" &&
              Boosters.Buy(Boosters.Kind.DustMultiplier) == Boosters.BuyResult.Bought && Boosters.Status(Boosters.Kind.DustMultiplier) == "5:00 left");
    }

    static score MakeScore()
    {
        var go = new GameObject("~BoostersScore");
        var s = go.AddComponent<score>();
        s.speedValue = new GameObject("s").AddComponent<Text>();
        s.pauseCounterText = new GameObject("p").AddComponent<Text>();
        return s;
    }

    static score BeginRealRun(float dust)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, dust);
        var s = MakeScore();
        s.SendMessage("Awake");
        s.SendMessage("Start");
        return s;
    }

    static void EndRun(score s)
    {
        Object.DestroyImmediate(s.gameObject);
        StarDustLedger.EndRun(StarDustLedger.RunId);
    }

    // ---- 4 ----
    static void Clock()
    {
        Reset(5000f);
        Boosters.BuyDustBooster();
        var s = BeginRealRun(5000f);
        Boosters.TestDelta = 1f;
        score.pauseCounter = 5;
        TouchInput.PressedOverride = () => false;   // the finger is up: the world is frozen
        for (int i = 0; i < 5; i++) s.SendMessage("Update");
        Check("a frozen run (finger up, pauses left) does not spend the clock", Mathf.Approximately(Boosters.RemainingSeconds, 300f));
        TouchInput.PressedOverride = () => true;
        buttonClicks.playerDied = true;
        s.SendMessage("Update");
        buttonClicks.playerDied = false;
        Check("a dead player does not spend it", Mathf.Approximately(Boosters.RemainingSeconds, 300f));
        s.SendMessage("Update");
        s.SendMessage("Update");
        Check("running frames spend it (1 s each in this test): 298 s left", Mathf.Approximately(Boosters.RemainingSeconds, 298f));
        Boosters.TestDelta = 10000f;
        s.SendMessage("Update");
        Check("it never goes below zero and then the booster is off", Boosters.RemainingSeconds == 0f && !Boosters.DustActive && !Boosters.AnyActive);
        Check("what it spent is in the prefs (restart-proof)", PlayerPrefs.GetInt(Boosters.DustUsedMsKey) == 300000);
        TouchInput.PressedOverride = null;
        EndRun(s);

        // the menu: no run, no ticking
        Reset(5000f);
        Boosters.BuyDustBooster();
        Boosters.TestDelta = 1f;
        Check("no run, no ticking (Tick is only called by a running real run)", Mathf.Approximately(Boosters.RemainingSeconds, 300f));

        // practice run: never ticks, never multiplies
        Reset(5000f);
        Boosters.BuyDustBooster();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PlayerPrefs.SetString("HasDoneTut", "false");
        startMenu.youAreInTutorial = false;
        s = MakeScore();
        s.SendMessage("Awake");
        s.SendMessage("Start");
        Boosters.TestDelta = 1f;
        TouchInput.PressedOverride = () => true;
        s.SendMessage("Update");
        score.AwardStarDust(1f);
        Check("a practice (tutorial) run neither ticks nor multiplies", Mathf.Approximately(Boosters.RemainingSeconds, 300f) &&
              score.tutorialCurrency >= 1f && score.tutorialCurrency < 1.5f);
        Check("... the multiplier reads 1 there", Boosters.RunDustMultiplier == 1f);
        TouchInput.PressedOverride = null;
        EndRun(s);
        PlayerPrefs.SetString("HasDoneTut", "true");
    }

    // ---- 5 ----
    static void Multiplies()
    {
        Reset(5000f);
        var s = BeginRealRun(5000f);
        score.AwardStarDust(1f);
        float plain = StarDustLedger.Earned;
        Boosters.BuyDustBooster();   // refused inside a run: give the time by prefs instead
        PlayerPrefs.SetInt(Boosters.DustBoughtKey, 1);
        Boosters.Reload();
        Boosters.ResetRun();
        float before = StarDustLedger.Earned;
        score.AwardStarDust(1f);
        float rewards = StarDustLedger.Earned;
        score.AwardRewardDust(15f);
        float afterElite = StarDustLedger.Earned;
        Check("without the booster a pickup pays 1 (" + plain + ")", Mathf.Approximately(plain, 1f));
        Check("with it a pickup pays 2", Mathf.Approximately(rewards - before, 2f));
        Check("with it an elite reward pays 2 x 9", Mathf.Approximately(afterElite - rewards, 18f));
        Check("the run knows what the booster added (for the ad and the leaderboard)", Mathf.Approximately(Boosters.RunBoostExtra, 1f + 9f));
        Check("leaderboard dust excludes it", Mathf.Approximately(Boosters.RankedDust(StarDustLedger.Earned), StarDustLedger.Earned - 10f));

        float b2 = StarDustLedger.Earned;
        Boosters.AdDoubled = true;
        score.AwardStarDust(1f);
        Check("booster + rewarded ad pays 3x, not 4x", Mathf.Approximately(StarDustLedger.Earned - b2, 3f));
        Boosters.AdDoubled = false;

        float bal = StarDustLedger.Balance;
        StarDustLedger.Grant(5f);
        Check("a claim (achievement / Atlas Log) is never multiplied", Mathf.Approximately(StarDustLedger.Balance - bal, 5f));

        // score
        int scoreBefore = (int)RunScore.Total;
        score.AwardStarDust(100f);
        Check("dust never changes the run score", (int)RunScore.Total == scoreBefore);
        string logic = System.IO.File.ReadAllText("Assets/Scripts/Core/score.cs");
        Check("the dust multiplier is applied in exactly the dust paths (pickup/reward, flight)", logic.Split(new[] { "Boosters.ApplyToAward" }, System.StringSplitOptions.None).Length - 1 == 2);
        string lb = System.IO.File.ReadAllText("Assets/Scripts/Core/Leaderboards/LeaderboardRunTracker.cs");
        Check("the leaderboard tracker reads un-boosted dust", lb.Contains("Boosters.RankedDust(StarDustLedger.Earned)"));
        EndRun(s);
        PlayerPrefs.SetInt(Boosters.DustBoughtKey, 0);
    }

    class FakeAttackTarget : MonoBehaviour, IShipAttackTarget
    {
        public void TakeShipAttack(int ship, float weight, Vector3 at) { }
    }

    static GameObject Body(string name, string tag, Vector3 at)
    {
        var go = new GameObject(name);
        go.tag = tag;
        go.transform.position = at;
        ClearTarget.Ensure(go);
        return go;
    }

    // ---- 6 ----
    static void Clearing()
    {
        Reset(5000f);
        Boosters.BuyHazardClear();
        var s = BeginRealRun(5000f);
        HazardClear.BeginRun();
        var enemy = Body("Fighter", "Enimey", new Vector3(0f, 1f, 0f));
        var mine = Body("RailMine", "Enimey", new Vector3(1f, 2f, 0f));
        var rock = Body("Rock", "Astr", new Vector3(-1f, 0f, 0f));
        var boss = Body("Boss_Body", "Enimey", new Vector3(0f, 3f, 0f));
        var armoured = Body("Armoured", "Enimey", new Vector3(2f, 3f, 0f));
        armoured.AddComponent<FakeAttackTarget>();
        var pickup = Body("Star", "pickUp", new Vector3(0f, -1f, 0f));
        Check("clearable: ordinary bodies and rocks; not a boss part, an attack target or a pickup",
              HazardClear.IsClearable(enemy.GetComponent<ClearTarget>()) && HazardClear.IsClearable(mine.GetComponent<ClearTarget>()) &&
              HazardClear.IsClearable(rock.GetComponent<ClearTarget>()) && !HazardClear.IsClearable(boss.GetComponent<ClearTarget>()) &&
              !HazardClear.IsClearable(armoured.GetComponent<ClearTarget>()) && !HazardClear.IsClearable(pickup.GetComponent<ClearTarget>()));

        int scoreBefore = (int)RunScore.Total, killsBefore = RunScore.Parts.killCount, chainBefore = RunScore.Chain;
        float earnedBefore = StarDustLedger.Earned;
        int pickupsBefore = score.dustPickups;
        Check("a charge is held and the clear is allowed", Boosters.ClearCharges == 1 && HazardClear.BlockedBy() == HazardClear.Block.None);
        bool fired = HazardClear.AutoSave(Vector3.zero);
        Check("it fires and removes the three bodies", fired && HazardClear.LastBodies == 3 && enemy == null && mine == null && rock == null);
        Check("... leaving the boss part, the attack target and the pickup", boss != null && armoured != null && pickup != null);
        Check("... and spends the charge", Boosters.ClearCharges == 0 && Boosters.UsedClear == 1 && HazardClear.UsedThisRun == 1);
        Check("NO credit: score, kills, chain, dust, pickups unchanged",
              (int)RunScore.Total == scoreBefore && RunScore.Parts.killCount == killsBefore && RunScore.Chain == chainBefore &&
              Mathf.Approximately(StarDustLedger.Earned, earnedBefore) && score.dustPickups == pickupsBefore);
        string src = System.IO.File.ReadAllText("Assets/Scripts/Boosters/HazardClear.cs");
        string code = string.Join("\n", System.Array.FindAll(src.Split('\n'), l => !l.TrimStart().StartsWith("//")));
        Check("the clear's code never calls a kill award, score, atlas log or achievement path",
              !code.Contains("AwardDestroyedTarget") && !code.Contains("RunScore.") && !code.Contains("AtlasLog.") && !code.Contains("AchievementTracker") && !code.Contains("AwardStarDust"));
        Check("the run still counts (a clear changes no run flag)", RunScore.Scoring && RunScore.SavesBest);

        PlayerPrefs.SetInt(Boosters.ClearBoughtKey, 2);   // a second charge (buying is refused inside a run)
        Boosters.Reload();
        Check("no cooldown: with i-frames guarding the repeat, a held charge is never refused (Block.None)", HazardClear.BlockedBy() == HazardClear.Block.None && Boosters.ClearCharges == 1);
        Object.DestroyImmediate(boss); Object.DestroyImmediate(armoured); Object.DestroyImmediate(pickup);

        HazardClear.BeginRun();
        buttonClicks.playerDied = true;
        Check("blocked when dead", HazardClear.BlockedBy() == HazardClear.Block.Dead);
        buttonClicks.playerDied = false;
        PlayerPrefs.SetInt(Boosters.ClearUsedKey, 2);
        Boosters.Reload();
        HazardClear.BeginRun();
        Check("no charge, no clear", HazardClear.BlockedBy() == HazardClear.Block.NoCharge);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        Check("developer mode grants nothing: no charge, no clear, nothing spent", HazardClear.BlockedBy() == HazardClear.Block.NoCharge && !Boosters.ClearAvailable && !Boosters.ConsumeClear() && Boosters.UsedClear == 2);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        EndRun(s);

        // the tutorial / practice
        PlayerPrefs.SetString("HasDoneTut", "false");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        s = MakeScore();
        s.SendMessage("Awake");
        s.SendMessage("Start");
        PlayerPrefs.SetInt(Boosters.ClearBoughtKey, 3);
        Boosters.Reload();
        Check("not in practice runs", HazardClear.BlockedBy() == HazardClear.Block.NotInRun);
        EndRun(s);
        PlayerPrefs.SetString("HasDoneTut", "true");
    }

    // ---- 7 ----
    static void Cloud()
    {
        Reset(900f);
        PlayerPrefs.SetInt(Boosters.DustBoughtKey, 2);
        PlayerPrefs.SetInt(Boosters.DustUsedMsKey, 123456);
        PlayerPrefs.SetInt(Boosters.ClearBoughtKey, 4);
        PlayerPrefs.SetInt(Boosters.ClearUsedKey, 1);
        Boosters.Reload();
        var snap = ProgressSnapshot.Capture(1000);
        Check("capture reads the counters (new purchases in the 5-minute field)", snap.boostDustBought5m == 2 && snap.boostDustBought == 0 && snap.boostDustUsedMs == 123456 && snap.boostClearBought == 4 && snap.boostClearUsed == 1 && snap.HasProgress());
        ProgressSnapshot parsed;
        Check("they survive the JSON", ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok &&
              parsed.boostDustBought5m == 2 && parsed.boostDustUsedMs == 123456 && parsed.boostClearBought == 4 && parsed.boostClearUsed == 1);
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        parsed.Apply();
        Check("apply writes them back and reloads the cache", Boosters.BoughtDust == 2 && Boosters.UsedMs == 123456 && Boosters.ClearCharges == 3 &&
              Mathf.Approximately(Boosters.RemainingSeconds, 600f - 123.456f));

        var a = new ProgressSnapshot { savedAtUtc = 2000, currency = 500f, boostDustBought = 2, boostDustUsedMs = 100000, boostClearBought = 3, boostClearUsed = 1 };
        var b = new ProgressSnapshot { savedAtUtc = 1000, currency = 300f, boostDustBought = 1, boostDustUsedMs = 400000, boostClearBought = 2, boostClearUsed = 2 };
        var m = ProgressMerge.Merge(a, b);
        Check("merge: each counter is the larger one (never summed, never lowered)",
              m.boostDustBought == 2 && m.boostDustUsedMs == 400000 && m.boostClearBought == 3 && m.boostClearUsed == 2);
        Check("merge: held charges = 1, not 3 + 2 - 3", m.boostClearBought - m.boostClearUsed == 1);
        var again = ProgressMerge.Merge(m, b);
        var again2 = ProgressMerge.Merge(a, m);
        Check("merging again changes nothing (no duplicates, nothing resurrected)",
              again.boostDustBought == m.boostDustBought && again.boostDustUsedMs == m.boostDustUsedMs && again.boostClearBought == m.boostClearBought &&
              again.boostClearUsed == m.boostClearUsed && again2.boostClearBought == 3 && again2.boostClearUsed == 2 && again.currency == m.currency);
        Check("merge is symmetric", ProgressMerge.Merge(b, a).boostClearBought == m.boostClearBought && ProgressMerge.Merge(b, a).boostDustUsedMs == m.boostDustUsedMs);

        // a purchase only the older side has is paid for from the newer balance
        var newer = new ProgressSnapshot { savedAtUtc = 3000, currency = 1000f, boostDustBought = 0, boostClearBought = 1 };
        var older = new ProgressSnapshot { savedAtUtc = 1000, currency = 5000f, boostDustBought = 1, boostClearBought = 3 };
        var paid = ProgressMerge.Merge(newer, older);
        float owed = Boosters.DustBoosterPrice + 2f * Boosters.HazardClearPrice;
        Check("a booster bought only on the other device is charged on merge (" + owed + ")",
              Mathf.Approximately(paid.currency, Mathf.Max(0f, 1000f - owed)) && paid.boostDustBought == 1 && paid.boostClearBought == 3);
        Check("two equal sides owe nothing", Mathf.Approximately(ProgressMerge.UnpaidBoosters(a, a), 0f));
        Reset(0f);
    }

    // ---- 8: the active-booster column (BoosterHud / BoosterHudSource) ----
    static Rect AuthoredHud(TopBand.Frame band, Vector2 screen)
    {
        float hudScale = HudStyler.ScaleWithScreenSize(screen, new Vector2(800f, 600f), CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f);
        return HudStyler.HudScreenRect(band, screen, hudScale, new Vector2(351f, 131f));
    }

    static void Control()
    {
        // ---- placement on every ScreenFit device (tall phones, the Flip7 cover screen, foldables, tablets), with and without rails ----
        bool allFit = true, noClash = true, topHalf = true, apart = true, crisp = true, small = true;
        string firstBad = null;
        foreach (var d in FitDevice.All)
        {
            var screen = new Vector2(d.w, d.h);
            Rect safe = d.Safe;
            foreach (float rail in new[] { 0f, 2.2f })
            {
                var band = TopBand.FrameFor(safe, screen, rail, d.Cutouts);
                Rect hud = AuthoredHud(band, screen);
                Rect actions = PauseQuickActions.ScreenRectFor(band, screen);
                var warning = BossWarningHud.ComputeLayout(safe, screen, hud, band);
                var rects = new Rect[BoosterHud.MaxSlots];
                for (int i = 0; i < rects.Length; i++)
                {
                    Rect r = rects[i] = BoosterHud.SlotRect(band, safe, screen, hud, i);
                    Rect icon = BoosterHud.IconRect(r, screen);
                    bool fit = r.xMin >= safe.xMin && r.xMax <= safe.xMax && r.yMin >= safe.yMin && r.yMax <= safe.yMax && r.xMax <= band.right;
                    float portalScale = Mathf.Min(screen.x / 800f, screen.y / 1200f);
                    bool clash = r.Overlaps(actions) || r.Overlaps(PauseQuickActions.DronesRect(band, screen)) || r.Overlaps(warning.chip) || r.Overlaps(warning.banner) || (hud.height > 0f && r.Overlaps(hud)) ||
                                 r.Overlaps(PortalPressureHud.ChipScreenRect(band, portalScale));
                    bool high = r.yMin >= screen.y * BoosterHud.LowestShare - .5f;
                    for (int j = 0; j < i; j++) apart &= !r.Overlaps(rects[j]);
                    allFit &= fit;
                    noClash &= !clash;
                    topHalf &= high;
                    crisp &= (icon.width % BoosterHud.ArtGrid == 0 || icon.width == BoosterHud.ArtGrid / 2) && icon.width == icon.height && icon.x == Mathf.Round(icon.x) && icon.y == Mathf.Round(icon.y)
                             && icon.xMin >= r.xMin && icon.xMax <= r.xMax && icon.yMin >= r.yMin;
                    small &= icon.width <= screen.x * BoosterHud.MaxWidthShare;
                    if ((!fit || clash || !high) && firstBad == null) firstBad = d.id + " rail " + rail + " slot " + i + " " + r;
                }
            }
        }
        Check("the booster column sits inside the safe area and the top band's lane on every device" + (firstBad != null ? " (first bad: " + firstBad + ")" : ""), allFit);
        Check("... clear of the Replay/Home pair, the boss chip and banner, PORTAL DANGER's chip and the score read-out", noClash);
        Check("... never in the bottom " + BoosterHud.LowestShare.ToString("0%") + " of the screen (the ship and the thumb), wrapping into a second column if it must", topHalf);
        Check("... slots never overlap each other", apart);
        Check("... icons drawn at a whole multiple of the art's 64 px grid (half on a very narrow screen) on whole pixels (crisp, point filtered)", crisp);
        Check("... and they are small (at most a tenth of the screen's width)", small);

        string hudSrc = System.IO.File.ReadAllText("Assets/Scripts/Boosters/BoosterHud.cs");
        string move = System.IO.File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs");
        string scoreSrc = System.IO.File.ReadAllText("Assets/Scripts/Core/score.cs");
        Check("the run scene only (gameS1, never the tutorial)", hudSrc.Contains("scene.name != \"gameS1\""));
        Check("the column is not interactive: no Button, no GraphicRaycaster, every graphic raycastTarget off, canvas group blocks nothing",
              !hudSrc.Contains("typeof(Button)") && !hudSrc.Contains("typeof(GraphicRaycaster)") &&
              hudSrc.Contains("slot.icon.raycastTarget = false") && hudSrc.Contains("slot.label.raycastTarget = false") &&
              hudSrc.Contains("group.blocksRaycasts = false"));
        Check("a press on the column is an ordinary press: movePlayer and score.Update never ask about it",
              !move.Contains("BoosterHud") && !scoreSrc.Contains("BoosterHud") && move.Contains("PauseQuickActions.IsScreenPointOnAction(TouchInput.Position)"));
        Check("one system: the old Hazard Clear readout is gone", !System.IO.File.Exists("Assets/Scripts/Boosters/HazardClearReadout.cs") &&
              System.Type.GetType("HazardClearReadout, Assembly-CSharp") == null);
        var tallScreen = new Vector2(1080f, 2400f);
        var tallSafe = new Rect(0f, 72f, 1080f, 2256f);
        var tallBand = TopBand.FrameFor(tallSafe, tallScreen, 0f, new Rect[0]);
        Vector2 centre = BoosterHud.SlotRect(tallBand, tallSafe, tallScreen, AuthoredHud(tallBand, tallScreen), 0).center;
        Check("... and its centre is on no quick action (so the teleport press is not swallowed)", !PauseQuickActions.IsScreenPointOnAction(centre));

        foreach (var k in BoosterHudSource.Order)
        {
            var sprite = ShopIconArt.Get(BoosterHudSource.IconName(k));
            Check("the " + k + " icon is the Shop's own icon, point filtered", sprite != null && sprite.texture.filterMode == FilterMode.Point &&
                  sprite == ShopIconArt.For(ShopCatalog.BoosterRow(k)));
        }

        HudBehaviour();
    }

    static List<BoosterHudSource.Entry> HudEntries()
    {
        var list = new List<BoosterHudSource.Entry>();
        BoosterHudSource.Read(list);
        return list;
    }

    static bool Has(List<BoosterHudSource.Entry> list, Boosters.Kind k, out BoosterHudSource.Entry e)
    {
        foreach (var x in list) if (x.kind == k) { e = x; return true; }
        e = default(BoosterHudSource.Entry);
        return false;
    }

    // What the column shows, and when (the adapter and the live component).
    static void HudBehaviour()
    {
        BoosterHudSource.Entry e;
        string full = Boosters.FormatTime(Boosters.DustBoosterSeconds), fullHoming = Boosters.FormatTime(Boosters.HomingSeconds);
        string twoLess = Boosters.FormatTime(Boosters.DustBoosterSeconds - 2f);
        Reset(10000f);
        Boosters.BuyDustBooster();
        Boosters.BuyHazardClear();
        Boosters.BuyHazardClear();
        var s = BeginRealRun(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey));
        var list = HudEntries();
        Check("a real run shows Dust x2 with its countdown (" + full + ") and Hazard Clear with its count (x2), homing (not bought) does not",
              list.Count == 2 && Has(list, Boosters.Kind.DustMultiplier, out e) && e.timed && e.Label == full &&
              Has(list, Boosters.Kind.HazardClear, out e) && !e.timed && e.Label == "x2" && !Has(list, Boosters.Kind.HomingAtoms, out e));
        Check("... in order: timed first, then the held charges", list.Count == 2 && list[0].kind == Boosters.Kind.DustMultiplier && list[1].kind == Boosters.Kind.HazardClear);

        // the live column builds and shows them, with the Shop icons and the labels
        var host = new GameObject(BoosterHud.HostName);
        var hud = host.AddComponent<BoosterHud>();
        hud.SendMessage("Update");
        var images = host.GetComponentsInChildren<Image>(false);
        var texts = host.GetComponentsInChildren<Text>(false);
        bool dustIcon = false, clearIcon = false, dustLabel = false, clearLabel = false;
        foreach (var im in images)
        {
            dustIcon |= im.sprite != null && im.sprite == ShopIconArt.Get("booster_dust_x2");
            clearIcon |= im.sprite != null && im.sprite == ShopIconArt.Get("booster_hazard_clear");
        }
        foreach (var t in texts) { dustLabel |= t.text == full; clearLabel |= t.text == "x2"; }
        Check("the live column shows two icons (the Shop's Dust x2 and Hazard Clear art) with its countdown and \"x2\" under them",
              hud.VisibleCount == 2 && images.Length == 2 && dustIcon && clearIcon && dustLabel && clearLabel);
        bool inert = host.GetComponentsInChildren<GraphicRaycaster>(true).Length == 0 && host.GetComponentsInChildren<Button>(true).Length == 0;
        foreach (var g in host.GetComponentsInChildren<Graphic>(true)) inert &= !g.raycastTarget;
        Check("... and none of it takes a touch", inert);

        // the countdown is the booster clock: frozen frames hold it, running frames spend it
        Boosters.TestDelta = 1f;
        score.pauseCounter = 5;
        TouchInput.PressedOverride = () => false;   // the finger is up: the world is frozen
        for (int i = 0; i < 5; i++) { s.SendMessage("Update"); hud.SendMessage("Update"); }
        Check("a frozen world freezes the countdown (still " + full + ")", Has(HudEntries(), Boosters.Kind.DustMultiplier, out e) && e.Label == full);
        TouchInput.PressedOverride = () => true;
        buttonClicks.playerDied = true;
        s.SendMessage("Update");
        buttonClicks.playerDied = false;
        s.SendMessage("Update");
        s.SendMessage("Update");
        hud.SendMessage("Update");
        bool ticked = false;
        foreach (var t in host.GetComponentsInChildren<Text>(false)) ticked |= t.text == twoLess;
        Check("running frames count it down (" + twoLess + " after two 1 s frames), on the live label too", Has(HudEntries(), Boosters.Kind.DustMultiplier, out e) && e.Label == twoLess && ticked);

        // a booster the pilot switched off never shows
        Boosters.SetOn(Boosters.Kind.DustMultiplier, false);
        hud.SendMessage("Update");
        Check("a booster switched off in the Shop does not show", !Has(HudEntries(), Boosters.Kind.DustMultiplier, out e) && hud.VisibleCount == 1);
        Boosters.SetOn(Boosters.Kind.HazardClear, false);
        hud.SendMessage("Update");
        Check("... Hazard Clear switched off does not show either", HudEntries().Count == 0 && hud.VisibleCount == 0);
        Boosters.SetOn(Boosters.Kind.DustMultiplier, true);
        Boosters.SetOn(Boosters.Kind.HazardClear, true);
        hud.SendMessage("Update");
        Check("... and both show again when switched back on, the time left where it was", hud.VisibleCount == 2 &&
              Has(HudEntries(), Boosters.Kind.DustMultiplier, out e) && e.Label == twoLess);

        // a charge spent: the count drops; the last one spent: the icon goes
        Boosters.ConsumeClear();
        Check("a spent charge drops the count (x1)", Has(HudEntries(), Boosters.Kind.HazardClear, out e) && e.Label == "x1");
        Boosters.ConsumeClear();
        hud.SendMessage("Update");
        Check("... and the last one spent removes the icon", !Has(HudEntries(), Boosters.Kind.HazardClear, out e) && hud.VisibleCount == 1);

        // the time runs out: the icon goes
        Boosters.TestDelta = 100000f;
        s.SendMessage("Update");
        hud.SendMessage("Update");
        Check("the timer running out removes the icon (nothing left showing)", HudEntries().Count == 0 && hud.VisibleCount == 0 &&
              host.GetComponentsInChildren<Image>(false).Length == 0);

        // homing appears when bought; never for a dead pilot
        Boosters.TestDelta = null;
        TouchInput.PressedOverride = null;
        Object.DestroyImmediate(host);
        EndRun(s);
        Reset(10000f);
        Boosters.BuyHoming();
        s = BeginRealRun(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey));   // a new scene: a new column
        host = new GameObject(BoosterHud.HostName);
        hud = host.AddComponent<BoosterHud>();
        hud.SendMessage("Update");
        Check("homing atoms shows with its countdown", Has(HudEntries(), Boosters.Kind.HomingAtoms, out e) && e.timed && e.Label == fullHoming && hud.VisibleCount == 1);
        buttonClicks.playerDied = true;
        hud.SendMessage("Update");
        Check("a dead pilot sees no booster icons", HudEntries().Count == 0 && hud.VisibleCount == 0);
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = true;
        Check("the tutorial shows none", HudEntries().Count == 0);
        startMenu.youAreInTutorial = false;
        Object.DestroyImmediate(host);
        EndRun(s);
        Reset(0f);
    }

    // ---- 6b: the automatic save in the one place a heart is lost (collisionDetection.OnTriggerEnter2D) ----
    sealed class Rig
    {
        public GameObject ship;
        public collisionDetection cd;
        public Action<Collider2D> trigger;

        public Rig(int maxLife)
        {
            ship = new GameObject(ShipId.ObjectName(1) + "(Clone)", typeof(SpriteRenderer));
            ship.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            ship.AddComponent<BoxCollider2D>().isTrigger = true;
            cd = ship.AddComponent<collisionDetection>();
            cd.explosionAnimation = new GameObject("~TestExplosion");
            cd.boostSound = ship.AddComponent<AudioSource>();
            cd.boostText = new GameObject("~boostText", typeof(RectTransform)).AddComponent<Text>();
            cd.hypeText = new GameObject("~hypeText", typeof(RectTransform)).AddComponent<Text>();
            cd.boost = new GameObject("~boost");
            cd.boost.SetActive(false);
            trigger = (Action<Collider2D>)Delegate.CreateDelegate(typeof(Action<Collider2D>), cd,
                typeof(collisionDetection).GetMethod("OnTriggerEnter2D", BindingFlags.NonPublic | BindingFlags.Instance));
            Reset(maxLife);
        }

        public void Reset(int maxLife)
        {
            collisionDetection.MAXLIFE = maxLife;
            collisionDetection.lifeCounter = 0;
            collisionDetection.atomCheck = false;
            collisionDetection.invTimer = 0f;
            collisionDetection.cloakTimer = 0f;
            PlayerInvuln.Reset();
            buttonClicks.playerDied = false;
        }

        public GameObject Hit(string name = "Rock", string tag = "Astr")
        {
            var go = new GameObject(name, typeof(CircleCollider2D));
            go.tag = tag;
            go.transform.position = ship.transform.position + Vector3.right * .3f;
            ClearTarget.Ensure(go);
            trigger(go.GetComponent<Collider2D>());
            return go;
        }

        public void Dispose()
        {
            foreach (var go in new[] { cd.explosionAnimation, cd.boost, cd.boostText.gameObject, cd.hypeText.gameObject })
                if (go != null) Object.DestroyImmediate(go);
            if (ship != null) Object.DestroyImmediate(ship);
            foreach (var name in new[] { "~fx", "~TestExplosion(Clone)", "~PickupBurst" })
                for (var go = GameObject.Find(name); go != null; go = GameObject.Find(name))
                    Object.DestroyImmediate(go);
            Reset(3);
        }
    }

    static void Charges(int held)
    {
        PlayerPrefs.SetInt(Boosters.ClearBoughtKey, held);
        PlayerPrefs.SetInt(Boosters.ClearUsedKey, 0);
        Boosters.Reload();
    }

    static void AutoSave()
    {
        Reset(5000f);
        var s = BeginRealRun(5000f);
        HazardClear.BeginRun();
        var rig = new Rig(3);
        try
        {
            // a charge fires, the heart is kept
            Charges(2);
            int scoreBefore = (int)RunScore.Total, killsBefore = RunScore.Parts.killCount;
            float dustBefore = StarDustLedger.Earned;
            var rock = rig.Hit();
            Check("a hit with a charge held: the heart is kept, one charge spent, the hit source cleared",
                  collisionDetection.lifeCounter == 0 && Boosters.ClearCharges == 1 && HazardClear.UsedThisRun == 1 && !buttonClicks.playerDied);
            Check("... post-hit i-frames start, and no credit is paid",
                  PlayerInvuln.Active && (int)RunScore.Total == scoreBefore && RunScore.Parts.killCount == killsBefore && Mathf.Approximately(StarDustLedger.Earned, dustBefore));
            if (rock != null) Object.DestroyImmediate(rock);

            // the i-frames stop the same hazard hitting again: nothing more is spent, no heart lost
            var again = rig.Hit();
            Check("a second hit inside the i-frames spends nothing and costs nothing", collisionDetection.lifeCounter == 0 && Boosters.ClearCharges == 1);
            if (again != null) Object.DestroyImmediate(again);

            // a shielded hit spends nothing
            rig.Reset(3);
            collisionDetection.atomCheck = true;
            var shielded = rig.Hit();
            Check("a shielded hit (blue atom) spends no charge", Boosters.ClearCharges == 1 && collisionDetection.lifeCounter == 0 && HazardClear.UsedThisRun == 1);
            if (shielded != null) Object.DestroyImmediate(shielded);
            rig.Reset(3);

            // i-frames from a lost heart spend nothing
            PlayerInvuln.BeginPostHit();
            var inv = rig.Hit();
            Check("a hit during i-frames spends no charge", Boosters.ClearCharges == 1 && collisionDetection.lifeCounter == 0 && HazardClear.UsedThisRun == 1);
            if (inv != null) Object.DestroyImmediate(inv);
            rig.Reset(3);

            // no charge: the heart is lost
            Charges(0);
            var hurt = rig.Hit();
            Check("no charge: the heart is lost as before, i-frames begin", collisionDetection.lifeCounter == 1 && PlayerInvuln.Active);
            if (hurt != null) Object.DestroyImmediate(hurt);
            rig.Reset(3);

            // developer mode with no charges does not fire
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
            var dev = rig.Hit();
            Check("developer mode with no charges does not save the heart and spends nothing", collisionDetection.lifeCounter == 1 && Boosters.UsedClear == 0);
            if (dev != null) Object.DestroyImmediate(dev);
            rig.Reset(3);
            Charges(1);
            var devHeld = rig.Hit();
            Check("developer mode with a real held charge fires and spends it", collisionDetection.lifeCounter == 0 && Boosters.ClearCharges == 0);
            if (devHeld != null) Object.DestroyImmediate(devHeld);
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            rig.Reset(3);

            // the fatal hit is saved
            Charges(1);
            rig.Reset(1);   // one heart: any hit is fatal
            var fatal = rig.Hit();
            Check("the hit that would be fatal is saved: alive, heart kept, charge spent", !buttonClicks.playerDied && collisionDetection.lifeCounter == 0 && Boosters.ClearCharges == 0 && !DeathCrash.Running);
            if (fatal != null) Object.DestroyImmediate(fatal);
            rig.Reset(3);

            // a boss-tagged source: the hit is absorbed, the boss is not removed
            Charges(1);
            var boss = rig.Hit("Boss_Body", "Enimey");
            Check("a boss body that hits is absorbed (heart kept, charge spent) and is not removed", collisionDetection.lifeCounter == 0 && Boosters.ClearCharges == 0 && boss != null);
            if (boss != null) Object.DestroyImmediate(boss);
            rig.Reset(3);

            // a scripted block lets the hit land
            Charges(1);
            var prop = typeof(ShipPowerController).GetProperty("CinematicClearActive");
            prop.GetSetMethod(true).Invoke(null, new object[] { true });
            var scripted = rig.Hit();
            prop.GetSetMethod(true).Invoke(null, new object[] { false });
            Check("scripted (cinematic) block: the hit lands, no charge spent", collisionDetection.lifeCounter == 1 && Boosters.ClearCharges == 1);
            if (scripted != null) Object.DestroyImmediate(scripted);
        }
        finally
        {
            rig.Dispose();
            Charges(0);
            EndRun(s);
        }

        // tutorial / practice: the hit lands, nothing spent
        PlayerPrefs.SetString("HasDoneTut", "false");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        s = MakeScore();
        s.SendMessage("Awake");
        s.SendMessage("Start");
        Charges(3);
        var prac = new Rig(3);
        try
        {
            var h = prac.Hit();
            Check("practice run: the hit lands (no automatic save), no charge spent", collisionDetection.lifeCounter == 1 && Boosters.ClearCharges == 3);
            if (h != null) Object.DestroyImmediate(h);
        }
        finally
        {
            prac.Dispose();
            Charges(0);
            EndRun(s);
            PlayerPrefs.SetString("HasDoneTut", "true");
        }
        string cd = System.IO.File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs");
        Check("the hook sits in the one place a heart is lost (the hit branch of collisionDetection, before `fatal` is decided)",
              cd.Contains("HazardClear.AutoSave(") && cd.IndexOf("HazardClear.AutoSave(", StringComparison.Ordinal) < cd.IndexOf("bool fatal =", StringComparison.Ordinal) &&
              cd.Split(new[] { "lifeCounter += HeartsPerHit" }, StringSplitOptions.None).Length == 2);
    }

    // ---- 9 ----
    static void Homing()
    {
        // buying
        Reset(999f);
        Check("homing: 999 dust cannot buy it", Boosters.BuyHoming() == Boosters.BuyResult.NotEnoughDust && !Boosters.HomingActive);
        Reset(5000f);
        Check("homing: costs 1,000 and gives 5 minutes", Boosters.Buy(Boosters.Kind.HomingAtoms) == Boosters.BuyResult.Bought &&
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 4000f) &&
              Mathf.Approximately(Boosters.HomingRemainingSeconds, 300f) && Boosters.Status(Boosters.Kind.HomingAtoms) == "5:00 left");
        Check("homing: its time does NOT switch ads off and is not the dust multiplier", !Boosters.AnyActive && !Boosters.DustActive);
        Boosters.Reload();
        Check("homing: survives a restart", Boosters.BoughtHoming == 1 && Boosters.HomingActive);
        Check("homing: buying again adds 5 minutes", Boosters.BuyHoming() == Boosters.BuyResult.Bought &&
              Mathf.Approximately(Boosters.HomingRemainingSeconds, 600f));
        Reset(100000f);
        int bought = 0;
        while (Boosters.BuyHoming() == Boosters.BuyResult.Bought && bought < 30) bought++;
        Check("homing: stored time stops at an hour", bought == 12 && Boosters.AtLimit(Boosters.Kind.HomingAtoms) && !Boosters.CanBuy(Boosters.Kind.HomingAtoms));
        Reset(5000f);
        StarDustLedger.BeginRun(true);
        Check("homing: no buying inside a run", Boosters.BuyHoming() == Boosters.BuyResult.RunInProgress);
        StarDustLedger.EndRun(StarDustLedger.RunId);

        // the clock: real-run frames spend it, alongside Dust x2 but on its own counter
        Reset(5000f);
        Boosters.BuyHoming();
        var s = BeginRealRun(5000f);
        Check("homing: runs in a real run", Boosters.HomingRunning);
        Boosters.TestDelta = 1f;
        score.pauseCounter = 5;
        TouchInput.PressedOverride = () => false;
        s.SendMessage("Update");
        Check("homing: a frozen world does not spend it", Mathf.Approximately(Boosters.HomingRemainingSeconds, 300f));
        TouchInput.PressedOverride = () => true;
        s.SendMessage("Update");
        s.SendMessage("Update");
        Check("homing: running frames spend it (298 s left) and latch the run", Mathf.Approximately(Boosters.HomingRemainingSeconds, 298f) &&
              Boosters.RunHomingUsed && !Boosters.RunDustUsed);
        Boosters.TestDelta = 10000f;
        s.SendMessage("Update");
        Check("homing: runs out at zero, saved in the prefs", !Boosters.HomingActive && !Boosters.HomingRunning &&
              PlayerPrefs.GetInt(Boosters.HomingUsedMsKey) == 300000);
        TouchInput.PressedOverride = null;
        Boosters.TestDelta = null;
        EndRun(s);

        // cloud counters
        Reset(5000f);
        PlayerPrefs.SetInt(Boosters.HomingBoughtKey, 3);
        PlayerPrefs.SetInt(Boosters.HomingUsedMsKey, 65432);
        Boosters.Reload();
        var snap = ProgressSnapshot.Capture(1000);
        ProgressSnapshot parsed;
        bool parsedOk = ProgressSnapshot.TryParse(snap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok;
        Check("homing: capture + JSON carry both counters", snap.boostHomingBought5m == 3 && snap.boostHomingUsedMs == 65432 && snap.HasProgress() &&
              parsedOk && parsed.boostHomingBought5m == 3 && parsed.boostHomingUsedMs == 65432);
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        parsed.Apply();
        Check("homing: apply writes them back", Boosters.BoughtHoming == 3 && Boosters.UsedHomingMs == 65432);
        var a = new ProgressSnapshot { savedAtUtc = 2000, currency = 3000f, boostHomingBought = 1, boostHomingUsedMs = 500000 };
        var b = new ProgressSnapshot { savedAtUtc = 1000, currency = 300f, boostHomingBought = 2, boostHomingUsedMs = 100000 };
        var m = ProgressMerge.Merge(a, b);
        Check("homing: merge keeps the larger of each counter", m.boostHomingBought == 2 && m.boostHomingUsedMs == 500000);
        Check("homing: a purchase only the older side has is paid for", Mathf.Approximately(ProgressMerge.UnpaidBoosters(a, b), Boosters.HomingPrice));

        // ---- the flight (pure) ----
        const float dt = 1f / 60f;
        Vector2 still = new Vector2(0f, -4f);
        var h = new AtomHoming();
        Vector3 p = new Vector3(0f, 5f);
        float t = 0f;
        while (t < 4f && Vector2.Distance(p, still) > .01f) { p = h.Advance(p, dt, .1f, still); t += dt; }
        Check("flight: a still ship is reached (" + t.ToString("0.00") + " s)", !h.Missed && Vector2.Distance(p, still) <= .01f && t < 2.5f);

        h = new AtomHoming();
        p = new Vector3(0f, 5f);
        Vector2 ship = still;
        bool moved = false;
        float closest = 99f;
        for (t = 0f; t < 4f && !h.Missed; t += dt)
        {
            if (!moved && Vector2.Distance(p, ship) < 1.5f) { ship = new Vector2(2f, -4f); moved = true; }
            p = h.Advance(p, dt, .1f, ship);
            closest = Mathf.Min(closest, Vector2.Distance(p, ship));
        }
        Check("flight: a 2-unit side-step 1.5 units out makes it miss (closest " + closest.ToString("0.00") + ")", moved && h.Missed && closest > .8f);
        Vector3 at = p;
        Check("flight: a miss is final (it no longer moves)", h.Advance(p, dt, .1f, ship) == at);

        h = new AtomHoming();
        p = h.Advance(new Vector3(0f, 5f), dt, .1f, still);
        AtomHoming.OnTeleport();
        at = p;
        p = h.Advance(p, dt, .1f, still);
        Check("flight: a teleport breaks the lock", h.Missed && p == at);
        Check("flight: a new lock after the teleport homes again", !new AtomHoming().Advance(at, dt, .1f, still).Equals(at));

        h = new AtomHoming { elapsed = AtomHoming.MaxSeconds };
        h.Advance(new Vector3(0f, 5f), dt, .1f, still);
        Check("flight: it gives up after MaxSeconds", h.Missed);
        Check("flight: never slower than the atom's own fall in a fast world", AtomHoming.SpeedFor(1f) >= AtomWander.Descent(1f));

        // ---- the mover: atoms lock on, star dust does not ----
        Reset(5000f);
        Boosters.BuyHoming();
        s = BeginRealRun(5000f);
        var target = new GameObject("~homingShip").transform;
        target.position = still;
        moveItemEnmInStrightLine.HomingTargetOverride = target;
        var atom = new GameObject("~homingAtom");
        atom.AddComponent<AtomSpin>();
        var atomMover = atom.AddComponent<moveItemEnmInStrightLine>();
        atom.transform.position = new Vector3(0f, 7f);
        atomMover.Step(dt, .1f, 6f, -6f);
        Check("mover: an atom above the view does not lock yet", atomMover.Homing == null);
        atom.transform.position = new Vector3(0f, 5f);
        atomMover.Step(dt, .1f, 6f, -6f);
        Check("mover: an atom on screen locks onto the ship and flies at it", atomMover.Homing != null && !atomMover.Homing.Missed &&
              atom.transform.position.y < 5f);
        var dust = new GameObject("~homingDust");
        var dustMover = dust.AddComponent<moveItemEnmInStrightLine>();
        dust.transform.position = new Vector3(1f, 5f);
        dustMover.Step(dt, .1f, 6f, -6f);
        Check("mover: star dust (no AtomSpin) never homes", dustMover.Homing == null && Mathf.Approximately(dust.transform.position.x, 1f));
        AtomHoming.OnTeleport();
        atomMover.Step(dt, .1f, 6f, -6f);
        Check("mover: after a miss the atom wanders on", atomMover.Homing.Missed && atomMover.Wander != null);
        var homingBefore = atomMover.Homing;
        atomMover.Step(dt, .1f, 6f, -6f);
        Check("mover: one lock per atom (never re-locks)", atomMover.Homing == homingBefore && atomMover.Homing.Missed);
        Object.DestroyImmediate(atom);
        Object.DestroyImmediate(dust);
        Object.DestroyImmediate(target.gameObject);
        moveItemEnmInStrightLine.HomingTargetOverride = null;
        EndRun(s);
    }
    // ---- 10 ----
    static void Switch()
    {
        int changed = 0;
        System.Action onChanged = () => changed++;
        Boosters.Changed += onChanged;
        try
        {
            Reset(5000f);
            Check("switch: nothing held -> switching off is refused and it stays on",
                  !Boosters.SetOn(Boosters.Kind.DustMultiplier, false) && Boosters.IsOn(Boosters.Kind.DustMultiplier) &&
                  !Boosters.Owns(Boosters.Kind.DustMultiplier) && !Boosters.IsActive(Boosters.Kind.DustMultiplier));
            changed = 0;
            Boosters.BuyDustBooster();
            Check("switch: a purchase raises Changed", changed > 0);
            Check("switch: bought -> on and active", Boosters.IsOn(Boosters.Kind.DustMultiplier) && Boosters.IsActive(Boosters.Kind.DustMultiplier) && Boosters.DustActive);
            changed = 0;
            Check("switch: off goes through", Boosters.SetOn(Boosters.Kind.DustMultiplier, false) && !Boosters.IsOn(Boosters.Kind.DustMultiplier));
            Check("switch: ... raises Changed and is saved at once", changed > 0 && PlayerPrefs.GetInt(Boosters.DustOffKey, 0) == 1);
            Check("switch: off -> still owned, time kept, but not active: no x2, ads back on",
                  Boosters.Owns(Boosters.Kind.DustMultiplier) && Mathf.Approximately(Boosters.RemainingSeconds, 300f) &&
                  !Boosters.IsActive(Boosters.Kind.DustMultiplier) && !Boosters.DustActive && !Boosters.AnyActive);

            var s = BeginRealRun(5000f);
            Boosters.TestDelta = 1f;
            TouchInput.PressedOverride = () => true;
            s.SendMessage("Update");
            s.SendMessage("Update");
            Check("switch: off in a real run -> the clock is frozen (300 s), nothing multiplies, the run is not powered-up",
                  Mathf.Approximately(Boosters.RemainingSeconds, 300f) && Boosters.RunDustMultiplier == 1f && !Boosters.RunDustUsed);
            Boosters.Reload();   // a restart
            Check("switch: off and the frozen time survive a restart", !Boosters.IsOn(Boosters.Kind.DustMultiplier) && Mathf.Approximately(Boosters.RemainingSeconds, 300f));
            Boosters.SetOn(Boosters.Kind.DustMultiplier, true);
            s.SendMessage("Update");
            s.SendMessage("Update");
            Check("switch: on again resumes the countdown (298 s) and doubles again",
                  Mathf.Approximately(Boosters.RemainingSeconds, 298f) && Boosters.RunDustMultiplier == 2f && Boosters.RunDustUsed);
            Boosters.SetOn(Boosters.Kind.DustMultiplier, false);
            Check("switch: switching off writes the clock with the flag", PlayerPrefs.GetInt(Boosters.DustUsedMsKey) == 2000 && PlayerPrefs.GetInt(Boosters.DustOffKey) == 1);
            Boosters.Reload();
            Check("switch: ... so a restart reads 298 s, off", Mathf.Approximately(Boosters.RemainingSeconds, 298f) && !Boosters.IsOn(Boosters.Kind.DustMultiplier));
            TouchInput.PressedOverride = null;
            Boosters.TestDelta = null;
            EndRun(s);

            Reset(5000f);
            Boosters.BuyDustBooster();
            Boosters.SetOn(Boosters.Kind.DustMultiplier, false);
            Check("switch: buying more stacks the time and switches it back on",
                  Boosters.BuyDustBooster() == Boosters.BuyResult.Bought && Boosters.IsOn(Boosters.Kind.DustMultiplier) &&
                  Mathf.Approximately(Boosters.RemainingSeconds, 600f) && Boosters.DustActive);

            // homing atoms off: atoms do not home, the clock does not run
            Reset(5000f);
            Boosters.BuyHoming();
            Boosters.SetOn(Boosters.Kind.HomingAtoms, false);
            s = BeginRealRun(5000f);
            Boosters.TestDelta = 1f;
            TouchInput.PressedOverride = () => true;
            s.SendMessage("Update");
            Check("switch: homing off -> no homing in a real run, 300 s kept, not latched",
                  !Boosters.HomingRunning && !Boosters.HomingActive && Mathf.Approximately(Boosters.HomingRemainingSeconds, 300f) && !Boosters.RunHomingUsed);
            Boosters.SetOn(Boosters.Kind.HomingAtoms, true);
            s.SendMessage("Update");
            Check("switch: homing on -> homes and ticks (299 s)", Boosters.HomingRunning && Mathf.Approximately(Boosters.HomingRemainingSeconds, 299f));
            TouchInput.PressedOverride = null;
            Boosters.TestDelta = null;
            EndRun(s);

            // hazard clear off: charges kept, never auto-fires
            Reset(5000f);
            Boosters.BuyHazardClear();
            Boosters.BuyHazardClear();
            s = BeginRealRun(5000f);
            Check("switch: hazard clear on in a real run -> allowed", HazardClear.BlockedBy() == HazardClear.Block.None);
            Boosters.SetOn(Boosters.Kind.HazardClear, false);
            Check("switch: hazard clear off -> SwitchedOff, not available, nothing spent",
                  HazardClear.BlockedBy() == HazardClear.Block.SwitchedOff && !Boosters.ClearAvailable && !HazardClear.AutoSave(Vector3.zero) &&
                  !Boosters.ConsumeClear() && Boosters.ClearCharges == 2 && Boosters.Owns(Boosters.Kind.HazardClear));
            Boosters.Reload();
            Check("switch: hazard clear off survives a restart", !Boosters.IsOn(Boosters.Kind.HazardClear) && Boosters.ClearCharges == 2);
            Boosters.SetOn(Boosters.Kind.HazardClear, true);
            Check("switch: hazard clear on -> allowed again", HazardClear.BlockedBy() == HazardClear.Block.None && Boosters.ClearAvailable);
            EndRun(s);
        }
        finally
        {
            Boosters.Changed -= onChanged;
            TouchInput.PressedOverride = null;
            Boosters.TestDelta = null;
        }
        Reset(0f);
    }

    // ---- 11 ----
    static void Legacy()
    {
        Reset(5000f);
        PlayerPrefs.SetInt(Boosters.DustBoughtLegacyKey, 1);   // bought before the change: 10 minutes
        PlayerPrefs.SetInt(Boosters.HomingBoughtLegacyKey, 2);
        Boosters.Reload();
        Check("legacy: an old 10-minute purchase keeps its 10 minutes", Mathf.Approximately(Boosters.RemainingSeconds, 600f) && Boosters.BoughtDust == 1 &&
              Mathf.Approximately(Boosters.HomingRemainingSeconds, 1200f));
        Boosters.BuyDustBooster();
        Check("legacy: a new purchase stacks 5 minutes onto it and only counts in the new key",
              Mathf.Approximately(Boosters.RemainingSeconds, 900f) && Boosters.BoughtDust == 2 &&
              PlayerPrefs.GetInt(Boosters.DustBoughtLegacyKey) == 1 && PlayerPrefs.GetInt(Boosters.DustBoughtKey) == 1);
        var snap = ProgressSnapshot.Capture(1000);
        Check("legacy: the cloud snapshot carries both (old field = old purchases)",
              snap.boostDustBought == 1 && snap.boostDustBought5m == 1 && snap.boostHomingBought == 2 && snap.boostHomingBought5m == 0);
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        snap.Apply();
        Check("legacy: apply restores 15 minutes of Dust x2 and 20 of homing", Mathf.Approximately(Boosters.RemainingSeconds, 900f) &&
              Mathf.Approximately(Boosters.HomingRemainingSeconds, 1200f));
        ProgressSnapshot old;
        Check("legacy: an older blob (no 5-minute fields) parses with none",
              ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"boostDustBought\":2}", out old) == ProgressSnapshot.ParseResult.Ok &&
              old.boostDustBought == 2 && old.boostDustBought5m == 0 && old.boostHomingBought5m == 0);
        var a = new ProgressSnapshot { savedAtUtc = 2000, currency = 5000f, boostDustBought5m = 3, boostHomingBought5m = 1 };
        var b = new ProgressSnapshot { savedAtUtc = 1000, currency = 300f, boostDustBought5m = 1, boostHomingBought5m = 2 };
        var m = ProgressMerge.Merge(a, b);
        Check("legacy: the 5-minute counters merge by max", m.boostDustBought5m == 3 && m.boostHomingBought5m == 2);
        Check("legacy: a 5-minute purchase only the other side has is charged on merge",
              Mathf.Approximately(ProgressMerge.UnpaidBoosters(a, b), Boosters.HomingPrice) &&
              Mathf.Approximately(ProgressMerge.UnpaidBoosters(b, a), 2f * Boosters.DustBoosterPrice));
        Check("legacy: a snapshot with only new purchases has progress", new ProgressSnapshot { boostDustBought5m = 1 }.HasProgress());
        Reset(0f);
    }

    // ---- 12 ----
    static void ReadApi()
    {
        Reset(5000f);
        Check("api: timed kinds", Boosters.IsTimed(Boosters.Kind.DustMultiplier) && Boosters.IsTimed(Boosters.Kind.HomingAtoms) && !Boosters.IsTimed(Boosters.Kind.HazardClear));
        Check("api: nothing held", !Boosters.Owns(Boosters.Kind.DustMultiplier) && !Boosters.Owns(Boosters.Kind.HazardClear) &&
              Boosters.SecondsLeft(Boosters.Kind.HomingAtoms) == 0f && Boosters.ChargesLeft(Boosters.Kind.HazardClear) == 0 &&
              Boosters.Status(Boosters.Kind.DustMultiplier) == "" && Boosters.Status(Boosters.Kind.HazardClear) == "");
        Boosters.BuyHoming();
        Boosters.BuyHazardClear();
        Boosters.BuyHazardClear();
        Boosters.BuyHazardClear();
        Check("api: time and charges", Mathf.Approximately(Boosters.SecondsLeft(Boosters.Kind.HomingAtoms), 300f) &&
              Boosters.ChargesLeft(Boosters.Kind.HazardClear) == 3 && Boosters.ChargesLeft(Boosters.Kind.HomingAtoms) == 0 &&
              Boosters.SecondsLeft(Boosters.Kind.HazardClear) == 0f && Boosters.IsActive(Boosters.Kind.HomingAtoms) && Boosters.IsActive(Boosters.Kind.HazardClear));
        Check("api: the shop's words", Boosters.Status(Boosters.Kind.HomingAtoms) == "5:00 left" && Boosters.Status(Boosters.Kind.HazardClear) == "x3");
        Boosters.Toggle(Boosters.Kind.HomingAtoms);
        Check("api: off is owned but not active, time still read", Boosters.Owns(Boosters.Kind.HomingAtoms) && !Boosters.IsActive(Boosters.Kind.HomingAtoms) &&
              Mathf.Approximately(Boosters.SecondsLeft(Boosters.Kind.HomingAtoms), 300f) && Boosters.Status(Boosters.Kind.HomingAtoms) == "5:00 left");
        Reset(0f);
    }

    // ---- 14: CHEST HAUL and RARE FINDS: the charges ----
    static void ChestBoostCharges()
    {
        foreach (var kind in new[] { Boosters.Kind.ChestHaul, Boosters.Kind.RareFinds })
        {
            bool haul = kind == Boosters.Kind.ChestHaul;
            string tag = haul ? "haul" : "finds";
            float price = haul ? 700f : 500f;
            Func<int> held = () => haul ? Boosters.HaulCharges : Boosters.FindsCharges;
            Func<int> used = () => haul ? Boosters.UsedHaul : Boosters.UsedFinds;
            Func<bool> running = () => haul ? Boosters.RunHaulActive : Boosters.RunFindsActive;
            Func<bool, bool> begin = real => haul ? Boosters.BeginHaul(real) : Boosters.BeginFinds(real);

            Reset(3000f);
            var row = ShopCatalog.BoosterRow(kind);
            Check(tag + ": the Shop entry, its price, short text and icon",
                  Boosters.Price(kind) == price && row.IsBooster && row.title == (haul ? "CHEST HAUL" : "RARE FINDS") && row.button == price.ToString("N0") + " DUST" &&
                  row.subtitle == (haul ? "50% more rewards from every chest, for one run" : "50% better odds of rare upgrades, in chests too, for one run") &&
                  ShopIconArt.For(row) != null && ShopIconArt.For(row) == ShopIconArt.Get(BoosterHudSource.IconName(kind)) &&
                  ShopCatalog.Rows().Exists(r => r.IsBooster && r.booster == kind));
            Check(tag + ": it is a charge, not a clock", !Boosters.IsTimed(kind) && !Boosters.Owns(kind) && Boosters.Status(kind) == "");
            Check(tag + ": buying takes the price and holds one charge", Boosters.Buy(kind) == Boosters.BuyResult.Bought &&
                  Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 3000f - price) && held() == 1 && Boosters.Status(kind) == "x1" && !Boosters.AnyActive);
            Boosters.Reload();
            Check(tag + ": a restart keeps it", held() == 1);
            Reset(price - 1f);
            Check(tag + ": one dust short cannot buy", Boosters.Buy(kind) == Boosters.BuyResult.NotEnoughDust && held() == 0 && !Boosters.CanBuy(kind));
            Reset(100000f);
            int bought = 0;
            while (Boosters.Buy(kind) == Boosters.BuyResult.Bought && bought < 30) bought++;
            Check(tag + ": at most 9 charges", bought == 9 && Boosters.AtLimit(kind) && ShopCatalog.BoosterRow(kind).button == ShopCatalog.MaxLabel);

            Reset(5000f);
            Boosters.Buy(kind);
            Boosters.Buy(kind);
            Check(tag + ": a practice run spends nothing", !begin(false) && held() == 2 && !running());
            startMenu.youAreInTutorial = true;
            Check(tag + ": the tutorial spends nothing", !begin(true) && held() == 2 && !running());
            startMenu.youAreInTutorial = false;
            Boosters.SetOn(kind, false);
            Check(tag + ": switched off it is not spent", !begin(true) && held() == 2 && !running());
            Boosters.SetOn(kind, true);

            var s = BeginRealRun(5000f);
            Check(tag + ": score.Awake of a real run spends one charge for the run", running() && held() == 1 && used() == 1);
            // a death and a revive (no scene reload): the run keeps its boost, nothing more is spent
            buttonClicks.playerDied = true;
            s.SendMessage("Update");
            buttonClicks.playerDied = false;
            s.SendMessage("Update");
            Check(tag + ": a revive keeps it and spends nothing", running() && held() == 1);
            BoosterHudSource.Entry e;
            var list = HudEntries();
            Check(tag + ": the paused column shows its icon with +50%", Has(list, kind, out e) && e.Label == "+50%" && list.Count == 1);
            EndRun(s);
            s = BeginRealRun(5000f);   // replay: a new run spends a new charge
            Check(tag + ": a replay spends the next charge", running() && held() == 0 && used() == 2);
            EndRun(s);
            s = BeginRealRun(5000f);
            Check(tag + ": with none left the run has no boost and no icon", !running() && held() == 0 && HudEntries().Count == 0);
            EndRun(s);

            // cloud: the counters round trip, merge by max, charged on merge
            Reset(5000f);
            Boosters.Buy(kind);
            Boosters.Buy(kind);
            begin(true);
            var snap = ProgressSnapshot.Capture(1000);
            Check(tag + ": the snapshot carries bought 2 / used 1", (haul ? snap.boostHaulBought : snap.boostFindsBought) == 2 && (haul ? snap.boostHaulUsed : snap.boostFindsUsed) == 1);
            foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
            snap.Apply();
            Check(tag + ": apply writes them back", held() == 1 && used() == 1);
            var newer = new ProgressSnapshot { savedAtUtc = 3000, currency = price * 2f };
            var older = new ProgressSnapshot { savedAtUtc = 1000, currency = 5000f };
            if (haul) { newer.boostHaulBought = 1; newer.boostHaulUsed = 1; older.boostHaulBought = 3; }
            else { newer.boostFindsBought = 1; newer.boostFindsUsed = 1; older.boostFindsBought = 3; }
            var merged = ProgressMerge.Merge(newer, older);
            Check(tag + ": merge keeps the larger counters and charges the purchases only the other side knows",
                  (haul ? merged.boostHaulBought : merged.boostFindsBought) == 3 && (haul ? merged.boostHaulUsed : merged.boostFindsUsed) == 1 &&
                  Mathf.Approximately(merged.currency, 0f) && Mathf.Approximately(ProgressMerge.UnpaidBoosters(newer, older), 2f * price));
            Check(tag + ": a save holding only this purchase counts as progress", (haul ? new ProgressSnapshot { boostHaulBought = 1 } : new ProgressSnapshot { boostFindsBought = 1 }).HasProgress());
            Check(tag + ": a season reset refunds it like any booster", Season2Migration.SpentOf(older).boosters == (long)(3f * price));
        }

        // both at once
        Reset(5000f);
        Boosters.BuyChestHaul();
        Boosters.BuyRareFinds();
        var run = BeginRealRun(5000f);
        Check("both boosts can be used in one run, one charge each", Boosters.RunHaulActive && Boosters.RunFindsActive && Boosters.HaulCharges == 0 && Boosters.FindsCharges == 0 && HudEntries().Count == 2);
        EndRun(run);
        Reset(0f);
    }

    // ---- 15: CHEST HAUL, the counts over many boxes ----
    static float[] BoxCounts(PickSource source, bool haul, bool finds, int boxes, int seed)
    {
        var rng = new System.Random(seed);
        DronePicks.Roll = () => (float)rng.NextDouble();
        Boosters.SetRunHaulForTest(haul);
        Boosters.SetRunFindsForTest(finds);
        var seen = new float[VaultLine.Most + 1];
        for (int i = 0; i < boxes; i++) seen[BoxGifts.Hauled(source, BoxGifts.RollTier((float)rng.NextDouble()))] += 100f / boxes;
        Boosters.ResetRun();
        DronePicks.Roll = null;
        return seen;
    }

    static bool Near(float[] got, float[] want, float within)
    {
        for (int i = 0; i < want.Length; i++) if (Mathf.Abs(got[i] - want[i]) > within) return false;
        return true;
    }

    static float Mean(float[] dist) { float m = 0f; for (int i = 0; i < dist.Length; i++) m += i * dist[i] / 100f; return m; }

    static void ChestBoostCounts()
    {
        Check("haul: 2 -> 3, 4 -> 6, 6 -> 9; an odd count rolls the half (3 -> 4 or 5, 5 -> 7 or 8)",
              BoostMath.Haul(2, 0f) == 3 && BoostMath.Haul(4, 0f) == 6 && BoostMath.Haul(6, 0f) == 9 &&
              BoostMath.Haul(3, .49f) == 5 && BoostMath.Haul(3, .5f) == 4 && BoostMath.Haul(5, .49f) == 8 && BoostMath.Haul(5, .5f) == 7);
        Boosters.ResetRun();
        int rolls = 0;
        DronePicks.Roll = () => { rolls++; return 0f; };
        bool plain = true;
        for (int t = 0; t < 4; t++)
            plain &= BoxGifts.Hauled(PickSource.EliteChest, (BoxTier)t) == BoxGifts.Count(PickSource.EliteChest, (BoxTier)t) &&
                     BoxGifts.Hauled(PickSource.BossVault, (BoxTier)t) == BoxGifts.Count(PickSource.BossVault, (BoxTier)t);
        Check("without the boost every box holds what it always did and no roll is taken", plain && rolls == 0);
        DronePicks.Roll = null;

        const int N = 200000;
        var elite = new[] { new float[10], new float[10] };
        var vault = new[] { new float[10], new float[10] };
        elite[0][2] = 70f; elite[0][3] = 22f; elite[0][4] = 8f;
        elite[1][3] = 70f; elite[1][4] = 11f; elite[1][5] = 11f; elite[1][6] = 8f;
        vault[0][3] = 70f; vault[0][4] = 22f; vault[0][5] = 6f; vault[0][6] = 2f;
        vault[1][4] = 35f; vault[1][5] = 35f; vault[1][6] = 22f; vault[1][7] = 3f; vault[1][8] = 3f; vault[1][9] = 2f;
        foreach (var source in new[] { PickSource.EliteChest, PickSource.BossVault })
        {
            var want = source == PickSource.EliteChest ? elite : vault;
            float[] without, with;
            ShopOdds.CountOdds(source, out without, out with);
            Check(source + ": the Shop's count table is the real one", Near(without, want[0], .001f) && Near(with, want[1], .001f));
            var plainCounts = BoxCounts(source, false, false, N, 11);
            var hauled = BoxCounts(source, true, false, N, 12);
            Debug.Log("[BOOSTERS] " + source + " mean items " + Mean(plainCounts).ToString("0.00") + " -> " + Mean(hauled).ToString("0.00"));
            Check(source + ": over " + N + " boxes the counts match the table without the boost", Near(plainCounts, want[0], .5f));
            Check(source + ": ... and with CHEST HAUL, 50% more on average", Near(hauled, want[1], .5f) && Mathf.Abs(Mean(hauled) - 1.5f * Mean(plainCounts)) < .03f);
            // both: the richer tiers, then the haul
            var both = new float[10];
            for (int t = 0; t < 4; t++)
            {
                int n = BoxGifts.Count(source, (BoxTier)t);
                both[BoostMath.Haul(n, 0f)] += BoxGifts.FindsTierOdds[t] * .5f;
                both[BoostMath.Haul(n, 1f)] += BoxGifts.FindsTierOdds[t] * .5f;
            }
            var got = BoxCounts(source, true, true, N, 13);
            Check(source + ": both together (richer tiers, then 50% more; mean " + Mean(got).ToString("0.00") + ")", Near(got, both, .5f) && Mean(got) > Mean(hauled));
        }

        // what a run actually queues (a chest taken from the upgrade queue, Random Mode or the air all come through Queue / Hauled)
        foreach (bool random in new[] { false, true })
        {
            RunLevel.ForceForTests = true;
            DronePicks.Roll = () => .25f;
            DronePicks.BeginRun(); DroneBuild.BeginRun();
            RandomMode.InRun = random;
            Boosters.SetRunHaulForTest(true);
            int hauledCards = BoxGifts.Queue(PickSource.EliteChest, BoxTier.Normal);
            Boosters.SetRunHaulForTest(false);
            DronePicks.BeginRun();
            int plainCards = BoxGifts.Queue(PickSource.EliteChest, BoxTier.Normal);
            Check("haul: a chest queues 3 upgrades instead of 2" + (random ? " in Random Mode too" : ""), hauledCards == 3 && plainCards == 2);
            RandomMode.InRun = false;
            DronePicks.BeginRun(); DroneBuild.BeginRun();
            DronePicks.Roll = null;
            RunLevel.ForceForTests = false;
        }

        // a real vault in a hauled run holds up to nine, and never more
        RunLevel.ForceForTests = true;
        var rng = new System.Random(5);
        DronePicks.Roll = () => (float)rng.NextDouble();
        Boosters.SetRunHaulForTest(true);
        int most = 0, fewest = 99;
        for (int i = 0; i < 30; i++)
        {
            DronePicks.BeginRun(); DroneBuild.BeginRun();
            BoxGifts.Queue(PickSource.BossVault, BoxTier.Legendary);
            if (!DronePicks.OpenNext() || DronePicks.Cards == null) { fewest = 0; break; }
            most = Mathf.Max(most, DronePicks.Cards.Length);
            fewest = Mathf.Min(fewest, DronePicks.Cards.Length);
            DronePicks.CollectVault();
        }
        Check("haul: a LEGENDARY vault opens with nine items (" + fewest + " to " + most + "), past the usual six", fewest == 9 && most == 9 && DronePicks.VaultMax == 9);
        Boosters.ResetRun();
        Check("haul: the next run's cap is six again", DronePicks.VaultMax == 6);
        DronePicks.BeginRun(); DroneBuild.BeginRun();
        DronePicks.Roll = null;
        RunLevel.ForceForTests = false;
    }

    // ---- 16: RARE FINDS, the odds ----
    static float[] CardRarities(PickSource source, int rolls, int seed)
    {
        var rng = new System.Random(seed);
        var seen = new float[4];
        for (int i = 0; i < rolls; i++) seen[(int)DronePickDeck.RollRarity(source, (float)rng.NextDouble())] += 100f / rolls;
        return seen;
    }

    // A squad that owns drones of every rarity: a box only raises what the squad has (two of the lowest, one of each other).
    static void MixedSquad()
    {
        DroneSquad.BeginRun(6);
        DroneBuild.BeginRun();
        int slot = 0;
        foreach (int r in new[] { 0, 0, 1, 2, 3 })
            foreach (var t in DroneTypes.DealPool)
                if (!DroneTypes.IsModule(t) && (int)DroneTypes.RarityOf(t) == r && !DroneBuild.Owns(t) && slot < DroneSquad.Slots && DroneBuild.SetType(slot, t, 1)) { slot++; break; }
    }

    static float[] GiftRarities(bool finds, int rolls)
    {
        MixedSquad();
        var rng = new System.Random(77);
        Boosters.SetRunFindsForTest(finds);
        var seen = new float[4];
        for (int i = 0; i < rolls; i++) seen[(int)DronePickDeck.GiftUpgrade(() => (float)rng.NextDouble()).rarity] += 100f / rolls;
        Boosters.SetRunFindsForTest(false);
        return seen;
    }

    static void ChestBoostRarity()
    {
        var level = BoostMath.Better(DronePickDeck.Odds[0]);
        Check("finds: level-up cards 72 / 23.5 / 4 / 0.5 -> 58 / 35.25 / 6 / 0.75", Near(level, new[] { 58f, 35.25f, 6f, .75f }, .001f));
        Check("finds: box tiers 70 / 22 / 6 / 2 -> 55 / 33 / 9 / 3", Near(BoxGifts.FindsTierOdds, new[] { 55f, 33f, 9f, 3f }, .001f));
        bool sound = true;
        foreach (var odds in new[] { DronePickDeck.Odds[0], DronePickDeck.Odds[1], DronePickDeck.Odds[2], BoxGifts.TierOdds, new[] { 5f, 95f, 0f, 0f }, new[] { 1f, 0f, 60f, 39f },
                                     new[] { 0f, 0f, 0f, 100f }, new[] { 100f, 0f, 0f, 0f }, new[] { 0f, 0f, 0f, 0f } })
        {
            var b = BoostMath.Better(odds);
            float a = 0f, c = 0f;
            for (int i = 0; i < 4; i++) { a += odds[i]; c += b[i]; sound &= b[i] >= 0f && (odds[i] > 0f || b[i] == 0f); }
            sound &= Mathf.Abs(a - c) < .001f;
        }
        Check("finds: the odds always add up, nothing goes negative (also where the lowest is small) and nothing appears from nothing", sound);
        Check("finds: a lowest rarity too small to give it all goes to 0, the rest share the total", Near(BoostMath.Better(new[] { 5f, 95f, 0f, 0f }), new[] { 0f, 100f, 0f, 0f }, .001f));

        Boosters.ResetRun();
        bool same = true;
        for (int i = 0; i < 1000; i++)   // (mid-step rolls: never on a boundary)
        {
            float at = (i + .5f) / 10f;
            foreach (PickSource src in new[] { PickSource.LevelUp, PickSource.EliteChest, PickSource.BossVault })
            {
                float sum = 0f;
                var want = PickRarity.Legendary;
                for (int k = 0; k < 4; k++) { sum += DronePickDeck.Odds[(int)src][k]; if (at < sum) { want = (PickRarity)k; break; } }
                same &= DronePickDeck.RollRarity(src, at / 100f) == want;
            }
        }
        Check("finds off: every roll gives the rarity it always did", same);

        const int N = 200000;
        var plain = CardRarities(PickSource.LevelUp, N, 21);
        Boosters.SetRunFindsForTest(true);
        var better = CardRarities(PickSource.LevelUp, N, 21);
        var tiers = new float[4];
        var rng = new System.Random(22);
        for (int i = 0; i < N; i++) tiers[(int)BoxGifts.RollTier((float)rng.NextDouble())] += 100f / N;
        Boosters.SetRunFindsForTest(false);
        Check("finds: " + N + " level-up cards land on the plain table without it", Near(plain, DronePickDeck.Odds[0], .4f));
        Check("finds: ... and on the boosted one with it", Near(better, level, .4f));
        Check("finds: box tiers land on 55 / 33 / 9 / 3", Near(tiers, BoxGifts.FindsTierOdds, .4f));

        // what a box hands over: items above the lowest rarity on offer, half again as likely
        var g0 = GiftRarities(false, 100000);
        var g1 = GiftRarities(true, 100000);
        var g2 = BoostMath.Better(g0);
        Debug.Log("[BOOSTERS] box items on a fresh squad " + g0[0].ToString("0.0") + "/" + g0[1].ToString("0.0") + "/" + g0[2].ToString("0.0") + "/" + g0[3].ToString("0.0") +
                  " -> " + g1[0].ToString("0.0") + "/" + g1[1].ToString("0.0") + "/" + g1[2].ToString("0.0") + "/" + g1[3].ToString("0.0"));
        Check("finds: box items too -- rarer ones 1.5x as likely, the lowest gives up the difference", Near(g1, g2, .8f) && g1[0] < g0[0] && g1[1] > g0[1]);
        int rolls = 0;
        MixedSquad();
        DronePickDeck.GiftUpgrade(() => { rolls++; return .3f; });
        int plainRolls = rolls;
        rolls = 0;
        MixedSquad();
        Boosters.SetRunFindsForTest(true);
        DronePickDeck.GiftUpgrade(() => { rolls++; return .3f; });
        Boosters.SetRunFindsForTest(false);
        Check("finds: the same single roll either way (" + plainRolls + " / " + rolls + ")", rolls == plainRolls);
    }

    // ---- 17: the price and the Shop's odds ----
    static void ChestBoostShop()
    {
        float dust = 0f;
        foreach (var t in MaxedReward.Tiers) dust += t.weight * (t.min + t.max) * .5f;
        dust /= MaxedReward.TotalWeight;
        float[] without, with;
        ShopOdds.CountOdds(PickSource.BossVault, out without, out with);
        float extraPerVault = Mean(with) - Mean(without);
        Check("haul never pays for itself: it takes " + (Boosters.ChestHaulPrice / dust).ToString("0") + " extra maxed-squad dust items in one run (about " +
              (Boosters.ChestHaulPrice / dust / extraPerVault).ToString("0") + " vaults)", Boosters.ChestHaulPrice / dust / extraPerVault > 20f);
        float run = 0f;
        for (int s = 1; s <= 12; s++) run += SimulatedDust(s * 104729 + 3, 4);
        run /= 12f;
        Check("neither boost is cheap enough to buy every run (over one run's earnings)", Boosters.RareFindsPrice > run && Boosters.ChestHaulPrice > Boosters.RareFindsPrice);

        foreach (var kind in new[] { Boosters.Kind.ChestHaul, Boosters.Kind.RareFinds })
        {
            var lines = ShopOdds.Lines(kind);
            Check(kind + ": the odds view has numbers without and with the boost", lines.FindAll(l => !l.heading && !l.note).Count >= 8 &&
                  lines.TrueForAll(l => l.heading || l.note || (l.without != null && l.with != null)));
        }
        var finds = ShopOdds.Lines(Boosters.Kind.RareFinds);
        Check("the odds view shows the level-up table as rolled", finds.Exists(l => l.label == "COMMON" && l.without == "72%" && l.with == "58%") &&
              finds.Exists(l => l.label == "RARE" && l.without == "23.5%" && l.with == "35.25%") && finds.Exists(l => l.label == "LEGENDARY" && l.without == "0.5%" && l.with == "0.75%") &&
              finds.Exists(l => l.label == "NORMAL" && l.without == "70%" && l.with == "55%"));
        var haul = ShopOdds.Lines(Boosters.Kind.ChestHaul);
        Check("... and the chest counts", haul.Exists(l => l.label == "9 rewards" && l.without == "-" && l.with == "2%") && haul.Exists(l => l.label == "2 rewards" && l.without == "70%" && l.with == "-"));
    }

    // ---- 13: ATOM RUSH ----
    static void AtomRush()
    {
        var kind = Boosters.Kind.AtomRush;
        Reset(2000f);
        var row = ShopCatalog.BoosterRow(kind);
        Check("rush: the Shop has the entry, named ATOM RUSH, 500 dust, with its description and icon",
              Boosters.AtomRushPrice == 500f && Boosters.Price(kind) == 500f && row.kind == ShopRowKind.AtomRush && row.IsBooster && row.title == "ATOM RUSH" && row.button == "500 DUST" &&
              row.subtitle == Boosters.Description(kind) && ShopIconArt.Get("booster_atom_rush") != null && BoosterHudSource.IconName(kind) == "booster_atom_rush" &&
              ShopCatalog.Rows().Exists(r => r.kind == ShopRowKind.AtomRush));
        Check("rush: it is a charge, not a clock", !Boosters.IsTimed(kind) && !Boosters.Owns(kind) && Boosters.Status(kind) == "");

        Check("rush: buying takes exactly 500 and holds one charge",
              Boosters.BuyAtomRush() == Boosters.BuyResult.Bought && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 1500f) &&
              Boosters.RushCharges == 1 && Boosters.BoughtRush == 1 && Boosters.Owns(kind) && Boosters.Status(kind) == "x1" && !Boosters.AnyActive);
        Boosters.Reload();
        Check("rush: a restart keeps the charge and the balance", Boosters.RushCharges == 1 && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 1500f));
        Check("rush: holding one does nothing until a run starts (the rates are normal)", !Boosters.RunRushActive && Mathf.Approximately(ShotAtomDrops.EnemyChance, WorldManager.CurrentIndex == WorldManager.RunStart ? .18f : .08f));

        // not enough dust / the hold limit
        Reset(499f);
        Check("rush: 499 dust cannot buy it", Boosters.BuyAtomRush() == Boosters.BuyResult.NotEnoughDust && Boosters.RushCharges == 0 && !Boosters.CanBuy(kind));
        Reset(100000f);
        int bought = 0;
        while (Boosters.BuyAtomRush() == Boosters.BuyResult.Bought && bought < 30) bought++;
        Check("rush: at most " + Boosters.MaxRushCharges + " charges are held", bought == Boosters.MaxRushCharges && Boosters.AtLimit(kind));

        // used only in the run it is spent in
        Reset(5000f);
        Boosters.BuyAtomRush();
        Boosters.BuyAtomRush();
        Check("rush: a practice run (no real dust) spends nothing", !Boosters.BeginRush(false) && Boosters.RushCharges == 2 && !Boosters.RunRushActive);
        startMenu.youAreInTutorial = true;
        Check("rush: the tutorial spends nothing", !Boosters.BeginRush(true) && Boosters.RushCharges == 2 && !Boosters.RunRushActive);
        startMenu.youAreInTutorial = false;
        Boosters.SetOn(kind, false);
        Check("rush: switched off in the Shop it is not spent", !Boosters.BeginRush(true) && Boosters.RushCharges == 2 && !Boosters.IsActive(kind));
        Boosters.SetOn(kind, true);
        Check("rush: a real run spends one charge and turns the rates up", Boosters.BeginRush(true) && Boosters.RushCharges == 1 && Boosters.UsedRush == 1 && Boosters.RunRushActive);
        Check("rush: the rates are x3 while it runs (enemy 8% -> 24% or starting level 18% -> 54%, cooldown 12 -> 6 s, elite 100%, boss second 100%)",
              Mathf.Approximately(ShotAtomDrops.EnemyChance, WorldManager.CurrentIndex == WorldManager.RunStart ? .54f : .24f) && Mathf.Approximately(ShotAtomDrops.EnemyCooldown, 6f) &&
              ShotAtomDrops.Rushed(ShotAtomTuning.EliteDropChance) == 1f && ShotAtomDrops.Rushed(1f) == 1f);
        Boosters.Reload();
        Check("rush: the spent charge is on disk (a restart keeps 1 held, 1 used)", Boosters.RushCharges == 1 && Boosters.UsedRush == 1);
        Boosters.BeginRush(true);
        Boosters.ResetRun();
        Check("rush: the next run's reset ends the effect (the rates are normal again) ", !Boosters.RunRushActive && Mathf.Approximately(ShotAtomDrops.EnemyChance, WorldManager.CurrentIndex == WorldManager.RunStart ? .18f : .08f));
        Check("rush: a run with no charge left gets no rush", !Boosters.BeginRush(true) && Boosters.RushCharges == 0 && !Boosters.RunRushActive && !Boosters.Owns(kind));

        // through the real run start (score.Awake)
        Reset(5000f);
        Boosters.BuyAtomRush();
        var s = BeginRealRun(5000f);
        Check("rush: score.Awake of a real run spends the charge and the run has the rush", Boosters.RunRushActive && Boosters.RushCharges == 0);
        // the HUD indicator: shown for that run only, as x3
        BoosterHudSource.Entry e;
        var list = HudEntries();
        Check("rush: the run HUD column shows the Atom Rush icon with x3", Has(list, kind, out e) && !e.timed && e.Label == "x3" && list.Count == 1);
        var host = new GameObject(BoosterHud.HostName);
        var hud = host.AddComponent<BoosterHud>();
        hud.SendMessage("Update");
        bool icon = false;
        foreach (var im in host.GetComponentsInChildren<Image>(false)) icon |= im.sprite != null && im.sprite == ShopIconArt.Get("booster_atom_rush");
        Check("... on the live column too", hud.VisibleCount == 1 && icon);
        Object.DestroyImmediate(host);
        EndRun(s);
        s = BeginRealRun(5000f);
        Check("rush: the next run has no rush and no icon (the charge was used up)", !Boosters.RunRushActive && HudEntries().Count == 0);
        EndRun(s);

        // cloud: counters round trip, merge by max, charged on merge
        Reset(5000f);
        Boosters.BuyAtomRush();
        Boosters.BuyAtomRush();
        Boosters.BeginRush(true);
        var snap = ProgressSnapshot.Capture(1000);
        Check("rush: the snapshot carries bought 2 / used 1", snap.boostRushBought == 2 && snap.boostRushUsed == 1);
        foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        snap.Apply();
        Check("rush: apply writes them back", Boosters.BoughtRush == 2 && Boosters.UsedRush == 1 && Boosters.RushCharges == 1);
        var newer = new ProgressSnapshot { savedAtUtc = 3000, currency = 1000f, boostRushBought = 1, boostRushUsed = 1 };
        var older = new ProgressSnapshot { savedAtUtc = 1000, currency = 5000f, boostRushBought = 3, boostRushUsed = 0 };
        var merged = ProgressMerge.Merge(newer, older);
        Check("rush: merge keeps the larger counters and charges the newer balance for the purchases only the other side knows (2 x 500)",
              merged.boostRushBought == 3 && merged.boostRushUsed == 1 && Mathf.Approximately(merged.currency, 0f) && Mathf.Approximately(ProgressMerge.UnpaidBoosters(newer, older), 1000f));
        Reset(0f);
    }
}
