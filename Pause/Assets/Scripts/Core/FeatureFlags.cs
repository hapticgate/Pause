using System;
using System.Collections.Generic;
using UnityEngine;

// FEATURE FLAGS (developer mode only; Options > developer section > FEATURE FLAGS, FeatureFlagsPanel): one registry of
// every feature that can be switched on or off at runtime, so a developer can test a build with any of them off.
//
//   A FLAG    id (the PlayerPrefs key's suffix), label, group, default, and how the game reads it:
//             PULL  the feature's own entry point asks FeatureFlags.On(flag) -- one line there, nowhere else
//                   (the 1.3.0 features, the ads switch)
//             PUSH  the feature already has a static switch (ScoreRules.ComboEnabled, KillCam.Enabled, ...): the flag
//                   writes it (Apply) and the feature's code is not touched at all
//   OVERRIDE  a flag set on the page is saved as "featureFlag.<id>" (1 / 0); no key = the default. Overrides take
//             effect ONLY while developer mode is on (DeveloperUnlocks.Enabled: editor, development and PAUSE_DEV builds,
//             never a release build): with it off -- and always for players -- every flag is its default. Switching
//             developer mode off or on re-applies the PUSH flags (DeveloperUnlocks.Changed); RESET ALL drops every override.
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
    public const string GroupScoring = "SCORING";
    public const string GroupAds = "ADS";
    public const string GroupWorlds = "WORLDS";
    public const string GroupCombat = "COMBAT";
    public const string GroupBosses = "BOSSES";
    public static readonly string[] Groups = { Group130, GroupScoring, GroupAds, GroupWorlds, GroupCombat, GroupBosses };

    // ---- 1.3.0 (PULL: one check at each feature's entry point) ----
    public static readonly Flag LimitBreak = Pull("limit_break", "LIMIT BREAK", Group130, "ShipLimitBreak.AtFinalUpgrade");
    public static readonly Flag LimitBreakSmash = Pull("limit_break_smash", "LIMIT BREAK SMASH FX", Group130, "SpaceDock.BuyLimit");
    // Off: no LIMIT BREAK cue on the berths and the card, no one-time callout (the LIMIT row itself is unchanged).
    public static readonly Flag LimitBreakCue = Pull("limit_break_cue", "LIMIT BREAK CUE", Group130, "LimitBreakCue.ShowsFor");
    public static readonly Flag LimitBreakStorm = Pull("limit_break_storm", "LIMIT BREAK STORM FX", Group130, "LimitBreakPulse.Storm (PixelLab swirl + crackle)");
    // Off: a drone core or the boss's new drone comes in silently, as before (DroneUpgradePing).
    public static readonly Flag DroneUpgradePing = Pull("drone_upgrade_ping", "DRONE UPGRADE PING", Group130, "DroneUpgradePing.Notify");
    public static readonly Flag DustOffer = Pull("dust_offer", "SHORT ON STARDUST OFFER", Group130, "DustOffer.TryBuild");
    public static readonly Flag DustOfferBonus = Pull("dust_offer_bonus", "OFFER +25% BONUS", Group130, "DustOfferRules.BonusFor");
    public static readonly Flag UpgradeCardShort = Pull("upgrade_card_short", "UPGRADE CARD: SHORT", Group130, "UpgradeOfferRules.ChooseAny");
    public static readonly Flag GravityRun = Pull("gravity_run", "GRAVITY RUN RUSH", Group130, "GravityRun.Active: x3 dust, x2 atoms, x1.5 fire, held elites");
    public static readonly Flag RushGuns = Pull("rush_guns", "RUSH GUNS", Group130, "RushGuns.Step");
    public static readonly Flag FourthCannon = Pull("cannon_4", "4TH CANNON TYPE", Group130, "GroundCannonTuning.TypeAt");
    public static readonly Flag CloudBuildUp = Pull("cloud_buildup", "CLOUD BUILD-UP", Group130, "AltitudeClouds.BuildSeconds / BuildGrow");
    // Off: the ultimate fires itself as before 1.3.0 (AUTO), Options has no ULTIMATE row, the cold open has no second lesson.
    public static readonly Flag PullbackUltimate = Pull("pullback_ultimate", "PULL-BACK ULTIMATE", Group130, "UltimateSettings.PullBack / Available");
    // Off: a short BUY in the Space Dock only says NEED n MORE (no GET STAR DUST action, no Shop over the dock).
    public static readonly Flag DockShopLink = Pull("dock_shop_link", "DOCK: GET STAR DUST", Group130, "DockShopLink.Enabled");
    // Off: existing pilots get no pull-only cold open after the update (AUTO + the one-time chip only, as before).
    public static readonly Flag TriggerLessonOnUpdate = Pull("trigger_lesson_on_update", "UPDATE: PULL-BACK LESSON", Group130, "TriggerLesson.Due");
    // Off: down low the dogfight stops at its MaxPerPass allowance (no more elites for the rest of the gravity run).
    public static readonly Flag GravityEliteDrip = Pull("gravity_elite_drip", "GRAVITY RUN ELITE DRIP", Group130, "GravityRunTuning.EliteDrip (EliteDogfight)");
    public static readonly Flag PlanetSkip = Push("planet_skip", "ORBIT SLINGSHOT", Group130, () => global::PlanetSkip.Enabled, v => global::PlanetSkip.Enabled = v);

    // ---- scoring and achievements (PUSH) ----
    public static readonly Flag KillChain = Push("kill_chain", "KILL CHAIN COMBO", GroupScoring, () => ScoreRules.ComboEnabled, v => ScoreRules.ComboEnabled = v);
    public static readonly Flag SpeedMultiplier = Push("speed_multiplier", "SPEED MULTIPLIER", GroupScoring, () => ScoreRules.SpeedMultiplierEnabled, v => ScoreRules.SpeedMultiplierEnabled = v);
    public static readonly Flag DodgeProbe = Push("dodge_probe", "PERFECT DODGE PROBE", GroupScoring, () => AchievementTracker.DodgeProbeEnabled, v => AchievementTracker.DodgeProbeEnabled = v);

    // ---- ads ----
    // (developer mode otherwise forces ads on with test units: AdsConfig.Resolve)
    public static readonly Flag Ads = Pull("ads", "ADS", GroupAds, "AdsConfig.Enabled");
    // Read once per launch (AdProviderChoice.Active): takes effect on the next launch.
    public static readonly Flag AdMob = Pull("admob", "ADMOB PROVIDER (RELAUNCH)", GroupAds, "AdProviderChoice.Active", false);

    // ---- worlds (PUSH) ----
    public static readonly Flag AltitudeChange = Push("altitude_change", "ALTITUDE CHANGE", GroupWorlds, () => AltitudeTuning.Enabled, v => AltitudeTuning.Enabled = v);
    public static readonly Flag Planetfall = Push("planetfall", "PLANETFALL", GroupWorlds, () => PlanetfallCatalog.Enabled, v => PlanetfallCatalog.Enabled = v);
    public static readonly Flag Liftoff = Push("liftoff", "LIFT-OFF", GroupWorlds, () => LiftoffCatalog.Enabled, v => LiftoffCatalog.Enabled = v);
    public static readonly Flag RunEntry = Push("run_entry", "RUN ENTRY CINEMATIC", GroupWorlds, () => WorldEntry.Enabled, v => WorldEntry.Enabled = v);
    public static readonly Flag CloudShadows = Push("cloud_shadows", "CLOUD SHADOWS", GroupWorlds, () => CloudShadowLayer.Enabled, v => CloudShadowLayer.Enabled = v);
    public static readonly Flag DesertWorms = Push("desert_worms", "DESERT SAND WORMS", GroupWorlds, () => DesertTuning.WormsEnabled, v => DesertTuning.WormsEnabled = v);
    public static readonly Flag WideLane = Push("lane_metrics", "WIDE-SCREEN LANE", GroupWorlds, () => LaneMetrics.Enabled, v => LaneMetrics.Enabled = v);

    // ---- combat (PUSH) ----
    public static readonly Flag Pilots = Push("pilots", "ENEMY PILOTS", GroupCombat, () => EnemyBrain.PilotsEnabled, v => EnemyBrain.PilotsEnabled = v);
    public static readonly Flag EliteEvasion = Push("elite_evasion", "ELITE EVASION", GroupCombat, () => global::EliteEvasion.Enabled, v => global::EliteEvasion.Enabled = v);
    public static readonly Flag HostileFire = Push("hostile_fire", "HOSTILE FRIENDLY FIRE", GroupCombat, () => FriendlyFire.HostileFireEnabled, v => FriendlyFire.HostileFireEnabled = v);
    public static readonly Flag HazardSizes = Push("hazard_size", "HAZARD SIZES", GroupCombat, () => HazardSize.Enabled, v => HazardSize.Enabled = v);
    public static readonly Flag TopGuard = Push("top_guard", "TOP SPAWN GUARD", GroupCombat, () => global::TopGuard.Enabled, v => global::TopGuard.Enabled = v);
    public static readonly Flag DeathCombo = Push("death_combo", "DEATH COMBO", GroupCombat, () => global::DeathCombo.Enabled, v => global::DeathCombo.Enabled = v);
    public static readonly Flag ShoveCrash = Push("shove_crash", "SHOVE CRASH", GroupCombat, () => global::ShoveCrash.Enabled, v => global::ShoveCrash.Enabled = v);
    public static readonly Flag KillCam = Push("kill_cam", "KILL CAM", GroupCombat, () => global::KillCam.Enabled, v => global::KillCam.Enabled = v);
    public static readonly Flag CrashDomino = Push("crash_domino", "CRASH DOMINO", GroupCombat, () => DeathCrash.DominoEnabled, v => DeathCrash.DominoEnabled = v);
    public static readonly Flag HitFeedback = Push("hit_feedback", "HIT SCREEN EFFECTS", GroupCombat, () => global::HitFeedback.Enabled, v => global::HitFeedback.Enabled = v);

    // ---- bosses (PUSH) ----
    public static readonly Flag BossSignatures = Push("boss_signatures", "BOSS SIGNATURE ATTACKS", GroupBosses, () => BossSignatureTuning.Enabled, v => BossSignatureTuning.Enabled = v);
    public static readonly Flag BossSpecials = Push("boss_specials", "BOSS SPECIALS", GroupBosses, () => global::BossSpecials.Enabled, v => global::BossSpecials.Enabled = v);
    public static readonly Flag BossPauseCheck = Push("boss_pause_check", "BOSS PAUSE CHECK", GroupBosses, () => global::BossPauseCheck.Enabled, v => global::BossPauseCheck.Enabled = v);
    public static readonly Flag BossBeat = Push("boss_beat", "BOSS BEAT SYNC", GroupBosses, () => global::BossBeat.Enabled, v => global::BossBeat.Enabled = v);
    public static readonly Flag BossShotDepth = Push("boss_shot_depth", "BOSS 3D SHOTS", GroupBosses, () => global::BossShotDepth.Enabled, v => global::BossShotDepth.Enabled = v);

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
        foreach (var f in all) PlayerPrefs.DeleteKey(f.Key);
        loaded = true;
        hasMask = onMask = pushedMask = 0UL;
    }

    [RuntimeInitializeOnLoadMethod]
    static void Boot()
    {
        DeveloperUnlocks.Changed -= Apply;
        DeveloperUnlocks.Changed += Apply;
        Reload();
        Apply();
    }
}
