using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Spire's OWN elite launch docks (SpireDocks.cs, the world's five: hubcradle, tanklid, deckhangar, drumbay, yardlift -- Carillon, Steam Kettle, Gale Vane,
// Arc Rigger, Rivet Press), the way DesertDockTest / StormDockTest hold theirs:
//
//   table    five LandingKinds + launchFrom words that parse, a DockTable that agrees with them, each band's docks (v1 Anchor Ward: yardlift + tanklid,
//            v2 Tether Ring: hubcradle, v3 Listening Deck: deckhangar, v4 Ballast Basin: tanklid + yardlift, v5 Conductor Gallery: drumbay) and every
//            Spire elite's launchFrom has a site in its band (the five expected elites until the defs exist, the defs themselves once they do)
//   tints    a DockGrade row for every dock on every one of the five ground sets (+ the mean), a darkening grey in .55..1
//   art      the docks atlas holds six DISTINCT cells per dock; by PIXEL DIFF against cell 0: the lamp cell changes only a few pixels round the lamp, the
//            difference grows 2 < 3 < 4 (cell 4, fully open, has the largest) with half-shut 5 between, EVERY changed pixel of every cell lies inside the
//            hatch region (the doors), outside it the frame is cell 0 byte for byte (no halo, no flash), the panel pixels are COPIED (each changed pixel
//            of a door cell is a closed-drawing pixel slid by whole pixels, or the open bay / steam), the open cell is the registered OPEN drawing with
//            soft steam over part of the bay, and no cell is a flat slab
//   ground   on each real ground set the story puts each dock where alive.json says (tile texels, scale), on ground verified by eye on the painted tile
//            (SpireGround), one dock on the ground at a time, in a darkening tint, drawn at a fixed share of the tile, an emerge site of its own kind
//            with the pad point on the drawing; an elite parks in it and the strip plays idle, opening, open, hold, closing, idle (no blink cell)
//   budget   the docks atlas stays small
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites SpireDockTest
public static class SpireDockTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SDK] PASS  " : "[SDK] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    const string Folder = "Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3/";
    const string Src = "Assets/Art/Worlds/Spire/backdrop_v3~/src~/";
    const int Cell = 192;
    const float TileW = 896f, TileH = 4096f;
    static Transform pilot;

    // the elite that launches from each dock, the band sets (variants) that carry it
    static readonly (string key, string word, LandingKind kind, int[] variants)[] Elites =
    {
        ("spire_elite_carillon", "hubcradle", LandingKind.SpireHubCradle, new[] { 2 }),
        ("spire_elite_steam_kettle", "tanklid", LandingKind.SpireTankLid, new[] { 1, 4 }),
        ("spire_elite_gale_vane", "deckhangar", LandingKind.SpireDeckHangar, new[] { 3 }),
        ("spire_elite_arc_rigger", "drumbay", LandingKind.SpireDrumBay, new[] { 5 }),
        ("spire_elite_rivet_press", "yardlift", LandingKind.SpireYardLift, new[] { 1, 4 }),
    };

    // the dock (SpireDockTuning index), its source drawing, where its lamp is (cell px, y from the TOP) and the offsets its panels slide
    // (build_spire_docks.py: DOCKS pieces x T), as (vx, vy) at t = 1 with y DOWN
    static readonly (string tag, string src, int lx, int ly, Vector2[] slide)[] Docks =
    {
        ("hubcradle", "hub_cradle", 96, 40, Wedges()),
        ("tanklid", "tank_lid", 136, 52, new[] { new Vector2(34f, 4f) }),
        ("deckhangar", "deck_hangar", 44, 44, new[] { new Vector2(0f, -78f) }),
        ("drumbay", "drum_bay", 96, 26, new[] { new Vector2(-14f, 0f), new Vector2(14f, 0f) }),
        ("yardlift", "yard_lift", 95, 35, new[] { new Vector2(-22f, 0f), new Vector2(22f, 0f) }),
    };
    static readonly Dictionary<int, float> OpenAt = new Dictionary<int, float> { { 2, .33f }, { 3, .70f }, { 4, 1f }, { 5, .48f } };

    static Vector2[] Wedges()
    {
        var v = new Vector2[8];
        for (int k = 0; k < 8; k++)
        {
            float mid = -Mathf.PI + k * Mathf.PI / 4 + Mathf.PI / 8 + Mathf.PI / 8;
            v[k] = new Vector2(Mathf.Cos(mid) * 47f, Mathf.Sin(mid) * 47f);
        }
        return v;
    }

    // The painted ground each story site stands on, verified by eye on the real mid tile (reviews/spire-elites-wire/docks/place_*.png): a rect
    // (x0, y0, x1, y1) or an ellipse (cx, cy, rx, ry) in tile texels (y from the top); the dock's structure (disc of .85 x 96 x scale) must lie inside it.
    // v1 yardlift: the packed dirt flank west of the Gate Yard   v1 tanklid: the slate roof of Foundry Row's middle shed   v2 hubcradle: the Hub Dock's brass
    // plaza on its island   v3 deckhangar: the flat ring-deck patch between the dishes   v4 tanklid: the tank farm's ballast tank   v4 yardlift: the concrete apron
    // v5 drumbay: the Gallery ring deck beside the drums
    static readonly (int v, string tag, bool ellipse, float a, float b, float c, float d)[] SpireGround =
    {
        (1, "yardlift", false, 0f, 3780f, 170f, 3985f),
        (1, "tanklid", false, 620f, 1612f, 752f, 1682f),
        (2, "hubcradle", true, 445f, 4090f, 215f, 175f),
        (3, "deckhangar", false, 160f, 1170f, 320f, 1330f),
        (4, "tanklid", false, 150f, 520f, 460f, 760f),
        (4, "yardlift", false, 0f, 3860f, 896f, 4060f),
        (5, "drumbay", false, 190f, 1120f, 320f, 1290f),
    };

    [System.Serializable] class Rect2 { public string n; public int x, y, w, h; }
    [System.Serializable] class Atlas { public int sheetW, sheetH; public Rect2[] sprites; }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EliteCatalog.Reload();
            Table();
            Tints();
            Art();
            Ground();
            Budget();
        }
        finally
        {
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            LandingSites.Override = null;
            ClimbBands.End();
            ClimbBands.SeedOverride = -1;
            RunScore.EndRun(RunScore.RunId);
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            startMenu.youAreInTutorial = false;
        }
        Debug.Log("[SDK] failures: " + fails);
        return fails;
    }

    // ---- the table ---------------------------------------------------------------------------------

    static void Table()
    {
        var t = SpireDockTuning.Table;
        bool parse = true;
        for (int i = 0; i < SpireDockTuning.Names.Length; i++)
        {
            string w = SpireDockTuning.Names[i];
            parse &= LandingSite.KindOf(w) == SpireDockTuning.Kinds[i] && LandingSite.Accepts(w, SpireDockTuning.Kinds[i]) && !LandingSite.Accepts(w, LandingKind.Gantry) &&
                     !LandingSite.Accepts(w, LandingKind.DesertCanyonDock) && t.closed[i] == w + "_00" && t.open[i] == w + "_04" && t.HasLaunchStrip(i);
        }
        Check("the five docks (hubcradle, tanklid, deckhangar, drumbay, yardlift) each parse to their own LandingKind and the table agrees", parse && t.names.Length == 5 && t.kinds.Length == 5 && t.pads.Length == 5);
        Check("Spire's table is not Desert's (its own kinds, a cell size for the story sites' scale)", t != DesertTuning.Table && t.cellPx == SpireDockTuning.CellPx && t.firstLaunch == 0 && t.kinds[0] != DesertTuning.SiteKinds[0]);
        for (int v = 1; v <= 5; v++)
        {
            var d = LoadAlive(v);
            var names = new List<string>();
            foreach (var s in d.sites) names.Add(s.kind);
            names.Sort();
            var want = new List<string>(SpireDockTuning.ByVariant[v]);
            want.Sort();
            Check("band set v" + v + " carries " + string.Join(",", want) + " (alive.json: " + string.Join(",", names) + ")", string.Join(",", names) == string.Join(",", want));
            bool known = true, scaled = true, pads = true;
            foreach (var s in d.sites)
            {
                known &= System.Array.IndexOf(SpireDockTuning.Names, s.kind) >= 0;
                scaled &= s.scale >= .3f && s.scale <= 1.05f;
                pads &= s.x > 0f && s.x < TileW && s.y > 0f && s.y < TileH;
            }
            Check("v" + v + ": every site is one of the five kinds, scaled .3..1.05 of the 192 px drawing, inside the tile", known && scaled && pads);
        }
        // every Spire elite's launchFrom maps to a kind with a site in its band(s)
        var defs = new List<(string key, string word, int[] variants)>();
        foreach (var d in EliteCatalog.All)
            if (d.world == "spire")
            {
                int[] vs = null;
                foreach (var e in Elites) if (LandingSite.KindOf(d.launchFrom) == e.kind) vs = e.variants;
                defs.Add((d.key, d.launchFrom, vs));
            }
        bool fromDefs = defs.Count > 0;
        if (!fromDefs) foreach (var e in Elites) defs.Add((e.key, e.word, e.variants));
        bool homes = defs.Count >= 5;
        string bad = "";
        foreach (var x in defs)
        {
            var k = LandingSite.KindOf(x.word);
            bool ok = k != null && x.variants != null && System.Array.IndexOf(SpireDockTuning.Kinds, k.Value) >= 0;
            if (ok)
                foreach (int v in x.variants)
                {
                    bool has = false;
                    foreach (var s in LoadAlive(v).sites) if (LandingSite.KindOf(s.kind) == k.Value) has = true;
                    ok &= has;
                }
            if (!ok) bad += x.key + "(" + x.word + ") ";
            homes &= ok;
        }
        Check("every Spire elite's launchFrom (" + (fromDefs ? "the " + defs.Count + " defs" : "the five expected, no defs yet") + ") is one of Spire's dock kinds with a site in its band(s) " + bad, homes);
    }

    [System.Serializable] class AliveFile { public DesertAliveTuning.Placed[] sites = new DesertAliveTuning.Placed[0]; }
    static AliveFile LoadAlive(int v)
    {
        var a = JsonUtility.FromJson<AliveFile>(File.ReadAllText(Folder + "v" + v + "/alive.json"));
        return a ?? new AliveFile();
    }

    // ---- the tint table ------------------------------------------------------------------------------

    static void Tints()
    {
        var keys = (string[])typeof(DockGrade).GetField("tableKeys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        var list = new List<string>(keys);
        bool rows = true, dark = true;
        string missing = "";
        float lowest = 1f;
        for (int v = 0; v <= 5; v++)
            foreach (string closed in SpireDockTuning.Closed)
            {
                string key = "Spire/" + (v == 0 ? "*" : v.ToString()) + "/" + closed;
                if (!list.Contains(key)) { rows = false; missing += key + " "; }
                var c = DockGrade.Tint("Spire", v, closed);
                dark &= c.r <= 1.0001f && c.g <= 1.0001f && c.b <= 1.0001f && c.r >= .55f - .001f && Mathf.Approximately(c.r, c.g) && Mathf.Approximately(c.g, c.b);
                lowest = Mathf.Min(lowest, c.r);
            }
        Check("the tint table has a row for each of the 5 docks on each of the 5 ground sets (+ the '*' mean) " + missing, rows);
        Check("every Spire tint is a darkening grey in .55..1 (lowest " + lowest.ToString("0.00") + "), a dock never pops brighter than its ground", dark);
        bool darkened = DockGrade.Tint("Spire", 3, "hubcradle_00").r < .9f && DockGrade.Tint("Spire", 5, "drumbay_00").r < .9f && DockGrade.Tint("Spire", 4, "tanklid_00").r < .9f && DockGrade.Tint("Spire", 2, "hubcradle_00").r < .9f;
        Check("the dim sets darken their docks (v2 sunset hub " + DockGrade.Tint("Spire", 2, "hubcradle_00").r.ToString("0.00") + ", v4 tank " + DockGrade.Tint("Spire", 4, "tanklid_00").r.ToString("0.00") + ", v5 drum " + DockGrade.Tint("Spire", 5, "drumbay_00").r.ToString("0.00") + "), not left as painted", darkened);
        Check("... and the bright concrete apron barely does (v4 yard lift " + DockGrade.Tint("Spire", 4, "yardlift_00").r.ToString("0.00") + ")", DockGrade.Tint("Spire", 4, "yardlift_00").r > DockGrade.Tint("Spire", 5, "drumbay_00").r);
    }

    // ---- the art, by pixel diff -----------------------------------------------------------------------

    struct Cells
    {
        public Color32[][] px;          // 6 cells, 192 x 192, y from the bottom
    }

    static Color32[] Crop(Color32[] sheet, int sheetW, Rect2 r)
    {
        var o = new Color32[Cell * Cell];
        for (int y = 0; y < Cell; y++)
            for (int x = 0; x < Cell; x++) o[y * Cell + x] = sheet[(r.y + y) * sheetW + r.x + x];
        return o;
    }

    static bool Same(Color32 a, Color32 b) { return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a; }

    static void Art()
    {
        int W, H;
        var sheet = TestHarness.ReadPngPixels(Folder + "docks.png", out W, out H);
        var json = JsonUtility.FromJson<Atlas>(File.ReadAllText(Folder + "docks.json"));
        Check("the docks atlas is " + W + " x " + H + ", its manifest agrees and holds 5 docks x 6 cells", json.sheetW == W && json.sheetH == H && json.sprites.Length == 30);
        var rects = new Dictionary<string, Rect2>();
        foreach (var r in json.sprites) rects[r.n] = r;
        foreach (var dock in Docks)
        {
            string k = dock.tag + ": ";
            var cell = new Color32[6][];
            bool six = true;
            var distinct = new HashSet<string>();
            for (int i = 0; i < 6; i++)
            {
                Rect2 r;
                bool has = rects.TryGetValue(dock.tag + "_" + i.ToString("00"), out r) && r.w == Cell && r.h == Cell && r.x >= 0 && r.y >= 0 && r.x + r.w <= W && r.y + r.h <= H;
                six &= has;
                if (!has) continue;
                cell[i] = Crop(sheet, W, r);
                distinct.Add(r.x + "," + r.y);
            }
            Check(k + "six 192 px launch cells in the manifest, inside the sheet, six distinct drawings", six && distinct.Count == 6);
            if (!six) continue;
            int hw, hh;
            var hp = TestHarness.ReadPngPixels(Src + "hatch_" + dock.tag + ".png", out hw, out hh);
            var open = TestHarness.ReadPngPixels(Src + "picks/spire_dock_" + dock.src + ".png", out hw, out hh);   // (384 x 192: closed | open)
            var bp = TestHarness.ReadPngPixels(Src + "bay_" + dock.tag + ".png", out hw, out hh);
            var bayMask = new bool[Cell * Cell];
            for (int i = 0; i < bayMask.Length; i++) bayMask[i] = bp[i].r > 127;
            var hatch = new bool[Cell * Cell];
            int hatchN = 0;
            for (int i = 0; i < hatch.Length; i++) { hatch[i] = hp[i].r > 127; if (hatch[i]) hatchN++; }
            Check(k + "the hatch region (the doors) is " + hatchN + " px of the 192 x 192 cell (a real opening, not the whole drawing)", hatchN > 1500 && hatchN < Cell * Cell * .35f);

            // 1: the lamp cell
            int ly = Cell - 1 - dock.ly;
            int lampChanged = 0, lampOutside = 0;
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                    if (!Same(cell[1][y * Cell + x], cell[0][y * Cell + x]))
                    {
                        lampChanged++;
                        if (Mathf.Abs(x - dock.lx) > 3 || Mathf.Abs(y - ly) > 3) lampOutside++;
                    }
            Check(k + "cell 1 is cell 0 with one small lamp lit (" + lampChanged + " px, " + lampOutside + " outside the 7 x 7 round the lamp)", lampChanged > 0 && lampChanged <= 25 && lampOutside == 0);

            // 2..5: how much of the picture changed, where, and what the changed pixels are
            var diff = new int[6];
            var inside = new int[6];
            bool onlyHatch = true, outsideSame = true;
            for (int c = 2; c <= 5; c++)
                for (int i = 0; i < Cell * Cell; i++)
                    if (!Same(cell[c][i], cell[0][i]))
                    {
                        diff[c]++;
                        if (hatch[i]) inside[c]++; else onlyHatch = false;
                    }
                    else if (!hatch[i]) { }
            Check(k + "pixel diff from cell 0: opening " + diff[2] + " < " + diff[3] + " < open " + diff[4] + " (cell 4 largest), half-shut " + diff[5] + " in between",
                  diff[2] > 400 && diff[2] < diff[3] && diff[3] < diff[4] && diff[5] > diff[2] && diff[5] < diff[4]);
            Check(k + "EVERY changed pixel of cells 2-5 lies inside the hatch region (outside it the frame is cell 0 byte for byte: no halo, no flash)", onlyHatch);

            // the panels are COPIED: each changed pixel of a door cell is a closed-drawing pixel slid by whole pixels, or the open drawing's bay (steam over it)
            for (int c = 2; c <= 5; c += c == 3 ? 2 : 1)
            {
                if (c == 4) continue;
                float t = OpenAt[c];
                var offs = new List<Vector2Int>();
                foreach (var v in dock.slide) offs.Add(new Vector2Int(Mathf.RoundToInt(v.x * t), -Mathf.RoundToInt(v.y * t)));   // (y up here)
                int copied = 0, bay = 0, other = 0;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        int i = y * Cell + x;
                        if (!hatch[i] || Same(cell[c][i], cell[0][i])) continue;
                        bool isCopy = false;
                        foreach (var o in offs)
                        {
                            int sx = x - o.x, sy = y - o.y;
                            if (sx >= 0 && sx < Cell && sy >= 0 && sy < Cell && hatch[sy * Cell + sx] && Same(cell[c][i], cell[0][sy * Cell + sx])) { isCopy = true; break; }
                        }
                        if (isCopy) { copied++; continue; }
                        // (the open drawing: its pixel, or steam over it -- the same colour pulled toward the steam, never a new hue)
                        var o2 = open[y * (2 * Cell) + Cell + x];
                        bool isBay = Same(cell[c][i], o2) || SteamOver(o2, cell[c][i]);
                        if (isBay) bay++; else other++;
                    }
                int all = copied + bay + other;
                Check(k + "cell " + c + ": " + copied + " changed px are the closed panels slid by whole pixels, " + bay + " the open bay / its steam, " + other + " anything else (repainted) -- no repaint",
                      all > 0 && copied > all * .05f && other <= all * .03f + 8);
            }

            // 4: the registered OPEN drawing inside the hatch, soft steam over about half of the bay (the part of the opening the steam may fill)
            int same4 = 0, steamed = 0, bayN = 0, hatchN4 = 0;
            for (int i = 0; i < Cell * Cell; i++)
            {
                if (!hatch[i]) continue;
                hatchN4++;
                var o4 = open[(i / Cell) * (2 * Cell) + Cell + (i % Cell)];
                bool same = Same(cell[4][i], o4);
                if (same) same4++;
                if (!bayMask[i]) continue;
                bayN++;
                if (!same && SteamOver(o4, cell[4][i])) steamed++;
            }
            float steam4 = steamed / (float)Mathf.Max(1, bayN);
            Check(k + "cell 4 is the registered OPEN drawing in the hatch (" + same4 + " of " + hatchN4 + " px identical, the rest steam) with soft steam over " + (steam4 * 100f).ToString("0") + "% of the " + bayN + " px bay (about half: 35..65%)",
                  same4 > hatchN4 * .3f && steam4 >= .35f && steam4 <= .65f);
            // the steam grows through the opening and thins while closing (counted on the open drawing's pixels, over the bay)
            var st = new float[6];
            for (int c = 2; c <= 5; c++)
            {
                int n = 0;
                for (int i = 0; i < Cell * Cell; i++)
                {
                    if (!bayMask[i]) continue;
                    var o4 = open[(i / Cell) * (2 * Cell) + Cell + (i % Cell)];
                    if (!Same(cell[c][i], o4) && SteamOver(o4, cell[c][i])) n++;
                }
                st[c] = n;
            }
            Check(k + "the steam: " + st[2] + " px opening, " + st[3] + ", " + st[4] + " open, " + st[5] + " closing (more as it opens, thinner as it closes)", st[2] > 0 && st[2] < st[3] && st[3] < st[4] && st[5] < st[4] && st[5] > st[2] * .5f);

            // no flat slab / no flash: every door cell keeps its detail, and no cell is brighter in the hatch than the brighter of the two drawings
            bool detail = true, noFlash = true;
            string lumNote = "";
            float lumClosed = MeanLum(cell[0], hatch), lumOpen = MeanLum(open, hatch, Cell);
            for (int c = 2; c <= 5; c++)
            {
                var colours = new HashSet<int>();
                int dkp = 0, n = 0;
                for (int i = 0; i < Cell * Cell; i++)
                {
                    if (!hatch[i] || cell[c][i].a < 200) continue;
                    colours.Add((cell[c][i].r << 16) | (cell[c][i].g << 8) | cell[c][i].b);
                    n++;
                    if (cell[c][i].r + cell[c][i].g + cell[c][i].b < 60) dkp++;
                }
                detail &= colours.Count > 80 && dkp < n * .5f;
                noFlash &= MeanLum(cell[c], hatch) <= Mathf.Max(lumClosed, lumOpen) * 1.25f;
                lumNote += " c" + c + ":" + colours.Count + "col/" + (n > 0 ? dkp * 100 / n : -1) + "%dark/lum" + MeanLum(cell[c], hatch).ToString("0");
            }
            Check(k + "no cell is a flat slab (80+ colours in the hatch, under half near-black) and none flashes (mean luminance never above 1.25 x the brighter drawing: closed " + lumClosed.ToString("0") + ", open " + lumOpen.ToString("0") + ";" + lumNote + ")", detail && noFlash);
            Check(k + "the pad point (" + SpireDockTuning.Pads[System.Array.IndexOf(SpireDockTuning.Names, dock.tag)] + ") is on the drawing",
                  PadOn(cell[0], SpireDockTuning.Pads[System.Array.IndexOf(SpireDockTuning.Names, dock.tag)]));
        }
    }

    static bool PadOn(Color32[] c, Vector2 pad)
    {
        int cx = Mathf.RoundToInt((.5f + pad.x) * Cell), cy = Mathf.RoundToInt((.5f + pad.y) * Cell);
        return c[cy * Cell + cx].a > 200;
    }

    static float MeanLum(Color32[] px, bool[] hatch, int rowStride = 0)
    {
        double s = 0; int n = 0;
        for (int i = 0; i < Cell * Cell; i++)
        {
            if (!hatch[i]) continue;
            var p = rowStride == 0 ? px[i] : px[(i / Cell) * rowStride + Cell + (i % Cell)];
            if (p.a < 200) continue;
            s += .2126 * p.r + .7152 * p.g + .0722 * p.b; n++;
        }
        return (float)(s / Mathf.Max(1, n));
    }

    // is `got` the open pixel `o` under one of the five steam alphas (a blend of o and (208, 222, 238))?
    static readonly float[] SteamAlpha = { .092f, .184f, .276f, .368f, .46f };   // (build_spire_docks.py: LEVELS 0.2..1.0 x PEAK .46)
    static bool SteamOver(Color32 o, Color32 got)
    {
        const int sr = 208, sg = 222, sb = 238;
        foreach (float k in SteamAlpha)
        {
            if (Mathf.Abs(o.r * (1 - k) + sr * k - got.r) <= 1.01f && Mathf.Abs(o.g * (1 - k) + sg * k - got.g) <= 1.01f && Mathf.Abs(o.b * (1 - k) + sb * k - got.b) <= 1.01f) return true;
        }
        return false;
    }

    // ---- the docks on each band's ground ------------------------------------------------------------------

    static void Fixture()
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .8f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -2.5f, 0f);
        EliteSystem.PlayerOverride = pilot;
        LandingSites.Override = null;
        Random.InitState(2468);
    }

    static WorldBackdrop NewSpire(int variant, out SpireDirector dir)
    {
        // v -> (band, seed): v1 ground A, v4 ground B, v2 the ring, v3 high A, v5 high B
        int band = variant == 1 || variant == 4 ? 0 : variant == 2 ? 1 : 2;
        int seed = 0;
        while (seed < 64 && ClimbBands.VariantFor(band, seed) != variant) seed++;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .8f;
        ClimbBands.Begin(); ClimbBands.SeedOverride = seed; ClimbBands.Show(band);
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2520f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2520);
        var wb = WorldBackdrop.Create("Spire");
        wb.Show("Spire", false);
        dir = wb.Current != null ? wb.Current.Director as SpireDirector : null;
        return wb;
    }

    static bool InGround(int v, string tag, float x, float y, float structure)
    {
        foreach (var g in SpireGround)
        {
            if (g.v != v || g.tag != tag) continue;
            if (!g.ellipse) return x - structure >= g.a && x + structure <= g.c && y - structure >= g.b && y + structure <= g.d;
            float dx = Mathf.Abs(x - g.a), dy = Mathf.Abs(y - g.b);
            return (dx + structure) / g.c * (dx + structure) / g.c + (dy + structure) / g.d * (dy + structure) / g.d <= 1.0001f;
        }
        return false;
    }

    static void Ground()
    {
        for (int v = 1; v <= 5; v++)
        {
            Fixture();
            SpireDirector d;
            var wb = NewSpire(v, out d);
            string tag = "v" + v + ": ";
            Check(tag + "Spire's backdrop is up on ground set " + v, d != null && wb.Current.Variant == v);
            if (d == null || wb.Current.Variant != v) { Object.DestroyImmediate(wb.gameObject); continue; }
            var set = wb.Current;
            var alive = LoadAlive(v);
            var seen = new HashSet<string>();
            int most = 0, frames = 0;
            bool onGround = true, tinted = true, offered = true, fixedShare = true;
            string where = "", dbg = "";
            DockGrade.Strict = true;
            var list = new List<LandingSite>();
            var want = new List<int>();
            foreach (var s in alive.sites) want.Add(System.Array.IndexOf(SpireDockTuning.Names, s.kind));
            int next = 0;
            for (int i = 0; i < 30 * 1500 && seen.Count < want.Count; i++)
            {
                wb.Step(Dt);
                int on = 0;
                foreach (var p in d.Sites.items)
                    if (p.active && p.sr != null && p.sr.sprite != null && p.y > -set.HalfHeight - p.size * .6f) on++;
                most = Mathf.Max(most, on);
                if (on == 0 && i > 60 && i % 20 == 0) d.SpawnSite(float.NaN, want[next++ % want.Count]);
                foreach (var p in d.Sites.items)
                {
                    if (!p.active || p.sr == null || p.sr.sprite == null || p.y > set.HalfHeight - p.size * .35f || p.y < -set.HalfHeight * .2f) continue;
                    string name = SpireDockTuning.Names[p.kind];
                    var tx = GroundSpace.Texel(d.Planner.Tile, set.HalfHeight, p.x, p.gy, TileW, TileH);
                    // which of the band's story sites is it?
                    DesertAliveTuning.Placed match = null;
                    foreach (var s in alive.sites)
                        if (s.kind == name && Mathf.Abs(s.x - tx.x) < 4f && Mathf.Min(Mathf.Abs(s.y - tx.y), TileH - Mathf.Abs(s.y - tx.y)) < 4f) match = s;
                    if (match == null) { onGround = false; where += name + "@" + tx + " "; continue; }
                    if (seen.Add(name)) frames++;
                    onGround &= InGround(v, name, match.x, match.y, .85f * 96f * match.scale);
                    var tint = DockGrade.Tint("Spire", v, name + "_00");
                    if (dbg.Length < 400) dbg += name + " tint " + p.dockTint + " want " + tint + " size " + p.size.ToString("0.000") + " want " + (SpireDockTuning.CellPx * match.scale * d.Planner.Tile.TileWidth / TileW).ToString("0.000") + "; ";
                    tinted &= p.dockTint == tint && p.dockTint.r <= 1.001f && p.dockTint.r >= .549f;
                            fixedShare &= Mathf.Abs(p.size - SpireDockTuning.CellPx * match.scale * d.Planner.Tile.TileWidth / TileW) < .005f;   // (in the ground layer's units: the whole ground is drawn GroundScale x, tile and docks alike)
                    list.Clear();
                    d.LandingSites(list);
                    foreach (var l in list)
                        if (l.anchor == p.root)
                        {
                            Bounds b = p.sr.sprite.bounds;
                            var pad = SpireDockTuning.Pads[p.kind];
                            var wantPos = p.root.TransformPoint(new Vector3(b.center.x + pad.x * b.size.x, b.center.y + pad.y * b.size.y, 0f));
                            offered &= l.emerge && l.kind == SpireDockTuning.Kinds[p.kind] && l.scale > .05f && l.scale <= .4f && l.order < EliteShip.PlayOrder - 2 && Vector3.Distance(wantPos, l.Position) < .005f;
                        }
                }
            }
            Check(tag + "the story puts every dock of the band on the tile (" + string.Join(",", seen) + " of " + string.Join(",", SpireDockTuning.ByVariant[v]) + ")", seen.Count == want.Count);
            Check(tag + "each stands at its alive.json texel and on its ground (verified on the painted tile) -- never open sky, cloud, water, lava or a cliff edge " + where, onGround);
            Check(tag + "one dock on the ground at a time (most " + most + ", strict " + DockGrade.Strict + ")", most <= 1);
            Check(tag + "each is drawn in its band's darkening tint (DockGrade 'Spire/" + v + "/...'), the tile's own width x its scale (" + dbg + ")", tinted && fixedShare);
            Check(tag + "each is offered to the elites as an emerge site of its own kind, behind the play, small, the pad point on the drawing", offered && seen.Count > 0);
            Object.DestroyImmediate(wb.gameObject);
        }
        Launch();
    }

    // an elite parks in a Spire dock: the strip plays idle, opening, open, hold, closing, idle, never the blink cell; the ship's light is the tell
    static void Launch()
    {
        EliteDef stand = null;
        foreach (var d in EliteCatalog.All) if (d.world == "desert" || d.world == "spire") { stand = d; if (d.world == "spire") break; }
        Check("a def stands in for the launch (an elite is needed to play the strip)", stand != null);
        if (stand == null) return;
        var done = new HashSet<string>();
        for (int v = 1; v <= 5; v++)
        {
            Fixture();
            SpireDirector dir;
            var wb = NewSpire(v, out dir);
            if (dir == null) { Check("v" + v + ": Spire is up for the launch", false); continue; }
            var set = wb.Current;
            for (int i = 0; i < 30 * 5; i++) wb.Step(Dt);
            foreach (var s in LoadAlive(v).sites)
            {
                if (done.Contains(s.kind)) continue;
                int kind = System.Array.IndexOf(SpireDockTuning.Names, s.kind);
                string k = s.kind + " (v" + v + ") launch: ";
                LandingSite site = default;
                BackdropPiece piece = null;
                var list = new List<LandingSite>();
                bool placed = false;
                for (int i = 0; i < 30 * 1500 && piece == null; i++)
                {
                    wb.Step(Dt);
                    if (!placed && i % 20 == 0) placed = dir.SpawnSite(float.NaN, kind);
                    list.Clear();
                    dir.LandingSites(list);
                    foreach (var l in list)
                        if (l.kind == SpireDockTuning.Kinds[kind])
                            foreach (var p in dir.Sites.items) if (p.active && p.root == l.anchor) { site = l; piece = p; }
                }
                Check(k + "its site comes into view and is offered", piece != null);
                if (piece == null) continue;
                done.Add(s.kind);
                var strip = dir.LaunchStrip(kind);
                Check(k + "its six strip cells are bound", strip != null && strip.Length == 6 && strip[0] != null && strip[4] != null);
                var e = EliteShip.Create(stand, site, 2.4f, EliteDirector.JoinPoint(stand, EliteBrains.Create(stand.brain).JoinFrom, site.Position));
                var order = new List<int>();
                int lastCell = -1;
                bool lit = false;
                float afterJoin = 0f;
                for (int i = 0; i < 30 * 16; i++)
                {
                    wb.Step(Dt);
                    EliteSystem.Step(Dt);
                    int cell = System.Array.IndexOf(strip, piece.sr.sprite);
                    lit |= e != null && e.LaunchLightOn;
                    if (cell != lastCell) { order.Add(cell); lastCell = cell; }
                    if (e.State != EliteState.Parked && e.State != EliteState.LiftOff) { afterJoin += Dt; if (afterJoin > DesertTuning.SiteCloseDelay + 1f) break; }
                    if (!piece.active) break;
                }
                bool idleFirst = order.Count > 0 && order[0] == DesertTuning.LaunchIdle;
                bool closed = order.Count > 0 && order[order.Count - 1] == DesertTuning.LaunchIdle && order.Contains(DesertTuning.LaunchClosing);
                int lastIdx = -1;
                bool inOrder = true;
                foreach (int c in new[] { DesertTuning.LaunchOpening, DesertTuning.LaunchOpen, DesertTuning.LaunchHold, DesertTuning.LaunchClosing })
                {
                    int idx = order.IndexOf(c);
                    if (idx < 0 || idx < lastIdx) { inOrder = false; break; }
                    lastIdx = idx;
                }
                Check(k + "the strip plays idle, opening, open, hold, closing, idle, never the blink cell (" + string.Join(">", order) + ")", idleFirst && inOrder && closed && !order.Contains(DesertTuning.LaunchBlink) && !order.Contains(-1));
                Check(k + "the ship's one small launch light is the tell, the elite comes out into play (" + e.State + ")", lit && e.InPlay);
                EliteSystem.Clear();
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        Check("every one of the five kinds was launched from at least once (" + string.Join(",", done) + ")", done.Count == 5);
    }

    // ---- budget --------------------------------------------------------------------------------------

    static void Budget()
    {
        var fi = new FileInfo(Folder + "docks.png");
        Check("the docks atlas is small (" + (fi.Length / 1024) + " KB on disk)", fi.Exists && fi.Length < 900 * 1024);
        int W, H;
        TestHarness.ReadPngPixels(Folder + "docks.png", out W, out H);
        // ASTC 6x6 is 128 bits per 36 px
        long astc = (long)Mathf.CeilToInt(W / 6f) * Mathf.CeilToInt(H / 6f) * 16;
        Check("... " + W + " x " + H + " is " + (astc / 1024) + " KB as ASTC 6x6, within the 1 MB the five docks may take of Spire's art budget", astc <= 1024 * 1024);
    }
}
