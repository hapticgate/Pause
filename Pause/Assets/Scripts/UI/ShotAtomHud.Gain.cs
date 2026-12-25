using UnityEngine;
using UnityEngine.UI;

// THE UPGRADE LINE (RANDOM UPGRADES): what the pilot was just given, in one short line at the head of the drone strip's
// place under the score board: the item's icon, its name and level. The strip moves down a line while it shows. Gains in
// quick succession queue; past the queue they are counted ("+2 MORE"). Never takes a touch, no sound. Text is built when
// a gain lands, never per frame.
public partial class ShotAtomHud
{
    public const float GainSeconds = 2.2f, GainQueuedSeconds = .9f, GainFadeSeconds = .2f;
    public const int GainQueue = 4;

    struct Gain { public DroneType type; public PickKind kind; public string text; public Sprite icon; }
    static readonly Gain[] gains = new Gain[GainQueue];
    static int gainCount, gainsOver;

    CanvasGroup gainGroup;
    Image gainBack, gainIcon;
    Text gainText;
    float gainLeft;
    bool gainOn;
    Rect gainRect;

    public static int GainsWaiting { get { return gainCount; } }
    public bool GainShowing { get { return gainOn; } }
    public string GainLineText { get { return gainText != null ? gainText.text : ""; } }
    public Rect GainRect { get { return gainRect; } }
    public float GainAlpha { get { return gainGroup != null ? gainGroup.alpha : 0f; } }

    public static void ClearGains()
    {
        gainCount = gainsOver = 0;
        if (Instance != null) Instance.gainLeft = 0f;
    }

    public static string GainWords(PickCard card)
    {
        string name = DronePickDeck.Title(card);
        switch (card.kind)
        {
            case PickKind.Dust: return name + "  +" + Mathf.RoundToInt(card.dust);
            case PickKind.Recruit: return "NEW DRONE";
            case PickKind.Combo: return name + "  EVOLVED";
            case PickKind.Fusion: return name + "  FUSION";
            case PickKind.Mastery: return name + "  MASTERY";
            default: return name + (DroneTypes.IsEvolution(card.type) ? "  E" : "  LV ") + card.to;
        }
    }

    // A RANDOM UPGRADE landed. The same item still waiting is brought up to date instead of queued twice.
    public static void Announce(PickCard card, DronePickDeck.Result result)
    {
        var gain = new Gain { type = card.type, kind = card.kind, text = GainWords(card), icon = DronePickView.IconFor(card) };
        for (int i = 0; i < gainCount; i++)
            if (gains[i].type == card.type && card.type != DroneType.None) { gains[i] = gain; return; }
        if (gainCount < GainQueue) gains[gainCount++] = gain;
        else gainsOver++;
    }

    void StepGain(float dt)
    {
        if (canvas == null) return;
        bool hidden = startMenu.youAreInTutorial || buttonClicks.playerDied || ReviveOffer.IsOpen || DronePicks.IsOpen;
        if (!hidden) gainLeft = Mathf.Max(0f, gainLeft - Mathf.Min(dt, .1f));
        if (gainLeft <= 0f && gainCount > 0 && !hidden) NextGain();
        bool on = gainLeft > 0f && !hidden;
        if (on != gainOn) { gainOn = on; placed = false; }
        float alpha = on ? Mathf.Clamp01(gainLeft / GainFadeSeconds) : 0f;
        if (gainGroup != null && gainGroup.alpha != alpha) gainGroup.alpha = alpha;
    }

    void NextGain()
    {
        if (gainGroup == null) BuildGain();
        var gain = gains[0];
        for (int i = 1; i < gainCount; i++) gains[i - 1] = gains[i];
        gainCount--;
        string words = gain.text;
        if (gainCount == 0 && gainsOver > 0) { words += "  +" + gainsOver + " MORE"; gainsOver = 0; }
        gainText.text = words;
        gainIcon.sprite = gain.icon;
        gainIcon.enabled = gain.icon != null;
        gainLeft = gainCount > 0 ? GainQueuedSeconds : GainSeconds;
    }

    void BuildGain()
    {
        // its own canvas: the strip's group is alpha 0 whenever it is not peeking, and a root group at 0 draws nothing under it
        var holder = new GameObject("GainCanvas", typeof(Canvas), typeof(CanvasScaler));
        holder.transform.SetParent(transform, false);
        var over = holder.GetComponent<Canvas>();
        over.renderMode = RenderMode.ScreenSpaceOverlay;
        over.sortingOrder = SortOrder;
        over.pixelPerfect = true;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // (screen px, like the strip)
        scaler.scaleFactor = 1f;
        var go = new GameObject("GainLine", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        go.transform.SetParent(holder.transform, false);
        Corner((RectTransform)go.transform);
        gainBack = go.GetComponent<Image>(); gainBack.color = AkiraPalette.WithAlpha(AkiraPalette.Ink, .45f); gainBack.raycastTarget = false;
        gainGroup = go.GetComponent<CanvasGroup>();
        gainGroup.blocksRaycasts = false; gainGroup.interactable = false;
        gainGroup.alpha = 0f;
        gainIcon = MakeImage("Icon", go.transform);
        gainText = MakeText("Words", go.transform, TextAnchor.MiddleLeft);
        gainText.color = TagPalette.Reward;
        gainText.horizontalOverflow = HorizontalWrapMode.Wrap;
        gainText.verticalOverflow = VerticalWrapMode.Truncate;
        gainText.resizeTextForBestFit = true;
        placed = false;
    }

    // The line takes the strip's first row; the strip starts a row lower while it shows.
    void PlaceGain(ref Geometry g)
    {
        if (!gainOn || gainGroup == null) return;
        gainRect = LineRect(g, 0);
        g.top -= g.rowPitch;
        var rt = (RectTransform)gainGroup.transform;
        rt.anchoredPosition = gainRect.position;
        rt.sizeDelta = gainRect.size;
        Set(gainIcon.rectTransform, gainRect, PictureRect(g, gainRect));
        float left = g.line + CellGapUnits * g.unit;
        Set(gainText.rectTransform, gainRect, new Rect(gainRect.xMin + left, gainRect.yMin, gainRect.width - left, gainRect.height));
        int size = Mathf.Max(6, Mathf.RoundToInt((FontUnits + 3f) * g.unit));
        gainText.resizeTextMaxSize = size;
        gainText.resizeTextMinSize = Mathf.Max(6, size / 2);
    }
}
