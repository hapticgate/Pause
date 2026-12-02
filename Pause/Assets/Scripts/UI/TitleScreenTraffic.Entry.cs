using UnityEngine;

// Home-screen traffic: how ships come into the sky.
//
// Every entry is a craft cruising in, never a ship yanked onto the screen:
//
//   * The opening fly-in (Arrive, BeginArrival / FlyArrive) runs the same soft arc as before, from beyond the nearer
//     side edge to the resting spot the ship would have popped in at, but at the ship's own cruise speed: it starts a
//     little quicker (at most ArriveLead x cruise) and eases down to exactly its cruise speed, with zero acceleration,
//     the moment it hands over to Cruise. The ease is capped at ArriveMaxAccel, so a short arc just drifts in nearly
//     flat. Speed follows arc length (not the Bezier parameter), so it never surges round the bend, and the nose
//     follows the path all the way in.
//   * Zoomers (ZipIn) still fly the dock launch's curve backwards to a spot, settle and zip off; on the way in they
//     come from the edge nearest that spot and coast along the curve at ZoomerLead x their layer's cruise (a long
//     curve a little quicker, so none takes over ZoomerMaxSeconds), easing smoothly to a stop (speed ~ (1 - t)^2),
//     no streak, and the launch size they carry shrinks back to 1 slowly over the whole run.
//   * Every entry starts fully off-screen (EnsureOffscreen, KeepWingmanOffscreen) and is already moving: an opening
//     ship waiting for its turn is further back along its line (ArrivePreroll); regular respawns (EnterFromEdge)
//     cruise in at a constant speed.
public partial class TitleScreenTraffic
{
    public const float ArriveLead = 1.6f;        // the opening fly-in's starting speed, x the ship's cruise speed (at most)
    public const float ArriveMaxAccel = 1f;      // world units / s^2: the most it ever eases off by
    public const float ZoomerLead = 2.2f;        // a zoomer's speed as it comes on screen, x its layer's cruise
    public const float ZoomerMaxSeconds = 7f;    // a long curve coasts a little quicker rather than drag on
    const int PathSteps = 16;                    // arc-length samples per Bezier

    // ---- arc length on a quadratic Bezier (no allocation; a few dozen evaluations per arriving ship per frame)

    public static float BezierLength(Vector2 a, Vector2 b, Vector2 c)
    {
        float len = 0f;
        Vector2 prev = a;
        for (int i = 1; i <= PathSteps; i++)
        {
            Vector2 p = DockTween.Bezier(a, b, c, i / (float)PathSteps);
            len += (p - prev).magnitude;
            prev = p;
        }
        return len;
    }

    // The Bezier parameter `dist` along the curve (piecewise-linear inverse of the arc length).
    public static float BezierParamAt(Vector2 a, Vector2 b, Vector2 c, float dist)
    {
        if (dist <= 0f) return 0f;
        float run = 0f;
        Vector2 prev = a;
        for (int i = 1; i <= PathSteps; i++)
        {
            Vector2 p = DockTween.Bezier(a, b, c, i / (float)PathSteps);
            float seg = (p - prev).magnitude;
            if (run + seg >= dist) return (i - 1 + (seg > 1e-6f ? (dist - run) / seg : 0f)) / PathSteps;
            run += seg;
            prev = p;
        }
        return 1f;
    }

    // ---- the opening fly-in's speed profile: v(t) = cruise * (1 + (lead - 1)(1 - t)^2), t = 0..1 over the arc

    // Speed at t, as a multiple of cruise.
    public static float ArriveSpeedAt(float t, float lead)
    {
        float u = 1f - Mathf.Clamp01(t);
        return 1f + (lead - 1f) * u * u;
    }

    // Fraction of the arc covered by t (the integral of ArriveSpeedAt, normalised).
    public static float ArriveCoveredAt(float t, float lead)
    {
        t = Mathf.Clamp01(t);
        float u = 1f - t, x = lead - 1f;
        return (t + x * (1f - u * u * u) / 3f) / (1f + x / 3f);
    }

