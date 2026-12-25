using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The RANDOM UPGRADES row of the Settings screen (leaderboardS3), first of the switches, with one line under it saying
// what it does (RandomUpgrades). Built like the other switch rows; it always shows the mode in use.
public class RandomUpgradesOptions : MonoBehaviour
{
    public const string RowName = "RandomUpgradesToggle", HintName = "RandomUpgradesHint";
    public const float RowH = 88f, RowW = 520f, HitPad = 6f, HintH = 36f;
    public const float RowY = OptionsLayout.RandomUpgradesY;
    public const string HintLine = "Level-ups and chests pick for you,\nso the flight never stops";

    Text label;
    OptionsSwitch toggle;

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "leaderboardS3" && FindFirstObjectByType<RandomUpgradesOptions>() == null)
            new GameObject("~RandomUpgradesOptions").AddComponent<RandomUpgradesOptions>();
    }

    public static string Caption(bool on) { return on ? "RANDOM UPGRADES  ON" : "RANDOM UPGRADES  OFF"; }

    void Start()
    {
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        var parent = OptionsScroll.RowParent(template);
        var row = DeveloperOptions.Clone(template, parent, RowName, new Vector2(0f, RowY), new Vector2(RowW, RowH), Toggle);
        label = row.GetComponentInChildren<Text>(true);
        var button = row.GetComponent<Button>();
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastPadding = new Vector4(0f, -HitPad, 0f, -HitPad);
        if (label != null) OneSizeText.Apply(label, 18, 34);
        toggle = OptionsSwitch.Attach(row, label, RandomUpgrades.Enabled);
        var hint = OptionsLayout.Heading(row.transform.parent, template, HintName, HintLine, OptionsLayout.RandomHintY).GetComponent<Text>();
        OneSizeText.Apply(hint, 16, 20);
        Refresh();
    }

    public void Toggle()
    {
        RandomUpgrades.Enabled = !RandomUpgrades.Enabled;
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        bool on = RandomUpgrades.Enabled;
        label.text = Caption(on);
        label.color = on ? AkiraPalette.Bone : AkiraPalette.Muted;
        if (toggle != null) toggle.Set(on);
    }
}
