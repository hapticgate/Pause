using System;
using System.IO;
using UnityEngine;

// Preview-only: the screens that showed red tags, one phone, stills (the semantic tag colours pass: TagPalette, the
// danger card). Adds the boss warning's banner card (BossWarningPreview, a second in) beside the ScreenFit screens.
//   SHOWCASE_DIR = output folder
public static class RedTagsCapture
{
    static readonly string[] Ids =
    {
        "game-popups", "game-world-banner", "game-danger-card", "game-danger-descent", "game-boss-intro",
        "game-portal-pressure", "game-hint", "game-paused", "game-death", "game-upgrade-offer", "dock-popup-buy",
        "leaderboard", "codex-grid",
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
            try { BossWarningPreview.Shot(new Vector2Int(720, 1280), 1, 28.8f, true, false, false, Path.Combine(dir, "boss-warning.png")); }
            catch (Exception e) { Debug.Log("[REDTAGS] boss-warning failed: " + e); }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
