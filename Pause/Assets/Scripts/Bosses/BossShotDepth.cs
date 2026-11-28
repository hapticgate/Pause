using UnityEngine;

// THE 3D FEEL OF THE BOSS SHOTS (user, 2026-11-28: "the bullets can have a 3d feel to them even though player is in 2d plane").
// DRAWING ONLY: a pattern shot has a HEIGHT above the play plane that nothing but its drawing reads --
//
//   * it RISES out of the boss and LANDS on the plane: height 0 -> RiseHeight in RiseSeconds, back to 0 over LandSeconds
//     (the boss floats above the plane the ship flies on; its shots come down to it well before they reach the ship's rows);
//   * a pattern may swing its shots toward and away from the camera (PShot.depth: depth * sin(depthHz t + depthPhase), the phase
//     being the shot's place round its ring / strand of its helix), so a ring reads as a tilted hoop and a spiral as a corkscrew;
//   * a bomb or a thrown mine flies a LOB: height LobHeight * sin(pi * flight) until its fuse / landing;
//
// and the height shows as PERSPECTIVE (the art is drawn x Scale(height): nearer the camera = larger), as a soft SHADOW on the
// ground under it (offset ShadowDir * (BaseHeight + height), fainter and wider the higher it flies) and as a slight dimming of a
// shot on the far side of its ring. The shot's POSITION, its path and its HITBOX never change: the collider's radius is divided
// by the same scale each frame (BossProjectile), so the hit circle is BoltHitRadius / ShardHitRadius in world units at every
// height, exactly as before; the shadow is a dark, soft, low-alpha blob offset from the shot, never a bright disc, so it cannot
// be read as the hit core.
//
// Cost: one extra pooled SpriteRenderer per shot (built with the shot, at the boss's spawn), one shared 32 px procedural
// sprite, a few multiplies a frame; no allocation, no new material.
public static class BossShotDepth
{
    public static bool Enabled = true;          // dev / test switch: false = the flat shots as before

    public const float RiseSeconds = .12f, LandSeconds = .85f, RiseHeight = 1f;
    public const float LobHeight = 1.4f;
    public const float ScalePerHeight = .24f, MinScale = .9f, MaxScale = 1.38f;
    public const float BaseHeight = .35f;       // the play plane floats this far above the ground the shadows fall on
    public const float MinShadowHeight = .12f;  // the shadow never slides fully under the shot: it always reads as a shadow beside it
    public const float ShadowX = .16f, ShadowY = -.26f;   // world u of shadow offset per unit of height (the light is up and to the left)
    public const float ShadowAlpha = .34f, ShadowSize = 2.7f;   // x the hit radius: about the art's body, never the hit core
    public const float FarDim = .2f;            // how much a shot at the far side of its ring is dimmed (never its alpha)
    public const int ShadowOrder = 27;          // under every shot, its rim (HostileGlow.SortBehindShots) and its cue

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    // 0 -> 1 as the shot leaves the boss, back to 0 as it lands on the play plane.
    public static float Launch01(float age) => age <= 0f ? 0f : Smooth(age / RiseSeconds) * (1f - Smooth((age - RiseSeconds) / LandSeconds));

    // The height above the play plane: the launch, the pattern's own swing, a lob's arc (lob01 = how far through its flight, < 0: none).
    public static float Height(float age, float depth, float depthHz, float depthPhase, float lob01)
    {
        float h = RiseHeight * Launch01(age);
        if (depth != 0f) h += depth * Smooth(age / .3f) * Mathf.Sin(6.2831853f * depthHz * age + depthPhase);
        if (lob01 >= 0f) h = LobHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01(lob01));
        return h;
    }

    public static float Scale(float height) => Mathf.Clamp(1f + ScalePerHeight * height, MinScale, MaxScale);

    // The art's tint for a height: full colour at and above the plane, a little darker behind it.
    public static Color Tint(float height)
    {
        float k = 1f - FarDim * Mathf.Clamp01(-height);
        return new Color(k, k, k, 1f);
    }

    public static Vector2 ShadowOffset(float height)
    {
        float h = Mathf.Max(MinShadowHeight, BaseHeight + height);
        return new Vector2(ShadowX * h, ShadowY * h);
    }

    public static float ShadowAlphaAt(float height) => ShadowAlpha / (1f + .55f * Mathf.Max(0f, height));
    public static float ShadowWidth(float hitRadius, float height) => hitRadius * ShadowSize * (1f + .3f * Mathf.Max(0f, height));

    const int Px = 32;
    static Sprite blob;

    // One soft dark blob, 1 u across, shared by every shot.
    public static Sprite Shadow
    {
        get
        {
            if (blob != null) return blob;
            var tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "boss_shot_shadow" };
            var px = new Color32[Px * Px];
            float c = (Px - 1) * .5f;
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Smooth(d);
                    px[y * Px + x] = new Color32(6, 8, 14, (byte)Mathf.RoundToInt(255f * a * a));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            blob = Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(.5f, .5f), Px, 0, SpriteMeshType.FullRect);
            blob.name = "boss_shot_shadow";
            return blob;
        }
    }

    public static SpriteRenderer Attach(Transform shot)
    {
        var go = new GameObject("ShotShadow");
        go.transform.SetParent(shot, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingOrder = ShadowOrder;
        r.enabled = false;
        return r;
    }
}
