using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The Shop screen: a full-screen panel over the home menu (like the Atlas Log), reached from the SHOP row (ShopHomeEntry)
// or from the dock's Paragon berth. It scrolls vertically and lays out from the canvas' size. Top to bottom
// (ShopCatalog.Rows):
//
//     header: SHOP + the star dust balance
//     ADS          Remove Ads (one-time)
//     SHIP         Paragon (one-time; bought here, then it sits in the Space Dock)
//     STAR DUST    the repeatable packs (the 60,000 pack carries a BEST VALUE tag and is left out while its store
//                  product has no price: ShopRow.hidden)
//     BOOSTERS     Dust x2, Hazard Clear, Homing Atoms, Atom Rush, Chest Haul and Rare Finds (star dust, no store).
//                  CHEST HAUL and RARE FINDS rows also have an ODDS button (ShopOddsView). Each row has a held line under its
//                  name (ON 4:32 left / OFF x3 / NOT OWNED) and, while held, a small pixel switch under the buy
//                  button that turns the booster off and on again (Boosters.SetOn).
//     a restore note, BACK
//
// Rows are flat bands (no outlines), in the atlas log's cel style. Every state comes from ShopCatalog; a row without a
// Play price reads UNAVAILABLE and does nothing. Purchase results keep using the existing toasts (PlayBilling); this
// panel only redraws: the balance follows SupportPurchase.Rewarded, the rows follow the *Purchase.Changed events and
// the Buying flags.
//
// Art: placeholders from existing assets only (star dust glyph, Paragon's hull, a plain NO ADS tile).
public class ShopPanel : MonoBehaviour
{
    public const int SortingOrder = 500;       // the atlas log's: one of them is up at a time
    public const float MaxContentWidth = 680f;
    public const float Margin = 24f;
    public const float ButtonHeight = 96f;     // AtlasLogUi.TapUnits: never under a finger target
    public const float ButtonMaxWidth = 220f;
    public const float RowPad = 20f;
    public const float SectionGap = 36f;
    public const float HeaderHeight = 84f;
    public const float PollSeconds = .25f;
    public const float BoosterRowHeight = 216f;  // pad + buy button + switch tap strip (ButtonHeight) + pad
    public const float StatusHeight = 30f;
    public const float FocusPackRowHeight = 168f;   // the dock's highlighted pack: headline + its bonus line (at least)
    public const float TagHeight = 30f, TagGap = 4f, TagMaxWidth = 170f;   // a pack's BEST VALUE tag, over its headline
    const float MenuScrimAlpha = .86f, DockScrimAlpha = .97f;
    public const float ReturnSeconds = .6f;         // opened from the dock: after a pack's count-up, back to the dock
    public const string ScrollHintLabel = "MORE BELOW";
    public const string PeekedKey = "shop_scroll_peeked";   // the one-time first-open nudge has played
    public const float SwitchTrackW = 84f, SwitchTrackH = 40f, SwitchInset = 4f, SwitchKnob = 24f;

    static ShopPanel instance;
    public static ShopPanel Current { get { return instance; } }
    public static bool IsOpen { get { return instance != null && instance.open; } }
    public static event Action Closed;

    public static ShopPanel Open()
    {
        AppleStoreRouter.RequestProducts();   // (iOS: prices still missing from an offline launch are asked for again; nothing elsewhere)
        if (instance == null) instance = Build();
        instance.Show();
        return instance;
    }

    sealed class RowView
    {
        public ShopRow row;
        public RectTransform rt;
        public Image band, icon, button, edge;
        public Text title, sub, buttonText, iconText;
        // pack rows with a tag (BEST VALUE): a gold plate over the headline
        public Image tagPlate;
        public Text tagText;
        public Button click;
        // booster rows: the held line and the on/off switch (a transparent finger-sized hit strip holding the pixel track)
        public Text status, switchLabel;
        public Image switchHit, track, trackFill, knob;
        public Button switchClick;
        // CHEST HAUL / RARE FINDS rows: the ODDS button under the icon
        public Image oddsHit;
        public Button oddsClick;
        public float height;
    }

    Canvas canvas;
    Font font;
    RectTransform panel, viewport, content, headerRoot;
    global::BackButton back;
    Image scrim;
    Text title, dust, storeNote, restoreNote, restoreLabel;
    RectTransform restoreRoot;
    Button restoreButton;
    Image dustIcon;
    ScrollRect scroll;
    ScrollHint hint;
    readonly List<RowView> rows = new List<RowView>();
    readonly List<int> sectionSizes = new List<int>();
    readonly List<RectTransform> sectionHeads = new List<RectTransform>();
    readonly List<Text> sectionLabels = new List<Text>();
    bool open, dirty;
    // the watch-ad reward flourish (burst, flying dust, count-up); null until the first reward
    ShopDustFx fx;
    float pulseShift;
    float nextPoll;
    string signature = "";
    Vector2 lastSize;
    Rect lastSafe;

    // ---- test / rig access ----
    public RectTransform Panel { get { return panel; } }
    public RectTransform Content { get { return content; } }
    public ScrollRect Scroll { get { return scroll; } }
    public ScrollHint Hint { get { return hint; } }
    public Button BackButton { get; private set; }
    public global::BackButton BackControl { get { return back; } }
    public Text DustText { get { return dust; } }
    public Text StoreNote { get { return storeNote; } }
    public Button RestoreButton { get { return restoreButton; } }
    public Text RestoreNoteLabel { get { return restoreNote; } }
    public int RowCount { get { return rows.Count; } }
    public ShopRow RowAt(int i) { return rows[i].row; }
    public Button RowButton(int i) { return rows[i].click; }
    public Text RowButtonText(int i) { return rows[i].buttonText; }
    public Text RowSubtitle(int i) { return rows[i].sub; }
    public Text RowTitle(int i) { return rows[i].title; }
    // A pack's tag (BEST VALUE): its plate (null when the row has none) and whether the row is on the screen at all.
    public RectTransform RowTag(int i) { return rows[i].tagPlate != null ? rows[i].tagPlate.rectTransform : null; }
    public Text RowTagText(int i) { return rows[i].tagText; }
    public bool RowShown(int i) { return rows[i].rt.gameObject.activeSelf; }
    public RectTransform RowRect(int i) { return rows[i].rt; }
    public float ScrimAlpha { get { return scrim != null ? scrim.color.a : 0f; } }
    public Text RowStatus(int i) { return rows[i].status; }
    public Button RowSwitch(int i) { return rows[i].switchClick; }
    public Text RowSwitchLabel(int i) { return rows[i].switchLabel; }
    public RectTransform RowSwitchKnob(int i) { return rows[i].knob != null ? rows[i].knob.rectTransform : null; }
    public Canvas CanvasOf { get { return canvas; } }

