using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tide's BAKED PROPS (TideBaked.cs, placement r3, user-approved 2026-11-28), every layout whose ground set carries Backdrop3/v<n>/overlays.json
// (today v1 - v4; v2 - v4 on provisional grounds: a re-bake re-runs Art/Worlds/Tide/placement_r3~/pack_overlays.py and this test reads
// everything from the data). The props are painted into each ground tile; only their animated pixels are live overlays.
//   * ART: the tile (its size is the json's tileW x tileH, the period; no pink), its class grid covering it in square cells, the overlay
//     atlas (no pink, every overlay's 8 frames) and its site data agree with the placement lead's install manifest (placement_r3~/
//     install_tide_v<n>.json: one overlay per `draw: true` entry, its site texel, its frame's top-left, its frame time = its kind's
//     (TidePropsTuning, = props.json frameMs; a natural overlay of a WILD set -- TideTuning.IsWild: v1, v4 -- whose kind is no props
//     kind, the json's own = the manifest's), its animated pixels per frame); the keep-out discs are keepout_tide_v<n>.json's;
//   * PLACEMENT (no render): the director makes exactly one overlay per manifest entry, 8 frames each, deals no static prop (only the
//     marine life) over 60 s, and draws each overlay's frame with its top-left at the manifest's frame_topleft_screen_px (+- 1 px) from
//     the top-left of the mid tile copy it lies on (measured from the drawn tile copy and the drawn sprite, not from the data);
//   * KEEP-OUT: over seeded runs no piece, pipe, fire, launch site (its whole footprint), ocean crest or smoke pall touches a disc; and
//     (the extra Tide check) over 60 s of each layout no live whale or manta SPRITE (its drawn bounds) is inside any disc. (Kelp was
//     dropped by the user: there is no kelp creature; TidePropsTest checks the table has none.) FORCED OVERLAP: at every disc's centre
//     the planner holds no room, TouchesProp sees a prop, a planted rig, crest and whale are refused; the control rig clear of the
//     discs is placed;
//   * CAPTURE (rendered, the scroll frozen, only the mid tile and the overlays drawn, a dedicated camera whose pixel grid is the
//     overlay's strip grid): over 8 frames at the overlay's frame time every overlay changes inside its lit box and NOTHING changes
//     outside the lit boxes (the ground does not shimmer); every opaque strip pixel of all 8 frames is drawn exactly as the strip holds
//     it (+- 2/255: unscaled, UNGRADED, lamps stay bright; the peak too), the overlays change only the pixels under their own cells (a capture
//     with them switched off is the same picture round them) and the mid tile draws under BackdropGrade at its lift while the overlays
//     do not; a paused game (timeScale 0) renders the same frame
//     twice. The per-pixel strip match replaces the handoff's SSIM against ov_contact_tide_v<n>.png (that sheet is the same frames over
//     the ungraded tile): it is the stricter check of the same thing.
public static class TideBakedTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[TBK] PASS  " : "[TBK] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Tide/Backdrop3/";
    const string ManifestDir = "Assets/Art/Worlds/Tide/placement_r3~/";
    const float Dt = 1f / 30f;
    static BackdropVariants Sel => BackdropVariants.For("Tide");

    [System.Serializable] class MOv
    {
        public int overlay; public string kind; public bool draw; public int frames, frame_ms, anim_px_per_frame;
        public int[] frame_px; public float[] site_texel, frame_topleft_screen_px, lit_box_screen_px;
    }
    [System.Serializable] class Manifest { public MOv[] overlays; public float S; }
    [System.Serializable] class KDisc { public int i; public string kind; public float x, y, r; }
    [System.Serializable] class KManifest { public KDisc[] keepouts; }
    [System.Serializable] class JSprite { public string n; public int x, y, w, h; public float px, py; }
    [System.Serializable] class JAtlas { public JSprite[] sprites; public int sheetW, sheetH; }

    // the baked layouts: those whose ground set carries the data (a layout is baked iff its overlays.json exists)
    public static List<int> Layouts()
    {
        var l = new List<int>();
        for (int v = 1; v <= BackdropVariants.MaxVariants; v++) if (File.Exists(ArtDir + "v" + v + "/" + TideBaked.Atlas + ".json")) l.Add(v);
        return l;
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            var layouts = Layouts();
            string missing = "";
            for (int v = 1; v <= BackdropVariants.MaxVariants; v++)
                if (File.Exists(ManifestDir + "install_tide_v" + v + ".json") != layouts.Contains(v)) missing += "v" + v + " ";
            Check("every layout with an install manifest is baked, and no other (" + layouts.Count + " baked) " + missing, layouts.Count > 0 && missing.Length == 0);
            foreach (int v in layouts) Art(v);
            foreach (int v in layouts) Placement(v);
            foreach (int v in layouts) Keepout(v);
            foreach (int v in layouts) Creatures(v);
            foreach (int v in layouts) Capture(v, null);
        }
        finally
        {
            TideDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            Sel.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[TBK] failures: " + fails);
        return fails;
    }

    // Preview (CI `preview: TideBakedTest.Showcase`): the capture of every overlay, frames 0 / 2 / 4 / 6 side by side over its ground
    // (as ov_contact_tide_v<n>.png lays them out), written to SHOWCASE_DIR, the capture checks run as well.
    public static void Showcase()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "ci-out/showcase";
        Directory.CreateDirectory(dir);
        fails = 0;
        using (var sandbox = new TestHarness.Sandbox())
        {
            try { foreach (int v in Layouts()) Capture(v, dir); }
            finally { Time.timeScale = 1f; Sel.Reset(); if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject); }
        }
        Debug.Log("[TBK] showcase failures: " + fails);
        UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static Manifest LoadManifest(int v)
    {
        string f = ManifestDir + "install_tide_v" + v + ".json";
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

    static JAtlas Sheet(int v) { return JsonUtility.FromJson<JAtlas>(File.ReadAllText(ArtDir + "v" + v + "/" + TideBaked.Atlas + ".json")); }

    // ---- art and data --------------------------------------------------------------------------------------------------------

    static void Art(int v)
    {
        string dir = ArtDir + "v" + v + "/";
        TideBaked.Data data;
        bool loaded = TideBaked.Load(BackdropCatalog.TileFolder("Tide", v), out data);
        Check("v" + v + " baked data loads (overlays.json: tile size, overlays, keep-outs)", loaded);
        if (!loaded) return;
        var mid = LoadPng(dir + "mid.png");
        var px = mid.GetPixels();
        int W = mid.width, H = mid.height;
        Object.DestroyImmediate(mid);
        int pink = 0;
        foreach (var c in px) if (WorldCue.IsPink(c)) pink++;
        Check("v" + v + " the ground with its props baked in is " + W + " x " + H + " = the data's tile (" + data.tileW + " x " + data.tileH + ": the repeat period), no pink texel (" + pink + ")",
              W == (int)data.tileW && H == (int)data.tileH && pink == 0);
        var mask = GroundMask.Load("Tide", v);
        Check("v" + v + " its class grid covers the tile in square cells (" + (mask != null ? mask.Cols + " x " + mask.Rows : "-") + ")",
              mask != null && Mathf.Abs(H / (W / (float)mask.Cols) - mask.Rows) < 1f);
        Check("v" + v + " S = 1080 x TileZoom / tile width (" + TideBaked.S(data.tileW).ToString("F5") + ")", Mathf.Abs(TideBaked.S(data.tileW) - 1080f * TideTuning.TileZoom / W) < 1e-5f);

        var man = LoadManifest(v);
        var want = Drawn(man);
        var keep = File.Exists(ManifestDir + "keepout_tide_v" + v + ".json") ? JsonUtility.FromJson<KManifest>(File.ReadAllText(ManifestDir + "keepout_tide_v" + v + ".json")) : null;
        Check("v" + v + " the install and keep-out manifests are in the repo (" + ManifestDir + ")", man != null && man.overlays != null && keep != null && keep.keepouts != null);
        if (man == null || keep == null || keep.keepouts == null) return;
        Check("v" + v + " the manifest's S is the tile's (" + man.S.ToString("F5") + ")", Mathf.Abs(man.S - TideBaked.S(data.tileW)) < 1e-4f);
        string discBad = "";
        if (keep.keepouts.Length != data.keepouts.Length) discBad = "count ";
        else
            for (int i = 0; i < keep.keepouts.Length; i++)
            {
                var a = keep.keepouts[i]; var b = data.keepouts[i];
                if (a.i != b.i || a.kind != b.kind || Mathf.Abs(a.x - b.x) > .01f || Mathf.Abs(a.y - b.y) > .01f || Mathf.Abs(a.r - b.r) > .01f) discBad += a.i + " ";
            }
        Check("v" + v + " baked data: " + data.overlays.Length + " overlays (manifest draw: true " + want.Count + "), " + data.keepouts.Length + " keep-out discs (keepout_tide_v" + v + ".json " +
              keep.keepouts.Length + ") " + discBad, data.overlays.Length == want.Count && discBad.Length == 0);

        if (want.Count == 0)
        {
            Check("v" + v + " nothing animates (the manifest draws nothing): no overlay sheet", !File.Exists(dir + TideBaked.Atlas + ".png"));
            return;
        }
        var sheet = LoadPng(dir + TideBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width, SH = sheet.height;
        Object.DestroyImmediate(sheet);
        var atlas = Sheet(v);
        int opink = 0;
        foreach (var c in spx) if (c.a > .02f && WorldCue.IsPink(c)) opink++;
        Check("v" + v + " overlay atlas " + SW + " x " + SH + " (data " + atlas.sheetW + " x " + atlas.sheetH + "), no pink (" + opink + ")", SW == atlas.sheetW && SH == atlas.sheetH && opink == 0);

        float S = TideBaked.S(data.tileW);
        string bad = "";
        foreach (var m in want)
        {
            TideBaked.Overlay d = null;
            foreach (var q in data.overlays) if (q.i == m.overlay) d = q;
            if (d == null) { bad += m.overlay + ":missing "; continue; }
            float tlx = d.x * S - d.px, tly = d.y * S - d.py;
            int ms = TideBaked.FrameMs(d);
            int k = TidePropsTuning.IndexOf(m.kind);
            if (d.kind != m.kind || d.x != m.site_texel[0] || d.y != m.site_texel[1] || Mathf.Abs(tlx - m.frame_topleft_screen_px[0]) > .06f || Mathf.Abs(tly - m.frame_topleft_screen_px[1]) > .06f ||
                d.w != m.frame_px[0] || d.h != m.frame_px[1] || m.frames != TideBaked.Frames) bad += m.overlay + ":site ";
            // (a kind of the props table runs at the table's frame time; a natural overlay of a wild set -- breakers, gannets, seals, the
            // plankton glow: no kind of the table -- at the json's own, which must be the manifest's)
            if (ms != m.frame_ms || d.ms != ms || (k >= 0 && ms != TidePropsTuning.Kinds[k].ms)) bad += m.overlay + ":ms(" + ms + " vs " + m.frame_ms + ") ";
            int count = 0; bool cells = true;
            for (int f = 0; f < TideBaked.Frames; f++)
            {
                var s = Cell(atlas, "ov" + d.i + "_" + f.ToString("00"));
                if (s == null) { cells = false; continue; }
                if (s.w <= 2 && s.h <= 2) continue;        // (the shared empty cell)
                for (int y = s.y; y < s.y + s.h; y++) for (int x = s.x; x < s.x + s.w; x++) if (spx[y * SW + x].a > .05f) count++;
            }
            if (!cells || Mathf.Abs(count / TideBaked.Frames - m.anim_px_per_frame) > 1) bad += m.overlay + ":frames(" + count / TideBaked.Frames + " vs " + m.anim_px_per_frame + ") ";
        }
        Check("v" + v + " every overlay matches its manifest entry (site, frame top-left, its kind's frame time, 8 frames of its animated pixels) " + bad, bad.Length == 0);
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
        var wb = WorldBackdrop.Create("Tide");
        wb.Show("Tide", false);
        return wb;
    }

    static TideDirector Director(WorldBackdrop wb) { return wb.Current != null ? wb.Current.Director as TideDirector : null; }

    // Puts tile texel (tx, ty) of the copy nearest the view at screen y `atY` (the scroll moved, nothing else stepped), then lays
    // the director out for it.
    static void ScrollTo(WorldBackdrop wb, TideDirector d, float tx, float ty, float atY)
    {
        float x; double gy;
        d.TexelToGround(tx, ty, out x, out gy);
        d.Planner.Tile.travel = gy - atY;
        wb.Current.Tick(0f, 0f);
    }

    // The drawn mid tile copy whose rect holds world point p: its top-left (world).
    static bool TileTopLeft(TideDirector d, Vector3 p, out Vector2 tl)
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
    static BackdropPiece Nearest(TideDirector d, int o)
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

    static int StaticLive(TideDirector d)
    {
        int n = d.Bigs.ActiveCount;
        foreach (var p in d.Props.items) if (p.active && !TidePropsTuning.Marine(p.kind)) n++;
        return n;
    }

    static void Placement(int v)
    {
        TideDirector.SeedOverride = 5100 + v * 7;
        var wb = Fresh(v, 1.2f);
        var d = Director(wb);
        var want = Drawn(LoadManifest(v));
        bool frames = true;
        if (d != null) for (int o = 0; o < d.OverlayCount; o++) frames &= d.OverlayFrames(o).Length == TideBaked.Frames && d.OverlayMs(o) == TideBaked.FrameMs(d.OverlayDef(o));
        Check("v" + v + " director is baked: " + (d != null ? d.OverlayCount : -1) + " overlays (one per manifest entry, " + want.Count + "), 8 frames each at its kind's frame time",
              d != null && d.Baked && d.OverlayCount == want.Count && frames);
        if (d == null || !d.Baked) { Object.DestroyImmediate(wb.gameObject); return; }
        int statics = StaticLive(d);
        for (float t = 0f; t < 60f; t += Dt) { wb.Step(Dt); statics = Mathf.Max(statics, StaticLive(d)); }
        Check("v" + v + " no static prop sprite is dealt over 60 s (" + statics + " live at most): the tile holds them; the marine life stays live", statics == 0);

        string off = "";
        float worst = 0f;
        if (want.Count > 0)
        {
            var atlas = Sheet(v);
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
                // (an empty frame draws the shared 2 x 2 transparent cell: step to the overlay's first drawn frame)
                for (int k = 0; k < TideBaked.Frames && cell != null && cell.w <= 2 && cell.h <= 2; k++)
                {
                    d.Tick(d.OverlayMs(o) / 1000f, 0f);
                    f = d.OverlayFrame(o);
                    cell = Cell(atlas, "ov" + def.i + "_" + f.ToString("00"));
                }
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
        }
        Object.DestroyImmediate(wb.gameObject);
        TideDirector.SeedOverride = 0;
    }

    static void Keepout(int v)
    {
        int pieces = 0, crests = 0, palls = 0, inside = 0, runs = 0;
        string bad = "";
        bool openSea = TideTuning.OpenSea[v];
        for (int run = 0; run < 12; run++)
        {
            TideDirector.SeedOverride = 300 + run * 11;
            var wb = Fresh(v, 1.5f);
            var d = Director(wb);
            if (d == null) continue;
            runs++;
            System.Action audit = () =>
            {
                foreach (var pool in new[] { d.Pipes, d.Fires, d.Ground, d.Sites })
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.sr.sprite == null) continue;
                        pieces++;
                        var rule = TideTuning.Rule(p.sr.sprite.name, openSea);
                        if (d.InKeepout(p.x, p.gy, GroundPlanner.HalfX(rule, p.size) * .98f, GroundPlanner.HalfY(rule, p.size) * .98f)) { inside++; if (bad.Length < 200) bad += p.sr.sprite.name + " "; }
                    }
                foreach (var p in d.Crests.items)
                {
                    if (!p.active) continue;
                    crests++;
                    float k = p.size * TideTuning.CrestKeep * .98f;
                    if (d.InKeepout(p.x, p.gy, k, k * .8f)) { inside++; if (bad.Length < 200) bad += "crest "; }
                }
                foreach (var p in d.Palls.items)
                {
                    if (!p.active || p.sr.color.a <= .01f) continue;
                    palls++;
                    double pgy = p.gy + p.vy * p.age;
                    float k = p.size * TideTuning.PallKeep * .98f;
                    if (d.InKeepout(p.x, pgy, k, k)) { inside++; if (bad.Length < 200) bad += "pall "; }
                }
            };
            for (float t = 0f; t < 40f; t += Dt) { wb.Step(Dt); if (((int)(t / Dt)) % 15 == 0) audit(); }
            Object.DestroyImmediate(wb.gameObject);
        }
        TideDirector.SeedOverride = 0;
        Check("v" + v + " keep-out: over " + runs + " seeded runs no piece, pipe, fire, launch site, crest or smoke pall touches a baked prop's disc (" + pieces + " piece, " +
              crests + " crest, " + palls + " pall samples; " + inside + " inside) " + bad, runs == 12 && pieces > 0 && inside == 0);

        var w2 = Fresh(v, .6f);
        var d2 = Director(w2);
        int refused = 0, blocked = 0, touched = 0, crestNo = 0, whaleNo = 0;
        for (int i = 0; i < d2.KeepoutCount; i++)
        {
            var disc = d2.KeepoutDiscs[i];
            float x; double gy;
            d2.TexelToGround(disc.x, disc.y, out x, out gy);
            if (!d2.Planner.Free(x, gy, .01f, .01f)) blocked++;
            if (d2.TouchesProp(x, gy, .01f, .01f)) touched++;
            if (!d2.TryCrestAt(x, gy)) crestNo++;
            if (d2.PlantProp(TidePropsTuning.Whales, x, gy) == null) whaleNo++;
            var p = d2.Showcase("oilrig_00", .5f, x, (float)(gy - d2.Planner.Travel));
            if (p == null) refused++;
        }
        // the control: the same rig planted clear of every disc is placed (so the refusals are the keep-out's)
        int planted = 0;
        for (int k = 0; k < 60 && planted == 0; k++)
        {
            float x = (k % 5 - 2) * .6f; double gy = d2.Planner.Travel + (k / 5 - 6) * .9f;
            if (d2.InKeepout(x, gy, .6f, .6f)) continue;
            if (d2.Showcase("oilrig_00", .5f, x, (float)(gy - d2.Planner.Travel)) != null) planted++;
        }
        Check("v" + v + " FORCED OVERLAP control: the rig is placed clear of the discs (" + planted + ")", planted > 0);
        Check("v" + v + " FORCED OVERLAP: at each of the " + d2.KeepoutCount + " disc centres the planner has no room (" + blocked + "), TouchesProp sees a prop (" + touched +
              "), and a planted rig (" + refused + "), crest (" + crestNo + ") and whale (" + whaleNo + ") are refused",
              d2.KeepoutCount > 0 && refused == d2.KeepoutCount && blocked == d2.KeepoutCount && touched == d2.KeepoutCount && crestNo == d2.KeepoutCount && whaleNo == d2.KeepoutCount);
        Object.DestroyImmediate(w2.gameObject);
    }

    // The extra Tide check: over 60 s of each layout no live whale or manta sprite (its drawn bounds) is inside any keep-out disc.
    static void Creatures(int v)
    {
        int seen = 0, samples = 0, inside = 0, runs = 0;
        string bad = "";
        for (int run = 0; run < 3; run++)
        {
            TideDirector.SeedOverride = 900 + v * 31 + run * 7;
            var wb = Fresh(v, 6f);
            var d = Director(wb);
            if (d == null) continue;
            runs++;
            var known = new HashSet<BackdropPiece>();
            var root = wb.Current.Root.position;
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                known.RemoveWhere(q => !q.active);
                foreach (var p in d.Props.items)
                {
                    if (!p.active || !TidePropsTuning.Marine(p.kind) || p.sr.sprite == null || !p.sr.enabled) continue;
                    if (known.Add(p)) seen++;
                    samples++;
                    var b = p.sr.bounds;
                    float cx = b.center.x - root.x;
                    double cgy = b.center.y - root.y + d.Planner.Travel;
                    if (d.InKeepout(cx, cgy, b.extents.x, b.extents.y)) { inside++; if (bad.Length < 200) bad += TidePropsTuning.Kinds[p.kind].name + "@" + cx.ToString("F2") + "," + cgy.ToString("F1") + " "; }
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        TideDirector.SeedOverride = 0;
        Check("v" + v + " over " + runs + " x 60 s no live whale or manta sprite is inside a keep-out disc (" + seen + " creatures, " + samples + " samples, " + inside + " inside) " + bad,
              runs == 3 && seen > 0 && inside == 0);
    }

    // ---- the capture ---------------------------------------------------------------------------------------------------------

    // Only the mid tile's copies and the overlays draw (the weather, pieces, creatures and loops are switched off after every step).
    static void Isolate(WorldBackdrop wb, TideDirector d)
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
        if (want.Count == 0)
        {
            Check("v" + v + " capture: nothing animates on this layout (no overlay drawn, " + d.OverlayCount + ")", d.OverlayCount == 0 && d.Overlays == null);
            Object.DestroyImmediate(wb.gameObject);
            return;
        }
        wb.Step(Dt);
        var go = new GameObject("~TideBakedCapture");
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
        var sheet = LoadPng(ArtDir + "v" + v + "/" + TideBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width;
        Object.DestroyImmediate(sheet);
        var atlas = Sheet(v);
        var spec = wb.Current.Spec;
        var midLayer = spec.Find("mid");
        float lift = BackdropGrade.Lift(spec, midLayer, v), sat = BackdropGrade.Saturation(spec, lift);
        float S = d.BakedS;

        string still = "", shimmer = "", graded = "", ground = "", miss = "";
        int animated = 0, checkedPx = 0, matchedPx = 0, paused = 0, seen = 0;
        float worstPeak = 0f;
        foreach (var m in want)
        {
            int o = -1;
            for (int q = 0; q < d.OverlayCount; q++) if (d.OverlayDef(q).i == m.overlay) o = q;
            if (o < 0) { miss += m.overlay + " "; continue; }
            var def = d.OverlayDef(o);
            float ms = d.OverlayMs(o) / 1000f;
            // the lit box's centre at the view's centre row, the scroll then frozen (only the director steps)
            float litCx = (m.lit_box_screen_px[0] + m.lit_box_screen_px[2]) * .5f, litCy = (m.lit_box_screen_px[1] + m.lit_box_screen_px[3]) * .5f;
            ScrollTo(wb, d, litCx / S, litCy / S, 0f);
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
            // the lit box from the frame's own top-left (the copy it is drawn on may be the tile copy above, v4's freighter)
            var lit = ScreenBox(cam, new Vector2(frameL, frameT), u, def.lit[0], def.lit[1], def.lit[2], def.lit[3], 2);

            // every visible overlay's lit box in the capture (grown 2 px): the only place anything may change
            var boxes = new List<RectInt>();
            for (int q = 0; q < d.OverlayCount; q++)
                for (int c = 0; c < 6; c++)
                {
                    var pc = d.OverlayPiece(q, c);
                    if (pc == null || !pc.active) continue;
                    var dq = d.OverlayDef(q);
                    // the frame's top-left of this copy: its root is the site point
                    Vector2 fq = new Vector2(pc.root.position.x - dq.px * u, pc.root.position.y + dq.py * u);
                    boxes.Add(ScreenBox(cam, fq, u, dq.lit[0], dq.lit[1], dq.lit[2], dq.lit[3], 2));
                }

            // 8 frames, one frame time apart; every frame's opaque strip pixels checked as drawn
            var caps = new List<Color32[]>();
            var frames = new List<int>();
            float peakStrip = 0f, peakDrawn = 0f; int cOk = 0, cN = 0, expect = 0;
            for (int f = 0; f < TideBaked.Frames; f++)
            {
                if (f > 0) { d.Tick(ms, 0f); Isolate(wb, d); }
                int fr = d.OverlayFrame(o);
                frames.Add(fr);
                var cap = Grab(cam, rt, tex);
                caps.Add(cap);
                var cell = Cell(atlas, "ov" + def.i + "_" + fr.ToString("00"));
                if (cell == null || (cell.w <= 2 && cell.h <= 2)) continue;
                var bnd = p.sr.bounds;
                for (int ty = 0; ty < cell.h; ty++)
                    for (int tx = 0; tx < cell.w; tx++)
                    {
                        var sc = spx[(cell.y + ty) * SW + cell.x + tx];
                        if (sc.a < .999f) continue;
                        expect++;
                        Vector3 sp = cam.WorldToScreenPoint(new Vector3(bnd.min.x + (tx + .5f) * u, bnd.min.y + (ty + .5f) * u, 0f));
                        int x = Mathf.FloorToInt(sp.x), y = Mathf.FloorToInt(sp.y);
                        if (x < 0 || y < 0 || x >= CW || y >= CH) continue;
                        var dc = cap[y * CW + x];
                        cN++;
                        if (Err(sc, dc) <= 2.5f / 255f) cOk++;
                        peakStrip = Mathf.Max(peakStrip, Mathf.Max(sc.r, Mathf.Max(sc.g, sc.b)));
                        peakDrawn = Mathf.Max(peakDrawn, Mathf.Max(dc.r, Mathf.Max(dc.g, dc.b)) / 255f);
                    }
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

            checkedPx += cN; matchedPx += cOk;
            float pe = Mathf.Abs(peakStrip - peakDrawn);
            worstPeak = Mathf.Max(worstPeak, pe);
            if (cN == 0 || cN < expect || cOk < cN * .98f || pe > 2.5f / 255f) graded += m.overlay + "(" + cOk + "/" + cN + " of " + expect + ", peak " + (peakDrawn * 255f).ToString("F0") + " vs " + (peakStrip * 255f).ToString("F0") + ") ";

            // the ground round it: the mid tile exactly as it draws with no overlay at all. A capture with the overlays switched off may
            // differ from the last frame only under a drawn overlay cell (the overlays never touch the ground round them); the tile's
            // own grade is checked on its material below. (A CPU re-grade of mid.png was tried first: its 16 px patch means sat 4-21/255
            // off. Tide's foam and shore edges run to value 1.0 under a strong darkening curve (lift .55 - .7), and a half-texel bilinear
            // offset alone moves such a patch mean by up to 19-22/255 offline, so that reference measured sampling, not the grade.)
            var last = caps[caps.Count - 1];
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
                if (bare[i].r == last[i].r && bare[i].g == last[i].g && bare[i].b == last[i].b) continue;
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
        Check("v" + v + " capture: every overlay animates inside its lit box over 8 frames at its frame time (" + animated + " of " + want.Count + ") " + still, animated == want.Count);
        Check("v" + v + " capture: the ground does not shimmer (nothing changes outside the lit boxes) " + shimmer, shimmer.Length == 0);
        Check("v" + v + " capture: overlays drawn unscaled and UNGRADED (" + matchedPx + " of " + checkedPx + " opaque strip px of the 8 frames within 2/255, peak error " + (worstPeak * 255f).ToString("F1") + "/255) " + graded,
              checkedPx > 0 && graded.Length == 0);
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
        File.WriteAllBytes(Path.Combine(dir, "tide_v" + v + "_ov" + m.overlay.ToString("00") + "_" + m.kind + ".png"), t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
