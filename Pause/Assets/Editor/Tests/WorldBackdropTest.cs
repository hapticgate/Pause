using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Headless checks of the animated world backgrounds (WorldBackdrop).
public static partial class WorldBackdropTest
{
    static int failures;

    // Budgets / guards.
    public const long TextureBudgetBytes = 9L * 1024 * 1024;   // per world, GPU size of the imported format
    // Frost carries eight shared 1024 atlases (landmarks, sites, weather and
    // five ambient-loop sheets), the docks strips and the living props (a
    // 2048 x 3072 sheet since round 2's variants, ASTC 6x6 ~2.8 MB, FrostProps.cs; measured 6794 KB with the old
    // 1024 x 768 sheet, so ~9.3 MB; 2048 x 3840 with the crashed starship's 256 px cells, ~3.5 MB, so ~10 MB) besides one 4-tile variant set.
    // 2026-11-29 the story loop (v2 "Port Halvard", FrostTuning.TileZoom): v2's ground is one two-column 896 x 4096 mid (ASTC 6x6 ~1.6 MB, as every
    // other world's ground) over its sky and far at half size (448 x 2048, ~.4 MB each), so the largest variant set went from v4's ~1.7 MB to v2's
    // ~2.6 MB: CI measured 12850 KB against the old 12 MB. 13 MB, the loop's ground at the size every other world draws it.
    // 2026-11-30 the alive pass: Port Halvard (v2, the largest set) gains its live overlays (v2/overlays, RGBA32 like Tide's and Ember's: 512 x 440,
    // ~.9 MB; smoke, steam, beacons, the lighthouse beam -- FrostAlive.cs): 12.6 MB measured before + .9 MB, 13 -> 14 MB.
    public const long FrostTextureBudgetBytes = 14L * 1024 * 1024;
    // Space carries the 2048 anim_hires planet sheet (~5.3 MB with mips; the 1x
    // sheet was ~1.3 MB) beside the asteroid-drift sheets: 9573 KB, over the
    // generic 9 MB. The user asked for much sharper planets (2026-10-08), so
    // Space gets a deliberate 10 MB. The standalone ring station (station_ring_v2, a 1254 px painting that was
    // clamped to 512 on phones, i.e. softened 2.4x) is now imported at 1024: +0.3 MB, so 11 MB. (2026-11-28: the
    // drifting stations -- station_ring_v2 and fx.png's station cells -- and the wrecks are retired for the story
    // sites' atlas, sites.png, ~290 KB: Space now measures well under; the budget is left as it was.)
    public const long SpaceTextureBudgetBytes = 11L * 1024 * 1024;
    public const long SunBudgetBytes = 20L * 1024 * 1024;        // the picked palette: disc RGBA32 + corona + flares ASTC 4x4 (about 19 MB)
    public const long TornadoBudgetBytes = 8L * 1024 * 1024;    // Storm and Tide: hazard sheet (4.7 MB, only while an event lives) + ambient sheet (1.0 MB), ASTC 4x4
    // Verdant carries ten shared 1024 atlases (landmarks, pipes, fires,
    // sites, weather and five ambient-loop sheets: the user asked for "more
    // pipes and smokes and wild fires", 2026-10-08) besides one 4-tile
    // variant set: two atlases more than Frost. Measured 5488 KB (ASTC 6x6
    // sizes); 7 MB leaves room for one more sheet.
    // 2026-10: Verdant's sky / far / mid / flow tiles are 896x1792 (ASTC 6x6, ~0.72 MB each, was ~0.24 MB at 512x1024): the variant set grew ~1.9 MB (~7.4 MB), 7 -> 9 MB (estimate, CI measures).
    // 2026-11-28 r1 (the .49 altitude): the landmarks and pipes atlases and the far / flow tiles retired (-1.7 MB resident, -.7 MB a set); a set
    // gains the repainted mid with the props baked in (896 x 4096, ASTC 6x6, ~1.6 MB), a half-size sky (448 x 2048, ~.4 MB) and the
    // animated overlays of its baked props (v<n>/ov_<i>, up to four strips ~.3 - 1 MB each): ~9 MB (estimate, CI measures).
    public const long VerdantTextureBudgetBytes = 10L * 1024 * 1024;
    // Ember carries the same ten shared 1024 atlases (landmarks, pipes, fires,
    // sites, weather and five ambient-loop sheets) as Verdant besides one
    // 4-tile variant set (~5.5 MB measured, ASTC 6x6 sizes).
    // 2026-10: Ember's sky / far / mid / flow tiles are 896x1792 (ASTC 6x6, 0.72 MB each, was 0.24 MB at 512x1024); measured 8037 KB, 7 -> 9 MB.
    // 2026-11-28 r1 (the .49 altitude): the landmarks, pipes, flow and far tiles retired; a set gains the repainted mid (896 x 4096, ASTC 6x6,
    // ~1.6 MB) and its living props atlas (v<n>/props, 4096 x 5332 ASTC 6x6, ~9.7 MB); the scar decals (scar, ~1 MB): ~17 MB (estimate, CI measures).
    public const long EmberTextureBudgetBytes = 20L * 1024 * 1024;
    // Tide carries the same shared 1024 atlases as Ember (landmarks, pipes, fires, sites,
    // weather) plus run C's five loop sheets (smoke, flames, surf, leaks, lights) besides
    // one 4-tile variant set: ~6 MB measured now (ASTC 6x6 sizes), ~8.5 MB with run C.
    // 2026-10: Tide's sky / far / mid / flow tiles are 896x1792 (ASTC 6x6, 0.72 MB each, was 0.24 MB at 512x1024): the variant set grew ~1.9 MB, 10 -> 12 MB.
    // 2026-11-28 r1 (the .49 altitude): the living props atlas (Backdrop3/props, 4096 x 2876 ASTC 4x4, ~11.2 MB) joins the world's resident
    // atlases (4096 x 4000 with the landmarks, ASTC 6x6 ~7.3 MB; 4x4 would be ~16 MB): 12 -> 20 MB (CI measured 22.8 MB with the 11.5 MB 4x4 atlas).
    // 2026-11-28 placement r3 (TideBaked): the 20 MB above was measured while v1's 896 x 4096 mid still imported clamped to 2048 (448 x 2048:
    // the hidden downscale BackdropResolutionTest forbids; 18.1 MB measured then). At its own size the mid is ASTC 6x6 ~1.6 MB, +1.2 MB
    // (19.3 MB), and the baked layouts' live overlays (v<n>/overlays, RGBA32 like Ember's: exact lamp pixels; v1 768 x 584, 1.75 MB, the
    // largest) join the set: 21.1 MB measured. 22 MB, an Ember-sized props + overlays world (Desert holds 32).
    public const long TideTextureBudgetBytes = 22L * 1024 * 1024;
    // Desert carries the same shared 1024 atlases as Tide (landmarks, pipes, fires, sites, weather)
    // plus fourteen loop sheets' worth of dust, shimmer, leaks and lights, and the worms'
    // two 2048 sheets (worm, worm_giant), besides one 4-tile variant set.
    // Since 1f0d8e87 (2026-10-13) Desert's continuous-tone art is ASTC 4x4 on phones (WorldBackdropImport.IsContinuousTone; 6x6 bands the
    // dune gradients), 2.25x the old 6x6 size: 24 MB measured on the Android target (the worm sheets alone ~6 MB).
    // 2026-10 painted salt flat: its sky / far / mid / flow are 1024x2048 (ASTC 6x6, ~7.5 MB with mips, was ~2.7 MB at 512x1024), so the largest variant set grew ~5 MB: 26 -> 32 MB.
    // 2026-11-28 r1 (the .41 altitude): the landmarks, pipes, fires, leaks, lights, lights_2, shimmer_2 and dust_3 sheets and the far tiles
    // retired; the worm sheets capped at 1024 (drawn at under half their px now); a set gains the stitched mid (896 x 4096) and its living
    // props atlas (v<n>/props, cut at the .49 altitude with room for the blend's contact shadow and sand drift: 4096 x ~3610 ASTC 4x4,
    // ~14.1 MB): ~31.3 MB, inside the old cap.
    public const long DesertTextureBudgetBytes = 32L * 1024 * 1024;   // (+1 MB for the docks atlas: four 6-cell launch strips, ~0.7 MB ASTC 4x4)
    // Storm's HD tiles use ASTC 6x6; its painted atlases use 4x4. The launch-strip docks
    // added in cd2db99ec are 1578x1054 (1,668,480 bytes at 4x4): the existing ~8049 KiB
    // plus those ~1629 KiB totals ~9678 KiB. Keep a 10 MiB cap for this installed set.
    // 2026-11-28 r3: the stitched ground tile (896 x 4096, ASTC 6x6: +~0.7 MB a set over the old 1024 x 2048 mid), the soft vapour strip
    // (512 x 2048, -0.7 MB), the living props (props 2040 x 1424 ASTC 4x4 ~2.8 MB; aloft 2016 x 2424 ASTC 6x6 ~2.1 MB): ~14.6 MB.
    // later the same day: the crashed gunship + the moored tug, lightning-rod platform and buoy chain (ground props, ASTC 4x4) and the
    // manta rays (aloft, 6x6), all four liveries each: props 2040 x 3480 (~7.1 MB, the moored skimmer moved here), aloft 2016 x 2424 (~2.2 MB): ~18.6 MB.
    // 2026-12-01 the alive pass's story life (v<n>/life, 1024 x up to 1788 ASTC 6x6) at its own size: the 1024 import cap had halved v3's and
    // v4's sheets (BackdropResolutionTest); unclamped they add ~.8 MB: 20326 KB measured before, 21166 KB after. 21 MB (Tide holds 22).
    public const long StormTextureBudgetBytes = 21L * 1024 * 1024;
    const float SeamTolerance = 0.02f;          // mean |top row - bottom row|, premultiplied RGBA
    // 2026-10: the Desert hi-res pixel-art ground tiles (4 px cells, build_tiles.py) are seamless by construction, but the top and bottom
    // rows are two different CELLS, so their difference is a cell-boundary difference: measured .018-.041 on the shipped tiles, the same as the
    // tiles' own interior cell boundaries (.024-.042). The limit is 1.4x the worst interior boundary.
    const float PixelGridSeamTolerance = 0.06f;
    static float SeamLimit(string asset)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(asset.Replace('\\', '/'), "/(Storm|Desert|Ember)/Backdrop3/v[1234]/mid\\.png$")) return StormR3SeamTolerance;   // (Desert / Ember r1: the same stitched format)
        if (System.Text.RegularExpressions.Regex.IsMatch(asset.Replace('\\', '/'), "/Tide/Backdrop3/v[1234]/mid\\.png$")) return TideR3SeamTolerance;
        if (System.Text.RegularExpressions.Regex.IsMatch(asset.Replace('\\', '/'), "/Verdant/Backdrop3/v[1234]/(mid|sky)\\.png$")) return VerdantR1SeamTolerance;   // (Verdant r1: the quilted ground and its half-size copy)
        return System.Text.RegularExpressions.Regex.IsMatch(asset.Replace('\\', '/'), "/Desert/Backdrop3/v[1234]/(sky|far|mid)\\.png$") ? PixelGridSeamTolerance : SeamTolerance;
    }
    // 2026-11-28 Storm's r3 ground (896 x 4096, quilted from the approved painting and wrapped by construction, pl/storm/r3/stitch.py):
    // a fine-grained cloud deck whose OWN neighbouring rows differ by .024 - .031 on average (p95 .037 - .045); the wrap rows differ
    // .012 - .032, inside that. The limit is the worst interior p95.
    const float StormR3SeamTolerance = .045f;
    // 2026-11-28 Tide's r3 grounds (896 x 4096, the approved placement baked into the quilted r1 sea, pl/placement_lead): Storm's rule
    // measured on Tide's own tiles. Their neighbouring rows differ by .042 - .053 on average, p95 .052 (v4, the calmest) - .066; the wrap
    // rows differ .038 - .048, inside every tile's own spread. The limit is the LEAST interior p95 of the four (stricter than Storm's
    // "worst p95" rule would give, .066).
    const float TideR3SeamTolerance = .052f;
    // 2026-11-28 Verdant's r1 ground (896 x 4096, PixelLab repaints quilted along minimum-error cuts and wrapped both ways, pl/verdant/r1/ground.py)
    // is a fine-grained canopy whose OWN neighbouring rows differ by .033 - .046 on average (p95 .043 - .057); the wrap rows differ .027 - .044 (its
    // half-size sky .031 - .042), inside that. The limit is the worst interior p95.
    const float VerdantR1SeamTolerance = .06f;
    // The guide's sky ramps (docs/art-style.md 1.3) peak at ~#123248 / #143430,
    // so the opaque sky averages up to ~0.12 relative luminance.
    const float SkyMaxLuminance = 0.13f;        // opaque far layer
    const float TileMaxLuminance = 0.17f;       // alpha-weighted, screen-filling tile layers
    const float TileMaxChroma = 0.20f;          // alpha-weighted max(rgb) - min(rgb)
    // docs/art-style.md 4.1: backdrop forms at HSV value <= 35%; point lights
    // (windows, dashes, sparks) are tiny and excepted, so the 90th percentile
    // of value is checked. Saturation is gated as chroma (above): the guide's
    // own night ramps are >60% HSV saturation at <15% value, where HSV S is
    // not a meaningful "colourfulness".
    const float TileMaxValueP90 = 0.35f;
    const float AtlasMaxLuminance = 0.66f;      // set-piece art (lights included) before its dimming runtime tint

    // FROST IS BRIGHTER, DELIBERATELY (user, 2026-10-08: "the backgrounds
    // are too dark, can you make it be more bright?"). Its art is still
    // painted to the rules above (value <= .33); FrostTuning.Brightness
    // lifts it at draw time (BackdropGrade), and Frost is held to these
    // limits AS DRAWN (the checks grade the pixels the way the shader does).
    // The real gameplay guard stays the same for every world: enemy bodies
    // >= 2.5:1 and the brightest tone >= 7:1 against the lane, and the lane
    // darker than the enemy hull (CheckReadability). With Brightness 1.7 the
    // drawn tiles reach value p90 ~.49, luminance ~.20, chroma ~.23.
    const float FrostTileMaxValueP90 = 0.55f;
    const float FrostSkyMaxLuminance = 0.18f;
    const float FrostTileMaxLuminance = 0.24f;
    const float FrostTileMaxChroma = 0.26f;
    // The weather atlas is the cloud ceiling: drawn thick and bright on
    // purpose, to continue the planetfall's cloud deck (mean value ~.86).
    const float FrostCloudMaxLuminance = 0.80f;

    // VERDANT IS BRIGHTER TOO, AS PAINTED: its v3 jungle art (approved by
    // the user 2026-10-08: "new forest is great") is painted lit and lush,
    // value p90 ~.47 on every ground tile, and drawn as painted on the day
    // side (the night side v4 is drawn darker, VerdantTuning). It is held
    // to these limits AS DRAWN; the gameplay guard (enemy bodies 2.5:1,
    // brightest tone 7:1 against the rendered lane: CheckReadability and
    // VerdantBackdropTest) is the same as every world's.
    // Measured as drawn (2026-10-08): value p90 .40-.47, luminance .23-.32
    // (the "sky" tile is the deepest ground plane -- canopy far below, not
    // a night sky -- so it is as lit as the rest), chroma .13-.24.
    const float VerdantTileMaxValueP90 = 0.52f;
    const float VerdantSkyMaxLuminance = 0.34f;
    const float VerdantTileMaxLuminance = 0.34f;
    const float VerdantTileMaxChroma = 0.27f;
    const float VerdantCloudMaxLuminance = 0.80f;

    // EMBER IS DARK AND LAVA-LIT, AS PAINTED: its v3 forge world is painted
    // at value p90 ~.40-.47 (v4 ~.32-.40) with lava as the bright accent,
    // and drawn as painted (brightness 1: below Spec.BrightLift, so shots
    // keep the thin outline). Held to these limits AS DRAWN; the gameplay
    // guard (enemy bodies 2.5:1, brightest tone 7:1 against the rendered
    // lane: CheckReadability and EmberBackdropTest) is every world's.
    // 2026-11-28 r1: the PixelLab-repainted grounds (measured: value p90 .573 / .475 / .475 / .686, mean luminance .203 / .193 / .240 / .199, chroma
    // .147 / .125 / .142 / .231) carry more lit lava and rock texture than the old chunky paint, so the tile caps follow the art
    // (value p90 .45 -> .72, luminance .18 -> .26); the lava stays the brightest accent, soft-kneed under EmberTuning.ShotLine (.24, the 32 px
    // patches' p99 linear luminance: EmberBackdropTest.ShotLine), and the lane guard (CheckReadability, EmberBackdropTest) is every world's.
    // The sky tile (hidden under the opaque mid) is still the old painting.
    const float EmberTileMaxValueP90 = 0.72f;
    const float EmberSkyMaxLuminance = 0.16f;
    const float EmberTileMaxLuminance = 0.26f;
    const float EmberTileMaxChroma = 0.25f;
    // Ember enemy bodies read >= 2.0:1 (every other world 2.5:1) against the rendered lane, user decision 2026-10-27 ("the
    // Ember backdrops are all black, make them colourful"): the 2.5:1 rule forced a lane median luminance <= .011 and so
    // a near-black visible ground; at 2.0:1 it is <= .026, which lets the lava, rust and copper colour show. The brightest
    // tone must still read >= 7:1 and the lane p90 value stays under the enemy hull's.
    public const float EmberBodyContrastMin = 2.0f;
    const float EmberCloudMaxLuminance = 0.80f;

    // TIDE IS DARK, MINT-FOAMED AND LAMP-LIT, AS PAINTED: its v3 ocean world is painted at value
    // p90 ~.38-.47 (v4 ~.30-.40) with white-mint foam and lamps as the bright accent, and
    // drawn as painted (brightness 1: below Spec.BrightLift, so shots keep the thin outline;
    // a set that fails the lane guard is drawn darker by TideTuning.VariantBrightness).
    // Held to these limits AS DRAWN; the gameplay guard (enemy bodies 2.5:1, brightest tone
    // 7:1 against the rendered lane: CheckReadability and TideBackdropTest) is every world's.
    const float TideTileMaxValueP90 = 0.48f;
    const float TideSkyMaxLuminance = 0.17f;
    const float TideTileMaxLuminance = 0.20f;
    const float TideTileMaxChroma = 0.30f;
    const float TideCloudMaxLuminance = 0.80f;

    // DESERT IS DARK-BASED, BONE-GOLD AND DUSTY, AS PAINTED: its v3 dune world is painted at value
    // p90 ~.40-.49 (night ~.32-.42), pale sand crests on a dark base, drawn as painted
    // (brightness 1: below Spec.BrightLift, so shots keep the thin outline; a set that fails
    // the lane guard is drawn darker by DesertTuning.VariantBrightness). The gameplay guard
    // (enemy bodies 2.5:1, brightest tone 7:1 against the rendered lane: CheckReadability and
    // DesertBackdropTest) is every world's.
    //
    // ROUND 5 (2026-11): the owner approved four brighter, more colourful painted grounds (khaki dune sea, lilac salt mine with blue
    // brine and brown rails, rose dusk rock oasis with palms and solar panels, purple night craters with work fires) and said their
    // props keep natural colours, so Desert's tile caps are retuned to that art (measured: mean luminance .525 / .472 / .414 / .174,
    // value p90 .733 / .604 / .773 / .490, chroma .194 / .073 / .268 / .201) and no longer to the old muted dark base:
    //   value p90 .50 -> .80, tile luminance .31 -> .55 (chroma .30 unchanged). These are Desert-only; the sky layer (hidden under the
    //   opaque mid) is the same painting as the mid (the Codex backdrop thumbnails and the menus read the variant's sky texture), so its
    //   luminance cap rises .26 -> .55 with the tile's; the far layer (also hidden) is a .8 x copy. Enemy readability is NOT left to these caps:
    //   see DesertReadable (CheckReadability here, DesertBackdropTest.Brightness): the bright ground must still hold the enemies.
    const float DesertTileMaxValueP90 = 0.80f;
    const float DesertSkyMaxLuminance = 0.55f;
    const float DesertTileMaxLuminance = 0.55f;
    const float DesertTileMaxChroma = 0.30f;
    const float DesertCloudMaxLuminance = 0.80f;

    // STORM IS DARK SLATE WITH STORM-WHITE LIGHT, AS PAINTED (value p90 ~.40-.45, night ~.37): drawn as
    // painted (brightness 1: below Spec.BrightLift, so shots keep the thin outline).
    const float StormTileMaxValueP90 = 0.50f;
    const float StormSkyMaxLuminance = 0.26f;
    const float StormTileMaxLuminance = 0.31f;
    const float StormTileMaxChroma = 0.30f;
    const float StormCloudMaxLuminance = 0.80f;

    static bool Frost(BackdropCatalog.Spec spec) { return spec.world == "Frost"; }
    static bool Ember(BackdropCatalog.Spec spec) { return spec.world == "Ember"; }
    static bool Verdant(BackdropCatalog.Spec spec) { return spec.world == "Verdant"; }
    // the worlds measured as drawn, with their own v3 atlases
    static bool Tide(BackdropCatalog.Spec spec) { return spec.world == "Tide"; }
    static bool Desert(BackdropCatalog.Spec spec) { return spec.world == "Desert"; }
    static bool Storm(BackdropCatalog.Spec spec) { return spec.world == "Storm"; }
    static bool V3(BackdropCatalog.Spec spec) { return Frost(spec) || Verdant(spec) || Ember(spec) || Tide(spec) || Desert(spec) || Storm(spec); }
    static float ValueCap(BackdropCatalog.Spec spec) { return Frost(spec) ? FrostTileMaxValueP90 : Verdant(spec) ? VerdantTileMaxValueP90 : Ember(spec) ? EmberTileMaxValueP90 : Tide(spec) ? TideTileMaxValueP90 : Desert(spec) ? DesertTileMaxValueP90 : Storm(spec) ? StormTileMaxValueP90 : TileMaxValueP90; }
    static float ChromaCap(BackdropCatalog.Spec spec) { return Frost(spec) ? FrostTileMaxChroma : Verdant(spec) ? VerdantTileMaxChroma : Ember(spec) ? EmberTileMaxChroma : Tide(spec) ? TideTileMaxChroma : Desert(spec) ? DesertTileMaxChroma : Storm(spec) ? StormTileMaxChroma : TileMaxChroma; }
    static float SkyLumCap(BackdropCatalog.Spec spec) { return Frost(spec) ? FrostSkyMaxLuminance : Verdant(spec) ? VerdantSkyMaxLuminance : Ember(spec) ? EmberSkyMaxLuminance : Tide(spec) ? TideSkyMaxLuminance : Desert(spec) ? DesertSkyMaxLuminance : Storm(spec) ? StormSkyMaxLuminance : SkyMaxLuminance; }
    static float TileLumCap(BackdropCatalog.Spec spec) { return Frost(spec) ? FrostTileMaxLuminance : Verdant(spec) ? VerdantTileMaxLuminance : Ember(spec) ? EmberTileMaxLuminance : Tide(spec) ? TideTileMaxLuminance : Desert(spec) ? DesertTileMaxLuminance : Storm(spec) ? StormTileMaxLuminance : TileMaxLuminance; }

    // A tile layer's pixels as drawn (BackdropGrade; the art itself when the
    // layer is not lifted).
    static Color[] AsDrawn(BackdropCatalog.Spec spec, BackdropCatalog.Layer layer, Color[] px, int variant = 0)
    {
        float lift = BackdropGrade.Lift(spec, layer, variant);
        return BackdropGrade.Apply(px, lift, BackdropGrade.Saturation(spec, lift));
    }

    // A Frost atlas's pixels as drawn: the strongest lift any of its users
    // draws it with (the weather at the cloud ceiling's thickening).
    static Color[] FrostAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, satScale = 1f;
        if (atlas == "landmarks" || atlas == "sites") lift = BackdropGrade.Lift(spec, spec.Find("landmarks"));
        else if (atlas == FrostPropsTuning.Atlas || atlas == FrostPropsTuning.ScarAtlas) lift = BackdropGrade.Lift(spec, spec.Find(FrostPropsTuning.Layer));
        else if (atlas.StartsWith("decal_", System.StringComparison.Ordinal)) lift = BackdropGrade.Lift(spec, spec.Find("mid"));     // a designed site's decal is ground (FrostSites.cs)
        else if (atlas == "aurora") lift = BackdropGrade.Lift(spec, spec.Find("aurora"));
        else if (FrostAmbientCatalog.Lifted(atlas)) lift = BackdropGrade.Lift(spec, FrostTuning.PlumeShare);
        else if (atlas == "weather")
        {
            lift = BackdropGrade.Lift(spec, spec.Find("ceiling"));
            alphaLift = FrostTuning.CeilingThicken;
            satScale = FrostTuning.CeilingSaturation;
        }
        return BackdropGrade.Apply(px, lift, BackdropGrade.Saturation(spec, lift) * satScale, alphaLift);
    }

    // A Verdant atlas as drawn: the ground pieces at the ground's lift, the
    // weather at the cloud ceiling's thickening.
    static Color[] VerdantAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, sat = 1f;
        if (atlas == "sites" || atlas == "fires") lift = BackdropGrade.Lift(spec, spec.Find("ground"), 1);
        else if (atlas == "smoke" || atlas == "firesmoke") lift = VerdantTuning.PlumeLift;
        else if (atlas == "weather") { alphaLift = VerdantTuning.CeilingThicken; lift = VerdantTuning.CeilingLift; sat = VerdantTuning.CeilingSaturation; }
        return BackdropGrade.Apply(px, lift, sat, alphaLift);
    }

    // An Ember atlas as drawn: pieces and loops as painted (brightness 1, no
    // lifted smoke), the weather at the cloud ceiling's thickening and warming.
    static Color[] EmberAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, sat = 1f;
        if (atlas == "landmarks" || atlas == "sites" || atlas == "pipes" || atlas == "fires") lift = BackdropGrade.Lift(spec, spec.Find("ground"), 1);
        else if (atlas == "weather") { alphaLift = EmberTuning.CeilingThicken; lift = EmberTuning.CeilingLift; sat = EmberTuning.CeilingSaturation; }
        return BackdropGrade.Apply(px, lift, sat, alphaLift);
    }

    // A Tide atlas as drawn: pieces and loops as painted, the weather at the cloud
    // ceiling's thickening, lift and tint toward the planetfall's teal deck.
    static Color[] TideAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, sat = 1f;
        if (atlas == "landmarks" || atlas == "sites" || atlas == "pipes" || atlas == "fires" || atlas == TidePropsTuning.Atlas) lift = BackdropGrade.Lift(spec, spec.Find("ground"), 1);
        else if (atlas == "weather") { alphaLift = TideTuning.CeilingThicken; lift = TideTuning.CeilingLift; sat = TideTuning.CeilingSaturation; }
        return BackdropGrade.Apply(px, lift, sat, alphaLift);
    }

    // A Desert atlas as drawn: pieces and loops as painted, the weather at the cloud ceiling's
    // thickening, lift and tint toward the planetfall's dust deck.
    static Color[] DesertAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, sat = 1f;
        if (atlas == "sites" || atlas == DesertPropsTuning.Atlas) lift = BackdropGrade.Lift(spec, spec.Find("ground"), 1);
        else if (atlas == "weather") { alphaLift = DesertTuning.CeilingThicken; lift = DesertTuning.CeilingLift; sat = DesertTuning.CeilingSaturation; }
        return BackdropGrade.Apply(px, lift, sat, alphaLift);
    }

    // A Storm atlas as drawn: pieces and lightning as painted, the weather at the cloud ceiling's thickening.
    static Color[] StormAtlasAsDrawn(BackdropCatalog.Spec spec, string atlas, Color[] px)
    {
        float lift = 1f, alphaLift = 1f, sat = 1f;
        if (atlas == "landmarks" || atlas == "sites" || atlas == StormPropsTuning.Atlas) lift = BackdropGrade.Lift(spec, spec.Find("ground"), 1);
        else if (atlas == StormPropsTuning.AloftAtlas) lift = BackdropGrade.Lift(spec, spec.Find(StormPropsTuning.AloftLayer), 1);
        else if (atlas == "weather") alphaLift = StormTuning.CeilingThicken;
        return BackdropGrade.Apply(px, lift, sat, alphaLift);
    }

    static float DesertDrawAlpha(string atlas)
    {
        float a = 0f;
        foreach (var l in DesertAmbientCatalog.Table.loops) if (l.atlas == atlas) a = Mathf.Max(a, l.alpha * DesertTuning.NightLightBoost);
        return a > 0f ? a : 1f;
    }

    static float TideDrawAlpha(string atlas)
    {
        float a = 0f;
        foreach (var l in TideAmbientCatalog.Table.loops) if (l.atlas == atlas) a = Mathf.Max(a, l.alpha * TideTuning.NightLightBoost);
        return a > 0f ? a : 1f;
    }

    static float EmberDrawAlpha(string atlas)
    {
        float a = 0f;
        foreach (var l in EmberAmbientCatalog.Table.loops) if (l.atlas == atlas) a = Mathf.Max(a, l.alpha * EmberTuning.NightLightBoost);
        return a > 0f ? a : 1f;
    }

    static float VerdantDrawAlpha(string atlas)
    {
        float a = 0f;
        foreach (var l in VerdantAmbientCatalog.Table.loops) if (l.atlas == atlas) a = Mathf.Max(a, l.alpha * VerdantTuning.NightLightBoost);
        return a > 0f ? a : 1f;
    }

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[WB] PASS  " : "[WB] FAIL  ") + what);
        if (!ok) failures++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    static readonly Dictionary<string, string[]> RequiredSprites = new Dictionary<string, string[]>
    {
        // (the station / ring station cells retired 2026-11-28 with the drifting stations: Space's story sites, SpaceSitesTest)
        { "Space", new[] { "giant_00", "giant_05", "rocky_00", "rocky_03",
                           "mini_rocky_00", "galaxy0", "galaxy1", "wisp0", "wisp1",
                           "moon", "star", "dot", "streak" } },
        // Frost's, Verdant's and Ember's v3 backdrops have no fx / anim atlases: their own atlases.
    };

    // Frost's shared atlases and the drawings the director relies on.
    static readonly Dictionary<string, string[]> FrostAtlases = new Dictionary<string, string[]>
    {
        { "landmarks", new[] { "rig_00", "rig_01", "platform_00", "platform_01", "platform_02", "refinery_00", "refinery_01",
                               "relay_00", "relay_01", "causeway_00", "icebreaker_00", "icebreaker_01", "cliff_00",
                               "cliff_01", "derrick_00", "convoy_00" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "mist_00", "blizzard_00", "blizzard_02",
                             "snow_00", "snow_01" } },
        { "sites", new[] { "hangar_closed", "hangar_open", "rigbay_closed", "rigbay_open", "padring_idle", "padring_active",
                           "crawlerbay_closed", "crawlerbay_open", "hatch_closed", "hatch_open", "lights_off", "lights_on" } },
        { "smoke", new[] { "smoke_a_00", "smoke_a_07", "smoke_b_00" } },
        { "steam", new[] { "steam_vent_00", "geyser_07" } },
        { "fire_lights", new[] { "flare_00", "searchlight_07" } },
        { "beacons", new[] { "beacon_magenta_03", "beacon_cyan_00", "strobe_white_00", "window_lights_03" } },
        { "aurora", new[] { "aurora_00", "aurora_15" } },
        { "props", new[] { "whale_00", "whale_07", "orca_00", "orca_07", "station_00", "station_07", "lab_00", "lab_07",
                           "icebreaker_00", "icebreaker_07", "plane_00", "plane_07", "snowcat_0_00", "snowcat_3_07", "radar_0_00",
                           "fishcamp_2_00", "flares_1_07", "tanker_0_00", "bears_3_07", "narwhal_0_00", "sonde_2_07", "seals_00",
                           "heli_0_00", "heli_3_07", "starship_0_00", "starship_3_07" } },
        { FrostPropsTuning.ScarAtlas, FrostPropsTuning.ScarCells },     // the starship's crash-scar decals
    };

    // Verdant's shared atlases and the drawings the director relies on.
    static readonly Dictionary<string, string[]> VerdantAtlases = new Dictionary<string, string[]>
    {
        { "fires", VerdantPieces("fires") },
        { "sites", new[] { "roothangar_closed", "roothangar_open", "riverbay_closed", "riverbay_open", "podpad_idle", "podpad_active",
                           "towerbay_closed", "towerbay_open", "hatch_closed", "hatch_open", "lights_off", "lights_on" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "mist_00", "pollen_00", "smokepall_00", "spore_00" } },
        { "smoke", new[] { "smoke_a_00", "smoke_a_07", "smoke_b_07" } },
        { "wildfire", new[] { "flame_front_00", "flame_patch_07" } },
        { "firesmoke", new[] { "wildsmoke_a_00", "wildsmoke_b_07" } },
        { "leaks", new[] { "steam_vent_00", "leak_sap_03", "ember_rain_00", "spore_burst_03" } },
        { "lights", new[] { "beacon_lime_00", "beacon_magenta_03", "window_lights_00", "strobe_white_00", "fireflies_03" } },
    };

    // Ember's shared atlases and the drawings the director relies on.
    static readonly Dictionary<string, string[]> EmberAtlases = new Dictionary<string, string[]>
    {
        { "fires", EmberPieces("fires") },
        { "sites", new[] { "foundryhangar_closed", "foundryhangar_open", "magmabay_closed", "magmabay_open", "slagpad_idle", "slagpad_active",
                           "furnacebay_closed", "furnacebay_open", "hatch_closed", "hatch_open", "lights_off", "lights_on" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "mist_00", "ashgust_00", "ashgust_02", "smokepall_00", "smokepall_01", "embers_00" } },
        { "smoke", new[] { "smoke_a_00", "smoke_a_07", "smoke_b_07" } },
        { "lavafire", new[] { "flare_00", "flare_07", "fountain_00", "fountain_07" } },
        { "eruption", new[] { "eruptsmoke_a_00", "eruptsmoke_a_07", "eruptsmoke_b_00", "eruptsmoke_b_07" } },
        { "leaks", new[] { "steam_vent_00", "pipe_drip_03", "ember_rain_00", "lava_bubble_03" } },
        { "lights", new[] { "beacon_amber_00", "beacon_amber_03", "beacon_magenta_03", "strobe_white_00" } },
    };

    // Tide's shared atlases and the drawings the director relies on (run C's loop
    // sheets are optional until they land: TideAmbientCatalog.Missing lists them).
    static readonly Dictionary<string, string[]> TideAtlases = new Dictionary<string, string[]>
    {
        { "landmarks", TidePieces("landmarks") },
        { "pipes", TidePieces("pipes") },
        { "fires", TidePieces("fires") },
        { "sites", new[] { "trench_hatch_closed", "trench_hatch_open", "rig_bay_closed", "rig_bay_open", "reef_dock_closed", "reef_dock_open",
                           "vent_stack_closed", "vent_stack_open", "wreck_bay_closed", "wreck_bay_open", "lights_off", "lights_on" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "cloud_wisp_03", "mist_00", "mist_02", "gust_00", "gust_02", "pall_00", "rain_00" } },
    };

    // Storm's atlases and the drawings the director relies on.
    static readonly Dictionary<string, string[]> StormAtlases = new Dictionary<string, string[]>
    {
        { "landmarks", StormTuning.AllPieces() },
        { "sites", new[] { "skyhook_dock_closed", "skyhook_dock_open", "refinery_pad_closed", "refinery_pad_open", "balloon_hangar_closed", "balloon_hangar_open",
                           "gantry_hatch_closed", "gantry_hatch_open", "cloud_bay_closed", "cloud_bay_open", "lights_off", "lights_on" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "cloud_wisp_02", "mist_00", "mist_01", "gust_00", "gust_01", "pall_00", "rain_00", "rain_03" } },
        { "lightning", new[] { "bolt_00", "bolt_05", "strike_00", "strike_01", "flash_00", "flash_01", "arc_00", "debris_00", "debris_04" } },
        // the living props (StormProps.cs): first and last cell of a livery of every kind
        { StormPropsTuning.Atlas, new[] { "refinery_0_00", "refinery_3_07", "mast_0_00", "mast_3_07", "wreck_0_00", "wreck_3_07", "vortex_0_00", "vortex_2_07", "cell_0_00", "cell_2_07",
                                              "gunship_0_00", "gunship_3_07", "tug_0_00", "tug_3_07", "rods_0_00", "rods_3_07", "buoys_0_00", "buoys_3_07", "skimmer_0_00", "skimmer_3_07" } },
        { StormPropsTuning.AloftAtlas, new[] { "aerostat_0_00", "aerostat_3_07", "convoy_0_00", "convoy_2_07", "jelly_0_00", "jelly_6_07", "rays_0_00", "rays_3_07" } },
    };

    // Desert's shared atlases and the drawings the director relies on (the r1 living props live per ground set, v<n>/props:
    // DesertPropsTest; the round-1 landmarks, pipes and features retired 2026-11-28; the loop sheets and the worms are checked by name below).
    static readonly Dictionary<string, string[]> DesertAtlases = new Dictionary<string, string[]>
    {
        { "sites", new[] { "worm_burrow_closed", "worm_burrow_open", "crawler_bay_closed", "crawler_bay_open", "glass_pad_closed", "glass_pad_open",
                           "buried_silo_closed", "buried_silo_open", "ruin_dock_closed", "ruin_dock_open" } },
        { "weather", new[] { "cloud_bank_00", "cloud_bank_03", "cloud_wisp_00", "cloud_wisp_03", "mist_00", "mist_02", "gust_00", "gust_01", "pall_00", "pall_01", "particle_00" } },
        { "worm", new[] { "worm_s_ridge_00", "worm_s_emerge_01", "worm_s_arc_00", "worm_s_dive_00", "worm_s_spray_00", "worm_m_ridge_00", "worm_m_emerge_01", "worm_m_arc_00", "worm_m_dive_00", "worm_m_spray_00" } },
        { "worm_giant", new[] { "worm_l_ridge_00", "worm_l_emerge_01", "worm_l_arc_00", "worm_l_dive_00", "worm_l_spray_00" } },
    };

    // Every drawing of a Tide piece atlas the director names.
    static string[] TidePieces(string atlas)
    {
        var names = new List<string>();
        foreach (var group in new[] { TideTuning.Rigs, TideTuning.Neighbours, TideTuning.Fronts, TideTuning.Satellites,
                                      TideTuning.Vessels, TideTuning.Banks, TideTuning.Lone, TideTuning.HorizontalPipes })
            foreach (string n in group)
            {
                bool pipe = n.StartsWith("pipe") || n.StartsWith("manifold") || n == "pumphouse_00";
                bool fire = n.StartsWith("whirlpool") || n.StartsWith("oil_slick") || n.StartsWith("reef_head") || n.StartsWith("wreck_hull") ||
                            n.StartsWith("bubbling_vent") || n.StartsWith("flare_stack") || n.StartsWith("plankton") || n.StartsWith("salvage_crawler");
                string a = pipe ? "pipes" : fire ? "fires" : "landmarks";
                if (a == atlas && !names.Contains(n)) names.Add(n);
            }
        return names.ToArray();
    }

    // Every drawing of an Ember piece atlas the director names (the eruptions: the round-1 landmarks and pipes retired 2026-11-28).
    static string[] EmberPieces(string atlas)
    {
        var names = new List<string>();
        foreach (var group in new[] { EmberTuning.Fronts, EmberTuning.Satellites, EmberTuning.Pools })
            foreach (string n in group)
                if (atlas == "fires" && !names.Contains(n)) names.Add(n);
        return names.ToArray();
    }

    // Every drawing of a Verdant piece atlas the director names (the wildfires: the round-1 landmarks and pipes retired 2026-11-28).
    static string[] VerdantPieces(string atlas)
    {
        var names = new List<string>();
        foreach (var group in new[] { VerdantTuning.Fronts, VerdantTuning.Satellites })
            foreach (string n in group)
                if (atlas == "fires" && !names.Contains(n)) names.Add(n);
        return names.ToArray();
    }

    static string ArtDir(string world) { return "Assets/Art/Backgrounds/Resources/" + BackdropCatalog.Folder(world); }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            // A tile can gain its importer rule after the image was first
            // dropped in; force one normal import so that rule takes effect.
            // A tile can gain its importer rule after the image was first
            // dropped in (Frost's / Verdant's / Ember's v3 sheets): reimport those.
            foreach (string world in new[] { "Frost", "Verdant", "Ember", "Tide", "Desert", "Storm" })
            foreach (string png in Directory.GetFiles(ArtDir(world), "*.png", SearchOption.AllDirectories))
            {
                var imp = AssetImporter.GetAtPath(png.Replace('\\', '/')) as TextureImporter;
                if (imp != null && imp.mipmapEnabled) AssetDatabase.ImportAsset(png.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
            }
            CheckCatalog();
            CheckArt();
            CheckSpaceAtlas();
            CheckSpaceTiers();
            CheckVerdantPalette();
            CheckEmberPalette();
            CheckTidePalette();
            CheckDesertPalette();
            CheckReadability();
            CheckWalls();
            CheckSpaceRailMaterials();
            CheckRailBrightness();
            CheckRuntime();
            CheckSpaceDiscs();
            CheckSpaceMotion();
            CheckSpaceLuna();
        }
        finally
        {
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
        }
        Debug.Log("[WB] failures: " + failures);
        return failures;
    }

    // Every world resolves to its own complete set; rates rise far -> near.
    static void CheckCatalog()
    {
        for (int w = 0; w < WorldManager.LiveWorldCount; w++)   // Tide has its own backdrop now, whatever its release switch says
        {
            var theme = WorldManager.Worlds[w];
            var spec = BackdropCatalog.For(theme.displayName);
            Check(theme.displayName + " has its own backdrop spec", spec.world == theme.displayName);
            // Space carries two runs of body tiers (planets, structures).
            // Space carries two runs of body tiers (planets, structures);
            // Frost its weather at several depths.
            // Storm (2026-11-28) 15: its own aloft layer (StormProps.cs: the props seen closer than the ground) between the vapour
            // strip and the lightning; still far under gameplay (BaseOrder -500 + 14 x 10 = -360).
            int maxLayers = spec.world == "Storm" ? 15 : spec.world == "Space" || V3(spec) ? 14 : 10;
            Check(theme.displayName + " has 4-" + maxLayers + " depth layers (" + spec.layers.Length + ")",
                  spec.layers.Length >= 4 && spec.layers.Length <= maxLayers);

            // A layer PINNED to the ground tile before it (Layer.pinTo:
            // Verdant's ground pieces on the mid tile) shares its rate.
            bool increasing = true;
            float prevRate = float.MinValue;
            for (int i = 0; i < spec.layers.Length; i++)
            {
                var l = spec.layers[i];
                if (!string.IsNullOrEmpty(l.pinTo))
                {
                    if (!spec.Has(l.pinTo) || spec.Rate(l.pinTo) != l.rate) increasing = false;   // must share its host's exact rate
                    continue;
                }
                if (!(l.rate > prevRate)) increasing = false;
                prevRate = l.rate;
            }
            Check(theme.displayName + " parallax rates strictly increase far -> near (pinned layers share their host's)", increasing);
            Check(theme.displayName + " far layer is an opaque sky tile",
                  spec.layers[0].kind == BackdropCatalog.Kind.Tile && spec.layers[0].name == "sky");
            if (spec.world != "Space") CheckDepthModel(spec);

            string folder = BackdropCatalog.Folder(spec.world);
            int sets = Mathf.Max(1, spec.variantSets);
            for (int v = 1; v <= sets; v++)
            {
                string tiles = spec.variantSets > 0 ? BackdropCatalog.TileFolder(spec.world, v) : folder;
                foreach (var l in spec.layers)
                {
                    if (l.kind == BackdropCatalog.Kind.Pieces) continue;
                    string texture = spec.world == "Space" && l.name == "sky"
                        ? SpaceSkySelection.Texture : l.texture;
                    Check(spec.world + "/" + (spec.variantSets > 0 ? "v" + v + "/" : "") + texture + " tile sprite resolves",
                          Resources.Load<Sprite>(tiles + texture) != null);
                }
            }
            if (V3(spec))
            {
                foreach (var kv in Frost(spec) ? FrostAtlases : Ember(spec) ? EmberAtlases : Tide(spec) ? TideAtlases : Desert(spec) ? DesertAtlases : Storm(spec) ? StormAtlases : VerdantAtlases)
                {
                    var atlas = new BackdropAtlas(Resources.Load<Texture2D>(folder + kv.Key), Resources.Load<TextAsset>(folder + kv.Key));
                    Check(spec.world + " atlas " + kv.Key + " resolves (" + atlas.Count + " sprites)", atlas.Count >= kv.Value.Length);
                    foreach (string n in kv.Value) Check(spec.world + " " + kv.Key + " sprite " + n + " present", atlas.Has(n));
                    atlas.Destroy();
                }
                continue;
            }
            if (spec.world == "Space")
            {
                for (int i = 1; i <= SpaceSkySelection.VariantCount; i++)
                {
                    string name = "sky_0" + i;
                    var sky = Resources.Load<Sprite>(folder + name);
                    Check("Space " + name + " is a crisp high-resolution sky",
                          sky != null && sky.texture.width >= 887 && sky.texture.height >= 1774 &&
                          sky.texture.filterMode == FilterMode.Point &&
                          sky.texture.wrapModeV == TextureWrapMode.Repeat);
                }
            }
            foreach (string atlas in new[] { BackdropCatalog.AtlasFx, BackdropCatalog.AtlasAnim })
            {
                Check(spec.world + "/" + atlas + " atlas texture resolves", Resources.Load<Texture2D>(folder + atlas) != null);
                Check(spec.world + "/" + atlas + " manifest resolves", Resources.Load<TextAsset>(folder + atlas) != null);
            }

            var fx = new BackdropAtlas(Resources.Load<Texture2D>(folder + "fx"), Resources.Load<TextAsset>(folder + "fx"));
            var anim = new BackdropAtlas(Resources.Load<Texture2D>(folder + "anim"), Resources.Load<TextAsset>(folder + "anim"));
            foreach (string s in RequiredSprites[spec.world])
                Check(spec.world + " sprite " + s + " present", fx.Has(s) || anim.Has(s));
            fx.Destroy();
            anim.Destroy();
        }
    }

    // The ship flies at atmosphere level: ground and landmarks are far below
    // on slow parallax, only atmospheric layers (air, clouds, particles) may
    // move fast, and at least one cloud/haze layer sits between ground and ship.
    static void CheckDepthModel(BackdropCatalog.Spec spec)
    {
        float maxGround = 0f;
        bool groundFar = true, nearAtmospheric = true;
        foreach (var l in spec.layers)
        {
            bool ground = l.role == BackdropCatalog.Role.Ground || l.role == BackdropCatalog.Role.Landmark;
            if (ground)
            {
                maxGround = Mathf.Max(maxGround, l.rate);
                if (l.rate > BackdropCatalog.MaxGroundRate) groundFar = false;
            }
            else if (l.rate > BackdropCatalog.MaxGroundRate &&
                     l.role != BackdropCatalog.Role.Atmosphere && l.role != BackdropCatalog.Role.Cloud)
                nearAtmospheric = false;
        }
        Check(spec.world + " ground and landmark layers use far parallax (<= " + BackdropCatalog.MaxGroundRate + ")",
              groundFar);
        Check(spec.world + " near layers are atmospheric only", nearAtmospheric);
        bool cloudBetween = false;
        foreach (var l in spec.layers)
            if (l.role == BackdropCatalog.Role.Cloud && l.rate > maxGround && l.rate < 1f) cloudBetween = true;
        Check(spec.world + " has a cloud/haze layer between the ground and the ship", cloudBetween);
        bool hasLandmark = false;
        foreach (var l in spec.layers) if (l.role == BackdropCatalog.Role.Landmark) hasLandmark = true;
        Check(spec.world + " has landmark set pieces", hasLandmark);
    }

    static float largestLandmark;

    static bool LandmarksSmall(WorldBackdrop wb)
    {
        var pd = wb.Current.Director as PlanetDirector;
        if (pd == null) return true;
        bool ok = true;
        foreach (var pool in pd.Landmarks)
            foreach (var p in pool.items)
            {
                if (!p.active) continue;
                Vector3 size = p.sr.bounds.size;
                float m = Mathf.Max(size.x, size.y);
                largestLandmark = Mathf.Max(largestLandmark, m);
                if (m > BackdropCatalog.MaxLandmarkSize * 1.15f) ok = false;   // height may exceed width a little
                if (p.rate > BackdropCatalog.MaxGroundRate) ok = false;
            }
        return ok;
    }

    // ------------------------------------------------------------- walls --

    // Every world flies between its reinforced rail (the old flat
    // wallLeft / wallRight planet walls are deleted). Validate the art that
    // WorldPainter actually binds at runtime.
    static void CheckWalls()
    {
        for (int wi = 0; wi < WorldManager.LiveWorldCount; wi++)
        {
            string world = WorldManager.Worlds[wi].displayName;
            bool rail = WorldPainter.RailTextureName(world) != null;
            Check(world + " has a reinforced rail", rail);
            if (rail) failures += WorldRailTest.CheckArt(WorldManager.Worlds[wi]);
        }
        foreach (string world in new[] { "Frost", "Verdant", "Ember", "Tide", "Desert", "Storm" })
            foreach (string name in new[] { "wallLeft", "wallRight" })
                Check("the legacy " + world + " " + name + " wall stays deleted",
                      !File.Exists("Assets/Art/Resources/Worlds/" + world + "/" + name + ".png") &&
                      Resources.Load<Texture2D>("Worlds/" + world + "/" + name) == null);
    }

    // The rails are scene quads (leftPipe / rightPipe) that WorldPainter
    // dresses per world with a reinforced rail texture: a band of art inside
    // a wider canvas with transparent margins, mirrored for the right wall.
    // For the rail to show, in colour, three things have to hold:
    //   - the wall shader is alpha-blended and unlit (Pause/WorldRailRepeat).
    //     The built-in opaque Mobile/(Bumped) Diffuse the scene materials
    //     once used draws the transparent margins as the black they are
    //     stored as; the material assets use the rail shader too, so a wall
    //     nothing has painted yet is never opaque;
    //   - the art is inside the camera's view (CameraFit.GameplayHalfWidth)
    //     and outside the ship's reach;
    //   - its texels are square (RailFit.RefreshTextureTiling), whatever the
    //     screen's height.
    static void CheckSpaceRailMaterials()
    {
        bool shaders = true;
        foreach (string name in new[] { "left_1", "right_7" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Walls/" + name + ".mat");
            if (m == null || m.shader == null || m.shader.name != "Pause/WorldRailRepeat" || m.renderQueue < 3000 ||
                !m.HasProperty("_Color") || m.color != Color.white)
                shaders = false;
        }
        Check("Wall material assets use the unlit alpha-blended Pause/WorldRailRepeat shader, untinted", shaders);

        const float ShipReach = 2.4f;
        EditorSceneLoader.Open("gameS1", UnityEditor.SceneManagement.OpenSceneMode.Single);
        var cam = Camera.main;
        var walls = new[] { GameObject.Find("leftPipe"), GameObject.Find("rightPipe") };
        Check("gameS1 has both rail quads and a camera", cam != null && walls[0] != null && walls[1] != null);
        if (cam == null || walls[0] == null || walls[1] == null) return;

        float refInner = -1f, refOuter = -1f;
        foreach (float aspect in new[] { 9f / 21f, 3f / 4f })
        {
            float ortho = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, Mathf.RoundToInt(1000 * aspect), 1000);
            float halfW = ortho * aspect;
            foreach (var theme in WorldManager.Worlds)
            {
                string railName = WorldPainter.RailTextureName(theme.displayName);
                if (railName == null) continue;
                string folder = WorldPainter.RailArtWorld(theme.displayName) != theme.displayName ? WorldPainter.RailArtWorld(theme.displayName)   // (Desert flies Storm's rail)
                    : string.IsNullOrEmpty(theme.resourceFolder) ? theme.displayName : theme.resourceFolder;

                // Columns of the PNG that hold visible art (not transparent,
                // not the black matte the shader cuts).
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(File.ReadAllBytes("Assets/Art/Resources/Worlds/" + folder + "/" + railName + ".png"));
                var px = src.GetPixels32();
                int tw = src.width, th = src.height, first = -1, last = -1, lastAny = -1;
                for (int x = 0; x < tw; x++)
                {
                    int solid = 0;
                    for (int y = 0; y < th; y += 3)
                    {
                        Color32 c = px[y * tw + x];
                        if (c.a > 127 && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 8) solid++;
                    }
                    if (solid * 3 >= th / 50 && x > lastAny) lastAny = x;   // any art at all (2% of the column)
                    if (solid * 3 < th / 2) continue;       // at least half the column is rail
                    if (first < 0) first = x;
                    last = x;
                }
                Object.DestroyImmediate(src);

                WorldPainter.Apply(theme);
                bool ok = true, squareOk = true;
                float inner = 0f, outer = 0f, tip = 0f;
                for (int side = 0; side < 2; side++)
                {
                    var wall = walls[side];
                    var sc = wall.transform.localScale;
                    sc.y = ortho * 2f * 1.085f;             // what RailFit sets for this screen
                    wall.transform.localScale = sc;
                    RailFit.RefreshTextureTiling(wall);
                    var mat = wall.GetComponent<Renderer>().sharedMaterial;
                    bool mirrored = mat.mainTextureScale.x < 0f;
                    if (mat.shader.name != "Pause/WorldRailRepeat" || mat.renderQueue < 3000 || mat.mainTexture == null ||
                        mat.mainTexture.name != railName || mat.color != WorldPainter.RailTint(theme) || mirrored != (side == 1))
                        ok = false;
                    // World x of the art's two edges on this wall. The left
                    // wall shows the texture as drawn (gameplay edge = the
                    // art's right side), the right wall its mirror image.
                    float w = Mathf.Abs(wall.transform.lossyScale.x), cx = Mathf.Abs(wall.transform.position.x);
                    float quadOuter = cx + w * 0.5f;
                    float artInner = quadOuter - (last + 1) / (float)tw * w;
                    if (side == 0) tip = quadOuter - (lastAny + 1) / (float)tw * w;
                    float artOuter = quadOuter - first / (float)tw * w;
                    if (side == 0) { inner = artInner; outer = artOuter; }
                    else if (Mathf.Abs(artInner - inner) > 0.01f || Mathf.Abs(artOuter - outer) > 0.01f) ok = false;
                    // Square texels: one texture repeat is as tall as its shape says.
                    float overlap = mat.HasProperty("_Overlap") ? mat.GetFloat("_Overlap") : 0f;
                    float tile = Mathf.Abs(wall.transform.lossyScale.y) / mat.mainTextureScale.y / (1f - overlap);
                    if (Mathf.Abs(tile / (w * th / tw) - 1f) > 0.01f) squareOk = false;
                }
                string tag = theme.displayName + " rail (aspect " + aspect.ToString("F2") + ")";
                Check(tag + " is drawn by the rail shader with its own texture, mirrored on the right wall", ok);
                Check(tag + " art spans |x| " + inner.ToString("F3") + " .. " + outer.ToString("F3") + ": outside the ship's reach (" +
                      ShipReach + "), inside the view (" + halfW.ToString("F2") + ")",
                      inner > ShipReach && outer <= halfW + 0.02f && outer > inner + 0.5f);
                Check(tag + " texels are square", squareOk);
                // The rail edge gameplay measures (boss shots, and whatever
                // else reads BossRails) is the drawn rail's innermost reach:
                // not the padded quad's face, which is well inside the lane,
                // and not the authored fallback that face used to trigger.
                BossRails.Measure();
                float quadFace = Mathf.Abs(walls[0].transform.position.x) - Mathf.Abs(walls[0].transform.lossyScale.x) * 0.5f;
                Check(tag + " BossRails.InnerEdge " + BossRails.InnerEdge.ToString("F3") + " is the drawn rail's innermost art (" +
                      tip.ToString("F3") + " measured from the PNG; solid body from " + inner.ToString("F3") +
                      "), not the padded quad's face (" + quadFace.ToString("F3") + ")",
                      Mathf.Abs(BossRails.InnerEdge - tip) < 0.03f && BossRails.InnerEdge > ShipReach &&
                      BossRails.InnerEdge <= inner + 0.005f);
                BossRails.Reset();
                if (refInner < 0f) { refInner = inner; refOuter = outer; }
                Check(tag + " frames the same lane as the other worlds (inner " + inner.ToString("F3") + " vs " +
                      refInner.ToString("F3") + ", outer " + outer.ToString("F3") + " vs " + refOuter.ToString("F3") + ")",
                      Mathf.Abs(inner - refInner) < 0.05f && Mathf.Abs(outer - refOuter) < 0.05f);
            }
        }
    }

    // Frost's rails are dimmed (WorldPainter.RailBrightness) so they recede
    // behind the lane: rendered alone through the game camera, their light
    // is 50..70% of the undimmed rail's, and every other world draws its
    // rail as painted (rgb); every world's rail alpha is x WorldPainter.RailOpacity. Run after CheckSpaceRailMaterials (gameS1 open).
    static void CheckRailBrightness()
    {
        var cam = Camera.main;
        var walls = new[] { GameObject.Find("leftPipe"), GameObject.Find("rightPipe") };
        if (cam == null || walls[0] == null || walls[1] == null) { Check("rail brightness: gameS1 has its rails and camera", false); return; }
        var hidden = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.enabled && r.gameObject != walls[0] && r.gameObject != walls[1]) { r.enabled = false; hidden.Add(r); }
        float saved = WorldPainter.FrostRailBrightness;
        var flags = cam.clearFlags; var bg = cam.backgroundColor;
        float size = cam.orthographicSize, aspect = cam.aspect;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.aspect = 9f / 21f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 900, 2100);
        try
        {
            foreach (var theme in WorldManager.Worlds)
            {
                if (WorldPainter.RailTextureName(theme.displayName) == null) continue;
                WorldPainter.FrostRailBrightness = 1f;
                WorldPainter.Apply(theme);
                float before = RenderedValue(cam);
                WorldPainter.FrostRailBrightness = saved;
                WorldPainter.Apply(theme);
                float after = RenderedValue(cam);
                float ratio = after / Mathf.Max(1e-4f, before);
                Debug.Log("[WB] rail light " + theme.displayName + ": painted " + before.ToString("F0") + ", drawn " + after.ToString("F0"));
                var mat = walls[0].GetComponent<Renderer>().sharedMaterial;
                if (theme.displayName == "Frost")
                    Check("Frost rails render at its rail dial (" + (ratio * 100f).ToString("F0") + "% of the painted rail, dial " +
                          (saved * 100f).ToString("F0") + "%)", before > 1f && Mathf.Abs(ratio - saved) < .02f);
                else
                    Check(theme.displayName + " rails render as painted (" + (ratio * 100f).ToString("F1") + "%, tint rgb untouched, alpha x" +
                          WorldPainter.RailOpacity.ToString("F2") + ")",
                          before > 1f && Mathf.Abs(ratio - 1f) < .01f && mat.color == WorldPainter.RailTint(theme) &&
                          mat.color.r == theme.tint.r && mat.color.g == theme.tint.g && mat.color.b == theme.tint.b);
                Check(theme.displayName + " rails draw " + (WorldPainter.RailOpacity * 100f).ToString("F0") + "% as opaque as painted (tint alpha " +
                      mat.color.a.ToString("F3") + ")", WorldPainter.RailOpacity == .85f && Mathf.Abs(mat.color.a - theme.tint.a * .85f) < .002f);
            }
        }
        finally
        {
            WorldPainter.FrostRailBrightness = saved;
            cam.clearFlags = flags; cam.backgroundColor = bg;
            cam.orthographicSize = size; cam.aspect = aspect;
            foreach (var r in hidden) if (r != null) r.enabled = true;
        }
    }

    // The summed HSV value of everything the camera draws (a 9:21 frame).
    static float RenderedValue(Camera cam)
    {
        const int w = 270, h = 630;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        cam.targetTexture = prevTarget; RenderTexture.active = prevActive;
        Object.DestroyImmediate(rt);
        float sum = 0f;
        foreach (var c in tex.GetPixels32()) sum += Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f;
        Object.DestroyImmediate(tex);
        return sum;
    }


    static Color[] ReadPixelsCache;
    static int ReadW, ReadH;

    static Color[] ReadPixels(string path)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        ReadW = t.width;
        ReadH = t.height;
        var px = t.GetPixels();
        Object.DestroyImmediate(t);
        ReadPixelsCache = px;
        return px;
    }

    static float SeamDifference(Color[] px)
    {
        int w = ReadW, h = ReadH;
        double sum = 0;
        for (int x = 0; x < w; x++)
        {
            Color a = px[x];                    // bottom row
            Color b = px[(h - 1) * w + x];      // top row
            sum += Mathf.Abs(a.r * a.a - b.r * b.a) + Mathf.Abs(a.g * a.a - b.g * b.a) +
                   Mathf.Abs(a.b * a.a - b.b * b.a) + Mathf.Abs(a.a - b.a);
        }
        return (float)(sum / (w * 4));
    }

    // The join between two copies of a wrap-blended tile as BackdropSkyWrap
    // draws them: a copy's top row is display v' just under P = 1 - blend
    // (pure art), the next copy's bottom row is v' = 0, which the shader
    // fills with the art at P. Rows are evaluated with the shader's formula.
    static float WrapBlendSeam(Color[] px, float blend)
    {
        int w = ReadW, h = ReadH;
        float p = 1f - blend;
        int shown = Mathf.RoundToInt(h * p);
        Color[] top = WrapRow(px, w, h, (shown - 0.5f) / h, p, blend);
        Color[] bottom = WrapRow(px, w, h, 0.5f / h * p, p, blend);
        double sum = 0;
        for (int x = 0; x < w; x++)
        {
            Color a = bottom[x], b = top[x];
            sum += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a);
        }
        return (float)(sum / (w * 4));
    }

    static Color[] WrapRow(Color[] px, int w, int h, float v, float p, float blend)
    {
        var row = new Color[w];
        int ra = Mathf.Clamp((int)(v * h), 0, h - 1);
        int rb = Mathf.Clamp((int)((v + p) * h), 0, h - 1);
        float k = Mathf.Clamp01(v / blend);
        for (int x = 0; x < w; x++) row[x] = Color.Lerp(px[rb * w + x], px[ra * w + x], k);
        return row;
    }

    static float ValuePercentile(Color[] px, float q)
    {
        var hist = new int[256];
        int n = 0;
        for (int i = 0; i < px.Length; i += 3)
        {
            Color p = px[i];
            if (p.a <= 0.5f) continue;
            hist[Mathf.Clamp((int)(Mathf.Max(p.r, Mathf.Max(p.g, p.b)) * 255f + 0.5f), 0, 255)]++;
            n++;
        }
        int target = (int)(n * q), acc = 0;
        for (int v = 0; v < 256; v++)
        {
            acc += hist[v];
            if (acc >= target) return v / 255f;
        }
        return 1f;
    }

    static void Measure(Color[] px, out float lum, out float chroma)
    {
        double wsum = 0, l = 0, c = 0;
        for (int i = 0; i < px.Length; i += 3)
        {
            Color p = px[i];
            if (p.a <= 0.01f) continue;
            float mx = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            float mn = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            wsum += p.a;
            l += p.a * (0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b);
            c += p.a * (mx - mn);
        }
        lum = wsum > 0 ? (float)(l / wsum) : 0f;
        chroma = wsum > 0 ? (float)(c / wsum) : 0f;
    }

    // Runtime: freeze, speed integration, bounded pools, portal swap.
    static void CheckRuntime()
    {
        var go = new GameObject("~WorldBackdropTest");
        var wb = go.AddComponent<WorldBackdrop>();
        try
        {
            foreach (var spec in BackdropCatalog.All)
            {
                Time.timeScale = 1f;
                moveBackGround.speed = 0.2f;
                wb.Show(spec.world, false);
                Check(spec.world + " set builds complete", wb.Current != null && wb.Current.Complete &&
                                                          wb.Current.Spec.world == spec.world);
                if (wb.Current == null) continue;
                for (int i = 0; i < 300; i++) wb.Step(1f / 60f);      // let set pieces spawn

                // Freeze: timeScale 0 must leave every renderer exactly where it was.
                var before = Snapshot(go);
                Time.timeScale = 0f;
                for (int i = 0; i < 120; i++) wb.Step(1f / 60f);
                var after = Snapshot(go);
                Check(spec.world + " background is a still frame while timeScale = 0 (" + before.Count + " renderers)",
                      Same(before, after));
                Time.timeScale = 1f;
                for (int i = 0; i < 2; i++) wb.Step(1f / 60f);
                Check(spec.world + " background moves again when time resumes", !Same(after, Snapshot(go)));

                // Speed coupling: the offset integrates speed, so a speed change alters
                // the rate, never the position.
                var mid = wb.Current.Tiles[wb.Current.Tiles.Count > 2 ? 2 : 0];
                const float dt = 1f / 60f;
                moveBackGround.speed = 0.1f;
                wb.Step(dt);
                float o0 = mid.offset;
                moveBackGround.speed = 0.55f;                         // big jump in speed
                wb.Step(dt);
                float step = Mathf.Repeat(mid.offset - o0, mid.TileHeight);
                float expected = (WorldBackdrop.ScrollVelocity(0.55f) * mid.layer.rate + mid.layer.flow) * dt;
                Check(spec.world + " speed change moves the " + mid.layer.name + " layer by one frame of the new speed (" +
                      step.ToString("F5") + " vs " + expected.ToString("F5") + ")", Mathf.Abs(step - expected) < 1e-4f);

                // Long run: pools never grow.
                int transforms = go.GetComponentsInChildren<Transform>(true).Length;
                int capacity = wb.Current.PieceCount;
                bool withinCapacity = true;
                bool landmarksSmall = true;
                largestLandmark = 0f;
                var space = wb.Current.Director as SpaceDirector;
                if (space != null) SpaceWatchReset();
                for (int i = 0; i < 20 * 60 * 30; i++)           // 20 minutes at 30 fps
                {
                    moveBackGround.speed = Mathf.Repeat(i * 0.0002f, 0.62f);
                    wb.Step(1f / 30f);
                    if (i % 600 == 0)
                        foreach (var p in wb.Current.Director.Pools)
                            if (p.ActiveCount > p.Capacity) withinCapacity = false;
                    if (i % 30 == 0 && !LandmarksSmall(wb)) landmarksSmall = false;
                    if (space != null) SpaceWatch(space, wb.Current, i % 3 == 0);
                }
                if (space != null) SpaceWatchReport();
                Check(spec.world + " pooled set pieces stay bounded over a 20-minute run (" + transforms + " transforms, " +
                      capacity + " pooled)", withinCapacity && wb.Current.PieceCount == capacity &&
                      go.GetComponentsInChildren<Transform>(true).Length == transforms);
                if (spec.world != "Space")
                    Check(spec.world + " landmarks stay small and far over a long run (largest " +
                          largestLandmark.ToString("F2") + " u, limit " + BackdropCatalog.MaxLandmarkSize + ")",
                          landmarksSmall && largestLandmark > 0f);
                int activeNow = 0;
                foreach (var p in wb.Current.Director.Pools) activeNow += p.ActiveCount;
                Check(spec.world + " still spawning set pieces late in a run (" + activeNow + " active)", activeNow > 0);
            }

            // Portal swap cross-fades, then the old set is torn down.
            Time.timeScale = 1f;
            wb.Show("Space", false);
            wb.Show("Frost", true);
            Check("portal swap starts a cross-fade", wb.Current.Spec.world == "Frost" && wb.Current.Alpha < 0.01f);
            int roots = go.transform.childCount;
            Check("both sets exist mid-fade", roots == 2);
            for (int i = 0; i < 120; i++) wb.Step(1f / 60f);
            Check("cross-fade completes and the old set is removed",
                  Mathf.Approximately(wb.Current.Alpha, 1f) && go.transform.childCount == 1);
            Check("unknown world falls back to Space art", BackdropCatalog.For("Nowhere").world == "Space");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    struct State { public Vector3 pos; public Sprite sprite; public Color color; public bool visible; public Vector3 scale; }

    static List<State> Snapshot(GameObject root)
    {
        var list = new List<State>();
        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            list.Add(new State { pos = sr.transform.position, sprite = sr.sprite, color = sr.color,
                                 visible = sr.enabled && sr.gameObject.activeInHierarchy,
                                 scale = sr.transform.lossyScale });
        return list;
    }

    static bool Same(List<State> a, List<State> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].visible != b[i].visible || a[i].sprite != b[i].sprite) return false;
            if (!a[i].visible) continue;
            if ((a[i].pos - b[i].pos).sqrMagnitude > 1e-12f) return false;
            if ((a[i].scale - b[i].scale).sqrMagnitude > 1e-12f) return false;
            if (a[i].color != b[i].color) return false;
        }
        return true;
    }
}
