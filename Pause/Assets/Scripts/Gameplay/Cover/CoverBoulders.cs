using UnityEngine;

// COVER BOULDERS: big decorative LANDFORMS of the backdrop (docs/cover-boulders.md), in every world.
//
// A huge landform stands at each AUTHORED SITE of the live backdrop layout (LandformSites: Backdrop3/v<n>/landforms.json, a story
// reason each; CoverBoulderDirector puts it up as its spot of the ground comes into view, the table CoverBoulderTable says how it
// looks) -- never at a random time or place. It is pinned to the backdrop's ground, drawn IN its ground space (BackdropSet.LandformHolder)
// on the ground plane under everything else (CoverBoulder.OrderFor), so it scrolls, scales and shakes with it. It is scenery only: it has
// no collision and no effect on the ship, shots, beams, enemies, elites or world hazards. A boss arriving, a world change
// or a death just fades it out.
//
// Everything is pooled (Slots boulders, built once by Prewarm) and steps on the world's clock.
public static class CoverBoulders
{
    // ---- tunables (the per-world numbers are CoverBoulderTable) ----
    public const int Slots = 2;                  // pool size; MaxAlive 1 on screen, the 2nd slot is a fade still playing
    public const int MaxAlive = 1;
    public const float FirstSeconds = 20f;       // none in the first 20 s of a world (the 8 s calm start is inside it)
    public const float BossLeadSeconds = 14f;    // none in the run-up to a boss
    public const float SpawnMargin = .4f;        // enters this far above the view
    // bigger and slower than the old cover boulders, with a steady depth haze
    public const float DecorScale = 1.5f, DecorHaze = .2f, DecorMaxShare = .98f;    // a boulder is at most this share of the rail-to-rail width wide

    // test / tool switches
    public static bool Disabled;                 // (a scene without boulders)
    public static bool TestAnyWorld;             // spawn in worlds whose art is not wired (they borrow Space's)

    public static int Spawned;                   // (tests, previews)

    // ---- the pool ----
    static readonly CoverBoulder[] pool = new CoverBoulder[Slots];
    static GameObject root;
    static readonly StepContext ctx = new StepContext();

    public sealed class StepContext
    {
        public float viewBottom;
    }

    public static Transform Root
    {
        get
        {
            if (root == null) { root = new GameObject("~CoverBoulders"); pool[0] = pool[1] = null; }
            return root.transform;
        }
    }

    // The pool's root when it exists (never makes one: a release must not rebuild the pool).
    public static Transform PoolRoot => root != null ? root.transform : null;

    // Builds the pool (once); the director calls it at scene start so nothing is made mid-run.
    public static void Prewarm()
    {
        var r = Root;
        for (int i = 0; i < pool.Length; i++)
            if (pool[i] == null || pool[i].Lost) { pool[i] = new CoverBoulder(); pool[i].Build(r, "Boulder" + i); }
    }

    // Every boulder alive (the pool / one-at-a-time bookkeeping).
    public static int AliveAny
    {
        get { int n = 0; for (int i = 0; i < pool.Length; i++) if (pool[i] != null && pool[i].Alive) n++; return n; }
    }

    public static CoverBoulder First
    {
        get { for (int i = 0; i < pool.Length; i++) if (pool[i] != null && pool[i].Alive) return pool[i]; return null; }
    }

    // ---- life ----

    // A landform of shape `variant` at the centre of the view, just above it (tests, previews, tools: in play a landform only ever
    // comes at an AUTHORED SITE, SpawnAtSites). Nothing here is random: the same call puts it at the same place.
    public static CoverBoulder Spawn(int world, int variant)
    {
        var art = CoverBoulderArt.For(world);
        if (art == null || art.Length == 0) return null;
        var e = CoverBoulderTable.For(world);
        int vi = Mathf.Clamp(variant, 0, Mathf.Min(art.Length, e.Variants) - 1);
        float y = CameraFit.ViewTop + BoundOf(world, vi) + SpawnMargin;
        var set = GroundSet(e.world);
        var tile = set != null ? GroundTile(set) : null;
        return SpawnAt(world, variant, 0f, y + (tile != null ? tile.travel : 0.0), -1);
    }

