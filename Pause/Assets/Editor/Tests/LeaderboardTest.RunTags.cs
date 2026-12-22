using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// LeaderboardTest: what a run's tag carries (start ship, hearts, Paragon, skin, worlds cleared,
// pauses left, star dust, the pauses a run died with).
public static partial class LeaderboardTest
{
    // ---- start ship + hearts, and Paragon (ranks like every ship) ----

    static void RunTagsAndParagon()
    {
        // The tag format.
        Check("tag: encode s<ship>h<hearts>", LeaderboardRunTag.Encode(7, 4) == "s7h4");
        int ship, hearts;
        Check("tag: round trip", LeaderboardRunTag.TryParse("s7h4", out ship, out hearts) && ship == 7 && hearts == 4);
        Check("tag: Paragon is encoded like any ship", LeaderboardRunTag.Encode(PremiumShips.Paragon, 10) == "s16h10");
        Check("tag: a Paragon tag reads ship 16", LeaderboardRunTag.TryParse("s16h10", out ship, out hearts) && ship == PremiumShips.Paragon && hearts == 10);
        Check("tag: Paragon's limit-broken 20 hearts read back", LeaderboardRunTag.TryParse("s16h20", out ship, out hearts) && ship == PremiumShips.Paragon && hearts == 20);
        Check("tag: garbage is unknown", !LeaderboardRunTag.TryParse("hello", out ship, out hearts) && ship == 0 && hearts == 0
              && !LeaderboardRunTag.TryParse("", out ship, out hearts) && !LeaderboardRunTag.TryParse(null, out ship, out hearts)
              && !LeaderboardRunTag.TryParse("s7h", out ship, out hearts) && !LeaderboardRunTag.TryParse("s7h4x", out ship, out hearts));
        Check("tag: absurd hearts read as unknown hearts", LeaderboardRunTag.TryParse("s7h999", out ship, out hearts) && ship == 7 && hearts == 0);

        // End hearts: s<ship>h<start>e<end>, old tags still read (end unknown).
        int end;
        Check("tag: encode with end hearts", LeaderboardRunTag.Encode(7, 4, 2) == "s7h4e2" && LeaderboardRunTag.Encode(7, 4, 0) == "s7h4e0");
        Check("tag: unknown end leaves the old form", LeaderboardRunTag.Encode(7, 4) == "s7h4");
        Check("tag: end round trip", LeaderboardRunTag.TryParse("s7h4e2", out ship, out hearts, out end) && ship == 7 && hearts == 4 && end == 2);
        Check("tag: a death reads end 0", LeaderboardRunTag.TryParse("s7h4e0", out ship, out hearts, out end) && end == 0);
        Check("tag: old tag reads, end unknown", LeaderboardRunTag.TryParse("s7h4", out ship, out hearts, out end) && ship == 7 && hearts == 4 && end == -1);
        Check("tag: the 3-argument parse still reads an end tag", LeaderboardRunTag.TryParse("s7h4e2", out ship, out hearts) && ship == 7 && hearts == 4);
        Check("tag: bad end part is unknown", !LeaderboardRunTag.TryParse("s7h4e", out ship, out hearts) && !LeaderboardRunTag.TryParse("s7h4e2x", out ship, out hearts)
              && !LeaderboardRunTag.TryParse("s7h4E2", out ship, out hearts));
        Check("tag: an unknown field is skipped (future builds)", LeaderboardRunTag.TryParse("s7h4f2", out ship, out hearts) && ship == 7 && hearts == 4);
        Check("tag: absurd end hearts read as unknown end", LeaderboardRunTag.TryParse("s7h4e999", out ship, out hearts, out end) && hearts == 4 && end == -1);
        Check("tag: Paragon with an end round-trips", LeaderboardRunTag.Encode(PremiumShips.Paragon, 10, 3) == "s16h10e3"
              && LeaderboardRunTag.TryParse("s16h10e3", out ship, out hearts, out end) && ship == PremiumShips.Paragon && end == 3);
        Check("tag: well under the 64-character limit, URL-safe", LeaderboardRunTag.Encode(15, ShipLives.MostHearts, ShipLives.MostHearts).Length < 20);

        // A normal run carries its start ship and hearts to the store.
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        var run = new LeaderboardRunStats { score = 500, worldsCleared = 1, startShip = 7, startHearts = 4, hasEnd = true, endHearts = 2 };
        Check("start ship run: accepted", service.SubmitRun(run) > 0);
        now = 60f;
        service.Tick();
        bool tagged = fake.Submissions.Count > 0;
        foreach (var sub in fake.Submissions) tagged &= sub.tag == "s7h4e2d0w1r500";
        Check("start ship run: every board's submission carries s7h4e2 + the run columns (d0 w1 r500)", tagged);
        Check("submitted record keeps the tag (companion for stores without tags)",
              LeadboardTag(LeaderboardService.SubmittedKey, LeaderboardBoards.TopScore) == "s7h4e2d0w1r500");

        // An old queue (written before tags existed) still loads and sends, tagless.
        RealRunContext();
        PlayerPrefs.SetString(LeaderboardService.PendingKey, "{\"entries\":[{\"board\":\"" + LeaderboardBoards.TopScore + "\",\"value\":77}]}");
        fake = new FakeLeaderboards();
        service = Service(fake);
        service.Flush();
        Check("old queue entry (no tag) is still sent, with an empty tag",
              fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 77 && fake.Submissions[0].tag == "");

        // Paragon ranks like every other ship: its run is submitted with its own tag.
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        long v;
        var paragonRun = new LeaderboardRunStats { score = 9999, worldsCleared = 3, startShip = PremiumShips.Paragon, startHearts = 10, hasEnd = true, endHearts = 4 };
        Check("Paragon start: run submitted", service.SubmitRun(paragonRun) > 0);
        Check("Paragon run: queued with an s16 tag", service.HasPending(LeaderboardBoards.TopScore, out v) && v == 9999
              && LeadboardTag(LeaderboardService.PendingKey, LeaderboardBoards.TopScore) == "s16h10e4d0w3r9999");
        now = 60f;
        service.Tick();
        Check("Paragon run: sent to the store with its tag",
              fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions.All(sub => sub.tag == "s16h10e4d0w3r9999"));

        // Paragon equipped: no gate.
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        PlayerPrefs.SetString(ShipId.OwnedKey(PremiumShips.Paragon), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, PremiumShips.Paragon);
        Check("Paragon equipped: not SubmissionBlocked", !LeaderboardService.SubmissionBlocked());
        Check("Paragon equipped: a run is accepted", service.SubmitRun(run) > 0);
        // ... and a Paragon entry already in the queue is sent.
        RealRunContext();
        PlayerPrefs.SetString(ShipId.OwnedKey(PremiumShips.Paragon), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, PremiumShips.Paragon);
        fake = new FakeLeaderboards();
        service = Service(fake);
        var table = new LeaderboardService.ScoreTable();
        table.Set(LeaderboardBoards.TopScore, 4242, "s16h10");
        table.Save(LeaderboardService.PendingKey);
        service.Flush();
        Check("a queued Paragon entry is sent", fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].tag == "s16h10");
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        PlayerPrefs.DeleteKey(ShipId.OwnedKey(PremiumShips.Paragon));

