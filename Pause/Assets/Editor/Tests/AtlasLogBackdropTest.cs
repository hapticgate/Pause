using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The BACKDROPS sub-tab of a discovered world's Atlas Log detail (INFO | BACKDROPS; no top-level tab any more) and the full-screen backdrop viewer: which backdrops exist (a card per world
// variant), when one unlocks (shown in play, persisted in the atlas log's own PrefsKey, never counted in the
// entry totals / NEW dots / Completionist), locked cards reading "???", tapping an unlocked card opening
// the viewer, swipes and arrows stepping through the unlocked backdrops (wrapping), BACK returning to
// the list, Storm's lightning staying inside its caps in the viewer, and that closing the viewer (or the
// atlas log) releases the set, the camera, the RenderTexture and the canvas.
public static class AtlasLogBackdropTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CBD] PASS  " : "[CBD] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly (string name, Rect safe)[] Screens =
    {
        ("phone 800x1280", new Rect(-400f, -640f, 800f, 1280f)),
        ("tall phone 800x1733", new Rect(-400f, -866f, 800f, 1733f)),
        ("notch phone (insets)", new Rect(-400f, -800f, 800f, 1560f)),
        ("small phone 360x640 dp", new Rect(-300f, -533f, 600f, 1066f)),
        ("iPad 960x1280", new Rect(-480f, -640f, 960f, 1280f)),
        ("landscape Mac 2276x1280", new Rect(-1138f, -640f, 2276f, 1280f)),
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        PlayerPrefs.DeleteKey(AtlasLog.NewKey);
        PlayerPrefs.DeleteKey(AtlasLog.AckKey);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        AtlasLog.Reload();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var es = new GameObject("TestEventSystem", typeof(EventSystem));
        AtlasLogPanel panel = null;
        try
        {
            Catalogue();
            DiskPin();
            ThumbPixels();
            Listing();
            Unlocking();
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);   // every world reached: their details are open
            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            panel.ApplyLayout(Screens[0].safe);
            Tab(panel);
            Viewer(panel);
            Navigation(panel);
            StormLightning(panel);
            Releasing(panel);
            Layouts(panel);
        }
        finally
        {
            if (AtlasLogBackdropViewer.IsOpen) AtlasLogBackdropViewer.Current.Close();
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
            Object.DestroyImmediate(es);
            DeveloperUnlocks.SetEnabled(false);
            BackNavigator.ResetHooks();
        }
        Debug.Log("[CBD] failures: " + fails);
        return fails;
    }

    static AtlasLogBackdrop B(string world, int variant) { return AtlasLogBackdrops.Find(world, variant); }

    static void Catalogue()
    {
        var all = AtlasLogBackdrops.All;
        var ids = new HashSet<string>();
        bool unique = true, thumbs = true, titles = true, aligned = true;
        foreach (var b in all)
        {
            unique &= ids.Add(b.id);
            thumbs &= Resources.Load<Texture2D>(b.ThumbResource) != null;
            titles &= !string.IsNullOrEmpty(b.title) && b.title != b.world + " " + b.variant;
            aligned &= WorldManager.Worlds[b.worldIndex].displayName == b.world;
        }
        int expected = 0;
        for (int w = 0; w < WorldManager.LiveWorldCount; w++) if (BackdropCatalog.All.Any(s => s.world == WorldManager.Worlds[w].displayName)) expected += System.Math.Max(1, AtlasLogBackdrops.VariantCount(WorldManager.Worlds[w].displayName));
        Check("every live world lists exactly its own variant count (Space's four skies, each planet's variant sets, Spire's five): " + all.Count, all.Count == expected);
        Check("ids are unique and every card thumbnail loads", unique && thumbs);
        Check("each has its own name and sits under its world, in world order", titles && aligned &&
              all.Select(b => b.worldIndex).SequenceEqual(all.Select(b => b.worldIndex).OrderBy(i => i)));
        Check("names are unique within a world", all.GroupBy(b => b.world).All(g => g.Select(b => b.title).Distinct().Count() == g.Count()));
        Check("ids follow bd_<world>_<variant>", B("Frost", 2).id == "bd_frost_2" && B("Space", 4).id == "bd_space_4");
        Check("Storm and Desert have theirs (Storm's thunderhead field, Desert's salt flat), and Storm's night side and gust front", B("Storm", 2).title == "Thunderhead Field" && B("Storm", 3).title == "Night Side" && B("Storm", 4).title == "Gust Front" && B("Desert", 3).title == "Salt Flat");
    }

    // Every thumbnail a world shows in the Atlas Log (each BACKDROPS card's window, each world card / detail art) resolves to a real,
    // decoded texture whose shown window is opaque and has detail: no empty / transparent layer, no flat fill, no blurred copy.
    // Read from the PNG on disk (the imported texture is not readable on phones), at the window the UI cuts.
    const float MinOpaque = .95f, MinDetail = 8f;

    static void ThumbPixels()
    {
        var bad = new List<string>();
        int windows = 0;
        for (int w = 0; w < WorldManager.Worlds.Length; w++)
        {
            string world = WorldManager.Worlds[w].displayName;
            int n = AtlasLogBackdrops.VariantCount(world);
            for (int v = 1; v <= n; v++)
            {
                var b = new AtlasLogBackdrop(AtlasLogBackdrops.IdFor(world, v), world, w, v, "t");
                var tex = Resources.Load<Texture2D>(b.ThumbResource);
                if (tex == null) { bad.Add(b.id + ": no texture"); continue; }
                windows++;
                string why = WindowProblem(tex, AtlasLogBackdrops.ThumbUv(tex, b.ThumbCentre));
                if (why != null) bad.Add(b.id + " card: " + why);
            }
            if (w == 0) continue;   // Space's card is its sky (SpaceSkyTexture)
            var card = AtlasLogCatalogue.WorldThumbTexture(world);
            if (card == null) { bad.Add(world + " world card: no texture"); continue; }
            windows++;
            string cardWhy = WindowProblem(card, AtlasLogBackdrops.ThumbUv(card, AtlasLogCatalogue.WorldThumbCentre(world)));
            if (cardWhy != null) bad.Add(world + " world card: " + cardWhy);
        }
        foreach (string s in bad) Debug.Log("[CBD] thumb problem: " + s);
        int expected = 0;
        for (int w = 0; w < WorldManager.Worlds.Length; w++) expected += AtlasLogBackdrops.VariantCount(WorldManager.Worlds[w].displayName) + (w > 0 ? 1 : 0);
        Check("every backdrop card window and world card art is a real, opaque, detailed picture (" + windows + " windows)", bad.Count == 0 && windows == expected);
        Check("Spire's world card cuts its sharp ground tile, not the blurred far layer", AtlasLogCatalogue.ThumbIsGround("Spire") &&
              AssetDatabase.GetAssetPath(AtlasLogCatalogue.WorldThumbTexture("Spire")).EndsWith("Spire/Backdrop3/v1/mid.png") && !AtlasLogCatalogue.ThumbIsGround("Frost"));
        int spire = System.Array.FindIndex(WorldManager.Worlds, x => x.displayName == "Spire");
        var gallery = new AtlasLogBackdrop(AtlasLogBackdrops.IdFor("Spire", 5), "Spire", spire, 5, "t");   // (the catalogue lists Spire only once live)
        var conductor = Resources.Load<Texture2D>(gallery.ThumbResource);
        var window = conductor == null ? default(Rect) : AtlasLogBackdrops.ThumbUv(conductor, gallery.ThumbCentre);
        Check("a card window stays inside its tile and is square", conductor != null && window.yMin >= 0f && window.yMax <= 1f && Mathf.Abs(window.height * conductor.height - window.width * conductor.width) < 1f);
        var spireCard = AtlasLogCatalogue.WorldThumbTexture("Spire");
        var pixels = spireCard == null ? default(Rect) : AtlasLogCatalogue.WorldThumbRect(spireCard, "Spire");
        Check("the world card's pixel window is whole pixels inside its tile", spireCard != null && pixels.xMin >= 0f && pixels.yMin >= 0f && pixels.xMax <= spireCard.width && pixels.yMax <= spireCard.height && pixels.width == pixels.height);
    }

    // null when the window is fine, else what is wrong with it.
    static string WindowProblem(Texture2D tex, Rect uv)
    {
        string path = AssetDatabase.GetAssetPath(tex);
        if (string.IsNullOrEmpty(path)) return "not an asset";
        var img = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!img.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(Application.dataPath, "..", path)))) return "does not decode";
            int x0 = Mathf.RoundToInt(uv.x * img.width), y0 = Mathf.RoundToInt(uv.y * img.height);
            int sw = Mathf.RoundToInt(uv.width * img.width), sh = Mathf.RoundToInt(uv.height * img.height);
            const int step = 4;
            var px = img.GetPixels(x0, y0, sw, sh);   // just the window
            int cols = sw / step, rows = sh / step, count = 0, opaque = 0;
            var lum = new float[cols * rows];
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    var c = px[j * step * sw + i * step];
                    count++;
                    if (c.a >= .9f) opaque++;
                    lum[j * cols + i] = (.299f * c.r + .587f * c.g + .114f * c.b) * 255f;
                }
            if (count == 0) return "empty window";
            float opaqueShare = opaque / (float)count;
            double detail = 0; int pairs = 0;
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < cols - 1; i++)
                {
                    float l = lum[j * cols + i];
                    detail += Mathf.Abs(lum[j * cols + i + 1] - l) + Mathf.Abs(lum[(j + 1) * cols + i] - l);
                    pairs++;
                }
            float d = pairs > 0 ? (float)(detail / pairs) : 0f;
            if (opaqueShare < MinOpaque) return "only " + opaqueShare.ToString("0%") + " opaque";
            if (d < MinDetail) return "flat / blurred (detail " + d.ToString("0.0") + ")";
            return null;
        }
        finally { Object.DestroyImmediate(img); }
    }

    // Every world's Atlas Log backdrop list equals the variant folders that really exist on disk (Spire 5, the rest 4; Space's skies),
    // contiguous v1..vN, each with a sky + mid tile and a written title, whether or not the world is live in this build.
    static void DiskPin()
    {
        string root = System.IO.Path.Combine(Application.dataPath, "Art/Backgrounds/Resources");
        int worldsChecked = 0;
        for (int i = 0; i < WorldManager.Worlds.Length; i++)
        {
            string name = WorldManager.Worlds[i].displayName;
            string dir = System.IO.Path.Combine(root, BackdropCatalog.Folder(name));
            int listed = AtlasLogBackdrops.VariantCount(name);
            int onDisk = 0;
            if (name == "Space")
            {
                for (int v = 1; v <= 9; v++) if (System.IO.File.Exists(System.IO.Path.Combine(dir, "sky_0" + v + ".png"))) onDisk++;
            }
            else
            {
                bool contiguous = true;
                for (int v = 1; v <= 9; v++)
                {
                    bool has = System.IO.File.Exists(System.IO.Path.Combine(dir, "v" + v, "sky.png")) && System.IO.File.Exists(System.IO.Path.Combine(dir, "v" + v, "mid.png"));
                    if (has) { onDisk++; if (v != onDisk) contiguous = false; }
                }
                Check(name + ": its variant folders are v1..v" + onDisk + " with no gap", contiguous);
            }
            Check(name + ": the Atlas Log lists " + listed + " backdrops, the folders on disk hold " + onDisk, listed == onDisk);
            bool named = true;
            for (int v = 1; v <= listed; v++) { string t = AtlasLogBackdrops.TitleOf(i, v); named &= !string.IsNullOrEmpty(t) && t != name + " " + v; }
            Check(name + ": every one of its " + listed + " backdrops has a written title", named);
            if (i < WorldManager.LiveWorldCount) Check(name + ": a live world lists all of them", AtlasLogBackdrops.All.Count(b => b.world == name) == System.Math.Max(1, listed));
            if (BackdropCatalog.VariantCount(name) > 0)
            {
                var vs = BackdropVariants.For(name);
                vs.Reset();
                bool all = true;
                for (int v = 1; v <= listed; v++) all &= vs.Installed(v);
                Check(name + ": BackdropVariants knows every one of its " + listed + " sets (the manifest mask and limit are not short)", all && !vs.Installed(listed + 1));
                vs.Reset();
            }
            worldsChecked++;
        }
        Check("every world was pinned (" + worldsChecked + ")", worldsChecked == WorldManager.Worlds.Length);
        Check("Spire has five (Conductor Gallery is the fifth)", AtlasLogBackdrops.VariantCount("Spire") == 5 && AtlasLogBackdrops.TitleOf(7, 5) == "Conductor Gallery");
        Check("the viewer has a dot for the biggest world's set", BackdropVariants.AbsoluteMax >= AtlasLogBackdrops.VariantCount("Spire"));
    }

    static void Listing()
    {
        Check("every world is live: all are listed", AtlasLogBackdrops.ListedCount == AtlasLogBackdrops.All.Count && AtlasLogBackdrops.IsListed(B("Desert", 4)));
    }

    static void Unlocking()
    {
        int total = AtlasLog.Total, found = AtlasLog.DiscoveredCount, unacked = AtlasLog.UnackedNewCount, homeBefore = AtlasLogHomeButton.Total();
        Check("a fresh profile has none unlocked, all read ???", AtlasLogBackdrops.UnlockedCount == 0 && AtlasLogBackdrops.DisplayTitle(B("Frost", 2)) == "???");
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 3);
        Check("reaching a world unlocks none of its backdrops (only being shown them in play does)", AtlasLogBackdrops.UnlockedCount == 0);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);

        Check("showing Frost's variant 2 in play unlocks it (first time true)", AtlasLogBackdrops.SeenInPlay("Frost", 2));
        Check("... under its name and only it", AtlasLogBackdrops.IsUnlocked(B("Frost", 2)) && AtlasLogBackdrops.DisplayTitle(B("Frost", 2)) == "Coast and Harbour" &&
              !AtlasLogBackdrops.IsUnlocked(B("Frost", 1)) && AtlasLogBackdrops.UnlockedCount == 1);
        Check("... stored in the atlas log's own pref", PlayerPrefs.GetString(AtlasLog.PrefsKey).Contains("bd_frost_2"));
        string before = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        Check("seeing it again changes nothing", !AtlasLogBackdrops.SeenInPlay("Frost", 2) && PlayerPrefs.GetString(AtlasLog.PrefsKey) == before);
        AtlasLog.Reload();
        Check("... and it survives a reload", AtlasLogBackdrops.IsUnlocked(B("Frost", 2)));
        Check("backdrops never count in the totals, NEW dots or the home count (total " + AtlasLog.Total + "/" + total + ", found " + AtlasLog.DiscoveredCount + "/" + found + ", unacked " + AtlasLog.UnackedNewCount + "/" + unacked + ", home " + AtlasLogHomeButton.Total() + "/" + homeBefore + ")",
              AtlasLog.Total == total && AtlasLog.DiscoveredCount == found && AtlasLog.UnackedNewCount == unacked && !AtlasLog.IsNew("bd_frost_2") && AtlasLogHomeButton.Total() == homeBefore);
        Check("an unknown variant is ignored", !AtlasLogBackdrops.SeenInPlay("Frost", 9) && !AtlasLogBackdrops.SeenInPlay("Nowhere", 1));

        // the game wiring: WorldBackdrop.Show reports the set it built; the viewer's own sets must not
        string src = System.IO.File.ReadAllText("Assets/Scripts/Worlds/Backdrop/WorldBackdrop.cs");
        Check("WorldBackdrop.Show marks the shown backdrop (Space: the run's sky; planets: the picked variant)",
              src.Contains("AtlasLogBackdrops.SeenInPlay(next.Spec.world, next.Spec.world == \"Space\" ? SpaceSkySelection.Variant : next.Variant)"));
        string menu = System.IO.File.ReadAllText("Assets/Scripts/Worlds/Backdrop/MenuBackdrop.cs");
        // (it reads the unlocks to pick only unlocked skies, AtlasLogBackdrops.Find / IsUnlocked; it never marks one seen)
        Check("the menu backdrop records nothing", !menu.Contains("SeenInPlay") && !menu.Contains("SeeBackdrop") && !menu.Contains("AtlasLog.Discover"));

        // a cloud restore / reset reaches it through the same key
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.OnExternalChange();
        Check("a reset atlas log locks them again", AtlasLogBackdrops.UnlockedCount == 0);

        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode shows every backdrop without writing", AtlasLogBackdrops.IsUnlocked(B("Storm", 2)) && PlayerPrefs.GetString(AtlasLog.PrefsKey) == "");
        AtlasLogBackdrops.SeenInPlay("Storm", 2);
        Check("... and records nothing", PlayerPrefs.GetString(AtlasLog.PrefsKey) == "");
        DeveloperUnlocks.SetEnabled(false);
        Check("turning it off brings the real set back", !AtlasLogBackdrops.IsUnlocked(B("Storm", 2)));

        // three seen backdrops for the rest: Space 1, Frost 2, Storm 3 (world order)
        AtlasLogBackdrops.SeenInPlay("Space", 1);
        AtlasLogBackdrops.SeenInPlay("Frost", 2);
        AtlasLogBackdrops.SeenInPlay("Storm", 2);
        Check("the viewer's list is the unlocked ones in world order",
              string.Join(",", AtlasLogBackdrops.UnlockedList().Select(b => b.id)) == "bd_space_1,bd_frost_2,bd_storm_2");
    }

    // Opens world `world`'s detail on its BACKDROPS sub-tab and returns the gallery.
    static AtlasLogBackdropsView Gallery(AtlasLogPanel panel, int world)
    {
        var entry = AtlasLog.Find(AtlasLogCatalogue.WorldIds[world]);
        if (!panel.InDetail || panel.DetailEntry != entry)
        {
            panel.ShowTab(4);
            panel.SkipAnimations();
            panel.ShowDetail(entry);
        }
        panel.SelectDetailTab(AtlasLogPanel.DetailTabBackdrops);
        panel.SkipAnimations();
        return panel.Backdrops;
    }

    // Taps backdrop `id`'s card in its world's gallery.
    static void Tap(AtlasLogPanel panel, string id)
    {
        var v = Gallery(panel, AtlasLogBackdrops.Find(id).worldIndex);
        v.CardButton(v.CardIndexOf(id)).onClick.Invoke();
    }

    static Rect DetailRect(AtlasLogPanel panel, RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        var a = panel.Panel.InverseTransformPoint(corners[0]);
        var c = panel.Panel.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
    }

    static void Tab(AtlasLogPanel panel)
    {
        Check("nine tabs: ACHIEVEMENTS first, five categories, MUSIC, COMBOS, LOG last; no top-level BACKDROPS tab",
              AtlasLogPanel.TabCount == 9 && AtlasLogPanel.TabsPerRow == 3 && AtlasLogPanel.MusicTab == 6 && AtlasLogPanel.CombosTab == 7 && AtlasLogPanel.LogTab == 8 &&
              Enumerable.Range(0, AtlasLogPanel.TabCount).All(i => panel.TabLabel(i).text != "BACKDROPS"));
        Check("a fresh atlas log shows no backdrop gallery", !panel.BackdropsOpen && !panel.Backdrops.Active);

        // a discovered world's detail has the sub-tab row
        panel.ShowTab(4);
        panel.SkipAnimations();
        panel.ShowDetail(AtlasLog.Find(AtlasLogCatalogue.WorldIds[1]));
        panel.SkipAnimations();
        Check("an unlocked world's detail shows INFO | BACKDROPS, on INFO", panel.SubTabsShown && panel.SubTabLabel(0).text == "INFO" &&
              panel.SubTabLabel(1).text == "BACKDROPS" && panel.DetailTab == AtlasLogPanel.DetailTabInfo && !panel.BackdropsOpen);
        Check("... the sub-tabs are drawn", panel.SubTabFrame(0).gameObject.activeInHierarchy && panel.SubTabFrame(1).gameObject.activeInHierarchy);
        panel.SubTabFrame(1).GetComponent<Button>().onClick.Invoke();
        panel.SkipAnimations();
        var v = panel.Backdrops;
        Check("BACKDROPS opens Frost's gallery in the detail", panel.BackdropsOpen && v.Active && panel.DetailTab == AtlasLogPanel.DetailTabBackdrops && v.WorldFilter == 1);
        Check("one card per Frost backdrop, no other world's, and no section header", v.VisibleCards == 4 && v.VisibleHeaders == 1 &&
              Enumerable.Range(0, v.VisibleCards).All(k => v.CardBackdrop(k).world == "Frost") && !v.HeaderRect(1).gameObject.activeSelf);
        int i = v.CardIndexOf("bd_frost_2"), j = v.CardIndexOf("bd_frost_1");
        Check("an unlocked card shows its name, art and can be tapped",
              v.CardName(i).text == "Coast and Harbour" && v.CardButton(i).interactable && v.CardThumb(i).texture != null && !v.CardLock(i).gameObject.activeSelf);
        Check("a locked card shows ??? a lock and an ink silhouette, and cannot be tapped",
              v.CardName(j).text == "???" && !v.CardButton(j).interactable && v.CardThumb(j).texture == null && v.CardLock(j).gameObject.activeSelf &&
              v.CardThumb(j).color == AtlasLogUi.Silhouette);
        Check("only the unlocked cards of this world load their textures", v.LoadedThumbnails == 1);
        Check("the atlas log counter stays the entry count", panel.Counter.text.EndsWith("DISCOVERED"));
        Check("the strip counts this world's seen backdrops", v.StripCount.text == "1 / 4  SEEN" && v.StripLine.text == AtlasLogBackdropsView.IdleLine);
        Check("the info art and lore are hidden under the gallery", !panel.DetailLore.gameObject.activeInHierarchy);

        // another world shows only its own
        var sp = Gallery(panel, 0);
        Check("Space's gallery shows only Space's four skies", sp.WorldFilter == 0 && sp.VisibleCards == 4 && Enumerable.Range(0, 4).All(k => sp.CardBackdrop(k).world == "Space"));

        // back: gallery -> world detail -> worlds list -> atlas log home
        panel.Back();
        panel.SkipAnimations();
        Check("BACK from the gallery returns to the world detail (INFO)", panel.InDetail && !panel.BackdropsOpen && panel.DetailTab == AtlasLogPanel.DetailTabInfo &&
              !panel.Backdrops.Active && panel.Backdrops.LoadedThumbnails == 0 && panel.DetailLore.gameObject.activeInHierarchy && panel.DetailEntry.id == AtlasLogCatalogue.WorldIds[0]);
        panel.Back();
        panel.SkipAnimations();
        Check("BACK again returns to the worlds list", !panel.InDetail && panel.IsOpen && panel.Category == AtlasLogCategory.Worlds && panel.VisibleCards > 0);
        BackNavigator.Back();
        panel.SkipAnimations();
        Check("and the system back closes the atlas log", !panel.IsOpen);
        AtlasLogPanel.Open(AtlasLogUi.FindFont());
        panel.SkipAnimations();
        panel.ApplyLayout(Screens[0].safe);

        // leaving the gallery by other routes
        Gallery(panel, 1);
        panel.SubTabFrame(0).GetComponent<Button>().onClick.Invoke();
        panel.SkipAnimations();
        Check("INFO brings the lore back and releases the gallery", !panel.BackdropsOpen && panel.Backdrops.LoadedThumbnails == 0 && panel.DetailLore.gameObject.activeInHierarchy);
        Gallery(panel, 1);
        panel.ShowCategory(AtlasLogPanel.Tabs[1]);
        panel.SkipAnimations();
        Check("a category tab leaves the detail and releases the gallery", !panel.InDetail && !panel.BackdropsOpen && !panel.Backdrops.Active && panel.Backdrops.LoadedThumbnails == 0 && panel.VisibleCards > 0);
        Gallery(panel, 1);
        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        Check("the MUSIC tab does too", !panel.InDetail && !panel.Backdrops.Active && panel.MusicOpen);
        panel.ShowTab(4);
        panel.SkipAnimations();

        // a locked world has no sub-tabs; non-world entries neither
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 1);
        AtlasLog.Reload();
        panel.Refresh();
        panel.ShowDetail(AtlasLog.Find(AtlasLogCatalogue.WorldIds[3]));
        panel.SkipAnimations();
        Check("a locked world shows no sub-tabs and cannot open a gallery", !panel.SubTabsShown && !panel.SubTabFrame(1).gameObject.activeSelf && !panel.Backdrops.Active);
        panel.SelectDetailTab(AtlasLogPanel.DetailTabBackdrops);
        Check("... forcing the tab does nothing", !panel.BackdropsOpen && panel.DetailTab == AtlasLogPanel.DetailTabInfo);
        panel.ShowDetail(AtlasLog.Find(AtlasLogCatalogue.PortalId));
        Check("the wormhole portal (not a world) has none either", !panel.SubTabsShown);
        panel.ShowDetail(AtlasLog.Find(AtlasLogCatalogue.WorldIds[1]));
        Check("a reached world (Frost) does", panel.SubTabsShown);
        panel.ShowGrid();
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);
        AtlasLog.Reload();
        panel.Refresh();
        panel.SkipAnimations();
    }

    static int Cameras() { return Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length; }
    static int Targets() { return Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name == "AtlasLogBackdropViewer"); }
    static int Roots() { return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(t => t.name.StartsWith("Backdrop_")); }

    static float Spread(RenderTexture rt, out float mean)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = prev;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        double sum = 0, sq = 0; int n = 0;
        for (int k = 0; k < px.Length; k += 7) { float l = (px[k].r + px[k].g + px[k].b) / 765f; sum += l; sq += l * l; n++; }
        mean = (float)(sum / n);
        return Mathf.Sqrt(Mathf.Max(0f, (float)(sq / n - (sum / n) * (sum / n))));
    }

    static void Viewer(AtlasLogPanel panel)
    {
        var v = panel.Backdrops;
        int cams = Cameras(), targets = Targets(), roots = Roots();
        Check("a locked card does nothing", AtlasLogBackdropViewer.Open(null, B("Frost", 1)) == null && !AtlasLogBackdropViewer.IsOpen);
        Tap(panel, "bd_frost_1");
        Check("... tapping it opens no viewer", !AtlasLogBackdropViewer.IsOpen);

        Tap(panel, "bd_frost_2");
        var viewer = AtlasLogBackdropViewer.Current;
        Check("tapping an unlocked card opens the viewer on it", viewer != null && AtlasLogBackdropViewer.IsOpen && viewer.CurrentBackdrop.id == "bd_frost_2");
        Check("it shows the real backdrop: Frost's own set with its director, variant 2",
              viewer.Set != null && viewer.Set.Complete && viewer.Set.Spec.world == "Frost" && viewer.Set.Variant == 2 && viewer.Set.Director is FrostDirector);
        var frost = viewer.Set.Director as FrostDirector;
        Check("the planetfall's cloud ceiling is already gone (the backdrop itself is in view)", frost != null && frost.CeilingCover < .1f);
        Check("the title and position read out", viewer.Title.text == "Coast and Harbour" && viewer.Sub.text == "FROST   2 / 3");
        int lit = viewer.Dots.Count(d => d.gameObject.activeSelf);
        Check("four dots for Frost's variants, the shown one lit and the others dim",
              lit == 4 && viewer.Dots[1].color == AtlasLogUi.Title && viewer.Dots[1].rectTransform.localScale.x > 1.2f && viewer.Dots[0].color != AtlasLogUi.Title);
        Check("arrows and BACK are there", viewer.PrevButton.gameObject.activeSelf && viewer.NextButton.gameObject.activeSelf && viewer.BackButton != null);
        Check("it draws into its own RenderTexture through its own camera (the scene and the atlas log are untouched)",
              viewer.Target != null && viewer.Target.IsCreated() && viewer.ViewCamera != null && !viewer.ViewCamera.enabled && viewer.ViewCamera.targetTexture == viewer.Target &&
              Cameras() == cams + 1 && Targets() == targets + 1 && Roots() == roots + 1);
        for (int k = 0; k < 20; k++) viewer.Step(1f / 30f);
        float mean, spread = Spread(viewer.Target, out mean);
        Check("the frame shows the backdrop, not a blank (mean " + mean.ToString("0.00") + ", spread " + spread.ToString("0.000") + ")", mean > .03f && spread > .02f);
        Check("it covers the whole screen and takes the touches (the atlas log underneath cannot be tapped)",
              viewer.ViewImage.raycastTarget && viewer.ViewImage.rectTransform.anchorMin == Vector2.zero && viewer.ViewImage.rectTransform.anchorMax == Vector2.one);
        Check("the viewer is above the atlas log panel", viewer.GetComponent<Canvas>().sortingOrder > panel.GetComponent<Canvas>().sortingOrder);
        Check("it scrolls slowly (the run's start rate), on unscaled time", WorldBackdrop.ScrollVelocity(0f) <= 8f && viewer.SecondsShown > .5f);
        Check("the Android back / Escape layer is the viewer's", BackNavigator.Top == (object)viewer);

        // opaque: a full-screen solid backing under the picture, above the atlas log, so nothing of it shows through
        Check("the viewer covers the atlas log opaquely (solid black full-screen backing beneath the picture)",
              viewer.Backing != null && viewer.Backing.color.a >= 1f && viewer.Backing.transform.GetSiblingIndex() < viewer.ViewImage.transform.GetSiblingIndex() &&
              (panel.GetComponentInParent<Canvas>() == null || viewer.GetComponent<Canvas>().sortingOrder > panel.GetComponentInParent<Canvas>().sortingOrder) &&
              !AtlasLogReplayViewer.OpaqueBackground(new Color(.2f, .3f, .4f, 0f)).a.Equals(0f));

        // BACK goes back to the list
        viewer.BackButton.onClick.Invoke();
        Check("BACK closes it and the Atlas Log list is still there", !AtlasLogBackdropViewer.IsOpen && panel.IsOpen && panel.BackdropsOpen && panel.Backdrops.Active);
        Check("... with everything released (camera, RenderTexture, backdrop objects)", Cameras() == cams && Targets() == targets && Roots() == roots);
        Check("the atlas log owns Back again", BackNavigator.Top == (object)panel);

        // the system back does the same
        Tap(panel, "bd_frost_2");
        Check("it opens again", AtlasLogBackdropViewer.IsOpen);
        BackNavigator.Back();
        Check("the system back closes the viewer first, not the atlas log", !AtlasLogBackdropViewer.IsOpen && panel.IsOpen && panel.BackdropsOpen);
    }

    static PointerEventData Pointer(Vector2 pos)
    {
        return new PointerEventData(EventSystem.current) { position = pos, pressPosition = pos, button = PointerEventData.InputButton.Left };
    }

    static void Swipe(AtlasLogBackdropViewer viewer, Vector2 from, Vector2 to)
    {
        var go = viewer.ViewImage.gameObject;
        ExecuteEvents.Execute(go, Pointer(from), ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(go, Pointer(to), ExecuteEvents.pointerUpHandler);
    }

    static void Navigation(AtlasLogPanel panel)
    {
        Check("swipe rule: left = next, right = previous, short / vertical / diagonal = nothing",
              AtlasLogBackdropViewer.SwipeDirection(new Vector2(-400f, 20f), 1080f) == 1 && AtlasLogBackdropViewer.SwipeDirection(new Vector2(400f, -20f), 1080f) == -1 &&
              AtlasLogBackdropViewer.SwipeDirection(new Vector2(-60f, 0f), 1080f) == 0 && AtlasLogBackdropViewer.SwipeDirection(new Vector2(-300f, 400f), 1080f) == 0 &&
              AtlasLogBackdropViewer.SwipeDirection(new Vector2(-300f, 250f), 1080f) == 0 && AtlasLogBackdropViewer.SwipeDirection(new Vector2(-70f, 0f), 400f) == 1);

        var v = panel.Backdrops;
        Tap(panel, "bd_frost_2");
        var viewer = AtlasLogBackdropViewer.Current;
        Check("three unlocked: Space 1, Frost 2, Storm 3", viewer.Count == 3 && viewer.Index == 1);

        Swipe(viewer, new Vector2(800f, 1200f), new Vector2(200f, 1180f));
        Check("a real swipe left starts the step to the next backdrop", viewer.Dipping);
        viewer.Close();

        // deterministic stepping from here on
        Tap(panel, "bd_frost_2");
        viewer = AtlasLogBackdropViewer.Current;
        viewer.MoveNow(1);
        Check("next from Frost 2 is Storm 2: its own set, director and name",
              viewer.CurrentBackdrop.id == "bd_storm_2" && viewer.Set.Spec.world == "Storm" && viewer.Set.Variant == 2 && viewer.Set.Director is StormDirector &&
              viewer.Title.text == "Thunderhead Field" && viewer.Sub.text == "STORM   3 / 3");
        Check("only one set is alive after a step", Roots() == 1);
        viewer.MoveNow(1);
        Check("next from the last wraps to the first (Space, its sky variant 1)", viewer.CurrentBackdrop.id == "bd_space_1" && viewer.Set.Spec.world == "Space" && viewer.Set.Director is SpaceDirector && viewer.Index == 0);
        viewer.MoveNow(-1);
        Check("previous from the first wraps to the last", viewer.CurrentBackdrop.id == "bd_storm_2");
        viewer.MoveNow(-1);
        Check("previous steps back", viewer.CurrentBackdrop.id == "bd_frost_2" && viewer.Set.Variant == 2);
        for (int k = 0; k < 10; k++) viewer.Step(1f / 30f);
        float mean, spread = Spread(viewer.Target, out mean);
        Check("each step renders (mean " + mean.ToString("0.00") + ")", mean > .03f && spread > .02f);

        // the on-screen arrows (an invisible hit area each)
        viewer.NextButton.onClick.Invoke();
        Check("the next arrow starts a step", viewer.Dipping);
        viewer.Close();

        // the real thing: the pointer events of an arrow tap
        Tap(panel, "bd_frost_2");
        viewer = AtlasLogBackdropViewer.Current;
        ExecuteEvents.Execute(viewer.PrevButton.gameObject, Pointer(Vector2.zero), ExecuteEvents.pointerClickHandler);
        Check("a tap on the previous arrow starts a step", viewer.Dipping);
        viewer.Close();

        // one unlocked backdrop: nothing to step to, no arrows
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "bd_frost_2");
        AtlasLog.Reload();
        panel.Refresh();
        Tap(panel, "bd_frost_2");
        viewer = AtlasLogBackdropViewer.Current;
        Check("with a single unlocked backdrop the arrows are hidden and a swipe does nothing",
              viewer.Count == 1 && !viewer.PrevButton.gameObject.activeSelf && !viewer.NextButton.gameObject.activeSelf);
        viewer.MoveNow(1);
        Check("... and stepping stays put", viewer.CurrentBackdrop.id == "bd_frost_2");
        viewer.Close();

        // restore the three
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "bd_space_1,bd_frost_2,bd_storm_2");
        AtlasLog.Reload();
        panel.Refresh();
    }

    // The viewer runs the director's own lightning schedule: its caps hold there too.
    static void StormLightning(AtlasLogPanel panel)
    {
        var v = panel.Backdrops;
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "bd_space_1,bd_frost_2,bd_storm_1,bd_storm_2");
        AtlasLog.Reload();
        panel.Refresh();
        foreach (string id in new[] { "bd_storm_1", "bd_storm_2" })
        {
            Tap(panel, id);
            var viewer = AtlasLogBackdropViewer.Current;
            var storm = viewer.Set.Director as StormDirector;
            Check(id + ": the viewer's Storm backdrop is the real StormDirector", storm != null);
            if (storm == null) { viewer.Close(); continue; }
            // 120 s of viewing at 30 fps: no light above the caps, no more than 3 pulses in any second
            int worst = 0, last = storm.Flashes, seconds = 120;
            var perSecond = new Queue<int>();
            float peak = 0f;
            for (int sec = 0; sec < seconds; sec++)
            {
                int before = storm.Flashes;
                for (int f = 0; f < 30; f++)
                {
                    viewer.Set.Tick(1f / 30f, WorldBackdrop.ScrollVelocity(0f));
                    peak = Mathf.Max(peak, storm.FlashLevel);
                }
                int pulses = storm.Flashes - before;
                worst = Mathf.Max(worst, pulses);
                last = storm.Flashes;
            }
            Check(id + ": lightning flashed in 120 s of viewing (" + last + " pulses) yet stayed within its caps (peak " + peak.ToString("0.00") + ", worst second " + worst + " pulses)",
                  last > 0 && peak <= 1.001f && worst <= 3);
            viewer.Close();
        }
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "bd_space_1,bd_frost_2,bd_storm_2");
        AtlasLog.Reload();
        panel.Refresh();
    }

    static void Releasing(AtlasLogPanel panel)
    {
        var v = panel.Backdrops;
        int cams = Cameras(), targets = Targets(), roots = Roots();
        var objs = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        for (int round = 0; round < 3; round++)
        {
            Tap(panel, "bd_frost_2");
            var viewer = AtlasLogBackdropViewer.Current;
            viewer.MoveNow(1);
            viewer.MoveNow(1);
            for (int k = 0; k < 5; k++) viewer.Step(1f / 30f);
            viewer.Close();
        }
        Check("open / step / close three times leaks nothing (cameras, RenderTextures, backdrop roots, scene objects)",
              Cameras() == cams && Targets() == targets && Roots() == roots &&
              Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == objs);
        Check("close twice is harmless", !AtlasLogBackdropViewer.IsOpen);

        // closing the atlas log while the viewer is up takes the viewer with it
        Tap(panel, "bd_frost_2");
        Check("viewer up", AtlasLogBackdropViewer.IsOpen);
        panel.Close();
        panel.SkipAnimations();
        Check("closing the atlas log closes the viewer and releases the thumbnails", !AtlasLogBackdropViewer.IsOpen && Cameras() == cams && Targets() == targets &&
              Roots() == roots && v.LoadedThumbnails == 0);
        Check("leaving the atlas log hid the tab: reopening starts on the list again", !panel.BackdropsOpen);
        AtlasLogPanel.Open(AtlasLogUi.FindFont());
        panel.SkipAnimations();
        panel.ApplyLayout(Screens[0].safe);
    }

    static bool Inside(Rect outer, Rect inner) { return inner.xMin >= outer.xMin - .5f && inner.xMax <= outer.xMax + .5f && inner.yMin >= outer.yMin - .5f && inner.yMax <= outer.yMax + .5f; }

    static void Layouts(AtlasLogPanel panel)
    {
        foreach (var (name, safe) in Screens)
        {
            panel.ApplyLayout(safe);
            Canvas.ForceUpdateCanvases();
            var l = panel.CurrentLayout;
            // the tab row, nine tabs in three rows
            bool tabs = true, hit = true, fit = true;
            for (int i = 0; i < AtlasLogPanel.TabCount; i++)
            {
                var t = AtlasLogPanel.TabRect(l, i);
                tabs &= Inside(l.tabs, t);
                for (int j = 0; j < i; j++) tabs &= !AtlasLogPanel.TabRect(l, j).Overlaps(t);
                hit &= t.width + AtlasLogPanel.TabGap >= 96f && t.height + AtlasLogPanel.TabRowGap >= 96f;
            }
            Check(name + ": nine tabs (3 + 3 + 3) sit in the tab band, no overlap, each a >= 96-unit touch target", tabs && hit);

            var v = Gallery(panel, 5);
            panel.ApplyLayout(safe);
            Canvas.ForceUpdateCanvases();
            var d = l.detail;
            var s0 = DetailRect(panel, panel.SubTabFrame(0).rectTransform);
            var s1 = DetailRect(panel, panel.SubTabFrame(1).rectTransform);
            Check(name + ": the INFO | BACKDROPS row sits inside the detail, apart, each a >= 96-unit touch target", panel.SubTabsShown &&
                  Inside(d, s0) && Inside(d, s1) && !s0.Overlaps(s1) && s0.width + AtlasLogPanel.SubTabSplit >= 96f && s0.height + AtlasLogPanel.SubTabGap >= 96f);
            var vr = DetailRect(panel, v.Viewport);
            Check(name + ": the gallery sits under the sub-tabs, inside the detail", Inside(d, vr) && vr.yMax <= Mathf.Min(s0.yMin, s1.yMin) + .5f);
            bool cards = true, names = true;
            for (int i = 0; i < v.VisibleCards; i++)
            {
                var r = v.CardRect(i);
                cards &= r.sizeDelta.x >= 100f && r.sizeDelta.y >= 130f;
                names &= !string.IsNullOrEmpty(v.CardName(i).text);
            }
            Check(name + ": the cards are finger-sized and named, the list scrolls (" + v.ContentHeight.ToString("0") + " tall)", cards && names && v.ContentHeight > 0f);

            // the viewer
            DeveloperUnlocks.SetEnabled(true);
            var b = B("Storm", 2);
            var viewer = AtlasLogBackdropViewer.Open(AtlasLogUi.FindFont(), b);
            viewer.ApplyLayout(safe);
            Canvas.ForceUpdateCanvases();
            var vl = AtlasLogBackdropViewer.ComputeLayout(safe);
            bool inside = Inside(safe, vl.title) && Inside(safe, vl.sub) && Inside(safe, vl.dots) && Inside(safe, vl.prev) && Inside(safe, vl.next);
            Check(name + ": the viewer's controls sit inside the safe area", inside);
            var parts = new[] { vl.title, vl.sub, vl.dots, vl.prev, vl.next };
            bool clear = true;
            for (int i = 0; i < parts.Length; i++) for (int j = 0; j < i; j++) clear &= !parts[i].Overlaps(parts[j]);
            Check(name + ": ... and none overlap each other", clear);
            Check(name + ": each arrow is a >= 96-unit touch target", vl.prev.width >= 96f && vl.prev.height >= 96f && vl.next.width >= 96f);
            Check(name + ": BACK is the shared BackButton", viewer.BackControl != null && viewer.BackButton == viewer.BackControl.Button);
            Check(name + ": the title fits on one line or shrinks to fit (never truncated)", FitsAt(viewer.Title, 13) && FitsAt(viewer.Sub, 11));
            Check(name + ": the target matches the screen's aspect", Mathf.Abs((float)viewer.Target.width / viewer.Target.height - (float)ScreenInfo.Width / ScreenInfo.Height) < .02f);
            viewer.Close();
            DeveloperUnlocks.SetEnabled(false);
        }
        panel.ApplyLayout(Screens[0].safe);
    }

    static Rect Drawn(AtlasLogPanel panel, RectTransform rt, AtlasLogBackdropViewer viewer)
    {
        var root = (RectTransform)viewer.transform;
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        var a = root.InverseTransformPoint(corners[0]);
        var c = root.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
    }

    static bool FitsAt(Text t, int minPx)
    {
        var rect = t.rectTransform.rect.size;
        var settings = t.GetGenerationSettings(rect);
        settings.resizeTextForBestFit = false;
        settings.fontSize = minPx;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        float ppu = Mathf.Max(t.pixelsPerUnit, .0001f);
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / ppu <= rect.y + .5f;
    }
}
