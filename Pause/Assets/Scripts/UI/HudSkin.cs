using UnityEngine;

// The in-run read-outs' per-world skins: the score board and the FLIGHT
// COMPLETE panel wear their world's frame, and the home / replay quick actions
// are pixel-art glyphs floating over the backdrop (no panel behind them);
// they swap when the run enters the next world.
//
// Every world's quick actions and death / tutorial panel buttons wear the one shared
// pixel-art glyph pair below; every world has a folder,
// Resources/HudSkins/<WorldTheme.displayName>/, holding:
//   hud_board        702x310 px, the score board's frame: sliced, border 50 px
//                    left/right and 60 px top/bottom, 200 ppu; the dark backing
//                    fill is 70% opaque (Tools/hud_art_pass.py); drawn 351 x 131
//                    plus the per-world BoardOuts growth, outside the layout rect
//   (HudSkins/hud_home and hud_replay, one shared pair for every world: full-colour
//   PixelLab pixel art, a lime-roofed house with a lit door and a lime orbit ring round a grey moon,
//   64 px masters in HudSkins/src~ drawn 4x nearest on the 256 px tile, point-filtered,
//   shown untinted with no halo)
//   dp_panel         600x900 px, the FLIGHT COMPLETE panel, border 100 px
// The growth along the top and bottom edges is drawn at its real size (not
// stretched), so each row's edge keeps an irregular rhythm.
public static class HudSkin
{
    // Space's frames are skinned too (HudSkins/Space); the originals are the
    // fallback. The QuickActions *_glyph files carry the shared pixel-art pair too (the glyphs' fallback).
    public const string SpaceFrame = "Hud/hud_panel";
    public const string SpaceDeathPanel = "DeathPanel/dp_panel";
    public const string SpaceHomeGlyph = PauseQuickActions.HomeIconPath + "_glyph";
    public const string SpaceReplayGlyph = PauseQuickActions.ReplayIconPath + "_glyph";

    public static int WorldCount { get { return WorldManager.LiveWorldCount; } }

    // The world the run is on (the bookkeeping world, so the skin holds still
    // through the space leg between two planets and changes on arrival).
    public static int CurrentWorld { get { return Mathf.Clamp(WorldManager.CurrentIndex, 0, WorldCount - 1); } }

    // null for Space: it keeps the original art.
    public static string Folder(int world)
    {
        if (world <= 0 || world >= WorldCount) return null;
        return "HudSkins/" + WorldManager.Worlds[world].displayName + "/";
    }

    // Frames: every world, Space included, has HudSkins/<World>/{hud_frame,dp_panel}.
    static string Dir(int world) { return "HudSkins/" + WorldManager.Worlds[Mathf.Clamp(world, 0, WorldCount - 1)].displayName + "/"; }
    // The frames' growth past the layout rect, canvas units: { left, bottom,
    // right, top }, order = world index (Space, Frost, Verdant, Ember, Tide,
    // Storm, Desert). TUNED FROM RENDERS (HudVetCapture + the gap measurement): with the worst-case text (1,234,567 / SPEED 999 / PAUSES 99)
    // the frame's inner edge is at least ~7 px (at 1080 wide) from the text on the left / top / bottom,
    // top and bottom equal, so the three rows sit centred in the frame's dark inside. The five opt3
    // frames (Frost, Verdant, Ember, Storm, Desert) share one geometry (inner edge 49 px = 24.5 units in
    // from the sprite edge on every side), so they share one row; the bottom is larger because the text
    // sits low in the layout rect. Re-render after changing frame art.
    static readonly float[][] BoardOuts =
    {
        new[]{0f, 16.5f, 10f, 10f},       // Space
        new[]{4.5f, 24f, 8f, 12.5f},    // Frost
        new[]{4.5f, 24f, 8f, 12.5f},       // Verdant
        new[]{4.5f, 24f, 8f, 12.5f},   // Ember
        new[]{2f, 17f, 7f, 8f},           // Tide
        new[]{4.5f, 24f, 8f, 12.5f},     // Storm
        new[]{4.5f, 24f, 8f, 12.5f},       // Desert
    };
    // x = left, y = bottom, z = right, w = top.
    public static Vector4 BoardOut(int world) { return OutFor(BoardOuts, world); }

    // The widest any world's frame reaches past the read-out's right edge (canvas units).
    public static float MaxBoardOutRight()
    {
        float max = 0f;
        for (int i = 0; i < BoardOuts.Length; i++) max = Mathf.Max(max, BoardOuts[i][2]);
        return max;
    }

