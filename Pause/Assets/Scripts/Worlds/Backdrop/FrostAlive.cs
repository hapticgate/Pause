using UnityEngine;

// Frost's ALIVE overlays (2026-11-30, the story loops' alive pass; user: "the maps feel really alive ... if any other maps need that level of
// love, give it to them"): a layout whose ground set carries Backdrop3/v<n>/overlays.png + .json (today v2 "Port Halvard", drawn by
// Art/Worlds/Frost/backdrop_story_v2~/alive.py) gets the live, animated pixels its story names at the painted spots -- the town's and the
// hamlet's chimney smoke, the fish camp's stoves and the steam off its holes, the cannery's steam, trawlers and a truck idling, the
// icebreaker's funnel and the brash ice moving in the channel, the cranes', the depot's and the radar post's red lamps, the lighthouse's
// turning beam, gulls over the fish quay. The painted lamps keep glowing in code beside them (FrostGroundLights).
// The json is a BackdropAtlas manifest (sprites ov<i>_00..07, each pivoted on its site point) plus per overlay its tile texel (x, y), its
// frame's pivot (px, py) and size (w, h, screen px), its lit box and its own frame time (ms: slow beacons, a slow beam, smoke at a still-air
// pace; nothing swings by more than a step faster than FrostGroundLightsTuning.MaxHz). Every copy of an overlay is drawn
//   * PINNED to the mid tile (the tile's own scroll, BackdropTile.travel, in the tile's columns and every tile period, as the ground lights
//     are), on the ground plane (BackdropSet.AddToGround: it scales with the altitude);
//   * UNSCALED (one strip px = one screen px of the 1080 px view at the cruise altitude) and UNGRADED (the strips are drawn in the drawn
//     ground's colours), at the set's alpha, just above the ground lights (Order("flow") + 2): smoke drifts over a lamp, not under it;
//   * each overlay copy on its own phase (a hash of the overlay and the copy: nothing pulses in step), advanced by the scaled dt (a paused game
//     is a still frame). A fixed pool, nothing allocated per frame.
public sealed class FrostAlive
{
    public const string Atlas = "overlays";
    public const int Frames = 8, Pool = 96;
    [System.Serializable] public class Overlay { public int i; public string kind; public float x, y, px, py; public int w, h, ms; public int[] lit; }
    // KEEP-OUTS (2026-11-30, the wild loops): the json's `keepouts`, discs {i, kind, x, y, r} in tile texels (TideBaked's schema) round every
    // alive overlay's spot -- a seal haul-out, the bears, the walrus, the birds -- so nothing dealt (a launch pad, a creature, a ground cannon,
    // a landmark, a designed site) ever stands on one (FrostDirector: the planner's KeepOut and GroundTaken).
    [System.Serializable] public class Disc { public int i; public string kind; public float x, y, r; }
    [System.Serializable] class Data { public Overlay[] overlays; public Disc[] keepouts; public float tileW, tileH, S; }

    readonly BackdropSet set;
    readonly BackdropTile tile;
    readonly Transform root;
    readonly Overlay[] defs = new Overlay[0];
    readonly Sprite[][] frames = new Sprite[0][];
    readonly SpriteRenderer[] pool = new SpriteRenderer[0];
    readonly int[] slotOverlay = new int[0];
    readonly Disc[] discs = new Disc[0];
    readonly float tileW = 896f, tileH = 4096f, S = 1.18125f;
    float clock;

    public int Count => defs.Length;
    public int KeepoutCount => discs.Length;
    public Disc[] KeepoutDiscs => discs;
    public Overlay Def(int o) { return defs[o]; }
    public Sprite[] FramesOf(int o) { return frames[o]; }
    public int Live { get; private set; }
    public int Overflow { get; private set; }
    public int Capacity => pool.Length;
    public float Clock => clock;
    public Transform Root => root;
    public float TileTexelsW => tileW;
    public float TileTexelsH => tileH;
    // world units (set-root local, before the altitude's ground scale) per strip px
    public float UnitsPerPx => tile != null && tileW > 0f ? tile.TileWidth / (tileW * S) : 0f;

    public FrostAlive(BackdropSet set, BackdropTile tile, int variant, int order)
    {
        this.set = set;
        this.tile = tile;
        if (variant <= 0 || tile == null) return;
        var t = WorldArtPreload.Load<TextAsset>(BackdropCatalog.TileFolder("Frost", variant) + Atlas);
        var data = t != null ? JsonUtility.FromJson<Data>(t.text) : null;
        if (data == null) return;
        if (data.tileW > 0f) tileW = data.tileW;
        if (data.tileH > 0f) tileH = data.tileH;
        if (data.S > 0f) S = data.S;
        if (data.keepouts != null) discs = data.keepouts;     // (held even when the strips are missing: the ground still keeps clear)
        if (data.overlays == null || data.overlays.Length == 0) return;
        var art = set.VariantAtlas(Atlas);
        if (art == null) return;
        defs = data.overlays;
        frames = new Sprite[defs.Length][];
        for (int o = 0; o < defs.Length; o++)
        {
            var f = art.Frames("ov" + defs[o].i);
            frames[o] = f.Length == Frames ? f : new Sprite[0];
            if (defs[o].ms <= 0) defs[o].ms = 125;
        }
        root = new GameObject("AliveOverlays").transform;
        root.SetParent(set.Root, false);
        root.localPosition = new Vector3(0f, 0f, set.DepthZ("flow") - .002f);
        set.AddToGround(root);
        pool = new SpriteRenderer[Pool];
        slotOverlay = new int[Pool];
        for (int i = 0; i < Pool; i++)
        {
            var go = new GameObject("alive");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            sr.enabled = false;
            pool[i] = sr;
            slotOverlay[i] = -1;
        }
    }

