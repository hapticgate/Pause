using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

// COMBOS and MUSIC finds made the way a run makes them (a combo fired for the first time, a track heard) behave like every
// other tab: the tab dot AND the found rows' own yellow dots are on while the dust waits, COLLECT ALL pays every one of them
// (from the atoms page and from the DRONES page of the COMBOS tab), the dots clear, and the saved state survives a reload.
public static class AtlasLogComboMusicCollectTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ACMC] PASS  " : "[ACMC] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float Dust() { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); }

    static void FreshSave()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        PlayerPrefs.DeleteKey(AtlasLog.PaidKey);
        PlayerPrefs.DeleteKey(AtlasLog.NewKey);
        PlayerPrefs.DeleteKey(AtlasLog.AckKey);
        PlayerPrefs.SetInt(AtlasLog.BackPaidKey, 1);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        PlayerPrefs.DeleteKey(Season2Migration.S1BackupKey);
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason);
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, 1);
        PlayerPrefs.SetString(FusionDiscoveryStore.PrefsKey, "");
        PlayerPrefs.SetInt(FusionDiscoveryStore.UnseenKey, 0);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
        FusionDiscoveryStore.Reload();
        AtlasLog.Reload();
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetString("HasDoneTut", "true");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var esGo = new GameObject("TestEventSystem", typeof(EventSystem));
        AtlasLogPanel panel = null;
        try
        {
            FreshSave();
            // found the way a run finds them
            var fusions = AtomFusionTable.All.Take(3).ToList();
            foreach (var f in fusions)
            {
                FusionDiscoveryStore.RecordFiring(f.id, 1, FusionDiscoveryStore.Today());
                AtlasLog.NoteFusion(f);
            }
            var songs = AtlasLogMusic.All.Where(t => t.id.StartsWith("music_world_")).Take(2).Select(t => t.id).ToList();
            foreach (string s in songs) AtlasLog.HearTrack(s);
            int comboDust = fusions.Sum(f => AtlasLogPayout.ForExtra(AtlasLogPayout.FusionPayId(f)));
            int songDust = songs.Sum(AtlasLogPayout.ForExtra);

            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));

            // ---- MUSIC: heard tracks wear the yellow dot until collected ----
            panel.ShowTab(AtlasLogPanel.MusicTab);
            panel.SkipAnimations();
            Canvas.ForceUpdateCanvases();
            var m = panel.Music;
            bool dotsRight = true;
            for (int i = 0; i < m.VisibleRows; i++)
                dotsRight &= m.RowNewDot(i).gameObject.activeSelf == songs.Contains(m.RowTrack(i).id);
            Check("MUSIC: only the heard, uncollected tracks wear the yellow dot", dotsRight && songs.All(s => m.RowIndexOf(s) >= 0 && m.RowNewDot(m.RowIndexOf(s)).gameObject.activeSelf));
            Check("MUSIC: the tab dot is on and the bar reads " + songs.Count + " TO COLLECT +" + songDust,
                  panel.TabNewDot(AtlasLogPanel.MusicTab).gameObject.activeSelf && panel.CollectBarLine.text.StartsWith(songs.Count + " ") && panel.CollectTabLabel.text.EndsWith("+" + songDust));

            // a track heard while the tab is open lights up after a refresh (and its dot shows)
            string late = AtlasLogMusic.All.First(t => t.id.StartsWith("music_boss_")).id;
            AtlasLog.HearTrack(late);
            panel.Refresh();
            Check("MUSIC: a track heard later gets its dot and joins the bar", m.RowIndexOf(late) >= 0 && m.RowNewDot(m.RowIndexOf(late)).gameObject.activeSelf && AtlasLog.PendingMusicCount == songs.Count + 1);
            songs.Add(late);
            songDust += AtlasLogPayout.ForExtra(late);

            // persistence before collecting: a reload keeps every dot
            AtlasLog.Reload();
            panel.Refresh();
            Check("MUSIC: the dots survive a reload", songs.All(s => m.RowIndexOf(s) >= 0 && m.RowNewDot(m.RowIndexOf(s)).gameObject.activeSelf) && panel.TabNewDot(AtlasLogPanel.MusicTab).gameObject.activeSelf);

            float before = Dust();
            panel.CollectTabButton.onClick.Invoke();
            for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
            Check("MUSIC: COLLECT ALL paid exactly +" + songDust, Mathf.Approximately(Dust() - before, songDust));
            Check("MUSIC: every row dot and the tab dot are off", Enumerable.Range(0, m.VisibleRows).All(i => !m.RowNewDot(i).gameObject.activeSelf) && !panel.TabNewDot(AtlasLogPanel.MusicTab).gameObject.activeSelf);
            AtlasLog.Reload();
            panel.Refresh();
            Check("MUSIC: still clear after a reload", AtlasLog.PendingMusicCount == 0 && Enumerable.Range(0, m.VisibleRows).All(i => !m.RowNewDot(i).gameObject.activeSelf));

            // ---- COMBOS: the same, from the DRONES page too ----
            panel.ShowTab(AtlasLogPanel.CombosTab);
            panel.SkipAnimations();
            Canvas.ForceUpdateCanvases();
            var c = panel.Combos;
            dotsRight = true;
            for (int i = 0; i < c.RowCount; i++)
                dotsRight &= c.RowNewDot(i).gameObject.activeSelf == fusions.Contains(c.RowDef(i));
            Check("COMBOS: only the found, uncollected combos wear the yellow dot", dotsRight);
            Check("COMBOS: the tab dot is on and the bar reads " + fusions.Count + " TO COLLECT +" + comboDust,
                  panel.TabNewDot(AtlasLogPanel.CombosTab).gameObject.activeSelf && panel.CollectBarLine.text.StartsWith(fusions.Count + " ") && panel.CollectTabLabel.text.EndsWith("+" + comboDust));

            panel.ShowDrones();
            panel.SkipAnimations();
            Canvas.ForceUpdateCanvases();
            Check("COMBOS (DRONES page): the bar still offers the combos' COLLECT ALL", panel.DronesOpen && panel.CollectTabButton.interactable && panel.CollectBarLine.text.StartsWith(fusions.Count + " "));
            before = Dust();
            panel.CollectTabButton.onClick.Invoke();
            Check("COMBOS (DRONES page): COLLECT ALL starts a sequence", panel.CollectSequenceActive);
            for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
            Check("COMBOS (DRONES page): COLLECT ALL paid exactly +" + comboDust + " (paid " + (Dust() - before) + ")", Mathf.Approximately(Dust() - before, comboDust));
            Check("COMBOS (DRONES page): the hidden rows' dots are already off", Enumerable.Range(0, c.RowCount).All(i => !c.RowNewDot(i).gameObject.activeSelf));
            Check("COMBOS: nothing pending, bar and tab dot clear", AtlasLog.PendingComboCount == 0 && !panel.TabNewDot(AtlasLogPanel.CombosTab).gameObject.activeSelf && !panel.CollectTabButton.interactable);
            panel.ShowTab(AtlasLogPanel.CombosTab);
            panel.SkipAnimations();
            Check("COMBOS: every row dot is off", Enumerable.Range(0, c.RowCount).All(i => !c.RowNewDot(i).gameObject.activeSelf));

            // a combo fired later (panel open on the atoms page), collected from the atoms page
            var late2 = AtomFusionTable.All[3];
            FusionDiscoveryStore.RecordFiring(late2.id, 1, FusionDiscoveryStore.Today());
            AtlasLog.NoteFusion(late2);
            panel.Refresh();
            int lateRow = c.RowIndexOfPayId(AtlasLogPayout.FusionPayId(late2));
            Check("COMBOS: a combo found later gets its dot and the bar", lateRow >= 0 && c.RowNewDot(lateRow).gameObject.activeSelf && panel.CollectTabButton.interactable);
            AtlasLog.Reload();
            FusionDiscoveryStore.Reload();
            panel.Refresh();
            Check("COMBOS: its dot survives a reload", c.RowNewDot(lateRow).gameObject.activeSelf);
            before = Dust();
            panel.CollectTabButton.onClick.Invoke();
            for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
            Check("COMBOS: COLLECT ALL pays the late combo", Mathf.Approximately(Dust() - before, AtlasLogPayout.ForExtra(AtlasLogPayout.FusionPayId(late2))) && !c.RowNewDot(lateRow).gameObject.activeSelf);

            // the home bubble follows
            Check("home count is 0 after everything is collected", AtlasLog.PendingTotal == 0);
        }
        finally
        {
            if (panel != null) { panel.Close(); panel.SkipAnimations(); Object.DestroyImmediate(panel.gameObject); }
            Object.DestroyImmediate(esGo);
            PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
            FusionDiscoveryStore.Reload();
            AtlasLog.Reload();
        }
        Debug.Log("[ACMC] failures: " + fails);
        return fails;
    }
}
