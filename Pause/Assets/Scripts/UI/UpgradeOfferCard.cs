using System;
using UnityEngine;
using UnityEngine.UI;

// The small "UPGRADE OFFER" card shown after a death and before the Flight
// Complete panel (playerIsDead), only when UpgradeOfferStore says so. One tap
// buys with star dust (price and the balance it leaves are on the card), one
// tap on NO THANKS goes straight on; either way `onDone` builds the results
// panel, so the score screen is never more than one tap away.
//
// Same look as the Flight Complete panel (its sprites, palette and press
// feedback), built on PopUpCanvas over a dimmed, frozen run; animation runs on
// unscaled time. No bordered line boxes.
//
// SHORT kind (UpgradeOfferRules.ShouldOfferAny, affordable = false): the same
// card for an upgrade the player can't afford yet. It sells nothing -- no BUY,
// no real money, nothing in a run: the upgrade, its price, the balance and how
// much is missing, and "BUY IT IN THE SPACE DOCK", with one CONTINUE that goes
// on to the results (and counts as a decline in the offer backoff).
//
// HEART kind (ShowHeart; UpgradeOfferRules.ShouldOfferFirstDeathHeart, the
// first death of a streak): the same BUY card, led by what it buys -- the
// title slab reads "+1 HEART" in gold, then the ship in its new colour, the
// ship and colour, "YOUR NEXT RUN STARTS WITH N HEARTS", the price and
// balance, BUY / NO THANKS. Answers count exactly as on the BUY card.
public class UpgradeOfferCard : MonoBehaviour
{
    public const string RootName = "UpgradeOffer";
    public const string BuyName = "OfferBuy", DeclineName = "OfferDecline";
    public const string ShortHeading = "NEXT UPGRADE";
    public const string ContinueLabel = "CONTINUE";
    public const string DockNote = "BUY IT IN THE SPACE DOCK";
    public const float Width = 640f, Height = 650f, GlowMargin = 20f;
    // The upgrade's SHADOW in a dock berth under the title (OfferShipShadow); the card grew by Drop * 2 for it.
    public const float BerthW = 200f, BerthH = 168f, HullSize = 104f, BerthY = 128f;
    const float Drop = 90f;
    const float ButtonW = 270f, ButtonH = 96f, PopIn = .2f;
    const string SpriteRoot = "DeathPanel/";

    public static string BuyLabel { get { return "BUY"; } }
    public static string DeclineLabel { get { return "NO THANKS"; } }

    // The HEART kind's heading: "+1 HEART" ("+2 HEARTS" if a colour ever adds two).
    public static string HeartHeading(UpgradeOfferRules.Candidate c)
    {
        int gain = Mathf.Max(1, SkinHearts.GainIfBought(c.shipId, c.skin));
        return "+" + gain + " " + SkinHearts.HeartsWord(gain);
    }

    // "YOUR NEXT RUN STARTS WITH 3 HEARTS": the flown ship's hearts after the buy.
    public static string NextRunLine(int hearts)
    {
        return "YOUR NEXT RUN STARTS WITH " + hearts + " " + SkinHearts.HeartsWord(hearts);
    }

    public static string NextRunLine(UpgradeOfferRules.Candidate c)
    {
        return NextRunLine(ShipLives.Max(c.shipId) + SkinHearts.GainIfBought(c.shipId, c.skin));
    }

    public static string PriceLine(float price) { return "PRICE  " + Mathf.RoundToInt(price).ToString("N0"); }

    // "+1 HEART" when buying this colour adds hearts (SkinHearts, the dock's
    // data), "" for a colour that adds none.
    public static string HeartsLine(UpgradeOfferRules.Candidate c)
    {
        int gain = SkinHearts.GainIfBought(c.shipId, c.skin);
        return gain > 0 ? "+" + gain + " " + SkinHearts.HeartsWord(gain) : "";
    }

    // "YOU HAVE 2,600  /  600 SHORT"
    public static string ShortLine(float balance, float price)
    {
        int have = Mathf.FloorToInt(Mathf.Max(0f, balance));
        int missing = DustOfferRules.Shortfall(price, balance);
        return "YOU HAVE " + have.ToString("N0") + "  /  " + missing.ToString("N0") + " SHORT";
    }

    // The card can sell this upgrade here: a colour within the balance. Anything else is the SHORT kind.
    public static bool CanBuy(UpgradeOfferRules.Candidate c, float balance) { return c.skin > 0 && c.price > 0f && c.price <= balance; }

