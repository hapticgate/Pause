using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The button on a COMBOS-tab header strip that flips between its two pages: ATOMS (AtlasLogCombosView) and DRONES (AtlasLogDronesView).
// A cel plate in the atlas log's selection teal, SwitchHeight tall; its touch target is padded to the tab row's 96 units.
public sealed class AtlasLogStripSwitch
{
    public const float Width = 230f, NarrowWidth = 130f, NarrowBody = 520f, Height = 84f, Gap = 14f;
    // A body narrower than NarrowBody (a foldable's cover next to the atlas log rail) gets the compact button and no header line.
    public static float WidthFor(float bodyWidth) { return bodyWidth < NarrowBody ? NarrowWidth : Width; }
    public const string DronesLabel = "DRONES >", AtomsLabel = "< ATOMS";
    public readonly RectTransform Rt;
    public readonly Text Label;
    public readonly Button Button;

    public AtlasLogStripSwitch(RectTransform strip, Font font, string text, System.Action click)
    {
        Rt = AtlasLogUi.NewRect("Switch", strip);
        var frame = AtlasLogUi.NewImage("Frame", Rt, AtlasLogUi.AtlasLogSprite("cx_card"), AtlasLogUi.SelectFill, true);
        AtlasLogUi.Stretch(frame.rectTransform);
        frame.raycastTarget = true;
        frame.raycastPadding = new Vector4(0f, -6f, 0f, -6f);
        var edge = AtlasLogUi.NewImage("Edge", Rt, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(edge.rectTransform);
        Label = AtlasLogUi.NewText("Label", Rt, font, text, 26, AtlasLogUi.Body, TextAnchor.MiddleCenter);
        Label.horizontalOverflow = HorizontalWrapMode.Wrap;
        Label.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(Label, 15, 26);
        AtlasLogUi.AddOutline(Label.gameObject, AtlasLogUi.Ink, 2f);
        AtlasLogUi.Stretch(Label.rectTransform);
        Button = Rt.gameObject.AddComponent<Button>();
        Button.targetGraphic = frame;
        Button.transition = Selectable.Transition.None;
        Button.onClick.AddListener(() => { if (click != null) click(); });
    }

    // The count and line texts of a header strip `w` wide (centre-origin), clear of the switch button. A narrow strip drops the
    // line and gives the count both rows of the strip.
    public static void LayoutHeader(float w, Text count, Text line)
    {
        float inset = AtlasLogCombosView.InsetX, textW = w - inset * 2f - WidthFor(w) - Gap;
        float h = AtlasLogCombosView.StripHeight, vInset = AtlasLogCombosView.InsetY;
        bool narrow = w < NarrowBody;
        line.gameObject.SetActive(!narrow);
        if (narrow)
        {
            AtlasLogUi.Place(count.rectTransform, new Rect(-w * .5f + inset, -h * .5f + vInset, textW, h - 2f * vInset));
            return;
        }
        float lineH = h * .5f - vInset - 2f;
        AtlasLogUi.Place(count.rectTransform, new Rect(-w * .5f + inset, 2f, textW, lineH));
        AtlasLogUi.Place(line.rectTransform, new Rect(-w * .5f + inset, -2f - lineH, textW, lineH));
    }

    // Right end of a strip `stripW` wide (centre-origin), `inset` from its edge.
    public void Place(float stripW, float inset)
    {
        float width = WidthFor(stripW);
        AtlasLogUi.Place(Rt, new Rect(stripW * .5f - inset - width, -Height * .5f, width, Height));
    }
}

// THE DRONES PAGE of the atlas log's COMBOS tab: every drone entry of the roster (DroneRoster, read through DroneClipCatalog) as a
// scrolling list under a header strip (how many are found), and a PREVIEW CARD for the selected one -- its looping clip
// (PreviewVideoView; the entry's step tabs pick L1 / L5 / EVOLVED ...), its name, category, recipe and effect or story.
//
//   found      the clip plays, the name and the story / effect show; a locked later step shows how to reach it
//   locked     the art as the atlas log's ink silhouette, "???" and how to unlock it; an evolution's RECIPE shows always
//   no clip    (not shipped yet) the entry's still art stays in the frame
//
// Layout: tall bodies stack the card over the list (video left, text right); wide ones put the card left, the list right.
// The clip plays only while the page is up (the view is disabled by Hide, which frees the shared player).
public sealed class AtlasLogDronesView
{
    public const float StripHeight = AtlasLogCombosView.StripHeight, StripGap = AtlasLogCombosView.StripGap;
    public const float RowHeight = 132f, RowGap = 10f, IconSize = 72f;
    public const float TabHeight = 72f, TabGap = 10f, CardInset = 18f;
    public const float MinCardHeight = 300f, MaxCardHeight = 560f, MinListHeight = 160f, NarrowCardHeight = 620f, MinWideHeight = 400f;
    public const string LockedName = "???";
    public const string IdleLine = "TAP ONE TO WATCH IT";

