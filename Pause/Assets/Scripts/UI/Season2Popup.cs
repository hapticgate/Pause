using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The one-time "Welcome to Season 2" message (Season2Migration). Shown on the home screen (BackNavigator.HomeScene)
// after launch, once the cloud save has settled (no sign-in or cloud read still running, so a Season 1 cloud
// restore's refund is in the amount), and never again once dismissed (Season2Migration.PopupShown).
//
// Same look as the upgrade / ship offer cards and the Flight Complete panel: the DeathPanel frame, title slab and
// button sprites over a Night scrim, AkiraPalette type (Bone body, Amber refund line, Cyan button), DeathPanelPress
// press feedback, PopupFit to the safe area. Android Back dismisses it. Animation runs on unscaled time.
public class Season2Popup : MonoBehaviour
{
    public const string RootName = "~Season2Popup";
    public const string OkName = "Season2Ok";
    public const float Width = 640f, Height = 520f, GlowMargin = 20f;
    // The line-by-line refund of a later reset (ShowBreakdown) needs three more rows.
    public const float BreakdownHeight = 640f;
    const float ButtonW = 300f, ButtonH = 96f, PopIn = .22f;
    public const int NoteMinSize = 13;
    // A sign-in or cloud read that never answers is given up by CloudSync after 30 s; never wait longer than this.
    public const float MaxWaitSeconds = 40f;
    public const int SortingOrder = 700;

    static Season2Popup current;

    long amount;
    SeasonRefund.Breakdown? breakdown;
    float height = Height;
    bool waiting, finished;
    float waitStartedAt, shownAt;
    Font font;
    CanvasGroup group;
    RectTransform panel;

