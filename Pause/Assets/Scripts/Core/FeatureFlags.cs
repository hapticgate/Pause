using System;
using System.Collections.Generic;
using UnityEngine;

// FEATURE FLAGS (developer mode only; Options > developer section > FEATURE FLAGS, FeatureFlagsPanel): one registry of
// every feature that can be switched on or off at runtime, so a developer can test a build with any of them off.
//
//   A FLAG    id (the PlayerPrefs key's suffix), label, group, default, and how the game reads it:
//             PULL  the feature's own entry point asks FeatureFlags.On(flag) -- one line there, nowhere else
//                   (the 1.3.0 features, the ads switch)
//             PUSH  the feature already has a static switch (ScoreRules.ComboEnabled, PlanetSkip.Enabled, ...): the flag
//                   writes it (Apply) and the feature's code is not touched at all
//   OVERRIDE  a flag set on the page is saved as "featureFlag.<id>" (1 / 0); no key = the default. Overrides take
//             effect ONLY while developer mode is on (DeveloperUnlocks.Enabled: editor, development and PAUSE_DEV builds,
//             never a release build): with it off -- and always for players -- every flag is its default. Switching
//             developer mode off or on re-applies the PUSH flags (DeveloperUnlocks.Changed); RESET ALL drops every override.
//   RETIRED   a flag taken out of the registry (its feature permanently on) is listed in RetiredIds: its old saved key is
//             never read and is deleted once on launch (SweepRetired).
//
// Hot paths read On(): with no override saved it is two mask tests (no PlayerPrefs read), so a release build pays nothing.
public static class FeatureFlags
{
    public const string KeyPrefix = "featureFlag.";

    public sealed class Flag
    {
        public readonly int Index;
        public readonly string Id, Label, Group, Note;
        public readonly bool Default;
        readonly Func<bool> read;     // PUSH: the feature's own switch (null for PULL)
        readonly Action<bool> write;

        internal Flag(int index, string id, string label, string group, bool on, string note, Func<bool> read, Action<bool> write)
        {
            Index = index; Id = id; Label = label; Group = group; Default = on; Note = note;
            this.read = read; this.write = write;
        }

        public string Key { get { return KeyPrefix + Id; } }
        public bool Pushed { get { return write != null; } }

        // What the game uses now: the override while developer mode is on, else the default.
        public bool On { get { return FeatureFlags.On(this); } }
        // An override is saved (whether or not developer mode lets it apply).
        public bool Overridden { get { return FeatureFlags.HasOverride(this); } }
        // The page's "changed" mark: saved to something other than the default.
        public bool Changed { get { return Overridden && OverrideValue != Default; } }
        public bool OverrideValue { get { return FeatureFlags.OverrideValue(this); } }
        // PUSH: what the feature's own switch says right now (tests; null for PULL).
        public bool? Live { get { return read != null ? read() : (bool?)null; } }

        public void Set(bool on) { FeatureFlags.Set(this, on); }
        public void Clear() { FeatureFlags.Clear(this); }
        internal void Write(bool on) { if (write != null) write(on); }
    }

    static readonly List<Flag> all = new List<Flag>();
    public static IReadOnlyList<Flag> All { get { return all; } }

    // ---- groups (page order) ----
    public const string Group130 = "1.3.0";
    public const string Group150 = "1.5.0";
    public const string GroupScoring = "SCORING";
    public const string GroupAds = "ADS";
    public static readonly string[] Groups = { Group130, Group150, GroupScoring, GroupAds };

    // ONLY KILL-SWITCHES (1.3.0 trim, user: "features we've fully launched we can remove the ff"): a flag stays only while
    // the owner may need to switch its feature off to test or rule it out -- the big new 1.3.0 systems, the scoring rules
    // the boards compare, the ads. Launched polish, cosmetics and the systems shipped before 1.3.0 are permanently on and
    // their flags are gone (RetiredIds: their saved overrides are ignored and swept once).

