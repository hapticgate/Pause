using System.Collections.Generic;
using UnityEngine;

// EliteShip, continued from EliteShip.cs (drawing: flipbook, lights, procedural tell / action / hit, engines).

public partial class EliteShip
{
    // ---- drawing ---------------------------------------------------------------

    void Animate(float dt)
    {
        if (frames == null) return;
        var c = Def.cells;
        int frame;
        lightCell = -1;     // (the drawn parked / lift-off strips carry their own light)
        if (State == EliteState.Parked)
        {
            if (parkedFrames != null) { SetSprite(parkedFrames[Mathf.FloorToInt(stateTime / (4f * EliteArt.Tick)) % parkedFrames.Length]); CurrentFrame = 0; MountNozzles(-1); return; }
            // the launch tell: the lit cell blinks with the engine lights
            frame = c.parkedIdle >= 0 && ParkedLightsOn ? c.parkedIdle : c.Parked;
        }
        else if (State == EliteState.LiftOff && liftFrames != null)
        {
            int f = Mathf.Min(liftFrames.Length - 1, Mathf.FloorToInt(glide.Clock / LiftSeconds * liftFrames.Length));
            SetSprite(liftFrames[f]);
            CurrentFrame = 0;
            MountNozzles(-1);
            return;
        }
        else if (State == EliteState.LiftOff && c.liftoff >= 0)
            frame = glide.Clock < LiftSeconds * LiftCellShare ? c.liftoff : FlightFrame(dt);
        else if (hitFlash > 0f && c.hit >= 0) frame = c.hit;
        else if (State == EliteState.Attack && attackPhase == 0 && c.tell >= 0) frame = c.tell;
        else if (State == EliteState.Attack && attackPhase == 1 && c.action >= 0) frame = c.action;
        else frame = AnimAttackFrame(dt);
        if (frame < 0) frame = FlightFrame(dt);
        CurrentFrame = frame;
        SetSprite(frames[Mathf.Min(frame, frames.Length - 1)]);
        MountNozzles(frame);
        // the lights wear the hull's cell, the damaged one and the burn cycle included; parked they are off until the pilot lights
        // blink on in the launch tell (the pilot-light cell)
        lightCell = State != EliteState.Parked || (c.parkedIdle >= 0 && frame == c.parkedIdle) ? frame : -1;
    }

    // Hold ticks (24 fps) of the many-frame animation's drawings (EliteCells.animFlight ..: the review GIFs' numbers).
    public const int AnimFlightTicks = 2, AnimTellTicks = 3;
    public static readonly int[] AnimActionTicks = { 1, 2, 2 };
    public static readonly int[] AnimRecoilTicks = { 2, 3, 3 };

    // The anim's attack drawing (tell by the tell's progress, action from its start, the recoil once after), -1: none (the flight
    // frame). A damaged hull keeps its burn loop, so it plays none of it.
    int AnimAttackFrame(float dt)
    {
        var c = Def.cells;
        bool acting = State == EliteState.Attack && attackPhase == 1;
        if (!c.HasAnim || Damaged) { animActing = false; animRecoilT = -1f; return -1; }
        if (acting && !animActing) animActionT = 0f;
        else if (acting) animActionT += dt;
        if (animActing && !acting && c.HasAnimRecoil) animRecoilT = 0f;
        animActing = acting;
        if (State == EliteState.Attack && attackPhase == 0 && c.HasAnimTell)
        {
            animRecoilT = -1f;
            int n = c.animTell.Length;
            float k = attackClock / Mathf.Max(.05f, Attack.TellSeconds);
            if (k < 1f) return c.animTell[Mathf.Min(n - 1, Mathf.FloorToInt(k * n))];
            // held past its tell: the last two tremble
            int tick = Mathf.FloorToInt((attackClock - Attack.TellSeconds) / (AnimTellTicks * EliteArt.Tick));
            return c.animTell[Mathf.Max(0, n - 2 + tick % 2)];
        }
        if (acting && c.HasAnimAction)
        {
            int i = TickStep(animActionT, AnimActionTicks);
            return c.animAction[Mathf.Min(i, c.animAction.Length - 1)];
        }
        if (animRecoilT >= 0f && State != EliteState.Attack)
        {
            int i = TickStep(animRecoilT, AnimRecoilTicks);
            animRecoilT += dt;
            if (i < c.animRecoil.Length) return c.animRecoil[i];
            animRecoilT = -1f;
        }
        return -1;
    }

    static int TickStep(float t, int[] ticks)
    {
        float acc = 0f;
        for (int i = 0; i < ticks.Length; i++)
        {
            acc += ticks[i] * EliteArt.Tick;
            if (t < acc - 1e-5f) return i;
        }
        return ticks.Length;
    }