    static ShopPanel Build()
    {
        var c = AtlasLogUi.NewOverlayCanvas("ShopPanel", SortingOrder, true);
        var view = c.gameObject.AddComponent<ShopPanel>();
        view.canvas = c;
        view.font = AtlasLogUi.FindFont();
        view.BuildAll();
        return view;
    }

    // ------------------------------------------------------------------ building

    void BuildAll()
    {
        var root = (RectTransform)transform;
        var scrimColor = AkiraPalette.Night0; scrimColor.a = MenuScrimAlpha;   // the menu's star backdrop shows through; the menu rows themselves are hidden while open
        scrim = AtlasLogUi.NewImage("Scrim", root, null, scrimColor);
        AtlasLogUi.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;   // the home screen underneath stays untouchable

        panel = AtlasLogUi.NewRect("Panel", root);
        AtlasLogUi.Stretch(panel);

        // header
        headerRoot = AtlasLogUi.NewRect("Header", panel);
        title = AtlasLogUi.NewText("Title", headerRoot, font, ShopCatalog.Title, 52, AtlasLogUi.Title, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.BoldAndItalic;
        AtlasLogUi.AddOutline(title.gameObject, AtlasLogUi.Ink, 3f);
        OneSizeText.Apply(title, 24, 52);
        title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate;
        dustIcon = AtlasLogUi.NewImage("DustIcon", headerRoot, DockArt.Get("icon_dust"), Color.white);
        dustIcon.preserveAspect = true;
        dust = AtlasLogUi.NewText("Dust", headerRoot, font, "0", 30, AkiraPalette.Amber, TextAnchor.MiddleRight);
        AtlasLogUi.AddOutline(dust.gameObject, AtlasLogUi.Ink, 2f);
        OneSizeText.Apply(dust, 16, 30);
        dust.horizontalOverflow = HorizontalWrapMode.Wrap; dust.verticalOverflow = VerticalWrapMode.Truncate;

        // scrolling body
        var go = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        go.transform.SetParent(panel, false);
        var scrollRt = (RectTransform)go.transform;
        viewport = AtlasLogUi.NewRect("Viewport", scrollRt);
        AtlasLogUi.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;   // drags that start between rows still scroll
        content = AtlasLogUi.NewRect("Content", viewport);
        content.anchorMin = content.anchorMax = new Vector2(.5f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        scroll = go.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.inertia = true;
        scroll.scrollSensitivity = 60f;   // wheel / trackpad (iPhone apps on a Mac); a finger drag ignores it
        hint = ScrollHint.Attach(scroll, font, ScrollHintLabel, AtlasLogUi.Accent, AkiraPalette.Night0);
        hint.UseBand(AkiraPalette.Night0);   // solid band: no row renders behind the hint

        storeNote = AtlasLogUi.NewText("StoreNote", content, font, ShopCatalog.StoreDownNote, 20, TagPalette.Warn, TextAnchor.MiddleLeft, true);
        FitText(storeNote, 15, 20);
        restoreNote = AtlasLogUi.NewText("RestoreNote", content, font, ShopCatalog.RestoreNote, 18, AtlasLogUi.Muted, TextAnchor.UpperLeft, true);
        FitText(restoreNote, 15, 18);

        // RESTORE PURCHASES (iOS only; Apple review needs it): a finger-sized button above the note, inside the scroll.
        restoreRoot = AtlasLogUi.NewRect("RestoreButton", content);
        var rFrame = AtlasLogUi.NewImage("Frame", restoreRoot, AtlasLogUi.AtlasLogSprite("cx_button"), Color.white, true);
        rFrame.raycastTarget = true;
        AtlasLogUi.Stretch(rFrame.rectTransform);
        var rEdge = AtlasLogUi.NewImage("Edge", rFrame.rectTransform, AtlasLogUi.AtlasLogSprite("cx_button_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(rEdge.rectTransform);
        restoreButton = rFrame.gameObject.AddComponent<Button>();
        restoreButton.targetGraphic = rFrame;
        var rColors = restoreButton.colors; rColors.pressedColor = AtlasLogUi.Select; rColors.fadeDuration = .08f; restoreButton.colors = rColors;
        restoreButton.onClick.AddListener(RestoreTapped);
        restoreLabel = AtlasLogUi.NewText("Label", rFrame.rectTransform, font, ShopCatalog.RestoreLabel, 28, AtlasLogUi.Body, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(restoreLabel.gameObject, AtlasLogUi.Ink, 2f);
        AtlasLogUi.Stretch(restoreLabel.rectTransform);
        FitText(restoreLabel, 16, 28);

        // Sections come from the catalog, so a new one (Boosters) needs no change here beyond its row kind's art.
        foreach (var section in ShopCatalog.Sections())
        {
            AddSection(section.label);
            sectionSizes.Add(section.rows.Count);
            foreach (var row in section.rows) rows.Add(BuildRow(row));
        }

        // BACK: the shared BackButton (top-left of the safe area, as on every page)
        back = global::BackButton.Create(panel, font);
        BackButton = back.Button;
    }

    // The tallest rounded display corner of a supported phone (the iPhone 16 Pro's, 62 pt), and a margin.
    public const float CornerClearPt = 64f;

    // CornerClearPt in this canvas's units (`canvasHeight` units tall): the same share of it as of the screen.
    static float CornerClearUnits(float canvasHeight)
    {
        if (ScreenInfo.Height <= 0 || canvasHeight <= 0f) return 0f;
        return CornerClearPt * UiScale.UnitPx * canvasHeight / ScreenInfo.Height;
    }

    static void FitText(Text t, int min, int max)
    {
        OneSizeText.Apply(t, min, max);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
    }

    void AddSection(string label)
    {
        var rt = AtlasLogUi.NewRect("Section_" + label, content);
        var text = AtlasLogUi.NewText("Label", rt, font, label, 24, AtlasLogUi.Accent, TextAnchor.LowerLeft);
        AtlasLogUi.AddOutline(text.gameObject, AtlasLogUi.Ink, 2f);
        FitText(text, 15, 24);
        AtlasLogUi.Stretch(text.rectTransform);
        var line = AtlasLogUi.NewImage("Divider", rt, AtlasLogUi.AtlasLogSprite("cx_divider"), Color.white);
        line.preserveAspect = false;
        sectionHeads.Add(rt);
        sectionLabels.Add(text);
    }

    RowView BuildRow(ShopRow row)
    {
        var v = new RowView { row = row };
        v.rt = AtlasLogUi.NewRect("Row_" + row.kind + (row.pack != null ? "_" + row.pack.id : ""), content);
        v.band = AtlasLogUi.NewImage("Band", v.rt, null, WithAlpha(AkiraPalette.Indigo0, .85f));
        AtlasLogUi.Stretch(v.band.rectTransform);
        v.icon = AtlasLogUi.NewImage("Icon", v.rt, null, Color.white);
        v.icon.preserveAspect = true;
        v.iconText = AtlasLogUi.NewText("IconText", v.icon.rectTransform, font, "", 26, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(v.iconText.gameObject, AtlasLogUi.Ink, 2f);
        FitText(v.iconText, 15, 26);
        AtlasLogUi.Stretch(v.iconText.rectTransform);
        v.title = AtlasLogUi.NewText("Title", v.rt, font, row.title, 32, AtlasLogUi.Body, TextAnchor.LowerLeft, true);
        AtlasLogUi.AddOutline(v.title.gameObject, AtlasLogUi.Ink, 2f);
        FitText(v.title, 18, 32);
        v.sub = AtlasLogUi.NewText("Sub", v.rt, font, row.subtitle ?? "", 20, AtlasLogUi.Muted, TextAnchor.UpperLeft, true);
        FitText(v.sub, 15, 20);
        if (!string.IsNullOrEmpty(row.tag))
        {
            v.tagPlate = AtlasLogUi.NewImage("Tag", v.rt, null, DockArt.Gold);
            v.tagPlate.raycastTarget = false;
            v.tagText = AtlasLogUi.NewText("Label", v.tagPlate.rectTransform, font, row.tag, 20, AkiraPalette.Night0, TextAnchor.MiddleCenter);
            FitText(v.tagText, 13, 20);
            AtlasLogUi.Stretch(v.tagText.rectTransform);
        }

        v.button = AtlasLogUi.NewImage("Buy", v.rt, AtlasLogUi.AtlasLogSprite("cx_button"), Color.white, true);
        v.button.raycastTarget = true;
        v.edge = AtlasLogUi.NewImage("Edge", v.button.rectTransform, AtlasLogUi.AtlasLogSprite("cx_button_edge"), AkiraPalette.Amber, true);
        AtlasLogUi.Stretch(v.edge.rectTransform);
        v.click = v.button.gameObject.AddComponent<Button>();
        v.click.targetGraphic = v.button;
        var colors = v.click.colors; colors.pressedColor = AtlasLogUi.Select; colors.fadeDuration = .08f; v.click.colors = colors;
        var captured = v;
        v.click.onClick.AddListener(() => Tapped(captured));
        v.buttonText = AtlasLogUi.NewText("Label", v.button.rectTransform, font, "", 28, AtlasLogUi.Body, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(v.buttonText.gameObject, AtlasLogUi.Ink, 2f);
        FitText(v.buttonText, 15, 22);   // UNAVAILABLE and a long price must stay inside the plate
        AtlasLogUi.Stretch(v.buttonText.rectTransform);
        v.buttonText.rectTransform.offsetMin = new Vector2(8f, 0f);
        v.buttonText.rectTransform.offsetMax = new Vector2(-8f, 0f);
        if (row.IsBooster) BuildSwitch(v);
        if (row.IsBooster && ShopOdds.Has(row.booster)) BuildOdds(v);
        return v;
    }

    ShopOddsView odds;
    public const string OddsLabel = "ODDS";

    // A finger-sized hit square holding a small plate: it opens the odds sheet (ShopOddsView).
    void BuildOdds(RowView v)
    {
        v.oddsHit = AtlasLogUi.NewImage("Odds", v.rt, null, new Color(0f, 0f, 0f, 0f));
        v.oddsHit.raycastTarget = true;
        var plate = AtlasLogUi.NewImage("Plate", v.oddsHit.rectTransform, AtlasLogUi.AtlasLogSprite("cx_button"), Color.white, true);
        plate.raycastTarget = false;
        AtlasLogUi.Place(plate.rectTransform, new Rect(-ButtonHeight * .5f, -26f, ButtonHeight, 52f));
        var edge = AtlasLogUi.NewImage("Edge", plate.rectTransform, AtlasLogUi.AtlasLogSprite("cx_button_edge"), AtlasLogUi.Accent, true);
        edge.raycastTarget = false;
        AtlasLogUi.Stretch(edge.rectTransform);
        var label = AtlasLogUi.NewText("Label", plate.rectTransform, font, OddsLabel, 22, AtlasLogUi.Body, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(label.gameObject, AtlasLogUi.Ink, 2f);
        AtlasLogUi.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(8f, 4f);
        label.rectTransform.offsetMax = new Vector2(-8f, -4f);
        FitText(label, 15, 22);
        // (the slanted border scaled to this low plate: at the full buttons' size it crowds the word)
        ThemedButton.FitBorder(plate, 52f);
        ThemedButton.FitBorder(edge, 52f);
        v.oddsClick = v.oddsHit.gameObject.AddComponent<Button>();
        v.oddsClick.targetGraphic = plate;
        var colors = v.oddsClick.colors; colors.pressedColor = AtlasLogUi.Select; colors.fadeDuration = .08f; v.oddsClick.colors = colors;
        var captured = v;
        v.oddsClick.onClick.AddListener(() => ShowOdds(captured.row.booster));
    }

    public void ShowOdds(Boosters.Kind kind)
    {
        if (odds == null) odds = ShopOddsView.Build(canvas, font);
        odds.Open(kind);
    }
    public ShopOddsView Odds { get { return odds; } }
    public Button RowOdds(int i) { return rows[i].oddsClick; }

    // The booster's held line and its switch: flat pixel blocks (an ink frame, a teal / gunmetal fill, a bone knob), no sprite.
    void BuildSwitch(RowView v)
    {
        v.status = AtlasLogUi.NewText("Status", v.rt, font, "", 22, AkiraPalette.Amber, TextAnchor.MiddleLeft);
        AtlasLogUi.AddOutline(v.status.gameObject, AtlasLogUi.Ink, 2f);
        FitText(v.status, 15, 22);
        v.switchHit = AtlasLogUi.NewImage("Switch", v.rt, null, new Color(0f, 0f, 0f, 0f));
        v.switchHit.raycastTarget = true;
        v.track = AtlasLogUi.NewImage("Track", v.switchHit.rectTransform, null, AtlasLogUi.Ink);
        v.track.raycastTarget = false;
        v.trackFill = AtlasLogUi.NewImage("Fill", v.track.rectTransform, null, AkiraPalette.Teal);
        v.trackFill.raycastTarget = false;
        v.knob = AtlasLogUi.NewImage("Knob", v.track.rectTransform, null, AkiraPalette.Bone);
        v.knob.raycastTarget = false;
        v.switchLabel = AtlasLogUi.NewText("Label", v.switchHit.rectTransform, font, ShopCatalog.OnLabel, 22, AtlasLogUi.Body, TextAnchor.MiddleRight);
        AtlasLogUi.AddOutline(v.switchLabel.gameObject, AtlasLogUi.Ink, 2f);
        FitText(v.switchLabel, 15, 22);
        v.switchClick = v.switchHit.gameObject.AddComponent<Button>();
        v.switchClick.targetGraphic = v.trackFill;
        var colors = v.switchClick.colors; colors.pressedColor = AtlasLogUi.Select; colors.fadeDuration = .08f; v.switchClick.colors = colors;
        var captured = v;
        v.switchClick.onClick.AddListener(() => SwitchTapped(captured));
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    // ------------------------------------------------------------------ painting

    // Redraws every row from the billing state, then lays out again (a row's text or the store note may change height).
    public void Refresh()
    {
        var fresh = ShopCatalog.Rows();
        for (int i = 0; i < rows.Count && i < fresh.Count; i++)
        {
            rows[i].row = fresh[i];
            Paint(rows[i]);
        }
        PaintDust();
        restoreLabel.text = AppleStoreRouter.Restoring ? ShopCatalog.RestoringLabel : ShopCatalog.RestoreLabel;
        storeNote.text = ShopCatalog.StoreDownText;
        storeNote.gameObject.SetActive(ShopCatalog.StoreDown);
        signature = Signature(fresh);
        dirty = true;
        Layout();
    }

    void Paint(RowView v)
    {
        var r = v.row;
        v.rt.gameObject.SetActive(!r.hidden);
        if (v.tagText != null) v.tagText.text = r.tag ?? "";
        v.title.text = r.title;
        v.sub.text = r.subtitle ?? "";
        v.buttonText.text = r.button ?? "";
        bool live = r.state == ShopRowState.Buyable;
        // Only a buyable row (or one waiting on the store) is bright; owned, locked and unavailable ones are muted.
        Color edgeColor = live ? AkiraPalette.Amber : r.state == ShopRowState.Buying ? AtlasLogUi.Accent : AtlasLogUi.Locked;
        v.edge.color = edgeColor;
        v.buttonText.color = live || r.state == ShopRowState.Buying ? AtlasLogUi.Body : AtlasLogUi.Muted;
        v.button.color = live ? Color.white : new Color(.8f, .8f, .9f, 1f);
        // a locked Paragon still takes the tap (it explains the gate); other non-buyable rows do not
        // (and nothing is while another product's sheet is open: one purchase flow at a time)
        // (booster rows spend dust, not a store sheet, so an open sheet never greys them)
        bool other = ShopCatalog.AnyBuying && r.state != ShopRowState.Buying && !r.IsBooster && r.kind != ShopRowKind.WatchAd && r.kind != ShopRowKind.QuickAd;
        if (other) { v.edge.color = AtlasLogUi.Locked; v.button.color = new Color(.8f, .8f, .9f, 1f); v.buttonText.color = AtlasLogUi.Muted; }
        v.click.interactable = !other && (live || r.state == ShopRowState.Locked);
        PaintIcon(v);
        PaintSwitch(v);
        v.sub.color = r.state == ShopRowState.Locked ? TagPalette.Warn : AtlasLogUi.Muted;   // what unlocks it: a warning, not a danger
        // the dock's GET STAR DUST pack (DockShopLink): a deep teal band, its bonus line in gold, a cyan plate edge
        v.band.color = r.focus ? WithAlpha(AkiraPalette.TealShadow, .9f) : WithAlpha(AkiraPalette.Indigo0, .85f);
        if (r.focus)
        {
            v.sub.color = DockArt.Gold;
            if (live) v.edge.color = AkiraPalette.Cyan;
        }
    }

    void PaintSwitch(RowView v)
    {
        if (v.status == null) return;
        var r = v.row;
        v.status.text = r.status ?? "";
        // held and on: amber; held and off: bone (paused, still yours); nothing held: muted
        v.status.color = !r.owned ? AtlasLogUi.Muted : r.switchedOn ? AkiraPalette.Amber : AtlasLogUi.Body;
        v.switchHit.gameObject.SetActive(r.HasSwitch);
        v.switchClick.interactable = r.HasSwitch;
        v.switchLabel.text = r.switchedOn ? ShopCatalog.OnLabel : ShopCatalog.OffLabel;
        v.switchLabel.color = r.switchedOn ? AtlasLogUi.Body : AtlasLogUi.Muted;
        v.trackFill.color = r.switchedOn ? AkiraPalette.Teal : AkiraPalette.Gun;
        v.knob.color = r.switchedOn ? AkiraPalette.Bone : AkiraPalette.GunHi;
        // the icon dims while the booster is off, so the row reads "paused" at a glance
        v.icon.color = r.owned && !r.switchedOn ? new Color(.55f, .55f, .65f, 1f) : Color.white;
        PlaceKnob(v);
    }

    void PlaceKnob(RowView v)
    {
        float travel = SwitchTrackW - 2f * (SwitchInset + 4f) - SwitchKnob;
        float x = SwitchInset + 4f + (v.row.switchedOn ? travel : 0f);
        SetRect(v.knob.rectTransform, x, (SwitchTrackH - SwitchKnob) * .5f, SwitchKnob, SwitchKnob, v.track.rectTransform, true);
    }

    void PaintIcon(RowView v)
    {
        var r = v.row;
        v.iconText.text = "";
        switch (r.kind)
        {
            case ShopRowKind.RemoveAds:
                v.icon.sprite = ShopIconArt.For(r);
                v.icon.color = Color.white;
                v.icon.type = Image.Type.Simple;
                break;
            case ShopRowKind.Paragon:
                v.icon.sprite = ShipHullArt.Get(PremiumShips.Paragon, 0, 0, 0);
                v.icon.color = Color.white;
                v.icon.type = Image.Type.Simple;
                break;
            default:
                // packs and boosters each have their own pixel art (ShopIconArt)
                v.icon.sprite = ShopIconArt.For(r);
                v.icon.color = Color.white;
                v.icon.type = Image.Type.Simple;
                break;
        }
    }

    // ------------------------------------------------------------------ layout

    // Lays everything out for the canvas' current size and safe area.
    public void Layout()
    {
        dirty = false;
        Canvas.ForceUpdateCanvases();
        var size = ((RectTransform)canvas.transform).rect.size;
        var safe = AtlasLogUi.SafeAreaUnits(canvas);
        lastSize = size;
        lastSafe = safe;
        safe = global::BackButton.BelowBand(safe, canvas);   // the header sits under BACK's band

        float width = Mathf.Min(MaxContentWidth, safe.width - 2f * Margin);
        float centerX = safe.center.x;
        // header
        float headerTop = safe.yMax - 12f;
        Place(headerRoot, new Rect(centerX - width * .5f, headerTop - HeaderHeight, width, HeaderHeight));
        float dustW = Mathf.Min(300f, width * .5f);
        SetRect(title.rectTransform, 0f, 0f, width - dustW - 12f, HeaderHeight, headerRoot);
        SetRect(dust.rectTransform, width - dustW, 0f, dustW, HeaderHeight, headerRoot);
        // the star sits just left of the number, which is right-aligned to the header's edge
        float numW = Mathf.Min(dustW - 52f, dust.preferredWidth);
        SetRect(dustIcon.rectTransform, width - numW - 52f, 20f, 44f, 44f, headerRoot);
        pulseShift = 0f;
        if (back != null) back.Place();
        // the list: from under the header to the safe area's foot, and clear of the display's rounded corners (which
        // Android does not report as a safe-area inset): the MORE BELOW band at its foot is a full-width tap target
        float vTop = headerTop - HeaderHeight - 8f;
        float vBottom = Mathf.Max(safe.yMin + 12f, -size.y * .5f + CornerClearUnits(size.y));
        Place(scroll.GetComponent<RectTransform>(), new Rect(centerX - width * .5f - Margin, vBottom, width + 2f * Margin, Mathf.Max(100f, vTop - vBottom)));

        // content: top to bottom
        content.sizeDelta = new Vector2(width, 0f);
        float y = 8f;
        if (storeNote.gameObject.activeSelf)
        {
            float h = NoteHeight(storeNote, width, 20f);
            SetTop(storeNote.rectTransform, 0f, y, width, h);
            y += h + 16f;
        }
        int sec = 0, rowIndex = 0;
        for (; sec < sectionHeads.Count; sec++)
        {
            var head = sectionHeads[sec];
            SetTop(head, 0f, y, width, 40f);
            var line = head.Find("Divider").GetComponent<RectTransform>();
            line.anchorMin = new Vector2(0f, 0f); line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(.5f, 0f); line.anchoredPosition = Vector2.zero; line.sizeDelta = new Vector2(0f, 8f);
            y += 40f + 10f;
            for (int k = 0; k < sectionSizes[sec]; k++, rowIndex++)
            {
                var v = rows[rowIndex];
                if (v.row.hidden) continue;   // (a pack with no store product yet: no gap either)
                float h = LayoutRow(v, width);
                SetTop(v.rt, 0f, y, width, h);
                y += h + 14f;
            }
            y += SectionGap - 14f;
        }
        bool showRestore = ShopCatalog.RestoreVisible;
        restoreRoot.gameObject.SetActive(showRestore);
        if (showRestore)
        {
            float rw = Mathf.Min(width, 520f);
            SetTop(restoreRoot, (width - rw) * .5f, y, rw, ButtonHeight);
            y += ButtonHeight + 16f;
        }
        restoreNote.text = ShopCatalog.RestoreNoteText;
        float rn = NoteHeight(restoreNote, width, 18f);
        SetTop(restoreNote.rectTransform, 0f, y, width, rn);
        y += rn + 24f;
        content.sizeDelta = new Vector2(width, y);
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition);
        // the hint sits left of the buy plates (right-hand column) so its finger strip never covers one
        float btnW = Mathf.Min(ButtonMaxWidth, width * .36f);
        float leftRegion = width - RowPad - btnW;
        float tapW = Mathf.Clamp(leftRegion - 8f, AtlasLogUi.TapUnits, 180f);
        float buttonLeft = -width * .5f + leftRegion;
        hint.Place(Mathf.Min(0f, buttonLeft - 4f - tapW * .5f), tapW);
    }

    float NoteHeight(Text t, float width, float size)
    {
        // wrapped height at the nominal size, floored at one line, capped so a huge note can't eat the screen
        var gen = t.cachedTextGeneratorForLayout;
        var settings = t.GetGenerationSettings(new Vector2(width, 0f));
        settings.resizeTextForBestFit = false;
        settings.fontSize = Mathf.RoundToInt(size);
        float h = gen.GetPreferredHeight(t.text, settings) / Mathf.Max(.01f, t.pixelsPerUnit);
        return Mathf.Clamp(h + 6f, size * 1.6f, size * 6f);
    }

    // The text's wrapped height (canvas units) at `size` in a column `width` wide, without best fit.
    static float WrappedHeight(Text t, float width, int size)
    {
        if (string.IsNullOrEmpty(t.text) || t.font == null) return 0f;
        var settings = t.GetGenerationSettings(new Vector2(width, 0f));
        settings.resizeTextForBestFit = false;
        settings.fontSize = size;
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / Mathf.Max(.01f, t.pixelsPerUnit);
    }

    // Positions a row's parts inside its band; returns the band's height.
    float LayoutRow(RowView v, float width)
    {
        bool paragon = v.row.kind == ShopRowKind.Paragon;
        bool pack = v.row.kind == ShopRowKind.Pack;
        float iconBox = paragon ? 150f : 96f;
        bool booster = v.row.IsBooster;
        bool packSub = pack && !string.IsNullOrEmpty(v.sub.text);   // the dock's highlighted pack has a bonus line
        float h = paragon ? 210f : packSub ? FocusPackRowHeight : pack ? 128f : booster ? BoosterRowHeight : 140f;   // boosters: held line, 2-3 line description, switch
        float btnW = Mathf.Min(ButtonMaxWidth, width * .36f);
        SetRect(v.icon.rectTransform, RowPad, (h - iconBox) * .5f, iconBox, iconBox, v.rt, true);
        v.icon.rectTransform.localScale = Vector3.one;
        float textX = RowPad + iconBox + 16f;
        float textW = Mathf.Max(60f, width - textX - btnW - 2f * RowPad);
        float titleH = 44f;
        float statusH = booster ? StatusHeight : 0f;
        // a pack's tag (BEST VALUE) sits on its own strip over the headline
        bool tagged = pack && v.tagPlate != null && !string.IsNullOrEmpty(v.row.tag);
        float tagH = tagged ? TagHeight + TagGap : 0f;
        if (v.tagPlate != null)
        {
            v.tagPlate.gameObject.SetActive(tagged);
            if (tagged)
            {
                float tagW = Mathf.Min(TagMaxWidth, textW);
                SetRect(v.tagPlate.rectTransform, textX, RowPad, tagW, TagHeight, v.rt, true);
            }
        }
        float subTop = RowPad + titleH + statusH + 2f;
        if (packSub)
        {
            // the dock's highlighted pack: the headline (wrapped as it needs), the bonus line under it, the band grows to fit
            titleH = Mathf.Max(titleH, WrappedHeight(v.title, textW, v.title.fontSize) + 4f);
            subTop = RowPad + tagH + titleH + 2f;
            h = Mathf.Max(h, subTop + WrappedHeight(v.sub, textW, v.sub.fontSize) + 4f + RowPad);
        }
        else if (tagged) h = Mathf.Max(h, RowPad + tagH + titleH + RowPad);
        if (paragon)
        {
            // the Paragon line shrinks to its floor first, then the band grows (narrow / low-dpi views: a skinny column)
            float need = WrappedHeight(v.sub, textW, v.sub.resizeTextMinSize) + 4f;
            h = Mathf.Max(h, subTop + need + RowPad);
        }
        float subH = Mathf.Max(24f, h - subTop - RowPad);
        if (!pack || packSub)
        {
            SetRect(v.title.rectTransform, textX, RowPad + tagH, textW, titleH, v.rt, true);
            SetRect(v.sub.rectTransform, textX, subTop, textW, subH, v.rt, true);
            v.title.alignment = TextAnchor.LowerLeft;
        }
        if (pack && !packSub)
        {
            // pack rows have only the headline, centred on the row (under the tag, when there is one)
            SetRect(v.title.rectTransform, textX, RowPad + tagH, textW, h - 2f * RowPad - tagH, v.rt, true);
            v.title.alignment = TextAnchor.MiddleLeft;
            SetRect(v.sub.rectTransform, textX, h - RowPad, textW, 1f, v.rt, true);
        }
        if (booster)
        {
            // buy plate on top, the switch's finger-sized strip under it (to the band's bottom edge)
            float btnX = width - RowPad - btnW;
            if (v.oddsHit != null)
            {
                // the icon moves up and the ODDS button takes the space under it
                SetRect(v.icon.rectTransform, RowPad, RowPad, iconBox, iconBox, v.rt, true);
                SetRect(v.oddsHit.rectTransform, RowPad, h - ButtonHeight - 2f, iconBox, ButtonHeight, v.rt, true);
            }
            SetRect(v.button.rectTransform, btnX, RowPad, btnW, ButtonHeight, v.rt, true);
            SetRect(v.status.rectTransform, textX, RowPad + titleH, textW, statusH, v.rt, true);
            float hitTop = RowPad + ButtonHeight;
            SetRect(v.switchHit.rectTransform, btnX, hitTop, btnW, h - hitTop, v.rt, true);
            float trackX = btnW - SwitchTrackW - 8f;
            float trackY = (h - hitTop - SwitchTrackH) * .5f;
            SetRect(v.track.rectTransform, trackX, trackY, SwitchTrackW, SwitchTrackH, v.switchHit.rectTransform, true);
            SetRect(v.trackFill.rectTransform, SwitchInset, SwitchInset, SwitchTrackW - 2f * SwitchInset, SwitchTrackH - 2f * SwitchInset, v.track.rectTransform, true);
            PlaceKnob(v);
            SetRect(v.switchLabel.rectTransform, 0f, trackY, Mathf.Max(30f, trackX - 10f), SwitchTrackH, v.switchHit.rectTransform, true);
        }
        else SetRect(v.button.rectTransform, width - RowPad - btnW, (h - ButtonHeight) * .5f, btnW, ButtonHeight, v.rt, true);
        return h;
    }

    // ---- rect helpers: centre-origin placement and top-left placement ----

    static void Place(RectTransform rt, Rect r) { AtlasLogUi.Place(rt, r); }

    // x/y from the parent's top-left, size w x h (parent anchored top-left style).
    static void SetRect(RectTransform rt, float x, float y, float w, float h, Transform parent, bool topLeft = false)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, topLeft ? -y : y - 0f);
        rt.sizeDelta = new Vector2(w, h);
        if (!topLeft)
        {
            // header children: y measured from the bottom of the header strip
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
        }
    }

    // A child of `content`, hung from its top edge: x from the left, y down from the top.
    static void SetTop(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // ------------------------------------------------------------------ input and lifecycle

    void Tapped(RowView v)
    {
        if (v.row.state == ShopRowState.Locked)
        {
            AccountHintToast.Show(ShipUnlocks.LockedMessage(PremiumShips.Paragon));   // the existing gate wording
            return;
        }
        ShopCatalog.Tap(v.row);
        Refresh();   // Buying flips on at once
    }

    void RestoreTapped()
    {
        AppStoreBilling.RestoreAction();
        Refresh();
    }

    void SwitchTapped(RowView v)
    {
        ShopCatalog.TapSwitch(v.row);
        Refresh();
    }

    // Opened from the dock (DockShopLink): once a pack's dust has landed and counted up, the Shop closes by itself.
    public bool ReturnAfterReward { get; set; }
    float returnAt = -1f;

    // Scrolls the list so `pack`'s row is in view (the dock's highlighted pack).
    public void ScrollToPack(SupportPurchase.Pack pack)
    {
        if (pack == null) return;
        Layout();
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].row.pack != pack || rows[i].row.hidden) continue;
            float rowTop = -rows[i].rt.anchoredPosition.y;
            float range = content.sizeDelta.y - viewport.rect.height;
            if (range > 0f) scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((rowTop - 60f) / range);
            return;
        }
    }

    // Scrolls the list so the first row of `kind` is in view (the captures, the Rez row far down the list).
    public void ScrollToKind(ShopRowKind kind)
    {
        Layout();
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].row.kind != kind || rows[i].row.hidden) continue;
            float rowTop = -rows[i].rt.anchoredPosition.y;
            float range = content.sizeDelta.y - viewport.rect.height;
            if (range > 0f) scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((rowTop - 60f) / range);
            return;
        }
    }

    public bool RowFocused(int i) { return rows[i].row.focus; }
    public Color RowBand(int i) { return rows[i].band.color; }

    // Test seam: whether the auto-return is waiting (the count-up done, the short beat running).
    public bool ReturnArmed { get { return returnAt >= 0f; } }

    void TickReturn(float now)
    {
        if (!ReturnAfterReward || pending || FxActive) { if (!ReturnAfterReward) returnAt = -1f; return; }
        if (returnAt < 0f) { returnAt = now + ReturnSeconds; return; }
        if (now >= returnAt) Close();
    }

    // Steps the auto-return by hand (tests).
    public void StepReturn(float now) { TickReturn(now); }

    void Show()
    {
        if (open) return;
        open = true;
        ReturnAfterReward = false;
        returnAt = -1f;
        gameObject.SetActive(true);
        HideMenu(true);
        // over the Space Dock (GET STAR DUST) the dock's own header and HUD sit on other canvases: a near-solid scrim covers them
        if (scrim != null) { var sc = scrim.color; sc.a = DockShopLink.Linked ? DockScrimAlpha : MenuScrimAlpha; scrim.color = sc; }
        BackNavigator.Register(this, OnBackPressed);
        RemoveAdsPurchase.Changed += OnChanged;
        ParagonPurchase.Changed += OnChanged;
        SupportPurchase.Changed += OnChanged;
        SupportPurchase.Rewarded += OnRewarded;
        ShopCatalog.AdRewarded += OnAdRewarded;
        DeveloperUnlocks.Changed += OnChanged;
        Boosters.Changed += OnChanged;
        RezPurchase.Changed += OnChanged;
        RezStore.Changed += OnChanged;
        Refresh();
        scroll.verticalNormalizedPosition = 1f;
        hint.Cancel();
        hint.Snap();
        if (PlayerPrefs.GetInt(PeekedKey, 0) == 0)
        {
            PlayerPrefs.SetInt(PeekedKey, 1);
            hint.Peek();   // once ever: a small bounce down and back shows the list scrolls
        }
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        ReturnAfterReward = false;
        returnAt = -1f;
        EndFx();
        if (odds != null) odds.Close();
        BackNavigator.Unregister(this);
        RemoveAdsPurchase.Changed -= OnChanged;
        ParagonPurchase.Changed -= OnChanged;
        SupportPurchase.Changed -= OnChanged;
        SupportPurchase.Rewarded -= OnRewarded;
        ShopCatalog.AdRewarded -= OnAdRewarded;
        DeveloperUnlocks.Changed -= OnChanged;
        Boosters.Changed -= OnChanged;
        RezPurchase.Changed -= OnChanged;
        RezStore.Changed -= OnChanged;
        gameObject.SetActive(false);
        HideMenu(false);
        var handler = Closed;
        if (handler != null) handler();
    }

    // The home menu's own rows are covered while the Shop is up (its scrim lets the star backdrop show).
    CanvasGroup menuGroup;
    float menuAlpha = 1f;
    void HideMenu(bool hide)
    {
        if (hide)
        {
            var menu = SceneUtil.FindAny("MainMenuCanvas");
            if (menu == null) return;
            if (!menu.TryGetComponent(out menuGroup)) menuGroup = menu.AddComponent<CanvasGroup>();
            menuAlpha = menuGroup.alpha;
            menuGroup.alpha = 0f;
        }
        else if (menuGroup != null) { menuGroup.alpha = menuAlpha; menuGroup = null; }
    }

    // BackNavigator layer: Back closes the Shop (one level), never falls through to quit.
    bool OnBackPressed()
    {
        if (!open) return false;
        Close();
        return true;
    }

    // A panel whose scene was unloaded outside play (edit-mode suites never run OnDestroy) is a destroyed
    // object still on the static events: drop it instead of painting its dead texts.
    void OnChanged() { if (this == null) { Unsubscribe(); return; } if (open) Refresh(); }
    // A Star Dust pack was granted (paid + saved): the same burst and count-up as the ad, from that pack's row.
    void OnRewarded(int amount) { if (this == null) { Unsubscribe(); return; } if (!open) return; Refresh(); RequestReward(amount, true); }

    // ---- the watch-ad reward flourish ----

    public bool FxActive { get { return fx != null && fx.Active; } }
    public int DustShown { get { return pending ? pendingFrom : FxActive ? fx.Displayed : Mathf.FloorToInt(StarDustLedger.Saved); } }

    // The reward is saved the moment the SDK calls back, but on a phone that is BEFORE the fullscreen ad closes (and the
    // app is paused / unfocused while it is up), so playing then runs the whole flourish behind the ad. A reward is
    // queued instead and starts once no ad is on screen AND the app has focus, after a short settle; the total keeps
    // showing the pre-reward balance meanwhile.
    public static System.Func<bool> RewardGate = () => !AdManager.ShowInProgress && Application.isFocused;
    public const float MaxStep = .05f;       // a long frame (resume after an ad) cannot skip the flourish
    public const float SettleSeconds = .25f;
    bool pending, pendingPack;
    int pendingFrom;
    float pendingAmount, settle;
    public bool RewardPending { get { return pending; } }

    void RequestReward(float amount, bool pack)
    {
        if (!pending && RewardGate())
        {
            PlayReward(amount, pack);
            return;
        }
        if (!pending)
        {
            int to = Mathf.FloorToInt(StarDustLedger.Saved);
            pendingFrom = FxActive ? fx.Displayed : to - Mathf.RoundToInt(amount);
            if (FxActive) fx.Finish();
            pending = true;
        }
        pendingAmount = amount; pendingPack = pack; settle = 0f;
        PaintDust();
    }
    public ShopDustFx Fx { get { return fx; } }

    // The ad's 50 dust is already saved. Plays the burst at the ad row and walks the shown total up to the saved balance.
    void OnAdRewarded(float amount)
    {
        if (this == null) { Unsubscribe(); return; }
        if (!open) return;
        RequestReward(amount, false);
    }

    // Public so a test (or a rig) can play it without an ad.
    public void PlayReward(float amount, bool pack = false)
    {
        if (!open) return;
        int to = Mathf.FloorToInt(StarDustLedger.Saved);
        int from = pending ? pendingFrom : FxActive ? fx.Displayed : to - Mathf.RoundToInt(amount);
        pending = false;
        if (fx == null)
        {
            var layer = AtlasLogUi.NewRect("DustFx", canvas.transform);
            AtlasLogUi.Stretch(layer);
            fx = new ShopDustFx(layer);
        }
        fx.LayerRect.SetAsLastSibling();
        // the burst sits on the row that paid: the ad row, or the pack that was bought
        RectTransform from_ = null;
        for (int i = 0; i < rows.Count && from_ == null; i++)
        {
            var r = rows[i].row;
            if (pack ? (r.pack != null && (r.pack.dust == Mathf.RoundToInt(amount) || r.focus && r.pack.dust + r.bonus == Mathf.RoundToInt(amount))) : r.kind == (Mathf.Approximately(amount, ShopCatalog.QuickAdDust) ? ShopRowKind.QuickAd : ShopRowKind.WatchAd)) from_ = rows[i].button.rectTransform;
        }
        if (from_ == null) from_ = panel;
        fx.Begin(LocalOf(from_), LocalOf(dust.rectTransform), from, to, dustIcon.sprite);
        PaintDust();
    }

    Vector2 LocalOf(RectTransform rt)
    {
        var layer = fx.LayerRect;
        Vector3 w = rt.TransformPoint(rt.rect.center);
        return layer.InverseTransformPoint(w);
    }

    // Advances the flourish (the panel's Update does this each frame; tests drive it by hand).
    public void StepFx(float dt) { TickFx(dt); }

    void TickFx(float dt)
    {
        dt = Mathf.Min(dt, MaxStep);
        if (pending)
        {
            if (!RewardGate()) { settle = 0f; return; }
            settle += dt;
            if (settle >= SettleSeconds) PlayReward(pendingAmount, pendingPack);
            return;
        }
        if (fx == null || !fx.Active) return;
        fx.Step(dt);
        PaintDust();
    }

    // Leaves the Shop (or is destroyed) mid-flight: the balance is already saved, so just snap the display.
    void EndFx()
    {
        pending = false;
        if (fx == null) { if (dust != null) PaintDust(); return; }
        fx.Finish();
        if (dust != null) PaintDust();
    }

    // The total: the true saved balance, or the count-up's current step while the flourish runs; pulses on each landing.
    void PaintDust()
    {
        if (dust == null) return;
        dust.text = DustShown.ToString("N0");
        float s = FxActive ? fx.Pulse : 1f;
        var rt = dust.rectTransform;
        rt.localScale = new Vector3(s, s, 1f);
        float shift = (s - 1f) * rt.rect.width * .5f;   // keep the right edge (the number's end) where it is
        var pos = rt.anchoredPosition;
        pos.x += pulseShift - shift;
        rt.anchoredPosition = pos;
        pulseShift = shift;
        if (dustIcon != null) dustIcon.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    void Unsubscribe()
    {
        RemoveAdsPurchase.Changed -= OnChanged;
        ParagonPurchase.Changed -= OnChanged;
        SupportPurchase.Changed -= OnChanged;
        SupportPurchase.Rewarded -= OnRewarded;
        ShopCatalog.AdRewarded -= OnAdRewarded;
        DeveloperUnlocks.Changed -= OnChanged;
        Boosters.Changed -= OnChanged;
        RezPurchase.Changed -= OnChanged;
        RezStore.Changed -= OnChanged;
    }

    void OnDestroy()
    {
        EndFx();
        HideMenu(false);
        BackNavigator.Unregister(this);
        Unsubscribe();
        if (instance == this) instance = null;
        // destroyed while open (its scene unloaded): it closed all the same (the dock's GET STAR DUST link ends with it)
        if (open) { open = false; var handler = Closed; if (handler != null) handler(); }
    }

    // What the rows would show right now, read FRESH from the catalog (not the painted rows), so the poll sees a store answer, a
    // booster's time or charges, or its switch changing without an event.
    string Signature() { return Signature(ShopCatalog.Rows()); }

    static string Signature(List<ShopRow> fresh)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var r in fresh)
            sb.Append((int)r.state).Append(r.button).Append(r.title).Append(r.status).Append(r.switchedOn ? '1' : '0').Append(r.hidden ? 'h' : 's').Append('|');
        sb.Append(AppleStoreRouter.Restoring ? 'R' : 'r').Append(Mathf.FloorToInt(StarDustLedger.Saved));
        return sb.ToString();
    }

    void OnRectTransformDimensionsChange() { dirty = true; }

    void Update()
    {
        if (!open) return;
        TickFx(Time.unscaledDeltaTime);
        TickReturn(Time.unscaledTime);
        if (!open) return;
        hint.Tick(Time.unscaledDeltaTime);
        // The store answers without an event for some changes (a cancelled sheet clears Buying): poll cheaply.
        if (Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollSeconds;
            if (Signature() != signature) { Refresh(); return; }
        }
        var size = ((RectTransform)canvas.transform).rect.size;
        if (dirty || size != lastSize || AtlasLogUi.SafeAreaUnits(canvas) != lastSafe) { Layout(); if (odds != null) odds.Layout(); }
    }
}
