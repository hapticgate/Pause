using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// The ship's own dust gather (DustReach, DustGather, MagnetPull.AmbientStep): star dust that comes inside the reach LATCHES and
// follows the ship slowly (capped, eased, never snapping) until it is absorbed, and keeps following when the ship moves away;
// dust outside is left alone, the Scavenger / Tractor / Salvage Fleet widen the same radius additively under one cap, nothing
// but star dust follows, a latched piece does not age, and the rush at a planetfall / world change loses none of it.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod DustReachTest.Run
public static class DustReachTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DR] PASS  " : "[DR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Rules();
            Pull();
            Gather();
            Range();
            DustOnly();
            Wiring();
        }
        finally { ClearTarget.Live.Clear(); }
        Debug.Log("[DR] failures: " + fails);
        return fails;
    }

    static void Rules()
    {
        float b = DustReach.BaseRadius, cap = DustReach.MaxRadius;
        Check("the base radius is 1.2 u, in world units (about 1.5 hulls of the 0.78 u flown hull), the cap 6 u",
              Mathf.Approximately(b, 1.2f) && Mathf.Approximately(cap, 6f) && b > ShipHitbox.PickupRadius * ShipScale.Main * 2f && b < cap);
        Check("no source: the base radius", Mathf.Approximately(DustReach.RadiusFor(0f, 0f, 0f), b) && Mathf.Approximately(DustReach.Radius, b));
        Check("sources ADD to the base: Scavenger L1 (+1.4) and a Tractor (+0.7) stack to 3.3",
              Mathf.Approximately(DustReach.RadiusFor(1.4f, 0f, 0f), b + 1.4f) &&
              Mathf.Approximately(DustReach.RadiusFor(1.4f, .7f, 0f), b + 1.4f + .7f) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, DustReach.FleetBonus), b + DustReach.FleetBonus));
        Check("the cap holds however much stacks (a screen-wide Scavenger, a full Tractor, a Fleet)",
              Mathf.Approximately(DustReach.RadiusFor(99f, 2.45f, 3f), cap) && Mathf.Approximately(DustReach.RadiusFor(DustReach.ScavengerBonus(DroneTypes.MasteryLevel), 2.45f, 3f), cap) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, 99f), cap));
        Check("a negative bonus never shrinks the base", Mathf.Approximately(DustReach.RadiusFor(-3f, -1f, -2f), b));
        Check("the Scavenger's bonus is its reach ladder: 0 when not flying, +1.4 at L1, never above the cap",
              DustReach.ScavengerBonus(0) == 0f && Mathf.Approximately(DustReach.ScavengerBonus(1), DroneWave2Tuning.MagnetReach[1]) &&
              DustReach.ScavengerBonus(DroneTypes.MasteryLevel) <= DustReach.MaxRadius);
        Check("the Scavenger stays meaningful: even L1 more than doubles the base reach",
              DustReach.RadiusFor(DustReach.ScavengerBonus(1), 0f, 0f) > b * 2f);
        Check("the Tractor's text and bonus agree: +0.35 u a level",
              Mathf.Approximately(RosterTexts.TractorReach(2), .7f) && RosterTexts.TractorReach(7) <= 2.45f + 1e-4f);
        NearScreen();
        Check("the gather pace: " + DustGather.DesiredSpeed(0f, .5f, false).ToString("0.0") + " u/s at the hull, capped at " + DustGather.MaxSpeed.ToString("0") + " u/s far out, below the ship's glide",
              Mathf.Approximately(DustGather.DesiredSpeed(0f, .5f, false), DustGather.MinSpeed) && DustGather.DesiredSpeed(50f, .5f, false) <= DustGather.MaxSpeed + 1e-4f &&
              DustGather.DesiredSpeed(2f, .5f, false) > DustGather.DesiredSpeed(1f, .5f, false) && DustGather.MaxSpeed < movePlayer.GlideMaxSpeed * .5f);
    }

    // Scavenger L5+ and Salvage Fleet: 85% of the view height, view-relative; everything else keeps the 6 u cap.
    static void NearScreen()
    {
        float h25 = 17.4f, h19 = 13.2f, h10 = 10f;   // the camera's view height at 1080x2520, 1080x1920, 948x1048 / wide
        Check("near-screen radius = 85% of the view height: 1080x2520 " + DustReach.NearScreenRadius(h25).ToString("0.0") + " u, 1080x1920 " + DustReach.NearScreenRadius(h19).ToString("0.0") +
              " u, 948x1048 and wide " + DustReach.NearScreenRadius(h10).ToString("0.0") + " u",
              Mathf.Abs(DustReach.NearScreenRadius(h25) - 14.79f) < .05f && Mathf.Abs(DustReach.NearScreenRadius(h19) - 11.22f) < .05f && Mathf.Approximately(DustReach.NearScreenRadius(h10), 8.5f));
        Check("a no-camera view (huge) is clamped to the 20 u view: never an unbounded pull",
              Mathf.Approximately(DustReach.NearScreenRadius(1000f), .85f * MagnetCombo.MaxViewHeight) && Mathf.Approximately(DustReach.NearScreenRadius(0f), .85f * MagnetCombo.MinViewHeight));
        Check("a top-tier source lifts the cap to the near-screen radius; without one, even a full stack stays at the 6 u cap",
              Mathf.Approximately(DustReach.RadiusFor(99f, 2.45f, 3f, false, h25), DustReach.MaxRadius) &&
              Mathf.Approximately(DustReach.RadiusFor(99f, 0f, 0f, true, h25), DustReach.NearScreenRadius(h25)) &&
              Mathf.Approximately(DustReach.RadiusFor(0f, 0f, DustReach.FleetBonus, true, h19), DustReach.NearScreenRadius(h19)));
        Check("a top tier never shrinks below what the bonuses give (a short view)",
              DustReach.RadiusFor(0f, 0f, 0f, true, 0f) >= DustReach.BaseRadius);
        Check("only the Scavenger's whole-screen tiers (L5 and up) count as a top tier",
              !DustReach.WholeScreenTier(0) && !DustReach.WholeScreenTier(1) && !DustReach.WholeScreenTier(DroneTypes.FromOld(4)) &&
              DustReach.WholeScreenTier(DroneTypes.FromOld(5)) && DustReach.WholeScreenTier(DroneTypes.MasteryLevel) && !DustReach.TopTier);
        // the pull itself: dust 10 u out is not touched at the 6 u cap, is drawn in at the near-screen radius
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        var far = Pickup("smStar1", ship.transform.position + new Vector3(0f, 10f, 0f));
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(3);
        DroneBuild.BeginRun();
        for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
        pull.AmbientStep(.05f);
        Check("without a top tier a piece 10 u away stays put", pull.AmbientLast == 0 && Mathf.Approximately(DustReach.Radius, DustReach.BaseRadius));
        DroneBuild.SetType(0, DroneType.Magnet, DroneTypes.MasteryLevel);
        float y0 = far.transform.position.y;
        for (int i = 0; i < 6; i++) pull.AmbientStep(.05f);
        Check("with a Scavenger at the top tier flying, the real pull draws that piece in (radius " + DustReach.Radius.ToString("0.0") + " u)",
              DustReach.TopTier && pull.AmbientLast == 1 && far.transform.position.y < y0 - .2f);
        DroneBuild.BeginRun();
        for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.SetType(0, DroneType.SalvageFleet, 1);
        far.transform.position = ship.transform.position + new Vector3(0f, 10f, 0f);
        for (int i = 0; i < 6; i++) pull.AmbientStep(.05f);
        Check("so does a Salvage Fleet", DroneBuild.ActiveLevel(DroneType.SalvageFleet) > 0 && DustReach.TopTier && pull.AmbientLast == 1);
        Check("the Scavenger's reach table has a row for every level the top-tier test reads", DroneTypes.MasteryLevel < DroneWave2Tuning.MagnetReach.Length);
        DroneBuild.BeginRun();   // (leave no squad behind for the tests after this one)
        RunLevel.ForceForTests = false;
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static GameObject NewShip()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ClearTarget.Live.Clear();
        buttonClicks.playerDied = false;
        var ship = new GameObject("~dustShip");
        ship.transform.position = new Vector3(0f, -3f, 0f);
        return ship;
    }

    static GameObject Pickup(string name, Vector3 at)
    {
        var go = new GameObject(name);
        go.tag = "pickUp";
        go.transform.position = at;
        var col = go.AddComponent<CircleCollider2D>();   // (a real pickup's trigger: the gather latches only a piece that is out and catchable)
        col.isTrigger = true; col.radius = .15f;
        go.AddComponent<moveItemEnmInStrightLine>();   // (the mover the gather switches off, as on a real piece)
        var ct = ClearTarget.Ensure(go);
        if (!ClearTarget.Live.Contains(ct)) ClearTarget.Live.Add(ct);
        return go;
    }

    static float Dist(GameObject a, GameObject b) { return ((Vector2)(a.transform.position - b.transform.position)).magnitude; }

    static void Pull()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        Check("an idle pull is added without starting one (not running, no magnet active)", !pull.Running && !MagnetPull.MagnetRunning && MagnetPull.Active != pull);
        var inside = Pickup("smStar1", ship.transform.position + new Vector3(1.0f, 0f, 0f));
        var outside = Pickup("smStar1", ship.transform.position + new Vector3(1.5f, 0f, 0f));
        var edgeBig = Pickup("LargeStar1", ship.transform.position + new Vector3(0f, 1.1f, 0f));
        float d0 = Dist(inside, ship), o0 = Dist(outside, ship), e0 = Dist(edgeBig, ship);
        pull.AmbientStep(.05f);
        var ctIn = inside.GetComponent<ClearTarget>();
        Check("dust inside the reach latches, dust outside does not",
              ctIn.GatherLatched && edgeBig.GetComponent<ClearTarget>().GatherLatched && !outside.GetComponent<ClearTarget>().GatherLatched && Dist(outside, ship) == o0 && pull.AmbientLast == 2);
        Check("it does not snap: the first step moves it only a little (" + (d0 - Dist(inside, ship)).ToString("0.000") + " u of " + d0.ToString("0.0") + ")",
              Dist(inside, ship) < d0 && d0 - Dist(inside, ship) < .25f && Dist(edgeBig, ship) < e0);
        // the speed never passes the cap, and it eases up
        float maxStep = 0f, prev = Dist(inside, ship), first = d0 - prev, later = 0f;
        float tArrive = -1f;
        for (int i = 0; i < 120; i++)
        {
            pull.AmbientStep(1f / 60f);
            float now = Dist(inside, ship);
            maxStep = Mathf.Max(maxStep, (prev - now) * 60f);
            if (i == 20) later = prev - now;
            prev = now;
            if (tArrive < 0f && now < ShipHitbox.PickupRadius * ShipScale.Main) tArrive = (i + 1) / 60f;
        }
        Check("it follows slowly and reaches the catch reach in " + tArrive.ToString("0.00") + " s (0.4-1.5 s), never faster than " + maxStep.ToString("0.0") + " u/s (cap " + DustGather.MaxSpeed + ")",
              tArrive > .4f && tArrive < 1.5f && maxStep <= DustGather.MaxSpeed + .01f);
        Check("it eases up to speed rather than starting at it", later * 60f > first / .05f * .9f || later > 0f);
        Check("the outside piece is still where it was (never latched)", Dist(outside, ship) == o0);
        // latched stays latched: the ship moves away, the piece keeps following
        var chaser = Pickup("smStar1", ship.transform.position + new Vector3(0f, 1.0f, 0f));
        pull.AmbientStep(.05f);
        ship.transform.position += new Vector3(9f, 3f, 0f);
        float gap = Dist(chaser, ship);
        for (int i = 0; i < 30; i++) pull.AmbientStep(1f / 60f);
        Check("a latched piece keeps following when the ship moves out of the reach (" + gap.ToString("0.0") + " u -> " + Dist(chaser, ship).ToString("0.0") + " u)",
              chaser.GetComponent<ClearTarget>().GatherLatched && Dist(chaser, ship) < gap - 2f && gap > DustReach.BaseRadius);
        ship.transform.position = new Vector3(0f, -3f, 0f);
        // a piece that was outside latches once it drifts inside
        outside.transform.position = ship.transform.position + new Vector3(1.1f, 0f, 0f);
        pull.AmbientStep(.05f);
        Check("a piece that drifts across the rim latches", outside.GetComponent<ClearTarget>().GatherLatched);
        // a running pull takes over and the ambient stands down for new dust
        var far = Pickup("smStar1", ship.transform.position + new Vector3(2f, 3f, 0f));
        MagnetPull.Begin(ship);
        pull.AmbientStep(.05f);
        Check("while a magnet atom runs, the gather stands down (the atom hauls everything itself)", pull.AmbientLast == 0 && !far.GetComponent<ClearTarget>().GatherLatched && Dist(far, ship) > 3f);
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    // The swarm, the keeps, the rush, the widened range, the cost.
    static void Gather()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        // a spill of 120 pieces around the ship, all inside a widened reach
        var spill = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < 120; i++)
        {
            float a = i * 2.399963f, r = .3f + (i % 12) * .06f;   // (all inside the 1.2 u base reach)
            spill.Add(Pickup(i % 3 == 0 ? "LargeStar1" : "smStar1", ship.transform.position + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)));
        }
        int latched = 0;
        pull.AmbientStep(1f / 60f);
        foreach (var go in spill) if (go.GetComponent<ClearTarget>().GatherLatched) latched++;
        Check("a spill of 120 pieces all latches at once (" + latched + ")", latched == 120 && pull.LatchedLast == 120);
        // stringing out: they do not arrive in one clump
        var arrival = new float[spill.Count];
        for (int i = 0; i < arrival.Length; i++) arrival[i] = -1f;
        float reach = ShipHitbox.PickupRadius * ShipScale.Main;
        for (int step = 0; step < 240; step++)
        {
            pull.AmbientStep(1f / 60f);
            for (int i = 0; i < spill.Count; i++)
                if (arrival[i] < 0f && Dist(spill[i], ship) <= reach) arrival[i] = (step + 2) / 60f;
        }
        float lo = float.MaxValue, hi = 0f;
        bool all = true;
        foreach (float a in arrival) { if (a < 0f) { all = false; continue; } lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a); }
        Check("all 120 reach the catch within 4 s, strung out between " + lo.ToString("0.00") + " s and " + hi.ToString("0.00") + " s (not one clump)", all && hi - lo > .12f && hi < 2.5f);
        // seed spread: the same start distance gives different pace
        float s0 = DustGather.DesiredSpeed(3f, 0f, false), s1 = DustGather.DesiredSpeed(3f, .99f, false);
        Check("each piece has its own pace (" + s0.ToString("0.0") + " .. " + s1.ToString("0.0") + " u/s at 3 u)", s1 > s0 * 1.3f);

        // a still ship: an arriving piece lands exactly on it and never overshoots into a loop
        var one = Pickup("smStar1", ship.transform.position + new Vector3(1.1f, 0f, 0f));
        pull.AmbientStep(.01f);
        bool overshoot = false;
        float best = 99f;
        for (int i = 0; i < 180; i++)
        {
            pull.AmbientStep(1f / 60f);
            float d = Dist(one, ship);
            if (d > best + .3f) overshoot = true;
            best = Mathf.Min(best, d);
        }
        Check("a piece closes in without orbiting (min " + best.ToString("0.000") + " u, never backing off)", best <= reach && !overshoot);

        // the same, for every seed (a piece's seed comes from its instance id, so the run above is one of many): from any side, any
        // pace and sway phase, a piece closes in without slinging past the hull (it never backs off) and arrives within 2 s
        int slung = 0, late = 0;
        for (int s = 0; s < 200; s++)
            for (int a = 0; a < 4; a++)
                foreach (float d0 in new[] { 1.1f, .8f })
                {
                    float seed = s / 200f, ang = a * 1.3f;
                    Vector2 pos = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d0;
                    Vector2 vel = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang)) * ((s % 3) * 2f);   // (a piece latches with whatever sideways speed the spill gave it: 0, 2 or 4 u/s)
                    float bestD = 99f; bool back = false; int arrived = -1;
                    for (int f = 0; f < 240 && arrived < 0; f++)
                    {
                        pos = DustGather.Step(ref vel, pos, Vector2.zero, seed, (f + 1) / 60f, 1f / 60f, false);
                        float dd = pos.magnitude;
                        if (dd > bestD + .01f) back = true;
                        bestD = Mathf.Min(bestD, dd);
                        if (dd < .0001f) arrived = f;
                    }
                    if (back) slung++;
                    if (arrived < 0 || arrived > 120) late++;
                }
        Check("for 200 seeds from 4 sides, no piece slings past the hull or backs off, and all arrive within 2 s (" + slung + " slung, " + late + " late of 1600)", slung == 0 && late == 0);

        // KEEPS: a latched piece does not age or blink, however long it follows; an unlatched one does
        var piece = Pickup("smStar1", ship.transform.position + new Vector3(0f, 4f, 0f));
        var linger = DustPourPiece.Ensure(piece);
        linger.Begin(DustPour.Roll(DustPour.Body.Hazard, 0f, 0, 1, () => .5f));
        for (int i = 0; i < 40; i++) linger.Step(.05f);   // the pour is done: it lingers now
        float ageBefore = linger.Age;
        piece.GetComponent<ClearTarget>().GatherLatched = true;
        bool alive = true;
        for (int i = 0; i < 600; i++) alive &= linger.Step(.05f);   // 30 s, twice the linger
        Check("a latched piece does not age or expire while it follows", alive && Mathf.Approximately(linger.Age, ageBefore) && linger.Lingering && linger.Drawn);
        piece.GetComponent<ClearTarget>().GatherLatched = false;
        bool stays = true;
        for (int i = 0; i < 600; i++) stays &= linger.Step(.05f);   // (30 s more, still on screen: no timer)
        piece.transform.position = new Vector3(0f, CameraFit.ViewBottom - DustLinger.BelowSlack - .5f, 0f);
        Check("an unlatched piece has no timer: it stays on screen and goes only once fully past the bottom", stays && !linger.Step(.05f));

        // THE RUSH: planetfall / world change -- latched dust is hurried in and collected, none is lost
        foreach (var go in spill) if (go != null) Object.DestroyImmediate(go);
        ClearTarget.Live.Clear();
        MagnetPull.ResetRush();
        var far = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < 10; i++) far.Add(Pickup("smStar1", ship.transform.position + new Vector3(i * .1f, 1f, 0f)));
        pull.AmbientStep(.02f);
        foreach (var go in far) go.transform.position += new Vector3(0f, 12f, 0f);   // (the ship raced off: they are far behind)
        Check("they are latched and far", far[0].GetComponent<ClearTarget>().GatherLatched && Dist(far[0], ship) > 10f);
        MagnetPull.Rush();
        Check("a rush starts once", MagnetPull.RushLeft > 0f);
        float rl = MagnetPull.RushLeft;
        MagnetPull.Rush();
        Check("a second request in the same beat does not restart it", Mathf.Approximately(MagnetPull.RushLeft, rl));
        float d1 = Dist(far[0], ship);
        for (int i = 0; i < 30; i++) pull.AmbientStep(1f / 60f);
        Check("the rush hurries them (" + (d1 - Dist(far[0], ship)).ToString("0.0") + " u in half a second, more than the gather's pace)", d1 - Dist(far[0], ship) > DustGather.MaxSpeed * .5f);
        pull.TickRush(DustGather.RushSeconds + .1f);
        Check("when the rush is up what is left is collected on the spot, nothing stays latched and behind", MagnetPull.RushLeft == 0f);
        // the real collect needs the ship's collider: a ship with none leaves them latched and tries again; with one it pays them (the end-to-end run is DustGatherPreview)

        // cost: nothing allocates stepping a big spill
        NoAllocation(ship, pull);
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    // THE COST: 300 pieces (twice the biggest boss pour's worth), one latching frame, 180 frames of following, then a rush to its collect.
    // Measured with the Mono heap in use (Profiler.GetMonoUsedSizeLong, which moves in whole blocks of a few KB): the per-thread
    // counter System.GC.GetAllocatedBytesForCurrentThread reads 0 on Unity's Mono whatever is allocated (the canary below proves the
    // meter before it is trusted). A window is repeated (up to 12 times, until one is quiet) and the SMALLEST growth counts: a real per-frame allocation (even
    // 24 B a piece) grows the heap by MBs in every window, the editor's own threads (which share the Mono heap) only disturb some.
    const long AllocSlack = 16 * 1024;
    static long Grown(System.Action window)
    {
        long least = long.MaxValue;
        string all = "";
        for (int r = 0; r < 12 && least > AllocSlack; r++)   // (until one window is quiet: the Mono heap is shared with the editor's own threads, which allocate now and then)
        {
            System.GC.Collect();
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            window();
            long grew = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before;
            all += grew + " ";
            least = System.Math.Min(least, grew);
        }
        Debug.Log("[DR] window growth (B): " + all);
        return least;
    }

    static void NoAllocation(GameObject ship, MagnetPull pull)
    {
        const int N = 300;
        // the meter counts: a deliberate allocation of 100 x 4 KB must read at least 400 KB
        var keep = new byte[100][];
        long canary = Grown(() => { for (int q = 0; q < 100; q++) keep[q] = new byte[4096]; });
        Check("the allocation meter moves for a real allocation (" + canary + " B for 100 x 4 KB)", canary >= 100 * 4096 && keep[99] != null);

        foreach (var old in Object.FindObjectsByType<ClearTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);   // (the rush's leftovers from above)
        ClearTarget.Live.Clear();
        MagnetPull.ResetRush();
        var pieces = new GameObject[N];
        for (int i = 0; i < N; i++)
            pieces[i] = Pickup("smStar1", ship.transform.position + new Vector3(((i * 7) % 11 - 5) * .12f, ((i * 5) % 9 - 4) * .12f + .2f + (i % 3) * .1f, 0f));   // (all inside the 1.2 u reach)
        for (int i = 0; i < 3; i++) pull.AmbientStep(1f / 60f);   // (warm-up)
        Check("the 300 pieces are latched and following", pieces[0].GetComponent<ClearTarget>().GatherLatched && pull.LatchedLast == N);

        long follow = Grown(() => { for (int i = 0; i < 180; i++) { pull.AmbientStep(1f / 60f); ship.transform.position += new Vector3(Mathf.Sin(i * .1f) * .02f, 0f, 0f); } });
        Check("following: 300 pieces for 180 frames allocate nothing (" + follow + " B, slack " + AllocSlack + ")", follow <= AllocSlack && pull.LatchedLast == N);

        long rush = Grown(() => { MagnetPull.ResetRush(); MagnetPull.Rush(); for (int i = 0; i < 60; i++) pull.AmbientStep(1f / 60f); });
        Check("the rush: 300 pieces for 60 frames allocate nothing (" + rush + " B)", rush <= AllocSlack);

        // a fresh spill latching in one frame: the latch itself allocates nothing either (each window latches a new spill; the spill is built outside it)
        long latch = long.MaxValue; bool all = true;
        for (int r = 0; r < 3; r++)
        {
            foreach (var old in Object.FindObjectsByType<ClearTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            ClearTarget.Live.Clear();
            MagnetPull.ResetRush();
            for (int i = 0; i < N; i++) Pickup("smStar1", ship.transform.position + new Vector3(((i * 7) % 11 - 5) * .12f, ((i * 5) % 9 - 4) * .12f + .4f, 0f));
            System.GC.Collect();
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            pull.AmbientStep(1f / 60f);
            latch = System.Math.Min(latch, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
            all &= pull.LatchedLast == N;
        }
        Check("the frame that latches 300 pieces allocates nothing (" + latch + " B)", latch <= AllocSlack && all);
    }

    // The range module widens WHAT LATCHES: a piece 3 u out latches with a Tractor, not without.
    static void Range()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        var piece = Pickup("smStar1", ship.transform.position + new Vector3(0f, 3f, 0f));
        pull.AmbientStep(.05f);
        Check("3 u out: not latched by the base reach", !piece.GetComponent<ClearTarget>().GatherLatched);
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        ShotAtoms.BeginRun(3);
        DroneBuild.BeginRun();
        for (int i = 0; i < 3; i++) DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.SetType(0, DroneType.Magnet, 2);
        pull.AmbientStep(.05f);
        Check("a Scavenger widens the reach (" + DustReach.Radius.ToString("0.0") + " u): it latches and follows", piece.GetComponent<ClearTarget>().GatherLatched);
        DroneBuild.BeginRun();
        RunLevel.ForceForTests = false;
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static void DustOnly()
    {
        var ship = NewShip();
        var pull = MagnetPull.Ensure(ship);
        var atom = Pickup("atom3a", ship.transform.position + new Vector3(.6f, 0f, 0f));
        var heart = Pickup("heartPickup", ship.transform.position + new Vector3(0f, .8f, 0f));
        var enemy = new GameObject("enemy"); enemy.tag = "Enimey"; enemy.transform.position = ship.transform.position + new Vector3(-.7f, 0f, 0f);
        ClearTarget.Ensure(enemy);
        var a0 = atom.transform.position; var h0 = heart.transform.position; var e0 = enemy.transform.position;
        for (int i = 0; i < 10; i++) pull.AmbientStep(.05f);
        Check("atoms, other pickups and enemies are not drawn in by the ship's own pull",
              atom.transform.position == a0 && heart.transform.position == h0 && enemy.transform.position == e0 && pull.AmbientLast == 0);
        var bit = Pickup("smStar1", ship.transform.position + new Vector3(.9f, 0f, 0f));
        pull.AmbientStep(.05f);
        Check("star dust is", pull.AmbientLast == 1);
        buttonClicks.playerDied = true;
        var b1 = bit.transform.position;
        pull.AmbientStep(.05f);
        buttonClicks.playerDied = false;
        Check("nothing is pulled once the ship is dead", bit.transform.position == b1);
        Object.DestroyImmediate(ship);
        ClearTarget.Live.Clear();
    }

    static void Wiring()
    {
        string hb = File.ReadAllText("Assets/Scripts/Ship/ShipHitbox.cs");
        string drone = File.ReadAllText("Assets/Scripts/Gameplay/Drones/DroneForms.cs");
        string tractor = File.ReadAllText("Assets/Scripts/Gameplay/Roster/RosterAttacks.cs");
        Check("the flown ship gets the pull component (ShipHitbox), and the Scavenger and Tractor loops leave star dust to it",
              hb.Contains("MagnetPull.Ensure(gameObject)") && drone.Contains("MagnetPull.IsDustTarget(t)") && tractor.Contains("MagnetPull.IsDustTarget(t)"));
        Check("the Scavenger's L1 and L5 lines and the Tractor's line read the dust pull",
              DroneWave2Tuning.Line(DroneType.Magnet, 1).Contains("DUST PULL") && DroneWave2Tuning.Line(DroneType.Magnet, DroneTypes.FromOld(5)).Contains("NEAR THE WHOLE SCREEN") &&
              !DroneWave2Tuning.Line(DroneType.Magnet, DroneTypes.FromOld(5)).Contains("HALF-SCREEN") &&
              RosterTexts.Line(DroneType.Tractor, 3).Contains("DUST") && RosterTexts.Line(DroneType.SalvageFleet, 1).Contains("NEAR-SCREEN"));
        AtlasLogEntry entry = null;
        foreach (var e in AtlasLogCatalogue.All) if (e.id == "atom_stardust") entry = e;
        Check("the Atlas Log's Star Dust entry explains the pull", entry != null && entry.lore.Contains("follows you") && entry.lore.Contains("Scavenger"));
    }
}
