using UnityEditor;
using UnityEngine;

// Import settings for the generated world backgrounds under
// Assets/Art/Backgrounds/Resources/Worlds/<World>/Backdrop/, applied on every (re)import so a re-render can't drift.
//
//   sky/far/mid/flow, and any other texture a BackdropCatalog tile layer names (Layer.WithTexture)
//                     Sprite (single). Seamless vertical tiles: wrap V = Repeat (bilinear at the seam samples the
//                     other edge), wrap U = Clamp. sky is opaque (full-rect mesh); alpha tiles use tight meshes so
//                     transparent areas aren't drawn (overdraw).
//   <World>/Backdrop3/ (Frost, Verdant, Ember, Tide) the same rules for the v1..v4 tile sets and atlases,
//                     point-sampled except the soft atlases (IsSoftAtlas).
//   fx/anim atlases   Default texture; WorldBackdrop cuts sprites at runtime from the JSON manifest beside each atlas.
//
// All: no mipmaps (fixed ortho scale), bilinear, alpha-is-transparency (dilates colour under transparent pixels so
// soft edges don't fringe dark), compressed. Mobile: ASTC 6x6; desktop: DXT1/DXT5 automatic.
//
// Except Space's planet sheet (anim, or anim_hires, IsPlanetSheet): its cells are drawn from ~0.4x to ~2.8x and slide
// under the BackdropPlanet shader, so it keeps mipmaps with trilinear filtering and ASTC 4x4 on phones (6x6 visibly
// drops the station's lamp pixels). anim_hires may be up to PlanetSheetMaxSize.
public class WorldBackdropImport : AssetPostprocessor
{
    public const float TilePixelsPerUnit = 512f / 6f;   // a tile is 6 units wide
    public const int PlanetSheetMaxSize = 4096;

    public static bool IsPlanetSheet(string path)
    {
        if (!path.Contains("/Worlds/Space/Backdrop/")) return false;
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return f == BackdropCatalog.AtlasAnim || f == BackdropCatalog.AtlasAnimHires;
    }

    // Space's sun sheets (SpaceSunLayer): never clamped (4096), no mip maps; the disc is hard pixel art (point, RGBA32 on phones),
    // the corona and the flare flipbook are soft additive layers (bilinear, ASTC 4x4 on phones).
    public static bool IsSunSheet(string path)
    {
        if (!path.Contains("/Worlds/Space/Backdrop/")) return false;
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return f.StartsWith("sun_", System.StringComparison.Ordinal) || f.StartsWith("flares_", System.StringComparison.Ordinal);
    }
    // The approved weather sheets of every world (wx_hazard / wx_ambient: HazardArt / WeatherArt): the same treatment as the sun's soft layers.
    public static bool IsTornadoSheet(string path)
    {
        if (!path.StartsWith("Assets/Art/Backgrounds/Resources/Worlds/") || !(path.Contains("/Backdrop3/") || path.Contains("/Backdrop/"))) return false;
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return f.StartsWith("wx_", System.StringComparison.Ordinal);   // the approved Storm / Tide weather sheets
    }
    public static bool IsSunDisc(string path)
    {
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return IsSunSheet(path) && !f.Contains("corona") && !f.StartsWith("flares_", System.StringComparison.Ordinal);
    }

    static bool IsBackdrop(string path)
    {
        return path.StartsWith("Assets/Art/Backgrounds/Resources/Worlds/") &&
               (path.Contains("/Backdrop/") || IsBackdrop3(path)) && path.EndsWith(".png");
    }

