using UnityEngine;

// Verdant's LIVE BEASTS (missing props r1, user-approved 2026-11-28: "approve just animate them to move around"): the herd of a layout's glade
// (v1 / v2 / v4; v3 has none) is no longer painted into the ground: each animal is a sprite that grazes and walks over the baked tile.
//   * ART: Backdrop3/v<n>/beasts.png (one row per walker, 8 walk frames side by side, a common cell, screen px at the .49 altitude: drawn unscaled
//     like the overlays) + beasts.json (the feet pivot, speed and stride of each walker; the glade's walk polygon and avoid discs in tile texels).
//     Built by Art/Worlds/Verdant/beasts_r1~/pack_beasts.py from the installed mid tile (tone-matched to the glade, a contact shadow under the
//     feet), so the beasts take the MID tile's grade here (they are ground, not lamps).
//   * MOVEMENT (Herd, the rule the review GIF showed): graze (stand on frame 0, 2.5 - 7 s) -> walk to a random point 14 - 46 texels away whose
//     straight path stays inside the glade polygon and outside the avoid discs (pond, huts) and that keeps 24 texels from every other animal and
//     its target; speed eases in over .8 s and out over the last 6 texels (deer 7, tapirs 5 texels/s); the walk frame follows the distance walked
//     (one 8-frame cycle per stride: no foot sliding); the facing is set once per walk (mirrored heading left, never mid-walk). Seeded, driven by
//     the director's scaled dt: a paused game holds the herd still. Allocation-free per frame.
//   * DRAWING: pinned to the ground like the overlays (repeated every tile height and in the tile's three columns), sorted by depth (the lower
//     animal in front), under the overlays and the wildfires.
public static class VerdantBeasts
{
    public const string File = "beasts";
    public const int Frames = 8;
    public const float MinStep = 14f, StepRange = 32f, YSquash = .8f, Spacing = 24f, PathSample = 3f;
    public const float GrazeMin = 2.5f, GrazeRange = 4.5f, FirstGrazeMin = 1f, FirstGrazeRange = 4f, RetryWait = 1f;
    public const float EaseIn = .8f, EaseOutTexels = 6f, MinEase = .25f;

    [System.Serializable] public class Walker { public string name; public float px, py, speed, stride; }
    [System.Serializable] public class Avoid { public float x, y, r; }
    [System.Serializable] public class Data { public int cellW, cellH, frames; public Walker[] walkers; public float[] walk; public Avoid[] avoid; }

