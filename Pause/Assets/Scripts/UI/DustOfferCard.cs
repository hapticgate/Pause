using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// The "SHORT ON STARDUST" card (DustOffer, DustOfferRules) over the Space Dock: what the next upgrade costs, what the
// player has and how short they are, ONE recommended star dust pack with the store's own price, the +25% bonus as its
// own number, what is left after the upgrade, and BUY / NOT NOW at the same size. Back = NOT NOW.
//
// Two ways in: the paced offer after a short BUY on the next upgrade (DustOffer.TryOffer), and the dock's GET STAR DUST
// (DockShopLink.Tap -> ShowRequested), where the player asked: the card names what they tapped ("ENOUGH FOR ..."), its
// NOT NOW is not counted as a decline and its BUY leaves the paced offer's pacing alone. Same copy rules, same BUY.
//
// Same look as Season2Popup and the offer cards: the DeathPanel frame, title slab and button sprites over a Night scrim,
// AkiraPalette type, DeathPanelPress feedback, PopupFit to the safe area. Animation runs on unscaled time.
public class DustOfferCard : MonoBehaviour
{
    public const string RootName = "~DustOfferCard";
    public const string BuyName = "DustOfferBuy", DeclineName = "DustOfferDecline";
    public const float Width = 640f, Height = 720f, GlowMargin = 20f;
    // The upgrade's SHADOW in a dock berth under the title (OfferShipShadow), as on the post-death upgrade card.
    public const float BerthW = 200f, BerthH = 168f, HullSize = 104f;
    const float Drop = 180f;   // everything under the berth moved down by this
    const float ButtonW = 270f, ButtonH = 96f, PopIn = .2f;
    public const int SortingOrder = 690;

    public const string Heading = "SHORT ON STARDUST";
    public const string DeclineLabel = "NOT NOW";
    public const string FinePrint = "REAL-MONEY PURCHASE  /  BONUS IN GAME, THIS OFFER ONLY";

    static string N(long v) { return v.ToString("N0", CultureInfo.InvariantCulture); }

    // ---- the copy (tests read these) ----
    public static string NeedLine(DustOffer.Offer o)
    {
        return "COSTS " + N(o.price) + "  /  YOU HAVE " + N(o.balance) + "  /  " + N(o.shortfall) + " SHORT";
    }
    public static string PackLine(DustOffer.Offer o) { return o.pack != null ? N(o.pack.dust) + " STARDUST" : ""; }
    public static string BonusLine(DustOffer.Offer o)
    {
        return "+" + N(o.bonus) + " BONUS (+" + DustOfferRules.BonusPercent + "%)";
    }
    public static string ResultLine(DustOffer.Offer o)
    {
        // the dock's GET STAR DUST: what the pack gets them ("ENOUGH FOR CRIMSON COLOUR"); one line, as short as the paced one
        string what = !string.IsNullOrEmpty(o.upgrade) ? o.upgrade : o.item;
        if (o.requested && !string.IsNullOrEmpty(what)) return "YOU GET " + N(o.Total) + "  /  ENOUGH FOR " + what;
        return "YOU GET " + N(o.Total) + "  /  " + N(Math.Max(0, o.Left)) + " LEFT AFTER THE UPGRADE";
    }
    public static string BuyLabel(DustOffer.Offer o)
    {
        return o.pack != null && !string.IsNullOrEmpty(o.pack.Price) ? "BUY  " + o.pack.Price : "BUY";
    }

    static DustOfferCard current;
    public static DustOfferCard Current { get { return current; } }

    DustOffer.Offer offer;
    Action onClosed;
    Action onBought;   // ShowRequested: BUY opened the store sheet
    Font font;
    CanvasGroup group;
    RectTransform panel;
    float shownAt;
    bool finished;

    public DustOffer.Offer Offer { get { return offer; } }
    public Button BuyButton { get; private set; }
    public Button DeclineButton { get; private set; }
    public Text NeedText { get; private set; }
    public Text PackText { get; private set; }
    public Text BonusText { get; private set; }
    public Text ResultText { get; private set; }
    public OfferShipShadow Shadow { get; private set; }

