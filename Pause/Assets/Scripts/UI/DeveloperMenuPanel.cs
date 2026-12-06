using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The DEVELOPER page (developer mode only), opened from the Options screen's DEVELOPER MENU row (DeveloperOptions).
// Every developer control lives here, grouped, top to bottom:
//
//   RUN              START < WORLD > (DeveloperUnlocks.SelectWorld: < and > step, the name steps forward too),
//                    BOSS RUSH (BossDev: OFF / ON / FINAL), FUSION TEST (FusionTestMode: cycles the combos),
//                    DESCENT RUSH (DescentDev: OFF / ON / LOOP)
//   ECONOMY          +1000 STARDUST, WIPE DUST & COLLECTION (two taps: DeveloperDustTools)
//   SAVE & SEASON    SIMULATE SEASON 2 (Season2Migration.Simulate, its refund shown)
//   ADS & UPDATES    UPDATE CHECK (ForceUpdate.DebugKey: REAL / CHIP / CARD), AD TEST SUITE (AdManager.LaunchTestSuite;
//                    NOT AVAILABLE where the build has none)
//   FEATURE FLAGS    opens FeatureFlagsPanel over this page: every runtime switch, and the DEV ACTIONS
//                    (JUMP TO PORTAL DANGER 10, START GRAVITY PULL NOW: DevActions)
//
// Built at runtime on its own overlay canvas the way FeatureFlagsPanel is (the Leaderboard Settings modal's look and
// LeaderboardPanel.ComputeLayout: never under UiScale's floor, so every control is a real touch target on a small
// phone, and the list scrolls). All type is 16 units or more. BACK is the shared top-left BackButton; Android Back closes
// the page (BackNavigator). It refuses to open, and closes itself, while developer mode is off, so nothing here is
// reachable in a build without developer mode (DeveloperUnlocks.Enabled is false wherever Available is).
public class DeveloperMenuPanel : MonoBehaviour
{
    public const string Title = "DEVELOPER";
    public const string RunHeading = "RUN", EconomyHeading = "ECONOMY", SaveHeading = "SAVE & SEASON",
                        AdsHeading = "ADS & UPDATES", FlagsHeading = "FEATURE FLAGS";
    public static readonly string[] Sections = { RunHeading, EconomyHeading, SaveHeading, AdsHeading, FlagsHeading };

    // The controls, by their object names (tests and the still sheet find them by these).
    public const string WorldRowName = "DeveloperStartWorld", PrevWorldName = "PrevWorld", NextWorldName = "NextWorld", WorldNameName = "WorldName";
    public const string BossRushName = "DeveloperBossRush", FusionName = "DeveloperFusionTest", DescentName = "DeveloperDescentRush";
    public const string AddDustName = "DeveloperAddDust", WipeName = "DeveloperWipeDust", SeasonName = "DeveloperSeason2";
    public const string UpdateName = "DeveloperUpdateCheck", AdSuiteName = "DeveloperAdTestSuite", FeatureFlagsName = "DeveloperFeatureFlags";
    public static readonly string[] ControlNames =
    {
        PrevWorldName, WorldNameName, NextWorldName, BossRushName, FusionName, DescentName,
        AddDustName, WipeName, SeasonName, UpdateName, AdSuiteName, FeatureFlagsName,
    };

    public const string AdSuiteCaption = "AD TEST SUITE", AdSuiteMissing = "AD TEST SUITE  NOT AVAILABLE";
    public const string FeatureFlagsCaption = "FEATURE FLAGS", FeatureFlagsNote = "AND THE DEV ACTIONS: PORTAL DANGER 10, GRAVITY PULL";
    public const string AddDustCaption = "+1000 STARDUST", SeasonCaption = "SIMULATE SEASON 2";
    public const string WipeCaption = "WIPE DUST & COLLECTION", WipeArmedCaption = "TAP AGAIN TO WIPE", WipedCaption = "WIPED";
    public const float FeedbackSeconds = 1.6f;

