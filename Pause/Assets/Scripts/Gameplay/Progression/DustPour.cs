using UnityEngine;

// THE POUR (RunLevel.Active): star dust ERUPTS OUT OF THE SPOT THE BODY DIED ON, like a loot fountain.
//
//   EVERY PIECE STARTS EXACTLY ON THE DEATH POINT. It waits there, unseen, for its turn (a ticking stream; an elite
//   pours in two waves and a boss in three), then sprays up and out, arcs down under light gravity onto its place in
//   a loose ring round the spot, bounces once, and settles; from then on it is an ordinary pickup drifting with the
//   board. 3s and 5s fly higher and slower and land last. A short ghost trails each piece in the air.
//
// The motion is a closed formula of the time since the pour began (Offset / Scale / Airborne): no physics body, no
// allocation, the same on every device, and the tests and still captures read the same numbers. A piece is moved by
// the DIFFERENCE of its offset from frame to frame, so the board's scroll and the magnet's pull keep acting on it.
public static class DustPour
{
    public enum Body { Hazard, Enemy, Elite, Boss }

    // One piece's flight, rolled once when its body dies.
    public struct Launch
    {
        public float delay;        // s before it leaves the death point
        public Vector2 land;       // where it settles, from the death point
        public float apex;         // how high the arc lifts it above the straight line, units
        public float flight;       // s in the air
        public float spin;         // degrees it turns through while airborne (it lands upright)
        public float Done { get { return delay + flight + BounceSeconds; } }
    }

    public const float BounceSeconds = .16f, BounceShare = .2f;   // one soft bounce: this share of the arc's height
    public const float PopSeconds = .09f, PopScale = 1.25f;       // the scale pop as it leaves, and the glint as it lands
    public const float GhostLag = .05f;                           // the trail: where the piece was this long ago
    public const float StreamStep = .016f;                        // s between two pieces of an ordinary kill's stream (a piece a frame)
    public const float WaveBeat = .24f;                           // the beat between an elite's two waves (a boss's three: .18)

    static readonly float[] ringMin = { .10f, .16f, .26f, .35f }, ringMax = { .30f, .50f, .82f, 1.55f };
    static readonly int[] waves = { 1, 1, 2, 3 };
    static readonly float[] streamStep = { .02f, .016f, .014f, .004f };
    static readonly float[] waveBeat = { 0f, 0f, WaveBeat, .18f };   // the pause after a wave has left, before the next

    // Piece `k` of `n` (the fractions first, then the 1s, the 3s, the 5s last) of a `body`'s cluster. `big`: how it flies
    // (DustDrops.Weight: -.38 a fraction, 0 a 1, .55 a 3, 1 a 5). `roll` returns 0..1.
    public static Launch Roll(Body body, float big, int k, int n, System.Func<float> roll)
    {
        int b = (int)body, w = waves[b];
        int perWave = Mathf.Max(1, Mathf.CeilToInt(n / (float)w));
        int wave = Mathf.Min(w - 1, k / perWave);
        float a = roll() * Mathf.PI * 2f, r = Mathf.Lerp(ringMin[b], ringMax[b], Mathf.Sqrt(roll()));
        return new Launch
        {
            delay = wave * (perWave * streamStep[b] + waveBeat[b]) + (k - wave * perWave) * streamStep[b],
            land = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .8f + .06f),
            // the bigger the piece, the higher and slower it flies: it lands last
            apex = Mathf.Lerp(.32f, .62f, roll()) * (1f + .9f * big) * (body == Body.Boss ? 1.35f : body == Body.Hazard ? .7f : 1f),
            flight = Mathf.Lerp(.30f, .42f, roll()) * (1f + .85f * big),
            spin = (roll() - .5f) * 2f * 220f,
        };
    }

    // Has it left the death point yet?
    public static bool Out(Launch l, float t) { return t > l.delay; }
    public static bool Airborne(Launch l, float t) { return t >= l.delay && t < l.delay + l.flight; }
    public static bool Settled(Launch l, float t) { return t >= l.Done; }

    // Where the piece is, from the death point, `t` seconds after its body died: on the spot until its turn, then the
    // arc out to its place, one soft bounce, and there.
    public static Vector2 Offset(Launch l, float t)
    {
        float s = t - l.delay;
        if (s <= 0f) return Vector2.zero;
        if (s < l.flight)
        {
            float u = s / l.flight;
            return l.land * u + Vector2.up * (l.apex * 4f * u * (1f - u));
        }
        float v = (s - l.flight) / BounceSeconds;
        if (v < 1f) return l.land + Vector2.up * (l.apex * BounceShare * 4f * v * (1f - v));
        return l.land;
    }

    // x its own size: nothing until its turn, a pop as it leaves, a glint as it lands.
    public static float Scale(Launch l, float t)
    {
        float s = t - l.delay;
        if (s <= 0f) return 0f;
        if (s < PopSeconds) { float u = s / PopSeconds; return u < .6f ? PopScale * u / .6f : Mathf.Lerp(PopScale, 1f, (u - .6f) / .4f); }
        float g = s - l.flight;
        if (g >= 0f && g < PopSeconds) return Mathf.Lerp(PopScale, 1f, g / PopSeconds);
        return 1f;
    }

    // Degrees: it tumbles in the air and lands upright.
    public static float Angle(Launch l, float t)
    {
        float s = t - l.delay;
        return s <= 0f || s >= l.flight ? 0f : l.spin * (1f - s / l.flight);
    }
}

