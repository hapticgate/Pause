using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Drives planet progression.
//
// A world is a fixed DISTANCE (speed x seconds of running flight), sized so the baseline flight (a regular ship in its
// stock colour, starting at gameS1's speed 0 on the world's normal ramp) reaches the boss after BaselineWorldSeconds
// (190s). Faster flight gets there sooner: a faster start (ShipStartSpeed), a blue atom's boost, later loops. Speed is
// capped at SpeedRamp.Cap in every world, so the start speed is the lasting advantage. Paused / frozen time flies no
// distance.
//
// Every level goes through the same three stages (Stage):
//
//   Level   the level clock eats the world's distance
//   Boss    the world's boss (BossEncounter)
//   Portal  the portal is open and STAYS open until the ship flies through it. The level clock is stopped;
//           PortalPressure escalates the board for as long as the pilot stays (docs/speed-and-loops.md).
//           A world with a planetfall (PlanetfallCatalog) shows its planet instead: the same stage and pressure until
//           the ship touches it, then the descent (Planetfall), which calls Advance while its clouds hide the view.
//           A world left by lift-off (LiftoffCatalog) climbs to space first (Liftoff): the same stage, no pressure,
//           until its interlude (the flight to the next planet, with a skirmish: LegPlanet, LegSkirmish) brings the
//           planet on station and opens the gateway (OpenGateway). The last live world's (Desert's, or Spire's once
//           SpireLive) flies the same way and opens the portal round to Space with the same pressure: the loop is the
//           pilot's choice too. Never a landing or a loop by itself.
//
// Outlasting the gateway: survive PORTAL DANGER 10 and the waiting planet slings the ship past itself, out into Space
// and the orbit of the world after it, whose planetfall takes it down (OrbitSling, SlingAdvance; PlanetSkip has the
// rules and docs/planet-skip.md the table).
//
// After the final world there is no portal: the ship lifts off and the run starts over in Space, one loop on (RunLoop,
// LoopRules; LoopWorld). The score carries on. There is no other ending than the pilot's death.
//
// On arrival: speed resets to the ship's start speed (or the loop's arrival speed), pauses and star dust carry over.
// Progress is remembered, so a later run starts on the furthest planet reached (or the world chosen in Options,
// PlayerStartWorld), except REPLAY, which flies the same run again on the world the pilot died in (RunStartWorld).
//
// A run that starts from the menu begins with its entry (WorldEntry); a replay does not. The level clock starts when
// the entry hands the ship over.
public class WorldManager : MonoBehaviour
{
    public const string PrefsCurrentWorld = "currentWorld";
    public const string PrefsHighestWorld = "highestWorld";

    // Seconds of unpaused flight a world takes at the baseline pace (see
    // above); each world's distance is what that flight covers.
    public const float BaselineWorldSeconds = 190f;

    [Tooltip("On: a run begins at the furthest planet reached, so a planet you " +
             "have unlocked stays unlocked. Off: every run starts at Space and " +
             "the planets are a journey flown outward.")]
    public bool startAtHighestUnlocked = true;

    public static WorldManager Instance { get; private set; }

    // Space first; the rest are generated planets. Index is the world number.
    //
    // Every world shares the one speed cap (SpeedRamp.Cap, HUD 35). What differs is how fast it gets there
    // (speedRampPerSecond, the real per-second ramp below SpeedRamp.EaseKnee, ticked once per frame), how fast the
    // spawner's phases arrive (enemyRampScale: enmiesOnBoard's phases are keyed on the level clock, not speed), and the
    // world's own roster, pilot load and boss.
    public static readonly WorldTheme[] Worlds =
    {
        new WorldTheme {
            displayName = "Space", resourceFolder = "",
            musicResource = "WorldMusic/Space_Main", progressiveMusic = false, // Neon Solitude, looped end to end
            portalColor = new Color(0.55f, 0.85f, 1f),
            speedRampPerSecond = 0.00315f, enemyRampScale = 1.00f,
        },
        new WorldTheme {
            displayName = "Frost", resourceFolder = "Frost",
            musicResource = "WorldMusic/Frost_Main", progressiveMusic = false,
            portalColor = new Color(0.62f, 0.92f, 1f),
            speedRampPerSecond = 0.00330f, enemyRampScale = 1.10f,
        },
        new WorldTheme {
            displayName = "Verdant", resourceFolder = "Verdant",
            musicResource = "WorldMusic/Verdant_Main", progressiveMusic = false, // Jungle Night Pulse
            portalColor = new Color(0.60f, 1f, 0.62f),
            speedRampPerSecond = 0.00345f, enemyRampScale = 1.20f,
        },
        new WorldTheme {
            displayName = "Ember", resourceFolder = "Ember",
            musicResource = "WorldMusic/Ember_Main", progressiveMusic = false,
            portalColor = new Color(1f, 0.62f, 0.35f),
            speedRampPerSecond = 0.00365f, enemyRampScale = 1.35f,
        },
        // World 5, the ocean planet (stand-ins still: elites' sounds, themed attacks and
        // explosion kind, see the flags-on report).
        new WorldTheme {
            displayName = "Tide", resourceFolder = "Tide",
            musicResource = "WorldMusic/Tide_Main", progressiveMusic = false,   // Deep Sonar Ping
            portalColor = new Color(0.49f, 0.95f, 0.75f),   // bioluminescent mint #7CF2C0
            speedRampPerSecond = 0.00385f, enemyRampScale = 1.50f,
        },
        // World 6, the gas giant (see the flags-on report for the stand-ins it
        // still carries: Tide's rails / cast / boss placeholder, explosion and palette).
        new WorldTheme {
            displayName = "Storm", resourceFolder = "Storm",
            musicResource = "WorldMusic/Storm_Main", progressiveMusic = false,   // Static Storm
            portalColor = new Color(0.96f, 0.95f, 0.72f),   // storm-white with a pale lightning-yellow edge
            speedRampPerSecond = 0.00405f, enemyRampScale = 1.65f,
        },
        // World 7, the dune planet (docs/desert-world-plan.md).
        // (Known stand-ins: see the flags-on report; rails / elites' art may still
        // borrow Storm's until the remaining add-world phases land.)
        new WorldTheme {
            displayName = "Desert", resourceFolder = "Desert",
            musicResource = "WorldMusic/Desert_Main", progressiveMusic = false,   // Dune Circuit
            portalColor = new Color(0.96f, 0.90f, 0.72f),   // sun-white / pale bone gold (never amber, never red)
            speedRampPerSecond = 0.00425f, enemyRampScale = 1.80f,
        },
        // World 8, the tower planet (.claude/spire/brief.md): a CLIMB world (ClimbPass). Live behind SpireEnabled (SpireInRelease). Any
        // art SpireStandIn still lists as a stand-in is Desert's until it is installed. Pace: the +.0002 / +.15 pattern over Desert.
        new WorldTheme {
            displayName = "Spire", resourceFolder = "Spire",
            musicResource = "WorldMusic/Spire_Main", progressiveMusic = false,   // Ascent Protocol
            portalColor = new Color(0.36f, 0.56f, 1f),   // the tower's cobalt (~220 deg)
            speedRampPerSecond = 0.00445f, enemyRampScale = 1.95f,
        },
    };

