using UnityEngine;
using UnityEngine.UI;

// LIMIT BREAK in the dock card (ShipLimitBreak). Once a ship has its final upgrade the weapon row has nothing left to show
// (four lit pips and MAX), so it turns into the LIMIT row: the title in the break's electric blue, then two chips, +HEART and
// +DRONE, each with the next step's price (MAX once that ladder is done). Tapping a chip PREVIEWS that step the way a swatch
// previews a colour: the chip lights, the header badge reads e.g. "5+1", the status shows the price and the action button
// reads LIMIT BREAK (the ship's first step) or BUY. The action buys it (SpaceDock.BuyLimit); a swatch tap or Back drops it.
// While the ship has never been broken (LimitBreakCue.ShowsFor) the row is PROMOTED: an electric frame breathes round it, a
// highlight sweeps across the chips, both chips' rings breathe until one is tapped, and a previewed first break sweeps the
// LIMIT BREAK button too. All of it steps from LateUpdate on pure functions of time (TickLimitCue): nothing allocates.
public partial class DockPopup
{
    public System.Action<int, ShipLimitBreak.Kind> onLimit;      // (ship, kind) chip tapped
    public System.Action<int, ShipLimitBreak.Kind> onBuyLimit;   // (ship, kind) the action on a previewed step

    public class LimitChip
    {
        public RectTransform root;
        public Image plate, ring, icon, hit;
        public Text price;
        public Button button;
        public bool maxed;
    }

    RectTransform limitRow;
    Text limitTitle;
    readonly LimitChip[] limitChips = new LimitChip[2];

    // -1: no step previewed; else the ShipLimitBreak.Kind shown on the action button.
    public int LimitPreview { get; private set; } = -1;
    public bool LimitRowVisible => limitRow != null && limitRow.gameObject.activeInHierarchy;
    // Shown in the card's layout (CurrentHeightUnits), whether or not the card itself is active yet.
    bool LimitRowOn => SkinRowVisible && limitRow != null && limitRow.gameObject.activeSelf;
    public LimitChip LimitChipFor(ShipLimitBreak.Kind kind) => limitChips[(int)kind];
    public string LimitChipText(ShipLimitBreak.Kind kind) => limitChips[(int)kind] != null ? limitChips[(int)kind].price.text : "";

    // What the purchase smash (LimitBreakSmash) animates: the card root (its FX layer lives there), the LIMIT row and its title
    // (the first break cracks them open) and the header badge a step lands in (hearts or drones).
    public RectTransform Root => (RectTransform)transform;
    public RectTransform LimitRowRect => limitRow;
    public RectTransform LimitTitleRect => limitTitle != null ? limitTitle.rectTransform : null;
    public RectTransform LimitBadge(ShipLimitBreak.Kind kind) => kind == ShipLimitBreak.Kind.Heart ? livesBadge : droneBadge;

    // The LIMIT row is finger-sized (1.3.0): +HEART / +DRONE are the card's only small buttons, so they get a full 48 dp
    // touch target and bigger type and icons than the weapon row they replace. The row is LimitRowExtra taller than the
    // weapon row's slot and the card grows by that while it shows (CurrentHeightUnits, TallestHeight), pushing the START
    // SPEED line down; the action button stays bottom-anchored. Body layout (units from the body's top):
    //   swatch slots' touch reach ends at SkinRowTop + SkinRowHeight / 2 + HitUnits / 2 = 115.2
    //   the row: 117..157 (LimitRowGap below the swatch row); the chips drawn 121..153 (LimitChipH 32)
    //   the chips' touch: 116..172.5 = HitUnits (48 dp at PopupScale), LimitHitAbove over the chip, the rest below it
    //     (over the inert START SPEED line), clear of the swatch slots above and the action's touch (from 175.8) below
    public const float LimitRowExtra = 16f;
    public const float LimitRowGap = 5f;
    public const float LimitRowH = WeaponRowHeight + LimitRowExtra - LimitRowGap - 1f;   // 40
    public const float LimitChipH = 32f;
    public const float LimitHitAbove = 5f;
    public const float LimitHitBelow = HitUnits - LimitChipH - LimitHitAbove;
    public const float LimitIconSize = 18f;
    public const int LimitTextSize = 14;
    public const string LimitButtonText = ShipLimitBreak.Title;
    static readonly Color LimitPlate = new Color(.05f, .09f, .16f, .95f);