    // Fully transparent rows at the bottom of each world's hud_board.png, in sprite px (ShotAtomsTest reads the PNGs and checks
    // this table). The five opt3 frames (Frost, Verdant, Ember, Storm, Desert) end 35 px above the sprite's edge; Space and Tide
    // paint to the last row. The frame's VISIBLE bottom is therefore BoardOut.y minus this (BoardVisibleBottomClear), not BoardOut.y.
    static readonly int[] BoardBottomClearPx = { 0, 35, 35, 35, 0, 35, 35 };
    public const float BoardSpritePpu = 200f, BoardCanvasRefPpu = 100f;   // hud_board's import ppu / the HUD canvas's reference ppu
    // Canvas units of that transparent strip (the sliced bottom border is drawn at its real size).
    public static float BoardVisibleBottomClear(int world)
    {
        return BoardBottomClearPx[Mathf.Clamp(world, 0, BoardBottomClearPx.Length - 1)] * BoardCanvasRefPpu / BoardSpritePpu;
    }

    // Each world's hud_board CLEAR inside, sprite px in from the sprite's edges: { left, bottom, right, top }. Measured from the
    // art (the largest rectangle with no bezel piece, corner bracket, connector or snow over it, the inside's own flat
    // colour only); ScoreHudStatusTest re-measures every PNG and checks this table. ScoreHud.BoardClear maps it through the
    // frame's nine-slice into canvas units; the STATUS strip keeps ScoreHud.ClearMargin inside it. Re-measure after changing
    // frame art.
    static readonly float[][] BoardClearPxs =
    {
        new[]{39f, 59f, 39f, 60f},   // Space
        new[]{60f, 77f, 60f, 67f},   // Frost
        new[]{60f, 77f, 60f, 67f},   // Verdant
        new[]{60f, 77f, 60f, 67f},   // Ember
        new[]{46f, 57f, 46f, 50f},   // Tide
        new[]{60f, 77f, 60f, 67f},   // Storm
        new[]{60f, 77f, 60f, 67f},   // Desert
    };
    // x = left, y = bottom, z = right, w = top.
    public static Vector4 BoardClearPx(int world) { return OutFor(BoardClearPxs, world); }

    static Vector4 OutFor(float[][] table, int world)
    {
        var m = table[Mathf.Clamp(world, 0, table.Length - 1)];
        return new Vector4(m[0], m[1], m[2], m[3]);
    }

    // Extra room the text needs on the left where the art's decoration (Desert's
    // sandworm head) sits inside the frame's left edge, canvas units.
    static readonly float[] TextExtraLeft = { 3f, 4f, 4f, 4f, 8f, 4f, 4f };   // tuned from renders, like the outs
    public static float BoardTextExtraLeft(int world) { return TextExtraLeft[Mathf.Clamp(world, 0, TextExtraLeft.Length - 1)]; }

    public static string FramePath(int world) { return Dir(world) + "hud_board"; }
    // The in-run quick-action glyphs are shared by every world (full-colour pixel art, drawn untinted).
    public const string SharedHomePath = "HudSkins/hud_home";
    public const string SharedReplayPath = "HudSkins/hud_replay";
    public static string HudHomePath(int world) { return SharedHomePath; }
    // The paused screen's DRONES glyph, the third of the pair's set.
    public const string SharedDronesPath = "HudSkins/hud_drones";
    public static Sprite HudDrones() { return Resources.Load<Sprite>(SharedDronesPath); }
    public static string HudReplayPath(int world) { return SharedReplayPath; }

    // The quick-action glyphs carry their own colours and dark pixel keyline (full-colour pixel art), so every world
    // draws them untinted (white) with no halo. PauseQuickActions keeps the halo path for a world that ever needs one.
    public const float DefaultHaloDistance = 1.5f;
    public static Color IconTint(int world) { return Color.white; }
    // Reach of the halo's shadow, canvas units (unused while IconHalo is clear).
    public static float IconHaloDistance(int world) { return DefaultHaloDistance; }
    public static Color IconHalo(int world) { return new Color(0f, 0f, 0f, 0f); }
    public static string DeathPanelPath(int world) { return Dir(world) + "dp_panel"; }
    // The death panel's / tutorial panel's glyphs are the same shared pixel-art pair in every world (no per-world qa_ copies);
    // Space's QuickActions *_glyph files hold the same art as the fallback.
    public static string HomeGlyphPath(int world) { return SharedHomePath; }
    public static string ReplayGlyphPath(int world) { return SharedReplayPath; }

    // A world's sprite, falling back to Space's when a file is missing.
    public static Sprite Load(string path, string spacePath)
    {
        var s = Resources.Load<Sprite>(path);
        return s != null ? s : Resources.Load<Sprite>(spacePath);
    }

    public static Sprite Frame(int world) { return Load(FramePath(world), SpaceFrame); }
    // The in-run quick actions' thin hollow glyphs, shared by every world (the death panel keeps the solid ones above).
    public static Sprite HudHome(int world) { return Load(SharedHomePath, SpaceHomeGlyph); }
    public static Sprite HudReplay(int world) { return Load(SharedReplayPath, SpaceReplayGlyph); }
    public static Sprite DeathPanel(int world) { return Load(DeathPanelPath(world), SpaceDeathPanel); }
    public static Sprite HomeGlyph(int world) { return Load(HomeGlyphPath(world), SpaceHomeGlyph); }
    public static Sprite ReplayGlyph(int world) { return Load(ReplayGlyphPath(world), SpaceReplayGlyph); }
}