    public static Data Load(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + File);
        var d = t != null ? JsonUtility.FromJson<Data>(t.text) : null;
        if (d == null || d.walkers == null || d.walkers.Length == 0 || d.walk == null || d.walk.Length < 6) return null;
        if (d.avoid == null) d.avoid = new Avoid[0];
        return d;
    }

    // inside the glade polygon (even-odd) and outside every avoid disc
    public static bool Inside(Data d, float x, float y)
    {
        bool c = false;
        int n = d.walk.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float ax = d.walk[j * 2], ay = d.walk[j * 2 + 1], bx = d.walk[i * 2], by = d.walk[i * 2 + 1];
            if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax) c = !c;
        }
        if (!c) return false;
        foreach (var a in d.avoid) if ((x - a.x) * (x - a.x) + (y - a.y) * (y - a.y) <= a.r * a.r) return false;
        return true;
    }

    // xorshift32 (the review's stream, so the same seed walks the same herd)
    public class Rng
    {
        uint s;
        public Rng(int seed) { s = unchecked((uint)seed * 2654435761u + 1u); if (s == 0) s = 1; }
        public float Next()
        {
            uint x = s; x ^= x << 13; x ^= x >> 17; x ^= x << 5; s = x;
            return (float)(s / 4294967296.0);
        }
    }

    public class Animal
    {
        public int walker;
        public float x, y, tx, ty, t, d, v, vmax, stride;
        public bool walking;
        public int face = 1, frame;
    }

    public class Herd
    {
        public readonly Data data;
        public readonly Animal[] animals;
        readonly Rng rng;

        public Herd(Data d, int seed)
        {
            data = d;
            rng = new Rng(seed);
            int n = d.walk.Length / 2;
            float cx = 0f, cy = 0f;
            for (int i = 0; i < n; i++) { cx += d.walk[i * 2]; cy += d.walk[i * 2 + 1]; }
            cx /= n; cy /= n;
            animals = new Animal[d.walkers.Length];
            for (int i = 0; i < animals.Length; i++)
            {
                float x = cx, y = cy;
                for (int k = 0; k < 200; k++)
                {
                    x = cx + (rng.Next() - .5f) * 80f; y = cy + (rng.Next() - .5f) * 60f;
                    if (!Inside(d, x, y)) continue;
                    bool ok = true;
                    for (int o = 0; o < i; o++) if (Dist(animals[o].x, animals[o].y, x, y) <= 16f) ok = false;
                    if (ok) break;
                }
                var w = d.walkers[i];
                animals[i] = new Animal { walker = i, x = x, y = y, tx = x, ty = y, t = FirstGrazeMin + rng.Next() * FirstGrazeRange,
                                          face = rng.Next() < .5f ? 1 : -1, vmax = w.speed, stride = Mathf.Max(1f, w.stride) };
            }
        }

        static float Dist(float x0, float y0, float x1, float y1) { float dx = x1 - x0, dy = y1 - y0; return Mathf.Sqrt(dx * dx + dy * dy); }

        bool Free(Animal me, float x, float y)
        {
            foreach (var o in animals)
                if (o != me && (Dist(o.x, o.y, x, y) <= Spacing || Dist(o.tx, o.ty, x, y) <= Spacing)) return false;
            return true;
        }

        public bool PathInside(float x0, float y0, float x1, float y1)
        {
            int n = (int)(Dist(x0, y0, x1, y1) / PathSample) + 1;
            for (int k = 0; k <= n; k++)
                if (!Inside(data, x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n)) return false;
            return true;
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            foreach (var b in animals)
            {
                if (!b.walking)
                {
                    b.t -= dt;
                    if (b.t > 0f) continue;
                    bool found = false;
                    for (int k = 0; k < 12 && !found; k++)
                    {
                        float a = rng.Next() * 6.2832f, r = MinStep + rng.Next() * StepRange;
                        float x = b.x + Mathf.Cos(a) * r, y = b.y + Mathf.Sin(a) * r * YSquash;
                        if (PathInside(b.x, b.y, x, y) && Free(b, x, y))
                        {
                            b.tx = x; b.ty = y; b.walking = true; b.v = 0f; b.face = x >= b.x ? 1 : -1;
                            found = true;
                        }
                    }
                    if (!found) b.t = RetryWait;
                    continue;
                }
                float dx = b.tx - b.x, dy = b.ty - b.y, rem = Mathf.Sqrt(dx * dx + dy * dy);
                b.v = Mathf.Min(b.vmax, Mathf.Min(b.v + b.vmax / EaseIn * dt, b.vmax * Mathf.Max(MinEase, rem / EaseOutTexels)));
                float mv = Mathf.Min(rem, b.v * dt);
                if (rem > 1e-6f) { b.x += dx / rem * mv; b.y += dy / rem * mv; }
                b.d += mv;
                b.frame = (int)(b.d / b.stride * Frames) % Frames;
                if (rem - mv < .05f)
                {
                    b.walking = false; b.t = GrazeMin + rng.Next() * GrazeRange; b.v = 0f;
                    b.frame = 0; b.d = 0f;               // stands on the grazing drawing
                }
            }
        }
    }
}

public partial class VerdantDirector
{
    VerdantBeasts.Data beastData;
    VerdantBeasts.Herd herd;
    Texture2D beastTex;
    Sprite[][] beastFrames = new Sprite[0][];
    BackdropPool beastPool;
    BackdropPiece[] beastPieces = new BackdropPiece[0];     // [animal * 6 + column * 2 + slot]
    int beastOrder;

    public VerdantBeasts.Herd Herd => herd;
    public BackdropPool Beasts => beastPool;
    public Material BeastMaterial { get; private set; }

