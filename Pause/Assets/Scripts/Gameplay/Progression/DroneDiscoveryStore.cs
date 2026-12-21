using System.Collections.Generic;
using System.Text;
using UnityEngine;

// What the pilot has found of the DRONE PICKS, for the Atlas Log's DRONES page (AtlasLogDronesView): per drone type, the highest
// level it ever reached in a run (1..5, 6 = its Mastery). A type is FOUND once a card of it was taken (a new type, a level-up, a
// Mastery or a fusion); its Mastery clip unlocks at level 6. One PlayerPrefs string (PrefsKey):
//
//   "orbit_blade:5,ricochet:6,deadeye:1"      DroneTypes.Key : best level
//
// Older saves have no log: the lifetime flags the level-up achievements already keep (a fusion made, a Mastery reached) count
// too, so a pilot who got there before this page existed finds those entries unlocked. Unknown keys in a save are kept as they
// are. Written only when a level is beaten (a pick, a rare event), never per frame. Developer mode shows everything found.
public static class DroneDiscoveryStore
{
    public const string PrefsKey = "droneLog";
    public const string UnseenKey = "droneUnseen";
    public const int MaxLevel = 99;   // a roster may add steps past today's Mastery (6)

    static readonly Dictionary<string, int> best = new Dictionary<string, int>();
    static bool loaded, unseen;

    public static void Reload() { loaded = false; Ensure(); }

    static void Ensure()
    {
        if (loaded) return;
        loaded = true;
        best.Clear();
        Parse(PlayerPrefs.GetString(PrefsKey, ""), best);
        unseen = PlayerPrefs.GetInt(UnseenKey, 0) != 0;
    }

    public static void Parse(string raw, Dictionary<string, int> into)
    {
        if (string.IsNullOrEmpty(raw)) return;
        foreach (string part in raw.Split(','))
        {
            int colon = part.IndexOf(':');
            if (colon <= 0) continue;
            int level;
            if (!int.TryParse(part.Substring(colon + 1), out level) || level < 1) continue;
            string key = part.Substring(0, colon).Trim();
            int had;
            if (key.Length > 0 && (!into.TryGetValue(key, out had) || level > had)) into[key] = Mathf.Min(level, MaxLevel);
        }
    }

    public static string Serialize(Dictionary<string, int> from)
    {
        var keys = new List<string>(from.Keys);
        keys.Sort(System.StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (string k in keys)
        {
            if (sb.Length > 0) sb.Append(',');
            sb.Append(k).Append(':').Append(from[k]);
        }
        return sb.ToString();
    }

    public static string Normalize(string raw) { return Merge(raw, ""); }

    // A save's text with its best levels kept: the larger level of each key (cloud merge, a restore).
    public static string Merge(string a, string b)
    {
        var m = new Dictionary<string, int>();
        Parse(a, m);
        Parse(b, m);
        return Serialize(m);
    }

    // The highest level the entry `key` reached (0: never taken). Keys are free text (DroneTypes.Key today), so a new roster
    // writes its own with Note(key, level).
    public static int Level(string key)
    {
        if (string.IsNullOrEmpty(key)) return 0;
        Ensure();
        int level;
        best.TryGetValue(key, out level);
        return level;
    }

    // ...and for a drone type of the current roster, counting the lifetime flags of older saves (a fusion made, a Mastery reached).
    public static int Level(DroneType t)
    {
        if (t == DroneType.None) return 0;
        int level = Level(DroneTypes.Key(t));
        if (PlayerPrefs.GetInt(LevelUpAchievements.MasteryFlagKey(t), 0) == 1) level = DroneTypes.MasteryLevel;
        if (level == 0 && PlayerPrefs.GetInt(LevelUpAchievements.FusionFlagKey(t), 0) == 1) level = 1;
        return level;
    }

    public static bool HasUnseen { get { Ensure(); return unseen; } }

    // A card was taken (DronePicks.Choose): the type it gained, levelled, mastered or fused is found, at that level.
    public static void OnCardTaken(PickCard card)
    {
        switch (card.kind)
        {
            case PickKind.NewType: case PickKind.LevelUp: case PickKind.Mastery: Note(card.type, card.to); break;
            case PickKind.Combo: case PickKind.Fusion: Note(card.type, Mathf.Max(1, card.to)); break;
        }
    }

    public static void Note(DroneType t, int level)
    {
        if (t != DroneType.None) Note(DroneTypes.Key(t), level);
    }

    public static void Note(string key, int level)
    {
        if (string.IsNullOrEmpty(key) || level < 1) return;
        Ensure();
        level = Mathf.Min(level, MaxLevel);
        int had;
        best.TryGetValue(key, out had);
        if (level <= had) return;
        // NEW only for an entry the page lists and the pilot did not already have (not the starter Gunner, not a hidden drone)
        if (had == 0 && Announces(key)) { unseen = true; PlayerPrefs.SetInt(UnseenKey, 1); }
        best[key] = level;
        PlayerPrefs.SetString(PrefsKey, Serialize(best));
        PrefsSaver.MarkDirty();
    }

    static bool Announces(string key)
    {
        foreach (var e in DroneClipCatalog.Current) if (e.SaveKey == key) return !e.startsFound;
        return false;
    }

    // Opening the DRONES page: the NEW dot goes.
    public static void MarkSeen()
    {
        Ensure();
        if (!unseen) return;
        unseen = false;
        PlayerPrefs.SetInt(UnseenKey, 0);
        PrefsSaver.MarkDirty();
    }

    // Developer reset / tests.
    public static void Clear()
    {
        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.DeleteKey(UnseenKey);
        loaded = false;
    }
}
