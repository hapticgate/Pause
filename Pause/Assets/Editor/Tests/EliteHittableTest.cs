using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// IF IT LOOKS LIKE IT IS IN THE FIGHT, IT CAN BE HIT (EliteShip.Reach.cs; docs/altitude-change.md). Every phase an elite used
// to be drawn at full size and be immune in: the sweep in from each side, the break-off, the quiet leave, the last-heart exit,
// the escape boost, the second half of a lift-off and a roamer at the edge; kills in each, their rewards and cleanup; no
// contact damage before it has joined; and a step through every world's dogfight and launch.
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites EliteHittableTest
public static class EliteHittableTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[EHT] PASS  " : "[EHT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    static Transform pilot;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EliteCatalog.Reload();
            EnterFromEverySide();
            BreakOffAndQuietLeave();
            LastHeartExit();
            EscapeBoost();
            LiftOff();
            RoamerAtTheEdge();
            NoContactBeforeJoining();
            PauseAgainstArriving();
            EveryWorld();
        }
        finally
        {
            EliteShip.ForcedExit = EliteExit.None;
            EliteFight.Reset();
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            EntryShadows.Reset();
            EliteDogfight.Reset();
            RunScore.EndRun(RunScore.RunId);
            buttonClicks.playerDied = false;
            collisionDetection.lifeCounter = 0;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[EHT] failures: " + fails);
        return fails;
    }

    // ---- fixtures -----------------------------------------------------------

    static void Fresh(int world = 1)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, Mathf.Max(0, world));
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .05f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        EntryShadows.Reset();
        RunScore.BeginRun(true, true);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.5f;
        cam.aspect = 9f / 19.5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        EliteFight.Reset();
        EliteShip.ForcedExit = EliteExit.None;
        Random.InitState(4242);
    }

    static bool Alive(EliteShip e) => e != null && e.State != EliteState.Dead;

    static EliteDef AnyDef()
    {
        foreach (var d in EliteCatalog.All) if (!d.armored && d.hurtHide && !EliteBrains.Create(d.brain).Roams) return d;
        return EliteCatalog.All[0];
    }

    static bool Open(EliteShip e)
    {
        var t = e.GetComponent<ClearTarget>();
        return e.Hittable && e.Collider.enabled && e.CompareTag("Enimey") && t != null && t.enabled;
    }

    static bool Shut(EliteShip e)
    {
        var t = e.GetComponent<ClearTarget>();
        return !e.Hittable && !e.Collider.enabled && !e.CompareTag("Enimey") && (t == null || !t.enabled) && (e.Bar == null || !e.Bar.Showing);
    }

    // One frame's rule: open exactly while it can be hit, and the bar with it.
    static bool Consistent(EliteShip e) => e.Hittable ? Open(e) && (e.Bar == null || e.Bar.Showing) : Shut(e);

    // Weapon hits until a heart is lost (its outer layers soak the first ones).
    static bool Hit(EliteShip e)
    {
        int hearts = e.Hearts, q = e.TotalQuarters;
        for (int i = 0; i < 60 && Alive(e) && e.Hearts == hearts; i++)
            e.TakeHeartDamage(EliteDamage.PlayerWeapon, e.Position + Vector2.left * .3f, 1f);
        return Alive(e) && e.Hearts == hearts - 1 && e.TotalQuarters < q;
    }

    // A full normal kill: counted and paid once, everything it held let go.
    static void Kill(EliteShip e, string what)
    {
        int kills = EliteShip.Kills, paid = EliteRewards.Paid, escapes = EliteShip.Escapes, quiet = EliteShip.QuietExits;
        long score = RunScore.Total;
        var go = e.gameObject;
        e.TakeHeartDamage(EliteDamage.PlayerWeapon, e.Position, 999f);
        bool targets = false;
        foreach (var t in ClearTarget.Live) if (t != null && t.Elite == e) targets = true;
        Check(what + ": a kill is a full kill (counted, paid once, no escape, no quiet exit, score " + score + " -> " + RunScore.Total + ")",
              EliteShip.Kills == kills + 1 && EliteRewards.Paid == paid + 1 && EliteShip.Escapes == escapes && EliteShip.QuietExits == quiet && RunScore.Total > score);
        Check(what + ": ... and nothing is left of it (live list, target, health bar)",
              !EliteShip.Live.Contains(e) && !targets && EliteDirector.AliveCount == EliteShip.Live.Count && (go == null || e.Bar == null || !e.Bar.Showing));
    }

    // ---- 1. the way in -------------------------------------------------------

    static void Ways(EliteDef def, int way, out Vector2 from, out Vector2 to)
    {
        float edge = EliteSystem.RailEdge - def.hullRadius - .6f, half = EliteSystem.ViewHalfWidth + def.cellWorldSize;
        float top = EliteSystem.ViewTop, bottom = EliteSystem.ViewBottom, y = 1.2f;
        if (way == 0) { from = new Vector2(-half, y); to = new Vector2(-edge, y); }
        else if (way == 1) { from = new Vector2(half, y); to = new Vector2(edge, y); }
        else if (way == 2) { from = new Vector2(.6f, top + def.cellWorldSize); to = new Vector2(.6f, y); }
        else { from = new Vector2(edge, bottom - def.cellWorldSize); to = new Vector2(edge, y); }
    }

    static readonly string[] WayName = { "from the left", "from the right", "from the top", "from behind" };

    static void EnterFromEverySide()
    {
        for (int way = 0; way < 4; way++)
        {
            Fresh();
            var def = AnyDef();
            Ways(def, way, out var from, out var to);
            var e = EliteShip.CreateDogfight(def, from, to, .2f);
            e.AttackCooldown = 999f;
            string w = "entering " + WayName[way];
            Check(w + ": off the view it is not a target and shows no bar", Shut(e));
            int bad = 0, early = 0, contact = 0;
            bool hit = false;
            for (int i = 0; i < 300 && e.State == EliteState.Hide; i++)
            {
                EliteSystem.Step(Dt);
                if (e.State != EliteState.Hide) break;
                if (!Consistent(e) || e.Hittable != (e.HidePhase == 2 && e.InView)) bad++;
                if (!e.Hittable) continue;
                early++;
                if (e.ContactLive) contact++;
                if (!hit) hit = Hit(e) && e.State == EliteState.Hide && e.Flinching;
            }
            Check(w + ": hittable as soon as its hull is in the view (" + early + " frames before its station, " + bad + " wrong), no contact yet (" + contact + ")",
                  bad == 0 && early > 2 && contact == 0);
            Check(w + ": an early hit lands and flinches it, and it flies on to its station", hit && e.State == EliteState.Follow && Open(e) && e.ContactLive);

            Fresh();
            e = EliteShip.CreateDogfight(def, from, to, .2f);
            e.EntryShadowId = EntryShadows.CastFor(e.Hull.sprite, from, to, 5f, 5f, def.cellWorldSize);
            for (int i = 0; i < 300 && !e.Hittable; i++) EliteSystem.Step(Dt);
            Kill(e, w);
            EntryShadows.Step(null, EntryShadows.FadeOut + .05f);
            Check(w + ": ... its entry shadow goes with it (" + EntryShadows.Active + ")", EntryShadows.Active == 0);
        }
    }

    // ---- 2. breaking off and leaving ------------------------------------------

    static EliteShip Fighting(Vector2 at)
    {
        var e = EliteShip.CreateInPlay(AnyDef(), at);
        e.AttackCooldown = 999f;
        e.JoinDogfight();
        EliteSystem.Step(Dt);
        return e;
    }

    // Steps a leaving elite until it is off: hittable while it is in the view, never once out of it.
    static void FlyOff(EliteShip e, string w, bool quiet)
    {
        long score = RunScore.Total;
        int exits = EliteShip.QuietExits, escapes = EliteShip.Escapes;
        int bad = 0, open = 0, contact = 0, frames = 0;
        bool hit = false;
        while (Alive(e) && e.State == EliteState.Hide && e.HidePhase == 0 && frames++ < 400)
        {
            if (!Consistent(e) || e.Hittable != e.InView) bad++;
            if (e.ContactLive) contact++;
            if (e.Hittable)
            {
                open++;
                if (!hit && open > 2)
                {
                    Vector2 v = e.Velocity;
                    hit = Hit(e) && e.State == EliteState.Hide && e.HidePhase == 0;
                }
            }
            EliteSystem.Step(Dt);
        }
        Check(w + ": hittable until its hull has left the view (" + open + " frames, " + bad + " wrong), no contact (" + contact + ")", bad == 0 && open > 2 && contact == 0);
        Check(w + ": a hit on the way out lands and does not restart or stop the exit", hit && frames < 400);
        if (quiet)
            Check(w + ": ... gone with no penalty and no reward", !Alive(e) && EliteShip.QuietExits == exits + 1 && EliteShip.Escapes == escapes && RunScore.Total == score);
        else Check(w + ": ... and out of sight it is not a target", Alive(e) && Shut(e));
    }

    static void BreakOffAndQuietLeave()
    {
        Fresh();
        var e = Fighting(new Vector2(-.8f, 1.5f));
        Check("break-off: it breaks off, still hittable", e.BreakOff(1, .5f) && Open(e) && !e.ContactLive);
        FlyOff(e, "break-off", false);

        Fresh();
        e = Fighting(new Vector2(-.8f, 1.5f));
        e.BreakOff(1, .5f);
        EliteSystem.Step(Dt);
        Kill(e, "break-off");

        Fresh();
        e = Fighting(new Vector2(.8f, 1.5f));
        e.LeaveQuietly();
        FlyOff(e, "quiet leave", true);

        Fresh();
        e = Fighting(new Vector2(.8f, 1.5f));
        e.LeaveQuietly();
        EliteSystem.Step(Dt);
        Kill(e, "quiet leave");
    }

    static void LastHeartExit()
    {
        // (the first elite whose script makes the last-heart exit)
        EliteShip e = null;
        foreach (var def in EliteCatalog.All)
        {
            if (def.armored || !def.hurtHide || EliteBrains.Create(def.brain).Roams) continue;
            Fresh(def.WorldIndex);
            e = EliteShip.CreateInPlay(def, new Vector2(0f, 1.5f));
            e.AttackCooldown = 999f;
            for (int i = 0; i < 200 && Alive(e) && e.State != EliteState.Hide; i++)
            {
                e.TakeHeartDamage(EliteDamage.PlayerWeapon, e.Position + Vector2.left, 1f);
                EliteSystem.Step(Dt);
            }
            if (Alive(e) && e.State == EliteState.Hide) break;
        }
        Check("last heart: the scripted exit starts and it is still hittable on screen", Alive(e) && e.State == EliteState.Hide && e.InView && Open(e) && !e.ContactLive);
        if (Alive(e) && e.State == EliteState.Hide) Kill(e, "last-heart exit");
    }

    static void EscapeBoost()
    {
        foreach (var kind in new[] { EliteExit.ToCamera, EliteExit.BlowBy, EliteExit.DiveLoop, EliteExit.Afterburner })
        {
            Fresh();
            EliteShip.ForcedExit = kind;
            var e = EliteShip.CreateInPlay(AnyDef(), new Vector2(.5f, 1.2f));
            e.AttackCooldown = 999f;
            e.EngageLeft = 0f;
            int bad = 0, open = 0, far = 0;
            for (int i = 0; i < 200 && Alive(e); i++)
            {
                EliteSystem.Step(Dt);
                if (!Alive(e) || !e.EscapeBoosting) continue;
                bool want = e.InView && e.ExitDepth < EliteShip.FarDepth;
                if (!Consistent(e) || e.Hittable != want || e.ContactLive) bad++;
                if (e.Hittable) open++;
                if (e.ExitDepth >= EliteShip.FarDepth)
                {
                    far++;
                    if (e.ExitScale > .85f || e.Hull.sortingOrder >= EliteShip.PlayOrder || e.Hull.color.r > .85f) bad++;   // (it must LOOK far below)
                }
            }
            Check("escape " + kind + ": hittable while on screen at play size (" + open + " frames, far below " + far + ", wrong " + bad + ")",
                  bad == 0 && open > 2 && (kind != EliteExit.DiveLoop || far > 2));

            Fresh();
            EliteShip.ForcedExit = kind;
            e = EliteShip.CreateInPlay(AnyDef(), new Vector2(.5f, 1.2f));
            e.AttackCooldown = 999f;
            e.EngageLeft = 0f;
            for (int i = 0; i < 200 && Alive(e) && !e.EscapeBoosting; i++) EliteSystem.Step(Dt);
            EliteSystem.Step(Dt);
            if (Alive(e) && e.Hittable) Kill(e, "escape " + kind);
            else Check("escape " + kind + ": reachable a moment into the boost", false);
        }
    }

    // ---- 3. the lift-off ------------------------------------------------------

    static LandingSite Site(Vector2 at, bool emerge)
    {
        var anchor = new GameObject("~Pad").transform;
        anchor.position = at;
        return new LandingSite { anchor = anchor, local = Vector3.zero, scale = .3f, order = -420, id = 1, emerge = emerge };
    }

    static void LiftOff()
    {
        Check("the hover under the play layer is inside the hittable part of the lift", EliteShip.HoverShare > EliteShip.LiftHitShare);
        foreach (bool emerge in new[] { false, true })
        {
            Fresh();
            string w = emerge ? "lift-off (out of a dock)" : "lift-off (off a pad)";
            var e = EliteShip.Create(AnyDef(), Site(new Vector2(.6f, 2f), emerge), 1.2f, new Vector2(-1f, 1.5f));
            EliteSystem.Step(Dt);
            Check(w + ": parked it is small, dim, not a target and has no bar", e.State == EliteState.Parked && Shut(e) && e.HullScale < .45f && e.Hull.color.a < .8f);
            int bad = 0, before = 0, early = 0, contact = 0;
            float firstScale = 0f;
            bool hit = false;
            for (int i = 0; i < 400 && (e.State == EliteState.Parked || e.State == EliteState.LiftOff); i++)
            {
                EliteSystem.Step(Dt);
                if (e.State != EliteState.LiftOff) continue;
                float k = e.LaunchPhase - 1f;
                if (!Consistent(e) || e.Hittable != (k >= EliteShip.LiftHitShare && e.InView)) bad++;
                if (e.ContactLive) contact++;
                if (!e.Hittable) { before++; continue; }
                if (early++ == 0) firstScale = e.HullScale;
                if (!hit) hit = Hit(e) && e.State == EliteState.LiftOff;
            }
            Check(w + ": out of reach and small first (" + before + " frames), then early hits (" + early + " frames from scale " + firstScale.ToString("0.00") + "), " + bad + " wrong, no contact (" + contact + ")",
                  bad == 0 && before > 5 && early > 5 && contact == 0 && firstScale > .45f && firstScale < .85f);
            Check(w + ": the early hit landed and it still joins", hit && e.State == EliteState.Join && Open(e) && e.ContactLive);

            Fresh();
            e = EliteShip.Create(AnyDef(), Site(new Vector2(.6f, 2f), emerge), 1.2f, new Vector2(-1f, 1.5f));
            for (int i = 0; i < 400 && !e.Hittable; i++) EliteSystem.Step(Dt);
            Kill(e, w);

            Fresh();
            e = EliteShip.Create(AnyDef(), Site(new Vector2(.6f, 2f), emerge), 1.2f, new Vector2(-1f, 1.5f));
            for (int i = 0; i < 400 && !e.Hittable; i++) EliteSystem.Step(Dt);
            e.JoinDogfight();
            int quiet = EliteShip.QuietExits;
            e.LeaveQuietly();
            Check(w + ": sent home while in play it flies off instead of popping", Alive(e) && e.State == EliteState.Hide && Open(e));
            for (int i = 0; i < 400 && Alive(e); i++) EliteSystem.Step(Dt);
            Check(w + ": ... and leaves quietly", !Alive(e) && EliteShip.QuietExits == quiet + 1);
        }
    }

    static void RoamerAtTheEdge()
    {
        EliteDef def = null;
        foreach (var d in EliteCatalog.All) if (EliteBrains.Create(d.brain).Roams) { def = d; break; }
        Check("there is a roaming elite", def != null);
        if (def == null) return;
        Fresh(def.WorldIndex);
        var e = EliteShip.CreateInPlay(def, new Vector2(0f, 1f));
        e.AttackCooldown = 999f;
        for (int i = 0; i < 90; i++) EliteSystem.Step(Dt);
        e.Warp(new Vector2(EliteSystem.ViewHalfWidth, 1f));
        EliteSystem.Step(Dt);
        Check("a roamer over the rail but in the view is hittable, without contact (in view " + e.InView + ", offstage " + e.Offstage + ")",
              !e.InView || (Open(e) && (!e.Offstage || !e.ContactLive)));
        e.Warp(new Vector2(EliteSystem.ViewHalfWidth + def.cellWorldSize * 2f, 1f));
        EliteSystem.Step(Dt);
        Check("... and off the view it is not", e.InView || Shut(e));
    }

    // ---- 4. contact ------------------------------------------------------------

    static readonly MethodInfo Trigger = typeof(collisionDetection).GetMethod("OnTriggerEnter2D", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

    static collisionDetection PlayerRig()
    {
        var ship = new GameObject("ship3(Clone)", typeof(SpriteRenderer));
        ship.transform.position = pilot.position;
        ship.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        ship.AddComponent<BoxCollider2D>().isTrigger = true;
        var cd = ship.AddComponent<collisionDetection>();
        cd.explosionAnimation = new GameObject("~TestExplosion");
        cd.boostSound = ship.AddComponent<AudioSource>();
        cd.boostText = new GameObject("~boostText", typeof(RectTransform)).AddComponent<Text>();
        cd.hypeText = new GameObject("~hypeText", typeof(RectTransform)).AddComponent<Text>();
        cd.boost = new GameObject("~boost");
        cd.boost.SetActive(false);
        collisionDetection.MAXLIFE = 3;
        collisionDetection.lifeCounter = 0;
        return cd;
    }

    static void NoContactBeforeJoining()
    {
        Fresh();
        var cd = PlayerRig();
        var e = EliteShip.CreateDogfight(AnyDef(), new Vector2(0f, EliteSystem.ViewBottom - 2f), new Vector2(0f, 2f), .1f);
        for (int i = 0; i < 200 && !e.Hittable; i++) EliteSystem.Step(Dt);
        int q = e.TotalQuarters;
        Trigger.Invoke(cd, new object[] { e.Collider });
        Check("rising from behind through the pilot: no heart lost by either (" + collisionDetection.lifeCounter + ")", collisionDetection.lifeCounter == 0 && e.TotalQuarters == q);
        collisionDetection.atomCheck = true;
        Trigger.Invoke(cd, new object[] { e.Collider });
        Check("... a shield does not ram it either", e.TotalQuarters == q && Alive(e));
        collisionDetection.atomCheck = false;
        for (int i = 0; i < 300 && e.State == EliteState.Hide; i++) EliteSystem.Step(Dt);
        PlayerInvuln.Reset();
        Trigger.Invoke(cd, new object[] { e.Collider });
        Check("once it has joined, the ram counts as ever", e.ContactLive && collisionDetection.lifeCounter == 1);
    }

    // ---- the pause attack against one still arriving -----------------------------

    static EliteShip Arriving()
    {
        Fresh();
        var def = AnyDef();
        Ways(def, 0, out var from, out var to);
        var e = EliteShip.CreateDogfight(def, from, to, .2f);
        e.AttackCooldown = 999f;
        for (int i = 0; i < 300 && !e.Hittable; i++) EliteSystem.Step(Dt);
        Physics2D.SyncTransforms();
        return e;
    }

    static void PauseAgainstArriving()
    {
        var e = Arriving();
        Vector2 at = e.Position;
        float hp = e.HpLeft;
        TeleportFx.Play(at + Vector2.down * 4f, at, BlinkKind.Unpaid);
        Check("an unpaid blink onto an arriving elite never hurts it", e.Hittable && !e.ContactLive && e.HpLeft == hp);
        TeleportFx.Play(at + Vector2.down * 4f, at, BlinkKind.Paid);
        float after = e.HpLeft;
        TeleportFx.Play(at + Vector2.down * 4f, at, BlinkKind.Paid);
        Check("a paid blink onto it hurts it once (" + hp + " -> " + after + " -> " + e.HpLeft + ")", after < hp && e.HpLeft == after);

        e = Arriving();
        at = e.Position;
        hp = e.HpLeft;
        PauseLine.Reset();
        TeleportFx.Play(at + Vector2.down * 3f, at + Vector2.up * 3f, BlinkKind.Paid);
        Check("a paid blink's line across it hurts it once (" + PauseLine.LastElites + ")", PauseLine.LastElites == 1 && e.HpLeft < hp);
        PauseLine.Reset();

        e = Arriving();
        int frame = 100;
        PerfectPause.BeginRun();
        PerfectPause.FrameOverride = () => frame;
        PerfectPause.Track(e.Position + Vector2.down * .3f, Dt);
        int arriving = PerfectPause.Tracked;
        for (int i = 0; i < 300 && !e.ContactLive; i++) EliteSystem.Step(Dt);
        frame++;
        PerfectPause.Track(e.Position + Vector2.down * .3f, Dt);
        Check("one still arriving is no PERFECT PAUSE threat, a joined one is (" + arriving + ", " + PerfectPause.Tracked + ")", arriving == 0 && PerfectPause.Tracked == 1);
        PerfectPause.FrameOverride = null;
        PerfectPause.BeginRun();
    }

    // ---- 5. every world: never a full-size elite in the view that cannot be hit --------

    static void EveryWorld()
    {
        var worlds = new SortedDictionary<int, List<EliteDef>>();
        foreach (var d in EliteCatalog.All)
        {
            if (!worlds.TryGetValue(d.WorldIndex, out var list)) worlds[d.WorldIndex] = list = new List<EliteDef>();
            list.Add(d);
        }
        foreach (var kv in worlds)
        {
            int worst = 0, fullFrames = 0;
            float joined = 0f, extra = 0f;
            string worstWhat = "";
            foreach (var def in kv.Value)
                foreach (bool dogfight in new[] { true, false })
                {
                    Fresh(kv.Key);
                    EliteShip e;
                    if (dogfight)
                    {
                        EliteDogfight.Plan(def, -1, out var from, out var to);
                        e = EliteShip.CreateDogfight(def, from, to, .3f);
                    }
                    else e = EliteShip.Create(def, Site(new Vector2(.6f, 2.5f), true), 1.2f, new Vector2(-1f, 1.5f));
                    int run = 0;
                    for (int i = 0; i < 30 * 40 && Alive(e); i++)
                    {
                        // a dogfight: fight, break off, come back, fight, go home; a launch: fight, then boost away
                        if (dogfight && i == 90) e.BreakOff(1, .4f);
                        if (dogfight && i == 330) e.LeaveQuietly();
                        if (!dogfight && i == 240) e.EngageLeft = 0f;
                        if (i % 30 == 0) collisionDetection.lifeCounter = 0;
                        EliteSystem.Step(Dt);
                        if (!Alive(e)) break;
                        if (e.ContactLive) joined += Dt; else if (e.Hittable) extra += Dt;
                        bool full = e.State != EliteState.Parked && e.HullScale * e.ExitScale >= .8f && e.ExitDepth < EliteShip.FarDepth && e.InView;
                        if (full) fullFrames++;
                        run = full && !Open(e) ? run + 1 : 0;
                        if (run > worst) { worst = run; worstWhat = def.key + " " + (dogfight ? "dogfight " : "launch ") + e.State + " at " + e.Position; }
                    }
                }
            Debug.Log("[EHT] OPEN world " + kv.Key + ": joined " + joined.ToString("0.0") + " s, plus " + extra.ToString("0.0") + " s on the way in or out");
            Check("world " + kv.Key + ": no full-size elite in the view is untouchable for more than 2 frames (worst " + worst + " of " + fullFrames + " " + worstWhat + ")", worst <= 2 && fullFrames > 100);
        }
    }
}
