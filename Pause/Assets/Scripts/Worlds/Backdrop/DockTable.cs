using UnityEngine;

// The elite launch docks of a Desert-style director (DesertDirector): parallel arrays indexed by dock kind -- the atlas name (the strip is
// <name>_00..05 in the docks atlas, or the two drawings <closed> / <open> of an old site), the LandingKind it reports, how often a random
// spawn deals it, where its elite comes out (fractions of the drawing's bounds from its centre, y up), the drawn width share, and the first
// kind that has a launch strip. Desert's is DesertTuning.Table; Spire's own five (SpireDockTuning.Table) are drawn at a fixed scale of the
// tile (cellPx > 0: a story site's width is cellPx x its scale x one tile texel).
public sealed class DockTable
{
    public string[] names, closed, open;
    public LandingKind[] kinds;
    public int[] weights;
    public Vector2[] pads;
    public float[] widthK;
    public int firstLaunch;
    // > 0: the drawing's cell in tile texels (a story site draws cellPx x its `scale` texels wide); 0: the usual SiteMin..SiteMax width
    public float cellPx;
    // the smallest drawn width (world units) a site may be offered to the elites at; < 0: DesertTuning.SiteMinSize
    public float minSize = -1f;

    public bool HasLaunchStrip(int kind) { return kind >= firstLaunch && kind < names.Length; }
}
