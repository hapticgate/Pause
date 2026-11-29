using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The cold open hands its flight over to the first real run without a visible scene change (ColdOpenHandOff,
// docs/tutorial.md "The hand-off"). Measured across the hand-off, on phone and tablet shapes: the cold open played to
// its end over the real home scene, then the real run scene staged on the same device.
//   - the load: gameS1 is asked for once, at the cold open's first frame, activation held; it is switched on only at
//     the end, after the plan is set;
//   - the camera: the cold open has zoomed out to exactly the run's view (size delta 0);
//   - the sky: the same Space variant and orientation, every tile layer at the scroll it had reached (offset delta 0),
//     at the same speed;
//   - the ship: the same hull, the same size on screen, the same place in the view (delta under a pixel), the same
//     perch above the finger; no portal arrival, no READY / GO, no second SPACE banner;
//   - the rails: they fly in from above the view into their places (stand-ins; the real rails never move);
//   - the HUD: the cover dissolves, the pips fly onto the HUD's own pause counter;
//   - the music: the cold open's song starts once, quiet, over the home music falling away; it is never restarted,
//     and it only starts to fall when the run has arrived, as the run's own song rises; MUSIC off and the slider apply.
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
    static float clock;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool simWas = GateAudio.Simulate;
        var muteWas = GateAudio.MutedSource;
        var preloadWas = ColdOpen.BeginPreload;
        var runWas = ColdOpen.LoadRun;
        var doneWas = ColdOpen.Completed;
        var clockWas = ColdOpenMusic.Clock;
        var sceneWas = ColdOpenHandOff.ActiveScene;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.MutedSource = () => false;
            ColdOpenMusic.Clock = () => clock;
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 0);
            PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
            DeveloperUnlocks.SetEnabled(false);
            SoundSettings.SetMusicOn(true);
            SoundSettings.SetMusicVolume(1f);
            Curves();
            Song();
            foreach (string device in new[] { "and-1080x2340-notch", "and-480x854", "tab-1600x2560" }) Across(device);
            Wiring();
        }
        finally
        {
            GateAudio.Simulate = simWas; GateAudio.MutedSource = muteWas; GateAudio.Reset();
            ColdOpen.BeginPreload = preloadWas; ColdOpen.LoadRun = runWas; ColdOpen.Completed = doneWas;
            ColdOpenMusic.Clock = clockWas;
            ColdOpenHandOff.ActiveScene = sceneWas;
            ColdOpenHandOff.Clear();
            if (ColdOpenHandOff.Live != null) ColdOpenHandOff.Live.Finish();
            if (ColdOpenMusic.Live != null) Object.DestroyImmediate(ColdOpenMusic.Live.gameObject);
            ColdOpenMusic.ResetCounters();
            WorldManager.ClearReplayWorld();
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
        bool rails = ColdOpenHandOff.RailK(0f) == 0f && ColdOpenHandOff.RailK(ColdOpenHandOff.RailSeconds) == 1f, cover = true, pips = true;
        float lastRail = 0f, lastCover = 1f, lastPip = 0f;
        for (float t = 0f; t <= 1.2f; t += 1f / 120f)
        {
            float r = ColdOpenHandOff.RailK(t), c = ColdOpenHandOff.CoverAlpha(t), p = ColdOpenHandOff.PipK(t);
            rails &= r >= lastRail - 1e-4f && r <= 1.0001f;
            cover &= c <= lastCover + 1e-4f && c >= 0f;
            pips &= p >= lastPip - 1e-4f && p <= 1.0001f;
            lastRail = r; lastCover = c; lastPip = p;
        }
        Check("the rails come in once, easing out, never past their place (0.9 s)", rails && ColdOpenHandOff.RailSeconds <= 1.2f && ColdOpenHandOff.RailK(.3f) > .5f);
        Check("the cover only ever fades: full at the switch, gone 0.55 s later", cover && ColdOpenHandOff.CoverAlpha(0f) == 1f && ColdOpenHandOff.CoverAlpha(ColdOpenHandOff.FadeSeconds) == 0f);
        Check("the pips fly onto the counter and are gone when they get there", pips && ColdOpenHandOff.PipK(ColdOpenHandOff.PipSeconds) == 1f &&
              ColdOpenHandOff.PipAlpha(0f) == 1f && ColdOpenHandOff.PipAlpha(ColdOpenHandOff.PipSeconds * 1.2f) == 0f);
        Check("the zoom to the run's view is done when the pilot gets the ship", ColdOpen.ZoomK(0f) == 0f && ColdOpen.ZoomK(ColdOpen.ZoomSeconds) == 1f &&
              ColdOpen.ZoomSeconds <= ColdOpenSim.BarsDropSeconds);
    }

    // ---- the song ------------------------------------------------------------------------------------------------

    static void Song()
    {
        var clip = Resources.Load<AudioClip>(ColdOpenMusic.ClipPath);
        var imp = AssetImporter.GetAtPath("Assets/Resources/Audio/Tutorial.wav") as AudioImporter;
        Check("the old tutorial's song is back, loadable, with its own asset id, and streams (no decompressed copy in memory)",
              clip != null && imp != null && AssetDatabase.AssetPathToGUID("Assets/Resources/Audio/Tutorial.wav") == "dc02032077fb5714dabaf1293e9e8cc9" &&
              imp.defaultSampleSettings.loadType == AudioClipLoadType.Streaming && !File.Exists("Assets/Audio/Music/Tutorial.wav"));
        Check("it plays well under the effects: 42 % of full music level (the tape-stop, snap and shatter sit at 30 - 42 % of full effects level on top)",
              ColdOpenMusic.Level >= .35f && ColdOpenMusic.Level <= .5f);

        if (ColdOpenMusic.Live != null) Object.DestroyImmediate(ColdOpenMusic.Live.gameObject);
        ColdOpenMusic.ResetCounters();
        clock = 10f;
        var song = ColdOpenMusic.Begin();
        Check("it starts once, from silence, with the home music still at full under it", ColdOpenMusic.Starts == 1 && song.Volume == 0f && song.HomeGain == 1f && !song.Ending);
        bool smooth = true, homeFalls = true;
        float last = 0f, lastHome = 1f;
        for (int i = 0; i < 90; i++)
        {
            clock += Dt; song.Tick();
            smooth &= song.Volume >= last - 1e-5f && song.Volume - last < .02f;
            homeFalls &= song.HomeGain <= lastHome + 1e-5f;
            last = song.Volume; lastHome = song.HomeGain;
        }
        Check("a cross-fade in: it rises smoothly to its level in 1.2 s while the home music falls away to nothing",
              smooth && homeFalls && Near(song.Volume, ColdOpenMusic.Level, 1e-4f) && song.HomeGain == 0f);
        Check("asking again is the same song carrying on: never restarted", ColdOpenMusic.Begin() == song && ColdOpenMusic.Starts == 1);

        SoundSettings.SetMusicVolume(.5f);
        song.Tick();
        bool half = Near(song.Volume, ColdOpenMusic.Level * .5f, 1e-4f);
        SoundSettings.SetMusicOn(false);
        song.Tick();
        bool silent = song.Volume == 0f;
        SoundSettings.SetMusicOn(true);
        SoundSettings.SetMusicVolume(1f);
        song.Tick();
        Check("the MUSIC slider and switch apply to it, live", half && silent && Near(song.Volume, ColdOpenMusic.Level, 1e-4f));
        SoundSettings.SetSfxVolume(.2f);
        song.Tick();
        Check("... and the effects volume does not (it is on the music bus)", Near(song.Volume, ColdOpenMusic.Level, 1e-4f));
        SoundSettings.SetSfxVolume(1f);

        for (int i = 0; i < 300; i++) { clock += Dt; song.Tick(); }
        Check("it holds for as long as the cold open lasts", Near(song.Volume, ColdOpenMusic.Level, 1e-4f) && !song.Ending && ColdOpenMusic.Live == song);
        ColdOpenMusic.End(ColdOpenMusic.FadeOutSeconds);
        ColdOpenMusic.End(ColdOpenMusic.FadeOutSeconds);
        bool falls = song.Ending && ColdOpenMusic.Ends == 1;
        last = song.Volume;
        float biggest = 0f;
        for (int i = 0; i < 80 && ColdOpenMusic.Live != null; i++)
        {
            clock += Dt; song.Tick();
            if (ColdOpenMusic.Live == null) break;
            falls &= song.Volume <= last + 1e-5f;
            biggest = Mathf.Max(biggest, last - song.Volume);
            last = song.Volume;
        }
        Check("at the hand-off it falls away over 1.5 s, never cut (largest step " + biggest.ToString("F4") + " of " + ColdOpenMusic.Level + ")",
              falls && biggest < .03f && last > 0f && last < ColdOpenMusic.Level * .2f);
        for (int i = 0; i < 30 && ColdOpenMusic.Live != null; i++) { clock += Dt; if (song != null) song.Tick(); }
        Check("... and then it is gone", ColdOpenMusic.Live == null && ColdOpenMusic.Starts == 1);
        Check("gain, pure: silent at the start, full after the rise, silent after the fall", ColdOpenMusic.GainAt(0f, -1f, 1.5f) == 0f &&
              ColdOpenMusic.GainAt(5f, -1f, 1.5f) == 1f && ColdOpenMusic.GainAt(5f, 1.5f, 1.5f) == 0f && ColdOpenMusic.GainAt(5f, .75f, 1.5f) > 0f);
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
        if (ColdOpenMusic.Live != null) Object.DestroyImmediate(ColdOpenMusic.Live.gameObject);
        ColdOpenMusic.ResetCounters();
        clock = 100f;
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
            Check(tag + "the song started with the cold open, once", ColdOpenMusic.Starts == 1 && ColdOpenMusic.Live != null && !ColdOpenMusic.Live.Ending);
            Check(tag + "the cold open flies the ship the run will (" + ShipId.Equipped() + ")", open.ShipFlown == ShipId.Equipped() && open.Ship.sprite == shopingShips.SpriteFor(open.ShipFlown));

            ColdOpen.Completed = () => completed++;
            ColdOpen.LoadRun = () => { loads++; planAtLoad = ColdOpenHandOff.Active; };
            // (edit mode has no DontDestroyOnLoad: the song's object is kept across the scene change by hand)
            ColdOpenMusic.Live.gameObject.hideFlags = HideFlags.HideAndDontSave;
            for (int i = 0; i < 120; i++) { clock += Dt; ColdOpenMusic.Live.Tick(); }
            for (int i = 0; i < 400 && !open.Left; i++) { clock += Dt; mb.Step(Dt); intro.Step(Dt); open.Step(Dt); if (ColdOpenMusic.Live != null) ColdOpenMusic.Live.Tick(); }
            rig.Sync();

            coldSize = Camera.main.orthographicSize;
            coldAspect = Camera.main.aspect;
            Check(tag + "by its end the cold open's camera is at the run's field of view (" + menuSize.ToString("F3") + " -> " + coldSize.ToString("F3") + ")",
                  Near(coldSize, ColdOpen.RunCameraSize(), 1e-4f) && coldSize >= menuSize && Near(open.Sim.halfH, coldSize, 1e-3f));
            Rect ship = rig.PixelRect(open.Ship);
            shipViewport = new Vector2(ship.center.x / rig.W, ship.center.y / rig.H);
            shipSizeViewport = new Vector2(ship.width / rig.W, ship.height / rig.H);
            perchViewport = new Vector2(open.Sim.Perch.x / (2f * open.Sim.halfW), open.Sim.Perch.y / (2f * open.Sim.halfH));
            shipId = open.ShipFlown;
            foreach (var t in mb.Set.Tiles) { layers.Add(t.layer.name); offsets.Add(t.offset); travel.Add(t.travel); }
            coldVelocity = MenuBackdrop.Velocity * ColdOpen.PlayRate;
            plan = ColdOpenHandOff.Pending;
            Check(tag + "the run is switched on once, at the end, with the plan already set (the ship, the Space sky and its " + layers.Count + " layers, the pips)",
                  loads == 1 && planAtLoad && open.Left && plan.valid && plan.hasShip && plan.sky && plan.skyVariant == pick.variant && plan.skyHalfTurn == pick.halfTurn &&
                  plan.tileLayers.Length == layers.Count && layers.Count >= 1 && plan.pipViewport != null && plan.pipViewport.Length == ColdOpenSim.Pips);
            Check(tag + "the plan's ship is the ship on screen (" + plan.shipViewport.ToString("F4") + ")", Vector2.Distance(plan.shipViewport, shipViewport) < .002f);
            Check(tag + "the song is still playing at its level at the switch: it has not started to fall",
                  ColdOpenMusic.Live != null && !ColdOpenMusic.Live.Ending && Near(ColdOpenMusic.Live.Volume, ColdOpenMusic.Level, 1e-3f) && ColdOpenMusic.Ends == 0);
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
                bool placed = ColdOpenHandOff.PlaceShip(live, cam);
                Rect now = rig.PixelRect(live.GetComponent<SpriteRenderer>());
                Vector2 at = new Vector2(now.center.x / rig.W, now.center.y / rig.H);
                float dx = (at.x - shipViewport.x) * rig.W, dy = (at.y - shipViewport.y) * rig.H;
                Check(tag + "the ship: the run's ship is where the cold open's was (delta " + dx.ToString("F2") + ", " + dy.ToString("F2") + " px), once",
                      placed && Mathf.Abs(dx) < 1.5f && Mathf.Abs(dy) < 1.5f && !ColdOpenHandOff.PlaceShip(live, cam));
                Check(tag + "the ship: the same hull at the same size on screen (" + (now.width / rig.W).ToString("F4") + " vs " + shipSizeViewport.x.ToString("F4") + " of the width)",
                      live.GetComponent<SpriteRenderer>().sprite == shopingShips.SpriteFor(shipId) && Near(now.width / rig.W, shipSizeViewport.x, .004f) &&
                      Near(now.height / rig.H, shipSizeViewport.y, .004f));
                float perchY = ShipReach.FingerOffset / (2f * cam.orthographicSize), perchX = ShipReach.FingerOffsetX / (2f * cam.orthographicSize * cam.aspect);
                Check(tag + "the ship: it rides the same distance above the finger (" + perchY.ToString("F4") + " vs " + perchViewport.y.ToString("F4") + " of the height), so a held finger keeps it where it is",
                      Near(perchY, perchViewport.y, .002f) && Near(perchX, perchViewport.x, .002f));
            }
            WorldManager.ClearReplayWorld();
            WorldManager.PinStartWorld(0);
            Check("the run begins in Space with no portal arrival (pinned like a replay), and no READY / GO, once",
                  WorldManager.RunStartWorld(true) == 0 && WorldEntry.Plan(0, WorldManager.PinnedReplayWorld >= 0) == WorldEntry.Kind.None &&
                  ColdOpenHandOff.TakeSkipCountdown() && !ColdOpenHandOff.TakeSkipCountdown());
            WorldManager.ClearReplayWorld();
            Check(tag + "the run's song rises instead of starting at full, once", ColdOpenHandOff.TakeMusicRise() && !ColdOpenHandOff.TakeMusicRise());

            // the rails
            Rect view = rig.WorldView;
            var rest = new List<Bounds>();
            foreach (string name in ColdOpenHandOff.RailNames) { var go = SceneUtil.FindAny(name); if (go != null) rest.Add(go.GetComponent<Renderer>().bounds); }
            var rails = RailFlight.Begin(cam);
            bool hidden = rails != null && rails.Count >= 2, above = hidden, same = hidden;
            if (rails != null)
            {
                rails.Apply(0f);
                for (int i = 0; i < rails.Count; i++)
                {
                    hidden &= !rails.Real(i).enabled;
                    var r = rails.StandIn(i).GetComponent<Renderer>();
                    above &= r.bounds.min.y >= view.yMax - 1e-3f;
                    same &= r.sharedMaterial == rails.Real(i).sharedMaterial && r.sortingOrder == rails.Real(i).sortingOrder;
                }
            }
            Check(tag + "the rails: at the switch they are out of sight above the view (stand-ins with the rails' own mesh and material; the real ones wait hidden)", hidden && above && same);
            bool mid = rails != null, placed2 = rails != null, still = rails != null;
            if (rails != null)
            {
                rails.Apply(ColdOpenHandOff.RailK(.25f));
                for (int i = 0; i < rails.Count; i++) { var b = rails.StandIn(i).GetComponent<Renderer>().bounds; mid &= b.min.y < view.yMax && b.center.y > rails.Rest(i).y; }
                rails.Apply(1f);
                for (int i = 0; i < rails.Count; i++)
                {
                    var b = rails.StandIn(i).GetComponent<Renderer>().bounds;
                    var real = rails.Real(i).GetComponent<Renderer>();
                    bool on = real.enabled; real.enabled = true;
                    placed2 &= (b.center - real.bounds.center).magnitude < 1e-3f && (b.size - real.bounds.size).magnitude < 1e-3f;
                    real.enabled = on;
                }
                int k = 0;
                foreach (string name in ColdOpenHandOff.RailNames) { var go = SceneUtil.FindAny(name); if (go != null && k < rest.Count) { var r = go.GetComponent<Renderer>(); bool on = r.enabled; r.enabled = true; still &= (r.bounds.center - rest[k].center).magnitude < 1e-4f; r.enabled = on; k++; } }
                rails.End();
            }
            bool back = rails != null && rails.Ended && GameObject.Find("~RailFlight") == null;
            if (rails != null) for (int i = 0; i < rails.Count; i++) back &= rails.Real(i).enabled;
            Check(tag + "the rails: a quarter second in they are flying down into view", mid);
            Check(tag + "the rails: they land exactly on the real rails, which never moved; then the real ones show and the stand-ins go", placed2 && still && back);

            // the cover and the pips
            ColdOpenHandOff.Set(plan);
            var h = ColdOpenHandOff.Begin(null);
            rig.Sync();
            h.Apply(0f);
            var counter = SceneUtil.FindAny(ColdOpenHandOff.PauseCounterName);
            Check(tag + "the HUD's pause counter is there for the pips to land on", counter != null && counter.GetComponent<Text>() != null);
            h.Arrive();
            Check(tag + "the run has arrived: the cold open's song starts to fall now (not before), and the rails are flying",
                  h.Arrived && ColdOpenMusic.Ends == 1 && (ColdOpenMusic.Live == null || ColdOpenMusic.Live.Ending) && h.Rails != null && h.Rails.Count >= 2);
            h.Finish();
            Check(tag + "when it is over nothing is left: no plan, no cover, the real rails shown", !ColdOpenHandOff.Active && ColdOpenHandOff.Live == null && GameObject.Find("~RailFlight") == null);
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
