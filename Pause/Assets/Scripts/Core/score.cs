using UnityEngine;
using System.Collections;
using UnityEngine.UI;


public class score : MonoBehaviour {

    // The flight trickle of star dust is paid per unit of distance flown
    // (ScoreRules.DustPerDistance), so flying fast is worth more than
    // crawling and a boost pays for the ground it covers.

    public static float totalCurrency;
    // What a practice run (one that pays no real dust) picked up: counted, never saved. The suites read it.
    public static float tutorialCurrency;
    // Snapshot used by the death card to show what this run earned before it
    // was added to the player's lifetime total.
    public static float runStartCurrency;
    // The in-run HUD has no star dust read-out: a run's dust is shown when it
    // ends (DeathPanelView). It is still earned and
    // banked here exactly as before (StarDustLedger).
    public Text speedValue;

    private float currencyHolder;
    public static int pauseCounter;
    public Text pauseCounterText;
    private bool pauseCounterBool;
    int shownPauseCounter = int.MinValue;
    int shownSpeed = int.MinValue;
    // The launch touch starts a run. It is not a pause-resume action and must
    // never consume one of the player's earned teleports.
    private bool hasStartedRun;
    // True once the run's first touch has landed (PauseSlam: no slam before it).
    public static bool RunHasStarted;
    private const int PAUSECOUNTER = 5;
    // A real run's allotment, for screens that explain it.
    public const int RealRunPauses = PAUSECOUNTER;

    // Whether this run's dust is real (credited to the saved total). Decided
    // once when the run's scene loads so nothing mid-run can flip it.
    public static bool paysRealDust;
    // This run's StarDustLedger token, and whether death already committed it.
    private int ledgerRun;
    private bool committedOnDeath;
    // This run's RunScore token (the points score; see RunScore).
    private int scoreRun;


    // at awake, load up all the correct numbers for scores.
    void Awake()
    {
        // A run still open (Replay: this Awake beat the old scene's
        // OnDestroy) gets its score bonus before the ledger banks it.
        Settle(RunScore.RunId, StarDustLedger.RunId);
        tutorialCurrency = 0;
        paysRealDust = PaysRealDust(gameObject.scene.name,
            PlayerPrefs.GetString("HasDoneTut") == "true", startMenu.youAreInTutorial);
        PowerUpRefund.BeginRun(paysRealDust);   // off in the tutorial and practice runs
        ledgerRun = StarDustLedger.BeginRun(paysRealDust);
        Boosters.ResetRun();
        Boosters.BeginRush(paysRealDust);   // an Atom Rush charge is spent here, for this run only
        Boosters.BeginHaul(paysRealDust);   // so are CHEST HAUL
        Boosters.BeginFinds(paysRealDust);  // and RARE FINDS
        HazardClear.BeginRun();
        ReviveRun.BeginRun();   // no revives yet; the offer card and its freeze are cleared with the run
        PerfectPause.BeginRun();
        Exhale.BeginRun();
        FirstFlightRamp.BeginRun(paysRealDust);   // the first real run after the cold open starts gently (FirstFlightRamp)
        HeartTierRun.BeginRun();   // this run's enemy-heart tiers follow the pilot's power (HeartTiers)
        ShotAtoms.BeginRun();   // the shot atoms are per run: a new run starts with none
        if (paysRealDust) UpgradeOfferStore.RunStarted();
        // Practice runs score nothing; developer runs score but never save a
        // best (or reach a leaderboard).
        scoreRun = RunScore.BeginRun(paysRealDust, !DeveloperUnlocks.Enabled);
        // adaptive spawn density: real runs only (not the tutorial, not the premium Paragon ship)
        AdaptiveDifficulty.BeginRun(paysRealDust, PremiumShips.IsPremium(ShipId.Equipped()));
        committedOnDeath = false;
        if (paysRealDust) currencyHolder = StarDustLedger.Balance;
    }
	// Use this for initialization
	void Start () {

        pauseCounterBool = false;
        hasStartedRun = false;
        RunHasStarted = false;
        if (paysRealDust) AdManager.OnRunStart();   // ads: no load requests mid-run; run length for AdPolicy


        // (a run that pays no real dust -- a practice run -- gets the same pauses and starts from 0 dust)
        pauseCounter = PAUSECOUNTER;
        pauseCounterText.text = "PAUSES  " + pauseCounter.ToString();
        speedValue.text = "Current Speed : 0";
        totalCurrency = paysRealDust ? currencyHolder : 0f;
        runStartCurrency = totalCurrency;
    }
	
