using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// "UPDATE AVAILABLE" (ForceUpdate, docs/force-update.md): this build is at or above minBuild but below latestBuild.
// A small chip on the home screen, after the intro hands over and any Season 2 message is gone: the dp_card plate,
// Bone type, the same UPDATE button as the card, and a close button that dismisses it for this latestBuild
// (ForceUpdate.ChipDismissedKey: a newer latestBuild shows it again). It belongs to the home scene and never covers
// anything of it: it sits in the free band between the menu column and the footer (PRIVACY POLICY / Quit), else at
// the top of the safe area if that clears the PAUSE logo, else it stays hidden (it is optional; the card is not).
public class ForceUpdateChip : MonoBehaviour
{
    public const string RootName = "~ForceUpdateChip";
    public const string UpdateName = "ForceUpdateChipUpdate", CloseName = "ForceUpdateChipClose";
    public const string Label = "UPDATE AVAILABLE";
    public const float Width = 600f, Height = 104f, ButtonH = 96f, UpdateW = 180f, CloseW = 96f, Pad = 4f;
    public const float TopMargin = 16f;   // canvas units under the top safe edge
    public const float GapMargin = 6f;    // canvas units kept clear above and below it in the footer gap
    public const int SortingOrder = 650;  // over the home menu, under the Season 2 message (700)

    static ForceUpdateChip current;
    public static ForceUpdateChip Current { get { return current; } }

    ForceUpdate service;
    Font font;
    RectTransform box;
    int fitW = -1, fitH = -1, settleFrames;

    public RectTransform Box { get { return box; } }
    public Image Plate { get; private set; }
    public Text LabelText { get; private set; }
    public Button UpdateButton { get; private set; }
    public Button CloseButton { get; private set; }
    public float Scale { get; private set; }
    // Where it went: in the gap over the footer, at the top, or nowhere (no room on this screen).
    public enum Spot { Gap, Top, Hidden }
    public Spot Placement { get; private set; }
    public bool Placed { get { return Placement != Spot.Hidden; } }

    public static ForceUpdateChip Show(ForceUpdate service)
    {
        if (current != null) return current;
        var canvas = CodexUi.NewOverlayCanvas(RootName, SortingOrder, true);
        var chip = canvas.gameObject.AddComponent<ForceUpdateChip>();
        chip.service = service;
        chip.font = CodexUi.FindFont();
        chip.Build((RectTransform)canvas.transform);
        current = chip;
        chip.Refit();
        return chip;
    }

    public static void CloseCurrent() { if (current != null) current.Close(); }

    void Build(RectTransform root)
    {
        var go = new GameObject("Chip", typeof(RectTransform));
        go.transform.SetParent(root, false);
        box = (RectTransform)go.transform;
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, .5f);
        box.sizeDelta = new Vector2(Width, Height);

        Plate = UpgradeOfferCard.NewImage("Plate", box, UpgradeOfferCard.Load("dp_card"), Color.white);
        Plate.type = Image.Type.Sliced;
        Plate.raycastTarget = true;   // a tap on the plate goes nowhere (not through to the logo / traffic)
        UpgradeOfferCard.Stretch(Plate.rectTransform);

        float labelW = Width - UpdateW - CloseW - 4f * Pad;
        LabelText = NewText("Label", box, Label, 24, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(LabelText, 16, 24);
        UpgradeOfferCard.Place(LabelText.rectTransform, UpgradeOfferCard.Centered(-Width * .5f + Pad + labelW * .5f, 0f, labelW, Height - 2f * Pad));

        UpdateButton = NewButton(UpdateName, ForceUpdateCard.ButtonLabel, ForceUpdateCard.ButtonTint,
                                 UpgradeOfferCard.Centered(Width * .5f - Pad - CloseW - Pad - UpdateW * .5f, 0f, UpdateW, ButtonH), OnUpdate);
        CloseButton = NewButton(CloseName, "X", Color.white,
                                UpgradeOfferCard.Centered(Width * .5f - Pad - CloseW * .5f, 0f, CloseW, ButtonH), OnClose);
    }

    Button NewButton(string name, string label, Color tint, Rect rect, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(box, false);
        var rt = (RectTransform)go.transform;
        UpgradeOfferCard.Place(rt, rect);
        var img = go.GetComponent<Image>();
        img.sprite = UpgradeOfferCard.Load("dp_button");
        img.type = Image.Type.Sliced;
        img.color = tint;
        img.raycastTarget = true;
        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);
        var text = NewText("Label", rt, label, 26, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(text, 16, 26);
        UpgradeOfferCard.Stretch(text.rectTransform);
        UpgradeOfferCard.Outline(text.gameObject, AkiraPalette.Ink, 1.5f);
        go.AddComponent<DeathPanelPress>().target = rt;
        return button;
    }