    // ======================================================================
    //  RELEASE SWITCH for World 8, Spire (the climb tower), on the Tide / Storm pattern.
    //  true (2.0.0 launches with Spire): Desert's lift-off opens Spire's planetfall and Spire's lift-off starts the loop.
    //  false: Spire is not in the chain: Desert stays the last world and its lift-off still loops to Space. Off, the developer
    //  picker (F8) and the tests can still START a run on Spire (it then treats itself as the last world). A property
    //  so tests can flip it (and must restore it). SpireLive is the chain the rest of the code reads.
    // ======================================================================
    //  THE ONE SWITCH: SpireInRelease. true (2.0.0 ships with Spire): with no explicit setting Spire is ON in every player (release,
    //  development, PAUSE_DEV) and OFF only in the editor / test runs (which flip it themselves to cover both chains). Set it false to
    //  take Spire out of release builds again: the development and PAUSE_DEV players (the dev APK is NOT a Unity development build,
    //  so isDebugBuild is false on the phone; the PAUSE_DEV define is the dev-build marker) keep it on. Setting SpireEnabled (tests,
    //  the developer tools) always wins.
    public const bool SpireInRelease = true;
    static bool? spireSetting;
    // Bumped by every SpireEnabled write: the lists that depend on it (atlas log catalogue, songs, backdrops) rebuild when it moves, so the
    // per-lookup check is one int compare (no Application / Debug calls on the discovery hot path).
    public static int SpireVersion { get; private set; }
    public static bool SpireEnabled
    {
        get { return spireSetting ?? SpireDefault(Application.isEditor, Debug.isDebugBuild, PauseDevPlayer); }
        set { spireSetting = value; SpireVersion++; }
    }
    // The PAUSE_DEV define is passed only to developer builds (BuildScript.BuildAndroidDev / BuildIOSDev), never to release or share builds.
#if PAUSE_DEV
    public const bool PauseDevPlayer = true;
#else
    public const bool PauseDevPlayer = false;
#endif
    public static bool SpireDefault(bool isEditor, bool isDebugBuild, bool pauseDev) { return !isEditor && (SpireInRelease || isDebugBuild || pauseDev); }
    // Spire as the shared world count of the boards and the loop maths (8 a pass). It follows the live chain, so every player that flies
    // Spire counts it the same way (a release build, a demo build, a test that flips the switch).
    public static bool SpireFlipped { get { return SpireLive; } }
    public static bool DesertLive { get { return true; } }
    public static bool SpireLive { get { return DesertLive && SpireEnabled; } }

    // The world count and the last world of the chain: every live world is reachable, and past
    // the last the next stop is the loop, not another planet.
    public static int LiveWorldCount { get { return LastLiveWorld + 1; } }
    public static int LastLiveWorld { get { return SpireLive ? Worlds.Length - 1 : Worlds.Length - 2; } }
    // Where the loop restarts after the final world: Space, the first world of
    // the chain, whatever world the run itself began in.
    public const int LoopWorld = 0;

    // The world the live run is on. Once this manager has set it (Start,
    // Advance) it is held here, in memory: the saved world (PlayerPrefs) is
    // progress other writers touch mid-run -- a cloud pull, developer mode's
    // restore -- and the spawners, elites, boss and music all read the world
    // through CurrentIndex, so a write there flipped them to another world
    // while the backdrop and rails stayed painted for this one (a Space cast
    // flying over Frost). -1: not set yet (the saved world is read).
    int runWorld = -1;

    public static int CurrentIndex
    {
        get
        {
            var run = Instance;
            if (run != null && run.runWorld >= 0) return run.runWorld;
            return Mathf.Clamp(PlayerPrefs.GetInt(PrefsCurrentWorld, 0), 0, Worlds.Length - 1);
        }
        set
        {
            int v = Mathf.Clamp(value, 0, Worlds.Length - 1);
            if (Instance != null) Instance.runWorld = v;
            PlayerPrefs.SetInt(PrefsCurrentWorld, v);
            if (v > PlayerPrefs.GetInt(PrefsHighestWorld, 0))
                PlayerPrefs.SetInt(PrefsHighestWorld, v);
            PlanetSkip.Reached(v);   // a world slung past is unlocked once it is really reached
            // Written by PrefsSaver on a later frame (and at once when the app is backgrounded or quit), not here: this
            // setter runs on the frame of a world change, and rewriting the whole prefs file there was part of its hitch.
            PrefsSaver.MarkDirty();
        }
    }

    // The space leg: from a lift-off's swap to Space's sky (Liftoff.Swap) to
    // the next world's arrival (Advance), the player is flying in the
    // interlude world (Space) while CurrentIndex still names the planet just
    // left (its score, boss, loop and portal bookkeeping hang on it). What
    // spawns follows the sky, not the bookkeeping: SpawnWorld.
    int spaceLegWorld = -1;
    public static bool InSpaceLeg { get { var run = Instance; return run != null && run.spaceLegWorld >= 0; } }

    // The roster the spawners draw from (EnemyRoster.CurrentWorld: rocks,
    // heavies, aliens, extras, rail mines, chasers; EliteDirector): the
    // planet the run is on, or the interlude world during the space leg.
    public static int SpawnWorld
    {
        get
        {
            var run = Instance;
            if (run != null && run.spaceLegWorld >= 0) return run.spaceLegWorld;
            return CurrentIndex;
        }
    }

    public static void BeginSpaceLeg(int interludeWorld)
    {
        if (Instance != null) Instance.spaceLegWorld = Mathf.Clamp(interludeWorld, 0, Worlds.Length - 1);
    }

    public static WorldTheme Current
    {
        get { return Worlds[CurrentIndex]; }
    }