    void BuildLimitRow()
    {
        float rowW = PanelWidth - 2f * Pad;
        limitRow = Rect("Limit", skinRow);
        Place(limitRow, new Vector2(.5f, 1f), new Vector2(0f, -SkinRowHeight - LimitRowGap), new Vector2(rowW, LimitRowH), new Vector2(.5f, 1f));
        limitTitle = Label("Title", limitRow, font, LimitTextSize, TextAnchor.MiddleLeft, ShipLimitBreak.Electric);
        limitTitle.fontStyle = FontStyle.Bold;
        limitTitle.text = ShipLimitBreak.RowTitle;
        Place(limitTitle.rectTransform, new Vector2(0f, .5f), Vector2.zero, new Vector2(PipX - 4f, LimitRowH), new Vector2(0f, .5f));
        float chipsW = rowW - PipX, chipW = (chipsW - 6f) * .5f;
        for (int k = 0; k < limitChips.Length; k++)
        {
            var kind = (ShipLimitBreak.Kind)k;
            var c = new LimitChip();
            c.root = Rect(kind + "Chip", limitRow);
            Place(c.root, new Vector2(0f, .5f), new Vector2(PipX + k * (chipW + 6f), 0f), new Vector2(chipW, LimitChipH), new Vector2(0f, .5f));
            c.hit = c.root.gameObject.AddComponent<Image>();
            c.hit.color = new Color(0f, 0f, 0f, 0f);
            c.hit.raycastTarget = true;
            // a finger-sized target: HitUnits (48 dp) tall, LimitHitAbove over the drawn chip and the rest under it
            c.hit.raycastPadding = new Vector4(0f, -LimitHitBelow, 0f, -LimitHitAbove);
            c.ring = ChipImage(c.root, "Ring", DockArt.Get("chip", 6f), Vector2.zero);
            c.ring.type = Image.Type.Sliced;
            c.ring.rectTransform.sizeDelta = new Vector2(4f, 4f);
            Stretch(c.ring.rectTransform); c.ring.rectTransform.offsetMin = new Vector2(-2f, -2f); c.ring.rectTransform.offsetMax = new Vector2(2f, 2f);
            c.plate = ChipImage(c.root, "Plate", DockArt.Get("chip", 6f), Vector2.zero);
            c.plate.type = Image.Type.Sliced;
            Stretch(c.plate.rectTransform);
            c.plate.color = LimitPlate;
            c.icon = ChipImage(c.root, "Icon", kind == ShipLimitBreak.Kind.Heart ? DockLoadoutArt.Heart : DockLoadoutArt.Drone, new Vector2(LimitIconSize, LimitIconSize));
            c.icon.preserveAspect = true;
            Place(c.icon.rectTransform, new Vector2(0f, .5f), new Vector2(7f, 0f), new Vector2(LimitIconSize, LimitIconSize), new Vector2(0f, .5f));
            c.price = Label("Price", c.root, font, LimitTextSize, TextAnchor.MiddleRight, DockArt.Gold);
            c.price.horizontalOverflow = HorizontalWrapMode.Wrap;
            c.price.verticalOverflow = VerticalWrapMode.Truncate;
            OneSizeText.Apply(c.price, PriceMinSize, LimitTextSize);
            Place(c.price.rectTransform, new Vector2(1f, .5f), new Vector2(-7f, 0f), new Vector2(chipW - LimitIconSize - 16f, LimitChipH - 4f), new Vector2(1f, .5f));
            c.button = c.root.gameObject.AddComponent<Button>();
            c.button.targetGraphic = c.hit;
            c.button.transition = Selectable.Transition.None;
            c.button.onClick.AddListener(() => LimitClicked(kind));
            CelPress.AddTo(c.root.gameObject);
            limitChips[k] = c;
        }
        BuildLimitCue();
        limitRow.gameObject.SetActive(false);
    }