    // ---- the hull's lights (an optional <key>_lights strip: same cells as the hull, drawn additively over it) ----

    // One shared additive material (the backdrop's additive sprite shader: texture x vertex colour x its alpha added on the hull).
    static Material lightsMat;
    public const string LightsShader = "BackdropShaders/BackdropAdditive";
    public static Material LightsMaterial
    {
        get
        {
            if (lightsMat != null) return lightsMat;
            var shader = Resources.Load<Shader>(LightsShader);
            if (shader == null) return null;
            lightsMat = new Material(shader) { name = "EliteLights", hideFlags = HideFlags.DontSave };
            return lightsMat;
        }
    }

    // A damaged hull wears ONE held drawing, so its lights stutter instead: this brightness (x the lights' own alpha) steps every
    // DamagedLightTicks 24 fps ticks through an irregular pattern (never fully out).
    public static readonly float[] DamagedLightFlicker = { 1f, 1f, .35f, 1f, .15f, .15f, 1f, .6f, 1f, 1f, .2f, .8f };
    public const int DamagedLightTicks = 2;

    public bool HasLights => lights != null;
    public SpriteRenderer Lights => lights;
    // The hull cell the lights show (-1: dark: parked engines-off, or docked).
    public int LightCell => lights != null && lights.enabled ? lightCell : -1;

    // Every state draws them (they keep going while damaged, hiding and retreating); they are as visible as the hull is (docked: not).
    void RenderLights()
    {
        if (lights == null) return;
        bool on = lightCell >= 0 && hull.color.a > .01f && hull.enabled;
        lights.enabled = on;
        if (!on) return;
        var s = lightFrames[Mathf.Min(lightCell, lightFrames.Length - 1)];
        if (lights.sprite != s) lights.sprite = s;
        Color c = hull.color;
        if (Damaged) c.a *= DamagedLightFlicker[Mathf.FloorToInt(exhaustClock * 24f / DamagedLightTicks) % DamagedLightFlicker.Length];
        lights.color = c;
    }

    // The share of the lift-off drawn with the lift-off cell (then flight).
    public const float LiftCellShare = .6f;

    // The flying drawing: the flight loop, a bank cell while it slides
    // sideways (by its sideways speed, with a little hysteresis), the
    // damaged cell for good once it has lost a heart.
    int FlightFrame(float dt)
    {
        var c = Def.cells;
        if (Damaged)
        {
            // the damaged burn loop: every engine's flames drawn weak and ragged on the damaged hull (no loop: the one held cell)
            if (!c.HasDamagedLoop) return c.damaged;
            int dn = c.damagedLoop.Length;
            damagedHold -= dt;
            if (damagedHold <= 0f)
            {
                damagedStep = (damagedStep + 1) % dn;
                float hold = EliteArt.DamagedTicks[damagedStep % EliteArt.DamagedTicks.Length] * EliteArt.Tick;
                damagedHold += hold;
                if (damagedHold <= 0f) damagedHold = hold;
            }
            return c.damagedLoop[damagedStep % dn];
        }
        if (c.Banks)
        {
            float side = velocity.x / Mathf.Max(.1f, Def.speed);
            int was = bankCell;
            if (bankCell == 0 && Mathf.Abs(side) > BankEnter) bankCell = side < 0f ? -1 : 1;
            else if (bankCell != 0 && (Mathf.Abs(side) < BankExit || Mathf.Sign(side) != bankCell)) bankCell = 0;
            if (bankCell != 0)
            {
                int[] loop = c.BankLoop(bankCell);
                // (a fresh bank starts on its first drawing; an animated bank keeps its plumes burning at the flight loop's rhythm)
                if (bankCell != was) { bankStep = 0; bankHold = EliteArt.IdleTicks[0] * EliteArt.Tick; }
                else if (loop.Length > 1)
                {
                    bankHold -= dt;
                    if (bankHold <= 0f)
                    {
                        bankStep = (bankStep + 1) % loop.Length;
                        float hold = EliteArt.IdleTicks[bankStep % EliteArt.IdleTicks.Length] * EliteArt.Tick;
                        bankHold += hold;
                        if (bankHold <= 0f) bankHold = hold;
                    }
                }
                return loop[bankStep % loop.Length];
            }
        }
        // (the many-frame hover loop, when it has one, at an even AnimFlightTicks a drawing)
        bool anim = c.HasAnimFlight;
        int[] hover = anim ? c.animFlight : c.flight;
        int n = hover.Length;
        if (n <= 1) return c.Flight0;
        frameHold -= dt;
        if (frameHold <= 0f)
        {
            idleStep = (idleStep + 1) % n;
            float hold = (anim ? AnimFlightTicks : EliteArt.IdleTicks[idleStep % EliteArt.IdleTicks.Length]) * EliteArt.Tick;
            frameHold += hold;
            if (frameHold <= 0f) frameHold = hold;
        }
        return hover[idleStep % n];
    }

