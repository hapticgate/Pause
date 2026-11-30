using UnityEngine;

// Frost elites (see FrostElites.cs for the shared rules and FrostFlight): Floe Harrower (barge, crawlerbay): its brain, the floe cast and the barge attack built on it.

// Floe Harrower: an ice barge on the top rail. It holds high (topMargin under the top, never above the player's reach) on the side of the
// board AWAY from the pilot and slides a slow sine along the top, always LaneKeep clear of the pilot's lane and never coming down to it.
// It crosses to the other side (high, at CrossScale, not attacking) only when the pilot takes its side by more than FlipBand.
public class BargeBrain : EliteBrain
{
    public const float LaneKeep = 1.2f, SlideRate = .5f, SlideAmp = .3f, CrossScale = 1.7f, FlipBand = .3f;
    float side = 1f;
    bool crossing;
    public float Side => side;
    public bool Crossing => crossing;
    public int Crossings { get; private set; }
    public float Height => ship.ZoneY(ship.ReachY(EliteSystem.ViewTop - def.topMargin));

    public BargeBrain() { Id = "barge"; }

    protected override void OnBind() { side = ship.Script.Alternate("side"); }

    // "L" / "R": the flank this beat is worked from (the pilot taking that flank still sends it across to the other).
    public override void OnScriptMove(string token)
    {
        if (token != "L" && token != "R") return;
        float s = token == "L" ? -1f : 1f;
        if (s == side) return;
        // (the pilot has that flank: it stays on the far side)
        Vector2 p = ship.Seen;
        if (Mathf.Abs(p.x) > FlipBand && Mathf.Sign(p.x) == s) return;
        side = s;
        crossing = true;
        Crossings++;
    }

    public override void OnJoin() { var p = EliteSystem.Player; side = Pos.x >= (p != null ? p.position.x : 0f) ? 1f : -1f; crossing = false; }
    public override Vector2 JoinFrom => Vector2.up;

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        float edge = FrostFlight.Edge(def, .35f);
        // the pilot has taken its side: over to the other
        if (!crossing && Mathf.Abs(seen.x) > FlipBand && Mathf.Sign(seen.x) == side) { side = -side; crossing = true; Crossings++; }
        float x = side * Mathf.Min(def.laneOffset, edge) + Mathf.Sin(Clock * SlideRate) * SlideAmp;
        x = side > 0f ? Mathf.Max(x, seen.x + LaneKeep) : Mathf.Min(x, seen.x - LaneKeep);
        x = Mathf.Clamp(x, -edge, edge);
        if (crossing && Mathf.Abs(Pos.x - x) < .3f) crossing = false;
        return new Vector2(x, Height + Mathf.Sin(Clock * .8f) * .08f);
    }

    public override float SpeedScale => crossing ? CrossScale : .85f;
    public override float MinAttackAbove => 1.8f;
    public override bool WantsAttack(Vector2 seen) => !crossing && Pos.y > seen.y + MinAttackAbove && Mathf.Abs(Pos.x - seen.x) > LaneKeep * .8f;
}

// Floe Harrower: floe cast. The tell plants it while its slab chutes charge;
// the action casts shotCount ice slabs (EliteShots.Kind.Slab) one after
// another, SlabGap apart, out of alternate chutes, each gliding out
// (hazardSeconds) onto its own spot in a staggered row across the whole
// board, led by the scroll so it is lobAhead in front of the pilot when the
// lance comes -- shotCount + 1
// slots between the rails, one left open: the gap, the slot beside the
// pilot's toward the middle. The slabs ride the board, drifting hazardSpeed
// sideways together, block shots (hazardArmour hits) and hurt on touch.
// The gap is chosen at the tell, and from SightFrom of it a sight line
// blinks from its keel down the gap's lane to the pilot's height; right
// after the last slab (LanceDelay) one fast lance (a bolt) goes down it:
// keep out of the gap's lane until the lance has passed, then slip into it
// before the row arrives (under a second at the top scroll speeds).
public class FloeCastAttack : EliteAttack
{
    public const float SightWidth = .18f, SlabGap = .06f, Stagger = .2f, SightFrom = .4f, LanceDelay = .15f, SightLength = 9f;
    public const int Keel = 2;   // muzzle: the lance; 0 / 1: the chutes
    readonly EliteShot[] slabs = new EliteShot[6];
    float next, slot, sideways, settleAt;
    int cast, slotsDone, gap;
    Vector2 row;
    bool lanced;

    public FloeCastAttack() { Id = "floe_cast"; }
    public override bool HoldsDuringTell => true;
    public override bool Aimed => true;
    public int Count => Mathf.Clamp(def.shotCount, 3, 5);
    public int Gap => gap;
    public Vector2 Row => row;
    public float SlotWidth => slot;
    public bool Lanced => lanced;
    // (the lance comes right after the last slab: at the top scroll speeds the row is on the pilot within a second)
    public float LanceAt => (Count - 1) * SlabGap + LanceDelay;
    public float SettleAt => settleAt;
    public int Cast => cast;
    public EliteShot Slab(int i) => slabs[i];

