using System.Collections.Generic;
using UnityEngine;

// STAR DUST OUT OF PHYSICS, AND A CAP ON HOW MUCH OF IT LIES ABOUT.
//
// A piece of star dust used to be a trigger collider on a kinematic body with five or six behaviours, two of them with an
// Update. A strong squad leaves thousands of them on the board, and the physics pair search alone ran to tens of
// milliseconds a frame. A managed piece (DustPourPiece.Managed) has no collider, no body, no mover and no Update: this
// class steps all of them in one loop (scroll, pour, linger, halo, flipbook) and finds the catches by distance, with the
// same shapes the colliders had:
//
//   the pickup reach   ShipHitbox.CatchPickups (every frame): a circle against the piece's box / circle (CatchCircle).
//   the hull touching  the ship's own colliders against the piece's shape, once a physics step (Touch), where the trigger
//                      messages came from.
//   the bottom strip   gameS1's "Destroyer" (destoryAnything).
//
// Everything that MOVES dust (the magnet, the gather, the powers, the board sweep) still moves its Transform and switches
// a behaviour off to hold it (DustHold, where the mover was), so none of them changed how they work. The piece keeps its
// SpriteRenderers, so it looks as it did and the kill cam tapes it.
//
// THE CAP (MaxAlive). Over it, the pieces farthest from the ship (off the screen first) JOIN a neighbour: the neighbour
// carries everything the joiner was worth, piece for piece, so catching it pays exactly what catching both paid (quarters,
// wallet, score, charge, counts). The joiner is seen flying into it. A piece near the ship, latched to it, held by a pull
// or still pouring never takes part as a joiner.
//
// OldPhysics puts newly built pieces back on colliders and bodies (the side-by-side test).
[DefaultExecutionOrder(10)]
public sealed class DustField : MonoBehaviour
{
    public const int DefaultMaxAlive = 600;
    public const float JoinSeconds = .22f;
    public const int MaxJoinsPerFrame = 32;
    public const float KeepOut = 2.5f;          // u round the ship no piece joins from (never less than the gather's own reach + 1)
    public const float KeepOutMax = 5f;
    public const float Skin = .01f;             // the physics skin of a box / polygon shape (Physics2D's default contact offset)

    public static bool OldPhysics;              // build pieces the old way (tests, comparisons)
    public static bool ForceInEditMode;         // tests: manage pieces outside play mode
    public static bool On { get { return !OldPhysics && (Application.isPlaying || ForceInEditMode); } }
    public static int MaxAlive = DefaultMaxAlive;

    // the live pieces, in a flat list (a piece knows its slot: removal swaps the last one in)
    static readonly List<DustPourPiece> pieces = new List<DustPourPiece>(1024);
    public static int Count { get { return pieces.Count; } }
    public static DustPourPiece At(int i) { return pieces[i]; }

    public static int Joins { get; private set; }         // pieces that joined another (tests, profiling)
    public static int Replaced { get; private set; }      // survivors redrawn as a bigger size

    public static void Add(DustPourPiece p)
    {
        if (p.slot >= 0) return;
        p.slot = pieces.Count;
        pieces.Add(p);
        Ensure();
    }

    public static void Remove(DustPourPiece p)
    {
        int i = p.slot;
        if (i < 0) return;
        p.slot = -1;
        if (i >= pieces.Count || pieces[i] != p) return;
        var last = pieces[pieces.Count - 1];
        pieces.RemoveAt(pieces.Count - 1);
        if (last != p) { pieces[i] = last; last.slot = i; }
    }

    static DustField instance;
    static void Ensure()
    {
        if (instance != null || !Application.isPlaying) return;
        var go = new GameObject("~DustField");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DustField>();
    }

    void Update() { Step(Time.deltaTime, Time.unscaledDeltaTime * Time.timeScale); }
    void LateUpdate() { if (Time.deltaTime > 0f && !buttonClicks.playerDied) Merge(); }
    void FixedUpdate() { Touch(); }

    // ------------------------------------------------------------------
    // one frame of every piece

