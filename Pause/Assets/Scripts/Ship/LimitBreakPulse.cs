using UnityEngine;

// THE LIMIT BREAK PULSE: a small electric crackle round a limit-broken ship (ShipLimitBreak.IsBroken), in the Space Dock berth
// and in the run. Procedural, no new art: the Volt Viper's banded arc texture (VoltArcs.ArcArt, point-filtered, so it stays
// crisp pixel art) on short jagged LineRenderers, plus tiny contact stars, the same vocabulary as VoltArcs / the shot atom ARC.
//
//   PULSE   every PulseEvery seconds Arcs short arcs (ArcSpan of the rim each) crackle round an ellipse just outside the hull,
//           crawling one way, re-jagging every JagEvery (the flicker), for PulseSeconds; the ring swells by Swell as it fades.
//   IDLE    between pulses one tiny spark star blinks at a random rim point every SparkEvery (SparkSeconds long).
//   KICK    Kick() starts a pulse now (an OVERCHARGE bonus level in the run, a limit-break purchase in the dock).
//
// Ship FX rule (ship-fx-restraint): thin, low glow, never over the hull: the rim sits RimReach x the hull's half-size out and the
// lines are a hair thinner than a weapon arc (OuterWidth vs VoltArcs.OuterWidth). Points snap to the hull's texel grid so the
// lines land on whole art pixels. In a run it steps on scaled time (frozen with the world); the dock passes unscaled time.
[DisallowMultipleComponent]
public sealed class LimitBreakPulse : MonoBehaviour
{
    public const float PulseEvery = 2.4f, PulseSeconds = .5f;
    public const int Arcs = 3, ArcPoints = 6;
    public const float ArcSpan = 55f;            // degrees of the rim one arc covers
    public const float CrawlDegPerSec = 240f;    // how fast the arcs run round the rim during a pulse
    public const float JagEvery = .05f;
    public const float RimReach = 1.12f;         // the rim, x the hull's half-size (just outside the hull)
    public const float Jitter = .22f;            // radial jag, x the rim's thickness band (a share of the half-size)
    public const float Swell = .1f;              // the ring grows this share over a pulse
    public const float SparkEvery = .7f, SparkSeconds = .08f;
    public const float OuterWidth = .1f, CoreWidth = .035f, StarSize = .14f, StarWidth = .03f;

    int shipId;
    SpriteRenderer hull;
    bool unscaled;
    LineRenderer[] outer, core;
    LineRenderer spark;
    float clock, pulseAge = -1f, jagIn, sparkIn = SparkEvery, sparkAge = -1f, crawl;
    Vector2 sparkAt;
    readonly Vector2[][] shape = new Vector2[Arcs][];
    float texel = .01f;

    public int Ship => shipId;
    public bool Pulsing => pulseAge >= 0f;
    public int Pulses { get; private set; }
    public int Jags { get; private set; }
    public bool SparkLive => sparkAge >= 0f;
    public LineRenderer OuterLine(int i) => outer != null && i >= 0 && i < outer.Length ? outer[i] : null;
    public float RimRadiusX { get; private set; }
    public float RimRadiusY { get; private set; }

    static Material plain, banded;
    static bool bandedMissing;

    // Puts the pulse on `ship` (its largest sprite is the hull) for ship `id`. `unscaledTime`: the dock (not frozen by the run).
    public static LimitBreakPulse Attach(GameObject ship, int id, bool unscaledTime = false, SpriteRenderer hullRenderer = null)
    {
        if (ship == null) return null;
        var pulse = ship.GetComponent<LimitBreakPulse>();
        if (pulse == null) pulse = ship.AddComponent<LimitBreakPulse>();
        pulse.shipId = id;
        pulse.unscaled = unscaledTime;
        // the hull: the one given, else the ship's own sprite, else its largest active one
        var own = ship.GetComponent<SpriteRenderer>();
        pulse.hull = hullRenderer != null ? hullRenderer : own != null && own.sprite != null ? own : LargestSprite(ship);
        pulse.Build();
        pulse.enabled = true;
        return pulse;
    }

    // Removes it (a ship that is no longer limit broken: a cloud restore to an older save, developer mode off).
    public static void Detach(GameObject ship)
    {
        if (ship == null) return;
        var pulse = ship.GetComponent<LimitBreakPulse>();
        if (pulse == null) return;
        pulse.Teardown();
        if (Application.isPlaying) Destroy(pulse); else DestroyImmediate(pulse);
    }

