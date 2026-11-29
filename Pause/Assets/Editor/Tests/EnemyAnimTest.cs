using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Feature: the elites, bigs and rail mines animate with many frames (user, 2026-11-28: "i want some of the elites and larger
// enemies to have more frames like move their arms their engines have flames that move and such like the rail mines and such
// too"). The approved stills part-rigged (Art/Enemies/src~/anim/): arms, claws, jaws, wings, fans, turrets and whips move,
// every engine's flame burns live (the painted flames erased), mines turn their cores, chase their lugs' lights and charge up.
//
//  - layouts: each big's sheet is 29 cells of 320 px (idle 12, tell 8, fire 4, recoil 4, hit), each mine's 20 of 384 px (idle
//    12, arm 8), each picked elite's grid 28 cells of its strip's size (idle 16, tell 6, fire 3, recoil 3) appended after the
//    strip's cells, its lights grid the same cells; no texture past 4096 px; every cell drawn and clear of its edges
//  - registration: a big's idle cell sits where its strip's body does (the same pixel scale), an elite's where its hover cell
//    does, a mine's clamp never moves (the cell centre is RailMineArt's pivot)
//  - the nozzle mounts cover every anim cell and sit on the drawn engines
//  - no pink outside Space beyond what the approved still carries
//  - memory: every world's anim sheets fit MaxWorldBytes at their Android import format
//  - in play: a big idles through its loop, winds up over its windup, fires and recoils (the recoil finishes after the brain
//    lets go) and flashes its hit cell; a mine idles and loops its arm frames while arming, its hit is the atlas's burst; an
//    elite flies its 16-cell hover loop with its engines' glows and lights on that cell, plays the drawn tell, fire, recoil
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod EnemyAnimTest.Run
public static class EnemyAnimTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ENANIM] PASS  " : "[ENANIM] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const string Res = "Assets/Art/Resources/";
    const float Dt = 1f / 30f;
    // The 14 picked elites (two a world) and the cells each anim grid holds.
    public static readonly string[] Elites =
    {
        "space_elite_orbit_reaver", "space_elite_singularity_hauler", "frost_elite_rimebreaker", "frost_elite_whiteout_sentinel",
        "verdant_elite_thornlash", "verdant_elite_leafblade", "ember_elite_kilnback", "ember_elite_brass_vulture",
        "tide_elite_thunderfin", "tide_elite_trawler", "storm_elite_skyhook_harrier", "storm_elite_rod_dancer",
        "desert_elite_scorpion_walker", "desert_elite_dune_stalker",
    };
    // The anim grid's cells an elite's frames carry after its strip and companions (0: none).
    public static int AnimCellsOf(EliteDef d) => d != null && d.cells != null && d.cells.HasAnim ? EliteCells : 0;

    const int EliteCells = 28, EliteColumns = 7, EliteFlight = 16, EliteTell = 6, EliteAction = 3, EliteRecoil = 3;
    // every world's anim sheets at their Android format (measured: ~10.2 MB with two elites' hull + lights grids)
    public const long MaxWorldBytes = 12L * 1024 * 1024;
    // pink a frame may add over the approved still's own (the hostile cue is the world's colour; pink only in Space)
    const float PinkSlack = .005f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Roster();
            foreach (var k in EnemyAnim.Keys) Sheet(EnemyRoster.Find(k));
            foreach (var k in Elites) EliteGrid(EliteCatalog.Find(k), k);
            Memory();
            foreach (var k in EnemyAnim.Keys) Plays(EnemyRoster.Find(k));
            foreach (var k in Elites) ElitePlays(k);
        }
        finally
        {
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
        }
        Debug.Log("[ENANIM] failures: " + fails);
        return fails;
    }

    // ---- pixels -----------------------------------------------------------------------------------------------------

    static Color32[] Read(string path, out int w, out int h)
    {
        w = h = 0;
        if (!File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        w = t.width; h = t.height;
        var px = t.GetPixels32();
        Object.DestroyImmediate(t);
        return px;
    }

    // A cell's alpha mask (top-left origin cell index, rows of the image top-down), x right / y down.
    static bool[] Mask(Color32[] px, int w, int h, int cx, int cy, int cell)
    {
        var m = new bool[cell * cell];
        for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                int iy = h - 1 - (cy * cell + y);
                m[y * cell + x] = px[iy * w + cx * cell + x].a > 24;
            }
        return m;
    }

    static int Margin(bool[] m, int cell, out int count)
    {
        int x0 = cell, y0 = cell, x1 = -1, y1 = -1;
        count = 0;
        for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
                if (m[y * cell + x]) { count++; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
        return x1 < 0 ? -1 : Mathf.Min(Mathf.Min(x0, y0), Mathf.Min(cell - 1 - x1, cell - 1 - y1));
    }

    // Intersection over union of two equal masks, `b` read at an offset (bx, by) into its own cell.
    static float IoU(bool[] a, int an, bool[] b, int bn, int bx, int by)
    {
        int i = 0, u = 0;
        for (int y = 0; y < an; y++)
            for (int x = 0; x < an; x++)
            {
                bool p = a[y * an + x];
                int X = x + bx, Y = y + by;
                bool q = X >= 0 && Y >= 0 && X < bn && Y < bn && b[Y * bn + X];
                if (p && q) i++;
                if (p || q) u++;
            }
        return u == 0 ? 0f : i / (float)u;
    }

    static bool PinkPixel(Color32 c)
    {
        if (c.a <= 24) return false;
        Color.RGBToHSV(c, out float h, out float s, out float v);
        float d = h * 360f;
        return v > .25f && s * v >= .035f && d >= 280f && d < 352f;
    }

    static float PinkShare(Color32[] px)
    {
        int o = 0, p = 0;
        foreach (var c in px) { if (c.a <= 24) continue; o++; if (PinkPixel(c)) p++; }
        return o == 0 ? 0f : p / (float)o;
    }

    static int WorldOf(string world) => System.Array.IndexOf(EnemyRoster.WorldKeys, world);

    // ---- import --------------------------------------------------------------------------------------------------

    static long AndroidBytes(string path, out string format)
    {
        format = "missing";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return long.MaxValue;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        var s = imp.GetPlatformTextureSettings("Android");
        var f = s.overridden ? s.format : TextureImporterFormat.RGBA32;
        format = f.ToString();
        int bw = f == TextureImporterFormat.ASTC_4x4 ? 4 : f == TextureImporterFormat.ASTC_5x5 ? 5 : f == TextureImporterFormat.ASTC_6x6 ? 6 :
                 f == TextureImporterFormat.ASTC_8x8 ? 8 : 0;
        if (bw == 0) return (long)w * h * 4;
        return (long)((w + bw - 1) / bw) * ((h + bw - 1) / bw) * 16;
    }

    static void Imported(string path, bool point)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Check(path + " is imported", false); return; }
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        var a = imp.GetPlatformTextureSettings("Android");
        Check(path + ": imported whole (max size " + imp.maxTextureSize + " >= " + Mathf.Max(w, h) + ", Android " + a.maxTextureSize +
              "), no mips, " + (point ? "point" : "bilinear") + " like its strip, ASTC on Android (" + a.format + ")",
              imp.maxTextureSize >= Mathf.Max(w, h) && (!a.overridden || a.maxTextureSize >= Mathf.Max(w, h)) && !imp.mipmapEnabled &&
              imp.filterMode == (point ? FilterMode.Point : FilterMode.Bilinear) && a.overridden && a.format.ToString().StartsWith("ASTC") &&
              w <= 4096 && h <= 4096);
    }

    // ---- the sheets ------------------------------------------------------------------------------------------------

    static void Roster()
    {
        int bigs = 0, mines = 0;
        foreach (var k in EnemyAnim.Keys)
        {
            var d = EnemyRoster.Find(k);
            Check(k + " is a roster enemy (a big or a mine)", d != null && (d.role == EnemyRole.Big || d.role == EnemyRole.Mine));
            if (d == null) continue;
            if (d.role == EnemyRole.Big) bigs++; else mines++;
        }
        Check("all 7 bigs and all 7 mines have a sheet (" + bigs + ", " + mines + ")", bigs == 7 && mines == 7);
        Check("the layouts: a big 29 cells (12 + 8 + 4 + 4 + 1), a mine 20 (12 + 8)", EnemyAnim.BigFrames == 29 && EnemyAnim.MineFrames == 20 &&
              EnemyAnim.Hit0 == 28 && EnemyAnim.Arm0 == 12);
    }

    static void Sheet(EnemyDef d)
    {
        if (d == null) return;
        bool mine = EnemyAnim.IsMine(d);
        string path = Res + EnemyAnim.PathFor(d) + ".png";
        int cell = mine ? EnemyAnim.MineCell : EnemyAnim.BigCell, cols = mine ? EnemyAnim.MineColumns : EnemyAnim.BigColumns, n = EnemyAnim.FrameCount(d);
        var px = Read(path, out int w, out int h);
        int rows = (n + cols - 1) / cols;
        Check(d.key + ": its sheet is " + cols + " x " + rows + " cells of " + cell + " px (" + w + " x " + h + ")", px != null && w == cols * cell && h == rows * cell);
        if (px == null) return;
        Imported(path, mine);
        var frames = EnemyAnim.Frames(d);
        Check(d.key + ": slices into " + n + " sprites", frames != null && frames.Length == n && frames[0] != null);
        if (frames != null && frames.Length > 0)
        {
            float want = mine ? cell / RailMineArt.PixelsPerUnit : d.FrameWorldSize * cell / (float)EnemyAnim.BigBody;
            Check(d.key + ": a cell is " + want.ToString("0.000") + " u (the body at its strip's scale)", Mathf.Abs(frames[0].bounds.size.x - want) < .002f);
        }
        int worst = cell, empty = 0;
        var masks = new bool[n][];
        for (int i = 0; i < n; i++)
        {
            masks[i] = Mask(px, w, h, i % cols, i / cols, cell);
            int m = Margin(masks[i], cell, out int count);
            if (m < 0 || count < 2000) empty++;
            else worst = Mathf.Min(worst, m);
        }
        Check(d.key + ": every cell is drawn and clear of its edges (worst margin " + worst + " px)", empty == 0 && worst >= 2);
        // idle moves (frames differ), and the attack cells differ from the idle ones
        int moved = 0;
        for (int i = 1; i < EnemyAnim.IdleFrames; i++) if (Differs(px, w, h, cols, cell, 0, i)) moved++;
        Check(d.key + ": the idle loop moves (" + moved + " of 11 cells differ from the first)", moved >= 8);
        int world = d.world;
        if (mine)
        {
            // the clamp never moves: its outer face (the leftmost drawn column round the centre line) is the dormant atlas frame's
            var r = RailMineArt.PixelRect(world, RailMineArt.Dormant);
            var p = RailMineArt.PixelPivot(world, RailMineArt.Dormant);
            var apx = Read(Res + RailMineArt.AtlasPathFor(world) + ".png", out int aw, out int ah);
            int face = -1;
            if (apx != null)
                for (int x = r.x; x < r.x + r.width && face < 0; x++)
                    for (int y = (int)p.y - 30; y <= (int)p.y + 30; y++)
                        if (apx[(ah - 1 - y) * aw + x].a > 128) { face = x; break; }
            float want = cell * .5f - (p.x - face);
            bool still = true;
            string seen = "";
            for (int i = 0; i < n; i++)
            {
                int f = -1;
                for (int x = 0; x < cell && f < 0; x++)
                    for (int y = cell / 2 - 30; y <= cell / 2 + 30; y++)
                        if (Alpha(px, w, h, i % cols, i / cols, cell, x, y) > 128) { f = x; break; }
                if (Mathf.Abs(f - want) > 1.01f) { still = false; if (seen.Length < 60) seen += i + ":" + f + " "; }
            }
            Check(d.key + ": the clamp never moves, where the atlas carries it (face at " + want + " px) " + seen, face >= 0 && still);
            Check(d.key + ": the arm frames differ from one another (the charge-up moves)", Differs(px, w, h, cols, cell, EnemyAnim.Arm0, EnemyAnim.Arm0 + 4));
        }
        else
        {
            // registered on the strip's body: the anim's idle cell 0 over the strip's cell 0 (the 256 px body centred in 320)
            var spx = Read(Res + d.StripPath + ".png", out int sw, out int sh);
            if (spx != null)
            {
                var sm = Mask(spx, sw, sh, 0, 0, sh);
                float iou = IoU(sm, sh, masks[0], cell, (cell - sh) / 2, (cell - sh) / 2);
                Check(d.key + ": idle cell 0 sits on the strip's body (overlap " + iou.ToString("0.00") + ")", iou >= .75f);
            }
            Check(d.key + ": the tell winds up (its last cell differs from its first) and the hit cell is a flash",
                  Differs(px, w, h, cols, cell, EnemyAnim.Tell0, EnemyAnim.Tell0 + EnemyAnim.TellFrames - 1) && Bright(px, w, h, cols, cell, EnemyAnim.Hit0) > Bright(px, w, h, cols, cell, 0) + .2f);
        }
        if (world > 0)
        {
            float share = PinkShare(px);
            float own = mine ? 0f : PinkShareOf(Res + d.StripPath + ".png");
            float cap = mine ? NoPinkOutsideSpaceTest.MaxPaintedPinkShare : own + PinkSlack;
            Check(d.key + ": no pink added outside Space (" + (share * 100f).ToString("0.00") + "% <= " + (cap * 100f).ToString("0.00") + "%)", share <= cap);
        }
    }

    static float PinkShareOf(string path)
    {
        var px = Read(path, out int w, out int h);
        return px == null ? 0f : PinkShare(px);
    }

    static int Alpha(Color32[] px, int w, int h, int cx, int cy, int cell, int x, int y) => px[(h - 1 - (cy * cell + y)) * w + cx * cell + x].a;

    static bool Differs(Color32[] px, int w, int h, int cols, int cell, int a, int b)
    {
        int diff = 0;
        for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                var p = px[(h - 1 - (a / cols * cell + y)) * w + a % cols * cell + x];
                var q = px[(h - 1 - (b / cols * cell + y)) * w + b % cols * cell + x];
                if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) + Mathf.Abs(p.a - q.a) > 24) diff++;
            }
        return diff >= 40;
    }

    static float Bright(Color32[] px, int w, int h, int cols, int cell, int i)
    {
        double s = 0; int n = 0;
        for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                var p = px[(h - 1 - (i / cols * cell + y)) * w + i % cols * cell + x];
                if (p.a <= 24) continue;
                s += (p.r + p.g + p.b) / 765.0; n++;
            }
        return n == 0 ? 0f : (float)(s / n);
    }

    // ---- the elites' grids -------------------------------------------------------------------------------------------

    static string EliteDir(EliteDef d) => Res + "Elites/" + EliteArt.WorldFolder(d) + "/";

    static int StripCells(EliteDef d)
    {
        int n = 0;
        foreach (var s in new[] { "", "_damaged", "_banks" })
        {
            var p = EliteDir(d) + d.key + s + ".png";
            if (!File.Exists(p)) continue;
            Read(p, out int w, out int h);
            n += w / Mathf.Max(1, h);
        }
        return n;
    }

    static bool Consecutive(int[] loop, int from, int len)
    {
        if (loop == null || loop.Length != len) return false;
        for (int i = 0; i < len; i++) if (loop[i] != from + i) return false;
        return true;
    }

    static void EliteGrid(EliteDef d, string key)
    {
        if (d == null) { Check(key + " is defined", false); return; }
        var c = d.cells;
        int n0 = StripCells(d), cell = d.cellPixels;
        Check(key + ": its anim cells follow the strip's " + n0 + " (hover 16, tell 6, fire 3, recoil 3)",
              Consecutive(c.animFlight, n0, EliteFlight) && Consecutive(c.animTell, n0 + EliteFlight, EliteTell) && Consecutive(c.animAction, n0 + EliteFlight + EliteTell, EliteAction) &&
              Consecutive(c.animRecoil, n0 + EliteFlight + EliteTell + EliteAction, EliteRecoil) && c.Count == n0 + EliteCells && c.tell < 0 && c.action < 0 && c.hit < 0);
        string path = EliteArt.AnimPath(d), file = Res + path + ".png";
        var px = Read(file, out int w, out int h);
        Check(key + ": its grid is 7 x 4 cells of " + cell + " px (" + w + " x " + h + ")", px != null && w == EliteColumns * cell && h == 4 * cell);
        if (px == null) return;
        Imported(file, false);
        var frames = EliteArt.Frames(d);
        // (the world size within 1%: a strip wider than 4096 px, Space's, imports downscaled and its cells round a little)
        Check(key + ": the strip, its companions and the grid slice into " + c.Count + " cells of the strip's size (" + (frames != null ? frames.Length + " cells, the last " +
              frames[frames.Length - 1].rect.width + " px / " + frames[frames.Length - 1].bounds.size.x.ToString("0.000") + " u vs " + frames[0].bounds.size.x.ToString("0.000") + " u" : "none") + ")",
              frames != null && frames.Length == c.Count && Mathf.Approximately(frames[frames.Length - 1].rect.width, cell) &&
              Mathf.Abs(frames[frames.Length - 1].bounds.size.x - frames[0].bounds.size.x) <= frames[0].bounds.size.x * .01f);
        string lfile = Res + EliteArt.AnimLightsPath(d) + ".png";
        bool hasLights = File.Exists(EliteDir(d) + key + "_lights.png");
        var lights = EliteArt.ExtraFrames(d, EliteArt.Extra.Lights);
        Check(key + ": " + (hasLights ? "its lights grid covers the same cells (" + (lights != null ? lights.Length : 0) + ")" : "no lights strip, no lights grid"),
              hasLights ? File.Exists(lfile) && lights != null && frames != null && lights.Length == frames.Length : !File.Exists(lfile));
        if (hasLights && File.Exists(lfile)) Imported(lfile, false);
        int worst = cell, empty = 0;
        for (int i = 0; i < EliteCells; i++)
        {
            int m = Margin(Mask(px, w, h, i % EliteColumns, i / EliteColumns, cell), cell, out int count);
            if (m < 0 || count < 2000) empty++; else worst = Mathf.Min(worst, m);
        }
        Check(key + ": every anim cell is drawn and clear of its edges (worst margin " + worst + " px)", empty == 0 && worst >= 2);
        int moved = 0;
        for (int i = 1; i < EliteFlight; i++) if (Differs(px, w, h, EliteColumns, cell, 0, i)) moved++;
        Check(key + ": the hover loop moves (" + moved + " of 15 cells differ from the first)", moved >= 10);
        // registered on the hover cell
        var spx = Read(EliteDir(d) + key + ".png", out int sw, out int sh);
        if (spx != null)
        {
            float iou = IoU(Mask(spx, sw, sh, c.Flight0, 0, sh), sh, Mask(px, w, h, 0, 0, cell), cell, 0, 0);
            Check(key + ": the hover loop's first cell sits on the strip's hover cell (overlap " + iou.ToString("0.00") + ")", iou >= .75f);
            if (WorldOf(d.world) > 0)
            {
                float own = PinkShare(spx), share = PinkShare(px);
                Check(key + ": no pink added outside Space (" + (share * 100f).ToString("0.00") + "% vs its strip's " + (own * 100f).ToString("0.00") + "%)", share <= own + PinkSlack);
            }
        }
        // the engine mounts: one for every cell, each on the drawn engine of every anim cell
        bool sized = true, on = true;
        string bad = "";
        foreach (var nz in d.nozzles)
        {
            sized &= nz.offsets != null && nz.offsets.Length == 2 * c.Count;
            for (int i = 0; i < EliteCells; i++)
            {
                var p = nz.OnCell(n0 + i);
                int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
                bool hit = false;
                for (int dy = -6; dy <= 6 && !hit; dy++)
                    for (int dx = -6; dx <= 6 && !hit; dx++)
                    {
                        int X = x + dx, Y = y + dy;
                        if (X >= 0 && Y >= 0 && X < cell && Y < cell && Alpha(px, w, h, i % EliteColumns, i / EliteColumns, cell, X, Y) > 128) hit = true;
                    }
                if (!hit) { on = false; if (bad.Length < 100) bad += nz.name + "@" + i + " "; }
            }
        }
        Check(key + ": every nozzle has a mount on every cell, the anim's included", sized && d.nozzles.Length > 0);
        Check(key + ": on every anim cell the mount sits on the drawn engine / flame " + bad, on);
    }

    // ---- memory ------------------------------------------------------------------------------------------------------

    static void Memory()
    {
        for (int w = 0; w < EnemyRoster.WorldKeys.Length && w < 7; w++)
        {
            long bytes = 0;
            var parts = new List<string>();
            foreach (var k in EnemyAnim.Keys)
            {
                var d = EnemyRoster.Find(k);
                if (d == null || d.world != w) continue;
                bytes += AndroidBytes(Res + EnemyAnim.PathFor(d) + ".png", out string f);
                parts.Add(k + " " + f);
            }
            foreach (var k in Elites)
            {
                var d = EliteCatalog.Find(k);
                if (d == null || WorldOf(d.world) != w) continue;
                foreach (var p in new[] { EliteArt.AnimPath(d), EliteArt.AnimLightsPath(d) })
                    if (File.Exists(Res + p + ".png")) bytes += AndroidBytes(Res + p + ".png", out string f);
                parts.Add(k);
            }
            Check(EnemyRoster.WorldKeys[w] + ": the anim sheets fit " + (MaxWorldBytes >> 20) + " MB on Android (" + (bytes / 1048576f).ToString("0.0") + " MB: " +
                  string.Join(", ", parts) + ")", bytes <= MaxWorldBytes && parts.Count >= 3);
        }
    }

    // ---- playback -----------------------------------------------------------------------------------------------------

    static void Plays(EnemyDef d)
    {
        if (d == null) return;
        var go = new GameObject("~" + d.key);
        var sr = go.AddComponent<SpriteRenderer>();
        var fb = go.AddComponent<EnemyFlipbook>();
        fb.Init(d);
        var frames = EnemyAnim.Frames(d);
        bool mine = EnemyAnim.IsMine(d);
        float tick = EnemyFlipbook.TickSeconds;
        try
        {
            var idle = new HashSet<int>();
            bool shows = fb.Animated && frames != null;
            for (int i = 0; i < 48; i++)
            {
                fb.Advance(tick);
                idle.Add(fb.AnimFrame);
                shows &= fb.AnimFrame >= 0 && sr.sprite == frames[fb.AnimFrame];
            }
            Check(d.key + ": idles through its 12-cell loop on the sheet's drawings (" + idle.Count + " cells), its strip cell stays 0-3",
                  shows && idle.Count == EnemyAnim.IdleFrames && fb.CurrentFrame >= 0 && fb.CurrentFrame <= 3);
            fb.Drive(EnemyFlipbook.DrivePhase.Windup);
            var wind = new List<int>();
            for (int i = 0; i < 40; i++) { fb.Advance(tick); wind.Add(fb.AnimFrame); }
            if (mine)
            {
                bool arm = true;
                foreach (int f in wind) arm &= f >= EnemyAnim.Arm0 && f < EnemyAnim.MineFrames;
                Check(d.key + ": arming loops its 8 arm cells (" + new HashSet<int>(wind).Count + "), the strip still on its tell cells",
                      arm && new HashSet<int>(wind).Count == EnemyAnim.ArmFrames && (fb.CurrentFrame == EnemyRoster.TellFrame || fb.CurrentFrame == EnemyRoster.TellFrame + 1));
                fb.Drive(EnemyFlipbook.DrivePhase.None);
                fb.Flash();
                Check(d.key + ": its hit shows the atlas's burst (the strip's hit cell)", fb.AnimFrame < 0 && sr.sprite == EnemyArt.Frames(d)[EnemyRoster.HitFrame]);
            }
            else
            {
                bool tell = true, rising = true;
                for (int i = 0; i < wind.Count; i++)
                {
                    tell &= wind[i] >= EnemyAnim.Tell0 && wind[i] < EnemyAnim.Fire0;
                    if (i > 0 && i < 20) rising &= wind[i] >= wind[i - 1];
                }
                Check(d.key + ": the windup winds up through the 8 tell cells, then trembles on the last two (" + wind[0] + ".." + wind[wind.Count - 1] + ")",
                      tell && rising && wind[0] == EnemyAnim.Tell0 && wind[wind.Count - 1] >= EnemyAnim.Fire0 - 2 && fb.CurrentFrame == EnemyRoster.TellFrame);
                fb.Drive(EnemyFlipbook.DrivePhase.Release);
                var fire = new List<int> { fb.AnimFrame };
                fb.Advance(tick); fire.Add(fb.AnimFrame);
                fb.Drive(EnemyFlipbook.DrivePhase.None);      // the brain lets go at once: the recoil still plays out
                for (int i = 0; i < 24; i++) { fb.Advance(tick); fire.Add(fb.AnimFrame); }
                bool fired = fire[0] == EnemyAnim.Fire0, recoiled = fire.Contains(EnemyAnim.Recoil0 + EnemyAnim.RecoilFrames - 1);
                int last = fire[fire.Count - 1];
                Check(d.key + ": the release fires from its first fire cell, recoils through to the last recoil cell, then idles (" + string.Join(",", fire) + ")",
                      fired && recoiled && last < EnemyAnim.IdleFrames && fb.CurrentFrame <= 3);
                fb.Flash();
                Check(d.key + ": a hit shows its flash cell", fb.AnimFrame == EnemyAnim.Hit0 && sr.sprite == frames[EnemyAnim.Hit0]);
            }
        }
        finally { Object.DestroyImmediate(go); }
    }

    static Transform pilot;

    static void Fresh()
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .05f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3f, 0f);
        EliteSystem.PlayerOverride = pilot;
        LandingSites.Override = null;
        Random.InitState(1234);
    }

    static void Step(float seconds, System.Action each)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Dt)
        {
            each();
            EliteSystem.Step(Dt);
        }
    }

    static void ElitePlays(string key)
    {
        var def = EliteCatalog.Find(key);
        if (def == null) return;
        Fresh();
        var e = EliteShip.CreateInPlay(def, new Vector2(0f, 1f));
        e.AttackCooldown = 99f;
        var c = e.Def.cells;
        for (int g = 0; g < 100 && e.State == EliteState.Join; g++) EliteSystem.Step(Dt);
        var hover = new HashSet<int>();
        bool glows = true, lights = true, settled = false;
        string badGlow = "";
        Step(1.6f, () =>
        {
            e.SetSeen(e.Position + Vector2.down * 2f);
            e.Velocity = Vector2.zero;
            // (sampled before the step: the first step in Follow still wears the lift-off's drawing)
            bool follow = e.State == EliteState.Follow, was = settled;
            settled = follow;
            if (!follow || !was) return;
            hover.Add(e.CurrentFrame);
            for (int i = 0; i < e.NozzleCount; i++)
                if ((e.GlowLocal(i) - e.Def.NozzleLocal(i, e.CurrentFrame)).sqrMagnitude >= 1e-8f || e.MountedCell != e.CurrentFrame)
                {
                    if (glows) badGlow = "cell " + e.CurrentFrame + ", mounted " + e.MountedCell + ", glow " + i + " " + e.GlowLocal(i) + " vs " + e.Def.NozzleLocal(i, e.CurrentFrame);
                    glows = false;
                }
            if (e.HasLights && e.LightCell >= 0) lights &= e.LightCell == e.CurrentFrame;
        });
        bool inLoop = hover.Count > 0;
        foreach (int f in hover) inLoop &= System.Array.IndexOf(c.animFlight, f) >= 0;
        Check(key + ": flies its 16-cell hover loop (" + hover.Count + " cells seen: " + string.Join(",", hover) + ")", inLoop && hover.Count >= 12);
        Check(key + ": the engine glows sit on the shown cell's engines " + badGlow, glows);
        Check(key + ": the lights wear the shown cell", lights);

        // an attack: the drawn tell, the drawn fire, then the recoil
        var told = new HashSet<int>(); var acted = new HashSet<int>(); var after = new List<int>();
        bool attacked = false, done = false;
        e.ForceAttack();
        for (int i = 0; i < 30 * 8 && !done; i++)
        {
            pilot.position = new Vector3(Mathf.Sin(i * .02f) * .6f, -2.8f, 0f);
            EliteSystem.Step(Dt);
            if (e == null || e.State == EliteState.Dead) break;
            if (e.Telling) { told.Add(e.CurrentFrame); attacked = true; }
            else if (e.Acting) acted.Add(e.CurrentFrame);
            else if (attacked) { after.Add(e.CurrentFrame); if (after.Count >= 12) done = true; }
        }
        bool tellOk = told.Count >= 3, actOk = true, recoilOk = false;
        foreach (int f in told) tellOk &= System.Array.IndexOf(c.animTell, f) >= 0;
        foreach (int f in acted) actOk &= System.Array.IndexOf(c.animAction, f) >= 0;
        foreach (int f in after) recoilOk |= System.Array.IndexOf(c.animRecoil, f) >= 0;
        Check(key + ": its attack plays the drawn tell (" + string.Join(",", told) + "), fire (" + string.Join(",", acted) + ") and recoil (" + string.Join(",", after) + ")",
              attacked && tellOk && acted.Count > 0 && actOk && (e.Damaged || recoilOk));
        if (e != null) Object.DestroyImmediate(e.gameObject);
        EliteSystem.Clear();
    }
}
