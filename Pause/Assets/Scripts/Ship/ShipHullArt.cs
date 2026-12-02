using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// The player hulls' art: one flipbook sheet per ship, painted by Codex and assembled by
// Art/Resources/ShipArt/src~/build_restyle.py (the older flat-cel hulls by build.py).
//
// Resources/ShipArt/<Key>/<Key>.png (Key = ShipId.KeyOf(id)) is a grid of 256 px cells:
//   rows    = damage state, top to bottom (0 intact, 1 damaged, 2 critical)
//   columns = idle drawings 0..5, bank left, bank right, hit flash
// Every cell of a ship shares one sprite rect (the union of its art), so the
// pivot never jumps between frames: the bob and the bank are drawn inside it.
//
// Pixels-per-unit is chosen per ship so the rect has exactly the world size
// the old 2016 sprite had (its rect / 100). Everything that sizes itself off
// sprite.bounds -- NormalizedHullScale, the collider, the shield fit, the
// dock berth, the exhaust -- therefore keeps its numbers. The rect, ppu and identity
// hue are the ship's own data (ShipArt/<Key>/<Key>_data.json, ShipData).
public static class ShipHullArt
{
    public const int Cell = 256;
    public const int Columns = 9;
    public const int States = 3;
    public const int IdleDrawings = 6;
    public const int BankLeft = 6, BankRight = 7, Hit = 8;

    // Flipbook timing, in 24 fps ticks ("on 2s and 3s"): (drawing, hold).
    // Rests on the key pose, bobs up, blinks the running lights, sweeps a
    // glint across the canopy, dips. 35 ticks, about 1.5 s a loop.
    public const float TicksPerSecond = 24f;
    // (Two flat arrays on purpose: TestHarness.Sandbox snapshots static
    // readonly collections, and a multi-dimensional array can't be copied.)
    static readonly int[] idleDrawing = { 0, 1, 2, 1, 0, 5, 0, 3, 4, 0, 5 };
    static readonly int[] idleHold = { 6, 3, 3, 3, 3, 3, 4, 2, 2, 3, 3 };

    public static int IdleLoopTicks
    {
        get
        {
            int total = 0;
            for (int i = 0; i < idleHold.Length; i++) total += idleHold[i];
            return total;
        }
    }

    // The idle drawing to show `ticks` (24 fps) into the loop.
    public static int IdleDrawingAt(float ticks)
    {
        int loop = IdleLoopTicks;
        int t = Mathf.FloorToInt(Mathf.Repeat(ticks, loop));
        for (int i = 0; i < idleHold.Length; i++)
        {
            t -= idleHold[i];
            if (t < 0) return idleDrawing[i];
        }
        return 0;
    }

    public struct HullRect
    {
        public int x, y, w, h;          // inside a cell, Unity's bottom-up pixels
        public float pixelsPerUnit;
        public string hue, hueShadow, hueHighlight;   // the ship's identity colour (#RRGGBB)
        public HullRect(int x, int y, int w, int h, float ppu, string hue = "#FFFFFF",
                        string hueShadow = "#FFFFFF", string hueHighlight = "#FFFFFF")
        {
            this.x = x; this.y = y; this.w = w; this.h = h; pixelsPerUnit = ppu;
            this.hue = hue; this.hueShadow = hueShadow; this.hueHighlight = hueHighlight;
        }
    }

    // The default rect of an unknown ship: the whole cell.
    static readonly HullRect none = new HullRect(0, 0, Cell, Cell, 100f);

    public static bool Has(int id) { return ShipId.KeyOf(id) != null && ShipData.Has(id); }

    public static HullRect RectFor(int id) { return Has(id) ? ShipData.For(id).hullRect : none; }

    // The ship's identity hue: base, its one shadow, its one highlight. Red is
    // the starter's (Neon Comet) and every hull's friendly accent; the others
    // keep the hue their old art had. Handy for anything drawn per ship.
    public static Color[] IdentityHue(int id)
    {
        var r = RectFor(id);
        return new[] { Parse(r.hue), Parse(r.hueShadow), Parse(r.hueHighlight) };
    }