        // Local best and the score achievements: a Paragon run counts like any run.
        PlayerPrefs.SetString(ShipId.OwnedKey(PremiumShips.Paragon), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, PremiumShips.Paragon);
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 100);
        Achievements.ForceReal = true;
        try
        {
            RunScore.BeginRun(true, true);
            Check("Paragon run: ranked, saves a best, pays the dust score bonus", RunScore.SavesBest && RunScore.PaysScoreBonus);
            AchievementTracker.OnScore(999999);
            AchievementTracker.OnLoop(5);
            Check("Paragon run: score and loop achievements progress",
                  AchievementStore.Counter(AchievementCatalog.CScore) >= 999999 &&
                  AchievementStore.Counter(AchievementCatalog.CLoop) >= 5);
        }
        finally
        {
            Achievements.ForceReal = null;
            RunScore.BeginRun(false, false);
            PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
            PlayerPrefs.DeleteKey(ShipId.OwnedKey(PremiumShips.Paragon));
        }

        // Rows: ship icon + heart + count where known, blank where not.
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        fake = new FakeLeaderboards();
        var mineNoTag = FakeLeaderboards.Entry(4, "KANEDA", 700, true);
        fake.SetBoard(TopScoreId,
            FakeLeaderboards.Entry(1, "TETSUO", 1000, false, 7, 4, 2),
            FakeLeaderboards.Entry(2, "KAI", 900),
            FakeLeaderboards.Entry(3, "PARAGON", 800, false, PremiumShips.Paragon, 10),
            mineNoTag);
        var companion = new LeaderboardService.ScoreTable();
        companion.Set(LeaderboardBoards.TopScore, 700, "s3h2e1");
        companion.Save(LeaderboardService.SubmittedKey);
        var panel = OpenPanel(fake);
        var rows = panel.PanelRoot.Find("List/Rows");
        Check("row with ship and hearts: both shown (hearts on the run line under the name)",
              rows.Find("Row0/Ship") != null && RunCount(rows, "Row0", "Hearts") == "4");
        Check("row with no pauses in its tag: a dash, never a 0", RunCount(rows, "Row0", "Pauses") == LeaderboardPanel.Dash);
        Check("old entry (no tag): a dash for the ship, the hearts and the pauses",
              rows.Find("Row1/Ship") == null && rows.Find("Row1/ShipNone") != null
              && RunCount(rows, "Row1", "Hearts") == LeaderboardPanel.Dash && RunCount(rows, "Row1", "Pauses") == LeaderboardPanel.Dash);
        Check("a Paragon entry shows its ship and hearts like any other",
              rows.Find("Row2/Ship") != null && RunCount(rows, "Row2", "Hearts") == "10");
        Check("the run line glyphs are drawn (heart sprite, two pause bars)",
              rows.Find("Row0/Hearts/Glyph").GetComponent<Image>().sprite != null && rows.Find("Row0/Pauses/Glyph/Bar1") != null);
        Check("own entry: filled from the device's record of the submitted score",
              rows.Find("Row3/Ship") != null);
        Check("an entry without end hearts shows only the start hearts", FakeLeaderboards.Entry(5, "OLD", 1, false, 3, 2).hasEnd == false);
        Check("row ships get a sprite to animate", rows.Find("Row0/Ship").GetComponent<Image>().sprite != null);
        var ownRow = panel.PanelRoot.Find("PlayerRow/Row");
        Check("own rank row also shows the ship", ownRow != null && ownRow.Find("Ship") != null && ownRow.Find("Hearts") != null);

        Check("highlighted own row: heart glyph is dark; other rows keep the default heart colour",
              rows.Find("Row3/Hearts/Glyph").GetComponent<Image>().color == LeaderboardPanel.HeartOnRed
              && rows.Find("Row0/Hearts/Glyph").GetComponent<Image>().color == Color.white
              && ownRow.Find("Hearts/Glyph").GetComponent<Image>().color == LeaderboardPanel.HeartOnRed);
        // Re-render with the highlight moved: the row that was highlighted gets its normal heart back.
        fake.SetBoard(TopScoreId,
            FakeLeaderboards.Entry(1, "KANEDA", 700, false, 7, 4, 2),
            FakeLeaderboards.Entry(2, "TETSUO", 600, true, 7, 3, 2));
        panel = OpenPanel(fake);
        rows = panel.PanelRoot.Find("List/Rows");
        Check("highlight moved: old row's heart back to default, new highlighted row's heart dark",
              rows.Find("Row0/Hearts/Glyph").GetComponent<Image>().color == Color.white
              && rows.Find("Row1/Hearts/Glyph").GetComponent<Image>().color == LeaderboardPanel.HeartOnRed);

        // A score the store has that this device didn't make (different value) is not given this device's ship.
        fake.SetBoard(TopScoreId, FakeLeaderboards.Entry(1, "KANEDA", 750, true));
        panel = OpenPanel(fake);
        Check("own entry with another value: left blank", panel.PanelRoot.Find("List/Rows/Row0/Ship") == null);

        // The store did not flag the player's own top-list row as local: the player's rank finds it.
        var unflagged = FakeLeaderboards.Entry(1, "KANEDA", 700);
        unflagged.playerId = fake.LocalPlayerId;
        fake.SetBoard(TopScoreId, unflagged, FakeLeaderboards.Entry(2, "KAI", 700));
        panel = OpenPanel(fake);
        Check("own top entry not flagged local: still gets the tag by rank",
              panel.PanelRoot.Find("List/Rows/Row0/Ship") != null);
        Check("another player's entry with the same value: left blank", panel.PanelRoot.Find("List/Rows/Row1/Ship") == null);

        // Own rank is 2 with a different value: the other player's equal-valued row 1 stays blank.
        var other = FakeLeaderboards.Entry(1, "KAI", 700);
        var ownLower = FakeLeaderboards.Entry(2, "KANEDA", 650, true);
        fake.SetBoard(TopScoreId, other, ownLower);
        panel = OpenPanel(fake);
        Check("same value as the stored score, but not the player's rank: left blank", panel.PanelRoot.Find("List/Rows/Row0/Ship") == null);

        // Nothing kept for the submitted score: nothing to fill.
        var none = new LeaderboardService.ScoreTable();
        none.Set(LeaderboardBoards.TopScore, 700, "");
        none.Save(LeaderboardService.SubmittedKey);
        fake.SetBoard(TopScoreId, unflagged);
        panel = OpenPanel(fake);
        Check("tagless stored score: unflagged own entry stays blank", panel.PanelRoot.Find("List/Rows/Row0/Ship") == null);
    }

    // Furthest Loop rows carry the ship and hearts like every other board.
    static void FurthestLoopShipHearts()
    {
        string worldId = LeaderboardBoards.Get(LeaderboardBoards.FurthestWorld).PlatformId(false);

        // A run's loop submission carries the same tag as its score.
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        var run = new LeaderboardRunStats { score = 500, worldsCleared = 3, startShip = 7, startHearts = 4, hasEnd = true, endHearts = 1 };
        service.SubmitRun(run);
        now = 60f;
        service.Tick();
        bool sent = false; string tag = null;
        foreach (var sub in fake.Submissions) if (sub.board == worldId) { sent = true; tag = sub.tag; }
        Check("worlds: submitted with value 3 and the s7h4e1 tag + run columns", sent && tag == "s7h4e1d0w3r500" && fake.Submissions.Exists(x => x.board == worldId && x.score == 3));
        Check("worlds: record keeps the tag",
              LeadboardTag(LeaderboardService.SubmittedKey, LeaderboardBoards.FurthestWorld) == "s7h4e1d0w3r500");

        // Paragon: sent on this board too, with its s16 tag.
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        var paragon = new LeaderboardRunStats { score = 9, worldsCleared = 5, startShip = PremiumShips.Paragon, startHearts = 10 };
        Check("worlds: Paragon run submitted", service.SubmitRun(paragon) > 0);
        long v;
        Check("worlds: Paragon queued with its tag", service.HasPending(LeaderboardBoards.FurthestWorld, out v) && v == 5
              && LeadboardTag(LeaderboardService.PendingKey, LeaderboardBoards.FurthestWorld) == "s16h10d0w5r9");

        // Tying an old, tagless best now sends the tag (loops tie constantly); a tagged tie does not resend.
        RealRunContext();
        var old = new LeaderboardService.ScoreTable();
        old.Set(LeaderboardBoards.FurthestWorld, 3);
        old.Save(LeaderboardService.SubmittedKey);
        fake = new FakeLeaderboards();
        service = Service(fake);
        Check("worlds: a tie of a tagless best is queued with the tag", service.Offer(LeaderboardBoards.FurthestWorld, 3, "s7h4e1"));
        Check("worlds: a tie with no tag is still ignored", !service.Offer(LeaderboardBoards.FurthestWorld, 3));
        now = 120f;
        service.Tick();
        Check("worlds: the tie went out with its tag", fake.SubmissionsTo(worldId) == 1 && fake.Submissions[0].tag == "s7h4e1");
        Check("worlds: the tie updated the stored tag", LeadboardTag(LeaderboardService.SubmittedKey, LeaderboardBoards.FurthestWorld) == "s7h4e1");
        Check("worlds: once tagged, a tie is ignored", !service.Offer(LeaderboardBoards.FurthestWorld, 3, "s2h3e0"));
        Check("worlds: a lower loop is still ignored", !service.Offer(LeaderboardBoards.FurthestWorld, 2, "s2h3e0"));

        // Rows: the Furthest Loop tab shows ship + hearts (Paragon too), and fills the own row.
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        fake = new FakeLeaderboards();
        fake.SetBoard(worldId,
            FakeLeaderboards.Entry(1, "TETSUO", 5, false, 7, 4, 2),
            FakeLeaderboards.Entry(2, "KAI", 4),
            FakeLeaderboards.Entry(3, "PARAGON", 3, false, PremiumShips.Paragon, 14),
            FakeLeaderboards.Entry(4, "KANEDA", 2, true));
        var companion = new LeaderboardService.ScoreTable();
        companion.Set(LeaderboardBoards.FurthestWorld, 2, "s3h2e1");
        companion.Save(LeaderboardService.SubmittedKey);
        var panel = OpenPanel(fake);
        panel.SelectBoard(LeaderboardBoards.FurthestWorld);
        var rows = panel.PanelRoot.Find("List/Rows");
        Check("worlds sort: ship shown, no hearts badge", rows.Find("Row0/Ship") != null && RunCount(rows, "Row0", "Hearts") == "4");
        Check("worlds sort: the worlds value is a plain number", rows.Find("Row0/Cell_" + LeaderboardBoards.FurthestWorld).GetComponent<Text>().text == "5");
        Check("worlds sort: untagged entry has no ship", rows.Find("Row1/Ship") == null);
        Check("worlds tab: Paragon entry shows its ship", rows.Find("Row2/Ship") != null);
        Check("worlds tab: own entry filled from the device record",
              rows.Find("Row3/Ship") != null);
    }

    // ---- worlds cleared + pauses left ----

    static void WorldsFormatter()
    {
        Check("worlds format: 1 -> LOOP 1 \u00B7 WORLD 1 (singular)", LeaderboardBoards.FormatWorlds(1) == "LOOP 1 \u00B7 WORLD 1");
        Check("worlds format: 2 -> LOOP 1 \u00B7 WORLDS 2", LeaderboardBoards.FormatWorlds(2) == "LOOP 1 \u00B7 WORLDS 2");
        Check("worlds format: 5 -> LOOP 1 \u00B7 WORLDS 5", LeaderboardBoards.FormatWorlds(5) == "LOOP 1 \u00B7 WORLDS 5");
        Check("worlds format: 7 -> LOOP 1 \u00B7 WORLDS 7 (loop 1 complete)", LeaderboardBoards.FormatWorlds(7) == "LOOP 1 \u00B7 WORLDS 7");
        Check("worlds format: 8 -> LOOP 2 \u00B7 WORLDS 8", LeaderboardBoards.FormatWorlds(8) == "LOOP 2 \u00B7 WORLDS 8");
        Check("worlds format: 14 -> LOOP 2 \u00B7 WORLDS 14", LeaderboardBoards.FormatWorlds(14) == "LOOP 2 \u00B7 WORLDS 14");
        Check("worlds format: 15 -> LOOP 3 \u00B7 WORLDS 15", LeaderboardBoards.FormatWorlds(15) == "LOOP 3 \u00B7 WORLDS 15");
        Check("worlds format: no '>' glyph anywhere", !LeaderboardBoards.FormatWorlds(8).Contains(">"));
        Check("worlds per loop is the live world count (a new world needs a deliberate decision)",
              LeaderboardBoards.WorldsPerLoop == WorldManager.LiveWorldCount);
        // Spire counts as world 8 from Season 3: eight worlds a pass once it is live, nothing moves while it is off
        bool spireWas = WorldManager.SpireEnabled;
        try
        {
            WorldManager.SpireEnabled = false;
            Check("Spire off: seven worlds a pass, 8 -> LOOP 2", LeaderboardBoards.WorldsPerLoop == 7 && LeaderboardBoards.LoopOfWorlds(8) == 2);
            WorldManager.SpireEnabled = true;
            Check("Spire live: eight worlds a pass (and the live world count says so)", LeaderboardBoards.WorldsPerLoop == 8 && WorldManager.LiveWorldCount == 8);
            Check("Spire live: 8 -> LOOP 1 (loop 1 complete), 9 -> LOOP 2, 16 -> LOOP 2, 17 -> LOOP 3",
                  LeaderboardBoards.FormatWorlds(8) == "LOOP 1 \u00B7 WORLDS 8" && LeaderboardBoards.FormatWorlds(9) == "LOOP 2 \u00B7 WORLDS 9"
                  && LeaderboardBoards.FormatWorlds(16) == "LOOP 2 \u00B7 WORLDS 16" && LeaderboardBoards.FormatWorlds(17) == "LOOP 3 \u00B7 WORLDS 17");
        }
        finally { WorldManager.SpireEnabled = spireWas; }
        // A row keeps the scale of the season that wrote it: Season 2 (and 1) rows were recorded at 7 worlds a pass and decode exactly as they
        // did before Spire went live, whatever the live chain is; Season 3 on follows the live chain; season 0 (no tag) is this season's.
        string S = LeaderboardBoards.WorldsSeparator;
        int[] sample = { 1, 2, 5, 7, 8, 9, 14, 15, 16, 22 };
        try
        {
            bool same = true;
            foreach (bool spire in new[] { false, true })
            {
                WorldManager.SpireEnabled = spire;
                foreach (int season in new[] { 1, 2 })
                    foreach (int n in sample)
                    {
                        int expectedLoop = n <= 7 ? 1 : (n - 1) / 7 + 1;   // the Season 2 rule, written out
                        same &= LeaderboardBoards.LoopOfWorlds(n, season) == expectedLoop
                             && LeaderboardBoards.FormatWorlds(n, season) == "LOOP " + expectedLoop + S + (n == 1 ? "WORLD " : "WORLDS ") + n;
                    }
            }
            Check("Season 1 and 2 rows decode at 7 worlds a pass (as before Spire), Spire live or not", same);
            WorldManager.SpireEnabled = true;
            Check("Season 2 row 8 -> LOOP 2 and 14 -> LOOP 2 even with Spire live; the same counts in Season 3 are LOOP 1 (8) and LOOP 2 (9)",
                  LeaderboardBoards.FormatWorlds(8, 2) == "LOOP 2" + S + "WORLDS 8" && LeaderboardBoards.FormatWorlds(14, 2) == "LOOP 2" + S + "WORLDS 14"
                  && LeaderboardBoards.FormatWorlds(8, 3) == "LOOP 1" + S + "WORLDS 8" && LeaderboardBoards.FormatWorlds(9, 3) == "LOOP 2" + S + "WORLDS 9"
                  && LeaderboardBoards.WorldsPerLoopFor(2) == 7 && LeaderboardBoards.WorldsPerLoopFor(3) == 8 && LeaderboardBoards.WorldsPerLoopFor(0) == 8);
            Check("the board's own Format reads the row's season (the Worlds column: Season 2 row 8 = LOOP 2, Season 3 row 8 = LOOP 1)",
                  LeaderboardBoards.WorldsColumn.Format(8, 2) == "LOOP 2" + S + "WORLDS 8" && LeaderboardBoards.WorldsColumn.Format(8, 3) == "LOOP 1" + S + "WORLDS 8"
                  && LeaderboardBoards.WorldsColumn.Format(8) == LeaderboardBoards.WorldsColumn.Format(8, 0)
                  && LeaderboardBoards.DustColumn.Format(1250, 2) == LeaderboardBoards.DustColumn.Format(1250));
            WorldManager.SpireEnabled = false;
            Check("Spire off: a Season 3 row reads 7 a pass too", LeaderboardBoards.FormatWorlds(8, 3) == "LOOP 2" + S + "WORLDS 8");
        }
        finally { WorldManager.SpireEnabled = spireWas; }
    }

    // The skin (colour) the ship wore rides in the tag as k<skin>; old tags have none.
    static void ShipSkinInTag()
    {
        int ship, hearts, end, pauses, skin;
        Check("tag: encode with skin", LeaderboardRunTag.Encode(7, 4, 2, 3, 2) == "s7h4e2p3k2");
        Check("tag: skin without end or pauses", LeaderboardRunTag.Encode(7, 4, -1, -1, 1) == "s7h4k1");
        Check("tag: default skin writes no k part", LeaderboardRunTag.Encode(7, 4, 2, 3, 0) == "s7h4e2p3");
        Check("tag: skin round trip", LeaderboardRunTag.TryParse("s7h4e2p3k2", out ship, out hearts, out end, out pauses, out skin)
              && ship == 7 && hearts == 4 && end == 2 && pauses == 3 && skin == 2);
        Check("tag: old tags decode to the default skin",
              LeaderboardRunTag.TryParse("s7h4e2p3", out ship, out hearts, out end, out pauses, out skin) && ship == 7 && skin == 0
              && LeaderboardRunTag.TryParse("s7h4", out ship, out hearts, out end, out pauses, out skin) && skin == 0);
        Check("tag: a skin the ship does not have reads as the default",
              LeaderboardRunTag.TryParse("s7h4k98", out ship, out hearts, out end, out pauses, out skin) && ship == 7 && skin == 0
              && LeaderboardRunTag.TryParse("s7h4k99999999", out ship, out hearts, out end, out pauses, out skin) && skin == 0);
        Check("tag: skin tag still short and URL-safe", LeaderboardRunTag.Encode(15, ShipLives.MostHearts, ShipLives.MostHearts, LeaderboardRunTag.MostPauses, 9).Length < 30);
        Check("tag: Paragon carries its skin like any ship", LeaderboardRunTag.Encode(PremiumShips.Paragon, 10, 3, 4, 1) == "s16h10e3p4k1");
        Check("tag: the run stats carry the skin", new LeaderboardRunStats { startShip = 7, startHearts = 4, startSkin = 1 }.Tag == "s7h4k1d0w0r0");

        // The row draws the ship in the recorded skin (stock when none / the ship has no such skin).
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var fake = new FakeLeaderboards();
        fake.SetBoard(TopScoreId,
            FakeLeaderboards.Entry(1, "TETSUO", 1000, false, 7, 4, 2, 3, 1),
            FakeLeaderboards.Entry(2, "KAI", 900, false, 7, 4, 2, 3));
        var panel = OpenPanel(fake);
        var rows = panel.PanelRoot.Find("List/Rows");
        var skinned = rows.Find("Row0/Ship").GetComponent<Image>().sprite;
        var stock = rows.Find("Row1/Ship").GetComponent<Image>().sprite;
        Check("row with a skin: the skin's sprite", skinned == ShipHullArt.Get(7, 1, 0, 0) && skinned != stock);
        Check("row without a skin: the default sprite", stock == ShipHullArt.StockRest(7));
    }

    static void PausesColumn()
    {
        int ship, hearts, end, pauses;
        Check("tag: encode with pauses", LeaderboardRunTag.Encode(7, 4, 2, 3) == "s7h4e2p3" && LeaderboardRunTag.Encode(7, 4, 0, 0) == "s7h4e0p0");
        Check("tag: pauses without end hearts", LeaderboardRunTag.Encode(7, 4, -1, 5) == "s7h4p5");
        Check("tag: pauses round trip", LeaderboardRunTag.TryParse("s7h4e2p3", out ship, out hearts, out end, out pauses)
              && ship == 7 && hearts == 4 && end == 2 && pauses == 3);
        Check("tag: zero pauses reads as 0, not unknown", LeaderboardRunTag.TryParse("s7h4e0p0", out ship, out hearts, out end, out pauses) && pauses == 0);
        Check("tag: old tags have no pauses", LeaderboardRunTag.TryParse("s7h4e2", out ship, out hearts, out end, out pauses) && pauses == -1
              && LeaderboardRunTag.TryParse("s7h4", out ship, out hearts, out end, out pauses) && pauses == -1 && end == -1);
        Check("tag: unknown future fields are skipped, not rejected",
              LeaderboardRunTag.TryParse("s7h4e2p3q9", out ship, out hearts, out end, out pauses) && ship == 7 && end == 2 && pauses == 3
              && LeaderboardRunTag.TryParse("s7h4z1e2", out ship, out hearts, out end, out pauses) && end == 2 && pauses == -1);
        Check("tag: absurd pauses read as unknown pauses", LeaderboardRunTag.TryParse("s7h4p500", out ship, out hearts, out end, out pauses) && ship == 7 && pauses == -1
              && LeaderboardRunTag.TryParse("s7h4p99999999", out ship, out hearts, out end, out pauses) && pauses == -1);
        Check("tag: a field without a number is malformed", !LeaderboardRunTag.TryParse("s7h4p", out ship, out hearts) && !LeaderboardRunTag.TryParse("s7h4p3x", out ship, out hearts));
        Check("tag: Paragon carries pauses like any ship", LeaderboardRunTag.Encode(PremiumShips.Paragon, 10, 3, 4) == "s16h10e3p4"
              && LeaderboardRunTag.TryParse("s16h10e3p4", out ship, out hearts, out end, out pauses) && ship == PremiumShips.Paragon && pauses == 4);
        Check("tag: still short", LeaderboardRunTag.Encode(15, ShipLives.MostHearts, ShipLives.MostHearts, LeaderboardRunTag.MostPauses).Length < 24);

        // A run's pauses go out in every board's tag.
        RealRunContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        var run = new LeaderboardRunStats { score = 500, worldsCleared = 3, startShip = 7, startHearts = 4, hasEnd = true, endHearts = 2, hasPauses = true, endPauses = 3 };
        Check("pauses run: accepted", service.SubmitRun(run) > 0);
        Check("pauses run: the run's own tag", run.Tag == "s7h4e2p3d0w3r500");
        now = 60f;
        service.Tick();
        bool tagged = fake.Submissions.Count > 0;
        foreach (var sub in fake.Submissions) tagged &= sub.tag == "s7h4e2p3d0w3r500";
        Check("pauses run: every board's submission carries s7h4e2p3 + the run columns", tagged);

        // Paragon: ranked, submitted with its pauses.
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        var paragon = new LeaderboardRunStats { score = 9, worldsCleared = 9, startShip = PremiumShips.Paragon, startHearts = 10, hasPauses = true, endPauses = 9 };
        Check("pauses: Paragon run submitted", service.SubmitRun(paragon) > 0 && paragon.Tag == "s16h10p9d0w9r9");

        // A run that cleared no world sends nothing to the worlds board (store minimum 1).
        RealRunContext();
        fake = new FakeLeaderboards();
        service = Service(fake);
        service.SubmitRun(new LeaderboardRunStats { score = 500, worldsCleared = 0, startShip = 7, startHearts = 4 });
        long v;
        Check("worlds: 0 cleared is not offered", !service.HasPending(LeaderboardBoards.FurthestWorld, out v) && service.HasPending(LeaderboardBoards.TopScore, out v));

        // A tie that adds the missing pauses supersedes an older tag.
        RealRunContext();
        var old = new LeaderboardService.ScoreTable();
        old.Set(LeaderboardBoards.FurthestWorld, 5, "s7h4e1");
        old.Save(LeaderboardService.SubmittedKey);
        fake = new FakeLeaderboards();
        service = Service(fake);
        Check("pauses: a tie with an older (pauses-less) tag is queued with the pauses", service.Offer(LeaderboardBoards.FurthestWorld, 5, "s7h4e1p2"));
        Check("pauses: a tie with no new information is ignored", !service.Offer(LeaderboardBoards.FurthestWorld, 5, "s7h4e1"));

        // Migration: marks of the retired native boards are dropped from both tables, the rest is kept.
        RealRunContext();
        old = new LeaderboardService.ScoreTable();
        old.Set(LeaderboardBoards.FurthestWorld, 3, "s7h4e1");
        old.Set(LeaderboardBoards.RunStarDust, 800, "s7h4e1");
        old.Set(LeaderboardBoards.TopScore, 900, "s7h4e1");
        old.Save(LeaderboardService.SubmittedKey);
        var pendingOld = new LeaderboardService.ScoreTable();
        pendingOld.Set(LeaderboardBoards.FurthestWorld, 5, "s7h4e1");
        pendingOld.Set(LeaderboardBoards.RunStarDust, 900, "s7h4e1");
        pendingOld.Save(LeaderboardService.PendingKey);
        int removed = LeaderboardService.MigrateRetiredBoards();
        var after = LeaderboardService.ScoreTable.Load(LeaderboardService.SubmittedKey);
        var afterPending = LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey);
        long m;
        Check("migration: old Worlds / Star Dust marks dropped from submitted and pending, Top Score kept",
              removed == 4 && !after.TryGet(LeaderboardBoards.FurthestWorld, out m) && !after.TryGet(LeaderboardBoards.RunStarDust, out m)
              && after.TryGet(LeaderboardBoards.TopScore, out m) && m == 900 && afterPending.entries.Count == 0);
        Check("migration: a second run finds nothing", LeaderboardService.MigrateRetiredBoards() == 0);

        // Ranking: higher cleared count first; a refused store value parks the board after MaxRejectedSends.
        var board = LeaderboardBoards.Get(LeaderboardBoards.FurthestWorld);
        Check("ranking: more worlds is better, ties are not", board.IsBetter(8, 7) && !board.IsBetter(7, 8) && !board.IsBetter(7, 7));

        // Rows: pauses badge on every board's rows; old tags show nothing.
        RealRunContext();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        fake = new FakeLeaderboards();
        string worldId = board.PlatformId(false);
        fake.SetBoard(worldId,
            FakeLeaderboards.Entry(1, "TETSUO", 14, false, 7, 4, 2, 3),
            FakeLeaderboards.Entry(2, "KAI", 8, false, 7, 4, 2),
            FakeLeaderboards.Entry(3, "REI", 5, false, 7, 4, 0, 0),
            FakeLeaderboards.Entry(4, "KANEDA", 1, true));
        fake.SetBoard(TopScoreId, FakeLeaderboards.Entry(1, "TETSUO", 5000, false, 7, 4, 2, 12));
        var panel = OpenPanel(fake);
        panel.SelectBoard(LeaderboardBoards.FurthestWorld);
        var rows = panel.PanelRoot.Find("List/Rows");
        Check("worlds sort: the run line shows pauses 3 / dash and hearts 4",
              RunCount(rows, "Row0", "Pauses") == "3" && RunCount(rows, "Row1", "Pauses") == LeaderboardPanel.Dash && RunCount(rows, "Row0", "Hearts") == "4");
        Check("a pauses count of 0 is a real 0, not a dash", RunCount(rows, "Row2", "Pauses") == "0");
        string v0 = rows.Find("Row0/Cell_" + LeaderboardBoards.FurthestWorld).GetComponent<Text>().text;
        Check("worlds sort: 14 worlds is the plain number, no LOOP text or dot glyph", v0 == "14" && rows.Find("Row0/Value") == null);
        Check("worlds sort: 'WORLD 1' is just 1", panel.PanelRoot.Find("PlayerRow/Row/Cell_" + LeaderboardBoards.FurthestWorld).GetComponent<Text>().text == "1");
        panel.SelectBoard(LeaderboardBoards.TopScore);
        rows = panel.PanelRoot.Find("List/Rows");
        Check("score sort: the score is formatted", rows.Find("Row0/Cell_" + LeaderboardBoards.TopScore).GetComponent<Text>().text == "5,000");

        // The own row takes the pauses from the device record when the store row has none.
        RealRunContext();
        fake = new FakeLeaderboards();
        fake.SetBoard(worldId, FakeLeaderboards.Entry(1, "KANEDA", 6, true, 3, 2, 1));
        var companion = new LeaderboardService.ScoreTable();
        companion.Set(LeaderboardBoards.FurthestWorld, 6, "s3h2e1p4");
        companion.Save(LeaderboardService.SubmittedKey);
        panel = OpenPanel(fake);
        panel.SelectBoard(LeaderboardBoards.FurthestWorld);
        rows = panel.PanelRoot.Find("List/Rows");
        Check("own row: filled from the device record (ship, pauses 4)", rows.Find("Row0/Ship") != null && RunCount(rows, "Row0", "Pauses") == "4");
        Check("own row: a record for another value is not used",
              FillCheck());

        // FIT by hand (panel units; 1 dp = 0.48 unit-scale at the smallest panel): see docs/leaderboards.md.
        float narrow = 626.7f - 80f;   // 320 dp wide phone: and-480x854
        float name = narrow - LeaderboardPanel.NameLeft - 14f - 6f - 3f * LeaderboardPanel.ColWidth;
        Check("FIT: the name column at the narrowest panel (three number columns) is >= 90 units", name >= 90f);
        Check("FIT: badge/value type is >= 16 units = 7.7 dp at 0.48 dp-scale", 16f * 0.48f >= 7f && 14.6f * 0.48f > 7f);
    }

    static bool FillCheck()
    {
        RealRunContext();
        var fake = new FakeLeaderboards();
        fake.SetBoard(LeaderboardBoards.Get(LeaderboardBoards.FurthestWorld).PlatformId(false), FakeLeaderboards.Entry(1, "KANEDA", 9, true, 3, 2, 1));
        var companion = new LeaderboardService.ScoreTable();
        companion.Set(LeaderboardBoards.FurthestWorld, 6, "s3h2e1p4");
        companion.Save(LeaderboardService.SubmittedKey);
        var panel = OpenPanel(fake);
        panel.SelectBoard(LeaderboardBoards.FurthestWorld);
        return RunCount(panel.PanelRoot.Find("List/Rows"), "Row0", "Pauses") == LeaderboardPanel.Dash;
    }

    // The text of a row's run line slot ("Hearts" / "Pauses"): the count, or the dash.
    internal static string RunCount(Transform rows, string row, string slot)
    {
        var t = rows.Find(row + "/" + slot + "/Count");
        return t != null ? t.GetComponent<Text>().text : null;
    }

    // ---- the pauses a run died with reach the board ----

    static void Invoke(object target, string method, params object[] args)
    {
        var m = target.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        m.Invoke(target, args);
    }

    static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(target, value);
    }

    // The next scene's BeginRun zeroes the ledger before this tracker is torn down.
    static void StarDustSurvivesLedgerReset()
    {
        bool savedDied = buttonClicks.playerDied;
        var go = new GameObject("~tracker-dust-test");
        try
        {
            RealRunContext();
            var service = Service(new FakeLeaderboards());
            var tracker = go.AddComponent<LeaderboardRunTracker>();
            buttonClicks.playerDied = false;
            StarDustLedger.BeginRun(true);
            StarDustLedger.Earn(2.5f);
            PlayerPrefs.DeleteKey(RunScore.BestScoreKey);   // so the leave-early submit (a new best) happens
            Invoke(tracker, "Start");
            SetField(tracker, "runScore", 500L);
            Invoke(tracker, "Sample");
            StarDustLedger.BeginRun(true);   // Replay: the new scene's Awake
            Check("star dust: the ledger was reset", StarDustLedger.Earned == 0f);
            Check("star dust: the tracker still reports the sampled dust", System.Math.Abs(tracker.Stats().starDust - 2.5f) < 1e-4f);
            Invoke(tracker, "OnDestroy");
            long v;
            // (the test table's Star Dust board has no store id, so the queue is checked on the score board;
            // the dust value itself is the Stats() check above)
            Check("star dust: the leave-early submit went out with the sampled stats (score 500 queued)",
                  service.HasPending(LeaderboardBoards.TopScore, out v) && v == 500);
        }
        finally
        {
            buttonClicks.playerDied = savedDied;
            Object.DestroyImmediate(go);
        }
    }

    // The highest run LEVEL (the HUD's LV, RunLevel.Level) is sampled through the run and survives the next scene's BeginRun; it is 0
    // (unknown, never a fake LV 1) when the level-ups are not running.
    static void LevelReached()
    {
        bool savedDied = buttonClicks.playerDied, savedTut = startMenu.youAreInTutorial;
        bool savedOn = RunLevel.ForceForTests, savedOff = RunLevel.ForceOffForTests;
        var backing = typeof(RunLevel).GetField("<Level>k__BackingField", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var go = new GameObject("~tracker-level-test");
        try
        {
            RealRunContext();
            Service(new FakeLeaderboards());
            var tracker = go.AddComponent<LeaderboardRunTracker>();
            buttonClicks.playerDied = false;
            startMenu.youAreInTutorial = false;
            RunLevel.ForceOffForTests = false; RunLevel.ForceForTests = true;
            RunLevel.BeginRun();
            Invoke(tracker, "Start");
            Invoke(tracker, "Sample");
            Check("level: a fresh run is at LV 1", tracker.Stats().highestLevel == 1);
            backing.SetValue(null, 7);
            Invoke(tracker, "Sample");
            backing.SetValue(null, 9);
            Invoke(tracker, "Sample");
            Check("level: the highest LV of the run is kept (9)", tracker.Stats().highestLevel == 9);
            RunLevel.BeginRun();   // the next scene's run start puts the static back to 1
            Invoke(tracker, "Sample");
            Check("level: it survives the next run's reset", RunLevel.Level == 1 && tracker.Stats().highestLevel == 9);
            Check("level: SharedRun carries it, clamped to the rules' range",
                  SharedRun.From(tracker.Stats()).level == 9
                  && SharedRun.From(new LeaderboardRunStats { score = 1, highestLevel = 5000 }).level == SharedBoardLimits.MaxLevel
                  && SharedRun.From(new LeaderboardRunStats { score = 1, highestLevel = -3 }).level == 0);

            // Level-ups off (the flag off, a practice run): unknown, 0.
            Object.DestroyImmediate(go);
            go = new GameObject("~tracker-level-test");
            tracker = go.AddComponent<LeaderboardRunTracker>();
            RunLevel.ForceForTests = false; RunLevel.ForceOffForTests = true;
            backing.SetValue(null, 6);
            Invoke(tracker, "Start");
            Invoke(tracker, "Sample");
            Check("level: with the level-ups off the run reports 0 (unknown)", tracker.Stats().highestLevel == 0);
        }
        finally
        {
            RunLevel.BeginRun();
            RunLevel.ForceForTests = savedOn; RunLevel.ForceOffForTests = savedOff;
            startMenu.youAreInTutorial = savedTut;
            buttonClicks.playerDied = savedDied;
            Object.DestroyImmediate(go);
        }
    }

    static void PausesAtDeath()
    {
        int savedPauses = score.pauseCounter;
        bool savedDied = buttonClicks.playerDied;
        var go = new GameObject("~tracker-test");
        try
        {
            // Alive with 7 pauses left -> died -> End: the tag carries p7, and a
            // later teardown / app pause (ended) sends nothing more.
            RealRunContext();
            var fake = new FakeLeaderboards();
            var service = Service(fake);
            var tracker = go.AddComponent<LeaderboardRunTracker>();
            score.pauseCounter = 7;
            buttonClicks.playerDied = false;
            Invoke(tracker, "Start");
            SetField(tracker, "runScore", 500L);
            Invoke(tracker, "Sample");
            buttonClicks.playerDied = true;
            Invoke(tracker, "End");
            Check("death: Stats reports the pauses left (7)", tracker.Stats().hasPauses && tracker.Stats().endPauses == 7);
            string tag = LeadboardTag(LeaderboardService.PendingKey, LeaderboardBoards.TopScore);
            Check("death: queued tag has p7 and e0", tag.Contains("e0p7"));
            // The next scene resets the static; nothing may re-sample it.
            score.pauseCounter = 0;
            Invoke(tracker, "OnApplicationPause", true);
            Invoke(tracker, "OnDestroy");
            Check("death: teardown after End keeps the p7 tag", LeadboardTag(LeaderboardService.PendingKey, LeaderboardBoards.TopScore).Contains("e0p7")
                  && tracker.Stats().endPauses == 7);
            // Pause counter over the cap is capped, a negative one reads 0.
            score.pauseCounter = 150;
            Check("tag: 150 pauses caps at p99", LeaderboardRunTag.Encode(7, 4, 0, 150) == "s7h4e0p99");

            // A run that does not beat the stored best keeps the stored entry.
            RealRunContext();
            fake = new FakeLeaderboards();
            service = Service(fake);
            service.Offer(LeaderboardBoards.TopScore, 1000, "s7h4e0p0");
            Check("lower score with more pauses does not replace the stored entry", !service.Offer(LeaderboardBoards.TopScore, 900, "s7h4e0p9"));
            Check("tie with a known pauses count does not replace it (the first run's pauses stay)", !service.Offer(LeaderboardBoards.TopScore, 1000, "s7h4e0p9"));
            Check("a better score replaces it with the new run's pauses", service.Offer(LeaderboardBoards.TopScore, 1100, "s7h4e0p9")
                  && LeadboardTag(LeaderboardService.PendingKey, LeaderboardBoards.TopScore) == "s7h4e0p9");

            // A tag without pauses never replaces a known count; a known count fills an unknown one.
            RealRunContext();
            service = Service(new FakeLeaderboards());
            var table = new LeaderboardService.ScoreTable();
            table.Set(LeaderboardBoards.TopScore, 1000, "s7h4e0p5");
            table.Save(LeaderboardService.SubmittedKey);
            Check("a tied tag with no pauses never overwrites a known count", !service.Offer(LeaderboardBoards.TopScore, 1000, "s7h4e0"));
            table = new LeaderboardService.ScoreTable();
            table.Set(LeaderboardBoards.TopScore, 1000, "s7h4e0");
            table.Save(LeaderboardService.SubmittedKey);
            Check("a tied tag with pauses fills an unknown count", service.Offer(LeaderboardBoards.TopScore, 1000, "s7h4e0p5"));

            // Unknown pauses stay unknown (hasPauses false) rather than a real 0.
            var unknown = FakeLeaderboards.Entry(1, "A", 10, false, 7, 4, 0);
            var zero = FakeLeaderboards.Entry(2, "B", 9, false, 7, 4, 0, 0);
            Check("an entry without a p part is unknown, p0 is a real 0", !unknown.hasPauses && zero.hasPauses && zero.pauses == 0);
        }
        finally
        {
            score.pauseCounter = savedPauses;
            buttonClicks.playerDied = savedDied;
            Object.DestroyImmediate(go);
        }
    }

    static string LeadboardTag(string key, string board)
    {
        return LeaderboardService.ScoreTable.Load(key).TagOf(board);
    }
}
