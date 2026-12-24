using UnityEngine;

// RANDOM UPGRADES (Settings; docs/dust-levelup.md). While on, level-ups and elite chests pick for the pilot so the flight
// never stops (DronePicks, DroneChestPickup). A new pilot starts with it on. Once CardsAfterPlaySeconds of real flight
// (PlayTime) are behind them, the next run END owes them one message (UpgradeChoicePopup); dismissing it hands the cards
// over. A pilot who has ever touched the switch keeps their own choice: no automatic change, no message. A save that
// already had that much flight when it first met this goes straight to the cards, silently.
public static class RandomUpgrades
{
    public const bool Default = true;                      // what a new pilot flies with
    public const float CardsAfterPlaySeconds = 15f * 60f;  // of flight (PlayTime), after which the cards are handed over
    public const string ChoiceKey = "randomUpgrades";      // 0 / 1: only the Settings switch writes it
    public const string StageKey = "randomUpgradesStage";
    // the pilot's place on the way to the cards (cloud saved: a later stage wins a merge)
    public const int StageUnset = 0, StageRandom = 1, StageOwed = 2, StageCards = 3;

    // The stage a save is at when it carries none: a veteran already has the cards.
    public static int StageFor(float playSeconds) { return playSeconds >= CardsAfterPlaySeconds ? StageCards : StageRandom; }

    public static int Stage
    {
        get
        {
            int stage = PlayerPrefs.GetInt(StageKey, StageUnset);
            if (stage != StageUnset) return stage;
            stage = StageFor(PlayTime.Seconds);
            SetStage(stage);
            return stage;
        }
    }

    static void SetStage(int stage)
    {
        PlayerPrefs.SetInt(StageKey, stage);
        PrefsSaver.MarkDirty();
    }

    // Has the pilot set the switch themselves?
    public static bool Chosen { get { return PlayerPrefs.HasKey(ChoiceKey); } }

    // The mode in use. The setter is the player's own choice (the Settings switch).
    public static bool Enabled
    {
        get { return Chosen ? PlayerPrefs.GetInt(ChoiceKey) == 1 : Default && Stage != StageCards; }
        set { PlayerPrefs.SetInt(ChoiceKey, value ? 1 : 0); PrefsSaver.SaveNow(); }
    }

    // The message is waiting to be shown (cards are not dealt before it is dismissed).
    public static bool NoticeDue { get { return Default && !Chosen && Stage == StageOwed; } }

    // A real run is over (after any revive): the only moment the automatic change can begin.
    public static void OnRunEnd()
    {
        if (!Chosen && Stage == StageRandom && PlayTime.Seconds >= CardsAfterPlaySeconds) { SetStage(StageOwed); PrefsSaver.SaveNow(); }
    }

    // ---- the cloud save: the choice (0 none, 1 off, 2 on; the newer side's unless it has none) and the stage (the later
    // one wins, so the change never runs twice). A save without a stage is read from its own flight time.
    public static int SyncChoice { get { return !Chosen ? 0 : Enabled ? 2 : 1; } }
    public static int MergeChoice(int newer, int other) { return newer != 0 ? newer : other; }
    public static int StageOf(int stage, int playSeconds)
    {
        return stage != StageUnset ? stage : playSeconds >= CardsAfterPlaySeconds ? StageCards : StageUnset;
    }

    public static void ApplySync(int choice, int stage, int playSeconds)
    {
        if (choice == 1 || choice == 2) PlayerPrefs.SetInt(ChoiceKey, choice - 1);
        int incoming = StageOf(stage, playSeconds);
        if (incoming > PlayerPrefs.GetInt(StageKey, StageUnset)) PlayerPrefs.SetInt(StageKey, incoming);
    }

    public static void NoticeSeen()
    {
        SetStage(StageCards);
        PrefsSaver.SaveNow();
    }

    // The save's place is read at launch, before a run can add to the flight time.
    [RuntimeInitializeOnLoadMethod]
    static void Init() { var stage = Stage; }
}
