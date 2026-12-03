using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// UPDATE REQUIRED (ForceUpdate, docs/force-update.md): this build is below the server's minBuild for its platform.
// A full-screen card over everything, in the modal cards' look (Season2Popup, the offer cards): the DeathPanel frame,
// the WARN title slab (TagPalette.SlabWarn: a store that must be visited), Bone body type, one UPDATE button (the
// dp_button plate tinted like the other popups' primary, Bone label) that opens the store page. An opaque-enough
// scrim takes every tap, Android Back is swallowed, and the card outlives scene loads; PLAY / TAP TO START refuse
// while it is up (ForceUpdate.BlocksPlay). It closes itself only when the decision changes (a re-check on resume
// after the player updated, or the rule was lowered). PopupFit keeps it inside the safe area on every screen.
public class ForceUpdateCard : MonoBehaviour
{
    public const string RootName = "~ForceUpdateCard";
    public const string UpdateName = "ForceUpdateButton";
    public const string Title = "UPDATE REQUIRED";
    public const string Message = "This version of PAUSE is out of date. Update to the latest version to keep playing.";
    public const string ButtonLabel = "UPDATE";
    public const float Width = 640f, Height = 480f, GlowMargin = 20f;
    public const float ButtonW = 320f, ButtonH = 104f;
    public const int SortingOrder = 31500;   // over the cold open hand-off (30000), under the DEV badge (32000)
    public const float ScrimAlpha = .9f;
    // The button's tint over dp_button (the same primary as Season2Popup's OK).
    public static readonly Color ButtonTint = AkiraPalette.Cyan;
    public static readonly Color TitleColor = AkiraPalette.Bone, BodyColor = AkiraPalette.Bone, NoteColor = AkiraPalette.Muted;

    static ForceUpdateCard current;
    public static ForceUpdateCard Current { get { return current; } }

    ForceUpdate service;
    Font font;
    RectTransform panel;
    float fit = 1f;
    int fitW = -1, fitH = -1;

    public Button UpdateButton { get; private set; }
    public Text TitleText { get; private set; }
    public Text MessageText { get; private set; }
    public Text NoteText { get; private set; }
    public Image Scrim { get; private set; }
    public Image Frame { get; private set; }
    public Image Slab { get; private set; }
    public RectTransform Panel { get { return panel; } }
    public bool Closed { get; private set; }

