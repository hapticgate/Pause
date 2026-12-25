using System.Collections.Generic;
using UnityEngine;

// EliteShip, continued from EliteShip.cs (evasion, the player's reach, the fighting zone, collisions).

public partial class EliteShip
{
    // ---- evasion -----------------------------------------------------------

    // The brain's wish, made safe: every ReactionSeconds it reads the board
    // (EliteEvasion.Plan) and from then on flies to the spot it chose --
    // the wish itself whenever the way there is clear.
    Vector2 Navigate(Vector2 goal, float speedScale, float dt)
    {
        // (a roamer flies where its brain says, off the view too; the reflex in Steer still turns it off what is about to hit it)
        if (Roaming) { evading = false; hitIn = -1f; claim = goal; return goal; }
        goal = ClampGoal(goal);
        if (!EliteEvasion.Enabled || Brain.Steadfast) { evading = false; hitIn = -1f; claim = goal; return goal; }
        planIn -= dt;
        if (planIn <= 0f)
        {
            planIn = EliteEvasion.ReactionFor(Def);
            bool was = evading;
            evadeTo = EliteEvasion.Plan(this, goal, speedScale, evadeTo, was, out evading, out hitIn);
            if (evading && !was) Evasions++;
        }
        claim = evading ? evadeTo : goal;
        return claim;
    }

    // Nothing it can steer to gets it clear in time (the skirmisher blinks).
    bool Cornered => evading && hitIn >= 0f && hitIn < EliteEvasion.BlinkClearSeconds;

    // May it start (or, `release`, go through with) its attack now? Not a
    // dash down a blocked line -- up to the pilot and a little past, so what
    // is BEHIND the pilot still catches it -- and not a shot through a
    // friendly elite.
    bool MayCommit(bool release)
    {
        if (!EliteEvasion.Enabled || forcedAttack) return true;
        if (Attack.DrivesMovement && !Attack.CommitsBlind)
        {
            Vector2 d;
            float reach;
            Attack.DashLine(seen, release, out d, out reach);
            float seconds = Mathf.Min(Def.actionSeconds * .8f, reach / Mathf.Max(.1f, Def.dashSpeed));
            float wait = release ? 0f : Attack.TellSeconds;
            // not into a rail: the whole run, brake included
            Vector2 end = (Vector2)transform.position + d * (Def.dashSpeed * Def.actionSeconds * .9f);
            if (Mathf.Abs(end.x) + Def.hullRadius * .7f > EliteSystem.RailEdge - .05f) return false;
            if (EliteEvasion.Dash(this, wait, d * Def.dashSpeed, seconds, Attack.Ploughs || Def.armored).Hit) return false;
        }
        // a blink attack: only with somewhere safe to land
        if (Attack.Blinks) { BlinkSpot(); if (!BlinkSpotSafe) return false; }
        return !Attack.FriendlyInLine(seen);
    }

    // A wind-up given up: back to following, a short wait, nothing fired.
    void BreakOff()
    {
        BreakOffs++;
        Attack.Cancel();
        Script.Revert();
        State = EliteState.Follow;
        stateTime = 0f;
        attackPhase = 0;
        sight.enabled = false;
        cooldown = EliteEvasion.BreakOffCooldown;
    }

    // A wind-up that holds its ground (a lance, the siege cannon, the ram,
    // the mortar): it stays planted while that is safe, jinks a little out
    // of the way of something coming if a small move is enough, and gives
    // the attack up if it is not.
    // A big hull needs a longer jink to clear what comes down its lane (the size tier: docs/ship-scale-and-lockon-analysis.md).
    float JinkReachFor { get { return EliteEvasion.JinkReach * Mathf.Max(1f, Def.hullRadius / .4f); } }

    void HoldTell(float dt)
    {
        if (!EliteEvasion.Enabled || forcedAttack) { Brake(dt); return; }
        Vector2 nav = Navigate(tellAnchor, .5f, dt);
        if (!evading) { Brake(dt); return; }
        if (hitIn >= 0f || (evadeTo - tellAnchor).sqrMagnitude > JinkReachFor * JinkReachFor) { BreakOff(); return; }
        Steer(nav, 1f, dt);
    }

