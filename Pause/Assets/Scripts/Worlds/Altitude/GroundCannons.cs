using System.Collections.Generic;
using UnityEngine;

// THE GROUND CANNONS, live (GroundCannonTuning: the knobs and the 18 types; CannonShells: a volley's numbers and its budget;
// docs/altitude-change.md). Stepped by AltitudeChange with the backdrop's SCALED dt: a PAUSE holds every cannon, charge, shell,
// reticle and timer exactly where it is, and when the world runs again nothing is replayed -- the same shells carry on.
//
// ON THE GROUND. Cannons stand on the world's own planner (BackdropDirector.GroundPlan): on the ground the type stands on in
// the world's story (CannonDef.on: a quay, a rooftop, a ledge, a ridge -- else its fallback, CannonDef.alt), where the planner is
// Free (no painted keep-out, no lane, no claimed footprint) and the world's own props are clear (GroundTaken). Each one CLAIMS its
// footprint, so the world's props, sites, worms, wanderers and whales keep clear of it exactly as they keep clear of each other.
// They live in a holder that is part of the ground plane (BackdropSet.AddToGround): drawn at root + k x their ground place and
// k x their size, like everything else down there -- pinned: they ride the ground, never slide, and leave with it.
//   GROUNDED   each is an emplacement, not a sticker: its PAD (the world's soft-edged footprint: a quay slab, a rock ring,
//              sandbags) under a CONTACT SHADOW down-right of the base (the backdrops' light is upper-left), the BASE, and the
//              TURRET on top, at the ground's own grade (GroundCannonTuning.DimFor: darker on a night variant).
//   READABLE   by CONTRAST, not size (user, playtest 2026-11-30: "i dont see the cannons anywhere" -- they were there, a
//              house-sized piece drawn at the ground's grade on busy ground): a crisp dark OUTLINE round the base and the
//              turret, the turret lit above the ground's grade (a rim of light), and a BEACON in the world's colour blinking
//              on every emplacement. The sizes are the world's (GroundCannonTuning.SizeFor) and stay as they are.
//   TURRETS    every turret -- long gun and tube battery alike -- turns on its base after its aim point (CannonAim), which
//              follows the ship: the guns look at you. A heavy turn (TurretTurnRate), drawn in TurretSteps headings; only
//              the turret turns, the pad, base, shadow and the base's outline stay put (the turret's outline and its
//              beacon are its children: they turn with it). Given the next salvo its muzzle GLINTS (GlintSeconds: the
//              beacon flares white at the muzzle tip), then it SNAPS onto where the ship will be a moment on
//              (CannonAim.Lead) and fires, locked there until the salvo has left: each shell leaves the barrel's tip
//              (MuzzleOf) along the barrel, with a flash at the tip and a kick back along the barrel (RecoilKick).
//
// IN THE AIR: THE BARRAGE. Salvo after salvo from the cannons in the firing band, all in one pool (CannonVolley), their
// shells ShotGap apart across every cannon combined -- .1 s at the start of the pass, .05 s by its end -- in spells
// (SalvoSeconds) with the elites' turn between them (EliteDogfight: no elite attacks while a spell is in the air, no spell
// starts while an elite's attack is live). Each shell is drawn from its muzzle (which rides the ground) to its landing point
// (which does not: it is a point of the play layer) with a streak behind it, small nearly all the way and rushing the camera
// at the end; its faint landing marker shows for the last MarkerSeconds. While a shell is Lethal its hitbox -- an
// "Enimey"-tagged trigger circle at the landing point, like an elite's shot -- is on, so a hit goes through
// collisionDetection like any other (hearts, shield, invulnerability, the safe roll, the boss entrance's guarantee). The
// pilot's weapons never see the cannons or the shells. Everything is pooled: a shot allocates nothing.
public static partial class GroundCannons
{
    public const string HitboxName = "CannonShellHit";

    class Cannon
    {
        public bool on;
        public CannonDef def;
        public float x; public double gy;
        public float rx, ry;
        public int foot = -1;
        public Transform root, turret;
        public SpriteRenderer sr, flash, pad, shadow, turretSr, beacon;
        public readonly SpriteRenderer[] outline = new SpriteRenderer[4], turretOutline = new SpriteRenderer[4];
        public int salvo;              // the pool's salvo number it fired last (it flashes as each of that salvo's shells leaves)
        public float blink;            // its beacon's phase (each emplacement blinks on its own beat)
        public CannonAim aim;          // a tracker's aim point (the laser dot)
        public float deg;              // the turret's heading (0: up the screen), exact
        public float drawn;            // ... as drawn (stepped while it turns, exact while it is locked)
        public float recoil;           // seconds of recoil kick left
        public bool afloat;            // it stands on its world's floating platform (placed on its fallback ground: water)
        public float charge = -1f;     // seconds into its charge (-1: idle)
        public float flashFor;         // seconds of muzzle flash left
        public int shots;              // volleys it has fired
        public int turn;               // when its last glint began (Charges then; -1: not yet): the next glint goes to the longest waiting
        public float fade = 1f;        // 0..1: seeded under the dive's clouds, it fades in
        public Art art;                // its type's sprites (resolved once, when it is placed)
        public bool wrecked;           // a shot-down elite crashed onto it: dead for the rest of the pass (GroundCannons.Wrecks)
        public float smokeIn;          // ... the next smoke puff off its wreck
        public float cool;             // seconds of its COOL frame left (its mouths glowing after a shot)
        public int frame;              // the strip cell drawn this frame (GroundCannonTuning.Frame*)
        public float turning;          // how fast its turret turned this frame (deg/s): the AIM cell while it slews
    }

    class Art { public Sprite[] cannon, turret, shell, flash, pad, afloat; public Color glow; }

    static readonly Cannon[] cannons = new Cannon[GroundCannonTuning.Pool];
    static readonly CannonVolley volley = new CannonVolley();
    // The current world's sprites, by the type's index (1..PerWorld): no key is built to look one up.
    static readonly Art[] worldArt = new Art[GroundCannonTuning.PerWorld + 1];
    static string artWorld;
    static readonly System.Random rng = new System.Random(90210);
    static Sprite[] reticleFrames, dotFrames;
    static SpriteRenderer dotSr;
    static BackdropSet owner;
    static Transform holder, air;
    static SpriteRenderer[] shellSr, ringSr, discSr, trailASr, trailBSr, shadowSr, haloSr, coreSr, inkSr;   // (inkSr: four a slot)
    static GameObject[] hitbox;
    static CircleCollider2D[] hitCol;
    static int slotsBuilt;             // shell slots (renderers and hitbox) built so far
    static int prepStep = -1;          // the warm-up's next step (-1: not asked)
    static string prepWorld;
    static double retryAt;             // a placement that found no room is not tried again until the ground has moved to here
    static bool needSync;
    static Cannon firing;              // the cannon whose muzzle is glinting: the next salvo's
    static float volleyIn;             // seconds until the next cannon's glint may start
    static float hostileFor, spellLeft;
    static bool inSpell;
    static Vector2 shipWas, shipVel;
    static bool shipKnown;
    static int placed, typeTurn;
    static bool wasHostile;

    // Tests / previews.
    public static CannonVolley Volley => volley;
    public static int Placed => placed;
    public static int Volleys { get; private set; }
    public static int Charges { get; private set; }
    public static int PlayerHits { get; private set; }
    public static Transform Holder => holder;
    public static bool Busy => firing != null || inSpell || volley.Threat;
    // 0 as the pass turns hostile .. 1 at its end: the gap between shells, the size of a salvo, the length of a spell.
    public static float Intensity => Mathf.Clamp01(hostileFor / GroundCannonTuning.RampSeconds);
    public static int Spells { get; private set; }          // spells of fire begun
    public static int ShellsFired { get; private set; }     // shells fired (after the budget)
    public static int MostInView { get; private set; }      // the most cannons drawn inside the view at once
    public static int MostInAir { get; private set; }       // the most shells in the pool at once
    // The pass's numbers in one line (AltitudeChange logs it in development builds as the pass ends): since BeginPass.
    static int basePlaced, baseVolleys, baseSpells, baseFired, baseHits, baseLaid, baseDropped, baseDuds;
    public static void BeginPass()
    {
        basePlaced = placed; baseVolleys = Volleys; baseSpells = Spells; baseFired = ShellsFired; baseHits = PlayerHits;
        baseLaid = CannonVolley.TotalLaid; baseDropped = CannonVolley.TotalDropped; baseDuds = CannonVolley.TotalDuds;
        MostInView = 0; MostInAir = 0;
    }
    // The share of the shells laid out since BeginPass that the fairness budget took out (dropped before firing, or duds).
    public static float DropRate
    {
        get
        {
            int laid = CannonVolley.TotalLaid - baseLaid;
            return laid > 0 ? (CannonVolley.TotalDropped - baseDropped + CannonVolley.TotalDuds - baseDuds) / (float)laid : 0f;
        }
    }
    public static string PassReport()
    {
        int laid = CannonVolley.TotalLaid - baseLaid, dropped = CannonVolley.TotalDropped - baseDropped, duds = CannonVolley.TotalDuds - baseDuds;
        return "cannons placed " + (placed - basePlaced) + ", most in view at once " + MostInView + ", on the ground now " + ActiveCannons + "; salvos " + (Volleys - baseVolleys) +
               " in " + (Spells - baseSpells) + " spells, shells fired " + (ShellsFired - baseFired) + " (most in the air " + MostInAir + "); fairness budget: " + dropped +
               " dropped + " + duds + " duds of " + laid + " laid (" + (100f * DropRate).ToString("F1") + "%); hits on the ship " + (PlayerHits - baseHits);
    }
    // Tests: the pilot (position) and its lane instead of the game's; the loop factor instead of LoopDifficulty's.
    public static System.Func<Vector2> ShipOverride;
    public static System.Func<Vector3> LaneOverride;      // (half-width, zone bottom, zone top)
    public static System.Func<float> LoopOverride;
    public static System.Func<bool> AllowOverride;

    public static int ActiveCannons
    {
        get { int n = 0; foreach (var c in cannons) if (c != null && c.on) n++; return n; }
    }

    // The live cannons' footprints (ground coordinates) and drawn places (tests).
    public static bool CannonAt(int i, out float x, out double gy, out float rx, out float ry, out Transform root, out CannonDef def)
    {
        x = 0f; gy = 0.0; rx = ry = 0f; root = null; def = null;
        if (i < 0 || i >= cannons.Length || cannons[i] == null || !cannons[i].on) return false;
        var c = cannons[i];
        x = c.x; gy = c.gy; rx = c.rx; ry = c.ry; root = c.root; def = c.def;
        return true;
    }

    // ---- art ----

