using UnityEngine;
using UnityEngine.UI;

// The developer section of the Options screen (leaderboardS3): a developer
// mode switch and, while it is on, a start-world picker and the BOSS RUSH
// switch: ON (every run's end-of-level boss arrives a few seconds in) or
// FINAL (straight to the end of the final world's boss and the portal back
// round; see BossDev), and a FUSION TEST button (cycles the combos; only that
// combo's atoms spawn: FusionTestMode), +1000 STARDUST and a two-tap WIPE DUST &
// COLLECTION (DeveloperDustTools; they sit above LEADERBOARD SETTINGS), and above them SIMULATE SEASON 2
// (Season2Migration.Simulate: the migration run on a fake Season 1 save, logged, and its message shown), and on top
// UPDATE CHECK: REAL / CHIP / CARD (ForceUpdate.DebugKey: shows the update chip or the UPDATE REQUIRED card on purpose;
// dev builds never block on the server's word), and above it AD TEST SUITE (the ad mediation SDK's integration test
// suite: AdManager.LaunchTestSuite; only a build with the "Pause DEV" ad IDs has one, otherwise it says NOT AVAILABLE).
// On top of them all, FEATURE FLAGS opens FeatureFlagsPanel: every runtime feature switch (FeatureFlags) and the DEV ACTIONS
// (JUMP TO PORTAL DANGER 10, START GRAVITY PULL NOW: DevActions).
//
// Built at runtime from the screen's own "Tutorial" button, so it shares the
// screen's font, size and transparent-button look; the labels are tinted
// star-dust amber to read as a developer extra. Added only in builds where
// DeveloperUnlocks.Available (editor, development and PAUSE_DEV builds).
public class DeveloperOptions : MonoBehaviour
{
    static readonly Color DevTint = AkiraPalette.Amber;

    const float RowH = 88f;   // rows are 90 apart (47, -43, -133)

    Text toggleLabel, worldLabel, bossLabel, fusionLabel, dustLabel, wipeLabel, seasonLabel, descentLabel, updateLabel, adSuiteLabel;
    GameObject worldRow, bossRow, fusionRow, dustRow, wipeRow, seasonRow, descentRow, updateRow, adSuiteRow, flagsRow;

    // Row y for the two dust tools: one pitch above LEADERBOARD SETTINGS (340), so they join the
    // Options column (and its scroll on short screens) without touching any existing row.
    const float DustToolsY = 437f;
    // One pitch above the dust tools.
    const float SeasonToolY = DustToolsY + 90f;
    // DESCENT RUSH: one pitch above that.
    const float DescentToolY = SeasonToolY + 90f;
    // UPDATE CHECK: one pitch above that.
    const float UpdateToolY = DescentToolY + 90f;
    // AD TEST SUITE: one pitch above that.
    public const float AdSuiteToolY = UpdateToolY + 90f;
    public const string AdSuiteCaption = "AD TEST SUITE", AdSuiteMissing = "AD TEST SUITE  NOT AVAILABLE";
    // FEATURE FLAGS (FeatureFlagsPanel: every runtime switch, and the DEV ACTIONS): the top of the developer block.
    public const float FeatureFlagsY = AdSuiteToolY + 90f;
    public const string FeatureFlagsRowName = "DeveloperFeatureFlags", FeatureFlagsCaption = "FEATURE FLAGS";
    const float FeedbackSeconds = 1.6f;
    float wipeArmedAt = -1f, feedbackUntil = -1f, wipedUntil = -1f;
    string dustFeedback;

