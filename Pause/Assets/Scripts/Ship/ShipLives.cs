using UnityEngine;

// How many lives (hearts) each ship flies with -- the one table, and the one
// accessor everything reads.
//
// The hull's own lives (Base) are its ROW in the dock's ship grid, counted
// top to bottom as the player sees it (the dock lays ships out cheapest
// first, three to a row: SpaceDock.BayOrder / DockLayout):
//   row 1 (Neon Comet, the free starter, + the two cheapest)   1 heart
//   row 2 .. row 5 (the dearest three: Ion, Jade, Gold)        2 .. 5
// and the colours bought add to them (SkinHearts: +1 with the ship's first
// colour, +2 with its third, +2 more on every ship once every skin of every
// ship is owned) -- Max.
//
// Every ship has a heart CAP (Cap) that Max never goes past, by its POSITION
// in the dock (1 = first berth, the cheapest; SpaceDock.BayOrder):
//   positions 1-2 (Neon Comet, Volt Viper)    3 hearts at most
//   positions 3-4 (Lightning, Ligher)         4 hearts at most
//   every other standard ship                 StandardCap (10)
//   a premium hull (Paragon, the cheat ship)  PremiumCap  (12)
// The cheap ships stay fragile however many colours they wear; nobody flies
// with a wall of hearts. Everything that shows hearts (dock badge and hearts
// line, the upgrade offer, the atlas log) reads Max / SkinHearts.GainIfBought, so
// a colour or the set never promises a heart the cap takes away.
//
// A run's numbers: collisionDetection.MAXLIFE is the flown ship's Max(),
// set when the ship spawns (collisionDetection.Start); lifeCounter counts the
// hits taken since (0 = full health). Heals (the green atom, Mending) undo a
// hit, so they can never lift a ship past its own maximum.
public static class ShipLives
{
    public const int Fewest = 1;

    // ---- caps (see the header) ----
    // The cap by dock position: entry 0 is position 1 (the first berth).
    // Positions past the table get StandardCap.
    static readonly int[] CapByPosition = { 3, 3, 4, 4 };
    // No standard ship ever flies with more than this.
    public const int StandardCap = 10;
    // No premium hull ever flies with more than this (its top tier).
    public const int PremiumCap = 12;

    // The ship's position in the dock, 1 = first berth (top-left, the
    // cheapest). Derived from the berth order, so it can't drift from what's
    // on screen. 0 for an unknown ship.
    public static int Position(int id)
    {
        int slot = ShipId.IsValid(id) ? SpaceDock.SlotOf(id) : -1;
        return slot < 0 ? 0 : slot + 1;
    }

    // The most hearts ship `id` can ever fly with, whatever it owns.
    public static int Cap(int id)
    {
        if (PremiumShips.IsPremium(id)) return PremiumCap;
        int position = Position(id);
        if (position >= 1 && position <= CapByPosition.Length) return CapByPosition[position - 1];
        return StandardCap;
    }

    // What ship `id` would fly with on `uncapped` hearts: no more than its cap.
    public static int Capped(int id, int uncapped) { return Mathf.Clamp(uncapped, 1, Cap(id)); }

    // The most hearts any hull has of its own: the bottom row of the grid.
    public static int MostBase { get { return Rows; } }
    // The most any standard ship can fly with: a bottom-row hull with every
    // colour and the complete set, never past StandardCap.
    public static int Most { get { return Mathf.Min(StandardCap, MostBase + SkinHearts.MostFromColours + SkinHearts.AllSkinsBonus); } }

    // The most hearts the heart orbit must have room for: the standard
    // ships' Most, or a premium hull's top tier when that is more.
    public static int MostHearts { get { return Mathf.Max(Most, Mathf.Min(PremiumCap, PremiumShips.MostHearts)); } }

    // ...and after a LIMIT BREAK (ShipLimitBreak.PremiumHeartCap, 20 on Paragon): the heart orbit's real capacity.
    // MostHearts stays the pre-break figure (leaderboard tags: a ranked ship's limit-broken 10 is within it).
    public static int MostLimitBroken { get { return Mathf.Max(MostHearts, Mathf.Max(ShipLimitBreak.HeartCap, ShipLimitBreak.PremiumHeartCap)); } }

    // Rows in the dock grid (the roster over the dock's column count).
    public static int Rows
    {
        get { return Mathf.CeilToInt(PremiumShips.StandardCount / (float)DockLayout.MaxColumns); }
    }

    // The ship's row in the dock grid, 1 = top. 0 for an unknown ship.
    // Derived from the berth order, so it can't drift from what's on screen.
    public static int Row(int id)
    {
        return SpaceDock.RowOf(id);
    }

    // The hull's own lives by ship id, before any colour (SkinHearts): its row.
    public static int Base(int id)
    {
        // a premium hull has its own lives (PremiumShips), not its dock row's
        if (PremiumShips.IsPremium(id)) return PremiumShips.Tier(id, 0).hearts;
        int row = Row(id);
        return row > 0 ? row : Fewest;
    }

    // What ship `id` flies with right now: its hull plus what the colours
    // owned add (SkinHearts), never past its cap. Which skin is equipped
    // doesn't matter.
    // After a LIMIT BREAK (ShipLimitBreak) the bought hearts go on top, up to the break's own cap (10, Paragon 20).
    public static int Max(int id)
    {
        return ShipLimitBreak.MaxHearts(id, Capped(id, Uncapped(id)));
    }

    // The most hearts ship `id` can fly with right now: its cap, or the limit-break cap once it is broken.
    public static int CapNow(int id) { return ShipLimitBreak.IsBroken(id) ? ShipLimitBreak.HeartCapFor(id) : Cap(id); }

    // Hull plus colours plus set, before the cap.
    public static int Uncapped(int id) { return Base(id) + SkinHearts.Bonus(id); }

    // The flown ship's maximum this run (falls back to the equipped ship's
    // before collisionDetection has set it).
    public static int RunMax
    {
        get { return collisionDetection.MAXLIFE > 0 ? collisionDetection.MAXLIFE : Max(ShipId.Equipped()); }
    }

    // Hearts left this run.
    public static int Left
    {
        get { return Mathf.Clamp(RunMax - collisionDetection.lifeCounter, 0, RunMax); }
    }

    public static bool FullHealth { get { return collisionDetection.lifeCounter <= 0; } }

    // Damage state for art (ShipDamageTable.StateFor): 0 intact (full),
    // 2 critical (one life left), 1 damaged in between (a two-heart ship goes straight intact ->
    // critical; a one-heart ship dies on its first hit).
    public static int DamageState(int hitsTaken, int max) { return ShipDamageTable.StateFor(hitsTaken, max); }

    public static int RunDamageState
    {
        get { return DamageState(collisionDetection.lifeCounter, RunMax); }
    }
}
