using UnityEngine;

// WHERE A LOW BOSS COMES OUT OF THE GROUND (docs/altitude-change.md): the Dune-Eater erupts from the sand and the Iron Kraken
// rises from the sea -- so the ground under the emergence must BE open sand or open water, on every variant of the two
// worlds: never a building, a rooftop, a dock, a road, a painted feature, a keep-out disc or a live prop.
//
// When the boss's entrance starts (BossEmergence.Pick, with the ship down low for this world's boss) the ground on screen is
// searched for a patch the boss's breach fits on, using the world's own backdrop data:
//   * the variant's placement mask (GroundPlanner.Match / Ring): every sample of the footprint AND of a rim round it is open
//     sand (Desert: Water | Open -- dunes, troughs, flats; never C, a painted feature) or open water (Tide: Water);
//   * the planner is Free there: no painted keep-out disc (TideBaked / the Desert's), no lane, no claimed footprint (props,
//     sites, wanderers, the cannons);
//   * the world's own props are clear (BackdropDirector.GroundTaken).
// The patch nearest the boss's resting place wins and is CLAIMED for the fight, so nothing is placed on it afterwards. The boss
// rises there -- its emergence frames (Bosses/<Key>_emerge: the ground bulging, the breach, the body through, sand or water
// pouring off) drawn at the patch as it rides the ground, a shadow and a tremor first -- then settles onto its resting place.
//   IN VIEW     a patch of EmergeRadius, else of MinRadius, in the upper part of the view: it comes out of the ground there.
//   AHEAD       none in view (a built-up stretch of the loop is passing): the nearest patch just above the view, still on
//               open sand / water -- it comes out of the ground there, out of sight, and sweeps in over the top edge.
//   NEVER       through a prop or painted structure; props are never moved or removed. With no patch at all within
//               LookAhead (no shipped variant: LowBossTest sweeps every one), the boss arrives the ordinary way, from the sky.
public static class LowBossEmergence
{
    public const float EmergeRadius = .6f;     // ground units: the breach in the ground and its plume / splash (the boss itself rises above the ground)
    public const float MinRadius = .45f;       // the tightest patch it will still use
    public const float Rim = 1.25f;            // a ring this much wider must be open too
    public const float Step = .2f;             // the search grid (ground units)
    public const float LookAhead = 18f;        // ground units above the view the fallback searches (half a loop of the ground)
    public const float HoldShare = .6f;        // of the arrival spent coming out of the ground, before it moves to its rest
    public const float EmergeScale = .92f;     // the boss's scale while its emergence frames play (they carry their own growth)
    public const float SweepScale = .6f;       // ... and when it comes in from a patch above the view
    public const int Frames = 10, Columns = 5, Rows = 2;
    public const int Order = GroundCannonTuning.Order + 2;   // on the ground, over the cannons (and, like them, under the cloud veil)

    public struct Patch
    {
        public bool found, inView;
        public float x; public double gy;
        public float radius;
    }

    static Transform anchor, shadow;
    static SpriteRenderer shadowSr;
    static BackdropSet owner;
    static Patch live;
    static int foot = -1;
    static readonly System.Collections.Generic.Dictionary<string, Sprite[]> frames = new System.Collections.Generic.Dictionary<string, Sprite[]>();

    public static Patch Last => live;
    public static int Picks { get; private set; }
    public static Transform Anchor => anchor;

    // The ground a boss of `world` may come out of.
    public static GroundClass OpenGround(string world)
    {
        return world == "Tide" ? GroundClass.Water : GroundClass.Water | GroundClass.Open;
    }

