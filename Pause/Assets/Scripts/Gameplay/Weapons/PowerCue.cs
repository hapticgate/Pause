using UnityEngine;

// Small pooled cues that make a secret power read at phone scale without ever covering the hull
// (ship-fx-restraint: thin, low glow, from the ship, the ship's own colours, no outlines):
//   PauseGlyph  two thin "pause" bars pop off the hull and fly up into the HUD pause counter (Ion Battery)
//   RingIn      a hairline ring that contracts toward the ship (Gold Magnet's pull), stopping short of the hull
//   RingOut     a hairline ring that opens outward from a point (the Flare Decoy's lure)
// Everything is drawn by a fixed pool of SpriteRenderers on gameplay time (like AttackSprite); nothing allocates
// while playing. The two sprites are built once from code.
public class PowerCue : MonoBehaviour
{
    public enum Kind { PauseGlyph, RingIn, RingOut }

    public const int Pool = 16;
    public const int Order = 91;
    public const float GlyphLife = .6f, GlyphDelay = .14f;

    static PowerCue[] pool;
    static Sprite ringSprite, glyphSprite;

    SpriteRenderer sr;
    Kind kind;
    float age, life, delay, r0, r1;
    Vector3 from, to;
    Transform follow;
    Color tint;

    public bool Active { get; private set; }
    public Kind CueKind => kind;
    public SpriteRenderer Renderer => sr;

    public static int ActiveCount(Kind k)
    {
        int n = 0;
        if (pool != null) for (int i = 0; i < pool.Length; i++) if (pool[i] != null && pool[i].Active && pool[i].kind == k) n++;
        return n;
    }

    // two bars, ~.19 x .5 units at scale 1
    public static Sprite Glyph
    {
        get
        {
            if (glyphSprite != null) return glyphSprite;
            const int W = 24, H = 32;
            var tex = NewTex(W, H);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool bar = (x >= 3 && x < 10) || (x >= 14 && x < 21);
                    bool rows = y >= 2 && y < H - 2;
                    px[y * W + x] = bar && rows ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            glyphSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);
            return glyphSprite;
        }
    }

    // a thin ring, one unit across at scale 1
    public static Sprite RingArt
    {
        get
        {
            if (ringSprite != null) return ringSprite;
            const int N = 128;
            var tex = NewTex(N, N);
            var px = new Color32[N * N];
            float c = (N - 1) * .5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (N * .5f);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - .96f) / .022f);   // ~3 px wide, soft edge
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(255f * a));
                }
            tex.SetPixels32(px);
            tex.Apply();
            ringSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), N, 0, SpriteMeshType.FullRect);
            return ringSprite;
        }
    }

    static Texture2D NewTex(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    // Builds the pool and both sprites ahead of time (scene setup of a ship that uses them).
    public static void Prewarm()
    {
        var g = Glyph; var r = RingArt;
        Acquire();
    }

    static PowerCue Acquire()
    {
        if (pool == null || pool[0] == null)
        {
            pool = new PowerCue[Pool];
            var root = new GameObject("~PowerCues").transform;
            for (int i = 0; i < Pool; i++)
            {
                var go = new GameObject("~cue");
                go.transform.SetParent(root, false);
                var c = go.AddComponent<PowerCue>();
                c.sr = go.AddComponent<SpriteRenderer>();
                go.SetActive(false);
                pool[i] = c;
            }
        }
        PowerCue oldest = pool[0];
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].Active) return pool[i];
            if (pool[i].age > oldest.age) oldest = pool[i];
        }
        return oldest;
    }

    void Begin(Kind k, Sprite s, Color c, float seconds, float wait)
    {
        kind = k;
        sr.sprite = s;
        sr.sortingOrder = Order;
        tint = c;
        age = 0f; life = Mathf.Max(.05f, seconds); delay = wait;
        sr.color = new Color(c.r, c.g, c.b, 0f);
        Active = true;
        gameObject.SetActive(true);
        Step(0f);
    }

    // Two pause bars leave the hull nose one after the other and fly into the HUD pause counter.
    public static void PauseGlyphs(int ship, Vector3 at)
    {
        Vector3 counter = PowerTrailSprite.CounterWorldPosition(at);
        var col = FxLinks.ShipColor(ship, .95f);
        for (int i = 0; i < 2; i++)
        {
            var c = Acquire();
            float side = i == 0 ? -1f : 1f;
            c.from = at + new Vector3(side * .22f, .6f, 0f);
            c.to = counter + new Vector3(side * .12f, 0f, 0f);
            c.follow = null;
            c.Begin(Kind.PauseGlyph, Glyph, col, GlyphLife, i * GlyphDelay);
        }
    }

    // A hairline ring that closes from radius r0 to r1 around `follow` (or `at`).
    public static PowerCue RingIn(Color color, Transform follow, Vector3 at, float r0, float r1, float seconds)
    {
        return Ring(Kind.RingIn, color, follow, at, r0, r1, seconds);
    }

    // A hairline ring that opens from radius r0 to r1 at `at`.
    public static PowerCue RingOut(Color color, Vector3 at, float r0, float r1, float seconds)
    {
        return Ring(Kind.RingOut, color, null, at, r0, r1, seconds);
    }

    static PowerCue Ring(Kind k, Color color, Transform follow, Vector3 at, float r0, float r1, float seconds)
    {
        var c = Acquire();
        c.r0 = r0; c.r1 = r1;
        c.from = at;
        c.follow = follow;
        c.Begin(k, RingArt, color, seconds, 0f);
        return c;
    }

    public static void StepAll(float dt)
    {
        if (pool != null) for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].Step(dt);
    }

    void Update()
    {
        if (Active) Step(ShipAttackRunner.ScaledDelta());
    }

    public void Step(float dt)
    {
        if (!Active) return;
        age += dt;
        if (age < delay) { sr.enabled = false; return; }
        sr.enabled = true;
        float k = Mathf.Clamp01((age - delay) / life);
        float a;
        if (kind == Kind.PauseGlyph)
        {
            // pops off the hull, then accelerates toward the counter with a small bow; fades only on arrival
            float e = k * k;
            Vector3 p = Vector3.Lerp(from, to, e);
            p.x += Mathf.Sin(k * Mathf.PI) * (to.x < from.x ? -.35f : .35f);
            transform.position = p;
            float pop = Mathf.Min(1f, k * 8f);
            transform.localScale = Vector3.one * Mathf.Lerp(.5f, 1.3f, pop) * Mathf.Lerp(1f, .6f, k);
            a = k < .8f ? 1f : (1f - k) / .2f;
        }
        else
        {
            float e = 1f - (1f - k) * (1f - k);
            float r = Mathf.Lerp(r0, r1, e);
            transform.position = follow != null ? follow.position : from;
            transform.localScale = Vector3.one * (r * 2f);
            a = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);
        }
        sr.color = new Color(tint.r, tint.g, tint.b, tint.a * a);
        if (k >= 1f) Stop();
    }

    public void Stop()
    {
        Active = false;
        follow = null;
        gameObject.SetActive(false);
    }
}