    // Attached or removed to match the ship's state (the dock calls it on every refresh).
    public static LimitBreakPulse Sync(GameObject ship, int id, bool unscaledTime, SpriteRenderer hullRenderer = null)
    {
        if (ship == null) return null;
        if (!ShipLimitBreak.IsBroken(id)) { Detach(ship); return null; }
        var pulse = ship.GetComponent<LimitBreakPulse>();
        return pulse != null && pulse.shipId == id ? pulse : Attach(ship, id, unscaledTime, hullRenderer);
    }

    // A pulse now (the overcharge bonus, a purchase).
    public static void Kick(GameObject ship)
    {
        var pulse = ship != null ? ship.GetComponent<LimitBreakPulse>() : null;
        if (pulse != null) pulse.StartPulse();
    }

    static SpriteRenderer LargestSprite(GameObject ship)
    {
        SpriteRenderer best = null;
        float area = -1f;
        foreach (var r in ship.GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (r.sprite == null) continue;
            var e = r.sprite.bounds.extents;
            float a = e.x * e.y * r.transform.lossyScale.x * r.transform.lossyScale.y;
            if (a > area) { area = a; best = r; }
        }
        return best;
    }

    static Material Plain()
    {
        if (plain == null) plain = new Material(Shader.Find("Sprites/Default"));
        return plain;
    }

    static Material Banded()
    {
        if (banded != null) return banded;
        if (bandedMissing) return null;
        var tex = Resources.Load<Texture2D>(VoltArcs.ArcArt);
        if (tex == null) { bandedMissing = true; return null; }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        banded = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        return banded;
    }

    public bool Textured => outer != null && outer[0] != null && banded != null && outer[0].sharedMaterial == banded;

    void Build()
    {
        if (outer != null && outer[0] != null) { Measure(); return; }
        var root = transform.Find("~LimitBreakPulse");
        if (root == null) { root = new GameObject("~LimitBreakPulse").transform; root.SetParent(transform, false); }
        outer = new LineRenderer[Arcs];
        core = new LineRenderer[Arcs];
        int order = (hull != null ? hull.sortingOrder : 0) + 1;
        int layer = hull != null ? hull.sortingLayerID : 0;
        var tex = Banded();
        for (int i = 0; i < Arcs; i++)
        {
            outer[i] = Line(root, "outer" + i, OuterWidth, order, layer, ArcPoints);
            core[i] = Line(root, "core" + i, CoreWidth, order + 1, layer, ArcPoints);
            if (tex != null)
            {
                outer[i].sharedMaterial = tex;
                outer[i].textureMode = LineTextureMode.Tile;
                outer[i].textureScale = new Vector2(1f / (VoltArcs.OuterWidth * 2f), 1f);
                core[i].enabled = false;   // the band carries its own white core
            }
            shape[i] = new Vector2[ArcPoints];
        }
        spark = Line(root, "spark", StarWidth, order + 1, layer, 5);
        Measure();
        Hide();
        sparkIn = SparkEvery * .5f;
    }

    void Teardown()
    {
        var root = transform.Find("~LimitBreakPulse");
        if (root != null) { if (Application.isPlaying) Destroy(root.gameObject); else DestroyImmediate(root.gameObject); }
        outer = core = null; spark = null;
    }

