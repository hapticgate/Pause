using UnityEngine;

// Spire's backdrop (World 8, the tower planet; .claude/spire/brief.md): a CLIMB world. One ground set per altitude band --
// Backdrop3/v1 the ROOTS (foundry pits, cable anchors, sodium-lit streets far below), v2 the CLOUD CITY (tethered floating islands, hanging
// gardens, gondola lines, a cloud sea below), v3 the CROWN (thin air, the planet's curve, aurora ribbons, the tower's antennas) -- each with
// its own sky / far / mid / flow tiles and its own pieces pinned to the mid tile. ClimbPass swaps the band's set under the cloud of each
// gate (WorldBackdrop.SwapBand cross-fades it in, BackdropSet reads ClimbBands.Variant for the ground set it builds).
//
// STAND-INS (until the art lands): everything below is Desert's. SpireStandIn lists them and is where the art installs:
//   * backdrop tiles / atlases   Worlds/Desert/Backdrop3/ (v1..v3 stand in for the three bands); own set: Worlds/Spire/Backdrop3/<v1..v3>/{sky,far,mid,flow}
//   * planetfall / lift-off art  INSTALLED: Worlds/Spire/Planetfall/ (+ the planet's rotation flipbook Worlds/Dock/spire_rot_*, HudSkins/Spire)
//   * rails                      Desert's (WorldPainter.RailArtWorld); own: Resources/Worlds/Spire/rail_spire_wide_v1.png
//   * roster                     Desert's cast (EnemyRoster.StandIn); own: Resources/Enemies/spire_*.png (+ Death/)
//   * boss                       the Dune-Eater's art and attacks (BossCatalog); own: Resources/Bosses/CrownWarden*.png
//   * ground cannons             Desert's art (CannonDef.artWorld)
// (Now: five ground sets v1..v5, see ClimbBands; the elite launch docks are Spire's own five, SpireDocks.cs, and SpireDirector carries them per band.)
// The art agent writes into .claude/spire/art/; nothing is installed here until it passes its verifier.
public static class SpireStandIn
{
    // Per ground set (index = variant, 0 none): the bands are painted lit, so none is dimmed or treated as a night scene.
    public static readonly float[] VariantBrightness = { 1f, 1f, 1f, 1f, 1f, 1f };
    public static readonly bool[] Night = { false, false, false, false, false, false };
    // The world whose art Spire borrows.
    public const string ArtWorld = "Desert";
    public const string ArtKey = "desert";
    // Where the backdrop and the planetfall art are read from. Switch these two to "Worlds/Spire/..." when the art is installed (the
    // folder names are the add-world skill's).
    public const string BackdropFolder = "Worlds/Spire/Backdrop3/";   // INSTALLED: three GPT-painted 896 x 4096 story loops (v1 roots, v2 cloud city, v3 crown)
    public const string PlanetfallFolder = "Worlds/Spire/Planetfall/";   // INSTALLED (art fix pass 2)
    // The paths the art installs to (not read yet).
    public const string OwnBackdropFolder = "Worlds/Spire/Backdrop3/";
    public const string OwnPlanetfallFolder = "Worlds/Spire/Planetfall/";
    public const string OwnRail = "Worlds/Spire/rail_spire_wide_v1";
    public const string OwnEnemyPrefix = "Enemies/spire_";
    public const string OwnBoss = "Bosses/CrownWarden";

    // The world a lookup that has no Spire row yet reads: Spire's name becomes Desert's, anything else is left alone.
    public static string Art(string world) { return world == "Spire" ? ArtWorld : world; }
}

// Spire's tuning that is not the climb's (ClimbTuning): its band sets' titles (Atlas Log backdrops) and the roster mix of each band.
public static class SpireTuning
{
}

// What each band fields (the roster mix; read by enmiesOnBoard.ChooseExtraDef while a climb runs):
//   ROOTS       dense cover: more rocks and heavies (the foundry's falling girders and counterweights), the ordinary fighter tiers
//   CLOUD CITY  the fighters' band: fewer rocks, the ordinary tiers one up, the helicopters a little more often
//   THE CROWN   the cleanest, fastest lanes: few rocks, the nastier tiers, the helicopters often
public static class ClimbRoster
{
    public struct Mix { public float rockShare; public int tierShift; public float heliChance; }

    static readonly Mix[] Mixes =
    {
        new Mix { rockShare = .45f, tierShift = 0,  heliChance = .06f },
        new Mix { rockShare = .22f, tierShift = 1,  heliChance = .14f },
        new Mix { rockShare = .10f, tierShift = 1,  heliChance = .22f },
    };

    public static Mix Of(int band) { return Mixes[Mathf.Clamp(band, 0, Mixes.Length - 1)]; }

    // The mix for `world` right now: false when no climb runs there (every other world, a test without one).
    public static bool For(int world, out Mix mix)
    {
        mix = default;
        if (!ClimbBands.Active || world < 0 || world >= WorldManager.Worlds.Length || !ClimbTuning.IsClimbWorld(WorldManager.Worlds[world].displayName)) return false;
        mix = Of(ClimbBands.Band);
        return true;
    }
}

// The director of Spire's ground (a clone of the Desert's until its own pieces exist: the pinned plane, the elites' launch sites, the
// weather ceiling). It is the whole of what the band swap needs from a director: it is built per set, reads its ground set from
// set.Variant (the band) and keeps every piece on the mid tile.
public sealed class SpireDirector : DesertDirector
{
    // Spire's ground sets pin more loops than Desert's (v3: 21 lamps and fields, v5: 20 rod tips, drums and arcs), see DesertAlive.cs.
    protected override int SpotLimit { get { return DesertAliveTuning.SpireSpotPool; } }
    // Spire's own five elite docks (SpireDocks.cs), where each band's story puts them (alive.json "sites"), not Desert's four strips
    protected override DockTable Docks { get { return SpireDockTuning.Table; } }

    // The docks this band's ground carries (SpireDockTuning.ByVariant): the elite director deals the elite that launches from one of them first.
    public override bool CarriesHome(string launchFrom)
    {
        int v = set != null ? set.Variant : 0;
        if (v < 0 || v >= SpireDockTuning.ByVariant.Length || string.IsNullOrEmpty(launchFrom)) return true;
        foreach (string part in launchFrom.Split(','))
        {
            var k = LandingSite.KindOf(part.Trim());
            if (k == null) return true;
            foreach (string dock in SpireDockTuning.ByVariant[v])
            {
                int i = System.Array.IndexOf(SpireDockTuning.Names, dock);
                if (i >= 0 && SpireDockTuning.Kinds[i] == k.Value) return true;
            }
        }
        return false;
    }
}
