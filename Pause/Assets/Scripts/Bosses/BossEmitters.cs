using UnityEngine;

// Where on the boss an attack comes from.
//
// Every attack names the body parts it fires from (the Archon's chin cannon,
// the Leviathan's eyes, the Bloom Queen's petal tips, the Drake's jaw ...).
// BossEmitterTable -- generated from the art by
// Art/BossAttacks/src~/measure_emitters.py -- holds each part's muzzle pixel
// in every drawing the boss can tell or fire from, because the poses squash,
// lean and shift the whole body. This turns those into positions relative to
// the boss: the body is one atlas cell of BossConfig.BossWorldSize world
// units, centred on the actor, so a muzzle follows the drift, the bob and
// the current frame exactly.
public static class BossEmitters
{
    // Index of a boss in the generated table (by art key), or -1.
    // The last answer is kept by the boss and its art key (this is asked for every muzzle, every frame of a fight).
    static BossDef lastBoss;
    static string lastKey;
    static int lastWorld = -1;

    public static int World(BossDef boss)
    {
        if (boss == null) return -1;
        string key = boss.artKey;
        if (ReferenceEquals(boss, lastBoss) && ReferenceEquals(key, lastKey)) return lastWorld;
        var w = BossEmitterTable.Worlds;
        int found = -1;
        for (int i = 0; i < w.Length; i++) if (w[i] == key) { found = i; break; }
        lastBoss = boss; lastKey = key; lastWorld = found;
        return found;
    }

    // Index of a named part, or -1.
    public static int Part(BossDef boss, string name)
    {
        int w = World(boss);
        if (w < 0) return -1;
        if (boss.artKey == "Spire") name = SpireAlias(name);
        var parts = BossEmitterTable.Parts[w];
        for (int i = 0; i < parts.Length; i++) if (parts[i] == name) return i;
        return -1;
    }

    // The Crown Warden borrows the Dune-Eater's bullet-pattern and themed tables until its own are written (add-world phase 13): the
    // part each of those names stands for on the tower's crown machine (the maw's grit -> the beacon eye, the crane boom -> the lift cage,
    // the crown lens -> the antenna crown).
    public static string SpireAlias(string name)
    {
        switch (name)
        {
            case "Maw": return "Eye";
            case "Boom": return "Cage";
            case "Lens": return "Crown";
            default: return name;
        }
    }

    public static string PartName(BossDef boss, int part)
    {
        int w = World(boss);
        if (w < 0 || part < 0 || part >= BossEmitterTable.Parts[w].Length) return null;
        return BossEmitterTable.Parts[w][part];
    }

    // The drawings the table covers; any other (death, retreat, portrait)
    // falls back to the first idle drawing -- nothing fires from those.
    public static int TableFrame(int bodyFrame)
    {
        if (bodyFrame >= 0 && bodyFrame < BossEmitterTable.Frames) return bodyFrame;
        // Void Archon's lower-atlas tell frames deliberately elaborate the
        // same mechanisms as its authored tell poses.  Reuse the measured
        // anchor for that mechanism until the visual matcher grows a
        // per-part rig for the farther-extending lance drawing.
        if (bodyFrame >= BossArt.SpaceTell0 && bodyFrame < BossArt.SpaceTell0 + 3 * BossArt.SpaceTellFrames)
        {
            int pose = (bodyFrame - BossArt.SpaceTell0) / BossArt.SpaceTellFrames;
            return pose == 0 ? 6 : pose == 1 ? 8 : 11;
        }
        return BossArt.Idle0;
    }

    // The muzzle pixel (cell px, x right, y down) of `part` in `bodyFrame`.
    public static Vector2Int Pixel(BossDef boss, int part, int bodyFrame)
    {
        int w = World(boss);
        if (w < 0 || part < 0) return new Vector2Int(BossEmitterTable.CellPixels / 2, BossEmitterTable.CellPixels / 2);
        // (The Void Archon's and Bloom Queen's hand-placed pod / petal pixels went with the v3 redraw: every boss is now one
        //  registered drawing, and the generated table covers each of its drawings.)
        var pts = BossEmitterTable.Points[w][part];
        // A boss measured on its expanded cells (35) has its own muzzle in
        // every drawing.
        int f = bodyFrame >= 0 && bodyFrame < BossEmitterTable.FrameCount(w) ? bodyFrame : TableFrame(bodyFrame);
        return new Vector2Int(pts[f * 2], pts[f * 2 + 1]);
    }

