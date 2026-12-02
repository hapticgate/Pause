using UnityEngine;

// EliteShip, continued from EliteShip.cs: THE ESCAPE (user, 2026-12-01: "when the elites run away they need to boost away
// instead of wiggle away ... turn on thrusters and zoom towards the camera and away or zoom really fast past the player or go
// closer to the ground and do a loop").
//
// An elite whose engagement clock runs out (or that a boss's arrival sends off) leaves in two beats:
//
//   SPOOL-UP  EscapeSpoolSeconds (.25 s). Thrusters on: an engine flare at each of its own nozzles (EliteDef.nozzles), the
//             plumes and glows growing, the hull squashing back (shorter along the nose, wider) and leaning into the way it
//             is about to go, and the jet spool (EliteExitSfx: the blue atom's boost_jet take, pitched by the elite's size).
//             It is still hittable and still crashes, exactly as before; it no longer attacks (it stopped at the exit warning).
//   BOOST     one of four flown exits (EliteExit), each a path with eased acceleration (never linear) that is off the screen
//             by its ExitSeconds (.85 - 1.35 s), with a stretch along the nose at ignition and the Dove's gust as a whoosh:
//               ToCamera     it pulls up past the lens: scales up fast (to ToCameraScale), banks toward the nearer side and
//                            sweeps off it, drawn over the play layer, motion streaks and afterimages, the last of them a dark
//                            blur sweep. It stays under the zone top (FightZone) the whole way: never over the HUD band.
//               BlowBy       a very fast pass down the pilot's side -- at least BlowByClear from its hull -- and out of that
//                            side at the pilot's height, with streaks and a Doppler whoosh (the pitch falls through the
//                            pass). Never under the safe area's bottom, never over the HUD band.
//               DiveLoop     drops toward the ground (smaller: DiveScale; on a ground world its shadow comes in under it and
//                            darkens with AltitudeShipFx's depth cues), one tight loop (the hull turning through it), then
//                            rockets off the top. The loop is laid inside the lane and under the zone top.
//               Afterburner  a hard accelerate straight off the top edge with a long afterburner trail.
//             From the boost on it is out of reach: no collider, no hazard tag, not a target, no crash, no contact (so it can
//             never hit the pilot, a prop or anything on the board), and TakeHit refuses it.
// ESCAPED, its penalty and its timing (the engagement clock, the exit warning) are unchanged: Escape runs once, when it is off.
//
// WHICH EXIT. By personality (ExitStyle) with a weighted coin (ExitWeights): HEAVY hulls (EliteDef.Heavy, Tide's heavy brains,
// armoured) pull up to the camera or light the afterburner -- they never loop or blow by; AGILE ones (turns to face and quick,
// or very quick) mostly blow by or dive and loop; the STEADY rest mostly pull up to the camera. A blow-by needs the pilot below
// it with room beside them; a danger card on screen (WorldBanner.CardUp) leaves only ToCamera (it keeps to its own height:
// never up or down through the card). ForcedExit pins it (tests, previews).
//
// Every number moves on the world's clock (Step's dt): a PAUSE holds the exit where it is. The effects come from the elites'
// fixed pool (EliteFx) and nothing here allocates a frame (the shadow renderer is made once, when a dive starts).
public enum EliteExit { None, ToCamera, BlowBy, DiveLoop, Afterburner }
public enum EliteExitStyle { Steady, Agile, Heavy }

