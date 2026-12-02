using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// WorldBackdropTest: the Space backdrop (atlas, tiers, the watched director run, discs, Luna, turning bodies).
public static partial class WorldBackdropTest
{
    // -------------------------------------------------------------- space --

    [System.Serializable] class AtlasRect { public string n; public int x, y, w, h; }
    [System.Serializable] class AtlasManifest { public AtlasRect[] sprites; }

    // Space's atlas cells are variants, cut so each sprite pivots on its art:
    // a variant never hops and a rotation turns in place. Planets, stations
    // and the rest are centred on their bounding box, galaxies on their
    // bright core and wisps on their mass (those two spin).
    static void CheckSpaceAtlas()
    {
        string dir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
        var rects = new Dictionary<string, string>();
        foreach (string atlas in new[] { "anim", "fx" })
        {
            var px = ReadPixels(dir + atlas + ".png");
            int w = ReadW, h = ReadH;
            var m = JsonUtility.FromJson<AtlasManifest>(File.ReadAllText(dir + atlas + ".json"));
            float worst = 0f;
            string worstName = "";
            bool inside = true, unique = true;
            foreach (var r in m.sprites)
            {
                if (r.x < 0 || r.y < 0 || r.x + r.w > w || r.y + r.h > h) { inside = false; continue; }
                string key = atlas + ":" + r.x + "," + r.y + "," + r.w + "," + r.h;
                if (rects.ContainsKey(key)) unique = false;
                rects[key] = r.n;

                int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                double mass = 0, mx = 0, my = 0;
                var lum = new List<float>();
                for (int y = 0; y < r.h; y++)
                    for (int x = 0; x < r.w; x++)
                    {
                        Color c = px[(r.y + y) * w + r.x + x];
                        if (c.a <= 0f) continue;
                        x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                        y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                        mass += c.a; mx += c.a * (x + 0.5); my += c.a * (y + 0.5);
                        lum.Add((c.r + c.g + c.b) * c.a);
                    }
                if (x1 < 0) { Check("Space " + r.n + " has art in its rect", false); continue; }
                Vector2 centre = new Vector2((x0 + x1 + 1) * 0.5f, (y0 + y1 + 1) * 0.5f);
                if (r.n.StartsWith("wisp")) centre = new Vector2((float)(mx / mass), (float)(my / mass));
                else if (r.n.StartsWith("galaxy"))
                {
                    lum.Sort();
                    float cut = lum[Mathf.Max(0, lum.Count - 400)];
                    double n = 0, cx = 0, cy = 0;
                    for (int y = 0; y < r.h; y++)
                        for (int x = 0; x < r.w; x++)
                        {
                            Color c = px[(r.y + y) * w + r.x + x];
                            if (c.a <= 0f || (c.r + c.g + c.b) * c.a < cut) continue;
                            n++; cx += x + 0.5; cy += y + 0.5;
                        }
                    centre = new Vector2((float)(cx / n), (float)(cy / n));
                }
                float off = Mathf.Max(Mathf.Abs(centre.x - r.w * 0.5f), Mathf.Abs(centre.y - r.h * 0.5f));
                if (off > worst) { worst = off; worstName = r.n; }

                // Stars are pinpoints and streaks thin lines, not 256 px cells.
                if (r.n == "star" || r.n == "dot")
                    Check("Space " + r.n + " is a pinpoint sprite (" + r.w + "x" + r.h + " px)", r.w <= 32 && r.h <= 32);
                if (r.n == "streak")
                    Check("Space streak is a thin line (" + r.w + "x" + r.h + " px)", r.h <= 12 && r.w >= 4 * r.h);
            }
            Check("Space/" + atlas + " sprite rects lie inside the texture", inside);
            Check("Space/" + atlas + " has no two names on one rect (cells are variants, not padded flipbooks)", unique);
            Check("Space/" + atlas + " art is centred in every sprite rect (worst " + worst.ToString("F1") + " px, " +
                  worstName + ")", worst <= 2f);
        }
    }

