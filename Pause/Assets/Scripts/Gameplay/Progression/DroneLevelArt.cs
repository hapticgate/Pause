using System.Collections.Generic;
using UnityEngine;

// THE DRONE'S ART AT EACH LEVEL (user, 2026-12-20: drones and modules go L1 -> L7; "new art must be GENERATED, not drawn in code").
// One generated sprite per drone per level, Resources/DroneLevels/<v3 key>/L1 .. L7 (128 px pixel art, point filtered): L1, L4 and L7 are
// the big visual jumps (the generated L1 / L3 / L5 art), L2 / L3 / L5 / L6 the generated steps between them. A level with no file of
// its own wears the nearest level that has one (the lower one first), the Mastery wears the top level, a drone with no art at all
// gets null (the caller keeps what it drew before). Sprites are loaded once and cached: a lookup allocates nothing.
public static class DroneLevelArt
{
    public const string Root = "DroneLevels/";

    static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
    static readonly string[] levelNames = BuildNames();
    static string[] BuildNames()
    {
        var n = new string[DroneTypes.MaxLevel + 1];
        for (int i = 1; i < n.Length; i++) n[i] = "L" + i;
        return n;
    }

    // The v3 key of the drone a type is, when it has generated art (a signature drone; null otherwise).
    public static string KeyOf(DroneType t)
    {
        var table = DroneStarters.Table;
        for (int i = 0; i < table.Length; i++) if (table[i].type == t) return table[i].v3Key;
        return null;
    }

    // The sprite for `key` at `level` (1..MasteryLevel), the nearest level that has art when its own is missing; null with none.
    public static Sprite Get(string key, int level)
    {
        if (string.IsNullOrEmpty(key)) return null;
        Sprite[] set;
        if (!cache.TryGetValue(key, out set))
        {
            set = new Sprite[DroneTypes.MaxLevel + 1];
            for (int l = 1; l <= DroneTypes.MaxLevel; l++) set[l] = Resources.Load<Sprite>(Root + key + "/" + levelNames[l]);
            cache[key] = set;
        }
        int at = Mathf.Clamp(level, 1, DroneTypes.MaxLevel);
        for (int d = 0; d < DroneTypes.MaxLevel; d++)
        {
            int lo = at - d, hi = at + d;
            if (lo >= 1 && set[lo] != null) return set[lo];
            if (hi <= DroneTypes.MaxLevel && set[hi] != null) return set[hi];
        }
        return null;
    }

    public static Sprite Get(DroneType t, int level) { return Get(KeyOf(t), level); }

    // Which of the three BIG looks a level wears: 0 = L1..L3, 1 = L4..L6, 2 = L7 and the Mastery. (The levels between are the same
    // look with more glow and trim: the generated in-between steps.)
    public static int Look(int level) { return level >= DroneTypes.MaxLevel ? 2 : level >= DroneTypes.FromOld(3) ? 1 : 0; }
}