    // ---- 1.3.0 (PULL: one check at each feature's entry point) ----
    public static readonly Flag LimitBreak = Pull("limit_break", "LIMIT BREAK", Group130, "ShipLimitBreak.AtFinalUpgrade");
    public static readonly Flag DustOffer = Pull("dust_offer", "SHORT ON STARDUST OFFER", Group130, "DustOffer.TryBuild");
    public static readonly Flag GravityRun = Pull("gravity_run", "GRAVITY RUN RUSH", Group130, "GravityRun.Active: x3 dust, x2 atoms, x1.5 fire, held elites");
    // Off: the ultimate fires itself as before 1.3.0 (AUTO), Options has no ULTIMATE row, the cold open has no second lesson.
    public static readonly Flag PullbackUltimate = Pull("pullback_ultimate", "PULL-BACK ULTIMATE", Group130, "UltimateSettings.PullBack / Available");
    // Off: existing pilots get no pull-only cold open after the update (AUTO + the one-time chip only, as before).
    public static readonly Flag TriggerLessonOnUpdate = Pull("trigger_lesson_on_update", "UPDATE: PULL-BACK LESSON", Group130, "TriggerLesson.Due");
    public static readonly Flag PlanetSkip = Push("planet_skip", "ORBIT SLINGSHOT", Group130, () => global::PlanetSkip.Enabled, v => global::PlanetSkip.Enabled = v);

    // ---- 1.5.0, ON by default (PULL) ----
    // DUST LEVEL-UPS (docs/dust-levelup.md; RunLevel.On): star dust drops only from enemy deaths (DustDrops), catching it fills the
    // board's level bar (RunLevel, LevelBarHud), and each level-up opens a pick-1-of-3 drone upgrade (DronePicks). Elites
    // sometimes drop a chest, bosses a vault. Shipped on in 1.5.0; the flag stays as a kill-switch. Off (a developer
    // override only: players always get the default): the game is exactly as before (dust trails, the flight trickle,
    // random coins).
    public static readonly Flag DustLevelUp = Pull("dust_levelup", "DUST LEVEL-UPS + DRONE PICKS", Group150, "RunLevel.On");

    // ---- scoring (PUSH) ----
    public static readonly Flag KillChain = Push("kill_chain", "KILL CHAIN COMBO", GroupScoring, () => ScoreRules.ComboEnabled, v => ScoreRules.ComboEnabled = v);
    public static readonly Flag SpeedMultiplier = Push("speed_multiplier", "SPEED MULTIPLIER", GroupScoring, () => ScoreRules.SpeedMultiplierEnabled, v => ScoreRules.SpeedMultiplierEnabled = v);

    // ---- ads ----
    // (developer mode otherwise forces ads on with test units: AdsConfig.Resolve)
    public static readonly Flag Ads = Pull("ads", "ADS", GroupAds, "AdsConfig.Enabled");
    // Read once per launch (AdProviderChoice.Active): takes effect on the next launch.
    public static readonly Flag AdMob = Pull("admob", "ADMOB PROVIDER (RELAUNCH)", GroupAds, "AdProviderChoice.Active", false);

    // Flags removed from the registry (their features are permanently on). A developer's saved "featureFlag.<id>" override
    // for one of these is never read (Load reads registered flags only) and is deleted the first time it is found
    // (SweepRetired, on launch). An id still registered is skipped (a flag retired by a change not merged yet).
    public static readonly string[] RetiredIds =
    {
        "limit_break_smash", "limit_break_cue", "limit_break_storm", "drone_upgrade_ping", "dust_offer_bonus", "upgrade_card_short",
        "rush_guns", "cannon_4", "cloud_buildup", "dock_shop_link", "gravity_elite_drip", "dodge_probe",
        "altitude_change", "planetfall", "liftoff", "run_entry", "cloud_shadows", "desert_worms", "lane_metrics",
        "pilots", "elite_evasion", "hostile_fire", "hazard_size", "top_guard", "death_combo", "shove_crash", "kill_cam",
        "crash_domino", "hit_feedback",
        "boss_signatures", "boss_specials", "boss_pause_check", "boss_beat", "boss_shot_depth",
    };

    static Flag Pull(string id, string label, string group, string note, bool on = true)
    {
        var f = new Flag(all.Count, id, label, group, on, note, null, null);
        all.Add(f);
        return f;
    }

    static Flag Push(string id, string label, string group, Func<bool> read, Action<bool> write, bool on = true)
    {
        var f = new Flag(all.Count, id, label, group, on, null, read, write);
        all.Add(f);
        return f;
    }

    public static Flag Find(string id)
    {
        foreach (var f in all) if (f.Id == id) return f;
        return null;
    }

    public static IEnumerable<string> AllKeys
    {
        get { foreach (var f in all) yield return f.Key; }
    }

    // The keys of the retired flags (RetiredIds) that are no longer registered.
    public static IEnumerable<string> RetiredKeys
    {
        get { foreach (string id in RetiredIds) if (Find(id) == null) yield return KeyPrefix + id; }
    }

