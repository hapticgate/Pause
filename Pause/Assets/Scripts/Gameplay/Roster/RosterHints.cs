using UnityEngine;

// OFFER HINTS on every PAUSED! card and loot reveal (docs/roster-v3.md, user 2026-12-20): what the card leads to, so the player can plan.
//   a DRONE card      "EVOLVES WITH <module>"  and  "YOU OWN IT" when that module is flying (highlighted; greyed when it is not)
//   a MODULE card     "EVOLVES <drone>"        for each drone it completes that the squad flies (highlighted at L6 or L7)
//   an EVOLUTION card "CAN FUSE WITH <evolution>"  for each owned evolution at E2 or E3 it pairs with (kept pairs only);
//                     "??? FUSION" until that fusion has been found (the ATLAS LOG shows it once it has)
// One short line each, a mini icon beside it (the chip or the drone). Pure reads: nothing here changes the build.
public struct RosterHint
{
    public string text;
    public bool own;          // highlighted (the player holds the other half)
    public DroneType icon;    // the mini icon beside the line (None: no icon)
    public bool Any { get { return !string.IsNullOrEmpty(text); } }
}

public static class RosterHints
{
    public const string OwnWord = "YOU OWN IT", FusionUnknown = "??? FUSION";

    public static RosterHint For(PickCard c)
    {
        var none = new RosterHint { text = "", icon = DroneType.None };
        if (c.kind == PickKind.Dust || c.kind == PickKind.Recruit || c.kind == PickKind.Fusion) return none;
        DroneType t = c.type;
        switch (DroneTypes.ClassOf(t))
        {
            case DroneClass.Form: return ForDrone(t);
            case DroneClass.Shot: case DroneClass.Perk: return ForModule(t);
            case DroneClass.Evolution: return ForEvolution(t);
        }
        return none;
    }

    // a drone: its evolution's module (the one it holds first; else every partner)
    public static RosterHint ForDrone(DroneType drone)
    {
        DroneType first = DroneType.None, owned = DroneType.None;
        int n = 0;
        foreach (var e in DroneTypes.Evolutions)
        {
            if (e.a != drone) continue;
            if (first == DroneType.None) first = e.b;
            if (owned == DroneType.None && HeldFor(drone, e.b)) owned = e.b;
            n++;
        }
        if (n == 0) return new RosterHint { text = "", icon = DroneType.None };
        if (owned != DroneType.None) return new RosterHint { text = "EVOLVES WITH " + DroneTypes.Name(owned) + ". " + OwnWord, own = true, icon = owned };
        string names = DroneTypes.Name(first);
        if (n > 1) foreach (var e in DroneTypes.Evolutions) if (e.a == drone && e.b != first) { names += " OR " + DroneTypes.Name(e.b); break; }
        return new RosterHint { text = "EVOLVES WITH " + names, own = false, icon = first };
    }

    // The module counts as owned for `drone` when that drone holds it (an evolution needs it on the same drone); a drone not flown yet: the squad holds it anywhere.
    static bool HeldFor(DroneType drone, DroneType module)
    {
        int slot = DroneBuild.SlotOf(drone);
        return slot >= 0 ? DroneBuild.HoldsModule(slot, module) : DroneBuild.Owns(module);
    }

    // a module: each flying drone it would evolve
    public static RosterHint ForModule(DroneType module)
    {
        string list = "";
        DroneType icon = DroneType.None;
        bool near = false;
        int n = 0;
        foreach (var e in DroneTypes.Evolutions)
        {
            if (e.b != module || !DroneBuild.Owns(e.a)) continue;
            if (n < 2) list += (n > 0 ? ", " : "") + DroneTypes.Name(e.a);
            if (icon == DroneType.None) icon = e.a;
            near |= DroneBuild.LevelOf(DroneBuild.SlotOf(e.a)) >= DroneTypes.MaxLevel - 1;
            n++;
        }
        if (n == 0) return new RosterHint { text = "", icon = DroneType.None };
        return new RosterHint { text = "EVOLVES " + list + (n > 2 ? " +" + (n - 2) : ""), own = near, icon = icon };
    }

    // an evolution: the owned evolutions (E2 or E3) it can fuse with; unknown fusions stay "???"
    public static RosterHint ForEvolution(DroneType evo)
    {
        string list = "";
        DroneType icon = DroneType.None;
        bool known = false, any = false;
        foreach (var f in DroneTypes.Fusions)
        {
            DroneType other = f.a == evo ? f.b : f.b == evo ? f.a : DroneType.None;
            if (other == DroneType.None) continue;
            int s = DroneBuild.SlotOf(other);
            if (s < 0 || DroneBuild.LevelOf(s) < DroneTypes.EvoMaxLevel - 1) continue;
            any = true;
            if (DroneDiscoveryStore.Level(DroneTypes.Key(f.type)) > 0)
            {
                known = true;
                if (list.Length == 0) { list = DroneTypes.Name(other); icon = other; }
            }
        }
        if (!any) return new RosterHint { text = "", icon = DroneType.None };
        if (known) return new RosterHint { text = "CAN FUSE WITH " + list, own = true, icon = icon };
        return new RosterHint { text = FusionUnknown, own = false, icon = DroneType.None };
    }

    // tests / the previews: the text alone
    public static string Text(PickCard c) { return For(c).text; }
}
