using UnityEngine;
using UnityEngine.UI;

// THE ENLARGED PREVIEW: tapping a mini preview clip (the Space Dock card's ship clip, the Atlas Log drone card's clip) opens it big,
// centred, over a dim screen. It is NOT a second player: the big picture shows the mini's own RenderTexture (the shared
// PreviewVideoPlayer keeps decoding for the mini view), so the clip carries on exactly where it was, looping, with no second decoder and
// no memory beyond one small overlay. While the mini shows its fallback (no clip shipped, or still opening) the big view mirrors that
// still instead.
//
// There is no X: tapping anywhere (the dim, the clip itself) or the Android back button closes it. The dim is a full-screen button on its
// own top overlay canvas, so the tap that closes it never reaches the buy / select buttons or the dock underneath. One at a time; it
// also closes by itself if the mini's view is hidden (the card closed, the page changed). Laid out from the screen's size (safe area
// kept clear) so it fits every aspect ratio, tall phones, the Flip 7 cover and wide, short windows alike.
public sealed class PreviewEnlarge : MonoBehaviour
{
    public const float OpenSeconds = .18f, CloseSeconds = .12f;
    public const float MarginFraction = .05f, DimAlpha = .78f, StartScale = .8f;
    public const int SortingOrder = 500;

    // Tests: lay out for this screen instead of the real one (zero = the real one).
    public static Vector2 ScreenOverride;

    public static PreviewEnlarge Current { get; private set; }
    public static bool IsOpen { get { return Current != null && !Current.closing; } }

    public RectTransform Frame { get { return frame; } }
    public RectTransform ClipRect { get { return clip; } }
    public RectTransform DimRect { get { return (RectTransform)dim.transform; } }
    public Button DimButton { get { return dimButton; } }
    public RawImage Video { get { return raw; } }
    public Image Still { get { return still; } }
    public bool Closing { get { return closing; } }
    public Vector2 ScreenSize { get { return screen; } }

    PreviewVideoView source;
    Image sourceStill;
    Image dim, still;
    RawImage raw;
    Button dimButton;
    RectTransform frame, clip;
    Vector2 screen;
    float age;
    bool closing;
    float closeAge;

    // Opens the big view of `source` (a mini PreviewVideoView; `sourceStill` is its fallback picture, may be null). Returns null for no
    // source, or the one already open.
    public static PreviewEnlarge Open(PreviewVideoView source, Image sourceStill)
    {
        if (source == null || !source.isActiveAndEnabled) return null;
        if (Current != null)
        {
            if (!Current.closing) return Current;
            Current.Finish();   // a tap during the shrink-out: open a fresh one
        }
        var go = new GameObject("~PreviewEnlarge", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(PreviewEnlarge));
        var view = go.GetComponent<PreviewEnlarge>();
        view.Build(source, sourceStill);
        Current = view;
        BackNavigator.Register(view, view.OnBack);
        return view;
    }

    public static void CloseNow()
    {
        if (Current != null) Current.Finish();
    }

    // The aspect-kept rectangle (centre origin) the clip takes in a screen of `size` whose safe area leaves `safe` (left, bottom, right, top insets).
    public static Vector2 FitSize(Vector2 size, Vector4 safe)
    {
        float margin = Mathf.Min(size.x, size.y) * MarginFraction;
        float w = Mathf.Max(8f, size.x - safe.x - safe.z - 2f * margin);
        float h = Mathf.Max(8f, size.y - safe.y - safe.w - 2f * margin);
        float aspect = PreviewClips.Aspect;
        float fw = Mathf.Min(w, h * aspect);
        return new Vector2(fw, fw / aspect);
    }

    void Build(PreviewVideoView src, Image srcStill)
    {
        source = src;
        sourceStill = srcStill;
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = SortingOrder;
        canvas.pixelPerfect = false;

        // the dim: the whole screen is one button, so any tap closes and nothing underneath is reached
        var dimRect = NewRect("Dim", transform);
        dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
        dim = dimRect.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0f);
        dim.raycastTarget = true;
        dimButton = dimRect.gameObject.AddComponent<Button>();
        dimButton.targetGraphic = dim;
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(Close);

