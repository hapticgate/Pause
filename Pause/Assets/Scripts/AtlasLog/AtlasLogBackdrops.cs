using System.Collections.Generic;
using UnityEngine;

// One backdrop the atlas log BACKDROPS tab can list and open in the viewer: a
// world's ground / sky variant (Frost's frozen ocean, Storm's thunderhead field of the
// storm, Space's nebula skies ...).
public sealed class AtlasLogBackdrop
{
    public readonly string id;          // "bd_frost_2"
    public readonly string world;       // WorldManager display name ("Frost")
    public readonly int worldIndex;     // index in WorldManager.Worlds
    public readonly int variant;        // 1..N (the BackdropCatalog variant set / Space sky); 0 = the world has none
    public readonly string title;       // shown once seen ("Coast and Harbour")

    public AtlasLogBackdrop(string id, string world, int worldIndex, int variant, string title)
    {
        this.id = id; this.world = world; this.worldIndex = worldIndex; this.variant = variant; this.title = title;
    }

    // Where on the tall tile the card's square is cut: a fraction of the tile height from its TOP (.5 = the middle). Most tiles read
    // best in the middle; a variant whose middle is empty names a better window (AtlasLogBackdrops.ThumbCentreOf).
    public float ThumbCentre { get { return AtlasLogBackdrops.ThumbCentreOf(world, variant); } }

    // The tile layer the cards and the locked/unlocked art show: the ground, or Space's sky.
    public string ThumbResource
    {
        get
        {
            string folder = BackdropCatalog.TileFolder(world, variant);
            if (world == "Space") return BackdropCatalog.Folder("Space") + SpaceSkySelection.TextureFor(variant);
            return folder + BackdropCatalog.For(world).Find("mid").texture;
        }
    }
}

// The atlas log's backdrop list and its unlock rule.
//
// A backdrop unlocks the first time it is SHOWN IN PLAY: WorldBackdrop.Show builds a world's set (a run starting there, a
// planetfall, a portal) and the variant it picked (Space: the run's sky) is marked seen. It is stored as one more id
// ("bd_frost_2") in the atlas log's PrefsKey set, like the MUSIC tracks, and is NOT a AtlasLogEntry (never touches Total,
// DiscoveredCount, NEW dots or Completionist). The menus' backdrop and the tutorial unlock nothing; developer mode shows every
// backdrop without writing. A world the loop cannot reach yet (WorldManager.LiveWorldCount) is not listed (developer mode lists it).
public static class AtlasLogBackdrops
{
    public const string Prefix = "bd_";
    public const string LockedTitle = "???";

    // Names of each world's variants, index-aligned with WorldManager.Worlds and then variant 1..4
    // (from the art: BackdropCatalog / each world's director docs).
    static readonly string[][] Titles =
    {
        new[] { "Violet Drift", "Magenta Veil", "Blue Reach", "Nebula Eye" },                       // Space (sky_01..04)
        new[] { "Frozen Ocean", "Coast and Harbour", "Tundra Industry", "Glacier Night" },          // Frost
        new[] { "Autumn Canopy", "Swamp Delta", "Ruined City", "Sinkhole Forest" },                    // Verdant
        new[] { "Caldera Fields", "Forge City", "Ash Ridges", "Cracked Crust" },                    // Ember
        new[] { "Open Sea", "Rig Field", "Drowned City", "Night Currents" },                        // Tide
        new[] { "Banded Deck", "Thunderhead Field", "Night Side", "Gust Front" },                         // Storm
        new[] { "Day Dunes", "Canyon and Ruins", "Salt Flat", "Night Dunes" },                      // Desert
        new[] { "Anchor Ward", "Tether Ring", "Listening Deck", "Ballast Basin", "Conductor Gallery" },   // Spire (five ground sets: two grounds, the Tether Ring, two highs; ClimbBands)
    };

    // How many backdrops a world has: its catalog variant sets (Spire 5), Space's skies, else 0 (a single backdrop).
    public static int VariantCount(string world)
    {
        int n = BackdropCatalog.VariantCount(world);
        return n > 0 ? n : world == "Space" ? SpaceSkySelection.VariantCount : 0;
    }

    // The name of a world's variant (index-aligned with WorldManager.Worlds); "<World> <v>" when none is written (a test fails on that).
    public static string TitleOf(int worldIndex, int variant)
    {
        string[] titles = worldIndex >= 0 && worldIndex < Titles.Length ? Titles[worldIndex] : null;
        if (titles != null && variant >= 1 && variant - 1 < titles.Length) return titles[variant - 1];
        return (worldIndex >= 0 && worldIndex < WorldManager.Worlds.Length ? WorldManager.Worlds[worldIndex].displayName : "World " + worldIndex) + " " + variant;
    }

