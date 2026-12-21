using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE CLIMB (World 8, Spire; ClimbPass / AltitudePass.DriveClimb / AltitudeChange / WorldBackdrop.SwapBand / ClimbRoster).
//
//   Tuning    gates on the level clock before the boss warning, in order, with room for warn and punch; the swap sits inside the cloud
//   Machine   walked on the level clock: warn WarnSeconds ahead of each gate, then the punch; the band swaps once per punch INSIDE it; the
//             ship is safe exactly while punching; threats live only in the roots; late arrival catches up; boss -> crown at once
//   Live      the real AltitudeChange on a live Spire backdrop: starts low, "ASCENDING" per gate, next set staged then cross-faded under the
//             punch (alphas sum to 1), shield + spawn hold through the punch, speed caps, roster mix, a visit leaves nothing behind
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites ClimbPassTest
public static class ClimbPassTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CLIMB] PASS  " : "[CLIMB] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const float Level = WorldManager.BaselineWorldSeconds;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled, savedSpeedHold = AltitudeSpeed.Enabled;
        ClimbBands.SeedOverride = 5;   // ground A (Anchor Ward) + high A (the Listening Deck): the sets the live checks below expect
        try
        {
            Tuning();
            Machine();
            CatchUp();
            Forced();
            Blocked();
            Roster();
            Live();
        }
        finally
        {
            ClimbBands.SeedOverride = -1;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.PlayOverride = false;
            AltitudeChange.Reset();
            AltitudeTuning.Enabled = savedEnabled;
            AltitudeSpeed.Enabled = savedSpeedHold;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[CLIMB] failures: " + fails);
        return fails;
    }

    static ClimbInput At(float clock, bool live = true, bool blocked = false, bool forceUp = false)
    {
        return new ClimbInput { live = live, levelClock = clock, secondsLeft = Level - clock, blocked = blocked, forceUp = forceUp };
    }

    static float Low => AltitudeTuning.LowScale(ClimbTuning.World);

    static void Tuning()
    {
        float bossWarnAt = Level - BossWarningConfig.LeadSeconds;
        Check("Spire is the climb world, its plan is valid and starts at the level's first second (no dive)",
              ClimbTuning.IsClimbWorld("Spire") && !ClimbTuning.IsClimbWorld("Desert") && AltitudeTuning.For("Spire").Valid && AltitudeTuning.For("Spire").diveAt <= 0f);
        Check("two gates, ascending, on the level clock (" + ClimbTuning.Gate1At + ", " + ClimbTuning.Gate2At + ")",
              ClimbTuning.GateAt.Length == ClimbTuning.Bands - 1 && ClimbTuning.Gate1At > ClimbTuning.WarnSeconds && ClimbTuning.Gate2At > ClimbTuning.Gate1At + ClimbTuning.PunchSeconds + 20f);
        Check("the last punch is over (" + (ClimbTuning.Gate2At + ClimbTuning.PunchSeconds) + ") 30 s or more before the boss warning (" + bossWarnAt + ")",
              ClimbTuning.Gate2At + ClimbTuning.PunchSeconds + 30f <= bossWarnAt);
        Check("the roots are about a third of the level, the city a third, the crown the rest",
              Mathf.Abs(ClimbTuning.Gate1At - Level / 3f) < 5f && Mathf.Abs(ClimbTuning.Gate2At - 2f * Level / 3f) < 5f);
        float low = Low;
        Check("the roots' ground scale " + low.ToString("0.00") + " in (1, MaxScale], the city's between, the crown's 1",
              low > 1.05f && low <= AltitudeTuning.MaxScale + 1e-4f && ClimbTuning.ScaleOf(0, low) > ClimbTuning.ScaleOf(1, low) && ClimbTuning.ScaleOf(1, low) > 1.01f && Mathf.Approximately(ClimbTuning.ScaleOf(2, low), 1f));
        // RESOLUTION: Spire's grounds are 896 px wide tiles drawn at DesertTuning.TileZoom of a 1080 px view, 1.18 screen px a texel at cruise.
        // The roots (the level's first third) and the city must not blow that up: at the .72 low zoom of the other worlds' dive (1.47 x) the
        // art read as low resolution on a phone. Texel size on screen = view width x TileZoom x ground scale / tile width.
        const float viewPx = 1080f, tilePx = 896f;
        var spireSpec = BackdropCatalog.For("Spire");
        float cruiseTexel = viewPx * spireSpec.groundZoom / tilePx;   // (Spire's own spec: the tile's drawn share of the view)
        float rootsTexel = cruiseTexel * ClimbTuning.ScaleOf(0, low), cityTexel = cruiseTexel * ClimbTuning.ScaleOf(1, low);
        Check("Spire's roots draw a ground texel at most 15% over cruise's (" + rootsTexel.ToString("0.00") + " px vs " + cruiseTexel.ToString("0.00") + "), the city at most 10%, on Desert's tile share",
              rootsTexel <= cruiseTexel * 1.15f + 1e-4f && cityTexel <= cruiseTexel * 1.10f + 1e-4f && Mathf.Approximately(spireSpec.groundZoom, DesertTuning.TileZoom) &&
              Mathf.Approximately(AltitudeTuning.For("Spire").lowZoom, AltitudeTuning.SpireLowZoom));
        Check("the speed caps rise with the altitude: roots 20, the city 28, the crown free",
              Mathf.Approximately(ClimbTuning.SpeedCapOf(0), AltitudeTuning.LowSpeed) && ClimbTuning.SpeedCapOf(1) > ClimbTuning.SpeedCapOf(0) && ClimbTuning.SpeedCapOf(2) > SpeedRamp.Cap);
        float swapSeconds = ClimbTuning.SwapAt * ClimbTuning.PunchSeconds;
        Check("the swap and its cross-fade both end inside the punch's cloud, the whiteout's peak between",
              swapSeconds + WorldBackdrop.CrossfadeSeconds <= ClimbTuning.PunchSeconds && ClimbTuning.SwapAt < AltitudeClouds.PunchAt && swapSeconds + WorldBackdrop.CrossfadeSeconds > AltitudeClouds.PunchAt * ClimbTuning.PunchSeconds);
        Check("every band has a name and ground set 1..3; Spire's spec has three variant sets",
              ClimbTuning.BandNames.Length == ClimbTuning.Bands && ClimbBands.VariantFor(0, 5) == 1 && ClimbBands.VariantFor(1, 5) == 2 && ClimbBands.VariantFor(2, 5) == 3 &&
              BackdropCatalog.For("Spire").world == "Spire" && BackdropCatalog.For("Spire").variantSets == ClimbTuning.Variants);
        Check("the roster mix: dense rocks in the roots, fighters in the city, clean lanes at the crown",
              ClimbRoster.Of(0).rockShare > ClimbRoster.Of(1).rockShare && ClimbRoster.Of(1).rockShare > ClimbRoster.Of(2).rockShare &&
              ClimbRoster.Of(2).tierShift >= ClimbRoster.Of(1).tierShift && ClimbRoster.Of(2).heliChance > ClimbRoster.Of(0).heliChance);
    }

    static void Machine()
    {
        var c = new ClimbPass();
        c.Begin(Low);
        Check("a visit starts in the roots at the low scale, nothing warned, the threats live",
              c.Band == 0 && c.ShownBand == 0 && !c.Warning && !c.Punching && Mathf.Approximately(c.Scale, Low) && c.Hostile && c.Warnings == 0);
        float warn1 = -1f, punch1 = -1f, settle1 = -1f, warn2 = -1f, punch2 = -1f, settle2 = -1f;
        float hostileOutsideRoots = 0f, hostileWhileWarned = 0f, safeOutsidePunch = 0f, punchWithoutSafe = 0f, swapOutsidePunch = 0f, heldTotal = 0f;
        int swapsSeen = 0, shownJumps = 0, bandBack = 0;
        float lastScale = c.Scale, lastCap = c.SpeedCap, scaleUp = 0f, capDown = 0f;
        float swapProgress1 = -1f, swapProgress2 = -1f;
        bool wasWarning = false, wasPunching = false;
        int lastBand = 0, lastShown = 0;
        for (float t = 0f; t < Level; t += Dt)
        {
            c.Step(Dt, At(t));
            if (c.Warning && !wasWarning) { if (warn1 < 0f) warn1 = t; else warn2 = t; }
            if (c.Punching && !wasPunching) { if (punch1 < 0f) punch1 = t; else punch2 = t; }
            if (!c.Punching && wasPunching) { if (settle1 < 0f) settle1 = t; else settle2 = t; }
            if (c.Swaps != swapsSeen)
            {
                swapsSeen = c.Swaps;
                if (!c.Punching) swapOutsidePunch += 1f;
                if (swapsSeen == 1) swapProgress1 = c.SwapProgress; else swapProgress2 = c.SwapProgress;
            }
            if (c.Hostile && c.Band != 0) hostileOutsideRoots += 1f;
            if (c.Hostile && (c.Warning || c.Punching)) hostileWhileWarned += 1f;
            if (c.Safe && !c.Punching) safeOutsidePunch += 1f;
            if (c.Punching && !c.Safe) punchWithoutSafe += 1f;
            if (c.Safe) heldTotal += Dt;
            if (c.ShownBand != lastShown) { if (c.ShownBand != lastShown + 1) shownJumps++; lastShown = c.ShownBand; }
            if (c.Band < lastBand) bandBack++;
            lastBand = c.Band;
            if (c.Scale > lastScale + 1e-4f) scaleUp += 1f;
            if (c.SpeedCap < lastCap - 1e-4f) capDown += 1f;
            lastScale = c.Scale; lastCap = c.SpeedCap;
            wasWarning = c.Warning; wasPunching = c.Punching;
        }
        Check("gate 1: warning " + warn1.ToString("0.0") + ", punch " + punch1.ToString("0.0") + ", settled " + settle1.ToString("0.0"),
              Near(warn1, ClimbTuning.Gate1At - ClimbTuning.WarnSeconds) && Near(punch1, ClimbTuning.Gate1At) && Near(settle1, ClimbTuning.Gate1At + ClimbTuning.PunchSeconds));
        Check("gate 2: warning " + warn2.ToString("0.0") + ", punch " + punch2.ToString("0.0") + ", settled " + settle2.ToString("0.0"),
              Near(warn2, ClimbTuning.Gate2At - ClimbTuning.WarnSeconds) && Near(punch2, ClimbTuning.Gate2At) && Near(settle2, ClimbTuning.Gate2At + ClimbTuning.PunchSeconds));
        Check("two warnings, two punches, two swaps; the ship ends at the crown with the crown's set shown and the ground at 1",
              c.Warnings == 2 && c.Punches == 2 && c.Swaps == 2 && c.Band == 2 && c.ShownBand == 2 && c.AtCrown && Mathf.Approximately(c.Scale, 1f));
        Check("the backdrop band swaps only INSIDE a punch, at " + swapProgress1.ToString("0.00") + " / " + swapProgress2.ToString("0.00") + " of it",
              swapOutsidePunch == 0f && Mathf.Abs(swapProgress1 - ClimbTuning.SwapAt) < .04f && Mathf.Abs(swapProgress2 - ClimbTuning.SwapAt) < .04f);
        Check("the shown band climbs one band at a time, never back down", shownJumps == 0 && bandBack == 0);
        Check("the ship is safe exactly while it punches (" + heldTotal.ToString("0.00") + " s held in all)",
              safeOutsidePunch == 0f && punchWithoutSafe == 0f && Mathf.Abs(heldTotal - 2f * ClimbTuning.PunchSeconds) < 4f * Dt);
        Check("the cannons' threat is live only in the roots and stands down from the first warning", hostileOutsideRoots == 0f && hostileWhileWarned == 0f);
        Check("no pressure gap: nothing is held but the two punches, " + (punch2 - punch1).ToString("0") + " s apart",
              punch2 - punch1 > 50f && heldTotal < 2f * ClimbTuning.PunchSeconds + 4f * Dt);
        Check("the ground only falls in scale and the speed cap only rises", scaleUp == 0f && capDown == 0f);
        Check("the boss is at " + Level + " on the level clock, flown from the crown", c.AtCrown && ClimbTuning.Gate2At + ClimbTuning.PunchSeconds < Level - BossWarningConfig.LeadSeconds);

        var d = new ClimbPass();
        d.Begin(Low);
        float prev = d.Scale, worst = 0f;
        for (float t = ClimbTuning.Gate1At - 3f; t < ClimbTuning.Gate1At + 5f; t += Dt)
        {
            d.Step(Dt, At(t));
            worst = Mathf.Max(worst, Mathf.Abs(Mathf.Log(d.Scale) - Mathf.Log(prev)));
            prev = d.Scale;
        }
        Check("the ground's height changes smoothly through a punch (largest step " + worst.ToString("0.0000") + ")", worst < .02f);
    }

    static bool Near(float a, float b) { return Mathf.Abs(a - b) <= .06f; }

    static void CatchUp()
    {
        var c = new ClimbPass();
        c.Begin(Low);
        float t = 130f;   // a late arrival: past both gates with the boss still far
        float seen = -1f;
        for (int i = 0; i < 20 * 60; i++)
        {
            c.Step(Dt, At(t));
            t += Dt;
            if (c.AtCrown && seen < 0f) seen = i * Dt;
        }
        Check("arriving past both gates climbs gate by gate: the crown at " + seen.ToString("0.0") + " s, two punches, two swaps",
              seen > 0f && Mathf.Abs(seen - 2f * (ClimbTuning.WarnSeconds + ClimbTuning.PunchSeconds)) < .1f && c.Punches == 2 && c.Swaps == 2 && c.ShownBand == 2);
        var late = new ClimbPass();
        late.Begin(Low);
        for (float u = 60f; u < 80f; u += Dt) late.Step(Dt, new ClimbInput { live = true, levelClock = u, secondsLeft = 10f });
        Check("no gate is started with little time left before the boss", late.Band == 0 && late.Warnings == 0 && !late.Punching);
    }

    static void Forced()
    {
        var c = new ClimbPass();
        c.Begin(Low);
        for (float t = 0f; t < 30f; t += Dt) c.Step(Dt, At(t));
        float t0 = 30f;
        int steps = 0;
        while (!c.AtCrown && steps++ < 600) { c.Step(Dt, At(t0, true, false, true)); t0 += Dt; }
        Check("the boss in the roots: one forced punch to the crown (" + (steps * Dt).ToString("0.00") + " s), one swap",
              c.AtCrown && c.Forced && c.Punches == 1 && c.Swaps == 1 && c.ShownBand == 2 && Mathf.Abs(steps * Dt - ClimbTuning.ForcedPunchSeconds) < .1f);
        var d = new ClimbPass();
        d.Begin(Low);
        float u = ClimbTuning.Gate1At - ClimbTuning.WarnSeconds;
        for (; d.Punches == 0; u += Dt) d.Step(Dt, At(u));
        for (int i = 0; i < 20; i++) { d.Step(Dt, At(u)); u += Dt; }
        for (int i = 0; i < 600 && !d.AtCrown; i++) { d.Step(Dt, At(u, true, false, true)); u += Dt; }
        Check("the boss while climbing to the city: retargeted to the crown, the shown band follows", d.AtCrown && d.ShownBand == 2 && d.Band == 2 && d.Forced && !d.Punching);
        var e = new ClimbPass();
        e.Begin(Low);
        float v = ClimbTuning.Gate1At - ClimbTuning.WarnSeconds;
        for (; !e.Warning; v += Dt) e.Step(Dt, At(v));
        e.Step(Dt, At(v, true, false, true));
        Check("the boss while warned: the punch goes to the crown at once", e.Punching && e.Target == 2 && e.Forced);
    }

    static void Blocked()
    {
        var c = new ClimbPass();
        c.Begin(Low);
        for (float t = 0f; t < 100f; t += Dt) c.Step(Dt, At(t, true, true));
        Check("a blocked world starts no gate", c.Band == 0 && c.Warnings == 0);
        var n = new ClimbPass();
        n.Begin(Low);
        for (float t = 0f; t < 100f; t += Dt) n.Step(Dt, At(t, false));
        Check("a level that is not live starts none either", n.Band == 0 && n.Warnings == 0);
        var p = new ClimbPass();
        p.Begin(Low);
        float u = ClimbTuning.Gate1At - ClimbTuning.WarnSeconds;
        for (; p.Punches == 0; u += Dt) p.Step(Dt, At(u));
        float before = p.PunchTime;
        p.Step(0f, At(u, true, true));
        Check("a frozen world (dt 0) holds the punch where it is", Mathf.Approximately(p.PunchTime, before) && p.Punching);
        for (int i = 0; i < 400 && p.Punching; i++) p.Step(Dt, At(u, true, true));
        Check("a blocked world's punch still completes", !p.Punching && p.Band == 1);
    }

    static void Roster()
    {
        ClimbBands.End();
        ClimbRoster.Mix mix;
        Check("outside a climb the roster mix is not applied", !ClimbRoster.For(7, out mix) && !ClimbRoster.For(6, out mix));
        ClimbBands.Begin();
        bool a = ClimbRoster.For(7, out mix) && Mathf.Approximately(mix.rockShare, ClimbRoster.Of(0).rockShare);
        ClimbBands.Show(1);
        bool b = ClimbRoster.For(7, out mix) && Mathf.Approximately(mix.rockShare, ClimbRoster.Of(1).rockShare);
        ClimbBands.Show(2);
        bool c = ClimbRoster.For(7, out mix) && Mathf.Approximately(mix.rockShare, ClimbRoster.Of(2).rockShare) && !ClimbRoster.For(6, out mix);
        ClimbBands.End();
        Check("while the climb runs, Spire's mix follows the band on screen and no other world's", a && b && c && !ClimbBands.Active && ClimbBands.Band == 0);
        int rocksRoots = 0, rocksCrown = 0;
        Random.InitState(7);
        ClimbBands.Begin();
        for (int i = 0; i < 4000; i++) { var d = enmiesOnBoard.ChooseExtraDef(7, 2); if (d != null && (d.role == EnemyRole.Rock || d.role == EnemyRole.Big)) rocksRoots++; }
        ClimbBands.Show(2);
        for (int i = 0; i < 4000; i++) { var d = enmiesOnBoard.ChooseExtraDef(7, 2); if (d != null && (d.role == EnemyRole.Rock || d.role == EnemyRole.Big)) rocksCrown++; }
        ClimbBands.End();
        Check("the spawner fields more rocks and heavies in the roots than at the crown (" + rocksRoots + " vs " + rocksCrown + ")", rocksRoots > rocksCrown + 400);
    }

    static float clock;
    static readonly List<string> banners = new List<string>();

    static WorldBackdrop Fresh()
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Spire");
        wb.Show("Spire", false);
        wb.Step(0f);
        return wb;
    }

    static void Live()
    {
        banners.Clear();
        clock = 0f;
        AltitudeTuning.Enabled = true;
        AltitudeSpeed.Enabled = true;
        AltitudeChange.PlayOverride = true;
        AltitudeChange.InputOverride = () => new AltitudeInput { live = true, levelClock = clock, secondsLeft = Mathf.Max(0f, Level - clock) };
        AltitudeChange.BannerOverride = s => banners.Add(s);
        var wb = Fresh();
        wb.Step(Dt);
        var set0 = wb.Current;
        Check("the live Spire visit is a climb, begun in the roots on ground set 1, the ground at the low scale",
              AltitudeChange.Climbing && ClimbBands.Active && set0 != null && set0.Variant == 1 && set0.Spec.world == "Spire" && Mathf.Approximately(AltitudeChange.GroundScale, Low));
        Check("the roots are the low pass: threat live, rewards on, no shield, spawns not suspended",
              AltitudeChange.Hostile && AltitudeChange.Rewarding && !AltitudeChange.DiveShield && !AltitudeChange.SuspendsSpawning && AltitudeChange.Phase == AltitudePhase.Low);
        Check("the Spire director is Desert's clone until its own pieces land", set0.Director is SpireDirector);

        for (float t = 0f; t < 10f; t += Dt) { wb.Step(Dt); clock += Dt; }
        Check("the roots hold the speed to " + AltitudeTuning.LowSpeed + " (it is " + moveBackGround.speed.ToString("0.000") + "), the level flown at the natural speed",
              Mathf.Abs(moveBackGround.speed - AltitudeTuning.LowSpeed) < 1e-4f && AltitudeSpeed.Held && AltitudeSpeed.Stored >= .6f - 1e-4f && AltitudeSpeed.LevelNatural == AltitudeSpeed.Stored);
        Check("nothing is staged and no banner is up before the first gate", wb.StagedSet == null && banners.Count == 0);

        clock = ClimbTuning.Gate1At - ClimbTuning.WarnSeconds;
        wb.Step(Dt); clock += Dt;
        Check("the first warning: \"ASCENDING\" once, the threat stands down",
              banners.Count == 1 && banners[0] == AltitudeTuning.AscendBanner && !AltitudeChange.Hostile);
        for (int i = 0; i < 4; i++) { wb.Step(Dt); clock += Dt; }
        Check("... the city's set (ground set 2) is staged ahead, not shown yet (staged " + (wb.StagedSet != null ? wb.StagedSet.Variant.ToString() : "none") + ", warning " + AltitudeChange.ClimbState.Warning + ", staging " + AltitudeChange.ClimbState.Staging + ")", wb.StagedSet != null && wb.StagedSet.ForcedVariant == 2 && wb.Current == set0 && wb.Current.Variant == 1);
        bool shielded = true, suspended = true, swapSeen = false, fadeOk = true, coverAtSwap = false, scaleDown = true, climbedPhase = true, sawPunch = false;
        float lastScale = AltitudeChange.GroundScale;
        float swapProgress = -1f;
        BackdropSet newSet = null;
        for (int i = 0; i < (int)((ClimbTuning.WarnSeconds + ClimbTuning.PunchSeconds + 1f) / Dt); i++)
        {
            wb.Step(Dt); clock += Dt;
            var cp = AltitudeChange.ClimbState;
            if (cp.Punching)
            {
                sawPunch = true;
                shielded &= AltitudeChange.DiveShield;
                suspended &= AltitudeChange.SuspendsSpawning;
                climbedPhase &= AltitudeChange.Phase == AltitudePhase.Climb;
            }
            if (AltitudeChange.GroundScale > lastScale + 1e-4f) scaleDown = false;
            lastScale = AltitudeChange.GroundScale;
            if (!swapSeen && wb.Current != set0)
            {
                swapSeen = true;
                newSet = wb.Current;
                swapProgress = cp.Progress;
                coverAtSwap = cp.Punching && AltitudeChange.Phase == AltitudePhase.Climb && AltitudeChange.Clouds != null && cp.Progress > .2f && cp.Progress < AltitudeClouds.PunchAt;
            }
            if (wb.OutgoingSet != null) fadeOk &= Mathf.Abs(wb.Current.Alpha + wb.OutgoingSet.Alpha - 1f) < .02f;
        }
        Check("the punch: nothing can hit the ship and nothing spawns from its first frame to its last, the pass is in its climb", sawPunch && shielded && suspended && climbedPhase);
        Check("the next band's set takes over INSIDE the punch (at " + swapProgress.ToString("0.00") + " of it), under the cloud banks, on ground set 2 (seen " + swapSeen + ", variant " + (newSet != null ? newSet.Variant : -1) + ", cover " + coverAtSwap + ")",
              swapSeen && newSet != null && newSet.Variant == 2 && newSet.Spec.world == "Spire" && coverAtSwap && Mathf.Abs(swapProgress - ClimbTuning.SwapAt) < .08f);
        Check("the swap is a cross-fade: the alphas always sum to 1, the old set is gone by the punch's end", fadeOk && wb.OutgoingSet == null && wb.Current == newSet && wb.Current.Alpha > .99f);
        Check("the ground rises toward the ship: the scale only falls, ending at the city's", scaleDown && Mathf.Abs(AltitudeChange.GroundScale - ClimbTuning.ScaleOf(1, Low)) < 1e-3f);
        Check("in the city: band 1, the threat down for good, the low pass paid out once, no shield",
              ClimbBands.Band == 1 && !AltitudeChange.Hostile && !AltitudeChange.Rewarding && !AltitudeChange.DiveShield && !AltitudeChange.SuspendsSpawning && AltitudeChange.Tallies == 1);
        for (float t = 0f; t < 6f; t += Dt) { wb.Step(Dt); clock += Dt; }
        Check("the city holds the speed to " + ClimbTuning.SpeedCapOf(1) + " (it is " + moveBackGround.speed.ToString("0.000") + ")", Mathf.Abs(moveBackGround.speed - ClimbTuning.SpeedCapOf(1)) < 1e-3f && AltitudeSpeed.Stored > ClimbTuning.SpeedCapOf(1));

        banners.Clear();
        clock = ClimbTuning.Gate2At - ClimbTuning.WarnSeconds;
        var cityBefore = wb.Current;
        for (int i = 0; i < (int)((ClimbTuning.WarnSeconds + ClimbTuning.PunchSeconds + 1f) / Dt); i++) { wb.Step(Dt); clock += Dt; }
        Check("the second gate: \"ASCENDING\" once more, the crown's set (ground set 3), band 2, the ground at 1",
              banners.Count == 1 && banners[0] == AltitudeTuning.AscendBanner && wb.Current != cityBefore && wb.Current.Variant == 3 && ClimbBands.Band == 2 && Mathf.Approximately(AltitudeChange.GroundScale, 1f));
        for (float t = 0f; t < 3f; t += Dt) { wb.Step(Dt); clock += Dt; }
        Check("at the crown the speed hold is let go: the ordinary ramp runs on (" + moveBackGround.speed.ToString("0.000") + ")", !AltitudeSpeed.Held && moveBackGround.speed > ClimbTuning.SpeedCapOf(1) + .1f);
        ClimbRoster.Mix mix;
        Check("the crown's roster mix is on", ClimbRoster.For(7, out mix) && Mathf.Approximately(mix.rockShare, ClimbRoster.Of(2).rockShare));

        AltitudeChange.Reset();
        Check("a visit leaves nothing behind: no climb, band 0, the speed hold gone, shield and spawn hold down",
              !ClimbBands.Active && ClimbBands.Band == 0 && !AltitudeSpeed.Held && !AltitudeChange.DiveShield && !AltitudeChange.SuspendsSpawning && !AltitudeChange.Climbing);
    }
}
