using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The FEATURE FLAGS page (developer mode only), opened from the Options screen's developer section (DeveloperOptions):
//
//   DEV ACTIONS     JUMP TO PORTAL DANGER 10 and START GRAVITY PULL NOW (DevActions), with a line saying what happened
//                   (armed for the next run, or under way).
//   RESET ALL       every flag back to its default; beside it, how many are changed.
//   the flags       one row per FeatureFlags flag under its group's heading, styled like the Options toggles: the
//                   label and ON / OFF, the pixel ON/OFF switch at the right end (OptionsSwitch). A flag changed from its
//                   default is marked: "*" before its label, amber type and an amber bar down the row's left edge.
//                   A tap flips it; flipping it back to its default drops the override.
//
// Built at runtime on its own overlay canvas in the Leaderboard Settings modal's look and layout (LeaderboardPanel's
// ComputeLayout: the panel never drops under UiScale's floor, so every row is a real touch target on a small phone, and
// the list scrolls). All type is 16 units or more. BACK is the shared top-left BackButton; Android Back closes the page.
// It refuses to open, and closes itself, while developer mode is off.
public class FeatureFlagsPanel : MonoBehaviour
{
    public const string Title = "FEATURE FLAGS";
    public const string ActionsHeading = "DEV ACTIONS";
    public const string ResetCaption = "RESET ALL";
    public const string ChangedMark = "* ";
    public const string RowPrefix = "Flag_";
    // A flag row is RowH tall and taps HitPad more above and below it: a 100-unit target (LeaderboardPanel.MinTapUnits), its
    // pads inside the Gap between rows (no two overlap).
    public const float RowH = 92f, HitPad = 4f, ButtonH = 100f, HeadingH = 44f, Gap = 10f, MarkW = 8f;
    const float TitleTop = 46f, TitleSideInset = 56f, ContentTop = 170f, BottomGap = 14f;

    public static FeatureFlagsPanel Current { get; private set; }
    public static bool IsOpen { get { return Current != null; } }

    public static string Caption(FeatureFlags.Flag f)
    {
        return (f.Changed ? ChangedMark : "") + f.Label + "  " + (f.On ? "ON" : "OFF");
    }

    // ---- what the tests read ----
    public Button JumpButton { get; private set; }
    public Button PullButton { get; private set; }
    public Button ResetButton { get; private set; }
    public Text StatusText { get; private set; }
    public readonly Dictionary<string, Button> Rows = new Dictionary<string, Button>();
    public bool Scrolls { get { return scroll != null && scroll.enabled; } }
    public RectTransform PanelRoot { get { return panelRoot; } }
    public LeaderboardPanel.Layout AppliedLayout { get; private set; }
    public ScrollRect Scroll { get { return scroll; } }

    Font font;
    CanvasScaler scaler;
    RectTransform safeRoot, panelRoot, viewport, content;
    ScrollRect scroll;
    float panelW = LeaderboardPanel.DesignWidth, panelH = LeaderboardPanel.DesignHeight, viewH;
    bool screenOverridden;
    Vector2 screenSize;
    Rect safeArea;
    string shownStatus;

    float Inner { get { return panelW - (LeaderboardPanel.DesignWidth - 640f); } }

    public static FeatureFlagsPanel Open(Font font = null)
    {
        return Open(font, new Vector2(ScreenInfo.Width, ScreenInfo.Height), ScreenInfo.SafeArea, false);
    }

    // Tests pass an explicit screen and safe area. Null outside developer mode.
    public static FeatureFlagsPanel Open(Font font, Vector2 screen, Rect safe, bool overrideScreen = true)
    {
        Close();
        if (!DeveloperUnlocks.Enabled) return null;
        var go = new GameObject("~FeatureFlags", typeof(RectTransform));
        var panel = go.AddComponent<FeatureFlagsPanel>();
        panel.font = font != null ? font : DockArt.FindSceneFont();
        panel.screenOverridden = overrideScreen;
        panel.screenSize = screen;
        panel.safeArea = safe;
        panel.Build();
        Current = panel;
        BackNavigator.Register(panel, panel.OnBackPressed);
        return panel;
    }

    public static void Close()
    {
        if (Current == null) return;
        var go = Current.gameObject;
        BackNavigator.Unregister(Current);
        Current = null;
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    bool OnBackPressed()
    {
        if (Current != this) return false;
        Close();
        return true;
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (Current == this) Current = null;
    }

    // ---- build ----

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = LeaderboardPanel.Child(transform, "Dim");
        LeaderboardPanel.Stretch(dim);
        dim.gameObject.AddComponent<Image>().color = AkiraPalette.WithAlpha(AkiraPalette.Night0, .88f);

        safeRoot = LeaderboardPanel.Child(transform, "SafeArea");
        panelRoot = LeaderboardPanel.Child(safeRoot, "Panel");
        panelRoot.anchorMin = panelRoot.anchorMax = panelRoot.pivot = new Vector2(.5f, .5f);
        ApplyLayout(false);
        BuildPanel();
        BackButton.Create(transform, font != null ? font : AtlasLogUi.FindFont());
    }

