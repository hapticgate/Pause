using UnityEngine;

// Frost elites (see FrostElites.cs for the shared rules and FrostFlight): Cryo Siren (hopper, rigbay): its brain and its frost bloom.

// Cryo Siren: a long-range sniper that works three FIXED PERCHES (token "perch:1" left, "perch:2" right, "perch:3" centre), Standoff
// above the pilot (keepDistance, inside the player's reach), one bloom per perch. Between perches it HOPS in plain sight: the BLINK
// TRAIL of rings is drawn into the next perch for a beat (Mark), then it streaks there fast (Hop). It never leaves the view and
// never closes on the pilot.
public class HopperBrain : EliteBrain
{
    public enum Stage { Enter, Perch, Mark, Hop }
    public const float MinRange = 3.3f, PerchWait = .5f, MarkSeconds = .45f, EnterScale = 2f, HopScale = 3.2f, MarkScale = .25f, SettleDistance = .35f;
    public const float TrailRing = .26f, TrailStep = .9f;
    public const int TrailRings = 4;
    static readonly float[] Columns = { -.78f, .78f, 0f };
    Stage stage = Stage.Enter;
    int perch;
    bool tokened;
    float perched, markT;
    Vector2 from;
    EliteMarks marks;
    public Stage Phase => stage;
    public int Perch => perch;
    public int Hops { get; private set; }
    public EliteMarks Marks => marks;
    public int ColumnCount => Columns.Length;

    public HopperBrain() { Id = "hopper"; }

    public override float TellScale => 1f;
    public override Vector2 JoinFrom => new Vector2(.5f, 1f);
    protected override void OnBind() { marks = new EliteMarks(ship, TrailRings); }

    public override void OnJoin() { stage = Stage.Enter; perched = 0f; }
    public override void OnReturn() { marks.HideAll(); stage = Stage.Enter; perched = 0f; }

    // Where perch `i` is now: its column, Standoff above the pilot (kept inside the player's reach and the view).
    public Vector2 Station(int i, Vector2 f)
    {
        float edge = FrostFlight.Edge(def, .5f);
        float y = Mathf.Min(f.y + def.keepDistance, EliteSystem.ViewTop - def.hullRadius - 1f);
        return new Vector2(Columns[Mathf.Clamp(i, 0, Columns.Length - 1)] * edge, ship.ZoneY(ship.ReachY(y)));
    }

    // "perch:1" .. "perch:3"
    public override void OnScriptMove(string token)
    {
        if (token.Length != 7 || token[0] != 'p' || token[5] != ':') return;
        int n = token[6] - '1';
        if (n < 0 || n >= Columns.Length) return;
        tokened = true;
        GoTo(n);
    }

    void GoTo(int n)
    {
        if (n == perch) return;
        perch = n;
        // (still on its way in: it just flies to the new perch; settled or hopping: the blink trail first)
        if (stage != Stage.Enter) BeginMark();
    }

    void BeginMark()
    {
        stage = Stage.Mark;
        markT = 0f;
        from = Pos;
        Hops++;
        EliteSystem.Fx.Sparks(Pos, def.EngineColor, 6);
    }

    // The trail: rings along the way, the biggest on the perch itself.
    void Trail(Vector2 st, bool fast)
    {
        Vector2 d = from - st;
        float len = d.magnitude;
        Vector2 dir = len > .01f ? d / len : Vector2.up;
        for (int i = 0; i < TrailRings; i++)
            marks.Set(i, st + dir * Mathf.Min(len, i * TrailStep), i == 0 ? TrailRing * 1.6f : TrailRing, def.ShotColor, fast, 1f - i * .18f);
    }

    public override Vector2 Goal(Vector2 follow, float dt)
    {
        Clock += dt;
        marks.Step(dt);
        Vector2 st = Station(perch, follow);
        switch (stage)
        {
            case Stage.Enter:
                if ((Pos - st).sqrMagnitude < SettleDistance * SettleDistance) { stage = Stage.Perch; perched = 0f; }
                return st;
            case Stage.Perch:
                perched += dt;
                return st + new Vector2(Mathf.Sin(Clock * 1.7f) * .12f, Mathf.Sin(Clock * 1.1f) * .1f);
            case Stage.Mark:
                markT += dt;
                Trail(st, markT > MarkSeconds * .55f);
                if (markT >= MarkSeconds) { stage = Stage.Hop; EliteSystem.Fx.Sparks(Pos, def.ShotColor, 8); }
                return Pos;
            default:
                Trail(st, true);
                if ((Pos - st).sqrMagnitude < SettleDistance * SettleDistance)
                {
                    marks.HideAll();
                    stage = Stage.Perch;
                    perched = 0f;
                    EliteSystem.Fx.Sparks(Pos, def.ShotColor, 8);
                }
                return st;
        }
    }

    public override float SpeedScale => stage == Stage.Enter ? EnterScale : stage == Stage.Hop ? HopScale : stage == Stage.Mark ? MarkScale : 1f;
    public override float MinAttackAbove => 1.2f;

    public override bool WantsAttack(Vector2 seen) =>
        stage == Stage.Perch && perched > PerchWait && Pos.y > seen.y + MinAttackAbove && (seen - Pos).magnitude >= MinRange * 1.05f;

    // The bloom is done. A scripted Siren hops when the next step's token comes; an unscripted one walks the perches in order.
    public void BloomDone() { if (!tokened && stage == Stage.Perch) GoTo((perch + 1) % Columns.Length); }
}

