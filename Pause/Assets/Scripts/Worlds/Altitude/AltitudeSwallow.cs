using System.Collections.Generic;
using UnityEngine;

// THE BOARD IS SWALLOWED BY THE CLOUD (docs/altitude-change.md, "The descent"; user, playtest of #615: "something scary in the
// middle of a fight as enemies disappear in the clouds as player is pulled down"). On the dive's first frame the fight is
// taken off the board -- every hazard (its ClearTarget, not scenery) and every elite goes, as for a planetfall
// (Planetfall.ClearBoard) but with no blast and nothing paid; the hostile shots fizzle (ShotPop); the themed area hazards
// go (AttackPools.ClearAll) -- and what was on screen is seen SINKING into the cloud instead of vanishing: a ghost of each
// one (its own sprites, as drawn that frame) shrinks away from the camera toward the view's middle, drifts down, steps through
// the world's cloud tones in dither-like steps (SinkSteps), and part-way through drops UNDER the cloud banks
// (AltitudeClouds.UnderOrder - 1), so the near bank rushing up covers it.
//
// Purely visual: the ghosts have no collider, no script and no score; the real objects are gone on the first frame. Pooled
// (Ghosts renderers, built a few a frame while "DESCENDING" is up): a frame of the sink allocates nothing. Stepped with the
// backdrop's scaled dt: a PAUSE holds it.
public static class AltitudeSwallow
{
    public const int Ghosts = 48, PerObject = 6;
    public const float SinkSeconds = .9f;      // the sink, from the dive's first frame
    public const float CoverAt = .35f;         // of the sink: the ghost drops under the cloud banks
    public const float Shrink = .65f;          // it ends this much smaller (away from the camera) ...
    public const float Inward = .35f;          // ... this much nearer the view's middle (the vanishing point) ...
    public const float Fall = .7f;             // ... and this far lower (world units)
    public const int SinkSteps = 5;            // the tone steps: itself, then lighter, mid, shadow and thin cloud
    public const int GhostOrder = AltitudeClouds.UnderOrder - 1;

    struct Ghost { public Vector3 p0, s0; public Quaternion r0; public Color c0; public int order0; public bool on; }

    static readonly Ghost[] ghosts = new Ghost[Ghosts];
    static SpriteRenderer[] sr;
    static Transform root;
    static int built;
    static float clock;
    static bool sinking;
    static Vector3 centre;
    static Color light = Color.white, mid = Color.white, shadow = Color.gray;
    static readonly List<ClearTarget> board = new List<ClearTarget>(64);
    static readonly List<SpriteRenderer> parts = new List<SpriteRenderer>(16);

    // Tests: the view instead of the main camera's (centre, half sizes).
    public static System.Func<Rect> ViewOverride;

    public static bool Sinking => sinking;
    public static float Progress => sinking ? Mathf.Clamp01(clock / SinkSeconds) : 0f;
    public static int Swallowed { get; private set; }      // hazards and elites taken off the board by the last dive
    public static int Fizzled { get; private set; }        // hostile shots popped
    public static int GhostsShown { get; private set; }    // ghosts the last dive drew
    public static int GhostsOn { get; private set; }       // ghosts drawn this frame
    public static SpriteRenderer GhostRenderer(int i) { return sr != null && i >= 0 && i < sr.Length ? sr[i] : null; }

    // A few renderers a frame while the warning is up (the dive's first frame builds nothing).
    public static void WarmStep(int count = 8)
    {
        EnsureRoot();
        for (int k = 0; k < count && built < Ghosts; k++, built++)
        {
            var go = new GameObject("Ghost" + built);
            go.transform.SetParent(root, false);
            sr[built] = go.AddComponent<SpriteRenderer>();
            sr[built].enabled = false;
        }
    }
    public static bool Warmed => root != null && built >= Ghosts;

    static void EnsureRoot()
    {
        if (root != null) return;
        root = new GameObject("~AltitudeSwallow").transform;
        var wb = WorldBackdrop.Instance;
        if (wb != null) root.SetParent(wb.transform, false);
        sr = new SpriteRenderer[Ghosts];
        built = 0;
    }

    static Rect View()
    {
        if (ViewOverride != null) return ViewOverride();
        var cam = CameraFit.Main != null ? CameraFit.Main : Camera.main;
        if (cam == null || !cam.orthographic) return new Rect(-99f, -99f, 198f, 198f);
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        return new Rect(c.x - w, c.y - h, 2f * w, 2f * h);
    }

