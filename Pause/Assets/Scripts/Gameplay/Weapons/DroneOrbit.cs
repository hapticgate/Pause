using UnityEngine;

// THE SQUAD'S FLOW (1.3.0). The drones hug the ship the way its hearts do (HeartOrbit): one calm, living cloud on a slow, tilted lap
// that swings over the top IN FRONT of the hull, round the side, dips UNDER the bottom BEHIND it, and comes back up over the front.
//
//   * ONE shared angle (Angle) advances once a frame (Advance, called by FloatieBattery.Step); each drone adds its own PHASE, the
//     even share 2 pi rank / members. Nothing is integrated per drone, so nothing can drift apart. One lap every TurnSeconds.
//   * The lap's plane leans Tilt degrees out of the screen (a crowd's a little less, TiltFor), nods (TiltWobble) and rocks its
//     heading (Sway). Its near half keeps the full radius; seen from in front its far half draws nearer the middle, so round the
//     back a drone dips in toward the hull (to cos tilt of the radius at the very back).
//   * DEPTH (Depth: +1 over the front .. -1 under the back) is drawn like a heart's: in front a touch larger and over the hull, behind
//     smaller (DepthScale), dimmer (Lit) and UNDER the hull and the hearts (FloatieCompanion / UltimateGun swap the sorting order).
//   * The radius is the hearts' LIVE outer reach plus half a drone (FloatieBattery passes HeartOrbit.OrbitRadius plus a loop and half a
//     heart), never inside the hull's corner plus a drone; a crowd only widens it as far as even spacing needs (RadiusFor), so the
//     squad stays a tight shell round the hearts whether there is one drone or ten (5 dock + 5 run, limit break).
//   * IN FRONT (Depth >= 0) a drone is always outside the hull rectangle and the hearts' reach (FrontFloor): it never covers the hull or
//     a heart, so nothing hides the heart count. BEHIND it may come in as far as the hull's edge (BackFloor): at least half of it
//     peeks out from under the hull, and it is never over the hull art for more than its pass round the back.
//   * Each drone breathes in a little and drifts a little along its path on its own slow beat (Breathe / Drift).
//   * A drone that joins or leaves (a recruit, a sniper knock-out: DroneSquad.KnockOut) changes the rank of the others: their phases
//     EASE to the new even spacing (EaseRate), and so does the radius. A drone seen for the first time starts on its place.
//   * Near a screen edge the lap is FITTED to the room (Fit): squashed to an ellipse and, when the room is narrower than the lap,
//     slid toward the open side; if even that would cross the clearance circle it becomes a smaller lap BESIDE the ship on the open
//     side. Clamp is only a last resort for a tiny view. Works on any aspect ratio (including the 1080x2520 foldable cover).
// Units are the hull's LOCAL units (the same as the old rest offsets); the view tests convert with the hull's scale.
// No allocations: static arrays, no lists.
public static class DroneOrbit
{
    public const float TurnSeconds = 9f;          // one slow lap round the ship (the hearts take ~5 s: the drones drift behind them)
    public const float EaseRate = 3f;             // 1/s: how fast phases and radii settle after a join / leave
    public const float Tilt = 68f;                // degrees the lap's plane leans out of the screen: how deep the dip under the hull
    public const float CrowdTilt = 1.5f;          // degrees less per drone past four (a crowd's dip is shallower, so the back never bunches)
    public const float MinTilt = 46f;
    public const float TiltWobble = 5f;           // the plane nods by this much...
    public const float Sway = 24f;                // ...and rocks its heading by this much (degrees), slowly
    public const float Reach = 1.02f;             // the radius, x the clearance (hearts' reach + half a drone)
    public const float Breathe = .07f;            // each drone drifts in by up to this share of the radius, on its own beat
    public const float Drift = .16f;              // ...and along its path by up to this share of its half gap
    public const float MaxDriftGap = .6f;         // (radians: the half gap the drift is measured on, at most)
    public const float DepthScale = .14f, DimBack = .35f;   // front a touch larger, back smaller and dimmer (HeartOrbit's look)
    public const float ChordClearance = 1.3f;     // neighbours stay at least this x a drone's size apart over the front
    public const float Air = .25f;                // x a drone's size: the air between a drone and the hull / the hearts (scales with the ship)
    public const float ViewMargin = .05f;
    const float FrontBlend = .35f;                // the floor eases from the back's to the front's over this much depth before z = 0

