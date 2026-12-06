using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE GRAVITY RUN (docs/altitude-change.md, "The gravity run"): the low section from the pull to the boss approach, judged
// from outside -- by the board as a pilot meets it, not by the code's own flags.
//
//   Elites      a GUNNER (the stock drone guns, straight-up fire, lining up under the nearest elite) flies the whole pass:
//               after the pull every dogfight elite is on the board and inside the guns' reach for all but its way in, and
//               each one dies to the guns within KillBound seconds of reaching the board -- none leaves alive at the wind-down.
//   The pull    during the dive no elite takes a hit (guns, a pause jump, a ram) or starts an attack: it flees, immune.
//   Rewards     3x star dust, 2x atoms of every kind, the faster guns: on exactly while the section runs, off at the boss
//               approach (the wind-down; on a low boss world the denied climb's "ASCENDING"), sampled frame by frame.
//   Clouds      the cloud cover (measured from the drawn banks and wisps: alpha x inked pixels x on-screen area) rises
//               monotonically from nothing to full over >= 1 s BEFORE the first swallowed frame, and the swallow starts only
//               once it is up.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod GravityRunTest.Run
public static class GravityRunTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[GRAVITYRUN] PASS  " : "[GRAVITYRUN] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const float Speed = .6f;
    const float GunnerSpeed = 5.5f;          // a pilot lining up under an elite (the ship flies 7 u/s free)
    const int Guns = 2;                      // a stock squad: two drone guns, firing straight up
    const float KillBound = 15f;
    const float TelegraphSlack = 1f;          // degrees between the barrel's last glint frame and the shot             // seconds from reaching the board to dead, at most, for every elite
    const float ReachShare = .95f;           // share of its time since reaching the board an elite is hittable and in reach
    static readonly string[] Worlds = { "Ember", "Frost", "Tide" };

    static float clock, secondsLeft;
    static bool live, forceClimb, bossNear, bossRunning;
    static Transform pilot;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        try
        {
            AltitudeTuning.Enabled = true;
            AltitudeSpeed.Enabled = false;
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
            AltitudeChange.BannerOverride = s => { };
            Elites("Ember");
            if (TestHarness.FullLane) { Elites("Frost"); Elites("Storm"); }
            Elites("Tide");
            PullImmunity("Ember");
            EliteDrip("Ember");
            EntryWeather("Ember");
            EntryWeather("Frost");
            CloudRamp("Ember");
            CloudRamp("Storm");
            Rewards("Ember");
            Rewards("Tide");
            RushGunWindow("Ember");
            foreach (var d in GroundCannonTuning.All) if (d.index == 4) CannonVariety(d);
            CannonFamily();
            Turrets("Ember");
            Turrets("Tide");
        }
        finally
        {
            AltitudeChange.InputOverride = null;
            AltitudeSpeed.Enabled = true;
            AltitudeChange.BannerOverride = null;
            EliteDogfight.EligibleOverride = null; EliteDogfight.CannonBusyOverride = null;
            EliteDirector.WorldOverride = -1;
            EliteSystem.PlayerOverride = null;
            AltitudeChange.Reset();
            EliteSystem.Clear();
            FloatieBullets.ReleaseAll();
            AltitudeTuning.Enabled = savedEnabled;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[GRAVITYRUN] failures: " + fails);
        return fails;
    }


    // ------------------------------------------------------------------ the scene --

    static WorldBackdrop Fresh(string world, int w = 1080, int h = 2400)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        FloatieBullets.ReleaseAll();
        live = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = Speed;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        var vars = BackdropVariants.For(world);
        vars.Reset();
        vars.Seed(23);
        vars.Force = 1;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = w / (float)h;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, w, h);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, 160f - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, 160f - clock);
            each?.Invoke();
        }
    }

    static int WorldIndex(string world)
    {
        for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) return i;
        return -1;
    }

    // ------------------------------------------------------------------ the gunner --

    static readonly float[] gunWait = new float[Guns];

    // One frame of the stock guns: each fires straight up from its mount when its cooldown (FloatieTuning.Cooldown: the
    // rush's faster fire included) is up; every bullet in the air flies.
    static void Guns_(float dt)
    {
        for (int g = 0; g < Guns; g++)
        {
            gunWait[g] -= dt;
            if (gunWait[g] > 0f) continue;
            gunWait[g] = FloatieTuning.Cooldown(g, 1, false);
            var b = FloatieBullets.Take();
            if (b == null) continue;
            Vector3 at = pilot.position + new Vector3(g == 0 ? -.22f : .22f, .45f, 0f);
            b.Launch(null, 0, at, Vector3.up, Color.white, default(FloatieAim.Pick));
        }
        var all = FloatieBullets.All;
        for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].Active) all[i].Tick(dt);
    }

    static EliteShip Nearest()
    {
        EliteShip best = null;
        float bd = float.MaxValue;
        var live = EliteShip.Live;
        for (int i = 0; i < live.Count; i++)
        {
            var e = live[i];
            // (the gunner lines up on what it can hit: an elite on the board with a live collider, not one leaving)
            if (e == null || e.State == EliteState.Dead || !e.InPlay || e.Leaving || e.Collider == null || !e.Collider.enabled) continue;
            float d = Mathf.Abs(e.Position.x - pilot.position.x);
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    // In the guns' reach: on the board, a live collider and target, inside the view, above the guns and under the HUD band.
    static bool InReach(EliteShip e)
    {
        if (e == null || e.State == EliteState.Dead || !e.InPlay || e.Collider == null || !e.Collider.enabled) return false;
        if (e.gameObject.tag != "Enimey") return false;
        var view = ShipTargets.View(0f);
        Vector2 p = e.Position;
        // (and, down low, no higher than the reach it is held under: EliteShip.RushReachTop)
        return view.Contains(p) && p.y > pilot.position.y + .5f && (!GravityRun.ElitesHeld || p.y <= EliteShip.RushReachTop + .35f);
    }

    class Track { public float firstOn = -1f, died = -1f, inPlay, reach, under; public bool leftAlive, inRun; public string key, note; public int q0 = -1; }

    // AFTER THE PULL every dogfight elite is within gun reach and dies to the guns within KillBound.
    static void Elites(string world)
    {
        var wb = Fresh(world);
        int wi = WorldIndex(world);
        EliteDirector.WorldOverride = wi;
        EliteDogfight.EligibleOverride = w => w == wi;
        EliteDogfight.ResetCounters();
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, false, false);
        Random.InitState(977);
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        for (int g = 0; g < Guns; g++) gunWait[g] = g * .5f;
        var tracks = new Dictionary<EliteShip, Track>();
        float t = 0f, sectionEnd = -1f;
        bool hostileSeen = false;
        var patternsFired = new HashSet<CannonPattern>();
        int lastVolleys = GroundCannons.Volleys;
        int telegraphs = 0, telegraphOff = 0; float worstTelegraph = 0f;
        System.Array.Clear(GroundCannons.FramesShown, 0, GroundCannons.FramesShown.Length);
        int wreckedBefore = GroundCannons.CannonsWrecked, smokesBefore = GroundCannons.FireSmokes;
        System.Action each = () =>
        {
            t += Dt;
            if (GroundCannons.Volleys != lastVolleys)
            {
                lastVolleys = GroundCannons.Volleys;
                if (GroundCannons.Volley.Def != null) patternsFired.Add(GroundCannons.Volley.Def.pattern);
                // THE TELL IS THE SHOT: the barrel that glinted is the barrel the salvo left along
                float off = Mathf.Abs(Mathf.DeltaAngle(GroundCannons.GlintHeadingAtFire, GroundCannons.LastHeading));
                telegraphs++; worstTelegraph = Mathf.Max(worstTelegraph, off);
                if (off > TelegraphSlack) telegraphOff++;
            }
            director.Tick(Dt);
            EliteSystem.Step(Dt);
            var target = Nearest();
            Vector3 p = pilot.position;
            if (target != null) p.x = Mathf.MoveTowards(p.x, target.Position.x, GunnerSpeed * Dt);
            pilot.position = p;
            Guns_(Dt);
            // the section: the gravity run's hold down low (the pull to the boss approach)
            bool hostile = GravityRun.ElitesHeld;
            hostileSeen |= hostile;
            if (hostileSeen && !hostile && sectionEnd < 0f) sectionEnd = t;
            var ships = EliteShip.Live;
            for (int i = 0; i < ships.Count; i++)
            {
                var e = ships[i];
                if (e == null || !e.Dogfight) continue;
                Track tr;
                if (!tracks.TryGetValue(e, out tr)) { tr = new Track { key = e.Def.key }; tracks[e] = tr; }
                if (tr.firstOn < 0f && e.InPlay && e.Collider.enabled) { tr.firstOn = t; tr.inRun = hostile; }
                if (tr.firstOn >= 0f && hostile)
                {
                    if (tr.q0 < 0) tr.q0 = e.QuartersLeft;
                    if (Mathf.Abs(e.Position.x - pilot.position.x) < .4f) tr.under += Dt;
                    var chased = Nearest();
                    tr.note = "chasing " + (chased == null ? "none" : chased.Def.key + (chased.Leaving ? "(leaving)" : "")) + "; " + e.State + " at " + e.Position.x.ToString("0.0") + "," + e.Position.y.ToString("0.0") + " quarters " + tr.q0 + "->" + e.QuartersLeft + " tag " + e.gameObject.tag + " col " + (e.Collider != null && e.Collider.enabled) + " pilot under " + tr.under.ToString("0.0") + " s, pilot x " + pilot.position.x.ToString("0.0") + ", held " + e.RushHeld + ", reach top " + EliteShip.RushReachTop.ToString("0.0") + ", view top " + EliteSystem.ViewTop.ToString("0.0") + ", zone top " + e.ZoneTop.ToString("0.0");
                    tr.inPlay += Dt;
                    if (InReach(e)) tr.reach += Dt;
                }
            }
            foreach (var kv in tracks)
            {
                var tr = kv.Value;
                if (tr.died >= 0f || tr.leftAlive) continue;
                var e = kv.Key;
                if (e == null || e.State == EliteState.Dead)
                {
                    tr.died = t;
                    if (e != null && e.Leaving) { tr.leftAlive = true; tr.died = -1f; }
                }
            }
        };
        int killsBefore = EliteShip.Kills;
        var prevDied = EliteShip.Died;
        EliteShip.Died = (e, c, b) => { prevDied?.Invoke(e, c, b); OnDied(e, c, b); };
        try
        {
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f, each);
            float hostileFor = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
            if (AltitudeTuning.LowBoss(world)) hostileFor = 160f - AltitudeTuning.LowBossAttemptLead - AltitudeTuning.WindDownSeconds - clock - .1f;
            StepLive(wb, hostileFor + AltitudeTuning.WindDownSeconds + .5f, each);
        }
        finally { EliteShip.Died = prevDied; }

        int met = 0, killed = 0, survived = 0, slow = 0, after = 0, late = 0;
        if (sectionEnd < 0f) sectionEnd = t;
        float worstKill = 0f, worstReach = 1f;
        string detail = "";
        foreach (var kv in tracks)
        {
            var tr = kv.Value;
            if (tr.firstOn < 0f) continue;
            // (one that first came on after the boss approach -- a low boss world's second wave -- is not the run's)
            if (!tr.inRun) { after++; detail += " " + tr.key + "(after the run)"; continue; }
            met++;
            float share = tr.inPlay > 0f ? tr.reach / tr.inPlay : 1f;
            worstReach = Mathf.Min(worstReach, share);
            bool dead = tr.died >= 0f && killedByGuns.Contains(kv.Key);
            if (dead)
            {
                killed++;
                float took = tr.died - tr.firstOn;
                worstKill = Mathf.Max(worstKill, took);
                if (took > KillBound) slow++;
            }
            else if (sectionEnd - tr.firstOn < KillBound) late++;   // came on with less than the bound left: the boss approach cut it short
            else survived++;
            detail += " " + tr.key + "(" + (dead ? (tr.died - tr.firstOn).ToString("0.0") + "s" : "ALIVE, on " + (sectionEnd - tr.firstOn).ToString("0.0") + " s before the approach: " + tr.note) + ", reach " + (share * 100f).ToString("0") + "%)";
        }
        killedByGuns.Clear();
        Check(world + ": every salvo leaves along the barrel that glinted (" + telegraphs + " salvos, worst " + worstTelegraph.ToString("0.00") + " deg between the last glint frame and the shot; " + telegraphOff + " over " + TelegraphSlack + ")",
              telegraphs >= 5 && telegraphOff == 0);
        // EVERY ANIMATION STATE WIRED: the cells the live cannons were drawn in over the pass (the wreck: a shot-down elite crashed on one)
        var shown = GroundCannons.FramesShown;
        string cells = "";
        for (int f = 0; f < shown.Length; f++) cells += (f > 0 ? " " : "") + FrameName(f) + " " + shown[f];
        bool wrecked = GroundCannons.CannonsWrecked > wreckedBefore;
        bool all = true;
        for (int f = 0; f < shown.Length; f++) if (shown[f] == 0 && (f != GroundCannonTuning.FrameWreck || wrecked)) all = false;
        Check(world + ": every animation state is drawn in the real pass (" + cells + "; " + (GroundCannons.CannonsWrecked - wreckedBefore) + " cannons wrecked) and every shot puffs smoke off its mouth (" + (GroundCannons.FireSmokes - smokesBefore) + " puffs)",
              all && GroundCannons.FireSmokes - smokesBefore >= telegraphs);
        var fourth = GroundCannonTuning.For(world, 4);
        string fired = ""; foreach (var pf in patternsFired) fired += pf + " ";
        Check(world + ": the gravity run's own gun (" + (fourth != null ? fourth.name + ", " + fourth.pattern : "none") + ") fires in the real pass beside the world's others (" + fired + "; a cannon a shot-down elite crashes on fires no more)",
              fourth != null && patternsFired.Contains(fourth.pattern) && patternsFired.Count >= 2);
        Check(world + ": after the pull every dogfight elite is in gun reach >= " + (ReachShare * 100f).ToString("0") + "% of its time on the board (worst " + (worstReach * 100f).ToString("0") + "%) --" + detail,
              met >= 2 && worstReach >= ReachShare);
        Check(world + ": ... and every one dies to the guns within " + KillBound + " s of reaching the board (" + killed + " of " + met + " killed, worst " + worstKill.ToString("0.0") + " s, " + slow + " slow, " + survived + " survived the section; " + late + " came on under " + KillBound + " s before the boss approach, " + after + " after it)",
              met >= 2 && survived == 0 && slow == 0 && killed >= met - late);
        RunScore.EndRun(RunScore.RunId);
        EliteDirector.WorldOverride = -1;
        EliteDogfight.EligibleOverride = null;
        Object.DestroyImmediate(director.gameObject);
        EliteSystem.Clear();
    }

    // THE DRIP: shoot every elite down the moment it is on the board -- the pass's allowance (MaxPerPass) is gone in seconds,
    // and still a new one comes in, slowly (GravityRunTuning.EliteDripSeconds after the last is gone), one at a time, held in
    // reach like the rest, until the boss approach; none during the pull.
    static void EliteDrip(string world)
    {
        var wb = Fresh(world);
        int wi = WorldIndex(world);
        EliteDirector.WorldOverride = wi;
        EliteDogfight.EligibleOverride = w => w == wi;
        EliteDogfight.CannonBusyOverride = () => false;
        EliteDogfight.ResetCounters();
        Random.InitState(977);
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        var seen = new HashSet<EliteShip>();
        var onBoard = new Dictionary<EliteShip, float>();
        float t = 0f, lastGone = -1f, lastDrip = -1f, worstWait = 0f, closest = float.MaxValue;
        int waits = 0, notHeld = 0, overCap = 0, inPull = 0, killedHeld = 0, drips = 0;
        bool hostileSeen = false;
        System.Action each = () =>
        {
            t += Dt;
            director.Tick(Dt);
            EliteSystem.Step(Dt);
            bool held = GravityRun.ElitesHeld;
            hostileSeen |= held;
            var ships = EliteShip.Live;
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                var e = ships[i];
                if (e == null || !e.Dogfight || e.State == EliteState.Dead || !e.InPlay || e.Leaving || e.Collider == null || !e.Collider.enabled) continue;
                if (seen.Add(e))
                {
                    if (GravityRun.Pulling) inPull++;
                    if (held && !e.RushHeld) notHeld++;
                    onBoard[e] = t;
                }
                // a beat on the board, then the guns have it
                if (t - onBoard[e] >= .6f && e.TakeHeartDamage(EliteDamage.PlayerWeapon, e.Position, 999f) && e.State == EliteState.Dead && held) killedHeld++;
            }
            if (EliteDogfight.Dripping && EliteDogfight.Alive > GravityRunTuning.EliteDripOnScreen) overCap++;
            // the board empty (the allowance spent) -> the next one called in by the drip, and drip to drip
            if (held && EliteDogfight.Alive == 0 && EliteDogfight.Entered >= EliteDogfight.MaxPerPass && lastGone < 0f) lastGone = t;
            if (EliteDogfight.Drips != drips)
            {
                drips = EliteDogfight.Drips;
                if (lastGone >= 0f) { waits++; worstWait = Mathf.Max(worstWait, t - lastGone); }
                if (lastDrip >= 0f) closest = Mathf.Min(closest, t - lastDrip);
                lastDrip = t;
                lastGone = -1f;
            }
        };
        StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + .3f, each);
        float heldFor = plan.climbAt - AltitudeTuning.WindDownSeconds - clock - .1f;
        if (AltitudeTuning.LowBoss(world)) heldFor = 160f - AltitudeTuning.LowBossAttemptLead - AltitudeTuning.WindDownSeconds - clock - .1f;
        StepLive(wb, heldFor, each);
        float dripBound = GravityRunTuning.EliteDripSeconds.y + .5f;
        Check(world + ": THE DRIP -- shot down as they come, the pass's " + EliteDogfight.MaxPerPass + " are spent and still they come: " + EliteDogfight.Entered +
              " in (" + EliteDogfight.Drips + " by the drip), " + killedHeld + " shot down in the hold",
              hostileSeen && EliteDogfight.Entered > EliteDogfight.MaxPerPass && EliteDogfight.Drips >= 2 && killedHeld >= EliteDogfight.MaxPerPass + 2);
        Check(world + ": ... slowly: never more than " + GravityRunTuning.EliteDripOnScreen + " on the board while dripping (" + overCap + " frames over), each called in within " +
              dripBound.ToString("0.0") + " s of the board going empty (" + waits + " waits, worst " + worstWait.ToString("0.0") + " s), and never two drips closer than " +
              GravityRunTuning.EliteDripSeconds.x + " s (closest " + (closest < float.MaxValue ? closest : 0f).ToString("0.0") + " s)",
              overCap == 0 && waits >= 2 && worstWait <= dripBound && closest >= GravityRunTuning.EliteDripSeconds.x - .05f);
        Check(world + ": ... each held in reach like the rest (" + notHeld + " not), none coming on during the pull (" + inPull + ")", notHeld == 0 && inPull == 0);
        int before = EliteDogfight.Entered;
        StepLive(wb, AltitudeTuning.WindDownSeconds + GravityRunTuning.EliteDripSeconds.y + 2f, each);
        Check(world + ": ... and it stops with the run (the boss approach): " + (EliteDogfight.Entered - before) + " more after it", !GravityRun.ElitesHeld && EliteDogfight.Entered - before <= 1);
        EliteDirector.WorldOverride = -1;
        EliteDogfight.EligibleOverride = null; EliteDogfight.CannonBusyOverride = null;
        Object.DestroyImmediate(director.gameObject);
        EliteSystem.Clear();
    }

    static readonly HashSet<EliteShip> killedByGuns = new HashSet<EliteShip>();
    static void OnDied(EliteShip e, EliteDamage cause, string by)
    {
        if (cause == EliteDamage.PlayerWeapon) killedByGuns.Add(e);
    }

    // DURING THE PULL no elite takes or deals damage: one caught on the board through the dive is immune to the guns, a pause
    // jump and a ram, starts no attack, and is gone (fled) by the bottom.
    static void PullImmunity(string world)
    {
        var wb = Fresh(world);
        int wi = WorldIndex(world);
        EliteDirector.WorldOverride = wi;
        EliteDogfight.EligibleOverride = w => w == wi;
        var director = new GameObject("~EliteDirector").AddComponent<EliteDirector>();
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        StepLive(wb, AltitudeTuning.WarnSeconds + .15f, () => { director.Tick(Dt); EliteSystem.Step(Dt); });
        Check(world + ": the pull is under way", AltitudeChange.Phase == AltitudePhase.Dive);
        // one that came in mid-pull (an elite already in play when the board was swallowed is gone with it)
        var def = director.NextDef(wi);
        var e = EliteShip.CreateInPlay(def, new Vector2(0f, 1.5f));
        e.JoinDogfight();
        int hearts = e.TotalQuarters, attacksBefore = e.Attacks, taken = 0, frames = 0, attackFrames = 0;
        for (int g = 0; g < Guns; g++) gunWait[g] = 0f;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        while (AltitudeChange.Phase == AltitudePhase.Dive && frames < 400)
        {
            frames++;
            wb.Step(Dt);
            clock += Dt; secondsLeft = Mathf.Max(0f, 160f - clock);
            director.Tick(Dt);
            EliteSystem.Step(Dt);
            if (e == null || e.State == EliteState.Dead) break;
            pilot.position = new Vector3(e.Position.x, -3.2f, 0f);
            Guns_(Dt);
            if (e.TakeHit(EliteDamage.PlayerWeapon, e.Position)) taken++;
            if (e.TakeHit(EliteDamage.Teleport, e.Position, 1)) taken++;
            e.ForceAttack();
            if (e.State == EliteState.Attack) attackFrames++;
        }
        bool gone = e == null || e.State == EliteState.Dead || e.Hidden || e.Leaving;
        int lost = e != null ? hearts - e.TotalQuarters : 0;
        Check(world + ": DURING THE PULL an elite takes no damage (" + taken + " hits landed, " + lost + " quarters lost over " + frames + " frames) and deals none (" +
              attackFrames + " frames attacking, " + (e != null ? e.Attacks - attacksBefore : 0) + " attacks started), and flees (" + (gone ? "gone" : "still there") + ")",
              taken == 0 && lost == 0 && attackFrames == 0 && gone);
        EliteDirector.WorldOverride = -1;
        EliteDogfight.EligibleOverride = null;
        Object.DestroyImmediate(director.gameObject);
        EliteSystem.Clear();
    }

    // ------------------------------------------------------------------ the clouds --

    static readonly Dictionary<Sprite, float> inkOf = new Dictionary<Sprite, float>();

    // The share of a sprite's own rect that is inked (alpha-weighted), read from its texture.
    static float Ink(Sprite s, Color32[] atlasPixels, int atlasW)
    {
        if (s == null) return 0f;
        float v;
        if (inkOf.TryGetValue(s, out v)) return v;
        var r = s.textureRect;
        Color32[] px = atlasPixels;
        int w = atlasW;
        if (px == null || s.texture == null || s.texture.width != w)
        {
            try { px = s.texture.GetPixels32(); w = s.texture.width; } catch { inkOf[s] = 1f; return 1f; }
        }
        double sum = 0;
        int n = 0;
        for (int y = (int)r.y; y < (int)(r.y + r.height); y++)
            for (int x = (int)r.x; x < (int)(r.x + r.width); x++) { sum += px[y * w + x].a / 255.0; n++; }
        v = n > 0 ? (float)(sum / n) : 0f;
        inkOf[s] = v;
        return v;
    }

    // THE COVER, from what is drawn: every enabled bank and wisp, alpha x its inked share x its on-screen area, over the view.
    public static float Cover(AltitudeClouds c, Rect view)
    {
        if (c == null || c.Root == null) return 0f;
        double sum = 0;
        var px = c.Pixels;
        int aw = c.Atlas != null ? c.Atlas.width : 0;
        var srs = c.Root.GetComponentsInChildren<SpriteRenderer>(false);
        foreach (var sr in srs)
        {
            if (!sr.enabled || sr.sprite == null || sr.color.a <= 0f) continue;
            if (sr.bounds.size.x >= view.width && sr.bounds.size.y >= view.height) continue;   // (the whiteout veil: not a bank)
            var b = sr.bounds;
            float x0 = Mathf.Max(b.min.x, view.xMin), x1 = Mathf.Min(b.max.x, view.xMax);
            float y0 = Mathf.Max(b.min.y, view.yMin), y1 = Mathf.Min(b.max.y, view.yMax);
            if (x1 <= x0 || y1 <= y0) continue;
            sum += sr.color.a * Ink(sr.sprite, px, aw) * (x1 - x0) * (y1 - y0);
        }
        return (float)(sum / (view.width * view.height));
    }

    // THE CLOUDS COME IN FIRST: sampled every frame from the warning to the first swallowed frame, the cover rises
    // monotonically from nothing to its full build-up over at least a second, and the swallow starts only once it is up.
    static void CloudRamp(string world)
    {
        var wb = Fresh(world);
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
        var cam = Camera.main;
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Rect view = new Rect(cam.transform.position.x - hw, cam.transform.position.y - hh, 2f * hw, 2f * hh);
        // something on the board for the swallow to take
        var defs = new List<EliteDef>();
        EliteCatalog.ForWorld(WorldIndex(world), defs);
        EliteShip bait = defs.Count > 0 ? EliteShip.CreateInPlay(defs[0], new Vector2(0f, 1.5f)) : null;
        AltitudeSwallow.ResetCounters();
        var samples = new List<float>();
        var times = new List<float>();
        float t = 0f, swallowAt = -1f, coverAtSwallow = 0f;
        int frames = 0;
        while (frames < 600)
        {
            frames++;
            wb.Step(Dt);
            clock += Dt; secondsLeft = Mathf.Max(0f, 160f - clock);
            t += Dt;
            float c = Cover(AltitudeChange.Clouds, view);
            if (AltitudeSwallow.Swallowed > 0) { swallowAt = t; coverAtSwallow = c; break; }
            if (AltitudeChange.Phase == AltitudePhase.Warn || AltitudeChange.Phase == AltitudePhase.Dive) { samples.Add(c); times.Add(t); }
        }
        float peak = 0f;
        int drops = 0, firstUp = -1;
        float worstDrop = 0f;
        for (int i = 0; i < samples.Count; i++)
        {
            peak = Mathf.Max(peak, samples[i]);
            if (i > 0 && samples[i] < samples[i - 1] - 1e-5f) { drops++; worstDrop = Mathf.Max(worstDrop, samples[i - 1] - samples[i]); }
            if (firstUp < 0 && samples[i] > .002f) firstUp = i;
        }
        float rise = firstUp >= 0 && swallowAt > 0f ? swallowAt - times[firstUp] : 0f;
        float start = samples.Count > 0 ? samples[0] : 1f;
        Check(world + ": THE CLOUDS COME IN FIRST -- the cover rises monotonically before the first swallowed frame (" + samples.Count + " frames sampled, " + drops + " drops, worst " +
              worstDrop.ToString("0.0000") + "), from " + start.ToString("0.000") + " to " + peak.ToString("0.000") + " over " + rise.ToString("0.00") + " s",
              swallowAt > 0f && drops == 0 && start < .002f && rise >= 1f);
        Check(world + ": ... and the board is swallowed only once the cover is up (" + coverAtSwallow.ToString("0.000") + " of a peak " + peak.ToString("0.000") + ", at least .06 of the view)",
              swallowAt > 0f && coverAtSwallow >= peak * .98f && coverAtSwallow >= .06f);
        if (bait != null) Object.DestroyImmediate(bait.gameObject);
        EliteSystem.Clear();
    }

    // ------------------------------------------------------------------ the rewards --

    // THE WINDOW, judged from outside: frame by frame, the dust, atom and fire-rate multipliers are on exactly from the pull
    // (the dive's first frame) to the boss approach (the "ASCENDING" cue: the pass's first wind-down) and off everywhere else.
    static void Rewards(string world)
    {
        var wb = Fresh(world);
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - 1f);
        float baseCool = FloatieTuning.Cooldown(0, 1, false);
        float baseDust = PickupRules.StarDustRate();
        int frames = 0, inWindow = 0, after = 0, wrong = 0, before = 0;
        string firstWrong = "";
        bool approached = false;
        float end = AltitudeTuning.LowBoss(world) ? 160f - AltitudeTuning.LowBossAttemptLead + 1f : plan.climbAt + 3f;
        while (clock < end && frames < 60 * 120)
        {
            frames++;
            wb.Step(Dt);
            clock += Dt; secondsLeft = Mathf.Max(0f, 160f - clock);
            var pass = AltitudeChange.Pass;
            approached |= pass.WindDowns > 0;
            bool expected = !approached && (pass.Phase == AltitudePhase.Dive || pass.Phase == AltitudePhase.Low);
            float dust = PickupRules.StarDustRate() / Mathf.Max(1e-4f, baseDust);
            float atoms = GravityRun.AtomRate;
            float fire = baseCool / Mathf.Max(1e-4f, FloatieTuning.Cooldown(0, 1, false));
            bool on = Mathf.Abs(dust - GravityRunTuning.DustMultiplier) < 1e-3f && Mathf.Abs(atoms - GravityRunTuning.AtomMultiplier) < 1e-3f &&
                      Mathf.Abs(fire - GravityRunTuning.FireRateMultiplier) < 1e-3f;
            bool off = Mathf.Abs(atoms - 1f) < 1e-4f && Mathf.Abs(fire - 1f) < 1e-3f && Mathf.Abs(dust - GravityRunTuning.DustMultiplier) > 1e-3f;
            if (expected) inWindow++; else if (approached) after++; else before++;
            if (expected ? !on : !off) { wrong++; if (firstWrong == "") firstWrong = " (first at " + clock.ToString("0.00") + ", " + pass.Phase + ": dust x" + dust.ToString("0.00") + ", atoms x" + atoms + ", fire x" + fire.ToString("0.00") + ")"; }
        }
        Check(world + ": x" + GravityRunTuning.DustMultiplier + " DUST, x" + GravityRunTuning.AtomMultiplier + " ATOMS, x" + GravityRunTuning.FireRateMultiplier + " FIRE RATE on exactly from the pull to the boss approach -- " +
              inWindow + " frames in, " + before + " before, " + after + " after, " + wrong + " wrong" + firstWrong,
              inWindow > 60 * 30 && before > 30 && after > 30 && wrong == 0);
    }

    // THE RUSH GUNS ARE TEMPORARY: they come only in the run, arm the squad, and are gone -- the gun and every pickup still on
    // the board -- at the boss approach; outside the run a pickup arms nothing; nothing of them is ever saved.
    static void RushGunWindow(string world)
    {
        var wb = Fresh(world);
        var plan = AltitudeTuning.For(world);
        GravityRun.ResetCounters();
        RushGuns.SpawnAtOverride = () => pilot.position + new Vector3(0f, 6f, 0f);
        try
        {
            Check(world + ": no rush gun can be armed before the run", !RushGuns.Arm(RushGun.Scatter) && RushGuns.Armed == RushGun.None);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + GravityRunTuning.GunFirstSeconds + .5f);
            int spawned = RushGuns.Spawned;
            bool armed = RushGuns.Arm(RushGun.Lance);
            RushGuns.Volley v;
            bool shaped = RushGuns.Shape(out v);
            Check(world + ": down low the rush guns come in (" + spawned + " pickups) and one arms the squad (LANCE: " + v.shots + " bolt, " + v.damage + " hearts, pierce " + v.pierce + ")",
                  spawned >= 1 && armed && shaped && RushGuns.Armed == RushGun.Lance && v.pierce > 0);
            bool distinct = RushGuns.Of(RushGun.Scatter).shots > 1 && RushGuns.Of(RushGun.Lance).pierce > 0 && RushGuns.Of(RushGun.Flak).shards > 0 && RushGuns.Of(RushGun.Flak).arc > 0;
            Check("three distinct rush guns: SCATTER fans " + RushGuns.Of(RushGun.Scatter).shots + " pellets, LANCE pierces, FLAK bursts and arcs; each has its pickup art and its own bolt",
                  distinct && RushGunArt.Pickup(RushGun.Scatter) != null && Resources.Load<Sprite>(RushGunArt.Root + "scatter") != null &&
                  Resources.Load<Sprite>(RushGunArt.Root + "lance") != null && Resources.Load<Sprite>(RushGunArt.Root + "flak") != null &&
                  RushGunArt.Bolt(RushGun.Scatter) != RushGunArt.Bolt(RushGun.Lance) && RushGunArt.Bolt(RushGun.Flak) != RushGunArt.Bolt(RushGun.Lance));
            // re-arm just before the boss approach so the gun is still held there
            clock = plan.climbAt - AltitudeTuning.WindDownSeconds - .5f;
            StepLive(wb, .3f);
            RushGuns.Arm(RushGun.Flak);
            bool heldBefore = RushGuns.Armed == RushGun.Flak;
            int liveBefore = RushGuns.LivePickups;
            StepLive(wb, .5f);
            bool approached = AltitudeChange.Pass.WindDowns > 0;
            Check(world + ": AT THE BOSS APPROACH the rush gun ends (" + (heldBefore ? "held" : "not held") + " -> " + RushGuns.Armed + ") and the pickups still on the board go (" + liveBefore + " -> " + RushGuns.LivePickups + ")",
                  heldBefore && approached && RushGuns.Armed == RushGun.None && RushGuns.LivePickups == 0 && !GravityRun.Active);
            Check(world + ": ... and after it no pickup arms anything", !RushGuns.Arm(RushGun.Scatter) && RushGuns.Armed == RushGun.None);
            string src = System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/RushGuns.cs");
            Check("the rush guns are never saved (no PlayerPrefs, no save data in RushGuns)", !src.Contains("PlayerPrefs") && !src.Contains("SaveData") && !src.Contains("GameSave"));
        }
        finally { RushGuns.SpawnAtOverride = null; RushGuns.EndRun(); }
    }

    // ------------------------------------------------------------------ the cannon varieties --

    // THE GRAVITY RUN'S GUNS: each fires its own shape -- the Rail's multi-tap on one point after its long tell, the Cross's X,
    // the Bracket's ranging pair then the killing shell -- a pilot who stands still on the led point is hit, and the budget's
    // walker (slower than the ship) is never hit.
    static void CannonVariety(CannonDef d)
    {
        var v = new CannonVolley();
        var rng = new System.Random(5);
        Vector2 ship = new Vector2(.4f, -3.2f);
        const float lane = 2.6f, bottom = -4.2f, top = -1.8f;
        v.Begin(d, ship, lane, bottom, top, rng);
        var shapes = new List<CannonShell>();
        foreach (var sh in v.shells) if (sh.on && !sh.dropped && !sh.harmless) shapes.Add(sh);
        bool shape = false;
        string what = "";
        switch (d.pattern)
        {
            case CannonPattern.Rail:
            {
                bool same = shapes.Count >= 3;
                float lo = 99f, hi = -99f;
                foreach (var sh in shapes) { same &= (sh.target - shapes[0].target).sqrMagnitude < 1e-4f; lo = Mathf.Min(lo, sh.delay); hi = Mathf.Max(hi, sh.delay); }
                shape = same && hi - lo >= (shapes.Count - 1) * GroundCannonTuning.RailTapGap - 1e-3f && d.Glint > GroundCannonTuning.GlintSeconds * 2f;
                what = shapes.Count + " slugs on one point over " + (hi - lo).ToString("0.00") + " s after a " + d.Glint + " s glint";
                break;
            }
            case CannonPattern.Cross:
            {
                int diag = 0, centre = 0;
                Vector2 c = shapes.Count > 0 ? shapes[0].target : Vector2.zero;
                foreach (var sh in shapes)
                {
                    Vector2 o = sh.target - c;
                    if (o.sqrMagnitude < 1e-4f) centre++;
                    else if (Mathf.Abs(Mathf.Abs(o.x) - Mathf.Abs(o.y)) < .45f) diag++;
                }
                shape = centre == 1 && diag >= 4;
                what = centre + " centre, " + diag + " on the diagonals";
                break;
            }
            case CannonPattern.Bracket:
            {
                CannonShell kill = default(CannonShell); float killDelay = -1f, pairDelay = 0f; int sides = 0;
                foreach (var sh in shapes) if (sh.delay > killDelay) { killDelay = sh.delay; kill = sh; }
                foreach (var sh in shapes)
                {
                    if (sh.delay >= killDelay) continue;
                    if (Mathf.Abs(sh.target.x - kill.target.x) > .5f && Mathf.Abs(sh.target.y - kill.target.y) < 1e-3f) { sides += sh.target.x < kill.target.x ? 1 : 100; pairDelay = Mathf.Max(pairDelay, sh.delay); }
                }
                shape = sides >= 101 && killDelay - pairDelay >= GroundCannonTuning.BracketDelay - 1e-3f;
                what = "the pair (" + (sides % 100) + " left, " + (sides / 100) + " right), the killing shell " + (killDelay - pairDelay).ToString("0.00") + " s later";
                break;
            }
        }
        // stand still on the led point: hit; walk as the budget's walker: never hit
        int stillHits = 0;
        var still = new CannonVolley();
        still.Begin(d, ship, lane, bottom, top, new System.Random(5));
        for (float t = 0f; t < 3f; t += Dt) { still.Step(Dt, ship); if (still.Hits(ship, GroundCannonTuning.ShipRadius) >= 0) stillHits++; }
        int walkHits = 0;
        Vector2 p = ship;
        float pad = GroundCannonTuning.ShipRadius + GroundCannonTuning.BudgetMargin + .04f;
        for (float t = 0f; t < 3f; t += Dt)
        {
            v.Step(Dt, p);
            p.x = Mathf.MoveTowards(p.x, v.SafeX(p, pad), GroundCannonTuning.BudgetSpeed * Dt);
            if (v.Hits(p, GroundCannonTuning.ShipRadius) >= 0) walkHits++;
        }
        Check(d.world + " " + d.name + " (" + d.pattern + "): fires its own shape -- " + what + "; its art is in (" + d.TurretArt + ")", shape && Resources.Load<Texture2D>(d.TurretArt) != null && Resources.Load<Texture2D>(d.ShellArt) != null);
        Check(d.world + " " + d.name + ": a pilot standing on the led point is hit (" + stillHits + " frames) and the budget's walker never is (" + walkHits + ")", stillHits > 0 && walkHits == 0);
    }

    // ------------------------------------------------------------------ the cannon family (1.3.0) --

    static string FrameName(int f)
    {
        switch (f)
        {
            case GroundCannonTuning.FrameIdle: return "idle"; case GroundCannonTuning.FrameHum: return "hum"; case GroundCannonTuning.FrameAim: return "aim";
            case GroundCannonTuning.FrameCharge: return "charge"; case GroundCannonTuning.FrameGlint: return "glint"; case GroundCannonTuning.FrameFire: return "fire";
            case GroundCannonTuning.FrameCool: return "cool"; case GroundCannonTuning.FrameWreck: return "wreck";
        }
        return "?";
    }

    // ONE FAMILY, EVERY STATE DRAWN: all 24 types' turret strips hold TurretFrames cells, and each state's cell is its own
    // drawing (it differs from the idle cell), the wind-up lighting the mouths' end, the wreck darker than the idle.
    static void CannonFamily()
    {
        int types = 0, bad = 0; string first = "";
        foreach (var d in GroundCannonTuning.All)
        {
            types++;
            string path = "Assets/Art/Resources/" + d.TurretArt + ".png";
            var tex = new Texture2D(2, 2);
            if (!System.IO.File.Exists(path) || !tex.LoadImage(System.IO.File.ReadAllBytes(path))) { bad++; if (first == "") first = d.name + ": no art"; continue; }
            int cell = tex.width / GroundCannonTuning.TurretFrames;
            var px = tex.GetPixels32();
            string why = "";
            if (tex.width != 192 * GroundCannonTuning.TurretFrames || tex.height != 192) why = "strip " + tex.width + "x" + tex.height;
            float idleLum = 0f, wreckLum = 0f; int idleN = 0, wreckN = 0;
            for (int f = 1; f < GroundCannonTuning.TurretFrames && why == ""; f++)
            {
                int diff = 0;
                for (int y = 0; y < tex.height; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        var a = px[y * tex.width + x]; var b = px[y * tex.width + f * cell + x];
                        if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a) > 60) diff++;
                        if (f == GroundCannonTuning.FrameWreck)
                        {
                            if (a.a > 128) { idleLum += a.r + a.g + a.b; idleN++; }
                            if (b.a > 128) { wreckLum += b.r + b.g + b.b; wreckN++; }
                        }
                    }
                if (diff < 4) why = FrameName(f) + " cell is the idle drawing (" + diff + " px differ)";
            }
            if (why == "" && wreckN > 0 && idleN > 0 && wreckLum / wreckN > .7f * idleLum / idleN) why = "the wreck is not charred";
            if (why == "" && GroundCannons.TurretCells(d) != GroundCannonTuning.TurretFrames) why = "sliced " + GroundCannons.TurretCells(d) + " cells";
            if (why != "") { bad++; if (first == "") first = d.world + " " + d.name + ": " + why; }
            Object.DestroyImmediate(tex);
        }
        Check("ONE CANNON FAMILY: all " + types + " types' turrets are " + GroundCannonTuning.TurretFrames + "-cell strips (idle, hum, aim, charge, glint, fire, cool, wreck), every state its own drawing, the wreck charred (" + bad + " off" + (first != "" ? ": " + first : "") + ")",
              types == 24 && bad == 0);
    }

    // TURRETS TRACK THE SHIP: with the guns held (no salvo), the pilot jumps across the lane and every turret in view turns
    // onto it at its heavy rate -- each within its bound (the aim point's travel at IdleTrackSpeed, a half turn at
    // TurretTurnRate, and a step's drawing), and none ever turns faster than TurretTurnRate.
    static void Turrets(string world)
    {
        var wb = Fresh(world);
        var plan = AltitudeTuning.For(world);
        GroundCannons.AllowOverride = () => false;
        try
        {
            pilot.position = new Vector3(-1.6f, -3.2f, 0f);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .1f);
            StepLive(wb, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 3f);
            pilot.position = new Vector3(1.6f, -3.2f, 0f);
            float bound = 3.2f / GroundCannonTuning.IdleTrackSpeed + 180f / GroundCannonTuning.TurretTurnRate + .3f;
            var settled = new float[GroundCannonTuning.Pool];
            var lastDeg = new float[GroundCannonTuning.Pool];
            for (int i = 0; i < settled.Length; i++) { settled[i] = -1f; float dd, dr; Vector3 m; Transform tr; lastDeg[i] = GroundCannons.TurretAt(i, out dd, out dr, out m, out tr) ? dd : float.NaN; }
            float t = 0f, fastest = 0f; int seen = 0;
            StepLive(wb, bound + .5f, () =>
            {
                t += Dt;
                for (int i = 0; i < settled.Length; i++)
                {
                    float deg, drawn; Vector3 muzzle; Transform tr;
                    if (!GroundCannons.TurretAt(i, out deg, out drawn, out muzzle, out tr) || GroundCannons.IsWrecked(i)) { lastDeg[i] = float.NaN; continue; }
                    if (!float.IsNaN(lastDeg[i])) fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(lastDeg[i], deg)) / Dt);
                    lastDeg[i] = deg;
                    Vector2 at = GroundCannons.CannonPoint(i);
                    float want = GroundCannons.Heading((Vector2)pilot.position - at, deg);
                    if (settled[i] < 0f && Mathf.Abs(Mathf.DeltaAngle(deg, want)) < 4f) settled[i] = t;
                }
            });
            int late = 0; float worst = 0f;
            for (int i = 0; i < settled.Length; i++)
            {
                float deg, drawn; Vector3 m; Transform tr;
                if (!GroundCannons.TurretAt(i, out deg, out drawn, out m, out tr) || GroundCannons.IsWrecked(i)) continue;
                seen++;
                if (settled[i] < 0f || settled[i] > bound) late++;
                worst = Mathf.Max(worst, settled[i] < 0f ? 99f : settled[i]);
            }
            Check(world + ": TURRETS TRACK THE SHIP -- the pilot jumps 3.2 u across the lane and all " + seen + " turrets settle on it within " + worst.ToString("0.00") + " s (bound " + bound.ToString("0.00") +
                  " s; " + late + " late), never turning faster than " + GroundCannonTuning.TurretTurnRate + " deg/s (" + fastest.ToString("0") + ")",
                  seen >= 2 && late == 0 && fastest <= GroundCannonTuning.TurretTurnRate + 1f);
        }
        finally { GroundCannons.AllowOverride = null; }
    }

    // THE SAME WEATHER AS THE PLANETFALL: the altitude clouds' four tones are the world's entry cloud decks' own (each tone
    // within reach of a deck pixel band), they differ from the old script palette, and the crisp-art rules hold (four tones,
    // hard alpha). PAUSE_CLOUD_DUMP=<dir>: the atlas before and after, for the review sheet.
    static void EntryWeather(string world)
    {
        EntryClouds.Off = true;
        var before = AltitudeClouds.For(world);
        EntryClouds.Off = false;
        var after = AltitudeClouds.For(world);
        before.Ensure(); after.Ensure();
        var a = after.Colors; var b = before.Colors;
        System.Func<Color32, Color32, float> dist = (x, y) => (Mathf.Abs(x.r - y.r) + Mathf.Abs(x.g - y.g) + Mathf.Abs(x.b - y.b)) / 255f;
        bool moved = dist(a.light, b.light) + dist(a.mid, b.mid) + dist(a.shadow, b.shadow) + dist(a.deep, b.deep) > .15f;
        float la = (a.light.r + a.light.g + a.light.b), ld = (a.deep.r + a.deep.g + a.deep.b);
        var px = after.Atlas.GetPixels32();
        var tones = new HashSet<int>(); bool hard = true;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i].a != 0 && px[i].a != 255) hard = false;
            if (px[i].a == 255) tones.Add(px[i].r << 16 | px[i].g << 8 | px[i].b);
        }
        string dump = System.Environment.GetEnvironmentVariable("PAUSE_CLOUD_DUMP");
        if (!string.IsNullOrEmpty(dump))
        {
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dump, world.ToLowerInvariant() + "_clouds_before.png"), before.Atlas.EncodeToPNG());
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dump, world.ToLowerInvariant() + "_clouds_after.png"), after.Atlas.EncodeToPNG());
        }
        Check(world + ": THE SAME WEATHER AS THE PLANETFALL -- the altitude clouds take their tones and billows from the entry cloud decks (" + after.FromEntryDeck + "; light " + a.light + ", deep " + a.deep +
              ", the script palette's light was " + b.light + "), still crisp: hard alpha (" + hard + "), " + tones.Count + " tones",
              after.FromEntryDeck && !before.FromEntryDeck && moved && la > ld && hard && tones.Count <= 6);
        before.Release(); after.Release();
    }
}
