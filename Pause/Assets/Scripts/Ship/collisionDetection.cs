using UnityEngine;
using UnityEngine.UI;
using System.Collections;


public class collisionDetection : MonoBehaviour {

    public static bool atomCheck;

    // Phase Cloak (SecretPowerController.BeginPhaseCloak; Shield Pulse and
    // Blink Dash borrow it for their brief invulnerability). Its own clock, separate from
    // the blue atom's invTimer: Cloak makes the ship invulnerable without
    // raising the shield or the boost, and neither state can
    // shorten or stretch the other. Ticks on the same running-world clock as
    // invTimer (turnTextsOff), so it never drains while the game is paused.
    public static float cloakTimer;
    public static bool Cloaked { get { return cloakTimer > 0f; } }

    // What hazards check: the blue-atom shield, Cloak, or both.
    public static bool Invulnerable { get { return atomCheck || Cloaked; } }

    // Starts (or refreshes) Cloak; never shortens one already running.
    public static void BeginCloak(float seconds)
    {
        cloakTimer = Mathf.Max(cloakTimer, seconds);
    }

    // Runs the cloak clock down; clamps at zero so it can never read as
    // still running once it has ended.
    public static void TickCloak(float dt)
    {
        if (cloakTimer > 0f) cloakTimer = Mathf.Max(0f, cloakTimer - dt);
    }


    private static float savedTimer;
    public static float invTimer;
    private float boostTimer;
    public Text hypeText;
    public Text boostText;
    public static int lifeCounter;
    // What any one hit costs, whatever hit the ship: rock, mine, laser, cannon shell, enemy, elite, boss. NEVER more than this
    // (user, 2026-12-13: "an attack takes 2 hearts... this should NEVER happen").
    public const int HeartsPerHit = 1;
    // Atoms picked up this session, by kind. The tutorial watches these to
    // know the player caught the atom it just introduced.
    public static int healAtomPickups, shieldAtomPickups, pauseAtomPickups, cooldownAtomPickups, magnetAtomPickups, shotAtomPickups;
    public static int MAXLIFE;

    public GameObject shield;
    public GameObject explosionAnimation;
    public GameObject boost;
    // Use this for initialization

    public AudioSource boostSound, astroidExpSound;

    [Header("Star dust payouts")]
    [Tooltip("Pickups are where nearly all star dust comes from -- the passive " +
             "trickle in score.cs is under 1% of income. Tune the economy here.")]
    public float smallStarValue = 0.5f;
    public float mediumStarValue = 0.75f;   // the medium star dust, between the small and the Bright Star
    public float largeStarValue = 1f;
    public float blueAtomValue = 2f;

    [Tooltip("Small star-dust payout for an enemy or asteroid destroyed.")]
    public float enemyDustValue = 0.12f;

    // The explosion sound only ever fired for asteroids destroyed while boosted,
    // so most blasts on screen were silent. Every explosion now makes a noise,
    // with a little pitch variation so repeats do not grate.
    public static void PlayExplosion()
    {
        var src = ExplosionSource();
        if (src == null) return;
        src.pitch = Random.Range(0.92f, 1.08f);
        src.PlayOneShot(src.clip, 0.9f);
    }

    static AudioSource cachedExplosionSource;

    // A scene with no explosion source (the title screen) is remembered, so
    // every PlayExplosion there is not a hierarchy walk. Reset on scene change.
    static int searchedSceneHandle = -1;
    public static int ExplosionLookups;   // test seam: hierarchy walks done

    static AudioSource ExplosionSource()
    {
        if (cachedExplosionSource != null) return cachedExplosionSource;
        int handle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (searchedSceneHandle == handle) return null;
        ExplosionLookups++;
        var go = SceneUtil.FindAny("AstroidExplotionSound");
        cachedExplosionSource = go != null ? go.GetComponent<AudioSource>() : null;
        searchedSceneHandle = cachedExplosionSource != null ? -1 : handle;
        return cachedExplosionSource;
    }

    public static void ResetExplosionSourceCache()
    {
        cachedExplosionSource = null;
        searchedSceneHandle = -1;
    }

    // Tutorial earnings are tracked separately so a practice run cannot be
    // farmed for real currency.
    void awardDust(float amount)
    {
        // Gold Magnet: dust is worth double while it pulls
        // (DUST LEVEL-UPS: the shower is thicker, so each caught piece is worth WalletShare of its usual value to the wallet)
        if (RunLevel.Active) amount *= DustDropTuning.WalletShare;
        score.AwardStarDust(amount * SecretPowerController.DustMultiplier);
    }

    // DUST LEVEL-UPS (RunLevel.Active): a caught piece of star dust is also experience toward the run's next level, at its
    // face value (1 / 3 / 5), and ticks the catch streak. The wallet got the pickup's own value just before, as ever.
    void starCaught(DustSize size, GameObject piece)
    {
        if (!RunLevel.Active) return;
        RunLevel.OnDustCaught(size);
        DustTally.OnCaught(DustTally.QuartersOf(size), transform.position);   // the "+N" over the ship
        DustStreak.OnCatch(size);
        LevelUpAchievements.OnPieceCaught(DustStreak.Streak);
        DustDrops.OnPieceCaught(piece);
    }

    // Where a caught 1 / 3 / 5's score "+N" pops: at the piece -- but not with dust level-ups on, where the caught dust's
    // running total over the ship (DustTally) is its number; a second amber "+N" over the piece would only be clutter.
    // (The points are paid either way.)
    static Vector3? DustScorePopupAt(GameObject piece)
    {
        if (RunLevel.Active) return null;
        return piece.transform.position;
    }

