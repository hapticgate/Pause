using UnityEngine;

// The pull-back trigger, seen (user, 2026-12-08: "build an effect that shows when an ultimate was triggered via pull
// mechanic", for every ship; then: "when a firing happens the armed ammo comes into position and then gets triggered").
// Played by WingAmmo.Launch the instant a pull spends a banked charge, so the pull, the munition and the ship's own
// attack read as one cause and effect:
//
//   0.00 s  CHAMBER: the munition leaves its wing and slides (ease-out, growing a little) into the firing slot ahead of
//           the nose, sparks of the weapon's own trail behind it; the first haptic pulse (Light).
//   0.12 s  LOCK (ShipPowerController.ChamberSeconds, when the ultimate itself fires): two ticks of white silhouette, and
//           round the ship the weapon's flash star (two ticks white, then its energy colour), a shockwave ring in that
//           colour opening to RingWorld, SpeedLines hard white streaks bursting outward, a camera kick, the second
//           haptic pulse (Medium) and the ultimate's name popping at the ship ("COMET DIVE!") in its energy colour.
//   then    the munition streaks up from the slot (accelerating, LaunchSeconds) on its sparks and bursts in the weapon's
//           muzzle flash (WeaponArt.Muzzle).
//
// Everything is the ship's own colour and art, so each ship's trigger looks like that ship. Reduce motion
// (HitFeedback.Enabled off): no kick and no speed lines; the rest stays so the trigger still reads. Gameplay time:
// it holds while the world is frozen. All renderers are built once with the ship; nothing allocates per frame.
public class UltimateTriggerFx
{
    public static float ChamberSeconds => ShipPowerController.ChamberSeconds;
    public const float ChamberGrow = .3f;           // the munition grows to 1 + this as it locks
    public const float LaunchSeconds = .24f;
    public const float LaunchAccel = 44f;           // world units / s^2 up the screen
    public const float LaunchStartSpeed = 1.5f;
    public const float RingSeconds = .34f, RingFrom = .5f, RingWorld = 3.4f;
    public const float FlashSeconds = .2f, FlashWorld = 2.2f;
    public const int SpeedLines = 12;
    public const float LineSeconds = .22f, LineFrom = .45f, LineTo = 2.6f, LineLength = .55f;
    public const float KickAmount = .09f;
    public const int TrailCount = 8;
    public const float TrailEvery = .022f, TrailSeconds = .2f;
    public const int Order = 75;                    // over the attack shots (72)

    readonly int ship;
    readonly Color energy;
    readonly SpriteRenderer munition, burst, flash, ring;
    readonly SpriteRenderer[] lines = new SpriteRenderer[SpeedLines];
    readonly SpriteRenderer[] trail = new SpriteRenderer[TrailCount];
    readonly float[] trailAge = new float[TrailCount];
    Transform owner;

    float t = -1f;                 // seconds since the trigger, < 0 idle
    Vector3 fromOffset, slotOffset, centre;   // the wing mount and the firing slot, relative to the ship (it flies on)
    float cell, nextTrail;
    int trailNext;
    bool locked;
    string word;

    public bool Playing => t >= 0f;
    public int Plays { get; private set; }
    public SpriteRenderer Munition => munition;
    public SpriteRenderer Ring => ring;
    public SpriteRenderer Line(int i) { return lines[i]; }
    public string LastWord { get; private set; }
    public bool Locked => locked;

    UltimateTriggerFx(Transform ownerShip, int shipId)
    {
        owner = ownerShip;
        ship = shipId;
        energy = WeaponStyleTable.For(ship).energy;
        var root = new GameObject("~UltimateTriggerFx").transform;
        root.SetParent(ownerShip, false);
        munition = Renderer(root, "Munition", Order + 2);
        burst = Renderer(root, "Burst", Order + 3);
        flash = Renderer(root, "Flash", Order);
        ring = Renderer(root, "Ring", Order + 1);
        for (int i = 0; i < SpeedLines; i++) { lines[i] = Renderer(root, "Line" + i, Order); lines[i].sprite = LineSprite(); }
        for (int i = 0; i < TrailCount; i++) { trail[i] = Renderer(root, "Trail" + i, Order + 1); trailAge[i] = -1f; }
    }