    // The starting lead for an arc of `length` at `cruise`, so the ease-off never exceeds ArriveMaxAccel
    // (peak deceleration 2 x cruise^2 (1 + x/3) / length, x = lead - 1).
    public static float ArriveLeadFor(float cruise, float length)
    {
        if (cruise <= 1e-4f || length <= 1e-4f) return 1f;
        float q = ArriveMaxAccel * length / (2f * cruise * cruise);
        float x = 1.5f * (Mathf.Sqrt(1f + 4f * q / 3f) - 1f);
        return 1f + Mathf.Clamp(x, 0f, ArriveLead - 1f);
    }

    // Plans the fly-in along the arc already laid out in arriveFrom / arriveBend / arriveRest.
    void PlanArrival(Flyer f)
    {
        f.entryLength = BezierLength(f.arriveFrom, f.arriveBend, f.arriveRest);
        f.entryLead = ArriveLeadFor(f.baseSpeed, f.entryLength);
        float cruise = Mathf.Max(.05f, f.baseSpeed);
        f.entrySeconds = Mathf.Max(.1f, f.entryLength / (cruise * (1f + (f.entryLead - 1f) / 3f)));
        // it hands over to Cruise along the path, so there's no turn on the spot when it gets there
        f.arriveHeading = ArriveHeadingAt(f, 1f);
        f.flame = ArriveFlame(f.entryLead);
    }

    // Before its turn (`early` seconds, <= 0) a ship is already on its way, further back along the arc's opening line
    // at its starting speed, so it never starts from a standstill: off-screen the whole time, it just keeps coming.
    Vector2 ArrivePreroll(Flyer f, float early)
    {
        float h = ArriveHeadingAt(f, 0f);
        return f.arriveFrom + new Vector2(Mathf.Cos(h), Mathf.Sin(h)) * (f.baseSpeed * f.entryLead * Mathf.Min(0f, early));
    }

    static float ArriveFlame(float speedRatio)
    {
        return Mathf.Lerp(IdleFlame, DockLaunch.UndockFlame(1f), Mathf.Clamp01((speedRatio - 1f) / (ArriveLead - 1f)));
    }

