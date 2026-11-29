using System.Collections.Generic;
using UnityEngine;

// Blinking lights on the moon with a station built on it (`moon`, a planet's
// companion). (The drifting stations these lamps were made for -- the long
// stations, ring habitats, their minis and station_ring_v2 -- are retired,
// 2026-11-28: Space's story sites, SpaceSites, carry its built structures and
// their own lamps now.)
//
// Each lamp sits on a point of the station's own art, found by
// Art/Worlds/Space/src~/station_lights.py: tower tips and hanging keel tips
// get aviation-style beacons (white / amber; red is the player's colour,
// docs/art-style.md), girder ends a double blink, the magenta window grids
// flicker and pulse, a couple of cyan rim points strobe. All drawn by ONE MeshRenderer per pooled station
// piece (a mesh per atlas cell, built once) with the BackdropStationLights
// shader: per frame the director only feeds each renderer its clock, tint and
// lamp size through a shared MaterialPropertyBlock -- no allocations, no
// per-lamp objects. The renderer is a child of the piece's body, so the lamps
// move, scale (and would mirror) with the station; the clock is integrated
// from the scaled dt, so a paused game freezes them mid-blink.
public partial class SpaceDirector
{
    SpaceStationLights stationLights;

    public SpaceStationLights StationLights { get { return stationLights; } }

    void BuildStationLights()
    {
        stationLights = new SpaceStationLights(fx);
        stationLights.Attach(moons);
    }

    void TickStationLights(float dt)
    {
        if (stationLights != null) stationLights.Tick(dt, set.Alpha);
    }

    void TeardownStationLights()
    {
        if (stationLights != null) stationLights.Destroy();
        stationLights = null;
    }

    // Cells that carry lamps (and their mini_ copies): the `moon` cell, a moon with a station on it.
    public static bool IsStationArt(Sprite s)
    {
        return s != null && SpaceStationLights.CellOf(s.name) != null;
    }
}

public class SpaceStationLights
{
    public const string ShaderPath = "BackdropShaders/BackdropStationLights";
    // Blink patterns (BackdropStationLights.shader, Level()).
    public const int Pulse = 0, Double = 1, Strobe = 2, Flicker = 3, Beacon = 4;
    // The blink clock wraps here: a whole number of every pattern's period
    // (pulse, double, strobe, a flicker slot, beacon -- see Level()).
    public const float ClockWrap = 240f;
    public static readonly float[] Periods = { 1.2f, 2.4f, 1.6f, 0.25f, 1.5f };
    // Lamp width in world units: a fraction of the station's drawn width,
    // within these limits (and never under MinPx screen pixels).
    public const float SizePerUnit = 0.016f, SizeMin = 0.012f, SizeMax = 0.035f, MinPx = 2f;
    // Lamps stay under gameplay brightness: depth-tier light times this.
    public const float Gain = 0.78f;

    // docs/art-style.md palette, emissive tones only: Space's neon cyan and
    // white-hot, magenta (Verdant's thorn ramp, the stations' own window
    // colour) and a touch of amber for the beacons. No red: red is the player's.
    public static readonly Color[] Colors =
    {
        new Color32(0xe0, 0x30, 0x9e, 0xff),   // magenta
        new Color32(0xff, 0x9a, 0xd6, 0xff),   // pink
        new Color32(0x0b, 0xd0, 0xf6, 0xff),   // cyan
        new Color32(0xf5, 0xfd, 0xfd, 0xff),   // white-hot
        new Color32(0xfc, 0xb8, 0x09, 0xff),   // amber
    };

    public struct Lamp
    {
        public float x, y;          // atlas pixels from the full-size cell's centre (x right, y up)
        public int pattern, color;
        public float seed;          // 0..1: phase within the pattern / flicker stream
    }

    public struct Station
    {
        public string name;         // the full-size cell; its mini_ copy shares the lamps
        public Lamp[] lamps;
    }

    static Station S(string name, Lamp[] lamps) { return new Station { name = name, lamps = lamps }; }

    static Lamp L(float x, float y, int pattern, int color, float seed)
    {
        return new Lamp { x = x, y = y, pattern = pattern, color = color, seed = seed };
    }

    // Beacons and girder ends are a bit larger than the window lamps.
    public static float SizeFactor(int pattern)
    {
        return pattern == Beacon ? 1.5f : pattern == Double ? 1.25f : 1f;
    }

