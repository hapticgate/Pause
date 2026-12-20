using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The DAMAGE NUMBERS row of the Options screen (leaderboardS3): one tap flips whether the small floating numbers show (crits, evolutions and
// the kill on an elite or a boss: DamageNumbers.Enabled, default ON; docs/enemy-hp-bars.md). Built at runtime from the screen's own
// "Tutorial" button like the other switch rows.
//
// The last row of the SWITCHES group (OptionsLayout.DamageNumbersY), right over SHIP PERCH, in every build: it is a player setting.
// The rows above it moved up one pitch to make room (the column is centred and scrolls on a short screen: OptionsScroll).
public class DamageNumbersOptions : MonoBehaviour
{
    public const string RowName = "DamageNumbersToggle";
    public const float RowH = 88f, RowW = 520f, HitPad = 6f;
    public const float RowY = OptionsLayout.DamageNumbersY;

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
        if (scene.name == "leaderboardS3" && FindFirstObjectByType<DamageNumbersOptions>() == null)
            new GameObject("~DamageNumbersOptions").AddComponent<DamageNumbersOptions>();
    }

    public static string Caption(bool on) { return on ? "DAMAGE NUMBERS  ON" : "DAMAGE NUMBERS  OFF"; }

    void Start()
    {
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        var row = DeveloperOptions.Clone(template, OptionsScroll.RowParent(template), RowName,
                        new Vector2(0f, RowY), new Vector2(RowW, RowH), Toggle);
        label = row.GetComponentInChildren<Text>(true);
        var button = row.GetComponent<Button>();
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastPadding = new Vector4(0f, -HitPad, 0f, -HitPad);
        if (label != null) OneSizeText.Apply(label, 18, 34);
        toggle = OptionsSwitch.Attach(row, label, DamageNumbers.Enabled);
        Refresh();
    }

    public void Toggle()
    {
        DamageNumbers.Enabled = !DamageNumbers.Enabled;
        PrefsSaver.SaveNow();
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        bool on = DamageNumbers.Enabled;
        label.text = Caption(on);
        label.color = on ? AkiraPalette.Bone : AkiraPalette.Muted;
        if (toggle != null) toggle.Set(on);
    }
}
