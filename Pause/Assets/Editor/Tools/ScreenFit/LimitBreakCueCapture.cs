using System;
using System.IO;
using UnityEngine;

// Preview-only stills (no video) of the LIMIT BREAK cue (LimitBreakCue) on a 720x1280 phone: the berth (frame + pill), the
// card with the promoted LIMIT row, the one-time "NEW: LIMIT BREAK" callout over the dock, and the Shop's star dust packs
// (1,000 / 3,000 / 10,000). PNGs; a script composes them into one sheet.
//   LIMIT_CUE_CAPTURE_DIR = output folder (default Builds/LimitBreakCue)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod LimitBreakCueCapture.Run   (needs a GPU: no -nographics)
public static class LimitBreakCueCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("LIMIT_CUE_CAPTURE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/LimitBreakCue";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("and-720x1280");
        var screens = new[]
        {
            new FitScreen { id = "1-berth", scene = "shopS6", fullBleed = true, title = "Berth: LIMIT BREAK cue", stage = r => ScreenFitScreens.DockLimitCue(r, false) },
            new FitScreen { id = "2-card", scene = "shopS6", fullBleed = true, title = "Card: promoted LIMIT row", stage = r => ScreenFitScreens.DockLimitCue(r, true) },
            new FitScreen { id = "3-callout", scene = "shopS6", fullBleed = true, title = "One-time callout", stage = StageCallout },
            new FitScreen { id = "4-shop-packs", scene = "startS4", fullBleed = true, title = "Shop: star dust packs", stage = r => ScreenFitScreens.Find("shop").stage(r) },
        };
        foreach (var s in screens)
            using (new TestHarness.Sandbox())
            {
                try
                {
                    var shot = ScreenFitRunner.Run(s, device, Path.Combine(dir, s.id + ".png"), 0);
                    Debug.Log("[LIMITCUE] " + s.id + " err=" + shot.error + " failures=" + shot.failures);
                    foreach (var f in shot.findings) Debug.Log("[LIMITCUE]   " + f.kind + " " + f.element + ": " + f.detail);
                }
                catch (Exception e) { Debug.Log("[LIMITCUE] " + s.id + " failed: " + e); }
                finally { foreach (var p in SupportPurchase.Packs) p.SetPrice(null); SupportPurchase.ResetSession(); }
            }
        UnityEditor.EditorApplication.Exit(0);
    }

    // The dock opening on a ship that can be limit broken, the callout never seen: the bubble beside its berth.
    static void StageCallout(ScreenFitRig rig)
    {
        ScreenFitScreens.DockLimitCue(rig, false, true);
        var c = SpaceDock.Instance.LimitCallout;
        Debug.Log("[LIMITCUE] callout " + (c != null && c.Showing ? c.HeadingText + " / " + c.LineText + " at " + c.WorldRect : "NOT shown"));
        if (c != null) { c.Place(); c.Step(.2f); }
    }
}
