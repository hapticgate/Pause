using UnityEngine;

// SPIRE ELITES (World 8, the tower): five mini-boss elites, each owning one hazard shape of the themed-attack framework and one
// way of moving. Every hazard is locked when its tell starts (rota-driven, never aimed at the pilot: EliteScriptRunner.Cycle), is
// drawn >= .4 s before it is live, tells >= .7 s and leaves a corridor of >= 1.4 u (the numbers live next to each attack and
// SpireEliteTest measures them on the real shapes).
//
//   Carillon      belfry   (armoured, 5)  toll          a ring blast out of the bell with a gap that walks S, SW, SE
//   Steam Kettle  boiler   (armoured, 5)  steam_vent    twin steam cones out of the flank nozzles, a 1.6 u corridor between
//   Gale Vane     windvane (3)            gust_band     a wind band across the lane, its gap one lane further each cast
//   Arc Rigger    rigger   (3)            arc_span      two shootable pylon posts and a cobalt arc; shooting a post cuts it
//   Rivet Press   presser  (3)            rivet_stamp   three lane strikes in a fixed order, one lane always free
public static class SpireFlight
{
    // Half the board an elite may use at its hull, `margin` in from the rail.
    public static float Edge(EliteDef d, float margin) => Mathf.Max(.2f, EliteSystem.RailEdge - d.hullRadius - margin);
    public static float Top(EliteShip s, EliteDef d) => s.ZoneY(s.ReachY(EliteSystem.ViewTop - d.topMargin));
    public const float MinGap = .45f;   // the least between two strikes of one cast (the pilot crosses a lane between them)
}

// A station keeper: holds a row high on the board and slides between the script's three stations ("L" "C" "R"). Subclasses are the
// three personalities (how fast it slides, how it sways, how high it holds).
public abstract class SpireStationBrain : EliteBrain
{
    protected float stationX, want;
    protected bool init;
    protected abstract float Crawl { get; }       // share of def.speed the station slides at
    protected abstract float Sway { get; }        // u of slow sideways sway round the station
    protected abstract float SwayRate { get; }
    protected virtual float Bob => .1f;
    public float Amplitude => Mathf.Max(0f, Mathf.Min(def.laneOffset, EliteSystem.RailEdge - def.hullRadius - .6f));
    public float Reach => Mathf.Max(0f, Amplitude - Sway);
    public float Station => stationX;
    public virtual float Height => SpireFlight.Top(ship, def);

    public override void OnScriptMove(string token)
    {
        if (token == "L") want = -Reach;
        else if (token == "R") want = Reach;
        else if (token == "C") want = 0f;
    }

    public override Vector2 Goal(Vector2 follow, float dt)
    {
        Clock += dt;
        if (!init) { stationX = Mathf.Clamp(Pos.x, -Amplitude, Amplitude); init = true; }
        stationX = Mathf.MoveTowards(stationX, want, def.speed * Crawl * dt);
        return new Vector2(stationX + Mathf.Sin(Clock * SwayRate) * Sway, Height + Mathf.Sin(Clock * 1.3f) * Bob);
    }

    public override float MinAttackAbove => 1.5f;
    public override bool WantsAttack(Vector2 seen) => Pos.y > seen.y + MinAttackAbove;
    public override Vector2 JoinFrom => Vector2.up;
}

// Carillon: the belfry hangs at the top of the view and crawls between three stations, tolling at whatever crosses the ring.
public class BelfryBrain : SpireStationBrain
{
    public BelfryBrain() { Id = "belfry"; }
    protected override float Crawl => .35f;
    protected override float Sway => .45f;
    protected override float SwayRate => .55f;
    public override float SpeedScale => .7f;
    public override bool Steadfast => true;   // an armoured bell tower does not dodge
}

// Arc Rigger: the rigging barge hangs a little lower, drifts quickly between the stations on its reels and sways hardly at all.
public class RiggerBrain : SpireStationBrain
{
    public RiggerBrain() { Id = "rigger"; }
    protected override float Crawl => .62f;
    protected override float Sway => .15f;
    protected override float SwayRate => .9f;
    protected override float Bob => .16f;
    public override float SpeedScale => .85f;
}

