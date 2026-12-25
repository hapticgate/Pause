using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// LeaderboardTest: confirming a send, account binding and the backfill gates.
public static partial class LeaderboardTest
{
    // ---- confirming a send, account binding, backfill ----

    static void ConfirmContext()
    {
        RealRunContext();
        PlayerPrefs.DeleteKey(LeaderboardService.BoundPlayerKey);
        PlayerPrefs.DeleteKey(RunScore.BestScoreKey);
        PlayerPrefs.DeleteKey(AccountLink.DisconnectedKey);
    }

    static LeaderboardService PlayerService(FakeLeaderboards fake, string player)
    {
        var service = Service(fake);
        service.PlayerId = () => player;
        return service;
    }

    static LeaderboardPage PageWith(long value)
    {
        var page = new LeaderboardPage { status = LeaderboardStatus.Ok, hasPlayer = true };
        page.player = FakeLeaderboards.Entry(3, "ME", value, true);
        return page;
    }

    // What Play Games hands back when it stores the score but has no public rank for it.
    static LeaderboardPage Unranked(long value)
    {
        LeaderboardPage page = null;
        SocialScores.ToPage(null, new FakeScore { rank = value > 0 ? -1 : 0, value = value, userID = "ME" }, "ME", "Me", null, p => page = p);
        return page;
    }

    class FakeScore : UnityEngine.SocialPlatforms.IScore
    {
        public string leaderboardID { get; set; }
        public long value { get; set; }
        public System.DateTime date { get; set; }
        public string formattedValue { get; set; }
        public string userID { get; set; }
        public int rank { get; set; }
        public void ReportScore(System.Action<bool> callback) { }
    }

    static void ConfirmBeforeDone()
    {
        // The decision itself, no store involved.
        var high = LeaderboardBoards.Get(LeaderboardBoards.TopScore);
        var low = new LeaderboardBoard("t", "a", "i", "T", "d", LeaderboardSort.LowerIsBetter, null, r => 0);
        var none = new LeaderboardPage { status = LeaderboardStatus.Ok };
        Check("judge: board holds the value -> accepted", LeaderboardService.Judge(high, 100, PageWith(100)) == LeaderboardService.Verdict.Accepted);
        Check("judge: board holds a better value -> accepted", LeaderboardService.Judge(high, 100, PageWith(150)) == LeaderboardService.Verdict.Accepted);
        Check("judge: board holds a worse value -> rejected", LeaderboardService.Judge(high, 100, PageWith(90)) == LeaderboardService.Verdict.Rejected);
        Check("judge: no entry for the player -> rejected", LeaderboardService.Judge(high, 100, none) == LeaderboardService.Verdict.Rejected);
        Check("judge: unranked player entry (rank -1) holding the value -> accepted",
              LeaderboardService.Judge(high, 100, Unranked(100)) == LeaderboardService.Verdict.Accepted);
        Check("judge: unranked player entry with a worse value -> rejected",
              LeaderboardService.Judge(high, 100, Unranked(90)) == LeaderboardService.Verdict.Rejected);
        var empty = Unranked(0);
        Check("social scores: rank -1 with a value is the player's entry; an empty score is not",
              Unranked(100).hasPlayer && !empty.hasPlayer && LeaderboardService.Judge(high, 100, empty) == LeaderboardService.Verdict.Rejected);
        Check("judge: failed read -> unknown", LeaderboardService.Judge(high, 100, LeaderboardPage.Failed(LeaderboardStatus.Error)) == LeaderboardService.Verdict.Unknown);
        Check("judge: no page -> unknown", LeaderboardService.Judge(high, 100, null) == LeaderboardService.Verdict.Unknown);
        Check("judge: lower-is-better follows the board's order",
              LeaderboardService.Judge(low, 50, PageWith(40)) == LeaderboardService.Verdict.Accepted &&
              LeaderboardService.Judge(low, 50, PageWith(60)) == LeaderboardService.Verdict.Rejected);
        Check("backoff grows and is capped",
              LeaderboardService.BackoffSeconds(0) < LeaderboardService.BackoffSeconds(1) &&
              LeaderboardService.BackoffSeconds(1) < LeaderboardService.BackoffSeconds(3) &&
              LeaderboardService.BackoffSeconds(4) == LeaderboardService.BackoffSeconds(40) &&
              LeaderboardService.BackoffSeconds(0) >= 1f);

        // Accepted: the board holds the value, so it counts.
        ConfirmContext();
        var fake = new FakeLeaderboards();
        var service = Service(fake);
        long v;
        service.Offer(LeaderboardBoards.TopScore, 100);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        Check("confirm: accepted send is marked submitted and leaves the queue",
              service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 100 && !service.HasPending(LeaderboardBoards.TopScore, out v));

        // Silently refused (the plugin said true, the board never took it): stays queued,
        // is read again after a delay, then re-sent after a longer one, never in a loop.
        ConfirmContext();
        fake = new FakeLeaderboards { SilentlyRejects = true };
        service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 200);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        Check("refused: one send", fake.Submissions.Count == 1);
        Check("refused: not marked submitted, still queued",
              !service.HasSubmitted(LeaderboardBoards.TopScore, out v) && service.HasPending(LeaderboardBoards.TopScore, out v) && v == 200);
        now += 1f;
        service.Tick();
        service.Flush();
        Check("refused: no resend or re-read inside the first delay", fake.Submissions.Count == 1);
        now += LeaderboardService.BackoffSeconds(0);
        service.Tick();
        Check("refused: read again, then waits before re-sending", fake.Submissions.Count == 1);
        now += 5f;
        service.Tick();
        service.Flush();
        Check("refused: still waiting out the longer delay", fake.Submissions.Count == 1);
        fake.SilentlyRejects = false;   // the server takes it this time
        now += LeaderboardService.BackoffSeconds(1);
        service.Tick();
        Check("refused: re-sent after the backoff", fake.Submissions.Count == 2);
        Check("refused -> accepted on the retry: marked submitted, queue cleared",
              service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 200 && !service.HasPending(LeaderboardBoards.TopScore, out v));
        now += 1000f;
        service.Tick();
        Check("accepted: nothing more is sent", fake.Submissions.Count == 2);

