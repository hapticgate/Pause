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
// 2026-11-30: Tide v2 "The Greyling Field" (an abandoned offshore rig field) joins them; its dealt pieces and marine life keep to the Outer Water
// and the Sound's south reach (TideLive runs it too).
//   * STORY + ART: the story and the layout are in the repo; the tile is 896 x 4096, joins itself top to bottom, has no hostile-pink texel;
//   * AFFINITY: the class grid covers the tile (64 x 292) and leaves each world its own free ground (open water / dry jungle / flat snow and ice);
//   * ALTITUDE: every set stays keyed to GroundZoom .49; Frost's loops (v1, v2, v4) are drawn two columns wide (Spec.TileZoom), a texel the
//     same size on screen as v3's 448 px tiles';
//   * KEEP-OUT (seeded runs, every dealt thing): Tide -- pieces, pipes, fires, launch sites, crests, palls and the marine life stay on open water,
//     outside every baked disc; Verdant -- wildfires and launch sites stay on land outside every disc; Frost -- landmarks and launch pads stand on
//     the story's flat plots, the whales / orcas / narwhals in open water, and none of them (nor a designed site's decal) touches a painted cell;
//     Ember v1 "Caldera Fields: Hearthwell" (2026-11-30) -- eruptions, ash palls and launch sites stand only on the story's three open ash flats
//     (Ash Flats, Bench Flats, Fissure Field), outside every keep-out disc, and no eruption on the Ash Flats (the story's nofire discs).
//     Ember v2 "Forge City: Anvil" (2026-11-30) -- eruptions, ash palls and launch sites stand only on the story's four open grounds, outside
//     every keep-out disc, and eruptions only on the Breakout Flats (the story's nofire discs over the Dead Sidings, the Parade and Forge Square).
//     (Ember has no worms, whales or vortices: its movers are the eruptions' palls, held off the discs here.)
//     Desert v2 "The Gorge of Ammar" (2026-11-30) -- the worms swim only the sand (the wash, the Sand Reach) and never meet a prop or a site,
//     the live props are only the story's kinds on the story's plots, the launch sites on the gorge floor, none on anything painted.
//     (2026-11-30) Frost v3 "Jernberg, the mine at the head of the Ore Line" is the second Frost loop: its landmarks and launch pads on its own
//     plots, and nothing scattered on it (no prop, no decal: FrostPropsTuning.StoryOnly; its life is its alive overlays).
//   * WILD (2026-11-30, FrostTuning.IsWild): Frost v1 "The Long Lead" (open pack ice and a lead) and v4 "The Varr Ice Stream" (a glacier night) are
//     wilderness loops: no landmark, no static prop and no designed site is ever dealt -- only the launch pads (gameplay) and, in v1's lead, the
//     whales / orcas / narwhals; on the glacier (no water) not even those.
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
        new Loop { world = "Tide", v = 2, name = "The Greyling Field", story = "Assets/Art/Worlds/Tide/backdrop_story_v2~/" },
        new Loop { world = "Verdant", v = 3, name = "The Swallowed City", story = "Assets/Art/Worlds/Verdant/backdrop_story_v3~/" },
        new Loop { world = "Verdant", v = 2, name = "Hullhaven, the Landing Delta", story = "Assets/Art/Worlds/Verdant/backdrop_story_v2~/" },
        new Loop { world = "Verdant", v = 1, name = "The Highland Edge", story = "Assets/Art/Worlds/Verdant/backdrop_story_v1~/" },
        new Loop { world = "Frost", v = 2, name = "Port Halvard", story = "Assets/Art/Worlds/Frost/backdrop_story_v2~/" },
        new Loop { world = "Ember", v = 1, name = "Caldera Fields: Hearthwell", story = "Assets/Art/Worlds/Ember/backdrop_story_v1~/" },
        new Loop { world = "Ember", v = 2, name = "Forge City: Anvil", story = "Assets/Art/Worlds/Ember/backdrop_story_v2~/" },
        new Loop { world = "Desert", v = 2, name = "The Gorge of Ammar", story = "Assets/Art/Worlds/Desert/backdrop_story_v2~/" },
        new Loop { world = "Frost", v = 3, name = "Jernberg", story = "Assets/Art/Worlds/Frost/backdrop_story_v3~/" },
        new Loop { world = "Frost", v = 1, name = "The Long Lead", story = "Assets/Art/Worlds/Frost/backdrop_story_v1~/" },
        new Loop { world = "Frost", v = 4, name = "The Varr Ice Stream", story = "Assets/Art/Worlds/Frost/backdrop_story_v4~/" },
        // the wild redo (2026-11-30): the Erg Edge by day and at night (one painting, one story folder) and the Dry Lake
        new Loop { world = "Desert", v = 1, name = "Day Dunes: the Erg Edge", story = "Assets/Art/Worlds/Desert/backdrop_story_v1~/" },
        new Loop { world = "Desert", v = 3, name = "Salt Flat: the Dry Lake", story = "Assets/Art/Worlds/Desert/backdrop_story_v3~/" },
        new Loop { world = "Desert", v = 4, name = "Night Dunes: the Erg Edge at night", story = "Assets/Art/Worlds/Desert/backdrop_story_v1~/" },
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
            for (int v = 1; v <= 4; v++) DesertPlaced(v);
            for (int v = 1; v <= 4; v++) DesertSpread(v);
            AliveOffPlots(3);
            if (TestHarness.FullLane)
            {
                TideLive(3);
                TideLive(2);
                VerdantLive(3, "the swallowed city's");
                VerdantLive(2, "the delta's (river, levees, marshes, town, wreck, polders)");
                VerdantLive(1, "the highlands' (the Edge, ridges, peaks, rivers, falls, the Old Ones' stone)");
                FrostLive(2, 8);
                FrostLive(3, 8);
                FrostLive(1, 4);     // the wild loops: fewer runs (the keep-out machinery is v2's; these hold the wild rule)
                FrostLive(4, 4);
                EmberLive(1, "the Ash Flats");
                EmberLive(2, "the Dead Sidings, the Parade and Forge Square");
                DesertLive();
            }
        }
        finally
        {
            TideDirector.SeedOverride = 0; VerdantDirector.SeedOverride = 0; FrostDirector.SeedOverride = 0; EmberDirector.SeedOverride = 0; DesertDirector.SeedOverride = 0;
            DockGrade.Strict = savedStrict;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            BackdropVariants.For("Tide").Reset(); BackdropVariants.For("Verdant").Reset(); BackdropVariants.For("Ember").Reset(); BackdropVariants.For("Desert").Reset(); FrostBackdropSelection.Reset();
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
        // Frost: open water (v4 the glacier: its crevasse fields are W), flat plots for the launch pads, and the painted story (B: the quays, or on a
        // wild loop its one human trace and every alive overlay's spot with its margin) all present; v3 Jernberg is inland (no sea): its plots and its story
        bool free = l.world == "Tide" ? water > .08f && built == 0f : l.world == "Frost" ? (l.v == 3 ? open > .02f && built > .02f : water > .04f && open > .02f && built > .02f) :
                    // v2: the wash's sand, the reservoir's crust, the benches; v1 / v4: the erg's sand, the clay pan, the serir; v3: the lunettes, the salt crust, the playa
                    l.world == "Desert" ? water > .1f && open > (l.v == 2 ? .02f : 0f) && built > .05f :
                    l.world == "Ember" ? water > .05f && open > .05f && open < .3f : water > .01f && water < (l.v == 2 ? .4f : .2f);   // the swamp delta is a third water (river, arms, marshes, mere, drowned polders)
        Check(tag + ": the class grid covers the tile in square cells (" + (mask != null ? mask.Cols + " x " + mask.Rows : "-") + ") and leaves the story's free ground (water " +
              water.ToString("F3") + ", open " + open.ToString("F3") + ", built " + built.ToString("F3") + ")", grid && free);
    }

    // Frost v3: every alive overlay (the caribou, the fox, the ducks, the ravens, smoke, steam, the beacon) stays off the plots a landmark or a
    // launch pad may be dealt on: its lit box (tile texels) covers no Open cell of the mask (data.py keeps each plot clear of every box).
    [System.Serializable] class AliveDefs { public FrostAlive.Overlay[] overlays; public float tileW, tileH, S; }
    static void AliveOffPlots(int v)
    {
        string path = Res + "Frost/Backdrop3/v" + v + "/" + FrostAlive.Atlas + ".json";
        var mask = GroundMask.Load("Frost", v);
        var d = File.Exists(path) ? JsonUtility.FromJson<AliveDefs>(File.ReadAllText(path)) : null;
        if (d == null || d.overlays == null || mask == null || d.S <= 0f) { Check("Frost v" + v + ": its alive overlays and mask load", false); return; }
        int on = 0;
        string first = "";
        foreach (var o in d.overlays)
        {
            if (o.lit == null || o.lit.Length != 4) { on++; continue; }
            float x0 = o.x + (o.lit[0] - o.px) / d.S, x1 = o.x + (o.lit[2] - o.px) / d.S, y0 = o.y + (o.lit[1] - o.py) / d.S, y1 = o.y + (o.lit[3] - o.py) / d.S;
            bool hit = false;
            for (float y = y0; y <= y1 && !hit; y += 4f)
                for (float x = x0; x <= x1 && !hit; x += 4f)
                    hit = (mask.At(Mathf.Clamp01(x / d.tileW), 1f - y / d.tileH) & GroundClass.Open) != 0;
            if (hit) { on++; if (first.Length == 0) first = " (first: #" + o.i + " " + o.kind + ")"; }
        }
        Check("Frost v" + v + ": " + d.overlays.Length + " alive overlays, none on a plot a landmark or launch pad is dealt on (" + on + " on)" + first, d.overlays.Length >= 8 && on == 0);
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
        bool loops = true;
        foreach (int v in new[] { 1, 2, 3, 4 })
            loops &= FrostTuning.IsLoop(v) && Mathf.Approximately(frost.TileZoom(v), FrostTuning.TileZoom) && FrostSites.TileW(v) == 896f && FrostSites.TileH(v) == 4096f;
        Check("Frost: every layout is a story loop (v1, v2, v3, v4: 896 x 4096 at TileZoom), a texel the same size on screen as the old 448 x 896 tile at GroundZoom",
              loops && Mathf.Approximately(FrostTuning.TileZoom / 896f, FrostTuning.GroundZoom / 448f));
        Check("Frost: v1 and v4 are the wild loops (FrostTuning.IsWild), v2 and v3 are not, and no landmark family is weighted on a wild one",
              FrostTuning.IsWild(1) && FrostTuning.IsWild(4) && !FrostTuning.IsWild(2) && !FrostTuning.IsWild(3) && System.Array.TrueForAll(FrostTuning.FamilyWeights[1], w => w == 0) &&
              System.Array.TrueForAll(FrostTuning.FamilyWeights[4], w => w == 0));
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

    static void TideLive(int v)
    {
        int pieces = 0, life = 0, dry = 0, inside = 0, runs = 0;
        string bad = "";
        for (int run = 0; run < 8; run++)
        {
            TideDirector.SeedOverride = 500 + run * 7;
            var wb = Fresh("Tide", v, 1.5f);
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
        Check("Tide v" + v + ": over " + runs + " seeded runs every dealt piece, pipe, fire and launch site lies on " + (v == 3 ? "the open water of the bay, the lagoon, the basin or the Crescent" : "the open water of the Outer Water and the Sound's south reach") + " (" +
              pieces + " samples, " + dry + " off it) and no marine life is over " + (v == 3 ? "the drowned city" : "the field") + " (" + life + " samples, " + inside + " inside a disc) " + bad,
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

    // v2 Port Halvard (its designed sites' decals, whales / orcas / narwhals in the channel), v3 Jernberg (nothing scattered: no prop, no decal)
    // and the wild v1 / v4 (only launch pads and creatures)
    static void FrostLive(int v, int runsWanted)
    {
        int land = 0, life = 0, painted = 0, offPlot = 0, dry = 0, decals = 0, runs = 0;
        int landmarks = 0, human = 0, pads = 0;      // (the wild rule: no landmark, no prop but a creature)
        int crowded = 0, lined = 0, onPond = 0, peakLanded = 0;   // (a story loop's spread, FrostTuning.Spread; Jernberg's thin ice)
        bool wild = FrostTuning.IsWild(v);
        string bad = "";
        float widthRatio = 0f;
        for (int run = 0; run < runsWanted; run++)
        {
            FrostDirector.SeedOverride = 500 + run * 7;
            var wb = Fresh("Frost", v, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as FrostDirector : null;
            if (d == null) continue;
            runs++;
            var pl = d.Planner;
            if (run == 0 && pl.Ready) widthRatio = pl.Tile.TileWidth / (wb.Current.HalfWidth * 2f * 1.02f);
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                var standing = new List<Vector2>();
                float k = pl.Ready ? pl.Tile.TileWidth / 896f : 1f;   // world units per tile texel
                foreach (var pool in new[] { d.Ground, d.Sites })
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.sr.sprite == null) continue;
                        foreach (var q in standing)
                        {
                            if (Vector2.Distance(q, new Vector2(p.x, (float)p.gy)) < FrostTuning.SpreadMin * k - .01f) { crowded++; if (bad.Length < 160) bad += p.sr.sprite.name + "(crowded) "; }
                        }
                        for (int a = 0; a < standing.Count; a++)
                            for (int b = a + 1; b < standing.Count; b++)
                                if (FrostDirector.Flat(new Vector2(p.x, (float)p.gy), standing[a], standing[b], FrostTuning.SpreadSpan * k) < FrostTuning.SpreadHeight * k - .01f)
                                { lined++; if (bad.Length < 160) bad += p.sr.sprite.name + "(in a line) "; }
                        standing.Add(new Vector2(p.x, (float)p.gy));
                        land++;
                        if (pool == d.Ground) landmarks++; else pads++;
                        // (a landmark is read under its SLAB, where the placer reads it: PieceRule.foot, the relay's slab .33 of its size below the
                        // drawing's centre -- the centre itself may stand a few texels past a plot's north edge where the slab's rim forgives one point)
                        double slab = p.gy + (pool == d.Ground ? FrostTuning.FootOf(p.sr.sprite.name) * p.size : 0f);
                        if ((pl.ClassAt(p.x, slab) & GroundClass.Open) == 0) { offPlot++; if (bad.Length < 160) bad += p.sr.sprite.name + " "; }
                        if (v == 3)
                        {
                            // Jernberg's tailings pond: only its two road aprons are plot, the middle is thin ice (data.py C)
                            var uv = pl.UV(p.x, slab); float tx = uv.x * 896f, ty = (1f - uv.y) * 4096f;
                            if (tx > 330f && tx < 610f && ty > 3080f && ty < 3400f) { onPond++; if (bad.Length < 160) bad += p.sr.sprite.name + "(pond) "; }
                        }
                        if (pl.Match(p.x, p.gy, p.size * .2f, p.size * .15f, GroundClass.Built) > 0f) { painted++; if (bad.Length < 160) bad += p.sr.sprite.name + "(painted) "; }
                        if (d.Alive.InKeepout(pl, p.x, p.gy, p.size * .2f, p.size * .15f)) { painted++; if (bad.Length < 160) bad += p.sr.sprite.name + "(alive disc) "; }
                    }
                peakLanded = Mathf.Max(peakLanded, standing.Count);
                if (d.Props != null)
                    for (int i = 0; i < d.Props.items.Count; i++)
                    {
                        var p = d.Props.items[i];
                        if (!p.active) continue;
                        life++;
                        if (!FrostSites.IsCreature(d.PropKind(i))) { human++; if (bad.Length < 160) bad += "prop" + d.PropKind(i) + " "; }
                        if (!On(pl, p, GroundClass.Water)) { dry++; if (bad.Length < 160) bad += "creature "; }
                        if (pl.Match(p.x, p.gy, p.size * .2f, p.size * .15f, GroundClass.Built) > 0f) { painted++; if (bad.Length < 160) bad += "creature(painted) "; }
                        if (d.Alive.InKeepout(pl, p.x, p.gy, p.size * .2f, p.size * .15f)) { painted++; if (bad.Length < 160) bad += "creature(alive disc) "; }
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
        Check("Frost v" + v + ": the loop is drawn two columns wide (" + widthRatio.ToString("F3") + " of the tile span = TileZoom .98)", Mathf.Abs(widthRatio - FrostTuning.TileZoom) < .005f);
        if (v == 3) Check("Frost v3: nothing scattered on the story (" + life + " prop samples, " + decals + " decal samples)", life == 0 && decals == 0);
        if (!wild)
        {
            Check("Frost v" + v + ": over " + runs + " seeded runs every landmark and launch pad stands on a flat plot of the story (" + land + " samples, " + offPlot + " off a plot), every whale / orca / narwhal in open water (" +
                  life + " samples, " + dry + " not), and none of them nor a designed site's decal (" + decals + " samples) touches the painted port (" + painted + ") " + bad,
                  runs == runsWanted && land > 0 && offPlot == 0 && dry == 0 && painted == 0);
            if (FrostTuning.Spreads(v))
                Check("Frost v" + v + ": the story's spread -- no two landmarks / pads standing closer than " + FrostTuning.SpreadMin + " texels (" + crowded +
                      "), no three in a near-straight line within one view (" + lined + "; under " + FrostTuning.SpreadHeight + " texels high within " +
                      FrostTuning.SpreadSpan + "), at most " + peakLanded + " standing at once", crowded == 0 && lined == 0);
            if (v == 3)
                Check("Frost v3: nothing dealt on the middle of the tailings pond, thin ice over slurry (" + onPond + " samples; only its two road aprons are plot)", onPond == 0);
            return;
        }
        Check("Frost v" + v + " (wild): over " + runs + " seeded runs every launch pad stands on a flat plot of the story (" + pads + " samples, " + offPlot + " off a plot) and none touches the painted ground or an alive overlay's spot (" +
              painted + ") " + bad, runs == runsWanted && offPlot == 0 && painted == 0);
        Check("Frost v" + v + " (wild): nothing human is ever dealt -- no landmark (" + landmarks + " samples), no designed site's decal (" + decals + "), no prop but a whale / orca / narwhal (" + human + ")" +
              (FrostTuning.IsGlacier(v) ? ", and on the glacier no prop at all (" + life + ")" : ", each in open water (" + life + " samples, " + dry + " not)"),
              runs == runsWanted && landmarks == 0 && decals == 0 && human == 0 && dry == 0 && (!FrostTuning.IsGlacier(v) || life == 0));
    }
    // v: the Ember story loop; squares: the open grounds its nofire discs keep eruptions off
    static void EmberLive(int v, string squares)
    {
        int fires = 0, sites = 0, palls = 0, offFlat = 0, inside = 0, ashFires = 0, runs = 0;
        string bad = "";
        for (int run = 0; run < 8; run++)
        {
            EmberDirector.SeedOverride = 500 + run * 7 + v * 1000;
            var wb = Fresh("Ember", v, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as EmberDirector : null;
            if (d == null) continue;
            runs++;
            var pl = d.Planner;
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                foreach (var p in d.Fires.items)
                {
                    if (!p.active) continue;
                    fires++;
                    float k = p.size * EmberTuning.FireKeepShare * .98f;
                    if (!On(pl, p, GroundClass.Open)) { offFlat++; if (bad.Length < 160) bad += "eruption(off) "; }
                    if (d.InKeepout(p.x, p.gy, k, k)) { inside++; if (bad.Length < 160) bad += "eruption(disc) "; }
                    if (d.InNoFire(p.x, p.gy, k, k)) { ashFires++; if (bad.Length < 160) bad += "eruption(nofire) "; }
                }
                foreach (var p in d.Sites.items)
                {
                    if (!p.active || p.sr.sprite == null) continue;
                    sites++;
                    var rule = EmberTuning.Rule(p.sr.sprite.name);
                    if (!On(pl, p, GroundClass.Open)) { offFlat++; if (bad.Length < 160) bad += p.sr.sprite.name + "(off) "; }
                    if (d.InKeepout(p.x, p.gy, GroundPlanner.HalfX(rule, p.size) * .98f, GroundPlanner.HalfY(rule, p.size) * .98f)) { inside++; if (bad.Length < 160) bad += p.sr.sprite.name + "(disc) "; }
                }
                foreach (var p in d.Palls.items)
                {
                    if (!p.active || p.sr.color.a <= .01f) continue;
                    palls++;
                    if (d.InKeepout(p.x, p.gy + p.vy * p.age, p.size * .2f, p.size * .2f)) { inside++; if (bad.Length < 160) bad += "pall "; }
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        EmberDirector.SeedOverride = 0;
        var probe = Fresh("Ember", v, .6f);
        var pd = probe.Current != null ? probe.Current.Director as EmberDirector : null;
        int nofire = pd != null ? pd.NoFireDiscs.Length : 0;
        Object.DestroyImmediate(probe.gameObject);
        Check("Ember v" + v + ": over " + runs + " seeded runs every eruption and launch site stands on the story's open ash flats (" + fires + " eruption, " + sites + " site samples, " + offFlat +
              " off them), none of them nor an ash pall (" + palls + " samples) touches a keep-out disc (" + inside + "), and no eruption is on " + squares + " (" + nofire + " nofire discs, " +
              ashFires + " inside) " + bad, runs == 8 && fires > 0 && sites > 0 && nofire > 0 && offFlat == 0 && inside == 0 && ashFires == 0);
    }

    // Desert v2's placed props (alive.json "props", 2026-11-30: the user's "make sure to place these in sensible locations"): each one's WHOLE
    // opaque footprint (its atlas cell's alpha > 60 box, at the story's drawn size) on open floor -- every mask cell under it free (no wall, no
    // talus, no ruin: C), its centre on its own context (DesertPropsTuning.OnContext's ctx flag) -- and every two footprints FootGap texels
    // apart, their keep-outs not overlapping.
    const float FootGap = 24f;
    const float SiteHalfX = 48f, SiteHalfY = 40f;
    static void DesertPlaced(int v)
    {
        string dir = Res + "Desert/Backdrop3/v" + v + "/";
        var data = JsonUtility.FromJson<DesertAliveTuning.Data>(File.ReadAllText(dir + "alive.json"));
        var mask = File.ReadAllLines(dir + "mask.txt");
        var ctx = File.ReadAllLines(dir + "ctx.txt");
        var tex = new Texture2D(2, 2);
        bool atlas = File.Exists(dir + DesertPropsTuning.Atlas + ".png");      // (v3, the wild basin, has no people: no atlas)
        if (atlas) tex.LoadImage(File.ReadAllBytes(dir + DesertPropsTuning.Atlas + ".png"));
        var sheet = atlas ? JsonUtility.FromJson<Sheet>(File.ReadAllText(dir + DesertPropsTuning.Atlas + ".json")) : new Sheet { sprites = new Sheet.Cell[0] };
        float texelPx = 1080f * DesertTuning.GroundZoom * 2f / 896f;          // a tile texel on a 1080 px screen (the tile drawn at TileZoom .98)
        float scale = DesertPropsTuning.StoryScale(v);
        int want = DesertPropsTuning.StoryKinds(v).Length;
        int n = data.props != null ? data.props.Length : 0;
        var box = new Rect[n];
        var keep = new float[n];
        string bad = "";
        int onC = 0, offCtx = 0, close = 0, overlap = 0, kinds = 0;
        var seenKinds = new HashSet<string>();
        for (int i = 0; i < n; i++)
        {
            var q = data.props[i];
            int kd = DesertPropsTuning.IndexOf(q.kind);
            if (kd < 0) { bad += q.kind + "? "; continue; }
            if (seenKinds.Add(q.kind)) kinds++;
            Sheet.Cell cell = null;
            foreach (var c in sheet.sprites) if (c.n == q.kind + "_0_00") cell = c;
            if (cell == null) { bad += q.kind + "_0_00 missing "; continue; }
            float k = tex.width / (float)(sheet.sheetW > 0 ? sheet.sheetW : tex.width);
            int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
            for (int y = 0; y < (int)(cell.h * k); y++)
                for (int x = 0; x < (int)(cell.w * k); x++)
                    if (tex.GetPixel((int)(cell.x * k) + x, (int)(cell.y * k) + y).a > 60f / 255f)
                    { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            // the cell's px at the drawn size -> texels; the sheet's rows count up from the bottom (texel y counts down)
            float f = DesertPropsTuning.Kinds[kd].px * DesertPropsTuning.AltitudeK * scale / (cell.w * k) / texelPx;
            float w = cell.w * k, h = cell.h * k;
            box[i] = Rect.MinMaxRect(q.x + (x0 - w / 2f) * f, q.y - (y1 + 1 - h / 2f) * f, q.x + (x1 + 1 - w / 2f) * f, q.y - (y0 - h / 2f) * f);
            keep[i] = (DesertPropsTuning.Kinds[kd].px * DesertPropsTuning.AltitudeK * scale * DesertPropsTuning.KeepCore + DesertPropsTuning.KeepMarginPx) / texelPx;
            for (int r = Mathf.FloorToInt(box[i].yMin / 14f); r <= Mathf.FloorToInt(box[i].yMax / 14f); r++)
                for (int c = Mathf.FloorToInt(box[i].xMin / 14f); c <= Mathf.FloorToInt(box[i].xMax / 14f); c++)
                    if (r < 0 || r >= mask.Length || c < 0 || c >= mask[r].Length || mask[r][c] == 'C') { onC++; if (bad.Length < 300) bad += q.kind + "@C(" + c + "," + r + ") "; }
            int need = DesertPropsTuning.Kinds[kd].on == DesertPropsTuning.Place.Rocky ? 2 : 1;
            int cr = Mathf.FloorToInt(q.y / 14f), cc = Mathf.FloorToInt(q.x / 14f);
            if ((System.Convert.ToInt32(ctx[cr][cc].ToString(), 16) & need) == 0) { offCtx++; bad += q.kind + "@ctx "; }
        }
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float gx = Mathf.Max(box[j].xMin - box[i].xMax, box[i].xMin - box[j].xMax), gy = Mathf.Max(box[j].yMin - box[i].yMax, box[i].yMin - box[j].yMax);
                if (Mathf.Max(gx, gy) < FootGap) { close++; bad += data.props[i].kind + "~" + data.props[j].kind + " "; }
                float kk = (keep[i] + keep[j]) * .98f;
                if (Mathf.Abs(data.props[i].x - data.props[j].x) < kk && Mathf.Abs(data.props[i].y - data.props[j].y) < kk) { overlap++; bad += data.props[i].kind + "#" + data.props[j].kind + " "; }
            }
        // the story's elite launch sites (alive.json "sites", DesertDirector.StorySite): a known site kind each, the drawn footprint (SiteHalf
        // texels round the spot: a site's mid size on the 2.85-wide view) on open floor and clear of every prop's footprint
        int sitesN = data.sites != null ? data.sites.Length : 0, siteBad = 0;
        for (int i = 0; i < sitesN; i++)
        {
            var s = data.sites[i];
            if (System.Array.IndexOf(DesertTuning.SiteNames, s.kind) < 0) { siteBad++; bad += s.kind + "? "; continue; }
            var sb = Rect.MinMaxRect(s.x - SiteHalfX, s.y - SiteHalfY, s.x + SiteHalfX, s.y + SiteHalfY);
            for (int r = Mathf.FloorToInt(sb.yMin / 14f); r <= Mathf.FloorToInt(sb.yMax / 14f); r++)
                for (int c = Mathf.FloorToInt(sb.xMin / 14f); c <= Mathf.FloorToInt(sb.xMax / 14f); c++)
                    if (r < 0 || r >= mask.Length || c < 0 || c >= mask[r].Length || mask[r][c] == 'C') { siteBad++; if (bad.Length < 300) bad += s.kind + "@C(" + c + "," + r + ") "; }
            for (int j = 0; j < n; j++) if (sb.Overlaps(box[j])) { siteBad++; bad += s.kind + "~" + data.props[j].kind + " "; }
        }
        Check("Desert v" + v + ": the story's " + sitesN + " launch sites are placed, each on open floor clear of the props (" + siteBad + " bad)", sitesN >= 3 && siteBad == 0);
        Object.DestroyImmediate(tex);
        Check("Desert v" + v + ": the story's props are placed (" + n + ", " + kinds + " kinds), every whole footprint on open floor (" + onC + " cells on a wall, the talus or a ruin; " +
              offCtx + " off their context), " + FootGap + " texels clear of each other (" + close + ") with no keep-outs overlapping (" + overlap + ") " + bad,
              n >= want && kinds == want && onC == 0 && offCtx == 0 && close == 0 && overlap == 0 && bad.Length == 0);
    }
    [System.Serializable] class Sheet { public Cell[] sprites; public int sheetW, sheetH; [System.Serializable] public class Cell { public string n; public float x, y, w, h; } }

    // No three of a layout's placed set pieces (its props and its launch sites) stand in a near-straight line within one view (user,
    // 2026-12-01: "in canyon and runs all 4 props are next to each other in a line doesnt make sense" -- Desert v2's first placing
    // stacked all five props down one column of the west bench): every triangle of three whose longest side is under SpreadSpan texels
    // (well inside one screen) is SpreadHeight texels high or more, measured across the loop's wrap. And v2's people each stand in
    // their story's zone (user, 2026-12-01: "get rid of the balloons, the mines can be on the right side, the houses can be on the
    // cliff and the black door where it is is fine"): the nomads' camp and caravan by the Weeping Wall's spring, the company's mine
    // (the dig) on the east floor at the east cliff's foot just north of the crawler hangar's door, its housing (the station) up on
    // the east rim, and no balloons (story.md).
    public const float SpreadSpan = 700f, SpreadHeight = 40f;
    public static float SpreadWorst(Vector2[] pts, float tileH, float span, out int worst)
    {
        float min = float.MaxValue; worst = -1;
        int n = pts.Length;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                for (int k = j + 1; k < n; k++)
                    for (int sj = -1; sj <= 1; sj++)
                        for (int sk = -1; sk <= 1; sk++)
                        {
                            Vector2 a = pts[i], b = pts[j] + new Vector2(0f, sj * tileH), c = pts[k] + new Vector2(0f, sk * tileH);
                            float l = Mathf.Max(Vector2.Distance(a, b), Mathf.Max(Vector2.Distance(b, c), Vector2.Distance(a, c)));
                            if (l > span || l <= 0f) continue;
                            float h = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / l;
                            if (h < min) { min = h; worst = i * 10000 + j * 100 + k; }
                        }
        return min;
    }
    static void DesertSpread(int v)
    {
        string dir = Res + "Desert/Backdrop3/v" + v + "/";
        var data = JsonUtility.FromJson<DesertAliveTuning.Data>(File.ReadAllText(dir + "alive.json"));
        var pts = new List<Vector2>(); var names = new List<string>();
        if (data.props != null) foreach (var q in data.props) { pts.Add(new Vector2(q.x, q.y)); names.Add(q.kind); }
        if (data.sites != null) foreach (var q in data.sites) { pts.Add(new Vector2(q.x, q.y)); names.Add(q.kind); }
        int w;
        float h = SpreadWorst(pts.ToArray(), DesertAliveTuning.TileH, SpreadSpan, out w);
        string tri = w < 0 ? "none within " + SpreadSpan : names[w / 10000] + " / " + names[w / 100 % 100] + " / " + names[w % 100];
        Check("Desert v" + v + ": no three of its " + pts.Count + " placed props and sites in a near-straight line within one view (the flattest triangle " +
              (w < 0 ? "-" : h.ToString("F0")) + " texels high, " + tri + "; >= " + SpreadHeight + ")", w < 0 || h >= SpreadHeight);
        if (v != 2) return;
        Vector2 spring = new Vector2(-1e4f, -1e4f), hangar = new Vector2(-1e4f, -1e4f);
        foreach (var q in data.spots) if (q.loop == "mirage_glint") spring = new Vector2(q.x, q.y);
        foreach (var q in data.sites) if (q.kind == "crawlerhangar") hangar = new Vector2(q.x, q.y);
        int inZone = 0, balloons = 0; string bad = "";
        foreach (var q in data.props)
        {
            var p = new Vector2(q.x, q.y);
            bool ok = q.kind == "camp" || q.kind == "caravan" ? Vector2.Distance(p, spring) <= 200f :                 // by the spring
                      q.kind == "dig" ? p.x > 500f && p.y < hangar.y && Vector2.Distance(p, hangar) <= 220f :          // the east cliff foot, north of the door
                      q.kind == "station" ? p.x >= 740f && MaskAt(dir, p) == 'B' : false;                                // up on the east rim's ledge
            if (q.kind == "balloon") balloons++;
            if (ok) inZone++; else bad += q.kind + "@" + q.x + "," + q.y + " ";
        }
        Check("Desert v2: each of its " + data.props.Length + " props stands in its story's zone (nomads by the spring, the mine at the east cliff foot, the " +
              "housing on the east rim), no balloons (" + balloons + "), the hangar's black door where it was: " + inZone + " " + bad,
              data.props.Length == 4 && inZone == 4 && balloons == 0 && System.Array.IndexOf(DesertPropsTuning.StoryKinds(2), DesertPropsTuning.Balloon) < 0 &&
              Vector2.Distance(hangar, new Vector2(538f, 2800f)) < .5f);
    }
    static char MaskAt(string dir, Vector2 p)
    {
        var m = File.ReadAllLines(dir + "mask.txt");
        int r = Mathf.FloorToInt(p.y / 14f), c = Mathf.FloorToInt(p.x / 14f);
        return r >= 0 && r < m.Length && c >= 0 && c < m[r].Length ? m[r][c] : 'C';
    }

    static void DesertLive()
    {
        int worms = 0, offSand = 0, wormOnProp = 0, props = 0, notStory = 0, offPlot = 0, sites = 0, painted = 0, runs = 0;
        int spots = 0, spotsShown = 0, birdsShown = 0, ridersShown = 0, wanderers = 0, spotsNoArt = 0;
        string bad = "";
        float first = DesertTuning.WormFirst, gmin = DesertTuning.WormGapMin, gmax = DesertTuning.WormGapMax;
        DesertTuning.WormFirst = 2f; DesertTuning.WormGapMin = .5f; DesertTuning.WormGapMax = 1f;     // worms often, so the sand is tried hard
        var story = DesertPropsTuning.StoryKinds(2);
        try
        {
            for (int run = 0; run < 8; run++)
            {
                DesertDirector.SeedOverride = 500 + run * 7;
                var wb = Fresh("Desert", 2, 1.5f);
                var d = wb.Current != null ? wb.Current.Director as DesertDirector : null;
                if (d == null) continue;
                runs++;
                var pl = d.Planner;
                float hw = d.ViewHalfWidth;
                spots = d.Alive.spots.Length;
                spotsNoArt += d.AliveSpotsWithoutArt;
                for (float t = 0f; t < 90f; t += Dt)         // (90 s at speed 1.5: a little over one whole loop, so every plot passes)
                {
                    wb.Step(Dt);
                    if (((int)(t / Dt)) % 15 != 0) continue;
                    foreach (var w in d.Worms.items)
                    {
                        if (!w.active || w.tier == DesertDirector.WormFading) continue;
                        worms++;
                        if (!On(pl, w, GroundClass.Water)) { offSand++; if (bad.Length < 200) bad += "worm@" + pl.ClassAt(w.x, w.gy) + " "; }
                        float rx, ry;
                        bool erupting = w.tier == DesertDirector.WormEmerge || w.tier == DesertDirector.WormArc || w.tier == DesertDirector.WormDive;
                        DesertDirector.WormFoot(w.kind, erupting, out rx, out ry);
                        if (d.TouchesProp(w.x, w.gy, rx, ry)) { wormOnProp++; if (bad.Length < 200) bad += "worm@prop "; }
                        foreach (var q in d.Sites.items)
                            if (q.active && DesertDirector.Overlaps(q, w.x, w.gy, rx, ry, 0f)) { wormOnProp++; if (bad.Length < 200) bad += "worm@site "; }
                    }
                    foreach (var p in d.Props.items)
                    {
                        if (!p.active) continue;
                        props++;
                        if (System.Array.IndexOf(story, p.kind) < 0) { notStory++; if (bad.Length < 200) bad += DesertPropsTuning.Kinds[p.kind].name + " "; }
                        if (!DesertPropsTuning.OnContext(pl, p.kind, p.x, p.gy, hw)) { offPlot++; if (bad.Length < 200) bad += DesertPropsTuning.Kinds[p.kind].name + "@plot "; }
                    }
                    foreach (var p in d.Mountains.items) if (p.active) { props++; notStory++; }
                    // the alive pass (DesertAlive.cs): the pinned loops, the circling vultures, the camps' smoke and the dig's dust
                    if (d.AliveSpots != null) foreach (var q in d.AliveSpots.items) if (q.active && q.sr.sprite != null) spotsShown++;
                    if (d.AliveBirds != null) foreach (var q in d.AliveBirds.items) if (q.active && q.sr.sprite != null) birdsShown++;
                    if (d.AliveRiders != null) foreach (var q in d.AliveRiders.items) if (q.active && q.sr.sprite != null) ridersShown++;
                    foreach (var q in d.Wanderers.items) if (q.active) wanderers++;
                    foreach (var p in d.Sites.items)
                    {
                        if (!p.active || p.sr.sprite == null) continue;
                        sites++;
                        var rule = DesertTuning.Rule(p.sr.sprite.name, 2);
                        if (pl.Match(p.x, p.gy, GroundPlanner.HalfX(rule, p.size), GroundPlanner.HalfY(rule, p.size), GroundClass.Canopy) > 0f) { painted++; if (bad.Length < 200) bad += p.sr.sprite.name + "@art "; }
                    }
                }
                Object.DestroyImmediate(wb.gameObject);
            }
        }
        finally
        {
            DesertTuning.WormFirst = first; DesertTuning.WormGapMin = gmin; DesertTuning.WormGapMax = gmax;
            DesertDirector.SeedOverride = 0;
        }
        Check("Desert v2: over " + runs + " seeded runs every worm swims the gorge's sand (" + worms + " samples, " + offSand + " off it) and never meets a prop or a launch site (" + wormOnProp + ") " + bad,
              runs == 8 && worms > 0 && offSand == 0 && wormOnProp == 0);
        Check("Desert v2: only the story's people (camps, caravans, the company's dig, station and balloon) stand on the story's plots (" + props + " samples, " + notStory + " not in the story, " +
              offPlot + " off a plot), and every launch site on the gorge floor, none on anything painted (" + sites + " samples, " + painted + " on art)",
              props > 0 && notStory == 0 && offPlot == 0 && sites > 0 && painted == 0);
        Check("Desert v2: the gorge is alive -- its pinned loops (" + spots + " in alive.json, " + spotsShown + " samples shown, " + spotsNoArt + " without art), circling vultures (" +
              birdsShown + "), the camps' smoke and the dig's dust (" + ridersShown + ") and the wandering dust devils / glints / gusts (" + wanderers + ")",
              spots >= 6 && spotsShown > 0 && spotsNoArt == 0 && birdsShown > 0 && ridersShown > 0 && wanderers > 0);
    }
}
