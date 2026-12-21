using System.Globalization;

// What one row of the full-screen leaderboard (LeaderboardFullView) says, worked out from a shared board row with no
// UI: every number broken out under its own label, a dash where the row does not know it. Kept apart from the view so
// EditMode tests can check the words without building a canvas.
public struct LeaderboardFullRow
{
    public const string Dash = LeaderboardPanel.Dash;

    public string rank;        // "#12", or "#--" when off the pages with no known rank
    public string name;
    public string platform;    // "android" / "ios" / "" (the mark beside the name)
    public string season;      // "S1" on a row from a past season, else null (no badge)
    public int seasonNumber;   // the row's season (1, 2 ...), 0 = not stated
    public string score, dust, worlds, rounds;
    public int ship, skin;     // ship 0 = unknown (a dash in the ship cell)
    public string hearts;      // start / end hearts: "4 / 2", "4 / -" when the end is unknown, "-" when nothing is
    public string pauses;
    public string level;       // the highest run LEVEL (HUD LV) the player reached: "12", or a dash when the row does not know it
    public int powerUps;       // LeaderboardRunTag.Power* bits (the Power-Ups table), 0 = none
    public string powerText;   // the boosters used, spelled out ("DUST x2 + CLEAR"), "-" when none
    public string updated;     // "SEEN TODAY", "SEEN 3D", "SEEN 1Y", or "-" when the row has no time
    public bool mine;

    // `season`: the season viewed (SeasonConfig.BoardSeason, or the archive's); a row from an earlier one is badged.
    public static LeaderboardFullRow From(LeaderboardEntry e, SharedTable table, int season = SeasonConfig.BoardSeason)
    {
        var r = new LeaderboardFullRow();
        r.rank = LeaderboardPanel.RankForms(e.rank)[0];
        r.name = string.IsNullOrEmpty(e.playerName) ? "PILOT" : e.playerName.ToUpperInvariant();
        r.platform = e.platform ?? "";
        r.season = LeaderboardPanel.PastSeason(e, season) ? SeasonConfig.SeasonTag(e.season) : null;
        r.seasonNumber = e.season;
        r.score = e.hasScore && e.runScore > 0 ? LeaderboardBoards.FormatScore(e.runScore) : Dash;
        r.dust = e.hasRunStats && e.starDustHundredths > 0 ? Whole(e.starDustHundredths / 100L) : Dash;
        r.worlds = e.hasRunStats && e.worlds >= 0 ? Whole(e.worlds) : Dash;
        r.rounds = e.hasRounds && e.rounds >= 0 ? Whole(e.rounds) : Dash;
        r.ship = ShipHullArt.Has(e.startShip) ? e.startShip : 0;
        r.skin = e.startSkin;
        string start = e.startHearts > 0 ? e.startHearts.ToString(CultureInfo.InvariantCulture) : Dash;
        string end = e.hasEnd && e.endHearts >= 0 ? e.endHearts.ToString(CultureInfo.InvariantCulture) : Dash;
        r.hearts = start == Dash && end == Dash ? Dash : start + " / " + end;
        r.pauses = e.hasPauses ? Whole(System.Math.Max(0, System.Math.Min(e.pauses, LeaderboardRunTag.MostPauses))) : Dash;
        r.level = e.level > 0 ? Whole(e.level) : Dash;
        r.powerUps = table == SharedTable.Power ? e.powerUps & LeaderboardRunTag.PowerAll : 0;
        string power = r.powerUps != 0 ? LeaderboardRunTag.PowerUpLabel(r.powerUps) : "";
        r.powerText = string.IsNullOrEmpty(power) ? Dash : power;
        r.updated = Updated(e.ActivityMs);
        r.mine = e.isLocalPlayer;
        return r;
    }

    // The player's last login (LeaderboardEntry.ActivityMs: the row's `lastSeen`, else when it was last updated):
    // "SEEN TODAY", "SEEN 3D", "SEEN 62D", "SEEN 2Y"; a dash with no usable time. No "AGO": "SEEN 62D AGO" wrapped to two lines in the
    // 150-unit column (phone and Flip 7 cover), "SEEN 62D" fits on one.
    public const string SeenToday = "SEEN TODAY";
    public static string Updated(long activityMs)
    {
        string age = LeaderboardAge.Label(activityMs);
        if (age == null) return Dash;
        return age == LeaderboardAge.Today ? SeenToday : "SEEN " + age;
    }

    static string Whole(long v) { return v.ToString("N0", CultureInfo.InvariantCulture); }
}