    // The depth tiers themselves: farther = smaller, slower, dimmer, hazier
    // and sorted behind; most planets far away, near ones rare.
    static void CheckSpaceTiers()
    {
        var spec = BackdropCatalog.For("Space");
        var tiers = SpaceDirector.Tiers;
        bool mono = true;
        int total = 0;
        for (int i = 0; i < tiers.Length; i++)
        {
            total += tiers[i].weight;
            if (i == 0) continue;
            var a = tiers[i - 1];
            var b = tiers[i];
            if (!(a.scale < b.scale && a.light < b.light && a.clarity <= b.clarity &&
                  spec.Rate(a.layer) < spec.Rate(b.layer) && spec.Order(a.layer) < spec.Order(b.layer) &&
                  spec.Rate(a.planetLayer) < spec.Rate(b.planetLayer) &&
                  spec.Order(a.planetLayer) < spec.Order(b.planetLayer))) mono = false;
        }
        Check("Space depth tiers grow, speed up and brighten strictly far -> near", mono);

        // Parallax follows distance, not drawn size: the biggest planet is
        // still far slower than (and sorted behind) the farthest station or
        // rock, and no faster than a crawl next to the gameplay scroll.
        var nearest = tiers[tiers.Length - 1];
        float planetMax = spec.Rate(nearest.planetLayer), structureMin = spec.Rate(tiers[0].layer);
        Check("Space planets parallax slower than every station / rock (largest planet " + planetMax +
              " <= " + BackdropCatalog.MaxPlanetRate + ", < a third of the farthest structure's " + structureMin + ")",
              planetMax <= BackdropCatalog.MaxPlanetRate && planetMax * 3f < structureMin &&
              spec.Order(nearest.planetLayer) < spec.Order(tiers[0].layer));
        Check("Space planets sit in front of the sky and stars",
              spec.Rate(tiers[0].planetLayer) > spec.Rate("stars") &&
              spec.Rate("stars") > spec.Rate("sky"));
        // The biggest planet tier, on a 12.4 u tall view, at a mid-run HUD
        // speed of 30: how long from its top edge entering to it being gone.
        float bigPlanet = nearest.scale * 1.25f;
        float seconds = (12.4f + bigPlanet) / (planetMax * WorldBackdrop.ScrollVelocity(0.30f));
        Check("Space's largest planet stays in view a long time (" + seconds.ToString("F0") + " s at speed 30 >= 45 s)",
              seconds >= 45f);
        float farShare = (tiers[0].weight + tiers[1].weight) / (float)total;
        float nearShare = tiers[tiers.Length - 1].weight / (float)total;
        Check("Space random planets remain mostly far away (two farthest tiers " + farShare.ToString("F2") +
              " >= 0.7, nearest " + nearShare.ToString("F2") + " <= 0.10)", farShare >= 0.7f && nearShare <= 0.10f);
        float nearRate = spec.Rate(tiers[tiers.Length - 1].layer);
        Check("Space bodies stay far behind the ship's own depth (nearest tier rate " + nearRate + " <= 0.15)",
              nearRate <= 0.15f);
    }

    // Watched over the long run: what each set piece looked like at spawn.
    class Seen { public Sprite sprite; public float age; }
    static readonly Dictionary<BackdropPiece, Seen> spaceSeen = new Dictionary<BackdropPiece, Seen>();
    static readonly List<BackdropPiece> spaceActive = new List<BackdropPiece>();
    const int SpaceKinds = 4;
    static float[,] sizeMin, sizeMax, valueMin, valueMax;
    static int[] planetsPerTier;
    static int spriteSwaps, overlaps, crossings, depthErrors, tierMismatches, bodiesSeen, maxGroupsInView;
    static float planetRateMax, structureRateMin;

