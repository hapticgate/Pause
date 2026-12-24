using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// ENEMY HEALTH BARS, THE HP CURVE AND THE PAUSE ATTACK RULES (EnemyHp, PauseAttackTuning, EnemyHpBar, DamageNumbers; docs/enemy-hp-bars.md).
//   flags       enemy_hp_bars / enemy_hp_curve exist, OFF by default; OFF = the old hearts (no bar, no new pause rules)
//   curve       HP per world and loop (ordinary / elite / boss), armour above the base hearts, the doc's worked example
//   bars        a bar only once an ordinary enemy is damaged, always on elites and the boss, two renderers each from one shared pool, world-cue
//               coloured (no pink outside Space), exact damage with its remainder carried, laid out on every aspect ratio, no allocation per frame
//   pause rules a blink ALWAYS erases an ordinary enemy (even at a high loop), costs an elite 30 % of its max HP and a boss 8 %, and the pilot is
//               invulnerable for 0.25 s of unscaled running time afterwards (a frozen world does not spend it)
public static class EnemyHpBarsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ENEMYHP] PASS  " : "[ENEMYHP] FAIL  ") + what);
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
            FlagsAndDefaults();
            CurveMath();
            FlagsOffIsTheOldHearts();
            BarAppearsOnlyOnceDamaged();
            ExactDamageKeepsItsRemainder();
            CurveSpawnsAndPauseOneShotsAtHighLoops();
            BarColoursFollowTheWorld();
            EliteBarAndPauseChunk();
            EliteCurveHp();
            BossBarAndPauseChunk();
            BarsFitEveryAspect();
            PauseSafeWindow();
            NoAllocationPerFrame();
            DamageNumbersOnlyWhereTheyBelong();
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
            Time.timeScale = 1f;
        }
        Debug.Log("[ENEMYHP] failures: " + fails);
        return fails;
    }

    // ---- fixtures ----

    static void Flags(bool bars, bool curve)
    {
        FeatureFlags.ClearForTests();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);   // (overrides only apply in developer mode)
        FeatureFlags.Apply();
        FeatureFlags.Set(FeatureFlags.EnemyHpBars, bars);
        FeatureFlags.Set(FeatureFlags.EnemyHpCurve, curve);
    }

    static Camera cam;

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
        cam = camGo.GetComponent<Camera>();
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
        EnemyHp.StageOverride = -1; EnemyHp.ProgressOverride = -1f; EnemyHp.PowerOverride = -1f;
    }

    static GameObject Enemy(Vector3 at)
    {
        var def = EnemyRoster.One(0, EnemyRole.Alien);
        var go = EnemyFactory.Create(def, at, Quaternion.identity, 1f, true);
        ClearTarget.Ensure(go);
        return go;
    }

    // ---- cases ----

    static void FlagsAndDefaults()
    {
        FeatureFlags.ClearForTests();
        Check("enemy_hp_bars and enemy_hp_curve are registered PULL flags in the 1.5.0 group, ON by default (the 3-drone start)",
              FeatureFlags.EnemyHpBars == FeatureFlags.Find("enemy_hp_bars") && FeatureFlags.EnemyHpCurve == FeatureFlags.Find("enemy_hp_curve") &&
              FeatureFlags.EnemyHpBars.Default && FeatureFlags.EnemyHpCurve.Default && !FeatureFlags.EnemyHpBars.Pushed && !FeatureFlags.EnemyHpCurve.Pushed &&
              FeatureFlags.EnemyHpBars.Group == FeatureFlags.Group150 && EnemyHp.Bars && EnemyHp.Curve && PauseAttackTuning.Active);
        Flags(false, true);
        Check("the curve needs the bars: curve alone is off", !EnemyHp.Bars && !EnemyHp.Curve);
        Flags(true, false);
        Check("bars alone: bars on, curve off", EnemyHp.Bars && !EnemyHp.Curve && PauseAttackTuning.Active);
        Flags(true, true);
        Check("both: the curve is on", EnemyHp.Curve);
        Check("the pause numbers are one tunable place: elite 30 %, boss 8 %, safe 0.25 s",
              Mathf.Approximately(PauseAttackTuning.EliteShare, .30f) && Mathf.Approximately(PauseAttackTuning.BossShare, .08f) && Mathf.Approximately(PauseAttackTuning.SafeSeconds, .25f));
        Check("boss i-frames stay 0", BossConfig.HitInvulnerableSeconds == 0f);
    }

    static void CurveMath()
    {
        Check("ordinary spawn HP: world 0, no power = 200", Mathf.Abs(EnemyHp.OrdinaryHp(2, 0, 0, 0) - 200f) < .01f);
        float ex = 200f * Mathf.Sqrt(1.10f) * 1.3f;
        Check("world 0 half-way at q 0.3 = " + ex.ToString("0.0") + " (" + EnemyHp.OrdinaryHp(2, 0, .5f, .3f) + ")", Mathf.Abs(EnemyHp.OrdinaryHp(2, 0, .5f, .3f) - ex) < .5f);
        Check("veterans 300 and armoured 400 at the start", Mathf.Abs(EnemyHp.OrdinaryHp(3, 0, 0, 0) - 300f) < .01f && Mathf.Abs(EnemyHp.OrdinaryHp(4, 0, 0, 0) - 400f) < .01f);
        float prev = 0f; bool rising = true;
        for (int w = 0; w <= 28; w++) { float hp = EnemyHp.OrdinaryHp(2, w, 0, 0); rising &= hp > prev; prev = hp; }
        Check("ordinary HP rises every world, across loops (w 0..28)", rising);
        float prod = 1f; for (int i = 0; i < WorldManager.LiveWorldCount; i++) prod *= EnemyHp.WorldStep[i];   // (one loop: the live worlds' rows)
        Check("table-driven: each world grows by its WorldStep row, the table repeats every loop (w 7 = " + EnemyHp.OrdinaryHp(2, 7, 0, 0) + ")",
              Mathf.Abs(EnemyHp.OrdinaryHp(2, 7, 0, 0) - 200f * prod) < .1f && Mathf.Abs(EnemyHp.OrdinaryHp(2, 1, 0, 0) - 220f) < .01f && Mathf.Abs(EnemyHp.OrdinaryHp(2, 14, 0, 0) - 200f * prod * prod) < 1f);
        Check("the middle worlds grow steeper than the first", EnemyHp.WorldStep[4] > EnemyHp.WorldStep[0]);
        Check("power adds up to +100 % (q 1): the squad is armed from the first second", Mathf.Abs(EnemyHp.OrdinaryHp(2, 0, 0, 1) - 400f) < .01f);
        Check("elite: 5 hearts = 500 at the start, +6 % a world and +20 % power, capped at +50 %",
              Mathf.Abs(EnemyHp.EliteHp(5, 0, 0) - 500f) < .01f && Mathf.Abs(EnemyHp.EliteHp(5, 2, 0) - 560f) < .01f && Mathf.Abs(EnemyHp.EliteHp(5, 0, 1) - 600f) < .01f &&
              Mathf.Abs(EnemyHp.EliteHp(5, 50, 1) - 750f) < .01f);
        Check("boss: 13 hearts = 1,300; +25 % at full power; +100 per world", Mathf.Abs(EnemyHp.BossHp(13, 0) - 1300f) < .01f && Mathf.Abs(EnemyHp.BossHp(13, 1) - 1625f) < .01f &&
              Mathf.Abs(EnemyHp.BossHp(14, 0) - 1400f) < .01f);
        var shell = EnemyHp.ShellFor(2, 500f);
        Check("armour above the base: 500 HP on 2 base hearts = blue 200 + crystal 100 (" + shell.blueQ * 25 + " / " + shell.crystalQ * 25 + ")",
              shell.blueQ * 25 == 200 && shell.crystalQ * 25 == 100 && shell.Tier == 2);
        Check("no armour at or under the base", !EnemyHp.ShellFor(2, 200f).Any && !EnemyHp.ShellFor(2, 150f).Any);
    }

    static void FlagsOffIsTheOldHearts()
    {
        Fresh();
        Flags(false, false);
        var go = Enemy(new Vector3(0f, 1f, 0f));
        var h = go.GetComponent<EnemyHearts>();
        Check("flags off: hearts, no bar, quarter rounding as master", h != null && !h.BarMode && h.Bar == null && h.Hearts == 2 && go.GetComponent<EnemyHpBar>() == null);
        h.Strike(go.transform.position + Vector3.down, .15f);
        Check("... a 15 HP tick still costs a whole quarter (rounded up)", h.QuartersLeft == 7);
        PlayerInvuln.Reset();
        PlayerInvuln.BeginPauseSafe();
        Check("... and the pause jump gives no safe window", !PlayerInvuln.PauseSafeActive && !PlayerInvuln.Active);
        Check("... the numbers do not show", !DamageNumbers.EliteOrBossKill(100f, Vector3.zero));
        Object.DestroyImmediate(go);
    }

    static void BarAppearsOnlyOnceDamaged()
    {
        Fresh();
        Flags(true, false);
        var go = Enemy(new Vector3(0f, 1f, 0f));
        var h = go.GetComponent<EnemyHearts>();
        Check("bars on: the enemy has a bar mode, 200 HP (2 hearts x 100), a bar component, no orbiting hearts",
              h.BarMode && h.Bar != null && Mathf.Abs(h.MaxHp - 200f) < .01f && h.View == null && go.GetComponent<EnemyHeartsView>() == null);
        h.Bar.Refresh();
        Check("an undamaged ordinary enemy shows no bar", !h.Bar.Showing && EnemyHpBar.Live == 0);
        h.Strike(go.transform.position + Vector3.down, .5f);
        Check("... once damaged it shows one, drawn by the hit itself (" + EnemyHpBar.Live + ")", h.Bar.Showing && EnemyHpBar.Live == 1);
        Check("... a thin bar sized to the hull, in the world cue colour", h.Bar.LastWidth >= EnemyHpBar.OrdinaryMinWidth - .001f && h.Bar.LastWidth <= EnemyHpBar.OrdinaryMaxWidth + .001f &&
              h.Bar.LastFill == WorldCue.Body(WorldManager.CurrentIndex));
        var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
        int barRenderers = 0;
        foreach (var r in renderers) if (r.transform.parent != null && (r.name == "~hpBar" || r.name == "Fill")) barRenderers++;
        Check("... exactly two sprite renderers (back + fill) on one shared sprite", barRenderers == 2);
        h.Strike(go.transform.position + Vector3.down, 5f);
        Check("... it goes back to the pool when the enemy dies", h.Hearts <= 0 && EnemyHpBar.Live == 0);
        Object.DestroyImmediate(go);
    }

    static void ExactDamageKeepsItsRemainder()
    {
        Fresh();
        Flags(true, false);
        var go = Enemy(new Vector3(0f, 1f, 0f));
        var h = go.GetComponent<EnemyHearts>();
        var from = go.transform.position + Vector3.down;
        h.Strike(from, .15f);
        bool first = Mathf.Abs(h.HpLeft - 185f) < .01f && h.QuartersLeft == 8;
        h.Strike(from, .15f);
        bool second = Mathf.Abs(h.HpLeft - 170f) < .01f && h.QuartersLeft == 7;
        Check("a 15 HP tick is a tick: 185 then 170 HP (not rounded up to 25 each)", first && second);
        for (int i = 0; i < 20; i++) h.Strike(from, .1f);
        Check("many small ticks add up exactly and end it (" + h.HpLeft + ")", h.Hearts <= 0 || h.HpLeft <= 0f);
        Object.DestroyImmediate(go);
    }

    static void CurveSpawnsAndPauseOneShotsAtHighLoops()
    {
        Fresh();
        Flags(true, true);
        // loop 5, world 3 of 7 (w = 38), half-way, a maxed squad
        EnemyHp.StageOverride = 38; EnemyHp.ProgressOverride = .5f; EnemyHp.PowerOverride = 1f;
        float want = EnemyHp.OrdinaryHp(2, 38, .5f, 1f);
        var at = new Vector3(.4f, 1f, 0f);
        var go = Enemy(at);
        var h = go.GetComponent<EnemyHearts>();
        Check("curve: a loop-5 enemy spawns with " + want.ToString("0") + " HP (" + h.MaxHp.ToString("0") + "), not the old 2 hearts", Mathf.Abs(h.MaxHp - want) <= 13f && h.MaxHp > 10000f);
        Check("... its two base hearts are red, the rest is armour (crystal tier)", h.Hearts == 2 && h.Shell.Tier == 2 && h.HasCrystal);
        long before = RunScore.Total;
        int kills = TeleportFx.Strike(at + new Vector3(.1f, 0f, 0f));
        Check("the pause attack still ALWAYS one-shots it (kills " + kills + ")", kills == 1 && go == null);
        Check("... paid once", RunScore.Total > before);
        Check("its damage rule: at least the enemy's max HP", PauseAttackTuning.OrdinaryDamage(want) >= want);
        EnemyHp.StageOverride = 0; EnemyHp.ProgressOverride = 0f; EnemyHp.PowerOverride = 0f;
        var low = Enemy(at);
        Check("... and at world 0 (200 HP)", Mathf.Abs(low.GetComponent<EnemyHearts>().MaxHp - 200f) < .01f && TeleportFx.Strike(at) == 1 && low == null);
        EnemyHp.StageOverride = 60;
        var late = Enemy(at);
        late.GetComponent<EnemyHearts>().Strike(at + Vector3.down, 1f);
        Check("... and at world 60 after being shot", TeleportFx.Strike(at) == 1 && late == null);
    }

    static void BarColoursFollowTheWorld()
    {
        bool pinkFree = true, spacePink = WorldCue.IsPink(WorldCue.Body(0));
        for (int w = 1; w < WorldCue.Worlds; w++) pinkFree &= !WorldCue.IsPink(WorldCue.Body(w));
        pinkFree &= !WorldCue.IsPink(EnemyHpBar.Blue) && !WorldCue.IsPink(EnemyHpBar.Crystal);
        Check("bar colours: the cue colour of each world, no pink outside Space (Space's own cue is the pink one)", pinkFree && spacePink);
    }

    static EliteShip Elite(string key)
    {
        var e = EliteShip.CreateInPlay(EliteCatalog.Find(key), new Vector2(0f, 1f));
        e.AttackCooldown = 999f;
        return e;
    }

    static void EliteBarAndPauseChunk()
    {
        Fresh();
        Flags(true, false);
        var e = Elite("space_elite_eventide_bastion");
        float max = e.Def.MaxHearts * 100f;
        Check("elite: HP = 100 x MaxHearts (" + e.MaxHp + " vs " + max + "), bar mode", e.BarMode && Mathf.Abs(e.MaxHp - max) < .01f && e.Bar != null);
        Check("an elite always shows its bar, even undamaged", e.Bar.Showing && e.Bar.Kind == HpBarKind.Elite);
        EliteShip.TeleportStrike(e.gameObject, e.Position);
        float expect = max * (1f - PauseAttackTuning.EliteShare);
        Check("the pause attack takes 30 % of its max HP per hit (" + e.HpLeft + " vs " + expect + ")", Mathf.Abs(e.HpLeft - expect) <= 1f && e.LastHitCause == EliteDamage.Teleport);
        EliteShip.TeleportStrike(e.gameObject, e.Position);
        Check("... a second blink inside its guard costs nothing", Mathf.Abs(e.HpLeft - expect) <= 1f);
        Check("the chunk is a share of its own max (" + PauseAttackTuning.EliteHpDamage(1000f) + " of 1000)", Mathf.Abs(PauseAttackTuning.EliteHpDamage(1000f) - 300f) < .01f);
        int shown = DamageNumbers.Shown;
        e.TakeHeartDamage(EliteDamage.PlayerWeapon, e.Position, 999f);
        Check("an elite kill shows a damage number", DamageNumbers.Shown == shown + 1 && e.State == EliteState.Dead);
    }

    static void EliteCurveHp()
    {
        Fresh();
        Flags(true, true);
        EnemyHp.StageOverride = 3; EnemyHp.PowerOverride = .5f;
        var e = Elite("space_elite_eventide_bastion");
        float want = EnemyHp.EliteHp(e.Def.MaxHearts, 3, .5f);
        Check("elite curve: " + want.ToString("0") + " HP (" + e.MaxHp.ToString("0") + "), the authored hearts stay red for its phases", Mathf.Abs(e.MaxHp - want) <= 13f && e.Hearts == e.Def.MaxHearts);
        EliteShip.TeleportStrike(e.gameObject, e.Position);
        Check("30 % of the grown max (" + e.HpLeft.ToString("0") + ")", Mathf.Abs(e.HpLeft - e.MaxHp * .7f) <= 1f);
    }

    static BossEncounter StartBoss(int world = 0)
    {
        Fresh();
        BossEncounter.Begin(world, null);
        var b = BossEncounter.Instance;
        b.Step(.1f, 1f);
        for (int i = 0; i < 400 && b.State == BossEncounter.Phase.Intro; i++) b.Step(.1f, 1f);
        return b;
    }

    static void BossBarAndPauseChunk()
    {
        Flags(true, false);
        var b = StartBoss();
        Check("(setup: the boss is fighting)", b.State == BossEncounter.Phase.Fight);
        float max = b.MaxHp;
        Check("boss HP = 100 per heart (" + max + " >= " + b.MaxHearts * 100f + ")", max >= b.MaxHearts * 100f - .01f && b.BarAlive);
        bool landed = b.PauseHit(Vector3.zero);
        float expect = max * (1f - PauseAttackTuning.BossShare);
        Check("the pause attack takes 8 % of its max HP (" + b.HpLeft + " vs " + expect + ")", landed && Mathf.Abs(b.HpLeft - expect) <= 26f);   // (a boss's red bar is read in quarters of 25 HP)
        b.PauseHit(Vector3.zero);
        Check("... and again at once: no boss i-frames (16 %: " + b.HpLeft + ")", Mathf.Abs(b.HpLeft - max * (1f - 2f * PauseAttackTuning.BossShare)) <= 26f && b.HpLeft < max * (1f - PauseAttackTuning.BossShare) - 20f && BossConfig.HitInvulnerableSeconds == 0f);
        Flags(false, false);
        var b2 = StartBoss();
        Check("flags off: the blink leaves the boss alone", !b2.PauseHit(Vector3.zero));
    }

    static void BarsFitEveryAspect()
    {
        Flags(true, false);
        var b = StartBoss();
        var host = new GameObject("BossHost");
        var bar = BossSectionBar.Attach(host, b, 0, "Space");
        bool ok = true; string why = "";
        foreach (string id in new[] { "flip7-1080x2520", "flip7-cover-948x1048", "and-1080x1920", "and-480x854", "tab-1600x2560", "fold-1812x2176", "ipad-9", "iphone-se" })
        {
            var d = FitDevice.Find(id);
            using (var screen = ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
            {
                cam.aspect = d.Aspect;
                cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, d.w, d.h);
                PlayField.Reset();
                bar.Refresh();
                Rect view = ShipTargets.View();
                float w = bar.LastWidth; var c = bar.LastCentre;
                bool fit = bar.Showing && w > 0f && w <= Mathf.Min(view.width, BossSectionBar.MaxWidth) + .001f && c.x - w * .5f >= view.xMin - .001f && c.x + w * .5f <= view.xMax + .001f &&
                           c.y <= view.yMax && c.y >= view.yMin;
                if (!fit) { ok = false; why += " " + id; }
            }
        }
        Check("the boss bar fits inside the view on every aspect ratio" + why, ok);
        Check("... and at most " + EnemyHpBar.MaxBars + " bars are ever drawn", EnemyHpBar.MaxBars == 24);
        Object.DestroyImmediate(host);
    }

    static void PauseSafeWindow()
    {
        Flags(true, false);
        PlayerInvuln.Reset();
        PlayerInvuln.BeginPauseSafe();
        Check("a pause jump makes the pilot invulnerable for 0.25 s", PlayerInvuln.PauseSafeActive && Mathf.Abs(PlayerInvuln.PauseSafeRemaining - .25f) < 1e-4f && PlayerInvuln.Active);
        PlayerInvuln.Tick(5f);   // the world's scaled clock does not run it (a frozen world, a slow-mo resume)
        Check("... the scaled world clock does not spend it", PlayerInvuln.PauseSafeActive);
        PlayerInvuln.TickUnscaled(.2f);
        Check("... 0.2 s of real running time later it is still on", PlayerInvuln.PauseSafeActive);
        PlayerInvuln.TickUnscaled(.06f);
        Check("... and over after 0.25 s", !PlayerInvuln.PauseSafeActive && !PlayerInvuln.Active);
        float lo = 1f, hi = 0f;
        for (float t = 0f; t < .25f; t += .005f) { float a = PlayerInvuln.PauseSafeAlpha(t); lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a); }
        Check("a faint flicker: the hull dips to " + lo + " and back to " + hi + ", never near invisible", lo < 1f && lo >= .5f && hi == 1f && PlayerInvuln.PauseSafeAlpha(.25f) == 1f);
        Fresh();
        Flags(true, false);
        PlayerInvuln.Reset();
        TeleportFx.Play(new Vector3(-2f, -3f, 0f), new Vector3(2f, -3f, 0f));
        Check("a real jump (TeleportFx.Play) starts the window", PlayerInvuln.PauseSafeActive);
        PlayerInvuln.Reset();
        TeleportFx.Play(new Vector3(0f, -3f, 0f), new Vector3(.1f, -3f, 0f));
        Check("... a nudge under the minimum jump does not", !PlayerInvuln.PauseSafeActive);
        Flags(false, false);
        PlayerInvuln.Reset();
        TeleportFx.Play(new Vector3(-2f, -3f, 0f), new Vector3(2f, -3f, 0f));
        Check("flags off: no window", !PlayerInvuln.PauseSafeActive);
    }

    static void NoAllocationPerFrame()
    {
        Fresh();
        Flags(true, false);
        var go = Enemy(new Vector3(0f, 1f, 0f));
        var h = go.GetComponent<EnemyHearts>();
        h.Strike(go.transform.position + Vector3.down, .3f);
        h.Strike(go.transform.position + Vector3.down, .1f);   // (the drawing is built once)
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++) h.Bar.Refresh();
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        Check("redrawing a showing bar allocates nothing (" + used + " bytes over 300 redraws)", used == 0);
        Object.DestroyImmediate(go);
    }

    static void DamageNumbersOnlyWhereTheyBelong()
    {
        Fresh();
        Flags(true, false);
        DamageNumbers.Shown = 0;
        bool was = DamageNumbers.Enabled;
        DamageNumbers.Enabled = true;
        var go = Enemy(new Vector3(0f, 1f, 0f));
        go.GetComponent<EnemyHearts>().Strike(go.transform.position + Vector3.down, .25f);
        Check("an ordinary chip hit shows no number", DamageNumbers.Shown == 0);
        Check("crits, evolution hits and elite / boss kills do", DamageNumbers.Crit(250f, Vector3.zero) && DamageNumbers.Evolution(120f, Vector3.zero) && DamageNumbers.EliteOrBossKill(600f, Vector3.zero) && DamageNumbers.Shown == 3);
        DamageNumbers.Enabled = false;
        Check("the settings switch hides them all", !DamageNumbers.Crit(250f, Vector3.zero) && !DamageNumbers.EliteOrBossKill(600f, Vector3.zero) && DamageNumbers.Shown == 3);
        DamageNumbers.Enabled = was;
        Object.DestroyImmediate(go);
    }
}