    // Frost's, Verdant's, Ember's and Tide's v3 backdrops (Spec.folder "Worlds/<World>/Backdrop3/"):
    // variant tile sets in v1..v4/, shared atlases beside them.
    // Frost's launch-site strips (Backdrop3/docks: four 6-cell strips of 256 px cells, 1578 x 1054): wider than the 1024 atlases, so never clamped
    // (a 1024 cap would shrink the cells by a third and make the cut rects drift).
    public static bool IsFrostLaunchSites(string path) { return path.Contains("/Worlds/Frost/Backdrop3/") && path.EndsWith("/docks.png"); }
    // Frost's soft weather sheet (Backdrop3/weather: the cloud ceiling, wisps, mist, blizzard sheets, snow fields; built SOFT at
    // 2048 x 2048, 512 px cells with 16 px transparent gutters, build_soft_weather.py): drawn 2 - 7 units wide, so it keeps every pixel
    // (a 1024 cap would halve it back into blur) and stays bilinear (IsSoftAtlas). Its JSON carries sheetW / sheetH, so a clamp could never
    // make the cut rects drift, only soften.
    public static bool IsFrostSoftWeather(string path) { return path.Contains("/Worlds/Frost/Backdrop3/") && path.EndsWith("/weather.png"); }

    public static bool IsBackdrop3(string path) { return path.Contains("/Backdrop3/"); }

