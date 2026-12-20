using UnityEngine;

// ALTITUDE CHANGE, the run's side (docs/altitude-change.md; the knobs: AltitudeTuning; the state machine: AltitudePass).
//
// Stepped by WorldBackdrop every frame with its SCALED dt (0 while the world is frozen by PAUSE, a death or a cinematic), before
// the backdrop scrolls. It reads where the level is (WorldManager's level clock, the seconds to the boss), steps the pass and
// draws its result:
//   * the GROUND PLANE of the live backdrop set scaled by the pass's Scale about the view's centre (BackdropSet.SetGroundScale:
//     tiles, pinned pieces, sites, far layers, shadows, lights -- one factor for all, so nothing slides and every keep-out holds);
//   * the decorative landforms (CoverBoulder) drawn on that same scaled ground (GroundScale);
//   * the cloud banks the dive punches through (AltitudeClouds: three layers of the world's soft painted cloud rushing up past
//     the camera, the whiteout, the crisp streaks) and the speed lines (AltitudeVeil; its painted decks only brush a denied
//     climb); the same banks linger after the climb and drift by now and then at cruise and in the gravity run down low
//     (AltitudeClouds' air banks: Air says when);
//   * the cues: "DESCENDING" at the warning, "ASCENDING" at the wind-down, the denied climb's lock line on a low boss world
//     (AltitudeGlitchText: "ASCENDING" as a climb's card, hacked as the pull-up starts, the lock line on the lock), the
//     tally as the ship levels out (WorldBanner).
// and it runs everything that happens down low:
//   * the feel: the music sweep and the rumble (AltitudeFeel), the ship's barrel roll, its ground shadow and the safe roll
//     (AltitudeShipFx);
//   * the threat: the ground cannons (GroundCannons) and the dogfighting elites (EliteDogfight, stepped by the EliteDirector),
//     live only while Hostile; nothing else spawns from the dive to the boss warning (SuspendsSpawning);
//   * the rewards: the star dust shower (DustRate -> PickupRules.StarDustRate), the x1.5 score bonus (ScoreBonus ->
//     RunScore.LowBonus), the dust vacuum on the climb (MagnetPull.Vacuum) and the achievements (AchievementTracker).
//
// Only a run's planet level dives (Application.isPlaying, a WorldManager with a level clock, not the tutorial, not Space, not
// the space leg, AltitudeTuning.Enabled): menus, the codex viewer, the cold open and every edit-mode backdrop test keep the
// ground exactly as it was.
public static class AltitudeChange
{
    static readonly AltitudePass pass = new AltitudePass();
    static BackdropSet set;
    // The run is being left (LeaveRun: a Replay, Home, the dock): its set is never stepped again (see LeaveRun).
    static BackdropSet left;
    static AltitudeVeil veil;
    static AltitudeClouds clouds;
    static int dives, climbs, windDowns, stalls, locks;
    // THE CLIMB (Spire; ClimbPass): the state machine, and what has been acted on so far this visit.
    static readonly ClimbPass climb = new ClimbPass();
    static int climbSwaps;
    static bool reachedLow, passOver, holdSpawns, ascendDue, cloudless;
    // the tally: the run's score, dust count and hearts when the ship reached low altitude
    static long scoreAtLow;
    static int dustAtLow, hitsAtLow;

    // Tests: the situation instead of the game's (live run, level clock, boss), and the banner caught instead of shown.
    public static System.Func<AltitudeInput> InputOverride;
    public static System.Action<string> BannerOverride;
    public static int BannersShown;
    public static string LastBanner { get; private set; }
    // Tests: the run's score / dust count / hits taken, instead of RunScore's and the ship's.
    public static System.Func<long> ScoreSource;
    public static System.Func<int> DustSource, HitsSource;

    public static AltitudePass Pass => pass;
    public static AltitudeVeil Veil => veil;
    public static AltitudeClouds Clouds => clouds;
    public static AltitudePhase Phase => pass.Phase;
    public static BackdropSet Set => set;
    public static string World => set != null ? set.Spec.world : null;

