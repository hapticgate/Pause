using UnityEngine;

// THE ARC SPAN (Spire's Arc Rigger; a new hazard on the shared AttackHazard base, docs/world-attacks-design.md 0.1 / 0.2).
//
// Two pylon posts and the cobalt arc between them.
//
//   Tell   (>= .7 s, FR1) the dotted outline of the arc's exact hit quad is drawn from the first frame (>= .4 s before live), the two
//          posts fly out of the rigger's launchers to the spots locked when the tell started, and plant. The spots are NEVER aimed at
//          the pilot (the attack picks them from a fixed rota); they stay in world space on the row the pilot was in (Spec.ride 0), like a strike lane.
//   Live   the arc crackles between the posts for LiveSeconds (a stepped zig-zag, white core in a cobalt body, 8 fps). The posts are
//          shootable (IShipAttackTarget): one hit on either CUTS the arc at once (the counter), both posts burn out in a spark.
//   After  uncut, the posts stay planted a little longer (PostSeconds) as plain obstacles (they hurt on touch, shot down they go),
//          then they burn out.
//
// The hit shape is one thin quad along the arc (AttackShape.AddQuad); the posts are two small circle triggers tagged "Enimey" that are
// AttackHazardHitboxes of this hazard (a shield spends the pulse, nothing is destroyed on a ram).
[System.Serializable]
public struct ArcSpec
{
    public float hitHalf;       // half the arc's hit thickness (u)
    public float liveSeconds;   // the arc's burn
    public float postSeconds;   // the posts' life after an uncut arc
    public float postRadius;    // a post's hit radius (u)
    public float flySeconds;    // the posts' flight out of the launchers (inside the tell)
    public float ride;          // share of the board's scroll the span keeps (0: world space, 1: planted on the board)
    public int world;

    public static ArcSpec Standard(int world) => new ArcSpec
    {
        hitHalf = .14f, liveSeconds = 2.2f, postSeconds = 2.4f, postRadius = .2f, flySeconds = .55f, ride = 0f, world = world,   // (ride 0: in world space like a strike lane, on the row the pilot was in)
    };
}

public sealed class AttackArcSpan : AttackHazard
{
    public const int Segments = 9, PoolSize = 2;
    public const int SortBody = 12, SortPost = 13;
    public const float DrawThickness = .3f, CoreThickness = .09f;
    public const float FadeSeconds = .25f, FlickerFps = 8f;
    public const float MinSpan = .6f;

    static readonly System.Func<Transform, AttackArcSpan> maker = Create;
    public static AttackPool<AttackArcSpan> Pool => AttackPools.Get("arcspans", PoolSize, maker);

    static AttackArcSpan Create(Transform root)
    {
        var go = new GameObject("AttackArcSpan");
        go.transform.SetParent(root, false);
        var s = go.AddComponent<AttackArcSpan>();
        s.body = new SpriteRenderer[Segments];
        s.core = new SpriteRenderer[Segments];
        for (int i = 0; i < Segments; i++)
        {
            s.body[i] = AttackRenderer.CreateDisabled(go.transform, "Arc" + i, SortBody);
            s.core[i] = AttackRenderer.CreateDisabled(go.transform, "Core" + i, SortBody + 1);
        }
        for (int i = 0; i < 2; i++)
        {
            s.post[i] = AttackRenderer.CreateDisabled(go.transform, "Post" + i, SortPost);
            var hb = s.BuildAuxHitbox("ArcPostHit" + i, go.transform);
            var col = hb.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.enabled = false;
            var tg = hb.AddComponent<ArcPostTarget>();
            tg.span = s; tg.index = i;
            s.postHit[i] = col;
        }
        s.Register();
        go.SetActive(false);
        return s;
    }

    // Takes a span from the pool and starts its tell: posts fly from `fromA` / `fromB` (the launcher tips) to `a` / `b` (world space). Null: busy.
    public static AttackArcSpan Arm(ArcSpec spec, Vector2 fromA, Vector2 fromB, Vector2 a, Vector2 b, float tellSeconds, GameObject shooter)
    {
        var s = Pool.Take();
        if (s == null) return null;
        s.Setup(spec, fromA, fromB, a, b, tellSeconds, shooter);
        return s;
    }

    // ---- instance ----

