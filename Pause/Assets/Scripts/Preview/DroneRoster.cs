using System.Collections.Generic;

public enum DroneCategory { Weapon, Module, Evolution, Fusion, Atom }

// One clip of a drone entry: shown from `level` on (the level the pilot has reached, DroneDiscoveryStore), labelled on its tab.
public struct DroneStep
{
    public string label;   // "L1", "L3", "L5", "EVOLVED"
    public int level;      // unlocked once the entry's reached level is at least this
    public string clip;    // PreviewClips id
    public string effect;  // what the entry does at this step ("" = the entry's own effect line)
    public DroneStep(string label, int level, string clip, string effect = "") { this.label = label; this.level = level; this.clip = clip; this.effect = effect; }
}

// THE ONE DEFINITION OF A ATLAS LOG DRONE ENTRY. The Atlas Log's DRONES page, its locked / unlocked logic and its clip lookup read
// nothing but these fields, so a new roster is data only: write DroneEntry rows (DroneRoster.Build below is today's) and set
// them with DroneRoster.Use(...). Nothing else in the page names a drone.
public sealed class DroneEntry
{
    public string id;                   // unique, stable: also the save key (DroneDiscoveryStore.Level(id)) unless unlockKey is set
    public string name;                 // "ORBIT BLADE"
    public DroneCategory category;
    public string story;                // why it does what it does: shown when found ("" shows the effect line instead)
    public string effect;               // one-line effect, shown when found and no story is written
    public string howTo;                // how to unlock it, shown while it is locked
    public string[] recipe = new string[0];   // evolutions: the ids of the entries it is made from (shown even while locked)
    public DroneStep[] steps = new DroneStep[0];   // the clip per level, first to last
    public bool wave2;                  // listed only while DroneWave2.On
    public bool hidden;                 // never listed (a removed drone: its save and clips stay)
    public bool startsFound;            // the pilot has it from the first run (the starter Gunner)
    public string unlockKey;            // save key when it is not the id
    public DroneType legacyType;        // the old roster's type behind it (its lifetime achievement flags count as progress)
    public string icon;                 // Resources sprite path of its picture ("DronePicks/orbit_blade"); atoms use their glyph
    public FusionId atom = (FusionId)(-1);   // Atom entries: the atom fusion that unlocks them
    public bool IsAtom { get { return (int)atom >= 0; } }
    public string SaveKey { get { return string.IsNullOrEmpty(unlockKey) ? id : unlockKey; } }
}

public static class DroneRoster
{
    static List<DroneEntry> entries;

    public static List<DroneEntry> All { get { if (entries == null) entries = Build(); return entries; } }

    // The new roster (or a test's): replace every entry. Use(null) goes back to today's.
    public static void Use(List<DroneEntry> roster) { entries = roster; DroneClipCatalog.Invalidate(); }

    public static DroneEntry Find(string id)
    {
        foreach (var e in All) if (e.id == id) return e;
        return null;
    }

    // Removed from the game's roster: still defined (their saves and clips stay) but never listed.
    static bool Removed(DroneType t)
    {
        return false;
    }

    static string Stem(DroneType t, string prefix) { return prefix + "-" + t.ToString().ToLowerInvariant(); }

