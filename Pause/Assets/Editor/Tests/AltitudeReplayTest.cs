using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// DYING DOWN LOW, THEN REPLAY OR HOME (playtest 2026-11-30: "the replay button doesnt work i think once in decent mode and
// you die?", and "speed is at 2 vs 20?"). The altitude change (docs/altitude-change.md) is a set of statics stepped by the
// live backdrop; a run can end at any beat of it. For a death at every beat -- the dive, the low pass, the wind-down's
// "ASCENDING", the climb; on Desert and Tide the denied climb's "ASCENDING" card, the glitch, "ASCENT DENIED" (the jolt, the
// music cut), the 15 s warning down low, the low boss fight and the "ALTITUDE RESTORED" climb -- and for both ways out
// (REPLAY: buttonClicks.PrepareReplay then the gameS1 reload; HOME: BackNavigator.GoHome then startS4):
//
//   1  the death freezes the pass where it is (scaled time 0)
//   2  the results' buttons can take the tap: no canvas the altitude change puts up (the banner, the glitch card) holds a
//      raycast target, so nothing over PopUpCanvas can swallow it
//   3  the moment the way out is pressed the dying run stands still: Replay / Home set timeScale 1 and clear the dead flag
//      BEFORE the scene goes (GameStateReset.Clear), and the pass must not run on through that frame (no zoom, no banner, no
//      speed written, no shell fired) -- it is let go there and then
//   4  the reload (the backdrop's teardown, as Unity runs it) throws nothing, and every altitude static is back at rest: no
//      hold on the speed, cruise, no hostility, no spawn hold, no x1.5, no shower, no glitch, no alarm, no music duck, no
//      roll / shadow / stand-in, no cannon on the ground, no low boss patch, no DESCENT RUSH state
//   5  the next run (Replay's) is a normal one: the ramp may run (nothing holds the speed), its own pass comes at its own
//      time, holds HUD 20 down low and gives back EXACTLY the speed it came down with
//
// And THE LOW SPEED IS 20: from any speed -- a DESCENT RUSH pass a few seconds into the level (a stock ship at HUD 2), a
// fast ship (HUD 33), the cap -- the HUD reads 20 for the whole pass and the climb restores the stored speed exactly.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeReplayTest.Run
public static class AltitudeReplayTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ALTREPLAY] PASS  " : "[ALTREPLAY] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    // the fake level the override reports (blocked follows the real dead flag, as AltitudeChange.Read does)
    static float clock, secondsLeft;
    static bool live, forceClimb, bossNear, bossRunning;
    static int banners;
    static readonly List<string> errors = new List<string>();

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        bool savedEnabled = AltitudeTuning.Enabled;
        Application.logMessageReceived += Catch;
        try
        {
            AltitudeTuning.Enabled = true;
            AltitudeSpeed.Enabled = true;
            AltitudeChange.InputOverride = () => new AltitudeInput
            {
                live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning,
                blocked = buttonClicks.playerDied,
            };
            AltitudeChange.BannerOverride = s => banners++;
            BackNavigator.LoadScene = s => { };   // (Home: the load itself is the teardown below)

            LowSpeedIs20();
            foreach (bool home in new[] { false, true })
            {
                string way = home ? "HOME" : "REPLAY";
                foreach (var beat in Beats("Frost")) DieAt("Frost", beat, way);
                foreach (var beat in Beats("Desert")) DieAt("Desert", beat, way);
                if (TestHarness.FullLane || !home) foreach (var beat in Beats("Tide")) DieAt("Tide", beat, way);
            }
        }
        finally
        {
            Application.logMessageReceived -= Catch;
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            BackNavigator.ResetHooks();
            AltitudeShipFx.ShipOverride = null;
            EliteSystem.PlayerOverride = null;
            AltitudeChange.Reset();
            EliteSystem.Clear();
            AltitudeTuning.Enabled = savedEnabled;
            AltitudeSpeed.Enabled = true;
            moveBackGround.speed = savedSpeed;
            buttonClicks.playerDied = false;
            Time.timeScale = 1f;
            WorldManager.ClearReplayWorld();
            foreach (string w in new[] { "Frost", "Desert", "Tide" }) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[ALTREPLAY] failures: " + fails);
        return fails;
    }

    static void Catch(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) errors.Add(type + ": " + message);
    }

    // ------------------------------------------------------------------ fixtures --

    // A new gameS1 with `world`'s backdrop. `reset`: AltitudeChange.Reset first, as the other suites do; false: the new
    // scene's first backdrop frame is left to pick the statics up, as in play after a reload.
    static WorldBackdrop Fresh(string world, bool reset = true)
    {
        EliteSystem.Clear();
        if (reset) AltitudeChange.Reset();
        live = false; forceClimb = bossNear = bossRunning = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        SpeedRamp.ResetBoost();
        HitSlowdown.Clear();
        var vars = BackdropVariants.For(world);
        vars.Reset();
        vars.Seed(23);
        vars.Force = 1;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        AltitudeShipFx.ShipOverride = FakeShip();
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        AltitudeSpeed.ResetCounters();
        return wb;
    }

    static GameObject FakeShip()
    {
        var tex = new Texture2D(8, 8);
        var go = new GameObject("~FakeShip");
        go.transform.position = new Vector3(0f, -3.2f, 0f);
        go.AddComponent<SpriteRenderer>().sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 8f);
        return go;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - at); live = true; }

    static void Step(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            each?.Invoke();
        }
    }

    // Steps until `done` (or `most` seconds): true when it got there.
    static bool StepUntil(WorldBackdrop wb, System.Func<bool> done, float most, System.Action each = null)
    {
        for (float t = 0f; t < most; t += Dt)
        {
            if (done()) return true;
            Step(wb, Dt, each);
        }
        return done();
    }

    static int Hud => Mathf.RoundToInt(moveBackGround.speed * 100f);

    // Down to low altitude from cruise; `each` sees every frame.
    static bool Descend(WorldBackdrop wb, string world, System.Action each = null)
    {
        var plan = AltitudeTuning.For(world);
        Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
        return StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Low, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 2f, each);
    }

    // ------------------------------------------------------------------ the beats --

    struct Beat
    {
        public string name;
        public System.Func<WorldBackdrop, bool> reach;   // drives a fresh visit to the beat; true when it is there
    }

    static IEnumerable<Beat> Beats(string world)
    {
        var plan = AltitudeTuning.For(world);
        bool lowBoss = AltitudeTuning.LowBoss(world);
        yield return new Beat
        {
            name = "the dive",
            reach = wb =>
            {
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                return StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Dive && AltitudeChange.Pass.MoveProgress > .4f, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
            },
        };
        yield return new Beat
        {
            name = "the low pass (hostile, cannons up)",
            reach = wb => Descend(wb, world) && StepUntil(wb, () => AltitudeChange.Hostile, 2f) && AfterSeconds(wb, 3f) && AltitudeChange.Hostile,
        };
        if (!lowBoss)
        {
            yield return new Beat
            {
                name = "the wind-down ('ASCENDING')",
                reach = wb =>
                {
                    if (!Descend(wb, world)) return false;
                    Level(plan.climbAt - AltitudeTuning.WindDownSeconds + .3f);
                    return StepUntil(wb, () => AltitudeChange.Pass.WindDown && AltitudeChange.Phase == AltitudePhase.Low, 1f);
                },
            };
            yield return new Beat
            {
                name = "the climb",
                reach = wb =>
                {
                    if (!Descend(wb, world)) return false;
                    Level(plan.climbAt + .05f);
                    return StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Climb && AltitudeChange.Pass.MoveProgress > .3f, AltitudeTuning.ClimbSeconds);
                },
            };
            yield break;
        }
        float attempt = WorldManager.BaselineWorldSeconds - AltitudeTuning.LowBossAttemptLead;
        yield return new Beat
        {
            name = "the denied climb's 'ASCENDING' card",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - AltitudeGlitchText.AscendLead + .1f);
                return StepUntil(wb, () => AltitudeGlitchText.Current == AltitudeGlitchText.Stage.Ascend, 1f);
            },
        };
        yield return new Beat
        {
            name = "the glitch (the pull-up, before the lock)",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - AltitudeGlitchText.AscendLead + .1f);
                return StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Stall && AltitudeGlitchText.Glitching && AltitudeChange.Pass.Locks == 0, AltitudeGlitchText.AscendLead + .5f) &&
                       AfterSeconds(wb, .3f) && AltitudeChange.Pass.Locks == 0;
            },
        };
        yield return new Beat
        {
            name = "'ASCENT DENIED' (the jolt, the alarm, the music cut)",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - .1f);
                return StepUntil(wb, () => AltitudeChange.Pass.Locks > 0 && AltitudeDenied.Active && AltitudeDenied.Ducking, 2f) && AfterSeconds(wb, .1f) && AltitudeDenied.Ducking;
            },
        };
        yield return new Beat
        {
            name = "the 15 s boss warning down low",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - .1f);
                if (!StepUntil(wb, () => AltitudeChange.Pass.Locked && AltitudeChange.Phase == AltitudePhase.Low, 3f)) return false;
                bossNear = true;
                return AfterSeconds(wb, 1f) && AltitudeChange.Hostile && AltitudeChange.LowBossAhead;
            },
        };
        yield return new Beat
        {
            name = "the low boss fight",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - .1f);
                if (!StepUntil(wb, () => AltitudeChange.Pass.Locked && AltitudeChange.Phase == AltitudePhase.Low, 3f)) return false;
                bossNear = true; bossRunning = true;
                return AfterSeconds(wb, 1f) && AltitudeChange.LowBossFight && AltitudeChange.Pass.PassOver;
            },
        };
        yield return new Beat
        {
            name = "the 'ALTITUDE RESTORED' climb",
            reach = wb =>
            {
                if (!Descend(wb, world)) return false;
                Level(attempt - .1f);
                if (!StepUntil(wb, () => AltitudeChange.Pass.Locked && AltitudeChange.Phase == AltitudePhase.Low, 3f)) return false;
                bossNear = true; bossRunning = true;
                AfterSeconds(wb, .5f);
                bossNear = false; bossRunning = false; forceClimb = true;
                return StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Climb && AltitudeChange.Pass.Restores > 0 && AltitudeChange.Pass.MoveProgress > .2f, AltitudeTuning.ForcedClimbSeconds);
            },
        };
    }

    static bool AfterSeconds(WorldBackdrop wb, float s) { Step(wb, s); return true; }

    // ------------------------------------------------------------------ dying at a beat --

    static void DieAt(string world, Beat beat, string way)
    {
        string tag = world + ", died in " + beat.name + ", " + way;
        var wb = Fresh(world);
        moveBackGround.speed = .3317f;
        bool there = beat.reach(wb);
        Check(tag + ": the beat is reached (" + AltitudeChange.Phase + ")", there);
        if (!there) return;

        // 1  the death: the world is frozen (moveBackGround parks timeScale at 0), the pass holds
        buttonClicks.playerDied = true;
        Time.timeScale = 0f;
        var phase = AltitudeChange.Phase;
        float phaseTime = AltitudeChange.Pass.PhaseTime, scale = AltitudeChange.Pass.Scale, speed = moveBackGround.speed;
        Step(wb, .5f);
        Check(tag + ": the death freezes the pass where it is (" + phase + ")",
              AltitudeChange.Phase == phase && AltitudeChange.Pass.PhaseTime == phaseTime && AltitudeChange.Pass.Scale == scale && moveBackGround.speed == speed);

        // 2  the results' buttons can take the tap: the altitude change's own canvases are up (as they would be in play) and
        //    none of them holds anything a raycast can hit
        var views = BuildViews();
        var popUp = PopUp(out var replay);
        string blocker = Blocker(popUp);
        Check(tag + ": nothing over the results takes the tap (" + (blocker ?? "no raycast target above PopUpCanvas") + "), the Replay button is live",
              blocker == null && replay.IsInteractable() && replay.enabled && replay.gameObject.activeInHierarchy);

        // 3  the way out is pressed: GameStateReset.Clear unfreezes time and clears the dead flag before the scene goes, and
        //    the dying run must not run on through that last frame
        errors.Clear();
        int bannersBefore = banners, shells = GroundCannons.ShellsFired, holds = AltitudeSpeed.Holds;
        speed = moveBackGround.speed; scale = AltitudeChange.Pass.Scale;
        if (way == "HOME") BackNavigator.GoHome();
        else buttonClicks.PrepareReplay();
        float speedAfterPress = moveBackGround.speed;
        Check(tag + ": the press unfreezes time and clears the dead flag (" + Time.timeScale + ")", Time.timeScale == 1f && !buttonClicks.playerDied);
        for (int f = 0; f < 3; f++) wb.Step(Dt);   // the frame(s) before the load lands
        float after = Current(wb);
        Check(tag + ": the dying run stands still once the way out is pressed: no zoom (" + scale.ToString("0.000") + " -> " + after.ToString("0.000") +
              "), no banner (" + (banners - bannersBefore) + "), no shell (" + (GroundCannons.ShellsFired - shells) + "), no speed written (HUD " +
              Mathf.RoundToInt(speedAfterPress * 100f) + " -> " + Hud + "), no new hold (" + (AltitudeSpeed.Holds - holds) + ")",
              banners == bannersBefore && GroundCannons.ShellsFired == shells && moveBackGround.speed == speedAfterPress && AltitudeSpeed.Holds == holds &&
              (after == scale || after == 1f));

        // 4  the scene goes: the backdrop's teardown runs as it does in play (OnDestroy), then everything is gone
        int resetFailures = AltitudeChange.ResetFailures;
        Teardown(wb, views, popUp);
        Check(tag + ": the teardown throws nothing, every part lets go (" + (AltitudeChange.ResetFailures - resetFailures) + " failed)" +
              (errors.Count > 0 ? " -- " + string.Join(" | ", errors) : ""), errors.Count == 0 && AltitudeChange.ResetFailures == resetFailures);
        AtRest(tag);

        // 5  the next run (Replay's; Home's next PLAY is the same) is a normal one, with its own pass
        if (way == "REPLAY") NextRun(world, tag);
    }

    static float Current(WorldBackdrop wb) { return wb != null && wb.Current != null ? wb.Current.GroundScale : 1f; }

    // The views the altitude change puts up in play (built by hand: edit mode draws nothing): the banner card and the glitch card.
    static List<GameObject> BuildViews()
    {
        var made = new List<GameObject>();
        foreach (var t in new[] { typeof(WorldBanner), typeof(AltitudeGlitchText) })
        {
            var build = t.GetMethod("Build", Stat, null, System.Type.EmptyTypes, null);
            var mb = build != null ? build.Invoke(null, null) as MonoBehaviour : null;
            if (mb != null)
            {
                made.Add(mb.gameObject);
                foreach (var tr in mb.GetComponentsInChildren<Transform>(true)) tr.gameObject.SetActive(true);   // every part shown, as at its fullest
            }
        }
        return made;
    }

    // gameS1's results canvas, as the scene has it: screen-space overlay, sorting order 1, a GraphicRaycaster, the Replay button.
    static Canvas PopUp(out Button replay)
    {
        var go = new GameObject("PopUpCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 1;
        var b = new GameObject("Replay", typeof(RectTransform), typeof(Image), typeof(Button));
        b.transform.SetParent(go.transform, false);
        replay = b.GetComponent<Button>();
        replay.interactable = true;
        return c;
    }

    // The first raycast target on a raycasting canvas drawn over the results (null: none).
    static string Blocker(Canvas popUp)
    {
        // (edit mode: plain active / enabled flags -- isActiveAndEnabled is only kept for [ExecuteAlways] behaviours)
        foreach (var gr in Object.FindObjectsByType<GraphicRaycaster>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var c = gr.GetComponent<Canvas>();
            if (c == null || c == popUp || !gr.enabled || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < popUp.sortingOrder) continue;
            foreach (var g in c.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.raycastTarget || !g.enabled || !g.gameObject.activeInHierarchy) continue;
                var cg = g.GetComponentInParent<CanvasGroup>();
                if (cg != null && !cg.blocksRaycasts) continue;
                return c.name + "/" + g.name;
            }
        }
        return null;
    }

    static void Teardown(WorldBackdrop wb, List<GameObject> views, Canvas popUp)
    {
        // Unity's unload calls the backdrop's OnDestroy (edit mode does not, so it is called as the unload would)
        var onDestroy = typeof(WorldBackdrop).GetMethod("OnDestroy", Inst);
        try { onDestroy.Invoke(wb, null); }
        catch (TargetInvocationException e) { errors.Add("WorldBackdrop.OnDestroy threw " + e.InnerException); }
        foreach (var v in views) if (v != null) Object.DestroyImmediate(v);
        if (popUp != null) Object.DestroyImmediate(popUp.gameObject);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    // Every altitude static back at rest.
    static void AtRest(string tag)
    {
        var bad = new List<string>();
        void Need(string what, bool ok) { if (!ok) bad.Add(what); }
        Need("speed hold let go", !AltitudeSpeed.Held);
        Need("cruise", AltitudeChange.Phase == AltitudePhase.Cruise);
        Need("no set kept", AltitudeChange.Set == null);
        Need("ground at 1", AltitudeChange.GroundScale == 1f && AltitudeChange.Depth == 0f);
        Need("not hostile", !AltitudeChange.Hostile && !AltitudeChange.Rewarding);
        Need("no spawn hold", !AltitudeChange.SuspendsSpawning && AltitudeChange.EliteGapRate == 1f);
        Need("no x1.5 / shower", AltitudeChange.ScoreBonus == 1f && AltitudeChange.DustRate == 1f);
        Need("no low boss", !AltitudeChange.LowBossFight && !AltitudeChange.LowBossAhead);
        Need("no glitch card", !AltitudeGlitchText.Active);
        Need("no alarm", !AltitudeDenied.Active && AltitudeDenied.Shake == 0f && !AltitudeDenied.Ducking);
        Need("music open", !AltitudeFeel.Ducked && !AltitudeFeel.Sweeping && !AltitudeFeel.PatternRunning);
        Need("no roll", AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None && !AltitudeShipFx.RollShield && AltitudeShipFx.StandIn == null);
        Need("no ship shadow", AltitudeShipFx.ShadowRoot == null);
        Need("no pull, no ghosts", !AltitudeShipFx.Grabbing && AltitudeShipFx.PullOffset == Vector2.zero && AltitudeShipFx.Shake == 0f && !AltitudeSwallow.Sinking && AltitudeSwallow.GhostsOn == 0 && AltitudeSfx.PullLevel == 0f);
        Need("no clouds, no pitch, no flare", AltitudeChange.Clouds == null && AltitudeShipFx.Pitch == 0f && AltitudeShipFx.EngineFlare == 1f && !AltitudeChange.DiveShield);
        Need("no cannons", GroundCannons.ActiveCannons == 0 && GroundCannons.Holder == null && !GroundCannons.Busy && GroundCannons.BoomsPending == 0);
        Need("no dogfight", EliteDogfight.Entered == 0 && !EliteDogfight.CannonsTurn);
        Need("no low boss patch", LowBossEmergence.Anchor == null);
        Need("time runs, pilot alive", Time.timeScale == 1f && !buttonClicks.playerDied);
        Check(tag + ": every altitude static is at rest after the teardown" + (bad.Count > 0 ? " -- NOT: " + string.Join(", ", bad) : ""), bad.Count == 0);
    }

    static void NextRun(string world, string tag)
    {
        var wb = Fresh(world, false);
        moveBackGround.speed = .02f;   // a run's start (a stock ship: HUD 0, ramping)
        Level(5f);
        Step(wb, .5f);
        Check(tag + ": the next run starts at cruise with nothing holding its speed (the ramp may run)",
              AltitudeChange.Phase == AltitudePhase.Cruise && !AltitudeSpeed.Held && !AltitudeChange.SuspendsSpawning && !AltitudeChange.Hostile && moveBackGround.speed == .02f);
        int lowFrames = 0, off20 = 0;
        bool down = Descend(wb, world);
        Step(wb, 3f, () => { if (AltitudeChange.Phase == AltitudePhase.Low) { lowFrames++; if (Hud != 20) off20++; } });
        Check(tag + ": ... its own pass comes and holds HUD 20 down low (" + off20 + " of " + lowFrames + " frames off 20, now " + Hud + ")",
              down && lowFrames > 0 && off20 == 0 && AltitudeSpeed.Held && AltitudeSpeed.Holds == 1);
        if (AltitudeTuning.LowBoss(world)) forceClimb = true; else Level(AltitudeTuning.For(world).climbAt + .05f);
        StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Done, AltitudeTuning.ClimbSeconds + 1f);
        Check(tag + ": ... and the climb gives back exactly the speed it came down with (" + moveBackGround.speed + ")",
              AltitudeChange.Phase == AltitudePhase.Done && moveBackGround.speed == .02f && !AltitudeSpeed.Held);
    }

    // ------------------------------------------------------------------ the low speed is 20 --

    // From any speed the HUD reads 20 for the whole pass, and the climb restores the stored speed exactly.
    static void LowSpeedIs20()
    {
        foreach (string world in new[] { "Frost", "Desert" })
            foreach (float before in new[] { .02f, .15f, .3317f, SpeedRamp.Cap })
            {
                string tag = world + ", HUD " + Mathf.RoundToInt(before * 100f) + " at the dive";
                var wb = Fresh(world);
                moveBackGround.speed = before;
                int lowFrames = 0, off20 = 0;
                System.Action each = () =>
                {
                    if (AltitudeChange.Phase != AltitudePhase.Low && AltitudeChange.Phase != AltitudePhase.Stall) return;
                    lowFrames++;
                    if (Hud != 20) off20++;
                };
                bool down = Descend(wb, world, each);
                Step(wb, 4f, each);
                Check(tag + ": HUD 20 down low, every frame (" + off20 + " of " + lowFrames + " off; now " + Hud + "), the speed it came down with stored (" + AltitudeSpeed.Stored + ")",
                      down && lowFrames > 0 && off20 == 0 && AltitudeSpeed.Held && AltitudeSpeed.Stored == before);
                if (AltitudeTuning.LowBoss(world)) forceClimb = true; else Level(AltitudeTuning.For(world).climbAt + .05f);
                bool monotone = true; float last = moveBackGround.speed;
                StepUntil(wb, () => AltitudeChange.Phase == AltitudePhase.Done, AltitudeTuning.ClimbSeconds + 1f, () =>
                {
                    float d = moveBackGround.speed - last;
                    if (before >= AltitudeTuning.LowSpeed ? d < -1e-6f : d > 1e-6f) monotone = false;
                    last = moveBackGround.speed;
                });
                Check(tag + ": the climb eases straight back to EXACTLY the stored speed (" + moveBackGround.speed + "), the hold let go",
                      AltitudeChange.Phase == AltitudePhase.Done && moveBackGround.speed == before && !AltitudeSpeed.Held && monotone);
            }
    }
}
