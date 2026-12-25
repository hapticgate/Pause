using System;
using UnityEngine;

// The shared (Firebase) leaderboard's data model. See docs/shared-leaderboard.md.
//
// Two tables, Main and Power-Ups. ONE document, so ONE row, per player per table (id = the player's Firebase
// uid): the player's three personal bests (score, dust, worlds; each may come from a different run) plus the
// loadout/end details of one run (`run`: the best-SCORE run, falling back to the dust run, then the worlds run).
// The SCORE / DUST / WORLDS tabs only change the ORDER of the same rows (orderBy on one top-level number).
// A best of 0 means "none / unknown" and is shown as a dash (worlds 0 is a real, shown 0).
public enum SharedTable { Main, Power }

public enum SharedColumn { Score, Dust, Worlds }

// Where the next page of a board starts: just after this row in the sort order (the tab's number, then the
// score, then the document id: the same keys the query orders by, so ties never skip or repeat a player).
public struct SharedCursor
{
    public string uid;
    public long primary;   // the tab's own number (score, dust in hundredths or worlds)
    public long score;     // the row's score, 0 when unknown (the tie-break of the dust and worlds tabs)
    // The row's season: the live view lists this season's rows first, then every older row (SharedBoardLimits.RankGroup),
    // so the cursor says which group it is in.
    public int season;

    public static SharedCursor From(LeaderboardEntry e)
    {
        return new SharedCursor { uid = e.playerId, primary = e.value, score = e.hasScore ? e.runScore : 0, season = e.season };
    }
}

[Serializable]
public struct SharedRun
{
    public long score;       // RunScore.Total, 1 .. 9,999,999,999; 0 = unknown (a native dust/worlds mark with no run score)
    public long dust;        // star dust in hundredths (a Power-Ups run: everything it earned)
    public int worlds;       // total worlds cleared across loops
    public int level;        // the highest run LEVEL (HUD LV) reached; 0 = unknown
    public int ship;         // start ship, 0 = unknown
    public int hearts;       // start hearts, 0 = unknown
    public int endHearts;    // -1 = unknown
    public int pauses;       // -1 = unknown
    public int skin;         // 0 = default
    public int powerUps;     // LeaderboardRunTag.PowerDust / PowerClear bits; 0 on the Main table

    // A run that knows nothing yet (every value unknown; score 0 is "unknown", never a fake 1).
    public static SharedRun Blank()
    {
        return new SharedRun { endHearts = -1, pauses = -1 };
    }

    public bool LoadoutKnown { get { return ship != 0; } }

    public long Metric(SharedColumn column)
    {
        return column == SharedColumn.Score ? score : column == SharedColumn.Dust ? dust : worlds;
    }

    // A finished run, in the units the boards store.
    public static SharedRun From(LeaderboardRunStats run)
    {
        bool powered = run.PoweredUp;
        return new SharedRun
        {
            score = run.score,
            dust = (long)Math.Round(Math.Max(0f, powered ? run.dustEarned : run.starDust) * 100.0),
            worlds = Math.Max(0, run.worldsCleared),
            level = Math.Max(0, Math.Min(SharedBoardLimits.MaxLevel, run.highestLevel)),
            ship = run.startShip,
            hearts = run.startHearts,
            endHearts = run.hasEnd ? run.endHearts : -1,
            pauses = run.hasPauses ? run.endPauses : -1,
            skin = run.startSkin,
            powerUps = powered ? run.powerUps & LeaderboardRunTag.SharedPowerAll : 0,
        };
    }

    // The run behind a native score mark (a board value plus its run tag). What the tag does not say stays unknown.
    // False when the mark can not become a shared run (a Power-Ups mark with no power-up bits).
    public static bool TryFromMark(string boardId, long value, string tag, out SharedRun run)
    {
        run = Blank();
        int ship, hearts, end, pauses, skin, worlds, powerUps;
        long dust, runScore;
        if (!string.IsNullOrEmpty(tag)
            && LeaderboardRunTag.TryParse(tag, out ship, out hearts, out end, out pauses, out skin, out dust, out worlds, out powerUps, out runScore))
        {
            run.ship = ship;
            run.hearts = hearts;
            run.endHearts = end;
            run.pauses = pauses;
            run.skin = skin;
            run.powerUps = powerUps & LeaderboardRunTag.SharedPowerAll;
            if (dust >= 0) run.dust = dust;
            if (worlds >= 0) run.worlds = worlds;
            if (runScore >= 1) run.score = runScore;
        }
        switch (boardId)
        {
            case LeaderboardBoards.TopScore: run.score = Math.Max(1, value); break;
            case LeaderboardBoards.BoostedRuns:
                run.score = Math.Max(1, value);
                if (run.powerUps == 0) return false;
                break;
            default: return false;
        }
        return true;
    }
}

