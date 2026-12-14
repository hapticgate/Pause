using System.Linq;
using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// THE PULL-BACK ULTIMATE (1.3.0; UltimateSettings, ShipPowerController, ChargeIndicator, FirstTimeHints, ColdOpenSim,
// ColdOpen, UltimateOptions; docs/pullback-ultimate.md). The detector has its own suite (PullBackDetectorTest).
//
//   1. THE SETTING: a new install is PULL BACK, an install that already finished the tutorial is AUTO and is owed the
//      offer; the decision is written down and survives the tutorial; Options' choice; a replayed tutorial's pull.
//   2. SAVED AND SYNCED: PlayerPrefs, the snapshot's field, its JSON, Apply, and the merge (the newer side wins, a save
//      from before 1.3.0 never erases a value).
//   3. AUTO IS UNCHANGED: the ultimate fires itself at zero, nothing banks, no pips, a pull is nothing; and the flag
//      off is AUTO whatever the setting says.
//   4. PULL BACK: the charge banks instead of firing, the bank caps at 2 (the countdown waits), one pull fires exactly
//      one charge, a pull with nothing charged does nothing (and is not kept), NO COOLDOWN: a pull on top of a playing
//      ultimate fires at once and the two overlap (a cinematic extends its state), a pull with the world stopped a
//      moment is kept for PullBufferSeconds, nothing fires in a world transition or with the world stopped.
//   5. THE INDICATOR: two pips, their fill levels, the ready drawing while a charge is held.
//   6. THE HINTS: "PULL BACK TO FIRE" on charges 1, 3, 6 and 11 then never; never again after three pulls; the
//      existing pilot's offer, once.
//   7. THE COLD OPEN, pure: with the lesson the blink does not pass it; slow drags do not; a real pull does, and only
//      once charged. Without the lesson the blink passes it as before.
//   8. THE COLD OPEN, built over the home scene: Completed only after the pull; the prompt's pieces are on screen.
//   9. THE OPTIONS ROW.
public static class PullBackUltimateTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PULLULT] PASS  " : "[PULLULT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static IDisposable screen;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool simWas = GateAudio.Simulate;
        var muteWas = GateAudio.MutedSource;
        var dueWas = HomeIntro.PlayDue;
        var doneWas = ColdOpen.Completed;
        var runWas = ColdOpen.LoadRun;
        var preloadWas = ColdOpen.BeginPreload;
        var pullWas = ColdOpen.PullPassed;
        var lessonWas = ColdOpen.LessonCompleted;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.MutedSource = () => false;
            ColdOpen.BeginPreload = scene => { };
            Setting();
            Synced();
            screen = ScreenInfo.Override(1080, 2340, new Rect(0, 0, 1080, 2340), null, 420f);
            AutoUnchanged();
            Banking();
            Blocked();
            Indicator();
            HintRule();
            HintLive();
            screen.Dispose(); screen = null;
            TutorialSim();
            SlingshotSim();
            TriggerLessonRule();
            TriggerLessonSim();
            TutorialBuilt();
            TriggerLessonBuilt();
            OptionsRow();
        }
        finally
        {
            if (screen != null) screen.Dispose();
            GateAudio.Simulate = simWas; GateAudio.MutedSource = muteWas; GateAudio.Reset();
            HomeIntro.PlayDue = dueWas;
            ColdOpen.Completed = doneWas;
            ColdOpen.LoadRun = runWas;
            ColdOpen.BeginPreload = preloadWas;
            ColdOpen.PullPassed = pullWas;
            ColdOpen.LessonCompleted = lessonWas;
            TriggerLesson.Override = false;
            IntroAudio.Reset();
            ColdOpenAudio.Reset();
            MenuMusic.Reset();
            Haptics.ResetHooks();
            IntroLaunch.Reset();
            MenuBackdropSelection.ResetForTests();
            MenuBackdrop.RateScale = 1f;
            ColdOpenHandOff.Clear();
            FirstTimeHints.Runner = null;
            TouchInput.PressedOverride = null;
            TouchInput.PositionOverride = null;
            DeveloperUnlocks.TestAvailableOverride = null;
            RunScore.EndRun(RunScore.RunId);
            BossEncounter.ResetRun();
            AttackPool.StopAll();
            Time.timeScale = 1f;
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            score.pauseCounter = 0;
        }
        Debug.Log("[PULLULT] failures: " + fails);
        return fails;
    }

    // ---- 1. the setting ------------------------------------------------------------------------------------------

    static void WipeSetting()
    {
        foreach (string k in UltimateSettings.AllKeys) PlayerPrefs.DeleteKey(k);
        UltimateSettings.Forced = null;
        UltimateSettings.Reload();
    }

    static void Setting()
    {
        Check("the rule, pure: an existing pilot keeps AUTO, a new one gets PULL BACK",
              UltimateSettings.DefaultFor(true) == UltimateMode.Auto && UltimateSettings.DefaultFor(false) == UltimateMode.PullBack);

        // a new install: no tutorial flag
        WipeSetting();
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
        Check("a new install (no tutorial flag in the save) is not an existing pilot", !UltimateSettings.ExistingPilot());
        Check("... its ultimate is PULL BACK, and the game fires by pull", UltimateSettings.Mode == UltimateMode.PullBack && UltimateSettings.PullBack);
        Check("... written down (" + UltimateSettings.ModeKey + " = " + PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) + "), with nothing to offer and nothing chosen",
              PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) == (int)UltimateMode.PullBack && !UltimateSettings.OfferDue && !UltimateSettings.Chosen);
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        UltimateSettings.Reload();
        Check("finishing the tutorial afterwards does not flip it: the decision was made once", UltimateSettings.Mode == UltimateMode.PullBack && !UltimateSettings.OfferDue);

        // an existing pilot: the flag is already there when 1.3.0 first asks
        WipeSetting();
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        Check("an install that already finished the tutorial is an existing pilot", UltimateSettings.ExistingPilot());
        Check("... it keeps AUTO, the ultimate that fires itself", UltimateSettings.Mode == UltimateMode.Auto && !UltimateSettings.PullBack);
        Check("... written down (" + PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) + "), and it is owed the one-time offer",
              PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) == (int)UltimateMode.Auto && UltimateSettings.OfferDue && !UltimateSettings.Chosen);
        Check("Resolve decides only once", !UltimateSettings.Resolve());

        // the cold open resolves before it can set the flag (ColdOpen.Build), so a first launch is always "new"
        string build = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Tutorial/ColdOpen.cs"));
        Check("the cold open decides the default before it can mark the tutorial done",
              build.Contains("UltimateSettings.Resolve();") && build.IndexOf("UltimateSettings.Resolve();") < build.IndexOf("sim.Begin(hw, hh"));

        // a replayed tutorial's pull moves an existing pilot over, unless they chose
        UltimateSettings.OnTutorialPull();
        Check("an existing pilot who passes the replayed tutorial's pull flies PULL BACK from there (and the offer is spent)",
              UltimateSettings.Mode == UltimateMode.PullBack && !UltimateSettings.OfferDue && !UltimateSettings.Chosen);

        // Options
        UltimateSettings.Choose(UltimateMode.Auto);
        Check("Options > ULTIMATE: the choice is saved and marked as the pilot's own",
              UltimateSettings.Mode == UltimateMode.Auto && UltimateSettings.Chosen && PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) == (int)UltimateMode.Auto);
        UltimateSettings.OnTutorialPull();
        Check("... and a tutorial replay never overrides a choice", UltimateSettings.Mode == UltimateMode.Auto);
        UltimateSettings.Reload();
        Check("it persists: read again from PlayerPrefs, still AUTO", UltimateSettings.Mode == UltimateMode.Auto);
        UltimateSettings.Choose(UltimateMode.PullBack);
        UltimateSettings.Reload();
        Check("... and PULL BACK the same", UltimateSettings.Mode == UltimateMode.PullBack && UltimateSettings.PullBack);
        Check("the names Options shows", UltimateSettings.Name(UltimateMode.PullBack) == "PULL BACK" && UltimateSettings.Name(UltimateMode.Auto) == "AUTO" &&
              UltimateOptions.Caption(UltimateMode.PullBack) == "ULTIMATE  PULL BACK" && UltimateOptions.Caption(UltimateMode.Auto) == "ULTIMATE  AUTO");
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/UltimateSettings.cs"));
        Check("every write goes through PrefsSaver (the game's one saver)", src.Contains("PrefsSaver.MarkDirty()") && !src.Contains("PlayerPrefs.Save()"));
        WipeSetting();
    }

    // ---- 2. saved and synced -------------------------------------------------------------------------------------

    static ProgressSnapshot Side(long at, int mode)
    {
        return new ProgressSnapshot { savedAtUtc = at, currency = 100f, bestScore = 10, hasDoneTut = true, ultimateMode = mode };
    }

    static void Synced()
    {
        WipeSetting();
        Check("an install that has not decided yet syncs nothing (0)", UltimateSettings.SyncValue == 0);
        UltimateSettings.Choose(UltimateMode.PullBack);
        var snap = ProgressSnapshot.Capture(1000);
        Check("the snapshot carries the mode (" + snap.ultimateMode + ")", snap.ultimateMode == (int)UltimateMode.PullBack);
        string json = snap.ToJson();
        ProgressSnapshot back;
        Check("... in its JSON, and back out of it", json.Contains("\"ultimateMode\":2") &&
              ProgressSnapshot.TryParse(json, out back) == ProgressSnapshot.ParseResult.Ok && back.ultimateMode == (int)UltimateMode.PullBack);
        ProgressSnapshot old;
        bool parsed = ProgressSnapshot.TryParse(json.Replace("\"ultimateMode\":2,", ""), out old) == ProgressSnapshot.ParseResult.Ok;
        Check("a blob from before 1.3.0 (no field) parses as 0, never decided", parsed && old.ultimateMode == 0);

        // Apply
        snap.ultimateMode = (int)UltimateMode.Auto;
        snap.Apply();
        Check("applying a snapshot (a restore, another device's save) sets the mode: AUTO", UltimateSettings.Mode == UltimateMode.Auto);
        snap.ultimateMode = (int)UltimateMode.PullBack;
        snap.Apply();
        Check("... and PULL BACK", UltimateSettings.Mode == UltimateMode.PullBack);
        snap.ultimateMode = 0;
        snap.Apply();
        Check("... and a snapshot without one leaves the local mode alone", UltimateSettings.Mode == UltimateMode.PullBack);

        // merge
        int auto = (int)UltimateMode.Auto, pull = (int)UltimateMode.PullBack;
        Check("merge: the newer side's mode wins (cloud newer)", ProgressMerge.Merge(Side(100, pull), Side(200, auto)).ultimateMode == auto);
        Check("merge: the newer side's mode wins (local newer)", ProgressMerge.Merge(Side(300, pull), Side(200, auto)).ultimateMode == pull);
        Check("merge: local wins a tie, like START WORLD", ProgressMerge.Merge(Side(200, pull), Side(200, auto)).ultimateMode == pull);
        Check("merge: a newer save from before 1.3.0 (no mode) never erases the older side's", ProgressMerge.Merge(Side(100, pull), Side(200, 0)).ultimateMode == pull &&
              ProgressMerge.Merge(Side(300, 0), Side(200, auto)).ultimateMode == auto);
        Check("merge: neither side has one -> none", ProgressMerge.Merge(Side(100, 0), Side(200, 0)).ultimateMode == 0);
        Check("the rule, pure", UltimateSettings.MergeSync(pull, auto) == pull && UltimateSettings.MergeSync(0, auto) == auto && UltimateSettings.MergeSync(0, 0) == 0);
        WipeSetting();
    }

    // ---- the ship rig ----------------------------------------------------------------------------------------------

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
        score.pauseCounter = 0;   // (no pauses in hand: the world runs without a finger, as in the other weapon suites)
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
        moveBackGround.speed = .2f;
        Time.timeScale = 1f;
        BossEncounter.ResetRun();
    }

    static ShipPowerController Ship(int id)
    {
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

    static void Teardown(ShipPowerController c)
    {
        if (c == null) return;
        if (c.Runner != null) c.Runner.StopAll();
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        AttackPool.StopAll();
    }

    static readonly Vector2 Rest = new Vector2(540f, 1200f);

    // `seconds` of flight with the finger held still at `at`.
    static void Hold(ShipPowerController c, float seconds, Vector2 at)
    {
        for (float t = 0f; t < seconds - 1e-5f; t += Dt) { c.FeedFinger(true, at, Dt); c.Step(Dt); c.Indicator.Step(Dt, Dt); c.Wing.Step(Dt); }
    }

    // A steady hand, then one pull of `mm` millimetres straight down in `seconds`, then steady again for `after`.
    static void PullFinger(ShipPowerController c, float mm, float seconds, float after = .2f)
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
            c.Wing.Step(Dt);
        }
        Hold(c, after, at);
    }

    // The countdown run out: `charges` more are earned, one after the other.
    static void Charge(ShipPowerController c, int charges = 1)
    {
        for (int i = 0; i < charges; i++) { c.Arm(.2f); Hold(c, .3f, Rest); }
    }

    // ---- 3. AUTO is unchanged --------------------------------------------------------------------------------------

    static void AutoUnchanged()
    {
        FreshScene();
        UltimateSettings.Forced = UltimateMode.Auto;
        var c = Ship(4);
        Check("AUTO: the controller is not manual", !c.Manual && c.Banked == 0);
        c.Arm(1f);
        Hold(c, .9f, Rest);
        Check("AUTO: 0.1 s before zero nothing has fired", c.UltimatesFired == 0 && c.Runner.FireCount == 0);
        Hold(c, .2f, Rest);
        Check("AUTO: at zero the ultimate fires itself, once, with its release (as before 1.3.0)",
              c.UltimatesFired == 1 && c.Runner.FireCount == 1 && c.Indicator.ReleaseCount == 1);
        Check("AUTO: nothing banks, the countdown is rerolled and running (" + c.SecondsLeft.ToString("0.0") + " s)",
              c.Banked == 0 && c.BanksEarned == 0 && c.SecondsLeft > 5f);
        Check("AUTO: nothing loaded under the wings", !c.Wing.Shown);
        c.Runner.StopAll();
        PullFinger(c, 30f, .09f);
        Check("AUTO: a pull is nothing (the detector is not even fed)", c.PullsSeen == 0 && c.PullsFired == 0 && c.UltimatesFired == 1);
        c.Arm(.2f);
        Hold(c, .3f, Rest);
        Check("AUTO: and it keeps firing itself, charge after charge", c.UltimatesFired == 2 && c.Banked == 0);
        Teardown(c);

        // the flag off: AUTO whatever the setting says
        FreshScene();
        UltimateSettings.Forced = UltimateMode.PullBack;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        FeatureFlags.Set(FeatureFlags.PullbackUltimate, false);
        c = Ship(4);
        c.Arm(.2f);
        Hold(c, .3f, Rest);
        Check("flag pullback_ultimate OFF, setting PULL BACK: the ultimate fires itself (AUTO), nothing banks, no pips",
              !UltimateSettings.Available && !c.Manual && c.UltimatesFired == 1 && c.Banked == 0 && !c.Wing.Shown);
        FeatureFlags.Set(FeatureFlags.PullbackUltimate, true);
        c.Runner.StopAll();
        c.Arm(.2f);
        Hold(c, .3f, Rest);
        Check("flag back ON: the next charge is held", c.Manual && c.UltimatesFired == 1 && c.Banked == 1);
        // ... and off again with a charge held: it goes off as AUTO does
        FeatureFlags.Set(FeatureFlags.PullbackUltimate, false);
        Hold(c, .05f, Rest);
        Check("flag OFF with a charge held: it fires on the next running frame, the bank is empty", c.UltimatesFired == 2 && c.Banked == 0);
        FeatureFlags.ClearForTests();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Teardown(c);
    }

    // ---- 4. PULL BACK: the bank and the trigger -------------------------------------------------------------------

    static void Banking()
    {
        FreshScene();
        UltimateSettings.Forced = UltimateMode.PullBack;
        var c = Ship(4);
        Check("PULL BACK: the controller is manual, nothing held yet", c.Manual && c.Banked == 0 && UltimateSettings.MaxBank == 2);

        PullFinger(c, 30f, .09f);
        Check("a pull with nothing charged is seen (" + c.PullsSeen + ") and does nothing", c.PullsSeen == 1 && c.PullsFired == 0 && c.UltimatesFired == 0 && c.Runner.FireCount == 0);
        Charge(c);
        Check("... and is not kept for the charge that arrives a moment later", c.Banked == 1 && c.UltimatesFired == 0);

        Check("the countdown ran out: the charge is HELD, not fired (banked " + c.Banked + ", fired " + c.UltimatesFired + ")",
              c.Banked == 1 && c.BanksEarned == 1 && c.UltimatesFired == 0 && c.Runner.FireCount == 0 && c.Indicator.ReleaseCount == 0);
        Check("... and the countdown is rerolled and running for the second (" + c.SecondsLeft.ToString("0.0") + " s)", c.SecondsLeft > 5f && !c.BankFull);
        float left = c.SecondsLeft;
        Hold(c, .5f, Rest);
        Check("it ticks while one charge is held", c.SecondsLeft < left - .4f);

        Charge(c);
        Check("a second charge banks: 2 held, the bank is full", c.Banked == 2 && c.BankFull && c.BanksEarned == 2 && c.UltimatesFired == 0);
        left = c.SecondsLeft;
        Hold(c, 2f, Rest);
        Check("BANKING CAPS AT 2: the countdown waits while both are held (" + left.ToString("0.00") + " -> " + c.SecondsLeft.ToString("0.00") + " s), nothing fires",
              Mathf.Approximately(c.SecondsLeft, left) && c.Banked == 2 && c.UltimatesFired == 0);
        c.ReduceTimer(999f);
        Hold(c, .2f, Rest);
        Check("... a pickup's cut cannot push a third in (still 2, " + c.BanksEarned + " earned)", c.Banked == 2 && c.BanksEarned == 2 && Mathf.Approximately(c.SecondsLeft, left));
        Check("... and a capacitor atom says so", c.CollectCooldownAtom() == ShipPowerController.BankFullLabel);

        // one pull = one shot
        int seen = c.PullsSeen;
        PullFinger(c, 30f, .09f);
        Check("ONE PULL = ONE SHOT: one of the two fires (held " + c.Banked + ", fired " + c.UltimatesFired + ", runner " + c.Runner.FireCount + ")",
              c.PullsSeen == seen + 1 && c.PullsFired == 1 && c.UltimatesFired == 1 && c.Runner.FireCount == 1 && c.Banked == 1 && c.Indicator.ReleaseCount == 1);
        left = c.SecondsLeft;
        Hold(c, .3f, Rest);
        Check("with one spent the countdown runs again", c.SecondsLeft < left - .2f);
        c.Runner.StopAll();
        PullFinger(c, 25f, .08f);
        Check("a second pull fires the second: 0 held, 2 fired", c.PullsFired == 2 && c.UltimatesFired == 2 && c.Banked == 0);
        c.Runner.StopAll();
        PullFinger(c, 30f, .09f);
        Check("a third pull, nothing held: nothing", c.PullsFired == 2 && c.UltimatesFired == 2 && c.Runner.FireCount == 2);

        // not-pulls never fire a held charge
        Charge(c, 2);
        int fired = c.UltimatesFired;
        PullFinger(c, 30f, .3f);                                     // a slow drift back
        Hold(c, .2f, Rest);
        for (int i = 0; i < 40; i++)                                 // a zig-zag side to side, 24 mm legs
        {
            Vector2 at = Rest + Vector2.right * ((i / 6) % 2 == 0 ? 1f : -1f) * (24f / PullBackInput.MmPerPixel) * PullBackDetectorTest.Ease((i % 6) / 6f);
            c.FeedFinger(true, at, Dt); c.Step(Dt);
        }
        Hold(c, .2f, Rest);
        float up = 30f / PullBackInput.MmPerPixel;
        for (int i = 1; i <= 6; i++) { c.FeedFinger(true, Rest + Vector2.up * up * PullBackDetectorTest.Ease(i / 6f), Dt); c.Step(Dt); }   // a fast push UP
        Hold(c, .2f, Rest);
        Check("with 2 held: a slow drift back, a zig-zag and a fast push up fire nothing", c.UltimatesFired == fired && c.Banked == 2);
        Teardown(c);
    }

    static bool Fires(ShipPowerController c, int total)
    {
        PullFinger(c, 30f, .09f, .4f);
        return c.UltimatesFired == total;
    }

    // A pull right after the last: `before` seconds of a still hand, the pull, then a moment.
    static void QuickPull(ShipPowerController c, float before = .15f)
    {
        Hold(c, before, Rest);
        float px = 30f / PullBackInput.MmPerPixel;
        Vector2 at = Rest;
        for (int i = 1; i <= 6; i++) { at = Rest + Vector2.down * px * PullBackDetectorTest.Ease(i / 6f); c.FeedFinger(true, at, Dt); c.Step(Dt); }
        Hold(c, .03f + ShipPowerController.ChamberSeconds, at);   // (through the munition locking into its slot)
    }

    static void Blocked()
    {
        FreshScene();
        UltimateSettings.Forced = UltimateMode.PullBack;

        // NO COOLDOWN (user, 1.3.0: "you should be able to spam all your shots"). Two charges, two pulls back to back:
        // both fire at once, the second ON TOP of the first, which is still playing (the blowtorch's cone lasts; in edit
        // mode the runner is not stepped, so it stays live).
        var c = Ship(9);
        Check("(the blowtorch: a lasting, ordinary attack)", c.Loadout.attack == ShipAttack.Blowtorch && !c.Loadout.IsTopTier);
        Charge(c, 2);
        QuickPull(c);
        bool first = c.UltimatesFired == 1 && c.Runner.ActiveRuns == 1;
        QuickPull(c);
        Check("two charges, two pulls 0.15 s apart: both fire, the second while the first still plays (fired " + c.UltimatesFired +
              ", live " + c.Runner.ActiveRuns + ", held " + c.Banked + ")", first && c.UltimatesFired == 2 && c.PullsFired == 2 && c.Runner.ActiveRuns == 2 && c.Banked == 0);
        QuickPull(c);
        Check("... a third pull with nothing held does nothing", c.UltimatesFired == 2 && c.Banked == 0);
        Teardown(c);

        // the top tier: a second cinematic stacks on the first and extends the one cinematic state
        FreshScene();
        c = Ship(5);
        Check("(the Ion Lancer: a cinematic attack)", c.Loadout.IsTopTier);
        Charge(c, 2);
        QuickPull(c);
        Check("a cinematic pull starts the cinematic state", c.UltimatesFired == 1 && ShipPowerController.CinematicClearActive && c.Runner.ActiveRuns == 1);
        QuickPull(c);
        Check("a pull during the cinematic fires AT ONCE: a second laser on top, the state held for both (fired " + c.UltimatesFired + ", live " +
              c.Runner.ActiveRuns + ")", c.UltimatesFired == 2 && c.Banked == 0 && c.Runner.ActiveRuns == 2 && c.Runner.CinematicHold &&
              ShipPowerController.CinematicClearActive && !ShipPowerController.CinematicExiting);
        // ... and one fired into the state's closing ease-out calls the ease-out off
        const System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        c.Runner.StopAll();
        Charge(c, 1);
        typeof(ShipPowerController).GetMethod("BeginExit", inst).Invoke(c, new object[] { false });
        bool easing = ShipPowerController.CinematicExiting;
        QuickPull(c);
        Check("a pull during the cinematic's ease-out fires at once and the state holds again for it", easing && c.UltimatesFired == 3 &&
              ShipPowerController.CinematicClearActive && !ShipPowerController.CinematicExiting && c.Runner.CinematicHold);
        // the runner plays them through and the state ends as ever
        for (int i = 0; i < 600 && c.Runner.ActiveRuns > 0; i++) c.Runner.Step(Dt);
        typeof(ShipPowerController).GetField("launchesDone", inst).SetValue(c, true);
        typeof(ShipPowerController).GetField("holdUntil", inst).SetValue(c, PauseClock.Now - 1f);
        Hold(c, Dt, Rest);
        typeof(ShipPowerController).GetField("exitStartedAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, PauseClock.Now - 1f);
        Hold(c, Dt, Rest);
        Check("... and once they have played, the cinematic state ends", c.Runner.ActiveRuns == 0 && !ShipPowerController.CinematicClearActive);
        Teardown(c);
        Check("room for every warhead that can be up at once (two pulled nukes, a free one, a premium volley): " + ShipAttackRunner.MaxWarheads,
              ShipAttackRunner.MaxWarheads >= 2 * 2 + 2 + 5);
        string src = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/ShipPowerController.cs"));
        Check("nothing playing holds the trigger: TryPullFire asks neither runner.ActiveRuns nor CinematicClearActive",
              !src.Contains("if (runner.ActiveRuns > 0) return false;") && !src.Contains("if (CinematicClearActive) return false;"));

        // a pull while the world is stopped for a moment (a hint's self-pause): kept, and fired as it runs again
        FreshScene();
        c = Ship(4);
        Charge(c, 1);
        Time.timeScale = 0f;
        PullFinger(c, 30f, .09f, 0f);
        Check("a pull with the world stopped does not fire (seen " + c.PullsSeen + ", fired " + c.PullsFired + ")", c.PullsSeen == 1 && c.PullsFired == 0 && c.Banked == 1);
        Time.timeScale = 1f;
        Hold(c, 2f * Dt + ShipPowerController.ChamberSeconds + Dt, Rest);   // (the world runs: it fires, through its chamber)
        Check("... it is kept (" + ShipPowerController.PullBufferSeconds + " s) and fires the moment the world runs", c.PullsFired == 1 && c.UltimatesFired == 1 && c.Banked == 0);

        // ... but not for longer than the buffer
        Charge(c, 1);
        Time.timeScale = 0f;
        PullFinger(c, 30f, .09f, ShipPowerController.PullBufferSeconds + .15f);
        int fired = c.UltimatesFired;
        Time.timeScale = 1f;
        Hold(c, .2f, Rest);
        Check("a pull kept longer than the buffer is dropped: the charge stays held", c.PullsSeen == 2 && c.UltimatesFired == fired && c.Banked == 1);

        // the world stopped (the finger up with pauses in hand): nothing fires, the pull is not even tracked
        score.pauseCounter = 3;
        TouchInput.PressedOverride = () => false;
        int seen = c.PullsSeen;
        for (int i = 0; i < 30; i++) { c.FeedFinger(false, Rest + Vector2.down * i * 40f, Dt); c.Step(Dt); }
        Check("a finger in the air is nobody's pull (paused)", c.PullsSeen == seen && c.UltimatesFired == fired && c.Banked == 1);
        TouchInput.PressedOverride = null;
        score.pauseCounter = 0;

        // dead
        buttonClicks.playerDied = true;
        PullFinger(c, 30f, .09f, ShipPowerController.PullBufferSeconds + .1f);
        Check("a dead ship fires nothing", c.UltimatesFired == fired && c.Banked == 1);
        buttonClicks.playerDied = false;
        Hold(c, .2f, Rest);
        Check("... and the pull made while dead is long forgotten", c.UltimatesFired == fired && c.Banked == 1);

        Check("TryPullFire refuses a world transition and a stopped world, and takes a running one",
              !c.TryPullFire(true, true) && !c.TryPullFire(false, false) && c.Banked == 1 && c.TryPullFire(true, false) && c.Banked == 0);
        Check("... and has nothing to fire with nothing held", !c.TryPullFire(true, false));
        Teardown(c);

        // a free shot (the red atom) is not held up by a banked charge
        FreshScene();
        c = Ship(4);
        Charge(c, 2);
        Check("a held charge does not block the red atom's free shot", !c.FreeShotBlocked);
        Teardown(c);
    }

    // ---- 5. the indicator ------------------------------------------------------------------------------------------

    static void Indicator()
    {
        Check("wing levels, pure: 0 held builds the left wing, 1 held loads it and builds the right, 2 held loads both",
              WingAmmo.LevelFor(0, 0, 0f) == 0 && WingAmmo.LevelFor(0, 0, .5f) == 2 && WingAmmo.LevelFor(0, 0, .99f) == 3 &&
              WingAmmo.LevelFor(1, 0, .9f) == 0 && WingAmmo.LevelFor(0, 1, 0f) == WingAmmo.Steps &&
              WingAmmo.LevelFor(1, 1, .5f) == 2 && WingAmmo.LevelFor(0, 2, 0f) == WingAmmo.Steps &&
              WingAmmo.LevelFor(1, 2, 0f) == WingAmmo.Steps);
        Check("a pull spends the outer loaded wing: the right with two held, the left with one, none with none",
              WingAmmo.LaunchSlot(2) == WingHardpoints.Right && WingAmmo.LaunchSlot(1) == WingHardpoints.Left && WingAmmo.LaunchSlot(0) == -1);

        FreshScene();
        UltimateSettings.Forced = UltimateMode.PullBack;
        var c = Ship(4);
        var ind = c.Indicator;
        var wing = c.Wing;
        c.Arm(10f);
        Hold(c, 5.2f, Rest);
        Check("PULL BACK, half charged: a munition under each wing, the left half built (" + wing.Level(0) + "), the right empty",
              wing.Shown && wing.Ammo(0).enabled && wing.Ammo(1).enabled && wing.Level(0) == 2 && wing.Level(1) == 0 && !ind.Ready &&
              !wing.GlowRing(0).enabled && !wing.GlowRing(1).enabled);
        Check("... the left one left of the ship, the right one right of it, level with each other",
              wing.Ammo(0).transform.position.x < c.transform.position.x && wing.Ammo(1).transform.position.x > c.transform.position.x &&
              Mathf.Approximately(wing.Ammo(0).transform.position.y, wing.Ammo(1).transform.position.y));
        Check("... no diamond pips any more (user: not a good enough indicator)", c.GetComponentsInChildren<Transform>(true).All(t => !t.name.StartsWith("~ChargePip")));
        Check("... and no loader drawn at the nose (user: less bloat round the ship)", !ind.View.GetComponent<SpriteRenderer>().enabled);
        Charge(c);
        Hold(c, .1f, Rest);
        Check("one held: the left wing is loaded and glowing, the indicator builds the next charge (user: no holding look)",
              wing.Loaded(0) && wing.GlowRing(0).enabled && !wing.Loaded(1) && !ind.Ready && ind.BankFlashCount == 1 && wing.LoadPops == 1 && ind.ReleaseCount == 0);
        var ready = new HashSet<Sprite>();
        for (int i = 0; i < WeaponArt.ReadyFrames; i++) ready.Add(WeaponArt.Ready(4, i));
        Check("... (a charge drawing near empty, not the ready loop)", !ready.Contains(ind.CurrentSprite) && ind.CurrentSprite == WeaponArt.Charge(4, ind.ChargeFrame) && ind.ChargeFrame <= 2);
        c.Arm(10f);
        Hold(c, 7.6f, Rest);
        int frameAt3q = ind.ChargeFrame;
        Check("one held, the next three quarters built: left loaded + right level 3 (" + wing.Level(1) + "), the drawing three quarters built (" + frameAt3q + ")",
              wing.Level(0) == 4 && wing.Level(1) == 3 && !ind.Ready && frameAt3q >= 8);
        Charge(c);
        Hold(c, .1f, Rest);
        Check("two held: both wings loaded and glowing, two load pops", wing.Loaded(0) && wing.Loaded(1) && wing.GlowRing(1).enabled &&
              ind.BankFlashCount == 2 && wing.LoadPops == 2 && c.Banked == 2);
        Check("... a full bank holds the ready loop (nothing more can charge)", ind.Ready && ready.Contains(ind.CurrentSprite));
        PullFinger(c, 30f, .09f, ShipPowerController.ChamberSeconds + .03f);
        Check("a pull: the right wing's munition chambers and locks, the trigger effect plays, the ultimate fires, one charge is spent",
              ind.ReleaseCount == 1 && ind.Releasing && c.Banked == 1 && wing.Launches == 1 && wing.Fx.Plays == 1 && !wing.Loaded(1) && wing.Loaded(0));
        Check("... the trigger names the ultimate", wing.Fx.LastWord == c.Loadout.attackName + "!");
        Hold(c, ChargeIndicator.ReleaseSeconds + .2f, Rest);
        Check("... and with one still held it goes back to building the next charge, left wing still loaded", !ind.Releasing && !ind.Ready && wing.Level(0) == 4 && wing.Level(1) < 4);
        Hold(c, 1f, Rest);
        Check("... the trigger effect is over and all of it is hidden again", !wing.Fx.Playing && !wing.Fx.Munition.enabled && !wing.Fx.Ring.enabled && !wing.Fx.Line(0).enabled);
        c.Runner.StopAll();
        Teardown(c);
    }

    // ---- 6. the hints ----------------------------------------------------------------------------------------------

    static void HintRule()
    {
        var shown = new List<int>();
        int shows = 0, skipped = 0;
        for (int charge = 1; charge <= 30; charge++)
        {
            if (PullBackHint.ShowsOn(shows, skipped, 0)) { shown.Add(charge); shows++; skipped = 0; }
            else skipped++;
        }
        Check("once per save, pure (2026-12-14; it was charges 1, 3, 6 and 11): with no pull ever, the chip shows on charge " + string.Join(", ", shown) + " and never again",
              PullBackHint.MaxShows == 1 && shown.Count == 1 && shown[0] == 1);
        Check("one pull and it never shows (they have it); none and it does",
              PullBackHint.MasteredPulls == 1 && !PullBackHint.ShowsOn(0, 0, 1) && PullBackHint.DoneFor(0, 1) && PullBackHint.ShowsOn(0, 0, 0));
        Check("the line", FirstTimeHints.Plain(FirstTimeHints.Def(HintId.PullBack).line) == "PULL BACK TO FIRE");

        // who each hint is for
        WipeSetting();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        UltimateSettings.Forced = UltimateMode.PullBack;
        Check("PULL BACK pilot: the pull-back hint applies, the offer does not", FirstTimeHints.Applies(HintId.PullBack) && !FirstTimeHints.Applies(HintId.PullBackOffer));
        UltimateSettings.Forced = null;
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
        foreach (string k in UltimateSettings.AllKeys) PlayerPrefs.DeleteKey(k);
        UltimateSettings.Reload();
        UltimateSettings.Resolve();   // (a new pilot: nothing is owed)
        UltimateSettings.Forced = UltimateMode.Auto;
        Check("AUTO pilot with nothing owed: neither applies (and neither keeps a run's hint runner alive)",
              !FirstTimeHints.Applies(HintId.PullBack) && !FirstTimeHints.Applies(HintId.PullBackOffer));
        foreach (var h in FirstTimeHints.Table) if (h.id != HintId.PullBack && h.id != HintId.PullBackOffer) FirstTimeHints.MarkSeen(h.id);
        Check("... so with the other eleven seen, all are seen", FirstTimeHints.AllSeen);
        UltimateSettings.Forced = UltimateMode.PullBack;
        Check("... while a PULL BACK pilot still has the pull-back hint to come", !FirstTimeHints.AllSeen);
        PlayerPrefs.SetInt(PullBackHint.ShowsKey, 2);
        FirstTimeHints.ResetAll();
        Check("a new save (ResetAll, the Season 2 restart) clears its counters too", PullBackHint.Shows == 0 && PullBackHint.Skipped == 0 && PullBackHint.Pulls == 0);
        Check("... and they ride the cloud save with the hint bits", ProgressSnapshot.CounterKeys().Contains(PullBackHint.ShowsKey) &&
              ProgressSnapshot.CounterKeys().Contains(PullBackHint.PullsKey) && ProgressSnapshot.CounterKeys().Contains(FirstTimeHints.KeyOf(HintId.PullBack)));
        // the cold open's pull is a pull: a pilot who just passed lesson two is not taught it again in the run
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        PullBackHint.Reset();
        UltimateSettings.OnTutorialPull();
        Check("the cold open's pull counts: the in-run PULL BACK TO FIRE chip is done before it ever shows",
              PullBackHint.Pulls == 1 && PullBackHint.Done && FirstTimeHints.Seen(HintId.PullBack) && !PullBackHint.OnCharged());
        UltimateSettings.Forced = null;
        WipeSetting();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
    }

    static float now;

    static FirstTimeHintsRunner NewRunner()
    {
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        now = 100f;
        runner.Now = () => now;
        runner.Paused = () => false;
        runner.WorldRunning = () => true;
        runner.Scripted = () => false;
        runner.Covered = () => false;
        IntroAudio.Reset();
        ColdOpenAudio.Reset();
        return runner;
    }

    static void Tick(FirstTimeHintsRunner runner, float seconds)
    {
        for (float t = 0f; t < seconds; t += 1f / 30f) { now += 1f / 30f; runner.Tick(now, true, new Vector2(100f, 10f)); }
    }

    static void HintLive()
    {
        // ---- PULL BACK TO FIRE, once, on a live controller
        FreshScene();
        WipeSetting();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        UltimateSettings.Forced = UltimateMode.PullBack;
        var c = Ship(4);
        var runner = NewRunner();
        runner.WatchUltimate();
        Check("nothing charged: no chip", !runner.Showing);
        var shownOn = new List<int>();
        for (int charge = 1; charge <= 14; charge++)
        {
            c.SetBanked(0);
            Charge(c);
            runner.WatchUltimate();
            Tick(runner, .1f);
            if (runner.Showing && runner.Shown == HintId.PullBack)
            {
                if (charge == 1)
                    Check("the first charge held brings the chip: \"" + FirstTimeHints.Plain(FirstTimeHints.Def(runner.Shown).line) + "\" (emphasis on PULL BACK)",
                          runner.ShownLine.Contains("PULL BACK") && runner.ShownLine.Contains("TO FIRE") && runner.ShownLine.Contains("<color="));
                shownOn.Add(charge);
                runner.Dismiss();
            }
            Tick(runner, .1f);
        }
        Check("in a run it shows on charge " + string.Join(", ", shownOn) + " (the first) and then never", shownOn.Count == 1 && shownOn[0] == 1);
        Check("... counted (" + PullBackHint.Shows + " shows), and only then is its save bit set", PullBackHint.Shows == PullBackHint.MaxShows && FirstTimeHints.Seen(HintId.PullBack));
        Teardown(c);

        // ---- a pilot who pulled in the cold open: they have it, no chip
        FreshScene();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        UltimateSettings.OnTutorialPull();
        c = Ship(4);
        runner = NewRunner();
        runner.WatchUltimate();
        bool any = false;
        for (int i = 0; i < 6; i++) { c.SetBanked(0); Charge(c); runner.WatchUltimate(); Tick(runner, .1f); any |= runner.Showing; if (runner.Showing) runner.Dismiss(); }
        Check("after the cold open's pull, six charges in the run bring no chip (" + PullBackHint.Shows + " shows)", !any && PullBackHint.Shows == 0 && FirstTimeHints.Seen(HintId.PullBack));
        Teardown(c);

        // ---- the chip seen, then a pull: still never again
        FreshScene();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        c = Ship(4);
        runner = NewRunner();
        runner.WatchUltimate();
        Charge(c);
        runner.WatchUltimate();
        Tick(runner, .1f);
        bool first = runner.Showing && runner.Shown == HintId.PullBack;
        runner.Dismiss();
        PullFinger(c, 30f, .09f);
        c.Runner.StopAll();
        runner.WatchUltimate();
        Tick(runner, .1f);
        int showsBefore = PullBackHint.Shows;
        for (int i = 0; i < 8; i++) { c.SetBanked(0); Charge(c); runner.WatchUltimate(); Tick(runner, .1f); if (runner.Showing) runner.Dismiss(); }
        Check("the chip showed on the first charge, the pilot pulled, and it never shows again (" + PullBackHint.Shows + " shows), its bit set",
              first && c.PullsFired == 1 && PullBackHint.Shows == showsBefore && showsBefore == 1 && PullBackHint.Done && FirstTimeHints.Seen(HintId.PullBack));
        // a new run on the same save (Replay after a death): nothing
        var again = NewRunner();
        again.WatchUltimate();
        c.SetBanked(0); Charge(c); again.WatchUltimate(); Tick(again, .1f);
        Check("... nor in the next run (Replay)", !again.Showing && PullBackHint.Shows == 1);
        Teardown(c);

        // ---- the existing pilot's offer: AUTO, once, when their ultimate goes off
        FreshScene();
        WipeSetting();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        Check("an existing pilot: AUTO, the offer owed and applying", UltimateSettings.Mode == UltimateMode.Auto && UltimateSettings.OfferDue && FirstTimeHints.Applies(HintId.PullBackOffer));
        c = Ship(4);
        runner = NewRunner();
        runner.WatchUltimate();
        Tick(runner, .1f);
        Check("nothing until their ultimate fires", !runner.Showing);
        c.Arm(.2f);
        Hold(c, .3f, Rest);
        runner.WatchUltimate();
        Tick(runner, .1f);
        Check("the ultimate fires itself: the offer chip (\"" + FirstTimeHints.Plain(FirstTimeHints.Def(HintId.PullBackOffer).line) + "\")",
              c.UltimatesFired == 1 && runner.Showing && runner.Shown == HintId.PullBackOffer && runner.ShownLine.Contains("pull back") && runner.ShownLine.Contains("Options"));
        Check("... once: its bit is set, nothing is owed any more, the mode is still AUTO",
              FirstTimeHints.Seen(HintId.PullBackOffer) && !UltimateSettings.OfferDue && UltimateSettings.Mode == UltimateMode.Auto);
        runner.Dismiss();
        c.Runner.StopAll();
        c.Arm(.2f);
        Hold(c, .3f, Rest);
        runner.WatchUltimate();
        Tick(runner, .1f);
        Check("the next ultimate brings no chip", c.UltimatesFired == 2 && !runner.Showing);
        Teardown(c);
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        FirstTimeHints.Runner = null;
        WipeSetting();
        PullBackHint.Reset();
        foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
    }

    // ---- 7. the cold open, pure --------------------------------------------------------------------------------------

    const float SimDt = 1f / 120f;
    const float HalfW = 2.85f, HalfH = 6.175f;
    const float U = HalfW * 2f / ColdOpenSim.MockW;

    static ColdOpenSim NewSim(bool lesson, List<ColdOpenSim.Cue> cues)
    {
        var sim = new ColdOpenSim { pullLesson = lesson };
        if (cues != null) sim.Raise = cues.Add;
        sim.Begin(HalfW, HalfH, U);
        return sim;
    }

    static void RunSim(ColdOpenSim sim, float seconds) { for (float t = 0f; t < seconds - 1e-5f; t += SimDt) sim.Advance(SimDt); }

    // Lesson one, played: HOLD, the curtain, let go, the blink past it. Returns the finger (down).
    static Vector2 PastTheCurtain(ColdOpenSim sim)
    {
        RunSim(sim, ColdOpenSim.BarsDropSeconds + .05f);
        Vector2 finger = sim.ship - sim.Perch;
        sim.Press(finger);
        for (int i = 0; i < 400 && sim.beat == ColdOpenSim.Beat.Hold; i++)
        {
            finger.x += (i < 60 ? 1.5f : 0f) * U;
            sim.Move(finger);
            sim.Advance(SimDt);
        }
        for (int i = 0; i < 4000 && !sim.near; i++) sim.Advance(SimDt);
        sim.Release();
        RunSim(sim, .6f);
        finger = sim.RingPoint;
        sim.Press(finger);
        sim.Advance(SimDt);
        return finger;
    }

    // The held finger moves `mm` straight down (or along `dir`) in `seconds`; returns where it ends.
    static Vector2 Drag(ColdOpenSim sim, Vector2 from, float mm, float seconds, Vector2? dir = null)
    {
        Vector2 d = dir ?? Vector2.down;
        float travel = mm / sim.MmPerUnit;
        int frames = Mathf.Max(1, Mathf.CeilToInt(seconds / SimDt));
        Vector2 at = from;
        for (int i = 1; i <= frames; i++)
        {
            at = from + d * travel * PullBackDetectorTest.Ease(i * SimDt / seconds);
            sim.Move(at);
            sim.Advance(SimDt);
        }
        return at;
    }

    static int Count(List<ColdOpenSim.Cue> cues, ColdOpenSim.Cue cue)
    {
        int n = 0;
        foreach (var c in cues) if (c == cue) n++;
        return n;
    }

    static void TutorialSim()
    {
        // ---- without the lesson: the blink is the pass, as before
        var cues = new List<ColdOpenSim.Cue>();
        var sim = NewSim(false, cues);
        PastTheCurtain(sim);
        Check("lesson off (the flag off): the blink past the curtain IS the pass, straight to PAUSE, as before 1.3.0",
              sim.crossed && sim.passed && sim.beat == ColdOpenSim.Beat.Snap && sim.word == ColdOpenSim.Word.Pause &&
              Count(cues, ColdOpenSim.Cue.Passed) == 1 && Count(cues, ColdOpenSim.Cue.Crossed) == 0 && Count(cues, ColdOpenSim.Cue.PullFire) == 0);
        RunSim(sim, ColdOpenSim.SnapSeconds + .1f);
        Check("... and it finishes in the same 3.2 s", sim.beat == ColdOpenSim.Beat.Done && Count(cues, ColdOpenSim.Cue.Finished) == 1);

        // ---- with it: two lessons
        cues.Clear();
        sim = NewSim(true, cues);
        Vector2 finger = PastTheCurtain(sim);
        Check("lesson on: the blink past the curtain is lesson one done, NOT the pass (crossed, not passed)",
              sim.crossed && !sim.passed && sim.beat == ColdOpenSim.Beat.PullBack && Count(cues, ColdOpenSim.Cue.Crossed) == 1 &&
              Count(cues, ColdOpenSim.Cue.Shatter) == 1 && Count(cues, ColdOpenSim.Cue.Passed) == 0);
        Check("PULL BACK lights, the boss stays, the ultimate starts charging",
              sim.word == ColdOpenSim.Word.PullBack && sim.SignVisible && ColdOpenSim.Text(sim.word) == "PULL BACK" && sim.BossAlpha01 == 1f &&
              sim.charge01 < .1f && sim.SubLine == ColdOpenSim.PullChargingSub && !sim.PullDemoOn);

        // a real pull BEFORE the charge is full: nothing
        RunSim(sim, .15f);
        Vector2 low = Drag(sim, finger, 30f, .09f);
        Check("a real pull before the ultimate is charged fires nothing (charge " + sim.charge01.ToString("0.00") + ")",
              !sim.passed && !sim.pullFired && sim.beat == ColdOpenSim.Beat.PullBack && sim.Detector.Pulls == 1 && !sim.charged);
        finger = Drag(sim, low, 30f, .5f, Vector2.up);
        RunSim(sim, ColdOpenSim.ChargeSeconds + .2f);
        Check(ColdOpenSim.ChargeSeconds + " s on it is charged: one cue, the demonstration plays, the line says what to do",
              sim.charged && Count(cues, ColdOpenSim.Cue.Charged) == 1 && sim.PullDemoOn && sim.SubLine == ColdOpenSim.PullSub);

        // the demonstration's loop
        float kMax = 0f, aMax = 0f; bool rests = false;
        for (float t = 0f; t < ColdOpenSim.PullLoopSeconds; t += SimDt)
        {
            sim.Advance(SimDt);
            kMax = Mathf.Max(kMax, sim.PullDemoK); aMax = Mathf.Max(aMax, sim.PullDemoAlpha);
            rests |= sim.PullDemoK == 0f && sim.PullDemoAlpha > .9f;
        }
        Check("the demonstration loops: it holds on the ship, drags all the way down, and fades", rests && kMax > .99f && aMax > .99f);

        // waiting does not pass it; neither do things that are not a pull
        RunSim(sim, 4f);
        Check("waiting 4 s does not pass it", !sim.passed && sim.beat == ColdOpenSim.Beat.PullBack);
        low = Drag(sim, finger, 30f, .25f);
        RunSim(sim, .2f);
        Check("a slow drag back does not pass it, and is coached: \"" + sim.SubLine + "\"",
              !sim.passed && sim.beat == ColdOpenSim.Beat.PullBack && sim.pullMisses == 1 && sim.SubLine == ColdOpenSim.CoachFaster);
        finger = Drag(sim, low, 30f, .5f, Vector2.up);
        RunSim(sim, ColdOpenSim.CoachSeconds + .2f);
        Check("the coaching line goes back to the instruction after " + ColdOpenSim.CoachSeconds + " s", sim.SubLine == ColdOpenSim.PullSub);
        Vector2 side = Drag(sim, finger, 30f, .08f, Vector2.right);
        RunSim(sim, .2f);
        finger = Drag(sim, side, 30f, .4f, Vector2.left);
        Vector2 high = Drag(sim, finger, 20f, .07f, Vector2.up);
        RunSim(sim, .2f);
        finger = Drag(sim, high, 20f, .5f, Vector2.down);
        RunSim(sim, .3f);
        Check("a fast sideways swipe and a fast push up do not pass it", !sim.passed && sim.beat == ColdOpenSim.Beat.PullBack);

        // letting go pauses (the game's own rule), and a press resumes: still not passed
        sim.Release();
        RunSim(sim, .3f);
        Check("letting go is a pause here too (frozen), and the slingshot keeps showing HOW to pull, not a bare ring to tap",
              sim.frozen && !sim.RingOn && sim.PullDemoOn && !sim.passed);
        sim.Press(sim.ship - sim.Perch);
        RunSim(sim, .4f);
        finger = sim.ship - sim.Perch;
        sim.Move(finger);
        RunSim(sim, .3f);
        Check("a press resumes, still lesson two", !sim.frozen && sim.beat == ColdOpenSim.Beat.PullBack && !sim.passed);

        // THE PULL
        Drag(sim, finger, 28f, .09f);
        Check("A SUCCESSFUL PULL completes it: the ultimate fires and the tutorial is passed, on the pull's own frames",
              sim.pullFired && sim.passed && sim.beat == ColdOpenSim.Beat.Fire && Count(cues, ColdOpenSim.Cue.PullFire) == 1 && Count(cues, ColdOpenSim.Cue.Passed) == 1);
        Check("... the shot is on screen and the sign is out", sim.Beam01 > 0f && !sim.SignVisible);
        RunSim(sim, ColdOpenSim.BossHitAt + .05f);
        Check("the boss takes the hit (one cue, a flash)", Count(cues, ColdOpenSim.Cue.BossHit) == 1 && sim.BossHit01 > .5f && sim.BossAlpha01 == 1f);
        sim.Release();
        RunSim(sim, ColdOpenSim.FireSeconds);
        Check(ColdOpenSim.FireSeconds + " s later PAUSE lights, as it always did (a finger lifted meanwhile freezes nothing), and the boss leaves",
              sim.beat == ColdOpenSim.Beat.Snap && sim.word == ColdOpenSim.Word.Pause && sim.SubLine == ColdOpenSim.PauseSub && !sim.frozen && sim.BossRise01 > 0f);
        RunSim(sim, ColdOpenSim.SnapSeconds + .1f);
        Check("... the five pips, and done", sim.beat == ColdOpenSim.Beat.Done && sim.pipsLit == ColdOpenSim.Pips && Count(cues, ColdOpenSim.Cue.Finished) == 1 &&
              Count(cues, ColdOpenSim.Cue.Passed) == 1);

        // SKIP is still there in lesson two
        sim = NewSim(true, null);
        PastTheCurtain(sim);
        sim.Skip();
        Check("SKIP in lesson two leaves at once (skipped, not passed by a pull)", sim.beat == ColdOpenSim.Beat.Done && sim.skipped && !sim.pullFired);

        Check("the coaching lines", ColdOpenSim.CoachLine(PullBackDetector.Miss.TooSlow) == ColdOpenSim.CoachFaster &&
              ColdOpenSim.CoachLine(PullBackDetector.Miss.TooShort) == ColdOpenSim.CoachFarther && ColdOpenSim.CoachLine(PullBackDetector.Miss.Sideways) == ColdOpenSim.CoachStraight &&
              ColdOpenSim.CoachLine(PullBackDetector.Miss.NotCalm) == ColdOpenSim.CoachSteady && ColdOpenSim.CoachLine(PullBackDetector.Miss.None) == ColdOpenSim.PullSub);
    }

    // ---- 7a. THE SLINGSHOT (2026-12-13: players kept lifting the finger and tapping again) ------------------------------

    static ColdOpenSim ChargedLesson(List<ColdOpenSim.Cue> cues, out Vector2 finger)
    {
        var sim = NewSim(true, cues);
        finger = PastTheCurtain(sim);
        RunSim(sim, ColdOpenSim.ChargeSeconds + .1f);
        return sim;
    }

    static void SlingshotSim()
    {
        // the demonstration, phase by phase: the ghost fingertip lands and presses, holds, drags straight down on the band,
        // the band snaps (the ghost ship springs home), and it fades
        var sim = ChargedLesson(null, out Vector2 finger);
        float loopStart = Mathf.Ceil(sim.clock / ColdOpenSim.PullLoopSeconds) * ColdOpenSim.PullLoopSeconds;
        RunSim(sim, loopStart - sim.clock + .005f);
        bool landing = sim.PullDemoK == 0f && sim.PullDemoPress < .2f && !sim.PullDemoBand;
        RunSim(sim, ColdOpenSim.PullPressSeconds + .05f);
        bool pressedStill = sim.PullDemoPress >= 1f && sim.PullDemoK == 0f && sim.PullDemoBand;
        RunSim(sim, ColdOpenSim.PullHoldSeconds - ColdOpenSim.PullPressSeconds + ColdOpenSim.PullDragSeconds * .5f - .05f);
        float midK = sim.PullDemoK, midShip = sim.PullDemoShip;
        bool dragging = midK > .2f && midK < .8f && sim.PullDemoPress >= 1f && sim.PullDemoBand && midShip > .2f;
        RunSim(sim, ColdOpenSim.PullDragSeconds * .5f + ColdOpenSim.PullSnapSeconds * .5f);
        bool snapped = sim.PullDemoK > .99f && sim.PullDemoSnap > 0f && sim.PullDemoSnap < 1f && !sim.PullDemoBand;
        RunSim(sim, ColdOpenSim.PullSnapSeconds * .5f + .02f);
        snapped &= sim.PullDemoShip == 0f && sim.PullDemoSnap == 0f;   // home
        RunSim(sim, ColdOpenSim.PullFadeSeconds + .02f);
        Check("the slingshot: a ghost fingertip lands (" + landing + "), presses and holds (" + pressedStill + "), drags down on the band with the ship pulled back (" +
              dragging + ", k " + midK.ToString("0.00") + "), the band snaps and the ship springs home (" + snapped + "), and it fades (" + sim.PullDemoAlpha.ToString("0.00") + ")",
              landing && pressedStill && dragging && snapped && sim.PullDemoAlpha < .05f);
        Check("its drag is a pull that fires: " + ColdOpenSim.PullShowPx + " mock px (" + (ColdOpenSim.PullShowPx * ColdOpenSim.MockScreenMm / ColdOpenSim.MockH).ToString("0.0") +
              " mm on a phone) in " + ColdOpenSim.PullDragSeconds + " s",
              PullBackDetectorTest.Play(new[] { new PullBackDetectorTest.Move(.5f, ColdOpenSim.PullDragSeconds, 0f, -ColdOpenSim.PullShowPx * ColdOpenSim.MockScreenMm / ColdOpenSim.MockH) }, 60) == 1);

        // the live band: a held finger coming down tightens it; steering sideways does not
        Vector2 side = Drag(sim, finger, 12f, .5f, Vector2.right);
        RunSim(sim, .1f);
        float steer = sim.LiveStretch01;
        Drag(sim, side, 14f, .3f);   // a slow drag down: not a pull (it is coached), but the band feels it
        float tight = sim.LiveStretch01;
        Check("the live band: on while the finger is held (" + sim.LiveBandOn + "), slack while steering (" + steer.ToString("0.00") + "), tight as the finger comes down (" + tight.ToString("0.00") + ")",
              sim.LiveBandOn && steer < .05f && tight > .4f && !sim.passed);
        RunSim(sim, 3f);
        Check("... and it slackens again once the finger rests (" + sim.LiveStretch01.ToString("0.00") + ")", sim.LiveStretch01 < .05f);
        sim.Release();
        RunSim(sim, .1f);
        Check("... off with the finger lifted", !sim.LiveBandOn && sim.LiveStretch01 == 0f);

        // TAP-SPAM: quick taps in a row light the stronger hint, once
        Check("a tap is a quick press that hardly moved (pure)", ColdOpenSim.IsTap(.12f, 3f) && !ColdOpenSim.IsTap(.5f, 3f) && !ColdOpenSim.IsTap(.12f, 40f));
        var cues = new List<ColdOpenSim.Cue>();
        sim = ChargedLesson(cues, out finger);
        sim.Release();
        RunSim(sim, .4f);
        Check("one long hold let go is not a tap (taps " + sim.taps + ")", sim.taps == 0 && !sim.tapHelp);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .3f);
        Check("one quick tap: counted, no tap hint yet (the finger is up: the lifted reminder shows)", sim.taps == 1 && !sim.tapHelp && sim.SubLine == ColdOpenSim.CoachLift);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .3f);
        Check("two quick taps in a row: the stronger hint lights (one cue), the line says \"" + sim.SubLine + "\"",
              sim.tapHelp && Count(cues, ColdOpenSim.Cue.TapHelp) == 1 && sim.SubLine == ColdOpenSim.CoachNoTap && sim.TapHelp01 > .99f && sim.PullDemoOn);
        for (int i = 0; i < 3; i++) { sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .2f); }
        Check("more taps: still lit, still one cue", sim.tapHelp && Count(cues, ColdOpenSim.Cue.TapHelp) == 1 && !sim.passed);
        sim.Press(finger);
        RunSim(sim, .6f);
        Vector2 low = Drag(sim, finger, 30f, .25f);   // a held stroke, too slow: an attempt
        RunSim(sim, .2f);
        Check("a held stroke (an attempt) puts the hint out: the hint did its job (\"" + sim.SubLine + "\")", !sim.tapHelp && sim.TapHelp01 == 0f && sim.SubLine == ColdOpenSim.CoachFaster);
        finger = Drag(sim, low, 30f, .5f, Vector2.up);
        RunSim(sim, .8f);
        Drag(sim, finger, 28f, .09f);
        Check("... and the pull still fires it", sim.pullFired && sim.passed);

        // LIFTED: the finger off the glass in lesson two reminds the pilot to put it back and pull (user, 2026-12-13)
        sim = ChargedLesson(null, out finger);
        Check("lifted: no reminder while the finger is held", !sim.LiftReminderOn && sim.SubLine == ColdOpenSim.PullSub && sim.LiftPulse01 == 0f);
        sim.Release();
        Check("lifted: the reminder is up the moment the finger leaves (\"" + sim.SubLine + "\"), the world frozen",
              sim.LiftReminderOn && sim.SubLine == ColdOpenSim.CoachLift && sim.frozen && sim.PullDemoOn);
        float pulseLo = 1f, pulseHi = 0f;
        for (float t = 0f; t < 1.5f / ColdOpenSim.LiftPulseHz; t += SimDt)
        {
            sim.Advance(SimDt);
            pulseLo = Mathf.Min(pulseLo, sim.LiftPulse01); pulseHi = Mathf.Max(pulseHi, sim.LiftPulse01);
        }
        Check("lifted: it pulses gently (" + pulseLo.ToString("0.00") + " .. " + pulseHi.ToString("0.00") + "), and stays while the finger is up",
              pulseLo < .05f && pulseHi > .95f && sim.SubLine == ColdOpenSim.CoachLift);
        RunSim(sim, 5f);
        Check("lifted: still there after a long wait", sim.LiftReminderOn && sim.SubLine == ColdOpenSim.CoachLift && !sim.passed);
        sim.Press(finger);
        Check("lifted: the finger back clears it at once (\"" + sim.SubLine + "\")", !sim.LiftReminderOn && sim.LiftPulse01 == 0f && sim.SubLine == ColdOpenSim.PullSub);
        RunSim(sim, .3f);
        sim.DismissSign();
        sim.Release();
        Check("lifted: a sign tapped away lights again for the reminder", sim.SignVisible && sim.SubLine == ColdOpenSim.CoachLift);
        RunSim(sim, .3f);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .3f);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .3f);
        Check("lifted, then tap-spam: the tap hint takes over the line (\"" + sim.SubLine + "\"), the pulse rests",
              sim.tapHelp && !sim.pressed && sim.SubLine == ColdOpenSim.CoachNoTap && sim.LiftPulse01 == 0f);
        sim.Press(finger);
        RunSim(sim, .8f);
        Drag(sim, finger, 28f, .09f);
        sim.Release();
        Check("lifted after the pull fired: no reminder", sim.pullFired && !sim.LiftReminderOn && sim.SubLine != ColdOpenSim.CoachLift);

        // taps spaced far apart are not spam
        sim = ChargedLesson(null, out finger);
        sim.Release(); RunSim(sim, .4f);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, ColdOpenSim.TapGapSeconds + .5f);
        sim.Press(finger); RunSim(sim, .08f); sim.Release(); RunSim(sim, .2f);
        Check("two taps " + (ColdOpenSim.TapGapSeconds + .5f) + " s apart are not a run (taps " + sim.taps + ")", !sim.tapHelp && sim.taps == 1);
    }

    // ---- 7b. the update's pull-only lesson (TriggerLesson) ------------------------------------------------------------

    static void TriggerLessonRule()
    {
        Check("due, pure: an existing pilot, flag on, not taught, not developer, not a replay",
              TriggerLesson.DueFor(true, false, false, true, false) && !TriggerLesson.DueFor(false, false, false, true, false) &&
              !TriggerLesson.DueFor(true, true, false, true, false) && !TriggerLesson.DueFor(true, false, true, true, false) &&
              !TriggerLesson.DueFor(true, false, false, false, false) && !TriggerLesson.DueFor(true, false, false, true, true));
        var was = TriggerLesson.Override;
        TriggerLesson.Override = null;
        WipeSetting();
        PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        IntroLaunch.Reset();
        Check("an existing pilot after the update: the pull-only lesson is due (the full cold open is not)", TriggerLesson.Due && !ColdOpen.Due);
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
        Check("a new pilot: not this one (the full cold open teaches both lessons)", !TriggerLesson.Due && ColdOpen.Due);
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        Check("developer mode: never due", !TriggerLesson.Due);
        TriggerLesson.MarkDone();
        Check("developer mode: nothing marks it", !TriggerLesson.IsDone);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        TriggerLesson.MarkDone();
        Check("marked: no longer due", TriggerLesson.IsDone && !TriggerLesson.Due);

        // synced like the tutorial flag: a counter merged by the larger value
        Check("the mark is synced (ProgressSnapshot.CounterKeys)", ProgressSnapshot.CounterKeys().Contains(TriggerLesson.DoneKey));
        var snap = ProgressSnapshot.Capture(1000);
        bool carried = false;
        foreach (var c in snap.counters) carried |= c.key == TriggerLesson.DoneKey && c.value == 1;
        Check("... it is in the snapshot", carried);
        var other = ProgressSnapshot.Fresh(2000);
        var merged = ProgressMerge.Merge(other, snap);
        bool mergedDone = false;
        foreach (var c in merged.counters) mergedDone |= c.key == TriggerLesson.DoneKey && c.value == 1;
        Check("... a newer save from another device without it never erases it (OR)", mergedDone);
        PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
        merged.Apply();
        Check("... and a second device that pulls the merged save never plays it", TriggerLesson.IsDone && !TriggerLesson.Due);
        PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
        PlayerPrefs.DeleteKey(DeveloperUnlocks.EnabledKey);
        TriggerLesson.Override = was;
        WipeSetting();
    }

    static ColdOpenSim NewPullOnlySim(List<ColdOpenSim.Cue> cues)
    {
        var sim = new ColdOpenSim { pullOnly = true };
        if (cues != null) sim.Raise = cues.Add;
        sim.Begin(HalfW, HalfH, U);
        return sim;
    }

    static void TriggerLessonSim()
    {
        var cues = new List<ColdOpenSim.Cue>();
        var sim = NewPullOnlySim(cues);
        RunSim(sim, ColdOpenSim.HoldSignAt + .1f);
        Check("pull-only: the bars drop as ever, but no HOLD sign", sim.beat == ColdOpenSim.Beat.BarsDrop && sim.word != ColdOpenSim.Word.Hold);
        for (int i = 0; i < 600 && sim.beat == ColdOpenSim.Beat.BarsDrop; i++) sim.Advance(SimDt);
        float bossIn = sim.BossAlpha01;   // (the first frame of PULL BACK)
        Check("pull-only: straight to PULL BACK after the bars (no HOLD, no curtain, no TAP PAST IT)",
              sim.beat == ColdOpenSim.Beat.PullBack && sim.pullLesson && sim.word == ColdOpenSim.Word.PullBack && !sim.curtainLive &&
              Count(cues, ColdOpenSim.Cue.Crossed) == 0 && Count(cues, ColdOpenSim.Cue.Shatter) == 0 && sim.Shatter01 == 0f);
        RunSim(sim, ColdOpenSim.BossInSeconds + .05f);
        Check("pull-only: the boss fades in rather than popping (" + bossIn.ToString("0.00") + " on the first frame, " + sim.BossAlpha01.ToString("0.00") + " after " + ColdOpenSim.BossInSeconds + " s)",
              bossIn < .5f && sim.BossAlpha01 >= 1f);
        Check("pull-only: the ring shows where to put the finger", sim.RingOn);
        Vector2 finger = sim.ship - sim.Perch;
        sim.Press(finger);
        RunSim(sim, ColdOpenSim.ChargeSeconds + .3f);
        Check("pull-only: the ultimate charges, the demonstration plays, the line says what to do",
              sim.charged && sim.PullDemoOn && sim.SubLine == ColdOpenSim.PullSub && sim.BossAlpha01 == 1f && !sim.passed);
        Drag(sim, finger, 28f, .09f);
        Check("pull-only: a real pull fires it and passes it", sim.pullFired && sim.passed && sim.beat == ColdOpenSim.Beat.Fire &&
              Count(cues, ColdOpenSim.Cue.PullFire) == 1 && Count(cues, ColdOpenSim.Cue.Passed) == 1);
        sim.Release();
        RunSim(sim, ColdOpenSim.FireSeconds + ColdOpenSim.SnapSeconds + .1f);
        Check("pull-only: then PAUSE and the pips, and done", sim.beat == ColdOpenSim.Beat.Done && Count(cues, ColdOpenSim.Cue.Finished) == 1);

        sim = NewPullOnlySim(null);
        RunSim(sim, ColdOpenSim.BarsDropSeconds + .1f);
        sim.Skip();
        Check("pull-only: SKIP still leaves at once (skipped, not passed)", sim.beat == ColdOpenSim.Beat.Done && sim.skipped && !sim.passed);
    }

    // The pull-only lesson, built from TAP TO START for an existing pilot: passing it marks the lesson (not the tutorial,
    // already done) and moves them to PULL BACK; SKIP marks it and keeps AUTO and the one-time chip.
    static void TriggerLessonBuilt()
    {
        int completed = 0, lessons = 0, runLoads = 0;
        ColdOpen.LoadRun = () => runLoads++;
        foreach (bool pass in new[] { true, false })
        {
            EditorSceneLoader.Open("startS4");
            using (var rig = new ScreenFitRig(FitDevice.Find("and-1080x2340-notch"), 2.85f))
            {
                completed = lessons = runLoads = 0;
                WipeSetting();
                PlayerPrefs.SetString(ColdOpen.DoneKey, "true");   // an existing pilot
                PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
                ColdOpen.PullLessonOverride = false;              // (the flag's own lesson two: not this one)
                TriggerLesson.Override = true;
                ColdOpen.PullPassed = UltimateSettings.OnTutorialPull;
                ColdOpen.LessonCompleted = () => { lessons++; TriggerLesson.MarkDone(); };
                IntroLaunch.Reset();
                IntroLaunch.Arm();
                var open = ScreenFitScreens.ColdOpenStage(rig, 0);
                ColdOpen.Completed = () => completed++;
                var intro = Object.FindFirstObjectByType<HomeIntro>();
                var sim = open.Sim;
                Action<float> run = seconds => { for (float t = 0f; t < seconds; t += Dt) { if (intro != null) intro.Step(Dt); open.Step(Dt); } };
                Check("update lesson (" + (pass ? "pass" : "skip") + "): built pull-only, on PULL BACK right after the bars, AUTO until then",
                      open.PullOnly && sim.pullLesson && sim.beat == ColdOpenSim.Beat.PullBack && open.Sign.text == "PULL BACK" &&
                      UltimateSettings.Mode == UltimateMode.Auto && UltimateSettings.OfferDue);
                if (pass)
                {
                    sim.Press(sim.ship - sim.Perch);
                    for (int i = 0; i < 300 && !sim.charged; i++) run(Dt);
                    run(.3f);
                    rig.Sync();
                    Check("update lesson: the prompt is drawn (charge at the nose, the line, no curtain pieces)",
                          open.Charge.enabled && open.Sub.text == ColdOpenSim.PullSub);
                    ScreenFitScreens.ColdOpenPull(open, intro, 28f, .09f);
                    run(.1f);
                    Check("update lesson: the pull passes it: marked once, the tutorial untouched, PULL BACK from now (the offer spent)",
                          sim.passed && lessons == 1 && completed == 0 && TriggerLesson.IsDone && UltimateSettings.Mode == UltimateMode.PullBack && !UltimateSettings.OfferDue);
                    run(ColdOpenSim.FireSeconds + ColdOpenSim.SnapSeconds + ColdOpenHandOff.ExitSeconds + .3f);
                    Check("update lesson: then into the run, once", open.Left && runLoads == 1 && lessons == 1);
                }
                else
                {
                    open.Skip();
                    Check("update lesson: SKIP marks it (never again), keeps AUTO and the one-time chip, never the tutorial's own mark",
                          lessons == 1 && completed == 0 && TriggerLesson.IsDone && UltimateSettings.Mode == UltimateMode.Auto && UltimateSettings.OfferDue);
                }
            }
        }
        // a chosen mode is never overridden by the lesson (the tutorial replay's rule)
        WipeSetting();
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        UltimateSettings.Choose(UltimateMode.Auto);
        UltimateSettings.OnTutorialPull();
        Check("update lesson: a pilot who chose AUTO in Options stays AUTO after passing it", UltimateSettings.Mode == UltimateMode.Auto);
        TriggerLesson.Override = false;
        PlayerPrefs.DeleteKey(TriggerLesson.DoneKey);
        ColdOpenHandOff.Clear();
        TouchInput.EndCarry();
        WipeSetting();
    }

    // ---- 8. the cold open, built ---------------------------------------------------------------------------------

    static void TutorialBuilt()
    {
        int completed = 0, pulled = 0, runLoads = 0;
        ColdOpen.Completed = () => completed++;
        ColdOpen.PullPassed = () => pulled++;
        ColdOpen.LoadRun = () => runLoads++;
        foreach (string device in new[] { "and-1080x2340-notch", "and-480x854" })
        {
            EditorSceneLoader.Open("startS4");
            using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
            {
                completed = pulled = runLoads = 0;
                ColdOpen.PullLessonOverride = true;
                IntroLaunch.Reset();
                IntroLaunch.Arm();
                PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
                var open = ScreenFitScreens.ColdOpenStage(rig, 2);   // (its own no-op Completed while it stages; ours is back after it)
                ColdOpen.Completed = () => completed++;
                var intro = Object.FindFirstObjectByType<HomeIntro>();
                var sim = open.Sim;
                Action<float> run = seconds => { for (float t = 0f; t < seconds; t += Dt) { if (intro != null) intro.Step(Dt); open.Step(Dt); } };
                Check(device + ": built with the lesson, the blink leaves it on PULL BACK, not completed",
                      sim.pullLesson && sim.beat == ColdOpenSim.Beat.PullBack && !sim.passed && completed == 0 && open.Sign.text == "PULL BACK");
                for (int i = 0; i < 300 && !sim.charged; i++) run(Dt);
                // (the demonstration loops on the sim's own clock: step to the middle of a drag, the band out)
                for (int i = 0; i < 400 && !(sim.PullDemoBand && sim.PullDemoK > .3f && sim.PullDemoK < .7f); i++) run(Dt);
                rig.Sync();
                Check(device + ": the prompt is drawn: the ship's charge at its nose, the line under the word (\"" + open.Sub.text + "\")",
                      open.Charge.enabled && open.Charge.sprite != null && open.Charge.transform.position.y > open.Ship.transform.position.y &&
                      open.Sub.text == ColdOpenSim.PullSub);
                bool chevrons = true;
                for (int i = 0; i < ColdOpen.Chevrons * 4; i++) chevrons &= open.Chevron(i).enabled;
                Check(device + ": ... and the slingshot: the ghost fingertip under the ship, its band, the chevrons at both sides of the ship",
                      open.PullRing.enabled && open.PullRing.transform.position.y < open.Ship.transform.position.y && open.Band(0).enabled && open.Band(1).enabled && chevrons &&
                      open.Chevron(0).transform.position.x < open.Ship.transform.position.x && open.Chevron(ColdOpen.Chevrons * 2).transform.position.x > open.Ship.transform.position.x);
                Rect sign = rig.PixelRect(open.SignRect), ship = rig.PixelRect(open.Ship), skip = rig.PixelRect(open.SkipRect);
                Check(device + ": the sign is clear of the ship and of SKIP",
                      !(sign.yMin < ship.yMax && sign.yMax > ship.yMin && sign.xMax > ship.xMin && sign.xMin < ship.xMax) &&
                      !(sign.yMax > skip.yMin && sign.yMin < skip.yMax && sign.xMax > skip.xMin && sign.xMin < skip.xMax));
                // the finger lifted: the line reminds the pilot to put it back, breathing; back on the glass, the instruction again
                sim.Release();
                run(.4f);
                rig.Sync();
                Check(device + ": the finger lifted: the line says \"" + open.Sub.text + "\" and swells (" + open.Sub.rectTransform.localScale.x.ToString("0.000") + ")",
                      open.Sub.text == ColdOpenSim.CoachLift && open.Sub.rectTransform.localScale.x > 1.01f && open.Sign.text == "PULL BACK");
                sim.Press(sim.ship - sim.Perch);
                run(Dt);
                Check(device + ": the finger back: the instruction again, at rest (\"" + open.Sub.text + "\")",
                      open.Sub.text == ColdOpenSim.PullSub && Mathf.Approximately(open.Sub.rectTransform.localScale.x, 1f) && open.Sub.color == ColdOpen.Ink);
                run(3f);
                Check(device + ": three more seconds of holding: still not completed", completed == 0 && !sim.passed);
                ScreenFitScreens.ColdOpenPull(open, intro, 28f, .09f);
                Check(device + ": a real pull of the held finger (28 mm in 0.09 s on this screen: " + sim.MmPerUnit.ToString("0.0") + " mm a unit) fires it",
                      sim.pullFired && sim.passed && pulled == 1);
                Check(device + ": the shot is drawn, from the ship up to the boss", open.Beam.enabled && open.Beam.transform.position.y > open.Ship.transform.position.y);
                run(.1f);
                Check(device + ": the tutorial is marked done only now, " + ColdOpen.PassDeferFrames + " frames after the pull (Completed x" + completed + ")", completed == 1);
                run(ColdOpenSim.FireSeconds + ColdOpenSim.SnapSeconds + ColdOpenHandOff.ExitSeconds + .3f);
                Check(device + ": then PAUSE, the gateway, and the run is asked for once (Completed still x" + completed + ")", open.Left && runLoads == 1 && completed == 1);
            }
        }
        ColdOpen.PullLessonOverride = false;
        ColdOpenHandOff.Clear();
        TouchInput.EndCarry();
    }

    // ---- 9. the Options row ----------------------------------------------------------------------------------------

    static void OptionsRow()
    {
        Check("the row has its own slot in the player's column, last of the switches, a pitch under the sound switches and clear of SHIP PERCH",
              OptionsLayout.SwitchRows[OptionsLayout.SwitchRows.Length - 1] == UltimateOptions.RowName &&
              Mathf.Approximately(OptionsLayout.SoundSwitchY - OptionsLayout.UltimateY, OptionsLayout.RowPitch) &&
              OptionsLayout.UltimateY - UltimateOptions.RowH * .5f - UltimateOptions.HitPad >= OptionsLayout.PerchDirectionY + OptionsLayout.PerchDirectionH * .5f);

        WipeSetting();
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        EditorSceneLoader.Open("leaderboardS3");
        DeveloperUnlocks.TestAvailableOverride = false;
        var go = new GameObject("~UltimateOptions");
        var opt = go.AddComponent<UltimateOptions>();
        opt.SendMessage("Start");
        var row = GameObject.Find(UltimateOptions.RowName);
        var label = row != null ? row.GetComponentInChildren<Text>(true) : null;
        var sw = OptionsSwitch.Find(row);
        Check("Options (player's build): the ULTIMATE row is there, at its slot, with a switch", row != null && label != null && sw != null &&
              Mathf.Approximately(((RectTransform)row.transform).anchoredPosition.y, OptionsLayout.UltimateY) && row.GetComponent<Button>() != null);
        if (row != null && label != null && sw != null)
        {
            Check("an existing pilot sees \"" + label.text + "\", the switch off", label.text == "ULTIMATE  AUTO" && !sw.On);
            opt.Toggle();
            Check("a tap: \"" + label.text + "\", the switch on, saved as the pilot's choice",
                  label.text == "ULTIMATE  PULL BACK" && sw.On && UltimateSettings.Mode == UltimateMode.PullBack && UltimateSettings.Chosen &&
                  PlayerPrefs.GetInt(UltimateSettings.ModeKey, -1) == (int)UltimateMode.PullBack && !UltimateSettings.OfferDue);
            opt.Toggle();
            Check("another tap: back to AUTO", label.text == "ULTIMATE  AUTO" && !sw.On && UltimateSettings.Mode == UltimateMode.Auto);
        }

        // a developer build: the row is a player setting, so it sits in the player's slot (developer mode on or off; the
        // developer controls live in the Developer menu); and with the flag off there is no row
        EditorSceneLoader.Open("leaderboardS3");
        DeveloperUnlocks.TestAvailableOverride = true;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);   // (flag overrides apply only in developer mode)
        FeatureFlags.Set(FeatureFlags.PullbackUltimate, false);
        go = new GameObject("~UltimateOptions");
        go.AddComponent<UltimateOptions>().SendMessage("Start");
        Check("flag pullback_ultimate OFF: the row is not built (the game is AUTO, there is nothing to choose)",
              !UltimateSettings.Available && GameObject.Find(UltimateOptions.RowName) == null);
        Object.DestroyImmediate(go);
        FeatureFlags.Set(FeatureFlags.PullbackUltimate, true);
        go = new GameObject("~UltimateOptions");
        go.AddComponent<UltimateOptions>().SendMessage("Start");
        row = GameObject.Find(UltimateOptions.RowName);
        Check("flag ON, a developer build, developer mode on: the row shows in the player's slot (y " + OptionsLayout.UltimateY + "), under the developer rows",
              row != null && row.activeInHierarchy && Mathf.Approximately(((RectTransform)row.transform).anchoredPosition.y, OptionsLayout.UltimateY) &&
              UltimateOptions.RowY == OptionsLayout.UltimateY && OptionsLayout.DeveloperToggleY > OptionsLayout.LeaderboardY);
        // developer mode off (the flag back at its default, on): the same row, the same slot
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        Object.DestroyImmediate(go);
        if (row != null) Object.DestroyImmediate(row);
        go = new GameObject("~UltimateOptions");
        go.AddComponent<UltimateOptions>().SendMessage("Start");
        row = GameObject.Find(UltimateOptions.RowName);
        Check("... and with developer mode off (nothing hides it)",
              row != null && row.activeInHierarchy && Mathf.Approximately(((RectTransform)row.transform).anchoredPosition.y, OptionsLayout.UltimateY));
        DeveloperUnlocks.TestAvailableOverride = null;
        FeatureFlags.ClearForTests();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        WipeSetting();
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
    }
}
