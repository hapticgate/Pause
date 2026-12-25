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
    }

    // How many landed pieces are on the board (DustLinger.MaxLingering trims a heap).
    public static int LingeringCount { get; private set; }
    bool counted;
    void Uncount() { if (counted) { counted = false; LingeringCount--; } }
    void OnDisable() { Uncount(); lingering = false; }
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

    void Update()
    {
        if (!pouring && !lingering) return;
        float dt = Time.deltaTime;
        if (dt > 0f) Step(dt);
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
        if ((mover != null && !mover.enabled) || (target != null && target.GatherLatched)) { if (art != null && !art.enabled) art.enabled = true; return true; }
        age += dt;
        if (art != null && !art.enabled) art.enabled = true;   // (drawn steadily: no blink, no expiry)
        if (DustLinger.PastBottom(transform.position.y, CameraFit.ViewBottom) || DustLinger.Trim(LingeringCount, age))
        {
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
        if (ghost != null) ghost.enabled = false;
    }
}
