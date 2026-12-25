using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

// Star dust out of physics (DustField), and the cap on how much of it lies about:
//   the catch shapes against Physics2D's own answer; the same seeded flights flown on colliders (the old way) and on the
//   field, every piece's path compared frame by frame and everything collected compared; joining never loses or gains a
//   quarter, a wallet fraction or a score point; and what a managed piece is made of.
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites DustFieldTest
public static class DustFieldTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DUSTFIELD] PASS  " : "[DUSTFIELD] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        var mode = Physics2D.simulationMode;
        var pressed = TouchInput.PressedOverride;
        try
        {
            Made();
            EverySizeAdopted();
            Shapes();
            Flights();
            Joining();
            BoardEnds();
            FrozenAndRevived();
        }
        catch (System.Exception e) { Debug.LogException(e); fails++; }
        finally
        {
            Physics2D.simulationMode = mode;
            TouchInput.PressedOverride = pressed;
            DustField.ForceInEditMode = false;
            DustField.OldPhysics = false;
            DustField.MaxAlive = DustField.DefaultMaxAlive;
            PrefabPool.ClearAndDestroy(); PrefabPool.Clear();
            PrefabPool.ForceInEditMode = false;
            RunLevel.ForceForTests = false;
        }
        Debug.Log("[DUSTFIELD] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // ------------------------------------------------------------------ the rig

    sealed class World
    {
        public ShotAtomsTest.Rig2 rig;
        public spawnGoodStuff spawner;
        public ShipHitbox hitbox;
        public MagnetPull pull;
        public int quarters;
        public System.Action<int, Vector3> heard;
        public void Close()
        {
            DustTally.Caught -= heard;
            foreach (var p in Object.FindObjectsByType<DustPourPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(p.gameObject);
            Object.DestroyImmediate(rig.ship);
            Object.DestroyImmediate(spawner.gameObject);
            PrefabPool.ClearAndDestroy(); PrefabPool.Clear();
        }
    }

    static World Open(bool old)
    {
        ShotFeelTest.FreshScene();
        PrefabPool.ClearAndDestroy(); PrefabPool.Clear();
        PrefabPool.ForceInEditMode = true;
        DustField.OldPhysics = old;
        DustField.ForceInEditMode = true;
        DustField.ResetCounters();
        DustPourPiece.ResetCount();
        DustDrops.BeginRun();
        DustDrops.Roll = null;
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetString("HasDoneTut", "true");
        ShotAtoms.BeginRun(3);
        score.paysRealDust = false; score.tutorialCurrency = 0f;
        RunScore.BeginRun(true, true);
        MagnetPull.ResetRush();
        TouchInput.PressedOverride = () => true;
        var w = new World { rig = ShotAtomsTest.SpawnShip() };
        var host = new GameObject("~dustSpawner");
        w.spawner = host.AddComponent<spawnGoodStuff>();
        w.spawner.smStar = Resources.Load<GameObject>("prefabs/smStar_1");
        w.spawner.medStar = Resources.Load<GameObject>("prefabs/medStar_1");
        w.spawner.midStar = Resources.Load<GameObject>("prefabs/LargeStar_1");
        typeof(spawnGoodStuff).GetProperty("Current").GetSetMethod(true)?.Invoke(null, new object[] { w.spawner });
        w.hitbox = ShipHitbox.Of(w.rig.ship);
        w.pull = MagnetPull.Ensure(w.rig.ship);
        w.heard = (q, at) => w.quarters += q;
        DustTally.Caught += w.heard;
        return w;
    }

    // Fills the dust pools as a run does (so a survivor can be redrawn bigger, and pieces are reused ones).
    static void Warm(World w) { w.spawner.PrewarmDust(); w.spawner.CompleteDustWarm(); }

    static GameObject Drop(World w, int quarters, Vector3 at)
    {
        var go = DustDrops.IsBit(quarters) ? w.spawner.DropBit(quarters, at) : w.spawner.DropStar(DustDrops.SizeOf(quarters), at);
        DustPourPiece.Ensure(go);
        return go;
    }

    static System.Func<float> Seeded(int seed)
    {
        var r = new System.Random(seed);
        return () => (float)r.NextDouble();
    }

    // ------------------------------------------------------------------ every star there is leaves physics

    // Adopt leaves a piece on physics, silently, when its collider is neither a circle nor a box.
    static void EverySizeAdopted()
    {
        var w = Open(false);
        string left = "";
        foreach (int q in DustPourPiece.Sizes)
        {
            var go = Drop(w, q, new Vector3(0f, 2f, 0f));
            var piece = go.GetComponent<DustPourPiece>();
            if (!piece.Managed || go.GetComponent<Collider2D>() != null || piece.Quarters != q) left += " " + go.name + "(" + q + ")";
        }
        Check("every dust piece of every size is taken out of physics, worth what it was dropped as" + (left.Length > 0 ? " -- LEFT:" + left : ""), left.Length == 0);
        int stars = 0; left = "";
        foreach (var prefab in Resources.LoadAll<GameObject>("Prefabs"))
        {
            if (!PickupArt.IsStarDust(prefab)) continue;
            stars++;
            var go = Object.Instantiate(prefab);
            if (!DustPourPiece.Ensure(go).Managed) left += " " + prefab.name;
            Object.DestroyImmediate(go);
        }
        Check("every star dust prefab is taken out of physics (" + stars + ")" + (left.Length > 0 ? " -- LEFT:" + left : ""), stars >= 3 && left.Length == 0);
        w.Close();
    }

    // ------------------------------------------------------------------ what a piece is made of

    static void Made()
    {
        var w = Open(false);
        var bit = Drop(w, 1, new Vector3(2f, 2f, 0f));
        var star = Drop(w, 4, new Vector3(-2f, 2f, 0f));
        bool bare = true;
        foreach (var go in new[] { bit, star })
            bare &= go.GetComponent<Collider2D>() == null && go.GetComponent<Rigidbody2D>() == null && go.GetComponent<moveItemEnmInStrightLine>() == null
                    && go.GetComponent<DustPourDriver>() == null && go.GetComponent<DustHold>() != null && go.GetComponent<DustPourPiece>().Managed;
        Check("a managed piece has no collider, body, mover or Update of its own (a fraction and a 1)", bare);
        Check("both are in the field (" + DustField.Count + ")", DustField.Count == 2);
        var halo = star.GetComponent<PickupGlow>(); var book = star.GetComponent<PickupFlipbook>();
        Check("the 1 keeps its halo and flipbook, stepped by the field", halo != null && !halo.enabled && book != null && !book.enabled);
        Pooled.Remove(bit);
        Check("back in its pool it leaves the field", DustField.Count == 1);
        var again = Drop(w, 1, new Vector3(2f, 2f, 0f));
        Check("reused, it is back in it, catchable, worth a quarter", again == bit && DustField.Count == 2 && again.GetComponent<DustPourPiece>().Catchable && again.GetComponent<DustPourPiece>().Quarters == 1);
        w.Close();

        var o = Open(true);
        var oldBit = Drop(o, 1, new Vector3(2f, 2f, 0f));
        Check("the old way (OldPhysics) still builds the collider, body, mover and its driver",
              oldBit.GetComponent<Collider2D>() != null && oldBit.GetComponent<Rigidbody2D>() != null && oldBit.GetComponent<moveItemEnmInStrightLine>() != null
              && oldBit.GetComponent<DustPourDriver>() != null && !oldBit.GetComponent<DustPourPiece>().Managed && DustField.Count == 0);
        o.Close();
    }

    // ------------------------------------------------------------------ the shapes against Physics2D

    static void Shapes()
    {
        const int trials = 3000;
        foreach (int quarters in new[] { 1, 3, 16, 4, 12, 20 })
        {
            var n = Open(false);
            var newGo = Drop(n, quarters, Vector3.zero);
            DustField.OldPhysics = true;
            var oldGo = Drop(n, quarters, Vector3.zero);
            DustField.OldPhysics = false;
            var col = oldGo.GetComponent<Collider2D>();
            var piece = newGo.GetComponent<DustPourPiece>();
            var roll = Seeded(100 + quarters);
            var hits = new Collider2D[32];
            var filter = new ContactFilter2D(); filter.useTriggers = true;
            var hull = n.hitbox.Hull;
            var poly = new List<Vector2>(); hull.GetPath(0, poly);
            var world = new Vector2[poly.Count];
            float radius = n.hitbox.Radius;
            int circleWrong = 0, hullWrong = 0;
            float hullGap = 0f;
            for (int i = 0; i < trials; i++)
            {
                var at = new Vector3((roll() - .5f) * 1.6f, (roll() - .5f) * 1.6f - 3f, 0f);
                n.rig.ship.transform.position = new Vector3(0f, -3f, 0f);
                float turn = roll() < .5f ? 0f : (roll() - .5f) * 360f;
                foreach (var go in new[] { oldGo, newGo }) { go.transform.position = at; go.transform.rotation = Quaternion.Euler(0f, 0f, turn); }
                Physics2D.SyncTransforms();
                bool was = false;
                int m = Physics2D.OverlapCircle(n.rig.ship.transform.position, radius, filter, hits);
                for (int k = 0; k < m; k++) was |= hits[k] == col;
                bool now = piece.OverlapsCircle(n.rig.ship.transform.position, radius);
                if (was != now) circleWrong++;
                for (int k = 0; k < poly.Count; k++) world[k] = hull.transform.TransformPoint(poly[k] + hull.offset);
                var d = hull.Distance(col);
                bool touched = d.isOverlapped;
                if (touched != piece.OverlapsPolygon(world, poly.Count)) { hullWrong++; hullGap = Mathf.Max(hullGap, Mathf.Abs(d.distance)); }
            }
            Check(quarters + " quarters: the pickup reach agrees with Physics2D.OverlapCircle on " + (trials - circleWrong) + " of " + trials + " placements", circleWrong <= trials / 200);
            Check(quarters + " quarters: the hull touch agrees with Collider2D.Distance on " + (trials - hullWrong) + " of " + trials + " placements (the rest within " + hullGap.ToString("0.000") + " u of the edge)",
                  hullWrong <= trials / 50 && hullGap <= .03f);
            n.Close();
        }
    }

    // ------------------------------------------------------------------ the same flights, both ways

    struct Flight
    {
        public Dictionary<string, List<Vector3>> paths;   // piece -> where it was, frame by frame (from its drop)
        public Dictionary<string, int> caughtAt;
        public int quarters, pieces, points;
        public float wallet;
    }

    static Flight Fly(int seed, bool old, bool magnet)
    {
        var w = Open(old);
        Warm(w);
        Random.InitState(seed);
        var roll = Seeded(seed);
        var seeds = new Dictionary<int, float>();   // (the gather's swirl seed: by the piece's place in the flight, not by instance id)
        DustGather.SeedOverride = id => { float s; return seeds.TryGetValue(id, out s) ? s : .5f; };
        DustDrops.Roll = Seeded(seed * 31 + 1);
        var f = new Flight { paths = new Dictionary<string, List<Vector3>>(), caughtAt = new Dictionary<string, int>() };
        var live = new Dictionary<DustPourPiece, string>();
        const float dt = 1f / 60f;
        float physics = 0f;
        int drop = 0;
        float speed = moveBackGround.speed;
        moveBackGround.speed = .2f;
        for (int frame = 0; frame < 900; frame++)
        {
            DustDrops.Pump();
            float t = frame * dt;
            w.rig.ship.transform.position = new Vector3(Mathf.Sin(t * 1.3f + seed) * 2.4f, -3f + Mathf.Sin(t * .7f) * .8f, 0f);
            if (frame % 16 == 0 && frame < 600)
            {
                var body = drop % 5 == 4 ? DustPour.Body.Elite : DustPour.Body.Enemy;
                var cluster = body == DustPour.Body.Elite ? DustDrops.Elite() : DustDrops.RollEnemy(DustDrops.Roll);
                DustDrops.Drop(cluster, new Vector3((roll() - .5f) * 5f, -2f + roll() * 4f, 0f), body);
                var fresh = new List<DustPourPiece>();
                foreach (var p in Object.FindObjectsByType<DustPourPiece>(FindObjectsSortMode.None))
                    if (p.Pouring && p.Age == 0f && !live.ContainsKey(p)) fresh.Add(p);
                fresh.Sort((a, b) => a.Flight.delay != b.Flight.delay ? a.Flight.delay.CompareTo(b.Flight.delay) : a.Flight.land.x.CompareTo(b.Flight.land.x));
                for (int k = 0; k < fresh.Count; k++)
                {
                    string key = drop + "/" + k;
                    live[fresh[k]] = key;
                    f.paths[key] = new List<Vector3>();
                    seeds[ClearTarget.Ensure(fresh[k].gameObject).GetInstanceID()] = (drop * 37 + k * 11) % 101 / 101f;
                }
                f.pieces += fresh.Count;
                drop++;
            }
            if (magnet && frame == 420) MagnetPull.Begin(w.rig.ship);
            // the frame, in the order the game has it: the pieces, the pull and the gather, the pickup reach, the physics step
            if (old)
            {
                foreach (var p in new List<DustPourPiece>(live.Keys))
                {
                    if (!p.gameObject.activeSelf) continue;
                    var mover = p.GetComponent<moveItemEnmInStrightLine>();
                    if (mover.enabled) mover.Step(dt);
                    p.Step(dt);
                }
            }
            else DustField.Step(dt, dt);
            if (w.pull.Running) w.pull.Step(dt);
            w.pull.AmbientStep(dt);
            Physics2D.SyncTransforms();
            w.hitbox.CatchPickups();
            for (physics += dt; physics >= .02f; physics -= .02f)
            {
                if (!old) { DustField.Touch(w.rig.cd); continue; }
                Physics2D.SyncTransforms();
                foreach (var p in new List<DustPourPiece>(live.Keys))
                {
                    if (!p.gameObject.activeSelf) continue;
                    var c = p.GetComponent<Collider2D>();
                    if (c.enabled && w.hitbox.Active.Distance(c).isOverlapped) w.rig.trigger(c);
                }
            }
            if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
            var gone = new List<DustPourPiece>();
            foreach (var kv in live)
            {
                if (!kv.Key.gameObject.activeSelf) { f.caughtAt[kv.Value] = frame; gone.Add(kv.Key); }
                else f.paths[kv.Value].Add(kv.Key.transform.position);
            }
            foreach (var p in gone) live.Remove(p);
        }
        moveBackGround.speed = speed;
        f.quarters = w.quarters; f.wallet = score.tutorialCurrency; f.points = (int)RunScore.Total;
        DustDrops.Roll = null;
        DustGather.SeedOverride = null;
        w.Close();
        return f;
    }

    static void Flights()
    {
        var table = new StringBuilder();
        int pieces = 0, samples = 0, off = 0, early = 0, late = 0, only = 0, caughtOld = 0, caughtNew = 0;
        float worst = 0f;
        int shown = 0;
        long qOld = 0, qNew = 0;
        float wOld = 0f, wNew = 0f;
        for (int seed = 1; seed <= 6; seed++)
        {
            var a = Fly(seed, true, seed % 2 == 0);
            var b = Fly(seed, false, seed % 2 == 0);
            int seedOnly = 0;
            float seedWorst = 0f;
            foreach (var kv in a.paths)
            {
                List<Vector3> other;
                if (!b.paths.TryGetValue(kv.Key, out other)) { seedOnly++; continue; }
                for (int i = 0; i < Mathf.Min(kv.Value.Count, other.Count); i++)
                {
                    float d = (kv.Value[i] - other[i]).magnitude;
                    samples++;
                    if (d > .001f) off++;
                    if (d > .001f && shown < 12 && (i == 0 || (kv.Value[i - 1] - other[i - 1]).magnitude <= .001f))
                    {
                        shown++;
                        Debug.Log("[DUSTFIELD] first gap: seed " + seed + " piece " + kv.Key + " frame +" + i + " old " + kv.Value[i].ToString("F3") + " new " + other[i].ToString("F3"));
                    }
                    seedWorst = Mathf.Max(seedWorst, d);
                }
                int ca, cb;
                bool hasA = a.caughtAt.TryGetValue(kv.Key, out ca), hasB = b.caughtAt.TryGetValue(kv.Key, out cb);
                if (hasA != hasB) seedOnly++;
                else if (hasA && ca != cb) { if (cb < ca) early++; else late++; }
            }
            worst = Mathf.Max(worst, seedWorst);
            only += seedOnly; pieces += a.pieces; caughtOld += a.caughtAt.Count; caughtNew += b.caughtAt.Count;
            qOld += a.quarters; qNew += b.quarters; wOld += a.wallet; wNew += b.wallet;
            table.Append("\n  seed ").Append(seed).Append(seed % 2 == 0 ? " (magnet)" : "").Append(": pieces ").Append(a.pieces).Append('/').Append(b.pieces)
                 .Append(", caught ").Append(a.caughtAt.Count).Append('/').Append(b.caughtAt.Count).Append(", quarters ").Append(a.quarters).Append('/').Append(b.quarters)
                 .Append(", wallet ").Append(a.wallet.ToString("0.000")).Append('/').Append(b.wallet.ToString("0.000")).Append(", score ").Append(a.points).Append('/').Append(b.points)
                 .Append(", worst path gap ").Append(seedWorst.ToString("0.0000")).Append(" u");
        }
        Debug.Log("[DUSTFIELD] SIDE BY SIDE (old/new):" + table);
        Debug.Log("[DUSTFIELD] SIDE BY SIDE totals: pieces " + pieces + ", path samples " + samples + ", " + off + " over 0.001 u, worst " + worst.ToString("0.0000") + " u; caught " + caughtOld + "/" + caughtNew +
                  " (a frame earlier " + early + ", later " + late + ", by one side only " + only + "); quarters " + qOld + "/" + qNew + ", wallet " + wOld.ToString("0.000") + "/" + wNew.ToString("0.000"));
        Check("the flights did something (" + caughtOld + " of " + pieces + " pieces caught on colliders)", pieces > 1500 && caughtOld > pieces / 10);
        Check("every piece flies the same path: " + off + " of " + samples + " samples differ by more than 0.001 u (worst " + worst.ToString("0.000") + " u)", off <= samples / 200);
        Check("the same dust is collected (quarters " + qOld + " / " + qNew + ", wallet " + wOld.ToString("0.00") + " / " + wNew.ToString("0.00") + ")",
              Mathf.Abs(qOld - qNew) <= qOld * .01f && Mathf.Abs(wOld - wNew) <= wOld * .01f);
        Check("a catch lands on the same frame but for " + (early + late) + " of " + caughtOld + " (" + only + " caught by one side only)", early + late <= caughtOld / 20 && only <= caughtOld / 100 + 1);
    }

    // ------------------------------------------------------------------ joining loses and gains nothing

    static void Joining()
    {
        int[] sizes = DustPourPiece.Sizes;
        float speed = moveBackGround.speed;
        moveBackGround.speed = 0f;   // (nothing scrolls off the board while it is being joined)
        int boards = 0, joined = 0, replaced = 0, badQuarters = 0, badWallet = 0, badScore = 0, badCap = 0, nearTaken = 0;
        float worstWallet = 0f;
        for (int seed = 1; seed <= 40; seed++)
        {
            var roll = Seeded(500 + seed);
            int n = 40 + (int)(roll() * 260f);
            var kinds = new int[n]; var spots = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                kinds[i] = sizes[Mathf.Min(sizes.Length - 1, (int)(roll() * sizes.Length))];
                spots[i] = new Vector3((roll() - .5f) * 7f, -4f + roll() * 12f, 0f);
            }
            int[] quarters = new int[2], score_ = new int[2];
            float[] wallet = new float[2];
            for (int pass = 0; pass < 2; pass++)
            {
                var w = Open(false);
                if (seed % 8 == 0) Warm(w);
                w.rig.ship.transform.position = new Vector3(0f, -3.5f, 0f);
                for (int i = 0; i < n; i++)
                {
                    var p = Drop(w, kinds[i], spots[i]).GetComponent<DustPourPiece>();
                    p.Begin(DustPour.Roll(DustPour.Body.Enemy, 0f, 0, 1, () => 0f));
                    p.SettleNow();
                    p.transform.position = spots[i];
                }
                var near = new List<DustPourPiece>();
                for (int i = 0; i < DustField.Count; i++) if (((Vector2)(DustField.At(i).transform.position - w.rig.ship.transform.position)).magnitude < DustField.KeepOut) near.Add(DustField.At(i));
                if (pass == 1)
                {
                    DustField.MaxAlive = 25 + (int)(roll() * 40f);
                    for (int k = 0; k < 200 && DustField.Count > DustField.MaxAlive; k++) { if (DustField.Merge() == 0) break; DustField.Step(1f / 30f, 1f / 30f); }
                    for (int k = 0; k < 10; k++) DustField.Step(.05f, .05f);
                    joined += DustField.Joins; replaced += DustField.Replaced;
                    if (DustField.Count > DustField.MaxAlive + near.Count || DustField.Joining != 0) badCap++;
                    // (a piece near the ship may receive, and be redrawn bigger, but never flies off to join)
                    int stillNear = 0;
                    for (int i = 0; i < DustField.Count; i++) if (((Vector2)(DustField.At(i).transform.position - w.rig.ship.transform.position)).magnitude < DustField.KeepOut + .001f) stillNear++;
                    if (stillNear < near.Count) nearTaken++;
                }
                var left = new List<DustPourPiece>();
                for (int i = 0; i < DustField.Count; i++) left.Add(DustField.At(i));
                foreach (var p in left) { w.rig.cd.CatchDust(p); if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish(); }
                quarters[pass] = w.quarters;
                wallet[pass] = score.tutorialCurrency + DustDrops.TakeBankedWallet();
                score_[pass] = (int)RunScore.Total;
                DustField.MaxAlive = DustField.DefaultMaxAlive;
                w.Close();
            }
            boards++;
            int sum = 0; foreach (int q in kinds) sum += q;
            if (quarters[0] != sum || quarters[1] != sum) { badQuarters++; Debug.Log("[DUSTFIELD] board " + seed + ": " + n + " pieces worth " + sum + " quarters, caught " + quarters[0] + " loose / " + quarters[1] + " joined"); }
            worstWallet = Mathf.Max(worstWallet, Mathf.Abs(wallet[0] - wallet[1]));
            if (Mathf.Abs(wallet[0] - wallet[1]) > .002f) badWallet++;
            if (score_[0] != score_[1]) badScore++;
        }
        moveBackGround.speed = speed;
        Debug.Log("[DUSTFIELD] JOINING: " + boards + " random boards, " + joined + " joins, " + replaced + " survivors redrawn bigger");
        Check("every board went down to the cap (" + joined + " joins)", joined > 1000 && badCap == 0);
        Check("no quarter is lost or gained (" + badQuarters + " boards off)", badQuarters == 0);
        Check("no wallet value is lost or gained (" + badWallet + " boards off, worst " + worstWallet.ToString("0.00000") + " of float rounding)", badWallet == 0);
        Check("the score is the same too (" + badScore + " boards off)", badScore == 0);
        Check("nothing near the ship flies off to join (" + nearTaken + " boards where one did)", nearTaken == 0);
    }

    // ------------------------------------------------------------------ a freeze, a revive with CHEST HAUL, planetfall

    // What was dropped is what gets paid: a heap over the cap (some joined, some still flying into another, some still
    // pouring) is frozen, lived through a death and a revive, and swept up as the world is left.
    static void FrozenAndRevived()
    {
        var w = Open(false);
        Warm(w);
        Boosters.SetRunHaulForTest(true);
        float speed = moveBackGround.speed;
        moveBackGround.speed = .2f;
        DustField.MaxAlive = 25;
        w.rig.ship.transform.position = new Vector3(0f, -3.5f, 0f);
        var roll = Seeded(77);
        int sum = 0;
        for (int i = 0; i < 160; i++)
        {
            int q = DustPourPiece.Sizes[i % DustPourPiece.Sizes.Length];
            var p = Drop(w, q, new Vector3((roll() - .5f) * 5f, roll() * 4f, 0f)).GetComponent<DustPourPiece>();
            p.Begin(DustPour.Roll(DustPour.Body.Enemy, 0f, 0, 1, () => .5f));
            if (i < 120) p.SettleNow();
            sum += q;
        }
        var where = new List<Vector3>();
        for (int i = 0; i < DustField.Count; i++) where.Add(DustField.At(i).transform.position);
        for (int i = 0; i < 600; i++) DustField.Step(0f, 0f);
        bool still = where.Count == DustField.Count;
        for (int i = 0; still && i < where.Count; i++) still &= (DustField.At(i).transform.position - where[i]).sqrMagnitude < 1e-8f;
        Check("a stopped world (a pause, a refunded pause, the queue's freeze): no piece moves and nothing is paid", still && w.quarters == 0);
        DustField.Merge();
        Check("(pieces are joining: " + DustField.Joining + " in flight)", DustField.Joining > 0);
        buttonClicks.playerDied = true;
        for (int i = 0; i < 10; i++) DustField.Step(1f / 60f, 1f / 60f);
        buttonClicks.playerDied = false;   // (revived)
        DustField.Merge();
        BoardSweep.Run();
        BoardSweep.Settle();
        if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
        Check("a death, a revive and planetfall's sweep with CHEST HAUL on: paid exactly what was dropped (" + w.quarters + " of " + sum + " quarters)", w.quarters == sum && DustField.Count == 0);
        Boosters.SetRunHaulForTest(false);
        DustField.MaxAlive = DustField.DefaultMaxAlive;
        moveBackGround.speed = speed;
        w.Close();
    }

    // ------------------------------------------------------------------ the bottom, the magnet, the world's end

    static void BoardEnds()
    {
        var w = Open(false);
        var p = Drop(w, 4, new Vector3(1f, 0f, 0f)).GetComponent<DustPourPiece>();
        p.Begin(DustPour.Roll(DustPour.Body.Enemy, 0f, 0, 1, () => .5f));
        p.SettleNow();
        p.transform.position = new Vector3(1f, CameraFit.ViewBottom - DustLinger.BelowSlack - .2f, 0f);
        DustField.Step(1f / 60f, 1f / 60f);
        Check("past the bottom it goes back to its pool and out of the field", !p.gameObject.activeSelf && DustField.Count == 0);

        var far = Drop(w, 2, new Vector3(2.5f, 3f, 0f));
        w.rig.ship.transform.position = new Vector3(0f, -3f, 0f);
        MagnetPull.Begin(w.rig.ship);
        w.pull.Step(1f / 60f);
        Check("the magnet holds it (its hold switched off) and hauls it", !far.GetComponent<DustHold>().enabled && far.transform.position.y < 3f);
        w.pull.End();
        Check("... and lets it go", far.GetComponent<DustHold>().enabled);

        int before = w.quarters;
        BoardSweep.Run();
        BoardSweep.Settle();
        if (PickupBurst.LastPlayed != null) PickupBurst.LastPlayed.Finish();
        Check("the board sweep gathers and pays managed dust (" + (w.quarters - before) + " quarters)", w.quarters - before == 2 && !far.activeSelf && DustField.Count == 0);
        w.Close();
    }
}
