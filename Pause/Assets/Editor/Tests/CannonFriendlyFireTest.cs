using UnityEditor.SceneManagement;
using UnityEngine;

// User, 2026-11-30: "ofc the cannons can cause friendly fire too fyi". The altitude change's cannon shells are hostile fire
// like every other hostile shot (FriendlyFire, docs/altitude-change.md): a shell landing on another enemy hits it.
//
//   Enemies    an ordinary enemy under a landing shell is destroyed, through FriendlyFire.HostileHit (its blast, the
//              FRIENDLY FIRE word), and the pilot is paid nothing: no score, no star dust, no kill.
//   Elites     one heart a hit (EliteDamage.FriendlyFire, its grace respected), never an instant kill; one brought down
//              still dies as an elite (counted); the dogfight's tally of elites called in is untouched.
//   Bosses     immune: the boss body takes nothing from a shell, and the shell is not spent on it.
//   Evasion    the elites read a shell's landing point as a threat (EliteEvasion.Kind.Shell), live in its hit window.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod CannonFriendlyFireTest.Run
public static class CannonFriendlyFireTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CANNONFF] PASS  " : "[CANNONFF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    // the ship far out on the right, the salvos aimed on the left: the budget never takes a shell out for the ship's sake
    static readonly Vector2 Ship = new Vector2(2f, -3.6f);
    const float LaneHalf = 2.25f, ZoneBottom = -3.9f, ZoneTop = -.7f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool evasion = EliteEvasion.Enabled;
        try
        {
            EliteEvasion.Enabled = false;   // elites hold still under the shells
            Enemies();
            Elites();
            Bosses();
            Evasion();
            Airbursts();
        }
        finally
        {
            EliteEvasion.Enabled = evasion;
            GroundCannons.Volley.Clear();
            FriendlyFire.HostileFireEnabled = true;
            FriendlyFire.ClearPending();
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            BossEncounter.ResetRun();
            BossRails.Reset();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            Time.timeScale = 1f;
        }
        Debug.Log("[CANNONFF] failures: " + fails);
        return fails;
    }

    // ---- fixtures (HostileFireTest's) ----

    static void Fresh()
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        BossRails.Reset();
        FriendlyFire.ClearPending();
        FriendlyFire.ResetCounters();
        FriendlyFire.ResetHostileCounters();
        FriendlyFire.HostileFireEnabled = true;
        FriendlyFire.OnSceneLoaded("gameS1");
        startMenu.youAreInTutorial = false;
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        RunScore.BeginRun(true, true);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = 0f;
        Time.timeScale = 1f;
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = Ship;
        EliteSystem.PlayerOverride = pilot;
        Random.InitState(1357);
        HazardRuntime.Ensure().ClearAll();
        GroundCannons.Volley.Clear();
    }

    static GameObject Enemy(EnemyRole role, Vector2 at)
    {
        var go = EnemyFactory.Create(EnemyRoster.One(3, role), at, Quaternion.identity);
        ClearTarget.Ensure(go);
        FriendlyFire.Settle(go);
        return go;
    }

    static bool Gone(GameObject go) => go == null || !go.TryGetComponent(out ClearTarget t) || !t.enabled;

    // A long gun's strafing column (Tide's Water Spout) aimed at `aim`: its shells land `spread` apart down the lane through
    // it, the one at aim + (0, spread / 2) first. Returns the shells fired.
    static int Salvo(Vector2 aim)
    {
        var def = GroundCannonTuning.For("Tide", 2);
        return GroundCannons.Volley.Add(def, aim, Ship, aim + new Vector2(0f, 4f), LaneHalf, ZoneBottom, ZoneTop, new System.Random(7), 1f, 0f);
    }

    // Where the salvo's first shell lands (a point it certainly covers).
    static Vector2 FirstLanding(Vector2 aim)
    {
        var def = GroundCannonTuning.For("Tide", 2);
        int n = GroundCannonTuning.SalvoShells(def, 0f, 1f);
        return aim + new Vector2(0f, def.spread * (n - 1) * .5f);
    }

    static void Fly(float seconds)
    {
        for (float t = 0f; t < seconds; t += Dt) GroundCannons.FlyForTests(Dt, Ship);
    }

    // ---- an ordinary enemy: destroyed, unpaid ----

    static void Enemies()
    {
        Fresh();
        var aim = new Vector2(-1.2f, -2.2f);
        var fighter = Enemy(EnemyRole.Fighter, FirstLanding(aim));
        var spared = Enemy(EnemyRole.Fighter, new Vector2(1.2f, -1.5f));
        long total = RunScore.Total;
        int dust = score.dustPickups, awards = ShipAttackHits.Kills, kills = FriendlyFire.HostileKills;
        int fired = Salvo(aim);
        Fly(2f);
        Check("a cannon shell landing on an ordinary enemy destroys it as hostile fire (" + fired + " shells fired; " + (FriendlyFire.HostileKills - kills) + " hostile kills), and only what it lands on",
              fired > 0 && Gone(fighter) && !Gone(spared) && FriendlyFire.HostileKills == kills + 1);
        Check("... and pays the pilot nothing: score " + total + " -> " + RunScore.Total + ", dust awards +" + (score.dustPickups - dust) + ", kills +" + (ShipAttackHits.Kills - awards),
              RunScore.Total == total && score.dustPickups == dust && ShipAttackHits.Kills == awards && FriendlyFire.Source == DamageSource.Player);
        Check("the cannons go through the one hostile-fire path (FriendlyFire.HostileFireCanHit / HostileHit), shooter null: the boss's rules",
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("FriendlyFire.HostileHit(c, new Vector3(p.x, p.y, 0f), \"cannon shell\")") &&
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/GroundCannons.cs")).Contains("FriendlyFire.HostileFireCanHit(c, null)"));
    }

    // ---- an elite: one heart a hit, never an instant kill; a kill is still an elite's death ----

    static void Elites()
    {
        Fresh();
        var aim = new Vector2(-1.2f, -2.2f);
        var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), FirstLanding(aim));
        e.AttackCooldown = 99f;
        int hearts = e.Hearts, hits = FriendlyFire.HostileEliteHits, entered = EliteDogfight.Entered;
        long total = RunScore.Total;
        int dust = score.dustPickups;
        Salvo(aim);
        Fly(2f);
        Check("a salvo of cannon shells over an elite takes exactly ONE heart (" + hearts + " -> " + e.Hearts + ", hostile-fire elite hits +" + (FriendlyFire.HostileEliteHits - hits) + "): never an instant kill",
              hearts > 1 && e.Hearts == hearts - 1 && e.LastHitCause == EliteDamage.FriendlyFire && FriendlyFire.HostileEliteHits > hits);
        Check("... the pilot is paid nothing for the hit (score " + total + " -> " + RunScore.Total + ", dust +" + (score.dustPickups - dust) + ")", RunScore.Total == total && score.dustPickups == dust);
        // down to its last heart, after its grace: the next shell brings it down -- as an elite's death, counted
        for (int i = 0; i < 120; i++) EliteSystem.Step(Dt);
        while (e != null && e.Hearts > 1 && e.State != EliteState.Dead)
        {
            e.TakeHit(EliteDamage.FriendlyFire, e.Position);
            for (int i = 0; i < 120; i++) EliteSystem.Step(Dt);
        }
        int kills = EliteShip.Kills;
        if (e != null) e.transform.position = FirstLanding(aim);   // (back under the guns: its brain flew it about meanwhile)
        GroundCannons.Volley.Clear();
        Salvo(aim);
        Fly(2f);
        bool down = e == null || e.State == EliteState.Dead;
        Check("an elite on its last heart is brought down by a shell and counted as an elite kill (" + kills + " -> " + EliteShip.Kills + "); the dogfight's elites-called-in tally is untouched (" + entered + " -> " + EliteDogfight.Entered + ")",
              down && EliteShip.Kills == kills + 1 && EliteDogfight.Entered == entered);
    }

    // ---- the boss: immune ----

    static void Bosses()
    {
        Fresh();
        var aim = new Vector2(-1.2f, -2.2f);
        var body = new GameObject("BossBody");
        body.tag = "Enimey";
        body.AddComponent<BossTarget>();
        ClearTarget.Ensure(body).SetRadius(1f);
        FriendlyFire.Settle(body);
        body.transform.position = FirstLanding(aim);
        int bossHits = FriendlyFire.HostileBossHits;
        int fired = Salvo(aim);
        Fly(2f);
        Check("the boss takes nothing from a cannon shell (" + fired + " shells over its body; boss hits +" + (FriendlyFire.HostileBossHits - bossHits) + ")",
              fired > 0 && body != null && !Gone(body) && FriendlyFire.HostileBossHits == bossHits);
    }

    // ---- an airburst: hits only within BurstRadius, enemies the same as the pilot ----

    // One airburst on its own: Cinder Flak's salvo aimed at `aim`, every shell but its carrier and its first fragment taken
    // out. Returns the fragment's index (its point: shells[i].target).
    static int OneBurst(Vector2 aim)
    {
        GroundCannons.Volley.Clear();
        GroundCannons.Volley.Add(GroundCannonTuning.For("Ember", 2), aim, Ship, aim + new Vector2(0f, 4f), LaneHalf, ZoneBottom, ZoneTop, new System.Random(3), 1f, 0f);
        var sh = GroundCannons.Volley.shells;
        int frag = -1;
        for (int i = 0; i < sh.Length; i++)
        {
            if (!sh[i].on) continue;
            if (sh[i].parent >= 0 && frag < 0 && !sh[i].harmless) { frag = i; continue; }
            if (sh[i].parent < 0) continue;   // (its carrier flies on, harmless)
            sh[i].on = false;
        }
        return frag;
    }

    static void Airbursts()
    {
        // the burst's own reach: a ship just inside BurstRadius is hit, one just outside is not -- the same rule the shells
        // have for the elites and the ordinary enemies
        Fresh();
        var aim = new Vector2(-1.2f, -2.2f);
        int k = OneBurst(aim);
        var v = GroundCannons.Volley;
        Vector2 at = k >= 0 ? v.shells[k].target : Vector2.zero;
        float reach = GroundCannonTuning.BurstRadius + GroundCannonTuning.ShipRadius;
        int inside = 0, outside = 0;
        for (float t = 0f; t < 2f && k >= 0; t += Dt)
        {
            v.Step(Dt, new Vector2(50f, 50f));
            if (!CannonVolley.Lethal(v.shells[k])) continue;
            if (v.Hits(at + new Vector2(reach - .02f, 0f), GroundCannonTuning.ShipRadius) == k) inside++;
            if (v.Hits(at + new Vector2(reach + .02f, 0f), GroundCannonTuning.ShipRadius) >= 0) outside++;
        }
        Check("an AIRBURST hits only within BurstRadius (" + GroundCannonTuning.BurstRadius + ") of its point: a ship just inside is hit (" + inside + " frames), one just outside never (" + outside +
              "); every flak fragment is a burst (" + (k >= 0 && v.shells[k].burst) + ", radius " + (k >= 0 ? v.shells[k].radius : 0f) + ")",
              k >= 0 && v.shells[k].burst && Mathf.Approximately(v.shells[k].radius, GroundCannonTuning.BurstRadius) && inside > 0 && outside == 0 && GroundCannonTuning.BurstRadius <= .3f);

        // an ordinary enemy at the burst point is destroyed (unpaid); one a little beyond its reach is spared
        Fresh();
        k = OneBurst(aim);
        at = GroundCannons.Volley.shells[k].target;
        var caught = Enemy(EnemyRole.Fighter, at);
        var near = Enemy(EnemyRole.Fighter, at);
        float nearR = near.GetComponent<ClearTarget>().Radius;
        near.transform.position = at + new Vector2(GroundCannonTuning.BurstRadius + nearR * .8f + .12f, 0f);
        long total = RunScore.Total;
        int dust = score.dustPickups, kills = FriendlyFire.HostileKills, bursts = GroundCannons.Bursts;
        Fly(2f);
        Check("an airburst on an ordinary enemy destroys it as hostile fire (" + (FriendlyFire.HostileKills - kills) + " hostile kills); one just past its reach is spared (" + !Gone(near) + "); unpaid (score " + total + " -> " +
              RunScore.Total + ", dust +" + (score.dustPickups - dust) + "); it went off (" + (GroundCannons.Bursts - bursts) + " bursts)",
              Gone(caught) && !Gone(near) && FriendlyFire.HostileKills == kills + 1 && RunScore.Total == total && score.dustPickups == dust && GroundCannons.Bursts > bursts);

        // an elite caught in a burst loses ONE heart, like a shell's hit
        Fresh();
        k = OneBurst(aim);
        at = GroundCannons.Volley.shells[k].target;
        var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), at);
        e.AttackCooldown = 99f;
        int hearts = e.Hearts, hits = FriendlyFire.HostileEliteHits;
        Fly(2f);
        Check("an elite caught in an airburst loses exactly ONE heart (" + hearts + " -> " + e.Hearts + "), as hostile fire (" + e.LastHitCause + ")",
              e.Hearts == hearts - 1 && e.LastHitCause == EliteDamage.FriendlyFire && FriendlyFire.HostileEliteHits == hits + 1);
        GroundCannons.Volley.Clear();
    }

    // ---- the elites see them coming ----

    static void Evasion()
    {
        Fresh();
        EliteEvasion.Enabled = true;
        var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), new Vector2(1.5f, 1f));
        e.AttackCooldown = 99f;
        var aim = new Vector2(-1.2f, -2.2f);
        Salvo(aim);
        Fly(.1f);
        EliteEvasion.Sense(Dt);
        int shells = 0, onTarget = 0;
        for (int i = 0; i < EliteEvasion.ThreatCount; i++)
        {
            if (EliteEvasion.ThreatKind(i) != EliteEvasion.Kind.Shell) continue;
            shells++;
            Vector2 p = EliteEvasion.ThreatAt(i);
            if (Mathf.Abs(p.x - aim.x) < 1e-3f && EliteEvasion.ThreatVelocity(i) == Vector2.zero && EliteEvasion.ThreatFrom(i) > 0f) onTarget++;
        }
        Check("the elites read a launched cannon shell's landing point as a threat (" + shells + " shells sensed, " + onTarget + " at the landing point, still, live only in its hit window)",
              shells > 0 && onTarget == shells);
        EliteEvasion.Enabled = false;
    }
}
