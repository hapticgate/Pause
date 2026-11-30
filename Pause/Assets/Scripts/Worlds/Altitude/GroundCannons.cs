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
//              TURRET on top. All of it is drawn at the ground's own grade (GroundCannonTuning.DimFor: darker on a night
//              variant); only the muzzle's glow, the flash and the reticles are bright.
//   TURRETS    a tracking type's turret turns after its aim point (CannonAim): idle it drifts after the ship; firing, it
//              swings on (AimSeconds), LOCKS (LockSeconds: the laser dot stops and becomes a bracket), recoils and fires at the
//              locked point. A fixed type charges (ChargeSeconds) and lobs at the ship.
//
// IN THE AIR. One volley at a time, on a timer (GroundCannonTuning.VolleyGap), only while the pass is Hostile and the elites are
// not committed to an attack (EliteDogfight.AllowsCannon). Each shell is drawn from the muzzle tip (which rides the ground) to
// its reticle (which does not: it is a point of the play layer), growing as it comes; while a shell is Lethal its hitbox -- an
// "Enimey"-tagged trigger circle at the reticle, like an elite's shot -- is on, so a hit goes through collisionDetection like any
// other (hearts, shield, invulnerability, the safe roll, the boss entrance's guarantee). The pilot's weapons never see the
// cannons or the shells.
public static class GroundCannons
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
        public SpriteRenderer sr, flash, pad, shadow, turretSr;
        public CannonAim aim;          // a tracker's aim point (the laser dot)
        public float deg;              // the turret's turn (0: up the screen)
        public bool afloat;            // it stands on its world's floating platform (placed on its fallback ground: water)
        public float charge = -1f;     // seconds into its charge (-1: idle)
        public float flashFor;         // seconds of muzzle flash left
        public int shots;              // volleys it has fired (the next volley goes to the one that has fired least)
        public float fade = 1f;        // 0..1: seeded under the dive's clouds, it fades in
        public Art art;                // its type's sprites (resolved once, when it is placed)
    }

    class Art { public Sprite[] cannon, turret, shell, flash, pad, afloat; }

    static readonly Cannon[] cannons = new Cannon[GroundCannonTuning.Pool];
    static readonly CannonVolley volley = new CannonVolley();
    // The current world's sprites, by the type's index (1..PerWorld): no key is built to look one up.
    static readonly Art[] worldArt = new Art[GroundCannonTuning.PerWorld + 1];
    static string artWorld;
    static Art volleyArt;              // the live volley's
    static readonly System.Random rng = new System.Random(90210);
    static Sprite[] reticleFrames, dotFrames;
    static SpriteRenderer dotSr;
    static BackdropSet owner;
    static Transform holder, air;
    static SpriteRenderer[] shellSr, ringSr, discSr;
    static GameObject[] hitbox;
    static CircleCollider2D[] hitCol;
    static int slotsBuilt;             // shell slots (renderers and hitbox) built so far
    static int prepStep = -1;          // the warm-up's next step (-1: not asked)
    static string prepWorld;
    static double retryAt;             // a placement that found no room is not tried again until the ground has moved to here
    static bool needSync;
    static Cannon firing;
    static float volleyIn;
    static int placed, typeTurn;
    static bool wasHostile;

    // Tests / previews.
    public static CannonVolley Volley => volley;
    public static int Placed => placed;
    public static int Volleys { get; private set; }
    public static int Charges { get; private set; }
    public static int PlayerHits { get; private set; }
    public static Transform Holder => holder;
    public static bool Busy => firing != null || volley.Threat;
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
            turret = Slice(d.TurretArt, 4, 128f),
            shell = Slice(d.ShellArt, 4, 64f),
            flash = Slice(d.FlashArt, 3, 96f),
            pad = Slice(d.PadArt, 1, 128f),      // (192 px at the base's 128 px a unit: PadScale x the cannon's width)
            afloat = d.world == "Tide" ? Slice(d.AfloatPadArt, 1, 128f) : null,   // (only Tide has a floating platform: no missing-path probe elsewhere)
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
        volleyArt = null;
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
        hitbox = new GameObject[n]; hitCol = new CircleCollider2D[n];
        slotsBuilt = 0;
        dotSr = Renderer(air, "LaserDot", GroundCannonTuning.ReticleOrder + 2);
    }

    // The next `count` shell slots: shell, landing disc and ring renderers, and (in play) the slot's hitbox, its collider off.
    static void BuildSlots(int count)
    {
        if (air == null) return;
        for (int k = 0; k < count && slotsBuilt < GroundCannonTuning.MaxShells; k++)
        {
            int i = slotsBuilt++;
            shellSr[i] = Renderer(air, SlotNames[0], GroundCannonTuning.ShellFarOrder);
            discSr[i] = Renderer(air, SlotNames[1], GroundCannonTuning.ReticleOrder);
            ringSr[i] = Renderer(air, SlotNames[2], GroundCannonTuning.ReticleOrder + 1);
            if (Application.isPlaying) MakeHitbox(i);
        }
    }
    static readonly string[] SlotNames = { "Shell", "Disc", "Ring" };

    static void MakeHitbox(int i)
    {
        hitbox[i] = new GameObject(HitboxName);
        hitbox[i].tag = "Enimey";
        hitbox[i].transform.SetParent(air, false);
        hitCol[i] = hitbox[i].AddComponent<CircleCollider2D>();
        hitCol[i].isTrigger = true;
        hitCol[i].enabled = false;
    }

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
    // view at the middle of the dive, where the cloud veil is thickest, and fade in under it: one low in the firing band, one
    // high in it, one just above the view. After that one more comes in above the view each time the newest has ridden down
    // into it (a long pass: a low boss world's).
    static void Place(BackdropSet set, GroundPlanner planner, AltitudePass pass)
    {
        float top = GroundHalfH(set);
        if (!seeded)
        {
            if (pass.Phase == AltitudePhase.Dive && pass.MoveProgress < SeedAt) return;
            seeded = true;
            PlaceOne(set, planner, top * .12f, top * .42f, true);
            PlaceOne(set, planner, top * .5f, top * .82f, true);
            if (!PlaceOne(set, planner, top + GroundCannonTuning.MaxSize * .7f, top + GroundCannonTuning.MaxSize * .7f + 1.6f, false)) retryAt = planner.Travel + RetryTravel;
            return;
        }
        double newest = double.NegativeInfinity;
        for (int i = 0; i < cannons.Length; i++)
            if (cannons[i] != null && cannons[i].on) newest = System.Math.Max(newest, cannons[i].gy);
        if (newest > planner.Travel + top * .7f) return;
        // (no room in the rows just above the view: the search is not repeated until the ground has moved on a little)
        if (!PlaceOne(set, planner, top + GroundCannonTuning.MaxSize * .7f, top + GroundCannonTuning.MaxSize * .7f + 1.6f, false)) retryAt = planner.Travel + RetryTravel;
    }
    public const float RetryTravel = .3f;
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
    public const float SeedAt = .35f;      // of the dive: the veil is near its peak from here
    public const float FadeInSeconds = .7f;
    static bool seeded;

    // One cannon of the next type in the ground rows [yLo, yHi] (root-local), on its own ground, free and clear. False: no room there.
    static bool PlaceOne(BackdropSet set, GroundPlanner planner, float yLo, float yHi, bool fadeIn)
    {
        int free = -1;
        for (int i = 0; i < cannons.Length && free < 0; i++) if (cannons[i] == null || !cannons[i].on) free = i;
        if (free < 0) return false;
        string world = set.Spec.world;
        var def = GroundCannonTuning.For(world, 1 + typeTurn % GroundCannonTuning.PerWorld);
        if (def == null) return false;
        var a = ArtFor(def);
        if (a.cannon == null && Application.isPlaying) return false;   // (art not installed: no cannon)
        var footprint = GroundCannonTuning.Rule(def);
        float size = GroundCannonTuning.SizeFor(world);
        float rx = GroundPlanner.HalfX(footprint, size), ry = GroundPlanner.HalfY(footprint, size);
        float xr = Mathf.Max(.2f, Mathf.Min(GroundHalfW(set) - size, 2.3f));
        double lo = planner.GroundY(yLo), hi = planner.GroundY(yHi);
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
            if (inside) planner.KeepOut = null;      // (only the painted discs are set aside: Free still holds every claim and lane)
            bool found = planner.Find(rule, size, -xr, xr, lo, hi, rng, out x, out gy, 48);
            planner.KeepOut = keepOut;
            if (!found) { t = tier == 0 ? 3 : tier == 1 ? 6 : tier == 2 ? 8 : tier == 3 ? 10 : 13; continue; }
            if ((inside ? set.Director.GroundPropsTaken(x, gy, rx, ry) : set.Director.GroundTaken(x, gy, rx, ry)) || Crowded(x, gy)) continue;
            int foot = planner.Claim(x, gy, rx, ry);
            if (foot < 0) return false;
            var c = cannons[free] ?? (cannons[free] = new Cannon());
            if (c.root == null)
            {
                c.root = new GameObject("Cannon" + free).transform;
                c.root.SetParent(holder, false);
                c.pad = Renderer(c.root, "Pad", GroundCannonTuning.Order);
                c.shadow = Renderer(c.root, "Shadow", GroundCannonTuning.Order + 1);
                c.sr = c.root.gameObject.AddComponent<SpriteRenderer>();
                c.sr.sortingOrder = GroundCannonTuning.Order + 2;
                c.turretSr = Renderer(c.root, "Turret", GroundCannonTuning.Order + 3);
                c.turret = c.turretSr.transform;
                c.flash = Renderer(c.turret, "Flash", GroundCannonTuning.Order + 4);
                c.shadow.transform.localPosition = new Vector3(GroundCannonTuning.ShadowOffset * .6f, -GroundCannonTuning.ShadowOffset, 0f);
                c.shadow.transform.localScale = Vector3.one * 1.08f;
            }
            c.art = a;
            c.on = true; c.def = def; c.x = x; c.gy = gy; c.rx = rx; c.ry = ry; c.foot = foot;
            c.charge = -1f; c.flashFor = 0f; c.shots = 0; c.fade = fadeIn ? 0f : 1f;
            c.root.gameObject.SetActive(true);
            c.root.localScale = new Vector3(size, size, 1f);
            c.sr.sprite = a.cannon != null ? a.cannon[0] : null;
            // (on its fallback ground with a floating pad to stand on -- Tide on water: the moored platform, not the quay slab)
            c.afloat = !story && (def.alt & GroundClass.Water) != 0 && a.afloat != null;
            c.pad.sprite = c.afloat ? a.afloat[0] : a.pad != null ? a.pad[0] : null;
            c.shadow.sprite = ReticleDisc;
            c.turretSr.sprite = a.turret != null ? a.turret[0] : null;
            c.pad.enabled = c.pad.sprite != null; c.shadow.enabled = c.shadow.sprite != null; c.turretSr.enabled = c.turretSr.sprite != null;
            c.deg = 0f; c.turret.localRotation = Quaternion.identity;
            c.root.localPosition = new Vector3(x, planner.Y(gy), 0f);
            // a tracker starts looking straight down the lane at the ship's row
            Vector2 ship = Ship(); float laneHalf = Lane().x;
            c.aim = new CannonAim { dot = new Vector2(Mathf.Clamp(c.root.position.x, -laneHalf, laneHalf), ship.y) };
            Paint(set, c, 0);
            placed++; typeTurn++;
            return true;
        }
        return false;
    }

    static void Ride(BackdropSet set, GroundPlanner planner, float dt)
    {
        float bottom = -GroundHalfH(set) - GroundCannonTuning.MaxSize;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on) continue;
            float y = planner.Y(c.gy);
            c.root.localPosition = new Vector3(c.x, y, 0f);
            if (y < bottom && c != firing) { Release(planner, c); continue; }
            if (c.fade < 1f) c.fade = Mathf.Min(1f, c.fade + dt / FadeInSeconds);
            if (c.flashFor > 0f) c.flashFor -= dt;
            // the turret: a tracker turns after its aim point (idle: drifting after the ship; firing: CannonAim, stepped in Fire)
            if (c.def.Tracks)
            {
                if (c != firing && dt > 0f) c.aim.Idle(dt, Ship(), Lane().x);
                Vector2 d = c.aim.dot - (Vector2)c.root.position;
                if (d.sqrMagnitude > 1e-4f)
                {
                    float want = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
                    c.deg = dt > 0f ? Mathf.MoveTowardsAngle(c.deg, want, GroundCannonTuning.TurretTurnRate * dt) : c.deg;
                    c.turret.rotation = Quaternion.Euler(0f, 0f, c.deg);
                }
            }
            int frame = c.flashFor > 0f ? 3 : c != firing ? 0 : c.def.Tracks ? (c.aim.Locked ? 2 : 1) : (c.charge < GroundCannonTuning.ChargeSeconds * .5f ? 1 : 2);
            Paint(set, c, frame);
        }
    }

    // The emplacement as drawn: pad, contact shadow, base and turret at the ground's grade; the firing turret and the flash bright.
    static void Paint(BackdropSet set, Cannon c, int frame)
    {
        var a = c.art ?? (c.art = ArtFor(c.def));
        float dim = GroundCannonTuning.DimFor(set), alpha = c.fade * set.Alpha;
        var ground = new Color(dim, dim, dim, alpha);
        c.sr.color = ground;
        c.pad.color = ground;
        c.shadow.color = new Color(0f, 0f, 0f, GroundCannonTuning.ShadowAlpha * alpha);
        if (a.turret != null) c.turretSr.sprite = a.turret[Mathf.Clamp(frame, 0, a.turret.Length - 1)];
        // (the glow frames carry their light; the base and the pad stay at the ground's grade)
        float lit = frame == 0 ? dim : Mathf.Lerp(dim, 1f, .6f);   // (at rest it is drawn like its base; aiming, locked and firing it lights up)
        c.turretSr.color = new Color(lit, lit, lit, alpha);
        c.flash.enabled = c.flashFor > 0f && a.flash != null;
        if (c.flash.enabled)
        {
            float u = 1f - Mathf.Clamp01(c.flashFor / GroundCannonTuning.FlashSeconds);
            c.flash.sprite = a.flash[Mathf.Min(2, (int)(u * 3f))];
            c.flash.color = c.def.glow;
            c.flash.transform.localPosition = c.def.Tracks ? new Vector3(0f, GroundCannonTuning.MuzzleOffset, 0f) : Vector3.zero;
            c.flash.transform.localScale = Vector3.one * 1.1f;
        }
    }

    // Where a cannon's shells leave it: a tracker's muzzle tip (it turns with the turret), a fixed type's middle.
    static Vector3 MuzzleOf(Cannon c)
    {
        if (c == null || c.root == null) return Vector3.zero;
        return c.def.Tracks && c.turret != null ? c.turret.TransformPoint(new Vector3(0f, GroundCannonTuning.MuzzleOffset, 0f)) : c.root.position;
    }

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

    static void Fire(BackdropSet set, bool hostile, float dt)
    {
        if (dt <= 0f) return;
        if (firing != null)
        {
            // a charge under way: it runs out and fires (the telegraph is never cut short), unless the threat stood down
            if (!hostile || !firing.on) { firing.charge = -1f; firing.aim.End(); firing = null; return; }
            firing.charge += dt;
            var lane = Lane();
            Vector2 ship = Ship(), at = ship;
            if (firing.def.Tracks)
            {
                // swing on, lock, fire at the LOCKED point (never a lead)
                if (!firing.aim.Step(dt, ship, lane.x)) return;
                at = firing.aim.dot;
                firing.aim.End();
            }
            else if (firing.charge < GroundCannonTuning.ChargeSeconds) return;
            LastAim = at;
            System.Array.Clear(burned, 0, burned.Length);
            volley.Begin(firing.def, at, ship, lane.x, lane.y, lane.z, rng, Loop());
            volleyArt = firing.art;
            firing.charge = -1f;
            firing.flashFor = GroundCannonTuning.FlashSeconds;
            muzzle = firing;
            firing = null;
            Volleys++;
            volleyIn = GroundCannonTuning.VolleyGap(Loop());
            return;
        }
        volleyIn -= dt;
        // the volley has just landed: with an elite in the fight it is the elites' turn first
        bool threat = volley.Threat;
        if (volleyLive && !threat && EliteDogfight.Alive > 0) volleyIn = Mathf.Max(volleyIn, GroundCannonTuning.EliteTurnSeconds);
        volleyLive = threat;
        // a cannon in the firing band of the view: the one that has fired least (so the world's types take turns), the highest of those
        float k = Mathf.Max(1f, set.GroundScale);
        Cannon best = null;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on || c.fade < 1f) continue;
            float y = c.root.localPosition.y * k;
            if (y < GroundCannonTuning.FireFromY * set.HalfHeight || y > GroundCannonTuning.FireToY * set.HalfHeight) continue;
            if (best == null || c.shots < best.shots || (c.shots == best.shots && y > best.root.localPosition.y * k)) best = c;
        }
        HasReadyCannon = hostile && best != null;
        // the elites have had their attack: the cannons' turn comes as soon as the board is clear (EliteDogfight.CannonsTurn)
        if (EliteDogfight.CannonsTurn) volleyIn = Mathf.Min(volleyIn, GroundCannonTuning.BreatherSeconds);
        if (!hostile || volleyIn > 0f || volley.Busy || !Allowed()) return;
        if (best == null) return;
        firing = best;
        best.charge = 0f;
        best.shots++;
        if (best.def.Tracks) best.aim.Begin();
        Charges++;
        EliteDogfight.OnVolley();
    }

    static Cannon muzzle;   // the cannon the live volley came from
    static bool volleyLive;
    // A cannon stands in the firing band right now and the pass is hostile (the dogfight's turn-taking reads it).
    public static bool HasReadyCannon { get; private set; }
    public static Vector2 LastAim { get; private set; }     // where the last volley was aimed (a tracker's locked point)
    public static bool Aiming => firing != null && firing.def.Tracks && !firing.aim.Locked;
    public static bool Locked => firing != null && firing.def.Tracks && firing.aim.Locked;
    public static Vector2 AimDot => firing != null ? firing.aim.dot : LastAim;

    static void Fly(float dt)
    {
        DrawDot();
        if (!volley.Busy) { if (air != null && shown) HideAir(); return; }
        Vector2 ship = Ship();
        volley.Step(dt, ship);
        if (air == null) return;
        shown = true;
        var def = volley.Def;
        var a = volleyArt ?? (volleyArt = ArtFor(def));
        needSync = false;
        Vector3 from = muzzle != null && muzzle.root != null ? MuzzleOf(muzzle) : air.position + new Vector3(0f, 3f, 0f);
        float hitFrom = CannonVolley.HitFrom;
        for (int i = 0; i < volley.shells.Length; i++)
        {
            var s = volley.shells[i];
            bool lethal = CannonVolley.Lethal(s);
            Arm(i, lethal, s);
            if (lethal && dt > 0f) Burn(i, s);       // (a PAUSE burns nothing: the world's dt is 0)
            if (!s.on) { shellSr[i].enabled = ringSr[i].enabled = discSr[i].enabled = false; continue; }
            // the reticle: a ring closing onto the landing disc, the shadow filling in; white-hot while it can hit
            bool mark = CannonVolley.Shown(s);
            ringSr[i].enabled = discSr[i].enabled = mark && reticleFrames != null;
            if (ringSr[i].enabled)
            {
                float total = s.delay + s.flight;
                float u = Mathf.Clamp01((volley.Clock) / Mathf.Max(.01f, total));
                float d = s.radius * 2f;
                Vector3 at = new Vector3(s.target.x, s.target.y, 0f);
                ringSr[i].sprite = reticleFrames[0];
                discSr[i].sprite = reticleFrames[1];
                ringSr[i].transform.position = at; discSr[i].transform.position = at;
                ringSr[i].transform.localScale = Vector3.one * d * Mathf.Lerp(2.2f, 1f, u * u);
                discSr[i].transform.localScale = Vector3.one * d;
                Color g = def.glow;
                bool hot = s.Launched && s.H >= hitFrom;
                ringSr[i].color = hot ? Color.white : new Color(g.r, g.g, g.b, s.tracking ? .95f : .8f);
                discSr[i].color = hot ? new Color(1f, .25f, .2f, .6f) : new Color(0f, 0f, 0f, Mathf.Lerp(.12f, .45f, u));
            }
            // the shell: from the muzzle (a fragment: from where its carrier split) to the reticle, growing as it comes
            bool flying = s.Launched && a.shell != null;
            shellSr[i].enabled = flying;
            if (!flying) continue;
            Vector3 start = from;
            if (s.parent >= 0) { var p = volley.shells[s.parent]; start = new Vector3(p.target.x, p.target.y, 0f); }
            float h = Mathf.Clamp01(s.H);
            Vector3 pos = Vector3.LerpUnclamped(start, new Vector3(s.target.x, s.target.y, 0f), CannonVolley.Path(h));
            float size = s.radius * 2f * 1.15f * CannonVolley.Scale(h);
            float alpha = 1f;
            if (s.age > s.flight + GroundCannonTuning.LingerSeconds || s.spent || (s.harmless && s.Arrived))
            {
                // past the camera: it bursts outward and is gone
                float b = Mathf.Clamp01((s.age - s.flight) / (GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds));
                size *= 1f + 1.2f * b;
                alpha = 1f - b;
            }
            shellSr[i].sprite = a.shell[(int)(volley.Clock * 12f) & 3];
            shellSr[i].transform.position = pos;
            shellSr[i].transform.localScale = Vector3.one * size;
            shellSr[i].color = new Color(1f, 1f, 1f, alpha);
            shellSr[i].sortingOrder = h >= GroundCannonTuning.ShellNearFrom ? GroundCannonTuning.ShellNearOrder : GroundCannonTuning.ShellFarOrder;
        }
        // (one physics sync for all the hitboxes armed this frame, not one each)
        if (needSync) { needSync = false; Physics2D.SyncTransforms(); }
    }

    static bool shown;

    // A tracker's laser dot: tinted and chasing while it aims, a white bracket once it has locked.
    static void DrawDot()
    {
        if (dotSr == null) return;
        bool on = firing != null && firing.def.Tracks && dotFrames != null;
        dotSr.enabled = on;
        if (!on) return;
        bool locked = firing.aim.Locked;
        dotSr.sprite = dotFrames[locked ? 1 : 0];
        dotSr.transform.position = new Vector3(firing.aim.dot.x, firing.aim.dot.y, 0f);
        dotSr.transform.localScale = Vector3.one * (locked ? .6f : .34f);
        Color g = firing.def.glow;
        dotSr.color = locked ? Color.white : new Color(g.r, g.g, g.b, .85f);
    }

    static void HideAir()
    {
        shown = false;
        for (int i = 0; i < shellSr.Length; i++)
        {
            shellSr[i].enabled = ringSr[i].enabled = discSr[i].enabled = false;
            if (hitCol[i] != null && hitCol[i].enabled) hitCol[i].enabled = false;
        }
        muzzle = null;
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
        shellSr = ringSr = discSr = null; dotSr = null; hitbox = null; hitCol = null;
        slotsBuilt = 0;
        retryAt = 0.0;
        needSync = false;
        volleyArt = null;
        volley.Clear();
        firing = muzzle = null;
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
        ReleaseArt();   // the sliced sprites go with the visit (their textures are the world's to unload: AssetSweep)
    }

    public static void ResetCounters() { placed = 0; Volleys = 0; Charges = 0; PlayerHits = 0; }

    // Tests: fire `def` now at the ship (no cannon needed), through the same budget.
    public static void FireNow(CannonDef def)
    {
        var lane = Lane();
        volley.Begin(def, Ship(), lane.x, lane.y, lane.z, rng, Loop());
        volleyArt = null;
        Volleys++;
    }
}