    // The frame overlay o's copy (tile row K, column c) shows at time t.
    public int FrameAt(int o, long K, int c, float t)
    {
        float phase = (Hash((uint)o * 2654435761u ^ Hash((uint)K * 73856093u ^ (uint)c * 19349663u)) & 0xffff) / 65536f * Frames;
        return (int)Mathf.Repeat(Mathf.Floor(t * 1000f / defs[o].ms + phase), Frames);
    }

    public void Step(float dt)
    {
        clock += dt;
        if (pool.Length == 0 || tile.TileHeight <= 0f) return;
        float w = tile.TileWidth, h = tile.TileHeight;
        float halfW = set.HalfWidth, halfH = set.HalfHeight;
        float u = UnitsPerPx, k = u * BackdropAtlas.PixelsPerUnit;
        double travel = tile.travel;
        int cMax = Mathf.CeilToInt(halfW / w) + 1;
        Color col = new Color(1f, 1f, 1f, set.Alpha);
        int used = 0, over = 0;
        for (int o = 0; o < defs.Length; o++)
        {
            var fr = frames[o];
            if (fr.Length == 0) continue;
            var d = defs[o];
            float reach = Mathf.Max(d.w, d.h) * u;
            float tu = d.x / tileW, tv = 1f - d.y / tileH;
            // rows: y = -V/2 + (v + K) h - travel (the ground lights' placement)
            long k0 = (long)System.Math.Ceiling((travel - reach) / h - tv);
            long k1 = (long)System.Math.Floor((travel + 2.0 * halfH + reach) / h - tv);
            for (long K = k0; K <= k1; K++)
            {
                float y = (float)(-halfH + (tv + K) * h - travel);
                for (int c = -cMax; c <= cMax; c++)
                {
                    float x = (tu - .5f + c) * w;
                    if (x < -halfW - reach || x > halfW + reach) continue;
                    if (used >= pool.Length) { over++; continue; }
                    var sr = pool[used];
                    slotOverlay[used] = o;
                    used++;
                    var tr = sr.transform;
                    tr.localPosition = new Vector3(x, y, 0f);
                    tr.localScale = new Vector3(k, k, 1f);
                    var s = fr[FrameAt(o, K, c, clock)];
                    if (sr.sprite != s) sr.sprite = s;
                    sr.color = col;
                    if (!sr.enabled) sr.enabled = true;
                }
            }
        }
        for (int i = used; i < pool.Length; i++)
        {
            slotOverlay[i] = -1;
            if (pool[i].enabled) pool[i].enabled = false;
        }
        Live = used;
        Overflow = over;
    }

    // Does a ground box (centre x, gy; half-sizes rx, ry, world units, set-root local) touch a keep-out disc on any copy of the tile? (the
    // ground wraps across and down: planner.UV folds the box's centre onto the tile, as FrostSites.InSiteKeepout / TideBaked.InKeepout do)
    public bool InKeepout(GroundPlanner planner, float x, double gy, float rx, float ry)
    {
        if (discs.Length == 0 || planner == null || !planner.Ready || tile == null || tile.TileWidth <= 0f) return false;
        var uv = planner.UV(x, gy);
        float tx = uv.x * tileW, ty = (1f - uv.y) * tileH;
        float k = tileW / tile.TileWidth;       // texels per world unit
        float hx = rx * k, hy = ry * k;
        for (int i = 0; i < discs.Length; i++)
        {
            var d = discs[i];
            float dx = Mathf.Abs(tx - d.x); dx = Mathf.Min(dx, tileW - dx);
            float dy = Mathf.Abs(ty - d.y); dy = Mathf.Min(dy, tileH - dy);
            dx = Mathf.Max(0f, dx - hx); dy = Mathf.Max(0f, dy - hy);
            if (dx * dx + dy * dy < d.r * d.r) return true;
        }
        return false;
    }

    // Renderer i this frame: the overlay it shows (-1 none) and the renderer.
    public int Probe(int i, out SpriteRenderer sr)
    {
        sr = i >= 0 && i < pool.Length ? pool[i] : null;
        return sr != null ? slotOverlay[i] : -1;
    }

    static uint Hash(uint x)
    {
        x ^= x >> 16; x *= 0x7feb352du;
        x ^= x >> 15; x *= 0x846ca68bu;
        x ^= x >> 16;
        return x;
    }
}
