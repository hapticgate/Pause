using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The ULTIMATE row of the Options screen (leaderboardS3): one tap flips how the ultimate is fired
// (UltimateSettings): PULL BACK (the switch on: a charged ultimate waits, up to two bank, a sudden pull of the
// finger toward the bottom of the screen fires one) or AUTO (it fires itself the moment it is charged, as before
// 1.3.0). Built at runtime from the screen's own "Tutorial" button like the other switch rows.
//
// The last row of the SWITCHES group (OptionsLayout.UltimateY), right over SHIP PERCH, in every build: it is a player
// setting, so builds that offer developer mode show it where players have it, developer mode on or off. With
// FeatureFlags.PullbackUltimate off the row is not there at all: the game is AUTO.
public class UltimateOptions : MonoBehaviour
{
    public const string RowName = "UltimateModeToggle";
    public const float RowH = 88f, RowW = 520f, HitPad = 6f;
    public const float RowY = OptionsLayout.UltimateY;

    Text label;
    OptionsSwitch toggle;
    GameObject row;

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "leaderboardS3" && UltimateSettings.Available && FindFirstObjectByType<UltimateOptions>() == null)
            new GameObject("~UltimateOptions").AddComponent<UltimateOptions>();
    }

    public static string Caption(UltimateMode mode) { return "ULTIMATE  " + UltimateSettings.Name(mode); }

    void Start()
    {
        if (!UltimateSettings.Available) return;
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        row = DeveloperOptions.Clone(template, OptionsScroll.RowParent(template), RowName,
                    new Vector2(0f, RowY), new Vector2(RowW, RowH), Toggle);
        label = row.GetComponentInChildren<Text>(true);
        var button = row.GetComponent<Button>();
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastPadding = new Vector4(0f, -HitPad, 0f, -HitPad);
        if (label != null) OneSizeText.Apply(label, 18, 34);
        toggle = OptionsSwitch.Attach(row, label, UltimateSettings.Mode == UltimateMode.PullBack);
        Refresh();
    }

    void Update()
    {
        // the FEATURE FLAGS page can switch the feature off while this screen is open: the row goes, and a tap never rewrites
        // the saved mode (Release130VerifyTest)
        if (row != null && row.activeSelf != UltimateSettings.Available) row.SetActive(UltimateSettings.Available);
    }

    public void Toggle()
    {
        if (!UltimateSettings.Available) return;
        UltimateSettings.Choose(UltimateSettings.Mode == UltimateMode.PullBack ? UltimateMode.Auto : UltimateMode.PullBack);
        PrefsSaver.SaveNow();
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        var mode = UltimateSettings.Mode;
        bool pull = mode == UltimateMode.PullBack;
        label.text = Caption(mode);
        label.color = AkiraPalette.Bone;   // (both are a way to play: neither reads as "off")
        if (toggle != null) toggle.Set(pull);
    }
}