    SpriteRenderer[] body, core;
    readonly SpriteRenderer[] post = new SpriteRenderer[2];
    readonly CircleCollider2D[] postHit = new CircleCollider2D[2];
    readonly Vector2[] from = new Vector2[2], at = new Vector2[2];
    readonly bool[] gone = new bool[2];
    readonly Sprite[] postSprites = new Sprite[2];
    ArcSpec spec;
    float afterFor, fade, flySeconds;
    bool cut;
    // the painted look (Resources/Attacks/<World>/<w>_attack_arc.png: four 256 x 64 crackle frames at y 0, two 64 x 96 posts at y 64); null: the procedural drawing below
    readonly Sprite[] arcSprites = new Sprite[4];
    bool painted;
    public const string ArcFile = "arc";
    public const float PaintedTile = 1.6f, PaintedThickness = .8f, PaintedFps = 12f, PostLift = -.17f;
    public bool Painted => painted;

    public override float ThreatWeight => 2f;
    protected override string Label => "arc span";
    public ArcSpec Spec => spec;
    public bool Cut => cut;
    public Vector2 PostA => at[0];
    public Vector2 PostB => at[1];
    public bool PostPlanted(int i) => i >= 0 && i < 2 && !gone[i] && postHit[i] != null && postHit[i].enabled;
    public bool PostShown(int i) => i >= 0 && i < 2 && post[i] != null && post[i].enabled;
    public SpriteRenderer PostRenderer(int i) => post[i];
    public CircleCollider2D PostCollider(int i) => postHit[i];
    public float LiveSeconds => spec.liveSeconds;
    public float Length => Vector2.Distance(at[0], at[1]);

    void Setup(ArcSpec s, Vector2 fa, Vector2 fb, Vector2 a, Vector2 b, float tellSeconds, GameObject by)
    {
        spec = s;
        spec.hitHalf = Mathf.Max(.05f, s.hitHalf);
        spec.liveSeconds = Mathf.Max(.3f, s.liveSeconds);
        flySeconds = Mathf.Min(Mathf.Max(.2f, s.flySeconds), Mathf.Max(.2f, tellSeconds - AttackPreview.MinLead));
        from[0] = fa; from[1] = fb; at[0] = a; at[1] = b;
        gone[0] = gone[1] = false;
        cut = false;
        afterFor = 0f;
        fade = 0f;
        bool bold = ShotOutline.UseBold;
        for (int i = 0; i < 2; i++) postSprites[i] = PostSprite(s.world, i, bold);
        painted = AttackArt.Has(s.world, ArcFile);
        for (int i = 0; i < 4; i++) arcSprites[i] = painted ? AttackArt.CellAt(s.world, ArcFile, i * 256, 0, 256, 64) : null;
        painted = painted && arcSprites[0] != null && arcSprites[3] != null;
        BeginTell(tellSeconds, by, s.world);
    }

    // The pylon post: a brass foot, a gunmetal mast, a ceramic insulator tipped with the world's cue (2 frames: the lamp blinks).
    public static Sprite PostSprite(int world, int frame, bool bold)
    {
        var art = AttackArt.CellAt(world, ArcFile, (frame & 1) * 64, 64, 64, 96);   // (the painted post: brass foot, gunmetal mast, ceramic insulator, blinking cobalt lamp)
        if (art != null) return art;
        Color32 body = AttackHazardArt.PinkBody(world), hot = AttackHazardArt.CoreA(world);
        return AttackHazardArt.Made("ArcPost" + world + "_" + frame + (bold ? "b" : ""), 12, 16, 40f, new Vector2(.5f, .5f), (px, w, h) =>
        {
            var brass = new Color32(176, 138, 58, 255); var brassDk = new Color32(110, 82, 34, 255);
            var steel = new Color32(92, 100, 118, 255); var steelDk = new Color32(54, 60, 76, 255);
            var cer = new Color32(228, 236, 246, 255);
            for (int x = 2; x < 10; x++) { AttackHazardArt.Dot(px, w, h, x, 0, brassDk); AttackHazardArt.Dot(px, w, h, x, 1, brass); AttackHazardArt.Dot(px, w, h, x, 2, brassDk); }
            for (int y = 3; y < 10; y++) for (int x = 4; x < 8; x++) AttackHazardArt.Dot(px, w, h, x, y, (x + y) % 2 == 0 ? steel : steelDk);
            for (int y = 10; y < 13; y++) for (int x = 3; x < 9; x++) AttackHazardArt.Dot(px, w, h, x, y, cer);
            for (int y = 13; y < 16; y++) for (int x = 4; x < 8; x++) AttackHazardArt.Dot(px, w, h, x, y, frame == 0 ? hot : body);
            AttackHazardArt.Dot(px, w, h, 5, 14, frame == 0 ? (Color32)Color.white : hot);
            AttackHazardArt.Dot(px, w, h, 6, 14, frame == 0 ? (Color32)Color.white : hot);
        }, bold);
    }