    void Start()
    {
        var template = SceneUtil.FindAny("Tutorial");
        if (template == null) return;
        var parent = OptionsScroll.RowParent(template);

        // Rows sit RowPitch apart; their hit areas are RowH tall so they no
        // longer overlap (they were 99 tall, 9 units into each other).
        var toggle = Clone(template, parent, "DeveloperToggle",
                           new Vector2(0f, -133f), new Vector2(331f, RowH), ToggleMode);
        toggleLabel = Label(toggle);

        worldRow = new GameObject("DeveloperStartWorld", typeof(RectTransform));
        var rowRect = worldRow.GetComponent<RectTransform>();
        rowRect.SetParent(parent, false);
        rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = new Vector2(0f, -43f);
        rowRect.sizeDelta = new Vector2(520f, RowH);

        Label(Clone(template, worldRow.transform, "PrevWorld",
                    new Vector2(-215f, 0f), new Vector2(80f, RowH), () => Step(-1))).text = "<";
        Label(Clone(template, worldRow.transform, "NextWorld",
                    new Vector2(215f, 0f), new Vector2(80f, RowH), () => Step(1))).text = ">";

        // The name itself is also a button: tapping it steps forward too.
        worldLabel = Label(Clone(template, worldRow.transform, "WorldName",
                                 Vector2.zero, new Vector2(330f, RowH), () => Step(1)));

        // Boss rush: every run's end-of-level boss arrives a few seconds in
        // (BossDev), for testing the encounters without flying a level.
        // Stacked above the start-world row (it used to sit at -223, on top
        // of the Credits (then LeaderBoard) button at -233).
        bossRow = Clone(template, parent, "DeveloperBossRush",
                        new Vector2(-140f, 47f), new Vector2(270f, RowH), ToggleBossRush);
        bossLabel = Label(bossRow);

        // Fusion test: cycles the combos; the spawner then releases only that
        // combo's atoms (FusionTestMode). Shares the boss rush row (half each),
        // so the Options stack gets no taller.
        fusionRow = Clone(template, parent, "DeveloperFusionTest",
                          new Vector2(140f, 47f), new Vector2(270f, RowH), StepFusion);
        fusionLabel = Label(fusionRow);

        // Dust tools (developer mode only): +1000 stardust per tap, and a two-tap wipe of dust and
        // collection for testing a fresh player (DeveloperDustTools).
        dustRow = Clone(template, parent, "DeveloperAddDust",
                        new Vector2(-140f, DustToolsY), new Vector2(270f, RowH), AddDust);
        dustLabel = Label(dustRow);
        wipeRow = Clone(template, parent, "DeveloperWipeDust",
                        new Vector2(140f, DustToolsY), new Vector2(270f, RowH), WipeDust);
        wipeLabel = Label(wipeRow);

        seasonRow = Clone(template, parent, "DeveloperSeason2",
                          new Vector2(0f, SeasonToolY), new Vector2(540f, RowH), SimulateSeason);
        seasonLabel = Label(seasonRow);

        // Descent rush (DescentDev): each world's level jumps to its altitude change's low pass (LOOP: the pass replays).
        // Shown, like BOSS RUSH, only while developer mode is on.
        descentRow = Clone(template, parent, "DeveloperDescentRush",
                           new Vector2(0f, DescentToolY), new Vector2(540f, RowH), ToggleDescentRush);
        descentLabel = Label(descentRow);

        // The update check's debug override (ForceUpdate): REAL -> CHIP -> CARD -> REAL.
        updateRow = Clone(template, parent, "DeveloperUpdateCheck",
                          new Vector2(0f, UpdateToolY), new Vector2(540f, RowH), StepUpdateCheck);
        updateLabel = Label(updateRow);

        // The ad mediation test suite (dev builds; Options is built with this component only where DeveloperUnlocks.Available).
        adSuiteRow = Clone(template, parent, "DeveloperAdTestSuite",
                           new Vector2(0f, AdSuiteToolY), new Vector2(540f, RowH), LaunchAdTestSuite);
        adSuiteLabel = Label(adSuiteRow);

        // The FEATURE FLAGS page (developer mode only, like every row above the switch).
        flagsRow = Clone(template, parent, FeatureFlagsRowName,
                         new Vector2(0f, FeatureFlagsY), new Vector2(540f, RowH), () => FeatureFlagsPanel.Open());
        var flagsLabel = Label(flagsRow);
        if (flagsLabel != null) flagsLabel.text = FeatureFlagsCaption;

        Refresh();
    }

    void Update()
    {
        float now = Time.unscaledTime;
        bool changed = false;
        if (feedbackUntil >= 0f && now >= feedbackUntil) { feedbackUntil = -1f; dustFeedback = null; changed = true; }
        if (wipedUntil >= 0f && now >= wipedUntil) { wipedUntil = -1f; changed = true; }
        if (wipeArmedAt >= 0f && now - wipeArmedAt > DeveloperDustTools.ConfirmSeconds) { wipeArmedAt = -1f; changed = true; }
        if (seasonUntil >= 0f && now >= seasonUntil) { seasonUntil = -1f; seasonFeedback = null; changed = true; }
        if (adSuiteUntil >= 0f && now >= adSuiteUntil) { adSuiteUntil = -1f; adSuiteFeedback = null; changed = true; }
        if (changed) Refresh();
    }

