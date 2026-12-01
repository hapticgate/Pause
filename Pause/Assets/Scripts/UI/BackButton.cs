using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// The one BACK button (user, 2026-12-01: "in every page the back button is in a different spot and also looks
// different"). Every page that can be backed out of -- the codex and its viewers, the Shop, the leaderboard and its
// settings modal, Options, Credits, the Space Dock -- shows this, and only this:
//
//   WHERE   the top-left corner of the screen's safe area (clear of a notch, a punch hole or the Dynamic Island), InsetDp
//           in from its left and top edges, on every page. The rect is worked out in screen pixels from ScreenInfo and
//           UiScale (points on iOS, dp on Android, the desktop unit on a Mac / PC window), not from the page's own
//           canvas, so it lands on the same pixels whatever canvas, scaler or reference the page uses.
//   SIZE    WidthDp x HeightDp: over the 44 pt / 48 dp minimum touch target.
//   LOOK    NEUTRAL (TagPalette): the codex's bone back chevron and BACK in bone Orbitron with an ink stroke, on the
//           card (#151B30) plate with an ink outline.
//   PRESS   the cel squash (CelPress), one soft click on the effects bus and a light haptic, the same on every page.
//   DOES    BackNavigator.Back(): exactly what Android Back / Escape does on that page (each page's back layer).
//
// Pages keep their content out of the band the button sits in (BelowBand / BelowBandPixels). A popup's corner X
// (the dock's ship card) is drawn by StyleClose in the same plate, ink and press.
[DisallowMultipleComponent]
public class BackButton : MonoBehaviour
{
    public const string ObjectName = "BackButton";
    public const string Caption = "BACK";
    // All in UI units of UiScale.UnitPx (pt / dp / the desktop unit).
    public const float InsetDp = 12f, WidthDp = 140f, HeightDp = 52f;
    public const float GapDp = 10f;                 // the button's foot -> the page's content
    public const float InkDp = 3f;                  // the plate's ink outline
    public const float IconDp = 26f, IconGapDp = 6f, LabelDp = 20f, PadDp = 14f;

    // Raised on every press of any BackButton (or popup X), after its feedback and before its action (tests, previews).
    public static event Action Pressed;

    Button button;
    CanvasGroup group;
    Image plate, ink, icon;
    Text label;
    RectTransform face;
    UnityAction action;
    int lastW = -1, lastH = -1;
    Rect lastSafe;
    float lastScale = -1f;

    public Button Button { get { return button; } }
    public CanvasGroup Group { get { return group; } }
    public Text Label { get { return label; } }
    public Image Plate { get { return plate; } }

    // ---- where: pure functions of the screen ScreenInfo describes ----

    // Pixels per UI unit (UiScale's: a point, a dp, or the desktop unit).
    public static float UnitPx { get { return Mathf.Max(.5f, UiScale.UnitPx); } }