    // Spire's ground sets: the Conductor Gallery's middle is open cloud (the ring that names it stands near the tile's bottom).
    // Fractions of the tile height from the top; every other variant uses the middle.
    static readonly float[] SpireThumbCentres = { .5f, .5f, .5f, .5f, .82f };

    public static float ThumbCentreOf(string world, int variant)
    {
        if (world == "Spire" && variant >= 1 && variant <= SpireThumbCentres.Length) return SpireThumbCentres[variant - 1];
        return .5f;
    }

    // The square window of a tall tile centred at `centre` (a fraction of the height from the top), as a RawImage uvRect
    // (uv y runs from the bottom) kept inside the tile.
    public static Rect ThumbUv(Texture2D tex, float centre)
    {
        float k = tex != null ? Mathf.Min(1f, (float)tex.width / Mathf.Max(1, tex.height)) : .5f;
        float y = Mathf.Clamp(1f - centre - k * .5f, 0f, 1f - k);
        return new Rect(0f, y, 1f, k);
    }

    static List<AtlasLogBackdrop> all;
    static int builtVersion = -1;   // WorldManager.SpireVersion when `all` was built
    static readonly Dictionary<string, bool> installed = new Dictionary<string, bool>();

    public static List<AtlasLogBackdrop> All
    {
        get { if (all == null || builtVersion != WorldManager.SpireVersion) { builtVersion = WorldManager.SpireVersion; all = Build(); } return all; }
    }

    public static string IdFor(string world, int variant)
    {
        return Prefix + world.ToLowerInvariant() + "_" + variant;
    }

    static List<AtlasLogBackdrop> Build()
    {
        var list = new List<AtlasLogBackdrop>();
        var worlds = WorldManager.Worlds;
        for (int i = 0; i < worlds.Length && i < WorldManager.LiveWorldCount; i++)   // (a world the loop cannot reach is not listed)
        {
            string name = worlds[i].displayName;
            BackdropCatalog.Spec spec = null;
            foreach (var s in BackdropCatalog.All) if (s.world == name) spec = s;
            if (spec == null) continue;
            int n = VariantCount(name);
            if (n == 0)
            {
                list.Add(new AtlasLogBackdrop(IdFor(name, 0), name, i, 0, name));
                continue;
            }
            for (int v = 1; v <= n; v++)
            {
                list.Add(new AtlasLogBackdrop(IdFor(name, v), name, i, v, TitleOf(i, v)));
            }
        }
        return list;
    }

    public static AtlasLogBackdrop Find(string id)
    {
        foreach (var b in All) if (b.id == id) return b;
        return null;
    }

    public static AtlasLogBackdrop Find(string world, int variant)
    {
        foreach (var b in All) if (b.world == world && b.variant == variant) return b;
        return null;
    }

    // Is the backdrop's art on disk (a variant folder dropped in later is picked up the same way the
    // game does: its sky resolves)?
    public static bool ArtInstalled(AtlasLogBackdrop b)
    {
        bool ok;
        if (installed.TryGetValue(b.id, out ok)) return ok;
        string sky = b.world == "Space"
            ? BackdropCatalog.Folder("Space") + SpaceSkySelection.TextureFor(b.variant)
            : BackdropCatalog.TileFolder(b.world, b.variant) + "sky";
        ok = Resources.Load<Sprite>(sky) != null;
        installed[b.id] = ok;
        return ok;
    }

    // Every backdrop whose art is installed is listed (every world is live).
    public static bool IsListed(AtlasLogBackdrop b)
    {
        if (b == null) return false;
        return ArtInstalled(b);
    }

    public static bool IsUnlocked(AtlasLogBackdrop b)
    {
        return b != null && AtlasLog.IsBackdropSeen(b.id);
    }

    public static string DisplayTitle(AtlasLogBackdrop b) { return IsUnlocked(b) ? b.title : LockedTitle; }

    public static int ListedCount
    {
        get { int n = 0; foreach (var b in All) if (IsListed(b)) n++; return n; }
    }

    public static int UnlockedCount
    {
        get { int n = 0; foreach (var b in All) if (IsListed(b) && IsUnlocked(b)) n++; return n; }
    }

    // The listed AND unlocked backdrops in world order: what the viewer steps through.
    public static List<AtlasLogBackdrop> UnlockedList()
    {
        var list = new List<AtlasLogBackdrop>();
        foreach (var b in All) if (IsListed(b) && IsUnlocked(b)) list.Add(b);
        return list;
    }

    // ---- gameplay hook (WorldBackdrop.Show) ----

    // A world's set was just built for play with this variant (Space: its sky variant 1..4).
    // Returns true only the first time.
    public static bool SeenInPlay(string world, int variant)
    {
        var b = Find(world, variant);
        return b != null && AtlasLog.SeeBackdrop(b.id);
    }
}
