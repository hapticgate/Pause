using System;
using System.IO;
using UnityEngine;

// Stills of every place a world's thumbnail shows in the atlas log: the WORLDS grid card, the world detail (INFO) and its
// BACKDROPS tab, for Frost, Desert and Spire, on the Flip 7 and its cover screen (everything unlocked: developer mode).
//   ATLAS_THUMB_DIR = output folder (default Builds/AtlasThumbs), ATLAS_THUMB_DEVICES = comma list of FitDevice ids
//   scripts/unity-batch.sh -projectPath Pause -executeMethod AtlasLogThumbCapture.Run   (needs a GPU: no -nographics)
public static class AtlasLogThumbCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("ATLAS_THUMB_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/AtlasThumbs";
        Directory.CreateDirectory(dir);
        WorldManager.SpireEnabled = true;   // the dev build the pilot plays (before the catalogue is first built)
        string ids = Environment.GetEnvironmentVariable("ATLAS_THUMB_DEVICES");
        if (string.IsNullOrEmpty(ids)) ids = "flip7-1080x2520,flip7-cover-948x1048";
        foreach (string did in ids.Split(','))
        {
            var device = FitDevice.Find(did);
            foreach (string world in new[] { "Frost", "Desert", "Spire" })
            {
                int w = Array.FindIndex(WorldManager.Worlds, x => x.displayName == world);
                Shoot(device, dir, did + "-" + world.ToLowerInvariant() + "-info", w, false, false);
                Shoot(device, dir, did + "-" + world.ToLowerInvariant() + "-backdrops", w, true, false);
            }
            Shoot(device, dir, did + "-worlds-grid", 7, false, true);
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Shoot(FitDevice device, string dir, string name, int world, bool backdrops, bool grid)
    {
        var screen = new FitScreen { id = name, scene = "startS4", fullBleed = true, title = name, stage = r => Stage(r, world, backdrops, grid) };
        using (new TestHarness.Sandbox())
        {
            try
            {
                var shot = ScreenFitRunner.Run(screen, device, Path.Combine(dir, name + ".png"), 0);
                Debug.Log("[ATLASTHUMBCAP] " + name + " err=" + shot.error);
            }
            catch (Exception e) { Debug.Log("[ATLASTHUMBCAP] " + name + " failed: " + e); }
        }
    }

    static void Stage(ScreenFitRig rig, int world, bool backdrops, bool grid)
    {
        ScreenFitScreens.Find("codex-world-detail").stage(rig);   // home + developer mode + the panel (reopened below on our world)
        var panel = AtlasLogPanel.Current;
        panel.ShowTab(4);   // WORLDS
        if (!grid)
        {
            panel.ShowDetail(AtlasLog.Find(AtlasLogCatalogue.WorldIds[world]));
            if (backdrops) panel.SelectDetailTab(AtlasLogPanel.DetailTabBackdrops);
        }
        panel.SkipAnimations();
        panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));
        panel.SkipAnimations();
        Canvas.ForceUpdateCanvases();
        rig.Ignore("MainMenuCanvas");
    }
}
