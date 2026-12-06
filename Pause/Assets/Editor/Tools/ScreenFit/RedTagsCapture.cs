using System;
using System.IO;
using UnityEngine;

// Preview-only: the screens that show red tags, one phone, stills (red tags design pass, phase 1).
//   SHOWCASE_DIR = output folder
public static class RedTagsCapture
{
    static readonly string[] Ids =
    {
        "game-popups", "game-world-banner", "game-boss-intro", "game-portal-pressure", "game-hint", "game-paused",
        "game-death", "game-upgrade-offer", "game-ship-offer", "shop-unavailable", "dock-popup-buy", "leaderboard",
        "home", "codex-grid",
    };

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR") ?? "Builds/RedTags";
        Directory.CreateDirectory(dir);
        var d = FitDevice.Find("and-720x1280");
        using (new TestHarness.Sandbox())
        {
            foreach (var id in Ids)
            {
                var s = Array.Find(ScreenFitScreens.All, x => x.id == id);
                if (s == null) { Debug.Log("[REDTAGS] missing " + id); continue; }
                var shot = ScreenFitRunner.Run(s, d, Path.Combine(dir, id + ".png"), 0);
                Debug.Log("[REDTAGS] " + id + " err=" + shot.error);
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
