using System.Collections.Generic;
using UnityEngine;

// SHADOWS AS WARNINGS (docs/altitude-change.md): down low, an air enemy about to come onto the board casts its shadow on the
// ground first -- AltitudeTuning.ShadowLeadBeats (one beat of LevelBeat.BeatSeconds) before it appears. The shadow is the
// enemy's own silhouette, dark, drawn on the ground (under the cloud veil and the play layer), running in along the path
// the enemy will fly and waiting where it will arrive; it goes when the enemy is there. During the low pass the only air
// enemies are the dogfight's elites (EliteDogfight), which cast one for every way in.
//
// Stepped with the backdrop's scaled dt (AltitudeChange): a PAUSE holds every shadow where it is.
public static class EntryShadows
{
    public const int Pool = 4;
    public const float Alpha = .42f, FadeIn = .12f, FadeOut = .25f;
    public const float Size = .85f;                 // of the enemy's drawn size (a shadow down on the ground)
    static readonly Vector2 Offset = new Vector2(.3f, -.46f);   // down-right, like the ship's own (the light is upper-left)

    public struct Cast
    {
        public float at;        // the clock when it was cast
        public float lead;      // seconds it leads its enemy by
        public float beat;      // the beat it was cast on (seconds)
        public Vector2 from, to;
    }

    class Shadow
    {
        public bool on;
        public int id;
        public SpriteRenderer sr;
        public Vector2 from, to;
        public float lead, travel, age, width;
    }

    static readonly Shadow[] pool = new Shadow[Pool];
    static readonly List<Cast> casts = new List<Cast>(16);
    static Transform root;
    static float clock;

    public static IReadOnlyList<Cast> Casts => casts;
    public static float Clock => clock;
    public static int Active { get { int n = 0; foreach (var s in pool) if (s != null && s.on) n++; return n; } }

    // The lead in seconds right now: ShadowLeadBeats of the level song (its beat grid, or the fallback beat).
    public static float Lead => AltitudeTuning.ShadowLeadBeats * LevelBeat.BeatSeconds;

    // An enemy drawn `width` wide with silhouette `sprite` will start in from `from` in `lead` seconds and reach `to`
    // `travel` seconds after that.
    static int ids;

    // The enemy it warned of is gone: the shadow fades out where it is.
    public static void Cancel(int id)
    {
        foreach (var s in pool)
            if (s != null && s.on && s.id == id) s.age = Mathf.Max(s.age, s.lead + s.travel);
    }

    // Returns the shadow's id (0: the pool was full), for Cancel.
    public static int CastFor(Sprite sprite, Vector2 from, Vector2 to, float lead, float travel, float width)
    {
        casts.Add(new Cast { at = clock, lead = lead, beat = LevelBeat.BeatSeconds, from = from, to = to });
        if (casts.Count > 64) casts.RemoveAt(0);
        Shadow s = null;
        for (int i = 0; i < pool.Length && s == null; i++)
        {
            if (pool[i] == null) pool[i] = new Shadow();
            if (!pool[i].on) s = pool[i];
        }
        if (s == null) return 0;
        s.id = ++ids;
        s.on = true; s.from = from; s.to = to; s.lead = Mathf.Max(0f, lead); s.travel = Mathf.Max(.05f, travel); s.age = 0f; s.width = width;
        if (s.sr == null)
        {
            if (root == null) root = new GameObject("~EntryShadows").transform;
            var go = new GameObject("Shadow");
            go.transform.SetParent(root, false);
            s.sr = go.AddComponent<SpriteRenderer>();
            s.sr.sortingOrder = AltitudeShipFx.ShadowOrder;
        }
        s.sr.sprite = sprite;
        Draw(s);
        return s.id;
    }

    public static void Step(BackdropSet set, float dt)
    {
        if (dt <= 0f) return;
        clock += dt;
        foreach (var s in pool)
        {
            if (s == null || !s.on) continue;
            s.age += dt;
            if (s.age >= s.lead + s.travel + FadeOut) { s.on = false; if (s.sr != null) s.sr.enabled = false; continue; }
            Draw(s);
        }
    }

    static void Draw(Shadow s)
    {
        if (s.sr == null) return;
        // it runs the enemy's path a beat ahead of it, and waits where the enemy will arrive
        float u = Mathf.Clamp01(s.age / s.travel);
        Vector2 p = Vector2.Lerp(s.from, s.to, u) + Offset;
        float a = Alpha * Mathf.Clamp01(s.age / FadeIn) * Mathf.Clamp01((s.lead + s.travel + FadeOut - s.age) / FadeOut);
        s.sr.enabled = s.sr.sprite != null && a > .004f;
        s.sr.transform.position = new Vector3(p.x, p.y, 0f);
        float w = s.sr.sprite != null ? s.sr.sprite.bounds.size.x : 1f;
        float k = s.width * Size / Mathf.Max(.0001f, w);
        s.sr.transform.localScale = new Vector3(k, k, 1f);
        Vector2 d = s.to - s.from;
        if (d.sqrMagnitude > 1e-4f) s.sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
        s.sr.color = new Color(0f, 0f, 0f, a);
    }

    public static void Reset()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null;
        for (int i = 0; i < pool.Length; i++) pool[i] = null;
        casts.Clear();
        clock = 0f;
    }
}
