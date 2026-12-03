using System.Collections.Generic;
using System.Reflection;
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
// GRAB, HOLD, THROW (user, 2026-12-02: "for ufo it makes more sense to grab a set of enemy projectile and sent it back in case
// of a boss"): against the real boss FIRING ITS PATTERNS (the encounter stepped frame by frame, the ship kept under it):
//   * the beam grabs a cluster of the boss's shots in its column (they leave play at once) and takes nothing else
//   * they swirl on the hold ring over the ship, tractor-tinted, harmless, and shoot down a shot that runs into the ring
//   * they leave together as one volley, home on the boss and land about 2.25 hearts (UfoBossHeartsPerFiring)
//   * the per-firing cap holds (a firing already near its cap lands only what is left), and a volley with no boss to
//     reach deals nothing
//   * over a run of casts in the live fight every cast stays at or under the cap, and most of them grab
// The fallbacks are the sections above: no shot in reach lifts an enemy and hurls it at the boss; nothing at all is the
// beam's direct hit.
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
    public const float Tall = 9f / 20f, Wide = .5625f;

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
            GrabHoldThrow();
            CapAndMiss();
            LiveFight();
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

    public static Camera FreshScene(float aspect)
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
    public static ShipPowerController Ship(int id, Camera cam, Vector2 at)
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

    public static void Teardown(ShipPowerController c)
    {
        if (c == null) return;
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        AttackPool.StopAll();
        EnemyShove.Clear();
    }

    public static BossEncounter Fight()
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
        int grabbed0 = ShipAttackRunner.ShotsGrabbed;
        int n = 0;
        for (; n < 80 && !e.Destroyed; n++)
        {
            c.Runner.Fire();
            for (float t = 0f; t < 3f; t += Dt) c.Runner.Step(Dt);   // (a projectile ultimate flies on after its run ends)
            c.Runner.StopAll();
        }
        if (e.Destroyed) casts = n;
        perCast = n > 0 ? (ShipAttackHits.BossDamageDealt - dealt) / n : 0f;
        if (id == Ufo)
            Check("(no boss shot in flight: nothing grabbed, the beam's direct hit is the fallback)", ShipAttackRunner.ShotsGrabbed == grabbed0);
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
        int grabbed0 = ShipAttackRunner.ShotsGrabbed;
        c.Runner.Fire();
        bool lifted = false;
        for (float t = 0f; t < 4f && c.Runner.ActiveRuns > 0; t += Dt)
        {
            c.Runner.Step(Dt);
            lifted |= enemy != null && enemy.transform.position.y > c.transform.position.y + 1.25f;
        }
        Check("the enemy beside the ship is lifted (the abduct beam still takes ordinary enemies)", lifted);
        Check("... with no boss shot to grab (the fallback)", ShipAttackRunner.ShotsGrabbed == grabbed0);
        float want = (ShipAttackRunner.UfoBeamBossWeight + ShipAttackRunner.UfoHurlBossWeight) * ShipAttackHits.UltimateBossDamageScale;
        Check("it is hurled at the boss: the enemy dies and the boss takes the beam's touch and the hurl (" + (e.Hits - hits) + " hits, damage +" +
              (ShipAttackHits.BossDamageDealt - dealt).ToString("F2") + ", want " + want.ToString("F2") + ")",
              enemy == null && e.Hits == hits + 2 && Mathf.Abs(ShipAttackHits.BossDamageDealt - dealt - want) < .01f);
        if (enemy != null) Object.DestroyImmediate(enemy);
        Teardown(c);
        BossEncounter.ResetRun();
    }

    // ---- grab, hold, throw (a boss firing its patterns) ------------------------

    public const float UnderBoss = 4f;   // how far under the boss the pilot keeps (world units)

    // The pilot keeps under the boss, UnderBoss below it (never below the lane's row).
    public static void Follow(BossEncounter e, ShipPowerController c, Camera cam)
    {
        if (e.Actor == null) return;
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector3 b = e.Actor.transform.position, p = c.transform.position;
        p.x = Mathf.Clamp(Mathf.MoveTowards(p.x, b.x, 5f * Dt), -w + .4f, w - .4f);
        p.y = Mathf.MoveTowards(p.y, Mathf.Max(-.85f * h, b.y - UnderBoss), 5f * Dt);
        c.transform.position = p;
    }

    // One frame of the live fight: the pilot, the ultimate, the boss and its patterns.
    public static void Frame(BossEncounter e, ShipPowerController c, Camera cam)
    {
        Follow(e, c, cam);
        c.Runner.Step(Dt);
        e.Step(Dt, 1f);
    }

    public static int InColumn(ShipPowerController c, List<IHostileShot> into = null)
    {
        if (into != null) into.Clear();
        int n = 0;
        var shots = HostileShots.All;
        Vector2 nose = c.Runner.Nose;
        for (int i = 0; i < shots.Count; i++)
        {
            var s = shots[i];
            if (s == null || (Object)s == null || !s.ShotCollidable || !s.ShotShovable || s.ShotMass == HostileShots.Fixed) continue;
            if (!ShipAttackRunner.InGrabColumn(nose, s.ShotPosition, s.ShotRadius, c.Runner.Loadout.range)) continue;
            n++;
            if (into != null) into.Add(s);
        }
        return n;
    }

    // Steps the live fight until at least `need` boss shots are in the tractor's column (or `max` seconds).
    public static int WaitForShots(BossEncounter e, ShipPowerController c, Camera cam, int need, float max)
    {
        for (float t = 0f; t < max && e.State == BossEncounter.Phase.Fight; t += Dt)
        {
            if (InColumn(c) >= need) break;
            Frame(e, c, cam);
        }
        return InColumn(c);
    }

    static ClearTarget BossCt()
    {
        var bt = Object.FindFirstObjectByType<BossTarget>();
        return bt != null ? bt.GetComponent<ClearTarget>() : null;
    }

    static List<SpriteRenderer> GrabbedDrawings()
    {
        var list = new List<SpriteRenderer>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (sr.gameObject.name == "~grabbedShot") list.Add(sr);
        return list;
    }

    // The captured shots' drawings carry no collider and are not registered as hostile shots: nothing of them can hit the ship.
    static bool NotHostile()
    {
        var all = HostileShots.All;
        foreach (var sr in GrabbedDrawings())
        {
            if (sr.GetComponentInChildren<Collider2D>() != null || sr.GetComponent<IHostileShot>() != null) return false;
            for (int i = 0; i < all.Count; i++) if (all[i] is Component k && k != null && k.gameObject == sr.gameObject) return false;
        }
        return true;
    }

    // A hostile shot that drifts into the hold ring (the shield check).
    sealed class StrayShot : MonoBehaviour, IHostileShot
    {
        public Vector2 pos; public bool popped;
        public bool ShotCollidable => !popped;
        public Vector2 ShotPosition => pos;
        public float ShotRadius => .1f;
        public int ShotOwner => 99;
        public float ShotAge => 5f;
        public int ShotMass => HostileShots.Light;
        public Color ShotTint => Color.white;
        public void ShotPop(Vector2 at) { popped = true; }
        public bool ShotShovable => !popped;
        public void ShotShove(Vector2 by) { pos += by; }
    }

    static void GrabHoldThrow()
    {
        var cam = FreshScene(Tall);
        var c = Ship(Ufo, cam, new Vector2(0f, -.6f));
        var e = Fight();
        if (e.State != BossEncounter.Phase.Fight) { Check("(grab: the boss fight is on)", false); Teardown(c); return; }
        int ready = WaitForShots(e, c, cam, 3, 20f);
        Check("the boss's patterns put shots in the tractor's column (" + ready + ")", ready >= 1);
        if (ready < 1) { Teardown(c); BossEncounter.ResetRun(); return; }
        var before = new List<IHostileShot>();
        InColumn(c, before);
        int g0 = ShipAttackRunner.ShotsGrabbed, v0 = ShipAttackRunner.VolleyHits;
        float dealt = ShipAttackHits.BossDamageDealt;
        int hits = e.Hits;
        c.Runner.Fire();
        int grabbed = ShipAttackRunner.ShotsGrabbed - g0;
        int gone = 0;
        foreach (var s in before) if (!s.ShotCollidable) gone++;
        Check("GRAB: the beam takes a cluster of the boss's shots (" + grabbed + " of " + before.Count + " in its column, at most " + AttackV3.GrabMax + ")",
              grabbed >= 1 && grabbed == Mathf.Min(before.Count, AttackV3.GrabMax) && gone >= grabbed);
        Check("... and nothing else on that firing: no beam strike, no lift (boss damage +" + (ShipAttackHits.BossDamageDealt - dealt).ToString("F2") + ")",
              ShipAttackHits.BossDamageDealt == dealt && e.Hits == hits);
        Check("... while held they are drawn tractor-tinted with a rim (" + GrabbedDrawings().Count + " drawings)",
              GrabbedDrawings().Count == grabbed && GrabbedDrawings().TrueForAll(sr => sr.color != Color.white && sr.transform.childCount == 1));

        // HOLD: reeled in onto the ring over the ship, for the whole hold
        var at = new List<Vector2>();
        float t = 0f;
        for (; t < ShipAttackRunner.GrabPullSeconds + .02f; t += Dt) Frame(e, c, cam);
        bool ring = true, safe = true, still = true;
        int heldFrames = 0;
        StrayShot stray = null;
        for (; t < ShipAttackRunner.GrabPullSeconds + ShipAttackRunner.GrabHoldSeconds - Dt; t += Dt)
        {
            int held = c.Runner.GrabbedShots(false, at);
            if (held != grabbed) still = false;
            Vector2 centre = c.Runner.HoldCentre;
            foreach (var p in at)
            {
                ring &= (p - centre).magnitude <= ShipAttackRunner.GrabOrbit + .05f;
                safe &= (p - (Vector2)c.transform.position).magnitude > .5f;
            }
            if (stray == null && t > ShipAttackRunner.GrabPullSeconds + .05f)
            {
                // a stray shot sitting on the ring's path is run into and shot down
                var go = new GameObject("~stray");
                stray = go.AddComponent<StrayShot>();
                float r = grabbed <= 1 ? ShipAttackRunner.GrabOrbit * .45f : ShipAttackRunner.GrabOrbit;
                stray.pos = centre + new Vector2(r, 0f);
                HostileShots.Register(stray);
            }
            else if (stray != null && !stray.popped)
            {
                float r = grabbed <= 1 ? ShipAttackRunner.GrabOrbit * .45f : ShipAttackRunner.GrabOrbit;
                stray.pos = centre + new Vector2(r, 0f);
            }
            heldFrames++;
            Frame(e, c, cam);
        }
        Check("HOLD: every grabbed shot swirls on the ring over the ship for the hold (" + (heldFrames * Dt).ToString("F2") + " s)",
              still && ring && heldFrames * Dt >= .4f);
        Check("... harmless: held clear of the ship, no hitbox, not a hostile shot", safe && NotHostile());
        Check("... and a shield: a stray shot in the ring's path is shot down", stray != null && stray.popped);
        Check("... no boss damage while they are held", ShipAttackHits.BossDamageDealt == dealt);
        if (stray != null) { HostileShots.Unregister(stray); Object.DestroyImmediate(stray.gameObject); }

        // THROW: one volley, homing, onto the boss
        int flyingMax = 0;
        for (float k = 0f; k < 3f && c.Runner.ActiveRuns > 0; k += Dt)
        {
            Frame(e, c, cam);
            flyingMax = Mathf.Max(flyingMax, c.Runner.GrabbedShots(true));
        }
        float got = ShipAttackHits.BossDamageDealt - dealt;
        int landed = ShipAttackRunner.VolleyHits - v0;
        Check("THROW: they leave together, one volley (" + flyingMax + " in flight at once of " + grabbed + ")", flyingMax == grabbed);
        Check("... every one homes onto the boss (" + landed + " of " + grabbed + ")", landed == grabbed);
        Check("... and the volley takes about 2.25 hearts (" + got.ToString("F2") + ", cap " + ShipAttackRunner.UfoBossHeartsPerFiring.ToString("F2") + ")",
              Mathf.Abs(got - ShipAttackRunner.UfoBossHeartsPerFiring) < .02f && got <= ShipAttackRunner.UfoBossHeartsPerFiring + 1e-3f);
        Teardown(c);
        BossEncounter.ResetRun();
    }

    static readonly FieldInfo runsField = typeof(ShipAttackRunner).GetField("runs", BindingFlags.NonPublic | BindingFlags.Instance);
    static AttackRun LiveRun(ShipAttackRunner r)
    {
        var runs = runsField != null ? runsField.GetValue(r) as AttackRun[] : null;
        if (runs != null) foreach (var x in runs) if (x != null && x.active) return x;
        return null;
    }

    // The cap: a firing that has (as if) already dealt all but .75 of its cap lands just .75, its other shots crash for
    // nothing. A volley with no boss to reach (the boss gone from view as it is thrown) deals nothing.
    static void CapAndMiss()
    {
        var cam = FreshScene(Tall);
        var c = Ship(Ufo, cam, new Vector2(0f, -.6f));
        var e = Fight();
        if (e.State != BossEncounter.Phase.Fight) { Check("(cap: the boss fight is on)", false); Teardown(c); return; }
        int ready = WaitForShots(e, c, cam, 2, 20f);
        float dealt = ShipAttackHits.BossDamageDealt;
        int capped0 = ShipAttackHits.BossHitsCapped;
        int g0 = ShipAttackRunner.ShotsGrabbed;
        c.Runner.Fire();
        var run = LiveRun(c.Runner);
        int grabbed = ShipAttackRunner.ShotsGrabbed - g0;
        Check("the grab firing carries the UFO's boss cap (" + (run != null ? run.bossCap.ToString("F2") : "no run") + ")",
              run != null && Mathf.Abs(run.bossCap - ShipAttackRunner.UfoBossHeartsPerFiring) < 1e-4f);
        if (run != null) run.bossTaken = run.bossCap - .75f;
        for (float t = 0f; t < 4f && c.Runner.ActiveRuns > 0; t += Dt) Frame(e, c, cam);
        float got = ShipAttackHits.BossDamageDealt - dealt;
        Check("CAP: a firing near its cap lands only what is left (" + got.ToString("F2") + " of .75; " + grabbed + " grabbed, " +
              (ShipAttackHits.BossHitsCapped - capped0) + " crashed for nothing)",
              ready >= 2 && grabbed >= 2 && Mathf.Abs(got - .75f) < .01f && ShipAttackHits.BossHitsCapped - capped0 >= 1);

        // MISS: the boss is out of reach as the volley leaves (its hitbox off): it flies off and deals nothing
        ready = WaitForShots(e, c, cam, 1, 20f);
        dealt = ShipAttackHits.BossDamageDealt;
        g0 = ShipAttackRunner.ShotsGrabbed;
        c.Runner.Fire();
        grabbed = ShipAttackRunner.ShotsGrabbed - g0;
        var ct = BossCt();
        for (float t = 0f; t < ShipAttackRunner.GrabPullSeconds + ShipAttackRunner.GrabHoldSeconds - .05f; t += Dt) Frame(e, c, cam);
        if (ct != null) ct.enabled = false;
        for (float t = 0f; t < 4f && c.Runner.ActiveRuns > 0; t += Dt) { Follow(e, c, cam); c.Runner.Step(Dt); }
        if (ct != null) ct.enabled = true;
        Check("MISS: a volley with no boss to reach deals nothing (" + grabbed + " grabbed, " + (ShipAttackHits.BossDamageDealt - dealt).ToString("F2") + " dealt)",
              ready >= 1 && grabbed >= 1 && ct != null && ShipAttackHits.BossDamageDealt == dealt && c.Runner.ActiveRuns == 0);
        Teardown(c);
        BossEncounter.ResetRun();
    }

    // A run of casts in the live fight (the boss firing all the while): most grab, every cast stays at or under the cap.
    static void LiveFight()
    {
        var cam = FreshScene(Tall);
        var c = Ship(Ufo, cam, new Vector2(0f, -.6f));
        var e = Fight();
        if (e.State != BossEncounter.Phase.Fight) { Check("(live: the boss fight is on)", false); Teardown(c); return; }
        const int Casts = 6;
        int grabCasts = 0;
        float worst = 0f, sum = 0f, grabSum = 0f;
        var per = new System.Text.StringBuilder();
        for (int i = 0; i < Casts && e.State == BossEncounter.Phase.Fight && !e.Destroyed; i++)
        {
            WaitForShots(e, c, cam, 2, 6f);
            float dealt = ShipAttackHits.BossDamageDealt;
            int g0 = ShipAttackRunner.ShotsGrabbed;
            c.Runner.Fire();
            bool grab = ShipAttackRunner.ShotsGrabbed > g0;
            for (float t = 0f; t < 3f && c.Runner.ActiveRuns > 0; t += Dt) Frame(e, c, cam);
            float got = ShipAttackHits.BossDamageDealt - dealt;
            per.Append(got.ToString("F2")).Append(grab ? "g " : " ");
            worst = Mathf.Max(worst, got);
            sum += got;
            if (grab) { grabCasts++; grabSum += got; }
        }
        Check("LIVE FIGHT: most casts grab the boss's shots (" + grabCasts + " of " + Casts + "; per cast " + per + ")", grabCasts >= Casts - 2);
        Check("... every cast stays at or under the cap (worst " + worst.ToString("F2") + ")", worst <= ShipAttackRunner.UfoBossHeartsPerFiring + 1e-3f);
        Check("... and the grabbing casts average about 2.25 hearts (" + (grabCasts > 0 ? grabSum / grabCasts : 0f).ToString("F2") + ")",
              grabCasts > 0 && grabSum / grabCasts >= 2f);
        Teardown(c);
        BossEncounter.ResetRun();
    }
}