public partial class EliteShip
{
    public const float EscapeSpoolSeconds = .25f;
    public const float EscapeThrust = 1.9f;            // the plumes through a boost (x the cruise plume)
    public const float AfterburnerThrust = 2.8f;       // ... and the afterburner's long trail
    public const float SpoolSquash = .14f;             // the spool's squash: this much shorter along the nose
    public const float SpoolLean = 12f;                // degrees it leans into the way out through the spool
    public const float IgnitionStretch = .22f, IgnitionSeconds = .2f;   // the stretch along the nose as the boost lights
    public const float ToCameraScale = 3.1f;           // ToCamera: drawn this much bigger as it leaves
    public const float ToCameraTilt = 24f;             // ... banked this far toward its side
    public const int ToCameraOrder = 24;               // ... over the play layer and the rails once it is past the lens
    public const float DiveScale = .6f;                // DiveLoop: drawn this small at the bottom of the dive (down by the ground)
    public const float DiveDrop = 1.5f;                // ... dropping this far before the loop
    public const float LoopRadius = .85f;
    public const float BlowByClear = 1f;               // BlowBy: hull to pilot centre at least this far apart, plus both radii
    public const float PilotRadius = .42f;
    public const float FxEvery = .04f;                 // seconds between the streak / afterimage emits
    static readonly float[] ExitLengths = { 0f, .95f, .85f, 1.35f, 1f };
    static readonly Color ExitShade = new Color(.5f, .5f, .58f, 1f);
    static readonly Color SweepShade = new Color(.04f, .04f, .08f, .5f);
    static readonly Color StreakColor = new Color(1f, 1f, 1f, .6f);
    static readonly Vector2 ShadowDir = new Vector2(.55f, -.835f);   // down-right of the hull (the light is upper-left, as the pilot's own)

    // The seconds an exit takes from ignition to off the screen.
    public static float ExitSeconds(EliteExit k) => ExitLengths[(int)k];

    // Tests, previews: every escape takes this exit (None: picked).
    public static EliteExit ForcedExit;
    // Counters (tests): spool-ups played, exits started and finished by kind.
    public static int Spools, SpoolFlares, Boosts;
    public static readonly int[] ExitsStarted = new int[5], ExitsDone = new int[5];

    public EliteExit Exit => exitKind;
    // Seconds since ignition (0 through the spool).
    public float ExitClock => exitT;
    public float ExitScale => exitScale;
    // 0 at the flying height, 1 down by the ground (DiveLoop), < 0 up toward the camera (ToCamera).
    public float ExitDepth => exitDepth;
    public float ExitSide => exitSide;
    public SpriteRenderer ExitShadow => exitShadow;
    public bool EscapeSpooling => State == EliteState.Retreat && stateTime < EscapeSpoolSeconds;
    public bool EscapeBoosting => State == EliteState.Retreat && stateTime >= EscapeSpoolSeconds;
    public bool EscapeSide => exitKind == EliteExit.ToCamera || exitKind == EliteExit.BlowBy;
    // Where the escape ends: past the edge it leaves by.
    public Vector2 RetreatGoal => exitTo;
    // The squash-stretch through the spool and the boost (1: none): along the nose, across it.
    public float ExitAlong => exitAlong;
    public float ExitAcross => exitAcross;

    EliteExit exitKind;
    bool exitDraw, exitPlanned, spoolFlared;
    float exitT, exitSide = 1f, exitScale = 1f, exitDepth, exitDark, exitRot, exitRot0, exitLean, exitAlong = 1f, exitAcross = 1f, exitFx;
    Vector2 exitFrom, exitTo, exitB1, exitB2, exitLow, exitC, exitDir;
    float exitR, exitTheta0;
    bool exitSwept, exitNear, exitGround;
    SpriteRenderer exitShadow;

    // ---- the pick -----------------------------------------------------------------

    public static EliteExitStyle StyleOf(EliteDef d)
    {
        if (d.Heavy || d.armored || System.Array.IndexOf(EliteDef.TideHeavyBrains, d.brain) >= 0) return EliteExitStyle.Heavy;
        if ((d.turnsToFace && d.speed >= 2.5f) || d.speed >= 2.9f) return EliteExitStyle.Agile;
        return EliteExitStyle.Steady;
    }

