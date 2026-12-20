using UnityEngine;

// The director's side of SpaceTeasers: which world's planet a spawned Space planet is, and the sheets it holds for it.
// Far field (tiers below SpaceTeasers.NearTier): the 256 px far sheet of a bag-picked reachable world, held until the sky
// goes (a ~0.6 MB sheet per world). Near field (the mid and the hero): the NEXT world's hi-res sheet, the one planetfall
// will land on, requested like the after-boss planet (shared, refcounted: at most the two PlanetFlipbooks.MaxLoaded).
public partial class SpaceDirector
{
    readonly SpaceTeasers.Bag teaserBag = new SpaceTeasers.Bag(7719);
    readonly Sprite[][] teaserFar = new Sprite[PlanetFlipbooks.PlanetWorldCount][];   // far frames held, by world
    int teaserNearWorld = -1;
    bool teaserNearRequested;
    Sprite[] teaserNearFrames;
    // The world and kind of the last teaser spawned (tests, previews).
    public int LastTeaserWorld { get; private set; } = -1;
    // How many teasers of each world the sky has spawned (tests, previews).
    public readonly int[] TeaserSpawned = new int[PlanetFlipbooks.PlanetWorldCount];

    // Decides the teaser for a planet planned at `tier`. False: wait (the next world's sheet is still arriving).
    // `frames` null: no teaser (the generic giant), `world` the teaser's world otherwise.
    bool PlanTeaser(int tier, bool opening, out int world, out Sprite[] frames)
    {
        world = -1;
        frames = null;
        // after a boss every planet is the forced next world's already; disabled: the old giants
        if (!SpaceTeasers.Enabled || NextWorldPlanet >= 1) return true;
        int next = SpaceTeasers.Next();
        if (SpaceTeasers.UsesNearSheet(tier))
        {
            frames = TeaserNear(next, opening);
            if (frames != null) { world = next; return true; }
            return opening || PlanetFlipbooks.Missing(next);   // still arriving: wait (the opening sky takes a giant instead)
        }
        int w = teaserBag.Peek(next);
        if (w < 1) return true;
        if (teaserFar[w] == null) teaserFar[w] = PlanetFlipbooks.AcquireFar(w);
        frames = teaserFar[w];
        if (frames != null) world = w;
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