        // the frame: the dock's own cyan rim and ink body, the clip inside
        frame = NewRect("Frame", transform);
        var rim = frame.gameObject.AddComponent<Image>();
        rim.sprite = DockArt.Get("button", 8f);
        rim.type = Image.Type.Sliced;
        rim.color = AkiraPalette.WithAlpha(AkiraPalette.Cyan, .55f);
        rim.raycastTarget = false;
        var inner = NewRect("Inner", frame);
        Stretch(inner, 3f);
        var body = inner.gameObject.AddComponent<Image>();
        body.sprite = DockArt.Get("button", 8f);
        body.type = Image.Type.Sliced;
        body.color = new Color(.03f, .04f, .10f, 1f);
        body.raycastTarget = false;
        clip = NewRect("Clip", frame);
        Stretch(clip, 5f);
        clip.gameObject.AddComponent<RectMask2D>();
        var stillRect = NewRect("Still", clip);
        Stretch(stillRect, 0f);
        still = stillRect.gameObject.AddComponent<Image>();
        still.preserveAspect = true;
        still.raycastTarget = false;
        still.enabled = false;   // an Image with no picture draws white: only on once it has one
        var rawRect = NewRect("Video", clip);
        Stretch(rawRect, 0f);
        raw = rawRect.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        raw.enabled = false;

        Relayout(CurrentScreen());
        Mirror();
        Apply(0f, 0f);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        return rt;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static Vector2 CurrentScreen()
    {
        return ScreenOverride.x > 0f && ScreenOverride.y > 0f ? ScreenOverride : new Vector2(Screen.width, Screen.height);
    }

    static Vector4 CurrentSafe(Vector2 size)
    {
        if (ScreenOverride.x > 0f && ScreenOverride.y > 0f) return Vector4.zero;
        Rect s = Screen.safeArea;
        return new Vector4(Mathf.Max(0f, s.xMin), Mathf.Max(0f, s.yMin), Mathf.Max(0f, size.x - s.xMax), Mathf.Max(0f, size.y - s.yMax));
    }

    public void Relayout(Vector2 size)
    {
        screen = size;
        var fit = FitSize(size, CurrentSafe(size));
        // the rim shows 5 units round the clip
        frame.sizeDelta = fit + new Vector2(10f, 10f);
        var safe = CurrentSafe(size);
        frame.anchoredPosition = new Vector2((safe.x - safe.z) * .5f, (safe.y - safe.w) * .5f);   // the centre of the safe area
    }

    bool OnBack()
    {
        Close();
        return true;
    }

    // Tap on the dim or the clip, or Back: shrink away, then release.
    public void Close()
    {
        if (closing) return;
        closing = true;
        closeAge = 0f;
        BackNavigator.Unregister(this);
        dimButton.interactable = false;   // still blocks the screen until it is gone
    }

    void Finish()
    {
        BackNavigator.Unregister(this);
        if (Current == this) Current = null;
        if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
    }

    void Update() { Tick(Time.unscaledDeltaTime); }

    // One frame (tests step it by hand).
    public void Tick(float dt)
    {
        if (source == null || !source.isActiveAndEnabled) { Finish(); return; }
        var now = CurrentScreen();
        if (now != screen) Relayout(now);
        Mirror();
        if (closing)
        {
            closeAge += dt;
            float t = Mathf.Clamp01(closeAge / CloseSeconds);
            Apply(1f - t, 1f - t);
            if (t >= 1f) Finish();
            return;
        }
        age += dt;
        float k = Mathf.Clamp01(age / OpenSeconds);
        Apply(DockTween.OutBack(k), k);
    }

    // The big picture follows the mini: its video texture once playing, else its still.
    void Mirror()
    {
        bool playing = source.Playing;
        if (raw.enabled != playing) raw.enabled = playing;
        if (playing) raw.texture = source.Raw.texture;
        if (still.gameObject.activeSelf == playing) still.gameObject.SetActive(!playing);
        if (!playing && sourceStill != null)
        {
            if (still.sprite != sourceStill.sprite) still.sprite = sourceStill.sprite;
            still.enabled = sourceStill.sprite != null;
        }
    }

    void Apply(float scaleT, float fade)
    {
        float s = Mathf.LerpUnclamped(StartScale, 1f, scaleT);
        frame.localScale = new Vector3(s, s, 1f);
        var c = dim.color; c.a = DimAlpha * Mathf.Clamp01(fade); dim.color = c;
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (Current == this) Current = null;
    }
}
