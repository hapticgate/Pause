using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Storm's STORY LIFE (StormAlive.cs, the alive pass 2026-11-30): every layout's alive.json and its life atlas, placed by its story.
//   * DATA: alive.json loads for v1..v4 with spots, nests, story props, story sites and land zones; every spot's 8 cells and every nest's cell
//     are in the layout's life atlas (no pink texel); every PLUME drifts with the planet's ONE wind (its measured drift dx > 0 and dy > 0:
//     toward the lower right, like StormAliveTuning.Wind) and leaves a painted prop (its source within reach of a painted site window);
//     no keep-out of the story (circle, story site, story prop) lies on a painted site's window;
//   * LIVE (seeded runs, the view sweeping the loop): the director builds every piece (no missing art); spots show and loop through their
//     frames; a nest lights only on a lightning pulse (never more nest lights than pulses; a lit nest piece only while its light is up);
//     no vortex or cell is dealt at random (only the story's, at their story texels); landmarks stand inside the land zones and clear of
//     every story keep-out; launch sites stand on the story's spots; fork bolts and debris keep off the creature haunts;
//   * a paused frame (dt 0) moves nothing; nothing is allocated per frame.
public static class StormAliveTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SAL] PASS  " : "[SAL] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Storm/Backdrop3/";
    const float Dt = 1f / 30f;
    static readonly int[] Layouts = { 1, 2, 3, 4 };
    static readonly string[] Plumes = { "smoke", "smolder", "steam", "exhaust", "vapour" };
    static BackdropVariants Sel => BackdropVariants.For("Storm");

    [System.Serializable] class JSprite { public string n; public int x, y, w, h; }
    [System.Serializable] class JAtlas { public JSprite[] sprites; public int sheetW, sheetH; }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            foreach (int v in Layouts) Data(v);
            foreach (int v in Layouts) Live(v);
            Hygiene();
        }
        finally
        {
            StormDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            Sel.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[SAL] failures: " + fails);
        return fails;
    }

    static float Wrapped(float a, float b, float p) { float d = Mathf.Abs(a - b) % p; return Mathf.Min(d, p - d); }

    static float Apart(float x0, float y0, float x1, float y1)
    {
        float dx = Wrapped(x0, x1, StormBaked.TileW), dy = Wrapped(y0, y1, StormBaked.TileH);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    static float ToBox(float x, float y, StormBaked.Box b)
    {
        float dx = Mathf.Max(0f, Wrapped(x, b.x0 + b.w * .5f, StormBaked.TileW) - b.w * .5f);
        float dy = Mathf.Max(0f, Wrapped(y, b.y0 + b.h * .5f, StormBaked.TileH) - b.h * .5f);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // ---- the data and its art ----

    static void Data(int v)
    {
        string folder = BackdropCatalog.TileFolder("Storm", v);
        var a = StormAliveTuning.Load(folder);
        Check("v" + v + " alive.json loads: " + a.spots.Length + " spots, " + a.nests.Length + " nests, " + a.circles.Length + " circles, " + a.props.Length +
              " story props, " + a.sites.Length + " story sites, " + a.zones.Length + " land zones",
              a.spots.Length >= 3 && a.nests.Length >= 3 && a.props.Length >= 1 && a.sites.Length >= 2 && a.zones.Length >= 1);

        string dir = ArtDir + "v" + v + "/";
        string jf = dir + StormAliveTuning.Atlas + ".json";
        var atlas = File.Exists(jf) ? JsonUtility.FromJson<JAtlas>(File.ReadAllText(jf)) : null;
        var names = new HashSet<string>();
        if (atlas != null && atlas.sprites != null) foreach (var s in atlas.sprites) names.Add(s.n);
        string missing = "";
        foreach (var s in a.spots) for (int f = 0; f < StormAliveTuning.Frames; f++) if (!names.Contains(StormAliveTuning.SpotCell(s.i, f))) missing += StormAliveTuning.SpotCell(s.i, f) + " ";
        foreach (var n in a.nests) if (!names.Contains(StormAliveTuning.NestCell(n.i))) missing += StormAliveTuning.NestCell(n.i) + " ";
        int pink = -1, W = 0, H = 0;
        if (File.Exists(dir + StormAliveTuning.Atlas + ".png"))
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(dir + StormAliveTuning.Atlas + ".png"));
            W = t.width; H = t.height; pink = 0;
            foreach (var c in t.GetPixels()) if (c.a > .05f && WorldCue.IsPink(c)) pink++;
            Object.DestroyImmediate(t);
        }
        Check("v" + v + " life atlas " + W + " x " + H + " holds every spot's 8 cells and every nest's cell (" + (missing.Length == 0 ? "all" : "missing " + missing) + "), no pink texel (" + pink + ")",
              atlas != null && atlas.sheetW == W && atlas.sheetH == H && missing.Length == 0 && pink == 0);

        StormBaked.Overlay[] defs; StormBaked.Disc[] discs; StormBaked.Box[] boxes;
        StormBaked.Load(folder, out defs, out discs, out boxes);
        string wind = "", far = "";
        int plumes = 0;
        foreach (var s in a.spots)
        {
            if (System.Array.IndexOf(Plumes, s.kind) < 0) continue;
            plumes++;
            if (!(s.dx > 0f && s.dy > 0f)) wind += s.kind + s.i + "(" + s.dx + "," + s.dy + ") ";
            float best = float.MaxValue;
            foreach (var b in boxes) best = Mathf.Min(best, ToBox(s.x, s.y, b));
            if (best > 8f) far += s.kind + s.i + "(" + best.ToString("F0") + " tx) ";
        }
        Check("v" + v + " every one of " + plumes + " plumes drifts with the one wind, toward the lower right " + wind + "and leaves a painted prop (its source in a site window) " + far,
              plumes >= 2 && wind.Length == 0 && far.Length == 0);

        string on = "";
        foreach (var c in a.circles) foreach (var b in boxes) if (ToBox(c.x, c.y, b) < c.r + c.w * .5f) on += c.kind + "/" + b.site + " ";
        foreach (var s in a.sites) foreach (var b in boxes) if (ToBox(s.x, s.y, b) < 40f) on += s.kind + "/" + b.site + " ";
        foreach (var p in a.props) foreach (var b in boxes) if (ToBox(p.x, p.y, b) < 40f) on += p.kind + "/" + b.site + " ";
        Check("v" + v + " no creature haunt, story site or story prop lies on a painted site " + on, on.Length == 0);

        // the gun ground (guns.json, gun_ground.py): every disc clear of the painted sites and the story's life, in the gun search's reach
        var guns = GunGround.Load(folder);
        if (guns == null) return;
        string hit = "";
        foreach (var g in guns.Discs)
        {
            string at = "#" + g.i + " " + g.kind + ": ";
            foreach (var b in boxes) if (ToBox(g.x, g.y, b) < g.r) hit += at + b.site + " ";
            foreach (var s in a.spots) if (s.r > 0f && Apart(g.x, g.y, s.kx, s.ky) < g.r + s.r) hit += at + s.kind + " ";
            foreach (var n in a.nests) if (Apart(g.x, g.y, n.x, n.y) < g.r + n.r) hit += at + "nest ";
            foreach (var c in a.circles) if (Apart(g.x, g.y, c.x, c.y) < g.r + c.r + c.w * .5f) hit += at + c.kind + " ";
            foreach (var p in a.props) if (Apart(g.x, g.y, p.x, p.y) < g.r + (p.kind == "vortex" ? 150f : 45f)) hit += at + p.kind + " ";
            foreach (var s in a.sites) if (Apart(g.x, g.y, s.x, s.y) < g.r + 62f) hit += at + s.kind + " ";
            if (g.x < 166f || g.x > 730f) hit += at + "out of the gun search's reach ";
        }
        Check("v" + v + " its " + guns.Count + " gun discs lie clear of every painted site, plume, nest, haunt, story prop and launch strip " + hit, guns.Count >= 2 && hit.Length == 0);
    }

    // ---- the director live ----

    static WorldBackdrop Fresh(int v, float speed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        Sel.Reset(); Sel.Seed(11); Sel.Force = v;
        var cam = Camera.main;
        cam.orthographic = true; cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Storm");
        wb.Show("Storm", false);
        return wb;
    }

    static StormDirector Director(WorldBackdrop wb) { return wb.Current != null ? wb.Current.Director as StormDirector : null; }

    // is ground point (x, gy) a copy of story texel (tx, ty)?
    static bool AtTexel(StormDirector d, float x, double gy, float tx, float ty)
    {
        float sx; double sgy;
        d.TexelToGround(tx, ty, out sx, out sgy);
        double th = d.Planner.Tile.TileHeight, tw = d.Planner.Tile.TileWidth;
        double dy = System.Math.Abs(gy - sgy) % th; dy = System.Math.Min(dy, th - dy);
        double dx = System.Math.Abs(x - sx) % tw; dx = System.Math.Min(dx, tw - dx);
        return dx < .02 && dy < .02;
    }

    static void Live(int v)
    {
        StormDirector.SeedOverride = 7100 + v * 13;
        var wb = Fresh(v, 2f);
        var d = Director(wb);
        if (d == null) { Check("v" + v + " a Storm director", false); return; }
        var a = d.Alive;
        Check("v" + v + " the director takes its story: " + a.spots.Length + " spots, " + a.nests.Length + " nests, every piece's art found (" + d.AliveWithoutArt + " without)",
              a.spots.Length > 0 && a.nests.Length > 0 && d.AliveWithoutArt == 0 && d.StoryPropsOn && d.StorySitesOn && d.LandZonesOn && d.AliveSpots != null && d.AliveNests != null);

        var frames = new HashSet<int>[a.spots.Length];
        for (int i = 0; i < frames.Length; i++) frames[i] = new HashSet<int>();
        int spotShown = 0, nestShown = 0, nestDark = 0, randomProps = 0, storyProps = 0, landmarks = 0, outZone = 0, onStory = 0, sitesSeen = 0, offSite = 0, bolts = 0, boltIn = 0;
        string bad = "";
        var seenProp = new HashSet<BackdropPiece>();
        for (float t = 0f; t < 150f; t += Dt)
        {
            wb.Step(Dt);
            if (d.AliveSpots != null)
                foreach (var p in d.AliveSpots.items) if (p.active) spotShown++;
            for (int i = 0; i < a.spots.Length; i++) frames[i].Add(d.SpotFrame(i));
            if (d.AliveNests != null)
                for (int i = 0; i < d.AliveNests.items.Count; i++)
                {
                    var p = d.AliveNests.items[i];
                    if (!p.active) continue;
                    nestShown++;
                    if (d.NestLight(i / StormAliveTuning.Copies) <= .002f) nestDark++;
                }
            if (((int)(t / Dt)) % 6 != 0) continue;
            foreach (var pool in new[] { d.Props, d.Cells })
                foreach (var p in pool.items)
                {
                    if (!p.active || !seenProp.Add(p)) continue;
                    bool story = false;
                    foreach (var s in a.props) if (StormAliveTuning.Kind(s.kind) == p.kind && AtTexel(d, p.x, p.gy, s.x, s.y)) story = true;
                    if (story) storyProps++; else { randomProps++; if (bad.Length < 160) bad += StormPropsTuning.Ground[p.kind] + " "; }
                }
            foreach (var pool in d.Landmarks)
            {
                if (pool == d.Sites) continue;
                foreach (var p in pool.items)
                {
                    if (!p.active || p.sr.sprite == null || p.footprint < 0) continue;
                    landmarks++;
                    float h = d.PinnedHalf(p, false) * .98f;
                    if (d.InAliveKeepout(p.x, p.gy, .01f, .01f, true)) outZone++;
                    if (d.InAliveKeepout(p.x, p.gy, h, h * .8f, false)) onStory++;
                }
            }
            foreach (var p in d.Sites.items)
            {
                if (!p.active || p.sr.sprite == null) continue;
                sitesSeen++;
                bool ok = false;
                foreach (var s in a.sites) ok |= AtTexel(d, p.x, p.gy, s.x, s.y);
                if (!ok) offSite++;
            }
            foreach (var p in d.Bolts.items)
            {
                if (!p.active) continue;
                bolts++;
                if (!d.ClearOfAlive(p.x, p.y, .01f, .01f)) boltIn++;
            }
        }
        string still = "";
        for (int i = 0; i < frames.Length; i++) if (frames[i].Count != StormAliveTuning.Frames) still += a.spots[i].kind + a.spots[i].i + "(" + frames[i].Count + ") ";
        Check("v" + v + " spots show (" + spotShown + " piece frames) and loop through all 8 frames " + still, spotShown > 0 && still.Length == 0);
        Check("v" + v + " nests light only on lightning: " + d.NestsLit + " nest lights of " + d.Flashes + " pulses, " + nestShown + " lit piece frames, " + nestDark + " shown while dark",
              d.NestsLit > 0 && d.NestsLit <= d.Flashes && nestDark == 0);
        Check("v" + v + " no vortex or cell dealt at random, only the story's at their texels (" + storyProps + " story, " + randomProps + " other: " + bad + ")",
              storyProps > 0 && randomProps == 0);
        Check("v" + v + " landmarks stand in the works' land zones and clear of the story's keep-outs (" + landmarks + " seen: " + outZone + " outside every zone, " + onStory + " on a keep-out)",
              outZone == 0 && onStory == 0);
        Check("v" + v + " launch sites stand where the story puts them (" + sitesSeen + " seen, " + offSite + " elsewhere)", offSite == 0);
        Check("v" + v + " fork bolts keep off the creature haunts (" + bolts + " bolt frames, " + boltIn + " on a haunt)", boltIn == 0);
        Object.DestroyImmediate(wb.gameObject);
        StormDirector.SeedOverride = 0;
    }

    // ---- 60 fps hygiene ----

    static void Hygiene()
    {
        StormDirector.SeedOverride = 77;
        var wb = Fresh(1, 1.2f);
        var d = Director(wb);
        if (d == null) { Check("a Storm director (hygiene)", false); return; }
        for (float t = 0f; t < 30f; t += Dt) wb.Step(Dt);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 1800; i++) wb.Step(Dt); });
        Check("the story life allocates nothing over 60 s of frames (" + used + " bytes, meter " + meter + ")", meter && used >= 0 && used <= 256);

        var pos = new List<Vector3>(); var spr = new List<Sprite>(); var col = new List<Color>();
        var pools = new List<BackdropPool>();
        foreach (var p in new[] { d.AliveSpots, d.AliveNests, d.AliveCreatures }) if (p != null) pools.Add(p);
        foreach (var pool in pools) foreach (var p in pool.items) { pos.Add(p.root.localPosition); spr.Add(p.sr.sprite); col.Add(p.sr.color); }
        int lit = d.NestsLit;
        for (int i = 0; i < 300; i++) wb.Step(0f);
        bool same = d.NestsLit == lit;
        int k = 0;
        foreach (var pool in pools) foreach (var p in pool.items) { same &= p.root.localPosition == pos[k] && p.sr.sprite == spr[k] && p.sr.color == col[k]; k++; }
        Check("a paused frame (dt 0) moves no plume, nest or creature and lights no nest", same);
        Object.DestroyImmediate(wb.gameObject);
        StormDirector.SeedOverride = 0;
    }
}
