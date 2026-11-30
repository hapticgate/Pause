using System.Collections.Generic;
using UnityEngine;

// An elite enemy ship: a named, hunting craft with its own personality
// (EliteBrain), its own attack (EliteAttack) and two hearts.
//
// LIFE CYCLE (EliteState)
//   Parked   sitting on a landing site on the world's background terrain
//            (LandingSites): small, hazy and dim, behind gameplay, no
//            collider, not a target. In its last second the engine lights
//            blink on -- the tell that it is about to launch. It waits a
//            little longer (lights still blinking) while the air it would
//            rise into is busy.
//   LiftOff  dust and heat shimmer at the pad, the engines ignite and it
//            rises; scale, brightness and sorting interpolate from the
//            background's depth up to the play layer. Still no collider.
//            Its join point is chosen now, clear of traffic and away from
//            the pilot, slides if traffic arrives, and it hovers just under
//            the play layer if there is no clear spot yet (EliteEvasion).
//            Space has no ground: its sites are INSIDE a station, a planet
//            or a big asteroid (LandingSite.emerge). Docked there the hull
//            is hidden -- only the engine lights blink in the launch tell --
//            and the lift-off opens with a dock flare instead of dust, the
//            ship flying out from half its docked size, fading in.
//   Join     fully in the play layer: the collider, the hazard tag, the
//            hearts and its SpawnSpace footprint switch on, and it swoops
//            in from the side / behind to its pursuit position. Never ends
//            on top of the pilot (EliteDirector picks the lift-off's end
//            well away), and attacks wait out an escape window.
//   Follow   its brain flies it (interceptor, gunship, striker, hauler,
//            skirmisher, siege), dodging what the board throws at it:
//            EliteEvasion reads the board ahead and Navigate turns the
//            brain's wish into a spot it can reach without being hit.
//   Attack   the tell drawing for tellSeconds, then the action drawing
//            while its attack plays (a dash, a broadside, a dive ...).
//   Dead     its hearts ran out: the death FX (pluggable, EliteDeath),
//            the pilot's reward, gone.
// A hit (any damage) shows the hit drawing for a few ticks and costs a
// heart, which darts to the impact and crumbles (EliteHearts, HeartOrbit).
//
// DRAWINGS. Which strip cell shows in each state is the def's EliteCells
// map. The Ember layout loops idle 0..3 and has tell / action / hit cells;
// a flight layout (Frost's Rimebreaker, Verdant's Resin Warden) has real
// parked / lift-off cells, banks into sideways moves with its bank cells,
// switches to its damaged cell for good once it has lost a heart, and --
// having no tell / action / hit cells -- winds up with a charge glow at its
// muzzles and a squash and lean, fires with muzzle flashes and a recoil,
// and flashes its current frame when hit.
//
// ENDING. An elite that is still alive Def.engageSeconds (45) after it
// joined retreats (Retreat): it stops attacking, flies back to its dock (or
// off the top of the view once the dock has scrolled away) and is removed --
// ESCAPED: the pilot LOSES half of what its kill would have paid (RunScore
// .OnEliteEscaped, floored at 0), no dust, no codex, no achievement. The clock
// runs on the world's clock (a pause freezes it) and stops while it hides.
// A lost heart is a visible FLINCH (knock-back and shudder, FlinchSeconds), never a disappearance; the script (EliteScript.cs) may
// move the fight into a new phase. A non-armoured elite with Def.hurtHide makes ONE scripted exit-and-return at its last heart
// (Hide: out by the script's side, Script.LastExitSeconds away, back in from the opposite side). The last seconds of the engagement
// are an exit warning (ExitWarning: pulsing hull and engines, no new attacks) before the escape boost.
// Otherwise elites die by crashing -- into
// rocks, enemies, mines, other elites and the side rails -- or to the
// pilot. They read the board and dodge (EliteEvasion; `avoidance` is their
// skill at it), but what arrives inside their reaction time or a
// committed dash beats them, and they do NOT teleport with the pilot: a
// pause-teleport leaves them flying where they thought the ship was
// (perception), the best way to bait them into something. Their shots hit
// everything (friendly fire, EliteShots) without paying the pilot.
//
// ROAMING. A brain with Roams (the Space Rift Lancer and Orbit Reaver) flies its own paths off the view and back: its goal is not
// clamped to the view, it plans no evasions (the reflex still pushes it off what is about to hit it) and the rails do not crash it;
// while it is outside the board it is untouchable, like a hiding elite (no collider, no hazard tag, not a target).
//
// DAMAGE. ELITES ARE MINI-BOSSES:
//   * the pilot's weapons -- a player weapon, the ultimate, the red atom's free shot or a secret power
//     land back to back with no repeat-hit delay. Coin bullets use direct quarter-heart values;
//     other attacks remove one heart per hit;
//   * a pause jump landing on it (TeleportFx -> TeleportStrike) is NOT an instant kill: it costs exactly
//     ONE heart (grace or not) with a "PAUSE BLOCKED" popup, and the elite then ignores further blinks for
//     BlinkGuardSeconds (one blink = one hit, never a chain kill in an instant); at its last heart the blink
//     brings it down as an ordinary kill;
//   * touching the pilot (collisionDetection -> Rammed; the pilot loses a heart too unless shielded), a crash,
//     a rail, another elite, friendly fire: one heart, then GraceSeconds (half a second) in which none of
//     these crash / contact sources hurt it again (it keeps it from being ground down by one overlap);
//   * a shielded ram (blue atom / Cloak) is a boss ram (BossRam): BossRam.RamWeight (a whole heart) per ram, BossRam.RamShieldCost of
//     shield, paced by BossRam.EliteRamBlockSeconds (0.5 s) instead of the heart windows; grace never blocks it.
// Every kill, crash or lure included, pays ScoreRules.EliteDown (times the running kill chain's
// multiplier, RunScore.OnElite) + EliteDownDust with an "ELITE DOWN" popup.
//
// Positions are world (screen) space: like the chaser it holds its place in
// the world while the board pours past it. Stepped by EliteSystem on the
// world's clock -- frozen at timeScale 0 -- with no per-frame allocation.
public enum EliteState { Parked, LiftOff, Join, Follow, Attack, Dead, Retreat, Hide }   // Retreat: flying home / off the top, still hittable; Hide: off-screen after a hit, untouchable (appended: the order of the first six is load-bearing for old tests)
public enum EliteDamage { PlayerWeapon, Teleport, ShieldRam, PlayerContact, Crash, Rail, FriendlyFire, Domino, Combo, ShoveCrash }   // Combo: a DEATH COMBO link (DeathCombo), one heart, respects grace; ShoveCrash: a body the shield shockwave shoved crashed into it (ShoveCrash), one heart, respects grace