    // The weight of exit `k` for a style (before what the board allows).
    public static float ExitWeight(EliteExitStyle s, EliteExit k)
    {
        switch (s)
        {
            case EliteExitStyle.Heavy: return k == EliteExit.ToCamera ? 3f : k == EliteExit.Afterburner ? 3f : 0f;
            case EliteExitStyle.Agile: return k == EliteExit.BlowBy || k == EliteExit.DiveLoop ? 3f : 1f;
            default: return k == EliteExit.ToCamera ? 3f : k == EliteExit.BlowBy ? 1f : 2f;
        }
    }

    // The exit for `def` at `at` (`pilot` when there is one), a danger card up or not, `roll` in [0, 1).
    public static EliteExit PickExit(EliteDef def, Vector2 at, bool havePilot, Vector2 pilot, bool cardUp, float roll)
    {
        if (cardUp) return EliteExit.ToCamera;
        var style = StyleOf(def);
        float total = 0f;
        for (int k = 1; k <= 4; k++) total += Allowed(def, (EliteExit)k, at, havePilot, pilot) ? ExitWeight(style, (EliteExit)k) : 0f;
        if (total <= 0f) return style == EliteExitStyle.Heavy ? EliteExit.Afterburner : EliteExit.ToCamera;
        float r = Mathf.Clamp01(roll) * total;
        for (int k = 1; k <= 4; k++)
        {
            float w = Allowed(def, (EliteExit)k, at, havePilot, pilot) ? ExitWeight(style, (EliteExit)k) : 0f;
            if (w <= 0f) continue;
            if (r < w) return (EliteExit)k;
            r -= w;
        }
        return EliteExit.ToCamera;
    }

    static bool Allowed(EliteDef def, EliteExit k, Vector2 at, bool havePilot, Vector2 pilot)
    {
        if (k != EliteExit.BlowBy) return true;
        // a blow-by comes down past the pilot: it needs the pilot under it, and room down one side of them
        if (!havePilot || at.y < pilot.y + 1.2f) return false;
        float off = BlowByOffset(def), lane = EliteSystem.RailEdge - def.hullRadius * .3f;
        return Mathf.Abs(pilot.x + off) <= lane || Mathf.Abs(pilot.x - off) <= lane;
    }

    static float BlowByOffset(EliteDef def) => def.hullRadius + PilotRadius + BlowByClear;

    // ---- the plan (at the retreat) ---------------------------------------------------

    void PlanEscape()
    {
        Vector2 p = transform.position;
        var pl = EliteSystem.Player;
        bool havePl = pl != null;
        Vector2 pp = havePl ? (Vector2)pl.position : Vector2.zero;
        exitKind = ForcedExit != EliteExit.None ? ForcedExit : PickExit(Def, p, havePl, pp, WorldBanner.CardUp, Random.value);
        if (exitKind == EliteExit.BlowBy && !havePl) exitKind = EliteExit.ToCamera;
        exitPlanned = spoolFlared = exitSwept = exitNear = false;
        exitT = exitFx = exitDepth = exitDark = 0f;
        exitScale = exitAlong = exitAcross = 1f;
        exitRot0 = exitRot = ArtRotation;
        exitDraw = true;
        exitGround = Def.WorldIndex > 0 && WorldManager.CurrentIndex != 0;
        ExitsStarted[(int)exitKind]++;
        // the side it goes by, and the way it leans in the spool
        switch (exitKind)
        {
            case EliteExit.ToCamera:
                exitSide = Mathf.Abs(p.x) > .3f ? Mathf.Sign(p.x) : (Random.value < .5f ? -1f : 1f);
                exitDir = new Vector2(exitSide, .2f).normalized;
                break;
            case EliteExit.BlowBy:
            {
                float off = BlowByOffset(Def), lane = EliteSystem.RailEdge - Def.hullRadius * .3f;
                float want = p.x >= pp.x ? 1f : -1f;   // (down the side it is already on, when there is room there)
                exitSide = Mathf.Abs(pp.x + want * off) <= lane ? want : -want;
                exitDir = (new Vector2(pp.x + exitSide * off, pp.y) - p).normalized;
                break;
            }
            case EliteExit.DiveLoop:
                exitSide = p.x > 0f ? -1f : 1f;      // (the loop opens toward the middle of the lane)
                exitDir = Vector2.down;
                break;
            default:
                exitSide = 1f;
                exitDir = Vector2.up;
                break;
        }
        exitLean = -Mathf.Clamp(exitDir.x, -1f, 1f) * SpoolLean;
        PlanPath(p);
    }

