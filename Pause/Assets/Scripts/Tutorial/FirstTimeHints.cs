using System;
using UnityEngine;

// FIRST FLIGHT: the one-time hints of the first real runs (docs/tutorial.md).
//
// There is no tutorial level. The cold open (ColdOpen) teaches the one thing that is Pause -- let go and time
// stops, tap and you blink -- and the few things a pilot cannot work out alone are named here, once per save, the first
// time they show up in a real run: a one-line chip in the AtlasLogToast strip look (FirstTimeHintsRunner draws it), and,
// for the three things a pilot has to READ before they can react (the first enemy closing in, a rail mine's warning
// line, the first elite), a SELF-PAUSE (SelfPauseSeconds): the world freezes by itself for a moment, for free.
//
// ONCE PER SAVE, EVER (user, 2026-12-14: "the replay replays tutorials that were already done"): a hint's bit is set,
// and written to disk at once, the moment its chip shows; the bits ride the cloud save (ProgressSnapshot.CounterKeys,
// merged by max), so a restored or second-device save does not teach them again; Options > Tutorial replays the cold
// open only, never the hints. Only the Season 2 restart (Season2Migration), a new save, clears them.
//
// TRIMMED (user, 2026-12-14: "tone back some of the more intuitive tutorial points"): the rows in Retired never fire
// (Applies is false: they count as seen). Their rows and keys stay, so a key is never reused and one can come back by
// leaving this list.
//
// This class is the table and the save bits (pure: no scene, no clock). One PlayerPrefs key per hint.
public enum HintId
{
    Blink, StarDust, ShotAtom, PauseLimit, OutOfPauses, FirstHit, Shield, MineLaser, Elite, BossWarning, AtlasLog,
    // 1.3.0, the pull-back ultimate (UltimateSettings). PullBack REPEATS, with backoff (PullBackHint), for a pilot who
    // fires by pulling; PullBackOffer shows once to an existing pilot still on AUTO. Each applies to one kind of pilot
    // only (FirstTimeHints.Applies): to everyone else it counts as seen.
    PullBack, PullBackOffer,
    // DUST LEVEL-UPS (flag, on by default since 1.5.0): shown once, just before the first pick-1-of-3 screen ever (DronePicks). Only for a
    // pilot with the feature on (Applies): to everyone else it counts as seen.
    LevelUp,
    // THE UPGRADE QUEUE (docs/upgrade-queue.md): shown once, the first time something waits in the flight.
    UpgradeBadge,
}

// The chip's icon: none, the two pause bars (drawn), or the sprite of the thing itself (the pickup that set it off).
public enum HintIcon { None, PauseBars, Thing }

public struct HintDef
{
    public HintId id;
    public string key;        // the save bit's name (stable: never rename a shipped one)
    public string trigger;    // what the runner watches for
    public HintIcon icon;
    public string line;       // *emphasis* between asterisks
    public float selfPause;   // seconds of free freeze; 0 = chip only
    public bool ring;         // a ring marks the thing while the self-pause holds

    public HintDef(HintId id, string key, string trigger, HintIcon icon, string line, float selfPause = 0f, bool ring = false)
    {
        this.id = id; this.key = key; this.trigger = trigger; this.icon = icon; this.line = line;
        this.selfPause = selfPause; this.ring = ring;
    }
}

public static class FirstTimeHints
{
    public const string KeyPrefix = "hint_seen_";
    public const float ChipSeconds = 3f;          // the shortest a chip stays up (DwellSeconds: longer lines stay longer)
    // Reading time: a line is up at least ReadBase + ReadPerChar a character after its fade-in, never under ChipSeconds.
    public const float ReadBase = 1.2f, ReadPerChar = .06f;
    // Breathing room: after a chip goes by itself, the next one waits this long (real time) before it shows.
    public const float GapSeconds = .8f;
    public const int SelfPauseCap = 6;            // per run: a free freeze is a gift, never a habit
    // Every self-pause holds the same 2.5 s (the first enemy, a rail mine's warning line, the first elite): long enough to
    // read the short line and look at the thing; a blink still ends it early. (3.5 s until 2026-12-14: less freezing.)
    public const float SelfPauseSeconds = 2.5f;

