using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Runs the active ship's power on a cooldown.
//
// Attached to the player ship at runtime by ShipPowerBootstrap, so no prefab or
// scene wiring is needed. Everything here is Inspector-tunable.
//
// Used to require a second finger on screen to spend a charged power, with a
// text readout telling the player to do that -- clunky on a one-touch game,
// and easy to miss entirely. It now fires itself the moment it is ready, no
// input at all, and UltimateGun gives the player something to watch coming:
// a small weapon that slides out of the ship's left side over the last
// second or so before it goes off, and ChargeIndicator -- a per-ship
// animated piece of that weapon in front of the hull -- shows the charge
// building (see WeaponStyleTable). Collecting star dust or an atom shaves
// time off the current countdown (see ReduceTimer, called from
// collisionDetection's pickup handling), so playing well gets the ultimate
// back faster.
//
// 1.3.0, PULL BACK (UltimateSettings.PullBack; Options > ULTIMATE; docs/pullback-ultimate.md): the charged ultimate
// no longer fires itself. It BANKS -- up to UltimateSettings.MaxBank (2) charges, the countdown rerolled and running on
// for the second while the first waits, and stopped while both are held -- and a sudden pull of the finger toward the
// bottom of the screen (PullBackDetector, fed from Update) fires ONE of them, like a trigger. A pull with nothing
// banked does nothing. In AUTO (and with FeatureFlags.PullbackUltimate off) every line below behaves as it always did.
public class ShipPowerController : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("The countdown is rerolled to a random point in this range every " +
             "time the power fires, then counts down on its own -- only while " +
             "the game is actually running (finger down, not dead) -- and " +
             "fires itself the instant it reaches zero.")]
    public Vector2 cooldownRange = new Vector2(30f, 60f);

    [Tooltip("How many seconds before firing the gun starts sliding out.")]
    public float extendLeadSeconds = 1.2f;

    [Header("Pickup timer boost")]
    [Tooltip("Seconds shaved off the current countdown per Star Dust (small star) pickup collected.")]
    public float secondsPerDust = DustCutSeconds;

    [Tooltip("Seconds shaved off the current countdown per Bright Star (large star) pickup collected.")]
    public float secondsPerBrightStar = BrightStarCutSeconds;

    [Tooltip("Seconds shaved off the current countdown per atom collected -- " +
             "the blue shield atom and the green heal atom count the same.")]
    public float secondsPerAtom = AtomCutSeconds;

    [Tooltip("Seconds shaved off the current countdown by a red pause atom -- " +
             "smaller than secondsPerAtom because the violet capacitor atom is " +
             "the dedicated charge-cutter now (the red atom also gives a free shot).")]
    public float secondsPerRedAtom = RedAtomCutSeconds;

    [Tooltip("Seconds shaved off the active weapon charge by a violet capacitor atom.")]
    public float secondsPerCooldownAtom = CooldownAtomCutSeconds;

    // The atoms' charge cuts as shipped (the fields' defaults; the controller
    // is added at runtime, so these are the values played). The codex quotes
    // them (CodexCatalogue.*Cut).
    public const float DustCutSeconds = 0.4f;       // Star Dust (smStar1)
    public const float BrightStarCutSeconds = 0.8f; // Bright Star (LargeStar1)
    public const float AtomCutSeconds = 7f;          // blue shield, green heal
    public const float RedAtomCutSeconds = 5f;       // red pause atom
    public const float CooldownAtomCutSeconds = 12f; // violet capacitor (up to)

    [Header("Cinematic attack")]
    [Tooltip("Real seconds the top tier's attack stays active after it has " +
             "played its part -- the normal end of the cinematic state.")]
    public float cinematicHoldSeconds = 0.3f;

    [Tooltip("Real seconds the closing ease-out lasts when the cinematic state ends.")]
    public float cinematicEaseOutSeconds = 0.2f;

    // The countdown runs on its own (running world time) and on pickups. A world
    // transition (WorldTransition.InProgress: the open portal, a planetfall, a
    // lift-off) holds it -- see TransitionFrozen.

    // Times the ultimate has gone off.
    public int UltimatesFired { get; private set; }

    public static ShipPowerController Instance { get; private set; }
    // True from the moment the top tier's attack fires until it has ended --
    // including the short ease-out at the end.
    public static bool CinematicClearActive { get; private set; }
    // True only during that closing ease-out.
    public static bool CinematicExiting => CinematicClearActive && exiting;
    // Set when the attack's state ended early because every on-screen target
    // was gone, rather than by the hold timer running out.
    public static bool LastCinematicEndedEarly { get; private set; }

    static bool exiting;
    static float exitStartedAt; // PauseClock
    static float exitSeconds;

    ShipLoadout loadout;
    int shipIndex;
    ShipAttackRunner runner;
    SecretPowerController secret;
    float timer;
    float cooldown;
    UltimateGun gun;
    ChargeIndicator indicator;
    WingAmmo wing;
    // Cinematic clear bookkeeping (see BeginCinematic / TickCinematic).
    int onScreenAtStart;
    bool launchesDone;
    float holdUntil;
    // ---- PULL BACK: the bank and the trigger ---------------------------------------------------------------
    // A pull that cannot fire this very frame (the world is stopped for a moment: a hint's self-pause, a boss's
    // entrance) is kept this long. An ultimate still playing never holds a pull up: the charges stack (TryPullFire).
    public const float PullBufferSeconds = .35f;
    public const string ReadyLabel = "ULTIMATE READY", ReadyTwoLabel = "ULTIMATE x2", BankFullLabel = "CHARGE FULL";

    readonly PullBackDetector pull = new PullBackDetector();
    int banked;
    float pullWanted;      // seconds a recognised pull is still waiting to fire
    // The ultimate is fired by a pull (asked every frame: the flag and the setting can change under a developer's hand).
    public bool Manual => UltimateSettings.PullBack;
    // Charges held, ready to fire (always 0 in AUTO).
    public int Banked => banked;
    public bool BankFull => banked >= UltimateSettings.MaxBank;
    // Charges banked this run, pulls the detector recognised, and pulls that fired.
    public int BanksEarned { get; private set; }
    public int PullsSeen { get; private set; }
    public int PullsFired { get; private set; }
    public PullBackDetector Pull => pull;

    public float Charge01 => cooldown <= 0f ? 1f : Mathf.Clamp01(1f - timer / cooldown);
    // Seconds of running world time until the ultimate fires.
    public float SecondsLeft => timer;
    public int ShipIndex => shipIndex;
    public ChargeIndicator Indicator => indicator;
    public WingAmmo Wing => wing;
    public ShipLoadout Loadout => loadout;
    public ShipAttackRunner Runner => runner;
    public SecretPowerController Secret => secret;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        FinishCinematic();
    }

    void Start()
    {
        // Both from the ship actually flying, so an unowned saved selection
        // (which flies the starter) can't hand the starter another's power.
        shipIndex = ShipId.Of(gameObject, ShipId.Equipped());
        loadout = ShipLoadoutTable.For(shipIndex);
        cooldown = RollCooldown();
        timer = cooldown;
        gun = UltimateGun.Attach(gameObject);
        FloatieBattery.Attach(gameObject, shipIndex, gun);   // the floaties' small guns (FloatieGuns.cs)
        indicator = ChargeIndicator.Attach(this);
        wing = WingAmmo.Attach(this);   // PULL BACK: the held charges, loaded under the wings
        runner = ShipAttackRunner.Attach(gameObject, shipIndex);
        secret = SecretPowerController.Attach(gameObject, shipIndex);
        // a premium hull's timed mini-warheads (PremiumShips tiers)
        if (PremiumShips.IsPremium(shipIndex)) ParagonMissiles.Attach(gameObject, shipIndex);
    }

    // ---- world transitions ---------------------------------------------
    //
    // While the world changes (WorldTransition.InProgress: the open portal,
    // a planetfall's approach and descent, a lift-off's climb and interlude,
    // until the new world is live and the pilot has control) the charge is
    // frozen: the countdown doesn't tick,
    // pickups don't cut it, it never fires (the gun stays tucked in), a red
    // atom's free shot is dropped and one already queued waits. Whatever was
    // earned is kept and carries on the moment the transition is over. The
    // pickups themselves still pay everything else (shield, heal, pause,
    // points); only their charge is void.
    public static bool TransitionFrozen => WorldTransition.InProgress;

    // The charge can't move or fire right now (a world transition).
    bool ChargeHeld => TransitionFrozen;

    void Update()
    {
        FeedFinger(TouchInput.IsPressed, TouchInput.Position, Time.unscaledDeltaTime);
        Step(Time.deltaTime);
    }

    // One frame of the finger (screen pixels), on real time: the pull-back detector's only input. A press that belongs
    // to the pause menu's buttons or to a hint chip is not the pilot's steering hand, and neither is a finger in the air.
    // Public so edit-mode tests can replay a touch trace.
    public void FeedFinger(bool pressed, Vector2 screen, float unscaledDt)
    {
        if (pullWanted > 0f) pullWanted = Mathf.Max(0f, pullWanted - unscaledDt);
        if (!Manual) { pull.Release(); pullWanted = 0f; return; }
        if (!pressed || PauseQuickActions.IsScreenPointOnAction(screen) || FirstTimeHints.PressOnChip || DronePicks.PressOnCard) { pull.Release(); return; }
        if (!pull.Sample(PullBackInput.ToMm(screen), unscaledDt)) return;
        PullsSeen++;
#if PAUSE_DEV
        if (!Application.isEditor) Debug.Log("[PULLDBG] PULL recognised: banked=" + banked + " runs=" + (runner != null ? runner.ActiveRuns : 0) + " cinematic=" + CinematicClearActive + " timeScale=" + Time.timeScale.ToString("F2") + " mmPerPx=" + PullBackInput.MmPerPixel.ToString("F4"));
#endif
        // nothing charged: the pull is nothing (never kept for a charge that arrives later)
        if (banked > 0) pullWanted = PullBufferSeconds;
    }

    // One frame. Public so edit-mode tests can step it with a real dt.
    public void Step(float dt)
    {
        TickCinematic();

        bool running = !buttonClicks.playerDied &&
                       (TouchInput.IsPressed || score.pauseCounter <= 0);
        // (a boss's entrance holds the charge too: nothing fires into its slow motion)
        bool transit = TransitionFrozen || BossEncounter.ScriptedEntrance;

        bool manual = Manual;
        // (the setting or the flag went back to AUTO with charges held: the next running frame fires as AUTO does)
        if (!manual && banked > 0) { banked = 0; timer = 0f; pullWanted = 0f; }

        float before = timer;
        // both charges held: the countdown waits (a fresh one, rolled when the second banked)
        if (running && timer > 0f && !transit && !(manual && BankFull)) timer -= dt;
        // the gun starts sliding out: a ship with a charge cue (the Ion Lancer's whine) starts it now
        if (before > extendLeadSeconds && timer <= extendLeadSeconds && timer > 0f) UltimateAudio.Charge(shipIndex);

        float extendTarget = !transit && timer <= extendLeadSeconds
            ? 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, extendLeadSeconds))
            : 0f;
        if (gun != null) gun.Tick(extendTarget);

        if (running && timer <= 0f && !transit)
        {
            if (manual) Bank();
            else Fire();
            cooldown = RollCooldown();
            timer = cooldown;
        }
        // (not into a stopped clock: a first-time hint's self-pause freezes the world with the finger still down)
        if (manual && pullWanted > 0f && TryPullFire(running && Time.timeScale > 0f, transit)) pullWanted = 0f;