    // STAR DUST was caught: what a 1, a 3, a 5 or a fraction pays. False: `piece` is not star dust.
    bool TakeDust(GameObject piece)
    {
        // (DUST LEVEL-UPS: a fractional piece of star dust, 0.25 / 0.5 / 0.75: DustBitPickup)
        if (piece.TryGetComponent(out DustBitPickup bit)) bitCaught(bit);
        else if (PrefabName.Is(piece, "smStar1"))
        {
            awardDust(smallStarValue);
            starCaught(DustSize.Small, piece);
            RunScore.OnDust(DustSize.Small, DustScorePopupAt(piece));
            BoostUltimate(dust: true);
            SecretPowerController.OnDust(large: false);
            Pooled.Destroy(piece);   // (pooled pickups go back to their pool: PrefabPool)
        }
        else if (PrefabName.Is(piece, PickupArt.MediumStar))
        {
            awardDust(mediumStarValue);
            starCaught(DustSize.Medium, piece);
            RunScore.OnDust(DustSize.Medium, DustScorePopupAt(piece));
            BoostUltimate(dust: true);
            SecretPowerController.OnDust(DustSize.Medium);
            Pooled.Destroy(piece);
        }
        else if (PrefabName.Is(piece, "LargeStar1"))
        {
            awardDust(largeStarValue);
            starCaught(DustSize.Large, piece);
            RunScore.OnDust(true, DustScorePopupAt(piece));
            BoostUltimate(dust: true, bright: true);
            SecretPowerController.OnDust(large: true);
            Pooled.Destroy(piece);   // (pooled pickups go back to their pool: PrefabPool)
        }
        else return false;
        return true;
    }

    // A MANAGED piece of star dust (DustField: it has no collider) was reached: taken exactly as a pickup that touched the
    // hull, and then every piece that had joined it is paid as if it had been caught with it.
    public bool CatchDust(DustPourPiece piece)
    {
        if (piece == null || piece.spent) return false;
        piece.spent = true;
        DustField.Remove(piece);
        var go = piece.gameObject;
        // (read before it is taken: taking it releases the object)
        int burst = piece.BurstParts;
        bool itself = piece.PaysItself;
        for (int i = 0; i < extras.Length; i++) extras[i] = piece.Extra(i);
        AtlasLog.Discover(go);
        PickupBurst.Play(go);
        if (itself)
        {
            if (PickupArt.IsStarDust(go)) AchievementTracker.OnStar();
            TakeDust(go);
        }
        bool tick = !itself;   // (someone has to make the catch's sound)
        for (int i = 0; i < DustPourPiece.Sizes.Length; i++)
            for (int n = extras[i]; n > 0; n--)
            {
                int quarters = DustPourPiece.Sizes[i];
                CreditDust(quarters);
                if (!RunLevel.Active) continue;
                DustStreak.OnCatch(quarters >= 16 || quarters == 12 ? DustSize.Medium : DustSize.Small, silent: !tick);
                tick = false;
                LevelUpAchievements.OnPieceCaught(DustStreak.Streak);
            }
        DustDrops.OnBurstPartsCaught(burst);
        if (!itself) Pooled.Destroy(go);
        return true;
    }
    static readonly int[] extras = new int[8];   // (one per DustPourPiece.Sizes)

    // DUST LEVEL-UPS: a FRACTION was caught (0.25 / 0.5 / 0.75, DustBitPickup). The level gets its face value in quarters;
    // the wallet is paid through the quarter bank: every four quarters pay exactly what a caught 1 pays (the same call),
    // so fractions never drift (what is left at the run's end is paid by score.Settle).
    void bitCaught(DustBitPickup bit)
    {
        payBit(bit.quarters);
        DustStreak.OnCatch(bit.quarters >= 16 ? DustSize.Medium : DustSize.Small);
        LevelUpAchievements.OnPieceCaught(DustStreak.Streak);
        DustDrops.OnPieceCaught(bit.gameObject);
        Pooled.Destroy(bit.gameObject);
    }

    void payBit(int quarters)
    {
        RunLevel.OnQuartersCaught(quarters);
        DustTally.OnCaught(quarters, transform.position);   // the "+0.25" over the ship
        if (quarters >= 8)
        {
            // THE WHOLE 2 AND 4: paid by face value straight to the wallet (DustDropTuning.WalletOfWhole; awardDust applies the
            // wallet share, so it is handed the base), and scored / charged like the whole star it is nearest: a 2 like a 1, a 4 like a 3
            awardDust(DustDropTuning.WalletOfWhole(quarters) / DustDropTuning.WalletShare);
            AchievementTracker.OnStar();   // (a whole 2 / 4 is a star pickup for the Dust Gatherer count, like a 1 / 3 / 5)
            bool four = quarters >= 16;
            RunScore.OnDust(four ? DustSize.Medium : DustSize.Small, null);
            BoostUltimate(dust: true);
            if (four) SecretPowerController.OnDust(DustSize.Medium); else SecretPowerController.OnDust(large: false);
        }
        else for (int whole = DustDrops.BankQuarters(quarters); whole > 0; whole--) awardDust(smallStarValue);
    }

    // A poured piece the world change found not built yet (DustDrops.CreditHeld): paid as if it had been caught.
    public void CreditDust(int quarters)
    {
        if (DustDrops.IsBit(quarters)) { payBit(quarters); return; }
        DustSize size = DustDrops.SizeOf(quarters);
        awardDust(size == DustSize.Large ? largeStarValue : size == DustSize.Medium ? mediumStarValue : smallStarValue);
        AchievementTracker.OnStar();
        if (RunLevel.Active)
        {
            RunLevel.OnDustCaught(size);
            DustTally.OnCaught(DustTally.QuartersOf(size), transform.position);
        }
        RunScore.OnDust(size, null);
        BoostUltimate(dust: true, bright: size == DustSize.Large);
        SecretPowerController.OnDust(size);
    }

    // A kill's crumb of dust is a reward, not a pickup: scaled (DustRewardScale).
    void awardKillDust(float baseAmount)
    {
        score.AwardRewardDust(baseAmount);
    }

