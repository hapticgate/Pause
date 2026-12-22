using UnityEngine;
using UnityEngine.UI;

// THE SHIP PREVIEW at the top of the dock card: a looping, muted clip of the selected ship (PreviewVideoView) with three tabs --
// ULT (its ultimate as it ships), ULT MAX (the ultimate fully upgraded) and POWER (its secret power) -- and the selected tab's
// name and card text beside it. The clip ids are PreviewClips.ShipUltimate / ShipPower; the files are dropped in
// StreamingAssets/PreviewVideos (docs/preview-videos.md). A tab with no clip shipped falls back to what the card showed before the
// videos: the small flipbook of the ship's attack / power strips (PowerPreview), which then alternates ULT / POWER by itself until
// a tab is tapped. The clip plays only while the card is up: hiding the card disables the view, which frees the shared player.
//
// Layout (canvas units, the card is PanelWidth wide): the frame on the left (PreviewFrameW x PreviewFrameH, the clip's portrait
// shape), the tabs side by side on its right, then the tab's name, its line (up to four lines) and, on POWER, what sets it off.
public partial class DockPopup
{
    public const int TabUltimate = 0, TabMaxed = 1, TabPower = 2, TabCount = 3;
    public const float PreviewAutoSeconds = 3f;
    public const float PreviewFrameW = 90f, PreviewFrameH = 124f, PreviewFrameTop = 8f, PreviewColGap = 8f;
    public const float PreviewTabH = 22f, PreviewTabGap = 3f;
    // The ship's signature starter drone (DroneStarters; DockPopup.Loadout.cs) is one 16-unit line under the clip frame, full width.
    public const float StarterRowHeight = 16f, StarterRowTop = PreviewFrameTop + PreviewFrameH + 5f;
    public const float PreviewHeight = StarterRowTop + StarterRowHeight + 3f;
    public const int PreviewTextSize = 11;   // the card's text floor (SmallSize - 1)
    static readonly string[] previewTabLabels = { "ULT", "ULT MAX", "POWER" };

    RectTransform previewRoot, previewArtRect;
    Image previewArt;
    Vector2 previewArtAt;
    int previewSkinSeen = -1;   // the skin whose attack art the flipbook holds (Special skins can have their own strips)
    Text previewName, previewLine, powerNameText, powerLineText, triggerText;
    readonly Image[] previewChips = new Image[TabCount];
    readonly Text[] previewChipLabels = new Text[TabCount];
    PreviewVideoView previewVideo;
    Button previewTap;
    // [0] ultimate (attack), [1] power; each the ship's PowerPreview plan, cells end to end (the fallback flipbook).
    readonly Sprite[][] previewCells = { new Sprite[PowerPreview.Cells], new Sprite[PowerPreview.Cells] };
    int previewShip = -1, previewTab;
    bool previewSkinVariant;   // the shown skin draws its own attack art (a Special's _special strips): the ship's clips would show the other skin
    bool previewAuto = true;
    float previewKindAt, previewClockAt;
    int previewTick = -2;

    public RectTransform PreviewArtRect { get { return previewArtRect; } }
    public RectTransform PreviewRect { get { return previewRoot; } }
    public PreviewVideoView PreviewClipView { get { return previewVideo; } }
    public int PreviewTab { get { return previewTab; } }
    public string PreviewClipId { get { return previewVideo != null ? previewVideo.ClipId : null; } }
    public bool PreviewShowsPower { get { return previewTab == TabPower; } }
    public bool PreviewAutoAlternates { get { return previewAuto; } }
    public string PreviewName { get { var t = previewTab == TabPower ? powerNameText : previewName; return t != null ? t.text : ""; } }
    public string PreviewLine { get { var t = previewTab == TabPower ? powerLineText : previewLine; return t != null ? t.text : ""; } }
    // the ultimate's and the power's texts (the shown tab's are the visible ones)
    public string AttackNameText { get { return previewName != null ? previewName.text : ""; } }
    public string AttackLineText { get { return previewLine != null ? previewLine.text : ""; } }
    public string PowerNameText { get { return powerNameText != null ? powerNameText.text : ""; } }
    public string PowerLineText { get { return powerLineText != null ? powerLineText.text : ""; } }
    public string TriggerText { get { return triggerText != null ? triggerText.text : ""; } }
    // The fallback flipbook's frame (null while a clip plays).
    public Sprite PreviewSprite { get { return previewArt != null && previewArt.enabled && previewArt.gameObject.activeSelf ? previewArt.sprite : null; } }
    public Image PreviewTabChip(int tab) { return previewChips[tab]; }

