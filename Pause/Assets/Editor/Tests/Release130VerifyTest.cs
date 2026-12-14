using System.Text.RegularExpressions;
using UnityEditor.SceneManagement;
using UnityEngine;

// 1.3.0 VERIFICATION: one reproduction per bug found checking the release (the feature flags, the developer tools and
// the 1.3.0 economy), each failing before its fix.
//
//   1  WATCH AD limit: a clock set back blocked the ad until the clock caught up with the stored stamps (days), not
//      one window (ShopAdLimit)
//   2  cloud merge: a save rewritten by a build before 1.3.0 (no limit-break / planet-skip fields) made the merge
//      charge the limit-break steps again and pay the first-skip reward again, on every such rewrite (ProgressMerge)
//   3  WIPE DUST & COLLECTION left the limit-break steps, the planet-skip marks and the dust offer's pacing behind
//      (DeveloperDustTools)
//   4  a season reset neither took back nor refunded limit-break steps (Season2Migration.SpentOf / ResetToStock)
//   5  START GRAVITY PULL NOW on a pass already over: the restarted pass was stepped with the old level clock and went
//      straight back to Done (DevActions / DescentDev / AltitudeChange.Step)
//   6  PULL BACK: a pull fired the ultimate into a frozen clock (a first-time hint's self-pause, finger down)
//      (ShipPowerController)
//   7  the ULTIMATE Options row with the pull-back flag off: a tap still rewrote the saved mode (UltimateOptions)
public static class Release130VerifyTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[V130] PASS  " : "[V130] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        string adWas = PlayerPrefs.HasKey(ShopAdLimit.Key) ? PlayerPrefs.GetString(ShopAdLimit.Key) : null;
        System.IDisposable screen = null;
        try
        {
            AdClockSetBack();
            OldBuildRewrite();
            Wipe();
            SeasonReset();
            PullOnAFinishedPass();
            screen = ScreenInfo.Override(1080, 2340, new Rect(0, 0, 1080, 2340), null, 420f);
            PullIntoAFrozenClock();
            screen.Dispose(); screen = null;
            UltimateRowWithTheFlagOff();
        }
        finally
        {
            if (screen != null) screen.Dispose();
            ShopAdLimit.ResetForTests();
            if (adWas != null) PlayerPrefs.SetString(ShopAdLimit.Key, adWas);
            DeveloperUnlocks.SetEnabled(false);
            FeatureFlags.ClearForTests();
            FeatureFlags.Apply();
            DevActions.Disarm();
            DevActions.ClockOverride = null;
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
            AttackPool.StopAll();
            BossEncounter.ResetRun();
            Time.timeScale = 1f;
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            score.pauseCounter = 0;
        }
        Debug.Log("[V130] failures: " + fails);
        return fails;
    }

    // ---- 1. WATCH AD: a clock set back ---------------------------------------------------------------------------

    static void AdClockSetBack()
    {
        var real = new System.DateTime(2026, 12, 5, 12, 0, 0, System.DateTimeKind.Utc);
        var clock = real.AddDays(2);   // the device clock runs two days fast
        ShopAdLimit.ResetForTests();
        ShopAdLimit.Now = () => clock;
        ShopAdLimit.Record();
        clock = clock.AddMinutes(10);
        ShopAdLimit.Record();
        clock = real.AddMinutes(30);   // ... and is corrected
        Check("ad limit: both views used, the clock is set back: still used, the wait is one window at most (" + ShopAdLimit.NextInLabel() + ")",
              !ShopAdLimit.Available && ShopAdLimit.NextIn <= System.TimeSpan.FromHours(ShopAdLimit.WindowHours));
        clock = clock.AddHours(ShopAdLimit.WindowHours).AddSeconds(1);
        Check("... and one window of real time later the ad is free again (left " + ShopAdLimit.Left + ")", ShopAdLimit.Available && ShopAdLimit.Left == ShopAdLimit.MaxPerWindow);
        ShopAdLimit.ResetForTests();
    }

    // ---- 2. a save rewritten by a build before 1.3.0 ---------------------------------------------------------------

    // The blob as a 1.2.x build writes it: it parses the 1.3.0 blob, drops the fields it does not know, writes the rest.
    static string AsOldBuild(ProgressSnapshot s)
    {
        string json = s.ToJson();
        foreach (string field in new[] { "limitHearts", "limitDrones" })
            json = Regex.Replace(json, "\"" + field + "\":\\[[^\\]]*\\],?", "");
        foreach (string field in new[] { "skippedWorlds", "reachedWorlds", "skipRewarded", "planetSkips", "ultimateMode" })
            json = Regex.Replace(json, "\"" + field + "\":[^,}]*,?", "");
        return json.Replace(",}", "}");
    }

    static ProgressSnapshot Parse(string json)
    {
        ProgressSnapshot s;
        return ProgressSnapshot.TryParse(json, out s) == ProgressSnapshot.ParseResult.Ok ? s : null;
    }

    static void OldBuildRewrite()
    {
        int ship = ShipId.Starter;
        float step = ShipLimitBreak.CostOf(ship, 1, 0);
        // Phone A (1.3.0): bought one heart step (its 15,000 is already net of it) and was paid the first skip.
        var a = new ProgressSnapshot { savedAtUtc = 100, currency = 15000f, limitHearts = new[] { ship * ProgressSnapshot.SkinCode + 1 },
                                       skipRewarded = true, planetSkips = 1 };
        // Tablet B (1.2.x): merged A's save, earned 500, wrote the blob back without the fields it does not know.
        var bNew = new ProgressSnapshot { savedAtUtc = 200, currency = 15500f };
        var b = Parse(AsOldBuild(bNew));
        Check("an old build's blob parses, and is known to lack the limit-break and planet-skip fields",
              b != null && b.limitBreakUnknown && b.planetSkipUnknown && b.limitHearts.Length == 0 && !b.skipRewarded);
        var full = Parse(bNew.ToJson());
        Check("a 1.3.0 blob has them (even when empty)", full != null && !full.limitBreakUnknown && !full.planetSkipUnknown);
        if (b == null || full == null) return;

        var m = ProgressMerge.Merge(a, b);
        Check("merge with the old build's newer blob: the step is kept ...", m.limitHearts.Length == 1 && m.limitHearts[0] == ship * ProgressSnapshot.SkinCode + 1);
        Check("... and is NOT charged a second time, nor the first-skip reward paid again (15,500 -> " + m.currency + "; the step costs " + step + ")",
              Mathf.Approximately(m.currency, 15500f) && m.skipRewarded);
        // Two 1.3.0 devices: the rule is unchanged (the newer balance pays for the step only the other side bought, and is
        // topped up with the reward only the other side was paid).
        var m2 = ProgressMerge.Merge(a, full);
        Check("two 1.3.0 saves merge as before (15,500 - " + step + " + " + PlanetSkip.FirstSkipDust + " = " + m2.currency + ")",
              Mathf.Approximately(m2.currency, 15500f - step + PlanetSkip.FirstSkipDust));
    }

    // ---- 3. WIPE DUST & COLLECTION ---------------------------------------------------------------------------------

    static void Wipe()
    {
        DeveloperUnlocks.SetEnabled(false);
        int ship = ShipId.Starter;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 5000f);
        ShipLimitBreak.SetStored(ship, 2, 1);
        ShipLimitBreak.SetStored(PremiumShips.Paragon, 1, 0);
        PlayerPrefs.SetInt(PlanetSkip.SkippedKey, 1 << 1);
        PlayerPrefs.SetInt(PlanetSkip.CountKey, 3);
        PlayerPrefs.SetInt(PlanetSkip.RewardKey, 1);
        PlayerPrefs.SetString(DustOffer.LastShownKey, System.DateTime.UtcNow.Ticks.ToString());
        PlayerPrefs.SetInt(DustOffer.DeclinesKey, 3);

        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode shows the starter at its final upgrade, limit broken (hearts +" + ShipLimitBreak.Hearts(ship) + ")",
              ShipLimitBreak.AtFinalUpgrade(ship) && ShipLimitBreak.IsBroken(ship));
        Check("the wipe runs", DeveloperDustTools.Wipe());
        Check("after the wipe no ship is limit broken, in developer mode either",
              !ShipLimitBreak.IsBroken(ship) && ShipLimitBreak.StoredHearts(ship) == 0 && ShipLimitBreak.StoredDrones(ship) == 0 &&
              ShipLimitBreak.StoredHearts(PremiumShips.Paragon) == 0);
        DeveloperUnlocks.SetEnabled(false);
        var snap = ProgressSnapshot.Capture(0);
        Check("... and none is in the save the cloud gets", snap.limitHearts.Length == 0 && snap.limitDrones.Length == 0);
        Check("the planet-skip marks are gone (no world locked, the count, the first-skip reward)",
              PlanetSkip.SkippedMask == 0 && PlanetSkip.Count == 0 && !PlanetSkip.Rewarded && !PlanetSkip.IsSkipped(1));
        Check("the dust offer's pacing is gone (it may show at once to the fresh player)",
              !PlayerPrefs.HasKey(DustOffer.LastShownKey) && !PlayerPrefs.HasKey(DustOffer.DeclinesKey));
        PlayerPrefs.DeleteKey(StarDustLedger.CurrencyKey);
    }

    // ---- 4. a season reset and limit break -------------------------------------------------------------------------

    static void SeasonReset()
    {
        int ship = ShipId.Starter;
        long cost = (long)System.Math.Round(ShipLimitBreak.CostOf(ship, 2, 1));
        var s = new ProgressSnapshot
        {
            savedAtUtc = 1, currency = 100f,
            limitHearts = new[] { ship * ProgressSnapshot.SkinCode + 2 }, limitDrones = new[] { ship * ProgressSnapshot.SkinCode + 1 },
        };
        var spent = Season2Migration.SpentOf(s);
        Check("the spend counts the limit-break steps (" + spent.limitBreak + " of " + spent.Total + "; their ladder cost " + cost + ")",
              cost > 0 && spent.limitBreak == cost && spent.Total == cost);
        var b = SeasonRefund.For(s);
        Check("... so the next reset refunds them (earned dust: " + b.earnedRefund + " = " + SeasonConfig.EarnedRefundPercent + "%)",
              b.spent == cost && b.earnedRefund == cost * SeasonConfig.EarnedRefundPercent / 100);
        Season2Migration.ResetToStock(s);
        Check("... and takes them back with the colours (none left dormant to return for free)", s.limitHearts.Length == 0 && s.limitDrones.Length == 0);
        Check("a save with no steps spends nothing on them (Season 2's own refund is unchanged)",
              Season2Migration.SpentOf(Season2Migration.FakeOldSave()).limitBreak == 0);
    }

    // ---- 5. START GRAVITY PULL NOW on a pass already over ----------------------------------------------------------

    static float clock;

    static WorldBackdrop Ground(string world)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void PullOnAFinishedPass()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);   // (raw, as the sandbox: no snapshot / restore)
        FeatureFlags.Apply();
        AltitudeTuning.Enabled = true;
        AltitudeSpeed.Enabled = false;
        AltitudeChange.InputOverride = () => new AltitudeInput { live = true, levelClock = clock, secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock) };
        AltitudeChange.BannerOverride = s => { };
        DevActions.ClockOverride = c => clock = c;
        try
        {
            var plan = AltitudeTuning.For("Frost");
            var wb = Ground("Frost");
            clock = plan.climbAt + 2.7f;   // the pass is over, the boss warning not up yet
            for (int i = 0; i < 5; i++) { wb.Step(Dt); clock += Dt; }
            Check("Frost at " + clock.ToString("F1") + " s on the level clock: the pass is over (" + AltitudeChange.Pass.Phase + ")", AltitudeChange.Pass.Phase == AltitudePhase.Done);
            DevActions.ResetCounters();
            GravityRun.ResetCounters();
            DevActions.StartGravityPull();
            bool warned = false, pulled = false;
            for (float t = 0f; t < AltitudeTuning.WarnSeconds + 3f && !pulled; t += Dt)
            {
                wb.Step(Dt); clock += Dt;
                warned |= AltitudeChange.Pass.Phase == AltitudePhase.Warn;
                pulled |= GravityRun.Pulling;
            }
            Check("START GRAVITY PULL NOW: the pass is replayed -- the warning comes up (pulls " + DevActions.Pulls + ", clock " + clock.ToString("F1") + ")",
                  DevActions.Pulls == 1 && !DevActions.PullArmed && warned);
            Check("... and the pull follows (phase " + AltitudeChange.Pass.Phase + ")", pulled);
        }
        finally
        {
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            DevActions.ClockOverride = null;
            DevActions.Disarm();
            AltitudeChange.Reset();
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            FeatureFlags.Apply();
        }
    }

    // ---- 6. a pull into a frozen clock -----------------------------------------------------------------------------

    static readonly Vector2 Rest = new Vector2(540f, 1200f);

    static void Hold(ShipPowerController c, float seconds, Vector2 at)
    {
        for (float t = 0f; t < seconds - 1e-5f; t += Dt) { c.FeedFinger(true, at, Dt); c.Step(Dt); }
    }

    static void PullFinger(ShipPowerController c, float mm, float seconds, float after)
    {
        Hold(c, .25f, Rest);
        float px = mm / PullBackInput.MmPerPixel;
        int frames = Mathf.Max(1, Mathf.CeilToInt(seconds / Dt));
        Vector2 at = Rest;
        for (int i = 1; i <= frames; i++)
        {
            at = Rest + Vector2.down * px * PullBackDetectorTest.Ease(i * Dt / seconds);
            c.FeedFinger(true, at, Dt);
            c.Step(Dt);
        }
        Hold(c, after, at);
    }

    static void PullIntoAFrozenClock()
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
        moveBackGround.speed = .2f;
        Time.timeScale = 1f;
        BossEncounter.ResetRun();
        UltimateSettings.Forced = UltimateMode.PullBack;

        PlayerPrefs.SetInt("spawnShip", 4);
        var go = new GameObject("ship4", typeof(SpriteRenderer));
        go.transform.position = new Vector3(0f, -3f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        try
        {
            c.Arm(.2f); Hold(c, .3f, Rest);
            Check("PULL BACK: one charge held", c.Manual && c.Banked == 1 && c.UltimatesFired == 0);
            Time.timeScale = 0f;   // a first-time hint's self-pause: the world frozen, the finger still down
            int seen = c.PullsSeen;
            PullFinger(c, 30f, .09f, 1f);
            Check("a pull while the clock is frozen is seen (" + (c.PullsSeen - seen) + ") but fires nothing into the stopped world (fired " + c.PullsFired + ", held " + c.Banked + ")",
                  c.PullsSeen == seen + 1 && c.PullsFired == 0 && c.UltimatesFired == 0 && c.Banked == 1);
            Time.timeScale = 1f;
            PullFinger(c, 30f, .09f, .2f);
            Check("the clock runs again: the pull fires the held charge", c.PullsFired == 1 && c.UltimatesFired == 1 && c.Banked == 0);
        }
        finally
        {
            Time.timeScale = 1f;
            if (c.Runner != null) c.Runner.StopAll();
            c.SendMessage("OnDestroy");
            if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
            if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
            Object.DestroyImmediate(c.gameObject);
            AttackPool.StopAll();
            UltimateSettings.Forced = UltimateMode.Auto;
        }
    }

    // ---- 7. the ULTIMATE row with the flag off -----------------------------------------------------------------------

    static void UltimateRowWithTheFlagOff()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        UltimateSettings.Forced = null;
        foreach (string k in UltimateSettings.AllKeys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt(UltimateSettings.ModeKey, (int)UltimateMode.Auto);
        PlayerPrefs.SetInt(UltimateSettings.OfferKey, 1);
        UltimateSettings.Reload();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Apply();
        var row = new GameObject("~UltimateOptions").AddComponent<UltimateOptions>();
        try
        {
            FeatureFlags.Set(FeatureFlags.PullbackUltimate, false);
            row.Toggle();
            Check("pull-back flag OFF: a tap on a row still on screen does not rewrite the saved mode, the choice mark or the pending offer",
                  PlayerPrefs.GetInt(UltimateSettings.ModeKey, 0) == (int)UltimateMode.Auto && !UltimateSettings.Chosen &&
                  PlayerPrefs.GetInt(UltimateSettings.OfferKey, 0) == 1);
            FeatureFlags.ResetAll();
            row.Toggle();
            Check("flag ON again: the row sets PULL BACK as before", UltimateSettings.Mode == UltimateMode.PullBack && UltimateSettings.Chosen);
        }
        finally
        {
            Object.DestroyImmediate(row.gameObject);
            FeatureFlags.ResetAll();
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
            FeatureFlags.Apply();
            foreach (string k in UltimateSettings.AllKeys) PlayerPrefs.DeleteKey(k);
            UltimateSettings.Reload();
            UltimateSettings.Forced = UltimateMode.Auto;
        }
    }
}