    // Every way the pilot destroys a hazard ends here -- weapons, the
    // ultimate, secret powers, ramming it shielded, blinking onto it with the
    // pause-teleport -- so each pays the same: atlas log, secret meter, run score
    // (with the kill chain and speed multiplier, plus `bonusPoints`), the
    // kill achievements and a little star dust.
    static collisionDetection killPayer;

#if UNITY_EDITOR
    public static System.Action<GameObject> AwardProbe;   // (PerfScenarioRunner: counts the kills paid)
#endif
    public static void AwardDestroyedTarget(GameObject target, int bonusPoints = 0)
    {
        if (target == null || (!target.CompareTag("Enimey") && !target.CompareTag("Astr"))) return;
        // An enemy's weapon did it (FriendlyFire hostile fire): the pilot is paid nothing.
        if (FriendlyFire.HostileKillInProgress && !FriendlyFire.HostileFireAwardsPlayerCredit) return;
#if UNITY_EDITOR
        AwardProbe?.Invoke(target);
#endif
        // Score first: nothing below (an atlas log toast, the meter) may cost points.
        RunScore.OnKill(target, bonusPoints);   // run score (ScoreRules), with the kill chain
        AdaptiveDifficulty.OnKill();
        AtlasLog.Discover(target);   // ultimate kills count as meeting it too
        // kills fill the secret power's meter (its cooldown) -- but not a drone's: only the pilot's own kills count (DroneScoring)
        if (!DroneScoring.InProgress) SecretPowerController.OnKill();
        RecordKillAchievement(target, bonusPoints);
        // Cached: a death combo or shockwave pays several kills in one frame.
        if (killPayer == null) killPayer = Object.FindFirstObjectByType<collisionDetection>();
        var player = killPayer;
        // (DUST LEVEL-UPS: no crumb paid to the balance; an enemy's dust drops where it died and has to be caught)
        if (RunLevel.Active) DustDrops.OnEnemyKilled(target);
        else if (player != null) player.awardKillDust(player.enemyDustValue);
        // ...and sometimes it sets off a DEATH COMBO (a chain victim never
        // rolls again: DeathCombo.Resolving).
        DeathCombo.OnPlayerKill(target);
        ShotAtomDrops.OnEnemyKilled(target);   // a rare shot-atom coin (1.5%, one per 20 s)
    }

    // FRIENDLY FIRE's dust: a hazard / enemy a hostile weapon destroyed pays ONLY star dust, at
    // ScoreRules.FriendlyFireDustShare of the pilot's kill (no score, chain, achievements, atlas log, combo or atoms).
    public static void AwardFriendlyFireDust(GameObject target)
    {
        if (target == null || (!target.CompareTag("Enimey") && !target.CompareTag("Astr"))) return;
        if (FriendlyFire.HostileKillInProgress && FriendlyFire.HostileFireAwardsPlayerCredit) return;   // already paid in full by AwardDestroyedTarget
        if (RunLevel.Active) { DustDrops.OnFriendlyKilled(target); return; }
        if (killPayer == null) killPayer = Object.FindFirstObjectByType<collisionDetection>();
        if (killPayer != null) killPayer.awardKillDust(killPayer.enemyDustValue * ScoreRules.FriendlyFireDustShare);
    }

    // The kill achievements: every enemy (kills_*), rail mine, rock, and a
    // blink kill (bonusPoints > 0) -- weapon, ultimate, power and teleport
    // kills all count (AchievementTracker).
    public static void RecordKillAchievement(GameObject target, int bonusPoints = 0)
    {
        AchievementTracker.OnKill(target, bonusPoints);
    }

    // What an atom just did, in one word floating up from where it was
    // caught (ScoreHud.ShowWord: pooled, on the world's clock), in the
    // atom's own colour, above its "+N". Constant strings: no allocation.
    public const string BankWord = "BANKED", HealWord = "+1 HULL", PauseWord = "+1 PAUSE", ShieldWord = "SHIELD";
    public const float PickupWordLift = .5f;
    // The blue atom's shield, on its own (MagnetCombo syncs it with a magnet).
    public const float ShieldAtomSeconds = 5.8f;

    // The magnet + shield combo just came on (`comboBefore` false) or was
    // re-chained: restart both powers to MagnetCombo.SyncSeconds together
    // and announce it big. Only called with both powers up (a magnet
    // running, the blue-atom shield up). Returns what was announced.
    public static MagnetCombo.Callout SyncMagnetShield(bool comboBefore, Vector3 at)
    {
        invTimer = MagnetCombo.SyncSeconds;
        MagnetPull.Sync(MagnetCombo.SyncSeconds, comboBefore);
        var hud = ScoreHud.Current;
        var callout = MagnetCombo.CalloutFor(comboBefore, true, hud != null, startMenu.youAreInTutorial, KillCam.Playing);
        string word = MagnetCombo.WordFor(callout, MagnetPull.Chain);
        if (word != null)
            hud.ShowFusion(AtomFusionTable.Get(FusionId.Vacuum), at + Vector3.up * .65f, MagnetPull.Chain);
        // the vacuum is fusion #1 of the ATOMIC FUSIONS: recorded in the atlas log's
        // COMBOS page (and a SINGULARITY if a heal is in play)
        AtomFusions.OnExternal(FusionId.Vacuum, MagnetPull.Chain);
        return callout;
    }

    // ... and with no callout (the tutorial, the replay) the atom's own word, as usual.
    void SyncAndAnnounce(bool comboBefore, Vector3 at, string ownWord, Color ownColour)
    {
        var callout = SyncMagnetShield(comboBefore, at);
        if (callout == MagnetCombo.Callout.None) { PickupWord(ownWord, at, ownColour); return; }
        if (hypeText != null)
            hypeText.text = string.Empty;   // the compact icon/name popup owns combo feedback
    }

