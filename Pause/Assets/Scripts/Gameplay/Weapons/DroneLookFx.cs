using UnityEngine;

// THE DRONE LOOKS' OWN EFFECTS (DroneLooks): small pooled sprites over the guns' pixel particles (FloatieFx), for the cues a few pixels
// cannot carry on their own:
//
//   RETICLE  HUNTER / DEADEYE: four corner brackets snap in onto the target it just fired at and blink (they follow the target).
//   CRIT     any crit: a white-gold four-point star flash on the hit and a pixel "CRIT" tag that pops up off it, plus gold sparks.
//   RING     a quick expanding ring: a RICOCHET bounce, a PIERCE exit, BIG SHOT's thump.
//   SIPHON   STARDUST SIPHON: a drone kill pours gold dust motes that fly into the siphon drone.
//   LUCKY    LUCKY STAR: a dropped 1 that turned into a 3 sparkles green and gold where it dropped.
//
// A fixed pool (MaxSprites), built once (Prewarm), stepped by FloatieFx.Tick and cleared with it. No allocation once warm.
public static class DroneLookFx
{
    public const int MaxSprites = 32;
    public const int SortOrder = FloatieFx.SortOrder;
    public const float ReticleSeconds = .38f, CritSeconds = .55f, RingSeconds = .22f;
    public const float FxPixelsPerUnit = 40f;

    struct Item
    {
        public bool on;
        public Transform follow;
        public Vector3 pos, vel;
        public float age, life, s0, s1, spin;
        public Color colour;
        public bool blink;
    }

    static readonly Item[] items = new Item[MaxSprites];
    static readonly SpriteRenderer[] renderers = new SpriteRenderer[MaxSprites];
    static Transform root;
    static Sprite reticle, star, ring, critTag, sparkle, masteryStar;

    // Counters (tests, previews).
    public static int Reticles, CritFlashes, Rings, SiphonPours, LuckySparkles;
    public static int Active { get { int n = 0; for (int i = 0; i < items.Length; i++) if (items[i].on) n++; return n; } }

    public static void Prewarm()
    {
        Reticle(); Star(); Ring(); CritTag(); Sparkle(); MasteryStar();
        if (root == null)
        {
            root = new GameObject("~DroneLookFx").transform;
            for (int i = 0; i < MaxSprites; i++) { renderers[i] = null; items[i].on = false; }
        }
        for (int i = 0; i < MaxSprites; i++)
        {
            if (renderers[i] != null) continue;
            var go = new GameObject("~fx");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = SortOrder;
            go.SetActive(false);
            renderers[i] = sr;
        }
    }

    static int Take()
    {
        if (root == null) Prewarm();
        int oldest = 0; float age = -1f;
        for (int i = 0; i < items.Length; i++)
        {
            if (!items[i].on) return renderers[i] != null ? i : -1;
            float k = items[i].age / Mathf.Max(.001f, items[i].life);
            if (k > age) { age = k; oldest = i; }
        }
        return renderers[oldest] != null ? oldest : -1;   // full: the most nearly finished one is reused
    }

    static void Play(Sprite sprite, Vector3 at, Transform follow, float life, float s0, float s1, Color c, Vector3 vel, float spin, bool blink)
    {
        int i = Take();
        if (i < 0 || sprite == null) return;
        items[i] = new Item { on = true, follow = follow, pos = follow != null ? Vector3.zero : at, vel = vel, age = 0f, life = life, s0 = s0, s1 = s1, spin = spin, colour = c, blink = blink };
        var sr = renderers[i];
        sr.sprite = sprite;
        sr.color = c;
        sr.transform.SetPositionAndRotation(new Vector3(at.x, at.y, 0f), Quaternion.identity);
        sr.transform.localScale = Vector3.one * s0;
        sr.gameObject.SetActive(true);
    }

    // ---- the cues ----

    public static void LockOn(Transform target, Color colour, bool deadeye)
    {
        if (target == null) return;
        Reticles++;
        Play(Reticle(), target.position, target, ReticleSeconds, deadeye ? 2.1f : 1.7f, deadeye ? 1.15f : 1f, Color.Lerp(colour, Color.white, .2f), Vector3.zero, 0f, true);
    }

