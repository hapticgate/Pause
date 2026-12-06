using UnityEngine;

// THE LOW PASS'S DOGFIGHT (docs/altitude-change.md): while the altitude change's low pass is Hostile, the only air enemies
// are a few of the world's own ELITES, flown dogfight style on top of the ground cannons.
//
//   WHO        the world's existing elites, dealt from the EliteDirector's own deck (every elite of the world before any
//              repeats), each with its own brain and its own attack. An elite already in play when the pass starts joins in.
//   HOW MANY   MaxOnScreen (2) at once, MaxPerPass (4) in a pass. Two is the most that stays readable next to the cannon
//              barrage -- and only one of them may be attacking at a time (below). Four over the 40 s lets a pilot who
//              shoots them down meet a new one about every ten seconds (45 s -> 40 s: 3.6, still four), and keeps the pass's elite score
//              (4 x 100 x the chain, x1.5) a bonus rather than a farm.
//   THE FLOW   IN: from a side, from the top or from behind (below the view, up a flank), off the board and untouchable until
//              it reaches its station; its ground shadow runs in ShadowLead (a beat) before it (EntryShadows).
//              ENGAGE: its own brain flies it and its own attack fires, as in any elite fight.
//              BREAK OFF: after its attack (or EngageSeconds without one) it makes a diving pass across the view and out
//              (EliteShip.BreakOff: untouchable like any hiding elite), loops round out of sight for LoopSeconds, and
//              RE-ENGAGES from another edge, shadow first.
//   TURNS      the cannons and the elites take turns: after a volley has landed the cannons wait EliteTurnSeconds while an
//              elite is in the fight (GroundCannonTuning), so the elites get their attacks in between volleys; and once an
//              elite has attacked, the next threat is a volley (CannonsTurn), so lingering elite fire never starves the cannons.
//   FAIRNESS   one committed threat at a time. An elite may START an attack only when no cannon is charging and no shell is
//              in the air, no other elite is attacking, and BreatherSeconds have passed since the last threat ended
//              (MayAttack); a cannon may charge only when no elite is attacking and no elite shot or hazard is live
//              (AllowsCannon). So a cannon volley and an elite's attack never overlap: each is dodged on its own, by its own
//              telegraph, and they cannot combine into a spot with no way out.
//   THE DRIP   in the GRAVITY RUN (GravityRun.ElitesHeld) the allowance is no ceiling: past MaxPerPass a new elite drips in
//              GravityRunTuning.EliteDripSeconds after the last one is gone, at most EliteDripOnScreen on the board (Dripping).
//   THE END    at the wind-down (and when a low boss world's boss comes out of the ground) every dogfight elite LEAVES
//              QUIETLY: it breaks off for good -- no escape penalty, no reward.
//
// Ticked by the EliteDirector (its own spawning stands still for the pass). Scaled time only: a PAUSE holds all of it.
public static class EliteDogfight
{
    public const int MaxOnScreen = 2, MaxPerPass = 4;
    public const float FirstEntrySeconds = 1.2f;     // the first elite's shadow, after the pass turns hostile
    public const float SecondEntrySeconds = 6.5f;    // the second's
    public const float ReplaceSeconds = 3.5f;        // after one is shot down, before the next is called in
    public const float EngageSeconds = 5.5f;         // on the board without attacking: it breaks off anyway
    public const float BreakDelaySeconds = .45f;     // after its attack ends
    public const float EntryBreathSeconds = .7f;     // on the board before it may attack (an ordinary elite waits 2 s)
    public const float LoopSeconds = 1.3f;           // out of sight between a break-off and its shadow coming back
    public const float BreatherSeconds = GroundCannonTuning.BreatherSeconds;
    public const float EntrySpeedScale = EliteShip.HideSpeedScale;   // it comes in at the hide's speed

    class Slot
    {
        public EliteShip ship;
        public float engaged;       // seconds on the board since it last came in
        public bool attacked;       // it has attacked since it came in
        public float sinceAttack;   // seconds since that attack ended
        public int lastSide = -1;
    }

    static readonly Slot[] slots = { new Slot(), new Slot() };
    static readonly System.Random rng = new System.Random(4711);
    static float clock, nextEntry, sinceEliteThreat = 99f, sinceCannon = 99f;
    static int entered;
    static bool wasHostile;

