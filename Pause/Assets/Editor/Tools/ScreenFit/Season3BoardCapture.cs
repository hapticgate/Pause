using System;
using System.IO;
using UnityEngine;

// Season 3 (docs/season-3-board.md): one still sheet of the shared leaderboard on a phone (1080 x 2340) or another device: the
// panel on the S3 board (the default, "SEASON 3" under the tabs; every Season 3 row above every older row, a player who has not
// played Season 3 yet keeps their Season 2 row, below them, with an S2 badge; each row shows when the player was last seen), VIEW ALL on S3, and VIEW ALL switched to S2 (the frozen Season 2
// archive, its Season 1 rows badged S1).
//   SEASON3_SHEET = the sheet's path (else SHOWCASE_DIR / SCREEN_FIT_DIR / Builds/Season3Board + season3_board.png)
//   SEASON3_DEVICE = the FitDevice id (default and-1080x2340-notch; flip7-cover-948x1048 for the foldable cover)
//   scripts/unity-batch.sh -executeMethod Season3BoardCapture.Run   (needs a GPU: no -nographics)
public static class Season3BoardCapture
{
    static readonly string[] Names =
    {
        "NOVA_RIDER", "KANEDA", "TETSUO", "KEI", "AKIRA", "YAMAGATA", "KAI", "KAORI", "RYU", "MIYAKO", "COLONEL", "TAKASHI",
    };