    void BuildPanel()
    {
        panelRoot.sizeDelta = new Vector2(panelW, panelH);
        var frame = CelShape.Add(LeaderboardPanel.Fill(panelRoot, "Frame").gameObject, CelShape.Kind.Chamfer,
                                 AkiraPalette.WithAlpha(AkiraPalette.Night1, .97f), 5f);
        frame.cut = 30f;
        frame.raycastTarget = true;
        var line = CelShape.Add(LeaderboardPanel.Place(panelRoot, "PanelLine", 0f, 10f, panelW - 20f, panelH - 20f).gameObject,
                                CelShape.Kind.Chamfer, Color.clear, 1.5f);
        line.cut = 25f;
        line.hollow = true;
        line.ink = AkiraPalette.Hairline;

        float inner = Inner;
        var slabRect = LeaderboardPanel.Place(panelRoot, "TitleSlab", -6f, TitleTop, inner + 30f, 96f);
        var slab = CelShape.Add(slabRect.gameObject, CelShape.Kind.Slab, AkiraPalette.SodiumShadow, 4f).Shadow(AkiraPalette.Ink, new Vector2(8f, -8f));
        slab.slant = 24f;   // (amber: a developer page, as the developer rows' amber type)
        var title = LeaderboardPanel.Child(slabRect, "Title");
        LeaderboardPanel.Stretch(title, TitleSideInset);
        LeaderboardPanel.LabelWith(font, title, Title, 40, AkiraPalette.Bone, TextAnchor.MiddleCenter, 3.5f, 24);

        viewH = Mathf.Max(100f, panelH - 30f - BottomGap - ContentTop);
        viewport = LeaderboardPanel.Place(panelRoot, "Content", 0f, ContentTop, inner, viewH);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        content = LeaderboardPanel.Child(viewport, "Rows");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.enabled = false;
        BuildContent();
    }

    // The page, top to bottom. Rebuilt whenever something changes (a flag, a reset, an action).
    void BuildContent()
    {
        float keep = content.anchoredPosition.y;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        Rows.Clear();
        float w = Inner, y = 0f;

        Heading(ref y, "ActionsHeading", ActionsHeading, AkiraPalette.Amber);
        JumpButton = AddButton(ref y, "JumpDanger10", DevActions.JumpCaption, ButtonH, AkiraPalette.Amber, OnJump, true);
        PullButton = AddButton(ref y, "StartGravityPull", DevActions.PullCaption, ButtonH, TagPalette.InfoDeep, OnPull, true);
        shownStatus = Status();
        var statusRect = LeaderboardPanel.Place(content, "Status", 0f, y, w, 56f);
        StatusText = LeaderboardPanel.LabelWith(font, statusRect, shownStatus, 20, AkiraPalette.Cyan, TextAnchor.MiddleCenter, 2f, 16);
        y += 56f + Gap;

        int changed = FeatureFlags.ChangedCount;
        ResetButton = AddButton(ref y, "ResetAll", ResetCaption + (changed > 0 ? "  (" + changed + " CHANGED)" : ""), ButtonH,
                             changed > 0 ? AkiraPalette.Amber : AkiraPalette.Muted, OnReset, false);

        foreach (string group in FeatureFlags.Groups)
        {
            y += 6f;
            Heading(ref y, "Group_" + group, group, AkiraPalette.Muted);
            foreach (var f in FeatureFlags.All)
                if (f.Group == group) Row(ref y, f);
        }

        content.sizeDelta = new Vector2(0f, y);
        float foot = y - Gap;
        bool scrolls = foot > viewH + BottomGap + .5f;
        float h = scrolls ? viewH : Mathf.Max(viewH, foot);
        viewport.sizeDelta = new Vector2(viewport.sizeDelta.x, h);
        viewport.anchoredPosition = new Vector2(viewport.anchoredPosition.x, -ContentTop - h * .5f);
        scroll.enabled = scrolls;
        viewport.GetComponent<Image>().raycastTarget = scrolls;
        content.anchoredPosition = new Vector2(0f, scrolls ? Mathf.Clamp(keep, 0f, Mathf.Max(0f, y - viewport.rect.height)) : 0f);
    }

    void Heading(ref float y, string name, string text, Color color)
    {
        var rt = LeaderboardPanel.Place(content, name, 0f, y, Inner, HeadingH);
        var t = LeaderboardPanel.LabelWith(font, rt, text, 24, color, TextAnchor.LowerLeft, 2f, 16);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        y += HeadingH + Gap * .5f;
    }

