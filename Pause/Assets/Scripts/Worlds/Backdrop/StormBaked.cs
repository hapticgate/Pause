using UnityEngine;

// Storm's BAKED SITES (placement r1, user-approved 2026-11-28: all four layouts, every close-up picked). Six designed sites a layout --
// the refinery with its lightning-rod platform on a catwalk, the relay mast, a wreck sinking in a dark lane, the crashed gunship at the end
// of its torn furrow, a tug moored by cable to a buoy chain, a skimmer moored to another -- are PAINTED INTO the layout's ground tile
// (Backdrop3/v<n>/mid.png, 896 x 4096: graded toward the local deck, the clouds and vapour repainted round each hull), so none of those
// kinds is dealt as a sprite on these layouts (StormProps). The vortex and the lightning cell stay live: they turn and flash.
// What stays live of the sites is only the ANIMATED pixels of each prop's 8 approved frames -- red beacons, nav lights, strobes, windows,
// cyan intakes, the rods' arc, the cloud boiling round the gunship: Backdrop3/v<n>/overlays.png + .json (Art/Worlds/Storm/placement_r1~/
// pack_overlays.py). Each overlay's frames are split into up to four CHUNKS (the separate lit parts: a lamp at each end of a hull is two
// small crops, not one big empty box), each chunk frame cropped to its own pixels and centred on its rect; `dx, dy` is that centre's
// offset from the prop's centre (frame px, y down; an absent cell draws nothing). They are drawn
//   * PINNED to the ground: the frame's top-left at tile texel (x, y) x S - (px, py) screen px from the tile's top-left (S = 1080 x .98 /
//     896: the tile drawn at StormTuning.TileZoom), the mid tile's scroll, no parallax, no bob, no sway, repeated every tile period down
//     and in the tile's columns across;
//   * UNSCALED (one strip px = one screen px of the 1080 px view) and UNGRADED (no BackdropGrade, no variant lift: lamps stay bright),
//     alpha over the graded ground, just above it (the mid tile's order + 1: under the vapour, the ground plane, the aloft layer, the
//     weather and gameplay -- exactly where the painted hull is);
//   * at the prop's own frame times (StormPropsTuning.GroundMs[kind], StormPropsTuning.FrameAt), each overlay from its own random phase,
//     on the director's clock (scaled dt: a paused game is a still frame).
// Keep-outs: the json's `keepouts` (discs {x, y, r} in tile texels round each painted prop) and `boxes` (each site's painted window).
// The planner refuses any footprint touching one (GroundPlanner.KeepOut): no vortex, cell, landmark or launch site is placed on a painted
// site (the vortex: user rule). Nothing moving passes over a painted prop either: StormDirector.ClearOfPinned / StretchClear hold the
// discs like any pinned piece's box (fork bolts, debris, the aloft pieces' slide), and a strike comes down on the painted rods platform's
// tallest rod (FindMast), as it did on the live one.
// A layout is baked iff its overlays.json exists (data-driven); a layout without one deals its ground props as before.
public static class StormBaked
{
    public const string Atlas = "overlays";       // v<n>/overlays.png + .json (the sprites, the sites, the keep-outs)
    public const float TileW = 896f, TileH = 4096f, ScreenPx = 1080f;
    public const float S = ScreenPx * StormTuning.TileZoom / TileW;   // screen px per tile texel (1.18125)
    public const int Frames = 8;
    public const int Columns = 3;                 // copies across (the tile's own column and one each side); one row: a tile is ~2 views tall
    [System.Serializable] public class Overlay { public int i; public string kind, site; public float x, y, px, py; public int w, h, chunks; public float[] dx, dy; public int[] lit; }
    [System.Serializable] public class Disc { public int i; public string kind, site; public float x, y, r; }
    [System.Serializable] public class Box { public string site; public float x0, y0, w, h; }
    [System.Serializable] class Data { public Overlay[] overlays; public Disc[] keepouts; public Box[] boxes; }

    // The layout's baked data (false: a layout that deals its ground props).
    public static bool Load(string folder, out Overlay[] overlays, out Disc[] discs, out Box[] boxes)
    {
        overlays = new Overlay[0]; discs = new Disc[0]; boxes = new Box[0];
        var t = WorldArtPreload.Load<TextAsset>(folder + Atlas);
        if (t == null) return false;
        var d = JsonUtility.FromJson<Data>(t.text);
        if (d == null || d.overlays == null) return false;
        overlays = d.overlays;
        discs = d.keepouts ?? new Disc[0];
        boxes = d.boxes ?? new Box[0];
        return true;
    }

