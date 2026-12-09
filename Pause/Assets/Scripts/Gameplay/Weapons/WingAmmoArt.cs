using UnityEngine;

// The banked ultimates' munitions (WingAmmo): one PixelLab drawing per ship, assembled with its derived drawings by
// Art/Weapons~/wing-ammo/tools/build_sheet.py into Resources/Weapons/WingAmmo.png.
//
// Layout: 72 px cells, Columns across, one row per ship (row 0 = ship 1 ... row 15 = ship 16), row 0 at the top.
//   (72 px: the tallest drawing is 62 px, and the glow ring needs 2 px round it)
//   0      LOADED: the munition, armed (its own glowing pixels)
//   1..3   GLINT: the loaded drawing with a hard white glint band stepping down its body (played on 2s)
//   4      EMPTY: the munition's ghost -- its ink outline over a dim navy fill (a slot with nothing in it)
//   5..7   FILLING: the loaded drawing revealed from the bottom up over the ghost, a quarter, a half, three quarters
//   8      WHITE: the silhouette in flat white (the load-in pop and the launch flash)
//   9      GLOW: a 2 px ring just outside the silhouette in white, tinted with the weapon's energy colour at runtime
// Every cell is drawn at the hull's own pixel density (WingAmmo sizes it from the hull's pixelsPerUnit), so a
// munition's pixels are the same size as its wing's.
public static class WingAmmoArt
{
    public const int Cell = 72, Columns = 10, Rows = 16;
    public const int Loaded = 0, GlintAt = 1, GlintFrames = 3, Empty = 4, FillAt = 5, FillFrames = 3, White = 8, Glow = 9;
    public const string Path = "Weapons/WingAmmo";

    static Sprite[] sprites;
    static Texture2D sheet;

    public static bool Available { get { return Sheet() != null; } }

    static Texture2D Sheet()
    {
        if (sheet == null) sheet = Resources.Load<Texture2D>(Path);
        return sheet;
    }

    public static Sprite Get(int ship, int column)
    {
        var tex = Sheet();
        if (tex == null || ship < 1 || ship > Rows || column < 0 || column >= Columns) return null;
        // Sprite.Create()d sprites can be destroyed under the cache when the editor opens a new scene: rebuilt then
        if (sprites == null || sprites.Length != Rows * Columns) sprites = new Sprite[Rows * Columns];
        int i = (ship - 1) * Columns + column;
        if (sprites[i] != null) return sprites[i];
        float w = tex.width / (float)Columns, h = tex.height / (float)Rows;
        var s = Sprite.Create(tex, new Rect(column * w, (Rows - ship) * h, w, h), new Vector2(.5f, .5f), w, 0, SpriteMeshType.FullRect);
        s.name = "WingAmmo_" + ship + "_" + column;
        s.hideFlags = HideFlags.HideAndDontSave;
        sprites[i] = s;
        return s;
    }

    // The drawing of a slot filled `level` of WingAmmo.Steps (0 = the empty ghost, Steps = loaded).
    public static Sprite ForLevel(int ship, int level)
    {
        if (level >= WingAmmo.Steps) return Get(ship, Loaded);
        if (level <= 0) return Get(ship, Empty);
        return Get(ship, FillAt + Mathf.Clamp(level - 1, 0, FillFrames - 1));
    }
}