    static Sprite[] Slice(string path, int cells, float pixelsPerUnit)
    {
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        int w = tex.width / cells;
        var frames = new Sprite[cells];
        for (int i = 0; i < cells; i++)
        {
            frames[i] = Sprite.Create(tex, new Rect(i * w, 0, w, tex.height), new Vector2(.5f, .5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            frames[i].name = tex.name + "_" + i;
        }
        return frames;
    }

    static Art ArtFor(CannonDef d)
    {
        if (d.world != artWorld) { ReleaseArt(); artWorld = d.world; }
        var a = worldArt[d.index];
        if (a != null) return a;
        a = new Art
        {
            // (one sprite unit = the whole cell: the drawn size is set by the scale, never by the pixel count)
            cannon = Slice(d.BaseArt, 1, 128f),
            turret = Slice(d.TurretArt, GroundCannonTuning.TurretFrames, 128f),
            shell = Slice(d.ShellArt, 4, 64f),
            flash = Slice(d.FlashArt, 3, 96f),
            pad = Slice(d.PadArt, 1, 128f),      // (192 px at the base's 128 px a unit: PadScale x the cannon's width)
            afloat = d.world == "Tide" ? Slice(d.AfloatPadArt, 1, 128f) : null,   // (only Tide has a floating platform: no missing-path probe elsewhere)
            glow = d.glow,
        };
        worldArt[d.index] = a;
        return a;
    }

    // ArtWarm: the textures a world's cannons use, loaded in the background during its level (they are wanted last, at the
    // pass before the boss), so the warm-up below only slices sprites out of textures that are already resident.
    public static void WarmPaths(string world, List<string> into)
    {
        if (into == null || GroundCannonTuning.Count(world) == 0) return;
        for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
        {
            var d = GroundCannonTuning.For(world, i);
            if (d == null) continue;
            into.Add(d.BaseArt); into.Add(d.TurretArt); into.Add(d.ShellArt);
            if (i == 1) { into.Add(d.FlashArt); into.Add(d.PadArt); if (world == "Tide") into.Add(d.AfloatPadArt); }
        }
        into.Add("Altitude/reticle");
        into.Add("Altitude/laser_dot");
    }

    // WorldArtCaches (the world is left) and Reset: the sliced sprites go; their textures are the asset sweep's.
    public static void ReleaseArt()
    {
        for (int i = 0; i < worldArt.Length; i++)
        {
            var a = worldArt[i];
            if (a == null) continue;
            foreach (var frames in new[] { a.cannon, a.turret, a.shell, a.flash, a.pad, a.afloat })
                if (frames != null) foreach (var f in frames) if (f != null) BossUtil.Kill(f);
            worldArt[i] = null;
        }
        foreach (var frames in new[] { reticleFrames, dotFrames })
            if (frames != null) foreach (var f in frames) if (f != null) BossUtil.Kill(f);
        reticleFrames = dotFrames = null;
        artWorld = null;
    }

    // THE WARM-UP. The warning is up ("DESCENDING", two seconds before the dive): from here one small step a frame -- one
    // cannon type's sprites, then the shared reticle and laser dot, then the shell slots a few at a time -- so neither the
    // warning's frame nor the dive's first frame carries the whole set-up. Whatever is still missing when the first cannon is
    // placed (a test or a developer jump straight into the pass) is finished there and then.
    public static void Prepare(string world)
    {
        if (prepWorld == world && prepStep >= 0) return;
        prepWorld = world;
        prepStep = 0;
        AltitudeSfx.Warm();
    }

    public const int SlotsPerFrame = 3;
    public static bool Warmed => prepStep > GroundCannonTuning.PerWorld + 1 && slotsBuilt >= GroundCannonTuning.MaxShells;

    static void WarmStep(BackdropSet set)
    {
        if (prepStep < 0 || set == null || set.Spec.world != prepWorld) return;
        if (prepStep < GroundCannonTuning.PerWorld)
        {
            var d = GroundCannonTuning.For(prepWorld, prepStep + 1);
            if (d != null) ArtFor(d);
            prepStep++;
        }
        else if (prepStep == GroundCannonTuning.PerWorld)
        {
            if (reticleFrames == null) reticleFrames = Slice("Altitude/reticle", 2, 128f);
            if (dotFrames == null) dotFrames = Slice("Altitude/laser_dot", 2, 64f);
            var warmFill = Fill;
            prepStep++;
        }
        else if (prepStep == GroundCannonTuning.PerWorld + 1)
        {
            EnsureRoots(set);
            prepStep++;
        }
        else if (slotsBuilt < GroundCannonTuning.MaxShells) BuildSlots(SlotsPerFrame);
    }

    // The landing-shadow disc (the reticle strip's second cell), for anything else that needs a soft dark disc on the ground.
    public static Sprite ReticleDisc
    {
        get
        {
            if (reticleFrames == null) reticleFrames = Slice("Altitude/reticle", 2, 128f);
            return reticleFrames != null ? reticleFrames[1] : null;
        }
    }

    public static bool Afloat(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].afloat; }

    public static bool ArtComplete(string world)
    {
        if (reticleFrames == null) reticleFrames = Slice("Altitude/reticle", 2, 128f);
        if (dotFrames == null) dotFrames = Slice("Altitude/laser_dot", 2, 64f);
        if (reticleFrames == null || dotFrames == null) return false;
        for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
        {
            var d = GroundCannonTuning.For(world, i);
            if (d == null) return false;
            var a = ArtFor(d);
            if (a.cannon == null || a.turret == null || a.shell == null || a.flash == null || a.pad == null) return false;
        }
        return true;
    }

    // ---- one frame ----

    public static void Step(BackdropSet set, AltitudePass pass, float dt)
    {
        if (set != owner) { Teardown(); owner = set; }
        if (set == null || set.Director == null) return;
        var planner = set.Director.GroundPlan;
        if (planner == null || !planner.Ready) return;
        bool hostile = pass.Hostile && AltitudeTuning.Enabled;
        // cannons come in from the dive on (so the first is in view when the ship levels out) and stop coming at the wind-down
        bool placing = AltitudeTuning.Enabled && !pass.PassOver && (pass.Phase == AltitudePhase.Dive || hostile || (pass.StaysLow && pass.Phase == AltitudePhase.Low));
        if (pass.Phase == AltitudePhase.Warn && dt > 0f) WarmStep(set);
        if (placing || ActiveCannons > 0 || volley.Busy)
        {
            Ensure(set);
            // (only while the world runs: a PAUSE places nothing and searches nothing)
            if (placing && dt > 0f && planner.Travel >= retryAt) Place(set, planner, pass);
            Ride(set, planner, dt);
        }
        if (hostile && !wasHostile) volleyIn = Mathf.Min(volleyIn > 0f ? volleyIn : GroundCannonTuning.FirstVolleySeconds, GroundCannonTuning.FirstVolleySeconds);
        wasHostile = hostile;
        Fire(set, hostile, dt);
        Fly(dt);
        StepWrecks(set, dt);
        StepPuffs(dt);
        StepBooms(dt);
        // the rumble bed under the barrage: up with a spell in the air, louder as the pass goes on, out when the guns hold
        AltitudeSfx.Rumble(dt > 0f && hostile && (inSpell || volley.Threat) ? .45f + .55f * Intensity : 0f);
    }

    // Everything the cannons draw with, finished now if the warm-up has not got there.
    static void Ensure(BackdropSet set)
    {
        EnsureRoots(set);
        if (slotsBuilt < GroundCannonTuning.MaxShells) BuildSlots(GroundCannonTuning.MaxShells);
        if (reticleFrames == null) reticleFrames = Slice("Altitude/reticle", 2, 128f);
        if (dotFrames == null) dotFrames = Slice("Altitude/laser_dot", 2, 64f);
    }

    static void EnsureRoots(BackdropSet set)
    {
        if (holder != null) return;
        holder = new GameObject("AltitudeCannons").transform;
        holder.SetParent(set.Root, false);
        set.AddToGround(holder);
        air = new GameObject("AltitudeShells").transform;
        air.SetParent(set.Root, false);
        int n = GroundCannonTuning.MaxShells;
        shellSr = new SpriteRenderer[n]; ringSr = new SpriteRenderer[n]; discSr = new SpriteRenderer[n];
        trailASr = new SpriteRenderer[n]; trailBSr = new SpriteRenderer[n]; shadowSr = new SpriteRenderer[n];
        haloSr = new SpriteRenderer[n]; coreSr = new SpriteRenderer[n]; inkSr = new SpriteRenderer[n * InkDirs.Length];
        // the airbursts' pool: smoke puff, shrapnel ring, flash (built once with the roots: a burst allocates nothing)
        for (int i = 0; i < puffs.Length; i++)
        {
            puffs[i] = default(PuffState);
            puffSmoke[i] = Renderer(air, "BurstSmoke", GroundCannonTuning.ReticleOrder + 2);
            puffRing[i] = Renderer(air, "BurstRing", GroundCannonTuning.ReticleOrder + 3);
            puffFlash[i] = Renderer(air, "BurstFlash", GroundCannonTuning.ShellNearOrder + 1);
        }
        BuildWrecks();
        hitbox = new GameObject[n]; hitCol = new CircleCollider2D[n];
        slotsBuilt = 0;
    }

    // The next `count` shell slots: shell, landing disc and ring renderers, and (in play) the slot's hitbox, its collider off.
    static void BuildSlots(int count)
    {
        if (air == null) return;
        for (int k = 0; k < count && slotsBuilt < GroundCannonTuning.MaxShells; k++)
        {
            int i = slotsBuilt++;
            shadowSr[i] = Filled(Renderer(air, SlotNames[5], GroundCannonTuning.ShellFarOrder - 3));
            trailBSr[i] = Filled(Renderer(air, SlotNames[4], GroundCannonTuning.ShellFarOrder));
            trailASr[i] = Filled(Renderer(air, SlotNames[3], GroundCannonTuning.ShellFarOrder));
            haloSr[i] = Renderer(air, SlotNames[6], GroundCannonTuning.ShellFarOrder - 2);
            for (int k2 = 0; k2 < InkDirs.Length; k2++) inkSr[i * InkDirs.Length + k2] = Filled(Renderer(air, SlotNames[7], GroundCannonTuning.ShellFarOrder - 1));
            shellSr[i] = Renderer(air, SlotNames[0], GroundCannonTuning.ShellFarOrder);
            coreSr[i] = Renderer(air, SlotNames[8], GroundCannonTuning.ShellFarOrder + 1);
            discSr[i] = Renderer(air, SlotNames[1], GroundCannonTuning.ReticleOrder);
            ringSr[i] = Renderer(air, SlotNames[2], GroundCannonTuning.ReticleOrder + 1);
            if (Application.isPlaying) MakeHitbox(i);
        }
    }
    static readonly string[] SlotNames = { "Shell", "Disc", "Ring", "Streak", "StreakTail", "ShellShadow", "ShellHalo", "ShellInk", "ShellCore" };

    static void MakeHitbox(int i)
    {
        hitbox[i] = new GameObject(HitboxName);
        hitbox[i].tag = "Enimey";
        hitbox[i].transform.SetParent(air, false);
        hitCol[i] = hitbox[i].AddComponent<CircleCollider2D>();
        hitCol[i].isTrigger = true;
        hitCol[i].enabled = false;
    }

    // The flat fill (Shaders/Resources/AltitudeFill): the outline copies and the streaks are drawn in ONE colour, the sprite
    // giving only its shape. (No shader: they fall back to the sprite tinted, as any SpriteRenderer.)
    static Material fill;
    public static Material Fill
    {
        get
        {
            if (fill == null)
            {
                var shader = Resources.Load<Shader>("AltitudeFill");
                if (shader != null) fill = new Material(shader) { name = "AltitudeFill" };
            }
            return fill;
        }
    }
    static SpriteRenderer Filled(SpriteRenderer sr) { var m = Fill; if (m != null) sr.sharedMaterial = m; return sr; }

    static SpriteRenderer Renderer(Transform parent, string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    // ---- on the ground ----

    // The view's half-height in ground units (the ground is drawn GroundScale x larger).
    static float GroundHalfH(BackdropSet set) { return set.HalfHeight / Mathf.Max(1f, set.GroundScale); }
    static float GroundHalfW(BackdropSet set) { return set.HalfWidth / Mathf.Max(1f, set.GroundScale); }

    // The ground crawls (a planet's ground rate is ~.3-.5 ground units a second: about one view in a whole pass), so cannons
    // cannot ride in from above in time. The first three -- one of each of the world's types -- are SEEDED straight into the
    // view at the middle of the dive, where the cloud is thickest (AltitudeClouds' punch), and fade in under it: one low in the firing band, one
    // high in it, one just above the view. After that one more comes in above the view each time the newest has ridden down
    // into it (a long pass: a low boss world's).
    static void Place(BackdropSet set, GroundPlanner planner, AltitudePass pass)
    {
        float top = GroundHalfH(set);
        if (!seeded)
        {
            if (pass.Phase == AltitudePhase.Dive && pass.MoveProgress < SeedAt) return;
            seeded = true;
            // (a lot of guns: as many as each band's ground takes, up to SeedPerBand)
            for (int k = 0; k < SeedPerBand; k++) PlaceOne(set, planner, top * .12f, top * .42f, true);
            for (int k = 0; k < SeedPerBand; k++) PlaceOne(set, planner, top * .5f, top * .82f, true);
            if (!PlaceOne(set, planner, top + GroundCannonTuning.MaxSize * .7f, top + GroundCannonTuning.MaxSize * .7f + 1.6f, false)) retryAt = planner.Travel + RetryTravel;
            return;
        }
        double newest = double.NegativeInfinity;
        for (int i = 0; i < cannons.Length; i++)
            if (cannons[i] != null && cannons[i].on) newest = System.Math.Max(newest, cannons[i].gy);
        // (another row comes in as soon as the newest has nearly reached the view, not once it is well inside it)
        if (newest > planner.Travel + top * RefillAt) return;
        // (no room in the rows just above the view: the search is not repeated until the ground has moved on a little)
        bool any = false;
        for (int k = 0; k < RowPerPlace; k++) any |= PlaceOne(set, planner, top + GroundCannonTuning.MaxSize * .7f, top + GroundCannonTuning.MaxSize * .7f + 1.6f, false);
        if (!any) retryAt = planner.Travel + RetryTravel;
    }
    // (user, 2026-12-08: "a lot more cannons" low: was one cannon a band, and a new one only once the newest was .7 into the view)
    public const int SeedPerBand = 3, RowPerPlace = 3;
    public const float RefillAt = 1.05f;
    public const float RetryTravel = .3f;
    // the exhaustive search's step (ground units) over a story loop's gun ground: fine enough for its smallest disc (~.1 u of room)
    public const float GunScanStep = .06f;
    // Spread out: no cannon within MinSpacing of another (a battery on the quay, one on the mole, one on the hill: never a clump).
    static bool Crowded(float x, double gy)
    {
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on) continue;
            float dx = c.x - x, dy = (float)(c.gy - gy);
            if (dx * dx + dy * dy < GroundCannonTuning.MinSpacing * GroundCannonTuning.MinSpacing) return true;
        }
        return false;
    }
    // of the dive: the cloud banks are going past the ship and the whiteout is coming (AltitudeClouds.PunchAt .5), so the seeded
    // cannons fade in under the thickest cloud and are whole as it clears
    public const float SeedAt = .44f;
    public const float FadeInSeconds = .7f;
    static bool seeded;

