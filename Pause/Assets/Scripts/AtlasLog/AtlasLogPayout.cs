using System.Collections.Generic;

// The star dust an Atlas Log entry pays the first time it is discovered. ONE table, here, so the numbers are easy to
// tune and to audit. Every payout is between Min (5) and Max (25 = super rare); normal entries scale 5..15 by
// rarity / tier, and only the SuperRare ids pay Max. The Log entries pay 5 too (paid by AtlasLog.PaySweep).
//
//   kind                              pays
//   --------------------------------  -----------------------------------------------------------
//   Atoms: star dust, medium, bright 5
//   Atoms: blue, red                  8
//   Atoms: green, violet              10
//   Atoms: magnetic                   12
//   Atoms: shot atoms, drone cores,
//          the three heart layers     5   (like every atom: they wait for COLLECT)
//   Hazards: rocks                    5   (incl. Space's four falling hazard-rock types: no roster def, the same Rock payout)
//   Hazards: mines                    5 + world / 2   (Space 5 ... Desert 8)
//   Enemies (roster)                  5 + world index (Space 5 ... Desert 11); enemies, elites and bosses wait for COLLECT
//   Elites                            12
//   Bosses                            15
//   Worlds: Deep Space                5
//   Worlds: the other worlds          10
//   Worlds: the wormhole portal       8
//   Ships                             10
//   Log: Pilot's Log, Wormhole Gift,
//        Last Stand (first replay kept) 5
//   Combos (atomic fusions): pairs    8
//   Combos: triples (Singularity)     15
//   Music: a world / credits theme    5
//   Music: a boss track               8   (songs wait for COLLECT, once per season: SongPayId)
//   Backdrops (one per world variant) 5
//   SUPER RARE (25): the last world's boss, and the Paragon ship.
//
// Payment itself lives in Atlas Log (first discovery, and the one-time back-pay for older saves).
public static class AtlasLogPayout
{
    public const int Min = 5, Max = 25;

    public const int Atom = 5, ShieldRedAtom = 8, RepairCapacitorAtom = 10, MagnetAtom = 12;
    public const int Rock = 5, MineBase = 5, EnemyBase = 5;
    public const int Elite = 12, Boss = 15;
    public const int SpaceWorld = 5, OtherWorld = 10, Portal = 8;
    public const int Ship = 10, SuperRare = 25;
    public const int LogEntry = 5, FusionPair = 8, FusionTriple = 15, Track = 5, BossTrack = 8, Backdrop = 5;

    // Paid-list ids of the things that are not AtlasLogEntry rows (they share AtlasLog.PaidKey, so one guard covers all).
    public const string FusionPrefix = "fusion_";
    public static string FusionPayId(FusionDef f) { return FusionPrefix + f.key; }

    // A song's mark in AtlasLog.PaidKey is its track id tagged with the season it was collected in
    // ("music_world_ember@s2"). Songs re-lock with each season reset (Season2Migration.ResetAtlasLog clears the heard set),
    // so a song heard again in a new season waits for COLLECT once more, and its tagged mark (unioned like every paid
    // id in cloud merges) stops it paying twice within the season.
    //
    // LEGACY MARKS. A bare track id (no tag) carries no season, so the saved progress itself decides, cloud copy included:
    //   * a bare mark counts as LegacySongSeason's (Season 2: paid, never again this season) ...
    //   * ... unless the save also carries that song's SEASON 1 PROOF, "<track>@s1": then the bare mark is the Season 1
    //     payment, and the song is collectable once in Season 2 (its "@s2" mark then settles it).
    // The proof is written where a Season 1 save becomes a Season 2 one, the only moment every bare mark is known to
    // be Season 1's (Season2Migration.ResetAtlasLog, on the snapshot), and from a device's Season 1 backup while it still
    // has one (AtlasLog.SettleSongMarks). A save that never had Season 1 progress gets its bare marks tagged "@s2" outright
    // (SettleNeverSeason1). Every mark is a paid id like any other: unioned by the cloud merge, never removed, so the
    // rule gives the same answer on every device, on every load. What cannot be proven stays paid: nothing pays twice.
    public const string SongSeasonTag = "@s";
    public const int LegacySongSeason = 2;
    public static string SongPayId(string trackId) { return SongPayId(trackId, SeasonConfig.CurrentSeason); }
    public static string SongPayId(string trackId, int season) { return trackId + SongSeasonTag + season; }

    public static bool IsSongId(string id) { return id != null && id.StartsWith("music_", System.StringComparison.Ordinal); }
    // A legacy (untagged) song mark.
    public static bool IsBareSongMark(string id) { return IsSongId(id) && id.IndexOf(SongSeasonTag, System.StringComparison.Ordinal) < 0; }

