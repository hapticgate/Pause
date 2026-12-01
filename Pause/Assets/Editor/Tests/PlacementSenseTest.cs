using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// PLACEMENT SENSE (2026-12-01; the user: "cannons need to be placed sensibly", every prop and every cannon with a story reason -- who
// built it, why there -- not just legal ground). Desert v2's five props stacked down one column and Frost v3's turrets scattered over an
// open field were both "legal". This suite holds the sense rules on EVERY layout of every planet world (v1 - v4), over the gun discs
// (Backdrop3/v<n>/guns.json; Ember: overlays.json `guns`) and the story props (the placed things the story names: Desert and Storm
// alive.json props + sites -- not Storm's weather, the vortex and the cell --, Frost's designed sites, sites/layout.json):
//   * LINE   (an elite launch site with the props only, not with the gun discs) no three of them within one view (the triangle's longest side <= SpreadSpan) less than SpreadHeight texels off a straight line,
//            across the loop's wrap (BackdropStoryLoopTest.DesertSpread's rule, generalised: no columns, no rows);
//   * CLUMP  no gun disc with ClumpN or more other disc centres within ClumpR texels (one emplacement is one disc, not a cluster);
//   * OPEN   no disc or story prop deep in the world's OPEN class (the flats: Frost's O plots, Verdant's O clearings, Ember's O ash, the
//            Desert's sand W O T N M) -- more than OpenD texels from the nearest cell of any other class, i.e. with nothing beside it to
//            stand by (a wall, a bank, a ridge, a wreck, a shore). Tide's guns stand on painted rock and steel and Storm's ride their own
//            lift platforms in the cloud sea: neither has an open class. An elite landing site (pad, silo, hangar) is exempt: the open flat is
//            where it lands, its story;
//   * WATER  no gun disc centred on water (mask W; the Desert's W is soft sand: its water is painted) -- nothing afloat without a barge or
//            a rig; no story prop either on Frost, Verdant and Ember. (The masks carry no road class: the roads are B with the rest of the
//            built ground, so a gun on a road is caught by the audit sheet, Art/Worlds/src~/story_sketch/placement_sense.py, not here.)
//   * DEALT  (seeded runs) the dealt standing pieces -- Frost's landmarks and human props, Tide's pieces -- obey the same rules as they
//            land: none on an open-interior or (Frost) water cell, no three live ones with the story props in a line. (Ember, Storm,
//            Verdant and the Desert deal no standing human prop on a story loop: their props are painted or placed.)
// The offline twin is placement_sense.py (audit / sheet / place): it moved every flagged disc to a feature-side spot within its story
// place, and gun_ground.py's check / replay hold the gameplay (0 problems; the low pass's cannons per pass no fewer than before).
public static class PlacementSenseTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PST] PASS  " : "[PST] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string Res = "Assets/Art/Backgrounds/Resources/Worlds/";
    public const float SpreadSpan = BackdropStoryLoopTest.SpreadSpan, SpreadHeight = BackdropStoryLoopTest.SpreadHeight;
    public const float ClumpR = 200f, OpenD = 84f;
    public const int ClumpN = 2;
    const float TileW = 896f, TileH = 4096f;
    static readonly string[] Worlds = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    // the world's open class (mask letters) and its water, for a gun / for a story prop
    static string Open(string w) { return w == "Desert" ? "WOTNM" : w == "Tide" || w == "Storm" ? "" : "O"; }
    static string GunWater(string w) { return w == "Desert" ? "" : "W"; }
    static string PropWater(string w) { return w == "Frost" || w == "Verdant" || w == "Ember" ? "W" : ""; }
    // a layout another branch is re-placing (fix/jernberg-field-props): logged, not held, until that work folds
    static readonly HashSet<string> Pending = new HashSet<string>();
    // the layouts whose gun discs ARE painted emplacements -- Tide v1 / v4's old sea-fort gun stacks, built in a line along the shelf
    // edge and painted into the tile: the discs cannot leave the stacks, so the LINE and CLUMP rules are the painting's, not the
    // placement's (the 18 stacks all stay armed: AltitudeLowPassTest's wreck check needs the others in reach); OPEN and WATER still hold
    static readonly HashSet<string> PaintedStacks = new HashSet<string> { "Tide 1", "Tide 4" };

    [System.Serializable] class GunsFile { public GunGround.Disc[] guns; }
    [System.Serializable] class Thing { public string kind; public float x, y; }
    [System.Serializable] class Things { public Thing[] props, sites; }
    [System.Serializable] class Site { public string name; public float x0, y0, w, h; }
    [System.Serializable] class Layout { public Site[] sites; }

    public struct Pt { public string name; public Vector2 p; public bool gun, site, launch; }

    public static int Execute()
    {
        fails = 0;
        foreach (var w in Worlds)
            for (int v = 1; v <= 4; v++) Static(w, v);
        using (var sandbox = new TestHarness.Sandbox())
        {
            float savedSpeed = moveBackGround.speed;
            try
            {
                for (int v = 1; v <= 4; v++) Dealt("Frost", v);
                for (int v = 1; v <= 4; v++) Dealt("Tide", v);
            }
            finally
            {
                FrostDirector.SeedOverride = 0; TideDirector.SeedOverride = 0;
                moveBackGround.speed = savedSpeed;
                Time.timeScale = 1f;
                BackdropVariants.For("Tide").Reset(); FrostBackdropSelection.Reset();
                EliteSystem.Clear();
                if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
            }
        }
        Debug.Log("[PST] failures: " + fails);
        return fails;
    }

    // ---- the layout's data ----
    static string Dir(string w, int v) { return Res + w + "/Backdrop3/v" + v + "/"; }
    public static List<Pt> Points(string w, int v)
    {
        string d = Dir(w, v);
        var pts = new List<Pt>();
        string gp = w == "Ember" ? d + "overlays.json" : d + "guns.json";
        if (File.Exists(gp))
        {
            var g = JsonUtility.FromJson<GunsFile>(File.ReadAllText(gp));
            if (g != null && g.guns != null)
                foreach (var q in g.guns) pts.Add(new Pt { name = "disc " + q.i + " " + q.kind, p = new Vector2(q.x, q.y), gun = true });
        }
        if ((w == "Desert" || w == "Storm") && File.Exists(d + "alive.json"))
        {
            var a = JsonUtility.FromJson<Things>(File.ReadAllText(d + "alive.json"));
            if (a.props != null) foreach (var q in a.props) if (q.kind != "vortex" && q.kind != "cell") pts.Add(new Pt { name = q.kind, p = new Vector2(q.x, q.y) });
            if (a.sites != null) foreach (var q in a.sites) pts.Add(new Pt { name = q.kind, p = new Vector2(q.x, q.y), site = true, launch = true });
        }
        if (w == "Frost" && File.Exists(d + "sites/layout.json"))
        {
            var l = JsonUtility.FromJson<Layout>(File.ReadAllText(d + "sites/layout.json"));
            if (l.sites != null) foreach (var s in l.sites) pts.Add(new Pt { name = s.name, p = new Vector2(s.x0 + s.w * .5f, s.y0 + s.h * .5f), site = true });
        }
        return pts;
    }
    public static string[] Mask(string w, int v)
    {
        var l = new List<string>();
        foreach (var s in File.ReadAllLines(Dir(w, v) + "mask.txt")) if (s.Length > 0) l.Add(s);
        return l.ToArray();
    }
    static char At(string[] m, int r, int c)
    {
        int rows = m.Length, cols = m[0].Length;
        r = ((r % rows) + rows) % rows; c = ((c % cols) + cols) % cols;
        return c < m[r].Length ? m[r][c] : 'C';
    }
    static void Cell(string[] m, Vector2 p, out int r, out int c)
    {
        int rows = m.Length, cols = m[0].Length;
        float x = ((p.x % TileW) + TileW) % TileW, y = ((p.y % TileH) + TileH) % TileH;
        c = Mathf.Min(cols - 1, (int)(x / TileW * cols)); r = Mathf.Min(rows - 1, (int)(y / TileH * rows));
    }
    // open interior: the cell is of the open class and no cell of another class lies within OpenD (centre to centre, wrapping)
    public static bool OpenInterior(string[] m, string open, Vector2 p)
    {
        if (string.IsNullOrEmpty(open)) return false;
        int r, c; Cell(m, p, out r, out c);
        if (open.IndexOf(At(m, r, c)) < 0) return false;
        float cell = TileW / m[0].Length;
        int n = Mathf.CeilToInt(OpenD / cell);
        for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
                if ((i * i + j * j) * cell * cell <= OpenD * OpenD && open.IndexOf(At(m, r + j, c + i)) < 0) return false;
        return true;
    }
    public static bool OnLetters(string[] m, string letters, Vector2 p)
    {
        if (string.IsNullOrEmpty(letters)) return false;
        int r, c; Cell(m, p, out r, out c);
        return letters.IndexOf(At(m, r, c)) >= 0;
    }
    static float Wrap(float a, float b, float P) { float d = Mathf.Abs(a - b) % P; return Mathf.Min(d, P - d); }

    // ---- the static rules, every layout ----
    static void Static(string w, int v)
    {
        string tag = w + " v" + v;
        var pts = Points(w, v);
        var m = Mask(w, v);
        // an elite LAUNCH site (alive.json sites: a pad, a silo, a hangar door in a cliff) is a painted structure the elites take off
        // from, not a standing prop: it keeps the line rule with the props (DesertSpread) but not with the gun discs
        var setA = new List<Pt>(); var setB = new List<Pt>();
        foreach (var q in pts) { if (!q.launch) setA.Add(q); if (!q.gun) setB.Add(q); }
        int worst = -1; float h = float.MaxValue; string tri = "none within " + SpreadSpan;
        foreach (var set in new[] { setA, setB })
        {
            var arr = new Vector2[set.Count];
            for (int i = 0; i < set.Count; i++) arr[i] = set[i].p;
            int wk;
            float hk = BackdropStoryLoopTest.SpreadWorst(arr, TileH, SpreadSpan, out wk);
            if (wk >= 0 && hk < h) { h = hk; worst = wk; tri = set[wk / 10000].name + " / " + set[wk / 100 % 100].name + " / " + set[wk % 100].name; }
        }
        int guns = 0, clumped = 0, open = 0, wet = 0;
        string bad = "";
        for (int i = 0; i < pts.Count; i++)
        {
            var q = pts[i];
            if (q.gun)
            {
                guns++;
                int near = 0;
                for (int j = 0; j < pts.Count; j++)
                    if (j != i && pts[j].gun && new Vector2(Wrap(q.p.x, pts[j].p.x, TileW), Wrap(q.p.y, pts[j].p.y, TileH)).magnitude < ClumpR) near++;
                if (near >= ClumpN && !PaintedStacks.Contains(w + " " + v)) { clumped++; if (bad.Length < 200) bad += q.name + "(clump) "; }
            }
            // an elite landing site (a pad, a silo, a hangar) lands on the open flat: that is its story, so OPEN does not hold for it
            if (!q.site && OpenInterior(m, Open(w), q.p)) { open++; if (bad.Length < 200) bad += q.name + "(open field) "; }
            if (OnLetters(m, q.gun ? GunWater(w) : PropWater(w), q.p)) { wet++; if (bad.Length < 200) bad += q.name + "(water) "; }
        }
        bool ok = (worst < 0 || h >= SpreadHeight || PaintedStacks.Contains(w + " " + v)) && clumped == 0 && open == 0 && wet == 0 && guns > 0;
        string what = tag + ": " + guns + " gun discs and " + (pts.Count - guns) + " story props -- no three in a line within one view (the flattest triangle " +
                      (worst < 0 ? "-" : h.ToString("F0")) + " texels high, " + tri + "; >= " + SpreadHeight + "), no clump (" + clumped + "), none in an open field (" + open +
                      "), no gun afloat / prop in water (" + wet + ") " + bad;
        if (Pending.Contains(w + " " + v)) { Debug.Log("[PST] SKIP  (pending fix/jernberg-field-props) " + what + (ok ? "" : " [would fail]")); return; }
        Check(what, ok);
    }

    // ---- the dealt standing pieces, seeded runs ----
    static WorldBackdrop Fresh(string world, int v)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = 1.5f;
        if (world == "Frost") { FrostBackdropSelection.Reset(); FrostBackdropSelection.Seed(11); FrostBackdropSelection.Force = v; }
        else { var sel = BackdropVariants.For(world); sel.Reset(); sel.Seed(11); sel.Force = v; }
        var cam = Camera.main;
        cam.orthographic = true; cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        return wb;
    }

    static void Dealt(string w, int v)
    {
        if (Pending.Contains(w + " " + v)) return;
        var m = Mask(w, v);
        var story = Points(w, v);
        int runs = 0, samples = 0, open = 0, wet = 0, lined = 0;
        string bad = "";
        const float Dt = 1f / 30f;
        int seeds = TestHarness.FullLane ? 3 : 2;
        for (int run = 0; run < seeds; run++)
        {
            if (w == "Frost") FrostDirector.SeedOverride = 900 + run * 13; else TideDirector.SeedOverride = 900 + run * 13;
            var wb = Fresh(w, v);
            var d = wb.Current != null ? wb.Current.Director : null;
            GroundPlanner pl = d is FrostDirector f ? f.Planner : d is TideDirector t ? t.Planner : null;
            if (d == null || pl == null || !pl.Ready) { Object.DestroyImmediate(wb.gameObject); continue; }
            runs++;
            var live = new List<Vector2>();
            for (float time = 0f; time < 45f; time += Dt)
            {
                wb.Step(Dt);
                if (((int)(time / Dt)) % 15 != 0) continue;
                live.Clear();
                if (d is FrostDirector fd)
                {
                    foreach (var p in fd.Ground.items) if (p.active && p.sr.sprite != null) live.Add(Texel(pl, p.x, p.gy));
                    if (fd.Props != null)
                        for (int i = 0; i < fd.Props.items.Count; i++)
                        {
                            var p = fd.Props.items[i];
                            if (p.active && !FrostSites.IsCreature(fd.PropKind(i))) live.Add(Texel(pl, p.x, p.gy));
                        }
                }
                else if (d is TideDirector td)
                    foreach (var p in td.Ground.items) if (p.active && p.sr.sprite != null) live.Add(Texel(pl, p.x, p.gy));
                foreach (var q in live)
                {
                    samples++;
                    if (OpenInterior(m, Open(w), q)) { open++; if (bad.Length < 160) bad += "open@" + q.x.ToString("F0") + "," + q.y.ToString("F0") + " "; }
                    if (OnLetters(m, PropWater(w), q)) { wet++; if (bad.Length < 160) bad += "water@" + q.x.ToString("F0") + "," + q.y.ToString("F0") + " "; }
                }
                if (live.Count >= 1)
                {
                    var all = new List<Vector2>(live);
                    foreach (var s in story) if (!s.gun) all.Add(s.p);
                    int worst;
                    if (all.Count >= 3 && live.Count >= 2 && BackdropStoryLoopTest.SpreadWorst(all.ToArray(), TileH, SpreadSpan, out worst) < SpreadHeight) lined++;
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        Check(w + " v" + v + ": over " + runs + " seeded runs every dealt standing piece (" + samples + " samples) keeps out of the open fields (" + open + ") and the water (" + wet +
              "), and no three live ones with the story props stand in a line (" + lined + " samples) " + bad,
              runs == seeds && open == 0 && wet == 0 && lined == 0);
    }

    static Vector2 Texel(GroundPlanner pl, float x, double gy)
    {
        var uv = pl.UV(x, gy);
        return new Vector2(uv.x * TileW, (1f - uv.y) * TileH);
    }
}
