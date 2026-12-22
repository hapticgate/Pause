using System.Collections.Generic;
using UnityEngine;

// Spawns, moves and animates one world's set pieces and particles.
//
// Each world schedules a few "events" (a ringed planet sweeping past, an
// aurora flare, an eruption) on timers so something happens every few
// seconds, while pools cap how much is ever on screen at once. All motion is
// integrated from the scaled dt WorldBackdrop passes in -- nothing here reads
// Time.*, so a paused game is a still frame.
public abstract class BackdropDirector
{
    protected BackdropSet set;
    protected BackdropAtlas fx, anim;
    protected readonly System.Random rng;       // own stream: never perturbs gameplay's Random
    protected readonly List<BackdropPool> pools = new List<BackdropPool>();
    protected float clock;

    protected BackdropDirector(int seed) { rng = new System.Random(seed); }

    public IList<BackdropPool> Pools { get { return pools; } }

    public void Init(BackdropSet owner)
    {
        set = owner;
        fx = owner.Fx;
        anim = owner.Anim;
        Build();
        // the story's gun ground, when the variant names one (Backdrop3/v<n>/guns.json; Ember keeps its own in overlays.json)
        storyGuns = GroundPlan != null && owner.Spec.variantSets > 0 ? GunGround.Load(BackdropCatalog.TileFolder(owner.Spec.world, owner.Variant)) : null;
    }
    GunGround storyGuns;

    protected abstract void Build();
    protected abstract void Step(float dt, float v);

    // Releases anything the director created itself (materials, textures).
    public virtual void Teardown() { }

    // Where elite ships may sit parked on this world's terrain right now
    // (LandingSites / EliteDirector). Appends to `into`; a world without
    // elites (yet) reports none.
    public virtual void LandingSites(List<LandingSite> into) { }

    // The elite director wants a body of one of the kinds in `launchFrom` (comma separated, LandingSite.KindOf) in view in a few
    // seconds: bring one in if this world can (Space's docks). True: one is on screen or entering.
    public virtual bool BringHome(string launchFrom) { return false; }

    // Does the ground on screen carry a dock of one of the kinds in `launchFrom`? (A climb world's bands each carry their own docks: the
    // elite director deals the elite whose home this band has first.) Every other world: yes.
    public virtual bool CarriesHome(string launchFrom) { return true; }

    // THE GROUND, for anything that stands on it from outside the director (the altitude change's ground cannons): the world's
    // planner (its mask, its keep-outs, every claimed footprint) -- null for a world without one (Space) -- and the world's own
    // further checks a planner does not hold (live props' keep-out boxes, plume columns, palls). A spot is free for a footprint
    // when GroundPlan.Free(...) and !GroundTaken(...); it is then Claimed on the planner, so the world's own pieces (props, sites,
    // worms, wanderers, whales) keep clear of it exactly as they keep clear of each other.
    public virtual GroundPlanner GroundPlan { get { return null; } }
    public virtual bool GroundTaken(float x, double gy, float rx, float ry) { return false; }
    // ... the same, LIVE props only (a world whose GroundTaken also answers for its painted keep-outs says so here): for a
    // piece that stands as part of a painted place (a cannon on a rooftop of the drowned city).
    public virtual bool GroundPropsTaken(float x, double gy, float rx, float ry) { return GroundTaken(x, gy, rx, ry); }
    // ... and does the world's story name the ground its ground cannons stand on (a story loop's GUN GROUND: GunGround, discs in tile
    // texels with a story reason each)? Then GroundCannons SEARCHES that ground (an exhaustive Scan behind the random Find) instead of
    // stumbling on it with random tries. (null: every world and variant without one, unchanged)
    public virtual GunGround Guns => storyGuns;
    public bool HasGunGround => Guns != null && Guns.Count > 0;
    // Is the WHOLE box (centre, half-sizes) on the story's gun ground? (none: false)
    public bool OnGunGround(float x, double gy, float rx, float ry) { var g = Guns; return g != null && g.On(GroundPlan, x, gy, rx, ry); }
    // ON GUN GROUND ONLY: the story names ALL the ground its cannons stand on, so GroundCannons places them on its discs and nowhere else
    // (every world with gun ground but Ember: its loops' open flats outside the keep-outs are story ground too, and its discs are the
    // painted places inside them -- GroundCannons' first tier, unchanged).
    public virtual bool GunGroundOnly => HasGunGround;
    // ... and a footprint the gun search refuses there: off the gun ground, or on a live prop (a world adds its own: Frost's decal sites).
    // The painted keep-outs are set aside: a disc may lie on the painted place itself, its whole footprint on the story's ground.
    public virtual bool GunTaken(float x, double gy, float rx, float ry) { return !OnGunGround(x, gy, rx, ry) || GroundPropsTaken(x, gy, rx, ry); }

    // THE WORLD'S SOFT CLOUD (user, 1.3.0: "i like these clouds ... can we use the first clouds i showed you for around the level
    // and for gravity rush"): the painted banks of its ceiling and its wisps, with the materials (the grade, the ceiling's alpha
    // thickening) and the tints the world draws them in. AltitudeClouds borrows them -- never copies or owns them -- for every
    // cloud at the ship's height and for the dive's deck, so a planet's clouds are one hand. A world without them: default.
    public struct SoftCloudArt
    {
        public Sprite[] banks, wisps;
        public Material bankMaterial, wispMaterial;   // (null: the sprites' default material)
        public Color bankTint, wispTint;              // rgb the world's tint; a its alpha share
        public bool Ok => banks != null && banks.Length > 0;
    }
    public virtual SoftCloudArt SoftClouds => default;
    protected static Material MaterialOf(BackdropPool pool) { return pool != null && pool.items.Count > 0 ? pool.items[0].sr.sharedMaterial : null; }

