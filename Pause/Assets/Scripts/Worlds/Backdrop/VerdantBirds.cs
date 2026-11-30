using UnityEngine;

// Verdant's LIVE BIRDS (the alive pass, 2026-11-30, user: "have the doves for swamp be props that fly around"): small flocks of white wading
// birds (egrets) that stand and wade at their roosts, take off together, fly slow arcs over the delta (flapping, then gliding) and land
// again at another roost of their flock; one or two often stay behind, wading. The layout's own data (Backdrop3/v<n>/birds.json: v2 Hullhaven's
// marshes and polders, v1 the Highland Edge's gravel bars on the Lower River), like the herd (VerdantBeasts.cs) and Desert's circling vultures (DesertAlive.cs):
//   * ART: Backdrop3/v<n>/birds.png, cells of cellW x cellH screen px at the .49 altitude, drawn FACING UP: row 0 the flight (frames 0..5 one
//     wingbeat, 6..7 the glide), row 1 the flight's shadow (the same 8), row 2 standing (0 stand, 1 peck) and their shadows (2, 3). Drawn by
//     Art/Worlds/src~/story_sketch/alive.py (in code, no PixelLab).
//   * DATA: flocks (n birds, their roost discs {x, y, r} in tile texels: open marsh, drowned polders, the mere's shallows -- each hand-placed
//     from the story), avoid discs (the town, the hull, the karst post, the paddies, the dyke and its pump house, the fishing camp and its
//     weir: no bird ever stands or lands in one) and the flight's speed and timings.
//   * RULE (Flock, seeded: the same seed flies the same birds): a flock stands standMin..+standRange s, then flies to another of its roosts:
//     each bird leaves 0..1.2 s after the first (a ragged take-off), on a quadratic arc bowed to one side (bow x the distance), at `speed`
//     texels/s eased at both ends, rising to an altitude of alt x the distance (12..48 texels) and coming down to its own landing spot in the
//     roost (inside the disc, outside every avoid disc, 7 texels from every other bird); it flaps at take-off and landing and in bursts on
//     the way (flapFor s of wingbeats, glideFor s gliding). The birds of a roost that are not leaving stay (stayChance each, at most one).
//   * DRAWING: pinned to the ground like the herd (repeated every tile height), turned to the heading; a flying bird is drawn at its ground
//     point x (1 + altitude / 160) and its shadow falls to the lower right (light from the upper left) by .45 / .6 x the altitude; graded as
//     the mid tile. Allocation-free per frame; a paused game holds them still (the director's scaled dt).
public static class VerdantBirds
{
    public const string File = "birds";
    public const int FlightFrames = 8, Flap = 6, Glide = 6, Stand = 0, Peck = 1, StandShadow = 2;
    public const float WingbeatFps = 10f, Spacing = 7f, AltScale = 160f, ShadowX = .45f, ShadowY = .6f, Lane0 = 299f, Lane1 = 597f;

    [System.Serializable] public class Disc { public float x, y, r; }
    [System.Serializable] public class FlockDef { public int n; public Disc[] roosts; }
    [System.Serializable] public class Data
    {
        public int cellW, cellH;
        public float speed = 22f, standMin = 9f, standRange = 12f, bow = .22f, alt = .16f, flapFor = 1.1f, glideFor = 1.4f, stayChance = .3f;
        public FlockDef[] flocks; public Disc[] avoid;
    }