    sealed class Row
    {
        public RectTransform rt;
        public Image frame, edge, icon;
        public Text title, tag;
        public Button button;
        public DroneEntry entry;
    }

    readonly Font font;
    public System.Action onSwitch;
    AtlasLogStripSwitch switchButton;
    RectTransform root, strip, card, videoFrame, grid, viewport, content, tabsRow;
    CanvasGroup rootGroup;
    Text stripCount, stripLine, cardName, cardTag, cardLine;
    Image cardFrame, cardEdge, still;
    PreviewVideoView video;
    Button videoTap;
    ScrollRect scroll;
    readonly List<Row> rows = new List<Row>();
    readonly List<Image> tabFrames = new List<Image>();
    readonly List<Text> tabLabels = new List<Text>();
    readonly List<Button> tabButtons = new List<Button>();
    Rect bodyRect, listRect, cardRect;
    bool horizontalCard, scrolled;
    List<DroneEntry> shown = new List<DroneEntry>();
    int selected = -1, step;

    public AtlasLogDronesView(RectTransform parent, Font font)
    {
        this.font = font;
        Build(parent);
    }

    // ---- accessors for the tests ----
    public bool Active { get { return root.gameObject.activeSelf; } }
    public int RowCount { get { return shown.Count; } }
    public DroneEntry RowEntry(int i) { return shown[i]; }
    public Text RowTitle(int i) { return rows[i].title; }
    public Text RowTag(int i) { return rows[i].tag; }
    public Image RowIcon(int i) { return rows[i].icon; }
    public RectTransform RowRect(int i) { return rows[i].rt; }
    public Button RowButton(int i) { return rows[i].button; }
    public int Selected { get { return selected; } }
    public int Step { get { return step; } }
    public DroneEntry SelectedEntry { get { return selected >= 0 && selected < shown.Count ? shown[selected] : null; } }
    public PreviewVideoView Video { get { return video; } }
    public Button VideoTap { get { return videoTap; } }
    public Image Still { get { return still; } }
    public Text CardName { get { return cardName; } }
    public Text CardTag { get { return cardTag; } }
    public Text CardLine { get { return cardLine; } }
    public Text StripCount { get { return stripCount; } }
    public RectTransform CardRect { get { return card; } }
    public RectTransform VideoFrame { get { return videoFrame; } }
    public RectTransform ListViewport { get { return viewport; } }
    public AtlasLogStripSwitch Switch { get { return switchButton; } }
    public int TabCount { get { return tabsShown; } }
    public Button TabButton(int i) { return tabButtons[i]; }
    public Text TabLabel(int i) { return tabLabels[i]; }
    public bool TabLocked(int i) { return SelectedEntry != null && !DroneClipCatalog.StepUnlocked(SelectedEntry, i); }
    public bool HorizontalCard { get { return horizontalCard; } }
    // The card is the first item of the scrolling column (a narrow or short body), not its own panel above the list.
    public bool Scrolled { get { return scrolled; } }
    public Rect CardBounds { get { return cardRect; } }
    public Rect ListBounds { get { return listRect; } }
    int tabsShown;

