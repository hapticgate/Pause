using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// FIRST FLIGHT: the one-time hints of the first real runs (FirstTimeHints, FirstTimeHintsRunner; docs/tutorial.md).
//   - the table: the eleven hints of the approved mock, one save bit each, short lines that agree with the game's
//     own numbers, a self-pause only where the mock has one;
//   - the save bits: seen once per save, forever, written at once, carried by the cloud save; a replay (Replay after a
//     death, the next run, Options > Tutorial) never shows a seen hint again; a fresh save still shows every one;
//   - the trim: the retired lines never fire (they count as seen), the kept ones are the ones a pilot cannot work out;
//   - the live chip on a fake clock: fires once, stays up for its reading time (1.2 s + .06 s a character, at least
//     3 s), queues behind another chip with air between them, an urgent hint takes the chip (and the one it cut off
//     comes back), a flood is dropped without being marked seen, nothing shows while a banner or a scripted moment owns
//     the screen;
//   - the self-pause: holds the world for the hint's seconds only when the world is running, never over a scripted
//     moment, free (no pause spent), ended early by a blink, capped per run;
//   - a tap on the chip puts it out and is nothing else: world held, press free, ship not steered;
//   - the chip moves to the bottom strip while the finger is high and back to the top band when it is low;
//   - the time-stopped chip (a self-pause, or the Blink hint) wears the PAUSED look around a readable line: PauseGlow
//     bars with PausedOverlayAnim's pop and glint, a TIME STOPPED tab in PausedLabel's lettering, its halo, a red
//     accent, PausedLabel's pop, the emphasis in a legible PAUSED red; every other chip is plain;
//   - the run's three hooks are wired (moveBackGround, score, movePlayer, PauseSlam).
public static class FirstTimeHintsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[HINTS] PASS  " : "[HINTS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static float now;
    static bool worldRunning, scripted, gamePaused, covered;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        RandomUpgrades.Enabled = false;   // these are the card flow's tests (RandomUpgradesTest has the random one)
        bool simWas = GateAudio.Simulate;
        var muteWas = GateAudio.MutedSource;
        var homeWas = ColdOpen.LoadHome;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.MutedSource = () => false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Table();
            ShieldLine();
            ChipFits();
            Store();
            OptionsReplay();
            OncePerSave();
            Trimmed();
            ChipLife();
            PausedReading();
            Queue();
            Pacing();
            Covering();
            Urgent();
            SelfPause();
            MineFreeze();
            BlinkEndsIt();
            PausedLook();
            Cap();
            ChipTap();
            Side();
            RunOver();
            Hooks();
        }
        finally
        {
            GateAudio.Simulate = simWas; GateAudio.MutedSource = muteWas;
            ColdOpen.LoadHome = homeWas;
            IntroAudio.Reset();
            ColdOpenAudio.Reset();
            IntroLaunch.Reset();
            Haptics.ResetHooks();
            TouchInput.PressedOverride = null;
            TouchInput.PositionOverride = null;
            FirstTimeHints.Runner = null;
            EnemyThreat.ForceShooting = false;
            EnemyThreat.Reset();
            RailMineLaser.AngleOverride = null;
            RailMineLasers.Clear();
            SpawnSpace.ClockOverride = null;
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            ScreenInfo.ClearOverride();
            BossRails.Reset();
            score.pauseCounter = 0;
        }
        Debug.Log("[HINTS] failures: " + fails);
        return fails;
    }

    static void ClearBits() { foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k); }

    // A runner as a run builds it (edit mode runs no Awake), on a fake clock, the world running, nothing scripted.
    static FirstTimeHintsRunner NewRunner()
    {
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        ClearBits();
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        Unretire(runner);
        now = 100f; worldRunning = true; scripted = false; gamePaused = false; covered = false;
        runner.Now = () => now;
        runner.Paused = () => gamePaused;
        runner.WorldRunning = () => worldRunning;
        runner.Scripted = () => scripted;
        runner.Covered = () => covered;
        IntroAudio.Reset();
        ColdOpenAudio.Reset();
        return runner;
    }

    static readonly Vector2 Low = new Vector2(100f, 10f);

    // The retired lines never fire in a run (Trimmed checks that), but they are still ordinary chips: the chip's own
    // mechanics (queue, reading time, banner, urgent cut-off) are checked on them. Unseen here unless their bit is set.
    static void Unretire(FirstTimeHintsRunner runner)
    {
        foreach (var id in FirstTimeHints.Retired) runner.SeenForTests(id, FirstTimeHints.Seen(id));
    }

    // Advance the fake clock by `seconds` in 1/30 s frames, finger `pressed` at `at`.
    static void Step(FirstTimeHintsRunner runner, float seconds, bool pressed, Vector2 at)
    {
        int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * 30f));
        for (int i = 0; i < frames; i++) { now += 1f / 30f; runner.Tick(now, pressed, at); }
    }

    static float Dwell(HintId id) { return FirstTimeHints.DwellSeconds(id); }
    // The whole of a chip's time on screen and the air after it: the next queued chip is up once this has passed.
    static float Turn(HintId id) { return Dwell(id) + FirstTimeHintsRunner.OutDuration + FirstTimeHints.GapSeconds + .1f; }

    // Step until a chip shows (at most `max` seconds).
    static void UntilShowing(FirstTimeHintsRunner runner, float max = 3f)
    {
        for (int i = 0; i < max * 30f && !runner.Showing; i++) { now += 1f / 30f; runner.Tick(now, true, Low); }
    }

    static Vector2 ChipCentre(FirstTimeHintsRunner runner)
    {
        Canvas.ForceUpdateCanvases();
        return RectTransformUtility.WorldToScreenPoint(null, runner.Box.TransformPoint(runner.Box.rect.center));
    }

    // ---- the table ------------------------------------------------------------------------------------------------

    static void Table()
    {
        var want = new[]
        {
            HintId.Blink, HintId.StarDust, HintId.ShotAtom, HintId.PauseLimit, HintId.OutOfPauses, HintId.FirstHit, HintId.Shield,
            HintId.MineLaser, HintId.Elite, HintId.BossWarning, HintId.AtlasLog,
            HintId.PullBack, HintId.PullBackOffer,   // (1.3.0, the pull-back ultimate: PullBackUltimateTest)
            HintId.LevelUp,                          // (dust level-ups, on by default since 1.5.0: DustLevelUpTest; counts as seen with the flag off)
        };
        bool order = FirstTimeHints.Count == want.Length;
        for (int i = 0; order && i < want.Length; i++) order = FirstTimeHints.Table[i].id == want[i];
        // the level-up hint follows the flag: this suite runs on the sandbox's old-rules pin (RunLevel.ForceOffForTests), so
        // the rest of it sees the hint counted as seen; the default (on) makes it a real hint
        bool pinnedOff = !FirstTimeHints.Applies(HintId.LevelUp);
        RunLevel.ForceOffForTests = false;
        bool defaultApplies = FirstTimeHints.Applies(HintId.LevelUp);
        RunLevel.ForceOffForTests = true;
        Check("the table is the mock's eleven hints, in the order a first run meets them, then the two pull-back hints, the level-up one and the upgrade queue's",
              order && FirstTimeHints.Count == 15);
        Check("the level-up hint applies with the flag at its default (on) and counts as seen with it off (the sandbox's pin)",
              defaultApplies && pinnedOff);

        var keys = new HashSet<string>();
        bool unique = true, lines = true, marks = true, triggers = true;
        int longest = 0;
        foreach (var h in FirstTimeHints.Table)
        {
            unique &= !string.IsNullOrEmpty(h.key) && keys.Add(FirstTimeHints.KeyOf(h.id)) && FirstTimeHints.KeyOf(h.id) == FirstTimeHints.KeyPrefix + h.key;
            string plain = FirstTimeHints.Plain(h.line);
            lines &= plain.Length >= 12 && plain.Length <= 48 && !plain.Contains("\n");
            longest = Mathf.Max(longest, plain.Length);
            int stars = h.line.Length - plain.Length;
            marks &= stars >= 2 && stars % 2 == 0;
            triggers &= !string.IsNullOrEmpty(h.trigger);
        }
        Check("one save bit each: fifteen different PlayerPrefs keys under hint_seen_", unique && keys.Count == 15 && FirstTimeHints.AllKeys().Length == 15);
        Check("every line is one short line (longest " + longest + " characters, at most 48) with something emphasised, and a stated trigger", lines && marks && triggers);

        Check("a self-pause only where the mock has one, all one length (" + FirstTimeHints.SelfPauseSeconds + " s): the first enemy, a mine's warning line, the first elite",
              FirstTimeHints.SelfPauseSeconds == 2.5f && FirstTimeHints.Def(HintId.Blink).selfPause == FirstTimeHints.SelfPauseSeconds &&
              FirstTimeHints.Def(HintId.MineLaser).selfPause == FirstTimeHints.SelfPauseSeconds &&
              FirstTimeHints.Def(HintId.Elite).selfPause == FirstTimeHints.SelfPauseSeconds && SelfPauseCount() == 3);
        Check("a ring marks the enemy and the elite while it holds", FirstTimeHints.Def(HintId.Blink).ring && FirstTimeHints.Def(HintId.Elite).ring && !FirstTimeHints.Def(HintId.MineLaser).ring);
        bool readable = true;
        string dwell = "";
        foreach (var h in FirstTimeHints.Table)
        {
            float d = FirstTimeHints.DwellSeconds(h.id);
            readable &= d >= FirstTimeHints.ChipSeconds && d >= FirstTimeHintsRunner.InDuration + 1.2f + .06f * FirstTimeHints.Plain(h.line).Length - 1e-4f;
            dwell += " " + h.key + " " + d.ToString("F2");
        }
        Check("every line stays up long enough to read: its fade-in + 1.2 s + .06 s a character, at least 3 s (" + dwell.Trim() + ")", readable);
        Check("the cap is 6 self-pauses a run, a chip lasts at least 3 s",
              FirstTimeHints.SelfPauseCap == 6 && FirstTimeHints.ChipSeconds == 3f && FirstTimeHints.MaySelfPause(5, 1f) && !FirstTimeHints.MaySelfPause(6, 1f) &&
              !FirstTimeHints.MaySelfPause(0, 0f));

        // the lines say what the game does
        var probe = new GameObject("~probe").AddComponent<movePlayer>();
        Check("\"5 pauses a run\" is the run's allotment", FirstTimeHints.Def(HintId.PauseLimit).line.Contains("*" + score.RealRunPauses + " pauses*"));
        Check("out of pauses, the line says how to get one back (the refill the retired 2-pauses line used to name)",
              FirstTimeHints.Def(HintId.OutOfPauses).line == "*Out of pauses*. *Red atoms* give one back" &&
              FirstTimeHints.Def(HintId.PauseLimit).line.Contains("Red atoms give one back"));
        Check("the blink line names the two moves, short", FirstTimeHints.Def(HintId.Blink).line == "*Let go* to stop time. *Tap* to blink");
        Check("\"a heart and 5 speed\" is the hit slowdown", FirstTimeHints.Def(HintId.FirstHit).line.Contains("*" + HitSlowdown.HitLossHud + " speed*"));
        Check("the elite hint says a blink hits an elite hard but is not a kill (true with hearts or with the bars)", FirstTimeHints.Def(HintId.Elite).line.Contains("a blink hits it hard"));
        Check("no hint names pink: only Space may, and a hint can fire in any world", NoPink());
        Object.DestroyImmediate(probe.gameObject);

        Check("emphasis: plain text drops the marks, rich text colours what was between them",
              FirstTimeHints.Plain("*Aim line* = laser") == "Aim line = laser" &&
              FirstTimeHints.Rich("*Aim line* = laser", Color.red) == "<color=#FF0000>Aim line</color> = laser" &&
              FirstTimeHints.Rich("a *b", Color.red) == "a <color=#FF0000>b</color>" && FirstTimeHints.Rich(null, Color.red) == "");
    }

    // The shield chip says "ram them. Anything you touch breaks": the shielded hull's contact (collisionDetection's
    // shielded branch) breaks what it touches, an elite it rams loses a heart (EliteShip.ShieldRam), a boss takes a ram hit.
    static void ShieldLine()
    {
        var def = FirstTimeHints.Def(HintId.Shield);
        Check("the shield chip teaches the ram, as a chip with no freeze",
              def.line == "*Shield*: ram them. Anything you touch breaks" && def.selfPause == 0f && def.icon == HintIcon.Thing);
        string hits = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs"));
        int safe = hits.IndexOf("if (safe)"), elite = hits.IndexOf("EliteShip.ShieldRam(", safe), boss = hits.IndexOf("BossRam.Ram(", safe),
            breaks = hits.IndexOf("Pooled.Destroy(hit.gameObject)", safe), unsafeHit = hits.IndexOf("lifeCounter += HeartsPerHit", safe);
        Check("... and the game agrees: shielded, an elite is rammed (a heart), a boss takes a ram, anything else it touches is destroyed",
              safe > 0 && elite > safe && boss > elite && breaks > boss && unsafeHit > breaks && BossRam.RamWeight >= 1f);
    }

    // Every line fits its chip, with its icon, at or above the type floor, on every phone the screen-fit rig knows
    // (the narrowest first): nothing cut off.
    static void ChipFits()
    {
        var runner = NewRunner();
        var dot = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f);
        var floor = runner.Ui.GetComponent<UiScaleFloor>();
        var gen = new TextGenerator();
        var cut = new List<string>();
        float narrowest = float.MaxValue;
        string narrowestOn = "";
        int devices = 0;
        foreach (var d in FitDevice.All)
        {
            if (d.Aspect >= 1f) continue;   // phones and tablets held upright
            using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
            {
                devices++;
                if (floor != null) floor.Apply();
                float sf = Mathf.Max(runner.Ui.scaleFactor, .0001f);
                foreach (var h in FirstTimeHints.Table)
                {
                    runner.SeenForTests(h.id, false);
                    PlayerPrefs.DeleteKey(FirstTimeHints.KeyOf(h.id));
                    runner.Fire(h.id, h.icon == HintIcon.Thing ? dot : null);
                    runner.Tick(now += 1f / 30f, false, Low);
                    Canvas.ForceUpdateCanvases();
                    OneSizeText.FitNow(runner.Line);
                    var t = runner.Line;
                    var rect = t.rectTransform.rect;
                    if (rect.width < narrowest) { narrowest = rect.width; narrowestOn = d.id; }
                    gen.Invalidate();
                    gen.PopulateWithErrors(t.text, t.GetGenerationSettings(rect.size), t.gameObject);
                    int want = FirstTimeHints.Plain(h.line).Length;
                    float pt = t.fontSize * sf / Mathf.Max(.01f, d.pxPerPt);
                    if (!runner.Showing || runner.Shown != h.id || gen.characterCountVisible < want || t.fontSize < t.resizeTextMinSize ||
                        t.fontSize < AtlasLogToast.MinType || pt < ScreenFitRig.MinTextPt)
                        cut.Add(d.id + " " + h.key + " (" + gen.characterCountVisible + "/" + want + " at " + t.fontSize + ")");
                    runner.Dismiss();
                }
            }
        }
        ClearBits();
        Check("every line, with its icon, fits its chip at or above the type floor on " + devices + " upright screens (narrowest line box " +
              narrowest.ToString("F0") + " units, " + narrowestOn + ")" + (cut.Count > 0 ? ": " + string.Join(", ", cut) : ""),
              devices > 0 && cut.Count == 0);
    }

    static int SelfPauseCount()
    {
        int n = 0;
        foreach (var h in FirstTimeHints.Table) if (h.selfPause > 0f) n++;
        return n;
    }

    static bool NoPink()
    {
        foreach (var h in FirstTimeHints.Table) if (h.line.ToLowerInvariant().Contains("pink")) return false;
        return true;
    }

    // ---- the save bits -----------------------------------------------------------------------------------------------

    static void Store()
    {
        ClearBits();
        Check("a fresh install has seen nothing", !FirstTimeHints.AllSeen && !FirstTimeHints.Seen(HintId.Blink) && !FirstTimeHints.Seen(HintId.AtlasLog));
        FirstTimeHints.MarkSeen(HintId.Elite);
        Check("a hint seen is saved under its own key, and only it",
              FirstTimeHints.Seen(HintId.Elite) && PlayerPrefs.GetInt("hint_seen_elite", 0) == 1 && !FirstTimeHints.Seen(HintId.Blink) && !FirstTimeHints.AllSeen);
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        Check("all eleven seen: nothing left to teach (a run builds no runner)", FirstTimeHints.AllSeen);
        FirstTimeHints.ResetAll();
        bool gone = true;
        foreach (string k in FirstTimeHints.AllKeys()) gone &= !PlayerPrefs.HasKey(k);
        Check("ResetAll removes every bit", gone && !FirstTimeHints.AllSeen);
    }

    static void OptionsReplay()
    {
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        IntroLaunch.Reset();
        var loads = new List<string>();
        ColdOpen.LoadHome = loads.Add;
        Check("before: the tutorial is done, nothing is due", ColdOpen.Done && !ColdOpen.Due && FirstTimeHints.AllSeen);
        leaderboard.ReplayTutorial();
        Check("Options > Tutorial: the home screen is asked to play the cold open, and no hint already seen fires again",
              FirstTimeHints.AllSeen && FirstTimeHints.Seen(HintId.Blink) && FirstTimeHints.Seen(HintId.Elite) && loads.Count == 1 && loads[0] == IntroLaunch.HomeScene &&
              IntroLaunch.Replay && IntroLaunch.Holding && ColdOpen.Due);
        Check("... without touching progress: the tutorial flag stays set", ColdOpen.Done && PlayerPrefs.GetString(ColdOpen.DoneKey) == "true");
        Check("that home load plays the intro once (on its lit sign), and any later one does not",
              IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && !IntroLaunch.SceneLoaded(IntroLaunch.HomeScene) && !IntroLaunch.Replay && !ColdOpen.Due);
        IntroLaunch.Reset();
        ClearBits();
    }

    // ONCE PER SAVE (user, 2026-12-14: "the replay replays tutorials that were already done"): a fresh save meets each
    // kept hint once; Replay after a death, the next run, the cloud save and Options > Tutorial never bring one back.
    static void OncePerSave()
    {
        ClearBits();
        PlayerPrefs.SetString(ColdOpen.DoneKey, "true");
        var first = NewRunner();
        first.Tick(now, true, Low);
        int saves = PrefsSaver.SaveCount;
        Check("a fresh save: the first enemy's hint shows, its bit is set and written to disk at once (not at the next batched save)",
              first.Fire(HintId.Blink) && first.Showing && FirstTimeHints.Seen(HintId.Blink) && PrefsSaver.SaveCount == saves + 1 && !PrefsSaver.Dirty);
        first.Clear();   // the pilot dies: the run is over

        // Replay (the death screen): the run state is cleared and gameS1 loads again, with a new runner from the bits
        buttonClicks.PrepareReplay();
        var replay = NewRunnerKeepingBits();
        replay.Tick(now, true, Low);
        Check("Replay after a death: the hint already seen never fires again, nor holds the world",
              !replay.Fire(HintId.Blink) && !replay.Showing && !replay.HoldsWorld && replay.SelfPausesUsed == 0);
        Check("... while one not yet met still does", replay.Fire(HintId.Elite) && replay.Shown == HintId.Elite);
        replay.Clear();

        // the cloud save carries the bits (merged by max): a save restored on this or another device teaches nothing twice
        var snap = ProgressSnapshot.Capture(1000);
        ClearBits();
        Check("the device lost its bits (a reinstall): nothing seen", !FirstTimeHints.Seen(HintId.Blink) && !FirstTimeHints.Seen(HintId.Elite));
        snap.Apply();
        Check("the save comes back from the cloud: its hints are seen again, the rest are not",
              FirstTimeHints.Seen(HintId.Blink) && FirstTimeHints.Seen(HintId.Elite) && !FirstTimeHints.Seen(HintId.OutOfPauses) &&
              ProgressSnapshot.CounterKeys().Contains(FirstTimeHints.KeyOf(HintId.Blink)) && ProgressSnapshot.CounterKeys().Contains(PullBackHint.PullsKey));
        var merged = ProgressMerge.Merge(ProgressSnapshot.Capture(1000), ProgressSnapshot.Fresh(2000));
        Check("... and a merge with a save that has not seen them keeps them seen", merged.counters != null &&
              System.Array.Exists(merged.counters, c => c.key == FirstTimeHints.KeyOf(HintId.Blink) && c.value == 1));
        var s1 = Season2Migration.Clone(snap);
        Season2Migration.ResetTutorial(s1);
        Check("a season restart (a new save) takes them out of the save with the tutorial flag",
              !s1.hasDoneTut && !System.Array.Exists(s1.counters, c => c.key == FirstTimeHints.KeyOf(HintId.Blink)));

        // Options > Tutorial: the cold open again, never the hints
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        IntroLaunch.Reset();
        var loads = new List<string>();
        ColdOpen.LoadHome = loads.Add;
        leaderboard.ReplayTutorial();
        var after = NewRunnerKeepingBits();
        after.Tick(now, true, Low);
        bool none = true;
        foreach (var h in FirstTimeHints.Table) none &= !after.Fire(h.id);
        Check("Options > Tutorial, then the run it ends in: not one hint shows again", none && !after.Showing && after.Queued == 0 && FirstTimeHints.AllSeen);
        IntroLaunch.Reset();
        Object.DestroyImmediate(after.gameObject);

        // a fresh save (the Season 2 restart's ResetAll) still shows everything kept
        FirstTimeHints.ResetAll();
        var fresh = NewRunnerKeepingBits();
        bool all = true;
        foreach (var h in FirstTimeHints.Table)
            if (!FirstTimeHints.IsRetired(h.id) && FirstTimeHints.Applies(h.id)) { fresh.SeenForTests(h.id, false); all &= !FirstTimeHints.Seen(h.id); }
        fresh.Tick(now, true, Low);
        Check("a fresh save: every kept hint is unseen, and the first one fires", all && !FirstTimeHints.AllSeen && fresh.Fire(HintId.Blink) && fresh.Showing);
        Object.DestroyImmediate(fresh.gameObject);
        PlayerPrefs.DeleteKey(ColdOpen.DoneKey);
        ClearBits();
    }

    // THE TRIM (user, 2026-12-14: "tone back some of the more intuitive tutorial points"): what a pilot works out alone
    // never fires; the let-go / blink mechanic and the real threats stay, with a shorter freeze.
    static void Trimmed()
    {
        var retired = new[] { HintId.StarDust, HintId.ShotAtom, HintId.PauseLimit, HintId.FirstHit, HintId.Shield, HintId.BossWarning, HintId.AtlasLog };
        bool same = FirstTimeHints.Retired.Length == retired.Length;
        foreach (var id in retired) same &= FirstTimeHints.IsRetired(id) && !FirstTimeHints.Applies(id);
        Check("retired: star dust, shot atoms, the 2-pauses warning, the first hit, the shield, BOSS INCOMING, the atlas log", same);
        Check("kept: the blink (first enemy), out of pauses, the rail mine, the elite",
              FirstTimeHints.Applies(HintId.Blink) && FirstTimeHints.Applies(HintId.OutOfPauses) && FirstTimeHints.Applies(HintId.MineLaser) &&
              FirstTimeHints.Applies(HintId.Elite) && !FirstTimeHints.IsRetired(HintId.PullBack) && !FirstTimeHints.IsRetired(HintId.PullBackOffer));

        ClearBits();
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        runner.SendMessage("Awake");
        runner.Now = () => now; runner.Paused = () => false; runner.WorldRunning = () => true; runner.Scripted = () => false; runner.Covered = () => false;
        bool silent = true;
        foreach (var id in retired) silent &= !runner.Fire(id);
        Check("a fresh save's run: a retired line never fires, nothing shows, and its bit stays unset",
              silent && !runner.Showing && runner.Queued == 0 && !FirstTimeHints.Seen(HintId.StarDust));
        foreach (var h in FirstTimeHints.Table) if (FirstTimeHints.Applies(h.id)) FirstTimeHints.MarkSeen(h.id);
        Check("the kept ones seen: nothing left to teach (no runner rides the next run)", FirstTimeHints.AllSeen);
        Object.DestroyImmediate(runner.gameObject);
        ClearBits();
    }

    // ---- the chip ------------------------------------------------------------------------------------------------

    static void ChipLife()
    {
        var runner = NewRunner();
        Check("built hidden: no chip, nothing held, the run is asked nothing", !runner.Showing && !runner.HoldsWorld && !runner.FreePress && !runner.PressOnChip &&
              !FirstTimeHints.HoldsWorld && !FirstTimeHints.FreePress && !FirstTimeHints.PressOnChip && FirstTimeHints.Runner == runner);
        Check("the first star dust: the chip shows its line, with the dust's own sprite, a tick, and the bit is saved",
              runner.Fire(HintId.StarDust, Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f)) && runner.Showing &&
              runner.Shown == HintId.StarDust && runner.ShownLine.Contains("Star dust") && runner.ShownLine.Contains("<color=#") &&
              FirstTimeHints.Seen(HintId.StarDust) && IntroAudio.Ticks == 1 && runner.Ui.gameObject.activeSelf);
        Check("it is the AtlasLogToast strip: same width and height, same plate, no raycast target, no raycaster",
              Mathf.Approximately(runner.Box.sizeDelta.y, AtlasLogToast.Height) && runner.Box.sizeDelta.x <= AtlasLogToast.Width + .01f &&
              runner.Ui.GetComponent<GraphicRaycaster>() == null && NoRaycastTargets(runner) &&
              runner.Box.Find("Background").GetComponent<Image>().sprite == AtlasLogUi.AtlasLogSprite("cx_toast"));
        Check("its type never goes under the canvas's text floor", runner.Line.resizeTextMinSize >= Mathf.CeilToInt(AtlasLogUi.TextUnits) && runner.Line.fontSize >= runner.Line.resizeTextMinSize &&
              runner.CloseMark.fontSize >= Mathf.CeilToInt(AtlasLogUi.TextUnits));
        Check("star dust is no danger: no self-pause, the world is not held", !runner.SelfPausing && !runner.HoldsWorld && runner.SelfPausesUsed == 0);
        Check("it never fires twice", !runner.Fire(HintId.StarDust) && IntroAudio.Ticks == 1);
        Step(runner, 2.5f, true, Low);
        Check("still up at 2.5 s", runner.Showing);
        Step(runner, Dwell(HintId.StarDust) - 2.5f - .1f, true, Low);
        Check("still up just before its reading time is out (" + Dwell(HintId.StarDust).ToString("F2") + " s for its " + FirstTimeHints.Plain(FirstTimeHints.Def(HintId.StarDust).line).Length + " characters)", runner.Showing);
        Step(runner, .1f + FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("gone by itself after its reading time", !runner.Showing && !runner.Ui.gameObject.activeSelf);
        Check("... and never again, in this run or the next (the bit is saved)", !runner.Fire(HintId.StarDust) && !NewRunnerKeepingBits().Fire(HintId.StarDust));
    }

    // A chip is something to read: its time only counts while the game is running.
    static void PausedReading()
    {
        var runner = NewRunner();
        runner.Tick(now, true, Low);
        runner.Fire(HintId.StarDust);
        Step(runner, 1f, true, Low);
        Check("one second in: the chip is up at full strength", runner.Showing && Mathf.Abs(runner.ChipAlpha - AtlasLogToast.PeakAlpha) < 1e-4f);
        gamePaused = true;
        float read = runner.ReadClock;
        Step(runner, 10f, false, Low);
        Check("the pilot pauses for ten seconds: the chip is still up, still at full strength, and none of its time has passed",
              runner.Showing && Mathf.Abs(runner.ChipAlpha - AtlasLogToast.PeakAlpha) < 1e-4f && runner.ReadClock == read);
        gamePaused = false;
        Step(runner, 1.5f, true, Low);
        Check("resumed: 1.5 s later it is still there (2.5 s of its time read)", runner.Showing && Mathf.Abs(runner.ChipAlpha - AtlasLogToast.PeakAlpha) < 1e-4f);
        Step(runner, Dwell(HintId.StarDust) - 2.5f + FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("... and it hides after the time that was left", !runner.Showing);

        // paused while it was already fading out: back to full, and the fade starts over on resume
        runner.SeenForTests(HintId.Shield, false);
        runner.Fire(HintId.Shield);
        UntilShowing(runner);
        Step(runner, Dwell(HintId.Shield) + FirstTimeHintsRunner.OutDuration * .5f, true, Low);
        bool fading = runner.Showing && runner.ChipAlpha < AtlasLogToast.PeakAlpha * .9f;
        gamePaused = true;
        Step(runner, 5f, false, Low);
        Check("paused mid fade-out: the chip comes back to full and waits", fading && runner.Showing && Mathf.Abs(runner.ChipAlpha - AtlasLogToast.PeakAlpha) < 1e-4f);
        gamePaused = false;
        Step(runner, FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("... then fades out once the game runs again", !runner.Showing);

        // a chip that arrives while the game is paused still fades in (real time), and waits
        gamePaused = true;
        runner.SeenForTests(HintId.FirstHit, false);
        runner.Fire(HintId.FirstHit);
        Step(runner, 6f, false, Low);
        Check("a chip shown during a pause appears and stays for the whole pause", runner.Showing && runner.Shown == HintId.FirstHit && Mathf.Abs(runner.ChipAlpha - AtlasLogToast.PeakAlpha) < 1e-4f);
        gamePaused = false;
        Step(runner, Dwell(HintId.FirstHit) - .2f, true, Low);
        Check("... then gets its full reading time of play", runner.Showing && runner.Shown == HintId.FirstHit);
        Step(runner, .2f + FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("... and then goes", !runner.Showing);

        // a queued chip's wait is reading time too
        runner.SeenForTests(HintId.BossWarning, false);
        runner.Fire(HintId.BossWarning, null, null, FirstTimeHintsRunner.BossDelay);
        gamePaused = true;
        Step(runner, 3f, false, Low);
        Check("a delayed chip does not arrive during a pause", !runner.Showing && runner.Queued == 1);
        gamePaused = false;
        Step(runner, 1f, true, Low);
        Check("... it arrives once the game has run its delay", runner.Showing && runner.Shown == HintId.BossWarning);
        Check("the default is the game's own clock: paused means time is frozen",
              TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Tutorial/FirstTimeHintsRunner.cs")).Contains("Paused = () => Time.timeScale <= 0f"));
    }

    static FirstTimeHintsRunner NewRunnerKeepingBits()
    {
        var bits = new Dictionary<string, int>();
        foreach (string k in FirstTimeHints.AllKeys()) bits[k] = PlayerPrefs.GetInt(k, 0);
        if (FirstTimeHints.Runner != null) Object.DestroyImmediate(FirstTimeHints.Runner.gameObject);
        var runner = new GameObject(FirstTimeHintsRunner.ObjectName).AddComponent<FirstTimeHintsRunner>();
        foreach (var kv in bits) if (kv.Value != 0) PlayerPrefs.SetInt(kv.Key, kv.Value);
        runner.SendMessage("Awake");
        Unretire(runner);
        runner.Now = () => now;
        runner.Paused = () => gamePaused;
        runner.WorldRunning = () => worldRunning;
        runner.Scripted = () => scripted;
        runner.Covered = () => covered;
        return runner;
    }

    static bool NoRaycastTargets(FirstTimeHintsRunner runner)
    {
        foreach (var g in runner.Ui.GetComponentsInChildren<Graphic>(true)) if (g.raycastTarget) return false;
        foreach (var s in runner.Ui.GetComponentsInChildren<Selectable>(true)) if (s != null) return false;
        return true;
    }

    static void Queue()
    {
        var runner = NewRunner();
        runner.Fire(HintId.StarDust);
        Check("a second first while a chip is up waits its turn (not yet seen)", runner.Fire(HintId.Shield) && runner.Shown == HintId.StarDust && runner.Queued == 1 && !FirstTimeHints.Seen(HintId.Shield));
        Check("the same one is not queued twice", !runner.Fire(HintId.Shield) && runner.Queued == 1);
        runner.Fire(HintId.ShotAtom);
        runner.Fire(HintId.FirstHit);
        Check("a flood of firsts: three wait, the rest are dropped and stay unseen (they fire another time)",
              runner.Queued == FirstTimeHintsRunner.QueueMax && !runner.Fire(HintId.PauseLimit) && !FirstTimeHints.Seen(HintId.PauseLimit) && runner.Queued == 3);
        Step(runner, Dwell(HintId.StarDust) + FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("when the first chip goes, the next one waits a breath (" + FirstTimeHints.GapSeconds + " s) before it shows",
              !runner.Showing && runner.Queued == 3 && !FirstTimeHints.Seen(HintId.Shield));
        Step(runner, FirstTimeHints.GapSeconds, true, Low);
        Check("... then shows and is marked seen", runner.Showing && runner.Shown == HintId.Shield && FirstTimeHints.Seen(HintId.Shield) && runner.Queued == 2);
        Step(runner, Turn(HintId.Shield), true, Low);
        Step(runner, Turn(HintId.ShotAtom), true, Low);
        Check("... and so on, in order", runner.Shown == HintId.FirstHit && runner.Queued == 0 && FirstTimeHints.Seen(HintId.ShotAtom));
        Check("the dropped one fires the next time its moment comes", runner.Fire(HintId.PauseLimit));

        var delayed = NewRunner();
        Check("BOSS INCOMING's chip waits 0.9 s for the banner to land", delayed.Fire(HintId.BossWarning, null, null, FirstTimeHintsRunner.BossDelay) && !delayed.Showing && !FirstTimeHints.Seen(HintId.BossWarning));
        Step(delayed, .5f, true, Low);
        Check("... not up at 0.5 s", !delayed.Showing);
        Step(delayed, .6f, true, Low);
        Check("... up after 0.9 s", delayed.Showing && delayed.Shown == HintId.BossWarning && FirstTimeHints.Seen(HintId.BossWarning));
    }

    // A flood of firsts, played out frame by frame: one chip at a time, each up for at least its reading time, air
    // between them, in the order they came.
    static void Pacing()
    {
        var runner = NewRunner();
        var order = new[] { HintId.StarDust, HintId.ShotAtom, HintId.Shield, HintId.PauseLimit };
        foreach (var id in order) runner.Fire(id);
        var shown = new List<HintId>();
        var up = new List<float>();
        var gaps = new List<float>();
        bool was = false;
        float from = 0f, goneAt = -1f;
        HintId which = HintId.StarDust;
        for (int i = 0; i < 30 * 30; i++)
        {
            now += 1f / 30f;
            runner.Tick(now, true, Low);
            bool on = runner.Showing && runner.ChipAlpha > 0f;
            if (on && (!was || runner.Shown != which))
            {
                if (was) up.Add(now - from);   // (replaced without going: counted as a short turn)
                else if (goneAt >= 0f) gaps.Add(now - goneAt);
                from = now; which = runner.Shown; shown.Add(which);
            }
            if (!on && was) { up.Add(now - from); goneAt = now; }
            was = on;
        }
        bool inOrder = shown.Count == order.Length;
        for (int i = 0; inOrder && i < order.Length; i++) inOrder = shown[i] == order[i];
        bool longEnough = up.Count == order.Length;
        for (int i = 0; longEnough && i < up.Count; i++) longEnough = up[i] >= FirstTimeHints.ReadSeconds(order[i]) + FirstTimeHintsRunner.InDuration - 1e-3f && up[i] >= FirstTimeHints.ChipSeconds;
        bool air = gaps.Count == order.Length - 1;
        foreach (float g in gaps) air &= g >= FirstTimeHints.GapSeconds - 1e-3f;
        string times = "";
        for (int i = 0; i < up.Count; i++) times += " " + up[i].ToString("F2");
        Check("four firsts at once: shown one at a time, in order, never replacing each other", inOrder);
        Check("... each up for at least its reading time (" + times.Trim() + " s)", longEnough);
        Check("... with at least " + FirstTimeHints.GapSeconds + " s of air between them", air);
    }

    // A banner, a danger card, BOSS INCOMING's banner, a boss's entrance: no chip shows over them.
    static void Covering()
    {
        var runner = NewRunner();
        covered = true;
        Check("a banner is up: an ordinary first waits in the queue (not yet seen)", runner.Fire(HintId.StarDust) && !runner.Showing && runner.Queued == 1 && !FirstTimeHints.Seen(HintId.StarDust));
        Check("... an urgent one is not taken at all (it fires again when its moment comes back)", !runner.Fire(HintId.MineLaser) && !runner.Showing && !runner.HoldsWorld && !FirstTimeHints.Seen(HintId.MineLaser));
        Step(runner, 5f, true, Low);
        Check("... and nothing shows for as long as the banner stays", !runner.Showing && runner.Queued == 1);
        covered = false;
        Step(runner, .1f, true, Low);
        Check("the banner goes: the waiting chip shows", runner.Showing && runner.Shown == HintId.StarDust);
        Step(runner, 1f, true, Low);
        covered = true;
        Step(runner, 6f, true, Low);
        Check("a banner comes up over a chip mid-read: the chip's time waits for it", runner.Showing && runner.ShownFor - 6f < 1.2f);
        covered = false;
        Step(runner, Dwell(HintId.StarDust) - 1f - .3f, true, Low);
        Check("... and the chip gets the rest of its time after it", runner.Showing);
        Step(runner, .3f + FirstTimeHintsRunner.OutDuration + .1f, true, Low);
        Check("... then goes", !runner.Showing);
        var boss = NewRunner();
        boss.Fire(HintId.BossWarning, null, null, FirstTimeHintsRunner.BossDelay);
        covered = true;   // BOSS INCOMING's banner
        Step(boss, 3f, true, Low);
        Check("BOSS INCOMING's chip waits for its banner to go", !boss.Showing && boss.Queued == 1);
        covered = false;
        Step(boss, .1f, true, Low);
        Check("... then shows", boss.Showing && boss.Shown == HintId.BossWarning);
        Check("the atlas log chip comes after the NEW ATLAS LOG ENTRY toast it explains has been read",
              FirstTimeHintsRunner.AtlasLogDelay >= AtlasLogToast.InDuration + AtlasLogToast.HoldDuration + AtlasLogToast.OutDuration - 1e-4f);
        Check("the default cover is a banner or danger card (WorldBanner) or BOSS INCOMING's banner",
              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/FirstTimeHintsRunner.cs")).Contains("if (WorldBanner.Showing) return true;"));
    }

    static void Urgent()
    {
        var runner = NewRunner();
        runner.Fire(HintId.StarDust);
        Step(runner, .5f, true, Low);
        var target = new GameObject("~elite").transform;
        target.position = new Vector3(1f, 2f, 0f);
        Check("something to read before reacting takes the chip at once", runner.Fire(HintId.Elite, null, target) && runner.Shown == HintId.Elite && runner.ShownLine.Contains("Elite"));
        Check("... and the chip it cut off after half a second is kept to show again", runner.Queued == 1);
        Check("... and the world holds for the elite's " + FirstTimeHints.SelfPauseSeconds + " s", runner.SelfPausing && runner.HoldsWorld);
        Step(runner, .1f, true, Low);
        Check("the ring sits on the elite", runner.Ring.enabled && Vector2.Distance(runner.Ring.transform.position, target.position) < 1e-4f);
        Step(runner, Turn(HintId.Elite), true, Low);
        Check("afterwards the star dust line comes back, once", runner.Showing && runner.Shown == HintId.StarDust && runner.Queued == 0 && !runner.Ring.enabled);
        Step(runner, Dwell(HintId.StarDust) + FirstTimeHintsRunner.OutDuration + .2f, true, Low);
        Check("... and then nothing is left", !runner.Showing && runner.Queued == 0);
        Object.DestroyImmediate(target.gameObject);
    }

    // ---- the self-pause -------------------------------------------------------------------------------------------

    static void SelfPause()
    {
        var runner = NewRunner();
        runner.Tick(now, true, Low);
        Check("a rail mine's warning line is up with the finger down: the world holds by itself, the press is free, the catch sound plays",
              runner.Fire(HintId.MineLaser) && runner.SelfPausing && runner.HoldsWorld && runner.FreePress && FirstTimeHints.HoldsWorld && FirstTimeHints.FreePress &&
              runner.SelfPausesUsed == 1 && ColdOpenAudio.Plays(ColdOpenAudio.Sound.Catch) == 1 && !runner.PressOnChip);
        gamePaused = true;   // the held world is a frozen clock (timeScale 0): the chip's reading time waits, as in a run
        Step(runner, FirstTimeHints.SelfPauseSeconds - .1f, true, Low);
        Check("still held just before " + FirstTimeHints.SelfPauseSeconds + " s (finger down the whole time: the ship may still be moved, nothing is spent)", runner.HoldsWorld && runner.FreePress);
        Step(runner, .2f, true, Low);
        Check("released by itself after " + FirstTimeHints.SelfPauseSeconds + " s; the chip stays to be read", !runner.HoldsWorld && !runner.SelfPausing && !runner.FreePress && runner.Showing);
        gamePaused = false;

        var paused = NewRunner();
        worldRunning = false;
        Check("the pilot is already paused (finger up): the chip shows, nothing is held and no free freeze is used",
              paused.Fire(HintId.MineLaser) && paused.Showing && !paused.HoldsWorld && !paused.FreePress && paused.SelfPausesUsed == 0 &&
              ColdOpenAudio.Plays(ColdOpenAudio.Sound.Catch) == 0);

        var cinematic = NewRunner();
        scripted = true;
        Check("never over a scripted moment (a boss's entrance, a planetfall): not taken, still unseen, nothing held",
              !cinematic.Fire(HintId.Elite) && !cinematic.Showing && !cinematic.HoldsWorld && cinematic.SelfPausesUsed == 0 && !FirstTimeHints.Seen(HintId.Elite));
        scripted = false;
        Check("... it fires the next time its moment comes, with its free freeze", cinematic.Fire(HintId.Elite) && cinematic.Showing && cinematic.HoldsWorld);
    }

    // The rail mine hint freezes on the mine's warning line: drawn, on screen, still a warning. The freeze holds the
    // line for the whole self-pause (the windup is the world's clock), and the beam fires only after the rest of the
    // warning has run once the world runs again.
    const float MineDt = 1f / 60f;

    static void MineFreeze()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EliteSystem.Clear();
        EnemyThreat.Reset();
        EnemyThreat.ForceShooting = true;
        RailMineLaser.AngleOverride = 20f;   // a tilted line: both its ends must be on screen
        BossRails.Reset();
        ScreenInfo.ClearOverride();
        FriendlyFire.OnSceneLoaded("gameS1");
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        startMenu.youAreInTutorial = false;
        moveBackGround.speed = 0f;
        Time.timeScale = 1f;
        float clock = 100f;
        SpawnSpace.ClockOverride = clock;
        var ship = new GameObject("~HintShip").transform;
        ship.position = new Vector3(-.5f, 1f, 0f);
        EliteSystem.PlayerOverride = ship;

        var cam = new GameObject("~HintCam").AddComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = 1080f / 2340f;
        cam.orthographicSize = CameraFit.GameplayHalfWidth / cam.aspect;
        cam.transform.position = new Vector3(0f, 0f, -10f);

        var def = EnemyRoster.One(0, EnemyRole.Mine);
        float x = enmiesOnBoard.WorldRailX(false);
        var rail = new GameObject("RailMineLane");
        rail.transform.position = new Vector3(x, 1f, 0f);
        rail.AddComponent<RailLaneScroller>();
        var mineGo = EnemyFactory.Create(def, new Vector3(x, 1f, 0f), Quaternion.identity);
        var brain = mineGo.GetComponent<EnemyBrain>();
        var mount = mineGo.AddComponent<RailMineMount>();
        mount.MountTo(rail.transform);
        mount.brain = brain;
        brain.TargetOverride = ship;

        var runner = NewRunner();
        runner.Tick(now, true, Low);
        // one running frame: the runner watches first (it updates before the run), then the mine and its laser
        System.Action step = () =>
        {
            clock += MineDt;
            SpawnSpace.ClockOverride = clock;
            brain.Step(MineDt);
            TestHarness.Send(mount, "LateUpdate");
            var fb = brain.GetComponent<EnemyFlipbook>();
            if (fb != null) fb.Advance(MineDt);
            if (brain.Laser != null) brain.Laser.Place();
        };

        RailMineLaser l = null;
        float time = 0f, armedAt = -1f, drawnAt = -1f, firedAt = -1f;
        bool aimFiredEarly = false;
        for (int i = 0; i < 60 * 12 && firedAt < 0f; i++)
        {
            if (runner.WatchMines(cam)) { firedAt = time; break; }
            step();
            time += MineDt;
            l = brain.Laser ?? l;
            if (l == null) continue;
            if (l.State == RailMineLaser.Phase.Aim && armedAt < 0f) armedAt = time;
            if (l.SightShown && drawnAt < 0f) drawnAt = time;
            if (l.State == RailMineLaser.Phase.Aim && !l.SightShown && runner.Showing) aimFiredEarly = true;
        }
        if (l == null || firedAt < 0f)
        {
            Check("a rail mine's warning line sets off its hint", false);
            Cleanup(runner, brain, rail, ship, cam);
            return;
        }
        float aimLeft = l.AimLeft;
        Check("the rail mine hint fires on the frame its warning line is first drawn (armed " + F(armedAt) + " s, line drawn " + F(drawnAt) +
              " s, hint " + F(firedAt) + " s: " + F(firedAt - drawnAt) + " s after the line, " + F(drawnAt - armedAt) + " s after the mine took aim)",
              !aimFiredEarly && drawnAt > armedAt && firedAt >= drawnAt && firedAt - drawnAt <= MineDt + 1e-4f && runner.Shown == HintId.MineLaser);
        Check("... its frozen frame: the line is drawn, both its ends and the mine on screen, still a warning (" + F(aimLeft) + " s of it to come)",
              l.State == RailMineLaser.Phase.Aim && l.SightShown && FirstTimeHintsRunner.LineInView(cam, l.From, l.To) &&
              FirstTimeHintsRunner.LineInView(cam, brain.transform.position, brain.transform.position) && !l.Live &&
              aimLeft >= RailMineLaser.AimSeconds * FirstTimeHintsRunner.MineAimShare && runner.HoldsWorld && runner.SelfPausing);

        // The freeze: the world's clock is held (moveBackGround: timeScale 0, so the brain gets no running frame); only
        // the per-frame placement runs. The line stays drawn and the beam never fires.
        float held = 0f;
        bool lineHeld = true;
        while (runner.HoldsWorld && held < 10f)
        {
            now += 1f / 30f;
            held += 1f / 30f;
            runner.Tick(now, true, Low);
            TestHarness.Send(l, "LateUpdate");
            lineHeld &= l.State == RailMineLaser.Phase.Aim && l.SightShown && !l.Live;
        }
        Check("the freeze holds " + F(held) + " s (" + FirstTimeHints.SelfPauseSeconds + " s), the warning line drawn the whole time, no beam",
              Mathf.Abs(held - FirstTimeHints.SelfPauseSeconds) <= 1f / 30f + 1e-3f && lineHeld && Mathf.Abs(l.AimLeft - aimLeft) < 1e-5f);

        // the world runs again: the beam fires only once the rest of the warning has run
        float ran = 0f;
        for (int i = 0; i < 120 && l.State == RailMineLaser.Phase.Aim; i++) { step(); ran += MineDt; }
        Check("after the freeze the pilot still gets the rest of the warning (" + F(ran) + " s, " + F(aimLeft) + " s left at the freeze) before the beam",
              l.State == RailMineLaser.Phase.Beam && ran >= aimLeft - MineDt - 1e-4f);

        // a line on screen that is no longer a warning (its beam burning) never sets the hint off
        Check("a mine whose beam is burning, or whose line is off screen, is no warning to freeze on",
              !FirstTimeHintsRunner.MineWarningShown(l) && !FirstTimeHintsRunner.LineInView(cam, new Vector3(0f, cam.orthographicSize + 1f, 0f), Vector3.zero));
        Cleanup(runner, brain, rail, ship, cam);
    }

    static string F(float v) { return v.ToString("F3"); }

    static void Cleanup(FirstTimeHintsRunner runner, EnemyBrain brain, GameObject rail, Transform ship, Camera cam)
    {
        if (brain != null && brain.Laser != null) brain.Laser.Cancel();
        if (brain != null) Object.DestroyImmediate(brain.gameObject);
        Object.DestroyImmediate(rail);
        Object.DestroyImmediate(ship.gameObject);
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(runner.gameObject);
        RailMineLasers.Clear();
        RailMineLaser.AngleOverride = null;
        EnemyThreat.ForceShooting = false;
        EnemyThreat.Reset();
        SpawnSpace.ClockOverride = null;
        EliteSystem.PlayerOverride = null;
        ClearBits();
    }

    static void BlinkEndsIt()
    {
        var runner = NewRunner();
        var enemy = new GameObject("~enemy").transform;
        runner.Tick(now, true, Low);
        runner.Fire(HintId.Blink, null, enemy);
        Step(runner, .4f, true, Low);
        Check("the first enemy closes in: the world holds (up to 2.5 s), the PAUSED glow bars are the chip's icon, the ring is on the enemy",
              runner.HoldsWorld && runner.Ring.enabled && runner.Glyph.gameObject.activeInHierarchy && !runner.Box.Find("BarA").GetComponent<Image>().enabled &&
              !runner.Box.Find("Icon").GetComponent<Image>().enabled);
        Step(runner, .2f, false, Low);
        Check("the finger lifts: still held, still free", runner.HoldsWorld && runner.FreePress);
        runner.Tick(now += 1f / 30f, true, new Vector2(5f, 5f));
        Check("a press somewhere else is the blink: the free freeze ends at once, and that press stays free until it lifts",
              !runner.SelfPausing && !runner.HoldsWorld && runner.FreePress && !runner.Ring.enabled);
        Step(runner, .5f, true, new Vector2(5f, 5f));
        Check("... for as long as it is held", runner.FreePress && !runner.HoldsWorld);
        Step(runner, .1f, false, Low);
        Check("... and the next press is an ordinary one", !runner.FreePress);
        Object.DestroyImmediate(enemy.gameObject);
    }

    // ---- the time-stopped chip: the PAUSED look ----------------------------------------------------------------------

    static void PausedLook()
    {
        Check("the PAUSED look is for a chip that holds the world, and for the Blink hint (its line is time stopping)",
              FirstTimeHintsRunner.PausedStyleFor(HintId.Blink, false) && FirstTimeHintsRunner.PausedStyleFor(HintId.MineLaser, true) &&
              FirstTimeHintsRunner.PausedStyleFor(HintId.Elite, true) && !FirstTimeHintsRunner.PausedStyleFor(HintId.MineLaser, false) &&
              !FirstTimeHintsRunner.PausedStyleFor(HintId.StarDust, false) && !FirstTimeHintsRunner.PausedStyleFor(HintId.OutOfPauses, false));

        var runner = NewRunner();
        runner.Tick(now, true, Low);
        runner.Fire(HintId.Blink);
        var def = FirstTimeHints.Def(HintId.Blink);
        Check("time stops for the Blink chip: it wears the PAUSED look", runner.Showing && runner.HoldsWorld && runner.PausedStyle);
        var glyph = runner.Glyph;
        var anim = runner.GlyphAnim;
        anim.Advance(0f);   // (edit mode runs no OnEnable: this starts its flipbook as showing it does in a run)
        Check("... its icon is the in-run PAUSED icon's own red-glow drawing (a Resources/PauseGlow variant), not the drawn bars",
              glyph.gameObject.activeInHierarchy && glyph.sprite != null && glyph.sprite.name.StartsWith("pausedGlow_") &&
              System.Array.IndexOf(PausedOverlayAnim.Glows(), anim.Rest) >= 0 &&
              !runner.Box.Find("BarA").GetComponent<Image>().enabled && !runner.Box.Find("BarB").GetComponent<Image>().enabled);
        Check("... with the icon's pop-in and glint flipbook (PausedOverlayAnim, its PauseGlowFx frames)",
              anim != null && anim.isActiveAndEnabled && PausedOverlayAnim.FramesFor(anim.Rest.name) != null &&
              anim.Shown == PausedOverlayAnim.FramesFor(anim.Rest.name)[0]);
        anim.Advance(PausedOverlayAnim.Tick * 1.01f);
        Sprite stretch = anim.Shown;
        anim.Advance(PausedOverlayAnim.Tick * 1.01f);
        Check("... squash, stretch, then the drawing at rest", stretch == PausedOverlayAnim.FramesFor(anim.Rest.name)[1] && anim.Shown == anim.Rest && anim.PopStep == 2);
        anim.Advance(1.6f + PausedOverlayAnim.Tick * .5f);
        Check("... and the idle glint sweeps it", anim.Shown != anim.Rest && anim.Shown.name.StartsWith(anim.Rest.name + "_"));

        var line = runner.Line;
        var tag = runner.Tag;
        var tagFill = tag.GetComponent<PausedLabelGradient>();
        Shadow tagContour = null, tagDrop = null;
        foreach (var e in tag.GetComponents<Shadow>()) { if (e is Outline) tagContour = e; else tagDrop = e; }
        Check("... a TIME STOPPED tab over it in PausedLabel's lettering: the logo face, the red fill (lighter on top), the white contour, the muted-red drop shadow",
              tag.gameObject.activeInHierarchy && tag.text == FirstTimeHintsRunner.TagCaption && tag.font == WorldBanner.OrbitronOrBuiltin() &&
              tagFill != null && tagFill.top == PausedLabel.FillTop && tagFill.bottom == PausedLabel.FillBottom &&
              tagContour != null && tagContour.effectColor == PausedLabel.Contour && tagDrop != null && tagDrop.effectColor == PausedLabel.DropShadow &&
              tag.fontSize >= AtlasLogToast.MinType && tag.rectTransform.anchorMin.y == 1f);
        Shadow lineOutline = null, lineShadow = null;
        foreach (var e in line.GetComponents<Shadow>()) { if (e is Outline) lineOutline = e; else lineShadow = e; }
        Check("... its line stays readable: the chip's own face, sentence case, white with the ink outline and an ink shadow, no logo lettering",
              line.GetComponent<PausedLabelGradient>() == null && line.color == Color.white && line.fontSize >= AtlasLogToast.MinType &&
              lineOutline != null && lineOutline.enabled && lineOutline.effectColor == AtlasLogUi.Ink && lineShadow != null && lineShadow.enabled && lineShadow.effectColor == AtlasLogUi.Ink &&
              line.text == FirstTimeHints.Rich(def.line, FirstTimeHintsRunner.Emphasis));
        Check("... its emphasis in the PAUSED red, lifted so it reads (over 5:1 on the chip's ink)",
              Contrast(FirstTimeHintsRunner.Emphasis, AtlasLogUi.Ink) >= 5f && FirstTimeHintsRunner.Emphasis.r > FirstTimeHintsRunner.Emphasis.g + .2f);
        Check("... a red accent along its foot", runner.Accent.enabled && runner.Accent.color == PausedLabel.FillTop);
        Check("... over PausedLabel's soft red halo", runner.Halo.enabled && runner.Halo.color == PausedLabel.Halo && runner.Halo.sprite != null &&
              runner.Halo.transform.GetSiblingIndex() < runner.Box.Find("Background").GetSiblingIndex());

        // the chip pops on PausedLabel's own ticks
        var popper = NewRunner();
        popper.Tick(now, true, Low);
        popper.Fire(HintId.MineLaser);
        popper.Tick(now, true, Low);
        Vector3 s0 = popper.Box.localScale;
        popper.Tick(now + PausedOverlayAnim.Tick * 1.5f, true, Low);
        Vector3 s1 = popper.Box.localScale;
        popper.Tick(now + PausedOverlayAnim.Tick * 2.5f, true, Low);
        Vector3 s2 = popper.Box.localScale;
        Check("a self-pause chip (the rail mine) pops in like the PAUSED caption: squash, stretch, rest",
              popper.PausedStyle && (Vector2)s0 == PausedLabel.SquashPose && (Vector2)s1 == PausedLabel.StretchPose && s2 == Vector3.one);
        popper.Dismiss();
        popper.Fire(HintId.StarDust);
        popper.Tick(now + 3f, true, Low);
        Check("a plain chip after it is plain again: no glow, no halo, no tab, no accent, no pop, its own words and type",
              popper.Showing && !popper.PausedStyle && !popper.Glyph.gameObject.activeSelf && !popper.Halo.enabled && !popper.Accent.enabled &&
              !popper.Tag.gameObject.activeSelf && popper.Box.localScale == Vector3.one &&
              popper.Line.text == FirstTimeHints.Rich(FirstTimeHints.Def(HintId.StarDust).line, TagPalette.Info));

        var already = NewRunner();
        worldRunning = false;
        already.Fire(HintId.Elite);
        Check("the elite chip with the pilot already paused (nothing held by the chip): plain", already.Showing && !already.HoldsWorld && !already.PausedStyle);

        string label = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/PausedLabel.cs"));
        string slam = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/PauseSlam.cs"));
        string chip = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/FirstTimeHintsRunner.cs"));
        string stars = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/moveStarsBackground.cs"));
        Check("one PAUSED family: the caption, the slam and the chip's tab all letter with PausedLabel.Letter; the icon and the chip roll PausedOverlayAnim's glows",
              label.Contains("Letter(text,") && slam.Contains("PausedLabel.Letter(") && chip.Contains("PausedLabel.Letter(") &&
              chip.Contains("PausedOverlayAnim.PickGlow()") && chip.Contains("AddComponent<PausedOverlayAnim>()") && stars.Contains("PausedOverlayAnim.Glows()") &&
              !slam.Contains("new Vector2(2.2f") && !chip.Contains("new Vector2(2.2f"));
        ClearBits();
    }

    // WCAG contrast ratio of two colours.
    static float Contrast(Color a, Color b)
    {
        float la = Lum(a), lb = Lum(b);
        return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
    }

    static float Lum(Color c) { return .2126f * c.linear.r + .7152f * c.linear.g + .0722f * c.linear.b; }

    static void Cap()
    {
        var runner = NewRunner();
        runner.Tick(now, true, Low);
        int held = 0;
        for (int i = 0; i < 8; i++)
        {
            // the same lesson again and again (as if the bit were cleared mid-run): the cap is per run, not per hint
            runner.SeenForTests(HintId.MineLaser, false);
            PlayerPrefs.DeleteKey(FirstTimeHints.KeyOf(HintId.MineLaser));
            runner.Fire(HintId.MineLaser);
            if (runner.HoldsWorld) held++;
            Step(runner, 5f, true, Low);
        }
        Check("at most " + FirstTimeHints.SelfPauseCap + " free freezes in one run (" + held + " of 8 held)", held == FirstTimeHints.SelfPauseCap && runner.SelfPausesUsed == FirstTimeHints.SelfPauseCap);
    }

    // ---- the tap that dismisses a chip ------------------------------------------------------------------------------

    static void ChipTap()
    {
        var runner = NewRunner();
        runner.Tick(now, false, Low);
        runner.Fire(HintId.Shield);
        Step(runner, .5f, false, Low);
        Vector2 chip = ChipCentre(runner);
        Check("the chip knows its own rect (with a finger's reach around it)", runner.ChipContains(chip) && !runner.ChipContains(chip + new Vector2(0f, -2000f)) &&
              runner.ChipContains(chip + new Vector2(0f, (AtlasLogToast.Height * .5f + FirstTimeHintsRunner.TapReach * .5f) * runner.Ui.scaleFactor)));
        Check("its tap area is at least the canvas's tap floor tall", AtlasLogToast.Height + 2f * FirstTimeHintsRunner.TapReach >= AtlasLogUi.TapUnits);

        // whatever the script order: the run's own scripts may ask before the runner has seen the press this frame
        TouchInput.PressedOverride = () => true;
        TouchInput.PositionOverride = () => chip;
        Check("a press landing on the chip, asked before the runner's own update: already on the chip, world held, press free",
              runner.PressOnChip && runner.HoldsWorld && runner.FreePress && FirstTimeHints.PressOnChip);
        runner.Tick(now += 1f / 30f, true, chip);
        Check("the tap puts the chip out", !runner.Showing);
        Check("... and is nothing else while the finger is down: the world is held, the press is free, the ship is not steered",
              runner.PressOnChip && runner.HoldsWorld && runner.FreePress);
        Step(runner, .3f, true, chip);
        Check("... however long it is held", runner.PressOnChip && runner.HoldsWorld);
        TouchInput.PressedOverride = () => false;
        runner.Tick(now += 1f / 30f, false, chip);
        Check("the finger lifts: nothing is held any more", !runner.PressOnChip && !runner.HoldsWorld && !runner.FreePress);

        // a press anywhere else while a chip is up is an ordinary press
        runner.Fire(HintId.StarDust);
        Step(runner, .3f, false, Low);
        Vector2 away = ChipCentre(runner) + new Vector2(0f, -2000f);
        TouchInput.PressedOverride = () => true;
        TouchInput.PositionOverride = () => away;
        Check("a press off the chip is an ordinary press (nothing held, nothing free), and the chip stays",
              !runner.PressOnChip && !runner.HoldsWorld && !runner.FreePress);
        runner.Tick(now += 1f / 30f, true, away);
        Check("... the chip stays up", runner.Showing && !runner.PressOnChip);
        TouchInput.PressedOverride = null;
        TouchInput.PositionOverride = null;
    }

    static void Side()
    {
        var runner = NewRunner();
        float h = ScreenInfo.Height;
        runner.Tick(now, true, new Vector2(100f, h * .2f));
        runner.Fire(HintId.StarDust);
        Step(runner, .4f, true, new Vector2(100f, h * .2f));
        Canvas.ForceUpdateCanvases();
        Check("finger low: the chip is in the top band", !runner.AtBottom && runner.Box.anchorMin.y == 1f);
        Step(runner, .2f, true, new Vector2(100f, h * .7f));
        Check("finger high (above 46 % of the screen): the chip moves to the bottom strip, never under the finger", runner.AtBottom && runner.Box.anchorMin.y == 0f);
        Rect strip = AtlasLogToast.StripUnits(ScreenInfo.Size, ScreenInfo.SafeArea, Mathf.Max(runner.Ui.scaleFactor, .0001f), AdManager.BannerReserveUnits(Mathf.Max(runner.Ui.scaleFactor, .0001f)));
        Check("... AtlasLogToast's strip, lifted by its tap reach so the whole tap area stays over the safe area's bottom",
              Mathf.Abs(runner.Box.anchoredPosition.y - (strip.yMin + FirstTimeHintsRunner.BottomLift)) < .5f && Mathf.Abs(runner.Box.sizeDelta.x - strip.width) < .5f &&
              AtlasLogToast.BottomMargin + FirstTimeHintsRunner.BottomLift >= FirstTimeHintsRunner.TapReach);
        Step(runner, .2f, false, new Vector2(100f, h * .7f));
        Check("the finger lifts: it stays where it was (no jumping about while paused)", runner.AtBottom);
        Step(runner, .2f, true, new Vector2(100f, h * .3f));
        Check("finger low again: back to the top band", !runner.AtBottom && runner.Box.anchorMin.y == 1f);
    }

    static void RunOver()
    {
        var runner = NewRunner();
        runner.Tick(now, true, Low);
        runner.Fire(HintId.Elite);
        runner.Fire(HintId.StarDust);
        Check("mid-lesson", runner.HoldsWorld && runner.Showing && runner.Queued == 1);
        runner.Clear();
        Check("the run ends (death, the kill cam): nothing holds the world, no chip, nothing waits",
              !runner.HoldsWorld && !runner.FreePress && !runner.Showing && runner.Queued == 0 && !runner.Ring.enabled);
        Object.DestroyImmediate(runner.gameObject);
        Check("with no runner (every hint seen, or outside a run) the run is asked nothing",
              !FirstTimeHints.HoldsWorld && !FirstTimeHints.FreePress && !FirstTimeHints.PressOnChip);
        ClearBits();
    }

    // ---- the run's hooks ---------------------------------------------------------------------------------------------

    static void Hooks()
    {
        string clock = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Gameplay/moveBackGround.cs"));
        string pauses = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Core/score.cs"));
        string ship = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs"));
        string slam = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/PauseSlam.cs"));
        Check("the world's clock asks before anything else whether a hint holds it",
              clock.Contains("FirstTimeHints.HoldsWorld") && clock.IndexOf("FirstTimeHints.HoldsWorld") < clock.IndexOf("TouchInput.IsPressed && !buttonClicks.playerDied"));
        Check("a press during a self-pause, or on a chip, never spends a pause (score, movePlayer's blink, the pause slam)",
              pauses.Contains("FirstTimeHints.FreePress && TouchInput.IsPressed") && ship.Contains("!FirstTimeHints.FreePress") && slam.Contains("FirstTimeHints.FreePress"));
        Check("a press on a chip never steers or blinks the ship", ship.Contains("if (FirstTimeHints.PressOnChip) return;"));
        Check("the runner updates before the run's own scripts", typeof(FirstTimeHintsRunner).GetCustomAttributes(typeof(DefaultExecutionOrder), false).Length == 1);
        Check("it only rides along in a real run's scene", FirstTimeHintsRunner.RunScene == "gameS1");
    }
}