    Button AddButton(ref float y, string name, string caption, float h, Color accent, UnityEngine.Events.UnityAction onClick, bool filled)
    {
        var b = LeaderboardPanel.ButtonWith(font, content, name, 0f, y, Inner, h, caption, accent, onClick, filled);
        var label = b.GetComponentInChildren<Text>(true);
        if (label != null) OneSizeText.Apply(label, 16, 30);
        y += h + Gap;
        return b;
    }

    // One flag: the Options toggle row's look (label left, ON / OFF, the pixel switch at the right end).
    void Row(ref float y, FeatureFlags.Flag f)
    {
        var flag = f;
        bool changed = f.Changed;
        var b = LeaderboardPanel.ButtonWith(font, content, RowPrefix + f.Id, 0f, y, Inner, RowH, Caption(f),
                                            changed ? AkiraPalette.Amber : AkiraPalette.Hairline, () => Toggle(flag), false);
        if (b.targetGraphic != null) b.targetGraphic.raycastPadding = new Vector4(0f, -HitPad, 0f, -HitPad);
        var label = b.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.color = changed ? AkiraPalette.Amber : f.On ? AkiraPalette.Bone : AkiraPalette.Muted;
            OneSizeText.Apply(label, 16, 26);
            var lrt = label.rectTransform;
            lrt.offsetMin = new Vector2(12f + MarkW + 6f, lrt.offsetMin.y);
        }
        OptionsSwitch.Attach(b.gameObject, label, f.On);
        if (changed)
        {
            var mark = LeaderboardPanel.Child(b.transform, "ChangedMark");
            mark.anchorMin = new Vector2(0f, .14f);
            mark.anchorMax = new Vector2(0f, .86f);
            mark.pivot = new Vector2(0f, .5f);
            mark.sizeDelta = new Vector2(MarkW, 0f);
            mark.anchoredPosition = new Vector2(10f, 0f);
            var img = mark.gameObject.AddComponent<Image>();
            img.color = AkiraPalette.Amber;
            img.raycastTarget = false;
        }
        Rows[f.Id] = b;
        y += RowH + Gap;
    }

    // ---- actions ----

    // A tap flips the flag; landing back on its default drops the override (the row loses its mark).
    public void Toggle(FeatureFlags.Flag f)
    {
        if (!DeveloperUnlocks.Enabled) { Close(); return; }
        bool to = !f.On;
        if (to == f.Default) f.Clear(); else f.Set(to);
        BuildContent();
    }

    void OnJump()
    {
        DevActions.JumpToSlingDanger();
        BuildContent();
    }

    void OnPull()
    {
        DevActions.StartGravityPull();
        BuildContent();
    }

    void OnReset()
    {
        FeatureFlags.ResetAll();
        BuildContent();
    }

    static string Status()
    {
        if (!string.IsNullOrEmpty(DevActions.LastResult)) return DevActions.LastResult;
        if (DevActions.DangerArmed) return "ARMED: NEXT RUN OPENS THE PORTAL AT DANGER 10";
        if (DevActions.PullArmed) return "ARMED: GRAVITY PULL IN THE NEXT RUN";
        return "OVERRIDES APPLY ONLY IN DEVELOPER MODE";
    }

    // ---- per frame ----

    void Update()
    {
        if (!DeveloperUnlocks.Enabled) { Close(); return; }
        if (StatusText != null && Status() != shownStatus) { shownStatus = Status(); StatusText.text = shownStatus; }
        if (!screenOverridden && (ScreenInfo.Width != screenSize.x || ScreenInfo.Height != screenSize.y || ScreenInfo.SafeArea != safeArea))
        {
            screenSize = new Vector2(ScreenInfo.Width, ScreenInfo.Height);
            safeArea = ScreenInfo.SafeArea;
            ApplyLayout(true);
        }
    }

    void ApplyLayout(bool rebuild)
    {
        var layout = LeaderboardPanel.ComputeLayout(screenSize, safeArea);
        AppliedLayout = layout;
        bool resized = layout.panelSize.x != panelW || layout.panelSize.y != panelH;
        panelW = layout.panelSize.x;
        panelH = layout.panelSize.y;
        scaler.scaleFactor = layout.scale;
        Vector2 screen = new Vector2(Mathf.Max(1f, screenSize.x), Mathf.Max(1f, screenSize.y));
        safeRoot.anchorMin = new Vector2(layout.safe.xMin / screen.x, layout.safe.yMin / screen.y);
        safeRoot.anchorMax = new Vector2(layout.safe.xMax / screen.x, layout.safe.yMax / screen.y);
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        panelRoot.anchoredPosition = LeaderboardPanel.RoomOffset(layout);
        if (rebuild && resized)
        {
            for (int i = panelRoot.childCount - 1; i >= 0; i--)
            {
                var child = panelRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            BuildPanel();
        }
    }
}