    static void SpaceWatchReset()
    {
        int t = SpaceDirector.Tiers.Length;
        spaceSeen.Clear();
        sizeMin = new float[SpaceKinds, t]; sizeMax = new float[SpaceKinds, t];
        valueMin = new float[SpaceKinds, t]; valueMax = new float[SpaceKinds, t];
        for (int k = 0; k < SpaceKinds; k++)
            for (int i = 0; i < t; i++)
            {
                sizeMin[k, i] = valueMin[k, i] = float.MaxValue;
                sizeMax[k, i] = valueMax[k, i] = -1f;
            }
        planetsPerTier = new int[t];
        spriteSwaps = overlaps = crossings = depthErrors = tierMismatches = bodiesSeen = maxGroupsInView = 0;
        planetRateMax = 0f;
        structureRateMin = float.MaxValue;
    }

    static void SpaceWatch(SpaceDirector d, BackdropSet set, bool checkOverlap)
    {
        // A set piece keeps the variant it spawned with for its whole life
        // (its age restarting marks a new life in a recycled pool slot).
        foreach (var pool in d.SetPieces)
            foreach (var p in pool.items)
            {
                if (!p.active) { spaceSeen.Remove(p); continue; }
                Seen s;
                if (!spaceSeen.TryGetValue(p, out s) || p.age < s.age)
                {
                    spaceSeen[p] = new Seen { sprite = p.sr.sprite, age = p.age };
                    if (d.Bodies.Contains(pool)) NoteBody(p, set.Spec);
                }
                else
                {
                    if (p.frames == null && p.sr.sprite != s.sprite) spriteSwaps++;
                    s.age = p.age;
                }
            }
        if (!checkOverlap) return;

        // No two bodies of one depth class overlap, unless one is the other's
        // own moon / station. A structure crossing a planet is fine -- it is
        // far nearer -- provided it draws in front and moves faster.
        spaceActive.Clear();
        foreach (var pool in d.Bodies)
            foreach (var p in pool.items) if (p.active) spaceActive.Add(p);
        int groups = 0;
        for (int i = 0; i < spaceActive.Count; i++)
        {
            var a = spaceActive[i];
            if (a.parent == null && Mathf.Abs(a.y) < set.HalfHeight) groups++;
            Bounds ba = a.sr.bounds;
            for (int j = i + 1; j < spaceActive.Count; j++)
            {
                var b = spaceActive[j];
                if (SpaceDirector.Group(a) == SpaceDirector.Group(b)) continue;
                Bounds bb = b.sr.bounds;
                if (!(ba.min.x < bb.max.x && bb.min.x < ba.max.x && ba.min.y < bb.max.y && bb.min.y < ba.max.y)) continue;
                bool pa = SpaceDirector.InPlanetClass(a), pb = SpaceDirector.InPlanetClass(b);
                if (pa == pb) { overlaps++; continue; }
                var planet = pa ? a : b;
                var structure = pa ? b : a;
                crossings++;
                if (!(structure.sr.sortingOrder > planet.sr.sortingOrder && structure.rate > planet.rate)) depthErrors++;
            }
        }
        maxGroupsInView = Mathf.Max(maxGroupsInView, groups);
    }

    static void NoteBody(BackdropPiece p, BackdropCatalog.Spec spec)
    {
        bodiesSeen++;
        var tier = SpaceDirector.Tiers[p.tier];
        if (p.kind == SpaceDirector.Planet) planetsPerTier[p.tier]++;
        sizeMin[p.kind, p.tier] = Mathf.Min(sizeMin[p.kind, p.tier], p.size);
        sizeMax[p.kind, p.tier] = Mathf.Max(sizeMax[p.kind, p.tier], p.size);
        float v = Value(p.color);
        valueMin[p.kind, p.tier] = Mathf.Min(valueMin[p.kind, p.tier], v);
        valueMax[p.kind, p.tier] = Mathf.Max(valueMax[p.kind, p.tier], v);
        // Rate and sorting come from the tier's layer for the body's depth
        // class; a companion shares its planet's.
        bool planetClass = SpaceDirector.InPlanetClass(p);
        string layer = SpaceDirector.LayerOf(p.tier, planetClass);
        if (planetClass) planetRateMax = Mathf.Max(planetRateMax, p.rate);
        else structureRateMin = Mathf.Min(structureRateMin, p.rate);
        if (!Mathf.Approximately(p.rate, spec.Rate(layer))) tierMismatches++;
        // (a near planet and its moon sit NearPlanetSink under planet_near, so the story sites draw over every planet: SpaceSites)
        int expectOrder = spec.Order(layer) + (planetClass && p.tier == SpaceDirector.Tiers.Length - 1 ? SpaceDirector.NearPlanetSink : 0);
        if (Mathf.Abs(p.sr.sortingOrder - expectOrder) > 4) tierMismatches++;
        if (p.parent != null && (p.parent.tier != p.tier || p.parent.rate != p.rate || p.size >= p.parent.size))
            tierMismatches++;
    }

