using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

// Every COLLECT ALL in the Atlas Log keeps its word: whenever a bar says "N TO COLLECT" / "COLLECT ALL +X", one tap pays
// exactly X, the bar then reads NOTHING TO COLLECT, the tab dot and the home count clear, and a second tap pays
// nothing. Covered for every category tab, COMBOS, MUSIC (legacy season marks included) and ACHIEVEMENTS, the entry
// detail's COLLECT and AtlasLog.CollectAllRewards, with saves seeded the hard ways (0-payout finds, unknown ids, restored
// unpaid entries of the pay-on-discovery tabs). And a sequence cut short (second tap, Back, a tab change, the app
// paused, the atlas log closed) credits everything exactly once.
public static class AtlasLogCollectAllTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CCA] PASS  " : "[CCA] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float StartDust = 1000f;
    static float Dust() { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var esGo = new GameObject("TestEventSystem", typeof(EventSystem));
        AtlasLogPanel panel = null;
        try
        {
            PayoutsAreNeverZero();
            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));
            Seed();
            foreach (var c in AtlasLogPanel.Tabs)
                if (c != AtlasLogCategory.Log) TabCollect(panel, AtlasLogPanel.TabOfCategory(c), AtlasLogPanel.CategoryLabel(c));
            TabCollect(panel, AtlasLogPanel.CombosTab, "COMBOS");
            TabCollect(panel, AtlasLogPanel.MusicTab, "MUSIC");
            Check("after every tab's COLLECT ALL nothing is pending anywhere (home count 0)", AtlasLog.PendingTotal == 0 && AtlasLog.PendingIds().Count == 0);
            Check("nothing left for CollectAllRewards either", AtlasLog.CollectAllRewards() == 0);
            LogTabHasNothing(panel);
            AchievementsCollect(panel);
            DetailCollect(panel);
            CollectAllRewardsMatchesTheLabels();
            Interrupts(panel);
            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());   // Interrupts closed it
            panel.SkipAnimations();
        }
        finally
        {
            if (panel != null) { panel.Close(); panel.SkipAnimations(); Object.DestroyImmediate(panel.gameObject); }
            Object.DestroyImmediate(esGo);
            AchievementStore.ResetAll();
            AchievementStores.Current = null;
            PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
            FusionDiscoveryStore.Reload();
            AtlasLog.Reload();
        }
        Debug.Log("[CCA] failures: " + fails);
        return fails;
    }

    // ---- the payout table: a find worth 0 would read "1 TO COLLECT" (it is filtered out now, but none should exist) ----

    static void PayoutsAreNeverZero()
    {
        var zero = AtlasLog.Entries.Where(e => e.category != AtlasLogCategory.Log && AtlasLogPayout.For(e) <= 0).Select(e => e.id).ToList();
        Check("every atlas log entry pays something (" + string.Join(",", zero) + ")", zero.Count == 0);
        var zf = AtomFusionTable.All.Where(f => AtlasLogPayout.ForExtra(AtlasLogPayout.FusionPayId(f)) <= 0).Select(f => f.key).ToList();
        Check("every combo pays something (" + string.Join(",", zf) + ")", zf.Count == 0);
    }

    // ---- the seeded save ----

    static readonly Dictionary<int, List<string>> expected = new Dictionary<int, List<string>>();
    static string songLegacyProof, songLegacyBare, songTaggedPaid, songFresh, songBoss;

    static void ResetSave(IEnumerable<string> seen, IEnumerable<string> paid, string fusionLog)
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, string.Join(",", seen));
        PlayerPrefs.SetString(AtlasLog.PaidKey, string.Join(",", paid));
        PlayerPrefs.SetInt(AtlasLog.BackPaidKey, 1);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        // a Season 2 device that came from Season 1 and whose backup is gone: its bare song marks are decided by the marks alone
        PlayerPrefs.DeleteKey(Season2Migration.S1BackupKey);
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason);
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, 1);
        PlayerPrefs.SetString(FusionDiscoveryStore.PrefsKey, fusionLog);
        PlayerPrefs.SetInt(FusionDiscoveryStore.UnseenKey, 1);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, StartDust);
        FusionDiscoveryStore.Reload();
        AtlasLog.Reload();
    }

    static void Seed()
    {
        expected.Clear();
        var seen = new List<string>();
        var paid = new List<string>();
        foreach (var c in AtlasLogPanel.Tabs)
        {
            if (c == AtlasLogCategory.Log) continue;
            var all = AtlasLog.Entries.Where(e => e.category == c).ToList();
            // the first few and the last of the category (the sectioned tabs list them far apart), one more already paid
            var pick = all.Take(3).Concat(all.Skip(3).Reverse().Take(1)).Distinct().ToList();
            var alreadyPaid = all.Skip(3).Reverse().Skip(1).FirstOrDefault();
            foreach (var e in pick) seen.Add(e.id);
            if (alreadyPaid != null) { seen.Add(alreadyPaid.id); paid.Add(alreadyPaid.id); }
            expected[AtlasLogPanel.TabOfCategory(c)] = pick.Select(e => e.id).ToList();
        }
        // a Log entry in the heard set (it is free: never pending), an id this build does not know
        seen.Add(AtlasLog.Entries.First(e => e.category == AtlasLogCategory.Log).id);
        seen.Add("enemy_from_a_newer_build");

        // combos: three found (one already collected), plus a key this build does not know
        var fusions = AtomFusionTable.All.Take(3).ToList();
        fusions.Add(AtomFusionTable.All[AtomFusionTable.Count - 1]);
        string log = string.Join(",", fusions.Select(f => f.key + ":2:1:20261101")) + ",combo_from_a_newer_build:1:1:20261101";
        paid.Add(AtlasLogPayout.FusionPayId(fusions[1]));
        expected[AtlasLogPanel.CombosTab] = fusions.Where((f, i) => i != 1).Select(AtlasLogPayout.FusionPayId).ToList();

        // songs: the season rules (AtlasLogPayout: LEGACY MARKS)
        var worldSongs = AtlasLogMusic.All.Where(t => t.id.StartsWith("music_world_")).Select(t => t.id).ToList();
        songLegacyProof = worldSongs[0];   // bare mark + Season 1 proof: paid in Season 1, collectable once this season
        songLegacyBare = worldSongs[1];    // bare mark alone: counts as this (legacy) season's payment
        songTaggedPaid = worldSongs[2];    // collected this season
        songFresh = worldSongs[3];         // never collected
        songBoss = AtlasLogMusic.All.First(t => t.id.StartsWith("music_boss_")).id;
        seen.AddRange(new[] { songLegacyProof, songLegacyBare, songTaggedPaid, songFresh, songBoss, AtlasLogMusic.ThemeId, "music_from_a_newer_build" });
        paid.AddRange(new[] { songLegacyProof, AtlasLogPayout.SongPayId(songLegacyProof, 1), songLegacyBare, AtlasLogPayout.SongPayId(songTaggedPaid) });
        var songs = new List<string> { songFresh, songBoss };
        bool legacySeason = SeasonConfig.CurrentSeason == AtlasLogPayout.LegacySongSeason;
        if (legacySeason) songs.Add(songLegacyProof);
        else { songs.Add(songLegacyProof); songs.Add(songLegacyBare); }   // Season 3 re-opens every song: only this season's mark pays
        expected[AtlasLogPanel.MusicTab] = AtlasLogMusic.All.Select(t => t.id).Where(songs.Contains).ToList();

        ResetSave(seen, paid, log);
        Check("seeded: the song with a Season 1 proof waits again, the bare legacy mark waits too unless it is this season's (Season 3 re-opens them), this season's mark never does",
              AtlasLog.IsSongPending(songLegacyProof) &&
              AtlasLog.IsSongPending(songLegacyBare) == !legacySeason && !AtlasLog.IsSongPending(songTaggedPaid) && AtlasLog.IsSongPending(songFresh));
        Check("seeded: the atlas log theme (worth 0) and unknown ids are never pending",
              !AtlasLog.IsSongPending(AtlasLogMusic.ThemeId) && AtlasLog.PendingDustOf(AtlasLogMusic.ThemeId) == 0 && !AtlasLog.PendingIds().Contains(AtlasLogMusic.ThemeId) &&
              !AtlasLog.PendingIds().Any(id => id.Contains("newer_build")));
        int want = expected.Values.Sum(l => l.Count);
        Check("seeded: the home count is every tab's pending (" + AtlasLog.PendingTotal + " vs " + want + ")", AtlasLog.PendingTotal == want);
    }

    static int ValueOf(string id)
    {
        var e = AtlasLog.Find(id);
        return e != null ? AtlasLogPayout.For(e) : AtlasLogPayout.ForExtra(id);
    }

    static int Plus(string label)
    {
        int at = label.IndexOf('+');
        int n;
        return at >= 0 && int.TryParse(label.Substring(at + 1).Trim(), out n) ? n : -1;
    }

    static int Lead(string line)
    {
        string first = line.Split(' ')[0];
        int n;
        return int.TryParse(first, out n) ? n : (line.StartsWith("NOTHING TO COLLECT") ? 0 : -1);
    }

    static int PendingOfTab(int tab)
    {
        return tab == AtlasLogPanel.MusicTab ? AtlasLog.PendingMusicCount : tab == AtlasLogPanel.CombosTab ? AtlasLog.PendingComboCount : AtlasLog.PendingIn(AtlasLogPanel.CategoryOfTab(tab));
    }

    // ---- one tab's COLLECT ALL ----

    static void TabCollect(AtlasLogPanel panel, int tab, string name)
    {
        panel.ShowTab(tab);
        panel.SkipAnimations();
        Canvas.ForceUpdateCanvases();
        var want = expected[tab];
        int wantDust = want.Sum(ValueOf);
        string label = panel.CollectTabLabel.text, line = panel.CollectBarLine.text;
        Check(name + ": the bar reads " + want.Count + " TO COLLECT, +" + wantDust + " (\"" + line + "\", \"" + label + "\")",
              Lead(line) == want.Count && Plus(label) == wantDust && panel.CollectTabButton.interactable && panel.CollectTabFrame.gameObject.activeSelf);
        Check(name + ": the tab dot is on", panel.TabNewDot(tab).gameObject.activeSelf);
        var ids = panel.PendingTabIds();
        Check(name + ": the sequence covers exactly the pending finds", ids.Count == want.Count && !ids.Except(want).Any());

        int totalBefore = AtlasLog.PendingTotal, raised = 0;
        System.Action onNew = () => raised++;
        AtlasLog.NewChanged += onNew;
        float before = Dust();
        panel.CollectTabButton.onClick.Invoke();
        Check(name + ": COLLECT ALL starts the sequence", panel.CollectSequenceActive);
        var order = new List<string>();
        bool rowsFound = true; string why = null;
        for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++)
        {
            string cur = panel.CollectSequenceCurrent;
            if (cur != null && (order.Count == 0 || order[order.Count - 1] != cur))
            {
                order.Add(cur);
                int row = RowIndex(panel, tab, cur);
                if (row < 0) { rowsFound = false; why = cur; }
            }
            panel.TickCollect(.05f);
        }
        AtlasLog.NewChanged -= onNew;
        Check(name + ": the glide finds every row it pays" + (why == null ? "" : " (" + why + " has none)"), rowsFound);
        var rows = order.Select(id => RowIndex(panel, tab, id)).ToList();
        bool down = true;
        for (int i = 1; i < rows.Count; i++) if (rows[i] < rows[i - 1]) down = false;
        Check(name + ": the glide walks down the list (" + string.Join(",", rows) + ")", down && order.Count == want.Count);
        Check(name + ": one tap paid exactly the label's +" + wantDust + " (paid " + (Dust() - before) + ")", Mathf.Approximately(Dust() - before, wantDust));
        Check(name + ": the bar reads NOTHING TO COLLECT, the button is off", panel.CollectBarLine.text == "NOTHING TO COLLECT" && panel.CollectTabLabel.text == "COLLECT ALL" && !panel.CollectTabButton.interactable);
        Check(name + ": the tab dot and the card dots clear", !panel.TabNewDot(tab).gameObject.activeSelf && Enumerable.Range(0, panel.VisibleCards).All(i => !panel.CardNewDot(i).gameObject.activeSelf));
        Check(name + ": the home count dropped by " + want.Count + " and was told", AtlasLog.PendingTotal == totalBefore - want.Count && raised > 0);
        float after = Dust();
        panel.CollectTabButton.onClick.Invoke();
        for (int i = 0; i < 40; i++) panel.TickCollect(.05f);
        Check(name + ": a second tap pays nothing", Dust() == after && !panel.CollectSequenceActive);
        AtlasLog.Reload();
        FusionDiscoveryStore.Reload();
        Check(name + ": still nothing pending after a reload", PendingOfTab(tab) == 0 && want.All(id => AtlasLog.PendingDustOf(id) == 0));
    }

    static int RowIndex(AtlasLogPanel panel, int tab, string id)
    {
        if (tab == AtlasLogPanel.CombosTab) return panel.Combos.RowIndexOfPayId(id);
        if (tab == AtlasLogPanel.MusicTab) return panel.Music.RowIndexOf(id);
        for (int i = 0; i < panel.VisibleCards; i++) if (panel.CardEntry(i).id == id) return i;
        return -1;
    }

    static void LogTabHasNothing(AtlasLogPanel panel)
    {
        panel.ShowTab(AtlasLogPanel.LogTab);
        panel.SkipAnimations();
        Check("LOG: free entries never show as pending", panel.CollectBarLine.text == "NOTHING TO COLLECT" && !panel.CollectTabButton.interactable && !panel.TabNewDot(AtlasLogPanel.LogTab).gameObject.activeSelf);
    }

    // ---- ACHIEVEMENTS ----

    static void ResetAchievements()
    {
        AchievementStore.ResetAll();
        PlayerPrefs.SetInt(AchievementStore.SchemaKey, AchievementMigration.Schema);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, StartDust);
    }

    static List<AchievementDef> UnlockSome(int every)
    {
        var chosen = new List<AchievementDef>();
        int i = 0;
        foreach (var d in AchievementCatalog.All)
        {
            if (i++ % every != 0 || !AchievementCatalog.IsActive(d)) continue;
            AchievementStore.Unlock(d);
            if (AchievementStore.IsClaimable(d)) chosen.Add(d);
        }
        return chosen;
    }

    static void AchievementsCollect(AtlasLogPanel panel)
    {
        ResetAchievements();
        UnlockSome(4);
        panel.ShowTab(AtlasLogPanel.AchievementsTab);
        panel.SkipAnimations();
        var v = panel.Achievements;
        v.PaintAll();
        int sum = AchievementStore.ClaimableDust, count = AchievementStore.ClaimableCount;
        Check("ACHIEVEMENTS: the strip reads " + count + " TO COLLECT, +" + sum + " (\"" + v.StripLine.text + "\", \"" + v.CollectAll.label.text + "\")",
              count >= 3 && Lead(v.StripLine.text) == count && Plus(v.CollectAll.label.text) == sum && v.CollectAll.button.interactable);
        Check("ACHIEVEMENTS: the tab dot is on", panel.TabNewDot(AtlasLogPanel.AchievementsTab).gameObject.activeSelf);
        float before = Dust();
        v.CollectAll.button.onClick.Invoke();
        for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
        Check("ACHIEVEMENTS: one tap paid exactly +" + sum, Mathf.Approximately(Dust() - before, sum));
        Check("ACHIEVEMENTS: the strip reads NOTHING TO COLLECT, the button is off",
              v.StripLine.text.StartsWith("NOTHING TO COLLECT") && v.CollectAll.label.text == "COLLECT ALL" && !v.CollectAll.button.interactable);
        Check("ACHIEVEMENTS: the tab dot clears, nothing claimable", !panel.TabNewDot(AtlasLogPanel.AchievementsTab).gameObject.activeSelf && AchievementStore.ClaimableCount == 0);
        float after = Dust();
        v.CollectAll.button.onClick.Invoke();
        for (int i = 0; i < 40; i++) panel.TickCollect(.05f);
        Check("ACHIEVEMENTS: a second tap pays nothing", Dust() == after && !panel.CollectSequenceActive);
    }

    // ---- the entry detail's COLLECT ----

    static void DetailCollect(AtlasLogPanel panel)
    {
        var e = AtlasLog.Entries.First(x => x.category == AtlasLogCategory.Atoms);
        var other = AtlasLog.Entries.Last(x => x.category == AtlasLogCategory.Atoms);
        ResetSave(new[] { e.id, other.id }, new string[0], "");
        panel.ShowTab(AtlasLogPanel.TabOfCategory(AtlasLogCategory.Atoms));
        panel.SkipAnimations();
        panel.ShowDetail(e);
        panel.SkipAnimations();
        int v = AtlasLogPayout.For(e);
        Check("detail: COLLECT +" + v + " shows (\"" + panel.CollectEntryLabel.text + "\")", panel.CollectEntryFrame.gameObject.activeSelf && Plus(panel.CollectEntryLabel.text) == v);
        float before = Dust();
        panel.CollectEntryButton.onClick.Invoke();
        Check("detail: one tap pays exactly +" + v + ", the button goes", Mathf.Approximately(Dust() - before, v) && !panel.CollectEntryFrame.gameObject.activeSelf && !AtlasLog.IsRewardPending(e));
        panel.CollectEntryButton.onClick.Invoke();
        Check("detail: a second tap pays nothing", Mathf.Approximately(Dust() - before, v));
        panel.ShowGrid();
        panel.SkipAnimations();
        int ov = AtlasLogPayout.For(other);
        Check("detail: back on the grid the bar counts only what is left (+" + ov + ")", Lead(panel.CollectBarLine.text) == 1 && Plus(panel.CollectTabLabel.text) == ov);
        panel.CollectTabButton.onClick.Invoke();
        for (int i = 0; i < 200 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
        Check("detail: then COLLECT ALL pays the rest", Mathf.Approximately(Dust() - before, v + ov) && AtlasLog.PendingTotal == 0);
    }

    // ---- AtlasLog.CollectAllRewards: everything at once, the sum of every label ----

    static void CollectAllRewardsMatchesTheLabels()
    {
        Seed();
        int labels = AtlasLog.PendingComboDust + AtlasLog.PendingMusicDust;
        foreach (var c in AtlasLogPanel.Tabs) labels += AtlasLog.PendingDustIn(c);
        float before = Dust();
        int paid = AtlasLog.CollectAllRewards();
        Check("CollectAllRewards pays the sum of every tab's label (" + paid + " vs " + labels + ")", paid == labels && Mathf.Approximately(Dust() - before, labels) && AtlasLog.PendingTotal == 0);
        Check("CollectAllRewards: a second call pays nothing", AtlasLog.CollectAllRewards() == 0);
    }

    // ---- cut short: every way out credits the rest, exactly once ----

    static void Interrupts(AtlasLogPanel panel)
    {
        var font = AtlasLogUi.FindFont();
        string[] ways = { "a second tap", "Back", "a tab change", "the app paused", "the atlas log closed", "the panel disabled" };
        foreach (string way in ways)
        {
            foreach (int tab in new[] { AtlasLogPanel.TabOfCategory(AtlasLogCategory.Enemies), AtlasLogPanel.CombosTab, AtlasLogPanel.MusicTab })
            {
                Seed();
                if (!panel.IsOpen) { panel = AtlasLogPanel.Open(font); panel.SkipAnimations(); }
                panel.ShowTab(tab);
                panel.SkipAnimations();
                int label = Plus(panel.CollectTabLabel.text);
                int count = expected[tab].Count;
                float before = Dust();
                panel.CollectTabButton.onClick.Invoke();
                panel.TickCollect(AtlasLogCollectSequence.StepSecondsFor(count) + .01f);   // one find paid
                bool midway = panel.CollectSequenceActive && Dust() > before && Dust() - before < label;
                switch (way)
                {
                    case "a second tap": panel.CollectTabButton.onClick.Invoke(); break;
                    case "Back": panel.Back(); break;
                    case "a tab change": panel.ShowTab(AtlasLogPanel.AchievementsTab); break;
                    case "the app paused": Invoke(panel, "OnApplicationPause", true); break;
                    case "the atlas log closed": panel.Close(); panel.SkipAnimations(); break;
                    case "the panel disabled": Invoke(panel, "OnDisable"); break;
                }
                string n = AtlasLogPanel.TabName(tab) + ", cut short by " + way;
                Check(n + ": it was midway", midway);
                Check(n + ": the rest is credited at once, the label's +" + label + " exactly (paid " + (Dust() - before) + ")",
                      !panel.CollectSequenceActive && Mathf.Approximately(Dust() - before, label) && PendingOfTab(tab) == 0);
                if (way == "Back") Check(n + ": that Back only ended the sequence (the atlas log stays open)", panel.IsOpen);
                for (int i = 0; i < 100; i++) panel.TickCollect(.05f);
                panel.FinishSequence();
                bool same = Mathf.Approximately(Dust() - before, label);
                int rest = AtlasLog.PendingComboDust + AtlasLog.PendingMusicDust + OtherTabsDust();
                Check(n + ": nothing more is paid afterwards", same && AtlasLog.CollectAllRewards() == rest);
            }
            // the ACHIEVEMENTS sequence too
            if (!panel.IsOpen) { panel = AtlasLogPanel.Open(font); panel.SkipAnimations(); }
            ResetAchievements();
            UnlockSome(4);
            panel.ShowTab(AtlasLogPanel.AchievementsTab);
            panel.SkipAnimations();
            var v = panel.Achievements;
            v.PaintAll();
            int sum = AchievementStore.ClaimableDust, claimable = AchievementStore.ClaimableCount;
            float b = Dust();
            v.CollectAll.button.onClick.Invoke();
            panel.TickCollect(AtlasLogCollectSequence.StepSecondsFor(claimable) + .01f);
            bool mid = panel.CollectSequenceActive && Dust() > b && Dust() - b < sum;
            switch (way)
            {
                case "a second tap": v.CollectAll.button.onClick.Invoke(); break;
                case "Back": panel.Back(); break;
                case "a tab change": panel.ShowTab(AtlasLogPanel.MusicTab); break;
                case "the app paused": Invoke(panel, "OnApplicationPause", true); break;
                case "the atlas log closed": panel.Close(); panel.SkipAnimations(); break;
                case "the panel disabled": Invoke(panel, "OnDisable"); break;
            }
            string an = "ACHIEVEMENTS, cut short by " + way;
            Check(an + ": it was midway", mid);
            Check(an + ": the rest is credited once, +" + sum + " exactly (paid " + (Dust() - b) + ")", !panel.CollectSequenceActive && Mathf.Approximately(Dust() - b, sum) && AchievementStore.ClaimableCount == 0);
            for (int i = 0; i < 100; i++) panel.TickCollect(.05f);
            Check(an + ": nothing more is paid afterwards", Mathf.Approximately(Dust() - b, sum) && AchievementStore.ClaimAll() == 0);
        }
        panel.Close();
        panel.SkipAnimations();
    }

    // The panel's Unity callbacks (an EditMode test gets no OnApplicationPause / OnDisable from the engine).
    static void Invoke(AtlasLogPanel panel, string method, params object[] args)
    {
        typeof(AtlasLogPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(panel, args.Length == 0 ? null : args);
    }

    // What the seeded save still has waiting in the tabs the interrupted sequence did not collect.
    static int OtherTabsDust()
    {
        int n = 0;
        foreach (var c in AtlasLogPanel.Tabs) n += AtlasLog.PendingDustIn(c);
        return n;
    }
}
