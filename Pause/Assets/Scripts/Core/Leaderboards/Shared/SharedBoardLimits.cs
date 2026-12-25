using System;

// The bounds the Firestore security rules enforce (firebase/firestore.rules), mirrored in C#. The Fake backend
// applies them so the service is tested against the same walls, and SharedLeaderboardTest checks this mirror
// and the rules against the one vector file firebase/test-vectors.json. Change both together.
public static class SharedBoardLimits
{
    public const int MaxNameLength = 24;
    public const int MinWriteIntervalSeconds = 15;
    public const int MaxListLimit = 25;
    // A login bump (`lastSeen`) must come at least this long after the row's last one (or its `updatedAt`). The game bumps
    // far less often (SharedLeaderboardService.LastSeenIntervalSeconds), so the rules never refuse an honest client.
    public const int MinLastSeenGapSeconds = 3600;
    public const long MaxScore = 9999999999L;
    public const long MaxDust = 999999999L;
    public const int MaxWorlds = 9999;
    public const int MaxShip = 40;
    public const int MaxHearts = 20;
    public const int MaxPauses = 99;
    public const int MaxSkin = 99;
    // The `season` field: absent (an older build, read as Season 1) or 1..MaxSeason.
    public const int MaxSeason = 99;
    // The `rounds` field (lifetime rounds played on the table): absent (an older build, read as 0) or 0..MaxRounds.
    public const int MaxRounds = 9999999;
    // The `level` field (the highest run LEVEL, the HUD's LV, any run reached): absent (an older build, read as 0 = unknown) or 0..MaxLevel.
    // Real runs stop near LV 43 (the XP curve grows x1.35 a level, so the dust cap of MaxDust ends it); the cap leaves room for a curve change.
    public const int MaxLevel = 99;
    public const string Android = "android";
    public const string Ios = "ios";
    // Firebase's sign_in_provider claim for each platform's sign-in (Play Games / Game Center).
    public const string ProviderAndroid = "playgames.google.com";
    public const string ProviderIos = "gc.apple.com";

    public static string ProviderFor(string platform)
    {
        return platform == Android ? ProviderAndroid : platform == Ios ? ProviderIos : "";
    }

    // The platform must be one of the two and match how the player signed in.
    public static bool PlatformOk(string platform, string provider)
    {
        return !string.IsNullOrEmpty(platform) && platform == (provider == ProviderAndroid ? Android : provider == ProviderIos ? Ios : null);
    }

    // Boards are public: get is open, a list needs a limit of 25 or less, signed in or not.
    public static bool AllowList(int limit) { return limit >= 1 && limit <= MaxListLimit; }

    // The collections (SeasonConfig: main / power, the same for every season; each row carries its season).
    public static string Collection(SharedTable table) { return SeasonConfig.SharedCollection(table); }

    // The collection one season's view reads (the live one for SeasonConfig.BoardSeason, else the frozen archive).
    public static string Collection(SharedTable table, int season) { return SeasonConfig.SharedCollection(table, season); }

    // A row belongs to a season's view. The live view (BoardSeason) shows EVERY player's latest row: a row the live season
    // wrote, or the player's older row (Season 2, or Season 1) until their first live-season score replaces it; the
    // panel badges the older ones (LeaderboardPanel.PastSeason). The archive holds whatever was copied into it. Rows are
    // never newer than the build's season, so any existing row is in view.
    public static bool InView(SharedDoc d, int season)
    {
        return d != null;
    }

    // The live view lists the live season's rows first, then every older row (Season 2, Season 1): group 0, group 1. Inside a
    // group the order is the tab's own (number, score, document id). The archive is one group. Ranks run on across both.
    public static int RankGroup(int docSeason, int viewSeason)
    {
        return SeasonConfig.IsArchive(viewSeason) || docSeason == SeasonConfig.BoardSeason ? 0 : 1;
    }

    // A login bump: only `lastSeen` changes and it moves forward by more than the gap (the rules' lastSeenBump).
    public static bool AllowTouch(SharedDoc old, double secondsSinceLastSeen)
    {
        return old != null && secondsSinceLastSeen > MinLastSeenGapSeconds;
    }

    // The top-level number each tab orders by.
    public static string Field(SharedColumn column)
    {
        return column == SharedColumn.Score ? "score" : column == SharedColumn.Dust ? "dust" : "worlds";
    }

    static bool In(long v, long lo, long hi) { return v >= lo && v <= hi; }