    public static bool HasNext
    {
        get { return CurrentIndex < LastLiveWorld; }
    }

    // Where the way on leads: the next planet, or (after the final world)
    // Space again, one loop on (LoopWorld).
    // In an orbit slingshot's orbit (SlingAdvance) the way on is the planet waiting there (OrbitWorld).
    public static int PortalDestination
    {
        get
        {
            var run = Instance;
            if (run != null && run.orbitWorld >= 0) return run.orbitWorld;
            return HasNext ? CurrentIndex + 1 : LoopWorld;
        }
    }

    // ---- the orbit slingshot's chain (SlingAdvance) ----
    // The world whose planet waits in orbit after a sling (its planetfall's approach, the gateway's pressure), or -1.
    // CurrentIndex is still the world LEFT while it waits, as at any gateway; the arrival happens at its planetfall.
    int orbitWorld = -1;
    // The world left has been cleared (its bonus paid) by the chain's first sling: an arrival or a further sling
    // never pays it again.
    bool chainCleared;
    // A sling of this chain passed over the run's start world: the loop was counted then, the arrival banner says so.
    bool chainLooped;
    public static int OrbitWorld { get { var run = Instance; return run != null ? run.orbitWorld : -1; } }
    public static bool InSlingOrbit { get { return OrbitWorld >= 0; } }

    void EndChain()
    {
        orbitWorld = -1;
        chainCleared = chainLooped = false;
    }

    // The world whose planet the Space sky must show now: the gateway is open after a boss and leads on to a planet
    // (SpaceDirector.NextWorldPlanet). -1 otherwise (and on the way round to Space again: no planet).
    // In an orbit slingshot's orbit: the planet waiting there (OrbitWorld).
    public static int OpenGatewayWorld
    {
        get
        {
            var run = Instance;
            if (run == null || !run.portalOpen) return -1;
            if (run.orbitWorld >= 0) return run.orbitWorld;
            return HasNext ? CurrentIndex + 1 : -1;
        }
    }

    // Distance still to fly before the level ends (moveBackGround.speed x
    // seconds). <= 0: the level is over (boss, then portal).
    float distanceLeft;
    bool portalOpen;
    // Seconds of level flight on this visit (the clock that eats distanceLeft).
    float levelSeconds;
    // A level has been begun (Start / arrival) or flown: until then (a bare
    // component in a headless test) there is no level clock.
    bool levelBegun;
    // The level's expected length and natural speed when its flight began
    // (EnemyDensity.RunLengthFactor); -1 until the first flown frame.
    float levelStartSeconds = -1f, levelStartSpeed;

    // The ramp last given to the walls (ApplyDifficulty), for turning the
    // distance left into an estimate in seconds.
    static float appliedRate = Worlds[0].speedRampPerSecond;
    // The ramp the walls fly now (AltitudeSpeed's climb mode advances the natural speed along it).
    public static float AppliedRate => appliedRate;

    // Where this visit to the world stands.
    public enum LevelStage { Level, Boss, Portal }
    public LevelStage Stage
    {
        get
        {
            if (portalOpen) return LevelStage.Portal;
            return BossEncounter.Running ? LevelStage.Boss : LevelStage.Level;
        }
    }

    // Roughly how long until this planet's boss, on the speed curve from the
    // current natural speed (a boost in progress only brings it a little
    // nearer). Other systems pace themselves against it -- the blue-atom
    // budget saves one for the end, the spawner's final stretch, the boss
    // warning.
    public float SecondsLeftInWorld
    {
        get
        {
            if (distanceLeft <= 0f) return 0f;
            return SpeedRamp.SecondsToCover(AltitudeSpeed.LevelNatural, appliedRate, SpeedRamp.Cap, distanceLeft);
        }
    }
    // The baseline length of a world in seconds (see BaselineWorldSeconds).
    public float WorldLength { get { return BaselineWorldSeconds; } }
    public float DistanceLeft { get { return Mathf.Max(0f, distanceLeft); } }
    public float WorldDistance { get { return WorldDistanceFor(CurrentIndex); } }
    // 0 on arrival, 1 when the level is flown.
    public float Progress01
    {
        get
        {
            float d = WorldDistance;
            return d <= 0f ? 1f : Mathf.Clamp01(1f - distanceLeft / d);
        }
    }
    // The portal is open and waiting (Stage == Portal).
    public bool PortalIsOpen { get { return portalOpen; } }

    // How far through this visit's level the flight is, on the baseline
    // world's clock: 0 on arrival, BaselineWorldSeconds (190) at the boss.
    // It is the share of this visit's flight time already flown (flown /
    // (flown + SecondsLeftInWorld)), so a stock start reads its real seconds
    // and a faster start (ShipStartSpeed, loops) runs through the same
    // stretch proportionally sooner. enmiesOnBoard keys its phases on it.
    // Past the level (boss, portal) it holds at the end. Only meaningful
    // with HasLevelClock.
    public bool HasLevelClock { get { return levelBegun; } }
    public float LevelClockSeconds
    {
        get
        {
            if (distanceLeft <= 0f || BossEncounter.DoneInWorld(CurrentIndex)) return BaselineWorldSeconds;
            float total = levelSeconds + SecondsLeftInWorld;
            if (levelSeconds <= 0f || float.IsInfinity(total) || float.IsNaN(total) || total <= 0f) return 0f;
            return Mathf.Clamp(BaselineWorldSeconds * levelSeconds / total, 0f, BaselineWorldSeconds);
        }
    }

    // The spawn-rate make-up for a short (fast-start) level; 1 outside one.
    public float SpawnRunFactor
    {
        get
        {
            if (!levelBegun || levelStartSeconds <= 0f || distanceLeft <= 0f) return 1f;
            return EnemyDensity.RunLengthFactor(levelStartSeconds, levelStartSpeed, AltitudeSpeed.LevelNatural);
        }
    }

    // A world's distance: what the baseline flight (ShipStartSpeed.StockHud
    // start, the world's own first-pass ramp) covers in BaselineWorldSeconds.
    public static float WorldDistanceFor(int world)
    {
        var theme = Worlds[Mathf.Clamp(world, 0, Worlds.Length - 1)];
        return SpeedRamp.DistanceOver(ShipStartSpeed.StockHud / 100f, theme.speedRampPerSecond, SpeedRamp.Cap,
                                      BaselineWorldSeconds);
    }

