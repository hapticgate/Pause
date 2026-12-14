using System;
using UnityEngine;

// Star dust packs (repeatable: 1,000, 3,000, 10,000): granted once per
// purchase token, only when Purchased, only for its product, never twice after
// a failed consume, and a new purchase (new token) pays again.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod SupportPurchaseTest.Run
public static class SupportPurchaseTest
{
    static int failures;

    static void Check(string label, bool condition)
    {
        if (!condition) failures++;
        Debug.Log("[SUPP] " + (condition ? "PASS " : "FAIL ") + label);
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    static PlayPurchase Buy(string token, PlayPurchaseState state = PlayPurchaseState.Purchased,
                            string product = "support_developer_2500")
    {
        return new PlayPurchase { productId = product, token = token, state = state };
    }

    static float Dust { get { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey); } }

    // The packs' amounts, read from the table (the explicit 1,000 / 3,000 / 10,000 check is the first one below).
    static float S { get { return SupportPurchase.Small.dust; } }
    static float L { get { return SupportPurchase.Large.dust; } }
    static float H { get { return SupportPurchase.Huge.dust; } }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
        SupportPurchase.ResetSession();
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 10f);

        int consumes = 0;
        Action<bool> pendingDone = null;
        Action<string, Action<bool>> autoOk = (t, done) => { consumes++; done(true); };
        Action<string, Action<bool>> failing = (t, done) => { consumes++; done(false); };
        Action<string, Action<bool>> hanging = (t, done) => { consumes++; pendingDone = done; };

        int rewarded = 0;
        Action<int> onRewarded = n => rewarded += n;
        SupportPurchase.Rewarded += onRewarded;

        try
        {
            Check("product ids", SupportPurchase.Large.productId == "support_developer_2500" && SupportPurchase.Small.productId == "support_developer_850");
            Check("the shipped packs pay 1,000 / 3,000 / 10,000", SupportPurchase.Small.dust == 1000 && SupportPurchase.Large.dust == 3000 && SupportPurchase.Huge.dust == 10000);
            Check("thank-you toast shows each pack's amount",
                  SupportPurchase.Large.grantedMessage == "+3,000 star dust" &&
                  SupportPurchase.Small.grantedMessage == "+1,000 star dust");
            Check("routing finds the right pack", SupportPurchase.ForProduct("support_developer_850") == SupportPurchase.Small &&
                  SupportPurchase.ForProduct("support_developer_2500") == SupportPurchase.Large && SupportPurchase.ForProduct("x") == null);

            var r = SupportPurchase.Handle(Buy("tok-1"), autoOk);
            Check("purchased is granted", r == SupportPurchase.Result.Granted);
            Check("pays the large pack's star dust", Mathf.Approximately(Dust, 10f + L));
            Check("raises Rewarded with the amount", rewarded == (int)L);
            Check("consumed once", consumes == 1);
            Check("token forgotten after a confirmed consume", SupportPurchase.GrantedTokens().Count == 0);

            // A stale owned-list (queried on the focus return that coincides with the
            // purchase, delivered after the consume) lists the same token again: it
            // must not read as a fresh purchase now that GrantedTokens has let it go.
            r = SupportPurchase.Handle(Buy("tok-1"), autoOk);
            Check("the same token delivered again after its consume does not pay again",
                  r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, 10f + L) && rewarded == (int)L);
            Check("nor is it consumed again", consumes == 1);

            // Repeatable: a second purchase with a new token pays again.
            consumes = 0;
            r = SupportPurchase.Handle(Buy("tok-2"), autoOk);
            Check("a new purchase pays again", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, 10f + 2 * L));
            Check("and is consumed", consumes == 1);

            // Pending waits.
            consumes = 0;
            r = SupportPurchase.Handle(Buy("tok-p", PlayPurchaseState.Pending), autoOk);
            Check("pending is not granted", r == SupportPurchase.Result.Pending);
            Check("pending pays and consumes nothing", Mathf.Approximately(Dust, 10f + 2 * L) && consumes == 0);
            r = SupportPurchase.Handle(Buy("tok-p", PlayPurchaseState.Unspecified), autoOk);
            Check("unspecified state is ignored", r == SupportPurchase.Result.Ignored && Mathf.Approximately(Dust, 10f + 2 * L));
            r = SupportPurchase.Handle(Buy("tok-p"), autoOk);
            Check("pays once it becomes Purchased", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, 10f + 3 * L));

            // Wrong product / no token.
            consumes = 0;
            r = SupportPurchase.Handle(Buy("tok-x", PlayPurchaseState.Purchased, PreRegistrationReward.ProductId), autoOk);
            Check("other product is ignored", r == SupportPurchase.Result.Ignored);
            Check("other product pays and consumes nothing", Mathf.Approximately(Dust, 10f + 3 * L) && consumes == 0);
            r = SupportPurchase.Handle(Buy(""), autoOk);
            Check("no token is ignored", r == SupportPurchase.Result.Ignored);

            // Failed consume: token kept, retry consumes without paying again.
            consumes = 0;
            r = SupportPurchase.Handle(Buy("tok-3"), failing);
            Check("failed-consume purchase is still granted", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, 10f + 4 * L));
            Check("token kept while the consume is unconfirmed", SupportPurchase.GrantedTokens().Contains("tok-3"));
            SupportPurchase.ResetSession();   // next launch
            r = SupportPurchase.Handle(Buy("tok-3"), autoOk);
            Check("retry does not pay again", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, 10f + 4 * L));
            Check("retry consumes", consumes == 2);
            Check("token forgotten once the retry consumed", SupportPurchase.GrantedTokens().Count == 0);

            // Duplicate delivery while the consume is in flight.
            consumes = 0;
            SupportPurchase.Handle(Buy("tok-4"), hanging);
            r = SupportPurchase.Handle(Buy("tok-4"), hanging);
            Check("duplicate delivery pays once", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, 10f + 5 * L));
            Check("duplicate delivery consumes once", consumes == 1);
            pendingDone(true);
            Check("consume answer clears the token", SupportPurchase.GrantedTokens().Count == 0);

            // The small pack: same rules, its own amount, tokens shared in one list.
            consumes = 0; rewarded = 0;
            float before = Dust;
            r = SupportPurchase.Handle(Buy("small-1", PlayPurchaseState.Purchased, "support_developer_850"), autoOk);
            Check("small pack is granted and pays 1,000", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + S) && rewarded == (int)S);
            Check("small pack is consumed", consumes == 1 && SupportPurchase.GrantedTokens().Count == 0);
            r = SupportPurchase.Handle(Buy("small-2", PlayPurchaseState.Purchased, "support_developer_850"), autoOk);
            Check("small pack repeats and pays again", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + 2 * S));
            r = SupportPurchase.Handle(Buy("small-3", PlayPurchaseState.Purchased, "support_developer_850"), failing);
            Check("small failed consume still pays", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + 3 * S));
            SupportPurchase.ResetSession();
            r = SupportPurchase.Handle(Buy("small-3", PlayPurchaseState.Purchased, "support_developer_850"), autoOk);
            Check("small retry does not pay twice", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, before + 3 * S) && SupportPurchase.GrantedTokens().Count == 0);
            r = SupportPurchase.Handle(Buy("small-p", PlayPurchaseState.Pending, "support_developer_850"), autoOk);
            Check("small pending waits", r == SupportPurchase.Result.Pending && Mathf.Approximately(Dust, before + 3 * S));

            // The 10,000 pack ($19.99): same rules, never pays twice after a failed consume.
            var huge = SupportPurchase.Huge;
            Check("huge pack: id (old name kept), amount, message, sold in the Shop",
                  huge.productId == "stardust_6000" && huge.dust == 10000 && huge.grantedMessage == "+10,000 star dust" &&
                  SupportPurchase.Packs.Length == 4 && SupportPurchase.Packs[2] == huge &&
                  SupportPurchase.ForProduct("stardust_6000") == huge);
            Check("no player text says support the developer",
                  !huge.grantedMessage.ToLower().Contains("support") && !SupportPurchase.PendingMessage.ToLower().Contains("support") &&
                  !SupportPurchase.ErrorMessage.ToLower().Contains("support") && !SupportPurchase.Small.grantedMessage.ToLower().Contains("support"));
            consumes = 0; rewarded = 0;
            before = Dust;
            r = SupportPurchase.Handle(Buy("huge-1", PlayPurchaseState.Purchased, "stardust_6000"), failing);
            Check("huge pays once even when the consume fails", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + H) && rewarded == (int)H);
            Check("huge token kept until the consume is confirmed", SupportPurchase.GrantedTokens().Contains("huge-1"));
            r = SupportPurchase.Handle(Buy("huge-1", PlayPurchaseState.Purchased, "stardust_6000"), failing);
            Check("huge failed consume retried same session pays nothing", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, before + H));
            SupportPurchase.ResetSession();   // next launch
            r = SupportPurchase.Handle(Buy("huge-1", PlayPurchaseState.Purchased, "stardust_6000"), autoOk);
            Check("huge retry after relaunch consumes without paying again", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, before + H) && SupportPurchase.GrantedTokens().Count == 0);
            r = SupportPurchase.Handle(Buy("huge-2", PlayPurchaseState.Purchased, "stardust_6000"), autoOk);
            Check("huge repeats with a new token", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + 2 * H));
            r = SupportPurchase.Handle(Buy("huge-p", PlayPurchaseState.Pending, "stardust_6000"), autoOk);
            Check("huge pending pays nothing", r == SupportPurchase.Result.Pending && Mathf.Approximately(Dust, before + 2 * H));

            // The 60,000 pack ($99.99, the best value): one more row after the 10,000 one, same rules (repeatable, consumed, never
            // twice), real-money dust in the IAP ledger; with no store price it is hidden and not available.
            var mega = SupportPurchase.Mega;
            Check("60,000 pack: id, amount, message, after the 10,000 pack, tagged BEST VALUE",
                  mega.productId == "stardust_60000" && mega.dust == 60000 && mega.label == "+60,000 STAR DUST" &&
                  mega.grantedMessage == "+60,000 star dust" && SupportPurchase.Packs[3] == mega &&
                  SupportPurchase.ForProduct("stardust_60000") == mega && mega.tag == SupportPurchase.BestValueTag &&
                  SupportPurchase.Huge.tag == null && mega.hideWithoutPrice && !SupportPurchase.Huge.hideWithoutPrice);
            Check("60,000 pack: 600 dust per dollar, the best value of the four ($3.99 / $9.99 / $19.99 / $99.99)",
                  Mathf.Abs(mega.dust / 100f - 600f) < .01f && mega.dust / 99.99f > SupportPurchase.Huge.dust / 19.99f &&
                  mega.dust / 99.99f > SupportPurchase.Large.dust / 9.99f && mega.dust / 99.99f > SupportPurchase.Small.dust / 3.99f);
            Check("60,000 pack without a store price (its product not created yet): hidden, not available, not buyable",
                  mega.Hidden && !mega.Available && !mega.RequestBuy() && !SupportPurchase.Huge.Hidden);
            consumes = 0; rewarded = 0;
            before = Dust;
            long iapBefore = IapDustLedger.LifetimeDust;
            r = SupportPurchase.Handle(Buy("mega-1", PlayPurchaseState.Purchased, "stardust_60000"), autoOk);
            Check("60,000 pays once, is consumed, counts as real-money dust",
                  r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + 60000f) && rewarded == 60000 && consumes == 1 &&
                  IapDustLedger.LifetimeDust == iapBefore + 60000 && SupportPurchase.GrantedTokens().Count == 0);
            r = SupportPurchase.Handle(Buy("mega-1", PlayPurchaseState.Purchased, "stardust_60000"), autoOk);
            Check("60,000 replayed: nothing more", r == SupportPurchase.Result.AlreadyGranted && Mathf.Approximately(Dust, before + 60000f));
            r = SupportPurchase.Handle(Buy("mega-2", PlayPurchaseState.Purchased, "stardust_60000"), autoOk);
            Check("60,000 repeats with a new token", r == SupportPurchase.Result.Granted && Mathf.Approximately(Dust, before + 120000f));
            mega.SetPrice("$99.99");
            Check("60,000 with a price: shown", !mega.Hidden);
            mega.SetPrice(null);

            // A pack needs a price and a launcher; buying is one at a time, per pack.
            var big = SupportPurchase.Large; var small = SupportPurchase.Small;
            Check("not available without a price", !big.Available && !big.RequestBuy());
            int launches = 0, smallLaunches = 0;
            big.LaunchFlow = () => launches++;
            small.LaunchFlow = () => smallLaunches++;
            big.SetPrice("$9.99");
            Check("available with price and launcher", big.Available && !small.Available);
            Check("buy launches the flow", big.RequestBuy() && launches == 1);
            Check("second tap while buying does nothing", !big.RequestBuy() && launches == 1);
            Check("the open purchase is reported", SupportPurchase.Buying == big);
            big.EndBuy();
            Check("can buy again after the flow ends", big.RequestBuy() && launches == 2 && smallLaunches == 0);
            big.EndBuy();
            small.SetPrice("$3.99");
            Check("small pack launches its own flow", small.RequestBuy() && smallLaunches == 1 && launches == 2 && SupportPurchase.Buying == small);
            small.EndBuy();
            small.SetPrice(null);
            Check("price gone hides the pack", !small.Available);

        }
        finally
        {
            SupportPurchase.Rewarded -= onRewarded;
            PlayerPrefs.DeleteKey(SupportPurchase.GrantedKey);
            SupportPurchase.ResetSession();
        }
        return failures;
    }
}