    // Generated from fx.png by station_lights.py (tower tips, keel tips,
    // girder ends, magenta window clusters, cyan rim; every lamp on an opaque
    // pixel -- WorldBackdropTest re-checks). Re-run it if the cells are re-cut.
    // (An array, not a Dictionary: TestHarness.Sandbox restores static
    // arrays element-wise but empties generic dictionaries on restore.)
    public static readonly Station[] Anchors =
    {
        S("moon", new[] {
            L(-82.5f, -0.5f, 1, 3, 0.254f), L(83.5f, -0.5f, 1, 4, 0.384f), L(-39.5f, 0.5f, 3, 1, 0.879f), L(28.5f, 72.5f, 0, 0, 0.207f),
            L(42.5f, -72.5f, 3, 0, 0.842f), L(24.5f, 14.5f, 3, 1, 0.152f), L(41.5f, -24.5f, 3, 0, 0.857f), L(57.5f, 30.5f, 3, 0, 0.492f),
            L(-2.5f, 107.5f, 2, 2, 0.142f), L(77.5f, -47.5f, 2, 2, 0.405f),
        }),
    };

    // "mini_station_02" -> "station_02"; null for anything that is not a station cell.
    public static string CellOf(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return null;
        string n = spriteName.StartsWith("mini_", System.StringComparison.Ordinal) ? spriteName.Substring(5) : spriteName;
        return LampsOf(n) != null ? n : null;
    }

    // The lamps of a full-size station cell; null if it is not one.
    public static Lamp[] LampsOf(string cell)
    {
        foreach (var a in Anchors) if (a.name == cell) return a.lamps;
        return null;
    }

    // Does this sprite (a station cell or its mini) carry lamps? Allocation-free.
    public bool Covers(Sprite s) { return s != null && cells.ContainsKey(s); }

    // CPU mirror of the shader's Level() (tests, previews): 0..1 brightness of
    // a lamp of `pattern` with `seed` at blink clock `time`.
    public static float Level(int pattern, float time, float seed)
    {
        float t = time + seed * 10f;
        switch (pattern)
        {
            case Pulse:
            {
                float f = t / 1.2f - Mathf.Floor(t / 1.2f);
                return f < 0.45f ? 1f : (f < 0.6f ? 0.5f : 0.12f);
            }
            case Double:
            {
                float s = t - 2.4f * Mathf.Floor(t / 2.4f);
                return (s < 0.12f || (s >= 0.26f && s < 0.38f)) ? 1f : 0f;
            }
            case Strobe:
            {
                float s = t - 1.6f * Mathf.Floor(t / 1.6f);
                return s < 1.3f ? 1f : 0.1f;
            }
            case Flicker:
            {
                float slot = Mathf.Floor(t * 4f);
                float x = Mathf.Sin((slot % 960f) * 12.9898f + seed * 78.233f) * 43758.5453f;
                float h = x - Mathf.Floor(x);
                return h < 0.2f ? 0.15f : (h < 0.5f ? 0.55f : 1f);
            }
            default:
            {
                float b = t - 1.5f * Mathf.Floor(t / 1.5f);
                return b < 0.15f ? 1f : 0f;
            }
        }
    }

    // One per pooled piece that may show station art.
    public class Rig
    {
        public BackdropPiece piece;
        public MeshRenderer renderer;
        public MeshFilter filter;
        public Transform transform;
        public Sprite bound;            // the sprite the lamps were laid out for
        public string cell;             // its station cell, or null: lamps off
        public float offset;            // this station's own place in the blink cycle
        public float size;              // lamp width this frame, world units
        public int order;
    }

    struct Cell { public Mesh mesh; public Vector3 scale; public string name; }

    static readonly int IdBlinkTime = UnityEngine.Shader.PropertyToID("_BlinkTime");
    static readonly int IdTint = UnityEngine.Shader.PropertyToID("_Tint");
    static readonly int IdSize = UnityEngine.Shader.PropertyToID("_Size");
    static readonly int IdMinPx = UnityEngine.Shader.PropertyToID("_MinPx");

    readonly Dictionary<Sprite, Cell> cells = new Dictionary<Sprite, Cell>();
    readonly List<Mesh> meshes = new List<Mesh>();
    public readonly List<Rig> Rigs = new List<Rig>();
    readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    readonly System.Random rng = new System.Random(2077);   // own stream: the director's spawn sequence is untouched
    Material material;
    float clock;

    public Material Material { get { return material; } }
    public float Clock { get { return clock; } }