    // The posts' world positions at `k` of the flight (0..1), a decelerating arc.
    Vector2 PostPos(int i, float k)
    {
        k = Mathf.Clamp01(k);
        float e = 1f - (1f - k) * (1f - k);
        Vector2 p = Vector2.Lerp(from[i], at[i], e);
        p.y += Mathf.Sin(k * Mathf.PI) * .35f;
        return p;
    }

    void BuildShape()
    {
        shape.Clear();
        shape.AddQuad(at[0], at[1], spec.hitHalf, true);
    }

    protected override void OnArmed()
    {
        BuildShape();
        for (int i = 0; i < Segments; i++) { body[i].enabled = false; core[i].enabled = false; }
        for (int i = 0; i < 2; i++) { postHit[i].enabled = false; post[i].enabled = false; }
        PlacePosts(0f);
    }

    void PlacePosts(float flyK)
    {
        for (int i = 0; i < 2; i++)
        {
            if (gone[i]) { post[i].enabled = false; postHit[i].enabled = false; continue; }
            Vector2 p = flyK >= 1f ? at[i] : PostPos(i, flyK);
            post[i].sprite = postSprites[(Mathf.FloorToInt(Time01() * FlickerFps) & 1)];
            post[i].enabled = post[i].sprite != null;
            post[i].transform.position = new Vector3(p.x, p.y + (painted ? PostLift : 0f), 0f);   // (a painted post stands with its insulator at the arc's end)
            postHit[i].transform.position = new Vector3(p.x, p.y, 0f);
            postHit[i].radius = spec.postRadius;
        }
    }

    float Time01() => State == Phase.Tell ? t : age + afterFor;

    // The arc's zig-zag between the posts, 8 fps steps (the jitter table is fixed: nothing random, nothing allocated).
    static readonly float[] Jitter = { 0f, .09f, -.07f, .11f, -.1f, .06f, -.09f, .08f, 0f,
                                       0f, -.08f, .1f, -.06f, .09f, -.11f, .07f, -.05f, 0f };
    void DrawArc(float alpha)
    {
        if (painted) { DrawPainted(alpha); return; }
        Vector2 a = at[0], b = at[1];
        Vector2 d = b - a;
        float len = d.magnitude;
        Vector2 u = len > 1e-4f ? d / len : Vector2.right;
        Vector2 n = new Vector2(-u.y, u.x);
        int frame = Mathf.FloorToInt(age * FlickerFps) & 1;
        var bandSprite = AttackHazardArt.Band();
        Color bodyC = AttackHazardArt.PinkBody(world), coreC = AttackHazardArt.CoreA(world);
        bodyC.a = alpha; coreC.a = alpha;
        Vector2 prev = a;
        for (int i = 0; i < Segments; i++)
        {
            float k = (i + 1f) / Segments;
            Vector2 p = a + u * (len * k);
            if (i < Segments - 1) p += n * (Jitter[frame * 9 + i] * Mathf.Min(1f, len / 1.6f) * 1.3f);
            Vector2 sd = p - prev;
            float sl = sd.magnitude;
            float ang = Mathf.Atan2(sd.y, sd.x) * Mathf.Rad2Deg;
            Vector2 mid = (p + prev) * .5f;
            Place(body[i], bandSprite, mid, ang, sl + .06f, DrawThickness, bodyC);
            Place(core[i], bandSprite, mid, ang, sl + .03f, CoreThickness, coreC);
            prev = p;
        }
    }