    // Storm's r3 ground: 896 x 4096 tiles drawn at StormTuning.TileZoom (.98 since the .49 altitude) of the view, ~1.2 screen px a texel:
    // never clamped (a 2048 cap would halve them), bilinear (a soft painted deck, minified a little on small phones), repeating
    // across as well as down (BackdropTile columns). The vapour strip (flow, 512 x 2048) is drawn at the same width: 512 / 6 px a unit.
    // Desert's r1 ground is the same format: its v<n>/mid.png (896 x 4096, DesertTuning.TileZoom) takes the same rules.
    public static bool IsStormR3Tile(string path, bool tile)
    {
        // Ember's r1 ground (EmberTuning.TileZoom) is the same format, and so is Verdant's (VerdantTuning.TileZoom)
        return tile && (path.Contains("/Worlds/Storm/Backdrop3/v") || ((path.Contains("/Worlds/Desert/Backdrop3/v") || path.Contains("/Worlds/Ember/Backdrop3/v") || path.Contains("/Worlds/Verdant/Backdrop3/v")) && path.EndsWith("/mid.png")) || (path.Contains("/Worlds/Tide/Backdrop3/v") && path.EndsWith("/mid.png")) || (IsSpireHdTile(path) && path.EndsWith("/mid.png")) || IsFrostLoopMid(path));   // (Spire's five climb grounds are the same 896 x 4096 format; Tide r3: all four grounds baked at 896 x 4096; Frost's story loop)
    }
    public const float StormFlowPixelsPerUnit = 512f / 6f;
    // Frost's story loops (FrostTuning.VariantTileZoom: v2 "Port Halvard", v3 "Jernberg", v1 "The Long Lead" and
    // v4 "The Varr Ice Stream"): the mid tile is one two-column 896 x 4096 ground like the other worlds' (never clamped, bilinear, 896 / 6 px a unit:
    // still 6 units wide); its sky / far are the same ground at half size (448 x 2048).
    public static bool IsFrostLoopMid(string path)
    {
        if (!path.Contains("/Worlds/Frost/Backdrop3/v") || !path.EndsWith("/mid.png")) return false;
        for (int v = 1; v < FrostTuning.VariantTileZoom.Length; v++)
            if (FrostTuning.IsLoop(v) && path.Contains("/Worlds/Frost/Backdrop3/v" + v + "/")) return true;
        return false;
    }
    // Storm's living props (StormProps.cs): props (ground, ASTC 4x4) and aloft (hazed, ASTC 6x6). Painted, soft: bilinear; their
    // sheets are 2040 / 2016 px wide and up to 2424 tall, never clamped (the JSON carries sheetW / sheetH, so the rects hold).
    // Desert's living props (DesertProps.cs, Backdrop3/v<n>/props: 4096 x ~2200, one per ground set) take the same rules (ASTC 4x4).
    // (4096 x 4000 with the landmarks: ASTC 6x6 ~7 MB, not 4x4 ~16 MB, to keep Tide inside its budget)
    // Ember's props (v<n>/props: 4096 x 5332, one per ground set) and scar decals import ASTC 6x6 (4x4 would be ~22 MB a set)
    // Verdant's baked props' animated overlays (v<n>/ov_<i>.png: 8 frames side by side at screen scale, up to ~4500 px wide) are drawn unscaled and soft: never clamped, bilinear, ASTC 6x6
    // and so is the glade's herd (VerdantBeasts, v<n>/beasts.png: the walkers' 8-frame walk cycles, one row each, 66 px cells)
    public static bool IsVerdantProps(string path) { string f = System.IO.Path.GetFileName(path); return path.Contains("/Worlds/Verdant/Backdrop3/v") && (f.StartsWith("ov_") || f == "beasts.png"); }
    public static bool IsEmberProps(string path) { return path.Contains("/Worlds/Ember/Backdrop3/") && (path.EndsWith("/props.png") || path.EndsWith("/scar.png")); }
    // Ember's BAKED props' live overlays (EmberBaked, Backdrop3/v<n>/overlays.png: every animated pixel of the layout's props -- smoke,
    // lamps, windows, fire, the crater's glow -- packed frame by frame, ~1024 x 1400): drawn UNSCALED and UNGRADED (lamps stay
    // bright), so they stay UNCOMPRESSED (RGBA32: ASTC's 4x4 / 6x6 blocks smear a 1 - 3 px lamp into its transparent surround and dim it),
    // point-sampled, never clamped. (~5.7 MB a layout at most, under the 4096 x 5332 ASTC 6x6 props atlas it replaces, ~9.7 MB.)
    // Tide's baked props (TideBaked, Backdrop3/v<n>/overlays.png, placement r3: lamps, smoke, flares, turbine blades) are the same format,
    // and so are Storm's baked sites' (StormBaked: beacons, nav lights, windows, intakes, the rods' arc).
    public static bool IsBakedOverlays(string path) { return path.Contains("/Backdrop3/v") && path.EndsWith("/overlays.png"); }
    // Storm's story life (StormAlive, Backdrop3/v<n>/life.png: its loops packed frame by frame, 1024 wide and up to ~1800 tall): never clamped
    // (the 1024 cap halved v3's and v4's sheets), as its .meta's 2048 says.
    public static bool IsStormLife(string path) { return path.Contains("/Worlds/Storm/Backdrop3/v") && path.EndsWith("/" + StormAliveTuning.Atlas + ".png"); }
    // Spire's story life (DesertAlive.cs, Backdrop3/v<n>/life.png: 2048 wide, loops cut from the real tile at native texels, a few hundred rows tall):
    // never clamped (a 1024 cap would halve every cell and its rects), point-sampled like the ground it sits on, ASTC 4x4 (small, hard-edged cells).
    public static bool IsSpireLife(string path) { return path.Contains("/Worlds/Spire/Backdrop3/v") && path.EndsWith("/" + DesertAliveTuning.Atlas + ".png"); }
    // The PixelLab sea life (Backdrop3/sealife.png: the whale, orca and narwhal 40-frame cycles; Tide's 2048 x 512, Frost's 1024 x 1024):
    // never clamped (the 1024 cap halved Tide's strip and its frames' rects), up to 2048.
    public static bool IsSeaLife(string path) { return path.Contains("/Worlds/") && path.EndsWith("/Backdrop3/sealife.png"); }
    public static bool IsTideProps(string path) { return path.Contains("/Worlds/Tide/Backdrop3/props.png"); }
    public static bool IsStormProps(string path)
    {
        if (path.Contains("/Worlds/Desert/Backdrop3/v") && path.EndsWith("/props.png")) return true;
        if (IsVerdantProps(path)) return true;
        // Ember's living props (EmberProps.cs, Backdrop3/v<n>/props, one per ground set) and the starship's crash-scar decals (Backdrop3/scar) likewise
        if (path.Contains("/Worlds/Ember/Backdrop3/") && (path.EndsWith("/props.png") || path.EndsWith("/scar.png"))) return true;
        // Tide's living props (TideProps.cs, Backdrop3/props: 4096 x 4000, shared by the four ground sets) take the same rules, at ASTC 6x6.
        if (IsTideProps(path)) return true;
        if (!path.Contains("/Worlds/Storm/Backdrop3/")) return false;
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return f == "props" || f == "aloft";
    }