    // THE v3 ROSTER, written out as data: a drone has an L1 and an L7 (max level) clip, a module (shot or perk) one clip, an evolution
    // an E1 and an E3 clip, a fusion one clip, an atom fusion is its own category (one clip each).
    public static List<DroneEntry> Build()
    {
        var list = new List<DroneEntry>();
        foreach (var t in DroneTypes.Pool)
        {
            bool module = DroneTypes.IsModule(t);
            string stem = Stem(t, module ? "module" : "form");
            string how = module ? "A MODULE. IT GOES TO A RANDOM DRONE (1 SOCKET, MORE AT L4 AND L7) AND LEVELS UP TO L" + DroneTypes.MaxLevel + ". FIND IT ON A LEVEL-UP CARD." : "A DRONE. FIND IT ON A LEVEL-UP CARD IN A RUN.";
            list.Add(new DroneEntry
            {
                id = DroneTypes.Key(t), name = DroneTypes.Name(t), icon = DroneTypes.IconPath(t), category = module ? DroneCategory.Module : DroneCategory.Weapon,
                effect = DroneTypes.Line(t, 1), howTo = how, wave2 = false, hidden = Removed(t), legacyType = t, startsFound = t == DroneType.Gunner,
                // a drone: its L1 clip and its max-level (L7) clip; a module: one clip (the host drone's shot wearing it)
                steps = module ? new[] { new DroneStep("MODULE", 1, stem, DroneTypes.Line(t, 1)) }
                    : new[] { new DroneStep("L1", 1, stem + "-l1", DroneTypes.Line(t, 1)), new DroneStep("L" + DroneTypes.MaxLevel, DroneTypes.MaxLevel, stem + "-l" + DroneTypes.MaxLevel, DroneTypes.Line(t, DroneTypes.MaxLevel)) },
            });
        }
        foreach (var c in DroneTypes.Evolutions)
        {
            string recipe = DroneTypes.Name(c.a) + " + " + DroneTypes.Name(c.b);
            list.Add(new DroneEntry
            {
                id = DroneTypes.Key(c.type), name = DroneTypes.Name(c.type), icon = DroneTypes.IconPath(c.type), category = DroneCategory.Evolution,
                effect = DroneTypes.Line(c.type, 1), recipe = new[] { DroneTypes.Key(c.a), DroneTypes.Key(c.b) },
                howTo = "EVOLVE " + recipe + ": THE DRONE AT L7 HOLDING ITS MODULE AT L7. THE MODULE STAYS.",
                legacyType = c.type,
                steps = new[] { new DroneStep("E1", 1, Stem(c.type, "fusion")), new DroneStep("E3", DroneTypes.EvoMaxLevel, Stem(c.type, "fusion") + "-e3") },
            });
        }
        // THE FUSIONS (Legendary): one entry each, "???" until the pair has been fused once (the discovery is permanent: DroneDiscoveryStore)
        foreach (var c in DroneTypes.Fusions)
        {
            var row = DroneTypes.Row(c.type);
            list.Add(new DroneEntry
            {
                id = DroneTypes.Key(c.type), name = DroneTypes.Name(c.type), icon = DroneTypes.IconPath(c.type), category = DroneCategory.Fusion,
                effect = row.effect, story = row.story, recipe = new[] { DroneTypes.Key(c.a), DroneTypes.Key(c.b) },
                howTo = "FUSE TWO MAXED EVOLUTIONS (BOTH AT E" + DroneTypes.EvoMaxLevel + "). WHICH PAIRS FUSE IS A SECRET UNTIL YOU FIND IT.",
                legacyType = c.type,
                steps = new[] { new DroneStep("FUSED", 1, Stem(c.type, "fusion")) },
            });
        }
        foreach (var def in AtomFusionTable.All)
            list.Add(new DroneEntry
            {
                id = "atom_" + def.key, name = def.name, category = DroneCategory.Atom, atom = def.id,
                effect = def.description, howTo = def.hint, recipe = new string[0], story = "",
                steps = new[] { new DroneStep("FUSED", 1, "atomfusion-" + def.id.ToString().ToLowerInvariant()) },
            });
        return list;
    }

    // An evolution's recipe as words ("ORBIT BLADE + RICOCHET"); an id the roster does not know is shown as it is.
    public static string RecipeText(DroneEntry e)
    {
        if (e.recipe == null || e.recipe.Length == 0) return "";
        var parts = new List<string>();
        foreach (string id in e.recipe)
        {
            var part = Find(id);
            parts.Add(part != null ? part.name : id.Replace('_', ' ').ToUpperInvariant());
        }
        return string.Join(" + ", parts);
    }
}
