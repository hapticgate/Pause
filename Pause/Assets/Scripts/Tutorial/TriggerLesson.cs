using UnityEngine;

// The 1.3.0 update's one-time lesson for EXISTING pilots: the cold open with only its second lesson, PULL BACK
// (docs/pullback-ultimate.md, docs/tutorial.md).
//
// WHO. A pilot whose save had finished the tutorial (the real HasDoneTut, ProgressSnapshot.RealTutorialDone) and who
// has never been taught the pull: on their first TAP TO START after the update the cold open plays in its pull-only
// form (ColdOpenSim.pullOnly: the bars drop into their ship, the boss is there, the ultimate charges, PULL BACK, one
// pull fires it). No HOLD, no curtain, no TAP PAST IT: they know those. Then the run, as after any cold open.
//
// DONE (DoneKey), whichever way it ends: the pull (UltimateSettings.OnTutorialPull moves them to PULL BACK unless they
// chose a mode in Options, as a tutorial replay does) or SKIP (AUTO stays, and so does the one-time "New: pull back to
// fire" chip, UltimateSettings.OfferKey). Any cold open that carries the pull lesson marks it too, so a new pilot (who
// learns it in the full cold open) and a replay from Options never get it again.
//
// SYNCED like the tutorial flag: DoneKey is one of ProgressSnapshot.CounterKeys (merged by the larger value = OR), so a
// second device that pulls a save where it is done never plays it.
//
// NEVER: with the flag trigger_lesson_on_update off, with the pull-back ultimate off (FeatureFlags.PullbackUltimate),
// in developer mode (its unlocked-everything tutorial flag is not the pilot's, and nothing there marks the lesson), or
// while the full cold open is due (a new pilot gets both lessons there).
public static class TriggerLesson
{
    public const string DoneKey = "triggerLessonDone";   // int 1: taught (synced: ProgressSnapshot.CounterKeys)

    // Tests and previews. Null in the game.
    public static bool? Override;

    public static bool Enabled { get { return FeatureFlags.On(FeatureFlags.TriggerLessonOnUpdate) && UltimateSettings.Available; } }
    public static bool IsDone { get { return PlayerPrefs.GetInt(DoneKey, 0) != 0; } }

    // The next TAP TO START plays the pull-only lesson.
    public static bool Due
    {
        get
        {
            if (Override.HasValue) return Override.Value;
            return Enabled && !IsDone && !DeveloperUnlocks.Enabled && ProgressSnapshot.RealTutorialDone && !IntroLaunch.Replay;
        }
    }

    // Pure: the rule above, for the tests.
    public static bool DueFor(bool enabled, bool done, bool developer, bool tutorialDone, bool replay)
    {
        return enabled && !done && !developer && tutorialDone && !replay;
    }

    // Developer mode never marks it (a replay there is a developer's, not the pilot's).
    public static void MarkDone()
    {
        if (IsDone || DeveloperUnlocks.Enabled) return;
        PlayerPrefs.SetInt(DoneKey, 1);
        PrefsSaver.MarkDirty();
    }
}