    // Frost's living props (FrostProps.cs, Backdrop3/props): 47 strips of 8 x 128 px cells, 2048 x 3072 since round 2 (variants):
    // never clamped (the 1024 cap would halve the cells and break the JSON rects), crisp like the landmarks, ASTC 6x6.
    // The starship's crash-scar decals (Backdrop3/scar, 1536 x 1536, FrostProps.cs) take the same rules.
    public static bool IsFrostProps(string path) { return path.Contains("/Worlds/Frost/Backdrop3/") && (path.EndsWith("/props.png") || path.EndsWith("/scar.png")); }
    // Frost's designed sites (FrostSites.cs, Backdrop3/v<n>/sites/): never clamped (the starship's overlay strip is 3816 px wide), ASTC 6x6 like
    // the tile. The decals (decal_*) are GROUND drawn over the bilinear mid tile on its exact texel grid: bilinear too (point sampling would
    // step where the tile is smooth, a visible seam at the ring), and their clear texels hold the tile's own colour, so alphaIsTransparency
    // must not dilate over them. The animated overlays (ov_*) are drawn 1:1 at screen px: point, so a 1 px lamp keeps its peak.
    public static bool IsFrostSite(string path) { return path.Contains("/Worlds/Frost/Backdrop3/v") && path.Contains("/sites/"); }
    public static bool IsFrostSiteDecal(string path) { return IsFrostSite(path) && System.IO.Path.GetFileName(path).StartsWith("decal_"); }

    // Backdrop3 art is pixel art drawn near 1:1 (landmarks, sites, lights)
    // or ~2x (tiles): point-sampled so it stays crisp. Its soft atlases
    // (clouds, mist, snow sheets, smoke, steam, aurora) are drawn several
    // times their pixel size and keep bilinear filtering.
    public static bool IsSoftAtlas(string file)
    {
        return file == "weather" || file == "smoke" || file == "steam" || file == "aurora" || file == "firesmoke" || file == "eruption" || file == "surf";
    }

    // Tide's and Desert's run C loops (smoke, surf, dust, worms ...) are nearest-neighbour pixel art: point-sampled,
    // unlike Ember's and Verdant's soft sheets of the same name. Only its weather stays soft.
    public static bool IsTidePixelLoop(string path, string file)
    {
        return (path.Contains("/Worlds/Tide/Backdrop3/") || path.Contains("/Worlds/Desert/Backdrop3/")) && file != "weather";
    }

    // Desert's worm sheets (worm, worm_giant): authored 2048 px sheets of 256 / 512 px cells. They
    // are drawn at DesertTuning.PieceScale, about half their px, so they are STORED at 1024 (backdrop_r1~/build_r1.py worms) and
    // import at 1024 like the other atlases (their JSON keeps sheetW / sheetH 2048, so the cut rects scale).
    // Storm's and Desert's painted art is continuous-tone (thousands of colours: smooth cloud / dune gradients), not
    // the small palettes of Frost / Verdant / Ember: ASTC 6x6 bands and blocks it on phones, so these two worlds
    // take ASTC 4x4 (8 bpp). Their sources are never clamped (see maxTextureSize above).
    public static bool IsContinuousTone(string path)
    {
        return path.Contains("/Worlds/Storm/Backdrop3/") || path.Contains("/Worlds/Desert/Backdrop3/");
    }

    // Storm's v1 / v2 ground tiles are 1024x2048 (2x the other worlds' 512x1024, "HD neon pixel art"): they keep every pixel
    // (max size 2048 on every platform), draw 170.67 px per unit (a tile is still 6 units wide), take ASTC 6x6 on phones
    // (0.93 MB each; 4x4 would be 8 bpp = 2 MB each) and the sparse flow strips a plain quad.
    // Desert's hi-res pixel-art grounds (v1 day dunes, v2 canyon and ruins, v3 salt flat, v4 night dunes) are the same 1024x2048 format.
    public static bool IsStormHdTile(string path, bool tile)
    {
        return tile && (path.Contains("/Worlds/Storm/Backdrop3/") || IsDesertHdGround(path) || IsTideHdTile(path) || IsVerdantHdTile(path) || IsEmberHdTile(path) || IsSpireHdTile(path) || IsFrostHdTile(path));
    }