    // seconds this director has run (scaled time)
    public float Elapsed => clock;

    public void Tick(float dt, float velocity)
    {
        clock += dt;
        Step(dt, velocity);
    }

    // ------------------------------------------------------------ helpers --

    protected float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    protected bool Chance(double p) { return rng.NextDouble() < p; }
    protected T Pick<T>(T[] options) { return options[rng.Next(options.Length)]; }

    protected float HalfW { get { return set.HalfWidth; } }
    protected float HalfH { get { return set.HalfHeight; } }
    // The walls cover the outer strip; set pieces hug the playfield edges.
    protected float EdgeX { get { return Mathf.Min(HalfW, 2.5f); } }

    protected BackdropPool Pool(string layer, int capacity, bool blend = false, int orderOffset = 0)
    {
        var spec = set.Spec;
        var p = new BackdropPool(set.Root, layer, capacity, spec.Order(layer) + orderOffset,
                                 set.DepthZ(layer), blend);
        pools.Add(p);
        if (spec.OnGroundPlane(layer)) set.AddToGround(p.Holder);   // (scaled with the ground by an altitude change)
        return p;
    }

    protected void SetSprite(BackdropPiece p, Sprite s, float widthUnits)
    {
        p.sr.sprite = s;
        if (p.blend != null) p.blend.sprite = s;
        float w = s != null ? s.bounds.size.x : 1f;
        p.size = widthUnits;
        float k = widthUnits / Mathf.Max(0.0001f, w);
        p.root.localScale = new Vector3(k, k, 1f);
    }

    protected void Place(BackdropPiece p)
    {
        p.root.localPosition = new Vector3(p.x, p.y, 0f);
    }

    protected void Paint(BackdropPiece p, float alpha)
    {
        Color c = p.color;
        c.a *= alpha * set.Alpha;
        p.sr.color = c;
        if (p.blend != null && p.frames == null) p.blend.color = new Color(0, 0, 0, 0);
    }

    // Standard drift: parallax with the world plus the piece's own velocity.
    // Returns false (and recycles the piece) once it has left the view.
    protected bool Drift(BackdropPiece p, float dt, float v)
    {
        p.age += dt;
        p.x += p.vx * dt;
        p.y += (p.vy - p.rate * v) * dt;
        Place(p);
        float margin = p.size * 0.9f + 1f;
        if (p.y < -HalfH - margin || p.y > HalfH + margin + 6f ||
            Mathf.Abs(p.x) > HalfW + margin + 4f)
        {
            Despawn(p);
            return false;
        }
        return true;
    }

    // A ground piece is recycled once it is wholly below the view. Its smoke / steam plumes rise ABOVE it (up to ~PlumeReach
    // x its width over its centre), so the piece must outlive its plume's last pixel on screen: recycling at the plate's own
    // edge made a plume still in view vanish in one frame (a cut-off column).
    public const float PlumeReach = 1.3f;
    protected float GroundDespawnY(BackdropPiece p, AmbientEmitters ambient)
    {
        float reach = ambient != null && ambient.HasRisingPlume(p) ? PlumeReach : 0f;   // only a piece with smoke / steam on it lingers
        return -HalfH - p.size * (.9f + reach) - .5f;
    }

    protected void Despawn(BackdropPiece p)
    {
        if (p.children != null)
            foreach (var c in p.children) if (c != null) c.Show(false);
        p.Show(false);
    }

    protected float SpawnY(float size) { return HalfH + size * 0.6f + 0.3f; }

    // A countdown that fires at random intervals in [min, max].
    protected class Timer
    {
        readonly float min, max;
        float left;
        public Timer(float min, float max, float first) { this.min = min; this.max = max; left = first; }
        public bool Tick(float dt, System.Random rng)
        {
            left -= dt;
            if (left > 0f) return false;
            left = min + (float)rng.NextDouble() * (max - min);
            return true;
        }
    }

    // Particles that recycle: when one leaves the view it re-enters on the
    // opposite edge. Used for stars, snow, spores, embers, ash and dust.
    protected void Scatter(BackdropPool pool, Sprite sprite, float minSize, float maxSize, Color[] colors,
                           float rate)
    {
        foreach (var p in pool.items)
        {
            p.Show(true);
            SetSprite(p, sprite, Rand(minSize, maxSize));
            p.x = Rand(-HalfW, HalfW);
            p.y = Rand(-HalfH, HalfH);
            p.phase = Rand(0f, 6.283f);
            p.color = Pick(colors);
            p.rate = rate;
            Place(p);
        }
    }

    protected void Recycle(BackdropPiece p, float extraVy, float dt, float v, float sway)
    {
        p.age += dt;
        p.y += (extraVy - p.rate * v) * dt;
        p.x += Mathf.Sin(p.age * 1.7f + p.phase) * sway * dt;
        float lim = HalfH + 0.4f;
        if (p.y < -lim) { p.y += 2f * lim; p.x = Rand(-HalfW, HalfW); }
        else if (p.y > lim) { p.y -= 2f * lim; p.x = Rand(-HalfW, HalfW); }
        if (p.x < -HalfW - 0.3f) p.x += 2f * HalfW + 0.6f;
        else if (p.x > HalfW + 0.3f) p.x -= 2f * HalfW + 0.6f;
        Place(p);
    }
}
