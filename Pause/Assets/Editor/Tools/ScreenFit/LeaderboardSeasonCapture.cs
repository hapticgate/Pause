using System;
using System.IO;
using UnityEngine;

// Renders the shared leaderboard panel with the SEASON chip and the S1 badges (the ScreenFit "leaderboard-shared"
// stage: two in five rows are Season 1, the filter back on ALL) on a small, a mid and a large phone.
//   SHOWCASE_DIR (CI preview) or SCREEN_FIT_DIR = output folder
//   gh workflow run unity-tests.yml -f preview=LeaderboardSeasonCapture.Run   (needs a GPU: no -nographics)
public static class LeaderboardSeasonCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Environment.GetEnvironmentVariable("SCREEN_FIT_DIR") ?? "Builds/LeaderboardSeason";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            foreach (string id in new[] { "and-480x854", "and-1080x2340-notch", "iphone-16pm" })
            {
                var d = FitDevice.Find(id);
                var shot = ScreenFitRunner.Run(ScreenFitScreens.Find("leaderboard-shared"), d, Path.Combine(dir, "leaderboard_season_" + id + ".png"), 0);
                Debug.Log("[LBSEASON] " + d.id + " err=" + shot.error + " failures=" + shot.failures);
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
