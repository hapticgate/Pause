using System;
using UnityEngine;
using UnityEngine.UI;

// The death panel's optional "watch an ad to double the star dust" button (or, for Remove Ads owners every third
// eligible death, a FREE 2x collected with no ad: AdPolicy.DoubleDustFor). It is a fourth button of the
// panel in the same style as REPLAY / MENU / SPACE DOCK (translucent dp_button plate, amber accent, bone label),
// attached just under the panel's frame so it never sits on the frame or rail art (the card stack is packed
// tight, so there is no free row inside the frame). Built only while AdsConfig.Enabled; once the intro has
// settled it shows dimmed and untappable while no rewarded ad is loaded, lit when one is, and is gone once used. It doubles only what THIS run earned,
// without the booster's share (DoubleDustRules.Payout), and pays once per death (DoubleDustRules).
public class DoubleDustOffer : MonoBehaviour
{
    public const string ObjectName = "DoubleDustOffer";
    public const float Width = 420f, Height = 72f, Gap = 8f;
    // Panel units from the frame's bottom edge (glow included) down to the button's bottom edge.
    public const float BelowFrame = Gap + Height;
    public const float MinFontSize = 14f, MaxFontSize = 24f, LabelInset = 14f;
    public const string Caption_ = "WATCH AD: 2x STAR DUST";
    public const string FreeCaption = "FREE: 2x STAR DUST";   // Remove Ads owners, every AdPolicy.AdFreeFreeDoubleEvery-th death
    // Panel-space rect (centre origin): directly under the frame.
    public static Rect PanelRect
    {
        get
        {
            float top = -(DeathPanelView.Height * .5f + DeathPanelView.GlowMargin) - Gap;
            return new Rect(-Width * .5f, top - Height, Width, Height);
        }
    }
    static readonly Color DimPlate = new Color(AkiraPalette.Muted.r, AkiraPalette.Muted.g, AkiraPalette.Muted.b, .75f);

    DeathPanelView view;
    CanvasGroup group;
    Text label;
    Image plate;
    bool lit = true;
    Button button;
    long token;
    float earned;
    bool free;
    ButtonState state;

