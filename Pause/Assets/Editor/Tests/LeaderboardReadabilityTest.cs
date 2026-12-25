using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The leaderboard read on small phones: the panel laid out on the smallest realistic screens (a 480x854 and a 720x1280
// Android, the 640x1136 and 750x1334 iPhone SE, a tall-narrow 1080x2400) with the worst data a board can hold -- 24-
// character names (the shared board's cap) in wide glyphs, 5- and 6-digit ranks on the own row, 10-digit scores (the
// shared board's MaxScore), 9,999,999 star dust, 9999 worlds -- on every tab and sort, native and shared. The judge is
// the drawn glyphs, not the layout constants:
//
//   * every label's glyphs stay inside its own box (the bold italic's slant may lean a little past the right edge);
//   * no two labels' glyphs touch (rank vs ship / name, name vs number cells, cells vs cells, the own row's caption);
//   * nothing is cut by its box, nothing wraps that should be one line, no type under its floor (16 units; names 20;
//     7 pt / dp on the device);
//   * a long name still reads: at least MinNameChars characters before its ellipsis, on every device;
//   * the numbers stay distinguishable: a number too wide for its column is abbreviated with three significant figures
//     (9.99B, 123M, 1.23K), never cut, and a rank too wide for its column drops its "#", then is abbreviated the same
//     way (99.9K);
//   * nothing outside the scrolling list is drawn over it, and header / tab captions stay on one line.
//
//   LEADERBOARD_FIT_DIR = folder: also renders every device x stage frame there (the before / after still sheet).
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites LeaderboardReadabilityTest
public static class LeaderboardReadabilityTest
{
    static int failures;
    static readonly List<string> log = new List<string>();

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LBREAD] PASS  " : "[LBREAD] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // A long name shows at least this many characters before "..." on the narrowest panel; a name of only the widest
    // glyphs (WWWW, MMMM, CJK: each about twice an average capital) at least MinWideNameChars.
    public const int MinNameChars = 6, MinWideNameChars = 4;

    // The small screens a player really holds. The 640x1136 iPhone SE (1st gen) and the low-dpi Android are not in
    // FitDevice.All's iOS list, so they are built here.
    static readonly FitDevice[] Devices =
    {
        FitDevice.Find("and-480x854"),
        FitDevice.Find("and-720x1280"),
        new FitDevice { id = "iphone-se1", name = "iPhone SE (1st gen) 640x1136", w = 640, h = 1136, ios = true, pxPerPt = 2f },
        FitDevice.Find("iphone-se"),
        FitDevice.Find("and-1080x2400-gesture"),
        FitDevice.Find("flip7-1080x2520"),
        FitDevice.Find("flip7-cover-948x1048"),
    };

    static readonly string[] Names =
    {
        "MAXIMILIAN_VON_STARDUST_",       // 24 characters, the shared board's cap
        "WWWWWWWWWWWWWWWWWWWWWWWW",       // the widest Latin glyph, 24 of them
        "宇宙のパイロット金田正太郎",   // CJK
        "MMMMMMMMMMMMMMMMMMMMMMMM",
        "ACE🚀🚀🚀ROCKETEER_NINE",   // surrogate pairs
        "KEI",
        "NEO_TOKYO_CAPSULE_GANG_1",
        "COLONEL_SHIKISHIMA_8888",
        "TETSUO_SHIMA_OF_NEO_TOKYO",
        "A",
    };

    // Ranks a native page can carry (a player-centred page, a deep page) and the own row's.
    static readonly int[] DeepRanks = { 9991, 9992, 9993, 9994, 9995, 99996, 99997, 99998, 100000, 123456 };
    const int OwnRank = 1234567;

    public static int Execute()
    {
        failures = 0;
        log.Clear();
        string dir = Environment.GetEnvironmentVariable("LEADERBOARD_FIT_DIR");
        using (new TestHarness.Sandbox())
        {
            try
            {
                Abbreviations();
                foreach (var d in Devices)
                {
                    if (d == null) { Check("device in the matrix", false); continue; }
                    foreach (var stage in Stages)
                    {
                        var screen = new FitScreen { id = "lbread-" + stage.Key, scene = null, title = stage.Key, stage = stage.Value };
                        string png = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, d.id + "_" + stage.Key + ".png");
                        var shot = ScreenFitRunner.Run(screen, d, png, 0);
                        int mine = 0;
                        foreach (var f in shot.findings)
                        {
                            if (f.waived) continue;
                            mine++;
                            Debug.Log("[LBREAD]   " + d.id + " " + stage.Key + " " + f.kind + " " + f.element + ": " + f.detail);
                        }
                        Check(d.id + " " + stage.Key + ": every label readable, whole and clear of its neighbours (" + mine + " findings)", mine == 0);
                    }
                }
            }
            finally
            {
                LeaderboardPanel.Close();
                LeaderboardBoards.OverrideForTests(null);
                SharedLeaderboardService.Instance = null;
            }
        }
        foreach (var l in log) Debug.Log("[LBREAD] " + l);
        Debug.Log("[LBREAD] failures: " + failures);
        return failures;
    }

    // The number abbreviation: three significant figures, never rounded up past the real value, never wider than 5.
    static void Abbreviations()
    {
        var cases = new (long v, string want)[]
        {
            (0, "0"), (999, "999"), (1000, "1K"), (1500, "1.5K"), (12000, "12K"), (1234, "1.23K"), (9999, "9.99K"), (12345, "12.3K"), (123456, "123K"),
            (999999, "999K"), (1000000, "1M"), (2500000, "2.5M"), (1999999, "1.99M"), (99999999, "99.9M"), (123456789, "123M"),
            (999999999, "999M"), (1234567890, "1.23B"), (9999999999, "9.99B"), (-5, "0"),
        };
        foreach (var (v, want) in cases)
        {
            string got = LeaderboardPanel.Compact(v);
            Check("Compact(" + v + ") = " + want + " (got " + got + ")", got == want);
        }
        Check("a rank too wide for its column ends abbreviated: #1234567 -> 1.23M", LeaderboardPanel.RankForms(1234567)[2] == "1.23M");
        Check("a rank is tried whole first: #9999, then 9999", LeaderboardPanel.RankForms(9999)[0] == "#9999" && LeaderboardPanel.RankForms(9999)[1] == "9999");
        Check("an unranked row reads #--", LeaderboardPanel.RankForms(0).Length == 1 && LeaderboardPanel.RankForms(0)[0] == "#--");
    }

    static readonly KeyValuePair<string, Action<ScreenFitRig>>[] Stages =
    {
        new KeyValuePair<string, Action<ScreenFitRig>>("native-score", r => Native(r, LeaderboardBoards.TopScore)),
        new KeyValuePair<string, Action<ScreenFitRig>>("native-powerups", r => Native(r, LeaderboardBoards.BoostedRuns)),
        new KeyValuePair<string, Action<ScreenFitRig>>("shared-score", r => Shared(r, LeaderboardBoards.TopScore)),
        new KeyValuePair<string, Action<ScreenFitRig>>("shared-dust", r => Shared(r, LeaderboardBoards.RunStarDust)),
        new KeyValuePair<string, Action<ScreenFitRig>>("shared-worlds", r => Shared(r, LeaderboardBoards.FurthestWorld)),
        new KeyValuePair<string, Action<ScreenFitRig>>("shared-powerups", r => Shared(r, LeaderboardBoards.BoostedRuns)),
    };

    static Font Orbitron() { return AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf"); }

    // ---- staging ----

    static void Native(ScreenFitRig rig, string board)
    {
        PlayerPrefs.SetString("HasDoneTut", "true");
        var fake = new FakeLeaderboards { LocalPlayerName = "KANEDA_THE_LONG_NAMED_PIL" };
        var service = new LeaderboardService(fake, () => 0f) { Ios = rig.device.ios };
        LeaderboardService.Instance = service;
        var real = LeaderboardBoards.Get(LeaderboardBoards.TopScore);
        LeaderboardBoards.OverrideForTests(new[]
        {
            new LeaderboardBoard(real.id, "fit_android_top_score", "fit_ios_top_score", real.displayName, real.description,
                                 real.sort, LeaderboardBoards.FormatScore, run => run.score),
            new LeaderboardBoard(LeaderboardBoards.BoostedRuns, "fit_android_boosted", "fit_ios_boosted", "Power-Ups", "Runs that used a booster.",
                                 LeaderboardSort.HigherIsBetter, LeaderboardBoards.FormatScore, run => run.score, 1, true),
        });
        foreach (var b in LeaderboardBoards.All)
        {
            var rows = new List<LeaderboardEntry>();
            for (int i = 0; i < 10; i++) rows.Add(Worst(i, DeepRanks[i]));
            var me = Worst(3, OwnRank);
            me.isLocalPlayer = true;
            me.playerId = fake.LocalPlayerId;
            me.playerName = fake.LocalPlayerName;
            rows.Add(me);
            fake.SetBoard(b.PlatformId(rig.device.ios), rows.ToArray());
        }
        var panel = LeaderboardPanel.Open(service, Orbitron(), new Vector2(rig.W, rig.H), rig.device.Safe, true);
        Show(rig, panel, board);
    }

    static LeaderboardEntry Worst(int i, int rank)
    {
        return new LeaderboardEntry
        {
            rank = rank,
            playerId = "p" + i,
            playerName = Names[i % Names.Length],
            value = i % 2 == 0 ? SharedBoardLimits.MaxScore - i : 1234567890L - i,
            startShip = 1 + i % 9, startHearts = 3 + i % 6, startSkin = i % 3,
            hasPauses = true, pauses = i % 2 == 0 ? LeaderboardRunTag.MostPauses : 7,
            hasRunStats = true, starDustHundredths = SharedBoardLimits.MaxDust - i, worlds = SharedBoardLimits.MaxWorlds - i,
            powerUps = LeaderboardRunTag.PowerAll,
            hasScore = true, runScore = SharedBoardLimits.MaxScore - i,
        };
    }

    static void Shared(ScreenFitRig rig, string board)
    {
        PlayerPrefs.SetString("HasDoneTut", "true");
        var service = new LeaderboardService(new FakeLeaderboards(), () => 0f) { Ios = rig.device.ios };
        LeaderboardService.Instance = service;
        for (int t = 0; t < 2; t++) for (int c = 0; c < 3; c++) PlayerPrefs.DeleteKey(SharedLeaderboardService.CacheKey((SharedTable)t, (SharedColumn)c));
        SharedLeaderboardService.ForgetSeasonFilter();
        PlayerPrefs.SetInt(SharedLeaderboardService.SharingKey, 1);
        var fakeShared = new FakeSharedBoard();
        for (int table = 0; table < 2; table++)
        {
            for (int i = 0; i < 25; i++)
            {
                var d = new SharedDoc
                {
                    name = Names[i % Names.Length],
                    platform = i % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios,
                    season = SeasonConfig.BoardSeason,   // the live board holds only Season 3 rows (the S1 badge shows in the S2 archive)
                };
                var run = SharedRun.Blank();
                run.score = SharedBoardLimits.MaxScore - i * 1000003L;
                run.dust = SharedBoardLimits.MaxDust - i * 10007L;
                run.worlds = SharedBoardLimits.MaxWorlds - i;
                run.ship = 1 + i % 9;
                run.skin = i % 3;
                run.hearts = 3 + i % 6;
                run.endHearts = 0;
                run.pauses = i % 2 == 0 ? LeaderboardRunTag.MostPauses : 7;
                run.powerUps = table == 1 ? LeaderboardRunTag.PowerAll : 0;
                d.Offer(run);
                d.updatedAtMs = LeaderboardAge.NowMs - (i % 3 == 0 ? 2L : 400L * 24L) * 3600000L;   // TODAY and 1Y chips
                fakeShared.Seed((SharedTable)table, "p" + i, d);
            }
            var mine = new SharedDoc { name = "KANEDA_THE_LONG_NAMED_PIL", platform = SharedBoardLimits.Ios, season = SeasonConfig.BoardSeason };
            var low = SharedRun.Blank();
            low.score = 100; low.dust = 100; low.worlds = 1; low.ship = 2; low.hearts = 3;
            low.powerUps = table == 1 ? 1 : 0;
            mine.Offer(low);
            mine.updatedAtMs = LeaderboardAge.NowMs - 5L * 3600000L;
            fakeShared.Seed((SharedTable)table, fakeShared.Uid, mine);
        }
        var svc = new SharedLeaderboardService(fakeShared, () => 0f)
        {
            PlatformSignedIn = () => true,
            Disconnected = () => false,
            PlayerName = () => "KANEDA",
            UnixNow = () => 1700000000,
        };
        SharedLeaderboardService.Instance = svc;
        var panel = LeaderboardPanel.Open(service, Orbitron(), new Vector2(rig.W, rig.H), rig.device.Safe, true, svc);
        if (!panel.SharedMode) rig.Fail("STAGE", "shared", "the panel is not in shared mode");
        Show(rig, panel, board);
    }

    static void Show(ScreenFitRig rig, LeaderboardPanel panel, string board)
    {
        rig.Sync();
        panel.SelectBoard(board);
        rig.Sync();
        panel.SendMessage("Update");
        rig.Sync();
        if (panel.CurrentState != LeaderboardPanel.State.Populated)
            rig.Fail("STAGE", "leaderboard", "the board is " + panel.CurrentState + ", not populated");
        Judge(rig, panel, board);
        if (board == LeaderboardBoards.BoostedRuns) SixIcons(rig, panel);
    }

    // A row with all six power-up bits shows all six icons, inside the row and clear of its numbers.
    static void SixIcons(ScreenFitRig rig, LeaderboardPanel panel)
    {
        Canvas.ForceUpdateCanvases();
        var row = panel.PanelRoot.Find("List/Rows/Row0") as RectTransform;
        var used = row != null ? row.Find("PowerUps") : null;
        if (used == null || used.childCount != 6) { rig.Fail("LBICONS", "Row0", "shows " + (used == null ? 0 : used.childCount) + " of 6 power-up icons"); return; }
        Rect inRow = rig.PixelRect(row);
        foreach (RectTransform icon in used)
        {
            var img = icon.GetComponent<UnityEngine.UI.Image>();
            Rect at = rig.PixelRect(icon);
            if (img == null || img.sprite == null || at.xMin < inRow.xMin || at.xMax > inRow.xMax + 1f || at.yMin < inRow.yMin - 1f || at.yMax > inRow.yMax + 1f)
                rig.Fail("LBICONS", "Row0", "an icon is missing or leaves the row", at);
            foreach (var t in row.GetComponentsInChildren<Text>())
            {
                Rect glyphs; float px; bool cut;
                if (t.isActiveAndEnabled && rig.MeasureText(t, out glyphs, out px, out cut) && Shrink(glyphs, 1f).Overlaps(at))
                    rig.Fail("LBICONS", "Row0", "an icon is drawn over \"" + t.text + "\"", at);
            }
        }
    }

    // ---- the judge ----

    sealed class Drawn
    {
        public Text text;
        public Rect glyphs, box;
        public float fontPx;
        public string name;
        public Transform row;
    }

    static void Judge(ScreenFitRig rig, LeaderboardPanel panel, string board)
    {
        Canvas.ForceUpdateCanvases();
        var list = panel.PanelRoot.Find("List") as RectTransform;
        Rect listRect = list != null ? rig.PixelRect(list) : default(Rect);
        Rect panelRect = rig.PixelRect(panel.PanelRoot);
        var drawn = new List<Drawn>();
        int names = 0, shortestCut = int.MaxValue, shortestWide = int.MaxValue;
        foreach (var t in panel.PanelRoot.GetComponentsInChildren<Text>())
        {
            if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < .05f) continue;
            Rect glyphs; float fontPx; bool truncated;
            if (!rig.MeasureText(t, out glyphs, out fontPx, out truncated)) continue;
            bool inList = list != null && t.transform.IsChildOf(list);
            // a row only partly scrolled into the list's viewport is clipped by it on purpose
            if (inList && (glyphs.yMin < listRect.yMin - 1f || glyphs.yMax > listRect.yMax + 1f)) continue;
            Rect box = rig.PixelRect(t.rectTransform);
            string name = ScreenFitRig.PathOf(t.transform) + " \"" + t.text.Replace("\n", " ") + "\"";
            var d = new Drawn { text = t, glyphs = glyphs, box = box, fontPx = fontPx, name = name, row = RowOf(t.transform) };
            drawn.Add(d);

            float lean = fontPx * .3f;   // the bold italic's slant past the last advance
            if (glyphs.xMin < box.xMin - 1f || glyphs.xMax > box.xMax + 1f + lean)
                rig.Fail("LBFIT", name, "glyphs x " + glyphs.xMin.ToString("F0") + ".." + glyphs.xMax.ToString("F0") + " leave the box x "
                         + box.xMin.ToString("F0") + ".." + box.xMax.ToString("F0") + " (size " + t.fontSize + ")", glyphs);
            if (glyphs.xMin < panelRect.xMin || glyphs.xMax > panelRect.xMax || glyphs.yMin < panelRect.yMin || glyphs.yMax > panelRect.yMax)
                rig.Fail("LBFIT", name, "glyphs leave the panel", glyphs);
            if (truncated) rig.Fail("LBFIT", name, "cut off by its box", glyphs);
            // nothing outside the scrolling list is drawn over it (its clipped last row on a short panel)
            if (!inList && list != null && Shrink(glyphs, 1f).Overlaps(listRect))
                rig.Fail("LBOVERLAP", name, "drawn over the row list", glyphs);
            int floor = t.name == "Name" ? LeaderboardPanel.NameMinSize : 16;
            if (t.fontSize < floor) rig.Fail("LBFIT", name, "drawn at " + t.fontSize + " units, under the " + floor + " floor", glyphs);
            float pt = fontPx / rig.device.pxPerPt;
            if (pt < ScreenFitRig.MinTextPt) rig.Fail("LBFIT", name, "type is " + pt.ToString("F1") + " pt/dp on the device", glyphs);
            string parent = t.transform.parent != null ? t.transform.parent.name : "";
            bool oneLine = t.name == "Name" || t.name == "Rank" || t.name.StartsWith("Cell_") || t.name == "Value" || t.name == "Count"
                           || (t.name == "Label" && (parent.StartsWith("Header_") || parent.StartsWith("Tab_"))) || t.name == "YourRank";
            if (oneLine && glyphs.height > fontPx * 1.9f) rig.Fail("LBFIT", name, "wraps onto a second line", glyphs);
            if (t.name == "Name")
            {
                names++;
                if (t.text.EndsWith(LeaderboardPanel.Ellipsis))
                {
                    string kept = t.text.Substring(0, t.text.Length - LeaderboardPanel.Ellipsis.Length);
                    if (WideOnly(kept)) shortestWide = Mathf.Min(shortestWide, VisibleChars(kept));
                    else shortestCut = Mathf.Min(shortestCut, VisibleChars(kept));
                }
            }
        }
        // No two labels' glyphs touch (1 px of anti-aliasing allowed).
        for (int i = 0; i < drawn.Count; i++)
            for (int j = i + 1; j < drawn.Count; j++)
            {
                var a = drawn[i]; var b = drawn[j];
                if (a.text.transform.IsChildOf(b.text.transform) || b.text.transform.IsChildOf(a.text.transform)) continue;
                Rect ra = Shrink(a.glyphs, 1f), rb = Shrink(b.glyphs, 1f);
                if (ra.Overlaps(rb))
                    rig.Fail("LBOVERLAP", a.name + " + " + b.name, "glyphs overlap", Rect.MinMaxRect(Mathf.Max(ra.xMin, rb.xMin), Mathf.Max(ra.yMin, rb.yMin),
                                                                                                  Mathf.Min(ra.xMax, rb.xMax), Mathf.Min(ra.yMax, rb.yMax)));
            }
        if (names < 4) rig.Fail("STAGE", "leaderboard", "only " + names + " names drawn");
        if (shortestCut != int.MaxValue && shortestCut < MinNameChars)
            rig.Fail("LBNAME", "names", "a long name keeps only " + shortestCut + " characters before its ellipsis (want " + MinNameChars + ")");
        if (shortestWide != int.MaxValue && shortestWide < MinWideNameChars)
            rig.Fail("LBNAME", "names", "a long wide-glyph name keeps only " + shortestWide + " characters before its ellipsis (want " + MinWideNameChars + ")");
        log.Add(rig.device.id + " " + board + (panel.SharedMode ? " shared" : " native") + ": panel " + panel.PanelSize.x.ToString("F0")
                + " units wide, name column " + panel.MainNameWidth.ToString("F0") + ", shortest cut name " + (shortestCut == int.MaxValue ? "-" : shortestCut + " chars")
                + " (wide glyphs " + (shortestWide == int.MaxValue ? "-" : shortestWide + " chars") + ")");
    }

    static bool WideOnly(string s)
    {
        foreach (char c in s) if (c != 'W' && c != 'M' && c < '\u2E80') return false;
        return s.Length > 0;
    }

    static int VisibleChars(string s)
    {
        int n = 0;
        for (int i = 0; i < s.Length; i++) { if (char.IsLowSurrogate(s[i])) continue; n++; }
        return n;
    }

    static Transform RowOf(Transform t)
    {
        for (var p = t; p != null; p = p.parent) if (p.name.StartsWith("Row")) return p;
        return null;
    }

    static Rect Shrink(Rect r, float by) { return Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by); }
}