    // ---- the "LIMIT BREAK available" cue (LimitBreakCue) ----
    readonly Image[] limitEdges = new Image[4];
    RectTransform limitSweepClip, limitSweepBar, buttonSweepClip, buttonSweepBar;
    Image limitSweepImage, buttonSweepImage;
    public const float CueEdge = 1.5f, CueEdgeOut = 1f, SweepBarW = 14f;

    // The row is promoted (the ship shows the cue), and the action button sweeps (a previewed first break).
    public bool LimitCueOn { get; private set; }
    public bool LimitButtonSweepOn { get; private set; }
    public float LimitCueLevel { get; private set; }
    public Image LimitCueEdge(int i) => limitEdges[i];
    public RectTransform LimitSweepBar => limitSweepBar;

    void BuildLimitCue()
    {
        // four crisp edges just outside the row: bottom, top, left, right
        for (int i = 0; i < 4; i++)
        {
            var rt = Rect("CueEdge" + i, limitRow);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = LimitBreakCue.White;
            img.raycastTarget = false;
            img.color = ShipLimitBreak.Electric;
            bool horizontal = i < 2;
            rt.anchorMin = horizontal ? new Vector2(0f, i) : new Vector2(i - 2, 0f);
            rt.anchorMax = horizontal ? new Vector2(1f, i) : new Vector2(i - 2, 1f);
            rt.pivot = new Vector2(.5f, .5f);
            float o = CueEdgeOut + CueEdge * .5f;
            if (horizontal)
            {
                rt.offsetMin = new Vector2(-CueEdgeOut - CueEdge, (i == 0 ? -o : o) - CueEdge * .5f);
                rt.offsetMax = new Vector2(CueEdgeOut + CueEdge, (i == 0 ? -o : o) + CueEdge * .5f);
            }
            else
            {
                rt.offsetMin = new Vector2((i == 2 ? -o : o) - CueEdge * .5f, -CueEdgeOut);
                rt.offsetMax = new Vector2((i == 2 ? -o : o) + CueEdge * .5f, CueEdgeOut);
            }
            rt.gameObject.SetActive(false);
            limitEdges[i] = img;
        }
        float rowW = PanelWidth - 2f * Pad;
        limitSweepClip = Rect("CueSweep", limitRow);
        Place(limitSweepClip, new Vector2(0f, .5f), new Vector2(PipX - 2f, 0f), new Vector2(rowW - PipX + 2f, LimitChipH + 4f), new Vector2(0f, .5f));
        limitSweepClip.gameObject.AddComponent<RectMask2D>();
        limitSweepImage = SweepBar(limitSweepClip, LimitChipH + 4f, out limitSweepBar);
        limitSweepClip.gameObject.SetActive(false);

        var action = (RectTransform)buttonImage.transform;
        buttonSweepClip = Rect("CueSweep", action);
        Stretch(buttonSweepClip);
        buttonSweepClip.gameObject.AddComponent<RectMask2D>();
        buttonSweepImage = SweepBar(buttonSweepClip, ButtonHeight, out buttonSweepBar);
        buttonSweepClip.gameObject.SetActive(false);
    }

    static Image SweepBar(RectTransform clip, float height, out RectTransform bar)
    {
        bar = Rect("Bar", clip);
        Place(bar, new Vector2(0f, .5f), Vector2.zero, new Vector2(SweepBarW, height), new Vector2(.5f, .5f));
        // a slanted highlight: the bar leans like a glint across glass
        bar.localRotation = Quaternion.Euler(0f, 0f, -18f);
        var img = bar.gameObject.AddComponent<Image>();
        img.sprite = LimitBreakCue.White;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        return img;
    }