    // A control is ButtonH tall: a 100-unit target (LeaderboardPanel.MinTapUnits), Gap apart (no two overlap).
    public const float ButtonH = 100f, HeadingH = 44f, Gap = 10f, NoteH = 44f, StepW = 110f;
    const float TitleTop = 46f, TitleSideInset = 56f, ContentTop = 170f, BottomGap = 14f;

    public static DeveloperMenuPanel Current { get; private set; }
    public static bool IsOpen { get { return Current != null; } }

    // ---- what the tests read ----
    public readonly Dictionary<string, Button> Controls = new Dictionary<string, Button>();
    public readonly Dictionary<string, Text> Labels = new Dictionary<string, Text>();
    public bool Scrolls { get { return scroll != null && scroll.enabled; } }
    public RectTransform PanelRoot { get { return panelRoot; } }
    public RectTransform Viewport { get { return viewport; } }
    public ScrollRect Scroll { get { return scroll; } }
    public LeaderboardPanel.Layout AppliedLayout { get; private set; }
    public string LabelOf(string control) { Text t; return Labels.TryGetValue(control, out t) && t != null ? t.text : null; }

    Font font;
    CanvasScaler scaler;
    RectTransform safeRoot, panelRoot, viewport, content;
    ScrollRect scroll;
    float panelW = LeaderboardPanel.DesignWidth, panelH = LeaderboardPanel.DesignHeight, viewH;
    bool screenOverridden;
    Vector2 screenSize;
    Rect safeArea;

    // the status labels' timers (unscaled time; -1 = idle)
    float wipeArmedAt = -1f, dustUntil = -1f, wipedUntil = -1f, seasonUntil = -1f, adSuiteUntil = -1f;
    string dustFeedback, seasonFeedback, adSuiteFeedback;

    float Inner { get { return panelW - (LeaderboardPanel.DesignWidth - 640f); } }

    public static DeveloperMenuPanel Open(Font font = null)
    {
        return Open(font, new Vector2(ScreenInfo.Width, ScreenInfo.Height), ScreenInfo.SafeArea, false);
    }

