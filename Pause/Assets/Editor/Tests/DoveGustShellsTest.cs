using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// DOVE'S GUST BURSTS THE GROUND-CANNON SHELLS (docs/altitude-change.md). Gale Wings' gust (ShipAttackRunner.StepGale) sweeps
// the low pass's cannon shells through GroundCannons.GustSweep: every armed shell in flight whose DRAWN point (at its drawn
// size) is inside the gust cone (ShipAttackRunner.InGust) bursts in the air where it is, like a dud (CannonVolley.GustBurst).
//
//   Selective  only the shells inside the cone burst; the rest fly on untouched and still land.
//   Burst      a gusted shell is spent: never Armed, Lethal or Shown again (no landing marker, no hitbox), it bursts at its
//              drawn point (the airburst puff), and it is counted as Gusted, not as a fairness-budget dud (DropRate).
//   Harmless   a gusted shell burns nothing: an elite under the salvo keeps every heart.
//   Live       a real Dove (ship 14) firing Gale Wings at level 0 bursts the shells climbing through its gust.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod DoveGustShellsTest.Run
public static class DoveGustShellsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DOVESHELLS] PASS  " : "[DOVESHELLS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    // the budget's pilot far out on the right, the salvos aimed on the left: the budget never takes a shell out
    static readonly Vector2 Pilot = new Vector2(2f, -3.6f);
    const float LaneHalf = 2.25f, ZoneBottom = -3.9f, ZoneTop = -.7f;
    static readonly Vector2 Aim = new Vector2(-1.2f, -2.2f);

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool evasion = EliteEvasion.Enabled;
        try
        {
            EliteEvasion.Enabled = false;
            Selective();
            Harmless();
            LiveGale();
        }
        finally
        {
            EliteEvasion.Enabled = evasion;
            GroundCannons.Volley.Clear();
            FriendlyFire.HostileFireEnabled = true;
            FriendlyFire.ClearPending();
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            AttackPool.StopAll();
            EnemyShove.Clear();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            Time.timeScale = 1f;
        }
        Debug.Log("[DOVESHELLS] failures: " + fails);
        return fails;
    }

    // ---- fixtures (CannonFriendlyFireTest's) ----

    static void Fresh()
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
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
        cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = 0f;
        Time.timeScale = 1f;
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = Pilot;
        EliteSystem.PlayerOverride = pilot;
        Random.InitState(2468);
        HazardRuntime.Ensure().ClearAll();
        GroundCannons.Volley.Clear();
        GroundCannons.ResetCounters();
        EnemyShove.Clear();
    }

    // A long gun's strafing column (Tide's Water Spout) aimed at Aim, its shells leaving from `from`.
    static int Salvo(Vector2 from)
    {
        var def = GroundCannonTuning.For("Tide", 2);
        return GroundCannons.Volley.Add(def, Aim, Pilot, from, LaneHalf, ZoneBottom, ZoneTop, new System.Random(7), 1f, 0f);
    }

    static void Fly(float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt) { GroundCannons.FlyForTests(Dt, Pilot); each?.Invoke(); }
    }

    static Vector2 Drawn(in CannonShell s) { return Vector2.LerpUnclamped(s.from, s.target, CannonVolley.Path(s.U)); }
    static float DrawnRadius(in CannonShell s) { return s.radius * CannonVolley.Scale(s.U); }
    static bool InFlight(in CannonShell s) { return s.Launched && CannonVolley.Armed(s); }

    // ---- only the shells inside the cone burst; a gusted shell is spent, harmless, and not a dud ----

    static void Selective()
    {
        Fresh();
        var v = GroundCannons.Volley;
        var sh = v.shells;
        int fired = Salvo(Aim + new Vector2(1.6f, 4.5f));
        // fly until at least two shells are in the air, the first of them part of the way (a third of its way up)
        int inAir = 0;
        for (float t = 0f; t < 3f; t += Dt)
        {
            GroundCannons.FlyForTests(Dt, Pilot);
            inAir = 0;
            float most = 0f;
            for (int i = 0; i < sh.Length; i++) if (InFlight(sh[i])) { inAir++; most = Mathf.Max(most, sh[i].U); }
            if (inAir >= 2 && most >= .3f) break;   // (the slow rise: the first shells bunch up as they leave the barrel)
        }
        // the gust: from just below the most advanced shell's drawn point, short enough to reach that shell only
        int lead = -1;
        for (int i = 0; i < sh.Length; i++) if (InFlight(sh[i]) && (lead < 0 || sh[i].H > sh[lead].H)) lead = i;
        Vector2 at = lead >= 0 ? Drawn(sh[lead]) : Vector2.zero;
        Vector2 origin = at + new Vector2(0f, -.35f);
        const float range = .6f, width = 25f;
        float front = range;
        var inside = new List<int>();
        var outsideInAir = new List<int>();
        var outsideAll = new List<int>();
        for (int i = 0; i < sh.Length; i++)
        {
            if (!CannonVolley.Armed(sh[i])) continue;
            if (InFlight(sh[i]) && ShipAttackRunner.InGust(origin, Drawn(sh[i]), DrawnRadius(sh[i]), range, front, width)) inside.Add(i);
            else { outsideAll.Add(i); if (InFlight(sh[i])) outsideInAir.Add(i); }
        }
        Check("the setup: a salvo of " + fired + " shells, " + inAir + " in the air, " + inside.Count + " inside the gust (the lead shell " + lead + " among them), " +
              outsideInAir.Count + " in the air outside it, " + outsideAll.Count + " armed outside in all",
              fired >= 3 && inside.Contains(lead) && outsideInAir.Count >= 1);

        var before = new Dictionary<int, CannonShell>();
        foreach (int i in outsideAll) before[i] = sh[i];
        var drawnAt = new Dictionary<int, Vector2>();
        var landing = new Dictionary<int, Vector2>();
        foreach (int i in inside) { drawnAt[i] = Drawn(sh[i]); landing[i] = sh[i].target; }
        int duds = CannonVolley.TotalDuds, gusted = CannonVolley.TotalGusted, bursts = GroundCannons.Bursts;
        float dropRate = GroundCannons.DropRate;

        int n = GroundCannons.GustSweep(origin, range, front, width);

        bool spent = true, atDrawn = true;
        foreach (int i in inside)
        {
            if (!sh[i].dud || !sh[i].spent || !sh[i].burst || CannonVolley.Armed(sh[i]) || CannonVolley.Lethal(sh[i]) || CannonVolley.Shown(sh[i])) spent = false;
            if ((sh[i].target - drawnAt[i]).sqrMagnitude > 1e-6f) atDrawn = false;
        }
        bool untouched = true;
        foreach (int i in outsideAll)
        {
            var b = before[i];
            if (sh[i].spent || sh[i].dud || sh[i].age != b.age || sh[i].target != b.target || sh[i].radius != b.radius || sh[i].flight != b.flight) untouched = false;
        }
        Check("the sweep bursts exactly the shells inside the gust (" + n + " of " + inside.Count + ") and leaves the " + outsideAll.Count + " outside it untouched",
              n == inside.Count && untouched);
        Check("a gusted shell is spent at once: a dud, never Armed, Lethal or Shown (no landing marker, no hitbox), burst at its drawn point",
              spent && atDrawn);
        Check("counted as Gusted (+" + (CannonVolley.TotalGusted - gusted) + "), not as a fairness-budget dud (+" + (CannonVolley.TotalDuds - duds) + "); the drop rate is unchanged (" +
              dropRate + " -> " + GroundCannons.DropRate + ")",
              CannonVolley.TotalGusted - gusted == n && v.Gusted == n && CannonVolley.TotalDuds == duds && Mathf.Approximately(dropRate, GroundCannons.DropRate));
        Check("a second sweep finds nothing more to burst in the same place", GroundCannons.GustSweep(origin, range, front, width) == 0);

        // fly on through every landing: the gusted shells never come back, the others still land
        bool everLethal = false, everHit = false;
        var landed = new HashSet<int>();
        Fly(3f, () =>
        {
            foreach (int i in inside)
            {
                if (CannonVolley.Lethal(sh[i]) || CannonVolley.Shown(sh[i])) everLethal = true;
                if (v.Hits(landing[i], GroundCannonTuning.ShipRadius) == i || v.Hits(drawnAt[i], GroundCannonTuning.ShipRadius) == i) everHit = true;
            }
            foreach (int i in outsideInAir) if (CannonVolley.Lethal(sh[i])) landed.Add(i);
        });
        Check("through the landing time a gusted shell never turns lethal or marked, and never hits a ship at its landing point or its burst point",
              !everLethal && !everHit);
        Check("its airburst went off (bursts +" + (GroundCannons.Bursts - bursts) + ")", GroundCannons.Bursts - bursts >= n);
        Check("the shells in the air outside the gust still landed (" + landed.Count + " of " + outsideInAir.Count + ")", landed.Count == outsideInAir.Count);
    }

    // ---- harmless: an elite under a salvo the gust takes keeps every heart ----

    static void Harmless()
    {
        Fresh();
        var v = GroundCannons.Volley;
        var sh = v.shells;
        var def = GroundCannonTuning.For("Tide", 2);
        int count = GroundCannonTuning.SalvoShells(def, 0f, 1f);
        Vector2 first = Aim + new Vector2(0f, def.spread * (count - 1) * .5f);
        var e = EliteShip.CreateInPlay(BaseEliteDefs.For("gunship"), first);
        e.AttackCooldown = 99f;
        int hearts = e.Hearts, hits = FriendlyFire.HostileEliteHits, kills = FriendlyFire.HostileKills;
        int fired = Salvo(Aim + new Vector2(0f, 4f));
        // a gust over the whole field, every frame: each shell bursts as it leaves its tube
        bool everLethal = false;
        Fly(3f, () =>
        {
            GroundCannons.GustSweep(new Vector2(Aim.x, -6f), 30f, 30f, 89f);
            for (int i = 0; i < sh.Length; i++) if (CannonVolley.Lethal(sh[i])) everLethal = true;
        });
        Check("a salvo the gust takes in full (" + v.Gusted + " of " + fired + " gusted) is never lethal and burns nothing: the elite under it keeps every heart (" + hearts + " -> " + e.Hearts +
              "), hostile-fire elite hits +" + (FriendlyFire.HostileEliteHits - hits) + ", kills +" + (FriendlyFire.HostileKills - kills),
              fired > 0 && v.Gusted == fired && !everLethal && e.Hearts == hearts && FriendlyFire.HostileEliteHits == hits && FriendlyFire.HostileKills == kills);
        GroundCannons.Volley.Clear();
    }

    // ---- a real Dove: Gale Wings bursts the shells climbing through its gust, at level 0 ----

    static ShipPowerController Dove()
    {
        PlayerPrefs.SetInt("spawnShip", 14);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        for (int n = 1; n < ShipSkins.PerShip; n++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(14, n));
        var go = new GameObject("ship14", typeof(SpriteRenderer));
        go.transform.position = new Vector3(Aim.x, -3.4f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        return c;
    }

    static void LiveGale()
    {
        Fresh();
        var c = Dove();
        var v = GroundCannons.Volley;
        var sh = v.shells;
        int fired = Salvo(Aim + new Vector2(.4f, 4.5f));
        Fly(.4f);
        int launched = 0;
        for (int i = 0; i < sh.Length; i++) if (InFlight(sh[i])) launched++;
        var gustedIdx = new HashSet<int>();
        bool everLethal = false;
        c.Runner.Fire();
        for (float t = 0f; t < 2.5f; t += Dt)
        {
            c.Runner.Step(Dt);
            EnemyShove.Step(Dt);
            GroundCannons.FlyForTests(Dt, Pilot);
            for (int i = 0; i < sh.Length; i++)
            {
                if (sh[i].on && sh[i].dud) gustedIdx.Add(i);
                if (gustedIdx.Contains(i) && (CannonVolley.Lethal(sh[i]) || CannonVolley.Shown(sh[i]))) everLethal = true;
            }
        }
        Check("a Dove at level 0 fires Gale Wings under a salvo in flight (" + fired + " fired, " + launched + " in the air): the gust bursts shells (" + v.Gusted + " gusted, " +
              gustedIdx.Count + " seen), none of them a budget dud (" + v.Duds + "), and none of them ever lethal after",
              fired > 0 && launched > 0 && v.Gusted > 0 && v.Duds == 0 && gustedIdx.Count == v.Gusted && !everLethal);
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        GroundCannons.Volley.Clear();
    }
}