// Rivet Press: a quick high station, snaps lane to lane (the script says which) and holds square for the stamp.
public class PresserBrain : SpireStationBrain
{
    public PresserBrain() { Id = "presser"; }
    protected override float Crawl => 1.1f;
    protected override float Sway => 0f;
    protected override float SwayRate => 1f;
    protected override float Bob => .06f;
    public override float SpeedScale => 1.05f;
}

// Steam Kettle: the boiler barge PATROLS the top, straight legs rail to rail with a rest at each end, a slow steady pace (it never
// dodges: Steadfast). It vents at the ends of its legs, planted.
public class BoilerBrain : EliteBrain
{
    public const float Pace = .6f, Rest = 1.1f, EndMargin = .5f, EndHold = .9f;
    float side = 1f, rest;
    public float Side => side;
    public int Legs { get; private set; }
    public float Height => SpireFlight.Top(ship, def);
    public float EndX => side * SpireFlight.Edge(def, EndMargin);
    public BoilerBrain() { Id = "boiler"; }

    protected override void OnBind() { side = ship.Script.Alternate("boilerSide", -1f); }
    public override void OnJoin() { rest = 0f; side = Pos.x >= 0f ? -1f : 1f; }
    public override Vector2 JoinFrom => Vector2.up;
    public override void OnScriptMove(string token)
    {
        if (token == "L") side = -1f;
        else if (token == "R") side = 1f;
    }

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        if (rest > 0f) { rest -= dt; return new Vector2(Pos.x, Height + Mathf.Sin(Clock * 2f) * .05f); }
        float endX = EndX;
        if (Mathf.Abs(Pos.x - endX) < .15f) { side = -side; Legs++; rest = Rest; return new Vector2(Pos.x, Height); }
        return new Vector2(endX, Height);
    }

    public override bool Steadfast => true;
    public override float SpeedScale => Pace;
    public override float MinAttackAbove => 1.5f;
    public override bool WantsAttack(Vector2 seen) =>
        Pos.y > seen.y + MinAttackAbove && (rest > 0f || Mathf.Abs(Pos.x) > SpireFlight.Edge(def, EndMargin) - EndHold);
}

// Gale Vane: sweeps the board in long passes along one of two rows (the script's "up" / "low"), rail to rail, and U-turns at the rail
// (a smooth turn, it never leaves the view). It casts mid-pass, over the middle.
public class WindvaneBrain : EliteBrain
{
    public const float Pace = 1.25f, MidShare = .55f, LowDrop = 1.5f;
    float side = 1f;
    bool low;
    public float Side => side;
    public bool Low => low;
    public int Passes { get; private set; }
    public float Row => SpireFlight.Top(ship, def) - (low ? LowDrop : 0f);
    public float EndX => side * SpireFlight.Edge(def, .35f);
    public WindvaneBrain() { Id = "windvane"; }

    public override void OnJoin() { side = Pos.x >= 0f ? -1f : 1f; }
    public override Vector2 JoinFrom => new Vector2(side, 1f);
    public override void OnScriptMove(string token)
    {
        if (token == "up") low = false;
        else if (token == "low") low = true;
    }

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        float endX = EndX;
        if (Mathf.Abs(Pos.x - endX) < .35f) { side = -side; Passes++; endX = EndX; }
        // the U-turn: it swings a little lower at each rail
        float edge = Mathf.Abs(Pos.x) / Mathf.Max(.1f, SpireFlight.Edge(def, .35f));
        float dip = Mathf.Clamp01((edge - .7f) / .3f) * .4f;
        return new Vector2(endX, Row - dip + Mathf.Sin(Clock * 1.8f) * .06f);
    }

    public override float SpeedScale => Pace;
    public override float MinAttackAbove => 1.2f;
    public override bool WantsAttack(Vector2 seen) =>
        Pos.y > seen.y + MinAttackAbove && Mathf.Abs(Pos.x) < SpireFlight.Edge(def, .35f) * MidShare;
    public override float TellScale => .85f;
}