    // The ULT MAX tab's card text: every upgrade the ship's colours add, in order.
    public static string MaxedLine(int ship)
    {
        string line = PowerPreview.Line(ship, false);
        if (!ShipWeaponUpgrades.Has(ship)) return line;
        var sb = new System.Text.StringBuilder("ALL " + ShipWeaponUpgrades.MaxLevel + " UPGRADES: ");
        for (int level = 1; level <= ShipWeaponUpgrades.MaxLevel; level++)
        {
            if (level > 1) sb.Append(", ");
            var step = ShipWeaponUpgrades.Step(ship, level);
            string text = ShipWeaponUpgrades.StepText(ship, level);   // the label and the drone bonus the step adds
            sb.Append(text);
            // a step that only says what it adds (the Ninja's +1 STAR) still trims the cooldown
            if (step.cooldownCut > 0f && !step.label.Contains("COOLDOWN")) sb.Append(", -").Append(Mathf.RoundToInt(step.cooldownCut * 100f)).Append("% COOLDOWN");
        }
        return sb.ToString();
    }

    void BuildPreview()
    {
        previewRoot = Rect("Preview", panel);
        Place(previewRoot, new Vector2(.5f, 1f), Vector2.zero, new Vector2(PanelWidth, PreviewHeight), new Vector2(.5f, 1f));
        // the clip's frame: a cyan rim and an ink body, both the dock's button art; a tap opens the clip enlarged (PreviewEnlarge; the tabs are the chips)
        var rim = Rect("Rim", previewRoot);
        Place(rim, new Vector2(0f, 1f), new Vector2(Pad, -PreviewFrameTop), new Vector2(PreviewFrameW, PreviewFrameH), new Vector2(0f, 1f));
        var rimImage = rim.gameObject.AddComponent<Image>();
        rimImage.sprite = DockArt.Get("button", 8f);
        rimImage.type = Image.Type.Sliced;
        rimImage.color = AkiraPalette.WithAlpha(AkiraPalette.Cyan, .55f);
        rimImage.raycastTarget = true;
        var tap = rim.gameObject.AddComponent<Button>();
        tap.targetGraphic = rimImage;
        tap.transition = Selectable.Transition.None;
        tap.onClick.AddListener(TapPreviewFrame);
        previewTap = tap;
        var inner = Rect("Inner", rim);
        Stretch(inner);
        inner.offsetMin = new Vector2(2f, 2f);
        inner.offsetMax = new Vector2(-2f, -2f);
        var innerImage = inner.gameObject.AddComponent<Image>();
        innerImage.sprite = DockArt.Get("button", 8f);
        innerImage.type = Image.Type.Sliced;
        innerImage.color = new Color(.03f, .04f, .10f, 1f);
        innerImage.raycastTarget = false;
        // the flipbook may be scaled past the frame (PowerPreview.Fit): clip it, and the clip, to the frame
        var clip = Rect("Clip", rim);
        Stretch(clip);
        clip.offsetMin = new Vector2(3f, 3f);
        clip.offsetMax = new Vector2(-3f, -3f);
        clip.gameObject.AddComponent<RectMask2D>();
        var art = Rect("Art", clip);
        previewArtRect = art;
        Place(art, new Vector2(.5f, .5f), Vector2.zero, new Vector2(PreviewFrameW - 6f, PreviewFrameW - 6f), new Vector2(.5f, .5f));
        previewArt = art.gameObject.AddComponent<Image>();
        previewArt.preserveAspect = true;
        previewArt.raycastTarget = false;
        previewArt.enabled = false;
        previewVideo = PreviewVideoView.Create(clip, "Video", art.gameObject);

        // the tabs
        float x0 = Pad + PreviewFrameW + PreviewColGap;
        float colW = PanelWidth - x0 - Pad;
        float tabW = (colW - (TabCount - 1) * PreviewTabGap) / TabCount;
        for (int k = 0; k < TabCount; k++)
        {
            int tab = k;
            var chip = Rect(k == TabUltimate ? "TabUltimate" : k == TabMaxed ? "TabMaxed" : "TabPower", previewRoot);
            Place(chip, new Vector2(0f, 1f), new Vector2(x0 + k * (tabW + PreviewTabGap), -PreviewFrameTop), new Vector2(tabW, PreviewTabH), new Vector2(0f, 1f));
            var image = chip.gameObject.AddComponent<Image>();
            image.sprite = DockArt.Get("button", 8f);
            image.type = Image.Type.Sliced;
            // finger-sized: HitUnits tall (the chip is centred in it), a hair wider than drawn
            image.raycastPadding = new Vector4(-1f, -(HitUnits - PreviewTabH) * .5f, -1f, -(HitUnits - PreviewTabH) * .5f);
            var button = chip.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { previewAuto = false; SetPreviewTab(tab); });
            var label = Label("Label", chip, font, 12, TextAnchor.MiddleCenter, AkiraPalette.Ink);
            label.text = previewTabLabels[k];
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            OneSizeText.Apply(label, 11, 12);
            Stretch(label.rectTransform);
            previewChips[k] = image;
            previewChipLabels[k] = label;
        }