    // The healing drone's banked atom does its work: one heart comes back (HealBank.Tick, ShipDamageFx). Never past full.
    public static bool BankHealed(Vector3 at)
    {
        if (lifeCounter <= 0 || buttonClicks.playerDied) return false;
        lifeCounter--;
        PickupWord(HealWord, at, PickupGlow.HealGreen);
        return true;
    }

    static void PickupWord(string word, Vector3 at, Color colour)
    {
        var hud = ScoreHud.Current;
        if (hud != null) hud.ShowWord(word, at + Vector3.up * PickupWordLift, colour, 28);
    }


    static void AtomCharged(Color colour)
    {
        if (ShipPowerController.Instance != null) ShipPowerController.Instance.AtomCharged(colour);
    }

    // Shaves time off the ultimate's countdown on pickup -- a little for
    // star dust, a lot more for an atom (blue shield and green heal atoms
    // count the same; the red pause atom cuts less -- secondsPerRedAtom).
    // No-ops outside gameS1, where there is no ShipPowerController to speed up.
    void BoostUltimate(bool dust, bool red = false, bool bright = false)
    {
        var power = ShipPowerController.Instance;
        if (power == null) return;
        power.ReduceTimer((bright ? power.secondsPerBrightStar
                        : dust ? power.secondsPerDust
                        : red ? power.secondsPerRedAtom : power.secondsPerAtom)
                        // DUST STORM (capacitor + magnet): star dust charges faster
                        * (dust || bright ? AtomFusions.DustChargeMultiplier : 1f));
    }

	void Start () {

        // This ship's own lives (ShipLives: its hull's 1 to 5 by dock row,
        // plus the hearts its colours add -- SkinHearts).
        int flown = ShipId.Of(gameObject, ShipId.Equipped());
        MAXLIFE = ShipLives.Max(flown);
        // a limit-broken ship (ShipLimitBreak) flies with its small electric pulse (never in the tutorial)
        if (!startMenu.youAreInTutorial && ShipLimitBreak.IsBroken(flown)) LimitBreakPulse.Attach(gameObject, flown);
        // Fills the needed componets for this player.
        hypeText = GameObject.Find("hypeText").GetComponent<Text>();
        boostText = GameObject.Find("boostText").GetComponent<Text>();
        boost = GameObject.FindGameObjectWithTag("boost");
        boost.gameObject.SetActive(false);
        boostSound = GameObject.Find("RocketsSound").GetComponent<AudioSource>();
        astroidExpSound = GameObject.Find("AstroidExplotionSound").GetComponent<AudioSource>();
        // The blue atom's sting, decoded before the first pickup (WorldMusic
        // does the same when it swaps in a world's own sting).
        WorldMusic.Prewarm(boostSound.clip);
        BoostJet.Prewarm();   // the jet spool-up's clip + source, ready before the first pickup
        FirstUseWarm.QueueSession(); FirstUseWarm.QueueShip(flown);   // the rest of the first-use art, one step a frame (no-ops once the menu idle did it)

        shield = ShipShield.For(gameObject).Visual;


    


        // making sure atom is not active until player picks it up
        atomCheck = false;
        cloakTimer = 0f;
        PlayerInvuln.Reset();

        // empty out any counters
        SpeedRamp.ResetBoost();
        HitSlowdown.BeginRun();
        SpeedMilestones.Reset();
        AchievementTracker.ResetRun();
        DamageLog.BeginRun();
        // the kill cam's tape rolls from the first frame (not in a practice run)
        if (!startMenu.youAreInTutorial) KillCamRecorder.BeginRun();
        lifeCounter = 0;
        HealBank.Reset();            // a banked green atom is a run's
        HealDrone.Attach(gameObject);        // the green mini-drone that sprays the damage and spends the bank
        HealBankIcon.Attach(gameObject);     // the banked atoms' icon at the tail
        // atomic fusions: no primed atoms, no fusion running (off in the tutorial)
        AtomFusions.BeginRun(gameObject);
    }
	
	// Update is called once per frame
	void Update () {
        if (TouchInput.IsPressed)
        {
            turnTextsOff();
        }
        else if (score.pauseCounter <= 0 && !buttonClicks.playerDied)
        {
            turnTextsOff();
        }
    }

    // this function stops the background music by lowering its vol and raising the boost music by increasing its vol
    
    // The REVIVE offer was answered END RUN: the hit it held lands now, exactly as it would have (the death sequence).
    // (PLATING had its roll when the hit first landed: the replay is that same hit, not a second chance to shrug it off)
    public void ReplayFatalHit(Collider2D hit)
    {
        replayingFatalHit = true;
        try { OnTriggerEnter2D(hit); }
        finally { replayingFatalHit = false; ReviveOffer.ForgetDecline(); }
    }
    static bool replayingFatalHit;