[DisallowMultipleComponent]
public partial class EliteShip : MonoBehaviour, IShipAttackTarget, IMovementFootprint, ISpawnShadow
{
    public static readonly List<EliteShip> Live = new List<EliteShip>(8);

    // ---- tuning shared by every elite ----
    public const int RailOrder = 0;            // the side rails (gameS1 leftPipe / rightPipe)
    public const int PlayOrder = -3;           // UNDER the rails: hull, plumes, lights, glows and hearts (PlayOrder + 2 at most) all sort below RailOrder, so a hull flying off and back passes beneath them; over the backdrop, docks and weather (<= -7)
    public const float GraceSeconds = .5f;     // after losing a heart: no further crash / rail / contact / friendly-fire heart (NOT the weapons' window)
    // Player weapons can land continuously.
    public const float HitBlockSeconds = 0f;
    // A pause jump onto an elite costs TeleportHearts (2) hearts, then the elite ignores blinks this long (world clock: a pause freezes it too),
    // so one blink -- or blinks repeated inside a pause -- can never take more than one heart at once.
    public const float BlinkGuardSeconds = .5f;
    // A pause jump onto an elite costs this many hearts (owner, 2026-11-23: the pause attack hits harder than a weapon); with fewer left it kills.
    public const int TeleportHearts = 2;
    public const string PauseBlockedWord = "PAUSE BLOCKED";
    // The same word for a shield bash the elite survives (a partial ram, or one the hit window refused), at most once per elite per this long.
    public const string ShieldBlockedWord = "SHIELD BLOCKED";
    public const float ShieldBlockedGap = .6f;
    public static int ShieldBlocks;
    // Pause jumps an elite survived ("PAUSE BLOCKED"), and the blinks its guard refused (tests, diagnostics).
    public static int PauseBlocks, BlinksGuarded;
    // Edit-mode stand-in for the HUD word (tests): (word, at, colour).
    public static System.Action<string, Vector3, Color> PauseBlockedHook;
    public const float EscapeWindow = 2f;      // after joining: no attacks yet
    public const float JoinSeconds = 1.1f;       // (the unscripted join; a script's entrance is its own 1-2 s: EliteScriptRunner.EntranceSeconds)
    public const float EntranceBreath = .9f;     // seconds of quiet after the entrance before the first attack
    public const float LiftSeconds = 1.7f;
    public const float EngineTellSeconds = 1f; // parked: lights blink before launch
    public const float MinJoinDistance = 2.6f; // lift-off ends at least this far from the pilot
    public const float HitFlashSeconds = EliteArt.HitTicks * EliteArt.Tick;
    public static readonly Color Haze = new Color(.42f, .38f, .56f, .78f);

    // ---- counters (tests, previews) ----
    public static int Kills, CrashKills, FriendlyKills, Crashes;
    public static EliteDamage LastKillCause;
    // Elites that got away (retreated and left) and the callback (ship, points the pilot lost).
    public static int Escapes, Hides;
    public static System.Action<EliteShip, int> EscapedCb;
    public static int LastEscapeLoss { get; private set; }
    // Diagnostics (probes, tests): what the next hit comes from -- set by the
    // code about to call TakeHit, cleared by it -- and a death callback
    // (ship, cause, source). Constant strings only: nothing allocates.
    public static string HitBy;
    public static System.Action<EliteShip, EliteDamage, string> Died;
    public string LastHitBy { get; private set; }
    // Seconds since it joined the play layer.
    public float PlaySeconds { get; private set; }

    public EliteDef Def { get; private set; }
    // The authored fight: phases, loops, variants, the entrance and the exit (EliteScript.cs).
    public EliteScriptRunner Script { get; private set; }
    public EliteBrain Brain { get; private set; }
    public EliteAttack Attack { get; private set; }
    public EliteState State { get; private set; }
    int heartQuarters;
    public int Hearts { get { return HeartDamage.WholeHearts(heartQuarters); } private set { heartQuarters = Mathf.Max(0, value) * HeartDamage.PerHeart; if (value <= 0) Shell = default(HeartShell); } }
    public int QuartersLeft => heartQuarters;
    // The blue / crystal bars in front of the red hearts (none: red only). Chosen once when it is built (HeartTiers.cs); the red
    // hearts above are untouched by it, so the fight script (ScriptHearts, phases) only ever reads the red bar.
    public HeartShell Shell;
    public int TotalQuarters => heartQuarters + Shell.QuartersLeft;
    public int ShownQuarters => Shell.Any ? Shell.DisplayQuarters : heartQuarters;
    public bool HasCrystal => Shell.Tier >= 2;   // PUBLIC for the enemy-threat code
    public int LayersBroken { get; private set; }
    public float Health => HeartDamage.Hearts(heartQuarters);
    // The hearts the fight script thinks in: the authored count (EliteDef.hearts), a lost authored heart being EliteDef.Scale real ones.
    public int ScriptHearts { get { int s = EliteDef.Scale; return (Hearts + s - 1) / s; } }
    public Vector2 Velocity { get { return velocity; } set { velocity = value; } }
    public float Facing { get { return facing; } }
    public Vector2 Seen { get { return seen; } }
    // The pilot position the brain steers to: `seen` through a low-pass of Def.followLag (the elite trails the pilot's twitches).
    public Vector2 Follow { get { return follow; } }
    // The point an aimed attack shoots at: where it saw the pilot, live until Def.aimCommit of the tell, then frozen (the player's chance to move).
    public Vector2 AimSeen { get { return aimSeen; } }
    public bool AimLocked { get { return aimLocked; } }
    public bool PlayerLost { get { return lost; } }
    public float StateTime { get { return stateTime; } }
    // Held in place (a Space flare): it neither steers, attacks nor runs its clocks, and picks up where it left off.
    public bool Stunned => stunLeft > 0f;
    public bool InPlay => State == EliteState.Join || State == EliteState.Follow || State == EliteState.Attack || State == EliteState.Retreat;
    // In the fight, on the board or away from it (hiding): the drawing stays the damaged one throughout.
    bool Engaged => InPlay || State == EliteState.Hide;
    public bool Hidden => State == EliteState.Hide;
    // A lost heart is a short visible knock-back and shudder (FlinchSeconds), never a disappearance.
    public bool Flinching => flinch > 0f;
    // The scripted arrival is playing (the join: a signature path, crash-proof).
    public bool Entering => State == EliteState.Join;
    // The last seconds before it escapes: it pulses and stops attacking (Script.ExitTell), then the escape boost.
    public bool ExitWarning => exitWarn;
    // The scripted last-heart exit-and-return has been used.
    public bool LastExitDone => lastExitDone;
    // The side it left by while hiding / came back from (0 left, 1 right, 2 top).
    public int HideSide => hideSide;
    // A roaming elite outside the board (no collider, not a target).
    public bool Offstage => offstage;
    public bool Retreating => State == EliteState.Retreat;
    // Seconds of play left before it retreats (frozen while it hides).
    public float EngageLeft { get { return engageLeft; } set { engageLeft = value; } }
    // Seconds left of the off-screen wait (while hiding).
    public float HideLeft => hideLeft;
    public bool Telling => State == EliteState.Attack && attackPhase == 0;
    public bool Acting => State == EliteState.Attack && attackPhase == 1;
    public float AttackClock => attackClock;
    public int CurrentFrame { get; private set; }
    public float Grace => grace;
    public float HitBlock => hitBlock;
    public float BlinkGuard => blinkGuard;
    public SpriteRenderer Hull => hull;
    public CircleCollider2D Collider => col;
    public float HullScale => hullBase;
    public float AttackCooldown { get { return cooldown; } set { cooldown = value; } }
    public float EscapeLeft { get { return escapeLeft; } set { escapeLeft = value; } }
    public LandingSite Site => site;
    public Vector2 LiftTarget => liftTo;
    public int Attacks { get; private set; }
    public Vector2 Position => transform.position;
    public EliteDamage LastHitCause { get; private set; }