    // Spot i of the row now (the row rides the board, the slabs drift with it).
    public Vector2 Spot(int i)
    {
        float edge = EliteSystem.RailEdge;
        return new Vector2(-edge + slot * (i + .5f), row.y + (i % 2 == 0 ? Stagger : -Stagger));
    }

    // Where the gap is now: its spot, drifted with the slabs since they settled.
    public Vector2 GapNow => Spot(gap) + Vector2.right * sideways * Mathf.Max(0f, t - settleAt);

    // Where the lance goes: down the gap's lane, at the pilot's height (wherever the row is).
    public Vector2 LanceAim => new Vector2(GapNow.x, Mathf.Min(ship.AimSeen.y, ship.Position.y - 1f));

    public override bool FriendlyInLine(Vector2 seen) =>
        EliteOnLine(ship.Position, Vector2.down, Mathf.Max(1f, ship.Position.y - seen.y), 1f);

    public override void Cancel() { ship.ShowSight(Vector2.zero, 0f, 0f, false); }

    // The plan is made at the tell (the gap: the slot beside the pilot's, toward the middle) ...
    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        float edge = EliteSystem.RailEdge;
        int n = Count;
        slot = 2f * edge / (n + 1);
        row = new Vector2(0f, seen.y + def.lobAhead);
        sideways = 0f;
        settleAt = 0f;
        int mine = Mathf.Clamp(Mathf.FloorToInt((seen.x + edge) / slot), 0, n);
        int toward = seen.x > 0f ? -1 : 1;
        // (scripted, from phase 2: the gap moves a hand each cast -- beside the pilot's slot on one side, then the other)
        if (FrostFlight.Declares(ship, "row") && ship.Script.Phase >= EliteScriptRunner.Phase2) toward = ship.Script.Alternate("gaphand", toward) > 0f ? 1 : -1;
        gap = Mathf.Clamp(mine + toward, 0, n);
        if (gap == mine) gap = mine == 0 ? 1 : mine - 1;
    }

    // ... and shown: from SightFrom of the wind-up a sight blinks down the gap's lane
    public override void StepTell(float dt)
    {
        t += dt;
        if (t < TellSeconds * SightFrom) return;
        Vector2 keel = ship.MuzzleWorld(Keel);
        bool on = Mathf.FloorToInt(t / (4f * EliteArt.Tick)) % 2 == 0;
        ship.ShowSight(keel, Deg(LanceAim - keel), SightLength, on, SightWidth);
    }

    public override void BeginAction()
    {
        base.BeginAction();
        next = 0f;
        cast = 0;
        slotsDone = 0;
        lanced = false;
        for (int i = 0; i < slabs.Length; i++) slabs[i] = null;
        int n = Count;
        settleAt = (n - 1) * SlabGap + def.hazardSeconds;
        // the row: lobAhead in front of the pilot once the slabs are out (it rides the board meanwhile)
        row.y = Mathf.Min(ship.AimSeen.y + def.lobAhead + EliteSystem.Scroll * settleAt, Mathf.Min(EliteSystem.ViewTop - .6f, ship.ZoneTop));
        // they all drift the same way: toward the middle from the gap's side
        sideways = (Spot(gap).x > 0f ? -1f : 1f) * def.hazardSpeed;
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        row.y -= EliteSystem.Scroll * dt;   // the row is on the board: it rides it
        int n = Count;
        while (t >= next && slotsDone <= n)
        {
            if (slotsDone != gap)
            {
                int m = cast % 2;
                Vector2 to = Spot(slotsDone);
                var s = Fire(m, Deg(to - ship.MuzzleWorld(m)), 0f, EliteShots.Kind.Slab);
                if (s != null) { s.Glide(to, def.hazardSeconds, sideways); slabs[cast] = s; }
                cast++;
                next += SlabGap;
            }
            slotsDone++;
        }
        Vector2 keel = ship.MuzzleWorld(Keel);
        float deg = Deg(LanceAim - keel);
        if (!lanced)
        {
            // the sight down the gap's lane, blinking fast now: the lance is coming
            bool on = Mathf.FloorToInt(t / (2f * EliteArt.Tick)) % 2 == 0;
            ship.ShowSight(keel, deg, SightLength, on, SightWidth);
        }
        if (!lanced && t >= LanceAt)
        {
            lanced = true;
            ship.ShowSight(Vector2.zero, 0f, 0f, false);
            Fire(Keel, deg, def.shotSpeed);
        }
        return lanced && t >= Mathf.Max(def.actionSeconds, LanceAt + .1f);
    }

    public override void End() { ship.ShowSight(Vector2.zero, 0f, 0f, false); }

    // Its slabs break up with it.
    public override void OnDeath()
    {
        for (int i = 0; i < slabs.Length; i++)
        {
            var s = slabs[i];
            slabs[i] = null;
            if (s == null || !s.Active || s.Owner != ship || s.Kind != EliteShots.Kind.Slab) continue;
            s.Struck();   // (until it breaks)
            if (s.Active) { EliteSystem.Fx.Sparks(s.transform.position, def.ShotColor, 6); s.Recycle(); }
        }
    }
}

