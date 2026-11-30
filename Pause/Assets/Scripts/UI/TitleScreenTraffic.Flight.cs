using UnityEngine;
using UnityEngine.SceneManagement;

// Home-screen traffic, flight: the opening fly-in, cruising, boosts, zips, formations, dizzy spins,
// separation, ship-on-ship crashes and pursuits.
public partial class TitleScreenTraffic
{
    // ---------------------------------------------------------------- flight

    // ------------------------------------------------------------- opening fly-in

    // The opening ships set off ArriveStagger apart and each cruises in at its own speed (Entry.cs); the slowest,
    // a far back-layer ship, is home well inside ArriveTotalSeconds.
    public const float ArriveStagger = .12f, ArriveTotalSeconds = 16f;
    readonly Flyer[] arrivals = new Flyer[PoolSize];
    public int Arriving { get { int n = 0; for (int i = 0; i < pool.Length; i++) if (pool[i].active && pool[i].state == State.Arrive) n++; return n; } }

    // The resting spot it was launched at stays its goal; it starts beyond the nearer side edge, a little lower, and
    // cruises in on a gentle curve (a quadratic Bezier), banking with the curve (speed profile: PlanArrival).
    void BeginArrival(Flyer f, float delay)
    {
        if (f == null || !f.active || f.state != State.Cruise) return;
        Vector2 rest = f.pos;
        float m = ReferenceHull * f.scale + .5f;
        bool left = rest.x < view.center.x;
        Vector2 from = new Vector2(left ? view.xMin - m : view.xMax + m, rest.y - Mathf.Min(1.2f, view.height * .08f));
        Vector2 mid = (from + rest) * .5f;
        Vector2 d = rest - from;
        Vector2 perp = new Vector2(-d.y, d.x).normalized;
        f.arriveFrom = from;
        f.arriveRest = rest;
        f.arriveBend = mid + perp * (left ? 1f : -1f) * d.magnitude * .18f;   // a soft arc, bowing upward
        f.arriveDelay = delay;
        f.state = State.Arrive;
        f.stateT = 0f;
        f.pos = from;
        f.heading = ArriveHeadingAt(f, 0f);
        PlanArrival(f);
        f.pos = ArrivePreroll(f, -delay);
        Draw(f, 0f);   // drawn off-screen from the first frame (Launch drew it at its spot)
    }

    static Vector2 ArriveAt(Flyer f, float s)
    {
        float u = 1f - s;
        return u * u * f.arriveFrom + 2f * u * s * f.arriveBend + s * s * f.arriveRest;
    }

    static float ArriveHeadingAt(Flyer f, float s)
    {
        Vector2 tan = 2f * (1f - s) * (f.arriveBend - f.arriveFrom) + 2f * s * (f.arriveRest - f.arriveBend);
        return Mathf.Atan2(tan.y, tan.x);
    }