    public static void Crit(Vector3 at, Vector3 heading, bool mastery)
    {
        CritFlashes++;
        Play(Star(), at, null, .2f, mastery ? 1.5f : 1.2f, .35f, new Color(1f, .98f, .85f, 1f), Vector3.zero, 220f, false);
        Play(Ring(), at, null, .2f, .4f, 1.5f, DroneLooks.CritGold, Vector3.zero, 0f, false);
        Play(CritTag(), at + new Vector3(0f, .22f, 0f), null, CritSeconds, 1.25f, 1f, DroneLooks.CritGold, new Vector3(0f, 1.1f, 0f), 0f, false);
        FloatieFx.Spark(FloatieFx.Kind.Crit, at, heading, DroneLooks.CritGold);
    }

    public static void RingFlash(Vector3 at, Color colour, float size)
    {
        Rings++;
        Play(Ring(), at, null, RingSeconds, .3f * size, 1.1f * size, Color.Lerp(colour, Color.white, .35f), Vector3.zero, 0f, false);
    }

    // A siphon drone's kill: gold motes fly from the kill into the siphon drone.
    public static void SiphonPour(Vector3 from)
    {
        var battery = FloatieBattery.Current;
        int slot = DroneBuild.ActiveHolder(DroneType.Siphon);
        if (battery == null || slot < 0) return;
        SiphonPours++;
        Vector3 to = battery.BodyAt(slot);
        var sr = battery.DroneRenderer(slot);
        Transform chase = sr != null ? sr.transform : null;   // the motes follow the drone as it moves
        for (int k = 0; k < 6; k++)
        {
            float a = k * 60f * Mathf.Deg2Rad;
            FloatieFx.Seek(from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.2f, to, .55f + k * .04f, k % 2 == 0 ? DroneLooks.DustGold : Color.Lerp(DroneLooks.DustGold, Color.white, .5f), chase);
        }
    }

    // LUCKY STAR turned `count` dropped 1s into 3s here.
    public static void Lucky(Vector3 at, int count)
    {
        LuckySparkles++;
        Play(Sparkle(), at + new Vector3(-.12f, .1f, 0f), null, .6f, 1.4f, .6f, DroneLooks.LuckyGreen, new Vector3(-.3f, .6f, 0f), 160f, true);
        Play(Sparkle(), at + new Vector3(.14f, .02f, 0f), null, .55f, 1.1f, .5f, DroneLooks.MasteryGold, new Vector3(.35f, .5f, 0f), -160f, true);
        if (count > 1) Play(Sparkle(), at + new Vector3(0f, .22f, 0f), null, .6f, 1.2f, .5f, DroneLooks.LuckyGreen, new Vector3(0f, .8f, 0f), 120f, true);
        FloatieFx.Spark(FloatieFx.Kind.Lucky, at, Vector3.up, DroneLooks.LuckyGreen);
    }

    // ---- stepping ----

    public static void Tick(float dt)
    {
        for (int i = 0; i < items.Length; i++)
        {
            if (!items[i].on) continue;
            var sr = renderers[i];
            if (sr == null) { items[i].on = false; continue; }
            var it = items[i];
            it.age += dt;
            bool lost = !ReferenceEquals(it.follow, null) && (!it.follow || !it.follow.gameObject.activeInHierarchy);   // the target it followed is gone (killed, or pooled away)
            if (it.age >= it.life || lost)
            {
                items[i].on = false; sr.gameObject.SetActive(false); continue;
            }
            float k = it.age / it.life;
            it.pos += it.vel * dt;
            Vector3 at = it.follow != null ? it.follow.position + it.pos : it.pos;
            float ease = 1f - (1f - Mathf.Min(1f, k * 2.2f)) * (1f - Mathf.Min(1f, k * 2.2f));
            float s = Mathf.Lerp(it.s0, it.s1, ease);
            var c = it.colour;
            c.a = k < .6f ? 1f : 1f - (k - .6f) / .4f;
            if (it.blink && Mathf.FloorToInt(it.age * 20f) % 3 == 2) c.a *= .35f;
            sr.color = c;
            sr.transform.SetPositionAndRotation(new Vector3(at.x, at.y, 0f), it.spin != 0f ? Quaternion.Euler(0f, 0f, it.spin * it.age) : Quaternion.identity);
            sr.transform.localScale = new Vector3(s, s, 1f);
            items[i] = it;
        }
    }