    static LineRenderer Line(Transform parent, string name, float width, int order, int layer, int points)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = Plain();
        lr.useWorldSpace = true;
        lr.startWidth = lr.endWidth = width;
        lr.numCapVertices = 0;
        lr.numCornerVertices = 0;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sortingLayerID = layer;
        lr.sortingOrder = order;
        lr.positionCount = points;
        return lr;
    }

    // The rim: an ellipse round the hull's sprite (in world units), and the texel the points snap to.
    void Measure()
    {
        Vector2 half = new Vector2(.3f, .3f);
        if (hull != null && hull.sprite != null)
        {
            var e = hull.sprite.bounds.extents;
            var s = hull.transform.lossyScale;
            half = new Vector2(Mathf.Abs(e.x * s.x), Mathf.Abs(e.y * s.y));
            texel = Mathf.Max(.002f, Mathf.Abs(s.x) / Mathf.Max(1f, hull.sprite.pixelsPerUnit));
        }
        float r = Mathf.Max(half.x, half.y);
        // a nearly round rim (the hull may be turned in a side berth): mostly its longest half-size
        RimRadiusX = (half.x * .35f + r * .65f) * RimReach;
        RimRadiusY = (half.y * .35f + r * .65f) * RimReach;
    }

    Vector3 Centre => hull != null ? hull.bounds.center : transform.position;

    public void StartPulse()
    {
        if (outer == null) return;
        pulseAge = 0f; jagIn = JagEvery; crawl = Random.Range(0f, 360f); Jag(); Jags++;
        Pulses++;
    }

    void Update()
    {
        Step(unscaled ? Time.unscaledDeltaTime : Time.deltaTime);
    }

    // One frame (tests and previews call it directly).
    public void Step(float dt)
    {
        if (outer == null) return;
        if (dt <= 0f) { Draw(); return; }
        if (!unscaled && buttonClicks.playerDied) { Hide(); return; }
        if (pulseAge < 0f)
        {
            clock += dt;
            if (clock >= PulseEvery) { clock = 0f; StartPulse(); }   // (it runs from the next frame)
        }
        else
        {
            pulseAge += dt;
            crawl += CrawlDegPerSec * dt;
            if (pulseAge >= PulseSeconds) { pulseAge = -1f; clock = 0f; }
            else
            {
                jagIn -= dt;
                if (jagIn <= 0f) { jagIn = JagEvery; Jag(); Jags++; }
            }
        }
        sparkIn -= dt;
        if (sparkAge >= 0f) { sparkAge += dt; if (sparkAge >= SparkSeconds) sparkAge = -1f; }
        else if (sparkIn <= 0f && pulseAge < 0f)
        {
            sparkIn = SparkEvery * Random.Range(.7f, 1.3f);
            sparkAge = 0f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            sparkAt = new Vector2(Mathf.Cos(a) * RimRadiusX, Mathf.Sin(a) * RimRadiusY);
        }
        Draw();
    }

    // Fresh jags for every arc: points along its span of the rim, pushed in / out by a random share of Jitter.
    void Jag()
    {
        float band = Mathf.Min(RimRadiusX, RimRadiusY) * Jitter;
        for (int i = 0; i < Arcs; i++)
        {
            for (int p = 0; p < ArcPoints; p++)
            {
                float f = p / (float)(ArcPoints - 1);
                float taper = Mathf.Sin(f * Mathf.PI);
                shape[i][p] = new Vector2(f, Random.Range(-1f, 1f) * band * taper);
            }
        }
    }

    Vector3 Snap(Vector3 v)
    {
        return new Vector3(Mathf.Round(v.x / texel) * texel, Mathf.Round(v.y / texel) * texel, v.z);
    }

    void Draw()
    {
        if (outer == null) return;
        Vector3 c = Centre;
        bool on = pulseAge >= 0f;
        float life = on ? Mathf.Clamp01(1f - pulseAge / PulseSeconds) : 0f;
        // stepped flicker, like VoltArcs: alternate full / .78 between half-jags
        float flicker = on && (Mathf.FloorToInt(pulseAge / (JagEvery * .5f)) & 1) == 1 ? .78f : 1f;
        float k = Mathf.Sqrt(life) * flicker;
        float grow = 1f + Swell * (1f - life);
        for (int i = 0; i < Arcs; i++)
        {
            outer[i].enabled = on;
            if (core[i] != null) core[i].enabled = on && !Textured;
            if (!on) continue;
            float start = crawl + i * 360f / Arcs;
            for (int p = 0; p < ArcPoints; p++)
            {
                float deg = start + shape[i][p].x * ArcSpan;
                float rad = deg * Mathf.Deg2Rad;
                float rx = RimRadiusX * grow + shape[i][p].y, ry = RimRadiusY * grow + shape[i][p].y;
                var at = Snap(c + new Vector3(Mathf.Cos(rad) * rx, Mathf.Sin(rad) * ry, 0f));
                outer[i].SetPosition(p, at);
                core[i].SetPosition(p, at);
            }
            Color o = Textured ? Color.white : ShipLimitBreak.Electric;
            o.a *= k;
            outer[i].startColor = outer[i].endColor = o;
            Color w = ShipLimitBreak.ElectricCore; w.a *= k;
            core[i].startColor = core[i].endColor = w;
        }
        bool sparkOn = sparkAge >= 0f;
        spark.enabled = sparkOn;
        if (sparkOn)
        {
            Vector3 at = c + (Vector3)sparkAt;
            float r = StarSize * .5f;
            spark.SetPosition(0, Snap(at + new Vector3(-r, 0f))); spark.SetPosition(1, Snap(at + new Vector3(r, 0f)));
            spark.SetPosition(2, Snap(at)); spark.SetPosition(3, Snap(at + new Vector3(0f, -r))); spark.SetPosition(4, Snap(at + new Vector3(0f, r)));
            Color s = ShipLimitBreak.ElectricCore; s.a = 1f - sparkAge / SparkSeconds * .5f;
            spark.startColor = spark.endColor = s;
        }
    }

    void Hide()
    {
        if (outer == null) return;
        for (int i = 0; i < Arcs; i++) { outer[i].enabled = false; if (core[i] != null) core[i].enabled = false; }
        if (spark != null) spark.enabled = false;
    }

    void OnDisable() { Hide(); }
}