    // A landform of shape `variant` standing at ground point (x, gy) of the live backdrop (gy: y + the mid tile's travel; with no
    // backdrop up, y itself). `site`: the authored site it stands on (-1 none).
    public static CoverBoulder SpawnAt(int world, int variant, float x, double gy, int site)
    {
        Prewarm();
        CoverBoulder slot = null;
        for (int i = 0; i < pool.Length; i++) if (!pool[i].Alive) { slot = pool[i]; break; }
        if (slot == null) return null;
        var e = CoverBoulderTable.For(world);
        var art = CoverBoulderArt.For(world);
        if (art == null || art.Length == 0) return null;
        variant = Mathf.Clamp(variant, 0, Mathf.Min(art.Length, e.Variants) - 1);
        var v = art[variant];
        // (a world seen from higher up draws its ground smaller, Spec.groundZoom: a landform on it too)
        float width = WidthOf(world, variant);
        var set = GroundSet(e.world);
        var tile = set != null ? GroundTile(set) : null;
        float y = (float)(gy - (tile != null ? tile.travel : 0.0));
        // anchored: the backdrop's ground carries it (CoverBoulder: parented to the set's ground space), it has no motion of its own
        slot.Spawn(world, variant, v, width, new Vector2(x, y), SiteRng(world, site, variant), e.TintFor(CoverBoulderDirector.BackdropVariant(world)), site);
        Spawned++;
        return slot;
    }

    // The drawn width (u) of shape `variant` of `world`'s landform, and the radius round its centre that holds the whole drawing.
    public static float WidthOf(int world, int variant)
    {
        var e = CoverBoulderTable.For(world);
        variant = Mathf.Clamp(variant, 0, e.Variants - 1);
        return Mathf.Min(e.widths[variant] * DecorScale * GroundZoom(e.world), Edge * 2f * DecorMaxShare);
    }

    public static float BoundOf(int world, int variant)
    {
        var art = CoverBoulderArt.For(world);
        if (art == null || art.Length == 0) return 0f;
        var e = CoverBoulderTable.For(world);
        variant = Mathf.Clamp(variant, 0, Mathf.Min(art.Length, e.Variants) - 1);
        var v = art[variant];
        float boundPx = 0f;
        for (int i = 0; i < v.circles.Length && i < CoverBoulder.MaxCircles; i++)
            boundPx = Mathf.Max(boundPx, new Vector2(v.circles[i].x, v.circles[i].y).magnitude + v.circles[i].r);
        return boundPx * WidthOf(world, variant) / v.artWidth;
    }

    // the storm effects' phase: a hash of the site, never a die (the same site looks the same on every pass)
    static float SiteRng(int world, int site, int variant)
    {
        uint h = (uint)((site + 3) * 73856093) ^ (uint)((world + 11) * 19349663) ^ (uint)((variant + 5) * 83492791);
        h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
        return (h & 0xffff) / 65536f;
    }

    // ---- authored sites ----

    // Each landform of the live backdrop's site list (LandformSites) whose copy is coming into view (above the view top, within
    // SiteBand) is put up there, unless one is up already (MaxAlive) or that copy was put up / passed over before: a site is
    // shown at most once per pass of the loop, always at its own spot of the ground. Returns how many were put up.
    public const float SiteBand = 2.5f;           // ground (u) above the view top a site's copy is put up in
    static BackdropSet sitesFor;
    static LandformSites sites;
    static double[] siteShown = new double[0];

    public static LandformSites SitesOf(BackdropSet set)
    {
        if (set == null) return null;
        if (sitesFor != set)
        {
            sitesFor = set;
            sites = LandformSites.Load(set);
            int n = sites != null ? sites.Count : 0;
            siteShown = new double[n];
            for (int i = 0; i < n; i++) siteShown[i] = double.NaN;
        }
        return sites;
    }

