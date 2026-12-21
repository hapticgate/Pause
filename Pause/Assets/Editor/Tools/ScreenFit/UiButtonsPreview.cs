using System;
using System.IO;
using UnityEngine;

// Preview-only: the readable-buttons pass (no white type on neon cyan) and the centred Options column, stills.
// The atlas log log with WATCH REPLAY (and the selected category tab), a world's INFO | BACKDROPS sub-tabs, the
// leaderboard settings' SYNC NOW, and Options with developer mode off and on, on a 9:19.5 phone, 9:16 and a 3:4 tablet.
//   SHOWCASE_DIR = output folder
public static class UiButtonsPreview
{
    static readonly string[] Ids = { "codex-world-detail", "leaderboard-settings" };
    static readonly string[] OptionIds = { "options-player", "options" };
    static readonly string[] OptionDevices = { "iphone-15", "and-1080x1920", "ipad-9" };

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR") ?? "Builds/UiButtons";
        Directory.CreateDirectory(dir);
        var phone = FitDevice.Find("iphone-15");
        Shoot(dir, WatchReplayScreen(), phone);
        foreach (var id in Ids) Shoot(dir, Array.Find(ScreenFitScreens.All, x => x.id == id), phone);
        foreach (var d in OptionDevices)
            foreach (var id in OptionIds) Shoot(dir, Array.Find(ScreenFitScreens.All, x => x.id == id), FitDevice.Find(d));
        UnityEditor.EditorApplication.Exit(0);
    }

    // The pilot's log entry LAST STAND with a saved kill cam: the WATCH REPLAY chip shows.
    static FitScreen WatchReplayScreen()
    {
        var detail = Array.Find(ScreenFitScreens.All, x => x.id == "codex-detail");
        return new FitScreen
        {
            id = "codex-watch-replay", scene = detail.scene, title = "Atlas Log: LAST STAND with WATCH REPLAY", fullBleed = true,
            stage = r =>
            {
                string tmp = Path.Combine(Path.GetTempPath(), "pause-uibuttons-killcam");
                Directory.CreateDirectory(tmp);
                KillCamArchive.DirectoryOverride = tmp;
                File.WriteAllBytes(KillCamArchive.FilePath, new byte[] { 0 });
                PlayerPrefs.SetString(KillCamArchive.PrefsKey,
                    new KillCamArchive.Record { score = 123456, utcTicks = 638000000000000000L, ship = 1, world = "Storm", killer = "x" }.Format());
                detail.stage(r);
                var panel = UnityEngine.Object.FindFirstObjectByType<AtlasLogPanel>();
                if (panel == null) return;
                // the log tab, the LAST STAND entry
                var entry = AtlasLog.Find(KillCamArchive.AtlasLogId);
                if (entry != null) panel.ShowDetail(entry);
                panel.SkipAnimations();
                panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));
                panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
            }
        };
    }

    static void Shoot(string dir, FitScreen s, FitDevice d)
    {
        if (s == null || d == null) { Debug.Log("[UIBUTTONS] missing screen / device"); return; }
        using (new TestHarness.Sandbox())
        {
            try
            {
                var shot = ScreenFitRunner.Run(s, d, Path.Combine(dir, s.id + "_" + d.id + ".png"), 0);
                Debug.Log("[UIBUTTONS] " + s.id + " @ " + d.id + " err=" + shot.error);
            }
            catch (Exception e) { Debug.Log("[UIBUTTONS] " + s.id + " failed: " + e); }
            finally { KillCamArchive.DirectoryOverride = null; }
        }
    }
}