    // The path from `p` (re-laid at ignition: the hull drifts a little through the spool).
    void PlanPath(Vector2 p)
    {
        float half = EliteSystem.ViewHalfWidth, top = EliteSystem.ViewTop, S = Def.cellWorldSize;
        float zone = Mathf.Max(EliteSystem.ViewBottom + 1f, ZoneTop);
        exitFrom = p;
        switch (exitKind)
        {
            case EliteExit.ToCamera:
                exitTo = new Vector2(exitSide * (half + S * .5f * ToCameraScale + .4f), Mathf.Min(p.y + .5f, zone));
                break;
            case EliteExit.BlowBy:
            {
                var pl = EliteSystem.Player;
                Vector2 pp = pl != null ? (Vector2)pl.position : new Vector2(0f, EliteSystem.ViewBottom + 2f);
                float low = Mathf.Max(EliteSystem.ViewBottom, PlayField.Live.safeBottom) + S * .6f;
                float passX = pp.x + exitSide * BlowByOffset(Def);
                float endY = Mathf.Max(low, pp.y - 1.1f);
                exitTo = new Vector2(exitSide * (half + S * .6f + .4f), endY);
                // a cubic down the pilot's side: in from above, level with them at passX, out of that side
                exitB1 = new Vector2(passX, Mathf.Lerp(p.y, pp.y, .3f));
                exitB2 = new Vector2(passX, Mathf.Max(low, pp.y - .35f));
                // (pushed out until no point of it comes inside the clearance)
                float need = BlowByOffset(Def);
                for (int it = 0; it < 4; it++)
                {
                    float worst = 99f;
                    for (int i = 0; i <= 24; i++) worst = Mathf.Min(worst, (Bezier(i / 24f) - pp).magnitude);
                    if (worst >= need - .02f) break;
                    exitB1.x += exitSide * (need - worst + .05f);
                    exitB2.x += exitSide * (need - worst + .05f);
                }
                break;
            }
            case EliteExit.DiveLoop:
            {
                exitR = Mathf.Clamp(LoopRadius * S / 1.8f, .65f, 1f);
                float lo = EliteSystem.ViewBottom + S * .6f + exitR, hi = zone - exitR;
                float y = Mathf.Clamp(p.y - DiveDrop, lo, Mathf.Max(lo, hi));
                float lane = EliteSystem.RailEdge - S * .35f - 2f * exitR;
                float x = exitSide > 0f ? Mathf.Clamp(p.x, -EliteSystem.RailEdge + S * .35f, lane) : Mathf.Clamp(p.x, -lane, EliteSystem.RailEdge - S * .35f);
                exitLow = new Vector2(x, y);
                exitC = exitLow + new Vector2(exitSide * exitR, 0f);
                exitTheta0 = exitSide > 0f ? Mathf.PI : 0f;
                exitTo = new Vector2(x, top + S * .6f + .5f);
                break;
            }
            default:
                exitTo = new Vector2(p.x, top + S * .6f + .6f);
                break;
        }
    }

    Vector2 Bezier(float e)
    {
        float a = 1f - e;
        return a * a * a * exitFrom + 3f * a * a * e * exitB1 + 3f * a * e * e * exitB2 + e * e * e * exitTo;
    }

    // ---- the step ------------------------------------------------------------------