    // The dock's GET STAR DUST: the same card for what the player tapped (offer.requested). `bought` runs once BUY has opened
    // the store's sheet (the bonus armed); `closed` whenever the card goes (BUY, NOT NOW, Back).
    public static DustOfferCard ShowRequested(DustOffer.Offer offer, Action bought, Action closed = null)
    {
        offer.requested = true;
        var card = Show(offer, closed);
        card.onBought = bought;
        return card;
    }

    public static DustOfferCard Show(DustOffer.Offer offer, Action onClosed = null)
    {
        if (current != null) current.Close();
        var canvas = CodexUi.NewOverlayCanvas(RootName, SortingOrder, true);
        var card = canvas.gameObject.AddComponent<DustOfferCard>();
        card.offer = offer;
        card.onClosed = onClosed;
        card.font = CodexUi.FindFont();
        card.group = canvas.gameObject.AddComponent<CanvasGroup>();
        card.BuildUi((RectTransform)canvas.transform);
        current = card;
        card.shownAt = Time.unscaledTime;
        card.Refit();
        card.Apply(0f);
        BackNavigator.Register(card, card.OnBack);
        return card;
    }

    void BuildUi(RectTransform root)
    {
        var scrim = UpgradeOfferCard.NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .78f));
        UpgradeOfferCard.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;

        var go = new GameObject("Panel", typeof(RectTransform));
        go.transform.SetParent(root, false);
        panel = (RectTransform)go.transform;
        UpgradeOfferCard.Place(panel, UpgradeOfferCard.Centered(0f, 0f, Width, Height));

        var frame = UpgradeOfferCard.NewImage("Frame", panel, UpgradeOfferCard.Load("dp_panel"), Color.white);
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = true;
        UpgradeOfferCard.Place(frame.rectTransform, UpgradeOfferCard.Centered(0f, 0f, Width + 2f * GlowMargin, Height + 2f * GlowMargin));

        float top = Height * .5f;
        var slab = UpgradeOfferCard.NewImage("TitleSlab", panel, UpgradeOfferCard.Load("dp_slab_info"), Color.white);
        UpgradeOfferCard.Place(slab.rectTransform, UpgradeOfferCard.Centered(0f, top - 53f, 600f, 80f));
        var heading = NewText("Heading", Heading, 36, AkiraPalette.Bone);
        UpgradeOfferCard.Place(heading.rectTransform, UpgradeOfferCard.Centered(0f, top - 51f, 560f, 56f));
        UpgradeOfferCard.Outline(heading.gameObject, AkiraPalette.Ink, 2f);

        if (offer.requested)
        {
            // what the player tapped: that colour, the ship itself, or the hull flown now with its limit step's badge
            Shadow = OfferShipShadow.Build(panel, font, offer.shipId, offer.shadowSkin, new Vector2(0f, top - 186f),
                                           BerthW, BerthH, HullSize, offer.shadowBadge ?? "");
        }
        else
        {
            var next = UpgradeOfferStore.NextUpgrade(offer.shipId);
            if (next.price <= 0f) next = new UpgradeOfferRules.Candidate { shipId = offer.shipId, skin = 0, price = offer.price };
            Shadow = OfferShipShadow.Build(panel, font, offer.shipId, UpgradeOfferCard.ShadowSkin(next), new Vector2(0f, top - 186f),
                                           BerthW, BerthH, HullSize, UpgradeOfferCard.BadgeFor(next));
        }
        top -= Drop;

        var item = NewText("Item", offer.item ?? "", 30, AkiraPalette.Cyan);
        UpgradeOfferCard.Fit(item, 18, 30);
        UpgradeOfferCard.Place(item.rectTransform, UpgradeOfferCard.Centered(0f, top - 128f, 580f, 42f));
        UpgradeOfferCard.Outline(item.gameObject, AkiraPalette.Ink, 1.5f);

        NeedText = NewText("Need", NeedLine(offer), 22, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(NeedText, 14, 22);
        UpgradeOfferCard.Place(NeedText.rectTransform, UpgradeOfferCard.Centered(0f, top - 172f, 580f, 34f));

        PackText = NewText("Pack", PackLine(offer), 44, AkiraPalette.Amber);
        UpgradeOfferCard.Fit(PackText, 24, 44);
        UpgradeOfferCard.Place(PackText.rectTransform, UpgradeOfferCard.Centered(0f, top - 232f, 580f, 58f));
        UpgradeOfferCard.Outline(PackText.gameObject, AkiraPalette.Ink, 2f);

        BonusText = NewText("Bonus", BonusLine(offer), 28, DockArt.Gold);
        UpgradeOfferCard.Fit(BonusText, 16, 28);
        UpgradeOfferCard.Place(BonusText.rectTransform, UpgradeOfferCard.Centered(0f, top - 284f, 580f, 40f));
        UpgradeOfferCard.Outline(BonusText.gameObject, AkiraPalette.Ink, 1.5f);

        ResultText = NewText("Result", ResultLine(offer), 20, AkiraPalette.Muted);
        UpgradeOfferCard.Fit(ResultText, 13, 20);
        UpgradeOfferCard.Place(ResultText.rectTransform, UpgradeOfferCard.Centered(0f, top - 326f, 580f, 32f));

        BuyButton = NewButton(BuyName, BuyLabel(offer), AkiraPalette.Cyan, UpgradeOfferCard.Centered(-150f, top - 420f, ButtonW, ButtonH), Buy);
        DeclineButton = NewButton(DeclineName, DeclineLabel, TagPalette.Neutral, UpgradeOfferCard.Centered(150f, top - 420f, ButtonW, ButtonH), Decline);

        var fine = NewText("FinePrint", FinePrint, 15, AkiraPalette.Muted);
        UpgradeOfferCard.Fit(fine, 13, 17);   // >= 7 dp on a 480x854 phone (the card draws at ~.6 there)
        UpgradeOfferCard.Place(fine.rectTransform, UpgradeOfferCard.Centered(0f, top - 512f, 580f, 40f));
    }

    Button NewButton(string name, string label, Color accent, Rect rect, UnityEngine.Events.UnityAction click)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(panel, false);
        var rt = (RectTransform)go.transform;
        UpgradeOfferCard.Place(rt, rect);
        var img = go.GetComponent<Image>();
        img.sprite = UpgradeOfferCard.Load("dp_button");
        img.type = Image.Type.Sliced;
        img.color = accent;
        img.raycastTarget = true;
        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(click);
        var text = NewText("Label", label, 28, AkiraPalette.Bone);
        text.transform.SetParent(rt, false);
        UpgradeOfferCard.Fit(text, 16, 28);
        UpgradeOfferCard.Stretch(text.rectTransform);
        UpgradeOfferCard.Outline(text.gameObject, AkiraPalette.Ink, 1.5f);
        go.AddComponent<DeathPanelPress>().target = rt;
        return button;
    }

    Text NewText(string name, string content, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(panel, false);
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

    public void Buy()
    {
        if (finished) return;
        bool opened = DustOffer.Buy(offer, !offer.requested);
        if (!opened) AccountHintToast.Show(SupportPurchase.ErrorMessage);
        var bought = onBought;
        onBought = null;
        if (opened && bought != null) bought();   // (before closing: the closed callback then knows it was a buy)
        Close();
    }

    public void Decline()
    {
        if (finished) return;
        if (!offer.requested) DustOffer.Declined();   // (asked for: never counts against the paced offer)
        Close();
    }

    bool OnBack()
    {
        if (finished) return false;
        Decline();
        return true;
    }

    public void Close()
    {
        if (finished) return;
        finished = true;
        BackNavigator.Unregister(this);
        if (current == this) current = null;
        var done = onClosed;
        onClosed = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
        if (done != null) done();
    }

    int fitW = -1, fitH = -1;
    float fit = 1f;
    void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (panel == null) return;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, Height + 2f * GlowMargin);
        if (BuyButton != null) PopupFit.PadTouch(new[] { BuyButton, DeclineButton }, fit, ButtonH, GlowMargin + 10f);
    }

    void Update()
    {
        if (finished) return;
        if (ScreenInfo.Width != fitW || ScreenInfo.Height != fitH) Refit();
        Apply(Mathf.Clamp01((Time.unscaledTime - shownAt) / PopIn));
    }

    void Apply(float t)
    {
        if (group != null) group.alpha = t;
        if (Shadow != null) Shadow.Paint(1f, 0f, t);
        if (panel != null)
        {
            float s = Mathf.Lerp(.92f, 1f, 1f - (1f - t) * (1f - t));
            panel.localScale = new Vector3(s * fit, s * fit, 1f);
        }
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (current == this) current = null;
    }
}
