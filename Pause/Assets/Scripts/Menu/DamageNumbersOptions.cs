using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The DAMAGE NUMBERS row of the Options screen (leaderboardS3): one tap flips whether the small numbers on critical hits, evolution hits and
// elite / boss kills show (DamageNumbers.Enabled; default ON). Built at runtime from the screen's own "Tutorial" button like the other
// switches. It is the third row of the SWITCHES group (OptionsLayout.DamageNumbersY), in every build.
public class DamageNumbersOptions : MonoBehaviour
{
    public const string RowName = "DamageNumbersToggle";
    public const float RowY = OptionsLayout.DamageNumbersY, RowH = 88f, RowW = 520f, HitPad = 6f;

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
        if (label != null)
        {
            OneSizeText.Apply(label, 18, 34);
        }
        toggle = OptionsSwitch.Attach(row, label, DamageNumbers.Enabled);
        Refresh();
    }

    void Toggle()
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
