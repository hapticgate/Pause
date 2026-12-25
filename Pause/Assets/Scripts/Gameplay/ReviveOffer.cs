using UnityEngine;

// The REVIVE offer's run-time half (rules: ReviveRules; the card: ReviveOfferCard). collisionDetection asks TryBegin on the FATAL hit
// (the one that would take the last heart), after Hazard Clear and a banked heal atom have had their say and before the death
// sequence starts:
//
//   TryBegin   true = the hit is held: the world is frozen (HoldsWorld, read by moveBackGround exactly like a drone pick), the card is
//              up and the heart is NOT lost yet. False = nothing on offer, the hit lands as ever.
//   REVIVE     (Ad earned, or a Rez spent) Complete: full hearts, everything on screen that can hurt cleared, 2 s of invulnerability.
//              The world then waits for the pilot's finger (WaitingForPress); the press that flies on spends no pause (FreePress),
//              as after a drone pick.
//   END RUN    (the card's NO THANKS, or Back) Decline: the held hit is replayed at once and kills as it always did (ReplayFatalHit).
//              The next TryBegin of that very hit answers false, so the death is never asked twice.
//
// State is static and in memory only; ReviveRun.BeginRun (score.Awake) clears it.
public static class ReviveOffer
{
    public struct Options
    {
        public bool ad, rez, buyable, perk;
        public int held;
        public bool Any { get { return ad || rez || perk; } }
    }

    public static bool IsOpen { get; private set; }
    // Revives completed this session (tests).
    public static int Completed { get; private set; }
    public static int Declined { get; private set; }
    public static ReviveKind LastKind { get; private set; }

    // Tests: stands in for collisionDetection.ReplayFatalHit (a bare component has no run behind it).
    public static System.Action<collisionDetection, Collider2D> ReplayOverride;

    static collisionDetection ship;
    static Collider2D heldHit;
    static bool declinedOnce;
    static bool awaitingPress, pressHeld, fingerWasDown;
    static ReviveOfferCard card;
    static ReviveRunner runner;

    // ---- what the run asks (beside DronePicks', at the same places) ----

    // The world is held frozen: the card is on screen.
    public static bool HoldsWorld { get { return IsOpen; } }
    // The revive is done and the world waits for the pilot's press; nothing restarts under a finger.
    public static bool WaitingForPress { get { return awaitingPress && !IsOpen && !pressHeld; } }
    // A press right now never spends a pause: any press while the card is up, and the one that flies on after the revive.
    public static bool FreePress { get { return IsOpen || awaitingPress || pressHeld; } }
    // The press belongs to the card: the ship stays where it is, no power is aimed.
    public static bool PressOnOffer { get { return IsOpen; } }

    // What is on offer for the live run (never mutates).
    public static Options CurrentOptions()
    {
        var o = new Options();
        o.held = RezStore.Held;
        o.buyable = RezPurchase.Available && !RezPurchase.Buying;
        // a Remove Ads owner gets the free revive in the ad's place and is never asked to watch one
        o.perk = ReviveRules.PerkOffered(AdFree.IsActive, ReviveRun.PerkRevives, ReviveRun.AdRevives);
        o.ad = !AdFree.IsActive && ReviveRules.AdOffered(RunLoop.Index, ReviveRun.AdRevives + ReviveRun.PerkRevives, AdManager.ShopAdEnabled);
        o.rez = ReviveRules.RezOffered(o.held, RezPurchase.Available);
        return o;
    }

    public static bool Eligible()
    {
        return ReviveRules.RunEligible(score.paysRealDust, startMenu.youAreInTutorial, RunScore.Scoring,
                                       buttonClicks.playerDied || DeathCrash.Running);
    }

    // The fatal hit asks. See the header.
    public static bool TryBegin(collisionDetection who, Collider2D hit)
    {
        if (IsOpen) return true;   // a second contact in the same physics step while the card is up: held with the first
        if (declinedOnce) { declinedOnce = false; return false; }
        if (who == null || !Eligible()) return false;
        var options = CurrentOptions();
        if (!ReviveRules.ShouldOffer(true, options.ad || options.perk, options.rez)) return false;
        // NOTHING ON THE CARD COULD BE USED: no free revive, no Rez held or for sale, and an ad that is neither loaded nor able to
        // load (no network, or the ad SDK never started). The hit lands as ever instead of a card that only says END RUN. An ad
        // that could still load gets the card and a short wait (AdWaitSeconds, TickWait).
        bool adNow = options.ad && AdManager.RewardedReady;
        if (!options.perk && !options.rez && !adNow && !(options.ad && AdManager.RewardedCouldLoad)) return false;
        var canvas = SceneUtil.FindAny("PopUpCanvas");
        var dead = Object.FindFirstObjectByType<playerIsDead>();
        if (canvas == null || dead == null || dead.deathHighScoreText == null) return false;

        ship = who;
        heldHit = hit;
        IsOpen = true;
        awaitingPress = pressHeld = fingerWasDown = false;
        try
        {
            EnsureRunner();
            canvas.SetActive(true);
            card = ReviveOfferCard.Show(canvas.transform, dead.deathHighScoreText.font, options, OnAnswer);
        }
        catch (System.Exception e)
        {
            // A card that cannot be built must never leave the world held with nothing to answer it: the hit lands as it always did.
            Debug.LogException(e);
            IsOpen = false; ship = null; heldHit = null; card = null;
            canvas.SetActive(false);
            return false;
        }
        AdManager.ReviveCardUp(options.ad);
        adWait = !options.perk && !options.rez && !adNow;
        openedAt = Clock();
        Debug.Log("[Revive] offered: ad=" + options.ad + " perk=" + options.perk + " rez=" + options.rez + " held=" + options.held);
        return true;
    }

