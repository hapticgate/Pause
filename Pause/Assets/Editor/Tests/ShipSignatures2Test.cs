using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// Feature: signature upgrade effects of Jade Phantom (chill), Gold Warden (guest levels), Paranoid (bigger
// blast) and Saboteur (bigger blast, chain), unlocked by weapon level on top of the plain tracks
// (ShipSignatures2). Each effect is OFF below its unlock level and ON at / after it.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ShipSignatures2Test.Run
public static class ShipSignatures2Test
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SG2] PASS  " : "[SG2] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();

        TablesUnlockAtTheirLevels();
        LabelsMentionTheEffectsAndKeepTheNumbers();
        JadeChillsOutsideTheSplash();
        ParanoidBlastGrowsWithTheLevel();
        SaboteurBlastGrowsAndChains();

        AttackPool.StopAll();
        Debug.Log("[SG2] failures: " + fails);
        return fails;
    }

    // ---- fixtures ------------------------------------------------------

    static void SetLevel(int id, int level)
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        for (int n = 1; n < ShipSkins.PerShip; n++)
        {
            if (n <= level) PlayerPrefs.SetInt(ShipSkins.OwnedKey(id, n), 1);
            else PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(id, n));
        }
    }

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = 0f;   // a still world: mines and bodies stay where the test put them
        Time.timeScale = 1f;
        EnemyShove.Clear();
    }

    static GameObject Hazard(float x, float y)
    {
        var go = new GameObject("hazard");
        go.tag = "Enimey";
        go.transform.position = new Vector3(x, y, 0f);
        ClearTarget.Ensure(go).SetRadius(.3f);
        return go;
    }

    static bool Alive(GameObject go) { return go != null; }

    static ShipPowerController Ship(int id, int level)
    {
        SetLevel(id, level);
        PlayerPrefs.SetInt("spawnShip", id);
        var go = new GameObject("ship" + id, typeof(SpriteRenderer));
        go.transform.position = new Vector3(0f, -3f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        return c;
    }

    static void Teardown(ShipPowerController c, int id)
    {
        if (c != null)
        {
            c.SendMessage("OnDestroy");
            if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
            if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
            Object.DestroyImmediate(c.gameObject);
        }
        AttackPool.StopAll();
        EnemyShove.Clear();
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
        SetLevel(id, 0);
    }

    static void Steps(ShipAttackRunner r, float seconds, float dt = .02f)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += dt) r.Step(dt);
    }

    static void Destroy(params GameObject[] list)
    {
        foreach (var g in list) if (g != null) Object.DestroyImmediate(g);
    }

    // ---- cases ---------------------------------------------------------

    static void TablesUnlockAtTheirLevels()
    {
        Check("chill is off at levels 0-1 and on from level 2",
              !ShipSignatures2.ChillsAt(0) && !ShipSignatures2.ChillsAt(1) && ShipSignatures2.ChillsAt(2) && ShipSignatures2.ChillsAt(4));
        Check("the chill is wider and longer at level 4 than at level 2",
              ShipSignatures2.ChillReachAt(4) > ShipSignatures2.ChillReachAt(2) && ShipSignatures2.ChillSecondsAt(4) > ShipSignatures2.ChillSecondsAt(2));
        Check("the eye's blast is the base 1.2 until level 2, then grows to 1.8",
              Mathf.Approximately(ShipSignatures2.EyeBlastAt(0), ShipAttackRunner.EyeBlast) &&
              Mathf.Approximately(ShipSignatures2.EyeBlastAt(1), ShipAttackRunner.EyeBlast) &&
              ShipSignatures2.EyeBlastAt(2) > ShipAttackRunner.EyeBlast && Mathf.Approximately(ShipSignatures2.EyeBlastAt(4), 1.8f));
        Check("the mine blast is the base until level 2; the chain starts at level 4",
              Mathf.Approximately(ShipSignatures2.MineBlastAt(1), ShipAttackRunner.MineBlast) &&
              ShipSignatures2.MineBlastAt(2) > ShipAttackRunner.MineBlast &&
              !ShipSignatures2.MinesChainAt(3) && ShipSignatures2.MinesChainAt(4));
        bool stamped = true;
        for (int lv = 0; lv <= ShipWeaponUpgrades.MaxLevel; lv++)
            stamped &= ShipWeaponUpgrades.LoadoutAt(6, lv).weaponLevel == lv && ShipWeaponUpgrades.LoadoutAt(12, lv).weaponLevel == lv;
        Check("a loadout carries the weapon level it was built at", stamped && ShipLoadoutTable.For(6).weaponLevel == 0);
    }

    static void LabelsMentionTheEffectsAndKeepTheNumbers()
    {
        // the dock row and the atlas log read the step labels: the unlocking step names the effect
        Check("Jade Phantom: level 2 and 4 name the chill",
              ShipWeaponUpgrades.Step(6, 2).label.Contains("CHILL") && ShipWeaponUpgrades.Step(6, 4).label.Contains("CHILL") &&
              !ShipWeaponUpgrades.Step(6, 1).label.Contains("CHILL"));
        Check("Gold Warden: three steps add an ultimate to the crown's chain",
              ShipWeaponUpgrades.Step(7, 1).label.Contains("+1 ULTIMATE") && ShipWeaponUpgrades.Step(7, 4).label.Contains("+1 ULTIMATE"));
        Check("Paranoid: level 2 and 4 name the blast",
              ShipWeaponUpgrades.Step(10, 2).label.Contains("BLAST") && ShipWeaponUpgrades.Step(10, 4).label.Contains("BLAST"));
        Check("Saboteur: level 2 names the blast, level 4 the chain",
              ShipWeaponUpgrades.Step(12, 2).label.Contains("BLAST") && ShipWeaponUpgrades.Step(12, 4).label.Contains("CHAIN"));
        bool numbers = true;
        foreach (int id in new[] { 6, 10, 12 })
        {
            numbers &= Mathf.Approximately(ShipWeaponUpgrades.Step(id, 2).cooldownCut, .15f) &&
                       Mathf.Approximately(ShipWeaponUpgrades.Step(id, 4).cooldownCut, .20f) &&
                       ShipWeaponUpgrades.Step(id, 2).label.StartsWith("-15% COOLDOWN") &&
                       ShipWeaponUpgrades.Step(id, 4).label.StartsWith("-20% COOLDOWN");
        }
        Check("the cooldown steps keep their numbers (and their label's start)", numbers);
        Check("the other steps are unchanged",
              ShipWeaponUpgrades.Step(6, 1).label == "SHATTER SPLASH" &&              ShipWeaponUpgrades.Step(10, 3).label == "+1 MARK" && ShipWeaponUpgrades.Step(12, 1).label == "+1 MINE");
    }

    // Jade Phantom: one enemy ahead freezes and shatters; a second one arrives after the ring has passed, so only
    // the shatter's chill can touch it.
    static void JadeChillsOutsideTheSplash()
    {
        foreach (var row in new[] { new { level = 1, dx = 3.0f }, new { level = 2, dx = 3.0f }, new { level = 4, dx = 3.5f } })
        {
            FreshScene();
            var jade = Ship(6, row.level);
            var a = Hazard(0f, -1f);
            jade.Runner.Fire();
            Steps(jade.Runner, 1.04f);   // the ring has covered the screen, a is frozen
            var b = Hazard(0f, -1f + row.dx);   // straight up: past the chain's reach, inside the chill's halo (dx is the distance)
            int guard = 0;
            while (jade.Runner.ShatterCount < 1 && guard++ < 40) jade.Runner.Step(.02f);
            bool chills = ShipSignatures2.ChillsAt(row.level);
            var fs = b.GetComponent<FrozenState>();
            Check("level " + row.level + ": a shatters (" + jade.Runner.ShatterCount + ") and b outside the chain's reach lives", !Alive(a) && Alive(b));
            Check("level " + row.level + ": the chill is " + (chills ? "ON: b stops under an overlay" : "OFF: b is untouched"),
                  chills ? fs != null && fs.IsFrozen && jade.Runner.ChilledNow == 1 && jade.Runner.ChillCount == 1
                         : (fs == null || !fs.IsFrozen) && jade.Runner.ChillCount == 0);
            if (chills)
            {
                float hold = ShipSignatures2.ChillSecondsAt(row.level);
                Steps(jade.Runner, hold - .3f);
                Check("level " + row.level + ": still chilled before " + hold + " s", fs.IsFrozen && Alive(b));
                Steps(jade.Runner, .5f);
                Check("level " + row.level + ": then it thaws by itself, unharmed", !fs.IsFrozen && Alive(b) && jade.Runner.ChilledNow == 0);
            }
            Destroy(b);
            Teardown(jade, 6);
        }
    }

    // A hostile shot sitting still (an enemy bolt as the shot registry sees it).
    sealed class FakeShot : MonoBehaviour, IHostileShot
    {
        public bool popped;
        public static FakeShot At(Vector3 at)
        {
            var go = new GameObject("fakeEnemyShot");
            go.transform.position = at;
            var s = go.AddComponent<FakeShot>();
            HostileShots.Register(s);
            return s;
        }
        public bool ShotCollidable => !popped;
        public Vector2 ShotPosition => transform.position;
        public float ShotRadius => .12f;
        public int ShotOwner => 4242;
        public float ShotAge => 1f;
        public int ShotMass => HostileShots.Light;
        public Color ShotTint => Color.white;
        public void ShotPop(Vector2 at) { popped = true; }
        public bool ShotShovable => false;
        public void ShotShove(Vector2 by) { }
    }

    // Paranoid: a neighbour 1.5 from the mark dies from level 2 on, one 1.8 away only at level 4. The neighbour
    // sits level with the eye so the gaze never marks it itself.
    static void ParanoidBlastGrowsWithTheLevel()
    {
        foreach (var row in new[] { new { level = 1, d = 1.5f, dies = false }, new { level = 2, d = 1.5f, dies = true },
                                    new { level = 2, d = 1.8f, dies = false }, new { level = 4, d = 1.8f, dies = true } })
        {
            FreshScene();
            var c = Ship(10, row.level);
            float eyeY = c.Runner.Nose.y + ShipAttackRunner.EyeAhead;
            var mark = Hazard(0f, eyeY + .3f);
            float dx = Mathf.Sqrt(row.d * row.d - .4f * .4f);
            var near = Hazard(dx, eyeY - .1f);   // behind the eye: never marked
            c.Runner.Fire();
            Steps(c.Runner, 2f);
            Check("level " + row.level + ": the mark detonates", !Alive(mark));
            Check("level " + row.level + ": a neighbour " + row.d + " away " + (row.dies ? "is caught in the bigger blast" : "is out of reach"),
                  Alive(near) != row.dies);
            Destroy(near);
            Teardown(c, 10);
        }
    }

    // Saboteur: a hazard 1.4 from a mine's spot dies from level 2 (blast 1.35 + its radius); from level 4 a
    // blowing mine sets off the next one.
    static void SaboteurBlastGrowsAndChains()
    {
        foreach (int level in new[] { 1, 2 })
        {
            FreshScene();
            var c = Ship(12, level);
            Vector3 nose = c.Runner.Nose;
            Vector3 spot = nose + Quaternion.Euler(0f, 0f, 35f) * Vector3.up * 2.2f;   // the first mine lands here
            var trip = Hazard(spot.x, spot.y);
            var edge = Hazard(spot.x - 1.4f, spot.y);
            c.Runner.Fire();
            Steps(c.Runner, .9f);
            bool bigger = ShipSignatures2.MineBlastAt(level) > ShipAttackRunner.MineBlast;
            Check("level " + level + ": the mine trips", !Alive(trip));
            Check("level " + level + ": a hazard 1.4 away " + (bigger ? "is caught in the bigger blast" : "is out of reach"), Alive(edge) != bigger);
            Destroy(edge);
            Teardown(c, 12);
        }

        // Mines within wire reach chain at every level (ShipLinkLines wires); level 4 lengthens the wires to MineChainReach,
        // so it reaches at least as many as level 3 and goes through the whole fan.
        var left = new int[5];
        foreach (int level in new[] { 3, 4 })
        {
            FreshScene();
            var c = Ship(12, level);
            Vector3 nose = c.Runner.Nose;
            Vector3 spot = nose + Quaternion.Euler(0f, 0f, 35f) * Vector3.up * 2.2f;   // the first mine lands here
            var trip = Hazard(spot.x, spot.y);
            c.Runner.Fire();
            int launched = c.Runner.LiveMines;
            Steps(c.Runner, 1.2f);
            left[level] = c.Runner.LiveMines;
            bool chains = ShipSignatures2.MinesChainAt(level);
            Check("level " + level + ": one mine trips (" + c.Runner.LiveMines + " of " + launched + " left)", !Alive(trip) && c.Runner.LiveMines < launched);
            if (chains) Check("level " + level + ": the chain takes the others with it", c.Runner.LiveMines < launched - 1);
            Teardown(c, 12);
        }
        Check("the level 4 wires reach at least as far as the level 3 ones", left[4] <= left[3]);
    }

    sealed class FakeRock : MonoBehaviour, IShipAttackTargetUncapped, ISceneryTarget
    {
        public int hits;
        public void TakeShipAttack(int ship, float w, Vector3 at) { hits++; }
    }

    sealed class FakeBoss : MonoBehaviour, IShipAttackTargetUncapped
    {
        public int hits;
        public float weight;
        public void TakeShipAttack(int ship, float w, Vector3 at) { hits++; weight += w; }
    }
}