    // The speed a run starts at: the equipped ship and colour's
    // (ShipStartSpeed), never below the scene's own start, never past the
    // cap. moveBackGround.Start uses it in gameS1.
    public static float RunStartSpeed(float sceneStart)
    {
        float s = Mathf.Max(sceneStart, ShipStartSpeed.EquippedSpeed());
        return Mathf.Min(s, SpeedRamp.Cap);
    }

    // The natural speed every new world is entered at: at least what a fresh
    // run starts with (a world is entered at the speed the last one ENDED at when that is higher: SpeedRamp.StartWithCarry) (RunStartSpeed: the selected ship and colour's start,
    // the scene's own start as a floor, never past the cap). `loop` is
    // accepted for the callers' sake and does not matter: a loop is a new
    // world like any other and the loop's difficulty lives in the ramp rate,
    // density and enemies (LoopRules), not in a higher arrival speed.
    public static float ArrivalSpeed(int loop)
    {
        var wall = Object.FindFirstObjectByType<moveBackGround>();
        return RunStartSpeed(wall != null ? wall.startSpeed : 0f);
    }

    void Awake()
    {
        Instance = this;
        if (Application.isPlaying) HoldStartWorld();
    }

    // The manager is attached when gameS1 loads, before any Start, but it
    // picks the run's world in its own Start. A script whose Start runs first
    // would read the world the LAST run ended on (the saved current world): the
    // wrong cast, backdrop or music for a developer pick or a Replay. Hold the
    // world this run will start in from Awake on (memory only; Start saves
    // it). Edit-mode tests build managers by hand and set the saved world
    // themselves, so Awake only does this while playing.
    public void HoldStartWorld()
    {
        runWorld = Mathf.Clamp(RunStartWorld(startAtHighestUnlocked), 0, Worlds.Length - 1);
        runStartWorld = runWorld;
    }

    // The world this run began on (memory only, set at run start; 0 for a
    // hand-built manager). A loop is only counted when the pilot arrives back
    // here (LoopRules.CompletesLoop): a run that began in Frost loops when it
    // returns to Frost, not when it passes through Space.
    int runStartWorld;
    public static int RunStart { get { var run = Instance; return run != null ? run.runStartWorld : 0; } }

    void OnDestroy()
    {
        if (Instance == this) PortalPressure.Reset();
    }

    // REPLAY (buttonClicks.replay) starts a fresh run on the world the pilot
    // died in (a run begun in Space that died in Frost replays in Frost), not
    // the world the dead run began in. Menu PLAY keeps the start rule
    // (player pick / developer pick / furthest planet). Kept across the reload of gameS1 (in memory
    // only); leaving for any non-gameplay scene drops it (GameStateReset).
    static int replayWorld = -1;

    // Called by Replay while the old run is still live: the world the pilot
    // is in right now, i.e. the one they died in (CurrentIndex; after a loop
    // that is Space again). The replayed run begins there; when it has flown
    // the final world its loop goes to Space like any run's (LoopWorld).
    public static void PinReplayWorld()
    {
        replayWorld = Instance != null ? Mathf.Clamp(CurrentIndex, 0, Worlds.Length - 1) : -1;
    }

    public static void ClearReplayWorld() { replayWorld = -1; }

    // The next run starts on `world`, like a replay: the cold open hands its flight over to a run in Space, whatever
    // world the pilot's start rule says (ColdOpenHandOff; that run still plays the portal arrival, EntryDue). Cleared
    // with the replay pin (GameStateReset).
    public static void PinStartWorld(int world) { replayWorld = Mathf.Clamp(world, 0, Worlds.Length - 1); }

    // -1: none (the next run uses the normal start rule).
    public static int PinnedReplayWorld { get { return replayWorld; } }

    // The world a run begins on: a replay's pinned world, else the
    // progression rule (furthest planet reached, or the developer's pick).
    public static int RunStartWorld(bool startAtHighestUnlocked)
    {
        if (replayWorld >= 0) return Mathf.Clamp(replayWorld, 0, Worlds.Length - 1);
        if (UsesPlayerStartWorld(startAtHighestUnlocked)) return PlayerStartWorld.Chosen();
        return DeveloperUnlocks.StartWorld(startAtHighestUnlocked);
    }

    // The player's own START WORLD choice (hangar) decides the run, below the
    // replay pin and the developer pick.
    static bool UsesPlayerStartWorld(bool startAtHighestUnlocked)
    {
        if (!startAtHighestUnlocked) return false;
        if (DeveloperUnlocks.Enabled) return false;   // developer runs start by the developer's rule
        return PlayerStartWorld.Chosen() >= 0;
    }

    // Where RunStartWorld got its answer, for the run-start log line.
    public static string RunStartSource(bool startAtHighestUnlocked)
    {
        if (replayWorld >= 0) return "replay pin";
        if (DeveloperUnlocks.Enabled && DeveloperUnlocks.HasSelectedWorld) return "developer pick";
        if (UsesPlayerStartWorld(startAtHighestUnlocked)) return "player start world";
        return startAtHighestUnlocked ? "furthest planet" : "journey (Space)";
    }

