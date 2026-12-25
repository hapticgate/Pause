using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// "YOU CHOOSE NOW": said once, when the pilot's level-ups turn from RANDOM UPGRADES into cards (RandomUpgrades). Shown
// on the results screen or the home screen, after anything else that has something to say there; the cards are only dealt
// once it has been dismissed, so a pilot who quits first sees it next time. Same card as Season2Popup.
public class UpgradeChoicePopup : MonoBehaviour
{
    public const string RootName = "~UpgradeChoicePopup", OkName = "UpgradeChoiceOk";
    public const string Title = "YOU CHOOSE NOW";
    public const string Body = "From now on, you pick your ship's upgrades when you level up. Want them random again? Change it in Settings.";
    public const float Width = 640f, Height = 460f, GlowMargin = 20f, SettleSeconds = 1.2f, PopIn = .22f;
    public const int SortingOrder = 690;
    const float ButtonW = 300f, ButtonH = 96f;

    static UpgradeChoicePopup current;
    public static UpgradeChoicePopup Current { get { return current; } }

    CanvasGroup group;
    RectTransform panel;
    Font font;
    float quiet, shownAt;
    bool shown, finished;
    int fitW = -1, fitH = -1;
    float fit = 1f;

    public bool Showing { get { return shown && !finished; } }
    public Button OkButton { get; private set; }

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { if (scene.name == BackNavigator.HomeScene) TryQueue(); }

    // Queues the message when it is owed (home loading, or the results coming up). Returns it, or null.
    public static UpgradeChoicePopup TryQueue()
    {
        if (!RandomUpgrades.NoticeDue) return null;
        if (current != null) return current;
        var canvas = AtlasLogUi.NewOverlayCanvas(RootName, SortingOrder, true);
        current = canvas.gameObject.AddComponent<UpgradeChoicePopup>();
        current.group = canvas.gameObject.AddComponent<CanvasGroup>();
        current.font = AtlasLogUi.FindFont();
        current.BuildUi((RectTransform)canvas.transform);
        current.group.alpha = 0f; current.group.blocksRaycasts = false; current.group.interactable = false;
        return current;
    }

    // Is the screen free for it? Not over an ad, another message, the intro, or an offer card that comes before the results.
    public static bool ScreenIsFree()
    {
        if (AdManager.ShowInProgress || ReviveOffer.IsOpen || HomeIntro.HoldsMessages) return false;
        if (Season2Popup.Current != null || Season2Migration.PopupPending || NewRecordPopup.Current != null) return false;
        if (SceneManager.GetActiveScene().name == BackNavigator.HomeScene) return Season2Popup.CloudSettled();
        var canvas = SceneUtil.FindAny("PopUpCanvas");
        return canvas != null && canvas.activeInHierarchy && canvas.transform.Find("FlightComplete") != null;
    }

    public void Step(float dt, bool free)
    {
        if (finished) return;
        // (a cloud save that arrived meanwhile may have settled it)
        if (!RandomUpgrades.NoticeDue) { Close(false); return; }
        if (!shown)
        {
            quiet = free ? quiet + Mathf.Min(dt, .1f) : 0f;
            if (quiet >= SettleSeconds) Reveal();
            return;
        }
        Apply(Mathf.Clamp01((Time.unscaledTime - shownAt) / PopIn));
    }

    void Update()
    {
        if (finished) return;
        if (shown && (ScreenInfo.Width != fitW || ScreenInfo.Height != fitH)) Refit();
        Step(Time.unscaledDeltaTime, shown || ScreenIsFree());
    }

    public void Reveal()
    {
        if (shown || finished) return;
        shown = true;
        shownAt = Time.unscaledTime;
        group.blocksRaycasts = true; group.interactable = true;
        Refit();
        Apply(0f);
        BackNavigator.Register(this, OnBack);
    }

    bool OnBack()
    {
        if (!Showing) return false;
        Close(true);
        return true;
    }

    // `seen`: dismissed by the pilot, so the cards are theirs from now on.
    public void Close(bool seen)
    {
        if (finished) return;
        finished = true;
        BackNavigator.Unregister(this);
        if (seen) RandomUpgrades.NoticeSeen();
        if (current == this) current = null;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    void OnDestroy()
    {
        BackNavigator.Unregister(this);
        if (current == this) current = null;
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

        var slab = UpgradeOfferCard.NewImage("TitleSlab", panel, UpgradeOfferCard.Load("dp_slab_info"), Color.white);
        UpgradeOfferCard.Place(slab.rectTransform, UpgradeOfferCard.Centered(0f, 167f, 600f, 80f));
        var heading = NewText("Heading", panel, Title, 40, AkiraPalette.Bone);
        UpgradeOfferCard.Place(heading.rectTransform, UpgradeOfferCard.Centered(0f, 169f, 560f, 56f));
        UpgradeOfferCard.Outline(heading.gameObject, AkiraPalette.Ink, 2f);

        var body = NewText("Message", panel, Body, 30, AkiraPalette.Bone);
        UpgradeOfferCard.Fit(body, 18, 30);
        body.verticalOverflow = VerticalWrapMode.Truncate;
        UpgradeOfferCard.Place(body.rectTransform, UpgradeOfferCard.Centered(0f, 22f, 560f, 190f));
        UpgradeOfferCard.Outline(body.gameObject, AkiraPalette.Ink, 1.5f);

        var ok = new GameObject(OkName, typeof(RectTransform), typeof(Image), typeof(Button));
        ok.transform.SetParent(panel, false);
        var rt = (RectTransform)ok.transform;
        UpgradeOfferCard.Place(rt, UpgradeOfferCard.Centered(0f, -148f, ButtonW, ButtonH));
        var img = ok.GetComponent<Image>();
        ThemedButton.StylePlate(img, AkiraPalette.Cyan);
        img.raycastTarget = true;
        OkButton = ok.GetComponent<Button>();
        OkButton.targetGraphic = img;
        OkButton.transition = Selectable.Transition.None;
        OkButton.onClick.AddListener(() => Close(true));
        var label = NewText("Label", rt, "OK", 30, AkiraPalette.Bone);
        UpgradeOfferCard.Stretch(label.rectTransform);
        UpgradeOfferCard.Outline(label.gameObject, AkiraPalette.Ink, 1.5f);
        ok.AddComponent<DeathPanelPress>().target = rt;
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

    void Refit()
    {
        fitW = ScreenInfo.Width; fitH = ScreenInfo.Height;
        fit = PopupFit.Place((RectTransform)transform, panel, Width + 2f * GlowMargin, Height + 2f * GlowMargin);
        PopupFit.PadTouch(new[] { OkButton }, fit, ButtonH, GlowMargin + 10f);
    }

    void Apply(float t)
    {
        group.alpha = t;
        float s = Mathf.Lerp(.92f, 1f, 1f - (1f - t) * (1f - t));
        panel.localScale = new Vector3(s * fit, s * fit, 1f);
    }
}