    // The painted arc: 2 u crackle tiles laid end to end along the line (their bolts meet on the centre row), the frame stepping at 12 fps.
    void DrawPainted(float alpha)
    {
        Vector2 a = at[0], d = at[1] - at[0];
        float len = d.magnitude;
        if (len < .01f) { HideArc(); return; }
        Vector2 u = d / len;
        float ang = Mathf.Atan2(u.y, u.x) * Mathf.Rad2Deg;
        int n = Mathf.Clamp(Mathf.CeilToInt(len / PaintedTile - .001f), 1, Segments);
        float sx = len / n / 2f;
        int frame = Mathf.FloorToInt(age * PaintedFps);
        var tint = new Color(1f, 1f, 1f, alpha);
        for (int i = 0; i < Segments; i++)
        {
            core[i].enabled = false;
            if (i >= n) { body[i].enabled = false; continue; }
            Place(body[i], arcSprites[(frame + i) & 3], a + u * (len * (i + .5f) / n), ang, sx, PaintedThickness, tint);
        }
    }

    static void Place(SpriteRenderer sr, Sprite s, Vector2 mid, float ang, float len, float thick, Color c)
    {
        sr.sprite = s;
        sr.enabled = s != null;
        sr.color = c;
        sr.transform.position = new Vector3(mid.x, mid.y, 0f);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, ang);
        sr.transform.localScale = new Vector3(len, thick, 1f);
    }

    void HideArc() { for (int i = 0; i < Segments; i++) { if (body[i] != null) body[i].enabled = false; if (core[i] != null) core[i].enabled = false; } }

    void Ride(float dt)
    {
        if (spec.ride <= 0f) return;
        Vector2 d = new Vector2(0f, -EliteSystem.Scroll * spec.ride * dt);
        at[0] += d; at[1] += d;
        shape.Offset(d);
        var pv = Preview;
        if (pv != null) pv.Follow(d);
    }

    protected override void OnTellStep(float dt)
    {
        Ride(dt);
        PlacePosts(Mathf.Clamp01(t / flySeconds));
    }

    protected override void OnIgnited()
    {
        BuildShape();
        PlacePosts(1f);
        for (int i = 0; i < 2; i++) postHit[i].enabled = !gone[i];
        DrawArc(1f);
    }

    protected override bool OnLiveStep(float dt)
    {
        if (cut) return false;
        Ride(dt);
        BuildShape();
        PlacePosts(1f);
        DrawArc(1f);
        return age < spec.liveSeconds;
    }

    protected override bool OnAfterStep(float dt)
    {
        if (afterFor <= 0f) HideArc();
        afterFor += dt;
        Ride(dt);
        float life = cut ? FadeSeconds : spec.postSeconds;
        if (afterFor >= life) { fade += dt; for (int i = 0; i < 2; i++) { postHit[i].enabled = false; } }
        PlacePosts(1f);
        if (afterFor >= life)
        {
            float a = 1f - Mathf.Clamp01(fade / FadeSeconds);
            for (int i = 0; i < 2; i++) { var c = post[i].color; c.a = a; post[i].color = c; }
            return a > 0f;
        }
        for (int i = 0; i < 2; i++) { var c = post[i].color; c.a = 1f; post[i].color = c; }
        return true;
    }

    protected override void OnEnded()
    {
        if (body == null) return;
        HideArc();
        for (int i = 0; i < 2; i++)
        {
            if (post[i] != null) { post[i].enabled = false; var c = post[i].color; c.a = 1f; post[i].color = c; }
            if (postHit[i] != null) postHit[i].enabled = false;
        }
    }

    protected override void ReturnToPool() { var p = AttackPools.Find<AttackArcSpan>("arcspans"); if (p != null) p.Release(this); }

    // A player weapon struck post `i`: the arc is cut (live) and both posts burn out.
    public void StrikePost(int i)
    {
        if (State == Phase.Off || (State == Phase.Tell && t < flySeconds)) return;
        if (gone[i]) return;
        cut = true;
        gone[0] = gone[1] = true;
        for (int k = 0; k < 2; k++) { postHit[k].enabled = false; post[k].enabled = false; }
        HideArc();
        if (State == Phase.Live) Erase();
        else if (State == Phase.Tell) Cancel();
    }
}

// The pylon's hit body: a player weapon that touches it cuts the arc.
public class ArcPostTarget : MonoBehaviour, IShipAttackTarget
{
    public AttackArcSpan span;
    public int index;

    public void TakeShipAttack(int ship, float weight, Vector3 at)
    {
        if (span != null) span.StrikePost(index);
    }
}