#if PAUSE_DEV
        else if (manual && pullWanted > 0f && !Application.isEditor) Debug.Log("[PULLDBG] pull waiting: banked=" + banked + " running=" + running + " timeScale=" + Time.timeScale.ToString("F2") + " transit=" + transit + " dead=" + buttonClicks.playerDied);
#endif
        // a pulled charge locking into its firing slot goes off
        ServiceChamber(dt, running && Time.timeScale > 0f && !transit);

        // after the ultimate, so a free shot waiting on it goes right after
        ServiceFreeShots(running && Time.timeScale > 0f);
    }

    // PULL BACK: the countdown ran out. The charge is held, not fired.
    void Bank()
    {
        if (BankFull) return;
        banked++;
        BanksEarned++;
        if (indicator != null) indicator.Banked(banked);
        if (wing != null) wing.Banked(banked);   // its munition pops onto its wing
        UltimateShotSound.Tick(shipIndex, 2);   // the top of the three rising ticks: armed
        if (Application.isPlaying) Haptics.Play(Haptics.Pulse.Light);
        var hud = ScoreHud.Current;
        if (hud != null) hud.ShowWord(banked >= 2 ? ReadyTwoLabel : ReadyLabel, transform.position + Vector3.up * 1.1f, TagPalette.Reward);
    }

    // The trigger: one banked charge fires, if it can right now. It cannot while the world is stopped (dead, paused,
    // a world transition, a boss's entrance). There is NO wait between charges (user, 1.3.0: "you should be able to
    // spam all your shots"): a pull on top of an ultimate that is still playing fires at once and the two attacks
    // overlap -- the runner plays up to ShipAttackRunner.MaxRuns at a time, every verb's state is kept per run, and a
    // second cinematic fired into the first extends the one cinematic state (Fire).
    public bool TryPullFire(bool running, bool transit)
    {
        if (!Manual || banked <= 0 || !running || transit || buttonClicks.playerDied) return false;
        if (wing != null) wing.Launch(banked, loadout.attackName);   // the trigger, seen: the munition leaves its wing
        banked--;
        PullsFired++;
        // the armed munition slides into the firing slot; the ultimate goes off when it locks there (ServiceChamber)
        if (chambered < chamber.Length) chamber[chambered++] = ChamberSeconds;
        else { if (gun != null) gun.Punch(); Fire(); }
        return true;
    }

    // PULL BACK: a pull's munition moves from its wing into the firing slot ahead of the nose, locks there, and the
    // ultimate fires at the lock (user, 2026-12-08: "when a firing happens the armed ammo comes into position and then
    // gets triggered"). Short, so the pull still feels instant. One timer per pull in flight (two pulls back to back
    // both chamber: there is still no wait between charges). Gameplay time: it holds while the world is stopped; a
    // death drops what is still chambering.
    public const float ChamberSeconds = .12f;
    readonly float[] chamber = new float[UltimateSettings.MaxBank];
    int chambered;
    public int Chambering => chambered;

    void ServiceChamber(float dt, bool live)
    {
        if (chambered == 0) return;
        if (buttonClicks.playerDied) { chambered = 0; return; }
        if (!live) return;
        for (int i = 0; i < chambered; i++) chamber[i] -= dt;
        while (chambered > 0 && chamber[0] <= 0f)
        {
            for (int i = 1; i < chambered; i++) chamber[i - 1] = chamber[i];
            chambered--;
            if (gun != null) gun.Punch();   // straight to its firing slot: the shot leaves at the lock
            Fire();
        }
    }

    // ---- red atom free shot ---------------------------------------------
    //
    // Picking up a red atom fires the ship's main weapon once, for free: the
    // same attack at the same weapon level (skins), scoring through
    // ShipAttackHits like any firing. It never touches timer or cooldown, so
    // the charge meter keeps its progress and the ultimate still goes off
    // exactly when it would have; the gun drone and the charge indicator's
    // release are left alone too -- only a red flash on the indicator and a
    // "FREE SHOT" word say why it fired.
    //
    // It waits (queued, up to MaxPendingFreeShots) rather than break or crowd
    // anything: while the world is frozen, through a world transition (one
    // picked up during it is dropped -- TransitionFrozen), while the ultimate is sliding out
    // or about to fire, through the top tier's cinematic, and while an attack
    // of this ship is still mid-fire (a beam, blowtorch, orbit, burst, sentries)
    // -- it then goes the moment that one ends. Projectiles already in flight
    // don't hold it up. The top tier fires its own verb, shortened
    // (AttackRun.quick) -- no slow motion.

    public const int MaxPendingFreeShots = 3;
    public const string FreeShotLabel = "FREE SHOT";

    int pendingFree;
    public int PendingFreeShots => pendingFree;
    public int FreeShotsFired { get; private set; }

    // Why a free shot has to wait right now (world freezing aside).
    public bool FreeShotBlocked =>
        CinematicClearActive ||
        TransitionFrozen ||
        timer <= extendLeadSeconds ||   // (PULL BACK: a held charge is not "about to fire"; only the slide-out to a bank waits)
        chambered > 0 ||                // (a pulled one locking into its slot IS)
        (runner != null && runner.ActiveRuns > 0);

    // collisionDetection: a red atom was collected. A pickup only happens
    // while the world moves, so it fires straight away unless blocked.
    public void FreeShot()
    {
        if (buttonClicks.playerDied || ChargeHeld) return;
        pendingFree = Mathf.Min(pendingFree + 1, MaxPendingFreeShots);
        ServiceFreeShots(Time.timeScale > 0f);
    }

    // Fires one queued free shot if nothing is in the way. Called every
    // frame from Update; never touches timer / cooldown.
    public void ServiceFreeShots(bool worldRunning)
    {
        if (pendingFree <= 0) return;
        if (buttonClicks.playerDied) { pendingFree = 0; return; }
        if (!worldRunning || FreeShotBlocked) return;
        if (runner == null) runner = ShipAttackRunner.Attach(gameObject, shipIndex);
        if (!runner.FireFree()) return;
        pendingFree--;
        FreeShotsFired++;
        if (indicator != null) indicator.FlashFree();
        var hud = ScoreHud.Current;
        if (hud != null) hud.ShowWord(FreeShotLabel, transform.position + Vector3.up * 1.1f, TagPalette.Reward);
    }

    // A fresh countdown: a random point in cooldownRange, shortened by the
    // ship's weapon level (ShipWeaponUpgrades: bought hull colours).
    float RollCooldown()
    {
        float s = Random.Range(cooldownRange.x, cooldownRange.y) * ShipWeaponUpgrades.CooldownScale(shipIndex);
        // (from loop 2, longer every world, no cap: LoopDifficulty.CooldownScale)
        return Mathf.Max(1f, s - ShipWeaponUpgrades.CooldownSecondsCut(shipIndex)) * LoopDifficulty.CooldownScale;
    }

    public int WeaponLevel => ShipWeaponUpgrades.Level(shipIndex);

    // Called from collisionDetection when the player collects star dust or
    // an atom -- speeds up the current countdown rather than waiting it out.
    public void ReduceTimer(float seconds)
    {
        // Ignore non-positive cuts; an already-ready weapon (timer 0) stays at 0.
        if (seconds <= 0f || ChargeHeld) return;
        if (Manual && BankFull) return;   // both charges held: nothing left to charge
        timer = Mathf.Max(0f, timer - seconds);
    }

    // A blue or green atom was caught (collisionDetection): its cut to the
    // countdown (ReduceTimer) is shown as a pulse of the charge read-out in
    // the atom's colour. Star dust cuts silently -- it comes in clusters.
    public void AtomCharged(Color colour)
    {
        // a held / transition-frozen charge took no cut: nothing to show
        if (indicator != null && !ChargeHeld) indicator.FlashAtom(colour);
    }

    // A fresh, empty charge of `seconds` (the suites set a known charge with it).
    public void Arm(float seconds)
    {
        cooldown = Mathf.Max(.01f, seconds);
        timer = cooldown;
    }

    // Tests and previews: this many charges held, as if banked (PULL BACK only).
    public void SetBanked(int charges)
    {
        banked = Manual ? Mathf.Clamp(charges, 0, UltimateSettings.MaxBank) : 0;
        if (indicator != null) indicator.Banked(banked);
    }

    // Violet capacitor atom: a stronger, dedicated cut to the weapon charge.
    // Never fires the weapon itself -- a cut to zero leaves Update to fire it
    // on its next running frame, with the usual slide-out. Returns the
    // seconds actually cut: min(secondsPerCooldownAtom, what was left).
    public float ReduceWeaponCooldown()
    {
        if (TransitionFrozen) return 0f;
        float cut = Mathf.Min(Mathf.Max(0f, secondsPerCooldownAtom), Mathf.Max(0f, timer));
        ReduceTimer(secondsPerCooldownAtom);
        if (indicator != null) indicator.FlashCharge();
        return cut;
    }

    // The ship's word for a capacitor pickup: "WEAPON CHARGED" when the cut
    // emptied the countdown, otherwise "-Ns CHARGE" with the seconds cut.
    // Labels are cached, so a pickup allocates nothing.
    public const string WeaponChargedLabel = "WEAPON CHARGED";
    // ... and during a world transition, when it cuts nothing.
    public const string ChargeHeldLabel = "CHARGE HELD";
    static string[] chargeCutLabels;

    public static string CooldownAtomLabel(float secondsCut, bool fullyCharged)
    {
        if (fullyCharged) return WeaponChargedLabel;
        int s = Mathf.Max(0, Mathf.RoundToInt(secondsCut));
        if (chargeCutLabels == null) chargeCutLabels = new string[61];
        if (s >= chargeCutLabels.Length) return "-" + s + "s CHARGE";
        return chargeCutLabels[s] ?? (chargeCutLabels[s] = "-" + s + "s CHARGE");
    }

    // collisionDetection: a violet capacitor atom was collected. Cuts the
    // charge and returns the word to show.
    public string CollectCooldownAtom()
    {
        if (TransitionFrozen) return ChargeHeldLabel;
        if (Manual && BankFull) return BankFullLabel;
        float cut = ReduceWeaponCooldown();
        return CooldownAtomLabel(cut, timer <= 0f);
    }

    // The ship's main attack. Only the top price tier (ShipLoadoutTable)
    // plays the cinematic attack -- each of the three with its own verb
    // (laser sweep, frost nova, sentries), the state ending when the
    // attack has played its part or the screen is clear; every other
    // ship fires its own directional or limited weapon at normal speed
    // (ShipAttackRunner).
    void Fire()
    {
        UltimatesFired++;
        if (gun != null) gun.Fire();
        if (indicator != null) indicator.Release();
        // (its sound plays as the attack starts: UltimateAudio.Begin from ShipAttackRunner.StartRun)
        if (runner == null) runner = ShipAttackRunner.Attach(gameObject, shipIndex);
        if (!loadout.IsTopTier)
        {
            runner.Fire();
            return;
        }
        // a second cinematic fired while one plays (two banked charges pulled back to back): both attacks run, and the
        // one cinematic state is extended to cover the newer -- its ease-out (if it had begun) is called off, and it
        // holds until the newer has played its part. Never refused: a refused fire would spend the charge for nothing.
        BeginCinematic();
        onScreenAtStart = ClearTarget.CountOnScreen(CameraFit.Main);
        // nothing on screen: there is nothing to "clear", so the state keeps its ordinary hold
        // rather than ending on the very first frame (CheckCleared)
        runner.Fire();
        if (cinematicRoutine != null) StopCoroutine(cinematicRoutine);
        cinematicRoutine = StartCoroutine(CinematicClear());
    }

    Coroutine cinematicRoutine;

    // ---- cinematic attack ------------------------------------------------
    //
    // The top tier's attack plays at normal speed (the runner steps on gameplay
    // time; the world is never slowed). CinematicClearActive only marks it as
    // running, so spawns, boss intros and free shots wait for it. It holds until
    // the attack has played the part that needs it plus cinematicHoldSeconds. It
    // also ends the moment every hazard that was on screen is gone -- hit by the
    // attack, scrolled off, or destroyed some other way. Both endings go through
    // BeginExit(), a short ease-out before the state clears.

    // Starts the state, or (already running) restarts its hold for a newer attack.
    void BeginCinematic()
    {
        CinematicClearActive = true;
        LastCinematicEndedEarly = false;
        exiting = false;
        launchesDone = false;
        holdUntil = float.MaxValue;
        onScreenAtStart = 0;
    }

    // Per frame, on the pause-aware clock (PauseClock). Ends the state on death, when the hold
    // timer runs out, or when the screen has been cleared.
    void TickCinematic()
    {
        if (!CinematicClearActive) return;

        if (buttonClicks.playerDied) { FinishCinematic(); return; }

        if (CinematicExiting)
        {
            // Lifting the finger mid-ease means the world is about to freeze
            // anyway; finish now.
            bool worldRuns = TouchInput.IsPressed || score.pauseCounter <= 0;
            if (!worldRuns || PauseClock.Now - exitStartedAt >= exitSeconds) FinishCinematic();
            return;
        }

        if (launchesDone && PauseClock.Now >= holdUntil) { BeginExit(early: false); return; }
        CheckCleared();
    }

    // Called every frame and straight from the attack, so the state
    // starts ending on the same frame the last target is destroyed.
    void CheckCleared()
    {
        if (!CinematicClearActive || CinematicExiting) return;
        if (onScreenAtStart <= 0) return;
        if (ClearTarget.CountOnScreen(CameraFit.Main) > 0) return;
        PowerFx.Ring(transform.position, 1.4f, ShipExhaust.TintFor(shipIndex) * new Color(1f, 1f, 1f, .55f), .3f);
        BeginExit(early: true);
    }

    // The one way the state ends while the player is alive.
    void BeginExit(bool early)
    {
        if (!CinematicClearActive || CinematicExiting) return;
        LastCinematicEndedEarly = early;
        exitSeconds = Mathf.Max(0f, cinematicEaseOutSeconds);
        exitStartedAt = PauseClock.Now;
        exiting = true;
        if (exitSeconds <= 0f) FinishCinematic();
    }

    static void FinishCinematic()
    {
        CinematicClearActive = false;
        exiting = false;
    }

    // The attack is intentionally input-independent once it has begun:
    // lifting a finger cannot cancel it. Waits (real time, with a safety
    // limit) while the runner says it still wants the state held, then
    // starts the hold.
    IEnumerator CinematicClear()
    {
        float limit = PauseClock.Now + MaxCinematicSeconds;
        while (runner != null && runner.CinematicHold && PauseClock.Now < limit)
        {
            CheckCleared();
            yield return null;
        }
        launchesDone = true;
        holdUntil = PauseClock.Now + cinematicHoldSeconds;
        cinematicRoutine = null;
    }

    // The state never outlasts this, whatever an attack is doing.
    public const float MaxCinematicSeconds = 6f;
}

