using System.Collections.Generic;
using UnityEngine;

// THE CELEBRATION AT THE LID BURST (user, 2026-12-22: "more confetti and celebrations and lights, like the player discovered something awesome"):
// a bright flash, a slowly spinning light-burst behind the crate that fades over a second, and a spray of confetti that flutters down under gravity
// (square pixel-art bits, crisp, no blur). Everything is a pure function of the seconds since the burst (seekable: the captures and the tests step it),
// runs on the opening's unscaled clock, uses pooled renderers (nothing is allocated while it plays) and is gone before the opening hands off.
//   ELITE CHEST  a nice burst: 12 rays, 36 bits, one wave
//   BOSS VAULT   bigger: 16 wider rays for longer, 72 bits, a second wave a quarter second later
//   RARE or better reward   +24 golden bits and golds up the rays
// Colours are celebratory (gold, cyan, white, lime, orange, blue): no pink, no red as the main colour, no spiky pink-cored shapes.
public sealed class ChestCelebration
{
    public const float FlashSeconds = .14f, FlashAlpha = .34f;
    public const float Gravity = 3.2f;                 // crate widths per second squared
    static readonly Color[] Palette =
    {
        AkiraPalette.Amber, AkiraPalette.Cyan, AkiraPalette.Bone,
        AkiraPalette.Teal, AkiraPalette.Sodium, AkiraPalette.MagnetBlueHi,
    };
    static readonly Color Gold = AkiraPalette.Amber, RayColour = Color.Lerp(AkiraPalette.Bone, AkiraPalette.Amber, .35f);

    public struct Plan
    {
        public int rays, bits, goldBits;
        public float rayLength, rayWidth, rayFade, waveGap;
        public int waves;
        public float Total(float lifeMax) { return (waves > 1 ? waveGap : 0f) + lifeMax; }
    }
    public static readonly Plan ChestPlan = new Plan { rays = 12, bits = 80, goldBits = 40, rayLength = 1.3f, rayWidth = .05f, rayFade = 1.0f, waves = 1, waveGap = 0f };
    public static readonly Plan VaultPlan = new Plan { rays = 16, bits = 150, goldBits = 40, rayLength = 1.8f, rayWidth = .065f, rayFade = 1.3f, waves = 2, waveGap = .25f };
    public static Plan PlanOf(PickSource source) { return source == PickSource.BossVault ? VaultPlan : ChestPlan; }
    public static int BitsFor(PickSource source, bool rare) { var p = PlanOf(source); return p.bits + (rare ? p.goldBits : 0); }

    // ---- pooled renderers ----
    static readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    static readonly List<SpriteRenderer> all = new List<SpriteRenderer>();
    static Transform host;
    public static int PoolCreated { get; private set; }

    // The pool emptied and its renderers destroyed (a run restarts, or a capture / test rebuilds the scene under a celebration that never
    // released): every celebration begun before is stale and does nothing, and the next one builds fresh renderers.
    static int generation;
    public static void ResetPool()
    {
        generation++;
        pool.Clear();
        for (int i = 0; i < all.Count; i++)
        {
            var sr = all[i];
            if (sr == null) continue;
            if (Application.isPlaying) Object.Destroy(sr.gameObject); else Object.DestroyImmediate(sr.gameObject);
        }
        all.Clear();
    }

    static SpriteRenderer Take(Sprite sprite, int order)
    {
        SpriteRenderer sr;
        if (pool.Count > 0) { sr = pool.Pop(); if (sr == null || sr.gameObject.activeSelf) return Take(sprite, order); }   // (never one renderer in two roles)
        else
        {
            if (host == null) { var h = new GameObject("~ChestCelebration"); h.hideFlags = HideFlags.HideAndDontSave; host = h.transform; }
            var go = new GameObject("bit"); go.transform.SetParent(host, false);
            sr = go.AddComponent<SpriteRenderer>();
            PoolCreated++;
            all.Add(sr);
        }
        sr.sprite = sprite; sr.sortingOrder = order; sr.gameObject.SetActive(true);
        return sr;
    }
    // Back to the pool once: a renderer already inactive was returned by ResetPool (a run restarted under this celebration), so a late Release adds nothing.
    static void Give(SpriteRenderer sr) { if (sr == null || !sr.gameObject.activeSelf) return; sr.enabled = false; sr.gameObject.SetActive(false); pool.Push(sr); }