    // One candidate run: any value may be unknown (score and dust 0, ship 0, end hearts / pauses -1), but a run
    // must say something.
    public static bool ValidRun(SharedRun r, SharedTable table)
    {
        return In(r.score, 0, MaxScore)
            && In(r.dust, 0, MaxDust)
            && In(r.worlds, 0, MaxWorlds)
            && In(r.level, 0, MaxLevel)
            && (r.score > 0 || r.dust > 0 || r.worlds > 0)
            && ValidDetails(r, table);
    }

    // The run details on the document (`run` map).
    public static bool ValidDetails(SharedRun r, SharedTable table)
    {
        return In(r.ship, 0, MaxShip)
            && In(r.hearts, 0, MaxHearts)
            && In(r.endHearts, -1, MaxHearts)
            && In(r.pauses, -1, MaxPauses)
            && In(r.skin, 0, MaxSkin)
            && (table == SharedTable.Power ? In(r.powerUps, 1, LeaderboardRunTag.SharedPowerAll) : r.powerUps == 0);
    }

    // The new document: three bests (0 = none, at least one above 0) and the run details.
    public static bool ValidDoc(SharedDoc d, SharedTable table, string provider)
    {
        return d != null
            && PlatformOk(d.platform, provider)
            && d.name != null && d.name.Length >= 1 && d.name.Length <= MaxNameLength
            && In(d.score, 0, MaxScore) && In(d.dust, 0, MaxDust) && In(d.worlds, 0, MaxWorlds)
            && (d.score > 0 || d.dust > 0 || d.worlds > 0)
            && In(d.season, 0, MaxSeason)   // 0 = the field is absent
            && In(d.rounds, 0, MaxRounds)   // 0 = none yet, or the field is absent (the rules read absent as 0)
            && In(d.level, 0, MaxLevel)     // 0 = unknown, or the field is absent (the rules read absent as 0)
            && ValidDetails(d.run, table);
    }

    // The season rule of an update: the season never goes down, and a lower best is allowed only when the season goes
    // up (the first write of a new season replaces the old season's row). A write without a season (an older build)
    // is Season 1, so it can never replace a Season 2 row.
    public static bool SeasonOk(SharedDoc n, SharedDoc o)
    {
        return n.EffectiveSeason >= o.EffectiveSeason && (n.EffectiveSeason > o.EffectiveSeason || Improves(n, o));
    }

    // Each best only improves (equal is allowed: a tie may gain details). An old-shape stored document
    // (legacy) was read with its byScore / byDust / byWorlds bests, so the same comparison migrates it.
    public static bool Improves(SharedDoc n, SharedDoc o)
    {
        return n.score >= o.score && n.dust >= o.dust && n.worlds >= o.worlds;
    }

    // Lifetime rounds never go down, in every case (a season-up write included). Absent counts as 0, so an older
    // build that does not send `rounds` may update only a row that holds none (it can never wipe the count).
    public static bool RoundsOk(SharedDoc n, SharedDoc o) { return n.rounds >= o.rounds; }

    // The highest level never goes down inside a season (a season-up write starts it again, like the bests). Absent counts as 0, so an
    // older build that does not send `level` may update only a row that holds none (it can never wipe the level).
    public static bool LevelOk(SharedDoc n, SharedDoc o) { return n.EffectiveSeason > o.EffectiveSeason || n.level >= o.level; }

    public static bool AllowCreate(SharedDoc d, SharedTable table, string provider) { return ValidDoc(d, table, provider); }

    public static bool AllowUpdate(SharedDoc old, SharedDoc d, SharedTable table, double secondsSinceLastWrite, string provider)
    {
        return ValidDoc(d, table, provider) && SeasonOk(d, old) && RoundsOk(d, old) && LevelOk(d, old) && secondsSinceLastWrite > MinWriteIntervalSeconds;
    }

    // The name shown on the row: the platform profile name, control characters dropped, at most 24 characters.
    // An empty one becomes PILOT plus the last four characters of the uid.
    public static string CleanName(string name, string uid)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in name ?? "")
            if (!char.IsControl(ch)) sb.Append(ch);
        string clean = sb.ToString().Trim();
        if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength).TrimEnd();
        if (clean.Length > 0) return clean;
        string tail = string.IsNullOrEmpty(uid) ? "" : uid.Length > 4 ? uid.Substring(uid.Length - 4) : uid;
        return "PILOT" + tail;
    }
}