    static Color Parse(string hex)
    {
        Color c;
        return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.white;
    }

    // The ship's colours as currently shown -- its equipped skin, or the one
    // the dock is previewing (ShipSkins.Shown) -- base, shadow, highlight.
    // The exhaust and anything else tinted per ship should use this so it
    // follows the skin (ShipSkins.Changed fires when it changes);
    // IdentityHue stays the stock colour.
    public static Color[] SkinHue(int id)
    {
        var skin = ShipSkins.Current(id);
        return new[] { skin.primary, skin.shadow, skin.highlight };
    }

    public static Color[] SkinHue(int id, int skin)
    {
        var s = ShipSkins.Get(id, skin);
        return new[] { s.primary, s.shadow, s.highlight };
    }

    // ------------------------------------------------------------ sheets
    //
    // The stock sheet is an imported texture (Resources/ShipArt/<Key>/<Key>).
    // A skin sheet is PNG bytes (Resources/ShipArt/<Key>/<Key>_<Skin>.bytes),
    // decoded the first time that skin is shown and released again when
    // nothing shows it (ReleaseUnusedSkins: after a dock preview moves on, and
    // on every scene load). Gameplay holds one sheet for the flying ship; the
    // dock adds only the skin being previewed.

    static readonly Dictionary<int, Texture2D> sheets = new Dictionary<int, Texture2D>();
    static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();
    // Which hull column each cut sprite is (ShipNozzles.FrameShift asks this
    // on every hull frame swap; parsing it back out of the sprite's name
    // allocated two strings per nozzle per swap).
    static readonly Dictionary<Sprite, int> columnOf = new Dictionary<Sprite, int>();
    // Which ship / skin / damage state each cut hull sprite is (the barrel roll asks: it draws the roll of
    // whatever frame the hull is on). Value = SpriteKey.
    static readonly Dictionary<Sprite, int> frameOf = new Dictionary<Sprite, int>();

    static int SheetKey(int id, int skin) { return id * ShipSkins.PerShip + skin; }

    // The hull column `sprite` was cut from, when ShipHullArt cut it.
    public static bool TryColumnOf(Sprite sprite, out int column)
    {
        if (sprite != null && columnOf.TryGetValue(sprite, out column)) return true;
        column = 0;
        return false;
    }

    static int SpriteKey(int id, int skin, int state, int column)
    {
        return (SheetKey(id, skin) * States + state) * Columns + column;
    }

    // The stock sheet.
    public static Texture2D SheetFor(int id) { return SheetFor(id, ShipSkins.Stock); }

    public static Texture2D SheetFor(int id, int skin)
    {
        if (!Has(id)) return null;
        if (!ShipSkins.Has(id, skin)) skin = ShipSkins.Stock;
        int key = SheetKey(id, skin);
        Texture2D sheet;
        if (sheets.TryGetValue(key, out sheet) && sheet != null) return sheet;
        sheet = skin == ShipSkins.Stock ? Resources.Load<Texture2D>(ShipData.HullPath(ShipId.KeyOf(id))) : DecodeSkin(id, skin);
        if (sheet == null && skin != ShipSkins.Stock) return SheetFor(id, ShipSkins.Stock);
        sheets[key] = sheet;
        return sheet;
    }

    public static bool IsSkinLoaded(int id, int skin)
    {
        Texture2D sheet;
        return sheets.TryGetValue(SheetKey(id, skin), out sheet) && sheet != null;
    }

    // How many skin (non-stock) sheets are decoded right now.
    public static int LoadedSkinSheets
    {
        get
        {
            int n = 0;
            foreach (var pair in sheets)
                if (pair.Value != null && pair.Key % ShipSkins.PerShip != ShipSkins.Stock) n++;
            return n;
        }
    }

