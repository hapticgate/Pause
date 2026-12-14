using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

// The App Store review screenshot for the $99.99 60,000 star dust pack (stardust_60000): the dock's GET STAR DUST card
// (DockShopLink.Tap, the real decision and card) over the Space Dock for a ship only the 60,000 pack covers, on a 6.7"
// iPhone (1290x2796). The editor has no store, so the pack prices are set as the App Store would show them ($99.99).
//   STARDUST_REVIEW_PNG = output file (default Builds/Review/stardust_60000_review.png)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod StardustReviewCapture.Run   (needs a GPU: no -nographics)
public static class StardustReviewCapture
{
    public static void Run()
    {
        string file = Environment.GetEnvironmentVariable("STARDUST_REVIEW_PNG");
        if (string.IsNullOrEmpty(file)) file = "Builds/Review/stardust_60000_review.png";
        var device = FitDevice.Find("iphone-15pm");
        var screen = new FitScreen { id = "stardust-60000-review", scene = "shopS6", fullBleed = true, title = "GET STAR DUST: the 60,000 pack", stage = Stage };
        using (new TestHarness.Sandbox())
        {
            try
            {
                var shot = ScreenFitRunner.Run(screen, device, file, 0);
                Debug.Log("[REVIEWCAP] " + file + " err=" + shot.error + " failures=" + shot.failures);
            }
            catch (Exception e) { Debug.Log("[REVIEWCAP] failed: " + e); }
            finally
            {
                if (DustOfferCard.Current != null) DustOfferCard.Current.Close();
                DockShopLink.ResetForTests();
                foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
                SupportPurchase.ResetSession();
                DustOffer.ResetForTests();
                DustOfferBonus.ResetAll();
            }
        }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("dock-popup-owned").stage(rig);
        DeveloperUnlocks.SetEnabled(false);
        DustOffer.ResetForTests();
        DustOffer.InRun = () => false;
        DustOfferBonus.ResetAll();
        string[] prices = { "$3.99", "$9.99", "$19.99", "$99.99" };
        for (int i = 0; i < SupportPurchase.Packs.Length; i++)
        {
            SupportPurchase.Packs[i].SetPrice(prices[i]);
            SupportPurchase.Packs[i].LaunchFlow = () => { };
        }
        // the dearest dust ship: more than the 10,000 pack (+2,500) covers, so the card recommends the 60,000 pack
        int ship = 1; float cost = 0f;
        for (int i = 1; i < shopingShips.Prices.Length; i++)
        {
            if (PremiumShips.IsPremium(i) || ShipId.IsOwned(i)) continue;
            float c = shopingShips.CostFor(i);
            if (c > cost && c < float.MaxValue) { cost = c; ship = i; }
        }
        float balance = StarDustLedger.Saved;   // what the dock's header shows
        var t = new DockShopLink.Target
        {
            shipId = ship, price = Mathf.CeilToInt(cost), what = (ShipId.NameOf(ship) ?? "SHIP").ToUpperInvariant(),
            upgrade = (ShipId.NameOf(ship) ?? "SHIP").ToUpperInvariant(), shadowSkin = 0, badge = "",
        };
        var route = DockShopLink.Tap(t, balance, null);
        var card = DustOfferCard.Current;
        Debug.Log("[REVIEWCAP] ship " + ship + " costs " + cost + " -> " + route + ", pack " + (card != null ? card.Offer.pack.dust.ToString() : "none"));
        if (card == null || card.Offer.pack != SupportPurchase.Mega) throw new InvalidOperationException("the 60,000 pack card did not open");
        var badge = GameObject.Find("~DevBuildBadge");   // a developer marker, not part of the game a player sees
        if (badge != null) Object.DestroyImmediate(badge);
        rig.Sync();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        card.GetType().GetMethod("Refit", flags).Invoke(card, null);
        card.GetType().GetMethod("Apply", flags).Invoke(card, new object[] { 1f });
        Canvas.ForceUpdateCanvases();
    }
}