    public static void Clear()
    {
        for (int i = 0; i < items.Length; i++)
        {
            items[i].on = false;
            if (renderers[i] != null) renderers[i].gameObject.SetActive(false);
        }
    }

    // ---- the art (white, so the renderer's colour tints it; an ink keyline where it must read on bright worlds) ----

    static Sprite Make(string[] map, string name, bool ink)
    {
        int h = map.Length, w = 0;
        for (int r = 0; r < h; r++) w = Mathf.Max(w, map[r].Length);
        int pad = ink ? 1 : 0;
        int W = w + 2 * pad, H = h + 2 * pad;
        var px = new Color32[W * H];
        for (int r = 0; r < h; r++)
            for (int c = 0; c < map[r].Length; c++)
            {
                char ch = map[r][c];
                if (ch == '.') continue;
                byte v = ch == '#' ? (byte)255 : (byte)200;
                px[(H - 1 - (r + pad)) * W + c + pad] = new Color32(v, v, v, ch == '+' ? (byte)170 : (byte)255);
            }
        if (ink)
        {
            var src = (Color32[])px.Clone();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (src[i].a > 0) continue;
                    if ((x > 0 && src[i - 1].a == 255) || (x < W - 1 && src[i + 1].a == 255) || (y > 0 && src[i - W].a == 255) || (y < H - 1 && src[i + W].a == 255))
                        px[i] = new Color32(14, 10, 26, 220);
                }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), FxPixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.name = name; s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    public static Sprite Reticle()
    {
        if (reticle != null) return reticle;
        reticle = Make(new[]
        {
            "####.....####",
            "#...........#",
            "#...........#",
            "#...........#",
            ".............",
            ".............",
            "......#......",
            ".............",
            ".............",
            "#...........#",
            "#...........#",
            "#...........#",
            "####.....####",
        }, "drone_reticle", true);
        return reticle;
    }

    public static Sprite Star()
    {
        if (star != null) return star;
        star = Make(new[]
        {
            ".......#.......",
            ".......#.......",
            "......+#+......",
            "......+#+......",
            ".....+###+.....",
            "......###......",
            "..+++#####+++..",
            "###############",
            "..+++#####+++..",
            "......###......",
            ".....+###+.....",
            "......+#+......",
            "......+#+......",
            ".......#.......",
            ".......#.......",
        }, "drone_crit_star", false);
        return star;
    }

    public static Sprite Ring()
    {
        if (ring != null) return ring;
        const int n = 17;
        var map = new string[n];
        var sb = new System.Text.StringBuilder(n);
        float c = (n - 1) * .5f;
        for (int y = 0; y < n; y++)
        {
            sb.Length = 0;
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                sb.Append(r >= 6.6f && r <= 8.2f ? '#' : r >= 5.8f && r < 6.6f ? '+' : '.');
            }
            map[y] = sb.ToString();
        }
        ring = Make(map, "drone_ring", false);
        return ring;
    }

    public static Sprite CritTag()
    {
        if (critTag != null) return critTag;
        critTag = Make(new[]
        {
            ".##.##..###.###",
            "#...#.#..#...#.",
            "#...##...#...#.",
            "#...#.#..#...#.",
            ".##.#.#.###..#.",
        }, "drone_crit_tag", true);
        return critTag;
    }

    public static Sprite Sparkle()
    {
        if (sparkle != null) return sparkle;
        sparkle = Make(new[]
        {
            "...#...",
            "...#...",
            "..+#+..",
            "###.###",
            "..+#+..",
            "...#...",
            "...#...",
        }, "drone_sparkle", true);
        return sparkle;
    }

    // The MASTERY star the notch arc and the HUD strip wear (a level-6 drone).
    public static Sprite MasteryStar()
    {
        if (masteryStar != null) return masteryStar;
        masteryStar = Make(new[]
        {
            "....#....",
            "....#....",
            "...###...",
            "#########",
            ".#######.",
            "..#####..",
            "..##.##..",
            ".##...##.",
            ".#.....#.",
        }, "drone_mastery_star", true);
        return masteryStar;
    }
}