    Text NewText(string name, Transform parent, string content, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    public void OnUpdate()
    {
        if (service != null) service.OpenStore();
        else ExternalLinks.Open(ForceUpdateRules.StoreUrl(ForceUpdate.DefaultPlatform(), null));
    }

    public void OnClose()
    {
        if (service != null) service.DismissChip();
        Close();
    }

    public void Close()
    {
        if (current == this) current = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    // Scaled down (never up) to fit the safe width; placed where it covers nothing of the home screen (see the top).
    public void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (box == null) return;
        Rect safe;
        float sf;
        if (!PopupFit.SafeUnits((RectTransform)transform, out safe, out sf)) return;
        Scale = Mathf.Clamp(Mathf.Min(1f, (safe.width - 2f * PopupFit.Margin) / Width), .1f, 1f);
        box.localScale = new Vector3(Scale, Scale, 1f);
        var root = ((RectTransform)transform).rect;
        float halfPx = Height * .5f * Scale * sf, margin = GapMargin * sf;
        float x = safe.center.x;
        Rect safePx = ScreenInfo.SafeArea;
        var obstacles = Obstacles();

        // 1: the band between the column's lowest piece and the footer's highest
        float columnBottom = float.MaxValue, footerTop = safePx.yMin;
        foreach (var o in obstacles) if (!o.footer && !o.logo) columnBottom = Mathf.Min(columnBottom, o.rect.yMin);
        foreach (var o in obstacles) if (o.footer) footerTop = Mathf.Max(footerTop, o.rect.yMax);
        var spot = Spot.Hidden;
        float yPx = 0f;
        if (columnBottom < float.MaxValue && columnBottom - footerTop >= 2f * (halfPx + margin))
        {
            yPx = (columnBottom + footerTop) * .5f;
            if (Clear(x, yPx, sf, obstacles)) spot = Spot.Gap;
        }
        // 2: under the top safe edge
        if (spot == Spot.Hidden)
        {
            yPx = safePx.yMax - TopMargin * sf - halfPx;
            if (Clear(x, yPx, sf, obstacles)) spot = Spot.Top;
        }
        if (spot == Spot.Hidden && Placement != Spot.Hidden)
            Debug.Log("[ForceUpdate] no room for the update chip: gap " + ((columnBottom - footerTop) / sf).ToString("F0") + " units, needs " + (2f * (halfPx + margin) / sf).ToString("F0"));
        Placement = spot;
        box.gameObject.SetActive(spot != Spot.Hidden);
        box.anchoredPosition = new Vector2(x, yPx / sf - root.height * .5f);
    }

    struct Obstacle { public Rect rect; public bool footer, logo; }
    static readonly Vector3[] corners = new Vector3[4];

    bool Clear(float xUnits, float yPx, float sf, List<Obstacle> obstacles)
    {
        float w = Width * Scale * sf, h = Height * Scale * sf;
        float cx = xUnits * sf + ((RectTransform)transform).rect.width * .5f * sf;
        var r = new Rect(cx - w * .5f, yPx - h * .5f, w, h);
        Rect safe = ScreenInfo.SafeArea;
        if (r.yMin < safe.yMin || r.yMax > safe.yMax) return false;
        foreach (var o in obstacles) if (o.rect.Overlaps(r)) return false;
        return true;
    }

    static Rect ScreenRect(RectTransform rt)
    {
        rt.GetWorldCorners(corners);
        return Rect.MinMaxRect(Mathf.Min(corners[0].x, corners[2].x), Mathf.Min(corners[0].y, corners[2].y),
                               Mathf.Max(corners[0].x, corners[2].x), Mathf.Max(corners[0].y, corners[2].y));
    }

    // The home screen's pieces in screen pixels: the menu column (every drawn piece, the codex count included), the
    // footer buttons and the PAUSE logo.
    static List<Obstacle> Obstacles()
    {
        var list = new List<Obstacle>();
        var panel = SceneUtil.FindAny("UIPanel");
        if (panel != null && panel.activeInHierarchy)
            foreach (var g in panel.GetComponentsInChildren<Graphic>())
                if (g.isActiveAndEnabled && g.canvas != null && g.canvas.renderMode != RenderMode.WorldSpace)
                    list.Add(new Obstacle { rect = ScreenRect(g.rectTransform) });
        foreach (string name in new[] { startMenu.PrivacyButtonName, "QuitButton", HomeSignIn.ButtonName })
        {
            var go = SceneUtil.FindAny(name);
            if (go != null && go.activeInHierarchy) list.Add(new Obstacle { rect = ScreenRect((RectTransform)go.transform), footer = true });
        }
        var title = SceneUtil.FindAny("menuTitle");
        var logo = title != null ? title.GetComponent<SpriteRenderer>() : null;
        var cam = Camera.main;
        if (logo != null && logo.enabled && cam != null)
        {
            var b = logo.bounds;
            Vector3 a = cam.WorldToScreenPoint(b.min), c = cam.WorldToScreenPoint(b.max);
            list.Add(new Obstacle { rect = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y)), logo = true });
        }
        return list;
    }

    int frames;
    void Update()
    {
        // the first frames, a new screen size, and twice a second (the home layout can change under it: SIGN IN)
        frames++;
        if (settleFrames < 3 || ScreenInfo.Width != fitW || ScreenInfo.Height != fitH || frames % 30 == 0) { settleFrames++; Refit(); }
    }

    void OnDestroy() { if (current == this) current = null; }
}
