using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// STAR DUST: the "+N" of caught dust over the ship (DustTally, ScoreHud.DustTally.cs) and the poured dust's linger
// (DustLinger, DustPourPiece, moveItemEnmInStrightLine). User, 2026-12-14: "when picking up fractional stardusts show +
// numbers so it can feel like something's being picked up"; "star dust that gets poured out is passing the player too quick
// for them to catch it and collect, let it linger longer before it goes away".
//
//   1  the figure: +0.25 / +0.5 / +0.75 / +1 / +1.25 / +3 (no trailing zeros), each string made once
//   2  the merge: catches within QuietSeconds add up to one total; a quiet gap starts a new one; it fades, then clears
//   3  the HUD: one Text over the ship in the dust's amber at a prewarmed size, ticking up and punching, frozen with the
//      world, cleared on death; nothing allocated per catch once warm
//   4  the live catch: every piece (fractions, 1s, 3s, 5s) raises its face value; the per-piece dust score popup is off
//      with dust level-ups on (and still there with them off); the points are paid either way
//   5  the linger: the drag on the scroll, the life after landing, the blink, back to the pool, the magnet's hold
//   6  the pools and the magnet's list still cover the longer-lived dust
//   7  (PAUSE_DUSTLINGER_STILLS=<dir>) the demo frames
public static class DustLingerTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DUSTLINGER] PASS  " : "[DUSTLINGER] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Figure();
            Merge();
            Hud();
            LiveCatch();
            Linger();
            Pools();
            string stills = System.Environment.GetEnvironmentVariable("PAUSE_DUSTLINGER_STILLS");
            if (!string.IsNullOrEmpty(stills)) Stills(stills);
        }
        finally
        {
            RunLevel.ForceForTests = false;
            PrefabPool.ForceInEditMode = false;
            PrefabPool.ClearAndDestroy();
            PrefabPool.Clear();
            DustDrops.SpawnOverride = null; DustDrops.PourOverride = null; DustDrops.BitOverride = null; DustDrops.Roll = null;
            EliteSystem.PlayerOverride = null;
            buttonClicks.playerDied = false;
            startMenu.youAreInTutorial = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[DUSTLINGER] failures: " + fails);
        return fails;
    }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    // ---- 1. the figure ----------------------------------------------------------------------------------------------

    static void Figure()
    {
        var want = new Dictionary<int, string> { { 1, "+0.25" }, { 2, "+0.5" }, { 3, "+0.75" }, { 4, "+1" }, { 5, "+1.25" }, { 6, "+1.5" }, { 7, "+1.75" }, { 12, "+3" }, { 20, "+5" }, { 22, "+5.5" }, { 400, "+100" }, { 4097, "+1024.25" } };
        bool ok = true;
        string seen = "";
        foreach (var kv in want) { string got = DustTally.Format(kv.Key); ok &= got == kv.Value; seen += got + " "; }
        Check("the figure drops trailing zeros: " + seen.Trim(), ok);
        Check("a piece's face value in quarters: a 1 is 4, a 3 is 12, a 5 is 20",
              DustTally.QuartersOf(DustSize.Small) == 4 && DustTally.QuartersOf(DustSize.Medium) == 12 && DustTally.QuartersOf(DustSize.Large) == 20);
        DustTally.Prewarm();
        Check("each figure up to +" + (DustTally.CachedQuarters / 4) + " is made once and kept (the same string every time)",
              ReferenceEquals(DustTally.Format(7), DustTally.Format(7)) && ReferenceEquals(DustTally.Format(DustTally.CachedQuarters), DustTally.Format(DustTally.CachedQuarters)));
        // (always a point: the figure does not follow the device's culture)
        var was = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Check("always a point, never a comma (a German phone: " + DustTally.Format(DustTally.CachedQuarters + 6) + ")", DustTally.Format(DustTally.CachedQuarters + 6) == "+257.5");
        }
        finally { System.Threading.Thread.CurrentThread.CurrentCulture = was; }
    }

    // ---- 2. the merge -----------------------------------------------------------------------------------------------

    static void Merge()
    {
        var run = DustTally.NewRun();
        Check("nothing caught: nothing shows", !run.Showing && !run.Live && run.Since < 0f);
        bool fresh = run.Add(1);
        Check("the first catch starts a total: +0.25", fresh && run.Quarters == 1 && DustTally.Format(run.Quarters) == "+0.25" && run.Live && run.Alpha == 1f);
        // a pour vacuumed up: a piece every 50-120 ms
        int[] pieces = { 2, 1, 3, 4, 1, 2, 12 };
        float[] gaps = { .05f, .12f, .08f, .1f, .06f, .2f, .35f };
        int expect = 1;
        bool merged = true;
        string ticks = "+0.25";
        for (int i = 0; i < pieces.Length; i++)
        {
            run.Step(gaps[i]);
            merged &= !run.Add(pieces[i]);
            expect += pieces[i];
            merged &= run.Quarters == expect;
            ticks += " " + DustTally.Format(run.Quarters);
        }
        Check("catches within " + DustTally.QuietSeconds + " s of each other add up to ONE rising total: " + ticks, merged && run.Catches == 8 && expect == 26);
        run.Step(DustTally.QuietSeconds - .01f);
        Check("... still live just under the quiet gap", run.Live && run.Alpha == 1f);
        run.Step(.02f);
        float a0 = run.Alpha;
        run.Step(DustTally.FadeSeconds * .5f);
        float a1 = run.Alpha;
        run.Step(DustTally.FadeSeconds * .3f);
        float a2 = run.Alpha;
        Check("after " + DustTally.QuietSeconds + " s quiet it is done: it fades in steps (" + a0 + " -> " + a1 + " -> " + a2 + "), the figure held",
              !run.Live && run.Showing && a0 == 1f && a1 < a0 && a2 < a1 && run.Quarters == 26);
        fresh = run.Add(2);
        Check("the next catch after the quiet gap starts a NEW total (+0.5, not +7)", fresh && run.Quarters == 2 && run.Catches == 1 && run.Live);
        run.Step(DustTally.QuietSeconds + DustTally.FadeSeconds + .01f);
        Check("... and once faded it clears", !run.Showing && run.Since < 0f && run.Quarters == 0);
        run.Add(3);
        run.Step(0f);
        Check("it freezes with the world (a 0 step changes nothing)", run.Since == 0f && run.Live);
        run.Step(-1f);
        Check("the run's end clears it", !run.Showing && run.Quarters == 0);
    }

    // ---- 3. the HUD -------------------------------------------------------------------------------------------------

    static ScoreHud MakeHud(out GameObject root)
    {
        var canvas = new GameObject("~DustCanvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        root = canvas.gameObject;
        var text = new GameObject("Speed", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(canvas.transform, false);
        text.font = AtlasLogUi.FindFont();
        return ScoreHud.AttachPopupsOnly(canvas.gameObject, text);
    }

    static void Hud()
    {
        ShotFeelTest.FreshScene();
        var hud = MakeHud(out var root);
        var ship = new GameObject("~ship");
        ship.transform.position = new Vector3(0f, -2f, 0f);
        EliteSystem.PlayerOverride = ship.transform;
        Check("the tally's Text is built with the popups (no object made on the first catch), hidden",
              hud.DustTallyText != null && !hud.DustTallyShowing && hud.DustTallyText.name == ScoreHud.DustTallyName && hud.DustTallyText.transform.parent == root.transform);
        var t = hud.ShowDustCatch(1, ship.transform.position);
        var c = t.color;
        bool size = System.Array.IndexOf(ScoreHud.PrewarmSizes, ScoreHud.DustTallySize) >= 0;
        Check("a caught 0.25 shows \"+0.25\" over the ship, in the dust's own amber (#FFB43C), at a prewarmed HUD size (" + t.fontSize + "), bold with the ink outline, not raycast",
              hud.DustTallyShowing && t.text == "+0.25" && Mathf.Approximately(c.r, AkiraPalette.Amber.r) && Mathf.Approximately(c.g, AkiraPalette.Amber.g) && Mathf.Approximately(c.b, AkiraPalette.Amber.b) &&
              size && t.fontStyle == FontStyle.Bold && t.GetComponent<Outline>() != null && !t.raycastTarget && t.font == AtlasLogUi.FindFont());
        Vector2 p0 = t.rectTransform.anchoredPosition;
        Check("... popping in from a fresh total (x" + t.rectTransform.localScale.x + "), at whole canvas units (crisp)",
              Mathf.Approximately(t.rectTransform.localScale.x, ScoreHud.DustTallyPop) && p0.x == Mathf.Round(p0.x) && p0.y == Mathf.Round(p0.y));
        hud.StepPopups(1f / 12f + .001f);
        hud.StepPopups(1f / 12f);
        Check("... and it settles (x" + t.rectTransform.localScale.x + ")", Mathf.Approximately(t.rectTransform.localScale.x, 1f));
        hud.StepPopups(.05f);
        hud.ShowDustCatch(2, ship.transform.position);
        hud.StepPopups(.05f);
        hud.ShowDustCatch(4, ship.transform.position);
        Check("more catches tick the SAME figure up (+0.25 -> +0.75 -> +1.75) and punch it (x" + t.rectTransform.localScale.x + ")",
              hud.DustTallyText == t && t.text == "+1.75" && Mathf.Approximately(t.rectTransform.localScale.x, ScoreHud.DustTallyPunch));
        // it follows the ship while live
        ship.transform.position = new Vector3(1.2f, -1f, 0f);
        Vector2 before = t.rectTransform.anchoredPosition;
        hud.StepPopups(0f);
        Check("frozen world: it holds still", t.rectTransform.anchoredPosition == before);
        hud.StepPopups(.05f);
        Vector2 moved = t.rectTransform.anchoredPosition;
        Check("it follows the ship while live (" + before + " -> " + moved + ")", moved.x > before.x && moved.y > before.y);
        hud.StepPopups(DustTally.QuietSeconds + .1f);
        Vector2 rising = t.rectTransform.anchoredPosition;
        float alpha = t.color.a;
        hud.StepPopups(.25f);
        Check("quiet: it rises (" + rising.y + " -> " + t.rectTransform.anchoredPosition.y + ") and fades in steps (" + alpha + " -> " + t.color.a + ")",
              t.rectTransform.anchoredPosition.y > rising.y && t.color.a < alpha && hud.DustTallyShowing);
        hud.StepPopups(1f);
        Check("... then it is gone", !hud.DustTallyShowing);
        hud.ShowDustCatch(12, ship.transform.position);
        Check("the next catch is a new total: +3", t.text == "+3" && hud.DustTallyShowing);
        hud.StepPopups(-1f);
        Check("death clears it", !hud.DustTallyShowing);

        // nothing allocated per catch or per frame once warm
        long control;
        if (TestHarness.AllocMeterWorks(out control))
        {
            hud.ShowDustCatch(1, ship.transform.position); hud.StepPopups(.02f);
            long bytes = TestHarness.AllocatedBytes(() =>
            {
                for (int i = 0; i < 20; i++) { hud.ShowDustCatch(1 + i % 3, ship.transform.position); hud.StepPopups(.03f); }
            });
            Check("twenty catches and their frames allocate nothing once warm (" + bytes + " B)", bytes == 0);
        }
        else Check("the allocation meter sees allocations", false);
        hud.StepPopups(-1f);

        // the HUD listens: the event reaches it
        int heard = 0, heardQ = 0;
        System.Action<int, Vector3> probe = (q, at) => { heard++; heardQ += q; };
        DustTally.Caught += probe;
        DustTally.OnCaught(3, Vector3.zero);
        DustTally.OnCaught(0, Vector3.zero);
        DustTally.Caught -= probe;
        string src = File.ReadAllText("Assets/Scripts/UI/ScoreHud.cs");
        Check("the event carries each catch (a 0 is dropped) and the HUD subscribes with the score's own popups",
              heard == 1 && heardQ == 3 && src.Contains("DustTally.Caught += OnDustCaught;") && src.Contains("DustTally.Caught -= OnDustCaught;") && src.Contains("StepDustTally(dt);"));
        EliteSystem.PlayerOverride = null;
        Object.DestroyImmediate(ship);
        Object.DestroyImmediate(root);
    }

    // ---- 4. the live catch ------------------------------------------------------------------------------------------

    static GameObject Star(string name)
    {
        var go = new GameObject(name + "(Clone)", typeof(CircleCollider2D));
        go.tag = "pickUp";
        return go;
    }

    static void LiveCatch()
    {
        for (int pass = 0; pass < 2; pass++)
        {
            bool on = pass == 1;
            ShotFeelTest.FreshScene();
            RunLevel.ForceForTests = on;
            startMenu.youAreInTutorial = false;
            buttonClicks.playerDied = false;
            PlayerPrefs.SetString("HasDoneTut", "true");
            ShotAtoms.BeginRun(3);
            score.paysRealDust = false; score.tutorialCurrency = 0f;
            RunScore.BeginRun(true, true);
            var rig = ShotAtomsTest.SpawnShip();
            var caught = new List<int>();
            int dustPopups = 0;
            System.Action<int, Vector3> probe = (q, at) => caught.Add(q);
            System.Action<int, Vector3, RunScore.Source> scored = (p, at, s) => { if (s == RunScore.Source.Dust) dustPopups++; };
            DustTally.Caught += probe;
            RunScore.Scored += scored;
            long pointsBefore = RunScore.Total;
            try
            {
                if (on)
                    for (int q = 1; q <= 3; q++) rig.trigger(DustBitPickup.Build(q, Vector3.one, null).GetComponent<Collider2D>());
                foreach (string n in new[] { "smStar1", PickupArt.MediumStar, "LargeStar1" })
                {
                    rig.trigger(Star(n).GetComponent<Collider2D>());
                    if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
                }
            }
            finally { DustTally.Caught -= probe; RunScore.Scored -= scored; }
            long points = RunScore.Total - pointsBefore;
            if (on)
                Check("ON: every piece caught raises its face value for the \"+N\" (0.25, 0.5, 0.75, 1, 3, 5 -> " + string.Join(",", caught) + " quarters), the per-piece dust score popup is off (" + dustPopups +
                      ") and the points are still paid (" + points + ")",
                      string.Join(",", caught) == "1,2,3,4,12,20" && dustPopups == 0 && points >= ScoreRules.SmallDust + ScoreRules.MediumDust + ScoreRules.LargeDust);
            else
                Check("OFF (dust level-ups off): no \"+N\" of dust (" + caught.Count + "), the score popups of the 1 / 3 / 5 as before (" + dustPopups + ")", caught.Count == 0 && dustPopups == 3 && points > 0);
            Object.DestroyImmediate(rig.ship);
        }
        RunLevel.ForceForTests = false;
    }

    // ---- 5. the linger ----------------------------------------------------------------------------------------------

    // Seconds a piece dropped at `deathY` stays on a view whose bottom is `bottom`, at board speed `speed`; `linger`: the
    // new drag and life, else the old full-speed scroll.
    static float OnScreen(DustPour.Launch l, float deathY, float bottom, float speed, bool linger)
    {
        const float dt = 1f / 120f;
        float y = deathY, t = 0f;
        Vector2 applied = Vector2.zero;
        while (t < 30f)
        {
            t += dt;
            float share = linger ? DustLinger.Drift(t) : 1f;
            y -= (linger ? DustLinger.Fall(speed * 30f, share, t >= l.Done) : speed * 30f * share) * dt;
            Vector2 at = DustPour.Offset(l, t);
            y += at.y - applied.y; applied = at;
            if (y < bottom) return t;
            if (linger && DustLinger.Expired(l, t)) return t;
        }
        return t;
    }

    static void Linger()
    {
        Check("the numbers: the scroll's share eases 1 -> " + DustLinger.DriftShare + " (time constant " + DustLinger.DragSeconds + " s), " + DustLinger.LingerSeconds + " s on the board after landing, the last " +
              DustLinger.BlinkSeconds + " s blinking",
              DustLinger.Drift(0f) == 1f && DustLinger.Drift(DustLinger.DragSeconds) < .55f && Mathf.Abs(DustLinger.Drift(1.5f) - DustLinger.DriftShare) < .01f &&
              DustLinger.Drift(.1f) > DustLinger.Drift(.2f) && DustLinger.LingerSeconds >= 14f && DustLinger.MaxFallPerSecond <= .25f && DustLinger.BlinkSeconds >= 1f && DustLinger.BlinkSeconds < DustLinger.LingerSeconds);
        var l = DustPour.Roll(DustPour.Body.Enemy, DustDrops.Weight(1), 3, 12, Seeded(5));
        float life = DustLinger.Life(l);
        int toggles = 0;
        bool last = true, steadyBefore = true;
        for (float t = 0f; t < life + .2f; t += 1f / 60f)
        {
            bool v = DustLinger.Visible(l, t);
            if (t < life - DustLinger.BlinkSeconds - .01f) steadyBefore &= v;
            if (v != last) toggles++;
            last = v;
        }
        Check("drawn steadily until its last " + DustLinger.BlinkSeconds + " s, then it blinks (" + toggles + " flips, quicker at the very end), then gone at " + life.ToString("0.00") + " s",
              steadyBefore && toggles >= 12 && !DustLinger.Visible(l, life) && DustLinger.Expired(l, life) && !DustLinger.Expired(l, life - .01f));

        // how long a piece stays catchable, before and after: a kill in the middle of a 16:9 view (half height 6.6)
        string table = "";
        bool longer = true;
        foreach (float speed in new[] { .15f, .25f, SpeedRamp.Cap })
        {
            float was = OnScreen(l, 0f, -6.6f, speed, false), now = OnScreen(l, 0f, -6.6f, speed, true);
            float wasHigh = OnScreen(l, 3f, -6.6f, speed, false), nowHigh = OnScreen(l, 3f, -6.6f, speed, true);
            table += "speed " + speed.ToString("0.00") + ": mid " + was.ToString("0.0") + " -> " + now.ToString("0.0") + " s, high " + wasHigh.ToString("0.0") + " -> " + nowHigh.ToString("0.0") + " s; ";
            longer &= now >= 2f * was && nowHigh >= 2f * wasHigh && now <= life + .01f;
        }
        Debug.Log("[DUSTLINGER] ON SCREEN " + table);
        Check("a poured piece stays at least twice as long within reach (old -> new): " + table, longer);

        // a live piece: the mover rides only its share, the pour stays exact, it expires back to its pool
        ShotFeelTest.FreshScene();
        PrefabPool.ClearAndDestroy(); PrefabPool.Clear();
        PrefabPool.ForceInEditMode = true;
        const string key = "~lingerBit";
        System.Func<GameObject> build = () => DustBitPickup.Build(2, Vector3.one, null);
        var go = PrefabPool.Get(key, build, new Vector3(0f, 2f, 0f), Quaternion.identity);
        var piece = DustPourPiece.Ensure(go);
        var mover = go.GetComponent<moveItemEnmInStrightLine>();
        var art = go.GetComponent<SpriteRenderer>();
        var body = go.GetComponent<Collider2D>();
        piece.Begin(l);
        const float dt = 1f / 60f, speedNow = .25f;
        float frames = 0f;
        while (piece.Pouring && frames < 600) { mover.Step(dt, speedNow, 10f, -50f); piece.Step(dt); frames++; }
        float y0 = go.transform.position.y;
        for (int i = 0; i < 60; i++) { mover.Step(dt, speedNow, 10f, -50f); piece.Step(dt); }
        float fell = y0 - go.transform.position.y, full = speedNow * 30f;
        Check("landed, it LINGERS: catchable, drawn, and the board's scroll moves it " + fell.ToString("0.00") + " units a second (the full scroll is " + full.ToString("0.00") + ")",
              piece.Lingering && !piece.Pouring && body.enabled && art.enabled && fell > 0f && fell <= DustLinger.MaxFallPerSecond + .02f && fell < full * (DustLinger.DriftShare + .1f));
        // the magnet holds it: it does not age while held
        mover.enabled = false;
        float ageHeld = piece.Age;
        for (int i = 0; i < 600; i++) piece.Step(dt);
        Check("held by the magnet (its mover off) it does not age or blink (10 s held)", piece.Age == ageHeld && piece.Lingering && art.enabled && go.activeSelf);
        mover.enabled = true;
        bool blinked = false, alwaysCatchable = true, gone = false;
        int steps = 0;
        while (steps < 1200)
        {
            steps++;
            if (!piece.Step(dt)) { gone = true; break; }
            blinked |= !art.enabled;
            alwaysCatchable &= body.enabled;
        }
        PrefabPool.Flush();
        Check("its last seconds it blinks, catchable all along, then it goes BACK TO ITS POOL (" + PrefabPool.FreeCount(key) + " idle), not destroyed",
              gone && blinked && alwaysCatchable && !piece.Lingering && PrefabPool.FreeCount(key) == 1 && go != null);
        var again = PrefabPool.Get(key, build, Vector3.zero, Quaternion.identity);
        var againPiece = again.GetComponent<DustPourPiece>();
        Check("reused, it starts clean: drawn, not lingering, the full scroll until it pours again",
              again == go && againPiece.DriftShare == 1f && !againPiece.Lingering && !againPiece.Pouring && again.GetComponent<SpriteRenderer>().enabled);
        // a plain pickup (no pour) rides the full scroll as ever
        var plain = new GameObject("~plain");
        var plainMover = plain.AddComponent<moveItemEnmInStrightLine>();
        plainMover.Step(1f, speedNow, 10f, -50f);
        Check("a pickup that was not poured rides the full scroll as before", Mathf.Abs(-plain.transform.position.y - full) < 1e-3f);
        Object.DestroyImmediate(plain);
        Pooled.Remove(again);
        PrefabPool.ClearAndDestroy(); PrefabPool.Clear();
        PrefabPool.ForceInEditMode = false;
        string mv = File.ReadAllText("Assets/Scripts/Gameplay/moveItemEnmInStrightLine.cs");
        Check("the mover reads the piece once per life (no lookup per frame)", mv.Contains("if (!pourChecked) { pourChecked = true; TryGetComponent(out pour); }") && mv.Contains("pourChecked = false;"));
    }

    // ---- 6. the pools ---------------------------------------------------------------------------------------------------

    public const float PeakKillsPerSecond = 2f;   // a busy stretch: two kills a second, every one's shower lingering its full life

    static void Pools()
    {
        var boss = DustDrops.Boss(99);
        var elite = DustDrops.Elite();
        float mean = 0f;
        for (int i = 0; i < DustDropTuning.ClusterChance.Length; i++) mean += DustDropTuning.ClusterChance[i] * (DustDropTuning.ClusterMin + i);
        // the longest a shower piece lives: its pour (the slowest a 3 flies) and the linger
        float life = .9f + DustLinger.LingerSeconds;
        float shower = PeakKillsPerSecond * mean * life;
        var mix = DustDropTuning.EnemyMix;
        int bitsAlive = Mathf.CeilToInt(boss.q1 + elite.q1 + shower * mix[0]);
        int onesAlive = Mathf.CeilToInt(boss.ones + elite.ones + shower * mix[3]);
        int threesAlive = Mathf.CeilToInt(boss.threes + shower * mix[DustDropTuning.MixThree]);
        int twosAlive = Mathf.CeilToInt(boss.twos + elite.twos + shower * mix[4]), foursAlive = Mathf.CeilToInt(boss.fours + elite.fours + shower * mix[6]);
        int fivesAlive = boss.fives + elite.fives;
        int total = boss.Pieces + elite.Pieces + Mathf.CeilToInt(shower);
        Debug.Log("[DUSTLINGER] ALIVE at worst: " + Mathf.CeilToInt(shower) + " shower pieces (" + PeakKillsPerSecond + " kills/s x " + mean.ToString("0.00") + " x " + life.ToString("0.0") + " s) + a capped boss burst (" +
                  boss.Pieces + ") + an elite (" + elite.Pieces + ") = " + total + "; 0.25s " + bitsAlive + ", 1s " + onesAlive + ", 3s " + threesAlive + ", 5s " + fivesAlive);
        Check("the prewarmed pools cover the longer-lived dust with no build: " + bitsAlive + " of the commonest fraction (pool " + spawnGoodStuff.DustPrewarmBit + "), " + onesAlive + " ones (" + spawnGoodStuff.DustPrewarmSmall +
              "), " + threesAlive + " threes (" + spawnGoodStuff.DustPrewarmMedium + "), " + fivesAlive + " fives (" + spawnGoodStuff.DustPrewarmLarge + ")",
              twosAlive <= spawnGoodStuff.DustPrewarmTwo && foursAlive <= spawnGoodStuff.DustPrewarmFour && bitsAlive <= spawnGoodStuff.DustPrewarmBit && onesAlive <= spawnGoodStuff.DustPrewarmSmall && threesAlive <= spawnGoodStuff.DustPrewarmMedium && fivesAlive <= spawnGoodStuff.DustPrewarmLarge);
        Check("... the caps keep them all when they come back (" + spawnGoodStuff.DustCapBit + " / " + spawnGoodStuff.DustCapSmall + ")",
              spawnGoodStuff.DustCapBit >= spawnGoodStuff.DustPrewarmBit && spawnGoodStuff.DustCapSmall >= spawnGoodStuff.DustPrewarmSmall && spawnGoodStuff.DustCapBit <= PrefabPool.MaxCap);
        Check("the magnet's tracking list starts big enough for all of it and the atoms (" + total + " + 40 <= " + MagnetPull.StartGoodies + "): no growth, no allocation",
              total + 40 <= MagnetPull.StartGoodies);
    }

    // ---- 7. the demo frames -----------------------------------------------------------------------------------------------

    // One frame of the demo, `at` s after a kill straight above the ship: the pour, where the pieces are (with the drag or
    // the old full scroll), the ones the ship has caught gone and their total over it.
    static void Stills(string dir)
    {
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("pixel-8") ?? FitDevice.All[0];
        foreach (var d in FitDevice.All) if (d.w == 1080 && d.h == 2400) { device = d; break; }
        RunLevel.ForceForTests = true;
        var paused = ScreenFitScreens.Find("game-paused");
        foreach (bool linger in new[] { true, false })
            foreach (float at in linger ? new[] { .6f, 1.2f, 2.0f, 2.6f, 3.2f, 4.0f, 5.4f } : new[] { .6f, 1.2f, 2.0f })
            {
                float when = at;
                bool mode = linger;
                ScreenFitRunner.Run(new FitScreen
                {
                    id = "dust-linger", scene = paused.scene, title = "dust linger", gameplayView = true, fullBleed = true,
                    stage = rig =>
                    {
                        paused.stage(rig);
                        var pausedIcon = SceneUtil.FindAny("paused");
                        if (pausedIcon != null) pausedIcon.SetActive(false);
                        var shipGo = SceneUtil.FindAny("~FitShip");
                        Vector3 ship = shipGo != null ? shipGo.transform.position : new Vector3(0f, rig.WorldView.yMin + 2f, 0f);
                        if (shipGo != null) EliteSystem.PlayerOverride = shipGo.transform;
                        Stage(rig, ship, when, mode);
                        Canvas.ForceUpdateCanvases();
                    },
                }, device, Path.Combine(dir, (linger ? "new" : "old") + "_t" + Mathf.RoundToInt(at * 100f).ToString("000") + ".png"), 1600);
            }
        EliteSystem.PlayerOverride = null;
        RunLevel.ForceForTests = false;
        ScreenFitScreens.ForgetStripChecks();
        Debug.Log("[DUSTLINGER] stills written to " + dir);
    }

    struct Staged { public int quarters; public Vector3 death; public DustPour.Launch l; }

    static void Stage(ScreenFitRig rig, Vector3 ship, float at, bool linger)
    {
        var view = rig.WorldView;
        var pieces = new List<Staged>();
        DustDrops.Roll = Seeded(11);
        DustDrops.PourOverride = (sz, death, l) => pieces.Add(new Staged { quarters = DustTally.QuartersOf(sz), death = death, l = l });
        DustDrops.BitOverride = (q, death, l) => pieces.Add(new Staged { quarters = q, death = death, l = l });
        // an ordinary kill and an elite, up the screen from the ship, a little to the side of it
        var e = new GameObject("enemyShip") { tag = "Enimey" };
        e.transform.position = new Vector3(ship.x - .35f, view.center.y + 1.2f, 0f);
        DustDrops.Drop(new DustDrops.Cluster { q1 = 6, q2 = 4, q3 = 2, ones = 2, threes = 1 }, e.transform.position, DustPour.Body.Enemy);
        DustDrops.Drop(DustDrops.Elite(), new Vector3(ship.x + .5f, view.center.y + 2.6f, 0f), DustPour.Body.Elite);
        Object.DestroyImmediate(e);
        DustDrops.PourOverride = null; DustDrops.BitOverride = null; DustDrops.Roll = null;

        // the ship climbs into the shower at a steady pace (its reach), catching what passes within CatchRadius
        const float speed = .25f, dt = 1f / 120f, CatchRadius = .42f, ShipClimb = 2.4f, ShipReact = .5f, ShipReach = 2.4f;
        var styler = Object.FindFirstObjectByType<HudStyler>();
        var hud = ScoreHud.Current ?? (styler != null ? styler.GetComponent<ScoreHud>() : Object.FindFirstObjectByType<ScoreHud>());
        var shipGo = SceneUtil.FindAny("~FitShip");
        if (shipGo != null)
        {
            // (the stand-in drawn as the stock ship, at about its in-run size)
            var sr = shipGo.GetComponent<SpriteRenderer>();
            var hull = ShipHullArt.Get(1, ShipSkins.Stock, 0, 0);
            if (sr != null && hull != null) { sr.sprite = hull; sr.sortingOrder = 12; shipGo.transform.localScale = Vector3.one * (1.05f / hull.bounds.size.x); }
            shipGo.SetActive(true);
        }
        // (the paused screen's own prompt is not part of this moment)
        foreach (var label in Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (label.text != null && label.text.StartsWith("Place finger")) label.gameObject.SetActive(false);
        var ys = new float[pieces.Count];
        var applied = new Vector2[pieces.Count];
        var caughtAt = new float[pieces.Count];
        for (int i = 0; i < pieces.Count; i++) { ys[i] = 0f; caughtAt[i] = -1f; }
        float scroll = 0f;
        Vector3 shipAt = ship + new Vector3(1.7f, .4f, 0f);   // (off to the side: the pilot has to go for it)
        for (float t = dt; t <= at + 1e-4f; t += dt)
        {
            // (it reacts after ShipReact, then chases what is left of the shower at the pilot's pace)
            if (t > ShipReact)
            {
                Vector3 sum = Vector3.zero; int n = 0;
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (caughtAt[i] >= 0f || !DustPour.Out(pieces[i].l, t)) continue;
                    Vector3 q = pieces[i].death + (Vector3)DustPour.Offset(pieces[i].l, t) + Vector3.up * ys[i];
                    if (q.y < view.yMin) continue;
                    sum += q; n++;
                }
                if (n > 0)
                {
                    Vector3 target = sum / n;
                    target.y = Mathf.Min(target.y, ship.y + ShipReach);
                    shipAt = Vector3.MoveTowards(shipAt, new Vector3(target.x, target.y, 0f), ShipClimb * dt);
                }
            }
            if (shipGo != null) shipGo.transform.position = shipAt;
            if (hud != null) hud.StepPopups(dt);
            for (int i = 0; i < pieces.Count; i++)
            {
                if (caughtAt[i] >= 0f) continue;
                var p = pieces[i];
                float share = linger ? DustLinger.Drift(t) : 1f;
                ys[i] -= speed * 30f * share * dt;
                if (!DustPour.Out(p.l, t)) continue;
                if (linger && DustLinger.Expired(p.l, t)) { caughtAt[i] = 999f; continue; }
                Vector3 pos = p.death + (Vector3)DustPour.Offset(p.l, t) + Vector3.up * ys[i];
                if (DustPour.Settled(p.l, t) || !DustPour.Airborne(p.l, t))
                    if ((pos - shipAt).sqrMagnitude < CatchRadius * CatchRadius)
                    {
                        caughtAt[i] = t;
                        if (hud != null) hud.ShowDustCatch(p.quarters, shipAt);
                    }
            }
        }
        if (shipGo != null) shipGo.transform.position = shipAt;
        if (hud != null) hud.StepPopups(0f);
        int left = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (caughtAt[i] >= 0f) continue;
            var p = pieces[i];
            if (!DustPour.Out(p.l, at)) continue;
            if (linger && !DustLinger.Visible(p.l, at)) continue;
            Vector3 pos = p.death + (Vector3)DustPour.Offset(p.l, at) + Vector3.up * ys[i];
            if (pos.y < view.yMin - .3f) continue;
            var go = p.quarters < 4 ? Bit(p.quarters, pos) : Dust(DustDrops.SizeOf(p.quarters), pos);
            go.transform.localScale *= DustPour.Scale(p.l, at);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, DustPour.Angle(p.l, at));
            left++;
        }
        // a caption over the board
        var canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (hud != null && hud.DustTallyText != null && canvas == null) canvas = hud.DustTallyText.canvas;
        if (canvas != null)
        {
            var cap = new GameObject("~caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            cap.transform.SetParent(canvas.rootCanvas.transform, false);
            cap.font = AtlasLogUi.FindFont(); cap.fontSize = 30; cap.fontStyle = FontStyle.Bold; cap.alignment = TextAnchor.MiddleCenter;
            cap.horizontalOverflow = HorizontalWrapMode.Overflow; cap.verticalOverflow = VerticalWrapMode.Overflow;
            cap.color = linger ? AkiraPalette.Cyan : AkiraPalette.Amber;
            int caughtQ = 0;
            for (int i = 0; i < pieces.Count; i++) if (caughtAt[i] >= 0f && caughtAt[i] < 900f) caughtQ += pieces[i].quarters;
            cap.text = (linger ? "NEW" : "OLD") + "  t=" + at.ToString("0.0") + "s  caught " + DustTally.Format(caughtQ) + "  " + left + " left";
            cap.rectTransform.anchoredPosition = new Vector2(0f, -120f);
            cap.rectTransform.sizeDelta = new Vector2(700f, 60f);
            cap.gameObject.AddComponent<Outline>().effectColor = AkiraPalette.Ink;
        }
    }

    static GameObject Bit(int quarters, Vector3 at)
    {
        var go = new GameObject("~bit", typeof(SpriteRenderer));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = DustBitPickup.Art(quarters);
        sr.sortingOrder = 8;
        go.transform.position = at;
        var one = StarDustArt.Get(DustSize.Small);
        if (sr.sprite != null && one != null) go.transform.localScale = Vector3.one * (.24f / one.bounds.size.x);
        return go;
    }

    static GameObject Dust(DustSize size, Vector3 at)
    {
        var go = new GameObject("~dust", typeof(SpriteRenderer));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = StarDustArt.Get(size);
        sr.sortingOrder = 8;
        go.transform.position = at;
        float units = size == DustSize.Large ? .40f : size == DustSize.Medium ? .32f : .24f;
        if (sr.sprite != null) go.transform.localScale = Vector3.one * units / sr.sprite.bounds.size.x;
        return go;
    }
}
