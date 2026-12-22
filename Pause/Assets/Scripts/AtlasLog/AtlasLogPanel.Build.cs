using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The atlas log view, part 2: building the panel's objects (tabs, chips, grid, cards, detail, BACK).
public partial class AtlasLogPanel
{
    // ---------------------------------------------------------------------
    // Building
    // ---------------------------------------------------------------------

    static AtlasLogPanel Build(Font font)
    {
        var canvas = AtlasLogUi.NewOverlayCanvas("AtlasLogPanel", 500, true);
        var view = canvas.gameObject.AddComponent<AtlasLogPanel>();
        view.canvas = canvas;
        view.font = font != null ? font : AtlasLogUi.FindFont();
        view.BuildAll();
        DeveloperUnlocks.Changed -= OnDeveloperModeChanged;
        DeveloperUnlocks.Changed += OnDeveloperModeChanged;
        return view;
    }

    void BuildAll()
    {
        var root = (RectTransform)transform;

        var scrimColor = AtlasLogPalette.Scrim; scrimColor.a = 0f;
        scrim = AtlasLogUi.NewImage("Scrim", root, null, scrimColor);
        AtlasLogUi.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;   // the home screen underneath stays untouchable

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup));
        panelGo.transform.SetParent(root, false);
        panel = (RectTransform)panelGo.transform;
        panelGroup = panelGo.GetComponent<CanvasGroup>();

        var frame = AtlasLogUi.NewImage("Frame", panel, AtlasLogUi.AtlasLogSprite("cx_panel"), Color.white, true);
        frame.raycastTarget = true;
        frame.rectTransform.anchorMin = Vector2.zero;
        frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = new Vector2(-GlowMargin, -GlowMargin);
        frame.rectTransform.offsetMax = new Vector2(GlowMargin, GlowMargin);

        title = AtlasLogUi.NewText("Title", panel, font, "ATLAS LOG", 44, AtlasLogUi.Title, TextAnchor.MiddleLeft);
        AtlasLogUi.AddOutline(title.gameObject, AtlasLogUi.Ink, 3f);
        title.fontStyle = FontStyle.BoldAndItalic;   // style guide: headings lean forward
        var markerImage = AtlasLogUi.NewImage("Marker", panel, AtlasLogUi.AtlasLogSprite("cx_marker"), Color.white);
        markerImage.preserveAspect = true;
        marker = markerImage.rectTransform;
        counter = AtlasLogUi.NewText("Counter", panel, font, "", 20, AtlasLogUi.Accent, TextAnchor.MiddleRight);
        AtlasLogUi.AddOutline(counter.gameObject, AtlasLogUi.Ink, 1.5f);

        divider = AtlasLogUi.NewImage("Divider", panel, AtlasLogUi.AtlasLogSprite("cx_divider"), Color.white);
        divider.preserveAspect = true;

        BuildCollectTab();
        BuildTabs();
        BuildChips();
        BuildGrid();
        ach = new AtlasLogAchievementsView(this, panel, font);
        music = new AtlasLogMusicView(this, panel, font);
        combos = new AtlasLogCombosView(panel, font);
        drones = new AtlasLogDronesView(panel, font);
        combos.onSwitch = ShowDrones;
        drones.onSwitch = ShowAtoms;
        BuildDetail();
        BuildBack();
    }

    // A yellow tab-shaped chip with a label: the collect buttons.
    Image NewCollectButton(string name, Transform parent, int size, int minSize, out Button button, out Text label)
    {
        var frame = AtlasLogUi.NewImage(name, parent, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogHomeButton.BubbleYellow, true);
        frame.raycastTarget = true;
        frame.raycastPadding = new Vector4(-8f, -12f, -8f, -12f);
        button = frame.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = frame;
        label = AtlasLogUi.NewText("Label", frame.rectTransform, font, "", size, AtlasLogUi.Ink, TextAnchor.MiddleCenter);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(label, minSize, size);
        var lrt = label.rectTransform;
        AtlasLogUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(8f, 0f);
        lrt.offsetMax = new Vector2(-8f, 0f);
        frame.gameObject.SetActive(false);
        return frame;
    }

    void BuildCollectTab()
    {
        collectTabFrame = NewCollectButton("CollectTab", panel, 24, 12, out collectTabButton, out collectTabLabel);
        collectTabButton.onClick.AddListener(OnCollectTab);
        collectBarText = AtlasLogUi.NewText("CollectBarText", panel, font, "", 22, AtlasLogUi.Body, TextAnchor.MiddleLeft);
        collectBarText.horizontalOverflow = HorizontalWrapMode.Wrap;
        collectBarText.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(collectBarText, 12, 22);
        collectBarText.gameObject.SetActive(false);
        dustLayer = AtlasLogUi.NewRect("DustFxLayer", panel);
        AtlasLogUi.Stretch(dustLayer);
        dustFx = new AtlasLogDustFx(dustLayer, DockArt.Get("icon_dust"));   // pre-warmed: the finds only re-arm a pooled burst
        dustLayer.SetAsLastSibling();
    }

    void BuildTabs()
    {
        tabsRoot = AtlasLogUi.NewRect("Tabs", panel);
        tabsGroup = tabsRoot.gameObject.AddComponent<CanvasGroup>();
        tabFrames = new Image[TabCount];
        tabLabels = new Text[TabCount];
        tabDots = new Image[TabCount];
        for (int i = 0; i < TabCount; i++)
        {
            int index = i;
            string tabName = TabName(i);
            var tabFrame = AtlasLogUi.NewImage("Tab" + tabName, tabsRoot, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.Idle, true);
            tabFrame.raycastTarget = true;
            // the hit area spans half of every gap around the tab's art
            tabFrame.raycastPadding = new Vector4(-TabGap * .5f, -TabRowGap * .5f, -TabGap * .5f, -TabRowGap * .5f);
            var button = tabFrame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = tabFrame;
            button.onClick.AddListener(() => ShowTab(index));

            var label = AtlasLogUi.NewText("Label", tabFrame.rectTransform, font, tabName, TabLabelSize, Color.white,
                                        TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            OneSizeText.Apply(label, TabLabelMinSize, TabLabelSize);
            var lrt = label.rectTransform;
            AtlasLogUi.Stretch(lrt);
            lrt.offsetMin = new Vector2(2f, 0f);
            lrt.offsetMax = new Vector2(-2f, 0f);

            // NEW dot on the tab's top-right corner: shown until the tab is opened
            tabDots[i] = NewDot(tabFrame.rectTransform, new Vector2(-NewDotInset, -NewDotInset), false);
            tabFrames[i] = tabFrame;
            tabLabels[i] = label;
        }
    }

    void BuildChips()
    {
        chipsRoot = AtlasLogUi.NewRect("Chips", panel);
        chipsGroup = chipsRoot.gameObject.AddComponent<CanvasGroup>();
        chips = new Chip[MaxSections];
        for (int i = 0; i < MaxSections; i++)
        {
            int index = i;
            var chip = new Chip();
            chip.frame = AtlasLogUi.NewImage("Chip" + i, chipsRoot, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.Idle, true);
            chip.frame.raycastTarget = true;
            chip.rt = chip.frame.rectTransform;
            chip.button = chip.frame.gameObject.AddComponent<Button>();
            chip.button.transition = Selectable.Transition.None;
            chip.button.targetGraphic = chip.frame;
            chip.button.onClick.AddListener(() => JumpToSection(index));
            chip.label = AtlasLogUi.NewText("Label", chip.rt, font, "", 18, Color.white, TextAnchor.MiddleCenter);
            chip.label.horizontalOverflow = HorizontalWrapMode.Wrap;
            chip.label.verticalOverflow = VerticalWrapMode.Truncate;
            OneSizeText.Apply(chip.label, 11, 18);
            var lrt = chip.label.rectTransform;
            AtlasLogUi.Stretch(lrt);
            lrt.offsetMin = new Vector2(2f, 0f);
            lrt.offsetMax = new Vector2(-2f, 0f);
            chips[i] = chip;
        }
    }

    // A flat cel header bar: the chamfered tab plate filled with the
    // section's accent, ink type leaning forward, counter on the right.
    SectionBar BuildSectionBar(string name, Transform parent, bool blocksTouches)
    {
        var bar = new SectionBar();
        bar.frame = AtlasLogUi.NewImage(name, parent, AtlasLogUi.AtlasLogSprite("cx_tab"), Color.white, true);
        bar.frame.raycastTarget = blocksTouches;
        bar.rt = bar.frame.rectTransform;
        bar.label = AtlasLogUi.NewText("Label", bar.rt, font, "", 26, AtlasLogUi.Ink, TextAnchor.MiddleLeft);
        bar.label.fontStyle = FontStyle.BoldAndItalic;
        bar.label.horizontalOverflow = HorizontalWrapMode.Wrap;
        bar.label.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(bar.label, 14, 26);
        var lrt = bar.label.rectTransform;
        AtlasLogUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(28f, 0f);
        lrt.offsetMax = new Vector2(-124f, 0f);
        bar.counter = AtlasLogUi.NewText("Counter", bar.rt, font, "", 22, AtlasLogUi.Ink, TextAnchor.MiddleRight);
        var crt = bar.counter.rectTransform;
        crt.anchorMin = new Vector2(1f, 0f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, .5f);
        crt.anchoredPosition = new Vector2(-28f, 0f);
        crt.sizeDelta = new Vector2(96f, 0f);
        return bar;
    }

    static void PaintBar(SectionBar bar, Section s)
    {
        bar.frame.color = s.color;
        bar.label.text = s.label;
        bar.counter.text = s.counter;
    }

    void BuildGrid()
    {
        var go = new GameObject("Grid", typeof(RectTransform), typeof(CanvasGroup), typeof(ScrollRect));
        go.transform.SetParent(panel, false);
        grid = (RectTransform)go.transform;
        gridGroup = go.GetComponent<CanvasGroup>();

        viewport = AtlasLogUi.NewRect("Viewport", grid);
        AtlasLogUi.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        // Invisible, but gives drags that start between cards something to hit.
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        content = AtlasLogUi.NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        content.anchoredPosition = Vector2.zero;

        scroll = go.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.inertia = true;
        scroll.scrollSensitivity = 30f;
        scroll.onValueChanged.AddListener(OnScrolled);

        int most = 0;
        foreach (var c in Tabs)
        {
            int total = AtlasLog.CapacityIn(c);
            most = Mathf.Max(most, total);
        }
        cards = new Card[most];
        for (int i = 0; i < most; i++) cards[i] = BuildCard(i);

        headers = new SectionBar[MaxSections];
        for (int i = 0; i < MaxSections; i++) headers[i] = BuildSectionBar("Section" + i, content, false);
        // Pinned copy of the current section's header, drawn over the list
        // (inside the viewport's clip). It takes touches so a tap on it never
        // opens the card hidden underneath; drags still reach the ScrollRect.
        sticky = BuildSectionBar("StickyHeader", viewport, true);
        var srt = sticky.rt;
        srt.anchorMin = new Vector2(0f, 1f);
        srt.anchorMax = new Vector2(1f, 1f);
        srt.pivot = new Vector2(.5f, 1f);
        srt.offsetMin = new Vector2(GridInset, -SectionHeaderHeight);
        srt.offsetMax = new Vector2(-GridInset, 0f);
        sticky.rt.gameObject.SetActive(false);
    }

    Card BuildCard(int index)
    {
        var card = new Card();
        card.frame = AtlasLogUi.NewImage("Card" + index, content, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        card.frame.raycastTarget = true;
        card.rt = card.frame.rectTransform;
        card.button = card.frame.gameObject.AddComponent<Button>();
        card.button.targetGraphic = card.frame;
        var colors = card.button.colors;
        colors.pressedColor = AtlasLogUi.Select;
        colors.highlightedColor = Color.white;
        colors.fadeDuration = .08f;
        card.button.colors = colors;
        card.button.onClick.AddListener(() => OnCardClicked(index));
        card.edge = AtlasLogUi.NewImage("Edge", card.rt, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(card.edge.rectTransform);

        // Art sits inside a holder that can become a round mask (worlds).
        card.mask = AtlasLogUi.NewImage("ArtBox", card.rt, AtlasLogUi.AtlasLogSprite("cx_circle"), Color.white);
        card.artBox = card.mask.rectTransform;
        card.maskComp = card.mask.gameObject.AddComponent<Mask>();
        card.maskComp.showMaskGraphic = false;
        AtlasLogUi.Isolate(card.mask.gameObject);
        card.art = AtlasLogUi.NewImage("Art", card.artBox, null, Color.white);
        card.art.preserveAspect = true;
        AtlasLogUi.Stretch(card.art.rectTransform);
        card.anim = AtlasLogAnimator.On(card.art);

        card.name = AtlasLogUi.NewText("Name", card.rt, font, "", 18, AtlasLogUi.Body, TextAnchor.MiddleCenter, true);
        card.name.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(card.name, 11, 18);
        AtlasLogUi.AddOutline(card.name.gameObject, AtlasLogUi.Ink, 1.5f);

        card.lockIcon = AtlasLogUi.NewImage("Lock", card.rt, AtlasLogUi.AtlasLogSprite("cx_lock"), AtlasLogUi.LockTint);
        card.lockIcon.preserveAspect = true;
        AtlasLogUi.Isolate(card.lockIcon.gameObject);   // a sub-canvas draws over its parent: keep the lock above the art
        card.newDot = NewDot(card.rt, new Vector2(-NewDotInset, -NewDotInset), true);
        return card;
    }

    // The restrained amber pixel dot of the home bubble, no number: takes no touches, no animation.
    // 17 units (about 35% under the first 26), snapped to a whole multiple of the 13 px art; sits fully inside its
    // card / tab, NewDotInset from the top and right edges.
    public const float NewDotSize = 17f, NewDotInset = 6f;
    public float DotUnits() { return AtlasLogHomeButton.SnapToArt(this, NewDotSize); }
    internal static Image NewDot(RectTransform parent, Vector2 inset, bool above)
    {
        var dot = AtlasLogUi.NewImage("NewDot", parent, AtlasLogHomeButton.BadgeSprite(), Color.white);
        dot.raycastTarget = false;
        var rt = dot.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = inset;
        rt.sizeDelta = new Vector2(NewDotSize, NewDotSize);
        if (above) AtlasLogUi.Isolate(dot.gameObject);   // a sub-canvas draws over its parent: keep the dot above the art
        dot.gameObject.SetActive(false);
        return dot;
    }

    public Image CardNewDot(int i) { return cards[i].newDot; }
    public Image TabNewDot(int i) { return tabDots[i]; }

    // The yellow dots follow the SAVED reward state, so they persist until the reward is collected (opening a tab or
    // an entry never clears them): a card while its unlock reward is waiting, a category tab while it has any, the
    // ACHIEVEMENTS tab while anything is claimable.
    void PaintNewDots()
    {
        if (cards == null || tabDots == null) return;
        for (int i = 0; i < cards.Length; i++)
            cards[i].newDot.gameObject.SetActive(i < shownCount && cards[i].entry != null && AtlasLog.IsRewardPending(cards[i].entry));
        for (int i = 0; i < TabCount; i++)
            tabDots[i].gameObject.SetActive(TabHasReward(i));
        if (musicOpen) music.PaintDots();
        else if (combosOpen) combos.PaintDots();   // (also under the DRONES page: its COLLECT ALL pays the combos too)
        PaintCollect();
    }

    public static bool TabHasReward(int i)
    {
        return i == MusicTab ? AtlasLog.PendingMusicCount > 0 : i == CombosTab ? FusionDiscoveryStore.HasUnseen || DroneDiscoveryStore.HasUnseen || AtlasLog.PendingComboCount > 0 : i == AchievementsTab ? AchievementStore.ClaimableCount > 0 : AtlasLog.PendingIn(AtlasLogPanel.CategoryOfTab(i)) > 0;
    }

    void BuildDetail()
    {
        var go = new GameObject("Detail", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(panel, false);
        detail = (RectTransform)go.transform;
        detailGroup = go.GetComponent<CanvasGroup>();
        infoRoot = AtlasLogUi.NewRect("Info", detail);
        AtlasLogUi.Stretch(infoRoot);

        detailFrame = AtlasLogUi.NewImage("ArtFrame", infoRoot, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        detailFrameEdge = AtlasLogUi.NewImage("Edge", detailFrame.rectTransform, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(detailFrameEdge.rectTransform);
        detailMask = AtlasLogUi.NewImage("ArtBox", detailFrame.rectTransform, AtlasLogUi.AtlasLogSprite("cx_circle"), Color.white);
        detailArtBox = detailMask.rectTransform;
        detailMaskComp = detailMask.gameObject.AddComponent<Mask>();
        detailMaskComp.showMaskGraphic = false;
        AtlasLogUi.Isolate(detailMask.gameObject);
        detailArt = AtlasLogUi.NewImage("Art", detailArtBox, null, Color.white);
        detailArt.preserveAspect = true;
        AtlasLogUi.Stretch(detailArt.rectTransform);
        detailAnim = AtlasLogAnimator.On(detailArt);
        detailMask.raycastTarget = true;   // the art box takes the triple tap (a Mask draws nothing of it)
        detailMask.gameObject.AddComponent<AtlasLogArtTap>().panel = this;
        // The art box is its own sub-canvas (AtlasLogUi.Isolate): graphics on a
        // nested canvas are only seen by a GraphicRaycaster ON that canvas, so
        // without this the box swallowed nothing and received nothing.
        detailMask.gameObject.AddComponent<GraphicRaycaster>();
        detailFrame.raycastTarget = true;  // ... and so does the whole frame around it (a fat finger's margin)
        detailFrame.gameObject.AddComponent<AtlasLogArtTap>().panel = this;

        detailIndex = AtlasLogUi.NewText("Index", infoRoot, font, "", 16, AtlasLogUi.Muted, TextAnchor.UpperRight);

        detailName = AtlasLogUi.NewText("Name", infoRoot, font, "", 40, AtlasLogUi.Title, TextAnchor.MiddleCenter, true);
        detailName.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(detailName, 22, 40);
        AtlasLogUi.AddOutline(detailName.gameObject, AtlasLogUi.Ink, 3f);
        detailName.fontStyle = FontStyle.BoldAndItalic;

        detailPill = AtlasLogUi.NewImage("Category", infoRoot, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.Accent, true);
        collectDetailFrame = NewCollectButton("CollectEntry", infoRoot, 26, 12, out collectDetailButton, out collectDetailLabel);
        collectDetailButton.onClick.AddListener(OnCollectDetail);
        watchFrame = NewCollectButton("WatchReplay", infoRoot, 24, 12, out watchButton, out watchLabel);
        watchFrame.color = AtlasLogUi.SelectFill;
        watchLabel.color = AtlasLogUi.Body;
        watchLabel.text = WatchLabel;
        watchButton.onClick.AddListener(() => OpenReplay());
        detailPillLabel = AtlasLogUi.NewText("Label", detailPill.rectTransform, font, "", 18, AtlasLogUi.Ink,
                                          TextAnchor.MiddleCenter);
        AtlasLogUi.Stretch(detailPillLabel.rectTransform);

        detailSubtitle = AtlasLogUi.NewText("Subtitle", infoRoot, font, "", 20, AtlasLogUi.Title, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(detailSubtitle.gameObject, AtlasLogUi.Ink, 1.5f);

        detailLoreCard = AtlasLogUi.NewImage("LoreCard", infoRoot, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        detailLoreEdge = AtlasLogUi.NewImage("Edge", detailLoreCard.rectTransform, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(detailLoreEdge.rectTransform);
        detailLore = AtlasLogUi.NewText("Lore", detailLoreCard.rectTransform, font, "", 26, AtlasLogUi.Body,
                                     TextAnchor.UpperLeft, true);
        detailLore.fontStyle = FontStyle.Normal;
        detailLore.lineSpacing = 1.15f;
        detailLore.verticalOverflow = VerticalWrapMode.Truncate;
        // min 15 = AtlasLogUi.TextUnits: the smallest type that still clears 7 dp on the floor scale
        OneSizeText.Apply(detailLore, 15, LoreMaxSize);
        var lrt = detailLore.rectTransform;
        AtlasLogUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(LoreLeft, LoreBottom);
        lrt.offsetMax = new Vector2(-34f, -20f);
        loreMarks = detailLore.gameObject.AddComponent<AtlasLogBulletMarks>();
        loreMarks.Prepare();
        BuildTally();
    
        // the sub-tab row (INFO | BACKDROPS) and the world's backdrop gallery under it
        subFrames = new Image[2];
        subLabels = new Text[2];
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            string name = i == DetailTabInfo ? InfoLabel : BackdropsLabel;
            var f = AtlasLogUi.NewImage("SubTab" + name, detail, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.Idle, true);
            f.raycastTarget = true;
            f.raycastPadding = new Vector4(-SubTabSplit * .5f, -SubTabGap * .5f, -SubTabSplit * .5f, -SubTabGap * .5f);
            var button = f.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = f;
            button.onClick.AddListener(() => SelectDetailTab(index));
            var label = AtlasLogUi.NewText("Label", f.rectTransform, font, name, TabLabelSize, Color.white, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            OneSizeText.Apply(label, TabLabelMinSize, TabLabelSize);
            var srt = label.rectTransform;
            AtlasLogUi.Stretch(srt);
            srt.offsetMin = new Vector2(6f, 0f);
            srt.offsetMax = new Vector2(-6f, 0f);
            subFrames[i] = f;
            subLabels[i] = label;
        }
        backdrops = new AtlasLogBackdropsView(this, detail, font);
    }

    // BACK: the shared BackButton (top-left of the safe area, as on every page); it fades with the panel (ApplyFrame).
    void BuildBack()
    {
        backButton = global::BackButton.Create(transform, font);
    }
}
