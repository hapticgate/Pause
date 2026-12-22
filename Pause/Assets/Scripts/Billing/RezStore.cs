using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The player's REZ inventory (docs/revive-rez.md). A Rez is a real-money consumable ($2.99, product id RezPurchase.ProductId): one
// Rez revives a crashed run (ReviveOffer). It is never sold for star dust and never paid out by a season reset.
//
// STATE is a SET of purchases and one monotonic counter, so it survives a reinstall, a second device and a replayed store
// delivery without ever paying twice or losing one:
//   rezPurchases   one entry per granted purchase: the first 16 hex digits of SHA-256(purchase token / transaction id), the same
//                  id as the real-money dust ledger (IapDustLedger.IdOf). A set, merged by UNION across devices (ProgressMerge).
//   rezUsed        Rezes spent on revives, merged by MAX.
//   held           = purchases - used, never below 0.
// The grant writes its entry in the same save as the store's consume (RezPurchase.Handle), so a crash, a retried consume or a
// redelivered transaction can neither pay twice nor pay nothing. A spend writes its counter and saves at once, BEFORE the revive
// happens: a kill mid-revive can never leave "revived, still holding the Rez".
public static class RezStore
{
    public const string PurchasesKey = "rezPurchases";
    public const string UsedKey = "rezUsed";
    // Guards the cloud blob against a corrupt pref (far beyond any real player).
    public const int MaxEntries = 4096;

    // Raised after anything the Shop or the offer card shows may have changed: a grant, a spend, a cloud apply.
    public static event Action Changed;
    public static void RaiseChanged() { var h = Changed; if (h != null) { try { h(); } catch (Exception e) { Debug.LogException(e); } } }

    // ---------------------------------------------------------------- pure (snapshot / tests)

    static bool IsId(string s)
    {
        if (s == null || s.Length != 16) return false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        }
        return true;
    }

    // One entry per id, malformed ones dropped, sorted (so the result does not depend on the merge order), capped.
    public static string[] Normalize(IEnumerable<string> entries)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        if (entries != null)
            foreach (string raw in entries)
            {
                string id = raw == null ? null : raw.Trim().ToLowerInvariant();
                if (IsId(id)) set.Add(id);
            }
        var list = new List<string>(set);
        if (list.Count > MaxEntries) list.RemoveRange(MaxEntries, list.Count - MaxEntries);
        return list.ToArray();
    }

    // The cloud merge: set union.
    public static string[] Union(string[] a, string[] b)
    {
        var all = new List<string>(a ?? new string[0]);
        all.AddRange(b ?? new string[0]);
        return Normalize(all);
    }

    public static int HeldOf(string[] purchases, int used)
    {
        return Mathf.Max(0, Normalize(purchases).Length - Mathf.Max(0, used));
    }

    // ---------------------------------------------------------------- device (PlayerPrefs)

    public static string[] Load() { return Normalize(PlayerPrefs.GetString(PurchasesKey, "").Split(',')); }

    public static void Store(string[] entries)
    {
        var clean = Normalize(entries);
        if (clean.Length > 0) PlayerPrefs.SetString(PurchasesKey, string.Join(",", clean));
        else PlayerPrefs.DeleteKey(PurchasesKey);
    }

    public static int Bought { get { return Load().Length; } }
    public static int Used { get { return Mathf.Max(0, PlayerPrefs.GetInt(UsedKey, 0)); } }
    // Rezes in the inventory.
    public static int Held { get { return Mathf.Max(0, Bought - Used); } }

    // Every pref the Rez inventory owns (tests clear / restore these).
    public static readonly string[] AllKeys = { PurchasesKey, UsedKey };

    // This purchase was already granted on this account (on any device whose inventory has synced here).
    public static bool WasGranted(string token)
    {
        string id = IapDustLedger.IdOf(token);
        return id.Length > 0 && Array.IndexOf(Load(), id) >= 0;
    }

    // RezPurchase.Handle: records the purchase (the caller saves). Idempotent per token; true when it added a Rez.
    public static bool Record(string token)
    {
        string id = IapDustLedger.IdOf(token);
        if (id.Length == 0) return false;
        var list = new List<string>(Load());
        if (list.Contains(id)) return false;
        list.Add(id);
        Store(list.ToArray());
        return true;
    }

    // Spends one Rez and saves at once. False when none is held (nothing changes).
    public static bool TryConsume()
    {
        if (Held <= 0) return false;
        PlayerPrefs.SetInt(UsedKey, Used + 1);
        PrefsSaver.SaveNow();
        RaiseChanged();
        return true;
    }

    // "REZ x2" / "NONE": what the Shop and the offer card show for the inventory.
    public static string HeldLabel(int held) { return held > 0 ? "x" + held : "NONE"; }
}
