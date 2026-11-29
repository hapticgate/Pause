using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The per-ship ultimate weapon strips (Art/Resources/Weapons/<artKey>.png) that WeaponArt slices. The ships are being
// redrawn in Paragon's neon pixel style as drop-in art swaps (same canvas, cell grid, frame meaning and pivot), so this
// guards the contract every strip must keep:
//
//   1. the sheet is 16 x 3 cells of 128 px (2048 x 384), the grid WeaponArt.Cell slices
//   2. every cell WeaponArt reads has paint (row 0 charge 0-15, row 1 ready 0-3 | shot 4-9 | impact 10-15,
//      row 2 muzzle 0-3 | release 4-7 | trail 8-9) and the unused row-2 cells 10-15 are empty
//   3. no drawing crosses its cell edge (a sliced sprite would show a cut)
//   4. a redrawn strip has no hostile pink: hue 285-352 is the enemy-shot cue (NoPinkOutsideSpaceTest's band);
//      a player weapon must never wear it. The old vector strips still in the roster are listed as not yet redrawn.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod PlayerWeaponArtTest.Run
public static class PlayerWeaponArtTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PWA] PASS  " : "[PWA] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Cell = 128;
    // Strips redrawn in the Paragon style: these must carry no pink at all (< .1 % of painted pixels).
    public static readonly HashSet<string> Redrawn = new HashSet<string> { "Paragon", "NeonComet", "Ninja", "Turtle", "CrimsonHalo", "Dove", "GoldWarden", "IonLancer", "JadePhantom", "Ligher", "Lightning", "Paranoid", "Saboteur", "SolarFang", "UFO", "VoltViper" };
    public const float MaxPinkShare = .001f;

    public static int Execute()
    {
        fails = 0;
        var keys = new HashSet<string>();
        for (int id = 1; id < WeaponStyleTable.Count; id++) keys.Add(WeaponStyleTable.For(id).artKey);
        Check("the roster has weapon strips (" + keys.Count + ")", keys.Count >= 16);
        foreach (var key in Redrawn) Check(key + " is a roster weapon strip", keys.Contains(key));
        foreach (var key in keys) Strip(key);
        Debug.Log("[PWA] failures: " + fails);
        return fails;
    }

    static void Strip(string key)
    {
        string path = "Assets/Art/Resources/Weapons/" + key + ".png";
        Check(key + ": strip exists", File.Exists(path));
        if (!File.Exists(path)) return;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        bool size = tex.width == WeaponArt.Columns * Cell && tex.height == WeaponArt.Rows * Cell;
        Check(key + ": " + tex.width + " x " + tex.height + " = 16 x 3 cells of 128", size);
        if (!size) { Object.DestroyImmediate(tex); return; }
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        var empty = new List<string>(); var stray = new List<string>(); var edge = new List<string>();
        for (int row = 0; row < WeaponArt.Rows; row++)
            for (int col = 0; col < WeaponArt.Columns; col++)
            {
                bool used = row < 2 || col < WeaponArt.MuzzleFrames + WeaponArt.ReleaseFrames + WeaponArt.TrailFrames;
                int painted = 0; bool touches = false;
                int y0 = h - (row + 1) * Cell, x0 = col * Cell;   // row 0 is the top of the image
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        if (px[(y0 + y) * w + x0 + x].a < 8) continue;
                        painted++;
                        if (x == 0 || y == 0 || x == Cell - 1 || y == Cell - 1) touches = true;
                    }
                string at = row + "," + col;
                if (used && painted == 0) empty.Add(at);
                if (!used && painted > 0) stray.Add(at);
                if (touches) edge.Add(at);
            }
        Check(key + ": every sliced cell has paint" + (empty.Count > 0 ? " (empty: " + string.Join(" ", empty) + ")" : ""), empty.Count == 0);
        Check(key + ": unused row-2 cells 10-15 are empty" + (stray.Count > 0 ? " (painted: " + string.Join(" ", stray) + ")" : ""), stray.Count == 0);
        Check(key + ": no drawing crosses its cell edge" + (edge.Count > 0 ? " (" + string.Join(" ", edge) + ")" : ""), edge.Count == 0);
        float share = PinkShare(px);
        if (Redrawn.Contains(key))
            Check(key + ": no hostile pink (" + (share * 100f).ToString("F3") + " % of painted pixels)", share < MaxPinkShare);
        else
            Debug.Log("[PWA] INFO  " + key + ": old strip, not yet redrawn (pink " + (share * 100f).ToString("F3") + " %)");
        Object.DestroyImmediate(tex);
    }

    // Share of the painted pixels (alpha > .2) in the hostile pink band: hue 285-352, s > .25, v > .3.
    public static float PinkShare(Color32[] px)
    {
        int painted = 0, pink = 0;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i].a <= 51) continue;
            painted++;
            float hh, s, v;
            Color.RGBToHSV(px[i], out hh, out s, out v);
            float deg = hh * 360f;
            if (deg >= 285f && deg <= 352f && s > .25f && v > .3f) pink++;
        }
        return painted > 0 ? pink / (float)painted : 0f;
    }
}
