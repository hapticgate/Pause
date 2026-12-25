using UnityEngine;

// RANDOM MODE (Space Dock > MODE; docs/dust-levelup.md). A game mode picked before a run: every level-up and elite chest
// picks for the pilot the moment it is earned, in flight, and a boss kill still plays the slow motion and the pages. In
// NORMAL, the default for everyone, the pilot chooses, through the Upgrade Queue. The choice is a local preference; a run
// latches it at its start (BeginRun), so a replay and a revive keep it. Scores, star dust, achievements and unlocks are
// the same either way: the mode only takes choices away.
//
// It replaces the old Random Upgrades setting. That setting's saved fields decide nothing now (the cloud save still reads
// and carries them, so older saves load).
public static class RandomMode
{
    public const string Key = "randomMode";   // 0 / 1: only the dock's MODE row writes it
    public const string RandomWord = "RANDOM", NormalWord = "NORMAL", Line = "Every upgrade is a surprise.";

    // The mode the next run will be flown in.
    public static bool Selected
    {
        get { return PlayerPrefs.GetInt(Key, 0) == 1; }
        set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PrefsSaver.SaveNow(); }
    }

    // The mode of the run being flown (tests set it).
    public static bool InRun { get; set; }

    public static void BeginRun() { InRun = Selected; }
}
