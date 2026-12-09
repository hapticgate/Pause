using UnityEngine;

// PULL BACK: the banked ultimates, loaded on the ship's wings (user, 2026-12-08: the two yellow diamonds over the
// indicator "seem to not be a good enough indicator that it's ready"; the ultimates should be "a loaded something under
// each ship's wings, clear as day that they are ready and able to shoot", for every ship; then, seeing them: "have the
// weapons hover in front of the wings so it can be visible", and the loader at the nose gone).
//
// One munition per bank slot (UltimateSettings.MaxBank, 2): slot 0 ahead of the LEFT wing, slot 1 ahead of the RIGHT,
// hovering just clear of the wing's leading edge (WingHardpoints, measured off each hull) with a slow HoverPixels bob. Each ship carries its own ultimate's ammunition (WingAmmoArt: Neon
// Comet's comet canister, Gold Warden's missile, Ninja's shuriken clip, Paragon's warhead ...), drawn at the hull's own
// pixel density.
//
//   LOADED   (a held charge) the munition, its glow ring breathing in the weapon's energy colour (four hard levels) and a
//            white glint stepping down its body every GlintEvery seconds. It arrives with a pop: two ticks of white
//            silhouette and a scale punch, so the moment a charge banks reads even mid-dodge.
//   FILLING  (the charge being built) the ghost filling from the bottom up in Steps steps, no glow.
//   EMPTY    (a slot with nothing coming yet) the ghost, faint.
//
// A pull (ShipPowerController.TryPullFire) LAUNCHES the slot it spends (the outer one: the right wing when both are held):
// the munition slides into the firing slot ahead of the nose, locks there with a white flash -- the ultimate fires at
// that moment (ShipPowerController.ChamberSeconds) -- and streaks up on a trail of the weapon's own sparks into its
// muzzle burst, with the trigger effect around the ship (UltimateTriggerFx). Pickup flashes (red atom, capacitor) that
// the hidden nose indicator used to show play on the munitions (Flash). Nothing here in AUTO:
// the ultimate fires itself there and nothing is ever held.
//
// Gameplay time throughout: everything holds while the world is frozen. Built once; nothing allocates per frame.
public class WingAmmo : MonoBehaviour
{
    public const int Steps = 4;                     // fill levels of the slot being built (0 empty .. 4 loaded)
    public const float PopSeconds = .22f;           // the load-in punch
    public const float PopScale = .45f;             // ... from 1 + this
    public const float GlintEvery = 1.1f;           // seconds between glints on a loaded munition
    public const float GlowStep = .18f;             // seconds a glow level holds
    static readonly float[] GlowLevels = { 1f, .7f, .45f, .7f };
    public const float EmptyAlpha = .45f, FillingAlpha = .85f;
    public const float FallbackCellWorld = .42f;    // a hull with no sprite (tests): a cell's world size
    public const float HoverPixels = 1.5f;          // the hover bob, hull pixels up and down (both wings together)
    public const float HoverSeconds = 1.6f;         // ... one bob
    public const float FlashSeconds = ChargeIndicator.FreeFlashSeconds;

    ShipPowerController controller;
    SpriteRenderer hull;
    int ship;
    Color energy = Color.white;

    readonly SpriteRenderer[] ammo = new SpriteRenderer[UltimateSettings.MaxBank];
    readonly SpriteRenderer[] glow = new SpriteRenderer[UltimateSettings.MaxBank];
    readonly int[] levels = new int[UltimateSettings.MaxBank];
    readonly float[] popT = { -1f, -1f };
    float clock;
    float flashT = -1f;
    Color flashColour = Color.white;
    UltimateTriggerFx fx;

    public int Ship => ship;
    public bool Shown => ammo[0] != null && ammo[0].enabled;
    public SpriteRenderer Ammo(int slot) { return ammo[slot]; }
    public SpriteRenderer GlowRing(int slot) { return glow[slot]; }
    // slot `slot`'s fill: Steps for a held charge, 0 .. Steps - 1 for the one being built, 0 for an empty slot
    public int Level(int slot) { return levels[slot]; }
    public bool Loaded(int slot) { return levels[slot] >= Steps; }
    public int LoadPops { get; private set; }
    public int Launches { get; private set; }
    public UltimateTriggerFx Fx => fx;
    public int Flashes { get; private set; }

