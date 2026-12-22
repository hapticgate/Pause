using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

// Review captures of the COMBOS / MUSIC yellow dots and COLLECT ALL, at the two review sizes:
//
//   Unity -batchmode -projectPath <abs>/Pause -executeMethod AtlasLogCollectPreview.Run
//
// Writes into $PAUSE_CODEX_PREVIEW_DIR (default /private/tmp): combos-before-<WxH>.png, combos-after-<WxH>.png,
// music-before-<WxH>.png, music-after-<WxH>.png. "before" = found, uncollected (dots on, bar offers COLLECT ALL);
// "after" = COLLECT ALL done (dots off). PlayerPrefs are restored afterwards (TestHarness.Sandbox).
public static class AtlasLogCollectPreview
{
    static readonly int[][] Sizes = { new[] { 1080, 2520 }, new[] { 948, 1048 } };

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("PAUSE_CODEX_PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "/private/tmp";
        Directory.CreateDirectory(dir);
        int code = 0;
        try
        {
            using (new TestHarness.Sandbox())
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var es = new GameObject("EventSystem", typeof(EventSystem));
                foreach (var s in Sizes)
                    foreach (string tab in new[] { "combos", "music" })
                        foreach (bool after in new[] { false, true })
                            Shot(dir, tab, after, s[0], s[1]);
                UnityEngine.Object.DestroyImmediate(es);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    static void Seed()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        PlayerPrefs.DeleteKey(AtlasLog.PaidKey);
        PlayerPrefs.DeleteKey(AtlasLog.NewKey);
        PlayerPrefs.DeleteKey(AtlasLog.AckKey);
        PlayerPrefs.SetInt(AtlasLog.BackPaidKey, 1);
        PlayerPrefs.SetInt(Season2Migration.SeasonKey, SeasonConfig.CurrentSeason);
        PlayerPrefs.SetInt(Season2Migration.RefundedKey, 1);
        PlayerPrefs.SetString(FusionDiscoveryStore.PrefsKey, "");
        PlayerPrefs.SetInt(FusionDiscoveryStore.UnseenKey, 0);
        FusionDiscoveryStore.Reload();
        AtlasLog.Reload();
        foreach (var f in AtomFusionTable.All.Take(5))
        {
            FusionDiscoveryStore.RecordFiring(f.id, 2, FusionDiscoveryStore.Today());
            AtlasLog.NoteFusion(f);
        }
        foreach (var t in AtlasLogMusic.All.Where(t => t.id.StartsWith("music_world_") || t.id.StartsWith("music_boss_")).Take(4)) AtlasLog.HearTrack(t.id);
    }

    static void Shot(string dir, string tab, bool after, int w, int h)
    {
        Seed();
        var panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
        panel.SkipAnimations();
        float sf = w / 800f;
        var tex = AtlasLogPreview.Capture(panel, w, h, () =>
        {
            panel.ShowTab(tab == "combos" ? AtlasLogPanel.CombosTab : AtlasLogPanel.MusicTab);
            panel.SkipAnimations();
            if (after)
            {
                panel.CollectTabButton.onClick.Invoke();
                for (int i = 0; i < 2000 && panel.CollectSequenceActive; i++) panel.TickCollect(.05f);
            }
            panel.Refresh();
            panel.SkipAnimations();
        }, 1, sf);
        string path = Path.Combine(dir, tab + "-" + (after ? "after" : "before") + "-" + w + "x" + h + ".png");
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log("[ATLAS-COLLECT-PREVIEW] " + path);
        panel.Close();
        panel.SkipAnimations();
        UnityEngine.Object.DestroyImmediate(panel.gameObject);
    }
}
