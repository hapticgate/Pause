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
        Debug.Log("[SEAM] failures: " + fails);
        return fails;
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