    public static Season2Popup Current { get { return current; } }
    public bool Showing { get { return !waiting && !finished; } }
    public long Amount { get { return amount; } }
    public Button OkButton { get; private set; }
    public Text RefundText { get; private set; }
    public Text MessageText { get; private set; }
    public Text NoteText { get; private set; }
    // Breakdown mode only (ShowBreakdown): purchased 100%, earned 60%, total.
    public Text PurchasedText { get; private set; }
    public Text EarnedText { get; private set; }
    public Text TotalText { get; private set; }
    public bool IsBreakdown { get { return breakdown.HasValue; } }

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TryQueue(scene.name); }

    // Queues the message on the home screen when one is due. Returns it, or null.
    public static Season2Popup TryQueue(string scene)
    {
        if (scene != BackNavigator.HomeScene || !Season2Migration.PopupPending) return null;
        if (current != null) return current;
        var popup = Build(Season2Migration.PopupAmount, true);
        return popup;
    }

    // Shows it now with this amount (the developer simulation; nothing is saved).
    public static Season2Popup Show(long refund)
    {
        if (current != null) current.Close(false);
        return Build(refund, false);
    }

    // The cloud save is not mid sign-in or mid read (or there is none).
    public static bool CloudSettled()
    {
        var sync = CloudSync.Instance;
        return sync == null || (sync.Current != CloudSync.State.SigningIn && sync.Current != CloudSync.State.Loading);
    }

    // A later reset's refund, line by line (SeasonRefund): purchased stardust at 100%, earned stardust spent at the
    // earned rate, the total. Shown now; nothing is saved (the next reset's migration owns its own once-only marks).
    public static Season2Popup ShowBreakdown(SeasonRefund.Breakdown lines)
    {
        if (current != null) current.Close(false);
        return Build(lines.Total, false, lines);
    }

    static Season2Popup Build(long refund, bool wait, SeasonRefund.Breakdown? lines = null)
    {
        var canvas = CodexUi.NewOverlayCanvas(RootName, SortingOrder, true);
        var popup = canvas.gameObject.AddComponent<Season2Popup>();
        popup.amount = refund;
        popup.breakdown = lines;
        popup.height = lines.HasValue ? BreakdownHeight : Height;
        popup.font = CodexUi.FindFont();
        popup.group = canvas.gameObject.AddComponent<CanvasGroup>();
        popup.BuildUi((RectTransform)canvas.transform);
        current = popup;
        popup.waiting = wait;
        popup.waitStartedAt = Time.unscaledTime;
        if (wait) popup.Hide();
        else popup.Reveal();
        return popup;
    }

    void BuildUi(RectTransform root)
    {
        var scrim = UpgradeOfferCard.NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .78f));
        UpgradeOfferCard.Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;   // the menu underneath waits for the tap

        var go = new GameObject("Panel", typeof(RectTransform));
        go.transform.SetParent(root, false);
        panel = (RectTransform)go.transform;
        UpgradeOfferCard.Place(panel, UpgradeOfferCard.Centered(0f, 0f, Width, height));
        float up = (height - Height) * .5f;   // the title and message ride up, the note and button down

        var frame = UpgradeOfferCard.NewImage("Frame", panel, UpgradeOfferCard.Load("dp_panel"), Color.white);
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = true;
        UpgradeOfferCard.Place(frame.rectTransform, UpgradeOfferCard.Centered(0f, 0f, Width + 2f * GlowMargin, height + 2f * GlowMargin));

        var slab = UpgradeOfferCard.NewImage("TitleSlab", panel, UpgradeOfferCard.Load("dp_slab_info"), Color.white);   // a neutral title (TagPalette)
        UpgradeOfferCard.Place(slab.rectTransform, UpgradeOfferCard.Centered(0f, 197f + up, 600f, 80f));
        var heading = NewText("Heading", panel, breakdown.HasValue ? SeasonConfig.BreakdownTitle : SeasonConfig.PopupTitle, 40, AkiraPalette.Bone);
        UpgradeOfferCard.Place(heading.rectTransform, UpgradeOfferCard.Centered(0f, 199f + up, 560f, 56f));
        UpgradeOfferCard.Outline(heading.gameObject, AkiraPalette.Ink, 2f);

        MessageText = NewText("Message", panel, breakdown.HasValue ? SeasonConfig.BreakdownMessage : SeasonConfig.PopupMessage, 26, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(MessageText, 18, 26);
        MessageText.verticalOverflow = VerticalWrapMode.Truncate;
        UpgradeOfferCard.Place(MessageText.rectTransform, UpgradeOfferCard.Centered(0f, 82f + up, 560f, 130f));
        UpgradeOfferCard.Outline(MessageText.gameObject, AkiraPalette.Ink, 1.5f);

        if (breakdown.HasValue)
        {
            // purchased 100% / earned 60% / a rule / the total, from just under the message down
            var b = breakdown.Value;
            float y = 82f + up - 100f;
            PurchasedText = Row("Purchased", SeasonConfig.PurchasedLine(b), 24, AkiraPalette.Bone, y);
            EarnedText = Row("Earned", SeasonConfig.EarnedLine(b), 24, AkiraPalette.Bone, y - 50f);
            var rule = UpgradeOfferCard.NewImage("Rule", panel, null, AkiraPalette.WithAlpha(AkiraPalette.Muted, .5f));
            UpgradeOfferCard.Place(rule.rectTransform, UpgradeOfferCard.Centered(0f, y - 82f, 520f, 2f));
            TotalText = Row("Total", SeasonConfig.TotalLine(b), 34, AkiraPalette.Amber, y - 118f);
            RefundText = TotalText;
        }
        else
        {
            RefundText = NewText("Refund", panel, amount > 0 ? SeasonConfig.RefundLine(amount) : "SCOREBOARD RESET FOR THE NEW SEASON",
                                 amount > 0 ? 36 : 24, amount > 0 ? AkiraPalette.Amber : AkiraPalette.Cyan);
            UpgradeOfferCard.Fit(RefundText, 18, amount > 0 ? 36 : 24);
            UpgradeOfferCard.Place(RefundText.rectTransform, UpgradeOfferCard.Centered(0f, -36f, 580f, 56f));
            UpgradeOfferCard.Outline(RefundText.gameObject, AkiraPalette.Ink, 2f);
        }

        NoteText = NewText("Note", panel, breakdown.HasValue ? SeasonConfig.BreakdownNote : SeasonConfig.PopupNote, 18, AkiraPalette.Muted);
        UpgradeOfferCard.Fit(NoteText, NoteMinSize, 18);
        NoteText.verticalOverflow = VerticalWrapMode.Truncate;
        // Two or three lines between the refund line (down to -64) and the button (from -128).
        UpgradeOfferCard.Place(NoteText.rectTransform, UpgradeOfferCard.Centered(0f, -95f - up, 560f, 60f));

        OkButton = NewButton(OkName, SeasonConfig.PopupButton, AkiraPalette.Cyan, UpgradeOfferCard.Centered(0f, -176f - up, ButtonW, ButtonH));
    }

    Text Row(string name, string content, int size, Color color, float y)
    {
        var t = NewText(name, panel, content, size, color);
        UpgradeOfferCard.Fit(t, 14, size);
        UpgradeOfferCard.Place(t.rectTransform, UpgradeOfferCard.Centered(0f, y, 580f, size + 14f));
        UpgradeOfferCard.Outline(t.gameObject, AkiraPalette.Ink, 1.5f);
        return t;
    }

    Button NewButton(string name, string label, Color accent, Rect rect)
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
        button.transition = Selectable.Transition.None;   // press feedback is DeathPanelPress
        button.onClick.AddListener(() => Close(true));
        var text = NewText("Label", rt, label, 30, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(text, 18, 30);
        UpgradeOfferCard.Stretch(text.rectTransform);
        UpgradeOfferCard.Outline(text.gameObject, AkiraPalette.Ink, 1.5f);
        go.AddComponent<DeathPanelPress>().target = rt;
        return button;
    }

    Text NewText(string name, Transform parent, string content, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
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

    void Hide()
    {
        if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false; }
    }

    void Reveal()
    {
        waiting = false;
        shownAt = Time.unscaledTime;
        if (group != null) { group.blocksRaycasts = true; group.interactable = true; }
        Refit();
        Apply(0f);
        BackNavigator.Register(this, OnBack);
        Debug.Log("[Season2] message shown: " + (amount > 0 ? SeasonConfig.RefundLine(amount) : "no refund"));
    }

    // Runs the wait right away (tests; the Update loop does the same every frame).
    public void Tick()
    {
        if (finished) return;
        if (waiting)
        {
            if (HomeIntro.HoldsMessages) return;   // not over the cold start's intro or the cold open
            if (CloudSettled() || Time.unscaledTime - waitStartedAt >= MaxWaitSeconds)
            {
                // A cloud restore that settled may have added to the refund.
                if (!breakdown.HasValue) amount = Season2Migration.PopupAmount;
                if (RefundText != null && amount > 0 && !breakdown.HasValue)
                {
                    RefundText.text = SeasonConfig.RefundLine(amount);
                    RefundText.color = AkiraPalette.Amber;
                    OneSizeText.SetRange(RefundText, RefundText.resizeTextMinSize, 36);
                }
                Reveal();
            }
            return;
        }
        Apply(Mathf.Clamp01((Time.unscaledTime - shownAt) / PopIn));
    }

    bool OnBack()
    {
        if (finished || waiting) return false;
        Close(true);
        return true;
    }

    // `seen`: the player dismissed it, so it never shows again (false for the developer simulation, which saved nothing).
    public void Close(bool seen)
    {
        if (finished) return;
        finished = true;
        BackNavigator.Unregister(this);
        if (seen && Season2Migration.PopupPending) Season2Migration.PopupShown();
        if (current == this) current = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    int fitW = -1, fitH = -1;
    float fit = 1f;
    void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (panel == null) return;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, height + 2f * GlowMargin);
        if (OkButton != null) PopupFit.PadTouch(new[] { OkButton }, fit, ButtonH, GlowMargin + 10f);
    }

    void Update()
    {
        if (finished) return;
        if (!waiting && (ScreenInfo.Width != fitW || ScreenInfo.Height != fitH)) Refit();
        Tick();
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

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (current == this) current = null;
    }
}