// A player's document: the three personal bests plus the details of one run. A server document is valid when at
// least one best is above 0. The device's pending and submitted records are the same type (pending = candidate
// bests not yet uploaded; a column is "set" when its best is above 0).
[Serializable]
public sealed class SharedDoc
{
    public string name = "";
    public string platform = "";   // SharedBoardLimits.Android / Ios: shown as a small mark on the row
    public long updatedAtMs;
    // The player's last login (`lastSeen` on the server, epoch ms), 0 = the document has none (an older build, or never
    // touched). Written by a full write (the write time) and by SharedLeaderboardService.TouchLastSeen; never by the merge.
    public long lastSeenMs;
    public long score;             // best score, 0 = none/unknown
    public long dust;              // best star dust in hundredths, 0 = none
    public int worlds;             // most worlds cleared, 0 = none
    // The highest run LEVEL (the HUD's LV) any run of the player reached (`level` on the server), 0 = unknown: a row written before the
    // field has none (the panel shows a dash). Not a sortable best: it rides on whatever write carries a best, never lowers inside a
    // season, and a new season starts it again.
    public int level;
    // The details of the best-score run (else the dust run, else the worlds run). Its own score/dust/worlds are
    // not stored on the server; only ship, hearts, endHearts, pauses, skin, powerUps matter.
    public SharedRun run = SharedRun.Blank();
    // Read from an old-shape server document (byScore/byDust/byWorlds). Not on the wire: it only makes the next
    // upload rewrite the document in the new shape.
    public bool legacy;
    // The season that wrote the row (`season` on the server). 0 = not stated: a row written before Season 2 (older
    // builds never send it), which counts as Season 1. The service stamps every upload with SeasonConfig.CurrentSeason.
    public int season;
    // Lifetime rounds played on this table (`rounds` on the server): every finished run routed here, best or not.
    // 0 = none counted yet. hasRounds says the server document carries the field (rows written before it existed
    // have none; the panel shows a dash for those).
    public int rounds;
    public bool hasRounds;
    // An upload overlay only (never on the wire): finished runs this device counted that the server has not taken
    // yet. The merge adds them to the stored count.
    public int newRounds;
    // Set by SharedBoardMerge.Apply on the document it returns: how many of the overlay's newRounds the write carried
    // (0 when nothing was written). Not stored.
    [NonSerialized] public int roundsAdded;

    public int EffectiveSeason { get { return season < 1 ? 1 : season; } }

    public long Metric(SharedColumn c) { return c == SharedColumn.Score ? score : c == SharedColumn.Dust ? dust : worlds; }

    public bool Has(SharedColumn c) { return Metric(c) > 0; }

    public void Clear(SharedColumn c)
    {
        if (c == SharedColumn.Score) score = 0; else if (c == SharedColumn.Dust) dust = 0; else worlds = 0;
        if (IsEmpty) run = SharedRun.Blank();
    }

    public bool IsEmpty { get { return score <= 0 && dust <= 0 && worlds <= 0; } }
    public bool IsFull { get { return !IsEmpty; } }

    public SharedDoc Clone() { return (SharedDoc)MemberwiseClone(); }

    public static readonly SharedColumn[] Columns = { SharedColumn.Score, SharedColumn.Dust, SharedColumn.Worlds };

    // Offers a run: each best takes it when the run beats it. The run details follow the best-score run (score
    // known), else the best-dust run, else the best-worlds run; a tie only fills what the details lack, and a
    // best run that does not know its loadout / end state keeps the details another best run supplied (the
    // fallback "dust run, then worlds run"). Returns whether any best or the details changed.
    public bool Offer(SharedRun r)
    {
        long oldScore = score, oldDust = dust; int oldWorlds = worlds;
        bool changed = false;
        if (r.score > score) { score = r.score; changed = true; }
        if (r.dust > dust) { dust = r.dust; changed = true; }
        if (r.worlds > worlds) { worlds = r.worlds; changed = true; }
        if (r.level > level) { level = r.level; changed = true; }

        // Is this run the one the details should come from, and did it strictly improve that ranking?
        bool lead, strict;
        if (r.score > 0) { lead = r.score >= score; strict = r.score > oldScore; }
        else if (score == 0 && r.dust > 0) { lead = r.dust >= dust; strict = r.dust > oldDust; }
        else if (score == 0 && dust == 0) { lead = r.worlds >= worlds; strict = r.worlds > oldWorlds; }
        else { lead = false; strict = false; }
        bool fallback = !lead && ((r.dust > 0 && r.dust == dust) || (r.worlds > 0 && r.worlds == worlds));

        if (lead || fallback)
        {
            var d = run;
            bool replaceLoadout = lead && strict;
            bool replaceEnd = lead && strict;
            if (r.ship != 0 && (replaceLoadout || d.ship == 0)) { d.ship = r.ship; d.hearts = r.hearts; d.skin = r.skin; }
            if (r.endHearts >= 0 && (replaceEnd || d.endHearts < 0)) d.endHearts = r.endHearts;
            if (r.pauses >= 0 && (replaceEnd || d.pauses < 0)) d.pauses = r.pauses;
            if (r.powerUps != 0 && (replaceLoadout || d.powerUps == 0)) d.powerUps = r.powerUps;
            if (!SameDetails(d, run)) { run = d; changed = true; }
        }
        if (legacy) changed = true;   // an old-shape document is rewritten on the next upload
        return changed;
    }