// THE LINGER: poured star dust stays catchable instead of riding the board's scroll at full world speed
// (moveItemEnmInStrightLine):
//   DRAG     from the pour, a piece's share of the board's scroll eases from 1 down to DriftShare (time constant
//            DragSeconds): it hovers near where it landed and drifts slowly down with the world.
//   LIFE     NONE on screen (user, 2026-12-22: "stars should not expire on a level unless it has passed the screen"): a landed piece
//            stays, catchable and drawn steadily, until the ship takes it or it has fallen past the bottom of the view
//            (PastBottom). Only a runaway heap is trimmed: over MaxLingering pieces, the ones older than CullFloorSeconds go.
//   MAGNET   a piece the magnet holds (its mover switched off) is pulled at the magnet's own speed and does not age.
// Pure numbers here (tests, the sim); DustPourPiece applies them.
public static class DustLinger
{
    public const float DriftShare = .2f;      // x the board's scroll, once the drag has set in
    public const float DragSeconds = .3f;     // the drag's time constant: 1 -> DriftShare
    // Landed, a piece falls with the board no faster than this (u/s): it hovers, so it stays in view for its whole life at any
    // board speed instead of drifting off the bottom in a few seconds (it was DriftShare x the scroll, 1 to 2 u/s at speed).
    public const float MaxFallPerSecond = .25f;
    // The most landed pieces left on the board at once (a boss's 248 and an elite's shower included): past it the OLDEST (older than
    // CullFloorSeconds, never a piece the ship has latched) go back to their pools, so a long fight never piles dust up for ever.
    public const int MaxLingering = 360;
    public const float CullFloorSeconds = 20f;
    public const float BelowSlack = 1f;       // units under the view's bottom edge before a piece is gone (it is fully off the screen)

    // The share of the board's scroll a piece rides, `age` s after its pour began.
    public static float Drift(float age)
    {
        if (age <= 0f) return 1f;
        return DriftShare + (1f - DriftShare) * Mathf.Exp(-age / DragSeconds);
    }

    // u/s a piece falls at: its share of the board's scroll, and once landed (lingering) no more than MaxFallPerSecond.
    public static float Fall(float scrollPerSecond, float share, bool landed)
    {
        float v = scrollPerSecond * share;
        return landed ? Mathf.Min(v, MaxFallPerSecond) : v;
    }

    // Has it fallen fully past the bottom of the view?
    public static bool PastBottom(float y, float viewBottom) { return y < viewBottom - BelowSlack; }

    // Is a landed piece trimmed from a heap of `lingering` pieces?
    public static bool Trim(int lingering, float age) { return lingering > MaxLingering && age >= CullFloorSeconds; }
}

// One pooled piece's pour (added to the star pickups as they are built, with the flag on): moves it by the pour's
// formula, on the world's clock (a pause freezes it), until it has settled; then it lingers (DustLinger: the drag on the
// board's scroll, no expiry on screen). Transform only; nothing allocated.
[ExecuteAlways]   // (its registration with DustField follows it in edit-mode tests too)
public sealed class DustPourPiece : MonoBehaviour, IPoolReset
{
    DustPour.Launch launch;
    Vector3 baseScale;
    Vector2 applied;
    float age;
    bool pouring, lingering, scaleKnown;
    Collider2D body;
    SpriteRenderer art, ghost;
    Behaviour mover;
    ClearTarget target;   // its gather latch (MagnetPull / DustGather): a piece that is following the ship does not age

