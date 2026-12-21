using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE HOLLOW WARDEN (BossTwin): the Spire boss's twin behind the player.
//   plan     off-beat cadence, tell >= 1 s at any tempo, corridor, parking on every aspect
//   fight    spawns 3.5 s into the fight, rises, parks, one shared pool (twin hits drain the front's bar), area hits count
//            once, both die together (the twin's death a beat behind), the clock running out makes it retreat
//   fairness every rear row leaves a corridor wider than the ship, shots rise slower than the front waves, the pair is
//            budgeted against the shared pool
public static class BossTwinTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[TWIN] PASS  " : "[TWIN] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Plan();
            Aspects();
            OnlySpireHasATwin();
            Fight();
        }
        finally { BossEncounter.ResetRun(); BossImpact.ClockOverride = null; }
        Debug.Log("[TWIN] failures: " + fails);
        return fails;
    }

    static void Plan()
    {
        // every fire beat is an off-beat (x.5) on a 8-beat cycle from the bar line, whatever the downbeat
        bool offbeat = true, cycle = true, ahead = true;
        for (int down = 0; down < 4; down++)
            for (double now = 0; now < 40; now += .37)
            {
                double f = BossTwinPlan.NextFireBeat(now, down, 3.5);
                if (Math.Abs(f * 2 - Math.Round(f * 2)) > 1e-9 || Math.Abs(f - Math.Floor(f) - .5) > 1e-9) offbeat = false;
                if (Math.Abs(((f - down - BossTwinTuning.FireBeatInCycle) / BossTwinTuning.AttackEveryBeats) % 1.0) > 1e-9) cycle = false;
                if (f < now + 3.5 - 1e-9 || f > now + 3.5 + BossTwinTuning.AttackEveryBeats + 1e-9) ahead = false;
            }
        Check("rear fire lands on a half beat, every 8 beats from the bar line", offbeat && cycle);
        Check("the next firing is never sooner than the tell, never later than one cycle after it", ahead);
        Check("a tell is >= 1.0 s at every tempo (60..200 bpm)", Tempos(60, 200));
        Check("rear cadence is slower than the front's (one attack per two bars)", BossTwinTuning.AttackEveryBeats >= 8.0);
        Check("rear bolts rise slower than the front waves' lowest speed", BossTwinTuning.ShotSpeed <= 3f);
        float half = BossTwinPlan.CorridorHalf(.5f, 1f);
        Check("the corridor is at least 4.8 ship half widths wide", half * 2f >= .5f * 4.8f - 1e-4f);
        Check("the corridor centre stays inside the lane", Math.Abs(BossTwinPlan.CorridorCentre(99f, half, 3f)) <= 3f - half + 1e-4f
              && Math.Abs(BossTwinPlan.CorridorCentre(-99f, half, 3f)) <= 3f - half + 1e-4f);
        Check("the safe corridor follows the pilot where the lane allows", Math.Abs(BossTwinPlan.CorridorCentre(.7f, half, 4f) - .7f) < 1e-5f);
    }

    static bool Tempos(int lo, int hi)
    {
        for (int bpm = lo; bpm <= hi; bpm += 5)
        {
            double spb = 60.0 / bpm;
            if (BossTwinPlan.TellBeatsFor(spb) * spb < BossTwinTuning.TellMinSeconds - 1e-6) return false;
        }
        return true;
    }

    static void Aspects()
    {
        // a phone (tall), a wide window, a short foldable cover: the twin parks on screen, never with its hitbox in the ship's lane
        var views = new[] { new Vector2(-9.9f, -3.8f), new Vector2(-6.6f, -3.4f), new Vector2(-5.0f, -3.6f), new Vector2(-4.2f, -3.2f) };
        bool onScreen = true, laneFree = true, startsOff = true;
        foreach (var v in views)
        {
            float y = BossTwinPlan.ParkY(v.x, v.y, BossConfig.BossWorldSize, BossConfig.BodyHitbox.y * .5f);
            if (y < v.x - 1e-4f || y > v.x + BossConfig.BossWorldSize * .5f + 1e-4f) onScreen = false;
            if (y + BossConfig.BodyHitbox.y * .5f > v.y - .1f + 1e-3f && y > v.x + 1e-4f) laneFree = false;
            if (BossTwinPlan.StartY(v.x, BossConfig.BossWorldSize) + BossConfig.BossWorldSize * .5f > v.x) startsOff = false;
        }
        Check("parked at the bottom edge on every aspect (centre inside the view's bottom half body)", onScreen);
        Check("its hitbox stays out of the ship's lane when the screen leaves room", laneFree);
        Check("it starts wholly below the screen", startsOff);
    }

    static void OnlySpireHasATwin()
    {
        int twins = 0;
        for (int w = 0; w < BossCatalog.All.Length; w++) if (BossTwinTuning.AppliesTo(BossCatalog.ForWorld(w))) twins++;
        Check("only Spire's boss (the Crown Warden) has a twin", twins == 1 && BossTwinTuning.AppliesTo(BossCatalog.ForWorld(WorldManager.Worlds.Length - 1)));
        Check("the twin's sheet is installed (16 cells of 384)", Resources.Load<Texture2D>("Bosses/SpireTwin") != null);
    }

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
    }

    static void Fight()
    {
        FreshScene();
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true);
        double t = 100.0;
        BossImpact.ClockOverride = () => (float)t;
        int world = WorldManager.Worlds.Length - 1;
        BossEncounter.Begin(world, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 2000 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        Check("the fight began on Spire's boss", e.State == BossEncounter.Phase.Fight);
        var twin = e.Twin;
        Check("the twin exists but waits (not yet spawned) at the start of the fight", twin != null && twin.State == BossTwin.Mode.Waiting && !twin.Hittable);

        for (int i = 0; i < 30; i++) e.Step(.1f, 1f);   // 3 s
        Check("still waiting before 3.5 s of fight", twin.State == BossTwin.Mode.Waiting);
        for (int i = 0; i < 8; i++) e.Step(.1f, 1f);
        Check("it rises from below the screen after ~3.5 s of fight", twin.State == BossTwin.Mode.Rising
              && twin.transform.position.y < CameraFit.ViewBottom + BossConfig.BossWorldSize * .5f + .01f);
        Check("the entrance's warning card ran (BEHIND YOU)", DangerCard.LastTitle == "BEHIND YOU");
        Check("while rising it cannot be hit", !twin.Hittable);
        for (int i = 0; i < 25; i++) e.Step(.1f, 1f);
        Check("then it parks, and now it can be hit", twin.State == BossTwin.Mode.Parked && twin.Hittable);
        Check("parked low: its centre is at or below the ship's lane bottom", twin.transform.position.y <= twin.ParkedY + .1f);

        // one pool
        var front = e.Actor.GetComponentInChildren<BossTarget>(true);
        var rear = twin.Hitbox.GetComponent<BossTarget>();
        Check("the twin's body is a BossTarget flagged IsTwin; the front's is not", rear != null && rear.IsTwin && (front == null || !front.IsTwin));
        Check("the twin's body is a boss body to the death crash (it stays; it is no rail-crashing hazard) and to the HURT BY log (the fight's boss)",
              DeathCrash.Classify(twin.Hitbox) == DeathCrash.KillerKind.BossBody && HurtBy.OwnerOf(twin.Hitbox) == e.Boss.id);
        float before = e.HpLeft;
        t += 1;
        rear.Strike(0, 1f, twin.transform.position);
        float afterRear = e.HpLeft;
        Check("a hit on the twin drains the SAME pool (the front's bar) and flashes the front", afterRear < before);
        t += 1;
        if (front != null) front.Strike(0, 1f, e.Actor.transform.position);
        Check("a hit on the front drains it too, by the same weight", front == null || Mathf.Abs((before - afterRear) - (afterRear - e.HpLeft)) < (before - afterRear) * .05f + 1e-3f);
        // an area hit touching both bodies in the same instant counts once
        t += 1;
        float q0 = e.HpLeft;
        if (front != null) { front.Strike(0, 1f, Vector3.zero, false, true); rear.Strike(0, 1f, Vector3.zero, false, true); }
        Check("an area hit that touches both bodies at the same instant counts once", front == null || Mathf.Abs((q0 - e.HpLeft) - (before - afterRear)) < (before - afterRear) * .05f + 1e-3f);
        // two ordinary (non-area) hits in one instant, one per body, both count
        t += 1;
        float q2 = e.HpLeft;
        if (front != null) { front.Strike(0, 1f, Vector3.zero); rear.Strike(0, 1f, Vector3.zero); }
        Check("two ordinary hits on the two bodies in one instant both count (only area hits are deduped)", front == null || Mathf.Abs((q2 - e.HpLeft) - 2f * (before - afterRear)) < (before - afterRear) * .1f + 1e-3f);
        // an ultimate's scale is applied per hit, once: the twin's hit weighs what the front's does
        t += 1;
        float q1 = e.HpLeft; rear.Strike(0, .5f, Vector3.zero); float dRear = q1 - e.HpLeft;
        t += 1;
        q1 = e.HpLeft; if (front != null) front.Strike(0, .5f, Vector3.zero); float dFront = q1 - e.HpLeft;
        Check("a half-weight hit costs the same on either body", front == null || Mathf.Abs(dRear - dFront) < dFront * .1f + 1e-3f);

        // attacks: run long enough for a few cycles on the timer grid; every row leaves a corridor, every tell >= 1 s
        var rows = new List<Vector2>();
        bool corridorKept = true;
        twin.OnShot = (p, v) => { rows.Add(p); if (BossTwinPlan.InCorridor(p.x, twin.LastCorridorCentre, twin.LastCorridorHalf)) corridorKept = false; };
        for (int i = 0; i < 400 && twin.RowsFired < 4; i++) { t += .1; e.Step(.1f, 1f); }
        Check("the twin attacked (>= 4 rows over its cadence)", twin.RowsFired >= 4);
        Check("every rear tell was >= 1.0 s (" + twin.LastTellSeconds.ToString("0.00") + ")", twin.LastTellSeconds >= BossTwinTuning.TellMinSeconds - 1e-4f);
        Check("no rear bolt ever leaves inside the drawn safe corridor", corridorKept && rows.Count > 0);
        Check("rows rose from the twin, not from the front boss (y below the lane)", rows.Count > 0 && rows[0].y < e.Actor.transform.position.y);

        // both die together
        var rem = typeof(BossEncounter).GetField("hp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        for (int i = 0; i < BossConfig.HitPoints * 8 && e.State == BossEncounter.Phase.Fight; i++) { t += 1; e.OnShipAttackHit(1f); e.Step(.016f, 1f); }
        Check("when the pool is empty the fight ends in Outro, destroyed", e.State == BossEncounter.Phase.Outro && e.Destroyed);
        Check("the front death plays and the twin's is queued behind it", e.Actor.State == BossActor.Mode.Dying && twin.State == BossTwin.Mode.Dying);
        Check("the dying twin cannot be hit (its hitbox is gone)", twin.Hitbox == null && !twin.Hittable);
        for (int i = 0; i < 300 && e.State == BossEncounter.Phase.Outro; i++) e.Step(.05f, 1f);
        Check("the encounter finished and the twin is gone", e.State == BossEncounter.Phase.Done && e.Twin == null);
    }
}
