using UnityEngine;

// A story loop's GUN GROUND: the painted ground its story gives a low pass's ground cannons (GroundCannons), as discs {i, kind, x, y, r} in
// tile texels of the variant's ground tile (row 0 = the tile image's top; the tile wraps in both axes). Any world's director exposes it
// (BackdropDirector.Guns); the data lives beside the variant's mask:
//   * Backdrop3/v<n>/guns.json   {tileW, tileH, guns: [...]}  -- every world (Frost, Verdant, Tide, Desert, Storm), loaded by BackdropDirector.Init
//   * Backdrop3/v<n>/overlays.json's `guns`                    -- Ember (EmberBaked.Load, with its keep-outs), as it always was
// Each disc has a one-line story reason in its loop's story.md placement table, and the discs are checked and the low pass's placement is
// replayed over every travel offset offline (Art/Worlds/src~/story_sketch/gun_ground.py: firm ground only, clear of every prop, overlay
// and site keep-out, 2+ cannons on every pass) and in AltitudeLowPassTest.GunGround.
public sealed class GunGround
{
    public const string File = "guns";
    [System.Serializable] public class Disc { public int i; public string kind; public float x, y, r; }
    [System.Serializable] class Data { public Disc[] guns; public float tileW, tileH; }

    public readonly Disc[] Discs;
    public readonly float TileW, TileH;
    public int Count => Discs.Length;

    public GunGround(Disc[] discs, float tileW, float tileH)
    {
        Discs = discs ?? new Disc[0];
        TileW = tileW; TileH = tileH;
    }

    // The variant's guns.json (null: no gun ground -- every world and variant without a story's guns).
    public static GunGround Load(string tileFolder)
    {
        var t = WorldArtPreload.Load<TextAsset>(tileFolder + File);
        if (t == null) return null;
        var d = JsonUtility.FromJson<Data>(t.text);
        if (d == null || d.guns == null || d.guns.Length == 0 || d.tileW <= 0f || d.tileH <= 0f) return null;
        return new GunGround(d.guns, d.tileW, d.tileH);
    }

    // Is the WHOLE box (centre x, gy; half-sizes rx, ry, world units) inside one of the discs? (none: false)
    public bool On(GroundPlanner planner, float x, double gy, float rx, float ry)
    {
        if (Discs.Length == 0 || planner == null || !planner.Ready) return false;
        var uv = planner.UV(x, gy);
        float tx = uv.x * TileW, ty = (1f - uv.y) * TileH;
        float k = TileW / Mathf.Max(.01f, planner.Tile.TileWidth);      // texels per world unit
        float hx = rx * k, hy = ry * k;
        foreach (var d in Discs)
        {
            float dx = Mathf.Abs(tx - d.x); dx = Mathf.Min(dx, TileW - dx);
            float dy = Mathf.Abs(ty - d.y); dy = Mathf.Min(dy, TileH - dy);
            if ((dx + hx) * (dx + hx) + (dy + hy) * (dy + hy) <= d.r * d.r) return true;
        }
        return false;
    }

    // Disc `i`'s centre -- its painted ring's, the gun pit the cannon stands in -- as a ground point x, gy with x in [xMin, xMax] and
    // gy in [gyMin, gyMax], on any tile copy and any column (a tile drawn narrower than the view repeats across): the exact inverse
    // of On's texel mapping (GroundPlanner.UV). False: no copy of the disc's centre lies there.
    public bool CentreIn(GroundPlanner planner, int i, float xMin, float xMax, double gyMin, double gyMax, out float x, out double gy)
    {
        x = 0f; gy = 0.0;
        if (i < 0 || i >= Discs.Length || planner == null || !planner.Ready) return false;
        var d = Discs[i];
        float tw = planner.Tile.TileWidth;
        double th = planner.Tile.TileHeight;
        double g0 = (1.0 - d.y / TileH) * th - planner.HalfHeight;
        gy = g0 + System.Math.Ceiling((gyMin - g0) / th) * th;
        if (gy > gyMax) return false;
        float x0 = (d.x / TileW - .5f) * tw;
        int span = planner.Tile.Columns > 1 ? planner.Tile.Columns / 2 + 1 : 0;
        for (int m = 0; m <= span; m++)
            for (int s = m == 0 ? 1 : -1; s <= 1; s += 2)
            {
                x = x0 + s * m * tw;
                if (x >= xMin && x <= xMax) return true;
            }
        return false;
    }

    // A disc's centre as a ground point of the tile copy nearest the view: x (the centre column), gy (tests, previews).
    public void Centre(GroundPlanner planner, float halfHeight, int i, out float x, out double gy)
    {
        var d = Discs[i];
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = (d.x / TileW - .5f) * tw;
        double g0 = (1.0 - d.y / TileH) * th - halfHeight;
        gy = g0 + System.Math.Round((planner.Travel - g0) / th) * th;
    }
}
