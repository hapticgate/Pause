using UnityEngine;

// SPIRE'S OWN ELITE LAUNCH DOCKS (the drawings: Art/Worlds/Spire/backdrop_v3~/src~/build_spire_docks.py -> Backdrop3/docks.png, <name>_00..05).
// Five docks, one per elite, standing where each band's story puts them (Backdrop3/v<n>/alive.json "sites": kind, the dock cell's centre in tile
// texels (x from the left, y from the top of the 896 x 4096 mid tile) and its scale, a share of the 192 px drawing):
//   v1 Anchor Ward       yardlift (Rivet Press), tanklid (Steam Kettle, the Foundry Row roof pad)
//   v2 Tether Ring       hubcradle (Carillon)
//   v3 Listening Deck    deckhangar (Gale Vane)
//   v4 Ballast Basin     tanklid (Steam Kettle, a ballast tank's lid), yardlift (Rivet Press, the apron)
//   v5 Conductor Gallery drumbay (Arc Rigger)
// One dock at a time (DockGrade.AnyOnGround); each is drawn in its band's light (DockGrade rows "Spire/<v>/<name>_00": the factor that brings the
// dock to ~1.1 x the ground round it, never above 1). The door strip: 0 closed, 1 a small cobalt lamp, 2-3 the dock's own panels sliding open,
// 4 fully open with soft steam in the bay, 5 closing (DesertTuning.LaunchCellAt).
public static class SpireDockTuning
{
    public static readonly string[] Names = { "hubcradle", "tanklid", "deckhangar", "drumbay", "yardlift" };
    public static readonly string[] Closed = { "hubcradle_00", "tanklid_00", "deckhangar_00", "drumbay_00", "yardlift_00" };
    public static readonly string[] Open = { "hubcradle_04", "tanklid_04", "deckhangar_04", "drumbay_04", "yardlift_04" };
    public static readonly LandingKind[] Kinds = { LandingKind.SpireHubCradle, LandingKind.SpireTankLid, LandingKind.SpireDeckHangar, LandingKind.SpireDrumBay, LandingKind.SpireYardLift };
    // the pad pixel (where the elite comes out): fractions of the cell from its centre, y up (the hatch centre in the drawings)
    public static readonly Vector2[] Pads = { new Vector2(0f, .005f), new Vector2(-.025f, .005f), new Vector2(0f, .016f), new Vector2(0f, 0f), new Vector2(0f, .005f) };
    public const float CellPx = 192f;
    // a story site is offered to the elites from this drawn width up (the tank-lid roof pad is the smallest, ~.43 u)
    public const float MinSize = .25f;
    public static readonly DockTable Table = new DockTable
    {
        names = Names, closed = Closed, open = Open, kinds = Kinds, weights = new[] { 1, 1, 1, 1, 1 }, pads = Pads,
        widthK = new[] { 1f, 1f, 1f, 1f, 1f }, firstLaunch = 0, cellPx = CellPx, minSize = MinSize,
    };

    public static bool IsDock(string piece)
    {
        if (piece == null) return false;
        foreach (var n in Names) if (piece.StartsWith(n)) return true;
        return false;
    }

    // The docks each ground set (band variant 1..5) carries, by name (alive.json holds the coordinates; SpireDockTest checks them against this).
    public static readonly string[][] ByVariant =
    {
        new string[0],
        new[] { "yardlift", "tanklid" },
        new[] { "hubcradle" },
        new[] { "deckhangar" },
        new[] { "tanklid", "yardlift" },
        new[] { "drumbay" },
    };
}
