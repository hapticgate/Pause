using UnityEngine;

// ShipAttackRunner's v3 main attacks, continued from ShipAttacksV3.cs (abduct & hurl, gale wings).

public partial class ShipAttackRunner
{
    // ------------------------------------------------------ abduct & hurl

    Vector3 HoldPoint(AttackV3 v, int slot, int slots)
    {
        float off = slots <= 1 ? 0f : (slot == 0 ? -.7f : .7f);
        return Nose + new Vector3(off, HoldAhead, 0f);
    }

    // Which bodies the beam takes on a pass: 0 an enemy, 1 a rock hazard (anything else in the lane), 2 scenery
    // (a backdrop rock or debris piece that takes a hit).
    static bool GrabClass(ClearTarget t, int pass)
    {
        if (pass == 2) return t.IsScenery;
        if (!ShipTargets.IsThreat(t)) return false;
        bool enemy = t.CompareTag("Enimey");
        return pass == 0 ? enemy : !enemy;
    }

    public const float TractorWide = .4f, TractorNarrow = .14f, ShakeAmount = .07f, ShakeRate = 70f;
    static readonly Color TractorTint = new Color(.75f, 1f, .85f, 1f);
    const string TractorCoreArt = "Vfx/Lines/UFO_tractor_core";   // the tiled beam art (AttackLink); TractorTint when it is missing

    // The UFO's boss weights (user, 2026-12-02: about 2.25 boss hearts a firing, "beam hit plus hurl"). While a boss is up the beam
    // first grabs the boss's shots and throws them back (ShipAttacksV3.Grab.cs: the volley lands the same total,
    // UfoVolleyBossWeight, capped at UfoBossHeartsPerFiring). With no shot to grab every cast
    // strikes it with the beam (UfoBeamBossWeight) and the first body hurled at it lands UfoHurlBossWeight (a thrown body hits a boss
    // harder than a beam touch); with nothing to lift, the beam alone takes both shares. After ShipAttackHits.UltimateBossDamageScale
    // that is (1 + 2) x .75 = 2.25 hearts a cast. Ordinary enemies and elites still take one hit from a hurl or the beam.
    public const float UfoBeamBossWeight = 1f, UfoHurlBossWeight = 2f;