	// Update is called once per frame
	void Update () {
        // Bank the run once it has ended: the moment the death crash is
        // over (DeathCrash.PanelReady), so its DEATH COMBO is in the score,
        // the best and the dust bonus. playerIsDead also writes the total;
        // the ledger writes the same absolute value, so the order of the two
        // does not matter and nothing is counted twice.
        if (buttonClicks.playerDied && !committedOnDeath && DeathCrash.PanelReady)
        {
            committedOnDeath = true;
            Settle(scoreRun, ledgerRun);
            StarDustLedger.Commit(ledgerRun);
        }

        // The boss intro (its entrance) is scripted: a press during it, or the
        // first one after it, never spends a pause (BossEncounter).
        if (BossEncounter.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // A planetfall's descent is scripted the same way (Planetfall.FreePress).
        if (Planetfall.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and a lift-off's rise (Liftoff.FreePress).
        if (Liftoff.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and so is a run's entry (WorldEntry: the portal arrival).
        if (PortalArrival.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and an orbit slingshot (OrbitSling: the swing is the cinematic's).
        if (OrbitSling.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and a first-time hint's self-pause, or a tap on its chip (FirstTimeHints).
        if (FirstTimeHints.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and a boss's slow motion (BossSlowMo): a lift and a press inside it are not the pilot's pause.
        if (BossSlowMo.Running && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and a drone pick (DronePicks): any press while it is up, and the one that flies on after it.
        if (DronePicks.FreePress && TouchInput.IsPressed) pauseCounterBool = true;
        // ... and the revive offer (ReviveOffer): a press while its card is up, and the one that flies on after the revive.
        if (ReviveOffer.FreePress && TouchInput.IsPressed) pauseCounterBool = true;

        if (TouchInput.IsPressed && !buttonClicks.playerDied)
        {
            // Holding the first touch must behave exactly like a normal held
            // run without subtracting a pause. Once it is released, the next
            // press is a genuine resume/teleport and spends as usual.
            if (!hasStartedRun)
            {
                hasStartedRun = true;
                RunHasStarted = true;
                pauseCounterBool = true;
            }
            else if (ShouldSpendPause(hasStartedRun, pauseCounterBool))
                pauseCounterFunction();
            PerfectPause.NotePress();
            StepRunning();
        }
        else if (pauseCounter <= 0 && !buttonClicks.playerDied)
        {
            StepRunning();
        }
        else
            pauseCounterBool = false;
	}
    // A running frame: the flight dust, the speed read-out and the score. The
    // run has not begun while its entry plays (WorldEntry): nothing is earned.
    void StepRunning()
    {
        showSpeed();
        if (WorldEntry.Active) return;
        // A boss's entrance is scripted: its slow motion earns nothing.
        if (BossEncounter.ScriptedEntrance) return;
        if (paysRealDust) PlayTime.Add(Time.deltaTime);   // the first 15 ad-free minutes: unfrozen real play only
        payDust();
        RunScore.Tick(Time.deltaTime, moveBackGround.speed);
        AdaptiveDifficulty.Tick(Time.deltaTime, RunScore.Chain, collisionDetection.lifeCounter, collisionDetection.MAXLIFE);
    }

    // Leaving the run by any route (Menu, Replay, Back, scene change) banks
    // what it earned. Replay/Menu zero totalCurrency first, which is why the
    // ledger, not that field, is what gets saved.
    void OnApplicationPause(bool paused)
    {
        if (paused) PlayTime.Flush();
    }

    void OnDestroy()
    {
        PlayTime.Flush();
        Settle(scoreRun, ledgerRun);
        StarDustLedger.EndRun(ledgerRun);
        Boosters.Flush();
    }

    // Ends the score run and pays its star-dust score bonus into the same
    // run's ledger, before the ledger banks it. Idempotent: the score run
    // banks once (RunScore.EndRun) and the bonus is paid once per ledger run
    // (StarDustLedger.PayScoreBonus); a stale token does nothing. Only a run
    // that may set a best (not the tutorial, not developer mode) earns it.
    public static float Settle(int scoreToken, int ledgerToken)
    {
        if (scoreToken <= 0 || scoreToken != RunScore.RunId) return 0f;
        RunScore.EndRun(scoreToken);
        // (DUST LEVEL-UPS: the fractions still in the quarter bank are paid now, as their share of a 1)
        if (RunLevel.Active) { float owed = DustDrops.TakeBankedWallet(); if (owed > 0f) AwardStarDust(owed); }
        float amount = RunScore.PaysScoreBonus ? ScoreRules.ScoreDustBonus(RunScore.Total) : 0f;
        float paid = StarDustLedger.PayScoreBonus(ledgerToken, amount);
        if (paid > 0f && paysRealDust) totalCurrency += paid;
        return paid;
    }

    // The live run (the death panel, in the run's own scene).
    public static float SettleCurrentRun()
    {
        Settle(RunScore.RunId, StarDustLedger.RunId);
        return StarDustLedger.Bonus;
    }

    void payDust()
    {
        if (paysRealDust)
        {
            StarDustLedger.Earn(calcScore(ref totalCurrency));
            // The dust booster's clock: unfrozen, real-run frames only (StepRunning is the only caller).
            Boosters.Tick(Time.deltaTime);
        }
        else calcScore(ref tutorialCurrency);
    }

    // calculates the dust earned this frame and updates the pause read-out;
    // returns the dust just earned
    float calcScore(ref float tc)
    {
        // (nothing while a portal is kept waiting past its grace: PortalPressure)
        float earned = PortalPressure.EarningsClosed ? 0f : ScoreRules.FlightDust(moveBackGround.speed, Time.deltaTime);
        // (DUST LEVEL-UPS: star dust comes only from enemy deaths, DustDrops: no flight trickle)
        if (RunLevel.Active) earned = 0f;
        earned = Boosters.ApplyToAward(earned);   // the dust booster (1x when none / in a practice run)
        tc += earned;
        // Rebuilt only when the count changes (a string per frame otherwise).
        if (pauseCounter != shownPauseCounter)
        {
            shownPauseCounter = pauseCounter;
            pauseCounterText.text = "PAUSES  " + pauseCounter.ToString();
        }
        return earned;
    }
    
    // calculates speed and updates canvis.
    void showSpeed()
    {
        int shown = (int)Mathf.Round(moveBackGround.speed * 100);
        if (shown == shownSpeed) return;   // same text: no new string this frame
        shownSpeed = shown;
        speedValue.text = "Current Speed : " + shown.ToString();

    }
    void pauseCounterFunction()
    {
        // PERFECT PAUSE: the lift came in the last instant before a hit. Nothing is spent (a pause lent for a lift with none
        // left is taken back); the freeze happened, so the x2 window and the per-world pause achievements see it; no refund.
        if (PerfectPause.TakeForResume(out bool lent))
        {
            if (lent && pauseCounter > 0) pauseCounter--;
            pauseCounterBool = true;
            RunScore.OnPauseUsed();
            AchievementTracker.OnPauseSpent();
            return;
        }
        // STASIS (pause + shield): a few freezes are free while shielded (AtomFusions)
        if (AtomFusions.ConsumeFreePause())
        {
            // Free means the counter is not spent; the freeze still happened, so
            // the per-world pause achievements see it (refund and the out-of-pauses
            // flash are about spent pauses and stay out).
            pauseCounterBool = true;
            RunScore.OnPauseUsed();
            AchievementTracker.OnPauseSpent();
            return;
        }
        int before = pauseCounter;
        if (before > 0) RunScore.OnPauseUsed();
        pauseCounter = pauseCounter - 1;
        OutOfPausesFlash.OnPauseSpent(before, pauseCounter);
        pauseCounterBool = true;
        AchievementTracker.OnPauseSpent();
        PowerUpRefund.OnPauseSpent();
    }

    // The one rule for practice runs: a run before the cold open was passed (ColdOpen: every way into a run plays
    // it first, so this is only a safety net), or one flagged as practice, pays nothing and never touches the saved
    // total. (`sceneName` is unused; kept for the callers.)
    public static bool PaysRealDust(string sceneName, bool hasDoneTut, bool inTutorial)
    {
        return hasDoneTut && !IsTutorialRun(sceneName, inTutorial);
    }

    // A flagged practice run -- unlike PaysRealDust this does not care whether the cold open was ever passed,
    // so a pilot whose flag went missing still ranks.
    public static bool IsTutorialRun(string sceneName, bool inTutorial)
    {
        return inTutorial;
    }

    public static bool ShouldSpendPause(bool runHasStarted, bool alreadySpentThisPress)
    {
        return runHasStarted && !alreadySpentThisPress;
    }

    // Counts every pickup that pays star dust (stars, the blue atom, a
    // destroyed enemy). The tutorial watches it to know a star was caught.
    public static int dustPickups;

    // A dust reward that is not the collectible itself (a kill's crumb, an
    // elite going down): paid at ScoreRules.DustRewardScale of its base value.
    // Returns what was actually paid. Star and blue-atom pickups use
    // AwardStarDust directly and stay at full value.
    // `share`: FRIENDLY FIRE pays only ScoreRules.FriendlyFireDustShare of the reward (1 = the pilot's kill, in full).
    public static float AwardRewardDust(float baseAmount, float share = 1f)
    {
        float paid = ScoreRules.RewardDust(baseAmount * share);
        AwardStarDust(paid);
        return paid;
    }

    public static void AwardStarDust(float amount)
    {
        dustPickups++;
        // A portal kept waiting past its grace: nothing earns (PortalPressure).
        if (PortalPressure.EarningsClosed) return;
        if (paysRealDust)
        {
            amount = Boosters.ApplyToAward(amount);   // the dust booster doubles pickups and rewards, never claims or purchases
            totalCurrency += amount;
            StarDustLedger.Earn(amount);
        }
        else tutorialCurrency += amount;
    }
    // DUST LEVEL-UPS (a pick's reroll): the star dust THIS RUN has collected so far, and paying out of it. Only the run's
    // own take-home moves (StarDustLedger.SpendEarned): the saved wallet, purchases and claims are never touched, and it
    // never goes below zero (a cost the run cannot cover is refused).
    public static float RunDust { get { return paysRealDust ? StarDustLedger.Earned : tutorialCurrency; } }
    public static bool SpendRunDust(float amount)
    {
        if (amount <= 0f) return true;
        if (RunDust + 1e-4f < amount) return false;
        if (paysRealDust)
        {
            float took = StarDustLedger.SpendEarned(amount);
            totalCurrency -= took;
        }
        else tutorialCurrency = Mathf.Max(0f, tutorialCurrency - amount);
        return true;
    }

    // DUST LEVEL-UPS (a pick's reroll): one of the run's pauses, spent the way a resume spends one -- the same counter the
    // HUD shows, the out-of-pauses flash, the pause achievements and the power-up refund meter -- but it is not a blink, so
    // it opens no kill-points window (RunScore.OnPauseUsed) and takes no STASIS free pause. False with none left. The last
    // pause may be spent, as on a resume: the run then flies on without pausing.
    public static bool SpendPauseForPick()
    {
        if (pauseCounter - PerfectPause.Lent <= 0) return false;   // (a lent pause pays for nothing)
        int before = pauseCounter;
        pauseCounter = pauseCounter - 1;
        OutOfPausesFlash.OnPauseSpent(before, pauseCounter);
        AchievementTracker.OnPauseSpent();
        PowerUpRefund.OnPauseSpent();
        return true;
    }

    public static void incromentPause()
    {
        pauseCounter += 2;
        AchievementTracker.OnPauseCount(pauseCounter);
    }

}