    // ---- a managed piece (DustField: no collider, body, mover or Update) ----
    public bool Managed { get; private set; }
    internal int slot = -1;                       // its place in DustField's list
    [System.NonSerialized] public bool spent;     // caught, gone, or flying into another: nothing may take it again
    [System.NonSerialized] public Transform tr;
    bool catchable = true;                        // it has left the death point (the collider's "enabled")
    DustHold hold;
    PickupGlow glow;
    PickupFlipbook book;
    bool box;                                     // the shape the collider had, in local units
    Vector2 shapeOffset, shapeHalf;               // (a circle: shapeHalf.x is its radius)
    float popLeft;

    // WHAT IT IS WORTH: itself, plus what has joined it. Counted by size so a catch pays every piece the way it would have
    // been paid on its own (fractions bank, 1s score and charge, 3s and 5s at their own wallet value).
    public static readonly int[] Sizes = { 1, 2, 3, 4, 8, 12, 16, 20 };
    int[] parts;
    int own;                                      // this pickup's own worth in quarters
    int extraQuarters;
    int burstParts;                               // of what joined it: pieces of the boss's burst (Clean Sweep)
    public int Look { get { return own; } }
    public int Quarters { get { return own + extraQuarters; } }
    public int Part(int size) { int i = System.Array.IndexOf(Sizes, size); return i < 0 || parts == null ? 0 : parts[i]; }
    public int BurstParts { get { return burstParts; } }
    public static bool IsSize(int quarters) { return System.Array.IndexOf(Sizes, quarters) >= 0; }
    // The biggest size not above `quarters`.
    public static int SizeFor(int quarters)
    {
        int s = Sizes[0];
        for (int i = 0; i < Sizes.Length && Sizes[i] <= quarters; i++) s = Sizes[i];
        return s;
    }

    public bool Catchable { get { return Managed && catchable && !spent; } set { catchable = value; } }
    bool Held { get { return (mover != null && !mover.enabled) || (hold != null && !hold.enabled) || (target != null && target.GatherLatched); } }
    bool Pulled { get { return (hold != null && !hold.enabled) || (target != null && (target.GatherLatched || target.PullLocked)); } }
    public bool CanJoin { get { return !spent && lingering && !Pulled; } }
    public bool CanReceive { get { return !spent && lingering && !Pulled; } }

    // Can this body be caught now (the gather asks before it latches)?
    public static bool CanCatch(GameObject go)
    {
        if (go.TryGetComponent(out DustPourPiece p) && p.Managed) return p.Catchable;
        return go.TryGetComponent(out Collider2D c) && c.enabled;
    }

    // Takes the piece out of physics: its collider's shape is kept here, the collider, body and mover are removed.
    void Adopt()
    {
        int q = 0;
        if (TryGetComponent(out DustBitPickup bit)) q = bit.quarters;
        else if (PrefabName.Is(gameObject, "smStar1")) q = 4;
        else if (PrefabName.Is(gameObject, PickupArt.MediumStar)) q = 12;
        else if (PrefabName.Is(gameObject, "LargeStar1")) q = 20;
        var col = GetComponent<Collider2D>();
        var circle = col as CircleCollider2D;
        var square = col as BoxCollider2D;
        if (q == 0 || (circle == null && square == null)) return;   // (not a shape this knows: it stays a physics pickup)
        Managed = true;
        own = q;
        parts = new int[Sizes.Length];
        parts[System.Array.IndexOf(Sizes, q)] = 1;
        tr = transform;
        box = square != null;
        shapeOffset = col.offset;
        shapeHalf = box ? square.size * .5f : new Vector2(circle.radius, circle.radius);
        baseScale = tr.localScale; scaleKnown = true;
        // (its hit radius as ClearTarget would have measured it from the collider)
        if (target == null) target = ClearTarget.Ensure(gameObject);
        target.SetRadius(Mathf.Clamp(WorldHalfExtent(), .15f, 1.3f));
        col.enabled = false;
        TryGetComponent(out Rigidbody2D rb);
        if (TryGetComponent(out PooledObject pooled)) pooled.Forget(col, rb, mover);   // (built before it was poured)
        if (rb != null) { rb.simulated = false; Drop(rb); }
        Drop(col);
        if (mover != null) { mover.enabled = false; Drop(mover); mover = null; }
        hold = gameObject.AddComponent<DustHold>();
        if (TryGetComponent(out glow)) glow.enabled = false;
        if (TryGetComponent(out book)) book.enabled = false;
        if (isActiveAndEnabled) DustField.Add(this);
    }