    void Build(RectTransform parent)
    {
        root = AtlasLogUi.NewRect("Drones", parent);
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();

        strip = AtlasLogUi.NewRect("Strip", root);
        var frame = AtlasLogUi.NewImage("Frame", strip, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        AtlasLogUi.Stretch(frame.rectTransform);
        var edge = AtlasLogUi.NewImage("Edge", strip, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(edge.rectTransform);
        stripCount = Label("Count", strip, 30, 16, AtlasLogUi.Title, TextAnchor.MiddleLeft, 2f);
        stripLine = Label("Line", strip, 18, 15, AtlasLogUi.Body, TextAnchor.MiddleLeft, 1.5f);
        switchButton = new AtlasLogStripSwitch(strip, font, AtlasLogStripSwitch.AtomsLabel, () => { if (onSwitch != null) onSwitch(); });

        // the preview card
        card = AtlasLogUi.NewRect("Card", root);
        cardFrame = AtlasLogUi.NewImage("Frame", card, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        AtlasLogUi.Stretch(cardFrame.rectTransform);
        cardEdge = AtlasLogUi.NewImage("Edge", card, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Locked, true);
        AtlasLogUi.Stretch(cardEdge.rectTransform);
        videoFrame = AtlasLogUi.NewRect("VideoFrame", card);
        var ink = AtlasLogUi.NewImage("Ink", videoFrame, null, new Color(.03f, .04f, .10f, 1f));
        AtlasLogUi.Stretch(ink.rectTransform);
        videoFrame.gameObject.AddComponent<RectMask2D>();
        still = AtlasLogUi.NewImage("Still", videoFrame, null, Color.white);
        still.preserveAspect = true;
        AtlasLogUi.Stretch(still.rectTransform);
        video = PreviewVideoView.Create(videoFrame, "Video", still.gameObject);
        // a tap on the mini clip opens it enlarged: the ink is the frame's one raycast target (the still and the video ignore taps)
        ink.raycastTarget = true;
        videoTap = videoFrame.gameObject.AddComponent<Button>();
        videoTap.targetGraphic = ink;
        videoTap.transition = Selectable.Transition.None;
        videoTap.onClick.AddListener(() => PreviewEnlarge.Open(video, still));
        cardName = Label("Name", card, 34, 16, AtlasLogUi.Title, TextAnchor.MiddleLeft, 2f);
        cardTag = Label("Tag", card, 20, 15, AtlasLogUi.Accent, TextAnchor.MiddleLeft, 1.5f);
        cardLine = Label("Line", card, 20, 15, AtlasLogUi.Body, TextAnchor.UpperLeft, 1.5f);
        tabsRow = AtlasLogUi.NewRect("Steps", card);

        // the list
        var go = new GameObject("Grid", typeof(RectTransform), typeof(ScrollRect));
        go.transform.SetParent(root, false);
        grid = (RectTransform)go.transform;
        viewport = AtlasLogUi.NewRect("Viewport", grid);
        AtlasLogUi.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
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
        root.gameObject.SetActive(false);
    }

    Text Label(string name, Transform parent, int size, int min, Color color, TextAnchor anchor, float outline)
    {
        var t = AtlasLogUi.NewText(name, parent, font, "", size, color, anchor);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(t, min, size);
        AtlasLogUi.AddOutline(t.gameObject, AtlasLogUi.Ink, outline);
        return t;
    }

    // ---------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------

    public void ApplyLayout(Rect body)
    {
        bodyRect = body;
        AtlasLogUi.Place(root, body);
        float w = body.width, h = body.height;
        var stripRect = new Rect(-w * .5f, h * .5f - StripHeight, w, StripHeight);
        AtlasLogUi.Place(strip, stripRect);
        AtlasLogStripSwitch.LayoutHeader(w, stripCount, stripLine);
        switchButton.Place(w, AtlasLogCombosView.InsetX);

        // under the strip: wide bodies put the card left of the list, tall ones stack the card over it; a body too narrow or too
        // short for both at their minimum sizes scrolls the card with the list as one column
        var area = Rect.MinMaxRect(-w * .5f, -h * .5f, w * .5f, stripRect.yMin - StripGap);
        scrolled = false;
        if (w >= h * 1.1f && area.height >= MinWideHeight)
        {
            float cardW = Mathf.Clamp(area.width * .42f, 320f, 760f);
            cardRect = Rect.MinMaxRect(area.xMin, area.yMin, area.xMin + cardW, area.yMax);
            listRect = Rect.MinMaxRect(cardRect.xMax + StripGap, area.yMin, area.xMax, area.yMax);
            horizontalCard = false;
        }
        else if (w < AtlasLogStripSwitch.NarrowBody || area.height < MinCardHeight + MinListHeight + StripGap)
        {
            bool narrow = w < AtlasLogStripSwitch.NarrowBody;
            float lw = area.width - 2f * AtlasLogPanel.GridInset, ch = narrow ? NarrowCardHeight : MinCardHeight;
            scrolled = true;
            cardRect = new Rect(-lw * .5f, -ch * .5f, lw, ch);   // sized only; it sits at the top of the scrolling column
            listRect = area;
            horizontalCard = !narrow;   // narrow: the clip on top, the text under it
        }
        else
        {
            float cardH = Mathf.Clamp(area.height * .46f, MinCardHeight, MaxCardHeight);
            cardH = Mathf.Min(cardH, area.height - MinListHeight);   // the list always keeps a little room
            cardRect = Rect.MinMaxRect(area.xMin, area.yMax - cardH, area.xMax, area.yMax);
            listRect = Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, cardRect.yMin - StripGap);
            horizontalCard = true;
        }
        card.SetParent(scrolled ? (Transform)content : (Transform)root, false);
        if (scrolled)
        {
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = cardRect.size;
            card.SetAsFirstSibling();
        }
        else AtlasLogUi.Place(card, cardRect);
        AtlasLogUi.Place(grid, listRect);
        LayoutCard();
        LayoutRows();
    }

    // The card's pieces. Horizontal (tall body): the clip on the left at its portrait shape, text and step tabs on the right.
    // Vertical (wide body): the clip on top, text and tabs under it.
    void LayoutCard()
    {
        float w = cardRect.width, h = cardRect.height, inset = CardInset;
        float aspect = PreviewClips.Aspect;
        Rect vid, text;
        if (horizontalCard)
        {
            float vh = h - inset * 2f, vw = vh * aspect;
            if (vw > w * .45f) { vw = w * .45f; vh = vw / aspect; }
            vid = new Rect(-w * .5f + inset, h * .5f - inset - vh, vw, vh);
            text = Rect.MinMaxRect(vid.xMax + inset, -h * .5f + inset, w * .5f - inset, h * .5f - inset);
        }
        else
        {
            float textH = Mathf.Max(220f, h * .34f);
            float vh = h - inset * 3f - textH, vw = vh * aspect;
            if (vw > w - inset * 2f) { vw = w - inset * 2f; vh = vw / aspect; }
            vid = new Rect(-vw * .5f, h * .5f - inset - vh, vw, vh);
            text = Rect.MinMaxRect(-w * .5f + inset, -h * .5f + inset, w * .5f - inset, vid.yMin - inset);
        }
        AtlasLogUi.Place(videoFrame, vid);
        float tabsH = TabHeight;
        float nameH = Mathf.Min(48f, text.height * .2f), tagH = Mathf.Min(60f, text.height * .2f);   // the tag (category + recipe) may take two lines
        AtlasLogUi.Place(cardName.rectTransform, new Rect(text.xMin, text.yMax - nameH, text.width, nameH));
        AtlasLogUi.Place(cardTag.rectTransform, new Rect(text.xMin, text.yMax - nameH - tagH, text.width, tagH));
        var lineRect = Rect.MinMaxRect(text.xMin, text.yMin + tabsH + TabGap, text.xMax, text.yMax - nameH - tagH - 4f);
        AtlasLogUi.Place(cardLine.rectTransform, lineRect);
        AtlasLogUi.Place(tabsRow, new Rect(text.xMin, text.yMin, text.width, tabsH));
        LayoutTabs();
    }

    void LayoutTabs()
    {
        int n = tabsShown;
        if (n <= 0) return;
        float w = tabsRow.rect.width > 1f ? tabsRow.rect.width : cardRect.width - 2f * CardInset;
        float each = (w - TabGap * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            var rt = tabButtons[i].GetComponent<RectTransform>();
            AtlasLogUi.Place(rt, new Rect(-w * .5f + i * (each + TabGap), -TabHeight * .5f, each, TabHeight));
        }
    }

    void LayoutRows()
    {
        float w = listRect.width - 2f * AtlasLogPanel.GridInset;
        float y = scrolled ? cardRect.height + RowGap : 0f;
        for (int i = 0; i < shown.Count && i < rows.Count; i++)
        {
            var r = rows[i];
            r.rt.anchorMin = r.rt.anchorMax = new Vector2(.5f, 1f);
            r.rt.pivot = new Vector2(.5f, 1f);
            r.rt.anchoredPosition = new Vector2(0f, -y);
            r.rt.sizeDelta = new Vector2(w, RowHeight);
            float left = -w * .5f + AtlasLogCombosView.InsetX;
            AtlasLogUi.Place(r.icon.rectTransform, AtlasLogUi.Centered(left + IconSize * .5f, 0f, IconSize, IconSize));
            float textLeft = left + IconSize + 14f;
            float textW = w * .5f - AtlasLogCombosView.InsetX - textLeft;
            float inner = RowHeight - 2f * AtlasLogCombosView.InsetY;
            float titleH = inner * .5f, tagH = inner - titleH;
            AtlasLogUi.Place(r.title.rectTransform, new Rect(textLeft, inner * .5f - titleH, textW, titleH));   // upper part
            AtlasLogUi.Place(r.tag.rectTransform, new Rect(textLeft, -inner * .5f, textW, tagH));               // the rest: two lines
            y += RowHeight + RowGap;
        }
        content.sizeDelta = new Vector2(0f, Mathf.Max(0f, y - RowGap) + 8f);
    }

    // ---------------------------------------------------------------------
    // State
    // ---------------------------------------------------------------------

    public void Show()
    {
        root.gameObject.SetActive(true);
        FusionDiscoveryStore.Reload();
        DroneDiscoveryStore.Reload();
        Rebuild();
        scroll.velocity = Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        Select(selected < 0 || selected >= shown.Count ? FirstFound() : selected);   // paints the rows and the card once
        stripCount.text = DroneClipCatalog.FoundCount(DroneWave2.On) + " / " + shown.Count + "  FOUND";
        stripLine.text = IdleLine;
        DroneDiscoveryStore.MarkSeen();
    }

    // Hiding disables the clip's view: the shared player is released.
    public void Hide() { root.gameObject.SetActive(false); }

    public void SetFade(float alpha) { rootGroup.alpha = alpha; }

    int FirstFound()
    {
        for (int i = 0; i < shown.Count; i++) if (DroneClipCatalog.IsFound(shown[i])) return i;
        return shown.Count > 0 ? 0 : -1;
    }

    // The list as the roster has it now (the wave-2 flag, a new roster): rows are reused, extra ones hidden.
    void Rebuild()
    {
        shown = DroneClipCatalog.Current;
        for (int i = 0; i < shown.Count; i++)
        {
            if (i >= rows.Count) rows.Add(BuildRow(i));
            rows[i].entry = shown[i];
            rows[i].rt.gameObject.SetActive(true);
        }
        for (int i = shown.Count; i < rows.Count; i++) rows[i].rt.gameObject.SetActive(false);
        LayoutRows();
    }

    Row BuildRow(int index)
    {
        var r = new Row();
        r.frame = AtlasLogUi.NewImage("Drone" + index, content, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        r.frame.raycastTarget = true;
        r.rt = r.frame.rectTransform;
        r.edge = AtlasLogUi.NewImage("Edge", r.rt, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Locked, true);
        AtlasLogUi.Stretch(r.edge.rectTransform);
        r.icon = AtlasLogUi.NewImage("Icon", r.rt, null, Color.white);
        r.icon.preserveAspect = true;
        r.title = Label("Title", r.rt, 24, 15, AtlasLogUi.Body, TextAnchor.MiddleLeft, 2f);
        r.tag = Label("Tag", r.rt, 16, 15, AtlasLogUi.Muted, TextAnchor.UpperLeft, 1.5f);
        r.button = r.rt.gameObject.AddComponent<Button>();
        r.button.targetGraphic = r.frame;
        r.button.transition = Selectable.Transition.None;
        int i = index;
        r.button.onClick.AddListener(() => Select(i));
        return r;
    }

    public void Select(int i)
    {
        selected = i;
        var e = SelectedEntry;
        step = e != null ? Mathf.Max(0, DroneClipCatalog.BestStep(e)) : 0;
        PaintCard();
        PaintRows();
    }

    public void SelectStep(int i)
    {
        var e = SelectedEntry;
        if (e == null || i < 0 || i >= e.steps.Length) return;
        step = i;
        PaintCard();
    }

    public void Paint()
    {
        if (!root.gameObject.activeSelf) return;
        PaintRows();
        PaintCard();
        stripCount.text = DroneClipCatalog.FoundCount(DroneWave2.On) + " / " + shown.Count + "  FOUND";
        stripLine.text = IdleLine;
    }

    public static string CategoryWord(DroneCategory c)
    {
        switch (c)
        {
            case DroneCategory.Weapon: return "WEAPON";
            case DroneCategory.Module: return "MODULE";
            case DroneCategory.Evolution: return "EVOLUTION";
            case DroneCategory.Fusion: return "LEGENDARY FUSION";
            default: return "ATOM FUSION";
        }
    }

    static readonly Dictionary<DroneEntry, Sprite> icons = new Dictionary<DroneEntry, Sprite>();

    public static Sprite IconOf(DroneEntry e)
    {
        Sprite s;
        if (icons.TryGetValue(e, out s) && s != null) return s;
        s = null;
        if (e.IsAtom)
        {
            foreach (var def in AtomFusionTable.All)
                if (def.id == e.atom) { s = def.atoms.Length > 0 ? AtlasLogCombosView.GlyphOf(def.atoms[0]) : null; break; }
        }
        else if (!string.IsNullOrEmpty(e.icon)) s = Resources.Load<Sprite>(e.icon);
        if (s != null) icons[e] = s;
        return s;
    }

    // What an entry shows: its art; an undiscovered MODULE shows its own greyed chip (PickChips/<key>_locked), anything else the silhouette.
    static Sprite ShownIcon(DroneEntry e, bool found, out bool chipLocked)
    {
        chipLocked = false;
        if (!found && !string.IsNullOrEmpty(e.icon) && e.icon.StartsWith(DroneTypes.ChipRoot))
        {
            var grey = Resources.Load<Sprite>(e.icon + "_locked");
            if (grey != null) { chipLocked = true; return grey; }
        }
        return IconOf(e);
    }

    void PaintRows()
    {
        for (int i = 0; i < shown.Count && i < rows.Count; i++)
        {
            var r = rows[i];
            var e = shown[i];
            bool found = DroneClipCatalog.IsFound(e);
            bool chipLocked;
            r.icon.sprite = ShownIcon(e, found, out chipLocked);
            r.icon.enabled = r.icon.sprite != null;
            AtlasLogUi.PaintArt(r.icon, !found && !chipLocked);
            r.title.text = found ? e.name : LockedName;
            r.title.color = found ? AtlasLogUi.Title : AtlasLogUi.Muted;
            r.tag.text = CategoryWord(e.category) + (e.recipe.Length > 0 ? "  " + DroneRoster.RecipeText(e) : "");
            r.edge.color = i == selected ? AtlasLogUi.Select : found ? AtlasLogUi.Accent : AtlasLogUi.Locked;
            r.frame.color = found ? Color.white : new Color(.7f, .7f, .8f, 1f);
        }
    }

    void PaintCard()
    {
        var e = SelectedEntry;
        if (e == null)
        {
            cardName.text = ""; cardTag.text = ""; cardLine.text = "";
            video.SetClip(null);
            still.enabled = false;
            SetTabs(null);
            return;
        }
        bool found = DroneClipCatalog.IsFound(e);
        cardName.text = found ? e.name : LockedName;
        cardName.color = found ? AtlasLogUi.Title : AtlasLogUi.Muted;
        cardTag.text = CategoryWord(e.category) + (e.recipe.Length > 0 ? ":  " + DroneRoster.RecipeText(e) : "");
        string clip = DroneClipCatalog.ClipIfUnlocked(e, step);
        cardLine.text = clip != null ? DroneClipCatalog.Line(e, step) : DroneClipCatalog.LockedLine(e, step);
        cardLine.color = clip != null ? AtlasLogUi.Body : AtlasLogUi.Muted;
        cardEdge.color = found ? AtlasLogUi.Accent : AtlasLogUi.Locked;
        bool stillLocked;
        still.sprite = ShownIcon(e, found, out stillLocked);
        still.enabled = still.sprite != null;
        AtlasLogUi.PaintArt(still, !found && !stillLocked);
        // a locked step never plays (the silhouette stays); an unlocked one plays its clip if one is shipped
        video.SetClip(clip);
        SetTabs(e);
    }

    void SetTabs(DroneEntry e)
    {
        int n = e == null || e.steps.Length < 2 ? 0 : e.steps.Length;   // a single clip needs no tabs
        while (tabButtons.Count < n) AddTab();
        for (int i = 0; i < tabButtons.Count; i++)
        {
            bool on = i < n;
            tabButtons[i].gameObject.SetActive(on);
            if (!on) continue;
            bool unlocked = DroneClipCatalog.StepUnlocked(e, i);
            tabLabels[i].text = e.steps[i].label;
            tabLabels[i].color = unlocked ? AtlasLogUi.Body : AtlasLogUi.Muted;
            tabFrames[i].color = i == step ? AtlasLogUi.SelectFill : AtlasLogUi.Idle;
        }
        tabsShown = n;
        LayoutTabs();
    }

    void AddTab()
    {
        int i = tabButtons.Count;
        var frame = AtlasLogUi.NewImage("Step" + i, tabsRow, AtlasLogUi.AtlasLogSprite("cx_card"), AtlasLogUi.Idle, true);
        frame.raycastTarget = true;
        frame.raycastPadding = new Vector4(-TabGap * .5f + .5f, -14f, -TabGap * .5f + .5f, -14f);   // TabHeight + 28 = 100 units tall (>= 96 = 48 dp at the canvas floor)
        var label = Label("Label", frame.rectTransform, 24, 15, AtlasLogUi.Body, TextAnchor.MiddleCenter, 2f);
        AtlasLogUi.Stretch(label.rectTransform);
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = frame;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SelectStep(i));
        tabFrames.Add(frame); tabLabels.Add(label); tabButtons.Add(button);
    }
}
