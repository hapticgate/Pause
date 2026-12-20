using UnityEditor.SceneManagement;
using UnityEngine;

// Enemy threat at high power (EnemyTierThreat, DroneHunters, DroneOrbit): tiered enemies fight back, hunters appear only at power, the
// squad flows round the ship. Pure rules first, then a few real enemies.
public static class EnemyThreatTest
{
    static int fails;
    static void Check(string label, bool ok)
    {
        Debug.Log((ok ? "[THREAT] PASS " : "[THREAT] FAIL ") + label);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }
    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        EnemyHp.ForceLegacyForTests = true;   // (this suite tests the legacy hearts; the health bars have EnemyHpBarsTest)
        try { Cap(); FireGate(); Tiers(); Loops(); Hunters(); Shots(); Colours(); Knock(); Orbit(); Live(); Beams(); }
        finally
        {
            HeartTierRun.ForceTier = -1; HeartTierRun.Live = false; RunPower.Override = -1f;
            EnemyTierThreat.LoopOverride = -1; EnemyTierThreat.ClearCache(); EnemyBeams.LoopOverride = -1; EnemyBeams.Roll = () => Random.value; EnemyBeams.ClearCache(); DroneHunters.ResetAll(); DroneOrbit.Reset();
        }
        Debug.Log("[THREAT] failures: " + fails);
        return fails;
    }

    // From loop 2 a share of the flying bullet-shooters fly a beam (EnemyBeams): none on the first pass, a column jet when rolled.
    static void Beams()
    {
        Check("beam share: 0 on the first pass, 35% on loop 2, more each loop, never over 85%",
              EnemyBeams.ShareFor(0) == 0f && Mathf.Abs(EnemyBeams.ShareFor(1) - .35f) < .001f && EnemyBeams.ShareFor(2) > EnemyBeams.ShareFor(1) &&
              EnemyBeams.ShareFor(3) > EnemyBeams.ShareFor(2) && EnemyBeams.ShareFor(20) <= EnemyBeams.MaxShare);
        int eligible = 0; bool shapes = true, kept = true, first = true;
        foreach (var def in EnemyRoster.All)
        {
            var b = EnemyBehaviours.For(def);
            if (!EnemyBeams.Eligible(def, b)) continue;
            eligible++;
            EnemyBeams.Roll = () => .1f;
            EnemyBeams.LoopOverride = 0;
            first &= EnemyBeams.Pick(def, b) == b;
            EnemyBeams.LoopOverride = 1;
            var beam = EnemyBeams.Pick(def, b);
            shapes &= beam != b && beam.attack == EnemyAttack.Jet && !beam.jet.IsCone && beam.IsPilot && beam.tell >= .7f && b.attack != EnemyAttack.Jet;
            EnemyBeams.Roll = () => .9f;
            kept &= EnemyBeams.Pick(def, b) == b;
        }
        EnemyBeams.LoopOverride = -1; EnemyBeams.Roll = () => Random.value;
        Check("there are flying bullet-shooters to turn (" + eligible + ")", eligible > 3);
        Check("first pass: none fly a beam", first);
        Check("loop 2, a won roll: the row flies a straight column beam (a pilot, a tell of at least .7 s), the table row is untouched", shapes);
        Check("loop 2, a lost roll: it keeps its bullets", kept);
    }

    // The squad is capped at six (ten after a LIMIT BREAK, ShipLimitBreak): the constants, a saved or forced count above it, and every recruit / offer.
    static void Cap()
    {
        Check("the squad maximum is 6 (and the colours' starting maximum stays 3); limit broken 5 + 5 = 10",
              DroneSquad.MaxSlots == 6 && DroneSquad.MaxStartingSlots == 3 && DroneSquad.LimitStartingSlots == 5 && DroneSquad.Capacity == 10);
        DroneSquad.BeginRun(12);   // a run, save or tool asking for 12 starting slots
        Check("asking for 12 starting slots clamps to the limit-break starting cap", DroneSquad.Slots == DroneSquad.LimitStartingSlots);
        DroneSquad.SetSlots(12);   // (what a restored squad of 12 would do)
        Check("...whose squad of 12 clamps to 10 slots", DroneSquad.Slots == 10);
        DroneSquad.BeginRun(3);
        DroneSquad.SetSlots(12);
        Check("an unbroken squad of 12 clamps to 6 slots", DroneSquad.Slots == 6);
        Check("the HUD and loadout sizes follow the capacity", ShotAtomHud.MaxLines == 10 + 1 && ShotAtomTuning.MaxDrones == 10 && FloatieTuning.MaxFloaties == 10);
        Check("no recruit past six: a full squad offers none and keeps its size", DroneSquad.AddBossDrone() == -1 && DroneSquad.Slots == 6);
        DroneSquad.BeginRun(1);
    }

    // Fresh power, not a live run: every fire path is exactly master's (all the shared scales are 1, a crystal-free row is the table's own,
    // and a real pilot fires its volleys on the table's schedule).
    static void FireGate()
    {
        PlayerPower.Override = 0f; HeartTierRun.Live = false; EnemyTierThreat.LoopOverride = -1;
        Check("fresh power: the threat and shot-speed scales are 1", Mathf.Approximately(PlayerPower.ThreatScale, 1f) && Mathf.Approximately(PlayerPower.ShotSpeedScale, 1f) && Mathf.Approximately(LoopDifficulty.ShotSpeedScale, 1f));
        float gap = EnemyThreat.VolleyGap * LoopRules.VolleyGapScale(RunLoop.Index) * PortalPressure.VolleyGapScale;
        Check("fresh power: the volley gap is the plain gap (not zero, not scaled)", gap > 0f && Mathf.Approximately(EnemyThreat.Gap, gap));
        Check("fresh power: the shot budget is the plain budget", EnemyThreat.ShotBudget >= EnemyThreat.MaxEnemyShots);
        bool same = true;
        foreach (var def in EnemyRoster.All)
        {
            var b = EnemyBehaviours.For(def);
            if (b == null) continue;
            same &= EnemyTierThreat.Tuned(def, b, 0, 0) == b && EnemyTierThreat.Tuned(def, b, 1, 0) == b;   // red and blue: the table's own row
        }
        Check("fresh power: every red / blue row is the table's own (master's fire rate exactly)", same);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
        cam.tag = "MainCamera"; cam.orthographic = true; cam.orthographicSize = 5f; cam.aspect = .5625f;
        cam.transform.position = new Vector3(0, 0, -10);
        buttonClicks.playerDied = false; startMenu.youAreInTutorial = false; Time.timeScale = 1f;
        EnemyThreat.ForceShooting = true; EnemyThreat.Reset();
        var def2 = EnemyRoster.Find("space_fighter_3");   // Twin Claw: two splayed bolts, an ordinary pilot
        var ship = new GameObject("fireShip").transform; ship.position = new Vector3(0f, -3f, 0f);
        var go = EnemyFactory.Create(def2, new Vector3(0f, CameraFit.ViewTop + 1f, 0f), Quaternion.identity, 1f, true);
        var brain = go.GetComponent<EnemyBrain>();
        brain.TargetOverride = ship;
        for (int i = 0; i < 60 * 14 && brain != null && brain.ShotsFired == 0; i++) { brain.Step(1f / 60f); EliteSystem.Step(1f / 60f); }
        Check("fresh power, not live: an ordinary pilot fires its volley within 14 s (" + (brain != null ? brain.ShotsFired + " shots, " + brain.Windups + " windups, armed " + brain.Armed : "gone") + ")", brain != null && brain.ShotsFired > 0);
        EnemyThreat.ForceShooting = false; EnemyThreat.Reset();
    }

    static void Tiers()
    {
        bool same = true, blueFaster = true, crystalFaster = true, speedUp = true, any = false;
        foreach (var def in EnemyRoster.All)
        {
            var b = EnemyBehaviours.For(def);
            if (b == null || !b.IsPilot || !b.Shoots || b.IsAreaHazard) continue;
            any = true;
            var red = EnemyTierThreat.Tuned(def, b, 0);
            var blue = EnemyTierThreat.Tuned(def, b, 1);
            var cry = EnemyTierThreat.Tuned(def, b, 2);
            same &= red == b && red.cooldown == b.cooldown && red.shotSpeed == b.shotSpeed && red.shotCount == b.shotCount && red.firstDelay == b.firstDelay;
            // one path: the fire rate and shot speed are the shared PlayerPower.ThreatScale in EnemyBrain, so a tier no longer multiplies them here
            blueFaster &= blue.cooldown == red.cooldown && cry.cooldown == red.cooldown && blue.firstDelay == red.firstDelay;
            speedUp &= blue.shotSpeed == red.shotSpeed && cry.shotSpeed == red.shotSpeed;
        }
        Check("there are shooting pilots to tune", any);
        Check("red-only enemies keep their exact table row (same object, same fire rate)", same);
        Check("the tuned row keeps the table's own fire interval (the rate is PlayerPower.ThreatScale, not doubled here)", blueFaster && crystalFaster);
        Check("... and its own shot speed", speedUp);
        Check("table: tier interval / speed multipliers are all x1 (no double application)",
            Mathf.Approximately(EnemyTierThreat.Interval(1), 1f) && Mathf.Approximately(EnemyTierThreat.Interval(2), 1f) &&
            Mathf.Approximately(EnemyTierThreat.Speed(1), 1f) && Mathf.Approximately(EnemyTierThreat.Speed(2), 1f));
        bool capped = true;
        for (int t = 0; t <= 2; t++) capped &= EnemyTierThreat.Interval(t) >= EnemyTierThreat.MinIntervalMul && EnemyTierThreat.Speed(t) <= EnemyTierThreat.MaxSpeedMul;
        Check("loop 1 multipliers are capped", capped);
        var frost = EnemyRoster.Find("frost_fighter_2");   // Icicle: one aimed lance bolt
        var fb = EnemyBehaviours.For(frost);
        var crystal = EnemyTierThreat.Tuned(frost, fb, 2);
        Check("a crystal lone shot becomes a spread pair (one extra shot)", fb.attack == EnemyAttack.Shot && fb.shotCount == 1 && crystal.shotCount == 2 && crystal.shotSpread >= EnemyTierThreat.ExtraSpreadDegrees && EnemyTierThreat.Tuned(frost, fb, 1).shotCount == 1);
        var alien = EnemyRoster.One(1, EnemyRole.Alien);
        var ab = EnemyBehaviours.For(alien);
        var ac = EnemyTierThreat.Tuned(alien, ab, 2);
        Check("a crystal enemy that never shot gets a simple shot (frost alien)", !ab.Attacks && ac.attack == EnemyAttack.Shot && ac.armedChance >= 1f && EnemyTierThreat.Tuned(alien, ab, 1).attack == EnemyAttack.None);
    }

    static void Loops()
    {
        Check("loop 1 factor is 1", Mathf.Approximately(EnemyTierThreat.LoopFactor(0), 1f));
        Check("tier multipliers are x1 on loop 1", Mathf.Approximately(EnemyTierThreat.Interval(2, 0), 1f) && Mathf.Approximately(EnemyTierThreat.Speed(2, 0), 1f));
        Check("later loops are exponentially harder", EnemyTierThreat.LoopFactor(3) > EnemyTierThreat.LoopFactor(2) && EnemyTierThreat.LoopFactor(2) > EnemyTierThreat.LoopFactor(1) && EnemyTierThreat.LoopFactor(1) > 1f);
        bool ok = true, mono = true;
        float lastI = 9f, lastS = 0f;
        for (int loop = 0; loop <= 20; loop++)
        {
            float i = EnemyTierThreat.Interval(2, loop), s = EnemyTierThreat.Speed(2, loop);
            ok &= i >= EnemyTierThreat.LoopMinIntervalMul - 1e-5f && s <= EnemyTierThreat.LoopMaxSpeedMul + 1e-5f;
            mono &= i <= lastI + 1e-5f && s >= lastS - 1e-5f;
            ok &= DroneHunters.TelegraphSeconds(loop) >= .4f - 1e-5f;
            ok &= DroneHunters.MaxAlive(loop) <= DroneHunters.HardMaxAlive;
            ok &= DroneHunters.Share(1f, DroneSquad.MaxSlots, loop) <= DroneHunters.ShareCap + 1e-5f;
            lastI = i; lastS = s;
        }
        Check("at every loop to 20 the interval floor, speed cap, telegraph >= 0.4 s, hunter count and share caps hold", ok);
        Check("the tier multipliers stay x1 at every loop (the loop's pace is LoopDifficulty in EnemyBrain)", mono && Mathf.Approximately(EnemyTierThreat.Interval(2, 20), 1f) && Mathf.Approximately(EnemyTierThreat.Speed(2, 20), 1f));
        Check("at loop 20 the hunter caps are reached exactly", Mathf.Approximately(DroneHunters.TelegraphSeconds(20), .4f) && DroneHunters.MaxAlive(20) == DroneHunters.HardMaxAlive);
        Check("loop 1 hunter numbers are the base ones", DroneHunters.MaxAlive(0) == DroneHunters.BaseMaxAlive && Mathf.Approximately(DroneHunters.TelegraphSeconds(0), DroneHunters.BaseTelegraphSeconds));
        // the ordinary enemy's budget: tiered volleys reserve their extras, so the roster shot budget is still the one ceiling
        EnemyTierThreat.LoopOverride = 20;
        Check("the live enemy shot budget stays under its hard ceiling at loop 20", EnemyThreat.ShotBudget <= Mathf.Max(EnemyThreat.MaxEnemyShots, PortalPressure.ShotCap));
        EnemyTierThreat.LoopOverride = -1;
    }

    static void Hunters()
    {
        Check("no hunters at zero power", DroneHunters.Share(0f, DroneSquad.MaxSlots) == 0f && DroneHunters.Share(DroneHunters.StartPower, DroneSquad.MaxSlots) == 0f);
        bool mono = true, droneMono = true, cap = true;
        float last = 0f;
        for (int i = 0; i <= 100; i++)
        {
            float p = i / 100f, s = DroneHunters.Share(p, 6);
            mono &= s >= last - 1e-6f; last = s;
            cap &= s <= DroneHunters.MaxShare + 1e-5f;
        }
        for (int d = 0; d <= DroneSquad.MaxSlots; d++) droneMono &= DroneHunters.Share(.8f, d + 1) >= DroneHunters.Share(.8f, d) - 1e-6f;
        Check("hunter share grows monotonically with power", mono && last > .1f);
        Check("hunter share grows with the squad", droneMono);
        Check("loop 1 share never passes 20%", cap);
        Check("hunters never pass the alive cap on loop 1", DroneHunters.MaxAlive(0) == 3);
        Check("a diver's telegraph is at least 0.4 s", DroneHunters.MinTelegraphSeconds >= .4f && DroneHunters.TelegraphSeconds(0) >= .4f);
    }

    static void Shots()
    {
        var root = new GameObject("shots").transform;
        var pool = new EliteShots(root);
        int built = pool.All.Count;
        Check("enemy shots are pooled and prewarmed (built up front)", built == EliteShots.MaxShots);
        var def = EnemyRoster.One(0, EnemyRole.Fighter);
        var style = EnemyBehaviours.For(def).ShotStyle;
        for (int i = 0; i < 20; i++) pool.Fire(null, style, EliteShots.Kind.Bolt, Vector2.zero, Vector2.down);
        Check("firing never grows the pool", pool.All.Count == built);
        Object.DestroyImmediate(root.gameObject);
    }

    static void Colours()
    {
        bool clean = true;
        foreach (var def in EnemyRoster.All)
        {
            if (def.world <= 0) continue;
            var b = EnemyBehaviours.For(def);
            if (b == null) continue;
            for (int tier = 0; tier <= 2; tier++)
            {
                var t = EnemyTierThreat.Tuned(def, b, tier);
                clean &= !WorldCue.IsPink(t.ShotStyle.ShotColor);
            }
        }
        Check("no tiered or hunter shot is pink outside Space", clean && !WorldCue.IsPink(EnemyBehaviours.ShotColor(1)) && !WorldCue.IsPink(EnemyBehaviours.ShotColor(6)));
        Check("Space keeps its neon pink", WorldCue.IsPink(EnemyBehaviours.ShotColor(0)));
    }

    static void Knock()
    {
        DroneSquad.BeginRun(2);
        DroneSquad.Activate(0); DroneSquad.Activate(1);
        bool hit = DroneSquad.KnockOut(1, out bool lost);
        Check("a sniper hit on a level-1 drone takes it out of the squad (drone-loss path)", hit && lost && !DroneSquad.IsActive(1) && DroneSquad.IsKnockedOut(1) && DroneSquad.ActiveCount == 1);
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds * .5f);
        Check("it is still gone half way", !DroneSquad.IsActive(1));
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds);
        Check("it comes back through Activate", DroneSquad.IsActive(1) && !DroneSquad.IsKnockedOut(1) && DroneSquad.CoreLevel(1) == 1);
        DroneSquad.CollectCore(DroneMode.Aimed);   // level up the empty / lowest slot
        int slot = 0;
        for (int i = 0; i < 2; i++) if (DroneSquad.CoreLevel(i) > DroneSquad.CoreLevel(slot)) slot = i;
        int before = DroneSquad.CoreLevel(slot);
        bool h2 = DroneSquad.KnockOut(slot, out bool lost2);
        Check("a drone with a levelled core loses one level and stays", before < 2 || (h2 && !lost2 && DroneSquad.CoreLevel(slot) == before - 1 && DroneSquad.IsActive(slot)));
        Check("a hit on an empty slot does nothing", !DroneSquad.KnockOut(5, out bool _));
        DroneSquad.BeginRun(1);
    }

    // The squad's flow (DroneOrbit): one calm tilted lap that hugs the hearts over the front and dips under the hull round the back.
    static void Orbit()
    {
        var e = new Vector2(.45f, .55f);
        float size = e.y * .72f, hearts = 1f;
        var none = new Rect(0, 0, 0, 0);
        bool grows = true, hugs = true, even = true;
        float lastR = 0f;
        for (int n = 1; n <= DroneSquad.Capacity; n++)
        {
            DroneOrbit.Reset();
            int mask = (1 << n) - 1;
            DroneOrbit.Advance(0f, mask, n, e, size, hearts, Vector2.zero, 1f, none);
            float r = DroneOrbit.Rx, clear = DroneOrbit.Clearance(e, size, hearts);
            grows &= r >= lastR - 1e-5f; lastR = r;
            hugs &= r >= clear - 1e-5f && r <= clear * 1.25f;
            for (int i = 0; i < n; i++)
                even &= Mathf.Abs(Mathf.DeltaAngle(DroneOrbit.Phase(i) * Mathf.Rad2Deg, DroneOrbit.PhaseFor(i, n) * Mathf.Rad2Deg)) < 1e-3f;
        }
        Check("drones are evenly spaced round the lap for 1..10", even);
        Check("the lap never shrinks as the squad grows", grows);
        Check("even ten drones (5 dock + 5 run) fly a lap just outside the hearts (at most 1.25x their clearance): close, not a wide ring", hugs);

        DroneOrbit.Reset();
        DroneOrbit.Advance(0f, 7, 3, e, size, hearts, Vector2.zero, 1f, none);
        float a0 = DroneOrbit.Angle;
        DroneOrbit.Advance(1f, 7, 3, e, size, hearts, Vector2.zero, 1f, none);
        float turned = Mathf.Abs(Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, DroneOrbit.Angle * Mathf.Rad2Deg));
        Check("the shared angle advances slowly: a full lap takes " + DroneOrbit.TurnSeconds + " s", Mathf.Abs(turned - 360f / DroneOrbit.TurnSeconds) < .1f);
        int laps = Mathf.RoundToInt(DroneOrbit.TurnSeconds * 10f);
        for (int i = 0; i < laps; i++) DroneOrbit.Advance(.1f, 7, 3, e, size, hearts, Vector2.zero, 1f, none);
        Check("after one lap it is back where it began", Mathf.Abs(Mathf.DeltaAngle((a0 + Mathf.PI * 2f / DroneOrbit.TurnSeconds) * Mathf.Rad2Deg, DroneOrbit.Angle * Mathf.Rad2Deg)) < 1f);

        // a drone leaves: the others ease, not snap, then settle on the new even spacing
        DroneOrbit.Reset();
        DroneOrbit.Advance(0f, 7, 3, e, size, hearts, Vector2.zero, 1f, none);
        float want = DroneOrbit.PhaseFor(1, 2);
        Vector2 before = DroneOrbit.Local(2);
        DroneOrbit.Advance(1f / 60f, 3, 3, e, size, hearts, Vector2.zero, 1f, none);   // slot 2 knocked out
        float jump = Mathf.Abs(Mathf.DeltaAngle(DroneOrbit.PhaseFor(1, 3) * Mathf.Rad2Deg, want * Mathf.Rad2Deg));
        float stepped = Mathf.Abs(Mathf.DeltaAngle(DroneOrbit.PhaseFor(1, 3) * Mathf.Rad2Deg, DroneOrbit.Phase(1) * Mathf.Rad2Deg));
        Check("a leaving drone: the others move toward the new spacing but not instantly", stepped > 0f && stepped < jump);
        for (int i = 0; i < 120; i++) DroneOrbit.Advance(1f / 60f, 3, 3, e, size, hearts, Vector2.zero, 1f, none);
        Check("and settle on the even spacing", Mathf.Abs(Mathf.DeltaAngle(DroneOrbit.Phase(1) * Mathf.Rad2Deg, want * Mathf.Rad2Deg)) < 1f);
        DroneOrbit.Advance(1f / 60f, 15, 4, e, size, hearts, Vector2.zero, 1f, none);
        float step1 = Mathf.Abs(Mathf.DeltaAngle(DroneOrbit.Phase(1) * Mathf.Rad2Deg, DroneOrbit.PhaseFor(1, 4) * Mathf.Rad2Deg));
        Check("a joining drone: the others ease (not at their new place yet)", step1 > .5f);
        // near an edge Clamp keeps a body in view
        DroneOrbit.Reset();
        var view = new Rect(-2f, -4f, 4f, 8f);
        DroneOrbit.Advance(0f, 0xFF, 8, e, size, hearts, new Vector2(1.8f, 0f), 1f, view);
        var c = DroneOrbit.Clamp(new Vector3(5f, 9f, 0f), new Bounds(new Vector3(5f, 9f, 0f), new Vector3(.3f, .3f, 0f)), view);
        Check("a drone body is kept inside the view", c.x <= view.xMax && c.y <= view.yMax);
        DroneOrbit.Reset();
        Flow();
        Edges();
    }

    // Over the front a drone never covers the hull or a heart (centre outside the hull rectangle + half a drone and the hearts' reach +
    // half a drone); round the back it may come in to the hull's edge, never nearer (half of it peeks out from under the hull).
    static bool Placed(Vector2 l, float z, Vector2 e, float size, float hearts)
    {
        bool front = z < 0f || ((Mathf.Abs(l.x) >= e.x + size * .5f - 1e-3f || Mathf.Abs(l.y) >= e.y + size * .5f - 1e-3f) &&
                                (hearts <= 0f || l.magnitude >= hearts + size * .5f - 1e-3f));
        float d = l.magnitude;
        bool back = d >= DroneOrbit.BackFloor(d > 1e-5f ? l / d : Vector2.up, e) - 1e-3f;
        return front && back;
    }

    // A full lap at 60 fps for 1..10 drones and a range of hearts' reaches: every drone goes round the back (under the hull, smaller and
    // dimmer) and comes back over the front, comes in closer than the hearts' reach while it is under, glides without a snap, keeps
    // the front / back rules, never sits on the hull art for most of its lap, and neighbours over the front never touch.
    static void Flow()
    {
        var e = new Vector2(.45f, .55f);
        float size = e.y * .72f;
        bool placed = true, round = true, dips = true, glides = true, offHull = true, apart = true, drawn = true;
        float worstStep = 0f, worstOver = 0f;
        var minZ = new float[DroneSquad.Capacity]; var maxZ = new float[DroneSquad.Capacity]; var nearest = new float[DroneSquad.Capacity];
        var last = new Vector2[DroneSquad.Capacity]; var over = new int[DroneSquad.Capacity];
        foreach (float hearts in new[] { 0f, 1f, 1.4f })
        for (int n = 1; n <= DroneSquad.Capacity; n++)
        {
            DroneOrbit.Reset();
            int mask = (1 << n) - 1;
            DroneOrbit.Advance(0f, mask, n, e, size, hearts, Vector2.zero, 1f, new Rect(0, 0, 0, 0));
            for (int i = 0; i < n; i++) { minZ[i] = 1f; maxZ[i] = -1f; nearest[i] = float.MaxValue; over[i] = 0; last[i] = DroneOrbit.Local(i); }
            int steps = Mathf.RoundToInt(DroneOrbit.TurnSeconds * 60f);
            for (int step = 0; step < steps; step++)
            {
                DroneOrbit.Advance(1f / 60f, mask, n, e, size, hearts, Vector2.zero, 1f, new Rect(0, 0, 0, 0));
                for (int i = 0; i < n; i++)
                {
                    Vector2 l = DroneOrbit.Local(i);
                    float z = DroneOrbit.Depth(i);
                    placed &= Placed(l, z, e, size, hearts);
                    minZ[i] = Mathf.Min(minZ[i], z); maxZ[i] = Mathf.Max(maxZ[i], z);
                    if (z < 0f) nearest[i] = Mathf.Min(nearest[i], l.magnitude);
                    worstStep = Mathf.Max(worstStep, Vector2.Distance(l, last[i])); last[i] = l;
                    if (Mathf.Abs(l.x) < e.x + size * .5f && Mathf.Abs(l.y) < e.y + size * .5f) over[i]++;
                    if (z < -.2f) drawn &= DroneOrbit.DepthScaleOf(i) < 1f && DroneOrbit.Lit(i) < 1f;
                    if (z > .2f) drawn &= DroneOrbit.DepthScaleOf(i) > 1f && Mathf.Approximately(DroneOrbit.Lit(i), 1f);
                    for (int j = i + 1; j < n; j++)
                        if (z >= 0f && DroneOrbit.Depth(j) >= 0f) apart &= Vector2.Distance(l, DroneOrbit.Local(j)) >= size - 1e-3f;
                }
            }
            for (int i = 0; i < n; i++)
            {
                round &= minZ[i] < -.9f && maxZ[i] > .9f;
                dips &= nearest[i] < Mathf.Max(hearts, DroneOrbit.Clearance(e, size, 0f)) * .75f;
                worstOver = Mathf.Max(worstOver, over[i] / (float)steps);
            }
        }
        glides = worstStep < .05f;
        offHull = worstOver < .5f;
        Check("every drone goes round the back (under the hull) and back up over the front each lap", round);
        Check("round the back it dips in close, well inside the hearts' reach (hugging the hull)", dips);
        Check("drawn like the hearts: smaller and dimmer behind, a touch larger in front", drawn);
        Check("over the front no drone covers the hull or a heart; behind, half of it always peeks out (1..10 drones, any hearts)", placed);
        Check("it glides: no drone moves more than .05 in a frame at 60 fps (worst " + worstStep.ToString("0.000") + ")", glides);
        Check("a drone overlaps the hull only on its pass under it, never for most of its lap (worst " + (worstOver * 100f).ToString("0") + "%)", offHull);
        Check("neighbours over the front never touch (1..10 drones)", apart);
        // a wider heart orbit pushes the lap out (the battery feeds the hearts' LIVE reach)
        DroneOrbit.Reset();
        DroneOrbit.Advance(0f, 7, 3, e, size, 0f, Vector2.zero, 1f, new Rect(0, 0, 0, 0));
        float plain = DroneOrbit.Rx;
        DroneOrbit.Reset();
        DroneOrbit.Advance(0f, 7, 3, e, size, 3f, Vector2.zero, 1f, new Rect(0, 0, 0, 0));
        Check("a wider heart orbit widens the lap", DroneOrbit.Rx > plain);
        // no allocations: a lap of ten drones
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long allocated = meter ? TestHarness.AllocatedBytes(() =>
        {
            for (int step = 0; step < 600; step++) DroneOrbit.Advance(1f / 60f, 1023, 10, e, size, 1f, new Vector2(1f, -2f), 1f, new Rect(-2.4f, -4.3f, 4.8f, 8.6f));
        }) : -1;
        Check("ten seconds of a ten-drone flow allocate nothing", meter && allocated == 0);
        DroneOrbit.Reset();
    }

    // The ship hugging either edge, on a narrow cover and a wide screen: every drone, over a full lap, stays inside the view, over the
    // front off the hull and the hearts, behind peeking out from under the hull.
    static void Edges()
    {
        var e = new Vector2(.45f, .55f);
        float size = e.y * .72f, hearts = 1.0f;
        bool ok = true, inView = true;
        // view half width x half height: foldable cover 1080x2520 (ortho 8.7 tall -> 3.7 wide), phone 9:16, a wide 16:9
        foreach (var half in new[] { new Vector2(1.85f, 4.35f), new Vector2(2.4f, 4.3f), new Vector2(3.9f, 2.2f) })
        {
            var view = new Rect(-half.x, -half.y, half.x * 2f, half.y * 2f);
            foreach (float shipX in new[] { -half.x + e.x, 0f, half.x - e.x })
            foreach (float shipY in new[] { -half.y + e.y, 0f, half.y - e.y })
            for (int n = 1; n <= DroneSquad.Capacity; n += 3)
            {
                DroneOrbit.Reset();
                int mask = (1 << n) - 1;
                var ship = new Vector2(shipX, shipY);
                DroneOrbit.Advance(0f, mask, n, e, size, hearts, ship, 1f, view);
                for (int step = 0; step < 140; step++)
                {
                    DroneOrbit.Advance(DroneOrbit.TurnSeconds / 140f, mask, n, e, size, hearts, ship, 1f, view);
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 l = DroneOrbit.Local(i);
                        ok &= Placed(l, DroneOrbit.Depth(i), e, size, hearts);
                        Vector2 w = ship + l;
                        inView &= w.x >= view.xMin + size * .5f - .06f && w.x <= view.xMax - size * .5f + .06f && w.y >= view.yMin + size * .5f - .06f && w.y <= view.yMax - size * .5f + .06f;
                    }
                }
            }
        }
        Check("with the ship at any edge or corner of a narrow, phone or wide view, no drone covers the hull or the hearts over the front", ok);
        Check("and every drone stays inside the view", inView);
        DroneOrbit.Reset();
    }

    static void Live()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
        cam.tag = "MainCamera"; cam.orthographic = true; cam.orthographicSize = 5f; cam.aspect = .5625f;
        cam.transform.position = new Vector3(0, 0, -10);
        buttonClicks.playerDied = false; startMenu.youAreInTutorial = false; Time.timeScale = 1f;
        RunScore.EndRun(RunScore.RunId); RunScore.BeginRun(true, true);
        DroneHunters.ResetAll();

        HeartTierRun.ForceTier = 2;
        RunPower.Override = 0f;
        var fighter = EnemyRoster.One(1, EnemyRole.Fighter);
        var go = EnemyFactory.Create(fighter, Vector3.up * 8f, Quaternion.identity, 1f, true);
        var brain = go.GetComponent<EnemyBrain>();
        Check("a crystal enemy flies a tuned copy of its row", brain != null && brain.Tier == 2 && brain.Behaviour != EnemyBehaviours.For(fighter));
        Check("no hunter is made at zero power", DroneHunters.Alive == 0 && go.GetComponent<DroneHunter>() == null);
        RunPower.Override = 1f; DroneHunters.RollOverride = 0f; HeartTierRun.Live = false;
        var fixture = EnemyFactory.Create(fighter, Vector3.up * 8f, Quaternion.identity, 1f, true);
        Check("a fixture or probe (no live run) never grows hunters, even at full power", DroneHunters.Alive == 0 && fixture.GetComponent<DroneHunter>() == null);
        RunPower.Override = 0f; DroneHunters.RollOverride = -1f;

        HeartTierRun.ForceTier = 1;
        var alien = EnemyFactory.Create(EnemyRoster.One(1, EnemyRole.Alien), Vector3.up * 8f, Quaternion.identity, 1f, true);
        Check("a blue enemy that never shot still does not", !alien.GetComponent<EnemyBrain>().Armed);
        HeartTierRun.ForceTier = 2;
        var alien2 = EnemyFactory.Create(EnemyRoster.One(1, EnemyRole.Alien), Vector3.up * 8f, Quaternion.identity, 1f, true);
        Check("a crystal frost alien is armed with its simple shot", alien2.GetComponent<EnemyBrain>().Armed && alien2.GetComponent<EnemyBrain>().Behaviour.Shoots);

        RunPower.Override = 1f;
        HeartTierRun.Live = true;   // (hunters only appear in a live run)
        DroneHunters.RollOverride = 0f;
        for (int i = 0; i < 10; i++) EnemyFactory.Create(fighter, new Vector3(i * .1f, 8f, 0f), Quaternion.identity, 1f, true);
        Check("hunters appear at full power but never more than the cap", DroneHunters.Alive > 0 && DroneHunters.Alive <= DroneHunters.MaxAlive(0));
        var hunter = Object.FindFirstObjectByType<DroneHunter>();
        Check("a hunter's own brain is switched off (it flies its own script)", hunter != null && !hunter.GetComponent<EnemyBrain>().enabled);
        DroneHunters.ResetAll();
        RunPower.Override = -1f;
    }
}