    public static int Entered => entered;
    public static int Drips { get; private set; }         // elites called in past the allowance by the gravity run's drip (tests)
    // Past the pass's allowance in the gravity run's hold: the drip calls elites in, slowly, one at a time.
    public static bool Dripping => entered >= MaxPerPass && GravityRun.ElitesHeld && GravityRunTuning.EliteDrip;
    // (its own seeded roll, fresh each pass: the drip never shifts the entries' sides drawn from `rng`)
    static System.Random dripRng = new System.Random(1302);
    static float DripGap() { var r = GravityRunTuning.EliteDripSeconds; return r.x + (float)dripRng.NextDouble() * (r.y - r.x); }
    public static int Entries { get; private set; }      // ways in so far, first entries and re-engagements (each casts a shadow)
    public static int Overlaps { get; private set; }     // frames a cannon threat and an elite attack were both live (must stay 0)
    public static float ShadowLead => EntryShadows.Lead;
    // Tests: is a cannon busy (instead of GroundCannons.Busy).
    public static System.Func<bool> CannonBusyOverride;

    static bool CannonBusy => CannonBusyOverride != null ? CannonBusyOverride() : GroundCannons.Busy;

    public static int Alive
    {
        get
        {
            int n = 0;
            var live = EliteShip.Live;
            for (int i = 0; i < live.Count; i++) if (live[i] != null && live[i].Dogfight && live[i].State != EliteState.Dead) n++;
            return n;
        }
    }

    // TURNS: once an elite has started an attack, the next threat is a cannon volley (when a cannon stands ready) -- so the
    // cannons are never starved by elites whose fire lingers, and the pass alternates: volley, attack, volley, attack.
    public static bool CannonsTurn { get; private set; }
    public static void OnVolley() { CannonsTurn = false; }

    // An elite is committed to an attack (telling or acting), or its shots / hazards are still live.
    public static bool EliteThreat
    {
        get
        {
            var live = EliteShip.Live;
            for (int i = 0; i < live.Count; i++)
                if (live[i] != null && live[i].State == EliteState.Attack) return true;
            var shots = EliteSystem.ShotsIfAny;
            if (shots != null && shots.ActiveCount > 0) return true;
            return AttackHazard.ActiveCount > 0;   // (telling or live: a themed hazard that is still warning counts too)
        }
    }

    // May a cannon start charging? Not while an elite is attacking or its fire is still in the air, nor right after.
    public static bool AllowsCannon => !EliteThreat && sinceEliteThreat >= BreatherSeconds;

