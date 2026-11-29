using UnityEngine;

// Ember's BAKED PROPS (placement r4 + the r5 wrap-seam fixes, user-approved 2026-11-28: "much better blending ... install, make sure live
// smokes and things are installed correctly"), layouts v1 - v3; v4 since 2026-11-28 (the user's pick: the ORIGINAL layout 4 painting, "blend in
// the props into that where it makes sense and only some of them"). The static props -- plant, foundry, domes, bunker, quarry, rig, ore train,
// stilts, crawler, springs, the volcano, the crashed starship -- are PAINTED INTO the layout's ground tile (Backdrop3/v<n>/mid.png, 896 x
// 4096: the placement lead baked the approved art into the ground with the ground's own light, lava ramp and edge, then darkened the lane
// for the gameplay guard), so no prop sprite is placed and nothing is scattered (EmberProps deals nothing on these layouts).
// What stays live is only the ANIMATED pixels of each prop's 8 approved frames -- smoke and steam plumes, lamps and windows, the plant's
// and foundry's fire, flare stacks, the crater's glow, the springs' steam: Backdrop3/v<n>/overlays.png + .json, every frame cropped to its
// own pixels and packed (a BackdropAtlas: ov<i>_00..07, each pivoted on its site point), the json's `overlays` naming each site's tile
// texel. They are drawn
//   * PINNED to the ground: the frame's top-left at tile texel (x, y) x S - (px, py) screen px from the tile's top-left (S = 1080 x .98 / 896:
//     the r1 tile drawn at TileZoom), the mid tile's scroll, no parallax, no bob, repeated every tile period and in the tile's columns;
//   * UNSCALED (one strip px = one screen px of the 1080 px view) and UNGRADED (no BackdropGrade, no variant lift: lamps stay bright), alpha
//     over the graded ground, just above it (the mid layer's order + 1, under the eruptions, sites, weather and gameplay);
//   * at FrameMs 125 (8 frames: a 1 s loop), each overlay from its own random phase, advanced by the scaled dt (a paused game is a still frame).
// Keep-outs: the json's `keepouts`, discs {x, y, r} in tile texels (r = 1.25 x half the prop's drawn size). The planner refuses any footprint
// touching one (GroundPlanner.KeepOut), so no eruption, ash pall, coal bed, flare stack or launch site is ever placed on a painted prop.
// v4 is the original master painting at its own 896 x 1792 (drawn at the same TileZoom, so it reads closer than v1 - v3: the user's choice),
// with three props baked in (geoplant, domes, miningrig); its json carries `tileH` 1792 (absent = 896 x 4096), so the overlays, the keep-outs
// and the texel <-> ground mapping use the layout's own tile height. No Ember layout scatters props any more.
public static class EmberBaked
{
    public const string Atlas = "overlays";       // v<n>/overlays.png + .json (the sprites, the sites, the keep-outs)
    public const float TileW = 896f, TileH = 4096f, ScreenPx = 1080f;
    public const float S = ScreenPx * EmberTuning.TileZoom / TileW;   // screen px per tile texel (1.18125)
    public const int Frames = 8, FrameMs = 125;
    public const int OrderOffset = -9;            // on the "ground" layer (mid's order + 10): mid + 1
    [System.Serializable] public class Overlay { public int i; public string kind; public float x, y, px, py; public int w, h; public int[] lit; }
    [System.Serializable] public class Disc { public int i; public string kind; public float x, y, r; }
    [System.Serializable] class Data { public Overlay[] overlays; public Disc[] keepouts; public int frameMs, frames; public float tileH; }

    // The layout's baked data (null: a layout with scattered props).
    public static bool Load(string folder, out Overlay[] overlays, out Disc[] discs) { return Load(folder, out overlays, out discs, out _); }

    // ... and its tile height in texels (the json's tileH; TileH when absent)
    public static bool Load(string folder, out Overlay[] overlays, out Disc[] discs, out float tileH)
    {
        overlays = new Overlay[0]; discs = new Disc[0]; tileH = TileH;
        var t = WorldArtPreload.Load<TextAsset>(folder + Atlas);
        if (t == null) return false;
        var d = JsonUtility.FromJson<Data>(t.text);
        if (d == null || d.overlays == null) return false;
        overlays = d.overlays;
        discs = d.keepouts ?? new Disc[0];
        if (d.tileH > 0f) tileH = d.tileH;
        return true;
    }

    // distance between two tile texels with the tile's wrap in both axes
    public static float Dist(float x0, float y0, float x1, float y1, float tileH = TileH)
    {
        float dx = Mathf.Abs(x0 - x1), dy = Mathf.Abs(y0 - y1);
        dx = Mathf.Min(dx, TileW - dx); dy = Mathf.Min(dy, tileH - dy);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }
}