    static bool SameDetails(SharedRun a, SharedRun b)
    {
        return a.ship == b.ship && a.hearts == b.hearts && a.endHearts == b.endHearts && a.pauses == b.pauses
            && a.skin == b.skin && a.powerUps == b.powerUps;
    }

    // Drops the pending bests a known server document already holds (equal or better). Pending details with
    // nothing left to say go with them.
    public void Prune(SharedDoc known)
    {
        // A level the server does not hold yet keeps the pending record whole: its (lower) bests are harmless, the merge never lowers
        // a stored best, and a record with no best left would count as empty and never be sent.
        if (level > known.level) return;
        level = 0;
        foreach (var c in Columns)
            if (Has(c) && known.Has(c) && Metric(c) <= known.Metric(c)) Clear(c);
    }
}

// What a write against the server document does: the merge a transaction performs. Pure, used by the Firebase
// adapter and the Fake alike.
public static class SharedBoardMerge
{
    // `server` is null when the player has no document yet. `overlay` holds the device's candidate bests, with
    // the details of the run(s) behind them, and the season it is written in (overlay.season). Returns the document
    // to write; `changed` is false when nothing improved (nothing is written).
    //
    // Seasons (firebase/firestore.rules enforces the same):
    //   the server row is from an OLDER season   the first write of the new season replaces it outright, even with a
    //                                            lower score (the player's Season 1 row becomes their Season 2 row)
    //   the same season                          best-of
    //   the server row is from a NEWER season    nothing is written (an old client never clobbers a newer row)
    public static SharedDoc Apply(SharedDoc server, SharedDoc overlay, string name, out bool changed, string platform = SharedBoardLimits.Android)
    {
        int season = overlay.EffectiveSeason;
        changed = false;
        if (server != null && server.EffectiveSeason > season) return Unwritten(server);
        bool newSeason = server != null && server.EffectiveSeason < season;
        var doc = server != null && !newSeason ? server.Clone() : new SharedDoc();
        doc.roundsAdded = 0;
        // Candidate runs rebuilt from the overlay: its bests, with its details attached to whichever it leads.
        var cand = overlay.run;
        cand.score = overlay.score; cand.dust = overlay.dust; cand.worlds = overlay.worlds; cand.level = overlay.level;
        if (doc.Offer(cand)) changed = true;
        if (newSeason && !doc.IsEmpty) changed = true;
        // Rounds are lifetime: never lowered, carried over a season change, and the runs this device counted since its
        // last write are added to what the server holds (a second device's runs are not lost). The device's own view
        // (overlay.rounds) is a floor too, so the result is never below max(local, server).
        int have = server != null ? Math.Max(0, server.rounds) : 0;
        int add = Math.Max(0, overlay.newRounds);
        int want = (int)Math.Min(SharedBoardLimits.MaxRounds, Math.Max((long)have + add, (long)overlay.rounds));
        if (want > have && !doc.IsEmpty) changed = true;   // a rounds-only write (a row still needs a best above 0)
        if (changed)
        {
            doc.name = name ?? ""; doc.platform = platform ?? ""; doc.legacy = false; doc.season = overlay.season;
            doc.rounds = Math.Max(have, want);
            doc.hasRounds = true;
            doc.roundsAdded = add;
        }
        else if (newSeason) return Unwritten(server);   // an empty overlay replaces nothing
        return doc;
    }

    static SharedDoc Unwritten(SharedDoc server)
    {
        var d = server.Clone();
        d.roundsAdded = 0;
        return d;
    }
}