// Carillon's toll. TELL (>= 1 s): the bell swings back, the lamp ring climbs (the tell drawing) and the ring's footprint is dotted
// from the first frame. Then a ring of bars rolls out of the bell with a crack (70 degrees) that walks S, SW, SE and never points
// at the pilot: the corridor at any range under the reach is >= 1.7 u. Phase 2 (hazardCount 2): a second ring SecondDelay later with
// the crack on the other side. Last heart (shotCount 4): the four corner bell-weights add slow diagonal bolts between tolls.
public class TollAttack : EliteAttack
{
    public const int MaxRings = 2;
    public const float SecondDelay = .9f, MinRange = 3f, MaxRange = 9f, BoltAt = .5f, Reach = 7f;
    public static readonly float[] Gaps = { -90f, -135f, -45f };
    static readonly float[] BoltDeg = { -128f, -52f, -104f, -76f };
    readonly AttackBlast[] rings = new AttackBlast[MaxRings];
    readonly float[] gapDeg = new float[MaxRings];
    int count;
    bool bolts;

    public TollAttack() { Id = "toll"; }
    public override bool HoldsDuringTell => true;
    public override bool HoldsDuringAction => true;
    public override bool Shoots => false;   // (the ring is a hazard; the last heart's corner bolts leave their own measured muzzles)
    public int Rings => count;
    public AttackBlast Ring(int i) => rings[i];
    public float GapAngle(int i) => gapDeg[i];

    public static BlastSpec Spec(int world)
    {
        var s = BlastSpec.Wide(world);
        s.gapDeg = 70f;
        s.reach = Reach;
        s.startRadius = 1.3f;   // (the crack's chord is 1.7 u here: >= 1.4 u from the first frame of the ring, not only from 2 u out)   // (the pilot is 6-9 u below a bell that holds the top: the Wide ring's 6 u would never reach it; at 7 u the bar gap is ~.55 u, under the .66 u a hull needs to slip through)
        return s;
    }

    // The crack of the second ring: the mirror of the first about the vertical, or SE when the first is straight down.
    public static float SecondGap(float first) => Mathf.Abs(first + 90f) < 1f ? -45f : -180f - first;

    // The crack's direction, nudged (the smallest turn, <= MaxTurn) until the free chord between the rails is >= Corridor at every
    // radius the ring passes through, not only at one range: a crack pointing off to the side is clipped by the rail further out.
    public const float Corridor = 1.65f, MaxTurn = 40f;
    static readonly float[] Radii = { 1.3f, 2f, 3.5f, 5f, 6.5f, Reach };
    public static float MinChord(Vector2 origin, float deg, in BlastSpec spec, float rail)
    {
        float half = (spec.gapDeg * .5f + AttackBlast.StepDeg(in spec) * .5f) * Mathf.Deg2Rad, c = deg * Mathf.Deg2Rad, worst = 99f;
        for (int i = 0; i < Radii.Length; i++)
        {
            float r = Radii[i];
            Vector2 a = origin + new Vector2(Mathf.Cos(c - half), Mathf.Sin(c - half)) * r, b = origin + new Vector2(Mathf.Cos(c + half), Mathf.Sin(c + half)) * r;
            float len = Vector2.Distance(a, b), dx = b.x - a.x, chord;
            if (Mathf.Abs(dx) < 1e-5f) chord = Mathf.Abs(a.x) <= rail ? len : 0f;
            else
            {
                float t0 = (-rail - a.x) / dx, t1 = (rail - a.x) / dx;
                if (t0 > t1) { float t = t0; t0 = t1; t1 = t; }
                t0 = Mathf.Max(0f, t0); t1 = Mathf.Min(1f, t1);
                chord = t1 > t0 ? (t1 - t0) * len : 0f;
            }
            worst = Mathf.Min(worst, chord);
        }
        return worst;
    }

    public static float Nudged(Vector2 origin, float deg, in BlastSpec spec, float rail)
    {
        float best = deg, bestChord = MinChord(origin, deg, in spec, rail);
        if (bestChord >= Corridor) return deg;
        for (float turn = 2f; turn <= MaxTurn; turn += 2f)
            for (int s = 0; s < 2; s++)
            {
                float cand = deg + (s == 0 ? turn : -turn), ch = MinChord(origin, cand, in spec, rail);
                if (ch >= Corridor) return cand;
                if (ch > bestChord) { bestChord = ch; best = cand; }
            }
        return best;
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        count = Mathf.Clamp(def.hazardCount, 1, MaxRings);
        Vector2 origin = ship.MuzzleWorld(0);
        var spec = Spec(Mathf.Max(0, def.WorldIndex));
        float rail = BossRails.DrawnInnerEdge;
        gapDeg[0] = Nudged(origin, Gaps[ship.Script.Cycle("toll", Gaps.Length)], in spec, rail);
        gapDeg[1] = Nudged(origin, SecondGap(gapDeg[0]), in spec, rail);
        // the crack's corridor is worked out at the range of the target point (AttackBlast.AimGap): put it where the pilot is, so the corridor
        // is real THERE (never aimed at him: the direction is the rota's)
        float range = Mathf.Clamp(origin.y - seen.y, MinRange, MaxRange);
        for (int i = 0; i < count; i++)
            rings[i] = AttackBlast.Arm(spec, origin, origin + Unit(gapDeg[i]) * range, TellSeconds + i * SecondDelay, ship.gameObject);
        bolts = false;
    }

