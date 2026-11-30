using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE BARREL ROLL'S FRAMES (ShipHullArt.Roll, ShipArt/src~/roll_frames.py) and the roll that plays them (AltitudeShipFx):
//   Sheets      every ship has a stock roll sheet <Key>_roll.bytes and every skin a <Key>_roll_<Skin>.bytes: RollColumns
//               frames x 3 damage states, each cell the ship's hull rect, binary alpha; every skin and every damage
//               state has the stock state 0 silhouette exactly (one solid, recoloured); the turn reads (edge-on at a
//               quarter, full width on its back); a cut frame has the hull sprite's size, pivot and ppu.
//   Budget      the sheets are indexed PNG bytes (no imported texture in the build), decoded only when a roll needs
//               them, GPU-compressed like the skin sheets, and released with the skin; under a size cap per ship.
//   Direction   RollFrameAt plays the frames forward for a roll to the left and backward (frame i -> 12 - i) for a roll
//               to the right; AltitudeShipFx draws exactly those frames, in the damage state and skin the hull shows,
//               tilts the other way for the other direction and carries the plumes across the turn.
//   Random      the dive / climb / stalled rolls go left or right at random: both happen across seeds, a seed is repeatable.
public static class ShipRollFramesTest
{
    static int fails;
    const float Dt = 1f / 60f;
    const string Root = "Assets/Art/Resources/ShipArt/";

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[RF] PASS  " : "[RF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Sheets();
            Import();
            FrameOrder();
            foreach (int dir in new[] { 1, -1 }) DrawnRoll(ShipId.FromKey("NeonComet"), dir);
            DrawnRoll(ShipId.FromKey("Paragon"), -1);
            Directions();
        }
        finally
        {
            AltitudeShipFx.ShipOverride = null;
            AltitudeShipFx.Reset();
        }
        return fails;
    }

    static Color32[] Pixels(byte[] png, out int w, out int h)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (png == null || !tex.LoadImage(png, false)) { Object.DestroyImmediate(tex); w = h = 0; return null; }
        w = tex.width; h = tex.height;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        return px;
    }

    // The alpha mask of cell (state, frame 1..RollColumns) of a roll sheet (rows of GetPixels32 run bottom-up).
    static bool[] Mask(Color32[] px, int sheetW, int sheetH, int cw, int ch, int state, int frame, out bool binary, out int width)
    {
        var m = new bool[cw * ch];
        binary = true;
        int x0 = (frame - 1) * cw, y0 = sheetH - (state + 1) * ch, minX = cw, maxX = -1;
        for (int y = 0; y < ch; y++)
            for (int x = 0; x < cw; x++)
            {
                byte a = px[(y0 + y) * sheetW + x0 + x].a;
                if (a != 0 && a != 255) binary = false;
                bool on = a > 127;
                m[y * cw + x] = on;
                if (on) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
            }
        width = maxX - minX + 1;
        return m;
    }

    static bool Same(bool[] a, bool[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static void Sheets()
    {
        int ships = 0, sheets = 0;
        foreach (int id in ShipId.All)
        {
            string key = ShipId.KeyOf(id);
            if (key == null || !ShipHullArt.Has(id)) continue;
            ships++;
            var r = ShipHullArt.RectFor(id);
            int wantW = (ShipHullArt.RollColumns * r.w + 3) / 4 * 4, wantH = (ShipHullArt.States * r.h + 3) / 4 * 4;
            string stockPath = Root + key + "/" + key + "_roll.bytes";
            Check(key + ": has a stock roll sheet (" + stockPath + ") and its .meta", File.Exists(stockPath) && File.Exists(stockPath + ".meta"));
            int w, h;
            var stock = Pixels(ShipHullArt.RollPng(id, ShipSkins.Stock), out w, out h);
            Check(key + ": the roll sheet is " + ShipHullArt.RollColumns + " frames x " + ShipHullArt.States + " states of the hull rect (" + w + "x" + h + ", want " + wantW + "x" + wantH + ")",
                  stock != null && w == wantW && h == wantH);
            if (stock == null || w != wantW || h != wantH) continue;
            sheets++;

            // the stock state 0 silhouettes are the reference
            var refMask = new bool[ShipHullArt.RollFrames][];
            bool binary = true, statesMatch = true;
            var widths = new int[ShipHullArt.RollFrames];
            for (int f = 1; f < ShipHullArt.RollFrames; f++)
            {
                bool bin; int width;
                refMask[f] = Mask(stock, w, h, r.w, r.h, 0, f, out bin, out width);
                widths[f] = width;
                binary &= bin;
                for (int s = 1; s < ShipHullArt.States; s++)
                {
                    int ws;
                    if (!Same(refMask[f], Mask(stock, w, h, r.w, r.h, s, f, out bin, out ws))) statesMatch = false;
                    binary &= bin;
                }
            }
            Check(key + ": every roll frame's alpha is binary, and the damaged rows turn the same solid as the intact one", binary && statesMatch);
            var rest = ShipHullArt.Get(id, ShipSkins.Stock, 0, 0);
            int restW = RestWidth(id);
            bool edge = widths[3] < restW * .5f && widths[9] < restW * .5f;
            bool belly = Mathf.Abs(widths[6] - restW) <= restW * .12f;
            bool all = true;
            for (int f = 1; f < ShipHullArt.RollFrames; f++) if (widths[f] <= 0) all = false;
            Check(key + ": the turn reads -- edge-on at a quarter (" + widths[3] + "/" + widths[9] + " px of " + restW + "), full width on its back (" + widths[6] + "), no empty frame",
                  edge && belly && all);

            // every skin: its own roll sheet, the stock silhouettes exactly
            for (int skin = 1; skin < ShipSkins.PerShip; skin++)
            {
                if (!ShipSkins.Has(id, skin)) continue;
                string name = ShipHullArt.RollSheetName(id, skin);
                string path = Root + key + "/" + name + ".bytes";
                var png = ShipHullArt.RollPng(id, skin);
                int sw, sh;
                var px = Pixels(png, out sw, out sh);
                bool ok = px != null && sw == w && sh == h && File.Exists(path + ".meta");
                if (ok)
                    for (int s = 0; s < ShipHullArt.States && ok; s++)
                        for (int f = 1; f < ShipHullArt.RollFrames && ok; f++)
                        {
                            bool bin; int ws;
                            if (!Same(refMask[f], Mask(px, sw, sh, r.w, r.h, s, f, out bin, out ws)) || !bin) ok = false;
                        }
                Check(key + " " + ShipSkins.Get(id, skin).name + ": its roll sheet (" + name + ".bytes) decodes, is the stock sheet's size and has its silhouettes exactly", ok);
                if (ok) sheets++;
            }

            // a cut frame sits exactly where the hull sprite does
            bool fits = true;
            for (int skin = 0; skin < ShipSkins.PerShip; skin++)
            {
                if (!ShipSkins.Has(id, skin)) continue;
                var hullSprite = ShipHullArt.Get(id, skin, 2, 0);
                for (int f = 1; f < ShipHullArt.RollFrames; f += 5)
                {
                    var s = ShipHullArt.Roll(id, skin, 2, f);
                    if (s == null || hullSprite == null || s.rect.size != hullSprite.rect.size || s.pivot != hullSprite.pivot ||
                        !Mathf.Approximately(s.pixelsPerUnit, hullSprite.pixelsPerUnit)) fits = false;
                }
                if (ShipHullArt.Roll(id, skin, 1, 0) != ShipHullArt.Get(id, skin, 1, 0)) fits = false;
            }
            Check(key + ": every skin's roll frames cut at the hull sprite's size, pivot and ppu (frame 0 is the idle cell itself)", fits && rest != null);
        }
        Check("every ship (" + ships + ") has roll frames for every skin (" + sheets + " sheets)", ships >= 16 && sheets == ships * ShipSkins.PerShip);
    }

    static int RestWidth(int id)
    {
        var key = ShipId.KeyOf(id);
        var r = ShipHullArt.RectFor(id);
        int w, h;
        var px = Pixels(File.ReadAllBytes(Root + key + "/" + key + ".png"), out w, out h);
        int y0 = h - ShipHullArt.Cell, minX = int.MaxValue, maxX = -1;   // row 0 (top of the png), column 0
        for (int y = y0; y < h; y++)
            for (int x = 0; x < ShipHullArt.Cell; x++)
                if (px[y * w + x].a > 127) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
        return maxX - minX + 1;
    }

    static void Import()
    {
        long total = 0;
        bool small = true, noTexture = true;
        var big = new List<string>();
        foreach (int id in ShipId.All)
        {
            string key = ShipId.KeyOf(id);
            if (key == null || !ShipHullArt.Has(id)) continue;
            long ship = 0;
            foreach (string f in Directory.GetFiles(Root + key, key + "_roll*"))
            {
                if (f.EndsWith(".meta")) continue;
                if (!f.EndsWith(".bytes")) noTexture = false;
                ship += new FileInfo(f).Length;
            }
            total += ship;
            if (ship > 2800000) { small = false; big.Add(key + " " + ship / 1024 + " KB"); }
        }
        Check("the roll sheets are PNG bytes, never an imported texture (" + total / 1024 + " KB in all)", noTexture);
        Check("a ship's roll sheets (5 skins x 3 states) stay under 2.8 MB (the biggest, the UFO saucer, is ~2.5 MB)" + (big.Count > 0 ? " -- not: " + string.Join(", ", big) : ""), small);

        // decoded on demand, compressed like the skin sheets, released with the skin
        int id0 = ShipId.FromKey("NeonComet"), skin = 2;
        ShipHullArt.ReleaseRoll(id0, skin);
        bool lazy = !ShipHullArt.IsRollLoaded(id0, skin);
        var sheet = ShipHullArt.RollSheetFor(id0, skin);
        bool compressed = sheet != null && sheet.format != TextureFormat.RGBA32 && !sheet.isReadable;
        ShipHullArt.Release(id0, skin);
        Check("a skin's roll sheet is decoded only when asked for, GPU-compressed (" + (sheet != null ? sheet.format.ToString() : "none") + "), and released with the skin",
              lazy && compressed && !ShipHullArt.IsRollLoaded(id0, skin));
    }

    static void FrameOrder()
    {
        var left = new List<int>();
        var right = new List<int>();
        for (int k = 0; k <= ShipHullArt.RollFrames; k++)
        {
            left.Add(ShipHullArt.RollFrameAt(k * ShipHullArt.RollStep, 1));
            right.Add(ShipHullArt.RollFrameAt(k * ShipHullArt.RollStep, -1));
        }
        bool fwd = true, back = true;
        for (int k = 0; k <= ShipHullArt.RollFrames; k++)
        {
            if (left[k] != k % ShipHullArt.RollFrames) fwd = false;
            if (right[k] != (ShipHullArt.RollFrames - k % ShipHullArt.RollFrames) % ShipHullArt.RollFrames) back = false;
        }
        Check("a roll to the left plays the frames forward (" + string.Join(",", left) + ")", fwd);
        Check("a roll to the right plays them backward (" + string.Join(",", right) + ")", back);
    }

    static void DrawnRoll(int id, int dir)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AltitudeChange.Reset();
        int skin = ShipSkins.PerShip - 1, state = 2;
        var go = new GameObject("~RollShip");
        go.transform.localScale = Vector3.one * .8f;
        var hull = go.AddComponent<SpriteRenderer>();
        hull.sprite = ShipHullArt.Get(id, skin, state, 0);
        AltitudeShipFx.ShipOverride = go;
        var pass = new AltitudePass();
        pass.Begin("Frost");
        AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full, dir);
        string name = ShipId.KeyOf(id) + (dir > 0 ? " rolling LEFT" : " rolling RIGHT");
        var seen = new List<int>();
        bool drawn = true, order = true, tilt = true, flames = true, followed = true;
        int last = 0;
        float half = AltitudeTuning.RollSeconds * .5f;
        Vector3 rest = new Vector3(.3f, -.4f, .05f);
        for (float t = 0f; t < AltitudeTuning.RollSeconds - Dt; t += Dt)
        {
            AltitudeShipFx.Step(pass, null, Dt);
            if (AltitudeShipFx.Rolling != AltitudeShipFx.Roll.Full) break;
            var s = AltitudeShipFx.StandIn;
            int f = AltitudeShipFx.RollFrame;
            if (s == null || f < 0 || s.sprite != ShipHullArt.Roll(id, skin, state, f) || AltitudeShipFx.RollDirection != dir) { drawn = false; continue; }
            if (seen.Count == 0 || seen[seen.Count - 1] != f) seen.Add(f);
            // the frame only ever steps the roll's way (never back)
            int step = ((f - last) * dir % ShipHullArt.RollFrames + ShipHullArt.RollFrames) % ShipHullArt.RollFrames;
            if (step > 2) order = false;
            last = f;
            float deg = AltitudeShipFx.RollDegrees;
            float z = Mathf.DeltaAngle(0f, s.transform.localRotation.eulerAngles.z);
            if (deg > 30f && deg < 150f && !(z * dir > 0f)) tilt = false;   // left noses left (anticlockwise), right the other way
            Vector3 at = AltitudeShipFx.FlameAt(rest);
            float across = Mathf.Cos(deg * Mathf.Deg2Rad);
            if (Mathf.Abs(across) > .7f && Mathf.Sign(at.x - s.transform.localPosition.x) != Mathf.Sign(across)) flames = false;
            if (!AltitudeShipFx.Carries(hull)) followed = false;
            if (t > half && t < half + Dt) hull.sprite = ShipHullArt.Get(id, skin, state, 3);   // (the idle flipbook plays on underneath)
        }
        Check(name + ": the stand-in draws the hull's own roll frames, in its skin and damage state (" + seen.Count + " frames: " + string.Join(",", seen) + ")",
              drawn && seen.Count >= ShipHullArt.RollFrames - 1);
        Check(name + ": the frames step " + (dir > 0 ? "forward" : "backward") + " only", order);
        Check(name + ": the hull noses " + (dir > 0 ? "left (anticlockwise)" : "right (clockwise)") + " with the turn", tilt);
        Check(name + ": the plumes ride the nozzles across the turn (mirrored on its back)", flames && followed);
        for (int i = 0; i < 4; i++) AltitudeShipFx.Step(pass, null, Dt);
        Check(name + ": after the roll the hull is back on and the stand-in gone", hull.enabled && AltitudeShipFx.StandIn == null && AltitudeShipFx.RollFrame == -1);
        AltitudeShipFx.ShipOverride = null;
        AltitudeShipFx.Reset();
        Object.DestroyImmediate(go);
    }

    static void Directions()
    {
        int left = 0, right = 0, stallLeft = 0, stallRight = 0;
        var first = new List<int>();
        for (int seed = 0; seed < 24; seed++)
        {
            AltitudeShipFx.SeedRolls(seed);
            AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full);
            int d = AltitudeShipFx.RollDirection;
            first.Add(d);
            if (d > 0) left++; else right++;
            AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Stalled);
            if (AltitudeShipFx.RollDirection > 0) stallLeft++; else stallRight++;
            AltitudeShipFx.Reset();
        }
        Check("the dive / climb roll goes left (" + left + ") or right (" + right + ") at random across 24 seeds", left > 0 && right > 0);
        Check("the denied climb's stalled roll too (" + stallLeft + " left, " + stallRight + " right)", stallLeft > 0 && stallRight > 0);
        bool repeat = true;
        for (int seed = 0; seed < 24; seed++)
        {
            AltitudeShipFx.SeedRolls(seed);
            AltitudeShipFx.BeginRoll(AltitudeShipFx.Roll.Full);
            if (AltitudeShipFx.RollDirection != first[seed]) repeat = false;
            AltitudeShipFx.Reset();
        }
        Check("a seed gives the same directions again", repeat);
        string src = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Backdrop/AltitudeChange.cs"));
        Check("the pass asks for a random roll (BeginRoll without a direction) on the dive, the climb and the stall",
              !src.Contains("BeginRoll(AltitudeShipFx.Roll.Full,") && !src.Contains("BeginRoll(AltitudeShipFx.Roll.Stalled,"));
        string traffic = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/TitleScreenTraffic.Drawing.cs"));
        Check("the title-screen traffic rolls on the roll frames, left or right by its trick's coin", traffic.Contains("ShipHullArt.Roll(") && traffic.Contains("trickDir"));
    }
}