    void Start()
    {
        // Unlocks are permanent: once a planet has been reached, later runs
        // start there rather than replaying the earlier worlds. Developer mode
        // can pin a start world from the hangar instead. Replay restarts the
        // world the pilot died in (RunStartWorld).
        string source = RunStartSource(startAtHighestUnlocked);
        spaceLegWorld = -1;
        EndChain();
        CurrentIndex = RunStartWorld(startAtHighestUnlocked);
        runStartWorld = CurrentIndex;
        Debug.Log("[WorldManager] run start: " + Current.displayName + " (index " + CurrentIndex + ", source " + source +
                  "; saved highest " + PlayerPrefs.GetInt(PrefsHighestWorld, 0) + ", dev " + DeveloperUnlocks.Enabled +
                  ", dev pick " + (DeveloperUnlocks.HasSelectedWorld ? PlayerPrefs.GetInt(DeveloperUnlocks.SelectedWorldKey).ToString() : "none") +
                  ", player pick " + (PlayerStartWorld.HasChoice ? PlayerPrefs.GetInt(PlayerStartWorld.Key).ToString() : "none") +
                  ", boss rush " + BossDev.RushMode + ", loop " + RunLoop.Index + ")");

        distanceLeft = WorldDistance;
        levelSeconds = 0f;
        levelStartSeconds = -1f;
        levelBegun = true;
        portalOpen = false;
        CancelHold();
        PortalPressure.Reset();
        // The run's entry (WorldEntry): a planet's planetfall starts in
        // Space's sky and switches to the planet under its clouds
        // (ShowEntryWorld); Space's portal arrival and every other start
        // show the world at once. A replay (a pinned world) has none.
        // (the cold open's hand-off pins the run to Space and still arrives through the gateway: ColdOpenHandOff.EntryDue)
        var entryPlan = WorldEntry.Plan(CurrentIndex, PinnedReplayWorld >= 0 && !ColdOpenHandOff.EntryDue);
        WorldArtPreload.RunStarted(CurrentIndex, entryPlan == WorldEntry.Kind.Planetfall);
        var shown = entryPlan == WorldEntry.Kind.Planetfall ? Worlds[0] : Current;
        WorldPainter.Apply(shown);
        WorldMusic.Apply(shown);
        WorldBackdrop.Apply(shown, false);
        ApplyDifficulty(Current);
        ArtWarm.Begin(CurrentIndex);   // the boss, elite and boulder sheets, loaded in the calm start instead of at first use
        // The walls' Start may run before or after this one; both set it.
        moveBackGround.speed = RunStartSpeed(moveBackGround.speed);
        var entryKind = WorldEntry.Begin(entryPlan, CurrentIndex);
        EntryPlayed = entryKind;
        if (shown != Current && entryKind != WorldEntry.Kind.Planetfall)
        {
            // the planetfall could not play: the planet at once
            WorldPainter.Apply(Current);
            WorldMusic.Apply(Current);
            WorldBackdrop.Apply(Current, false);
        }
        // The planetfall shows the banner after its clouds (ShowEntryWorld).
        // (not when the cold open hands its flight over: the pilot is already flying, a banner would read as a restart)
        if (entryKind != WorldEntry.Kind.Planetfall && !ColdOpenHandOff.Active) WorldBanner.Show(Current.displayName);
        AtlasLog.Discover(AtlasLog.WorldId(CurrentIndex));
        AchievementTracker.OnWorldEntered(CurrentIndex);
    }

    void Update()
    {
        // Only count time the player is actually flying, matching how the rest
        // of the game measures progress.
        if (Flying) Tick(Time.deltaTime);
    }

    // The world is running (not paused / frozen, pilot alive). Frozen time
    // flies no distance, so it never brings the boss nearer.
    public static bool Flying
    {
        get { return !buttonClicks.playerDied && (TouchInput.IsPressed || score.pauseCounter <= 0); }
    }

    // One running frame (`dt` of flight at the current moveBackGround.speed).
    // Public so edit-mode tests can step it (Time.deltaTime is 0 there).
    public void Tick(float dt)
    {
        // The run has not begun while its entry plays (WorldEntry) ...
        if (WorldEntry.Active) return;
        // The level clock stops for the boss ...
        if (BossEncounter.Running) return;
        // ... and for the open portal, whose own clock runs instead: the
        // longer the pilot stays, the harder the board presses.
        if (portalOpen)
        {
            PortalPressure.Tick(dt);
            // PORTAL DANGER 10 survived: the gateway's planet slings the ship on, past itself (OrbitSling).
            // (a box still up is opened and shown first: DroneChestPickup.HoldsCommit)
            if (OrbitSling.Due && !DroneChestPickup.HoldsCommit()) OrbitSling.Begin(this);
            return;
        }

        if (levelStartSeconds < 0f)
        {
            levelStartSpeed = AltitudeSpeed.LevelNatural;
            levelStartSeconds = SecondsLeftInWorld;
        }
        // (the low pass flies slow, but the level goes on at the speed the ship came down with: AltitudeSpeed)
        distanceLeft -= dt * Mathf.Max(0f, AltitudeSpeed.LevelSpeed(moveBackGround.speed));
        levelSeconds += dt;
        levelBegun = true;
        WorldMusic.TryEscalate(this);
        if (distanceLeft <= 0f) EndLevel();
    }

    // The level clock ran out (or developer mode skipped it): the world's
    // boss first, and the portal once the encounter is over. A boss already
    // dealt with on this visit goes straight to the portal.
    public void EndLevel()
    {
        distanceLeft = 0f;
        if (portalOpen || holding) return;
        PreloadNextWorld();   // the next planet's backdrop and planetfall load under the boss fight, not at the gateway
        if (BossEncounter.Begin(CurrentIndex, OnBossOver)) return;
        if (!BossEncounter.Running) OpenPortal();
    }

    // Asks WorldArtPreload for the destination's art as the level ends (the same request OpenPortal makes, which is then a
    // no-op: one key, no double loads). The boss fight and the lift-off interlude are the time it loads in, a frame apart,
    // so the swap, the planetfall and the first frames of the new world are cache hits instead of pop-in and a hitch.
    // Skipped on a low-end phone (the hold is tens of MB for the whole fight) and out of play.
    public static void PreloadNextWorld()
    {
        if (!Application.isPlaying) return;
        int to = PortalDestination;
        if (to < 0 || to >= Worlds.Length) return;
        // its song (and the lift-off interlude's Space song), requested async and decoded on arrival, so the world
        // change's WorldMusic.Apply finds the clip instead of opening it on the swap frame. Every phone: a streaming
        // clip is no hold to speak of.
        WorldMusic.PreloadNext(Worlds[to]);
        var lift = LiftoffCatalog.For(CurrentIndex, to, !HasNext);
        if (lift != null && lift.interludeWorld >= 0 && lift.interludeWorld < Worlds.Length) WorldMusic.PreloadNext(Worlds[lift.interludeWorld]);
        // The art: a low-end phone is not left out (it needs the preload most), it just holds it for less long -- its
        // request is the one OpenPortal makes once the boss is over, so the tens of MB are held through the lift-off and
        // the interlude only, not the whole fight.
        if (PerfTier.LowEnd) return;
        WorldArtPreload.Next(CurrentIndex, to, !HasNext, Worlds[to].displayName);
    }

    // The encounter is over (destroyed or survived): the portal, in every
    // world. A dead pilot gets the death panel instead.
    void OnBossOver()
    {
        if (buttonClicks.playerDied) return;
        distanceLeft = 0f;
        PostBossLeg.Begin();
        if (!portalOpen) OpenPortal();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // Waiting two minutes to test a portal is impractical. Never compiled
    // into a release build.
    void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.P) && !portalOpen && !BossEncounter.Running)
        {
            distanceLeft = 0f;
            OpenPortal();
        }
    }