    public static DoubleDustOffer Attach(DeathPanelView view)
    {
        if (!AdsConfig.Enabled || view == null || view.PracticeRun) return null;
        // Real runs only, with something earned. Remove Ads owners get a FREE 2x every AdPolicy.AdFreeFreeDoubleEvery-th
        // such death and nothing in between (AdPolicy.DoubleDustFor).
        // What it pays is the unboosted base (DoubleDustRules.Payout): Earned already holds the booster's extra.
        float earned = StarDustLedger.IsActive ? DoubleDustRules.Payout(StarDustLedger.Earned, Boosters.RunBoostExtra) : 0f;
        bool adFree = AdFree.IsActive;
        bool practice = !score.paysRealDust;
        int before = PlayerPrefs.GetInt(DoubleDustRules.AdFreeCountKey, 0);
        var kind = AdPolicy.DoubleDustFor(adFree, practice, earned, before);
        if (adFree && AdPolicy.DoubleDustFor(false, practice, earned, 0) != AdPolicy.DoubleDust.None)
        {
            // an eligible death of a Remove Ads owner counts, shown or not
            PlayerPrefs.SetInt(DoubleDustRules.AdFreeCountKey, DoubleDustRules.AdFreeCountAfterDeath(before));
            PrefsSaver.MarkDirty();
        }
        if (kind == AdPolicy.DoubleDust.None) return null;

        var go = new GameObject(ObjectName, typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
        go.transform.SetParent(view.Panel, false);
        var offer = go.AddComponent<DoubleDustOffer>();
        offer.view = view;
        offer.earned = earned;
        offer.free = kind == AdPolicy.DoubleDust.Free;
        offer.token = PrefsRewardStore.NewDeathToken();
        Action<float> paidUi = extra => { if (offer.view != null) offer.view.AddDustWon(extra); };
        offer.state = offer.free
            ? FreeState(offer.token, offer.earned, new PrefsRewardStore(), ResetAdFreeCount, paidUi)
            : new ButtonState(
                (paid, done) => AdManager.TryShowRewardedDouble(offer.token, offer.earned, paid, done),
                () => AdManager.Controller != null && AdManager.Controller.WatchedRewardedAtDeath,
                paidUi);
        offer.Build(go);
        return offer;
    }

    static void ResetAdFreeCount()
    {
        PlayerPrefs.SetInt(DoubleDustRules.AdFreeCountKey, 0);
        PrefsSaver.MarkDirty();
    }

    // The Remove Ads owner's free 2x: the same one-pay-per-death guard as the ad (DoubleDustRules.CanClaim on the
    // store's last paid token), paid on the tap with no ad, then the free count starts again.
    public static ButtonState FreeState(long token, float earned, IRewardStore store, Action onCollected, Action<float> onPaid)
    {
        return new ButtonState(
            (paid, done) =>
            {
                float extra = DoubleDustRules.Bonus(earned);
                if (extra <= 0f || !DoubleDustRules.CanClaim(token, store.LastPaidToken)) return false;
                store.Pay(token, extra);
                if (onCollected != null) onCollected();
                paid(extra);
                done();
                return true;
            },
            () => true,
            onPaid);
    }

    void Build(GameObject go)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(Width, Height);
        rt.anchoredPosition = PanelRect.center;
        group = go.GetComponent<CanvasGroup>();

        var image = go.GetComponent<Image>();
        image.sprite = DeathPanelView.ButtonArt();
        image.type = Image.Type.Sliced;
        image.color = AkiraPalette.Amber;
        plate = image;
        button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(OnClick);

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(rt, false);
        var tr = (RectTransform)textGo.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(LabelInset, 0f); tr.offsetMax = new Vector2(-LabelInset, 0f);
        label = textGo.GetComponent<Text>();
        label.font = view.ViewFont;
        label.fontSize = (int)MaxFontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = AkiraPalette.Bone;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        var outline = textGo.AddComponent<Outline>();
        outline.effectColor = AkiraPalette.Ink;
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        label.raycastTarget = false;
        OneSizeText.Apply(label, (int)MinFontSize, (int)MaxFontSize);
        label.text = free ? FreeCaption : Caption();
        SetVisible(false);
        SetLit(false);
    }

    public static string Caption() { return Caption_; }

    // Lit = an ad is loaded and the button works; otherwise a muted plate and a dim label.
    void SetLit(bool on)
    {
        if (on == lit) return;
        lit = on;
        plate.color = on ? AkiraPalette.Amber : DimPlate;
        label.color = on ? AkiraPalette.Bone : AkiraPalette.WithAlpha(AkiraPalette.Bone, .55f);
        group.interactable = on;
        group.blocksRaycasts = on;
    }

    void SetVisible(bool v)
    {
        group.alpha = v ? 1f : 0f;
        group.interactable = v && lit;
        group.blocksRaycasts = v && lit;
    }

    void Update()
    {
        if (state == null) return;
        // Gone for good once the ad was shown; hidden while one is starting or playing; back only if it failed to open.
        if (state.Used || state.Working) { SetVisible(false); return; }
        bool shown = view != null && view.IntroFinished;
        SetLit(free || AdManager.RewardedReady);   // the free one needs no ad
        SetVisible(shown);
    }

    void OnClick() { if (state != null) state.Click(); }

    // The button's one-offer-per-death state, free of Unity so tests can drive it. Used = the ad actually opened (or
    // paid), whichever of the reward and the close came first, or neither reward; Working = a show is in flight.
    public class ButtonState
    {
        readonly Func<Action<float>, Action, bool> show;
        readonly Func<bool> adOpened;
        readonly Action<float> onPaid;
        public bool Used { get; private set; }
        public bool Working { get; private set; }
        public bool Visible { get { return !Used && !Working; } }

        public ButtonState(Func<Action<float>, Action, bool> show, Func<bool> adOpened, Action<float> onPaid)
        { this.show = show; this.adOpened = adOpened; this.onPaid = onPaid; }

        public bool Click()
        {
            if (Used || Working) return false;
            Working = true;
            bool started = show(extra => { Used = true; if (onPaid != null) onPaid(extra); },
                                () => { Working = false; if (adOpened()) Used = true; });
            if (!started) Working = false;
            return started;
        }
    }
}