    // The ground kinds still dealt live on a baked layout: they turn and flash (every other ground kind is painted into the tile).
    public static bool Live(int kind) { return kind == StormPropsTuning.Vortex || kind == StormPropsTuning.Cell; }
    public static int Kind(string kind) { return System.Array.IndexOf(StormPropsTuning.Ground, kind); }
    public static string Cell(int overlay, int chunk, int frame) { return "ov" + overlay + "_" + chunk + "_" + frame.ToString("00"); }
}

public partial class StormDirector
{
    bool baked;
    BackdropPool overlayPool;
    StormBaked.Overlay[] overlayDefs = new StormBaked.Overlay[0];
    StormBaked.Disc[] discs = new StormBaked.Disc[0];
    StormBaked.Box[] bakedBoxes = new StormBaked.Box[0];
    int[] overlayKind = new int[0], overlayBase = new int[0];
    float[] overlayPhase = new float[0];
    Sprite[][] overlayCells = new Sprite[0][];                 // [overlay][chunk * 8 + frame] (null: nothing drawn that frame)
    BackdropPiece[] overlayPieces = new BackdropPiece[0];      // [overlayBase[o] + chunk * Columns + column]

    // A layout with its sites painted into the ground: only the vortex and the cell are dealt, the sites' overlays are live.
    public bool Baked => baked;
    public BackdropPool Overlays => overlayPool;
    public int OverlayCount => overlayDefs.Length;
    public StormBaked.Overlay OverlayDef(int o) { return overlayDefs[o]; }
    public int OverlayKind(int o) { return overlayKind[o]; }
    public Sprite OverlayCell(int o, int chunk, int frame) { return overlayCells[o][chunk * StormBaked.Frames + frame]; }
    public BackdropPiece OverlayPiece(int o, int chunk, int column) { return overlayPieces[overlayBase[o] + chunk * StormBaked.Columns + column]; }
    public float OverlayTime(int o) { return clock + overlayPhase[o]; }
    public int OverlayFrame(int o) { return StormPropsTuning.FrameAt(StormPropsTuning.GroundMs[overlayKind[o]], OverlayTime(o)); }
    public int KeepoutCount => discs.Length;
    public StormBaked.Disc[] KeepoutDiscs => discs;
    public StormBaked.Box[] KeepoutBoxes => bakedBoxes;
    // world units per screen px of the 1080 px view the overlays are drawn in (tile width / (896 x S))
    public float OverlayUnitsPerPx => planner != null && planner.Ready ? planner.Tile.TileWidth / (StormBaked.TileW * StormBaked.S) : 0f;

    // A tile texel (wrapped) as the ground point of the copy nearest the view: x (centre column), gy (tests, previews).
    public void TexelToGround(float tx, float ty, out float x, out double gy)
    {
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = (tx / StormBaked.TileW - .5f) * tw;
        double g0 = (1.0 - ty / StormBaked.TileH) * th - HalfH;
        gy = g0 + System.Math.Round((planner.Travel - g0) / th) * th;
    }

    // a ground box (centre x, gy; half-sizes rx, ry, world units) in tile texels: its centre and half-sizes
    void ToTexels(float x, double gy, float rx, float ry, out float tx, out float ty, out float hx, out float hy)
    {
        var uv = planner.UV(x, gy);
        tx = uv.x * StormBaked.TileW; ty = (1f - uv.y) * StormBaked.TileH;
        float k = StormBaked.TileW / Mathf.Max(.01f, planner.Tile.TileWidth);      // texels per world unit
        hx = rx * k; hy = ry * k;
    }

    static float Wrapped(float a, float b, float period) { float d = Mathf.Abs(a - b) % period; return Mathf.Min(d, period - d); }

    // the overlay a piece draws (null: not an overlay piece)
    int? OverlayPieceOf(BackdropPiece p)
    {
        int o = p.tier;
        if (o < 0 || o >= overlayDefs.Length) return null;
        int n = overlayDefs[o].chunks * StormBaked.Columns;
        for (int i = 0; i < n; i++) if (overlayPieces[overlayBase[o] + i] == p) return o;
        return null;
    }

