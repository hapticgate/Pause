using System.Collections.Generic;
using UnityEngine;

// THE ATLAS LOG DRONES PAGE'S LOGIC over the roster data (DroneRoster): which entries are listed, which are unlocked, which clip a
// tab plays. Reads only DroneEntry fields, so a new roster needs no change here.
public static class DroneClipCatalog
{
    static List<DroneEntry> listed, listedWave2;

    public static void Invalidate() { listed = listedWave2 = null; }

    // The entries the game lists now: never the hidden ones, wave-2 ones only while the flag is on (DroneWave2.On).
    public static List<DroneEntry> Current { get { return Entries(DroneWave2.On); } }

    public static List<DroneEntry> Entries(bool includeWave2)
    {
        if (listed == null)
        {
            listed = new List<DroneEntry>();
            listedWave2 = new List<DroneEntry>();
            foreach (var e in DroneRoster.All)
            {
                if (e.hidden) continue;
                listedWave2.Add(e);
                if (!e.wave2) listed.Add(e);
            }
        }
        return includeWave2 ? listedWave2 : listed;
    }

    // ---- what the pilot has unlocked ----

    // The level the pilot reached with `e` (0: not found). Developer mode finds everything at every step.
    public static int LevelOf(DroneEntry e)
    {
        if (DeveloperUnlocks.Enabled) return DroneDiscoveryStore.MaxLevel;
        if (e.IsAtom) return FusionDiscoveryStore.IsDiscovered(e.atom) ? 1 : 0;
        int level = Mathf.Max(e.startsFound ? 1 : 0, DroneDiscoveryStore.Level(e.SaveKey));
        if (e.legacyType != DroneType.None) level = Mathf.Max(level, DroneDiscoveryStore.Level(e.legacyType));
        return level;
    }

    public static bool IsFound(DroneEntry e) { return LevelOf(e) > 0; }

    // Step `i` (an index into e.steps) is unlocked: its level was reached.
    public static bool StepUnlocked(DroneEntry e, int i)
    {
        return i >= 0 && i < e.steps.Length && LevelOf(e) >= e.steps[i].level;
    }

    // The clip id step `i` plays, or null while it is locked (or the entry has no such step).
    public static string ClipIfUnlocked(DroneEntry e, int i)
    {
        return StepUnlocked(e, i) ? e.steps[i].clip : null;
    }

    // The highest unlocked step (-1: none): what a card opens on.
    public static int BestStep(DroneEntry e)
    {
        for (int i = e.steps.Length - 1; i >= 0; i--) if (StepUnlocked(e, i)) return i;
        return -1;
    }

    // What the locked card says: how to find the entry; for a locked later step of a found entry, what that step needs.
    public static string LockedLine(DroneEntry e, int step)
    {
        if (IsFound(e) && step > 0 && step < e.steps.Length) return "REACH " + e.steps[step].label + " TO UNLOCK THIS STEP.";
        return e.howTo;
    }

    public static int FoundCount(bool includeWave2)
    {
        int n = 0;
        foreach (var e in Entries(includeWave2)) if (IsFound(e)) n++;
        return n;
    }

    // What a found card says under the name: the story if the roster wrote one, else the effect.
    public static string Line(DroneEntry e) { return string.IsNullOrEmpty(e.story) ? e.effect : e.story; }

    // ...at step `i`: the story, else that step's own effect (the Mastery's numbers, not L1's), else the entry's.
    public static string Line(DroneEntry e, int i)
    {
        if (!string.IsNullOrEmpty(e.story)) return e.story;
        if (i >= 0 && i < e.steps.Length && !string.IsNullOrEmpty(e.steps[i].effect)) return e.steps[i].effect;
        return e.effect;
    }
}