    void StepRetreat(float dt)
    {
        float k = 1f - Mathf.Exp(-9f * dt);
        if (stateTime < EscapeSpoolSeconds)
        {
            if (!spoolFlared) { spoolFlared = true; SpoolUp(); }
            // thrusters on, the hull nearly still: the flames and the glow grow, it squashes back and leans into the way out
            float s = stateTime / EscapeSpoolSeconds;
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, Def.accel * 3f * dt);
            thrust = Mathf.Lerp(thrust, Mathf.Lerp(.5f, 1.6f, s), k);
            float sq = Mathf.Sin(Mathf.PI * .5f * Mathf.Clamp01(s / .7f));
            exitAlong = 1f - SpoolSquash * sq;
            exitAcross = 1f + SpoolSquash * .6f * sq;
            exitRot = exitRot0 + exitLean * sq;
            return;
        }
        if (!exitPlanned) Ignite();
        exitT += dt;
        float u = Mathf.Clamp01(exitT / ExitSeconds(exitKind));
        Vector2 pos = transform.position;
        Vector2 next = ExitPath(u);
        velocity = (next - pos) / dt;
        transform.position = new Vector3(next.x, next.y, 0f);
        thrust = Mathf.Lerp(thrust, exitKind == EliteExit.Afterburner ? AfterburnerThrust : EscapeThrust, k);
        // the stretch along the nose as it lights, easing to a held lean-forward
        float ig = Mathf.Clamp01(exitT / IgnitionSeconds);
        exitAlong = Mathf.Lerp(1f + IgnitionStretch, 1.06f, ig);
        exitAcross = Mathf.Lerp(1f - IgnitionStretch * .45f, .97f, ig);
        ExitTurn(u, dt);
        ExitEffects(u, dt);
        if (exitKind == EliteExit.BlowBy) EliteExitSfx.Doppler(Mathf.Lerp(1.3f, .72f, Mathf.SmoothStep(0f, 1f, (u - .35f) / .45f)));
        if (u >= 1f || Gone(next) || stateTime >= RetreatMaxSeconds) Escape(false);
    }

    void SpoolUp()
    {
        Spools++;
        EliteExitSfx.Spool(SizePitch);
        // an engine flare at each of its own nozzles
        float S = Def.cellWorldSize;
        int n = Mathf.Min(NozzleCount, 4);
        for (int i = 0; i < n; i++)
        {
            EliteSystem.Fx.Emit(EliteFxArt.Glow, NozzleWorld(i), Vector2.zero, EscapeSpoolSeconds + .08f, S * .12f, S * .42f, Def.EngineColor, PlayOrder + 2);
            SpoolFlares++;
        }
    }

    // The boost lights: out of reach from here, the path re-laid from where the spool left it, a flash at the nozzles, the whoosh.
    void Ignite()
    {
        exitPlanned = true;
        Boosts++;
        SetHittable(false);
        evading = false;
        PlanPath(transform.position);
        float S = Def.cellWorldSize;
        int n = Mathf.Min(NozzleCount, 4);
        for (int i = 0; i < n; i++)
            EliteSystem.Fx.Emit(EliteFxArt.Glow, NozzleWorld(i), -exitDir * 1.5f, .16f, S * .5f, S * .1f, Color.Lerp(Def.EngineColor, Color.white, .4f), PlayOrder + 2);
        EliteExitSfx.Whoosh(SizePitch, exitKind == EliteExit.BlowBy);
        if (exitKind == EliteExit.DiveLoop && exitGround) EnsureShadow();
    }

    // Bigger hulls sound lower (the clips' pitch).
    float SizePitch => Mathf.Clamp(1.75f / Mathf.Max(.5f, Def.cellWorldSize), .72f, 1.2f) * (StyleOf(Def) == EliteExitStyle.Heavy ? .9f : 1f);

    // Where the exit is `u` (0..1) of the way through it; sets the drawn scale, depth and shade on the way.
    Vector2 ExitPath(float u)
    {
        switch (exitKind)
        {
            case EliteExit.ToCamera:
            {
                float e = u * u;
                Vector2 p = Vector2.Lerp(exitFrom, exitTo, e);
                p.y = Mathf.Min(p.y + .35f * Mathf.Sin(Mathf.PI * u), Mathf.Max(exitFrom.y, exitTo.y));
                exitScale = Mathf.Lerp(1f, ToCameraScale, Mathf.Pow(u, 1.6f));
                exitDepth = -(exitScale - 1f) / (ToCameraScale - 1f);
                exitDark = Mathf.Clamp01((u - .55f) / .45f) * .8f;
                return p;
            }
            case EliteExit.BlowBy:
            {
                exitScale = 1f + .12f * Mathf.Sin(Mathf.PI * u);
                exitDepth = 0f;
                return Bezier(Mathf.Pow(u, 1.45f));
            }
            case EliteExit.DiveLoop:
            {
                const float a = .28f, b = .72f;
                Vector2 p;
                if (u < a)
                {
                    float k = u / a;
                    p = Vector2.Lerp(exitFrom, exitLow, k * k);
                    exitDepth = Mathf.SmoothStep(0f, 1f, k);
                }
                else if (u < b)
                {
                    float k = (u - a) / (b - a);
                    float th = exitTheta0 + exitSide * 2f * Mathf.PI * k;
                    p = exitC + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * exitR;
                    exitDepth = 1f - .45f * (1f - Mathf.Cos(2f * Mathf.PI * k)) * .5f;   // (it rises a little over the top of the loop)
                }
                else
                {
                    float k = (u - b) / (1f - b);
                    p = Vector2.Lerp(exitLow, exitTo, k * k);
                    exitDepth = 1f - Mathf.SmoothStep(0f, 1f, k);
                }
                exitScale = Mathf.Lerp(1f, DiveScale, exitDepth);
                return p;
            }
            default:
                exitScale = 1f;
                exitDepth = 0f;
                return Vector2.Lerp(exitFrom, exitTo, Mathf.Pow(u, 2.4f));
        }
    }

    bool Gone(Vector2 p)
    {
        float r = Def.cellWorldSize * .55f * exitScale;
        return Mathf.Abs(p.x) > EliteSystem.ViewHalfWidth + r || p.y > EliteSystem.ViewTop + r;
    }

    // The hull's turn: into the side it leaves by (ToCamera), along its flight (a turning hull, and every hull round the loop),
    // a bank (an upright hull blowing by), nose up off the top.
    void ExitTurn(float u, float dt)
    {
        float want;
        float sp = velocity.magnitude;
        float travel = sp > .2f ? Mathf.DeltaAngle(90f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg) : exitRot;
        switch (exitKind)
        {
            case EliteExit.ToCamera: want = -exitSide * ToCameraTilt * Mathf.Clamp01(u * 2f); break;
            case EliteExit.BlowBy: want = Def.turnsToFace ? travel : -Mathf.Clamp(velocity.x / Mathf.Max(.1f, sp), -1f, 1f) * 35f; break;
            case EliteExit.DiveLoop: want = u < .72f ? travel : 0f; break;
            default: want = 0f; break;
        }
        exitRot = Mathf.MoveTowardsAngle(exitRot, want, 1080f * dt);
    }

    // Streaks, afterimages (a dark blur sweep as ToCamera passes the lens), the afterburner's trail: from the pool, a few a tick.
    void ExitEffects(float u, float dt)
    {
        if (exitKind == EliteExit.ToCamera && !exitNear && u > .3f)
        {
            exitNear = true;   // past the lens: drawn over the play layer
            hull.sortingOrder = ToCameraOrder;
            SetOrders(ToCameraOrder);
        }
        exitFx += dt;
        if (exitFx < FxEvery) return;
        exitFx -= FxEvery;
        if (exitFx > FxEvery) exitFx = 0f;
        var fx = EliteSystem.Fx;
        Vector2 p = transform.position;
        float sp = velocity.magnitude;
        Vector2 dir = sp > .01f ? velocity / sp : exitDir;
        float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        float S = Def.cellWorldSize;
        var sprite = hull.sprite;
        float span = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) * exitScale : S * exitScale;
        if (exitKind == EliteExit.Afterburner)
        {
            // the long afterburner trail: hot glows left behind at the nozzles, and a streak down the middle
            int n = Mathf.Min(NozzleCount, 2);
            for (int i = 0; i < n; i++)
            {
                int ni = i == 0 ? 0 : NozzleCount - 1;
                fx.Emit(EliteFxArt.Glow, NozzleWorld(ni), -dir * .8f, .5f, S * .34f, S * .06f, Def.EngineColor, PlayOrder - 2);
            }
            fx.Emit(EliteFxArt.StreakLine, p - dir * S * .5f, -dir * 1.2f, .3f, S * 1.1f, S * .5f, Color.Lerp(Def.EngineColor, Color.white, .5f), PlayOrder - 2, 0f, 0f, 0f, deg);
            return;
        }
        // an afterimage of the hull, and two speed lines beside it
        Color ghost = Color.Lerp(Def.EngineColor, Color.white, .35f);
        ghost.a = .34f;
        if (sprite != null) fx.Emit(sprite, p, velocity * .12f, .16f, span, span, ghost, hull.sortingOrder - 1, 0f, 0f, 0f, exitRot);
        if (exitKind == EliteExit.ToCamera && !exitSwept && u > .6f && sprite != null)
        {
            // the blur sweep: one dark, oversized copy racing out ahead of it as it passes over the lens
            exitSwept = true;
            fx.Emit(sprite, p, velocity * .9f, .22f, span * 1.25f, span * 1.7f, SweepShade, ToCameraOrder + 1, 0f, 0f, 0f, exitRot);
        }
        Vector2 side = new Vector2(-dir.y, dir.x);
        for (int i = 0; i < 2; i++)
        {
            float o = (i == 0 ? -1f : 1f) * Random.Range(.25f, .55f) * S * exitScale;
            fx.Emit(EliteFxArt.StreakLine, p + side * o - dir * S * .3f * exitScale, -dir * 2.5f, .18f, S * .8f * exitScale, S * .3f, StreakColor, hull.sortingOrder + 1, 0f, 0f, 0f, deg);
        }
    }

    void EnsureShadow()
    {
        if (exitShadow == null)
        {
            exitShadow = NewPiece(transform, "~ExitShadow", hull.sprite, AltitudeShipFx.ShadowOrder);
            exitShadow.color = Color.clear;
        }
        exitShadow.enabled = true;
    }

    // ---- the drawing -------------------------------------------------------------------

    // After Render: the exit's scale, squash-stretch, shade and (a dive on a ground world) its shadow on the ground.
    void RenderExit()
    {
        if (!exitDraw) return;
        hullTf.localScale = new Vector3(hullBase * exitScale * exitAcross, hullBase * exitScale * exitAlong, 1f);
        if (exitDark > 0f && hitFlash <= 0f) hull.color = Color.Lerp(Color.white, ExitShade, exitDark);
        if (exitShadow == null) return;
        // AltitudeShipFx's depth cues: down by the ground the shadow grows, comes in under the hull and darkens
        float d = Mathf.Clamp01(exitDepth);
        Color c = Color.black;
        c.a = AltitudeShipFx.AlphaAt(d);
        exitShadow.enabled = c.a > .01f;
        if (!exitShadow.enabled) return;
        if (exitShadow.sprite != hull.sprite) exitShadow.sprite = hull.sprite;
        exitShadow.color = c;
        var t = exitShadow.transform;
        t.localPosition = ShadowDir * AltitudeShipFx.OffsetAt(d);
        t.localRotation = hullTf.localRotation;
        t.localScale = Vector3.one * hullBase * AltitudeShipFx.SizeAt(d) / Mathf.Max(.05f, AltitudeTuning.ShadowLow);
    }

    void CountExit()
    {
        if (State == EliteState.Dead && exitKind != EliteExit.None && exitPlanned) ExitsDone[(int)exitKind]++;
    }

    public static void ResetExitCounters()
    {
        Spools = SpoolFlares = Boosts = 0;
        for (int i = 0; i < ExitsStarted.Length; i++) ExitsStarted[i] = ExitsDone[i] = 0;
    }
}

