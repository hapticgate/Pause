using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// NO BACKDROP OR WORLD ART IS SILENTLY DOWNSCALED ON A PHONE. The Spire ground tiles shipped with an Android / iPhone
// max texture size of 1024 (the generic backdrop cap) while the sources were 896 x 4096 (mid) and 896 x 1792 (sky): on a
// phone the mid ground was 4x and the sky 2x lower resolution than the art, while the editor (desktop cap 2048) looked fine
// and four seam vets passed. Nothing in the editor shows that clamp, so this suite looks at it directly.
//
//  1. EFFECTIVE SIZE. For every texture under the world-art roots (every world's Backdrop / Backdrop3 tiles, atlases and
//     weather, Planetfall art, the rail and mine atlases, the boss sheets, the Altitude climb art), the effective max texture
//     size on Android and on iPhone (the platform override when it is on, else the default platform's) must be at least the
//     largest side of the source image. A texture may only sit below that if it is on the Capped allow-list below, with a
//     reason AND the exact cap it is allowed to have, so an allow-listed texture that gets smaller still fails, and an entry
//     that no longer clamps anything (or whose file vanished) fails too, so the list cannot rot.
//     The same loop also requires the importer not to resize non-power-of-two sources (NPOT scale None), the other silent resize
//     an import can do.
//  1b. ALL SHIPPED ART. The size rule above also covers every other texture the player build can load: anything under a Resources
//     folder (enemies, elites, attacks, boss shots and impacts, ship art, weapons, pickups, VFX ...) and every texture the enabled
//     build scenes depend on. Art/Enemies/Elite is NOT shipped (Codex's delivery folder: nothing loads or references it, EliteArtSync
//     copies the final strips to Resources/Elites at 4096), so its 2048-capped source strips are deliberately out of scope.
//  2. SAME FAMILY. Every world's ground tiles (Backdrop3/v*/mid, sky, far, flow) use one compression family per platform
//     (ASTC, uncompressed, ...), so no world's ground quietly differs from its peers.
//
// Change an import setting that trips this and the suite goes green again; if the cap is intended, add it to Capped.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod TextureCapGuardTest.Run
public static class TextureCapGuardTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[TEXCAP] PASS  " : "[TEXCAP] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // Space's 4608 x 384 elite strips (4 hulls, 4 lights) stay at the 4096 phone cap: many Android GPUs top out at 4096, so no phone texture may be
    // bigger than that (WideAllowed). MEASURED: in flight a cell is ~236-244 px on a 1080x2520 phone (cellWorldSize 1.62-1.68 u x 145 px/u) against a
    // clamped cell of 341 texels = 1.4 texels per pixel, harmless; only the brief "ToCamera" exit (drawn 3.1x, ~740 px) shows a mild blur (0.46 vs 0.52 texels per pixel).
    static TextureCapGuardTest()
    {
        foreach (string key in new[] { "eventide_bastion", "orbit_reaver", "rift_lancer", "singularity_hauler" })
            foreach (string suffix in new[] { "", "_lights" })
                Capped["Assets/Art/Resources/Elites/Space/space_elite_" + key + suffix + ".png"] =
                    (4096, "4608 px strip at the 4096 GPU-safe cap: in-flight harmless (1.4 texels per px), mild blur only on the 3.1x ToCamera exit");
    }

    // No phone texture may end up wider than 4096 px (many Android GPUs cap there). These shipped Planetfall strips are already wider (5120 / 6144 px,
    // 1024 px tall, ASTC) and predate this rule; they are listed by pattern so that no NEW wide texture slips in.
    static readonly System.Text.RegularExpressions.Regex WideAllowed =
        new System.Text.RegularExpressions.Regex(@"/Planetfall/[a-z]+_(entry_fx|breakthrough)\.png$");
    static bool wideSeen;
    const int MaxPhoneSide = 4096;
    static void CheckWide(string path, int big, int eff, string platform)
    {
        int side = Mathf.Min(big, eff);
        bool allowed = WideAllowed.IsMatch(path);
        if (allowed && side > MaxPhoneSide) wideSeen = true;
        Check(path + " [" + platform + "]: phone texture side " + side + " <= " + MaxPhoneSide + (allowed ? " (or an existing wide Planetfall strip)" : ""), side <= MaxPhoneSide || allowed);
    }

    // Folders whose textures are all audited (every world's backdrop, planetfall and weather art; the per-world rails; boss sheets; the climb).
    static readonly string[] Roots =
    {
        "Assets/Art/Backgrounds",
        "Assets/Art/Resources/Worlds",
        "Assets/Art/Resources/Bosses",
        "Assets/Art/Resources/Altitude",
    };

    // Single files audited as well: the rail mine atlases (RailMineArtTest knows their paths).
    static readonly string[] Files =
    {
        RailMineArtTest.AtlasAsset, RailMineArtTest.TideAtlasAsset, RailMineArtTest.StormAtlasAsset, RailMineArtTest.DesertAtlasAsset,
    };

    static readonly string[] Platforms = { "Android", "iPhone" };

    // Textures that are INTENTIONALLY (or knowingly) below their source size on phones. path -> (largest side the phone may use, why).
    // Add nothing here to hide a mistake: fix the importer (WorldBackdropImport) instead.
    static readonly Dictionary<string, (int cap, string why)> Capped = new Dictionary<string, (int, string)>
    {
        // The retired Space planet reference (WorldBackdropImport imports it at 1024 on purpose; BackdropDirectors keeps it out of the sky).
        { "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/reference_planet.png",
          (1024, "retired Space planet reference, never drawn; deliberately imported at 1024 (WorldBackdropImport)") },
        // The legacy scrolling starfield (gameS1 scene + shop / credits / start-menu / pause materials): soft dots, 1280 x 5500 capped to 2048 on every
        // platform since before the backdrop pass. Reported to the owner as a known downscale (vertical only, ~2.7x): not a regression, left as is.
        { "Assets/Art/Backgrounds/starFieldMainGame.png",
          (2048, "legacy starfield (soft dots) under the scene and menu materials; long-standing 2048 cap, vertical 2.7x; reported, not changed") },
        // The Desert rail-mine beam atlas (1254 x 1254, six 209 px cells) is imported at 1024 on every platform (RuntimeAtlasImporter). MEASURED on a
        // 1080 x 2520 phone (7.44 u across, 145 px per unit): at 1024 a unit is 170.7 texels against 145 screen px, so 1.17 texels per pixel (the full
        // 1254 is 1.44): no visible loss, while the old 256 cap magnified the beam body (0.4 u = 58 px wide) ~4x. Real cost: ASTC 4x4 on the phone,
        // 1.05 MB at 1024 (1.58 MB at 1254); MineFlameArtTest's Resources/Attacks budget (RGBA32 count) was raised for it.
        { "Assets/Art/Resources/Attacks/Desert/desert_attack_minebeam.png",
          (1024, "1.17 texels per screen pixel on a 1080x2520 phone: harmless; was 256 (4x blur)") },
    };

    public static int Execute()
    {
        fails = 0;
        wideSeen = false;
        var paths = new SortedSet<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", Roots.Where(Directory.Exists).ToArray()))
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        foreach (var f in Files) { Check("rail atlas exists: " + f, File.Exists(f)); if (File.Exists(f)) paths.Add(f); }

        int audited = 0, backdrop3 = 0;
        var seen = new HashSet<string>();
        foreach (var path in paths)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            if (!Source(path, out int w, out int h)) { Check(path + ": source image size could not be read", false); continue; }
            int big = Mathf.Max(w, h);
            audited++;
            if (path.Contains("/Backdrop3/")) backdrop3++;
            foreach (var platform in Platforms)
            {
                int eff = Effective(imp, platform);
                bool clamped = eff < big;
                CheckWide(path, big, eff, platform);
                if (Capped.TryGetValue(path, out var allow))
                {
                    seen.Add(path);
                    Check(path + " [" + platform + "]: allow-listed (" + allow.why + "): cap " + eff + " is exactly the allowed " + allow.cap + " and still below the " + w + "x" + h + " source",
                          clamped && eff == allow.cap);
                }
                else
                    Check(path + " [" + platform + "]: max texture size " + eff + " keeps the " + w + "x" + h + " source (no silent downscale)", !clamped);
            }
            bool pot = Mathf.IsPowerOfTwo(w) && Mathf.IsPowerOfTwo(h);
            Check(path + ": non-power-of-two " + w + "x" + h + " source is not resized on import (npotScale " + imp.npotScale + ")", pot || imp.npotScale == TextureImporterNPOTScale.None || Capped.ContainsKey(path));   // (the allow-listed starfield is ToNearest as well: same legacy downscale)
        }
        Check("audited a full set of world textures (" + audited + ", " + backdrop3 + " in Backdrop3)", audited >= 250 && backdrop3 >= 150);
        ShippedArt(paths, seen);
        foreach (var kv in Capped)
            if (!seen.Contains(kv.Key))
                Check("allow-list entry " + kv.Key + " names a shipped texture that exists", false);
        GroundFamilies();
        Debug.Log("[TEXCAP] failures: " + fails);
        return fails;
    }

    // Everything the player build can load beyond the world-art roots: any texture under a Resources folder (Resources.Load can reach it) and
    // every texture the enabled build scenes depend on. Same rule as above: the phone's effective max size keeps the source size, unless allow-listed.
    static void ShippedArt(SortedSet<string> already, HashSet<string> seen)
    {
        var shipped = new SortedSet<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.Contains("/Resources/") && Shippable(p)) shipped.Add(p);
        }
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Check("the build has scenes to follow (" + scenes.Length + ")", scenes.Length >= 5);
        foreach (string d in AssetDatabase.GetDependencies(scenes, true))
            if (Shippable(d) && AssetImporter.GetAtPath(d) is TextureImporter) shipped.Add(d);

        var groups = new SortedDictionary<string, int>();
        int extra = 0;
        foreach (string path in shipped.Union(already))
        {
            string g = Group(path);
            groups[g] = groups.TryGetValue(g, out int n) ? n + 1 : 1;
            if (already.Contains(path)) continue;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (w <= 0 || h <= 0) { Check(path + ": source image size could not be read", false); continue; }
            extra++;
            int big = Mathf.Max(w, h);
            foreach (var platform in Platforms)
            {
                int eff = Effective(imp, platform);
                bool clamped = eff < big;
                CheckWide(path, big, eff, platform);
                if (Capped.TryGetValue(path, out var allow))
                {
                    seen.Add(path);
                    Check(path + " [" + platform + "]: allow-listed (" + allow.why + "): cap " + eff + " is exactly the allowed " + allow.cap + " and still below the " + w + "x" + h + " source",
                          clamped && eff == allow.cap);
                }
                else
                    Check(path + " [" + platform + "]: max texture size " + eff + " keeps the " + w + "x" + h + " source (no silent downscale)", !clamped);
            }
        }
        Check("the wide-Planetfall allowance still matches something", wideSeen);
        string detail = string.Join(", ", groups.Select(kv => kv.Key + " " + kv.Value));
        Debug.Log("[TEXCAP] shipped art by group: " + detail);
        foreach (var need in new (string group, int min)[] { ("Resources/Elites", 150), ("Resources/Enemies", 150), ("Resources/Attacks", 40), ("Resources/ShipArt", 30),
                                                              ("Resources/Bosses", 80), ("Resources/BossImpact", 200), ("Resources/BossAttackFx", 1), ("Resources/Weapons", 50) })
            Check("audited the shipped " + need.group + " art (" + (groups.TryGetValue(need.group, out int c) ? c : 0) + " textures, at least " + need.min + ")", groups.TryGetValue(need.group, out int cc) && cc >= need.min);
        Check("audited " + extra + " more shipped textures beyond the world-art roots", extra >= 800);
    }

    // A texture that can end up in the player: not editor-only, a plugin, a hidden ~ folder or test art.
    static bool Shippable(string p)
    {
        if (!p.StartsWith("Assets/", System.StringComparison.Ordinal)) return false;
        if (p.Contains("~/") || p.Contains("/Editor/") || p.Contains("/Tests/") || p.Contains("/Plugins/") || p.Contains("/Staging/")) return false;
        string ext = Path.GetExtension(p).ToLowerInvariant();
        return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga" || ext == ".psd";
    }

    // "Resources/Elites" for Assets/Art/Resources/Elites/..., "Backgrounds" for Assets/Art/Backgrounds/..., else the first two folders under Assets.
    static string Group(string p)
    {
        int i = p.IndexOf("/Resources/", System.StringComparison.Ordinal);
        if (i >= 0 && !p.Contains("/Backgrounds/"))
        {
            string rest = p.Substring(i + "/Resources/".Length);
            int slash = rest.IndexOf('/');
            return "Resources/" + (slash > 0 ? rest.Substring(0, slash) : "(root)");
        }
        var parts = p.Split('/');
        return parts.Length > 3 ? parts[1] + "/" + parts[2] : p;
    }

    // What the phone really gets: the platform override when it is on, otherwise the default platform's setting.
    public static int Effective(TextureImporter imp, string platform)
    {
        var ps = imp.GetPlatformTextureSettings(platform);
        return ps.overridden ? ps.maxTextureSize : imp.GetDefaultPlatformTextureSettings().maxTextureSize;
    }

    // Every world's ground tile (Backdrop3/v<n>/mid|sky|far|flow.png) shares one compression family on each phone platform.
    static void GroundFamilies()
    {
        var tiles = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Backgrounds/Resources/Worlds" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.Text.RegularExpressions.Regex.IsMatch(p, @"/Backdrop3/v\d+/(mid|sky|far|flow)\.png$")) tiles.Add(p);
        }
        Check("found the world ground tiles (" + tiles.Count + ")", tiles.Count >= 80);
        foreach (var platform in Platforms)
        {
            var byFamily = new Dictionary<string, List<string>>();
            foreach (var p in tiles)
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                string fam = Family(imp, platform);
                if (!byFamily.TryGetValue(fam, out var list)) byFamily[fam] = list = new List<string>();
                list.Add(p);
            }
            string detail = string.Join("; ", byFamily.Select(kv => kv.Key + " x" + kv.Value.Count + (byFamily.Count > 1 && kv.Value.Count <= 4 ? " (" + string.Join(", ", kv.Value.Select(x => x.Replace("Assets/Art/Backgrounds/Resources/Worlds/", ""))) + ")" : "")));
            Check("all ground tiles share one compression family on " + platform + ": " + detail, byFamily.Count == 1);
        }
    }

    // ASTC (the block size is deliberately not part of the family: grounds mix 6x6 and 4x4 by design), another explicit format, or the
    // importer default; plus its compression setting.
    static string Family(TextureImporter imp, string platform)
    {
        var ps = imp.GetPlatformTextureSettings(platform);
        if (!ps.overridden) return "default/" + imp.GetDefaultPlatformTextureSettings().textureCompression;
        return (AndroidTextureDiet.IsAstc(ps.format) ? "ASTC" : ps.format.ToString()) + "/" + ps.textureCompression;
    }

    // Largest-side source pixels: the PNG header (no decode), else a real decode.
    static bool Source(string path, out int w, out int h)
    {
        w = h = 0;
        try
        {
            using (var br = new BinaryReader(File.OpenRead(path)))
            {
                var b = br.ReadBytes(24);
                if (b.Length == 24 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G')
                {
                    w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                    h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                    return w > 0 && h > 0;
                }
            }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                bool ok = tex.LoadImage(File.ReadAllBytes(path));
                w = tex.width; h = tex.height;
                return ok;
            }
            finally { Object.DestroyImmediate(tex); }
        }
        catch (System.Exception) { return false; }
    }
}