    // Does a box touch a painted prop's disc? (`except`: an overlay piece whose own prop's disc does not count -- a strike on its rods)
    bool InDiscs(float tx, float ty, float hx, float hy, BackdropPiece except)
    {
        for (int i = 0; i < discs.Length; i++)
        {
            var d = discs[i];
            if (except != null && OverlayPieceOf(except) is int eo && overlayDefs[eo].x == d.x && overlayDefs[eo].y == d.y) continue;
            float dx = Mathf.Max(0f, Wrapped(tx, d.x, StormBaked.TileW) - hx), dy = Mathf.Max(0f, Wrapped(ty, d.y, StormBaked.TileH) - hy);
            if (dx * dx + dy * dy < d.r * d.r) return true;
        }
        return false;
    }

    // Does a box (centre x, gy; half-sizes rx, ry, world units) touch a painted site -- a prop's disc or the site's painted window?
    // (the planner's KeepOut: no vortex, cell, landmark or launch site is placed there)
    public bool InKeepout(float x, double gy, float rx, float ry)
    {
        if ((discs.Length == 0 && bakedBoxes.Length == 0) || planner == null || !planner.Ready) return false;
        float tx, ty, hx, hy;
        ToTexels(x, gy, rx, ry, out tx, out ty, out hx, out hy);
        if (InDiscs(tx, ty, hx, hy, null)) return true;
        for (int i = 0; i < bakedBoxes.Length; i++)
        {
            var b = bakedBoxes[i];
            float cx = b.x0 + b.w * .5f, cy = b.y0 + b.h * .5f;
            if (Wrapped(tx, cx, StormBaked.TileW) < b.w * .5f + hx && Wrapped(ty, cy, StormBaked.TileH) < b.h * .5f + hy) return true;
        }
        return false;
    }

    // A screen box (centre x, y; half-extents hx, hy, screen units) touches no painted prop (but `except`'s own): the moving pieces keep
    // clear of a painted prop by exactly the box they kept from the live one (StormDirector.PinnedHalf: its drawn width x its footprint
    // core x KeepK, x .8 tall), so fork bolts, debris, the aloft pieces' slide and a strike on the rods pass them as before (ClearOfPinned,
    // StretchClear). (The placement keep-out, InKeepout, is the wider disc + site window.)
    public bool ClearOfBaked(float x, float y, float hx, float hy, BackdropPiece except = null)
    {
        if (overlayDefs.Length == 0 || planner == null || !planner.Ready) return true;
        float tx, ty, kx, ky;
        ToTexels(x, planner.GroundY(y), hx, hy, out tx, out ty, out kx, out ky);
        int skip = except != null && OverlayPieceOf(except) is int eo ? eo : -1;
        for (int o = 0; o < overlayDefs.Length; o++)
        {
            if (o == skip) continue;
            var d = overlayDefs[o];
            int k = overlayKind[o];
            float h = d.w / StormBaked.S * Mathf.Max(StormPropsTuning.GroundCore[k], GroundPlanner.MinCore) * StormPropsTuning.KeepK[k];   // texels
            if (Wrapped(tx, d.x, StormBaked.TileW) < kx + h && Wrapped(ty, d.y, StormBaked.TileH) < ky + h * .8f) return false;
        }
        return true;
    }

    // Called from BuildProps: a baked layout loads its overlays and keep-outs (false: it deals its ground props).
    bool BuildBaked()
    {
        string folder = BackdropCatalog.TileFolder("Storm", set.Variant);
        baked = planner.Ready && StormBaked.Load(folder, out overlayDefs, out discs, out bakedBoxes);
        if (!baked) { overlayDefs = new StormBaked.Overlay[0]; discs = new StormBaked.Disc[0]; bakedBoxes = new StormBaked.Box[0]; return false; }
        planner.KeepOut = InKeepout;
        var art = set.VariantAtlas(StormBaked.Atlas);
        int n = overlayDefs.Length, pieces = 0;
        overlayCells = new Sprite[n][];
        overlayPhase = new float[n];
        overlayKind = new int[n];
        overlayBase = new int[n];
        for (int o = 0; o < n; o++)
        {
            var def = overlayDefs[o];
            int kd = StormBaked.Kind(def.kind);
            overlayKind[o] = kd >= 0 ? kd : 0;
            int chunks = Mathf.Max(0, def.chunks);
            if (def.dx == null || def.dy == null || def.dx.Length < chunks * StormBaked.Frames || def.dy.Length < chunks * StormBaked.Frames) chunks = def.chunks = 0;
            overlayCells[o] = new Sprite[chunks * StormBaked.Frames];
            for (int c = 0; c < chunks; c++)
                for (int f = 0; f < StormBaked.Frames; f++)
                    overlayCells[o][c * StormBaked.Frames + f] = art != null ? art.Get(StormBaked.Cell(def.i, c, f)) : null;
            overlayPhase[o] = PRand(0f, StormPropsTuning.CycleMs(StormPropsTuning.GroundMs[overlayKind[o]]) / 1000f);   // its own phase, never shared
            overlayBase[o] = pieces;
            pieces += chunks * StormBaked.Columns;
        }
        overlayPieces = new BackdropPiece[pieces];
        if (pieces == 0) return true;
        // just above the mid tile (its order + 1): where the painted hull is
        overlayPool = Pool("ground", pieces, false, set.Spec.Order("mid") + 1 - set.Spec.Order("ground"));
        for (int o = 0; o < n; o++)
            for (int c = 0; c < overlayDefs[o].chunks; c++)
                for (int col = 0; col < StormBaked.Columns; col++)
                {
                    var p = overlayPool.Spawn();
                    overlayPieces[overlayBase[o] + c * StormBaked.Columns + col] = p;
                    if (p == null) continue;
                    p.rate = set.Spec.Rate("ground");
                    p.color = Color.white;
                    p.kind = overlayKind[o];
                    p.tier = o;                                   // its overlay (InDiscs' `except`)
                    p.footprint = -1;
                    p.body.localScale = Vector3.one;
                    p.body.localRotation = Quaternion.identity;
                    p.sr.sprite = null;
                }
        // (every piece is taken before any is hidden: Spawn hands out the first idle one)
        foreach (var p in overlayPieces) if (p != null) p.Show(false);
        return true;
    }