    public static ForceUpdateCard Show(ForceUpdate service)
    {
        if (current != null) return current;
        var canvas = CodexUi.NewOverlayCanvas(RootName, SortingOrder, true);
        if (Application.isPlaying) DontDestroyOnLoad(canvas.gameObject);
        var card = canvas.gameObject.AddComponent<ForceUpdateCard>();
        card.service = service;
        card.font = CodexUi.FindFont();
        card.Build((RectTransform)canvas.transform);
        current = card;
        card.Refit();
        BackNavigator.Register(card, card.OnBack);
        Debug.Log("[ForceUpdate] UPDATE REQUIRED shown (build " + (service != null ? service.Build() : 0) + ")");
        return card;
    }

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    // Over a new scene: stay the top Back layer, and take the scene's Orbitron if the card was built without it.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BackNavigator.Register(this, OnBack);
        if (font != null && font.name.StartsWith("Orbitron")) return;
        var f = CodexUi.FindFont();
        if (f == null || !f.name.StartsWith("Orbitron")) return;
        font = f;
        foreach (var t in GetComponentsInChildren<Text>(true)) t.font = f;
    }

    void Build(RectTransform root)
    {
        Scrim = UpgradeOfferCard.NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, ScrimAlpha));
        UpgradeOfferCard.Stretch(Scrim.rectTransform);
        Scrim.raycastTarget = true;   // nothing under the card can be reached
        if (DebugShown)
        {
            // the developer override's card (Options > UPDATE CHECK: CARD): a tap outside it, or Back, puts the check
            // back to REAL so a dev build is never stuck behind it
            var dismiss = Scrim.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(DismissDebug);
        }

        var go = new GameObject("Panel", typeof(RectTransform));
        go.transform.SetParent(root, false);
        panel = (RectTransform)go.transform;
        UpgradeOfferCard.Place(panel, UpgradeOfferCard.Centered(0f, 0f, Width, Height));

        Frame = UpgradeOfferCard.NewImage("Frame", panel, UpgradeOfferCard.Load("dp_panel"), Color.white);
        Frame.type = Image.Type.Sliced;
        Frame.raycastTarget = true;
        UpgradeOfferCard.Place(Frame.rectTransform, UpgradeOfferCard.Centered(0f, 0f, Width + 2f * GlowMargin, Height + 2f * GlowMargin));

        Slab = UpgradeOfferCard.NewImage("TitleSlab", panel, Resources.Load<Sprite>(TagPalette.SlabWarn), Color.white);
        if (Slab.sprite == null) Slab.color = AkiraPalette.SodiumShadow;
        UpgradeOfferCard.Place(Slab.rectTransform, UpgradeOfferCard.Centered(0f, 182f, 600f, 80f));
        TitleText = NewText("Heading", panel, Title, 40, TitleColor);
        UpgradeOfferCard.Fit(TitleText, 24, 40);
        UpgradeOfferCard.Place(TitleText.rectTransform, UpgradeOfferCard.Centered(0f, 184f, 560f, 56f));
        UpgradeOfferCard.Outline(TitleText.gameObject, AkiraPalette.Ink, 2f);

        MessageText = NewText("Message", panel, Message, 28, BodyColor);
        UpgradeOfferCard.Fit(MessageText, 18, 28);
        MessageText.verticalOverflow = VerticalWrapMode.Truncate;
        UpgradeOfferCard.Place(MessageText.rectTransform, UpgradeOfferCard.Centered(0f, 62f, 560f, 140f));
        UpgradeOfferCard.Outline(MessageText.gameObject, AkiraPalette.Ink, 1.5f);

        NoteText = NewText("Note", panel, NoteLine(), 22, NoteColor);
        UpgradeOfferCard.Fit(NoteText, 18, 22);
        UpgradeOfferCard.Place(NoteText.rectTransform, UpgradeOfferCard.Centered(0f, -46f, 560f, 40f));

        var b = new GameObject(UpdateName, typeof(RectTransform), typeof(Image), typeof(Button));
        b.transform.SetParent(panel, false);
        var rt = (RectTransform)b.transform;
        UpgradeOfferCard.Place(rt, UpgradeOfferCard.Centered(0f, -150f, ButtonW, ButtonH));
        var img = b.GetComponent<Image>();
        img.sprite = UpgradeOfferCard.Load("dp_button");
        img.type = Image.Type.Sliced;
        img.color = ButtonTint;
        img.raycastTarget = true;
        UpdateButton = b.GetComponent<Button>();
        UpdateButton.targetGraphic = img;
        UpdateButton.transition = Selectable.Transition.None;   // press feedback is DeathPanelPress
        UpdateButton.onClick.AddListener(OnUpdate);
        var label = NewText("Label", rt, ButtonLabel, 34, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(label, 20, 34);
        UpgradeOfferCard.Stretch(label.rectTransform);
        UpgradeOfferCard.Outline(label.gameObject, AkiraPalette.Ink, 1.5f);
        b.AddComponent<DeathPanelPress>().target = rt;
    }

    // Up only because of the developer override (a dev build: the server's word never blocks one).
    public bool DebugShown { get { return service != null && service.DevBuild() && ForceUpdate.DebugOverride == UpdateNeed.Required; } }

    public void DismissDebug()
    {
        if (!DebugShown) return;
        ForceUpdate.SetDebugOverride(null);
        Close();
    }

    string NoteLine()
    {
        if (DebugShown) return "DEV OVERRIDE: TAP OUTSIDE OR BACK TO CLOSE";
        if (service == null) return "";
        int build = service.Build();
        var c = service.Config;
        string p = service.Platform();
        int min = c != null && p != null ? c.Min(p) : 0;
        string store = p == ForceUpdateRules.Ios ? "THE APP STORE" : "GOOGLE PLAY";
        if (build > 0 && min > 0) return "BUILD " + build + "  /  NEEDS " + min;
        return "ON " + store;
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

    public void OnUpdate()
    {
        if (service != null) service.OpenStore();
        else ExternalLinks.Open(ForceUpdateRules.StoreUrl(ForceUpdate.DefaultPlatform(), null));
    }

    // Back goes nowhere: the card stays until the build is allowed again (the dev override's card closes).
    bool OnBack()
    {
        if (DebugShown) { DismissDebug(); return true; }
        return !Closed;
    }

    public void Close()
    {
        if (Closed) return;
        Closed = true;
        BackNavigator.Unregister(this);
        if (current == this) current = null;
        Debug.Log("[ForceUpdate] UPDATE REQUIRED closed");
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    public void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        if (panel == null) return;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, Height + 2f * GlowMargin);
        panel.localScale = new Vector3(fit, fit, 1f);
        if (UpdateButton != null) PopupFit.PadTouch(new[] { UpdateButton }, fit, ButtonH, GlowMargin + 10f);
    }

    int settleFrames;
    void Update()
    {
        // the first frames too: the canvas scaler sets the scale the fit depends on after the card is built
        if (settleFrames < 3 || ScreenInfo.Width != fitW || ScreenInfo.Height != fitH) { settleFrames++; Refit(); }
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (current == this) current = null;
    }
}