    public static int SpawnAtSites(int world)
    {
        var e = CoverBoulderTable.For(world);
        var set = GroundSet(e.world);
        var tile = set != null ? GroundTile(set) : null;
        var list = SitesOf(set);
        if (tile == null || list == null || list.Count == 0 || tile.TileHeight <= 0f) return 0;
        int made = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            float bound = BoundOf(world, s.shape);
            double lo = tile.travel + set.HalfHeight + bound + SpawnMargin, hi = lo + SiteBand;
            float x; double gy;
            list.Ground(set, tile, i, lo, out x, out gy);
            if (gy < lo || gy > hi) continue;
            if (!double.IsNaN(siteShown[i]) && System.Math.Abs(siteShown[i] - gy) < 1.0) continue;   // this pass's copy: up or passed
            siteShown[i] = gy;
            if (AliveAny >= MaxAlive) continue;
            if (SpawnAt(world, s.shape, x, gy, i) != null) made++;
        }
        return made;
    }

    // The live backdrop set of `world` (null when that world's backdrop is not up).
    public static BackdropSet GroundSet(string world)
    {
        var wb = WorldBackdrop.Instance;
        var set = wb != null ? wb.Current : null;
        return set != null && set.Spec.world == world && set.Root != null ? set : null;
    }

    public static BackdropTile GroundTile(BackdropSet set)
    {
        if (set == null) return null;
        foreach (var t in set.Tiles) if (t.layer.name == "mid") return t;
        return null;
    }

    // The ground tile (the backdrop's "mid" layer) a landform of `world` is pinned to, or null when that world's backdrop is not up.
    public static BackdropTile GroundTile(string world) { return GroundTile(GroundSet(world)); }

    // How much smaller the world's ground is drawn (BackdropCatalog.Spec.groundZoom: Frost is seen from higher up), 1 = as painted.
    public static float GroundZoom(string world)
    {
        var spec = BackdropCatalog.For(world);
        return spec != null && spec.PieceZoom > 0f ? Mathf.Min(spec.PieceZoom, 1f) : 1f;   // (the pieces' altitude: Storm's tiles are drawn at .82, its ground reads at .41)
    }

    // How fast the world's ground scrolls (u/s) -- the pace of a landform with no backdrop to be pinned to.
    public static float GroundRate(string world)
    {
        return BackdropCatalog.For(world).Rate("mid") * WorldBackdrop.ScrollVelocity(moveBackGround.speed) * WorldBackdrop.ScrollBoost;
    }

    // (Retired: a landform is parented to its backdrop's ground space now, which follows the camera and every shake of it. Kept for
    // the tests that reset it; nothing reads it.)
    public static Vector2 AnchorOrigin;

    // WorldBackdrop.Step, after the tiles have moved: every landform is drawn on its ground tile's current travel.
    public static void AnchorToBackdrop()
    {
        for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].Anchor();
    }

    // A backdrop set is going: every landform standing on its ground goes with it (the pooled objects are kept).
    public static void Detach(BackdropSet set)
    {
        for (int i = 0; i < pool.Length; i++) if (pool[i] != null && pool[i].Ground == set) pool[i].Release();
        if (sitesFor == set) { sitesFor = null; sites = null; }
    }

    public static void Clear()
    {
        for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].Release();
    }

    // Everything gone and the objects with it (scene change, tests).
    public static void Dispose()
    {
        sitesFor = null; sites = null;
        for (int i = 0; i < pool.Length; i++) pool[i] = null;
        if (root != null) BossUtil.Kill(root);
        root = null;
        CoverBoulderArt.Forget();
    }

    // The quiet exit of every boulder (a world change, a death, a transition, a boss arriving).
    public static void DismissAll()
    {
        for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].Dismiss();
    }

    // One running frame of world time.
    public static void Step(float dt)
    {
        if (dt <= 0f) return;
        ctx.viewBottom = CameraFit.ViewBottom;
        for (int i = 0; i < pool.Length; i++) if (pool[i] != null && pool[i].Alive) pool[i].Step(dt, ctx);
    }

    // The rails' drawn inner face: a landform is kept within it.
    public static float Edge => BossRails.DrawnInnerEdge;
}