    // Seconds until the slowest opening ship is home (tests, and anything that waits for the sky to fill).
    public float OpeningSeconds
    {
        get
        {
            float latest = 0f;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i].active && pool[i].state == State.Arrive)
                    latest = Mathf.Max(latest, pool[i].arriveDelay + pool[i].entrySeconds - pool[i].stateT);
            return latest;
        }
    }

    // Of a few candidate waypoints, the one closest to dead ahead (where an opening ship heads once it's home).
    Vector2 WaypointAhead(Flyer f)
    {
        Vector2 dir = new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading));
        Vector2 best = f.waypoint;
        float bestDot = Vector2.Dot((best - f.pos).normalized, dir);
        for (int i = 0; i < 6; i++)
        {
            Vector2 w = PickWaypoint(f.layer);
            Vector2 to = w - f.pos;
            if (to.sqrMagnitude < 1.5f * 1.5f) continue;   // too close to count as a heading
            float dot = Vector2.Dot(to.normalized, dir);
            if (dot > bestDot) { bestDot = dot; best = w; }
        }
        return best;
    }

    // ---- zoomers: the dock launch curve backwards (zipP2 -> zipP1 -> zipP0), coasting to a stop

    // Called from Launch once EnterFromEdge has laid out the curve.
    void PlanZoomerEntry(Flyer f)
    {
        EnsureOffscreen(ref f.zipP2, f.zipP2 - f.zipP1, f);
        f.pos = f.zipP2;
        f.entryLength = BezierLength(f.zipP2, f.zipP1, f.zipP0);
        // distance = v0 * T / 3 for v = v0 (1 - t)^2
        float v0 = Mathf.Max(Depths[(int)f.layer].speed * ZoomerLead, 3f * f.entryLength / ZoomerMaxSeconds);
        f.entrySeconds = Mathf.Max(.5f, 3f * f.entryLength / v0);
        f.entryLead = v0;
        Vector2 tan = DockTween.BezierTangent(f.zipP2, f.zipP1, f.zipP0, 0f);
        f.heading = Mathf.Atan2(tan.y, tan.x);
        f.grow = ZoomerGrowAt(0f);
        f.flame = 1f;
        f.stretchX = f.stretchY = 1f;
    }

    // Unit direction a zoomer flies in along to reach `rest`: straight in from the view edge nearest to it.
    Vector2 ZoomerInbound(Vector2 rest)
    {
        float l = rest.x - view.xMin, r = view.xMax - rest.x, b = rest.y - view.yMin, t = view.yMax - rest.y;
        float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
        if (m == l) return Vector2.right;
        if (m == r) return Vector2.left;
        return m == b ? Vector2.up : Vector2.down;
    }

    // The climbed-out size of a launch (lift-off plus fly-out growth), shrinking back to 1 in step with the
    // distance covered: slow, and slower still as it eases to a stop, so the settle that follows needs no shrink.
    public static float ZoomerGrowAt(float covered)
    {
        float top = (1f + DockLaunch.LiftGrow) * (1f + DockLaunch.FlightGrowth);
        return 1f + (top - 1f) * (1f - Mathf.Clamp01(covered));
    }

    // g: 0..1 through the entry.
    void ZoomerEntryPose(Flyer f, float dt, float g)
    {
        g = Mathf.Clamp01(g);
        float u = 1f - g;
        float covered = 1f - u * u * u;
        float s = BezierParamAt(f.zipP2, f.zipP1, f.zipP0, covered * f.entryLength);
        float prev = f.heading;
        f.pos = DockTween.Bezier(f.zipP2, f.zipP1, f.zipP0, s);
        Vector2 tan = DockTween.BezierTangent(f.zipP2, f.zipP1, f.zipP0, s);
        if (tan.sqrMagnitude > 1e-8f) f.heading = Mathf.Atan2(tan.y, tan.x);
        f.turn = dt > 0f ? Mathf.DeltaAngle(prev * Mathf.Rad2Deg, f.heading * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt : 0f;
        f.speed = f.entryLead * u * u;
        f.grow = ZoomerGrowAt(covered);
        f.flame = Mathf.Lerp(DockLaunch.UndockFlame(1f), 1f, u * u);
        f.stretchX = f.stretchY = 1f;
    }

    // ---- spawning off-screen

    // How far a ship's drawing can reach from its centre (hull plus lift-off growth, bank and stretch slack).
    float HullReach(Flyer f)
    {
        return ReferenceHull * f.scale * (1f + DockLaunch.LiftGrow) * (1f + DockLaunch.FlightGrowth) * .5f * 1.15f;
    }

    // Pushes p further along `away` until the whole hull is outside the view.
    void EnsureOffscreen(ref Vector2 p, Vector2 away, Flyer f)
    {
        if (away.sqrMagnitude < 1e-8f) away = p - view.center;
        if (away.sqrMagnitude < 1e-8f) away = Vector2.right;
        away.Normalize();
        float pad = HullReach(f);
        for (int i = 0; i < 40 && Overlaps(view, p, pad); i++) p += away * .25f;
    }

    // A wingman joining a leader that is still off-screen comes in with it, so both start back far enough that
    // neither shows a sliver of hull (the pair keeps its spacing; nothing has to catch up).
    void KeepWingmanOffscreen(Flyer wing, Flyer leader)
    {
        if (!FullyOffscreen(leader)) return;
        Vector2 back = -new Vector2(Mathf.Cos(leader.heading), Mathf.Sin(leader.heading));
        for (int i = 0; i < 40 && !FullyOffscreen(wing); i++)
        {
            leader.pos += back * .25f;
            wing.pos += back * .25f;
        }
    }

    public bool FullyOffscreen(Flyer f)
    {
        return !Overlaps(view, f.pos, HullReach(f));
    }
}