    public static bool Enabled = true;            // tests / fall back to the old rest places
    public static float Angle { get; private set; }   // radians, shared by the whole squad
    public static float Clock { get; private set; }   // seconds of flow (the plane's nod and sway, each drone's beat)
    public static float Cx { get; private set; }      // the lap's centre, hull-local (0 unless slid at a screen edge)
    public static float Cy { get; private set; }
    public static float Rx { get; private set; }   // current lap radii over the front (local units)
    public static float Ry { get; private set; }

    static readonly float[] phase = new float[DroneSquad.Capacity];
    static readonly float[] target = new float[DroneSquad.Capacity];
    static readonly bool[] member = new bool[DroneSquad.Capacity];
    static readonly bool[] seen = new bool[DroneSquad.Capacity];
    static readonly Vector2[] at = new Vector2[DroneSquad.Capacity];
    static readonly float[] depth = new float[DroneSquad.Capacity];
    static int members;
    static bool ringSeen;
    static float tiltNow = Tilt;
    static Vector2 hullHalf;
    static float droneHalf, frontClear;

    public static bool Ready => Enabled && ringSeen && (Rx > 0f || Ry > 0f);   // false until the first Advance: the old rest places are used
    public static int Members => members;
    public static bool IsMember(int slot) => slot >= 0 && slot < member.Length && member[slot];
    public static float Phase(int slot) => slot >= 0 && slot < phase.Length ? phase[slot] : 0f;
    public static float TargetPhase(int slot) => slot >= 0 && slot < target.Length ? target[slot] : 0f;

    public static void Reset()
    {
        Angle = Clock = 0f; Rx = Ry = Cx = Cy = 0f; members = 0; ringSeen = false;
        tiltNow = Tilt; hullHalf = Vector2.zero; droneHalf = frontClear = 0f;
        for (int i = 0; i < phase.Length; i++) { phase[i] = target[i] = depth[i] = 0f; member[i] = seen[i] = false; at[i] = Vector2.zero; }
    }

    // ---- pure pieces (tests) ----

    // The even share of the lap for member `rank` of `count`.
    public static float PhaseFor(int rank, int count) { return count <= 0 ? 0f : Mathf.PI * 2f * rank / count; }

    // The plane's tilt for `count` drones (before its nod).
    public static float TiltFor(int count) { return Mathf.Max(MinTilt, Tilt - CrowdTilt * Mathf.Max(0, count - 4)); }

    // The lap's radius for `count` drones `droneSize` big: just outside `clear` (Clearance: the hearts' reach / the hull), and wide
    // enough that the drones, evenly spaced and allowing for their drift and breath, stay ChordClearance apart over the front.
    public static float RadiusFor(int count, float clear, float droneSize)
    {
        float r = clear * Reach;
        if (count >= 2) r = Mathf.Max(r, droneSize * ChordClearance / (2f * Mathf.Sin(Mathf.PI / count * (1f - Drift)) * (1f - Breathe)));
        return r;
    }

    // Nothing of the lap's front inside this distance of the hull's centre: the hull rectangle's corner plus a drone (and Air),
    // and the hearts' reach (`heartClear`, local units; 0: none) plus half a drone.
    public static float Clearance(Vector2 half, float droneSize, float heartClear)
    {
        float pad = droneSize * (.5f + Air);
        return Mathf.Max(new Vector2(half.x + pad, half.y + pad).magnitude, heartClear > 0f ? heartClear + pad : 0f);
    }

    // How far from the hull's centre, along `dir` (a unit vector), the rectangle of half size (hx, hy) reaches.
    public static float RectReach(Vector2 dir, float hx, float hy)
    {
        float ax = Mathf.Abs(dir.x), ay = Mathf.Abs(dir.y);
        float tx = ax > 1e-5f ? hx / ax : float.MaxValue, ty = ay > 1e-5f ? hy / ay : float.MaxValue;
        return Mathf.Min(tx, ty);
    }