    void OnTriggerEnter2D(Collider2D hit)
    {
        // A pickup already collected this step (ShipHitbox's pickup radius got
        // there first, or a second contact before Destroy lands) is spent.
        if (!hit.enabled) return;
        if (!hit.TryGetComponent<DroneCorePickup>(out _)) AtlasLog.Discover(hit.gameObject);   // choice cores are discovered only after their claim succeeds

        #region
        //------------------------- Colliding with Enimies ---------------------------------------------
        if (hit.gameObject.CompareTag("Enimey") || hit.gameObject.CompareTag("Astr"))
        {
            // Already dead: two hazards entering the hull in one physics step
            // are both delivered (DeathCrash switches the colliders off only
            // after the batch), and the fatal branch arms no invulnerability.
            // The second would take a heart past MAXLIFE, record a second
            // KILLED BY and count a second death.
            if (buttonClicks.playerDied) return;
            // An elite still on its way in or out can be shot but is not a body to fly into (EliteShip.Reach).
            if (hit.TryGetComponent(out EliteShip passing) && !passing.ContactLive) return;
            // Post-hit invulnerability (PlayerInvuln): unless a shield or
            // Cloak is also up, the ship passes through harmlessly -- no
            // heart, no ram kill, no secret power spent.
            if (PlayerInvuln.Active && !Invulnerable) return;
            // Phase Cloak's ghosting: the hull is out of phase, so hazards
            // drift through untouched (no hit, no ram kill) -- unless the
            // blue atom's shield is up, which still smashes what it meets.
            if (SecretPowerController.Ghosted && !atomCheck) return;
            // A planetfall's descent: nothing can touch the ship (the board
            // was cleared at the commit; this is the guarantee).
            if (Planetfall.ShieldsShip || Liftoff.ShieldsShip || PortalArrival.ShieldsShip || OrbitSling.ShieldsShip || BossSlowMo.ShieldsShip) return;
            // A boss's entrance, from its first frame to the fight: the same
            // guarantee (BossEncounter.ShieldsShip; derived from the phase,
            // so it ends with the intro, a death or the scene). A shield or
            // Cloak still smashes what it meets, as in normal play (the board
            // is the player's until the boss's shockwave wipes it).
            if (BossEncounter.ShieldsShip && !Invulnerable) return;
            // The altitude change's barrel rolls (the dive, the climb, a low boss world's denied climb): the ship cannot be
            // hit while it rolls (AltitudeShipFx.RollShield; the roll's clock is the world's, so a PAUSE holds both).
            if (AltitudeShipFx.RollShield && !Invulnerable) return;
            // ... and the whole dive is safe (AltitudeChange.DiveShield: the ship is dropping through the cloud, the field is
            // held and the cannons are not live yet; it holds under PAUSE like the dive itself).
            if (AltitudeChange.DiveShield && !Invulnerable) return;
            // A full secret meter whose power answers a hit (Shield Pulse,
            // Phase Cloak, Blink Dash) spends itself now, and a Hard Shell
            // eats the hit: either way it lands as a shielded hit.
            bool safe = Invulnerable || SecretPowerController.InterceptHit(hit.gameObject);
            // (the hit that set Phase Cloak off passes through too)
            if (safe && SecretPowerController.Ghosted && !atomCheck) return;
            // The power may already have destroyed it (Shield Pulse): don't
            // blow it up, or pay for it, twice.
            if (safe && ShipAttackHits.AlreadyHit(hit.gameObject)) return;
            // PLATING (roster v3): a chance to shrug the hit off, with a breath of i-frames so it is not rolled every frame
            if (!safe && !replayingFatalHit && RosterModules.PlatingShrugs()) { PlayerInvuln.Begin(.6f); return; }

            // HAZARD CLEAR (automatic): a hit that would cost a heart, the fatal one included, spends a held charge instead, keeps the
            // heart and wipes the screen (HazardClear.AutoSave; it also starts the post-hit i-frames). Blocked in the tutorial and
            // practice, when dead and in scripted entrances: then the hit lands below. This is the only place a heart is lost.
            if (!safe && HazardClear.AutoSave(transform.position)) return;

            // creating different explotions for different enims
            // Under the boost shield (or Cloak) the player destroys the
            // mine, and the weapon explosion below covers it.
            // The last life: the ship breaks up and crashes into the rails
            // (DeathCrash), and the killer with it -- a mine tumbles into a
            // rail rather than bursting here.
            // ONE heart per hit, always: no power, loop, hazard or attack kind ever costs more (HeartsPerHit). A second contact in
            // the same physics step, or inside the 2 s i-frames that this hit starts, is turned away above (PlayerInvuln.Active).
            bool lastHeart = !safe && lifeCounter + HeartsPerHit >= MAXLIFE;
            // A banked green atom (HealBank) is the safety net: the healing drone spends it on this hit. The last heart is
            // absorbed outright; any other comes back after a short beat (ShipDamageFx restores it). Only an unshielded hit spends one.
            HealBank.Hit bankHit = safe ? HealBank.Hit.None : HealBank.OnHit(lastHeart);
            bool fatal = lastHeart && bankHit != HealBank.Hit.Absorb;
            // REVIVE: the fatal hit is HELD while the offer card asks (watch an ad in loop 1, or a Rez): nothing is lost yet. A yes
            // revives the run right here (ReviveOffer.Complete), a no replays this very hit below (ReplayFatalHit).
            if (fatal && ReviveOffer.TryBegin(this, hit)) return;
            // (its burst frame, friendly-fire blast and explosion: RamKill, below)
            if (PrefabName.Is(hit.gameObject, "mine") && !safe && !fatal)
                EnemyDeathAudio.Play(hit.gameObject);

            if (safe)
            {
                // (kill achievements: AwardDestroyedTarget, below)
                // Shows the hit on the shield; a no-op under Cloak alone,
                // where no shield is up.
                ShipShield.For(gameObject).Absorb(hit.transform.position);
                // show the texts for only half of a second.
                savedTimer = .4f;
                // A hostile projectile absorbed by the shield itself (the blue
                // atom's, not Cloak) pays ScoreRules.ShieldedShot (RunScore).
                if (atomCheck) RunScore.OnShieldedShot(hit.gameObject, hit.transform.position);
                if (atomCheck) PowerUpRefund.OnShieldAbsorb();   // a shield's first absorb is a power-up used
                // An elite rammed shielded is hit like a boss (BossRam numbers); its shot is absorbed (EliteShip).
                if (EliteShip.ShieldRam(hit.gameObject, transform.position, ShipId.Of(gameObject, ShipId.Equipped()))) return;
                // A boss's body: a hit on the boss, not a kill (BossRam).
                if (BossRam.Ram(hit.gameObject, ShipId.Of(gameObject, ShipId.Equipped()), hit.transform.position)) return;

                // The player destroyed it: the pooled cartoon target
                // explosion (metal / rock / mine), flashed in this ship's
                // weapon colour.
                TargetExplosion.Spawn(hit.gameObject, ShipId.Of(gameObject, ShipId.Equipped()));
                EnemyDeathAudio.Play(hit.gameObject);

                AwardDestroyedTarget(hit.gameObject);
                // the blue-atom shield's kill: BLOOM / SINGULARITY (AtomFusions)
                if (atomCheck) AtomFusions.OnShieldKill();
                Pooled.Destroy(hit.gameObject);   // (a pooled enemy goes back to its pool)
                
                
                
            
                // open memory and remove leftovers
            }
            else {
                // The target still breaks on an unshielded collision, even
                // though the player's own explosion is the visual focus.
                if (!PrefabName.Is(hit.gameObject, "mine")) EnemyDeathAudio.Play(hit.gameObject);
                lifeCounter += HeartsPerHit;
                if (bankHit == HealBank.Hit.Absorb) lifeCounter = MAXLIFE - 1;   // the banked atom took the last heart's hit
                AdaptiveDifficulty.OnHeartTaken();
                ScoreMultiplier.OnHeartLost();   // the max-speed streak ends with the heart
                if (lifeCounter < MAXLIFE) HitSlowdown.OnHit();   // ...and the ship slows (5 HUD a hit, floor 5)
                // what took the heart (or the last one): the run summary's HURT BY / KILLED BY and the
                // atlas log tallies. Tutorial and developer runs keep no lifetime counts (DamageLog).
                DamageLog.Record(HurtBy.Resolve(hit.gameObject), fatal, score.paysRealDust && !DeveloperUnlocks.Enabled);
                AchievementEvents.RaisePlayerHurt();   // boss_no_hit, the blink-dodge probe
                // the heart this costs darts out to shield against it
                ShipLivesIndicator.Impact(hit.transform.position);
                //change sprite



                Vector3 shipPos = this.gameObject.transform.position;
                Quaternion shipRot = this.gameObject.transform.rotation;

                if (lifeCounter >= MAXLIFE)
                {
                    buttonClicks.playerDied = true;
                    // The crash must start even if a side effect below throws,
                    // or the results panel would show over a live ship.
                    try
                    {
                        AchievementTracker.OnDeath();
                        // End of the run: flush the batched achievement counters,
                        // and bank the run's dust (the crash window is 2-5 s).
                        StarDustLedger.Stage();
                        PrefsSaver.SaveNow();
                        PlayExplosion();
                        DeathHaptics.OnFatalHit();   // the death vibration (once: playerDied)
                    }
                    finally
                    {
                        // The crash sequence takes over: the hull breaks up, its
                        // pieces (and a solid killer) slam into the rails, and
                        // only then is the ship destroyed and the Flight Complete
                        // panel shown (DeathCrash.PanelReady).
                        DeathCrash.Begin(gameObject, hit.gameObject);
                    }
                }
                else
                {
                    // the hit blast + drifting smoke: pooled (HeartLossFx), no
                    // per-hit instantiate; sized with the hull, paused with the world
                    HeartLossFx.Play(gameObject, ShipId.Of(gameObject, ShipId.Equipped()));
                    PlayExplosion();
                    HitFeedback.Play();   // screen shake + red edge flash: felt, not just seen
                    PlayerInvuln.BeginPostHit();   // a heart lost: 2 s of blinking i-frames
                }
                // An elite survives a non-fatal contact with a heart less
                // (EliteShip); on the fatal one it is the killer DeathCrash
                // tumbles into the rail, so it goes like any other. Anything
                // else rammed on a non-fatal hit dies like any kill -- its
                // own blast, a mine's burst, sometimes spinning pieces --
                // unpaid (RamKill). A rail mine's laser is not spent on the
                // hull: the beam burns on across the lane and the heart's
                // i-frames carry the ship through it (RailMineLaser).
                if (fatal) Pooled.Destroy(hit.gameObject);
                else if (RailMineLaser.IsHitbox(hit.gameObject) || AttackHazard.IsHitbox(hit.gameObject)) { }   // (a laser / a themed hazard is not spent on the hull)
                else if (GroundCannons.SpendHitbox(hit.gameObject)) { }   // (a cannon shell: its pooled hitbox is switched off, the shell bursts)
                else if (!EliteShip.Rammed(hit.gameObject, shipPos))
                {
                    RamKill.Blast(hit.gameObject, ShipId.Of(gameObject, ShipId.Equipped()));
                    Pooled.Destroy(hit.gameObject);
                }

            }
        }
        #endregion
        //-------------------- PICK UP ITEMS, Such as STARS, and ATOMS ------------------------------------------
        else if (hit.gameObject.CompareTag("pickUp"))   // CompareTag: no string per contact
        {
            // Spent as it is collected: its collider goes off, so neither
            // route can pay for it twice.
            hit.enabled = false;
            // Every pickup pops in its own pixel-art burst where it was caught.
            PickupBurst.Play(hit.gameObject);
            var refund = hit.GetComponent<RefundMark>();   // a power-up refund drop (PowerUpRefund)


            if (PickupArt.IsStarDust(hit.gameObject))
            {
                AchievementTracker.OnStar();
            }

            // calculate different scores for each items.
            if (TakeDust(hit.gameObject)) { }   // (star dust)
            else if (PrefabName.Is(hit.gameObject, HealAtom.ObjectName))
            {
                healAtomPickups++;
                RunScore.OnAtom(RunScore.Atom.Heal, hit.transform.position);
                bool healWasted = lifeCounter <= 0;   // full hearts: a second one is an OVERHEAL
                // At full hearts the healing drone banks it for later (HealBank); below full it repairs one point of
                // hull damage at once; lifeControler picks the sprite back up from lifeCounter on the next frame
                var caught = HealBank.OnCatch(lifeCounter > 0, false);
                if (caught == HealBank.Catch.Heal) lifeCounter--;
                if (hypeText != null) hypeText.text = caught == HealBank.Catch.Bank ? "BANKED" : "REPAIRED";
                BoostUltimate(dust: false);
                PickupWord(caught == HealBank.Catch.Bank ? BankWord : HealWord, hit.transform.position, PickupGlow.HealGreen);
                AtomCharged(PickupGlow.HealGreen);
                AtomFusions.OnAtom(AtomKind.Heal, hit.transform.position, AtomFusions.HealGates(healWasted));
                Pooled.Destroy(hit.gameObject);   // (pooled pickups go back to their pool: PrefabPool)
            }
            else if (PrefabName.Is(hit.gameObject, "pauseAtom"))
            {
                pauseAtomPickups++;
                RunScore.OnAtom(RunScore.Atom.Pause, hit.transform.position);
                score.incromentPause();
                if (refund != null) PowerUpRefund.OnRefundCollected(PowerUpRefund.Kind.Pause, 2);
                BoostUltimate(dust: false, red: true);
                PickupWord(PauseWord, hit.transform.position, TagPalette.BrandHi);   // the red pause atom's own colour (identity)
                // ...and a free shot of the main weapon (the charge timer
                // keeps its progress; ShipPowerController.FreeShot).
                if (ShipPowerController.Instance != null) ShipPowerController.Instance.FreeShot();
                AtomFusions.OnAtom(AtomKind.Pause, hit.transform.position);
                Pooled.Destroy(hit.gameObject);   // (pooled pickups go back to their pool: PrefabPool)
            }
            else if (PrefabName.Is(hit.gameObject, "cooldownAtom"))
            {
                cooldownAtomPickups++;
                RunScore.OnAtom(RunScore.Atom.Cooldown, hit.transform.position);
                // cuts min(12 s, what's left) off the charge; the word says
                // which: "WEAPON CHARGED" or "-12s CHARGE"
                if (ShipPowerController.Instance != null)
                {
                    string word = ShipPowerController.Instance.CollectCooldownAtom();
                    if (hypeText != null) hypeText.text = word;
                    PickupWord(word, hit.transform.position, AkiraPalette.VioletHi);
                }
                AtomFusions.OnAtom(AtomKind.Capacitor, hit.transform.position);
                Pooled.Destroy(hit.gameObject);   // (pooled pickups go back to their pool: PrefabPool)
            }
            else if (PrefabName.Is(hit.gameObject, MagnetPull.ObjectName))
            {
                magnetAtomPickups++;
                RunScore.OnAtom(RunScore.Atom.Magnet, hit.transform.position);
                // Every goodie on screen (star dust, atoms) flies into the
                // hull; while the shield is up too the plain enemies are
                // sucked in to die on it, in whichever order the two were
                // caught, and both powers restart together (MagnetCombo).
                // No shield is raised from nothing.
                bool comboBefore = MagnetPull.ComboOn;
                bool shielded = atomCheck && !buttonClicks.playerDied;
                MagnetPull.Begin(gameObject);
                BoostUltimate(dust: false);   // the usual atom cut off the weapon's charge
                if (shielded) SyncAndAnnounce(comboBefore, hit.transform.position, MagnetPull.Word, AkiraPalette.MagnetBlueHi);
                else
                {
                    if (hypeText != null) hypeText.text = MagnetPull.Word;
                    PickupWord(MagnetPull.Word, hit.transform.position, AkiraPalette.MagnetBlueHi);
                }
                AtomCharged(AkiraPalette.MagnetBlueHi);
                // (after the vacuum's own sync above, which reports itself: AtomFusions.OnExternal)
                AtomFusions.OnAtom(AtomKind.Magnet, hit.transform.position);
                Pooled.Destroy(hit.gameObject);   // (pooled pickups go back to their pool: PrefabPool)
            }
            else if (hit.gameObject.TryGetComponent(out DroneChestPickup chest))
            {
                // DUST LEVEL-UPS: an elite's chest or a boss's vault opens its pick(s) (DronePicks)
                chest.Open();
            }
            else if (hit.gameObject.TryGetComponent(out DroneCorePickup coreCoin))
            {
                if (!coreCoin.TryClaim()) return;
                AtlasLog.Discover(hit.gameObject);
                var got = DroneSquad.CollectCore(coreCoin.mode);
                if (got.maxed) awardDust(ShotAtomTuning.MaxedDust);
                else
                {
                    var battery = FloatieBattery.Current;
                    if (battery != null) { battery.Refresh(); battery.NotifyUpgrade(got.slot); }
                }
                DroneCatchFx.Core(got, hit.transform.position);   // the core flies into its drone, which flashes; the line over it
                coreCoin.Consume();
            }
            else if (hit.gameObject.TryGetComponent(out DroneRewardPickup droneReward))
            {
                int slot = DroneSquad.AddBossDrone();
                if (slot < 0) awardDust(DroneRewardPickup.MaxedDust);
                else
                {
                    var battery = FloatieBattery.Current;
                    if (battery != null) battery.JoinDrone(slot, hit.transform.position);
                }
                DroneCatchFx.Join(slot, hit.transform.position);
                droneReward.Consume();
            }
            else if (hit.gameObject.TryGetComponent(out ShotAtomPickup shotCoin))
            {
                // A shot atom (ShotAtoms): a permanent level of one gun upgrade, or dust once that atom is at the world's cap.
                shotAtomPickups++;
                var got = ShotAtoms.Collect(shotCoin.atom);
                if (got.maxed)
                {
                    awardDust(ShotAtomTuning.MaxedDust);
                    if (hypeText != null) hypeText.text = ShotAtoms.MaxedWord;
                }
                else
                {
                    string word = ShotAtoms.Callout(got.atom, got.level);
                    if (hypeText != null) hypeText.text = word;
                    var battery = FloatieBattery.Current;
                    if (battery != null)
                    {
                        battery.Refresh();
                        if (got.drone >= 0) battery.NotifyUpgrade(got.drone);
                        else for (int slot = 0; slot < DroneSquad.Slots; slot++)
                            if (DroneSquad.IsActive(slot)) battery.NotifyUpgrade(slot);
                    }
                    // LIMIT BREAK overcharge: the bonus level flies to its own drone with its own (electric) line, and the
                    // ship's pulse fires with it.
                    if (got.overcharged)
                    {
                        if (battery != null && got.bonusDrone >= 0) { battery.Refresh(); battery.NotifyUpgrade(got.bonusDrone); }
                        LimitBreakPulse.Kick(gameObject);
                    }
                }
                // the coin flies into the drone that got it, which flashes; "DRONE 2 · TWIN 3→4 (+1 BULLET)" floats over it
                DroneCatchFx.Atom(got, hit.transform.position);
                Pooled.Destroy(hit.gameObject);
            }
            else if(PrefabName.Is(hit.gameObject, "atom3a"))
            {
                shieldAtomPickups++;
                RunScore.OnAtom(RunScore.Atom.Shield, hit.transform.position);
                BoostUltimate(dust: false);
                // a shield caught during a magnet pull: both restart together
                // and the enemies are pulled in (MagnetCombo; below, once the
                // shield is up). No magnet is started from nothing.
                bool comboBefore = MagnetPull.ComboOn;
                bool magnetSynergy = MagnetPull.MagnetRunning;
                if (!magnetSynergy) PickupWord(ShieldWord, hit.transform.position, AkiraPalette.Cyan);
                AtomCharged(AkiraPalette.Cyan);
                boostSound.Play();
                BoostJet.Play();   // the jet-engine spool-up, restarted (never stacked) by a quick second atom
                ShipShield.For(gameObject).Show();
                RunScore.OnShieldRaised();   // a fresh shield: its absorb allowance starts again
                PowerUpRefund.OnShieldRaised(refund != null);
                if (!RunLevel.Active) awardDust(blueAtomValue);   // (DUST LEVEL-UPS: dust only from enemy deaths)
                boostText.text = "Boost!";
                Pooled.Destroy(hit.gameObject);   // (pooled pickups go back to their pool: PrefabPool)

                // turn off inv text after  timer runs out.
                atomCheck = true;
                boost.SetActive(true);
                // The boost (SpeedRamp: +5 a blue atom, the limit break past
                // the cap). A boss holds speed at 20: none then.
                SpeedRamp.AddBoost();
                invTimer = ShieldAtomSeconds;
                boostTimer = 1f;
                if (magnetSynergy) SyncAndAnnounce(comboBefore, hit.transform.position, ShieldWord, AkiraPalette.Cyan);
                AtomFusions.OnAtom(AtomKind.Shield, hit.transform.position);
            }
        }
        //------------------------------------------------------------------------------------------------------------------
    }