#endif

    // A chest or vault still up when the level would leave its world is opened for the pilot first (DroneChestPickup.Decide): the
    // gateway waits for the box, its opening and its rewards, so a box never rides into the next planet's landfall and is never lost.
    // ONE GATEWAY PER LEVEL END: while the hold runs it alone opens the gateway (OpenPortal does nothing, whoever asks), and a
    // world change calls it off (CancelHold).
    Coroutine chestHold;
    bool holding;
    float waited;
    public static bool HoldInEditModeForTests;
    public bool HoldingForRewards { get { return holding; } }

    IEnumerator HoldForChests()
    {
        while (holding && !StepHold(Time.unscaledDeltaTime)) yield return null;
        chestHold = null;
    }

    // One frame of the hold; true once it is over (released, or the pilot died). Public so edit-mode tests can step it.
    public bool StepHold(float dt)
    {
        if (!holding) return true;
        if (buttonClicks.playerDied) { holding = false; return true; }
        var d = DroneChestPickup.Decide(waited, DroneChestPickup.Alive, DroneChestPickup.Busy);
        if (d != DroneChestPickup.Hold.Release)
        {
            if (d == DroneChestPickup.Hold.Collect) DroneChestPickup.OpenOneNow();
            // (neither the pause menu nor a reward the pilot is reading runs the grace down)
            if (Time.timeScale > 0f && !DroneChestPickup.OnScreen) waited += dt;
            return false;
        }
        holding = false;
        Leave();
        return true;
    }

    void CancelHold()
    {
        holding = false;
        if (chestHold != null) StopCoroutine(chestHold);
        chestHold = null;
    }

    void OnDisable() { CancelHold(); }

    void OpenPortal()
    {
        if (portalOpen || holding) return;
        if ((Application.isPlaying || HoldInEditModeForTests) && DroneChestPickup.HoldsLeave)
        {
            holding = true;
            waited = 0f;
            if (Application.isPlaying) chestHold = StartCoroutine(HoldForChests());
            return;
        }
        Leave();
    }

    void Leave()
    {
        portalOpen = true;
        // The next world's backdrop and planetfall art load now, a frame at a time, under the lift-off / boss-over beat
        WorldArtPreload.Next(CurrentIndex, PortalDestination, !HasNext, Worlds[PortalDestination].displayName);
        // Leaving a planet that lifts off (LiftoffCatalog: Frost, Verdant, Ember, Tide, Storm, Desert): the climb
        // to space and a calm interlude first, then Liftoff opens the gateway
        // itself (no pressure until then). Missing art: the gateway now (the
        // final world's: the loop, without the cinematic).
        if (Liftoff.Spawn(LiftoffCatalog.For(CurrentIndex, PortalDestination, !HasNext)) != null) return;
        OpenGateway();
    }

    // The way on from the open stage: the next planet's planetfall if it has
    // one, else the portal; either way the pressure starts. The lift-off
    // calls it when its interlude is over, ending on the next world's planet approach. The last
    // live world (LastLiveWorld) has no gateway at all: the loop starts
    // (StartLoop, a loop is never a planetfall and never a portal).
    public void OpenGateway() { OpenGateway(float.NaN, false); }

    // `flown`: the lift-off's flight brought the way on into view (Liftoff.Finish) -- the next planet on station at
    // `stationX` (NaN: no planet was drawn), its planetfall taking over in that pose; on the last world, the portal round to
    // Space with its pressure, exactly like any other gateway (the hazardous route stays open there too). Not flown (no
    // lift-off art, the final world's missing cinematic): as before, the last world's loop starts at once.
    public void OpenGateway(float stationX, bool flown)
    {
        if (!portalOpen) return;
        // (one way on at a time: a second ask while it stands changes nothing)
        if (Planetfall.Live != null && Planetfall.Live.State != Planetfall.Stage.Done) return;
        if (Portal.Live != null) return;
        if (!HasNext && !flown) { StartLoop(); return; }
        int destination = PortalDestination;
        PortalPressure.Open(destination);
        // A planet arrived at by planetfall shows itself instead (and falls
        // back to the portal if its art is missing).
        if (HasNext && Planetfall.Spawn(PlanetfallCatalog.For(CurrentIndex, destination, false), stationX) != null) return;
        // The portal wears its world's colour.
        Portal.Spawn(Current.portalColor);
    }

    // The last world's lift-off after its interlude (or its missing art):
    // the loop's world change straight away, no portal and no pressure --
    // Advance(true): loop count, bosses again, speed, difficulty, painter,
    // music, banner, and Space's level from its start (LoopWorld). The
    // interlude already shows Space's run sky, so the backdrop doesn't
    // change. False (and nothing changed): not the final world, or no
    // gateway open yet.
    public bool StartLoop()
    {
        if (!portalOpen || HasNext) return false;
        int was = CurrentIndex, loopWas = RunLoop.Index;
        try { Advance(true); }
        catch (System.Exception e)
        {
            // Advance sets its state before any presentation can throw: if
            // the world already changed, the loop has begun regardless.
            Debug.LogException(e);
        }
        return !portalOpen && (CurrentIndex != was || RunLoop.Index != loopWas);
    }

    // What this run's start played (WorldEntry.Kind.None: nothing, or a replay).
    public WorldEntry.Kind EntryPlayed { get; private set; }

    // The planetfall entry's clouds cover the view: the planet the run
    // began on takes the place of Space's sky (the same presentation as
    // Advance, without a world change: the run is already on this world).
    // Returns the banner for after the clouds.
    // `crossfade` false: the caller's clouds hide the whole view (Planetfall.Switch), so the backdrop is swapped outright.
    public string ShowEntryWorld(bool crossfade = true)
    {
        var theme = Current;
        WorldPainter.Apply(theme);
        WorldMusic.Apply(theme);
        WorldBackdrop.Apply(theme, crossfade);
        ArtWarm.Begin(CurrentIndex);   // under the clouds: its boss, elites and boulders load before they are wanted
        return theme.displayName;
    }

    // Called by Portal when the player flies through.
    public void Advance() { Advance(true); }

    // The world change itself. Planetfall passes false and shows the
    // returned banner once its clouds have cleared. Null: nothing changed.
    public string Advance(bool showBanner) { return Advance(showBanner, true); }

    // `crossfade` false: the caller's clouds hide the whole view (Planetfall.Switch), so the backdrop is swapped outright
    // instead of faded over 1.1 s that nobody can see -- one teardown and one asset sweep, not two.
    public string Advance(bool showBanner, bool crossfade)
    {
        // An orbit slingshot owns the way on once it has begun (OrbitSling: it changes the world itself, SlingAdvance).
        if (OrbitSling.Active) return null;
        // In a sling's orbit: the planet waiting there (its planetfall's switch). The world left was cleared and any end
        // of the chain gone round by the sling; a loop counts here only on arriving on the start world.
        if (orbitWorld >= 0)
        {
            if (!portalOpen) return null;
            int to = orbitWorld;
            return Arrive(to, LoopRules.CompletesLoop(to, runStartWorld), false, showBanner, crossfade);
        }
        bool wrap = !HasNext;   // past the final world: round to Space again
        // The way round again only exists as an open portal.
        if (wrap && !portalOpen) return null;
        int destination = wrap ? LoopWorld : CurrentIndex + 1;
        // A loop counts only on arriving back at the world the run began on.
        bool loop = LoopRules.CompletesLoop(destination, runStartWorld);
        return Arrive(destination, loop, wrap, showBanner, crossfade);
    }

    // ORBIT SLINGSHOT (OrbitSling; PlanetSkip has the rules): PORTAL DANGER 10 was survived, so the waiting gateway's
    // planet swings the ship round itself and on, past itself: the world the gateway leads to (PortalDestination) is
    // skipped. OrbitSling calls it while its flash covers the view (`crossfade` false). Null: nothing changed (no
    // gateway open).
    //
    // The sling books the LEAVING: the world left is cleared as on any way out (its bonus, once per chain); the skipped
    // one pays nothing, is not entered and stays locked if never reached (PlanetSkip.RecordSkip, the first skip ever paid
    // once); passing OVER the run's start world completes the loop; going round the end of the chain brings every boss back.
    //
    // Then the ship is out in SPACE, in the ORBIT of the world after the skipped one: sky, rails, palette and music are
    // Space's and that world's planet comes on station as a gateway (OrbitWorld) with PORTAL DANGER from the start. The
    // pilot flies into it (Advance: the ARRIVAL, a loop if it is the start world) or survives DANGER 10 again and is
    // slung past this one too. Slung into Space itself, or a planet that can't be drawn: the arrival at once.
    public string SlingAdvance(bool showBanner, bool crossfade)
    {
        if (!portalOpen) return null;
        int from = CurrentIndex;
        int skipped = PortalDestination;
        int destination = PlanetSkip.NextOnRoster(skipped);
        bool wrap = PlanetSkip.WrapsPast(skipped);
        bool passOver = skipped == runStartWorld;
        Debug.Log("[WorldManager] orbit slingshot: " + Worlds[from].displayName + (orbitWorld >= 0 ? " (in orbit)" : "") +
                  " -> past " + Worlds[skipped].displayName + " -> " + Worlds[destination].displayName +
                  (passOver ? " (loop)" : wrap ? " (round the chain)" : ""));
        // the gateway's own planet is behind the ship (OrbitSling took it down already; a direct call takes it here)
        CancelHold();
        if (Planetfall.Live != null) BossUtil.Kill(Planetfall.Live.gameObject);
        Planetfall.ClearBoard(Camera.main);
        BoardSweep.Settle();

        // ---- leaving ----
        if (!chainCleared)
        {
            RunScore.OnWorldCleared(CurrentIndex);
            AchievementTracker.OnWorldCleared();
            chainCleared = true;
        }
        PortalPressure.Close(true);
        bool firstSkip = PlanetSkip.RecordSkip(skipped, PlayerPrefs.GetInt(PrefsHighestWorld, 0));
        if (passOver)
        {
            int loopIndex = RunLoop.Advance();
            RunScore.OnLoop(loopIndex);
            AchievementTracker.OnLoop(loopIndex);
            BossEncounter.ForgetDone();
            chainLooped = true;
        }
        else if (wrap) BossEncounter.ForgetDone();
        if (firstSkip)
        {
            try { AccountHintToast.Show(PlanetSkip.FirstSkipToast); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        // ---- the next world's orbit: a gateway wait under Space's sky ----
        var def = PlanetSkip.OrbitPlanetfall(destination);
        if (def != null)
        {
            orbitWorld = destination;
            ShowSpace(crossfade);
            BeginSpaceLeg(LoopWorld);   // Space's sky: Space's cast presses, as on a lift-off's flight
            PortalPressure.Open(destination);
            if (Planetfall.Spawn(def) != null) return Worlds[destination].displayName;
            // its planet can't be drawn: the arrival at once
        }
        orbitWorld = -1;
        return Arrive(destination, LoopRules.CompletesLoop(destination, runStartWorld), false, showBanner, crossfade);
    }

    // A sling's orbit is out in space: Space's palette, music and sky (no world change).
    static void ShowSpace(bool crossfade)
    {
        var space = Worlds[LoopWorld];
        WorldPainter.Apply(space);
        WorldMusic.Apply(space);
        WorldBackdrop.Apply(space, crossfade);
    }

    // The world change shared by a portal / planetfall (Advance) and a slingshot's arrival (SlingAdvance, or Advance in
    // its orbit). After a sling chain the world left was already cleared (chainCleared) and a loop passed over is
    // already counted (chainLooped: the banner says so); the skips were booked by the slings.
    string Arrive(int destination, bool loop, bool wrap, bool showBanner, bool crossfade)
    {
        bool cleared = chainCleared, looped = chainLooped;
        EndChain();
        int highestBefore = PlayerPrefs.GetInt(PrefsHighestWorld, 0);
        bool firstArrival = destination > highestBefore;   // a world never reached before
        spaceLegWorld = -1;   // the next world takes the spawners over

        // Nothing of the world left comes along (a planetfall cleared the
        // board at its commit; a portal has no such beat): the hazards and
        // elites on the board are this world's cast, not the next one's.
        CancelHold();
        Planetfall.ClearBoard(Camera.main);
        BoardSweep.Settle();

        // Points for the world just cleared; the run score carries on.
        if (!cleared)
        {
            RunScore.OnWorldCleared(CurrentIndex);
            AchievementTracker.OnWorldCleared();
        }
        PortalPressure.Close(true);
        string banner;
        if (loop)
        {
            // Back on the run's starting world, one loop on: every boss again.
            int loopIndex = RunLoop.Advance();
            RunScore.OnLoop(loopIndex);
            AchievementTracker.OnLoop(loopIndex);
            BossEncounter.ForgetDone();
            CurrentIndex = destination;
            banner = Current.displayName + "  LOOP " + RunLoop.DisplayNumber;
        }
        else
        {
            // Round to Space past the final world is not a loop unless the run began there.
            if (wrap) BossEncounter.ForgetDone();
            CurrentIndex = destination;
            banner = Current.displayName;
            if (looped) banner += "  LOOP " + RunLoop.DisplayNumber;
        }

        // Speed resets on arrival to the selected ship's start speed, the same
        // value a fresh run starts with (ArrivalSpeed); a limit-break boost
        // in progress does not carry over either. Score, distance, pauses and
        // star dust deliberately carry over. The ramp then climbs again
        // from there at the new world's rate.
        SpeedRamp.ResetBoost();
        SpeedRamp.SetNatural(SpeedRamp.StartWithCarry(ArrivalSpeed(RunLoop.Index)));   // (the speed the last world ended at, if higher: SpeedRamp.Carry)
        portalOpen = false;
        distanceLeft = WorldDistance;
        levelSeconds = 0f;
        levelStartSeconds = -1f;
        levelBegun = true;

        var theme = Current;
        ApplyDifficulty(theme);
        WorldPainter.Apply(theme);
        WorldMusic.Apply(theme);
        WorldBackdrop.Apply(theme, crossfade);
        ArtWarm.Begin(CurrentIndex);   // the next world's lazy art, loaded now rather than at its boss's entrance
        if (showBanner) WorldBanner.Show(banner);
        AtlasLog.Discover(AtlasLog.WorldId(CurrentIndex));
        AchievementTracker.OnWorldEntered(CurrentIndex);
        ShowStartWorldHint(firstArrival);
        return banner;
    }

    // The first new world ever reached: a small non-blocking toast that the
    // starter world can now be changed in Options (once ever).
    static void ShowStartWorldHint(bool firstArrival)
    {
        if (!PlayerStartWorld.ShouldShowHint(firstArrival, DeveloperUnlocks.Enabled || startMenu.youAreInTutorial)) return;
        PlayerStartWorld.MarkHintShown();
        try { AccountHintToast.Show(PlayerStartWorld.HintText); }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    // The world's ramp and the spawner's pace, scaled for the loop
    // (LoopRules has every number; loop 0 is the world as-is). The cap is
    // SpeedRamp.Cap whatever the loop.
    static void ApplyDifficulty(WorldTheme theme)
    {
        int loop = RunLoop.Index;
        // Every wall, not just the first: SpeedRamp takes its rate from
        // whichever instance ticks first in a frame.
        float rate = theme.speedRampPerSecond * LoopRules.RampScale(loop);
        appliedRate = rate;
        foreach (var bg in Object.FindObjectsByType<moveBackGround>(FindObjectsSortMode.None))
        {
            bg.speedRampPerSecond = rate;
            bg.maxSpeed = SpeedRamp.Cap;
        }

        var enemies = Object.FindFirstObjectByType<enmiesOnBoard>();
        if (enemies != null) enemies.phaseRampScale = theme.enemyRampScale * LoopRules.PhaseRampScale(loop);
        // Read by the spawner (enmiesOnBoard.Roll).
        LoopDifficulty.DensityScale = LoopRules.DensityScale(loop);
    }

    // ---- developer ----------------------------------------------------------

    // DESCENT RUSH (DescentDev): the level is moved to `clock` on the level clock (0..190) -- forward to just before the
    // altitude change's pass, or back to it for a replay. The flight time of the visit is kept (what was flown plus what is
    // left), only its split moves, so every system that paces itself on the level clock or on the seconds to the boss just
    // finds itself there. Nothing happens outside a level in flight.
    public void DevSetLevelClock(float clock)
    {
        if (!DeveloperUnlocks.Enabled || !levelBegun || distanceLeft <= 0f || portalOpen || BossEncounter.Running) return;
        clock = Mathf.Clamp(clock, 1f, BaselineWorldSeconds - 1f);
        float total = levelSeconds + SecondsLeftInWorld;
        if (!(total > 0f) || float.IsInfinity(total) || float.IsNaN(total)) return;
        float left = total * (1f - clock / BaselineWorldSeconds);
        distanceLeft = Mathf.Max(.01f, SpeedRamp.DistanceOver(AltitudeSpeed.LevelNatural, appliedRate, SpeedRamp.Cap, left));
        levelSeconds = total - left;
    }

    // JUMP TO PORTAL DANGER 10 (DevActions): the level's gateway now, without its boss -- the same OpenPortal the level's end
    // takes (a lift-off / planetfall plays as usual). False (nothing done) outside a level in flight.
    public bool DevOpenGateway()
    {
        if (!DeveloperUnlocks.Enabled || !levelBegun || portalOpen || holding || BossEncounter.Running || WorldEntry.Active ||
            WorldTransition.InProgress || OrbitSling.Active || buttonClicks.playerDied) return false;
        distanceLeft = 0f;
        OpenPortal();
        return true;
    }

    // BOSS RUSH FINAL (BossDev.TriggerFinal): straight to the final world,
    // no points for the worlds skipped. Its lift-off loops to Space.
    public void DevJumpToFinal()
    {
        int last = LastLiveWorld;
        CancelHold();
        portalOpen = false;
        EndChain();
        PortalPressure.Close(false);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) BossUtil.Kill(p.gameObject);
        if (Planetfall.Live != null) BossUtil.Kill(Planetfall.Live.gameObject);
        if (Liftoff.Live != null) BossUtil.Kill(Liftoff.Live.gameObject);
        LegPlanet.End();
        if (PortalArrival.Live != null) BossUtil.Kill(PortalArrival.Live.gameObject);
        if (OrbitSling.Live != null) OrbitSling.Live.Abort();
        if (CurrentIndex == last) return;
        CurrentIndex = last;
        var theme = Current;
        WorldPainter.Apply(theme);
        WorldMusic.Apply(theme);
        WorldBackdrop.Apply(theme, true);
        ArtWarm.Begin(CurrentIndex);
        ApplyDifficulty(theme);
        WorldBanner.Show(theme.displayName);
    }

    // Reset to the first planet -- used when starting a brand new game.
    public static void ResetProgress()
    {
        PlayerPrefs.SetInt(PrefsCurrentWorld, 0);
        PlayerPrefs.Save();
    }
}

// Attaches the manager when the game scene loads, so no scene wiring is needed.
public static class WorldBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        if (Object.FindFirstObjectByType<WorldManager>() != null) return;
        new GameObject("~WorldManager").AddComponent<WorldManager>();
    }
}
