using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The codex view, part 2: building the panel's objects (tabs, chips, grid, cards, detail, BACK).
public partial class CodexPanel
{
    // ---------------------------------------------------------------------
    // Building
    // ---------------------------------------------------------------------

    static CodexPanel Build(Font font)
    {
        var canvas = CodexUi.NewOverlayCanvas("CodexPanel", 500, true);
        var view = canvas.gameObject.AddComponent<CodexPanel>();
        view.canvas = canvas;
        view.font = font != null ? font : CodexUi.FindFont();
        view.BuildAll();
        DeveloperUnlocks.Changed -= OnDeveloperModeChanged;
        DeveloperUnlocks.Changed += OnDeveloperModeChanged;
        return view;
    }

    void BuildAll()
    {
        var root = (RectTransform)transform;

        var scrimColor = CodexPalette.Scrim; scrimColor.a = 0f;
        scrim = CodexUi.NewImage("Scrim", root, null, scrimColor);
        CodexUi.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;   // the home screen underneath stays untouchable

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup));
        panelGo.transform.SetParent(root, false);
        panel = (RectTransform)panelGo.transform;
        panelGroup = panelGo.GetComponent<CanvasGroup>();

        var frame = CodexUi.NewImage("Frame", panel, CodexUi.CodexSprite("cx_panel"), Color.white, true);
        frame.raycastTarget = true;
        frame.rectTransform.anchorMin = Vector2.zero;
        frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = new Vector2(-GlowMargin, -GlowMargin);
        frame.rectTransform.offsetMax = new Vector2(GlowMargin, GlowMargin);

        title = CodexUi.NewText("Title", panel, font, "CODEX", 44, CodexUi.Title, TextAnchor.MiddleLeft);
        CodexUi.AddOutline(title.gameObject, CodexUi.Ink, 3f);
        title.fontStyle = FontStyle.BoldAndItalic;   // style guide: headings lean forward
        var markerImage = CodexUi.NewImage("Marker", panel, CodexUi.CodexSprite("cx_marker"), Color.white);
        markerImage.preserveAspect = true;
        marker = markerImage.rectTransform;
        counter = CodexUi.NewText("Counter", panel, font, "", 20, CodexUi.Accent, TextAnchor.MiddleRight);
        CodexUi.AddOutline(counter.gameObject, CodexUi.Ink, 1.5f);

        divider = CodexUi.NewImage("Divider", panel, CodexUi.CodexSprite("cx_divider"), Color.white);
        divider.preserveAspect = true;

        BuildCollectTab();
        BuildTabs();
        BuildChips();
        BuildGrid();
        ach = new CodexAchievementsView(this, panel, font);
        music = new CodexMusicView(this, panel, font);
        combos = new CodexCombosView(panel, font);
        BuildDetail();
        BuildBack();
    }

    // A yellow tab-shaped chip with a label: the collect buttons.
    Image NewCollectButton(string name, Transform parent, int size, int minSize, out Button button, out Text label)
    {
        var frame = CodexUi.NewImage(name, parent, CodexUi.CodexSprite("cx_tab"), CodexHomeButton.BubbleYellow, true);
        frame.raycastTarget = true;
        frame.raycastPadding = new Vector4(-8f, -12f, -8f, -12f);
        button = frame.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = frame;
        label = CodexUi.NewText("Label", frame.rectTransform, font, "", size, CodexUi.Ink, TextAnchor.MiddleCenter);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = minSize;
        label.resizeTextMaxSize = size;
        var lrt = label.rectTransform;
        CodexUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(8f, 0f);
        lrt.offsetMax = new Vector2(-8f, 0f);
        frame.gameObject.SetActive(false);
        return frame;
    }

    void BuildCollectTab()
    {
        collectTabFrame = NewCollectButton("CollectTab", panel, 24, 12, out collectTabButton, out collectTabLabel);
        collectTabButton.onClick.AddListener(OnCollectTab);
        collectBarText = CodexUi.NewText("CollectBarText", panel, font, "", 22, CodexUi.Body, TextAnchor.MiddleLeft);
        collectBarText.horizontalOverflow = HorizontalWrapMode.Wrap;
        collectBarText.verticalOverflow = VerticalWrapMode.Truncate;
        collectBarText.resizeTextForBestFit = true;
        collectBarText.resizeTextMinSize = 12;
        collectBarText.resizeTextMaxSize = 22;
        collectBarText.gameObject.SetActive(false);
        dustLayer = CodexUi.NewRect("DustFxLayer", panel);
        CodexUi.Stretch(dustLayer);
        dustFx = new CodexDustFx(dustLayer, DockArt.Get("icon_dust"));   // pre-warmed: the finds only re-arm a pooled burst
        dustLayer.SetAsLastSibling();
    }

    void BuildTabs()
    {
        tabsRoot = CodexUi.NewRect("Tabs", panel);
        tabsGroup = tabsRoot.gameObject.AddComponent<CanvasGroup>();
        tabFrames = new Image[TabCount];
        tabLabels = new Text[TabCount];
        tabDots = new Image[TabCount];
        for (int i = 0; i < TabCount; i++)
        {
            int index = i;
            string tabName = TabName(i);
            var tabFrame = CodexUi.NewImage("Tab" + tabName, tabsRoot, CodexUi.CodexSprite("cx_tab"), CodexUi.Idle, true);
            tabFrame.raycastTarget = true;
            // the hit area spans half of every gap around the tab's art
            tabFrame.raycastPadding = new Vector4(-TabGap * .5f, -TabRowGap * .5f, -TabGap * .5f, -TabRowGap * .5f);
            var button = tabFrame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = tabFrame;
            button.onClick.AddListener(() => ShowTab(index));

            var label = CodexUi.NewText("Label", tabFrame.rectTransform, font, tabName, TabLabelSize, Color.white,
                                        TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = TabLabelMinSize;
            label.resizeTextMaxSize = TabLabelSize;
            var lrt = label.rectTransform;
            CodexUi.Stretch(lrt);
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
        chipsRoot = CodexUi.NewRect("Chips", panel);
        chipsGroup = chipsRoot.gameObject.AddComponent<CanvasGroup>();
        chips = new Chip[MaxSections];
        for (int i = 0; i < MaxSections; i++)
        {
            int index = i;
            var chip = new Chip();
            chip.frame = CodexUi.NewImage("Chip" + i, chipsRoot, CodexUi.CodexSprite("cx_tab"), CodexUi.Idle, true);
            chip.frame.raycastTarget = true;
            chip.rt = chip.frame.rectTransform;
            chip.button = chip.frame.gameObject.AddComponent<Button>();
            chip.button.transition = Selectable.Transition.None;
            chip.button.targetGraphic = chip.frame;
            chip.button.onClick.AddListener(() => JumpToSection(index));
            chip.label = CodexUi.NewText("Label", chip.rt, font, "", 18, Color.white, TextAnchor.MiddleCenter);
            chip.label.horizontalOverflow = HorizontalWrapMode.Wrap;
            chip.label.verticalOverflow = VerticalWrapMode.Truncate;
            chip.label.resizeTextForBestFit = true;
            chip.label.resizeTextMinSize = 11;
            chip.label.resizeTextMaxSize = 18;
            var lrt = chip.label.rectTransform;
            CodexUi.Stretch(lrt);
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
        bar.frame = CodexUi.NewImage(name, parent, CodexUi.CodexSprite("cx_tab"), Color.white, true);
        bar.frame.raycastTarget = blocksTouches;
        bar.rt = bar.frame.rectTransform;
        bar.label = CodexUi.NewText("Label", bar.rt, font, "", 26, CodexUi.Ink, TextAnchor.MiddleLeft);
        bar.label.fontStyle = FontStyle.BoldAndItalic;
        bar.label.horizontalOverflow = HorizontalWrapMode.Wrap;
        bar.label.verticalOverflow = VerticalWrapMode.Truncate;
        bar.label.resizeTextForBestFit = true;
        bar.label.resizeTextMinSize = 14;
        bar.label.resizeTextMaxSize = 26;
        var lrt = bar.label.rectTransform;
        CodexUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(28f, 0f);
        lrt.offsetMax = new Vector2(-124f, 0f);
        bar.counter = CodexUi.NewText("Counter", bar.rt, font, "", 22, CodexUi.Ink, TextAnchor.MiddleRight);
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

        viewport = CodexUi.NewRect("Viewport", grid);
        CodexUi.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        // Invisible, but gives drags that start between cards something to hit.
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        content = CodexUi.NewRect("Content", viewport);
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
            int total = Codex.CapacityIn(c);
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
        card.frame = CodexUi.NewImage("Card" + index, content, CodexUi.CodexSprite("cx_card"), Color.white, true);
        card.frame.raycastTarget = true;
        card.rt = card.frame.rectTransform;
        card.button = card.frame.gameObject.AddComponent<Button>();
        card.button.targetGraphic = card.frame;
        var colors = card.button.colors;
        colors.pressedColor = CodexUi.Select;
        colors.highlightedColor = Color.white;
        colors.fadeDuration = .08f;
        card.button.colors = colors;
        card.button.onClick.AddListener(() => OnCardClicked(index));
        card.edge = CodexUi.NewImage("Edge", card.rt, CodexUi.CodexSprite("cx_card_edge"), CodexUi.Accent, true);
        CodexUi.Stretch(card.edge.rectTransform);

        // Art sits inside a holder that can become a round mask (worlds).
        card.mask = CodexUi.NewImage("ArtBox", card.rt, CodexUi.CodexSprite("cx_circle"), Color.white);
        card.artBox = card.mask.rectTransform;
        card.maskComp = card.mask.gameObject.AddComponent<Mask>();
        card.maskComp.showMaskGraphic = false;
        CodexUi.Isolate(card.mask.gameObject);
        card.art = CodexUi.NewImage("Art", card.artBox, null, Color.white);
        card.art.preserveAspect = true;
        CodexUi.Stretch(card.art.rectTransform);
        card.anim = CodexAnimator.On(card.art);

        card.name = CodexUi.NewText("Name", card.rt, font, "", 18, CodexUi.Body, TextAnchor.MiddleCenter, true);
        card.name.verticalOverflow = VerticalWrapMode.Truncate;
        card.name.resizeTextForBestFit = true;
        card.name.resizeTextMinSize = 11;
        card.name.resizeTextMaxSize = 18;
        CodexUi.AddOutline(card.name.gameObject, CodexUi.Ink, 1.5f);

        card.lockIcon = CodexUi.NewImage("Lock", card.rt, CodexUi.CodexSprite("cx_lock"), CodexUi.Select);
        card.lockIcon.preserveAspect = true;
        CodexUi.Isolate(card.lockIcon.gameObject);   // a sub-canvas draws over its parent: keep the lock above the art
        card.newDot = NewDot(card.rt, new Vector2(-NewDotInset, -NewDotInset), true);
        return card;
    }

    // The restrained amber pixel dot of the home bubble, no number: takes no touches, no animation.
    // 17 units (about 35% under the first 26), snapped to a whole multiple of the 13 px art; sits fully inside its
    // card / tab, NewDotInset from the top and right edges.
    public const float NewDotSize = 17f, NewDotInset = 6f;
    public float DotUnits() { return CodexHomeButton.SnapToArt(this, NewDotSize); }
    Image NewDot(RectTransform parent, Vector2 inset, bool above)
    {
        var dot = CodexUi.NewImage("NewDot", parent, CodexHomeButton.BadgeSprite(), Color.white);
        dot.raycastTarget = false;
        var rt = dot.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = inset;
        rt.sizeDelta = new Vector2(NewDotSize, NewDotSize);
        if (above) CodexUi.Isolate(dot.gameObject);   // a sub-canvas draws over its parent: keep the dot above the art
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
            cards[i].newDot.gameObject.SetActive(i < shownCount && cards[i].entry != null && Codex.IsRewardPending(cards[i].entry));
        for (int i = 0; i < TabCount; i++)
            tabDots[i].gameObject.SetActive(TabHasReward(i));
        PaintCollect();
    }

    public static bool TabHasReward(int i)
    {
        return i == MusicTab ? Codex.PendingMusicCount > 0 : i == CombosTab ? FusionDiscoveryStore.HasUnseen || Codex.PendingComboCount > 0 : i == AchievementsTab ? AchievementStore.ClaimableCount > 0 : Codex.PendingIn(CodexPanel.CategoryOfTab(i)) > 0;
    }

    void BuildDetail()
    {
        var go = new GameObject("Detail", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(panel, false);
        detail = (RectTransform)go.transform;
        detailGroup = go.GetComponent<CanvasGroup>();
        infoRoot = CodexUi.NewRect("Info", detail);
        CodexUi.Stretch(infoRoot);

        detailFrame = CodexUi.NewImage("ArtFrame", infoRoot, CodexUi.CodexSprite("cx_card"), Color.white, true);
        detailFrameEdge = CodexUi.NewImage("Edge", detailFrame.rectTransform, CodexUi.CodexSprite("cx_card_edge"), CodexUi.Accent, true);
        CodexUi.Stretch(detailFrameEdge.rectTransform);
        detailMask = CodexUi.NewImage("ArtBox", detailFrame.rectTransform, CodexUi.CodexSprite("cx_circle"), Color.white);
        detailArtBox = detailMask.rectTransform;
        detailMaskComp = detailMask.gameObject.AddComponent<Mask>();
        detailMaskComp.showMaskGraphic = false;
        CodexUi.Isolate(detailMask.gameObject);
        detailArt = CodexUi.NewImage("Art", detailArtBox, null, Color.white);
        detailArt.preserveAspect = true;
        CodexUi.Stretch(detailArt.rectTransform);
        detailAnim = CodexAnimator.On(detailArt);
        detailMask.raycastTarget = true;   // the art box takes the triple tap (a Mask draws nothing of it)
        detailMask.gameObject.AddComponent<CodexArtTap>().panel = this;
        // The art box is its own sub-canvas (CodexUi.Isolate): graphics on a
        // nested canvas are only seen by a GraphicRaycaster ON that canvas, so
        // without this the box swallowed nothing and received nothing.
        detailMask.gameObject.AddComponent<GraphicRaycaster>();
        detailFrame.raycastTarget = true;  // ... and so does the whole frame around it (a fat finger's margin)
        detailFrame.gameObject.AddComponent<CodexArtTap>().panel = this;

        detailIndex = CodexUi.NewText("Index", infoRoot, font, "", 16, CodexUi.Muted, TextAnchor.UpperRight);

        detailName = CodexUi.NewText("Name", infoRoot, font, "", 40, CodexUi.Title, TextAnchor.MiddleCenter, true);
        detailName.verticalOverflow = VerticalWrapMode.Truncate;
        detailName.resizeTextForBestFit = true;
        detailName.resizeTextMinSize = 22;
        detailName.resizeTextMaxSize = 40;
        CodexUi.AddOutline(detailName.gameObject, CodexUi.Ink, 3f);
        detailName.fontStyle = FontStyle.BoldAndItalic;

        detailPill = CodexUi.NewImage("Category", infoRoot, CodexUi.CodexSprite("cx_tab"), CodexUi.Accent, true);
        collectDetailFrame = NewCollectButton("CollectEntry", infoRoot, 26, 12, out collectDetailButton, out collectDetailLabel);
        collectDetailButton.onClick.AddListener(OnCollectDetail);
        watchFrame = NewCollectButton("WatchReplay", infoRoot, 24, 12, out watchButton, out watchLabel);
        watchFrame.color = CodexUi.Select;
        watchLabel.color = CodexUi.Body;
        watchLabel.text = WatchLabel;
        watchButton.onClick.AddListener(() => OpenReplay());
        detailPillLabel = CodexUi.NewText("Label", detailPill.rectTransform, font, "", 18, CodexUi.Ink,
                                          TextAnchor.MiddleCenter);
        CodexUi.Stretch(detailPillLabel.rectTransform);

        detailSubtitle = CodexUi.NewText("Subtitle", infoRoot, font, "", 20, CodexUi.Title, TextAnchor.MiddleCenter);
        CodexUi.AddOutline(detailSubtitle.gameObject, CodexUi.Ink, 1.5f);

        detailLoreCard = CodexUi.NewImage("LoreCard", infoRoot, CodexUi.CodexSprite("cx_card"), Color.white, true);
        detailLoreEdge = CodexUi.NewImage("Edge", detailLoreCard.rectTransform, CodexUi.CodexSprite("cx_card_edge"), CodexUi.Accent, true);
        CodexUi.Stretch(detailLoreEdge.rectTransform);
        detailLore = CodexUi.NewText("Lore", detailLoreCard.rectTransform, font, "", 26, CodexUi.Body,
                                     TextAnchor.UpperLeft, true);
        detailLore.fontStyle = FontStyle.Normal;
        detailLore.lineSpacing = 1.15f;
        detailLore.verticalOverflow = VerticalWrapMode.Truncate;
        detailLore.resizeTextForBestFit = true;
        detailLore.resizeTextMinSize = 15;   // CodexUi.TextUnits: the smallest type that still clears 7 dp on the floor scale
        detailLore.resizeTextMaxSize = LoreMaxSize;
        var lrt = detailLore.rectTransform;
        CodexUi.Stretch(lrt);
        lrt.offsetMin = new Vector2(LoreLeft, LoreBottom);
        lrt.offsetMax = new Vector2(-34f, -20f);
        loreMarks = detailLore.gameObject.AddComponent<CodexBulletMarks>();
        loreMarks.Prepare();
        BuildTally();
    
        // the sub-tab row (INFO | BACKDROPS) and the world's backdrop gallery under it
        subFrames = new Image[2];
        subLabels = new Text[2];
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            string name = i == DetailTabInfo ? InfoLabel : BackdropsLabel;
            var f = CodexUi.NewImage("SubTab" + name, detail, CodexUi.CodexSprite("cx_tab"), CodexUi.Idle, true);
            f.raycastTarget = true;
            f.raycastPadding = new Vector4(-SubTabSplit * .5f, -SubTabGap * .5f, -SubTabSplit * .5f, -SubTabGap * .5f);
            var button = f.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = f;
            button.onClick.AddListener(() => SelectDetailTab(index));
            var label = CodexUi.NewText("Label", f.rectTransform, font, name, TabLabelSize, Color.white, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = TabLabelMinSize;
            label.resizeTextMaxSize = TabLabelSize;
            var srt = label.rectTransform;
            CodexUi.Stretch(srt);
            srt.offsetMin = new Vector2(6f, 0f);
            srt.offsetMax = new Vector2(-6f, 0f);
            subFrames[i] = f;
            subLabels[i] = label;
        }
        backdrops = new CodexBackdropsView(this, detail, font);
    }

    void BuildBack()
    {
        backSlot = CodexUi.NewRect("BackSlot", panel);
        var frame = CodexUi.NewImage("BackButton", backSlot, CodexUi.CodexSprite("cx_button"), Color.white, true);
        frame.raycastTarget = true;
        CodexUi.Stretch(frame.rectTransform);
        var edge = CodexUi.NewImage("Edge", frame.rectTransform, CodexUi.CodexSprite("cx_button_edge"), CodexUi.Accent, true);
        CodexUi.Stretch(edge.rectTransform);
        backBtn = frame.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = frame;
        var colors = backBtn.colors;
        colors.pressedColor = CodexUi.Select;
        colors.fadeDuration = .08f;
        backBtn.colors = colors;
        backBtn.onClick.AddListener(Back);

        var label = CodexUi.NewText("Label", frame.rectTransform, font, "BACK", 28, CodexUi.Body, TextAnchor.MiddleLeft);
        CodexUi.AddOutline(label.gameObject, CodexUi.Ink, 2f);
        const float iconSize = 40f, gap = 12f;
        float textWidth = Mathf.Ceil(label.preferredWidth);
        float x = -(textWidth + iconSize + gap) * .5f;
        var icon = CodexUi.NewImage("Icon", frame.rectTransform, CodexUi.CodexSprite("cx_back"), Color.white);
        icon.preserveAspect = true;
        CodexUi.Place(icon.rectTransform, CodexUi.Centered(x + iconSize * .5f, 0f, iconSize, iconSize));
        CodexUi.Place(label.rectTransform, new Rect(x + iconSize + gap, -24f, textWidth + 4f, 48f));
    }
}
