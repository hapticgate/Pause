using System.Collections.Generic;
using UnityEngine;

// Space's background rocks collide (the user, 2026-12-01: "since they fly around can they crash into each other or crash into
// props? the 1 asteroid that's so large and floating around is doing too much and feels empty just by itself"):
//
//   * two rocks of one depth band never interpenetrate for more than MaxOverlapFrames frames, over a long seeded run
//   * alike rocks bounce (both survive, closing speed reversed, kicked apart, spin changed, dust); unalike: the small one
//     shatters into FragsMin..Max pooled pixel fragments, the big one is only shaken
//   * a rock into a prop: a small one shatters on the prop's edge, a big one deflects; the prop does not move or change
//   * the belt clump replaces the lone cover boulder: slow and steady, its pebbles ride with it, a small rock shatters on it
//   * the fragments are pooled and recycled (more spawned than the pool holds; all gone after their life)
//   * the events come at a believable pace (about one every 6-12 s), every kind of them happens
//   * a paused backdrop (dt 0) holds every rock, fragment, flash, puff and the clump exactly
//   * zero allocations per frame, events and clump included
//   * nothing collides with gameplay: no collider anywhere, every renderer in the rocks' backdrop layers (under gameplay and HUD)
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod SpaceRockCollideTest.Run
public static class SpaceRockCollideTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ROCKS] PASS  " : "[ROCKS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    public const int MaxOverlapFrames = 2;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        int savedSeed = SpaceDirector.AsteroidSeedOverride;
        float savedPx = SpaceDirector.AsteroidPixelHeightOverride;
        try
        {
            SpaceDirector.AsteroidPixelHeightOverride = 2532f;
            Palette();
            LongRun();
            Scenarios();
            Paused();
            Alloc();
            NotGameplay();
        }
        finally
        {
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            SpaceDirector.AsteroidSeedOverride = savedSeed;
            SpaceDirector.AsteroidPixelHeightOverride = savedPx;
            SpaceDirector.RunOnOverride = false;
            SpaceDirector.EventsDisabled = false;
            SpaceDirector.ClumpDisabled = false;
        }
        Debug.Log("[ROCKS] failures: " + fails);
        return fails;
    }

    static WorldBackdrop Fresh(int seed, out SpaceAsteroidDrift drift)
    {
        Time.timeScale = 1f;
        moveBackGround.speed = 0.2f;
        SpaceDirector.AsteroidSeedOverride = seed;
        SpaceDirector.RunOnOverride = true;         // the events need a run on
        SpaceDirector.EventsDisabled = false;
        SpaceDirector.ClumpDisabled = false;
        var go = new GameObject("~SpaceRockCollide");
        var wb = go.AddComponent<WorldBackdrop>();
        wb.Show("Space", false);
        var sd = wb.Current.Director as SpaceDirector;
        drift = sd != null ? sd.AsteroidDrift : null;
        return wb;
    }

    static void Steps(WorldBackdrop wb, float seconds) { for (float t = 0f; t < seconds; t += Dt) wb.Step(Dt); }

    static bool Reddish(Color c)
    {
        float h, s, v;
        Color.RGBToHSV(c, out h, out s, out v);
        return (h * 360f >= 345f || h * 360f <= 20f) && s > 0.35f;
    }

    // ---- the new colours stay out of the player's red and the pink cue -----------------------------------------------

    static void Palette()
    {
        bool ok = !Reddish(SpaceDirector.FlashTint) && !Reddish(SpaceDirector.BeaconTint) &&
                  !WorldCue.IsPink(SpaceDirector.FlashTint) && !WorldCue.IsPink(SpaceDirector.BeaconTint);
        foreach (var c in SpaceDirector.FragTones) ok &= !Reddish(c) && !WorldCue.IsPink(c);
        Check("the flash (warm white), the claim beacon (amber) and the fragments (drift greys) are neither red nor pink", ok);
        Check("Space's lone cover boulder is retired (the director answers '" + CoverBoulderDirector.Blocked(0, 90f) + "')",
              !CoverBoulderTable.Enabled(0));
    }

    // ---- a long seeded run: no pass-through, the pace, every kind of event --------------------------------------------

    static void LongRun()
    {
        SpaceAsteroidDrift drift;
        var wb = Fresh(4242, out drift);
        try
        {
            if (drift == null || !drift.Ready) { Check("long run: the drift field is ready", false); return; }
            int n = drift.Rocks.Count;
            var run = new int[n, n];
            var clumpRun = new int[n];
            int worst = 0, worstClump = 0;
            int events0 = drift.Events, frags0 = drift.FragsSpawned;
            const float Seconds = 600f;
            float clumpX0 = 0f, clumpT = 0f, clumpMaxStep = 0f, clumpSpin = 0f, pebbleDrift = 0f;
            int clumps = 0;
            bool fragsInPool = true;
            for (int f = 0; f < Seconds / Dt; f++)
            {
                moveBackGround.speed = 0.1f + Mathf.Repeat(f * 0.0003f, 0.5f);
                var c = drift.Clump;
                float cx = c != null && c.Active ? c.X : float.NaN, cr = c != null ? c.Rot : 0f;
                wb.Step(Dt);
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        run[i, j] = drift.Overlapping(drift.Rocks[i], drift.Rocks[j]) ? run[i, j] + 1 : 0;
                        worst = Mathf.Max(worst, run[i, j]);
                    }
                    var r = drift.Rocks[i];
                    bool inClump = c != null && c.Active && r.active &&
                                   SpaceAsteroidDrift.Band(r.piece.tier) == SpaceAsteroidDrift.Band(c.Tier) &&
                                   Vector2.Distance(new Vector2(r.piece.x, r.piece.y), new Vector2(c.X, c.Y)) <
                                   (c.Reach + SpaceAsteroidDrift.Reach(r)) * SpaceDirector.CollideShare;
                    clumpRun[i] = inClump ? clumpRun[i] + 1 : 0;
                    worstClump = Mathf.Max(worstClump, clumpRun[i]);
                }
                fragsInPool &= drift.LiveFrags <= SpaceDirector.FragSlots;
                if (c != null && c.Active && !float.IsNaN(cx))
                {
                    if (clumpT == 0f) { clumps++; clumpX0 = cx; }
                    clumpT += Dt;
                    clumpMaxStep = Mathf.Max(clumpMaxStep, Mathf.Abs(c.X - cx) / Dt);
                    clumpSpin = Mathf.Max(clumpSpin, Mathf.Abs(Mathf.DeltaAngle(cr, c.Rot)) / Dt);
                    // its pebbles ride with it: each stays on its ring round the rock
                    foreach (var p in c.Pebbles)
                    {
                        var lp = p.transform.localPosition;
                        float ring = Mathf.Sqrt(lp.x * lp.x + lp.y * lp.y / (SpaceDirector.OrbitTilt * SpaceDirector.OrbitTilt));
                        pebbleDrift = Mathf.Max(pebbleDrift, Mathf.Max(0f, ring - c.Reach * SpaceDirector.PebbleOrbitMax - 1e-3f));
                    }
                }
                else clumpT = 0f;
            }
            int events = drift.Events - events0;
            float perEvent = Seconds / Mathf.Max(1, events);
            Debug.Log("[ROCKS] ten minutes: " + events + " contacts (one per " + perEvent.ToString("F1") + " s): " + drift.Bounces +
                      " bounces, " + drift.Shatters + " shatters, " + drift.PropImpacts + " prop impacts (" + drift.Deflects +
                      " deflections), " + drift.ClumpHits + " clump hits, " + drift.PlanetImpacts + " planet impacts; " +
                      (drift.FragsSpawned - frags0) + " fragments; " + clumps + " clumps crossed");
            Check("no two rocks of one depth band interpenetrate for more than " + MaxOverlapFrames + " frames (worst " + worst + ")",
                  worst <= MaxOverlapFrames);
            Check("no rock passes through the belt clump (worst " + worstClump + " frames)", worstClump <= MaxOverlapFrames);
            Check("contacts come at a believable pace: one every " + perEvent.ToString("F1") + " s (4-15 s: aimed at 6-12)",
                  perEvent >= 4f && perEvent <= 15f);
            Check("rocks bounce and shatter (" + drift.Bounces + " / " + drift.Shatters + ")", drift.Bounces > 0 && drift.Shatters > 0);
            Check("rocks strike props, the clump or planets (" + drift.PropImpacts + " / " + drift.ClumpHits + " / " + drift.PlanetImpacts + ")",
                  drift.PropImpacts + drift.ClumpHits + drift.PlanetImpacts > 0);
            Check("the fragment pool is never exceeded", fragsInPool);
            Check("the belt clump crosses now and then (" + clumps + " in ten minutes)", clumps >= 2 && clumps <= 8);
            Check("the clump is slow and steady: " + clumpMaxStep.ToString("F3") + " u/s (<= " + SpaceDirector.ClumpSpeed + "), roll " +
                  clumpSpin.ToString("F2") + " deg/s (<= " + SpaceDirector.ClumpSpin + ")",
                  clumpMaxStep <= SpaceDirector.ClumpSpeed + 0.02f && clumpSpin <= SpaceDirector.ClumpSpin + 0.05f);
            Check("the clump's pebbles stay on its ring (" + pebbleDrift.ToString("F3") + " u out)", pebbleDrift < 0.01f);
        }
        finally { Object.DestroyImmediate(wb.gameObject); }
    }

    // ---- scripted contacts ----------------------------------------------------------------------------------------------

    static List<SpaceAsteroidDrift.Rock> Live(WorldBackdrop wb, SpaceAsteroidDrift drift, int want)
    {
        var found = new List<SpaceAsteroidDrift.Rock>();
        for (int i = 0; i < 120 * 30; i++)
        {
            found.Clear();
            foreach (var r in drift.Rocks) if (r.active) found.Add(r);
            if (found.Count >= want) return found;
            wb.Step(Dt);
        }
        return found;
    }

    static void Put(SpaceAsteroidDrift.Rock r, float x, float y, float vx, int tier)
    {
        r.baseX = r.piece.x = x;
        r.baseY = r.piece.y = y;
        r.piece.vx = vx;
        r.speed = Mathf.Abs(vx);
        r.heading = vx >= 0f ? 0f : 180f;
        r.piece.tier = tier;
        r.fate = SpaceAsteroidDrift.FateNone;
        r.kickVy = 0f;
    }

    static void Scenarios()
    {
        SpaceAsteroidDrift drift;
        var wb = Fresh(77, out drift);
        try
        {
            if (drift == null || !drift.Ready) { Check("scenarios: the drift field is ready", false); return; }
            SpaceDirector.EventsDisabled = true;        // only what the test scripts (no clock, no natural contacts)
            Steps(wb, 2f);
            var rocks = Live(wb, drift, 3);
            Check("scenarios: three rocks in flight", rocks.Count >= 3);
            if (rocks.Count < 3) return;

            // alike, head-on: a bounce
            var a = rocks[0]; var b = rocks[1];
            a.sizeT = 0.40f; b.sizeT = 0.45f;
            Put(a, -0.3f, 0.5f, 0.3f, 2); Put(b, 0.3f, 0.55f, -0.3f, 2);
            float closing = a.piece.vx - b.piece.vx;
            int puffs = drift.PuffsEmitted, bounces = drift.Bounces;
            drift.Collide(a, b);
            float after = a.piece.vx - b.piece.vx;
            Check("alike rocks bounce: both survive, closing speed reversed (" + closing.ToString("F2") + " -> " + after.ToString("F2") +
                  "), kicked apart vertically, dust and a flash",
                  a.active && b.active && drift.Bounces == bounces + 1 && after < 0f && a.kickVy * b.kickVy < 0f &&
                  drift.PuffsEmitted > puffs && drift.LiveFlashes > 0);
            Check("a bounce keeps both rocks' speed and tumble in the field's bands",
                  Mathf.Abs(a.piece.vx) >= SpaceDirector.AsteroidSpeedMin - 1e-4f && Mathf.Abs(b.piece.vx) <= SpaceDirector.AsteroidSpeedMax + 1e-4f &&
                  Mathf.Abs(a.spin) <= SpaceDirector.AsteroidSpinMax + 1e-3f && Mathf.Abs(b.spin) >= SpaceDirector.AsteroidSpinMin - 1e-3f &&
                  a.piece.vy == 0f && b.piece.vy == 0f);
            Check("a bounce leaves them out of each other at once", !drift.Overlapping(a, b));

            // unalike: the small one shatters into 3-5 fragments, the big one is shaken
            Steps(wb, 1f);
            rocks = Live(wb, drift, 3);
            a = rocks[0]; b = rocks[1];
            a.sizeT = 0.05f; b.sizeT = 0.9f; b.maxHealth = 3; b.health = 3f;
            Put(a, 0f, 0f, 0.4f, 2); Put(b, 0.3f, 0f, -0.2f, 2);
            int frags = drift.FragsSpawned, live = drift.LiveFrags;
            drift.Collide(a, b);
            int made = drift.FragsSpawned - frags;
            Check("unalike: the small one shatters into " + made + " fragments (" + SpaceDirector.FragsMin + "-" + SpaceDirector.FragsMax +
                  "), the big one is shaken and survives",
                  !a.active && b.active && b.flash > 0f && made >= SpaceDirector.FragsMin && made <= SpaceDirector.FragsMax &&
                  drift.LiveFrags == live + made);
            bool point = true, sorted = true;
            foreach (var s in drift.FragSprites) point &= s != null && s.texture.filterMode == FilterMode.Point;
            foreach (var fr in drift.Frags) if (fr.enabled) sorted &= fr.sortingOrder < a.order - SpaceDirector.RockOrder + 10;
            Check("fragments are point-filtered pixel shards drawn in the rock's own layer", point && sorted);

            // fragments drift and fade, then return to the pool; more are made than it holds (recycled)
            int before = drift.FragsSpawned;
            for (int k = 0; k < 12; k++)
            {
                rocks = Live(wb, drift, 2);
                if (rocks.Count < 2) break;
                a = rocks[0]; b = rocks[1];
                a.sizeT = 0.05f; b.sizeT = 0.95f;
                Put(a, -0.1f, 1f, 0.3f, 1); Put(b, 0.1f, 1f, -0.2f, 1);
                drift.Collide(a, b);
                for (int i = 0; i < 6; i++) drift.Tick(Dt, 0f);
            }
            int spawned = drift.FragsSpawned - before;
            for (int i = 0; i < (SpaceDirector.FragLifeMax + 0.2f) / Dt; i++) drift.Tick(Dt, 0f);
            bool allOff = true;
            foreach (var fr in drift.Frags) allOff &= !fr.enabled;
            Check("fragments are recycled: " + spawned + " made through a pool of " + SpaceDirector.FragSlots + ", none left after their life",
                  spawned > SpaceDirector.FragSlots && drift.LiveFrags == 0 && allOff && drift.Frags.Length == SpaceDirector.FragSlots);

            // into a prop: small shatters on its edge, big deflects; the prop does not move
            rocks = Live(wb, drift, 2);        // (may step the world: the sites scroll; snapshot after it)
            a = rocks[0]; b = rocks[1];
            var sd = (SpaceDirector)wb.Current.Director;
            var propRoots = new List<Transform>();
            var propAt = new List<Vector3>();
            if (sd.StoryPieces != null) foreach (var p in sd.StoryPieces.items) if (p.active) { propRoots.Add(p.root); propAt.Add(p.root.localPosition); }
            var disc = new Vector3(1.5f, 0.5f, 0.5f);
            a.sizeT = 0.1f; Put(a, 0.9f, 0.5f, 0.3f, 2);
            int impacts = drift.PropImpacts;
            drift.PropImpact(a, disc);
            Check("a small rock into a prop shatters on its edge", !a.active && drift.PropImpacts == impacts + 1);
            b.sizeT = 0.8f; Put(b, 0.8f, 0.6f, 0.25f, 2);
            int deflects = drift.Deflects;
            drift.PropImpact(b, disc);
            Check("a big rock into a prop deflects: it survives, turns back, kicked off the face, backs off (grace)",
                  b.active && drift.Deflects == deflects + 1 && b.piece.vx < 0f && b.grace > 0f && b.kickVy > 0f);
            bool still = true;
            for (int i = 0; i < propRoots.Count; i++) still &= propRoots[i].localPosition == propAt[i];
            Check("the props stay exactly where they were (" + propRoots.Count + " site parts)", still);

            // the belt clump: a small rock that runs into it shatters, the clump only flashes and keeps going
            var c = drift.Clump;
            Check("the belt clump exists", c != null);
            if (c == null) return;
            rocks = Live(wb, drift, 1);       // (may step the world: the clump is placed after it)
            a = rocks[0];
            c.Place(0f, 1.5f, 1);
            float cx = c.X;
            a.sizeT = 0.1f; Put(a, -c.Reach - 0.05f, 1.5f, 0.4f, SpaceDirector.ClumpTier);
            int hits = drift.ClumpHits;
            SpaceDirector.EventsDisabled = false;
            for (int i = 0; i < 3; i++) drift.Tick(Dt, 0f);
            SpaceDirector.EventsDisabled = true;
            Check("a small rock running into the clump shatters on it; the clump flashes and holds its course",
                  !a.active && drift.ClumpHits == hits + 1 && c.Active && c.Flash > 0f && c.X > cx && c.X - cx < 0.02f);
            bool pebbles = c.Pebbles.Length == SpaceDirector.ClumpPebbles, lit = c.Beacon.enabled;
            float on = SpaceBeltClump.BeaconLevel(0.01f), off = SpaceBeltClump.BeaconLevel(SpaceDirector.BeaconPeriod * 0.8f);
            Check("the clump carries its pebbles, its dust and a blinking amber claim beacon", pebbles && lit && on == 1f && off == 0f &&
                  c.Size < 2.5f);
        }
        finally { Object.DestroyImmediate(wb.gameObject); SpaceDirector.EventsDisabled = false; }
    }

    // ---- PAUSE holds everything -------------------------------------------------------------------------------------------

    struct Snap
    {
        public Vector3[] pos;
        public float[] num;
    }

    static Snap Take(SpaceAsteroidDrift drift)
    {
        var pos = new List<Vector3>();
        var num = new List<float>();
        foreach (var r in drift.Rocks) { pos.Add(r.piece.root.localPosition); num.Add(r.rot); num.Add(r.piece.age); num.Add(r.baseX); num.Add(r.baseY); }
        foreach (var f in drift.Frags) pos.Add(f.transform.localPosition);
        foreach (var a in drift.FragAge) num.Add(a);
        foreach (var a in drift.FlashAge) num.Add(a);
        foreach (var a in drift.PuffAge) num.Add(a);
        foreach (var p in drift.Puffs) pos.Add(p.transform.localPosition);
        var c = drift.Clump;
        if (c != null)
        {
            num.Add(c.X); num.Add(c.Y); num.Add(c.Rot); num.Add(c.Age); num.Add(c.NextIn); num.Add(c.Beacon.color.a);
            foreach (var p in c.Pebbles) pos.Add(p.transform.localPosition);
        }
        num.Add(drift.EventIn);
        return new Snap { pos = pos.ToArray(), num = num.ToArray() };
    }

    static bool Same(Snap x, Snap y)
    {
        if (x.pos.Length != y.pos.Length || x.num.Length != y.num.Length) return false;
        for (int i = 0; i < x.pos.Length; i++) if (x.pos[i] != y.pos[i]) return false;
        for (int i = 0; i < x.num.Length; i++) if (x.num[i] != y.num[i]) return false;
        return true;
    }

    static void Paused()
    {
        SpaceAsteroidDrift drift;
        var wb = Fresh(9, out drift);
        try
        {
            if (drift == null || !drift.Ready) { Check("pause: the drift field is ready", false); return; }
            Steps(wb, 2f);
            drift.Clump.Place(0f, 1f, -1);
            var rocks = Live(wb, drift, 2);
            if (rocks.Count >= 2)
            {
                rocks[0].sizeT = 0.05f; rocks[1].sizeT = 0.9f;
                Put(rocks[0], 0f, -1f, 0.3f, 2); Put(rocks[1], 0.2f, -1f, -0.2f, 2);
                drift.Collide(rocks[0], rocks[1]);
            }
            drift.Tick(Dt, 0.2f);
            bool busy = drift.LiveFrags > 0 && drift.LiveFlashes > 0 && drift.Clump.Active;
            var s0 = Take(drift);
            for (int i = 0; i < 90; i++) { drift.Tick(0f, 0.2f); wb.Step(0f); }
            var s1 = Take(drift);
            Check("PAUSE (dt 0) holds every rock, fragment, flash, puff, the clump and its beacon, and the event clock exactly (mid-shatter: " +
                  busy + ")", busy && Same(s0, s1));
            drift.Tick(Dt, 0.2f);
            Check("... and it all moves on when the game does", !Same(s1, Take(drift)));
        }
        finally { Object.DestroyImmediate(wb.gameObject); }
    }

    // ---- zero allocations per frame, events and clump included ------------------------------------------------------------

    static void Alloc()
    {
        SpaceAsteroidDrift drift;
        var wb = Fresh(31, out drift);
        try
        {
            if (drift == null || !drift.Ready) { Check("alloc: the drift field is ready", false); return; }
            Steps(wb, 3f);
            drift.Clump.Place(-2f, 0.5f, 1);
            long control;
            bool meter = TestHarness.AllocMeterWorks(out control);
            int events = drift.Events, frags = drift.FragsSpawned, spawned = drift.Spawned;
            var rocks = drift.Rocks;
            long used = TestHarness.AllocatedBytes(() =>
            {
                for (int i = 0; i < 180 * 30; i++)
                {
                    // a forced shatter now and then on top of the clock's own contacts
                    if (i % 300 == 150)
                    {
                        SpaceAsteroidDrift.Rock x = null, y = null;
                        for (int k = 0; k < rocks.Count; k++)
                        {
                            if (!rocks[k].active) continue;
                            if (x == null) x = rocks[k]; else if (y == null) y = rocks[k];
                        }
                        if (x != null && y != null) { x.sizeT = 0.05f; y.sizeT = 0.9f; drift.Collide(x, y); }
                    }
                    drift.Tick(Dt, 0.15f + (i % 900) / 3000f);
                }
            });
            Check("the field with collisions, fragments, flashes and the clump allocates nothing over 3 minutes (" +
                  (drift.Events - events) + " contacts, " + (drift.FragsSpawned - frags) + " fragments, " + (drift.Spawned - spawned) +
                  " spawns): " + used + " bytes (meter control " + control + ")",
                  meter && used == 0 && drift.Events - events > 10 && drift.FragsSpawned > frags && drift.Spawned > spawned);
        }
        finally { Object.DestroyImmediate(wb.gameObject); }
    }

    // ---- nothing collides with gameplay ------------------------------------------------------------------------------------

    static void NotGameplay()
    {
        SpaceAsteroidDrift drift;
        var wb = Fresh(5, out drift);
        try
        {
            if (drift == null || !drift.Ready) { Check("gameplay: the drift field is ready", false); return; }
            int targets = ClearTarget.Live.Count;
            Steps(wb, 2f);
            drift.Clump.Place(0f, 0.5f, 1);
            Steps(wb, 60f);
            var go = wb.gameObject;
            bool noBody = go.GetComponentsInChildren<Collider2D>(true).Length == 0 && go.GetComponentsInChildren<Collider>(true).Length == 0 &&
                          go.GetComponentsInChildren<Rigidbody2D>(true).Length == 0 && go.GetComponentsInChildren<ClearTarget>(true).Length == 0;
            Check("no collider, rigidbody or target anywhere in the Space backdrop: rocks, fragments, clump never touch the ship, shots or enemies",
                  noBody && ClearTarget.Live.Count == targets);
            var spec = BackdropCatalog.For("Space");
            int ceiling = spec.Order("dust");               // the layer over the nearest rocks: still backdrop
            int layer = drift.Rocks[0].piece.sr.sortingLayerID;
            var all = new List<SpriteRenderer>();
            foreach (var r in drift.Rocks) all.AddRange(r.piece.root.GetComponentsInChildren<SpriteRenderer>(true));
            all.AddRange(drift.Frags); all.AddRange(drift.Flashes); all.AddRange(drift.Puffs); all.AddRange(drift.Marks);
            all.AddRange(drift.Clump.Root.GetComponentsInChildren<SpriteRenderer>(true));
            int bad = 0, shown = 0;
            string where = "";
            foreach (var sr in all)
            {
                if (!sr.enabled) continue;                  // (a pooled renderer takes its order when it is used)
                shown++;
                if (sr.sortingLayerID == layer && sr.sortingOrder < ceiling && sr.sortingOrder < -7) continue;   // (-7: HazardVisuals)
                bad++;
                if (where.Length < 200) where += sr.name + "@" + sr.sortingOrder + " ";
            }
            Check("every rock, fragment, flash, puff and clump renderer sorts in the backdrop, under every gameplay sprite and the HUD (" +
                  shown + " showing, ceiling " + ceiling + ") " + where, bad == 0 && shown > 10);
        }
        finally { Object.DestroyImmediate(wb.gameObject); }
    }
}