    // Raw PNG bytes of a skin sheet (tests, previews). Null for stock.
    public static byte[] SkinPng(int id, int skin)
    {
        if (skin == ShipSkins.Stock || !ShipSkins.Has(id, skin)) return null;
        var asset = Resources.Load<TextAsset>(ShipData.Folder(ShipId.KeyOf(id)) + ShipSkins.SheetName(id, skin));
        if (asset == null) return null;
        var bytes = asset.bytes;
        Resources.UnloadAsset(asset);
        return bytes;
    }

    static Texture2D DecodeSkin(int id, int skin)
    {
        return Decode(SkinPng(id, skin), ShipSkins.SheetName(id, skin));
    }

    static Texture2D Decode(byte[] bytes, string name)
    {
        if (bytes == null) return null;
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);   // no mip chain: a 2D sprite sheet, and odd mip sizes make Compress log errors
        if (!sheet.LoadImage(bytes, false)) { DestroyObject(sheet); return null; }
        sheet.name = name;
        sheet.filterMode = FilterMode.Bilinear;
        sheet.wrapMode = TextureWrapMode.Clamp;
        // GPU-compress like the imported stock sheets (BC3 on desktop, ETC2 on
        // phones): a quarter of the RGBA32 memory. Then drop the CPU copy.
        // Block compression needs both sides a multiple of 4; skip it otherwise.
        if ((sheet.width & 3) == 0 && (sheet.height & 3) == 0 &&
            (SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) ||
             SystemInfo.SupportsTextureFormat(TextureFormat.ETC2_RGBA8)))
            sheet.Compress(false);
        sheet.Apply(false, true);
        return sheet;
    }

    // Frees every decoded skin sheet no ship is showing (not equipped, not
    // previewed), and the sprites cut from it.
    public static void ReleaseUnusedSkins()
    {
        var drop = new List<int>();
        foreach (var pair in sheets)
        {
            int id = pair.Key / ShipSkins.PerShip, skin = pair.Key % ShipSkins.PerShip;
            if (skin != ShipSkins.Stock && (pair.Value == null || ShipSkins.Shown(id) != skin)) drop.Add(pair.Key);
        }
        // roll sheets (decoded, stock included): kept only for the skin each ship shows, and the stock one only for
        // the equipped ship (the title-screen traffic decodes others as they roll)
        var dropRolls = new List<int>();
        foreach (var pair in rollSheets)
        {
            int id = pair.Key / ShipSkins.PerShip, skin = pair.Key % ShipSkins.PerShip;
            if (pair.Value == null || ShipSkins.Shown(id) != skin || (skin == ShipSkins.Stock && id != ShipId.Equipped())) dropRolls.Add(pair.Key);
        }
        foreach (int key in dropRolls) ReleaseRoll(key / ShipSkins.PerShip, key % ShipSkins.PerShip);
        foreach (int key in drop) Release(key / ShipSkins.PerShip, key % ShipSkins.PerShip);
    }

    public static void Release(int id, int skin)
    {
        if (skin == ShipSkins.Stock) return;
        int key = SheetKey(id, skin);
        Texture2D sheet;
        sheets.TryGetValue(key, out sheet);
        sheets.Remove(key);
        int first = SpriteKey(id, skin, 0, 0);
        for (int k = first; k < first + States * Columns; k++)
        {
            Sprite sprite;
            if (!cache.TryGetValue(k, out sprite)) continue;
            cache.Remove(k);
            if (sprite != null) { columnOf.Remove(sprite); frameOf.Remove(sprite); DestroyObject(sprite); }
        }
        if (sheet != null) DestroyObject(sheet);
        ReleaseRoll(id, skin);
    }

    static void DestroyObject(Object o)
    {
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }

    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        ShipSkins.ClearPreview();
        ReleaseUnusedSkins();
    }

    // One frame of ship `id` in the skin it is shown in (ShipSkins.Shown:
    // equipped, or a dock preview): damage `state` (0-2), `column` (0-8).
    public static Sprite Get(int id, int state, int column)
    {
        return Get(id, ShipSkins.Shown(id), state, column);
    }

    // One frame of ship `id` in a given skin.
    public static Sprite Get(int id, int skin, int state, int column)
    {
        if (!Has(id)) return null;
        if (!ShipSkins.Has(id, skin)) skin = ShipSkins.Stock;
        state = Mathf.Clamp(state, 0, States - 1);
        column = Mathf.Clamp(column, 0, Columns - 1);
        int key = SpriteKey(id, skin, state, column);
        Sprite sprite;
        if (cache.TryGetValue(key, out sprite) && sprite != null) return sprite;

        var sheet = SheetFor(id, skin);
        if (sheet == null) return null;
        var r = RectFor(id);
        // rows run top to bottom in the png; Unity's rect origin is bottom-left
        int rowFromBottom = States - 1 - state;
        var rect = new Rect(column * Cell + r.x, rowFromBottom * Cell + r.y, r.w, r.h);
        sprite = Sprite.Create(sheet, rect, new Vector2(.5f, .5f), r.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = sheet.name + "_" + state + "_" + column;
        cache[key] = sprite;
        columnOf[sprite] = column;
        frameOf[sprite] = key;
        return sprite;
    }

    // Cuts every frame of ship `id` in the skin it is shown in (3 damage
    // states x 9 columns) now -- the flying ship, as it spawns -- so the idle
    // loop, a bank, a hit flash or a damage state never creates a sprite
    // mid-run.
    public static void Prewarm(int id)
    {
        if (!Has(id)) return;
        int skin = ShipSkins.Shown(id);
        for (int state = 0; state < States; state++)
            for (int column = 0; column < Columns; column++)
                Get(id, skin, state, column);
        PrewarmRoll(id, skin);
    }

    // ------------------------------------------------------------ barrel roll
    //
    // The hull turned about its long axis (AltitudeShipFx's roll, the title-screen traffic's roll), code-rendered
    // from the painted idle cell of every damage state and every skin by ShipArt/src~/roll_frames.py:
    //   Resources/ShipArt/<Key>/<Key>_roll.bytes         stock
    //   Resources/ShipArt/<Key>/<Key>_roll_<Skin>.bytes  each skin
    // indexed PNG bytes, decoded (and GPU-compressed) like the skin sheets when first needed: a quarter of an
    // imported ASTC sheet in the build.
    // RollFrames steps of 360 / RollFrames degrees. Frame 0 is the idle cell itself (column 0); the sheet holds
    // frames 1..RollFrames-1 as columns and the damage states as rows (top to bottom), each cell exactly the
    // ship's hull rect, so a roll frame has the hull sprite's size, pivot and ppu. Forward through the frames
    // is a roll to the LEFT (the top turns to face left); a roll to the right plays them backward (RollFrameAt).
    public const int RollFrames = 12;
    public const int RollColumns = RollFrames - 1;
    public const float RollStep = 360f / RollFrames;

    static readonly Dictionary<int, Texture2D> rollSheets = new Dictionary<int, Texture2D>();
    static readonly Dictionary<int, Sprite> rollCache = new Dictionary<int, Sprite>();

    // The roll frame to show `degrees` into a turn: direction +1 rolls left (frames forward), -1 rolls right
    // (frames backward, frame i -> RollFrames - i).
    public static int RollFrameAt(float degrees, int direction)
    {
        int i = Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / RollStep) % RollFrames;
        return direction < 0 ? (RollFrames - i) % RollFrames : i;
    }

    // The ship, skin and damage state of a hull sprite ShipHullArt cut (false for any other sprite).
    public static bool TryFrameOf(Sprite sprite, out int id, out int skin, out int state)
    {
        int key;
        if (sprite == null || !frameOf.TryGetValue(sprite, out key)) { id = skin = state = 0; return false; }
        key /= Columns;
        state = key % States;
        key /= States;
        skin = key % ShipSkins.PerShip;
        id = key / ShipSkins.PerShip;
        return true;
    }

    public static string RollSheetName(int id, int skin)
    {
        string key = ShipId.KeyOf(id);
        if (key == null) return null;
        return skin == ShipSkins.Stock || !ShipSkins.Has(id, skin) ? key + "_roll" : key + "_roll_" + ShipSkins.Get(id, skin).name;
    }

    // Raw PNG bytes of a roll sheet (stock or a skin; tests, previews).
    public static byte[] RollPng(int id, int skin)
    {
        if (!Has(id)) return null;
        if (!ShipSkins.Has(id, skin)) skin = ShipSkins.Stock;
        var asset = Resources.Load<TextAsset>(ShipData.Folder(ShipId.KeyOf(id)) + RollSheetName(id, skin));
        if (asset == null) return null;
        var bytes = asset.bytes;
        Resources.UnloadAsset(asset);
        return bytes;
    }

    public static Texture2D RollSheetFor(int id, int skin)
    {
        if (!Has(id)) return null;
        if (!ShipSkins.Has(id, skin)) skin = ShipSkins.Stock;
        int key = SheetKey(id, skin);
        Texture2D sheet;
        if (rollSheets.TryGetValue(key, out sheet) && sheet != null) return sheet;
        sheet = Decode(RollPng(id, skin), RollSheetName(id, skin));
        if (sheet == null) return skin != ShipSkins.Stock ? RollSheetFor(id, ShipSkins.Stock) : null;
        rollSheets[key] = sheet;
        return sheet;
    }

    public static bool HasRoll(int id) { return RollSheetFor(id, ShipSkins.Stock) != null; }

    public static bool IsRollLoaded(int id, int skin)
    {
        Texture2D sheet;
        return rollSheets.TryGetValue(SheetKey(id, skin), out sheet) && sheet != null;
    }

    // Roll frame `frame` (0..RollFrames-1) of ship `id` in skin `skin`, damage `state`. Frame 0 is the idle
    // cell; null when the ship has no roll sheet.
    public static Sprite Roll(int id, int skin, int state, int frame)
    {
        if (!Has(id)) return null;
        if (!ShipSkins.Has(id, skin)) skin = ShipSkins.Stock;
        state = Mathf.Clamp(state, 0, States - 1);
        frame = ((frame % RollFrames) + RollFrames) % RollFrames;
        if (frame == 0) return Get(id, skin, state, 0);
        int key = (SheetKey(id, skin) * States + state) * RollFrames + frame;
        Sprite sprite;
        if (rollCache.TryGetValue(key, out sprite) && sprite != null) return sprite;
        var sheet = RollSheetFor(id, skin);
        if (sheet == null) return null;
        var r = RectFor(id);
        var rect = new Rect((frame - 1) * r.w, sheet.height - (state + 1) * r.h, r.w, r.h);
        sprite = Sprite.Create(sheet, rect, new Vector2(.5f, .5f), r.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = sheet.name + "_" + state + "_r" + frame;
        rollCache[key] = sprite;
        columnOf[sprite] = 0;     // its nozzles sit where the idle cell's do, before the turn moves them
        return sprite;
    }

    // Cuts every roll frame of ship `id` in skin `skin` (3 damage states) now, so a roll never decodes a
    // sheet or creates a sprite mid-run.
    public static void PrewarmRoll(int id, int skin)
    {
        if (!Has(id)) return;
        for (int state = 0; state < States; state++)
            for (int frame = 1; frame < RollFrames; frame++)
                Roll(id, skin, state, frame);
    }

    public static void ReleaseRoll(int id, int skin)
    {
        int key = SheetKey(id, skin);
        Texture2D sheet;
        rollSheets.TryGetValue(key, out sheet);
        rollSheets.Remove(key);
        int first = key * States * RollFrames;
        for (int k = first; k < first + States * RollFrames; k++)
        {
            Sprite sprite;
            if (!rollCache.TryGetValue(k, out sprite)) continue;
            rollCache.Remove(k);
            if (sprite != null) { columnOf.Remove(sprite); DestroyObject(sprite); }
        }
        if (sheet != null) DestroyObject(sheet);   // (a key only ever holds its own decoded sheet)
    }

    // ------------------------------------------------------------ idle strip (the codex's colours)
    //
    // The six idle drawings of damage state 0 of a skin, cropped out of its sheet into a texture of their own:
    // IdleStripWidth x Cell instead of the whole sheet, so a ninth of the memory and of the GPU compress. The
    // caller owns the texture (and the sprites it cuts from it) and destroys them; nothing here caches it, so
    // ReleaseUnusedSkins and the traffic's wardrobe never touch it. One PNG decode: call it from a frame that
    // can afford one. Null for stock, a missing sheet, or a sheet of an unexpected layout.
    public const int IdleStripWidth = IdleDrawings * Cell;

    public static Texture2D DecodeIdleStrip(int id, int skin)
    {
        if (!Has(id) || skin == ShipSkins.Stock) return null;
        var png = SkinPng(id, skin);
        if (png == null) return null;
        var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Texture2D strip = null;
        if (full.LoadImage(png, false) && full.width >= IdleStripWidth && full.height >= States * Cell)
        {
            var src = full.GetPixelData<byte>(0);
            int pixels = full.width * full.height;
            int bpp = src.Length / pixels;
            if (bpp > 0 && bpp * pixels == src.Length)
            {
                strip = new Texture2D(IdleStripWidth, Cell, full.format, false);
                var dst = strip.GetPixelData<byte>(0);
                int row = IdleStripWidth * bpp;
                if (dst.Length == row * Cell)
                {
                    int y0 = (States - 1) * Cell;   // state 0 is the png's top row; Unity's rows run bottom-up (as Get)
                    for (int y = 0; y < Cell; y++)
                        Unity.Collections.NativeArray<byte>.Copy(src, (y0 + y) * full.width * bpp, dst, y * row, row);
                }
                else { DestroyObject(strip); strip = null; }
            }
        }
        DestroyObject(full);
        if (strip == null) return null;
        strip.name = ShipSkins.SheetName(id, skin) + "_idle";
        strip.filterMode = FilterMode.Bilinear;
        strip.wrapMode = TextureWrapMode.Clamp;
        if (SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) || SystemInfo.SupportsTextureFormat(TextureFormat.ETC2_RGBA8))
            strip.Compress(false);   // both sides are multiples of 4
        strip.Apply(false, true);
        return strip;
    }

    // Idle drawing `drawing` (0..IdleDrawings-1) cut from a DecodeIdleStrip texture: the same rect, pivot and
    // ppu as Get(id, skin, 0, drawing), so it lays out exactly like the hull's own frame.
    public static Sprite CutIdleStrip(Texture2D strip, int id, int drawing)
    {
        if (strip == null || !Has(id)) return null;
        drawing = Mathf.Clamp(drawing, 0, IdleDrawings - 1);
        var r = RectFor(id);
        var sprite = Sprite.Create(strip, new Rect(drawing * Cell + r.x, r.y, r.w, r.h), new Vector2(.5f, .5f),
                                   r.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = strip.name + "_" + drawing;
        return sprite;
    }

    // The stock art, whatever skin is equipped (the codex entry).
    public static Sprite StockRest(int id) { return Get(id, ShipSkins.Stock, 0, 0); }

    public static Sprite Rest(int id, int state = 0) { return Get(id, state, 0); }
    public static Sprite Idle(int id, int state, int drawing) { return Get(id, state, Mathf.Clamp(drawing, 0, IdleDrawings - 1)); }
}