    // standalone: stations drawn as their own sprites (station_ring_v2).
    public SpaceStationLights(BackdropAtlas fx, params Sprite[] standalone)
    {
        var shader = Resources.Load<UnityEngine.Shader>(ShaderPath);
        if (shader != null) material = new Material(shader) { name = "SpaceStationLights" };
        if (standalone != null)
            foreach (var sprite in standalone)
            {
                if (sprite == null || cells.ContainsKey(sprite)) continue;
                var lamps = LampsOf(sprite.name);
                if (lamps == null) continue;
                var mesh = BuildMesh(lamps, sprite.name);
                meshes.Add(mesh);
                cells[sprite] = new Cell { mesh = mesh, scale = Vector3.one, name = sprite.name };
            }
        if (fx == null) return;
        foreach (var a in Anchors)
        {
            Sprite full = fx.Get(a.name);
            if (full == null) continue;
            var mesh = BuildMesh(a.lamps, a.name);
            meshes.Add(mesh);
            cells[full] = new Cell { mesh = mesh, scale = Vector3.one, name = a.name };
            Sprite mini = fx.Get("mini_" + a.name);
            if (mini == null) continue;
            // A mini is the same drawing pre-shrunk: the same lamps, scaled to its bounds.
            Vector3 f = full.bounds.size, m = mini.bounds.size;
            cells[mini] = new Cell { mesh = mesh, scale = new Vector3(m.x / f.x, m.y / f.y, 1f), name = a.name };
        }
    }

    static Mesh BuildMesh(Lamp[] lamps, string name)
    {
        int n = lamps.Length;
        var verts = new Vector3[n * 4];
        var corners = new Vector2[n * 4];
        var data = new List<Vector4>(n * 4);
        var colors = new Color[n * 4];
        var tris = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            var l = lamps[i];
            var c = new Vector3(l.x / BackdropAtlas.PixelsPerUnit, l.y / BackdropAtlas.PixelsPerUnit, 0f);
            for (int k = 0; k < 4; k++)
            {
                verts[i * 4 + k] = c;
                corners[i * 4 + k] = new Vector2(k & 1, k >> 1);
                data.Add(new Vector4(l.pattern, l.seed, SizeFactor(l.pattern), 0f));
                colors[i * 4 + k] = Colors[l.color];
            }
            tris[i * 6 + 0] = i * 4 + 0; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1;
            tris[i * 6 + 3] = i * 4 + 1; tris[i * 6 + 4] = i * 4 + 2; tris[i * 6 + 5] = i * 4 + 3;
        }
        var mesh = new Mesh { name = "StationLights_" + name };
        mesh.vertices = verts;
        mesh.uv = corners;
        mesh.SetUVs(1, data);
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        var b = mesh.bounds;
        b.Expand(0.2f);                 // the squares are grown in the vertex stage
        mesh.bounds = b;
        mesh.UploadMeshData(false);
        return mesh;
    }

    // Gives every piece of the pool its (hidden) lamp renderer, once.
    public void Attach(BackdropPool pool)
    {
        foreach (var p in pool.items)
        {
            var go = new GameObject("lights");
            go.transform.SetParent(p.body, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.enabled = false;
            Rigs.Add(new Rig { piece = p, renderer = mr, filter = mf, transform = go.transform, order = int.MinValue });
        }
    }

    public void Tick(float dt, float alpha)
    {
        clock = Mathf.Repeat(clock + dt, ClockWrap);
        for (int i = 0; i < Rigs.Count; i++)
        {
            var r = Rigs[i];
            var p = r.piece;
            if (!p.active) continue;            // its root is inactive: nothing draws
            Sprite s = p.sr.sprite;
            if (s != r.bound) Bind(r, s);
            if (r.cell == null) continue;
            if (r.order != p.sr.sortingOrder + 1)
            {
                r.order = p.sr.sortingOrder + 1;
                r.renderer.sortingOrder = r.order;
            }
            Color c = p.sr.color;               // depth-tier light, cross-fade alpha
            float k = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) * Gain;
            r.size = Mathf.Clamp(p.size * SizePerUnit, SizeMin, SizeMax);
            mpb.Clear();
            mpb.SetFloat(IdBlinkTime, Mathf.Repeat(clock + r.offset, ClockWrap));
            mpb.SetColor(IdTint, new Color(k, k, k, c.a));
            mpb.SetFloat(IdSize, r.size);
            mpb.SetFloat(IdMinPx, MinPx);
            r.renderer.SetPropertyBlock(mpb);
        }
    }

    void Bind(Rig r, Sprite s)
    {
        r.bound = s;
        Cell cell;
        if (material == null || s == null || !cells.TryGetValue(s, out cell))
        {
            r.cell = null;
            r.renderer.enabled = false;
            return;
        }
        r.cell = cell.name;
        r.filter.sharedMesh = cell.mesh;
        r.transform.localScale = cell.scale;
        r.offset = (float)rng.NextDouble() * ClockWrap;
        r.renderer.enabled = true;
    }

    // The blink clock this rig's renderer is fed (tests).
    public float TimeOf(Rig r) { return Mathf.Repeat(clock + r.offset, ClockWrap); }

    public void Destroy()
    {
        foreach (var r in Rigs) if (r.filter != null) r.filter.sharedMesh = null;
        foreach (var m in meshes) BackdropAtlas.Kill(m);
        meshes.Clear();
        cells.Clear();
        BackdropAtlas.Kill(material);
        material = null;
    }
}