    // Turns the cue on or off for the ship shown (ShowSkins, after the row and the action are set).
    void ShowLimitCue(int index)
    {
        bool on = LimitRowVisible && LimitBreakCue.ShowsFor(index);
        LimitCueOn = on;
        LimitButtonSweepOn = on && CurrentMode == Mode.BuyLimit;
        for (int i = 0; i < limitEdges.Length; i++)
            if (limitEdges[i].gameObject.activeSelf != on) limitEdges[i].gameObject.SetActive(on);
        if (limitSweepClip.gameObject.activeSelf != on) limitSweepClip.gameObject.SetActive(on);
        if (buttonSweepClip.gameObject.activeSelf != LimitButtonSweepOn) buttonSweepClip.gameObject.SetActive(LimitButtonSweepOn);
        if (on) TickLimitCue(Time.unscaledTime);
    }

    void HideLimitCue()
    {
        LimitCueOn = LimitButtonSweepOn = false;
        if (limitSweepClip == null) return;
        for (int i = 0; i < limitEdges.Length; i++) limitEdges[i].gameObject.SetActive(false);
        limitSweepClip.gameObject.SetActive(false);
        buttonSweepClip.gameObject.SetActive(false);
    }

    // One frame of the cue (LateUpdate): the frame and the idle rings breathe, the sweeps cross. Allocation free.
    public void TickLimitCue(float now)
    {
        if (!LimitCueOn) return;
        float b = LimitBreakCue.Breath(now);
        LimitCueLevel = b;
        Color edge = ShipLimitBreak.Electric; edge.a = b;
        for (int i = 0; i < limitEdges.Length; i++) limitEdges[i].color = edge;
        // the rings invite a tap while nothing is previewed
        for (int k = 0; k < limitChips.Length; k++)
        {
            var c = limitChips[k];
            if (c == null || LimitPreview == k) continue;
            bool idle = LimitPreview < 0 && !c.maxed;
            if (c.ring.enabled != idle) c.ring.enabled = idle;
            if (idle) { Color r = ShipLimitBreak.Electric; r.a = .25f + .5f * b; c.ring.color = r; }
        }
        float u = LimitBreakCue.Sweep(now);
        Sweep(limitSweepImage, limitSweepBar, limitSweepClip.rect.width, u, .6f);
        if (LimitButtonSweepOn) Sweep(buttonSweepImage, buttonSweepBar, PanelWidth - 2f * Pad, LimitBreakCue.Sweep(now + LimitBreakCue.SweepSeconds), .55f);
    }

    static void Sweep(Image img, RectTransform bar, float width, float u, float alpha)
    {
        Color c = ShipLimitBreak.ElectricCore;
        c.a = u < 0f ? 0f : alpha * Mathf.Sin(u * Mathf.PI);
        img.color = c;
        if (u >= 0f) bar.anchoredPosition = new Vector2(Mathf.Lerp(-SweepBarW, width + SweepBarW, u), 0f);
    }

