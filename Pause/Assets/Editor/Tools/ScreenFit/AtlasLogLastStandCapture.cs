using System;
using System.IO;
using UnityEngine;

// Stills of the atlas log's LAST STAND card (grid and detail) after the run changed ships: first a Neon Comet last stand is
// shown (priming everything the card caches), then the record becomes a Paragon one in its special livery while the dock
// still has Neon Comet equipped. The card must show the Paragon.
//   LASTSTAND_DIR = output folder (default Builds/LastStandIcon), LASTSTAND_DEVICES = comma list of FitDevice ids
//   scripts/unity-batch.sh -projectPath Pause -executeMethod AtlasLogLastStandCapture.Run   (needs a GPU: no -nographics)
public static class AtlasLogLastStandCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("LASTSTAND_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/LastStandIcon";
        Directory.CreateDirectory(dir);
        string ids = Environment.GetEnvironmentVariable("LASTSTAND_DEVICES");
        if (string.IsNullOrEmpty(ids)) ids = "flip7-1080x2520,flip7-cover-948x1048";
        KillCamArchive.DirectoryOverride = Path.Combine(Path.GetTempPath(), "pause-laststand-capture");
        Directory.CreateDirectory(KillCamArchive.DirectoryOverride);
        File.WriteAllText(KillCamArchive.FilePath, "x");   // a kept replay (the card is listed only then)
        foreach (string did in ids.Split(','))
        {
            var device = FitDevice.Find(did);
            Shoot(device, dir, did + "-laststand-grid", false);
            Shoot(device, dir, did + "-laststand-detail", true);
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Shoot(FitDevice device, string dir, string name, bool detail)
    {
        var screen = new FitScreen { id = name, scene = "startS4", fullBleed = true, title = name, stage = r => Stage(r, detail) };
        using (new TestHarness.Sandbox())
        {
            try
            {
                var shot = ScreenFitRunner.Run(screen, device, Path.Combine(dir, name + ".png"), 0);
                Debug.Log("[LASTSTANDCAP] " + name + " err=" + shot.error);
            }
            catch (Exception e) { Debug.Log("[LASTSTANDCAP] " + name + " failed: " + e); }
        }
    }

    static void Save(int ship, int skin)
    {
        var record = new KillCamArchive.Record { score = 12345, utcTicks = DateTime.UtcNow.Ticks, ship = ship, skin = skin, world = "Space", killer = "" };
        PlayerPrefs.SetString(KillCamArchive.PrefsKey, record.Format());
    }

    static void Stage(ScreenFitRig rig, bool detail)
    {
        int neon = ShipId.FromKey("NeonComet"), paragon = ShipId.FromKey("Paragon");
        ShipId.Equip(neon);
        Save(neon, 0);
        ScreenFitScreens.Find("codex-world-detail").stage(rig);   // home + developer mode + the panel
        var panel = AtlasLogPanel.Current;
        panel.ShowTab(AtlasLogPanel.LogTab);
        panel.SkipAnimations();
        var entry = AtlasLog.Find(KillCamArchive.AtlasLogId);
        panel.ShowDetail(entry);   // the old card and detail are drawn (and cached) with the Neon Comet
        panel.SkipAnimations();
        Save(paragon, ShipSkins.Special);   // the next new best was flown in the Paragon's special livery
        panel.ShowTab(1);   // another tab and back: the grid is laid out again, as when the pilot opens the log after the run
        panel.ShowTab(AtlasLogPanel.LogTab);
        if (detail) panel.ShowDetail(entry);
        panel.SkipAnimations();
        panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));
        panel.SkipAnimations();
        Canvas.ForceUpdateCanvases();
        rig.Ignore("MainMenuCanvas");
    }
}