    // The table, in the order a first run usually meets them (B-first-flight's beat list).
    public static readonly HintDef[] Table =
    {
        new HintDef(HintId.Blink,       "blink",       "the first enemy closes on the ship",  HintIcon.PauseBars,
                    "*Let go* to stop time. *Tap* to blink", SelfPauseSeconds, true),
        new HintDef(HintId.StarDust,    "stardust",    "the first star dust is on screen",    HintIcon.Thing,
                    "*Star dust*: cash for ships and boosters"),
        new HintDef(HintId.ShotAtom,    "shotatom",    "the first shot atom is on screen",     HintIcon.Thing,
                    "Kills drop *shot atoms*: they upgrade your drones"),
        new HintDef(HintId.PauseLimit,  "pauselimit",  "pauses first fall to 2",               HintIcon.PauseBars,
                    "*5 pauses* a run. Red atoms give one back"),
        new HintDef(HintId.OutOfPauses, "nopauses",    "pauses first reach 0",                 HintIcon.PauseBars,
                    "*Out of pauses*. *Red atoms* give one back"),
        new HintDef(HintId.FirstHit,    "firsthit",    "the first heart is lost",              HintIcon.None,
                    "A hit costs a *heart* and *5 speed*"),
        new HintDef(HintId.Shield,      "shield",      "the first blue atom is on screen",     HintIcon.Thing,
                    "*Shield*: ram them. Anything you touch breaks"),
        new HintDef(HintId.MineLaser,   "minelaser",   "a rail mine's warning line is first on screen", HintIcon.None,
                    "*Rail mine*: get off the line", SelfPauseSeconds),
        new HintDef(HintId.Elite,       "elite",       "the first elite joins the fight",      HintIcon.None,
                    "*Elite*: a blink hits it hard, not a kill", SelfPauseSeconds, true),
        new HintDef(HintId.BossWarning, "bosswarning", "the first BOSS INCOMING",              HintIcon.None,
                    "A *boss* is coming. Dodge its fire"),
        new HintDef(HintId.AtlasLog,       "codex",       "the first Atlas Log entry",                HintIcon.None,
                    "Your *Atlas Log* lives on the home screen"),
        new HintDef(HintId.PullBack,    "pullback",    "an ultimate is charged and held (PULL BACK), with backoff", HintIcon.None,
                    "*PULL BACK* TO FIRE"),
        new HintDef(HintId.PullBackOffer, "pullbackoffer", "an existing pilot's ultimate fires itself (AUTO)", HintIcon.None,
                    "New: *pull back* to fire. *Settings* > ULTIMATE"),
        new HintDef(HintId.LevelUp,     "levelup",     "the first level-up pick is about to open (dust level-ups)", HintIcon.None,
                    "Level up! *Pick* one upgrade"),
        new HintDef(HintId.UpgradeBadge, "upgradebadge", "something first waits in the upgrade queue", HintIcon.Thing,
                    "*Upgrades* wait for you: *let go* to open them"),
    };

    public static int Count { get { return Table.Length; } }

    // Toned back (2026-12-14): things a pilot works out alone. Star dust and shot atoms are picked up and spent on sight;
    // the pause count was taught by the cold open ("5 A RUN"; its refill moved into the OutOfPauses line); the heart lost
    // shows on the HUD; the shield shows itself; BOSS INCOMING is its own banner; NEW ATLAS LOG ENTRY is its own toast.
    public static readonly HintId[] Retired =
    {
        HintId.StarDust, HintId.ShotAtom, HintId.PauseLimit, HintId.FirstHit, HintId.Shield, HintId.BossWarning, HintId.AtlasLog,
    };
    public static bool IsRetired(HintId id) { return Array.IndexOf(Retired, id) >= 0; }

    // How long a line needs to be read (pure): ReadBase + ReadPerChar per character of its plain text.
    public static float ReadSeconds(string line) { return ReadBase + ReadPerChar * Plain(line).Length; }
    public static float ReadSeconds(HintId id) { return ReadSeconds(Def(id).line); }