// Attaches the power controller to the player ship when the game scene loads.
// Finds the ship by its movePlayer component, so it works regardless of which
// ship prefab was spawned.
public static class ShipPowerBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
                              UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        var host = new GameObject("~ShipPowerAttach");
        host.AddComponent<ShipPowerAttach>();
    }
}

// The ship prefab is instantiated a frame or two after the scene loads: it
// announces itself (ShipSpawn), and this waits for that instead of scanning
// the scene every frame, giving up after a while as before. Only gameS1's
// ship (movePlayer) carries powers. Out of play (edit-mode suites, where no
// Start runs) a frame still looks it up.
public class ShipPowerAttach : MonoBehaviour
{
    float giveUp = 5f;
    bool done;
    public bool Done { get { return done; } }

    void OnEnable()
    {
        ShipSpawn.Spawned += OnShip;
        if (ShipSpawn.Live != null) OnShip(ShipSpawn.Live);
    }

    void OnDisable() { ShipSpawn.Spawned -= OnShip; }

    void OnShip(GameObject player)
    {
        if (done || player == null || player.GetComponent<movePlayer>() == null) return;
        if (player.GetComponent<ShipPowerController>() == null)
            player.AddComponent<ShipPowerController>();
        done = true;   // gone on the next frame (never destroyed from inside an event or OnEnable)
    }

    void Update()
    {
        if (!done && ShipSpawn.Live != null) OnShip(ShipSpawn.Live);
        if (!done && !Application.isPlaying)
        {
            var player = Object.FindFirstObjectByType<movePlayer>();
            if (player != null) OnShip(player.gameObject);
        }
        if (done) { if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject); return; }
        giveUp -= Time.unscaledDeltaTime;
        if (giveUp <= 0f) Destroy(gameObject);
    }
}
