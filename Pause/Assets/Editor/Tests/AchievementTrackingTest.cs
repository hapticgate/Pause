using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

// Every tracking hook family, driven by a simulated event: kills (enemy / rock /
// mine / blink), elites, bosses, worlds and loops, pickups, deaths, pauses, the
// shop, the atlas log, score and chain, speed, the blink-dodge probe, the toast --
// and the guards (tutorial, developer mode, not a real run) that give no progress.
public static class AchievementTrackingTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ATR] PASS  " : "[ATR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static bool U(string id) { return AchievementStore.IsUnlocked(AchievementCatalog.Find(id)); }
    static int C(string counter) { return AchievementStore.Counter(counter); }

    static GameObject Obj(string name, string tag)
    {
        var go = new GameObject(name);
        go.tag = tag;
        return go;
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        // a clean profile: no ships, worlds or atlas log from this machine's editor prefs
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        for (int i = 1; i <= shopingShips.RosterTotal; i++)
        {
            PlayerPrefs.DeleteKey("boughtship" + i);
            for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(i, n));
        }
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.Reload();
        var objs = new List<GameObject>();
        try
        {
            AchievementStores.Current = new FakeAchievementStore { available = false };
            Fresh();
            Achievements.ForceReal = true;
            Kills(objs);
            Elites();
            OldSaveElites();
            Bosses();
            Worlds();
            Pickups();
            Pauses();
            Score();
            Shop();
            AtlasLogHooks();
            Dodge(objs);
            Guards(objs);
            Meta();
            Toast();
            Calls();
        }
        finally
        {
            foreach (var o in objs) if (o != null) Object.DestroyImmediate(o);
            AchievementTracker.Disable();
            AchievementTracker.Clock = () => Time.time;
            Achievements.ForceReal = null;
            AchievementStores.Current = null;
            AchievementStore.ResetAll();
        }
        Debug.Log("[ATR] failures: " + fails);
        return fails;
    }

    static void Fresh()
    {
        AchievementStore.ResetAll();
        AchievementTracker.ResetRun();
    }

    static void Kills(List<GameObject> objs)
    {
        Fresh();
        var enemy = Obj("alien1(Clone)", "Enimey"); objs.Add(enemy);
        var rock = Obj("aestroid_brown(Clone)", "Astr"); objs.Add(rock);
        var mine = Obj("mine(Clone)", "Enimey"); objs.Add(mine);
        var bossShot = Obj("BossShot", "Enimey"); objs.Add(bossShot);
        AchievementTracker.OnKill(enemy, 0);
        Check("an enemy kill counts (kills 1)", C("kills") == 1 && C("rocks") == 0 && C("mines") == 0);
        AchievementTracker.OnKill(rock, 0);
        Check("a rock counts as a rock, not a kill", C("kills") == 1 && C("rocks") == 1);
        AchievementTracker.OnKill(mine, 0);
        Check("a rail mine is a kill AND a mine", C("kills") == 2 && C("mines") == 1);
        AchievementTracker.OnKill(bossShot, 0);
        Check("a boss part is neither", C("kills") == 2);
        Check("no blink kill yet", !U("pause_blink_kill"));
        AchievementTracker.OnKill(enemy, ScoreRules.TeleportKillBonus);
        Check("a kill with the blink bonus unlocks Correct Pause", U("pause_blink_kill") && C("kills") == 3);

        AchievementStore.SetCounter("kills", 249);
        AchievementTracker.OnKill(enemy, 0);
        Check("the 250th kill unlocks Gunner", U("kills_100") && !U("kills_1000"));
        AchievementStore.SetCounter("rocks", 999);
        AchievementTracker.OnKill(rock, 0);
        AchievementStore.SetCounter("mines", 49);
        AchievementTracker.OnKill(mine, 0);
        Check("1000 rocks / 50 mines unlock Rock Breaker / Minesweeper", U("rocks_500") && U("mines_25"));
        // through the game's own hook
        int kills = C("kills");
        collisionDetection.RecordKillAchievement(enemy);
        Check("collisionDetection.RecordKillAchievement feeds the tracker", C("kills") == kills + 1);

        Fresh();
        AchievementTracker.OnChain(14);
        Check("a 14-chain is not enough", !U("chain_10") && C("best_chain") == 14);
        AchievementTracker.OnChain(15);
        Check("a 15-chain unlocks Chain Reaction", U("chain_10"));
        Fresh();
        AchievementTracker.OnMegaDomino(Vector3.zero);
        Check("a MEGA DOMINO unlocks the hidden achievement", U("mega_domino"));
    }

    static void Elites()
    {
        Fresh();
        var defs = EliteCatalog.All;
        var space = defs.Where(d => d.WorldIndex == 0).ToArray();
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.PlayerWeapon);
        Check("an elite kill counts, one Space elite, but Elite Hunter needs 5", !U("elite_first") && C("elites") == 1 && C("elite_w0") == 1);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.PlayerWeapon);
        Check("the same elite again counts as a kill but not a new Space elite", C("elites") == 2 && C("elite_w0") == 1);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.Crash);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.Rail);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.FriendlyFire);
        Check("crash / rail / friendly fire are not the pilot's kills", C("elites") == 2);
        for (int i = 1; i < space.Length; i++) AchievementTracker.OnEliteKilled(space[i], EliteDamage.ShieldRam);
        Check("every Space elite unlocks Space Elites (" + space.Length + ") and the 5th elite kill: Elite Hunter", U("elite_space_all") && !U("elite_frost_all") && C("elites") >= 5 && U("elite_first"));
        Check("no blink strike yet", !U("elite_blink"));
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.Teleport);
        Check("an elite killed by a blink: Blink Strike (+ Correct Pause)", U("elite_blink") && U("pause_blink_kill"));
        AchievementStore.SetCounter("elites", 24);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.PlayerContact);
        Check("25 elites: Veteran Hunter", U("elite_10") && !U("elite_50"));
        AchievementStore.SetCounter("elites", 99);
        AchievementTracker.OnEliteKilled(space[0], EliteDamage.PlayerContact);
        Check("100 elites: Elite Exterminator", U("elite_50"));
        var verdant = defs.Where(d => d.WorldIndex == 2).ToArray();
        foreach (var d in verdant) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        Check("the Verdant elite completes Verdant Elites", U("elite_verdant_all"));
        foreach (var d in defs.Where(d => d.WorldIndex == 3)) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        foreach (var d in defs.Where(d => d.WorldIndex == 1)) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        Check("Frost and Ember sets complete too", U("elite_frost_all") && U("elite_ember_all"));
        Check("Tide, Storm and Desert sets are not done yet", !U("elite_tide_all") && !U("elite_storm_all") && !U("elite_desert_all"));
        foreach (var d in defs.Where(d => d.WorldIndex == 4)) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        Check("every Tide elite completes Tide Elites", U("elite_tide_all") && !U("elite_storm_all"));
        foreach (var d in defs.Where(d => d.WorldIndex == 5)) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        foreach (var d in defs.Where(d => d.WorldIndex == 6)) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        Check("every Storm and Desert elite completes their sets", U("elite_storm_all") && U("elite_desert_all") && C("elite_w5") == defs.Count(d => d.WorldIndex == 5) &&
              C("elite_w6") == defs.Count(d => d.WorldIndex == 6));
        var spire = defs.Where(d => d.WorldIndex == 7).ToArray();
        Check("Spire has elites (world index 7)", spire.Length > 0);
        if (spire.Length == 0) return;
        int before = C("elites");
        AchievementTracker.OnEliteKilled(spire[0], EliteDamage.PlayerWeapon);
        Check("a Spire elite kill counts toward the elite total and its own per-world counter (elite_w7)", C("elites") == before + 1 && C("elite_w7") == 1);
        AchievementTracker.OnEliteKilled(spire[0], EliteDamage.PlayerWeapon);
        Check("the same Spire elite again is not a new one", C("elite_w7") == 1);
        foreach (var d in spire) AchievementTracker.OnEliteKilled(d, EliteDamage.PlayerWeapon);
        Check("every Spire elite counts: elite_w7 == " + spire.Length + ", other worlds untouched", C("elite_w7") == spire.Length && C("elite_w6") == defs.Count(d => d.WorldIndex == 6));
    }

    // An older save: per-world counters for worlds 0..6 and elite flags only up to Desert. Recounting (after a cloud restore) keeps every
    // stored counter and gives Spire a counter from its flags (none: 0), and a Spire flag later recounts into elite_w7.
    static void OldSaveElites()
    {
        Fresh();
        var defs = EliteCatalog.All;
        for (int w = 0; w < 7; w++)
        {
            foreach (var d in defs.Where(d => d.WorldIndex == w)) AchievementStore.MarkElite(d.codexId);
            AchievementStore.SetCounter(AchievementCatalog.EliteCounter(w), defs.Count(d => d.WorldIndex == w) + 3);   // (a stored high-water mark above the flags)
        }
        AchievementStore.RecountDerived();
        bool kept = true;
        for (int w = 0; w < 7; w++) kept &= C("elite_w" + w) == defs.Count(d => d.WorldIndex == w) + 3;
        Check("an old save (counters for worlds 0..6) loads unchanged through RecountDerived, Spire starts at 0", kept && C("elite_w7") == 0);
        var spire = defs.First(d => d.WorldIndex == 7);
        AchievementStore.MarkElite(spire.codexId);
        AchievementStore.RecountDerived();
        Check("a Spire elite flag restored from the cloud recounts into elite_w7", C("elite_w7") == 1);
    }

    static void Bosses()
    {
        Fresh();
        AchievementTracker.OnBossFightStart();
        AchievementTracker.OnBossOutro(0, false);
        Check("a boss that warped away is no kill", !U("boss_space"));
        AchievementTracker.OnBossOutro(0, true);
        Check("destroying the Space boss: Archon Down + Untouchable", U("boss_space") && U("boss_no_hit") && C("bosses") == 1);
        AchievementStore.ResetAll();
        AchievementTracker.OnBossFightStart();
        AchievementTracker.OnPlayerHurt();
        AchievementTracker.OnBossOutro(1, true);
        Check("losing a heart in the fight: the boss falls, but no Untouchable", U("boss_frost") && !U("boss_no_hit"));
        AchievementTracker.OnBossFightStart();
        AchievementTracker.OnBossOutro(1, true);
        Check("a new fight starts clean: Untouchable", U("boss_no_hit"));
        AchievementTracker.OnBossOutro(1, true);
        Check("the same boss twice is one boss for Boss Collector", C("bosses") == 1);
        AchievementTracker.OnBossOutro(0, true);
        AchievementTracker.OnBossOutro(2, true);
        AchievementTracker.OnBossOutro(3, true);
        Check("Verdant and Ember fall; four of seven: no Boss Collector yet", U("boss_verdant") && U("boss_ember") && C("bosses") == 4 && !U("boss_all"));
        AchievementTracker.OnBossOutro(4, true);
        Check("the Tide boss counts", U("boss_tide") && !U("boss_storm") && !U("boss_desert"));
        AchievementTracker.OnBossOutro(5, false);
        Check("a Storm boss that warped away is no kill", !U("boss_storm"));
        AchievementTracker.OnBossOutro(5, true);
        Check("the Storm boss counts: Engine Stalled", U("boss_storm") && !U("boss_desert"));
        AchievementTracker.OnBossOutro(6, true);
        Check("the Desert boss counts: Dune Breaker", U("boss_desert"));
        Check("all seven worlds' bosses: Boss Collector", C("bosses") == 7 && U("boss_all"));
    }

    static void Worlds()
    {
        Fresh();
        AchievementTracker.OnWorldEntered(0);
        Check("Space is the start, no achievement", AchievementStore.UnlockedCount == 0);
        AchievementTracker.OnWorldEntered(1); AchievementTracker.OnWorldEntered(2); AchievementTracker.OnWorldEntered(3);
        Check("Frost, Verdant, Ember reached", U("world_frost_reached") && U("world_verdant_reached") && U("world_ember_reached"));
        AchievementTracker.OnWorldEntered(4);
        Check("Tide reached counts", U("world_tide_reached") && !U("world_storm_reached"));
        AchievementTracker.OnWorldEntered(5);
        Check("Storm reached counts", U("world_storm_reached") && !U("world_desert_reached"));
        AchievementTracker.OnWorldEntered(6);
        Check("Desert reached counts", U("world_desert_reached"));
        AchievementTracker.OnLoop(1);
        Check("one loop: Full Circle", U("loop_1") && !U("loop_2"));
        AchievementTracker.OnLoop(2);
        AchievementTracker.OnLoop(1);
        Check("two loops: Second Lap (a lower loop never lowers the best)", U("loop_2") && !U("loop_5") && C("best_loop") == 2);
        AchievementTracker.OnLoop(5);
        Check("five loops: Orbit Lifer", U("loop_5"));
    }

    static void Pickups()
    {
        Fresh();
        for (int i = 0; i < 399; i++) AchievementTracker.OnStar();
        Check("399 stars: not yet", !U("stars_150"));
        AchievementTracker.OnStar();
        Check("400 stars: Dust Gatherer", U("stars_150") && C("stars") == 400);
        for (int i = 0; i < 24; i++) AchievementTracker.OnDeath();
        Check("24 crashes: not yet", !U("deaths_10"));
        AchievementTracker.OnDeath();
        Check("25 crashes: Crash Course", U("deaths_10") && !U("deaths_100"));
        AchievementTracker.OnSecretPower();
        Check("a secret power: Secret Power", U("secret_power_first"));
        AchievementTracker.OnSpeedMilestone(1);
        Check("Flash", U("speed_flash") && !U("speed_speedster"));
        AchievementTracker.OnSpeedMilestone(2); AchievementTracker.OnSpeedMilestone(3);
        Check("Speedster and Super Sonic", U("speed_speedster") && U("speed_super_sonic"));
    }

    static void Pauses()
    {
        Fresh();
        AchievementTracker.OnWorldCleared();
        Check("clearing a world with no pause spent: Hold Your Breath", U("pause_no_pause_world"));
        AchievementStore.ResetAll();
        AchievementTracker.OnWorldEntered(1);
        AchievementTracker.OnPauseSpent();
        Check("the first pause spent: Paused", U("pause_first"));
        AchievementTracker.OnWorldCleared();
        Check("... but that world was not cleared without a pause", !U("pause_no_pause_world"));
        AchievementTracker.OnWorldEntered(2);
        AchievementTracker.OnWorldCleared();
        Check("the next world starts clean: it counts", U("pause_no_pause_world"));
        AchievementTracker.OnPauseCount(14);
        Check("14 pauses held: not yet", !U("pause_hoarder"));
        AchievementTracker.OnPauseCount(15);
        Check("15 pauses held: Time Banker", U("pause_hoarder"));
        for (int i = 0; i < 199; i++) AchievementTracker.OnTeleport(Vector3.zero, Vector3.right);
        Check("199 blinks: not yet", !U("pause_blink_100"));
        AchievementTracker.OnTeleport(Vector3.zero, Vector3.right);
        Check("200 blinks: Blink Master", U("pause_blink_100"));
        // through score.cs's own hooks
        AchievementStore.ResetAll();
        score.pauseCounter = 13;
        score.incromentPause();
        Check("score.incromentPause reaches the tracker (13 + 2 = 15)", U("pause_hoarder"));
    }

    static void Score()
    {
        Fresh();
        AchievementTracker.OnScore(4999);
        Check("4,999: not yet", !U("score_10k"));
        AchievementTracker.OnScore(5000);
        Check("5,000: Rookie Score", U("score_10k") && !U("score_50k"));
        AchievementTracker.OnScore(20000);
        Check("20,000: Ace Score", U("score_50k") && !U("score_150k"));
        AchievementTracker.OnScore(80000);
        Check("80,000: Legend Score", U("score_150k") && !U("score_1m"));
        AchievementTracker.OnScore(999999);
        Check("999,999: Million Score not yet", !U("score_1m"));
        AchievementTracker.OnScore(1000000);
        Check("1,000,000: Million Score", U("score_1m"));
        // the real event path: RunScore raises Scored while a scoring run is live
        AchievementStore.ResetAll();
        AchievementTracker.Enable();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true);
        var e = Obj("alien1", "Enimey");
        try
        {
            for (int i = 0; i < 30; i++) RunScore.OnKill(e, 0);
            Check("RunScore.Scored drives the score counter (" + C("best_score") + " of " + RunScore.Total + ")",
                  C("best_score") > 0 && C("best_score") <= RunScore.Total && C("best_score") >= RunScore.Total - 50);
            Check("RunScore.OnKill feeds the chain counter", C("best_chain") == RunScore.Parts.bestChain && C("best_chain") >= 10 && U("chain_10"));
        }
        finally { Object.DestroyImmediate(e); RunScore.EndRun(RunScore.RunId); AchievementTracker.Disable(); }
    }

    static void Shop()
    {
        Fresh();
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 5000f);
        PlayerPrefs.SetString("boughtship1", "True");
        bool bought = shopingShips.TryPurchase(2, shopingShips.CostFor(2));
        Check("buying a ship: Hangar Debut, dust spent counted, ships counted (bought " + bought + ", spent " + C("spent") + ", ships " + C("ships") + ")",
              bought && U("ship_first") && C("spent") == 300 && C("ships") == 2 && !U("ship_half"));
        foreach (int i in new[] { 3, 4, 5, 6, 8, 9 }) shopingShips.TryPurchase(i, 0f);   // (the Gold Warden, 7, opens at 7 other ships owned: bought last)
        Check("8 ships owned: Squadron (" + C("ships") + ")", C("ships") == 8 && U("ship_half") && !U("ship_all"));
        foreach (int i in new[] { 7, 10, 11, 12, 13, 14, 15 }) shopingShips.TryPurchase(i, 0f);
        Check("every ship owned: Fleet Admiral", C("ships") == PremiumShips.StandardCount && U("ship_all"));
        Check("a failed purchase changes nothing", !shopingShips.TryPurchase(2, 99999f) && C("spent") == 300);

        var res = ShipSkins.TryPurchase(2, 1);
        Check("buying a skin: Fresh Paint, price spent counted", res == ShipSkins.PurchaseResult.Bought && U("skin_first") && C("spent") == 300 + 50 && !U("skin_special"));
        ShipSkins.TryPurchase(2, ShipSkins.Special);
        Check("buying a Special skin: Special Edition", U("skin_special") && C("spent") == 300 + 50 + (int)ShipSkins.PriceOf(2, ShipSkins.Special));
        Check("not a full wardrobe yet", !U("skin_full_set"));
        ShipSkins.TryPurchase(2, 2); ShipSkins.TryPurchase(2, 3);
        Check("all skins of one ship: Full Wardrobe", U("skin_full_set"));
        AchievementStore.SetCounter("spent", 9900);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 5000f);
        ShipSkins.TryPurchase(3, 2);
        Check("10,000 spent: Big Spender", U("dust_spent_10000"));
        Fresh();
        AchievementStore.SetCounter("spent", 5);
        Check("an owned skin is not re-bought", ShipSkins.TryPurchase(2, 1) == ShipSkins.PurchaseResult.AlreadyOwned && C("spent") == 5);
    }

    static void AtlasLogHooks()
    {
        Fresh();
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.Reload();
        AchievementTracker.RefreshAtlasLog();
        Check("a fresh atlas log: the free entries count, nothing unlocked (" + AtlasLog.DiscoveredCount + " free, codex_10 " + U("codex_10") + ")", C("codex") == AtlasLog.DiscoveredCount && U("codex_10") == (AtlasLog.DiscoveredCount >= 20) && !U("codex_50"));
        // Field Guide: everything non-boss, non-elite of ONE world
        var world0 = AtlasLog.Entries.Where(e => (e.category == AtlasLogCategory.Enemies || e.category == AtlasLogCategory.Hazards) &&
                                              BossCatalog.Find(e.id) == null && EliteCatalog.FindByAtlasLogId(e.id) == null)
                                  .Where(e => { var d = EnemyRoster.FindByAtlasLogId(e.id); return d != null && d.world == 0; })
                                  .Select(e => e.id).ToArray();
        Check("Space has a field guide to complete (" + world0.Length + ")", world0.Length >= 4);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", world0.Take(world0.Length - 1)));
        AtlasLog.Reload();
        AchievementTracker.RefreshAtlasLog();
        Check("one entry short: no Field Guide", !U("codex_field_guide"));
        PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", world0));
        AtlasLog.Reload();
        AchievementTracker.RefreshAtlasLog();
        Check("a world fully catalogued: Field Guide", U("codex_field_guide"));

        // 75 entries
        PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", AtlasLog.Entries.Where(e => !e.secret).Take(100).Select(e => e.id)));
        AtlasLog.Reload();
        AchievementTracker.RefreshAtlasLog();
        Check("75+ entries: Cartographer", AtlasLog.DiscoveredCount >= 75 && U("codex_50"));
        // every entry (developer mode shows all, but the achievement needs real discoveries)
        PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", AtlasLog.Entries.Select(e => e.id)));
        PlayerPrefs.SetString("boughtship1", "True");
        for (int i = 2; i <= 15; i++) PlayerPrefs.SetString("boughtship" + i, "True");
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 3);
        AtlasLog.Reload();
        AchievementTracker.RefreshAtlasLog();
        Check("every entry discovered: Completionist (" + AtlasLog.DiscoveredCount + "/" + AtlasLog.Total + ")",
              AtlasLog.DiscoveredCount == AtlasLog.Total && U("codex_complete"));
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.Reload();
        CompletionistRetired();
        MasteryRetired();
    }

    // MASTERED AND GRAND MASTER ARE RETIRED (Mastery cards are never dealt): not live, not unlockable, not counted, never reported;
    // hidden from the list unless the player already earned one, who keeps it, can collect its dust, and still has it counted nowhere.
    static void MasteryRetired()
    {
        bool forced = RunLevel.ForceForTests, forcedOff = RunLevel.ForceOffForTests;
        try
        {
            RunLevel.ForceOffForTests = false; RunLevel.ForceForTests = true;
            Fresh();
            var first = AchievementCatalog.Find(LevelUpAchievements.MasteryFirst);
            var grand = AchievementCatalog.Find(LevelUpAchievements.MasteryAll);
            Check("both are still in the catalogue (ids reserved) and flagged retired", first != null && grand != null && AchievementCatalog.IsRetired(first) && AchievementCatalog.IsRetired(grand) &&
                  LevelUpAchievements.Owns(first.id) && LevelUpAchievements.Owns(grand.id) && AchievementCatalog.All.Length == AchievementCatalog.Count);
            Check("... neither is active, and neither can be unlocked", !AchievementCatalog.IsActive(first) && !AchievementCatalog.IsActive(grand) && !AchievementStore.Unlock(first) && !AchievementStore.Unlock(grand) && !U(first.id) && !U(grand.id));
            Check("... the total is the catalogue minus them (" + AchievementCatalog.ActiveCount + ")", AchievementCatalog.ActiveCount == AchievementCatalog.Count - 2);
            bool listed = false;
            foreach (var sec in AtlasLogAchievementsView.BuildSections()) foreach (var d in sec.defs) listed |= d == first || d == grand;
            Check("... not earned: hidden from the achievements list", !listed && !AchievementCatalog.IsListed(first) && !AchievementCatalog.IsListed(grand));
            var store = new PlayGamesAchievementStore();
            Check("... never reported", !AchievementCatalog.InStores(first) && !AchievementCatalog.InStores(grand) && !store.CanReport(first) && !store.CanReport(grand));

            // a player who earned both before the retirement keeps them
            PlayerPrefs.SetInt(first.unlockedKey, 1);
            PlayerPrefs.SetInt(grand.unlockedKey, 1);
            listed = false;
            int listedBoth = 0;
            foreach (var sec in AtlasLogAchievementsView.BuildSections()) foreach (var d in sec.defs) if (d == first || d == grand) listedBoth++;
            Check("an earned one is kept and listed", U(first.id) && U(grand.id) && listedBoth == 2 && AchievementCatalog.IsListed(first) && AchievementCatalog.IsListed(grand));
            Check("... still collectable once, but never in the counts or the total",
                  AchievementStore.IsClaimable(first) && AchievementStore.IsClaimable(grand) && AchievementStore.UnlockedCount == 0 && AchievementCatalog.ActiveCount == AchievementCatalog.Count - 2);
            int paid = AchievementStore.ClaimAll();
            Check("... claiming pays its dust (" + paid + ") and counts nothing", paid == first.Reward + grand.Reward && AchievementStore.IsClaimed(first) && AchievementStore.ClaimedCount == 0 && !AchievementStore.IsClaimable(grand));
        }
        finally
        {
            RunLevel.ForceForTests = forced; RunLevel.ForceOffForTests = forcedOff;
            Fresh();
        }
    }

    // COMPLETIONIST UNDER THE 2.0.0 RULES (dust level-ups on): the ten pickups that can no longer drop (6 shot atoms, 3 drone cores, the boss
    // drone recruit) are not part of the target, the totals or the tab counts; the target is exactly the set of entries obtainable in play,
    // and a save that already found all of those unlocks Completionist on the next check, even though its stored counter never moved.
    static void CompletionistRetired()
    {
        bool forced = RunLevel.ForceForTests, forcedOff = RunLevel.ForceOffForTests;
        try
        {
            RunLevel.ForceOffForTests = true; RunLevel.ForceForTests = false;   // (the OLD rules: the flag off, every entry counts)
            int oldRules = AtlasLog.Entries.Length;
            RunLevel.ForceOffForTests = false; RunLevel.ForceForTests = true;   // (the 2.0.0 rules)
            Fresh();
            var all = AtlasLogCatalogue.All;
            var live = AtlasLog.Entries;
            var left = all.Where(e => !live.Contains(e)).Select(e => e.id).ToList();
            var expected = new List<string>();
            foreach (var a in new[] { ShotAtom.Twin, ShotAtom.Pierce, ShotAtom.Split, ShotAtom.Ricochet, ShotAtom.Arc, ShotAtom.Rapid }) expected.Add(AtlasLogCatalogue.ShotAtomId(a));
            foreach (var m in new[] { DroneMode.Straight, DroneMode.Alternating, DroneMode.Aimed }) expected.Add(AtlasLogCatalogue.DroneCoreId(m));
            expected.Add(AtlasLogCatalogue.BossDroneId);
            Check("the requirement leaves out exactly the 10 retired pickups (" + left.Count + " left out, " + live.Length + " of " + all.Length + " in; the old rules asked " + oldRules + ")",
                  left.Count == 10 && expected.All(left.Contains) && live.Length == all.Length - 10 && AtlasLog.ReachableCount == live.Length && oldRules == all.Length);
            // the sources of those ten really are closed while the economy is on: no coin from an elite, a boss or an ordinary kill
            Check("no shot atom, drone core or boss drone recruit can drop (their sources are shut), so the left-out ten are unobtainable",
                  !ShotAtomDrops.OnEliteKilled(Vector3.zero, 0f) && !ShotAtomDrops.OnBossDestroyed(Vector3.zero, 0f, 0f, 0f) && !ShotAtomDrops.RollEnemyDrop(Vector3.zero, 0f));
            // the requirement set equals the set obtainable in play: every live entry is found by playing (a discovery, an owned ship, the log)
            // and the totals the player reads agree with it
            Fresh();
            PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
            AtlasLog.Reload();
            foreach (var e in live) if (e.category != AtlasLogCategory.Log && e.category != AtlasLogCategory.Ships) AtlasLog.Discover(e.id);
            PlayerPrefs.SetString("boughtship1", "True");
            for (int i = 2; i <= 15; i++) PlayerPrefs.SetString("boughtship" + i, "True");
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 3);
            foreach (int ship in ShipId.All) PlayerPrefs.SetString(ShipId.OwnedKey(ship), "True");
            AtlasLog.Reload();
            int tabsTotal = 0, tabsFound = 0;
            foreach (AtlasLogCategory c in System.Enum.GetValues(typeof(AtlasLogCategory))) { int t; tabsFound += AtlasLog.DiscoveredIn(c, out t); tabsTotal += t; }
            Check("finding every obtainable entry fills every total (" + AtlasLog.DiscoveredCount + " of " + AtlasLog.Total + ", tabs " + tabsFound + " of " + tabsTotal + ", target " + AtlasLog.ReachableCount + ")",
                  AtlasLog.DiscoveredCount == AtlasLog.Total && AtlasLog.Total == tabsTotal && tabsFound == tabsTotal && AtlasLog.ReachableCount == AtlasLog.Total && AchievementCatalog.Find("codex_complete").Target == AtlasLog.ReachableCount);
            // a stored counter that already equals the new target never moves again: the next check still unlocks it
            Fresh();
            PlayerPrefs.SetInt(AchievementStore.CounterKey(AchievementCatalog.CAtlasLog), AtlasLog.ReachableCount);
            Check("(setup) the counter sits at the target and Completionist is still locked", !U("codex_complete"));
            AchievementTracker.RefreshAtlasLog();
            Check("a save that already found every obtainable entry unlocks Completionist on the next check", U("codex_complete"));
            // one obtainable entry short: still locked
            Fresh();
            var missing = live.First(e => e.category == AtlasLogCategory.Enemies);
            PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", live.Where(e => e != missing).Select(e => e.id)));
            AtlasLog.Reload();
            AchievementTracker.RefreshAtlasLog();
            Check("one reachable entry short, it stays locked", !U("codex_complete") && AtlasLog.DiscoveredCount == AtlasLog.Total - 1);
        }
        finally
        {
            RunLevel.ForceForTests = forced; RunLevel.ForceOffForTests = forcedOff;
            PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
            AtlasLog.Reload();
        }
    }

    static GameObject Shot(List<GameObject> objs, Vector3 at)
    {
        var go = new GameObject("TestShot");
        go.transform.position = at;
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = .1f;
        col.isTrigger = true;
        go.AddComponent<EliteShotHitbox>();
        objs.Add(go);
        return go;
    }

    static void Dodge(List<GameObject> objs)
    {
        Fresh();
        float now = 10f;
        AchievementTracker.Clock = () => now;
        var shot = Shot(objs, new Vector3(2f, 3f, 0f));
        Physics2D.SyncTransforms();
        Check("no shot near: no dodge pending", !AchievementTracker.DodgePending);
        AchievementTracker.OnTeleport(new Vector3(-3f, 0f, 0f), new Vector3(1f, 1f, 0f));
        Check("a blink away from nothing is no dodge", !AchievementTracker.DodgePending);
        AchievementTracker.OnTeleport(new Vector3(2.2f, 3f, 0f), new Vector3(2.1f, 3.05f, 0f));
        Check("... nor one that lands on the shot", !AchievementTracker.DodgePending);
        AchievementTracker.OnTeleport(new Vector3(2.2f, 3f, 0f), new Vector3(-2f, -2f, 0f));
        Check("a blink out from beside a hostile shot starts the dodge", AchievementTracker.DodgePending);
        now = 10.5f; AchievementTracker.TickDodge();
        Check("half a second: not yet", !U("pause_perfect_dodge") && AchievementTracker.DodgePending);
        now = 11.1f; AchievementTracker.TickDodge();
        Check("a second survived: Perfect Pause", U("pause_perfect_dodge") && !AchievementTracker.DodgePending);

        AchievementStore.ResetAll();
        now = 20f;
        AchievementTracker.OnTeleport(new Vector3(2.2f, 3f, 0f), new Vector3(-2f, -2f, 0f));
        now = 20.4f;
        AchievementEvents.RaisePlayerHurt();
        now = 21.5f; AchievementTracker.TickDodge();
        Check("hurt within the second: no dodge", !U("pause_perfect_dodge") && !AchievementTracker.DodgePending);

        AchievementStore.ResetAll();
        AchievementTracker.DodgeProbeEnabled = false;
        now = 30f;
        AchievementTracker.OnTeleport(new Vector3(2.2f, 3f, 0f), new Vector3(-2f, -2f, 0f));
        Check("the probe can be switched off", !AchievementTracker.DodgePending);
        AchievementTracker.DodgeProbeEnabled = true;
        Object.DestroyImmediate(shot);
        AchievementTracker.Clock = () => Time.time;
    }

    static void Guards(List<GameObject> objs)
    {
        Fresh();
        var enemy = Obj("alien1", "Enimey"); objs.Add(enemy);
        Achievements.ForceReal = null;
        score.paysRealDust = false;
        AchievementTracker.OnKill(enemy, 0); AchievementTracker.OnStar(); AchievementTracker.OnDeath(); AchievementTracker.OnLoop(5);
        AchievementTracker.OnWorldEntered(3); AchievementTracker.OnPauseSpent(); AchievementTracker.OnSecretPower(); AchievementTracker.OnScore(99999);
        Check("tutorial / practice run (paysRealDust false): no progress at all", AchievementStore.UnlockedCount == 0 && C("kills") == 0 && C("stars") == 0);
        score.paysRealDust = true;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        AchievementTracker.OnKill(enemy, 0); AchievementTracker.OnStar(); AchievementTracker.OnLoop(5); AchievementTracker.OnBossOutro(0, true);
        AchievementTracker.OnShipBought(2, 600f); AchievementTracker.RefreshAtlasLog();
        Check("developer mode: no progress, in a run or in the shop", AchievementStore.UnlockedCount == 0 && C("kills") == 0 && C("spent") == 0);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        AchievementTracker.OnKill(enemy, 0);
        Check("a real run counts (paysRealDust true, developer mode off)", C("kills") == 1);
        score.paysRealDust = false;
        AchievementTracker.OnShipBought(2, 600f);
        Check("menu events do not need a run: a purchase counts", C("spent") == 600);
        Achievements.ForceReal = true;
    }

    static void Meta()
    {
        Fresh();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        AchievementTracker.OnTutorialDone();
        Check("tutorial done in developer mode: nothing", !U("meta_first_flight"));
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Achievements.ForceReal = null;
        score.paysRealDust = false;   // the tutorial scene is not a real run
        AchievementTracker.OnTutorialDone();
        Check("the tutorial completion counts even though the tutorial is not a real run", U("meta_first_flight"));
        AchievementTracker.OnSignedIn();
        Check("signing in: Logged On", U("meta_logged_on"));
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        AchievementStore.ResetAll();
        AchievementTracker.OnSignedIn();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Check("sign-in is not blocked by developer mode", U("meta_logged_on"));
        Achievements.ForceReal = true;
    }

    static void Toast()
    {
        Fresh();
        AchievementTracker.Enable();
        try
        {
            AchievementStore.Unlock(AchievementCatalog.Find("loop_1"));   // wired via AchievementStore.Unlocked; not gameS1: silent
            Check("an unlock outside a run raises no toast and does not throw", AtlasLogToast.Current == null || !AtlasLogToast.Current.Showing);
            Check("the toast heading", AchievementTracker.ToastHeading == "ACHIEVEMENT UNLOCKED");
            Check("the toast icon is the badge (or its placeholder)", AchievementArt.For("loop_1") != null);
        }
        finally { AchievementTracker.Disable(); }
    }

    static void Calls()
    {
        // the call sites exist where the plan puts them
        string root = System.IO.Path.GetFullPath("Assets/Scripts");
        System.Func<string, string> read = p => System.IO.File.ReadAllText(System.IO.Path.Combine(root, p));
        Check("hook: WorldManager.Advance reports worlds, loops and cleared worlds",
              read("Worlds/WorldManager.cs").Contains("AchievementTracker.OnWorldEntered") && read("Worlds/WorldManager.cs").Contains("AchievementTracker.OnLoop") &&
              read("Worlds/WorldManager.cs").Contains("AchievementTracker.OnWorldCleared"));
        Check("hook: BossEncounter fight start and outro", read("Bosses/BossEncounter.cs").Contains("AchievementTracker.OnBossFightStart") &&
              read("Bosses/BossEncounter.cs").Contains("AchievementTracker.OnBossOutro"));
        Check("hook: collisionDetection raises PlayerHurt, death, stars", read("Ship/collisionDetection.cs").Contains("AchievementEvents.RaisePlayerHurt") &&
              read("Ship/collisionDetection.cs").Contains("AchievementTracker.OnDeath") && read("Ship/collisionDetection.cs").Contains("AchievementTracker.OnStar"));
        Check("hook: shop, skins, secret power, pauses, blinks",
              read("Shop/shopingShips.cs").Contains("AchievementTracker.OnShipBought") && read("Ship/ShipSkins.cs").Contains("AchievementTracker.OnSkinBought") &&
              read("Gameplay/Weapons/SecretPowers.cs").Contains("AchievementTracker.OnSecretPower") && read("Core/score.cs").Contains("AchievementTracker.OnPauseSpent") &&
              read("Ship/movePlayer.cs").Contains("AchievementTracker.OnTeleport"));
        Check("the old achievement code is gone", !System.IO.File.Exists(System.IO.Path.Combine(root, "Core/achievementAPICalls.cs")) &&
              !System.IO.File.Exists(System.IO.Path.Combine(root, "Core/AchievementTiers.cs")) && !System.IO.File.Exists(System.IO.Path.Combine(root, "Core/StringHolder.cs")));
    }
}