    // The muzzle of `part` on the rich animation's fire drawing of its attack number `attack` (the packer's order: BossRichAnim.Set.ids),
    // in the same cell pixels; falls back to the body drawing `frame` for a boss the table has no rich points for.
    public static Vector2Int RichPixel(BossDef boss, int part, int attack, int frame)
    {
        int w = World(boss);
        if (w < 0 || part < 0 || w >= BossEmitterTable.RichPoints.Length || attack < 0) return Pixel(boss, part, frame);
        var pts = BossEmitterTable.RichPoints[w];
        if (part >= pts.Length || attack * 2 + 1 >= pts[part].Length) return Pixel(boss, part, frame);
        return new Vector2Int(pts[part][attack * 2], pts[part][attack * 2 + 1]);
    }

    public static Vector2 LocalRich(BossDef boss, int part, int attack, int frame)
    {
        var px = RichPixel(boss, part, attack, frame);
        float k = BossConfig.BossWorldSize / BossEmitterTable.CellPixels;
        float half = BossEmitterTable.CellPixels * .5f;
        return new Vector2((px.x - half) * k, (half - px.y) * k);
    }

    // The muzzle relative to the boss's centre, in world units at the
    // body's size (BossConfig.BossWorldSize).
    public static Vector2 Local(BossDef boss, int part, int bodyFrame)
    {
        var px = Pixel(boss, part, bodyFrame);
        float k = BossConfig.BossWorldSize / BossEmitterTable.CellPixels;
        float half = BossEmitterTable.CellPixels * .5f;
        return new Vector2((px.x - half) * k, (half - px.y) * k);
    }

    // Names -> indices, once per attack (BossCatalog). Unknown names map to -1.
    public static int[] Resolve(BossDef boss, string[] names)
    {
        if (names == null) return new int[0];
        var result = new int[names.Length];
        for (int i = 0; i < names.Length; i++) result[i] = Part(boss, names[i]);
        return result;
    }
}

// The two side rails: the walls' inner edges, the line boss projectiles
// bounce off or splash against.
//
// The walls (leftPipe / rightPipe in gameS1) are world-fixed quads -- 1.43
// wide at x = -/+3.15, so their inner faces are at -/+2.435 on every screen
// (a wider phone only shows more of the wall, CameraFit never lets the view
// get narrower than +/-2.85). The live walls are measured when a fight
// starts; a scene without them (tests, the tutorial) uses the authored edge.
public static class BossRails
{
    public const float AuthoredInnerEdge = ResumeFx.RailInnerEdge;

    static float measured = -1f;

    // (Unmeasured: the authored edge, pushed out on a wide screen with the rails: LaneMetrics.WideExtra, 0 on phones.)
    public static float InnerEdge => measured > 0f ? measured : AuthoredInnerEdge + LaneMetrics.WideExtra;

    // The full-width reinforced rails' drawn inner edge as WorldPainter lays
    // them out (every world matches Frost's: 3.15 + 1.7875 * (.5 - 583 / 725)),
    // before RailInset moves it out -- by NarrowShift (the 80% rail's inner
    // edge, 2.825, on every screen) and by the screen's room.
    public const float ReinforcedInnerEdge = 2.606f;

    // The drawn rails' inner edge on this screen: the measured walls, or,
    // with none measured (editor tools, tests), where WorldPainter would put
    // them. What the ship's sideways reach stops at (ShipReach.HalfWidth).
    public static float DrawnInnerEdge => measured > 0f ? measured : ReinforcedInnerEdge + RailInset.Shift;

    // From BossEncounter at the start of each intro (and tests).
    public static void Measure()
    {
        measured = -1f;
        var left = SceneLookup.Active("leftPipe");
        var right = SceneLookup.Active("rightPipe");
        float edge = float.MaxValue;
        // A reinforced rail is narrower than its quad (the quad carries the
        // texture's transparent canvas), so the edge is the art's, not the
        // renderer's; a plain wall is its renderer.
        float inner, outer;
        if (left != null)
        {
            var r = left.GetComponent<Renderer>();
            if (r != null && r.enabled)
                edge = Mathf.Min(edge, WorldPainter.VisibleRailEdges(left, out inner, out outer) ? inner : -r.bounds.max.x);
        }
        if (right != null)
        {
            var r = right.GetComponent<Renderer>();
            if (r != null && r.enabled)
                edge = Mathf.Min(edge, WorldPainter.VisibleRailEdges(right, out inner, out outer) ? inner : r.bounds.min.x);
        }
        // a sane wall only: the ship's own clamp (2.4) is always inside it, and
        // it is never further out than the widest lane LaneMetrics lays out
        if (edge != float.MaxValue && edge > 2.3f && edge < MaxSaneEdge) measured = edge;
    }

    public static void Reset() { measured = -1f; }

    // The widest drawn inner edge any screen gets (LaneMetrics.MaxWideExtra
    // past the widest phone lane), plus slack.
    public const float MaxSaneEdge = LaneMetrics.ReferenceLaneHalf + LaneMetrics.MaxWideExtra + .5f;
}