    public static void Step(float dt, float bookDt)
    {
        bool scroll = !buttonClicks.playerDied && (TouchInput.IsPressed || score.pauseCounter <= 0);
        float speed = moveBackGround.speed * 30f;
        float viewBottom = CameraFit.ViewBottom;
        bool hasStrip = Strip(out float stripTop);
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (i >= pieces.Count) continue;
            var p = pieces[i];
            if (p == null) { pieces.RemoveAt(i); continue; }
            if (p.spent) continue;
            p.Tick(dt, bookDt, scroll, speed, viewBottom);
            // the bottom strip (gameS1's Destroyer): it takes whatever reaches it
            if (hasStrip && !p.spent && p.Catchable)
            {
                Vector3 at = p.tr.position;
                if (at.y - p.WorldHalfHeight() <= stripTop) p.Discard();
            }
        }
        StepJoiners(dt);
    }

    static Collider2D strip;
    static int stripScene = -1;
    static float stripTopNow;
    static int stripFrame = -1;
    static bool Strip(out float top)
    {
        top = 0f;
        if (!Application.isPlaying) return false;
        int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (strip == null && stripScene != scene)
        {
            stripScene = scene;
            var go = SceneUtil.FindAny("Destroyer");
            strip = go != null ? go.GetComponent<Collider2D>() : null;
            stripFrame = -1;
        }
        if (strip == null) return false;
        // (its bounds follow the last physics sync; it only moves when the screen changes, so once a second is plenty)
        if (stripFrame < 0 || Time.frameCount - stripFrame >= 60) { stripFrame = Time.frameCount; stripTopNow = strip.bounds.max.y; }
        top = stripTopNow;
        return true;
    }

    // ------------------------------------------------------------------
    // catches

    static collisionDetection catcher;
    static collisionDetection Catcher
    {
        get { if (catcher == null) catcher = FindFirstObjectByType<collisionDetection>(); return catcher; }
    }

    // ShipHitbox's pickup reach: every catchable piece within `radius` of `at`.
    public static int CatchCircle(Vector2 at, float radius, collisionDetection owner)
    {
        if (owner == null) return 0;
        int n = 0;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (i >= pieces.Count) continue;
            var p = pieces[i];
            if (p == null || p.spent || !p.Catchable) continue;
            Vector3 c = p.tr.position;
            float dx = c.x - at.x, dy = c.y - at.y, reach = radius + p.BoundRadius() + Skin;
            if (dx * dx + dy * dy > reach * reach) continue;
            if (!p.OverlapsCircle(at, radius)) continue;
            owner.CatchDust(p);
            n++;
        }
        return n;
    }

    static readonly List<Collider2D> shipShapes = new List<Collider2D>(4);
    static readonly Vector2[] outline = new Vector2[64];
    static readonly List<Vector2> path = new List<Vector2>(64);

    // The ship's own colliders (hull or shield) against the pieces: what the trigger messages did.
    // (an empty board first: with no ship in the scene, a menu, looking for the catcher searches the whole scene every step)
    public static int Touch() { return pieces.Count == 0 ? 0 : Touch(Catcher); }
    public static int Touch(collisionDetection ship)
    {
        if (ship == null || pieces.Count == 0) return 0;
        ship.GetComponents(shipShapes);
        int n = 0;
        for (int s = 0; s < shipShapes.Count; s++)
        {
            var col = shipShapes[s];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            int m = Outline(col, out Vector2 centre, out float bound, out float round);
            if (m == 0 && round <= 0f) continue;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                if (i >= pieces.Count) continue;
                var p = pieces[i];
                if (p == null || p.spent || !p.Catchable) continue;
                Vector3 c = p.tr.position;
                float dx = c.x - centre.x, dy = c.y - centre.y, reach = bound + p.BoundRadius() + Skin * 2f;
                if (dx * dx + dy * dy > reach * reach) continue;
                if (m == 0 ? !p.OverlapsCircle(centre, round) : !p.OverlapsPolygon(outline, m)) continue;
                ship.CatchDust(p);
                n++;
            }
        }
        shipShapes.Clear();
        return n;
    }

    // A ship collider in world space: a polygon (its point count) or, for a circle, 0 with `round` set.
    static int Outline(Collider2D col, out Vector2 centre, out float bound, out float round)
    {
        round = 0f;
        var t = col.transform;
        Vector2 off = col.offset;
        var circle = col as CircleCollider2D;
        if (circle != null)
        {
            Vector3 s = t.lossyScale;
            centre = t.TransformPoint(off);
            round = bound = circle.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
            return 0;
        }
        int n = 0;
        var poly = col as PolygonCollider2D;
        var box = col as BoxCollider2D;
        if (poly != null && poly.pathCount > 0)
        {
            poly.GetPath(0, path);
            for (int i = 0; i < path.Count && n < outline.Length; i++) outline[n++] = t.TransformPoint(path[i] + off);
        }
        else if (box != null)
        {
            Vector2 h = box.size * .5f;
            outline[n++] = t.TransformPoint(off + new Vector2(-h.x, -h.y));
            outline[n++] = t.TransformPoint(off + new Vector2(h.x, -h.y));
            outline[n++] = t.TransformPoint(off + new Vector2(h.x, h.y));
            outline[n++] = t.TransformPoint(off + new Vector2(-h.x, h.y));
        }
        centre = t.position;
        bound = 0f;
        for (int i = 0; i < n; i++) bound = Mathf.Max(bound, (outline[i] - centre).magnitude);
        return n;
    }

    // ------------------------------------------------------------------
    // the cap

    struct Joiner { public DustPourPiece piece, into; public Vector3 from, scale, to; public float t; }
    static readonly List<Joiner> joiners = new List<Joiner>(128);
    public static int Joining { get { return joiners.Count; } }
    static float[] keys = new float[1024];
    struct Candidate { public DustPourPiece piece; public int at; }
    static Candidate[] order = new Candidate[1024];
    // the pieces that can take part, read once a Merge: every partner search walks these, not the live pieces
    static DustPourPiece[] near = new DustPourPiece[1024];
    static Vector2[] spot = new Vector2[1024];
    static int[] worth = new int[1024];
    static int nears;

    // Keeps the board at MaxAlive pieces, and a long fight's old heap at DustLinger.MaxLingering, by joining pieces.
    // Public for tests; returns how many joined this call.
    public static int Merge()
    {
        int over = pieces.Count - MaxAlive;
        int aged = DustPourPiece.LingeringCount - DustLinger.MaxLingering;   // (the old trim: it now joins, never drops)
        bool agedOnly = over <= 0;
        if (over <= 0 && aged <= 0) return 0;
        var ship = Catcher;
        Vector2 at = ship != null ? (Vector2)ship.transform.position : new Vector2(0f, CameraFit.ViewBottom);
        float keep = Mathf.Clamp(DustReach.Radius + 1f, KeepOut, KeepOutMax);
        Rect view = ShipTargets.View();
        if (keys.Length < pieces.Count)
        {
            int size = pieces.Count * 2;
            keys = new float[size]; order = new Candidate[size]; near = new DustPourPiece[size]; spot = new Vector2[size]; worth = new int[size];
        }
        int n = 0;
        nears = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (p == null || !p.CanJoin) continue;   // (who can join is who can receive)
            Vector2 c = p.tr.position;
            int slotHere = nears++;
            near[slotHere] = p; spot[slotHere] = c; worth[slotHere] = p.Quarters;
            if (agedOnly && p.Age < DustLinger.CullFloorSeconds) continue;
            float d = (c - at).magnitude;
            if (d < keep) continue;
            // (sorted ascending: off the screen first, then farthest from the ship, then oldest)
            keys[n] = -(d + (view.Contains(c) ? 0f : 1000f) + Mathf.Min(p.Age, 60f) * .01f);
            order[n++] = new Candidate { piece = p, at = slotHere };
        }
        if (n == 0) { System.Array.Clear(near, 0, nears); return 0; }
        System.Array.Sort(keys, order, 0, n);
        int want = Mathf.Min(MaxJoinsPerFrame, agedOnly ? aged : over), done = 0;
        for (int k = 0; k < n && done < want; k++)
        {
            var p = order[k].piece;
            int mine = order[k].at;
            // (already someone's survivor this pass is fine; gone, or redrawn as another piece, is not)
            if (near[mine] != p || p == null || !p.CanJoin) continue;
            int j = Partner(mine);
            if (j < 0) continue;
            var into = Join(p, near[j]);
            near[mine] = null;
            near[j] = into; worth[j] = into.Quarters;
            done++;
        }
        System.Array.Clear(order, 0, n);
        System.Array.Clear(near, 0, nears);
        return done;
    }

    // The nearest piece to join, preferring one whose worth then makes an existing size (DustPourPiece.Sizes).
    static int Partner(int mine)
    {
        Vector2 at = spot[mine];
        int q = worth[mine], best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < nears; i++)
        {
            if (i == mine || (object)near[i] == null) continue;   // (a plain null check: these were alive when read)
            float dx = spot[i].x - at.x, dy = spot[i].y - at.y;
            float d = dx * dx + dy * dy;
            if (d >= bestD) continue;
            if (!DustPourPiece.IsSize(q + worth[i])) d = d * 4f + 1f;   // (an exact size wins unless it is far)
            if (d >= bestD) continue;
            bestD = d; best = i;
        }
        return best;
    }

    // `p`'s worth moves into `into` now; what is left of `p` flies into it and is gone.
    public static DustPourPiece Join(DustPourPiece p, DustPourPiece into)
    {
        Joins++;
        into.Absorb(p);
        p.Leave();
        var from = p.tr.position;
        into = Redraw(into);
        joiners.Add(new Joiner { piece = p, into = into, from = from, to = into.tr.position, scale = p.tr.localScale });
        return into;
    }

    // A survivor whose worth has reached a bigger size is drawn as one (the same pooled pickup), where it lies.
    static DustPourPiece Redraw(DustPourPiece p)
    {
        int size = DustPourPiece.SizeFor(p.Quarters);
        var spawner = spawnGoodStuff.Current;
        if (size <= p.Look || spawner == null || !spawner.DustPooled(size)) return p;
        var go = DustDrops.IsBit(size) ? spawner.DropBit(size, p.tr.position) : spawner.DropStar(DustDrops.SizeOf(size), p.tr.position);
        if (go == null || !go.TryGetComponent(out DustPourPiece bigger) || !bigger.Managed) { if (go != null) Pooled.Remove(go); return p; }
        bigger.TakeOver(p);
        Replaced++;
        return bigger;
    }

    static void StepJoiners(float dt)
    {
        if (dt <= 0f) return;
        for (int i = joiners.Count - 1; i >= 0; i--)
        {
            var j = joiners[i];
            if (j.piece == null || !j.piece.gameObject.activeSelf) { joiners.RemoveAt(i); continue; }
            j.t += dt / JoinSeconds;
            if (j.into != null && !j.into.spent && j.into.slot >= 0) j.to = j.into.tr.position;
            if (j.t >= 1f) { joiners.RemoveAt(i); Pooled.Remove(j.piece.gameObject); continue; }
            j.piece.tr.position = Vector3.Lerp(j.from, j.to, j.t * j.t);
            j.piece.tr.localScale = j.scale * (1f - .5f * j.t);
            joiners[i] = j;
        }
    }

    public static void ResetCounters() { Joins = Replaced = 0; joiners.Clear(); }
}

// Where a managed piece's mover was: switched off by whatever holds the piece (HazardMovers: the magnet, the gather, the
// powers), on again when it is let go. Nothing runs on it.
public sealed class DustHold : MonoBehaviour { }

// The old way's per-piece Update (DustField.OldPhysics, and pieces built outside play).
public sealed class DustPourDriver : MonoBehaviour
{
    DustPourPiece piece;
    void Update()
    {
        if (piece == null && !TryGetComponent(out piece)) return;
        float dt = Time.deltaTime;
        if (dt > 0f && (piece.Pouring || piece.Lingering)) piece.Step(dt);
    }
}