    void AddDust()
    {
        float balance = DeveloperDustTools.AddDust();
        if (balance < 0f) { Refresh(); return; }
        dustFeedback = "+1000  =  " + Mathf.FloorToInt(balance).ToString("N0");
        feedbackUntil = Time.unscaledTime + FeedbackSeconds;
        Refresh();
    }

    void WipeDust()
    {
        float armed = wipeArmedAt;
        if (DeveloperDustTools.Confirm(ref armed, Time.unscaledTime))
        {
            wipeArmedAt = -1f;
            if (DeveloperDustTools.Wipe()) wipedUntil = Time.unscaledTime + FeedbackSeconds;
        }
        else wipeArmedAt = armed;
        Refresh();
    }

    string seasonFeedback;
    float seasonUntil = -1f;

    void SimulateSeason()
    {
        long refund = Season2Migration.Simulate();
        seasonFeedback = refund < 0 ? null : "SIMULATED  +" + refund.ToString("N0");
        seasonUntil = Time.unscaledTime + FeedbackSeconds;
        Refresh();
    }

    void StepFusion()
    {
        FusionTestMode.Step();
        Refresh();
    }

    string adSuiteFeedback;
    float adSuiteUntil = -1f;

    void LaunchAdTestSuite()
    {
        if (!AdManager.LaunchTestSuite())
        {
            adSuiteFeedback = AdSuiteMissing;
            adSuiteUntil = Time.unscaledTime + FeedbackSeconds;
        }
        Refresh();
    }

    void StepUpdateCheck()
    {
        ForceUpdate.SetDebugOverride(ForceUpdate.NextDebug(ForceUpdate.DebugOverride));
        Refresh();
    }

    void ToggleDescentRush()
    {
        // OFF -> ON -> LOOP (the pass replays) -> OFF.
        DescentDev.SetRushMode(DescentDev.NextRushMode(DescentDev.RushMode));
        Refresh();
    }

    void ToggleBossRush()
    {
        // OFF -> ON -> FINAL (straight to the final boss and its choice) -> OFF.
        BossDev.SetRushMode(BossDev.NextRushMode(BossDev.RushMode));
        Refresh();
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
        wipeArmedAt = -1f;
        Refresh();
    }

    void Step(int direction)
    {
        int count = WorldManager.Worlds.Length;
        DeveloperUnlocks.SelectWorld((DeveloperUnlocks.SelectedWorld + direction + count) % count);
        Refresh();
    }

    void Refresh()
    {
        bool on = DeveloperUnlocks.Enabled;
        if (toggleLabel != null) toggleLabel.text = "DEVELOPER  " + (on ? "ON" : "OFF");
        if (worldRow != null) worldRow.SetActive(on);
        if (bossRow != null) bossRow.SetActive(on);
        if (fusionRow != null) fusionRow.SetActive(on);
        if (dustRow != null) dustRow.SetActive(on);
        if (wipeRow != null) wipeRow.SetActive(on);
        if (seasonRow != null) seasonRow.SetActive(on);
        if (descentRow != null) descentRow.SetActive(on);
        if (updateRow != null) updateRow.SetActive(on);
        if (adSuiteRow != null) adSuiteRow.SetActive(on);
        if (flagsRow != null) flagsRow.SetActive(on);
        if (adSuiteLabel != null) adSuiteLabel.text = adSuiteFeedback ?? AdSuiteCaption;
        if (updateLabel != null) updateLabel.text = ForceUpdate.DebugLabel(ForceUpdate.DebugOverride);
        if (descentLabel != null) descentLabel.text = DescentDev.RushLabel(DescentDev.RushMode);
        if (seasonLabel != null) seasonLabel.text = seasonFeedback ?? "SIMULATE SEASON 2";
        if (dustLabel != null) dustLabel.text = dustFeedback ?? "+1000 STARDUST";
        if (wipeLabel != null)
            wipeLabel.text = wipedUntil >= 0f ? "WIPED" : wipeArmedAt >= 0f ? "TAP AGAIN TO WIPE" : "WIPE DUST & COLLECTION";
        if (fusionLabel != null) fusionLabel.text = FusionTestMode.Label(FusionTestMode.Selected);
        if (bossLabel != null)
            bossLabel.text = BossDev.RushLabel(BossDev.RushMode);
        if (worldLabel != null)
            worldLabel.text = "START  " +
                WorldManager.Worlds[DeveloperUnlocks.SelectedWorld].displayName.ToUpperInvariant();
    }
}
