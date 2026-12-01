using System;
using System.IO;
using UnityEngine;

// Preview-only: the boss fight (after the intro's WARNING slab slid out) and the danger card on wide windows and the
// user's phone, stills for the warning-card fit fix (WarningCardFitTest).
//   SHOWCASE_DIR = output folder
public static class WarningCardFitCapture
{
    static readonly string[] Screens = { "game-boss-fight", "game-boss-intro", "game-danger-card" };
    static readonly string[] Devices = { "desk-1920x1080", "desk-2560x1080", "desk-2560x1600", "flip7-1080x2520" };

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR") ?? "Builds/WarningCardFit";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            foreach (var id in Screens)
            {
                var s = Array.Find(ScreenFitScreens.All, x => x.id == id);
                if (s == null) { Debug.Log("[WARNFIT] missing " + id); continue; }
                foreach (var did in Devices)
                {
                    var d = FitDevice.Find(did);
                    if (d == null) { Debug.Log("[WARNFIT] missing device " + did); continue; }
                    try
                    {
                        var shot = ScreenFitRunner.Run(s, d, Path.Combine(dir, id + "@" + did + ".png"), 0);
                        Debug.Log("[WARNFIT] " + id + " @ " + did + " err=" + shot.error + " failures=" + shot.failures);
                        foreach (var f in shot.findings) Debug.Log("[WARNFIT]   " + f.kind + " " + f.element + ": " + f.detail);
                    }
                    catch (Exception e) { Debug.Log("[WARNFIT] " + id + " @ " + did + " failed: " + e); }
                }
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
