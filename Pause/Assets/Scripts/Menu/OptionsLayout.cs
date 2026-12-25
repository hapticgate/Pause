using UnityEngine;
using UnityEngine.UI;

// Where the player's Options rows sit (leaderboardS3), top to bottom, grouped by control type:
//
//   LEADERBOARD SETTINGS                       (opens a modal)
//   SWITCHES   RANDOM UPGRADES (and its line), UPGRADE QUEUE, VIBRATION, UPGRADE OFFERS, EFFECTS + MUSIC on/off, ULTIMATE (PULL BACK / AUTO: the gameplay switch),
//              DAMAGE NUMBERS (ON / OFF; last in the group so it sits right over SHIP PERCH)
//   SHIP PERCH its own block between the groups: title, LEFT / TOP / RIGHT buttons, then the DISTANCE slider
//   SLIDERS    EFFECTS + MUSIC volume
//
// Builds that offer developer mode (DeveloperUnlocks.Available) show exactly this column too, with two developer rows on
// top of it (DeveloperOptions): DEVELOPER ON / OFF right over LEADERBOARD SETTINGS and, while developer mode is on,
// DEVELOPER MENU over that (it opens DeveloperMenuPanel, where every developer control lives). Player builds never
// build those two rows, so nothing here moves for them. Rows are 88 units tall (finger-sized with the hit pad),
// the SHIP PERCH direction selector 112 (title + 88 buttons) with its 88 slider directly under it, the two group headings 34.
public static class OptionsLayout
{
    public const float HeadingH = 34f, PerchDirectionH = 112f, PerchSliderH = 88f;

    // Rows are 88 tall plus 6 units of touch padding top and bottom, so they sit 102 apart (tap rects never touch).
    // (1.3.0: the ULTIMATE row joined the switches, so everything from the sound switches up moved one pitch higher; 1.5.0: the same for DAMAGE NUMBERS, the new last row)
    public const float RowPitch = 102f;
    // RANDOM UPGRADES heads the switches with its line under it: what is above it sits this much higher
    public const float RandomRoom = RowPitch + RandomUpgradesOptions.HintH;
    // (UPGRADE QUEUE sits between RANDOM UPGRADES and VIBRATION: what is above it sits one pitch higher again)
    public const float LeaderboardY = 667f + 3f * RowPitch + RandomRoom;
    public const float SwitchesHeadingY = 606f + 3f * RowPitch + RandomRoom;
    public const float UpgradeQueueY = VibrationY + RowPitch;
    public const float RandomUpgradesY = UpgradeQueueY + RandomRoom;
    public const float RandomHintY = RandomUpgradesY - 44f - HitRoom - RandomUpgradesOptions.HintH * .5f;
    const float HitRoom = 6f;
    // The SHIP PERCH block (title + buttons, then the distance slider right under them) sits between the two groups.
    public const float VibrationY = 539f + 2f * RowPitch, UpgradeY = 437f + 2f * RowPitch, SoundSwitchY = 335f + 2f * RowPitch, UltimateY = 335f + RowPitch, DamageNumbersY = 335f;
    public const float PerchDirectionY = 215f, PerchSliderY = 100f;   // (the slider sits 15 under the buttons: their 6-unit hit pads never touch, whatever the scroll offset rounds to)
    public const float SlidersHeadingY = 22f;
    public const float SoundSliderY = -47f;
    // The developer rows (DeveloperUnlocks.Available builds only): on top of the column, clear of every player row.
    public const float DeveloperToggleY = LeaderboardY + RowPitch, DeveloperMenuY = DeveloperToggleY + RowPitch;

    // The order a player meets the rows in, for the layout tests.
    public static readonly string[] SwitchRows =
    {
        RandomUpgradesOptions.RowName, UpgradeQueueOptions.RowName, VibrationOptions.RowName, UpgradeOfferOptions.RowName, SoundOptions.RowName, SoundOptions.MusicRowName,
        UltimateOptions.RowName, DamageNumbersOptions.RowName,
    };
    public static readonly string[] SliderRows = { SoundOptions.EffectsSliderName, SoundOptions.MusicSliderName };

    public const string SwitchesHeading = "SWITCHES", SlidersHeading = "SLIDERS";

    // A small caption over a group. Not a button, but OptionsScroll carries it with the rows.
    public static GameObject Heading(Transform parent, GameObject template, string name, string text, float y)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(OptionsHeading));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(520f, HeadingH);
        var t = go.AddComponent<Text>();
        var src = template != null ? template.GetComponentInChildren<Text>(true) : null;
        if (src != null) { t.font = src.font; t.fontStyle = src.fontStyle; }
        t.text = text;
        t.color = AkiraPalette.Muted;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        OneSizeText.Apply(t, 14, 22);
        return go;
    }
}

// Marks a non-interactive caption that moves with the Options column (OptionsScroll).
public class OptionsHeading : MonoBehaviour { }
