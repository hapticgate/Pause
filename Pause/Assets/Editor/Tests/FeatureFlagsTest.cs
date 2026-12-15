using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// DEVELOPER FEATURE FLAGS (FeatureFlags, FeatureFlagsPanel) and the DEV ACTIONS (DevActions):
//
//   1  the registry: unique ids, every group shown, under 64 flags (the override masks), one key each; only the
//      kill-switches are left (the launched features' flags retired), a retired flag's saved key is ignored and swept once
//   2  every flag turns its feature OFF and back ON, read at the feature's own entry point (a PUSH flag: its switch)
//   3  developer mode off: saved overrides are ignored (every flag its default, PUSH switches back to theirs), the page
//      refuses to open, a flag can't be set and the dev actions are refused
//   4  RESET ALL: no override left, every flag its default
//   5  persistence: an override is in PlayerPrefs and comes back after a reload of the cache
//   6  JUMP TO PORTAL DANGER 10 -> the orbit slingshot: in a run (the gateway opens, DANGER 10, one level survived), with a
//      portal already waiting, and armed from the Options page for the next run (PlanetSkipTest's fixtures)
//   7  START GRAVITY PULL NOW -> the warning, then the pull (the gravity run) on a world with ground; refused when off
//   8  the page on a small phone (480 x 854): one row per flag, a tap flips it and marks it, RESET ALL, every text at 16
//      units or more and inside its box; the developer section's FEATURE FLAGS row shows only in developer mode
//   9  (PAUSE_FLAGS_SHEET=<png path>) one still sheet of the page on that phone: top, middle, bottom
//  10  the developer-mode clashes fixed in the 1.3.0 trim: BOSS RUSH and DESCENT RUSH one at a time (DESCENT wins a stale
//      both-on save), BOSS RUSH holding for an armed / running gravity pull, JUMP TO PORTAL DANGER 10 refused with the
//      slingshot flag off, the test sandbox's clear putting a PUSH switch back
public static class FeatureFlagsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FLAGS] PASS  " : "[FLAGS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        AchievementStores.Current = new FakeAchievementStore { available = false };
        try
        {
            Registry();
            Retired();
            EachFlagOffAndOn();
            IgnoredWhenDeveloperOff();
            ResetAll();
            Persistence();
            DangerTenToSling();
            GravityPull();
            Page();
            Clashes();
            string sheet = System.Environment.GetEnvironmentVariable("PAUSE_FLAGS_SHEET");
            if (!string.IsNullOrEmpty(sheet)) StillSheet(sheet);
        }
        finally
        {
            FeatureFlagsPanel.Close();
            FeatureFlags.ClearForTests();
            FeatureFlags.Apply();
            DevActions.Disarm();
            DevActions.ClockOverride = null;
            BossDev.SetRushMode(BossDev.RushOff);
            DescentDev.SetRushMode(DescentDev.RushOff);
            PlanetSkip.Enabled = true;
            DustOffer.ResetForTests();
            AdProviderChoice.RemoteSource = null;
            AdProviderChoice.ResetForTests();
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
            if (OrbitSling.Live != null) Object.DestroyImmediate(OrbitSling.Live.gameObject);
            if (PortalArrival.Live != null) Object.DestroyImmediate(PortalArrival.Live.gameObject);
            PortalPressure.Reset();
            ShipStartSpeed.EquippedHudOverride = null;
            SpeedRamp.FrameOverride = null;
            SpeedRamp.DeltaOverride = null;
            SpeedRamp.ResetFrameGuard();
            SpeedRamp.ResetBoost();
            ResumeSlowMo.ClockOverride = null;
            ResumeSlowMo.ResetRun();
            BossEncounter.ResetRun();
            RunLoop.Reset();
            AchievementStores.Current = null;
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            Time.timeScale = 1f;
        }
        Debug.Log("[FLAGS] failures: " + fails);
        return fails;
    }

    static void Developer(bool on)
    {
        // written raw (as the sandbox does): SetEnabled would snapshot / restore progress
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, on ? 1 : 0);
        PlayerPrefs.DeleteKey(DeveloperUnlocks.SelectedWorldKey);
        FeatureFlags.Apply();   // (DeveloperUnlocks.Changed does this in the game)
    }

    // ---- 1. the registry ---------------------------------------------------------------------------

    static void Registry()
    {
        var ids = new HashSet<string>();
        bool unique = true, grouped = true;
        foreach (var f in FeatureFlags.All)
        {
            unique &= ids.Add(f.Id);
            grouped &= System.Array.IndexOf(FeatureFlags.Groups, f.Group) >= 0;
            Debug.Log("[FLAGS] FLAG " + f.Id + " | " + f.Label + " | " + f.Group + " | default " + (f.Default ? "ON" : "OFF") + " | " +
                      (f.Pushed ? "push" : "pull: " + f.Note));
        }
        Check("the registry has " + FeatureFlags.All.Count + " flags, at most 64 (the override masks)", FeatureFlags.All.Count > 0 && FeatureFlags.All.Count <= 64);
        Check("every id is unique and every flag is in a shown group", unique && grouped);
        Check("each flag has its own PlayerPrefs key under " + FeatureFlags.KeyPrefix, FeatureFlags.LimitBreak.Key == "featureFlag.limit_break");
        Check("the 1.3.0 kill-switches are there: limit break, the offer, gravity run, pull-back ultimate, its lesson, slingshot",
              FeatureFlags.Find("limit_break") != null && FeatureFlags.Find("dust_offer") != null && FeatureFlags.Find("gravity_run") != null &&
              FeatureFlags.Find("pullback_ultimate") != null && FeatureFlags.Find("trigger_lesson_on_update") != null && FeatureFlags.Find("planet_skip") != null);
        Check("... and the scoring rules and the ads: kill_chain, speed_multiplier, ads, admob",
              FeatureFlags.Find("kill_chain") != null && FeatureFlags.Find("speed_multiplier") != null && FeatureFlags.Find("ads") != null && FeatureFlags.Find("admob") != null);
        int live = FeatureFlags.All.Count;
        Check("small and trustworthy: " + live + " flags, at most 11 (the ten kill-switches + dust_levelup's)", live <= 11);
        bool pinned = RunLevel.ForceOffForTests;
        RunLevel.ForceOffForTests = false;   // (the sandbox's old-rules pin: off for this one check of the real default)
        bool defaultOn = RunLevel.On;
        RunLevel.ForceOffForTests = pinned;
        Check("dust_levelup is ON by default in the 1.5.0 group (1.5.0 ships with it; the flag stays as a kill-switch)",
              FeatureFlags.DustLevelUp == FeatureFlags.Find("dust_levelup") && FeatureFlags.DustLevelUp.Default && !FeatureFlags.DustLevelUp.Pushed &&
              FeatureFlags.DustLevelUp.Group == FeatureFlags.Group150 && defaultOn);
        bool retiredGone = true;
        foreach (string id in new[] { "limit_break_smash", "limit_break_cue", "limit_break_storm", "drone_upgrade_ping", "dust_offer_bonus",
                                      "upgrade_card_short", "cannon_4", "cloud_buildup", "dock_shop_link", "gravity_elite_drip", "kill_cam",
                                      "altitude_change", "hit_feedback", "boss_signatures", "rush_guns" })
            retiredGone &= FeatureFlags.Find(id) == null && System.Array.IndexOf(FeatureFlags.RetiredIds, id) >= 0;
        Check("the launched features' flags are retired (limit-break FX, drone ping, cloud build-up, 4th cannon, ... the pre-1.3.0 switches)", retiredGone);
        Check("... and the pull-back ultimate: pullback_ultimate, in 1.3.0, ON by default",
              FeatureFlags.PullbackUltimate == FeatureFlags.Find("pullback_ultimate") && FeatureFlags.PullbackUltimate.Group == FeatureFlags.Group130 &&
              FeatureFlags.PullbackUltimate.Default && !FeatureFlags.PullbackUltimate.Pushed);
    }

    // ---- 1b. retired flags: a leftover override is ignored, and swept once ------------------------------

    static void Retired()
    {
        FeatureFlags.ClearForTests();
        Developer(true);
        string[] leftovers = { "cannon_4", "kill_cam", "limit_break_storm" };
        foreach (string id in leftovers) PlayerPrefs.SetInt(FeatureFlags.KeyPrefix + id, 0);   // (an older developer build's overrides)
        FeatureFlags.Reload();
        FeatureFlags.Apply();
        bool four = false;
        for (int t = 0; t < 8; t++) four |= GroundCannonTuning.TypeAt(t) == 4;
        Check("a retired flag's leftover override is ignored: nothing changed, the 4th cannon and the kill cam still on",
              FeatureFlags.ChangedCount == 0 && four && KillCam.Enabled);
        int swept = FeatureFlags.SweepRetired();
        bool gone = true;
        foreach (string id in leftovers) gone &= !PlayerPrefs.HasKey(FeatureFlags.KeyPrefix + id);
        Check("... and the launch sweep deletes those keys (" + swept + ")", swept == leftovers.Length && gone);
        Check("... once: the next launch finds nothing to sweep", FeatureFlags.SweepRetired() == 0);
        FeatureFlags.Set(FeatureFlags.LimitBreak, false);
        FeatureFlags.SweepRetired();
        Check("... a live flag's override is never swept", PlayerPrefs.GetInt(FeatureFlags.LimitBreak.Key, -1) == 0 && !FeatureFlags.LimitBreak.On);
        FeatureFlags.ResetAll();
    }

    // ---- 2. each flag off and on, at its entry point -------------------------------------------------

    // What the feature itself says now (null: a PUSH flag, read through its own switch).
    static bool? Probe(FeatureFlags.Flag f)
    {
        if (f == FeatureFlags.LimitBreak) return ShipLimitBreak.AtFinalUpgrade(ShipId.Starter);   // (developer mode owns every colour)
        if (f == FeatureFlags.DustOffer)
        {
            DustOffer.NextUpgradePrice = id => 600;
            foreach (var p in SupportPurchase.Packs) { p.SetPrice("$0.99"); p.LaunchFlow = () => { }; }
            DustOffer.Offer o;
            bool built = DustOffer.TryBuild(ShipId.Starter, 100f, out o);
            foreach (var p in SupportPurchase.Packs) { p.SetPrice(null); p.LaunchFlow = null; }
            DustOffer.ResetForTests();
            return built;
        }
        if (f == FeatureFlags.TriggerLessonOnUpdate)
        {
            // an existing pilot not yet taught (developer mode is on for this probe: the rule itself, without that guard)
            return TriggerLesson.DueFor(TriggerLesson.Enabled, false, false, true, false);
        }
        if (f == FeatureFlags.Ads) return AdsConfig.Enabled;
        if (f == FeatureFlags.AdMob)
        {
            AdProviderChoice.RemoteSource = () => null;
            AdProviderChoice.ResetForTests();
            bool admob = AdProviderChoice.Active == AdProviderKind.AdMob;
            AdProviderChoice.ResetForTests();
            return admob;
        }
        if (f == FeatureFlags.GravityRun) return null;   // (needs a live pass: GravityPull checks it frame by frame)
        if (f == FeatureFlags.DustLevelUp)
        {
            // (the flag alone, not the sandbox's old-rules pin: RunLevel.ForceOffForTests)
            bool pinned = RunLevel.ForceOffForTests;
            RunLevel.ForceOffForTests = false;
            bool level = RunLevel.On;
            RunLevel.ForceOffForTests = pinned;
            return level;
        }
        if (f == FeatureFlags.PullbackUltimate)
        {
            // a pilot set to PULL BACK: the flag alone decides whether the ultimate waits for the pull
            var was = UltimateSettings.Forced;
            UltimateSettings.Forced = UltimateMode.PullBack;
            bool pull = UltimateSettings.PullBack && UltimateSettings.Available;
            UltimateSettings.Forced = was;
            return pull;
        }
        return f.Live;
    }

    static void EachFlagOffAndOn()
    {
        FeatureFlags.ClearForTests();
        Developer(true);
        foreach (var f in FeatureFlags.All)
        {
            bool setOff = FeatureFlags.Set(f, false);
            bool off = !f.On;
            bool? pOff = Probe(f);
            bool setOn = FeatureFlags.Set(f, true);
            bool on = f.On;
            bool? pOn = Probe(f);
            bool probed = pOff.HasValue && pOn.HasValue;
            bool featureOk = !probed || (!pOff.Value && pOn.Value);
            Check(f.Id + ": OFF -> " + (pOff.HasValue ? (pOff.Value ? "on" : "off") : "-") + ", ON -> " + (pOn.HasValue ? (pOn.Value ? "on" : "off") : "-") +
                  " at " + (f.Pushed ? "its switch" : f.Note), setOff && setOn && off && on && featureOk && (probed || f == FeatureFlags.GravityRun));
            f.Clear();
            Check(f.Id + ": cleared, back to its default (" + (f.Default ? "ON" : "OFF") + ")", f.On == f.Default && !f.Overridden &&
                  (!f.Pushed || f.Live == f.Default));
        }
    }

    // ---- 3. developer mode off ------------------------------------------------------------------------

    static void IgnoredWhenDeveloperOff()
    {
        FeatureFlags.ClearForTests();
        Developer(true);
        foreach (var f in FeatureFlags.All) FeatureFlags.Set(f, !f.Default);
        Check("developer mode on: every flag at its override (" + FeatureFlags.ChangedCount + " changed)",
              FeatureFlags.ChangedCount == FeatureFlags.All.Count && AllOn(f => f.On != f.Default));
        Developer(false);
        Check("developer mode off: every saved override is ignored -- each flag is its default", AllOn(f => f.On == f.Default));
        Check("... every PUSH switch is back at its default", AllOn(f => !f.Pushed || f.Live == f.Default));
        Check("... at the entry points too: limit break, the slingshot, the kill chain, ads",
              ShipLimitBreak.AtFinalUpgrade(ShipId.Starter) == (ShipWeaponUpgrades.Level(ShipId.Starter) >= ShipWeaponUpgrades.MaxLevel) &&
              PlanetSkip.Enabled && ScoreRules.ComboEnabled && FeatureFlags.On(FeatureFlags.Ads));
        Check("... the overrides are still saved (for when developer mode comes back)", FeatureFlags.ChangedCount == FeatureFlags.All.Count);
        Check("... a flag can't be set", !FeatureFlags.Set(FeatureFlags.LimitBreak, true));
        Check("... the page refuses to open", FeatureFlagsPanel.Open(null, new Vector2(480f, 854f), new Rect(0f, 0f, 480f, 854f)) == null);
        DevActions.ResetCounters();
        bool jump = DevActions.JumpToSlingDanger(), pull = DevActions.StartGravityPull();
        Check("... the dev actions are refused and nothing is armed", !jump && !pull && !DevActions.DangerArmed && !DevActions.PullArmed);
        Developer(true);
        Check("developer mode back on: the overrides apply again", AllOn(f => f.On != f.Default));
        FeatureFlags.ResetAll();
    }

    static bool AllOn(System.Func<FeatureFlags.Flag, bool> ok)
    {
        foreach (var f in FeatureFlags.All) if (!ok(f)) { Debug.Log("[FLAGS] (" + f.Id + " does not)"); return false; }
        return true;
    }

    // ---- 4. reset all ---------------------------------------------------------------------------------

    static void ResetAll()
    {
        Developer(true);
        FeatureFlags.Set(FeatureFlags.GravityRun, false);
        FeatureFlags.Set(FeatureFlags.KillChain, false);
        FeatureFlags.Set(FeatureFlags.AdMob, true);
        Check("three changed", FeatureFlags.ChangedCount == 3 && !ScoreRules.ComboEnabled);
        FeatureFlags.ResetAll();
        bool keys = true;
        foreach (string k in FeatureFlags.AllKeys) keys &= !PlayerPrefs.HasKey(k);
        Check("RESET ALL: nothing changed, no key left, every flag its default, the kill chain back on",
              FeatureFlags.ChangedCount == 0 && keys && AllOn(f => f.On == f.Default && !f.Overridden) && ScoreRules.ComboEnabled);
    }

    // ---- 5. persistence -------------------------------------------------------------------------------

    static void Persistence()
    {
        Developer(true);
        FeatureFlags.ResetAll();
        FeatureFlags.Set(FeatureFlags.DustOffer, false);
        FeatureFlags.Set(FeatureFlags.AdMob, true);
        Check("an override is saved in PlayerPrefs (featureFlag.dust_offer = 0, featureFlag.admob = 1)",
              PlayerPrefs.GetInt(FeatureFlags.DustOffer.Key, -1) == 0 && PlayerPrefs.GetInt(FeatureFlags.AdMob.Key, -1) == 1);
        FeatureFlags.Reload();   // (a relaunch: the cache read again from PlayerPrefs)
        Check("... and comes back after a relaunch", !FeatureFlags.DustOffer.On && FeatureFlags.AdMob.On && FeatureFlags.ChangedCount == 2);
        PlayerPrefs.SetInt(FeatureFlags.SpeedMultiplier.Key, 0);
        FeatureFlags.Reload();
        FeatureFlags.Apply();
        Check("... a saved PUSH override is applied on launch (SPEED MULTIPLIER off)", !ScoreRules.SpeedMultiplierEnabled);
        FeatureFlags.ResetAll();
        Check("... RESET ALL puts it back", ScoreRules.SpeedMultiplierEnabled);
    }

    // ---- 6. JUMP TO PORTAL DANGER 10 -> the slingshot -----------------------------------------------

    static WorldManager Run(int world)
    {
        PlanetSkipTest.ResetSaves();
        PlanetSkipTest.FreshScene(world, world);
        Developer(true);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        return PlanetSkipTest.World(world);
    }

    static float FlyUntil(WorldManager wm, System.Func<bool> done, float seconds)
    {
        float t = 0f;
        for (int i = 0; i < (int)(seconds * 30f) && !done(); i++) { PlanetSkipTest.Fly(wm); DevActions.Step(wm); t += 1f / 30f; }
        return t;
    }

    static void DangerTenToSling()
    {
        FeatureFlags.ResetAll();
        // a) in a run, the level still flying
        var wm = Run(0);
        FlyUntil(wm, () => false, 1f);
        DevActions.ResetCounters();
        bool ok = DevActions.JumpToSlingDanger();
        Check("in a run (Space, the level flying): JUMP opens the gateway at once, no boss -- " + DevActions.LastResult,
              ok && wm.PortalIsOpen && !BossEncounter.Running && PortalPressure.Active && DevActions.GatewaysOpened == 1);
        Check("... and the portal clock is in PORTAL DANGER 10 (DANGER 9 survived, " + PortalPressure.Seconds.ToString("F2") + " s)",
              PortalPressure.DangerNumber == PlanetSkip.SlingDanger && PortalPressure.DangersSurvived == PlanetSkip.SlingDanger - 1 &&
              !DevActions.DangerArmed && DevActions.DangerJumps == 1);
        float t = FlyUntil(wm, () => OrbitSling.Live != null, PortalPressure.LevelSeconds + 2f);
        Check("... about " + DevActions.SlingAfterSeconds + " s later (" + t.ToString("F2") + " s) the orbit slingshot fires: Space -> past Frost -> Verdant",
              OrbitSling.Live != null && OrbitSling.Live.Skipped == 1 && OrbitSling.Live.Destination == 2 &&
              t >= DevActions.SlingAfterSeconds - .6f && t <= DevActions.SlingAfterSeconds + .6f);
        for (int i = 0; i < 400 && OrbitSling.Active; i++) PlanetSkipTest.Fly(wm);
        Check("... and lands in Verdant", WorldManager.CurrentIndex == 2);
        PlanetSkipTest.FinishSling();
        PlanetSkipTest.Clean(wm);

        // b) a portal already waiting (DANGER 2): straight to DANGER 10
        wm = Run(1);
        PlanetSkipTest.OpenGateway(wm);
        FlyUntil(wm, () => PortalPressure.DangerNumber >= 2, 30f);
        DevActions.JumpToSlingDanger();
        Check("a portal already waiting (Frost): JUMP lands in DANGER 10 at once", PortalPressure.DangerNumber == PlanetSkip.SlingDanger);
        t = FlyUntil(wm, () => OrbitSling.Live != null, PortalPressure.LevelSeconds + 2f);
        Check("... the slingshot follows (" + t.ToString("F2") + " s): Frost -> past Verdant -> Ember",
              OrbitSling.Live != null && OrbitSling.Live.Destination == 3);
        PlanetSkipTest.FinishSling();
        PlanetSkipTest.Clean(wm);

        // c) from the Options page (no run): armed; the next run opens its gateway and lands in DANGER 10
        PortalPressure.Reset();
        Developer(true);
        DevActions.ResetCounters();
        ok = DevActions.JumpToSlingDanger();
        Check("from Options (no run): ARMED -- " + DevActions.LastResult, ok && DevActions.DangerArmed && DevActions.GatewaysOpened == 0);
        wm = Run(0);
        t = FlyUntil(wm, () => PortalPressure.Active, 10f);
        Check("... the next run opens its gateway " + t.ToString("F2") + " s in (" + DevActions.ArmedLeadSeconds + " s of level), at DANGER 10",
              PortalPressure.Active && PortalPressure.DangerNumber == PlanetSkip.SlingDanger && !DevActions.DangerArmed);
        t = FlyUntil(wm, () => OrbitSling.Live != null, PortalPressure.LevelSeconds + 2f);
        Check("... and the slingshot fires (" + t.ToString("F2") + " s)", OrbitSling.Live != null);
        PlanetSkipTest.FinishSling();
        PlanetSkipTest.Clean(wm);

        // d) armed, then developer mode off: dropped, nothing opens
        Developer(true);
        DevActions.JumpToSlingDanger();
        wm = Run(0);
        Developer(false);
        FlyUntil(wm, () => wm.PortalIsOpen, 5f);
        Check("armed, then developer mode off: the arm is dropped and no gateway opens", !DevActions.DangerArmed && !wm.PortalIsOpen);
        Check("... and the developer gateway itself refuses", !wm.DevOpenGateway());
        PlanetSkipTest.Clean(wm);
        Developer(true);
    }

    // ---- 7. START GRAVITY PULL NOW ---------------------------------------------------------------------

    static float clock;
    static bool live;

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

    static void GravityPull()
    {
        const float dt = 1f / 60f;
        Developer(true);
        FeatureFlags.ResetAll();
        AltitudeTuning.Enabled = true;
        AltitudeSpeed.Enabled = false;
        AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock) };
        AltitudeChange.BannerOverride = s => { };
        DevActions.ClockOverride = c => clock = c;
        try
        {
            var wb = Ground("Ember");
            clock = 10f; live = true;
            for (int i = 0; i < 30; i++) { wb.Step(dt); clock += dt; }
            DevActions.ResetCounters();
            GravityRun.ResetCounters();
            bool ok = DevActions.StartGravityPull();
            Check("START GRAVITY PULL NOW in a run (Ember, cruising at 10 s): accepted", ok && DevActions.PullArmed);
            float warnAt = -1f, pullAt = -1f, t = 0f;
            bool rushSeen = false;
            for (; t < 6f && pullAt < 0f; t += dt)
            {
                wb.Step(dt); clock += dt;
                if (warnAt < 0f && AltitudeChange.Pass.Phase == AltitudePhase.Warn) warnAt = t;
                if (pullAt < 0f && GravityRun.Pulling) pullAt = t;
                rushSeen |= GravityRun.Active;
            }
            Check("... the warning comes up at once (" + warnAt.ToString("F2") + " s: DESCENDING, the cloud build-up)", warnAt >= 0f && warnAt < .1f && DevActions.Pulls == 1);
            Check("... and the PULL starts " + AltitudeTuning.WarnSeconds + " s later (" + pullAt.ToString("F2") + " s): the gravity run is on",
                  pullAt > 0f && Mathf.Abs(pullAt - warnAt - AltitudeTuning.WarnSeconds) < .1f && rushSeen && GravityRun.Runs == 1);
            FeatureFlags.Set(FeatureFlags.GravityRun, false);
            Check("gravity_run: OFF -> no rush (GravityRun.Active false, x1 dust) in the pull", !GravityRun.Active && Mathf.Approximately(GravityRun.DustRate, 1f));
            FeatureFlags.Set(FeatureFlags.GravityRun, true);
            Check("gravity_run: ON -> the rush again (x" + GravityRun.DustRate + " dust)", GravityRun.Active && GravityRun.DustRate > 1f);
            FeatureFlags.ResetAll();

            // armed with no ground under the ship (Space): it waits for the next world with a pass
            var space = Ground("Space");
            DevActions.StartGravityPull();
            clock = 10f;
            for (int i = 0; i < 60; i++) { space.Step(dt); clock += dt; }
            Check("armed over Space (no ground): still armed, waiting for the next world", DevActions.PullArmed);
            clock = 20f;   // (before the world's first step: an armed pull fires on it)
            var frost = Ground("Frost");
            for (int i = 0; i < 10; i++) { frost.Step(dt); clock += dt; }
            Check("... and it fires on Frost (the warning; armed " + DevActions.PullArmed + ", phase " + AltitudeChange.Pass.Phase + ", clock " + clock.ToString("F1") + ")",
                  !DevActions.PullArmed && AltitudeChange.Pass.Phase == AltitudePhase.Warn);
        }
        finally
        {
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            DevActions.ClockOverride = null;
            DevActions.Disarm();
            AltitudeChange.Reset();
            live = false;
        }
    }

    // ---- 8. the page on a small phone -----------------------------------------------------------------

    static Font Orbitron() { return AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf"); }

    static void Page()
    {
        Developer(true);
        FeatureFlags.ResetAll();
        DevActions.ResetCounters();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var device = FitDevice.Find("and-480x854");
        using (var rig = new ScreenFitRig(device, CameraFit.GameplayHalfWidth))
        {
            var panel = FeatureFlagsPanel.Open(Orbitron(), new Vector2(rig.W, rig.H), device.Safe, true);
            rig.Sync();
            Check("the page opens in developer mode", panel != null);
            if (panel == null) return;
            Check("one row per flag (" + panel.Rows.Count + "), the two dev actions and RESET ALL",
                  panel.Rows.Count == FeatureFlags.All.Count && panel.JumpButton != null && panel.PullButton != null && panel.ResetButton != null);
            Check("the list scrolls on a 480 x 854 phone", panel.Scrolls);
            var row = panel.Rows[FeatureFlags.LimitBreak.Id];
            var label = row.GetComponentInChildren<Text>(true);
            Check("a row reads its label and ON (" + label.text + ") with the Options ON/OFF switch on", label.text == "LIMIT BREAK  ON" && OptionsSwitch.Find(row.gameObject).On);
            row.onClick.Invoke();
            row = panel.Rows[FeatureFlags.LimitBreak.Id];
            label = row.GetComponentInChildren<Text>(true);
            Check("a tap turns it OFF and marks it changed (" + label.text + ", amber bar)",
                  !FeatureFlags.LimitBreak.On && label.text == FeatureFlagsPanel.ChangedMark + "LIMIT BREAK  OFF" &&
                  row.transform.Find("ChangedMark") != null && !OptionsSwitch.Find(row.gameObject).On);
            row.onClick.Invoke();
            row = panel.Rows[FeatureFlags.LimitBreak.Id];
            Check("a second tap: back to its default, the override dropped, the mark gone",
                  FeatureFlags.LimitBreak.On && !FeatureFlags.LimitBreak.Overridden && row.transform.Find("ChangedMark") == null);
            panel.Rows[FeatureFlags.KillChain.Id].onClick.Invoke();
            panel.Rows[FeatureFlags.AdMob.Id].onClick.Invoke();
            Check("two more changed: RESET ALL says so", panel.ResetButton.GetComponentInChildren<Text>(true).text.Contains("2 CHANGED") && !ScoreRules.ComboEnabled);
            panel.ResetButton.onClick.Invoke();
            Check("RESET ALL on the page: nothing changed", FeatureFlags.ChangedCount == 0 && ScoreRules.ComboEnabled);
            panel.JumpButton.onClick.Invoke();
            Check("JUMP from the page (no run): armed, and the page says so (" + panel.StatusText.text + ")",
                  DevActions.DangerArmed && panel.StatusText.text.StartsWith("ARMED"));
            DevActions.Disarm();
            rig.Sync();
            Readable(rig, panel);
            FeatureFlagsPanel.Close();
        }
        DeveloperRow();
    }

    // ---- 10. the developer-mode clashes -----------------------------------------------------------------

    static void Clashes()
    {
        Developer(true);
        FeatureFlags.ResetAll();

        // a) BOSS RUSH and DESCENT RUSH both fired DevRushAfterSeconds into a level: the boss cut the pass short
        BossDev.SetRushMode(BossDev.RushOn);
        DescentDev.SetRushMode(DescentDev.RushOn);
        Check("DESCENT RUSH switched on switches BOSS RUSH off", DescentDev.RushEnabled && BossDev.RushMode == BossDev.RushOff && !BossDev.RushEnabled);
        BossDev.SetRushMode(BossDev.RushFinal);
        Check("BOSS RUSH switched on switches DESCENT RUSH off", BossDev.FinalRushEnabled && DescentDev.RushMode == DescentDev.RushOff && !DescentDev.RushEnabled);
        PlayerPrefs.SetInt(BossDev.RushKey, BossDev.RushFinal);   // (a save from before: both on)
        PlayerPrefs.SetInt(DescentDev.RushKey, DescentDev.RushLoop);
        Check("a save with both on: DESCENT RUSH runs and BOSS RUSH (FINAL too) yields", DescentDev.RushEnabled && !BossDev.RushEnabled && !BossDev.FinalRushEnabled);
        BossDev.SetRushMode(BossDev.RushOff);
        DescentDev.SetRushMode(DescentDev.RushOff);

        // b) BOSS RUSH + START GRAVITY PULL NOW: the rush's boss came 3 s in and forced the pulled pass straight back up
        const float dt = 1f / 60f;
        AltitudeTuning.Enabled = true;
        AltitudeSpeed.Enabled = false;
        AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock) };
        AltitudeChange.BannerOverride = s => { };
        DevActions.ClockOverride = c => clock = c;
        try
        {
            var wb = Ground("Ember");
            clock = 10f; live = true;
            for (int i = 0; i < 30; i++) { wb.Step(dt); clock += dt; }
            BossDev.SetRushMode(BossDev.RushOn);
            Check("BOSS RUSH, cruising, nothing armed: the rush runs as ever", BossDev.RushEnabled && !BossDev.HeldForPass);
            DevActions.StartGravityPull();
            Check("START GRAVITY PULL NOW armed on a world with a pass: BOSS RUSH holds", BossDev.HeldForPass);
            bool held = true;
            for (float t = 0f; t < 6f && !GravityRun.Pulling; t += dt) { wb.Step(dt); clock += dt; held &= BossDev.HeldForPass; }
            Check("... through the warning and into the pull (" + AltitudeChange.Pass.Phase + ")", GravityRun.Pulling && held);
            AltitudeChange.Reset();
            Check("... the pass let go: BOSS RUSH free again", !BossDev.HeldForPass);
            var space = Ground("Space");
            DevActions.StartGravityPull();
            space.Step(dt);
            Check("armed over Space (no pass there): BOSS RUSH is not held", DevActions.PullArmed && !BossDev.HeldForPass);
        }
        finally
        {
            BossDev.SetRushMode(BossDev.RushOff);
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            DevActions.ClockOverride = null;
            DevActions.Disarm();
            AltitudeChange.Reset();
            live = false;
        }

        // c) the ORBIT SLINGSHOT flag off: JUMP TO PORTAL DANGER 10 opened the gateway and promised a slingshot that never came
        DevActions.ResetCounters();
        FeatureFlags.Set(FeatureFlags.PlanetSkip, false);
        bool jumped = DevActions.JumpToSlingDanger();
        Check("slingshot flag OFF: JUMP is refused, nothing armed, and says why (" + DevActions.LastResult + ")",
              !jumped && !DevActions.DangerArmed && DevActions.LastResult == DevActions.SlingOffResult && DevActions.GatewaysOpened == 0);
        FeatureFlags.ResetAll();
        Check("... flag back ON: JUMP arms again", DevActions.JumpToSlingDanger() && DevActions.DangerArmed);
        DevActions.Disarm();

        // d) the test sandbox's clear left a PUSH switch at its override (Apply never put it back)
        FeatureFlags.Set(FeatureFlags.KillChain, false);
        bool overridden = !ScoreRules.ComboEnabled;
        FeatureFlags.ClearForTests();
        FeatureFlags.Apply();
        Check("ClearForTests puts an overridden PUSH switch back to its default", overridden && ScoreRules.ComboEnabled);
    }

    // Every text at 16 units or more, nothing cut by its box, every glyph inside the panel's width.
    static void Readable(ScreenFitRig rig, FeatureFlagsPanel panel)
    {
        Rect panelRect = rig.PixelRect(panel.PanelRoot);
        int small = 0, cut = 0, outside = 0, n = 0;
        foreach (var t in panel.GetComponentsInChildren<Text>(true))
        {
            if (string.IsNullOrEmpty(t.text)) continue;
            OneSizeText.FitNow(t);
            Rect glyphs; float px; bool truncated;
            if (!rig.MeasureText(t, out glyphs, out px, out truncated)) continue;
            n++;
            if (t.fontSize < 16) { small++; Debug.Log("[FLAGS] (small: " + t.name + " '" + t.text + "' " + t.fontSize + ")"); }
            if (truncated) { cut++; Debug.Log("[FLAGS] (cut: " + t.transform.parent.name + " '" + t.text + "')"); }
            if (glyphs.xMin < panelRect.xMin - 1f || glyphs.xMax > panelRect.xMax + 1f) { outside++; Debug.Log("[FLAGS] (outside: '" + t.text + "')"); }
        }
        Check("480 x 854: " + n + " texts, all at 16 units or more (" + small + " under)", n > 0 && small == 0);
        Check("... none cut by its box (" + cut + ")", cut == 0);
        Check("... all inside the panel's width (" + outside + " outside)", outside == 0);
        float hit = rig.HitRect(panel.Rows[FeatureFlags.LimitBreak.Id]).height, action = rig.HitRect(panel.JumpButton).height;
        Check("... a flag row taps " + hit.ToString("F0") + " px tall, a dev action " + action.ToString("F0") + " px: each at least 48 dp (" +
              rig.device.MinTapPx.ToString("F0") + " px)", hit >= rig.device.MinTapPx - .5f && action >= rig.device.MinTapPx - .5f);
    }

    // The FEATURE FLAGS entry: in the Developer menu (Options > DEVELOPER MENU) in developer mode, gone with it.
    static void DeveloperRow()
    {
        EditorSceneLoader.Open("leaderboardS3");
        Developer(true);
        var dev = new GameObject("~DeveloperOptions").AddComponent<DeveloperOptions>();
        dev.SendMessage("Start");
        Check("Options has no FEATURE FLAGS row of its own (it lives in the Developer menu)", GameObject.Find(DeveloperMenuPanel.FeatureFlagsName) == null);
        var menuRow = GameObject.Find(DeveloperOptions.MenuRowName);
        if (menuRow != null) menuRow.GetComponent<Button>().onClick.Invoke();
        var menu = DeveloperMenuPanel.Current;
        Button row = null;
        if (menu != null) menu.Controls.TryGetValue(DeveloperMenuPanel.FeatureFlagsName, out row);
        Check("Options, developer mode on: DEVELOPER MENU opens the menu and its FEATURE FLAGS entry shows", row != null && row.gameObject.activeInHierarchy &&
              row.GetComponentInChildren<Text>(true).text == DeveloperMenuPanel.FeatureFlagsCaption);
        if (row != null)
        {
            row.onClick.Invoke();
            Check("... a tap opens the page (DEV ACTIONS reachable)", FeatureFlagsPanel.IsOpen && FeatureFlagsPanel.Current.JumpButton != null && FeatureFlagsPanel.Current.PullButton != null);
            Check("... over the Developer menu", FeatureFlagsPanel.Current.GetComponent<Canvas>().sortingOrder > menu.GetComponent<Canvas>().sortingOrder);
            BackNavigator.Back();
            Check("... Back closes the flags page first, the menu stays", !FeatureFlagsPanel.IsOpen && DeveloperMenuPanel.IsOpen);
            row.onClick.Invoke();
        }
        // the developer switch itself (its row's tap) turns the mode off: the menu row, the menu and the page go
        var toggle = GameObject.Find(DeveloperOptions.ToggleRowName);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        if (toggle != null) toggle.GetComponent<Button>().onClick.Invoke();
        Check("developer mode switched off in Options: DEVELOPER MENU hidden, the menu and the flags page closed",
              menuRow != null && !menuRow.activeInHierarchy && !DeveloperMenuPanel.IsOpen && !FeatureFlagsPanel.IsOpen && !DeveloperUnlocks.Enabled);
        Developer(false);
    }

    // ---- 9. the still sheet ---------------------------------------------------------------------------

    static void StillSheet(string path)
    {
        Developer(true);
        FeatureFlags.ResetAll();
        FeatureFlags.Set(FeatureFlags.LimitBreak, false);
        FeatureFlags.Set(FeatureFlags.KillChain, false);
        FeatureFlags.Set(FeatureFlags.AdMob, true);
        DevActions.ResetCounters();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera.main.backgroundColor = new Color(.04f, .05f, .09f);
        Camera.main.clearFlags = CameraClearFlags.SolidColor;
        var device = FitDevice.Find("and-480x854");
        var frames = new List<Texture2D>();
        using (var rig = new ScreenFitRig(device, CameraFit.GameplayHalfWidth))
        {
            var panel = FeatureFlagsPanel.Open(Orbitron(), new Vector2(rig.W, rig.H), device.Safe, true);
            rig.Sync();
            foreach (float at in new[] { 1f, .55f, 0f })
            {
                panel.Scroll.verticalNormalizedPosition = at;
                Canvas.ForceUpdateCanvases();
                foreach (var t in panel.GetComponentsInChildren<Text>(true)) OneSizeText.FitNow(t);
                rig.Sync();
                frames.Add(rig.Capture(0, false));
            }
            FeatureFlagsPanel.Close();
        }
        FeatureFlags.ResetAll();
        int gap = 16, w = frames[0].width, h = frames[0].height;
        var sheet = new Texture2D(w * frames.Count + gap * (frames.Count + 1), h + 2 * gap, TextureFormat.RGB24, false);
        var bg = new Color32[sheet.width * sheet.height];
        for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(24, 24, 28, 255);
        sheet.SetPixels32(bg);
        for (int i = 0; i < frames.Count; i++) sheet.SetPixels(gap + i * (w + gap), gap, w, h, frames[i].GetPixels());
        sheet.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Debug.Log("[FLAGS] SHEET " + path + " (" + sheet.width + "x" + sheet.height + ")");
        foreach (var f in frames) Object.DestroyImmediate(f);
        Object.DestroyImmediate(sheet);
    }
}
