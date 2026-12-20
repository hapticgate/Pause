using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// EVERY WORLD'S PLANET TURNS, AND SPACE TEASES THEM.
//
//   ROTATION (per world, from the art itself): the planet's rotation sheet has 16 frames that all differ (never frozen on
//     frame 0), that loop seamlessly (frame 16 -> frame 1 is a step like any other), a disc that holds its size and
//     place, one light direction (every world lit from the upper left, so the planets agree when they share a sky), and
//     every world turning the same way; PlanetSpin's clock (one turn in PlanetFlipbooks.TurnSeconds) walks all 16 views
//     and wraps. The new Spire sheet joins the checks as soon as PlanetFlipbooks names it.
//   TEASERS (SpaceTeasers, SpaceDirector): the Space sky's planets are the REAL planets of the reachable worlds: only
//     worlds in 1..LastLiveWorld (Spire only when live), each turning on PlanetSpin, the next world's near and hi-res, the
//     rest far (the shared 256 px sheets, dimmer the further on), and every sheet is let go when the sky goes.
public static class SpaceTeasersTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SPACETEASERS] PASS  " : "[SPACETEASERS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // Phone memory of the teasers' textures (ASTC 6x6): the far sheets of every world (~0.6 MB each) plus the one hi-res sheet
    // (the next world's, 7.5 MB). The Space folder's own budget (WorldBackdropTest.SpaceTextureBudgetBytes) measures the
    // backdrop's files, which the teasers do not touch.
    public const long TeaserBudgetBytes = 14L * 1024 * 1024;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlanetFlipbooks.ResetForTests();
        try
        {
            Rotation();
            Roster();
            Sky();
        }
        finally
        {
            PlanetFlipbooks.ResetForTests();
            SpaceDirector.ForcedWorldOverride = -2;
            SpaceDirector.RunOnOverride = false;
            SpaceTeasers.Enabled = true;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        Debug.Log("[SPACETEASERS] failures: " + fails);
        return fails;
    }

    static string Stem(int w) { return Path.GetFileName(PlanetFlipbooks.PathOf(w)).Replace("_rot_bare", ""); }
    static string Asset(string resPath) { return "Assets/Art/Backgrounds/Resources/" + resPath + ".png"; }

    static List<int> WorldsWithArt()
    {
        var list = new List<int>();
        for (int w = 1; w < PlanetFlipbooks.PlanetWorldCount; w++) if (PlanetFlipbooks.PathOf(w) != null) list.Add(w);
        return list;
    }

    // ---- rotation, from the far sheet's pixels (the same frames as the hi-res sheet: WorldPlanetTest.FarIsSameArt) ----
    struct FrameStats { public float radius, cx, cy, lx, ly; }

    static void Rotation()
    {
        var worlds = WorldsWithArt();
        Check("every world has a planet sheet in PlanetFlipbooks (" + worlds.Count + ", at least the six)", worlds.Count >= 6);
        int refSign = 0;
        foreach (int w in worlds)
        {
            string stem = Stem(w);
            string far = Asset(PlanetFlipbooks.FarPathOf(w));
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool loaded = File.Exists(far) && tex.LoadImage(File.ReadAllBytes(far));
            Check(stem + ": its far rotation sheet loads (square, 4x4)", loaded && tex.width == tex.height && tex.width % 4 == 0);
            if (!loaded || tex.width != tex.height) continue;
            int n = tex.width / 4;
            var px = tex.GetPixels32();
            var frames = new Color32[16][];
            var st = new FrameStats[16];
            for (int i = 0; i < 16; i++)
            {
                frames[i] = Cell(px, tex.width, n, i);
                st[i] = Stats(frames[i], n);
            }
            // never frozen, seamless: every step including 16 -> 1 is of the same size
            var d = new float[16];
            float sum = 0f, min = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                d[i] = Diff(frames[i], frames[(i + 1) % 16]);
                min = Mathf.Min(min, d[i]);
                if (i != 15) sum += d[i];
            }
            float mean = sum / 15f;
            Check(stem + ": no frame repeats the next (smallest step " + min.ToString("0.0") + ")", min > 2f);
            Check(stem + ": the loop closes seamlessly (16 -> 1 step " + d[15].ToString("0.0") + " vs mean " + mean.ToString("0.0") + ")", d[15] < mean * 1.6f && d[15] > 1f);
            float rMin = float.MaxValue, rMax = 0f, cMin = float.MaxValue, cMax = 0f, lxs = 0f, lys = 0f, lxMin = 1f, lxMax = -1f;
            for (int i = 0; i < 16; i++)
            {
                rMin = Mathf.Min(rMin, st[i].radius); rMax = Mathf.Max(rMax, st[i].radius);
                cMin = Mathf.Min(cMin, st[i].cx); cMax = Mathf.Max(cMax, st[i].cx);
                lxs += st[i].lx; lys += st[i].ly;
                lxMin = Mathf.Min(lxMin, st[i].lx); lxMax = Mathf.Max(lxMax, st[i].lx);
            }
            Check(stem + ": the disc holds its size and place through the turn (radius " + rMin.ToString("0.000") + ".." + rMax.ToString("0.000") + ")",
                  rMax - rMin < .04f && cMax - cMin < .02f);
            float lx = lxs / 16f, ly = lys / 16f;   // (+y is up in a texture: > 0 = lit from above)
            Check(stem + ": one light direction, from the upper left like every world (mean " + lx.ToString("0.00") + ", " + ly.ToString("0.00") + ")",
                  lx < 0f && ly > 0f && lxMax - lxMin < .2f);
            // every world turns the same way: where the central band's features go from one view to the next
            int sign = Direction(frames, n);
            if (sign != 0)
            {
                if (refSign == 0) refSign = sign;
                Check(stem + ": it turns the same way as the others (" + (sign > 0 ? "right to left" : "left to right") + ")", sign == refSign);
            }
            Object.DestroyImmediate(tex);
        }

        // PlanetSpin's clock: one turn walks all 16 views and wraps with no jump
        var seen = new HashSet<int>();
        for (int i = 0; i < 400; i++)
        {
            int next; float blend;
            int f = PlanetFlipbooks.FrameAt(i / 400f * PlanetFlipbooks.TurnSeconds, out next, out blend);
            seen.Add(f);
            if (f < 0 || f > 15 || next != (f + 1) % 16 || blend < 0f || blend >= 1f) { seen.Add(-1); break; }
        }
        int nx; float bl;
        int f0 = PlanetFlipbooks.FrameAt(0f, out nx, out bl), fEnd = PlanetFlipbooks.FrameAt(PlanetFlipbooks.TurnSeconds, out nx, out bl);
        int fLast = PlanetFlipbooks.FrameAt(PlanetFlipbooks.TurnSeconds - .01f, out nx, out bl);
        Check("the turn clock visits all 16 views and wraps from the last to the first", seen.Count == 16 && !seen.Contains(-1) && f0 == fEnd && fLast == 15 && nx == 0 && bl > .9f);
    }

    static Color32[] Cell(Color32[] px, int w, int n, int i)
    {
        int col = i % 4, row = i / 4, h = w;
        var c = new Color32[n * n];
        int y0 = h - (row + 1) * n;   // row-major from the TOP-left; a texture's y runs upward
        for (int y = 0; y < n; y++) System.Array.Copy(px, (y0 + y) * w + col * n, c, y * n, n);
        return c;
    }

    static float Lum(Color32 c) { return (c.r + c.g + c.b) / 3f; }

    static FrameStats Stats(Color32[] c, int n)
    {
        int minX = n, maxX = -1, minY = n, maxY = -1;
        double sw = 0, sx = 0, sy = 0;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = c[y * n + x];
                if (p.a < 128) continue;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                double l = Lum(p) * Lum(p);
                sw += l; sx += l * x; sy += l * y;
            }
        float cx = (minX + maxX) * .5f, cy = (minY + maxY) * .5f;
        return new FrameStats
        {
            radius = (maxX - minX) * .5f / n, cx = cx / n, cy = cy / n,
            lx = (float)(sx / System.Math.Max(sw, 1e-6) - cx) / n, ly = (float)(sy / System.Math.Max(sw, 1e-6) - cy) / n,
        };
    }

    static float Diff(Color32[] a, Color32[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i += 3) s += System.Math.Abs(Lum(a[i]) - Lum(b[i]));
        return (float)(s / (a.Length / 3));
    }

    // +1 when the central band's features move to the LEFT from one view to the next, -1 to the right, 0 when it cannot tell.
    static int Direction(Color32[][] frames, int n)
    {
        int y0 = (int)(n * .38f), y1 = (int)(n * .62f), maxShift = n / 3;
        var votes = new List<int>();
        for (int i = 0; i < 15; i++)
        {
            float best = float.MaxValue; int bestS = 0;
            for (int s = -maxShift; s <= maxShift; s++)
            {
                double sad = 0; int cnt = 0;
                for (int y = y0; y < y1; y += 2)
                    for (int x = n / 4; x < n * 3 / 4; x += 2)
                    {
                        if (x - s < 0 || x - s >= n) continue;
                        sad += System.Math.Abs(Lum(frames[i][y * n + x]) - Lum(frames[i + 1][y * n + x - s]));
                        cnt++;
                    }
                float v = (float)(sad / cnt);
                if (v < best) { best = v; bestS = s; }
            }
            if (Mathf.Abs(bestS) >= n / 12) votes.Add(bestS > 0 ? 1 : -1);
        }
        if (votes.Count < 8) return 0;
        int sum = 0; foreach (int v in votes) sum += v;
        return Mathf.Abs(sum) >= votes.Count / 2 ? (sum > 0 ? 1 : -1) : 0;
    }

    // ---- who is reachable ----
    static void Roster()
    {
        var roster = SpaceTeasers.Roster();
        bool ok = roster.Count >= 6;
        foreach (int w in roster) ok &= w >= 1 && w <= WorldManager.LastLiveWorld && PlanetFlipbooks.PathOf(w) != null && SpaceTeasers.IsReachable(w);
        Check("the roster is the reachable worlds with a planet (" + string.Join(",", roster) + ", last live " + WorldManager.LastLiveWorld + ")", ok);
        Check("no world past the last live one is reachable", !SpaceTeasers.IsReachable(WorldManager.LastLiveWorld + 1) && !SpaceTeasers.IsReachable(0) && !SpaceTeasers.IsReachable(-1));
        Check("the next world is Frost until the gateway opens", SpaceTeasers.Next() == 1);

        // a world that is not live (Spire off) is not in the roster; live, and with its sheet, it is
        var spire = typeof(WorldManager).GetProperty("SpireEnabled");
        if (spire != null)
        {
            bool was = (bool)spire.GetValue(null);
            int spireIndex = WorldManager.Worlds.Length - 1;
            try
            {
                spire.SetValue(null, false);
                Check("Spire is off: its planet is not a teaser", !SpaceTeasers.Roster().Contains(spireIndex) && !SpaceTeasers.IsReachable(spireIndex));
                spire.SetValue(null, true);
                bool hasArt = PlanetFlipbooks.PathOf(spireIndex) != null;
                Check("Spire is live: its planet is a teaser once its sheet is named (art " + hasArt + ")", SpaceTeasers.Roster().Contains(spireIndex) == hasArt);
            }
            finally { spire.SetValue(null, was); }
        }

        // the far bag: every other world once per round, never the next one, never the same twice running
        var bag = new SpaceTeasers.Bag(5);
        int others = roster.Count - 1;
        var round = new HashSet<int>();
        bool bagOk = true;
        int last = -1;
        for (int i = 0; i < others * 4; i++)
        {
            int w = bag.Take(1);
            bagOk &= w >= 1 && w != 1 && roster.Contains(w) && w != last;
            round.Add(w);
            last = w;
            if ((i + 1) % others == 0) { bagOk &= round.Count == others; round.Clear(); }
        }
        Check("the bag deals every other reachable world once a round, never the next one, never twice running", bagOk);
        int p1 = bag.Peek(1), p2 = bag.Peek(1);
        bag.Commit();
        Check("Peek holds its pick until it is committed", p1 == p2 && p1 >= 1);
        Check("the next world is the brightest, the further ones dimmer but never below the floor",
              SpaceTeasers.Dim(1, 1) == 1f && SpaceTeasers.Dim(3, 1) < SpaceTeasers.Dim(2, 1) && SpaceTeasers.Dim(roster[roster.Count - 1], 1) >= SpaceTeasers.MinDim - 1e-4f);
    }

    // ---- the sky ----
    static void Sky()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = 1080f / 2340f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2340);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var root = new GameObject("~SpaceTeasers").transform;
        SpaceDirector.ForcedWorldOverride = -1;   // before a boss
        SpaceTeasers.Enabled = true;

        // not in a run (the menu's and the dock's Space): the usual giants, nothing held
        SpaceDirector.RunOnOverride = false;
        if (WorldManager.Instance == null)
        {
            var menu = new BackdropSet("Space", root, 3.72f, 6.6f);
            var menuDir = (SpaceDirector)menu.Director;
            bool menuNone = true;
            for (int i = 0; i < 600; i++)
            {
                menu.Tick(.1f, 24f);
                foreach (var pool in menuDir.Bodies) foreach (var piece in pool.items) if (piece.active && piece.kind == SpaceDirector.Planet && piece.worldSpin) menuNone = false;
            }
            Check("outside a run (menu, Space Dock) the sky keeps the usual giants and holds no sheet", menuNone && PlanetFlipbooks.LoadedCount == 0 && PlanetFlipbooks.FarLoadedCount == 0);
            menu.Destroy();
        }
        SpaceDirector.RunOnOverride = true;

        var roster = SpaceTeasers.Roster();
        var set = new BackdropSet("Space", root, 3.72f, 6.6f);
        var dir = (SpaceDirector)set.Director;
        var worldsSeen = new HashSet<int>();
        bool allReachable = true, nearIsNext = true, farIsFar = true, spins = true, noFlipbook = true;
        int teasers = 0, maxLoaded = 0, maxFar = 0, seenFar = 0;
        float lastFarAt = 0f, maxGap = 0f, worstEdge = 0f;
        var prefixes = new Dictionary<string, int>();
        foreach (int w in roster) prefixes[Stem(w)] = w;
        for (int i = 0; i < 4800; i++)
        {
            set.Tick(.1f, 24f);   // (a fast run: planets are few and slow, so the sky turns over sooner)
            maxLoaded = Mathf.Max(maxLoaded, PlanetFlipbooks.LoadedCount);
            maxFar = Mathf.Max(maxFar, PlanetFlipbooks.FarLoadedCount);
            if (dir.FarTeaserCount != seenFar)
            {
                seenFar = dir.FarTeaserCount;
                maxGap = Mathf.Max(maxGap, dir.LastFarTeaserTime - lastFarAt);
                lastFarAt = dir.LastFarTeaserTime;
            }
            if (i % 20 != 0) continue;
            foreach (var pool in dir.Bodies)
                foreach (var piece in pool.items)
                {
                    if (!piece.active || piece.kind != SpaceDirector.Planet || piece.parent != null || !piece.worldSpin) continue;
                    string name = piece.sr.sprite.name;   // <stem>_rot_NN (hi-res) / <stem>_far_NN
                    int us = name.IndexOf('_');
                    string stem = name.Substring(0, us);
                    int world;
                    if (!prefixes.TryGetValue(stem, out world)) { allReachable = false; continue; }
                    teasers++;
                    worldsSeen.Add(world);
                    bool far = name.Contains("_far_");
                    if (piece.tier >= SpaceTeasers.NearTier) nearIsNext &= !far && world == SpaceTeasers.Next();
                    else
                    {
                        farIsFar &= far && world != SpaceTeasers.Next();
                        worstEdge = Mathf.Max(worstEdge, Mathf.Abs(piece.x) + piece.size * .5f);   // (the disc's outer edge)
                    }
                    noFlipbook &= piece.frames == null && PlanetSpin.Turns(piece.sr);
                }
        }
        string spawned = "";
        int distinct = 0, spawnedTotal = 0;
        foreach (int w in roster) { spawned += Stem(w) + " " + dir.TeaserSpawned[w] + ", "; if (dir.TeaserSpawned[w] > 0) distinct++; spawnedTotal += dir.TeaserSpawned[w]; }
        // (the planets are few and slow: the bag's even coverage of every world is pinned in Roster(); here the sky must
        // show the next world and several of the others, and spawn nothing else)
        int outside = 0;
        for (int w = 0; w < dir.TeaserSpawned.Length; w++) if (!roster.Contains(w)) outside += dir.TeaserSpawned[w];
        Check("the sky spawns teasers (" + teasers + " samples; " + spawned + "seen " + worldsSeen.Count + " of " + roster.Count + ")",
              teasers > 0 && dir.TeaserSpawned[SpaceTeasers.Next()] > 0 && distinct >= 3 && outside == 0);
        maxGap = Mathf.Max(maxGap, dir.TeaserTime - lastFarAt);
        Check("only reachable worlds appear", allReachable);
        Check("far-world teasers keep coming, at least one every ~minute (cadence 40-60 s; " + seenFar + " in " + dir.TeaserTime.ToString("0") + " s, longest gap " + maxGap.ToString("0") + " s)",
              seenFar >= 6 && maxGap <= SpaceTeasers.FarEveryMax + 10f);
        Check("far teasers stay inside the lane between the rails (outermost edge " + worstEdge.ToString("0.00") + " <= " + SpaceTeasers.LaneHalf + ")",
              worstEdge > 0f && worstEdge <= SpaceTeasers.LaneHalf + .05f);
        Check("the near planets (the hero tier) are the NEXT world's, from its hi-res sheet", nearIsNext);
        Check("the far field is the other worlds, from the shared far sheets", farIsFar);
        Check("each turns through PlanetSpin, never a flipbook", noFlipbook);
        Check("at most one hi-res sheet is held for the sky (" + maxLoaded + ") and at most four far sheets, only while shown (" + maxFar + ")", maxLoaded <= 1 && maxFar <= 4);

        // the rotation plays: a teaser's turn clock advances and its view with it
        BackdropPiece pick = null;
        foreach (var pool in dir.Bodies) foreach (var piece in pool.items) if (pick == null && piece.active && piece.worldSpin && piece.parent == null) pick = piece;
        if (pick != null)
        {
            float t0 = pick.turn;
            var b = new MaterialPropertyBlock();
            pick.sr.GetPropertyBlock(b);
            float v0 = b.GetFloat("_Frame") + b.GetFloat("_Phase");
            for (int i = 0; i < 10 && pick.active; i++) set.Tick(.1f, 6f);
            pick.sr.GetPropertyBlock(b);
            float v1 = b.GetFloat("_Frame") + b.GetFloat("_Phase");
            Check("a teaser's rotation plays (turn " + t0.ToString("0.0") + " -> " + pick.turn.ToString("0.0") + ", view " + v0.ToString("0.00") + " -> " + v1.ToString("0.00") + ")",
                  !pick.active || (pick.turn > t0 && Mathf.Abs(v1 - v0) > .01f));
        }
        else Check("a teaser is in the sky to watch turn", false);

        // memory, as a phone holds it (ASTC 6x6, 16 bytes a 6x6 block; the far sheets carry mips): every world's far sheet plus
        // the one hi-res sheet. (Measured from the sizes, not Profiler: the editor's own format differs by platform.)
        long bytes = 0;
        foreach (int w in roster)
        {
            var far = Resources.Load<Texture2D>(PlanetFlipbooks.FarPathOf(w));
            if (far != null) bytes += (long)((far.width + 5) / 6) * ((far.height + 5) / 6) * 16 * 4 / 3;
        }
        var near = Resources.Load<Texture2D>(PlanetFlipbooks.PathOf(1));
        if (near != null) bytes += (long)((near.width + 5) / 6) * ((near.height + 5) / 6) * 16;
        Check("the teasers' textures (all far sheets + one hi-res, ASTC 6x6) fit " + (TeaserBudgetBytes >> 20) + " MB (" + (bytes >> 10) + " KB)", bytes > 0 && bytes <= TeaserBudgetBytes);

        set.Destroy();
        Check("leaving Space lets every teaser sheet go (hi-res " + PlanetFlipbooks.LoadedCount + ", far " + PlanetFlipbooks.FarLoadedCount + ")",
              PlanetFlipbooks.LoadedCount == 0 && PlanetFlipbooks.FarLoadedCount == 0);

        // the far sheet is shared (LegPlanet's far end and the sky each hold a reference): one release leaves it loaded
        var shared = PlanetFlipbooks.AcquireFar(1);
        var shared2 = PlanetFlipbooks.AcquireFar(1);
        PlanetFlipbooks.ReleaseFar(1);
        bool stillThere = shared != null && shared == shared2 && PlanetFlipbooks.FarLoadedCount == 1 && shared[0] != null && shared[0].texture != null;
        PlanetFlipbooks.ReleaseFar(1);
        Check("a far sheet is shared by reference: it stays until the last holder lets go", stillThere && PlanetFlipbooks.FarLoadedCount == 0);

        // switched off: the generic giants and nothing held
        SpaceTeasers.Enabled = false;
        set = new BackdropSet("Space", root, 3.72f, 6.6f);
        dir = (SpaceDirector)set.Director;
        bool none = true;
        for (int i = 0; i < 400; i++)
        {
            set.Tick(.1f, 6f);
            foreach (var pool in dir.Bodies) foreach (var piece in pool.items) if (piece.active && piece.kind == SpaceDirector.Planet && piece.worldSpin) none = false;
        }
        Check("teasers off: the sky's planets are the usual giants and no sheet is held", none && PlanetFlipbooks.LoadedCount == 0 && PlanetFlipbooks.FarLoadedCount == 0);
        set.Destroy();
        SpaceTeasers.Enabled = true;
        SpaceDirector.ForcedWorldOverride = -2;
        Object.DestroyImmediate(root.gameObject);
    }
}