// Floe Harrower: the barge. Casts alternate, CastEvery apart (every other cast at its last heart): a FLOE CAST (floe_cast: a staggered
// row of slabs across the board with one gap, then a lance down the gap), and between casts a SKID -- one big ice slab slid out of
// a chute at skidSpeed (faster for every heart lost) straight across the screen toward the far rail, where it glances off ONCE and
// slides back across and out of the bottom. Its whole path (to the rail, and from the rail to the bottom) is drawn as the dotted lane
// from the first frame of the tell, locked there: the slab can be shot to bits (hazardArmour hits) or simply stepped round.
public class FloeBargeAttack : FloeCastAttack
{
    public const int CastEvery = 3, CastEveryLast = 2;
    public const float SkidTell = .85f, LaneMargin = .1f, BounceAhead = 1.2f, SpeedPerHeart = .12f;
    readonly EliteTelegraph skidLane = new EliteTelegraph();
    int casts, chute;
    bool skid;
    Vector2 bounce, bottom, from;
    EliteShot slab;
    public FloeBargeAttack() { Id = "floe_barge"; }

    public bool Skid => skid;
    public int Chute => chute;
    public Vector2 BounceAt => bounce;
    public Vector2 PathEnd => bottom;
    public Vector2 PathFrom => from;
    public EliteShot SkidSlab => slab;
    public EliteTelegraph SkidLane => skidLane;
    public int Casts => casts;
    public float SkidSpeed => def.skidSpeed * (1f + SpeedPerHeart * Mathf.Max(0, def.hearts - ship.ScriptHearts));
    int Every => ship.ScriptHearts <= 1 ? CastEveryLast : CastEvery;
    public override float TellSeconds => skid ? Mathf.Max(EliteDef.MinAimedTell, def.tellSeconds * SkidTell) : base.TellSeconds;
    float SlabRadius => def.hazardSize * .42f;

    // The skid's two legs from a chute at `at`: out to the far rail and, mirrored, down to the bottom of the view.
    void Plan(Vector2 at, Vector2 seen)
    {
        float railX = -Mathf.Sign(ship.Position.x >= 0f ? 1f : -1f) * (EliteSystem.RailEdge - SlabRadius - .02f);
        float y = Mathf.Clamp(seen.y + BounceAhead, EliteSystem.ViewBottom + 1.5f, Mathf.Max(EliteSystem.ViewBottom + 1.6f, at.y - 2.5f));
        bounce = new Vector2(railX, y);
        Vector2 d = (bounce - at).normalized;
        float k = (bounce.y - (EliteSystem.ViewBottom - .5f)) / Mathf.Max(.1f, -d.y);
        bottom = bounce + new Vector2(-d.x, d.y) * k;
        from = at;
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        int c = casts++;
        // (scripted: the step says -- a "skid" beat; unscripted: cast, skid, skid)
        skid = FrostFlight.Declares(ship, "skid") ? FrostFlight.Is(ship.Script.VariantName, "skid") : c % Every != 0;
        slab = null;
        skidLane.Clear();
        if (!skid) return;
        chute = ship.Position.x >= 0f ? 0 : 1;   // the chute on the side it slides toward
        Plan(ship.MuzzleWorld(chute), seen);
        float half = SlabRadius + LaneMargin;
        skidLane.Lane(from, bounce, half);
        skidLane.Lane(bounce, bottom, half);
        skidLane.Ring(bounce, half * 1.6f);
        skidLane.Show(TellSeconds, def.ShotColor, Mathf.Max(1, def.WorldIndex));
    }

    public override void StepTell(float dt)
    {
        if (!skid) { base.StepTell(dt); return; }
        t += dt;
        skidLane.Step(dt);
    }

    public override void Cancel()
    {
        skidLane.End();
        base.Cancel();
    }

    public override void BeginAction()
    {
        if (!skid) { base.BeginAction(); return; }
        t = 0f;
        skidLane.GoLive();
        // straight at the bounce point it drew, from where the chute is now
        Vector2 at = ship.MuzzleWorld(chute);
        Vector2 d = (bounce - at);
        slab = Fire(chute, Deg(d), 0f, EliteShots.Kind.Slab);
        if (slab != null) slab.Skid(d.normalized * SkidSpeed);
    }

    public override bool StepAction(float dt)
    {
        if (!skid) return base.StepAction(dt);
        t += dt;
        return t >= def.actionSeconds * .6f;
    }

    public override void End()
    {
        skidLane.End();
        base.End();
    }

    // Its slabs break up with it.
    public override void OnDeath()
    {
        skidLane.End();
        base.OnDeath();
        var s = slab;
        slab = null;
        if (s != null && s.Active && s.Owner == ship && s.Kind == EliteShots.Kind.Slab)
        {
            s.Struck();
            if (s.Active) { EliteSystem.Fx.Sparks(s.transform.position, def.ShotColor, 6); s.Recycle(); }
        }
    }
}