    // How long hint `id`'s chip stays up (reading time, so a pause never eats it): its fade-in and its reading time, at
    // least ChipSeconds.
    public static float DwellSeconds(HintId id)
    {
        return Mathf.Max(ChipSeconds, FirstTimeHintsRunner.InDuration + ReadSeconds(id));
    }

    public static HintDef Def(HintId id)
    {
        for (int i = 0; i < Table.Length; i++) if (Table[i].id == id) return Table[i];
        return default(HintDef);
    }

    public static string KeyOf(HintId id) { return KeyPrefix + Def(id).key; }

    // Every save bit (Season2Migration, Options > Tutorial, tests).
    public static string[] AllKeys()
    {
        var keys = new string[Table.Length];
        for (int i = 0; i < Table.Length; i++) keys[i] = KeyPrefix + Table[i].key;
        return keys;
    }

    public static bool Seen(HintId id) { return PlayerPrefs.GetInt(KeyOf(id), 0) != 0; }

    // Is hint `id` for this pilot at all? The two pull-back hints are each for one kind of pilot (the ultimate fired
    // by a pull / an existing pilot on AUTO who has not been offered it); every other hint is for
    // everyone but the Retired ones. A hint that does not apply counts as seen: it never fires and never keeps the runner
    // alive.
    public static bool Applies(HintId id)
    {
        if (id == HintId.LevelUp) return RunLevel.On && !RandomUpgrades.Enabled;   // (the hint belongs to the first real card offer)
        if (id == HintId.UpgradeBadge) return RunLevel.On && !RandomUpgrades.Enabled && !UpgradeQueue.ForceOffForTests && UpgradeQueue.Enabled;
        if (id == HintId.PullBack) return UltimateSettings.PullBack;
        if (id == HintId.PullBackOffer) return UltimateSettings.Mode == UltimateMode.Auto && UltimateSettings.OfferDue;
        return !IsRetired(id);
    }
    // Shown again and again (PullBackHint decides when, and when it has been shown enough).
    public static bool Repeats(HintId id) { return id == HintId.PullBack; }

    // Seen: written to disk now, not at the next batched save (a quit or a crash in the next 10 s would show it again).
    // A handful of writes per save, ever.
    public static void MarkSeen(HintId id)
    {
        if (Seen(id)) return;
        PlayerPrefs.SetInt(KeyOf(id), 1);
        PrefsSaver.SaveNow();
    }

    public static bool AllSeen
    {
        get
        {
            for (int i = 0; i < Table.Length; i++)
                if (PlayerPrefs.GetInt(KeyPrefix + Table[i].key, 0) == 0 && Applies(Table[i].id)) return false;
            return true;
        }
    }

    // Every hint fires again: a new save (the Season 2 restart). Options > Tutorial does not (it replays the cold open only).
    public static void ResetAll()
    {
        foreach (string k in AllKeys()) PlayerPrefs.DeleteKey(k);
        PullBackHint.Reset();
        PrefsSaver.MarkDirty();
    }

    // The line without its emphasis marks, and as rich text with the emphasis in `colour`.
    public static string Plain(string line) { return line == null ? "" : line.Replace("*", ""); }

    public static string Rich(string line, Color colour)
    {
        if (string.IsNullOrEmpty(line)) return "";
        string hex = ColorUtility.ToHtmlStringRGB(colour);
        var sb = new System.Text.StringBuilder(line.Length + 32);
        bool open = false;
        foreach (char c in line)
        {
            if (c != '*') { sb.Append(c); continue; }
            sb.Append(open ? "</color>" : "<color=#" + hex + ">");
            open = !open;
        }
        if (open) sb.Append("</color>");
        return sb.ToString();
    }

    // ---- the live run (FirstTimeHintsRunner sets these; the run's clock and input read them) -------------------

    // The world is held frozen: a self-pause is running, or a press that began on a chip is down (the tap that
    // dismisses a chip is never a steer, a blink or a resume). moveBackGround asks every frame.
    public static bool HoldsWorld { get { return Runner != null && Runner.HoldsWorld; } }