    public const float BankEnter = .35f, BankExit = .2f;
    // calm-idle pass: an upright hull never leans more than this into a sideways move (defs asked for up to 10 deg)
    public const float BankCap = 4f;
    // Lost a heart and has a damaged drawing: shown from then on.
    public bool Damaged => Def.cells.damaged >= 0 && (ScriptHearts < Def.hearts || Attack.ShowsDamaged) && Engaged;
    public int BankCell => bankCell;

    void SetSprite(Sprite s)
    {
        if (hull.sprite != s) hull.sprite = s;
    }

    // The launch tell: running lights blink on in its last parked second.
    bool ParkedLightsOn => State == EliteState.Parked && stateTime >= parkSeconds - EngineTellSeconds &&
                           EliteLaunchTell.On(stateTime - (parkSeconds - EngineTellSeconds));

    void Render()
    {
        float shudder = flinch > 0f ? Mathf.Sin(exhaustClock * 70f) * 7f * (flinch / FlinchSeconds) : 0f;
        hullTf.localRotation = Quaternion.Euler(0f, 0f, ArtRotation + shudder);
        if (State == EliteState.Parked)
        {
            RenderEngines(0f, 0f);          // (the big engine glows stay off: the one small launch light is the tell)
            EngineLightsOn = ParkedLightsOn;
            RenderLights();
            return;
        }
        if (exitWarn) thrust = Mathf.Max(thrust, Mathf.FloorToInt(exhaustClock * 8f) % 2 == 0 ? 1.25f : .6f);
        RenderEngines(thrust, Mathf.Clamp01(thrust));
        RenderProcedural();
        if (exitWarn)
        {
            // the exit tell: the hull pulses to the engine colour and back in hard steps until it goes
            hull.color = Mathf.FloorToInt(exhaustClock * 6f) % 2 == 0 ? Color.Lerp(Color.white, Def.EngineColor, .55f) : Color.white;
            warnTinted = true;
        }
        // a damaged elite wears ONE held drawing: the engines and a hover bob keep it alive over it
        float bob = Damaged && !Def.cells.HasDamagedLoop && Def.cellPixels > 0 ? Mathf.Round(Mathf.Sin(exhaustClock * DamagedBobRate) * DamagedBobPixels) * Def.PixelWorld : 0f;
        hullTf.localPosition = (Vector3)(recoilDir * recoilLen) + Vector3.up * bob;
        // hit before it joined: the flinch's flash, whatever the drawing
        if (!InPlay && Hittable)
        {
            if (hitFlash > 0f && Mathf.FloorToInt(hitFlash / EliteArt.Tick) % 2 == 0) hull.color = HitTint;
            else if (State == EliteState.Hide && hullBase >= 1f) hull.color = Color.white;
        }
        if (State == EliteState.Retreat) RenderExit();
        RenderLights();
    }

    // Damaged (one held drawing: the flight loop's drawn flames are gone): a procedural plume of this length (x the cell), a
    // glow pulse and a stepped hover bob of this many strip pixels at this rate (rad/s) keep the engines animating.
    public const float DamagedExhaustScale = .4f, DamagedGlowScale = .12f, DamagedBobPixels = 5f, DamagedBobRate = 4.2f;
    public bool DamagedEngines => Damaged;
    // A damaged hull with a damaged burn loop draws every engine's flames in the art (animated): no procedural plume over it.
    public bool DamagedLoops => Damaged && Def.cells.HasDamagedLoop;

    // ---- procedural tell / action / hit (strips without those cells) ----

    public const float FlashSeconds = .1f, RecoilKick = .14f, SquashMax = .035f, LeanMax = 3f;
    static readonly Color HitTint = new Color(1f, .55f, .95f, 1f);

    public bool ChargeGlowOn { get; private set; }
    public int MuzzleFlashesShown { get; private set; }
    public float RecoilOffset => recoilLen;
    public float Squash { get; private set; }
    public float Lean => lean;

    // EliteAttack.Fire: a shot left muzzle i heading `deg`.
    public void OnFired(int muzzle, float deg)
    {
        if (muzzleFlash == null || muzzleFlash.Length == 0) return;
        muzzleFlash[Mathf.Clamp(muzzle, 0, muzzleFlash.Length - 1)] = FlashSeconds;
        MuzzleFlashesShown++;
        float r = deg * Mathf.Deg2Rad;
        recoilDir = -new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        recoilLen = RecoilKick * Def.cellWorldSize / 1.5f;
    }