    // The card is up with ONLY an ad that has not loaded yet: it is given AdWaitSeconds to load (the card lets it), then the run
    // ends as if END RUN had been tapped. Once the ad has been ready (or is showing) the card is the pilot's to answer.
    public const float AdWaitSeconds = 6f;
    public static System.Func<float> Clock = DefaultClock;
    public static float DefaultClock() { return Time.unscaledTime; }
    static bool adWait;
    static float openedAt;

    public static void TickWait()
    {
        if (!IsOpen || !adWait) return;
        if (AdManager.RewardedReady || AdManager.ShowInProgress) { adWait = false; return; }
        if (Clock() - openedAt < AdWaitSeconds) return;
        adWait = false;
        var up = card;
        if (up != null) { up.Dismiss(); Discard(up.gameObject); }
        OnAnswer(ReviveKind.None);
    }

    static void EnsureRunner()
    {
        if (runner != null) return;
        var go = new GameObject("~ReviveRunner") { hideFlags = HideFlags.HideInHierarchy };
        runner = go.AddComponent<ReviveRunner>();
    }

    // The card answered: a kind = revive with it, None = END RUN.
    static void OnAnswer(ReviveKind kind)
    {
        if (!IsOpen) return;
        var canvas = SceneUtil.FindAny("PopUpCanvas");
        if (canvas != null) canvas.SetActive(false);   // (the run's own canvas is kept off until the results)
        card = null;
        IsOpen = false;
        AdManager.ReviveCardUp(false);
        if (kind == ReviveKind.None) { Decline(); return; }
        Complete(kind);
    }

    static void Complete(ReviveKind kind)
    {
        LastKind = kind;
        Completed++;
        ReviveRun.Record(kind);
        var who = ship;
        Vector3 at = who != null ? who.transform.position : Vector3.zero;
        // What the fatal hit would have been: the hit still counts as a heart lost (the multiplier streak, the hurt tally), the ship
        // gets all its hearts back.
        if (heldHit != null)
        {
            DamageLog.Record(HurtBy.Resolve(heldHit.gameObject), false, score.paysRealDust && !DeveloperUnlocks.Enabled);
            AdaptiveDifficulty.OnHeartTaken();
            AchievementEvents.RaisePlayerHurt();   // boss_no_hit and the dodge probe: the hit landed
        }
        ScoreMultiplier.OnHeartLost();
        collisionDetection.lifeCounter = 0;
        PlayerInvuln.BeginPostHit();
        HazardClear.ReviveWipe(at);
        awaitingPress = true;
        pressHeld = false;
        heldHit = null;
        Debug.Log("[Revive] revived with " + kind + " (ad " + ReviveRun.AdRevives + ", rez " + ReviveRun.RezRevives + ", perk " + ReviveRun.PerkRevives + ")");
    }

    static void Decline()
    {
        Declined++;
        declinedOnce = true;
        var who = ship;
        var hit = heldHit;
        heldHit = null;
        if (who != null && hit != null)
        {
            if (ReplayOverride != null) { ReplayOverride(who, hit); ForgetDecline(); }
            else who.ReplayFatalHit(hit);
        }
        else declinedOnce = false;   // nothing to replay: the next fatal hit asks again
    }

    // collisionDetection.ReplayFatalHit, after the replay: a replay that returned before it reached the offer must not leave the answer armed.
    public static void ForgetDecline() { declinedOnce = false; }

    // One frame of the finger (ReviveRunner; tests call it too): the press that ends the wait is the resume, free of a pause.
    public static void TickFinger(bool pressed)
    {
        bool began = pressed && !fingerWasDown, ended = !pressed && fingerWasDown;
        fingerWasDown = pressed;
        if (!IsOpen && began && awaitingPress) { pressHeld = true; awaitingPress = false; }
        if (ended && pressHeld) pressHeld = false;
    }

    // A new run (score.Awake) or a test: forget everything.
    public static void Reset()
    {
        IsOpen = false;
        awaitingPress = pressHeld = fingerWasDown = false;
        declinedOnce = false;
        adWait = false;
        ship = null;
        heldHit = null;
        AdManager.ReviveCardUp(false);
        if (card != null) { card.Dismiss(); Discard(card.gameObject); card = null; }
        if (runner != null) { Discard(runner.gameObject); runner = null; }
    }

    static void Discard(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Object.Destroy(go);
        else Object.DestroyImmediate(go);
    }

    public static void ResetCountersForTests() { Completed = Declined = 0; LastKind = ReviveKind.None; ReplayOverride = null; }
    // A test's way to see whether the next fatal hit would be answered (the decline is armed).
    public static bool DeclineArmed { get { return declinedOnce; } }
}

// Feeds the finger to ReviveOffer once a frame while a run is on.
public sealed class ReviveRunner : MonoBehaviour
{
    void Update() { ReviveOffer.TickFinger(TouchInput.IsPressed); ReviveOffer.TickWait(); }
}