    // The brain's speed scale x the phase's.
    float BrainSpeed => Brain.SpeedScale * Script.SpeedScale;

    // Stuns it for `seconds` (a longer stun is kept). An attack in its tell or action is broken off the way a jink breaks it off,
    // so the script is back at a clean Follow when it wakes. False when it is not in the fight (parked, lifting off, hiding,
    // joining or leaving: those play out as authored).
    public bool Stun(float seconds)
    {
        if (seconds <= 0f || (State != EliteState.Follow && State != EliteState.Attack)) return false;
        if (State == EliteState.Attack) BreakOff();
        stunLeft = Mathf.Max(stunLeft, seconds);
        return true;
    }

    void StepStunned(float dt)
    {
        stunLeft = Mathf.Max(0f, stunLeft - dt);
        velocity = Vector2.zero;
        thrust = Mathf.Lerp(thrust, .25f, 1f - Mathf.Exp(-6f * dt));
        Collide();
    }

    void StepPlay(float dt)
    {
        PlaySeconds += dt;
        if (escapeLeft > 0f) escapeLeft -= dt;
        Perceive(dt);
        // the engagement runs out: it is still here, so it goes home (once it is between attacks)
        if (State != EliteState.Retreat && !RushHeld) engageLeft -= dt;   // (the gravity run: a held elite never times out)
        StepExitWarning();
        if (engageLeft <= 0f && State == EliteState.Follow && !RushHeld) BeginRetreat();

        Vector2 pos = transform.position;
        bool driven = false;
        if (State == EliteState.Join)
        {
            // THE ENTRANCE: a signature path from the lift-off's end to the brain's first spot, then the sparks that sign it.
            Vector2 goal = ClampGoal(GoalFor(Brain.Goal(follow, dt)));
            if (!entryInit) { entryInit = true; entrySide = entryFrom.x >= goal.x ? 1f : -1f; }
            float k = stateTime / Script.EntranceSeconds;
            Vector2 path = EliteEntrance.Path(Script.EntranceKind, entryFrom, goal, k, entrySide, Script.EntranceAmp);
            float railX = EliteSystem.RailEdge - Def.hullRadius * .7f - .05f;
            path.x = Mathf.Clamp(path.x, -railX, railX);
            path.y = Mathf.Min(path.y, EliteSystem.ViewTop - Def.hullRadius);
            velocity = (path - pos) / dt;
            claim = goal;
            if (k >= 1f)
            {
                State = EliteState.Follow;
                stateTime = 0f;
                velocity = Vector2.ClampMagnitude(velocity, Def.speed);
                EliteSystem.Fx.Sparks(path, Def.ShotColor, EliteEntrance.Sparks(Script.EntranceKind));
            }
        }
        else if (State == EliteState.Follow)
        {
            StepReachRise(dt);
            Vector2 goal = GoalFor(Brain.Goal(follow, dt));
            Steer(Navigate(goal, BrainSpeed, dt), BrainSpeed, dt);
            if (Brain.DodgesByBlink && blinkCooldown <= 0f && (ThreatSeverity() > .55f || Cornered))
            {
                Vector2 spot = BlinkSpot();
                if (BlinkSpotSafe) Blink(spot, false);   // (never out of one thing into another)
            }
            cooldown -= dt;
            if (cooldown <= 0f && escapeLeft <= 0f && !exitWarn && Script.IsBeat)
            {
                // (a movement beat of the script: no attack, on to the next step)
                Script.Advance();
                cooldown = Script.WaitSeconds();
            }
            else if (cooldown <= 0f && escapeLeft <= 0f && !exitWarn && havePlayer && !GravityRun.Pulling && (Roaming || InZone) && Brain.WantsAttack(seen)
                     && (!Dogfight || EliteDogfight.MayAttack(this)))   // (down low: never while a cannon volley is in the air, one elite at a time)
            {
                if (MayCommit(false)) BeginAttack();
                else { cooldown = EliteEvasion.HoldFireSeconds; HeldFire++; }
            }
        }
        else if (State == EliteState.Retreat)
        {
            StepRetreat(dt);
            if (State == EliteState.Dead || EscapeBoosting) return;   // (the boost flies its own path: EliteShip.Exit.cs)
        }
        else if (State == EliteState.Attack)
        {
            attackClock += dt;
            if (attackPhase == 0)
            {
                if (!aimLocked)
                {
                    aimSeen = seen;
                    if (attackClock >= Attack.TellSeconds * Def.aimCommit) aimLocked = true;   // the commit: from here the aim is where the pilot WAS
                }
                Attack.StepTell(dt);
                if (Attack.HoldsDuringTell) HoldTell(dt);
                else Steer(Navigate(GoalFor(Brain.Goal(follow, dt)), BrainSpeed * Brain.TellScale, dt), BrainSpeed * Brain.TellScale, dt);
                if (State == EliteState.Attack && attackClock >= Attack.TellSeconds)
                {
                    if (!MayCommit(true)) BreakOff();
                    else { attackPhase = 1; attackClock = 0f; evading = false; if (!aimLocked) { aimSeen = seen; aimLocked = true; } Attack.BeginAction(); }
                }
            }
            else
            {
                bool done = Attack.StepAction(dt);
                driven = Attack.DrivesMovement;
                if (!driven)
                {
                    if (Attack.HoldsDuringAction) Brake(dt);
                    else Steer(Navigate(GoalFor(Brain.Goal(follow, dt)), BrainSpeed, dt), BrainSpeed, dt);
                }
                else claim = transform.position;
                if (done) EndAttack();
            }
        }

        Vector2 next = (Vector2)transform.position + velocity * dt;
        transform.position = new Vector3(next.x, next.y, 0f);
        Face(dt);
        if (Roaming) StepOffstage(); else KeepInView(dt);
        if (!Roaming && offstage && State != EliteState.Hide) { offstage = false; SyncReach(); Physics2D.SyncTransforms(); }   // (a roamer held by the gravity run: back on the board)
        Collide();
        if (State != EliteState.Dead && State != EliteState.Retreat) Attack.Passive(dt);
        if (State != EliteState.Retreat) thrust = Mathf.Lerp(thrust, Mathf.Clamp01(velocity.magnitude / Mathf.Max(.1f, Def.speed)) * .8f + .25f, 1f - Mathf.Exp(-6f * dt));
    }

