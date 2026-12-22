using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// The 74-achievement table: counts, uniqueness, limits, points, targets, the
// Tide / Storm / Desert additions, store ids, badge art (painted or placeholder) and the CSV export.
public static class AchievementCatalogTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ACH] PASS  " : "[ACH] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Catalogue();
            AllLive();
            StoreIds();
            Icons();
            Art();
            Export();
        }
        finally { }
        Debug.Log("[ACH] failures: " + fails);
        return fails;
    }

    static void Catalogue()
    {
        var all = AchievementCatalog.All;
        Check("98 achievements: the 74 base ones + the 24 dust level-up ones (hidden only while their flag is off; 2 of them retired, ids reserved)", all.Length == 98 && AchievementCatalog.Count == 98 && AchievementCatalog.BaseCount == 74 && LevelUpAchievements.Ids.Length == 24 && AchievementCatalog.RetiredCount == 2 && LevelUpAchievements.Retired.Length == 2);
        Check("unique ids", all.Select(d => d.id).Distinct().Count() == 98);
        Check("ids are snake_case", all.All(d => d.id.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')));
        Check("titles <= 24 chars and unique", all.All(d => d.title.Length > 0 && d.title.Length <= 24) && all.Select(d => d.title).Distinct().Count() == 98);
        Check("descriptions <= 100 chars", all.All(d => d.description.Length > 0 && d.description.Length <= 100));
        Check("points are multiples of 5 within 5..40", all.All(d => d.points % 5 == 0 && d.points >= 5 && d.points <= 40));
        var store = AchievementCatalog.StoreDefs;
        Check("store points total exactly " + AchievementCatalog.TotalPoints + " and never above the Play Games cap of 1000 (" + store.Sum(d => d.points) + ")", store.Sum(d => d.points) == AchievementCatalog.TotalPoints && AchievementCatalog.TotalPoints <= 1000);
        Check("in game only: exactly Target Practice, the three low-pass ones, Slingshot and the 24 dust level-up ones; the stores have the other 69",
              AchievementCatalog.InGameOnly.SetEquals(new[] { "meta_target_practice", "low_treetop_flyer", "low_dust_skimmer", "low_into_the_maw", "skip_slingshot" }.Concat(LevelUpAchievements.Ids)) && store.Length == AchievementCatalog.StoreCount && store.Length == 69
              && !AchievementCatalog.InStores(AchievementCatalog.Find("meta_target_practice")) && !AchievementCatalog.InStores(AchievementCatalog.Find("low_into_the_maw")) && all.Count(AchievementCatalog.InStores) == 69 && !AchievementCatalog.InStores(AchievementCatalog.Find("skip_slingshot")));
        // Reward curve: 10 .. 50 star dust over store points (AchievementCatalog.RewardFor); Bronze / Silver at least 10,
        // Gold / Platinum at least 30.
        Check("every reward is a multiple of 5 within 10..50", all.All(d => d.Reward % 5 == 0 && d.Reward >= 10 && d.Reward <= 50));
        Check("each pays more than its old 5 / 25 (at least +5)", all.All(d => d.Reward >= (d.tier >= AchievementTier.Gold ? 25 : 5) + 5));
        Check("the curve over points (Bronze/Silver): 5->10 10->20 15->25 20->30 25->35 35->45 40->50",
              AchievementCatalog.RewardFor(5, AchievementTier.Bronze) == 10 && AchievementCatalog.RewardFor(10, AchievementTier.Silver) == 20 &&
              AchievementCatalog.RewardFor(15, AchievementTier.Silver) == 25 && AchievementCatalog.RewardFor(20, AchievementTier.Silver) == 30 &&
              AchievementCatalog.RewardFor(25, AchievementTier.Silver) == 35 && AchievementCatalog.RewardFor(35, AchievementTier.Platinum) == 45 &&
              AchievementCatalog.RewardFor(40, AchievementTier.Platinum) == 50);
        Check("Gold / Platinum never under 30 (a 5-point Gold pays 30)", AchievementCatalog.RewardFor(5, AchievementTier.Gold) == 30);
        Check("the top pays exactly 50", all.Max(d => d.Reward) == 50 && all.Where(d => d.points == 40).All(d => d.Reward == 50));
        Check("harder never pays less: within a tier, more points pay at least as much",
              all.All(x => all.All(y => x.tier != y.tier || x.points <= y.points || x.Reward >= y.Reward)));
        Debug.Log("[ACH] total reward over all " + all.Count() + " achievements: " + AchievementCatalog.TotalReward + " (was 830)");
        Check("the total reward is above the old 830 and at most every badge at 50", AchievementCatalog.TotalReward > 830 && AchievementCatalog.TotalReward <= all.Count() * 50);
        Check("3 hidden", all.Count(d => d.hidden) == 3 && all.Where(d => d.hidden).All(d => d.id == "mega_domino" || d.id == "deaths_100" || d.id == "pause_perfect_dodge"));
        Check("every achievement names its tracking hook", all.All(d => !string.IsNullOrEmpty(d.hook)));
        Check("counter achievements have a target, one-shots none",
              all.All(d => d.IsCounter ? d.Target >= 1 : d.Target == 0));
        Check("fixed targets match the (raised) design: kills 250/2000/5000, stars 400/2000/5000, rocks 1000, mines 50, crashes 25/150, elites 5/25/100, atlas log 20/75, blinks 200, chain 15",
              Target("kills_100") == 250 && Target("kills_1000") == 2000 && Target("kills_5000") == 5000 &&
              Target("stars_150") == 400 && Target("stars_1000") == 2000 && Target("stars_5000") == 5000 &&
              Target("rocks_500") == 1000 && Target("mines_25") == 50 && Target("deaths_10") == 25 && Target("deaths_100") == 150 &&
              Target("elite_first") == 5 && Target("elite_10") == 25 && Target("elite_50") == 100 && Target("codex_10") == 20 && Target("codex_50") == 75 &&
              Target("ship_half") == 8 && Target("dust_spent_10000") == 10000 && Target("pause_blink_100") == 200 &&
              Target("loop_1") == 1 && Target("loop_2") == 2 && Target("loop_5") == 5 && Target("chain_10") == 15 && Target("meta_target_practice") == 10);
        Check("the elite ladder is 5 / 25 / 100 and elite_first is a standard (non-incremental) store row",
              Target("elite_first") < Target("elite_10") && Target("elite_10") < Target("elite_50") && AchievementCatalog.Find("elite_first").storeSteps == 0);
        Check("incremental step totals equal the targets (so the store percent maps 1:1)",
              all.Where(d => d.storeSteps > 0).All(d => d.storeSteps == d.Target));
        Check("dynamic targets follow the game: bosses " + Target("boss_all") + ", ships " + Target("ship_all") + ", atlas log " + Target("codex_complete"),
              Target("boss_all") == WorldManager.LiveWorldCount && Target("ship_all") == PremiumShips.StandardCount &&
              Target("codex_complete") == AtlasLog.ReachableCount && Target("elite_space_all") == Elites(0) &&
              Target("elite_frost_all") == Elites(1) && Target("elite_verdant_all") == Elites(2) && Target("elite_ember_all") == Elites(3) &&
              Target("elite_tide_all") == Elites(4) && Target("elite_storm_all") == Elites(5) && Target("elite_desert_all") == Elites(6));
        Check("elites per world: Space 4, Frost 5, Verdant 5, Ember 6 (" + Elites(0) + "," + Elites(1) + "," + Elites(2) + "," + Elites(3) + ")",
              Elites(0) >= 4 && Elites(1) >= 5 && Elites(2) == 5 && Elites(3) >= 6);
        Check("every world with a boss and elites has its achievements: world reached (not Space), boss, elite set",
              new[] { "world_frost_reached", "world_verdant_reached", "world_ember_reached", "world_tide_reached", "world_storm_reached", "world_desert_reached",
                      "boss_space", "boss_frost", "boss_verdant", "boss_ember", "boss_tide", "boss_storm", "boss_desert",
                      "elite_space_all", "elite_frost_all", "elite_verdant_all", "elite_ember_all", "elite_tide_all", "elite_storm_all", "elite_desert_all" }
                .All(id => AchievementCatalog.Find(id) != null) && WorldManager.LiveWorldCount == 7 && AchievementCatalog.EliteWorlds == WorldManager.Worlds.Length && AchievementCatalog.EliteWorlds == EnemyRoster.WorldKeys.Length);
        Check("every elite's world has a per-world counter (EliteWorlds covers Spire, world index 7, even while Spire is not live)",
              EliteCatalog.All.All(e => e.WorldIndex >= 0 && e.WorldIndex < AchievementCatalog.EliteWorlds) && EliteCatalog.All.Any(e => e.WorldIndex == 7) &&
              AchievementCatalog.EliteCounter(7) == "elite_w7");
        Check("score thresholds ascend and sit inside what a run scores (ScoreRules: ~6,600 a first pass before the 2x streak)",
              Target("score_10k") < Target("score_50k") && Target("score_50k") < Target("score_150k") && Target("score_150k") < Target("score_1m") && Target("score_1m") == 1000000 && Target("score_10k") == 5000 && Target("score_50k") == 20000 && Target("score_150k") == 80000);
        Check("the Atlas Log is big enough for Cartographer (" + AtlasLog.Entries.Length + " entries)", AtlasLog.Entries.Length > 50);
        Check("Find works for every id and not for junk", all.All(d => AchievementCatalog.Find(d.id) == d) && AchievementCatalog.Find("nope") == null && AchievementCatalog.Find(null) == null);
        Check("counters are shared (kills feeds 3)", AchievementCatalog.ForCounter("kills").Length == 3 && AchievementCatalog.ForCounter("stars").Length == 3);
        Check("7 sections, each with achievements", System.Enum.GetValues(typeof(AchievementSection)).Cast<AchievementSection>().All(s => all.Any(d => d.Section == s)));
        Check("max 8 sections fits the atlas log (MaxSections)", AtlasLogAchievementsView.BuildSections().Count <= AtlasLogPanel.MaxSections);
        Check("every group is used", System.Enum.GetValues(typeof(AchievementGroup)).Cast<AchievementGroup>().All(g => all.Any(d => d.group == g)));
        Check("every tier is used", System.Enum.GetValues(typeof(AchievementTier)).Cast<AchievementTier>().All(t => all.Any(d => d.tier == t)));
    }

    static int Target(string id) { return AchievementCatalog.Find(id).Target; }

    static int Elites(int world) { return EliteCatalog.All.Count(e => e.WorldIndex == world); }

    static void AllLive()
    {
        // the dust level-ups flag is ON by default: all 98 are live for players. The sandbox pins the old rules
        // (RunLevel.ForceOffForTests), which hides the 24 level-up ones; both are checked here explicitly.
        RunLevel.ForceOffForTests = false;
        bool defaultAll = RunLevel.On && AchievementCatalog.ActiveCount == 96 && AtlasLogAchievementsView.BuildSections().Sum(s => s.defs.Count) == 96;
        RunLevel.ForceOffForTests = true;
        Check("with the dust level-ups flag at its default (on): 96 achievements are live and listed in the Atlas Log tab (the 98 minus the retired Mastered and Grand Master)",
              AchievementCatalog.All.Length == 98 && defaultAll);
        Check("with the flag off: the 74 (Tide, Storm and Desert included) are live and listed; the 24 dust level-up ones are not",
              AchievementCatalog.All.Length == 98 && AchievementCatalog.ActiveCount == 74 && !RunLevel.On &&
              AtlasLogAchievementsView.BuildSections().Sum(s => s.defs.Count) == 74);
        AchievementStore.ResetAll();
        var tideWorld = AchievementCatalog.Find("world_tide_reached");
        PlayerPrefs.SetInt(tideWorld.unlockedKey, 1);   // e.g. restored from the cloud
        Check("a Tide achievement restored from the cloud is claimable and counted",
              AchievementStore.IsClaimable(tideWorld) && AchievementStore.UnlockedCount == 1);
        Check("boss_all follows the world count", Target("boss_all") == WorldManager.LiveWorldCount);
        AchievementStore.ResetAll();
    }

    // The 74 pixel-art badges: Art/Resources/Achievements/<id>.png, 128 x 128 RGBA with real transparency,
    // imported as point-filtered sprites, and nothing in the folder that is not an achievement.
    static void Icons()
    {
        const string folder = "Assets/Art/Resources/Achievements/";
        var ids = AchievementCatalog.All.Select(d => d.id).ToList();
        var missing = new List<string>(); var badSize = new List<string>(); var noAlpha = new List<string>(); var badImport = new List<string>();
        foreach (string id in ids)
        {
            string path = folder + id + ".png";
            if (!File.Exists(path)) { missing.Add(id); continue; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            if (tex.width != AchievementArt.Size || tex.height != AchievementArt.Size) badSize.Add(id);
            bool transparent = false, opaque = false;
            foreach (var c in tex.GetPixels32()) { if (c.a < 255) transparent = true; if (c.a > 0) opaque = true; }
            if (!transparent || !opaque) noAlpha.Add(id);
            Object.DestroyImmediate(tex);
            var imp = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
            if (imp == null || imp.textureType != UnityEditor.TextureImporterType.Sprite || imp.filterMode != FilterMode.Point ||
                imp.mipmapEnabled || !imp.alphaIsTransparency || imp.textureCompression != UnityEditor.TextureImporterCompression.Uncompressed)
                badImport.Add(id);
        }
        Check("every one of the 98 ids has an icon (missing: " + string.Join(",", missing) + ")", missing.Count == 0 && ids.Count == 98);
        Check("all icons are 128 x 128 (bad: " + string.Join(",", badSize) + ")", badSize.Count == 0);
        Check("all icons have a transparent corner area and an opaque body (bad: " + string.Join(",", noAlpha) + ")", noAlpha.Count == 0);
        Check("all icons import as point-filtered, uncompressed, mip-less sprites (bad: " + string.Join(",", badImport) + ")", badImport.Count == 0);
        var orphans = Directory.GetFiles(folder, "*.png").Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => !ids.Contains(n)).ToList();
        Check("no icon without an achievement (orphans: " + string.Join(",", orphans) + ")", orphans.Count == 0);
        AchievementArt.Reload();
        Check("AchievementArt.HasArt for all 74", ids.All(AchievementArt.HasArt));
        string setup = File.ReadAllText("../docs/achievements-store-setup.md");
        Check("docs/achievements-store-setup.md documents installing the icons", setup.Contains("Art/Resources/Achievements") && setup.Contains("play-icons-512"));
    }

    static void StoreIds()
    {
        var defs = AchievementCatalog.StoreDefs;
        var android = defs.Select(AchievementIds.AndroidId).ToList();
        var ios = defs.Select(AchievementIds.IosId).ToList();
        Check("store ids: 69 unique Android ids", android.Distinct().Count() == 69 && android.All(s => !string.IsNullOrEmpty(s)));
        Check("store ids: 69 unique iOS ids", ios.Distinct().Count() == 69);
        var tp = AchievementCatalog.Find("meta_target_practice");
        Check("store ids: the in-game-only Target Practice has no Android id and is never reportable on either platform",
              AchievementIds.AndroidId(tp) == null && !AchievementIds.IsReportable(tp, false) && !AchievementIds.IsReportable(tp, true));
        string[] pending = { "world_storm_reached", "world_desert_reached", "boss_storm", "boss_desert", "elite_tide_all", "elite_storm_all", "elite_desert_all", "escape_danger_10", "score_1m" };
        Check("store ids: the 60 original achievements have a real Android id from AchievementStoreIds.csv",
              defs.Where(d => !pending.Contains(d.id)).All(d => AchievementIds.AndroidId(d).StartsWith("CgkI")));
        Check("store ids: the 9 new ones are still placeholders (not yet created in Play Console) and are never reported from Android",
              pending.All(id => AchievementIds.IsPlaceholder(AchievementIds.AndroidId(AchievementCatalog.Find(id))) && !AchievementIds.IsReportable(AchievementCatalog.Find(id), false)));
        Check("store ids: the override table fills in real ids and ignores junk",
              Override("loop_1,CgkIfake\nunknown_id,CgkIx\n#c\nloop_2,TODO_x\n").Equals("CgkIfake|" + AchievementIds.Placeholder("loop_2")));
        Check("store ids: no clash between iOS and Android namespaces", !android.Intersect(ios).Any());
    }

    static string Override(string csv)
    {
        var map = new Dictionary<string, string>();
        foreach (var d in AchievementCatalog.All) map[d.id] = AchievementIds.Placeholder(d.id);
        AchievementIds.ApplyOverrides(map, csv);
        return map["loop_1"] + "|" + map["loop_2"];
    }

    static void Art()
    {
        AchievementArt.Reload();
        int painted = 0;
        bool ok = true, size = true;
        foreach (var d in AchievementCatalog.All)
        {
            var s = AchievementArt.For(d);
            ok &= s != null;
            bool has = AchievementArt.HasArt(d.id);
            if (has) { painted++; size &= s.rect.width == 128 && s.rect.height == 128; }
            else ok &= AchievementArt.IsPlaceholder(s);
        }
        Check("every badge resolves to painted art or a placeholder medal (" + painted + " painted)", ok);
        Check("painted badges are 128x128", size);
        var a = AchievementArt.Placeholder(AchievementTier.Bronze);
        var b = AchievementArt.Placeholder(AchievementTier.Platinum);
        Check("placeholder medals are 128px, cached, and tier-coloured",
              a.rect.width == 128 && a == AchievementArt.Placeholder(AchievementTier.Bronze) && a != b &&
              a.texture.GetPixel(64, 6) != b.texture.GetPixel(64, 6));
        Check("placeholder corner is transparent, centre is the disc", a.texture.GetPixel(0, 0).a == 0f && a.texture.GetPixel(64, 64).a == 1f);
        Check("unknown id falls back to a medal, never null", AchievementArt.For("nope") != null);
    }

    static void Export()
    {
        string play = AchievementStoreExport.PlayConsoleCsv(), gc = AchievementStoreExport.GameCenterCsv();
        var playLines = play.Split('\n').Where(l => l.Length > 0).ToArray();
        var gcLines = gc.Split('\n').Where(l => l.Length > 0).ToArray();
        Check("export: Play CSV has a header and 69 rows (no in-game-only row)", playLines.Length == 70 && playLines[0].StartsWith("Order,Name,Description,Points"));
        Check("export: Game Center CSV has a header and 69 rows (no in-game-only row)", gcLines.Length == 70 && gcLines[0].StartsWith("Reference name,Achievement ID"));
        Check("export: no commas inside store text (Play import forbids them)", play.Contains(",Hundredfold,Destroy 2000 enemies.,") && play.Contains(",Rookie Score,Score 5000 points in a run.,") &&
              playLines.Skip(1).All(l => l.Split(',').Length == 7) && gcLines.Skip(1).All(l => l.Split(',').Length == 9));
        Check("in-game text keeps the separator", AchievementCatalog.Find("score_10k").description == "Score 5,000 points in a run.");
        Check("export: hidden rows (the 3 secret ones; the world, boss and elite additions are revealed)", playLines.Count(l => l.Contains(",Hidden,")) == 3 && gcLines.Count(l => l.Contains(",Yes,No,")) == 3);
        Check("export: incremental steps for kills_1000 (2000)", playLines.Any(l => l.Contains("Hundredfold") && l.Contains(",5,2000,Revealed,kills_1000.png")));
        Check("export: Game Center ids use the ach_ scheme", gcLines.Skip(1).All(l => l.Contains("me.hapticgate.pause.ach_")));
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", AchievementStoreExport.Folder));
        Check("export: docs/achievements-export holds the generated files (run Pause > Achievements > Export store CSV)",
              File.Exists(Path.Combine(dir, "play-console.csv")) && File.Exists(Path.Combine(dir, "game-center.csv")) &&
              File.ReadAllText(Path.Combine(dir, "play-console.csv")) == play);
        var csvIds = File.ReadAllLines(Path.Combine(dir, "game-center.csv")).Skip(1).Where(l => l.Length > 0).Select(l => l.Split(',')[1]).ToList();
        var catIds = AchievementCatalog.StoreDefs.Select(AchievementIds.IosId).ToList();
        Check("export: committed game-center.csv ids == the store achievements' iOS ids (69, none extra or missing)",
              !play.Contains("meta_target_practice") && !gc.Contains("meta_target_practice") && !play.Contains("Slingshot") && !gc.Contains("skip_slingshot") &&
              csvIds.Count == 69 && catIds.Count == 69 && csvIds.Distinct().Count() == 69 && !csvIds.Except(catIds).Any() && !catIds.Except(csvIds).Any());
    }
}