    // A retired flag's saved override is deleted the first time it is found (on launch): a key left behind by an older
    // developer build would otherwise sit in PlayerPrefs for good. Returns how many it deleted (0 once swept).
    public static int SweepRetired()
    {
        int n = 0;
        foreach (string key in RetiredKeys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            PlayerPrefs.DeleteKey(key);
            n++;
        }
        if (n > 0) PlayerPrefs.Save();
        return n;
    }

    // ---- the overrides: cached as two bit masks (value types: a test sandbox's snapshot puts them back exactly) ----
    static bool loaded;
    static ulong hasMask, onMask, pushedMask;

    static ulong Bit(Flag f) { return 1UL << f.Index; }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        hasMask = onMask = 0UL;
        foreach (var f in all)
        {
            if (!PlayerPrefs.HasKey(f.Key)) continue;
            hasMask |= Bit(f);
            if (PlayerPrefs.GetInt(f.Key, f.Default ? 1 : 0) != 0) onMask |= Bit(f);
        }
    }

    // Read the saved overrides again (tests that write the keys themselves).
    public static void Reload() { loaded = false; Load(); }

    public static bool HasOverride(Flag f) { Load(); return (hasMask & Bit(f)) != 0; }
    static bool OverrideValue(Flag f) { Load(); return (onMask & Bit(f)) != 0; }
    public static int ChangedCount
    {
        get { int n = 0; foreach (var f in all) if (f.Changed) n++; return n; }
    }

    // THE ENTRY POINT CHECK: the default unless developer mode is on and the flag is overridden.
    public static bool On(Flag f)
    {
        if (f == null) return true;
        Load();
        ulong b = Bit(f);
        if ((hasMask & b) == 0) return f.Default;
        return DeveloperUnlocks.Enabled ? (onMask & b) != 0 : f.Default;
    }

    // The page: only while developer mode is on (an override is never written outside it).
    public static bool Set(Flag f, bool on)
    {
        if (f == null || !DeveloperUnlocks.Enabled) return false;
        Load();
        PlayerPrefs.SetInt(f.Key, on ? 1 : 0);
        hasMask |= Bit(f);
        if (on) onMask |= Bit(f); else onMask &= ~Bit(f);
        PlayerPrefs.Save();
        Apply();
        return true;
    }

    public static void Clear(Flag f)
    {
        if (f == null) return;
        Load();
        PlayerPrefs.DeleteKey(f.Key);
        hasMask &= ~Bit(f);
        onMask &= ~Bit(f);
        PlayerPrefs.Save();   // (as Set: a flag flipped back to its default must not return after a kill)
        Apply();
    }

    // RESET ALL: every override dropped, every flag back to its default.
    public static void ResetAll()
    {
        foreach (var f in all) PlayerPrefs.DeleteKey(f.Key);
        loaded = true;
        hasMask = onMask = 0UL;
        PlayerPrefs.Save();
        Apply();
    }

    // PUSH flags: write each overridden one's effective value into its feature's switch; one this registry changed
    // before and no longer overrides (reset, developer mode off) goes back to its default. A switch never touched by an
    // override is left alone (tests and previews set those themselves).
    public static void Apply()
    {
        Load();
        foreach (var f in all)
        {
            if (!f.Pushed) continue;
            ulong b = Bit(f);
            if ((hasMask & b) != 0 && DeveloperUnlocks.Enabled) { f.Write(On(f)); pushedMask |= b; }
            else if ((pushedMask & b) != 0) { f.Write(f.Default); pushedMask &= ~b; }
        }
    }

    // Test sandbox: start with no override at all (whatever the editor's own PlayerPrefs hold).
    public static void ClearForTests()
    {
        // a PUSH switch this registry changed goes back to its default first (zeroing pushedMask alone left it at the
        // override: Apply would never put it back)
        foreach (var f in all) if ((pushedMask & Bit(f)) != 0) f.Write(f.Default);
        foreach (var f in all) PlayerPrefs.DeleteKey(f.Key);
        loaded = true;
        hasMask = onMask = pushedMask = 0UL;
    }

    [RuntimeInitializeOnLoadMethod]
    static void Boot()
    {
        DeveloperUnlocks.Changed -= Apply;
        DeveloperUnlocks.Changed += Apply;
        SweepRetired();
        Reload();
        Apply();
    }
}
