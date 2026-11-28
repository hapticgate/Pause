using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// "NEW CODEX ENTRY" toast, the first time something is discovered, then gone.
//
// IN A RUN (gameS1) it is a low, see-through strip at the BOTTOM of the screen, just above the safe area's bottom
// (the home indicator / gesture bar) and any banner ad, centred and narrower than the safe area on any phone: the top
// of the screen is the HUD and the threats coming in, and a card dropping in there was too much. The finger usually sits
// at the bottom, so the strip is short, wide and translucent: it reads past a thumb and the play area shows through it.
// Outside a run (the dock's ALL SKINS: +2 HEARTS, a menu-side achievement) it keeps the top slot under the HUD band.
//
// IT NEVER TOUCHES INPUT: its canvas has no GraphicRaycaster, no Graphic in it is a raycast target, its CanvasGroup
// blocks no raycasts and is not interactable, nothing in it is a Selectable, and it never moves the camera, the time
// scale or the EventSystem's selection. Steering reads TouchInput (raw touches) and PauseQuickActions' own rect, never
// the EventSystem, so a finger on the strip steers exactly as anywhere else (CodexToastStripTest).
//
// Runs on unscaled time (the world freezes at timeScale 0 between touches) and allocates nothing per frame; it switches
// itself off when idle. Queues a few names if several arrive at once.
public class CodexToast : MonoBehaviour
{
    public const float Width = 480f, Height = 56f;
    public const float TopMargin = 236f;   // outside a run: clears the HUD stat panel (top-left)
    public const float InDuration = .2f, HoldDuration = 2f, OutDuration = .3f;   // 2.5 s (was 2.8)

    // The run's bottom strip, in canvas units.
    public const string RunScene = "gameS1";
    public const float BottomMargin = 12f;    // over the safe area's bottom (home indicator / gesture bar)
    public const float MinFromEdge = 28f;     // from the screen's bottom edge even with no inset (Android's rounded corners)
    public const float SideMargin = 16f;      // from the safe area's sides on a narrow phone
    public const float Rise = 14f;            // it rises this far into place as it fades in
    public const float PeakAlpha = .9f;       // the whole strip, at rest: the play area shows through
    public const float PlateAlpha = .6f;      // its plate on top of that
    const int QueueSize = 4;
    // The smallest type on the toast, in canvas units: the canvas's own text floor (CodexUi.TextUnits).
    public static readonly int MinType = Mathf.CeilToInt(CodexUi.TextUnits);

    static CodexToast instance;

    RectTransform box;
    CanvasGroup group;
    Image icon;
    Text heading, nameText;
    Canvas canvas;

    // A queued toast: a codex entry, or an announcement (Announce).
    struct Item
    {
        public string heading, name;
        public Sprite sprite;
        public CodexEntry entry;
    }
    public const string EntryHeading = "NEW CODEX ENTRY";
    readonly Item[] queue = new Item[QueueSize];
    int queueHead, queueCount;
    float shownAt = -1f;

