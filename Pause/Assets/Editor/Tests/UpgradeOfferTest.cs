using System.Collections.Generic;
using UnityEngine;
using R = UpgradeOfferRules;

// The death-screen upgrade offer: UpgradeOfferRules' decision logic (when it is
// due, what is offered, the 2/4/8 backoff, the cap of three declines), the
// store that reads the real ship/skin state, and the setting.
public static class UpgradeOfferTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[OFFER] PASS  " : "[OFFER] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using (new TestHarness.Sandbox())
        {
            Rules();
            Backoff();
            Store();
            HeartsText();
            Card();
            ShortOffer();
            ShadowAndReveal();
            FirstDeathHeartRules();
            FirstDeathHeartStore();
            FirstDeathHeartCard();
        }
        Debug.Log("[OFFER] failures: " + fails);
        return fails;
    }

    static R.Candidate Skin(int ship, int skin, float price)
    {
        return new R.Candidate { shipId = ship, skin = skin, price = price, title = "S" + ship };
    }

    static R.State Streak(int streak, int declined = 0)
    {
        return new R.State { streak = streak, declined = declined, lastRunDied = true };
    }

    static void Rules()
    {
        var none = default(R.Candidate);
        R.Candidate c;

        // eligibility: the 2nd death in a row
        Check("one death is not enough", !R.Due(Streak(1)));
        Check("the 2nd death in a row is due", R.Due(Streak(2)));

        // what is offered: only the flown ship's next upgrade, only if affordable
        var sel = Skin(3, 1, 50f);
        Check("the selected ship's upgrade is offered when affordable",
              R.ShouldOffer(true, Streak(2), 500f, sel, out c) && c.shipId == 3 && c.skin == 1);
        Check("exact balance is affordable", R.ShouldOffer(true, Streak(2), 50f, sel, out c) && c.price == 50f);
        Check("too dear: no offer, never another ship's upgrade", !R.ShouldOffer(true, Streak(2), 40f, sel, out c));
        Check("nothing left to upgrade: no offer", !R.ShouldOffer(true, Streak(2), 99999f, none, out c));

        // the setting
        Check("setting off: never offered", !R.ShouldOffer(false, Streak(2), 99999f, Skin(3, 1, 50f), out c));
        Check("not due: not offered", !R.ShouldOffer(true, Streak(1), 99999f, Skin(3, 1, 50f), out c));
    }

    static void HeartsText()
    {
        int viper = ShipId.FromKey("VoltViper");
        var first = Skin(viper, 1, 50f);
        int gain = SkinHearts.GainIfBought(viper, 1);
        Check("offer card: a colour that adds a heart says so (" + UpgradeOfferCard.HeartsLine(first) + ")",
              gain > 0 && UpgradeOfferCard.HeartsLine(first) == "+" + gain + " " + SkinHearts.HeartsWord(gain));
        Check("offer card: no candidate shows no hearts line", UpgradeOfferCard.HeartsLine(default(R.Candidate)) == "");
        Check("offer card: the stock colour adds nothing", UpgradeOfferCard.HeartsLine(Skin(viper, ShipSkins.Stock, 50f)) == "");
    }

    static void Backoff()
    {
        Check("thresholds are 2, 4, 8 then spent",
              R.ThresholdFor(0) == 2 && R.ThresholdFor(1) == 4 && R.ThresholdFor(2) == 8 && R.ThresholdFor(3) == -1);

        // play the sequence: die, decline whenever offered
        var s = default(R.State);
        var offeredAt = new List<int>();
        for (int death = 1; death <= 30; death++)
        {
            s = R.OnRunStart(s);
            s = R.OnDeath(s);
            if (R.Due(s)) { offeredAt.Add(death); s = R.OnDeclined(s); }
        }
        Check("offers come at deaths 2, 4, 8 and then stop",
              offeredAt.Count == 3 && offeredAt[0] == 2 && offeredAt[1] == 4 && offeredAt[2] == 8);

        // a run that is not a death breaks the streak but keeps the declines
        s = default(R.State);
        s = R.OnDeath(R.OnRunStart(s));
        s = R.OnDeath(R.OnRunStart(s));
        Check("due at 2", R.Due(s));
        s = R.OnDeclined(s);
        s = R.OnRunStart(R.OnRunStart(s));   // the run after a death keeps it, the next (no death between) breaks it
        Check("a non-death run resets the streak", s.streak == 0);
        Check("a non-death run keeps the declines", s.declined == 1);
        s = R.OnDeath(R.OnRunStart(s));
        s = R.OnDeath(R.OnRunStart(s));
        Check("after one decline 2 deaths are not enough", !R.Due(s));

        // a run that follows a death keeps the streak
        s = R.OnDeath(R.OnRunStart(default(R.State)));
        s = R.OnRunStart(s);
        Check("the run after a death keeps the streak", s.streak == 1);

        // buying resets the cycle
        s = new R.State { streak = 9, declined = 3, lastRunDied = true };
        Check("spent cycle is never due", !R.Due(s));
        s = R.OnBought(s);
        Check("a buy resets streak and declines", s.streak == 0 && s.declined == 0);
        s = R.OnDeath(R.OnRunStart(R.OnDeath(R.OnRunStart(s))));
        Check("offers resume after a buy", R.Due(s));

        var big = new R.State { streak = R.StreakCap, lastRunDied = true };
        Check("the streak is capped", R.OnDeath(big).streak == R.StreakCap);
    }

    // The card itself: Android Back is NO THANKS (a Back layer, like the ship
    // offer card). It used to have no layer, so Back fell through to the scene
    // root: home screen, no results panel, no decline recorded.
    static void Card()
    {
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        R.Candidate c;
        if (!UpgradeOfferStore.TryGetOffer(out c)) { Check("an offer to draw", false); return; }
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("~UpgradeOfferTestCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var loadScene = BackNavigator.LoadScene;
        string loaded = null;
        BackNavigator.LoadScene = s => loaded = s;   // the scene root would load the home screen
        try
        {
            int layers = BackNavigator.LayerCount;
            int declined = PlayerPrefs.GetInt(UpgradeOfferStore.DeclinedKey);
            int doneCount = 0; bool doneBought = true;
            var card = UpgradeOfferCard.Show(canvasGo.transform, font, c, 100000f, b => { doneCount++; doneBought = b; });
            Check("the card is a Back layer (like the ship offer)", BackNavigator.IsRegistered(card) && BackNavigator.LayerCount == layers + 1);
            BackNavigator.Back();
            Check("Back declines: the results follow, the decline is recorded, no scene change",
                  doneCount == 1 && !doneBought && card == null &&
                  PlayerPrefs.GetInt(UpgradeOfferStore.DeclinedKey) == declined + 1 && loaded == null);
            Check("and its layer is gone", BackNavigator.LayerCount == layers);

            // NO THANKS still closes, and takes the layer with it
            doneCount = 0;
            card = UpgradeOfferCard.Show(canvasGo.transform, font, c, 100000f, b => { doneCount++; doneBought = b; });
            card.DeclineButton.onClick.Invoke();
            Check("NO THANKS closes and unregisters", doneCount == 1 && !doneBought && card == null && BackNavigator.LayerCount == layers);
        }
        finally
        {
            BackNavigator.LoadScene = loadScene;
            Object.DestroyImmediate(canvasGo);
        }
    }

    // Can't afford the next upgrade: the SHORT card (no buy, no IAP, the dock note), same pacing; affordable unchanged.
    static void ShortOffer()
    {
        R.Candidate c; bool affordable;
        var sel = Skin(3, 1, 3200f);
        Check("short: too dear is shown as the SHORT kind",
              R.ShouldOfferAny(true, Streak(2), 2600f, sel, out c, out affordable) && !affordable && c.price == 3200f);
        Check("short: affordable is the BUY kind, unchanged",
              R.ShouldOfferAny(true, Streak(2), 3200f, sel, out c, out affordable) && affordable
              && R.ShouldOffer(true, Streak(2), 3200f, sel, out c));
        Check("short: the affordable-only decision is unchanged (still no offer when too dear)", !R.ShouldOffer(true, Streak(2), 2600f, sel, out c));
        Check("short: setting off -> never", !R.ShouldOfferAny(false, Streak(2), 0f, sel, out c, out affordable));
        Check("short: not due -> never (same 2/4/8 backoff)", !R.ShouldOfferAny(true, Streak(1), 0f, sel, out c, out affordable)
              && !R.ShouldOfferAny(true, Streak(3, 1), 0f, sel, out c, out affordable)
              && R.ShouldOfferAny(true, Streak(4, 1), 0f, sel, out c, out affordable));
        Check("short: three declines -> never", !R.ShouldOfferAny(true, Streak(100, 3), 0f, sel, out c, out affordable));
        Check("short: nothing left -> nothing", !R.ShouldOfferAny(true, Streak(2), 0f, default(R.Candidate), out c, out affordable));
        var step = new R.Candidate { shipId = 3, skin = 0, price = 5000f, title = "S3", detail = "NEXT UPGRADE" };
        Check("a colourless step (limit break): SHORT when too dear, never a BUY card when affordable",
              R.ShouldOfferAny(true, Streak(2), 100f, step, out c, out affordable) && !affordable
              && !R.ShouldOfferAny(true, Streak(2), 99999f, step, out c, out affordable));

        // the store: the flown ship's next colour too dear
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        ShipId.Equip(1);
        float price = ShipSkins.PriceOf(1, 1);
        float shortBalance = Mathf.Max(0f, price - 600f);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, shortBalance);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        Check("store: one death, nothing (pacing)", !UpgradeOfferStore.TryGetOffer(out c, out affordable));
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        Check("store: 2nd death in a row, too dear -> the SHORT offer of the flown ship's next colour",
              UpgradeOfferStore.TryGetOffer(out c, out affordable) && !affordable && c.shipId == 1 && c.skin == 1 && c.price == price);
        R.Candidate legacy;
        Check("store: the affordable-only call still says no", !UpgradeOfferStore.TryGetOffer(out legacy));
        UpgradeOfferStore.Enabled = false;
        Check("store: Options switch off -> no SHORT card either", !UpgradeOfferStore.TryGetOffer(out legacy, out affordable));
        UpgradeOfferStore.Enabled = true;

        // the seam: past the last colour, a limit-break step (DustOffer.NextUpgradePrice) is shown SHORT
        for (int n = 1; n < ShipSkins.CountFor(1); n++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(1, n), 1);
        var wired = DustOffer.NextUpgradePrice;
        DustOffer.NextUpgradePrice = id => id == 1 ? 9000 : (int?)null;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100f);
        R.Candidate lb;
        Check("seam: a limit-break step past the last colour is shown SHORT",
              UpgradeOfferStore.TryGetOffer(out lb, out affordable) && !affordable && lb.skin == 0 && lb.price == 9000f && lb.detail == "NEXT UPGRADE");
        Check("seam: the card's buy path refuses a colourless step", !UpgradeOfferStore.Buy(lb));
        DustOffer.NextUpgradePrice = id => null;
        Check("seam: nothing past the last colour -> no upgrade card (the ship offer may follow)",
              !UpgradeOfferStore.TryGetOffer(out lb, out affordable));
        DustOffer.NextUpgradePrice = wired;
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(1, n));

        // the SHORT card: no buy button, the numbers, the dock note; CONTINUE = a decline; no IAP
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, shortBalance);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("~UpgradeOfferShortCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            int declined = PlayerPrefs.GetInt(UpgradeOfferStore.DeclinedKey);
            int doneCount = 0; bool doneBought = true;
            float dustBefore = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
            var card = UpgradeOfferCard.Show(canvasGo.transform, font, c, dustBefore, b => { doneCount++; doneBought = b; });
            var texts = card.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            var buttons = card.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            bool anyBuyLabel = false, anyMoney = false;
            foreach (var t in texts)
            {
                if (t.text.Contains("BUY") && t.text != UpgradeOfferCard.DockNote) anyBuyLabel = true;
                if (t.text.Contains("$") || t.text.Contains("STARDUST PACK")) anyMoney = true;
            }
            Check("SHORT card: no BUY button, one CONTINUE, ready for the results flow",
                  card.IsShort && card.BuyButton == null && buttons.Length == 1 && card.DeclineButton != null
                  && card.DeclineButton.GetComponentInChildren<UnityEngine.UI.Text>().text == UpgradeOfferCard.ContinueLabel
                  && card.Ready && !anyBuyLabel && !anyMoney);
            Check("SHORT card: price, balance and shortfall, and the Space Dock note",
                  card.BalanceText.text == UpgradeOfferCard.ShortLine(dustBefore, price)
                  && card.BalanceText.text.EndsWith(DustOfferRules.Shortfall(price, dustBefore).ToString("N0") + " SHORT")
                  && UpgradeOfferCard.ShortLine(2600f, 3200f) == "YOU HAVE " + 2600.ToString("N0") + "  /  600 SHORT" && card.NoteText.text == "BUY IT IN THE SPACE DOCK"
                  && System.Array.Exists(texts, t => t.text == UpgradeOfferCard.PriceLine(price)));
            Check("SHORT card: no dust-pack offer or store sheet opened from it",
                  DustOfferCard.Current == null && SupportPurchase.Buying == null && !DustOfferBonus.ArmedFor(SupportPurchase.Small));
            typeof(UpgradeOfferCard).GetMethod("Buy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(card, null);   // even a stray call sells nothing
            Check("SHORT card: Buy is inert", doneCount == 0 && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), dustBefore)
                  && !ShipSkins.IsOwned(1, 1));
            card.DeclineButton.onClick.Invoke();
            Check("SHORT card: CONTINUE goes on to the results and counts as a decline (pacing)",
                  doneCount == 1 && !doneBought && PlayerPrefs.GetInt(UpgradeOfferStore.DeclinedKey) == declined + 1
                  && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), dustBefore));
            UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
            Check("SHORT card: after the decline the next one waits for a longer streak", !UpgradeOfferStore.TryGetOffer(out c, out affordable));

            // affordable: unchanged BUY / NO THANKS card
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
            var buyCard = UpgradeOfferCard.Show(canvasGo.transform, font, Skin(1, 1, price), 100000f, b => { });
            Check("affordable card unchanged: BUY + NO THANKS, not SHORT",
                  !buyCard.IsShort && buyCard.BuyButton != null && buyCard.DeclineButton != null && buyCard.Ready
                  && buyCard.BalanceText.text == UpgradeOfferCard.BalanceLine(100000f, price));
            Object.DestroyImmediate(buyCard.gameObject);
        }
        finally
        {
            Object.DestroyImmediate(canvasGo);
            ClearShips();
        }
    }

    // Every kind shows the upgrade's SHADOW in a berth (the colour's hull, inked); BUY reveals it (ShipOfferCard's reveal).
    static void ShadowAndReveal()
    {
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        ShipId.Equip(1);
        float price = ShipSkins.PriceOf(1, 1);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("~UpgradeOfferShadowCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var wiredBadge = DustOffer.NextUpgradeBadge;
        try
        {
            // SHORT kind
            var shortCard = UpgradeOfferCard.Show(canvasGo.transform, font, Skin(1, 1, price), Mathf.Max(0f, price - 1f), b => { });
            Check("SHORT card: the upgrade's shadow in a berth (colour 1's hull, fully inked, no badge)",
                  shortCard.IsShort && shortCard.Shadow != null && shortCard.Shadow.Berth != null && shortCard.Shadow.Berth.sprite != null
                  && shortCard.Shadow.Hull != null && shortCard.Shadow.Hull.sprite != null && shortCard.Shadow.Hull.enabled
                  && shortCard.Shadow.Skin == 1 && shortCard.Shadow.IsShadow && shortCard.Shadow.Badge == null);
            Check("shadow: drawn by the dock's silhouette material when it is available",
                  shortCard.Shadow.UsesDockMaterial == (DockArt.ShipMaterial != null));
            Object.DestroyImmediate(shortCard.gameObject);

            // a limit-break step: the flown colour's hull with the step's badge
            DustOffer.NextUpgradeBadge = id => "+1 HEART";
            var step = new R.Candidate { shipId = 1, skin = 0, price = 9000f, title = "S1", detail = "NEXT UPGRADE" };
            var stepCard = UpgradeOfferCard.Show(canvasGo.transform, font, step, 100f, b => { });
            Check("limit-break step: the ship's shadow with its +HEART badge",
                  stepCard.IsShort && stepCard.Shadow != null && stepCard.Shadow.IsShadow && stepCard.Shadow.Badge != null
                  && stepCard.Shadow.Badge.text == "+1 HEART" && stepCard.Shadow.Skin == ShipSkins.Equipped(1));
            Object.DestroyImmediate(stepCard.gameObject);
            DustOffer.NextUpgradeBadge = id => null;
            Check("limit-break step without a wired badge: NEXT STEP", UpgradeOfferCard.BadgeFor(step) == "NEXT STEP"
                  && UpgradeOfferCard.BadgeFor(Skin(1, 1, 50f)) == "");

            // affordable: shadow, then BUY reveals it, holds, and only then goes on to the results
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price + 100f);
            int doneCount = 0; bool doneBought = false;
            var card = UpgradeOfferCard.Show(canvasGo.transform, font, UpgradeOfferStore.NextSkin(1), price + 100f, b => { doneCount++; doneBought = b; });
            Check("BUY card: the shadow too (inked until bought)",
                  !card.IsShort && card.Shadow != null && card.Shadow.Skin == 1 && card.Shadow.IsShadow);
            card.BuyButton.onClick.Invoke();
            Check("BUY: bought at once, the reveal starts, the results wait",
                  card != null && card.Revealing && doneCount == 0 && ShipSkins.IsOwned(1, 1)
                  && !card.BuyButton.gameObject.activeSelf && !card.DeclineButton.gameObject.activeSelf);
            var shadow = card.Shadow;
            card.StepReveal(ShipOfferRules.RevealSeconds * .5f);
            float mid = shadow.InkAmount;
            card.StepReveal(ShipOfferRules.RevealSeconds);
            Check("reveal: the ink fades into the colours (ShipOfferCard's curve)",
                  mid < 1f && mid > 0f && Mathf.Approximately(mid, ShipOfferRules.RevealInk(.5f)) && shadow.InkAmount <= .001f && doneCount == 0);
            card.StepReveal(ShipOfferRules.RevealSeconds + ShipOfferRules.RevealHoldSeconds);
            Check("reveal: after the hold the card closes as bought", doneCount == 1 && doneBought && card == null);

            // Back during the reveal skips to the end (still bought)
            ClearShips();
            PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price + 100f);
            doneCount = 0; doneBought = false;
            card = UpgradeOfferCard.Show(canvasGo.transform, font, UpgradeOfferStore.NextSkin(1), price + 100f, b => { doneCount++; doneBought = b; });
            card.BuyButton.onClick.Invoke();
            var loadScene = BackNavigator.LoadScene;
            string loaded = null;
            BackNavigator.LoadScene = sc => loaded = sc;
            BackNavigator.Back();
            BackNavigator.LoadScene = loadScene;
            Check("Back during the reveal: skips it, still bought, no scene change", doneCount == 1 && doneBought && loaded == null);
        }
        finally
        {
            DustOffer.NextUpgradeBadge = wiredBadge;
            Object.DestroyImmediate(canvasGo);
            ClearShips();
        }
    }

    // ---- the first-death heart offer (UpgradeOfferRules.ShouldOfferFirstDeathHeart) ----

    static R.State FirstDeath(int declined = 0) { return new R.State { streak = 1, declined = declined, lastRunDied = true }; }

    static void FirstDeathHeartRules()
    {
        R.Candidate c;
        var sel = Skin(3, 1, 50f);
        Check("heart: 1st death, 51 earned, affordable, adds a heart -> offered",
              R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 51f, 500f, sel, 1, out c) && c.shipId == 3 && c.skin == 1);
        Check("heart: exactly 50 earned -> none (MORE than 50)", !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 50f, 500f, sel, 1, out c));
        Check("heart: 0 earned -> none", !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 0f, 500f, sel, 1, out c));
        Check("heart: can't afford -> none (no SHORT kind for this trigger)",
              !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 51f, 49f, sel, 1, out c));
        Check("heart: exact balance is affordable", R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 51f, 50f, sel, 1, out c));
        Check("heart: next step adds no heart -> none", !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 999f, 9999f, sel, 0, out c));
        Check("heart: a colourless step (limit break) -> none",
              !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 999f, 99999f, new R.Candidate { shipId = 3, skin = 0, price = 900f }, 1, out c));
        Check("heart: nothing left -> none", !R.ShouldOfferFirstDeathHeart(true, FirstDeath(), 999f, 99999f, default(R.Candidate), 1, out c));
        Check("heart: Options toggle off -> none", !R.ShouldOfferFirstDeathHeart(false, FirstDeath(), 999f, 99999f, sel, 1, out c));
        Check("heart: only on the 1st death of a streak (not 0, not 2: the normal offer's)",
              !R.ShouldOfferFirstDeathHeart(true, Streak(0), 999f, 99999f, sel, 1, out c)
              && !R.ShouldOfferFirstDeathHeart(true, Streak(2), 999f, 99999f, sel, 1, out c)
              && !R.ShouldOfferFirstDeathHeart(true, Streak(3), 999f, 99999f, sel, 1, out c));
        Check("heart: after any decline this cycle -> none", !R.ShouldOfferFirstDeathHeart(true, FirstDeath(1), 999f, 99999f, sel, 1, out c)
              && !R.ShouldOfferFirstDeathHeart(true, FirstDeath(3), 999f, 99999f, sel, 1, out c));
        Check("heart: never on the same death as a normal offer (death 1 is never due)", !R.Due(FirstDeath()));

        // a whole schedule: heart offered at death 1 and declined -> the normal offers come at 4 and 8, then stop
        var s = default(R.State);
        var heartAt = new List<int>(); var normalAt = new List<int>();
        for (int death = 1; death <= 30; death++)
        {
            s = R.OnDeath(R.OnRunStart(s));
            bool h = R.ShouldOfferFirstDeathHeart(true, s, 100f, 500f, sel, 1, out c);
            bool n = R.Due(s);
            if (h) heartAt.Add(death);
            if (n) normalAt.Add(death);
            if (h || n) s = R.OnDeclined(s);
        }
        Check("heart declined: normal offers at 4 and 8 only, one offer per death, 3 in all",
              heartAt.Count == 1 && heartAt[0] == 1 && normalAt.Count == 2 && normalAt[0] == 4 && normalAt[1] == 8);
        s = R.OnRunStart(R.OnRunStart(s));   // a run that is not a death breaks the streak
        s = R.OnDeath(R.OnRunStart(s));
        Check("heart declined: a new streak's 1st death does not offer it again", s.streak == 1 && !R.ShouldOfferFirstDeathHeart(true, s, 100f, 500f, sel, 1, out c));
        s = R.OnBought(s);
        s = R.OnDeath(R.OnRunStart(s));
        Check("heart: a buy starts a new cycle, the next 1st death may offer it again", R.ShouldOfferFirstDeathHeart(true, s, 100f, 500f, sel, 1, out c));
    }

    static void FirstDeathHeartStore()
    {
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        ShipId.Equip(1);
        float price = ShipSkins.PriceOf(1, 1);
        Check("heart store: precondition, the first colour adds a heart and the second none",
              SkinHearts.GainIfBought(1, 1) > 0 && price == ShipSkins.FirstColourPrice);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price + 10f);
        R.Candidate c, other; bool affordable; ShipOfferRules.Offer ship;
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();

        Check("heart store: 1st death, 51 earned, affordable -> the flown ship's first colour",
              UpgradeOfferStore.TryGetFirstDeathHeart(true, 51f, out c) && c.shipId == 1 && c.skin == 1 && c.price == price);
        Check("heart store: and no other offer on that death (normal, SHORT, ship)",
              !UpgradeOfferStore.TryGetOffer(out other, out affordable) && !ShipOfferStore.TryGetOffer(out ship));
        Check("heart store: 50 earned -> none", !UpgradeOfferStore.TryGetFirstDeathHeart(true, 50f, out c));
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, price - 1f);
        Check("heart store: can't afford -> none, and no SHORT card on the 1st death",
              !UpgradeOfferStore.TryGetFirstDeathHeart(true, 51f, out c) && !UpgradeOfferStore.TryGetOffer(out other, out affordable));
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        UpgradeOfferStore.Enabled = false;
        Check("heart store: Options toggle off -> none", !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out c));
        UpgradeOfferStore.Enabled = true;
        Check("heart store: a tutorial / practice run (no real dust) -> none", !UpgradeOfferStore.TryGetFirstDeathHeart(false, 999f, out c));
        DeveloperUnlocks.SetEnabled(true);
        Check("heart store: developer mode (and the marketing autopilot's runs) -> none", !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out c));
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();

        // next step is not a heart: colour 1 owned, colour 2 adds none
        PlayerPrefs.SetInt(ShipSkins.OwnedKey(1, 1), 1);
        Check("heart store: next colour adds no heart -> none",
              SkinHearts.GainIfBought(1, 2) == 0 && !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out c));
        // fully coloured: nothing, and no ship offer on the 1st death either
        for (int n = 1; n < ShipSkins.CountFor(1); n++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(1, n), 1);
        var wired = DustOffer.NextUpgradePrice;
        DustOffer.NextUpgradePrice = id => null;
        Check("heart store: ship fully coloured -> nothing, no ship offer",
              !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out c) && !UpgradeOfferStore.TryGetOffer(out other, out affordable)
              && !ShipOfferStore.TryGetOffer(out ship));
        DustOffer.NextUpgradePrice = wired;
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(1, n));

        // not taken at death 1 (only 40 earned): the 2nd death in a row is the normal offer, never a duplicate
        Check("heart store: 40 earned at death 1 -> none", !UpgradeOfferStore.TryGetFirstDeathHeart(true, 40f, out c));
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        Check("heart store: 2nd death in a row -> the normal offer, not the heart one",
              UpgradeOfferStore.TryGetOffer(out other, out affordable) && affordable && other.skin == 1
              && !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out c));
        ClearShips();
    }

    static void FirstDeathHeartCard()
    {
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        ShipId.Equip(1);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        R.Candidate c;
        if (!UpgradeOfferStore.TryGetFirstDeathHeart(true, 120f, out c)) { Check("heart card: an offer to draw", false); ClearShips(); return; }
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("~UpgradeOfferHeartCanvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            int heartsNow = ShipLives.Max(1);
            int doneCount = 0; bool doneBought = true;
            var card = UpgradeOfferCard.ShowHeart(canvasGo.transform, font, c, 1000f, b => { doneCount++; doneBought = b; });
            var texts = card.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Check("heart card: leads with +1 HEART, then the next run's hearts (" + (card.HeartsText != null ? card.HeartsText.text : "-") + ")",
                  card.IsHeart && !card.IsShort && card.HeadingText.text == "+1 HEART"
                  && card.HeartsText != null && card.HeartsText.text == "YOUR NEXT RUN STARTS WITH " + (heartsNow + 1) + " HEARTS"
                  && UpgradeOfferCard.NextRunLine(1) == "YOUR NEXT RUN STARTS WITH 1 HEART");
            Check("heart card: ship and colour, price, balance, BUY / NO THANKS",
                  System.Array.Exists(texts, t => t.text == c.title) && System.Array.Exists(texts, t => t.text == c.detail)
                  && System.Array.Exists(texts, t => t.text == UpgradeOfferCard.PriceLine(c.price))
                  && card.BalanceText.text == UpgradeOfferCard.BalanceLine(1000f, c.price)
                  && card.BuyButton != null && card.DeclineButton != null && card.Ready
                  && card.Shadow != null && card.Shadow.Skin == c.skin);
            card.DeclineButton.onClick.Invoke();
            Check("heart card: NO THANKS goes on to the results and is a decline in the shared backoff",
                  doneCount == 1 && !doneBought && UpgradeOfferStore.Load().declined == 1 && !ShipSkins.IsOwned(1, c.skin));
            R.Candidate other; bool affordable;
            UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
            Check("heart declined: the 2nd death in a row offers nothing (the normal schedule now waits for 4)",
                  !UpgradeOfferStore.TryGetOffer(out other, out affordable) && !UpgradeOfferStore.TryGetFirstDeathHeart(true, 999f, out other));
            UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
            UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
            Check("heart declined: the 4th death in a row is the normal offer", UpgradeOfferStore.TryGetOffer(out other, out affordable));

            // BUY: bought, the heart is the ship's, the cycle restarts
            ClearShips();
            PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000f);
            UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
            doneCount = 0; doneBought = false;
            card = UpgradeOfferCard.ShowHeart(canvasGo.transform, font, c, 1000f, b => { doneCount++; doneBought = b; });
            card.BuyButton.onClick.Invoke();
            card.StepReveal(float.MaxValue);
            Check("heart card: BUY spends, grants the colour and its heart, resets the backoff",
                  doneCount == 1 && doneBought && ShipSkins.IsOwned(1, c.skin) && ShipLives.Max(1) == heartsNow + 1
                  && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 1000f - c.price)
                  && UpgradeOfferStore.Load().streak == 0 && UpgradeOfferStore.Load().declined == 0);

            // the balance moved under it: never a heart-framed SHORT card
            var shortCard = UpgradeOfferCard.ShowHeart(canvasGo.transform, font, Skin(1, 1, 50f), 10f, b => { });
            Check("heart card: unaffordable falls back to the plain SHORT kind", !shortCard.IsHeart && shortCard.IsShort);
            Object.DestroyImmediate(shortCard.gameObject);
        }
        finally
        {
            Object.DestroyImmediate(canvasGo);
            ClearShips();
        }
    }

    static void ClearShips()
    {
        for (int id = 2; id < shopingShips.RosterTotal; id++)
        {
            PlayerPrefs.DeleteKey(ShipId.OwnedKey(id));
            for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
        }
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(1, n));
        PlayerPrefs.DeleteKey(UpgradeOfferStore.StreakKey);
        PlayerPrefs.DeleteKey(UpgradeOfferStore.DeclinedKey);
        PlayerPrefs.DeleteKey(UpgradeOfferStore.LastDiedKey);
        PlayerPrefs.DeleteKey(UpgradeOfferStore.EnabledKey);
        ShipId.Equip(1);
    }

    static void Store()
    {
        DeveloperUnlocks.SetEnabled(false);
        ClearShips();
        PlayerPrefs.SetString(ShipId.OwnedKey(1), "True");
        R.Candidate c;

        // not due yet
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        Check("no offer before two deaths", !UpgradeOfferStore.TryGetOffer(out c));
        UpgradeOfferStore.RunDied();
        Check("no offer after one death", !UpgradeOfferStore.TryGetOffer(out c));
        UpgradeOfferStore.RunStarted();
        UpgradeOfferStore.RunDied();
        Check("an offer after the second death in a row", UpgradeOfferStore.TryGetOffer(out c));
        Check("it is the equipped ship's first colour", c.shipId == 1 && c.skin == 1 && c.price == ShipSkins.PriceOf(1, 1));

        // setting off
        UpgradeOfferStore.Enabled = false;
        Check("the setting turns it off", !UpgradeOfferStore.TryGetOffer(out c));
        UpgradeOfferStore.Enabled = true;
        Check("the setting defaults on again", UpgradeOfferStore.TryGetOffer(out c));
        Check("the setting stores nothing while on", !PlayerPrefs.HasKey(UpgradeOfferStore.EnabledKey));

        // cannot afford the equipped ship's next colour: nothing, even with other ships owned
        PlayerPrefs.SetString(ShipId.OwnedKey(2), "True");
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, ShipSkins.PriceOf(1, 1) - 1f);
        Check("cannot afford the flown ship's colour: no offer", !UpgradeOfferStore.TryGetOffer(out c));
        PlayerPrefs.DeleteKey(ShipId.OwnedKey(2));

        // later colours follow as each becomes the next step
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        PlayerPrefs.SetInt(ShipSkins.OwnedKey(1, 1), 1);
        Check("after the first colour the second is offered",
              UpgradeOfferStore.TryGetOffer(out c) && c.shipId == 1 && c.skin == 2);

        // fully upgraded flown ship: no offer, never another ship or a new one
        for (int n = 1; n < ShipSkins.CountFor(1); n++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(1, n), 1);
        Check("flown ship fully upgraded: no offer", !UpgradeOfferStore.TryGetOffer(out c));
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(1, n));
        Check("the offer is skin 1 again once reset", UpgradeOfferStore.TryGetOffer(out c) && c.skin == 1);

        // buying through the store spends, grants and resets the backoff
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, c.price + 7f);
        Check("buying succeeds", UpgradeOfferStore.Buy(c));
        Check("the colour is owned and the dust spent", ShipSkins.IsOwned(1, c.skin) &&
              Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), 7f));
        Check("the backoff is reset", PlayerPrefs.GetInt(UpgradeOfferStore.StreakKey) == 0 &&
              PlayerPrefs.GetInt(UpgradeOfferStore.DeclinedKey) == 0);
        Check("a repeat buy of an owned colour is refused", !UpgradeOfferStore.Buy(c));

        // everything owned: no offer, whatever the balance
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1000000f);
        foreach (int id in ShipId.All)
        {
            if (PremiumShips.IsPremium(id)) continue;
            PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
            for (int n = 1; n < ShipSkins.CountFor(id); n++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, n), 1);
        }
        UpgradeOfferStore.RunStarted();
        UpgradeOfferStore.RunDied();
        UpgradeOfferStore.RunStarted();
        UpgradeOfferStore.RunDied();
        Check("everything bought: no offer", !UpgradeOfferStore.TryGetOffer(out c));

        // declines persist and the cloud save carries the backoff
        ClearShips();
        UpgradeOfferStore.Declined();
        Check("a decline is saved", UpgradeOfferStore.Load().declined == 1);
        Check("the backoff counters are local only (not in the cloud save)",
              !ProgressSnapshot.CounterKeys().Contains(UpgradeOfferStore.StreakKey) &&
              !ProgressSnapshot.CounterKeys().Contains(UpgradeOfferStore.DeclinedKey));

        // three declines stop offers; a buy resets them and they stay reset
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 100000f);
        UpgradeOfferStore.Declined();
        UpgradeOfferStore.Declined();
        Check("three declines are saved", UpgradeOfferStore.Load().declined == 3);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        Check("no offer after three declines", !UpgradeOfferStore.TryGetOffer(out c));
        R.Candidate pick = UpgradeOfferStore.NextSkin(1);
        Check("a buy resets declines", UpgradeOfferStore.Buy(pick) && UpgradeOfferStore.Load().declined == 0);
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        UpgradeOfferStore.RunStarted(); UpgradeOfferStore.RunDied();
        Check("the reset stays: offers resume", UpgradeOfferStore.Load().declined == 0 && UpgradeOfferStore.TryGetOffer(out c));
        ClearShips();
    }
}
