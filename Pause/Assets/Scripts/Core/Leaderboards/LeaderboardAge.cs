using System;

// How long ago a shared-board row's best was set, as the tiny chip on the row's run line ("TODAY", "3D", "1Y").
//
// The age comes from the document's `updatedAt` (SharedDoc.updatedAtMs -> LeaderboardEntry.updatedAtMs). The game
// writes a player's document only when something on it improves (a better best, a tie that adds missing run details,
// an old-shape rewrite, or the first write of a new season: SharedBoardMerge.Apply), never after a run that changes
// nothing, so the age means "best set N days ago", not "last played". The website (hapticgate-site,
// pause/leaderboard.js ageLabel) shows the same labels.
//
//   days = floor((now - updatedAt) / 1 day)
//   0 -> TODAY, 1 .. 364 -> "<days>D", 365 and up -> whole years "<years>Y"
//   no time (0: native boards, a row without updatedAt), or more than a day in the future -> null (no chip)
//   a little in the future (clock skew, under a day) -> TODAY
public static class LeaderboardAge
{
    public const long DayMs = 86400000L;
    public const string Today = "TODAY";

    static Func<long> clock;

    // Epoch milliseconds (UTC) the chips are measured against. Tests fix it with OverrideClockForTests.
    public static long NowMs { get { return clock != null ? clock() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); } }

    // A fixed clock for tests; null restores the system clock.
    public static void OverrideClockForTests(Func<long> nowMs) { clock = nowMs; }

    // Whole days since `updatedAtMs` (0 for under a day or a little in the future), or -1 when there is no usable time.
    public static long Days(long updatedAtMs, long nowMs)
    {
        if (updatedAtMs <= 0 || nowMs <= 0) return -1;
        long diff = nowMs - updatedAtMs;
        if (diff < -DayMs) return -1;
        return diff <= 0 ? 0 : diff / DayMs;
    }

    // The chip's text, or null for no chip.
    public static string Label(long updatedAtMs, long nowMs)
    {
        long days = Days(updatedAtMs, nowMs);
        if (days < 0) return null;
        if (days == 0) return Today;
        if (days < 365) return days + "D";
        return (days / 365) + "Y";
    }

    public static string Label(long updatedAtMs) { return Label(updatedAtMs, NowMs); }
}
