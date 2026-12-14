using System;
using System.IO;
using UnityEngine;

// Preview-only stills (no video) for 1.3.0: the dock's GET STAR DUST action (the real SpaceDock.BuySkin path, 600 dust
// short), the purchase card it opens over the dock for the covering pack (+25%; the Shop when no single pack covers it), and
// the update's pull-back lesson
// for an existing pilot (TriggerLesson, the pull-only cold open). One phone (the Flip 7 test device).
//   DOCK_SHOP_CAPTURE_DIR = output folder (default Builds/DockShop)
//   scripts/unity-batch.sh -projectPath Pause -executeMethod DockShopCapture.Run   (needs a GPU: no -nographics)
public static class DockShopCapture
{
    const float Dt = 1f / 60f;

    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("DOCK_SHOP_CAPTURE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/DockShop";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("flip7-1080x2520");
        var screens = new[]
        {
            new FitScreen { id = "dock-get-dust", scene = "shopS6", fullBleed = true, title = "Dock: short -> GET STAR DUST", stage = r => StageDock(r, false) },
            new FitScreen { id = "dock-shop-focus", scene = "shopS6", fullBleed = true, title = "GET STAR DUST: the covering pack's card over the dock", stage = r => StageDock(r, true) },
            new FitScreen { id = "update-lesson", scene = "startS4", fullBleed = true, title = "Update: pull-back lesson", stage = StageLesson },
        };
        foreach (var s in screens)
            using (new TestHarness.Sandbox())
            {
                var dueWas = HomeIntro.PlayDue; var doneWas = ColdOpen.Completed; var runWas = ColdOpen.LoadRun; var lessonWas = ColdOpen.LessonCompleted;
                try
                {
                    var shot = ScreenFitRunner.Run(s, device, Path.Combine(dir, s.id + ".png"), 0);
                    Debug.Log("[DOCKSHOPCAP] " + s.id + " err=" + shot.error + " failures=" + shot.failures);
                }
                catch (Exception e) { Debug.Log("[DOCKSHOPCAP] " + s.id + " failed: " + e); }
                finally
                {
                    if (ShopPanel.Current != null) ShopPanel.Current.Close();
                    if (DustOfferCard.Current != null) DustOfferCard.Current.Close();
                    DockShopLink.ResetForTests();
                    foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
                    SupportPurchase.ResetSession();
                    DustOffer.ResetForTests();
                    DustOfferBonus.ResetAll();
                    HomeIntro.PlayDue = dueWas; ColdOpen.Completed = doneWas; ColdOpen.LoadRun = runWas; ColdOpen.LessonCompleted = lessonWas;
                    ColdOpen.PullLessonOverride = null;
                    TriggerLesson.Override = false;
                    PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
                    IntroLaunch.Reset();
                    ColdOpenHandOff.Clear();
                }
            }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void StageDock(ScreenFitRig rig, bool shop)
    {
        ScreenFitScreens.Find("dock-popup-owned").stage(rig);   // ship 8 owned with its first colour, selected
        DeveloperUnlocks.SetEnabled(false);
        DustOffer.ResetForTests();
        DustOfferBonus.ResetAll();
        DockShopLink.ResetForTests();
        PlayerPrefs.SetString(DustOffer.LastShownKey, DateTime.UtcNow.Ticks.ToString());   // the paced card is resting
        string[] prices = { "$3.99", "$9.99", "$19.99", "$99.99" };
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
        var popup = dock.popup;
        Debug.Log("[DOCKSHOPCAP] colour " + next.skin + " costs " + next.price + "; GET STAR DUST " + popup.ShortLinkShown);
        rig.Sync();
        Canvas.ForceUpdateCanvases();
        if (!shop) return;
        popup.SkipShortLinkGuard();
        popup.Press();
        if (DustOfferCard.Current != null) { rig.Sync(); Canvas.ForceUpdateCanvases(); return; }   // the usual case: the card
        var panel = ShopPanel.Current;
        if (panel == null) throw new InvalidOperationException("GET STAR DUST opened neither the card nor the Shop");
        rig.Sync();
        panel.Refresh();
        panel.Layout();
        if (DockShopLink.HasFocus) panel.ScrollToPack(DockShopLink.Focus.pack);
        Canvas.ForceUpdateCanvases();
        rig.Ignore("MainMenuCanvas");
    }

    static void StageLesson(ScreenFitRig rig)
    {
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");   // an existing pilot
        PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
        ColdOpen.PullLessonOverride = false;
        TriggerLesson.Override = true;
        ColdOpen.LessonCompleted = () => { };
        IntroLaunch.Reset();
        IntroLaunch.Arm();
        var open = ScreenFitScreens.ColdOpenStage(rig, 0);
        var intro = UnityEngine.Object.FindFirstObjectByType<HomeIntro>();
        var sim = open.Sim;
        Action<float> run = seconds => { for (float t = 0f; t < seconds; t += Dt) { if (intro != null) intro.Step(Dt); open.Step(Dt); } };
        sim.Press(sim.ship - sim.Perch);
        for (int i = 0; i < 300 && !sim.charged; i++) run(Dt);
        run(.3f);
        Debug.Log("[DOCKSHOPCAP] lesson pull-only " + open.PullOnly + " beat " + sim.beat + " sign " + open.Sign.text);
        rig.Sync();
        Canvas.ForceUpdateCanvases();
        open.Step(1e-4f);
        rig.Sync();
    }
}