    static void SpaceWatchReport()
    {
        int tiers = SpaceDirector.Tiers.Length;
        Check("Space set pieces keep the sprite they spawned with (" + spriteSwaps + " swaps)", spriteSwaps == 0);
        Check("Space bodies of one depth class never overlap over a 20-minute run (" + overlaps +
              " overlapping samples, at most " + maxGroupsInView + " in view at once)",
              overlaps == 0 && maxGroupsInView <= 5);
        Check("Space structures crossing a planet draw in front of it and move faster (" + crossings +
              " crossing samples, " + depthErrors + " wrong)", depthErrors == 0);
        Check("Space planets in the run all parallax slower than every station / rock (fastest planet " +
              planetRateMax + " < slowest structure " + structureRateMin + ")", planetRateMax < structureRateMin);
        Check("Space bodies take rate and sorting from their depth tier (" + tierMismatches + " mismatches in " +
              bodiesSeen + " bodies)", tierMismatches == 0 && bodiesSeen >= 40);

        // Within a kind, every body of a farther tier is smaller and dimmer
        // than every body of a nearer one.
        bool mono = true;
        string seen = "";
        for (int k = 0; k < SpaceKinds; k++)
        {
            int last = -1, count = 0;
            for (int t = 0; t < tiers; t++)
            {
                if (sizeMax[k, t] < 0f) continue;
                count++;
                if (last >= 0 && !(sizeMax[k, last] < sizeMin[k, t] && valueMax[k, last] < valueMin[k, t])) mono = false;
                last = t;
            }
            seen += (k > 0 ? "/" : "") + count;
        }
        Check("Space farther tier => smaller and dimmer, per kind (tiers seen: planet/station/planetoid/moon " +
              seen + ")", mono);

        int planets = 0;
        foreach (int n in planetsPerTier) planets += n;
        int far = planetsPerTier[0] + planetsPerTier[1], near = planetsPerTier[tiers - 1];
        // Authored hero beats add guaranteed near planets on top of the
        // random tier distribution. Far planets must still be the plurality,
        // while enough near planets appear to define the world's scale.
        Check("Space keeps a far-field majority plus recurring hero planets (" + far + " far, " + near +
              " near of " + planets + ")", planets >= 20 && far >= 0.40f * planets &&
              near >= 0.15f * planets && near <= 0.40f * planets);
    }

    // ------------------------------------------------- Space: turning bodies --