    Transform hullTf;
    SpriteRenderer hull;
    CircleCollider2D col;
    ClearTarget target;
    SpawnFootprint footprint;
    EliteHearts heartsView;
    Sprite[] frames, parkedFrames, liftFrames, lightFrames;
    SpriteRenderer lights;      // the hull's animated lights: an additive layer over the hull, same cell, same transform (null: no _lights strip)
    int lightCell = -1;         // the hull cell the lights show this frame, -1: dark
    SpriteRenderer[] plumes, glows, muzzleGlows;
    float[] muzzleFlash;
    float hullBase = 1f, lean, recoilLen;
    Vector2 recoilDir;
    int bankCell;   // -1 left, 0 straight, 1 right (steering frames)
    int bankStep;   // the drawing of an animated bank loop (EliteCells.bankLeftLoop / bankRightLoop)
    float bankHold;
    int mountedCell = int.MinValue;   // the strip cell the engine glows / plumes are mounted for (they follow its drawn bells)
    Vector2[] nozzleLocal;
    float[] nozzleAngle;
    SpriteRenderer sight;

    bool offstage;                  // a roaming elite outside the board: untouchable
    LandingSite site;
    Vector3 sitePos;
    float parkSeconds;
    Vector2 liftFrom, liftTo;
    Vector2 velocity;
    float facing = 90f, bank;
    float engageLeft, hideLeft;     // see EngageLeft / HideLeft
    float flinch, hideWait;
    bool exitWarn, lastExitDone, warnTinted, entryInit;
    Vector2 entryFrom;
    float entrySide = 1f;
    public const float FlinchSeconds = .45f, FlinchKick = 1.7f, PhaseKick = 3.2f;
    int hidePhase, hideSide;        // 0 away, 1 waiting, 2 back in; the side it left by (0 left, 1 right, 2 top)
    Vector2 hideTo;
    float ramBlock, ramDamage, shieldWordGap;   // a shielded ram's hit window left; its fraction of a heart banked so far
    float stateTime, cooldown, escapeLeft, grace, hitBlock, blinkGuard, hitFlash, frameHold, blinkCooldown, exhaustClock;
    int idleStep, attackPhase, damagedStep;
    float animActionT, animRecoilT = -1f;   // the anim's action / recoil clocks (EliteCells.animAction / animRecoil)
    bool animActing;
    float damagedHold, stunLeft;
    float thrust, lastDt;
    Vector2 seen, lastPlayer, follow, aimSeen;
    bool aimLocked;
    bool lost, havePlayer;
    bool impactPending;
    Vector3 impactAt;
    Vector2 attackAim;
    float attackClock;

    // ---- evasion (EliteEvasion) ----
    float planIn;                 // seconds to its next read of the board
    Vector2 evadeTo, claim;       // the spot it is dodging to; where it means to be shortly
    bool evading, forcedAttack;
    float hitIn = -1f;            // the first hit still coming on its chosen path (< 0: none)
    Vector2 tellAnchor;           // where a holding wind-up began
    float parkHeld, liftCheckIn;
    bool liftClear = true;
    EliteLiftGlide glide;                  // the lift-off's arc and its eased, hysteretic join point
    EliteLiftGlide.Reader liftReader;      // (cached: no allocation a frame)

    public bool Evading => evading;
    public Vector2 EvadeTarget => evadeTo;
    // Where it means to be shortly (other elites keep off it).
    public Vector2 Claim => claim;
    public float HitIn => hitIn;
    // Seconds until a lifting elite joins the play layer.
    public float JoinsIn => State == EliteState.LiftOff ? Mathf.Max(0f, LiftSeconds - glide.Clock) : 0f;
    // Seconds it has waited for clear air: on its pad, and hovering under the play layer.
    public float PadWait => parkHeld;
    public float HoverWait => glide.Held;
    // Times it changed its join point after lifting off (at most EliteLiftGlide.MaxReaims).
    public int LiftReaims => glide.Reaims;
    // Counters (tests, probes): sidesteps begun, wind-ups abandoned, attacks held back.
    public int Evasions { get; private set; }
    public int BreakOffs { get; private set; }
    public int HeldFire { get; private set; }

    // ---- creation --------------------------------------------------------

    // A parked elite on `site`; it lifts off after `parkFor` seconds and
    // ends its lift-off at `liftEnd` (world), where it joins the play.
    public static EliteShip Create(EliteDef def, LandingSite site, float parkFor, Vector2 liftEnd)
    {
        var go = new GameObject(def.key);
        go.transform.SetParent(EliteSystem.Root, false);
        var ship = go.AddComponent<EliteShip>();
        ship.Init(def);
        ship.site = site;
        ship.sitePos = site.Valid ? site.Position : Vector3.zero;
        ship.parkSeconds = Mathf.Max(EngineTellSeconds + .2f, parkFor);
        ship.liftTo = liftEnd;
        ship.transform.position = new Vector3(ship.sitePos.x, ship.sitePos.y, 0f);
        ship.EnterParked();
        return ship;
    }

    // Straight into the play layer at `at` (tests, previews).
    public static EliteShip CreateInPlay(EliteDef def, Vector2 at)
    {
        var go = new GameObject(def.key);
        go.transform.SetParent(EliteSystem.Root, false);
        go.transform.position = at;
        var ship = go.AddComponent<EliteShip>();
        ship.Init(def);
        ship.liftTo = at;
        ship.claim = at;
        ship.EnterPlay();
        ship.State = EliteState.Follow;
        ship.escapeLeft = 0f;
        return ship;
    }

