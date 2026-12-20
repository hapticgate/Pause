using System.Collections.Generic;
using UnityEngine;

// SPACE'S TEASERS: the planets drifting through Space are the REAL planets of the worlds ahead (Frost, Verdant, Ember,
// Tide, Storm, Desert and, once it is live, Spire), each turning on its own rotation flipbook (PlanetFlipbooks, PlanetSpin),
// a hint of what is to come. The old generic giants stay only as the fallback when a world's art is missing.
//
// Rules (SpaceDirector.Enter applies them; this class is the pure part, so tests can pin it):
//  - Only REACHABLE worlds appear: 1..WorldManager.LastLiveWorld with a planet sheet (Spire is not live until SpireEnabled).
//  - The NEXT world's planet (Frost: Space's boss leads to it) is the near, bigger one: every hero planet (tier NearTier, the
//    biggest and brightest, about half the view wide) is the next world's, drawn from its hi-res sheet.
//  - The rest (the deep, far and mid tiers) are the other reachable worlds in a shuffled bag (each once per round, never
//    the same twice in a row), smaller and drifting slowly, drawn from the 256 px far sheets, a little dimmer the further
//    along the chain the world is (Dim).
//  - The bag has its own seeded stream: the director's stream (the seeded sky) is untouched.
//  - Only in a RUN (SpaceDirector.RunOn): the menu's and the Space Dock's Space sky keep the usual giants, so they never hold a
//    planet sheet the dock's warp needs (PlanetFlipbooks.MaxLoaded).
public static class SpaceTeasers
{
    // The hero tier (Tiers[3], a planet ~half the view wide) is the only one that needs the hi-res sheet; the far sheet's 256 px
    // frames are drawn at most ~1.2x on the mid tier.
    public const int NearTier = 3;
    // The world after Space on the chain: Frost.
    public const int FirstWorld = 1;
    // Per step along the chain beyond the next world, the planet is this much dimmer (down to MinDim).
    public const float DimPerStep = 0.05f, MinDim = 0.72f;
    // A far-world teaser every FarEveryMin..Max seconds of sky (the first after FirstFarAt), however busy the sky is: the next ordinary
    // planet is lifted to the far tier for it.
    public const float FarEveryMin = 40f, FarEveryMax = 60f, FirstFarAt = 20f;
    // Teasers stay inside |x| <= LaneHalf (the rails' inner edge is ~2.8, the HUD sits over them): a planet's disc never reaches past it.
    public const float LaneHalf = 2.6f;
    // Off: the sky keeps its generic giants (tests of the old behaviour).
    public static bool Enabled = true;

    // Reachable planets, in chain order. (Allocates: not for per-frame use; the director asks once per spawn.)
    public static List<int> Roster()
    {
        var list = new List<int>();
        for (int w = FirstWorld; w <= WorldManager.LastLiveWorld; w++)
            if (PlanetFlipbooks.PathOf(w) != null) list.Add(w);
        return list;
    }

    public static bool IsReachable(int world)
    {
        return world >= FirstWorld && world <= WorldManager.LastLiveWorld && PlanetFlipbooks.PathOf(world) != null;
    }

    // The next world's planet: the open gateway's world when the way on is open, else the first world.
    public static int Next()
    {
        int g = WorldManager.OpenGatewayWorld;
        return IsReachable(g) ? g : FirstWorld;
    }

    public static bool UsesNearSheet(int tier) { return tier >= NearTier; }

    // Brightness factor of `world` seen from the sky when `next` is the next world: 1 for the next world, less further on.
    public static float Dim(int world, int next)
    {
        int steps = Mathf.Max(0, world - next);
        return Mathf.Max(MinDim, 1f - DimPerStep * steps);
    }

    // The far-field worlds in a shuffled bag. Take(next) returns a reachable world other than `next` (-1 when none), never the
    // one it returned last unless it is the only one. Peek/Commit let a spawn that ends up elsewhere (an outpost) leave it.
    public sealed class Bag
    {
        readonly System.Random rng;
        readonly List<int> queue = new List<int>();
        int last = -1, peeked = -1;
        int forNext = int.MinValue;

        public Bag(int seed) { rng = new System.Random(seed); }

        public int Peek(int next)
        {
            if (peeked >= 0 && forNext == next && IsReachable(peeked) && peeked != next) return peeked;
            peeked = -1;
            if (forNext != next) { queue.Clear(); forNext = next; }
            for (int i = queue.Count - 1; i >= 0; i--) if (!IsReachable(queue[i]) || queue[i] == next) queue.RemoveAt(i);
            if (queue.Count == 0) Refill(next);
            if (queue.Count == 0) return -1;
            peeked = queue[0];
            return peeked;
        }

        public void Commit()
        {
            if (peeked < 0) return;
            queue.Remove(peeked);
            last = peeked;
            peeked = -1;
        }

        public int Take(int next)
        {
            int w = Peek(next);
            Commit();
            return w;
        }

        void Refill(int next)
        {
            for (int w = FirstWorld; w <= WorldManager.LastLiveWorld; w++)
                if (w != next && IsReachable(w)) queue.Add(w);
            for (int i = queue.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int t = queue[i]; queue[i] = queue[j]; queue[j] = t;
            }
            if (queue.Count > 1 && queue[0] == last) { int t = queue[0]; queue[0] = queue[1]; queue[1] = t; }
        }
    }
}
