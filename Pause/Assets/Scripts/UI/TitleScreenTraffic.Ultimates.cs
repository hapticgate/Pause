using UnityEngine;
using UnityEngine.UI;

// Home-screen traffic, combat: the ultimates (planning, wind-up, and each ship's cosmetic copy of its attack).
// The rules are described at the top of TitleScreenTraffic.Combat.cs.
public partial class TitleScreenTraffic
{
    // ---------------------------------------------------------- ultimates

    void TickUltimates(float dt)
    {
        int on = ActiveUlts;
        for (int i = 0; i < pool.Length; i++)
        {
            var f = pool[i];
            if (!f.active || f.ulting || now < f.ultAt) continue;
            if (EliteBusy) continue;   // the elite's run: no ultimates meanwhile
            if (!CanUlt(f)) continue;
            if (on >= MaxUlts) { f.ultAt = now + .5f; UltsBlocked++; continue; }
            Ult u = null;
            for (int k = 0; k < MaxUlts; k++) if (!ults[k].on) { u = ults[k]; break; }
            if (u == null) continue;
            StartUlt(f, u);
            on++;
        }
        PeakUlts = Mathf.Max(PeakUlts, on);
        for (int k = 0; k < MaxUlts; k++) if (ults[k].on) StepUlt(ults[k], dt);
    }

    bool CanUlt(Flyer f)
    {
        if (f.state != State.Cruise && f.state != State.Boost) return false;
        if (f.trick != Trick.None) return false;
        return InsideSafe(f.pos, .7f);
    }

    void StartUlt(Flyer f, Ult u)
    {
        f.ultAt = float.MaxValue;
        f.ulting = true;
        f.ultT = 0f;
        if (f.state == State.Boost) { f.state = State.Cruise; f.speedMul = 1f; f.flame = IdleFlame; f.stretchX = f.stretchY = 1f; }
        u.on = true;
        u.firing = false;
        u.owner = f;
        u.l = ShipLoadoutTable.For(f.id);
        u.t = 0f; u.next = 0f; u.fired = 0; u.hops = 0; u.hitCount = 0; u.angle = 90f;
        u.held = u.disc = null;
        for (int i = 0; i < u.marks.Length; i++) u.marks[i] = null;
        f.aim = Nearest(f, Nose(f), 5f * Mathf.Max(.6f, f.scale), true);
        // the tell: the attack's own burst flaring at the nose
        Play(FxSource.Burst, f.id, Nose(f), Vector3.one * .55f * f.scale, f.heading * Mathf.Rad2Deg - 90f, ShipFxArt.BurstTicks,
             false, 0f, f, ReferenceHull * f.scale * .5f, f.layer, 2);
        UltsFired++;
        AttacksFired[(int)u.l.attack]++;
    }

