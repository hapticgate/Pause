using System;
using UnityEngine;
using UnityEngine.UI;

// The REVIVE card: the run crashed, and the fatal hit is held while it asks (ReviveOffer). Same look as the upgrade offer card
// (the Flight Complete frame, the themed plates), built on PopUpCanvas over the frozen run, animated on unscaled time.
//
//   WATCH AD   loop 1 only, once a run: a rewarded ad; the revive happens ONLY when the SDK reports the reward (an ad closed early
//              revives nothing: the card says so and stays). The run keeps its place on the normal leaderboards.
//   REVIVE FREE  a Remove Ads owner's once-a-run perk, in WATCH AD's place (no ad). Keeps the normal leaderboards too.
//   USE A REZ  one Rez from the inventory; with none held the same button BUYS one ($2.99, the store's own price) and revives the
//              moment it lands. A run that used a Rez ranks on the Power-Ups board instead.
//   END RUN    the crash goes on as it always did (Back does the same).
// No new look: no bordered line boxes, no outlines but the label ink strokes every themed button has. Fitted to the screen by
// PopupFit (inside the safe area, never wider than a tall phone draws it), so it holds on a Flip's cover screen and a wide, short one.
public class ReviveOfferCard : MonoBehaviour
{
    public const string RootName = "ReviveOffer";
    public const string AdName = "ReviveAd", PerkName = "RevivePerk", RezName = "ReviveRez", EndName = "ReviveEnd";
    public const float Width = 640f, Height = 560f, GlowMargin = 20f;
    // The two options sit side by side (like BUY / NO THANKS on the upgrade card), END RUN under them with a gap wide enough that
    // the finger-sized touch areas (PadTouch) of the row and of END RUN never overlap.
    const float OptionW = 270f, OptionH = 110f, OptionGap = 20f, EndW = 340f, EndH = 96f, IconW = 96f, RowGap = 56f, PopIn = .2f;

    public const string AdLabel = "WATCH AD";
    public const string AdNoteReady = "FREE  /  KEEPS YOUR RANK";
    public const string AdNoteLoading = "AD NOT READY YET";
    public const string PerkLabel = "REVIVE";
    public const string PerkNote = "FREE  /  REMOVE ADS PERK\nONCE PER RUN";
    public const string UseRezLabel = "USE A REZ";
    public const string BuyRezLabel = "BUY A REZ";
    public const string RezBoardNote = "POWER-UPS";
    public const string EndLabel = "END RUN";
    public const string AdFailedMessage = "NO REWARD. THE AD DID NOT FINISH.";
    public const string AdNotReadyMessage = "THE AD IS NOT READY YET.";
    public const string StoreMessage = "THE STORE IS NOT AVAILABLE RIGHT NOW.";

    public static string UseRezNote(int held) { return "YOU HAVE " + held + "  /  " + RezBoardNote; }
    public static string BuyRezNote() { return "REVIVES NOW  /  " + RezBoardNote; }
    public static string BuyRezText(string price) { return BuyRezLabel + (string.IsNullOrEmpty(price) ? "" : "  " + price); }
    public static string RunLine(long score, int loopNumber) { return "SCORE " + score.ToString("N0") + "  /  LOOP " + loopNumber; }

    ReviveOffer.Options options;
    Action<ReviveKind> onAnswer;
    Font font;
    CanvasGroup group;
    RectTransform panel;
    float shownAt;
    bool finished, adWorking, subscribed;

    public Button AdButton { get; private set; }
    public Button RezButton { get; private set; }
    public Button PerkButton { get; private set; }
    public Text PerkLabelText { get; private set; }
    public Text PerkNoteText { get; private set; }
    public Button EndButton { get; private set; }
    public Text HeadingText { get; private set; }
    public Text PromptText { get; private set; }
    public Text RunText { get; private set; }
    public Text MessageText { get; private set; }
    public Text AdLabelText { get; private set; }
    public Text AdNoteText { get; private set; }
    public Text RezLabelText { get; private set; }
    public Text RezNoteText { get; private set; }
    public RectTransform Panel { get { return panel; } }
    public bool Finished { get { return finished; } }
    // The card last shown (ScoreHud keeps the board out from under it).
    public static ReviveOfferCard Current { get; private set; }
    // Laid out and answerable.
    public bool Ready { get { return EndButton != null && (!options.ad || AdButton != null) && (!options.rez || RezButton != null) && (!options.perk || PerkButton != null); } }

