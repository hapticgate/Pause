using UnityEngine;

// SEE-THROUGH WHILE FLYING: the score board goes really transparent while the player's finger is on the screen so they
// can see incoming enemies, and returns to full opacity when paused.
//
// One CanvasGroup on the board's panel (the read-out's rows, plate and STATUS row; never the popups, which live on the
// canvas) takes its alpha down to FlyingAlpha while the pilot's FINGER IS DOWN (FingerDown) over FadeOutSeconds, and
// back to full the moment the finger lifts over FadeInSeconds, on UNSCALED time. It never touches blocksRaycasts or
// interactable.
//
// It follows the finger, NOT WorldManager.Flying: with no PAUSES left the world keeps running after a lift (Flying stays
// true), so keying the fade on it left the board see-through for good once the pauses ran out (user: "when the player is
// out of pauses and lifts the finger, the score board opaqueness should still come back").
//
// While faded, a heart lost or gained, or the ULT READY lamp lighting, brings the board back to full for
// NoticeSeconds, then it fades again.
//
// Never faded: the tutorial run (startMenu.youAreInTutorial), a dead pilot and the death crash, and anything that is
// not the run (the board only exists in gameS1).
//
// The drone strip (ShotAtomHud) does NOT fade with the board: it stays at full opacity while flying.
public partial class ScoreHud
{
    public const float FlyingAlpha = .25f;
    public const float FadeOutSeconds = .2f, FadeInSeconds = .12f;
    public const float NoticeSeconds = .8f;

    CanvasGroup boardGroup;
    float noticeAt = -99f;
    int noticeHeartsFor = int.MinValue;
    bool noticeLitFor;

    public CanvasGroup BoardGroup { get { return boardGroup; } }

    // Is the pilot's finger on the screen (flying)? True even with no pauses left. (Tests replace it; the game reads FingerDown.)
    // (A finger on a pick card or a hint chip, with the world held, is not flying.)
    public static bool FingerDown { get { return TouchInput.IsPressed && !DronePicks.HoldsWorld && !FirstTimeHints.HoldsWorld; } }
    public static System.Func<bool> FlyingSource = () => FingerDown;
    // The places the board always stays fully opaque (tests replace it).
    public static System.Func<bool> FadeBlocked = () => startMenu.youAreInTutorial || buttonClicks.playerDied || DeathCrash.Running;

    // The alpha the board heads for (pure): faded while flying, full when paused, blocked, or noticing something.
    public static float BoardTarget(bool flying, bool blocked, bool noticing)
    {
        return flying && !blocked && !noticing ? FlyingAlpha : 1f;
    }

    // One step toward `target` (pure): down over FadeOutSeconds, up over FadeInSeconds, linear on unscaled dt.
    public static float StepBoardAlpha(float alpha, float target, float dt)
    {
        if (dt <= 0f) return alpha;
        float span = 1f - FlyingAlpha;
        float rate = span / (target < alpha ? FadeOutSeconds : FadeInSeconds);
        return Mathf.MoveTowards(alpha, target, rate * dt);
    }

    // The board's CanvasGroup, on the panel that holds the rows (idempotent; raycasts and interactable untouched).
    void AttachBoardGroup(RectTransform panel)
    {
        if (panel == null) return;
        boardGroup = panel.GetComponent<CanvasGroup>();
        if (boardGroup == null) boardGroup = panel.gameObject.AddComponent<CanvasGroup>();   // (no ??: a missing component is a fake null)
        boardGroup.alpha = 1f;
        noticeAt = -99f;
        noticeHeartsFor = int.MinValue;
        noticeLitFor = false;
    }

    // Every frame, after TickStatus (it reads the hearts and the lamp the row just drew). `dt` unscaled.
    public void TickBoardFade(float now, float dt) { TickBoardFade(now, dt, ShipLives.Left, ultimateWasLit); }

    // ... with the hearts left and the lamp's state given (tests drive the lamp without a ShipPowerController).
    public void TickBoardFade(float now, float dt, int hearts, bool lit)
    {
        if (boardGroup == null) return;
        if (noticeHeartsFor != int.MinValue && hearts != noticeHeartsFor) noticeAt = now;   // a heart lost or gained
        if (lit && !noticeLitFor) noticeAt = now;                                          // ULT READY lit
        noticeHeartsFor = hearts;
        noticeLitFor = lit;
        bool noticing = now - noticeAt < NoticeSeconds;
        bool blocked = FadeBlocked != null && FadeBlocked();
        float target = BoardTarget(FlyingSource != null && FlyingSource(), blocked, noticing);
        // a notice or a block shows the board at once (a PAUSE fades it back in over FadeInSeconds)
        boardGroup.alpha = noticing || blocked ? 1f : StepBoardAlpha(boardGroup.alpha, target, dt);
    }
}
