using UnityEngine;

// THE WHITEOUT SENTINEL'S ICICLE BARRAGE, PAINTED (user-approved 2026-11-28, "crystal spears": "the new attack stuff is good").
//
// Resources/Attacks/Frost/frost_attack_icicle.png, 768 x 128 (PixelLab, Frost cue: icy white-cyan, no pink, clear of the shield
// pickup's cyan 178), read through AttackArt.CellAt at 128 px per unit:
//
//   Glyph       the lane telegraph: a frost-chevron sigil (replaces the 9 x 20 procedural "cap bar over a spike", EliteFxArt.Icicle)
//   Form a-c    the icicle growing down from the top of its lane just before it drops (hangs from the top edge of its rect)
//   Spear       the falling icicle (tip UP: a shot's art faces its flight, EliteShot.Face); the Shell's hit radius is unchanged
//   Break a-d   the shatter (128 cells, one frame of reference): played where the icicle ends (hit, shot down)
//
// Every look-up is null when the file is missing: IcicleBarrageAttack then keeps the procedural glyph and the generic shell.
public static class FrostIcicleArt
{
    public const int World = 1;
    public const string File = "icicle";
    public const float SpearLength = 1f;      // u: the falling spear's drawn length (the shell's hit radius stays size x .36)
    public const float GlyphWidth = .62f;     // u: the drawn width of a lane glyph (a telegraph: no hitbox)
    public const float BreakSize = 1.4f;      // u: the drawn span of a shatter frame
    public const float BreakFps = 12f;
    public const float FormSeconds = .36f;    // the icicle grows over the last .36 s before its lane drops

    // (x, yTop, w, h) in the atlas, from the packer (SP/pl/attack_art/install/pack_frost_icicle.py)
    static readonly RectInt GlyphRect = new RectInt(0, 28, 64, 71);
    static readonly RectInt[] FormRects = { new RectInt(71, 0, 18, 29), new RectInt(103, 0, 18, 59), new RectInt(135, 0, 18, 99) };
    static readonly RectInt SpearRect = new RectInt(167, 14, 18, 99);
    const int BreakX = 256, BreakCell = 128, BreakFrames = 4;

    static Sprite Cut(RectInt r) => AttackArt.CellAt(World, File, r.x, r.y, r.width, r.height);

    public static bool Has => AttackArt.Has(World, File);
    public static Sprite Glyph => Cut(GlyphRect);
    public static Sprite Spear => Cut(SpearRect);
    public static Sprite Form(int k) => Cut(FormRects[Mathf.Clamp(k, 0, FormRects.Length - 1)]);
    public static int FormCount => FormRects.Length;

    static Sprite[] breaks;
    public static Sprite[] Break
    {
        get
        {
            if (breaks != null && breaks[0] != null) return breaks;
            if (!Has) return null;
            var b = new Sprite[BreakFrames];
            for (int i = 0; i < BreakFrames; i++)
            {
                b[i] = AttackArt.CellAt(World, File, BreakX + i * BreakCell, 0, BreakCell, BreakCell);
                if (b[i] == null) return null;
            }
            return breaks = b;
        }
    }

    // The falling spear as a painted shot skin for a shell of nominal size `size` (drawn SpearLength long; the hit radius is untouched).
    public static ShotSkin SpearSkin(float size)
    {
        var s = Spear;
        if (s == null) return null;
        return new ShotSkin
        {
            world = World, kind = EliteShots.Kind.Shell, a = s, b = s, procedural = false,
            drawScale = SpearLength / Mathf.Max(.01f, size),
        };
    }

    public static void Forget() { breaks = null; }
}