    public static ReviveOfferCard Show(Transform canvasRoot, Font font, ReviveOffer.Options options, Action<ReviveKind> onAnswer)
    {
        var old = canvasRoot.Find(RootName);
        if (old != null) DestroyImmediate(old.gameObject);

        var root = new GameObject(RootName, typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvasRoot, false);
        var rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        root.transform.SetAsLastSibling();

        var card = root.AddComponent<ReviveOfferCard>();
        Current = card;
        card.options = options;
        card.onAnswer = onAnswer;
        card.font = font;
        card.group = root.GetComponent<CanvasGroup>();
        card.Build(rootRt);
        card.Refit();
        card.shownAt = Time.unscaledTime;
        card.Apply(0f);
        card.Subscribe();
        card.Refresh(true);
        // Android Back = END RUN.
        BackNavigator.Register(card, card.OnBack);
        return card;
    }

    void Build(RectTransform root)
    {
        // Dim the frozen run; the full-screen blocker also keeps taps off the game.
        var scrim = UpgradeOfferCard.NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .72f));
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
        var slab = UpgradeOfferCard.NewImage("TitleSlab", panel, UpgradeOfferCard.Load("dp_slab_warn"), Color.white);
        UpgradeOfferCard.Place(slab.rectTransform, UpgradeOfferCard.Centered(0f, top - 70f, 600f, 80f));
        HeadingText = NewText("Heading", panel, ReviveRules.Heading, 48, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Place(HeadingText.rectTransform, UpgradeOfferCard.Centered(0f, top - 68f, 560f, 64f));
        UpgradeOfferCard.Outline(HeadingText.gameObject, AkiraPalette.Ink, 2f);

        PromptText = NewText("Prompt", panel, ReviveRules.Prompt(options.ad, options.rez, options.perk), 22, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Fit(PromptText, 14, 22);
        UpgradeOfferCard.Place(PromptText.rectTransform, UpgradeOfferCard.Centered(0f, top - 140f, 560f, 56f));

        RunText = NewText("Run", panel, RunLine(RunScore.Total, RunLoop.DisplayNumber), 26, AkiraPalette.Amber, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Fit(RunText, 16, 26);
        UpgradeOfferCard.Place(RunText.rectTransform, UpgradeOfferCard.Centered(0f, top - 190f, 560f, 40f));
        UpgradeOfferCard.Outline(RunText.gameObject, AkiraPalette.Ink, 1.5f);

        // The options in one row (one centred when only one is on offer), then END RUN.
        float rowY = 10f;
        int shown = (options.ad ? 1 : 0) + (options.perk ? 1 : 0) + (options.rez ? 1 : 0);
        float rowW = shown * OptionW + (shown - 1) * OptionGap, x = -rowW * .5f + OptionW * .5f;
        if (options.ad)
        {
            AdButton = NewOption(AdName, AdLabel, AdNoteReady, AkiraPalette.Amber, x, rowY, OnAd, out Text label, out Text note);
            AdLabelText = label; AdNoteText = note;
            x += OptionW + OptionGap;
        }
        if (options.perk)
        {
            PerkButton = NewOption(PerkName, PerkLabel, PerkNote, AkiraPalette.Amber, x, rowY, OnPerk, out Text label, out Text note);
            PerkLabelText = label; PerkNoteText = note;
            x += OptionW + OptionGap;
        }
        if (options.rez)
        {
            RezButton = NewOption(RezName, UseRezLabel, UseRezNote(options.held), AkiraPalette.Cyan, x, rowY, OnRez, out Text label, out Text note);
            RezLabelText = label; RezNoteText = note;
        }
        float endY = rowY - OptionH * .5f - RowGap - EndH * .5f;
        EndButton = NewButton(EndName, EndLabel, TagPalette.Neutral, UpgradeOfferCard.Centered(0f, endY, EndW, EndH), OnEnd, 28, out _);
        MessageText = NewText("Message", panel, "", 22, DockArt.Warn, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Fit(MessageText, 14, 22);
        UpgradeOfferCard.Place(MessageText.rectTransform, UpgradeOfferCard.Centered(0f, -top + 52f, 560f, 40f));
    }

    Button NewOption(string name, string label, string noteText, Color accent, float x, float y, UnityEngine.Events.UnityAction click, out Text labelText, out Text note)
    {
        var button = NewButton(name, label, accent, UpgradeOfferCard.Centered(x, y, OptionW, OptionH), click, 30, out labelText);
        var rt = (RectTransform)button.transform;
        // the Rez button wears the Rez icon (ShopIcons/rez, tall and narrow: it fills the plate's height) and its text shifts right
        float left = 12f;
        var art = name == RezName ? ShopIconArt.Get(LeaderboardRunTag.RezIconName) : null;
        if (art != null)
        {
            var icon = UpgradeOfferCard.NewImage("Icon", rt, art, Color.white);
            icon.preserveAspect = true;
            var irt = icon.rectTransform;
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0f, 1f); irt.pivot = new Vector2(0f, .5f);
            irt.anchoredPosition = new Vector2(8f, 0f); irt.sizeDelta = new Vector2(IconW, -14f);
            left = 8f + IconW * .62f;   // (the capsule is narrow: its box has clear sides the text may sit over)
        }
        // the label rides the upper part of the plate, the note sits under it
        var lrt = labelText.rectTransform;
        lrt.anchorMin = new Vector2(0f, .44f); lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(left, 0f); lrt.offsetMax = new Vector2(-12f, -6f);
        note = NewText("Note", rt, noteText, 18, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Fit(note, 16, 18);   // (16 units: still over 7 dp on the smallest phone the card shrinks to; it wraps to two lines before it shrinks)
        var nrt = note.rectTransform;
        nrt.anchorMin = Vector2.zero; nrt.anchorMax = new Vector2(1f, .46f);
        nrt.offsetMin = new Vector2(left, 4f); nrt.offsetMax = new Vector2(-12f, 0f);
        return button;
    }

    Button NewButton(string name, string label, Color accent, Rect rect, UnityEngine.Events.UnityAction click, int size, out Text labelText)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(panel, false);
        var rt = (RectTransform)go.transform;
        UpgradeOfferCard.Place(rt, rect);
        var img = go.GetComponent<Image>();
        ThemedButton.StylePlate(img, accent);   // the themed cut-corner plate (ThemedButton)
        img.raycastTarget = true;
        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;   // press feedback is DeathPanelPress
        button.onClick.AddListener(click);
        labelText = NewText("Label", rt, label, size, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        UpgradeOfferCard.Fit(labelText, 16, size);
        UpgradeOfferCard.Stretch(labelText.rectTransform);
        UpgradeOfferCard.Outline(labelText.gameObject, AkiraPalette.Ink, 1.5f);
        var press = go.AddComponent<DeathPanelPress>();
        press.target = rt;
        return button;
    }

    // ---- answers ----

    void OnAd()
    {
        if (finished || adWorking) return;
        Say("");
        if (!AdManager.RewardedReady) { Say(AdNotReadyMessage); return; }
        adWorking = true;
        bool started = AdManager.TryShowRevive(() => Answer(ReviveKind.Ad), () =>
        {
            adWorking = false;
            if (!finished) Say(AdFailedMessage);   // closed without the reward: no revive, the card stays
        });
        if (!started) { adWorking = false; Say(AdNotReadyMessage); }
    }

    void OnPerk() { if (!finished) Answer(ReviveKind.Perk); }   // free: no ad, and a held Rez stays

    void OnRez()
    {
        if (finished || adWorking) return;   // (the revive ad is opening: it answers, nothing is spent under it)
        Say("");
        if (RezStore.Held > 0)
        {
            if (RezStore.TryConsume()) Answer(ReviveKind.Rez);
            return;
        }
        if (RezPurchase.Available && !RezPurchase.Buying) RezPurchase.RequestBuy();   // Granted below revives
        else Say(StoreMessage);
    }

    // A Rez landed while the card is up (the buy from this card, or a pending one that cleared): spend it and fly on.
    void OnGranted(int held)
    {
        if (finished || this == null) return;
        if (RezStore.TryConsume()) Answer(ReviveKind.Rez);
    }

    void OnEnd() { if (!finished && !adWorking) Answer(ReviveKind.None); }   // (not under an ad that is opening: its close gives the card back)

    bool OnBack()
    {
        if (finished) return false;
        OnEnd();
        return true;   // (consumed also while the ad opens: Back never leaves the run from under the card)
    }

    // The run ended under the card (a new run, a scene change): let go of the store event and the Back layer without answering.
    public void Dismiss()
    {
        if (finished) return;
        finished = true;
        Unsubscribe();
        BackNavigator.Unregister(this);
    }

    void Answer(ReviveKind kind)
    {
        if (finished) return;
        finished = true;
        Unsubscribe();
        BackNavigator.Unregister(this);
        var done = onAnswer;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
        if (done != null) done(kind);
    }

    void Say(string message)
    {
        if (MessageText != null) MessageText.text = message ?? "";
    }

    // ---- live state ----

    void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;
        RezPurchase.Granted += OnGranted;
        RezStore.Changed += OnInventoryChanged;
    }

    void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;
        RezPurchase.Granted -= OnGranted;
        RezStore.Changed -= OnInventoryChanged;
    }

    void OnDestroy()
    {
        Unsubscribe();
        BackNavigator.Unregister(this);
    }

    // What the buttons last showed: they are rewritten only when one of these changes (no per-frame strings).
    int shownHeld = -1, shownState = -1;
    string shownPrice;
    // The inventory read (RezStore.Held parses the saved set: it allocates) is cached and re-read only when the inventory announces a change.
    int heldNow;
    bool heldDirty = true;
    int HeldNow { get { if (heldDirty) { heldNow = RezStore.Held; heldDirty = false; } return heldNow; } }
    void OnInventoryChanged() { heldDirty = true; }

    // 0 ad not ready / 1 ad ready / 2 ad showing
    int AdState { get { return adWorking ? 2 : AdManager.RewardedReady ? 1 : 0; } }
    // 0 store unavailable / 1 buy / 2 buying / 3 use
    int RezState { get { return HeldNow > 0 ? 3 : RezPurchase.Buying ? 2 : RezPurchase.Available ? 1 : 0; } }

    internal void Refresh(bool force)
    {
        if (force) heldDirty = true;
        int held = HeldNow;
        string price = RezPurchase.Price;
        int state = AdState * 10 + RezState;
        if (!force && held == shownHeld && state == shownState && price == shownPrice) return;
        shownHeld = held; shownState = state; shownPrice = price;
        if (AdButton != null)
        {
            int ad = AdState;
            AdNoteText.text = ad == 2 ? "..." : ad == 1 ? AdNoteReady : AdNoteLoading;
            SetLit(AdButton, ad == 1);
        }
        if (RezButton != null)
        {
            int rez = RezState;
            RezLabelText.text = rez == 3 ? UseRezLabel : rez == 1 ? BuyRezText(price) : rez == 2 ? "..." : BuyRezLabel;
            RezNoteText.text = rez == 3 ? UseRezNote(held) : rez == 1 ? BuyRezNote() : rez == 2 ? "WAITING FOR THE STORE" : "STORE UNAVAILABLE";
            SetLit(RezButton, rez == 3 || rez == 1);
        }
    }

    // A button that cannot be tapped right now reads muted (the plate dims, the label softens).
    static void SetLit(Button b, bool lit)
    {
        b.interactable = lit;
        var img = b.targetGraphic as Image;
        if (img != null) { var c = img.color; c.a = lit ? 1f : .55f; img.color = c; }
        var texts = b.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++) texts[i].color = lit ? AkiraPalette.Bone : AkiraPalette.WithAlpha(AkiraPalette.Bone, .5f);
    }

    // ---- layout ----

    int fitW = -1, fitH = -1;
    float fit = 1f;
    internal void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (panel == null) return;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, Height + 2f * GlowMargin);
        // Finger-sized touch areas on a shrunk card: the options grow up (free) and a little down, END RUN down into the glow and a little up,
        // so the row's and END RUN's areas never meet (RowGap holds both halves).
        float need = UiScaleFloor.SceneTapUnits / Mathf.Max(fit, .1f);
        float half = RowGap * .5f - 1f;
        float optExtra = Mathf.Max(0f, need - OptionH), endExtra = Mathf.Max(0f, need - EndH);
        float optBelow = Mathf.Min(optExtra, half), optAbove = optExtra - optBelow;
        float endAbove = Mathf.Min(endExtra, half), endBelow = Mathf.Min(endExtra - endAbove, GlowMargin + 10f);
        Pad(AdButton, optBelow, optAbove);
        Pad(PerkButton, optBelow, optAbove);
        Pad(RezButton, optBelow, optAbove);
        Pad(EndButton, endBelow, endAbove);
    }

    static void Pad(Button b, float below, float above)
    {
        var g = b != null ? b.targetGraphic : null;
        if (g != null) g.raycastPadding = new Vector4(0f, -below, 0f, -above);
    }

    // One frame at unscaled time `now` (tests drive it directly).
    public void Tick(float now)
    {
        if (finished) return;
        Apply(Mathf.Clamp01((now - shownAt) / PopIn));
        Refresh(false);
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
}