public partial class EmberDirector
{
    bool baked;
    float bakedTileH = EmberBaked.TileH;   // the baked layout's tile height in texels (v4: 1792)
    BackdropPool overlayPool;
    EmberBaked.Overlay[] overlayDefs = new EmberBaked.Overlay[0];
    EmberBaked.Disc[] discs = new EmberBaked.Disc[0];
    Sprite[][] overlayFrames = new Sprite[0][];
    float[] overlayPhase = new float[0];
    BackdropPiece[] overlayPieces = new BackdropPiece[0];     // [overlay * 6 + column * 2 + slot]

    // A layout with its props painted into the ground (v1 - v4): nothing is scattered, only the overlays are live.
    public bool Baked => baked;
    public float BakedTileH => bakedTileH;
    public BackdropPool Overlays => overlayPool;
    public int OverlayCount => overlayDefs.Length;
    public EmberBaked.Overlay OverlayDef(int o) { return overlayDefs[o]; }
    public Sprite[] OverlayFrames(int o) { return overlayFrames[o]; }
    public BackdropPiece OverlayPiece(int o, int copy) { return overlayPieces[o * 6 + copy]; }
    public int OverlayFrame(int o) { return Mathf.FloorToInt((clock + overlayPhase[o]) * 1000f / EmberBaked.FrameMs) % EmberBaked.Frames; }
    public int KeepoutCount => discs.Length;
    public EmberBaked.Disc[] KeepoutDiscs => discs;
    // world units per screen px of the 1080 px view the overlays are drawn in (tile width / (896 x S))
    public float OverlayUnitsPerPx => planner != null && planner.Ready ? planner.Tile.TileWidth / (EmberBaked.TileW * EmberBaked.S) : 0f;

    // A tile texel (wrapped) as the ground point of the copy nearest the view: x (centre column), gy (tests, previews).
    public void TexelToGround(float tx, float ty, out float x, out double gy)
    {
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = (tx / EmberBaked.TileW - .5f) * tw;
        double g0 = (1.0 - ty / bakedTileH) * th - HalfH;
        gy = g0 + System.Math.Round((planner.Travel - g0) / th) * th;
    }

    // Does a box (centre x, gy; half-sizes rx, ry, world units) touch a baked prop's keep-out disc? (the planner's KeepOut, Put, palls)
    public bool InKeepout(float x, double gy, float rx, float ry)
    {
        if (discs.Length == 0 || planner == null || !planner.Ready) return false;
        var uv = planner.UV(x, gy);
        float tx = uv.x * EmberBaked.TileW, ty = (1f - uv.y) * bakedTileH;
        float k = EmberBaked.TileW / Mathf.Max(.01f, planner.Tile.TileWidth);      // texels per world unit
        float hx = rx * k, hy = ry * k;
        for (int i = 0; i < discs.Length; i++)
        {
            var d = discs[i];
            float dx = Mathf.Abs(tx - d.x); dx = Mathf.Min(dx, EmberBaked.TileW - dx);
            float dy = Mathf.Abs(ty - d.y); dy = Mathf.Min(dy, bakedTileH - dy);
            dx = Mathf.Max(0f, dx - hx); dy = Mathf.Max(0f, dy - hy);
            if (dx * dx + dy * dy < d.r * d.r) return true;
        }
        return false;
    }

    // Called from BuildProps before anything is dealt: a baked layout loads its overlays and keep-outs (false: scattered props).
    bool BuildBaked()
    {
        string folder = BackdropCatalog.TileFolder("Ember", set.Variant);
        baked = EmberBaked.Load(folder, out overlayDefs, out discs, out bakedTileH);
        if (!baked) return false;
        planner.KeepOut = InKeepout;
        var art = set.VariantAtlas(EmberBaked.Atlas);
        int n = overlayDefs.Length;
        overlayFrames = new Sprite[n][];
        overlayPhase = new float[n];
        overlayPieces = new BackdropPiece[n * 6];
        for (int o = 0; o < n; o++)
        {
            var f = art != null ? art.Frames("ov" + overlayDefs[o].i) : new Sprite[0];
            overlayFrames[o] = f.Length == EmberBaked.Frames ? f : new Sprite[0];
            overlayPhase[o] = PRand(0f, EmberBaked.Frames * EmberBaked.FrameMs / 1000f);   // its own phase, never shared
        }
        if (n == 0) return true;
        overlayPool = Pool(EmberPropsTuning.Layer, n * 6, false, EmberBaked.OrderOffset);
        for (int i = 0; i < overlayPieces.Length; i++)
        {
            var p = overlayPool.Spawn();
            overlayPieces[i] = p;
            if (p == null) continue;
            p.rate = set.Spec.Rate(EmberPropsTuning.Layer);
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
            float x0 = (def.x / EmberBaked.TileW - .5f) * tw;
            double g0 = (1.0 - def.y / bakedTileH) * th - HalfH;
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