    // Spire's five ground sets (Backdrop3/v1..v5: roots, cloud city, crown, ballast, conductor) are painted like Ember's and Desert's r1
    // grounds: sky 896 x 1792, mid 896 x 4096, a tile still 6 units wide (149.33 px per unit); the tile is fitted to the view width
    // (BackdropTile.Layout), so the import's pixels per unit never changes its size on screen. They were imported with the 1024 cap every other backdrop atlas gets, which on phones shrank the mid
    // tile 4x and the sky 2x (the editor, with its 2048 cap, hid it): never clamped, same rules as the grounds above.
    public static bool IsSpireHdTile(string path)
    {
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        if (f != "sky" && f != "mid") return false;   // (other files of a set, if any, keep their own rules)
        for (int v = 1; v <= 5; v++)
            if (path.Contains("/Worlds/Spire/Backdrop3/v" + v + "/")) return true;
        return false;
    }

    // Tide's four ground variants (v1..v4 sky / far / mid / flow) are 896x1792
    // (a tile is still 6 units wide: 149.33 px per unit), same HD import rules as Storm's tiles.
    public const float TideHdPixelsPerUnit = 896f / 6f;
    public static bool IsTideHdTile(string path)
    {
        return path.Contains("/Worlds/Tide/Backdrop3/v1/") || path.Contains("/Worlds/Tide/Backdrop3/v2/") || path.Contains("/Worlds/Tide/Backdrop3/v3/") || path.Contains("/Worlds/Tide/Backdrop3/v4/");
    }

    // Verdant's four ground variants (v1..v4 sky / far / mid / flow) are repainted at 896x1792 (a tile is still 6 units wide:
    // 149.33 px per unit), same HD import rules as Tide's tiles.
    public const float VerdantHdPixelsPerUnit = 896f / 6f;
    public static bool IsVerdantHdTile(string path)
    {
        return path.Contains("/Worlds/Verdant/Backdrop3/v1/") || path.Contains("/Worlds/Verdant/Backdrop3/v2/") || path.Contains("/Worlds/Verdant/Backdrop3/v3/") || path.Contains("/Worlds/Verdant/Backdrop3/v4/");
    }

    // Ember's four ground variants (v1..v4 sky / far / mid / flow) are crisp pixel-art repaints at 896x1792 (a tile is still
    // 6 units wide: 149.33 px per unit), same HD import rules as Storm's and Tide's tiles.
    public const float EmberHdPixelsPerUnit = 896f / 6f;
    public static bool IsEmberHdTile(string path)
    {
        return path.Contains("/Worlds/Ember/Backdrop3/v1/") || path.Contains("/Worlds/Ember/Backdrop3/v2/") || path.Contains("/Worlds/Ember/Backdrop3/v3/") || path.Contains("/Worlds/Ember/Backdrop3/v4/");
    }

    // Frost's four ground variants (v1..v4 sky / far / mid / flow) are crisp, bright pixel-art repaints at 896x1792, same HD
    // import rules as Tide's, Verdant's and Ember's tiles.
    // Frost is seen from high up (FrostTuning.GroundZoom .49: a tile ~540 screen px wide on a 1080 px phone), so the tiles
    // are installed HALVED to 448x896 (frost_redraw/install_tiles.py: one texel per 2 px art cell, ~1 texel per screen pixel) and
    // drawn BILINEAR with U wrapping too (the tiles repeat across): point sampling the 896 tiles at ~2x minification skipped every
    // other texel and the ground shimmered as it scrolled (no mipmaps: a non-power-of-two mipmapped texture stays uncompressed,
    // AndroidTextureDiet). A tile is still 6 units wide: 448 / 6 px per unit. The pieces on it (landmarks, sites) stay point-sampled.
    public const float FrostHdPixelsPerUnit = 448f / 6f;
    public static bool IsFrostHdTile(string path)
    {
        return path.Contains("/Worlds/Frost/Backdrop3/v1/") || path.Contains("/Worlds/Frost/Backdrop3/v2/") || path.Contains("/Worlds/Frost/Backdrop3/v3/") || path.Contains("/Worlds/Frost/Backdrop3/v4/");
    }

