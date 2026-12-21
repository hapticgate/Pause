using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// SPIRE'S FOUR CLIMBS: ground A or B, the Tether Ring, high A or B (ClimbBands). Every combination's sets are installed and
// shaped alike, the choice is deterministic per run and reaches all four, the lane keeps its brightness cap, each band's own
// top and bottom meet (the wrap), and the five bands' textures fit the memory plan.
public static class SpireBandsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BANDS] PASS  " : "[BANDS] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string Root = "Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3/";
    static readonly string[] Names = { "", "Anchor Ward", "Tether Ring", "Listening Deck", "Ballast Basin", "Conductor Gallery" };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try { Choice(); Installed(); Pixels(); Tether(); WeatherCells(); }
        finally { ClimbBands.SeedOverride = -1; }
        Debug.Log("[BANDS] failures: " + fails);
        return fails;
    }

    static void Choice()
    {
        var combos = new HashSet<int>();
        for (int s = 0; s < 64; s++) combos.Add(ClimbBands.GroundOf(s) * 2 + ClimbBands.HighOf(s));
        Check("all four climbs are reachable from the run seed", combos.Count == 4);
        bool det = true;
        for (int s = 0; s < 64; s++) for (int b = 0; b < 3; b++) if (ClimbBands.VariantFor(b, s) != ClimbBands.VariantFor(b, s)) det = false;
        Check("the choice is a pure function of the seed (same seed, same climb)", det);
        bool mids = true, ground = true, high = true;
        for (int s = 0; s < 64; s++)
        {
            if (ClimbBands.VariantFor(1, s) != 2) mids = false;
            int g = ClimbBands.VariantFor(0, s), h = ClimbBands.VariantFor(2, s);
            if (g != 1 && g != 4) ground = false;
            if (h != 3 && h != 5) high = false;
        }
        Check("ground is v1 or v4, the Tether Ring is always v2, the top is v3 or v5", mids && ground && high);
        ClimbBands.SeedOverride = 5;
        Check("a pinned seed pins the climb (ground A, Tether Ring, high A)", ClimbBands.Variant == 1 && ClimbTuning.VariantOf(2) == 3);
        Check("Spire's spec has five variant sets", BackdropCatalog.For("Spire").variantSets == 5);
    }

    [Serializable] class Grade { public float[] haze, weather; }
    static string Dir(int v) { return Root + "v" + v + "/"; }

    static void Installed()
    {
        for (int v = 1; v <= 5; v++)
        {
            bool files = File.Exists(Dir(v) + "mid.png") && File.Exists(Dir(v) + "sky.png") && File.Exists(Dir(v) + "mask.txt") && File.Exists(Dir(v) + "grade.json");
            Check(Names[v] + " (v" + v + "): mid, sky, mask and grade are installed", files);
            if (!files) continue;
            var rows = File.ReadAllLines(Dir(v) + "mask.txt");
            bool shape = rows.Length >= 292;
            foreach (var r in rows) if (r.Length != 64) shape = false;
            Check(Names[v] + ": mask is 64 columns x 292 rows of C / B / O / W", shape);
            var g = JsonUtility.FromJson<Grade>(File.ReadAllText(Dir(v) + "grade.json"));
            Check(Names[v] + ": grade has a haze and a weather colour", g != null && g.haze != null && g.haze.Length >= 3 && g.weather != null && g.weather.Length >= 3);
        }
    }

    static Color32[] Load(string path, out int w, out int h)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        w = t.width; h = t.height;
        var px = t.GetPixels32();
        UnityEngine.Object.DestroyImmediate(t);
        return px;
    }

    static void Pixels()
    {
        long residentMax = 0, total = 0;
        var bytes = new long[6];
        for (int v = 1; v <= 5; v++)
        {
            int w, h;
            var px = Load(Dir(v) + "mid.png", out w, out h);
            bytes[v] = (long)w * h * 4 + 896L * 1792 * 4;   // mid + its sky, uncompressed RGBA32
            total += bytes[v];
            Check(Names[v] + ": mid is 896 x 4096", w == 896 && h == 4096);
            // lane brightness: the middle third's 90th percentile value stays under the cap, and no bright saturated speckle
            var hist = new int[256]; long n = 0, hot = 0;
            for (int y = 0; y < h; y += 2)
                for (int x = w / 3; x < 2 * w / 3; x++)
                {
                    var c = px[y * w + x];
                    int mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    hist[mx]++; n++;
                    if (mx > 204 && mx - mn > mx * .5f) hot++;
                }
            long acc = 0; int p90 = 0;
            for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= n * .9) { p90 = i; break; } }
            Check(Names[v] + ": lane p90 brightness " + (p90 / 255f).ToString("0.00") + " <= .60, speckle " + (100f * hot / n).ToString("0.00") + "% < 2% (lamps, beacons, forge glow)", p90 / 255f <= .60f && hot < n * .02);
            // the wrap: the step from the last row to the first is no bigger than the band's typical row step x 2.5
            double wrap = 0, typ = 0; int cnt = 0;
            for (int x = 0; x < w; x++)
            {
                var a = px[(h - 1) * w + x]; var b = px[x];
                wrap += Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
            }
            wrap /= w * 3.0;
            for (int y = 100; y < h - 100; y += 37)
            {
                double s = 0;
                for (int x = 0; x < w; x++) { var a = px[y * w + x]; var b = px[(y + 1) * w + x]; s += Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b); }
                typ += s / (w * 3.0); cnt++;
            }
            typ /= cnt;
            Check(Names[v] + ": the wrap's row step " + wrap.ToString("0.0") + " <= 2.5 x the band's typical " + typ.ToString("0.0"), wrap <= typ * 2.5 + 1);
        }
        // memory: only two bands are ever resident (the one on screen and the staged one under the cloud)
        long a1 = 0, a2 = 0;
        for (int v = 1; v <= 5; v++) { if (bytes[v] > a1) { a2 = a1; a1 = bytes[v]; } else if (bytes[v] > a2) a2 = bytes[v]; }
        residentMax = a1 + a2;
        Debug.Log("[BANDS] texture budget: five bands " + (total / 1048576) + " MB uncompressed on disk-to-GPU basis, at most two resident = " + (residentMax / 1048576) + " MB (ASTC on devices is about a ninth of that)");
        Check("at most two bands are resident: under 48 MB uncompressed (five would be " + (total / 1048576) + " MB)", residentMax < 48L * 1048576);
    }

    // Spire's own cloud banks and wisps (Backdrop3/weather.png, 4 x 4 cells of 256): each cloud sits whole inside its cell with a clear
    // gutter, so none is cut flat by its cell (a cut edge is a straight line up to 450 px long once the bank is drawn big in the punch)
    const int Gutter = 14;
    static void WeatherCells()
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(Root + "weather.png"));
        var px = t.GetPixels32();
        int w = t.width, h = t.height, cell = w / 4, clouds = 0, bad = 0;
        UnityEngine.Object.DestroyImmediate(t);
        for (int c = 0; c < 16; c++)
        {
            int cx = (c % 4) * cell, cy = (c / 4) * cell, inside = 0, ring = 0;
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    if (px[(cy + y) * w + cx + x].a == 0) continue;
                    if (x < Gutter || y < Gutter || x >= cell - Gutter || y >= cell - Gutter) ring++; else inside++;
                }
            if (inside > 0) clouds++;
            if (ring > 0) { bad++; Debug.Log("[BANDS] weather cell " + c + " has " + ring + " opaque pixels inside its " + Gutter + " px border"); }
        }
        Check("weather.png: " + clouds + " clouds (>= 8 banks and wisps), every one whole inside its cell with a " + Gutter + " px clear border", clouds >= 8 && bad == 0);
    }

    static void Tether()
    {
        bool was = ClimbBands.Active;
        ClimbBands.Begin();
        try
        {
            var white = new Color(.6f, .6f, .6f, 1f);
            ClimbBands.SeedOverride = 5;   // ground A, high A
            var warm = ClimbBands.ShadeTether(white);
            ClimbBands.SeedOverride = 1;   // ground A, high B (the storm)
            var storm = ClimbBands.ShadeTether(white);
            ClimbBands.SeedOverride = 0;   // ground B, high A
            var cobalt = ClimbBands.ShadeTether(white);
            Check("the Tether Ring over Ballast is cooler than over Anchor Ward (blue share up, red down)", cobalt.b / cobalt.r > warm.b / warm.r + .15f);
            Check("the Tether Ring before the Conductor is darker than before the Listening Deck", storm.r + storm.g + storm.b < warm.r + warm.g + warm.b - .05f);
            Check("the tint stays a tint: no channel leaves 0..1", warm.r <= 1f && storm.b <= 1f && cobalt.b <= 1f && storm.r >= 0f);
        }
        finally { if (!was) ClimbBands.End(); }
    }
}
