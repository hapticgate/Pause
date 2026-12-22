using System;
using System.Collections.Generic;

// The 74 achievements in one reviewable table (docs/achievements-redesign.md
// has the design; this is its code form, and the store CSV exporter and the
// tests read it). Ids are stable snake_case keys: they name the saved state,
// the badge art (Resources/Achievements/<id>) and the store rows.
//
// All 74 base ones are live. 22 of the 24 dust level-up ones are live; Mastered and Grand Master are retired (IsRetired).
//
// Counters (lifetime, shared between achievements):
//   kills rocks mines elites stars deaths blinks spent   Add()ed per event
//   home_kills                                           ships tapped down on the home screen (TitleScreenTraffic)
//   ships atlas log bosses elite_w0..7                       recounted from owned state
//   best_chain best_loop best_score                      SetAtLeast()
public static class AchievementCatalog
{
    // Star dust paid per achievement (1.3.0): a curve over its store points (5 .. 40, how hard it is), 10 at the bottom up to
    // RewardTop = 50 at the top, in steps of 5:  10 + 40 x ((points - 5) / 35)^0.8.  Every badge also pays at least its old
    // reward + 5 (Bronze / Silver 5 -> 10, Gold / Platinum 25 -> 30), so nothing pays less than before. Points -> dust:
    //   5 -> 10   10 -> 20   15 -> 25   20 -> 30   25 -> 35   35 -> 45   40 -> 50   (Gold / Platinum never under 30)
    // Achievements already claimed stay claimed and are not topped up: the new amounts apply to claims made from now on.
    public const int RewardBottom = 10, RewardTop = 50, RewardStep = 5;
    public const int PointsLow = 5, PointsHigh = 40;
    public const int RewardFloorStandard = 10, RewardFloorHard = 30;   // old 5 / 25, +5
    const double RewardCurve = .8;

    public static int RewardFor(int points, AchievementTier tier)
    {
        double t = Math.Max(0.0, Math.Min(1.0, (points - PointsLow) / (double)(PointsHigh - PointsLow)));
        double raw = RewardBottom + (RewardTop - RewardBottom) * Math.Pow(t, RewardCurve);
        int curved = (int)Math.Round(raw / RewardStep, MidpointRounding.AwayFromZero) * RewardStep;
        int floor = tier >= AchievementTier.Gold ? RewardFloorHard : RewardFloorStandard;
        return Math.Min(RewardTop, Math.Max(floor, curved));
    }