    public static string BalanceLine(float balance, float price)
    {
        return "BALANCE  " + Mathf.FloorToInt(balance).ToString("N0") + "  >  " +
               Mathf.FloorToInt(Mathf.Max(0f, balance - price)).ToString("N0");
    }

    UpgradeOfferRules.Candidate offer;
    Action<bool> onDone;
    Font font;
    CanvasGroup group;
    RectTransform panel;
    float shownAt, revealAt = -1f;
    bool finished, bought;
    Text priceText;

    // Null on the SHORT kind: it sells nothing.
    public Button BuyButton { get; private set; }
    // NO THANKS, or CONTINUE on the SHORT kind.
    public Button DeclineButton { get; private set; }
    public bool IsShort { get; private set; }
    // The first-death HEART kind (ShowHeart): a BUY card led by "+1 HEART".
    public bool IsHeart { get; private set; }
    public Text HeadingText { get; private set; }
    public Text HeartsText { get; private set; }
    // The upgrade's shadow (always present, every kind).
    public OfferShipShadow Shadow { get; private set; }
    // BUY went through: the shadow is revealing into the colour (ShipOfferCard's reveal), then the card closes.
    public bool Revealing { get { return revealAt >= 0f; } }
    public float RevealStartedAt { get { return revealAt; } }
    public const string AcquiredLabel = "ACQUIRED";

    // The badge for a step that is not a colour (limit break: DustOffer.NextUpgradeBadge), "" for a colour.
    public static string BadgeFor(UpgradeOfferRules.Candidate c)
    {
        if (c.skin > 0) return "";
        string b = DustOffer.NextUpgradeBadge != null ? DustOffer.NextUpgradeBadge(c.shipId) : null;
        return string.IsNullOrEmpty(b) ? "NEXT STEP" : b;
    }

    // The hull shown as the shadow: the upgrade's colour, or (a step that is not a colour) the colour flown now.
    public static int ShadowSkin(UpgradeOfferRules.Candidate c)
    {
        return c.skin > 0 ? c.skin : ShipSkins.Equipped(c.shipId);
    }
    public Text BalanceText { get; private set; }
    public Text NoteText { get; private set; }
    // Laid out and answerable (playerIsDead.PresentationReady).
    public bool Ready { get { return DeclineButton != null && (IsShort || BuyButton != null); } }

    // Builds the card under `canvasRoot`. onDone(bought) runs after it closes.
    public static UpgradeOfferCard Show(Transform canvasRoot, Font font, UpgradeOfferRules.Candidate offer,
                                        float balance, Action<bool> onDone)
    {
        return Create(canvasRoot, font, offer, balance, onDone, false);
    }

    // The first-death HEART kind (see the header). Falls back to the plain kinds if the balance moved under it.
    public static UpgradeOfferCard ShowHeart(Transform canvasRoot, Font font, UpgradeOfferRules.Candidate offer,
                                             float balance, Action<bool> onDone)
    {
        return Create(canvasRoot, font, offer, balance, onDone, true);
    }

    static UpgradeOfferCard Create(Transform canvasRoot, Font font, UpgradeOfferRules.Candidate offer,
                                   float balance, Action<bool> onDone, bool heart)
    {
        var old = canvasRoot.Find(RootName);
        if (old != null) DestroyImmediate(old.gameObject);

        var root = new GameObject(RootName, typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvasRoot, false);
        var rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        root.transform.SetAsLastSibling();

        var card = root.AddComponent<UpgradeOfferCard>();
        card.offer = offer;
        card.onDone = onDone;
        card.font = font;
        card.group = root.GetComponent<CanvasGroup>();
        card.IsShort = !CanBuy(offer, balance);
        card.IsHeart = heart && !card.IsShort;
        card.Build(rootRt, balance);
        card.Refit();
        card.shownAt = Time.unscaledTime;
        card.Apply(0f);
        // Android Back = NO THANKS (as on the ship offer card). Without a
        // layer, Back fell through to the scene root: home screen, no results
        // panel, and the decline never recorded for the backoff.
        BackNavigator.Register(card, card.OnBack);
        return card;
    }

