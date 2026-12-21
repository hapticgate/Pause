using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// WorldBackdropTest: the pixels (seamless tiles, contrast guards, texture budgets), the composited look,
// each world's palette and the lane readability.
public static partial class WorldBackdropTest
{
    // Spire's five ground sets (sky 896 x 1792, mid 896 x 4096) keep every pixel on phones: a 1024 cap once shrank the mid tile 4x and the
    // sky 2x on Android / iOS (the editor's 2048 cap hid it). One set is resident at a time; it stays inside the Desert budget.
    const long SpireGroundSetBudgetBytes = 6L * 1024 * 1024;   // one set is ~2.25 MB at ASTC 6x6 (4x4 would be ~5.3 MB)
    static void CheckSpireGrounds()
    {
        const string dir = "Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3/";
        for (int v = 1; v <= 5; v++)
        {
            long setBytes = 0;
            foreach (string name in new[] { "sky", "mid" })
            {
                string asset = dir + "v" + v + "/" + name + ".png";
                var imp = (TextureImporter)AssetImporter.GetAtPath(asset);
                if (imp == null) { Check(asset + " imports", false); continue; }
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    var ps = imp.GetPlatformTextureSettings(platform);
                    Check("Spire v" + v + " " + name + " on " + platform + ": cap " + ps.maxTextureSize + " keeps " + w + " x " + h, ps.maxTextureSize >= System.Math.Max(w, h));
                }
                var fmt = imp.GetPlatformTextureSettings("Android").format;
                Check("Spire v" + v + " " + name + " is ASTC 4x4 or 6x6 on Android (" + fmt + ")", fmt == TextureImporterFormat.ASTC_4x4 || fmt == TextureImporterFormat.ASTC_6x6);
                Check("Spire v" + v + " " + name + " draws " + w + " px over 6 units", System.Math.Abs(imp.spritePixelsPerUnit - w / 6f) < .01f);
                int block = fmt == TextureImporterFormat.ASTC_4x4 ? 4 : 6;
                setBytes += ((w + block - 1) / block) * ((h + block - 1) / block) * 16L;
            }
            Check("Spire v" + v + " ground set " + (setBytes / 1024) + " KB (ASTC) <= " + (SpireGroundSetBudgetBytes / 1024) + " KB", setBytes <= SpireGroundSetBudgetBytes);
        }
    }

    // Pixels: seamless tiles, contrast guard, texture budget.
    static void CheckArt()
    {
        foreach (var spec in BackdropCatalog.All)
        {
            if (spec.world == "Spire") { CheckSpireGrounds(); continue; }   // (the rest of Desert's checks cover its spec; its grounds are checked here)
            string dir = ArtDir(spec.world);
            long bytes = 0, astc = 0;
            long skyBytes = 0, skyAstc = 0;
            // HERO sheets (Space's sun, the Storm / Tide weather sheets): not resident like an atlas. A run holds ONE sun palette at a time and a tornado's art
            // only while the event lives, so each has its own phone budget below instead of the world's.
            long sunWarmAstc = 0, sunVioletAstc = 0, tornadoAstc = 0;
            // Frost: one variant tile set per landing, so only one set counts.
            var variantBytes = new long[FrostBackdropSelection.MaxVariants + 1];
            var variantAstc = new long[FrostBackdropSelection.MaxVariants + 1];
            foreach (string path in Directory.GetFiles(dir, "*.png",
                         spec.variantSets > 0 ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
            {
                string asset = path.Replace('\\', '/');
                if (!TestHarness.FullLane && spec.variantSets > 0 && VariantOf(path) > 1) continue;   // gate lane: variant 1 per world
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                if (tex == null) { Check(asset + " imports", false); continue; }
                // GPU size of the imported format (Profiler's editor number also
                // counts transient CPU copies, so it varies between sessions).
                long assetBytes = (long)UnityEngine.Experimental.Rendering.GraphicsFormatUtility.ComputeMipmapSize(
                    tex.width, tex.height, tex.graphicsFormat);
                var imp = (TextureImporter)AssetImporter.GetAtPath(asset);
                // Use the Android override even on a desktop Library: continuous-tone
                // Storm / Desert atlases use 4x4, while their other sheets can use 6x6.
                int block = imp.GetPlatformTextureSettings("Android").format == TextureImporterFormat.ASTC_4x4 ? 4 : 6;
                long assetAstc = ((tex.width + block - 1) / block) * ((tex.height + block - 1) / block) * 16L;
                if (WorldBackdropImport.IsSunSheet(asset) || WorldBackdropImport.IsTornadoSheet(asset))
                {
                    bool disc = WorldBackdropImport.IsSunDisc(asset);
                    long phone = disc ? (long)tex.width * tex.height * 4 : ((tex.width + 3) / 4) * ((tex.height + 3) / 4) * 16L;   // RGBA32 disc, ASTC 4x4 soft layers
                    string f0 = Path.GetFileNameWithoutExtension(path);
                    if (WorldBackdropImport.IsTornadoSheet(asset)) tornadoAstc += phone;
                    else if (f0.EndsWith("violet") || f0.Contains("violet_")) sunVioletAstc += phone;
                    else sunWarmAstc += phone;
                    Check(asset + " has no mipmaps", imp != null && !imp.mipmapEnabled);
                    Check(asset + " is not clamped below its size", imp != null && imp.maxTextureSize >= System.Math.Max(tex.width, tex.height));
                    Check(asset + (disc ? " stays uncompressed (hard pixel art)" : " is compressed (soft layer)"), imp != null && (imp.textureCompression == TextureImporterCompression.Uncompressed) == disc);
                    continue;
                }
                // Space's planet sheet is drawn from ~0.4x to ~2.8x and keeps
                // a trilinear mip chain (WorldBackdropImport.IsPlanetSheet;
                // SpacePlanetSheetTest); a run loads anim_hires instead of
                // anim when it is installed, so only one counts.
                bool planetSheet = WorldBackdropImport.IsPlanetSheet(asset);
                if (planetSheet && Path.GetFileNameWithoutExtension(path) == BackdropCatalog.AtlasAnim &&
                    File.Exists(dir + BackdropCatalog.AtlasAnimHires + ".png"))
                    assetBytes = assetAstc = 0;
                else if (planetSheet)
                {
                    // Mip chain (+1/3); ASTC 4x4 on phones, not 6x6.
                    assetBytes = assetBytes * 4 / 3;
                    assetAstc = ((tex.width + 3) / 4) * ((tex.height + 3) / 4) * 16L * 4 / 3;
                }
                // Ember's and Tide's baked-prop overlays (EmberBaked / TideBaked: the 1-3 px lamps and windows drawn ungraded, one strip px a
                // screen px, exact to the approved frames) stay RGBA32, cropped and packed so a layout's sheet is small.
                // Storm's baked sites' overlays (StormBaked: beacons, nav lights, windows, rod arcs) likewise, cropped per chunk (~1.4 MB a layout).
                bool emberOverlays = WorldBackdropImport.IsBakedOverlays(asset);
                if (emberOverlays) assetAstc = (long)tex.width * tex.height * 4;
                if (planetSheet)
                    Check(asset + " is mipmapped and trilinear (planet sheet)",
                          imp != null && imp.mipmapEnabled && imp.filterMode == FilterMode.Trilinear);
                else
                    Check(asset + " has no mipmaps", imp != null && !imp.mipmapEnabled);
                if (emberOverlays)
                    Check(asset + " stays uncompressed (baked-prop overlays: exact lamp pixels)", imp != null && imp.textureCompression == TextureImporterCompression.Uncompressed);
                else
                    Check(asset + " is compressed", imp != null && imp.textureCompression != TextureImporterCompression.Uncompressed);

                var px = ReadPixels(path);
                string file = Path.GetFileNameWithoutExtension(path);
                bool spaceSky = spec.world == "Space" &&
                                (file == "sky" || file.StartsWith("sky_", System.StringComparison.Ordinal));
                // A run loads one of the stored Space skies, never all of them.
                if (spaceSky)
                {
                    skyBytes = System.Math.Max(skyBytes, assetBytes);
                    skyAstc = System.Math.Max(skyAstc, assetAstc);
                }
                else if (spec.variantSets > 0 && VariantOf(path) > 0)
                {
                    variantBytes[VariantOf(path)] += assetBytes;
                    variantAstc[VariantOf(path)] += assetAstc;
                }
                else { bytes += assetBytes; astc += assetAstc; }
                bool tile = WorldBackdropImport.IsTile(asset);
                // The layer this file is the art of: a tile layer may name its
                // own texture (Layer.WithTexture).
                // A tile-named file no layer uses any more (the old mid.png)
                // is not drawn and not held to the drawn layers' rules.
                string name = null;
                foreach (var l in spec.layers)
                    if (l.kind != BackdropCatalog.Kind.Pieces && l.texture == file) name = l.name;
                if (spaceSky) name = "sky";     // sky_01..04 are all the sky layer's art
                if (tile && name == null)
                {
                    Debug.Log("[WB] NOTE  " + asset + " is a tile no " + spec.world + " layer draws any more");
                    continue;
                }
                if (name == null) name = file;
                if (tile)
                {
                    Check(asset + " wraps vertically (Repeat)", tex.wrapModeV == TextureWrapMode.Repeat);
                    BackdropCatalog.Layer layer = default(BackdropCatalog.Layer);
                    bool foundLayer = false;
                    foreach (var candidate in spec.layers)
                        if (candidate.texture == name || candidate.name == name)
                        {
                            layer = candidate;
                            foundLayer = true;
                            break;
                        }
                    if (!foundLayer && spaceSky) { layer = spec.Find("sky"); foundLayer = true; }
                    if (!foundLayer) { Check(spec.world + "/" + name + " maps to a catalog layer", false); continue; }
                    float seam = layer.wrapBlend > 0f ? WrapBlendSeam(px, layer.wrapBlend) : SeamDifference(px);
                    Check(spec.world + "/" + VariantTag(path) + name + " is vertically seamless (top vs bottom row " +
                          seam.ToString("F4") + " <= " + SeamLimit(asset) +
                          (layer.wrapBlend > 0f ? ", as rendered with a " + layer.wrapBlend + " wrap cross-fade; raw art " +
                                                  SeamDifference(px).ToString("F4") : "") + ")", seam <= SeamLimit(asset));
                }

                // Frost and Verdant are measured as drawn (BackdropGrade).
                if (V3(spec))
                {
                    if (tile) px = AsDrawn(spec, spec.Find(name), px, VariantOf(path));
                    else if (Frost(spec)) px = FrostAtlasAsDrawn(spec, file, px);
                    else if (Ember(spec)) px = EmberAtlasAsDrawn(spec, file, px);
                    else if (Tide(spec)) px = TideAtlasAsDrawn(spec, file, px);
                    else if (Desert(spec)) px = DesertAtlasAsDrawn(spec, file, px);
                    else if (Storm(spec)) px = StormAtlasAsDrawn(spec, file, px);
                    else px = VerdantAtlasAsDrawn(spec, file, px);
                }
                string drawnTag = V3(spec) ? " as drawn" : "";
                float lum, chroma;
                Measure(px, out lum, out chroma);
                if (spaceSky || name == "sky" || name == "far" || name == "mid")
                {
                    float v90 = ValuePercentile(px, 0.9f);
                    Check(spec.world + "/" + VariantTag(path) + name + " forms at HSV value <= " + (ValueCap(spec) * 100f).ToString("F0") +
                          "%" + drawnTag + " (p90 " + v90.ToString("F3") + ")", v90 <= ValueCap(spec));
                }
                if (spaceSky || name == "sky")
                    Check(spec.world + " " + VariantTag(path) + "sky stays dark" + drawnTag + " (lum " + lum.ToString("F3") + ")",
                          lum <= SkyLumCap(spec));
                if (spaceSky || name == "sky" || name == "far" || name == "mid")
                    Check(spec.world + "/" + VariantTag(path) + name + " under gameplay contrast guard" + drawnTag + " (lum " + lum.ToString("F3") +
                          ", chroma " + chroma.ToString("F3") + ")",
                          lum <= TileLumCap(spec) && chroma <= ChromaCap(spec));
                if (!tile && Ember(spec))
                {
                    // drawn at their loops' alpha (x the night boost) / the
                    // weather at the ceiling's thickening
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * Mathf.Min(1f, maxA * EmberDrawAlpha(file));
                    float cap = file == "weather" ? EmberCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (" + drawn.ToString("F3") + " <= " + cap + ")",
                          drawn <= cap);
                }
                else if (!tile && Tide(spec))
                {
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * Mathf.Min(1f, maxA * TideDrawAlpha(file));
                    float cap = file == "weather" ? TideCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (" + drawn.ToString("F3") + " <= " + cap + ")",
                          drawn <= cap);
                }
                else if (!tile && Storm(spec))
                {
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * maxA;
                    float cap = file == "weather" ? StormCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (" + drawn.ToString("F3") + " <= " + cap + ")",
                          drawn <= cap);
                }
                else if (!tile && Desert(spec))
                {
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * Mathf.Min(1f, maxA * DesertDrawAlpha(file));
                    float cap = file == "weather" ? DesertCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (" + drawn.ToString("F3") + " <= " + cap + ")",
                          drawn <= cap);
                }
                else if (!tile && Verdant(spec))
                {
                    // drawn at their loops' alpha (x the night boost) / the
                    // weather at the ceiling's thickening
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * Mathf.Min(1f, maxA * VerdantDrawAlpha(file));
                    float cap = file == "weather" ? VerdantCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (" + drawn.ToString("F3") + " <= " + cap + ")",
                          drawn <= cap);
                }
                else if (!tile && spec.world == "Frost")
                {
                    // Frost's v3 sheets are drawn at their loops' draw alpha
                    // (FrostAmbientCatalog) and the weather carries its
                    // translucency in the art: held to the ceiling as drawn.
                    float maxA = 0f;
                    foreach (var c in px) maxA = Mathf.Max(maxA, c.a);
                    float drawn = lum * Mathf.Min(1f, maxA * FrostDrawAlpha(file));
                    float cap = file == "weather" ? FrostCloudMaxLuminance : AtlasMaxLuminance;
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling as drawn (lum " + lum.ToString("F3") +
                          " x opacity " + Mathf.Min(1f, maxA * FrostDrawAlpha(file)).ToString("F2") + " = " + drawn.ToString("F3") +
                          " <= " + cap + ")", drawn <= cap);
                }
                else if (!tile)
                    Check(spec.world + "/" + name + " atlas art under brightness ceiling (lum " + lum.ToString("F3") + ")",
                          lum <= AtlasMaxLuminance);
            }
            bytes += skyBytes;
            astc += skyAstc;
            long maxSet = 0, maxSetAstc = 0;
            for (int v = 1; v < variantBytes.Length; v++) { maxSet = System.Math.Max(maxSet, variantBytes[v]); maxSetAstc = System.Math.Max(maxSetAstc, variantAstc[v]); }
            bytes += maxSet;
            astc += maxSetAstc;
            if (spec.world == "Space")
                Check("Space sun: one palette resident, " + (System.Math.Max(sunWarmAstc, sunVioletAstc) / 1024) + " KB <= " + (SunBudgetBytes / 1024) + " KB (disc RGBA32, corona + flares ASTC 4x4)",
                      System.Math.Max(sunWarmAstc, sunVioletAstc) <= SunBudgetBytes);
            if (tornadoAstc > 0)
                Check(spec.world + " approved weather art (tornado / hazard sheet while an event lives, ambient sheet in the world): " + (tornadoAstc / 1024) + " KB <= " + (TornadoBudgetBytes / 1024) + " KB ASTC 4x4",
                      tornadoAstc <= TornadoBudgetBytes);
            long budget = spec.world == "Frost" ? FrostTextureBudgetBytes : spec.world == "Space" ? SpaceTextureBudgetBytes :
                          spec.world == "Verdant" ? VerdantTextureBudgetBytes : spec.world == "Ember" ? EmberTextureBudgetBytes : spec.world == "Tide" ? TideTextureBudgetBytes : spec.world == "Desert" ? DesertTextureBudgetBytes : spec.world == "Storm" ? StormTextureBudgetBytes : TextureBudgetBytes;
            Debug.Log("[WB] " + spec.world + " texture memory: " + (bytes / 1024) + " KB desktop, ~" +
                      (astc / 1024) + " KB Android ASTC");
            // The budget is the phone's (ASTC) size. `bytes` is only that while the
            // Library's active target is Android; a Library last used as Standalone
            // reports the desktop format (~2x), so measure the ASTC figure then.
            long measured = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android ? bytes : astc;
            Check(spec.world + " texture memory " + (measured / 1024) + " KB <= " + (budget / 1024) + " KB",
                  measured <= budget);
        }
    }

    // ---------------------------------------------------- composited look --

    // The ground layers stacked the way the game draws them at rest: the
    // opaque sky, then far and mid (alpha over), then the river strip centred.
    static Color[] Composite(string world, out int w, out int h, int variant = 1)
    {
        var spec = BackdropCatalog.For(world);
        string dir = "Assets/Art/Backgrounds/Resources/" + (spec.variantSets > 0
            ? BackdropCatalog.TileFolder(world, variant) : BackdropCatalog.Folder(world));
        string skyName = world == "Space" ? SpaceSkySelection.Texture : "sky";
        var outPx = (Color[])AsDrawn(spec, spec.Find("sky"), ReadPixels(dir + skyName + ".png"), variant).Clone();
        w = ReadW; h = ReadH;
        foreach (string layerName in new[] { "far", "mid", "flow" })
        {
            bool hasLayer = false;
            foreach (var candidate in spec.layers)
                if (candidate.name == layerName) { hasLayer = true; break; }
            if (!hasLayer) continue;
            var layer = spec.Find(layerName);
            string path = dir + layer.texture + ".png";
            if (!File.Exists(path)) continue;
            var px = AsDrawn(spec, layer, ReadPixels(path), variant);
            int lw = ReadW, lh = ReadH;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Runtime scales each tile to the camera width, regardless
                    // of its source dimensions. Match that here so generated
                    // portrait art participates in the composite review.
                    int sx = Mathf.Clamp(x * lw / w, 0, lw - 1);
                    int sy = Mathf.Clamp(y * lh / h, 0, lh - 1);
                    Color s = px[sy * lw + sx];
                    float alpha = s.a * layer.tint.a;
                    if (alpha <= 0f) continue;
                    int i = y * w + x;
                    outPx[i] = Color.Lerp(outPx[i], new Color(s.r * layer.tint.r, s.g * layer.tint.g,
                                                                 s.b * layer.tint.b, 1f), alpha);
                }
        }
        return outPx;
    }

    // 1..4 for a file in a Frost variant folder (".../v3/mid.png"), else 0.
    static int VariantOf(string path)
    {
        string dir = Path.GetDirectoryName(path.Replace('\\', '/'));
        string d = Path.GetFileName(dir);
        if (d == "sites") d = Path.GetFileName(Path.GetDirectoryName(dir));     // Frost's designed sites (v<n>/sites/, FrostSites.cs) belong to their set
        if (d != null && d.Length == 2 && d[0] == 'v' && char.IsDigit(d[1])) return d[1] - '0';
        return 0;
    }

    // The highest draw alpha a Frost atlas is drawn at: its loops' alpha
    // (the world aurora's per-variant alpha for aurora), 1 for the rest
    // (landmarks, sites, weather).
    static float FrostDrawAlpha(string atlas)
    {
        float a = 0f;
        if (atlas == "aurora") { foreach (float v in FrostAmbientCatalog.AuroraAlpha) a = Mathf.Max(a, v); return a; }
        foreach (var l in FrostAmbientCatalog.Loops) if (l.atlas == atlas) a = Mathf.Max(a, l.alpha);
        return a > 0f ? a : 1f;
    }

    static string VariantTag(string path) { int v = VariantOf(path); return v > 0 ? "v" + v + "/" : ""; }

    static float Chroma(Color c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)); }
    static float Value(Color c) { return Mathf.Max(c.r, Mathf.Max(c.g, c.b)); }

    // docs/art-style.md 4.2 (WCAG relative luminance of sRGB colours).
    static float Linear(float v) { return v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f); }
    static float RelLum(Color c) { return 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b); }
    static float Contrast(float a, float b) { return (Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f); }

    // Hue families used by the diversity check.
    const int FamGreen = 0, FamTeal = 1, FamIndigo = 2, FamWarm = 3, FamOther = 4, FamGrey = 5;

    static int Family(float hue, Color c)
    {
        if (Chroma(c) <= 0.03f) return FamGrey;
        if (hue >= 90f && hue < 175f) return FamGreen;
        if (hue >= 175f && hue < 200f) return FamTeal;
        if (hue >= 200f && hue < 265f) return FamIndigo;
        if (hue < 60f || hue >= 330f) return FamWarm;
        return FamOther;
    }

    static bool IsTeal(float hue, float s, float v) { return hue >= 165f && hue < 200f && s >= 0.5f && v >= 0.55f; }
    // Verdant's amber is distant, fog-muted refinery light rather than a
    // foreground rail lamp, so its valid brightness is intentionally lower.
    static bool IsSodium(float hue, float s, float v) { return hue >= 15f && hue < 45f && s >= 0.6f && v >= 0.55f; }

    // Verdant must not read as monochrome mud. The v3 jungle is a lit green world (the planet's night side is its own
    // variant, v4). Every variant still needs several distinct hue/value clusters and a real value range, and its
    // accents -- the wildfires' orange, the lime / magenta beacons -- come from the piece and loop atlases drawn over it.
    public const int VerdantMinClusters = 6;            // 30-degree hue x 0.1 value bins with >= 0.5% coverage
    public const float VerdantMinValueRange = 0.15f;    // p95 - p5 of HSV value
    public const float VerdantMaxFamilyShare = 0.97f;   // the jungle is green, but never a single flat family
    public const int VerdantMinFirePixels = 2000;       // hot orange pixels in the wildfire atlases
    public const int VerdantMinBeaconPixels = 200;      // lime and magenta lamp pixels in the lights atlas

    static void CheckVerdantPalette()
    {
        var spec = BackdropCatalog.For("Verdant");
        for (int v = 1; v <= TestHarness.SweepVariants(Mathf.Max(1, spec.variantSets)); v++)
        {
            int w, h;
            var px = Composite("Verdant", out w, out h, v);
            var bins = new Dictionary<int, int>();
            var fam = new int[6];
            var values = new List<float>();
            int n = 0;
            for (int i = 0; i < px.Length; i += 2)
            {
                Color c = px[i];
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                float hue = hh * 360f;
                int band = Mathf.Min((int)(vv / 0.1f), 5);
                int key = Chroma(c) > 0.03f ? ((int)(hue / 30f) % 12) * 6 + band : 100 + band;
                int k;
                bins.TryGetValue(key, out k);
                bins[key] = k + 1;
                fam[Family(hue, c)]++;
                values.Add(vv);
                n++;
            }
            int clusters = 0;
            foreach (var kv in bins) if (kv.Value >= 0.005f * n) clusters++;
            values.Sort();
            float range = values[(int)(n * 0.95f)] - values[(int)(n * 0.05f)];
            float maxShare = 0f;
            for (int f = 0; f < FamGrey; f++) maxShare = Mathf.Max(maxShare, fam[f] / (float)n);
            Check("Verdant v" + v + " has >= " + VerdantMinClusters + " distinct hue/value clusters (" + clusters + ")", clusters >= VerdantMinClusters);
            Check("Verdant v" + v + " value range p5..p95 >= " + VerdantMinValueRange + " (" + range.ToString("F3") + ")", range >= VerdantMinValueRange);
            Check("Verdant v" + v + " is not one flat hue family (largest " + maxShare.ToString("F2") + " <= " + VerdantMaxFamilyShare + ")",
                  maxShare <= VerdantMaxFamilyShare);
        }
        int fire = 0, lime = 0, magenta = 0;
        foreach (string atlas in new[] { "fires", "wildfire" })
            foreach (var c in ReadPixels(ArtDir("Verdant") + atlas + ".png"))
            {
                if (c.a < 0.9f) continue;
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                if (IsSodium(hh * 360f, ss, vv)) fire++;
            }
        foreach (var c in ReadPixels(ArtDir("Verdant") + "lights.png"))
        {
            if (c.a < 0.5f) continue;
            float hh, ss, vv;
            Color.RGBToHSV(c, out hh, out ss, out vv);
            float hue = hh * 360f;
            if (ss > .5f && vv > .6f && hue >= 70f && hue < 110f) lime++;
            if (ss > .4f && vv > .6f && hue >= 290f && hue < 335f) magenta++;
        }
        Check("Verdant's wildfires carry hot orange (" + fire + " px >= " + VerdantMinFirePixels + ")", fire >= VerdantMinFirePixels);
        Check("Verdant's lights carry lime (" + lime + ") and magenta (" + magenta + ") beacons (>= " + VerdantMinBeaconPixels + " each)",
              lime >= VerdantMinBeaconPixels && magenta >= VerdantMinBeaconPixels);
    }

    // Ember must not read as one flat orange-brown mud. Every variant needs
    // several distinct hue/value clusters and a real value range (lava
    // against black basalt), and its accents -- molten lava and fire in the
    // fires / lavafire sheets, amber and magenta lanterns in the lights
    // sheet -- come from the piece and loop atlases drawn over it.
    public const int EmberMinClusters = 5;
    public const float EmberMinValueRange = 0.15f;
    // (no hue-family share rule: the forge world is amber and orange throughout by design; its variety is value and saturation)
    public const int EmberMinLavaPixels = 3000;        // hot orange pixels in the fires / lavafire atlases
    public const int EmberMinBeaconPixels = 200;       // amber and magenta lantern pixels in the lights atlas

    static void CheckEmberPalette()
    {
        var spec = BackdropCatalog.For("Ember");
        for (int v = 1; v <= TestHarness.SweepVariants(Mathf.Max(1, spec.variantSets)); v++)
        {
            int w, h;
            var px = Composite("Ember", out w, out h, v);
            var bins = new Dictionary<int, int>();
            var fam = new int[6];
            var values = new List<float>();
            int n = 0;
            for (int i = 0; i < px.Length; i += 2)
            {
                Color c = px[i];
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                float hue = hh * 360f;
                int band = Mathf.Min((int)(vv / 0.1f), 5);
                int key = Chroma(c) > 0.03f ? ((int)(hue / 30f) % 12) * 6 + band : 100 + band;
                int k;
                bins.TryGetValue(key, out k);
                bins[key] = k + 1;
                fam[Family(hue, c)]++;
                values.Add(vv);
                n++;
            }
            int clusters = 0;
            foreach (var kv in bins) if (kv.Value >= 0.005f * n) clusters++;
            values.Sort();
            float range = values[(int)(n * 0.95f)] - values[(int)(n * 0.05f)];
            Check("Ember v" + v + " has >= " + EmberMinClusters + " distinct hue/value clusters (" + clusters + ")", clusters >= EmberMinClusters);
            Check("Ember v" + v + " value range p5..p95 >= " + EmberMinValueRange + " (" + range.ToString("F3") + ")", range >= EmberMinValueRange);
        }
        int lava = 0, amber = 0, magenta = 0;
        foreach (string atlas in new[] { "fires", "lavafire" })
            foreach (var c in ReadPixels(ArtDir("Ember") + atlas + ".png"))
            {
                if (c.a < 0.9f) continue;
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                if (IsSodium(hh * 360f, ss, vv)) lava++;
            }
        foreach (var c in ReadPixels(ArtDir("Ember") + "lights.png"))
        {
            if (c.a < 0.5f) continue;
            float hh, ss, vv;
            Color.RGBToHSV(c, out hh, out ss, out vv);
            float hue = hh * 360f;
            if (ss > .5f && vv > .6f && hue >= 25f && hue < 50f) amber++;
            if (ss > .3f && vv > .6f && hue >= 290f && hue < 335f) magenta++;
        }
        Check("Ember's lava and fires carry hot orange (" + lava + " px >= " + EmberMinLavaPixels + ")", lava >= EmberMinLavaPixels);
        Check("Ember's lights carry amber (" + amber + ") and magenta (" + magenta + ") lanterns (>= " + EmberMinBeaconPixels + " each)",
              amber >= EmberMinBeaconPixels && magenta >= EmberMinBeaconPixels);
    }

    // Tide must not read as one flat teal-green mud, and must keep clear of the
    // player's red and of orange fire (the brief: "no red, lime, orange"). Every
    // variant needs several distinct hue/value clusters and a real value range;
    // its accents -- mint foam, green lamps and blue-violet lamps -- come from the
    // piece atlases drawn over it.
    public const int TideMinClusters = 5;
    public const float TideMinValueRange = 0.15f;
    public const int TideMinMintPixels = 3000;          // bright mint foam / glow pixels in the fires atlas
    public const int TideMinLampPixels = 150;           // green and blue-violet lamp pixels in the landmarks atlas
    public const float TideMaxForbiddenShare = 0.003f;  // tile pixels in the forbidden hue bands (player red 345..15, fire orange 15..45 bright)
    public const int TideMaxForbiddenAtlasPixels = 150; // ... in the piece atlases (a rusted rivet may stray)

    // the forbidden bands: the player's red (345..15 deg, saturated and lit) and bright fire orange
    static bool IsForbiddenTide(Color c)
    {
        float hh, ss, vv;
        Color.RGBToHSV(c, out hh, out ss, out vv);
        float hue = hh * 360f;
        bool red = (hue >= 345f || hue < 15f) && ss > .5f && vv > .45f;
        bool fire = hue >= 15f && hue < 45f && ss > .6f && vv > .6f;
        return red || fire;
    }

    static void CheckTidePalette()
    {
        var spec = BackdropCatalog.For("Tide");
        for (int v = 1; v <= TestHarness.SweepVariants(Mathf.Max(1, spec.variantSets)); v++)
        {
            int w, h;
            var px = Composite("Tide", out w, out h, v);
            var bins = new Dictionary<int, int>();
            var values = new List<float>();
            int n = 0, forbidden = 0;
            for (int i = 0; i < px.Length; i += 2)
            {
                Color c = px[i];
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                float hue = hh * 360f;
                int band = Mathf.Min((int)(vv / 0.1f), 5);
                int key = Chroma(c) > 0.03f ? ((int)(hue / 30f) % 12) * 6 + band : 100 + band;
                int k;
                bins.TryGetValue(key, out k);
                bins[key] = k + 1;
                values.Add(vv);
                if (IsForbiddenTide(c)) forbidden++;
                n++;
            }
            int clusters = 0;
            foreach (var kv in bins) if (kv.Value >= 0.005f * n) clusters++;
            values.Sort();
            float range = values[(int)(n * 0.95f)] - values[(int)(n * 0.05f)];
            Check("Tide v" + v + " has >= " + TideMinClusters + " distinct hue/value clusters (" + clusters + ")", clusters >= TideMinClusters);
            Check("Tide v" + v + " value range p5..p95 >= " + TideMinValueRange + " (" + range.ToString("F3") + ")", range >= TideMinValueRange);
            Check("Tide v" + v + " keeps out of the player's red and fire orange (" + (forbidden / (float)n).ToString("F4") + " <= " + TideMaxForbiddenShare + ")",
                  forbidden <= TideMaxForbiddenShare * n);
        }
        int mint = 0, green = 0, blue = 0;
        foreach (string atlas in new[] { "landmarks", "pipes", "fires", "sites", "weather" })
        {
            int bad = 0;
            foreach (var c in ReadPixels(ArtDir("Tide") + atlas + ".png"))
            {
                if (c.a < 0.9f) continue;
                if (IsForbiddenTide(c)) bad++;
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                float hue = hh * 360f;
                if (atlas == "fires" && hue >= 135f && hue < 175f && ss > .3f && vv > .6f) mint++;
                if (atlas == "landmarks" && ss > .45f && vv > .45f && hue >= 120f && hue < 190f) green++;
                if (atlas == "landmarks" && ss > .4f && vv > .4f && hue >= 200f && hue < 265f) blue++;
            }
            Check("Tide " + atlas + " keeps out of the player's red and fire orange (" + bad + " px <= " + TideMaxForbiddenAtlasPixels + ")", bad <= TideMaxForbiddenAtlasPixels);
        }
        Check("Tide's foam and vents carry bright mint (" + mint + " px >= " + TideMinMintPixels + ")", mint >= TideMinMintPixels);
        Check("Tide's landmarks carry green (" + green + ") and blue-violet (" + blue + ") lamps (>= " + TideMinLampPixels + " each)",
              green >= TideMinLampPixels && blue >= TideMinLampPixels);
    }

    // Desert's palette: pale bone-gold sand on a dark base, rust-copper metal, indigo shadows. It
    // must not read as one flat sand mud, and must keep clear of the player's red, of pink / violet
    // (the hostile cue and the capacitor), and of SATURATED star-dust amber (hue 30..48 at
    // saturation > .45: the pickup's colour; the sand is pale, S <= .33, so only sparks may exceed it).
    public const int DesertMinClusters = 4;
    public const float DesertMinValueRange = 0.15f;
    public const float DesertMaxForbiddenShare = 0.003f;   // tile pixels in a forbidden hue band (player red 345..15, star-dust amber, violet 250..300)
    // Round 5: the dusk set's rose-red rock shadows (v3, .0057 measured) and the night set's red-hot crater glow and work fires
    // (v4, .078 measured) are owner-approved painting, so those two sets get their own (measured + margin) cap; v1 / v2 keep .003.
    public static float DesertMaxForbiddenShareFor(int variant) { return variant == 3 ? 0.010f : variant == 4 ? 0.10f : DesertMaxForbiddenShare; }
    public const int DesertMaxForbiddenAtlasPixels = 400;  // ... in the piece atlases (a rusted rivet may stray)

    static bool IsForbiddenDesert(Color c)
    {
        float hh, ss, vv;
        Color.RGBToHSV(c, out hh, out ss, out vv);
        float hue = hh * 360f;
        bool red = (hue >= 345f || hue < 15f) && ss > .5f && vv > .45f;
        bool amber = hue >= 30f && hue < 48f && ss > .45f && vv > .6f;
        bool violet = hue >= 250f && hue < 300f && ss > .45f && vv > .45f;
        return red || amber || violet;
    }

    static void CheckDesertPalette()
    {
        var spec = BackdropCatalog.For("Desert");
        for (int v = 1; v <= TestHarness.SweepVariants(Mathf.Max(1, spec.variantSets)); v++)
        {
            int w, h;
            var px = Composite("Desert", out w, out h, v);
            var bins = new Dictionary<int, int>();
            var values = new List<float>();
            int n = 0, forbidden = 0;
            for (int i = 0; i < px.Length; i += 2)
            {
                Color c = px[i];
                float hh, ss, vv;
                Color.RGBToHSV(c, out hh, out ss, out vv);
                float hue = hh * 360f;
                int band = Mathf.Min((int)(vv / 0.1f), 5);
                int key = Chroma(c) > 0.03f ? ((int)(hue / 30f) % 12) * 6 + band : 100 + band;
                int k;
                bins.TryGetValue(key, out k);
                bins[key] = k + 1;
                values.Add(vv);
                if (IsForbiddenDesert(c)) forbidden++;
                n++;
            }
            int clusters = 0;
            foreach (var kv in bins) if (kv.Value >= 0.005f * n) clusters++;
            values.Sort();
            float range = values[(int)(n * 0.95f)] - values[(int)(n * 0.05f)];
            Check("Desert v" + v + " has >= " + DesertMinClusters + " distinct hue/value clusters (" + clusters + ")", clusters >= DesertMinClusters);
            Check("Desert v" + v + " value range p5..p95 >= " + DesertMinValueRange + " (" + range.ToString("F3") + ")", range >= DesertMinValueRange);
            Check("Desert v" + v + " keeps out of the player's red, star-dust amber and violet (" + (forbidden / (float)n).ToString("F4") + " <= " + DesertMaxForbiddenShareFor(v) + ")",
                  forbidden <= DesertMaxForbiddenShareFor(v) * n);
        }
        // (the r1 props carry their own approved lamps -- the zeppelin's red port light, the beacons -- held by DesertPropsTest instead)
        foreach (string atlas in new[] { "sites", "weather" })
        {
            int bad = 0;
            foreach (var c in ReadPixels(ArtDir("Desert") + atlas + ".png"))
            {
                if (c.a < 0.9f) continue;
                if (IsForbiddenDesert(c)) bad++;
            }
            Check("Desert " + atlas + " keeps out of the player's red, star-dust amber and violet (" + bad + " px <= " + DesertMaxForbiddenAtlasPixels + ")", bad <= DesertMaxForbiddenAtlasPixels);
        }
    }

    // docs/art-style.md 4, with each world's enemies on top: the composited
    // lane stays darker and greyer than the enemy bodies, bodies reach 2.5:1
    // and the brightest tone 7:1 against the lane (its median luminance).
    static void CheckReadability()
    {
        for (int wi = 0; wi < WorldManager.LiveWorldCount; wi++)
        for (int variant = 1; variant <= TestHarness.SweepVariants(Mathf.Max(1, BackdropCatalog.For(WorldManager.Worlds[wi].displayName).variantSets)); variant++)
        {
            var wspec = BackdropCatalog.For(WorldManager.Worlds[wi].displayName);
            string world = wspec.world + (wspec.variantSets > 0 ? " v" + variant : "");
            var theme = EnemyPalette.ThemeFor(wi);
            int w, h;
            var px = Composite(wspec.world, out w, out h, variant);
            var lum = new List<float>();
            var val = new List<float>();
            double chroma = 0;
            int x0 = (int)(w * 0.2f), x1 = (int)(w * 0.8f);
            for (int y = 0; y < h; y += 2)
                for (int x = x0; x < x1; x += 2)
                {
                    Color c = px[y * w + x];
                    lum.Add(RelLum(c));
                    val.Add(Value(c));
                    chroma += Chroma(c);
                }
            lum.Sort();
            val.Sort();
            float laneLum = lum[lum.Count / 2];
            float laneV90 = val[(int)(val.Count * 0.9f)];
            float laneChroma = (float)(chroma / lum.Count);
            float body = Contrast(RelLum(theme.hull), laneLum);
            float bright = Mathf.Max(RelLum(theme.light), Mathf.Max(RelLum(theme.hullHighlight), RelLum(theme.bone)));
            float kick = Contrast(bright, laneLum);
            float bodyMin = wspec.world == "Ember" ? EmberBodyContrastMin : 2.5f;
            // DESERT (bright painted grounds): the bone-gold enemy hull is itself pale, so on the khaki / lilac / rose lanes it reads by its
            // two ends: the indigo hull shadow (dark against the lane) and the sun-white light / pale highlight. An enemy body must reach 2.5:1
            // with its best tone against the lane median and its brightest-or-darkest accent 3:1; the lane may be as bright as the hull (no
            // "darker than the hull" rule).
            bool desert = wspec.world == "Desert";
            float shade = Contrast(RelLum(theme.hullShadow), laneLum);
            if (desert) { body = Mathf.Max(body, shade); kick = Mathf.Max(kick, shade); }
            float kickMin = desert ? 3f : 7f;
            Check(world + " lane with enemies on top: body " + body.ToString("F2") + ":1 >= " + bodyMin.ToString("F1") + ", brightest " +
                  kick.ToString("F2") + ":1 >= " + kickMin.ToString("F0"), body >= bodyMin && kick >= kickMin);
            Check(world + " lane stays darker than enemy bodies (lane value p90 " + laneV90.ToString("F2") +
                  " <= " + ValueCap(wspec) + (desert ? "" : " and < hull " + Value(theme.hull).ToString("F2")) + ")",
                  laneV90 <= ValueCap(wspec) && (desert || laneV90 < Value(theme.hull)));
            // Ember's enemies are deliberately grey char on a warm ground, so
            // there only the world's chroma ceiling applies; the green world
            // must also stay greyer than its (green) enemies.
            bool greyer = laneChroma <= ChromaCap(wspec) && (wspec.world != "Verdant" || laneChroma < Chroma(theme.hull));
            Check(world + " lane chroma " + laneChroma.ToString("F2") + " <= " + ChromaCap(wspec) +
                  (wspec.world == "Verdant" ? " and < enemy hull " + Chroma(theme.hull).ToString("F2") : ""), greyer);
        }
    }
}