    public static Data Load(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + File);
        var d = t != null ? JsonUtility.FromJson<Data>(t.text) : null;
        if (d == null || d.flocks == null || d.flocks.Length == 0) return null;
        if (d.avoid == null) d.avoid = new Disc[0];
        foreach (var f in d.flocks) if (f.roosts == null || f.roosts.Length < 2 || f.n <= 0) return null;
        return d;
    }

    public static bool InDisc(Disc c, float x, float y) { return (x - c.x) * (x - c.x) + (y - c.y) * (y - c.y) <= c.r * c.r; }
    public static bool Avoided(Data d, float x, float y) { foreach (var a in d.avoid) if (InDisc(a, x, y)) return true; return false; }

    public class Bird
    {
        public int flock, roost, to;
        public bool flying;
        public float x, y, alt, heading;                                  // ground point (tile texels), altitude (texels), heading (deg, 0 = up)
        public float wait, u, dur, sx, sy, cx, cy, ex, ey, h, flapClock;
        public int frame;
        public bool pecking;
        public float peckT;
        public int flights;
    }

    public class Flock
    {
        public readonly Data data;
        public readonly Bird[] birds;
        readonly VerdantBeasts.Rng rng;
        readonly int[] at;                    // per flock: its current roost
        readonly float[] timer;               // per flock: seconds to its next departure

        public Flock(Data d, int seed)
        {
            data = d;
            rng = new VerdantBeasts.Rng(seed);
            int n = 0;
            foreach (var f in d.flocks) n += f.n;
            birds = new Bird[n];
            at = new int[d.flocks.Length]; timer = new float[d.flocks.Length];
            int b = 0;
            for (int f = 0; f < d.flocks.Length; f++)
            {
                at[f] = (int)(rng.Next() * d.flocks[f].roosts.Length) % d.flocks[f].roosts.Length;
                timer[f] = 2f + rng.Next() * d.standRange;                 // the first take-off comes soon (a run sees one)
                for (int i = 0; i < d.flocks[f].n; i++, b++)
                {
                    var bd = new Bird { flock = f, roost = at[f], to = at[f], heading = rng.Next() * 360f, peckT = rng.Next() * 3f };
                    Spot(bd, at[f], out bd.x, out bd.y, b);
                    birds[b] = bd;
                }
            }
        }

        // a landing / standing spot in roost r: inside the disc (.85 r), outside every avoid disc, Spacing from every other bird
        void Spot(Bird me, int r, out float x, out float y, int upto = -1)
        {
            var c = data.flocks[me.flock].roosts[r];
            x = c.x; y = c.y;
            for (int k = 0; k < 40; k++)
            {
                float a = rng.Next() * 6.2832f, rr = Mathf.Sqrt(rng.Next()) * c.r * .85f;
                float px = c.x + Mathf.Cos(a) * rr, py = c.y + Mathf.Sin(a) * rr;
                if (Avoided(data, px, py)) continue;
                bool ok = true;
                int m = upto >= 0 ? upto : birds.Length;
                for (int o = 0; o < m && ok; o++)
                {
                    var q = birds[o];
                    if (q == null || q == me) continue;
                    float qx = q.flying ? q.ex : q.x, qy = q.flying ? q.ey : q.y;
                    if ((qx - px) * (qx - px) + (qy - py) * (qy - py) < Spacing * Spacing) ok = false;
                }
                if (ok) { x = px; y = py; return; }
            }
        }

        void Depart(int f)
        {
            int roosts = data.flocks[f].roosts.Length;
            int to = (at[f] + 1 + (int)(rng.Next() * (roosts - 1))) % roosts;
            int stayed = 0; float lag = 0f;
            foreach (var b in birds)
            {
                if (b.flock != f || b.flying) continue;
                if (b.roost == to) continue;                                  // already there: it waits for them
                if (b.roost == at[f] && stayed == 0 && rng.Next() < data.stayChance) { stayed++; continue; }
                b.to = to; b.wait = lag; lag += .15f + rng.Next() * .3f;
                b.flying = true; b.u = -1f;                                     // u < 0: waiting to take off
                Spot(b, to, out b.ex, out b.ey);
            }
            at[f] = to;
            timer[f] = data.standMin + rng.Next() * data.standRange;
        }

        void TakeOff(Bird b)
        {
            b.sx = b.x; b.sy = b.y;
            float dx = b.ex - b.sx, dy = b.ey - b.sy, dist = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
            float side = rng.Next() < .5f ? -1f : 1f;
            b.cx = (b.sx + b.ex) * .5f - dy / dist * dist * data.bow * side;
            b.cy = (b.sy + b.ey) * .5f + dx / dist * dist * data.bow * side;
            b.dur = dist * (1f + data.bow) / Mathf.Max(1f, data.speed);
            b.h = Mathf.Clamp(dist * data.alt, 12f, 48f);
            b.u = 0f; b.flapClock = 0f;
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            for (int f = 0; f < timer.Length; f++)
            {
                bool busy = false;
                foreach (var b in birds) if (b.flock == f && b.flying) busy = true;
                if (busy) continue;
                timer[f] -= dt;
                if (timer[f] <= 0f) Depart(f);
            }
            foreach (var b in birds)
            {
                if (!b.flying)
                {
                    b.peckT -= dt;
                    if (b.peckT <= 0f) { b.pecking = !b.pecking; b.peckT = b.pecking ? .5f + rng.Next() * .4f : 1.5f + rng.Next() * 4f; }
                    b.frame = b.pecking ? Peck : Stand;
                    continue;
                }
                if (b.u < 0f)
                {
                    b.wait -= dt;
                    if (b.wait > 0f) continue;
                    TakeOff(b);
                }
                b.u = Mathf.Min(1f, b.u + dt / Mathf.Max(.1f, b.dur));
                float s = b.u - Mathf.Sin(2f * Mathf.PI * b.u) / (2f * Mathf.PI) * .35f;     // eased at both ends
                float o = 1f - s;
                float nx = o * o * b.sx + 2f * o * s * b.cx + s * s * b.ex, ny = o * o * b.sy + 2f * o * s * b.cy + s * s * b.ey;
                float tx = 2f * o * (b.cx - b.sx) + 2f * s * (b.ex - b.cx), ty = 2f * o * (b.cy - b.sy) + 2f * s * (b.ey - b.cy);
                b.x = nx; b.y = ny; b.alt = b.h * Mathf.Sin(Mathf.PI * b.u);
                if (tx * tx + ty * ty > 1e-6f) b.heading = Mathf.Atan2(tx, -ty) * Mathf.Rad2Deg;     // 0 = up the tile (y falling)
                b.flapClock += dt;
                float cyc = data.flapFor + data.glideFor;
                bool flap = b.u < .2f || b.u > .82f || (b.flapClock % cyc) < data.flapFor;
                b.frame = flap ? (int)(b.flapClock * WingbeatFps) % Flap : Glide + ((int)(b.flapClock * 2f) & 1);
                if (b.u >= 1f)
                {
                    b.flying = false; b.alt = 0f; b.x = b.ex; b.y = b.ey; b.roost = b.to; b.flights++;
                    b.pecking = false; b.peckT = 1f + rng.Next() * 3f; b.frame = Stand;
                }
            }
        }
    }
}