        // Read-back fails (offline): not marked, not re-sent, read again later.
        ConfirmContext();
        fake = new FakeLeaderboards { LoadsFail = true };
        service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 300);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        Check("unreadable: sent once, kept pending until confirmed",
              fake.Submissions.Count == 1 && !service.HasSubmitted(LeaderboardBoards.TopScore, out v) && service.HasPending(LeaderboardBoards.TopScore, out v));
        fake.LoadsFail = false;
        now += LeaderboardService.BackoffSeconds(0) + .01f;
        service.Tick();
        Check("unreadable -> readable: confirmed without a second send",
              fake.Submissions.Count == 1 && service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 300 && !service.HasPending(LeaderboardBoards.TopScore, out v));

        // A read the store never answers times out and is retried; its late answer is ignored.
        ConfirmContext();
        fake = new FakeLeaderboards { DeferLoads = true };
        service = Service(fake);
        service.Offer(LeaderboardBoards.TopScore, 400);
        now = LeaderboardService.DebounceSeconds + .01f;
        service.Tick();
        Check("silent read: waiting, not marked", !service.HasSubmitted(LeaderboardBoards.TopScore, out v));
        now += LeaderboardService.SubmitTimeoutSeconds + 1f;
        service.Tick();
        fake.DeferLoads = false;
        fake.CompleteLoads();
        Check("silent read: the late answer is ignored", !service.HasSubmitted(LeaderboardBoards.TopScore, out v));
        now += LeaderboardService.BackoffSeconds(0) + .01f;
        service.Tick();
        Check("silent read: retried and confirmed", service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 400 && fake.Submissions.Count == 1);
    }

    static void AccountBinding()
    {
        // Marks of unknown ownership are re-queued once for the first player seen, and sent once.
        ConfirmContext();
        long v;
        var old = new LeaderboardService.ScoreTable();
        old.Set(LeaderboardBoards.TopScore, 5000, "s7h4e1");
        old.Save(LeaderboardService.SubmittedKey);
        var fake = new FakeLeaderboards();
        var service = PlayerService(fake, "gp-A");
        service.Flush();
        Check("backfill: an old mark is sent again, with its tag",
              fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 5000 && fake.Submissions[0].tag == "s7h4e1");
        Check("backfill: the player is remembered", PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "gp-A");
        Check("backfill: confirmed, marked again", service.HasSubmitted(LeaderboardBoards.TopScore, out v) && v == 5000);
        service.Flush();
        now += 100f;
        service.Tick();
        Check("backfill: only once", fake.Submissions.Count == 1);
        var relaunch = PlayerService(new FakeLeaderboards(), "gp-A");
        relaunch.Flush();
        Check("backfill: not again on a relaunch for the same player", ((FakeLeaderboards)relaunch.Platform).Submissions.Count == 0);

        // Another player on the same device: the marks say nothing about their boards and are cleared, not re-sent.
        // ... and so is whatever the old player still had queued (an offline score).
        var queued = new LeaderboardService.ScoreTable();
        queued.Set(LeaderboardBoards.TopScore, 9000, "s7h4e1");
        queued.Save(LeaderboardService.PendingKey);
        var other = new FakeLeaderboards();
        var switched = PlayerService(other, "gp-B");
        switched.Flush();
        Check("account switch: the old player's marks are cleared", !switched.HasSubmitted(LeaderboardBoards.TopScore, out v));
        Check("account switch: another player's score is not sent", other.Submissions.Count == 0);
        Check("account switch: the old player's queued score is dropped, not sent as the new player's",
              LeaderboardService.ScoreTable.Load(LeaderboardService.PendingKey).entries.Count == 0);
        Check("account switch: bound to the new player", PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "gp-B");
        Check("account switch: the new player's scores queue normally", switched.Offer(LeaderboardBoards.TopScore, 400));

        // The device's route bests are one player's. A's best is never posted as B's, and neither loses theirs by the switch.
        ConfirmContext();
        PlayerPrefs.SetInt(LeaderboardService.NormalBestKey, 7000);
        PlayerPrefs.SetInt(LeaderboardService.BoostedBestKey, 9000);
        var boardA = new FakeLeaderboards();
        var asA = PlayerService(boardA, "gp-A");
        asA.Flush();
        Check("bests per account: A's own best is offered as A's", boardA.SubmissionsTo(TopScoreId) == 1 && boardA.Submissions[0].score == 7000);
        var boardB = new FakeLeaderboards();
        var asB = PlayerService(boardB, "gp-B");
        asB.Flush();
        now += 100f;
        asB.Tick();
        Check("bests per account: B signs in on A's phone: nothing of A's is posted as B's (" + boardB.Submissions.Count + " sent)",
              boardB.Submissions.Count == 0 && !asB.HasPending(LeaderboardBoards.TopScore, out v));
        Check("bests per account: B starts from their own bests, not A's (" + LeaderboardService.LocalBest(false) + " / " + LeaderboardService.LocalBest(true) + ")",
              LeaderboardService.LocalBest(false) == 0 && LeaderboardService.LocalBest(true) == 0);
        LeaderboardService.RecordLocalBest(false, 1500);
        var backA = PlayerService(new FakeLeaderboards(), "gp-A");
        backA.Flush();
        Check("bests per account: back to A: A's bests are still there (" + LeaderboardService.LocalBest(false) + " / " + LeaderboardService.LocalBest(true) + ")",
              LeaderboardService.LocalBest(false) == 7000 && LeaderboardService.LocalBest(true) == 9000);
        var backB = PlayerService(new FakeLeaderboards(), "gp-B");
        backB.Flush();
        Check("bests per account: ... and B's own came back too", LeaderboardService.LocalBest(false) == 1500 && LeaderboardService.LocalBest(true) == 0);
        foreach (string player in new[] { "gp-A", "gp-B" })
            foreach (string key in new[] { LeaderboardService.NormalBestKey, LeaderboardService.BoostedBestKey })
                PlayerPrefs.DeleteKey(key + ".s" + LeaderboardBoards.Season + "." + player);

        // The saved best is offered once too (a best made before the board existed).
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, "gp-A");
        service.Flush();
        Check("backfill: the saved best score is sent", fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 777);
        service.Flush();
        Check("backfill: the saved best is sent once", fake.Submissions.Count == 1);

        // While the cloud save is still signing in or loading nothing is bound or
        // sent: on an account switch the saved best and the queue on the device
        // are the previous player's until CloudSync swaps the new player's in.
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, "gp-A");
        var settling = LeaderboardService.CloudSettling;
        LeaderboardService.CloudSettling = () => true;
        try
        {
            service.Flush();
            Check("cloud still loading: nothing bound, nothing sent",
                  fake.Submissions.Count == 0 && !PlayerPrefs.HasKey(LeaderboardService.BoundPlayerKey));
        }
        finally
        {
            LeaderboardService.CloudSettling = settling;
        }
        service.Flush();
        Check("cloud settled: the backfill goes out", fake.SubmissionsTo(TopScoreId) == 1 && fake.Submissions[0].score == 777 &&
              PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "gp-A");

        // No player id yet: nothing is bound or sent.
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, null);
        service.Flush();
        Check("no player id: no backfill, nothing bound", fake.Submissions.Count == 0 && PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "");
    }

    static void BackfillGates()
    {
        // Developer mode: the backfill neither sends nor uses itself up.
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        var marks = new LeaderboardService.ScoreTable();
        marks.Set(LeaderboardBoards.FurthestWorld, 9, "s7h4e1");
        marks.Save(LeaderboardService.SubmittedKey);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        var fake = new FakeLeaderboards();
        var service = PlayerService(fake, "gp-A");
        service.Flush();
        now += 100f;
        service.Tick();
        long v;
        Check("backfill blocked in developer mode: nothing sent", fake.Submissions.Count == 0);
        Check("backfill blocked in developer mode: nothing queued or bound",
              !service.HasPending(LeaderboardBoards.TopScore, out v) && !service.HasPending(LeaderboardBoards.FurthestWorld, out v) &&
              PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "");
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        service.Flush();
        Check("backfill after developer mode is off: sent",
              fake.SubmissionsTo(TopScoreId) == 1 && fake.SubmissionsTo(LeaderboardBoards.Get(LeaderboardBoards.FurthestWorld).androidId) == 1);

        // Paragon equipped: no gate, the backfill runs.
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        marks.Save(LeaderboardService.SubmittedKey);
        PlayerPrefs.SetString(ShipId.OwnedKey(PremiumShips.Paragon), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, PremiumShips.Paragon);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, "gp-A");
        service.Flush();
        now += 100f;
        service.Tick();
        Check("backfill on Paragon: sent and bound like any ship",
              fake.SubmissionsTo(TopScoreId) == 1 && PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "gp-A");
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        PlayerPrefs.DeleteKey(ShipId.OwnedKey(PremiumShips.Paragon));

        // A Paragon-tagged mark is re-queued like any other.
        ConfirmContext();
        var tainted = new LeaderboardService.ScoreTable();
        tainted.Set(LeaderboardBoards.TopScore, 9999, "s16h14");
        tainted.Save(LeaderboardService.SubmittedKey);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, "gp-A");
        service.Flush();
        Check("backfill: a Paragon-tagged mark is re-sent with its tag",
              fake.Submissions.Exists(x => x.board == TopScoreId && x.score == 9999 && x.tag == "s16h14"));

        // SIGN OUT in Pause: nothing is bound or sent until the player signs in again.
        ConfirmContext();
        PlayerPrefs.SetInt(RunScore.BestScoreKey, 777);
        PlayerPrefs.SetInt(AccountLink.DisconnectedKey, 1);
        fake = new FakeLeaderboards();
        service = PlayerService(fake, "gp-A");
        service.Flush();
        Check("disconnected: no backfill, nothing bound", fake.Submissions.Count == 0 && PlayerPrefs.GetString(LeaderboardService.BoundPlayerKey) == "");
        PlayerPrefs.DeleteKey(AccountLink.DisconnectedKey);
        service.Flush();
        Check("signed in again: the backfill runs", fake.SubmissionsTo(TopScoreId) == 1);
    }
}
