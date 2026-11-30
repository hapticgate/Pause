using UnityEngine;

// THE SHIP'S SIDE OF THE ALTITUDE CHANGE (docs/altitude-change.md): its barrel roll, the safe roll, and its own shadow on the
// ground. All of it is drawing: the ship's root, colliders, hitbox, speed and control are never touched.
//
//   BARREL ROLL  on the dive and on the climb back (and when a low boss world's lock breaks): one full turn in RollSeconds.
//                No ship has roll frames, so it is drawn for every hull's flipbook the same way: a stand-in renderer under
//                the ship shows the hull's own current sprite (whatever frame, damage row and skin it is on) squashed across
//                by the cosine of the turn -- edge-on at a quarter, MIRRORED and shaded on its back at a half -- tilted a few
//                degrees with the turn and lifted a touch toward the camera, while the hull's own renderer is switched off;
//                at the end the hull is switched back on exactly as it was. STALLED: the denied climb of a low boss world --
//                the turn gets to StallTurn degrees, judders, and falls back.
//   SAFE ROLL    the ship cannot be hit while a roll (or a stall) runs: RollShield, read by collisionDetection beside the boss
//                entrance's guarantee. Both rolls, and under PAUSE too (the roll's clock is the backdrop's scaled dt: a PAUSE
//                holds the roll still at whatever angle it had, and the shield with it).
//   SHADOW       the ship's own shadow on the ground, down-right of it (the light is upper-left): at cruise it is far below,
//                small, soft and invisible; as the ship descends it GROWS (ShadowCruise -> ShadowLow of the hull's size),
//                comes in under the ship (the offset closes) and SHARPENS -- four copies of the hull's silhouette that start
//                spread apart (a soft blur) and converge into one crisp shape. Drawn on the ground, under the cloud veil.
public static class AltitudeShipFx
{
    public enum Roll { None, Full, Stalled }

    public const float StallTurn = 100f;          // degrees the stalled roll reaches
    public const float StallTail = .12f;          // the stalled roll (and its shield) runs this long past the denied climb
    public const float TiltDegrees = 14f;         // the hull tips this far with the turn
    public const float Lift = .12f;               // ... and swells this much at the middle of it
    public const float BackShade = .72f;          // the hull's back (mirrored half of the turn) is drawn this much darker
    public const float ShadowSpreadCruise = .2f;  // how far apart the shadow's copies start (units): the blur
    public const int ShadowCopies = 4;
    public const int ShadowOrder = AltitudeVeil.Order - 1;
    static readonly Vector2 ShadowDir = new Vector2(.55f, -.835f);

    static Roll roll;
    static float rollTime, rollLength;
    static GameObject ship;
    static SpriteRenderer hull, standIn;
    static bool hullWasOn;
    static Transform shadowRoot;
    static readonly SpriteRenderer[] shadows = new SpriteRenderer[ShadowCopies];
    static MaterialPropertyBlock block;

    // Tests: the ship (a GameObject with the hull's SpriteRenderer) instead of ShipSpawn.Live.
    public static GameObject ShipOverride;

    public static Roll Rolling => roll;
    public static bool RollShield => roll != Roll.None;
    public static float RollProgress => roll == Roll.None ? 0f : Mathf.Clamp01(rollTime / Mathf.Max(.01f, rollLength));
    public static float RollDegrees { get; private set; }
    public static int Rolls { get; private set; }
    public static SpriteRenderer StandIn => standIn;
    public static float ShadowAlpha { get; private set; }
    public static float ShadowSize { get; private set; }
    public static float ShadowSpread { get; private set; }
    public static float ShadowOffset { get; private set; }
    public static Transform ShadowRoot => shadowRoot;