// The escape's sounds: the jet spool (the blue atom's boost_jet take) and the whoosh (the Dove's gust, AltitudeSfx's whoosh),
// both pitched by the elite's size, the whoosh's pitch sliding down through a blow-by (Doppler). Two pooled 2D voices on one
// host made once; they hold while the world is frozen (a PAUSE) and pick up where they were. Edit mode only counts.
public static class EliteExitSfx
{
    public const string SpoolClip = BoostJet.ClipPath;
    public const string WhooshClip = AltitudeSfx.WhooshClip;
    public const float SpoolGain = .45f, WhooshGain = .7f;

    public static int Spools, Whooshes, Dopplers;
    public static float LastSpoolPitch, LastWhooshPitch;

    static GameObject host;
    static AudioSource spoolSrc, whooshSrc;
    static AudioClip spoolClip, whooshClip;
    static float whooshBase = 1f;
    static bool dopplerOn, held;

    public static void Spool(float pitch)
    {
        Spools++;
        LastSpoolPitch = pitch;
        if (!Ready()) return;
        if (spoolClip == null) spoolClip = Load(SpoolClip);
        Play(spoolSrc, spoolClip, SpoolGain, pitch * 1.15f);
    }

    public static void Whoosh(float pitch, bool doppler)
    {
        Whooshes++;
        LastWhooshPitch = pitch;
        whooshBase = pitch;
        dopplerOn = doppler;
        if (!Ready()) return;
        if (whooshClip == null) whooshClip = Load(WhooshClip);
        Play(whooshSrc, whooshClip, WhooshGain, doppler ? pitch * 1.3f : pitch);
    }