    // Is a footprint of `r` at (x, gy) open ground, free and clear of every prop?
    public static bool Fits(BackdropSet set, float x, double gy, float r)
    {
        var dir = set != null ? set.Director : null;
        var planner = dir != null ? dir.GroundPlan : null;
        if (planner == null) return false;
        var on = OpenGround(set.Spec.world);
        if (planner.Mask != null)
        {
            if (planner.Match(x, gy, r, r, on) < .999f) return false;
            if (planner.Ring(x, gy, r, r, 1f, on) < .999f || planner.Ring(x, gy, r, r, Rim, on) < .999f) return false;
        }
        // (the rim is about the GROUND: open sand / water a little wider than the breach. Against keep-outs, claims and props it
        // is the breach itself that must be clear: they already carry their own margins.)
        if (!planner.Free(x, gy, r, r) || dir.GroundTaken(x, gy, r, r)) return false;
        // ... and EVERY cell of the mask under the footprint and its rim (the samples above only look at a few dozen points:
        // a single painted cell -- a jetty, a rock, a ruin's corner -- between them must not get through)
        if (planner.Mask != null)
        {
            float rr = r * Rim + DenseMargin;
            for (float dy = -rr; dy <= rr; dy += DenseStep)
                for (float dx = -rr; dx <= rr; dx += DenseStep)
                    if (dx * dx + dy * dy <= rr * rr && (planner.ClassAt(x + dx, gy + dy) & on) == 0) return false;
        }
        return true;
    }
    public const float DenseStep = .05f, DenseMargin = .17f;   // (a mask cell is ~.116 wide: every cell the rim's disc touches is looked at)

    // The patch for a boss resting at (restX, restY) of the view (root-local, as drawn). Deterministic: a grid scan.
    public static Patch Find(BackdropSet set, float restX, float restY)
    {
        var none = new Patch();
        var dir = set != null ? set.Director : null;
        var planner = dir != null ? dir.GroundPlan : null;
        if (planner == null || !planner.Ready) return none;
        float k = Mathf.Max(1f, set.GroundScale);
        float halfW = set.HalfWidth / k, halfH = set.HalfHeight / k;
        float gx = restX / k, gyRest = restY / k;
        for (int pass = 0; pass < 4; pass++)
        {
            // in view first (the full breach, then the tightest one); only then just above the view
            float r = (pass & 1) == 0 ? EmergeRadius : MinRadius;
            bool inView = pass < 2;
            float xr = Mathf.Max(0f, Mathf.Min(halfW - r * .6f, 2.4f / k + .6f));
            float y0 = inView ? -halfH * .1f : halfH + r * 1.1f;
            float y1 = inView ? halfH - r * .7f : halfH + LookAhead;
            float best = float.PositiveInfinity;
            var found = none;
            for (float y = y0; y <= y1; y += Step)
                for (float x = -xr; x <= xr + 1e-3f; x += Step)
                {
                    float d = inView ? (x - gx) * (x - gx) + (y - gyRest) * (y - gyRest) : (y - y0) + Mathf.Abs(x - gx) * .5f;
                    if (d >= best) continue;
                    double gy = planner.GroundY(y);
                    if (!Fits(set, x, gy, r)) continue;
                    best = d;
                    found = new Patch { found = true, inView = inView, x = x, gy = gy, radius = r };
                }
            if (found.found) return found;
        }
        return none;
    }

    // BossEmergence.Pick: the origin for a low boss, when the ship is down for this world's boss and a patch exists.
    public static bool TryPick(out BossEmergence.Origin origin)
    {
        origin = default(BossEmergence.Origin);
        if (!AltitudeChange.LowBossFight) return false;
        var set = AltitudeChange.Set;
        if (set == null || set.Root == null) return false;
        Vector3 rest = new Vector3(0f, BossConfig.BossY, 0f) - set.Root.position;
        var patch = Find(set, rest.x, rest.y);
        if (!patch.found) return false;
        Hold(set, patch);
        origin = new BossEmergence.Origin
        {
            hasSite = true,
            site = new LandingSite { anchor = anchor, local = Vector3.zero, scale = 1f, order = Order, id = -77, kind = LandingKind.Ground, emerge = true },
            position = anchor.position,
            scale = patch.inView ? EmergeScale : SweepScale,
            order = Order,
            emerge = true,
            low = patch.inView,
        };
        return true;
    }

