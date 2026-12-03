using System;
using UnityEngine;

// FIRST FLIGHT: the one-time hints of the first real runs (docs/tutorial.md).
//
// There is no tutorial level. The cold open (ColdOpen) teaches the one thing that is Pause -- let go and time
// stops, tap and you blink -- and everything else is named here, once per install, the first time it shows up in a
// real run: a one-line chip in the CodexToast strip look (FirstTimeHintsRunner draws it), and, for the three things a
// pilot has to READ before they can react (the first enemy closing in, a rail mine's warning line, the first elite), a
// SELF-PAUSE (SelfPauseSeconds): the world freezes by itself for a moment, for free.
//
// This class is the table and the save bits (pure: no scene, no clock). One PlayerPrefs key per hint. Options >
// Tutorial (leaderboard.playTut) and the Season 2 restart (Season2Migration) clear them all.
public enum HintId
{
    Blink, StarDust, ShotAtom, PauseLimit, OutOfPauses, FirstHit, Shield, MineLaser, Elite, BossWarning, Codex,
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
    // Every self-pause holds the same 3.5 s (the first enemy, a rail mine's warning line, the first elite): long enough to
    // read the line and look at the thing; a blink still ends it early.
    public const float SelfPauseSeconds = 3.5f;

    // The table, in the order a first run usually meets them (B-first-flight's beat list).
    public static readonly HintDef[] Table =
    {
        new HintDef(HintId.Blink,       "blink",       "the first enemy closes on the ship",  HintIcon.PauseBars,
                    "Time stops when you *let go*. Tap to *blink*.", SelfPauseSeconds, true),
        new HintDef(HintId.StarDust,    "stardust",    "the first star dust is on screen",    HintIcon.Thing,
                    "*Star dust*: cash for ships and boosters"),
        new HintDef(HintId.ShotAtom,    "shotatom",    "the first shot atom is on screen",     HintIcon.Thing,
                    "Kills drop *shot atoms*: they upgrade your drones"),
        new HintDef(HintId.PauseLimit,  "pauselimit",  "pauses first fall to 2",               HintIcon.PauseBars,
                    "*5 pauses* a run. Red atoms give one back"),
        new HintDef(HintId.OutOfPauses, "nopauses",    "pauses first reach 0",                 HintIcon.PauseBars,
                    "*No pauses*: time keeps running, blinks every 1 s"),
        new HintDef(HintId.FirstHit,    "firsthit",    "the first heart is lost",              HintIcon.None,
                    "A hit costs a *heart* and *5 speed*"),
        new HintDef(HintId.Shield,      "shield",      "the first blue atom is on screen",     HintIcon.Thing,
                    "*Shield*: ram them. Anything you touch breaks"),
        new HintDef(HintId.MineLaser,   "minelaser",   "a rail mine's warning line is first on screen", HintIcon.None,
                    "*Rail mine*: get off the line", SelfPauseSeconds),
        new HintDef(HintId.Elite,       "elite",       "the first elite joins the fight",      HintIcon.None,
                    "*Elite*: a blink hits for 2 hearts, not a kill", SelfPauseSeconds, true),
        new HintDef(HintId.BossWarning, "bosswarning", "the first BOSS INCOMING",              HintIcon.None,
                    "A *boss* is coming. Dodge its fire"),
        new HintDef(HintId.Codex,       "codex",       "the first codex entry",                HintIcon.None,
                    "Your *codex* lives on the home screen"),
    };

    public static int Count { get { return Table.Length; } }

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

    public static void MarkSeen(HintId id)
    {
        if (Seen(id)) return;
        PlayerPrefs.SetInt(KeyOf(id), 1);
        PrefsSaver.MarkDirty();
    }

    public static bool AllSeen
    {
        get
        {
            for (int i = 0; i < Table.Length; i++) if (PlayerPrefs.GetInt(KeyPrefix + Table[i].key, 0) == 0) return false;
            return true;
        }
    }

    // Every hint fires again (Options > Tutorial, the Season 2 restart).
    public static void ResetAll()
    {
        foreach (string k in AllKeys()) PlayerPrefs.DeleteKey(k);
        BossPauseCue.ResetSeen();   // the boss wall's PAUSE cue shows in full again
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
