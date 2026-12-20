using UnityEngine;

// The director's side of SpaceTeasers: which world's planet a spawned Space planet is, and the sheets it holds for it.
// Far field (tiers below SpaceTeasers.NearTier): the 256 px far sheet of a bag-picked reachable world, held until the sky
// goes (a ~0.6 MB sheet per world, shared with LegPlanet's far end). Near field (the hero tier only): the NEXT world's hi-res
// sheet, the one planetfall will land on, requested like the after-boss planet (shared, refcounted, one of the two
// PlanetFlipbooks.MaxLoaded). Only in a RUN (SpaceDirector.RunOn): the menu's and the Space Dock's Space sky never hold a hi-res
// sheet (the dock's warp needs both slots) and show the usual giants.
public partial class SpaceDirector
{
    readonly SpaceTeasers.Bag teaserBag = new SpaceTeasers.Bag(7719);
    readonly Sprite[][] teaserFar = new Sprite[PlanetFlipbooks.PlanetWorldCount][];   // far frames held, by world
    int teaserNearWorld = -1;
    bool teaserNearRequested;
    int teaserNearTries;
    const int TeaserNearTries = 40;   // retries (each 0.5 s) before a hero planet gives up waiting for the sheet
    Sprite[] teaserNearFrames;
    // The world and kind of the last teaser spawned (tests, previews).
    public int LastTeaserWorld { get; private set; } = -1;
    // How many teasers of each world the sky has spawned (tests, previews).
    public readonly int[] TeaserSpawned = new int[PlanetFlipbooks.PlanetWorldCount];

    // ---- the far-world clock: one far teaser every FarEveryMin..FarEveryMax seconds of sky ----
    readonly System.Random teaserClockRng = new System.Random(4417);
    float teaserFarClock, teaserFarEvery = SpaceTeasers.FirstFarAt, teaserTime;
    // Sky seconds and the sky time of the last far teaser (tests, previews).
    public float TeaserTime { get { return teaserTime; } }
    public int FarTeaserCount { get; private set; }
    public float LastFarTeaserTime { get; private set; } = -1f;

    void TickTeasers(float dt)
    {
        teaserTime += dt;
        // (the clock runs only in a run's pre-boss sky: never saturated by a menu, a dock or a boss phase)
        if (SpaceTeasers.Enabled && RunOn && NextWorldPlanet < 1) teaserFarClock += dt;
    }
    void TeaserFarBackoff() { teaserFarClock = 0f; teaserFarEvery = SpaceTeasers.FarEveryMin; }
    bool TeaserFarDue() { return SpaceTeasers.Enabled && RunOn && NextWorldPlanet < 1 && teaserFarClock >= teaserFarEvery; }
    void TeaserFarSpawned()
    {
        teaserFarClock = 0f;
        teaserFarEvery = SpaceTeasers.FarEveryMin + (float)teaserClockRng.NextDouble() * (SpaceTeasers.FarEveryMax - SpaceTeasers.FarEveryMin);
        FarTeaserCount++;
        LastFarTeaserTime = teaserTime;
    }

    // Decides the teaser for a planet planned at `tier`. False: wait (the next world's sheet is still arriving).
    // `frames` null: no teaser (the generic giant), `world` the teaser's world otherwise.
    bool PlanTeaser(int tier, bool opening, out int world, out Sprite[] frames)
    {
        world = -1;
        frames = null;
        // after a boss every planet is the forced next world's already; disabled: the old giants
        if (!SpaceTeasers.Enabled || !RunOn || NextWorldPlanet >= 1) return true;
        int next = SpaceTeasers.Next();
        if (SpaceTeasers.UsesNearSheet(tier))
        {
            frames = TeaserNear(next, opening);
            if (frames != null) { world = next; teaserNearTries = 0; return true; }
            // still arriving: wait a while (the opening sky takes a giant instead), then give up on it for a giant
            return opening || PlanetFlipbooks.Missing(next) || ++teaserNearTries > TeaserNearTries;
        }
        int w = teaserBag.Peek(next);
        if (w < 1) return true;
        TrimFar(w);
        if (teaserFar[w] == null) teaserFar[w] = PlanetFlipbooks.AcquireFar(w);
        frames = teaserFar[w];
        if (frames != null) world = w;
        else teaserBag.Commit();   // no art for it: the bag moves on
        return true;
    }

    Sprite[] TeaserNear(int next, bool opening)
    {
        if (next != teaserNearWorld) ReleaseTeaserNear();
        teaserNearWorld = next;
        if (teaserNearFrames != null) return teaserNearFrames;
        if (PlanetFlipbooks.Missing(next)) return null;
        if (!teaserNearRequested)
        {
            // the opening sky is built while the run loads: it takes the sheet now (a held preload is free)
            if (opening) { teaserNearFrames = PlanetFlipbooks.Acquire(next); teaserNearRequested = teaserNearFrames != null; return teaserNearFrames; }
            teaserNearRequested = PlanetFlipbooks.Request(next);
        }
        if (teaserNearRequested) teaserNearFrames = PlanetFlipbooks.Frames(next);
        return teaserNearFrames;
    }

    void ReleaseTeaserNear()
    {
        if (teaserNearRequested && teaserNearWorld >= 1) PlanetFlipbooks.Release(teaserNearWorld);
        teaserNearRequested = false;
        teaserNearFrames = null;
        teaserNearWorld = -1;
    }

    // Far sheets are held only while a planet in the sky shows them (plus the one about to spawn): at most the planet pool's size
    // (3) resident, never all of the worlds'.
    void TrimFar(int keep)
    {
        for (int w = 0; w < teaserFar.Length; w++)
        {
            var f = teaserFar[w];
            if (f == null || w == keep) continue;
            bool shown = false;
            foreach (var p in planets.items)
                if (p.active && p.worldSpin && p.sr.sprite != null && System.Array.IndexOf(f, p.sr.sprite) >= 0) { shown = true; break; }
            if (shown) continue;
            PlanetFlipbooks.ReleaseFar(w);
            teaserFar[w] = null;
        }
    }

    // Leaving Space: every sheet the teasers hold goes back.
    void ReleaseTeasers()
    {
        ReleaseTeaserNear();
        for (int w = 0; w < teaserFar.Length; w++)
        {
            if (teaserFar[w] == null) continue;
            PlanetFlipbooks.ReleaseFar(w);
            teaserFar[w] = null;
        }
    }

    // The sky's tint of a far world's planet: dimmer the further along the chain it is.
    static Color TeaserDim(Color c, int world)
    {
        float d = SpaceTeasers.Dim(world, SpaceTeasers.Next());
        return new Color(c.r * d, c.g * d, c.b * d, c.a);
    }
}
