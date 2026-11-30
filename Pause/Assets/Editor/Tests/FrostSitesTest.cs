using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Frost's DESIGNED SITES (FrostSites.cs, r1 user-approved 2026-11-28): each layout's sites are decals painted once onto a window of
// the clean mid tile, drawn pinned CONGRUENT to their anchor on the tile copy about to scroll in, with their animated overlays above.
//   * DATA: every layout.json site loads (v2 3, v3 4: the sites of decals.json beside it), its decal is w x h (the PNG and the
//     imported texture), its ring (opaque texels of identical ground) and its clear texels equal mid.png at (x0, y0) + (i, j) mod the
//     tile within 2 / 255, every overlay strip is 8 frames of fw x fh, every prop's kind index names it in FrostPropsTuning (no live
//     creature, no sonde), its point inside the decal, no creature spot inside a decal box or disc, nothing pink; imported bilinear
//     (decals: the tile's own sampling, clear texels not dilated) / point (overlays), no mips, never clamped;
//   * LIVE (seeded runs): sites keep coming, one at a time, never the same twice running, each dealt ABOVE the view; the decal is
//     pinned (y + travel = gy) with its anchor congruent to (x0, y0) mod (448, 896) (GroundPlanner.UV), drawn as ground (mid order + 1,
//     the mid tile's graded material, its tint) and its overlays above it ungraded at one strip px = OverlayPx; no landmark or dock
//     core in its box or discs, no plume column through it, no dock margin on it; only whales / orcas / narwhals among the props,
//     none inside any site's box or disc;
//   * CAPTURE at every site (mid tile and decal drawn from their PNGs, so a lossy import format cannot hide a step): the ring matches
//     the tile under it within 2 / 255 (a wrong anchor shows a step), the ground outside the decal is unchanged; the overlays animate
//     (frame difference > 0 in their boxes over 8 x 125 ms with the scroll frozen) and are ungraded (the brightest changed pixel =
//     the strip's peak +- 2 / 255); dt 0 is a still frame; the starship's decal darkens the ground lamps it paints over;
//   * no allocation per frame;
//   * WILD (2026-11-30, FrostTuning.IsWild: v1 "The Long Lead", v4 "The Varr Ice Stream"): no designed site at all -- FrostSites.Load is null,
//     no sites/ folder is installed, and over a seeded flight no decal is drawn and only whales / orcas / narwhals are dealt (none on the glacier).
//     DATA / LIVE / DESK / CAPTURE run on the sited layouts (v2, v3).
public static class FrostSitesTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FST] PASS  " : "[FST] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 20f;
    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Frost/Backdrop3/";
    // (v2 Port Halvard, the story loop: seals, bears and a fish camp out on the ice; the port itself is painted. v3 Jernberg, the second story loop:
    // none -- its life is drawn live at the story's spots (FrostAlive) and nothing is scattered on it: NoSites. v1 / v4 are wild: no designed site)
    static readonly int[] SiteCount = { 0, 3, 0, 0 };
    const float Tol = 2f / 255f + 1e-4f;
    const int W = 1080, H = 2400;

    // Preview (unity-tests.yml preview=FrostSitesTest.Probe): the v2 / v3 captures (the sited layouts; v1 / v4 are wild) with each decal's box written out as PNGs
    // (with, without, |diff| x 8, ring map: bad ring pixels red, good ring pixels green) to $SHOWCASE_DIR.
    static string dumpDir;
    public static void Probe()
    {
        dumpDir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dumpDir)) dumpDir = "Builds/Showcase";
        Directory.CreateDirectory(dumpDir);
        fails = 0;
        try
        {
            using (new TestHarness.Sandbox()) { Capture(2); Capture(3); }
        }
        finally
        {
            dumpDir = null;
            Time.timeScale = 1f;
            FrostBackdropSelection.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[FST] probe failures: " + fails);
    }

    static void Dump(string name, RectInt r, Color32[] a, Color32[] b, bool[] ringMap, bool[] badMap)
    {
        if (dumpDir == null) return;
        int x0 = Mathf.Max(0, r.xMin - 4), y0 = Mathf.Max(0, r.yMin - 4), x1 = Mathf.Min(W, r.xMax + 4), y1 = Mathf.Min(H, r.yMax + 4);
        int w = x1 - x0, h = y1 - y0;
        var ta = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var tb = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var td = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var tm = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y + y0) * W + x + x0;
                ta.SetPixel(x, y, a[i]); tb.SetPixel(x, y, b[i]);
                var d = new Color(Mathf.Abs(a[i].r - b[i].r) * 8f / 255f, Mathf.Abs(a[i].g - b[i].g) * 8f / 255f, Mathf.Abs(a[i].b - b[i].b) * 8f / 255f, 1f);
                td.SetPixel(x, y, d);
                tm.SetPixel(x, y, badMap[i] ? Color.red : ringMap[i] ? Color.green : (Color)a[i] * .4f + new Color(0, 0, 0, .6f));
            }
        File.WriteAllBytes(Path.Combine(dumpDir, name + "_with.png"), ta.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(dumpDir, name + "_without.png"), tb.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(dumpDir, name + "_diff8.png"), td.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(dumpDir, name + "_ring.png"), tm.EncodeToPNG());
        Object.DestroyImmediate(ta); Object.DestroyImmediate(tb); Object.DestroyImmediate(td); Object.DestroyImmediate(tm);
    }

    public static int Execute() { return Execute(1, 4); }

    // CI registers one suite per backdrop variant (FrostSitesTest1..4) so the shards can balance:
    // every check of every variant still runs, the variants share no state.
    public static int Variant1() { return Execute(1, 1); }
    public static int Variant2() { return Execute(2, 2); }
    public static int Variant3() { return Execute(3, 3); }
    public static int Variant4() { return Execute(4, 4); }

    static int Execute(int first, int last)
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            for (int v = first; v <= last; v++) if (FrostTuning.IsWild(v)) Wild(v);
            for (int v = first; v <= last; v++) if (!FrostTuning.IsWild(v)) { if (SiteCount[v - 1] == 0) NoSites(v); else Data(v); }
            for (int v = first; v <= last; v++) if (!FrostTuning.IsWild(v) && SiteCount[v - 1] > 0) Live(v);
            for (int v = first; v <= last; v++) if (!FrostTuning.IsWild(v) && SiteCount[v - 1] > 0) Desk(v);
            for (int v = first; v <= last; v++) if (!FrostTuning.IsWild(v) && SiteCount[v - 1] > 0) Capture(v);
        }
        finally
        {
            FrostDirector.SeedOverride = 0;
            FrostSites.Off = false;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            FrostBackdropSelection.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[FST] failures: " + fails);
        return fails;
    }

    static WorldBackdrop Fresh(int variant, float speed) { return Fresh(variant, speed, W, H, 11); }

    static WorldBackdrop Fresh(int variant, float speed, int w, int h, int seed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        FrostBackdropSelection.Reset();
        FrostBackdropSelection.Seed(seed);
        FrostBackdropSelection.Force = variant;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = w / (float)h;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, w, h);
        var wb = WorldBackdrop.Create("Frost");
        wb.Show("Frost", false);
        return wb;
    }

    static FrostDirector Director(WorldBackdrop wb) { return wb != null && wb.Current != null ? wb.Current.Director as FrostDirector : null; }

    static Texture2D Png(string path, FilterMode filter = FilterMode.Point, TextureWrapMode wrap = TextureWrapMode.Clamp, bool linear = false)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
        t.LoadImage(File.ReadAllBytes(path));
        t.filterMode = filter;
        t.wrapMode = wrap;
        return t;
    }

    // ---- DATA ---------------------------------------------------------------------------------

    // A story layout with no designed sites (v3 Jernberg): no layout.json, decal or overlay strip left in its sites folder, and over a seeded
    // run neither a decal nor a prop is dealt (FrostPropsTuning.StoryOnly: nothing scattered on a story; its life is its alive overlays).
    static void NoSites(int v)
    {
        cur = v;
        string dir = ArtDir + "v" + v + "/sites/";
        int left = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.png").Length + Directory.GetFiles(dir, "*.json").Length : 0;
        Check("v" + v + ": no designed sites (layout " + (FrostSites.Load(v) == null ? "none" : "PRESENT") + ", " + left + " site files left)", FrostSites.Load(v) == null && left == 0);
        FrostDirector.SeedOverride = 71 + v;
        var wb = Fresh(v, 1.5f);
        var d = Director(wb);
        int props = 0, decals = 0;
        if (d != null)
            for (float t = 0f; t < 90f; t += Dt)
            {
                wb.Step(Dt);
                if (d.Props != null) foreach (var p in d.Props.items) if (p.active) props++;
                if (d.Decal != null && d.Decal.active) decals++;
            }
        Check("v" + v + ": nothing scattered on the story over 90 s (" + props + " prop frames, " + decals + " decal frames)", d != null && props == 0 && decals == 0);
        if (wb != null) Object.DestroyImmediate(wb.gameObject);
    }

    static int cur;      // the variant under test: its mid tile's texel size (FrostSites.TileW / TileH: 448 x 896, or a story loop's 896 x 4096)
    static void Data(int v)
    {
        cur = v;
        string dir = ArtDir + "v" + v + "/sites/";
        var file = FrostSites.Load(v);
        var sites = file != null ? file.sites : new FrostSites.Site[0];
        var names = new List<string>();
        foreach (var s in sites) names.Add(s.name);
        // the placement lead's decals.json beside it lists the same sites
        var listed = new List<string>();
        if (File.Exists(dir + "decals.json"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(dir + "decals.json"), "\"(\\w+)\"\\s*:\\s*\\{\\s*\"x0\""))
                listed.Add(m.Groups[1].Value);
        bool same = listed.Count == names.Count;
        foreach (var n in listed) same &= names.Contains(n);
        Check("v" + v + ": layout.json loads " + sites.Length + " designed sites (" + string.Join(", ", names) + "; " + SiteCount[v - 1] + " approved), the same as decals.json beside it",
              sites.Length == SiteCount[v - 1] && same);

        var mid = Png(ArtDir + "v" + v + "/mid.png");
        var tile = mid.GetPixels32();
        int TW = mid.width, TH = mid.height;
        Object.DestroyImmediate(mid);
        bool tileOk = TW == (int)FrostSites.TileW(cur) && TH == (int)FrostSites.TileH(cur);
        foreach (var s in sites)
        {
            string tag = "v" + v + " " + s.name;
            // the decal: w x h as a PNG and as imported, its ring and clear texels the very tile under its anchor
            var png = Png(dir + "decal_" + s.name + ".png");
            var px = png.GetPixels32();
            int w = png.width, h = png.height;
            Object.DestroyImmediate(png);
            var imp = Resources.Load<Texture2D>(FrostSites.FolderOf(v) + "decal_" + s.name);
            bool size = w == s.w && h == s.h && imp != null && imp.width == s.w && imp.height == s.h;
            int ring = 0, ringBad = 0, clearBad = 0, repainted = 0, pink = 0;
            float worst = 0f;
            for (int j = 0; j < h && tileOk && size; j++)
                for (int i = 0; i < w; i++)
                {
                    var c = px[(h - 1 - j) * w + i];                       // (j runs down the decal, Unity's rows up)
                    int tx = (s.x0 + i) % TW, ty = (s.y0 + j) % TH;
                    var g = tile[(TH - 1 - ty) * TW + tx];
                    float d = Mathf.Max(Mathf.Abs(c.r - g.r), Mathf.Max(Mathf.Abs(c.g - g.g), Mathf.Abs(c.b - g.b))) / 255f;
                    if (c.a == 0) { if (d > Tol) clearBad++; continue; }
                    if (WorldCue.IsPink(c)) pink++;
                    if (!NearClear(px, w, h, i, j, 3)) { if (d > Tol) repainted++; continue; }
                    ring++;
                    worst = Mathf.Max(worst, d);
                    if (d > Tol) ringBad++;
                }
            Check(tag + ": decal " + w + " x " + h + " (layout " + s.w + " x " + s.h + ", imported " + (imp != null ? imp.width + " x " + imp.height : "missing") + ")", size);
            Check(tag + ": CONGRUENT data -- its 3 px ring (" + ring + " texels) equals mid.png at (" + s.x0 + ", " + s.y0 + ") + (i, j) mod the tile (worst " +
                  (worst * 255f).ToString("F1") + " / 255, " + ringBad + " off), its clear texels hold the tile's colour (" + clearBad + " off), " + repainted + " repainted, no pink (" + pink + ")",
                  ring > 200 && ringBad == 0 && clearBad == 0 && repainted > 100 && pink == 0);
            var ti = AssetImporter.GetAtPath(dir + "decal_" + s.name + ".png") as TextureImporter;
            Check(tag + ": decal imports bilinear like the tile, no mips, clamped edges, clear texels not dilated, compressed",
                  ti != null && ti.filterMode == FilterMode.Bilinear && !ti.mipmapEnabled && ti.wrapMode == TextureWrapMode.Clamp && !ti.alphaIsTransparency &&
                  ti.textureCompression != TextureImporterCompression.Uncompressed && ti.maxTextureSize >= Mathf.Max(w, h));

            bool props = s.props.Length > 0, strips = true, kinds = true, inside = true, imports = true;
            string kindList = "";
            for (int k = 0; k < s.props.Length; k++)
            {
                var p = s.props[k];
                kinds &= p.kind >= 0 && p.kind < FrostPropsTuning.Names.Length && FrostPropsTuning.Names[p.kind] == p.name && !FrostSites.IsCreature(p.kind) &&
                         p.kind != FrostPropsTuning.Sonde;
                kindList += p.name + "=" + p.kind + " ";
                inside &= p.dx >= 0 && p.dx < s.w && p.dy >= 0 && p.dy < s.h &&
                          Mathf.Approximately(Mathf.Repeat(s.x0 + p.dx, FrostSites.TileW(cur)), Mathf.Repeat(p.x, FrostSites.TileW(cur))) &&
                          Mathf.Approximately(Mathf.Repeat(s.y0 + p.dy, FrostSites.TileH(cur)), Mathf.Repeat(p.y, FrostSites.TileH(cur)));
                if (!p.draw) continue;
                string path = dir + p.strip + ".png";
                if (!File.Exists(path)) { strips = false; continue; }
                var t = Png(path);
                strips &= t.width == FrostSites.Frames * p.fw && t.height == p.fh && p.px > 0f && p.px < p.fw && p.py > 0f && p.py < p.fh;
                foreach (var c in t.GetPixels32()) if (c.a > 5 && WorldCue.IsPink(c)) { strips = false; break; }
                Object.DestroyImmediate(t);
                var oi = AssetImporter.GetAtPath(path) as TextureImporter;
                imports &= oi != null && oi.filterMode == FilterMode.Point && !oi.mipmapEnabled && oi.maxTextureSize >= FrostSites.Frames * p.fw;
            }
            Check(tag + ": " + s.props.Length + " overlay strips, each 8 frames of fw x fh with its pivot inside, no pink", props && strips);
            Check(tag + ": every prop's kind index matches FrostPropsTuning order (" + kindList + "), a drawn site prop (no creature, no sonde)", kinds);
            Check(tag + ": every prop point lies inside its decal (anchor + its texel offset = its tile texel mod the tile)", inside);
            Check(tag + ": overlays import point-sampled (1 strip px a screen px: a lamp keeps its peak), no mips, never clamped", imports);
        }
        int crit = 0;
        string where = "";
        foreach (var c in file != null ? file.creatures : new FrostSites.Creature[0])
        {
            bool bad = !FrostSites.IsCreature(c.kind) || FrostPropsTuning.Names[c.kind] != c.name;
            foreach (var s in sites) bad |= FrostSites.Inside(s, c.x, c.y, 0f, FrostSites.TileW(cur), FrostSites.TileH(cur));
            if (bad) { crit++; where += c.name + "@" + c.x + "," + c.y + " "; }
        }
        Check("v" + v + ": no creature spot (" + (file != null ? file.creatures.Length : 0) + ", " + (file != null ? file.Dropped : 0) + " authored in a site dropped on load) inside a decal box or keep-out disc " + where, file != null && crit == 0);
    }

    // A desktop window (short and wide: ScreenFit's desk-1280x720 / desk-1440x900): the tile copy is taller than the view, so the
    // opening site's nearest copy can hold it wholly below the view. Building and running Frost there never throws, and a
    // site shown is in the view or above it, never stranded below.
    static void Desk(int v)
    {
        cur = v;
        var sizes = new[] { new Vector2Int(1280, 720), new Vector2Int(1440, 900), new Vector2Int(2560, 1080) };
        int built = 0, runs = 0, shown = 0, stranded = 0;
        string err = "";
        foreach (var sz in sizes)
            for (int seed = 1; seed <= 6; seed++)
            {
                runs++;
                WorldBackdrop wb = null;
                try
                {
                    wb = Fresh(v, 2f, sz.x, sz.y, seed);
                    var d = Director(wb);
                    if (d == null || !d.HasSites) continue;
                    built++;
                    for (int i = 0; i < 600; i++)
                    {
                        wb.Step(Dt);
                        var p = d.Decal;
                        if (p == null) continue;
                        shown++;
                        float hh = p.sr.bounds.extents.y;
                        if (p.y + hh < -wb.Current.HalfHeight - .1f) stranded++;
                    }
                }
                catch (System.Exception e) { err += sz.x + "x" + sz.y + "/" + seed + ": " + e.GetType().Name + " " + e.Message + " "; }
                finally { if (wb != null) Object.DestroyImmediate(wb.gameObject); }
            }
        Check("v" + v + " DESK (1280x720, 1440x900, 2560x1080; 6 seeds each): Frost builds and runs 30 s with no exception (" + built + "/" + runs + " built) " + err,
              err.Length == 0 && built == runs);
        Check("v" + v + " DESK: a shown site is never stranded below the view (" + shown + " frames with a site, " + stranded + " stranded)", stranded == 0);
    }

    // Diagnostics for a ring that fails: where the decal sits against the tile copy under it, in texels
    // (0, 0 = congruent: its box's corner on (x0, y0) of the copy).
    static string Alignment(BackdropTile tile, FrostSites.Site def, Bounds b)
    {
        float texel = tile.TileWidth / FrostSites.TileW(cur);
        for (int i = 0; i < tile.RendererCount; i++)
        {
            var sr = tile.CopyTransform(i).GetComponent<SpriteRenderer>();
            if (sr == null || !sr.enabled) continue;
            var cb = sr.bounds;
            if (b.center.x < cb.min.x || b.center.x >= cb.max.x || b.max.y < cb.min.y || b.max.y >= cb.max.y) continue;
            float ex = Mathf.Repeat((b.min.x - cb.min.x) / texel - def.x0 + FrostSites.TileW(cur) * .5f, FrostSites.TileW(cur)) - FrostSites.TileW(cur) * .5f;
            float ey = Mathf.Repeat((cb.max.y - b.max.y) / texel - def.y0 + FrostSites.TileH(cur) * .5f, FrostSites.TileH(cur)) - FrostSites.TileH(cur) * .5f;
            return "align " + ex.ToString("F3") + "," + ey.ToString("F3") + " size " + (b.size.x / texel).ToString("F2") + "x" + (b.size.y / texel).ToString("F2") +
                   " copy " + (cb.size.x / texel).ToString("F2") + "x" + (cb.size.y / texel).ToString("F2");
        }
        return "align ?";
    }

    // Every other enabled renderer the decal's box touches (what the decal could be covering besides the tile).
    static string Under(BackdropTile tile, BackdropPiece p, Bounds b)
    {
        var copies = new HashSet<Renderer>();
        for (int i = 0; i < tile.RendererCount; i++) { var c = tile.CopyTransform(i).GetComponent<Renderer>(); if (c != null) copies.Add(c); }
        string o = "under[";
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r == p.sr || copies.Contains(r) || !r.bounds.Intersects(b)) continue;
            var sr = r as SpriteRenderer;
            o += r.name + "/" + r.GetType().Name + " o" + r.sortingOrder + " L" + r.sortingLayerName + (sr != null && sr.sprite != null ? " " + sr.sprite.name : "") +
                 " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "; ";
        }
        return o + "] decal o" + p.sr.sortingOrder + " " + (p.sr.sharedMaterial != null ? p.sr.sharedMaterial.name : "-") + " c" + p.sr.color +
               " tile c" + tile.CopyTransform(0).GetComponent<SpriteRenderer>().color + " " + tile.CopyTransform(0).GetComponent<SpriteRenderer>().sharedMaterial.name;
    }

    // The ring's bad pixels with the decal nudged by a fraction of a texel (which way the drawn decal is off, if it is).
    static string Scan(Camera cam, BackdropPiece p, FrostSites.Site def, Color32[] dpx, RectInt r, float texelPx, Color32[] without)
    {
        string o = "scan";
        var home = p.root.localPosition;
        float[] steps = { -.5f, -.25f, .25f, .5f };
        for (int axis = 0; axis < 2; axis++)
            foreach (float st in steps)
            {
                p.root.localPosition = home + (axis == 0 ? new Vector3(st * texelPx, 0f, 0f) : new Vector3(0f, st * texelPx, 0f));
                var img = Render(cam);
                int bad = 0;
                for (int y = r.yMin + 4; y < r.yMax - 4; y++)
                    for (int x = r.xMin + 4; x < r.xMax - 4; x++)
                        if (Diff(img[y * W + x], without[y * W + x]) > Tol) bad++;
                o += " " + (axis == 0 ? "x" : "y") + st.ToString("+0.00;-0.00") + ":" + bad;
            }
        p.root.localPosition = home;
        var img0 = Render(cam);
        int bad0 = 0;
        for (int y = r.yMin + 4; y < r.yMax - 4; y++)
            for (int x = r.xMin + 4; x < r.xMax - 4; x++)
                if (Diff(img0[y * W + x], without[y * W + x]) > Tol) bad0++;
        return o + " 0:" + bad0;
    }

    static string OverlayState(BackdropPiece o, Bounds ob, RectInt ro)
    {
        var sp = o.sr.sprite;
        return "[active " + o.active + " go " + o.root.gameObject.activeInHierarchy + " sprite " + (sp != null ? sp.name + " " + sp.rect : "null") +
               " colour " + o.sr.color + " order " + o.sr.sortingOrder + " bounds " + ob.center + "/" + ob.size + " px " + ro + "]";
    }

    // Is a clear texel within r texels (taxicab: the decal builder's 3 px ring) of decal texel (i, j)? (i right, j down)
    static bool NearClear(Color32[] px, int w, int h, int i, int j, int r)
    {
        for (int b = j - r; b <= j + r; b++)
            for (int a = i - r + Mathf.Abs(b - j); a <= i + r - Mathf.Abs(b - j); a++)
            {
                if (a < 0 || b < 0 || a >= w || b >= h) return true;
                if (px[(h - 1 - b) * w + a].a == 0) return true;
            }
        return false;
    }

    // ---- LIVE ---------------------------------------------------------------------------------

    static float WrapDist(float a, float b, float n) { float d = Mathf.Repeat(a - b, n); return Mathf.Min(d, n - d); }

    // A wild layout (FrostTuning.IsWild): no designed site loads or is installed, and a seeded flight draws no decal and deals only the
    // live creatures (none on the glacier, which has no water).
    static void Wild(int v)
    {
        cur = v;
        Check("v" + v + " (wild): no designed sites -- FrostSites.Load is null and no sites/ folder is installed (" + ArtDir + "v" + v + "/sites/)",
              FrostSites.Load(v) == null && !Directory.Exists(ArtDir + "v" + v + "/sites") && SiteCount[v - 1] == 0);
        int decals = 0, props = 0, human = 0, runs = 0;
        bool sites = false;
        for (int run = 0; run < 2; run++)
        {
            FrostDirector.SeedOverride = 501 + run * 19 + v;
            var wb = Fresh(v, 2f);
            var d = Director(wb);
            if (d == null) { if (wb != null) Object.DestroyImmediate(wb.gameObject); continue; }
            runs++;
            sites |= d.HasSites;
            for (float t = 0f; t < 60f; t += Dt)
            {
                wb.Step(Dt);
                if (d.Decal != null && d.Decal.active) decals++;
                if (d.Props == null) continue;
                for (int i = 0; i < d.Props.items.Count; i++)
                {
                    if (!d.Props.items[i].active) continue;
                    props++;
                    if (!FrostSites.IsCreature(d.PropKind(i))) human++;
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        FrostDirector.SeedOverride = 0;
        Check("v" + v + " (wild): over " + runs + " seeded flights no designed site is drawn (" + decals + " decal frames, HasSites " + sites + ") and only creatures are dealt (" +
              props + " prop frames, " + human + " not a whale / orca / narwhal" + (FrostTuning.IsGlacier(v) ? "; the glacier: none at all" : "") + ")",
              runs == 2 && !sites && decals == 0 && human == 0 && (!FrostTuning.IsGlacier(v) || props == 0));
    }

    static void Live(int v)
    {
        cur = v;
        const int Runs = 3;
        const float Seconds = 140f;
        int dealt = 0, repeats = 0, notAbove = 0, drift = 0, offAnchor = 0, wrongDraw = 0, ovWrong = 0, onSite = 0, plumes = 0, docks = 0;
        int creatures = 0, staticProps = 0, creatureIn = 0, runs = 0, maxInView = 0;
        float worstAnchor = 0f;
        var shown = new HashSet<string>();
        for (int run = 0; run < Runs; run++)
        {
            FrostDirector.SeedOverride = 501 + run * 19 + v;
            var wb = Fresh(v, 2f);
            var d = Director(wb);
            if (d == null || !d.HasSites) { Check("v" + v + ": Frost director with its designed sites", false); if (wb != null) Object.DestroyImmediate(wb.gameObject); continue; }
            runs++;
            var set = wb.Current;
            var tile = set.Tiles.Find(t => t.layer.name == "mid");
            int midOrder = set.Spec.Order("mid");
            Color midTint = set.Spec.Find("mid").tint;
            BackdropPiece last = null;
            double lastGy = double.NaN;
            int lastSite = -1;
            var counted = new HashSet<BackdropPiece>();
            for (float t = 0f; t < Seconds; t += Dt)
            {
                if (t > 0f) wb.Step(Dt);
                var p = d.Decal;
                if (p != null && p.active)
                {
                    if (p != last || System.Math.Abs(p.gy - lastGy) > 1e-6)
                    {
                        dealt++;
                        if (d.ShownSite == lastSite) repeats++;
                        if (t > 0f && p.y - p.size * .5f * (float)d.SiteDefs[d.ShownSite].h / d.SiteDefs[d.ShownSite].w < set.HalfHeight) notAbove++;
                        lastSite = d.ShownSite; last = p; lastGy = p.gy;
                        shown.Add(d.SiteDefs[d.ShownSite].name);
                    }
                    var def = d.SiteDefs[d.ShownSite];
                    float bx, hx, hy; double by;
                    d.DecalBox(out bx, out by, out hx, out hy);
                    if (Mathf.Abs((float)(p.y + d.Planner.Travel - p.gy)) > 1e-3f || p.rate != set.Spec.Rate("mid")) drift++;
                    // congruent: its top-left corner is the anchor texel of the tile copy under it
                    var uv = d.Planner.UV(bx - hx, by + hy);
                    float ax = WrapDist(uv.x * FrostSites.TileW(cur), def.x0, FrostSites.TileW(cur)), ay = WrapDist((1f - uv.y) * FrostSites.TileH(cur), def.y0, FrostSites.TileH(cur));
                    worstAnchor = Mathf.Max(worstAnchor, Mathf.Max(ax, ay));
                    if (ax > .02f || ay > .02f) offAnchor++;
                    var c = p.sr.color;
                    if (p.sr.sortingOrder != midOrder + 1 || tile == null || p.sr.sharedMaterial != tile.GradeMaterial || tile.GradeMaterial == null ||
                        Mathf.Abs(c.r - midTint.r) > 1e-4f || Mathf.Abs(c.g - midTint.g) > 1e-4f || Mathf.Abs(c.b - midTint.b) > 1e-4f ||
                        Mathf.Abs(hx * 2f - def.w * d.Texel) > 1e-4f) wrongDraw++;
                    for (int i = 0; i < d.Overlays.items.Count; i++)
                    {
                        var o = d.Overlays.items[i];
                        int k = d.OverlayProp(i);
                        if (!o.active || k < 0) continue;
                        var pr = def.props[k];
                        bool ok = o.sr.sortingOrder == midOrder + 2 && (o.sr.sharedMaterial == null || o.sr.sharedMaterial.shader.name != "Pause/BackdropGrade") &&
                                  Mathf.Abs(o.root.localScale.x - d.OverlayPx) < 1e-5f && Mathf.Abs(o.x - (bx - hx + pr.dx * d.Texel)) < 1e-3f &&
                                  System.Math.Abs(o.gy - (by + hy - pr.dy * d.Texel)) < 1e-3 && Mathf.Abs((float)(o.y + d.Planner.Travel - o.gy)) < 1e-3f &&
                                  o.sr.color.r == 1f && o.sr.color.g == 1f && o.sr.color.b == 1f;
                        if (!ok) ovWrong++;
                    }
                    // the ground dealt round it: no landmark / dock core on the box or a disc, no plume through it, no dock margin on it
                    foreach (var pool in d.Landmarks)
                        foreach (var q in pool.items)
                        {
                            if (!q.active || q.sr.sprite == null) continue;
                            float qx = q.size * Mathf.Max(q.core, GroundPlanner.MinCore), qy = qx * .8f;
                            if (Mathf.Abs(q.x - bx) < (hx + qx) * .98f && System.Math.Abs(q.gy - by) < (hy + qy) * .98f) onSite++;
                            float cx, phx, phy; double cy;
                            for (int e = 0; FrostDirector.PlumeBox(q.sr.sprite.name, e, q.size, q.body.localScale.x < 0f, q.x, q.gy, out cx, out cy, out phx, out phy); e++)
                            {
                                float kk = 1f / (1f + FrostPropsTuning.PlumeKeepOut);
                                if (Mathf.Abs(cx - bx) < hx + phx * kk && System.Math.Abs(cy - by) < hy + phy * kk) plumes++;
                            }
                        }
                    if (d.Sites != null)
                        foreach (var q in d.Sites.items)
                        {
                            if (!q.active) continue;
                            float m = q.size * (Mathf.Max(q.core, GroundPlanner.MinCore) + FrostPropsTuning.SiteKeepOut) * .98f;
                            if (Mathf.Abs(q.x - bx) < hx + m && System.Math.Abs(q.gy - by) < hy + m * .8f) docks++;
                        }
                }
                int inView = 0;
                if (p != null && p.active && Mathf.Abs(p.y) < set.HalfHeight + p.size * .5f) inView++;
                maxInView = Mathf.Max(maxInView, inView);
                for (int i = 0; i < d.Props.items.Count; i++)
                {
                    var q = d.Props.items[i];
                    if (!q.active) continue;
                    int k = d.PropKind(i);
                    if (!FrostSites.IsCreature(k)) { staticProps++; continue; }
                    if (counted.Add(q)) creatures++;
                    if (d.InSiteKeepout(q.x, q.gy, q.size * FrostPropsTuning.ClaimCore)) creatureIn++;
                }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        FrostDirector.SeedOverride = 0;
        Check("v" + v + ": " + runs + " runs dealt " + dealt + " sites one at a time (most in view " + maxInView + "), " + shown.Count + " of " + SiteCount[v - 1] +
              " seen (" + string.Join(", ", shown) + "), never the same twice running (" + repeats + "), each dealt above the view (" + notAbove + " not)",
              runs == Runs && dealt >= Runs * 3 && repeats == 0 && notAbove == 0 && maxInView <= 1 && shown.Count >= Mathf.Min(3, SiteCount[v - 1]));
        Check("v" + v + ": PINNED CONGRUENT -- the decal rides the ground (" + drift + " frames drifted) with its anchor on (x0, y0) mod the tile (" + offAnchor +
              " off, worst " + worstAnchor.ToString("F4") + " texel)", drift == 0 && offAnchor == 0);
        Check("v" + v + ": drawn as ground (mid order + 1, the mid tile's graded material and tint, w x the tile texel): " + wrongDraw + " wrong; overlays above it, ungraded, " +
              "one strip px a reference screen px, on their prop points: " + ovWrong + " wrong", wrongDraw == 0 && ovWrong == 0);
        Check("v" + v + ": KEEP-OUT -- no landmark or dock on a site (" + onSite + "), no plume column through one (" + plumes + "), no dock margin on one (" + docks + ")",
              onSite == 0 && plumes == 0 && docks == 0);
        Check("v" + v + ": only the live creatures swim (" + creatures + " dealt, " + staticProps + " static-prop frames), none inside any site's box or disc (" + creatureIn + ")",
              staticProps == 0 && creatureIn == 0 && (FrostTuning.IsGlacier(v) || creatures > 0));
    }

    // ---- CAPTURE ------------------------------------------------------------------------------

    static Color32[] Render(Camera cam)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        cam.targetTexture = prevTarget; RenderTexture.active = prevActive;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        return px;
    }

    // The capture pixel rect of a world-space box.
    static RectInt PixelRect(Camera cam, Bounds b)
    {
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Vector3 c = cam.transform.position;
        int x0 = Mathf.FloorToInt((b.min.x - (c.x - hw)) / (2f * hw) * W), x1 = Mathf.CeilToInt((b.max.x - (c.x - hw)) / (2f * hw) * W);
        int y0 = Mathf.FloorToInt((b.min.y - (c.y - hh)) / (2f * hh) * H), y1 = Mathf.CeilToInt((b.max.y - (c.y - hh)) / (2f * hh) * H);
        x0 = Mathf.Clamp(x0, 0, W); x1 = Mathf.Clamp(x1, 0, W); y0 = Mathf.Clamp(y0, 0, H); y1 = Mathf.Clamp(y1, 0, H);
        return new RectInt(x0, y0, x1 - x0, y1 - y0);
    }

    static float Diff(Color32 a, Color32 b) { return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b))) / 255f; }
    static float Peak(Color32 c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f; }

    // Everything above the decal and its overlays hidden (weather, floes, lamps, landmarks): the captures compare the ground alone.
    static void Quiet(BackdropSet set, int midOrder)
    {
        foreach (var r in set.Root.GetComponentsInChildren<SpriteRenderer>()) if (r.sortingOrder > midOrder + 2 && r.enabled) r.enabled = false;
    }

    // The ground lamps a decal paints over (layout.json hide, the starship's) stay dark on its copy of the tile.
    static void LampsDark(int v, FrostDirector d, FrostSites.Site def)
    {
        if (def.hide.Length == 0) return;
        int lit = 0, near = 0;
        float bx, bhx, bhy; double by;
        d.DecalBox(out bx, out by, out bhx, out bhy);
        var pts = FrostGroundLightsTuning.Points[v].Split(';');
        for (int i = 0; i < d.GroundLights.Capacity; i++)
        {
            Vector2 uv; Vector3 local; Color col; float wd; char kd;
            if (!d.GroundLights.Probe(i, out uv, out local, out col, out wd, out kd)) continue;
            if (Mathf.Abs(local.x - bx) >= bhx || System.Math.Abs(local.y + d.Planner.Travel - by) >= bhy) continue;
            foreach (int h in def.hide)
            {
                var f = pts[h].Split(',');
                float u = (float.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture) + .5f) / 896f;
                float vv = 1f - (float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture) + .5f) / 1792f;
                if (Mathf.Abs(u - uv.x) > 1e-4f || Mathf.Abs(vv - uv.y) > 1e-4f) continue;
                near++;
                if (col.a > 0f) lit++;
            }
        }
        Check("v" + v + " " + def.name + ": the " + def.hide.Length + " ground lamps its decal paints over stay dark on its copy (" + near + " in its box, " + lit + " lit)",
              near > 0 && lit == 0);
    }

    // A sprite like `s` cut from `tex` (same rect, pivot, ppu).
    static Sprite Like(Sprite s, Texture2D tex)
    {
        return Sprite.Create(tex, s.rect, new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    static void Capture(int v)
    {
        cur = v;
        FrostDirector.SeedOverride = 61 + v;
        var wb = Fresh(v, 0f);
        var d = Director(wb);
        if (d == null || !d.HasSites) { Check("v" + v + ": capture -- Frost director with its sites", false); if (wb != null) Object.DestroyImmediate(wb.gameObject); return; }
        var set = wb.Current;
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        // (the backdrop always drifts a little, even at speed 0: the set is ticked directly with no scroll)
        for (int i = 0; i < 40; i++) set.Tick(Dt, 0f);
        int midOrder = set.Spec.Order("mid");
        string dir = ArtDir + "v" + v + "/sites/";
        // the mid tile drawn from its PNG (same sampling and wrap as imported), so the ring compares against the exact ground
        var tile = set.Tiles.Find(t => t.layer.name == "mid");
        var made = new List<Object>();
        var midTex = Png(ArtDir + "v" + v + "/mid.png");
        made.Add(midTex);
        Sprite midExact = null;
        for (int i = 0; i < tile.RendererCount; i++)
        {
            var sr = tile.CopyTransform(i).GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            if (midExact == null)
            {
                midTex.filterMode = sr.sprite.texture.filterMode;
                midTex.wrapModeU = sr.sprite.texture.wrapModeU;
                midTex.wrapModeV = sr.sprite.texture.wrapModeV;
                midExact = Like(sr.sprite, midTex);
                made.Add(midExact);
            }
            sr.sprite = midExact;
        }
        int ringOk = 0, outsideOk = 0, animOk = 0, peakOk = 0, stillOk = 0, n = 0;
        bool scanned = false;
        string notes = "", bareNotes = "";
        for (int s = 0; s < d.SiteDefs.Length; s++)
        {
            var def = d.SiteDefs[s];
            if (!d.ShowSiteAt(s, 0f) || d.Decal == null) { notes += def.name + ":not shown "; continue; }
            n++;
            var p = d.Decal;
            set.Tick(Dt, 0f);
            LampsDark(v, d, def);
            Quiet(set, midOrder);
            var decalTex = Png(dir + "decal_" + def.name + ".png", p.sr.sprite.texture.filterMode, p.sr.sprite.texture.wrapMode);
            made.Add(decalTex);
            var exact = Like(p.sr.sprite, decalTex);
            made.Add(exact);
            // the reference: the same decal cut from the mid tile's own texels (its alpha kept), drawn through the same quad.
            // Software GL (the CI renderer) does not sample two quads over the same texels identically: a decal cut from the
            // tile itself still differs from the bare tile by up to ~64 / 255 in ~10 % of its pixels, on texel-boundary lines
            // (FrostSitesTest.Probe, run 46211272492). Against this reference only the art can differ, so the ring is held to
            // 2 / 255 against it; the bare-tile compare is logged alongside.
            var cutTex = Png(dir + "decal_" + def.name + ".png", p.sr.sprite.texture.filterMode, p.sr.sprite.texture.wrapMode);
            made.Add(cutTex);
            {
                var mpx = midTex.GetPixels32();
                var cp = cutTex.GetPixels32();
                int ax0 = Mathf.RoundToInt(def.x0), ay0 = Mathf.RoundToInt(def.y0), tw = (int)FrostSites.TileW(cur), th = (int)FrostSites.TileH(cur);
                for (int j = 0; j < def.h; j++)
                    for (int i = 0; i < def.w; i++)
                    {
                        var c = mpx[(th - 1 - (ay0 + def.h - 1 - j) % th) * tw + (ax0 + i) % tw];
                        c.a = cp[j * def.w + i].a;
                        cp[j * def.w + i] = c;
                    }
                cutTex.SetPixels32(cp);
                cutTex.Apply(false);
            }
            var cut = Like(p.sr.sprite, cutTex);
            made.Add(cut);
            p.sr.sprite = exact;
            var dpx = decalTex.GetPixels32();
            // the overlays off for the ring / ground compares
            foreach (var o in d.Overlays.items) if (o.active) o.sr.enabled = false;
            var withDecal = Render(cam);
            p.sr.sprite = cut;
            var reference = Render(cam);
            p.sr.sprite = exact;
            p.sr.enabled = false;
            var without = Render(cam);
            p.sr.enabled = true;
            var b = p.sr.bounds;
            var r = PixelRect(cam, b);
            float texelPx = b.size.x / def.w;
            float hh = cam.orthographicSize, hw = hh * cam.aspect;
            Vector3 cc = cam.transform.position;
            int ring = 0, ringBad = 0, outBad = 0, bareBad = 0;
            float bareWorst = 0f;
            var ringMap = dumpDir != null ? new bool[W * H] : null;
            var badMap = dumpDir != null ? new bool[W * H] : null;
            float worst = 0f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    bool inBox = x >= r.xMin - 2 && x < r.xMax + 2 && y >= r.yMin - 2 && y < r.yMax + 2;
                    if (!inBox) { if (Diff(withDecal[i], without[i]) > 1f / 255f + 1e-4f) outBad++; continue; }
                    float wx = cc.x - hw + (x + .5f) / W * 2f * hw, wy = cc.y - hh + (y + .5f) / H * 2f * hh;
                    int ti = Mathf.FloorToInt((wx - b.min.x) / texelPx), tj = Mathf.FloorToInt((b.max.y - wy) / texelPx);
                    if (ti < 2 || tj < 2 || ti >= def.w - 2 || tj >= def.h - 2) continue;
                    // a ring pixel: its texel and every texel within 2 of it are opaque identical ground or clear, the texel itself
                    // opaque (the bilinear tap reaches 1; software GL's sampling quirk above reaches a 2nd now and then: v4's runway
                    // showed 3 of 902 ring pixels off its tile-cut twin by 11 / 255 with a 1-texel neighbourhood)
                    if (dpx[(def.h - 1 - tj) * def.w + ti].a == 0) continue;
                    bool ground = true;
                    for (int bj = -2; bj <= 2 && ground; bj++)
                        for (int bi = -2; bi <= 2 && ground; bi++)
                        {
                            int a = (def.h - 1 - (tj + bj)) * def.w + ti + bi;
                            ground = dpx[a].a == 0 || NearClear(dpx, def.w, def.h, ti + bi, tj + bj, 3);
                        }
                    if (!ground) continue;
                    ring++;
                    float df = Diff(withDecal[i], reference[i]);
                    worst = Mathf.Max(worst, df);
                    if (df > Tol) ringBad++;
                    float bare = Diff(withDecal[i], without[i]);
                    bareWorst = Mathf.Max(bareWorst, bare);
                    if (bare > Tol) bareBad++;
                    if (ringMap != null) { ringMap[i] = true; badMap[i] = df > Tol; }
                }
            if (ringMap != null) Dump("v" + v + "_" + def.name, r, withDecal, reference, ringMap, badMap);
            bareNotes += def.name + " " + bareBad + "/" + ring + " (worst " + (bareWorst * 255f).ToString("F0") + ") ";
            if (ring > 100 && ringBad == 0) ringOk++;
            else
            {
                notes += def.name + ":ring " + ringBad + "/" + ring + " worst " + (worst * 255f).ToString("F1") + " " + Alignment(tile, def, b) + " " + Under(tile, p, b) + " ";
                if (ringBad > 0 && !scanned) { scanned = true; notes += Scan(cam, p, def, dpx, r, texelPx, without) + " "; }
            }
            if (outBad == 0) outsideOk++; else notes += def.name + ":outside " + outBad + " ";

            // the overlays: each on its brightest frame drawn from the PNG -> the brightest pixel it changes is the strip's peak (ungraded)
            bool peaks = true;
            int drawn = 0;
            for (int i = 0; i < d.Overlays.items.Count; i++)
            {
                var o = d.Overlays.items[i];
                int k = d.OverlayProp(i);
                if (!o.active || k < 0) continue;
                o.sr.enabled = true;
                drawn++;
                var pr = def.props[k];
                var strip = Png(dir + pr.strip + ".png", o.sr.sprite.texture.filterMode);
                made.Add(strip);
                var spx = strip.GetPixels32();
                int best = 0; float bestPeak = -1f;
                for (int f = 0; f < FrostSites.Frames; f++)
                {
                    float pk = 0f;
                    for (int y = 0; y < pr.fh; y++)
                        for (int x = f * pr.fw; x < (f + 1) * pr.fw; x++) { var c = spx[y * strip.width + x]; if (c.a >= 253) pk = Mathf.Max(pk, Peak(c)); }
                    if (pk > bestPeak) { bestPeak = pk; best = f; }
                }
                var fs = d.OverlayFrames(s, k)[best];
                var sp = Like(fs, strip);
                made.Add(sp);
                o.sr.sprite = sp;
                var with = Render(cam);
                var ob = o.sr.bounds;
                o.sr.enabled = false;
                var ro = PixelRect(cam, ob);
                // the brightest pixel the overlay paints where its strip texel is opaque (a translucent glow over
                // bright snow can outshine the strip, so only the opaque texels count)
                float capPeak = 0f;
                for (int y = ro.yMin; y < ro.yMax; y++)
                    for (int x = ro.xMin; x < ro.xMax; x++)
                    {
                        int ii = y * W + x;
                        float wx = cc.x - hw + (x + .5f) / W * 2f * hw, wy = cc.y - hh + (y + .5f) / H * 2f * hh;
                        int sx = Mathf.FloorToInt((wx - ob.min.x) / ob.size.x * pr.fw), sy = Mathf.FloorToInt((ob.max.y - wy) / ob.size.y * pr.fh);
                        if (sx < 0 || sy < 0 || sx >= pr.fw || sy >= pr.fh) continue;
                        if (spx[(pr.fh - 1 - sy) * strip.width + best * pr.fw + sx].a < 253) continue;
                        capPeak = Mathf.Max(capPeak, Peak(with[ii]));
                    }
                if (capPeak <= 0f) notes += def.name + ":" + pr.name + " overlay " + OverlayState(o, ob, ro) + " ";
                bool ok = bestPeak <= 0f || Mathf.Abs(capPeak - bestPeak) <= Tol;
                if (!ok) notes += def.name + ":" + pr.name + " peak " + (capPeak * 255f).ToString("F0") + " vs strip " + (bestPeak * 255f).ToString("F0") + " ";
                peaks &= ok;
            }
            foreach (var o in d.Overlays.items) if (o.active) o.sr.enabled = true;
            if (peaks && drawn > 0) peakOk++;

            // they animate: 8 steps of 125 ms, the scroll frozen (moveBackGround.speed 0), each overlay's box changes
            var boxes = new List<RectInt>();
            foreach (var o in d.Overlays.items) if (o.active) boxes.Add(PixelRect(cam, o.sr.bounds));
            var sums = new double[boxes.Count];
            Color32[] prev = Render(cam);
            for (int f = 0; f < 8; f++)
            {
                for (int st = 0; st < 5; st++) set.Tick(.025f, 0f);
                Quiet(set, midOrder);
                var cur = Render(cam);
                for (int bI = 0; bI < boxes.Count; bI++)
                    for (int y = boxes[bI].yMin; y < boxes[bI].yMax; y++)
                        for (int x = boxes[bI].xMin; x < boxes[bI].xMax; x++) sums[bI] += Diff(cur[y * W + x], prev[y * W + x]);
                prev = cur;
            }
            bool anim = boxes.Count > 0;
            foreach (var sum in sums) anim &= sum > 0;
            if (anim) animOk++; else notes += def.name + ":still ";

            // paused (timeScale 0): two captures .5 s apart are identical, and nothing moved (decal, overlays' cells, spots)
            var cells = new List<Sprite>();
            var spots = new List<float>();
            foreach (var o in d.Overlays.items) if (o.active) { cells.Add(o.sr.sprite); spots.Add(o.y); }
            float py = p.y;
            Time.timeScale = 0f;
            Quiet(set, midOrder);
            var pause0 = Render(cam);
            for (int i = 0; i < 10; i++) wb.Step(.05f);
            Quiet(set, midOrder);
            var pause1 = Render(cam);
            Time.timeScale = 1f;
            int moved = 0;
            for (int i = 0; i < pause0.Length; i++) if (Diff(pause0[i], pause1[i]) > 0f) moved++;
            if (moved > 0) notes += def.name + ":paused " + moved + "px ";
            bool still = Mathf.Approximately(p.y, py) && moved == 0;
            int ci = 0;
            foreach (var o in d.Overlays.items) if (o.active) { still &= o.sr.sprite == cells[ci] && Mathf.Approximately(o.y, spots[ci]); ci++; }
            if (still) stillOk++;

        }
        string tag = "v" + v + " CAPTURE (" + n + "/" + d.SiteDefs.Length + " sites shown): ";
        Debug.Log("[FST] v" + v + " capture: ring vs the bare tile (software GL's sampling of two quads, logged, not held): " + bareNotes);
        Check(tag + "every decal's ring matches the tile under it within 2 / 255 -- against the same decal cut from the tile's own texels, drawn through the same quad (" + ringOk + "), the ground outside it unchanged (" + outsideOk + ") " + notes,
              n == d.SiteDefs.Length && ringOk == n && outsideOk == n);
        Check(tag + "overlays ungraded -- brightest changed pixel = the strip's peak +- 2 / 255 (" + peakOk + "), animated over 8 x 125 ms (" + animOk + "), dt 0 still (" + stillOk + ")",
              n == d.SiteDefs.Length && peakOk == n && animOk == n && stillOk == n);
        if (v == 2)     // (was v1, a sited layout until it went wild)
        {
            long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 60; i++) wb.Step(1f / 60f); });
            Check("no allocation per frame with a site and its overlays live (" + bytes + " B over 60 steps, <= 256)", bytes <= 256);
        }
        Object.DestroyImmediate(wb.gameObject);
        foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
        FrostDirector.SeedOverride = 0;
    }
}
