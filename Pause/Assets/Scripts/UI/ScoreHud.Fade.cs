using UnityEngine;
using UnityEngine.UI;

// OUT OF THE WAY WHILE FLYING: while the player's finger is on the screen the score board goes away so they can see
// incoming enemies, leaving one slim line at the top of the board's place: hearts, pauses and ULT (only when ready), with the level bar
// under it (LevelBarHud).
//
// One CanvasGroup on the board's panel (the read-out's rows, plate and STATUS row; never the popups, which live on the
// canvas) takes its alpha down to 0 while the pilot's FINGER IS DOWN (FingerDown) over FadeOutSeconds, and back to
// full over FadeInSeconds once it lifts, on UNSCALED time. It never touches blocksRaycasts or interactable.
//
// THE LINE is the STATUS strip itself (nothing is drawn twice): its own CanvasGroup ignores the board's, so hearts,
// pauses and ULT stay at full, and as the board fades (LineAmount 0 -> 1) the strip slides up to the panel's top left
// (ScoreHud.Status PlaceStrip). The drone count and an unlit ULT fade with the board; the heart and pause icons get
// an ink edge. A heart or pause change, or ULT lighting, punches that icon alone; the board stays away.
//
// It follows the finger, NOT WorldManager.Flying: with no PAUSES left the world keeps running after a lift (Flying stays
// true), and the board must still come back (user: "when the player is out of pauses and lifts the finger, the score
// board opaqueness should still come back").
//
// Never faded: the tutorial run (startMenu.youAreInTutorial), a dead pilot and the death crash, and anything that is
// not the run (the board only exists in gameS1). Under the REVIVE card the board shows as when paused, or not at all
// where the card reaches it.
//
// The drone strip (ShotAtomHud) hides with the same finger and shows briefly on a gain (its own header).
public partial class ScoreHud
{
    public const float FlyingAlpha = 0f;
    public const float FadeOutSeconds = .2f, FadeInSeconds = .12f;
    public const float LineInset = 6f;   // the slim line's clear space from the panel's top and left (units)
    public const float IconEdge = 1.5f;  // the heart / pause icons' ink edge in the line (units)

    CanvasGroup boardGroup;
    float line;   // 0: the strip on its row; 1: the slim line

    public CanvasGroup BoardGroup { get { return boardGroup; } }

    // RANDOM MODE: one small word under the paused board (it fades with the board while flying).
    public const string ModeTagName = "ModeTag";
    public const float ModeTagHeight = 20f;
    public const int ModeTagFontSize = 15;
    Text modeTag;
    public Text ModeTag { get { return modeTag; } }

    void TickModeTag()
    {
        bool on = RandomMode.InRun && boardPanel != null;
        if (modeTag != null) { if (modeTag.gameObject.activeSelf != on) modeTag.gameObject.SetActive(on); return; }
        if (!on) return;
        var frame = boardPanel.Find(HudStyler.SkinFrameName) as RectTransform;
        var go = new GameObject(ModeTagName, typeof(RectTransform), typeof(Text), typeof(Outline), typeof(LayoutElement));
        var rt = (RectTransform)go.transform;
        rt.SetParent(frame != null ? frame : boardPanel, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(LineInset, -2f);
        rt.sizeDelta = new Vector2(120f, ModeTagHeight);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        modeTag = go.GetComponent<Text>();
        Style(modeTag, font, ModeTagFontSize, AkiraPalette.Amber, TextAnchor.MiddleLeft);
        var edge = go.GetComponent<Outline>();
        edge.effectColor = AkiraPalette.Ink;
        edge.effectDistance = new Vector2(1.5f, -1.5f);
        modeTag.text = RandomMode.RandomWord;
    }
    public float LineAmount { get { return line; } }

    // Is the pilot's finger on the screen (flying)? True even with no pauses left. (Tests replace it; the game reads FingerDown.)
    // (A finger on a pick card, a hint chip or the revive card, with the world held, is not flying.)
    public static bool FingerDown { get { return TouchInput.IsPressed && !DronePicks.HoldsWorld && !FirstTimeHints.HoldsWorld && !ReviveOffer.HoldsWorld; } }
    public static System.Func<bool> FlyingSource = () => FingerDown;
    // The places the board always stays fully shown (tests replace it).
    public static System.Func<bool> FadeBlocked = () => startMenu.youAreInTutorial || buttonClicks.playerDied || DeathCrash.Running;

    // The alpha the board heads for (pure): gone while flying, full when paused or blocked.
    public static float BoardTarget(bool flying, bool blocked)
    {
        return flying && !blocked ? FlyingAlpha : 1f;
    }

    // While a chest or vault breaks open the board stays as it was: the world is held, but nothing of the pause screen
    // shows until the box is done (DroneChestOpening.Showing).
    public static float TargetFor(float alpha, bool flying, bool blocked, bool boxOpening)
    {
        return boxOpening && !blocked ? alpha : BoardTarget(flying, blocked);
    }

    // One step toward `target` (pure): down over FadeOutSeconds, up over FadeInSeconds, linear on unscaled dt.
    public static float StepBoardAlpha(float alpha, float target, float dt)
    {
        if (dt <= 0f) return alpha;
        float rate = (1f - FlyingAlpha) / (target < alpha ? FadeOutSeconds : FadeInSeconds);
        return Mathf.MoveTowards(alpha, target, rate * dt);
    }

    // The board's CanvasGroup, on the panel that holds the rows (idempotent; raycasts and interactable untouched).
    void AttachBoardGroup(RectTransform panel)
    {
        if (panel == null) return;
        boardGroup = panel.GetComponent<CanvasGroup>();
        if (boardGroup == null) boardGroup = panel.gameObject.AddComponent<CanvasGroup>();   // (no ??: a missing component is a fake null)
        boardGroup.alpha = 1f;
        line = 0f;
        ShowLineParts();
    }

    // Every frame, after TickStatus. `dt` unscaled.
    public void TickBoardFade(float now, float dt)
    {
        if (boardGroup == null) return;
        TickModeTag();
        float alpha, to;
        if (ReviveOffer.IsOpen)
        {
            // the REVIVE card: no line; the board only where the card leaves it alone
            alpha = ReviveCardCoversBoard() ? 0f : 1f;
            to = 0f;
        }
        else
        {
            bool blocked = FadeBlocked != null && FadeBlocked();
            float target = TargetFor(boardGroup.alpha, FlyingSource != null && FlyingSource(), blocked, DroneChestOpening.Showing);
            // a block shows the board at once (a PAUSE fades it back in over FadeInSeconds)
            alpha = blocked ? 1f : StepBoardAlpha(boardGroup.alpha, target, dt);
            to = (1f - alpha) / (1f - FlyingAlpha);
        }
        if (boardGroup.alpha != alpha) boardGroup.alpha = alpha;
        if (to == line) return;
        line = to;
        ShowLineParts();
        PlaceStrip();
        LayOutStrip();
        FitStrip();
    }

    bool ReviveCardCoversBoard()
    {
        var card = ReviveOfferCard.Current;
        if (card == null || card.Panel == null || !card.isActiveAndEnabled || boardPanel == null) return false;
        var frame = boardPanel.Find(HudStyler.SkinFrameName) as RectTransform;
        var board = frame != null ? frame : boardPanel;
        return ShotAtomHud.DrawnRect(board, canvas).Overlaps(ShotAtomHud.DrawnRect(card.Panel, card.Panel.GetComponentInParent<Canvas>()));
    }
}