    public static bool IsDesertHdGround(string path)
    {
        return path.Contains("/Worlds/Desert/Backdrop3/v1/") || path.Contains("/Worlds/Desert/Backdrop3/v2/") || path.Contains("/Worlds/Desert/Backdrop3/v3/") || path.Contains("/Worlds/Desert/Backdrop3/v4/");
    }

    public static bool IsTile(string path)
    {
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        if (f == "sky" || f == "far" || f == "mid" || f == "flow") return true;
        // Space's per-run sky variants (sky_01..04, SpaceSkySelection).
        if (f.StartsWith("sky_", System.StringComparison.Ordinal)) return true;
        // A tile layer may name its own texture. Without this it would be
        // imported as a plain texture, the layer's Resources.Load<Sprite>
        // would find nothing, and the whole world's backdrop would be dropped
        // as incomplete.
        foreach (var spec in BackdropCatalog.All)
        {
            if (!path.Contains("/Worlds/" + spec.world + "/Backdrop/")) continue;
            foreach (var layer in spec.layers)
                if (layer.kind != BackdropCatalog.Kind.Pieces && layer.texture == f) return true;
        }
        return false;
    }

    static bool IsStandaloneSprite(string file)
    {
        return file.StartsWith("asteroid_", System.StringComparison.Ordinal) ||
               file == "reference_planet" ||
               file.StartsWith(SpaceDirector.LunaCell, System.StringComparison.Ordinal);   // luna_moon, luna_moon_mini
    }