    public override void Cancel() { Drop(); }
    public override void OnDeath() { Drop(); }

    void Drop()
    {
        for (int i = 0; i < MaxRings; i++)
        {
            if (rings[i] != null && rings[i].State == AttackHazard.Phase.Tell) rings[i].Cancel();
            rings[i] = null;
        }
        count = 0;
    }

    public override void BeginAction()
    {
        base.BeginAction();
        if (count > 0 && rings[0] != null) rings[0].Ignite();
        Fired++;
        ship.OnFired(0, -90f);
    }

    bool AllLit()
    {
        for (int i = 0; i < count; i++) if (rings[i] != null && rings[i].State == AttackHazard.Phase.Tell) return false;
        return true;
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        if (!bolts && def.shotCount > 0 && t >= BoltAt)
        {
            bolts = true;
            int n = Mathf.Min(def.shotCount, BoltDeg.Length);
            for (int k = 0; k < n; k++) Fire(1 + k, BoltDeg[k], def.shotSpeed);
        }
        return (t >= def.actionSeconds && AllLit()) || t >= def.actionSeconds + count * SecondDelay + 2f;
    }

    public override void End() { for (int i = 0; i < rings.Length; i++) rings[i] = null; count = 0; }
}

// Steam Kettle's vent. TELL (.9 s): the dials leap, the nozzles swell, two dotted cones show from the first frame. The two flank
// nozzles (muzzles 1 and 2) then blow steam cones outward and down, each locked when the tell started (VentDeg off the vertical:
// ConeHalfDeg wide each side), liveSeconds <= .6 s (AttackJet.MaxLiveSeconds). The corridor between the cones is wider than 1.6 u
// down the whole board. Phase 2 turns each cone inward SweepDeg while it burns (never closing the corridor), the last heart adds a
// wider cone. The pilot is not aimed at.
public class SteamVentAttack : EliteAttack
{
    public const float ConeHalfDeg = 13f, Length = 3.0f, MaxLength = 3.8f, Aim = 3.2f;
    public const float RailSlack = .5f;    // an outer cone's centre line ends at most this far PAST the rail (most of the plume stays on screen)
    readonly AttackJet[] jets = new AttackJet[2];
    int count;
    public SteamVentAttack() { Id = "steam_vent"; }
    public override bool HoldsDuringTell => true;
    public override bool HoldsDuringAction => true;
    public override bool Shoots => false;
    public int Jets => count;
    public AttackJet Jet(int i) => jets[i];

    // The jet: a Water-style cone, ConeHalfDeg each side of its axis at the nominal Length.
    public static JetSpec Spec(int world, float sweepDeg)
    {
        float tip = .12f + Length * Mathf.Tan(ConeHalfDeg * Mathf.Deg2Rad);
        return new JetSpec { style = JetStyle.Water, length = Length, maxLength = MaxLength, baseHalf = .12f, tipHalf = tip, liveSeconds = AttackJet.MaxLiveSeconds, sweepDeg = sweepDeg, world = world, steam = true };
    }

    // A cone blown outward from a nozzle near a rail would run off the screen (its plume cut by the edge): it turns toward the vertical
    // just enough that its centre line ends at most RailSlack past the rail at the longest reach (never past straight down). The inner cone is never touched
    // in the lane; the test keeps the corridor between them >= 1.6 u.
    public static float OutwardDeg(float muzzleX, float side, float deg)
    {
        float room = BossRails.DrawnInnerEdge + RailSlack - muzzleX * side;   // how far the centre line may travel outward
        float s = Mathf.Sin(deg * Mathf.Deg2Rad) * MaxLength;
        if (s <= room) return deg;
        return room <= 0f ? 0f : Mathf.Asin(Mathf.Clamp01(room / MaxLength)) * Mathf.Rad2Deg;
    }

