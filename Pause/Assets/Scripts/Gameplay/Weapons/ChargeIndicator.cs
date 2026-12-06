using UnityEngine;

// The ultimate's charge indicator, sitting just in front of the hull.
//
// Replaces the old charge bar (PowerReadyIndicator). Each ship gets its own
// animated piece of its weapon -- missiles sliding out of a rack, an eye
// waking up, shuriken blades snapping out, drones flying into formation...
// (WeaponStyleTable, art rendered by Art/Weapons/src~/weapons.py). The
// charge sequence is sixteen key drawings of one parametric picture, so the
// progress reads at a glance.
//
// Timing:
//  * builds steadily with the cooldown, on gameplay time: no progress and no
//    idle motion while the world is frozen;
//  * a pickup that shortens the cooldown makes the drawing catch up quickly
//    (a fast ease through the in-between drawings) instead of snapping;
//  * the last second is the ready tell: a held key pose and a drawn pulse on
//    2s, and three rising ticks; as the gun slides into its firing slot the
//    indicator rides onto its muzzle; the squash drawing holds as
//    anticipation just before it fires;
//  * Fire() calls Release(): stretch / flash / speed-lines drawings, after
//    which it starts again from empty.
// Squash and stretch are drawn into the frames (docs/art-style.md), never
// tweened here.
//
// PULL BACK (ShipPowerController.Manual): the ultimate waits for the pilot, so the indicator says what is held.
//  * a banked charge goes into its pip and the drawing starts building the NEXT charge from empty (user, 1.3.0: "when the
//    yellow diamond fills make the gun filler refill again, don't have it look like it's holding"); only a full bank
//    (both pips gold: nothing more can charge) shows the ready drawing, looping, for as long as it is held (no squash);
//  * two PIPS sit over it, one per charge the bank can hold (UltimateSettings.MaxBank): a held charge is a full gold
//    pip, the charge being built fills its pip in four steps, an empty slot is a dim outline. One glance says 0, 1 or
//    2 charges and how far the next one is. The pips are hard pixels drawn here (no art file), hidden in AUTO.
public class ChargeIndicator : MonoBehaviour
{
    public const float ReadySeconds = 1f;
    public const float AnticipationSeconds = .14f;
    public static float ReleaseSeconds => WeaponArt.Seconds(WeaponArt.ReleaseTicks) - WeaponArt.ReleaseTicks[0] * WeaponArt.Tick;
    public const float WorldSize = .42f;
    const float CatchUp = 9f;     // per second, exponential catch-up after a pickup
    const float MinRate = .02f;   // charge per second, so a tiny gap still closes
    static readonly float[] TickAt = { 1f, .66f, .33f };

    ShipPowerController controller;
    SpriteRenderer hull;
    UltimateGun gun;
    SpriteRenderer view;
    WeaponStyle style;
    int ship;

    float shown, ambient, spin, releaseT;
    bool releasing;
    int nextTick;

    public float Shown => shown;
    public bool Ready { get; private set; }
    public bool Releasing => releasing;
    public int ReleaseCount { get; private set; }
    public int ReadyTellCount { get; private set; }
    public int TicksPlayed { get; private set; }
    public int ChargeFrame { get; private set; }
    public Sprite CurrentSprite => view != null ? view.sprite : null;
    public Transform View => view != null ? view.transform : null;

    public static ChargeIndicator Attach(ShipPowerController owner)
    {
        var indicator = owner.GetComponent<ChargeIndicator>();
        if (indicator == null) indicator = owner.gameObject.AddComponent<ChargeIndicator>();
        indicator.Build(owner);
        return indicator;
    }