    void FlyArrive(Flyer f, float dt)
    {
        float t = (f.stateT - f.arriveDelay) / f.entrySeconds;
        if (t < 0f) { f.pos = ArrivePreroll(f, f.stateT - f.arriveDelay); f.turn = 0f; return; }
        if (t >= 1f)
        {
            // home: cruise on, carrying this frame's leftover distance so the speed doesn't dip at the hand-over
            EndArrival(f);
            f.pos += new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading)) * (f.baseSpeed * Mathf.Min(dt, (t - 1f) * f.entrySeconds));
            return;
        }
        // by arc length, so the speed is exactly ArriveSpeedAt x cruise, nose along the path
        float s = BezierParamAt(f.arriveFrom, f.arriveBend, f.arriveRest, ArriveCoveredAt(t, f.entryLead) * f.entryLength);
        float was = f.heading;
        f.pos = ArriveAt(f, s);
        f.heading = ArriveHeadingAt(f, s);
        f.turn = dt > 0f ? Mathf.DeltaAngle(was * Mathf.Rad2Deg, f.heading * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt : 0f;
        float ratio = ArriveSpeedAt(t, f.entryLead);
        f.speed = f.baseSpeed * ratio;
        f.flame = ArriveFlame(ratio);
    }

    // Reaches its resting spot at cruise speed and heading along the path, and cruises on from there.
    void EndArrival(Flyer f)
    {
        f.pos = f.arriveRest;
        f.heading = f.arriveHeading;
        f.turn = 0f;
        f.flame = IdleFlame;
        f.state = State.Cruise;
        f.stateT = 0f;
        f.speed = f.baseSpeed;
        f.waypoint = WaypointAhead(f);   // so cruising on doesn't start with a hard turn
    }

    // A touch while ships are still flying in: each cruises on from where it is, no jump to its spot (the tap goes
    // through as usual; one still waiting off-screen just cruises in from there).
    public void FinishArrivals()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var f = pool[i];
            if (!f.active || f.state != State.Arrive) continue;
            f.state = State.Cruise;
            f.stateT = 0f;
            f.turn = 0f;
            f.flame = IdleFlame;
            f.speed = f.baseSpeed;
        }
    }

    void Fly(Flyer f, float dt)
    {
        var spec = Depths[(int)f.layer];
        f.stateT += dt;
        float want = f.heading;
        float turnRate = spec.turnRate;
        f.turn = 0f;

        switch (f.state)
        {
            case State.Formation:
                FlyFormation(f, dt);
                return;
            case State.Dizzy:
                FlyDizzy(f, dt);
                return;
            case State.Plunge:
                FlyPlunge(f, dt);
                return;
            case State.Arrive:
                FlyArrive(f, dt);
                return;
            case State.Pursue:
                if (f.partner == null || !f.partner.active) { f.state = State.Cruise; break; }
                want = Mathf.Atan2(f.partner.pos.y - f.pos.y, f.partner.pos.x - f.pos.x);
                turnRate = 3.2f;
                f.speedMul = 1.35f;
                break;
            case State.Boost:
                TickBoost(f);
                break;
            case State.ZipIn:
                FlyZipIn(f, dt);
                return;
            case State.ZipOut:
                FlyZipOut(f, dt);
                return;
        }

        if (f.state == State.Cruise || f.state == State.Boost)
        {
            Vector2 to = f.waypoint - f.pos;
            want = Mathf.Atan2(to.y, to.x);
            if (to.sqrMagnitude < .8f * .8f)
            {
                if (f.waypointsLeft > 0) { f.waypointsLeft--; f.waypoint = PickWaypoint(f.layer); }
                else if (view.Contains(f.waypoint)) f.waypoint = ExitPoint(f);
            }
            if (f.state == State.Cruise && !f.ulting && !EliteBusy) MaybeStartSomething(f);
        }

        // steering: turn toward the waypoint, plus a lazy weave
        float diff = Mathf.DeltaAngle(f.heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float steer = Mathf.Clamp(diff * 1.6f, -turnRate, turnRate);
        if (!f.zoomer) steer += Mathf.Sin(now * .9f + f.phase) * .22f;

        if (f.trick == Trick.Loop)
        {
            // a full circle at 2 turns' worth of rate, then back on course
            steer = f.trickDir * 6.283f / 1.05f;
            f.trickT += dt;
            if (f.trickT >= 1.05f) f.trick = Trick.None;
        }
        else if (f.trick == Trick.Roll)
        {
            f.trickT += dt;
            if (f.trickT >= .5f) f.trick = Trick.None;
        }

        if (f.ulting) steer = UltSteer(f, steer, turnRate);
        f.turn = steer;
        f.heading += steer * dt;
        f.speed = f.baseSpeed * f.speedMul * (f.ulting ? UltSlow : 1f) * EliteSpook;
        f.pos += new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading)) * (f.speed * dt);

        // out of the sky and heading away: back to the pool
        float m = ReferenceHull * f.scale + .9f;
        bool outside = f.pos.x < view.xMin - m || f.pos.x > view.xMax + m || f.pos.y < view.yMin - m || f.pos.y > view.yMax + m;
        if (outside && (now - f.born > 2f))
        {
            Vector2 toCenter = view.center - f.pos;
            if (f.pos.x < view.xMin - 3f || f.pos.x > view.xMax + 3f || f.pos.y < view.yMin - 3f || f.pos.y > view.yMax + 3f
                || Vector2.Dot(toCenter, new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading))) < 0f)
                Retire(f);
        }
    }

    void MaybeStartSomething(Flyer f)
    {
        if (now >= f.nextZip) { StartZip(f); return; }
        if (now >= f.nextBoost)
        {
            f.nextBoost = now + Random.Range(5f, 12f);
            // some take off like a ship leaving the dock, the rest just boost
            if (Random.value < .3f && InsideSafe(f.pos, .8f)) { StartZip(f); return; }
            if (Random.value < .4f && f.layer != Depth.Back || Random.value < .15f) { StartBoost(f); return; }
        }
        if (now >= f.nextTrick && f.trick == Trick.None)
        {
            f.nextTrick = now + Random.Range(8f, 16f);
            if (Random.value < .45f)
            {
                f.trickT = 0f;
                f.trickDir = Random.value < .5f ? -1f : 1f;
                if (Random.value < .45f) { f.trick = Trick.Loop; Loops++; }
                else { f.trick = Trick.Roll; Rolls++; }
            }
        }
    }

    public void StartBoost(Flyer f)
    {
        f.state = State.Boost;
        f.stateT = 0f;
        Boosts++;
    }

    // Boost, on the dock launch's curves: the anticipation back-off (the
    // ship eases off and its flame pulls in, a held squash), then the hard
    // eased acceleration with DockLaunch.Flare's exhaust flare and a stretch
    // along the flight line, then it settles back with a small overshoot.
    public const float BoostAnticipation = .3f, BoostBurst = .7f, BoostSettle = .5f;

    void TickBoost(Flyer f)
    {
        float t = f.stateT;
        if (t < BoostAnticipation)
        {
            float back = DockLaunch.BackOff(DockLaunch.UndockTime * t / BoostAnticipation);
            f.speedMul = 1f - .8f * back;
            f.flame = IdleFlame * (1f - .5f * back);
            f.stretchX = 1.04f; f.stretchY = .95f;
        }
        else if (t < BoostAnticipation + BoostBurst)
        {
            float g = (t - BoostAnticipation) / BoostBurst;
            // speed follows the slope of the launch's Flight(f) curve: hard and eased
            f.speedMul = .2f + 2.5f * Mathf.Pow(Mathf.Clamp01(g * 1.6f), DockLaunch.FlightExponent - 1f);
            f.flame = DockLaunch.Flare(g);
            f.stretchX = .95f; f.stretchY = 1.06f;
            if (f.trail == null) AttachTrail(f);
        }
        else if (t < BoostAnticipation + BoostBurst + BoostSettle)
        {
            float g = (t - BoostAnticipation - BoostBurst) / BoostSettle;
            float e = DockTween.InOutCubic(g);
            f.speedMul = Mathf.Lerp(2.7f, 1f, e);
            f.flame = Mathf.Lerp(DockLaunch.Flare(1f), IdleFlame, e);
            bool overshoot = g > .75f;
            f.stretchX = overshoot ? 1.03f : .98f; f.stretchY = overshoot ? .97f : 1.03f;
            if (g > .5f && f.trail != null) ReleaseTrail(f);
        }
        else
        {
            f.flame = IdleFlame; f.stretchX = 1f; f.stretchY = 1f; f.speedMul = 1f;
            f.state = State.Cruise;
        }
    }

    // ------------------------------------------------------- dock-style zips

    public const float ZipBrake = .3f;

    // Take off the way a ship leaves the space dock: brake to a pause, back
    // off and lift (DockLaunch.BackOff / Lift), bank, then accelerate hard
    // along the launch Bezier with the exhaust flaring and fly off-screen.
    public void StartZip(Flyer f)
    {
        f.state = State.ZipOut;
        f.stateT = 0f;
        f.trick = Trick.None;
        f.zipFlying = false;
        f.zipRest = f.pos;
        f.nextZip = float.MaxValue;
        f.zipBank = (Random.value < .5f ? -1f : 1f) * Random.Range(.5f, 1.1f);
        Zips++;
    }

    void FlyZipOut(Flyer f, float dt)
    {
        float t = f.stateT;
        Vector2 dir = new Vector2(Mathf.Cos(f.heading), Mathf.Sin(f.heading));
        if (t < ZipBrake)
        {
            // drift to a stop
            float a = t / ZipBrake;
            f.speedMul = 1f - DockTween.OutCubic(a);
            f.pos += dir * (f.baseSpeed * f.speedMul * dt);
            f.flame = Mathf.Lerp(IdleFlame, DockLaunch.UndockFlame(0f), a);
            f.zipRest = f.pos;
            return;
        }
        float u = t - ZipBrake;
        if (u < DockLaunch.UndockTime)
        {
            // the undock: ease back, lift, lean into the coming turn
            float lift = DockLaunch.Lift(u), back = DockLaunch.BackOff(u);
            f.speedMul = 0f;
            f.pos = f.zipRest - dir * (DockLaunch.BackOffDistance * 2.5f * f.scale * back);
            f.grow = 1f + DockLaunch.LiftGrow * lift;
            f.flame = DockLaunch.UndockFlame(lift);
            f.turn = f.zipBank * 1.6f * lift;
            return;
        }
        if (!f.zipFlying)
        {
            f.zipFlying = true;
            f.zipHeading = f.heading;
            f.zipP0 = f.pos;
            f.zipP1 = f.pos + dir * DockLaunch.ApproachDistance * f.scale;
            Vector2 d2 = Rotate(dir, f.zipBank);
            f.zipP2 = f.zipP1 + d2 * (RayExit(f.zipP1, d2) + ReferenceHull * f.scale + 1.2f);
        }
        float g = (u - DockLaunch.UndockTime) / DockLaunch.FlightTime;
        if (g >= 1f) { Retire(f); return; }
        FlightPose(f, dt, g, DockLaunch.Flight(g), 1f, g);
    }

    // Shared by both zips: place on the launch Bezier at path parameter u and
    // pose (heading along the path, growth, flare, exit stretch, streak).
    void FlightPose(Flyer f, float dt, float g, float u, float facing, float flare)
    {
        Vector2 prevPos = f.pos;
        f.pos = DockTween.Bezier(f.zipP0, f.zipP1, f.zipP2, u);
        Vector2 tangent = (Vector2)DockTween.BezierTangent(f.zipP0, f.zipP1, f.zipP2, u) * facing;
        float along = Mathf.Atan2(tangent.y, tangent.x);
        float prev = f.heading;
        f.heading = facing > 0f
            ? f.zipHeading + Mathf.DeltaAngle(f.zipHeading * Mathf.Rad2Deg, along * Mathf.Rad2Deg) * Mathf.Deg2Rad * DockLaunch.TurnIn(g)
            : along;
        f.turn = dt > 0f ? Mathf.DeltaAngle(prev * Mathf.Rad2Deg, f.heading * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt : 0f;
        f.speed = dt > 0f ? (f.pos - prevPos).magnitude / dt : f.speed;
        f.grow = (1f + DockLaunch.LiftGrow) * DockLaunch.FlightGrow(flare);
        f.flame = DockLaunch.Flare(flare);
        bool stretched = flare > .55f;
        f.stretchX = stretched ? .95f : 1f; f.stretchY = stretched ? 1.06f : 1f;
        if (flare > .12f && f.trail == null) AttachTrail(f);
    }

    // Zoomers: the launch curve backwards in space (offscreen -> spot), nose
    // first, coasting in and easing to a stop (ZoomerEntryPose), then the undock
    // in reverse (settle, shrink back down) -- a lazy drift, a pause, and off it zips.
    void FlyZipIn(Flyer f, float dt)
    {
        if (f.stateT < f.entrySeconds)
        {
            ZoomerEntryPose(f, dt, f.stateT / f.entrySeconds);
            return;
        }
        if (f.trail != null) ReleaseTrail(f);
        float h = f.stateT - f.entrySeconds;
        if (h < DockLaunch.UndockTime)
        {
            float s = DockLaunch.UndockTime - h;
            float lift = DockLaunch.Lift(s);
            f.pos = f.zipP0 + f.zipDir * (DockLaunch.BackOffDistance * 2.5f * f.scale * (1f - DockLaunch.BackOff(s)));
            f.heading = Mathf.Atan2(f.zipDir.y, f.zipDir.x);
            f.grow = 1f;   // already back to size: the coast in shrank it (ZoomerGrowAt)
            f.flame = DockLaunch.UndockFlame(lift);
            f.stretchX = f.stretchY = 1f;
            f.turn = 0f;
            return;
        }
        f.grow = 1f;
        f.flame = IdleFlame;
        f.state = State.Cruise;
        f.stateT = 0f;
        f.speedMul = 1f;
        f.baseSpeed = Depths[(int)f.layer].speed * .45f;   // a lazy drift
        f.waypoint = PickWaypoint(f.layer);
        f.waypointsLeft = 1;
        f.nextZip = now + Random.Range(.8f, 2.2f);
        f.nextBoost = f.nextTrick = float.MaxValue;
    }

    void FlyFormation(Flyer f, float dt)
    {
        var lead = f.partner;
        f.stateT -= 2f * dt;   // stateT counts down here (Fly added dt)
        if (lead == null || !lead.active || lead.state == State.Dizzy || f.stateT <= 0f)
        {
            BreakFormation(f);
            return;
        }
        Vector2 target = lead.pos + Rotate(f.wingOffset, lead.heading);
        float k = 1f - Mathf.Exp(-7f * dt);
        Vector2 before = f.pos;
        f.pos = Vector2.Lerp(f.pos, target, k);
        float prev = f.heading;
        f.heading = Mathf.LerpAngle(f.heading * Mathf.Rad2Deg, lead.heading * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
        f.turn = (f.heading - prev) / dt;
        f.flame = lead.flame;
        f.stretchX = lead.stretchX; f.stretchY = lead.stretchY;
        f.speed = (f.pos - before).magnitude / dt;
    }

    void BreakFormation(Flyer f)
    {
        f.partner = null;
        f.state = State.Cruise;
        f.stateT = 0f;
        f.heading += (Random.value < .5f ? -1f : 1f) * Random.Range(.35f, .6f);
        f.waypoint = PickWaypoint(f.layer);
        f.waypointsLeft = 0;
        f.trick = Trick.Roll; f.trickT = 0f; Rolls++;   // peel off with a roll
        f.flame = IdleFlame; f.stretchX = f.stretchY = 1f; f.speedMul = 1f;
    }

    void FlyDizzy(Flyer f, float dt)
    {
        // tumbling off from the bump, slowing down, spinning less and less
        f.pos += f.tumble * dt;
        f.tumble *= Mathf.Exp(-1.6f * dt);
        f.spinVel = Mathf.Lerp(f.spinVel, Mathf.Sign(f.spinVel) * 160f, 1f - Mathf.Exp(-2f * dt));
        f.spin += f.spinVel * dt;
        f.flame = .15f;
        f.stretchX = f.stretchY = 1f;
        if (f.stateT < 1.15f) return;

        // the beat lands: pop, or shake it off and boost away
        ReleaseStars(f);
        if (f.pendingPop)
        {
            Explode(f, .75f);
            Retire(f);
            return;
        }
        f.hullSpin = Mathf.Repeat(f.hullSpin + f.spin, 360f);   // no snap back
        f.spin = 0f;
        f.spinVel = 0f;
        f.heading = Mathf.Atan2(safe.center.y - f.pos.y, safe.center.x - f.pos.x) + Random.Range(-.6f, .6f);
        f.waypoint = ExitPoint(f);
        f.waypointsLeft = 0;
        StartBoost(f);
    }

    // Same-layer ships that aren't meant to crash swerve apart: a near miss.
    void Separate(float dt)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var a = pool[i];
            if (!a.active || a.state == State.Dizzy || a.state == State.ZipIn || a.state == State.ZipOut || a.state == State.Plunge || a.state == State.Arrive) continue;
            for (int j = i + 1; j < pool.Length; j++)
            {
                var b = pool[j];
                if (!b.active || b.layer != a.layer || b.state == State.Dizzy || b.state == State.ZipIn || b.state == State.ZipOut || b.state == State.Plunge || b.state == State.Arrive) continue;
                if (a.partner == b || b.partner == a) continue;
                if (CanCrash(a, b)) continue;
                Vector2 d = b.pos - a.pos;
                float near = (a.radius + b.radius) * 2.2f;
                if (d.sqrMagnitude > near * near || d.sqrMagnitude < 1e-6f) continue;
                float side = Cross(new Vector2(Mathf.Cos(a.heading), Mathf.Sin(a.heading)), d) > 0f ? -1f : 1f;
                if (a.state != State.Formation) a.heading += side * 1.8f * dt;
                if (b.state != State.Formation) b.heading -= side * 1.8f * dt;
            }
        }
    }

    bool CanCrash(Flyer a, Flyer b)
    {
        if (a.layer != b.layer) return false;          // depth reads right
        if (EliteBusy) return false;                   // one show at a time
        if (now < nextCrashAt) return false;           // rate limit
        if (a.state == State.Dizzy || b.state == State.Dizzy) return false;
        if (a.state == State.Plunge || b.state == State.Plunge) return false;
        if (a.state == State.Arrive || b.state == State.Arrive) return false;   // still flying in
        if (a.partner == b && a.state == State.Formation) return false;
        if (b.partner == a && b.state == State.Formation) return false;
        return true;
    }

    // Circle overlap within a layer; no physics engine.
    void DetectCrashes()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            var a = pool[i];
            if (!a.active) continue;
            for (int j = i + 1; j < pool.Length; j++)
            {
                var b = pool[j];
                if (!b.active || !CanCrash(a, b)) continue;
                float r = a.radius + b.radius;
                if ((a.pos - b.pos).sqrMagnitude > r * r) continue;
                Vector2 at = (a.pos + b.pos) * .5f;
                if (!CrashSiteOk(a.layer, at)) continue;
                Crash(a, b, at);
                return;   // one per frame
            }
        }
    }

    bool CrashSiteOk(Depth layer, Vector2 at)
    {
        Rect s = safe;
        if (at.x < s.xMin + .3f || at.x > s.xMax - .3f || at.y < s.yMin + .3f || at.y > s.yMax - .3f) return false;
        if (Overlaps(logo, at, .5f)) return false;
        if (layer == Depth.Front && Overlaps(menu, at, .2f)) return false;
        return true;
    }

    void Crash(Flyer a, Flyer b, Vector2 at)
    {
        if (a.layer != b.layer) CrossLayerCrashes++;   // can't happen; the tests watch it
        crashTimes[Crashes % CrashLog] = now;
        crashLayers[Crashes % CrashLog] = (int)a.layer;
        crashSites[Crashes % CrashLog] = at;
        Crashes++;
        nextCrashAt = now + Random.Range(crashInterval.x, crashInterval.y);
        EndPursuit();

        // who blows up and who gets the dizzy beat
        if (Random.value < .5f) { var t = a; a = b; b = t; }

        var spec = Depths[(int)a.layer];
        Impact(at, a.layer, a.scale, a.id);
        Explode(a, 1f);
        Retire(a);

        if (b.wind || Random.value < .3f)
        {
            Explode(b, 1f);
            Retire(b);
        }
        else
        {
            if (b.trail != null) ReleaseTrail(b);
            b.state = State.Dizzy; b.grow = 1f; b.stretchX = b.stretchY = 1f;
            b.stateT = 0f;
            b.trick = Trick.None;
            b.partner = null;
            b.speedMul = 1f;
            Vector2 away = (b.pos - at).sqrMagnitude > 1e-6f ? (b.pos - at).normalized : Vector2.up;
            b.tumble = away * spec.speed * 1.6f;
            b.spinVel = (Random.value < .5f ? -1f : 1f) * 900f;
            b.pendingPop = Random.value < .45f;
            AttachStars(b);
            DizzyBeats++;
        }
        nextSpawnAt[(int)a.layer] = Mathf.Max(nextSpawnAt[(int)a.layer], now + respawnDelay.x);
    }

    // Pick two cruisers on one layer and send them at each other.
    void Matchmake()
    {
        if (EliteBusy) return;
        if (pursuerA != null)
        {
            if (now - pursuitStarted > 4f) { EndPursuit(); nextCrashAt = now + 1f; }
            return;
        }
        if (now < nextCrashAt) return;

        float roll = Random.value;
        int first = roll < .5f ? 1 : roll < .8f ? 0 : 2;
        for (int k = 0; k < 3; k++)
        {
            var layer = (Depth)((first + k) % 3);
            Flyer best1 = null, best2 = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < pool.Length; i++)
            {
                var a = pool[i];
                if (!Matchable(a, layer)) continue;
                for (int j = i + 1; j < pool.Length; j++)
                {
                    var b = pool[j];
                    if (!Matchable(b, layer)) continue;
                    if (!CrashSiteOk(layer, (a.pos + b.pos) * .5f)) continue;
                    float d = (a.pos - b.pos).sqrMagnitude;
                    if (d < bestD) { bestD = d; best1 = a; best2 = b; }
                }
            }
            if (best1 == null) continue;
            pursuerA = best1; pursuerB = best2;
            best1.state = State.Pursue; best1.partner = best2; best1.trick = Trick.None;
            best2.state = State.Pursue; best2.partner = best1; best2.trick = Trick.None;
            pursuitStarted = now;
            return;
        }
    }

    bool Matchable(Flyer f, Depth layer)
    {
        return f.active && f.layer == layer && f.state == State.Cruise && !f.zoomer &&
               InsideSafe(f.pos, .6f);
    }

    void EndPursuit()
    {
        if (pursuerA != null && pursuerA.state == State.Pursue) { pursuerA.state = State.Cruise; pursuerA.partner = null; pursuerA.speedMul = 1f; }
        if (pursuerB != null && pursuerB.state == State.Pursue) { pursuerB.state = State.Cruise; pursuerB.partner = null; pursuerB.speedMul = 1f; }
        pursuerA = pursuerB = null;
    }
}
