using UnityEngine;

// Tide's BAKED PROPS (placement r3, user-approved 2026-11-28: "starting to look good"), every layout whose ground set carries the
// baked data (Backdrop3/v<n>/overlays.json: today v1 - v4; v2 - v4 sit on PROVISIONAL grounds, so a re-bake is a file swap and a re-run
// of Art/Worlds/Tide/placement_r3~/pack_overlays.py, no code change). The static props -- villages with their piers and docks, farms,
// moored freighters and buoy chains, lighthouses, platforms, turbine fields, wrecks, atolls, cliffs and stacks -- are PAINTED INTO the
// layout's ground tile (Backdrop3/v<n>/mid.png), so none is dealt (TideProps deals only the marine life on these layouts).
// What stays live is only the ANIMATED pixels of each prop's 8 approved frames -- lamps and windows, smoke, flares, the buoys' lights,
// the turbines' blades: Backdrop3/v<n>/overlays.png + .json, every frame cropped to its own pixels and packed (a BackdropAtlas:
// ov<i>_00..07, each pivoted on its site point), the json's `overlays` naming each site's tile texel. They are drawn
//   * PINNED to the ground: the frame's top-left at tile texel (x, y) x S - (px, py) screen px from the tile's top-left (S = 1080 x
//     TileZoom / the tile's width), the mid tile's scroll, no parallax, no bob, repeated every tile period (the tile's own height,
//     from the json) and in the tile's columns;
//   * UNSCALED (one strip px = one screen px of the 1080 px view) and UNGRADED (no BackdropGrade, no variant lift, no night tint:
//     lamps stay bright), alpha over the graded ground, just above it (the mid layer's order + 1: under the flow strip, the crests,
//     the pieces, the sites, the weather and gameplay -- where the prop's painted body lies);
//   * each at its KIND's frame time (TidePropsTuning: props.json frameMs, as the props were), from its own random phase, advanced by
//     the scaled dt (a paused game is a still frame).
// Keep-outs: the json's `keepouts`, discs {x, y, r} in tile texels. The planner refuses any footprint touching one (GroundPlanner.KeepOut)
// and TouchesProp sees them, so no piece, cluster, pipe run, launch site, ocean crest, smoke pall or live whale / manta is ever placed on
// (or drifts over) a painted prop.
public static class TideBaked
{
    public const string Atlas = "overlays";       // v<n>/overlays.png + .json (the sprites, the sites, the keep-outs)
    public const float ScreenPx = 1080f;
    public const int Frames = 8;
    [System.Serializable] public class Overlay { public int i; public string kind; public float x, y, px, py; public int w, h, ms; public int[] lit; }
    [System.Serializable] public class Disc { public int i; public string kind; public float x, y, r; }
    [System.Serializable] public class Data { public Overlay[] overlays; public Disc[] keepouts; public float tileW, tileH; public int frames; }

    // The layout's baked data (false: a layout that deals its props).
    public static bool Load(string folder, out Data data)
    {
        data = null;
        var t = WorldArtPreload.Load<TextAsset>(folder + Atlas);
        if (t == null) return false;
        data = JsonUtility.FromJson<Data>(t.text);
        if (data == null || data.overlays == null || data.tileW <= 0f || data.tileH <= 0f) { data = null; return false; }
        if (data.keepouts == null) data.keepouts = new Disc[0];
        return true;
    }

    // screen px per tile texel for a tile `tileW` texels wide (1.18125 for the 896 px grounds)
    public static float S(float tileW) { return ScreenPx * TideTuning.TileZoom / tileW; }

    // an overlay's frame time: its kind's (TideProps' table, = props.json frameMs), the json's for a kind the table does not know
    public static int FrameMs(Overlay o)
    {
        int k = TidePropsTuning.IndexOf(o.kind);
        return k >= 0 ? TidePropsTuning.Kinds[k].ms : Mathf.Max(1, o.ms);
    }
}

public partial class TideDirector
{
    bool baked;
    TideBaked.Data bakedData;
    BackdropPool overlayPool;
    TideBaked.Overlay[] overlayDefs = new TideBaked.Overlay[0];
    TideBaked.Disc[] discs = new TideBaked.Disc[0];
    Sprite[][] overlayFrames = new Sprite[0][];
    float[] overlayPhase = new float[0];
    int[] overlayMs = new int[0];
    BackdropPiece[] overlayPieces = new BackdropPiece[0];     // [overlay * 6 + column * 2 + slot]

    // A layout with its props painted into the ground: no static prop is dealt, only the overlays and the marine life are live.
    public bool Baked => baked;
    public BackdropPool Overlays => overlayPool;
    public int OverlayCount => overlayDefs.Length;
    public TideBaked.Overlay OverlayDef(int o) { return overlayDefs[o]; }
    public Sprite[] OverlayFrames(int o) { return overlayFrames[o]; }
    public int OverlayMs(int o) { return overlayMs[o]; }
    public BackdropPiece OverlayPiece(int o, int copy) { return overlayPieces[o * 6 + copy]; }
    public int OverlayFrame(int o) { return Mathf.FloorToInt((clock + overlayPhase[o]) * 1000f / overlayMs[o]) % TideBaked.Frames; }
    public int KeepoutCount => discs.Length;
    public TideBaked.Disc[] KeepoutDiscs => discs;
    public float BakedTileW => bakedData != null ? bakedData.tileW : 0f;
    public float BakedTileH => bakedData != null ? bakedData.tileH : 0f;
    public float BakedS => bakedData != null ? TideBaked.S(bakedData.tileW) : 0f;
    // world units per screen px of the 1080 px view the overlays are drawn in (tile width / (tile texels x S))
    public float OverlayUnitsPerPx => baked && planner != null && planner.Ready ? planner.Tile.TileWidth / (bakedData.tileW * BakedS) : 0f;