    void Build(RectTransform root, float balance)
    {
        // Dim the frozen run; the full-screen blocker also keeps taps off the game.
        var scrim = NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .72f));
        Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;

        var go = new GameObject("Panel", typeof(RectTransform));
        go.transform.SetParent(root, false);
        panel = (RectTransform)go.transform;
        Place(panel, Centered(0f, 0f, Width, Height));

        var frame = NewImage("Frame", panel, Load("dp_panel"), Color.white);
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = true;
        Place(frame.rectTransform, Centered(0f, 0f, Width + 2f * GlowMargin, Height + 2f * GlowMargin));

        var slab = NewImage("TitleSlab", panel, Load("dp_slab_info"), Color.white);   // a neutral title (TagPalette)
        Place(slab.rectTransform, Centered(0f, 172f + Drop, 600f, 80f));
        var heading = IsHeart
            ? NewText("Heading", panel, HeartHeading(offer), 48, DockArt.Gold, TextAnchor.MiddleCenter)
            : NewText("Heading", panel, IsShort ? ShortHeading : "UPGRADE OFFER", 36, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        Place(heading.rectTransform, Centered(0f, 174f + Drop, 560f, IsHeart ? 64f : 56f));
        Outline(heading.gameObject, AkiraPalette.Ink, 2f);
        HeadingText = heading;

        Shadow = OfferShipShadow.Build(panel, font, offer.shipId, ShadowSkin(offer), new Vector2(0f, BerthY),
                                       BerthW, BerthH, HullSize, BadgeFor(offer));

        var title = NewText("Item", panel, offer.title ?? "", 42, AkiraPalette.Cyan, TextAnchor.MiddleCenter);
        Fit(title, 24, 42);
        Place(title.rectTransform, Centered(0f, 82f - Drop, 560f, 56f));
        Outline(title.gameObject, AkiraPalette.Ink, 2f);

        var detail = NewText("Detail", panel, offer.detail ?? "", 22, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        Fit(detail, 14, 22);
        Place(detail.rectTransform, Centered(0f, 32f - Drop, 560f, 40f));

        string heartsText = IsHeart ? NextRunLine(offer) : HeartsLine(offer);
        if (heartsText.Length > 0)
        {
            var hearts = NewText("Hearts", panel, heartsText, 24, DockArt.Gold, TextAnchor.MiddleCenter);
            Fit(hearts, 16, 24);
            Place(hearts.rectTransform, Centered(0f, 0f - Drop, 560f, 28f));
            HeartsText = hearts;
        }

        var price = NewText("Price", panel, PriceLine(offer.price), 38, AkiraPalette.Amber, TextAnchor.MiddleCenter);
        priceText = price;
        Place(price.rectTransform, Centered(0f, -36f - Drop, 560f, 52f));
        Outline(price.gameObject, AkiraPalette.Ink, 2f);

        if (IsShort)
        {
            // No buy here: what is missing, and where to buy it.
            BalanceText = NewText("Balance", panel, ShortLine(balance, offer.price), 22, DockArt.Warn, TextAnchor.MiddleCenter);
            Fit(BalanceText, 14, 22);
            Place(BalanceText.rectTransform, Centered(0f, -76f - Drop, 560f, 30f));
            NoteText = NewText("DockNote", panel, DockNote, 22, AkiraPalette.Cyan, TextAnchor.MiddleCenter);
            Fit(NoteText, 14, 22);
            Place(NoteText.rectTransform, Centered(0f, -106f - Drop, 560f, 30f));
            Outline(NoteText.gameObject, AkiraPalette.Ink, 1.5f);
            DeclineButton = NewButton(DeclineName, ContinueLabel, TagPalette.Neutral, Centered(0f, -172f - Drop, ButtonW, ButtonH), Decline);
            return;
        }

        var after = NewText("Balance", panel, BalanceLine(balance, offer.price), 22, AkiraPalette.Muted, TextAnchor.MiddleCenter);
        Place(after.rectTransform, Centered(0f, -80f - Drop, 560f, 32f));
        BalanceText = after;

        BuyButton = NewButton(BuyName, BuyLabel, AkiraPalette.Cyan, Centered(-150f, -166f - Drop, ButtonW, ButtonH), Buy);
        DeclineButton = NewButton(DeclineName, DeclineLabel, TagPalette.Neutral, Centered(150f, -166f - Drop, ButtonW, ButtonH), Decline);
    }

    Button NewButton(string name, string label, Color accent, Rect rect, UnityEngine.Events.UnityAction click)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(panel, false);
        var rt = (RectTransform)go.transform;
        Place(rt, rect);
        var img = go.GetComponent<Image>();
        img.sprite = Load("dp_button");
        img.type = Image.Type.Sliced;
        img.color = accent;
        img.raycastTarget = true;
        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;   // press feedback is DeathPanelPress
        button.onClick.AddListener(click);
        var text = NewText("Label", rt, label, 28, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        Fit(text, 18, 28);
        Stretch(text.rectTransform);
        Outline(text.gameObject, AkiraPalette.Ink, 1.5f);
        var press = go.AddComponent<DeathPanelPress>();
        press.target = rt;
        return button;
    }

    void Buy()
    {
        if (finished || IsShort || Revealing) return;   // the SHORT kind sells nothing
        // A failed buy (the balance changed under the card) just moves on.
        if (!UpgradeOfferStore.Buy(offer)) { Finish(false); return; }
        // Bought: the shadow inks into the colour (ShipOfferCard's reveal), holds on ACQUIRED, then the results.
        bought = true;
        BuyButton.gameObject.SetActive(false);
        DeclineButton.gameObject.SetActive(false);
        if (priceText != null) { priceText.text = AcquiredLabel; priceText.color = AkiraPalette.Cyan; }
        if (BalanceText != null)
            BalanceText.text = "BALANCE  " + Mathf.FloorToInt(PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey)).ToString("N0");
        revealAt = Time.unscaledTime;
    }

    // Advances the reveal to `elapsed` seconds after BUY; closes after the hold.
    public void StepReveal(float elapsed)
    {
        if (!Revealing || finished) return;
        bool done = Shadow == null || Shadow.StepReveal(elapsed);
        if (done) Finish(bought);
    }

    // One frame at unscaled time `now` (tests drive it directly).
    public void Tick(float now)
    {
        if (finished) return;
        if (Revealing) { StepReveal(now - revealAt); return; }
        Apply(Mathf.Clamp01((now - shownAt) / PopIn));
    }

    void Decline()
    {
        if (finished || Revealing) return;
        UpgradeOfferStore.Declined();
        Finish(false);
    }

    // The Back layer: a press while the card is up declines it.
    bool OnBack()
    {
        if (finished) return false;
        if (Revealing) { StepReveal(float.MaxValue); return true; }
        Decline();
        return true;
    }

    void Finish(bool bought)
    {
        finished = true;
        BackNavigator.Unregister(this);
        var done = onDone;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
        if (done != null) done(bought);
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
    }

    // Fits the card to the screen (PopupFit: inside the safe area, never wider than a tall phone draws it).
    int fitW = -1, fitH = -1;
    float fit = 1f;
    internal void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (panel == null) return;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, Height + 2f * GlowMargin);
        PopupFit.PadTouch(IsShort ? new[] { DeclineButton } : new[] { BuyButton, DeclineButton }, fit, ButtonH, GlowMargin + 10f);
    }

    void Update()
    {
        if (finished) return;
        if (ScreenInfo.Width != fitW || ScreenInfo.Height != fitH) Refit();
        Tick(Time.unscaledTime);
    }

    void Apply(float t)
    {
        if (group != null) group.alpha = t;
        if (panel != null)
        {
            float s = Mathf.Lerp(.92f, 1f, 1f - (1f - t) * (1f - t));
            panel.localScale = new Vector3(s * fit, s * fit, 1f);
        }
        if (Shadow != null) Shadow.Paint(1f, 0f, t);   // the silhouette fades in with the card (the shader ignores vertex alpha)
    }

    // ---- small builders (same as DeathPanelView's; ShipOfferCard shares them) ----

    internal static Sprite Load(string name) { return Resources.Load<Sprite>(SpriteRoot + name); }

    internal static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Text NewText(string name, Transform parent, string content, int size, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    internal static void Fit(Text t, int min, int max)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        OneSizeText.Apply(t, min, max);
    }

    internal static void Outline(GameObject go, Color color, float distance)
    {
        var o = go.GetComponent<Outline>() ?? go.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(distance, -distance);
    }

    internal static void Place(RectTransform rt, Rect r)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = r.center;
        rt.sizeDelta = r.size;
    }

    internal static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    internal static Rect Centered(float x, float y, float w, float h)
    {
        return new Rect(x - w * .5f, y - h * .5f, w, h);
    }
}
