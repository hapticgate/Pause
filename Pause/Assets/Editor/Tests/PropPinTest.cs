using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// PINNED MEANS PINNED, IN TEXTURE SPACE. Everything standing on a planet world's ground -- the baked and story props, sites, decals,
// the decorative landforms (CoverBoulders: the big mountain / spire / mesa) -- must stay on its own spot of the ground tile's ART, as
// it is DRAWN, whatever the run does. For every planet world and every installed layout this flies the real WorldBackdrop through a
// long run with every speed change in it -- cruise, a blue atom's boost, the boss FightSpeed, the altitude change (the dive, low, the
// climb, AltitudeSpeed's slow pass), a hit-stop, a PAUSE, a camera shake (a hit's / a boss impact's) and jittery frame times -- over
// at least two wraps of the mid tile, and reads each piece's drawn position back through the tile copy's own transform into texels
// of the mid tile's texture. A static piece's texel must not move by more than MaxPx over its life. (The landform used to stand in
// world space and re-create the ground's transform by hand: a camera shake moved the ground and not the mountain.)
//
// And BIG TERRAIN IS AUTHORED: a landform only ever stands at an authored site of the layout (LandformSites: landforms.json), at
// exactly that texel, on every pass of the loop; a site must make sense (wholly on land, inside the tile, clear of every keep-out and
// the gun ground); no layout deals a big piece at random (Desert / Ember mountains, Tide's stacks / cliffs / starship, Frost's and
// Ember's starship).
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod PropPinTest.Run
public static class PropPinTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PIN] PASS  " : "[PIN] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    const float MaxPx = .5f;
    const float Loops = 2.15f;
    static readonly string[] Worlds = { "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    // pools whose pieces walk, swim or fly over the ground on purpose (their own ground place changes): not static
    static readonly string[] MoverFields = { "worms", "wanderers", "riderPool", "birdPool", "beastPool", "birdShadowPool", "creaturePool" };
    // pools that hold BIG terrain dealt at random (dormant on every story layout: must stay empty)
    static readonly string[] BigFields = { "mountains", "bigs" };

    static float clock, secondsLeft;
    static bool live, forceClimb;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb };
            AltitudeChange.BannerOverride = s => { };
            Mapping();
            foreach (string w in Worlds) LongRun(w);
            SitesMakeSense();
            ShippedSites();
        }
        finally
        {
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            AltitudeChange.Reset();
            LandformSites.Override = null;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            CoverBoulders.Dispose();
            CoverBoulders.TestAnyWorld = false;
            foreach (string w in Worlds) BackdropVariants.For(w).Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[PIN] failures: " + fails);
        return fails;
    }

    static int WorldIndex(string world)
    {
        for (int i = 0; i < WorldManager.Worlds.Length; i++) if (WorldManager.Worlds[i].displayName == world) return i;
        return -1;
    }

    static WorldBackdrop Fresh(string world, int variant)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        // the input the override hands AltitudeChange starts at a menu's (not live, level clock 0): Show / Step(0) below already
        // step the new set's pass, and the last run's live input (its clock left past the climb) would end this visit's pass
        // before it began (AltitudePass: arrived past the window, Done -- no altitude change in the whole run)
        live = false; forceClimb = false; clock = 0f; secondsLeft = 100f;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        CoverBoulders.Dispose();
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        var vars = BackdropVariants.For(world);
        vars.Reset();
        vars.Seed(31);
        vars.Force = variant;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    // The DRAWN texel under a world point: through the mid tile copy's own transform into its sprite, in texture px (x from the left,
    // y up from the bottom), wrapped into one tile.
    static Vector2 Texel(BackdropTile mid, Vector3 world)
    {
        var sr = mid.Copy(0);
        var s = sr.sprite;
        Vector3 l = sr.transform.InverseTransformPoint(world);
        float w = s.rect.width, h = s.rect.height;
        float tx = l.x * s.pixelsPerUnit + s.pivot.x, ty = l.y * s.pixelsPerUnit + s.pivot.y;
        return new Vector2(tx - Mathf.Floor(tx / w) * w, ty - Mathf.Floor(ty / h) * h);
    }

    static float Apart(Vector2 a, Vector2 b, BackdropTile mid)
    {
        var r = mid.Copy(0).sprite.rect;
        float dx = a.x - b.x, dy = a.y - b.y;
        dx -= Mathf.Round(dx / r.width) * r.width;
        dy -= Mathf.Round(dy / r.height) * r.height;
        return Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
    }

    static HashSet<BackdropPool> PoolsNamed(BackdropDirector d, string[] names)
    {
        var set = new HashSet<BackdropPool>();
        for (var t = d.GetType(); t != null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (f.FieldType == typeof(BackdropPool) && System.Array.IndexOf(names, f.Name) >= 0 && f.GetValue(d) is BackdropPool p) set.Add(p);
        return set;
    }

    // ---- the shared ground space is the drawn tile's own mapping --------------------------------------------------------------

    static void Mapping()
    {
        var wb = Fresh("Desert", 1);
        var set = wb.Current;
        var mid = CoverBoulders.GroundTile(set);
        float worst = 0f;
        for (int i = 0; i < 300; i++)
        {
            moveBackGround.speed = .2f + (i % 7) * .2f;
            wb.Step(Dt * 3f);
            var r = mid.Copy(0).sprite.rect;
            for (int k = 0; k < 6; k++)
            {
                float tx = (k * .17f + .05f) * r.width, ty = (k * .13f + .1f) * r.height;   // ty from the top
                float x; double gy;
                GroundSpace.FromTexel(mid, set.HalfHeight, tx, ty, r.width, r.height, mid.travel, out x, out gy);
                var drawn = Texel(mid, set.Root.TransformPoint(new Vector3(x, (float)(gy - mid.travel), 0f)));
                worst = Mathf.Max(worst, Apart(drawn, new Vector2(tx, r.height - ty), mid));
                var back = GroundSpace.Texel(mid, set.HalfHeight, x, gy, r.width, r.height);
                worst = Mathf.Max(worst, Apart(new Vector2(back.x, r.height - back.y), new Vector2(tx, r.height - ty), mid));
            }
        }
        Check("GroundSpace maps a texel to the ground point drawn over it, and back (worst " + worst.ToString("0.000") + " px)", worst < .05f);
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- the long run ---------------------------------------------------------------------------------------------------------

    class Life { public Vector2 t0; public float age; public bool mover; }

    static void LongRun(string world)
    {
        int idx = WorldIndex(world);
        var spec = BackdropCatalog.For(world);
        for (int v = 1; v <= Mathf.Max(1, spec.variantSets); v++)
        {
            if (spec.variantSets > 0 && !BackdropVariants.For(world).Installed(v)) continue;
            string tag = world + " v" + v;
            // one authored landform site in the middle of the tile (the shipped layouts author none: this one is the test's)
            LandformSites.Override = s => new LandformSites(new[] { new LandformSites.Site { shape = 1, x = 448f, y = 2048f, reason = "test" } }, 896f, 4096f);
            var wb = Fresh(world, v);
            var set = wb.Current;
            var mid = CoverBoulders.GroundTile(set);
            if (set == null || set.Director == null || mid == null) { Check(tag + " set builds", false); continue; }
            var r = mid.Copy(0).sprite.rect;
            var site = new Vector2(448f / 896f * r.width, (1f - 2048f / 4096f) * r.height);
            var movers = PoolsNamed(set.Director, MoverFields);
            var bigs = PoolsNamed(set.Director, BigFields);
            var props = PoolsNamed(set.Director, new[] { "props" });
            var plan = AltitudeTuning.For(world);
            live = true; forceClimb = false;
            clock = plan.diveAt - AltitudeTuning.WarnSeconds - 4f; secondsLeft = 100f;
            AltitudeSpeed.Enabled = true;
            CoverBoulders.TestAnyWorld = true;

            var cam = Camera.main;
            var lives = new Dictionary<BackdropPiece, Life>();
            var phases = new HashSet<string>();
            float worst = 0f, worstLandform = 0f, worstLandformSite = 0f, peakScale = 1f, worstLegacy = 0f;
            string worstWhat = "-", worstLandformWhen = "-";
            int observed = 0, landformFrames = 0, landformLives = 0, bigDealt = 0;
            CoverBoulder lastBoulder = null; double lastGy = double.NaN;
            Vector2 landform0 = Vector2.zero;
            double travel0 = mid.travel;
            float loop = mid.TileHeight, t = 0f;
            var rng = new System.Random(v * 7 + idx);
            while (mid.travel - travel0 < loop * Loops && t < 900f)
            {
                // the run's speed changes, a phase every few seconds (the pass's own speed holds while it runs)
                float ph = t % 24f;
                string phase;
                Vector3 shake = Vector3.zero;
                bool own = !AltitudeChange.Transitioning && !AltitudeChange.Low;
                Time.timeScale = 1f;
                if (ph < 4f) { phase = "cruise"; if (own) moveBackGround.speed = .6f; }
                else if (ph < 8f) { phase = "boost"; if (own) moveBackGround.speed = 1.4f; }
                else if (ph < 12f) { phase = "fight"; if (own) moveBackGround.speed = BossConfig.FightSpeed; }
                else if (ph < 13f) { phase = "hit-stop"; Time.timeScale = .08f; }
                else if (ph < 14f) { phase = "pause"; Time.timeScale = 0f; }
                else if (ph < 16.5f)
                {
                    // a hit's / a boss impact's camera shake (HitFeedback, BossImpact: the camera itself nudged), while the speed climbs
                    phase = "shake"; shake = new Vector3((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f, 0f) * .35f;
                    if (own) moveBackGround.speed = Mathf.Lerp(.6f, 1.4f, (ph - 14f) / 2.5f);
                }
                else phase = "cruise";
                if (AltitudeChange.Transitioning || AltitudeChange.Low) phase = "altitude " + AltitudeChange.Phase;
                phases.Add(phase.StartsWith("altitude") ? "altitude" : phase);
                if (t > 70f && !forceClimb) { if (AltitudeTuning.LowBoss(world)) forceClimb = true; else clock = Mathf.Max(clock, plan.climbAt); }
                cam.transform.position = new Vector3(0f, 0f, -10f) + shake;
                float dt = Dt * (.6f + .8f * (float)rng.NextDouble());
                // the landforms' own director step and the backdrop's, in either order (script order is not guaranteed)
                bool first = rng.NextDouble() < .5;
                if (first) { CoverBoulders.SpawnAtSites(idx); CoverBoulders.Step(dt * Time.timeScale); }
                wb.Step(dt);
                if (!first) { CoverBoulders.SpawnAtSites(idx); CoverBoulders.Step(dt * Time.timeScale); }
                clock += dt * Time.timeScale;
                secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
                t += dt;
                peakScale = Mathf.Max(peakScale, set.GroundScale);

                // the landform at its authored site, as drawn
                var b = CoverBoulders.First;
                if (b != null && b.State == CoverBoulder.Phase.Live)
                {
                    var tex = Texel(mid, b.GetComponentOnBody().transform.parent.position);
                    if (b != lastBoulder || System.Math.Abs(b.GroundGy - lastGy) > 1e-6) { lastBoulder = b; lastGy = b.GroundGy; landform0 = tex; landformLives++; }
                    landformFrames++;
                    float d = Apart(tex, landform0, mid), ds = Apart(tex, site, mid);
                    if (d > worstLandform) { worstLandform = d; worstLandformWhen = phase + " k=" + set.GroundScale.ToString("0.00") + " t=" + t.ToString("0.0"); }
                    worstLandformSite = Mathf.Max(worstLandformSite, ds);
                    // where the old world-space landform (CoverBoulder.Place before 2026-12-02: k x Pos + the CameraKick's offset, none
                    // here) would have been drawn, read the same way: the "before" of this fix
                    var legacy = Texel(mid, Legacy(b, set));
                    worstLegacy = Mathf.Max(worstLegacy, Apart(legacy, landform0, mid));
                    if (SheetPath != null && world == "Desert" && v == 1) SheetFrame(wb, set, mid, b, phase, t);
                }

                foreach (var pool in set.Director.Pools)
                {
                    if (bigs.Contains(pool)) { foreach (var p in pool.items) if (p.active) bigDealt++; continue; }
                    var l = spec.Find(pool.name);
                    if (string.IsNullOrEmpty(l.pinTo) && pool.name != "mid") continue;
                    bool mover = movers.Contains(pool);
                    foreach (var p in pool.items)
                    {
                        if (!p.active || p.parent != null || mover) { lives.Remove(p); continue; }
                        if (props.Contains(pool) && BigKind(world, p)) bigDealt++;
                        var tex = Texel(mid, p.root.position);
                        Life lf;
                        if (!lives.TryGetValue(p, out lf) || p.age < lf.age) { lives[p] = new Life { t0 = tex, age = p.age }; continue; }
                        lf.age = p.age;
                        observed++;
                        float d = Apart(tex, lf.t0, mid);
                        if (d > worst) { worst = d; worstWhat = pool.Holder.name + "/" + p.root.name + " in " + phase + " k=" + set.GroundScale.ToString("0.00"); }
                    }
                }
            }
            Time.timeScale = 1f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            float loops = (float)((mid.travel - travel0) / loop);
            Check(tag + ": the run crossed " + loops.ToString("0.00") + " loops of the mid tile with every speed change (" + string.Join(", ", phases) + "), ground scale up to " + peakScale.ToString("0.00"),
                  loops >= 2f && phases.Count >= 7 && peakScale > 1.01f);
            Check(tag + ": every pinned piece stays on its texel of the ground (worst " + worst.ToString("0.000") + " px, " + worstWhat + "; " + observed + " observations)", worst <= MaxPx && observed > 0);
            Check(tag + ": the landform stays on its texel through every speed change and shake (worst " + worstLandform.ToString("0.000") + " px, " + worstLandformWhen + ")", worstLandform <= MaxPx && landformFrames > 0);
            Debug.Log("[PIN] " + tag + ": before the fix the world-space landform slid " + worstLegacy.ToString("0.0") + " px off its ground in this run");
            if (world == "Desert" && v == 1) LegacyDesert = worstLegacy;
            Check(tag + ": the landform stands at its authored site on every pass (" + landformLives + " passes, off by " + worstLandformSite.ToString("0.000") + " px)", landformLives >= 2 && worstLandformSite <= MaxPx);
            Check(tag + ": no big terrain is dealt at random (" + bigDealt + " piece-frames)", bigDealt == 0);
            CoverBoulders.Dispose();
            LandformSites.Override = null;
            Object.DestroyImmediate(wb.gameObject);
        }
    }

    // The old placement: a world-space object at k x Pos (+ the CameraKick's Applied, zero here), not under the camera-following root.
    static Vector3 Legacy(CoverBoulder b, BackdropSet set)
    {
        float k = set.GroundScale;
        return new Vector3(b.Pos.x * k, b.Pos.y * k, 0f);
    }
    public static float LegacyDesert;

    // ---- the still sheet (PAUSE_PIN_SHEET=<png path>): the same mountain over the ground, before / after, at two moments ----------

    static string SheetPath => System.Environment.GetEnvironmentVariable("PAUSE_PIN_SHEET");
    static readonly List<Texture2D> shots = new List<Texture2D>();
    static readonly List<string> shotNotes = new List<string>();
    static float lastShot = -10f;

    static void SheetFrame(WorldBackdrop wb, BackdropSet set, BackdropTile mid, CoverBoulder b, string phase, float t)
    {
        if (shots.Count >= 4 || phase != "shake" || t - lastShot < 1.2f || b.Age < CoverBoulder.EmergeSeconds) return;
        if (Mathf.Abs(b.Pos.y) > set.HalfHeight * .5f) return;
        lastShot = t;
        var tr = b.GetComponentOnBody().transform.parent;
        Vector3 after = tr.position;
        var parent = tr.parent;
        tr.SetParent(null, true);
        tr.position = Legacy(b, set);
        shots.Add(Shot(after));
        tr.SetParent(parent, true);
        tr.position = after;
        shots.Add(Shot(after));
        shotNotes.Add(phase + " at speed " + moveBackGround.speed.ToString("0.00") + ", t " + t.ToString("0.0") + " s");
        if (shots.Count == 4) WriteSheet();
    }

    const int ShotPx = 360;
    // the camera's view round `at`, ShotPx square, as drawn
    static Texture2D Shot(Vector3 at)
    {
        var cam = Camera.main;
        var rt = RenderTexture.GetTemporary(1080, 2400, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        RenderTexture.active = rt;
        var full = new Texture2D(1080, 2400, TextureFormat.RGB24, false);
        full.ReadPixels(new Rect(0, 0, 1080, 2400), 0, 0);
        full.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        // the window centred on the mountain's ground site (the ground's own place under the camera's rest, without the shake)
        Vector3 vp = cam.WorldToViewportPoint(at);
        int cx = Mathf.Clamp(Mathf.RoundToInt(vp.x * 1080f), 300, 780), cy = Mathf.Clamp(Mathf.RoundToInt(vp.y * 2400f), 300, 2100);
        var crop = new Texture2D(ShotPx, ShotPx, TextureFormat.RGB24, false);
        int src = 600;
        for (int y = 0; y < ShotPx; y++)
            for (int x = 0; x < ShotPx; x++)
                crop.SetPixel(x, y, full.GetPixel(cx - src / 2 + x * src / ShotPx, cy - src / 2 + y * src / ShotPx));
        crop.Apply();
        Object.DestroyImmediate(full);
        return crop;
    }

    static void WriteSheet()
    {
        int gap = 8, w = ShotPx * 2 + gap * 3, h = ShotPx * 2 + gap * 3;
        var sheet = new Texture2D(w, h, TextureFormat.RGB24, false);
        var bg = new Color(.08f, .08f, .1f);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) sheet.SetPixel(x, y, bg);
        for (int i = 0; i < 4; i++)
        {
            int col = i % 2, row = 1 - i / 2;   // row 0 (top): the first moment; left: before, right: after
            int ox = gap + col * (ShotPx + gap), oy = gap + row * (ShotPx + gap);
            for (int y = 0; y < ShotPx; y++) for (int x = 0; x < ShotPx; x++) sheet.SetPixel(ox + x, oy + y, shots[i].GetPixel(x, y));
        }
        sheet.Apply();
        System.IO.File.WriteAllBytes(SheetPath, sheet.EncodeToPNG());
        Debug.Log("[PIN] sheet " + SheetPath + ": top " + shotNotes[0] + ", bottom " + shotNotes[1] + " (left before, right after)");
    }

    // a big kind dealt into a world's props pool (Frost's / Ember's crashed starship)
    static bool BigKind(string world, BackdropPiece p)
    {
        if (world == "Frost") return p.kind == System.Array.IndexOf(FrostPropsTuning.Names, "starship");
        if (world == "Ember") return p.kind == EmberPropsTuning.Starship;
        return false;
    }

    // ---- a site must make sense ------------------------------------------------------------------------------------------------

    static void SitesMakeSense()
    {
        // Desert v1 (the Erg Edge): a site's foot must be wholly on land, inside the tile, off every keep-out and the gun ground
        var wb = Fresh("Desert", 1);
        var set = wb.Current;
        int idx = WorldIndex("Desert");
        var mid = CoverBoulders.GroundTile(set);
        var plan = set.Director.GroundPlan;
        var guns = set.Director.Guns;
        float tw = 896f, th = 4096f;
        // find, by the mask, a water spot, a free land spot; the gun ground's first disc
        Vector2 water = new Vector2(-1f, -1f), land = new Vector2(-1f, -1f);
        float rW = CoverBoulders.WidthOf(idx, 0) * .5f * LandformSites.CoreShare;
        for (float ty = 400f; ty < th - 400f && (water.x < 0f || land.x < 0f); ty += 37f)
            for (float tx = 200f; tx < tw - 200f; tx += 23f)
            {
                float x; double gy;
                GroundSpace.FromTexel(mid, set.HalfHeight, tx, ty, tw, th, mid.travel, out x, out gy);
                float wet = plan.Match(x, gy, rW, rW, CoverBoulderTable.For(idx).notOn);
                var probe = new LandformSites(new[] { new LandformSites.Site { shape = 0, x = tx, y = ty, reason = "probe" } }, tw, th);
                if (water.x < 0f && wet >= .999f) water = new Vector2(tx, ty);
                if (land.x < 0f && probe.Problem(set, idx, 0) == null) land = new Vector2(tx, ty);
            }
        Check("Desert v1: the mask has a painted / built spot and a clear land spot to test with", water.x >= 0f && land.x >= 0f);
        var g = guns != null && guns.Count > 0 ? guns.Discs[0] : null;
        var bad = new List<LandformSites.Site>
        {
            new LandformSites.Site { shape = 0, x = land.x, y = land.y, reason = "fine" },
            new LandformSites.Site { shape = 0, x = water.x, y = water.y, reason = "on the painted knoll" },
            new LandformSites.Site { shape = 0, x = 20f, y = land.y, reason = "across the side seam" },
            new LandformSites.Site { shape = 0, x = land.x, y = 15f, reason = "across the wrap" },
            new LandformSites.Site { shape = 0, x = land.x, y = land.y, reason = "" },
            new LandformSites.Site { shape = 0, x = g != null ? g.x / guns.TileW * tw : land.x, y = g != null ? g.y / guns.TileH * th : land.y, reason = "on a gun pit" },
        };
        var sites = new LandformSites(bad.ToArray(), tw, th);
        string[] why = new string[sites.Count];
        for (int i = 0; i < sites.Count; i++) why[i] = sites.Problem(set, idx, i);
        Check("a site wholly on clear land is fine (" + (why[0] ?? "ok") + ")", why[0] == null);
        Check("a site on ground its kind may not stand on (a painted feature, built ground) is refused (" + why[1] + ")", why[1] != null);
        Check("a site across the tile's side seam is refused (" + why[2] + ")", why[2] != null);
        Check("a site across the loop's wrap is refused (" + why[3] + ")", why[3] != null);
        Check("a site with no story reason is refused (" + why[4] + ")", why[4] != null);
        Check("a site on the story's gun ground is refused (" + why[5] + ")", g == null || why[5] != null);
        // a painted keep-out (the knoll / the carcass / the camp: the planner's KeepOut or a live story prop) refuses it too
        bool keepRefused = true; int keepTried = 0;
        for (float ty = 300f; ty < th - 300f && keepTried < 6; ty += 11f)
            for (float tx = 200f; tx < tw - 200f && keepTried < 6; tx += 13f)
            {
                float x; double gy;
                GroundSpace.FromTexel(mid, set.HalfHeight, tx, ty, tw, th, mid.travel, out x, out gy);
                if (plan.KeepOut == null || !plan.KeepOut(x, gy, rW, rW)) continue;
                keepTried++;
                var s1 = new LandformSites(new[] { new LandformSites.Site { shape = 0, x = tx, y = ty, reason = "on the knoll" } }, tw, th);
                keepRefused &= s1.Problem(set, idx, 0) != null;
                ty += 300f;
            }
        Check("a site on a painted keep-out is refused (" + keepTried + " tried)", keepRefused);
        // only at its site, and never at random: with no site the director never puts one up, however long it runs
        LandformSites.Override = s => null;
        CoverBoulders.Dispose();
        CoverBoulders.SitesOf(null);
        int before = CoverBoulders.Spawned;
        for (int i = 0; i < 3000; i++) { wb.Step(Dt); CoverBoulders.SpawnAtSites(idx); CoverBoulders.Step(Dt); }
        Check("a layout with no authored site never gets a landform (" + (CoverBoulders.Spawned - before) + ")", CoverBoulders.Spawned == before);
        LandformSites.Override = null;
        Object.DestroyImmediate(wb.gameObject);
    }

    // Every shipped layout's landforms.json (none today) holds only sites that make sense.
    static void ShippedSites()
    {
        int checkedSites = 0, problems = 0, layouts = 0;
        foreach (string world in Worlds)
        {
            var spec = BackdropCatalog.For(world);
            for (int v = 1; v <= spec.variantSets; v++)
            {
                if (!BackdropVariants.For(world).Installed(v)) continue;
                var t = Resources.Load<TextAsset>(BackdropCatalog.TileFolder(world, v) + LandformSites.File);
                if (t == null) continue;
                layouts++;
                var wb = Fresh(world, v);
                var sites = LandformSites.Load(wb.Current);
                for (int i = 0; sites != null && i < sites.Count; i++)
                {
                    checkedSites++;
                    string why = sites.Problem(wb.Current, WorldIndex(world), i);
                    if (why != null) { problems++; Debug.Log("[PIN] " + world + " v" + v + " landform site " + i + ": " + why); }
                }
                Object.DestroyImmediate(wb.gameObject);
            }
        }
        Check("every shipped landform site makes sense (" + checkedSites + " sites in " + layouts + " layouts, " + problems + " problems)", problems == 0);
    }
}