    // A press right now is free: it never spends a pause (score, movePlayer, PauseSlam), like a boss entrance's.
    public static bool FreePress { get { return Runner != null && Runner.FreePress; } }

    // The press that is down began on a chip: the ship stays where it is (movePlayer).
    public static bool PressOnChip { get { return Runner != null && Runner.PressOnChip; } }

    public static FirstTimeHintsRunner Runner;

    // The cap, pure: may self-pause number `used + 1` of this run start?
    public static bool MaySelfPause(int used, float seconds) { return seconds > 0f && used < SelfPauseCap; }
}

// "PULL BACK TO FIRE" (FirstTimeHints' PullBack chip; FirstTimeHintsRunner watches the bank).
//
// ONCE PER SAVE (2026-12-14; it was a backoff that showed on charges 1, 3, 6 and 11, and so came back run after run):
// the chip shows the first time an ultimate is charged and held, and never again. It never shows at all to a pilot who
// has already fired one by pulling (MasteredPulls) -- the cold open's own pull counts (UltimateSettings.OnTutorialPull),
// so a pilot who just passed lesson two is not taught it again. The backoff (Gaps) stays for a MaxShows above 1.
//
// Three small PlayerPrefs counters, synced with the save like every hint bit (ProgressSnapshot.CounterKeys).
public static class PullBackHint
{
    public const string ShowsKey = "hint_pullback_shows", SkippedKey = "hint_pullback_skipped", PullsKey = "hint_pullback_pulls";
    public const int MaxShows = 1, MasteredPulls = 1;
    // Charges that pass without the chip after show number i + 1 (with MaxShows 4 the shows landed on charges 1, 3, 6, 11).
    public static readonly int[] Gaps = { 1, 2, 4 };

    public static readonly string[] AllKeys = { ShowsKey, SkippedKey, PullsKey };

    public static int Shows { get { return PlayerPrefs.GetInt(ShowsKey, 0); } }
    public static int Skipped { get { return PlayerPrefs.GetInt(SkippedKey, 0); } }
    public static int Pulls { get { return PlayerPrefs.GetInt(PullsKey, 0); } }

    // Pure: nothing more to show.
    public static bool DoneFor(int shows, int pulls) { return shows >= MaxShows || pulls >= MasteredPulls; }
    // Pure: with `shows` chips shown, `skipped` charges gone by since the last one and `pulls` fired, does this
    // charge show the chip?
    public static bool ShowsOn(int shows, int skipped, int pulls)
    {
        if (DoneFor(shows, pulls)) return false;
        if (shows <= 0) return true;
        return skipped >= Gaps[Mathf.Min(shows, Gaps.Length) - 1];
    }

    public static bool Done { get { return DoneFor(Shows, Pulls); } }

    // An ultimate was just charged and is held. True when the chip is due now (the caller then asks for it; Shown()
    // counts it only when it really reached the screen). False: the charge is one of the backoff's skipped ones.
    public static bool OnCharged()
    {
        if (ShowsOn(Shows, Skipped, Pulls)) return true;
        if (!Done) { PlayerPrefs.SetInt(SkippedKey, Skipped + 1); PrefsSaver.MarkDirty(); }
        return false;
    }

    // The chip was shown.
    public static void Shown()
    {
        PlayerPrefs.SetInt(ShowsKey, Shows + 1);
        PlayerPrefs.SetInt(SkippedKey, 0);
        if (Done) FirstTimeHints.MarkSeen(HintId.PullBack);
        PrefsSaver.MarkDirty();
    }

    // The pilot fired an ultimate by pulling.
    public static void OnPullFired()
    {
        int pulls = Pulls;
        if (pulls >= MasteredPulls) return;
        PlayerPrefs.SetInt(PullsKey, pulls + 1);
        if (Done) FirstTimeHints.MarkSeen(HintId.PullBack);
        PrefsSaver.MarkDirty();
    }

    public static void Reset()
    {
        foreach (string k in AllKeys) PlayerPrefs.DeleteKey(k);
    }
}