    // Each frame: the overlays ride the ground (their ground coordinate is constant), the copy nearest the view, in the tile's columns.
    void StepBaked()
    {
        if (overlayPieces.Length == 0 || !planner.Ready) return;
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        double travel = planner.Travel;
        float u = OverlayUnitsPerPx;
        float k = u * BackdropAtlas.PixelsPerUnit;                 // the cells are 100 px a unit: one strip px is one screen px
        float inv = 1f / BackdropAtlas.PixelsPerUnit;              // strip px -> the root's local units
        for (int o = 0; o < overlayDefs.Length; o++)
        {
            var def = overlayDefs[o];
            int frame = OverlayFrame(o);
            float x0 = (def.x / StormBaked.TileW - .5f) * tw;
            double g0 = (1.0 - def.y / StormBaked.TileH) * th - HalfH;
            double gy = g0 + System.Math.Round((travel - g0) / th) * th;
            float y = (float)(gy - travel);
            float reach = Mathf.Max(def.w, def.h) * u;
            for (int c = 0; c < def.chunks; c++)
            {
                var cell = overlayCells[o][c * StormBaked.Frames + frame];
                int at = c * StormBaked.Frames + frame;
                for (int col = 0; col < StormBaked.Columns; col++)
                {
                    var p = overlayPieces[overlayBase[o] + c * StormBaked.Columns + col];
                    if (p == null) continue;
                    float x = x0 + (col - 1) * tw;
                    bool vis = y > -HalfH - reach && y < HalfH + reach && Mathf.Abs(x) < HalfW + reach;
                    if (!vis) { if (p.active) p.Show(false); continue; }
                    if (!p.active) p.Show(true);
                    p.gy = gy; p.x = x; p.y = y; p.size = def.w * u;
                    p.root.localScale = new Vector3(k, k, 1f);
                    Place(p);
                    // the chunk's crop centre, offset from the prop's centre (the root: the site point every chunk of the prop shares)
                    var lp = new Vector3(def.dx[at] * inv, -def.dy[at] * inv, 0f);
                    if (p.body.localPosition != lp) p.body.localPosition = lp;
                    if (p.sr.sprite != cell) p.sr.sprite = cell;
                    p.sr.color = new Color(1f, 1f, 1f, set.Alpha);
                }
            }
        }
    }

    // The painted rods platform's piece in view where a strike would read (its root is the prop's centre, its size the drawn cell's
    // width), else null: FindMast's baked half.
    BackdropPiece BakedMast()
    {
        for (int o = 0; o < overlayDefs.Length; o++)
        {
            if (overlayKind[o] != StormPropsTuning.Rods || overlayDefs[o].chunks <= 0) continue;
            for (int col = 0; col < StormBaked.Columns; col++)
            {
                var p = overlayPieces[overlayBase[o] + col];
                if (p == null || !p.active) continue;
                if (p.y > HalfH * .75f || p.y < -HalfH * .55f || Mathf.Abs(p.x) > HalfW) continue;
                return p;
            }
        }
        return null;
    }
}