    // A tile texel (wrapped) as the ground point of the copy nearest the view: x (centre column), gy (tests, previews).
    public void TexelToGround(float tx, float ty, out float x, out double gy)
    {
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = (tx / bakedData.tileW - .5f) * tw;
        double g0 = (1.0 - ty / bakedData.tileH) * th - HalfH;
        gy = g0 + System.Math.Round((planner.Travel - g0) / th) * th;
    }

    // Does a box (centre x, gy; half-sizes rx, ry, world units) touch a baked prop's keep-out disc? (the planner's KeepOut, TouchesProp)
    public bool InKeepout(float x, double gy, float rx, float ry)
    {
        if (discs.Length == 0 || planner == null || !planner.Ready) return false;
        float TW = bakedData.tileW, TH = bakedData.tileH;
        var uv = planner.UV(x, gy);
        float tx = uv.x * TW, ty = (1f - uv.y) * TH;
        float k = TW / Mathf.Max(.01f, planner.Tile.TileWidth);      // texels per world unit
        float hx = rx * k, hy = ry * k;
        for (int i = 0; i < discs.Length; i++)
        {
            var d = discs[i];
            float dx = Mathf.Abs(tx - d.x); dx = Mathf.Min(dx, TW - dx);
            float dy = Mathf.Abs(ty - d.y); dy = Mathf.Min(dy, TH - dy);
            dx = Mathf.Max(0f, dx - hx); dy = Mathf.Max(0f, dy - hy);
            if (dx * dx + dy * dy < d.r * d.r) return true;
        }
        return false;
    }

    // Called from BuildProps before anything is dealt: a baked layout loads its overlays and keep-outs (false: it deals its props).
    bool BuildBaked()
    {
        baked = TideBaked.Load(BackdropCatalog.TileFolder("Tide", set.Variant), out bakedData);
        if (!baked) return false;
        overlayDefs = bakedData.overlays;
        discs = bakedData.keepouts;
        planner.KeepOut = InKeepout;
        var art = overlayDefs.Length > 0 ? set.VariantAtlas(TideBaked.Atlas) : null;
        int n = overlayDefs.Length;
        overlayFrames = new Sprite[n][];
        overlayPhase = new float[n];
        overlayMs = new int[n];
        overlayPieces = new BackdropPiece[n * 6];
        for (int o = 0; o < n; o++)
        {
            var f = art != null ? art.Frames("ov" + overlayDefs[o].i) : new Sprite[0];
            overlayFrames[o] = f.Length == TideBaked.Frames ? f : new Sprite[0];
            overlayMs[o] = TideBaked.FrameMs(overlayDefs[o]);
            overlayPhase[o] = PRand(0f, TideBaked.Frames * overlayMs[o] / 1000f);   // its own phase, never shared
        }
        if (n == 0) return true;
        int order = set.Spec.Order("mid") + 1 - set.Spec.Order(TidePropsTuning.Layer);   // just above the mid tile
        overlayPool = Pool(TidePropsTuning.Layer, n * 6, false, order);
        for (int i = 0; i < overlayPieces.Length; i++)
        {
            var p = overlayPool.Spawn();
            overlayPieces[i] = p;
            if (p == null) continue;
            p.rate = set.Spec.Rate(TidePropsTuning.Layer);
            p.color = Color.white;
            var fr = overlayFrames[i / 6];
            if (fr.Length > 0) p.sr.sprite = fr[0];
        }
        // (every piece is taken before any is hidden: Spawn hands out the first idle one)
        foreach (var p in overlayPieces) if (p != null) p.Show(false);
        return true;
    }

    // Each frame: the overlays ride the ground (their ground coordinate is constant), repeated every tile height and in the tile's columns.
    void StepBaked()
    {
        if (overlayDefs.Length == 0 || overlayPool == null || !planner.Ready) return;
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        double travel = planner.Travel;
        float u = OverlayUnitsPerPx;
        float k = u * BackdropAtlas.PixelsPerUnit;                 // the cells are 100 px a unit: one strip px is one screen px
        for (int o = 0; o < overlayDefs.Length; o++)
        {
            var def = overlayDefs[o];
            var fr = overlayFrames[o];
            if (fr.Length == 0) continue;
            int frame = OverlayFrame(o);
            float x0 = (def.x / bakedData.tileW - .5f) * tw;
            double g0 = (1.0 - def.y / bakedData.tileH) * th - HalfH;
            float reach = Mathf.Max(def.w, def.h) * u;
            for (int c = 0; c < 3; c++)
                for (int s = 0; s < 2; s++)
                {
                    var p = overlayPieces[o * 6 + c * 2 + s];
                    if (p == null) continue;
                    double row = System.Math.Ceiling((travel - HalfH - reach - g0) / th) + s;
                    double gy = g0 + row * th;
                    float y = (float)(gy - travel);
                    float x = x0 + (c - 1) * tw;
                    bool vis = y > -HalfH - reach && y < HalfH + reach && Mathf.Abs(x) < HalfW + reach;
                    if (!vis) { if (p.active) p.Show(false); continue; }
                    if (!p.active) p.Show(true);
                    p.gy = gy; p.x = x; p.y = y; p.size = def.w * u;
                    p.root.localScale = new Vector3(k, k, 1f);
                    Place(p);
                    if (p.sr.sprite != fr[frame]) p.sr.sprite = fr[frame];
                    p.sr.color = new Color(1f, 1f, 1f, set.Alpha);
                }
        }
    }
}