    // ---- the low pass's DOGFIGHT (EliteDogfight; docs/altitude-change.md) ------------------------------------------------
    // During the altitude change's low pass the pass's elites do not hold a row: each one sweeps in from a side, from the top
    // or from behind (its ground shadow a beat ahead of it, EntryShadows), engages with its own brain and its own attack,
    // then BREAKS OFF -- a pass across the view and out, untouchable like any hiding elite -- loops round out of sight and
    // re-engages from another edge. It is built on the hurt -> hide machinery below (off the board, untouchable, back in from
    // elsewhere), so nothing about an elite's fight changes; only when it leaves and where it comes back is the dogfight's.
    // None of this runs for an elite that is not in a dogfight.
    public bool Dogfight { get; private set; }
    public bool Leaving { get; private set; }         // on its way out for good, without a penalty
    public int DogfightBreaks { get; private set; }
    public static int QuietExits;
    bool reentryPlanned, entryShadowCast;
    Vector2 reentryFrom, reentryTo;
    public int HidePhase => State == EliteState.Hide ? hidePhase : -1;

    // Off the board at `from`, due on it at `to` in `lead` seconds (the dogfight's way in): untouchable until it is there.
    public static EliteShip CreateDogfight(EliteDef def, Vector2 from, Vector2 to, float lead)
    {
        var go = new GameObject(def.key);
        go.transform.SetParent(EliteSystem.Root, false);
        go.transform.position = from;
        var ship = go.AddComponent<EliteShip>();
        ship.Init(def);
        ship.liftTo = to;
        ship.claim = to;
        ship.EnterPlay();
        ship.Dogfight = true;
        ship.offstage = true;
        ship.State = EliteState.Hide;
        ship.stateTime = 0f;
        ship.hidePhase = 1;
        ship.hideSide = 2;
        ship.hideLeft = Mathf.Max(0f, lead);
        ship.reentryPlanned = true; ship.reentryFrom = from; ship.reentryTo = to;
        ship.entryShadowCast = true;      // (the dogfight cast it when it called the ship in)
        ship.escapeLeft = 0f;
        ship.SetHittable(false);
        return ship;
    }

    // An elite already in play when the pass turns hostile joins the dogfight as it is.
    public void JoinDogfight() { if (State != EliteState.Dead) Dogfight = true; }

    // Break off now: out by `side` (0 left, 1 right, 2 top), a diving pass across the view, back after `wait` seconds.
    public bool BreakOff(int side, float wait)
    {
        if (!Dogfight || Leaving || (State != EliteState.Follow && State != EliteState.Attack)) return false;
        BeginHide(side);
        hideWait = Mathf.Max(.1f, wait);
        reentryPlanned = entryShadowCast = false;
        if (hideSide != 2)
        {
            // (a pass, not a sidestep: it leaves on a shallow dive past the pilot's height)
            var pl = EliteSystem.Player;
            float low = pl != null ? pl.position.y + 1.6f : hideTo.y;
            hideTo = new Vector2(hideTo.x, Mathf.Clamp(Mathf.Min(hideTo.y, low), EliteSystem.ViewBottom + 2f, hideTo.y));
        }
        DogfightBreaks++;
        return true;
    }

    // Out for good, with no penalty and no reward (the pass is winding down, or the boss is coming out of the ground).
    public void LeaveQuietly()
    {
        if (State == EliteState.Dead || Leaving) return;
        Leaving = true;
        if (State == EliteState.Parked || State == EliteState.LiftOff) { Vanish(); return; }
        if (State == EliteState.Hide) { if (hidePhase == 1) Vanish(); else if (hidePhase == 2) { hidePhase = 0; hideTo = reentryFrom; } return; }   // (on its way in: it turns back to where it came from)
        if (State == EliteState.Retreat) return;      // (already boosting out: Escape charges nothing while Leaving)
        BeginHide(-1);
    }

    // Removed without a death, a reward, a penalty or a codex entry.
    void Vanish()
    {
        if (State == EliteState.Dead) return;
        State = EliteState.Dead;
        QuietExits++;
        Live.Remove(this);
        col.enabled = false;
        if (target != null) ClearTarget.Release(gameObject);
        if (footprint != null) footprint.enabled = false;
        if (Attack != null) { Attack.OnDeath(); Attack.End(); }
        sight.enabled = false;
        BossUtil.Kill(gameObject);
    }

    void Init(EliteDef def)
    {
        // (a private copy: the script varies its numbers per phase and per attack)
        def = def.Instance();
        Def = def;
        Hearts = def.MaxHearts;
        Shell = HeartTierRun.Plan(HeartTierKind.Elite, def.MaxHearts);
        Brain = EliteBrains.Create(def.brain);
        Attack = EliteAttacks.Create(def.attack);
        Script = new EliteScriptRunner(this, def);
        Brain.Bind(this);
        Attack.Bind(this);
        frames = EliteArt.Frames(def);
        parkedFrames = EliteArt.ExtraFrames(def, EliteArt.Extra.Parked);
        liftFrames = EliteArt.ExtraFrames(def, EliteArt.Extra.Liftoff);
        lightFrames = EliteArt.ExtraFrames(def, EliteArt.Extra.Lights);

        hullTf = new GameObject("Hull").transform;
        hullTf.SetParent(transform, false);
        hull = hullTf.gameObject.AddComponent<SpriteRenderer>();
        hull.sortingOrder = PlayOrder;
        if (frames != null) hull.sprite = frames[0];
        // (child of the hull, so the hull's rotation / bank / squash / recoil / bob all carry over; one cell, one sprite at a time)
        if (lightFrames != null && lightFrames.Length > 0 && LightsMaterial != null)
        {
            lights = NewPiece(hullTf, "Lights", lightFrames[0], PlayOrder + 1);
            lights.sharedMaterial = LightsMaterial;
        }

        col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = def.hullRadius;
        col.enabled = false;

        BuildEngines();
        BuildMuzzleGlows();
        sight = NewPiece(transform, "Sight", EliteFxArt.Sight, PlayOrder - 1);
        sight.enabled = false;

        cooldown = Script.WaitSeconds();
        facing = def.turnsToFace ? def.noseDeg : 90f;
        Live.Add(this);
    }

    void BuildEngines()
    {
        int n = Def.nozzles.Length;
        plumes = new SpriteRenderer[n];
        glows = new SpriteRenderer[n];
        nozzleLocal = new Vector2[n];
        nozzleAngle = new float[n];
        for (int i = 0; i < n; i++)
        {
            var nz = Def.nozzles[i];
            nozzleLocal[i] = Def.PixelToLocal(nz.x, nz.y);
            nozzleAngle[i] = nz.dir >= 0f ? nz.dir : Def.noseDeg + 180f;
            plumes[i] = NewPiece(hullTf, "Plume" + i, ShipExhaust.Frame(Def.exhaustShip, false, 0), PlayOrder - 1);
            plumes[i].transform.localPosition = nozzleLocal[i];
            plumes[i].transform.localRotation = Quaternion.Euler(0f, 0f, nozzleAngle[i] + 90f);
            glows[i] = NewPiece(hullTf, "Glow" + i, EliteFxArt.Glow, PlayOrder + 1);
            glows[i].transform.localPosition = nozzleLocal[i];
            glows[i].color = Def.EngineColor;
        }
    }