    public static void Run()
    {
        string sheet = Environment.GetEnvironmentVariable("SEASON3_SHEET");
        string dir = Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Environment.GetEnvironmentVariable("SCREEN_FIT_DIR") ?? "Builds/Season3Board";
        if (string.IsNullOrEmpty(sheet)) sheet = Path.Combine(dir, "season3_board.png");
        Directory.CreateDirectory(dir);
        string deviceId = Environment.GetEnvironmentVariable("SEASON3_DEVICE") ?? "and-1080x2340-notch";
        var device = FitDevice.Find(deviceId);
        if (device == null) { Debug.LogError("[SEASON3] unknown device id " + deviceId); UnityEditor.EditorApplication.Exit(1); return; }
        var frames = new[] { "panel_s3", "viewall_s3", "viewall_s2" };
        var files = new string[frames.Length];
        using (new TestHarness.Sandbox())
        {
            for (int i = 0; i < frames.Length; i++)
            {
                string frame = frames[i];
                var screen = new FitScreen { id = "season3-" + frame, fullBleed = true, scene = "leaderboardS3", title = frame, stage = r => Stage(r, frame) };
                files[i] = Path.Combine(dir, "season3_" + frame + ".png");
                var shot = ScreenFitRunner.Run(screen, device, files[i], 0);
                Debug.Log("[SEASON3] " + frame + " err=" + shot.error + " failures=" + shot.failures);
                foreach (var f in shot.findings) if (!f.waived) Debug.Log("[SEASON3]   " + f.kind + " " + f.element + ": " + f.detail);
            }
        }
        Stitch(files, sheet);
        Debug.Log("[SEASON3] sheet " + Path.GetFullPath(sheet));
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Stage(ScreenFitRig rig, string frame)
    {
        PlayerPrefs.SetString("HasDoneTut", "true");
        MenuStyler.StyleScene();
        LeaderboardService.Instance = new LeaderboardService(new FakeLeaderboards(), () => 0f) { Ios = rig.device.ios };
        for (int t = 0; t < 2; t++) for (int c = 0; c < 3; c++)
            foreach (int s in SeasonConfig.BoardSeasons) PlayerPrefs.DeleteKey(SharedLeaderboardService.CacheKey((SharedTable)t, (SharedColumn)c, s));
        PlayerPrefs.SetInt(SharedLeaderboardService.SharingKey, 1);
        PlayerPrefs.SetInt(SharedLeaderboardService.BoardSeasonKey, SeasonConfig.BoardSeason);
        var fake = new FakeSharedBoard();
        for (int t = 0; t < 2; t++)
        {
            // Season 3, a few days in: five pilots have a Season 3 score; three more are still on 1.4.x (Season 2 rows, kept
            // on the board with an S2 badge until they play Season 3).
            for (int i = 0; i < 8; i++)
                fake.Seed((SharedTable)t, "p" + i, Row(Names[(i + 2) % Names.Length], i, 184000 - i * 21350, 4200 - i * 310, 9 - i, i % 3 == 1 ? SeasonConfig.ArchiveSeason : SeasonConfig.BoardSeason, t, i % 3 == 0 ? 2 : 30));
            fake.Seed((SharedTable)t, fake.Uid, Row("KANEDA", 3, 97500, 2600, 6, SeasonConfig.BoardSeason, t, 5));
            // The Season 2 archive: the final standings, three players who never played Season 2 (S1 badge).
            for (int i = 0; i < 12; i++)
                fake.SeedArchive((SharedTable)t, "a" + i, Row(Names[(i + 5) % Names.Length], i + 1, 2410000 - i * 137000, 9900 - i * 500, 21 - i,
                                                             i % 4 == 2 ? 0 : SeasonConfig.ArchiveSeason, t, 40 + i * 9));
            fake.SeedArchive((SharedTable)t, fake.Uid, Row("KANEDA", 3, 1288000, 8100, 15, SeasonConfig.ArchiveSeason, t, 60));
        }
        var svc = new SharedLeaderboardService(fake, () => 0f)
        {
            PlatformSignedIn = () => true,
            Disconnected = () => false,
            PlayerName = () => "KANEDA",
            UnixNow = () => 1700000000,
        };
        SharedLeaderboardService.Instance = svc;
        var screen = new Vector2(rig.W, rig.H);
        if (frame == "panel_s3")
        {
            var panel = LeaderboardPanel.Open(LeaderboardService.Instance, null, screen, rig.device.Safe, true, svc);
            rig.Sync();
            panel.SendMessage("Update");
        }
        else
        {
            var view = LeaderboardFullView.Open(svc, SharedTable.Main, SharedColumn.Score, null, screen, rig.device.Safe);
            rig.Sync();
            if (frame == "viewall_s2") view.SelectSeason(SeasonConfig.ArchiveSeason);
            rig.Sync();
        }
        rig.Ignore("Canvas");
    }

    static SharedDoc Row(string name, int ship, long score, long dust, int worlds, int season, int table, int daysAgo)
    {
        var d = new SharedDoc { name = name, platform = ship % 2 == 0 ? SharedBoardLimits.Android : SharedBoardLimits.Ios, season = season };
        var run = SharedRun.Blank();
        run.score = score; run.dust = dust * 100; run.worlds = worlds;
        run.ship = 1 + ship % 9; run.skin = ship % 3; run.hearts = 3 + ship % 3; run.endHearts = ship % 2; run.pauses = ship % 4;
        run.powerUps = table == 1 ? 1 + ship % 3 : 0;
        d.Offer(run);
        d.rounds = 20 + ship * 13; d.hasRounds = true;
        d.level = ship % 5 == 4 ? 0 : 6 + ship * 3;   // the highest LV reached; every fifth row is from before the field (a dash)
        d.updatedAtMs = LeaderboardAge.NowMs - daysAgo * 24L * 3600000L;
        // The board's label is the last login ("SEEN 3D AGO"): a third of the update age, and every fourth row is a player
        // on an older build with no lastSeen, which falls back to its update time.
        if (ship % 4 != 3) d.lastSeenMs = LeaderboardAge.NowMs - (daysAgo / 3) * 24L * 3600000L - (daysAgo % 3 + 1) * 3600000L;
        return d;
    }

    // The frames side by side, scaled to half size, on the game's night colour with a gap.
    static void Stitch(string[] files, string path)
    {
        const int gap = 24;
        var texs = new Texture2D[files.Length];
        int w = 0, h = 0;
        for (int i = 0; i < files.Length; i++)
        {
            texs[i] = new Texture2D(2, 2);
            if (!File.Exists(files[i]) || !texs[i].LoadImage(File.ReadAllBytes(files[i]))) { Debug.LogError("[SEASON3] missing " + files[i]); return; }
            w += texs[i].width / 2 + (i > 0 ? gap : 0);
            h = Mathf.Max(h, texs[i].height / 2);
        }
        var sheet = new Texture2D(w + 2 * gap, h + 2 * gap, TextureFormat.RGBA32, false);
        var fill = new Color32[sheet.width * sheet.height];
        Color32 bg = AkiraPalette.Night0;
        for (int i = 0; i < fill.Length; i++) fill[i] = bg;
        sheet.SetPixels32(fill);
        int x = gap;
        foreach (var t in texs)
        {
            int tw = t.width / 2, th = t.height / 2;
            for (int yy = 0; yy < th; yy++)
                for (int xx = 0; xx < tw; xx++)
                    sheet.SetPixel(x + xx, gap + (h - th) + yy, t.GetPixelBilinear((xx + .5f) / tw, (yy + .5f) / th));
            x += tw + gap;
        }
        sheet.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllBytes(path, sheet.EncodeToPNG());
    }
}
