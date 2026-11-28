using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Storm's BAKED SITES (StormBaked.cs, placement r1, user-approved 2026-11-28: all four layouts, every close-up picked). Six designed
// sites a layout are painted into its ground tile; only the props' animated pixels are live overlays; the vortex and the cell stay live.
//   * ART: the tile (896 x 4096, no pink), the overlay atlas (no pink texel at all) and its site data agree with the placement lead's
//     install manifest (Art/Worlds/Storm/placement_r1~/install_storm_v<n>.json: one overlay per `draw: true` entry, its kind and site
//     texel, its frame's top-left, its frame size, its frame times StormPropsTuning.GroundMs[ground_index], its animated pixels per frame)
//     and keep-out file (keepout_storm_v<n>.json: every disc and every site window);
//   * PLACEMENT (no render): the director is baked, makes one overlay per manifest entry with every packed cell; over 60 s no ground prop
//     of a painted kind is dealt (only the vortex and the cell), and a forced one is refused; each overlay's drawn cells sit where the
//     manifest's frame top-left puts them (+- 1 px), measured from the drawn mid tile copy and the drawn sprite, one strip px = one screen px;
//   * KEEP-OUT: a seeded 200-spawn run (vortex and cell alternately, the view swept down the whole tile) never places one inside a disc or
//     a site window; seeded live runs never deal a vortex, cell, landmark or launch site into one; FORCED: at every disc centre the planner
//     has no room and nothing moving may pass, while a control spot clear of every keep-out has room;
//   * CAPTURE (rendered, the scroll frozen, only the mid tile and the overlays drawn, a camera on the overlay's pixel grid): 8 captures
//     over one GroundMs cycle -- every overlay changes inside its lit box, NOTHING changes outside the lit boxes (the ground does not
//     shimmer); every opaque strip pixel is drawn exactly as the strip holds it (+- 2/255: unscaled and UNGRADED, peak = strip peak) and
//     every translucent one is the strip over the ground capture (+- 3/255); the ground round them is the mid tile as BackdropGrade draws
//     it (patch means +- 4/255, from the texture as imported and sampled bilinearly: the PNG's own texels differ from the imported,
//     compressed and possibly size-capped texture by more than the grade's tolerance); a paused game (timeScale 0) renders the same frame twice. The per-pixel match is the strict form of the
//     handoff's visual reference (r1_1.png's AFTER panels are these frames over this ground).
public static class StormBakedTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SBK] PASS  " : "[SBK] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Storm/Backdrop3/";
    const string ManifestDir = "Assets/Art/Worlds/Storm/placement_r1~/";
    const float Dt = 1f / 30f;
    public static readonly int[] Layouts = { 1, 2, 3, 4 };
    static BackdropVariants Sel => BackdropVariants.For("Storm");

    [System.Serializable] class MOv
    {
        public string site, kind, frame_ms; public int ground_index, frames, anim_px_per_frame; public bool draw;
        public int[] frame_px; public float[] site_texel, frame_topleft_screen_px;
    }
    [System.Serializable] class Manifest { public MOv[] overlays; }
    [System.Serializable] class KDecal { public float x0, y0, w, h; }
    [System.Serializable] class KSite { public string site; public KDecal decal; }
    [System.Serializable] class KeepFile { public KSite[] sites; }
    [System.Serializable] class JSprite { public string n; public int x, y, w, h; }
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
            StormDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            Sel.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[SBK] failures: " + fails);
        return fails;
    }

    // Preview (CI `preview: StormBakedTest.Showcase`): every overlay's capture, 4 of its 8 frames side by side over its ground, written
    // to SHOWCASE_DIR, the capture checks run as well.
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
        Debug.Log("[SBK] showcase failures: " + fails);
        UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static Manifest LoadManifest(int v)
    {
        string f = ManifestDir + "install_storm_v" + v + ".json";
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

    static JAtlas LoadAtlas(int v) { return JsonUtility.FromJson<JAtlas>(File.ReadAllText(ArtDir + "v" + v + "/" + StormBaked.Atlas + ".json")); }
    static JSprite Cell(JAtlas a, string n) { foreach (var s in a.sprites) if (s.n == n) return s; return null; }

    // the overlay whose site and kind are the manifest entry's (the manifest's order is the packer's)
    static int Find(StormBaked.Overlay[] defs, MOv m)
    {
        for (int q = 0; q < defs.Length; q++)
            if (defs[q].kind == m.kind && defs[q].x == m.site_texel[0] && defs[q].y == m.site_texel[1]) return q;
        return -1;
    }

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
        Check("v" + v + " the ground with its six sites baked in is " + W + " x " + H + " (896 x 4096), no pink texel (" + pink + ")", W == 896 && H == 4096 && pink == 0);

        StormBaked.Overlay[] defs; StormBaked.Disc[] discs; StormBaked.Box[] boxes;
        bool loaded = StormBaked.Load(BackdropCatalog.TileFolder("Storm", v), out defs, out discs, out boxes);
        var man = LoadManifest(v);
        var want = Drawn(man);
        string kf = ManifestDir + "keepout_storm_v" + v + ".json";
        var keep = File.Exists(kf) ? JsonUtility.FromJson<KeepFile>(File.ReadAllText(kf)) : null;
        int wantDiscs = 0;
        if (keep != null)
        {
            // (JsonUtility cannot read the discs' [x, y, r] triples: counted from the text, one triple per painted prop)
            string text = File.ReadAllText(kf);
            int at = 0;
            while ((at = text.IndexOf("\"discs\"", at, System.StringComparison.Ordinal)) >= 0)
            {
                int open = text.IndexOf('[', at), close = open;
                int depth = 0;
                for (int i = open; i < text.Length; i++) { if (text[i] == '[') depth++; else if (text[i] == ']') { depth--; if (depth == 0) { close = i; break; } } }
                for (int i = open + 1; i < close; i++) if (text[i] == '[') wantDiscs++;
                at = close;
            }
        }
        Check("v" + v + " the install manifest and keep-out file are in the repo (" + ManifestDir + ")", man != null && want.Count > 0 && keep != null && keep.sites != null);
        Check("v" + v + " baked data loads: " + defs.Length + " overlays (manifest draw: true " + want.Count + "), " + discs.Length + " keep-out discs (" + wantDiscs + "), " +
              boxes.Length + " site windows (" + (keep != null && keep.sites != null ? keep.sites.Length : -1) + ")",
              loaded && defs.Length == want.Count && discs.Length == wantDiscs && keep != null && keep.sites != null && boxes.Length == keep.sites.Length && boxes.Length == 6);
        // every site window as the keep-out file draws it
        string bbad = "";
        if (keep != null && keep.sites != null)
            foreach (var s in keep.sites)
            {
                bool ok = false;
                foreach (var b in boxes) ok |= b.site == s.site && b.x0 == s.decal.x0 && b.y0 == s.decal.y0 && b.w == s.decal.w && b.h == s.decal.h;
                if (!ok) bbad += s.site + " ";
            }
        Check("v" + v + " every site window matches the keep-out file " + bbad, bbad.Length == 0);

        var sheet = LoadPng(dir + StormBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width, SH = sheet.height;
        Object.DestroyImmediate(sheet);
        var atlas = LoadAtlas(v);
        int opink = 0;
        foreach (var c in spx) if (WorldCue.IsPink(c)) opink++;
        Check("v" + v + " overlay atlas " + SW + " x " + SH + " (json " + atlas.sheetW + " x " + atlas.sheetH + "), no pink texel (" + opink + ")", SW == atlas.sheetW && SH == atlas.sheetH && opink == 0);

        string bad = "";
        foreach (var m in want)
        {
            int q = Find(defs, m);
            if (q < 0) { bad += m.site + "/" + m.kind + ":missing "; continue; }
            var d = defs[q];
            float tlx = d.x * StormBaked.S - d.px, tly = d.y * StormBaked.S - d.py;
            int kind = StormBaked.Kind(d.kind);
            if (Mathf.Abs(tlx - m.frame_topleft_screen_px[0]) > .06f || Mathf.Abs(tly - m.frame_topleft_screen_px[1]) > .06f || d.w != m.frame_px[0] || d.h != m.frame_px[1] ||
                m.frames != StormBaked.Frames || kind != m.ground_index || m.frame_ms != "StormPropsTuning.GroundMs[" + kind + "]" || d.site != m.site)
                bad += m.site + "/" + m.kind + ":site ";
            if (d.lit == null || d.lit.Length != 4 || d.lit[0] < 0 || d.lit[1] < 0 || d.lit[2] > d.w || d.lit[3] > d.h || d.lit[0] >= d.lit[2] || d.lit[1] >= d.lit[3]) bad += m.site + "/" + m.kind + ":lit ";
            // the frames: their animated pixels as many as the strip's (anim_px_per_frame: the 8 frames' mean, alpha > .05)
            int count = 0, cells = 0;
            for (int c = 0; c < d.chunks; c++)
                for (int f = 0; f < StormBaked.Frames; f++)
                {
                    var s = Cell(atlas, StormBaked.Cell(d.i, c, f));
                    if (s == null) continue;
                    cells++;
                    for (int y = s.y; y < s.y + s.h; y++) for (int x = s.x; x < s.x + s.w; x++) if (spx[y * SW + x].a > .05f) count++;
                }
            if (cells == 0 || d.chunks < 1 || Mathf.Abs(count / StormBaked.Frames - m.anim_px_per_frame) > 1) bad += m.site + "/" + m.kind + ":frames(" + count / StormBaked.Frames + " vs " + m.anim_px_per_frame + ") ";
        }
        Check("v" + v + " every overlay matches its manifest entry (site, kind, frame top-left, frame size, GroundMs row, 8 frames of its animated pixels) " + bad, bad.Length == 0);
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
        var wb = WorldBackdrop.Create("Storm");
        wb.Show("Storm", false);
        return wb;
    }

    static StormDirector Director(WorldBackdrop wb) { return wb.Current != null ? wb.Current.Director as StormDirector : null; }

    // Puts tile texel (tx, ty) of the copy nearest the view at screen y `atY` (the scroll moved, nothing else stepped), then lays the
    // director out for it.
    static void ScrollTo(WorldBackdrop wb, StormDirector d, float tx, float ty, float atY)
    {
        float x; double gy;
        d.TexelToGround(tx, ty, out x, out gy);
        d.Planner.Tile.travel = gy - atY;
        wb.Current.Tick(0f, 0f);
    }

    // The drawn mid tile copy whose rect holds world point p: its top-left (world).
    static bool TileTopLeft(StormDirector d, Vector3 p, out Vector2 tl)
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

    // the column of overlay o nearest the view's centre (its chunk pieces share its root), -1 none
    static int NearestColumn(StormDirector d, int o)
    {
        int best = -1; float bd = float.MaxValue;
        if (d.OverlayDef(o).chunks <= 0) return -1;
        for (int c = 0; c < StormBaked.Columns; c++)
        {
            var p = d.OverlayPiece(o, 0, c);
            if (p == null || !p.active) continue;
            float dd = Mathf.Abs(p.x) + Mathf.Abs(p.y);
            if (dd < bd) { bd = dd; best = c; }
        }
        return best;
    }

    static void Placement(int v)
    {
        StormDirector.SeedOverride = 5300 + v * 7;
        var wb = Fresh(v, 1.2f);
        var d = Director(wb);
        var want = Drawn(LoadManifest(v));
        var atlas = LoadAtlas(v);
        int missingCells = 0;
        if (d != null && d.Baked)
            for (int o = 0; o < d.OverlayCount; o++)
            {
                var def = d.OverlayDef(o);
                for (int c = 0; c < def.chunks; c++)
                    for (int f = 0; f < StormBaked.Frames; f++)
                        if ((Cell(atlas, StormBaked.Cell(def.i, c, f)) != null) != (d.OverlayCell(o, c, f) != null)) missingCells++;
            }
        Check("v" + v + " director is baked: " + (d != null ? d.OverlayCount : -1) + " overlays (one per manifest entry, " + want.Count + "), every packed cell resolves (" + missingCells + " off), the planner holds the keep-outs",
              d != null && d.Baked && d.OverlayCount == want.Count && missingCells == 0 && d.Planner.KeepOut != null);
        if (d == null || !d.Baked) { if (wb != null) Object.DestroyImmediate(wb.gameObject); return; }

        int painted = 0, live = 0;
        string seen = "";
        for (float t = 0f; t < 60f; t += Dt)
        {
            wb.Step(Dt);
            foreach (var pool in new[] { d.Props, d.Cells })
                foreach (var p in pool.items)
                {
                    if (!p.active) continue;
                    if (StormBaked.Live(p.kind)) live++;
                    else { painted++; if (seen.Length < 120) seen += StormPropsTuning.Ground[p.kind] + " "; }
                }
        }
        int refused = 0, forced = 0;
        double tr = d.Planner.Travel;
        float hh = wb.Current.HalfHeight;
        for (int k = 0; k < StormPropsTuning.Ground.Length; k++)
        {
            if (StormBaked.Live(k)) continue;
            forced++;
            if (!d.SpawnProp(k, tr - hh * .6f, tr + hh * .6f, -1, 400)) refused++;
        }
        Check("v" + v + " no ground prop of a painted kind is dealt over 60 s (" + painted + " frames: " + seen + "; vortex / cell frames " + live + "), and a forced one is refused (" + refused + " of " + forced + ")",
              painted == 0 && refused == forced && forced == 8);

        // every overlay: each drawn cell's top-left from the drawn tile copy's top-left, in screen px of the 1080 px view
        string off = "";
        float worst = 0f;
        int cellsChecked = 0;
        foreach (var m in want)
        {
            StormBaked.Overlay[] defs = new StormBaked.Overlay[d.OverlayCount];
            for (int q = 0; q < defs.Length; q++) defs[q] = d.OverlayDef(q);
            int o = Find(defs, m);
            if (o < 0) { off += m.site + "/" + m.kind + ":none "; continue; }
            var def = d.OverlayDef(o);
            ScrollTo(wb, d, def.x, def.y, 0f);
            int col = NearestColumn(d, o);
            if (col < 0) { off += m.site + "/" + m.kind + ":hidden "; continue; }
            int f = d.OverlayFrame(o);
            float u = d.OverlayUnitsPerPx;
            var root = d.OverlayPiece(o, 0, col).root.position;
            Vector2 tl;
            if (!TileTopLeft(d, root, out tl)) { off += m.site + "/" + m.kind + ":nocopy "; continue; }
            for (int c = 0; c < def.chunks; c++)
            {
                var p = d.OverlayPiece(o, c, col);
                var cell = Cell(atlas, StormBaked.Cell(def.i, c, f));
                if (cell == null) { if (p.sr.sprite != null) off += m.site + "/" + m.kind + "#" + c + ":drawn-empty "; continue; }
                if (p.sr.sprite == null || p.sr.sprite.name != StormBaked.Cell(def.i, c, f)) { off += m.site + "/" + m.kind + "#" + c + ":wrong-cell "; continue; }
                var b = p.sr.bounds;
                int at = c * StormBaked.Frames + f;
                // where the manifest puts this cell: frame top-left + the crop's top-left inside the frame (its centre at piv + (dx, dy))
                float ex = m.frame_topleft_screen_px[0] + def.px + def.dx[at] - cell.w * .5f, ey = m.frame_topleft_screen_px[1] + def.py + def.dy[at] - cell.h * .5f;
                float fx = (b.min.x - tl.x) / u, fy = (tl.y - b.max.y) / u;
                float e = Mathf.Max(Mathf.Abs(fx - ex), Mathf.Abs(fy - ey));
                bool size = Mathf.Abs(b.size.x / u - cell.w) < .05f && Mathf.Abs(b.size.y / u - cell.h) < .05f;
                worst = Mathf.Max(worst, e);
                cellsChecked++;
                if (e > 1f || !size) off += m.site + "/" + m.kind + "#" + c + "(" + fx.ToString("F1") + ", " + fy.ToString("F1") + " vs " + ex.ToString("F1") + ", " + ey.ToString("F1") + (size ? "" : " scaled") + ") ";
            }
            // pinned: no bob, no sway, no parallax of its own (the root rides the tile copy exactly)
            var p0 = d.OverlayPiece(o, 0, col);
            if (p0.body.localRotation != Quaternion.identity || Mathf.Abs(p0.rate - wb.Current.Spec.Rate("ground")) > 1e-6f) off += m.site + "/" + m.kind + ":not-pinned ";
        }
        Check("v" + v + " every overlay cell is drawn at its manifest frame top-left from the tile copy's (+- 1 px, worst " + worst.ToString("F2") + " px, " + cellsChecked + " cells), one strip px = one screen px " + off,
              off.Length == 0 && cellsChecked >= want.Count);

        // riding the scroll: half a screen later the same overlay is the same distance from its tile copy's top-left
        if (d.OverlayCount > 0)
        {
            var def = d.OverlayDef(0);
            ScrollTo(wb, d, def.x, def.y, 0f);
            int col = NearestColumn(d, 0);
            Vector2 a0, a1;
            var r0 = col >= 0 ? d.OverlayPiece(0, 0, col).root.position : Vector3.zero;
            bool ok = TileTopLeft(d, r0, out a0) && col >= 0;
            d.Planner.Tile.travel += hh * .5f;
            wb.Current.Tick(0f, 0f);
            col = NearestColumn(d, 0);
            var r1 = col >= 0 ? d.OverlayPiece(0, 0, col).root.position : Vector3.zero;
            ok &= TileTopLeft(d, r1, out a1) && col >= 0;
            float drift = ((Vector2)r1 - a1 - ((Vector2)r0 - a0)).magnitude / Mathf.Max(1e-6f, d.OverlayUnitsPerPx);
            Check("v" + v + " an overlay rides its tile copy (moved " + ((r0.y - r1.y) / d.OverlayUnitsPerPx).ToString("F0") + " px with the scroll, " + drift.ToString("F2") + " px off its copy)", ok && drift < .5f && r0.y - r1.y > 1f);
        }
        Object.DestroyImmediate(wb.gameObject);
        StormDirector.SeedOverride = 0;
    }

    static void Keepout(int v)
    {
        // a seeded 200-spawn run: the vortex and the cell alternately, dealt in view while the view sweeps the whole tile down
        StormDirector.SeedOverride = 900 + v;
        var wb = Fresh(v, .25f);
        var d = Director(wb);
        if (d == null || !d.Baked) { Check("v" + v + " keep-out: a baked director", false); if (wb != null) Object.DestroyImmediate(wb.gameObject); return; }
        float hh = wb.Current.HalfHeight;
        int placed = 0, inside = 0, near = 0, vort = 0, cell = 0;
        string bad = "";
        for (int i = 0; i < 200; i++)
        {
            d.ClearProps();
            d.HoldProps(1e6f, 1e6f);
            ScrollTo(wb, d, StormBaked.TileW * .5f, (i * 613) % (int)StormBaked.TileH, 0f);
            int k = (i & 1) == 0 ? StormPropsTuning.Vortex : StormPropsTuning.Cell;
            double tr = d.Planner.Travel;
            if (!d.SpawnProp(k, tr - hh * .85f, tr + hh * .85f, -1, 400)) continue;
            foreach (var pool in new[] { d.Props, d.Cells })
                foreach (var p in pool.items)
                {
                    if (!p.active || p.kind != k) continue;
                    placed++;
                    if (k == StormPropsTuning.Vortex) vort++; else cell++;
                    float rx = StormDirector.KeepX(k, p.size) * .98f, ry = rx * .8f;
                    if (d.InKeepout(p.x, p.gy, rx, ry)) { inside++; if (bad.Length < 200) bad += StormPropsTuning.Ground[k] + "@" + i + " "; }
                    if (d.InKeepout(p.x, p.gy, rx * 2.5f + .3f, ry * 2.5f + .3f)) near++;
                }
        }
        Check("v" + v + " a seeded 200-spawn run never places a vortex or a cell inside a keep-out (" + placed + " placed: " + vort + " vortex, " + cell + " cell; " + near +
              " beside a painted site; " + inside + " inside) " + bad, placed >= 60 && vort > 0 && cell > 0 && near > 0 && inside == 0);

        // FORCED: at every disc centre the planner has no room and nothing moving may pass; a control spot clear of every keep-out has room
        d.ClearProps();
        int blocked = 0, barred = 0, free = 0;
        for (int i = 0; i < d.KeepoutCount; i++)
        {
            var disc = d.KeepoutDiscs[i];
            ScrollTo(wb, d, disc.x, disc.y, 0f);
            float x; double gy;
            d.TexelToGround(disc.x, disc.y, out x, out gy);
            float rx = StormDirector.KeepX(StormPropsTuning.Vortex, StormPropsTuning.GroundSize(StormPropsTuning.Vortex));
            if (!d.Planner.Free(x, gy, rx, rx * .8f) && !d.Planner.Free(x, gy, .01f, .01f)) blocked++;
            if (!d.ClearOfPinned(x, d.Planner.Y(gy), .01f, .01f)) barred++;
        }
        for (int k = 0; k < 64 && free == 0; k++)
        {
            float tx = 40f + (k % 8) * 110f, ty = (k / 8) * 512f + 30f;
            float x; double gy;
            ScrollTo(wb, d, tx, ty, 0f);
            d.TexelToGround(tx, ty, out x, out gy);
            if (d.InKeepout(x, gy, .3f, .3f)) continue;
            if (d.Planner.Free(x, gy, .3f, .3f)) free++;
        }
        Check("v" + v + " FORCED OVERLAP: at each of the " + d.KeepoutCount + " disc centres the planner has no room (" + blocked + ") and nothing moving may pass (" + barred +
              "); the control spot clear of every keep-out has room (" + free + ")", d.KeepoutCount > 0 && blocked == d.KeepoutCount && barred == d.KeepoutCount && free > 0);
        Object.DestroyImmediate(wb.gameObject);

        // seeded live runs: no vortex, cell, landmark or launch site is ever dealt into a keep-out
        int samples = 0, hits = 0, runs = 0;
        bad = "";
        for (int run = 0; run < 4; run++)
        {
            StormDirector.SeedOverride = 310 + run * 11 + v;
            var w2 = Fresh(v, 2f);
            var d2 = Director(w2);
            if (d2 == null) continue;
            runs++;
            for (float t = 0f; t < 60f; t += Dt)
            {
                w2.Step(Dt);
                if (((int)(t / Dt)) % 10 != 0) continue;
                foreach (var pool in new[] { d2.Props, d2.Cells })
                    foreach (var p in pool.items)
                    {
                        if (!p.active) continue;
                        samples++;
                        float rx = StormDirector.KeepX(p.kind, p.size) * .98f;
                        if (d2.InKeepout(p.x, p.gy, rx, rx * .8f)) { hits++; if (bad.Length < 200) bad += StormPropsTuning.Ground[p.kind] + " "; }
                    }
                var pinned = new List<BackdropPool>(d2.Landmarks);
                if (!pinned.Contains(d2.Sites)) pinned.Add(d2.Sites);
                foreach (var pool in pinned)
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.sr.sprite == null || p.footprint < 0) continue;
                        samples++;
                        float h = d2.PinnedHalf(p, false) * .98f;
                        if (d2.InKeepout(p.x, p.gy, h, h * .8f)) { hits++; if (bad.Length < 200) bad += p.sr.sprite.name + " "; }
                    }
            }
            Object.DestroyImmediate(w2.gameObject);
        }
        StormDirector.SeedOverride = 0;
        Check("v" + v + " keep-out: over " + runs + " seeded runs no vortex, cell, landmark or launch site stands on a painted site (" + samples + " samples, " + hits + " inside) " + bad,
              runs == 4 && samples > 0 && hits == 0);
    }

    // ---- the capture ---------------------------------------------------------------------------------------------------------

    // Only the mid tile's copies and the overlays draw (the vapour, weather, lightning, props and landmarks are switched off).
    static void Isolate(WorldBackdrop wb, StormDirector d, bool overlays = true)
    {
        var keep = new HashSet<Renderer>();
        var tile = d.Planner.Tile;
        for (int i = 0; i < tile.RendererCount; i++) { var r = tile.CopyTransform(i).GetComponent<Renderer>(); if (r != null) keep.Add(r); }
        foreach (var r in wb.GetComponentsInChildren<Renderer>(true)) if (!keep.Contains(r)) r.enabled = false;
        if (d.Overlays != null) foreach (var p in d.Overlays.items) p.sr.enabled = overlays;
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

    // a world rect -> capture pixels (grown `grow` px)
    static RectInt ScreenRect(Camera cam, float x0, float y0, float x1, float y1, int grow)
    {
        Vector3 a = cam.WorldToScreenPoint(new Vector3(x0, y0, 0f)), b = cam.WorldToScreenPoint(new Vector3(x1, y1, 0f));
        int ax = Mathf.FloorToInt(a.x) - grow, ay = Mathf.FloorToInt(a.y) - grow, bx = Mathf.CeilToInt(b.x) + grow, by = Mathf.CeilToInt(b.y) + grow;
        return new RectInt(ax, ay, bx - ax, by - ay);
    }

    // an overlay copy's lit box (its root is the prop's centre: the frame's top-left is (px, py) px up-left of it)
    static RectInt LitRect(Camera cam, StormBaked.Overlay def, Vector3 root, float u, int grow)
    {
        float frameL = root.x - def.px * u, frameT = root.y + def.py * u;
        return ScreenRect(cam, frameL + def.lit[0] * u, frameT - def.lit[3] * u, frameL + def.lit[2] * u, frameT - def.lit[1] * u, grow);
    }

    static float Err(Color a, Color32 b)
    {
        return Mathf.Max(Mathf.Abs(a.r - b.r / 255f), Mathf.Max(Mathf.Abs(a.g - b.g / 255f), Mathf.Abs(a.b - b.b / 255f)));
    }

    // seconds from overlay o's time now to the middle of its next frame (one GroundMs step)
    static float ToNextFrame(StormDirector d, int o)
    {
        var ms = StormPropsTuning.GroundMs[d.OverlayKind(o)];
        int cycle = StormPropsTuning.CycleMs(ms);
        float c = Mathf.Repeat(d.OverlayTime(o) * 1000f, cycle);
        float start = 0f; int f = 0;
        for (; f < ms.Length; f++) { if (c < start + ms[f]) break; start += ms[f]; }
        if (f >= ms.Length) f = ms.Length - 1;
        float next = start + ms[f] + ms[(f + 1) % ms.Length] * .5f;
        return (next - c) / 1000f;
    }

    // The capture camera: CW x CH pixels of exactly one overlay px each (the main view's density at a 1080 px width), its pixel grid on
    // the overlay's frame grid (every cell of an overlay is cut on that grid), so each pixel samples one strip texel at its centre.
    const int CW = 640, CH = 640;

    static void Capture(int v, string saveDir)
    {
        var want = Drawn(LoadManifest(v));
        StormDirector.SeedOverride = 7100 + v;
        var wb = Fresh(v, .6f);
        var d = Director(wb);
        if (d == null || !d.Baked) { Check("v" + v + " capture: a baked director", false); if (wb != null) Object.DestroyImmediate(wb.gameObject); return; }
        wb.Step(Dt);
        var go = new GameObject("~StormBakedCapture");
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
        var sheet = LoadPng(ArtDir + "v" + v + "/" + StormBaked.Atlas + ".png");
        var spx = sheet.GetPixels();
        int SW = sheet.width;
        Object.DestroyImmediate(sheet);
        var atlas = LoadAtlas(v);
        // the ground as IMPORTED (the texture the tile draws: its import size and compression), read back from the GPU
        int MW, MH;
        var mpx = Imported(d, out MW, out MH);
        var spec = wb.Current.Spec;
        var midLayer = spec.Find("mid");
        float lift = BackdropGrade.Lift(spec, midLayer, v), sat = BackdropGrade.Saturation(spec, lift);
        var defs = new StormBaked.Overlay[d.OverlayCount];
        for (int q = 0; q < defs.Length; q++) defs[q] = d.OverlayDef(q);

        string still = "", shimmer = "", graded = "", blend = "", ground = "", miss = "", cycle = "";
        int animated = 0, checkedPx = 0, matchedPx = 0, blendN = 0, blendOk = 0, paused = 0, seen = 0;
        float worstPeak = 0f, worstGround = 0f;
        foreach (var m in want)
        {
            int o = Find(defs, m);
            if (o < 0) { miss += m.site + "/" + m.kind + " "; continue; }
            var def = defs[o];
            // the lit box's centre at the view's centre row, the scroll then frozen (only the director steps)
            float litCx = def.x * StormBaked.S - def.px + (def.lit[0] + def.lit[2]) * .5f, litCy = def.y * StormBaked.S - def.py + (def.lit[1] + def.lit[3]) * .5f;
            ScrollTo(wb, d, litCx / StormBaked.S, litCy / StormBaked.S, 0f);
            Isolate(wb, d);
            int col = NearestColumn(d, o);
            if (col < 0) { miss += m.site + "/" + m.kind + " "; continue; }
            seen++;
            float u = d.OverlayUnitsPerPx;
            var root = d.OverlayPiece(o, 0, col).root.position;
            float frameL = root.x - def.px * u, frameT = root.y + def.py * u;
            float litWx = frameL + (def.lit[0] + def.lit[2]) * .5f * u, litWy = frameT - (def.lit[1] + def.lit[3]) * .5f * u;
            float camL = frameL + Mathf.Round((litWx - frameL) / u - CW * .5f) * u, camB = frameT - Mathf.Round((frameT - litWy) / u + CH * .5f) * u;
            cam.orthographicSize = CH * .5f * u;
            cam.transform.position = new Vector3(camL + CW * .5f * u, camB + CH * .5f * u, Camera.main.transform.position.z);

            // every visible overlay's lit box in the capture (grown 2 px): the only place anything may change
            var boxes = new List<RectInt>();
            for (int q = 0; q < d.OverlayCount; q++)
                for (int c = 0; c < StormBaked.Columns; c++)
                {
                    if (defs[q].chunks <= 0) continue;
                    var pc = d.OverlayPiece(q, 0, c);
                    if (pc == null || !pc.active) continue;
                    boxes.Add(LitRect(cam, defs[q], pc.root.position, u, 2));
                }
            var lit = LitRect(cam, def, root, u, 2);

            // the ground alone (overlays hidden), then 8 frames: one GroundMs cycle, each capture mid-frame
            Isolate(wb, d, false);
            var bare = Grab(cam, rt, tex);
            Isolate(wb, d);
            var caps = new List<Color32[]>();
            var frames = new List<int>();
            for (int f = 0; f < StormBaked.Frames; f++)
            {
                d.Tick(ToNextFrame(d, o), 0f);
                Isolate(wb, d);
                frames.Add(d.OverlayFrame(o));
                caps.Add(Grab(cam, rt, tex));
            }
            var distinct = new HashSet<int>(frames);
            if (distinct.Count != StormBaked.Frames) cycle += m.site + "/" + m.kind + "(" + distinct.Count + ") ";
            long inLit = 0; int outside = 0;
            var probe = new Vector2Int();
            for (int f = 0; f < caps.Count; f++)
            {
                var a = caps[f]; var b = caps[(f + 1) % caps.Count];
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
            if (inLit > 0) animated++; else still += m.site + "/" + m.kind + " ";
            if (outside > 0) shimmer += m.site + "/" + m.kind + "(" + outside + " px) ";

            // every capture as drawn: every opaque strip pixel exactly as the strip holds it, every translucent one over the bare ground
            float peakStrip = 0f, peakDrawn = 0f; int cOk = 0, cN = 0, bOk = 0, bN = 0;
            for (int f = 0; f < caps.Count; f++)
                for (int c = 0; c < def.chunks; c++)
                {
                    var cell = Cell(atlas, StormBaked.Cell(def.i, c, frames[f]));
                    if (cell == null) continue;
                    int at = c * StormBaked.Frames + frames[f];
                    // the cell's bottom-left (world): its centre is the root + (dx, -dy) px
                    float bl = root.x + (def.dx[at] - cell.w * .5f) * u, bb = root.y - (def.dy[at] + cell.h * .5f) * u;
                    for (int ty = 0; ty < cell.h; ty++)
                        for (int tx = 0; tx < cell.w; tx++)
                        {
                            var sc = spx[(cell.y + ty) * SW + cell.x + tx];
                            if (sc.a <= 0f) continue;
                            Vector3 sp = cam.WorldToScreenPoint(new Vector3(bl + (tx + .5f) * u, bb + (ty + .5f) * u, 0f));
                            int x = Mathf.FloorToInt(sp.x), y = Mathf.FloorToInt(sp.y);
                            if (x < 0 || y < 0 || x >= CW || y >= CH) continue;
                            var dc = caps[f][y * CW + x];
                            if (sc.a >= .999f)
                            {
                                cN++;
                                if (Err(sc, dc) <= 2.5f / 255f) cOk++;
                                peakStrip = Mathf.Max(peakStrip, Mathf.Max(sc.r, Mathf.Max(sc.g, sc.b)));
                                peakDrawn = Mathf.Max(peakDrawn, Mathf.Max(dc.r, Mathf.Max(dc.g, dc.b)) / 255f);
                            }
                            else
                            {
                                var g = bare[y * CW + x];
                                var e = new Color(Mathf.Lerp(g.r / 255f, sc.r, sc.a), Mathf.Lerp(g.g / 255f, sc.g, sc.a), Mathf.Lerp(g.b / 255f, sc.b, sc.a));
                                bN++;
                                if (Err(e, dc) <= 3.5f / 255f) bOk++;
                            }
                        }
                }
            checkedPx += cN; matchedPx += cOk; blendN += bN; blendOk += bOk;
            float pe = Mathf.Abs(peakStrip - peakDrawn);
            worstPeak = Mathf.Max(worstPeak, pe);
            if (cN == 0 || cOk < cN * .98f || pe > 2.5f / 255f) graded += m.site + "/" + m.kind + "(" + cOk + "/" + cN + ", peak " + (peakDrawn * 255f).ToString("F0") + " vs " + (peakStrip * 255f).ToString("F0") + ") ";
            if (bN > 0 && bOk < bN * .97f) blend += m.site + "/" + m.kind + "(" + bOk + "/" + bN + ") ";

            // the ground round it: the mid tile as BackdropGrade draws it (16 px patch means, clear of every lit box)
            int patches = 0;
            float worstHere = 0f;
            var setRoot = wb.Current.Root.position;
            for (int k = 0; k < 64 && patches < 8; k++)
            {
                var patch = new RectInt(24 + (k % 8) * 74, 24 + (k / 8) * 74, 16, 16);
                bool hit = false;
                foreach (var bx in boxes) if (bx.Overlaps(patch)) hit = true;
                if (hit) continue;
                Color sumE = Color.clear; double sr = 0, sg = 0, sb = 0; int n = 0;
                for (int y = patch.yMin; y < patch.yMax; y++)
                    for (int x = patch.xMin; x < patch.xMax; x++)
                    {
                        Vector3 w = cam.ScreenToWorldPoint(new Vector3(x + .5f, y + .5f, 0f));
                        var uv = d.Planner.UV(w.x - setRoot.x, w.y - setRoot.y + d.Planner.Travel);
                        sumE += BackdropGrade.Apply(Bilinear(mpx, MW, MH, uv.x, uv.y), lift, sat) * midLayer.tint;
                        var cc = caps[caps.Count - 1][y * CW + x];
                        sr += cc.r / 255.0; sg += cc.g / 255.0; sb += cc.b / 255.0; n++;
                    }
                sumE /= n;
                float err = Mathf.Max(Mathf.Abs(sumE.r - (float)(sr / n)), Mathf.Max(Mathf.Abs(sumE.g - (float)(sg / n)), Mathf.Abs(sumE.b - (float)(sb / n))));
                worstHere = Mathf.Max(worstHere, err);
                patches++;
            }
            worstGround = Mathf.Max(worstGround, worstHere);
            if (patches == 0 || worstHere > 4f / 255f) ground += m.site + "/" + m.kind + "(" + patches + " patches, " + (worstHere * 255f).ToString("F1") + "/255) ";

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
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        Object.DestroyImmediate(wb.gameObject);
        StormDirector.SeedOverride = 0;
        Check("v" + v + " capture: every overlay brought into view (" + seen + " of " + want.Count + ") " + miss, miss.Length == 0 && seen == want.Count);
        Check("v" + v + " capture: 8 captures step through one whole GroundMs cycle (all 8 frames) " + cycle, cycle.Length == 0);
        Check("v" + v + " capture: every overlay animates inside its lit box over the cycle (" + animated + " of " + want.Count + ") " + still, animated == want.Count);
        Check("v" + v + " capture: the ground does not shimmer (nothing changes outside the lit boxes) " + shimmer, shimmer.Length == 0);
        Check("v" + v + " capture: overlays drawn unscaled and UNGRADED (" + matchedPx + " of " + checkedPx + " opaque strip px within 2/255, peak error " + (worstPeak * 255f).ToString("F1") + "/255) " + graded,
              checkedPx > 1000 && graded.Length == 0);
        Check("v" + v + " capture: translucent overlay px are the strip alpha-blended over the ground (" + blendOk + " of " + blendN + " within 3/255) " + blend, blendN > 1000 && blend.Length == 0);
        Check("v" + v + " capture: the ground round them is the mid tile as BackdropGrade draws it (patch means, worst " + (worstGround * 255f).ToString("F1") + "/255 <= 4) " + ground, ground.Length == 0);
        Check("v" + v + " capture: a paused game (timeScale 0) is a still frame (" + paused + " of " + want.Count + ")", paused == want.Count);
    }

    // The mid tile's texture as imported (size, compression), read back through a blit: the ground the capture must show, before the grade.
    static Color[] Imported(StormDirector d, out int w, out int h)
    {
        var tile = d.Planner.Tile;
        Texture2D src = null;
        for (int i = 0; i < tile.RendererCount && src == null; i++) { var sr = tile.CopyTransform(i).GetComponent<SpriteRenderer>(); if (sr != null && sr.sprite != null) src = sr.sprite.texture; }
        w = src != null ? src.width : 1; h = src != null ? src.height : 1;
        if (src == null) return new Color[1];
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt);
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        t.Apply();
        RenderTexture.active = old;
        RenderTexture.ReleaseTemporary(rt);
        var px = t.GetPixels();
        Object.DestroyImmediate(t);
        return px;
    }

    // the texture's bilinear sample at uv (wrapping both ways, rows bottom-up), as the tile's sampler draws it
    static Color Bilinear(Color[] px, int w, int h, float u, float v)
    {
        float fx = u * w - .5f, fy = v * h - .5f;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float ax = fx - x0, ay = fy - y0;
        System.Func<int, int, Color> at = (x, y) => px[(((y % h) + h) % h) * w + ((x % w) + w) % w];
        return Color.Lerp(Color.Lerp(at(x0, y0), at(x0 + 1, y0), ax), Color.Lerp(at(x0, y0 + 1), at(x0 + 1, y0 + 1), ax), ay);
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
        File.WriteAllBytes(Path.Combine(dir, "storm_v" + v + "_" + m.site + "_" + m.kind + ".png"), t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
