using System;
using System.IO;
using UnityEngine;

// Preview-only: every page with a BACK (or a popup's X), the cold open's SKIP and two pages of the game's other buttons
// (home, the death panel) to hold them against, stills, for the uniform back button pass (BackButton): each
// page on an island iPhone, two of them on the 2560x1600 desktop window too. Before / after sheets come from these.
//   SHOWCASE_DIR = output folder
public static class BackButtonCapture
{
    static readonly string[] Ids =
    {
        "codex-grid", "codex-detail", "codex-music", "codex-world-detail", "codex-backdrops", "codex-backdrop-viewer",
        "shop", "options-player", "leaderboard", "leaderboard-settings", "credits", "dock", "dock-popup-owned",
        "coldopen-hold", "home", "game-death",
    };
    static readonly string[] DeskIds = { "codex-grid", "dock" };

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR") ?? "Builds/BackButton";
        Directory.CreateDirectory(dir);
        Shoot(dir, FitDevice.Find("iphone-15"), Ids);
        Shoot(dir, FitDevice.Find("desk-2560x1600"), DeskIds);
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Shoot(string dir, FitDevice d, string[] ids)
    {
        foreach (var id in ids)
            using (new TestHarness.Sandbox())
            {
                var s = Array.Find(ScreenFitScreens.All, x => x.id == id);
                if (s == null) { Debug.Log("[BACKCAP] missing " + id); continue; }
                try
                {
                    var shot = ScreenFitRunner.Run(s, d, Path.Combine(dir, id + "_" + d.id + ".png"), 0);
                    Debug.Log("[BACKCAP] " + id + " @ " + d.id + " err=" + shot.error);
                    foreach (var f in shot.findings) Debug.Log("[BACKCAP]   " + (f.waived ? "WAIVED " : "") + f.kind + " " + f.element + ": " + f.detail);
                }
                catch (Exception e) { Debug.Log("[BACKCAP] " + id + " failed: " + e); }
            }
    }
}