    // Charge glows / muzzle flashes, for strips with no tell / action cells.
    void BuildMuzzleGlows()
    {
        int n = Def.cells.tell < 0 || Def.cells.action < 0 ? Def.muzzles.Length : 0;
        muzzleGlows = new SpriteRenderer[n];
        muzzleFlash = new float[n];
        for (int i = 0; i < n; i++)
        {
            muzzleGlows[i] = NewPiece(hullTf, "Muzzle" + i, EliteFxArt.Glow, PlayOrder + 2);
            muzzleGlows[i].transform.localPosition = Def.PixelToLocal(Def.muzzles[i].x, Def.muzzles[i].y);
        }
    }

    void SetHullScale(float s)
    {
        hullBase = s;
        hullTf.localScale = Vector3.one * s;
    }

    static SpriteRenderer NewPiece(Transform parent, string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    void OnDestroy()
    {
        Live.Remove(this);
        // (removed from the board in a tell -- a boss arriving, a world change: what it had drawn goes with it)
        if (Attack != null && State != EliteState.Dead) { Attack.OnDeath(); Attack.End(); }
    }

    // ---- states ----------------------------------------------------------

    void EnterParked()
    {
        State = EliteState.Parked;
        stateTime = 0f;
        gameObject.tag = "Untagged";
        col.enabled = false;
        float s = Mathf.Max(.05f, site.scale > 0f ? site.scale : .3f);
        SetHullScale(site.emerge ? s * EmergeStartScale : s);
        hull.sortingOrder = site.order;
        // (docked inside a Space body: hidden, only its engine lights show in the launch tell)
        hull.color = site.emerge ? Docked : Haze;
        if (parkedFrames != null) { hull.sprite = parkedFrames[0]; MountNozzles(-1); }
        else if (frames != null) { hull.sprite = frames[Mathf.Min(Def.cells.Parked, frames.Length - 1)]; MountNozzles(Def.cells.Parked); }
        SetOrders(site.order);
        thrust = 0f;
        RenderEngines(0f);
    }

    void BeginLiftOff()
    {
        State = EliteState.LiftOff;
        stateTime = 0f;
        liftCheckIn = 0f;
        // where the pilot is NOW (the director chose its join point when it parked)
        if (EliteEvasion.Enabled) liftTo = EliteEvasion.BestJoin(this, liftTo, LiftSeconds, out liftClear);
        claim = liftTo;
        liftFrom = transform.position;
        glide.Begin(liftFrom, liftTo, liftClear);
        // (no flash at the dock: out of a body it simply leaves; off a ground pad it kicks up a little dust)
        SetLaunchLight(false);
        if (!site.emerge) EliteSystem.Fx.LiftOffDust(liftFrom, site.order, hullTf.localScale.x * Def.cellWorldSize);
    }

    // Docked inside a Space body (LandingSite.emerge): the hull is not drawn.
    public static readonly Color Docked = new Color(Haze.r, Haze.g, Haze.b, 0f);
    // Flying out of it: the share of the lift-off over which it fades in, and
    // how much smaller than the site's scale it starts (out of the door).
    public const float EmergeFadeShare = .3f, EmergeStartScale = .5f;
    public bool IsDocked => State == EliteState.Parked && site.emerge;

    void EnterPlay()
    {
        State = EliteState.Join;
        stateTime = 0f;
        escapeLeft = Script.EntranceSeconds + EntranceBreath;
        engageLeft = Def.engageSeconds;
        entryFrom = transform.position;
        entryInit = false;
        gameObject.tag = "Enimey";
        col.enabled = true;
        SetHullScale(1f);
        hull.color = Color.white;
        hull.sortingOrder = PlayOrder;
        SetOrders(PlayOrder);
        target = ClearTarget.Ensure(gameObject);
        target.enabled = true;
        target.SetRadius(Def.hullRadius);
        target.Elite = this;
        claim = transform.position;
        // (elites read the board on different frames: the plans never pile up in one)
        planIn = (Live.IndexOf(this) % 3) * EliteEvasion.ReactionFor(Def) / 3f;
        // (it arrives at flying speed, not at whatever the lift-off's last frame measured)
        if (EliteEvasion.Enabled) velocity = Vector2.ClampMagnitude(velocity, Def.speed);
        footprint = SpawnFootprint.Attach(gameObject, new Vector2(Def.hullRadius, Def.hullRadius));
        SpawnFootprint.Bind(gameObject, this);
        if (heartsView == null)
        {
            heartsView = gameObject.AddComponent<EliteHearts>();
            heartsView.Bind(this);
        }
        Physics2D.SyncTransforms();
        var p = EliteSystem.Player;
        if (p != null) { seen = p.position; lastPlayer = seen; follow = seen; aimSeen = seen; havePlayer = true; lost = false; }
        Codex.Discover(gameObject);
        HeartCodex.Meet(Shell);   // its heart layers, now that its hearts show
        Brain.OnJoin();
        Script.Begin();
    }

    void SetOrders(int order)
    {
        if (plumes == null) return;
        for (int i = 0; i < plumes.Length; i++)
        {
            plumes[i].sortingOrder = order - 1;
            glows[i].sortingOrder = order + 1;
        }
        if (sight != null) sight.sortingOrder = order - 1;
        if (lights != null) lights.sortingOrder = order + 1;
    }

    // ---- the step ----------------------------------------------------------

    public void Step(float dt)
    {
        if (dt <= 0f || State == EliteState.Dead) return;
        stateTime += dt;
        if (grace > 0f) grace = Mathf.Max(0f, grace - dt);
        if (hitBlock > 0f) hitBlock = Mathf.Max(0f, hitBlock - dt);
        if (ramBlock > 0f) ramBlock = Mathf.Max(0f, ramBlock - dt);
        if (shieldWordGap > 0f) shieldWordGap = Mathf.Max(0f, shieldWordGap - dt);
        if (blinkGuard > 0f) blinkGuard = Mathf.Max(0f, blinkGuard - dt);
        if (hitFlash > 0f) hitFlash = Mathf.Max(0f, hitFlash - dt);
        if (blinkCooldown > 0f) blinkCooldown -= dt;
        exhaustClock += dt;

        switch (State)
        {
            case EliteState.Parked: StepParked(dt); break;
            case EliteState.LiftOff: StepLiftOff(dt); break;
            case EliteState.Hide: StepHide(dt); break;
            default:
                if (stunLeft > 0f && (State == EliteState.Follow || State == EliteState.Attack)) StepStunned(dt);
                else StepPlay(dt);
                break;
        }
        if (State == EliteState.Dead) return;
        lastDt = dt;
        Animate(dt);
        Render();
    }

    void StepParked(float dt)
    {
        if (site.Valid) sitePos = site.Position;
        transform.position = new Vector3(sitePos.x, sitePos.y, 0f);
        bool siteLeaving = !site.Valid || sitePos.y < EliteSystem.ViewBottom + 2f;
        LaunchTell();
        if (stateTime < parkSeconds && !siteLeaving) return;
        // a clear moment to rise into: it waits on its pad while the air it
        // would join is busy (not for ever, and never past its pad leaving)
        if (!siteLeaving && EliteEvasion.Enabled && parkHeld < EliteEvasion.LiftDelayMax)
        {
            liftCheckIn -= dt;
            if (liftCheckIn <= 0f)
            {
                liftCheckIn = EliteEvasion.ReactionFor(Def);
                EliteEvasion.BestJoin(this, liftTo, LiftSeconds, out liftClear);
            }
            if (!liftClear) { parkHeld += dt; return; }
        }
        BeginLiftOff();
    }

    // The launch tell, read from afar: in its last parked second ONE small bright light blinks at the dock / pad (EliteLaunchTell:
    // size, colour, rate). No rings, no flash. Nothing hurts yet.
    void LaunchTell()
    {
        float k = stateTime - (parkSeconds - EngineTellSeconds);
        SetLaunchLight(k >= 0f && site.Valid && EliteLaunchTell.On(k));
    }

    void SetLaunchLight(bool on)
    {
        if (tellCore == null)
        {
            if (!on) return;
            tellCore = NewPiece(transform, "~launch_light", EliteFxArt.Spark, site.order + 4);
            tellGlow = NewPiece(tellCore.transform, "~launch_light_glow", EliteFxArt.Glow, site.order + 3);
            tellCore.transform.localPosition = Vector3.zero;
            tellCore.transform.localScale = Vector3.one * EliteLaunchTell.CoreSize / Mathf.Max(.0001f, tellCore.sprite.bounds.size.x);
            tellGlow.transform.localScale = Vector3.one * (EliteLaunchTell.GlowSize / Mathf.Max(.0001f, tellGlow.sprite.bounds.size.x))
                                            / tellCore.transform.localScale.x;
            tellCore.color = EliteLaunchTell.Core(Def);
            var g = EliteLaunchTell.Glow(Def);
            tellGlow.color = g;
        }
        tellCore.sortingOrder = site.order + 4;
        tellGlow.sortingOrder = site.order + 3;
        tellCore.enabled = on;
        tellGlow.enabled = on;
        LaunchLightOn = on;
    }

    SpriteRenderer tellCore, tellGlow;
    // The launch light is lit right now (tests, previews).
    public bool LaunchLightOn { get; private set; }

    // Where it is in leaving its dock, for the dock's own drawing (SpaceDocks): (0, 1] through the launch tell (its last parked
    // second), 1 + (0, 1] through the lift-off, 2 once it is clear of it; 0 parked before the tell, -1 dead.
    public float LaunchPhase
    {
        get
        {
            if (State == EliteState.Dead) return -1f;
            if (State == EliteState.Parked) return Mathf.Clamp01((stateTime - (parkSeconds - EngineTellSeconds)) / EngineTellSeconds);
            if (State == EliteState.LiftOff) return 1f + glide.K;
            return 2f;
        }
    }

    void StepLiftOff(float dt)
    {
        if (site.Valid) liftFrom = site.Position;
        // the second half: it keeps reading the air it is about to join;
        // only if its join point turns unsafe does it pick a clearly better
        // one (once), easing over to it, and it eases into a hover just under
        // the play layer (still out of reach) while the air is not clear
        // (EliteLiftGlide: smooth on a chaotic board, unchanged in clear air)
        glide.From = liftFrom;
        if (EliteEvasion.Enabled && liftReader == null) liftReader = ReadJoin;
        glide.Step(dt, EliteEvasion.ReactionFor(Def), EliteEvasion.Enabled ? liftReader : null);
        if (EliteEvasion.Enabled) { liftTo = glide.To; claim = liftTo; }
        float k = glide.K;
        float e = k * k * (3f - 2f * k);
        // rises straight off the pad first, then arcs out to the join point
        Vector2 p = glide.Position;
        Vector2 prev = transform.position;
        transform.position = new Vector3(p.x, p.y, 0f);
        if (dt > 0f) velocity = (p - prev) / dt;

        float s0 = Mathf.Max(.05f, site.scale > 0f ? site.scale : .3f);
        if (site.emerge)
        {
            // out of the hangar / surface: from smaller than the docked size, fading in
            SetHullScale(Mathf.Lerp(s0 * EmergeStartScale, 1f, e));
            Color c = Color.Lerp(Haze, Color.white, e);
            float f = k / EmergeFadeShare;
            c.a = f < 1f / 3f ? .34f : f < 2f / 3f ? .67f : 1f;   // fades in in hard steps
            hull.color = c;
        }
        else
        {
            SetHullScale(Mathf.Lerp(s0, 1f, e));
            hull.color = Color.Lerp(Haze, Color.white, e);
        }
        int order = k < .45f ? site.order : k < .9f ? PlayOrder - 1 : PlayOrder;
        if (hull.sortingOrder != order) { hull.sortingOrder = order; SetOrders(order); }
        thrust = Mathf.Lerp(.2f, 1.2f, Mathf.Clamp01(k * 2f));
        // (a drawn lift-off cell carries its own ignition: no placeholder shimmer)
        if (k < .5f && Def.cells.liftoff < 0 && liftFrames == null && Mathf.Repeat(stateTime, .12f) < dt) EliteSystem.Fx.HeatShimmer(transform.position, order - 1, hullTf.localScale.x * Def.cellWorldSize);
        if (k >= 1f) EnterPlay();
    }

    EliteLiftGlide.Read ReadJoin(Vector2 aim, float arriveIn)
    {
        EliteLiftGlide.Read r;
        r.best = EliteEvasion.BestJoin(this, aim, arriveIn, out r.bestClear, out r.bestCost, out r.aimClear, out r.aimCost);
        return r;
    }

    // The share of the lift-off after which it may hover, waiting for clear
    // air: under .9, so it is still drawn behind the play layer.
    public const float HoverShare = .86f;

    // ---- retreat ------------------------------------------------------------

    // Seconds a retreat may take at most (a dock that never gets closer): then it leaves anyway.
    public const float RetreatMaxSeconds = 12f;
    public const float RetreatSpeedScale = 1.5f;

    void BeginRetreat()
    {
        State = EliteState.Retreat;
        stateTime = 0f;
        evading = false;
        forcedAttack = false;
        reachRise = false;
        cooldown = 999f;
        sight.enabled = false;
        ChargeGlowOn = false;
        PlanEscape();
    }

    // ---- the escape boost -------------------------------------------------------
    // An elite that runs out of engagement time (and costs the pilot half its score by getting away) does not drift off: it
    // SPOOLS its engines (EscapeSpoolSeconds: the hull nearly still, flames and glows growing, the damaged burn loop or the
    // plume the elite already has), then BOOSTS straight out of the nearest edge -- the top or a side -- at EscapeBoostScale x
    // its cruise speed, accelerating hard, the plume at EscapeThrust (a long trail). No new flash, no halo. It may cross the zone top
    // on the way out; it never holds there. The same for every elite of every world.

    public const float EscapeSpoolSeconds = .4f, EscapeBoostScale = 3f, EscapeAccelScale = 6f, EscapeThrust = 1.7f;
    Vector2 retreatTo;
    bool retreatSide;

    // The edge it leaves by (a side only where that is clearly nearer than the top) and the point beyond it.
    void PlanEscape()
    {
        Vector2 p = transform.position;
        float half = EliteSystem.ViewHalfWidth;
        float toTop = EliteSystem.ViewTop - p.y, toSide = half - Mathf.Abs(p.x);
        retreatSide = toSide < toTop * .8f;
        retreatTo = retreatSide ? new Vector2(Mathf.Sign(p.x == 0f ? 1f : p.x) * (half + Def.cellWorldSize + 1.5f), p.y)
                                : new Vector2(p.x, EliteSystem.ViewTop + Def.cellWorldSize + 1.5f);
    }

    public bool EscapeSpooling => State == EliteState.Retreat && stateTime < EscapeSpoolSeconds;
    public bool EscapeBoosting => State == EliteState.Retreat && stateTime >= EscapeSpoolSeconds;
    public bool EscapeSide => retreatSide;

    // Where a retreat is heading: out of the edge it picked.
    public Vector2 RetreatGoal => retreatTo;

    void StepRetreat(float dt)
    {
        Vector2 pos = transform.position;
        float k = 1f - Mathf.Exp(-9f * dt);
        if (stateTime < EscapeSpoolSeconds)
        {
            // engines lit, hull nearly still: the flames and the glow grow
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, Def.accel * 3f * dt);
            thrust = Mathf.Lerp(thrust, Mathf.Lerp(.5f, 1.3f, stateTime / EscapeSpoolSeconds), k);
            return;
        }
        Vector2 d = retreatTo - pos;
        float dist = d.magnitude;
        Vector2 want = dist > 1e-4f ? d / dist * (Def.speed * EscapeBoostScale) : Vector2.zero;
        Accelerate(want, Def.accel * EscapeAccelScale, dt, 3f);
        thrust = Mathf.Lerp(thrust, EscapeThrust, k);
        bool gone = retreatSide ? Mathf.Abs(pos.x) > EliteSystem.ViewHalfWidth + Def.cellWorldSize * .55f
                                : pos.y > EliteSystem.ViewTop + Def.cellWorldSize * .55f;
        if (gone || stateTime >= RetreatMaxSeconds) Escape(false);
    }

