using UnityEngine;
using UnityEngine.UI;

// The developer rows of the Options screen (leaderboardS3): two rows on top of the player's column (OptionsLayout),
// nothing interleaved with the player's settings.
//
//   DEVELOPER MENU     (developer mode on only) opens DeveloperMenuPanel: every developer control, grouped (RUN,
//                      ECONOMY, SAVE & SEASON, ADS & UPDATES, FEATURE FLAGS: the FeatureFlagsPanel and its DEV ACTIONS).
//   DEVELOPER ON/OFF   the developer mode switch, right over LEADERBOARD SETTINGS.
//
// Built at runtime from the screen's own "Tutorial" button, so they share the screen's font, size and transparent-button
// look; the labels are tinted star-dust amber to read as a developer extra. Added only in builds where
// DeveloperUnlocks.Available (editor, development and PAUSE_DEV builds); a player build never builds either row.
//
// Clone is shared by every runtime-built Options row (sound, vibration, perch, ...).
public class DeveloperOptions : MonoBehaviour
{
    static readonly Color DevTint = AkiraPalette.Amber;

    public const float RowH = 88f, RowW = 520f, HitPad = 6f;
    public const string ToggleRowName = "DeveloperToggle", MenuRowName = "DeveloperMenu", MenuCaption = "DEVELOPER MENU";

    Text toggleLabel;
    OptionsSwitch toggleSwitch;
    GameObject menuRow;

    public GameObject MenuRow { get { return menuRow; } }

    public static string ToggleCaption(bool on) { return "DEVELOPER  " + (on ? "ON" : "OFF"); }

    void Start()
    {
        if (!DeveloperUnlocks.Available) return;
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        var parent = OptionsScroll.RowParent(template);

        var toggle = Clone(template, parent, ToggleRowName,
                           new Vector2(0f, OptionsLayout.DeveloperToggleY), new Vector2(RowW, RowH), ToggleMode);
        Pad(toggle);
        toggleLabel = Label(toggle);
        toggleSwitch = OptionsSwitch.Attach(toggle, toggleLabel, DeveloperUnlocks.Enabled);

        menuRow = Clone(template, parent, MenuRowName,
                        new Vector2(0f, OptionsLayout.DeveloperMenuY), new Vector2(RowW, RowH), OpenMenu);
        Pad(menuRow);
        var menuLabel = Label(menuRow);
        if (menuLabel != null) menuLabel.text = MenuCaption;

        Refresh();
    }

    void Update()
    {
        // developer mode may change elsewhere (F10, the panel); the rows follow it
        if (menuRow != null && menuRow.activeSelf != DeveloperUnlocks.Enabled) Refresh();
    }

    void OpenMenu()
    {
        if (!DeveloperUnlocks.Enabled) { Refresh(); return; }
        DeveloperMenuPanel.Open();
    }

    internal static GameObject Clone(GameObject template, Transform parent, string name,
                            Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var go = Instantiate(template, parent, false);
        go.name = name;
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var button = go.GetComponent<Button>();
        if (button != null)
        {
            // Drop the template's persistent playTut call.
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
        }
        CelPress.AddTo(go);   // every Options row dips when pressed, so it reads as tappable
        return go;
    }

    static void Pad(GameObject row)
    {
        var button = row.GetComponent<Button>();
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastPadding = new Vector4(0f, -HitPad, 0f, -HitPad);
    }

    static Text Label(GameObject button)
    {
        var text = button.GetComponentInChildren<Text>(true);
        if (text == null) return null;
        text.color = DevTint;
        OneSizeText.Apply(text, 18, 34);
        return text;
    }

    void ToggleMode()
    {
        DeveloperUnlocks.SetEnabledByUser(!DeveloperUnlocks.Enabled);
        Refresh();
    }

    void Refresh()
    {
        bool on = DeveloperUnlocks.Enabled;
        if (toggleLabel != null) toggleLabel.text = ToggleCaption(on);
        if (toggleSwitch != null) toggleSwitch.Set(on);
        if (menuRow != null) menuRow.SetActive(on);
        if (!on) DeveloperMenuPanel.Close();
    }
}
