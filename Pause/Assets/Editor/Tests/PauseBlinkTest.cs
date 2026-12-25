using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// ONLY A PAID PAUSE IS THE PAUSE ATTACK (PauseBlink, TeleportFx.Play(from, to, kind), movePlayer).
//   the hole    with no pauses left the ship still blinks once a second, and every landing used to take 8 % of a boss
//   the rule    Paid = the full pause attack; Free (the game's own free presses) = a safe reposition, no damage;
//               Unpaid (no pause left) = a reposition only: no damage, no safe window, no x2 window
//   unchanged   a paid blink: an ordinary enemy erased, an elite's 30 %, a boss's 8 %, no cap, no boss i-frames
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites PauseBlinkTest
public static class PauseBlinkTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BLINK] PASS  " : "[BLINK] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        EliteDef.ScaleOverride = 0;
        try
        {
            TheRule();
            OrdinaryEnemies();
            Elites();
            SpammingABossAtZeroPauses();
            TheGamesFreePresses();
            Wiring();
        }
        finally
        {
            FeatureFlags.ClearForTests();
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            EnemyHp.StageOverride = -1; EnemyHp.ProgressOverride = -1f; EnemyHp.PowerOverride = -1f;
            PlayerInvuln.Reset();
            EnemyHpBar.ResetPool();
            BossEncounter.ResetRun();
            EliteSystem.PlayerOverride = null;
            EliteSystem.Clear();
            RunScore.EndRun(RunScore.RunId);
            Time.timeScale = 1f;
        }
        Debug.Log("[BLINK] failures: " + fails);
        return fails;
    }

    // ---- fixtures (EnemyHpBarsTest's) ----

    static void Flags()
    {
        FeatureFlags.ClearForTests();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        FeatureFlags.Set(FeatureFlags.EnemyHpBars, true);
        FeatureFlags.Set(FeatureFlags.EnemyHpCurve, false);
    }

    static void Fresh()
    {
        EnemyHpBar.ResetPool();
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        BossRails.Reset();
        PlayField.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .25f;
        Time.timeScale = 1f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -2.5f, 0f);
        EliteSystem.PlayerOverride = pilot;
        LandingSites.Override = null;
        EliteFight.Reset();
        EnemyHp.StageOverride = 0; EnemyHp.ProgressOverride = 0f; EnemyHp.PowerOverride = 0f;
        PauseBlink.ResetCounts();
        Flags();
    }

    static GameObject Enemy(Vector3 at)
    {
        var go = EnemyFactory.Create(EnemyRoster.One(0, EnemyRole.Alien), at, Quaternion.identity, 1f, true);
        ClearTarget.Ensure(go);
        return go;
    }

    static BossEncounter StartBoss()
    {
        Fresh();
        BossEncounter.Begin(0, null);
        var b = BossEncounter.Instance;
        b.Step(.1f, 1f);
        for (int i = 0; i < 400 && b.State == BossEncounter.Phase.Intro; i++) b.Step(.1f, 1f);
        return b;
    }

    static readonly Vector3 Far = new Vector3(-2f, -3.5f, 0f);

    // ---- cases ----

    static void TheRule()
    {
        Check("a pause in hand: paid", PauseBlink.Classify(true, false, false, false, false) == BlinkKind.Paid);
        Check("the last pause already spent this very frame (script order): paid", PauseBlink.Classify(false, true, false, false, false) == BlinkKind.Paid);
        Check("no pause left, the once-a-second blink: unpaid", PauseBlink.Classify(false, false, false, false, false) == BlinkKind.Unpaid);
        Check("a press the game made free is Free, with pauses in hand or without",
              PauseBlink.Classify(true, false, true, false, false) == BlinkKind.Free && PauseBlink.Classify(false, false, true, false, false) == BlinkKind.Free);
        Check("a first-time hint's own blink is the lesson: it strikes", PauseBlink.Classify(false, false, false, true, false) == BlinkKind.Paid);
        Check("a PERFECT lift counts as paid, even with none left and on a free press",
              PauseBlink.Classify(false, false, false, false, true) == BlinkKind.Paid && PauseBlink.Classify(false, false, true, false, true) == BlinkKind.Paid);
        Check("only Paid damages; only Unpaid has no safe window",
              PauseBlink.Damages(BlinkKind.Paid) && !PauseBlink.Damages(BlinkKind.Free) && !PauseBlink.Damages(BlinkKind.Unpaid) &&
              PauseBlink.Safe(BlinkKind.Paid) && PauseBlink.Safe(BlinkKind.Free) && !PauseBlink.Safe(BlinkKind.Unpaid));
        Fresh();
        score.pauseCounter = 0;
        Check("the run with no pauses and nothing scripted: the blink is Unpaid", PauseBlink.Current() == BlinkKind.Unpaid);
        score.pauseCounter = 2;
        Check("... with two pauses: Paid", PauseBlink.Current() == BlinkKind.Paid);
    }

    static void OrdinaryEnemies()
    {
        Fresh();
        var at = new Vector3(.4f, 1f, 0f);
        var go = Enemy(at);
        long before = RunScore.Total;
        int kills = TeleportFx.Kills;
        TeleportFx.Play(Far, at, BlinkKind.Unpaid);
        Check("an UNPAID blink onto an ordinary enemy leaves it alive and pays nothing", go != null && TeleportFx.Kills == kills && RunScore.Total == before);
        Check("... and gives no safe window: the ship just moved", !PlayerInvuln.PauseSafeActive);
        Check("... and opens no x2 window", RunScore.PauseKillMultiplier == 1);
        TeleportFx.Play(Far, at, BlinkKind.Free);
        Check("a FREE blink leaves it alive too", go != null && TeleportFx.Kills == kills && RunScore.Total == before);
        Check("... but keeps the safe quarter second (the pilot did not choose that freeze)", PlayerInvuln.PauseSafeActive);
        PlayerInvuln.Reset();
        TeleportFx.Play(Far, at, BlinkKind.Paid);
        Check("a PAID blink erases it and pays, as before", go == null && TeleportFx.Kills == kills + 1 && RunScore.Total > before && PlayerInvuln.PauseSafeActive);
        Fresh();
        var again = Enemy(at);
        TeleportFx.Play(Far, at);
        Check("the two-argument Play is the paid one (the cold open, old callers)", again == null);
    }

    static void Elites()
    {
        Fresh();
        var e = EliteShip.CreateInPlay(EliteCatalog.Find("space_elite_eventide_bastion"), new Vector2(0f, 1f));
        e.AttackCooldown = 999f;
        float max = e.MaxHp;
        for (int i = 0; i < 10; i++) TeleportFx.Play(Far, e.Position, BlinkKind.Unpaid);
        for (int i = 0; i < 10; i++) TeleportFx.Play(Far, e.Position, BlinkKind.Free);
        TeleportFx.Play(e.Position + new Vector2(.1f, 0f), e.Position, BlinkKind.Unpaid);   // (a nudge onto it)
        Check("twenty unpaid and free blinks on an elite cost it nothing (" + e.HpLeft + " of " + max + ")", Mathf.Abs(e.HpLeft - max) < .01f && e.BlinkGuard <= 0f);
        TeleportFx.Play(Far, e.Position, BlinkKind.Paid);
        Check("a paid blink still takes its 30 %", Mathf.Abs(e.HpLeft - max * (1f - PauseAttackTuning.EliteShare)) <= 1f);
    }

    static void SpammingABossAtZeroPauses()
    {
        var b = StartBoss();
        Check("(setup: the boss is fighting)", b.State == BossEncounter.Phase.Fight);
        var actor = Object.FindFirstObjectByType<BossActor>();
        Collider2D body = null;
        if (actor != null)
            foreach (var c in actor.GetComponentsInChildren<Collider2D>())
                if (c.GetComponent<IShipAttackTarget>() != null) { body = c; break; }
        Check("(setup: the boss has a body to land on)", body != null);
        if (body == null) return;
        Vector3 on = body.bounds.center;
        float max = b.MaxHp;
        score.pauseCounter = 0;
        for (int i = 0; i < 30; i++)
        {
            // thirty seconds of lift-and-tap on the boss with no pause left, exactly as movePlayer classifies it
            BlinkKind kind = PauseBlink.Classify(score.pauseCounter > 0, false, false, false, false);
            TeleportFx.Play(Far, on, kind);
        }
        Check("THE HOLE IS CLOSED: thirty no-pause blinks on the boss take nothing (" + b.HpLeft + " of " + max + ")", Mathf.Abs(b.HpLeft - max) < .01f);
        Check("... and none of them made the ship safe", !PlayerInvuln.PauseSafeActive);
        for (int i = 0; i < 10; i++) TeleportFx.Play(Far, on, BlinkKind.Free);
        Check("ten free presses on it take nothing either", Mathf.Abs(b.HpLeft - max) < .01f);
        TeleportFx.Play(Far, on, BlinkKind.Paid);
        Check("a PAID blink still takes 8 % (" + b.HpLeft + ")", Mathf.Abs(b.HpLeft - max * (1f - PauseAttackTuning.BossShare)) <= 26f);
        TeleportFx.Play(Far, on, BlinkKind.Paid);
        Check("... and the next paid one another 8 % at once: no cap, no boss i-frames",
              Mathf.Abs(b.HpLeft - max * (1f - 2f * PauseAttackTuning.BossShare)) <= 26f && BossConfig.HitInvulnerableSeconds == 0f);
    }

    static void TheGamesFreePresses()
    {
        Fresh();
        BossEncounter.Begin(0, null);
        var b = BossEncounter.Instance;
        b.Step(.1f, 1f);
        score.pauseCounter = 3;
        Check("the boss's entrance makes the press free: with pauses in hand the blink is Free, not Paid",
              b.State == BossEncounter.Phase.Intro && BossEncounter.FreePress && PauseBlink.GameFreePress && PauseBlink.Current() == BlinkKind.Free);
        for (int i = 0; i < 400 && b.State == BossEncounter.Phase.Intro; i++) b.Step(.1f, 1f);
        Check("... and so is the FIRST press of the fight (it used to be a free 8 %)",
              b.State == BossEncounter.Phase.Fight && BossEncounter.FreePress && PauseBlink.Current() == BlinkKind.Free);
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/PauseBlink.cs"));
        bool all = true;
        foreach (string owner in new[] { "BossEncounter", "Planetfall", "Liftoff", "PortalArrival", "OrbitSling", "DronePicks", "ReviveOffer" })
            all &= src.Contains(owner + ".FreePress");
        Check("every free press the game gives is counted: boss, planetfall, lift-off, portal arrival, sling, pick / chest, revive", all);
    }

    static void Wiring()
    {
        string ship = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs"));
        Check("movePlayer classifies every blink and hands the kind to TeleportFx", ship.Contains("PauseBlink.Current()") && ship.Contains("TeleportFx.Play(before, land, kind)"));
        Check("... and only a paid one opens the x2 window", ship.Contains("kind == BlinkKind.Paid") && !ship.Contains("pauseAvailable"));
        string fx = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/TeleportFx.cs"));
        int gate = fx.IndexOf("!PauseBlink.Damages(kind)"), strike = fx.IndexOf("Strike(to);");
        Check("TeleportFx returns before any strike when the blink was not paid for", gate > 0 && strike > gate);
    }
}