    // How much larger the live ground is drawn than at cruise (1 at cruise, in menus, in Space, with the switch off).
    public static float GroundScale => set != null && set.Root != null ? pass.Scale : 1f;
    public static bool Low => pass.Phase == AltitudePhase.Low;
    public static bool Transitioning => pass.Moving;
    // A pass is under way: its warning, the pull, the low pass before its boss comes up, or the climb (developer BOSS RUSH
    // waits for it: BossDev.HeldForPass).
    public static bool PassUnderWay
    {
        get
        {
            if (set == null) return false;
            var p = pass.Phase;
            return p == AltitudePhase.Warn || p == AltitudePhase.Dive || p == AltitudePhase.Climb || (p == AltitudePhase.Low && !pass.PassOver);
        }
    }
    // THE DIVE IS SAFE: nothing can hit the ship from the dive's first frame to the bottom (collisionDetection; the roll's
    // shield covers only its first RollSeconds). The cannons are not live yet and nothing new spawns; this covers what was
    // already in the air.
    public static bool DiveShield => set != null && (pass.Phase == AltitudePhase.Dive || ClimbPunch);
    // THE CLIMB'S PUNCH (Spire): the ship is going up through the cloud -- nothing hits it and nothing new spawns (it is not pulled:
    // the pilot keeps the steering).
    public static bool ClimbPunch => set != null && pass.Climb && pass.Phase == AltitudePhase.Climb;
    // The Spire climb is under way: the band on screen (ClimbBands) and the climb's own state.
    public static bool Climbing => set != null && pass.Climb;
    public static ClimbPass ClimbState => climb;
    // THE PULL: through the dive the pilot only weakly fights gravity (movePlayer steers by PullStep): not at all in the grab
    // (AltitudeShipFx.GrabSeconds), then at PullSteerSpeed at most -- the ship flies 7 u/s when it is free -- and no pause-jump.
    public const float PullSteerSpeed = .9f;
    public static bool PullsShip => set != null && pass.Phase == AltitudePhase.Dive;
    public static float PullSteer => !PullsShip ? float.PositiveInfinity : pass.PhaseTime < AltitudeShipFx.GrabSeconds ? 0f : PullSteerSpeed;
    // One frame of steering during the pull: from `pos` toward where the finger would put the ship, at PullSteer at most.
    public static Vector3 PullStep(Vector3 pos, Vector3 target, float dt)
    {
        float k = PullSteer;
        if (float.IsPositiveInfinity(k)) return target;
        return Vector3.MoveTowards(pos, target, k * Mathf.Max(0f, dt));
    }
    public static float Depth => set != null ? pass.Depth : 0f;

    // THE THREAT is live: down low, before the wind-down (the cannons fire, the elites dogfight).
    public static bool Hostile => set != null && pass.Hostile;
    // THE REWARDS are on: from reaching low altitude until the ship is back at cruise (or, on a low boss world, the denied climb).
    public static bool Rewarding => set != null && pass.Rewarding;
    // Nothing but the pass's own elites comes in: from the dive until the boss warning takes over (enmiesOnBoard, WorldHazards).
    public static bool SuspendsSpawning => set != null && (holdSpawns || ClimbPunch);
    // The ship stays down for this world's boss (the Dune-Eater, the Iron Kraken) and it is down there now.
    public static bool LowBossFight => set != null && pass.StaysLow && pass.ReachedLow && (pass.Phase == AltitudePhase.Low || pass.Phase == AltitudePhase.Stall);
    // ... or it is on its way down for it: this world's boss warning is the short one (BossWarningConfig.Lead).
    public static bool LowBossAhead => set != null && pass.StaysLow &&
        (pass.Phase == AltitudePhase.Warn || pass.Phase == AltitudePhase.Dive || pass.Phase == AltitudePhase.Low || pass.Phase == AltitudePhase.Stall);