    // Charge fraction -> which of the sixteen drawings. Monotonic; the full
    // drawing only once the charge is in its last sixteenth.
    public static int ChargeFrameFor(float progress)
    {
        int n = WeaponArt.ChargeFrames;
        return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * n), 0, n - 1);
    }

    void Build(ShipPowerController owner)
    {
        controller = owner;
        if (view != null) return;
        hull = GetComponent<SpriteRenderer>();
        ship = owner.ShipIndex;
        style = WeaponStyleTable.For(ship);
        var go = new GameObject("~ChargeIndicator", typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        view = go.GetComponent<SpriteRenderer>();
        view.sortingOrder = (hull != null ? hull.sortingOrder : 0) + 4;
        view.sprite = WeaponArt.Charge(ship, 0);
        Place();
        ShipUiSlots.Register(transform, this, () => ShipUiSlots.ChargeIndicatorFootprint(transform, ship),
                             () => ShipUiSlots.DrawnBounds(View));
    }

    void LateUpdate()
    {
        // gameplay time: nothing moves while the world is frozen
        float dt = Time.timeScale > 0f ? Time.deltaTime : 0f;
        Step(dt, dt); // release / free-shot flashes freeze with a pause too
    }

    public void Step(float dt, float unscaledDt)
    {
        if (controller == null || view == null) return;
        if (gun == null) gun = GetComponentInChildren<UltimateGun>();
        float target = controller.Charge01;
        float left = controller.SecondsLeft;

        if (releasing)
        {
            releaseT += unscaledDt;
            if (releaseT >= ReleaseSeconds) releasing = false;
        }

        if (target < shown) shown = target; // a fresh cycle
        if (dt > 0f)
        {
            ambient += dt;
            float gap = target - shown;
            if (gap > 0f)
                shown = Mathf.Min(target, shown + gap * (1f - Mathf.Exp(-CatchUp * dt)) + MinRate * dt);
            spin += style.indicatorSpin * shown * shown * dt;
        }

        int held = controller.Banked;   // (always 0 in AUTO)
        bool ready = !releasing && (left <= ReadySeconds || controller.BankFull);   // (one banked: the next one builds)
        if (ready && !Ready) { ReadyTellCount++; nextTick = 0; }
        Ready = ready;
        if (ready)
        {
            int crossed = -1;
            while (nextTick < TickAt.Length && left <= TickAt[nextTick]) { crossed = nextTick; nextTick++; }
            if (crossed >= 0)
            {
                TicksPlayed++;
                UltimateShotSound.Tick(ship, crossed);
            }
        }

        if (releasing)
        {
            // the release drawings after the squash (which already played
            // as the anticipation)
            int f = WeaponArt.FrameAt(WeaponArt.ReleaseTicks, releaseT + WeaponArt.ReleaseTicks[0] * WeaponArt.Tick, false);
            view.sprite = WeaponArt.Release(ship, Mathf.Clamp(f, 1, WeaponArt.ReleaseFrames - 1));
        }
        else if (ready)
        {
            view.sprite = left <= AnticipationSeconds && !controller.BankFull
                ? WeaponArt.Release(ship, 0) // anticipation: the drawn squash pose
                : WeaponArt.Ready(ship, WeaponArt.FrameAt(WeaponArt.ReadyTicks, ambient, true));
        }
        else
        {
            ChargeFrame = ChargeFrameFor(shown);
            view.sprite = WeaponArt.Charge(ship, ChargeFrame);
        }
        StepFreeFlash(unscaledDt);
        Place();
        StepPips(held, target, unscaledDt);
    }

    // ---- PULL BACK: the bank's pips ----------------------------------------------------------------------------

    public const float PipSize = .5f;        // of the indicator's size
    public const float PipRise = .82f;       // above the indicator's centre, of its size
    public const float PipSpread = .3f;      // each side of its centre, of its size
    public const int PipSteps = 4;           // fill levels of the charge being built (0 empty .. 4 full)
    public const float PipFlashSeconds = .3f;
    static readonly Color PipHeld = TagPalette.Reward;
    static readonly Color PipBuilding = new Color(1f, 1f, 1f, .9f);
    static readonly Color PipEmpty = new Color(1f, 1f, 1f, .55f);

    readonly SpriteRenderer[] pips = new SpriteRenderer[UltimateSettings.MaxBank];
    readonly int[] pipLevels = new int[UltimateSettings.MaxBank];
    float pipFlashT = -1f;
    int pipFlashSlot = -1;

    public bool PipsShown => pips[0] != null && pips[0].enabled;
    public SpriteRenderer Pip(int slot) { return pips[slot]; }
    // Slot `slot`'s fill: PipSteps for a held charge, 0 .. PipSteps - 1 for the one being built, 0 for an empty slot.
    public int PipLevel(int slot) { return pipLevels[slot]; }
    public int BankFlashCount { get; private set; }

    // Pure: the fill level of pip `slot` with `held` charges banked and the next one `charge01` built.
    public static int PipLevelFor(int slot, int held, float charge01)
    {
        if (slot < held) return PipSteps;
        if (slot > held) return 0;
        return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(charge01) * PipSteps), 0, PipSteps - 1);
    }

    // A charge was just banked (ShipPowerController.Bank): its pip blinks, in 24 fps ticks like the atom flashes.
    public void Banked(int held)
    {
        BankFlashCount++;
        pipFlashT = 0f;
        pipFlashSlot = Mathf.Clamp(held - 1, 0, pips.Length - 1);
        nextTick = 0;   // the next charge's three ticks play again as it comes up
    }

    void StepPips(int held, float charge01, float unscaledDt)
    {
        bool on = controller.Manual && view != null;
        if (!on && pips[0] == null) return;
        if (pips[0] == null) BuildPips();
        if (pipFlashT >= 0f)
        {
            pipFlashT += unscaledDt;
            if (pipFlashT >= PipFlashSeconds) pipFlashT = -1f;
        }
        float size = WorldSize * PortalArrival.ShipFactor(transform);
        Vector3 lossy = transform.lossyScale;
        Vector3 at = view.transform.position;
        for (int i = 0; i < pips.Length; i++)
        {
            var p = pips[i];
            if (p.enabled != on) p.enabled = on;
            if (!on) continue;
            int level = PipLevelFor(i, held, charge01);
            pipLevels[i] = level;
            p.sprite = PipSprite(level);
            bool blink = pipFlashT >= 0f && i == pipFlashSlot && Mathf.FloorToInt(pipFlashT * 24f) % 3 == 2;
            p.color = blink ? Color.white : level >= PipSteps ? PipHeld : level > 0 ? PipBuilding : PipEmpty;
            float side = (i - (pips.Length - 1) * .5f) * 2f * PipSpread;
            var t = p.transform;
            t.position = new Vector3(at.x + side * size, at.y + PipRise * size, at.z);
            t.rotation = Quaternion.identity;
            float k = size * PipSize;
            t.localScale = new Vector3(k / Mathf.Max(.0001f, Mathf.Abs(lossy.x)), k / Mathf.Max(.0001f, Mathf.Abs(lossy.y)), 1f);
        }
    }

    void BuildPips()
    {
        for (int i = 0; i < pips.Length; i++)
        {
            var go = new GameObject("~ChargePip" + i, typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            pips[i] = go.GetComponent<SpriteRenderer>();
            pips[i].sortingOrder = view.sortingOrder + 1;
            pips[i].sprite = PipSprite(0);
            pips[i].enabled = false;
        }
    }

    // The pip: a 7 x 7 pixel diamond, ink outline, its inside filled from the bottom up by `level` (0 .. PipSteps).
    // One unit square at scale 1 (pixelsPerUnit = its size), point filtered: hard pixels at any size.
    const int PipPx = 7;
    static readonly int[] PipRows = { 0, 1, 2, 4, 5 };   // inside rows lit at each level (of 5)
    static readonly Sprite[] pipSprites = new Sprite[PipSteps + 1];

    public static Sprite PipSprite(int level)
    {
        level = Mathf.Clamp(level, 0, PipSteps);
        if (pipSprites[level] != null) return pipSprites[level];
        var tex = new Texture2D(PipPx, PipPx, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[PipPx * PipPx];
        Color32 ink = TagPalette.Ink, lit = new Color32(255, 255, 255, 255), dim = new Color32(40, 44, 70, 150);
        int c = PipPx / 2;
        for (int y = 0; y < PipPx; y++)
            for (int x = 0; x < PipPx; x++)
            {
                int d = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                Color32 col = new Color32(0, 0, 0, 0);
                if (d == c) col = ink;
                else if (d < c) col = y - 1 < PipRows[level] ? lit : dim;   // (inside rows are y = 1 .. 5)
                px[y * PipPx + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, PipPx, PipPx), new Vector2(.5f, .5f), PipPx, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        pipSprites[level] = sprite;
        return sprite;
    }

    void Place()
    {
        var t = view.transform;
        // The nose: the top of whatever hull sprite is showing this frame
        // (bounds, not authored offsets, so redrawn hulls still fit). Spinning
        // hulls (Ninja, UFO) use their radius so the indicator never clips.
        float nose = .3f;
        if (hull != null && hull.sprite != null)
        {
            Bounds b = hull.sprite.bounds;
            float sy = Mathf.Abs(transform.lossyScale.y);
            nose = ShipExhaust.UsesWind(ship)
                ? Mathf.Max(b.extents.x, b.extents.y) * Mathf.Max(Mathf.Abs(transform.lossyScale.x), sy)
                : (b.max.y) * sy;
        }
        // the ship still growing out of the portal: the badge grows with it
        float size = WorldSize * PortalArrival.ShipFactor(transform);
        Vector3 rest = transform.position + Vector3.up * (nose + size * .5f);
        Vector3 pos = rest;
        if (gun != null)
            pos = Vector3.Lerp(rest, gun.MuzzlePosition + Vector3.up * size * .3f, gun.Extend01);
        pos.z = transform.position.z - .06f;
        t.position = pos;
        t.rotation = Quaternion.Euler(0f, 0f, -spin);
        Vector3 lossy = transform.lossyScale;
        t.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(lossy.x)),
                                   size / Mathf.Max(.0001f, Mathf.Abs(lossy.y)), 1f);
    }

    // The red atom's free shot (ShipPowerController.FreeShot) went off: a
    // short stepped red flash over whatever drawing is showing. The charge
    // progress is untouched. A violet capacitor atom (ShipPowerController.
    // ReduceWeaponCooldown) gives the same pulse in violet. One flash at a
    // time: a newer one takes over the colour and restarts the clock.
    public const float FreeFlashSeconds = .3f;
    public const float ChargeFlashSeconds = FreeFlashSeconds;
    float freeFlashT = -1f;
    Color flashColour = TagPalette.Reward;
    bool chargeFlash, atomFlash;
    public bool FreeFlashing => freeFlashT >= 0f && !chargeFlash && !atomFlash;
    public bool ChargeFlashing => freeFlashT >= 0f && chargeFlash;
    // A blue or green atom's cut to the charge (ShipPowerController.
    // AtomCharged): the same stepped pulse in that atom's own colour, so the
    // HUD says "that atom fed your weapon".
    public bool AtomFlashing => freeFlashT >= 0f && atomFlash;
    public int AtomFlashCount { get; private set; }
    public Color FlashColour => flashColour;

    public void FlashAtom(Color colour)
    {
        AtomFlashCount++;
        StartFlash(colour, false);
        atomFlash = true;
    }
    public int FreeFlashCount { get; private set; }
    public int ChargeFlashCount { get; private set; }

    public void FlashFree()
    {
        FreeFlashCount++;
        StartFlash(TagPalette.Reward, false);
    }

    public void FlashCharge()
    {
        ChargeFlashCount++;
        StartFlash(AkiraPalette.VioletHi, true);
    }

    void StartFlash(Color colour, bool charge)
    {
        freeFlashT = 0f;
        flashColour = colour;
        chargeFlash = charge;
        atomFlash = false;
        if (view != null) view.color = colour;
    }

    void StepFreeFlash(float unscaledDt)
    {
        if (freeFlashT < 0f || view == null) return;
        freeFlashT += unscaledDt;
        if (freeFlashT >= FreeFlashSeconds) { freeFlashT = -1f; view.color = Color.white; return; }
        // on and off in 24 fps ticks: colour, colour, white, colour, colour, white...
        int tick = Mathf.FloorToInt(freeFlashT * 24f);
        view.color = tick % 3 == 2 ? Color.white : flashColour;
    }

    // The ultimate just went off.
    public void Release()
    {
        releasing = true;
        releaseT = 0f;
        ReleaseCount++;
        shown = 0f;
        Ready = false;
        nextTick = 0;
        if (view != null) view.sprite = WeaponArt.Release(ship, 1);
    }
}