    void RenderProcedural()
    {
        var c = Def.cells;
        float dt = lastDt;
        // the tell: a charge glow at the muzzles, growing in hard steps and
        // blinking faster near the end, and a squash and lean into it
        bool charging = Telling && c.tell < 0 && muzzleGlows.Length > 0;
        float k = charging ? Mathf.Clamp01(attackClock / Mathf.Max(.05f, Attack.TellSeconds)) : 0f;
        ChargeGlowOn = false;
        for (int i = 0; i < muzzleGlows.Length; i++)
        {
            var g = muzzleGlows[i];
            if (muzzleFlash[i] > 0f) muzzleFlash[i] = Mathf.Max(0f, muzzleFlash[i] - dt);
            if (muzzleFlash[i] > 0f && c.action < 0)
            {
                g.enabled = true;
                g.color = Def.ShotCore;
                g.transform.localScale = Vector3.one * Def.cellWorldSize * (muzzleFlash[i] > FlashSeconds * .5f ? .34f : .22f);
            }
            else if (charging)
            {
                float step = k < .34f ? .1f : k < .67f ? .16f : .22f;
                bool blinkOn = Mathf.FloorToInt(attackClock / ((k > .7f ? 2f : 4f) * EliteArt.Tick)) % 2 == 0;
                g.enabled = true;
                Color col = Def.ShotColor;
                col.a = blinkOn ? 1f : .55f;
                g.color = col;
                g.transform.localScale = Vector3.one * Def.cellWorldSize * step;
                ChargeGlowOn = true;
            }
            else g.enabled = false;
        }
        float squash = charging ? SquashMax * (k < .34f ? .4f : k < .67f ? .7f : 1f) : 0f;
        Squash = squash;
        float leanWant = charging ? -Mathf.Clamp(Attack.Aim.x - transform.position.x, -1f, 1f) * LeanMax : 0f;
        lean = Mathf.MoveTowards(lean, leanWant, 40f * dt);
        if (recoilLen > 0f) recoilLen = Mathf.Max(0f, recoilLen - recoilLen * 12f * dt - .05f * dt);
        if (c.tell < 0 || c.action < 0)
        {
            hullTf.localScale = new Vector3(hullBase * (1f + squash), hullBase * (1f - squash), 1f);
            hullTf.localPosition = recoilDir * recoilLen;
        }
        // a hit with no hit cell: the current frame flashes
        if (InPlay && c.hit < 0)
            hull.color = hitFlash > 0f && Mathf.FloorToInt(hitFlash / EliteArt.Tick) % 2 == 0 ? HitTint : Color.white;
    }

    public bool EngineLightsOn { get; private set; }
    public float Thrust => thrust;

    void RenderEngines(float plume) { RenderEngines(plume, plume); }

    void RenderEngines(float plume, float light)
    {
        EngineLightsOn = light > .05f;
        if (plumes == null) return;
        int ticks = Mathf.FloorToInt(exhaustClock * 24f);
        bool damaged = Damaged;
        bool loops = damaged && Def.cells.HasDamagedLoop;
        float scale = (damaged || State == EliteState.Retreat) && Def.exhaustScale <= 0f && !loops ? DamagedExhaustScale : Def.exhaustScale;   // (an escape boost always shows a trail)
        float len = Def.cellWorldSize * scale * plume;
        // (a damaged ship's engine light stutters in hard steps)
        float pulse = damaged && !loops ? (ticks / 3 % 2 == 0 ? 1f : .8f) : 1f;
        for (int i = 0; i < plumes.Length; i++)
        {
            var p = plumes[i];
            bool showPlume = len > .02f && scale > 0f;
            p.enabled = showPlume;
            if (showPlume)
            {
                var s = ShipExhaust.Frame(Def.exhaustShip, false, ShipExhaust.FrameAt(Def.exhaustShip, ticks + i * 3));
                if (s != null)
                {
                    if (p.sprite != s) p.sprite = s;
                    float sx = len * .42f / Mathf.Max(.01f, s.bounds.size.x), sy = len / Mathf.Max(.01f, s.bounds.size.y);
                    p.transform.localScale = new Vector3(sx, sy, 1f);
                }
                else p.enabled = false;
            }
            var g = glows[i];
            g.enabled = light > .05f;
            if (g.enabled)
            {
                Color c = Def.EngineColor;
                c.a = Mathf.Clamp01(light);
                g.color = c;
                g.transform.localScale = Vector3.one * Def.cellWorldSize * (damaged && !loops ? Mathf.Max(Def.glowScale, DamagedGlowScale) : Def.glowScale) * (.7f + .5f * light) * pulse;
            }
        }
    }
}
