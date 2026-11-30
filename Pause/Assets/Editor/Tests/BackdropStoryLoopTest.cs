using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE STORY LOOPS (2026-11-29; user: each variant "a real place with a real story", not "copy paste of random mishmash"): Tide v3 "The Drowned
// Harbour City", Verdant v3 "The Swallowed City", Frost v2 "Port Halvard, the ice-bound coast" and (2026-11-30) Verdant v2 "Hullhaven, the Landing
// Delta" (the swamp delta: one river round an island town at a colony ship's wreck, big backswamps) and Verdant v1 "The Highland Edge" (the
// autumn highlands: a tall cliff the whole loop, its waterfalls only where water meets it) are each ONE painted 896 x 4096 ground loop laid
// out from a written story (Art/Worlds/<World>/backdrop_story_v<n>~/story.md + its approved layout sketch). Everything the story names -- quays,
// ships, towers, bridges, the town -- is painted INTO the ground, so nothing dealt on top of it (a landmark, a launch site, a wildfire, a whale)
// and nothing that moves may stand on or pass over it.
//   * STORY + ART: the story and the layout are in the repo; the tile is 896 x 4096, joins itself top to bottom, has no hostile-pink texel;
//   * AFFINITY: the class grid covers the tile (64 x 292) and leaves each world its own free ground (open water / dry jungle / flat snow and ice);
//   * ALTITUDE: every set stays keyed to GroundZoom .49; Frost's loop is the one Frost set drawn two columns wide (Spec.TileZoom), a texel the
//     same size on screen as the 448 px tiles';
//   * KEEP-OUT (seeded runs, every dealt thing): Tide -- pieces, pipes, fires, launch sites, crests, palls and the marine life stay on open water,
//     outside every baked disc; Verdant -- wildfires and launch sites stay on land outside every disc; Frost -- landmarks and launch pads stand on
//     the story's flat plots, the whales / orcas / narwhals in open water, and none of them (nor a designed site's decal) touches a painted cell.
public static class BackdropStoryLoopTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BSL] PASS  " : "[BSL] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string Res = "Assets/Art/Backgrounds/Resources/Worlds/";
    const float Dt = 1f / 30f;
    struct Loop { public string world, name, story; public int v; }
    static readonly Loop[] Loops =
    {
        new Loop { world = "Tide", v = 3, name = "The Drowned Harbour City", story = "Assets/Art/Worlds/Tide/backdrop_story_v3~/" },
        new Loop { world = "Verdant", v = 3, name = "The Swallowed City", story = "Assets/Art/Worlds/Verdant/backdrop_story_v3~/" },
        new Loop { world = "Verdant", v = 2, name = "Hullhaven, the Landing Delta", story = "Assets/Art/Worlds/Verdant/backdrop_story_v2~/" },
        new Loop { world = "Verdant", v = 1, name = "The Highland Edge", story = "Assets/Art/Worlds/Verdant/backdrop_story_v1~/" },
        new Loop { world = "Frost", v = 2, name = "Port Halvard", story = "Assets/Art/Worlds/Frost/backdrop_story_v2~/" },
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedStrict = DockGrade.Strict;
        DockGrade.Strict = true;     // the game's own dock rules (another suite may have left them off: Frost then deals its floating icebreaker dock on water)
        try
        {
            foreach (var l in Loops) Art(l);
            Altitude();
            if (TestHarness.FullLane)
            {
                TideLive();
                VerdantLive(3, "the swallowed city's");
                VerdantLive(2, "the delta's (river, levees, marshes, town, wreck, polders)");
                VerdantLive(1, "the highlands' (the Edge, ridges, peaks, rivers, falls, the Old Ones' stone)");
                FrostLive();
            }
        }
        finally
        {
            TideDirector.SeedOverride = 0; VerdantDirector.SeedOverride = 0; FrostDirector.SeedOverride = 0;
            DockGrade.Strict = savedStrict;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            BackdropVariants.For("Tide").Reset(); BackdropVariants.For("Verdant").Reset(); FrostBackdropSelection.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[BSL] failures: " + fails);
        return fails;
    }

    static void Art(Loop l)
    {
        string tag = l.world + " v" + l.v + " \"" + l.name + "\"";
        Check(tag + ": its story and approved layout are in the repo (" + l.story + "story.md, layout_v1.png)", File.Exists(l.story + "story.md") && File.Exists(l.story + "layout_v1.png"));
        string path = Res + BackdropCatalog.TileFolder(l.world, l.v).Substring("Worlds/".Length) + "mid.png";
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int W = tex.width, H = tex.height;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        int pink = 0, clear = 0;
        foreach (var c in px) { if (c.a < 255) clear++; if (WorldCue.IsPink(c)) pink++; }
        Check(tag + ": one opaque " + W + " x " + H + " ground loop (896 x 4096), no hostile-pink texel (" + pink + ")", W == 896 && H == 4096 && clear == 0 && pink == 0);
        // joins itself: the step over the wrap (last row -> first row) is no bigger than the art's own row-to-row steps
        var step = new float[H];
        for (int y = 0; y < H; y++)
        {
            int y1 = (y + 1) % H;
            double s = 0;
            for (int x = 0; x < W; x++)
            {
                Color32 a = px[y * W + x], b = px[y1 * W + x];
                s += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
            }
            step[y] = (float)(s / (W * 3 * 255.0));
        }
        float wrap = step[H - 1];
        var sorted = (float[])step.Clone();
        System.Array.Sort(sorted);
        float p95 = sorted[(int)(H * .95f)];
        Check(tag + ": the loop joins itself top to bottom (wrap step " + wrap.ToString("F4") + " <= the art's own p95 row step " + p95.ToString("F4") + ")", wrap <= p95);
        var mask = GroundMask.Load(l.world, l.v);
        bool grid = mask != null && mask.Cols == 64 && Mathf.Abs(H / (W / (float)mask.Cols) - mask.Rows) < 1f;
        float water = grid ? mask.Share(GroundClass.Water) : 0f, open = grid ? mask.Share(GroundClass.Open) : 0f, built = grid ? mask.Share(GroundClass.Built) : 0f;
        bool free = l.world == "Tide" ? water > .08f && built == 0f : l.world == "Frost" ? water > .04f && open > .02f && built > .02f : water > .01f && water < (l.v == 2 ? .4f : .2f);   // the swamp delta is a third water (river, arms, marshes, mere, drowned polders)
        Check(tag + ": the class grid covers the tile in square cells (" + (mask != null ? mask.Cols + " x " + mask.Rows : "-") + ") and leaves the story's free ground (water " +
              water.ToString("F3") + ", open " + open.ToString("F3") + ", built " + built.ToString("F3") + ")", grid && free);
    }

    static void Altitude()
    {
        foreach (var l in Loops)
        {
            var spec = BackdropCatalog.For(l.world);
            Check(l.world + " v" + l.v + ": the loop is drawn two ground columns wide (tile zoom " + spec.TileZoom(l.v) + " = .98) and everything on it is keyed to the .49 altitude (" + spec.PieceZoom + ")",
                  Mathf.Approximately(spec.TileZoom(l.v), .98f) && Mathf.Approximately(spec.PieceZoom, .49f));
        }
        var frost = BackdropCatalog.For("Frost");
        bool others = true;
        for (int v = 1; v <= 4; v++) if (v != 2) others &= Mathf.Approximately(frost.TileZoom(v), FrostTuning.GroundZoom) && !FrostTuning.IsLoop(v) && FrostSites.TileW(v) == 448f && FrostSites.TileH(v) == 896f;
        Check("Frost: only the story loop changes format (v2: 896 x 4096 at TileZoom; v1 / v3 / v4 stay 448 x 896 repeated at GroundZoom), a texel the same size on screen in both",
              others && FrostTuning.IsLoop(2) && FrostSites.TileW(2) == 896f && FrostSites.TileH(2) == 4096f &&
              Mathf.Approximately(FrostTuning.TileZoom / 896f, FrostTuning.GroundZoom / 448f));
    }

    static WorldBackdrop Fresh(string world, int v, float speed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        if (world == "Frost") { FrostBackdropSelection.Reset(); FrostBackdropSelection.Seed(11); FrostBackdropSelection.Force = v; }
        else { var sel = BackdropVariants.For(world); sel.Reset(); sel.Seed(11); sel.Force = v; }
        var cam = Camera.main;
        cam.orthographic = true; cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        return wb;
    }

    static bool On(GroundPlanner pl, BackdropPiece p, GroundClass c) { return (pl.ClassAt(p.x, p.gy) & c) != 0; }

    static void TideLive()
    {
        int pieces = 0, life = 0, dry = 0, inside = 0, runs = 0;
        string bad = "";
        for (int run = 0; run < 8; run++)
        {
            TideDirector.SeedOverride = 500 + run * 7;
            var wb = Fresh("Tide", 3, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as TideDirector : null;
            if (d == null) continue;
            runs++;
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                foreach (var pool in new[] { d.Ground, d.Sites, d.Pipes, d.Fires })
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.sr.sprite == null) continue;
                        pieces++;
                        if (!On(d.Planner, p, GroundClass.Water)) { dry++; if (bad.Length < 160) bad += p.sr.sprite.name + " "; }
                    }
                foreach (var pool in new[] { d.Props, d.Bigs })
                {
                    if (pool == null) continue;
                    foreach (var p in pool.items)
                    {
                        if (!p.active) continue;
                        life++;
                        if (d.InKeepout(p.x, p.gy, p.size * .2f, p.size * .2f)) { inside++; if (bad.Length < 160) bad += "life "; }
                    }
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        TideDirector.SeedOverride = 0;
        Check("Tide v3: over " + runs + " seeded runs every dealt piece, pipe, fire and launch site lies on the open water of the bay, the lagoon, the basin or the Crescent (" +
              pieces + " samples, " + dry + " off it) and no marine life is over the drowned city (" + life + " samples, " + inside + " inside a disc) " + bad,
              runs == 8 && pieces > 0 && dry == 0 && inside == 0);
    }

    static void VerdantLive(int v, string discsOf)
    {
        int pieces = 0, wet = 0, inside = 0, runs = 0;
        for (int run = 0; run < 8; run++)
        {
            VerdantDirector.SeedOverride = 500 + run * 7;
            var wb = Fresh("Verdant", v, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as VerdantDirector : null;
            if (d == null) continue;
            runs++;
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                foreach (var pool in new[] { d.Fires, d.Sites })
                    foreach (var p in pool.items)
                    {
                        if (!p.active) continue;
                        pieces++;
                        if (On(d.Planner, p, GroundClass.Water)) wet++;
                        if (d.InKeepout(p.x, p.gy, 0f)) inside++;
                    }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        VerdantDirector.SeedOverride = 0;
        Check("Verdant v" + v + ": over " + runs + " seeded runs every wildfire, burn piece and launch site stands on land (" + wet + " in the water) outside " + discsOf + " discs (" +
              pieces + " samples, " + inside + " inside)", runs == 8 && pieces > 0 && wet == 0 && inside == 0);
    }

    static void FrostLive()
    {
        int land = 0, life = 0, painted = 0, offPlot = 0, dry = 0, decals = 0, runs = 0;
        string bad = "";
        float widthRatio = 0f;
        for (int run = 0; run < 8; run++)
        {
            FrostDirector.SeedOverride = 500 + run * 7;
            var wb = Fresh("Frost", 2, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as FrostDirector : null;
            if (d == null) continue;
            runs++;
            var pl = d.Planner;
            if (run == 0 && pl.Ready) widthRatio = pl.Tile.TileWidth / (wb.Current.HalfWidth * 2f * 1.02f);
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                foreach (var pool in new[] { d.Ground, d.Sites })
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.sr.sprite == null) continue;
                        land++;
                        if (!On(pl, p, GroundClass.Open)) { offPlot++; if (bad.Length < 160) bad += p.sr.sprite.name + " "; }
                        if (pl.Match(p.x, p.gy, p.size * .2f, p.size * .15f, GroundClass.Built) > 0f) { painted++; if (bad.Length < 160) bad += p.sr.sprite.name + "(painted) "; }
                    }
                if (d.Props != null)
                    foreach (var p in d.Props.items)
                    {
                        if (!p.active) continue;
                        life++;
                        if (!On(pl, p, GroundClass.Water)) { dry++; if (bad.Length < 160) bad += "creature "; }
                        if (pl.Match(p.x, p.gy, p.size * .2f, p.size * .15f, GroundClass.Built) > 0f) { painted++; if (bad.Length < 160) bad += "creature(painted) "; }
                    }
                var dec = d.Decal;
                if (dec != null && dec.active)
                {
                    decals++;
                    float x, hx, hy; double gy;
                    if (d.DecalBox(out x, out gy, out hx, out hy) && pl.Match(x, gy, hx * .5f, hy * .5f, GroundClass.Built) > .5f) { painted++; if (bad.Length < 160) bad += "decal "; }
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        FrostDirector.SeedOverride = 0;
        Check("Frost v2: the loop is drawn two columns wide (" + widthRatio.ToString("F3") + " of the tile span = TileZoom .98)", Mathf.Abs(widthRatio - FrostTuning.TileZoom) < .005f);
        Check("Frost v2: over " + runs + " seeded runs every landmark and launch pad stands on a flat plot of the story (" + land + " samples, " + offPlot + " off a plot), every whale / orca / narwhal in open water (" +
              life + " samples, " + dry + " not), and none of them nor a designed site's decal (" + decals + " samples) touches the painted port (" + painted + ") " + bad,
              runs == 8 && land > 0 && offPlot == 0 && dry == 0 && painted == 0);
    }
}