    void BeginAttack()
    {
        State = EliteState.Attack;
        attackPhase = 0;
        attackClock = 0f;
        Attacks++;
        tellAnchor = transform.position;
        aimSeen = seen;
        aimLocked = false;
        Script.BeginAttack();    // (the step's variant goes on the def's numbers before the attack reads them)
        Attack.BeginTell(seen);
    }

    void EndAttack()
    {
        Attack.End();
        State = EliteState.Follow;
        stateTime = 0f;
        attackPhase = 0;
        forcedAttack = false;
        sight.enabled = false;
        Script.Revert();
        if (ApplyPhase()) cooldown = Mathf.Max(Script.WaitSeconds(), EliteTuning.Gap(EliteScriptRunner.PhaseBreath));
        else
        {
            Script.Advance();
            cooldown = Script.WaitSeconds();
        }
    }

    // ---- THE GRAVITY RUN (GravityRun): down low a dogfight elite is ALWAYS ENGAGEABLE ------------------------------------
    // It holds the board (no break-off, no last-heart hide, no timed retreat, no roaming off the view), never above
    // GravityRunTuning.ReachTop of the view, and the guns hit it harder, through its shields.
    public bool RushHeld => Dogfight && !Leaving && GravityRun.ElitesHeld;
    bool Roaming => Brain.Roams && !RushHeld;
    public static float RushReachTop => Mathf.Lerp(EliteSystem.ViewBottom, EliteSystem.ViewTop, GravityRunTuning.ReachTop);

    // ---- the player's reach (HostileReach) --------------------------------------