    public static UltimateTriggerFx Build(Transform ownerShip, int shipId) { return new UltimateTriggerFx(ownerShip, shipId); }

    static SpriteRenderer Renderer(Transform parent, string name, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<SpriteRenderer>();
        r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    // Pure: how far up the munition has come `s` seconds after launch.
    public static float LaunchRise(float s)
    {
        s = Mathf.Clamp(s, 0f, LaunchSeconds);
        return LaunchStartSpeed * s + .5f * LaunchAccel * s * s;
    }

    // Pure: how far along its slide from the wing to the firing slot the munition is `s` seconds after the pull (0 .. 1).
    public static float ChamberAt(float s)
    {
        float k = Mathf.Clamp01(s / Mathf.Max(.0001f, ChamberSeconds));
        return 1f - (1f - k) * (1f - k);
    }

    // Pure: the ring's world diameter `s` seconds in (ease-out), and its alpha in four hard steps.
    public static float RingSize(float s)
    {
        float k = Mathf.Clamp01(s / RingSeconds);
        return Mathf.Lerp(RingFrom, RingWorld, 1f - (1f - k) * (1f - k));
    }

    public static float StepAlpha(float s, float seconds)
    {
        float k = Mathf.Clamp01(s / seconds);
        return k >= 1f ? 0f : 1f - Mathf.Floor(k * 4f) / 4f;
    }

    public void Play(Vector3 mount, Vector3 firingSlot, float cellWorld, string attackName)
    {
        Plays++;
        t = 0f;
        centre = owner.position;
        fromOffset = mount - centre;
        slotOffset = firingSlot - centre;
        cell = cellWorld;
        nextTrail = 0f;
        locked = false;
        word = string.IsNullOrEmpty(attackName) ? null : attackName + "!";
        for (int i = 0; i < TrailCount; i++) trailAge[i] = -1f;
        // the pull, felt: a slight pulse the instant the pilot fires it, then a firmer one at the lock -- a double buzz (user,
        // 2026-12-08: "I like buzz twice")
        Haptics.Play(Haptics.Pulse.Light);
        Step(0f);
    }

    // The munition is in its slot and the ultimate fires: the burst round the ship.
    void Lock()
    {
        locked = true;
        if (HitFeedback.Enabled) CameraKick.Kick(KickAmount);
        Haptics.Play(Haptics.Pulse.Medium);   // the second buzz: it fires
        LastWord = word;
        var hud = ScoreHud.Current;
        if (hud != null && LastWord != null) hud.ShowWord(LastWord, centre + Vector3.up * 1.4f, energy, 30);
    }

    public void Step(float dt)
    {
        if (t < 0f) return;
        t += dt;
        float c = ChamberSeconds;
        float end = c + Mathf.Max(LaunchSeconds + Seconds(WeaponArt.MuzzleTicks), Mathf.Max(RingSeconds, LineSeconds)) + TrailSeconds;
        if (t >= end) { Stop(); return; }
        centre = owner.position;   // all of it stays with the ship as it flies on
        Vector3 slot = centre + slotOffset;
        if (!locked && t >= c) Lock();
        float u = t - c;           // seconds since the lock (< 0: still chambering)

        // the munition: sliding into its slot, then streaking up from it, its sparks behind it
        bool flying = u < LaunchSeconds;
        munition.enabled = flying;
        Vector3 at = u < 0f ? Vector3.Lerp(centre + fromOffset, slot, ChamberAt(t)) : slot + Vector3.up * LaunchRise(u);
        if (flying)
        {
            bool white = u >= 0f && u < 2f * WeaponArt.Tick;
            munition.sprite = WingAmmoArt.Get(ship, white ? WingAmmoArt.White : WingAmmoArt.Loaded);
            Put(munition.transform, at, cell * (1f + ChamberGrow * ChamberAt(t)));
            nextTrail -= dt;
            if (nextTrail <= 0f)
            {
                nextTrail = TrailEvery;
                int k = trailNext++ % TrailCount;
                trailAge[k] = 0f;
                trail[k].sprite = WeaponArt.Trail(ship, k % WeaponArt.TrailFrames);
                Put(trail[k].transform, at + Vector3.down * cell * .35f, cell * .8f);
            }
        }
        for (int i = 0; i < TrailCount; i++)
        {
            if (trailAge[i] < 0f) { if (trail[i].enabled) trail[i].enabled = false; continue; }
            trailAge[i] += dt;
            bool live = trailAge[i] < TrailSeconds && trail[i].sprite != null;
            trail[i].enabled = live;
            if (!live) { trailAge[i] = -1f; continue; }
            trail[i].color = new Color(energy.r, energy.g, energy.b, StepAlpha(trailAge[i], TrailSeconds));
        }

        // its burst above the nose once it has gone
        float b = u - LaunchSeconds;
        int mf = b < 0f ? -1 : WeaponArt.FrameAt(WeaponArt.MuzzleTicks, b, false);
        burst.enabled = mf >= 0 && mf < WeaponArt.MuzzleFrames;
        if (burst.enabled)
        {
            burst.sprite = WeaponArt.Muzzle(ship, mf);
            Put(burst.transform, slot + Vector3.up * LaunchRise(LaunchSeconds), cell * 2.4f);
        }

        // round the ship, from the lock: flash star, ring, speed lines
        flash.enabled = u >= 0f && u < FlashSeconds;
        if (flash.enabled)
        {
            flash.sprite = WeaponArt.ExplosionFlash(u < 2f * WeaponArt.Tick ? 0 : 1);
            flash.color = u < 2f * WeaponArt.Tick ? Color.white : new Color(energy.r, energy.g, energy.b, StepAlpha(u, FlashSeconds));
            Put(flash.transform, centre, FlashWorld);
        }
        ring.enabled = u >= 0f && u < RingSeconds;
        if (ring.enabled)
        {
            ring.sprite = WeaponArt.ExplosionRing();
            ring.color = new Color(energy.r, energy.g, energy.b, StepAlpha(u, RingSeconds));
            Put(ring.transform, centre, RingSize(u));
        }
        bool showLines = HitFeedback.Enabled && u >= 0f && u < LineSeconds;
        float lk = Mathf.Clamp01(u / LineSeconds);
        float reach = Mathf.Lerp(LineFrom, LineTo, 1f - (1f - lk) * (1f - lk));
        for (int i = 0; i < SpeedLines; i++)
        {
            var r = lines[i];
            r.enabled = showLines;
            if (!showLines) continue;
            float deg = i * 360f / SpeedLines + 15f;   // off the axes, so no line runs straight up the attack
            Vector3 dir = Quaternion.Euler(0f, 0f, deg) * Vector3.up;
            var tr = r.transform;
            tr.position = centre + dir * reach;
            tr.rotation = Quaternion.Euler(0f, 0f, deg);
            SetWorldScale(tr, new Vector3(.06f, LineLength * (1f - lk * .6f), 1f));
            r.color = new Color(1f, 1f, 1f, StepAlpha(u, LineSeconds));
        }
    }

    public void Stop()
    {
        t = -1f;
        locked = false;
        munition.enabled = burst.enabled = flash.enabled = ring.enabled = false;
        for (int i = 0; i < SpeedLines; i++) lines[i].enabled = false;
        for (int i = 0; i < TrailCount; i++) { trail[i].enabled = false; trailAge[i] = -1f; }
    }

    static float Seconds(int[] ticks) { return WeaponArt.Seconds(ticks); }

    static void Put(Transform tr, Vector3 at, float worldSize)
    {
        tr.position = at;
        tr.rotation = Quaternion.identity;
        SetWorldScale(tr, new Vector3(worldSize, worldSize, 1f));
    }

    static void SetWorldScale(Transform tr, Vector3 world)
    {
        Vector3 p = tr.parent != null ? tr.parent.lossyScale : Vector3.one;
        tr.localScale = new Vector3(world.x / Mathf.Max(.0001f, Mathf.Abs(p.x)), world.y / Mathf.Max(.0001f, Mathf.Abs(p.y)), 1f);
    }

    // a 1 x 1 white pixel (one unit at scale 1): a speed line is it stretched
    static Sprite line;
    static Sprite LineSprite()
    {
        if (line != null) return line;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply(false, true);
        line = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f, 0, SpriteMeshType.FullRect);
        line.hideFlags = HideFlags.HideAndDontSave;
        return line;
    }
}