    // SpaceDirector.DiscOf assumes each sphere's disc fills its centred cut
    // less a small border; a re-cut that broke that would turn the surface
    // about the wrong centre, or slide it over the rim halo.
    static void CheckSpaceDiscs()
    {
        string dir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
        float worst = 0f;
        string worstName = "-";
        int spheres = 0;
        foreach (string atlas in new[] { "anim", "fx" })
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(dir + atlas + ".png"));
            var px = tex.GetPixels();
            int w = tex.width;
            var m = JsonUtility.FromJson<AtlasManifest>(File.ReadAllText(dir + atlas + ".json"));
            foreach (var r in m.sprites)
            {
                var s = Sprite.Create(tex, new Rect(r.x, r.y, r.w, r.h), new Vector2(0.5f, 0.5f), 100f);
                s.name = r.n;
                if (SpaceDirector.IsSphere(s))
                {
                    spheres++;
                    Vector4 d = SpaceDirector.DiscOf(s);
                    int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                    for (int y = 0; y < r.h; y++)
                        for (int x = 0; x < r.w; x++)
                            if (px[(r.y + y) * w + r.x + x].a >= 0.5f)
                            {
                                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                                y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                            }
                    // measured disc, atlas pixels
                    var got = new Vector4(r.x + (x0 + x1 + 1) / 2f, r.y + (y0 + y1 + 1) / 2f,
                                          (x1 - x0 + 1) / 2f, (y1 - y0 + 1) / 2f);
                    var want = new Vector4(d.x * w, d.y * tex.height, d.z * w, d.w * tex.height);
                    float err = Mathf.Max(Mathf.Max(Mathf.Abs(got.x - want.x), Mathf.Abs(got.y - want.y)),
                                          Mathf.Max(Mathf.Abs(got.z - want.z), Mathf.Abs(got.w - want.w)));
                    if (x1 < 0) err = 999f;
                    if (err > worst) { worst = err; worstName = r.n; }
                }
                Object.DestroyImmediate(s);
            }
            Object.DestroyImmediate(tex);
        }
        Check("Space spheres' discs fill their centred cuts (" + spheres + " spheres, worst " + worstName + " off by " +
              worst.ToString("F1") + " px <= 2)", spheres >= 12 && worst <= 2f);
    }

    static BackdropPiece FirstSphere(SpaceDirector d, int kind)
    {
        foreach (var pool in d.Bodies)
            foreach (var p in pool.items)
                if (p.active && p.planet && p.kind == kind && p.parent == null) return p;
        return null;
    }

    // Space bodies play their atlas sequences on scaled time; the sky draws seamlessly, and none of it allocates.
    // The luna moon (SpaceDirector.LunaCell, the app icon's moon): its full and pre-shrunk sprites load, their discs sit
    // where DiscOf turns the surface, and in a run it orbits a planet as a turning sphere at LunaScale x a rock moon.
    static void CheckSpaceLuna()
    {
        string dir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
        string spaceArt = BackdropCatalog.Folder("Space");
        foreach (string cell in new[] { SpaceDirector.LunaCell, SpaceDirector.LunaCell + "_mini" })
        {
            var loaded = Resources.Load<Sprite>(spaceArt + cell);
            Check("luna: " + cell + " loads and is a turning sphere", loaded != null && SpaceDirector.IsSphere(loaded));
            if (!File.Exists(dir + cell + ".png")) continue;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(dir + cell + ".png"));
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = cell;
            var px = tex.GetPixels();
            int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                    if (px[y * tex.width + x].a >= 0.5f)
                    {
                        x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                        y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    }
            Vector4 d = SpaceDirector.DiscOf(s);
            var got = new Vector4((x0 + x1 + 1) / 2f, (y0 + y1 + 1) / 2f, (x1 - x0 + 1) / 2f, (y1 - y0 + 1) / 2f);
            var want = new Vector4(d.x * tex.width, d.y * tex.height, d.z * tex.width, d.w * tex.height);
            float err = x1 < 0 ? 999f : Mathf.Max(Mathf.Max(Mathf.Abs(got.x - want.x), Mathf.Abs(got.y - want.y)),
                                                  Mathf.Max(Mathf.Abs(got.z - want.z), Mathf.Abs(got.w - want.w)));
            Check("luna: " + cell + " disc matches DiscOf within 2 px (" + err.ToString("0.0") + ")", err <= 2f);
            Object.DestroyImmediate(s);
            Object.DestroyImmediate(tex);
        }

        var go = new GameObject("~SpaceLunaTest");
        var wb = go.AddComponent<WorldBackdrop>();
        bool wasForced = SpaceDirector.ForceLuna;
        try
        {
            Time.timeScale = 1f;
            moveBackGround.speed = 0.2f;
            SpaceDirector.ForceLuna = true;
            wb.Show("Space", false);
            var sd = wb.Current != null ? wb.Current.Director as SpaceDirector : null;
            if (sd == null) { Check("luna: Space backdrop runs the SpaceDirector", false); return; }
            BackdropPiece seen = null;
            const float step = 1f / 30f;
            for (int i = 0; i < 600 * 30 && seen == null; i++)
            {
                moveBackGround.speed = Mathf.Repeat(i * 0.0002f, 0.62f);
                wb.Step(step);
                foreach (var pool in sd.Bodies)
                    foreach (var p in pool.items)
                        if (p.active && p.parent != null && p.sr.sprite != null &&
                            (p.sr.sprite == sd.Luna || p.sr.sprite == sd.LunaMini)) seen = p;
            }
            Check("luna: with ForceLuna a moon companion draws the luna art within ten minutes", seen != null);
            if (seen == null) return;
            Check("luna: it orbits its planet and its surface turns (sphere shader, turn rate " + seen.turnRate.ToString("0.000") + ")",
                  seen.kind == SpaceDirector.Moon && seen.parent.kind == SpaceDirector.Planet && seen.planet &&
                  seen.turnRate != 0f && seen.spin != 0f);
            float rockMoonMin = SpaceDirector.KindWidth(SpaceDirector.Moon) * 0.6f * 0.9f;
            Check("luna: drawn at LunaScale x a rock moon (" + seen.size.ToString("0.00") + " u, rock moons from " + rockMoonMin.ToString("0.00") + ")",
                  seen.size >= rockMoonMin * SpaceDirector.LunaScale - 1e-3f);
            float turn0 = seen.turn;
            for (int i = 0; i < 30 && seen.active; i++) wb.Step(step);
            Check("luna: its surface keeps turning", !seen.active || seen.turn != turn0);
        }
        finally
        {
            SpaceDirector.ForceLuna = wasForced;
            Object.DestroyImmediate(go);
        }
    }

    static void CheckSpaceMotion()
    {
        var go = new GameObject("~SpaceMotionTest");
        var wb = go.AddComponent<WorldBackdrop>();
        try
        {
            Time.timeScale = 1f;
            moveBackGround.speed = 0.2f;
            wb.Show("Space", false);
            var sd = wb.Current != null ? wb.Current.Director as SpaceDirector : null;
            Check("Space backdrop runs the SpaceDirector", sd != null);
            if (sd == null) return;
            string spaceArt = BackdropCatalog.Folder("Space");
            bool asteroidSprites = true;
            for (int i = 0; i < 3; i++)
                asteroidSprites &= Resources.Load<Sprite>(spaceArt + "asteroid_" + i.ToString("00")) != null;
            Check("Space loads three separate asteroid sprites", asteroidSprites);
            bool effectFrames = wb.Current.AsteroidFx != null;
            for (int i = 0; i < 3 && effectFrames; i++)
                effectFrames &= wb.Current.AsteroidFx.Frames("asteroidfx" + i).Length >= 4;
            Check("Space gives every still asteroid at least four smoke/light frames", effectFrames);

            var sky = wb.Current.Tiles[0];
            Check("Space sky draws through the wrap cross-fade shader",
                  sky.WrapMaterial != null && sky.WrapMaterial.shader.name == "Pause/BackdropSkyWrap");
            Check("Space sky uses the run's selected variant and half-turn",
                  sky.SpriteName == SpaceSkySelection.Texture && sky.HalfTurn == SpaceSkySelection.HalfTurn);

            BackdropPiece planet = null;
            foreach (var pool in sd.Bodies)
                foreach (var p in pool.items)
                    if (p.active && p.kind == SpaceDirector.Planet && p.parent == null) planet = p;
            Check("Space opens on a continuously turning giant", planet != null && planet.planet &&
                  planet.turnRate != 0f && planet.frames == null);
            if (planet == null) return;

            const float dt = 1f / 60f;
            bool smooth = true;
            Sprite s0 = planet.sr.sprite;
            float turn0 = planet.turn;
            for (int i = 0; i < 180 && planet.active; i++)
            {
                float before = planet.turn;
                wb.Step(dt);
                if (!planet.active) break;
                if (planet.sr.sprite != s0 ||
                    Mathf.Abs(planet.turn - before - planet.turnRate * dt) > 1e-5f) smooth = false;
            }
            Check("Space giant turns smoothly without sprite jumps", smooth &&
                  Mathf.Abs(planet.turn - turn0) > 0.1f);

            Time.timeScale = 0f;
            float frozen = planet.turn;
            for (int i = 0; i < 60; i++) wb.Step(dt);
            Check("Space giant holds its rotation while timeScale = 0", planet.turn == frozen);
            Time.timeScale = 1f;

            // A long run: every sphere turns.
            const float step = 1f / 30f;
            int spheres = 0, still = 0, purplePlanets = 0;
            int outpostViews = 0, outpostStill = 0, outpostNear = 0, debrisViews = 0, debrisStill = 0;
            bool twinkleAnimated = false, blinkClockAdvances = false;
            float blinkFirst = sd.BlinkMaterial != null ? sd.BlinkMaterial.GetFloat("_Blink") : 0f;
            Sprite twinkleFirst = sd.Twinkles != null ? sd.Twinkles.items[0].sr.sprite : null;
            BackdropPiece watchedRock = null;
            Sprite rockImage = null, effectImage = null;
            bool rockStill = true, effectsAdvance = false;
            float rockAge = 0f;
            for (int i = 0; i < 300 * 30; i++)
            {
                moveBackGround.speed = Mathf.Repeat(i * 0.0002f, 0.62f);
                wb.Step(step);
                if (!effectsAdvance && sd.AsteroidDrift != null)
                {
                    // Codex's asteroids drift on their own (SpaceAsteroidDrift): a
                    // rock keeps its sprite for life while its smoke puffs walk
                    // their stages (AsteroidDriftTest covers the rest).
                    var drift = sd.AsteroidDrift;
                    var rock = drift.Rocks[0].piece;
                    // (a strip rock - ice, molten, iron, geode - loops its own blink frames: only the cracked rocks keep one sprite)
                    if (SpaceAsteroidDrift.IsStripArt(drift.Rocks[0].art)) { watchedRock = null; rockAge = 0f; }
                    else if (watchedRock == null || !rock.active || rock.age < rockAge) { watchedRock = rock; rockImage = rock.sr.sprite; }
                    else rockStill &= rock.sr.sprite == rockImage;
                    rockAge = rock.age;
                    if (drift.PuffOwner[0] < 0) effectImage = null;
                    else if (effectImage == null) effectImage = drift.Puffs[0].sprite;
                    else effectsAdvance |= drift.Puffs[0].sprite != effectImage;
                }
                if (i % 30 != 0) continue;
                foreach (var pool in sd.Bodies)
                    foreach (var p in pool.items)
                        if (sd.IsOutpostPiece(p))
                        {
                            outpostViews++;
                            if (!p.planet || p.turnRate == 0f || p.sr.sharedMaterial != sd.OutpostMaterial) outpostStill++;
                            if (p.tier > SpaceDirector.OutpostMaxTier || p.size > SpaceDirector.OutpostMaxWidth) outpostNear++;
                        }
                if (sd.Debris != null)
                    foreach (var d in sd.Debris.items)
                        if (d.active) { debrisViews++; if (d.spin == 0f || d.sr.sharedMaterial != sd.BlinkMaterial) debrisStill++; }
                if (sd.Twinkles != null)
                {
                    var t0 = sd.Twinkles.items[0];
                    twinkleAnimated |= t0.frames != null && t0.frames.Length == 8 && t0.sr.sprite != twinkleFirst;
                }
                if (sd.BlinkMaterial != null) blinkClockAdvances |= sd.BlinkMaterial.GetFloat("_Blink") > blinkFirst + 1f;
                foreach (var pool in sd.Bodies)
                    foreach (var p in pool.items)
                    {
                        if (!p.active) continue;
                        // Retired purple art (old giants, neon / halo / reference planets) must never be drawn.
                        string spriteName = p.sr.sprite != null ? p.sr.sprite.name : "";
                        if (p.kind == SpaceDirector.Planet && (spriteName.StartsWith("neon_planet_") || spriteName.StartsWith("halo_planet_") ||
                            spriteName.StartsWith("reference_planet") || (spriteName.StartsWith("giant_") && !SpaceDirector.IsWorldPlanet(p.sr.sprite))))
                            purplePlanets++;
                        if (!SpaceDirector.IsSphere(p.sr.sprite)) continue;
                        spheres++;
                        if (!p.planet || p.turnRate == 0f || p.frames != null) still++;
                    }
            }
            Check("Space spheres all animate over a 5-minute run (" + spheres + " samples, " + still + " still)",
                  spheres > 50 && still == 0);
            Check("Space never draws a retired purple planet (old giant, neon, halo, reference): " + purplePlanets + " seen",
                  purplePlanets == 0);
            // An outpost moon is 2 of the 8 far-field planet cells (SpaceDirector.EvenPlanetPool: every
            // cell equally likely), so five minutes need not show one. Keep flying, up to another
            // twenty, until one has been drawn: the checks below are about how it is drawn, not how
            // often. Still deterministic (the director's stream is seeded).
            int outpostWait = 0;
            for (; outpostViews == 0 && outpostWait < 20 * 60 * 30; outpostWait++)
            {
                moveBackGround.speed = Mathf.Repeat(outpostWait * 0.0002f, 0.62f);
                wb.Step(step);
                if (outpostWait % 30 != 0) continue;
                foreach (var pool in sd.Bodies)
                    foreach (var p in pool.items)
                        if (sd.IsOutpostPiece(p))
                        {
                            outpostViews++;
                            if (!p.planet || p.turnRate == 0f || p.sr.sharedMaterial != sd.OutpostMaterial) outpostStill++;
                            if (p.tier > SpaceDirector.OutpostMaxTier || p.size > SpaceDirector.OutpostMaxWidth) outpostNear++;
                        }
            }
            Check("Space outpost moons turn and blink their lamps (" + outpostViews + " samples, " + outpostStill + " static" +
                  (outpostWait > 0 ? ", first after " + (5f + outpostWait / 1800f).ToString("0.0") + " min" : "") + ")",
                  outpostViews > 0 && outpostStill == 0);
            Check("Space outpost moons (modest-resolution art) stay in the far field, small on screen (tier <= " +
                  SpaceDirector.OutpostMaxTier + ", width <= " + SpaceDirector.OutpostMaxWidth + " u; " + outpostNear + " too near / big)",
                  outpostNear == 0 && outpostViews > 0);
            // (the random grey wrecks retired 2026-11-28: the story sites carry the wrecks now, SpaceSitesTest)
            Check("Space's retired random wrecks atlas is gone (story sites instead)",
                  Resources.Load<Texture2D>(BackdropCatalog.Folder("Space") + "wrecks") == null);
            Check("Space debris tumbles and blinks its glints (" + debrisViews + " samples, " + debrisStill + " static)",
                  debrisViews > 0 && debrisStill == 0);
            Check("Space twinkle stars play their 8 frames and the lamp clock runs on scaled time", twinkleAnimated && blinkClockAdvances);
            Check("Space drifting asteroid keeps its sprite while its smoke puffs advance through their stages",
                  rockStill && effectsAdvance);

            for (int i = 0; i < 60; i++) wb.Step(step);
            long before0 = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 120 * 30; i++) wb.Step(step);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - before0;
            Check("Space backdrop allocates nothing over 2 minutes of frames and spawns (" + used + " bytes)", used == 0);
        }
        finally
        {
            Time.timeScale = 1f;
            Object.DestroyImmediate(go);
        }
    }
}