    public float VentDeg => def.dashSpeed;   // (the def's own number: degrees off the vertical, per side)

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        var spec = Spec(Mathf.Max(0, def.WorldIndex), def.blinkDistance);
        count = 0;
        for (int i = 0; i < 2; i++)
        {
            Vector2 m = ship.MuzzleWorld(1 + i);
            float side = i == 0 ? -1f : 1f;
            float a = OutwardDeg(m.x, side, VentDeg) * Mathf.Deg2Rad;
            Vector2 target = m + new Vector2(side * Mathf.Sin(a), -Mathf.Cos(a)) * Aim;
            jets[i] = AttackJet.Arm(spec, m, target, TellSeconds, ship.gameObject);
            if (jets[i] != null) count++;
        }
    }

    public override void Cancel() { Drop(); }
    public override void OnDeath() { Drop(); }

    void Drop()
    {
        for (int i = 0; i < jets.Length; i++)
        {
            if (jets[i] != null && jets[i].State == AttackHazard.Phase.Tell) jets[i].Cancel();
            jets[i] = null;
        }
        count = 0;
    }

    public override void BeginAction()
    {
        base.BeginAction();
        for (int i = 0; i < jets.Length; i++) if (jets[i] != null) jets[i].Ignite();
        Fired++;
        ship.OnFired(1, -90f);
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return t >= def.actionSeconds;
    }

    public override void End() { for (int i = 0; i < jets.Length; i++) jets[i] = null; count = 0; }
}

// Gale Vane's gust band: the arrow swings round, the sails snap taut, then a band of wind falls across the lane with a gap that is one
// lane further each cast (L, C, R, C ...: the script's rota, locked when the tell starts). Phase 2 casts a second band GustDelay
// later with its gap in line with the first; the last heart's second band shifts one lane (>= 1.1 s later, time to cross).
public class GustBandAttack : EliteAttack
{
    public const float GustDelay = 1.1f, LaneShare = .55f;
    static readonly int[] Rota = { 0, 1, 2, 1 };
    readonly AttackWave[] bands = new AttackWave[2];
    readonly float[] gapX = new float[2];
    int count;
    public int Casts { get; private set; }
    public GustBandAttack() { Id = "gust_band"; }
    public override bool HoldsDuringTell => false;
    public override bool Shoots => false;
    public int Bands => count;
    public AttackWave Band(int i) => bands[i];
    public float Gap(int i) => gapX[i];

    public static WaveSpec Spec(int world, float gap)
    {
        var s = WaveSpec.Surf(world);
        s.gapWidth = gap; s.speed = 2.6f; s.hitHalf = .2f;
        return s;
    }

    // The three gap lanes' x (left, centre, right): LaneShare of the way to the rail, the gap kept inside it.
    public static float LaneX(int lane, float gapWidth)
    {
        float limit = Mathf.Max(0f, BossRails.DrawnInnerEdge - gapWidth * .5f - AttackWave.RailMargin);
        return (lane - 1) * Mathf.Min(limit, BossRails.DrawnInnerEdge * LaneShare + .3f);
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        Casts++;
        count = Mathf.Clamp(def.hazardCount, 1, 2);
        var spec = Spec(Mathf.Max(0, def.WorldIndex), Mathf.Max(AttackWave.MinGap, def.hazardSize));
        int lane = Rota[ship.Script.Cycle("gust", Rota.Length)];
        Vector2 m = ship.MuzzleWorld(0);
        for (int i = 0; i < count; i++)
        {
            int l = (i == 1 && def.shotCount > 0) ? (lane == 1 ? 0 : 1) : lane;   // shotCount > 0 (the last heart): the second band's gap is one lane over
            gapX[i] = LaneX(l, spec.gapWidth);
            bands[i] = AttackWave.Arm(spec, m, new Vector2(gapX[i], m.y - 4f), TellSeconds + i * GustDelay, ship.gameObject);
        }
    }

    public override void Cancel() { Drop(); }
    public override void OnDeath() { Drop(); }

    void Drop()
    {
        for (int i = 0; i < bands.Length; i++)
        {
            if (bands[i] != null && bands[i].State == AttackHazard.Phase.Tell) bands[i].Cancel();
            bands[i] = null;
        }
        count = 0;
    }