    public static void ReimportSpaceStandaloneSprites()
    {
        const string folder = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
        for (int i = 0; i < 3; i++)
            AssetDatabase.ImportAsset(folder + "asteroid_" + i.ToString("00") + ".png",
                                      ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(folder + "reference_planet.png", ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(folder + SpaceDirector.LunaCell + ".png", ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(folder + SpaceDirector.LunaCell + "_mini.png", ImportAssetOptions.ForceUpdate);
        foreach (string atlas in new[] { "extras", "neon_frames", "asteroid_fx" })
            AssetDatabase.ImportAsset(folder + atlas + ".png", ImportAssetOptions.ForceUpdate);
    }

    void OnPreprocessTexture()
    {
        if (!IsBackdrop(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool tile = IsTile(assetPath);
        bool sharpSpaceSky = assetPath.Contains("/Worlds/Space/") &&
                             file.StartsWith("sky_", System.StringComparison.Ordinal);

        bool planetSheet = IsPlanetSheet(assetPath);
        bool sun = IsSunSheet(assetPath) || IsTornadoSheet(assetPath), sunDisc = IsSunDisc(assetPath);
        ti.mipmapEnabled = planetSheet;
        if (planetSheet) ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        bool crisp = sharpSpaceSky || (IsBackdrop3(assetPath) && (!IsSoftAtlas(file) || IsTidePixelLoop(assetPath, file)));
        bool frostGround = tile && IsFrostHdTile(assetPath);     // seen from high up: halved, bilinear (FrostHdPixelsPerUnit)
        bool stormR3 = IsStormR3Tile(assetPath, tile), stormProps = IsStormProps(assetPath);
        ti.filterMode = sun ? (sunDisc ? FilterMode.Point : FilterMode.Bilinear) : frostGround || stormR3 || stormProps || IsFrostSiteDecal(assetPath) ? FilterMode.Bilinear : crisp ? FilterMode.Point : planetSheet ? FilterMode.Trilinear : FilterMode.Bilinear;
        ti.alphaIsTransparency = !IsFrostSiteDecal(assetPath);
        ti.isReadable = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        bool stormHd = IsStormHdTile(assetPath, tile);
        ti.maxTextureSize = sun || stormR3 || stormProps || IsFrostProps(assetPath) || IsFrostSite(assetPath) ? PlanetSheetMaxSize : planetSheet ? PlanetSheetMaxSize : file == "reference_planet" ? 1024 :
            sharpSpaceSky || stormHd || (!tile && assetPath.Contains("/Worlds/Space/")) || IsFrostLaunchSites(assetPath) || IsFrostSoftWeather(assetPath) || IsStormLife(assetPath) || IsSpireLife(assetPath) || IsSeaLife(assetPath) || file == "docks" ? 2048 : 1024;   // (docks: the launch-strip sites atlas, 1578 px wide, keeps every pixel)
        bool emberOverlays = IsBakedOverlays(assetPath);
        if (emberOverlays) ti.maxTextureSize = 2048;
        ti.textureCompression = sunDisc || emberOverlays ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
        ti.sRGBTexture = true;

        if (tile || IsStandaloneSprite(file))
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = stormR3 && file == "flow" ? StormFlowPixelsPerUnit : frostGround ? (IsFrostLoopMid(assetPath) ? TideHdPixelsPerUnit : FrostHdPixelsPerUnit) : IsTideHdTile(assetPath) || IsVerdantHdTile(assetPath) || IsEmberHdTile(assetPath) || IsSpireHdTile(assetPath) ? TideHdPixelsPerUnit : stormHd ? 1024f / 6f : tile ? TilePixelsPerUnit : BackdropAtlas.PixelsPerUnit;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = file == "sky" || sharpSpaceSky || stormHd ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteExtrude = 1;
            settings.wrapModeU = frostGround || (stormR3 && !IsSpireHdTile(assetPath)) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;   // (Frost's and Storm's ground repeat across; Spire's climb grounds are not left-right seamless, so they clamp)
            settings.wrapModeV = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.SetTextureSettings(settings);
            ti.alphaSource = file == "sky" || sharpSpaceSky ? TextureImporterAlphaSource.None
                                           : TextureImporterAlphaSource.FromInput;
        }
        else
        {
            ti.textureType = TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
        }

        // (switching the texture type can turn mipmaps back on for a fresh import)
        ti.mipmapEnabled = planetSheet;

        if (!tile && assetPath.Contains("/Worlds/Space/"))
        {
            var defaults = ti.GetPlatformTextureSettings("DefaultTexturePlatform");
            defaults.maxTextureSize = sun ? PlanetSheetMaxSize : planetSheet ? PlanetSheetMaxSize : file == "reference_planet" ? 1024 : 2048;
            ti.SetPlatformTextureSettings(defaults);
        }

        foreach (string platform in new[] { "Android", "iPhone" })
        {
            var ps = ti.GetPlatformTextureSettings(platform);
            ps.overridden = true;
            ps.maxTextureSize = sun || stormR3 || stormProps || IsFrostProps(assetPath) || IsFrostSite(assetPath) ? PlanetSheetMaxSize : planetSheet ? PlanetSheetMaxSize : file == "reference_planet" ? 1024 :
                sharpSpaceSky || stormHd || (!tile && assetPath.Contains("/Worlds/Space/")) || IsFrostLaunchSites(assetPath) || IsFrostSoftWeather(assetPath) || IsStormLife(assetPath) || IsSpireLife(assetPath) || IsSeaLife(assetPath) || file == "docks" ? 2048 : 1024;   // (docks: the launch-strip sites atlas, 1578 px wide, keeps every pixel)
            ps.format = sunDisc ? TextureImporterFormat.RGBA32 : stormProps ? (file == "aloft" || IsTideProps(assetPath) || IsEmberProps(assetPath) || IsVerdantProps(assetPath) ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4) : stormHd ? TextureImporterFormat.ASTC_6x6 : sun || planetSheet || IsContinuousTone(assetPath) || IsSpireLife(assetPath) ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            ps.textureCompression = sunDisc ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
            if (emberOverlays) { ps.maxTextureSize = 2048; ps.format = TextureImporterFormat.RGBA32; ps.textureCompression = TextureImporterCompression.Uncompressed; }
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