    // It got away: removed without a death, a reward or a codex entry; the pilot loses the flat elite escape penalty.
    void Escape(bool intoDock)
    {
        if (State == EliteState.Dead) return;
        Vector3 at = transform.position;
        State = EliteState.Dead;
        Escapes++;
        Live.Remove(this);
        col.enabled = false;
        if (target != null) ClearTarget.Release(gameObject);
        if (footprint != null) footprint.enabled = false;
        if (Attack != null) { Attack.OnDeath(); Attack.End(); }
        if (Leaving) { QuietExits++; LastEscapeLoss = 0; BossUtil.Kill(gameObject); return; }   // (the dogfight sent it home: nothing lost)
        LastEscapeLoss = RunScore.OnEliteEscaped(at);
        if (EscapedCb != null) EscapedCb(this, LastEscapeLoss);
        BossUtil.Kill(gameObject);
    }

    // ---- hurt -> hide ---------------------------------------------------------

    public const float HideSpeedScale = 2f;
    // Beyond the view's side edge (the rails' inner face at the least).
    float OffsideX => Mathf.Max(EliteSystem.RailEdge, EliteSystem.ViewHalfWidth) + Def.cellWorldSize * .7f;

    // Untouchable and not attacking: no collider, no hazard tag, not a target.
    void SetHittable(bool on)
    {
        gameObject.tag = on ? "Enimey" : "Untagged";
        col.enabled = on;
        if (target != null) target.enabled = on;
        if (footprint != null) footprint.enabled = on;
    }

