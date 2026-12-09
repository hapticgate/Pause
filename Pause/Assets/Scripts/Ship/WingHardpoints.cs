using UnityEngine;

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
        new Mount(32.0f, 101.0f, 159f, 71f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, 0.5f, 4.0f, 1.0f, 0.0f, 0.0f }),   // 1 NeonComet
        new Mount(34.5f, 113.0f, 165f, 82f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f }),   // 2 VoltViper
        new Mount(49.0f, 147.0f, 244f, 119f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 13.0f, 0.0f, 5.0f, -1.0f, 0.0f, 0.0f }),   // 3 SolarFang
        new Mount(23.5f, 93.0f, 120f, 67f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 6.0f, 3.0f, 4.0f, 3.0f, 0.0f, 0.0f }),   // 4 CrimsonHalo
        new Mount(44.5f, 134.5f, 228f, 104f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 12.0f, 2.0f, 6.0f, 0.5f, 0.0f, 0.0f }),   // 5 IonLancer
        new Mount(30.5f, 120.0f, 156f, 91f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, -2.5f, 5.0f, 0.0f, 0.0f, 0.0f }),   // 6 JadePhantom
        new Mount(29.5f, 122.0f, 150f, 93f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, 0.0f, 4.0f, -0.5f, 0.0f, 0.0f }),   // 7 GoldWarden
        new Mount(33.5f, 110.5f, 157f, 81f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 7.0f, -2.5f, 4.0f, -2.5f, 0.0f, 0.0f }),   // 8 Lightning
        new Mount(29.5f, 130.0f, 150f, 97f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, 0.0f, 4.0f, -0.5f, 0.0f, 0.0f }),   // 9 Ligher
        new Mount(38.5f, 149.5f, 173f, 117f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, -10.5f, 4.0f, -3.0f, 0.0f, 0.0f }),   // 10 Paranoid
        new Mount(34.0f, 126.0f, 162f, 95f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f }),   // 11 Ninja
        new Mount(22.5f, 162.0f, 112f, 132f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 5.0f, 0.0f, 4.0f, -0.5f, 0.0f, 0.0f }),   // 12 Saboteur
        new Mount(49.5f, 237.0f, 242f, 209f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f }),   // 13 UFO
        new Mount(31.5f, 134.0f, 160f, 100f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, 0.0f, 4.0f, 0.5f, 0.0f, 0.0f }),   // 14 Dove
        new Mount(30.5f, 157.0f, 156f, 127f, new float[] { 0.0f, 0.0f, 0.0f, 4.0f, 0.0f, 4.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -4.0f, 8.0f, -1.5f, 5.0f, -1.0f, 0.0f, 0.0f }),   // 15 Turtle
        new Mount(50.0f, 151.0f, 250f, 117f, new float[] { 0.0f, 0.0f, 0.0f, 5.0f, 0.0f, 5.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, -5.0f, -1.0f, 17.5f, 2.0f, 4.0f, 0.0f, 0.0f }),   // 16 Paragon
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
