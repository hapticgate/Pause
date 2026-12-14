using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// THE TAGS SAY WHAT THEY MEAN (TagPalette; user, 2026-12-01: "i really wanna do something about all the 'red' themed
// tags", red_tags_proposal_v1 approved): red is for real, immediate danger only.
//
//   * no script but the palettes names AkiraPalette's (or the codex's) reds: every tag picks a TagPalette role;
//   * TagPalette's danger colours are only named by the scripts that draw real danger (a hit, the locked climb, a boss
//     arriving, death, a destructive button, the danger card itself);
//   * the tags that used to be red (score popups, chain and speed badges, FREE SHOT, NEW, hints, the dock's prices, the
//     codex's selection, the altitude calls but the lock) are not danger red now, and the title slabs' palette swaps
//     carry no danger red pixel;
//   * the strobe stays under 3 flashes a second, holds while the world is frozen;
//   * the danger card (DangerCard / WorldBanner.LayoutCard) fits every screen, phone to tablet, for every line it shows.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod TagPaletteTest.Run
public static class TagPaletteTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[TAGS] PASS  " : "[TAGS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        Sources();
        Outputs();
        Slabs();
        Strobe();
        CardFits();
        Debug.Log("[TAGS] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // ---- the sources ----

    // The palettes themselves.
    static readonly string[] PaletteFiles = { "UI/AkiraPalette.cs", "UI/TagPalette.cs", "Codex/CodexPalette.cs" };

    // The scripts that draw real danger: the only ones that may name TagPalette's danger colours.
    public static readonly string[] DangerFiles =
    {
        "UI/TagPalette.cs", "UI/DangerCard.cs", "UI/DangerCardGraphic.cs",
        "UI/HudStyler.cs",                              // the SPEED flash on a hit; PAUSES strobing at 1 left
        "UI/ScoreHud.Status.cs",                        // the HEARTS row strobing on the last heart
        "UI/DeathPanelView.cs",                         // KILLED BY
        "Gameplay/KillCam/KilledBanner.cs",             // KILLED
        "Bosses/BossWarningHud.cs", "Bosses/BossWarningSlabGraphic.cs", "Bosses/BossIntroUI.cs",   // a boss arriving
        "Worlds/WorldBanner.cs", "Worlds/Altitude/AltitudeGlitchText.cs",                          // the locked climb
        "UI/Leaderboard/LeaderboardSettingsPanel.cs",   // DELETE MY SHARED SCORES
    };

    static readonly Regex OldRed = new Regex(@"\b(AkiraPalette|CodexPalette)\.(Red|RedHi|RedShadow)\b");
    static readonly Regex DangerName = new Regex(@"\bTagPalette\.(Danger|DangerText|DangerShade|StrobeDim)\b");

    static void Sources()
    {
        string root = Path.Combine(Application.dataPath, "Scripts");
        var oldRed = new List<string>();
        var danger = new List<string>();
        int files = 0;
        foreach (var path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string rel = path.Substring(root.Length + 1).Replace('\\', '/');
            files++;
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = lines[i];
                int comment = code.IndexOf("//");
                if (comment >= 0) code = code.Substring(0, comment);
                if (OldRed.IsMatch(code) && System.Array.IndexOf(PaletteFiles, rel) < 0) oldRed.Add(rel + ":" + (i + 1));
                if (DangerName.IsMatch(code) && System.Array.IndexOf(DangerFiles, rel) < 0) danger.Add(rel + ":" + (i + 1));
            }
        }
        Check("scanned the scripts (" + files + " files)", files > 300);
        // THE DUST LEVEL-UP SCREENS (Gameplay/Progression: the level bar, the pick's cards, the chest opening) take every
        // colour from the palettes -- no colour literal of their own, so a rarity or a button can never drift off the
        // game's tag colours -- and their buttons and titles go through the shared ThemedButton look.
        var rawColour = new Regex(@"new\s+Color(32)?\s*\(|\bHex\s*\(|ColorUtility\.TryParseHtmlString");
        var literals = new List<string>();
        int progression = 0;
        foreach (var path in Directory.GetFiles(Path.Combine(root, "Gameplay/Progression"), "*.cs", SearchOption.AllDirectories))
        {
            progression++;
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = lines[i];
                int comment = code.IndexOf("//");
                if (comment >= 0) code = code.Substring(0, comment);
                if (rawColour.IsMatch(code)) literals.Add(Path.GetFileName(path) + ":" + (i + 1));
            }
        }
        Check("the dust level-up screens (" + progression + " files) use palette colours only: no colour literal" + (literals.Count > 0 ? " (" + string.Join(", ", literals) + ")" : ""),
              progression >= 10 && literals.Count == 0);
        string pick = File.ReadAllText(Path.Combine(root, "Gameplay/Progression/DronePickView.cs"));
        Check("... and the pick's cards, REROLL button and titles are the themed plate and label (ThemedButton)",
              pick.Contains("ThemedButton.NewPlate(\"Plate\", rows[i]") && pick.Contains("ThemedButton.NewPlate(\"Plate\", rerollBox") && pick.Contains("ThemedButton.StyleLabel(t, ink)"));
        Check("no script names AkiraPalette's / the codex's reds outside the palettes: every tag picks a TagPalette role" +
              (oldRed.Count > 0 ? " (" + string.Join(", ", oldRed) + ")" : ""), oldRed.Count == 0);
        Check("danger red is only named by the scripts that draw real danger" +
              (danger.Count > 0 ? " (" + string.Join(", ", danger) + ")" : ""), danger.Count == 0);
    }

    // ---- what the tags that used to be red are now ----

    static void NotDanger(string what, Color c)
    {
        Check(what + " is not danger red (" + ColorUtility.ToHtmlStringRGB(c) + ")", !TagPalette.IsDangerRed(c));
    }

    static void Outputs()
    {
        foreach (RunScore.Source src in System.Enum.GetValues(typeof(RunScore.Source)))
        {
            NotDanger("the " + src + " popup", ScoreHud.StyleFor(src, false).colour);
            NotDanger("the chained " + src + " popup", ScoreHud.StyleFor(src, true).colour);
        }
        Check("a chained kill and a boss pop in reward gold",
              ScoreHud.StyleFor(RunScore.Source.Kill, true).colour == TagPalette.Reward && ScoreHud.StyleFor(RunScore.Source.Boss, false).colour == TagPalette.Reward);
        for (float m = 1f; m <= 4f; m += .25f) NotDanger("the SPD x" + m + " badge", ScoreHud.SpeedBadgeColour(m));
        Check("the top speed tier is reward gold", ScoreHud.SpeedBadgeColour(3f) == TagPalette.Reward);
        NotDanger("the dock's warning", DockArt.Warn);
        NotDanger("a price out of reach", DockArt.Unaffordable);
        NotDanger("the codex's selection", CodexUi.Select);
        NotDanger("the codex's lock", CodexUi.LockTint);
        NotDanger("the reward colour", TagPalette.Reward);
        NotDanger("the warn colour", TagPalette.Warn);
        NotDanger("the info colours", TagPalette.Info);
        NotDanger("the info plate", TagPalette.InfoPlate);
        NotDanger("the neutral colour", TagPalette.Neutral);
        Check("brand red is kept apart from the danger role by name (the logo, the red pause atom)", TagPalette.Brand == AkiraPalette.Red);

        // the altitude calls: only the locked climb is danger; the calm climb is info, the tally a reward
        Check("the locked climb is danger", AltitudeChange.BannerRole(AltitudeTuning.LockBanner("Desert")) == TagPalette.Role.Danger &&
                                            AltitudeChange.BannerRole(AltitudeTuning.LockBanner("Tide")) == TagPalette.Role.Danger);
        Check("ALTITUDE RESTORED is info, the LOW PASS tally a reward",
              AltitudeChange.BannerRole(AltitudeTuning.RestoredBanner) == TagPalette.Role.Info &&
              AltitudeChange.BannerRole(AltitudeChange.TallyLine(1234, 56)) == TagPalette.Role.Reward);
        Check("a banner says danger only in the alarm style by default",
              WorldBanner.DefaultRole(WorldBanner.Style.Alarm) == TagPalette.Role.Danger && WorldBanner.DefaultRole(WorldBanner.Style.Classic) == TagPalette.Role.Info);
        Check("the kickers read: '" + BossWarningConfig.Title + "', '" + AltitudeTuning.DescentKicker + "', '" + AltitudeTuning.LockKicker + "', '" + AltitudeTuning.ClimbKicker + "'",
              BossWarningConfig.Title == "WARNING // BOSS" && AltitudeTuning.DescentKicker == "WARNING // GRAVITY WELL" &&
              AltitudeTuning.LockKicker == "WARNING // ALTITUDE LOCKED" && AltitudeTuning.ClimbKicker == "ALTITUDE // CLIMB");
        Check("no percentage on the danger card", !BossWarningConfig.Title.Contains("%") && !AltitudeTuning.DescentTitle.Contains("%"));
    }

    // ---- the slabs ----

    static void Slabs()
    {
        var roles = (TagPalette.Role[])System.Enum.GetValues(typeof(TagPalette.Role));
        foreach (var r in roles)
            Check("a " + r + " slab ships (" + TagPalette.Slab(r) + ")", Resources.Load<Sprite>(TagPalette.Slab(r)) != null);
        foreach (var name in new[] { TagPalette.SlabInfo, TagPalette.SlabWarn, TagPalette.SlabReward })
        {
            var px = Pixels("Assets/Art/Resources/" + name + ".png", out int n);
            int red = 0, opaque = 0;
            foreach (var p in px)
            {
                if (p.a < 128) continue;
                opaque++;
                if (TagPalette.IsDangerRed(p)) red++;
            }
            Check(name + ": an exact palette swap of dp_slab, no danger red left (" + red + " of " + opaque + " px)", n > 0 && opaque > 1000 && red == 0);
        }
        var src = Pixels("Assets/Art/Resources/" + TagPalette.SlabDanger + ".png", out int sn);
        var info = Pixels("Assets/Art/Resources/" + TagPalette.SlabInfo + ".png", out int inn);
        bool sameShape = sn == inn && sn > 0;
        for (int i = 0; sameShape && i < src.Length; i++) sameShape &= src[i].a == info[i].a;
        Check("the swaps keep dp_slab's shape pixel for pixel", sameShape);
    }

    static Color32[] Pixels(string asset, out int n)
    {
        n = 0;
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), asset);
        if (!File.Exists(path)) return new Color32[0];
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        var px = tex.GetPixels32();
        n = px.Length;
        Object.DestroyImmediate(tex);
        return px;
    }

    // ---- the strobe ----

    static void Strobe()
    {
        Check("the strobe is under 3 flashes a second (" + TagPalette.StrobeHz + ")", TagPalette.StrobeHz > 0f && TagPalette.StrobeHz < 3f);
        int changes = 0;
        bool last = TagPalette.StrobeOn(0f);
        for (int i = 1; i <= 600; i++)
        {
            bool now = TagPalette.StrobeOn(i / 600f * 2f);
            if (now != last) changes++;
            last = now;
        }
        Check("over 2 s it changes " + changes + " times (at most 2 x 2 x 3 = 12)", changes > 0 && changes <= 12);
        Check("it starts lit", TagPalette.StrobeOn(0f) && TagPalette.StrobeOn(-1f));
        Check("its clock holds while the world is frozen", TagPalette.StrobeDt(.1f, 0f) == 0f && TagPalette.StrobeDt(.1f, 1f) == .1f);
        var dim = TagPalette.Danger * TagPalette.StrobeDim;
        Check("its dim pose takes danger red to the blood shade", Mathf.Abs(dim.r - TagPalette.DangerShade.r) < .01f &&
              Mathf.Abs(dim.g - TagPalette.DangerShade.g) < .01f && Mathf.Abs(dim.b - TagPalette.DangerShade.b) < .01f);
    }

    // ---- the danger card fits ----

    struct Device
    {
        public string name;
        public int w, h;
        public Rect safe;
        public Device(string name, int w, int h, Rect safe) { this.name = name; this.w = w; this.h = h; this.safe = safe; }
    }

    static readonly Device[] Devices =
    {
        new Device("480x854", 480, 854, new Rect(0, 0, 480, 854)),
        new Device("720x1280", 720, 1280, new Rect(0, 0, 720, 1280)),
        new Device("iPhone 15 1179x2556", 1179, 2556, new Rect(0, 102, 1179, 2556 - 177 - 102)),
        new Device("1080x2640", 1080, 2640, new Rect(0, 63, 1080, 2640 - 63 - 120)),
        new Device("flip cover 948x1048", 948, 1048, new Rect(0, 0, 948, 1048)),
        new Device("iPad 2048x2732", 2048, 2732, new Rect(0, 40, 2048, 2732 - 48 - 40)),
        new Device("landscape 2400x1080", 2400, 1080, new Rect(96, 0, 2400 - 192, 1080)),
    };

    static void CardFits()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        Check("the card's face (Orbitron Bold) loads", font != null);
        if (font == null) return;
        var cards = new List<(string kicker, string title, WorldBanner.Style style)>
        {
            (AltitudeTuning.DescentKicker, AltitudeTuning.DescentTitle, WorldBanner.Style.Alarm),
            (AltitudeTuning.ClimbKicker, AltitudeTuning.AscendBanner, WorldBanner.Style.Classic),
            (AltitudeTuning.LockKickerFor(AltitudeTuning.LockBanner("Desert")), AltitudeTuning.LockBanner("Desert"), WorldBanner.Style.Alarm),
            (AltitudeTuning.LockKickerFor(AltitudeTuning.LockBanner("Tide")), AltitudeTuning.LockBanner("Tide"), WorldBanner.Style.Alarm),
            (AltitudeTuning.LockKickerFor(AltitudeTuning.LockBanner(null)), AltitudeTuning.LockBanner(null), WorldBanner.Style.Alarm),
        };
        foreach (var b in BossCatalog.All)
            if (b != null) cards.Add((BossWarningConfig.Title, b.name, WorldBanner.Style.Alarm));
        foreach (var d in Devices)
        {
            int bad = 0;
            string worst = "";
            int minType = int.MaxValue;
            foreach (var c in cards)
            {
                var fit = WorldBanner.LayoutCard(c.kicker, c.title, c.style, new Vector2(d.w, d.h), d.safe, font);
                float m = WorldBanner.SafeMargin * fit.Scale - .5f;
                Rect r = fit.CardScreenRect;
                bool inside = r.xMin >= d.safe.xMin + m && r.xMax <= d.safe.xMax - m && r.yMin >= d.safe.yMin + m && r.yMax <= d.safe.yMax - m;
                bool column = fit.KickerWidth <= fit.ContentWidth + .5f && fit.TextWidth <= fit.ContentWidth + .5f;
                bool rows = fit.KickerY > fit.TitleY && fit.BarY < (fit.Subtitle != null ? fit.SubY : fit.TitleY) &&
                            fit.KickerY + fit.KickerSize * .7f <= fit.Slab.y * .5f && fit.BarY - fit.BarHeight * .5f >= -fit.Slab.y * .5f;
                if (!(fit.IsCard && fit.Fits && inside && column && rows)) { bad++; worst = c.kicker + " / " + c.title.Replace("\n", " / ") + " " + r; }
                minType = Mathf.Min(minType, fit.FontSize);
            }
            Check(d.name + ": every danger card (" + cards.Count + ") fits the safe area, its kicker and title inside the type column" +
                  (bad > 0 ? " (" + bad + " not: " + worst + ")" : ""), bad == 0);
            Check(d.name + ": the titles stay readable (" + minType + " units at the smallest)", minType >= WorldBanner.HardMinFontSize);
        }
    }
}