    public override void BeginAction()
    {
        base.BeginAction();
        if (count > 0 && bands[0] != null) bands[0].Ignite();
        Fired++;
        ship.OnFired(0, -90f);
    }

    bool AllLit()
    {
        for (int i = 0; i < count; i++) if (bands[i] != null && bands[i].State == AttackHazard.Phase.Tell) return false;
        return true;
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return (t >= def.actionSeconds && AllLit()) || t >= def.actionSeconds + count * GustDelay + 2f;
    }

    public override void End() { for (int i = 0; i < bands.Length; i++) bands[i] = null; count = 0; }
}

// Arc Rigger's span. TELL (.9 s): the launcher arms unfold, the posts fly out and plant on the spots locked at the start, a dotted
// line shows the arc's exact footprint from the first frame. LIVE (2.2 s): the cobalt arc crackles between the posts; shooting a post
// cuts it. The span (hazardSize long) hangs over the lane the pilot is in when the tell starts, clamped so a lane of OpenLane (1.55 u)
// stays free on BOTH sides of it; phase 2 (hazardCount 2) adds a second span a row lower, SecondShift to the side with more room
// (the far side stays free in both rows). Locked when the tell starts: it does not follow him, he steps to the free side.
public class ArcSpanAttack : EliteAttack
{
    public const float RailGap = .25f, OpenLane = 1.55f, SecondDrop = .8f, Below = 1.8f;
    readonly AttackArcSpan[] spans = new AttackArcSpan[2];
    int count;
    public ArcSpanAttack() { Id = "arc_span"; }
    public override bool HoldsDuringTell => true;
    public override bool HoldsDuringAction => true;
    public override bool Shoots => false;
    public int Spans => count;
    public AttackArcSpan Span(int i) => spans[i];

    public const float SecondShift = 1.3f;

    // The centre x of the span in row `row` for a lock at x0: the first row over the pilot (clamped so a lane of OpenLane stays free on
    // BOTH sides of it), the second one SecondShift over to the side with more room (the far side stays free in both rows).
    public static float CentreX(float x0, int row, float length, float railEdge, float postRadius)
    {
        float lim = Mathf.Max(0f, railEdge - OpenLane - postRadius - length * .5f);
        float c = Mathf.Clamp(x0, -lim, lim);
        if (row == 0) return c;
        float dir = c > 0f ? -1f : 1f;
        return Mathf.Clamp(c + dir * SecondShift, -lim, lim);
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        count = Mathf.Clamp(def.hazardCount, 1, 2);
        var spec = ArcSpec.Standard(Mathf.Max(0, def.WorldIndex));
        float edge = BossRails.DrawnInnerEdge;   // (hazard geometry is laid out on the drawn rails, as every other themed attack)
        float len = Mathf.Clamp(def.hazardSize, AttackArcSpan.MinSpan, Mathf.Max(AttackArcSpan.MinSpan, 2f * edge - 2f * OpenLane - 2f * spec.postRadius));
        // the span hangs over the pilot's lane when the tell starts and stays there (a lock, it does not follow him: he steps to the free side)
        // on the row the pilot is in (world space, like a strike lane)
        float y = Mathf.Clamp(seen.y, EliteSystem.ViewBottom + 1f, ship.Position.y - Below);
        for (int i = 0; i < count; i++)
        {
            float cx = CentreX(seen.x, i, len, edge, spec.postRadius);
            float yy = y - i * SecondDrop;
            Vector2 left = new Vector2(cx - len * .5f, yy), right = new Vector2(cx + len * .5f, yy);
            spans[i] = AttackArcSpan.Arm(spec, ship.MuzzleWorld(1), ship.MuzzleWorld(2), left, right, TellSeconds, ship.gameObject);
        }
    }

    public override void Cancel() { Drop(); }
    public override void OnDeath() { Drop(); }

    void Drop()
    {
        for (int i = 0; i < spans.Length; i++)
        {
            if (spans[i] != null && spans[i].State == AttackHazard.Phase.Tell) spans[i].Cancel();
            spans[i] = null;
        }
        count = 0;
    }

    public override void BeginAction()
    {
        base.BeginAction();
        for (int i = 0; i < count; i++) if (spans[i] != null) spans[i].Ignite();
        Fired++;
        ship.OnFired(1, -90f);
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return t >= def.actionSeconds;   // the span lives on the board by itself: the rigger is free again once the posts are down
    }

