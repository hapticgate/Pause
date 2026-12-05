using System;
using System.IO;
using UnityEngine;

// Preview-only stills (no video): the "short on stardust" offer over the Space Dock, opened by the REAL dock path
// (SpaceDock.BuySkin on the ship's next colour, 600 dust short), and the line-by-line reset refund popup
// (Season2Popup.ShowBreakdown) over the home screen. One phone (the Flip 7 test device).
//   DUST_OFFER_CAPTURE_DIR = output folder (default Builds/DustOffer)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod DustOfferCapture.Run   (needs a GPU: no -nographics)
public static class DustOfferCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("DUST_OFFER_CAPTURE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/DustOffer";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("flip7-1080x2520");
        var screens = new[]
        {
            new FitScreen { id = "dust-offer", scene = "shopS6", fullBleed = true, title = "Dock: short on stardust offer", stage = StageOffer },
            new FitScreen { id = "refund-breakdown", scene = "startS4", fullBleed = true, title = "Reset refund, line by line", stage = StageRefund },
        };
        foreach (var s in screens)
            using (new TestHarness.Sandbox())
            {
                try
                {
                    var shot = ScreenFitRunner.Run(s, device, Path.Combine(dir, s.id + ".png"), 0);
                    Debug.Log("[DUSTCAP] " + s.id + " err=" + shot.error + " failures=" + shot.failures);
                    foreach (var f in shot.findings) Debug.Log("[DUSTCAP]   " + f.kind + " " + f.element + ": " + f.detail);
                }
                catch (Exception e) { Debug.Log("[DUSTCAP] " + s.id + " failed: " + e); }
                finally
                {
                    if (DustOfferCard.Current != null) DustOfferCard.Current.Close();
                    if (Season2Popup.Current != null) Season2Popup.Current.Close(false);
                    foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
                    SupportPurchase.ResetSession();
                    DustOffer.ResetForTests();
                    DustOfferBonus.ResetAll();
                }
            }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void StageOffer(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("dock-popup-owned").stage(rig);   // ship 8 owned with its first colour, selected
        DustOffer.ResetForTests();
        DustOfferBonus.ResetAll();
        PlayerPrefs.DeleteKey(UpgradeOfferStore.EnabledKey);
        // Store prices as Play would localize them (the editor has no store).
        string[] prices = { "$3.99", "$9.99", "$19.99" };
        for (int i = 0; i < SupportPurchase.Packs.Length; i++)
        {
            SupportPurchase.Packs[i].SetPrice(prices[i]);
            SupportPurchase.Packs[i].LaunchFlow = () => { };
        }
        const int ship = 8;
        var next = UpgradeOfferStore.NextSkin(ship);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, Mathf.Max(0f, next.price - 600f));
        var dock = SpaceDock.Instance;
        ShipSkins.SetPreview(ship, next.skin);
        dock.BuySkin(ship, next.skin);
        Debug.Log("[DUSTCAP] next colour " + next.skin + " costs " + next.price + "; card " + (dock.LastDustOffer != null ? "shown" : "NOT shown"));
        rig.Sync();
        if (dock.LastDustOffer != null) FullyIn(dock.LastDustOffer);
        Canvas.ForceUpdateCanvases();
    }

    // The cards fit themselves when built (before the rig moved their canvas onto its camera) and fade in from Update
    // (unscaled time), which an edit-mode capture never runs: refit on the rig's canvas, then show the end of the pop-in.
    static void FullyIn(Component card)
    {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        card.GetType().GetMethod("Refit", flags).Invoke(card, null);
        card.GetType().GetMethod("Apply", flags).Invoke(card, new object[] { 1f });
        Canvas.ForceUpdateCanvases();
    }

    static void StageRefund(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("home").stage(rig);
        // 18,450 spent this season, 2,500 of it from a bought pack.
        var popup = Season2Popup.ShowBreakdown(SeasonRefund.Lines(18450, 2500, SeasonConfig.EarnedRefundPercent));
        rig.Sync();
        FullyIn(popup);
        Canvas.ForceUpdateCanvases();
    }
}