    // In front: nothing of a drone over the hull rectangle, nor inside the hearts' reach (`hearts`: their reach plus half a drone and
    // Air; 0: none). Behind: its centre no nearer than the hull's edge (half of it always peeks out). Along `dir`, hull-local.
    public static float FrontFloor(Vector2 dir, Vector2 half, float droneHalfSize, float hearts)
    {
        float pad = droneHalfSize * (1f + 2f * Air);
        return Mathf.Max(RectReach(dir, half.x + pad, half.y + pad), hearts);
    }
    public static float BackFloor(Vector2 dir, Vector2 half) { return RectReach(dir, half.x, half.y); }

    static float Wrap(float a)
    {
        while (a > Mathf.PI) a -= Mathf.PI * 2f;
        while (a < -Mathf.PI) a += Mathf.PI * 2f;
        return a;
    }

    // Fits one axis of the lap into the room. `r`: wanted radius, `clear`: nothing of the lap may come nearer the hull than this,
    // `lo` / `hi`: room (local units) on the negative / positive side of the hull for a drone's centre. Returns the radius and the
    // centre shift along the axis. Wide room: (r, 0). Too narrow: slide toward the open side; still too near the hull: a smaller lap
    // wholly beside the clearance circle on the open side.
    public static void Fit(float r, float clear, float lo, float hi, out float radius, out float centre)
    {
        float avail = lo + hi;
        radius = r; centre = 0f;
        if (avail >= 2f * r)
        {
            centre = Mathf.Clamp(0f, r - lo, hi - r);
        }
        else
        {
            radius = Mathf.Max(avail * .5f, 0f); centre = (hi - lo) * .5f;
        }
        if (radius - Mathf.Abs(centre) >= clear - 1e-4f) return;
        // beside the ship, on the open side: the nearest point of the lap is `clear` from the hull's centre
        float dir = hi >= lo ? 1f : -1f;
        float open = Mathf.Max(lo, hi);
        radius = Mathf.Clamp((open - clear) * .5f, 0f, r);
        centre = dir * (clear + radius);
    }

    // One frame. `memberMask`: which slots fly (bit i = slot i); `slots` slots exist. `heartClear`: the hearts' live outer radius in
    // local units (0: none). `ship`: the hull's world position, `scale` its world scale, `view`: the visible world rect (width 0 or
    // huge: unbounded).
    public static void Advance(float dt, int memberMask, int slots, Vector2 halfExtents, float droneSize, float heartClear, Vector2 ship, float scale, Rect view)
    {
        int n = 0;
        for (int i = 0; i < member.Length; i++)
        {
            bool m = i < slots && (memberMask & (1 << i)) != 0;
            member[i] = m;
            if (m) n++;
        }
        members = n;
        int rank = 0;
        float k = dt > 0f ? 1f - Mathf.Exp(-EaseRate * dt) : 0f;
        for (int i = 0; i < member.Length; i++)
        {
            if (!member[i]) { seen[i] = false; continue; }
            target[i] = PhaseFor(rank++, n);
            if (!seen[i]) { phase[i] = target[i]; seen[i] = true; }
            else phase[i] += Wrap(target[i] - phase[i]) * k;
        }
        if (dt > 0f) { Angle = Wrap(Angle + Mathf.PI * 2f * dt / TurnSeconds); Clock += dt; }

        float clear = Clearance(halfExtents, droneSize, heartClear);
        float want = Mathf.Max(RadiusFor(Mathf.Max(1, n), clear, droneSize), clear);
        float wantX = want, wantY = want, wantCx = 0f, wantCy = 0f;
        if (view.width > 0f && view.width < 1000f && scale > 0f)
        {
            float pad = droneSize * .5f + ViewMargin;
            float left = (ship.x - view.xMin) / scale - pad, right = (view.xMax - ship.x) / scale - pad;
            float down = (ship.y - view.yMin) / scale - pad, up = (view.yMax - ship.y) / scale - pad;
            Fit(want, clear, left, right, out wantX, out wantCx);
            Fit(want, clear, down, up, out wantY, out wantCy);
        }
        float wantTilt = TiltFor(Mathf.Max(1, n));
        if (!ringSeen) { Rx = wantX; Ry = wantY; Cx = wantCx; Cy = wantCy; tiltNow = wantTilt; ringSeen = true; }
        else
        {
            Rx += (wantX - Rx) * k; Ry += (wantY - Ry) * k; Cx += (wantCx - Cx) * k; Cy += (wantCy - Cy) * k;
            tiltNow += (wantTilt - tiltNow) * k;
        }

        // every member on the shared tilted plane, then held off the hull / hearts by its depth
        hullHalf = halfExtents; droneHalf = droneSize * .5f;
        frontClear = heartClear > 0f ? heartClear + droneHalf * (1f + 2f * Air) : 0f;
        float cosT = Mathf.Cos((tiltNow + TiltWobble * Mathf.Sin(Clock * .37f)) * Mathf.Deg2Rad);
        float sway = Sway * Mathf.Sin(Clock * .21f + 1.1f) * Mathf.Deg2Rad;
        float half = Mathf.Min(MaxDriftGap, n > 0 ? Mathf.PI / n : Mathf.PI);   // (a lone drone's drift stays a drift, not a surge)
        for (int i = 0; i < member.Length; i++)
        {
            if (!member[i]) { depth[i] = 0f; continue; }
            float beat = Clock * (.55f + .07f * i) + i * 2.3f;
            // its own slow drift along the path and breath inward (never outward: the fitted lap stays the outer edge)
            float th = Angle + phase[i] + Mathf.PI * .5f + Drift * half * Mathf.Sin(beat);
            float breathe = 1f - Breathe * (.5f + .5f * Mathf.Sin(beat * 1.31f + .7f));
            // depth: + over the top in front of the hull, - round the bottom behind it (slot 0 starts at the top, in front)
            float z = Mathf.Sin(th);
            // the far half of a tilted circle draws nearer the middle: round the back the drone dips in toward the hull
            float u = Mathf.Max(0f, -z);
            float reach = breathe * (1f - u * u * (3f - 2f * u) * (1f - cosT));
            float a = th + sway;   // the plane rocks its heading
            depth[i] = z;
            at[i] = HoldOff(new Vector2(Cx + Mathf.Cos(a) * Rx * reach, Cy + Mathf.Sin(a) * Ry * reach), z);
        }
    }

