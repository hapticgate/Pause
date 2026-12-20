using UnityEngine;

// OBSIDIAN SHARD: the Ember rock "ember_rock_obsidian" (a slim violet-black glass blade). Two rules, both data here:
//
//   COLOUR. Five glass colours: the original violet-blue (variant 0, the roster strip) and four re-hued copies
//   (Resources/Enemies/Variants/ember_rock_obsidian_<name>.png + Variants/Death/..., built by
//   Art/Enemies/src~/obsidian_variants.py). Lava veins and crack glow stay Ember orange; no variant is pink. Each
//   shard gets ONE variant when built, from a hash of its spawn position and size (Pick): stable for its whole life,
//   the same on a replay of the same seed, and it never touches UnityEngine.Random or HazardSize's size stream.
//
//   MIN SIZE. A shard is never drawn shorter than MinLongEdge world units along its blade, whatever size HazardSize
//   draws (EnemyBehaviour.MinLongEdge becomes a scale floor: HazardSize.FloorFor). It is a hair above the shared
//   rock floor (HazardSize.MinDrawnWidth) because a blade is slim, so its length is what the eye reads. The
//   collider follows the scale as for every rock; the blade's trigger is already a 0.57 u square around a 0.19 u
//   wide blade, so a bigger shard is exactly as fair.
public static class ObsidianShards
{
    public const string Key = "ember_rock_obsidian";

    // Variant 0 is the roster strip; the rest are the Variants/ files.
    public static readonly string[] Names = { "violet", "teal", "jade", "acid", "vermilion" };
    public static int Count => Names.Length;

    // Shortest drawn length of the blade (world units) at any size.
    public const float MinLongEdge = .60f;
    // The blade's silhouette: 164 of the 192 px cell tall (pinned by ObsidianShardTest against the strip).
    public const float SilhouetteLong = 164f / 192f;

    public static bool Applies(EnemyDef def) { return def != null && def.key == Key; }

    static readonly string[] stripPaths = BuildPaths("Enemies/Variants/ember_rock_obsidian_");
    static readonly string[] deathPaths = BuildPaths("Enemies/Variants/Death/ember_rock_obsidian_");

    static string[] BuildPaths(string prefix)
    {
        var paths = new string[Names.Length];
        for (int i = 1; i < paths.Length; i++) paths[i] = prefix + Names[i];
        return paths;
    }

    // The Resources path of a variant's seven-frame strip / three-frame death strip (null for variant 0: the roster's own).
    public static string StripPath(int variant) { return variant > 0 && variant < stripPaths.Length ? stripPaths[variant] : null; }
    public static string DeathPath(int variant) { return variant > 0 && variant < deathPaths.Length ? deathPaths[variant] : null; }

    // The shard's variant for a seed: uniform over 0..Count-1, deterministic.
    public static int Pick(uint seed)
    {
        uint h = seed * 2654435761u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
        return (int)(h % (uint)Count);
    }

    // The seed of a shard built at `position` with size `size`.
    public static uint SeedFor(Vector3 position, float size)
    {
        uint h = 2166136261u;
        h = (h ^ (uint)Mathf.RoundToInt(position.x * 1000f)) * 16777619u;
        h = (h ^ (uint)Mathf.RoundToInt(position.y * 1000f)) * 16777619u;
        h = (h ^ (uint)Mathf.RoundToInt(size * 100000f)) * 16777619u;
        return h;
    }

    // ---- the blinking glint (ObsidianGlint) ----
    // A tiny pale specular sparkle on the upper-left facet: a child sprite of the shard, so it spins and scales with it.
    public const float GlintSize = .10f;                       // world units across at shard scale 1 (the arms' tip to tip)
    public static readonly Vector2 GlintOffset = new Vector2(-.02f, .10f);   // on the blade, local units at scale 1
    public const float GlintPeriodMin = .9f, GlintPeriodMax = 1.6f;           // seconds between blinks, per shard
    public const float GlintOnSeconds = .15f;                  // the whole blink: fade in, peak, fade out
    public const float GlintFadeSeconds = 1f / 24f;            // each fade edge: one 24 fps tick at half strength (in, peak ~.07 s, out)
    public const float GlintAlpha = .9f;                       // peak opacity (subtle: it is a glint, not a pickup)
    // Pale white tinted a touch toward each colour (no pink).
    public static readonly Color[] GlintTints =
    {
        new Color(.88f, .92f, 1f), new Color(.82f, 1f, 1f), new Color(.86f, 1f, .90f), new Color(.95f, 1f, .80f), new Color(1f, .90f, .82f),
    };

    static uint Mix(uint h)
    {
        h ^= h >> 16; h *= 2146121005u; h ^= h >> 15; h *= 2221713035u; h ^= h >> 16;
        return h;
    }
    // 0..1, from the shard's seed only (never UnityEngine.Random / the size stream).
    public static float Unit(uint seed, uint salt) { return (Mix(seed ^ (salt * 2654435761u)) & 0xFFFFFF) / 16777216f; }
    public static float GlintPeriod(uint seed) { return Mathf.Lerp(GlintPeriodMin, GlintPeriodMax, Unit(seed, 11u)); }
    public static float GlintPhase(uint seed) { return Unit(seed, 23u) * GlintPeriod(seed); }
    // 0 (off), 1 (fade edge), 2 (peak) for a time t seconds into the shard's life. Pure.
    public static int GlintLevel(uint seed, float t)
    {
        float period = GlintPeriod(seed);
        float p = Mathf.Repeat(t + GlintPhase(seed), period);
        if (p >= GlintOnSeconds) return 0;
        return p < GlintFadeSeconds || p >= GlintOnSeconds - GlintFadeSeconds ? 1 : 2;
    }

    // The scale at which the blade is exactly MinLongEdge long.
    public static float MinScale()
    {
        return MinLongEdge / (SilhouetteLong * EnemyRoster.FrameWorldSize(EnemyRole.Rock));
    }
}