    // One cannon of the next type in the ground rows [yLo, yHi] (root-local), on its own ground, free and clear. False: no room there.
    static bool PlaceOne(BackdropSet set, GroundPlanner planner, float yLo, float yHi, bool fadeIn)
    {
        int free = -1;
        for (int i = 0; i < cannons.Length && free < 0; i++) if (cannons[i] == null || !cannons[i].on) free = i;
        if (free < 0) return false;
        string world = set.Spec.world;
        var def = GroundCannonTuning.For(world, GroundCannonTuning.TypeAt(typeTurn));
        if (def == null) return false;
        var a = ArtFor(def);
        if (a.cannon == null && AltitudeChange.Playing) return false;   // (art not installed: no cannon)
        var footprint = GroundCannonTuning.Rule(def);
        float size = GroundCannonTuning.SizeFor(world);
        float rx = GroundPlanner.HalfX(footprint, size), ry = GroundPlanner.HalfY(footprint, size);
        float xr = Mathf.Max(.2f, Mathf.Min(GroundHalfW(set) - size, 2.3f));
        double lo = planner.GroundY(yLo), hi = planner.GroundY(yHi);
        if (set.Director.GunGroundOnly) return PlaceOnGuns(set, planner, free, def, a, size, rx, ry, xr, lo, hi, fadeIn);
        // WHERE, in order (each tier tried a few times before the next):
        //   0  its story ground, clear of the painted keep-outs
        //   1  its story ground INSIDE a painted keep-out area -- the painted place itself: a rooftop of the drowned city, a park
        //      in the swallowed one -- with the whole footprint on that ground (never half on a street or the water)
        //   2  its fallback ground beside the ground it should be near (Verdant: the jungle edge), clear of the keep-outs
        //   3  its fallback ground anywhere, clear of the keep-outs
        //   4  its fallback ground inside a keep-out area, wholly on it -- land only: a cannon never goes afloat among painted hulls
        // Always free of every claimed footprint and lane, clear of the world's live props, and MinSpacing from the other cannons.
        for (int t = 0; t < 14; t++)
        {
            int tier = t < 4 ? 0 : t < 7 ? 1 : t < 9 ? 2 : t < 11 ? 3 : 4;
            bool story = tier < 2, inside = tier == 1 || tier == 4;
            if (!story && def.alt == GroundClass.None) return false;
            if (tier == 4 && (def.alt & GroundClass.Water) != 0) return false;
            var rule = GroundCannonTuning.Rule(def, !story);
            if (tier >= 3) rule.near = GroundClass.None;
            if (inside) { rule.need = 1f; rule.near = GroundClass.None; }
            float x; double gy;
            var keepOut = planner.KeepOut;
            // (only the painted discs are set aside: Free still holds every claim and lane; a world with gun ground searches only that,
            // spread out from the others -- found, not stumbled on: 48 random tries over a band hit a few small discs a few times in a hundred)
            bool search = inside && set.Director.HasGunGround;
            if (inside) planner.KeepOut = search ? (cx, cy, crx, cry) => set.Director.GroundPropsTaken(cx, cy, crx, cry) || Crowded(cx, cy) : (System.Func<float, double, float, float, bool>)null;
            bool found = search ? OnRing(set.Director.Guns, planner, rule, size, xr, lo, hi, out x, out gy)
                                : planner.Find(rule, size, -xr, xr, lo, hi, rng, out x, out gy, 48);
            planner.KeepOut = keepOut;
            if (!found) { t = tier == 0 ? 3 : tier == 1 ? 6 : tier == 2 ? 8 : tier == 3 ? 10 : 13; continue; }
            if ((inside ? set.Director.GroundPropsTaken(x, gy, rx, ry) : set.Director.GroundTaken(x, gy, rx, ry)) || Crowded(x, gy)) continue;
            int foot = planner.Claim(x, gy, rx, ry);
            if (foot < 0) return false;
            // (on its fallback ground with a floating pad to stand on -- Tide on water: the moored platform, not the quay slab)
            Spawn(set, planner, free, def, a, size, x, gy, rx, ry, foot, !story && (def.alt & GroundClass.Water) != 0 && a.afloat != null, fadeIn);
            return true;
        }
        return false;
    }

    // THE STORY'S GUN GROUND (BackdropDirector.GunGroundOnly: a story loop that names where its guns stand -- GunGround, every disc with its
    // story reason): one cannon of the next type in the rows [lo, hi], on those discs and nowhere else -- its whole footprint inside one
    // disc and wholly on its story ground (need 1), else wholly on its land fallback (never afloat: the story put the guns on firm ground
    // or a deck) -- clear of the world's live props (GunTaken), every claimed footprint and lane, and MinSpacing from the other cannons.
    // The painted keep-outs are set aside for the search: a disc may lie on the painted place itself (a rooftop, a quay, a levee).
    // Searched, not stumbled on: 48 random tries, then the exhaustive Scan. False: no room on the gun ground there.
    static bool PlaceOnGuns(BackdropSet set, GroundPlanner planner, int free, CannonDef def, Art a, float size, float rx, float ry, float xr, double lo, double hi, bool fadeIn)
    {
        float x; double gy; bool story;
        if (!GunSpot(set.Director, planner, def, size, xr, lo, hi, null, out x, out gy, out story)) return false;
        int foot = planner.Claim(x, gy, rx, ry);
        if (foot < 0) return false;
        Spawn(set, planner, free, def, a, size, x, gy, rx, ry, foot, false, fadeIn);
        return true;
    }

    // The gun-ground search (PlaceOnGuns, and AltitudeLowPassTest's replay with `crowded` for its own seeds: null = the live cannons).
    public static bool GunSpot(BackdropDirector dir, GroundPlanner planner, CannonDef def, float size, float xr, double lo, double hi,
                               System.Func<float, double, bool> crowded, out float x, out double gy, out bool story)
    {
        x = 0f; gy = 0.0; story = false;
        if (dir == null || planner == null || !dir.HasGunGround) return false;
        var crowd = crowded ?? new System.Func<float, double, bool>(Crowded);
        var keepOut = planner.KeepOut;
        for (int tier = 0; tier < 2; tier++)
        {
            GroundClass on = tier == 0 ? def.on : def.alt & GroundClass.Land;
            if (on == GroundClass.None) continue;
            var rule = new PieceRule(on, 1f, GroundCannonTuning.Core);
            float rx = GroundPlanner.HalfX(rule, size), ry = GroundPlanner.HalfY(rule, size);
            planner.KeepOut = (cx, cy, crx, cry) => dir.GunTaken(cx, cy, crx, cry) || crowd(cx, cy);
            bool found = OnRing(dir.Guns, planner, rule, size, xr, lo, hi, out x, out gy);
            planner.KeepOut = keepOut;
            if (!found || dir.GunTaken(x, gy, rx, ry) || crowd(x, gy)) continue;
            story = tier == 0;
            return true;
        }
        return false;
    }

