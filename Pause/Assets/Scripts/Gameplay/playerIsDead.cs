using UnityEngine;
using UnityEngine.UI;

// Settles a finished run (star dust) and hands the numbers -- with the run
// score (RunScore, banked by score.cs) -- to the Flight Complete panel. The
// panel itself -- frame, cards, buttons and the intro animation -- lives in
// DeathPanelView. No speed is recorded or shown: speed is capped
// (SpeedRamp.Cap), so it is not a result of a run.
public class playerIsDead : MonoBehaviour
{
    public Text deathHighScoreText;
    // The scene's two speed Texts, kept wired under their serialized names: the first is the panel's score figure, the
    // second has no job.
    [UnityEngine.Serialization.FormerlySerializedAs("deathHighestSpeedText")]
    public Text deathScoreText;
    [UnityEngine.Serialization.FormerlySerializedAs("deathSpeedReachedThisRoundText")]
    public Text deathSpareText;
    bool waitingForDeath = true;

    void Start()
    {
        PrepareResultsCanvas(SceneUtil.FindAny("PopUpCanvas"), deathHighScoreText);
        deathHighScoreText.gameObject.SetActive(false);
        deathScoreText.gameObject.SetActive(false);
        deathSpareText.gameObject.SetActive(false);
    }

    void Update()
    {
        // The panel waits for the crash sequence (and its domino) to play
        // out (DeathCrash); the run is banked then too (score.cs).
        if (buttonClicks.playerDied && waitingForDeath && DeathCrash.PanelReady) { waitingForDeath = false; BeginResults(); }   // flag first: a throw must not re-run it every frame
    }

    // The death screen's save of the run's dust. It writes the ledger's balance (StarDustLedger.Stage), not
    // score.totalCurrency: a grant that landed mid-run (a Play purchase or reward delivered on a focus return) went into
    // the ledger's baseline only, and writing score's mirror here would flush the lower figure. A practice run has no
    // paying ledger and writes nothing (score.totalCurrency is 0 there).
    public static void SaveDustForResults()
    {
        StarDustLedger.Stage();
        PlayerPrefs.Save();
    }

    void BeginResults()
    {
        PrepareResultsCanvas(SceneUtil.FindAny("PopUpCanvas"), deathHighScoreText);
        // Bank the run and its star-dust score bonus first, so the totals
        // below (and the dust written) include it.
        float scoreBonus = score.SettleCurrentRun();
        if (score.paysRealDust) RandomUpgrades.OnRunEnd();
        SaveDustForResults();
        AdManager.OnRunEnd(true);       // ads: loads are allowed again; the rewarded flag resets for this death
        AdManager.OnDeathPanel();

        var bests = NewBestCheck.Evaluate(NewRecordTracker.DefaultLive());
        var results = new DeathPanelView.Results
        {
            score = RunScore.Total,
            bestScore = RunScore.SavesBest ? System.Math.Max(RunScore.BestAtStart, RunScore.Total) : RunScore.BestAtStart,
            newBest = bests.score,
            newDust = bests.dust,
            newWorlds = bests.worlds,
            ranked = RunScore.SavesBest,
            practice = !RunScore.Scoring,
            parts = RunScore.Parts,
            dustAtStart = score.runStartCurrency,
            dustWon = Mathf.Max(0f, score.totalCurrency - score.runStartCurrency),
            dustBonus = scoreBonus,
            killedBy = DamageLog.NameOf(DamageLog.RunKiller),
            hurtBy = DamageLog.RunHurtLine(DeathPanelView.HurtLineChars),
        };
        // SO CLOSE: the run's nearest miss, read now (the aborted boss and the squad are still as the death left them)
        results.soClose = SoClose.ForThisRun(results.practice, results.ranked, results.newBest, results.score, RunScore.BestAtStart,
                                             score.paysRealDust ? score.totalCurrency : 0f);

        // A new best on a ranked run: its kill cam is kept for the codex
        // (KillCamArchive; only the latest such death, each replaces the last).
        SaveKillCam(RunScore.IsNewBest, results.ranked, results.score);

        // Ads: the end-of-run ad comes BEFORE the results, so Replay is never reachable while it plays. Every Nth eligible run
        // end auto-plays a full interstitial and the results build when it ends; the other run ends get a small banner under
        // the results instead (AdManager.TryRunEndAd decides; nothing at all while ads are off).
        System.Action showResults = () =>
        {
            var canvas = SceneUtil.FindAny("PopUpCanvas");
            if (canvas == null) return;

            // After a second death in a row, maybe show the flown ship's next
            // upgrade first (UpgradeOfferRules): BUY when affordable, else the
            // SHORT card (price, balance, shortfall, "buy it in the Space Dock";
            // nothing sold in a run). Either answer goes on to the results.
            // On the FIRST death of a streak, a run that earned more than 50
            // dust may get the same card framed as an extra heart instead
            // (UpgradeOfferRules.ShouldOfferFirstDeathHeart). One card at most.
            UpgradeOfferRules.Candidate offer;
            bool offerAffordable;
            if (score.paysRealDust)
            {
                UpgradeOfferStore.RunDied();
                bool heart = UpgradeOfferStore.TryGetFirstDeathHeart(score.paysRealDust, results.dustWon, out offer);
                offerAffordable = heart;
                if (heart || UpgradeOfferStore.TryGetOffer(out offer, out offerAffordable))
                {
                    float balance = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
                    var chosen = offer;
                    System.Action<bool> onDone = bought =>
                    {
                        // The panel's TOTAL line is built from this: keep it the real balance.
                        if (bought) results.dustAtStart -= chosen.price;
                        DeathPanelView.Build(canvas.transform, deathScoreText, deathSpareText,
                                             deathHighScoreText, FindButton("Replay"), FindButton("MainMenu"), results);
                        RevealResults(canvas);
                    };
                    if (heart) UpgradeOfferCard.ShowHeart(canvas.transform, deathHighScoreText.font, chosen, balance, onDone);
                    else UpgradeOfferCard.Show(canvas.transform, deathHighScoreText.font, chosen, balance, onDone);
                    RevealResults(canvas);
                    return;
                }
                // Same moment and backoff, but the flown ship has nothing left
                // to upgrade: offer the next roster ship instead (ShipOfferRules).
                ShipOfferRules.Offer shipOffer;
                if (ShipOfferStore.TryGetOffer(out shipOffer))
                {
                    float balance = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
                    ShipOfferCard.Show(canvas.transform, deathHighScoreText.font, shipOffer, balance, bought =>
                    {
                        if (bought) results.dustAtStart -= shipOffer.price;
                        DeathPanelView.Build(canvas.transform, deathScoreText, deathSpareText,
                                             deathHighScoreText, FindButton("Replay"), FindButton("MainMenu"), results);
                        RevealResults(canvas);
                    });
                    RevealResults(canvas);
                    return;
                }
            }
            DeathPanelView.Build(canvas.transform, deathScoreText, deathSpareText,
                                 deathHighScoreText, FindButton("Replay"), FindButton("MainMenu"), results);
            RevealResults(canvas);
        };
        if (AdManager.TryRunEndAd(showResults)) return;
        showResults();
    }