    // May this dogfight elite start its attack? Not while a cannon is charging or a shell is in the air, nor right after;
    // and one elite at a time.
    public static bool MayAttack(EliteShip ship)
    {
        if (ship == null || ship.Leaving) return false;
        if (CannonBusy || sinceCannon < BreatherSeconds) return false;
        if (CannonsTurn && GroundCannons.HasReadyCannon) return false;     // (an elite has had its attack: the next threat is a volley)
        var live = EliteShip.Live;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && live[i] != ship && live[i].State == EliteState.Attack) return false;
        return true;
    }

    // May the pass bring elites in at all? (The director's own "boss soon" rule does not apply: on a low boss world the
    // dogfight runs through the boss warning, until the boss comes out of the ground.)
    public static System.Func<int, bool> EligibleOverride;   // tests
    public static bool Eligible(int world)
    {
        if (EligibleOverride != null) return EligibleOverride(world);
        if (EliteDirector.Disabled || world < 0 || startMenu.youAreInTutorial) return false;
        if (!FirstFlightRamp.Allows(FirstFlightRamp.Held.Elite)) return false;
        return EliteCatalog.WorldHasElites(world);
    }

    // One tick of the director's clock. True: the pass owns the elites right now (the director does nothing else).
    public static bool Tick(EliteDirector director, int world, float dt)
    {
        bool hostile = AltitudeChange.Hostile && Eligible(world);
        // the two clocks the fairness rule reads
        bool eliteThreat = EliteThreat, cannon = CannonBusy;
        sinceEliteThreat = eliteThreat ? 0f : sinceEliteThreat + dt;
        sinceCannon = cannon ? 0f : sinceCannon + dt;
        bool attackStarted = AnyAttackStartedNow();
        if (cannon && attackStarted) Overlaps++;
        if (attackStarted) CannonsTurn = true;
        if (!hostile) CannonsTurn = false;

        var live = EliteShip.Live;
        // THE PULL (GravityRun): no elite takes or deals damage while the ship is pulled down -- any on the board flees
        if (GravityRun.Pulling)
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] != null && !live[i].Leaving && live[i].State != EliteState.Dead) { live[i].JoinDogfight(); live[i].LeaveQuietly(); }
        if (!hostile)
        {
            // the pass is winding down (or never was): its elites go home, quietly
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] != null && live[i].Dogfight && !live[i].Leaving) live[i].LeaveQuietly();
            if (wasHostile) { wasHostile = false; foreach (var s in slots) { s.ship = null; } }
            return AltitudeChange.SuspendsSpawning || Alive > 0;
        }
        if (!wasHostile)
        {
            wasHostile = true;
            clock = 0f; entered = 0;
            nextEntry = FirstEntrySeconds;
            dripRng = new System.Random(1302);
        }
        clock += dt;

        // an elite already here (it took off before the dive) joins the dogfight as it is
        for (int i = 0; i < live.Count; i++)
        {
            var e = live[i];
            if (e == null || e.Dogfight || !e.InPlay) continue;
            e.JoinDogfight();
            Adopt(e);
            entered++;
        }

        int alive = 0;
        foreach (var s in slots)
        {
            if (s.ship == null || s.ship.State == EliteState.Dead)
            {
                if (s.ship != null) { s.ship = null; nextEntry = Mathf.Max(nextEntry, clock + (Dripping ? DripGap() : ReplaceSeconds)); }   // shot down (or gone)
                continue;
            }
            alive++;
            Fly(s, dt);
        }
        bool drip = Dripping;
        if (alive < (drip ? GravityRunTuning.EliteDripOnScreen : MaxOnScreen) && (entered < MaxPerPass || drip) && clock >= nextEntry && director != null)
        {
            if (CallIn(director, world))
            {
                if (drip) Drips++;
                nextEntry = Dripping ? clock + DripGap() : entered == 1 ? Mathf.Max(SecondEntrySeconds, clock + 2f) : clock + ReplaceSeconds;
            }
            else nextEntry = clock + 1f;
        }
        return true;
    }

    // A LOW BOSS world's denied climb (AltitudeChange, on the lock): the dogfight does not stand down for it any more, so the
    // pass's allowance starts afresh here -- a new wave comes in for the 15 s down low before the boss, as it did when the
    // beat used to break the pass off and re-engage it. Those already on the board stay.
    public static int SecondWaves { get; private set; }
    public static void SecondWave()
    {
        SecondWaves++;
        entered = Mathf.Min(entered, Alive);
        nextEntry = Mathf.Min(nextEntry, clock + FirstEntrySeconds);
    }

    static int lastAttackers;
    static bool AnyAttackStartedNow()
    {
        int n = 0;
        var live = EliteShip.Live;
        for (int i = 0; i < live.Count; i++) if (live[i] != null && live[i].Dogfight && live[i].Telling) n++;
        bool started = n > lastAttackers;
        lastAttackers = n;
        return started;
    }

    static void Adopt(EliteShip e)
    {
        foreach (var s in slots)
            if (s.ship == null || s.ship.State == EliteState.Dead) { s.ship = e; s.engaged = 0f; s.attacked = false; s.sinceAttack = 0f; s.lastSide = -1; return; }
    }

    // On the board: when it has had its attack (or its time), it breaks off across the view.
    static void Fly(Slot s, float dt)
    {
        var e = s.ship;
        if (e.State == EliteState.Hide || e.State == EliteState.Retreat) { s.engaged = 0f; s.attacked = false; s.sinceAttack = 0f; return; }
        if (s.engaged <= 0f)
        {
            // just on the board: a dogfight is quick -- it may attack after a short breath, not the usual long one
            e.EscapeLeft = Mathf.Min(e.EscapeLeft, EntryBreathSeconds);
            e.AttackCooldown = Mathf.Min(e.AttackCooldown, EntryBreathSeconds);
        }
        s.engaged += dt;
        if (e.State == EliteState.Attack) { s.attacked = true; s.sinceAttack = 0f; return; }
        if (e.State != EliteState.Follow) return;
        if (e.RushHeld) { s.attacked = false; s.sinceAttack = 0f; return; }   // (the gravity run: it holds the board, in the guns' reach)
        if (s.attacked) s.sinceAttack += dt;
        bool due = s.attacked ? s.sinceAttack >= BreakDelaySeconds : s.engaged >= EngageSeconds;
        if (!due) return;
        // out by the side ACROSS the pilot from it: the pass goes over the pilot's head
        var p = EliteSystem.Player;
        float px = p != null ? p.position.x : 0f;
        int side = e.Position.x <= px ? 1 : 0;
        if (e.BreakOff(side, LoopSeconds + ShadowLead)) { s.lastSide = side; s.engaged = 0f; s.attacked = false; s.sinceAttack = 0f; }
    }

    static bool CallIn(EliteDirector director, int world)
    {
        var def = director.NextDef(world);
        if (def == null) return false;
        Vector2 from, to;
        int side = Plan(def, -1, out from, out to);
        float lead = ShadowLead;
        var e = director.SpawnDogfight(world, from, to, lead, def);
        if (e == null) return false;
        entered++;
        Adopt(e);
        foreach (var s in slots) if (s.ship == e) s.lastSide = side;
        Shadow(e, from, to, lead);
        return true;
    }

    // Where a hiding dogfight elite comes back in (EliteShip.StepHide, a beat before it does).
    public static void PlanReentry(EliteShip ship, out Vector2 from, out Vector2 to)
    {
        int last = -1;
        foreach (var s in slots) if (s.ship == ship) last = s.lastSide;
        int side = Plan(ship.Def, last, out from, out to);
        foreach (var s in slots) if (s.ship == ship) s.lastSide = side;
    }

    public static void CastShadow(EliteShip ship, Vector2 from, Vector2 to, float lead) { Shadow(ship, from, to, lead); }

    static void Shadow(EliteShip e, Vector2 from, Vector2 to, float lead)
    {
        Entries++;
        float speed = Mathf.Max(.5f, e.Def.speed * EntrySpeedScale);
        var hull = e.Hull;
        EntryShadows.CastFor(hull != null ? hull.sprite : null, from, to, lead, Vector2.Distance(from, to) / speed, e.Def.cellWorldSize);
    }

    // A way in: 0 from the left, 1 from the right, 2 from the top, 3 from behind (below the view, up a flank). Never the same
    // way twice running; never up the flank the pilot is on.
    public static int Plan(EliteDef def, int notSide, out Vector2 from, out Vector2 to)
    {
        var p = EliteSystem.Player;
        Vector2 pilot = p != null ? (Vector2)p.position : new Vector2(0f, -3.2f);
        float r = def.hullRadius, cell = def.cellWorldSize;
        float edge = Mathf.Max(.6f, EliteSystem.RailEdge - r - .6f);
        float half = Mathf.Max(EliteSystem.RailEdge, EliteSystem.ViewHalfWidth) + cell * .7f;
        float top = EliteSystem.ViewTop, bottom = EliteSystem.ViewBottom;
        float stationY = Mathf.Min(Mathf.Lerp(bottom, top, .62f), FightZone.Top(FightZone.HalfOf(def)));
        int side = rng.Next(4);
        if (side == notSide) side = (side + 1 + rng.Next(3)) % 4;
        switch (side)
        {
            case 0: from = new Vector2(-half, stationY + .6f); to = new Vector2(-edge, stationY); break;
            case 1: from = new Vector2(half, stationY + .6f); to = new Vector2(edge, stationY); break;
            case 2:
            {
                float x = Mathf.Clamp(pilot.x + (rng.Next(2) == 0 ? -1.2f : 1.2f), -edge, edge);
                from = new Vector2(x, top + cell * .7f); to = new Vector2(x, Mathf.Min(top - r - 1.2f, stationY + 1f));
                break;
            }
            default:
            {
                // from behind: up the flank away from the pilot, to a station above
                float sx = pilot.x > 0f ? -1f : 1f;
                from = new Vector2(sx * edge, bottom - cell * .7f); to = new Vector2(sx * edge, stationY);
                break;
            }
        }
        return side;
    }

    public static void Reset()
    {
        foreach (var s in slots) { s.ship = null; s.engaged = 0f; s.attacked = false; s.sinceAttack = 0f; s.lastSide = -1; }
        clock = 0f; nextEntry = 0f; entered = 0; wasHostile = false;
        sinceEliteThreat = sinceCannon = 99f;
        lastAttackers = 0;
        CannonsTurn = false;
    }

    public static void ResetCounters() { Entries = 0; Overlaps = 0; Drips = 0; }
}
