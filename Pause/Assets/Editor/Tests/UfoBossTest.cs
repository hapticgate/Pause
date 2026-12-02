using UnityEditor.SceneManagement;
using UnityEngine;

// "UFO: can kill bosses" (user, 2026-12-02: "how can ufo kill bosses ... it cannot"). The UFO's Abduct & Hurl used to
// reach the boss only within the beam's range (9 u from the nose): on a tall phone (20:9, the view 12.7 u high) the
// ship flying low sits ~9.5 u under the boss, and every cast then did NOTHING to it (0 damage), while the other ships
// still hit it. Against the REAL BossEncounter (its shell and hearts, the ultimate boss scale), in that view:
//   * with only its ultimate the UFO brings the boss to 0 HP, in no more casts than Neon Comet: each cast takes about 2.25 boss
//     hearts (user, 2026-12-02: "isn't 19 a lot": the beam's touch plus a hurl, UfoBeamBossWeight + UfoHurlBossWeight, x .75)
//   * from the 16:9 row too, and from low in the lane off to one side
//   * an ordinary enemy in reach is still lifted and hurled (the abduct fantasy), now AT the boss: it dies, and the
//     boss takes the beam's touch and the heavier hurl
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod UfoBossTest.Run
public static class UfoBossTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[UFOBOSS] PASS  " : "[UFOBOSS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const int Ufo = 13, Comet = 1;
    const float Tall = 9f / 20f, Wide = .5625f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            int ufoCasts = CastsToKill(Ufo, Tall, new Vector2(0f, -.9f), out float ufoPerCast);
            int cometCasts = CastsToKill(Comet, Tall, new Vector2(0f, -.9f), out float cometPerCast);
            Check("tall phone, ship low: the UFO's ultimate alone kills the boss (" + ufoCasts + " casts, " + ufoPerCast.ToString("F2") +
                  " boss damage a cast; Neon Comet " + cometCasts + " casts, " + cometPerCast.ToString("F2") + ")",
                  ufoCasts > 0 && ufoPerCast > 0f);
            Check("... in no more casts than Neon Comet (" + ufoCasts + " vs " + cometCasts + " casts)",
                  ufoCasts > 0 && cometCasts > 0 && ufoCasts <= cometCasts);
            float want = (ShipAttackRunner.UfoBeamBossWeight + ShipAttackRunner.UfoHurlBossWeight) * ShipAttackHits.UltimateBossDamageScale;
            Check("... about 2.25 boss hearts a cast, the beam's touch plus a hurl (" + ufoPerCast.ToString("F2") + ", want " + want.ToString("F2") + ")",
                  Mathf.Abs(ufoPerCast - want) < .01f && Mathf.Abs(want - 2.25f) < .01f);
            int side = CastsToKill(Ufo, Tall, new Vector2(.8f, -.9f), out float sidePerCast);
            Check("tall phone, ship low and off to the side: it still kills (" + side + " casts, " + sidePerCast.ToString("F2") + " a cast)", side > 0);
            int wide = CastsToKill(Ufo, Wide, new Vector2(0f, -.6f), out float widePerCast);
            Check("16:9, the ship's usual row: it kills (" + wide + " casts, " + widePerCast.ToString("F2") + " a cast)", wide > 0);
            LiftedBodyIsHurledAtTheBoss();
        }
        finally
        {
            BossEncounter.ResetRun();
            AttackPool.StopAll();
            EnemyShove.Clear();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[UFOBOSS] failures: " + fails);
        return fails;
    }

    // ---- rig -------------------------------------------------------------

    static Camera FreshScene(float aspect)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = CameraFit.ComputeSize(5f, 2.85f, 1000, Mathf.RoundToInt(1000f / aspect));   // the game's own fit
        cam.aspect = aspect;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = 0f;
        Time.timeScale = 1f;
        EnemyShove.Clear();
        BossEncounter.ResetRun();
        return cam;
    }

    // `at`: the ship's place as a share of the view's half extents (y -.9: near the bottom of the lane).
    static ShipPowerController Ship(int id, Camera cam, Vector2 at)
    {
        PlayerPrefs.SetInt("spawnShip", id);
        var go = new GameObject("ship" + id, typeof(SpriteRenderer));
        float h = cam.orthographicSize;
        go.transform.position = new Vector3(at.x * h * cam.aspect, at.y * h, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        return c;
    }

    static void Teardown(ShipPowerController c)
    {
        if (c == null) return;
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        AttackPool.StopAll();
        EnemyShove.Clear();
    }

    static BossEncounter Fight()
    {
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        BossEncounter.Begin(0, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        return e;
    }

    // Fires the ship's ultimate (nothing else: no drones, no powers) at a real boss until it is destroyed. The
    // encounter's clock is not stepped between casts, so the boss never escapes. Returns the casts (-1: not dead
    // after 80), and the boss damage a cast.
    static int CastsToKill(int id, float aspect, Vector2 at, out float perCast)
    {
        perCast = 0f;
        var cam = FreshScene(aspect);
        var c = Ship(id, cam, at);
        var e = Fight();
        int casts = -1;
        if (e.State != BossEncounter.Phase.Fight) { Check("(ship " + id + ": the boss fight is on)", false); Teardown(c); return -1; }
        float dealt = ShipAttackHits.BossDamageDealt;
        int n = 0;
        for (; n < 80 && !e.Destroyed; n++)
        {
            c.Runner.Fire();
            for (float t = 0f; t < 3f; t += Dt) c.Runner.Step(Dt);   // (a projectile ultimate flies on after its run ends)
            c.Runner.StopAll();
        }
        if (e.Destroyed) casts = n;
        perCast = n > 0 ? (ShipAttackHits.BossDamageDealt - dealt) / n : 0f;
        Teardown(c);
        BossEncounter.ResetRun();
        return casts;
    }

    // An ordinary enemy beside the ship is lifted and hurled at the boss (high up and off to one side, on a tall
    // phone): it dies, and the boss takes the hit.
    static void LiftedBodyIsHurledAtTheBoss()
    {
        var cam = FreshScene(Tall);
        var c = Ship(Ufo, cam, new Vector2(.8f, -.9f));
        var e = Fight();
        var enemy = new GameObject("enemy");
        enemy.tag = "Enimey";
        enemy.transform.position = c.transform.position + new Vector3(-.6f, 1.2f, 0f);
        ClearTarget.Ensure(enemy).SetRadius(.3f);
        float dealt = ShipAttackHits.BossDamageDealt;
        int hits = e.Hits;
        c.Runner.Fire();
        bool lifted = false;
        for (float t = 0f; t < 4f && c.Runner.ActiveRuns > 0; t += Dt)
        {
            c.Runner.Step(Dt);
            lifted |= enemy != null && enemy.transform.position.y > c.transform.position.y + 1.25f;
        }
        Check("the enemy beside the ship is lifted (the abduct beam still takes ordinary enemies)", lifted);
        float want = (ShipAttackRunner.UfoBeamBossWeight + ShipAttackRunner.UfoHurlBossWeight) * ShipAttackHits.UltimateBossDamageScale;
        Check("it is hurled at the boss: the enemy dies and the boss takes the beam's touch and the hurl (" + (e.Hits - hits) + " hits, damage +" +
              (ShipAttackHits.BossDamageDealt - dealt).ToString("F2") + ", want " + want.ToString("F2") + ")",
              enemy == null && e.Hits == hits + 2 && Mathf.Abs(ShipAttackHits.BossDamageDealt - dealt - want) < .01f);
        if (enemy != null) Object.DestroyImmediate(enemy);
        Teardown(c);
        BossEncounter.ResetRun();
    }
}