    public static CodexToast Current { get { return instance; } }
    public bool Showing { get { return shownAt >= 0f; } }
    public string ShowingName { get { return nameText != null ? nameText.text : null; } }
    public string ShowingHeading { get { return heading != null ? heading.text : null; } }
    // Where the toast showing now sits: the run's bottom strip, or the top slot (any other scene).
    public bool AtBottom { get { return atBottom; } }
    public RectTransform Box { get { return box; } }
    bool atBottom;

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        Codex.Discovered -= OnDiscovered;
        Codex.Discovered += OnDiscovered;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Builds the (hidden) toast as a run loads, so a first discovery -- often
    // a first pickup -- doesn't build a canvas mid-flight.
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "gameS1" && instance == null) instance = Build();
    }

    static void OnDiscovered(CodexEntry entry)
    {
        // Only during a real run; the tutorial never discovers anything.
        if (entry == null || !Application.isPlaying || SceneManager.GetActiveScene().name != "gameS1") return;
        if (instance == null) instance = Build();
        instance.Enqueue(entry);
    }

    public static CodexToast Build()
    {
        var canvas = CodexUi.NewOverlayCanvas("~CodexToast", 640, false, 0f, CodexUi.TextUnits);
        var toast = canvas.gameObject.AddComponent<CodexToast>();
        toast.canvas = canvas;
        toast.BuildUi(CodexUi.FindFont());
        toast.gameObject.SetActive(false);
        return toast;
    }

    void BuildUi(Font font)
    {
        var go = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        box = (RectTransform)go.transform;
        box.anchorMin = box.anchorMax = new Vector2(.5f, 1f);
        box.pivot = new Vector2(.5f, 1f);
        box.sizeDelta = new Vector2(Width, Height);
        group = go.GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        // The cel plate, thin (its 48 px corners drawn at a third less) and see-through.
        var bg = CodexUi.NewImage("Background", box, CodexUi.CodexSprite("cx_toast"), new Color(1f, 1f, 1f, PlateAlpha), true);
        bg.pixelsPerUnitMultiplier = 1.5f;
        CodexUi.Stretch(bg.rectTransform);

        // Laid out from the box's edges, so a narrower strip (a narrow phone) keeps every piece inside it.
        const float pad = 12f, iconSize = 32f, gap = 10f, padRight = 16f;
        icon = CodexUi.NewImage("Icon", box, null, Color.white);
        icon.preserveAspect = true;
        var irt = icon.rectTransform;
        irt.anchorMin = irt.anchorMax = new Vector2(0f, .5f);
        irt.pivot = new Vector2(0f, .5f);
        irt.anchoredPosition = new Vector2(pad, 0f);
        irt.sizeDelta = new Vector2(iconSize, iconSize);

        float left = pad + iconSize + gap;
        // Both lines stay at or over the canvas's TextUnits (UiScaleFloor holds those units at >= 7 dp on any phone): a
        // best fit that shrank under it came to 6.7 dp at 480x854. The heading is one fixed-size line; the name may shrink
        // to the floor and no further.
        heading = CodexUi.NewText("Heading", box, font, EntryHeading, MinType, CodexUi.Accent, TextAnchor.MiddleLeft);
        heading.resizeTextForBestFit = false;
        CodexUi.AddOutline(heading.gameObject, CodexUi.Ink, 1f);
        Span(heading.rectTransform, 1f, left, padRight, -25f, -4f);
        nameText = CodexUi.NewText("Name", box, font, "", 20, CodexUi.Title, TextAnchor.MiddleLeft, true);
        nameText.verticalOverflow = VerticalWrapMode.Truncate;
        nameText.resizeTextForBestFit = true;
        nameText.resizeTextMinSize = MinType;
        nameText.resizeTextMaxSize = 20;
        CodexUi.AddOutline(nameText.gameObject, CodexUi.Ink, 1.5f);
        Span(nameText.rectTransform, 0f, left, padRight, 3f, 31f);
    }

    // A row across the box from `left` to `right` of its sides, `y0`..`y1` from its bottom (anchorY 0) or top (1).
    static void Span(RectTransform rt, float anchorY, float left, float right, float y0, float y1)
    {
        rt.anchorMin = new Vector2(0f, anchorY);
        rt.anchorMax = new Vector2(1f, anchorY);
        rt.pivot = new Vector2(.5f, .5f);
        rt.offsetMin = new Vector2(left, y0);
        rt.offsetMax = new Vector2(-right, y1);
    }

    // A one-off announcement in the toast's style, in any scene (the dock's
    // ALL SKINS: +2 HEARTS): `heading` over `name`, with `icon`.
    public static void Announce(string heading, string name, Sprite icon)
    {
        if (instance == null) instance = Build();
        instance.Push(new Item { heading = heading, name = name, sprite = icon });
    }

    public void Enqueue(CodexEntry entry)
    {
        if (entry == null) return;
        // The heading stays short: with "+N STAR DUST" on it the best-fit text shrank under the 7 dp floor on small phones.
        Push(new Item { heading = EntryHeading, entry = entry });
    }

    void Push(Item item)
    {
        if (queueCount >= QueueSize) return;   // a flood of firsts: the rest are in the codex anyway
        queue[(queueHead + queueCount) % QueueSize] = item;
        queueCount++;
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (shownAt < 0f) Next();
    }

    void Next()
    {
        if (queueCount == 0)
        {
            shownAt = -1f;
            gameObject.SetActive(false);
            return;
        }
        var item = queue[queueHead];
        queue[queueHead] = default(Item);
        queueHead = (queueHead + 1) % QueueSize;
        queueCount--;

        heading.text = item.heading;
        nameText.text = item.entry != null ? item.entry.name : item.name;
        if (warning == null) warning = FindFirstObjectByType<BossWarningHud>();
        // Decided once per toast (Scene.name allocates): the run's bottom strip, else the top slot.
        atBottom = InRun();
        icon.sprite = item.entry != null ? item.entry.Sprite : item.sprite;
        icon.enabled = icon.sprite != null;
        shownAt = Time.unscaledTime;
        ApplyAt(0f);
    }

    void Update()
    {
        if (shownAt < 0f) return;
        float t = Time.unscaledTime - shownAt;
        if (t >= InDuration + HoldDuration + OutDuration) { Next(); return; }
        ApplyAt(t);
    }

    public void ApplyAt(float t)
    {
        float a;
        if (t < InDuration) a = CodexUi.EaseOutCubic(t / InDuration);
        else if (t < InDuration + HoldDuration) a = 1f;
        else a = 1f - Mathf.Clamp01((t - InDuration - HoldDuration) / OutDuration);
        float ease = CodexUi.EaseOutCubic(Mathf.Clamp01(t / InDuration));
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);

        if (atBottom)
        {
            group.alpha = a * PeakAlpha;
            // Rises into place from just below, over the safe area's bottom.
            Rect r = StripUnits(ScreenInfo.Size, ScreenInfo.SafeArea, sf, AdManager.BannerReserveUnits(sf));
            SetAnchor(0f);
            box.sizeDelta = r.size;
            box.anchoredPosition = new Vector2(r.center.x, r.yMin - (1f - ease) * Rise);
            return;
        }

        group.alpha = a;
        // Drop in from just above, under the top of the safe area.
        float safeTop = SafeTopInset();
        float slide = (1f - ease) * 24f;
        bool warn = warning != null;
        var portal = PortalPressureHud.Instance;
        float top = TopOffset(safeTop, ScreenInfo.Height, sf,
            warn && warning.BannerVisible ? warning.CurrentLayout.banner : default(Rect),
            warn && warning.ChipVisible ? warning.CurrentLayout.chip : default(Rect),
            portal != null && portal.Showing ? portal.ChipRect : default(Rect));
        SetAnchor(1f);
        box.sizeDelta = new Vector2(Mathf.Min(Width, Mathf.Max(0f, ScreenInfo.SafeArea.width / sf - 2f * SideMargin)), Height);
        box.anchoredPosition = new Vector2(0f, -UnderCard(top, ScreenInfo.Height, sf, WorldBanner.ScreenRect) + slide);
    }

    void SetAnchor(float y)
    {
        if (box.anchorMin.y == y) return;
        box.anchorMin = box.anchorMax = new Vector2(.5f, y);
        box.pivot = new Vector2(.5f, y);
    }

    static bool InRun() { return SceneManager.GetActiveScene().name == RunScene; }

    // THE RUN'S STRIP, pure (CodexToastStripTest): its rect at rest in canvas units, x from the screen's centre and y
    // from its bottom (the box's anchor, bottom-centre). Centred on the safe area, at most Width wide and SideMargin in
    // from its sides; its bottom BottomMargin over the safe area's bottom, never under MinFromEdge from the screen's
    // edge, and over `reserveUnits` (a banner ad, AdManager.BannerReserveUnits) when one is up.
    public static Rect StripUnits(Vector2 screenPx, Rect safePx, float sf, float reserveUnits)
    {
        sf = Mathf.Max(sf, .0001f);
        float w = Mathf.Min(Width, Mathf.Max(0f, safePx.width / sf - 2f * SideMargin));
        float bottom = Mathf.Max(safePx.yMin / sf + BottomMargin, MinFromEdge) + Mathf.Max(0f, reserveUnits);
        float cx = (safePx.center.x - screenPx.x * .5f) / sf;
        return new Rect(cx - w * .5f, bottom, w, Height);
    }

    // The same strip in screen pixels (origin bottom-left).
    public static Rect StripScreenRect(Vector2 screenPx, Rect safePx, float sf, float reserveUnits)
    {
        Rect u = StripUnits(screenPx, safePx, sf, reserveUnits);
        sf = Mathf.Max(sf, .0001f);
        return new Rect(screenPx.x * .5f + u.x * sf, u.y * sf, u.width * sf, u.height * sf);
    }

    // A centre-screen card (WorldBanner: ENTER THE PORTAL, a world's name)
    // that the toast at `top` would run into: the toast drops in under it.
    public static float UnderCard(float top, float screenH, float sf, Rect card)
    {
        if (card.height <= 0f) return top;
        float toastTop = screenH - top * sf, toastBottom = toastTop - Height * sf;
        if (toastBottom >= card.yMax || toastTop <= card.yMin) return top;
        return (screenH - card.yMin) / sf + WarningGap;
    }

    // BOSS INCOMING (BossWarningHud) hangs its banner centred under the top
    // band for the warning's first ~2.6 s, and its countdown chip under the
    // quick actions for the rest of it -- where this toast sits on most
    // phones. While either is up, the toast drops in under it instead of
    // over it. The same goes for PORTAL DANGER's chip (PortalPressureHud),
    // centred under the band while an open portal is kept waiting.
    public const float WarningGap = 12f;
    BossWarningHud warning;

    // The toast's top, in canvas units below the screen's top: TopMargin
    // under the safe area, or under the visible warning pieces (screen px
    // rects; an empty rect = not showing).
    public static float TopOffset(float safeTopUnits, float screenH, float sf, Rect banner, Rect chip)
    {
        return TopOffset(safeTopUnits, screenH, sf, banner, chip, default(Rect));
    }

    public static float TopOffset(float safeTopUnits, float screenH, float sf, Rect banner, Rect chip, Rect portalChip)
    {
        float top = safeTopUnits + TopMargin;
        if (banner.height > 0f) top = Mathf.Max(top, (screenH - banner.yMin) / sf + WarningGap);
        if (chip.height > 0f) top = Mathf.Max(top, (screenH - chip.yMin) / sf + WarningGap);
        if (portalChip.height > 0f) top = Mathf.Max(top, (screenH - portalChip.yMin) / sf + WarningGap);
        // the read-out, when a small phone stacks it under the quick actions
        Rect readout = HudStyler.NarrowBand;
        if (readout.height > 0f) top = Mathf.Max(top, (screenH - readout.yMin) / sf + WarningGap);
        return top;
    }

    float SafeTopInset()
    {
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);
        return (ScreenInfo.Height - ScreenInfo.SafeArea.yMax) / sf;
    }
}