    // While it winds up (and holds a beam) the ship turns onto its mark.
    float UltSteer(Flyer f, float steer, float turnRate)
    {
        if (f.aim == null || !f.aim.active || f.aim.layer != f.layer) return steer * .3f;
        float want = Mathf.Atan2(f.aim.pos.y - f.pos.y, f.aim.pos.x - f.pos.x);
        float diff = Mathf.DeltaAngle(f.heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        return Mathf.Clamp(diff * 3f, -2.6f, 2.6f);
    }

    void EndUltimate(Flyer f)
    {
        f.ulting = false;
        f.aim = null;
        for (int k = 0; k < MaxUlts; k++)
        {
            var u = ults[k];
            if (!u.on || u.owner != f) continue;
            StopUlt(u);
        }
        // a held beam or cone riding this ship goes with it
        for (int i = 0; i < FxPool; i++) if (fxs[i].on && fxs[i].follow == f) StopFx(fxs[i]);
    }

    void StopUlt(Ult u)
    {
        if (u.held != null) StopFx(u.held);
        if (u.disc != null) StopFx(u.disc);
        u.held = u.disc = null;
        for (int i = 0; i < u.marks.Length; i++) if (u.marks[i] != null) { StopFx(u.marks[i]); u.marks[i] = null; }
        u.on = false;
        if (u.owner != null) { u.owner.ulting = false; u.owner.aim = null; }
        u.owner = null;
    }

    void StepUlt(Ult u, float dt)
    {
        var f = u.owner;
        if (f == null || !f.active) { StopUlt(u); return; }
        f.ultT += dt;
        if (!u.firing)
        {
            if (f.ultT < UltWindup) return;
            u.firing = true;
            u.t = 0f;
            Fire(u);
            if (!u.on) return;
        }
        else u.t += dt;
        Step(u, dt);
    }

    void Fire(Ult u)
    {
        var f = u.owner;
        var l = u.l;
        float s = f.scale;
        Vector2 nose = Nose(f);
        float deg = f.heading * Mathf.Rad2Deg - 90f;
        switch (l.attack)
        {
            case ShipAttack.IonLaser:
                // a thin laser sweeping across the heading (Step)
                u.held = Play(FxSource.Loop, f.id, nose, new Vector3(4f, .8f * s, 1f), deg, ShipFxArt.LoopTicks, true, IonSweepSeconds + .2f,
                              null, 0f, f.layer, 1);
                break;
            case ShipAttack.FrostNova:
                // a ring growing from the hull (Step), killing what it reaches
                u.held = Play(FxSource.Loop, f.id, f.pos, Vector3.one * .3f, 0f, ShipFxArt.LoopTicks, true, NovaSweepSeconds + .2f,
                              null, 0f, f.layer, 0);
                break;
            case ShipAttack.WardenSentries:
                {
                    // two sentry turrets stand off the wings for a share of their in-game life, shooting the nearest ship
                    // (the open turret as play draws it once deployed: ShipFxArt.UltimatePart.Turret)
                    Vector2 fwd = Dir(f.heading), side = new Vector2(-fwd.y, fwd.x);
                    u.held = Play(FxSource.Loop, f.id, f.pos + fwd * 2.2f * s - side * 1.5f * s, Vector3.one * .8f * s, 0f,
                                  ShipFxArt.LoopTicks, true, SentrySeconds, null, 0f, f.layer, 1, ShipFxArt.UltimatePart.Turret);
                    u.disc = Play(FxSource.Loop, f.id, f.pos + fwd * 2.2f * s + side * 1.5f * s, Vector3.one * .8f * s, 0f,
                                  ShipFxArt.LoopTicks, true, SentrySeconds, null, 0f, f.layer, 1, ShipFxArt.UltimatePart.Turret);
                }
                break;
            case ShipAttack.Nuke:
                // a warhead drops onto the impact point, then blows (Step)
                u.point = nose + Dir(f.heading) * 3.5f * s;
                u.held = Play(FxSource.Loop, f.id, u.point + Vector2.up * 3.2f * s, Vector3.one * .5f * s, 180f, ShipFxArt.LoopTicks, true, NukeFlightSeconds + .1f,
                              null, 0f, f.layer, 1);
                break;
            case ShipAttack.RailSlug:
                {
                    Vector2 d = Dir(f.heading);
                    float len = RayExit(nose, d) + .4f;
                    float half = l.width * s;
                    Play(FxSource.Loop, f.id, nose + d * len * .5f, new Vector3(half * 2f * 1.6f, len, 1f), deg,
                         ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 1);
                    Play(FxSource.Burst, f.id, nose, Vector3.one * 1.1f * s, deg, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3);
                    KillInLine(f, nose, d, len, half);
                    Done(u);
                }
                break;
            case ShipAttack.ArcaneEye:
                {
                    // the eye opens ahead and runes mark up to three ships; they blow up shortly after
                    u.held = Play(FxSource.Loop, f.id, nose, Vector3.one * .6f * s, deg, ShipFxArt.LoopTicks, true, 1.2f, f,
                                  ReferenceHull * s * .5f + .4f * s, f.layer, 1);
                    int n = Pick(f, nose, 6f * s + 2f, Mathf.Min(3, l.shots));
                    for (int i = 0; i < n; i++)
                    {
                        u.hit[i] = picks[i];
                        Play(FxSource.Loop, f.id, picks[i].pos, Vector3.one * .4f * s, 0f, ShipFxArt.LoopTicks, true, .9f, null, 0f, f.layer, 3,
                             ShipFxArt.UltimatePart.Mark);
                    }
                    u.hitCount = n;
                }
                break;
            case ShipAttack.HeatWave:
                u.point = new Vector2(nose.y, nose.y);   // where it started, where it is
                u.held = Play(FxSource.Loop, f.id, new Vector2(view.center.x, nose.y), new Vector3(view.width, .9f * s, 1f), 0f,
                              ShipFxArt.LoopTicks, true, 0f, null, 0f, f.layer, 1);
                break;
            case ShipAttack.BoomerangStar:
                u.held = Play(FxSource.Loop, f.id, nose, Vector3.one * .8f * s, 0f, ShipFxArt.LoopTicks, true, 0f, null, 0f, f.layer, 3);
                // the second star leaves the tail (the demo shows the base pair)
                u.disc = Play(FxSource.Loop, f.id, f.pos - Dir(f.heading) * ReferenceHull * s * .5f, Vector3.one * .7f * s, 0f,
                              ShipFxArt.LoopTicks, true, 0f, null, 0f, f.layer, 3);
                break;
            case ShipAttack.ProximityMines:
                {
                    int n = Mathf.Min(3, l.shots);
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i - (n - 1) * .5f) * 36f;
                        u.pts[i] = nose + Rotate(Dir(f.heading), -a * Mathf.Deg2Rad) * ((2f + 1.2f * i) * s);
                        u.marks[i] = Play(FxSource.Loop, f.id, u.pts[i], Vector3.one * .5f * s, 0f, ShipFxArt.LoopTicks, true, 0f, null, 0f, f.layer, 1);
                    }
                    u.hitCount = n;
                }
                break;
            case ShipAttack.AbductHurl:
                {
                    var grabbed = Nearest(f, nose, 8f * s + 1f, true);
                    if (grabbed == null) { Done(u); break; }
                    u.hit[0] = grabbed;
                    u.hitCount = 1;
                    Vector2 d = grabbed.pos - nose;
                    Play(FxSource.Loop, f.id, (nose + grabbed.pos) * .5f, new Vector3(.35f * s, Mathf.Max(.4f, d.magnitude), 1f),
                         Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f, ShipFxArt.LoopTicks, true, .5f, null, 0f, f.layer, 1);
                }
                break;
            case ShipAttack.GaleWings:
                {
                    // the pair of gust wings (Dove_attack's loop), drawn square so its pixels stay crisp
                    u.held = Play(FxSource.Loop, f.id, nose + Dir(f.heading) * (1.2f * s), Vector3.one * (4.4f * s), deg,
                                  ShipFxArt.LoopTicks, true, .8f, f, ReferenceHull * s * .5f + 1.2f * s, f.layer, 1);
                    // ships in the cone are shoved up and out (Step)
                    int n = Pick(f, nose, 5f * s, 4);
                    Vector2 fwd = Dir(f.heading);
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 away = (picks[i].pos - nose).normalized;
                        u.hit[i] = picks[i];
                        u.pts[i] = (away * .9f + fwd).normalized;
                    }
                    u.hitCount = n;
                }
                break;
            case ShipAttack.Blowtorch:
                {
                    float range = l.range * .7f * s;
                    float halfWidth = Mathf.Tan(l.width * Mathf.Deg2Rad) * range;
                    u.held = Play(FxSource.Loop, f.id, nose, new Vector3(halfWidth * 2f * 1.15f, range, 1f), deg,
                                  ShipFxArt.LoopTicks, true, Mathf.Min(l.duration * .8f, 3f), f, ReferenceHull * s * .5f + range * .5f, f.layer, 1);
                }
                break;
            case ShipAttack.ThrownDisc:
                // the shell is thrown from the nose and ricochets off the screen edges (Step)
                u.point = nose;
                u.vel = Dir(f.heading) * l.speed * .5f * s;
                u.held = Play(FxSource.Loop, f.id, u.point, Vector3.one * (l.range * 2f / .55f) * s, 0f, ShipFxArt.LoopTicks,
                              true, 3f, null, 0f, f.layer, 3);
                break;
            case ShipAttack.ChainLightning:
                u.point = nose;
                u.next = 0f;
                break;
        }
    }

    void Done(Ult u)
    {
        if (u.owner != null) { u.owner.ulting = false; u.owner.aim = null; }
        u.on = false;
        u.held = u.disc = null;
        u.owner = null;
    }

    void Step(Ult u, float dt)
    {
        if (!u.on) return;
        var f = u.owner;
        var l = u.l;
        float s = f.scale;
        switch (l.attack)
        {
            case ShipAttack.CometStreak:
                while (u.fired < l.shots && u.t >= u.fired * .16f)
                {
                    Launch(f, BoltKind.Straight, Nose(f), Rotate(Dir(f.heading), -ShipAttackRunner.StreakAngle(u.fired) * Mathf.Deg2Rad),
                           Mathf.Max(3f, l.speed * .55f * s), l.width * .6f * s, .55f * s, null);
                    u.fired++;
                }
                if (u.fired >= l.shots) Done(u);
                break;

            case ShipAttack.SkyJavelins:
                {
                    int count = Mathf.Clamp(l.shots, 1, SkyJavelinLanes.MaxCount);
                    float minX = view.xMin + SkyJavelinLanes.EdgeMargin, maxX = view.xMax - SkyJavelinLanes.EdgeMargin;
                    float pitch = SkyJavelinLanes.Pitch(count, l.range * s, 1f, minX, maxX);
                    while (u.fired < count && u.t >= u.fired * .08f)
                    {
                        float x = SkyJavelinLanes.LaneX(u.fired, count, f.pos.x, pitch, minX, maxX);
                        var b = Launch(f, BoltKind.Javelin, new Vector2(x, view.yMax + .6f), Vector2.down,
                                       l.speed * .45f, l.width * s, .9f * s, null);
                        if (b != null) b.stopY = f.pos.y + .3f * s;
                        u.fired++;
                    }
                    if (u.fired >= count) Done(u);
                }
                break;

            case ShipAttack.ChainLightning:
                while (u.on && u.t >= u.next)
                {
                    float reach = (u.hops == 0 ? l.range : l.width) * .8f * s + .4f;
                    var t = NearestUnhit(u, u.point, reach);
                    if (t == null || u.hops >= l.maxHits)
                    {
                        // nothing in reach: the bolt fizzles out ahead
                        if (u.hops == 0) Arc(f, u.point, u.point + Dir(f.heading) * 1.8f * s);
                        Done(u);
                        break;
                    }
                    // the spark leaves the nose (its own attack_shot strip), then the chain arcs
                    if (u.hops == 0)
                        Play(FxSource.Loop, f.id, u.point, Vector3.one * .6f * s, f.heading * Mathf.Rad2Deg - 90f, ShipFxArt.LoopTicks, true, .18f, null, 0f,
                             f.layer, 3, ShipFxArt.UltimatePart.Shot);
                    Arc(f, u.point, t.pos);
                    Play(FxSource.Burst, f.id, t.pos, Vector3.one * .8f * s, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3);
                    if (u.hitCount < u.hit.Length) u.hit[u.hitCount++] = t;
                    u.point = t.pos;
                    ShootDown(t, (t.pos - f.pos).normalized, f.id, f.layer);
                    u.hops++;
                    u.next += .06f;
                }
                break;

            case ShipAttack.Blowtorch:
                {
                    float range = l.range * .7f * s;
                    KillInCone(f, Nose(f), Dir(f.heading), range, l.width);
                    if (u.held == null || !u.held.on) Done(u);
                }
                break;

            case ShipAttack.ArcaneEye:
                if (u.t >= .9f)
                {
                    for (int k = 0; k < u.hitCount; k++)
                        if (Shootable(u.hit[k], f))
                        {
                            Play(FxSource.Burst, f.id, u.hit[k].pos, Vector3.one * .9f * s, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3,
                                 ShipFxArt.UltimatePart.Mark);
                            ShootDown(u.hit[k], (u.hit[k].pos - f.pos).normalized, f.id, f.layer);
                        }
                    Done(u);
                }
                break;

            case ShipAttack.HeatWave:
                {
                    float y = u.point.y + 9f * s * dt;
                    u.point.y = y;
                    if (u.held != null && u.held.on) u.held.sr.transform.position = new Vector3(view.center.x, y, 0f);
                    for (int i = 0; i < pool.Length; i++)
                    {
                        var t = pool[i];
                        if (!Shootable(t, f) || t.pos.y > y + .3f * s || t.pos.y < u.point.x - .2f) continue;
                        bool seen = false;
                        for (int k = 0; k < u.hitCount; k++) seen |= u.hit[k] == t;
                        if (seen) continue;
                        if (u.hitCount < u.hit.Length) u.hit[u.hitCount++] = t;
                        ShootDown(t, Vector2.up, f.id, f.layer);
                    }
                    if (y > view.yMax + .6f) { if (u.held != null) StopFx(u.held); Done(u); }
                }
                break;

            case ShipAttack.BoomerangStar:
                {
                    float k = u.t / 1.2f;
                    float th = k * 2f * Mathf.PI;
                    Vector2 at = Nose(f) + new Vector2(1.3f * s * Mathf.Sin(th), 2.2f * s * (1f - Mathf.Cos(th)));
                    if (u.held != null && u.held.on) u.held.sr.transform.position = new Vector3(at.x, at.y, 0f);
                    KillInRadius(f, at, .4f * s);
                    // the tail star: mirrored, backwards and the other way round
                    Vector2 rear = f.pos - new Vector2(1.3f * s * Mathf.Sin(th), 2.2f * s * (1f - Mathf.Cos(th)));
                    rear.y -= ReferenceHull * s * .5f;
                    if (u.disc != null && u.disc.on) u.disc.sr.transform.position = new Vector3(rear.x, rear.y, 0f);
                    KillInRadius(f, rear, .35f * s);
                    if (k >= 1f) { if (u.held != null) StopFx(u.held); if (u.disc != null) StopFx(u.disc); Done(u); }
                }
                break;

            case ShipAttack.ProximityMines:
                {
                    int live = 0;
                    for (int i = 0; i < u.hitCount; i++)
                    {
                        if (u.marks[i] == null || !u.marks[i].on) continue;
                        bool trip = false;
                        for (int k = 0; k < pool.Length && !trip; k++)
                        {
                            var t = pool[k];
                            if (!Shootable(t, f)) continue;
                            float r = .9f * s + t.radius;
                            trip = (t.pos - u.pts[i]).sqrMagnitude <= r * r;
                        }
                        if (trip)
                        {
                            Play(FxSource.Burst, f.id, u.pts[i], Vector3.one * 1.4f * s, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3);
                            KillInRadius(f, u.pts[i], 1.1f * s);
                            StopFx(u.marks[i]);
                        }
                        else live++;
                    }
                    if (live == 0 || u.t > 1.5f)
                    {
                        for (int i = 0; i < u.hitCount; i++) if (u.marks[i] != null) StopFx(u.marks[i]);
                        Done(u);
                    }
                }
                break;

            case ShipAttack.AbductHurl:
                if (u.t >= .5f)
                {
                    var grabbed = u.hit[0];
                    if (Shootable(grabbed, f))
                    {
                        Vector2 from = grabbed.pos;
                        var next = NearestUnhit(u, from, 4f * s + 1f);
                        ShootDown(grabbed, Vector2.up, f.id, f.layer);
                        if (next != null)
                            Launch(f, BoltKind.Straight, from, next.pos - from, Mathf.Max(4f, l.speed * .5f * s), .2f * s, .6f * s, null);
                    }
                    Done(u);
                }
                break;

            case ShipAttack.GaleWings:
                if (u.t < .4f)
                {
                    for (int k = 0; k < u.hitCount; k++)
                        if (Shootable(u.hit[k], f)) u.hit[k].pos += u.pts[k] * (1.4f * s / .4f * dt);
                }
                else
                {
                    // a shoved ship that ends on another one breaks both
                    for (int k = 0; k < u.hitCount; k++)
                    {
                        var a = u.hit[k];
                        if (!Shootable(a, f)) continue;
                        var b = NearestOn(f.layer, a, a.pos, (a.radius + .3f) * .8f + .3f * s);
                        if (b == null) continue;
                        Play(FxSource.Burst, f.id, (a.pos + b.pos) * .5f, Vector3.one * .8f * s, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3);
                        ShootDown(b, (b.pos - a.pos).normalized, f.id, f.layer);
                        ShootDown(a, (a.pos - b.pos).normalized, f.id, f.layer);
                    }
                    Done(u);
                }
                break;

            case ShipAttack.ThrownDisc:
                {
                    u.point += u.vel * dt;
                    if (u.point.x < view.xMin || u.point.x > view.xMax) { u.vel.x = -u.vel.x; u.point.x = Mathf.Clamp(u.point.x, view.xMin, view.xMax); u.hops++; }
                    if (u.point.y < view.yMin || u.point.y > view.yMax) { u.vel.y = -u.vel.y; u.point.y = Mathf.Clamp(u.point.y, view.yMin, view.yMax); u.hops++; }
                    if (u.held != null && u.held.on) u.held.sr.transform.position = new Vector3(u.point.x, u.point.y, 0f);
                    KillInRadius(f, u.point, l.range * s);
                    if (u.held == null || !u.held.on || u.hops >= l.maxHits) { if (u.held != null) StopFx(u.held); Done(u); }
                }
                break;

            case ShipAttack.IonLaser:
                {
                    float p = u.t / IonSweepSeconds;
                    if (p >= 1f) { Done(u); break; }
                    Vector2 nose = Nose(f);
                    Vector2 d = Rotate(Dir(f.heading), Mathf.Lerp(-60f, 60f, p) * Mathf.Deg2Rad);
                    float len = Mathf.Min(RayExit(nose, d) + .3f, 6f * s + 1f);
                    if (u.held != null && u.held.on)
                    {
                        var tr = u.held.sr.transform;
                        tr.position = new Vector3(nose.x + d.x * len * .5f, nose.y + d.y * len * .5f, 0f);
                        tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                        tr.localScale = new Vector3(len / .6f, .8f * s, 1f);
                    }
                    KillInLine(f, nose, d, len, .25f * s);
                }
                break;

            case ShipAttack.FrostNova:
                {
                    float p = u.t / NovaSweepSeconds;
                    if (p >= 1f) { Done(u); break; }
                    float r = 5f * s * p;
                    if (u.held != null && u.held.on) u.held.sr.transform.localScale = Vector3.one * Mathf.Max(.3f, r / .35f);
                    KillInRadius(f, f.pos, r);
                }
                break;

            case ShipAttack.WardenSentries:
                if (u.held == null || !u.held.on) { Done(u); break; }
                if (u.t >= u.next)
                {
                    u.next = u.t + SentryGap(l);   // each pod's in-game rate (the row's speed: shots a second)
                    ShootFromSentry(f, u.held);
                    ShootFromSentry(f, u.disc);
                }
                break;

            case ShipAttack.Nuke:
                {
                    if (u.t < NukeFlightSeconds)
                    {
                        if (u.held != null && u.held.on)
                        {
                            Vector2 from = u.point + Vector2.up * 3.2f * s;
                            u.held.sr.transform.position = new Vector3(Mathf.Lerp(from.x, u.point.x, u.t / NukeFlightSeconds),
                                                                       Mathf.Lerp(from.y, u.point.y, u.t / NukeFlightSeconds), 0f);
                        }
                        break;
                    }
                    if (u.t < NukeFlightSeconds + .3f) break;   // the fuse
                    if (u.held != null && u.held.on) StopFx(u.held);
                    Play(FxSource.Burst, f.id, u.point, Vector3.one * 1.6f * s, 0f, ShipFxArt.BurstTicks, false, 0f, null, 0f, f.layer, 3);
                    // then the red shockwave and the mushroom cloud, as in play (ShipAttackRunner's Detonate)
                    Play(FxSource.Loop, f.id, u.point, Vector3.one * (3.2f * s / NukeShockArtRadius), 0f, ShipFxArt.WholeStripTicks, false, 0f, null, 0f,
                         f.layer, 2, ShipFxArt.UltimatePart.Shockwave);
                    Play(FxSource.Loop, f.id, u.point + Vector2.up * (NukeMushroomSize * s * .5f), Vector3.one * (NukeMushroomSize * s), 0f,
                         ShipFxArt.WholeStripTicks, false, 0f, null, 0f, f.layer, 0, ShipFxArt.UltimatePart.Mushroom);
                    KillInRadius(f, u.point, 3.2f * s);
                    Done(u);
                }
                break;

            default:
                Done(u);
                break;
        }
    }

    const float NukeShockArtRadius = .39f, NukeMushroomSize = 3.6f;   // ShipAttackRunner's ShockArtRadius / MushroomSize
    const float IonSweepSeconds = 1f, NovaSweepSeconds = .9f, NukeFlightSeconds = .45f;

    // The warden's sentries stand for this share of their in-game life (ShipLoadoutTable.WardenSentryLifetime) and fire
    // at the row's rate, so a gameplay retune shows here too.
    public const float TitleSentryShare = .4f;
    public static float SentrySeconds { get { return ShipLoadoutTable.WardenSentryLifetime * TitleSentryShare; } }
    public static float SentryGap(ShipLoadout l) { return 1f / Mathf.Max(.1f, l.speed); }

    // A sentry bolt: the nearest ship in reach, shot down.
    void ShootFromSentry(Flyer f, Fx sentry)
    {
        if (sentry == null || !sentry.on) return;
        Vector2 at = sentry.sr.transform.position;
        var t = Nearest(f, at, 4.5f * f.scale, false);
        if (t == null) return;
        Arc(f, at, t.pos, ShipFxArt.UltimatePart.Shot);   // the sentry's bolt is its attack_shot strip
        ShootDown(t, (t.pos - at).normalized, f.id, f.layer);
    }

    void Arc(Flyer f, Vector2 a, Vector2 b, ShipFxArt.UltimatePart part = ShipFxArt.UltimatePart.Main)
    {
        Vector2 d = b - a;
        float len = Mathf.Max(.2f, d.magnitude);
        Play(FxSource.Loop, f.id, (a + b) * .5f, new Vector3(len, .55f * f.scale, 1f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg,
             ShipFxArt.LoopTicks, true, .22f, null, 0f, f.layer, 1, part);
    }
}
