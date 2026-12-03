using System.IO;
using UnityEngine;

// STITCH SEAMS (2026-12-02; the user: "vet all the maps and fix the stitching, some of them have bad stitching in them and mountains
// connecting to roads etc and the line is visible"). Every world's ground loop (Backdrop3/v<n>/mid.png, 896 x 4096) was painted in four
// overlapping sections and stitched; a bad join is a straight line across the tile: the step from one row to the next jumps across
// most of the width at once. Measured per row boundary y (row y-1 -> row y, cyclic, so y = 0 is the loop's wrap), in 64-column windows:
// a window "steps" where its mean step across the boundary is over twice its mean step across the neighbouring boundaries (y-6 .. y-2
// and y+2 .. y+6) plus a floor. A drawn edge (a quay, a roof, a dyke, a fault) steps in a few windows; a stitch line in most. Fails
// when any boundary steps in more than SpanLimit of the windows (src~/story_sketch/seam_audit.py is the same measure, with crops).
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod BackdropSeamTest.Run
public static class BackdropSeamTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SEAM] PASS  " : "[SEAM] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string Res = "Assets/Art/Backgrounds/Resources/Worlds/";
    static readonly string[] Worlds = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    const int Win = 64;
    const float Ratio = 2f, Floor = 6f;     // (Floor: summed RGB step, 0 .. 765)
    // after the vet the worst boundary of any loop steps in .36 of the windows: drawn edges (Verdant v3's interchange deck, Verdant v2's
    // swamp banks; Ember v2's pipe racks .29); the full-width stitch lines it fixed stepped in .43 (Tide v3 1420) and .50 (Verdant v4 3932).
    // The fainter joins (a shade step over part of the width, a feature cut) are below any row measure: seam_audit.py's crops are for those.
    public const float SpanLimit = .40f;
    static readonly int[] Nb = { -6, -5, -4, -3, -2, 2, 3, 4, 5, 6 };

    public static int Execute()
    {
        fails = 0;
        foreach (var w in Worlds)
            for (int v = 1; v <= 4; v++)
            {
                string path = Res + w + "/Backdrop3/v" + v + "/mid.png";
                if (!File.Exists(path)) continue;
                int y; float span = WorstSpan(path, out y);
                Check(w + " v" + v + ": no stitch line across the ground loop (worst row " + y + " steps in " + span.ToString("F2") +
                      " of the width <= " + SpanLimit.ToString("F2") + ")", span <= SpanLimit);
            }
        // SIDE WRAP (pass 2, 2026-12-02): the tile also repeats across (BackdropTile.Layout: TileZoom .98 of 1.02 x the view, three
        // columns), so its right edge meets its left edge. The same measure turned on its side, at the wrap and the band either side of
        // it (the repair's own cuts): before the pass the wraps stepped in .27 - 1.00 of the 64-row windows (Tide v1 / v4 a full-height
        // line); after it <= .08 (Verdant v3, its canopy); a drawn vertical edge inside a tile reaches .39 (Ember v2's pipe rack) but
        // none sits on the wrap.
        foreach (var w in Worlds)
            for (int v = 1; v <= 4; v++)
            {
                string dir = Res + w + "/Backdrop3/v" + v + "/";
                if (File.Exists(dir + "mid.png"))
                {
                    int c; float span = WrapSpan(dir + "mid.png", false, SideBand, out c);
                    Check(w + " v" + v + ": the ground loop's side wrap tiles (worst column " + c + " steps in " + span.ToString("F2") +
                          " of the height <= " + SideLimit.ToString("F2") + ")", span <= SideLimit);
                }
                // the other looping layers: the flow strip (drawn over the ground, both ways) and every world's far / sky (pass 3,
                // 2026-12-02: Desert's sky stepped across in .97 - 1.00 of its height -- install.py padded its rows only --, Verdant v1's
                // in .34, Ember v2's in .11; all re-derived / re-laid to <= .06).
                var others = new System.Collections.Generic.List<string> { "flow", "far", "sky" };
                foreach (var layer in others)
                {
                    string path = dir + layer + ".png";
                    if (!File.Exists(path)) continue;
                    int a, b; float sv = WrapSpan(path, true, 0, out a), sh = WrapSpan(path, false, 0, out b);
                    Check(w + " v" + v + " " + layer + ": wraps tile (down " + sv.ToString("F2") + ", across " + sh.ToString("F2") +
                          " <= " + SideLimit.ToString("F2") + ")", sv <= SideLimit && sh <= SideLimit);
                }
            }
        // THIN LINE (pass 3, 2026-12-02): a stitch can also leave a thin strip a shade lighter or darker than the ground either side
        // (the multi-band blend smears its step over a few rows, so the one-row step above misses it). Smoothed: per 64-column window
        // the mean luminance of rows y, y+1 against the mean of the 4 rows above and the 4 below; a window counts where it is over
        // ThinLum lighter or darker, and the row's score is the longest run of windows that agree in sign. Before the pass: Tide v2
        // row 3994 (a dark 2-row line, .93) and Verdant v4 row 3232 (a light 3-row line at its canopy join, 1.00); after it the worst
        // row of any loop is .71 (Ember v4's drawn transform fault, Verdant v4's night canopy).
        foreach (var w in Worlds)
            for (int v = 1; v <= 4; v++)
            {
                string path = Res + w + "/Backdrop3/v" + v + "/mid.png";
                if (!File.Exists(path)) continue;
                int y; float span = ThinLineSpan(path, out y);
                Check(w + " v" + v + ": no thin seam line across the ground loop (worst row " + y + " runs " + span.ToString("F2") +
                      " of the width <= " + ThinLimit.ToString("F2") + ")", span <= ThinLimit);
            }
        Debug.Log("[SEAM] failures: " + fails);
        return fails;
    }

    public const float ThinLimit = .80f;
    const float ThinLum = 3f;      // (luminance, 0 .. 255)

    public static float ThinLineSpan(string path, out int worstRow)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int W = tex.width, H = tex.height, n = W / Win;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        // lb[r, k]: mean luminance of image row r (top down) over window k (GetPixels32 is bottom-up)
        var lb = new float[H, n];
        for (int r = 0; r < H; r++)
        {
            int a = (H - 1 - r) * W;
            for (int k = 0; k < n; k++)
            {
                float s = 0f;
                for (int x = k * Win; x < (k + 1) * Win; x++) { Color32 p = px[a + x]; s += .3f * p.r + .59f * p.g + .11f * p.b; }
                lb[r, k] = s / Win;
            }
        }
        System.Func<int, int, float> row = (r, k) => lb[((r % H) + H) % H, k];
        float worst = 0f; worstRow = 0;
        var sign = new int[n];
        for (int y = 0; y < H; y++)
        {
            for (int k = 0; k < n; k++)
            {
                float c = (row(y, k) + row(y + 1, k)) / 2f, f = 0f;
                for (int d = 1; d <= 4; d++) f += row(y - d, k) + row(y + 1 + d, k);
                float diff = c - f / 8f;
                sign[k] = diff > ThinLum ? 1 : diff < -ThinLum ? -1 : 0;
            }
            int best = 0;
            foreach (int sg in new[] { 1, -1 })
            {
                int cur = 0;
                for (int j = 0; j < 2 * n; j++) { cur = sign[j % n] == sg ? cur + 1 : 0; if (cur > best) best = cur; }
            }
            float frac = Mathf.Min(best, n) / (float)n;
            if (frac > worst) { worst = frac; worstRow = y; }
        }
        return worst;
    }

    public const float SideLimit = .20f;
    const int SideBand = 24;

    // The wrap's step measure on premultiplied colour: `down` the loop's top / bottom join (row boundary 0, 64-column windows), else the
    // side join (column boundary 0 and the `band` columns either side of it, 64-row windows). Returns the worst boundary's share.
    public static float WrapSpan(string path, bool down, int band, out int worstAt)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int W = tex.width, H = tex.height;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        // L: length along the boundary, N: count across it; at(i, j) = texel j along boundary i (i across, j along)
        int N = down ? H : W, L = down ? W : H, n = L / Win;
        System.Func<int, int, Color32> at = (i, j) => down ? px[((i % N + N) % N) * W + j] : px[j * W + ((i % N + N) % N)];
        System.Func<int, int, float> win = (i, k) =>
        {
            float s = 0f;
            for (int j = k * Win; j < (k + 1) * Win; j++)
            {
                Color32 p = at(i, j), q = at(i - 1, j);
                s += Mathf.Abs(p.r * p.a - q.r * q.a) / 255f + Mathf.Abs(p.g * p.a - q.g * q.a) / 255f + Mathf.Abs(p.b * p.a - q.b * q.a) / 255f;
            }
            return s / Win;
        };
        float worst = 0f; worstAt = 0;
        for (int i = -band; i <= band; i++)
        {
            int hit = 0;
            for (int k = 0; k < n; k++)
            {
                float nb = 0f;
                foreach (int d in Nb) nb += win(i + d, k);
                nb /= Nb.Length;
                if (win(i, k) > Ratio * nb + Floor) hit++;
            }
            float f = hit / (float)n;
            if (f > worst) { worst = f; worstAt = ((i % N) + N) % N; }
        }
        return worst;
    }

    public static float WorstSpan(string path, out int worstRow)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        int W = tex.width, H = tex.height, n = W / Win;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        // sw[y, k]: mean summed-RGB step from row y-1 to row y over window k (GetPixels32 is bottom-up: row index flipped, same steps)
        var sw = new float[H, n];
        for (int y = 0; y < H; y++)
        {
            int a = y * W, b = ((y - 1 + H) % H) * W;
            for (int k = 0; k < n; k++)
            {
                int s = 0;
                for (int x = k * Win; x < (k + 1) * Win; x++)
                {
                    Color32 p = px[a + x], q = px[b + x];
                    s += Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);
                }
                sw[y, k] = s / (float)Win;
            }
        }
        float worst = 0f; worstRow = 0;
        for (int y = 0; y < H; y++)
        {
            int hit = 0;
            for (int k = 0; k < n; k++)
            {
                float nb = 0f;
                foreach (int d in Nb) nb += sw[(y + d + H) % H, k];
                nb /= Nb.Length;
                if (sw[y, k] > Ratio * nb + Floor) hit++;
            }
            float f = hit / (float)n;
            if (f > worst) { worst = f; worstRow = (H - y) % H; }   // (image rows, top down: the boundary sits just above this row)
        }
        return worst;
    }
}
