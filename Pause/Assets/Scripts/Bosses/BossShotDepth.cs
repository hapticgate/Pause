using UnityEngine;

// HOW A 3D FORMATION'S SHOTS ARE DRAWN (BossFormations3D; user, 2026-11-28: the bullets stay flat 2D art, the PATTERN feels 3D).
// The bullet is the same flat sprite everywhere. A shot riding a 3D formation knows its projected depth (PMotion.z: -1 the far
// side of its ring / globe / cube, 1 the near side), and the drawing follows the projection:
//
//   size    x Scale(z): the authored size on the far side, up to NearScale on the near side. NEVER smaller than authored, so the
//           hit circle (the style's world radius, unchanged: the collider's local radius is divided by the same scale) is never
//           larger than the art shows; and never larger than NearScale, so the art never hides much more than it hits
//   order   the near side is drawn in front of the far side (a hair toward the camera: a z offset, not a sorting layer)
//   tint    the far side a touch darker (never its alpha: a shot that can hit is always fully there)
//
// No shadow, no shading, no rise or landing of single sprites: nothing here invents depth the formation's motion does not have.
// A shot that is not part of a 3D formation is drawn exactly as before. No allocation, no extra renderer.
public static class BossShotDepth
{
    public static bool Enabled = true;          // dev / test switch: false = every shot at its authored size and order

    public const float NearScale = 1.3f;        // the art's size at the very front of its formation (x authored)
    public const float FarDim = .22f;           // how much the very back is darkened
    public const float ZStep = .02f;            // world z toward the camera per unit of depth (draw order only)

    public static float Scale(float z) => 1f + (NearScale - 1f) * Mathf.Clamp01(.5f + .5f * z);

    public static Color Tint(float z)
    {
        float k = 1f - FarDim * Mathf.Clamp01(-z);
        return new Color(k, k, k, 1f);
    }

    public static float ZOffset(float z) => -ZStep * Mathf.Clamp(z, -1f, 1f);
}
