using System.IO;
using UnityEngine;

// THE GROUND CANNONS' SHELLS, QUIETER AND READABLE LOW (user, 2026-12-01: "for all the cannon bullets can you reduce their
// volumes by about 10% and maybe make it slightly more visible when it's lower to the ground? they are harder to see? or
// maybe have them travel slower to the surface?"). Plain numbers and the art's pixels: no scene.
//
//   Volume     every cannon-shell sound (boom, whistle, crump, the barrage bed) is x.9 of its old gain, the mix between them
//              kept; the other altitude sounds (the denied hit, the klaxon, the whoosh, the dive's pull) are untouched.
//   Rise       a muzzle shell eases out of the barrel (GroundCannonTuning.RiseStretch / RiseEase): its flight is 10-15%
//              longer, slower than before over its first RiseEase, and exactly the old speed from there to the ship -- so
//              its hit window, its landing marker and the budget's sight of it are what they were, in seconds; a flak's
//              fragments fly on from their split unchanged; no shell lands sooner than MinFlight.
//   Contrast   a LOW shell (its ink outline and core, GroundCannonTuning.LowLook) against every planet's ground as drawn
//              (sky, far, mid, flow; every variant set), sampled on a grid: its best edge -- dark ink or bright core --
//              is at least ContrastFloor:1 against the ground under it everywhere; the shell's art alone is not.
//   Fade       the low look is full early and gone by LowGoneAt: the late look is unchanged.
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod CannonShellsReadableTest.Run
public static class CannonShellsReadableTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SHELLSLOW] PASS  " : "[SHELLSLOW] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const float ContrastFloor = 3f;
    const float HaloAtRim = .72f;   // the halo disc's step just outside the shell's rim (its 3.6-texel ring of 6: the shell is ~half the halo)
    static readonly string[] Planets = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        Volume();
        Rise();
        Fade();
        Contrast();
        Debug.Log("[SHELLSLOW] failures: " + fails);
        return fails;
    }

    // ---- volume ----

    static void Volume()
    {
        // the gains before (2026-11-30): boom .3, whistle .5, crump .6, the bed .35
        bool cannon = Mathf.Approximately(AltitudeSfx.CannonVolume, .9f) &&
                      Mathf.Approximately(AltitudeSfx.BoomGain, .3f * .9f) && Mathf.Approximately(AltitudeSfx.WhistleGain, .5f * .9f) &&
                      Mathf.Approximately(AltitudeSfx.CrumpGain, .6f * .9f) && Mathf.Approximately(AltitudeSfx.RumbleGain, .35f * .9f);
        bool mix = Mathf.Approximately(AltitudeSfx.WhistleGain / AltitudeSfx.BoomGain, .5f / .3f) && Mathf.Approximately(AltitudeSfx.CrumpGain / AltitudeSfx.BoomGain, .6f / .3f) &&
                   Mathf.Approximately(AltitudeSfx.RumbleGain / AltitudeSfx.BoomGain, .35f / .3f);
        Check("every cannon-shell sound is x" + AltitudeSfx.CannonVolume + " of its old gain: boom .3 -> " + AltitudeSfx.BoomGain.ToString("0.000") + ", whistle .5 -> " + AltitudeSfx.WhistleGain.ToString("0.000") +
              ", crump .6 -> " + AltitudeSfx.CrumpGain.ToString("0.000") + ", the barrage bed .35 -> " + AltitudeSfx.RumbleGain.ToString("0.000") + " (the mix between them kept: " + mix + ")", cannon && mix);
        Check("the other altitude sounds are untouched (denied " + AltitudeSfx.DeniedGain + ", klaxon " + AltitudeSfx.KlaxonGain + ", whoosh " + AltitudeSfx.WhooshGain + ", pull " + AltitudeSfx.PullGain + ")",
              Mathf.Approximately(AltitudeSfx.DeniedGain, .9f) && Mathf.Approximately(AltitudeSfx.KlaxonGain, .6f) && Mathf.Approximately(AltitudeSfx.WhooshGain, .75f) && Mathf.Approximately(AltitudeSfx.PullGain, .55f));
    }

    // ---- the slow rise ----

    static void Rise()
    {
        float a = GroundCannonTuning.RiseEase, s = GroundCannonTuning.RiseStretch;
        // the curve: 0 -> 1, strictly rising, continuous with a continuous speed at the end of the ease, never ahead of the
        // old steady way (u <= h), and Unprogress undoes it
        bool ends = CannonVolley.Progress(0f) == 0f && Mathf.Approximately(CannonVolley.Progress(1f), 1f) && Mathf.Approximately(CannonVolley.Progress(1.3f), 1f);
        bool rising = true, behind = true, inverse = true;
        for (float h = .005f; h <= 1f + 1e-4f; h += .005f)
        {
            float u = CannonVolley.Progress(h);
            if (u <= CannonVolley.Progress(h - .005f)) rising = false;
            if (u > h + 1e-5f) behind = false;
            if (Mathf.Abs(CannonVolley.Unprogress(u) - Mathf.Min(1f, h)) > 1e-3f) inverse = false;
        }
        const float e = 1e-3f;
        float inSlope = (CannonVolley.Progress(a) - CannonVolley.Progress(a - e)) / e, outSlope = (CannonVolley.Progress(a + e) - CannonVolley.Progress(a)) / e;
        float startSpeed = CannonVolley.Progress(e) / e / s;   // x the old steady speed (old: du/dh' = 1/s in the stretched h)
        Check("the slow rise: Progress runs 0 -> 1 (" + ends + "), strictly rising (" + rising + "), never ahead of the old way (" + behind + "), Unprogress undoes it (" + inverse + "); it leaves the barrel at " +
              startSpeed.ToString("0.00") + " x the old speed and is at the old speed from " + (100f * a).ToString("0") + "% of the flight on (slope " + inSlope.ToString("0.000") + " -> " + outSlope.ToString("0.000") + ", want " + s + ")",
              ends && rising && behind && inverse && Mathf.Abs(inSlope - s) < .01f && Mathf.Abs(outSlope - s) < .01f && startSpeed > .2f && startSpeed < .6f &&
              Mathf.Abs(startSpeed - GroundCannonTuning.RiseStartSpeed) < .01f && a >= .3f && a <= .4f && s >= 1.1f && s <= 1.15f);

        // every type, loops 1 and 20, the start and the end of the pass: real salvos
        float minRatio = 99f, maxRatio = 0f, worstArrive = 0f, worstWindow = 0f, worstMarker = 0f, worstFragment = 0f, shortest = 99f;
        float lowOld = 0f, lowNew = 0f; int muzzle = 0, fragments = 0, early = 0;
        foreach (float loop in new[] { 1f, 20f })
            foreach (float intensity in new[] { 0f, 1f })
                foreach (var d in GroundCannonTuning.All)
                {
                    var v = new CannonVolley();
                    var aim = new Vector2(.3f, -3.2f);
                    v.Clear();
                    v.Add(d, aim, aim, aim + new Vector2(0f, 4f), 2.25f, -3.9f, -.7f, new System.Random(5), loop, intensity);
                    float steady = Mathf.Max(GroundCannonTuning.MinFlight, d.flight * GroundCannonTuning.FlightScale(loop));
                    for (int i = 0; i < v.shells.Length; i++)
                    {
                        var sh = v.shells[i];
                        if (!sh.on) continue;
                        if (!sh.harmless) shortest = Mathf.Min(shortest, sh.parent < 0 ? sh.flight : sh.delay + sh.flight);   // (a harmless carrier or dropped shell never lands)
                        if (sh.parent >= 0)
                        {
                            // a flak fragment: unchanged, its own old leg at the old pace
                            fragments++;
                            worstFragment = Mathf.Max(worstFragment, Mathf.Abs(sh.flight - steady * (1f - GroundCannonTuning.FlakSplitShare)) + (sh.eased ? 1f : 0f));
                            continue;
                        }
                        if (!sh.eased) { early++; continue; }
                        float old = sh.harmless ? (sh.dropped ? steady * GroundCannonTuning.AirburstShare : steady * GroundCannonTuning.FlakSplitShare) : steady;
                        float ratio = sh.flight / old;
                        minRatio = Mathf.Min(minRatio, ratio); maxRatio = Mathf.Max(maxRatio, ratio);
                        if (sh.harmless) continue;
                        muzzle++;
                        // its speed on arrival (way a second, over the last frame) is the old one: 1 / its old flight
                        float arrive = (1f - sh.UAt(1f - Dt / sh.flight)) / Dt;
                        worstArrive = Mathf.Max(worstArrive, Mathf.Abs(arrive * steady - 1f));
                        // its hit window opens the same time before its arrival as before (the last (1 - HitFrom) of the old flight)
                        worstWindow = Mathf.Max(worstWindow, Mathf.Abs((sh.flight - CannonVolley.HitAge(sh)) - (1f - GroundCannonTuning.HitFrom) * steady));
                        // the landing marker's last MarkerSeconds cover the same stretch of its way as before
                        float uMark = sh.UAt(1f - GroundCannonTuning.MarkerSeconds / sh.flight), uMarkOld = 1f - GroundCannonTuning.MarkerSeconds / steady;
                        worstMarker = Mathf.Max(worstMarker, Mathf.Abs(uMark - uMarkOld));
                        // the time it spends low (the first RiseEase of the old way)
                        lowOld += a * steady;
                        lowNew += CannonVolley.Unprogress(a) * sh.flight;
                    }
                }
        Check("every shell from a muzzle eases out of the barrel (" + early + " that do not); its flight is x" + minRatio.ToString("0.000") + "..x" + maxRatio.ToString("0.000") + " of the old one (" + muzzle + " armed shells, 10-15% longer)",
              early == 0 && muzzle > 100 && minRatio >= 1.1f - 1e-4f && maxRatio <= 1.15f + 1e-4f);
        Check("... arriving at the old speed (" + (100f * worstArrive).ToString("0.00") + "% off at worst), its hit window opening the same " + ((1f - GroundCannonTuning.HitFrom) * .9f).ToString("0.000") + " s-or-less before its arrival (" +
              worstWindow.ToString("0.00000") + " s off) and its landing marker over the same stretch of its way (" + worstMarker.ToString("0.00000") + " off): no harder to dodge",
              worstArrive < .02f && worstWindow < 1e-4f && worstMarker < 1e-4f);
        Check("... and it spends x" + (lowNew / Mathf.Max(1e-4f, lowOld)).ToString("0.00") + " as long low over the ground (the first " + (100f * a).ToString("0") + "% of its old way: " +
              (lowOld / Mathf.Max(1, muzzle)).ToString("0.000") + " -> " + (lowNew / Mathf.Max(1, muzzle)).ToString("0.000") + " s on average)", lowNew > lowOld * 1.3f);
        Check("a flak's " + fragments + " fragments fly on from their split as before (" + worstFragment.ToString("0.00000") + " s off, never eased); no shell lands sooner than " + GroundCannonTuning.MinFlight + " s (" + shortest.ToString("0.000") + " s)",
              fragments > 10 && worstFragment < 1e-4f && shortest >= GroundCannonTuning.MinFlight - 1e-3f);

        // the envelope: the longest and the shortest flights, before and after
        float longest = 0f, quickest = 99f;
        foreach (var d in GroundCannonTuning.All)
        {
            longest = Mathf.Max(longest, d.flight);
            quickest = Mathf.Min(quickest, Mathf.Max(GroundCannonTuning.MinFlight, d.flight * GroundCannonTuning.FlightScale(20f)));
        }
        float longNew = longest * s, quickNew = quickest * s;
        Check("the flight-time envelope: " + quickest.ToString("0.000") + ".." + longest.ToString("0.000") + " s -> " + quickNew.ToString("0.000") + ".." + longNew.ToString("0.000") +
              " s (the longest under 1.05 s: the pool of " + GroundCannonTuning.MaxShells + " holds 20 shells a second x (flight + impact + burst) = " +
              (20f * (longNew + GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds)).ToString("0") + " with room for the salvo being laid)",
              longNew <= 1.05f && quickNew >= GroundCannonTuning.MinFlight && 20f * (longNew + GroundCannonTuning.LingerSeconds + GroundCannonTuning.BurstSeconds) + 12f <= GroundCannonTuning.MaxShells);

        // stepped: a shell's way only grows, and a PAUSE (dt 0) holds it
        var one = new CannonVolley();
        one.Begin(GroundCannonTuning.For("Desert", 1), new Vector2(0f, -3f), 2.25f, -3.9f, -.7f, new System.Random(1));
        int k = -1;
        for (int i = 0; i < one.shells.Length && k < 0; i++) if (one.shells[i].on && !one.shells[i].harmless && one.shells[i].delay == 0f) k = i;
        float last = -1f; bool grows = k >= 0, held = true;
        for (float t = 0f; k >= 0 && t < one.shells[k].flight; t += Dt)
        {
            one.Step(Dt, new Vector2(50f, 50f));
            float u = one.shells[k].U;
            if (u < last) grows = false;
            last = u;
            if (t > .2f && t < .2f + Dt) { var before = one.shells[k]; one.Step(0f, new Vector2(50f, 50f)); if (one.shells[k].age != before.age || one.shells[k].U != u) held = false; }
        }
        Check("stepped, a shell's way only grows (" + grows + ") and a PAUSE holds it where it is (" + held + ")", grows && held);
    }

    // ---- the low look fades: the late look is unchanged ----

    static void Fade()
    {
        bool full = GroundCannonTuning.LowLook(0f) == 1f && GroundCannonTuning.LowLook(GroundCannonTuning.LowFullUntil) == 1f;
        bool gone = GroundCannonTuning.LowLook(GroundCannonTuning.LowGoneAt) == 0f && GroundCannonTuning.LowLook(1f) == 0f;
        bool falling = true;
        for (float u = .01f; u <= 1f; u += .01f) if (GroundCannonTuning.LowLook(u) > GroundCannonTuning.LowLook(u - .01f) + 1e-6f) falling = false;
        float sizeGone = CannonVolley.Scale(GroundCannonTuning.LowGoneAt);
        Check("the low look is full while the shell is low (to " + GroundCannonTuning.LowFullUntil + " of its way, " + CannonVolley.Scale(GroundCannonTuning.LowFullUntil).ToString("0.00") + " of its size), fades out smoothly (" + falling +
              ") and is gone by " + GroundCannonTuning.LowGoneAt + " (" + sizeGone.ToString("0.00") + " of its size), long before its hit window (" + GroundCannonTuning.HitFrom + "): the late look is unchanged",
              full && gone && falling && sizeGone <= .55f && GroundCannonTuning.LowGoneAt < GroundCannonTuning.HitFrom - .2f);
        float px = GroundCannonTuning.PixelUnits;
        float small = GroundCannonTuning.DrawnSize(.3f) * GroundCannonTuning.StartScale;
        Check("crisp and small: the ink " + GroundCannonTuning.InkTexels + " ground texels out (" + GroundCannonTuning.InkUnits.ToString("0.0000") + " u), the core " + (GroundCannonTuning.CoreSize(small) / px).ToString("0.0") +
              " texels and the halo " + (GroundCannonTuning.HaloSize(small) / px).ToString("0.0") + " texels across on the smallest shell at the muzzle (" + (small / px).ToString("0.0") + " texels)",
              GroundCannonTuning.InkTexels >= 1f && GroundCannonTuning.InkTexels <= 2f && GroundCannonTuning.CoreSize(small) <= Mathf.Max(small * .5f, 3.01f * px) &&
              GroundCannonTuning.HaloSize(small) > small && GroundCannonTuning.HaloSize(small) <= small + 14f * px);
        var halo = GroundCannons.PixelDisc(12, new[] { 2.6f, 3.6f, 4.6f, 5.7f }, new[] { 1f, .72f, .42f, .18f }, "TestHalo");
        bool point = halo != null && halo.texture.filterMode == FilterMode.Point && halo.texture.width == 12;
        int levels = 0;
        if (halo != null)
        {
            var seen = new System.Collections.Generic.HashSet<byte>();
            foreach (var c in halo.texture.GetPixels32()) seen.Add(c.a);
            levels = seen.Count;
            Object.DestroyImmediate(halo.texture);
            Object.DestroyImmediate(halo);
        }
        Check("the halo is pixel art: a point-filtered 12 x 12 stepped disc (" + levels + " alpha steps, not a soft blur)", point && levels <= 5 && levels >= 3);
    }

    // ---- contrast against every planet's ground ----

    static void Contrast()
    {
        Color ink = GroundCannonTuning.ShellInk, core = GroundCannonTuning.ShellCore, halo = GroundCannonTuning.ShellHalo;
        foreach (string world in Planets)
        {
            var spec = BackdropCatalog.For(world);
            if (spec == null) { Check(world + ": no backdrop spec", false); continue; }
            Color shell = ShellArt(world);
            int sets = Mathf.Max(1, spec.variantSets);
            for (int variant = 1; variant <= sets; variant++)
            {
                int w, h;
                var px = Ground(spec, variant, out w, out h);
                if (px == null) { Check(world + " v" + variant + ": its ground art could not be read", false); continue; }
                int samples = 0, oldUnder = 0, newUnder = 0;
                float worst = 99f, worstOld = 99f, sumOld = 0f, sumNew = 0f;
                const int Grid = 48;
                for (int gy = 0; gy < Grid; gy++)
                    for (int gx = 0; gx < Grid; gx++)
                    {
                        // the ground under a low shell: a 3 x 3 texel patch (its drawn width) at this point
                        int cx = (gx * 2 + 1) * w / (2 * Grid), cy = (gy * 2 + 1) * h / (2 * Grid);
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                Color g = px[Mathf.Clamp(cy + dy, 0, h - 1) * w + Mathf.Clamp(cx + dx, 0, w - 1)];
                                float lg = Lum(g);
                                // before: the shell's art alone against the ground
                                float before = Ratio(Lum(shell), lg);
                                // after: its best edge -- the ink outline against the halo-lit ground round it, or its bright core
                                Color lit = Color.Lerp(g, halo, GroundCannonTuning.HaloAlpha * HaloAtRim);
                                float inkEdge = Ratio(Lum(Color.Lerp(lit, ink, GroundCannonTuning.InkAlpha)), Lum(lit));
                                float coreEdge = Ratio(Lum(Color.Lerp(shell, core, GroundCannonTuning.CoreAlpha)), lg);
                                float after = Mathf.Max(before, Mathf.Max(inkEdge, coreEdge));
                                samples++;
                                worst = Mathf.Min(worst, after); worstOld = Mathf.Min(worstOld, before);
                                sumOld += before; sumNew += after;
                                if (before < ContrastFloor) oldUnder++;
                                if (after < ContrastFloor) newUnder++;
                            }
                    }
                Check(world + " v" + variant + ": a low shell against its ground (" + samples + " texels sampled): its best edge is at least " + worst.ToString("0.0") + ":1 everywhere (floor " + ContrastFloor + ":1, mean " +
                      (sumNew / samples).ToString("0.0") + ":1); the art alone was " + worstOld.ToString("0.0") + ":1 at worst (mean " + (sumOld / samples).ToString("0.0") + ":1), under the floor on " +
                      (100f * oldUnder / samples).ToString("0") + "% of the ground -> " + (100f * newUnder / samples).ToString("0") + "%",
                      samples > 1000 && worst >= ContrastFloor && newUnder == 0);
            }
        }
    }

    // A world's ground as the game draws it at rest: the opaque sky, then far, mid and flow alpha over (WorldBackdropTest's
    // composite), each graded as drawn.
    static Color[] Ground(BackdropCatalog.Spec spec, int variant, out int w, out int h)
    {
        w = h = 0;
        string dir = "Assets/Art/Backgrounds/Resources/" + (spec.variantSets > 0 ? BackdropCatalog.TileFolder(spec.world, variant) : BackdropCatalog.Folder(spec.world));
        Color[] outPx = null;
        foreach (string name in new[] { "sky", "far", "mid", "flow" })
        {
            bool has = false;
            foreach (var l in spec.layers) if (l.name == name) { has = true; break; }
            if (!has) continue;
            var layer = spec.Find(name);
            string path = dir + layer.texture + ".png";
            if (!File.Exists(path)) continue;
            int lw, lh;
            var px = Read(path, out lw, out lh);
            if (px == null) continue;
            float lift = BackdropGrade.Lift(spec, layer, variant);
            px = BackdropGrade.Apply(px, lift, BackdropGrade.Saturation(spec, lift));
            if (outPx == null)
            {
                w = lw; h = lh;
                outPx = new Color[w * h];
                for (int i = 0; i < px.Length; i++) outPx[i] = new Color(px[i].r * layer.tint.r, px[i].g * layer.tint.g, px[i].b * layer.tint.b, 1f);
                continue;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color s = px[Mathf.Clamp(y * lh / h, 0, lh - 1) * lw + Mathf.Clamp(x * lw / w, 0, lw - 1)];
                    float alpha = s.a * layer.tint.a;
                    if (alpha <= 0f) continue;
                    int i = y * w + x;
                    outPx[i] = Color.Lerp(outPx[i], new Color(s.r * layer.tint.r, s.g * layer.tint.g, s.b * layer.tint.b, 1f), alpha);
                }
        }
        return outPx;
    }

    // The mean colour of a world's shell art (every opaque texel of its three rounds).
    static Color ShellArt(string world)
    {
        Color sum = Color.clear; float n = 0f;
        for (int i = 1; i <= GroundCannonTuning.PerWorld; i++)
        {
            int w, h;
            var px = Read("Assets/Art/Resources/Altitude/" + world.ToLowerInvariant() + "_round_" + i + ".png", out w, out h);
            if (px == null) continue;
            foreach (var c in px) if (c.a > .5f) { sum += c; n++; }
        }
        return n > 0f ? new Color(sum.r / n, sum.g / n, sum.b / n, 1f) : new Color(.5f, .5f, .5f, 1f);
    }

    static Color[] Read(string path, out int w, out int h)
    {
        w = h = 0;
        if (!File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        w = t.width; h = t.height;
        var px = t.GetPixels();
        Object.DestroyImmediate(t);
        return px;
    }

    // Relative luminance (sRGB in, linear light) and the WCAG contrast ratio between two of them.
    static float Lin(float c) { return c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f); }
    static float Lum(Color c) { return .2126f * Lin(c.r) + .7152f * Lin(c.g) + .0722f * Lin(c.b); }
    static float Ratio(float a, float b) { return (Mathf.Max(a, b) + .05f) / (Mathf.Min(a, b) + .05f); }
}
