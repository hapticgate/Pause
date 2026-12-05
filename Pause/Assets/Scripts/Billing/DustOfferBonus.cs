using System;
using System.Collections.Generic;
using UnityEngine;

// The +25% bonus of a star dust pack bought through the "short on stardust" offer (DustOffer, DustOfferRules).
//
// ARM. The offer's BUY arms the bonus for that pack's product (Arm) right before it opens the store sheet. The arm
// ends with the buy (SupportPurchase.Pack.EndBuy -> OnBuyEnded): a cancel, a failure or an "already owned" answer
// disarms it, and so does the grant it pays. Two cases keep it past the end of the sheet:
//   Play: the purchase arrives PENDING (slow payment). SupportPurchase.Handle calls Promise: the purchase's token id is
//         remembered and the bonus is paid when that same purchase completes, whenever it does.
//   App Store: Ask to Buy / deferred has no transaction yet. AppleStoreRouter calls HoldPending: the arm survives the
//         end of the sheet and is paid by the next fresh purchase of that pack within ArmWindowHours.
// An arm also survives an app killed mid-sheet (EndBuy never ran): the purchase delivered at the next launch pays it,
// within ArmWindowHours.
//
// ONCE. Claim runs ONLY inside SupportPurchase.Handle's fresh-grant branch, in the SAME save as the pack's dust, so a
// replayed token, a retried consume, an owned-list redelivery or an App Store restore (none of them a fresh grant)
// never reaches it. On top of that the bonus keeps its own set of paid purchase ids (IapDustLedger.IdOf: a hash of the
// token), checked first, so even a path that re-grants a pack (developer-mode simulated tokens are not in the IAP
// ledger) never pays a bonus twice for one purchase.
//
// NOT REAL-MONEY DUST. The bonus is a gift: it is NOT written to IapDustLedger (that records the pack's dust only), so
// a future season reset refunds it like earned dust (SeasonRefund: the earned rate), not at 100%.
//
// Device-local PlayerPrefs (the purchase happens on this device): dustOfferArm, dustOfferBonusPaid,
// dustOfferBonusPromised.
public static class DustOfferBonus
{
    public const string ArmKey = "dustOfferArm";
    public const string PaidKey = "dustOfferBonusPaid";
    public const string PromisedKey = "dustOfferBonusPromised";
    public const int ArmWindowHours = 72;
    public const int MaxIds = 512;

    // Test seam: the clock.
    public static Func<DateTime> Now = () => DateTime.UtcNow;

    struct ArmState { public string productId; public long ticks; public bool held; }

    static bool TryLoadArm(out ArmState arm)
    {
        arm = default(ArmState);
        string raw = PlayerPrefs.GetString(ArmKey, "");
        if (string.IsNullOrEmpty(raw)) return false;
        string[] f = raw.Split('|');
        if (f.Length != 3 || f[0].Length == 0 || !long.TryParse(f[1], out arm.ticks)) return false;
        arm.productId = f[0];
        arm.held = f[2] == "1";
        return true;
    }

    static void StoreArm(ArmState arm)
    {
        PlayerPrefs.SetString(ArmKey, arm.productId + "|" + arm.ticks + "|" + (arm.held ? "1" : "0"));
    }

    // The offer's BUY, before the store sheet opens. Replaces any earlier arm. Saved at once: the sheet may kill the app.
    public static void Arm(SupportPurchase.Pack pack)
    {
        if (pack == null) return;
        StoreArm(new ArmState { productId = pack.productId, ticks = Now().Ticks, held = false });
        PrefsSaver.SaveNow();
    }

    public static void Disarm()
    {
        if (!PlayerPrefs.HasKey(ArmKey)) return;
        PlayerPrefs.DeleteKey(ArmKey);
        PrefsSaver.MarkDirty();
    }

    // Armed for this pack, and not older than the window.
    public static bool ArmedFor(SupportPurchase.Pack pack)
    {
        ArmState arm;
        if (pack == null || !TryLoadArm(out arm) || arm.productId != pack.productId) return false;
        long age = Now().Ticks - arm.ticks;
        return age >= 0 && age <= TimeSpan.FromHours(ArmWindowHours).Ticks;
    }

    // The store sheet for `pack` closed (bought, cancelled, failed, pending). A held arm (deferred App Store purchase)
    // stays; any other arm for this pack ends.
    public static void OnBuyEnded(SupportPurchase.Pack pack)
    {
        ArmState arm;
        if (pack == null || !TryLoadArm(out arm) || arm.productId != pack.productId || arm.held) return;
        Disarm();
    }

    // App Store "pending" (Ask to Buy): no transaction yet, so the arm is kept for the purchase when it is approved.
    public static void HoldPending(string productId)
    {
        ArmState arm;
        if (!TryLoadArm(out arm) || arm.productId != productId) return;
        arm.held = true;
        StoreArm(arm);
        PrefsSaver.MarkDirty();
    }

    // Play delivered the offer's purchase as PENDING: remember this purchase so its completion pays the bonus.
    public static void Promise(string token, SupportPurchase.Pack pack)
    {
        if (string.IsNullOrEmpty(token) || !ArmedFor(pack)) return;
        var promised = LoadIds(PromisedKey);
        string id = IapDustLedger.IdOf(token);
        if (promised.Contains(id) || LoadIds(PaidKey).Contains(id)) return;
        promised.Add(id);
        StoreIds(PromisedKey, promised);
        PrefsSaver.MarkDirty();
    }

    // SupportPurchase.Handle, fresh grant only, inside its save (the caller saves): the bonus this purchase pays now,
    // 0 when it was not bought through the offer or its bonus was paid before.
    public static int Claim(string token, SupportPurchase.Pack pack)
    {
        if (string.IsNullOrEmpty(token) || pack == null) return 0;
        string id = IapDustLedger.IdOf(token);
        var paid = LoadIds(PaidKey);
        if (paid.Contains(id)) return 0;
        var promised = LoadIds(PromisedKey);
        bool wasPromised = promised.Remove(id);
        if (!wasPromised && !ArmedFor(pack)) return 0;
        paid.Add(id);
        StoreIds(PaidKey, paid);
        if (wasPromised) StoreIds(PromisedKey, promised);
        else Disarm();
        return DustOfferRules.BonusFor(pack.dust);
    }

    public static bool WasPaid(string token)
    {
        return !string.IsNullOrEmpty(token) && LoadIds(PaidKey).Contains(IapDustLedger.IdOf(token));
    }

    static List<string> LoadIds(string key)
    {
        var list = new List<string>();
        foreach (string s in PlayerPrefs.GetString(key, "").Split(','))
            if (s.Length > 0 && !list.Contains(s)) list.Add(s);
        return list;
    }

    static void StoreIds(string key, List<string> ids)
    {
        // Oldest first: past the cap the oldest go (they are long settled; the purchase's own token record and the IAP
        // ledger still stop a re-grant of the pack itself).
        while (ids.Count > MaxIds) ids.RemoveAt(0);
        if (ids.Count == 0) PlayerPrefs.DeleteKey(key);
        else PlayerPrefs.SetString(key, string.Join(",", ids));
    }

    // Test seam.
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(ArmKey);
        PlayerPrefs.DeleteKey(PaidKey);
        PlayerPrefs.DeleteKey(PromisedKey);
        Now = () => DateTime.UtcNow;
    }
}