    // ---- one celebration ----
    readonly int gen = generation;
    readonly Plan plan;
    readonly bool rare;
    readonly Vector3 centre;
    readonly float crate;                  // the crate's drawn width at its peak, world units
    readonly SpriteRenderer[] rays, bits;
    readonly SpriteRenderer flash;
    readonly float[] angle, speed, born, life, spin, size, phase;
    readonly int[] colour;
    readonly Vector2 view;
    readonly Vector3 flashAt;
    readonly float rayFade;

    public int Bits { get { return bits.Length; } }
    public int Rays { get { return rays.Length; } }
    public float LastsFor { get; private set; }   // seconds after the burst until everything is gone

    public static ChestCelebration Begin(PickSource source, bool rare, Vector3 centre, float crateWidth, Vector2 viewSize, float untilHandOff)
    {
        return new ChestCelebration(source, rare, centre, crateWidth, viewSize, untilHandOff);
    }

    ChestCelebration(PickSource source, bool rare, Vector3 centre, float crateWidth, Vector2 viewSize, float untilHandOff)
    {
        plan = PlanOf(source); this.rare = rare; this.centre = centre; crate = crateWidth; view = viewSize;
        var white = DroneChestOpening.WhiteSprite();
        rays = new SpriteRenderer[plan.rays];
        for (int i = 0; i < rays.Length; i++) rays[i] = Take(white, 19);
        int n = plan.bits + (rare ? plan.goldBits : 0);
        bits = new SpriteRenderer[n];
        angle = new float[n]; speed = new float[n]; born = new float[n]; life = new float[n]; spin = new float[n]; size = new float[n]; phase = new float[n]; colour = new int[n];
        float last = 0f;
        float lifeRoom = Mathf.Max(.2f, untilHandOff - .04f);   // the bits hang for most of the opening that is left, then are gone
        for (int i = 0; i < n; i++)
        {
            bits[i] = Take(white, 23);
            bool gold = i >= plan.bits;
            int wave = plan.waves > 1 && i % 2 == 1 ? 1 : 0;
            float h1 = H(i, 1), h2 = H(i, 2), h3 = H(i, 3), h4 = H(i, 4), h5 = H(i, 5);
            angle[i] = Mathf.Lerp(-10f, 190f, h1) * Mathf.Deg2Rad;   // a fan, mostly upward, some out to each side
            speed[i] = Mathf.Lerp(1.3f, 3.5f, h2) * (plan.waves > 1 ? 1.2f : 1f);
            born[i] = wave * plan.waveGap;
            life[i] = Mathf.Max(.3f, lifeRoom - born[i]) * Mathf.Lerp(.78f, 1f, h3);
            spin[i] = Mathf.Lerp(5f, 14f, h4);
            size[i] = Mathf.Lerp(.020f, .045f, h5) * (gold ? 1.15f : 1f);
            phase[i] = h4 * 6.28f;
            colour[i] = gold ? -1 : Mathf.FloorToInt(H(i, 6) * Palette.Length) % Palette.Length;
            last = Mathf.Max(last, born[i] + life[i]);
        }
        // never outlasts the opening: the bits' lives are squeezed to end before the hand-off
        float room = Mathf.Max(.2f, untilHandOff - .04f);
        if (last > room)
        {
            float k = room / last;
            for (int i = 0; i < n; i++) { born[i] *= k; life[i] *= k; }
            last = room;
        }
        flash = Take(white, 24);
        rayFade = Mathf.Min(plan.rayFade, room);   // the light reaches nothing exactly when it is hidden
        LastsFor = Mathf.Min(Mathf.Max(last, rayFade), room);
        var cam = Camera.main;
        flashAt = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, 0f) : new Vector3(centre.x, centre.y, 0f);   // the whole screen flashes, wherever the crate is
        Hide();
    }

    static float H(int i, int salt)
    {
        unchecked { uint h = (uint)(i * 374761393 + salt * 668265263 + 12345); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
    }

    void Hide()
    {
        for (int i = 0; i < rays.Length; i++) rays[i].enabled = false;
        for (int i = 0; i < bits.Length; i++) bits[i].enabled = false;
        flash.enabled = false;
    }

    // The scene `tau` seconds after the burst (< 0: nothing yet).
    public void Step(float tau)
    {
        if (gen != generation) return;
        if (tau < 0f || tau > LastsFor + .05f) { Hide(); return; }
        // the flash
        if (tau < FlashSeconds)
        {
            flash.enabled = true;
            flash.transform.position = flashAt;
            flash.transform.localScale = new Vector3(Mathf.Max(view.x, crate * 6f) * 1.2f, Mathf.Max(view.y, crate * 6f) * 1.2f, 1f);
            flash.color = AkiraPalette.WithAlpha(AkiraPalette.Bone, FlashAlpha * (1f - tau / FlashSeconds));
        }
        else flash.enabled = false;
        // the spinning light behind the crate: soft, fades over rayFade
        float fade = Mathf.Clamp01(1f - tau / rayFade);
        float a = (rare ? .22f : .16f) * fade * Mathf.Min(1f, tau / .05f);
        float spinDeg = 18f * tau + 7f;
        for (int i = 0; i < rays.Length; i++)
        {
            var r = rays[i];
            if (a <= .002f) { r.enabled = false; continue; }
            r.enabled = true;
            float ang = (360f * i / rays.Length + spinDeg + (i % 2 == 0 ? 0f : 4f));
            float len = crate * plan.rayLength * (i % 2 == 0 ? 1f : .66f) * Mathf.Min(1f, .35f + tau * 4f);
            float wid = crate * plan.rayWidth * (i % 2 == 0 ? 1f : .7f);
            var t = r.transform;
            float rad = ang * Mathf.Deg2Rad;
            t.position = new Vector3(centre.x + Mathf.Cos(rad) * len * .5f, centre.y + Mathf.Sin(rad) * len * .5f, 0f);
            t.rotation = Quaternion.Euler(0f, 0f, ang);
            t.localScale = new Vector3(len, wid, 1f);
            var c = rare ? Color.Lerp(RayColour, Gold, .6f) : RayColour; c.a = a * (i % 2 == 0 ? 1f : .7f);
            r.color = c;
        }
        // the confetti: out, up, then down with gravity, flipping like paper
        for (int i = 0; i < bits.Length; i++)
        {
            float s = tau - born[i];
            var b = bits[i];
            if (s < 0f || s > life[i]) { b.enabled = false; continue; }
            b.enabled = true;
            float vx = Mathf.Cos(angle[i]) * speed[i], vy = Mathf.Sin(angle[i]) * speed[i];
            float x = vx * s, y = vy * s - .5f * Gravity * s * s;
            var t = b.transform;
            t.position = new Vector3(centre.x + x * crate, centre.y + y * crate, 0f);
            float flip = Mathf.Cos(phase[i] + spin[i] * s);
            t.rotation = Quaternion.Euler(0f, 0f, 45f * Mathf.Floor(spin[i] * s * .4f));
            float sz = size[i] * crate;
            t.localScale = new Vector3(sz * (.25f + .75f * Mathf.Abs(flip)), sz, 1f);
            var c = colour[i] < 0 ? Color.Lerp(Gold, AkiraPalette.Bone, .35f * (.5f + .5f * flip)) : Palette[colour[i]];
            float k = s / life[i];
            c.a = k < .65f ? 1f : Mathf.Clamp01((1f - k) / .35f);
            b.color = c;
        }
    }

    public void Release()
    {
        if (gen != generation) return;
        for (int i = 0; i < rays.Length; i++) Give(rays[i]);
        for (int i = 0; i < bits.Length; i++) Give(bits[i]);
        Give(flash);
    }
}
