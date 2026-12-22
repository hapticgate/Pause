using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// THE LEVEL-UP RESUME (LevelUpBurst): the press that flies on after a pick gives a 0.25 s invulnerable window and a gentle shield burst.
//
//   - invulnerable for 0.25 s of real time of running frames: a hit at 0.2 s does nothing, at 0.3 s it lands; the frozen pick spends none
//   - the hull stays solid (no flicker), an existing longer window is never shortened
//   - the burst shoves enemies inside its 2.8 u ring away from the ship; the ones outside, and the column above the ship, stay
//   - bosses and parked elites do not move; an elite in play is kicked
//   - hostile shots inside the ring are cleared (popped), the ones outside are left alone; pickups are never touched
//   - nothing is scored, killed, paid or raised as an achievement event, and no crash damage rides the shoved bodies
//   - DronePicks wires it to the press that flies on (DustLevelUpTest drives the real flow)
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod LevelUpBurstTest.Run
public static class LevelUpBurstTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[LUB] PASS  " : "[LUB] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static readonly Vector2 Ship = new Vector2(0f, -3f);
    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly List<GameObject> made = new List<GameObject>();
    static GameObject ship;
    static collisionDetection cd;
    static Action<Collider2D> trigger;
    static int released;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
            Check("the window is a named quarter second and the ring a named 2.8 u (inside the shield's own " + ShieldShockwave.Radius + ")",
                  Mathf.Approximately(LevelUpBurst.SafeSeconds, .25f) && Mathf.Approximately(LevelUpBurst.Radius, 2.8f) && LevelUpBurst.Radius < ShieldShockwave.Radius);
            TheWindowIsAQuarterSecond();
            TheWindowNeverShortensAnother();
            EnemiesInRangeMoveAway();
            BossesAndParkedElitesHold();
            ShotsInRangeAreCleared();
            PickupsAreUntouched();
            NothingIsScoredOrKilled();
            NoColumnNoCrashNoAchievement();
        }
        finally
        {
            Clear();
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            ShoveCrash.Enabled = true;
            PlayerInvuln.Reset();
            buttonClicks.playerDied = false;
            collisionDetection.atomCheck = false;
            AchievementEvents.ShieldReleased -= OnReleased;
        }
        Debug.Log("[LUB] failures: " + fails);
        return fails;
    }

    static void OnReleased(int moved) { released++; }

    // ---- fixtures ------------------------------------------------------------

    static void Fresh()
    {
        Clear();
        EliteSystem.Clear();
        EnemyShove.Clear();
        ShoveCrash.Enabled = true;   // on, to prove the burst rides none of it
        EnemyThreat.Reset();
        PilotAirspace.Clear();
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        startMenu.youAreInTutorial = false;
        moveBackGround.speed = .2f;
        SpawnSpace.ClockOverride = 100f;
        PlayerInvuln.Reset();
        HostileShots.ResetCounters();

        ship = new GameObject(ShipId.ObjectName(3) + "(Clone)", typeof(SpriteRenderer));
        var sprite = shopingShips.SpriteFor(3, 0);
        ship.GetComponent<SpriteRenderer>().sprite = sprite;
        if (sprite != null) { float s = shopingShips.NormalizedHullScale(sprite); ship.transform.localScale = new Vector3(s, s, 1f); }
        ship.transform.position = new Vector3(Ship.x, Ship.y, 0f);
        ship.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        ship.AddComponent<BoxCollider2D>().isTrigger = true;
        cd = ship.AddComponent<collisionDetection>();
        cd.explosionAnimation = new GameObject("~TestExplosion");
        cd.boostSound = ship.AddComponent<AudioSource>();
        cd.boostText = new GameObject("~boostText", typeof(RectTransform)).AddComponent<Text>();
        cd.hypeText = new GameObject("~hypeText", typeof(RectTransform)).AddComponent<Text>();
        cd.boost = new GameObject("~boost");
        cd.boost.SetActive(false);
        trigger = (Action<Collider2D>)Delegate.CreateDelegate(typeof(Action<Collider2D>), cd, typeof(collisionDetection).GetMethod("OnTriggerEnter2D", Inst));
        collisionDetection.MAXLIFE = 4;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.invTimer = 0f;
        collisionDetection.cloakTimer = 0f;
        made.Add(ship); made.Add(cd.explosionAnimation); made.Add(cd.boostText.gameObject); made.Add(cd.hypeText.gameObject); made.Add(cd.boost);
        EliteSystem.PlayerOverride = ship.transform;
    }

    static void Clear()
    {
        foreach (var e in Object.FindObjectsByType<EnemyIdentity>(FindObjectsSortMode.None)) Object.DestroyImmediate(e.gameObject);
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
        foreach (var name in new[] { "~fx", "~TestExplosion(Clone)", "~PickupBurst" })
            for (var go = GameObject.Find(name); go != null; go = GameObject.Find(name)) Object.DestroyImmediate(go);
        ship = null;
    }

    static GameObject Hazard(Vector2 at, float size = .4f, string tag = "Enimey")
    {
        var go = new GameObject("~burstHazard");
        go.tag = tag;
        go.transform.position = new Vector3(at.x, at.y, 0f);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = Vector2.one * size;
        ClearTarget.Ensure(go).SetRadius(size * .5f);
        SpawnFootprint.Attach(go, Vector2.one * size * .5f);
        made.Add(go);
        return go;
    }

    static void Hit(string name, string tag = "Enimey")
    {
        var go = new GameObject(name, typeof(CircleCollider2D));
        go.tag = tag;
        go.transform.position = ship.transform.position + Vector3.right * .3f;
        trigger(go.GetComponent<Collider2D>());
        if (go != null) Object.DestroyImmediate(go);
    }

    static void Run(float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += Dt) EnemyShove.Step(Dt); }

    static EliteDef AnyElite() { foreach (var d in EliteCatalog.All) return d; return null; }

    // ---- 1 -------------------------------------------------------------------

    static void TheWindowIsAQuarterSecond()
    {
        Fresh();
        Check("a fresh ship has no window", !PlayerInvuln.Active && PlayerInvuln.HullAlpha == 1f);
        LevelUpBurst.Fire(ship.transform);
        Check("the resume opens the window (" + PlayerInvuln.LevelUpSafeRemaining.ToString("F2") + " s) and it is no shield or cloak",
              PlayerInvuln.Active && Mathf.Approximately(PlayerInvuln.LevelUpSafeRemaining, .25f) && !collisionDetection.Invulnerable && PlayerInvuln.Remaining == 0f);
        Check("the hull stays solid inside it", PlayerInvuln.HullAlpha == 1f);

        PlayerInvuln.TickUnscaled(0f);
        Check("a frozen frame (dt 0) spends none of it", Mathf.Approximately(PlayerInvuln.LevelUpSafeRemaining, .25f));
        PlayerInvuln.TickUnscaled(.12f);   // the resume frame itself (a hitch) is not drained
        Check("the frame that opens the window is not drained, whatever its length", Mathf.Approximately(PlayerInvuln.LevelUpSafeRemaining, .25f));
        PlayerInvuln.TickUnscaled(.2f);
        Hit("alien1(Clone)");
        Hit("BossShot");
        Hit("rock", "Astr");
        Check("a hit at 0.2 s does nothing: rocks, enemies and boss shots cost no heart (" + collisionDetection.lifeCounter + ")",
              collisionDetection.lifeCounter == 0 && PlayerInvuln.Active && PlayerInvuln.Remaining == 0f && !buttonClicks.playerDied);
        PlayerInvuln.TickUnscaled(.1f);
        Check("at 0.3 s the window is over", !PlayerInvuln.Active && PlayerInvuln.LevelUpSafeRemaining == 0f);
        Hit("alien2(Clone)");
        Check("a hit at 0.3 s lands (a heart lost, the usual 2 s post-hit window starts)",
              collisionDetection.lifeCounter == 1 && Mathf.Approximately(PlayerInvuln.Remaining, PlayerInvuln.PostHitInvulnSeconds));

        // the per-frame tick the game runs drains it on real time
        Fresh();
        LevelUpBurst.Fire(ship.transform);
        var tick = (Action)Delegate.CreateDelegate(typeof(Action), cd, typeof(collisionDetection).GetMethod("turnTextsOff", Inst));
        tick();
        Check("collisionDetection's running-frame tick runs it down (never up)", PlayerInvuln.LevelUpSafeRemaining <= .25f);
        PlayerInvuln.Reset();
        Check("a new run clears it", !PlayerInvuln.Active);
    }

    static void TheWindowNeverShortensAnother()
    {
        Fresh();
        PlayerInvuln.BeginPostHit();
        float before = PlayerInvuln.Remaining;
        LevelUpBurst.Fire(ship.transform);
        Check("the post-hit window running is untouched by the level-up one", Mathf.Approximately(PlayerInvuln.Remaining, before));
        Fresh();
        PlayerInvuln.BeginLevelUpSafe();
        PlayerInvuln.TickUnscaled(.01f);
        PlayerInvuln.TickUnscaled(.1f);
        PlayerInvuln.BeginLevelUpSafe();
        Check("a second resume refreshes to the full quarter second, never beyond",
              Mathf.Approximately(PlayerInvuln.LevelUpSafeRemaining, .25f));
    }

    // ---- 2 -------------------------------------------------------------------

    static void EnemiesInRangeMoveAway()
    {
        Fresh();
        var close = Hazard(Ship + new Vector2(.1f, .9f));
        var mid = Hazard(Ship + new Vector2(-1.2f, 1.6f));
        var outside = Hazard(Ship + new Vector2(3.3f, .6f));
        var rock = Hazard(Ship + new Vector2(-.9f, -.6f), .5f, "Astr");
        Vector3 closeAt = close.transform.position, midAt = mid.transform.position, outAt = outside.transform.position, rockAt = rock.transform.position;
        int moved = ShieldShockwave.Burst(Ship, .3f, LevelUpBurst.Radius);
        Run(ShieldShockwave.PushSeconds + .1f);
        float closeD = ((Vector2)close.transform.position - Ship).magnitude - ((Vector2)closeAt - Ship).magnitude;
        float midD = ((Vector2)mid.transform.position - Ship).magnitude - ((Vector2)midAt - Ship).magnitude;
        float rockD = ((Vector2)rock.transform.position - Ship).magnitude - ((Vector2)rockAt - Ship).magnitude;
        Check("three bodies inside the ring moved (" + moved + ")", moved == 3);
        Check("each is further from the ship: close +" + closeD.ToString("F2") + ", mid +" + midD.ToString("F2") + ", rock +" + rockD.ToString("F2"),
              closeD > .3f && midD > .1f && rockD > .2f);
        Check("the one nearer the hull is thrown harder than the one near the ring's edge", closeD > midD * .8f || closeD > 1f);
        Check("a body just outside the ring stays where it was", outside.transform.position == outAt);
    }

    static void BossesAndParkedElitesHold()
    {
        Fresh();
        var boss = Hazard(Ship + new Vector2(.4f, 1.3f), 1.2f);
        boss.AddComponent<BossTarget>();
        var def = AnyElite();
        var pad = new GameObject("~Pad").transform;
        pad.position = new Vector3(Ship.x + .5f, Ship.y + .8f, 0f);
        made.Add(pad.gameObject);
        var site = new LandingSite { anchor = pad, local = Vector3.zero, scale = .3f, order = -420, id = 1 };
        var parked = EliteShip.Create(def, site, 30f, new Vector2(-1.5f, 1.5f));
        EliteSystem.Step(Dt);
        Vector3 bossAt = boss.transform.position, parkedAt = parked.transform.position;
        int moved = ShieldShockwave.Burst(Ship, .3f, LevelUpBurst.Radius);
        for (int i = 0; i < 30; i++) { EnemyShove.Step(Dt); EliteSystem.Step(Dt); }
        Check("a boss and a parked elite beside the ship do not move (" + moved + ")", moved == 0 && boss.transform.position == bossAt &&
              parked.State == EliteState.Parked && parked.transform.position == parkedAt);

        Fresh();
        var flying = EliteShip.CreateInPlay(def, Ship + new Vector2(.9f + def.hullRadius, .6f));
        flying.AttackCooldown = 99f;
        flying.Velocity = Vector2.zero;
        Vector2 away = (flying.Position - Ship).normalized;
        moved = ShieldShockwave.Burst(Ship, .3f, LevelUpBurst.Radius);
        Check("an elite in play is kicked away from the ship (" + flying.Velocity.magnitude.ToString("F1") + " u/s)",
              moved == 1 && Vector2.Dot(flying.Velocity.normalized, away) > .5f);
    }

    // ---- 3 -------------------------------------------------------------------

    static void ShotsInRangeAreCleared()
    {
        Fresh();
        var def = new EliteDef { key = "test_burst", world = "verdant", shotSize = .22f, shotColor = "#FF4FD8", shotCore = "#FFFFFF",
                                 lobSeconds = .8f, poolSeconds = 2.5f, hazardCount = 6, hazardSpeed = 1.5f };
        def.Resolve();
        ShotSkins.ResetForTests();
        var near = EliteSystem.Shots.Fire(null, def, EliteShots.Kind.Bolt, Ship + new Vector2(.8f, .7f), new Vector2(0f, -.5f));
        var near2 = EliteSystem.Shots.Fire(null, def, EliteShots.Kind.Bolt, Ship + new Vector2(-1.6f, -.2f), new Vector2(0f, -.5f));
        var far = EliteSystem.Shots.Fire(null, def, EliteShots.Kind.Bolt, Ship + new Vector2(3.6f, .5f), new Vector2(0f, -.5f));
        Check("fixture: three shots in flight", near != null && near2 != null && far != null && HostileShots.ActiveCount >= 3);
        LevelUpBurst.Fire(ship.transform);
        Check("the shots inside the ring are cleared (" + LevelUpBurst.LastCleared + ")", LevelUpBurst.LastCleared == 2 && !((IHostileShot)near).ShotCollidable && !((IHostileShot)near2).ShotCollidable);
        Check("... the one outside it flies on", ((IHostileShot)far).ShotCollidable);
        Check("... and none was pushed (the burst never queues a shot shove): " + ShieldShockwave.LastShotsPushed, ShieldShockwave.LastShotsPushed == 0);
    }

    static void PickupsAreUntouched()
    {
        Fresh();
        var dust = Hazard(Ship + new Vector2(.6f, .4f), .3f, "pickUp");
        var atom = Hazard(Ship + new Vector2(-.7f, .8f), .3f, "pickUp");
        Vector3 a = dust.transform.position, b = atom.transform.position;
        LevelUpBurst.Fire(ship.transform);
        Run(ShieldShockwave.PushSeconds + .1f);
        Check("star dust and atoms beside the ship are not pushed", dust.transform.position == a && atom.transform.position == b);
    }

    static void NothingIsScoredOrKilled()
    {
        Fresh();
        var bodies = new List<GameObject>();
        for (int i = 0; i < 6; i++) bodies.Add(Hazard(Ship + new Vector2(-1f + i * .4f, .6f + (i % 2) * .5f)));
        long total = RunScore.Total;
        int kills = EliteShip.Kills, live = ClearTarget.Count;
        float dust = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
        LevelUpBurst.Fire(ship.transform);
        Run(ShieldShockwave.PushSeconds + .3f);
        bool alive = true;
        foreach (var g in bodies) alive &= g != null && g.activeInHierarchy && g.GetComponent<ClearTarget>().enabled;
        Check("no score (" + RunScore.Total + ") and no star dust", RunScore.Total == total && Mathf.Approximately(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey), dust));
        Check("nothing destroyed: every hazard is still a live target", alive && ClearTarget.Count == live && EliteShip.Kills == kills);
    }

    static void NoColumnNoCrashNoAchievement()
    {
        Fresh();
        released = 0;
        AchievementEvents.ShieldReleased += OnReleased;
        var column = Hazard(Ship + new Vector2(0f, 3.8f));   // straight above the ship, far out of the ring
        Vector3 columnAt = column.transform.position;
        var a = Hazard(Ship + new Vector2(.7f, .4f));
        var b = Hazard(Ship + new Vector2(1.6f, 1.0f));
        LevelUpBurst.Fire(ship.transform);
        Run(ShieldShockwave.PushSeconds + .3f);
        AchievementEvents.ShieldReleased -= OnReleased;
        Check("the ship's column above the ring is not swept (the shield's column push is off)", column.transform.position == columnAt);
        Check("no crash damage rides the shoved bodies: both survive", a != null && b != null && a.activeInHierarchy && b.activeInHierarchy && ShieldShockwave.LastRailDoomed == 0);
        Check("no shield-released achievement event", released == 0);
        Check("the ring shows (ring only, no column streak)", ShieldShockwaveFx.Instance != null && ShieldShockwaveFx.Instance.RingShowing && !ShieldShockwaveFx.Instance.StreakShowing);
        float widest = 0f;
        var fx = ShieldShockwaveFx.Instance;
        for (int i = 0; i < 30 && fx != null; i++) { fx.Tick(Dt); if (fx.RingShowing) widest = Mathf.Max(widest, fx.RingWorldRadius); }
        Check("the ring grows to the burst radius (" + widest.ToString("F2") + " of " + LevelUpBurst.Radius + " u)", widest > LevelUpBurst.Radius * .97f && widest <= LevelUpBurst.Radius * 1.02f);
    }
}
