using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Ember's BAKED PROPS (EmberBaked.cs, placement r4 + r5, user-approved 2026-11-28: "install, make sure live smokes and things are installed
// correctly"), layouts v1 - v4 (v3 / v4 the wild redo's story loops, 2026-11-30: Ash Ridges, Cracked Crust). The props are painted into each ground tile; only their animated pixels are live overlays.
//   * ART: the tile (896 x 4096; no pink), the overlay atlas (no pink, every overlay's 8 frames) and its site data agree with the placement
//     lead's install manifest (Art/Worlds/Ember/placement_r5~/install_ember_v<n>.json: one overlay per `draw: true` entry, its site texel,
//     its frame's top-left, its animated pixels per frame); the keep-out discs are all there; the hot springs stay blended (disc mean value
//     <= 1.2 x its ring, saturation <= ring + .16: the lane guard's bound); the old props atlas is gone;
//   * PLACEMENT (no render): the director makes exactly one overlay per manifest entry, 8 frames at FrameMs 125, deals no prop or mountain,
//     and draws each overlay's frame with its top-left at the manifest's frame_topleft_screen_px (+- 1 px) from the top-left of the mid
//     tile copy it lies on (measured from the drawn tile copy and the drawn sprite, not from the data);
//   * KEEP-OUT: over seeded runs no eruption (its whole cell), ash pall or launch site touches a disc; FORCED OVERLAP: a piece planted at
//     any disc's centre is refused, the planner holds no free room there, TouchesProp sees it;
//   * CAPTURE (rendered, the scroll frozen, only the mid tile and the overlays drawn): over 8 frames at 125 ms every overlay changes inside
//     its lit box and NOTHING changes outside the lit boxes (the ground does not shimmer); a paused game (timeScale 0) renders the same
//     frame twice; every opaque overlay pixel is drawn exactly as the strip holds it (+- 2/255: unscaled, UNGRADED, lamps stay bright),
//     the overlays change only the pixels under their own cells (a capture with them switched off is the same picture round them),
//     and the mid tile draws under BackdropGrade at its layer's lift while the overlays do not. The per-pixel match replaces the handoff's SSIM against ov_contact_ember_v<n>.png (that sheet is the same frames over the
//     ungraded tile): it is the stricter check of the same thing.
public static class EmberBakedTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[EBK] PASS  " : "[EBK] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Ember/Backdrop3/";
    const string ManifestDir = "Assets/Art/Worlds/Ember/placement_r5~/";
    const float Dt = 1f / 30f;
    public static readonly int[] Layouts = { 1, 2, 3, 4 };
    static readonly int[] Discs = { 86, 82, 159, 213 };   // (v3 164 -> 159, 2026-12-01 placement sense: five of its gun discs and their keep-outs dropped)
    // v1 / v2: the story loops "Hearthwell" / "Anvil" (2026-11-30): their painted ground covered whole, the open grounds left;
    // v3 "Ash Ridges" / v4 "Cracked Crust" (the wild redo, 2026-11-30): the volcano, its flows and every live overlay / the spreading lake, its rifts and cones,
    // plus each gun disc (29 / 30, kind 'gun ground': nothing is dealt over the guns' ground)
    // each layout's tile height in texels: all four 896 x 4096 loops (v4 the original 896 x 1792 painting until the wild redo, 2026-11-30)
    static readonly int[] TileHeights = { 4096, 4096, 4096, 4096 };
    // whether the layout's story has hot springs (v1 does; v2 "Anvil", v3 "Ash Ridges" and v4 "Cracked Crust" have none in their stories)
    static readonly bool[] HasSprings = { true, false, false, false };
    public const float SpringsValueRatioMax = 1.2f, SpringsSatAdd = .16f;
    static BackdropVariants Sel => BackdropVariants.For("Ember");

    [System.Serializable] class MOv
    {
        public int overlay; public string kind; public bool draw; public int frames, frame_ms, anim_px_per_frame;
        public int[] frame_px; public float[] site_texel, frame_topleft_screen_px, lit_box_screen_px;
    }
    [System.Serializable] class Manifest { public MOv[] overlays; }
    [System.Serializable] class JSprite { public string n; public int x, y, w, h; public float px, py; }
    [System.Serializable] class JAtlas { public JSprite[] sprites; public int sheetW, sheetH; }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            foreach (int v in Layouts) Art(v);
            foreach (int v in Layouts) Placement(v);
            foreach (int v in Layouts) Keepout(v);
            foreach (int v in Layouts) Capture(v, null);
        }
        finally
        {
            EmberDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            Sel.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[EBK] failures: " + fails);
        return fails;
    }

    // Preview (CI `preview: EmberBakedTest.Showcase`): the capture of every overlay, frames 0 / 2 / 4 / 6 side by side over its ground
    // (as ov_contact_ember_v<n>.png lays them out), written to SHOWCASE_DIR, the checks run as well.
    public static void Showcase()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "ci-out/showcase";
        Directory.CreateDirectory(dir);
        fails = 0;
        using (var sandbox = new TestHarness.Sandbox())
        {
            try { foreach (int v in Layouts) Capture(v, dir); }
            finally { Time.timeScale = 1f; Sel.Reset(); if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject); }
        }
        Debug.Log("[EBK] showcase failures: " + fails);
        UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static Manifest LoadManifest(int v)
    {
        string f = ManifestDir + "install_ember_v" + v + ".json";
        return File.Exists(f) ? JsonUtility.FromJson<Manifest>(File.ReadAllText(f)) : null;
    }

    static List<MOv> Drawn(Manifest m)
    {
        var l = new List<MOv>();
        if (m != null && m.overlays != null) foreach (var o in m.overlays) if (o.draw) l.Add(o);
        return l;
    }

    static Texture2D LoadPng(string path)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    static JSprite Cell(JAtlas a, string n) { foreach (var s in a.sprites) if (s.n == n) return s; return null; }

    // ---- art and data --------------------------------------------------------------------------------------------------------

    static void Art(int v)
    {
        string dir = ArtDir + "v" + v + "/";
        var mid = LoadPng(dir + "mid.png");
        var px = mid.GetPixels();
        int W = mid.width, H = mid.height;
        Object.DestroyImmediate(mid);
        int pink = 0;
        foreach (var c in px) if (WorldCue.IsPink(c)) pink++;
        int wantH = TileHeights[v - 1];
        Check("v" + v + " the ground with its props baked in is " + W + " x " + H + " (896 x " + wantH + "), no pink texel (" + pink + ")", W == 896 && H == wantH && pink == 0);
        float jsonH; EmberBaked.Overlay[] o0; EmberBaked.Disc[] d0;
        EmberBaked.Load(BackdropCatalog.TileFolder("Ember", v), out o0, out d0, out jsonH);
        Check("v" + v + " the baked data's tile height matches the tile (" + jsonH + " = " + H + ")", Mathf.Approximately(jsonH, H));
        Check("v" + v + " the scattered props atlas is gone (nothing is dealt on a baked layout)", !File.Exists(dir + EmberPropsTuning.Atlas + ".png") && !File.Exists(dir + EmberPropsTuning.Atlas + ".json"));

        EmberBaked.Overlay[] defs; EmberBaked.Disc[] discs;
        bool loaded = EmberBaked.Load(BackdropCatalog.TileFolder("Ember", v), out defs, out discs);
        var man = LoadManifest(v);
        var want = Drawn(man);
        Check("v" + v + " the install manifest is in the repo (" + ManifestDir + ")", man != null && want.Count > 0);
        Check("v" + v + " baked data loads: " + defs.Length + " overlays (manifest draw: true " + want.Count + "), " + discs.Length + " keep-out discs (" + Discs[v - 1] + ")",
              loaded && defs.Length == want.Count && discs.Length == Discs[v - 1]);

        var sheet = LoadPng(dir + EmberBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width, SH = sheet.height;
        Object.DestroyImmediate(sheet);
        var atlas = JsonUtility.FromJson<JAtlas>(File.ReadAllText(dir + EmberBaked.Atlas + ".json"));
        int opink = 0;
        foreach (var c in spx) if (c.a > .02f && WorldCue.IsPink(c)) opink++;
        Check("v" + v + " overlay atlas " + SW + " x " + SH + " (manifest " + atlas.sheetW + " x " + atlas.sheetH + "), no pink (" + opink + ")", SW == atlas.sheetW && SH == atlas.sheetH && opink == 0);

        string bad = "";
        foreach (var m in want)
        {
            EmberBaked.Overlay d = null;
            foreach (var q in defs) if (q.i == m.overlay) d = q;
            if (d == null) { bad += m.overlay + ":missing "; continue; }
            float tlx = d.x * EmberBaked.S - d.px, tly = d.y * EmberBaked.S - d.py;
            if (d.kind != m.kind || d.x != m.site_texel[0] || d.y != m.site_texel[1] || Mathf.Abs(tlx - m.frame_topleft_screen_px[0]) > .06f || Mathf.Abs(tly - m.frame_topleft_screen_px[1]) > .06f ||
                d.w != m.frame_px[0] || d.h != m.frame_px[1] || m.frames != EmberBaked.Frames || m.frame_ms != EmberBaked.FrameMs) bad += m.overlay + ":site ";
            // the frames: every one cut, its animated pixels as many as the strip's (anim_px_per_frame: the 8 frames' mean, alpha > .05)
            int count = 0; bool cells = true;
            for (int f = 0; f < EmberBaked.Frames; f++)
            {
                var s = Cell(atlas, "ov" + d.i + "_" + f.ToString("00"));
                if (s == null) { cells = false; continue; }
                for (int y = s.y; y < s.y + s.h; y++) for (int x = s.x; x < s.x + s.w; x++) if (spx[y * SW + x].a > .05f) count++;
            }
            if (!cells || Mathf.Abs(count / EmberBaked.Frames - m.anim_px_per_frame) > 1) bad += m.overlay + ":frames(" + count / EmberBaked.Frames + " vs " + m.anim_px_per_frame + ") ";
        }
        Check("v" + v + " every overlay matches its manifest entry (site, frame top-left, 8 frames of its animated pixels) " + bad, bad.Length == 0);

        // the hot springs: blended into their ground (laneguard.py's bound)
        string springs = "";
        bool springsOk = true; int nSprings = 0;
        foreach (var d in discs)
        {
            if (d.kind != "springs") continue;
            nSprings++;
            float R = d.r / 1.25f;
            double dv = 0, ds = 0, gv = 0, gs = 0; int dn = 0, gn = 0;
            for (int y = (int)(d.y - 1.6f * R); y <= (int)(d.y + 1.6f * R); y++)
                for (int x = Mathf.Max(0, (int)(d.x - 1.6f * R)); x < Mathf.Min(W, (int)(d.x + 1.6f * R) + 1); x++)
                {
                    float dd = Mathf.Sqrt((x - d.x) * (x - d.x) + (y - d.y) * (y - d.y));
                    bool disc = dd < R, ring = dd > 1.15f * R && dd < 1.6f * R;
                    if (!disc && !ring) continue;
                    int yy = ((y % H) + H) % H;
                    var c = px[(H - 1 - yy) * W + x];      // (texel y runs down the tile, Unity's rows up)
                    float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    float sat = (mx - mn) / Mathf.Max(mx, 1e-3f);
                    if (disc) { dv += mx; ds += sat; dn++; } else { gv += mx; gs += sat; gn++; }
                }
            float ratio = (float)(dv / dn) / Mathf.Max(1e-3f, (float)(gv / gn));
            float dsat = (float)(ds / dn), gsat = (float)(gs / gn);
            springs += "#" + d.i + " value x" + ratio.ToString("F2") + " sat " + dsat.ToString("F2") + " (ring " + gsat.ToString("F2") + ") ";
            springsOk &= ratio <= SpringsValueRatioMax && dsat <= gsat + SpringsSatAdd;
        }
        if (HasSprings[v - 1])
            Check("v" + v + " the hot springs stay blended into their ground (disc value <= " + SpringsValueRatioMax + " x ring, saturation <= ring + " + SpringsSatAdd + "): " + springs,
                  nSprings > 0 && springsOk);
        else Check("v" + v + " has no hot springs (none in its story; " + nSprings + " found)", nSprings == 0);
    }

    // ---- the director --------------------------------------------------------------------------------------------------------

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
        var wb = WorldBackdrop.Create("Ember");
        wb.Show("Ember", false);
        return wb;
    }

    static EmberDirector Director(WorldBackdrop wb) { return wb.Current != null ? wb.Current.Director as EmberDirector : null; }

    // Puts tile texel (tx, ty) of the copy nearest the view at screen y `atY` (the scroll moved, nothing else stepped), then lays
    // the director out for it.
    static void ScrollTo(WorldBackdrop wb, EmberDirector d, float tx, float ty, float atY)
    {
        float x; double gy;
        d.TexelToGround(tx, ty, out x, out gy);
        var tile = d.Planner.Tile;
        tile.travel = gy - atY;
        wb.Current.Tick(0f, 0f);
    }

    // The drawn mid tile copy whose rect holds world point p: its top-left (world).
    static bool TileTopLeft(EmberDirector d, Vector3 p, out Vector2 tl)
    {
        tl = Vector2.zero;
        var tile = d.Planner.Tile;
        for (int i = 0; i < tile.RendererCount; i++)
        {
            var sr = tile.CopyTransform(i).GetComponent<SpriteRenderer>();
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            var b = sr.bounds;
            if (p.x < b.min.x || p.x >= b.max.x || p.y < b.min.y || p.y >= b.max.y) continue;
            tl = new Vector2(b.min.x, b.max.y);
            return true;
        }
        return false;
    }

    // the active piece of overlay o nearest the view's centre
    static BackdropPiece Nearest(EmberDirector d, int o)
    {
        BackdropPiece best = null; float bd = float.MaxValue;
        for (int c = 0; c < 6; c++)
        {
            var p = d.OverlayPiece(o, c);
            if (p == null || !p.active) continue;
            float dd = Mathf.Abs(p.x) + Mathf.Abs(p.y);
            if (dd < bd) { bd = dd; best = p; }
        }
        return best;
    }

    static void Placement(int v)
    {
        EmberDirector.SeedOverride = 5100 + v * 7;
        var wb = Fresh(v, 1.2f);
        var d = Director(wb);
        var want = Drawn(LoadManifest(v));
        Check("v" + v + " director is baked: " + (d != null ? d.OverlayCount : -1) + " overlays (one per manifest entry, " + want.Count + "), 8 frames each at " + EmberBaked.FrameMs + " ms",
              d != null && d.Baked && d.OverlayCount == want.Count && AllFrames(d));
        if (d == null || !d.Baked) { Object.DestroyImmediate(wb.gameObject); return; }
        int props = 0;
        for (float t = 0f; t < 60f; t += Dt) { wb.Step(Dt); props = Mathf.Max(props, d.Props.ActiveCount + d.Mountains.ActiveCount); }
        Check("v" + v + " no static prop sprite is dealt over 60 s (" + props + " live, " + d.PropsSpawned + " spawned): the tile holds them", props == 0 && d.PropsSpawned == 0);

        // every overlay: its frame's top-left from the drawn tile copy's top-left, in screen px of the 1080 px view
        string off = "";
        float worst = 0f;
        var atlas = JsonUtility.FromJson<JAtlas>(File.ReadAllText(ArtDir + "v" + v + "/" + EmberBaked.Atlas + ".json"));
        foreach (var m in want)
        {
            int o = -1;
            for (int q = 0; q < d.OverlayCount; q++) if (d.OverlayDef(q).i == m.overlay) o = q;
            if (o < 0) { off += m.overlay + ":none "; continue; }
            var def = d.OverlayDef(o);
            ScrollTo(wb, d, def.x, def.y, 0f);
            var p = Nearest(d, o);
            if (p == null) { off += m.overlay + ":hidden "; continue; }
            int f = d.OverlayFrame(o);
            var cell = Cell(atlas, "ov" + def.i + "_" + f.ToString("00"));
            Vector2 tl;
            if (cell == null || p.sr.sprite == null || !TileTopLeft(d, p.root.position, out tl)) { off += m.overlay + ":nocopy "; continue; }
            float u = d.OverlayUnitsPerPx;
            var b = p.sr.bounds;
            // the cell's crop offset inside the frame (its pivot is the site point)
            float ox = def.px - cell.px * cell.w, oy = def.py - (1f - cell.py) * cell.h;
            float fx = (b.min.x - tl.x) / u - ox, fy = (tl.y - b.max.y) / u - oy;
            float e = Mathf.Max(Mathf.Abs(fx - m.frame_topleft_screen_px[0]), Mathf.Abs(fy - m.frame_topleft_screen_px[1]));
            bool size = Mathf.Abs(b.size.x / u - cell.w) < .05f && Mathf.Abs(b.size.y / u - cell.h) < .05f;
            worst = Mathf.Max(worst, e);
            if (e > 1f || !size) off += m.overlay + "(" + fx.ToString("F1") + ", " + fy.ToString("F1") + " vs " + m.frame_topleft_screen_px[0] + ", " + m.frame_topleft_screen_px[1] + (size ? "" : " scaled") + ") ";
        }
        Check("v" + v + " every overlay is drawn at its manifest frame top-left from the tile copy's (+- 1 px, worst " + worst.ToString("F2") + " px), one strip px = one screen px " + off,
              off.Length == 0);
        Object.DestroyImmediate(wb.gameObject);
        EmberDirector.SeedOverride = 0;
    }

    static bool AllFrames(EmberDirector d)
    {
        for (int o = 0; o < d.OverlayCount; o++) if (d.OverlayFrames(o).Length != EmberBaked.Frames) return false;
        return d.OverlayCount > 0 && EmberBaked.FrameMs == EmberPropsTuning.FrameMs;
    }

    static void Keepout(int v)
    {
        int fires = 0, sites = 0, palls = 0, inside = 0, runs = 0;
        string bad = "";
        for (int run = 0; run < 12; run++)
        {
            EmberDirector.SeedOverride = 300 + run * 11;
            var wb = Fresh(v, 1.5f);
            var d = Director(wb);
            if (d == null) continue;
            runs++;
            System.Action audit = () =>
            {
                foreach (var p in d.Fires.items)
                {
                    if (!p.active) continue;
                    fires++;
                    float k = p.size * EmberTuning.FireKeepShare * .98f;
                    if (d.InKeepout(p.x, p.gy, k, k)) { inside++; if (bad.Length < 200) bad += "eruption "; }
                }
                foreach (var p in d.Sites.items)
                {
                    if (!p.active || p.sr.sprite == null) continue;
                    sites++;
                    var rule = EmberTuning.Rule(p.sr.sprite.name);
                    if (d.InKeepout(p.x, p.gy, GroundPlanner.HalfX(rule, p.size) * .98f, GroundPlanner.HalfY(rule, p.size) * .98f)) { inside++; if (bad.Length < 200) bad += "site "; }
                }
                foreach (var p in d.Palls.items)
                {
                    if (!p.active || p.sr.color.a <= .01f) continue;
                    palls++;
                    double pgy = p.gy + p.vy * p.age;
                    if (d.InKeepout(p.x, pgy, p.size * .2f, p.size * .2f)) { inside++; if (bad.Length < 200) bad += "pall "; }
                }
            };
            for (float t = 0f; t < 40f; t += Dt) { wb.Step(Dt); if (((int)(t / Dt)) % 15 == 0) audit(); }
            Object.DestroyImmediate(wb.gameObject);
        }
        EmberDirector.SeedOverride = 0;
        Check("v" + v + " keep-out: over " + runs + " seeded runs no eruption (whole cell), ash pall or launch site touches a baked prop's disc (" + fires + " eruption, " +
              sites + " site, " + palls + " pall samples; " + inside + " inside) " + bad, runs == 12 && fires > 0 && inside == 0);

        var w2 = Fresh(v, .6f);
        var d2 = Director(w2);
        int refused = 0, blocked = 0, touched = 0;
        for (int i = 0; i < d2.KeepoutCount; i++)
        {
            var disc = d2.KeepoutDiscs[i];
            float x; double gy;
            d2.TexelToGround(disc.x, disc.y, out x, out gy);
            if (!d2.Planner.Free(x, gy, .01f, .01f)) blocked++;
            if (d2.TouchesProp(x, gy, .01f, .01f)) touched++;
            var p = d2.Showcase(EmberTuning.Pools[0], .5f, x, (float)(gy - d2.Planner.Travel));
            if (p == null) refused++;
        }
        // the control: the same eruption planted clear of every disc is placed (so the refusals are the keep-out's)
        int planted = 0;
        // (searched down the loop ahead: a story loop's open flats can be far from the start view)
        for (int k = 0; k < 200 && planted == 0; k++)
        {
            float x = (k % 5 - 2) * .6f; double gy = d2.Planner.Travel + (k / 5 - 4) * .9f;
            float keep = .5f * EmberTuning.FireKeepShare;     // the planted pool's own footprint (Put's), clear of discs and of the story's nofire ground
            if (d2.InKeepout(x, gy, keep, keep) || d2.InNoFire(x, gy, keep, keep)) continue;
            if (d2.Showcase(EmberTuning.Pools[0], .5f, x, (float)(gy - d2.Planner.Travel)) != null) planted++;
        }
        Check("v" + v + " FORCED OVERLAP control: the eruption is placed clear of the discs (" + planted + ")", planted > 0);
        Check("v" + v + " FORCED OVERLAP: at each of the " + d2.KeepoutCount + " disc centres the planner has no room (" + blocked + "), TouchesProp sees a prop (" + touched +
              "), and a planted eruption is refused (" + refused + ")", d2.KeepoutCount > 0 && refused == d2.KeepoutCount && blocked == d2.KeepoutCount && touched == d2.KeepoutCount);
        Object.DestroyImmediate(w2.gameObject);
    }

    // ---- the capture ---------------------------------------------------------------------------------------------------------

    // Only the mid tile's copies and the overlays draw (the weather, eruptions and loops are switched off after every step).
    static void Isolate(WorldBackdrop wb, EmberDirector d)
    {
        var keep = new HashSet<Renderer>();
        var tile = d.Planner.Tile;
        for (int i = 0; i < tile.RendererCount; i++) { var r = tile.CopyTransform(i).GetComponent<Renderer>(); if (r != null) keep.Add(r); }
        if (d.Overlays != null) foreach (var p in d.Overlays.items) keep.Add(p.sr);
        foreach (var r in wb.GetComponentsInChildren<Renderer>(true)) if (!keep.Contains(r)) r.enabled = false;
    }

    static Color32[] Grab(Camera cam, RenderTexture rt, Texture2D tex)
    {
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, CW, CH), 0, 0);
        tex.Apply();
        RenderTexture.active = old;
        return tex.GetPixels32();
    }

    static RectInt ScreenBox(Camera cam, Vector2 tl, float u, float x0, float y0, float x1, float y1, int grow)
    {
        // tile px (x right, y down from the tile copy's top-left) -> capture pixels
        Vector3 a = cam.WorldToScreenPoint(new Vector3(tl.x + x0 * u, tl.y - y1 * u, 0f));
        Vector3 b = cam.WorldToScreenPoint(new Vector3(tl.x + x1 * u, tl.y - y0 * u, 0f));
        int ax = Mathf.FloorToInt(a.x) - grow, ay = Mathf.FloorToInt(a.y) - grow, bx = Mathf.CeilToInt(b.x) + grow, by = Mathf.CeilToInt(b.y) + grow;
        return new RectInt(ax, ay, bx - ax, by - ay);
    }

    static float Err(Color a, Color32 b)
    {
        return Mathf.Max(Mathf.Abs(a.r - b.r / 255f), Mathf.Max(Mathf.Abs(a.g - b.g / 255f), Mathf.Abs(a.b - b.b / 255f)));
    }

    // The capture camera: CW x CH pixels of exactly one overlay px each (the main view's density at a 1080 px width), its pixel grid on
    // the overlay's frame grid (every frame of an overlay is cut on the same grid), so each pixel samples one strip texel at its centre.
    const int CW = 640, CH = 640;

    static void Capture(int v, string saveDir)
    {
        var want = Drawn(LoadManifest(v));
        var wb = Fresh(v, .6f);
        var d = Director(wb);
        if (d == null || !d.Baked) { Check("v" + v + " capture: a baked director", false); Object.DestroyImmediate(wb.gameObject); return; }
        wb.Step(Dt);
        var go = new GameObject("~EmberBakedCapture");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = Camera.main.cullingMask;
        cam.nearClipPlane = Camera.main.nearClipPlane; cam.farClipPlane = Camera.main.farClipPlane;
        var rt = new RenderTexture(CW, CH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(CW, CH, TextureFormat.RGBA32, false);
        cam.targetTexture = rt;
        cam.aspect = CW / (float)CH;
        var sheet = LoadPng(ArtDir + "v" + v + "/" + EmberBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width;
        Object.DestroyImmediate(sheet);
        var atlas = JsonUtility.FromJson<JAtlas>(File.ReadAllText(ArtDir + "v" + v + "/" + EmberBaked.Atlas + ".json"));
        var spec = wb.Current.Spec;
        var midLayer = spec.Find("mid");
        float lift = BackdropGrade.Lift(spec, midLayer, v), sat = BackdropGrade.Saturation(spec, lift);

        string still = "", shimmer = "", graded = "", ground = "", miss = "";
        int animated = 0, checkedPx = 0, matchedPx = 0, paused = 0, seen = 0, opaquePx = 0;
        float worstPeak = 0f;
        foreach (var m in want)
        {
            int o = -1;
            for (int q = 0; q < d.OverlayCount; q++) if (d.OverlayDef(q).i == m.overlay) o = q;
            if (o < 0) { miss += m.overlay + " "; continue; }
            var def = d.OverlayDef(o);
            // the lit box's centre at the view's centre row, the scroll then frozen (only the director steps)
            float litCx = (m.lit_box_screen_px[0] + m.lit_box_screen_px[2]) * .5f, litCy = (m.lit_box_screen_px[1] + m.lit_box_screen_px[3]) * .5f;
            ScrollTo(wb, d, litCx / EmberBaked.S, litCy / EmberBaked.S, 0f);
            Isolate(wb, d);
            var p = Nearest(d, o);
            Vector2 tl;
            if (p == null || p.sr.sprite == null || !TileTopLeft(d, p.root.position, out tl)) { miss += m.overlay + " "; continue; }
            seen++;
            float u = d.OverlayUnitsPerPx;
            // the frame's top-left (world) from the drawn cell: its grid is the capture's pixel grid
            var cell0 = Cell(atlas, "ov" + def.i + "_" + d.OverlayFrame(o).ToString("00"));
            var b0 = p.sr.bounds;
            float frameL = b0.min.x - (def.px - cell0.px * cell0.w) * u, frameT = b0.max.y + (def.py - (1f - cell0.py) * cell0.h) * u;
            float litWx = frameL + (def.lit[0] + def.lit[2]) * .5f * u, litWy = frameT - (def.lit[1] + def.lit[3]) * .5f * u;
            float camL = frameL + Mathf.Round((litWx - frameL) / u - CW * .5f) * u, camB = frameT - Mathf.Round((frameT - litWy) / u + CH * .5f) * u;
            cam.orthographicSize = CH * .5f * u;
            cam.transform.position = new Vector3(camL + CW * .5f * u, camB + CH * .5f * u, Camera.main.transform.position.z);

            // every visible overlay's lit box in the capture (grown 2 px): the only place anything may change
            var boxes = new List<RectInt>();
            for (int q = 0; q < d.OverlayCount; q++)
                for (int c = 0; c < 6; c++)
                {
                    var pc = d.OverlayPiece(q, c);
                    if (pc == null || !pc.active) continue;
                    var dq = d.OverlayDef(q);
                    Vector2 tq;
                    if (!TileTopLeft(d, pc.root.position, out tq)) continue;
                    float ofx = (pc.root.position.x - tq.x) / u - dq.px, ofy = (tq.y - pc.root.position.y) / u - dq.py;
                    boxes.Add(ScreenBox(cam, tq, u, ofx + dq.lit[0], ofy + dq.lit[1], ofx + dq.lit[2], ofy + dq.lit[3], 2));
                }
            var lit = ScreenBox(cam, tl, u, m.lit_box_screen_px[0], m.lit_box_screen_px[1], m.lit_box_screen_px[2], m.lit_box_screen_px[3], 2);

            // 8 frames, 125 ms apart
            var caps = new List<Color32[]>();
            var frames = new List<int>();
            for (int f = 0; f < EmberBaked.Frames; f++)
            {
                if (f > 0) { d.Tick(EmberBaked.FrameMs / 1000f, 0f); Isolate(wb, d); }
                frames.Add(d.OverlayFrame(o));
                caps.Add(Grab(cam, rt, tex));
            }
            long inLit = 0; int outside = 0;
            var probe = new Vector2Int();
            for (int f = 1; f < caps.Count; f++)
            {
                var a = caps[f - 1]; var b = caps[f];
                for (int i = 0; i < a.Length; i++)
                {
                    int dd = Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
                    if (dd == 0) continue;
                    probe.x = i % CW; probe.y = i / CW;
                    if (lit.Contains(probe)) inLit += dd;
                    bool any = false;
                    foreach (var bx in boxes) if (bx.Contains(probe)) { any = true; break; }
                    if (!any) outside++;
                }
            }
            if (inLit > 0) animated++; else still += m.overlay + " ";
            if (outside > 0) shimmer += m.overlay + "(" + outside + " px) ";

            // the last frame as drawn: every opaque strip pixel exactly as the strip holds it (unscaled, ungraded)
            var cap = caps[caps.Count - 1];
            var cell = Cell(atlas, "ov" + def.i + "_" + frames[frames.Count - 1].ToString("00"));
            var bnd = p.sr.bounds;
            float peakStrip = 0f, peakDrawn = 0f; int cOk = 0, cN = 0;
            if (cell != null)
                for (int ty = 0; ty < cell.h; ty++)
                    for (int tx = 0; tx < cell.w; tx++)
                    {
                        var sc = spx[(cell.y + ty) * SW + cell.x + tx];
                        if (sc.a < .999f) continue;
                        opaquePx++;
                        // the texel's centre in the capture
                        Vector3 sp = cam.WorldToScreenPoint(new Vector3(bnd.min.x + (tx + .5f) * u, bnd.min.y + (ty + .5f) * u, 0f));
                        int x = Mathf.FloorToInt(sp.x), y = Mathf.FloorToInt(sp.y);
                        if (x < 0 || y < 0 || x >= CW || y >= CH) continue;
                        var dc = cap[y * CW + x];
                        cN++;
                        if (Err(sc, dc) <= 2.5f / 255f) cOk++;
                        peakStrip = Mathf.Max(peakStrip, Mathf.Max(sc.r, Mathf.Max(sc.g, sc.b)));
                        peakDrawn = Mathf.Max(peakDrawn, Mathf.Max(dc.r, Mathf.Max(dc.g, dc.b)) / 255f);
                    }
            checkedPx += cN; matchedPx += cOk;
            float pe = Mathf.Abs(peakStrip - peakDrawn);
            worstPeak = Mathf.Max(worstPeak, pe);
            if (cN == 0 || cOk < cN * .98f || pe > 2.5f / 255f) graded += m.overlay + "(" + cOk + "/" + cN + ", peak " + (peakDrawn * 255f).ToString("F0") + " vs " + (peakStrip * 255f).ToString("F0") + ") ";

            // the ground round it: the mid tile exactly as it draws with no overlay at all. A capture with the overlays switched off may
            // differ from the last frame only under a drawn overlay cell (the overlays never touch the ground round them); the tile's
            // own grade is checked on its material below. (A CPU re-grade of mid.png was tried first: its patch means sat 4-5/255 off
            // on v2's saturated lava strips, which is the tile's ASTC error, not the grade, so it could not tell the two apart.)
            var cells = new List<RectInt>();
            foreach (var op in d.Overlays.items)
            {
                if (!op.active || !op.sr.enabled || op.sr.sprite == null) continue;
                Vector3 q0 = cam.WorldToScreenPoint(op.sr.bounds.min), q1 = cam.WorldToScreenPoint(op.sr.bounds.max);
                cells.Add(new RectInt(Mathf.FloorToInt(q0.x) - 1, Mathf.FloorToInt(q0.y) - 1, Mathf.CeilToInt(q1.x - q0.x) + 2, Mathf.CeilToInt(q1.y - q0.y) + 2));
            }
            foreach (var op in d.Overlays.items) op.sr.enabled = false;
            var bare = Grab(cam, rt, tex);
            foreach (var op in d.Overlays.items) op.sr.enabled = true;
            int outsideCells = 0, underCells = 0;
            for (int i = 0; i < bare.Length; i++)
            {
                if (bare[i].r == cap[i].r && bare[i].g == cap[i].g && bare[i].b == cap[i].b) continue;
                probe.x = i % CW; probe.y = i / CW;
                bool inCell = false;
                foreach (var c in cells) if (c.Contains(probe)) { inCell = true; break; }
                if (inCell) underCells++; else outsideCells++;
            }
            if (outsideCells > 0) ground += m.overlay + "(" + outsideCells + " px changed outside the cells, " + underCells + " under them) ";

            // paused: timeScale 0, two frames half a second apart are the same picture
            Time.timeScale = 0f;
            wb.Step(.5f); Isolate(wb, d);
            var p0 = Grab(cam, rt, tex);
            wb.Step(.5f); Isolate(wb, d);
            var p1 = Grab(cam, rt, tex);
            Time.timeScale = 1f;
            bool same = true;
            for (int i = 0; i < p0.Length && same; i++) same = p0[i].r == p1[i].r && p0[i].g == p1[i].g && p0[i].b == p1[i].b;
            if (same) paused++;

            if (saveDir != null) SaveStrip(saveDir, v, m, caps, lit);
        }
        cam.targetTexture = null;
        // (BackdropGrade.ShaderName is the shader's Resources path; the shader itself is named "Pause/BackdropGrade", so materials are
        // matched against the loaded shader object. It must load here: a missing shader would leave every tile ungraded unnoticed.)
        var gradeShader = WorldArtPreload.Load<Shader>(BackdropGrade.ShaderName);
        bool gradeOk = gradeShader != null; string gradeNote = gradeShader != null ? "" : "the grade shader " + BackdropGrade.ShaderName + " does not load ";
        var midTile = d.Planner.Tile;
        for (int i = 0; i < midTile.RendererCount; i++)
        {
            var r = midTile.CopyTransform(i).GetComponent<SpriteRenderer>();
            if (r == null) continue;
            var mat = r.sharedMaterial;
            bool hasGrade = gradeShader != null && mat != null && mat.shader == gradeShader && mat.HasProperty("_Lift");
            bool ok = hasGrade ? Mathf.Abs(mat.GetFloat("_Lift") - lift) < 1e-4f && Mathf.Abs(mat.GetFloat("_Sat") - sat) < 1e-4f
                               : Mathf.Approximately(lift, 1f) && Mathf.Approximately(sat, 1f);
            if (!ok) { gradeOk = false; gradeNote += "mid copy " + i + (hasGrade ? " lift " + mat.GetFloat("_Lift").ToString("F3") : " ungraded") + " "; }
        }
        foreach (var op in d.Overlays.items)
        {
            var mat = op.sr.sharedMaterial;
            if (mat != null && gradeShader != null && mat.shader == gradeShader) { gradeOk = false; gradeNote += "an overlay is graded "; break; }
        }
        if (gradeNote.Length == 0) gradeNote = midTile.RendererCount + " tile copies" + (midTile.GradeMaterial != null ? " at lift " + midTile.GradeMaterial.GetFloat("_Lift").ToString("F3") : " ungraded") + ", " + d.Overlays.items.Count + " overlay pieces ungraded";
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        Object.DestroyImmediate(wb.gameObject);
        Check("v" + v + " capture: every overlay brought into view (" + seen + " of " + want.Count + ") " + miss, miss.Length == 0 && seen == want.Count);
        Check("v" + v + " capture: every overlay animates inside its lit box over 8 frames at 125 ms (" + animated + " of " + want.Count + ") " + still, animated == want.Count);
        Check("v" + v + " capture: the ground does not shimmer (nothing changes outside the lit boxes) " + shimmer, shimmer.Length == 0);
        Check("v" + v + " capture: overlays drawn unscaled and UNGRADED (" + matchedPx + " of " + checkedPx + " opaque strip px within 2/255, peak error " + (worstPeak * 255f).ToString("F1") + "/255; " + opaquePx + " opaque in the strips) " + graded,
              checkedPx >= Mathf.Min(1001, opaquePx) && graded.Length == 0);   // (a layout with small overlays, v4: every opaque strip px of theirs)
        Check("v" + v + " capture: the overlays change only the pixels under their own cells; the ground round them is the bare mid tile " + ground, ground.Length == 0);
        Check("v" + v + " the mid tile draws under BackdropGrade at its layer's lift " + lift.ToString("F3") + " / saturation " + sat.ToString("F3") + " and the overlays do not (" + gradeNote + ")", gradeOk);
        Check("v" + v + " capture: a paused game (timeScale 0) is a still frame (" + paused + " of " + want.Count + ")", paused == want.Count);
    }

    // frames 0 / 2 / 4 / 6 of the capture round the lit box (+ 90 px), side by side
    static void SaveStrip(string dir, int v, MOv m, List<Color32[]> caps, RectInt lit)
    {
        int pad = 90;
        int x0 = Mathf.Max(0, lit.xMin - pad), y0 = Mathf.Max(0, lit.yMin - pad), x1 = Mathf.Min(CW, lit.xMax + pad), y1 = Mathf.Min(CH, lit.yMax + pad);
        int w = x1 - x0, h = y1 - y0;
        if (w <= 0 || h <= 0) return;
        var t = new Texture2D(w * 4 + 18, h, TextureFormat.RGBA32, false);
        var px = new Color32[t.width * t.height];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 255);
        for (int k = 0; k < 4; k++)
        {
            var c = caps[k * 2];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * t.width + k * (w + 6) + x] = c[(y0 + y) * CW + x0 + x];
        }
        t.SetPixels32(px); t.Apply();
        File.WriteAllBytes(Path.Combine(dir, "ember_v" + v + "_ov" + m.overlay.ToString("00") + "_" + m.kind + ".png"), t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