public partial class VerdantDirector
{
    VerdantBirds.Data birdData;
    VerdantBirds.Flock flock;
    Texture2D birdTex;
    Sprite[] birdFly = new Sprite[0], birdFlyShadow = new Sprite[0], birdStand = new Sprite[0];
    BackdropPool birdPool, birdShadowPool;
    BackdropPiece[] birdPieces = new BackdropPiece[0], birdShadowPieces = new BackdropPiece[0];     // [bird * 2 + slot]

    public VerdantBirds.Flock Flock => flock;
    public BackdropPool Birds => birdPool;
    public BackdropPool BirdShadows => birdShadowPool;
    public Material BirdMaterial { get; private set; }

    void BuildBirds(string folder)
    {
        birdData = VerdantBirds.Load(folder);
        flock = null;
        if (birdData == null) return;
        birdTex = WorldArtPreload.Load<Texture2D>(folder + VerdantBirds.File);
        if (birdTex == null) { birdData = null; return; }
        float cw = birdData.cellW, ch = birdData.cellH;
        var pivot = new Vector2(.5f, .5f);
        Sprite Cell(int row, int col, string name)
        {
            var s = Sprite.Create(birdTex, new Rect(col * cw, birdTex.height - (row + 1) * ch, cw, ch), pivot, 100f, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }
        birdFly = new Sprite[VerdantBirds.FlightFrames]; birdFlyShadow = new Sprite[VerdantBirds.FlightFrames];
        for (int f = 0; f < VerdantBirds.FlightFrames; f++) { birdFly[f] = Cell(0, f, "bird_fly_" + f); birdFlyShadow[f] = Cell(1, f, "bird_shadow_" + f); }
        birdStand = new Sprite[4];
        for (int f = 0; f < 4; f++) birdStand[f] = Cell(2, f, (f < 2 ? "bird_stand_" : "bird_shadow_stand_") + f);
        flock = new VerdantBirds.Flock(birdData, (SeedOverride > 0 ? SeedOverride : 1990) * 37 + set.Variant);
        int n = flock.birds.Length;
        // the birds over the overlays (-3), the wildfires and their smoke; their shadows on the ground, under the wildfires
        birdPool = Pool("ground", n * 2, false, 4);
        birdShadowPool = Pool("ground", n * 2, false, -1);
        birdPieces = SpawnBirdPieces(birdPool, n * 2); birdShadowPieces = SpawnBirdPieces(birdShadowPool, n * 2);
        BirdMaterial = Grade(birdPool, "mid");
        Grade(birdShadowPool, "mid");
    }

    BackdropPiece[] SpawnBirdPieces(BackdropPool pool, int n)
    {
        var a = new BackdropPiece[n];
        for (int i = 0; i < n; i++)
        {
            var p = pool.Spawn();
            a[i] = p;
            if (p == null) continue;
            p.rate = set.Spec.Rate("ground");
            p.color = Color.white;
        }
        foreach (var p in a) if (p != null) p.Show(false);
        return a;
    }

    void DestroyBirds()
    {
        foreach (var s in birdFly) BackdropAtlas.Kill(s);
        foreach (var s in birdFlyShadow) BackdropAtlas.Kill(s);
        foreach (var s in birdStand) BackdropAtlas.Kill(s);
        if (birdTex != null) Resources.UnloadAsset(birdTex);
        birdFly = birdFlyShadow = birdStand = new Sprite[0]; birdTex = null; flock = null; birdData = null;
    }

    void StepBirds(float dt)
    {
        if (flock == null || planner == null || !planner.Ready) return;
        flock.Step(dt);
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        double travel = planner.Travel;
        float k = 2f * HalfW * 1.02f / VerdantBaked.ScreenPx * 100f;      // one screen px is k x a 100 ppu sprite px (as the overlays and the herd)
        float reach = birdData.cellH * 1.4f * k * .01f;
        var birds = flock.birds;
        for (int a = 0; a < birds.Length; a++)
        {
            var b = birds[a];
            float scale = k * (1f + b.alt / VerdantBirds.AltScale);
            Sprite body = b.flying ? birdFly[b.frame] : birdStand[b.frame];
            Sprite shade = b.flying ? birdFlyShadow[b.frame] : birdStand[VerdantBirds.StandShadow + b.frame];
            DrawBird(birdPieces, a, b.x, b.y, scale, body, b.heading, tw, th, travel, reach);
            DrawBird(birdShadowPieces, a, b.x + b.alt * VerdantBirds.ShadowX, b.y + b.alt * VerdantBirds.ShadowY, k, shade, b.heading, tw, th, travel, reach);
        }
    }

    void DrawBird(BackdropPiece[] pieces, int a, float tx, float ty, float scale, Sprite s, float heading, float tw, float th, double travel, float reach)
    {
        float x = (tx / VerdantBaked.TileW - .5f) * tw;
        double g0 = (1.0 - ty / VerdantBaked.TileH) * th - set.HalfHeight;
        for (int slot = 0; slot < 2; slot++)
        {
            var p = pieces[a * 2 + slot];
            if (p == null) continue;
            double row = System.Math.Ceiling((travel - HalfH - reach - g0) / th) + slot;
            double gy = g0 + row * th;
            float y = (float)(gy - travel);
            bool vis = y > -HalfH - reach && y < HalfH + reach && Mathf.Abs(x) < HalfW + reach;
            if (!vis) { if (p.active) p.Show(false); continue; }
            if (!p.active) p.Show(true);
            p.gy = gy; p.x = x; p.y = y; p.size = birdData.cellW * scale * .01f;
            p.kind = a;
            p.root.localScale = new Vector3(scale, scale, 1f);
            p.body.localRotation = Quaternion.Euler(0f, 0f, -heading);
            Place(p);
            p.sr.sprite = s;
            p.sr.color = new Color(1f, 1f, 1f, set.Alpha);
        }
    }
}