    // ON THE RING (user, playtest 2026-12-01: a Hollin Bank stack's cannon "not centred in the ring", low-right and partly off it).
    // A story disc is the painted place a gun stands in -- a stack's gun pit, a deck's ring, a barge's mount -- so the cannon stands
    // at the disc's CENTRE, not wherever its footprint happens to fit inside the disc (a random spot up to ~10 texels off it, which
    // a 40 texel turret on a painted pit reads as off its mount). The discs whose centre lies in the band (any order: rng), the
    // centre itself first (any disc reaching into the rows [lo, hi]); a disc whose exact centre is a hair off its story ground takes the nearest spot round it its footprint
    // is accepted at (RingSteps rings of RingStep). Free holds every claim, lane and the caller's KeepOut (the props, the others).
    public const float RingStep = .012f;    // ground units: ~1.5 texels of an 896 px tile 7.3 u wide
    public const int RingSteps = 8;
    static bool OnRing(GunGround guns, GroundPlanner planner, PieceRule rule, float size, float xr, double lo, double hi, out float x, out double gy)
    {
        x = 0f; gy = 0.0;
        if (guns == null || guns.Count == 0) return false;
        float rx = GroundPlanner.HalfX(rule, size), ry = GroundPlanner.HalfY(rule, size);
        int n = guns.Count, start = rng.Next(n);
        for (int j = 0; j < n; j++)
        {
            // (a disc counts where any of it is in the rows: the search it replaces put a footprint anywhere in a disc in reach)
            int i = (start + j) % n;
            float reach = guns.Discs[i].r * planner.Tile.TileWidth / guns.TileW;
            float cx; double cy;
            // (and a ring's search radius across: Hollin Bank's shelf stacks stand at the lane's very edge, one 0.0005 u past xr)
            float side = xr + RingStep * RingSteps;
            if (!guns.CentreIn(planner, i, -side, side, lo - reach, hi + reach, out cx, out cy)) continue;
            for (int r = 0; r <= RingSteps; r++)
            {
                int around = r == 0 ? 1 : 8 * r;
                for (int a = 0; a < around; a++)
                {
                    float ang = a * (2f * Mathf.PI / around);
                    float px = cx + Mathf.Cos(ang) * r * RingStep;
                    double py = cy + Mathf.Sin(ang) * r * RingStep;
                    if (!planner.Free(px, py, rx, ry)) continue;
                    // (the disc IS the story's vetted gun ground -- the caller's KeepOut holds the whole footprint inside it -- so
                    // dry is enough: the mask's coarse cells round a small pit or deck can refuse its very centre)
                    if (!planner.Accepts(rule, px, py, size) && planner.Match(px, py, rx, ry, GroundClass.Water) > 0f) continue;
                    x = px; gy = py;
                    return true;
                }
            }
        }
        return false;
    }

    // A placed cannon: its emplacement drawn on its footprint (claimed: `foot`), turned toward the ship's row.
    static void Spawn(BackdropSet set, GroundPlanner planner, int free, CannonDef def, Art a, float size, float x, double gy, float rx, float ry, int foot, bool afloat, bool fadeIn)
    {
        var c = cannons[free] ?? (cannons[free] = new Cannon());
        if (c.root == null)
        {
            c.root = new GameObject("Cannon" + free).transform;
            c.root.SetParent(holder, false);
            c.pad = Renderer(c.root, "Pad", GroundCannonTuning.Order);
            c.shadow = Renderer(c.root, "Shadow", GroundCannonTuning.Order + 1);
            c.sr = c.root.gameObject.AddComponent<SpriteRenderer>();
            c.sr.sortingOrder = GroundCannonTuning.Order + 3;
            c.turretSr = Renderer(c.root, "Turret", GroundCannonTuning.Order + 5);
            c.turret = c.turretSr.transform;
            // the outline: four copies of the sprite a hair off it, up, down, left and right, behind it
            for (int o = 0; o < 4; o++)
            {
                Vector3 off = OutlineOffsets[o] * GroundCannonTuning.OutlineWidth;
                c.outline[o] = Filled(Renderer(c.root, OutlineNames[o], GroundCannonTuning.Order + 2));
                c.outline[o].transform.localPosition = off;
                c.turretOutline[o] = Filled(Renderer(c.turret, OutlineNames[o], GroundCannonTuning.Order + 4));
                c.turretOutline[o].transform.localPosition = off;
            }
            c.flash = Renderer(c.turret, "Flash", GroundCannonTuning.Order + 6);
            c.beacon = Renderer(c.turret, "Beacon", GroundCannonTuning.Order + 7);
            c.shadow.transform.localPosition = new Vector3(GroundCannonTuning.ShadowOffset * .6f, -GroundCannonTuning.ShadowOffset, 0f);
            c.shadow.transform.localScale = Vector3.one * 1.08f;
        }
        c.art = a;
        c.on = true; c.def = def; c.x = x; c.gy = gy; c.rx = rx; c.ry = ry; c.foot = foot;
        c.charge = -1f; c.flashFor = 0f; c.shots = 0; c.turn = -1; c.fade = fadeIn ? 0f : 1f; c.salvo = 0; c.blink = free * .37f;
        c.root.gameObject.SetActive(true);
        c.root.localScale = new Vector3(size, size, 1f);
        c.sr.sprite = a.cannon != null ? a.cannon[0] : null;
        c.afloat = afloat;
        c.pad.sprite = c.afloat ? a.afloat[0] : a.pad != null ? a.pad[0] : null;
        c.shadow.sprite = ReticleDisc;
        c.turretSr.sprite = a.turret != null ? a.turret[0] : null;
        for (int o = 0; o < 4; o++)
        {
            c.outline[o].sprite = c.sr.sprite; c.turretOutline[o].sprite = c.turretSr.sprite;
            c.outline[o].enabled = c.sr.sprite != null; c.turretOutline[o].enabled = c.turretSr.sprite != null;
        }
        c.beacon.sprite = a.flash != null ? a.flash[0] : null;
        c.pad.enabled = c.pad.sprite != null; c.shadow.enabled = c.shadow.sprite != null; c.turretSr.enabled = c.turretSr.sprite != null;
        c.beacon.enabled = c.beacon.sprite != null;
        c.root.localPosition = new Vector3(x, planner.Y(gy), 0f);
        // it starts looking straight down the lane at the ship's row
        Vector2 ship = Ship(); float laneHalf = Lane().x;
        c.aim = new CannonAim { dot = new Vector2(Mathf.Clamp(c.root.position.x, -laneHalf, laneHalf), ship.y) };
        c.recoil = 0f; c.wrecked = false; c.smokeIn = 0f;
        Upright(c);
        c.deg = Stepped(Heading(c.aim.dot - (Vector2)c.root.position, 0f));
        Turn(c, 0f);
        Paint(set, c, 0);
        placed++; typeTurn++;
    }

