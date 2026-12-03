using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// The leaderboard age chip (LeaderboardAge, LeaderboardPanel.AgeChip): how long ago a shared row's best was set.
//   1  the math: days = floor((now - updatedAt) / 1 day); TODAY / <n>D / <n>Y; no chip for a missing, invalid or
//      far-future time; the fixed test clock
//   2  the data: the document time reaches the panel's row (SharedBoardRows.ToEntry)
//   3  the panel on a 9:19.5 phone: a chip on the run line of every timed row (none on an untimed one), inside the name
//      column, clear of the pauses count and the number cells, label inside its plate; the own row; pooled rows refill
//      their label; a name column too narrow for it draws none
public static class LeaderboardAgeTest
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[AGE] PASS  " : "[AGE] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const long Day = LeaderboardAge.DayMs, Hour = 3600000L, Minute = 60000L;
    // 2026-12-02T12:00:00Z
    const long Now = 1796212800000L;

    // 9:19.5 (1080 x 2340, a notch inset) and a 9:19.5 phone at a lower resolution.
    static readonly Vector2 Phone = new Vector2(1080f, 2340f);
    static readonly Rect PhoneSafe = new Rect(0f, 63f, 1080f, 2202f);
    static readonly Vector2 PhoneLow = new Vector2(720f, 1560f);
    static readonly Rect PhoneLowSafe = new Rect(0f, 42f, 720f, 1468f);

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        var settling = LeaderboardService.CloudSettling;
        var shared = SharedLeaderboardService.HasInstance ? SharedLeaderboardService.Instance : null;
        var native = LeaderboardService.HasInstance ? LeaderboardService.Instance : null;
        LeaderboardService.CloudSettling = () => false;
        LeaderboardAge.OverrideClockForTests(() => Now);
        try
        {
            Math();
            Data();
            Panel("9:19.5 1080x2340", Phone, PhoneSafe);
            Panel("9:19.5 720x1560", PhoneLow, PhoneLowSafe);
            Narrow();
        }
        finally
        {
            LeaderboardPanel.Close();
            LeaderboardAge.OverrideClockForTests(null);
            LeaderboardService.CloudSettling = settling;
            SharedLeaderboardService.Instance = shared;
            LeaderboardService.Instance = native;
        }
        Debug.Log("[AGE] failures: " + failures);
        return failures;
    }

    // ---- 1 the math ----

    static void Math()
    {
        Check("math: just now is TODAY", LeaderboardAge.Label(Now, Now) == "TODAY");
        Check("math: a second ago is TODAY", LeaderboardAge.Label(Now - 1000, Now) == "TODAY");
        Check("math: 23h59m is still TODAY", LeaderboardAge.Label(Now - (Day - Minute), Now) == "TODAY" && LeaderboardAge.Label(Now - Day + 1, Now) == "TODAY");
        Check("math: exactly 24h is 1D", LeaderboardAge.Label(Now - Day, Now) == "1D");
        Check("math: 47h59m is 1D, 48h is 2D", LeaderboardAge.Label(Now - 2 * Day + Minute, Now) == "1D" && LeaderboardAge.Label(Now - 2 * Day, Now) == "2D");
        Check("math: 12 days 5 hours is 12D", LeaderboardAge.Label(Now - 12 * Day - 5 * Hour, Now) == "12D");
        Check("math: 364 days is 364D", LeaderboardAge.Label(Now - 364 * Day, Now) == "364D");
        Check("math: 365 days is 1Y (a year and over: whole years)", LeaderboardAge.Label(Now - 365 * Day, Now) == "1Y");
        Check("math: 729 days is 1Y, 730 is 2Y", LeaderboardAge.Label(Now - 729 * Day, Now) == "1Y" && LeaderboardAge.Label(Now - 730 * Day, Now) == "2Y");
        Check("math: 10 years is 10Y", LeaderboardAge.Label(Now - 3650 * Day, Now) == "10Y");
        Check("math: a few minutes in the future (clock skew) is TODAY", LeaderboardAge.Label(Now + 5 * Minute, Now) == "TODAY");
        Check("math: more than a day in the future has no chip", LeaderboardAge.Label(Now + Day + 1, Now) == null);
        Check("math: a missing time (0) has no chip", LeaderboardAge.Label(0, Now) == null);
        Check("math: a negative time has no chip", LeaderboardAge.Label(-5, Now) == null);
        Check("math: an unusable clock has no chip", LeaderboardAge.Label(Now - Day, 0) == null);
        Check("math: Days follows floor", LeaderboardAge.Days(Now - Day + 1, Now) == 0 && LeaderboardAge.Days(Now - 3 * Day - Hour, Now) == 3
              && LeaderboardAge.Days(0, Now) == -1);
        Check("math: the fixed test clock drives the one-argument label",
              LeaderboardAge.NowMs == Now && LeaderboardAge.Label(Now - 3 * Day) == "3D");
        LeaderboardAge.OverrideClockForTests(null);
        long sys = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Check("math: without an override the clock is the system's UTC time", System.Math.Abs(LeaderboardAge.NowMs - sys) < 5000);
        LeaderboardAge.OverrideClockForTests(() => Now);
    }

    // ---- 2 the data ----

    static void Data()
    {
        var doc = Doc("ADA", 9000, Now - 3 * Day);
        var e = SharedBoardRows.ToEntry(1, "ada", doc, SharedColumn.Score, false);
        Check("data: the row carries the document time", e.updatedAtMs == Now - 3 * Day);
        Check("data: a native-board entry has no time (no chip)", new LeaderboardEntry().updatedAtMs == 0
              && LeaderboardAge.Label(new LeaderboardEntry().updatedAtMs) == null);
        // a cached page round-trips the time (the service keeps the first page as JSON in PlayerPrefs)
        var back = JsonUtility.FromJson<LeaderboardEntry>(JsonUtility.ToJson(e));
        Check("data: the time survives the page cache's JSON", back.updatedAtMs == e.updatedAtMs);
    }

    // ---- 3 the panel ----

    static FakeSharedBoard fake;

    static readonly long[] Ages = { 2 * Hour, 25 * Hour, 3 * Day + Hour, 12 * Day + 5 * Hour, 62 * Day, 400 * Day, -1 };
    static readonly string[] Labels = { "TODAY", "1D", "3D", "12D", "62D", "1Y", null };

    static SharedDoc Doc(string name, long score, long updatedAtMs)
    {
        var d = new SharedDoc { name = name, platform = SharedBoardLimits.Android, season = SeasonConfig.CurrentSeason };
        var run = SharedRun.Blank();
        run.score = score; run.dust = 100 + score / 10; run.worlds = 3; run.ship = 1 + (int)(score % 9); run.hearts = 3; run.endHearts = 0; run.pauses = 22;
        d.Offer(run);
        d.updatedAtMs = updatedAtMs;
        return d;
    }

    static void Setup(int players)
    {
        LeaderboardPanel.Close();
        for (int t = 0; t < 2; t++) for (int c = 0; c < 3; c++) PlayerPrefs.DeleteKey(SharedLeaderboardService.CacheKey((SharedTable)t, (SharedColumn)c));
        PlayerPrefs.DeleteKey(SharedLeaderboardService.PendingKey);
        PlayerPrefs.DeleteKey(SharedLeaderboardService.SubmittedKey);
        PlayerPrefs.DeleteKey(SharedLeaderboardService.BoundUidKey);
        PlayerPrefs.SetInt(SharedLeaderboardService.SharingKey, 1);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        LeaderboardService.Instance = new LeaderboardService(new FakeLeaderboards { LocalPlayerName = "KANEDA", LocalPlayerId = "local" }, () => 0f) { PlayerId = () => "local" };
        fake = new FakeSharedBoard { SignedIn = true };
        for (int t = 0; t < 2; t++)
        {
            for (int i = 0; i < players; i++)
            {
                long age = Ages[i % Ages.Length];
                fake.Seed((SharedTable)t, "p" + i.ToString("D3"), Doc("A_RATHER_LONG_NAME_" + i, 900000 - i * 100, age < 0 ? 0 : Now - age));
            }
            fake.Seed((SharedTable)t, fake.Uid, Doc("KANEDA", 50, Now - 5 * Hour));   // off the page: the own row
        }
        SharedLeaderboardService.Instance = new SharedLeaderboardService(fake, () => 100f)
        {
            PlatformSignedIn = () => true,
            Disconnected = () => false,
            PlayerName = () => "KANEDA",
            UnixNow = () => 1700000000,
        };
    }

    // A rect in its row's local units.
    static Rect InRow(RectTransform row, RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector3 a = row.InverseTransformPoint(corners[0]), b = row.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
    }

    // The checks for one built row with a chip: label, tones, fit inside the name column, clear of its neighbours.
    static bool RowOk(LeaderboardPanel panel, RectTransform row, string want, List<string> why)
    {
        var age = row.Find("Age") as RectTransform;
        if (want == null)
        {
            if (age != null) why.Add(row.name + ": a chip on an untimed row");
            return age == null;
        }
        if (age == null) { why.Add(row.name + ": no chip (want " + want + ")"); return false; }
        bool ok = true;
        var label = age.Find("Label").GetComponent<Text>();
        if (label.text != want) { why.Add(row.name + ": reads " + label.text + " (want " + want + ")"); ok = false; }
        if (label.fontSize < 16) { why.Add(row.name + ": label under 16 units"); ok = false; }
        if (label.preferredWidth > LeaderboardPanel.RunLineAgeWidth + .5f) { why.Add(row.name + ": label " + label.preferredWidth + " wider than its plate"); ok = false; }
        Rect r = InRow(row, age), rowRect = row.rect;
        float nameLeft = rowRect.xMin + LeaderboardPanel.NameLeft;
        if (r.xMax > nameLeft + panel.MainNameWidth + .5f) { why.Add(row.name + ": chip leaves the name column"); ok = false; }
        if (r.yMin < rowRect.yMin - .5f || r.yMax > rowRect.yMax + .5f) { why.Add(row.name + ": chip leaves its row"); ok = false; }
        var pauses = row.Find("Pauses") as RectTransform;
        if (pauses != null && InRow(row, pauses).xMax > r.xMin + .5f) { why.Add(row.name + ": chip on the pauses slot"); ok = false; }
        for (int k = 0; k < row.childCount; k++)
        {
            var cell = row.GetChild(k) as RectTransform;
            if (cell == null || !cell.name.StartsWith("Cell_")) continue;
            if (InRow(row, cell).xMin < r.xMax - .5f) { why.Add(row.name + ": chip under " + cell.name); ok = false; }
        }
        var name = row.Find("Name") as RectTransform;
        if (name != null && InRow(row, name).yMin < r.yMax - .5f && InRow(row, name).yMax > r.yMin + .5f) { why.Add(row.name + ": chip on the name line"); ok = false; }
        bool fresh = want == LeaderboardAge.Today;
        var text = label.color;
        if (text != AkiraPalette.Bone && text != (fresh ? AkiraPalette.Cyan : AkiraPalette.Muted)) { why.Add(row.name + ": tone"); ok = false; }
        return ok;
    }

    static void Panel(string screenName, Vector2 screen, Rect safe)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Setup(40);
        var panel = LeaderboardPanel.OpenHome(screen, safe, true);
        float aspect = screen.y / screen.x;
        Check(screenName + ": a 9:19.5 screen, the shared board", Mathf.Abs(aspect - 19.5f / 9f) < .01f && panel.SharedMode && panel.RowCount == 10);
        Check(screenName + ": the name column has room for the chip after hearts and pauses (" + panel.MainNameWidth + " units)",
              LeaderboardPanel.AgeFits(panel.MainNameWidth));
        var rows = panel.PanelRoot.Find("List/Rows");
        var why = new List<string>();
        bool all = true;
        for (int i = 0; i < 10; i++) all &= RowOk(panel, (RectTransform)rows.Find("Row" + i), Labels[i % Labels.Length], why);
        foreach (var w in why) Debug.Log("[AGE]   " + w);
        Check(screenName + ": every timed row has its chip on the run line (TODAY 1D 3D 12D 62D 1Y), the untimed row none, all inside the name column", all);
        var row0 = (RectTransform)rows.Find("Row0");
        var c0 = row0.Find("Age/Label").GetComponent<Text>();
        var c1 = rows.Find("Row1/Age/Label").GetComponent<Text>();
        Check(screenName + ": TODAY is lit cyan, an older age is muted", c0.color == AkiraPalette.Cyan && c1.color == AkiraPalette.Muted);

        var own = (RectTransform)panel.PanelRoot.Find("PlayerRow/Row");
        why.Clear();
        Check(screenName + ": the own row shows its chip too (TODAY, bone on the highlighted plate)",
              RowOk(panel, own, "TODAY", why) && own.Find("Age/Label").GetComponent<Text>().color == AkiraPalette.Bone);
        foreach (var w in why) Debug.Log("[AGE]   " + w);

        // Pooled views: scrolled rows are refilled in place; their chip says their own age.
        panel.ScrollListTo(panel.ListContentHeight - panel.ListViewHeight);
        panel.ScrollListTo(20f * 58f);
        why.Clear();
        bool pooled = true;
        int seen = 0;
        for (int i = 18; i < 30; i++)
        {
            var r = rows.Find("Row" + i) as RectTransform;
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            seen++;
            pooled &= RowOk(panel, r, Labels[i % Labels.Length], why);
        }
        foreach (var w in why) Debug.Log("[AGE]   " + w);
        Check(screenName + ": rows refilled while scrolling keep their own chip (" + seen + " checked)", seen >= 5 && pooled);

        // Power-Ups tab: the same chip, inside its (boosted) name column.
        panel.SelectBoard(LeaderboardBoards.BoostedRuns);
        rows = panel.PanelRoot.Find("List/Rows");
        var b0 = rows.Find("Row0/Age/Label");
        Check(screenName + ": the Power-Ups rows show the chip as well", b0 != null && b0.GetComponent<Text>().text == "TODAY"
              && InRow((RectTransform)rows.Find("Row0"), (RectTransform)b0.parent).xMax <= rows.Find("Row0").GetComponent<RectTransform>().rect.xMin
                 + LeaderboardPanel.NameLeft + panel.BoostedNameWidth + .5f);
        LeaderboardPanel.Close();
    }

    // The narrowest panel (a 320 dp phone) has a 96.7-unit name column: hearts and pauses fill it, so no chip.
    static void Narrow()
    {
        float narrowName = 626.7f - 80f - LeaderboardPanel.NameLeft - 14f - 6f - 3f * LeaderboardPanel.ColWidth;
        Check("narrow: a 320 dp phone's name column (" + narrowName + ") has no room, so no chip", !LeaderboardPanel.AgeFits(narrowName));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Setup(12);
        var panel = LeaderboardPanel.OpenHome(new Vector2(640f, 960f), new Rect(0f, 0f, 640f, 960f), true);
        bool fits = LeaderboardPanel.AgeFits(panel.MainNameWidth);
        int chips = 0;
        foreach (var t in panel.PanelRoot.GetComponentsInChildren<Transform>(true)) if (t.name == "Age") chips++;
        Check("narrow: a small 2:3 screen (name column " + panel.MainNameWidth + ") draws chips only when they fit", fits ? chips > 0 : chips == 0);
        LeaderboardPanel.Close();
    }
}
