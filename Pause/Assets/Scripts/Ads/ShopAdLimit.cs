using System;
using System.Collections.Generic;
using UnityEngine;

// The Shop's WATCH AD (+AdController.ShopAdDust) may be watched MaxPerWindow times in any rolling WindowHours
// (user, 1.3.0: "only allow it to be played twice every 6 hours"). A watch counts only when its dust was paid
// (AdController.PayShop -> Record): an ad closed early or failed costs nothing. The Double Dust offer after a run is
// not limited here.
//
// Saved locally (PlayerPrefs "shopAdWatches": the paid watches' UTC unix seconds, comma-separated, only the ones still
// inside the window are kept). A clock set back so a stored watch sits in the future does not block for longer than
// one window: such a stamp is treated as made now at most, and is saved as that (the first read after the clock went
// back), so the window then runs out with real time instead of staying "just watched" until the clock catches up.
public static class ShopAdLimit
{
    public const int MaxPerWindow = 2;
    public const double WindowHours = 6.0;
    public const string Key = "shopAdWatches";

    // Tests: the clock.
    public static Func<DateTime> Now = () => DateTime.UtcNow;

    static long NowSeconds { get { return (long)(Now().ToUniversalTime() - DateTime.UnixEpoch).TotalSeconds; } }
    static long WindowSeconds { get { return (long)(WindowHours * 3600.0); } }

    // The paid watches still inside the window, oldest first.
    static List<long> Recent()
    {
        var list = new List<long>(MaxPerWindow + 1);
        long now = NowSeconds, w = WindowSeconds;
        string raw = PlayerPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(raw)) return list;
        bool clamped = false;
        foreach (var part in raw.Split(','))
        {
            long t;
            if (!long.TryParse(part, out t)) continue;
            if (t > now) { t = now; clamped = true; }   // (a clock set back: never blocks past one window)
            if (now - t < w) list.Add(t);
        }
        list.Sort();
        if (clamped) PlayerPrefs.SetString(Key, string.Join(",", list));   // ... counted from now on, not from the future stamp
        return list;
    }

    public static int UsedInWindow { get { return Recent().Count; } }
    public static int Left { get { return Math.Max(0, MaxPerWindow - UsedInWindow); } }
    public static bool Available { get { return Left > 0; } }

    // How long until the next watch is allowed (zero when one is allowed now).
    public static TimeSpan NextIn
    {
        get
        {
            var r = Recent();
            if (r.Count < MaxPerWindow) return TimeSpan.Zero;
            long wait = r[r.Count - MaxPerWindow] + WindowSeconds - NowSeconds;
            return TimeSpan.FromSeconds(Math.Max(0, wait));
        }
    }

    // "NEXT IN 3H 12M" / "NEXT IN 12M" for the Shop button while the limit is reached.
    public static string NextInLabel()
    {
        var t = NextIn;
        int h = (int)t.TotalHours, m = Math.Max(1, (int)Math.Ceiling(t.TotalMinutes - h * 60));
        if (m == 60) { h++; m = 0; }
        return h > 0 ? "NEXT IN " + h + "H " + m + "M" : "NEXT IN " + m + "M";
    }

    // A watch was paid.
    public static void Record()
    {
        var r = Recent();
        r.Add(NowSeconds);
        while (r.Count > MaxPerWindow) r.RemoveAt(0);
        PlayerPrefs.SetString(Key, string.Join(",", r));
        PlayerPrefs.Save();
    }

    public static void ResetForTests() { PlayerPrefs.DeleteKey(Key); Now = () => DateTime.UtcNow; }
}
