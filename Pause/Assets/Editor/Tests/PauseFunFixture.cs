using UnityEditor.SceneManagement;
using UnityEngine;

// The shared board for the pause suites (PauseLineTest, PerfectPauseTest, ExhaleTest, ...): an empty scene with a camera,
// a real scoring run, the health bars and the pause rules on, a pilot for the elites. EnemyHpBarsTest's fixture.
public static class PauseFunFixture
{
    public static readonly Vector3 Far = new Vector3(-2f, -3.5f, 0f);
    public static Transform Pilot;

    public static void Flags()
    {
        FeatureFlags.ClearForTests();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        FeatureFlags.Set(FeatureFlags.EnemyHpBars, true);
        FeatureFlags.Set(FeatureFlags.EnemyHpCurve, false);
    }

    public static void Fresh()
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
        score.RunHasStarted = true;
        moveBackGround.speed = .1f;   // HUD 10: no speed multiplier
        Time.timeScale = 1f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        Pilot = new GameObject("~Pilot").transform;
        Pilot.position = new Vector3(0f, -2.5f, 0f);
        EliteSystem.PlayerOverride = Pilot;
        LandingSites.Override = null;
        EliteFight.Reset();
        EnemyHp.StageOverride = 0; EnemyHp.ProgressOverride = 0f; EnemyHp.PowerOverride = 0f;
        PauseBlink.ResetCounts();
        BlinkWords.ResetCounts();
        PerfectPause.BeginRun();
        AltitudeShipFx.Reset();
        Flags();
    }

    public static void Cleanup()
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
        PerfectPause.FrameOverride = null; PerfectPause.ClockOverride = null; PerfectPause.VulnerableOverride = null;
        PerfectPause.BeginRun();
        AltitudeShipFx.ShipOverride = null;
        AltitudeShipFx.Reset();
        BlinkWords.Hook = null;
        score.RunHasStarted = false;
        Time.timeScale = 1f;
    }

    public static GameObject Enemy(Vector3 at, EnemyRole role = EnemyRole.Alien)
    {
        var go = EnemyFactory.Create(EnemyRoster.One(0, role), at, Quaternion.identity, 1f, true);
        ClearTarget.Ensure(go);
        return go;
    }

    public static EliteShip Elite(Vector2 at)
    {
        var e = EliteShip.CreateInPlay(EliteCatalog.Find("space_elite_eventide_bastion"), at);
        e.AttackCooldown = 999f;
        return e;
    }

    public static BossEncounter Boss()
    {
        BossEncounter.Begin(0, null);
        var b = BossEncounter.Instance;
        b.Step(.1f, 1f);
        for (int i = 0; i < 400 && b.State == BossEncounter.Phase.Intro; i++) b.Step(.1f, 1f);
        return b;
    }

    public static Collider2D BossBody()
    {
        var actor = Object.FindFirstObjectByType<BossActor>();
        if (actor == null) return null;
        foreach (var c in actor.GetComponentsInChildren<Collider2D>())
            if (c.GetComponent<IShipAttackTarget>() != null) return c;
        return null;
    }
}