// Cryo Siren: frost bloom. The tell charges the dish; the action sends one
// slow cryo orb (EliteShots.Kind.Orb, shotSpeed x OrbShare) at the pilot,
// its fuse ring blinking; hazardSeconds later it bursts into a ring of
// hazardCount shards (hazardSpeed). Shoot the orb first and it just pops.
// A scripted Siren's step names it (variant "beam" / "twin"); an unscripted one beams every BeamEvery-th attack instead: a longer tell
// (BeamTell) in which a sight line paints the arc it will sweep -- BeamArc
// either side of the pilot -- then locks on its start; the action sweeps a
// stream of fast bolts (shotSpeed) across that arc. Get out of the arc.
// A "twin" bloom (unscripted: at the last heart, below DoubleBelow) is TWO orbs, OrbSplit degrees either side of the aim.
public class FrostBloomAttack : EliteAttack
{
    public const int BeamEvery = 3, DoubleBelow = 2;
    public const float OrbSplit = 11f;
    public const float SightWidth = .2f, OrbShare = .3f, BeamArc = 16f, BeamTell = 1.6f, BeamInterval = .035f, BeamLength = 9f, LockShare = .7f;
    bool beam, acted;
    int casts, beamShots;
    float a0, a1, next;
    public bool Beam => beam;
    public float BeamFrom => a0;
    public float BeamTo => a1;
    public int BeamShots => beamShots;
    public EliteShot Orb { get; private set; }
    public EliteShot Orb2 { get; private set; }
    public int Orbs => ship == null ? 1 : FrostFlight.Declares(ship, "twin") ? (FrostFlight.Is(ship.Script.VariantName, "twin") ? 2 : 1) : ship.ScriptHearts < DoubleBelow ? 2 : 1;

    public FrostBloomAttack() { Id = "frost_bloom"; }

    public override float TellSeconds => beam ? BaseTell * BeamTell : BaseTell;
    public override bool Aimed => true;
    public override bool HoldsDuringTell => beam;
    public bool Locked => beam && t >= TellSeconds * LockShare;

    public override bool FriendlyInLine(Vector2 seen)
    {
        Vector2 to = seen - ship.Position;
        float dist = to.magnitude;
        return dist > 1e-3f && EliteOnLine(ship.Position, to / dist, dist + 1f, .45f);
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        acted = false;
        casts++;
        // (scripted: the step says -- a "beam" beat; unscripted: every third)
        beam = FrostFlight.Declares(ship, "beam") ? FrostFlight.Is(ship.Script.VariantName, "beam") : casts % BeamEvery == 0;
        float c = Deg(seen - ship.MuzzleWorld(0));
        float s = seen.x >= ship.Position.x ? 1f : -1f;
        // sweeps from past the pilot's outer side back across it
        a0 = c + s * BeamArc;
        a1 = c - s * BeamArc;
    }

    // Forces the next attack to be a beam (tests, previews).
    public void NextIsBeam() { casts = (casts / BeamEvery + 1) * BeamEvery - 1; }

    public override void Cancel() { ship.ShowSight(Vector2.zero, 0f, 0f, false); }

    public override void StepTell(float dt)
    {
        t += dt;
        if (!beam) return;
        // the arc painted: the sight swings across it, then holds on the start, blinking faster
        float deg = a0;
        if (!Locked)
        {
            float k = Mathf.PingPong(t * 2f / (TellSeconds * LockShare), 1f);
            deg = Mathf.Lerp(a0, a1, k);
        }
        // (painting: steady; locked: blinking fast)
        bool on = !Locked || Mathf.FloorToInt(t / (2f * EliteArt.Tick)) % 2 == 0;
        ship.ShowSight(ship.MuzzleWorld(0), deg, BeamLength, on, SightWidth);
    }

    public override void BeginAction()
    {
        base.BeginAction();
        acted = true;
        next = 0f;
        beamShots = 0;
        if (beam) return;
        ship.ShowSight(Vector2.zero, 0f, 0f, false);
        float aimDeg = Deg(ship.AimSeen - ship.MuzzleWorld(0));
        int n = Orbs;
        Orb = Orb2 = null;
        for (int i = 0; i < n; i++)
        {
            float split = n == 1 ? 0f : (i == 0 ? -OrbSplit : OrbSplit);
            var orb = Fire(0, aimDeg + split, def.shotSpeed * OrbShare, EliteShots.Kind.Orb);
            if (orb != null) orb.Fuse(def.hazardSeconds);
            if (i == 0) Orb = orb; else Orb2 = orb;
        }
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        if (!beam) return t >= def.actionSeconds;
        float k = Mathf.Clamp01(t / def.actionSeconds);
        float deg = Mathf.Lerp(a0, a1, k);
        ship.ShowSight(ship.MuzzleWorld(0), deg, BeamLength, true, SightWidth);
        while (t >= next && next <= def.actionSeconds)
        {
            Fire(0, Mathf.Lerp(a0, a1, Mathf.Clamp01(next / def.actionSeconds)), def.shotSpeed);
            beamShots++;
            next += BeamInterval;
        }
        return t >= def.actionSeconds;
    }

    // The bloom is done and the Siren hops on to its next perch.
    public override void End()
    {
        ship.ShowSight(Vector2.zero, 0f, 0f, false);
        var h = ship.Brain as HopperBrain;
        if (h != null && acted) h.BloomDone();
    }

    // An orb still on its fuse dies with it (pops, no ring).
    public override void OnDeath()
    {
        Pop(Orb);
        Pop(Orb2);
        Orb = Orb2 = null;
    }

    void Pop(EliteShot o)
    {
        if (o != null && o.Active && o.Owner == ship && o.Kind == EliteShots.Kind.Orb) o.Struck();
    }
}