    public static WingAmmo Attach(ShipPowerController owner)
    {
        var w = owner.GetComponent<WingAmmo>();
        if (w == null) w = owner.gameObject.AddComponent<WingAmmo>();
        w.Build(owner);
        return w;
    }

    // Pure: the fill level of slot `slot` with `held` charges banked and the next one `charge01` built.
    public static int LevelFor(int slot, int held, float charge01)
    {
        if (slot < held) return Steps;
        if (slot > held) return 0;
        return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(charge01) * Steps), 0, Steps - 1);
    }

    // Pure: the slot a pull spends with `held` charges banked (the outermost loaded one), -1 with none.
    public static int LaunchSlot(int held)
    {
        return held <= 0 ? -1 : Mathf.Min(held, UltimateSettings.MaxBank) - 1;
    }

    // Pure: the glow ring's alpha `t` seconds into a loaded slot's loop (hard levels, no fade).
    public static float GlowAlpha(float t)
    {
        int i = Mathf.FloorToInt(Mathf.Repeat(t, GlowStep * GlowLevels.Length) / GlowStep);
        return GlowLevels[Mathf.Clamp(i, 0, GlowLevels.Length - 1)];
    }

    // Pure: the glint drawing `t` seconds into the loop (-1: none showing), on 2s.
    public static int GlintFrameAt(float t)
    {
        float into = Mathf.Repeat(t, GlintEvery);
        int f = Mathf.FloorToInt(into / (2f * WeaponArt.Tick));
        return f < WingAmmoArt.GlintFrames ? f : -1;
    }

    // Pure: the hover bob `t` seconds in, hull pixels (a stepped sine: whole pixels only, like the art).
    public static float HoverAt(float t)
    {
        return Mathf.Round(Mathf.Sin(Mathf.Repeat(t, HoverSeconds) / HoverSeconds * 2f * Mathf.PI) * HoverPixels);
    }

    // Pure: the load-in punch's scale `t` seconds after a charge banked.
    public static float PopScaleAt(float t)
    {
        if (t < 0f || t >= PopSeconds) return 1f;
        float k = 1f - t / PopSeconds;
        return 1f + PopScale * k * k;
    }

    void Build(ShipPowerController owner)
    {
        controller = owner;
        if (ammo[0] != null) return;
        hull = GetComponent<SpriteRenderer>();
        ship = owner.ShipIndex;
        energy = WeaponStyleTable.For(ship).energy;
        int order = (hull != null ? hull.sortingOrder : 0) + 2;
        for (int i = 0; i < ammo.Length; i++)
        {
            glow[i] = NewRenderer("~WingGlow" + i, order);
            ammo[i] = NewRenderer("~WingAmmo" + i, order + 1);
            glow[i].color = energy;
        }
        fx = UltimateTriggerFx.Build(transform, ship);
    }

    SpriteRenderer NewRenderer(string name, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<SpriteRenderer>();
        r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    void LateUpdate()
    {
        float dt = Time.timeScale > 0f ? Time.deltaTime : 0f;
        Step(dt);
    }

    public void Step(float dt)
    {
        if (controller == null || ammo[0] == null) return;
        clock += dt;
        for (int i = 0; i < popT.Length; i++)
            if (popT[i] >= 0f) { popT[i] += dt; if (popT[i] >= PopSeconds) popT[i] = -1f; }
        if (flashT >= 0f) { flashT += dt; if (flashT >= FlashSeconds) flashT = -1f; }
        // a pickup flash: on and off in 24 fps ticks, as the indicator flashed (colour, colour, white ...)
        Color tint = flashT >= 0f && Mathf.FloorToInt(flashT * 24f) % 3 != 2 ? flashColour : Color.white;

        bool on = controller.Manual && !buttonClicks.playerDied && (hull == null || hull.enabled);
        int held = controller.Banked;
        float charge = controller.Charge01;
        for (int i = 0; i < ammo.Length; i++)
        {
            var a = ammo[i];
            var g = glow[i];
            if (a.enabled != on) a.enabled = on;
            if (!on) { if (g.enabled) g.enabled = false; continue; }

            int level = LevelFor(i, held, charge);
            levels[i] = level;
            bool loaded = level >= Steps;
            bool popping = popT[i] >= 0f;
            Sprite s;
            if (popping && popT[i] < 2f * WeaponArt.Tick) s = WingAmmoArt.Get(ship, WingAmmoArt.White);
            else if (loaded)
            {
                // each wing glints on its own beat (the right a half loop behind), so the pair never blinks as one
                int glint = GlintFrameAt(clock - i * GlintEvery * .5f);
                s = glint >= 0 ? WingAmmoArt.Get(ship, WingAmmoArt.GlintAt + glint) : WingAmmoArt.Get(ship, WingAmmoArt.Loaded);
            }
            else s = WingAmmoArt.ForLevel(ship, level);
            a.sprite = s;
            a.color = new Color(tint.r, tint.g, tint.b, loaded ? 1f : level > 0 ? FillingAlpha : EmptyAlpha);

            bool glowing = loaded && s != null;
            if (g.enabled != glowing) g.enabled = glowing;
            if (glowing)
            {
                g.sprite = WingAmmoArt.Get(ship, WingAmmoArt.Glow);
                g.color = new Color(energy.r, energy.g, energy.b, GlowAlpha(clock));
            }
            Place(i, PopScaleAt(popT[i]));
        }
        if (fx != null) fx.Step(dt);
    }

    // The slot's world position and the world size of one art cell.
    public Vector3 MountWorld(int side)
    {
        Vector2 local = hull != null && hull.sprite != null
            ? WingHardpoints.ToLocal(hull.sprite, ship, side)
            : new Vector2((side == WingHardpoints.Right ? 1f : -1f) * .3f, -.1f);
        Vector3 s = transform.lossyScale;
        if (hull != null && hull.sprite != null) local.y += HoverAt(clock) / hull.sprite.pixelsPerUnit;
        // the mount follows the hull's frame but not a spinning hull's rotation (Ninja, UFO): it stays level beside it
        return transform.position + new Vector3(local.x * Mathf.Abs(s.x), local.y * Mathf.Abs(s.y), -.05f);
    }

    // Where a pulled munition locks before it fires: the firing slot ahead of the nose (the hidden charge indicator's
    // place, which follows the gun drone out).
    public Vector3 FiringSlot()
    {
        var ind = controller != null ? controller.Indicator : null;
        if (ind != null && ind.View != null) return ind.View.position;
        return transform.position + Vector3.up * .6f * Mathf.Abs(transform.lossyScale.y);
    }

    // ChargeIndicator.StartFlash in PULL BACK: a pickup's flash, on the munitions.
    public void Flash(Color colour)
    {
        flashT = 0f;
        flashColour = colour;
        Flashes++;
    }

    public float CellWorld
    {
        get
        {
            float k = Mathf.Abs(transform.lossyScale.y);
            if (hull == null || hull.sprite == null) return FallbackCellWorld * Mathf.Max(k, .0001f);
            return WingAmmoArt.Cell / hull.sprite.pixelsPerUnit * k;
        }
    }

    void Place(int i, float punch)
    {
        Vector3 at = MountWorld(i);
        float size = CellWorld * punch;
        Vector3 lossy = transform.lossyScale;
        var scale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(lossy.x)), size / Mathf.Max(.0001f, Mathf.Abs(lossy.y)), 1f);
        Put(ammo[i].transform, at, scale);
        Put(glow[i].transform, at + Vector3.forward * .001f, scale);
    }

    static void Put(Transform t, Vector3 at, Vector3 scale)
    {
        t.position = at;
        t.rotation = Quaternion.identity;
        t.localScale = scale;
    }

    // ShipPowerController.Bank: charge `held` just banked -- its slot pops in.
    public void Banked(int held)
    {
        int slot = Mathf.Clamp(held - 1, 0, ammo.Length - 1);
        popT[slot] = 0f;
        LoadPops++;
    }

    // ShipPowerController.TryPullFire, BEFORE the bank is spent: `held` charges were banked; the outer one leaves.
    public void Launch(int held, string attackName)
    {
        int slot = LaunchSlot(held);
        if (slot < 0) return;
        Launches++;
        popT[slot] = -1f;
        if (fx != null) fx.Play(MountWorld(slot), FiringSlot(), CellWorld, attackName);
    }
}