    // Every achievement's reward added up (what claiming them all pays).
    public static int TotalReward
    {
        get
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (!IsRetired(All[i])) n += All[i].Reward;   // a retired badge cannot be claimed unless earned
            return n;
        }
    }
    public const int Count = 98;        // 74 + the 24 dust level-up ones (LevelUpAchievements; 2 of them retired), hidden while their flag is off
    public static int RetiredCount { get { return LevelUpAchievements.Retired.Length; } }   // Mastered and Grand Master: in the catalogue (ids reserved) but not live, see IsRetired
    public const int BaseCount = 74;    // live whatever the dust level-ups flag says
    public const int TotalPoints = 1000;

    // Single-run score thresholds. The design table had 10k / 50k / 150k, but a
    // whole first pass Space -> Ember scores ~6,600 and a second loop ~8,100
    // (ScoreRules), so they were recalibrated (ids keep their art names).
    public const int ScoreRookie = 5000, ScoreAce = 20000, ScoreLegend = 80000, ScoreMillion = 1000000;

    public const string CKills = "kills", CRocks = "rocks", CMines = "mines", CElites = "elites", CStars = "stars",
        CDeaths = "deaths", CBlinks = "blinks", CSpent = "spent", CShips = "ships", CAtlasLog = "codex",
        CBosses = "bosses", CHomeKills = "home_kills", CLowDust = "low_dust", CChain = "best_chain", CLoop = "best_loop", CScore = "best_score";

    public static string EliteCounter(int world) { return "elite_w" + world; }
    // One per-world elite counter for every world the game defines (EnemyRoster.WorldKeys: Spire, world 8, included), whatever the release
    // switch says -- an elite of a world the loop cannot reach never dies, so counting it early is harmless. Derived, not a magic number.
    public static int EliteWorlds { get { return EnemyRoster.WorldKeys.Length; } }

    static AchievementDef D(string id, string title, string desc, int pts, AchievementTier tier, AchievementGroup group,
                            string hook, string counter = null, int target = 0, Func<int> dyn = null, int steps = 0,
                            bool hidden = false)
    {
        return new AchievementDef(id, title, desc, pts, tier, group, hook, counter, target, dyn, steps, hidden);
    }

    const AchievementTier B = AchievementTier.Bronze, S = AchievementTier.Silver, G = AchievementTier.Gold, P = AchievementTier.Platinum;
    const AchievementGroup Meta = AchievementGroup.Meta, World = AchievementGroup.World, Boss = AchievementGroup.Boss,
        Elite = AchievementGroup.Elite, Enemy = AchievementGroup.Enemy, Cdx = AchievementGroup.AtlasLog,
        Coll = AchievementGroup.Collection, Dust = AchievementGroup.Dust, Skill = AchievementGroup.Skill, Pause = AchievementGroup.Pause;

    // How many elites a world defines (grows as elites are added).
    static int EliteCount(int world)
    {
        int n = 0;
        var all = EliteCatalog.All;
        for (int i = 0; i < all.Length; i++) if (all[i].WorldIndex == world) n++;
        return n;
    }

    public static readonly AchievementDef[] All =
    {
        D("meta_first_flight", "First Flight", "Finish the tutorial and take your first real run.", 5, B, Meta, "ColdOpen -> AchievementTracker.OnTutorialDone"),
        D("meta_logged_on", "Logged On", "Sign in to Google Play Games or Game Center.", 5, B, Meta, "CloudSync.OnSignedIn -> AchievementTracker.OnSignedIn"),
        D("world_frost_reached", "Cold Front", "Reach the Frost world.", 5, B, World, "WorldManager.Advance/Start -> OnWorldEntered(1)"),
        D("world_verdant_reached", "Into the Green", "Reach the Verdant world.", 5, S, World, "WorldManager.Advance/Start -> OnWorldEntered(2)"),
        D("world_ember_reached", "Trial by Fire", "Reach the Ember world.", 10, S, World, "WorldManager.Advance/Start -> OnWorldEntered(3)"),
        D("world_tide_reached", "Deep Water", "Reach the Tide world.", 20, S, World, "WorldManager.Advance/Start -> OnWorldEntered(4)"),
        D("world_storm_reached", "Eye of the Storm", "Reach the Storm world.", 5, S, World, "WorldManager.Advance/Start -> OnWorldEntered(5)"),
        D("world_desert_reached", "Shifting Sands", "Reach the Desert world.", 5, S, World, "WorldManager.Advance/Start -> OnWorldEntered(6)"),
        D("loop_1", "Full Circle", "Complete a full loop of every world.", 25, G, World, "WorldManager.Advance loop -> OnLoop", CLoop, 1),
        D("loop_2", "Second Lap", "Complete two loops in a single run.", 25, G, World, "WorldManager.Advance loop -> OnLoop", CLoop, 2),
        D("loop_5", "Orbit Lifer", "Complete five loops in a single run.", 40, P, World, "WorldManager.Advance loop -> OnLoop", CLoop, 5),
        D("boss_space", "Archon Down", "Defeat the Void Archon.", 5, S, Boss, "BossEncounter.BeginOutro -> OnBossOutro(0)"),
        D("boss_frost", "Leviathan Slain", "Defeat the Hoarfrost Leviathan.", 15, S, Boss, "BossEncounter.BeginOutro -> OnBossOutro(1)"),
        D("boss_verdant", "Bloom Queen Felled", "Defeat the Bloom Queen.", 20, S, Boss, "BossEncounter.BeginOutro -> OnBossOutro(2)"),
        D("boss_ember", "Drake Slayer", "Defeat the Cinder Drake.", 25, G, Boss, "BossEncounter.BeginOutro -> OnBossOutro(3)"),
        D("boss_tide", "Tide Turner", "Defeat the Tide boss.", 25, G, Boss, "BossEncounter.BeginOutro -> OnBossOutro(4)"),
        D("boss_storm", "Engine Stalled", "Defeat the Tempest Engine.", 25, G, Boss, "BossEncounter.BeginOutro -> OnBossOutro(5)"),
        D("boss_desert", "Dune Breaker", "Defeat the Dune-Eater.", 20, G, Boss, "BossEncounter.BeginOutro -> OnBossOutro(6)"),
        D("boss_no_hit", "Untouchable", "Defeat a boss without losing a heart.", 25, G, Boss, "AchievementEvents.PlayerHurt + BossEncounter fight start/outro"),
        D("boss_all", "Boss Collector", "Defeat every live world's boss.", 35, P, Boss, "BossEncounter.BeginOutro (distinct worlds)", CBosses, 0, () => WorldManager.LiveWorldCount, steps: 7),
        D("elite_first", "Elite Hunter", "Destroy 5 elite ships.", 5, B, Elite, "EliteShip.Died", CElites, 5),
        D("elite_10", "Veteran Hunter", "Destroy 25 elite ships.", 10, S, Elite, "EliteShip.Died", CElites, 25, steps: 25),
        D("elite_50", "Elite Exterminator", "Destroy 100 elite ships.", 25, G, Elite, "EliteShip.Died", CElites, 100, steps: 100),
        D("elite_space_all", "Space Elites", "Down every Space elite.", 10, S, Elite, "EliteShip.Died (EliteCatalog world 0)", "elite_w0", 0, () => EliteCount(0), steps: 4),
        D("elite_frost_all", "Frost Elites", "Down every Frost elite.", 20, S, Elite, "EliteShip.Died (EliteCatalog world 1)", "elite_w1", 0, () => EliteCount(1), steps: 5),
        D("elite_verdant_all", "Verdant Elites", "Down every Verdant elite.", 10, S, Elite, "EliteShip.Died (EliteCatalog world 2)", "elite_w2", 0, () => EliteCount(2)),
        D("elite_ember_all", "Ember Elites", "Down every Ember elite.", 25, G, Elite, "EliteShip.Died (EliteCatalog world 3)", "elite_w3", 0, () => EliteCount(3), steps: 6),
        D("elite_tide_all", "Tide Elites", "Down every Tide elite.", 5, S, Elite, "EliteShip.Died (EliteCatalog world 4)", "elite_w4", 0, () => EliteCount(4), steps: 5),
        D("elite_storm_all", "Storm Elites", "Down every Storm elite.", 5, S, Elite, "EliteShip.Died (EliteCatalog world 5)", "elite_w5", 0, () => EliteCount(5), steps: 5),
        D("elite_desert_all", "Desert Elites", "Down every Desert elite.", 5, S, Elite, "EliteShip.Died (EliteCatalog world 6)", "elite_w6", 0, () => EliteCount(6), steps: 6),
        D("elite_blink", "Blink Strike", "Destroy an elite with a pause blink.", 5, S, Elite, "EliteShip.Died (cause Teleport)"),
        D("kills_100", "Gunner", "Destroy 250 enemies.", 5, B, Enemy, "collisionDetection.AwardDestroyedTarget", CKills, 250, steps: 250),
        D("kills_1000", "Hundredfold", "Destroy 2,000 enemies.", 5, S, Enemy, "collisionDetection.AwardDestroyedTarget", CKills, 2000, steps: 2000),
        D("kills_5000", "Warlord", "Destroy 5,000 enemies.", 25, G, Enemy, "collisionDetection.AwardDestroyedTarget", CKills, 5000, steps: 5000),
        D("rocks_500", "Rock Breaker", "Destroy 1,000 asteroids and rocks.", 5, B, Enemy, "collisionDetection.AwardDestroyedTarget (tag Astr)", CRocks, 1000, steps: 1000),
        D("mines_25", "Minesweeper", "Destroy 50 rail mines.", 5, B, Enemy, "collisionDetection.AwardDestroyedTarget (EnemyRole.Mine)", CMines, 50, steps: 50),
        D("chain_10", "Chain Reaction", "Reach a 15-kill chain.", 5, S, Enemy, "RunScore.OnKill chain", CChain, 15),
        D("mega_domino", "MEGA DOMINO", "Trigger a MEGA DOMINO.", 10, S, Enemy, "DeathCrashDomino.MegaDominoStarted", hidden: true),
        D("codex_10", "Curious Pilot", "Discover 20 Atlas Log entries.", 5, B, Cdx, "AtlasLog.Discovered", CAtlasLog, 20, steps: 20),
        D("codex_50", "Cartographer", "Discover 75 Atlas Log entries.", 5, S, Cdx, "AtlasLog.Discovered", CAtlasLog, 75, steps: 75),
        D("codex_field_guide", "Field Guide", "Fully catalogue one world's enemies and hazards.", 10, S, Cdx, "AtlasLog.Discovered (per-world sets)"),
        D("codex_complete", "Completionist", "Discover every Atlas Log entry.", 35, P, Cdx, "AtlasLog.Discovered", CAtlasLog, 0, () => AtlasLog.ReachableCount),
        D("ship_first", "Hangar Debut", "Buy your first ship.", 5, B, Coll, "shopingShips.TryPurchase"),
        D("ship_half", "Squadron", "Own half the hangar.", 15, S, Coll, "shopingShips.TryPurchase", CShips, 8, steps: 8),
        D("ship_all", "Fleet Admiral", "Own every ship.", 40, P, Coll, "shopingShips.TryPurchase", CShips, 0, () => PremiumShips.StandardCount),
        D("skin_first", "Fresh Paint", "Buy your first ship skin.", 5, B, Coll, "ShipSkins.TryPurchase"),
        D("skin_special", "Special Edition", "Buy a Special skin.", 5, S, Coll, "ShipSkins.TryPurchase"),
        D("skin_full_set", "Full Wardrobe", "Own all skins for one ship.", 25, G, Coll, "ShipSkins.TryPurchase"),
        D("secret_power_first", "Secret Power", "Unleash a ship's secret power.", 5, B, Coll, "SecretPowerController.Fire"),
        D("stars_150", "Dust Gatherer", "Collect 400 star dust pickups.", 5, B, Dust, "collisionDetection pickup", CStars, 400, steps: 400),
        D("stars_1000", "Dust Hoarder", "Collect 2,000 star dust pickups.", 20, S, Dust, "collisionDetection pickup", CStars, 2000, steps: 2000),
        D("stars_5000", "Dust Baron", "Collect 5,000 star dust pickups.", 25, G, Dust, "collisionDetection pickup", CStars, 5000, steps: 5000),
        D("dust_spent_10000", "Big Spender", "Spend 10,000 star dust in the shop.", 15, S, Dust, "shopingShips/ShipSkins.TryPurchase", CSpent, 10000, steps: 10000),
        D("score_10k", "Rookie Score", "Score " + ScoreRookie.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " points in a run.", 5, B, Skill, "RunScore.Scored / Bank", CScore, ScoreRookie),
        D("score_50k", "Ace Score", "Score " + ScoreAce.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " points in a run.", 20, S, Skill, "RunScore.Scored / Bank", CScore, ScoreAce),
        D("score_150k", "Legend Score", "Score " + ScoreLegend.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " points in a run.", 35, P, Skill, "RunScore.Scored / Bank", CScore, ScoreLegend),
        D("score_1m", "Million Score", "Score " + ScoreMillion.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " points in a run.", 35, P, Skill, "RunScore.Scored / Bank", CScore, ScoreMillion),
        D("speed_flash", "Flash", "Reach the speed cap.", 15, S, Skill, "SpeedMilestones.Step"),
        D("speed_speedster", "Speedster", "Break the speed limit.", 20, S, Skill, "SpeedMilestones.Step"),
        D("speed_super_sonic", "Super Sonic", "Max out the limit break.", 35, P, Skill, "SpeedMilestones.Step"),
        D("deaths_10", "Crash Course", "Crash 25 times.", 5, B, Skill, "collisionDetection death", CDeaths, 25, steps: 25),
        D("deaths_100", "Frequent Flyer", "Crash 150 times.", 5, S, Skill, "collisionDetection death", CDeaths, 150, steps: 150, hidden: true),
        D("pause_first", "Paused", "Spend your first pause.", 5, B, Pause, "score.pauseCounterFunction"),
        D("pause_blink_kill", "Correct Pause", "Destroy an enemy by blinking onto it.", 5, B, Pause, "AwardDestroyedTarget bonusPoints > 0"),
        D("pause_blink_100", "Blink Master", "Blink 200 times.", 5, S, Pause, "movePlayer teleport", CBlinks, 200, steps: 200),
        D("pause_no_pause_world", "Hold Your Breath", "Clear a world without spending a pause.", 20, S, Pause, "score.pauseCounterFunction + WorldManager.Advance"),
        D("pause_hoarder", "Time Banker", "Hold 15 pauses at once.", 10, S, Pause, "score.incromentPause"),
        D("pause_perfect_dodge", "Perfect Pause", "Blink out of a hostile shot's path.", 25, G, Pause, "movePlayer teleport probe + AchievementEvents.PlayerHurt", hidden: true),
        D("escape_danger_10", "Hot Escape", "Survive 10 portal danger levels in a single escape.", 5, G, Skill, "PortalPressure.Tick -> AchievementTracker.OnDangerSurvived(10)"),
        // the orbit slingshot (PlanetSkip; 1.3.0): in game only (user, 2026-12-06), so no store row and score_1m keeps its 35
        D(PlanetSkip.AchievementId, "Slingshot", "Outlast portal danger 10 and get slung past a planet.", 5, G, World, "WorldManager.SlingAdvance -> PlanetSkip.RecordSkip (first skip ever)"),
        // in game only (InGameOnly): no Play Games / Game Center row, never reported
        D("meta_target_practice", "Target Practice", "Destroy 10 ships on the home screen.", 5, B, Meta, "TitleScreenTraffic.ShipTappedDown -> AchievementTracker.OnHomeShipTapped", CHomeKills, 10, steps: 10),
        // the altitude change's low pass (in game only, like Target Practice)
        D("low_treetop_flyer", "Treetop Flyer", "Fly a whole low pass without losing a heart.", 5, S, Skill, "AltitudeChange.Tally -> AchievementTracker.OnLowPass (clean)"),
        D("low_dust_skimmer", "Dust Skimmer", "Collect 500 star dust during low passes.", 5, B, Dust, "AltitudeChange.Tally -> AchievementTracker.OnLowPass (dust)", CLowDust, LowDustTarget, steps: LowDustTarget),
        // DUST LEVEL-UPS (LevelUpAchievements; docs/dust-levelup.md): in game only, and hidden / inactive while the flag is off
        D("lvl_run_5", "Warming Up", "Reach run level 5.", 5, B, Skill, "RunLevel.AddXp -> LevelUpAchievements.OnLevel", LevelUpAchievements.CBestLevel, 5),
        D("lvl_run_10", "Double Digits", "Reach run level 10.", 15, S, Skill, "RunLevel.AddXp -> LevelUpAchievements.OnLevel", LevelUpAchievements.CBestLevel, 10),
        D("lvl_run_15", "Long Haul", "Reach run level 15.", 35, P, Skill, "RunLevel.AddXp -> LevelUpAchievements.OnLevel", LevelUpAchievements.CBestLevel, 15),
        D("dust_pieces_500", "Dust Catcher", "Catch 500 pieces of dropped star dust.", 5, B, Dust, "collisionDetection.starCaught -> LevelUpAchievements.OnPieceCaught", LevelUpAchievements.CPieces, 500),
        D("dust_pieces_5000", "Dust Devil", "Catch 5,000 pieces of dropped star dust.", 15, S, Dust, "collisionDetection.starCaught -> LevelUpAchievements.OnPieceCaught", LevelUpAchievements.CPieces, 5000),
        D("dust_pieces_50000", "Star Vacuum", "Catch 50,000 pieces of dropped star dust.", 40, P, Dust, "collisionDetection.starCaught -> LevelUpAchievements.OnPieceCaught", LevelUpAchievements.CPieces, 50000),
        D(LevelUpAchievements.Streak, "Perfect Pitch", "Catch 15 pieces of star dust in one unbroken streak.", 10, S, Skill, "collisionDetection.starCaught -> LevelUpAchievements.OnPieceCaught (DustStreak)"),
        D(LevelUpAchievements.BossSweep, "Clean Sweep", "Catch every piece of a boss's star dust burst.", 25, G, Dust, "DustDrops.OnBurstPieceCaught -> LevelUpAchievements.OnBossBurstCleared"),
        D(LevelUpAchievements.ChestFirst, "Salvage Rights", "Open an elite chest.", 5, B, Coll, "DroneChestPickup.Open -> LevelUpAchievements.OnEliteChestOpened"),
        D(LevelUpAchievements.ChestEpic, "Purple Haul", "Take an Epic card from an elite chest.", 10, S, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D(LevelUpAchievements.CardRare, "Blue Ribbon", "Take a Rare upgrade card.", 5, B, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D(LevelUpAchievements.CardEpic, "Epic Find", "Take an Epic upgrade card.", 10, S, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D(LevelUpAchievements.CardLegendary, "Gold Standard", "Take a Legendary upgrade card.", 25, G, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D(LevelUpAchievements.FusionFirst, "Better Together", "Evolve a drone with its module, or fuse two evolutions.", 15, S, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D("lvl_fusion_all", "Fusion Reactor", "Make every evolution: a drone at L7 with its module.", 25, G, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken", LevelUpAchievements.CFusions, dyn: () => DroneTypes.ActiveCombos.Length),
        D(LevelUpAchievements.DroneL5, "Top of the Class", "Level a drone to L" + DroneTypes.MaxLevel + ".", 10, S, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D(LevelUpAchievements.SquadL5, "Dream Team", "Fly a full squad with every drone at L" + DroneTypes.MaxLevel + ".", 35, P, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        // RETIRED (LevelUpAchievements.Retired): Mastery cards are never dealt. Kept only so a player who earned one still has it.
        D(LevelUpAchievements.MasteryFirst, "Mastered", "Give a drone its Mastery.", 20, G, Coll, "retired: Mastery cards are never dealt"),
        D(LevelUpAchievements.MasteryAll, "Grand Master", "Earn the Mastery of every drone type.", 40, P, Coll, "retired: Mastery cards are never dealt"),
        D(LevelUpAchievements.RecruitFull, "Full House", "Recruit until the squad is at its cap.", 20, G, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D("lvl_reroll_10", "Second Opinion", "Reroll 10 picks.", 5, B, Coll, "DronePicks.Reroll -> LevelUpAchievements.OnReroll", LevelUpAchievements.CRerolls, 10),
        D("lvl_banish_10", "Not In My Squad", "Banish 10 upgrades.", 5, B, Coll, "DronePicks.Banish -> LevelUpAchievements.OnBanish", LevelUpAchievements.CBanishes, 10),
        D(LevelUpAchievements.MaxedDustFirst, "Overflow", "Take a star dust card with a maxed squad.", 15, S, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken"),
        D("lvl_maxed_dust_10", "Dust Dividend", "Take 10 star dust cards with a maxed squad.", 25, G, Coll, "DronePicks.Choose -> LevelUpAchievements.OnCardTaken", LevelUpAchievements.CMaxedDust, 10),
        D("low_into_the_maw", "Into the Maw", "Destroy the Dune-Eater or the Iron Kraken down low.", 10, G, Boss, "BossEncounter.BeginOutro -> AchievementTracker.OnBossOutro (AltitudeChange.LowBossFight)"),
    };
    public const int LowDustTarget = 500;

    // In-game only (user, 2026-11-29): unlocked, shown in the Atlas Log tab and paid like any other, but never a Play Games
    // or Game Center achievement (no store row, no id, never reported: AchievementSync / AchievementIds check InStores).
    public static readonly HashSet<string> InGameOnly = MakeInGameOnly();
    static HashSet<string> MakeInGameOnly()
    {
        var set = new HashSet<string> { "meta_target_practice", "low_treetop_flyer", "low_dust_skimmer", "low_into_the_maw", PlanetSkip.AchievementId };
        foreach (string id in LevelUpAchievements.Ids) set.Add(id);   // the dust level-up ones: never a store achievement
        return set;
    }
    public static bool InStores(AchievementDef d) { return d != null && !InGameOnly.Contains(d.id); }
    // The achievements the stores have (the CSV exports, the store ids, the 1000-point cap).
    public static readonly AchievementDef[] StoreDefs = Array.FindAll(All, d => !InGameOnly.Contains(d.id));
    public const int StoreCount = 69;

    // Points that the stores see (Play Games / Game Center: tier-independent).
    static Dictionary<string, AchievementDef> byId;
    static Dictionary<string, AchievementDef[]> byCounter;

    public static AchievementDef Find(string id)
    {
        if (byId == null)
        {
            var map = new Dictionary<string, AchievementDef>(All.Length);
            for (int i = 0; i < All.Length; i++) map[All[i].id] = All[i];
            byId = map;
        }
        AchievementDef def;
        return id != null && byId.TryGetValue(id, out def) ? def : null;
    }

    // The achievements that read a counter (empty array: none).
    public static AchievementDef[] ForCounter(string counter)
    {
        if (byCounter == null)
        {
            var lists = new Dictionary<string, List<AchievementDef>>();
            foreach (var d in All)
            {
                if (d.counter == null) continue;
                List<AchievementDef> l;
                if (!lists.TryGetValue(d.counter, out l)) lists[d.counter] = l = new List<AchievementDef>();
                l.Add(d);
            }
            var map = new Dictionary<string, AchievementDef[]>(lists.Count);
            foreach (var pair in lists) map[pair.Key] = pair.Value.ToArray();
            byCounter = map;
        }
        AchievementDef[] defs;
        return counter != null && byCounter.TryGetValue(counter, out defs) ? defs : NoDefs;
    }

    static readonly AchievementDef[] NoDefs = new AchievementDef[0];

    // Live now (every achievement in the catalogue).
    // (The dust level-up achievements are live only while their flag is: hidden, uncounted and unearnable otherwise.
    // A retired one is never live: not counted, not unlockable, not reported.)
    public static bool IsActive(AchievementDef def)
    {
        return def != null && !IsRetired(def) && (RunLevel.On || !LevelUpAchievements.Owns(def.id));
    }

    // Retired (Mastered, Grand Master): can no longer be earned. Hidden unless the player already has it.
    public static bool IsRetired(AchievementDef def) { return def != null && LevelUpAchievements.IsRetired(def.id); }

    // Shown in the Atlas Log list and collectable: every live achievement, plus a retired one the player already earned
    // (with the dust level-ups flag on, like the rest of that family). Never part of any count or total.
    public static bool IsListed(AchievementDef def)
    {
        return IsActive(def) || (IsRetired(def) && RunLevel.On && AchievementStore.IsUnlocked(def));
    }

    // The achievements the player can see and earn right now.
    public static int ActiveCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (IsActive(All[i])) n++;
            return n;
        }
    }

    public static string SectionLabel(AchievementSection s)
    {
        switch (s)
        {
            case AchievementSection.Journey: return "JOURNEY";
            case AchievementSection.Bosses: return "BOSSES";
            case AchievementSection.Elites: return "ELITES";
            case AchievementSection.Combat: return "COMBAT";
            case AchievementSection.Pause: return "PAUSE";
            case AchievementSection.AtlasLog: return "ATLAS LOG";
            default: return "COLLECTION";
        }
    }
}