    // The dive's first frame: the board goes, what was on screen sinks into the cloud.
    public static void Begin()
    {
        while (!Warmed) WarmStep(Ghosts);
        for (int i = 0; i < Ghosts; i++) { ghosts[i].on = false; sr[i].enabled = false; }
        var clouds = AltitudeChange.Clouds;
        if (clouds != null)
        {
            var p = clouds.Colors;
            light = p.light; mid = p.mid; shadow = p.shadow;
        }
        Rect view = View();
        centre = view.center;
        int next = 0;
        Swallowed = 0; Fizzled = 0;
        board.Clear();
        board.AddRange(ClearTarget.Live);
        foreach (var target in board)
        {
            if (target == null || target.IsScenery || target.IsShotHitbox || !ClearTarget.IsHazard(target.gameObject)) continue;
            var go = target.gameObject;
            if (view.Contains((Vector2)go.transform.position)) next = Snapshot(go, next);
            ClearTarget.Release(go);
            BossUtil.Kill(go);
            Swallowed++;
        }
        board.Clear();
        var elites = EliteShip.Live;
        for (int i = elites.Count - 1; i >= 0; i--)
        {
            var e = elites[i];
            if (e == null) continue;
            if (view.Contains((Vector2)e.transform.position)) next = Snapshot(e.gameObject, next);
            BossUtil.Kill(e.gameObject);
            Swallowed++;
        }
        var shots = HostileShots.All;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = i < shots.Count ? shots[i] : null;
            if (s != null && s.ShotCollidable) { s.ShotPop(s.ShotPosition); Fizzled++; }
        }
        AttackPools.ClearAll();
        GhostsShown = next;
        clock = 0f;
        sinking = next > 0;
        Step(0f);
    }

    // A ghost of each sprite the object is drawing now (up to PerObject of them).
    static int Snapshot(GameObject go, int next)
    {
        parts.Clear();
        go.GetComponentsInChildren(false, parts);
        int taken = 0;
        for (int i = 0; i < parts.Count && taken < PerObject && next < Ghosts; i++)
        {
            var src = parts[i];
            if (src == null || !src.enabled || src.sprite == null || src.color.a <= .01f) continue;
            var g = sr[next];
            g.sprite = src.sprite;
            g.sharedMaterial = src.sharedMaterial;
            g.flipX = src.flipX; g.flipY = src.flipY;
            g.sortingLayerID = src.sortingLayerID;
            var t = src.transform;
            ghosts[next] = new Ghost { p0 = t.position, s0 = t.lossyScale, r0 = t.rotation, c0 = src.color, order0 = src.sortingOrder, on = true };
            next++; taken++;
        }
        parts.Clear();
        return next;
    }

    // One frame (AltitudeChange.Step), dt scaled.
    public static void Step(float dt)
    {
        GhostsOn = 0;
        if (!sinking) return;
        clock += Mathf.Max(0f, dt);
        float u = Mathf.Clamp01(clock / SinkSeconds);
        float e = AltitudePass.Ease(u);
        int step = Mathf.Min(SinkSteps - 1, Mathf.FloorToInt(u * SinkSteps));
        for (int i = 0; i < Ghosts; i++)
        {
            if (!ghosts[i].on) continue;
            var g = sr[i];
            if (u >= 1f) { g.enabled = false; ghosts[i].on = false; continue; }
            var gh = ghosts[i];
            var t = g.transform;
            Vector3 p = centre + (gh.p0 - centre) * (1f - Inward * e);
            t.position = new Vector3(p.x, p.y - Fall * u * u, gh.p0.z);
            t.rotation = gh.r0;
            float k = 1f - Shrink * e;
            SetWorldScale(t, gh.s0 * k);
            g.color = Tone(gh.c0, step);
            g.sortingOrder = u >= CoverAt ? GhostOrder : gh.order0;
            g.enabled = true;
            GhostsOn++;
        }
        if (u >= 1f) sinking = false;
    }

    // The sink's tones: itself, then into the cloud's light, mid and shadow, then a thin wisp of cloud.
    public static Color Tone(Color own, int step)
    {
        switch (step)
        {
            case 0: return own;
            case 1: return Color.Lerp(own, light, .4f);
            case 2: { var c = Color.Lerp(own, mid, .7f); c.a = own.a * .85f; return c; }
            case 3: { var c = Color.Lerp(own, shadow, .85f); c.a = own.a * .6f; return c; }
            default: { var c = mid; c.a = own.a * .3f; return c; }
        }
    }

    static void SetWorldScale(Transform t, Vector3 world)
    {
        var parent = t.parent;
        Vector3 ps = parent != null ? parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(world.x / Mathf.Max(1e-4f, ps.x), world.y / Mathf.Max(1e-4f, ps.y), 1f);
    }

    public static void Reset()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null; sr = null; built = 0;
        for (int i = 0; i < Ghosts; i++) ghosts[i].on = false;
        sinking = false; clock = 0f; GhostsOn = 0;
    }

    public static void ResetCounters() { Swallowed = Fizzled = GhostsShown = 0; }
}