    // The turn `u` (0..1) through a roll, in degrees.
    public static float Degrees(Roll kind, float u)
    {
        u = Mathf.Clamp01(u);
        if (kind == Roll.Full) return 360f * AltitudePass.Ease(u);
        if (kind == Roll.Stalled)
        {
            // up to StallTurn over the first two thirds (the pull-up), a judder at the top, then it falls back
            float rise = AltitudeTuning.StallRiseSeconds / (AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + StallTail);
            if (u < rise) return StallTurn * AltitudePass.Ease(u / rise) + (u > rise * .7f ? 5f * Mathf.Sin(u * 90f) : 0f);
            float d = (u - rise) / Mathf.Max(.01f, 1f - rise);
            return StallTurn * (1f - d) * (1f - d);
        }
        return 0f;
    }

    // The shadow's numbers at a depth (0 cruise .. 1 low).
    public static float SizeAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowCruise, AltitudeTuning.ShadowLow, Mathf.Clamp01(depth)); }
    public static float AlphaAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowAlphaCruise, AltitudeTuning.ShadowAlphaLow, Mathf.Clamp01(depth)); }
    public static float SpreadAt(float depth) { return Mathf.Lerp(ShadowSpreadCruise, 0f, Mathf.Clamp01(depth)); }
    public static float OffsetAt(float depth) { return Mathf.Lerp(AltitudeTuning.ShadowOffsetCruise, AltitudeTuning.ShadowOffsetLow, Mathf.Clamp01(depth)); }

    public static void BeginRoll(Roll kind)
    {
        if (kind == Roll.None) return;
        if (roll != Roll.None) EndRoll();
        roll = kind;
        rollTime = 0f;
        rollLength = kind == Roll.Full ? AltitudeTuning.RollSeconds : AltitudeTuning.StallRiseSeconds + AltitudeTuning.StallDropSeconds + StallTail;   // (it outlasts the stall: safe to the last frame)
        RollDegrees = 0f;
        Rolls++;
    }

    // One frame (AltitudeChange.Step), dt scaled: 0 under PAUSE, so the roll and the shadow hold still.
    public static void Step(AltitudePass pass, BackdropSet set, float dt)
    {
        var s = ShipOverride != null ? ShipOverride : Application.isPlaying ? ShipSpawn.Live : null;
        if (s != ship)
        {
            // another ship (a new scene, a respawn): the stand-in and the shadow were the old one's; a roll that has just been
            // asked for carries on over the new hull
            if (standIn != null) { BossUtil.Kill(standIn.gameObject); standIn = null; }
            DropShadow();
            ship = s;
            hull = s != null ? s.GetComponent<SpriteRenderer>() : null;
        }
        if (roll != Roll.None)
        {
            if (ship == null || hull == null || (Application.isPlaying && buttonClicks.playerDied)) EndRoll();
            else
            {
                rollTime += Mathf.Max(0f, dt);
                DrawRoll();
                if (rollTime >= rollLength) EndRoll();
            }
        }
        DrawShadow(pass.Depth);
    }

    static void DrawRoll()
    {
        if (standIn == null)
        {
            var go = new GameObject("~RollStandIn");
            go.transform.SetParent(ship.transform, false);
            standIn = go.AddComponent<SpriteRenderer>();
            hullWasOn = hull.enabled;
        }
        if (block == null) block = new MaterialPropertyBlock();
        float deg = Degrees(roll, RollProgress);
        RollDegrees = deg;
        float rad = deg * Mathf.Deg2Rad;
        float across = Mathf.Cos(rad);
        float lift = 1f + Lift * Mathf.Sin(Mathf.PI * RollProgress);
        // never thinner than a sliver: an edge-on hull is still a line of its own colours
        float sx = Mathf.Sign(across == 0f ? 1f : across) * Mathf.Max(.08f, Mathf.Abs(across));
        standIn.sprite = hull.sprite;
        standIn.sharedMaterial = hull.sharedMaterial;
        hull.GetPropertyBlock(block);
        standIn.SetPropertyBlock(block);
        standIn.flipX = hull.flipX; standIn.flipY = hull.flipY;
        standIn.sortingLayerID = hull.sortingLayerID;
        standIn.sortingOrder = hull.sortingOrder;
        Color c = hull.color;
        float shade = across < 0f ? Mathf.Lerp(1f, BackShade, Mathf.Clamp01(-across * 2f)) : 1f;
        standIn.color = new Color(c.r * shade, c.g * shade, c.b * shade, c.a);
        standIn.transform.localPosition = Vector3.zero;
        standIn.transform.localScale = new Vector3(sx * lift, lift, 1f);
        standIn.transform.localRotation = Quaternion.Euler(0f, 0f, -TiltDegrees * Mathf.Sin(rad));
        standIn.enabled = true;
        hull.enabled = false;
    }

    static void EndRoll(bool restore = true)
    {
        if (standIn != null)
        {
            if (restore && hull != null) hull.enabled = hullWasOn;
            BossUtil.Kill(standIn.gameObject);
        }
        standIn = null;
        roll = Roll.None;
        rollTime = 0f;
        RollDegrees = 0f;
    }

    static void DrawShadow(float depth)
    {
        ShadowAlpha = AlphaAt(depth);
        ShadowSize = SizeAt(depth);
        ShadowSpread = SpreadAt(depth);
        ShadowOffset = OffsetAt(depth);
        bool on = depth > .02f && ship != null && hull != null && hull.sprite != null && !(Application.isPlaying && buttonClicks.playerDied);
        if (!on) { if (shadowRoot != null && shadowRoot.gameObject.activeSelf) shadowRoot.gameObject.SetActive(false); return; }
        if (shadowRoot == null)
        {
            shadowRoot = new GameObject("~ShipGroundShadow").transform;
            for (int i = 0; i < ShadowCopies; i++)
            {
                var go = new GameObject("Copy" + i);
                go.transform.SetParent(shadowRoot, false);
                shadows[i] = go.AddComponent<SpriteRenderer>();
                shadows[i].sortingOrder = ShadowOrder;
            }
        }
        if (!shadowRoot.gameObject.activeSelf) shadowRoot.gameObject.SetActive(true);
        Vector3 at = ship.transform.position + (Vector3)(ShadowDir * ShadowOffset);
        shadowRoot.position = new Vector3(at.x, at.y, 0f);
        shadowRoot.rotation = ship.transform.rotation;
        Vector3 hs = ship.transform.lossyScale;
        // the roll squashes the shadow with the hull
        float across = roll != Roll.None ? Mathf.Max(.08f, Mathf.Abs(Mathf.Cos(RollDegrees * Mathf.Deg2Rad))) : 1f;
        shadowRoot.localScale = new Vector3(hs.x * ShadowSize * across, hs.y * ShadowSize, 1f);
        // four copies each at `a` cover like one at ShadowAlpha once they sit on top of each other
        float a = 1f - Mathf.Pow(1f - Mathf.Clamp01(ShadowAlpha), 1f / ShadowCopies);
        float inv = 1f / Mathf.Max(.01f, hs.x * ShadowSize);
        for (int i = 0; i < ShadowCopies; i++)
        {
            var sr = shadows[i];
            sr.sprite = hull.sprite;
            sr.flipX = hull.flipX; sr.flipY = hull.flipY;
            sr.color = new Color(0f, 0f, 0f, a);
            float ox = (i & 1) == 0 ? -1f : 1f, oy = i < 2 ? -1f : 1f;
            sr.transform.localPosition = new Vector3(ox * ShadowSpread * inv, oy * ShadowSpread * inv, 0f);
        }
    }

    static void DropShadow()
    {
        if (shadowRoot != null) BossUtil.Kill(shadowRoot.gameObject);
        shadowRoot = null;
        for (int i = 0; i < shadows.Length; i++) shadows[i] = null;
    }

    public static void Reset()
    {
        EndRoll();
        DropShadow();
        ship = null;
        hull = null;
    }

    public static void ResetCounters() { Rolls = 0; }
}