    // The blow-by's whoosh pitch now, x its base (high as it closes, low as it is gone).
    public static void Doppler(float k)
    {
        if (!dopplerOn) return;
        Dopplers++;
        if (whooshSrc != null && whooshSrc.isPlaying) whooshSrc.pitch = whooshBase * k;
    }

    static bool Ready()
    {
        if (!Application.isPlaying || SoundSettings.SfxGain <= 0f) return false;
        if (host == null)
        {
            AudioSourceFactory.Host(ref host, "~EliteExitSfx");
            spoolSrc = AudioSourceFactory.Add(host);
            whooshSrc = AudioSourceFactory.Add(host);
            spoolSrc.priority = whooshSrc.priority = 72;
            host.AddComponent<Host>();
        }
        return true;
    }

    static AudioClip Load(string path)
    {
        var c = Resources.Load<AudioClip>(path);
        if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        return c;
    }

    static void Play(AudioSource src, AudioClip clip, float gain, float pitch)
    {
        if (src == null || clip == null) return;
        src.Stop();
        src.clip = clip;
        src.volume = gain;
        src.pitch = pitch;
        src.Play();
    }

    sealed class Host : MonoBehaviour
    {
        void Update()
        {
            bool frozen = Time.timeScale <= 0f;
            if (frozen == held) return;
            held = frozen;
            if (frozen) { spoolSrc.Pause(); whooshSrc.Pause(); }
            else { spoolSrc.UnPause(); whooshSrc.UnPause(); }
        }
    }
}
