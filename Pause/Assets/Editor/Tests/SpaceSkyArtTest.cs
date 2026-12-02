using System.IO;
using UnityEngine;

// THE SPACE SKY ART (sky_01..04, restyled 2026-11-30 in the backdrop anchors' hand: Art/Worlds/Space/src~/sky/story.md, sky.py). The art
// itself, read from the PNG bytes (the importer's own checks live in WorldBackdropTest):
//
//   1. every sky is 896 x 1792 and opaque;
//   2. THE LOOP: the sky layer is wrap-blended (BackdropSkyWrap, SkyWrapBlend): a copy shows the first (1 - blend) of the art and cross-fades
//      the rest into its start. The art repeats with exactly that period (row r == row r + shown for the blended rows), so the cross-fade mixes
//      identical pixels: no ghosting, no seam, in either orientation (the half-turn);
//   3. PIXEL ART: a limited palette (<= MaxColours distinct colours per tile, the shared Space palette), never an airbrushed ramp;
//   4. NO COMPETING LANDMARK: inside every story site's disc (SpaceDirector.StoryParts: its drawn size + SiteMargin, both orientations) no
//      texel brighter than SiteMaxValue (HSV value): the site's lamps read against the cloud, not against a star;
//   5. THE STAR FIELD (2026-12-01, the user: "why did we remove so many stars"): at least MinStarShare of the pre-restyle tile's bright
//      stars (OldBrightStars: 8-connected groups of 3 x 3 local maxima of HSV value over StarValue) are still there.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod SpaceSkyArtTest.Run
public static class SpaceSkyArtTest
{
    const string Dir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
    public const int MaxColours = 96;
    public const float SiteMaxValue = .62f;
    public const float SiteMargin = 6f;           // tile px past a part's drawn half-size (sky.py SITE_MARGIN)
    public const float StarValue = .6f, MinStarShare = .8f;
    static readonly int[] OldBrightStars = { 709, 155, 163, 703 };   // sky_01..04 before the restyle (backdrop_v4~/sky)
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SKYART] PASS  " : "[SKYART] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        var layer = BackdropCatalog.For("Space").Find("sky");
        for (int v = 1; v <= SpaceSkySelection.VariantCount; v++) Sky(v, layer.wrapBlend);
        Debug.Log("[SKYART] failures: " + fails);
        return fails;
    }

    static void Sky(int v, float blend)
    {
        string name = SpaceSkySelection.TextureFor(v);
        string path = Dir + name + ".png";
        if (!File.Exists(path)) { Check(name + " exists", false); return; }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        int w = t.width, h = t.height;
        var px = t.GetPixels32();     // row 0 = BOTTOM
        Object.DestroyImmediate(t);
        Check(name + " is 896 x 1792 (" + w + " x " + h + ")", w == 896 && h == 1792);
        if (w != 896 || h != 1792) return;

        bool opaque = true;
        foreach (var c in px) if (c.a != 255) { opaque = false; break; }
        Check(name + " is opaque", opaque);

        // the loop: Unity row ra (from the bottom) is blended with row ra + shown, for ra < h - shown
        int shown = Mathf.RoundToInt(h * (1f - blend)), diff = 0;
        for (int ra = 0; ra < h - shown; ra++)
            for (int x = 0; x < w; x++)
            {
                Color32 a = px[ra * w + x], b = px[(ra + shown) * w + x];
                if (a.r != b.r || a.g != b.g || a.b != b.b) diff++;
            }
        Check(name + " loops with the wrap-blend's period (" + shown + " rows): the " + (h - shown) + " cross-faded rows repeat exactly (" +
              diff + " texels differ)", diff == 0);

        var colours = new System.Collections.Generic.HashSet<int>();
        foreach (var c in px) colours.Add(c.r << 16 | c.g << 8 | c.b);
        Check(name + " is pixel art on a limited palette (" + colours.Count + " colours <= " + MaxColours + ")", colours.Count <= MaxColours);

        int stars = BrightStars(px, w, h), need = Mathf.CeilToInt(MinStarShare * OldBrightStars[v - 1]);
        Check(name + " keeps its bright star field (" + stars + " stars over " + StarValue + " >= " + need + ", " + MinStarShare * 100f +
              " % of the old tile's " + OldBrightStars[v - 1] + ")", stars >= need);

        // the sites' discs (native sky px 448 x 896, y down; the tile is twice that), both orientations
        float worst = 0f; string where = "";
        foreach (var p in SpaceDirector.StoryParts)
        {
            if (p.layout != v) continue;
            float r = Mathf.Max(p.w, p.h) + SiteMargin;   // the drawn half-size (sky px) x 2 = tile px, + the margin
            for (int turn = 0; turn < 2; turn++)
            {
                float cx = (turn == 0 ? p.x : 448f - p.x) * 2f, cy = (turn == 0 ? p.y : 896f - p.y) * 2f;   // tile px, y down
                for (int y = Mathf.Max(0, (int)(cy - r)); y < Mathf.Min(h, (int)(cy + r) + 1); y++)
                    for (int x = Mathf.Max(0, (int)(cx - r)); x < Mathf.Min(w, (int)(cx + r) + 1); x++)
                    {
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                        var c = px[(h - 1 - y) * w + x];
                        float val = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f;
                        if (val > worst) { worst = val; where = p.kind + (turn == 1 ? " (half-turn)" : "") + " at " + x + "," + y; }
                    }
            }
        }
        Check(name + " paints no bright point inside a story site's disc (brightest value " + worst.ToString("F3") + " <= " +
              SiteMaxValue + (where.Length > 0 ? ", " + where : "") + ")", worst <= SiteMaxValue);
    }

    // bright stars: texels over StarValue that no 3 x 3 neighbour (wrapped) outshines, 8-connected groups counted once
    static int BrightStars(Color32[] px, int w, int h)
    {
        var val = new float[w * h];
        for (int i = 0; i < val.Length; i++) { var c = px[i]; val[i] = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f; }
        var peak = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = val[y * w + x]; if (a <= StarValue) continue;
                bool top = true;
                for (int dy = -1; dy <= 1 && top; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (val[((y + dy + h) % h) * w + (x + dx + w) % w] > a) { top = false; break; }
                peak[y * w + x] = top;
            }
        int groups = 0; var stack = new System.Collections.Generic.Stack<int>();
        for (int i = 0; i < peak.Length; i++)
        {
            if (!peak[i]) continue;
            groups++; peak[i] = false; stack.Push(i);
            while (stack.Count > 0)
            {
                int j = stack.Pop(), jy = j / w, jx = j % w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ny = jy + dy, nx = jx + dx;
                        if (ny < 0 || ny >= h || nx < 0 || nx >= w) continue;   // (groups do not wrap: as sky.py's nd.label)
                        int k = ny * w + nx;
                        if (peak[k]) { peak[k] = false; stack.Push(k); }
                    }
            }
        }
        return groups;
    }
}