    // While it is not about to attack it holds no higher than the cap: the
    // reach ceiling (a pause jump lands on it, a shielded ship flies into
    // it), or the standoff above where it thinks the pilot is when that is
    // higher. Only when the pilot is so close under the cap that its brain
    // could not attack from there (MinAttackAbove) does it climb -- just to
    // its brain's own attack height plus EliteRiseMargin, RiseLead before
    // it is ready, at most RiseMaxSeconds if the attack never starts -- and
    // drop back after the attack.
    bool reachRise;
    float reachRisen;
    public bool ReachRising => reachRise;

    // The highest it holds now.
    public float ReachCap
    {
        get
        {
            if (!HostileReach.Enabled || !havePlayer) return float.PositiveInfinity;
            float cap = HostileReach.Cap(seen.y, Def.hullRadius, Def.hullRadius);
            if (reachRise) cap = Mathf.Max(cap, seen.y + Brain.MinAttackAbove + HostileReach.EliteRiseMargin);
            return cap;
        }
    }

    public float ReachY(float y) => Mathf.Min(y, ReachCap);
    public Vector2 ReachGoal(Vector2 g) { g.y = ReachY(g.y); return g; }
    // A brain's goal as flown: held inside the player's reach, except a roamer's (its path leaves the view).
    Vector2 GoalFor(Vector2 g) => Roaming ? g : ReachGoal(g);

    void StepReachRise(float dt)
    {
        bool wants = false;
        if (HostileReach.Enabled && havePlayer && Brain.MinAttackAbove > 0f)
        {
            float cap = HostileReach.Cap(seen.y, Def.hullRadius, Def.hullRadius);
            wants = cap - seen.y < Brain.MinAttackAbove + .05f &&
                    cooldown <= HostileReach.RiseLead && escapeLeft <= HostileReach.RiseLead;
        }
        if (wants && reachRisen < HostileReach.RiseMaxSeconds)
        {
            reachRise = true;
            reachRisen += dt;
            return;
        }
        if (reachRise && reachRisen >= HostileReach.RiseMaxSeconds) cooldown = Mathf.Max(cooldown, EliteTuning.Gap(Def.attackGap * .5f));
        reachRise = false;
        reachRisen = 0f;
    }

    // Where it thinks the pilot is. It follows every ordinary move, but a
    // pause-teleport (a jump of TeleportFx.MinimumJump or more in one step)
    // loses it: it keeps flying towards the old spot and only finds the
    // ship again at `perception` u/s.
    void Perceive(float dt)
    {
        var p = EliteSystem.Player;
        if (p == null) { havePlayer = false; return; }
        Vector2 actual = ShipDecoy.Active ? (Vector2)ShipDecoy.Position : (Vector2)p.position;
        if (!havePlayer) { seen = lastPlayer = follow = actual; havePlayer = true; lost = false; return; }
        Vector2 jump = actual - lastPlayer;
        lastPlayer = actual;
        if (!lost && jump.magnitude >= TeleportFx.MinimumJump) lost = true;
        if (lost)
        {
            seen = Vector2.MoveTowards(seen, actual, Def.perception * dt);
            if ((seen - actual).sqrMagnitude < .04f) lost = false;
        }
        else seen = actual;
        follow += (seen - follow) * (1f - Mathf.Exp(-dt / Mathf.Clamp(Def.followLag, .02f, 5f)));
    }

    // Arrive at `goal`, dodging, within accel and turn limits.
    public void Steer(Vector2 goal, float speedScale, float dt)
    {
        if (!Roaming) goal = ClampGoal(goal);
        // dodging: a little faster and sharper than its cruise, within limits
        bool hot = evading && EliteEvasion.Enabled;
        Vector2 pos = transform.position;
        Vector2 d = goal - pos;
        float max = Def.speed * Mathf.Max(.1f, speedScale);
        float accel = Def.accel;
        if (hot) { max = Mathf.Max(max, EliteEvasion.EvadeSpeedFor(Def)); accel = EliteEvasion.EvadeAccelFor(Def); }
        float dist = d.magnitude;
        float arrive = Mathf.Min(max, dist * (hot ? 6f : 2.4f));
        // (never faster than it can stop in the room left: no overshooting into a rail)
        if (EliteEvasion.Enabled) arrive = Mathf.Min(arrive, Mathf.Sqrt(2f * accel * dist) * .9f);
        Vector2 want = dist > 1e-4f ? d / dist * arrive : Vector2.zero;
        want += Avoid() * (EliteEvasion.Enabled ? EliteEvasion.ReflexWeight : 1f);
        if (!Roaming) want += Walls();
        if (want.sqrMagnitude > max * max * 2.25f) want = want.normalized * max * 1.5f;
        // (slowing down is never weaker than its evasive thrust: it can always pull up short of a rail)
        if (EliteEvasion.Enabled && want.sqrMagnitude < velocity.sqrMagnitude) accel = Mathf.Max(accel, EliteEvasion.EvadeAccelFor(Def));
        Accelerate(want, accel, dt, hot ? EliteEvasion.EvadeTurnScale : 1f);
    }

