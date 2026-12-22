using System;
using System.IO;
using UnityEngine;

// Stills of the enlarged dock preview: the dock card with its mini clip (before), then the same card with the mini tapped (after), on
// the Flip 7 (1080x2520), its cover (948x1048), a wide short window (2520x1080) and a 1080x1920 phone.
//   PREVIEW_ENLARGE_DIR = output folder (default Builds/PreviewEnlarge)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod PreviewEnlargeCapture.Run   (needs a GPU: no -nographics)
public static class PreviewEnlargeCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("PREVIEW_ENLARGE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/PreviewEnlarge";
        Directory.CreateDirectory(dir);
        var devices = new[]
        {
            FitDevice.Find("flip7-1080x2520"), FitDevice.Find("flip7-cover-948x1048"), FitDevice.Find("and-1080x1920"),
            new FitDevice { id = "wide-2520x1080", name = "Wide 2520x1080", w = 2520, h = 1080, pxPerPt = 2.625f },
        };
        foreach (var device in devices)
            foreach (bool after in new[] { false, true })
            {
                var screen = new FitScreen { id = "dock-preview", scene = "shopS6", fullBleed = true, title = "Dock preview " + (after ? "enlarged" : "mini"), stage = r => Stage(r, after, device) };
                using (new TestHarness.Sandbox())
                    try
                    {
                        var shot = ScreenFitRunner.Run(screen, device, Path.Combine(dir, device.id + (after ? "-after" : "-before") + ".png"), 0);
                        Debug.Log("[ENLARGECAP] " + device.id + " after=" + after + " err=" + shot.error);
                    }
                    catch (Exception e) { Debug.Log("[ENLARGECAP] " + device.id + " failed: " + e); }
                    finally { PreviewEnlarge.CloseNow(); PreviewEnlarge.ScreenOverride = Vector2.zero; }
            }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig, bool after, FitDevice device)
    {
        ScreenFitScreens.Find("dock-popup-owned").stage(rig);   // ship 8 owned, selected, its card up
        rig.Sync();
        Canvas.ForceUpdateCanvases();
        if (!after) return;
        PreviewEnlarge.ScreenOverride = new Vector2(device.w, device.h);
        SpaceDock.Instance.popup.TapPreviewFrame();
        var big = PreviewEnlarge.Current;
        if (big == null) throw new InvalidOperationException("the tap did not open the enlarged view");
        big.Tick(PreviewEnlarge.OpenSeconds + .05f);
        rig.Sync();
        Canvas.ForceUpdateCanvases();
    }
}
