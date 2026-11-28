using UnityEngine;

// HOW THE BOSS SHOTS' DEPTH IS DRAWN. Two looks, ONE SWITCH (Look), the gameplay identical under both:
//
//   Flat2D (the default; user, 2026-11-28: "the bullets i want still be 2d art ... i meant the attack pattern to feel 3d")
//     The bullet is the same flat sprite everywhere. Only a shot riding a 3D FORMATION (BossFormations3D: its projected depth
//     PMotion.z, -1 the far side of its ring / globe / cube .. 1 the near side) is drawn differently, and only as the projection
//     says: x Scale(z) (the authored size on the far side, up to NearScale on the near side -- NEVER smaller than authored, so
//     the hit circle is never larger than the art shows), the near side in front of the far side (a z offset), the far side a
//     touch darker (never its alpha). No shadow, no shading, no rise or landing of single sprites, no extra renderer.
//
//   Lit3D (round 1, kept whole and switchable while the user decides: "maybe the 3d attacks are fine?")
//     Every pattern shot has a HEIGHT above the play plane: it rises out of the boss and lands on the plane (RiseSeconds,
//     LandSeconds), a bomb or thrown mine flies a lob, a 3D formation's shot adds its projected depth. The height shows as
//     perspective scale, a soft ground SHADOW (one pooled renderer per shot, made the first time a shot is launched under this
//     look) and a dimmer far side; and where Resources/Bosses/<Key>_spinshots.png exists (BossArt.SpinShot: lit, turning 3D
//     sprites, 8 rotation frames) it replaces the flat 2-frame row.
//
// Under BOTH looks the shot's position, path and HIT CIRCLE are the same: the collider's local radius is divided by whatever
// scale the art is drawn at (BossProjectile), so the hit circle is the style's world radius always. No allocation in a frame.
public enum BossShotLook { Flat2D, Lit3D }

public static class BossShotDepth
{
    public static bool Enabled = true;          // dev / test switch: false = every shot at its authored size and order
    public static BossShotLook Look = BossShotLook.Flat2D;
    public static bool Lit => Enabled && Look == BossShotLook.Lit3D;

    // ---- Flat2D: a 3D formation's shot ----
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

    // ---- Lit3D: height above the play plane ----
    public const float RiseSeconds = .12f, LandSeconds = .85f, RiseHeight = 1f;
    public const float LobHeight = 1.4f;
    public const float FormationHeight = .9f;   // a 3D formation's depth, as height
    public const float ScalePerHeight = .24f, MinScale = .9f, MaxScale = 1.38f;
    public const float BaseHeight = .35f;       // the play plane floats this far above the ground the shadows fall on
    public const float MinShadowHeight = .12f;  // the shadow never slides fully under the shot
    public const float ShadowX = .10f, ShadowY = -.17f;   // world u of shadow offset per unit of height
    public const float ShadowAlpha = .34f, ShadowSize = 2.7f;   // x the hit radius: about the art's body, never the hit core
    public const int ShadowOrder = 27;          // under every shot, its rim (HostileGlow.SortBehindShots) and its cue

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    // 0 -> 1 as the shot leaves the boss, back to 0 as it lands on the play plane.
    public static float Launch01(float age) => age <= 0f ? 0f : Smooth(age / RiseSeconds) * (1f - Smooth((age - RiseSeconds) / LandSeconds));

    // The height above the play plane: the launch, its formation's depth, a lob's arc (lob01 = how far through its flight, < 0: none).
    public static float Height(float age, float z, float lob01)
    {
        if (lob01 >= 0f) return LobHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01(lob01));
        return RiseHeight * Launch01(age) + FormationHeight * z;
    }

    public static float LitScale(float height) => Mathf.Clamp(1f + ScalePerHeight * height, MinScale, MaxScale);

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