    // The button in screen pixels (origin bottom-left), whole pixels.
    public static Rect PixelRect()
    {
        float u = UnitPx;
        Rect safe = ScreenInfo.SafeArea;
        if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, ScreenInfo.Width, ScreenInfo.Height);
        float x = Mathf.Round(safe.xMin + InsetDp * u);
        float top = Mathf.Round(safe.yMax - InsetDp * u);
        float w = Mathf.Round(WidthDp * u), h = Mathf.Round(HeightDp * u);
        return new Rect(x, top - h, w, h);
    }

    // The y (screen pixels) the page's content stays under.
    public static float ContentTopPixels() { return PixelRect().yMin - GapDp * UnitPx; }

    // A page's safe area (screen pixels), less the band the button takes from its top.
    public static Rect BelowBandPixels(Rect safe)
    {
        float u = UnitPx;
        float band = Mathf.Round(InsetDp * u) + Mathf.Round(HeightDp * u) + GapDp * u;
        float top = safe.yMax - band;
        return Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, Mathf.Max(safe.yMin, top));
    }

    // The button in `canvas`'s root canvas units, centre origin (as CodexUi.SafeAreaUnits).
    public static Rect UnitsRect(Canvas canvas)
    {
        var root = canvas != null ? canvas.rootCanvas : null;
        if (root == null) return PixelRect();
        var size = ((RectTransform)root.transform).rect.size;
        float sf = Mathf.Max(root.scaleFactor, .0001f);
        Rect p = PixelRect();
        return new Rect(p.x / sf - size.x * .5f, p.y / sf - size.y * .5f, p.width / sf, p.height / sf);
    }

    // A page's safe area in `canvas`'s centre-origin units, less the button's band.
    public static Rect BelowBand(Rect safeUnits, Canvas canvas)
    {
        var root = canvas != null ? canvas.rootCanvas : null;
        float sf = root != null ? Mathf.Max(root.scaleFactor, .0001f) : 1f;
        float top = UnitsRect(canvas).yMin - GapDp * UnitPx / sf;
        top = Mathf.Min(safeUnits.yMax, top);
        return Rect.MinMaxRect(safeUnits.xMin, safeUnits.yMin, safeUnits.xMax, Mathf.Max(safeUnits.yMin, top));
    }

    // ---- making one ----

    // A new BACK under `parent` (a page's full-screen root: the button places itself by the screen, not by it).
    public static BackButton Create(Transform parent, Font font)
    {
        var go = new GameObject(ObjectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return Adopt(go, font);
    }

    // Turns an existing object (a scene-authored BACK) into the BackButton: its own graphics and children go, its old
    // click wiring is replaced by Press. The object (its name, what finds it) stays.
    public static BackButton Adopt(GameObject go, Font font)
    {
        var existing = go.GetComponent<BackButton>();
        if (existing != null) { existing.Place(); return existing; }
        if (font == null) font = CodexUi.FindFont();
        for (int i = go.transform.childCount - 1; i >= 0; i--)
        {
            var child = go.transform.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        foreach (var g in go.GetComponents<Graphic>()) g.enabled = false;
        foreach (var o in go.GetComponents<Shadow>()) o.enabled = false;
        var b = go.AddComponent<BackButton>();
        b.Build(font);
        b.Place();
        return b;
    }

    void Build(Font font)
    {
        var rt = (RectTransform)transform;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        // the hit area is the whole rect (an invisible graphic), the face inside it squashes on press
        var hit = gameObject.GetComponent<Image>();
        if (hit != null && !hit.enabled) { hit.enabled = true; hit.sprite = null; hit.type = Image.Type.Simple; }
        if (hit == null) hit = gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        face = CodexUi.NewRect("Face", rt);
        CodexUi.Stretch(face);
        ink = CodexUi.NewImage("Ink", face, null, TagPalette.Ink);
        CodexUi.Stretch(ink.rectTransform);
        plate = CodexUi.NewImage("Plate", face, null, TagPalette.NeutralPlate);
        icon = CodexUi.NewImage("Icon", face, CodexUi.CodexSprite("cx_back"), Color.white);
        icon.preserveAspect = true;
        label = CodexUi.NewText("Label", face, font, Caption, 20, TagPalette.Neutral, TextAnchor.MiddleLeft);
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;

        button = gameObject.GetComponent<Button>();
        if (button == null) button = gameObject.AddComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(Press);
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        CelPress.AddTo(gameObject, face);
        action = BackNavigator.Back;
    }

    // What a press does after the feedback (default: BackNavigator.Back, as Android Back / Escape).
    public void SetAction(UnityAction a) { action = a ?? BackNavigator.Back; }

    // True while a press does exactly what Android Back / Escape does (BackNavigator.Back).
    public bool RoutesToNavigator { get { return action != null && action.Equals((UnityAction)BackNavigator.Back); } }

    public void Press()
    {
        Feedback();
        if (action != null) action();
    }

    // The click and the haptic every BackButton (and popup X) gives.
    public static void Feedback()
    {
        if (Pressed != null) Pressed();
        Haptics.Play(Haptics.Pulse.Light);
        if (Application.isPlaying) PlayClick();
    }

    // ---- the scenes' own BACK (Options, Credits) ----

    // Scenes whose authored BACK (centre-anchored, at the foot of the canvas) becomes this button.
    public static readonly string[] Scenes = { "creditsS7", "leaderboardS3" };
    // The empty slot the scene's BACK leaves where it was authored: the Options column still stands on it
    // (SafeAreaClamp / OptionsScroll lift and scroll the rows above it).
    public const string FootName = "~BackFoot";

    // Idempotent: the scene's "BackButton" becomes a BackButton (top-left), and its authored rect stays as FootName.
    public static BackButton AdoptScene()
    {
        var go = SceneUtil.FindAny(ObjectName);
        if (go == null || !(go.transform is RectTransform)) return null;
        var had = go.GetComponent<BackButton>();
        if (had != null) { had.Place(); return had; }
        var rt = (RectTransform)go.transform;
        if (rt.parent != null && rt.parent.Find(FootName) == null)
        {
            var foot = new GameObject(FootName, typeof(RectTransform));
            var f = (RectTransform)foot.transform;
            f.SetParent(rt.parent, false);
            f.SetSiblingIndex(rt.GetSiblingIndex());
            f.anchorMin = rt.anchorMin; f.anchorMax = rt.anchorMax; f.pivot = rt.pivot;
            f.sizeDelta = rt.sizeDelta; f.anchoredPosition = rt.anchoredPosition;
            f.localScale = Vector3.one;
        }
        Font font = null;
        var t = go.GetComponentInChildren<Text>(true);
        if (t != null) font = t.font;
        return Adopt(go, font);
    }

    // Every BackButton placed again (the screen-fit rig, after it fakes a device and sets the canvases' scales).
    public static void PlaceAll()
    {
        foreach (var b in FindObjectsByType<BackButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) b.Place();
    }

    // ---- layout ----

    void LateUpdate()
    {
        var canvas = GetComponentInParent<Canvas>();
        float sf = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        if (ScreenInfo.Width != lastW || ScreenInfo.Height != lastH || ScreenInfo.SafeArea != lastSafe || !Mathf.Approximately(sf, lastScale))
            Place();
    }

    // Puts the button on its PixelRect, whatever its parent: the rect is worked out in the root canvas's units and
    // carried into the parent's space (the parent may be any full-screen page root, scaled or not).
    public void Place()
    {
        var rt = transform as RectTransform;
        var parent = rt != null ? rt.parent as RectTransform : null;
        var canvas = GetComponentInParent<Canvas>();
        if (rt == null || parent == null || canvas == null) return;
        var root = canvas.rootCanvas;
        var rootRt = (RectTransform)root.transform;
        lastW = ScreenInfo.Width;
        lastH = ScreenInfo.Height;
        lastSafe = ScreenInfo.SafeArea;
        lastScale = root.scaleFactor;

        Rect r = UnitsRect(canvas);   // root units, centre origin
        Vector3 world = rootRt.TransformPoint(new Vector3(r.center.x + rootRt.rect.center.x, r.center.y + rootRt.rect.center.y, 0f));
        Vector3 local = parent.InverseTransformPoint(world);
        float ratio = Mathf.Abs(parent.lossyScale.x) > 1e-6f ? rootRt.lossyScale.x / parent.lossyScale.x : 1f;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = new Vector2(local.x, local.y) - parent.rect.center;
        rt.sizeDelta = r.size * ratio;
        rt.SetAsLastSibling();

        // the face, in this rect's units: k units per UI unit
        float k = r.height * ratio / HeightDp;
        float inkW = InkDp * k;
        Inset(plate.rectTransform, inkW);
        int size = Mathf.Max(1, Mathf.RoundToInt(LabelDp * k));
        label.fontSize = size;
        var outline = label.GetComponent<Outline>();
        if (outline == null) outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = TagPalette.Ink;
        outline.effectDistance = new Vector2(Mathf.Max(1f, 1.5f * k), -Mathf.Max(1f, 1.5f * k));
        float w = rt.sizeDelta.x;
        float iconW = IconDp * k, gap = IconGapDp * k;
        float textW = Mathf.Ceil(label.preferredWidth) + 2f;
        float x = -Mathf.Min(w * .5f - PadDp * k, (iconW + gap + textW) * .5f);
        CodexUi.Place(icon.rectTransform, CodexUi.Centered(x + iconW * .5f, 0f, iconW, iconW));
        CodexUi.Place(label.rectTransform, new Rect(x + iconW + gap, -rt.sizeDelta.y * .5f, textW, rt.sizeDelta.y));
    }

    static void Inset(RectTransform rt, float by)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(by, by);
        rt.offsetMax = new Vector2(-by, -by);
    }

    // ---- the popup X: the same plate, ink and press, drawn into `rt` (the popup's own units) ----

    public static void StyleClose(RectTransform rt, Font font, float inkWidth, int labelSize)
    {
        var inkImg = CodexUi.NewImage("Ink", rt, null, TagPalette.Ink);
        CodexUi.Stretch(inkImg.rectTransform);
        var plateImg = CodexUi.NewImage("Plate", rt, null, TagPalette.NeutralPlate);
        Inset(plateImg.rectTransform, inkWidth);
        var x = CodexUi.NewText("X", rt, font, "X", labelSize, TagPalette.Neutral, TextAnchor.MiddleCenter);
        CodexUi.Stretch(x.rectTransform);
        CodexUi.AddOutline(x.gameObject, TagPalette.Ink, 1.5f);
        CelPress.AddTo(rt.gameObject);
    }

    // ---- the click: a soft noise tick on the effects bus (AudioListener.volume is the effects gain) ----

    static AudioClip click;
    static GameObject clickHost;
    static AudioSource clickSource;

    static void PlayClick()
    {
        try
        {
            if (clickSource == null) clickSource = AudioSourceFactory.Add(AudioSourceFactory.Host(ref clickHost, "~BackButtonClick"));
            clickSource.PlayOneShot(ClickClip(), .6f);
        }
        catch (Exception e) { Debug.Log("[BackButton] click failed: " + e.Message); }
    }

    public static AudioClip ClickClip()
    {
        if (click != null) return click;
        const int rate = 22050;
        int n = rate / 14;
        var data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * .3f;
            data[i] = lp * Mathf.Exp(-t * 70f) * .9f;
        }
        click = AudioClip.Create("BackClick", n, 1, rate, false);
        click.SetData(data, 0);
        return click;
    }
}