    Image ChipImage(RectTransform parent, string name, Sprite sprite, Vector2 size)
    {
        var rt = Rect(name, parent);
        Place(rt, new Vector2(.5f, .5f), Vector2.zero, size, new Vector2(.5f, .5f));
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    void LimitClicked(ShipLimitBreak.Kind kind)
    {
        if (!Visible || !LimitRowVisible) return;
        if (onLimit != null) onLimit(ShipIndex, kind);
    }

    // Taps a chip as a player would (tests, previews).
    public void TapLimit(ShipLimitBreak.Kind kind) { LimitClicked(kind); }

    // SpaceDock: the previewed step (-1 none); the next ShowSkins draws it.
    public void SetLimitPreview(int kind) { LimitPreview = kind; }

    // The weapon row or, at the final upgrade, the LIMIT row (with what is previewed). Called from ShowSkins.
    void ShowLimitRow(int index, float balance)
    {
        bool on = SkinRowVisible && ShipLimitBreak.Eligible(index) && ShipSkins.IsOwned(index, SkinShown);
        if (!on) LimitPreview = -1;
        limitRow.gameObject.SetActive(on);
        weaponRow.gameObject.SetActive(!on);
        PlaceStartSpeedLine(on);   // (the card grows by LimitRowExtra: CurrentHeightUnits, Resize in ShowSkins)
        if (!on) return;
        for (int k = 0; k < limitChips.Length; k++)
        {
            var kind = (ShipLimitBreak.Kind)k;
            var c = limitChips[k];
            int price;
            bool next = ShipLimitBreak.TryNextPrice(index, kind, out price);
            c.maxed = !next;
            bool previewed = LimitPreview == k && next;
            c.price.text = next ? (price >= 100000 ? Mathf.RoundToInt(price / 1000f) + "K" : price.ToString("N0")) : "MAX";
            c.price.color = !next ? ShipLimitBreak.Electric : balance >= price ? DockArt.Gold : DockArt.Unaffordable;
            c.ring.enabled = previewed;
            c.ring.color = ShipLimitBreak.Electric;
            c.icon.color = next ? Color.white : new Color(1f, 1f, 1f, .55f);
        }
        if (LimitPreview >= 0 && limitChips[LimitPreview].maxed) LimitPreview = -1;
    }

    // The action for a previewed step: its price in the status, LIMIT BREAK (the first step) or BUY on the button.
    // A previewed step the player can't afford: no greyed button, the action is GET STAR DUST straight away (user, 2026-12-08, as
    // for a ship: "did you change it where gray buy doesn't show up when they try to limit break too?"). The dock learns the price
    // (onShortLink) so GET STAR DUST covers it. Set by this preview only: leaving the preview gives the button back.
    public System.Action<int, float> onShortLink;
    bool limitShort;

    bool LimitAffordableNow()
    {
        int price;
        return CurrentMode == Mode.BuyLimit && LimitPreview >= 0 &&
               ShipLimitBreak.TryNextPrice(ShipIndex, (ShipLimitBreak.Kind)LimitPreview, out price) && StarDustLedger.Saved >= price;
    }

    bool ShowLimitAction(int index, float balance)
    {
        bool shown = ShowLimitActionCore(index, balance);
        if (!shown && limitShort) { limitShort = false; ShortLinkShown = false; }
        return shown;
    }

    bool ShowLimitActionCore(int index, float balance)
    {
        if (LimitPreview < 0 || !LimitRowVisible) return false;
        int price;
        if (!ShipLimitBreak.TryNextPrice(index, (ShipLimitBreak.Kind)LimitPreview, out price)) return false;
        CurrentMode = Mode.BuyLimit;
        bool affordable = balance >= price;
        ShowPrice(price, affordable);
        SetButtonText(ShipLimitBreak.IsBroken(index) ? "BUY" : LimitButtonText);
        SetButtonFill(ShipLimitBreak.Electric);
        if (!affordable)
        {
            limitShort = true;
            ShowShortLink(false);
            if (onShortLink != null) onShortLink(index, price);
        }
        else if (limitShort) { limitShort = false; ShortLinkShown = false; }
        return true;
    }

    // Header gains while a step is previewed (the hearts badge "5+1", the drone badge "3+1").
    int LimitHeartGain(int index)
    {
        if (LimitPreview != (int)ShipLimitBreak.Kind.Heart || !SkinRowVisible || index != ShipIndex) return 0;
        return ShipLives.Max(index) < ShipLimitBreak.HeartCapFor(index) ? 1 : 0;
    }

    bool LimitDronePreviewed(int index)
    {
        return LimitPreview == (int)ShipLimitBreak.Kind.Drone && SkinRowVisible && index == ShipIndex && ShipLimitBreak.DronesLeft(index) > 0;
    }
}
