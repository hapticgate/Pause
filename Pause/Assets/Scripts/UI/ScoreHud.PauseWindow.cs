using UnityEngine;
using UnityEngine.UI;

// THE PAUSE'S x2 WINDOW, SHOWN. For RunScore.PauseBonusSeconds (5 s of flight) after a paid pause every enemy and elite kill
// scores double (RunScore.PauseKillMultiplier). It was never drawn. Now, in the slim flying line, a small plate sits right
// after the pause count:
//
//   [heart] 3   [pause] 4  [KILLS x2]   ULT
//                           ========--        a thin bar along the plate's bottom edge, draining in quarter-second steps
//
// It is a child of the pause count, so it follows it (and its punch) and the strip keeps its seven parts; the ULT lamp
// moves right by the plate's width while it shows (LayOutStrip). Only in the line: with the board up (paused) the window
// is not running, and the board's own rows are left alone. Nothing here is a raycast target. The bar is redrawn only
// when its step changes (20 times in the 5 s), the plate's alpha only when the line moves: no per-frame canvas rebuild.
public partial class ScoreHud
{
    public const string PauseWindowName = "PauseWindow", PauseWindowBarName = "PauseWindowBar", PauseWindowTextName = "PauseWindowText";
    public const string PauseWindowWord = "KILLS x2";
    public const float WindowPlateHeight = 18f, WindowBarHeight = 3f, WindowPad = 5f, WindowGap = 6f;
    public const float WindowStepSeconds = .25f;
    public const int WindowFontSize = 13;
    const string WindowMeterSprite = "Hud/hud_meter";

    static readonly Color WindowBack = AkiraPalette.WithAlpha(AkiraPalette.Indigo1, .9f);
    static readonly Color WindowInk = AkiraPalette.Bone;

    Image windowPlate, windowBar;
    Text windowText;
    bool windowShown;
    float windowFill = -1f, windowAlpha = -1f, windowWidth;

    // Tests: the seconds of the window left (null: RunScore.PauseBonusLeft).
    public static System.Func<float> WindowLeftSource;

    public Image PauseWindowPlate { get { return windowPlate; } }
    public Image PauseWindowBar { get { return windowBar; } }
    public Text PauseWindowText { get { return windowText; } }
    public bool PauseWindowShown { get { return windowShown; } }
    public float PauseWindowWidth { get { return windowWidth; } }

    // The bar's fill for `left` seconds of the window (pure): whole quarter-second steps, full at 5 s, empty at 0.
    public static float WindowFillFor(float left)
    {
        if (left <= 0f) return 0f;
        float stepped = Mathf.Ceil(left / WindowStepSeconds - 1e-4f) * WindowStepSeconds;
        return Mathf.Clamp01(stepped / RunScore.PauseBonusSeconds);
    }

    // The plate is drawn (pure): the window runs and the slim line is up (flying).
    public static bool WindowShownFor(float left, float lineAmount) { return left > 0f && lineAmount > 0f; }

    // How far the ULT lamp moves right in the line while the plate shows.
    float WindowReserve { get { return windowShown ? WindowGap + windowWidth : 0f; } }

    void BuildPauseWindow()
    {
        if (pausesText == null) return;
        var found = pausesText.transform.Find(PauseWindowName);
        if (found != null)
        {
            windowPlate = found.GetComponent<Image>();
            windowBar = found.Find(PauseWindowBarName).GetComponent<Image>();
            windowText = found.Find(PauseWindowTextName).GetComponent<Text>();
        }
        else
        {
            var go = new GameObject(PauseWindowName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(pausesText.transform, false);
            windowPlate = go.GetComponent<Image>();
            windowPlate.raycastTarget = false;
            windowPlate.color = WindowBack;
            var rt = windowPlate.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, .5f);   // right after the pause count
            rt.pivot = new Vector2(0f, .5f);

            var t = new GameObject(PauseWindowTextName, typeof(RectTransform), typeof(Text));
            t.transform.SetParent(go.transform, false);
            windowText = t.GetComponent<Text>();
            Style(windowText, font, WindowFontSize, WindowInk, TextAnchor.MiddleCenter);
            var trt = windowText.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(0f, WindowBarHeight * .5f); trt.offsetMax = Vector2.zero;
            windowText.text = PauseWindowWord;

            var b = new GameObject(PauseWindowBarName, typeof(RectTransform), typeof(Image));
            b.transform.SetParent(go.transform, false);
            windowBar = b.GetComponent<Image>();
            windowBar.raycastTarget = false;
            windowBar.sprite = Resources.Load<Sprite>(WindowMeterSprite);
            windowBar.type = Image.Type.Filled;
            windowBar.fillMethod = Image.FillMethod.Horizontal;
            windowBar.color = WindowInk;
            var brt = windowBar.rectTransform;
            brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(.5f, 0f);
            brt.offsetMin = Vector2.zero; brt.offsetMax = new Vector2(0f, WindowBarHeight);
        }
        windowWidth = Mathf.Ceil(windowText.preferredWidth) + 2f * WindowPad;
        windowPlate.rectTransform.sizeDelta = new Vector2(windowWidth, WindowPlateHeight);
        windowPlate.rectTransform.anchoredPosition = new Vector2(WindowGap - 2f, 0f);   // (the count's box is 2 wider than its figure)
        windowShown = false;
        windowFill = windowAlpha = -1f;
        ApplyWindow(false, 0f, 0f);
    }

    // Every frame, after TickBoardFade (the line's amount is this frame's). Unscaled HUD time; the window itself runs on the
    // flight clock (RunScore.Tick), so it stands still through a freeze.
    public void TickPauseWindow()
    {
        if (windowPlate == null) return;
        float left = WindowLeftSource != null ? WindowLeftSource() : RunScore.PauseBonusLeft;
        bool show = WindowShownFor(left, line);
        if (show != windowShown)
        {
            windowShown = show;
            LayOutStrip();   // (the ULT lamp makes room, or closes up again)
        }
        ApplyWindow(show, WindowFillFor(left), show ? line : 0f);
    }

    void ApplyWindow(bool show, float fill, float alpha)
    {
        if (windowPlate.enabled != show) { windowPlate.enabled = show; windowBar.enabled = show; windowText.enabled = show; }
        if (!show) return;
        if (fill != windowFill) { windowFill = fill; windowBar.fillAmount = fill; }
        if (alpha != windowAlpha)
        {
            windowAlpha = alpha;
            windowPlate.canvasRenderer.SetAlpha(alpha);
            windowBar.canvasRenderer.SetAlpha(alpha);
            windowText.canvasRenderer.SetAlpha(alpha);
        }
    }
}
