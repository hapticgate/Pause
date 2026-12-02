using UnityEngine;

// Frost elites (see FrostElites.cs for the shared rules and FrostFlight): Rimebreaker (icebreaker, hangar): its brain and its ice run.

// Rimebreaker: an icebreaker making RUNS, always inside the view. One run is: rest at the top on a lane, tell (the lane is drawn on the
// board as an ice crack from the first frame), plough straight down the whole board to the bottom of the view (IceRunAttack), then a
// U-TURN: along the bottom to the nearer rail, up the rail and across the top to the next lane, where it rests until the next beat.
// The lanes are fixed columns (token "lane:1" left, "lane:2" centre, "lane:3" right) and the script says which one comes next
// (phase 1: 1, 3, 2). It never prowls, never comes down to the pilot between runs and never leaves the view.
public class IcebreakerBrain : EliteBrain
{
    public enum Stage { Enter, Ready, Run, Return }
    public const float EnterScale = 2.2f, ReturnScale = 2.3f, ReadyWait = .1f, SettleDistance = .25f, LaneSpread = .75f, TurnReach = .9f, RailMargin = .35f;
    public const int Lanes = 3;
    static readonly int[] Order = { 0, 2, 1 };   // the unscripted order: lanes 1, 3, 2
    Stage stage = Stage.Enter;
    int laneIdx, turn;
    float ready, lane, lastLane, railSide = 1f;
    bool tokened;
    public Stage Phase => stage;
    public float Lane => lane;
    public int LaneIndex => laneIdx;
    public float LastLane => lastLane;
    public int Runs { get; private set; }
    public int RunsStarted { get; private set; }
    public int Turn => turn;
    public float RailSide => railSide;

    public IcebreakerBrain() { Id = "icebreaker"; }

    public override float TellScale => 1f;
    public override bool Steadfast => true;
    public override Vector2 JoinFrom => Vector2.up;

    protected override void OnBind() { laneIdx = Order[0]; lane = LaneX(laneIdx); }
    public override void OnJoin() { stage = Stage.Enter; ready = 0f; }
    public override void OnReturn() { stage = Stage.Enter; ready = 0f; }

    // The centre of lane i (0 left .. 2 right).
    public float LaneX(int i) => (Mathf.Clamp(i, 0, Lanes - 1) - 1) * FrostFlight.Edge(def, .5f) * LaneSpread;

    // "lane:1" .. "lane:3"
    public override void OnScriptMove(string token)
    {
        if (token.Length != 6 || token[0] != 'l' || token[4] != ':') return;
        int i = token[5] - '1';
        if (i < 0 || i >= Lanes) return;
        tokened = true;
        laneIdx = i;
        lane = LaneX(i);
    }

    // Where it rests on its lane: the top, as flown (inside the zone and the player's reach).
    public Vector2 ReadyPoint => ship.ClampGoal(ship.ReachGoal(new Vector2(lane, EliteSystem.ViewTop - def.hullRadius - .35f)));

    Vector2 TurnPoint(int i)
    {
        float railX = railSide * FrostFlight.Edge(def, RailMargin);
        if (i == 0) return new Vector2(railX, EliteSystem.ViewBottom + def.hullRadius + .5f);
        return new Vector2(railX, ReadyPoint.y - .8f);
    }

    public override Vector2 Goal(Vector2 seen, float dt)
    {
        Clock += dt;
        switch (stage)
        {
            case Stage.Enter:
            {
                Vector2 rp = ReadyPoint;
                if ((Pos - rp).sqrMagnitude < SettleDistance * SettleDistance) { stage = Stage.Ready; ready = 0f; }
                return rp;
            }
            case Stage.Ready:
            {
                ready += dt;
                Vector2 rp = ReadyPoint;
                // (the next lane came: slide across to it)
                if (Mathf.Abs(Pos.x - rp.x) > .5f) { stage = Stage.Enter; ready = 0f; }
                return rp;
            }
            case Stage.Return:
            {
                // the U-turn: round the bottom corner, up the rail, then over to the lane
                Vector2 wp = TurnPoint(turn);
                if ((Pos - wp).sqrMagnitude < TurnReach * TurnReach)
                {
                    if (turn == 0) turn = 1;
                    else { stage = Stage.Enter; ready = 0f; }
                    wp = TurnPoint(turn);
                }
                return wp;
            }
            default:
                return Pos;
        }
    }

    public override float SpeedScale => stage == Stage.Enter ? EnterScale : stage == Stage.Return ? ReturnScale : 1f;
    public override bool WantsAttack(Vector2 seen) => stage == Stage.Ready && ready >= ReadyWait;
    // prow first: nose down through the whole run, and at the top waiting for it
    public override float? FaceDeg(Vector2 seen) => stage == Stage.Return ? (float?)null : -90f;

    // The attack's callbacks.
    public void RunStarted() { stage = Stage.Run; RunsStarted++; }