    // Star dust is released this many times as fast (PickupRules.StarDustRate): the shower, while the rewards are on down low.
    // THE GRAVITY RUN (GravityRun: the pull to the boss approach) releases x3 instead; after it the shower's x1.71 runs on
    // while the rewards are (a low boss world's warning down low).
    public static float DustRate => GravityRun.Active ? GravityRun.DustRate : Rewarding && pass.Phase == AltitudePhase.Low ? AltitudeTuning.LowDustRate : 1f;
    // Everything earned counts x this (RunScore.LowBonus): x1.5 while the rewards are on.
    public static float ScoreBonus => Rewarding ? AltitudeTuning.LowScoreMultiplier : 1f;
    // The EliteDirector's own gap clock does not run during the pass (the dogfight brings the pass's elites in).
    public static float EliteGapRate => SuspendsSpawning ? 0f : 1f;

    // The last pass's tally (the banner as the ship levels out).
    public static long TallyScore { get; private set; }
    public static int TallyDust { get; private set; }
    public static bool TallyClean { get; private set; }
    public static int Tallies { get; private set; }

    // One frame (WorldBackdrop.Step), dt already scaled.
    public static void Step(WorldBackdrop wb, float dt)
    {
        var current = wb != null ? wb.Current : null;
        if (current != null && current == left) return;   // the run is being left: the dying scene's pass stays let go
        left = null;
        if (current != set)
        {
            // a new set: a world change, the run's first, a scene: start this visit at cruise (a climb: in the roots)
            Reset();
            set = current;
            BeginVisit(current != null ? current.Spec.world : null);
        }
        if (set == null) return;
        string world = set.Spec.world;
        var input = InputOverride != null ? InputOverride() : Read(world);
        if (!AltitudeTuning.Enabled) input.live = false;   // the switch wins over everything (a pass under way climbs back out)
        if (!pass.Climb && DescentDev.Tick(pass, world, input, dt))       // (developer: DESCENT RUSH jumps the level to the pass)
        {
            // ... which moved the level clock: this frame's pass reads the clock it was moved to
            input = InputOverride != null ? InputOverride() : Read(world);
            if (!AltitudeTuning.Enabled) input.live = false;
        }
        if (pass.Climb) StepClimb(wb, world, dt, input);
        else if (pass.Step(dt, input))
        {
            Banner(AltitudeTuning.WarnBanner);
            if (veil == null) veil = AltitudeVeil.For(world);
            if (veil != null) veil.Prepare();
            if (clouds == null) clouds = AltitudeClouds.For(world);
            if (clouds != null) clouds.Prepare();   // (its pool is made on the warning's first frame)
            GroundCannons.Prepare(world);
        }
        Events(world, input);
        set.SetGroundScale(pass.Scale);
        if (veil != null)
        {
            veil.Step(dt, pass, wb.transform.position, set.HalfWidth, set.HalfHeight);
            // (staying low for the boss: the clouds are let go once the pass is over, not held through the fight)
            if (pass.Phase == AltitudePhase.Done || (pass.PassOver && pass.Phase == AltitudePhase.Low)) { veil.Release(); veil = null; }
        }
        // the clouds at the ship's own height (the linger after a climb, the cruise banks): the same pool, kept for the visit
        if (clouds == null && !cloudless && input.live && (pass.Phase == AltitudePhase.Cruise || pass.Phase == AltitudePhase.Done))
        {
            clouds = AltitudeClouds.For(world);
            cloudless = clouds == null;   // (Space: none, and no asking again this visit)
            if (clouds != null) clouds.Prepare();
        }
        if (clouds != null)
        {
            clouds.Step(dt, pass, wb.transform.position, set.HalfWidth, set.HalfHeight, Air(input));
            // (staying low for the boss: the clouds are let go once the pass is over, not held through the fight)
            if (pass.PassOver && pass.Phase == AltitudePhase.Low) { clouds.Release(); clouds = null; }
        }
        float realDt = Application.isPlaying ? Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) : dt;
        AltitudeSpeed.Step(pass, dt);
        AltitudeFeel.Step(pass, world, dt, realDt);
        AltitudeDenied.Step(dt);
        // the card goes with a death, a way out, an entry or the switch (it would otherwise hold over them)
        if (AltitudeGlitchText.Active && (!input.live || input.blocked || input.forceClimb)) AltitudeGlitchText.Reset();
        AltitudeGlitchText.Step(dt);
        AltitudeShipFx.Step(pass, set, dt);
        GravityRun.Step(dt);
        if (pass.Phase == AltitudePhase.Warn && dt > 0f && !AltitudeSwallow.Warmed) AltitudeSwallow.WarmStep();
        AltitudeSwallow.Step(dt);
        GroundCannons.Step(set, pass, dt);
        EntryShadows.Step(set, dt);
        // the hold on ordinary spawns ends when the boss warning takes over, or the visit's pass is done without one coming
        if (holdSpawns && ((pass.StaysLow && pass.ReachedLow ? input.bossRunning : input.bossNear) || !input.live || (pass.Phase == AltitudePhase.Done && input.secondsLeft > AltitudeTuning.BossWarnSeconds + 6f)))
            holdSpawns = false;
    }

    // A new visit's start: a climb world (Spire) begins in its roots, every other world at cruise.
    static void BeginVisit(string world)
    {
        climbSwaps = 0;
        if (ClimbTuning.IsClimbWorld(world))
        {
            pass.BeginClimb(world);
            climb.Begin(pass.LowScale);
            ClimbBands.Begin();
            GroundCannons.Prepare(world);   // (the roots' guns are warmed from the first frame: there is no dive's warning to do it in)
            GroundCannons.BeginPass();
        }
        else pass.Begin(world);
    }

    // One frame of the climb (Spire): the state machine steps on the level clock, the pass mirrors it, and the band's set is staged
    // from the warn and swapped inside the punch, under the cloud.
    static void StepClimb(WorldBackdrop wb, string world, float dt, in AltitudeInput input)
    {
        var ci = new ClimbInput { live = input.live, levelClock = input.levelClock, secondsLeft = input.secondsLeft, blocked = input.blocked, forceUp = input.live && input.forceClimb };
        int warns = climb.Warnings;
        climb.Step(dt, ci);
        pass.DriveClimb(climb, input.live);
        if (climb.Warnings != warns) PrepareClimbArt(world);
        if (wb != null && climb.Staging) wb.StageBand(world, ClimbTuning.VariantOf(climb.Target));
        if (climb.Swaps != climbSwaps)
        {
            climbSwaps = climb.Swaps;
            SwapBackdrop(wb, climb.ShownBand);
        }
        if (wb != null && wb.OutgoingSet != null) wb.OutgoingSet.SetGroundScale(pass.Scale);   // (the set fading out rides the same ground)
    }

    // "ASCENDING" is up: the speed lines, the cloud banks and (with the stage) the next band's set start building.
    static void PrepareClimbArt(string world)
    {
        if (veil == null) veil = AltitudeVeil.For(world);
        if (veil != null) veil.Prepare();
        if (clouds == null) clouds = AltitudeClouds.For(world);
        if (clouds != null) clouds.Prepare();
    }

    // The next band's set takes over, cross-faded in under the punch's cloud. The visit goes on with the new set: nothing is reset.
    static void SwapBackdrop(WorldBackdrop wb, int band)
    {
        ClimbBands.Show(band);
        if (wb == null) return;
        if (wb.SwapBand(ClimbTuning.VariantOf(band), true) && wb.Current != null) set = wb.Current;
    }

    // What changed this frame in the pass: the cues, the rolls, the rewards.
    static void Events(string world, in AltitudeInput input)
    {
        if (pass.Dives != dives)
        {
            dives = pass.Dives;
            holdSpawns = true;                       // the field clears: nothing new from here to the boss warning
            GroundCannons.BeginPass();
            // the board is swallowed by the cloud (AltitudeSwallow); the ship's grab, sway and rolls are AltitudeShipFx's
            AltitudeSwallow.Begin();
        }
        if (pass.ReachedLow && !reachedLow)
        {
            reachedLow = true;
            scoreAtLow = Score(); dustAtLow = Dust(); hitsAtLow = Hits();
        }
        if (pass.WindDowns != windDowns)
        {
            windDowns = pass.WindDowns;
            // (a low boss world's "ASCENDING" is the denied climb's lie: it comes up AscendLead before the pull-up, below)
            if (input.live && !input.forceClimb) { if (pass.StaysLow) ascendDue = true; else Banner(AltitudeTuning.AscendBanner); }
        }
        if (pass.Climbs != climbs)
        {
            climbs = pass.Climbs;
            if (pass.Restores > 0 && input.live) Banner(AltitudeTuning.RestoredBanner);   // the lock breaks after the boss
            if (pass.Restores > 0) LowBossEmergence.Release();
            if (pass.ReachedLow)
            {
                // (the way out after a low boss: its clouds were let go with the pass, so the climb gets them again)
                if (clouds == null) { clouds = AltitudeClouds.For(world); if (clouds != null) clouds.Ensure(); }
                AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full);
                if (pass.Restores == 0) Vacuum(AltitudeTuning.ClimbSeconds);
            }
        }
        // THE DENIED CLIMB'S TEXT (AltitudeGlitchText): "ASCENDING" as a climb's card, the hack as the pull-up starts, and the
        // lock line slamming in on the lock itself, with the hit
        if (ascendDue && pass.StaysLow && pass.Phase == AltitudePhase.Low && pass.Stalls == stalls && input.live &&
            input.secondsLeft <= AltitudeTuning.LowBossAttemptLead + AltitudeGlitchText.AscendLead)
        {
            ascendDue = false;
            Banner(AltitudeTuning.AscendBanner, AltitudeTuning.BannerSeconds, WorldBanner.Style.Classic, true);
            AltitudeGlitchText.Ascend(AltitudeTuning.AscendBanner, AltitudeTuning.LockBanner(world));
        }
        if (pass.Stalls != stalls)
        {
            stalls = pass.Stalls;
            ascendDue = false;
            AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Stalled);
            AltitudeGlitchText.Corrupt(AltitudeTuning.LockBanner(world), text => Banner(text));
        }
        if (pass.Locks != locks)
        {
            locks = pass.Locks;
            LockJolt();
            AltitudeGlitchText.Reveal();   // "ASCENT DENIED" slams in now, on the hit
            EliteDogfight.SecondWave();    // (the dogfight carries on through the denial: a fresh wave for the warning)
        }
        if (pass.PassOver && !passOver)
        {
            passOver = true;
            // (development builds and the Editor: what the cannons did this pass -- "did they spawn?" is answered in the log)
            LastPassReport = "[Altitude] low pass over on " + world + ": " + GroundCannons.PassReport();
            if (Debug.isDebugBuild) Debug.Log(LastPassReport);
            if (reachedLow && input.live)
            {
                Tally(world);
                if (pass.StaysLow) Vacuum(1.2f);   // (no climb to sweep the dust up on: it comes in as the boss breaks the ground)
            }
        }
    }

    // Tests: the danger card's state instead of DangerCard.Up.
    public static System.Func<bool> CardUpOverride;
    static bool CardUp => CardUpOverride != null ? CardUpOverride() : Application.isPlaying && DangerCard.Up;

    // What the air banks may do this frame (AltitudeClouds.AirInput): a cruise group shows only through calm cruise -- live, at
    // cruise, no danger card, no glitch card, no boss (its warning, intro or fight), no entry or way out -- and starts only with
    // room for it before the dive's warning and the boss warning; what lingers after a climb hurries off for the boss.
    static AltitudeClouds.AirInput Air(in AltitudeInput input)
    {
        var phase = pass.Phase;
        bool calm = input.live && !input.blocked && !input.forceClimb && !input.bossNear && !input.bossRunning &&
                    (phase == AltitudePhase.Cruise || phase == AltitudePhase.Done) && !CardUp && !AltitudeGlitchText.Active;
        var plan = pass.Plan;
        bool room = input.secondsLeft > AltitudeTuning.BossWarnSeconds + AltitudeTuning.CruiseGroupSeconds &&
                    (phase != AltitudePhase.Cruise || !plan.Valid || input.levelClock + AltitudeTuning.CruiseGroupSeconds < plan.diveAt - AltitudeTuning.WarnSeconds);
        // THE RUSH (the gravity run down low, before the wind-down and the boss): a lighter, faster group now and then
        bool rush = input.live && !input.blocked && !input.forceClimb && !input.bossNear && !input.bossRunning && phase == AltitudePhase.Low && pass.ReachedLow &&
                    !pass.WindDown && !pass.PassOver && !pass.Locked && !CardUp && !AltitudeGlitchText.Active;
        bool rushRoom = input.secondsLeft > (pass.StaysLow ? AltitudeTuning.LowBossWarnSeconds : AltitudeTuning.BossWarnSeconds) + AltitudeTuning.RushRoom &&
                        (pass.StaysLow || !plan.Valid || input.levelClock + AltitudeTuning.RushRoom < plan.climbAt - AltitudeTuning.WindDownSeconds);
        var ship = AltitudeShipFx.ShipOverride != null ? AltitudeShipFx.ShipOverride : Application.isPlaying ? ShipSpawn.Live : null;
        return new AltitudeClouds.AirInput
        {
            calm = calm, canStart = calm && room, rush = rush, rushStart = rush && rushRoom, hurry = !input.live || input.bossRunning,
            hasShip = ship != null, ship = ship != null ? ship.transform.position : Vector3.zero,
            shadows = set != null ? set.CloudShadows : null,
        };
    }

    static void Vacuum(float seconds)
    {
        if (!Application.isPlaying) { VacuumsAsked++; return; }
        var ship = ShipSpawn.Live;
        if (ship != null && !buttonClicks.playerDied) { MagnetPull.Vacuum(ship, seconds); VacuumsAsked++; }
    }
    public static int VacuumsAsked { get; private set; }
    public static string LastPassReport { get; private set; }
    // Tests: the real play path (WorldManager's clock, DESCENT RUSH, the art gate) run in edit mode.
    public static bool PlayOverride;
    public static bool Playing => Application.isPlaying || PlayOverride;
    public static int LockJolts { get; private set; }

    // The denied climb: the hit (AltitudeDenied: the jolt and its rumble, the red alarm pulses, the boom and the klaxon, the
    // music cut and slammed back, the haptic pattern).
    static void LockJolt()
    {
        LockJolts++;
        AltitudeDenied.Begin();
    }

    static long Score() { return ScoreSource != null ? ScoreSource() : RunScore.Total; }
    static int Dust() { return DustSource != null ? DustSource() : RunScore.Parts.dustCount; }
    static int Hits() { return HitsSource != null ? HitsSource() : collisionDetection.lifeCounter; }

    // The pass is over: what it paid, on a short banner, and the achievements.
    static void Tally(string world)
    {
        TallyScore = System.Math.Max(0L, Score() - scoreAtLow);
        TallyDust = Mathf.Max(0, Dust() - dustAtLow);
        TallyClean = Hits() <= hitsAtLow;
        Tallies++;
        Banner(TallyLine(TallyScore, TallyDust), AltitudeTuning.TallySeconds);
        AchievementTracker.OnLowPass(world, TallyDust, TallyClean);
    }

    public static string TallyLine(long score, int dust)
    {
        // Two lines: WorldBanner sets the second smaller. (Plain characters only: the banner font has no bullet.)
        return "LOW PASS\n+" + RunScore.Format(score) + "  " + dust + " DUST";
    }

    // The denied climb's line comes up in the alarm style (slam + glitch); every other banner in the classic one.
    static void Banner(string text, float seconds = AltitudeTuning.BannerSeconds)
    {
        Banner(text, seconds, BannerStyle(text));
    }

    // (onCard: the line is drawn by AltitudeGlitchText's card, not WorldBanner: the denied climb's "ASCENDING")
    static void Banner(string text, float seconds, WorldBanner.Style style, bool onCard = false)
    {
        BannersShown++;
        LastBanner = text;
        if (BannerOverride != null) BannerOverride(text);
        else if (Application.isPlaying && !onCard) Show(text, seconds, style);
    }

    // The descent, the climb and the locked climb go up on the danger card (DangerCard; the calm climb in its INFO tone);
    // ALTITUDE RESTORED and the LOW PASS tally on a WorldBanner plate.
    static void Show(string text, float seconds, WorldBanner.Style style)
    {
        if (AltitudeTuning.IsLockBanner(text))
            DangerCard.Show(AltitudeTuning.LockKickerFor(text), text, seconds, TagPalette.Role.Danger);
        else if (text == AltitudeTuning.WarnBanner)
            DangerCard.Show(AltitudeTuning.DescentKicker, AltitudeTuning.DescentTitle, seconds, TagPalette.Role.Danger, DangerCard.Effect.TypeOn);
        else if (text == AltitudeTuning.AscendBanner)
            DangerCard.Show(AltitudeTuning.ClimbKicker, AltitudeTuning.AscendBanner, seconds, TagPalette.Role.Info);
        else WorldBanner.Show(text, seconds, style, BannerRole(text));
    }
    public static WorldBanner.Style BannerStyle(string text) { return AltitudeTuning.IsLockBanner(text) ? WorldBanner.Style.Alarm : WorldBanner.Style.Classic; }
    // What the line means (TagPalette): the locked climb is the danger, the pass's tally a reward, every other call information.
    public static TagPalette.Role BannerRole(string text)
    {
        if (AltitudeTuning.IsLockBanner(text)) return TagPalette.Role.Danger;
        if (text != null && text.StartsWith("LOW PASS")) return TagPalette.Role.Reward;
        return TagPalette.Role.Info;
    }

    // What the game says right now.
    public static AltitudeInput Read(string world)
    {
        var i = new AltitudeInput { secondsLeft = float.PositiveInfinity };
        if (!AltitudeTuning.Enabled || !Playing || startMenu.youAreInTutorial || string.IsNullOrEmpty(world)) return i;
        var wm = WorldManager.Instance;
        if (wm == null || !wm.HasLevelClock || WorldManager.InSpaceLeg || WorldManager.Current.displayName != world) return i;
        i.live = true;
        i.levelClock = wm.LevelClockSeconds;
        i.secondsLeft = wm.DistanceLeft > 0f ? wm.SecondsLeftInWorld : 0f;
        i.bossRunning = BossEncounter.Running;
        i.bossNear = i.bossRunning || BossWarning.Active || wm.DistanceLeft <= 0f;
        bool wayOut = wm.PortalIsOpen || Planetfall.Live != null || Liftoff.Live != null || PortalArrival.Active;
        // low altitude ends (quickly) for the boss -- its warning or the fight -- the portal and every way out of the world; a
        // LOW BOSS world (the Dune-Eater, the Iron Kraken) stays down for its boss and comes up only for the way out
        i.forceClimb = wayOut || (i.bossNear && !AltitudeTuning.LowBoss(world)) || (BossEncounter.DoneInWorld(WorldManager.CurrentIndex) && !BossEncounter.Running);
        // nothing STARTS through an entry, a transition, a death or a cinematic (a running move just carries on, frozen if the world is)
        i.blocked = WorldEntry.Active || WorldTransition.InProgress || Liftoff.InFlight || buttonClicks.playerDied || DeathCrash.Running ||
                    ShipPowerController.CinematicClearActive;
        return i;
    }

    // DESCENT RUSH LOOP (DescentDev): this visit's pass is played again from cruise -- the ground is already there (the pass
    // is over), the cannons on it stay, the cues and counters start afresh.
    public static void DevRestartPass()
    {
        if (set == null) return;
        string world = set.Spec.world;
        AltitudeSpeed.RestoreNow();   // (the replay starts from the speed the ship came down with)
        set.SetGroundScale(1f);
        pass.Begin(world);
        dives = climbs = windDowns = stalls = locks = 0;
        reachedLow = passOver = holdSpawns = ascendDue = false;
        AltitudeGlitchText.Reset();
        AltitudeFeel.Reset();
        GravityRun.Reset();
    }

    // THE RUN IS LEFT (GameStateReset.Clear: Replay, Home, the dock, a quit -- every way out of gameS1). The way out sets
    // timeScale back to 1 and clears the dead flag BEFORE its scene load lands (a frame later), so without this the dead
    // run's pass ran on through that frame -- unfrozen, the pilot no longer "dead" to Read(), so not even blocked: the dive's
    // zoom moving, a cue or a shell, the held speed written over Replay's 0. Everything is let go here instead, at the
    // press, and the dying scene's set is never stepped again; the next scene's backdrop (a new set) starts at cruise. The
    // backdrop's own teardown (WorldBackdrop.OnDestroy) still resets once more as the scene goes.
    public static void LeaveRun()
    {
        var leaving = WorldBackdrop.Instance != null && WorldBackdrop.Instance.Current != null ? WorldBackdrop.Instance.Current : set;
        Reset();
        left = leaving;
    }

    // Back to cruise at once and everything let go (a new set, a scene change, tests). The plain state goes first and every
    // part's own teardown is guarded, so a part that fails to let go (a destroyed object mid-unload) can never leave the
    // rest -- the speed hold, the spawn hold, the threat -- held into the next run.
    public static void Reset()
    {
        var was = set;
        var wasVeil = veil;
        var wasClouds = clouds;
        veil = null;
        clouds = null;
        cloudless = false;
        set = null;
        left = null;
        dives = climbs = windDowns = stalls = locks = 0;
        reachedLow = passOver = holdSpawns = ascendDue = false;
        climbSwaps = 0;
        climb.Begin(1f);
        ClimbBands.End();
        pass.Begin(null);
        AltitudeSpeed.Drop();
        Safe("ground", () => { if (was != null && was.Root != null) was.SetGroundScale(1f); });
        Safe("veil", () => { if (wasVeil != null) wasVeil.Release(); });
        Safe("clouds", () => { if (wasClouds != null) wasClouds.Release(); });
        Safe("denied", AltitudeDenied.Reset);
        Safe("glitch", AltitudeGlitchText.Reset);
        Safe("feel", AltitudeFeel.Reset);
        Safe("ship fx", AltitudeShipFx.Reset);
        Safe("swallow", AltitudeSwallow.Reset);
        Safe("pull rumble", () => AltitudeSfx.Pull(0f, 1f));
        Safe("cannons", GroundCannons.Reset);
        Safe("entry shadows", EntryShadows.Reset);
        Safe("dogfight", EliteDogfight.Reset);
        Safe("low boss", LowBossEmergence.Release);
        Safe("descent rush", DescentDev.Reset);
        Safe("gravity run", GravityRun.Reset);
    }

    static void Safe(string part, System.Action reset)
    {
        try { reset(); }
        catch (System.Exception e) { ResetFailures++; Debug.LogError("[Altitude] reset of the " + part + " failed: " + e); }
    }
    public static int ResetFailures { get; private set; }   // (tests: must stay 0)

    public static void ResetCounters() { BannersShown = 0; LastBanner = null; Tallies = 0; VacuumsAsked = 0; LockJolts = 0; }
}