    // Was `trackId` paid in `season`, by the marks in `paid`?
    public static bool SongPaid(System.Collections.Generic.ICollection<string> paid, string trackId, int season)
    {
        if (paid == null || trackId == null) return false;
        if (paid.Contains(SongPayId(trackId, season))) return true;
        return season == LegacySongSeason && paid.Contains(trackId) && !paid.Contains(SongPayId(trackId, 1));
    }

    // `s1Paid` is a SEASON 1 save's paid list: its bare song marks get their Season 1 proof in `paid`. True if any was added.
    public static bool AddSeason1Proof(System.Collections.Generic.ISet<string> paid, System.Collections.Generic.IEnumerable<string> s1Paid)
    {
        bool changed = false;
        if (paid == null || s1Paid == null) return false;
        foreach (string id in new System.Collections.Generic.List<string>(s1Paid))
            if (IsBareSongMark(id)) changed |= paid.Add(SongPayId(id, 1));
        return changed;
    }

    // `paid` belongs to a Season 2 save that NEVER had Season 1 progress: every bare song mark in it was written in
    // Season 2, and is tagged so (a proof arriving later from another history of the account cannot reopen it).
    public static bool SettleNeverSeason1(System.Collections.Generic.ISet<string> paid)
    {
        bool changed = false;
        if (paid == null) return false;
        foreach (string id in new System.Collections.Generic.List<string>(paid))
            if (IsBareSongMark(id) && !paid.Contains(SongPayId(id, 1))) changed |= paid.Add(SongPayId(id, LegacySongSeason));
        return changed;
    }

    // Star dust for a non-entry find: a combo ("fusion_bloom"), a music track ("music_..."), a backdrop ("bd_...").
    // 0 for anything else (unknown / future ids, the always-open atlas log theme).
    public static int ForExtra(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        if (id.StartsWith(FusionPrefix, System.StringComparison.Ordinal))
        {
            var f = AtomFusionTable.FindKey(id.Substring(FusionPrefix.Length));
            return f == null ? 0 : f.Triple ? FusionTriple : FusionPair;
        }
        if (id.StartsWith("music_", System.StringComparison.Ordinal))
        {
            if (id == AtlasLogMusic.ThemeId || AtlasLogMusic.Find(id) == null) return 0;
            return id.StartsWith("music_boss_", System.StringComparison.Ordinal) ? BossTrack : Track;
        }
        if (id.StartsWith(AtlasLogBackdrops.Prefix, System.StringComparison.Ordinal)) return AtlasLogBackdrops.Find(id) == null ? 0 : Backdrop;
        return 0;
    }

    // The few entries that pay SuperRare. The last boss is the one of the highest world.
    public static IEnumerable<string> SuperRareIds
    {
        get
        {
            BossDef last = null;
            foreach (var b in BossCatalog.All) if (b.WorldIndex <= WorldManager.LastLiveWorld && (last == null || b.WorldIndex > last.WorldIndex)) last = b;   // (the last LIVE world's boss)
            if (last != null) yield return last.id;
            yield return AtlasLogCatalogue.ShipPrefix + "Paragon";
        }
    }

    public static bool IsSuperRare(AtlasLogEntry entry)
    {
        if (entry == null) return false;
        foreach (string id in SuperRareIds) if (id == entry.id) return true;
        return false;
    }

    // Star dust for the entry (0 for null).
    public static int For(AtlasLogEntry entry)
    {
        if (entry == null) return 0;
        if (entry.category == AtlasLogCategory.Log) return LogEntry;
        if (IsSuperRare(entry)) return SuperRare;
        string id = entry.id;
        switch (entry.category)
        {
            case AtlasLogCategory.Atoms:
                if (id == "atom_blue" || id == "atom_red") return ShieldRedAtom;
                if (id == "atom_green" || id == AtlasLogCatalogue.VioletAtomId) return RepairCapacitorAtom;
                if (id == AtlasLogCatalogue.MagnetAtomId) return MagnetAtom;
                return Atom;
            case AtlasLogCategory.Worlds:
                if (id == AtlasLogCatalogue.PortalId) return Portal;
                return id == AtlasLogCatalogue.WorldIds[0] ? SpaceWorld : OtherWorld;
            case AtlasLogCategory.Ships:
                return Ship;
            case AtlasLogCategory.Hazards:
            {
                var def = EnemyRoster.FindByAtlasLogId(id);
                return def != null && def.role == EnemyRole.Mine ? MineBase + def.world / 2 : Rock;
            }
            case AtlasLogCategory.Enemies:
            {
                if (BossCatalog.Find(id) != null) return Boss;
                if (EliteCatalog.FindByAtlasLogId(id) != null) return Elite;
                var def = EnemyRoster.FindByAtlasLogId(id);
                return EnemyBase + (def != null ? def.world : 0);
            }
        }
        return Min;
    }

    public static int For(string id) { return For(AtlasLog.Find(id)); }
}