    // (deferred in play: a piece may be built inside a physics callback, where immediate destruction is refused)
    static void Drop(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    void OnEnable() { if (Managed) DustField.Add(this); }

    float WorldHalfExtent() { Vector3 s = tr.localScale; float x = Mathf.Abs(s.x), y = Mathf.Abs(s.y); return box ? Mathf.Max(shapeHalf.x * x, shapeHalf.y * y) : shapeHalf.x * Mathf.Max(x, y); }
    public float WorldHalfHeight() { Vector3 s = tr.localScale; return box ? shapeHalf.y * Mathf.Abs(s.y) : shapeHalf.x * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)); }
    public float BoundRadius()
    {
        Vector3 s = tr.localScale;
        float x = Mathf.Abs(s.x), y = Mathf.Abs(s.y);
        if (!box) return shapeHalf.x * Mathf.Max(x, y) + Mathf.Abs(shapeOffset.x * x) + Mathf.Abs(shapeOffset.y * y);
        return (Mathf.Abs(shapeHalf.x) + Mathf.Abs(shapeOffset.x)) * x + (Mathf.Abs(shapeHalf.y) + Mathf.Abs(shapeOffset.y)) * y;
    }

    // The piece's circle or box in world space: its centre, its two axes, its half sizes (a circle: h.x is the radius).
    void World(out Vector2 centre, out Vector2 right, out Vector2 h)
    {
        Vector3 s = tr.localScale, at = tr.position;
        float z = tr.eulerAngles.z * Mathf.Deg2Rad;
        right = new Vector2(Mathf.Cos(z), Mathf.Sin(z));
        float ox = shapeOffset.x * s.x, oy = shapeOffset.y * s.y;
        centre = new Vector2(at.x + right.x * ox - right.y * oy, at.y + right.y * ox + right.x * oy);
        h = box ? new Vector2(shapeHalf.x * Mathf.Abs(s.x), shapeHalf.y * Mathf.Abs(s.y))
                : Vector2.one * (shapeHalf.x * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)));
    }

    public bool OverlapsCircle(Vector2 at, float radius)
    {
        World(out var c, out var right, out var h);
        Vector2 d = at - c;
        if (!box) return d.sqrMagnitude <= (radius + h.x) * (radius + h.x);
        float lx = d.x * right.x + d.y * right.y, ly = -d.x * right.y + d.y * right.x;
        float ex = Mathf.Max(0f, Mathf.Abs(lx) - h.x), ey = Mathf.Max(0f, Mathf.Abs(ly) - h.y);
        float reach = radius + DustField.Skin;
        return ex * ex + ey * ey <= reach * reach;
    }

    static readonly Vector2[] quad = new Vector2[4];
    public bool OverlapsPolygon(Vector2[] poly, int n)
    {
        World(out var c, out var right, out var h);
        if (!box) return Inside(poly, n, c) || EdgeDistanceSq(poly, n, c) <= (h.x + DustField.Skin) * (h.x + DustField.Skin);
        Vector2 ax = right * h.x, ay = new Vector2(-right.y, right.x) * h.y;
        quad[0] = c - ax - ay; quad[1] = c + ax - ay; quad[2] = c + ax + ay; quad[3] = c - ax + ay;
        float reach = DustField.Skin * 2f, reachSq = reach * reach;
        for (int i = 0; i < 4; i++) if (Inside(poly, n, quad[i]) || EdgeDistanceSq(poly, n, quad[i]) <= reachSq) return true;
        for (int i = 0; i < n; i++) if (Inside(quad, 4, poly[i]) || EdgeDistanceSq(quad, 4, poly[i]) <= reachSq) return true;
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 4; k++)
                if (Cross(poly[i], poly[(i + 1) % n], quad[k], quad[(k + 1) % 4])) return true;
        return false;
    }

    static bool Inside(Vector2[] poly, int n, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
        return inside;
    }

    static float EdgeDistanceSq(Vector2[] poly, int n, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i], ab = poly[(i + 1) % n] - a;
            float len = ab.sqrMagnitude, t = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
            best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
        }
        return best;
    }

    static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float d1 = Side(c, d, a), d2 = Side(c, d, b), d3 = Side(a, b, c), d4 = Side(a, b, d);
        return d1 * d2 < 0f && d3 * d4 < 0f;
    }
    static float Side(Vector2 a, Vector2 b, Vector2 p) { return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x); }

    // One frame, from DustField's loop: the scroll the mover gave it, the pour or the linger, the halo and the flipbook.
    internal void Tick(float dt, float bookDt, bool scroll, float scrollSpeed, float viewBottom)
    {
        if (scroll && hold.enabled)
        {
            float share = DriftShare;
            float fall = DustLinger.Fall(scrollSpeed, share, Lingering);
            tr.Translate(new Vector2(0, -1) * fall * dt);   // (in its own space, as the mover did)
        }
        if (dt > 0f && (pouring || lingering)) Step(dt);
        if (spent) return;
        if (popLeft > 0f && dt > 0f)
        {
            popLeft -= dt;
            tr.localScale = baseScale * Mathf.Lerp(1f, DustPour.PopScale, Mathf.Clamp01(popLeft / DustPour.PopSeconds));
        }
        if (glow != null) glow.Advance(dt);
        if (book != null) book.Advance(bookDt);
    }

    // Gone for good (the bottom, the strip): back to its pool.
    internal void Discard()
    {
        spent = true;
        lingering = false;
        Uncount();
        DustField.Remove(this);
        Pooled.Remove(gameObject);
    }

    // Takes on everything `p` is worth.
    internal void Absorb(DustPourPiece p)
    {
        for (int i = 0; i < parts.Length; i++) parts[i] += p.parts[i];
        extraQuarters += p.Quarters;
        burstParts += p.burstParts + (DustDrops.TakeBurstMember(p.gameObject) ? 1 : 0);
    }

    // It has joined another: no longer dust anyone can see as dust (not caught, not pulled, not counted).
    internal void Leave()
    {
        spent = true;
        lingering = false;
        Uncount();
        DustField.Remove(this);
        ClearTarget.Release(gameObject);
        if (ghost != null) ghost.enabled = false;
    }

    // This freshly drawn, bigger pickup stands in for `p`: its state, its worth (no more, no less).
    internal void TakeOver(DustPourPiece p)
    {
        System.Array.Copy(p.parts, parts, parts.Length);
        extraQuarters = p.Quarters - own;
        burstParts = p.burstParts + (DustDrops.TakeBurstMember(p.gameObject) ? 1 : 0);
        age = p.age; launch = p.launch; applied = p.applied;
        pouring = false; lingering = true; catchable = true;
        if (!counted) { counted = true; LingeringCount++; }
        popLeft = DustPour.PopSeconds;
        p.Leave();
        Pooled.Remove(p.gameObject);
    }

    // Caught: what it is worth beyond what the pickup itself pays, as (size, how many). A survivor redrawn bigger may hold
    // no piece of its own new size: then the pickup pays nothing and every part is paid from here.
    internal bool PaysItself { get { return parts[System.Array.IndexOf(Sizes, own)] > 0; } }
    internal int Extra(int i) { return parts[i] - (Sizes[i] == own && parts[i] > 0 ? 1 : 0); }

    public bool Pouring { get { return pouring; } }
    // Poured, landed, and still on the board (it drags and, near its end, blinks).
    public bool Lingering { get { return lingering; } }
    // The share of the board's scroll it rides now (moveItemEnmInStrightLine): 1 unless it was poured.
    public float DriftShare { get { return pouring || lingering ? DustLinger.Drift(age) : 1f; } }
    public bool Drawn { get { return art == null || art.enabled; } }
    public float Age { get { return age; } }
    public DustPour.Launch Flight { get { return launch; } }
    public SpriteRenderer Ghost { get { return ghost; } }

    public static DustPourPiece Ensure(GameObject go)
    {
        DustPourPiece p;
        if (!go.TryGetComponent(out p)) p = go.AddComponent<DustPourPiece>();
        p.Wire();
        return p;
    }

    void Wire()
    {
        if (art != null) return;
        DustPhysics.Put(gameObject);   // (its own layer: dust does not make physics contacts with dust)
        art = GetComponent<SpriteRenderer>();
        body = GetComponent<Collider2D>();
        mover = GetComponent<moveItemEnmInStrightLine>();
        TryGetComponent(out target);
        if (DustField.On) Adopt();
        if (Managed) body = null;
        else gameObject.AddComponent<DustPourDriver>();
        // the trail: one ghost of the piece, where it was a moment ago (shown only in the air)
        var g = new GameObject("Trail");
        g.transform.SetParent(transform, false);
        ghost = g.AddComponent<SpriteRenderer>();
        ghost.enabled = false;
    }

    // A pooled piece starts a new life: whatever the last pour left is put back.
    public void OnPoolAcquire()
    {
        if (scaleKnown) transform.localScale = baseScale;
        transform.localRotation = Quaternion.identity;
        if (body != null) body.enabled = true;
        if (ghost != null) ghost.enabled = false;
        if (art != null) art.enabled = true;
        pouring = false; lingering = false;
        Uncount();
        if (!Managed) return;
        spent = false; catchable = true; popLeft = 0f;
        System.Array.Clear(parts, 0, parts.Length);
        parts[System.Array.IndexOf(Sizes, own)] = 1;
        extraQuarters = 0; burstParts = 0;
    }

    // How many landed pieces are on the board (DustLinger.MaxLingering trims a heap).
    public static int LingeringCount { get; private set; }
    bool counted;
    void Uncount() { if (counted) { counted = false; LingeringCount--; } }
    void OnDisable() { Uncount(); lingering = false; if (Managed) DustField.Remove(this); }
    public static void ResetCount() { LingeringCount = 0; }

    // The piece is on the death point (DustDrops put it there): it pours from here.
    public void Begin(DustPour.Launch l)
    {
        Wire();
        if (!scaleKnown) { baseScale = transform.localScale; scaleKnown = true; }
        launch = l; age = 0f; applied = Vector2.zero; pouring = true; lingering = false;
        if (art != null) art.enabled = true;
        if (art != null && ghost != null)
        {
            ghost.sprite = art.sprite; ghost.sortingLayerID = art.sortingLayerID; ghost.sortingOrder = art.sortingOrder - 1;
            var c = art.color; c.a *= .45f; ghost.color = c;
        }
        Apply();
    }

    // One frame of the pour, then of the linger (public: tests and headless sims step it). False once it has expired
    // (and gone back to its pool).
    // The world is being left (BoardSweep): the flight is over now, so the piece can be gathered.
    public void SettleNow()
    {
        if (!pouring) return;
        age = launch.Done;
        Apply();
        Finish();
    }

    public bool Step(float dt)
    {
        if (pouring)
        {
            age += dt;
            Apply();
            if (DustPour.Settled(launch, age)) Finish();
            return true;
        }
        if (!lingering) return true;
        // (held by the magnet, its mover off: it is on its way into the hull and does not age)
        if (Held) { if (art != null && !art.enabled) art.enabled = true; return true; }
        age += dt;
        if (art != null && !art.enabled) art.enabled = true;   // (drawn steadily: no blink, no expiry)
        // (a managed heap is never trimmed: DustField joins old pieces instead, and nothing is lost)
        if (DustLinger.PastBottom(transform.position.y, CameraFit.ViewBottom) || (!Managed && DustLinger.Trim(LingeringCount, age)))
        {
            if (Managed) { Discard(); return false; }
            lingering = false;
            Uncount();
            Pooled.Remove(gameObject);   // (back to its pool: off the screen, or trimmed from an over-big heap)
            return false;
        }
        return true;
    }

    void Apply()
    {
        Vector2 at = DustPour.Offset(launch, age);
        transform.position += (Vector3)(at - applied);   // (the difference only: the scroll and the magnet keep their say)
        applied = at;
        float s = DustPour.Scale(launch, age);
        transform.localScale = baseScale * s;
        transform.localRotation = Quaternion.Euler(0f, 0f, DustPour.Angle(launch, age));
        // it cannot be caught before it has left the death point
        if (body != null) body.enabled = DustPour.Out(launch, age);
        catchable = DustPour.Out(launch, age);
        bool air = DustPour.Airborne(launch, age) && age - launch.delay > DustPour.GhostLag;
        if (ghost != null)
        {
            ghost.enabled = air;
            if (air)
            {
                Vector2 was = DustPour.Offset(launch, age - DustPour.GhostLag);
                ghost.transform.position = transform.position + (Vector3)(was - at);
            }
        }
    }

    void Finish()
    {
        pouring = false; lingering = true;
        if (!counted) { counted = true; LingeringCount++; }
        transform.localScale = baseScale;
        transform.localRotation = Quaternion.identity;
        if (body != null) body.enabled = true;
        catchable = true;
        if (ghost != null) ghost.enabled = false;
    }
}
