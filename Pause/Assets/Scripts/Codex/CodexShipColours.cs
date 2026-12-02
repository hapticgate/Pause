using System.Collections.Generic;
using UnityEngine;

// The colours a ship shows off in the codex detail view (its colour "tell"):
// each skin's six idle drawings, cut from the codex's own small strip
// textures (ShipHullArt.DecodeIdleStrip), never from ShipHullArt's shared
// skin sheets -- so the dock, a scene load or the home-screen traffic freeing
// those can't take the codex's frames away, and the codex freeing its own
// can't take theirs.
//
// Decoding a skin is a PNG decode plus a GPU compress, far too much for the
// frame that taps the ship, so nothing decodes up front: the ship shows its
// stock idle at once (that sheet is already loaded for the card), and the
// detail view's animator calls Warm a few times a second, each call decoding
// at most ONE skin. The colours are all in well before the first colour
// round is due (CodexAnimations.ShipColourGap).
//
// Memory stays bounded: the strips of the last MaxShips ships viewed are kept
// (going back and tapping the same ship again decodes nothing), older ones
// are freed as a new ship warms, and everything is freed when the codex
// closes (CodexPanel -> ReleaseAll).
public static class CodexShipColours
{
    public const int MaxShips = 3;

    sealed class Set
    {
        public int id;
        public readonly Texture2D[] strips = new Texture2D[ShipSkins.PerShip];
        public readonly Sprite[][] drawings = new Sprite[ShipSkins.PerShip][];
        public readonly bool[] missing = new bool[ShipSkins.PerShip];   // no sheet to decode: never retried
    }

    // Most recently warmed last.
    static readonly List<Set> sets = new List<Set>();

    // Skin strips decoded since the editor / app started (tests count them).
    public static int Decodes { get; private set; }

    // Strips held right now.
    public static int LoadedStrips
    {
        get
        {
            int n = 0;
            foreach (var s in sets)
                for (int k = 0; k < s.strips.Length; k++) if (s.strips[k] != null) n++;
            return n;
        }
    }

    public static int LoadedShips { get { return sets.Count; } }

    static Set Find(int id)
    {
        for (int i = 0; i < sets.Count; i++) if (sets[i].id == id) return sets[i];
        return null;
    }

    static bool Done(Set s, int skin)
    {
        if (s.missing[skin]) return true;
        if (s.strips[skin] == null || s.drawings[skin] == null) return false;
        foreach (var d in s.drawings[skin]) if (d == null) return false;
        return true;
    }

    // Every colour of ship `id` is cut (no decoding, no allocation).
    public static bool Ready(int id)
    {
        var s = Find(id);
        if (s == null) return ShipSkins.CountFor(id) <= 1;
        for (int skin = 1; skin < ShipSkins.CountFor(id); skin++) if (!Done(s, skin)) return false;
        return true;
    }

    // One step towards Ready(id): decodes at most one skin. True when every
    // colour is in. Marks the ship most recently used, freeing the oldest
    // beyond MaxShips.
    public static bool Warm(int id)
    {
        int count = ShipSkins.CountFor(id);
        if (count <= 1 || !ShipHullArt.Has(id)) return true;
        var s = Find(id);
        if (s == null)
        {
            s = new Set { id = id };
            sets.Add(s);
        }
        else if (sets[sets.Count - 1] != s)
        {
            sets.Remove(s);
            sets.Add(s);
        }
        while (sets.Count > MaxShips) { Free(sets[0]); sets.RemoveAt(0); }

        for (int skin = 1; skin < count; skin++)
        {
            if (Done(s, skin)) continue;
            FreeSkin(s, skin);   // a half-cut leftover (its strip destroyed by an editor scene swap)
            var strip = ShipHullArt.DecodeIdleStrip(id, skin);
            Decodes++;
            if (strip == null) { s.missing[skin] = true; return Ready(id); }
            var cut = new Sprite[ShipHullArt.IdleDrawings];
            for (int d = 0; d < cut.Length; d++) cut[d] = ShipHullArt.CutIdleStrip(strip, id, d);
            s.strips[skin] = strip;
            s.drawings[skin] = cut;
            return Ready(id);
        }
        return true;
    }

    // Idle drawing `drawing` of ship `id` in colour `skin`; null until warmed.
    public static Sprite Drawing(int id, int skin, int drawing)
    {
        var s = Find(id);
        if (s == null || skin <= 0 || skin >= ShipSkins.PerShip || s.drawings[skin] == null) return null;
        if (drawing < 0 || drawing >= s.drawings[skin].Length) return null;
        var d = s.drawings[skin][drawing];
        return d != null ? d : null;
    }

    // Frees every strip and its sprites (the codex closing).
    public static void ReleaseAll()
    {
        foreach (var s in sets) Free(s);
        sets.Clear();
    }

    static void Free(Set s)
    {
        for (int skin = 0; skin < s.strips.Length; skin++) FreeSkin(s, skin);
    }

    static void FreeSkin(Set s, int skin)
    {
        if (s.drawings[skin] != null)
            foreach (var d in s.drawings[skin]) if (d != null) Destroy(d);
        if (s.strips[skin] != null) Destroy(s.strips[skin]);
        s.drawings[skin] = null;
        s.strips[skin] = null;
    }

    static void Destroy(Object o)
    {
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
