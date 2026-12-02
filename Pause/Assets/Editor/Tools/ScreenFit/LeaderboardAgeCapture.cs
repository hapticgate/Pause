using System;
using System.IO;
using UnityEngine;

// Renders the shared leaderboard panel with the age chips on the run line (the ScreenFit "leaderboard-shared" stage: rows
// aged TODAY, 1D, 3D, 12D, 62D, 1Y and one with no time) on a small, a 9:19.5 and a large phone.
//   SHOWCASE_DIR (CI preview) or SCREEN_FIT_DIR = output folder
//   gh workflow run unity-tests.yml -f preview=LeaderboardAgeCapture.Run   (needs a GPU: no -nographics)
public static class LeaderboardAgeCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Environment.GetEnvironmentVariable("SCREEN_FIT_DIR") ?? "Builds/LeaderboardAge";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            foreach (string id in new[] { "and-480x854", "and-1080x2340-notch", "iphone-16pm" })
            {
                var d = FitDevice.Find(id);
                var shot = ScreenFitRunner.Run(ScreenFitScreens.Find("leaderboard-shared"), d, Path.Combine(dir, "leaderboard_age_" + id + ".png"), 0);
                Debug.Log("[LBAGE] " + d.id + " err=" + shot.error + " failures=" + shot.failures);
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
