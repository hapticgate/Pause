"""wings.json (wings.py) -> Scripts/Ship/WingHardpoints.cs.

The mount is where a munition HOVERS: just ahead of its wing, the picked drawing's bottom GAP px above the top of the
wing's paint in that column. Left measured, right mirrored about the rect's centre (Paragon's art is not quite
symmetric; a level pair reads as one rack). usage: emit_hardpoints.py wings.json WingHardpoints.cs"""
import json, sys, os
from PIL import Image
AMMO = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
PICKS = json.load(open(os.path.join(AMMO, 'picks.json')))
GAP = 3
KEYS = ["NeonComet","VoltViper","SolarFang","CrimsonHalo","IonLancer","JadePhantom","GoldWarden","Lightning","Ligher","Paranoid","Ninja","Saboteur","UFO","Dove","Turtle","Paragon"]
d = json.load(open(sys.argv[1]))
rows = []
for i, k in enumerate(KEYS):
    v = d[k]; (lx, ly, lt), (rx, ry, rt) = v['pts']; w = v['w']
    half = ((w / 2. - lx) + (rx - w / 2.)) / 2.; x = round(w / 2. - half, 1)
    bb = Image.open(os.path.join(AMMO, k, 'ammo_%d.png' % PICKS[k])).getbbox(); ah = bb[3] - bb[1]
    y = round(max(lt, rt) + GAP + ah / 2., 1)
    offs = [round(v['offsets'][0][j], 1) if j % 2 == 0 else round((v['offsets'][0][j] + v['offsets'][1][j]) / 2., 1) for j in range(18)]
    rows.append(f'        new Mount({x}f, {y}f, {w}f, {max(lt, rt)}f, new float[] {{ {", ".join(str(o) + "f" for o in offs)} }}),   // {i + 1} {k}')
cs = '''using UnityEngine;

// Where each hull carries its banked ultimates (WingAmmo): one munition hovering just AHEAD of each wing (user,
// 2026-12-08: "have the weapons hover in front of the wings so it can be visible"). Measured off the ship's own pixel art
// by Art/Weapons~/wing-ammo/tools/wings.py (the painted column at about 0.62 of the half-width) and written here by
// emit_hardpoints.py: the munition's drawing sits with its bottom 3 px above `wing`, the top of that column's paint (the
// wing's leading edge). Sprite-rect pixels of the key frame (column 0 of ShipHullArt), x from the rect's left edge, y
// from its bottom, like ShipNozzles; `y` is the munition's centre. The right mount is the left one mirrored about the
// rect's centre. `offsets` is the mount's (dx, dy) on each hull column 0..8 (the bob and the banks), sprite-rect pixels,
// y up; the right mount mirrors dx. WingAmmoTest checks every wing edge is on painted pixels and every munition clears it.
public static class WingHardpoints
{
    public struct Mount
    {
        public float x, y, width, wing;
        public float[] offsets;
        public Mount(float x, float y, float width, float wing, float[] offsets)
        { this.x = x; this.y = y; this.width = width; this.wing = wing; this.offsets = offsets; }
        public float MirrorX => width - x;
    }

    public const int Left = 0, Right = 1;

    static readonly Mount[] mounts =
    {
        default(Mount),
''' + '\n'.join(rows) + '''
    };

    public static bool Has(int ship) { return ship > 0 && ship < mounts.Length && mounts[ship].width > 0f; }
    public static Mount For(int ship) { return Has(ship) ? mounts[ship] : default(Mount); }

    // Mount `side` (the munition's centre) in sprite-rect pixels on the key frame.
    public static Vector2 Pixel(int ship, int side)
    {
        var m = For(ship);
        return new Vector2(side == Right ? m.MirrorX : m.x, m.y);
    }

    // Mount `side` in the hull's local space on the frame `hull` shows (its column's bob / bank shift included).
    public static Vector2 ToLocal(Sprite hull, int ship, int side)
    {
        if (hull == null) return Vector2.zero;
        if (!Has(ship))
        {
            // an unmeasured hull: either side of the middle, level with its top
            Rect r = hull.rect;
            return (new Vector2(r.width * (side == Right ? .8f : .2f), r.height * .9f) - hull.pivot) / hull.pixelsPerUnit;
        }
        Vector2 px = Pixel(ship, side);
        int column;
        var m = For(ship);
        if (m.offsets != null && ShipHullArt.TryColumnOf(hull, out column) && column >= 0 && column * 2 + 1 < m.offsets.Length)
            px += new Vector2(side == Right ? -m.offsets[column * 2] : m.offsets[column * 2], m.offsets[column * 2 + 1]);
        return (px - hull.pivot) / hull.pixelsPerUnit;
    }
}
'''
open(sys.argv[2], 'w').write(cs)
