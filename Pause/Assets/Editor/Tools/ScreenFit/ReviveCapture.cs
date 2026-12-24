using System;
using System.IO;
using UnityEngine;

// Preview-only stills for the REVIVE / REZ work (docs/revive-rez.md): the crash card in loop 1 (WATCH AD + a Rez) and in loop 2
// and later (a Rez to buy), the Shop's REVIVE row, and the Power-Ups leaderboard with paid-Rez rows. Two devices: the Flip 7
// (1080x2520) and its cover screen (948x1048).
//   REVIVE_CAPTURE_DIR = output folder (default Builds/Revive)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod ReviveCapture.Run   (needs a GPU: no -nographics)
public static class ReviveCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("REVIVE_CAPTURE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/Revive";
        Directory.CreateDirectory(dir);
        var devices = new[] { FitDevice.Find("flip7-1080x2520"), FitDevice.Find("flip7-cover-948x1048") };
        var screens = new[]
        {
            ScreenFitScreens.Find("game-revive-loop1"),
            ScreenFitScreens.Find("game-revive-owner"),
            ScreenFitScreens.Find("game-revive-loop2"),
            new FitScreen { id = "shop-rez", scene = "startS4", fullBleed = true, title = "Shop: the REVIVE row", stage = StageShop },
            new FitScreen { id = "leaderboard-power-ups", scene = "leaderboardS3", fullBleed = true, title = "Leaderboard: Power-Ups tab with paid-Rez rows", stage = StagePower },
        };
        foreach (var device in devices)
        foreach (var s in screens)
            using (new TestHarness.Sandbox())
            {
                try
                {
                    var shot = ScreenFitRunner.Run(s, device, Path.Combine(dir, s.id + "@" + device.id + ".png"), 0);
                    Debug.Log("[REVIVECAP] " + s.id + " @ " + device.id + " err=" + shot.error + " failures=" + shot.failures);
                    foreach (var f in shot.findings) Debug.Log("[REVIVECAP]   " + f.kind + " " + f.element + ": " + f.detail);
                }
                catch (Exception e) { Debug.Log("[REVIVECAP] " + s.id + " failed: " + e); }
                finally
                {
                    if (ShopPanel.Current != null) ShopPanel.Current.Close();
                    ReviveOffer.Reset();
                    RezPurchase.ResetSession();
                }
            }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void StageShop(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("shop").stage(rig);
        RezStore.Record("capture-rez-1"); RezStore.Record("capture-rez-2");
        var panel = ShopPanel.Current;
        panel.Refresh();
        panel.ScrollToKind(ShopRowKind.Rez);
        Canvas.ForceUpdateCanvases();
        rig.Sync();
    }

    static void StagePower(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("leaderboard-shared").stage(rig);   // (the staging leaves the panel on the Power-Ups tab's checks; select it for the still)
        var panel = LeaderboardPanel.Current;
        if (panel != null)
        {
            panel.SelectBoard(LeaderboardBoards.BoostedRuns);
            rig.Sync();
            panel.SendMessage("Update");
            Canvas.ForceUpdateCanvases();
        }
    }
}