        // the shown tab's text: ULT / ULT MAX share the ultimate's block (gold), POWER has its own (cyan) and its trigger
        float top = PreviewFrameTop + PreviewTabH + 6f;
        previewName = InfoName("AttackName", top, DockArt.Gold, colW, x0);
        previewLine = InfoLine("AttackLine", top + 15f, colW, x0, 80f);   // no trigger under it: six lines
        powerNameText = InfoName("PowerName", top, DockArt.Cyan, colW, x0);
        powerLineText = InfoLine("PowerLine", top + 15f, colW, x0, 56f);   // four lines, then the trigger's two
        triggerText = Label("PowerTrigger", previewRoot, font, PreviewTextSize, TextAnchor.UpperLeft, AkiraPalette.Muted);
        triggerText.horizontalOverflow = HorizontalWrapMode.Wrap;
        triggerText.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(triggerText, PreviewTextSize, PreviewTextSize);
        Place(triggerText.rectTransform, new Vector2(0f, 1f), new Vector2(x0, -(top + 15f + 56f)), new Vector2(colW, 26f), new Vector2(0f, 1f));
        BuildStarterRow();
    }

    Text InfoName(string name, float top, Color colour, float w, float x)
    {
        var t = Label(name, previewRoot, font, SmallSize + 1, TextAnchor.MiddleLeft, colour);
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(t, PreviewTextSize, SmallSize + 1);
        Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, -top), new Vector2(w, 14f), new Vector2(0f, 1f));
        return t;
    }

    Text InfoLine(string name, float top, float w, float x, float h)
    {
        var t = Label(name, previewRoot, font, PreviewTextSize, TextAnchor.UpperLeft, AkiraPalette.Muted);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(t, PreviewTextSize, PreviewTextSize);
        Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, -top), new Vector2(w, h), new Vector2(0f, 1f));
        return t;
    }

    // A new ship (or the card just opened): reload its flipbook cells, start on the ultimate, and alternate on its own again
    // (only matters for a tab with no clip).
    void ResetPreview()
    {
        previewShip = ShipIndex;
        previewSkinSeen = ShipSkins.Shown(ShipIndex);
        PowerPreview.Fill(ShipIndex, false, previewCells[0]);
        PowerPreview.Fill(ShipIndex, true, previewCells[1]);
        previewAuto = true;
        previewSkinVariant = false;
        previewKindAt = Time.unscaledTime;
        ApplyPreviewTab(TabUltimate);
    }

    // A tap on a tab (or the frame): that tab, and no more auto-alternation.
    void SetPreviewTab(int tab)
    {
        previewAuto = false;
        if (previewTab != tab || previewShip < 0) ApplyPreviewTab(tab);
    }

    // A tap on the mini clip: it opens enlarged, over everything, until a tap anywhere or Back.
    public void TapPreviewFrame() { PreviewEnlarge.Open(previewVideo, previewArt); }
    public Button PreviewTapButton { get { return previewTap; } }

    public void TapPreviewTab(int tab) { SetPreviewTab(Mathf.Clamp(tab, 0, TabCount - 1)); }
    public void TapPreviewChip(bool power) { SetPreviewTab(power ? TabPower : TabUltimate); }

    string ClipFor(int tab)
    {
        return tab == TabPower ? PreviewClips.ShipPower(ShipIndex) : PreviewClips.ShipUltimate(ShipIndex, tab == TabMaxed);
    }

    void ApplyPreviewTab(int tab)
    {
        previewTab = tab;
        bool power = tab == TabPower;
        previewClockAt = Time.unscaledTime;
        previewTick = -2;
        Vector2 artSize, artAt;
        PowerPreview.Fit(ShipIndex, power, previewCells[power ? 1 : 0], PreviewFrameH - 6f, PreviewFrameW - 6f, out artSize, out artAt);
        previewArtRect.sizeDelta = artSize;
        previewArtRect.anchoredPosition = artAt;
        previewArtAt = artAt;
        previewName.text = PowerPreview.Name(ShipIndex, false);
        previewLine.text = tab == TabMaxed ? MaxedLine(ShipIndex) : PowerPreview.Line(ShipIndex, false);
        powerNameText.text = PowerPreview.Name(ShipIndex, true);
        powerLineText.text = PowerPreview.Line(ShipIndex, true);
        triggerText.text = "POWER FIRES  " + ShipLoadoutTable.TriggerLine(ShipLoadoutTable.For(ShipIndex)).ToUpperInvariant();
        previewName.gameObject.SetActive(!power);
        previewLine.gameObject.SetActive(!power);
        powerNameText.gameObject.SetActive(power);
        powerLineText.gameObject.SetActive(power);
        triggerText.gameObject.SetActive(power);
        for (int k = 0; k < TabCount; k++)
        {
            bool on = k == tab;
            previewChips[k].color = on ? DockArt.Cyan : new Color(.12f, .15f, .28f, 1f);
            previewChipLabels[k].color = on ? DockArt.Ink : AkiraPalette.Muted;
        }
        previewVideo.SetClip(previewSkinVariant ? null : ClipFor(tab));
        TickPreview(Time.unscaledTime);
    }

    void TickPreview(float now)
    {
        if (previewShip < 0) return;
        int skinNow = ShipSkins.Shown(ShipIndex);
        if (skinNow != previewSkinSeen)
        {
            // a swatch was tapped: the shown skin may have its own attack art. The ship's clips show the other skin, so a skin
            // whose strips differ plays the flipbook (which resolves the skin) instead of the clip.
            previewSkinSeen = skinNow;
            var before0 = previewCells[0][0];
            var before1 = previewCells[1][0];
            PowerPreview.Fill(ShipIndex, false, previewCells[0]);
            PowerPreview.Fill(ShipIndex, true, previewCells[1]);
            previewTick = -2;
            previewSkinVariant = skinNow != 0 && (before0 != previewCells[0][0] || before1 != previewCells[1][0]);
            if (previewVideo != null) previewVideo.SetClip(previewSkinVariant ? null : ClipFor(previewTab));
        }
        // a clip playing is all that is drawn: no flipbook work
        if (previewVideo != null && previewVideo.Playing) return;
        // a tab with no clip alternates the flipbook ULT / POWER on its own; a tab with a clip stays put
        if (previewAuto && !(previewVideo != null && previewVideo.HasClip) && now - previewKindAt >= PreviewAutoSeconds)
        {
            previewKindAt = now;
            bool toPower = previewTab != TabPower;
            ApplyPreviewTab(toPower ? TabPower : TabUltimate);
            previewAuto = true;   // ApplyPreviewTab leaves the flag alone; kept explicit: only a tap stops the alternation
            return;
        }
        bool power = previewTab == TabPower;
        var seq = PowerPreview.Sequence(ShipIndex, power);
        int tick = (int)((now - previewClockAt) * PowerPreview.Fps) % seq.Length;
        if (tick < 0 || tick == previewTick) return;
        previewTick = tick;
        int cell = seq[tick];
        var sprite = cell >= 0 ? previewCells[power ? 1 : 0][cell] : null;
        previewArt.sprite = sprite;
        previewArt.enabled = sprite != null;
        // the wave and the gust travel up the frame instead of sitting as a thin smudge
        if (!power && PowerPreview.Rises(ShipIndex))
            previewArtRect.anchoredPosition = previewArtAt + Vector2.up * PowerPreview.RiseOffset(ShipIndex, tick, PreviewFrameH);
    }
}
