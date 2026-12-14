using UnityEngine;

// How the ultimate is fired (1.3.0; Options > ULTIMATE, UltimateOptions; docs/pullback-ultimate.md).
//
//   AUTO       the ultimate fires itself the moment it is charged: the game as it was before 1.3.0, unchanged.
//   PULL BACK  a charged ultimate waits. Up to MaxBank (2) charges bank, and one sudden pull of the finger toward the
//              bottom of the screen (PullBackDetector) fires one of them, like a trigger.
//
// The feature flag (FeatureFlags.PullbackUltimate, default ON) gates all of it: off, the game is AUTO, the Options
// row is hidden, the cold open has no second lesson and no hint speaks of it.
//
// THE DEFAULT, decided once per install (Resolve), the first time anything asks after the update:
//   an install that has ALREADY finished the tutorial (the real HasDoneTut, under whatever developer mode shows) is
//   an existing pilot: AUTO, exactly what they know, and OfferKey is set so their next real run offers the pull once
//   (FirstTimeHints' PullBackOffer chip, the first time their ultimate goes off);
//   any other install is a new pilot: PULL BACK, which the cold open teaches (its second lesson).
// The decision is written down (ModeKey), so finishing the tutorial later never flips it. It is asked before the
// tutorial flag can be set (ColdOpen.Build / MarkDone resolve first).
//
// A pilot who replays the cold open from Options and fires its ultimate with a pull is moved to PULL BACK, unless they
// chose a mode themselves in Options (ChosenKey): the tutorial never overrides a choice.
//
// Saved in PlayerPrefs through PrefsSaver, and synced with the account like the START WORLD choice
// (ProgressSnapshot.ultimateMode: ModeKey's value, 0 = a save from before 1.3.0; the newer side wins, and a side
// that has no value never erases the other's: ProgressMerge).
public enum UltimateMode { Auto = 1, PullBack = 2 }

public static class UltimateSettings
{
    public const string ModeKey = "ultimateMode";            // int: 1 AUTO, 2 PULL BACK (absent: not decided yet)
    public const string ChosenKey = "ultimateModeChosen";    // 1: the pilot set it in Options
    public const string OfferKey = "ultimatePullOffer";      // 1: an existing pilot, still to be offered the pull
    public const int MaxBank = 2;

    public static readonly string[] AllKeys = { ModeKey, ChosenKey, OfferKey };

    // Tests (TestHarness.Sandbox pins AUTO so every suite written for the self-firing ultimate runs as it always
    // has; the pull-back suites set their own). Null in the game.
    public static UltimateMode? Forced;

    // The feature is in this build's game at all.
    public static bool Available { get { return FeatureFlags.On(FeatureFlags.PullbackUltimate); } }

    static bool loaded;
    static UltimateMode mode = UltimateMode.Auto;

    // The saved mode (deciding the install's default the first time). Not the flag: see PullBack.
    public static UltimateMode Mode
    {
        get
        {
            if (Forced.HasValue) return Forced.Value;
            Load();
            return mode;
        }
    }

    // THE QUESTION THE GAME ASKS: is the ultimate fired by a pull right now?
    public static bool PullBack { get { return Available && Mode == UltimateMode.PullBack; } }

    public static bool Chosen { get { return PlayerPrefs.GetInt(ChosenKey, 0) != 0; } }
    // An existing pilot who has not been told about the pull yet (FirstTimeHints' offer chip clears it).
    public static bool OfferDue { get { Load(); return PlayerPrefs.GetInt(OfferKey, 0) != 0; } }

    public static string Name(UltimateMode m) { return m == UltimateMode.PullBack ? "PULL BACK" : "AUTO"; }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        Resolve();
        mode = PlayerPrefs.GetInt(ModeKey, (int)UltimateMode.Auto) == (int)UltimateMode.PullBack ? UltimateMode.PullBack : UltimateMode.Auto;
    }

    // The install's default, once (see the header). True when it was decided by this call.
    public static bool Resolve()
    {
        if (PlayerPrefs.HasKey(ModeKey)) return false;
        bool existing = ExistingPilot();
        PlayerPrefs.SetInt(ModeKey, (int)DefaultFor(existing));
        if (existing) PlayerPrefs.SetInt(OfferKey, 1);
        PrefsSaver.MarkDirty();
        loaded = false;
        return true;
    }

    // Pure: an existing pilot keeps AUTO, a new one learns PULL BACK.
    public static UltimateMode DefaultFor(bool existingPilot) { return existingPilot ? UltimateMode.Auto : UltimateMode.PullBack; }

    // The save data's answer: the tutorial was finished before this version ever decided.
    public static bool ExistingPilot() { return ProgressSnapshot.RealTutorialDone; }

    // Options > ULTIMATE: the pilot's own choice.
    public static void Choose(UltimateMode m)
    {
        Write(m);
        PlayerPrefs.SetInt(ChosenKey, 1);
        PlayerPrefs.DeleteKey(OfferKey);   // they have found the setting: nothing left to offer
        PrefsSaver.MarkDirty();
    }

    // The cold open's second lesson was passed with a pull: the pilot flies PULL BACK from here, unless they chose. The
    // pull counts as one fired by pulling, so the in-run "PULL BACK TO FIRE" chip does not teach it again (PullBackHint).
    public static void OnTutorialPull()
    {
        PullBackHint.OnPullFired();
        if (!Available || Chosen) return;
        Load();
        if (mode != UltimateMode.PullBack) Write(UltimateMode.PullBack);
        PlayerPrefs.DeleteKey(OfferKey);
        PrefsSaver.MarkDirty();
    }

    // The offer chip was shown.
    public static void OfferShown()
    {
        if (!PlayerPrefs.HasKey(OfferKey)) return;
        PlayerPrefs.DeleteKey(OfferKey);
        PrefsSaver.MarkDirty();
    }

    static void Write(UltimateMode m)
    {
        Load();
        mode = m;
        PlayerPrefs.SetInt(ModeKey, (int)m);
        PrefsSaver.MarkDirty();
    }

    // ---- the account's copy (ProgressSnapshot) ---------------------------------------------------------------------

    // What goes into the snapshot: 0 while this install has not decided (nothing has asked yet), else ModeKey's value.
    public static int SyncValue { get { return PlayerPrefs.HasKey(ModeKey) ? PlayerPrefs.GetInt(ModeKey, (int)UltimateMode.Auto) : 0; } }

    // A snapshot is applied: its value replaces the local one; 0 (a save that never had one) leaves the local one alone.
    public static void ApplySync(int value)
    {
        if (value != (int)UltimateMode.Auto && value != (int)UltimateMode.PullBack) return;
        PlayerPrefs.SetInt(ModeKey, value);
        loaded = false;
    }

    // Pure (ProgressMerge): the newer side's value, unless it has none.
    public static int MergeSync(int newer, int other) { return newer != 0 ? newer : other; }

    // Forget the cache (tests that write the keys themselves, a restored save).
    public static void Reload() { loaded = false; }
}