    void StartAbduct(AttackRun run, Vector3 nose)
    {
        var l = run.loadout;
        var v = run.v3;
        int grabs = Mathf.Clamp(l.shots, 1, 2);
        ShipTargets.Collect(targets);
        ClearTarget boss = null;
        for (int i = 0; i < targets.Count && boss == null; i++)
        {
            var t = targets[i];
            if (t != null && t.isActiveAndEnabled && ShipTargets.IsBossTarget(t)) boss = t;
        }
        // a boss is up: the tractor takes its shots first, holds them and throws them back (ShipAttacksV3.Grab.cs)
        if (boss != null && StartGrab(run, v, nose, boss)) return;
        for (int g = 0; g < grabs; g++)
        {
            // Enemies first; with none in reach, a hazard rock, then any backdrop rock or debris piece. The grab
            // and the hurl are the same for all of them.
            ClearTarget best = null;
            for (int pass = 0; pass < 3 && best == null; pass++)
            {
                float bestSq = l.range * l.range;
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t == null || !t.isActiveAndEnabled || t.IsShotHitbox) continue;
                    if (!GrabClass(t, pass)) continue;
                    if (RunScore.IsHostileShot(t.gameObject) || Special(t.gameObject)) continue;
                    Vector3 p = t.transform.position;
                    if (p.y < nose.y - .5f) continue;
                    bool taken = false;
                    for (int k = 0; k < v.count; k++) taken |= v.tgt[k] == t;
                    float sq = ((Vector2)(p - nose)).sqrMagnitude;
                    if (!taken && sq < bestSq) { bestSq = sq; best = t; }
                }
            }
            if (best == null) break;
            int s = v.count++;
            v.tgt[s] = best;
            float radius = best.Radius;   // measured before the collider goes quiet
            if (best.TryGetComponent(out Collider2D c)) { c.enabled = false; v.col[s] = c; }
            v.phase[s] = 1;
            v.from[s] = v.pos[s] = best.transform.position;
            v.at[s] = 0f;
            v.n[s] = Mathf.Max(1, l.maxHits);
            v.fx[s] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, nose, new Vector3(.4f, 1f, 1f), 0f,
                ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 69).Owned(run);
            if (v.link[s] == null || !v.link[s].Alive) v.link[s] = new AttackLink(TractorTint, 70, TractorCoreArt);
            v.link[s].Hide();
        }
        if (v.count > 0)
        {
            // bodies in the beam: it also touches the boss on its way (one beam hit; the hurls follow)
            if (boss != null) BeamStrike(run, nose, boss, UfoBeamBossWeight);
            return;
        }
        // Nothing it can lift: a boss (both shares, UfoBeamBossWeight + UfoHurlBossWeight) or an elite (one hit) takes the beam instead. The BOSS is reached anywhere on screen
        // (as every homing shot reaches it, ShipTargets.CanHome), not just within the beam's range: on a tall phone the
        // ship flying low sits more than l.range under it, and the beam then did nothing to it at all. An elite still has
        // to be within range.
        ClearTarget special = null;
        float bestD = l.range * l.range;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled || !Special(t.gameObject)) continue;
            if (ShipTargets.IsBossTarget(t)) { special = t; break; }
            float sq = ((Vector2)(t.transform.position - nose)).sqrMagnitude;
            if (sq < bestD) { bestD = sq; special = t; }
        }
        if (special != null) BeamStrike(run, nose, special, ShipTargets.IsBossTarget(special) ? UfoBeamBossWeight + UfoHurlBossWeight : 1f);
        run.active = false;
    }

    // The beam reaching straight to `t` (the boss, or an elite in range): its streak, a burst, one hit of `weight`.
    void BeamStrike(AttackRun run, Vector3 nose, ClearTarget t, float weight)
    {
        Vector3 p = t.transform.position;
        Vector3 d = p - nose;
        AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, (nose + p) * .5f,
            new Vector3(.4f, Mathf.Max(.5f, d.magnitude), 1f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f,
            ShipFxArt.LoopTicks, true, .3f, null, Vector3.zero, 69);
        Burst(run, p, .9f);
        ShipAttackHits.Hit(t.gameObject, ship, weight, ref run.budget, HitKind.Ultimate);
    }

    void StepAbduct(AttackRun run, AttackV3 v, float dt)
    {
        if (v.grabbing) { StepGrab(run, v, dt); return; }
        var l = run.loadout;
        Vector3 nose = Nose;
        Rect view = ShipTargets.View(1f);
        bool any = false;
        ShipTargets.Collect(targets);
        for (int g = 0; g < v.count; g++)
        {
            if (v.phase[g] != 1 && v.phase[g] != 2) continue;
            var body = v.tgt[g];
            if (body == null || !body.isActiveAndEnabled) { EndGrab(v, g, false); continue; }
            any = true;
            v.at[g] += dt;
            if (v.phase[g] == 1)
            {
                float k = Mathf.Clamp01(v.at[g] / PullSeconds);
                float e = k * k * (3f - 2f * k);
                Vector3 hold = HoldPoint(v, g, v.count);
                // the body is lifted (arcing up and a touch past its path) and shakes in the beam's grip
                float shake = ShakeAmount * Mathf.Clamp01(k * 3f);
                v.pos[g] = Vector3.Lerp(v.from[g], hold, e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * .3f)
                         + new Vector3(Mathf.Sin(v.at[g] * ShakeRate) * shake, Mathf.Cos(v.at[g] * ShakeRate * 1.3f) * shake * .5f, 0f);
                body.transform.position = v.pos[g];
                BeamTo(run, v.fx[g], nose, v.pos[g], Mathf.Lerp(TractorWide, TractorNarrow, e));
                if (v.link[g] != null) v.link[g].Set(nose, v.pos[g], Mathf.Lerp(.07f, .03f, e), Mathf.Lerp(.35f, .95f, e));
                if (k >= 1f) Hurl(run, v, g, hold);
            }
            else
            {
                Vector3 prev = v.pos[g];
                // while a boss is up the thrown body homes on it (the boss sways; a straight throw could pass it by)
                var mark = BossMark(run, body);
                if (mark != null)
                {
                    Vector3 d = mark.transform.position - prev;
                    if (d.sqrMagnitude > 1e-6f) v.to[g] = d.normalized * v.to[g].magnitude;
                }
                Vector3 now = prev + v.to[g] * dt;   // to[] holds the velocity while hurling
                v.pos[g] = now;
                body.transform.position = now;
                bool done = !view.Contains(now) || v.at[g] > 2.5f;
                for (int i = 0; i < targets.Count && !done; i++)
                {
                    var t = targets[i];
                    if (t == null || t == body || !t.isActiveAndEnabled || run.hit.Contains(t.gameObject)) continue;
                    if (IsHeld(v, t)) continue;
                    float along;
                    if (!SegmentHits(prev, now, t.transform.position, HurlRadius + t.Radius * .7f, out along)) continue;
                    run.hit.Add(t.gameObject);
                    bool boss = Special(t.gameObject);
                    Vector3 impact = t.transform.position;
                    Burst(run, impact, .9f);
                    UltimateAudio.Hit(ship, "hurl_impact");
                    ShipAttackHits.Hit(t.gameObject, ship, ShipTargets.IsBossTarget(t) ? UfoHurlBossWeight : 1f, ref run.budget, HitKind.Ultimate);
                    if (!boss) HurlBlast(v, impact);
                    if (boss || --v.n[g] <= 0) done = true;
                }
                if (done) EndGrab(v, g, true);
            }
        }
        if (!any) { v.Release(); run.active = false; }
    }

    static bool IsHeld(AttackV3 v, ClearTarget t)
    {
        for (int i = 0; i < v.count; i++) if (v.tgt[i] == t && (v.phase[i] == 1 || v.phase[i] == 2)) return true;
        return false;
    }

    void BeamTo(AttackRun run, AttackSprite beam, Vector3 from, Vector3 to, float width = TractorWide)
    {
        if (beam == null || !beam.Active || beam.Run != run) return;
        Vector3 d = to - from;
        beam.transform.position = (from + to) * .5f;
        beam.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        beam.transform.localScale = new Vector3(width, Mathf.Max(.3f, d.magnitude), 1f);
    }

    // The boss on screen (the thrown body's mark while it is up), or null: none, or this firing has already hit it
    // (one hit per target per firing, run.hit). `body`: the thrown body, never its own mark.
    ClearTarget BossMark(AttackRun run, ClearTarget body)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t != null && t != body && t.isActiveAndEnabled && ShipTargets.IsBossTarget(t) && !run.hit.Contains(t.gameObject)) return t;
        }
        return null;
    }

    // The grabbed body is thrown at the boss while one is up (the homing shots' rule: ShipTargets.CanHome), else at
    // the densest knot of the other targets (straight up if there are none).
    void Hurl(AttackRun run, AttackV3 v, int g, Vector3 from)
    {
        var l = run.loadout;
        var body = v.tgt[g];
        ClearTarget boss = BossMark(run, body), best = boss;
        int bestN = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < targets.Count && boss == null; i++)
        {
            var t = targets[i];
            if (t == null || t == body || !t.isActiveAndEnabled || IsHeld(v, t)) continue;
            Vector3 p = t.transform.position;
            if (p.y < from.y - .5f) continue;
            int near = 0;
            for (int k = 0; k < targets.Count; k++)
            {
                var o = targets[k];
                if (o == null || o == body || !o.isActiveAndEnabled) continue;
                Vector2 d = o.transform.position - p;
                if (d.sqrMagnitude <= GroupRadius * GroupRadius) near++;
            }
            float dist = ((Vector2)(p - from)).sqrMagnitude;
            if (near > bestN || (near == bestN && dist < bestD)) { bestN = near; best = t; bestD = dist; }
        }
        Vector3 dir = best != null ? (best.transform.position - from).normalized : Vector3.up;
        v.phase[g] = 2;
        v.at[g] = 0f;
        v.to[g] = dir * Mathf.Max(5f, l.speed);
        if (v.fx[g] != null && v.fx[g].Active && v.fx[g].Run == run) v.fx[g].Stop();
        v.fx[g] = null;
        if (v.link[g] != null) v.link[g].Hide();
    }

    // A thrown body is done: it dies (paid like any kill). A body whose run was cut short is just let go.
    void EndGrab(AttackV3 v, int g, bool kill)
    {
        var body = v.tgt[g];
        if (v.fx[g] != null && v.fx[g].Active && v.fx[g].Run == v.owner) v.fx[g].Stop();
        v.fx[g] = null;
        if (v.link[g] != null) v.link[g].Hide();
        if (v.col[g] != null) v.col[g].enabled = true;
        v.col[g] = null;
        v.phase[g] = 3;
        v.tgt[g] = null;
        if (kill && body != null)
        {
            Burst(v.owner, body.transform.position, .9f);
            float spare = 1f;
            ShipAttackHits.Hit(body.gameObject, ship, 1f, ref spare, HitKind.Ultimate);
        }
    }

    // UFO signature (ShipSignaturesG3): from the mild level the hurled body goes off at every enemy it strikes,
    // killing the ordinary enemies around the impact. Bosses and elites are skipped (no extra hit), so the total on them is unchanged.
    readonly System.Collections.Generic.List<ClearTarget> blastBuffer = new System.Collections.Generic.List<ClearTarget>(32);

    void HurlBlast(AttackV3 v, Vector3 at)
    {
        float radius = ShipSignaturesG3.UfoBlastRadius(v.owner.loadout.weaponLevel);
        if (radius <= 0f) return;
        Burst(v.owner, at, radius * 1.8f);
        ShipTargets.Collect(blastBuffer);   // its own list: the caller is walking `targets`
        for (int i = 0; i < blastBuffer.Count; i++)
        {
            var t = blastBuffer[i];
            if (t == null || !t.isActiveAndEnabled || t.Scenery || !ShipTargets.IsThreat(t) || IsHeld(v, t)) continue;
            var go = t.gameObject;
            if (Special(go) || RunScore.IsHostileShot(go)) continue;
            Vector2 d = t.transform.position - at;
            float reach = radius + t.Radius * .5f;
            if (d.sqrMagnitude > reach * reach) continue;
            float spare = 1f;
            ShipAttackHits.Hit(go, ship, 1f, ref spare, HitKind.Ultimate);
        }
    }

    // Held bodies are placed after every other mover has had its turn this frame.
    void LateUpdate()
    {
        for (int i = 0; i < runs.Length; i++)
        {
            var r = runs[i];
            if (r == null || !r.active || r.v3 == null || r.loadout.attack != ShipAttack.AbductHurl) continue;
            var v = r.v3;
            for (int g = 0; g < v.count; g++)
                if ((v.phase[g] == 1 || v.phase[g] == 2) && v.tgt[g] != null) v.tgt[g].transform.position = v.pos[g];
        }
    }

    // ------------------------------------------------------- gale wings

    // The drawing of the gust front (visual only: the hits use InGust's cone): GustPieces feathered gust pieces
    // (attack_gust, one world unit across at scale 1, the piece's leading edge GustPieceEdge above its middle)
    // laid along the arc the front has reached, half each side of the nose's up, so the drawn front is the hit cone's
    // edge. Each piece is turned out along the arc and tilted GustPieceTilt further outward (the wind spilling off up
    // and out, the way bodies are knocked); the left half is the right one mirrored. The pieces grow with the front
    // (GustPieceSpan of its radius) but never below GustPieceMin, so the launch reads as a wing beat at the nose.
    public const int GustPieces = 8;
    public const float GustPieceSpan = .5f, GustPieceMin = .7f, GustPieceEdge = .2f, GustPieceTilt = 14f, GustFrontMin = .35f;

    public static void GustPiece(int j, ShipLoadout l, Vector3 origin, float front, out Vector3 at, out Vector3 scale, out float deg)
    {
        int half = GustPieces / 2;
        float side = j < half ? 1f : -1f;
        float theta = side * l.width * ((j % half) + .5f) / half;
        float r = Mathf.Max(front, GustFrontMin);
        float s = Mathf.Max(GustPieceMin, r * GustPieceSpan);
        float reach = r - GustPieceEdge * s;
        at = origin + new Vector3(Mathf.Sin(theta * Mathf.Deg2Rad), Mathf.Cos(theta * Mathf.Deg2Rad), 0f) * reach;
        scale = new Vector3(s * side, s, 1f);
        deg = -theta - side * GustPieceTilt;
    }

    // Gale Wings' extras are drawings only: the gust pieces' feather break-up, the deflect whirl and the turned shot.
    public const float DeflectWhirlScale = .7f;

    // The displacement a body at `p` gets from a gust blown from `origin` (before any lane / screen limit).
    public static Vector2 GaleKnock(Vector2 origin, Vector2 p, float mass)
    {
        Vector2 away = p - origin;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up;
        Vector2 dir = new Vector2(away.x * .9f, Mathf.Max(away.y, 0f) + .7f).normalized;
        return dir * (KnockDistance * mass);
    }

    // The velocity of a hostile shot at `p` that a gust blown from `origin` turns: straight at the boss when
    // there is one (`boss`), otherwise away from the ship, up and outward like a body's knock.
    public static Vector2 GaleReturn(Vector2 origin, Vector2 p, bool hasBoss, Vector2 boss)
    {
        Vector2 dir;
        if (hasBoss && (boss - p).sqrMagnitude > 1e-4f) dir = (boss - p).normalized;
        else dir = GaleKnock(origin, p, 1f).normalized;
        return dir * ReturnSpeed;
    }

    // Is a shot of radius `r` at `p` inside a gust whose front is at distance `front` (range `range`, half angle `width`)?
    // The same cone the bodies are tested with.
    public static bool InGust(Vector2 origin, Vector2 p, float r, float range, float front, float width)
    {
        Vector2 d = p - origin;
        float dist = d.magnitude;
        if (dist > range + r || dist - r * .5f > front) return false;
        if (dist > r && Vector2.Angle(Vector2.up, d) > width + Mathf.Asin(Mathf.Clamp01(r / dist)) * Mathf.Rad2Deg) return false;
        return true;
    }

    // The gust turns every hostile shot inside it (once each): the shot is taken out of play without a hit on
    // the ship and becomes the player's own return shot, drawn and flown by this run. Because the original is gone,
    // it can never hurt the ship afterwards.
    void TurnShots(AttackRun run, AttackV3 v, Vector2 origin, float front, bool hasBoss, Vector2 boss)
    {
        var l = run.loadout;
        var shots = HostileShots.All;
        for (int i = 0; i < shots.Count && v.rCount < AttackV3.ReturnMax; i++)
        {
            var s = shots[i];
            if (s == null || (Object)s == null || !s.ShotShovable || s.ShotMass == HostileShots.Fixed) continue;
            Vector2 p = s.ShotPosition;
            if (!InGust(origin, p, s.ShotRadius, l.range, front, l.width)) continue;
            Vector2 vel = GaleReturn(origin, p, hasBoss, boss);
            DeflectShot(run, v, p, vel);
            // Dove signature (top level): every turned shot comes back as a pair, fanned either side
            if (ShipSignaturesG3.DoveTwins(l.weaponLevel) && v.rCount < AttackV3.ReturnMax)
                AddReturn(run, v, p, (Vector2)(Quaternion.Euler(0f, 0f, ((i & 1) == 0 ? 1f : -1f) * ShipSignaturesG3.DoveTwinSpread) * (Vector3)vel));
            s.ShotPop(p);
            UltimateAudio.Hit(ship, "deflect");   // the gust catches it and turns it back
        }
    }

    // GALE WINGS STARTS (the one place the gust goes out; its launch cue belongs here): the gust front's
    // GustPieces feathered gust pieces (attack_gust) laid along it, mirrored on the left.
    void StartGale(AttackRun run, AttackV3 v, Vector3 nose)
    {
        var l = run.loadout;
        run.bossCap = ReturnBossHeartsPerGust;   // the returns' boss total per gust (StepReturns passes the run)
        if (Application.isPlaying) ShieldShockwave.Prewarm();   // the clock that drives EnemyShove
        for (int j = 0; j < GustPieces; j++)
        {
            Vector3 at, scale; float deg;
            GustPiece(j, l, nose, 0f, out at, out scale, out deg);
            v.fx[j] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, at, scale, deg,
                ShipFxArt.LoopTicks, true, GustSeconds, null, Vector3.zero, 69).Owned(run).Strip("gust");
        }
    }

    // A HOSTILE SHOT IS DEFLECTED (the one place the gust turns a shot, once per shot caught; its deflect cue belongs
    // here): a whirl of wind where it turned (attack_shot's burst), then the shot flies home (AddReturn).
    void DeflectShot(AttackRun run, AttackV3 v, Vector2 p, Vector2 vel)
    {
        AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, p, Vector3.one * DeflectWhirlScale, 0f,
            OneShot, false, 0f, null, Vector3.zero, 72).Strip("shot");
        AddReturn(run, v, p, vel);
    }

    // One returned shot: position, velocity and drawing (bigger with the Dove's weapon level).
    void AddReturn(AttackRun run, AttackV3 v, Vector2 p, Vector2 vel)
    {
        int k = v.rCount++;
        v.rPos[k] = p;
        v.rVel[k] = vel;
        v.rAge[k] = 0f;
        // the turned shot (attack_shot's loop, drawn nose up with its wind trail below) faces the way it flies
        v.rFx[k] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, p,
            Vector3.one * ShipSignaturesG3.DoveReturnScale(run.loadout.weaponLevel), ReturnAngle(vel),
            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 71).Owned(run).Strip("shot");
    }

    // The drawing's turn for a shot flying `vel` (the art points up).
    public static float ReturnAngle(Vector2 vel)
    {
        return vel.sqrMagnitude > 1e-6f ? Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg - 90f : 0f;
    }

    // The returned shots fly; the first target one meets takes the crash and the shot pops. Anything hostile in
    // the way is broken (the boss's and enemies' shots crash into each other). The boss goes through
    // ShipAttackHits like every player attack, with this firing's boss cap (ReturnBossHeartsPerGust): once the gust's
    // returns have taken that much, a return still crashes and bursts on the boss but deals nothing.
    void StepReturns(AttackRun run, AttackV3 v, float dt, ref int kills)
    {
        Rect view = ShipTargets.View(.5f);
        for (int j = v.rCount - 1; j >= 0; j--)
        {
            Vector2 prev = v.rPos[j], now = prev + v.rVel[j] * dt;
            v.rPos[j] = now;
            v.rAge[j] += dt;
            var fx = v.rFx[j];
            if (fx != null && fx.Active && fx.Run == run) fx.transform.position = now;
            HostileShots.ShootDownAlong(prev, now, ReturnRadius);
            bool crashed = false;
            for (int i = 0; i < targets.Count && !crashed; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || t.Scenery || RunScore.IsHostileShot(t.gameObject)) continue;
                float along;
                if (!SegmentHits(prev, now, t.transform.position, ReturnRadius + t.Radius * .7f, out along)) continue;
                crashed = true;
                Burst(run, t.transform.position, .8f);
                bool boss = t.TryGetComponent(out BossTarget _) || t.TryGetComponent(out BossActor _);
                if (ShipAttackHits.Hit(t.gameObject, ship, boss ? ReturnBossWeight : ShipSignaturesG3.DoveReturnWeight(run.loadout.weaponLevel), ref run.budget, HitKind.Ultimate, run)) kills++;
            }
            bool gone = crashed || v.rAge[j] >= ReturnSeconds || (view.width < 100f && !view.Contains(now));
            if (!gone) continue;
            if (fx != null && fx.Active && fx.Run == run) fx.Stop();
            int last = --v.rCount;
            v.rPos[j] = v.rPos[last]; v.rVel[j] = v.rVel[last]; v.rAge[j] = v.rAge[last]; v.rFx[j] = v.rFx[last];
            v.rFx[last] = null;
        }
    }

    void StepGale(AttackRun run, AttackV3 v, float dt)
    {
        var l = run.loadout;
        Vector3 origin = Nose;
        float k = Mathf.Clamp01(run.t / GustSeconds);
        float front = l.range * k;
        for (int j = 0; j < GustPieces; j++)
        {
            var piece = v.fx[j];
            if (piece == null) continue;
            Vector3 at, scale; float deg;
            GustPiece(j, l, origin, front, out at, out scale, out deg);
            if (piece.Active && piece.Run == run)
            {
                piece.transform.position = at;
                piece.transform.localScale = scale;
                piece.transform.rotation = Quaternion.Euler(0f, 0f, deg);
            }
            // the gust is spent: every other piece breaks into drifting feathers (attack_gust's burst) where it stood
            // (v.n marks the ones that did; the gust's own drawings time out on their own GustSeconds)
            if (run.t + dt >= GustSeconds && (j & 1) == 0 && v.n[j] == 0)
            {
                v.n[j] = 1;
                AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, at, scale, deg,
                    OneShot, false, 0f, null, Vector3.zero, 69).Strip("gust");
            }
        }
        float top = CameraFit.ViewTop, bottom = CameraFit.ViewBottom;
        int kills = 0;
        ShipTargets.Collect(targets);
        bool gusting = k < 1f || run.t < GustSeconds + .05f;
        if (gusting)
        {
            // hostile shots are turned, not shoved: they head for the boss (if any) and crash into what they meet
            bool hasBoss = false;
            Vector2 bossAt = Vector2.zero;
            for (int i = 0; i < targets.Count && !hasBoss; i++)
            {
                var bt = targets[i];
                if (bt == null || !bt.isActiveAndEnabled) continue;
                if (bt.TryGetComponent(out BossTarget _) || bt.TryGetComponent(out BossActor _)) { hasBoss = true; bossAt = bt.transform.position; }
            }
            TurnShots(run, v, origin, front, hasBoss, bossAt);
            // the low pass's ground-cannon shells climbing through the gust burst in the air, harmless (every level)
            if (GroundCannons.GustSweep(origin, l.range, front, l.width) > 0) UltimateAudio.Hit(ship, "deflect");
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || t.Scenery || run.hit.Contains(t.gameObject)) continue;
                var go = t.gameObject;
                if (go.TryGetComponent(out BossTarget _) || go.TryGetComponent(out BossActor _) || RunScore.IsHostileShot(go)) continue;
                Vector2 p = t.transform.position, d = p - (Vector2)origin;
                float dist = d.magnitude;
                if (dist > l.range + t.Radius || dist - t.Radius * .5f > front) continue;
                if (dist > t.Radius && Vector2.Angle(Vector2.up, d) > l.width + Mathf.Asin(Mathf.Clamp01(t.Radius / dist)) * Mathf.Rad2Deg) continue;
                run.hit.Add(go);
                Shove(run, v, t, origin, top, bottom, ref kills);
            }
        }
        // shoved bodies: into each other, or into the screen top, they take a hit
        for (int j = 0; j < v.count; j++)
        {
            if (v.phase[j] != 1 && v.phase[j] != 2) continue;
            var a = v.tgt[j];
            if (a == null || !a.isActiveAndEnabled) { v.phase[j] = 3; continue; }
            Vector2 pa = a.transform.position;
            bool hitSomething = false;
            for (int i = 0; i < targets.Count && !hitSomething; i++)
            {
                var b = targets[i];
                if (b == null || b == a || !b.isActiveAndEnabled || b.Scenery || Special(b.gameObject) || RunScore.IsHostileShot(b.gameObject)) continue;
                Vector2 d = (Vector2)b.transform.position - pa;
                float r = (a.Radius + b.Radius) * .8f;
                if (d.sqrMagnitude > r * r) continue;
                hitSomething = true;
                Burst(run, (pa + (Vector2)b.transform.position) * .5f, .8f);
                if (ShipAttackHits.Hit(b.gameObject, ship, .5f, ref run.budget, HitKind.Ultimate)) kills++;
                if (ShipAttackHits.Hit(a.gameObject, ship, .5f, ref run.budget, HitKind.Ultimate)) kills++;
            }
            if (hitSomething) { v.phase[j] = 3; continue; }
            if (run.t >= v.at[j])
            {
                if (v.phase[j] == 2)
                {
                    Burst(run, new Vector3(pa.x, Mathf.Min(top, pa.y + a.Radius), 0f), .8f);
                    if (ShipAttackHits.Hit(a.gameObject, ship, .5f, ref run.budget, HitKind.Ultimate)) kills++;
                }
                v.phase[j] = 3;
            }
        }
        if (v.rCount > 0) StepReturns(run, v, dt, ref kills);
        if (run.t < GustSeconds + .05f || v.rCount > 0) return;
        for (int j = 0; j < v.count; j++) if (v.phase[j] == 1 || v.phase[j] == 2) return;
        v.Release();
        run.active = false;
    }

    // One body takes the gust. A small rock is simply broken; anything else is displaced (EnemyShove, the same
    // mechanism as the shield's shockwave: a displacement fed into its position over KnockSeconds, so its mover,
    // brain and steering carry on from the new place).
    void Shove(AttackRun run, AttackV3 v, ClearTarget t, Vector3 origin, float top, float bottom, ref int kills)
    {
        var go = t.gameObject;
        bool rock = go.CompareTag("Astr");
        if (rock && EnemyIdentity.ScaleOf(go) <= .8f)
        {
            Burst(run, t.transform.position, .7f);
            if (ShipAttackHits.Hit(go, ship, .5f, ref run.budget, HitKind.Ultimate)) kills++;
            return;
        }
        EnemyBrain brain;
        if (!go.TryGetComponent(out brain) || !brain.enabled || brain.Behaviour == null) brain = null;
        bool pilot = brain != null && brain.IsPilot;
        if (pilot && brain.Stage != EnemyBrain.PilotStage.Entering && brain.Stage != EnemyBrain.PilotStage.Engaging &&
            brain.Stage != EnemyBrain.PilotStage.Exiting) return;
        Vector2 p = t.transform.position;
        SpawnFootprint print;
        bool hasPrint = go.TryGetComponent(out print) && print.isActiveAndEnabled;
        Vector2 h = hasPrint ? print.half : new Vector2(t.Radius, t.Radius);
        float mass = rock ? HazardSize.ShoveScale(EnemyIdentity.ScaleOf(go)) : 1f;
        Vector2 move = GaleKnock(origin, p, mass);

        if (go.TryGetComponent(out EliteShip elite))
        {
            if (elite.InPlay) elite.Velocity += move / KnockSeconds * ShieldShockwave.EliteResist;   // its own steering eases it back
            return;
        }
        RailMineMount mount;
        bool topHit = false;
        if (go.TryGetComponent(out mount) && mount.rail != null)
        {
            float along = Mathf.Clamp(mount.Shove + move.y, -ShieldShockwave.MineMaxSlide, ShieldShockwave.MineMaxSlide) - mount.Shove;
            move = new Vector2(0f, along);
        }
        else
        {
            mount = null;
            float lane = SpawnLane.LaneHalf - h.x;
            float offset = brain != null && !pilot ? p.x - brain.Base.x : 0f;
            float baseX = p.x - offset;
            if (Mathf.Abs(baseX) <= lane) move.x = Mathf.Clamp(baseX + move.x, -lane, lane) - baseX;
            else if (Mathf.Abs(baseX + move.x) > Mathf.Abs(baseX)) move.x = 0f;
            // up: no further than the screen top; reaching it counts as a collision with it
            float room = top - h.y - p.y;
            if (move.y > room) { move.y = Mathf.Max(0f, room); topHit = true; }
        }
        if (move.sqrMagnitude < 1e-6f && !topHit) return;
        if (EnemyShove.Add(t.transform, mount, move, h.x, KnockSeconds, pilot) && v.count < AttackV3.Max)
        {
            int s = v.count++;
            v.tgt[s] = t;
            v.at[s] = run.t + KnockSeconds;
            v.phase[s] = topHit && mount == null ? 2 : 1;
        }
    }
}