    void BeginHide(int forcedSide = -1)
    {
        // (every way off the board -- a break-off, or hurt -- is a new way back in: the dogfight plans it and shadows it afresh)
        reentryPlanned = entryShadowCast = false;
        if (State == EliteState.Attack)
        {
            // (a wind-up or an action broken off: nothing more is fired)
            if (attackPhase == 0) Attack.Cancel();
            Attack.End();
            Script.Revert();
        }
        Hides++;
        offstage = true;
        State = EliteState.Hide;
        stateTime = 0f;
        hidePhase = 0;
        attackPhase = 0;
        forcedAttack = false;
        evading = false;
        reachRise = false;
        sight.enabled = false;
        cooldown = EliteTuning.Gap(Def.attackGap * .5f);
        SetHittable(false);
        // the nearest way out: the left or right edge, or the top
        Vector2 p = transform.position;
        float half = OffsideX;
        float dl = p.x + half, dr = half - p.x, dt = EliteSystem.ViewTop - p.y;
        hideSide = forcedSide >= 0 ? forcedSide : dt < dl && dt < dr ? 2 : dl <= dr ? 0 : 1;
        hideWait = forcedSide >= 0 || Script.LastExit != "" ? Script.LastExitSeconds : Def.hideSeconds;
        EliteSystem.Fx.Sparks(p, Def.EngineColor, 10);
        hideTo = hideSide == 2 ? new Vector2(p.x, EliteSystem.ViewTop + Def.cellWorldSize * .7f)
                               : new Vector2(hideSide == 0 ? -half : half, p.y);
    }

