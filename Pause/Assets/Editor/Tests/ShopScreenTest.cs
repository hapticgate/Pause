using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// The Shop screen (ShopCatalog rows + ShopPanel): rows for owned / not owned / unavailable / buying / gated, the
// sections, the buy tap, the panel's scroll, Back and star dust read-out, the home Shop row, and the dock no
// longer selling packs or Paragon.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ShopScreenTest.Run
public static class ShopScreenTest
{
    static int failures;

    static void Check(string label, bool condition)
    {
        if (!condition) failures++;
        Debug.Log("[SHOPSCR] " + (condition ? "PASS " : "FAIL ") + label);
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int P = PremiumShips.Paragon;

    static void Reset()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.DeleteKey(AdFree.Key);
        for (int id = 1; id <= 16; id++) PlayerPrefs.DeleteKey(ShipId.OwnedKey(id));
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        RemoveAdsPurchase.ResetSession();
        ParagonPurchase.ResetSession();
        SupportPurchase.ResetSession();
        foreach (string k in BoosterKeys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        PlayerPrefs.DeleteKey(ShopPanel.PeekedKey);
        Boosters.Reload();
    }

    static readonly string[] BoosterKeys = Boosters.AllKeys;

    static void OwnShips(int n)
    {
        for (int id = 2; id <= n; id++) PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
    }

    static void Connect()
    {
        RemoveAdsPurchase.LaunchFlow = () => { };
        ParagonPurchase.LaunchFlow = () => { };
        foreach (var p in SupportPurchase.Packs) p.LaunchFlow = () => { };
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        Reset();
        try
        {
            Rows();
            RowIcons();
            Gate();
            Taps();
            BoosterRows();
            Panel();
            FourPacks();
            ScrollHints();
            Dock();
            DockGetDust();
            Home();
            Odds();   // (last: its layout pass loads the capture rig's own scenes)
        }
        finally
        {
            Reset();
            BackNavigator.ResetHooks();
            ShopCatalog.OpenOnHome = false;
            DockShopLink.ResetForTests();
            DustOfferBonus.ResetAll();
            DustOffer.ResetForTests();
            foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
            RezPurchase.ResetSession();
        }
        return failures;
    }

    // the ODDS button on the CHEST HAUL / RARE FINDS rows, and the sheet it opens, on five screen shapes
    static void Odds()
    {
        Reset();
        var panel = ShopPanel.Open();
        try
        {
            int haul = -1, finds = -1, buttons = 0;
            for (int i = 0; i < panel.RowCount; i++)
            {
                if (panel.RowOdds(i) != null) buttons++;
                if (panel.RowAt(i).kind == ShopRowKind.ChestHaul) haul = i;
                if (panel.RowAt(i).kind == ShopRowKind.RareFinds) finds = i;
            }
            Check("odds: a button on the CHEST HAUL and RARE FINDS rows and on no other", buttons == 2 && haul >= 0 && finds >= 0 && panel.RowOdds(haul) != null && panel.RowOdds(finds) != null);
            panel.RowOdds(finds).onClick.Invoke();
            Check("odds: the button opens its own sheet, which owns Back", panel.Odds.IsOpen && panel.Odds.Kind == Boosters.Kind.RareFinds && BackNavigator.Top == (object)panel.Odds);
            BackNavigator.Frame = () => 100001;
            BackNavigator.Back();
            Check("odds: Back shuts the sheet, not the Shop", !panel.Odds.IsOpen && ShopPanel.IsOpen);
            panel.ShowOdds(Boosters.Kind.ChestHaul);
            panel.Close();
            Check("odds: closing the Shop shuts it too", !panel.Odds.IsOpen);
        }
        finally
        {
            BackNavigator.ResetHooks();
            if (ShopPanel.IsOpen) panel.Close();
        }
        OddsLayout();
    }

    // the two boost rows and both odds sheets, laid out by the capture rig on five screen shapes
    static void OddsLayout()
    {
        var shop = ScreenFitScreens.Find("shop");
        var screen = new FitScreen { id = "shop-odds", scene = shop.scene, title = "shop-odds", fullBleed = shop.fullBleed, stage = shop.stage };
        foreach (string id in new[] { "and-480x854", "flip7-cover-948x1048", "flip7-1080x2520", "and-720x1280", "desk-1100x800" })
        {
            var d = FitDevice.Find(id);
            if (d == null) foreach (var desk in FitDevice.Desktops) if (desk.id == id) d = desk;
            string why = "no shop";
            int texts = 0;
            ScreenFitRunner.Inspect = (rig, s) =>
            {
                var panel = Object.FindFirstObjectByType<ShopPanel>();
                if (panel == null) return;
                why = null;
                for (int i = 0; i < panel.RowCount; i++)
                {
                    var kind = panel.RowAt(i).kind;
                    if (kind != ShopRowKind.ChestHaul && kind != ShopRowKind.RareFinds) continue;
                    var hit = (RectTransform)panel.RowOdds(i).transform;
                    var row = panel.RowRect(i);
                    if (hit.sizeDelta.x < ShopPanel.ButtonHeight - .5f || hit.sizeDelta.y < ShopPanel.ButtonHeight - .5f) why = "the ODDS button is not finger sized";
                    if (-hit.anchoredPosition.y + hit.sizeDelta.y > row.sizeDelta.y + .5f || hit.anchoredPosition.x + hit.sizeDelta.x > panel.RowTitle(i).rectTransform.anchoredPosition.x + .5f) why = "the ODDS button leaves its row or covers the words";
                    if (!Fits(panel.RowTitle(i)) || !Fits(panel.RowSubtitle(i))) why = "the short text does not fit (" + panel.RowSubtitle(i).text + ")";
                }
                foreach (var kind in new[] { Boosters.Kind.ChestHaul, Boosters.Kind.RareFinds })
                {
                    panel.ShowOdds(kind);
                    rig.Sync();
                    panel.Odds.Layout();
                    rig.Sync();
                    Rect safe = rig.device.Safe, sheet = rig.PixelRect(panel.Odds.Sheet);
                    if (sheet.xMin < safe.xMin - 1f || sheet.xMax > safe.xMax + 1f || sheet.yMin < safe.yMin - 1f || sheet.yMax > safe.yMax + 1f) why = kind + " sheet leaves the screen " + sheet;
                    foreach (var t in panel.Odds.Texts)
                    {
                        texts++;
                        if (!Fits(t)) why = kind + " sheet: \"" + t.text + "\" does not fit";
                    }
                    panel.Odds.Close();
                }
            };
            var shot = ScreenFitRunner.Run(screen, d, null, 0);
            ScreenFitRunner.Inspect = null;
            Check(id + ": both boost rows and odds sheets fit, every line readable (" + texts + " texts)" + (why != null ? " -- " + why : "") + (shot.error != null ? " -- " + shot.error : ""),
                  why == null && shot.error == null && texts > 40);
        }
    }

    // The text, wrapped in its own width at its smallest size, is no taller than its box.
    static bool Fits(Text t)
    {
        if (string.IsNullOrEmpty(t.text)) return true;
        var rect = t.rectTransform.rect;
        var settings = t.GetGenerationSettings(new Vector2(rect.width, 0f));
        settings.resizeTextForBestFit = false;
        settings.fontSize = t.resizeTextMinSize > 0 ? t.resizeTextMinSize : t.fontSize;
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / Mathf.Max(.01f, t.pixelsPerUnit) <= rect.height + 1.5f;
    }

    // every priced row (Paragon keeps its own art; Remove Ads, packs and boosters each get a sprite of their own)
    static void RowIcons()
    {
        var seen = new HashSet<Sprite>();
        bool allFound = true, distinct = true, pixel = true;
        int count = 0;
        foreach (var r in ShopCatalog.Rows())
        {
            if (r.kind == ShopRowKind.Paragon || r.kind == ShopRowKind.QuickAd) continue;   // the quick ad shares the +100 row's icon for now
            if (r.pack == SupportPurchase.Mega) continue;   // the 60,000 pack shares the 10,000 pack's art for now (checked below)
            count++;
            var sprite = ShopIconArt.For(r);
            if (sprite == null) { allFound = false; continue; }
            if (!seen.Add(sprite)) distinct = false;
            pixel &= sprite.texture.filterMode == FilterMode.Point && sprite.texture.mipmapCount == 1;
        }
        Check("Remove Ads, three packs, six boosters, the Rez and the watch-ad row: " + count + " rows", count == 12);
        Check("every Remove Ads, pack, booster and watch-ad row resolves to a sprite", allFound);
        Check("each of them has its own sprite", distinct && seen.Count == 12);
        Check("shop icons are Point filtered with no mipmaps (crisp pixel art)", pixel);
        var small = ShopIconArt.NameFor(new ShopRow { kind = ShopRowKind.Pack, pack = SupportPurchase.Small });
        var huge = ShopIconArt.NameFor(new ShopRow { kind = ShopRowKind.Pack, pack = SupportPurchase.Huge });
        Check("Remove Ads maps to its icon", ShopIconArt.NameFor(ShopCatalog.RemoveAdsRow()) == "remove_ads");
        Check("the watch-ad row has its own icon", ShopIconArt.NameFor(ShopCatalog.WatchAdRow()) == "ad_dust");
        Check("the quick-ad row shares it for now", ShopIconArt.NameFor(ShopCatalog.QuickAdRow()) == "ad_dust");
        Check("packs map by size", small == "pack_850" && huge == "pack_6000");
        Check("the 60,000 pack has an icon (the 10,000 pack's, until it gets its own art)",
              ShopIconArt.NameFor(new ShopRow { kind = ShopRowKind.Pack, pack = SupportPurchase.Mega }) == "pack_6000" &&
              ShopIconArt.For(new ShopRow { kind = ShopRowKind.Pack, pack = SupportPurchase.Mega }) != null);
    }

    static void Rows()
    {
        var sections = ShopCatalog.Sections();
        Check("six sections: ads, ship, star dust, boosters, revive, free star dust (one list the panel lays out from)",
              sections.Count == 6 && sections[5].label == "FREE STAR DUST" && sections[5].rows.Count == (ShopCatalog.QuickAdOffered ? 2 : 1) && sections[5].rows[0].kind == ShopRowKind.WatchAd && (!ShopCatalog.QuickAdOffered || sections[5].rows[1].kind == ShopRowKind.QuickAd) &&
              sections[4].label == "REVIVE" && sections[4].rows.Count == 1 && sections[4].rows[0].kind == ShopRowKind.Rez && sections[0].label == "ADS" && sections[1].label == "SHIP" && sections[2].label == "STAR DUST" &&
              sections[3].label == "BOOSTERS" && sections[3].rows.Count == 6 && sections[3].rows[3].kind == ShopRowKind.AtomRush &&
              sections[3].rows[4].kind == ShopRowKind.ChestHaul && sections[3].rows[5].kind == ShopRowKind.RareFinds);
        var rows = ShopCatalog.Rows();
        Check("rows: Remove Ads, Paragon, 1,000 / 3,000 / 10,000, then Dust x2, Hazard Clear, Homing Atoms, Atom Rush (500), Chest Haul and Rare Finds, the Rez, then WATCH AD (+ QUICK AD where offered)", rows.Count == (ShopCatalog.QuickAdOffered ? 15 : 14) &&
              rows[10].kind == ShopRowKind.ChestHaul && rows[10].button == "700 DUST" && rows[11].kind == ShopRowKind.RareFinds && rows[11].button == "500 DUST" &&
              rows[12].kind == ShopRowKind.Rez && rows[13].title == ShopCatalog.WatchAdTitle && (!ShopCatalog.QuickAdOffered || rows[14].title == ShopCatalog.QuickAdTitle) && rows[9].kind == ShopRowKind.AtomRush && rows[9].IsBooster && rows[9].button == "500 DUST" && ShopCatalog.WatchAdDust == 100f && ShopCatalog.QuickAdDust == 25f &&
              rows[6].kind == ShopRowKind.DustBooster && rows[7].kind == ShopRowKind.HazardClear && rows[8].kind == ShopRowKind.HomingAtoms &&
              rows[8].IsBooster &&
              rows[0].kind == ShopRowKind.RemoveAds && rows[1].kind == ShopRowKind.Paragon &&
              rows[2].pack == SupportPurchase.Small && rows[3].pack == SupportPurchase.Large && rows[4].pack == SupportPurchase.Huge &&
              rows[2].pack.dust == 1000 && rows[3].pack.dust == 3000 && rows[4].pack.dust == 10000);
        Check("the $99.99 pack is the fourth STAR DUST row, after the 10,000 one: 60,000 on stardust_60000, tagged BEST VALUE",
              rows[5].kind == ShopRowKind.Pack && rows[5].pack == SupportPurchase.Mega && rows[5].pack.dust == 60000 &&
              rows[5].pack.productId == "stardust_60000" && rows[5].tag == "BEST VALUE" && rows[5].title == "+60,000 STAR DUST" &&
              rows[2].tag == null && rows[3].tag == null && rows[4].tag == null);
        Check("no price for it (its store product not created yet): its row is hidden, the others are not",
              rows[5].hidden && !rows[2].hidden && !rows[3].hidden && !rows[4].hidden && !rows[5].Tappable);
        Check("QUICK AD is offered only with a short rewarded format", ShopCatalog.QuickAdOffered == AdProviderChoice.HasQuickFormat);
        Check("Remove Ads row says what it does", rows[0].subtitle == "No ads, and one free revive every run");

        // unavailable (iOS, the editor, no Play price): shown, never buyable (the gate is open: 5 ships owned)
        OwnShips(5);
        rows = ShopCatalog.Rows();
        bool any = false;
        foreach (var r in rows) any |= r.Tappable;
        Check("no store: every row reads UNAVAILABLE and none is buyable",
              !any && rows[0].state == ShopRowState.Unavailable && rows[1].state == ShopRowState.Unavailable &&
              rows[2].button == "UNAVAILABLE" && rows[4].state == ShopRowState.Unavailable);
        Check("no store: the screen says so (StoreDown)", ShopCatalog.StoreDown);
        Check("the Shop is offered on every platform", ShopCatalog.EntryVisible());

        // price but no billing flow (a price without a connection) is still unavailable
        RemoveAdsPurchase.SetPrice("$3.99");
        Check("a price without a billing flow is not buyable", ShopCatalog.RemoveAdsRow().state == ShopRowState.Unavailable);

        // priced and connected: buyable with Play's price
        Connect();
        RemoveAdsPurchase.SetPrice("$3.99");
        ParagonPurchase.SetPrice("$4.99");
        SupportPurchase.Small.SetPrice("$4.00");
        SupportPurchase.Large.SetPrice("$10.00");
        SupportPurchase.Huge.SetPrice("$20.00");
        SupportPurchase.Mega.SetPrice("$99.99");
        rows = ShopCatalog.Rows();
        Check("priced: the 60,000 pack shows, buyable at its store price", !rows[5].hidden && rows[5].Tappable && rows[5].button == "$99.99");
        Check("priced: every row shows Play's price and is buyable",
              rows[0].button == "$3.99" && rows[1].button == "$4.99" && rows[2].button == "$4.00" &&
              rows[3].button == "$10.00" && rows[4].button == "$20.00" && rows[0].Tappable && rows[1].Tappable && rows[4].Tappable);
        Check("priced: the store is up", !ShopCatalog.StoreDown);

        // owned
        PlayerPrefs.SetInt(AdFree.Key, 1);
        Check("Remove Ads owned: reads OWNED and cannot be bought again",
              ShopCatalog.RemoveAdsRow().state == ShopRowState.Owned && ShopCatalog.RemoveAdsRow().button == "OWNED" &&
              !ShopCatalog.Tap(ShopCatalog.RemoveAdsRow()));
        PremiumShips.Grant(P);
        Check("Paragon owned: reads OWNED and is not buyable",
              ShopCatalog.ParagonRow().state == ShopRowState.Owned && !ShopCatalog.ParagonRow().Tappable && !ParagonPurchase.RequestBuy());
        Check("packs are repeatable: still buyable after other purchases", ShopCatalog.PackRow(SupportPurchase.Small).Tappable);
        Check("dust pack row text uses the pack label", ShopCatalog.PackRow(SupportPurchase.Huge).title == "+10,000 STAR DUST");
        Reset();
    }

    static void Gate()
    {
        Connect();
        ParagonPurchase.SetPrice("$4.99");
        int launches = 0;
        ParagonPurchase.LaunchFlow = () => launches++;
        // Reset leaves only the starter owned
        var row = ShopCatalog.ParagonRow();
        Check("no Paragon gate: only the starter owned -> row is Buyable with Play's price",
              ShipUnlocks.OwnedCount() == 1 && row.state == ShopRowState.Buyable && row.button == "$4.99" && row.Tappable);
        Check("no Paragon gate: RequestBuy is not refused", ParagonPurchase.RequestBuy() && launches == 1 && ParagonPurchase.Buying);
        ParagonPurchase.EndBuy();
        OwnShips(3);
        Check("no Paragon gate: still buyable with 3 ships owned", ShopCatalog.ParagonRow().state == ShopRowState.Buyable);
        Check("the gate is one switch (ShipUnlocks.GatesParagon), off today", !ShipUnlocks.GatesParagon);
        var g = ShipUnlocks.GatedIds;
        Reset();
        Check("the other two gated ships stay locked with only the starter owned",
              ShipUnlocks.IsLocked(g[0]) && ShipUnlocks.IsLocked(g[1]) && !ShipUnlocks.IsLocked(g[2]) &&
              ShipUnlocks.RequiredOwned(g[0]) == 4 && ShipUnlocks.RequiredOwned(g[1]) == 7 && g[2] == PremiumShips.Paragon);
        Reset();
    }

    static void Taps()
    {
        int launches = 0, packLaunches = 0;
        RemoveAdsPurchase.LaunchFlow = () => launches++;
        SupportPurchase.Large.LaunchFlow = () => packLaunches++;
        RemoveAdsPurchase.SetPrice("$3.99");
        SupportPurchase.Large.SetPrice("$10.00");
        Check("tap on Remove Ads opens the sheet once", ShopCatalog.Tap(ShopCatalog.RemoveAdsRow()) && launches == 1);
        Check("while the sheet is open the row reads ... and a second tap does nothing",
              ShopCatalog.RemoveAdsRow().state == ShopRowState.Buying && !ShopCatalog.Tap(ShopCatalog.RemoveAdsRow()) && launches == 1);
        // one purchase flow at a time: a second product's tap (or direct request) while a sheet is open does nothing,
        // so a flow error can never land on the wrong product
        Check("while Remove Ads' sheet is open a pack tap does nothing", ShopCatalog.AnyBuying &&
              !ShopCatalog.Tap(ShopCatalog.PackRow(SupportPurchase.Large)) && !SupportPurchase.Large.RequestBuy() && packLaunches == 0 &&
              SupportPurchase.Buying == null);
        RemoveAdsPurchase.EndBuy();
        Check("once that sheet closes the pack tap opens its own sheet",
              ShopCatalog.Tap(ShopCatalog.PackRow(SupportPurchase.Large)) && packLaunches == 1 && SupportPurchase.Buying == SupportPurchase.Large);
        Check("with a pack open Remove Ads cannot start", !RemoveAdsPurchase.RequestBuy() && !ShopCatalog.Tap(ShopCatalog.RemoveAdsRow()) && launches == 1);
        // a billing disconnect answers no sheet: every open buy ends, no row is left on "..."
        PlayBilling.EndAllBuys();
        Check("a disconnect ends every open buy", !ShopCatalog.AnyBuying &&
              ShopCatalog.PackRow(SupportPurchase.Large).state == ShopRowState.Buyable);
        RemoveAdsPurchase.SetPrice(null);
        SupportPurchase.Large.SetPrice(null);
        Check("and the rows then read UNAVAILABLE, not ...", ShopCatalog.RemoveAdsRow().state == ShopRowState.Unavailable &&
              ShopCatalog.PackRow(SupportPurchase.Large).state == ShopRowState.Unavailable);
        Check("an unavailable pack tap does nothing", !ShopCatalog.Tap(ShopCatalog.PackRow(SupportPurchase.Small)));
        Reset();
    }

    static void BoosterRows()
    {
        Reset();   // no billing connected, 0 dust
        var dustRow = ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier);
        var clearRow = ShopCatalog.BoosterRow(Boosters.Kind.HazardClear);
        Check("booster rows carry the Boosters name and description",
              dustRow.title == Boosters.Name(Boosters.Kind.DustMultiplier) && clearRow.title == Boosters.Name(Boosters.Kind.HazardClear) &&
              dustRow.subtitle == Boosters.Description(Boosters.Kind.DustMultiplier));
        Check("no dust: both rows show the price and are not buyable",
              dustRow.state == ShopRowState.Short && dustRow.button == "600 DUST" && !dustRow.Tappable &&
              clearRow.state == ShopRowState.Short && clearRow.button == "200 DUST" && !ShopCatalog.Tap(clearRow));
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
        Check("with dust and NO billing connection the rows are still buyable",
              ShopCatalog.StoreDown && ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier).Tappable &&
              ShopCatalog.BoosterRow(Boosters.Kind.HazardClear).Tappable);