    // A premium hull's timed shield (SecretPower.AegisShield): the blue
    // atom's shield -- the same fitted shield art, the same "destroy whatever
    // touches you" rule and clock -- without the atom's boost, speed or
    // pickup score. A longer-running shield is never shortened.
    public void RaiseShield(float seconds)
    {
        if (buttonClicks.playerDied) return;
        ShipShield.For(gameObject).Show();
        RunScore.OnShieldRaised();
        PowerUpRefund.OnShieldRaised(false);
        atomCheck = true;
        invTimer = Mathf.Max(invTimer, seconds);
        AutoShields++;
    }

    // Adds `seconds` to a shield that is up right now (the blue atom's or an
    // Aegis shield): true if there was one. Nothing is raised from nothing.
    public static bool ExtendShield(float seconds)
    {
        if (!atomCheck || buttonClicks.playerDied) return false;
        invTimer += Mathf.Max(0f, seconds);
        return true;
    }

    // Timed shields raised on this run (tests, previews).
    public static int AutoShields;

    // ShipHitbox's pickup radius reached a pickup: collected exactly as if it
    // had touched the hull. False if it was already spent.
    public bool CollectPickup(Collider2D hit)
    {
        if (hit == null || !hit.enabled || !hit.gameObject.CompareTag("pickUp")) return false;
        OnTriggerEnter2D(hit);
        return true;
    }
    // simply turns of the texts
    void turnTextsOff()
    {
        invTimer -= Time.deltaTime;
        savedTimer -= Time.deltaTime;
        boostTimer -= Time.deltaTime;
        TickCloak(Time.deltaTime);
        PlayerInvuln.Tick(Time.deltaTime);
        PlayerInvuln.TickUnscaled(Time.unscaledDeltaTime);   // (the pause-jump window: real time of a running frame)

        // Flash / Speedster / Super Sonic: the cap and the limit break of a
        // real run (SpeedMilestones), once each per run.
        if (score.paysRealDust && !DeveloperUnlocks.Enabled) SpeedMilestones.Step();

        // check if atom is captrured and its time to reduce it.
        if (atomCheck && invTimer <= 0)
        {
            // turn shields off (NOVA / AFTERSHOCK ride its parting shockwave: AtomFusions)
            AtomFusions.OnShieldEnding(transform.position);
            ShipShield.For(gameObject).Hide();
            AtomFusions.OnShieldEnded();
            boost.SetActive(false);
            atomCheck = false;
            // the boost eases off; speed settles back to natural (<= the cap)
            SpeedRamp.EndBoost();
        }
        else if( savedTimer <=0)
        {
            hypeText.text = "";
        }
        if (boostTimer <= 0)
        {
            boostText.text = "";
        }
        // the fusions' windows run on this same clock (after the shield's end above)
        AtomFusions.Tick(Time.deltaTime);
    }
}
