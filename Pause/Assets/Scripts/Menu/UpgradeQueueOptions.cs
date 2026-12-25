using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The UPGRADE QUEUE row of the Settings screen (leaderboardS3), right under RANDOM UPGRADES (docs/upgrade-queue.md): on,
// level-ups and chests wait until the pilot opens them; off, they stop the flight as before. Built like the other switch
// rows. A run latches it at its start (UpgradeQueue.BeginRun).
public class UpgradeQueueOptions : MonoBehaviour
{
    public const string RowName = "UpgradeQueueToggle";
    public const float RowY = OptionsLayout.UpgradeQueueY;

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
        if (scene.name == "leaderboardS3" && FindFirstObjectByType<UpgradeQueueOptions>() == null)
            new GameObject("~UpgradeQueueOptions").AddComponent<UpgradeQueueOptions>();
    }

    public static string Caption(bool on) { return on ? "UPGRADE QUEUE  ON" : "UPGRADE QUEUE  OFF"; }

    void Start()
    {
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        var parent = OptionsScroll.RowParent(template);
        var row = DeveloperOptions.Clone(template, parent, RowName, new Vector2(0f, RowY), new Vector2(RandomUpgradesOptions.RowW, RandomUpgradesOptions.RowH), Toggle);
        label = row.GetComponentInChildren<Text>(true);
        var button = row.GetComponent<Button>();
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.raycastPadding = new Vector4(0f, -RandomUpgradesOptions.HitPad, 0f, -RandomUpgradesOptions.HitPad);
        if (label != null) OneSizeText.Apply(label, 18, 34);
        toggle = OptionsSwitch.Attach(row, label, UpgradeQueue.Enabled);
        Refresh();
    }

    public void Toggle()
    {
        UpgradeQueue.Enabled = !UpgradeQueue.Enabled;
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        bool on = UpgradeQueue.Enabled;
        label.text = Caption(on);
        label.color = on ? AkiraPalette.Bone : AkiraPalette.Muted;
        if (toggle != null) toggle.Set(on);
    }
}
