using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The menus' backdrop (MenuBackdrop): the real in-game BackdropCatalog tile
// layers, a random unlocked world + variant per arrival, never the same twice
// in a row, kept across the menu pages, nothing drawn around the UI.
public static class MenuBackdropTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[MBD] PASS  " : "[MBD] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static int Execute()
    {
        fails = 0;
        MenuBackdrop.Alive = false;   // (the original tests below are about the tiles-only backdrop; the alive ones switch it on)
        var dueWas = MenuBackdropSelection.ColdOpenDue;
        bool spireWas = WorldManager.SpireEnabled;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Unlocks();
            OnlyAtlasLogUnlocked();
            NeverRepeats();
            Persistence();
            RealAssets();
            NoUiObjects();
            Allocation();
            AliveEveryWorld();
            AliveNoGameplay();
            AliveSwapsDontLeak();
            AliveKeepsTheRandomStream();
            AliveDockAndSwitches();
        }
        finally
        {
            MenuBackdrop.Alive = true;
            MenuBackdropSelection.ColdOpenDue = dueWas;
            WorldManager.SpireEnabled = spireWas;
            MenuBackdropSelection.ResetForTests();
            foreach (var m in Object.FindObjectsByType<MenuBackdrop>(FindObjectsSortMode.None)) Object.DestroyImmediate(m.gameObject);
        }
        Debug.Log("[MBD] failures: " + fails);
        return fails;
    }

    static List<MenuBackdropSelection.Pick> List(int highest)
    {
        var l = new List<MenuBackdropSelection.Pick>();
        MenuBackdropSelection.Candidates(highest, l);
        return l;
    }

    static void Unlocks()
    {
        var space = List(0);
        bool onlySpace = space.Count > 0;
        foreach (var p in space) if (p.world != "Space") onlySpace = false;
        Check("a new player (highestWorld 0) is offered only Space: " + space.Count + " backdrops", onlySpace && space.Count >= 2);

        int last = WorldManager.LiveWorldCount - 1;
        for (int h = 0; h <= last; h++)
        {
            var l = List(h);
            bool ok = true;
            foreach (var p in l)
            {
                int idx = -1;
                for (int i = 0; i < WorldManager.LiveWorldCount; i++) if (WorldManager.Worlds[i].displayName == p.world) idx = i;
                if (idx < 0 || idx > h) ok = false;
            }
            Check("highestWorld " + h + " offers only worlds 0.." + h + " (" + l.Count + " backdrops)", ok);
        }
        var all = List(last);
        var seen = new HashSet<string>();
        foreach (var p in all) seen.Add(p.world);
        Check("space + frost + verdant are all offered once reached (" + seen.Count + " worlds)",
              seen.Contains("Space") && seen.Contains("Frost") && seen.Contains("Verdant"));

        // Tide (world 4) has its own backdrop now: all four ground sets join the pool once the player has reached it
        // (highestWorld 4: a developer unlock, or the release switch flipped), and not before
        int tideAt = -1;
        for (int i = 0; i < WorldManager.LiveWorldCount; i++) if (WorldManager.Worlds[i].displayName == "Tide") tideAt = i;
        int tideSets = 0, tideBefore = 0;
        foreach (var p in List(tideAt)) if (p.world == "Tide") tideSets++;
        foreach (var p in List(tideAt - 1)) if (p.world == "Tide") tideBefore++;
        Check("Tide's four ground sets are offered once reached (" + tideSets + ") and not before (" + tideBefore + ")",
              tideAt == 4 && tideSets == 4 && tideBefore == 0);

        // Desert (world 6) has its own backdrop: its four sets join the pool once the player has reached it -- and never before
        int desertAt = -1;
        for (int i = 0; i < WorldManager.LiveWorldCount; i++) if (WorldManager.Worlds[i].displayName == "Desert") desertAt = i;
        int desertSets = 0, desertBefore = 0;
        foreach (var p in List(desertAt)) if (p.world == "Desert") desertSets++;
        foreach (var p in List(desertAt - 1)) if (p.world == "Desert") desertBefore++;
        Check("Desert's four ground sets are offered once reached (" + desertSets + ") and not before (" + desertBefore + ")",
              desertAt == 6 && desertSets == 4 && desertBefore == 0);

        // the PlayerPrefs hook
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 1);
        Check("HighestWorld reads the saved progress", MenuBackdropSelection.HighestWorld() == 1);
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 99);
        Check("HighestWorld is clamped to the world list", MenuBackdropSelection.HighestWorld() == last);
    }

    // The home screen shows only backdrops the player has unlocked (seen in play, the Atlas Log BACKDROPS rule), never a
    // locked one; a fresh save gets Space's first variant, every time.
    static void OnlyAtlasLogUnlocked()
    {
        DeveloperUnlocks.SetEnabled(false);
        int last = WorldManager.LiveWorldCount - 1;
        var all = List(last);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.Reload();
        var fresh = new List<MenuBackdropSelection.Pick>();
        MenuBackdropSelection.Unlocked(0, fresh);
        var firstSpace = List(0)[0];
        Check("a fresh save: only Space's first variant is offered (" + (fresh.Count > 0 ? fresh[0].ToString() : "none") + ")",
              fresh.Count == 1 && fresh[0].Same(firstSpace) && fresh[0].world == "Space");
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, last);
        var freshAll = new List<MenuBackdropSelection.Pick>();
        MenuBackdropSelection.Unlocked(last, freshAll);
        Check("... even with every world reached (a Season 2 reset before the first run)", freshAll.Count == 1 && freshAll[0].Same(firstSpace));
        bool steady = true;
        for (int i = 0; i < 20; i++)
        {
            MenuBackdropSelection.ResetForTests();
            steady &= MenuBackdropSelection.Roll(new System.Random(i)).Same(firstSpace);
            steady &= MenuBackdropSelection.Roll(new System.Random(i)).Same(firstSpace);   // the only one: kept, not failing
        }
        Check("... and every roll is that one (deterministic, safe with a single backdrop)", steady);

        // two unlocked: one Space variant and one Frost variant -- the rolls only ever show those two
        MenuBackdropSelection.Pick space2 = new MenuBackdropSelection.Pick(), frost = new MenuBackdropSelection.Pick();
        foreach (var p in all) { if (p.world == "Space" && !p.Same(firstSpace) && !space2.Valid) space2 = p; if (p.world == "Frost" && !frost.Valid) frost = p; }
        PlayerPrefs.SetString(AtlasLog.PrefsKey, AtlasLogBackdrops.IdFor(space2.world, space2.variant) + "," + AtlasLogBackdrops.IdFor(frost.world, frost.variant));
        AtlasLog.Reload();
        var some = new List<MenuBackdropSelection.Pick>();
        MenuBackdropSelection.Unlocked(last, some);
        Check("only the unlocked backdrops are offered (" + some.Count + ")", some.Count == 2 && some.Exists(p => p.Same(space2)) && some.Exists(p => p.Same(frost)));
        bool onlyThose = true;
        MenuBackdropSelection.ResetForTests();
        var rng = new System.Random(5);
        for (int i = 0; i < 100; i++)
        {
            var p = MenuBackdropSelection.Roll(rng);
            onlyThose &= p.Same(space2) || p.Same(frost);
        }
        Check("100 rolls never show a locked backdrop", onlyThose);
        var dock = MenuBackdropSelection.DockPick(frost, new System.Random(2));
        Check("the dock's Space sky is an unlocked one too (" + dock + ")", dock.Same(space2));
        Check("a world reached but not flown offers nothing of it", !some.Exists(p => p.world != "Space" && p.world != "Frost"));

        DeveloperUnlocks.SetEnabled(true);
        var dev = new List<MenuBackdropSelection.Pick>();
        MenuBackdropSelection.Unlocked(last, dev);
        Check("developer mode shows every backdrop", dev.Count == all.Count);
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.Reload();
        MenuBackdropSelection.ResetForTests();
    }

    static void NeverRepeats()
    {
        foreach (int h in new[] { 0, 1, WorldManager.LiveWorldCount - 1 })
        {
            var l = List(h);
            var rng = new System.Random(7 + h);
            var last = new MenuBackdropSelection.Pick();
            bool repeat = false, offList = false;
            var worldsSeen = new HashSet<string>();
            for (int i = 0; i < 400; i++)
            {
                var p = MenuBackdropSelection.Choose(l, last, rng);
                if (last.Valid && p.Same(last)) repeat = true;
                bool found = false;
                foreach (var c in l) if (c.Same(p)) found = true;
                if (!found) offList = true;
                worldsSeen.Add(p.world);
                last = p;
            }
            Check("highest " + h + ": 400 rolls never repeat the previous world+variant and stay on the unlocked list ("
                  + worldsSeen.Count + " worlds seen)", !repeat && !offList);
        }
        var single = new List<MenuBackdropSelection.Pick> { new MenuBackdropSelection.Pick { world = "Space", variant = 1 } };
        var only = MenuBackdropSelection.Choose(single, single[0], new System.Random(1));
        Check("with a single backdrop available it is kept rather than failing", only.Valid && only.variant == 1);
    }

    static void Persistence()
    {
        MenuBackdropSelection.ResetForTests();
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.LiveWorldCount - 1);
        TestHarness.SeeAllBackdrops();   // every backdrop flown: the roll may pick any of them
        var rng = new System.Random(3);
        var home = MenuBackdropSelection.Enter("startS4", rng);
        int rolls = MenuBackdropSelection.Rolls;
        bool same = true;
        foreach (string page in new[] { "creditsS7", "startS4", "shopS6", "startS4", "leaderboardS3", "startS4" })
            same &= MenuBackdropSelection.Enter(page, rng).Same(home);
        Check("credits / shop / options and back keep the same backdrop (" + home + ")", same && MenuBackdropSelection.Rolls == rolls);

        MenuBackdropSelection.Leave("gameS1");
        var next = MenuBackdropSelection.Enter("startS4", rng);
        Check("returning home from a run rolls a new one, different from the last (" + home + " -> " + next + ")",
              MenuBackdropSelection.Rolls == rolls + 1 && !next.Same(home));

        MenuBackdropSelection.Leave(IntroLaunch.BootScene);
        var third = MenuBackdropSelection.Enter("startS4", rng);
        Check("an app start rolls again, never repeating (" + next + " -> " + third + ")", !third.Same(next));

        // a menu page opened straight from a run (death -> shop) also rolls
        MenuBackdropSelection.Leave("gameS1");
        int r2 = MenuBackdropSelection.Rolls;
        MenuBackdropSelection.Enter("shopS6", rng);
        Check("a menu page entered from a run rolls too", MenuBackdropSelection.Rolls == r2 + 1);
    }

    static void RealAssets()
    {
        var all = List(WorldManager.LiveWorldCount - 1);
        int built = 0;
        foreach (var pick in all)
        {
            var go = new GameObject("~mbdTest");
            var mb = go.AddComponent<MenuBackdrop>();
            bool ok = mb.Build(pick);
            var spec = BackdropCatalog.For(pick.world);
            if (!ok) { Check(pick + " builds from the catalog", false); Object.DestroyImmediate(go); continue; }
            built++;
            var set = mb.Set;
            int tileLayers = 0;
            foreach (var l in spec.layers) if (l.kind != BackdropCatalog.Kind.Pieces) tileLayers++;
            bool ratesMatch = set.Tiles.Count == tileLayers;
            foreach (var t in set.Tiles) ratesMatch &= Mathf.Approximately(t.layer.rate, spec.Rate(t.layer.name));
            bool realArt = true;
            string folder = BackdropCatalog.TileFolder(pick.world, pick.variant);
            foreach (var t in set.Tiles)
            {
                string tex = pick.world == "Space" && t.layer.name == "sky" ? SpaceSkySelection.TextureFor(pick.variant) : t.layer.texture;
                var sprite = Resources.Load<Sprite>(folder + tex);
                realArt &= sprite != null && t.SpriteName == sprite.name;
            }
            Check(pick + ": " + set.Tiles.Count + " catalog tile layers at the catalog's rates, from " + folder + " (real art)",
                  ratesMatch && realArt && set.Tiles.Count > 0);
            Check(pick + ": tiles only (no director, no atlases loaded)",
                  set.Director == null && set.Fx.Count == 0 && set.Anim.Count == 0 && set.Textures.Count == set.Tiles.Count);
            Check(pick + ": graded dimmer than a run, never brighter than the game's lift",
                  AllTilesNotBrighter(set, spec, pick.variant));

            // it scrolls, slowly: the slowest layers move, none faster than a run's start
            var before = new float[set.Tiles.Count];
            for (int i = 0; i < before.Length; i++) before[i] = (float)set.Tiles[i].travel;
            mb.Step(1f);
            bool moves = true;
            for (int i = 0; i < before.Length; i++)
            {
                float d = (float)set.Tiles[i].travel - before[i];
                moves &= d > 0f && d <= MenuBackdrop.Velocity * set.Tiles[i].layer.rate + set.Tiles[i].layer.flow + 1e-4f;
            }
            Check(pick + ": every layer scrolls at the game's own rate at a run's opening speed", moves);
            Object.DestroyImmediate(go);
        }
        Check("a backdrop was built for every unlocked candidate (" + built + "/" + all.Count + ")", built == all.Count && built > 0);

        // only the chosen backdrop is alive: rebuilding replaces the set
        var host = new GameObject("~mbdTest2");
        var m2 = host.AddComponent<MenuBackdrop>();
        m2.Build(all[0]);
        var root1 = m2.Set.Root;
        m2.Build(all[all.Count - 1]);
        Check("a new pick tears the previous set down (one backdrop root alive)",
              root1 == null && host.GetComponentsInChildren<SpriteRenderer>(true).Length > 0 && host.transform.childCount == 1);
        Object.DestroyImmediate(host);
    }

    static bool AllTilesNotBrighter(BackdropSet set, BackdropCatalog.Spec spec, int variant)
    {
        foreach (var t in set.Tiles)
        {
            float game = BackdropGrade.Lift(spec, t.layer, variant);
            if (t.GradeMaterial != null && t.GradeLift > game + 1e-4f) return false;
            if (t.WrapMaterial != null)   // wrap sky: the tint carries the dim
            {
                if (t.layer.tint.r > spec.Find(t.layer.name).tint.r + 1e-4f) return false;
            }
        }
        return true;
    }

    static void NoUiObjects()
    {
        var all = List(WorldManager.LiveWorldCount - 1);
        var go = new GameObject("~mbdTest3");
        var mb = go.AddComponent<MenuBackdrop>();
        mb.Build(all[0]);
        int ui = go.GetComponentsInChildren<Graphic>(true).Length + go.GetComponentsInChildren<Canvas>(true).Length
               + go.GetComponentsInChildren<Shadow>(true).Length + go.GetComponentsInChildren<LineRenderer>(true).Length
               + go.GetComponentsInChildren<MeshRenderer>(true).Length;
        bool onlySprites = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) onlySprites &= r is SpriteRenderer;
        Check("the backdrop adds only tile sprites: no UI graphics, canvases, outlines, lines or meshes", ui == 0 && onlySprites);
        bool neverOverUi = true;
        foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) neverOverUi &= r.sortingOrder < 0;
        Check("every backdrop sprite sorts behind the menu and the title traffic", neverOverUi);
        Object.DestroyImmediate(go);
    }

    static void Allocation()
    {
        var all = List(WorldManager.LiveWorldCount - 1);
        var go = new GameObject("~mbdTest4");
        var mb = go.AddComponent<MenuBackdrop>();
        mb.Build(all[all.Count - 1]);
        for (int i = 0; i < 60; i++) mb.Step(1f / 60f);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 600; i++) mb.Step(1f / 60f); });
        Check("scrolling allocates nothing per frame: " + used + " bytes over 600 frames (meter control " + control + ")",
              !meter || used == 0);
        Object.DestroyImmediate(go);
    }

    // ================================================================ THE ALIVE HOME SCREEN (MenuBackdrop.Alive)

    // Every world the menu can show, every ground set: the world's own director runs behind the menu.
    static List<MenuBackdropSelection.Pick> EveryPick()
    {
        WorldManager.SpireEnabled = true;
        MenuBackdrop.Alive = true;
        MenuBackdropSelection.ColdOpenDue = () => false;   // (a fresh sandbox has not passed the tutorial: the menu is calm until it has)
        return List(WorldManager.LiveWorldCount - 1);
    }

    static List<SpriteRenderer> Pieces(MenuBackdrop mb)
    {
        var tiles = new HashSet<Transform>();
        foreach (var t in mb.Set.Tiles) tiles.Add(t.Holder);
        var list = new List<SpriteRenderer>();
        foreach (var r in mb.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool tile = false;
            for (var p = r.transform; p != null && p != mb.transform; p = p.parent) if (tiles.Contains(p)) tile = true;
            if (!tile && r.gameObject.activeInHierarchy && r.enabled && r.sprite != null) list.Add(r);
        }
        return list;
    }

    static void AliveEveryWorld()
    {
        var all = EveryPick();
        var worlds = new HashSet<string>();
        foreach (var pick in all) worlds.Add(pick.world);
        Check("the alive menu covers every world the menu can show: Space..Spire (" + worlds.Count + ")",
              worlds.Contains("Space") && worlds.Contains("Frost") && worlds.Contains("Verdant") && worlds.Contains("Ember") && worlds.Contains("Tide")
              && worlds.Contains("Storm") && worlds.Contains("Desert") && worlds.Contains("Spire"));
        var ambientWorlds = new Dictionary<string, int>();
        foreach (var pick in all)
        {
            var go = new GameObject("~mbdAlive");
            var mb = go.AddComponent<MenuBackdrop>();
            MenuBackdrop.Alive = true;
            bool ok = mb.Build(pick);
            if (!ok) { Check(pick + " builds alive", false); Object.DestroyImmediate(go); continue; }
            var set = mb.Set;
            Check(pick + ": the world's own director runs, its atlases are loaded (" + set.Director + ")",
                  set.Director != null && set.PieceCount > 0 && (set.Textures.Count > set.Tiles.Count));
            Check(pick + ": no soft cloud shadows over the ground", set.CloudShadows == null);
            Check(pick + ": the director was pre-rolled past the planetfall's cloud ceiling (" + MenuBackdrop.PreRollTicks + " ticks), no deck over the menu",
                  MenuBackdrop.PreRollTicks > 100 && set.Spec.CeilingDensity(set.Director.Elapsed) <= 0.001f);
            for (int i = 0; i < 90; i++) mb.Step(1f / 30f);
            var shown = Pieces(mb);
            Check(pick + ": props, landmarks and loops are drawn (" + shown.Count + " pieces on screen)", shown.Count >= 8);

            // alive: lights blink / loops play / pieces drift -- something visibly changes within a second
            var before = new Dictionary<SpriteRenderer, (Sprite, Color, Vector3)>();
            foreach (var r in shown) before[r] = (r.sprite, r.color, r.transform.position);
            for (int i = 0; i < 15; i++) mb.Step(1f / 30f);
            int changed = 0, flipped = 0;
            foreach (var kv in before)
            {
                var r = kv.Key;
                if (r == null) { changed++; continue; }
                if (r.sprite != kv.Value.Item1 || r.color != kv.Value.Item2) { changed++; flipped++; }
                else if ((r.transform.position - kv.Value.Item3).sqrMagnitude > 1e-8f) changed++;
            }
            Check(pick + ": the screen is alive half a second on (" + changed + " pieces moved or changed, " + flipped + " swapped frame or colour)", changed >= 3 && flipped >= 1);

            long control;
            bool meter = TestHarness.AllocMeterWorks(out control);
            long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 300; i++) mb.Step(1f / 60f); });
            Check(pick + ": the alive menu allocates nothing per frame (" + used + " bytes over 300 frames)", !meter || used == 0);

            // the ambient loops ride their pieces: every emitter renderer is a child of a pooled piece's body (AmbientEmitters.Rig, the points.json binding)
            int amb = 0; bool onPieces = true;
            foreach (var r in shown)
            {
                if (!r.gameObject.name.StartsWith("ambient")) continue;
                amb++;
                var body = r.transform.parent;
                bool riding = r.transform.parent != null && r.transform.parent.name == "body" && r.transform.parent.parent != null && r.transform.parent.parent.parent != null
                             && r.transform.parent.parent.parent.name.StartsWith("Pool_");   // Pool_<layer>/<piece>/body/ambientN
                onPieces &= riding;
                if (!riding) { var path = r.name; for (var p = r.transform.parent; p != null && p != mb.transform; p = p.parent) path = p.name + "/" + path; Debug.Log("[MBD] not on a piece: " + path); }
            }
            Check(pick + ": " + amb + " emitter loops, every one riding a pooled piece's body (smoke, fire, lights sit on their emitters)", onPieces);
            int n; ambientWorlds.TryGetValue(pick.world, out n); ambientWorlds[pick.world] = n + amb;

            bool behind = true;
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sortingOrder >= 0 && r.gameObject.activeInHierarchy && r.enabled && r.sprite != null) { behind = false; Debug.Log("[MBD] order " + r.sortingOrder + " " + r.name + " / " + r.transform.parent.name + " / " + (r.sprite != null ? r.sprite.name : "-")); }
            Check(pick + ": everything the director draws sorts behind the menu and the title traffic", behind);
            Object.DestroyImmediate(go);
        }
        foreach (string w in new[] { "Frost", "Verdant", "Ember", "Tide" })
        {
            int n; ambientWorlds.TryGetValue(w, out n);
            Check(w + ": its ambient emitter loops are on screen on the menu (" + n + " over its ground sets)", n > 0);
        }
    }

    // Nothing of gameplay: no colliders, bodies, behaviours, enemies, hazards, pickups; docks only as closed set pieces.
    static void AliveNoGameplay()
    {
        var all = EveryPick();
        var behavioursBefore = new HashSet<Object>(Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        foreach (var pick in all)
        {
            var go = new GameObject("~mbdAlive2");
            var mb = go.AddComponent<MenuBackdrop>();
            if (!mb.Build(pick)) { Object.DestroyImmediate(go); continue; }
            for (int i = 0; i < 20 * 30; i++) mb.Step(1f / 30f);   // 20 s of menu
            int bad = go.GetComponentsInChildren<Collider2D>(true).Length + go.GetComponentsInChildren<Collider>(true).Length
                    + go.GetComponentsInChildren<Rigidbody2D>(true).Length + go.GetComponentsInChildren<Rigidbody>(true).Length
                    + go.GetComponentsInChildren<AudioSource>(true).Length + go.GetComponentsInChildren<ParticleSystem>(true).Length;
            foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) if (b != mb) bad++;
            Check(pick + ": no colliders, bodies, sounds, particle systems or behaviours under the backdrop (" + bad + ")", bad == 0);
            int stray = 0;
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!behavioursBefore.Contains(b) && b != mb) stray++;
            Check(pick + ": the director spawned no behaviours elsewhere in the scene (" + stray + ")", stray == 0);

            // every elite dock site on screen is still a closed set piece: nothing launched, nothing open
            var sites = new List<LandingSite>();
            mb.Set.Director.LandingSites(sites);
            int open = 0;
            foreach (var s in sites) if (s.Valid) { var sr = s.anchor.GetComponentInChildren<SpriteRenderer>(); if (sr != null && sr.sprite != null && sr.sprite.name.EndsWith("_open")) open++; }
            Check(pick + ": " + sites.Count + " dock sites listed, none open or launching (" + open + ")", open == 0);
            Object.DestroyImmediate(go);
        }
    }

    // World swaps and scene changes: the alive set tears down whole (objects, materials, textures) every time.
    static void AliveSwapsDontLeak()
    {
        var all = EveryPick();
        // one lap first so every lazily cached thing (catalogs, shared materials, points files) exists in the baseline
        var warm = new GameObject("~mbdWarm");
        var wm = warm.AddComponent<MenuBackdrop>();
        foreach (var pick in all) { wm.Build(pick); wm.Step(1f / 30f); }
        Object.DestroyImmediate(warm);
        System.GC.Collect();
        UnityEditor.EditorUtility.UnloadUnusedAssetsImmediate();
        int go0 = Resources.FindObjectsOfTypeAll<GameObject>().Length;
        int mat0 = Resources.FindObjectsOfTypeAll<Material>().Length;
        int tex0 = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
        int spr0 = Resources.FindObjectsOfTypeAll<Sprite>().Length;

        int[] gos = new int[3], mats = new int[3], texs = new int[3], sprs = new int[3];
        for (int lap = 0; lap < 3; lap++)
        {
            // world swaps on one MenuBackdrop (Build replaces the set), then the scene goes (a destroyed MenuBackdrop)
            var go = new GameObject("~mbdSwap");
            var mb = go.AddComponent<MenuBackdrop>();
            foreach (var pick in all) { mb.Build(pick); for (int i = 0; i < 10; i++) mb.Step(1f / 30f); }
            Check("lap " + lap + ": one backdrop root alive after " + all.Count + " swaps", go.transform.childCount == 1);
            Object.DestroyImmediate(go);
            System.GC.Collect();
            // what a scene load does (the atlas sprites and grade materials are unreferenced assets, reclaimed by the sweep)
            UnityEditor.EditorUtility.UnloadUnusedAssetsImmediate();
            gos[lap] = Resources.FindObjectsOfTypeAll<GameObject>().Length;
            mats[lap] = Resources.FindObjectsOfTypeAll<Material>().Length;
            texs[lap] = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            sprs[lap] = Resources.FindObjectsOfTypeAll<Sprite>().Length;
        }
        Debug.Log("[MBD] objects after each lap: go " + go0 + "," + gos[0] + "," + gos[1] + "," + gos[2] + " mat " + mat0 + "," + mats[0] + "," + mats[1] + "," + mats[2]
                  + " tex " + tex0 + "," + texs[0] + "," + texs[1] + "," + texs[2] + " spr " + spr0 + "," + sprs[0] + "," + sprs[1] + "," + sprs[2]);
        Check("swapping through every world and leaving the scene leaks no GameObjects (" + go0 + " -> " + gos[2] + ")", gos[0] <= go0 + 2 && gos[2] == gos[1]);
        Check("... no materials left behind once the sweep has run (" + mats[1] + " -> " + mats[2] + ")", mats[2] <= mats[1]);
        Check("... no textures (" + texs[1] + " -> " + texs[2] + ") or sprites (" + sprs[1] + " -> " + sprs[2] + ") once warm", texs[2] <= texs[1] && sprs[2] <= sprs[1]);
    }

    // The dock parks the alive set (it costs nothing while hidden); the switches (Alive off, the cold open due) keep the tiles-only backdrop.
    // The menu never moves a run's dice: Random.state is the same after building, pre-rolling and running the alive menu.
    static void AliveKeepsTheRandomStream()
    {
        var all = EveryPick();
        var go = new GameObject("~mbdRandom");
        var mb = go.AddComponent<MenuBackdrop>();
        Random.InitState(1234);
        var state = Random.state;
        foreach (var pick in all) { mb.Build(pick); for (int i = 0; i < 30; i++) mb.Step(1f / 30f); }
        Check("building, pre-rolling and running every alive backdrop leaves UnityEngine.Random's state untouched", Random.state.Equals(state));
        Object.DestroyImmediate(go);
    }

    static void AliveDockAndSwitches()
    {
        var all = EveryPick();
        MenuBackdropSelection.Pick frost = all.Find(p => p.world == "Frost");
        var go = new GameObject("~mbdDock");
        var mb = go.AddComponent<MenuBackdrop>();
        MenuBackdrop.Alive = true;
        mb.Build(frost);
        for (int i = 0; i < 30; i++) mb.Step(1f / 30f);
        float t0 = mb.Set.Director.Elapsed;
        bool entered = mb.EnterDock();
        for (int i = 0; i < 60; i++) mb.Step(1f / 30f);
        Check("the dock's Space is tiles-only (no director) and the parked menu set stands still while it is open",
              entered && mb.DockSet != null && mb.DockSet.Director == null && Mathf.Approximately(mb.Set.Director.Elapsed, t0) && !mb.Set.Root.gameObject.activeSelf);
        mb.ExitDock();
        for (int i = 0; i < 30; i++) mb.Step(1f / 30f);
        Check("leaving the dock shows the same alive set again, running on", mb.Set.Root.gameObject.activeSelf && mb.Set.Director.Elapsed > t0 + .9f);

        MenuBackdrop.Alive = false;
        mb.Build(frost);
        Check("Alive off: the original tiles-only backdrop (no director, no atlases)", mb.Set.Director == null && mb.Set.Fx.Count == 0 && mb.Set.Anim.Count == 0);
        MenuBackdrop.Alive = true;
        MenuBackdropSelection.ColdOpenDue = () => true;
        mb.Build(all.Find(p => p.world == "Space"));
        Check("while the cold open is due its calm Space stays tiles-only", mb.Set.Director == null);
        MenuBackdropSelection.ColdOpenDue = () => false;
        Object.DestroyImmediate(go);
    }
}
