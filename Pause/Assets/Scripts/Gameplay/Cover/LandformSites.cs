using UnityEngine;

// THE AUTHORED SITES of a backdrop layout's decorative LANDFORMS (CoverBoulders: the ice mountain, tree mass, obsidian spire, sea stack,
// mesa). Story-driven placement: a landform is terrain, so it stands where the layout's story puts it and nowhere else -- never at a
// random spot of the view, never re-rolled when the loop comes round. The data lives beside the variant's mask:
//
//   Backdrop3/v<n>/landforms.json   {tileW, tileH, sites: [{shape, x, y, reason}]}
//
// x, y: the landform's centre in texels of the variant's ground tile (row 0 = the tile image's top), `shape` the table's shape index
// (CoverBoulderTable: it must be one the layout allows), `reason` its one-line story reason (the loop's story.md placement table).
// No file, or no sites: no landform comes over that layout. Every shipped layout has none today (2026-12-02): each story paints its
// big terrain -- the berg, the nunataks, the Old Mother, the gun stacks, the Black Knoll -- into the loop itself, and a sticker
// mountain on top of it has no story reason.
//
// Problem() is the placement check (LandformSitesTest / PropPinTest): a site must lie wholly inside the tile (never across its side
// seams or the loop's wrap), wholly on ground its kind may stand on (never on the classes CoverBoulderEntry.notOn names: a river,
// lava, a road, built ground, a painted feature -- each world's mask letters mean its own ground), and clear of every
// keep-out (the painted props' discs, the live props, the story's gun ground).
public sealed class LandformSites
{
    public const string File = "landforms";
    [System.Serializable] public class Site { public int shape; public float x, y; public string reason; }
    [System.Serializable] class Data { public Site[] sites; public float tileW, tileH; }

    readonly Site[] list;
    public readonly float TileW, TileH;
    public int Count => list.Length;
    public Site this[int i] => list[i];

    public LandformSites(Site[] sites, float tileW, float tileH)
    {
        list = sites ?? new Site[0];
        TileW = Mathf.Max(1f, tileW);
        TileH = Mathf.Max(1f, tileH);
    }

    // Tests: stands in for a layout's landforms.json (null: load it normally).
    public static System.Func<BackdropSet, LandformSites> Override;

    // The live set's layout's sites (null: none).
    public static LandformSites Load(BackdropSet set)
    {
        if (set == null) return null;
        if (Override != null) return Override(set);
        if (set.Spec.variantSets <= 0) return null;
        var t = WorldArtPreload.Load<TextAsset>(BackdropCatalog.TileFolder(set.Spec.world, set.Variant) + File);
        return t != null ? Parse(t.text) : null;
    }

    public static LandformSites Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        var d = JsonUtility.FromJson<Data>(json);
        if (d == null || d.sites == null || d.sites.Length == 0) return null;
        return new LandformSites(d.sites, d.tileW, d.tileH);
    }

    // Site i's centre as a ground point of the tile copy nearest `near` (the centre column): GroundSpace, the one mapping every
    // pinned piece goes through.
    public void Ground(BackdropSet set, BackdropTile tile, int i, double near, out float x, out double gy)
    {
        GroundSpace.FromTexel(tile, set.HalfHeight, list[i].x, list[i].y, TileW, TileH, near, out x, out gy);
    }

    // Why site i cannot stand where it is authored on `set` (world index `world`), or null when it is fine.
    public string Problem(BackdropSet set, int world, int i)
    {
        var s = list[i];
        var e = CoverBoulderTable.For(world);
        if (string.IsNullOrEmpty(s.reason)) return "no story reason";
        if (s.shape < 0 || s.shape >= e.Variants || (e.Mask(set.Variant) & (1 << s.shape)) == 0) return "shape " + s.shape + " is not allowed over v" + set.Variant;
        var tile = CoverBoulders.GroundTile(set);
        if (tile == null || tile.TileWidth <= 0f) return "no ground tile";
        float perUnit = TileW / tile.TileWidth;                     // texels per world unit
        float bound = CoverBoulders.BoundOf(world, s.shape) * perUnit;
        if (s.x - bound < 0f || s.x + bound > TileW) return "crosses the tile's side seam";
        if (s.y - bound < 0f || s.y + bound > TileH) return "crosses the loop's wrap seam";
        float x; double gy;
        Ground(set, tile, i, tile.travel, out x, out gy);
        var dir = set.Director;
        var plan = dir != null ? dir.GroundPlan : null;
        // the foot: the core of the drawing (CoreShare of its half width), wholly on land
        float r = CoverBoulders.WidthOf(world, s.shape) * .5f * CoreShare;
        if (plan != null && plan.Mask != null && plan.Match(x, gy, r, r, e.notOn) > 0f) return "stands on " + e.notOn + " ground";
        if (plan != null && plan.KeepOut != null && plan.KeepOut(x, gy, r, r)) return "on a painted keep-out";
        if (dir != null && dir.GroundPropsTaken(x, gy, r, r)) return "on a live prop's keep-out";
        var guns = dir != null ? dir.Guns : null;
        if (guns != null)
            for (int k = 0; k < guns.Count; k++)
            {
                var g = guns.Discs[k];
                float dx = (g.x / guns.TileW - s.x / TileW) * TileW, dy = (g.y / guns.TileH - s.y / TileH) * TileH;
                float gr = g.r * TileW / guns.TileW;
                if (dx * dx + dy * dy < (gr + r * perUnit) * (gr + r * perUnit)) return "on the story's gun ground (disc " + g.i + ")";
            }
        return null;
    }

    public const float CoreShare = .6f;
}