    // Retire the authored empty frame BEFORE waiting for an ad. Keep its Texts and Buttons
    // alive: the results builder reparents those serialized objects after the wait.
    public static void PrepareResultsCanvas(GameObject canvas, Text legacyText)
    {
        if (canvas == null) return;
        if (legacyText != null)
        {
            Transform dialog = legacyText.transform;
            while (dialog.parent != null && dialog.parent != canvas.transform) dialog = dialog.parent;
            if (dialog.parent == canvas.transform) dialog.gameObject.SetActive(false);
        }
        canvas.SetActive(false);
    }

    public static bool PresentationReady(Transform canvas)
    {
        if (canvas == null) return false;
        var root = canvas.Find("FlightComplete");
        var results = root != null ? root.GetComponent<DeathPanelView>() : null;
        if (root != null && root.gameObject.activeSelf && results != null && results.PresentationReady) return true;
        root = canvas.Find(UpgradeOfferCard.RootName);
        var upgrade = root != null ? root.GetComponent<UpgradeOfferCard>() : null;
        if (root != null && root.gameObject.activeSelf && upgrade != null && upgrade.Ready) return true;
        root = canvas.Find(ShipOfferCard.RootName);
        var ship = root != null ? root.GetComponent<ShipOfferCard>() : null;
        return root != null && root.gameObject.activeSelf && ship != null && ship.BuyButton != null && ship.DeclineButton != null;
    }

    public static void RevealResults(GameObject canvas)
    {
        if (canvas != null && PresentationReady(canvas.transform))
        {
            canvas.SetActive(true);
            UpgradeChoicePopup.TryQueue();
        }
    }

    static void SaveKillCam(bool newBest, bool ranked, long runScore)
    {
        if (!KillCamArchive.ShouldSave(newBest, ranked)) return;
        var recorder = KillCamRecorder.Instance;
        var clip = recorder != null ? recorder.Clip(KillCamClip.LiveWindow) : null;
        if (clip == null) return;
        KillCamArchive.Save(clip, KillCamArchive.RecordForThisRun(System.Math.Max(0L, runScore)));
    }

    static Button FindButton(string name)
    {
        var go = SceneUtil.FindAny(name);
        return go != null ? go.GetComponent<Button>() : null;
    }
}