    void StepHide(float dt)
    {
        Perceive(dt);   // (it keeps its eye on the pilot, so it does not come back "lost")
        float speed = Def.speed * HideSpeedScale;
        Vector2 pos = transform.position;
        if (hidePhase == 1)
        {
            velocity = Vector2.zero;
            if (Leaving) { Vanish(); return; }
            hideLeft -= dt;
            // the dogfight: where it comes back is settled a beat ahead, and its shadow runs in before it (EntryShadows)
            if (Dogfight && !entryShadowCast && hideLeft <= EliteDogfight.ShadowLead)
            {
                EliteDogfight.PlanReentry(this, out reentryFrom, out reentryTo);
                reentryPlanned = entryShadowCast = true;
                // (always a full beat of warning: a short hide -- it was hurt off the board -- waits the beat out)
                hideLeft = EliteDogfight.ShadowLead;
                EliteDogfight.CastShadow(this, reentryFrom, reentryTo, hideLeft);
            }
            if (hideLeft <= 0f) BeginReentry();
        }
        else
        {
            Vector2 to = hideTo;
            Vector2 next = Vector2.MoveTowards(pos, to, speed * dt);
            velocity = dt > 0f ? (next - pos) / dt : Vector2.zero;
            transform.position = new Vector3(next.x, next.y, 0f);
            if ((next - to).sqrMagnitude < 1e-4f)
            {
                if (hidePhase == 0)
                {
                    if (Leaving) { Vanish(); return; }
                    hidePhase = 1; hideLeft = hideWait > 0f ? hideWait : Def.hideSeconds; velocity = Vector2.zero;
                }
                else EndHide();
            }
        }
        Face(dt);
        thrust = Mathf.Lerp(thrust, Mathf.Clamp01(velocity.magnitude / Mathf.Max(.1f, Def.speed)) * .8f + .25f, 1f - Mathf.Exp(-6f * dt));
    }

    // Back in: from a side other than the one it left by.
    void BeginReentry()
    {
        if (Dogfight && reentryPlanned)
        {
            // (the dogfight's way back in: the edge and the station it planned a beat ago)
            reentryPlanned = false;
            hideSide = 2;
            hidePhase = 2;
            hideTo = reentryTo;
            transform.position = new Vector3(reentryFrom.x, reentryFrom.y, 0f);
            return;
        }
        // (scripted: back in from the OPPOSITE side -- left <-> right, the top the top)
        int side = hideSide == 0 ? 1 : hideSide == 1 ? 0 : 2;
        var p = EliteSystem.Player;
        float edge = EliteSystem.RailEdge - Def.hullRadius - .6f;
        float y = Mathf.Lerp(EliteSystem.ViewBottom, EliteSystem.ViewTop, .62f);
        float half = OffsideX;
        Vector2 from, to;
        if (side == 2)
        {
            float x = Mathf.Clamp(p != null ? p.position.x : 0f, -edge, edge);
            from = new Vector2(x, EliteSystem.ViewTop + Def.cellWorldSize * .7f);
            to = new Vector2(x, ZoneY(EliteSystem.ViewTop - Def.hullRadius - 1.2f));
        }
        else
        {
            float sx = side == 0 ? -1f : 1f;
            from = new Vector2(sx * half, y);
            to = new Vector2(sx * edge, y);
        }
        hideSide = side;
        hidePhase = 2;
        hideTo = to;
        transform.position = new Vector3(from.x, from.y, 0f);
    }

    // On the board again, hittable and hunting; a short breath before its next attack.
    void EndHide()
    {
        offstage = false;
        State = EliteState.Follow;
        stateTime = 0f;
        SetHittable(true);
        escapeLeft = EscapeWindow;
        claim = transform.position;
        planIn = 0f;
        Physics2D.SyncTransforms();
        Brain.OnReturn();
    }

    // A roamer: untouchable (no collider, not a target) while outside the board, hittable again when it flies back in.
    void StepOffstage()
    {
        Vector2 p = transform.position;
        float r = Def.hullRadius;
        bool off = Mathf.Abs(p.x) > EliteSystem.RailEdge + r * .3f || p.y > EliteSystem.ViewTop + r * .5f || p.y < EliteSystem.ViewBottom - r * .5f;
        if (off == offstage) return;
        offstage = off;
        SetHittable(!off);
        if (!off) Physics2D.SyncTransforms();
    }

    // Placed at `p` outright, still (a roamer re-entering from the far side, out of sight).
    public void Warp(Vector2 p)
    {
        transform.position = new Vector3(p.x, p.y, 0f);
        velocity = Vector2.zero;
        claim = p;
        Physics2D.SyncTransforms();
    }

    // ---- IMovementFootprint (SpawnSpace) ---------------------------------------

    // Where it may be over the next moments: it holds its place in the
    // world (rising through the board at the scroll speed) plus its own
    // flight. SpawnSpace only reserves SteerHorizon of it; regular spawns
    // keep off that, the elite looks after itself after.
    public Rect SweptBounds(Vector2 center, Vector2 half, float from, float to)
    {
        float own = Mathf.Max(Def.speed, Def.dashSpeed) * to;
        return Rect.MinMaxRect(center.x - half.x - own, center.y - half.y - own,
                               center.x + half.x + own, center.y + half.y + own + SpawnSpace.ScrollSpeed * to);
    }

    public bool SelfSteering => true;

    // ISpawnShadow: the column it is flying -- hull-wide, from the ship to
    // where it means to be, and up the board as far as the scroll covers in
    // EliteEvasion.SpawnShadowSeconds. The spawner drops nothing new into it.
    public bool SpawnShadow(out Rect column)
    {
        column = default;
        float seconds = EliteEvasion.Enabled ? EliteEvasion.SpawnShadowSeconds : 0f;
        if (seconds <= 0f || !InPlay) return false;
        Vector2 p = transform.position;
        float pad = Def.hullRadius + EliteEvasion.SpawnShadowPad;
        // (towards where it is heading, but never a wide slab of the lane: a far goal is not a column)
        float toX = p.x + Mathf.Clamp(claim.x - p.x, -EliteEvasion.SpawnShadowLead, EliteEvasion.SpawnShadowLead);
        float toY = p.y + Mathf.Clamp(claim.y - p.y, -EliteEvasion.SpawnShadowLead, EliteEvasion.SpawnShadowLead);
        column = Rect.MinMaxRect(Mathf.Min(p.x, toX) - pad, Mathf.Min(p.y, toY) - Def.hullRadius,
                                 Mathf.Max(p.x, toX) + pad, Mathf.Max(p.y, toY) + Def.hullRadius + SpawnSpace.ScrollSpeed * seconds);
        return true;
    }

    // ---- direct control (tests, previews) ---------------------------------------

    public void ForceLiftOff() { if (State == EliteState.Parked) { stateTime = parkSeconds; } }
    // (a forced attack runs whatever is in its way: no hold, jink or break-off)
    public void ForceAttack() { if (State == EliteState.Follow || State == EliteState.Join) { State = EliteState.Follow; cooldown = 0f; escapeLeft = 0f; forcedAttack = true; BeginAttack(); } }
    public void SetSeen(Vector2 p) { seen = p; lastPlayer = p; follow = p; if (!aimLocked) aimSeen = p; havePlayer = true; lost = false; }
    public float ParkSeconds => parkSeconds;
}