    public override void End() { for (int i = 0; i < spans.Length; i++) spans[i] = null; count = 0; }
}

// Rivet Press's stamp. TELL (.9 s): the rams extend, the lamps flash, a lane glyph and the dotted column show under EVERY stamp of the
// cast from the first frame. Then the columns drop one after another, StampGap apart, in the cast's fixed order; one lane is never
// struck (the free lane, shown by having no glyph). The lanes are the board's left / centre / right (x locked when the tell starts,
// never the pilot's), the columns .36 wide so any two lanes leave a corridor >= 1.4 u. Casts rotate: free R (L C L), free L (R C R),
// free C (L R L), free C (R L R). Phase 2: four stamps; last heart: stamps in pairs.
public class RivetStampAttack : EliteAttack
{
    public const int MaxStamps = 4;
    // lane indices: 0 left, 1 centre, 2 right
    static readonly int[][] Casts =
    {
        new[] { 0, 1, 0, 1 }, new[] { 2, 1, 2, 1 }, new[] { 0, 2, 0, 2 }, new[] { 2, 0, 2, 0 },
    };
    readonly AttackStrike[] armed = new AttackStrike[MaxStamps];
    readonly float[] laneX = new float[3];
    int count, lanes;
    public RivetStampAttack() { Id = "rivet_stamp"; }
    public override bool HoldsDuringTell => true;
    public override bool HoldsDuringAction => true;
    public override bool Shoots => false;
    public int Armed => count;
    public int Lanes => lanes;
    public AttackStrike Stamp(int i) => armed[i];
    public float Gap => Mathf.Max(SpireFlight.MinGap, def.shotInterval);

    // The lane x of the board: left / centre / right, spaced AttackStrike.MinLaneSpacing at most and inside the rails; two lanes
    // (left / right) when the rails leave no room for three.
    public static int Lanes3(float railEdge, float hitHalf, float[] into)
    {
        float limit = Mathf.Max(.5f, railEdge - hitHalf - .1f);
        float s = Mathf.Min(AttackStrike.MinLaneSpacing, limit);
        if (s - 2f * hitHalf >= 1.4f) { into[0] = -s; into[1] = 0f; into[2] = s; return 3; }
        into[0] = -limit; into[1] = 0f; into[2] = limit;
        return 2;
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        var spec = StrikeSpec.Standard(Mathf.Max(0, def.WorldIndex));
        lanes = Lanes3(BossRails.DrawnInnerEdge, spec.hitHalf, laneX);
        count = Mathf.Clamp(def.hazardCount, 2, MaxStamps);
        var cast = Casts[ship.Script.Cycle("stamp", Casts.Length)];
        for (int i = 0; i < count; i++)
        {
            int lane = cast[i % cast.Length];
            // two lanes only: left / right alternate (the centre is the free lane)
            if (lanes == 2 && lane == 1) lane = i % 2 == 0 ? 0 : 2;
            float x = laneX[lane];
            // shotSpread > 0: stamps in pairs (the last heart) -- only with three lanes: with two, a pair would strike both and leave no lane
            bool paired = def.shotSpread > 0f && lanes >= 3;
            float tell = TellSeconds + (paired && i % 2 == 1 ? i - 1 : i) * Gap;
            armed[i] = AttackStrike.Arm(spec, x, seen.y, tell, ship.gameObject);
        }
    }

    public override void Cancel() { Drop(); }
    public override void OnDeath() { Drop(); }

    void Drop()
    {
        for (int i = 0; i < armed.Length; i++)
        {
            if (armed[i] != null && armed[i].State == AttackHazard.Phase.Tell) armed[i].Cancel();
            armed[i] = null;
        }
        count = 0;
    }

    public override void BeginAction()
    {
        base.BeginAction();
        if (count > 0 && armed[0] != null) armed[0].Ignite();
        Fired++;
        ship.OnFired(0, -90f);
    }

    bool AllLit()
    {
        for (int i = 0; i < count; i++) if (armed[i] != null && armed[i].State == AttackHazard.Phase.Tell) return false;
        return true;
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        return (t >= def.actionSeconds && AllLit()) || t >= def.actionSeconds + count * Gap + 1.5f;
    }

    public override void End() { for (int i = 0; i < armed.Length; i++) armed[i] = null; count = 0; }
}
