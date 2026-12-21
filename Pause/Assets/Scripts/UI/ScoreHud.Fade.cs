using UnityEngine;

// SEE-THROUGH WHILE FLYING: the score board goes really transparent while the player's finger is on the screen so they
// can see incoming enemies, and returns to full opacity when paused.
//
// One CanvasGroup on the board's panel (the read-out's rows, plate and STATUS row; never the popups, which live on the
// canvas) takes its alpha down to FlyingAlpha while the world runs (WorldManager.Flying: finger down, or no PAUSES
// left) over FadeOutSeconds, and back to full when the world stops over FadeInSeconds, on UNSCALED time. It never
// touches blocksRaycasts or interactable.
//
// While faded, a heart lost or gained, or the ULT READY lamp lighting, brings the board back to full for
// NoticeSeconds, then it fades again.
//
// Never faded: the tutorial run (startMenu.youAreInTutorial), a dead pilot and the death crash, and anything that is
// not the run (the board only exists in gameS1).
//
// THE DRONE STRIP (ShotAtomHud, its own canvas under the board) follows the board's alpha exactly: it reads BoardAlpha, the
// number this class just wrote to the CanvasGroup, so both are faded, noticed, blocked and paused by the same code, constants
// and timing; it adds only its own short full-opacity flash for a drone catch / level-up (ShotAtomHud), never touching the board.
public partial class ScoreHud
{
    public const float FlyingAlpha = .25f;
    public const float FadeOutSeconds = .2f, FadeInSeconds = .12f;
    public const float NoticeSeconds = .8f;

    CanvasGroup boardGroup;
    static ScoreHud drivingBoard;   // the board whose group the strip follows (the last to attach or tick)
    float noticeAt = -99f;
    int noticeHeartsFor = int.MinValue;
    bool noticeLitFor;

    public CanvasGroup BoardGroup { get { return boardGroup; } }

    // The alpha the board is drawn at right now, read live from its CanvasGroup (1 when there is no live board: the strip never hides on its own).
    public static float BoardAlpha { get { return drivingBoard != null && drivingBoard.boardGroup != null ? drivingBoard.boardGroup.alpha : 1f; } }

    // Is the world running with the pilot flying? (Tests replace it; the game reads WorldManager.Flying.)
    public static System.Func<bool> FlyingSource = () => WorldManager.Flying;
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
        drivingBoard = this;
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
        drivingBoard = this;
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
