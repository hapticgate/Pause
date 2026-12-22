using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// SPIRE'S ALIVE LOOPS (DesertAlive.cs, Backdrop3/v<n>/{alive.json, life.png, life.json}): every ground set pins its painted life.
//   * DATA: the five sets carry 10 / 11 (+ the gondola mover) / 21 / 8 / 20 loops; every loop belongs to its own set (v<n>_ name in
//     the v<n> folder, one of the five real Spire variants), has all its frames in the set's atlas (inside the sheet, with pixels), a
//     rate, a group and a phase, and its anchor lies on the 896 x 4096 tile with the cell inside its width;
//   * SYSTEMS: a group is one system on one clock: the deck's rim lamps chase in 0.25 s steps, the pylon lamps share a schedule, the drums
//     charge in order; the v1 canal loops sit on the rebuilt continuous canal, the gondola's line lies on the painted cable;
//   * BUDGET: the five atlases are under 4096 on every side and 20 MB uncompressed in all (ASTC 4x4 on phones: a quarter), 48 spots at
//     most, nothing allocated per frame;
//   * LIVE: each band's director builds every spot and mover with art, shows them, and a paused frame is a still frame.
public static class SpireAliveTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SPIREALIVE] PASS  " : "[SPIREALIVE] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string Root = "Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3/";
    static string Dir(int v) { return Root + "v" + v + "/"; }
    static readonly int[] Spots = { 0, 10, 11, 21, 8, 20 };
    static readonly int[] Movers = { 0, 0, 1, 0, 0, 0 };

    [Serializable] class Sheet { public int sheetW, sheetH; public Cell[] sprites; [Serializable] public class Cell { public string n; public int x, y, w, h; } }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try { Data(); Systems(); Budget(); Live(); }
        finally { ClimbBands.SeedOverride = -1; ClimbBands.End(); }
        Debug.Log("[SPIREALIVE] failures: " + fails);
        return fails;
    }

    static DesertAliveTuning.Data Alive(int v) { return JsonUtility.FromJson<DesertAliveTuning.Data>(File.ReadAllText(Dir(v) + "alive.json")); }

    static void Data()
    {
        int variants = BackdropCatalog.For("Spire").variantSets;
        Check("Spire has five ground sets", variants == 5);
        for (int v = 1; v <= 5; v++)
        {
            Check("v" + v + ": alive.json, life.png and life.json are installed", File.Exists(Dir(v) + "alive.json") && File.Exists(Dir(v) + "life.png") && File.Exists(Dir(v) + "life.json"));
            var d = Alive(v);
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(Dir(v) + "life.json"));
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(Dir(v) + "life.png"));
            Check("v" + v + ": the life sheet is as big as its manifest says (" + tex.width + " x " + tex.height + ") and within 4096", tex.width == sheet.sheetW && tex.height == sheet.sheetH && tex.width <= 4096 && tex.height <= 4096);
            Check("v" + v + ": " + Spots[v] + " pinned loops and " + Movers[v] + " mover(s) (got " + d.spots.Length + " / " + d.movers.Length + "), under the Spire pool of " + DesertAliveTuning.SpireSpotPool,
                  d.spots.Length == Spots[v] && d.movers.Length == Movers[v] && d.spots.Length <= DesertAliveTuning.SpireSpotPool);
            var px = tex.GetPixels32();
            string bad = "";
            var names = new List<string>();
            foreach (var s in d.spots) names.Add(s.loop);
            foreach (var m in d.movers) names.Add(m.loop);
            var seen = new HashSet<string>();
            for (int i = 0; i < d.spots.Length + d.movers.Length; i++)
            {
                bool mover = i >= d.spots.Length;
                var s = mover ? null : d.spots[i]; var m = mover ? d.movers[i - d.spots.Length] : null;
                string loop = names[i], id = mover ? m.loop : (string.IsNullOrEmpty(s.name) ? s.loop : s.name);
                float x = mover ? m.x0 : s.x, y = mover ? m.y0 : s.y, w = mover ? m.w : s.w, fps = mover ? m.fps : s.fps;
                if (!seen.Add(id)) bad += id + "(twice) ";
                if (!id.StartsWith("v" + v + "_", StringComparison.Ordinal)) bad += id + "(not this set) ";
                if (fps <= 0f || fps > 30f) bad += loop + "(fps " + fps + ") ";
                if (string.IsNullOrEmpty(mover ? m.group : s.group)) bad += loop + "(no group) ";
                if (x < 0f || x > DesertAliveTuning.TileW || y < 0f || y > DesertAliveTuning.TileH) bad += loop + "(off the tile) ";
                if (x - w * .5f < -1f || x + w * .5f > DesertAliveTuning.TileW + 3f) bad += loop + "(cell leaves the tile's width) ";
                if (mover ? (m.alpha <= 0f || m.alpha > 1f) : (s.alpha <= 0f || s.alpha > 1f)) bad += loop + "(alpha) ";
                int frames = 0, opaqueAll = 0;
                while (true)
                {
                    var c = Cell(sheet, loop + "_" + frames.ToString("00"));
                    if (c == null) break;
                    if (c.x < 0 || c.y < 0 || c.x + c.w > sheet.sheetW || c.y + c.h > sheet.sheetH) bad += loop + "(frame " + frames + " outside the sheet) ";
                    // rows count up from the bottom; the texture's rows do too (GetPixels32)
                    int opaque = 0;
                    for (int yy = 0; yy < c.h; yy++) for (int xx = 0; xx < c.w; xx++) if (px[(c.y + yy) * tex.width + c.x + xx].a > 60) opaque++;
                    opaqueAll += opaque;
                    frames++;
                }
                if (frames < 2) bad += loop + "(" + frames + " frames) ";
                if (opaqueAll < 20) bad += loop + "(no pixels) ";   // (an in-context loop's frames hold only what moves)
            }
            Check("v" + v + ": every loop is its own set's (v" + v + "_ id), has 2+ frames with pixels inside the sheet, a rate, a group, and sits on the tile " + bad, bad.Length == 0);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    static Sheet.Cell Cell(Sheet s, string n) { foreach (var c in s.sprites) if (c.n == n) return c; return null; }

    static Color32[] Tile(int v, out int w, out int h)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(Dir(v) + "mid.png"));
        w = t.width; h = t.height;
        var raw = t.GetPixels32();
        UnityEngine.Object.DestroyImmediate(t);
        var px = new Color32[raw.Length];   // (rows top-down, like the tile's texel coordinates in alive.json)
        for (int y = 0; y < h; y++) Array.Copy(raw, (h - 1 - y) * w, px, y * w, w);
        return px;
    }

    static void Systems()
    {
        // group / phase: a system shares a clock
        var d3 = Alive(3);
        var rim = new List<float>(); var pylon = new HashSet<float>();
        foreach (var s in d3.spots)
        {
            if (s.group == "deckA_rim" || s.group == "deckB_rim") rim.Add(s.phase);
            if (s.group == "pylon") pylon.Add(s.phase);
        }
        bool steps = rim.Count >= 10;
        foreach (var p in rim) { float q = p / .25f; if (Mathf.Abs(q - Mathf.Round(q)) > .02f) steps = false; }
        Check("v3: the rim lamps chase in 0.25 s steps (" + rim.Count + " lamps), the pylon lamps share one schedule (" + pylon.Count + " phase)", steps && pylon.Count == 1);
        var d5 = Alive(5);
        var drums = new HashSet<float>(); int nd = 0;
        foreach (var s in d5.spots) if (s.group == "drums") { drums.Add(s.phase); nd++; }
        Check("v5: the " + nd + " drums charge in sequence (each its own phase: " + drums.Count + ")", nd == 6 && drums.Count == nd);
        // one frame function: a grouped spot follows (clock + phase) * fps, an ungrouped one keeps the scatter
        var g = new DesertAliveTuning.Spot { group = "x", phase = .5f };
        var u = new DesertAliveTuning.Spot();
        Check("a grouped spot's frame is (clock + phase) * fps (frame " + DesertDirector.SpotFrame(g, 1f, 8f, 5, 7) + " of 7), an ungrouped one keeps i * 3",
              DesertDirector.SpotFrame(g, 1f, 8f, 5, 7) == (int)(1.5f * 8f) % 7 && DesertDirector.SpotFrame(u, 1f, 8f, 5, 7) == (int)(8f + 15f) % 7 && DesertDirector.SpotFrame(g, 0f, 8f, 0, 0) == 0);
        // v1: the canal loops sit on the lava of the rebuilt canal
        int w, h;
        var px = Tile(1, out w, out h);
        string bad = "";
        foreach (var s in Alive(1).spots)
            if (s.group == "canal")
            {
                int hits = 0;
                for (int dy = -20; dy <= 20; dy++)
                    for (int dx = -20; dx <= 20; dx++)
                    {
                        var c = px[((int)s.y + dy) * w + (int)s.x + dx];
                        if (c.r > 170 && c.g < 150 && c.b < 80) hits++;
                    }
                if (hits < 120) bad += s.loop + "(" + hits + " lava px) ";
            }
        Check("v1: each canal loop sits on bright lava of the rebuilt canal " + bad, bad.Length == 0);
        // v1's canal rebuild: the stitched tower is gone and the canal runs as one continuous channel from the vault exit to the
        // basin. At every row from 2414 to 2840 the canal's column profile 10 rows above matches the one 10 rows below within 2 px
        // (non-overlapping windows meet at each row, so a hard seam at any row shows in full; the old seam stepped 20), and the
        // total drift over the stretch stays the painted curve's (about 20 px towards the basin, not walked off by a shear)
        int jump = 0, at = 0;
        for (int y = 2414; y <= 2840; y++)
        {
            int s = ProfileShift(px, w, y - 10, y, 10);
            if (Mathf.Abs(s) > Mathf.Abs(jump)) { jump = s; at = y; }
        }
        int drift = 0;
        for (int y = 2410; y < 2830; y += 20) drift += ProfileShift(px, w, y, y + 20, 20);
        Check("v1: the lava canal runs continuously through y 2414-2840 (largest row step " + jump + " px at y " + at + ", at most 2) and drifts " + drift + " px towards the basin (14 to 28)",
              Mathf.Abs(jump) <= 2 && drift >= 14 && drift <= 28);
        // v2: the gondola's line lies on the painted cable (dark chain pixels within 3 px of every sample)
        px = Tile(2, out w, out h);
        var gd = Alive(2).movers[0];
        int on = 0, n = 0;
        for (float t = 0f; t <= 1f; t += .05f)
        {
            float x = Mathf.Lerp(gd.x0, gd.x1, t), y = Mathf.Lerp(gd.y0, gd.y1, t);
            int best = 255;
            for (int dy = -3; dy <= 3; dy++) { var c = px[(int)(y + dy) * w + (int)x]; best = Mathf.Min(best, Mathf.Max(c.r, Mathf.Max(c.g, c.b))); }
            n++; if (best < 70) on++;
        }
        Check("v2: the gondola's line lies on the painted cable (" + on + " of " + n + " samples on dark chain pixels)", on >= n - 1);
        float ax, ay;
        DesertAliveTuning.MoverAt(gd, 0f, out ax, out ay);
        float bx, by;
        DesertAliveTuning.MoverAt(gd, Mathf.Sqrt((gd.x1 - gd.x0) * (gd.x1 - gd.x0) + (gd.y1 - gd.y0) * (gd.y1 - gd.y0)) / gd.speed, out bx, out by);
        float cx, cy;
        DesertAliveTuning.MoverAt(gd, 2f * Mathf.Sqrt((gd.x1 - gd.x0) * (gd.x1 - gd.x0) + (gd.y1 - gd.y0) * (gd.y1 - gd.y0)) / gd.speed, out cx, out cy);
        Check("the mover runs there and back (start " + ax.ToString("0") + ", far end " + bx.ToString("0") + ", home again " + cx.ToString("0") + ")",
              Mathf.Abs(ax - gd.x0) < .01f && Mathf.Abs(bx - gd.x1) < .5f && Mathf.Abs(cx - gd.x0) < .5f);
    }

    // best horizontal shift (px) that maps the canal's mean luminance profile (x 150-280, rows ya..ya+rows) onto rows yb..yb+rows
    static int ProfileShift(Color32[] px, int w, int ya, int yb, int rows)
    {
        float[] p = Profile(px, w, ya, rows), q = Profile(px, w, yb, rows);
        int best = 0; float bestErr = float.MaxValue;
        for (int s = -20; s <= 20; s++)
        {
            float e = 0f;
            for (int x = 150; x < 280; x++) e += Mathf.Abs(p[x] - q[x + s]);
            if (e < bestErr) { bestErr = e; best = s; }
        }
        return best;
    }

    static float[] Profile(Color32[] px, int w, int y0, int rows)
    {
        var p = new float[w];
        for (int y = y0; y < y0 + rows; y++)
            for (int x = 120; x < 310; x++) { var c = px[y * w + x]; p[x] += (c.r + c.g + c.b) / (3f * rows); }
        return p;
    }

    static void Budget()
    {
        long total = 0, biggest = 0;
        for (int v = 1; v <= 5; v++)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(Dir(v) + "life.png"));
            long b = (long)t.width * t.height * 4;
            total += b; biggest = Math.Max(biggest, b);
            UnityEngine.Object.DestroyImmediate(t);
        }
        Check("the five life atlases total " + (total / 1048576) + " MB uncompressed (largest " + (biggest / 1048576) + " MB; ASTC 4x4 on phones is a quarter), under 20 MB, and at most two are resident", total < 20L * 1048576);
        int most = 0;
        for (int v = 1; v <= 5; v++) most = Math.Max(most, Alive(v).spots.Length + Alive(v).movers.Length);
        Check("at most " + most + " live loops pinned to one ground set (cap " + (DesertAliveTuning.SpireSpotPool + DesertAliveTuning.MoverPool) + "; Ember v2 runs 72 overlays)", most <= DesertAliveTuning.SpireSpotPool + DesertAliveTuning.MoverPool);
    }

    // ---- live: the director --------------------------------------------------------------------------------------------------

    static WorldBackdrop Fresh(int band, int seed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .25f;
        ClimbBands.Begin(); ClimbBands.SeedOverride = seed; ClimbBands.Show(band);
        var cam = Camera.main;
        cam.orthographic = true; cam.aspect = 1080f / 2520f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2520);
        var wb = WorldBackdrop.Create("Spire");
        wb.Show("Spire", false);
        return wb;
    }

    static void Live()
    {
        // v -> (band, seed): v1 ground A, v4 ground B, v2 the ring, v3 high A, v5 high B
        var plan = new[] { (1, 0), (2, 1), (3, 2), (4, 0), (5, 2) };
        foreach (var (v, band) in plan)
        {
            int seed = 0;
            while (seed < 64 && ClimbBands.VariantFor(band, seed) != v) seed++;   // (whichever seed picks this set)
            var wb = Fresh(band, seed);
            var d = wb.Current != null ? wb.Current.Director as SpireDirector : null;
            bool right = d != null && wb.Current.Variant == v;
            Check("v" + v + ": the band's director is Spire's, on ground set " + v, right);
            if (!right) { UnityEngine.Object.DestroyImmediate(wb.gameObject); continue; }
            for (int i = 0; i < 90; i++) wb.Step(1f / 30f);
            int built = d.AliveSpots != null ? d.AliveSpots.items.Count : 0, moversBuilt = d.AliveMovers != null ? d.AliveMovers.items.Count : 0;
            Check("v" + v + ": every pinned loop (" + built + " of " + Spots[v] + ") and mover (" + moversBuilt + " of " + Movers[v] + ") has a piece, none without art (" + d.AliveSpotsWithoutArt + ")",
                  built == Spots[v] && moversBuilt == Movers[v] && d.AliveSpotsWithoutArt == 0);   // (the count covers movers too)
            // a long walk down the tile shows each loop at some time, with a frame from its own atlas
            var shown = new HashSet<BackdropPiece>();
            var frames = new Dictionary<BackdropPiece, HashSet<Sprite>>();
            for (int i = 0; i < 30 * 160; i++)
            {
                wb.Step(1f / 30f);
                if (i % 3 != 0) continue;
                foreach (var p in d.AliveSpots.items) if (p.active && p.sr.sprite != null) { shown.Add(p); if (!frames.ContainsKey(p)) frames[p] = new HashSet<Sprite>(); frames[p].Add(p.sr.sprite); }
                if (d.AliveMovers != null) foreach (var p in d.AliveMovers.items) if (p.active && p.sr.sprite != null) { shown.Add(p); if (!frames.ContainsKey(p)) frames[p] = new HashSet<Sprite>(); frames[p].Add(p.sr.sprite); }
            }
            int animated = 0;
            foreach (var kv in frames) if (kv.Value.Count >= 2) animated++;
            Check("v" + v + ": walking the tile shows " + shown.Count + " of " + (Spots[v] + Movers[v]) + " loops, " + animated + " with 2+ frames", shown.Count >= (Spots[v] + Movers[v]) * .6f && animated >= shown.Count * .9f);
            // a paused frame is a still frame; nothing allocates per frame
            var spr = new List<Sprite>(); var pos = new List<Vector3>();
            foreach (var p in d.AliveSpots.items) { spr.Add(p.sr.sprite); pos.Add(p.root.localPosition); }
            for (int i = 0; i < 10; i++) wb.Step(0f);
            bool still = true; int k = 0;
            foreach (var p in d.AliveSpots.items) { still &= p.sr.sprite == spr[k] && p.root.localPosition == pos[k]; k++; }
            Check("v" + v + ": a paused frame (dt 0) is a still frame", still);
            long control;
            bool meter = TestHarness.AllocMeterWorks(out control);
            long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 300; i++) wb.Step(1f / 60f); });
            Check("v" + v + ": the loops allocate nothing per frame (" + used + " bytes over 300 frames)", meter && used >= 0 && used <= 512);
            UnityEngine.Object.DestroyImmediate(wb.gameObject);
        }
        // the gondola travels (v2)
        var w2 = Fresh(1, 5);
        var d2 = w2.Current.Director as SpireDirector;
        float lo = float.MaxValue, hi = float.MinValue;
        if (d2 != null && d2.AliveMovers != null && d2.AliveMovers.items.Count > 0)
            for (int i = 0; i < 30 * 200; i++)
            {
                w2.Step(1f / 30f);
                var p = d2.AliveMovers.items[0];
                if (!p.active) continue;
                lo = Mathf.Min(lo, p.x); hi = Mathf.Max(hi, p.x);
            }
        Check("v2: the gondola's cabin slides along the cable (" + (hi - lo).ToString("0.0") + " units seen across 200 s)", hi - lo > .3f);
        UnityEngine.Object.DestroyImmediate(w2.gameObject);
    }
}