    void BuildBeasts(string folder)
    {
        beastData = VerdantBeasts.Load(folder);
        herd = null;
        if (beastData == null) return;
        beastTex = WorldArtPreload.Load<Texture2D>(folder + VerdantBeasts.File);
        if (beastTex == null) { beastData = null; return; }
        int n = beastData.walkers.Length;
        float cw = beastData.cellW, ch = beastData.cellH;
        beastFrames = new Sprite[n][];
        for (int w = 0; w < n; w++)
        {
            var def = beastData.walkers[w];
            var pivot = new Vector2(def.px / cw, 1f - def.py / ch);
            var fr = new Sprite[VerdantBeasts.Frames];
            for (int f = 0; f < fr.Length; f++)
            {
                // row 0 is the top of the sheet: Unity's rects count from the bottom
                fr[f] = Sprite.Create(beastTex, new Rect(f * cw, beastTex.height - (w + 1) * ch, cw, ch), pivot, 100f, 0, SpriteMeshType.FullRect);
                fr[f].name = "beast_" + def.name + "_" + f;
            }
            beastFrames[w] = fr;
        }
        herd = new VerdantBeasts.Herd(beastData, (SeedOverride > 0 ? SeedOverride : 1990) * 31 + set.Variant);
        // under the overlays (-3) and the wildfires (-2); + 0 .. n - 1 by depth
        beastPool = Pool("ground", n * 6, false, -4 - n);
        beastPieces = new BackdropPiece[n * 6];
        for (int i = 0; i < beastPieces.Length; i++)
        {
            var p = beastPool.Spawn();
            beastPieces[i] = p;
            if (p == null) continue;
            p.rate = set.Spec.Rate("ground");
            p.color = Color.white;
            p.sr.sprite = beastFrames[i / 6][0];
        }
        beastOrder = beastPieces.Length > 0 && beastPieces[0] != null ? beastPieces[0].sr.sortingOrder : 0;
        foreach (var p in beastPieces) if (p != null) p.Show(false);
        BeastMaterial = Grade(beastPool, "mid");      // ground: the mid tile's own grade (the tone match was made against the tile as drawn)
    }

    void DestroyBeasts()
    {
        foreach (var fr in beastFrames) if (fr != null) foreach (var s in fr) BackdropAtlas.Kill(s);
        if (beastTex != null) Resources.UnloadAsset(beastTex);
        beastFrames = new Sprite[0][]; beastTex = null; herd = null; beastData = null;
    }

    // Each frame: the herd moves by its own rule (scaled dt: still when paused), and every animal is drawn pinned to its ground point.
    void StepBeasts(float dt)
    {
        if (herd == null || planner == null || !planner.Ready) return;
        herd.Step(dt);
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        double travel = planner.Travel;
        float k = 2f * HalfW * 1.02f / VerdantBaked.ScreenPx * 100f;      // one screen px is k x a 100 ppu sprite px (as the overlays)
        float reach = beastData.cellH * k * .01f;
        var animals = herd.animals;
        for (int a = 0; a < animals.Length; a++)
        {
            var b = animals[a];
            int rank = 0;                                                  // depth: every animal standing higher up (smaller tile y) draws behind
            for (int o = 0; o < animals.Length; o++) if (o != a && (animals[o].y < b.y || (animals[o].y == b.y && o < a))) rank++;
            var fr = beastFrames[b.walker];
            float x0 = (b.x / VerdantBaked.TileW - .5f) * tw;
            double g0 = (1.0 - b.y / VerdantBaked.TileH) * th - set.HalfHeight;
            for (int c = 0; c < 3; c++)
                for (int s = 0; s < 2; s++)
                {
                    var p = beastPieces[a * 6 + c * 2 + s];
                    if (p == null) continue;
                    double row = System.Math.Ceiling((travel - HalfH - reach - g0) / th) + s;
                    double gy = g0 + row * th;
                    float y = (float)(gy - travel);
                    float x = x0 + (c - 1) * tw;
                    bool vis = y > -HalfH - reach && y < HalfH + reach && Mathf.Abs(x) < HalfW + reach;
                    if (!vis) { if (p.active) p.Show(false); continue; }
                    if (!p.active) p.Show(true);
                    p.gy = gy; p.x = x; p.y = y; p.size = beastData.cellW * k * .01f;
                    p.kind = a;
                    p.root.localScale = new Vector3(k, k, 1f);
                    if (p.body.localScale.x != b.face) p.body.localScale = new Vector3(b.face, 1f, 1f);   // mirrored heading left (about the feet)
                    Place(p);
                    p.sr.sprite = fr[b.frame];
                    p.sr.sortingOrder = beastOrder + rank;
                    p.sr.color = new Color(1f, 1f, 1f, set.Alpha);
                }
        }
    }
}