    public void Brake(float dt)
    {
        Accelerate(Avoid() * .5f, Def.accel, dt);
    }

    void Accelerate(Vector2 want, float accel, float dt, float turnScale = 1f)
    {
        Vector2 v = Vector2.MoveTowards(velocity, want, accel * dt);
        // turn-rate limit on the heading of travel
        float sp = v.magnitude, old = velocity.magnitude;
        if (sp > .3f && old > .3f)
        {
            float a0 = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            float a1 = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(a0, a1), -Def.turnRate * turnScale * dt, Def.turnRate * turnScale * dt);
            float r = (a0 + turn) * Mathf.Deg2Rad;
            v = new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * sp;
        }
        velocity = v;
    }

    // Set by attacks that take the stick (a dash, a dive).
    public void Drive(Vector2 v) { velocity = v; }

    public Vector2 ClampGoal(Vector2 g)
    {
        float edge = EliteSystem.RailEdge - Def.hullRadius - .3f;
        g.x = Mathf.Clamp(g.x, -edge, edge);
        float low = EliteSystem.ViewBottom + Def.hullRadius + .5f;
        float top = Mathf.Min(EliteSystem.ViewTop - Def.hullRadius - .4f, ZoneTop);
        if (RushHeld) top = Mathf.Min(top, RushReachTop);   // (the gravity run: never above the guns' reach)
        g.y = Mathf.Clamp(g.y, low, Mathf.Max(low, top));
        return g;
    }

    // ---- the fighting zone (FightZone) ---------------------------------------------

    // The highest centre it may hold: its whole hull under the HUD's top band. Every goal goes through ClampGoal (so every brain,
    // present and future, inherits it); a roamer's perch / ready / re-entry points through ZoneY. It may pass through above on the
    // way in or out, never hold there.
    public float ZoneTop => FightZone.Top(FightZone.HalfOf(Def));
    public float ZoneY(float y) => Mathf.Min(y, ZoneTop);
    public bool InZone => transform.position.y <= ZoneTop + FightZone.AttackSlack;

    // A soft push off the rails (the hard crash is Collide's).
    Vector2 Walls()
    {
        float x = transform.position.x, edge = EliteSystem.RailEdge - Def.hullRadius;
        float near = .6f;
        Vector2 push = Vector2.zero;
        if (x > edge - near) push.x -= (x - (edge - near)) / near * Def.speed * Def.avoidance;
        if (x < -edge + near) push.x += ((-edge + near) - x) / near * Def.speed * Def.avoidance;
        return push;
    }

    // How hard something on the board is about to hit it (0 none .. 1).
    float lastThreat;
    public float ThreatSeverity() { return lastThreat; }

    // Dodging: every hazard it would meet within lookAhead seconds of
    // closing (the board falls at the scroll speed; other elites fly their
    // own velocity) pushes it sideways off the line, harder the sooner and
    // the more squarely. Skill (avoidance) and reaction (lookAhead) are
    // limited, so a fast board, a dash or a tight squeeze still catch it.
    Vector2 Avoid()
    {
        Vector2 pos = transform.position;
        Vector2 push = Vector2.zero;
        float worst = 0f;
        float scroll = EliteSystem.Scroll;
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !t.isActiveAndEnabled || t.gameObject == gameObject || t.Mother == this || !ClearTarget.IsHazard(t.gameObject)) continue;
            if (t.Elite != null && !t.Elite.ContactLive) continue;   // (one still on its way in or out is not a body on the board)
            Vector2 hp = t.transform.position;
            // (what it was measured doing this step, when the sensor has it: a body that holds a
            // station in the world does not ride the scroll)
            Vector2 hv = EliteEvasion.Enabled && EliteEvasion.Measured(t) ? t.SensedVelocity : HazardVelocity(t, scroll);
            Vector2 r = hp - pos;
            Vector2 rv = hv - velocity;
            float R = Def.hullRadius + t.Radius + .15f;
            float rv2 = rv.sqrMagnitude;
            float tca = rv2 > 1e-4f ? -Vector2.Dot(r, rv) / rv2 : 0f;
            if (tca <= 0f)
            {
                if (r.sqrMagnitude < R * R) { push -= r.normalized; worst = Mathf.Max(worst, 1f); }
                continue;
            }
            if (tca > Def.lookAhead) continue;
            Vector2 closest = r + rv * tca;
            float dd = closest.magnitude;
            if (dd >= R) continue;
            Vector2 away;
            if (dd > 1e-3f) away = -closest / dd;
            else
            {
                // dead centre: go towards the middle of the lane
                away = new Vector2(pos.x > 0f ? -1f : 1f, 0f);
            }
            float urgency = (1f - tca / Def.lookAhead) * (1f - dd / R) + .25f;
            push += away * urgency;
            worst = Mathf.Max(worst, urgency);
        }
        lastThreat = worst;
        return push * Def.avoidance * Def.speed * 2.2f;
    }

    static Vector2 HazardVelocity(ClearTarget t, float scroll)
    {
        var live = Live;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && live[i].gameObject == t.gameObject) return live[i].velocity;
        if (t.TryGetComponent(out ChaserEnemy _)) return Vector2.zero;
        return new Vector2(0f, -scroll);
    }

    void KeepInView(float dt)
    {
        Vector3 p = transform.position;
        // (a retreating elite leaves over the top; anything else is held under the HUD band: a dash or a shove cannot carry it up into it)
        float bottom = EliteSystem.ViewBottom + Def.hullRadius * .6f, top = State == EliteState.Retreat ? EliteSystem.ViewTop + Def.cellWorldSize + 2f : Mathf.Max(bottom, ZoneTop + .1f);
        if (p.y < bottom) { p.y = bottom; if (velocity.y < 0f) velocity.y = 0f; }
        if (p.y > top) { p.y = top; if (velocity.y > 0f) velocity.y = 0f; }
        // (the gravity run: whatever its brain or attack carried it up to -- a flank hauler's perch, a dash -- it is brought
        // back down under the guns' reach at its own speed, never snapped)
        if (RushHeld && State != EliteState.Retreat)
        {
            float rushTop = RushReachTop;
            if (p.y > rushTop) { p.y = Mathf.MoveTowards(p.y, rushTop, Mathf.Max(Def.speed, 3f) * dt); if (velocity.y > 0f) velocity.y = 0f; }
        }
        transform.position = p;
    }

    void Face(float dt)
    {
        float want;
        float? pref = State == EliteState.Attack ? Attack.FaceDeg : null;
        if (pref == null) pref = Brain.FaceDeg(seen);
        if (pref != null) want = pref.Value;
        else if (velocity.sqrMagnitude > .16f) want = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        else want = facing;
        facing = Mathf.MoveTowardsAngle(facing, want, Mathf.Min(Def.turnRate * 1.4f, Def.faceTurnMax) * dt);
        float b = -Mathf.Clamp(velocity.x / Mathf.Max(.1f, Def.speed), -1f, 1f) * Mathf.Min(Def.maxBank, BankCap);
        bank = Mathf.Lerp(bank, b, 1f - Mathf.Exp(-6f * dt));
    }

    // ---- collisions -------------------------------------------------------

    void Collide()
    {
        if (!InPlay || offstage) return;
        Vector2 pos = transform.position;

        // the side rails (a roamer flies over them, in and out of the board)
        float edge = EliteSystem.RailEdge;
        if (!Roaming && State != EliteState.Retreat && Mathf.Abs(pos.x) + Def.hullRadius * .7f > edge)   // (an escape boosting out of a side flies over the rail)

        {
            float side = Mathf.Sign(pos.x);
            pos.x = side * (edge - Def.hullRadius * .7f - .01f);
            transform.position = new Vector3(pos.x, pos.y, 0f);
            velocity.x = -side * Mathf.Max(1.5f, Mathf.Abs(velocity.x) * .6f);
            if (grace <= 0f)
            {
                Crashes++;
                EliteSystem.Fx.Sparks(new Vector2(side * edge, pos.y), Def.ShotColor, 8);
                HitBy = "rail";
                TakeHit(EliteDamage.Rail, new Vector3(side * edge, pos.y, 0f));
                if (State == EliteState.Dead) return;
            }
        }

        if (grace > 0f || (State == EliteState.Join && EliteEvasion.Enabled)) return;   // (the entrance is a scripted path: nothing on the board crashes it)
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var t = live[i];
            if (t == null || !t.isActiveAndEnabled || t.gameObject == gameObject || t.Mother == this || !ClearTarget.IsHazard(t.gameObject)) continue;
            if (t.Elite != null && !t.Elite.ContactLive) continue;   // (one still on its way in or out is not a body on the board)
            Vector2 hp = t.transform.position;
            float R = Def.hullRadius * .85f + t.Radius * .8f;
            if ((hp - pos).sqrMagnitude > R * R) continue;
            CrashInto(t.gameObject, hp);
            return;   // one crash a step (the registry changes under a kill)
        }
    }

    void CrashInto(GameObject other, Vector2 at)
    {
        Crashes++;
        Vector2 pos = transform.position;
        Vector2 away = pos - at;
        away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.down;
        var elite = other.GetComponent<EliteShip>();
        if (elite != null)
        {
            if (elite.grace > 0f) return;
            velocity = away * 3f;
            elite.velocity = -away * 3f;
            FriendlyFire.Popup(at);
            HitBy = "elite body";
            elite.TakeHit(EliteDamage.Crash, pos);
            HitBy = "elite body";
            TakeHit(EliteDamage.Crash, at);
            return;
        }
        bool rock = other.CompareTag("Astr");
        string what = SourceName(other);
        FriendlyFire.Popup(at);
        FriendlyKill(other);
        if (rock && Acting && Attack.Ploughs)
        {
            // a ploughing attack (ice_ram) breaks through rocks, keeps going
            Ploughed++;
            Attack.OnPlough(at);
            return;
        }
        if (Def.armored && rock)
        {
            velocity += away * 1f;
            return;
        }
        velocity = away * 2.5f + velocity * .3f;
        HitBy = what;
        TakeHit(EliteDamage.Crash, at);
    }

    // What a hazard is, for the diagnostics (constant strings).
    public static string SourceName(GameObject go)
    {
        var d = EnemyIdentity.Of(go);
        if (d == null) return go != null && go.CompareTag("Astr") ? "rock body" : "enemy body";
        switch (d.role)
        {
            case EnemyRole.Rock: return "rock body";
            case EnemyRole.Mine: return "mine body";
            case EnemyRole.Chaser: return "chaser body";
            case EnemyRole.Alien: return "alien body";
            case EnemyRole.Big: return "heavy body";
            default: return "fighter body";
        }
    }

    // A hazard destroyed by an elite or any hostile weapon (a crash, a shot, a blast): the blast and the sound, and
    // HALF the star dust the pilot's kill would drop (ScoreRules.FriendlyFireDustShare) -- no score, atlas log, chain or
    // combo. `pays` false: an elite scuttling its own props pays nothing.
    public static void FriendlyKill(GameObject go, bool pays = true)
    {
        if (go == null) return;
        FriendlyKills++;
        if (pays && go.activeInHierarchy) collisionDetection.AwardFriendlyFireDust(go);
        TargetExplosion.Spawn(go, ShipId.None);
        EnemyDeathAudio.Play(go);
        ClearTarget.Release(go);
        BossUtil.Kill(go);
    }
}