    // Claims the patch and pins the anchor (and the shadow) to it on the ground plane.
    public static void Hold(BackdropSet set, Patch patch)
    {
        Release();
        owner = set;
        live = patch;
        Picks++;
        var planner = set.Director.GroundPlan;
        foot = planner.Claim(patch.x, patch.gy, patch.radius * Rim, patch.radius * Rim);
        var holder = new GameObject("LowBossEmergence").transform;
        holder.SetParent(set.Root, false);
        set.AddToGround(holder);
        anchor = new GameObject("Anchor").transform;
        anchor.SetParent(holder, false);
        shadow = new GameObject("Shadow").transform;
        shadow.SetParent(anchor, false);
        shadowSr = shadow.gameObject.AddComponent<SpriteRenderer>();
        shadowSr.sortingOrder = Order - 1;
        shadowSr.sprite = GroundCannons.ReticleDisc;
        shadowSr.enabled = false;
        Ride(0f);
    }

    // Each frame of the entrance (BossActor.StepArrival): the anchor rides the ground; `k` is the arrival's progress.
    public static void Ride(float k)
    {
        if (anchor == null || owner == null || owner.Director == null) return;
        var planner = owner.Director.GroundPlan;
        if (planner == null) return;
        anchor.localPosition = new Vector3(live.x, planner.Y(live.gy), 0f);
        if (shadowSr != null)
        {
            // the shadow under the ground before it breaks: grows through the first third, gone as the body comes through
            float u = Mathf.Clamp01(k / .35f);
            shadowSr.enabled = shadowSr.sprite != null && k < .5f;
            shadow.localScale = Vector3.one * live.radius * 2f * Mathf.Lerp(.5f, 1.15f, u);
            shadowSr.color = new Color(0f, 0f, 0f, .45f * Mathf.Clamp01(1f - (k - .3f) / .2f));
        }
    }

    // The emergence flipbook of a boss (Resources/Bosses/<Key>_emerge: Frames cells, Columns x Rows, the top row first; a cell
    // is the body atlas's cell, frame 9 registered on the idle pose), or null when it has none.
    // Only the low bosses have one (their art key is their world's name).
    public static bool Has(BossDef boss) { return boss != null && AltitudeTuning.LowBoss(boss.artKey); }
    public static string SheetPath(BossDef boss) { return "Bosses/" + boss.artKey + "_emerge"; }

    // WorldArtCaches: the world is left -- the sliced frames go (the sheet itself is the asset sweep's).
    public static void ReleaseFrames()
    {
        foreach (var f in frames.Values)
            if (f != null) foreach (var s in f) if (s != null) BossUtil.Kill(s);
        frames.Clear();
    }

    public static Sprite[] FramesFor(BossDef boss)
    {
        if (!Has(boss)) return null;
        Sprite[] f;
        if (frames.TryGetValue(boss.artKey, out f) && (f == null || f[0] != null)) return f;
        var tex = Resources.Load<Texture2D>(SheetPath(boss));
        if (tex == null) { frames[boss.artKey] = null; return null; }
        float w = tex.width / (float)Columns, h = tex.height / (float)Rows;
        f = new Sprite[Frames];
        for (int i = 0; i < Frames; i++)
        {
            int r = i / Columns, c = i % Columns;
            f[i] = Sprite.Create(tex, new Rect(c * w, tex.height - (r + 1) * h, w, h), new Vector2(.5f, .5f), w, 0, SpriteMeshType.FullRect);
            f[i].name = tex.name + "_" + i;
        }
        frames[boss.artKey] = f;
        return f;
    }

    public static int FrameAt(float k) { return Mathf.Clamp((int)(Mathf.Clamp01(k / HoldShare) * Frames), 0, Frames - 1); }

    public static void Release()
    {
        if (owner != null && owner.Director != null && foot >= 0)
        {
            var planner = owner.Director.GroundPlan;
            if (planner != null) planner.Release(foot);
        }
        foot = -1;
        if (anchor != null && anchor.parent != null) BossUtil.Kill(anchor.parent.gameObject);
        anchor = shadow = null; shadowSr = null;
        owner = null;
        live = default(Patch);
    }
}
