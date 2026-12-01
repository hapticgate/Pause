using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The cold open hands its flight over to the first real run through the game's own gateway (ColdOpenHandOff,
// docs/tutorial.md "The hand-off"): the ship dives into the portal in the cold open and flies out of the run's portal
// arrival. Measured across the hand-off, on phone and tablet shapes: the cold open played to its end over the real
// home scene, then the real run scene staged on the same device.
//   - the load: gameS1 is asked for once, at the cold open's first frame, activation held; it is switched on only at
//     the end, after the plan is set;
//   - the camera: the cold open has zoomed out to exactly the run's view (size delta 0);
//   - the sky: the same Space variant and orientation, every tile layer at the scroll it had reached (offset delta 0),
//     at the same speed;
//   - the gateway: it opens at the cold open's ship, the ship dives in, and only then is the run asked for; the run
//     (pinned to Space) plays its portal arrival at the same place in the view (delta under a pixel), already open, and
//     the ship comes out of it: the same hull, the same size on screen, the same perch above the finger; no READY /
//     GO, no second SPACE banner;
//   - the finger: a hold carried over the load keeps the arrival playing and the ship comes out onto it, still held;
//   - the HUD: the cover dissolves, the pips fly onto the HUD's own pause counter;
//   - the music: the cold open has no song of its own (the old tutorial's track is gone); the run's song rises.
// A frame-time measurement of the activation itself needs Play mode on a device; it is not in this suite.
public static class ColdOpenHandOffTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[HANDOFF] PASS  " : "[HANDOFF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool simWas = GateAudio.Simulate;
        var muteWas = GateAudio.MutedSource;
        var preloadWas = ColdOpen.BeginPreload;
        var runWas = ColdOpen.LoadRun;
        var doneWas = ColdOpen.Completed;
        var sceneWas = ColdOpenHandOff.ActiveScene;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.MutedSource = () => false;
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 0);
            PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
            DeveloperUnlocks.SetEnabled(false);
            SoundSettings.SetMusicOn(true);
            SoundSettings.SetMusicVolume(1f);
            Curves();
            NoSong();
            foreach (string device in new[] { "and-1080x2340-notch", "and-480x854", "tab-1600x2560" }) Across(device);
            Wiring();
        }
        finally
        {
            GateAudio.Simulate = simWas; GateAudio.MutedSource = muteWas; GateAudio.Reset();
            ColdOpen.BeginPreload = preloadWas; ColdOpen.LoadRun = runWas; ColdOpen.Completed = doneWas;
            ColdOpenHandOff.ActiveScene = sceneWas;
            ColdOpenHandOff.Clear();
            if (ColdOpenHandOff.Live != null) ColdOpenHandOff.Live.Finish();
            WorldManager.ClearReplayWorld();
            TouchInput.PressedOverride = null; TouchInput.PositionOverride = null; TouchInput.EndCarry();
            IntroAudio.Reset(); ColdOpenAudio.Reset(); MenuMusic.Reset(); Haptics.ResetHooks();
            IntroLaunch.Reset(); MenuBackdropSelection.ResetForTests(); MenuBackdrop.RateScale = 1f;
        }
        SoundSettings.Apply();
        Debug.Log("[HANDOFF] failures: " + fails);
        return fails;
    }

    static bool Near(float a, float b, float eps) { return Mathf.Abs(a - b) <= eps; }

    // ---- the curves ----------------------------------------------------------------------------------------------

    static void Curves()
    {
        bool cover = true, pips = true, gate = true, dive = true;
        float lastCover = 1f, lastPip = 0f, lastGate = 0f, lastDive = 1f;
        for (float t = 0f; t <= 1.2f; t += 1f / 120f)
        {
            float c = ColdOpenHandOff.CoverAlpha(t), p = ColdOpenHandOff.PipK(t), g = ColdOpenHandOff.ExitPortalScale(t), d = ColdOpenHandOff.ExitShipScale(t);
            cover &= c <= lastCover + 1e-4f && c >= 0f;
            pips &= p >= lastPip - 1e-4f && p <= 1.0001f;
            gate &= g >= 0f && (t > ColdOpenHandOff.ArrivalHeadStart + .02f ? Mathf.Abs(g - lastGate) < 1e-5f : g >= lastGate - .02f);
            dive &= d <= lastDive + 1e-4f && d >= 0f && d <= 1f;
            lastCover = c; lastPip = p; lastGate = g; lastDive = d;
        }
        float head = ColdOpenHandOff.ArrivalHeadStart;
        Check("the cold open's gateway is the arrival's own opening, held open: from nothing to exactly what the run's arrival shows as the ship starts out of it (" + head.ToString("F2") + " s)",
              gate && ColdOpenHandOff.ExitPortalScale(0f) < 1e-4f && head == PortalArrivalTimeline.EmergeFrom &&
              ColdOpenHandOff.ExitPortalScale(ColdOpenHandOff.ExitSeconds) == PortalArrivalTimeline.PortalScale(head) && ColdOpenHandOff.ExitPortalScale(ColdOpenHandOff.ExitSeconds) > .9f &&
              ColdOpenHandOff.ExitPortalAlpha(ColdOpenHandOff.ExitSeconds) == PortalArrivalTimeline.PortalAlpha(head) && ColdOpenHandOff.ExitPortalAlpha(ColdOpenHandOff.ExitSeconds) > .99f);
        Check("the ship dives in only once the gateway is open, down to the size the arrival brings it out at, and is gone before the run is asked for (" + ColdOpenHandOff.ExitSeconds + " s)",
              dive && ColdOpenHandOff.ExitShipScale(0f) == 1f && ColdOpenHandOff.ExitShipScale(ColdOpenHandOff.ExitDiveFrom) == 1f && ColdOpenHandOff.ExitPortalScale(ColdOpenHandOff.ExitDiveFrom) > .5f &&
              Near(ColdOpenHandOff.ExitShipScale(ColdOpenHandOff.ExitDiveTo - 1e-4f), PortalArrivalTimeline.ShipFromScale, .01f) && ColdOpenHandOff.ExitShipScale(ColdOpenHandOff.ExitDiveTo) == 0f &&
              ColdOpenHandOff.ExitDiveTo < ColdOpenHandOff.ExitSeconds && ColdOpenHandOff.ExitSeconds <= 1.5f);
        Check("the cover only ever fades: full at the switch, gone 0.55 s later", cover && ColdOpenHandOff.CoverAlpha(0f) == 1f && ColdOpenHandOff.CoverAlpha(ColdOpenHandOff.FadeSeconds) == 0f);
        Check("the pips fly onto the counter and are gone when they get there", pips && ColdOpenHandOff.PipK(ColdOpenHandOff.PipSeconds) == 1f &&
              ColdOpenHandOff.PipAlpha(0f) == 1f && ColdOpenHandOff.PipAlpha(ColdOpenHandOff.PipSeconds * 1.2f) == 0f);
        Check("the zoom to the run's view is done when the pilot gets the ship", ColdOpen.ZoomK(0f) == 0f && ColdOpen.ZoomK(ColdOpen.ZoomSeconds) == 1f &&
              ColdOpen.ZoomSeconds <= ColdOpenSim.BarsDropSeconds);
    }

    // ---- no song ------------------------------------------------------------------------------------------------

    // The cold open plays no music of its own (the old tutorial's track took away from the intro): the home music the
    // intro started plays on under it, and the cold open's own sounds are still there.
    static void NoSong()
    {
        Check("the old tutorial's song is gone from the build", Resources.Load<AudioClip>("Audio/Tutorial") == null &&
              !File.Exists("Assets/Resources/Audio/Tutorial.wav") && !File.Exists("Assets/Resources/Audio/Tutorial.wav.meta"));
        bool named = false;
        foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            string code = TestHarness.StripComments(File.ReadAllText(path));
            named |= code.Contains("ColdOpenMusic") || code.Contains("Audio/Tutorial");
        }
        Check("... and nothing plays it or names it any more", !named);
        string open = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/ColdOpen.cs"));
        Check("the cold open keeps its own sounds: the bars, the signs' buzz, the tape stop, the snap, the shatter, the pips' ticks",
              open.Contains("IntroAudio.PlayBars()") && open.Contains("IntroAudio.PlayLetter()") && open.Contains("IntroAudio.PlayTick()") &&
              open.Contains("ColdOpenAudio.Play(ColdOpenAudio.Sound.TapeStop)") && open.Contains("ColdOpenAudio.Play(ColdOpenAudio.Sound.Snap)") &&
              open.Contains("ColdOpenAudio.Play(ColdOpenAudio.Sound.Shatter)"));
        Check("no music under the cold open: the home music fades out as it begins (ColdOpenTest plays it through)",
              open.Contains("home = MenuMusic.HushForTutorial();") && open.Contains("home.volume = homeBase * SoundSettings.MusicGain * k"));
    }

    // ---- across the hand-off, on one device ------------------------------------------------------------------------

    static void Across(string device)
    {
        string tag = device + ": ";
        var preloads = new List<string>();
        int loads = 0, completed = 0;
        bool planAtLoad = false;
        ColdOpen.BeginPreload = preloads.Add;
        ColdOpenHandOff.Clear();
        IntroLaunch.Reset();

        // ---- the cold open, played to its last frame over the real home scene
        Vector2 shipViewport, shipSizeViewport, perchViewport;
        float coldSize, coldAspect, coldVelocity;
        int shipId;
        MenuBackdropSelection.Pick pick;
        var layers = new List<string>();
        var offsets = new List<float>();
        var travel = new List<double>();
        ColdOpenHandOff.Plan plan;
        EditorSceneLoader.Open("startS4");
        using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            float menuSize = Camera.main.orthographicSize;
            var open = ScreenFitScreens.ColdOpenStage(rig, 2);
            var intro = Object.FindFirstObjectByType<HomeIntro>();
            var mb = intro.backdrop;
            pick = mb.Pick;
            Check(tag + "the run scene is asked for once, as the cold open begins, and nothing is switched on yet",
                  preloads.Count == 1 && preloads[0] == "gameS1" && !ColdOpenHandOff.Active);
            Check(tag + "no song starts with the cold open", GameObject.Find("~ColdOpenMusic") == null);
            Check(tag + "the cold open flies the ship the run will (" + ShipId.Equipped() + ")", open.ShipFlown == ShipId.Equipped() && open.Ship.sprite == shopingShips.SpriteFor(open.ShipFlown));

            ColdOpen.Completed = () => completed++;
            ColdOpen.LoadRun = () => { loads++; planAtLoad = ColdOpenHandOff.Active; };
            for (int i = 0; i < 400 && !open.Exiting && !open.Left; i++) { mb.Step(Dt); intro.Step(Dt); open.Step(Dt); }
            rig.Sync();
            Check(tag + "the cold open ends by opening the gateway: the run is not asked for yet", open.Exiting && !open.Left && loads == 0 && !ColdOpenHandOff.Active && open.Ship.enabled);

            coldSize = Camera.main.orthographicSize;
            coldAspect = Camera.main.aspect;
            Check(tag + "by its end the cold open's camera is at the run's field of view (" + menuSize.ToString("F3") + " -> " + coldSize.ToString("F3") + ")",
                  Near(coldSize, ColdOpen.RunCameraSize(), 1e-4f) && coldSize >= menuSize && Near(open.Sim.halfH, coldSize, 1e-3f));
            Rect ship = rig.PixelRect(open.Ship);
            shipViewport = new Vector2(ship.center.x / rig.W, ship.center.y / rig.H);
            shipSizeViewport = new Vector2(ship.width / rig.W, ship.height / rig.H);
            perchViewport = new Vector2(open.Sim.Perch.x / (2f * open.Sim.halfW), open.Sim.Perch.y / (2f * open.Sim.halfH));
            shipId = open.ShipFlown;

            // the way out: the gateway opens at the ship, the ship dives into it, then the run is asked for
            Vector3 shipAt = open.Ship.transform.position;
            float shipFull = open.Ship.bounds.size.x, shipWas = shipFull, gateAtDive = 0f;
            bool atShip = true, shrinks = true, openFirst = true;
            int exitFrames = 0;
            for (int i = 0; i < 400 && !open.Left; i++)
            {
                mb.Step(Dt); intro.Step(Dt); open.Step(Dt);
                exitFrames++;
                if (open.Gate.enabled) atShip &= Vector2.Distance(open.Gate.transform.position, shipAt) < 1e-3f;
                if (open.Ship.enabled)
                {
                    shrinks &= open.Ship.bounds.size.x <= shipWas + 1e-4f && Vector2.Distance(open.Ship.transform.position, shipAt) < 1e-3f;
                    if (open.Ship.bounds.size.x < shipWas - 1e-4f && gateAtDive == 0f) { gateAtDive = open.Gate.bounds.size.x; openFirst = open.Gate.enabled; }
                    shipWas = open.Ship.bounds.size.x;
                }
            }
            Check(tag + "the gateway opens on the ship (the portal's own frame, in Space's colour) and stands open, bigger than the ship, when the run is asked for",
                  atShip && open.Gate.enabled && open.Gate.sprite != null && open.Gate.bounds.size.x > shipFull &&
                  Near(open.Gate.transform.localScale.x, PortalArrival.PortalSize * PortalArrivalTimeline.PortalScale(ColdOpenHandOff.ArrivalHeadStart), 1e-3f) &&
                  Near(open.Gate.color.r, WorldManager.Worlds[0].portalColor.r, 1e-3f) && open.Gate.sortingOrder < open.Ship.sortingOrder);
            Check(tag + "the ship dives into it where it was, only once the gateway is open, and is through (gone, its exhaust with it) before the run is asked for",
                  shrinks && openFirst && gateAtDive > 0f && !open.Ship.enabled && !open.Bar(0).enabled && !open.Bar(1).enabled);
            Check(tag + "the way out takes " + ColdOpenHandOff.ExitSeconds + " s (" + exitFrames + " frames)", Near(exitFrames * Dt, ColdOpenHandOff.ExitSeconds, 3f * Dt) && open.Left);
            // (the sky scrolled on under the gateway: what the run picks up is where it is now)
            foreach (var t in mb.Set.Tiles) { layers.Add(t.layer.name); offsets.Add(t.offset); travel.Add(t.travel); }
            coldVelocity = MenuBackdrop.Velocity * ColdOpen.PlayRate;
            plan = ColdOpenHandOff.Pending;
            Check(tag + "the plan says the ship went through the gateway, which is standing open", plan.portalOpen && ColdOpenHandOff.EntryDue);
            Check(tag + "the run is switched on once, at the end, with the plan already set (the ship, the Space sky and its " + layers.Count + " layers, the pips)",
                  loads == 1 && planAtLoad && open.Left && plan.valid && plan.hasShip && plan.sky && plan.skyVariant == pick.variant && plan.skyHalfTurn == pick.halfTurn &&
                  plan.tileLayers.Length == layers.Count && layers.Count >= 1 && plan.pipViewport != null && plan.pipViewport.Length == ColdOpenSim.Pips);
            Check(tag + "the plan's ship is the ship on screen (" + plan.shipViewport.ToString("F4") + ")", Vector2.Distance(plan.shipViewport, shipViewport) < .002f);
        }

        // ---- the run, on the same device
        EditorSceneLoader.Open("gameS1");
        using (var rig = new ScreenFitRig(FitDevice.Find(device), CameraFit.GameplayHalfWidth))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            var cam = Camera.main;
            Check(tag + "the camera: the run's view is the one the cold open ended on (size " + cam.orthographicSize.ToString("F4") + " vs " + coldSize.ToString("F4") + ")",
                  Near(cam.orthographicSize, coldSize, 1e-3f) && Near(cam.aspect, coldAspect, 1e-4f));

            // the sky
            SpaceSkySelection.BeginRun();
            Check(tag + "the sky: the run flies the cold open's own Space sky (variant " + pick.variant + (pick.halfTurn ? ", turned" : "") + ")",
                  SpaceSkySelection.Variant == pick.variant && SpaceSkySelection.HalfTurn == pick.halfTurn);
            moveBackGround.speed = WorldManager.RunStartSpeed(0f);
            var probe = new GameObject("~WorldBackdropProbe").AddComponent<WorldBackdrop>();
            probe.Show("Space", false);
            int matched = 0;
            float worst = 0f;
            if (probe.Current != null)
                foreach (var t in probe.Current.Tiles)
                {
                    int i = layers.IndexOf(t.layer.name);
                    if (i < 0) continue;
                    matched++;
                    worst = Mathf.Max(worst, Mathf.Abs(t.offset - offsets[i]));
                    if (t.travel != travel[i]) worst = Mathf.Max(worst, 1f);
                }
            Check(tag + "the sky: every tile layer starts at the scroll the cold open's had reached (" + matched + " layers, largest offset delta " + worst.ToString("F5") + " u)",
                  probe.Current != null && matched == layers.Count && worst < 1e-3f);
            Check(tag + "the sky: it scrolls on at the same speed (" + coldVelocity.ToString("F3") + " u/s; the run's " + WorldBackdrop.ScrollVelocity(moveBackGround.speed).ToString("F3") +
                  ", speed " + moveBackGround.speed.ToString("F4") + " vs the plan's " + plan.speed.ToString("F4") + ")",
                  Near(WorldBackdrop.ScrollVelocity(moveBackGround.speed), coldVelocity, 1e-3f) && Near(plan.speed, moveBackGround.speed, 1e-5f));
            SpaceSkySelection.BeginRun();
            Object.DestroyImmediate(probe.gameObject);

            // the world, the HUD and the rails as a run has them
            ScreenFitScreens.WorldBase(rig, 0, false);
            rig.Sync();

            // the ship: the run's own, spawned as the run spawns it
            var spawner = Object.FindFirstObjectByType<spawnShips>();
            var live = spawner != null ? spawner.Spawn(shipId) : null;
            Check(tag + "the run's ship spawns", live != null && live.GetComponent<SpriteRenderer>() != null);
            if (live != null)
            {
                var hull = live.GetComponent<SpriteRenderer>();
                Rect now = rig.PixelRect(hull);
                Check(tag + "the ship: the same hull at the same size on screen (" + (now.width / rig.W).ToString("F4") + " vs " + shipSizeViewport.x.ToString("F4") + " of the width)",
                      hull.sprite == shopingShips.SpriteFor(shipId) && Near(now.width / rig.W, shipSizeViewport.x, .004f) &&
                      Near(now.height / rig.H, shipSizeViewport.y, .004f));
                float perchY = ShipReach.FingerOffset / (2f * cam.orthographicSize), perchX = ShipReach.FingerOffsetX / (2f * cam.orthographicSize * cam.aspect);
                Check(tag + "the ship: it rides the same distance above the finger (" + perchY.ToString("F4") + " vs " + perchViewport.y.ToString("F4") + " of the height), so it comes out where it went in under a held finger",
                      Near(perchY, perchViewport.y, .002f) && Near(perchX, perchViewport.x, .002f));

                // the run's side of the gateway: pinned to Space, and still through the portal
                ColdOpenHandOff.Set(plan);
                WorldManager.ClearReplayWorld();
                Check(tag + "a plain replay pin has no entry (the hand-off is the only pinned run that does)",
                      WorldEntry.Plan(0, true) == WorldEntry.Kind.None && WorldEntry.Plan(0, false) == WorldEntry.Kind.Portal);
                WorldManager.PinStartWorld(0);
                Check(tag + "the run begins in Space (pinned) and goes through the portal arrival, with no READY / GO, once",
                      WorldManager.RunStartWorld(true) == 0 && WorldManager.PinnedReplayWorld == 0 && ColdOpenHandOff.EntryDue &&
                      WorldEntry.Plan(0, WorldManager.PinnedReplayWorld >= 0 && !ColdOpenHandOff.EntryDue) == WorldEntry.Kind.Portal &&
                      ColdOpenHandOff.TakeSkipCountdown() && !ColdOpenHandOff.TakeSkipCountdown());

                // a finger held through the hand-off: down before the load, forgotten by the device after it
                bool diedWas = buttonClicks.playerDied;
                int pausesWas = score.pauseCounter;
                Vector3 fullScale = live.transform.localScale;
                Vector3 gateWorld = ColdOpenHandOff.ShipWorld(plan.shipViewport, cam, live.transform.position.z);
                Vector2 finger = cam.WorldToScreenPoint(new Vector3(gateWorld.x - ShipReach.FingerOffsetX, gateWorld.y - ShipReach.FingerOffset, gateWorld.z));
                bool down = true;
                TouchInput.PressedOverride = () => down;
                TouchInput.PositionOverride = () => finger;
                bool carried = TouchInput.CarryHold();
                down = false;
                buttonClicks.playerDied = false;
                score.pauseCounter = 3;   // (so only the hold can be what keeps the world running)
                try
                {
                    var kind = WorldEntry.Begin(WorldEntry.Kind.Portal, 0);
                    var arrival = PortalArrival.Live;
                    Check(tag + "the hand-off goes through the portal: the run's arrival is playing, holding and shielding the ship, nothing spawning",
                          kind == WorldEntry.Kind.Portal && arrival != null && PortalArrival.Active && WorldEntry.Active && arrival.Ship == live.transform &&
                          PortalArrival.HoldsShip && PortalArrival.ShieldsShip && PortalArrival.SuspendsSpawning && !ColdOpenHandOff.EntryDue);
                    if (arrival != null)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(arrival.Centre);
                        float dx = (vp.x - shipViewport.x) * rig.W, dy = (vp.y - shipViewport.y) * rig.H;
                        Check(tag + "the gateway: the run's stands where the cold open's stood (delta " + dx.ToString("F2") + ", " + dy.ToString("F2") + " px), in the same colour",
                              Mathf.Abs(dx) < 1.5f && Mathf.Abs(dy) < 1.5f && Vector2.Distance(arrival.transform.position, arrival.Centre) < 1e-4f &&
                              Near(arrival.RingRenderer.color.r, WorldManager.Worlds[0].portalColor.r, 1e-3f));
                        Check(tag + "the gateway: it is already open, exactly as the cold open left it, with the ship inside it at the size it dived to",
                              Near(arrival.Seconds, ColdOpenHandOff.ArrivalHeadStart, 1e-4f) && arrival.RingRenderer.enabled &&
                              Near(arrival.RingRenderer.transform.localScale.x, PortalArrival.PortalSize * ColdOpenHandOff.ExitPortalScale(ColdOpenHandOff.ExitSeconds), 1e-3f) &&
                              Near(live.transform.localScale.x, fullScale.x * PortalArrivalTimeline.ShipFromScale, 1e-4f) &&
                              Vector2.Distance(live.transform.position, arrival.Centre) < 1e-3f);
                        Check(tag + "the arrival is the cold open's gateway played through: it runs on real time, a finger down or not (never frozen half open)",
                              arrival.RealTime && PortalArrival.RealTimeMaxStep <= 1f / 30f + 1e-6f &&
                              TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/PortalArrival.cs")).Contains("if (RealTime) { Step(Mathf.Min(Time.unscaledDeltaTime, RealTimeMaxStep)); return; }"));
                        Check(tag + "the carried finger still counts as held on arrival, so the world's clock (and the arrival on it) runs with no new touch",
                              carried && TouchInput.CarryActive && TouchInput.IsPressed && WorldManager.Flying);
                        bool grows = true, heldAll = true;
                        float lastScale = 0f;
                        int frames = 0;
                        for (int i = 0; i < 400 && PortalArrival.Active; i++)
                        {
                            heldAll &= TouchInput.IsPressed && WorldManager.Flying;
                            arrival.Step(Dt);
                            frames++;
                            float k = live.transform.localScale.x / fullScale.x;
                            if (frames * Dt < PortalArrivalTimeline.EmergeTo - ColdOpenHandOff.ArrivalHeadStart - .3f) grows &= k >= lastScale - 1e-4f;
                            lastScale = k;
                        }
                        Vector3 w = cam.ScreenToWorldPoint(new Vector3(finger.x, finger.y, 0f));
                        Vector2 want = new Vector2(ShipReach.ClampX(w.x + ShipReach.FingerOffsetX), movePlayer.ClampPlayerY(w.y + ShipReach.FingerOffset));
                        float left = PortalArrivalTimeline.Seconds - ColdOpenHandOff.ArrivalHeadStart;
                        Check(tag + "the ship flies out of the gateway and it closes: " + left.ToString("F2") + " s of the arrival left to play (" + frames + " frames), control back, the run begun",
                              grows && !PortalArrival.Active && PortalArrival.Live == null && !WorldEntry.Active && !PortalArrival.HoldsShip && Near(frames * Dt, left, 3f * Dt));
                        Check(tag + "the ship ends at its own size on the held finger's perch, the hold still carried (never a lift, never a second touch)",
                              heldAll && TouchInput.CarryActive && TouchInput.IsPressed && (live.transform.localScale - fullScale).magnitude < 1e-5f &&
                              Vector2.Distance(live.transform.position, want) < 1e-3f);
                        float back = Vector2.Distance(want, arrival.Centre) / (2f * cam.orthographicSize) * rig.H;
                        Check(tag + "  (it comes out " + back.ToString("F1") + " px from where it went in)", true);
                        TouchInput.EndCarry();
                        Check(tag + "a lift after the arrival is the pause, as ever", !TouchInput.IsPressed && !WorldManager.Flying);
                    }
                }
                finally
                {
                    WorldEntry.Cancel();
                    TouchInput.PressedOverride = null; TouchInput.PositionOverride = null; TouchInput.EndCarry();
                    buttonClicks.playerDied = diedWas;
                    score.pauseCounter = pausesWas;
                    live.transform.localScale = fullScale;
                }

                // SKIP: no gateway was opened in the cold open, so the run's arrival opens from nothing, at the ship's place
                var skipPlan = plan;
                skipPlan.portalOpen = false;
                ColdOpenHandOff.Set(skipPlan);
                var skipKind = WorldEntry.Begin(WorldEntry.Kind.Portal, 0);
                var fromSkip = PortalArrival.Live;
                Check(tag + "after SKIP the run still arrives through the portal, opening from nothing where the ship was",
                      skipKind == WorldEntry.Kind.Portal && fromSkip != null && fromSkip.Seconds == 0f && !fromSkip.RingRenderer.enabled &&
                      Vector2.Distance(fromSkip.Centre, gateWorld) < 1e-3f);
                WorldEntry.Cancel();
                live.transform.localScale = fullScale;
            }
            WorldManager.ClearReplayWorld();
            ColdOpenHandOff.Set(plan);
            Check(tag + "the run's song rises instead of starting at full, once", ColdOpenHandOff.TakeMusicRise() && !ColdOpenHandOff.TakeMusicRise());

            // the cover and the pips
            ColdOpenHandOff.Set(plan);
            var h = ColdOpenHandOff.Begin(null);
            rig.Sync();
            h.Apply(0f);
            var counter = SceneUtil.FindAny(ColdOpenHandOff.PauseCounterName);
            Check(tag + "the HUD's pause counter is there for the pips to land on", counter != null && counter.GetComponent<Text>() != null);
            h.Arrive();
            bool railsShown = true;
            foreach (string name in new[] { "leftPipe", "rightPipe" }) { var go = SceneUtil.FindAny(name); railsShown &= go != null && go.GetComponent<Renderer>().enabled; }
            Check(tag + "the run has arrived: its rails are simply there, in their places (nothing flies them in any more)",
                  h.Arrived && railsShown && GameObject.Find("~RailFlight") == null);
            h.Finish();
            Check(tag + "when it is over nothing is left: no plan, no cover", !ColdOpenHandOff.Active && ColdOpenHandOff.Live == null && !ColdOpenHandOff.EntryDue);
            if (live != null) Object.DestroyImmediate(live);
        }
        ColdOpenHandOff.Clear();
    }

    // ---- the run's side of it is wired ------------------------------------------------------------------------------

    static void Wiring()
    {
        string manager = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs"));
        string mover = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/movePlayer.cs"));
        string music = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/WorldMusic.cs"));
        string backdrop = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Backdrop/WorldBackdrop.cs"));
        string open = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/ColdOpen.cs"));
        string entry = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/WorldEntry.cs"));
        string handOff = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Tutorial/ColdOpenHandOff.cs"));
        Check("the hand-off's run plays its portal arrival although it is pinned to Space",
              manager.Contains("WorldEntry.Plan(CurrentIndex, PinnedReplayWorld >= 0 && !ColdOpenHandOff.EntryDue)") && open.Contains("WorldManager.PinStartWorld(0);"));
        Check("... and that arrival is the cold open's gateway carried over", entry.Contains("ColdOpenHandOff.TakeArrival(arrival,"));
        Check("the cold open leaves through the gateway (the arrival's own vortex), and asks for the run only when the ship is through",
              open.Contains("PortalArrival.DrawVortex(gate, gateCore, gateSparks,") && open.Contains("BeginExit();") &&
              open.Contains("if (exiting && !left && exitTime >= ColdOpenHandOff.ExitSeconds) Leave();"));
        Check("the rails' fly-in is gone", !handOff.Contains("RailFlight") && !handOff.Contains("RailK") && !open.Contains("RailFlight"));
        Check("the 10 s safety is still there: a run that never arrives lets the cover and the carried hold go",
              ColdOpenHandOff.MaxWaitSeconds == 10f && handOff.Contains("else if (waited >= MaxWaitSeconds) { TouchInput.EndCarry(); Finish(); }"));
        Check("no second SPACE banner on a hand-off", manager.Contains("!ColdOpenHandOff.Active) WorldBanner.Show(Current.displayName)"));
        Check("no READY / GO on a hand-off", mover.Contains("if (ColdOpenHandOff.TakeSkipCountdown()) SkipCountdown();"));
        Check("the run's first song rises on a hand-off", music.Contains("ColdOpenHandOff.TakeMusicRise()"));
        Check("the run's backdrop takes the cold open's scroll before its first frame", backdrop.IndexOf("ColdOpenHandOff.ApplyTiles(next)") > 0 &&
              backdrop.IndexOf("ColdOpenHandOff.ApplyTiles(next)") < backdrop.IndexOf("next.Tick(0f, ScrollVelocity(moveBackGround.speed))"));
        Check("the run scene is preloaded with its activation held, and the last frame is held over the switch",
              open.Contains("preload.allowSceneActivation = false") && open.Contains("preload.allowSceneActivation = true") &&
              open.Contains("ScreenCapture.CaptureScreenshotAsTexture()") && open.IndexOf("ColdOpenHandOff.Begin(frame)") < open.LastIndexOf("LoadRun();"));
    }
}
