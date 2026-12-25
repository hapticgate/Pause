using UnityEngine;

// The 1.5 performance pass: the hazards-only target list (pickups never in it), the held dust burst, and the prefs save held back
// while the world is moving. Edit mode, no scene.
public static class PerfHotPathsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PERF] PASS  " : "[PERF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        HazardsOnly();
        DroneAreaChecks();
        ShotCellsAreReadOnce();
        PrefsOnlyWhenFrozen();
        BoltsShareATexture();
        CutsReuseTheirBuffers();
        RetiredCutsAreDestroyed();
        Debug.Log("[PERF] failures: " + fails);
        return fails;
    }

    static ClearTarget Body(string tag, System.Collections.Generic.List<GameObject> made)
    {
        var go = new GameObject("~perf" + tag);
        go.tag = tag;
        made.Add(go);
        return go.AddComponent<ClearTarget>();
    }

    static void HazardsOnly()
    {
        var made = new System.Collections.Generic.List<GameObject>();
        try
        {
            var enemy = Body("Enimey", made);
            var rock = Body("Astr", made);
            var dust = Body("pickUp", made);
            var elite = Body("Untagged", made);   // (a parked elite: kept, the callers' own tag check decides)
            var h = ClearTarget.Hazards;
            Check("an enemy is in the hazards list", h.Contains(enemy));
            Check("a rock is in the hazards list", h.Contains(rock));
            Check("a pickup (star dust) is never in the hazards list", !h.Contains(dust));
            Check("... but it is still in the full registry", ClearTarget.Live.Contains(dust) && ClearTarget.Live.Contains(enemy));
            Check("a body with another tag stays in (the list is a superset of the hazards)", h.Contains(elite));
            Check("every hazard of the registry is in the list", AllHazardsListed());

            enemy.enabled = false;
            Check("a disabled hazard leaves the list", !h.Contains(enemy));
            enemy.enabled = true;
            Check("... and joins again once enabled", h.Contains(enemy) && !h.Contains(dust));
            enemy.enabled = true;
            int n = h.Count;
            enemy.enabled = false; enemy.enabled = true;
            Check("it is never listed twice", h.Count == n);

            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                int seen = 0;
                long bytes = TestHarness.AllocatedBytes(() =>
                {
                    var l = ClearTarget.Hazards;
                    for (int i = 0; i < l.Count; i++) if (l[i] != null && l[i].CompareTag("Enimey")) seen++;
                });
                Check("walking the hazards allocates nothing (" + bytes + " B)", bytes == 0 && seen > 0);
            }
        }
        finally
        {
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        }
        Check("destroyed bodies leave both lists", !ListHasNull(ClearTarget.Hazards) && !ListHasNull(ClearTarget.Live));
    }

    // The drones' area effects (burn spread, napalm pools, gravity tugs, nova stuns) ask "is this an ordinary enemy?" for every body
    // in reach, every frame, and the homing shots / missiles / mines ask for the nearest enemy every frame: neither may allocate, and
    // a pickup is never an answer however close it is.
    static void DroneAreaChecks()
    {
        var made = new System.Collections.Generic.List<GameObject>();
        try
        {
            var enemy = Body("Enimey", made);
            enemy.transform.position = new Vector3(0f, 2f, 0f);
            enemy.SetRadius(.3f);
            var bossBody = Body("Enimey", made);
            bossBody.gameObject.name = "BossBody";
            bossBody.transform.position = new Vector3(50f, 50f, 0f);
            for (int i = 0; i < 40; i++) Body("pickUp", made).transform.position = new Vector3(.05f * i, .2f, 0f);   // star dust, nearer than the enemy
            Check("an ordinary enemy is ordinary, a body named Boss... is not, a pickup is not",
                  DustDrops.IsOrdinaryEnemy(enemy.gameObject) && !DustDrops.IsOrdinaryEnemy(bossBody.gameObject) && !DustDrops.IsOrdinaryEnemy(made[2])
                  && bossBody.IsBossNamed && !enemy.IsBossNamed);
            Check("the nearest enemy is the enemy, never one of the 40 nearer pickups", DroneForms.NearestEnemy(Vector3.zero, 9f) == enemy);
            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                // (asked about a boss body: the answer is its name, and reading GameObject.name builds a new string every time. The plain
                //  enemy of this fixture has no EnemyIdentity, so its own answer falls back to a prefab-name read a real enemy never takes.)
                int no = 0;
                long ordinary = TestHarness.AllocatedBytes(() =>
                {
                    for (int i = 0; i < 200; i++)
                    {
                        if (!DustDrops.IsOrdinaryEnemy(bossBody.gameObject)) no++;
                        if (!DustDrops.IsHazard(bossBody.gameObject)) no++;
                        if (!DroneForms.Ordinary(bossBody.gameObject, false)) no++;
                    }
                });
                Check("asking 'ordinary enemy?' / 'hazard?' about a boss body allocates nothing (" + ordinary + " B for 600 asks; it read GameObject.name, a new string each time)", ordinary == 0 && no >= 600 && no % 600 == 0);
                ClearTarget found = null;
                long nearest = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 100; i++) found = DroneForms.NearestEnemy(Vector3.zero, 9f); });
                Check("finding the nearest enemy allocates nothing (" + nearest + " B for 100 asks)", nearest == 0 && found == enemy);
            }
        }
        finally
        {
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        }
    }

    // A painted shot's cell can only be read back from the GPU. It is read once (in the world's calm start: ShotSkins.QueueWarm) and
    // every outline built from it afterwards, at whatever drawn size, reads nothing.
    static void ShotCellsAreReadOnce()
    {
        const int Storm = 5;
        bool was = ShotSkins.Enabled(Storm);
        try
        {
            ShotSkins.Enable(Storm);
            var skin = ShotSkins.For(Storm, EliteShots.Kind.Bolt);
            bool painted = skin != null && !skin.procedural && skin.a != null && skin.b != null;
            Check("Storm's arc bolt is a painted two-frame skin (the cells the soak saw read back in fights)", painted && skin.TwoFrames);
            if (!painted) return;
            ShotOutline.ForgetPixels();
            int before = PerfProbe.PixelReads;
            bool warmed = ShotSkins.WarmPixels(Storm, EliteShots.Kind.Bolt);
            int afterWarm = PerfProbe.PixelReads;
            var o1 = ShotOutline.For(skin.a, .3137f, false);
            var o2 = ShotOutline.For(skin.a, .4711f, true);
            var o3 = ShotOutline.For(skin.b, .5309f, false);
            var o4 = ShotOutline.For(skin.b, .2903f, true);
            Check("the warm reads each cell at most once (" + (afterWarm - before) + " reads, readable sheet: " + skin.a.texture.isReadable + ", kept " + ShotOutline.KeptCount + ")",
                  warmed && afterWarm - before <= 2 && (skin.a.texture.isReadable || ShotOutline.KeptCount == 2));
            Check("four outlines of four other drawn sizes are then built without another pixel read (" + (PerfProbe.PixelReads - afterWarm) + ")",
                  o1 != null && o2 != null && o3 != null && o4 != null && PerfProbe.PixelReads == afterWarm);
            Check("warming again reads nothing", ShotSkins.WarmPixels(Storm, EliteShots.Kind.Bolt) && PerfProbe.PixelReads == afterWarm);
            // the landed pool's two cells (no kind's skin holds them): warmed too, then outlined without a read
            Sprite poolB;
            var poolA = ShotSkins.PoolSprite(Storm, out poolB);
            bool poolWarm = ShotSkins.WarmPoolPixels(Storm);
            int afterPool = PerfProbe.PixelReads;
            var p1 = ShotOutline.For(poolA, .6143f, false);
            var p2 = poolB != null ? ShotOutline.For(poolB, .6143f, true) : p1;
            Check("Storm's landed pool is warmed with the world (" + (afterPool - afterWarm) + " reads) and its outlines then read nothing",
                  poolA != null && poolWarm && p1 != null && p2 != null && PerfProbe.PixelReads == afterPool);
        }
        finally
        {
            ShotSkins.Enable(Storm, was);
            ShotOutline.ForgetPixels();
        }
    }

    // AN ENEMY CUT INTO PIECES (DeathCrash.CutPixels, run when a kill's pixels arrive from the GPU) allocated its owner map and every
    // piece's pixels anew: about five bytes a pixel of the drawing, 1.3 MB for a 580 px cell, on a frame in the middle of a fight, and
    // hashed every pixel once a piece. The buffers are kept and the jag is hashed once a 3 x 3 block; the pieces are the same.
    static void CutsReuseTheirBuffers()
    {
        const int W = 256, H = 256;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = x - 128f, dy = y - 120f;
                bool body = dx * dx / (100f * 100f) + dy * dy / (80f * 80f) < 1f || (Mathf.Abs(dx) < 18f && y > 100);
                px[y * W + x] = body ? new Color32((byte)(x & 255), (byte)(y & 255), (byte)((x * 7 + y * 13) & 255), 255) : new Color32(0, 0, 0, 0);
            }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px); tex.Apply(false, false);
        var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        var sets = new System.Collections.Generic.List<DeathCrash.FragmentSet>();
        try
        {
            var first = DeathCrash.CutForTests(sprite, px, W, H, 5);   // (grows the scratch buffers)
            sets.Add(first);
            Check("a 256 px drawing is cut into its 5 pieces", first != null && first.count == 5 && first.sprites[0] != null);
            // the pieces themselves: every drawn pixel in exactly one piece, and a checksum of them (the same before and after the change)
            uint sum = 2166136261u; int drawn = 0, inPieces = 0;
            foreach (var p in px) if (p.a >= 8) drawn++;
            for (int k = 0; k < first.count; k++)
            {
                var t = first.textures[k];
                sum = (sum ^ (uint)t.width) * 16777619u; sum = (sum ^ (uint)t.height) * 16777619u;
                foreach (var c in t.GetPixels32())
                {
                    if (c.a >= 8) inPieces++;
                    sum = (sum ^ c.r) * 16777619u; sum = (sum ^ c.g) * 16777619u; sum = (sum ^ c.b) * 16777619u; sum = (sum ^ c.a) * 16777619u;
                }
                sum = (sum ^ (uint)Mathf.RoundToInt(first.local[k].x * 1000f)) * 16777619u;
                sum = (sum ^ (uint)Mathf.RoundToInt(first.radius[k] * 1000f)) * 16777619u;
            }
            Check("every drawn pixel is in exactly one piece (" + inPieces + " of " + drawn + ")", inPieces == drawn);
            // ... and they are the pieces the cut made when it hashed every pixel (the reference path)
            var old = DeathCrash.CutForTests(sprite, px, W, H, 5, true);
            sets.Add(old);
            uint oldSum = 2166136261u;
            for (int k = 0; k < old.count; k++)
            {
                var t = old.textures[k];
                oldSum = (oldSum ^ (uint)t.width) * 16777619u; oldSum = (oldSum ^ (uint)t.height) * 16777619u;
                foreach (var c in t.GetPixels32()) { oldSum = (oldSum ^ c.r) * 16777619u; oldSum = (oldSum ^ c.g) * 16777619u; oldSum = (oldSum ^ c.b) * 16777619u; oldSum = (oldSum ^ c.a) * 16777619u; }
                oldSum = (oldSum ^ (uint)Mathf.RoundToInt(old.local[k].x * 1000f)) * 16777619u;
                oldSum = (oldSum ^ (uint)Mathf.RoundToInt(old.radius[k] * 1000f)) * 16777619u;
            }
            Check("the pieces are pixel for pixel the ones the per-pixel hash cut (checksum " + sum.ToString("x8") + " / " + oldSum.ToString("x8") + ")", sum == oldSum && old.count == first.count);
            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                DeathCrash.FragmentSet again = null;
                long bytes = TestHarness.AllocatedBytesSingle(() => { again = DeathCrash.CutForTests(sprite, px, W, H, 5); });
                sets.Add(again);
                // (what is left is the set itself: its five sprites, textures and small arrays. The old cut added 5 bytes a pixel: 327 KB here.)
                Check("a second cut of the same size allocates no pixel buffers (" + bytes + " B managed; it was about " + (W * H * 5) + ")", again != null && bytes < 16 * 1024);
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 8; i++) sets.Add(DeathCrash.CutForTests(sprite, px, W, H, 5));
            double fast = sw.Elapsed.TotalMilliseconds / 8.0;
            sw.Restart();
            for (int i = 0; i < 8; i++) sets.Add(DeathCrash.CutForTests(sprite, px, W, H, 5, true));
            double slow = sw.Elapsed.TotalMilliseconds / 8.0;
            Debug.Log("[PERF] INFO  a 256 px cut takes " + fast.ToString("F2") + " ms here (hashing every pixel: " + slow.ToString("F2") + " ms)");
        }
        finally
        {
            foreach (var s in sets) if (s != null) s.Destroy();
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(tex);
        }
    }

    // THE CUT CACHE LETS GO OF ITS SETS WHEN IT IS FULL; they used to stay alive until a world change's asset sweep (a soak in one
    // world held 442 piece textures after fifteen minutes; 106 now). A set let go is destroyed RetireSeconds of flight later, never in a death.
    static void RetiredCutsAreDestroyed()
    {
        const int W = 32, H = 32;
        var px = new Color32[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px); tex.Apply(false, false);
        var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        bool died = buttonClicks.playerDied;
        try
        {
            buttonClicks.playerDied = false;
            DeathCrash.TickRetired(DeathCrash.RetireSeconds + 1f);   // (whatever an earlier suite left)
            var set = DeathCrash.CutForTests(sprite, px, W, H, 3);
            var piece = set.textures[0];
            int before = DeathCrash.RetiredDestroyed;
            DeathCrash.RetireForTests(set);
            DeathCrash.TickRetired(DeathCrash.RetireSeconds - 1f);
            Check("a set the cache let go of is still alive while a piece of it could be tumbling or on the kill cam's tape", piece != null && DeathCrash.RetiredSets == 1);
            DeathCrash.TickRetired(0f);
            Check("... and a frozen world does not age it", piece != null && DeathCrash.RetiredSets == 1);
            buttonClicks.playerDied = true;
            DeathCrash.TickRetired(DeathCrash.RetireSeconds);
            Check("... nor is it destroyed during a death, however long (the crash, the kill cam, the Last Stand archive draw the tape)", piece != null && DeathCrash.RetiredSets == 1);
            buttonClicks.playerDied = false;
            DeathCrash.TickRetired(.1f);
            Check("back in flight, past " + DeathCrash.RetireSeconds + " s, its textures and sprites are destroyed", piece == null && set.sprites[0] == null && DeathCrash.RetiredSets == 0 && DeathCrash.RetiredDestroyed == before + 1);
        }
        finally
        {
            buttonClicks.playerDied = died;
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(tex);
        }
    }

    static void BoltsShareATexture()
    {
        var a = DroneLooks.Bolt(DroneType.Gunner, false, false);
        var b = DroneLooks.Bolt(DroneType.Deadeye, false, false);
        var c = DroneLooks.Bolt(DroneType.Gunner, true, true);
        Check("bolts of different types share one texture (one draw call a squad, not one a type)", a.texture == b.texture && b.texture == c.texture);
        Check("... each in its own window of it, not overlapping", !a.rect.Overlaps(b.rect) && !a.rect.Overlaps(c.rect) && !b.rect.Overlaps(c.rect));
        var px = PackedPixels.Of(a);
        int opaque = 0;
        foreach (var p in px) if (p.a > 0) opaque++;
        Check("a packed bolt keeps its drawing", px.Length == (int)(a.rect.width * a.rect.height) && opaque > 0);
        var tiny = SpritePacker.Pack(new Color32[4], 2, 2, new Vector2(.5f, .5f), 100f, "~perf_tiny");
        var big = SpritePacker.Pack(new Color32[(SpritePacker.PageSize + 8) * 4], SpritePacker.PageSize + 8, 4, new Vector2(.5f, .5f), 100f, "~perf_big");
        Check("a sprite wider than a page gets a texture of its own", big.texture != tiny.texture && tiny.texture == a.texture);
        Object.DestroyImmediate(tiny);
        Object.DestroyImmediate(big.texture);
        Object.DestroyImmediate(big);
    }

    static bool ListHasNull(System.Collections.Generic.List<ClearTarget> l)
    {
        for (int i = 0; i < l.Count; i++) if (l[i] == null) return true;
        return false;
    }

    static bool AllHazardsListed()
    {
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && ClearTarget.IsHazard(live[i].gameObject) && !ClearTarget.Hazards.Contains(live[i])) return false;
        return true;
    }

    static void PrefsOnlyWhenFrozen()
    {
        PrefsSaver.SaveNow();
        float t0 = Time.unscaledTime;
        int saves = PrefsSaver.SaveCount;
        PrefsSaver.MarkDirty();
        Check("nothing is written before the interval, frozen or not", !PrefsSaver.SaveIfDue(t0 + 1f, true) && !PrefsSaver.SaveIfDue(t0 + 1f, false));
        Check("mid-flight the save is held past the interval", !PrefsSaver.SaveIfDue(t0 + PrefsSaver.SaveInterval + 1f, false) && PrefsSaver.SaveCount == saves);
        Check("... and goes out the moment the world is frozen", PrefsSaver.SaveIfDue(t0 + PrefsSaver.SaveInterval + 2f, true) && PrefsSaver.SaveCount == saves + 1);
        Check("a clean prefs file is never written", !PrefsSaver.SaveIfDue(t0 + 500f, true) && !PrefsSaver.SaveIfDue(t0 + 500f, false));
        PrefsSaver.SaveNow();
        t0 = Time.unscaledTime;
        PrefsSaver.MarkDirty();
        Check("the flight ceiling (" + PrefsSaver.FlightCeiling + " s) still saves a player who never pauses", PrefsSaver.SaveIfDue(t0 + PrefsSaver.FlightCeiling + 1f, false));
        PrefsSaver.SaveNow();
        PrefsSaver.MarkDirty();
        Check("the default call (menus, tests) keeps the old timing", PrefsSaver.SaveIfDue(Time.unscaledTime + PrefsSaver.SaveInterval + 1f));
    }
}

// A packed sprite's own pixels (a window of its page). Tests only: the game never reads pixels back (PerfHitchTest).
public static class PackedPixels
{
    public static Color32[] Of(Sprite s)
    {
        var r = s.rect;
        var c = s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
        var o = new Color32[c.Length];
        for (int i = 0; i < c.Length; i++) o[i] = c[i];
        return o;
    }
}