    public void RunDone()
    {
        Runs++;
        lastLane = lane;
        // up the rail nearer to where the run ended
        railSide = lane > .1f ? 1f : lane < -.1f ? -1f : ship.Script.Alternate("rail");
        if (!tokened) { laneIdx = Order[(ship.Script.Cycle("lane", Lanes) + 1) % Lanes]; lane = LaneX(laneIdx); }
        turn = 0;
        stage = Stage.Return;
    }
}

// Rimebreaker: an ice run. From the first frame of the tell an ICE-CRACK LANE is drawn down the board from the elite (the lane's
// outline and a zigzag crack down its middle: EliteTelegraph, the dotted telegraph the other themed hazards use), locked where it
// stands. The action ploughs straight down that lane at dashSpeed -- committed, no steering, so a sidestep is all it takes -- through
// the WHOLE board, breaking every rock in the way (no heart lost) down to the bottom of the view; frost shards fly off the prow at the launch
// and off the first MaxPloughShards rocks it breaks, glancing off the rails (shotBounces). Anything else in the lane (an enemy, a
// mine) is a crash and costs it a heart: lure it. The run over, the brain U-turns it up the nearer rail to its next lane (IcebreakerBrain).
public class IceRunAttack : EliteAttack
{
    public const int MaxPloughShards = 3;     // rocks per run that throw shards
    public const float LaneMargin = .12f, CrackHalf = .04f, CrackStep = 1.3f, CrackWiggle = .16f, CheckAhead = 3f, MaxRunSeconds = 7f;
    readonly EliteTelegraph telegraph = new EliteTelegraph();
    int smashed;
    float laneX;
    bool ran;
    public IceRunAttack() { Id = "ice_run"; }
    public override bool HoldsDuringTell => true;
    public override bool DrivesMovement => true;
    public override bool Ploughs => true;
    public override float? FaceDeg => -90f;
    public float LaneX => laneX;
    public int Smashed => smashed;
    public EliteTelegraph Telegraph => telegraph;

    // (straight down its lane; only the first stretch is checked for hazards -- the run is meant to cross the board and rocks do not stop it)
    public override void DashLine(Vector2 seen, bool locked, out Vector2 d, out float reach)
    {
        d = Vector2.down;
        reach = CheckAhead;
    }

    public override void BeginTell(Vector2 seen)
    {
        base.BeginTell(seen);
        ran = false;
        laneX = ship.Position.x;
        dir = Vector2.down;
        aim = new Vector2(laneX, EliteSystem.ViewBottom);
        // the lane and the crack down it, locked on screen for the whole tell
        float top = ship.Position.y - def.hullRadius, bottom = EliteSystem.ViewBottom - .6f;
        telegraph.Clear();
        telegraph.Lane(new Vector2(laneX, top), new Vector2(laneX, bottom), def.hullRadius + LaneMargin);
        Vector2 a = new Vector2(laneX, top);
        for (int i = 1; a.y > bottom + .1f; i++)
        {
            Vector2 b = new Vector2(laneX + (i % 2 == 0 ? -1f : 1f) * CrackWiggle, Mathf.Max(bottom, a.y - CrackStep));
            telegraph.Lane(a, b, CrackHalf);
            a = b;
        }
        telegraph.Show(TellSeconds, def.ShotColor, Mathf.Max(1, def.WorldIndex));
    }

    public override void StepTell(float dt)
    {
        t += dt;
        telegraph.Step(dt);
    }

    public override void Cancel() { telegraph.End(); }

    public override void BeginAction()
    {
        base.BeginAction();
        ran = true;
        telegraph.GoLive();
        smashed = 0;
        ship.Drive(Vector2.down * def.dashSpeed);
        var ib = ship.Brain as IcebreakerBrain;
        if (ib != null) ib.RunStarted();
        // the launch: a shard down-left and one down-right off the prow
        float spread = Mathf.Max(10f, def.shotSpread);
        Fire(0, -90f - spread, def.shotSpeed);
        Fire(0, -90f + spread, def.shotSpeed);
    }

    public override bool StepAction(float dt)
    {
        t += dt;
        ship.Drive(Vector2.down * def.dashSpeed);
        // down to the bottom of the view (it never leaves it: the brain turns it up the rail)
        return ship.Position.y <= FrostFlight.RunEndY(def) || t >= MaxRunSeconds;
    }

    public override void OnPlough(Vector2 at)
    {
        if (smashed++ >= MaxPloughShards) return;
        // the broken rock's ice: two flat shards, out to both rails
        Fire(0, -90f - 70f, def.shotSpeed * .9f);
        Fire(0, -90f + 70f, def.shotSpeed * .9f);
    }

    public override void End()
    {
        telegraph.End();
        var ib = ship.Brain as IcebreakerBrain;
        if (ran && ib != null) ib.RunDone();
        ran = false;
    }

    public override void OnDeath() { telegraph.End(); }
}
