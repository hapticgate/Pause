using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The star dust each player bought with real money (SupportPurchase packs, Google Play and App Store), kept so a
// later season reset can give that dust back at 100% (SeasonRefund, Season2Migration "FUTURE RESETS").
//
// It is a SET of granted purchases, one entry per purchase, and both totals are derived from it:
//   entry              "<id>:<dust>:<season>"   id = the first 16 hex digits of SHA-256(purchase token / App Store
//                      transaction id), dust = the pack's dust, season = SeasonConfig.CurrentSeason at the grant
//   iapDustLifetime    the sum of every entry's dust
//   iapDustSinceReset  the sum of the entries whose season is at or after iapResetSeason (the season of the last
//                      season reset: Season2Migration.ResetToStock sets it, so a reset zeroes it and keeps the lifetime)
// A purchase token and a transaction id are the same on every device of the account, so the cloud merge is a set
// union (ProgressMerge): a purchase seen on two devices is one entry, and an entry is never dropped. iapResetSeason
// is merged by max. The entry is written in the SAME save as the dust (SupportPurchase.Handle), so a crash, a retried
// consume, a replayed token or a restore can neither count it twice nor miss it.
//
// Privacy: the id is a hash of the store's own receipt id, and the amount is the pack's; nothing about the player.
// Not counted: the pre-registration reward (a free gift, not real money) and developer-mode simulated purchases.
// Purchases granted before this ledger existed are not in it and cannot be recovered on the device.
public static class IapDustLedger
{
    // PlayerPrefs (synced: ProgressSnapshot.iapDustPurchases / iapResetSeason).
    public const string PurchasesKey = "iapDustPurchases";
    public const string ResetSeasonKey = "iapDustResetSeason";

    // Guards the cloud blob against a corrupt pref (4,096 purchases is far beyond any real player).
    public const int MaxEntries = 4096;
    const string SimulatedPrefix = "simulated-";

    // ---------------------------------------------------------------- pure (snapshot / tests)

    public static string IdOf(string token)
    {
        if (string.IsNullOrEmpty(token)) return "";
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
            var sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
            return sb.ToString();
        }
    }

    public static string Entry(string id, int dust, int season) { return id + ":" + dust + ":" + season; }

    public static bool TryParseEntry(string entry, out string id, out int dust, out int season)
    {
        id = ""; dust = 0; season = 0;
        if (string.IsNullOrEmpty(entry)) return false;
        string[] f = entry.Trim().Split(':');
        if (f.Length != 3 || f[0].Length == 0) return false;
        if (!int.TryParse(f[1], out dust) || !int.TryParse(f[2], out season) || dust <= 0) return false;
        id = f[0];
        return true;
    }

    // One entry per id (a duplicate id keeps the ordinal-smallest entry, so the result does not depend on the merge
    // order), malformed entries dropped, sorted, capped.
    public static string[] Normalize(IEnumerable<string> entries)
    {
        var byId = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (entries != null)
            foreach (string raw in entries)
            {
                string id; int dust, season;
                if (!TryParseEntry(raw, out id, out dust, out season)) continue;
                string clean = Entry(id, dust, season);
                string have;
                if (!byId.TryGetValue(id, out have) || string.CompareOrdinal(clean, have) < 0) byId[id] = clean;
            }
        var list = new List<string>(byId.Values);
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

    public static long Lifetime(string[] entries)
    {
        long total = 0;
        foreach (string e in Normalize(entries))
        {
            string id; int dust, season;
            if (TryParseEntry(e, out id, out dust, out season)) total += dust;
        }
        return total;
    }

    public static long SinceReset(string[] entries, int resetSeason)
    {
        long total = 0;
        foreach (string e in Normalize(entries))
        {
            string id; int dust, season;
            if (TryParseEntry(e, out id, out dust, out season) && season >= resetSeason) total += dust;
        }
        return total;
    }

    public static bool ContainsId(string[] entries, string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (string e in entries ?? new string[0])
            if (e != null && e.StartsWith(id + ":", StringComparison.Ordinal)) return true;
        return false;
    }

    // ---------------------------------------------------------------- device (PlayerPrefs)

    public static string[] Load() { return Normalize(PlayerPrefs.GetString(PurchasesKey, "").Split(',')); }

    public static void Store(string[] entries)
    {
        var clean = Normalize(entries);
        if (clean.Length > 0) PlayerPrefs.SetString(PurchasesKey, string.Join(",", clean));
        else PlayerPrefs.DeleteKey(PurchasesKey);
    }

    public static int ResetSeason { get { return PlayerPrefs.GetInt(ResetSeasonKey, 0); } }

    public static long LifetimeDust { get { return Lifetime(Load()); } }
    public static long SinceResetDust { get { return SinceReset(Load(), ResetSeason); } }

    public static bool Counts(string token)
    {
        return !string.IsNullOrEmpty(token) && !token.StartsWith(SimulatedPrefix, StringComparison.Ordinal);
    }

    // This purchase was already granted on this account (on any device whose ledger has synced here).
    public static bool WasGranted(string token)
    {
        return Counts(token) && ContainsId(Load(), IdOf(token));
    }

    // SupportPurchase.Handle, inside the grant's save (the caller saves). Idempotent per token. Returns true when a
    // new entry was added.
    public static bool Record(string token, int dust)
    {
        if (!Counts(token) || dust <= 0) return false;
        var entries = Load();
        string id = IdOf(token);
        if (ContainsId(entries, id)) return false;
        var list = new List<string>(entries) { Entry(id, dust, SeasonConfig.CurrentSeason) };
        Store(list.ToArray());
        return true;
    }
}

// What a season reset refunds when real-money dust is known (IapDustLedger): the dust bought since the last reset
// comes back in full, up to what was spent, and the rest of the spend at the season's normal rate (rounded down).
// Season 2 does NOT use this (its 65% refund predates the ledger); the next reset should call it with
// SpentOf(save).Total, the save's iapDustSinceReset and SeasonConfig.RefundPercent.
public static class SeasonRefund
{
    public static long Compute(long spent, long iapSinceReset, int ratePercent)
    {
        if (spent <= 0) return 0;
        long full = Math.Min(spent, Math.Max(0L, iapSinceReset));
        long rest = spent - full;
        long rate = Math.Max(0, Math.Min(100, ratePercent));
        return full + rest * rate / 100;
    }
}