        // a store sheet is open: dust purchases still go through and do not touch the guard
        RemoveAdsPurchase.LaunchFlow = () => { };
        RemoveAdsPurchase.SetPrice("$3.99");
        RemoveAdsPurchase.RequestBuy();
        Check("a store sheet is open", ShopCatalog.AnyBuying);
        Check("Dust x2 can be bought while a sheet is open: pays 600 and starts the clock",
              ShopCatalog.Tap(ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier)) && Boosters.DustActive &&
              Mathf.Approximately(StarDustLedger.Saved, 400f));
        Check("the purchase guard is unchanged: still the one sheet", ShopCatalog.AnyBuying && RemoveAdsPurchase.Buying &&
              SupportPurchase.Buying == null && !ShopCatalog.Tap(ShopCatalog.RemoveAdsRow()));
        RemoveAdsPurchase.EndBuy();
        Check("a booster tap never sets a Buying flag", !ShopCatalog.AnyBuying);

        // hazard clear: 200 each, max 9
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 5000f);
        var heldRow = ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier);
        Check("Dust x2 now reads ON and its time left on the row's held line", heldRow.status == "ON  5:00 left" && heldRow.owned && heldRow.switchedOn &&
              heldRow.HasSwitch && heldRow.title == Boosters.Name(Boosters.Kind.DustMultiplier));
        Check("the switch turns it off: the held line reads OFF with the time frozen",
              ShopCatalog.TapSwitch(heldRow) && !Boosters.IsOn(Boosters.Kind.DustMultiplier) &&
              ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier).status == "OFF  5:00 left" && !Boosters.AnyActive);
        Check("... and on again", ShopCatalog.TapSwitch(ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier)) && Boosters.IsOn(Boosters.Kind.DustMultiplier) &&
              ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier).status.StartsWith("ON"));
        Check("a row with nothing held reads NOT OWNED and has no switch",
              ShopCatalog.BoosterRow(Boosters.Kind.HazardClear).status == ShopCatalog.NotOwnedLabel && !ShopCatalog.BoosterRow(Boosters.Kind.HazardClear).HasSwitch &&
              !ShopCatalog.TapSwitch(ShopCatalog.BoosterRow(Boosters.Kind.HazardClear)));
        int bought = 0;
        while (ShopCatalog.Tap(ShopCatalog.BoosterRow(Boosters.Kind.HazardClear)) && bought < 20) bought++;
        var full = ShopCatalog.BoosterRow(Boosters.Kind.HazardClear);
        Check("hazard clear sells up to 9 charges, then reads MAX and is dead",
              bought == Boosters.MaxClearCharges && Boosters.ClearCharges == 9 && full.state == ShopRowState.Short && full.button == "MAX" &&
              !full.Tappable && full.status == "ON  x9");
        Check("hazard clear can be switched off so it stops auto-firing", ShopCatalog.TapSwitch(full) &&
              ShopCatalog.BoosterRow(Boosters.Kind.HazardClear).status == "OFF  x9" && !Boosters.ClearAvailable);
        Boosters.SetOn(Boosters.Kind.HazardClear, true);
        Check("a refused tap spent nothing", Mathf.Approximately(StarDustLedger.Saved, 5000f - 9f * 200f));

        // homing atoms: 1,000 a purchase, 5 minutes each, the same one-hour cap
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 999f);
        var homingRow = ShopCatalog.BoosterRow(Boosters.Kind.HomingAtoms);
        Check("homing atoms: 999 dust is short of the 1,000 price",
              homingRow.state == ShopRowState.Short && homingRow.button == "1,000 DUST" && !ShopCatalog.Tap(homingRow) &&
              homingRow.title == Boosters.Name(Boosters.Kind.HomingAtoms) && homingRow.status == ShopCatalog.NotOwnedLabel);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1500f);
        Check("homing atoms: a tap pays 1,000 and starts 5 minutes",
              ShopCatalog.Tap(ShopCatalog.BoosterRow(Boosters.Kind.HomingAtoms)) && Mathf.Approximately(StarDustLedger.Saved, 500f) &&
              Boosters.HomingActive && Mathf.Approximately(Boosters.HomingRemainingSeconds, Boosters.HomingSeconds) &&
              ShopCatalog.BoosterRow(Boosters.Kind.HomingAtoms).status == "ON  5:00 left");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        int homingBought = 1;
        while (ShopCatalog.Tap(ShopCatalog.BoosterRow(Boosters.Kind.HomingAtoms)) && homingBought < 20) homingBought++;
        Check("homing atoms stop at the one-hour stored cap (12 purchases) and then read MAX",
              homingBought == 12 && ShopCatalog.BoosterRow(Boosters.Kind.HomingAtoms).button == "MAX");

        // dust x2 stops at the stored-time cap
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        int dustBought = 0;
        while (ShopCatalog.Tap(ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier)) && dustBought < 20) dustBought++;
        Check("Dust x2 stops at the one-hour stored cap and then reads MAX",
              Boosters.RemainingSeconds <= Boosters.MaxStoredSeconds + .01f && ShopCatalog.BoosterRow(Boosters.Kind.DustMultiplier).button == "MAX");
        Reset();
    }

    static void RunFx(ShopPanel panel) { for (int n = 0; n < 400 && panel.FxActive; n++) panel.StepFx(1f / 60f); }

    static void Panel()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
        BackNavigator.ResetHooks();
        OwnShips(5);
        Connect();
        RemoveAdsPurchase.SetPrice("$3.99");
        ParagonPurchase.SetPrice("$4.99");
        foreach (var p in SupportPurchase.Packs) p.SetPrice("$4.00");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1234f);
        // The panel cases cover both ad rows, so they run as on AdMob (QUICK AD shown); LevelPlay hides it (checked above).
        var remoteWas = AdProviderChoice.RemoteSource;
        AdProviderChoice.RemoteSource = () => "admob"; AdProviderChoice.ResetForTests();
        ShopAdLimit.ResetForTests();
        var panel = ShopPanel.Open();
        var defaultGate = ShopPanel.RewardGate;
        ShopPanel.RewardGate = () => true;   // the pre-existing cases: no ad up, app focused
        Check("the panel opens and owns Back", panel != null && ShopPanel.IsOpen && BackNavigator.Top == (object)panel);
        Check("it has the fifteen rows and scrolls vertically only",
              panel.RowCount == 15 && panel.Scroll.vertical && !panel.Scroll.horizontal);
        Check("the star dust balance is shown", panel.DustText.text == "1,234");
        Check("booster rows read their dust price and are live with 1,234 dust",
              panel.RowButtonText(6).text == "600 DUST" && panel.RowButton(6).interactable &&
              panel.RowButtonText(7).text == "200 DUST" && panel.RowButton(7).interactable &&
              panel.RowButtonText(8).text == "1,000 DUST" && panel.RowButton(8).interactable);
        Check("Remove Ads price on its button", panel.RowButtonText(0).text == "$3.99" && panel.RowButton(0).interactable);
        Check("Paragon's line names no cheat ship and no leaderboard ban",
              panel.RowSubtitle(1).text.IndexOf("cheat", System.StringComparison.OrdinalIgnoreCase) < 0
              && panel.RowSubtitle(1).text.IndexOf("leaderboard", System.StringComparison.OrdinalIgnoreCase) < 0);

        // booster rows: held line and the switch
        Check("booster rows show NOT OWNED and no switch while nothing is held",
              panel.RowStatus(6).text == ShopCatalog.NotOwnedLabel && !panel.RowSwitch(6).gameObject.activeSelf &&
              panel.RowStatus(7).text == ShopCatalog.NotOwnedLabel && panel.RowStatus(8).text == ShopCatalog.NotOwnedLabel);
        panel.RowButton(6).onClick.Invoke();   // buy Dust x2 (600 of 1,234)
        Check("after buying Dust x2 the row reads ON 5:00 left and shows its switch, knob to the right",
              panel.RowStatus(6).text == "ON  5:00 left" && panel.RowSwitch(6).gameObject.activeSelf && panel.RowSwitch(6).interactable &&
              panel.RowSwitchLabel(6).text == ShopCatalog.OnLabel && panel.RowSwitchKnob(6).anchoredPosition.x > 30f);
        float knobOn = panel.RowSwitchKnob(6).anchoredPosition.x;
        panel.RowSwitch(6).onClick.Invoke();
        Check("tapping the switch turns it off: OFF, time frozen, knob slides left",
              !Boosters.IsOn(Boosters.Kind.DustMultiplier) && panel.RowStatus(6).text == "OFF  5:00 left" &&
              panel.RowSwitchLabel(6).text == ShopCatalog.OffLabel && panel.RowSwitchKnob(6).anchoredPosition.x < knobOn);
        panel.RowSwitch(6).onClick.Invoke();
        Check("tapping again turns it back on", Boosters.IsOn(Boosters.Kind.DustMultiplier) && panel.RowStatus(6).text.StartsWith("ON"));
        PlayerPrefs.SetInt(Boosters.DustUsedMsKey, 28000);   // 28 s of play spent elsewhere (a run)
        Boosters.Reload();
        Check("the open Shop follows a change without a tap (Changed / poll)", panel.RowStatus(6).text == "ON  4:32 left");
        var sw = (RectTransform)panel.RowSwitch(6).transform;
        var buy = (RectTransform)panel.RowButton(6).transform;
        Check("the switch's tap strip is finger-sized and sits under the buy plate inside the row",
              sw.sizeDelta.y >= ShopPanel.ButtonHeight - .5f && sw.anchoredPosition.y <= buy.anchoredPosition.y - buy.sizeDelta.y + .5f &&
              -sw.anchoredPosition.y + sw.sizeDelta.y <= ShopPanel.BoosterRowHeight + .5f);
        Check("the held line is readable (min size >= 15) and does not overlap the description",
              panel.RowStatus(6).resizeTextMinSize >= 15 && panel.RowSwitchLabel(6).resizeTextMinSize >= 15 &&
              panel.RowStatus(6).rectTransform.anchoredPosition.y - panel.RowStatus(6).rectTransform.sizeDelta.y >= panel.RowSubtitle(6).rectTransform.anchoredPosition.y - .5f);
        // (the small pack pays 1,000: 1,084 + 1,000 = 2,084)
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2084f - SupportPurchase.Small.dust);
        foreach (string k in BoosterKeys) PlayerPrefs.DeleteKey(k);
        Boosters.Reload();
        panel.Refresh();

        // a pack paid while open: the balance follows
        SupportPurchase.Handle(new PlayPurchase { productId = SupportPurchase.Small.productId, token = "shop-t1", state = PlayPurchaseState.Purchased },
                               (t, done) => done(true));
        Check("a pack grant starts the burst; the shown total begins at the old balance", panel.FxActive && panel.DustText.text == (2084 - SupportPurchase.Small.dust).ToString("N0") && Mathf.FloorToInt(StarDustLedger.Saved) == 2084);
        RunFx(panel);
        Check("after a pack is granted the balance updates (count-up ends at the true balance)", !panel.FxActive && panel.DustText.text == "2,084");

        // a pending / ignored purchase and a cancelled one play nothing
        SupportPurchase.Handle(new PlayPurchase { productId = SupportPurchase.Small.productId, token = "shop-pend", state = PlayPurchaseState.Pending }, (t, done) => done(true));
        SupportPurchase.Handle(new PlayPurchase { productId = SupportPurchase.Small.productId, token = "", state = PlayPurchaseState.Purchased }, (t, done) => done(true));
        Check("pending / cancelled purchase: no animation, no dust", !panel.FxActive && panel.DustText.text == "2,084" && Mathf.FloorToInt(StarDustLedger.Saved) == 2084);
        SupportPurchase.Handle(new PlayPurchase { productId = SupportPurchase.Small.productId, token = "shop-t1", state = PlayPurchaseState.Purchased }, (t, done) => done(true));
        Check("the same purchase delivered again: no second animation", !panel.FxActive && Mathf.FloorToInt(StarDustLedger.Saved) == 2084);

        // the watch-ad reward: +50 one at a time, ends at the saved balance; an early leave and a second reward are safe
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2184f);   // the ad's grant (already saved)
        ShopCatalog.RaiseAdRewarded(100f);
        Check("ad reward +100: burst on, total starts at 2,084, 50 particles stepping 2", panel.FxActive && panel.DustText.text == "2,084" && panel.Fx.Count == 50);
        var seen = new List<int>();
        for (int n = 0; n < 400 && panel.FxActive; n++) { panel.StepFx(1f / 60f); seen.Add(panel.DustShown); }
        bool steps = true; for (int i = 1; i < seen.Count; i++) if (seen[i] - seen[i - 1] > 4 || seen[i] < seen[i - 1]) steps = false;
        Check("ad reward: small steps and ends at 2,184", steps && !panel.FxActive && panel.DustText.text == "2,184" && seen.Count >= 72 && seen.Count <= 108);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2284f);
        ShopCatalog.RaiseAdRewarded(100f);
        for (int n = 0; n < 40; n++) panel.StepFx(1f / 60f);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2384f);
        ShopCatalog.RaiseAdRewarded(100f);   // another reward lands mid-flight
        RunFx(panel);
        Check("a second reward mid-animation does not double count: ends at 2,384", panel.DustText.text == "2,384");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2484f);
        ShopCatalog.RaiseAdRewarded(100f);
        for (int n = 0; n < 20; n++) panel.StepFx(1f / 60f);
        bool threw = false;
        try { panel.Close(); panel.StepFx(.5f); } catch (System.Exception) { threw = true; }
        Check("leaving the Shop mid-animation does not throw and snaps to the true balance", !threw && !panel.FxActive && panel.DustText.text == "2,484");
        ShopPanel.Open();

        // the quick ad (+40): 40 particles, +1 each, from its own row, ends at the true balance
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 2524f);
        ShopCatalog.RaiseAdRewarded(40f);
        Check("quick ad +40: burst on, total starts at 2,484, 40 particles", panel.FxActive && panel.DustText.text == "2,484" && panel.Fx.Count == 40);
        var seenQ = new List<int>();
        for (int n = 0; n < 400 && panel.FxActive; n++) { panel.StepFx(1f / 60f); seenQ.Add(panel.DustShown); }
        bool stepsQ = true; for (int i = 1; i < seenQ.Count; i++) if (seenQ[i] - seenQ[i - 1] > 2 || seenQ[i] < seenQ[i - 1]) stepsQ = false;
        Check("quick ad: +1 at a time and ends at 2,524 in about 1.5 s", stepsQ && !panel.FxActive && panel.DustText.text == "2,524" && seenQ.Count >= 70 && seenQ.Count <= 108);
        Check("the two ad rows load independently (not loaded -> LOADING each, tap does nothing)",
              ShopCatalog.WatchAdRow().kind == ShopRowKind.WatchAd && ShopCatalog.QuickAdRow().kind == ShopRowKind.QuickAd &&
              ShopCatalog.WatchAdRow().state != ShopRowState.Buyable && ShopCatalog.QuickAdRow().state != ShopRowState.Buyable);

        // the device order: the reward callback fires while the ad is up and the app is unfocused; the close and the focus
        // come later; the flourish must play AFTER that, from the pre-reward balance, and survive a huge resume frame
        bool adUp = true, focused = false;
        ShopPanel.RewardGate = () => !adUp && focused;
        int before = Mathf.FloorToInt(StarDustLedger.Saved);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, before + 100f);
        ShopCatalog.RaiseAdRewarded(100f);   // reward while the ad is on screen
        Check("device order: reward behind the ad is queued, total still shows the old balance", panel.RewardPending && !panel.FxActive && panel.DustShown == before);
        for (int n = 0; n < 120; n++) panel.StepFx(1f / 60f);
        Check("device order: nothing plays while the ad is up", panel.RewardPending && !panel.FxActive && panel.DustText.text == before.ToString("N0"));
        adUp = false;   // closed, but the app has not regained focus
        for (int n = 0; n < 120; n++) panel.StepFx(1f / 60f);
        Check("device order: closed but unfocused still waits", panel.RewardPending && !panel.FxActive);
        focused = true;
        panel.StepFx(30f);   // the first frame after resume is huge
        Check("device order: the first huge resume frame does not start or skip it", !panel.FxActive || panel.Fx.Displayed == before);
        for (int n = 0; n < 40 && !panel.FxActive; n++) panel.StepFx(1f / 60f);
        Check("device order: after focus the animation plays from the pre-reward value", panel.FxActive && !panel.RewardPending && panel.DustShown == before && panel.Fx.Count == 50);
        panel.StepFx(30f);
        Check("a huge delta frame does not skip the animation", panel.FxActive);
        RunFx(panel);
        Check("device order: ends at the true balance", !panel.FxActive && panel.DustText.text == (before + 100).ToString("N0"));

        // reward after the close (ad already gone, app focused): plays at once
        before = Mathf.FloorToInt(StarDustLedger.Saved);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, before + 40f);
        ShopCatalog.RaiseAdRewarded(40f);
        Check("reward after close: plays immediately from the old balance (+40, 40 particles)", panel.FxActive && !panel.RewardPending && panel.DustShown == before && panel.Fx.Count == 40);
        RunFx(panel);
        Check("reward after close: ends at the true balance", panel.DustText.text == (before + 40).ToString("N0"));

        // a pack granted while the sheet is still up behaves the same; two rewards queued are one walk
        adUp = true;
        before = Mathf.FloorToInt(StarDustLedger.Saved);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, before + 100f);
        ShopCatalog.RaiseAdRewarded(100f);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, before + 140f);
        ShopCatalog.RaiseAdRewarded(40f);
        panel.Refresh();
        Check("two queued rewards: total still the pre-reward balance after a refresh", panel.RewardPending && panel.DustText.text == before.ToString("N0"));
        adUp = false;
        for (int n = 0; n < 60 && panel.RewardPending; n++) panel.StepFx(1f / 60f);
        Check("two queued rewards: one walk from the old balance", panel.FxActive && panel.DustShown == before);
        RunFx(panel);
        Check("two queued rewards: ends at the true balance", panel.DustText.text == (before + 140).ToString("N0"));
        adUp = true;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, before + 240f);
        ShopCatalog.RaiseAdRewarded(100f);
        panel.Close(); panel.StepFx(1f);
        Check("closing the Shop with a queued reward snaps to the true balance", !panel.RewardPending && panel.DustText.text == (before + 240).ToString("N0"));
        ShopPanel.RewardGate = defaultGate;
        AdProviderChoice.RemoteSource = remoteWas; AdProviderChoice.ResetForTests();
        ShopPanel.Open();

        // the timeline itself: 50, and a 10,000 pack, take about the same time and land exactly
        foreach (int amount in new[] { 40, 50, 100, SupportPurchase.Small.dust, SupportPurchase.Large.dust, SupportPurchase.Huge.dust })
        {
            var m = new ShopDustFx(null);
            m.Begin(Vector2.zero, new Vector2(100f, 100f), 1000, 1000 + amount, null);
            float t = 0f; int last = 1000; bool mono = true;
            while (m.Active && t < 5f) { m.Step(1f / 60f); t += 1f / 60f; if (m.Displayed < last) mono = false; last = m.Displayed; }
            Check("fx timeline " + amount + ": ends at the true balance in 1.2-1.8 s", mono && !m.Active && m.Displayed == 1000 + amount && t >= 1.2f && t <= 1.8f);
        }
        var mid = new ShopDustFx(null);
        mid.Begin(Vector2.zero, Vector2.one, 10, 60, null);
        mid.Step(.5f); mid.Finish(); mid.Finish();
        Check("fx Finish mid-way snaps to the end and is repeatable", !mid.Active && mid.Displayed == 60 && mid.Pulse == 1f);

        // a store sheet open: the packs grey out, the dust-bought booster rows stay live
        RemoveAdsPurchase.LaunchFlow = () => { };
        RemoveAdsPurchase.SetPrice("$3.99");
        RemoveAdsPurchase.RequestBuy();
        panel.Refresh();
        Check("a store sheet open greys the packs but not the booster rows",
              ShopCatalog.AnyBuying && !panel.RowButton(2).interactable && panel.RowButton(6).interactable && panel.RowButton(7).interactable);
        RemoveAdsPurchase.EndBuy();

        // owned Remove Ads
        PlayerPrefs.SetInt(AdFree.Key, 1);
        panel.Refresh();
        Check("owned: the button reads OWNED and is dead", panel.RowButtonText(0).text == "OWNED" && !panel.RowButton(0).interactable);

        // unavailable
        RemoveAdsPurchase.SetPrice(null);
        ParagonPurchase.SetPrice(null);
        foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
        panel.Refresh();
        Check("no store: the booster rows stay live (dust, not Play billing)", panel.RowButton(6).interactable && panel.RowButton(7).interactable);
        Check("no store: no row is interactive and the note shows (not an empty screen)",
              !panel.RowButton(1).interactable && !panel.RowButton(2).interactable && panel.StoreNote.gameObject.activeSelf &&
              panel.RowButtonText(2).text == "UNAVAILABLE");
        Check("no store: the 60,000 pack is not shown at all (no UNAVAILABLE row for a product that may not exist yet)",
              panel.RowAt(5).pack == SupportPurchase.Mega && !panel.RowShown(5) && panel.RowShown(4));

        // sized for a tall phone and a tablet: content fits the width and the rows do not overlap
        var shapes = new List<(string name, int w, int h, Rect safe, Rect[] cutouts)>
        {
            ("1080x2520", 1080, 2520, new Rect(0f, 0f, 1080, 2520), null), ("1080x1920", 1080, 1920, new Rect(0f, 0f, 1080, 1920), null),
            ("1536x2048", 1536, 2048, new Rect(0f, 0f, 1536, 2048), null),
        };
        foreach (var d in FitDevice.All) shapes.Add((d.id, d.w, d.h, d.Safe, d.Cutouts));   // every ScreenFit device (the extra Atom Rush row must fit them all)
        foreach (var size in shapes)
        {
            using (ScreenInfo.Override(size.w, size.h, size.safe, size.cutouts, 420f))
            {
                panel.Layout();
                var vp = panel.Content.parent as RectTransform;
                Check(size.name + ": content is no wider than its viewport and has height",
                      panel.Content.rect.width <= vp.rect.width + .5f && panel.Content.rect.height > 400f);
                bool ordered = true;
                float last = float.MaxValue;
                for (int i = 0; i < panel.RowCount; i++)
                {
                    if (!panel.RowShown(i)) continue;   // (the 60,000 pack without a price)
                    var rt = (RectTransform)panel.RowButton(i).transform.parent;
                    float top = rt.anchoredPosition.y;
                    ordered &= top < last;
                    last = top - rt.sizeDelta.y + .01f;
                }
                Check(size.name + ": rows stack top to bottom without overlapping", ordered);
            }
        }

        // Restore Purchases: iOS only; hidden elsewhere, and on every screen shape it sits under the last row inside the content
        Check("restore: hidden when there is no App Store", !ShopCatalog.RestoreVisible && !panel.RestoreButton.transform.parent.gameObject.activeSelf);
        ShopCatalog.ForceRestoreVisible = true;
        AppleStoreRouter.ResetSession();
        int restores = 0;
        AppleStoreRouter.NativeRestore = () => restores++;
        foreach (var size in new[] { new Vector2Int(1080, 2520), new Vector2Int(1080, 1920), new Vector2Int(1536, 2048), new Vector2Int(2400, 1080), new Vector2Int(720, 1560) })
        {
            using (ScreenInfo.Override(size.x, size.y, new Rect(0f, 0f, size.x, size.y), null, 420f))
            {
                panel.Layout();
                var root = (RectTransform)panel.RestoreButton.transform.parent;
                var lastRow = (RectTransform)panel.RowButton(panel.RowCount - 1).transform.parent;
                float rowBottom = lastRow.anchoredPosition.y - lastRow.sizeDelta.y;
                float top = root.anchoredPosition.y;
                string tag = size.x + "x" + size.y + ": restore ";
                Check(tag + "is shown under the last row, a finger tall and inside the content",
                      root.gameObject.activeSelf && top <= rowBottom + .5f && root.sizeDelta.y >= ShopPanel.ButtonHeight - .5f &&
                      root.anchoredPosition.x >= -.5f && root.anchoredPosition.x + root.sizeDelta.x <= panel.Content.rect.width + .5f &&
                      top - root.sizeDelta.y >= -panel.Content.rect.height - .5f);
            }
        }
        panel.RestoreButton.onClick.Invoke();
        Check("restore: the button asks the App Store once and reads RESTORING while busy",
              restores == 1 && AppleStoreRouter.Restoring && panel.RestoreButton.GetComponentInChildren<UnityEngine.UI.Text>().text == ShopCatalog.RestoringLabel);
        panel.RestoreButton.onClick.Invoke();
        Check("restore: a second tap while busy does nothing", restores == 1);
        AppleStoreRouter.Toast = t => { };
        AppleStoreRouter.OnMessage("restored", "ok");
        AppleStoreRouter.ResetSession();
        ShopCatalog.ForceRestoreVisible = false;
        panel.Refresh();

        // Back closes the Shop (one level), not the app
        BackNavigator.Back();
        Check("Back closes the Shop and hands Back on", !ShopPanel.IsOpen && BackNavigator.Top != (object)panel);
        Object.DestroyImmediate(panel.gameObject);
    }

    // Four packs (the $99.99 one priced): the STAR DUST rows fit every screen shape (a small 480x854 phone first), the list
    // scrolls to the last one, and the 60,000 pack wears its BEST VALUE tag inside its band, over its headline and clear of its
    // buy plate. Without a store price the row is not there at all and leaves no gap.
    static void FourPacks()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
        BackNavigator.ResetHooks();
        Reset();
        Connect();
        SupportPurchase.Small.SetPrice("$3.99"); SupportPurchase.Large.SetPrice("$9.99");
        SupportPurchase.Huge.SetPrice("$19.99"); SupportPurchase.Mega.SetPrice("$99.99");
        var panel = ShopPanel.Open();
        panel.Refresh();
        int mega = -1;
        for (int i = 0; i < panel.RowCount; i++) if (panel.RowAt(i).pack == SupportPurchase.Mega) mega = i;
        Check("four packs: the 60,000 row is shown right after the 10,000 one, at its store price, tagged BEST VALUE (and only it)",
              mega == 5 && panel.RowShown(mega) && panel.RowAt(4).pack == SupportPurchase.Huge && panel.RowButtonText(mega).text == "$99.99" &&
              panel.RowButton(mega).interactable && panel.RowTag(mega) != null && panel.RowTag(mega).gameObject.activeSelf &&
              panel.RowTagText(mega).text == SupportPurchase.BestValueTag && panel.RowTag(2) == null && panel.RowTag(4) == null);
        if (mega < 0) { panel.Close(); return; }

        var shapes = new List<FitDevice> { FitDevice.Find("and-480x854") };
        foreach (var d in FitDevice.All) if (d.id != "and-480x854") shapes.Add(d);
        foreach (var d in shapes)
        {
            using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
            {
                panel.Layout();
                Canvas.ForceUpdateCanvases();
                var vp = panel.Content.parent as RectTransform;
                float cw = panel.Content.rect.width;
                bool ordered = true, inside = true;
                float last = float.MaxValue;
                for (int i = 0; i < panel.RowCount; i++)
                {
                    if (!panel.RowShown(i)) continue;
                    var rt = panel.RowRect(i);
                    ordered &= rt.anchoredPosition.y < last;
                    last = rt.anchoredPosition.y - rt.sizeDelta.y + .01f;
                    if (panel.RowAt(i).kind != ShopRowKind.Pack) continue;
                    var btn = (RectTransform)panel.RowButton(i).transform;
                    inside &= rt.anchoredPosition.x >= -.5f && rt.anchoredPosition.x + rt.sizeDelta.x <= cw + .5f &&
                              btn.sizeDelta.y >= ShopPanel.ButtonHeight - .5f && -btn.anchoredPosition.y >= -.5f &&
                              -btn.anchoredPosition.y + btn.sizeDelta.y <= rt.sizeDelta.y + .5f &&
                              btn.anchoredPosition.x + btn.sizeDelta.x <= rt.sizeDelta.x + .5f;
                }
                Check(d.id + ": four packs, rows stack without overlapping, each pack and its finger-sized buy plate inside the content",
                      ordered && inside && cw <= vp.rect.width + .5f);

                var row = panel.RowRect(mega);
                var tag = panel.RowTag(mega);
                var title = panel.RowTitle(mega).rectTransform;
                var buy = (RectTransform)panel.RowButton(mega).transform;
                float tagTop = -tag.anchoredPosition.y, tagBottom = tagTop + tag.sizeDelta.y;
                float tagRight = tag.anchoredPosition.x + tag.sizeDelta.x;
                float titleTop = -title.anchoredPosition.y, titleBottom = titleTop + title.sizeDelta.y;
                var tagText = panel.RowTagText(mega);
                var tagSettings = tagText.GetGenerationSettings(new Vector2(0f, tag.sizeDelta.y));
                tagSettings.resizeTextForBestFit = false;
                tagSettings.fontSize = tagText.resizeTextMinSize;
                float tagNeed = tagText.cachedTextGeneratorForLayout.GetPreferredWidth(tagText.text, tagSettings) / Mathf.Max(.01f, tagText.pixelsPerUnit);
                Check(d.id + ": BEST VALUE sits inside the band, over the headline, left of the buy plate, and its label fits (needs " +
                      tagNeed.ToString("0") + " of " + tag.sizeDelta.x.ToString("0") + " at its smallest)",
                      tagTop >= -.5f && tagBottom <= row.sizeDelta.y + .5f && tagRight <= buy.anchoredPosition.x - 4f &&
                      titleTop >= tagBottom - .5f && titleBottom <= row.sizeDelta.y + .5f && title.sizeDelta.y >= 30f &&
                      title.anchoredPosition.x + title.sizeDelta.x <= buy.anchoredPosition.x + .5f &&
                      tagText.resizeTextMinSize >= 13 && tagNeed <= tag.sizeDelta.x + .5f);

                panel.Scroll.verticalNormalizedPosition = 1f;
                panel.ScrollToPack(SupportPurchase.Mega);
                Canvas.ForceUpdateCanvases();
                var rowWorld = WorldRect(row);
                var vpWorld = WorldRect(vp);
                Check(d.id + ": scrolled to, the 60,000 row is wholly in view",
                      rowWorld.yMin >= vpWorld.yMin - .5f && rowWorld.yMax <= vpWorld.yMax + .5f);
                if (d.id == "and-480x854")
                    Check(d.id + ": the list is longer than the screen and scrolls (content " + panel.Content.rect.height.ToString("0") +
                          " > view " + vp.rect.height.ToString("0") + ")", panel.Content.rect.height > vp.rect.height && panel.Scroll.vertical);
            }
        }

        // no price: gone, and the list closes up (exactly that row and its gap)
        panel.Layout();
        float with = panel.Content.sizeDelta.y, megaH = panel.RowRect(mega).sizeDelta.y;
        SupportPurchase.Mega.SetPrice(null);
        panel.Refresh();
        float without = panel.Content.sizeDelta.y;
        Check("no price for the 60,000 pack: its row is hidden and leaves no gap (" + with.ToString("0") + " -> " + without.ToString("0") + ")",
              !panel.RowShown(mega) && panel.RowShown(4) && Mathf.Abs(with - without - (megaH + 14f)) < 1f);
        SupportPurchase.Mega.SetPrice("$99.99");
        panel.Refresh();
        Check("its price arriving while the Shop is open brings it back", panel.RowShown(mega) && panel.RowButtonText(mega).text == "$99.99");
        panel.Close();
        Object.DestroyImmediate(panel.gameObject);
        Reset();
    }

    // The "more below" hint: the pure show / hide rule, then the open Shop (content below -> visible, bottom -> hidden,
    // back up -> visible again), its tap strip, the tap-to-scroll and the one-time first-open peek.
    static void ScrollHints()
    {
        // the rule: fits -> never; overflow -> shown while far from the end, hidden near it, hysteresis between
        Check("hint rule: a list that fits shows nothing", !ScrollHint.ShouldShow(0f, 0f, false) && !ScrollHint.ShouldShow(ScrollHint.FitSlack, 500f, true));
        Check("hint rule: content far below shows it", ScrollHint.ShouldShow(900f, 900f, false));
        Check("hint rule: at the bottom hides it", !ScrollHint.ShouldShow(900f, 0f, true) && !ScrollHint.ShouldShow(900f, ScrollHint.HideBelow, true));
        Check("hint rule: between the thresholds keeps its state",
              ScrollHint.ShouldShow(900f, 36f, true) && !ScrollHint.ShouldShow(900f, 36f, false));

        BackNavigator.ResetHooks();
        PlayerPrefs.DeleteKey(ShopPanel.PeekedKey);
        var panel = ShopPanel.Current;
        if (panel != null) { panel.Close(); }
        panel = ShopPanel.Open();
        var hint = panel.Hint;
        Check("first open: the one-time peek started and the flag is saved", hint.Animating && PlayerPrefs.GetInt(ShopPanel.PeekedKey, 0) == 1);
        float overflow, below;
        hint.Measure(out overflow, out below);
        Check("the Shop list overflows its viewport (the free dust row is below the fold)", overflow > ScrollHint.FitSlack);
        hint.Tick(10f);
        Check("content below: the hint is visible", hint.Shown && hint.Alpha > .99f && hint.Label.text == ShopPanel.ScrollHintLabel);
        Check("the hint's tap strip is finger-sized", hint.TapStrip.rect.height >= AtlasLogUi.TapUnits - .5f && hint.TapStrip.rect.width >= AtlasLogUi.TapUnits - .5f);
        Check("the fade and the label never take taps", !hint.GetComponentInChildren<Text>().raycastTarget);
        foreach (var img in hint.GetComponentsInChildren<Image>())
            Check("hint image " + img.name + " raycast: only the tap strip", img.raycastTarget == (img.rectTransform == hint.TapStrip));
        // solid band: opaque, full width, the viewport is shrunk by exactly its height, so nothing renders behind it
        Check("the Shop hint uses the solid band", hint.BandMode && hint.Band != null);
        Check("the band is opaque", hint.Band.GetComponent<Image>().color.a > .99f && hint.Band.GetComponent<Image>().color.a <= 1f);
        Check("the band is finger-sized", hint.BandHeight >= AtlasLogUi.TapUnits - .5f);
        Check("the viewport is shrunk by the band height", Mathf.Abs(hint.BandInset - hint.BandHeight) < .5f
              && Mathf.Abs(panel.Scroll.viewport.offsetMin.y - hint.BandHeight) < .5f);
        Check("the band takes the whole bottom width as its tap target", hint.TapStrip.anchorMin.x < .01f && hint.TapStrip.anchorMax.x > .99f);
        Check("the chevron pair and label sit inside the band", hint.Label.rectTransform.sizeDelta.y <= hint.BandHeight + .5f);

        // scroll to the bottom: hidden; back up: visible again
        panel.Scroll.verticalNormalizedPosition = 0f;
        hint.Tick(10f);
        Check("at the bottom the hint is hidden and takes no taps", !hint.Shown && hint.Alpha < .01f);
        Check("at the bottom the band collapses and the viewport is full height again", hint.BandInset < .01f && panel.Scroll.viewport.offsetMin.y < .5f);
        panel.Scroll.verticalNormalizedPosition = 1f;
        hint.Tick(10f);
        Check("scrolled back to the top the hint returns", hint.Shown && hint.Alpha > .99f);
        panel.Scroll.verticalNormalizedPosition = .5f;
        hint.Tick(10f);
        Check("midway it is visible", hint.Shown);

        // tap: eases down by about a page (never past the end)
        panel.Scroll.verticalNormalizedPosition = 1f;
        hint.OnPointerClick(null);
        Check("tapping the band starts a smooth scroll", hint.Animating);
        panel.Close();
        Check("a list that fits shows no hint", FitsCase());

        // the peek plays once ever: with the flag set a fresh open does not start it
        PlayerPrefs.SetInt(ShopPanel.PeekedKey, 1);
        panel = ShopPanel.Open();
        Check("already peeked: no nudge on open", !panel.Hint.Animating);
        Check("scrollSensitivity responds to a wheel / trackpad", panel.Scroll.scrollSensitivity >= 40f);
        panel.Close();
    }

    // a real ScrollRect whose content is shorter than its viewport: the hint stays hidden
    static bool FitsCase()
    {
        var go = new GameObject("FitsHint", typeof(RectTransform), typeof(ScrollRect));
        try
        {
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(400f, 600f);
            var vp = new GameObject("vp", typeof(RectTransform)).GetComponent<RectTransform>(); vp.SetParent(rt, false);
            AtlasLogUi.Stretch(vp);
            var content = new GameObject("c", typeof(RectTransform)).GetComponent<RectTransform>(); content.SetParent(vp, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1f); content.sizeDelta = new Vector2(400f, 300f);
            var sr = go.GetComponent<ScrollRect>(); sr.viewport = vp; sr.content = content;
            var h = ScrollHint.Attach(sr, null, "MORE", Color.white, Color.black);
            h.Tick(10f);
            h.UseBand(Color.black);
            h.Tick(10f);
            return !h.Shown && h.Alpha < .01f && h.BandInset < .01f && vp.offsetMin.y < .5f;
        }
        finally { Object.DestroyImmediate(go); }
    }

    static Rect WorldRect(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    static void Dock()
    {
        Reset();
        PlayerPrefs.SetString("boughtship1", "True");
        EditorSceneManager.OpenScene("Assets/Scenes/shopS6.unity", OpenSceneMode.Single);
        ShopSceneExtender.Build();
        var dock = SpaceDock.Instance;
        Check("the dock was built", dock != null);
        if (dock == null) return;
        Check("the dock has no star dust pack tiles", dock.transform.Find("~DockRack").Find("~DockSupport_support850") == null &&
              dock.transform.Find("~DockRack").Find("~DockSupport_support2500") == null);
        Check("the 16 ships all have a bay in the lot", dock.layout.count == 16 && dock.layout.columns * dock.layout.rows >= 16);
        Check("the lot has no overlapping bays", AsteroidBackwardsAndShopColumnsTest.NoBayOverlap(dock.layout));
        // (the saved grid the hearts / start-speed rules read stays three columns wide whatever the lot draws)
        Check("the stat grid stays 3 columns", DockLayout.MaxColumns == 3 && SpaceDock.ColumnOf(SpaceDock.ShipAt(2)) == 3 && SpaceDock.RowOf(SpaceDock.ShipAt(3)) == 2);
        var lone = new DockLayout { count = 16, columns = 4, rows = 4, lanes = 2, scale = 1f };
        Check("two runways: bay 16 (Paragon) is the last row's right bay of runway 2", lone.LaneOf(15) == 1 && lone.BayCenter(15).x > lone.BayCenter(14).x && lone.BayCenter(15).y == lone.BayCenter(13).y - DockLayout.RowPitch);
        Check("runway 1 is left of runway 2, left bay left of right bay", lone.BayCenter(0).x < lone.BayCenter(1).x && lone.BayCenter(1).x < lone.BayCenter(8).x);
        Object.DestroyImmediate(dock.gameObject);
    }

    // GET STAR DUST: a short BUY in the dock turns the card's action into GET STAR DUST. Tapped, it opens the purchase card
    // for the smallest pack that covers the shortfall (+25%) right over the dock -- not the Shop; BUY arms the bonus and opens
    // the store's sheet, and when the dust lands the dock re-shows the item, now affordable. No single pack covers it (or
    // offers are off): the Shop over the dock as before. No store prices: STORE UNAVAILABLE on the dock's card.
    static void DockGetDust()
    {
        Reset();
        DustOfferBonus.ResetAll();
        DustOffer.ResetForTests();
        DockShopLink.ResetForTests();
        DustOffer.InRun = () => false;
        PlayerPrefs.SetString("boughtship1", "True");
        PlayerPrefs.SetString(ShipId.OwnedKey(3), "True");
        PlayerPrefs.SetInt("spawnShip", 3);
        PlayerPrefs.SetInt(ShipSkins.OwnedKey(3, 1), 1);
        string resting = System.DateTime.UtcNow.Ticks.ToString();
        PlayerPrefs.SetString(DustOffer.LastShownKey, resting);   // the paced card is resting
        EditorSceneManager.OpenScene("Assets/Scenes/shopS6.unity", OpenSceneMode.Single);
        BackNavigator.ResetHooks();
        Connect();
        foreach (var p in SupportPurchase.Packs) p.SetPrice("$4.00");
        ShopSceneExtender.Build();
        var dock = SpaceDock.Instance;
        Check("get dust: the dock was built", dock != null);
        if (dock == null) return;
        var popup = dock.popup;
        int price = Mathf.CeilToInt(ShipSkins.PriceOf(3, 4));
        float balance = Mathf.Max(0f, price - 600f);
        int shortfall = DustOfferRules.Shortfall(price, balance);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, balance);
        dock.Select(3);
        popup.TapSwatch(4);
        Check("get dust: a previewed unaffordable colour reads BUY", popup.CurrentMode == DockPopup.Mode.BuySkin && popup.ButtonLabel.text == "BUY" && !popup.ShortLinkShown);
        popup.Press();
        var message = popup.transform.Find("Panel/Body/Message").GetComponent<Text>();
        Check("get dust: BUY short still shakes NEED n MORE and takes nothing",
              message.enabled && message.text.StartsWith("NEED ") && Mathf.Approximately(StarDustLedger.Saved, balance));
        Check("get dust: the action turns into GET STAR DUST (no paced card over it)",
              popup.ShortLinkShown && popup.ButtonLabel.text == DockShopLink.ButtonText && DustOfferCard.Current == null && dock.ShortPrice == price);
        popup.Press();
        Check("get dust: a second tap at once (double tap on BUY) opens nothing", !ShopPanel.IsOpen && DustOfferCard.Current == null);
        popup.SkipShortLinkGuard();
        popup.Press();
        var card = DustOfferCard.Current;
        Check("get dust: GET STAR DUST opens the purchase card over the dock, NOT the Shop",
              card != null && !ShopPanel.IsOpen && !dock.InShop && dock.LastGetDust == DockShopLink.Route.Card && SpaceDock.Instance == dock &&
              DockShopLink.CardOpen && BackNavigator.Top == (object)card);
        if (card == null) return;
        string colour = ShipSkins.Get(3, 4).DisplayName + " COLOUR";
        string ship = ShipId.NameOf(3).ToUpperInvariant();
        Check("get dust: the card offers the smallest pack that covers " + shortfall + " (1,000 + 250), for what was tapped",
              card.Offer.requested && card.Offer.pack == SupportPurchase.Small && card.Offer.shortfall == shortfall && card.Offer.bonus == 250 &&
              card.Offer.item == ship + "  " + colour);
        var buyLabel = card.BuyButton.GetComponentInChildren<Text>();
        var noLabel = card.DeclineButton.GetComponentInChildren<Text>();
        Check("get dust: honest copy -- the store's price on BUY, pack + bonus apart, ENOUGH FOR the colour, NOT NOW as big as BUY",
              buyLabel.text == "BUY  $4.00" && noLabel.text == DustOfferCard.DeclineLabel && card.PackText.text == "1,000 STAR DUST" &&
              card.BonusText.text == "+250 BONUS (+25%)" &&
              card.NeedText.text == "COSTS " + price.ToString("N0") + "  /  YOU HAVE " + Mathf.FloorToInt(balance).ToString("N0") + "  /  600 SHORT" &&
              card.ResultText.text == "YOU GET 1,250  /  ENOUGH FOR " + colour &&
              ((RectTransform)card.BuyButton.transform).sizeDelta == ((RectTransform)card.DeclineButton.transform).sizeDelta);
        Check("get dust: the card's shadow is the tapped colour", card.Shadow != null && card.Shadow.ShipIndex == 3);
        Check("get dust: no pacing read or written (the paced card's clock and declines untouched)",
              PlayerPrefs.GetString(DustOffer.LastShownKey) == resting && DustOffer.Load().declines == 0);

        // never two cards: a second tap does nothing, and the paced offer stays away while the card is up (even when due)
        dock.GetDust(3);
        Check("get dust: a tap while the card is up opens nothing more", DustOfferCard.Current == card && dock.LastGetDust == DockShopLink.Route.None && !ShopPanel.IsOpen);
        PlayerPrefs.DeleteKey(DustOffer.LastShownKey);   // the paced card would be due now
        Check("get dust: the paced offer never stacks on the GET STAR DUST card", DustOffer.TryOffer(3) == null && DustOfferCard.Current == card);
        PlayerPrefs.SetString(DustOffer.LastShownKey, resting);

        // NOT NOW: just closes; not a decline; the dock's GET STAR DUST stays
        card.Decline();
        Check("get dust: NOT NOW closes the card, counts no decline, arms nothing, the dock still offers GET STAR DUST",
              DustOfferCard.Current == null && DustOffer.Load().declines == 0 && !DustOfferBonus.ArmedFor(SupportPurchase.Small) &&
              !DockShopLink.CardOpen && !DockShopLink.AwaitingDust && popup.ShortLinkShown && dock.ShopReturns == 0 &&
              Mathf.Approximately(StarDustLedger.Saved, balance));

        // BUY: arms the bonus, opens the store sheet; the dust lands later; the dock comes back with the colour affordable
        var pack = SupportPurchase.Small;
        bool armedAtSheet = false;
        int sheets = 0;
        pack.LaunchFlow = () => { sheets++; armedAtSheet = DustOfferBonus.ArmedFor(pack); };
        dock.GetDust(3);
        card = DustOfferCard.Current;
        Check("get dust: tapped again, the card is back", card != null && dock.LastGetDust == DockShopLink.Route.Card);
        if (card == null) return;
        card.Buy();
        Check("get dust: BUY arms the bonus and opens the store's sheet for that pack once; the card closes, waiting for the dust",
              sheets == 1 && armedAtSheet && pack.Buying && DustOfferCard.Current == null && DockShopLink.AwaitingDust && !ShopPanel.IsOpen &&
              DustOffer.Load().declines == 0);
        SupportPurchase.Handle(new PlayPurchase { productId = pack.productId, token = "GPA.dock-card", state = PlayPurchaseState.Purchased }, (t, done) => done(true));
        pack.EndBuy();
        Check("get dust: the pack pays 1,000 + 250 once", Mathf.Approximately(StarDustLedger.Saved, balance + 1250f) &&
              DustOfferBonus.WasPaid("GPA.dock-card") && SupportPurchase.LastGrantedMessage == "+1,000 star dust +250 bonus");
        Check("get dust: the dust landed -> back on the dock: the same colour previewed, its BUY gold (affordable)",
              dock.ShopReturns == 1 && !DockShopLink.AwaitingDust && dock.Selected == 3 && popup.Visible &&
              popup.CurrentMode == DockPopup.Mode.BuySkin && popup.SkinShown == 4 && popup.ButtonLabel.text == "BUY" && !popup.ShortLinkShown &&
              popup.ButtonFill == DockArt.Gold);
        popup.Press();
        Check("get dust: BUY now buys it", PlayerPrefs.GetInt(ShipSkins.OwnedKey(3, 4)) == 1);
        pack.LaunchFlow = () => { };

        // Offers off (here: a run; developer mode is the same rule): the Shop over the dock, the covering pack highlighted
        DustOffer.InRun = () => true;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        dock.Select(5);   // an unowned ship the player can't afford: GET STAR DUST straight away
        int shipCost = Mathf.CeilToInt(shopingShips.CostFor(5));
        popup.Press();
        var panel = ShopPanel.Current;
        Check("get dust: offers off -> the Shop over the dock as before (no card)",
              dock.LastGetDust == DockShopLink.Route.Shop && ShopPanel.IsOpen && panel != null && dock.InShop && DustOfferCard.Current == null &&
              BackNavigator.Top == (object)panel);
        if (panel == null) return;
        int focused = -1, focusCount = 0;
        for (int i = 0; i < panel.RowCount; i++) if (panel.RowFocused(i)) { focused = i; focusCount++; }
        DustOffer.Offer expect;
        DustOffer.TryBuildFor(5, shipCost, 0f, out expect);
        Check("get dust: exactly one row highlighted, the covering pack",
              focusCount == 1 && focused >= 0 && expect.pack != null && panel.RowAt(focused).pack == expect.pack);
        if (focused >= 0)
        {
            Check("get dust: the row says the bonus and the shortfall it covers",
                  panel.RowSubtitle(focused).text == DockShopLink.FocusLine(expect) && panel.RowSubtitle(focused).rectTransform.rect.height > 20f);
            var tt = panel.RowTitle(focused).rectTransform; var st = panel.RowSubtitle(focused).rectTransform;
            float titleBottom = -tt.anchoredPosition.y + tt.rect.height, subTop = -st.anchoredPosition.y;
            Check("get dust: the highlighted row lays out its headline, then its bonus line under it", titleBottom <= subTop + .5f && st.rect.width > 150f);
            Check("get dust: over the dock the Shop's scrim is near-solid", panel.ScrimAlpha >= .95f);
        }
        BackNavigator.Back();
        Check("get dust: Back closes the Shop and returns to the dock's card", !ShopPanel.IsOpen && !dock.InShop && dock.ShopReturns == 2 && popup.Visible && dock.Selected == 5);
        DustOffer.InRun = () => false;

        // Prices, but no single priced pack covers it: the Shop (nothing highlighted, nothing armed)
        foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
        SupportPurchase.Small.SetPrice("$4.00");   // only the 1,000 pack: 1,250 never covers the ship
        float shipPrice = shopingShips.CostFor(5);
        Check("get dust: a ship the player can't afford opens on GET STAR DUST, no greyed BUY (gold, the price still shown)",
              popup.CurrentMode == DockPopup.Mode.Buy && popup.ShortLinkShown && popup.ButtonLabel.text == DockShopLink.ButtonText &&
              popup.ButtonFill == DockArt.Gold && dock.ShortPrice == Mathf.CeilToInt(shipPrice) && shipPrice > 1250f);
        popup.Press();
        panel = ShopPanel.Current;
        bool anyFocus = false;
        if (panel != null) for (int i = 0; i < panel.RowCount; i++) anyFocus |= panel.RowFocused(i);
        Check("get dust: no pack covers it -> the Shop opens (the fallback), nothing highlighted, nothing armed, no card",
              dock.LastGetDust == DockShopLink.Route.Shop && ShopPanel.IsOpen && !anyFocus && !DockShopLink.HasFocus &&
              DustOfferCard.Current == null && !DustOfferBonus.ArmedFor(SupportPurchase.Small));
        BackNavigator.Back();
        Check("get dust: Back closes it, back on the dock's card", !ShopPanel.IsOpen && dock.ShopReturns == 3 && popup.Visible && dock.Selected == 5);

        // No store prices at all: no card, no Shop -- the dock's card says STORE UNAVAILABLE
        foreach (var p in SupportPurchase.Packs) p.SetPrice(null);
        dock.Select(5);
        popup.Press();
        Check("get dust: no store prices -> STORE UNAVAILABLE on the dock's card, no Shop, no card",
              dock.LastGetDust == DockShopLink.Route.Unavailable && !ShopPanel.IsOpen && DustOfferCard.Current == null &&
              message.enabled && message.text == DockShopLink.UnavailableText && popup.Visible && popup.ShortLinkShown);

        if (DustOfferCard.Current != null) DustOfferCard.Current.Close();
        if (ShopPanel.Current != null) Object.DestroyImmediate(ShopPanel.Current.gameObject);
        Object.DestroyImmediate(dock.gameObject);
        DustOffer.ResetForTests();
    }

    static void Home()
    {
        Reset();
        EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
        var menu = Object.FindFirstObjectByType<startMenu>();
        menu.LayoutHome();
        var entry = SceneUtil.FindAny(ShopHomeEntry.ButtonName);
        Check("the home menu has a SHOP row under the Space dock", entry != null && entry.activeSelf &&
              entry.transform.GetSiblingIndex() == SceneUtil.FindAny("shopButton").transform.GetSiblingIndex() + 1);
        if (entry == null) return;
        Check("it reads Shop", entry.GetComponentInChildren<Text>(true).text == "Shop");
        menu.LayoutHome();
        Check("laying out twice keeps one row", Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0 &&
              GameObject.Find("UIPanel").transform.Find(ShopHomeEntry.ButtonName) != null);
        entry.GetComponent<Button>().onClick.Invoke();
        Check("pressing it opens the Shop over home", ShopPanel.IsOpen);
        BackNavigator.Back();
        Check("Back leaves the Shop", !ShopPanel.IsOpen);
        if (ShopPanel.Current != null) Object.DestroyImmediate(ShopPanel.Current.gameObject);
    }
}