    // Tests pass an explicit screen and safe area. Null outside developer mode.
    public static DeveloperMenuPanel Open(Font font, Vector2 screen, Rect safe, bool overrideScreen = true)
    {
        Close();
        if (!DeveloperUnlocks.Enabled) return null;
        var go = new GameObject("~DeveloperMenu", typeof(RectTransform));
        var panel = go.AddComponent<DeveloperMenuPanel>();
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
        FeatureFlagsPanel.Close();   // opened from here: it goes with the page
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
        canvas.sortingOrder = 490;   // under FeatureFlagsPanel (500), which opens over this page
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
        BackButton.Create(transform, font != null ? font : CodexUi.FindFont());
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

    // The page, top to bottom (built once per layout; a tap only changes the labels: Refresh).
    void BuildContent()
    {
        Controls.Clear();
        Labels.Clear();
        float w = Inner, y = 0f;

        Heading(ref y, "Section_Run", RunHeading);
        var worldRow = LeaderboardPanel.Place(content, WorldRowName, 0f, y, w, ButtonH);
        AddButton(worldRow, PrevWorldName, -(w - StepW) * .5f, 0f, StepW, "<", () => Step(-1));
        AddButton(worldRow, WorldNameName, 0f, 0f, w - 2f * (StepW + Gap), "", () => Step(1));
        AddButton(worldRow, NextWorldName, (w - StepW) * .5f, 0f, StepW, ">", () => Step(1));
        y += ButtonH + Gap;
        Row(ref y, BossRushName, ToggleBossRush);
        Row(ref y, FusionName, StepFusion);
        Row(ref y, DescentName, ToggleDescentRush);

        Heading(ref y, "Section_Economy", EconomyHeading);
        Row(ref y, AddDustName, AddDust);
        Row(ref y, WipeName, WipeDust);

        Heading(ref y, "Section_Save", SaveHeading);
        Row(ref y, SeasonName, SimulateSeason);

        Heading(ref y, "Section_Ads", AdsHeading);
        Row(ref y, UpdateName, StepUpdateCheck);
        Row(ref y, AdSuiteName, LaunchAdTestSuite);

        Heading(ref y, "Section_Flags", FlagsHeading);
        Row(ref y, FeatureFlagsName, OpenFeatureFlags);
        var noteRect = LeaderboardPanel.Place(content, "FeatureFlagsNote", 0f, y - Gap * .5f, w, NoteH);
        var note = LeaderboardPanel.LabelWith(font, noteRect, FeatureFlagsNote, 18, AkiraPalette.Muted, TextAnchor.MiddleCenter, 0f, 16);
        note.horizontalOverflow = HorizontalWrapMode.Wrap;
        y += NoteH + Gap;

        content.sizeDelta = new Vector2(0f, y);
        float foot = y - Gap;
        bool scrolls = foot > viewH + BottomGap + .5f;
        float h = scrolls ? viewH : Mathf.Max(viewH, foot);
        viewport.sizeDelta = new Vector2(viewport.sizeDelta.x, h);
        viewport.anchoredPosition = new Vector2(viewport.anchoredPosition.x, -ContentTop - h * .5f);
        scroll.enabled = scrolls;
        viewport.GetComponent<Image>().raycastTarget = scrolls;
        content.anchoredPosition = Vector2.zero;
        Refresh();
    }

    void Heading(ref float y, string name, string text)
    {
        if (y > 0f) y += 6f;
        var rt = LeaderboardPanel.Place(content, name, 0f, y, Inner, HeadingH);
        var t = LeaderboardPanel.LabelWith(font, rt, text, 24, AkiraPalette.Amber, TextAnchor.LowerLeft, 2f, 16);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        y += HeadingH + Gap * .5f;
    }

    void Row(ref float y, string name, UnityEngine.Events.UnityAction onClick)
    {
        AddButton(content, name, 0f, y, Inner, "", onClick);
        y += ButtonH + Gap;
    }

    Button AddButton(RectTransform parent, string name, float x, float top, float w, string caption, UnityEngine.Events.UnityAction onClick)
    {
        var b = LeaderboardPanel.ButtonWith(font, parent, name, x, top, w, ButtonH, caption, AkiraPalette.Amber, onClick, false);
        var label = b.GetComponentInChildren<Text>(true);
        if (label != null) OneSizeText.Apply(label, 16, 30);
        Controls[name] = b;
        Labels[name] = label;
        return b;
    }

    void Set(string control, string text)
    {
        Text t;
        if (Labels.TryGetValue(control, out t) && t != null && t.text != text) t.text = text;
    }

    // Every label from the state it shows.
    public void Refresh()
    {
        Set(WorldNameName, "START  " + WorldManager.Worlds[DeveloperUnlocks.SelectedWorld].displayName.ToUpperInvariant());
        Set(BossRushName, BossDev.RushLabel(BossDev.RushMode));
        Set(FusionName, FusionTestMode.Label(FusionTestMode.Selected));
        Set(DescentName, DescentDev.RushLabel(DescentDev.RushMode));
        Set(AddDustName, dustFeedback ?? AddDustCaption);
        Set(WipeName, wipedUntil >= 0f ? WipedCaption : wipeArmedAt >= 0f ? WipeArmedCaption : WipeCaption);
        Set(SeasonName, seasonFeedback ?? SeasonCaption);
        Set(UpdateName, ForceUpdate.DebugLabel(ForceUpdate.DebugOverride));
        Set(AdSuiteName, adSuiteFeedback ?? AdSuiteCaption);
        Set(FeatureFlagsName, FeatureFlagsCaption);
    }

    // ---- actions (each refuses outside developer mode: the page closes) ----

    bool Live()
    {
        if (DeveloperUnlocks.Enabled) return true;
        Close();
        return false;
    }

    void Step(int direction)
    {
        if (!Live()) return;
        int count = WorldManager.Worlds.Length;
        DeveloperUnlocks.SelectWorld((DeveloperUnlocks.SelectedWorld + direction + count) % count);
        Refresh();
    }

    void ToggleBossRush()
    {
        if (!Live()) return;
        // OFF -> ON -> FINAL (straight to the final boss and its choice) -> OFF.
        BossDev.SetRushMode(BossDev.NextRushMode(BossDev.RushMode));
        Refresh();
    }

    void StepFusion()
    {
        if (!Live()) return;
        FusionTestMode.Step();
        Refresh();
    }

    void ToggleDescentRush()
    {
        if (!Live()) return;
        // OFF -> ON -> LOOP (the pass replays) -> OFF.
        DescentDev.SetRushMode(DescentDev.NextRushMode(DescentDev.RushMode));
        Refresh();
    }

    void AddDust()
    {
        if (!Live()) return;
        float balance = DeveloperDustTools.AddDust();
        if (balance < 0f) { Refresh(); return; }
        dustFeedback = "+1000  =  " + Mathf.FloorToInt(balance).ToString("N0");
        dustUntil = Time.unscaledTime + FeedbackSeconds;
        Refresh();
    }

    void WipeDust()
    {
        if (!Live()) return;
        float armed = wipeArmedAt;
        if (DeveloperDustTools.Confirm(ref armed, Time.unscaledTime))
        {
            wipeArmedAt = -1f;
            if (DeveloperDustTools.Wipe()) wipedUntil = Time.unscaledTime + FeedbackSeconds;
        }
        else wipeArmedAt = armed;
        Refresh();
    }

    void SimulateSeason()
    {
        if (!Live()) return;
        long refund = Season2Migration.Simulate();
        seasonFeedback = refund < 0 ? null : "SIMULATED  +" + refund.ToString("N0");
        seasonUntil = Time.unscaledTime + FeedbackSeconds;
        Refresh();
    }

    void StepUpdateCheck()
    {
        if (!Live()) return;
        ForceUpdate.SetDebugOverride(ForceUpdate.NextDebug(ForceUpdate.DebugOverride));
        Refresh();
    }

    void LaunchAdTestSuite()
    {
        if (!Live()) return;
        if (!AdManager.LaunchTestSuite())
        {
            adSuiteFeedback = AdSuiteMissing;
            adSuiteUntil = Time.unscaledTime + FeedbackSeconds;
        }
        Refresh();
    }

    void OpenFeatureFlags()
    {
        if (!Live()) return;
        FeatureFlagsPanel.Open(font);
    }

    // ---- per frame ----

    void Update()
    {
        if (!DeveloperUnlocks.Enabled) { Close(); return; }
        Tick(Time.unscaledTime);
        if (!screenOverridden && (ScreenInfo.Width != screenSize.x || ScreenInfo.Height != screenSize.y || ScreenInfo.SafeArea != safeArea))
        {
            screenSize = new Vector2(ScreenInfo.Width, ScreenInfo.Height);
            safeArea = ScreenInfo.SafeArea;
            ApplyLayout(true);
        }
    }

    // The status labels fall back to their captions when their time is up (tests pass the clock).
    public void Tick(float now)
    {
        bool changed = false;
        if (dustUntil >= 0f && now >= dustUntil) { dustUntil = -1f; dustFeedback = null; changed = true; }
        if (wipedUntil >= 0f && now >= wipedUntil) { wipedUntil = -1f; changed = true; }
        if (wipeArmedAt >= 0f && now - wipeArmedAt > DeveloperDustTools.ConfirmSeconds) { wipeArmedAt = -1f; changed = true; }
        if (seasonUntil >= 0f && now >= seasonUntil) { seasonUntil = -1f; seasonFeedback = null; changed = true; }
        if (adSuiteUntil >= 0f && now >= adSuiteUntil) { adSuiteUntil = -1f; adSuiteFeedback = null; changed = true; }
        if (changed) Refresh();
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
