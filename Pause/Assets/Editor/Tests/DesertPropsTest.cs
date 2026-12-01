using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Desert's living props and mountains (DesertProps.cs, r1 2026-11-28):
//   * TABLE: every kind is one data row; each layout atlas (v<n>/props) carries its strips -- 8 frames (the mountains 1), all four
//     variants of the mountains, the skiffs only where the layout has a shore (v3); a STORY LOOP (v2, the Gorge of Ammar; since the wild
//     redo 2026-11-30 every layout: v1 / v4 the Erg Edge, v3 the Dry Lake) carries only its story's kinds (DesertPropsTuning.StoryKinds),
//     no mountains, and a story with no people (v3) no atlas at all; keep-out = .42 x px + 22 (1080 px screen);
//   * ART: no pink texel (WorldCue.IsPink), the lights' frame-to-frame brightness change small (no strobing field), the props'
//     brightness under the landmark ceiling as drawn (PropTint < 1: every shot's core stays brighter), v4's night grade darker and
//     moonlit blue-grey (a story loop's night: a gentle cool moonlight over its day sand in shadow) and never purple, its mountains (if any) with no pale apron halo;
//   * LIVE, every layout with worms forced often: each prop on its context (flat / rocky / shore / open) and never on a painted
//     feature, the NEAR kinds beside their hosts, no two keep-outs overlapping (they may touch), PINNED (y + travel = gy, the mid
//     tile's rate, never mirrored or turned), each copy's variant never the previous copy's of its kind; NOTHING MOVING TOUCHES A
//     PROP: no worm (ridge or eruption), dust devil / grit gust / mirage glint or launch site inside a keep-out, ever;
//   * FORCED OVERLAP (as FrostPropsTest): a prop cannot be planted into another's keep-out, nor placed on a live worm's path; a worm
//     forced into a prop dives and fades and the prop stands (never razed) -- planted on v1 with its own kinds (the camp, the caravan);
//   * BALLOONS: none on any layout (v2's were removed, user 2026-12-01: "get rid of the balloons"): none placed, in its atlas or shown;
//   * SPREAD (user, 2026-12-01: "all 4 props are next to each other in a line"): over seeded v2 runs, no three of the live props and launch
//     sites in view stand in a near-straight line (BackdropStoryLoopTest.SpreadWorst: every triangle under one view 40+ texels high);
//   * dt 0 is a still frame; no allocation per frame.
public static class DesertPropsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DPR] PASS  " : "[DPR] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 20f;
    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Desert/Backdrop3/";
    static BackdropVariants Sel => BackdropVariants.For("Desert");

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        float first = DesertTuning.WormFirst, gmin = DesertTuning.WormGapMin, gmax = DesertTuning.WormGapMax;
        try
        {
            Table();
            for (int v = 1; v <= 4; v++) if (People(v)) Art(v);
            for (int v = 1; v <= 4; v++) if (People(v)) Blended(v);
            for (int v = 1; v <= 4; v++) Live(v);
            Forced();
            Balloons();
            Spread();
            Still();
        }
        finally
        {
            DesertTuning.WormFirst = first; DesertTuning.WormGapMin = gmin; DesertTuning.WormGapMax = gmax;
            DesertDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            Sel.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[DPR] failures: " + fails);
        return fails;
    }

    static WorldBackdrop Fresh(int variant, float speed, bool reset = true)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        if (reset) { Sel.Reset(); Sel.Seed(11); }
        Sel.Force = variant;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Desert");
        wb.Show("Desert", false);
        return wb;
    }

    static DesertDirector Director(WorldBackdrop wb) { return wb.Current != null ? wb.Current.Director as DesertDirector : null; }

    static void Run(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt) { wb.Step(Dt); if (each != null) each(); }
    }

    // a layout with people to draw (a story with none, the wild v3, has no props atlas)
    static bool People(int v) { var s = DesertPropsTuning.StoryKinds(v); return s == null || s.Length > 0; }

    static BackdropAtlas Atlas(int v)
    {
        string f = BackdropCatalog.TileFolder("Desert", v);
        return new BackdropAtlas(Resources.Load<Texture2D>(f + DesertPropsTuning.Atlas), Resources.Load<TextAsset>(f + DesertPropsTuning.Atlas));
    }

    // ---- the table -----------------------------------------------------------------------------------------------------------

    static void Table()
    {
        var ks = DesertPropsTuning.Kinds;
        bool names = true;
        var seen = new HashSet<string>();
        foreach (var k in ks) names &= seen.Add(k.name) && k.px > 0f && k.perThree > 0f;
        Check("the props table: " + ks.Length + " kinds, one data row each (unique names, sizes, rates)", ks.Length == 21 && names);
        Check("the mountains: mesa 340, ridge 360, hoodoo 320, volcano 350 px, on rocky or open ground, .6 - .7 per 3 screens together",
              ks[DesertPropsTuning.Mesa].px == 340f && ks[DesertPropsTuning.Ridge].px == 360f && ks[DesertPropsTuning.Hoodoo].px == 320f &&
              ks[DesertPropsTuning.Volcano].px == 350f && ks[DesertPropsTuning.Mesa].mountain && ks[DesertPropsTuning.Volcano].on == DesertPropsTuning.Place.Mountain &&
              DesertPropsTuning.TotalPerThree(true) >= .6f - 1e-4f && DesertPropsTuning.TotalPerThree(true) <= .7f + 1e-4f);
        float hw = 2.7f;
        Check("drawn at the altitude: the approved .41 px x " + DesertPropsTuning.AltitudeK.ToString("F3") + " (GroundZoom " + DesertTuning.GroundZoom +
              "), the copies per screen thinned by the area (x" + DesertPropsTuning.DensityK.ToString("F3") + ")",
              Mathf.Abs(DesertPropsTuning.AltitudeK - .49f / .41f) < 1e-4f && Mathf.Abs(DesertPropsTuning.DrawnPx(DesertPropsTuning.Oasis) - 150f * .49f / .41f) < 1e-3f &&
              Mathf.Abs(DesertPropsTuning.DensityK - (.41f / .49f) * (.41f / .49f)) < 1e-4f);
        Check("keep-out = .42 x drawn px + 22 on a 1080 px screen (oasis " + DesertPropsTuning.Keep(DesertPropsTuning.Oasis, hw).ToString("F3") + " units)",
              Mathf.Abs(DesertPropsTuning.Keep(DesertPropsTuning.Oasis, hw) - (150f * .49f / .41f * .42f + 22f) / 1080f * 2f * hw) < 1e-4f);
        Check("placement rules: skiffs on the shore; camp, caravan, solar, station, spaceport, market, zeppelin, balloons on flat ground; dig, ruins, " +
              "observatory on rocky; crawler, rig, wind on open dunes; caravan beside camp / oasis / market, balloons beside camp / station, market beside the oasis",
              ks[DesertPropsTuning.Skiffs].on == DesertPropsTuning.Place.Shore &&
              ks[DesertPropsTuning.Camp].on == DesertPropsTuning.Place.Flat && ks[DesertPropsTuning.Caravan].on == DesertPropsTuning.Place.Flat &&
              ks[DesertPropsTuning.Solar].on == DesertPropsTuning.Place.Flat && ks[DesertPropsTuning.Station].on == DesertPropsTuning.Place.Flat &&
              ks[DesertPropsTuning.Spaceport].on == DesertPropsTuning.Place.Flat && ks[DesertPropsTuning.Market].on == DesertPropsTuning.Place.Flat &&
              ks[DesertPropsTuning.Zeppelin].on == DesertPropsTuning.Place.Flat &&
              ks[DesertPropsTuning.Dig].on == DesertPropsTuning.Place.Rocky && ks[DesertPropsTuning.Ruins].on == DesertPropsTuning.Place.Rocky &&
              ks[DesertPropsTuning.Observatory].on == DesertPropsTuning.Place.Rocky &&
              ks[DesertPropsTuning.Crawler].on == DesertPropsTuning.Place.Open && ks[DesertPropsTuning.Rig].on == DesertPropsTuning.Place.Open &&
              ks[DesertPropsTuning.Wind].on == DesertPropsTuning.Place.Open &&
              Same(ks[DesertPropsTuning.Caravan].near, DesertPropsTuning.Camp, DesertPropsTuning.Oasis, DesertPropsTuning.Market) &&
              Same(ks[DesertPropsTuning.Balloon].near, DesertPropsTuning.Camp, DesertPropsTuning.Station) &&
              Same(ks[DesertPropsTuning.Market].near, DesertPropsTuning.Oasis));
        for (int v = 1; v <= 4; v++)
        {
            var story = DesertPropsTuning.StoryKinds(v);
            if (story != null && story.Length == 0)
            {
                Check("v" + v + ": a story with no people has no props atlas", Resources.Load<TextAsset>(BackdropCatalog.TileFolder("Desert", v) + DesertPropsTuning.Atlas) == null);
                continue;
            }
            var a = Atlas(v);
            bool strips = true;
            string bad = "";
            for (int k = 0; k < ks.Length; k++)
            {
                bool shore = v == 3;
                int variants = 0;
                for (int i = 0; i < 16; i++) { var f = a.Frames(DesertPropsTuning.Strip(k, i)); if (f.Length == 0) break; variants++; if (f.Length != (ks[k].mountain ? 1 : 8)) { strips = false; bad += ks[k].name + "_" + i + " "; } }
                bool want = story != null ? System.Array.IndexOf(story, k) >= 0 : k != DesertPropsTuning.Skiffs || shore;
                if (want ? variants < 1 : variants != 0) { strips = false; bad += ks[k].name + " x" + variants + " "; }
                if (want && ks[k].mountain && variants != 4) { strips = false; bad += ks[k].name + " needs 4 "; }
            }
            Check("v" + v + " props atlas: every kind's strips (8 frames, the mountains 1 and all four variants; skiffs only with a shore; a story loop only its story's kinds) " + bad,
                  a.Count > 0 && strips);
            a.Destroy();
        }
    }

    static bool Same(int[] a, params int[] b)
    {
        if (a == null || a.Length != b.Length) return false;
        foreach (int x in b) if (System.Array.IndexOf(a, x) < 0) return false;
        return true;
    }

    // ---- the art ------------------------------------------------------------------------------------------------------------

    [System.Serializable] class JRect { public string n; public int x, y, w, h; }
    [System.Serializable] class JAtlas { public JRect[] sprites; }

    static float dayLum, dayMountain;

    // ---- blended into the ground (user 2026-11-28: "all props should be blended in into the world correctly such that it makes
    // sense and doesnt look out of place"; build_r1.py BLEND) -------------------------------------------------------------------
    // Against the layout's own ground (its mid tile): no prop is brighter than the sand round it by more than BlendLum, nor more
    // saturated by more than BlendSat (lamps / fires, v > .8 and s > .25, excluded: they blink at full strength); every prop
    // (the mountains carry painted aprons) has sand drifted round its base: at least BlendSand texels in the ground's own colour
    // (within .07, any alpha > .05) per px of its width. Before the blend: luminance up to 1.35 x, saturation up to +.40, drift
    // as low as 0 / px.
    const float BlendLum = 1.2f, BlendSat = .16f, BlendSand = .6f;

    static void Blended(int v)
    {
        var g = new Texture2D(2, 2);
        g.LoadImage(File.ReadAllBytes(ArtDir + "v" + v + "/mid.png"));
        var gp = g.GetPixels();
        Object.DestroyImmediate(g);
        var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
        double gl = 0, gsat = 0; int gn = 0;
        for (int i = 0; i < gp.Length; i += 16)
        {
            var c = gp[i];
            rs.Add(c.r); gs.Add(c.g); bs.Add(c.b);
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            gl += .2126f * c.r + .7152f * c.g + .0722f * c.b; gsat += mx > 1e-3f ? (mx - mn) / mx : 0f; gn++;
        }
        rs.Sort(); gs.Sort(); bs.Sort();
        var sandC = new Color(rs[rs.Count / 2] * 1.06f, gs[gs.Count / 2] * 1.06f, bs[bs.Count / 2] * 1.06f);
        float groundLum = (float)(gl / gn), groundSat = (float)(gsat / gn);

        string png = ArtDir + "v" + v + "/" + DesertPropsTuning.Atlas + ".png";
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(png));
        var px = tex.GetPixels();
        int W = tex.width;
        Object.DestroyImmediate(tex);
        var json = JsonUtility.FromJson<JAtlas>(File.ReadAllText(Path.ChangeExtension(png, ".json")));
        float worstLum = 0f, worstSat = -1f, leastSand = float.MaxValue;
        string wl = "", ws = "", wd = "";
        foreach (var r in json.sprites)
        {
            if (!r.n.EndsWith("_00")) continue;
            int kind = DesertPropsTuning.IndexOf(r.n.Substring(0, r.n.IndexOf('_')));
            if (kind < 0 || DesertPropsTuning.Kinds[kind].mountain) continue;
            double l = 0, sat = 0; int n = 0, sand = 0;
            for (int y = r.y; y < r.y + r.h; y++)
                for (int x = r.x; x < r.x + r.w; x++)
                {
                    var c = px[y * W + x];
                    if (c.a > .05f && Mathf.Abs(c.r - sandC.r) < .07f && Mathf.Abs(c.g - sandC.g) < .07f && Mathf.Abs(c.b - sandC.b) < .07f) sand++;
                    if (c.a <= .5f) continue;
                    float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    float s = mx > 1e-3f ? (mx - mn) / mx : 0f;
                    if (mx > .8f && s > .25f) continue;                    // a lamp
                    l += .2126f * c.r + .7152f * c.g + .0722f * c.b; sat += s; n++;
                }
            if (n == 0) continue;
            float lum = (float)(l / n) / groundLum, ds = (float)(sat / n) - groundSat, drift = sand / (float)r.w;
            if (lum > worstLum) { worstLum = lum; wl = r.n; }
            if (ds > worstSat) { worstSat = ds; ws = r.n; }
            if (drift < leastSand) { leastSand = drift; wd = r.n; }
        }
        Check("v" + v + " props sit in their ground's light: brightest " + wl + " " + worstLum.ToString("F2") + " x the sand (<= " + BlendLum + "), most saturated " + ws +
              " +" + worstSat.ToString("F2") + " (<= " + BlendSat + ")", worstLum <= BlendLum && worstSat <= BlendSat);
        Check("v" + v + " every prop has sand drifted round its base: least " + wd + " " + leastSand.ToString("F2") + " sand texels / px (>= " + BlendSand + ")",
              leastSand >= BlendSand);
    }

    static void Art(int v)
    {
        string png = ArtDir + "v" + v + "/" + DesertPropsTuning.Atlas + ".png";
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(png));
        var px = tex.GetPixels();
        int W = tex.width;
        Object.DestroyImmediate(tex);
        var json = JsonUtility.FromJson<JAtlas>(File.ReadAllText(Path.ChangeExtension(png, ".json")));
        int pink = 0;
        double lum = 0, wsum = 0, mLum = 0, mW = 0, rSum = 0, gSum = 0, bSum = 0;
        foreach (var c in px)
        {
            if (c.a <= .1f) continue;
            if (WorldCue.IsPink(c)) pink++;
            float l = .2126f * c.r + .7152f * c.g + .0722f * c.b;
            lum += l * c.a; wsum += c.a; rSum += c.r * c.a; gSum += c.g * c.a; bSum += c.b * c.a;
        }
        // per strip: mean premultiplied luminance of each frame; the largest step between consecutive frames
        var strips = new Dictionary<string, List<JRect>>();
        foreach (var r in json.sprites)
        {
            int cut = r.n.LastIndexOf('_');
            string key = r.n.Substring(0, cut);
            List<JRect> l;
            if (!strips.TryGetValue(key, out l)) strips[key] = l = new List<JRect>();
            l.Add(r);
        }
        float worstStep = 0f;
        string worst = "";
        foreach (var kv in strips)
        {
            bool mountain = false;
            foreach (int m in new[] { DesertPropsTuning.Mesa, DesertPropsTuning.Ridge, DesertPropsTuning.Hoodoo, DesertPropsTuning.Volcano })
                mountain |= kv.Key.StartsWith(DesertPropsTuning.Kinds[m].name + "_");
            var means = new List<float>();
            foreach (var r in kv.Value)
            {
                double s = 0; int n = 0;
                for (int y = r.y; y < r.y + r.h; y++)
                    for (int x = r.x; x < r.x + r.w; x++)
                    {
                        var c = px[y * W + x];
                        float l = (.2126f * c.r + .7152f * c.g + .0722f * c.b) * c.a;
                        s += l; n++;
                        if (mountain && c.a > .1f) { mLum += l; mW += c.a; }
                    }
                means.Add((float)(s / Mathf.Max(1, n)));
            }
            for (int i = 0; i < means.Count; i++)
            {
                float step = Mathf.Abs(means[i] - means[(i + 1) % means.Count]) / Mathf.Max(.02f, means[i]);
                if (step > worstStep) { worstStep = step; worst = kv.Key; }
            }
        }
        float mean = (float)(lum / System.Math.Max(1e-6, wsum));
        float mountainLum = (float)(mLum / System.Math.Max(1e-6, mW));
        Check("v" + v + " props atlas: no pink texel (" + pink + ")", pink == 0);
        Check("v" + v + " the lights blink gently: no strip's mean brightness steps more than 25% between frames (worst " + worst + " " + worstStep.ToString("P0") + ")",
              worstStep <= .25f);
        Check("v" + v + " props drawn under the landmark ceiling (mean " + mean.ToString("F3") + " x tint " + DesertPropsTuning.PropTint.r + " <= .66) and dimmer than painted (tint < 1)",
              mean * DesertPropsTuning.PropTint.r <= .66f && DesertPropsTuning.PropTint.r < 1f);
        if (v == 1) { dayLum = mean; dayMountain = mountainLum; }
        if (v == 4)
        {
            float r = (float)(rSum / wsum), g = (float)(gSum / wsum), b = (float)(bSum / wsum);
            // a story loop's night is its day's own sand in shadow, on Desert's palette (the user, 2026-11-30: the same planet, not a grey
            // moon), and its props carry "a little blue/gray with a moonlight vibe" (the user, 2026-12-01: build_r1.moon): a MILD cool shift
            // -- blue at least .9 x red (the day's props: ~.6), at most 1.3 x (never full blue) -- and never purple (green not sunk below both
            // red and blue); the old dealt night stays moonlit blue-grey (r <= b)
            bool storyNight = DesertTuning.IsStoryLoop(4);
            bool hue = storyNight ? b >= .9f * r && b <= 1.3f * r && g >= Mathf.Min(r, b) - .015f : r <= b + .01f;
            Check("v4 the night grade: darker than the day (" + mean.ToString("F3") + " < .6 x " + dayLum.ToString("F3") + "), " +
                  (storyNight ? "a gentle cool moonlight (b .9 - 1.3 x r)" : "moonlit blue-grey") + ", never purple (mean r " + r.ToString("F3") + ", g " + g.ToString("F3") +
                  ", b " + b.ToString("F3") + ")", mean < dayLum * .6f && hue);
            // (a layout without mountains -- every story loop -- has no apron to halo)
            Check("v4 the mountains carry no pale apron halo (mean " + mountainLum.ToString("F3") + " < .55 x day " + dayMountain.ToString("F3") + "; " +
                  (mW > 0 ? "mountains drawn" : "no mountains in the atlas") + ")", mW <= 0 || mountainLum < dayMountain * .55f);
        }
    }

    // ---- live ---------------------------------------------------------------------------------------------------------------

    static void Live(int v)
    {
        DesertTuning.WormFirst = 2f; DesertTuning.WormGapMin = .5f; DesertTuning.WormGapMax = 1f;
        DesertDirector.SeedOverride = 4100 + v * 13;
        var wb = Fresh(v, 1.2f);
        var d = Director(wb);
        var story = DesertPropsTuning.StoryKinds(v);
        Check("v" + v + " director with its props atlas", d != null && (!People(v) || d.HasPropArt(story != null ? story[0] : DesertPropsTuning.Oasis)));
        if (d == null) return;
        float hw = d.ViewHalfWidth;
        int seen = 0, offContext = 0, onArt = 0, farFromHost = 0, keepOverlap = 0, wormIn = 0, wandererIn = 0, siteIn = 0, notPinned = 0, repeat = 0, mountains = 0;
        var kinds = new HashSet<int>();
        var known = new HashSet<BackdropPiece>();
        var lastVariant = new Dictionary<int, int>();
        string bad = "";
        float rate = wb.Current.Spec.Rate("mid");
        var all = new List<BackdropPiece>();
        System.Action audit = () =>
        {
            all.Clear();
            foreach (var p in d.Mountains.items) if (p.active) all.Add(p);
            foreach (var p in d.Props.items) if (p.active) all.Add(p);
            // the pools recycle their pieces: a slot that went idle is a new prop the next time it shows
            known.RemoveWhere(p => !p.active);
            foreach (var p in all)
            {
                float keep = d.PropKeep(p.kind);
                if (!known.Contains(p))
                {
                    known.Add(p);
                    seen++; kinds.Add(p.kind);
                    if (DesertPropsTuning.Kinds[p.kind].mountain) mountains++;
                    if (!DesertPropsTuning.OnContext(d.Planner, p.kind, p.x, p.gy, hw)) { offContext++; if (bad.Length < 300) bad += DesertPropsTuning.Kinds[p.kind].name + "@ctx "; }
                    if (d.Planner.Match(p.x, p.gy, keep * DesertPropsTuning.ContextShare, keep * DesertPropsTuning.ContextShare, GroundClass.Canopy) > 0f) onArt++;
                    var near = DesertPropsTuning.Kinds[p.kind].near;
                    if (near != null)
                    {
                        bool host = false;
                        foreach (var q in all)
                            if (q != p && System.Array.IndexOf(near, q.kind) >= 0 &&
                                Vector2.Distance(new Vector2(q.x, (float)q.gy), new Vector2(p.x, (float)p.gy)) <= DesertPropsTuning.NearMax * (d.PropKeep(q.kind) + keep * .6f) + 1e-3f) host = true;
                        if (!host) { farFromHost++; if (bad.Length < 300) bad += DesertPropsTuning.Kinds[p.kind].name + "@alone "; }
                    }
                    int last;
                    if (lastVariant.TryGetValue(p.kind, out last) && last == p.tier && d.PropVariants(p.kind) > 1) repeat++;
                    lastVariant[p.kind] = p.tier;
                }
                if (Mathf.Abs((float)(p.y + d.Planner.Travel - p.gy)) > 1e-3f || p.rate != rate || p.body.localScale != Vector3.one || p.body.localRotation != Quaternion.identity) notPinned++;
                foreach (var q in all)
                    if (q != p && q.GetHashCode() > p.GetHashCode() &&
                        Mathf.Abs(q.x - p.x) < (keep + d.PropKeep(q.kind)) * .98f && System.Math.Abs(q.gy - p.gy) < (keep + d.PropKeep(q.kind)) * .98f) keepOverlap++;
                foreach (var w in d.Worms.items)
                {
                    if (!w.active) continue;
                    float rx, ry;
                    bool erupting = w.tier == DesertDirector.WormEmerge || w.tier == DesertDirector.WormArc || w.tier == DesertDirector.WormDive;
                    DesertDirector.WormFoot(w.kind, erupting, out rx, out ry);
                    if (Mathf.Abs(w.x - p.x) < keep + rx && System.Math.Abs(w.gy - p.gy) < keep + ry) { wormIn++; if (bad.Length < 300) bad += "worm@" + DesertPropsTuning.Kinds[p.kind].name + " "; }
                }
                foreach (var w in d.Wanderers.items)
                {
                    if (!w.active) continue;
                    float k = DesertDirector.WandererKeepOf(w);
                    if (Mathf.Abs(w.x - p.x) < (keep + k) * .98f && System.Math.Abs(w.gy - p.gy) < (keep + k) * .98f) wandererIn++;
                }
                foreach (var s in d.Sites.items)
                {
                    if (!s.active || s.sr.sprite == null) continue;
                    var rule = DesertTuning.Rule(s.sr.sprite.name);
                    if (Mathf.Abs(s.x - p.x) < (keep + GroundPlanner.HalfX(rule, s.size)) * .98f && System.Math.Abs(s.gy - p.gy) < (keep + GroundPlanner.HalfY(rule, s.size)) * .98f) siteIn++;
                }
            }
        };
        audit();
        Run(wb, 240f, audit);
        if (story != null && story.Length == 0)
            // a wild story with no people (v3, the Dry Lake): nothing placed or dealt, the worms still on its sand
            Check("v" + v + " (story loop, no people): " + seen + " props over 240 s, " + d.WormsSpawned + " worms on the sand", seen == 0 && d.PropsSpawned == 0 && d.WormsSpawned >= 2);
        else if (story != null)
        {
            // a story loop: only its story's people, on its plots (the nomads' bench by the spring, the company's camp under the necropolis)
            bool storyOnly = true;
            foreach (int k in kinds) storyOnly &= System.Array.IndexOf(story, k) >= 0;
            Check("v" + v + " (story loop): " + seen + " props over 240 s, only the story's kinds (" + kinds.Count + " kinds, " + mountains + " mountains, " + d.WormsSpawned + " worms on the sand; " +
                  d.PropsSpawned + " spawned)", seen >= 3 && kinds.Count >= 2 && storyOnly && mountains == 0 && d.WormsSpawned >= 2);
        }
        else
        Check("v" + v + ": " + seen + " props over 240 s (" + kinds.Count + " kinds, " + mountains + " mountains, " + d.WormsSpawned + " worms; " + d.PropsSpawned + " spawned, " + d.PropsBlockedByWorm + " spots off a worm's path)",
              seen >= 30 && kinds.Count >= 10 && mountains >= 1 && d.WormsSpawned >= 5);
        Check("v" + v + ": every prop on its own ground (flat / rocky / shore / open), none on a painted feature (" + offContext + " off, " + onArt + " on art) " + bad,
              offContext == 0 && onArt == 0);
        Check("v" + v + ": caravans, balloons and markets stand beside their hosts (" + farFromHost + " alone)", farFromHost == 0);
        Check("v" + v + ": no two keep-outs overlap (" + keepOverlap + ")", keepOverlap == 0);
        Check("v" + v + ": nothing moving touches a prop: worms " + wormIn + ", wanderers " + wandererIn + ", sites " + siteIn, wormIn == 0 && wandererIn == 0 && siteIn == 0);
        Check("v" + v + ": pinned to the ground (rate, y + travel = gy), never mirrored or turned (" + notPinned + ")", notPinned == 0);
        Check("v" + v + ": no copy wears the previous copy's variant of its kind (" + repeat + ")", repeat == 0);
        Object.DestroyImmediate(wb.gameObject);
        DesertDirector.SeedOverride = 0;
    }

    // ---- forced overlap -----------------------------------------------------------------------------------------------------

    static void Forced()
    {
        var wb = Fresh(1, .25f);
        var d = Director(wb);
        Run(wb, 14f);
        d.ClearWorms(); d.ClearItems(); d.ClearProps(); d.HoldProps(1e6f);
        int camp = DesertPropsTuning.Camp, oasis = DesertPropsTuning.Caravan;       // (v1's story: the camp and its caravan)
        double gy = d.Planner.GroundY(0f);
        var a = d.PlantProp(camp, 0f, gy);
        var b = d.PlantProp(oasis, d.PropKeep(camp) * .5f, gy + d.PropKeep(camp) * .3f);
        var c = d.PlantProp(oasis, d.PropKeep(camp) + d.PropKeep(oasis) + .01f, gy);
        Check("a prop cannot be planted into another's keep-out (" + (a != null) + ", into it " + (b != null) + ", beside it " + (c != null) + ")", a != null && b == null && c != null);

        d.ClearProps();
        bool spawned = d.SpawnWorm(1, 0f, false, 0f, true);
        var w = d.Worms.items[0];
        int blockedBefore = d.PropsBlockedByWorm;
        double ahead = w.gy + w.vy * 1.5f;
        float keep = d.PropKeep(DesertPropsTuning.Camp);
        bool clear = d.WormPathClear(w.x + w.vx * 1.5f, ahead, keep);
        int landed = 0;
        for (int i = 0; i < 20; i++)
            if (d.SpawnProp(DesertPropsTuning.Camp, ahead - .02, ahead + .02)) landed++;
        bool onPath = false;
        foreach (var p in d.Props.items)
            if (p.active && Mathf.Abs(p.x - (w.x + w.vx * 1.5f)) < keep) onPath = true;
        Check("no prop is placed on a live worm's path (worm " + spawned + ", path clear " + clear + ", " + landed + " placed, " +
              (d.PropsBlockedByWorm - blockedBefore) + " candidates refused, on the path " + onPath + ")", spawned && !clear && !onPath);

        foreach (int kind in new[] { DesertPropsTuning.Camp, DesertPropsTuning.Caravan })
        {
            d.ClearWorms(); d.ClearProps();
            d.SpawnWorm(kind == DesertPropsTuning.Caravan ? 0 : 1, 0f, false, 0f, true);
            var worm = d.Worms.items[0];
            var prop = d.PlantProp(kind, worm.x, worm.gy + d.PropKeep(kind) + DesertTuning.WormCell[1] * .4f);
            int stopped = d.WormsStoppedByProp;
            bool dived = false, intact = prop != null;
            for (int i = 0; i < 20 * 40 && !dived && prop != null; i++)
            {
                wb.Step(Dt);
                if (worm.active && worm.tier == DesertDirector.WormFading) dived = true;
                intact &= prop.active && prop.dyingT < 0f;
            }
            Check("a worm forced into a " + DesertPropsTuning.Kinds[kind].name + " dives and fades; the prop stands (dived " + dived + ", intact " + intact + ")",
                  prop != null && dived && intact && d.WormsStoppedByProp > stopped);
        }
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- balloons per landing -----------------------------------------------------------------------------------------------

    static void Balloons()
    {
        // v2, the one layout whose story had balloons, has none now (user, 2026-12-01: "frankly get rid of the balloons"): not in its story's
        // kinds, not placed, no strip in its atlas, so neither a story pass nor the opening can put one up (the livery lead never fires)
        var wb = Fresh(2, .25f, false);
        var d = Director(wb);
        bool none = d != null && System.Array.IndexOf(DesertPropsTuning.StoryKinds(2), DesertPropsTuning.Balloon) < 0 && !d.HasPropArt(DesertPropsTuning.Balloon);
        int shown = 0;
        if (d != null) Run(wb, 20f, () => { foreach (var p in d.Props.items) if (p.active && p.kind == DesertPropsTuning.Balloon) shown++; });
        var data = JsonUtility.FromJson<DesertAliveTuning.Data>(File.ReadAllText(ArtDir + "v2/alive.json"));
        int placed = 0;
        foreach (var q in data.props) if (q.kind == "balloon") placed++;
        Check("v2 has no balloons: none in its story's kinds or its atlas, none placed (" + placed + "), none shown (" + shown + ")", none && placed == 0 && shown == 0);
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- spread: no three set pieces in a line ------------------------------------------------------------------------------

    static void Spread()
    {
        int runs = 0, samples = 0, lined = 0; float flattest = float.MaxValue; string bad = "";
        var pts = new List<Vector2>();
        for (int run = 0; run < 6; run++)
        {
            DesertDirector.SeedOverride = 7300 + run * 31;
            var wb = Fresh(2, 1.5f);
            var d = Director(wb);
            if (d == null) continue;
            runs++;
            float u = d.Planner.Tile.TileWidth / DesertAliveTuning.TileW;      // a tile texel in ground units
            int step = 0;
            Run(wb, 75f, () =>
            {
                if (step++ % 10 != 0) return;
                pts.Clear();
                foreach (var p in d.Props.items) if (p.active) pts.Add(new Vector2(p.x, (float)p.gy));
                foreach (var q in d.Sites.items) if (q.active) pts.Add(new Vector2(q.x, (float)q.gy));
                if (pts.Count < 3) return;
                samples++;
                int w;
                float h = BackdropStoryLoopTest.SpreadWorst(pts.ToArray(), 1e9f, BackdropStoryLoopTest.SpreadSpan * u, out w);
                if (w < 0) return;
                flattest = Mathf.Min(flattest, h / u);
                if (h < (BackdropStoryLoopTest.SpreadHeight - .5f) * u) { lined++; if (bad.Length < 200) bad += (h / u).ToString("F0") + " "; }
            });
            Object.DestroyImmediate(wb.gameObject);
        }
        DesertDirector.SeedOverride = 0;
        Check("v2: over " + runs + " seeded runs (" + samples + " samples with 3+ props / sites up) no three stand in a near-straight line within one view (" + lined +
              " lined; the flattest triangle " + (flattest < float.MaxValue ? flattest.ToString("F0") : "-") + " texels high, >= " + BackdropStoryLoopTest.SpreadHeight + ") " + bad,
              runs == 6 && samples > 0 && lined == 0);
    }

    // ---- still frame, allocation ----------------------------------------------------------------------------------------------

    static void Still()
    {
        var wb = Fresh(1, .8f);
        var d = Director(wb);
        Run(wb, 30f);
        d.PlantProp(DesertPropsTuning.Camp, 0f, d.Planner.GroundY(0f));      // (a story loop's people come by once a pass: one planted in view)
        var pos = new List<Vector3>(); var spr = new List<Sprite>();
        foreach (var p in d.Props.items) { pos.Add(p.root.localPosition); spr.Add(p.sr.sprite); }
        for (int i = 0; i < 20; i++) wb.Step(0f);
        bool still = true;
        for (int i = 0; i < d.Props.items.Count; i++) still &= d.Props.items[i].root.localPosition == pos[i] && d.Props.items[i].sr.sprite == spr[i];
        Check("a paused frame (dt 0) is a still frame: props keep their spot and cell", still);
        // (sampled every step: the 8 frames at FrameMs 125 loop once a second, so a prop is back on its first cell after exactly 1 s)
        var before = new Dictionary<BackdropPiece, Sprite>();
        var moved = new HashSet<BackdropPiece>();
        foreach (var p in d.Props.items) if (p.active) before[p] = p.sr.sprite;
        Run(wb, 1f, () => { foreach (var kv in before) if (kv.Key.active && kv.Key.sr.sprite != kv.Value) moved.Add(kv.Key); });
        int animated = moved.Count;
        Check("the props animate from their age (" + animated + " of " + before.Count + " changed cell within 1 s)", animated >= 1);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long used = TestHarness.AllocatedBytes(() => Run(wb, 60f));
        Check("the props allocate nothing per frame (" + used + " bytes)", meter && used >= 0 && used <= 256);
        Object.DestroyImmediate(wb.gameObject);
    }
}