    // A point pushed out from the hull's centre to its depth's floor: in front (z >= 0) outside the hull and the hearts, behind no
    // nearer than the hull's edge, eased between over FrontBlend of depth (so it glides, never snaps, as it comes round the side).
    static Vector2 HoldOff(Vector2 p, float z)
    {
        float d = p.magnitude;
        Vector2 dir = d > 1e-5f ? p / d : Vector2.up;
        float u = Mathf.Clamp01((z + FrontBlend) / FrontBlend);
        float floor = Mathf.Lerp(BackFloor(dir, hullHalf), FrontFloor(dir, hullHalf, droneHalf, frontClear), u * u * (3f - 2f * u));
        return d >= floor ? p : dir * floor;
    }

    // Where member `slot` is, hull-local.
    public static Vector2 Local(int slot) { return slot >= 0 && slot < at.Length ? at[slot] : Vector2.zero; }

    // How far round toward the viewer member `slot` is: -1 (under the hull, at the back) .. 1 (over its front).
    public static float Depth(int slot) { return slot >= 0 && slot < depth.Length ? depth[slot] : 0f; }
    public static bool Behind(int slot) { return Depth(slot) < 0f; }
    // Its drawn size and brightness at that depth.
    public static float DepthScaleOf(int slot) { return 1f + DepthScale * Depth(slot); }
    public static float Lit(int slot) { float z = Depth(slot); return z >= 0f ? 1f : 1f - DimBack * -z; }

    // `p` (world, the transform's place) nudged to keep the drawn body `drawn` (its bounds at `p`) inside the view; the offset between
    // the drawing's centre and `p` (a sprite not centred on its pivot, a tilt) is allowed for. Last resort: Fit already keeps the lap in.
    public static Vector3 Clamp(Vector3 p, Bounds drawn, Rect view)
    {
        if (view.width <= 0f || view.width >= 1000f) return p;
        Vector3 off = drawn.center - p;
        float lox = view.xMin + ViewMargin + drawn.extents.x - off.x, hix = view.xMax - ViewMargin - drawn.extents.x - off.x;
        float loy = view.yMin + ViewMargin + drawn.extents.y - off.y, hiy = view.yMax - ViewMargin - drawn.extents.y - off.y;
        p.x = hix >= lox ? Mathf.Clamp(p.x, lox, hix) : (lox + hix) * .5f;
        p.y = hiy >= loy ? Mathf.Clamp(p.y, loy, hiy) : (loy + hiy) * .5f;
        return p;
    }
}