    static void Ride(BackdropSet set, GroundPlanner planner, float dt)
    {
        float halfH = GroundHalfH(set), halfW = GroundHalfW(set);
        float bottom = -halfH - GroundCannonTuning.MaxSize;
        int inView = 0;
        Vector2 ship = Ship(); float laneHalf = Lane().x;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on) continue;
            float y = planner.Y(c.gy);
            c.root.localPosition = new Vector3(c.x, y, 0f);
            if (y < bottom && c != firing) { Release(planner, c); continue; }
            if (Mathf.Abs(y) < halfH && Mathf.Abs(c.x) < halfW) inView++;
            if (c.fade < 1f) c.fade = Mathf.Min(1f, c.fade + dt / FadeInSeconds);
            if (c.flashFor > 0f) c.flashFor -= dt;
            c.blink += dt;
            if (c.recoil > 0f) c.recoil = Mathf.Max(0f, c.recoil - dt);
            if (c.cool > 0f) c.cool = Mathf.Max(0f, c.cool - dt);
            if (c.wrecked) { Smoulder(c, dt); Paint(set, c, GroundCannonTuning.FrameWreck); continue; }   // (dead: it neither turns nor fires)
            // the turret: every turret turns after its aim point, which follows the ship (the firing one's is laid by Fire)
            if (c != firing && dt > 0f) c.aim.Idle(dt, ship, laneHalf);
            Turn(c, dt);
            Paint(set, c, FrameOf(c));
        }
        if (inView > MostInView) MostInView = inView;
    }

    // ITS ANIMATION: the strip cell for what it is doing (GroundCannonTuning.Frame*).
    static int FrameOf(Cannon c)
    {
        if (c.wrecked) return GroundCannonTuning.FrameWreck;
        if (c.flashFor > 0f) return GroundCannonTuning.FrameFire;
        if (c == firing) return c.aim.clock < c.aim.Length * GroundCannonTuning.ChargeShare ? GroundCannonTuning.FrameCharge : GroundCannonTuning.FrameGlint;
        if (c.cool > 0f) return GroundCannonTuning.FrameCool;
        if (c.turning > GroundCannonTuning.AimTurnRate) return GroundCannonTuning.FrameAim;
        return c.blink % GroundCannonTuning.HumEvery < GroundCannonTuning.HumOn ? GroundCannonTuning.FrameHum : GroundCannonTuning.FrameIdle;
    }
    // Tests: the cells drawn so far, by frame (every state wired), and live cannon `i`'s cell this frame.
    public static readonly int[] FramesShown = new int[GroundCannonTuning.TurretFrames];
    public static int FrameNow(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on ? cannons[i].frame : -1; }
    public static int TurretCells(CannonDef d) { var a = ArtFor(d); return a != null && a.turret != null ? a.turret.Length : 0; }

    // The emplacement as drawn: pad, contact shadow and base at the ground's grade inside a crisp dark outline; the turret
    // a step brighter (its rim of light), bright while it glints and fires; the beacon blinking in the world's colour.
    static void Paint(BackdropSet set, Cannon c, int frame)
    {
        var a = c.art ?? (c.art = ArtFor(c.def));
        float dim = GroundCannonTuning.DimFor(set), alpha = c.fade * set.Alpha;
        var ground = new Color(dim, dim, dim, alpha);
        c.sr.color = ground;
        c.pad.color = ground;
        c.shadow.color = new Color(0f, 0f, 0f, GroundCannonTuning.ShadowAlpha * alpha);
        Color line = GroundCannonTuning.OutlineColor(c.def); line.a *= alpha;
        if (a.turret != null) c.turretSr.sprite = a.turret[Mathf.Clamp(frame, 0, a.turret.Length - 1)];
        c.frame = frame;
        if (frame >= 0 && frame < FramesShown.Length) FramesShown[frame]++;
        for (int o = 0; o < 4; o++)
        {
            c.outline[o].color = line;
            c.turretOutline[o].color = line;
            c.turretOutline[o].sprite = c.turretSr.sprite;
        }
        bool hot = frame == GroundCannonTuning.FrameCharge || frame == GroundCannonTuning.FrameGlint || frame == GroundCannonTuning.FrameFire || frame == GroundCannonTuning.FrameCool;
        float lit = Mathf.Lerp(dim, 1f, hot ? .85f : GroundCannonTuning.TurretRim);
        c.turretSr.color = new Color(lit, lit, lit, alpha);
        if (c.wrecked)
        {
            // burnt out: charred (the art darkened toward soot), scorched round, no flash, no beacon
            Color burnt = GroundCannonTuning.WreckTint;
            c.sr.color = new Color(burnt.r * dim, burnt.g * dim, burnt.b * dim, alpha);
            c.shadow.color = new Color(0f, 0f, 0f, GroundCannonTuning.ScorchAlpha * alpha);   // (the scorch round it)
            c.turretSr.color = new Color(Mathf.Lerp(burnt.r, 1f, .5f), Mathf.Lerp(burnt.g, 1f, .5f), Mathf.Lerp(burnt.b, 1f, .5f), alpha);   // (the WRECK cell is charred already)
            c.flash.enabled = false;
            // still burning: an ember glow on it, flickering (the beacon's renderer; PlaceOne gives it its own sprite back)
            if (c.beacon != null)
            {
                c.beacon.sprite = ReticleDisc;
                c.beacon.enabled = c.beacon.sprite != null;
                float f = .55f + .45f * Mathf.PerlinNoise(c.blink * 7f, c.x);
                Color e = GroundCannonTuning.Ember;
                c.beacon.transform.localPosition = Vector3.zero;
                c.beacon.transform.localScale = Vector3.one * (.55f + .2f * f);
                c.beacon.color = new Color(e.r, e.g, e.b, .7f * f * alpha);
            }
            return;
        }
        Vector3 tip = new Vector3(0f, c.def.Muzzle * c.def.ArtUp, 0f);   // (in the turret's own drawing)
        c.flash.enabled = c.flashFor > 0f && a.flash != null;
        if (c.flash.enabled)
        {
            float u = 1f - Mathf.Clamp01(c.flashFor / GroundCannonTuning.FlashSeconds);
            c.flash.sprite = a.flash[Mathf.Min(2, (int)(u * 3f))];
            c.flash.color = c.def.glow;
            c.flash.transform.localPosition = tip;
            c.flash.transform.localScale = Vector3.one * 1.25f;
        }
        // THE BEACON: a short blink in the world's colour on the turret's pivot (BeaconEvery / BeaconOn); THE GLINT: for
        // GlintSeconds before its salvo it sits at the muzzle tip instead, white-hot and swelling.
        if (c.beacon.sprite != null)
        {
            Color g = c.def.glow;
            if (c == firing)
            {
                float u = Mathf.Clamp01(c.aim.clock / c.aim.Length);
                c.beacon.enabled = true;
                c.beacon.transform.localPosition = tip;
                c.beacon.transform.localScale = Vector3.one * Mathf.Lerp(.35f, GroundCannonTuning.GlintScale, u);
                c.beacon.color = Color.Lerp(new Color(g.r, g.g, g.b, alpha), new Color(1f, 1f, 1f, alpha), u);
            }
            else
            {
                float t = c.blink % GroundCannonTuning.BeaconEvery;
                c.beacon.enabled = t < GroundCannonTuning.BeaconOn;
                c.beacon.transform.localPosition = Vector3.zero;
                c.beacon.transform.localScale = Vector3.one * GroundCannonTuning.BeaconScale;
                c.beacon.color = new Color(g.r, g.g, g.b, alpha);
            }
        }
    }

    // ---- the turret ----

    // The heading (degrees, 0 up the screen, counter-clockwise) that points a barrel along `d`; `or` when `d` is nothing.
    public static float Heading(Vector2 d, float or) { return d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f : or; }
    // ... the nearest of the TurretSteps headings it is drawn in while it turns.
    public static float Stepped(float deg)
    {
        float step = 360f / GroundCannonTuning.TurretSteps;
        return Mathf.Round(deg / step) * step;
    }

    // Locked onto its shot: its salvo is still leaving the muzzle, or the last kick has not settled.
    static bool Locked(Cannon c)
    {
        if (c.recoil > 0f) return true;
        if (c.salvo <= 0) return false;
        var shells = volley.shells;
        for (int i = 0; i < shells.Length; i++)
            if (shells[i].on && shells[i].salvo == c.salvo && shells[i].parent < 0 && !shells[i].Launched) return true;
        return false;
    }

    // One step of a turret: free, it turns toward its aim point at TurretTurnRate, drawn stepped; glinting or locked it is
    // drawn at its exact heading. The kick pushes the whole turret (its outline, flash and beacon with it) back along the barrel.
    static void Turn(Cannon c, float dt, bool exact = false)
    {
        bool locked = Locked(c);
        if (!locked && dt > 0f)
        {
            float was = c.deg;
            c.deg = Mathf.MoveTowardsAngle(c.deg, Heading(c.aim.dot - (Vector2)c.root.position, c.deg), GroundCannonTuning.TurretTurnRate * dt);
            c.turning = Mathf.Abs(Mathf.DeltaAngle(was, c.deg)) / dt;
        }
        else if (dt > 0f) c.turning = 0f;
        c.drawn = exact || locked || c == firing ? c.deg : Stepped(c.deg);
        var turn = Quaternion.Euler(0f, 0f, c.drawn);
        // (a battery's drawing faces down its cell: turned half round, its mouths face along the heading)
        c.turret.rotation = c.def.ArtUp > 0f ? turn : Quaternion.Euler(0f, 0f, c.drawn + 180f);
        float r = c.recoil / GroundCannonTuning.RecoilSeconds;
        // (snapped to the art's pixels: 128 a cannon width -- a kick never smears a crisp drawing across half pixels)
        float kick = Mathf.Round(GroundCannonTuning.RecoilKick * r * r * 128f) / 128f;
        c.turret.localPosition = turn * new Vector3(0f, -kick, 0f);
    }

    // Through its glint: the aim point is the led point itself, every frame, and the barrel turns onto it at the turret's rate
    // (Ride turns it); true once the glint has been shown in full.
    static bool Lay(Cannon c, Vector2 lead, float dt)
    {
        if (!c.aim.aiming || dt <= 0f) return c.aim.Done;
        c.aim.dot = lead;
        c.aim.clock += dt;
        GlintHeading = c.deg;
        return c.aim.Done;
    }

    // Where a barrel at its heading puts a shell on the led point's row: its line's crossing, in the lane. A barrel still more
    // than LayMaxSlack off the led point (or one pointing along the row) lays onto the led point instead.
    static Vector2 AlongBarrel(Cannon c, Vector2 lead, float laneHalf)
    {
        Vector2 o = c.root.position;
        float want = Heading(lead - o, c.deg);
        if (Mathf.Abs(Mathf.DeltaAngle(c.deg, want)) > GroundCannonTuning.LayMaxSlack) return lead;
        float rad = (c.deg + 90f) * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        if (Mathf.Abs(dir.y) < .2f) return lead;
        float t = (lead.y - o.y) / dir.y;
        if (t <= 0f) return lead;
        Vector2 at = o + dir * t;
        at.x = Mathf.Clamp(at.x, -laneHalf, laneHalf);
        return at;
    }
    // THE TELL IS THE SHOT, also when the led point jumped (the ship reversed under a glint): a glint run out with the barrel
    // still more than LayMaxSlack off the led point holds its fire, glinting, while the barrel turns back on at TurretTurnRate
    // (a few frames), rather than snap the shot onto a point the pilot never saw it glint at. After LayHoldMax it fires anyway
    // (AlongBarrel lays it onto the led point), so a lead that keeps outrunning the turret cannot hold a cannon forever.
    static float layHeld;
    public static int LayHolds { get; private set; }   // tests: glints held so
    static bool HoldLay(Cannon c, Vector2 lead, float dt)
    {
        float off = Mathf.Abs(Mathf.DeltaAngle(c.deg, Heading(lead - (Vector2)c.root.position, c.deg)));
        if (off <= GroundCannonTuning.LayMaxSlack || layHeld >= GroundCannonTuning.LayHoldMax) { layHeld = 0f; return false; }
        if (layHeld == 0f) LayHolds++;
        layHeld += dt;
        return true;
    }

    // Tests: the glinting barrel's heading this frame, and as its glint ran out (the tell the pilot saw last).
    public static float GlintHeading { get; private set; }
    public static float GlintHeadingAtFire { get; private set; }

    // A puff of smoke off a mouth as a shell leaves it (the wrecks' smoke pool; it rides the ground).
    static void FireSmoke(Cannon c, Vector2 at)
    {
        if (c.root == null) return;
        float k = Mathf.Max(.2f, c.root.lossyScale.x);
        float rad = (c.deg + 90f) * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Trail(at, dir * .35f * k + new Vector2(0f, .1f), .1f * k, .42f * k, GroundCannonTuning.FireSmokeLife, GroundCannonTuning.FireSmokeAlpha, false, true, GroundCannonTuning.ReticleOrder + 3);
        FireSmokes++;
    }
    public static int FireSmokes { get; private set; }

    // As it fires: snapped onto `at` (the led point), drawn there exactly.
    static void Snap(Cannon c, Vector2 at)
    {
        c.deg = Heading(at - (Vector2)c.root.position, c.deg);
        Turn(c, 0f, true);
    }

    static readonly Vector3[] OutlineOffsets = { Vector3.up, Vector3.down, Vector3.left, Vector3.right };
    static readonly string[] OutlineNames = { "OutlineUp", "OutlineDown", "OutlineLeft", "OutlineRight" };

    // Where a cannon's shells leave it: its barrel's tip, Muzzle cannon widths from the turret's pivot along its heading (the
    // kick is drawn, not aimed: the tip at rest) -- tube `k`'s mouth, across the barrel where the art has it (CannonDef.TubeX);
    // the middle of its mouths for -1.
    static Vector3 MuzzleOf(Cannon c, int k = -1)
    {
        if (c == null || c.root == null) return Vector3.zero;
        // (the mouths as drawn upright, turned as the turret's drawing is: a battery's half round on its heading)
        Vector3 local = new Vector3(k < 0 ? 0f : c.def.TubeX(k), c.def.Muzzle * c.def.ArtUp, 0f);
        return c.root.position + Quaternion.Euler(0f, 0f, c.deg + (c.def.ArtUp > 0f ? 0f : 180f)) * (local * c.root.lossyScale.y);
    }
    static readonly Vector2[] mouthBuf = new Vector2[GroundCannonTuning.MaxTubes];

    // Tests / previews: live cannon `i`'s tube `k`'s mouth (world).
    public static Vector3 TubeMouth(int i, int k)
    {
        if (i < 0 || i >= cannons.Length || cannons[i] == null || !cannons[i].on) return Vector3.zero;
        return MuzzleOf(cannons[i], k);
    }
    // Tests / previews: live cannon `i`'s turret -- its exact heading, its heading as drawn (the barrel's way: a battery's
    // drawing is turned half round on top of it), its muzzle tip (world).
    public static bool TurretAt(int i, out float deg, out float drawn, out Vector3 muzzle, out Transform turret)
    {
        deg = drawn = 0f; muzzle = Vector3.zero; turret = null;
        if (i < 0 || i >= cannons.Length || cannons[i] == null || !cannons[i].on) return false;
        var c = cannons[i];
        deg = c.deg; drawn = c.drawn; muzzle = MuzzleOf(c); turret = c.turret;
        return true;
    }
    public static Vector2 LastMuzzle { get; private set; }   // where the last salvo left from (the middle of its mouths)
    public static int LastTubes { get; private set; }        // ... from how many tubes
    public static float LastHeading { get; private set; }    // ... and the barrel's heading as it left

    static void Release(GroundPlanner planner, Cannon c)
    {
        if (planner != null && c.foot >= 0) planner.Release(c.foot);
        c.foot = -1;
        c.on = false;
        c.charge = -1f;
        c.aim.End();
        if (c.root != null) c.root.gameObject.SetActive(false);
    }

    // ---- the volley ----

    static Vector2 Ship()
    {
        if (ShipOverride != null) return ShipOverride();
        var p = EliteSystem.Player;
        return p != null ? (Vector2)p.position : new Vector2(0f, -3.2f);
    }

    static Vector3 Lane()
    {
        if (LaneOverride != null) return LaneOverride();
        return Application.isPlaying ? new Vector3(ShipReach.HalfWidth, ShipReach.Bottom, ShipReach.Top) : new Vector3(2.25f, -3.9f, -.7f);
    }

    static float Loop() { return LoopOverride != null ? LoopOverride() : LoopDifficulty.Current; }

    static bool Allowed()
    {
        if (AllowOverride != null) return AllowOverride();
        if (Application.isPlaying && (buttonClicks.playerDied || ShipSpawn.Live == null)) return false;
        return EliteDogfight.AllowsCannon;
    }

    // THE BARRAGE's clock (see GroundCannonTuning "when they fire"). One cannon's muzzle glints at a time; when the glint has
    // run, its whole salvo is laid into the pool and the next cannon's glint is timed so its first shell leaves one ShotGap
    // after this salvo's last: a steady stream, in spells, with the elites' turn between spells.
    static void Fire(BackdropSet set, bool hostile, float dt)
    {
        if (dt <= 0f) return;
        // (at cruise, with nothing glinting and no spell on: nothing to do, and nothing is looked up)
        if (!hostile && firing == null && !inSpell)
        {
            HasReadyCannon = false; shipKnown = false; volleyLive = volley.Threat;
            return;
        }
        Vector2 ship = Ship();
        if (shipKnown) shipVel = Vector2.Lerp(shipVel, (ship - shipWas) / dt, 1f - Mathf.Exp(-26f * dt));   // (the same smoothing at any frame rate)
        shipWas = ship; shipKnown = true;
        if (hostile) hostileFor += dt;
        var lane = Lane();
        if (firing != null)
        {
            // a glint under way runs out and fires (the tell is never cut short), unless the threat stood down
            if (!hostile || !firing.on || firing.wrecked) { firing.aim.End(); firing = null; }
            else if (Lay(firing, CannonAim.Lead(ship, shipVel, lane.x), dt) && !HoldLay(firing, CannonAim.Lead(ship, shipVel, lane.x), dt))
            {
                var c = firing;
                firing = null;
                c.aim.End();
                // THE SHOT IS THE TELL: laid along the barrel the pilot saw glint (where its line crosses the led point's row)
                Vector2 lead = CannonAim.Lead(ship, shipVel, lane.x);
                Vector2 at = AlongBarrel(c, lead, lane.x);
                GlintHeadingAtFire = c.deg;
                LastAim = at;
                Snap(c, at);
                LastMuzzle = MuzzleOf(c); LastHeading = c.deg;
                // a volley is one shell from each of its tubes, each from its own mouth
                int tubes = Mathf.Min(c.def.Tubes, mouthBuf.Length);
                for (int tb = 0; tb < tubes; tb++) mouthBuf[tb] = MuzzleOf(c, tb);
                LastTubes = tubes;
                int fired = volley.Add(c.def, at, ship, mouthBuf, tubes, lane.x, lane.y, lane.z, rng, Loop(), Intensity);
                c.salvo = volley.Salvos;
                Volleys++;
                ShellsFired += fired;
                // the next glint ends one gap after this salvo's last shell has left
                float last = 0f;
                for (int i = 0; i < volley.shells.Length; i++)
                    if (volley.shells[i].on && volley.shells[i].salvo == c.salvo) last = Mathf.Max(last, -volley.shells[i].age);
                // (one VolleyGap: a battery's tubes x the gap, so its volley of three counts as three single shots)
                volleyIn = Mathf.Max(0f, last + GroundCannonTuning.VolleyGap(c.def, Intensity) - GroundCannonTuning.GlintSeconds);
            }
        }
        else volleyIn -= dt;
        // a spell runs its length; then the air clears and, with an elite in the fight, it is the elites' turn
        if (inSpell)
        {
            spellLeft -= dt;
            if (spellLeft <= 0f || !hostile) { inSpell = false; volleyIn = Mathf.Max(volleyIn, GroundCannonTuning.LullSeconds); }
        }
        bool threat = volley.Threat;
        if (!inSpell && volleyLive && !threat && EliteDogfight.Alive > 0) volleyIn = Mathf.Max(volleyIn, GroundCannonTuning.EliteTurnSeconds);
        volleyLive = threat;
        // a cannon in the firing band of the view: the one that has WAITED longest since its last glint (a newcomer first: it has not
        // had one), the highest of those -- a round: every cannon in the band fires once before any fires again. (It was the one
        // that had fired LEAST: a cannon that rode in fresh took every turn until its count caught up with the veteran's, and the
        // veteran -- a Hollin Bank stack's gun mid-band, intact, its count far ahead -- went silent for the rest of its time in
        // view; playtest 2026-12-01, "one of the cannons stopped firing".)
        float k = Mathf.Max(1f, set.GroundScale);
        Cannon best = null;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on || c.fade < 1f || c.wrecked) continue;
            float y = c.root.localPosition.y * k;
            if (y < GroundCannonTuning.FireFromY * set.HalfHeight || y > GroundCannonTuning.FireToY * set.HalfHeight) continue;
            if (best == null || c.turn < best.turn || (c.turn == best.turn && y > best.root.localPosition.y * k)) best = c;
        }
        HasReadyCannon = hostile && best != null;
        // the elites have had their attack: the cannons' turn comes as soon as the board is clear (EliteDogfight.CannonsTurn)
        if (!inSpell && EliteDogfight.CannonsTurn) volleyIn = Mathf.Min(volleyIn, GroundCannonTuning.BreatherSeconds);
        if (!hostile || firing != null || volleyIn > 0f || best == null || !Allowed()) return;
        if (!inSpell)
        {
            // a new spell starts on a clear board only
            if (volley.Threat) return;
            inSpell = true;
            spellLeft = GroundCannonTuning.SalvoSeconds(Intensity);
            Spells++;
            EliteDogfight.OnVolley();
        }
        firing = best;
        layHeld = 0f;
        best.shots++;
        best.turn = Charges;
        best.aim.Begin(best.def.Glint);   // (the Rail's long tell: CannonDef.Glint)
        Charges++;
    }

    static bool volleyLive;
    // A cannon stands in the firing band right now and the pass is hostile (the dogfight's turn-taking reads it).
    public static bool HasReadyCannon { get; private set; }
    public static Vector2 LastAim { get; private set; }     // where the last salvo was aimed (the led point)
    public static bool Glinting => firing != null;
    // Tests: the slot of the cannon whose glint is under way (-1: none).
    public static int GlintingSlot => firing != null ? System.Array.IndexOf(cannons, firing) : -1;
    // Tests: live cannon `i` has faded in (it may take a turn).
    public static bool FadedIn(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].fade >= 1f; }

    static Cannon CannonOf(int salvo)
    {
        if (salvo <= 0) return null;
        for (int i = 0; i < cannons.Length; i++) if (cannons[i] != null && cannons[i].on && cannons[i].salvo == salvo) return cannons[i];
        return null;
    }

    static void Fly(float dt)
    {
        if (!volley.Busy) { if (air != null && shown) HideAir(); return; }
        Vector2 ship = Ship();
        volley.Step(dt, ship);
        if (air == null) return;
        shown = true;
        needSync = false;
        int live = 0;
        for (int i = 0; i < volley.shells.Length; i++)
        {
            var s = volley.shells[i];
            bool lethal = CannonVolley.Lethal(s);
            Arm(i, lethal, s);
            if (lethal && dt > 0f) Burn(i, s);       // (a PAUSE burns nothing: the world's dt is 0)
            if (!s.on) { shellSr[i].enabled = ringSr[i].enabled = discSr[i].enabled = trailASr[i].enabled = trailBSr[i].enabled = shadowSr[i].enabled = false; LowLookOff(i); continue; }
            live++;
            if (dt > 0f)
            {
                // it has just left the muzzle: the boom, its cannon's flash and a small kick; it has just landed: the crump
                if (s.age > 0f && s.age - dt <= 0f)   // (a shell laid this frame with no delay has gone from 0 to dt)
                {
                    burned[i] = false;
                    puffed[i] = false;
                    if (s.parent < 0)
                    {
                        var c = CannonOf(s.salvo);
                        if (c != null && !c.wrecked)
                        {
                            c.flashFor = GroundCannonTuning.FlashSeconds; c.recoil = GroundCannonTuning.RecoilSeconds; c.cool = GroundCannonTuning.CoolSeconds;
                            FireSmoke(c, s.from);
                        }
                        QueueBoom(s.from, ship);
                        if (!s.harmless) AltitudeSfx.Whistle(s.flight);
                    }
                }
                else if (s.age >= s.flight && s.age - dt < s.flight)
                {
                    AltitudeSfx.Crump(s.target);
                    if (!s.harmless) CameraKick.Kick(AltitudeTuning.ImpactKick * Near(s.target, ship));
                }
                // an airburst (or a dud) has gone off: its flash, smoke puff and shrapnel ring
                if (s.burst && !puffed[i] && s.Launched && (s.Arrived || s.dud)) { puffed[i] = true; Puff(s); }
            }
            var a = worldArt[s.kind];
            Vector3 at = new Vector3(s.target.x, s.target.y, 0f);
            // the landing marker: faint, the shell's true size, only for the last MarkerSeconds; white-hot while it can hit
            bool mark = CannonVolley.Shown(s) && reticleFrames != null;
            ringSr[i].enabled = discSr[i].enabled = mark;
            if (mark)
            {
                float u = 1f - Mathf.Clamp01(s.ToImpact / GroundCannonTuning.MarkerSeconds);
                float d = s.radius * 2f;
                ringSr[i].sprite = reticleFrames[0];
                discSr[i].sprite = reticleFrames[1];
                ringSr[i].transform.position = at; discSr[i].transform.position = at;
                ringSr[i].transform.localScale = Vector3.one * d * Mathf.Lerp(1.25f, 1f, u);
                discSr[i].transform.localScale = Vector3.one * d;
                Color g = a != null ? a.glow : Color.white;
                bool hot = s.U >= CannonVolley.HitFrom;
                float ma = GroundCannonTuning.MarkerAlpha;
                ringSr[i].color = hot ? new Color(1f, 1f, 1f, .9f) : new Color(g.r, g.g, g.b, ma * (.35f + .65f * u));
                discSr[i].color = hot ? new Color(1f, .25f, .2f, .55f) : new Color(0f, 0f, 0f, ma * .6f * u);
            }
            // the shell: from its muzzle (a fragment: from where its carrier split) to its landing point, a streak behind it
            bool flying = s.Launched && a != null && a.shell != null;
            shellSr[i].enabled = flying;
            if (!flying) { trailASr[i].enabled = trailBSr[i].enabled = shadowSr[i].enabled = false; LowLookOff(i); continue; }
            Vector3 start = new Vector3(s.from.x, s.from.y, 0f);
            float h = s.U;   // (the share of its WAY: it eases out of the barrel -- the slow rise)
            float hs = WholeWay(s, h);
            float full = GroundCannonTuning.DrawnSize(s.radius);   // (capped: never bigger than the ship at its row)
            float size = full * CannonVolley.Scale(hs);
            float alpha = 1f;
            bool bursting = s.age > s.flight + GroundCannonTuning.LingerSeconds || s.spent || (s.harmless && s.Arrived);
            if (bursting)
            {
                // past the camera: it bursts outward and is gone
                float b = Mathf.Clamp01((s.age - s.flight) / (GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds));
                size *= 1f + GroundCannonTuning.BurstBloom * b;
                alpha = 1f - b;
            }
            var sprite = a.shell[(int)(s.age * 14f) & 3];
            int order = h >= GroundCannonTuning.ShellNearFrom ? GroundCannonTuning.ShellNearOrder : GroundCannonTuning.ShellFarOrder;
            shellSr[i].sprite = sprite;
            Vector3 drawnAt = Vector3.LerpUnclamped(start, at, CannonVolley.Path(h));
            shellSr[i].transform.position = drawnAt;
            // THE SHADOW, the whole flight: far below, faint and well down-right of the shell; closing on it and darkening
            // as it comes down onto its point (gone with the burst)
            shadowSr[i].enabled = !bursting && reticleFrames != null;
            if (shadowSr[i].enabled)
            {
                shadowSr[i].sprite = reticleFrames[1];
                shadowSr[i].transform.position = drawnAt + ShadowAway * (GroundCannonTuning.ShadowFar * (1f - h));
                shadowSr[i].transform.localScale = Vector3.one * size * GroundCannonTuning.ShadowSize;
                shadowSr[i].color = new Color(0f, 0f, 0f, Mathf.Lerp(GroundCannonTuning.ShadowAlphaFar, GroundCannonTuning.ShadowAlphaNear, h * h) * alpha);
            }
            shellSr[i].transform.localScale = Vector3.one * size;
            // nose first along its way on the screen; a depth charge tumbles end over end instead
            float way = Heading((Vector2)(at - start), 0f);
            var turnTo = Quaternion.Euler(0f, 0f, GroundCannonTuning.Tumbles(s.kind, artWorld) ? s.age * GroundCannonTuning.TumbleRate + s.salvo * 37f : way);
            shellSr[i].transform.rotation = turnTo;
            trailASr[i].transform.rotation = turnTo; trailBSr[i].transform.rotation = turnTo;
            shellSr[i].color = new Color(1f, 1f, 1f, alpha);
            shellSr[i].sortingOrder = order;
            Color glow = a.glow;
            // (the streak copies a little way back in TIME along its flight: bunched up while it eases out of the barrel)
            float ha = s.H - GroundCannonTuning.TrailStep, hb = s.H - 2f * GroundCannonTuning.TrailStep;
            float ua = ha > 0f ? s.UAt(ha) : -1f, ub = hb > 0f ? s.UAt(hb) : -1f;
            Streak(trailASr[i], sprite, start, at, ua, WholeWay(s, Mathf.Max(0f, ua)), full * .68f, glow, .55f * alpha, order, bursting);
            Streak(trailBSr[i], sprite, start, at, ub, WholeWay(s, Mathf.Max(0f, ub)), full * .42f, glow, .28f * alpha, order, bursting);
            // THE LOW LOOK: ink outline, bright core and warm halo while it is small over the ground, gone as it nears the ship
            DrawLowLook(i, sprite, drawnAt, turnTo, size, bursting ? 0f : GroundCannonTuning.LowLook(hs) * alpha, order);   // (of the whole way: a flak's fragments are high already)
        }
        if (live > MostInAir) MostInAir = live;
        // (one physics sync for all the hitboxes armed this frame, not one each)
        if (needSync) { needSync = false; Physics2D.SyncTransforms(); }
    }

    // A flak's carrier and its fragments are one flight to the eye: the carrier grows over its share of it, the fragments
    // carry on from the size it had reached. `u`: the share of its own leg's way; returns the share of the whole way (its size).
    static float WholeWay(in CannonShell s, float u)
    {
        float split = GroundCannonTuning.FlakSplitShare;
        return s.harmless ? u * split : s.parent >= 0 ? split + u * (1f - split) : u;
    }

    // THE LOW LOOK (GroundCannonTuning.LowLook): `low` 1 small over the ground .. 0 near the ship (and while bursting). The
    // ink outline is four flat copies of the shell's own frame InkUnits out (as the cannons are outlined), under it; the
    // halo under that; the core over it. Pooled with the slot, nothing allocated.
    static readonly Vector3[] InkDirs = { Vector3.left, Vector3.right, Vector3.up, Vector3.down };
    static void DrawLowLook(int i, Sprite sprite, Vector3 at, Quaternion turn, float size, float low, int order)
    {
        if (haloSr == null || haloSr[i] == null) return;
        bool on = low > .002f && LowSprites();
        if (!on) { LowLookOff(i); return; }
        float ink = GroundCannonTuning.InkUnits;
        var inkColor = GroundCannonTuning.ShellInk; inkColor.a = GroundCannonTuning.InkAlpha * low;
        for (int k = 0; k < InkDirs.Length; k++)
        {
            var sr = inkSr[i * InkDirs.Length + k];
            sr.enabled = true;
            sr.sprite = sprite;
            sr.transform.SetPositionAndRotation(at + InkDirs[k] * ink, turn);
            sr.transform.localScale = Vector3.one * size;
            sr.color = inkColor;
            sr.sortingOrder = order - 1;
        }
        var halo = haloSr[i];
        halo.enabled = true;
        halo.sprite = haloSprite;
        halo.transform.position = at;
        halo.transform.localScale = Vector3.one * GroundCannonTuning.HaloSize(size);
        var hc = GroundCannonTuning.ShellHalo; hc.a = GroundCannonTuning.HaloAlpha * low;
        halo.color = hc;
        halo.sortingOrder = order - 2;
        var core = coreSr[i];
        core.enabled = true;
        core.sprite = coreSprite;
        core.transform.position = at;
        core.transform.localScale = Vector3.one * GroundCannonTuning.CoreSize(size);
        var cc = GroundCannonTuning.ShellCore; cc.a = GroundCannonTuning.CoreAlpha * low;
        core.color = cc;
        core.sortingOrder = order + 1;
        LowShown[i] = low;
    }

    static void LowLookOff(int i)
    {
        if (haloSr == null || i >= haloSr.Length || haloSr[i] == null) return;
        haloSr[i].enabled = coreSr[i].enabled = false;
        for (int k = 0; k < InkDirs.Length; k++) inkSr[i * InkDirs.Length + k].enabled = false;
        LowShown[i] = 0f;
    }

    // Tests: the low look's strength drawn on slot `i` this frame (0: none).
    public static readonly float[] LowShown = new float[GroundCannonTuning.MaxShells];
    public static float LowLookOf(int i) { return i >= 0 && i < LowShown.Length ? LowShown[i] : 0f; }

    // The halo and the core: two tiny point-filtered pixel sprites made once (a stepped disc, not a soft blur), one unit across.
    static Sprite haloSprite, coreSprite;
    static bool LowSprites()
    {
        if (haloSprite == null) haloSprite = PixelDisc(12, new[] { 2.6f, 3.6f, 4.6f, 5.7f }, new[] { 1f, .72f, .42f, .18f }, "ShellHalo");
        if (coreSprite == null) coreSprite = PixelDisc(4, new[] { 1.6f }, new[] { 1f }, "ShellCore");
        return haloSprite != null && coreSprite != null;
    }

    // An n x n disc in white: alpha a[k] out to radius r[k] (in texels from the centre), nothing beyond the last.
    public static Sprite PixelDisc(int n, float[] r, float[] a, string name)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[n * n];
        float c = n * .5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + .5f - c) * (x + .5f - c) + (y + .5f - c) * (y + .5f - c));
                float al = 0f;
                for (int k = r.Length - 1; k >= 0; k--) if (d <= r[k]) al = a[k];
                px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(al * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        sp.name = name;
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    // One copy of the shell a little way back along its flight (h: of its own leg's way; hs: of the whole way, its size): the streak.
    static void Streak(SpriteRenderer sr, Sprite sprite, Vector3 start, Vector3 at, float h, float hs, float full, Color glow, float alpha, int order, bool bursting)
    {
        bool on = h > 0f && !bursting;
        sr.enabled = on;
        if (!on) return;
        sr.sprite = sprite;
        sr.transform.position = Vector3.LerpUnclamped(start, at, CannonVolley.Path(h));
        sr.transform.localScale = Vector3.one * full * CannonVolley.Scale(Mathf.Max(0f, hs));   // (`full` already tapers: the tail narrows)
        // (the flat fill, in the world's colour: a dark shell on dark ground still draws a line of light behind it)
        sr.color = new Color(.4f + .6f * glow.r, .4f + .6f * glow.g, .4f + .6f * glow.b, alpha);
        sr.sortingOrder = order - 1;
    }

    // THE BOOM COMES LATE (user: "a bit delayed to feel like distance"): the flash is seen at once, the boom and its kick are
    // heard AltitudeTuning.BoomDelay later -- longer, quieter and duller the farther the cannon is. A fixed pool of pending
    // booms stepped with the world's dt: nothing is allocated, a PAUSE holds them, and they play when the world runs again.
    struct PendingBoom { public bool on; public float left, far; public Vector2 at; }
    static readonly PendingBoom[] booms = new PendingBoom[24];
    public static int BoomsQueued { get; private set; }
    public static int BoomsPlayed { get; private set; }
    public static float LastBoomDelay { get; private set; }
    public static int BoomsPending { get { int n = 0; for (int i = 0; i < booms.Length; i++) if (booms[i].on) n++; return n; } }

    static void QueueBoom(Vector2 from, Vector2 ship)
    {
        float far = AltitudeTuning.BoomFar((from - ship).magnitude);
        LastBoomDelay = AltitudeTuning.BoomDelay(far);
        BoomsQueued++;
        for (int i = 0; i < booms.Length; i++)
        {
            if (booms[i].on) continue;
            booms[i] = new PendingBoom { on = true, left = LastBoomDelay, far = far, at = from };
            return;
        }
        // (the pool is full: this one is carried by the booms already on their way and the rumble bed)
    }

    static void StepBooms(float dt)
    {
        if (dt <= 0f) return;
        for (int i = 0; i < booms.Length; i++)
        {
            if (!booms[i].on) continue;
            booms[i].left -= dt;
            if (booms[i].left > 0f) continue;
            booms[i].on = false;
            BoomsPlayed++;
            AltitudeSfx.Boom(booms[i].at, booms[i].far);
            CameraKick.Kick(AltitudeTuning.BoomKick * (1f - AltitudeTuning.BoomKickFalloff * booms[i].far));
        }
    }

    // 1 at the ship .. 0 from KickReach away: how much of a boom's kick reaches the camera.
    static float Near(Vector2 at, Vector2 ship) { return Mathf.Clamp01(1f - (at - ship).magnitude / AltitudeTuning.KickReach); }

    // ---- the airbursts ----

    // A burst in the air at a shell's point: a flash, a dark smoke puff that hangs and drifts down with the board's scroll,
    // and a small shrapnel ring. Pooled (GroundCannonTuning.Puffs): a burst allocates nothing; with the pool full the oldest goes.
    struct PuffState { public bool on, smoke; public float age, radius; public Vector2 at; public byte kind; }
    static readonly PuffState[] puffs = new PuffState[GroundCannonTuning.Puffs];
    static readonly SpriteRenderer[] puffSmoke = new SpriteRenderer[GroundCannonTuning.Puffs], puffRing = new SpriteRenderer[GroundCannonTuning.Puffs], puffFlash = new SpriteRenderer[GroundCannonTuning.Puffs];
    static readonly bool[] puffed = new bool[GroundCannonTuning.MaxShells];
    static readonly Vector3 ShadowAway = new Vector3(.55f, -.83f, 0f);   // down-right: the backdrops' light is upper-left
    public static int Bursts { get; private set; }      // airbursts gone off (tests)
    public static int PuffsLive { get { int n = 0; for (int i = 0; i < puffs.Length; i++) if (puffs[i].on) n++; return n; } }

    static void Puff(in CannonShell s)
    {
        Bursts++;
        PuffAt(s.target, s.radius, s.kind, false);
    }

    // A puff at `at` (world) of `radius`: a burst's (flash, smoke, ring), or smoke alone (a wreck's).
    static void PuffAt(Vector2 at, float radius, byte kind, bool smokeOnly)
    {
        if (air == null || puffSmoke[0] == null) return;
        int k = -1; float oldest = -1f;
        for (int i = 0; i < puffs.Length; i++)
        {
            if (!puffs[i].on) { k = i; break; }
            if (puffs[i].age > oldest) { oldest = puffs[i].age; k = i; }
        }
        if (k < 0) return;
        puffs[k] = new PuffState { on = true, smoke = smokeOnly, age = 0f, radius = Mathf.Max(.12f, radius), at = at, kind = kind };
    }

    static void StepPuffs(float dt)
    {
        if (air == null || puffSmoke[0] == null) return;
        float scroll = Application.isPlaying ? EliteSystem.Scroll : 0f;
        for (int i = 0; i < puffs.Length; i++)
        {
            ref var p = ref puffs[i];
            if (!p.on) { if (puffSmoke[i].enabled) puffSmoke[i].enabled = puffRing[i].enabled = puffFlash[i].enabled = false; continue; }
            if (dt > 0f) { p.age += dt; p.at.y -= scroll * dt; }   // (it hangs where it burst and rides the board down)
            if (p.age >= GroundCannonTuning.PuffSeconds) { p.on = false; puffSmoke[i].enabled = puffRing[i].enabled = puffFlash[i].enabled = false; continue; }
            var a = worldArt != null && p.kind < worldArt.Length ? worldArt[p.kind] : null;
            Vector3 at = new Vector3(p.at.x, p.at.y, 0f);
            float d = p.radius * 2f;
            float u = p.age / GroundCannonTuning.PuffSeconds;
            // the smoke: dark, swelling fast then slowly, thinning out
            puffSmoke[i].enabled = reticleFrames != null;
            if (puffSmoke[i].enabled)
            {
                puffSmoke[i].sprite = reticleFrames[1];
                puffSmoke[i].transform.position = at;
                puffSmoke[i].transform.localScale = Vector3.one * d * Mathf.Lerp(.8f, GroundCannonTuning.PuffGrow, 1f - (1f - u) * (1f - u));
                puffSmoke[i].color = new Color(.16f, .15f, .14f, GroundCannonTuning.PuffAlpha * (1f - u) * (1f - u * .4f));
            }
            // the shrapnel: a thin ring out to ShrapnelReach x the burst radius, quick
            float r = p.age / GroundCannonTuning.ShrapnelSeconds;
            puffRing[i].enabled = r < 1f && reticleFrames != null && !p.smoke;
            if (puffRing[i].enabled)
            {
                Color g = a != null ? a.glow : Color.white;
                puffRing[i].sprite = reticleFrames[0];
                puffRing[i].transform.position = at;
                puffRing[i].transform.localScale = Vector3.one * d * Mathf.Lerp(.6f, GroundCannonTuning.ShrapnelReach, r);
                puffRing[i].color = new Color(Mathf.Lerp(1f, g.r, r), Mathf.Lerp(.9f, g.g, r), Mathf.Lerp(.7f, g.b, r), .9f * (1f - r));
            }
            // the flash: the world's muzzle-flash cells, at the very start
            float f = p.age / (GroundCannonTuning.FlashSeconds * 1.5f);
            puffFlash[i].enabled = f < 1f && a != null && a.flash != null && !p.smoke;
            if (puffFlash[i].enabled)
            {
                puffFlash[i].sprite = a.flash[Mathf.Min(2, (int)(f * 3f))];
                puffFlash[i].transform.position = at;
                puffFlash[i].transform.localScale = Vector3.one * d * 1.6f;
                puffFlash[i].color = new Color(1f, .95f, .85f, 1f);
            }
        }
    }

    // Tests: shell `i`'s shadow as drawn (false: none drawn).
    public static bool ShadowOf(int i, out Vector3 at, out float alpha)
    {
        at = Vector3.zero; alpha = 0f;
        if (shadowSr == null || i < 0 || i >= shadowSr.Length || shadowSr[i] == null || !shadowSr[i].enabled) return false;
        at = shadowSr[i].transform.position; alpha = shadowSr[i].color.a;
        return true;
    }

    static bool shown;

    static void HideAir()
    {
        shown = false;
        for (int i = 0; i < shellSr.Length; i++)
        {
            if (shellSr[i] == null) continue;
            shellSr[i].enabled = ringSr[i].enabled = discSr[i].enabled = trailASr[i].enabled = trailBSr[i].enabled = false;
            if (shadowSr[i] != null) shadowSr[i].enabled = false;
            LowLookOff(i);
            if (hitCol[i] != null && hitCol[i].enabled) hitCol[i].enabled = false;
        }
    }

    // HOSTILE FIRE (FriendlyFire): like every hostile shot in the game, a shell that lands on another enemy hits it too -- an
    // elite that flies through a landing shell loses a heart, a straggler is destroyed. One enemy a shell, in its hit window.
    static readonly bool[] burned = new bool[GroundCannonTuning.MaxShells];
    static void Burn(int i, in CannonShell s)
    {
        if (burned[i] || !FriendlyFire.HostileFireAllowed) return;
        var live = ClearTarget.Live;
        for (int k = 0; k < live.Count; k++)
        {
            var c = live[k];
            if (c == null || !FriendlyFire.HostileFireCanHit(c, null)) continue;
            Vector2 p = c.transform.position;
            float d = s.radius + c.Radius * .8f;
            if ((p - s.target).sqrMagnitude > d * d) continue;
            if (FriendlyFire.HostileHit(c, new Vector3(p.x, p.y, 0f), "cannon shell")) burned[i] = true;
            return;   // (one a frame: the registry changes under a kill)
        }
    }

    // The hitbox of shell `i`: on exactly while it is lethal. The hitboxes are built with the slots (their colliders off):
    // nothing is created on the impact frame. A hit on the ship spends the shell through SpendHitbox (collisionDetection); a
    // hitbox the pilot's blink blast destroyed is spent here and rebuilt.
    static void Arm(int i, bool lethal, in CannonShell s)
    {
        if (!Application.isPlaying || hitbox == null) return;
        if (hitbox[i] == null)
        {
            // gone (a blink blast, or the fatal hit's sweep): the shell is spent; the slot gets a new one
            if (s.on && !s.spent && lethal) { volley.Spend(i); PlayerHits++; lethal = false; }
            MakeHitbox(i);
        }
        if (!lethal)
        {
            if (hitCol[i].enabled) hitCol[i].enabled = false;
            return;
        }
        if (!hitCol[i].enabled || hitCol[i].radius != s.radius)
        {
            hitbox[i].transform.position = new Vector3(s.target.x, s.target.y, 0f);
            hitCol[i].radius = s.radius;
            hitCol[i].enabled = true;
            needSync = true;
        }
    }

    public static bool IsHitbox(GameObject go) { return go != null && ReferenceEquals(go.transform.parent, air) && air != null && go.name == HitboxName; }

    // collisionDetection: the ship ran into `go`. If it is a shell's hitbox the shell is spent -- its collider off, the shell
    // bursting where it is -- and the hitbox stays in its slot for the next volley. False: not a shell.
    public static bool SpendHitbox(GameObject go)
    {
        if (go == null || hitbox == null) return false;
        for (int i = 0; i < hitbox.Length; i++)
        {
            if (!ReferenceEquals(hitbox[i], go)) continue;
            if (hitCol[i] != null) hitCol[i].enabled = false;
            volley.Spend(i);
            PlayerHits++;
            return true;
        }
        return false;
    }

    // ---- teardown ----

    static void Teardown()
    {
        if (owner != null && owner.Director != null)
        {
            var planner = owner.Director.GroundPlan;
            foreach (var c in cannons) if (c != null && c.on) Release(planner, c);
        }
        for (int i = 0; i < cannons.Length; i++) cannons[i] = null;
        if (holder != null) BossUtil.Kill(holder.gameObject);
        if (air != null) BossUtil.Kill(air.gameObject);
        holder = air = null;
        shellSr = ringSr = discSr = trailASr = trailBSr = shadowSr = haloSr = coreSr = inkSr = null; System.Array.Clear(LowShown, 0, LowShown.Length); dotSr = null; hitbox = null; hitCol = null;
        for (int i = 0; i < puffs.Length; i++) { puffs[i] = default(PuffState); puffSmoke[i] = puffRing[i] = puffFlash[i] = null; }
        ClearWrecks();
        slotsBuilt = 0;
        retryAt = 0.0;
        needSync = false;
        volley.Clear();
        firing = null;
        layHeld = 0f;
        for (int i = 0; i < booms.Length; i++) booms[i] = default(PendingBoom);
        AltitudeSfx.Rumble(0f);
        hostileFor = spellLeft = 0f; inSpell = false; shipKnown = false; shipVel = Vector2.zero; volleyLive = false;
        shown = false;
        wasHostile = false;
        HasReadyCannon = false;
        seeded = false;
        volleyIn = 0f;
        owner = null;
    }

    public static void Reset()
    {
        Teardown();
        prepStep = -1;
        prepWorld = null;
        typeTurn = 0;
        AltitudeSfx.Release();
        ReleaseArt();   // the sliced sprites go with the visit (their textures are the world's to unload: AssetSweep)
    }

    public static void ResetCounters() { placed = 0; Volleys = 0; Charges = 0; PlayerHits = 0; Spells = 0; ShellsFired = 0; BoomsQueued = 0; BoomsPlayed = 0; CannonVolley.ResetTotals(); BeginPass(); }

    // Tests: the pool flown `dt` with nothing drawn -- the shells launch and land, and a landing shell burns what it lands on
    // (hostile fire) exactly as Fly does in play.
    public static void FlyForTests(float dt, Vector2 ship)
    {
        volley.Step(dt, ship);
        FriendlyFire.HostileStep();
        for (int i = 0; i < volley.shells.Length; i++)
        {
            var s = volley.shells[i];
            if (s.on && s.age > 0f && s.age - dt <= 0f) burned[i] = puffed[i] = false;
            if (CannonVolley.Lethal(s) && dt > 0f) Burn(i, s);
            if (s.on && s.burst && !puffed[i] && s.Launched && (s.Arrived || s.dud)) { puffed[i] = true; Puff(s); }
        }
    }

    // GALE WINGS (ShipAttackRunner.StepGale): every armed shell in flight inside the gust (origin, range, front, width:
    // ShipAttackRunner.InGust's cone) bursts in the air where it is drawn, at its drawn size. Fly / FlyForTests then play its
    // airburst (flash, smoke puff, shrapnel ring) as for a dud. Harmless: a spent shell never burns an elite. Returns how
    // many burst.
    public static int GustSweep(Vector2 origin, float range, float front, float width)
    {
        int n = 0;
        var sh = volley.shells;
        for (int i = 0; i < sh.Length; i++)
        {
            if (!sh[i].Launched || !CannonVolley.Armed(sh[i])) continue;
            float u = sh[i].U;
            Vector2 at = Vector2.LerpUnclamped(sh[i].from, sh[i].target, CannonVolley.Path(u));
            if (!ShipAttackRunner.InGust(origin, at, sh[i].radius * CannonVolley.Scale(u), range, front, width)) continue;
            if (volley.GustBurst(i)) n++;
        }
        return n;
    }

    // Tests: fire `def` now at the ship (no cannon needed), through the same budget.
    public static void FireNow(CannonDef def)
    {
        var lane = Lane();
        volley.Begin(def, Ship(), lane.x, lane.y, lane.z, rng, Loop());
        Volleys++;
    }
}
