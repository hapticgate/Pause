using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The preview videos (docs/preview-videos.md): the clip registry and its ids, the view's fallback while a clip is missing or not
// yet decoding, the dock card's ULT / ULT MAX / POWER tabs, the Atlas Log DRONES page's roster-as-data (hidden Medic and Shield Warden, the
// wave-2 flag, locked / unlocked steps, the recipe) and its layout on tall, wide, short and square bodies. No decoder runs here:
// PreviewVideoPlayer.Suppressed stands in, and a view is told "first frame in" by hand.
public static class PreviewVideoTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PVID] PASS  " : "[PVID] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PreviewVideoPlayer.Suppressed = true;
        try
        {
            Registry();
            ViewFallback();
            DockTabs();
            Roster();
            Unlocking();
            Store();
            DronesViewLayout();
            Enlarge();
        }
        finally
        {
            PreviewVideoPlayer.Suppressed = false;
            PreviewClips.Reload();
            DroneRoster.Use(null);
            DroneDiscoveryStore.Clear();
        }
        Debug.Log("[PVID] failures: " + fails);
        return fails;
    }

    // Tapping a mini clip opens it big; any tap outside (or Back) closes it; there is no X; it fits every screen shape.
    static void Enlarge()
    {
        PreviewClips.SetIndex("ult-crimsonhalo-stock=a.mp4");
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var anchor = new GameObject("~pv-anchor2").transform;
        var popup = DockPopup.Create(null, font, null);
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        popup.SetDensity(.0132f);
        popup.Show(4, anchor, .3f, false, false, 3200f, 0f);
        PreviewEnlarge.ScreenOverride = new Vector2(1080f, 2520f);
        try
        {
            Check("nothing is enlarged before a tap", !PreviewEnlarge.IsOpen);
            Check("the mini frame is a button (the tap target)", popup.PreviewTapButton != null && popup.PreviewTapButton.interactable);
            popup.PreviewTapButton.onClick.Invoke();
            var big = PreviewEnlarge.Current;
            Check("tapping the mini clip opens the enlarged view", PreviewEnlarge.IsOpen && big != null);
            popup.TapPreviewFrame();
            Check("a second tap does not stack a second one", PreviewEnlarge.Current == big);
            Check("it shows the mini's own picture (no second player)", big.Video != null && !big.Video.enabled && big.Still.gameObject.activeSelf);
            var tex = new Texture2D(2, 2);
            popup.PreviewClipView.OnReady(tex);
            big.Tick(.016f);
            Check("once the clip plays, the big view shows the same texture", big.Video.enabled && big.Video.texture == tex && !big.Still.gameObject.activeSelf);
            Check("the only button is the full-screen dim: no X", big.GetComponentsInChildren<Button>(true).Length == 1 && big.DimButton != null);
            Check("the dim covers the whole screen (nothing underneath is reachable)",
                  big.DimRect.anchorMin == Vector2.zero && big.DimRect.anchorMax == Vector2.one && big.DimButton.targetGraphic.raycastTarget);
            Check("the clip graphics never take the tap (it falls to the dim)", !big.Video.raycastTarget && !big.Still.raycastTarget);
            Check("Back is registered on top", BackNavigator.Top == (object)big);
            // the open animation settles at full size
            big.Tick(PreviewEnlarge.OpenSeconds + .05f);
            Check("it settles at full scale", Mathf.Abs(big.Frame.localScale.x - 1f) < .001f);
            // layouts
            var sizes = new[] { new Vector2(1080f, 2520f), new Vector2(948f, 1048f), new Vector2(2520f, 1080f), new Vector2(1080f, 1920f), new Vector2(300f, 300f) };
            bool fits = true, aspect = true, big_ = true;
            foreach (var size in sizes)
            {
                PreviewEnlarge.ScreenOverride = size;
                big.Tick(.016f);
                var f = big.Frame.sizeDelta;
                fits &= f.x <= size.x && f.y <= size.y && f.x > 0f;
                aspect &= Mathf.Abs((f.x - 10f) / (f.y - 10f) - PreviewClips.Aspect) < .01f;
                big_ &= f.y > size.y * .5f || f.x > size.x * .5f;   // a big picture, not a thumbnail
            }
            Check("it fits 1080x2520, 948x1048, 2520x1080, 1080x1920 and a tiny window", fits);
            Check("the clip keeps its aspect on every screen", aspect);
            Check("and it is big on every screen", big_);
            PreviewEnlarge.ScreenOverride = new Vector2(1080f, 2520f);
            big.Tick(.016f);
            // a tap outside closes it
            big.DimButton.onClick.Invoke();
            Check("tapping outside starts the close", big.Closing && !PreviewEnlarge.IsOpen && !BackNavigator.IsRegistered(big));
            big.Tick(PreviewEnlarge.CloseSeconds + .05f);
            Check("it is gone and the player is the mini's again", PreviewEnlarge.Current == null && popup.PreviewClipView.Playing);
            // Back closes it too
            popup.TapPreviewFrame();
            Check("it opens again", PreviewEnlarge.IsOpen);
            Check("Back is the top layer", BackNavigator.Top is PreviewEnlarge && ((PreviewEnlarge)BackNavigator.Top).Closing == false);
            BackNavigator.Back();
            Check("a Back press closes it (and nothing else)", PreviewEnlarge.Current != null && PreviewEnlarge.Current.Closing);
            popup.TapPreviewFrame();
            Check("a tap during the shrink-out opens a fresh one", PreviewEnlarge.IsOpen && !PreviewEnlarge.Current.Closing);
            PreviewEnlarge.CloseNow();
            Check("CloseNow releases it", PreviewEnlarge.Current == null);
            // hiding the mini's card closes the big view too
            popup.TapPreviewFrame();
            popup.Hide();
            PreviewEnlarge.Current.Tick(.016f);
            Check("hiding the card takes the big view with it", PreviewEnlarge.Current == null);
            Check("with no clip shipped it still opens, on the flipbook still",
                  Reopen(popup, anchor));
        }
        finally
        {
            PreviewEnlarge.CloseNow();
            PreviewEnlarge.ScreenOverride = Vector2.zero;
            PreviewClips.Reload();
            Object.DestroyImmediate(popup.gameObject);
            Object.DestroyImmediate(anchor.gameObject);
        }
        // the Atlas Log drone card's clip opens it as well
        var canvasGo = new GameObject("~pv-canvas2", typeof(RectTransform), typeof(Canvas));
        try
        {
            var view = new AtlasLogDronesView((RectTransform)canvasGo.transform, font);
            view.ApplyLayout(new Rect(-358f, -550f, 716f, 1100f));
            view.Show();
            Check("the Atlas Log drone card's clip is a tap target too", view.VideoTap != null);
            PreviewEnlarge.ScreenOverride = new Vector2(948f, 1048f);
            Check("its tap button has a raycastable graphic (a real finger reaches it)", view.VideoTap.targetGraphic != null && view.VideoTap.targetGraphic.raycastTarget);
            view.VideoTap.onClick.Invoke();
            Check("tapping it opens the enlarged view", PreviewEnlarge.IsOpen);
        }
        finally
        {
            PreviewEnlarge.CloseNow();
            PreviewEnlarge.ScreenOverride = Vector2.zero;
            Object.DestroyImmediate(canvasGo);
        }
    }

    static bool Reopen(DockPopup popup, Transform anchor)
    {
        PreviewClips.SetIndex("");
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        popup.TapPreviewFrame();
        bool ok = PreviewEnlarge.IsOpen && PreviewEnlarge.Current.Still.gameObject.activeSelf && !PreviewEnlarge.Current.Video.enabled;
        PreviewEnlarge.CloseNow();
        return ok;
    }

    static void Registry()
    {
        Check("ship clip ids use the ShipId key: ult-neoncomet-stock / -full, power-neoncomet",
              PreviewClips.ShipUltimate(1, false) == "ult-neoncomet-stock" && PreviewClips.ShipUltimate(1, true) == "ult-neoncomet-full" &&
              PreviewClips.ShipPower(1) == "power-neoncomet");
        Check("no id for the none slot or a ship past the roster", PreviewClips.ShipPower(0) == null && PreviewClips.ShipUltimate(99, false) == null);
        var seen = new HashSet<string>();
        bool all = true;
        foreach (int ship in ShipId.All)
        {
            all &= seen.Add(PreviewClips.ShipUltimate(ship, false)) & seen.Add(PreviewClips.ShipUltimate(ship, true)) & seen.Add(PreviewClips.ShipPower(ship));
        }
        Check("every ship (" + ShipId.Count + ") has three distinct clip ids", all && seen.Count == ShipId.Count * 3);

        // the index asset itself (the Editor also scans the folder, which would hide an empty index): every id, with its exact file
        var asset = Resources.Load<TextAsset>(PreviewClips.IndexResource);
        var built = new Dictionary<string, string>();
        if (asset != null) PreviewClips.Parse(asset.text, built);
        bool shipped = asset != null;
        foreach (int ship in ShipId.All)
            foreach (string id in new[] { PreviewClips.ShipUltimate(ship, false), PreviewClips.ShipUltimate(ship, true), PreviewClips.ShipPower(ship) })
            {
                // (the Gold Warden's crown-chain clips are recorded with its guest ships owned, ShipPreviewRunner.CrownSeconds)
                string file;
                bool ok = built.TryGetValue(id, out file) && System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "StreamingAssets/" + PreviewClips.Folder + "/" + file));
                shipped &= ok;
                if (!ok) Debug.Log("[PVID] missing ship clip " + id);
            }
        Check("every ship's three clips are in the shipped index asset and on disk (" + built.Count + " indexed)", shipped);
        // the v3 roster: every drone (L1, L7), module, evolution (E1, E3) and fusion has its clip shipped (atom fusions have none yet)
        int rosterClips = 0, rosterMissing = 0;
        DroneRoster.Use(null);
        foreach (var entry in DroneRoster.All)
        {
            if (entry.IsAtom) continue;
            foreach (var step in entry.steps)
            {
                rosterClips++;
                string file;
                if (!(built.TryGetValue(step.clip.ToLowerInvariant(), out file) && System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "StreamingAssets/" + PreviewClips.Folder + "/" + file))))
                { rosterMissing++; Debug.Log("[PVID] missing roster clip " + step.clip); }
            }
        }
        Check("every roster step has its clip shipped (" + rosterClips + " clips: 18 drones x2, 19 modules, 20 evolutions x2, 100 fusions)", rosterMissing == 0 && rosterClips == 18 * 2 + 19 + 20 * 2 + 100);
        // every shipped clip id is a ship's or a roster step's (no orphan files riding in the app)
        var known = new HashSet<string>();
        foreach (int ship in ShipId.All) { known.Add(PreviewClips.ShipUltimate(ship, false)); known.Add(PreviewClips.ShipUltimate(ship, true)); known.Add(PreviewClips.ShipPower(ship)); }
        foreach (var entry in DroneRoster.All) foreach (var step in entry.steps) known.Add(step.clip.ToLowerInvariant());
        int orphans = 0;
        foreach (string id in built.Keys) if (!known.Contains(id)) { orphans++; Debug.Log("[PVID] orphan clip " + id); }
        Check("no shipped clip is outside the ship and roster ids (" + orphans + " orphans)", orphans == 0);
        PreviewClips.Reload();
        PreviewClips.SetIndex("# comment\nult-neoncomet-stock=ult-NeonComet-stock.mp4\n\nform-orbitblade-l1.mp4\n  power-dove = power-Dove.mp4  \n=bad\n");
        Check("the index parses id=file, bare file names and comments", PreviewClips.Count == 3);
        Check("ids match case-insensitively", PreviewClips.Has("ULT-NeonComet-STOCK") && PreviewClips.Has("form-orbitblade-l1") && PreviewClips.Has("power-dove"));
        Check("a clip that is not shipped is missing", !PreviewClips.Has("ult-neoncomet-full") && !PreviewClips.Has(null) && !PreviewClips.Has(""));
        string url = PreviewClips.UrlOf("ult-neoncomet-stock");
        Check("the url is StreamingAssets/PreviewVideos/<the file as shipped>", url != null && url.EndsWith("/PreviewVideos/ult-NeonComet-stock.mp4") && PreviewClips.UrlOf("nope") == null);
        PreviewClips.SetIndex("");
        Check("an empty index has no clips", PreviewClips.Count == 0 && !PreviewClips.Has("ult-neoncomet-stock"));
        Check("the shipped index resource exists", Resources.Load<TextAsset>(PreviewClips.IndexResource) != null);
    }

    static GameObject Holder(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        return go;
    }

    static void ViewFallback()
    {
        PreviewClips.SetIndex("ult-neoncomet-stock=ult-neoncomet-stock.mp4");
        var parent = Holder("~pv-parent");
        var still = new GameObject("still", typeof(RectTransform));
        still.transform.SetParent(parent.transform, false);
        var view = PreviewVideoView.Create(parent.transform, "video", still);
        view.SetClip("ult-neoncomet-full");
        Check("a missing clip shows the fallback and plays nothing", view.Current == PreviewVideoView.Status.NoClip && view.ShowsFallback && !view.Raw.enabled && !view.HasClip);
        view.SetClip("ult-neoncomet-stock");
        Check("a shipped clip with no decoder (suppressed) keeps the fallback", view.HasClip && view.ShowsFallback && !view.Playing);
        view.OnReady(Texture2D.whiteTexture);
        Check("the first video frame swaps the fallback for the video", view.Playing && !view.ShowsFallback && view.Raw.enabled && view.Raw.texture == Texture2D.whiteTexture);
        view.OnFailed("boom");
        Check("a decode error brings the fallback back", view.Current == PreviewVideoView.Status.Failed && view.ShowsFallback && !view.Raw.enabled && view.LastError == "boom");
        view.OnReady(Texture2D.whiteTexture);
        parent.SetActive(false);
        Check("hiding the panel stops it and shows the fallback again", !view.Playing && view.Current == PreviewVideoView.Status.NoClip);
        parent.SetActive(true);
        Check("showing it again starts from the clip id", view.ClipId == "ult-neoncomet-stock");
        view.SetClip(null);
        Check("no clip id: the fallback, not an error", view.ShowsFallback && !view.HasClip);
        Object.DestroyImmediate(parent);
    }

    static void DockTabs()
    {
        PreviewClips.SetIndex("ult-crimsonhalo-stock=a.mp4\nult-crimsonhalo-full=b.mp4\npower-crimsonhalo=c.mp4");
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var anchor = new GameObject("~pv-anchor").transform;
        var popup = DockPopup.Create(null, font, null);
        popup.safeView = new Rect(-50f, -50f, 100f, 100f);
        popup.SetDensity(.0132f);
        popup.Show(4, anchor, .3f, false, false, 3200f, 0f);
        Check("the card has three tabs and opens on ULT", DockPopup.TabCount == 3 && popup.PreviewTab == DockPopup.TabUltimate);
        Check("ULT plays the stock ultimate's clip", popup.PreviewClipId == "ult-crimsonhalo-stock");
        popup.TapPreviewTab(DockPopup.TabMaxed);
        Check("ULT MAX plays the fully upgraded clip", popup.PreviewTab == DockPopup.TabMaxed && popup.PreviewClipId == "ult-crimsonhalo-full" && !popup.PreviewShowsPower);
        Check("ULT MAX's text lists every upgrade, with the drone bonuses of each step",
              popup.PreviewLine.StartsWith("ALL " + ShipWeaponUpgrades.MaxLevel + " UPGRADES") && popup.PreviewLine == DockPopup.MaxedLine(4) &&
              popup.PreviewLine.Contains(ShipWeaponUpgrades.StepText(4, ShipWeaponUpgrades.MaxLevel)));
        string ninja = DockPopup.MaxedLine(11);
        Check("a step that only adds a star still lists its cooldown cut (Ninja)", ninja.Contains("-15% COOLDOWN") && ninja.Contains("-20% COOLDOWN"));
        popup.TapPreviewTab(DockPopup.TabPower);
        Check("POWER plays the secret power's clip with its own text", popup.PreviewShowsPower && popup.PreviewClipId == "power-crimsonhalo" &&
              popup.PreviewName == PowerPreview.Name(4, true) && popup.PreviewLine == PowerPreview.Line(4, true) && popup.TriggerText.StartsWith("POWER FIRES"));
        Check("a tab tap stops the auto-alternation", !popup.PreviewAutoAlternates);
        PreviewClips.SetIndex("");
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        Check("another ship restarts on ULT, alternating, and with no clip shows the flipbook still",
              popup.PreviewTab == DockPopup.TabUltimate && popup.PreviewAutoAlternates && popup.PreviewClipView.ShowsFallback && popup.PreviewSprite != null);
        Check("the card's ultimate and power texts are kept for every tab", popup.AttackNameText == PowerPreview.Name(5, false) && popup.PowerNameText == PowerPreview.Name(5, true));
        PreviewClips.Reload();
        bool everyShip = true;
        foreach (int ship in ShipId.All)
        {
            popup.Show(ship, anchor, .3f, false, false, 3200f, 0f);
            for (int tab = 0; tab < DockPopup.TabCount; tab++)
            {
                popup.TapPreviewTab(tab);
                string want = tab == DockPopup.TabPower ? PreviewClips.ShipPower(ship) : PreviewClips.ShipUltimate(ship, tab == DockPopup.TabMaxed);
                everyShip &= popup.PreviewClipId == want && PreviewClips.Has(want);
            }
        }
        Check("every ship's ULT, ULT MAX and POWER tab asks for a clip that is shipped (" + ShipId.Count + " ships)", everyShip);
        PreviewClips.SetIndex("");
        popup.Show(5, anchor, .3f, false, false, 3200f, 0f);
        Check("the preview frame has the clip's portrait shape",
              Mathf.Abs(DockPopup.PreviewFrameW / DockPopup.PreviewFrameH - PreviewClips.Aspect) < .03f);
        popup.Hide();
        Check("hiding the card releases the clip", !popup.PreviewClipView.isActiveAndEnabled);
        Object.DestroyImmediate(popup.gameObject);
        Object.DestroyImmediate(anchor.gameObject);
    }

    static bool Listed(List<DroneEntry> list, string id)
    {
        foreach (var e in list) if (e.id == id) return true;
        return false;
    }

    static void Roster()
    {
        DroneRoster.Use(null);
        var w1 = DroneClipCatalog.Entries(false);
        var w2 = DroneClipCatalog.Entries(true);
        Check("Medic, Shield Warden and Aegis are gone from the roster", DroneRoster.Find("medic") == null && DroneRoster.Find("shield_warden") == null && DroneRoster.Find("aegis") == null && !Listed(w2, "medic"));
        Check("every drone is listed (nothing is behind the old wave-2 flag)", Listed(w1, "orbit_blade") && Listed(w2, "orbit_blade") && Listed(w1, "gunner") && Listed(w1, "deadeye") && w2.Count == w1.Count);
        var blade = DroneRoster.Find("orbit_blade");
        Check("a drone has an L1 and an L7 (max level) clip with the review names",
              blade.category == DroneCategory.Weapon && blade.steps.Length == 2 && blade.steps[0].clip == "form-orbitblade-l1" && blade.steps[1].clip == "form-orbitblade-l7" && blade.steps[1].level == DroneTypes.MaxLevel);
        Check("the L7 tab shows the max level's numbers, not the first step's",
              DroneClipCatalog.Line(DroneRoster.Find("gunner"), 1).Contains("100%") && DroneClipCatalog.Line(DroneRoster.Find("gunner"), 1) != DroneClipCatalog.Line(DroneRoster.Find("gunner"), 0));
        Check("an evolution's hint states its recipe rule (L7 and the module)", DroneRoster.Find("deadeye").howTo.Contains("L7") && DroneRoster.Find("deadeye").howTo.Contains("MODULE"));
        Check("every module (shot or perk) is one module-<type> clip in the Module category",
              DroneRoster.Find("burn").steps[0].clip == "form-burn-l1" && DroneRoster.Find("echo").steps[0].clip == "module-echo" && DroneRoster.Find("echo").steps.Length == 1 &&
              DroneRoster.Find("echo").category == DroneCategory.Module && DroneRoster.Find("big_shot").category == DroneCategory.Module && DroneRoster.Find("big_shot").steps[0].clip == "module-bigshot");
        var halo = DroneRoster.Find("buzzsaw_halo");
        Check("an evolution has its E1 and E3 clips and shows its recipe", halo.category == DroneCategory.Evolution && halo.steps.Length == 2 && halo.steps[0].clip == "fusion-buzzsawhalo" &&
              DroneRoster.RecipeText(halo) == "SAW MOON + RICOCHET");
        Check("atom fusions are listed with atomfusion-<name> clips",
              DroneRoster.Find("atom_bloom") != null && DroneRoster.Find("atom_bloom").steps[0].clip == "atomfusion-bloom" && DroneRoster.Find("atom_bloom").category == DroneCategory.Atom);
        bool unique = true;
        var ids = new HashSet<string>();
        foreach (var e in DroneRoster.All) unique &= ids.Add(e.id) && e.steps.Length > 0 && e.name.Length > 0 && e.howTo.Length > 0;
        Check("every entry has a unique id, a name, how to unlock it and at least one clip", unique);

        // a new roster is data only
        var custom = new List<DroneEntry>
        {
            new DroneEntry { id = "lance_a", name = "LANCE", category = DroneCategory.Weapon, howTo = "A", steps = new[] { new DroneStep("L1", 1, "c-l1"), new DroneStep("L3", 3, "c-l3"), new DroneStep("L5", 5, "c-l5") } },
            new DroneEntry { id = "evo_a", name = "EVO", category = DroneCategory.Evolution, howTo = "B", recipe = new[] { "lance_a", "mod_x" }, story = "A STORY.",
                             steps = new[] { new DroneStep("EVOLVED", 1, "c-evo") } },
        };
        DroneRoster.Use(custom);
        Check("DroneRoster.Use swaps the whole list", DroneClipCatalog.Current.Count == 2 && Listed(DroneClipCatalog.Current, "evo_a") && !Listed(DroneClipCatalog.Current, "gunner"));
        Check("a recipe names known entries and writes unknown ids as words", DroneRoster.RecipeText(custom[1]) == "LANCE + MOD X");
        Check("a story replaces the effect line", DroneClipCatalog.Line(custom[1]) == "A STORY.");
        DroneRoster.Use(null);
    }

    static void Unlocking()
    {
        DroneRoster.Use(null);
        PlayerPrefs.DeleteKey(DroneDiscoveryStore.PrefsKey);
        PlayerPrefs.DeleteKey(DroneDiscoveryStore.UnseenKey);
        PlayerPrefs.DeleteKey(FusionDiscoveryStore.PrefsKey);
        foreach (string flag in LevelUpAchievements.FlagKeys()) PlayerPrefs.DeleteKey(flag);   // a profile that mastered something must not unlock these
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        DroneDiscoveryStore.Reload();
        var gunner = DroneRoster.Find("gunner");
        var blade = DroneRoster.Find("orbit_blade");
        var halo = DroneRoster.Find("buzzsaw_halo");
        Check("the starter Gunner is found from the first run", DroneClipCatalog.IsFound(gunner) && DroneClipCatalog.ClipIfUnlocked(gunner, 0) == "form-gunner-l1" && DroneClipCatalog.ClipIfUnlocked(gunner, 1) == null);
        Check("an unfound drone plays nothing and says how to unlock it", !DroneClipCatalog.IsFound(blade) && DroneClipCatalog.ClipIfUnlocked(blade, 0) == null &&
              DroneClipCatalog.LockedLine(blade, 0) == blade.howTo && DroneClipCatalog.BestStep(blade) == -1);
        Check("a locked evolution still shows its recipe", DroneRoster.RecipeText(halo).Length > 0 && !DroneClipCatalog.IsFound(halo));
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.NewType, type = DroneType.Gunner, from = 0, to = 1 });
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.NewType, type = DroneType.None, from = 0, to = 1 });
        Check("the starter Gunner and a hidden drone never raise the NEW dot", !DroneDiscoveryStore.HasUnseen);
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.NewType, type = DroneType.Pierce, from = 0, to = 1 });
        Check("a first pick of a listed drone does", DroneDiscoveryStore.HasUnseen);
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.NewType, type = DroneType.OrbitBlade, from = 0, to = 1 });
        Check("taking its card finds it: the L1 clip unlocks, the L7 clip stays locked",
              DroneClipCatalog.IsFound(blade) && DroneClipCatalog.ClipIfUnlocked(blade, 0) == "form-orbitblade-l1" && DroneClipCatalog.ClipIfUnlocked(blade, 1) == null &&
              DroneClipCatalog.LockedLine(blade, 1).Contains("L" + DroneTypes.MaxLevel) && DroneDiscoveryStore.HasUnseen);
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.Mastery, type = DroneType.OrbitBlade, from = DroneTypes.MaxLevel, to = DroneTypes.MasteryLevel });
        Check("reaching the max level unlocks the L7 clip", DroneClipCatalog.ClipIfUnlocked(blade, 1) == "form-orbitblade-l7" && DroneClipCatalog.BestStep(blade) == 1);
        DroneDiscoveryStore.OnCardTaken(new PickCard { kind = PickKind.Combo, type = DroneType.BuzzsawHalo, partA = DroneType.OrbitBlade, partB = DroneType.Ricochet, to = 1 });
        Check("a fusion card finds the evolution", DroneClipCatalog.ClipIfUnlocked(halo, 0) == "fusion-buzzsawhalo");
        DroneDiscoveryStore.MarkSeen();
        Check("the NEW dot clears when the page is seen", !DroneDiscoveryStore.HasUnseen);
        PlayerPrefs.SetInt(LevelUpAchievements.MasteryFlagKey(DroneType.Burn), 1);
        Check("an older save's Mastery flag counts", DroneClipCatalog.ClipIfUnlocked(DroneRoster.Find("burn"), 1) == "form-burn-l7");
        var bloom = DroneRoster.Find("atom_bloom");
        FusionDiscoveryStore.Reload();
        Check("an undiscovered atom fusion is locked and shows its hint", !DroneClipCatalog.IsFound(bloom) && DroneClipCatalog.LockedLine(bloom, 0) == bloom.howTo);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 1);
        bool dev = DeveloperUnlocks.Enabled;
        Check("developer mode finds every entry at every step (when available)", !dev || (DroneClipCatalog.IsFound(bloom) && DroneClipCatalog.ClipIfUnlocked(DroneRoster.Find("echo"), 0) == "module-echo" && DroneClipCatalog.ClipIfUnlocked(DroneRoster.Find("gunner"), 1) == "form-gunner-l7"));
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.DeleteKey(LevelUpAchievements.MasteryFlagKey(DroneType.Burn));
    }

    static void Store()
    {
        var m = new Dictionary<string, int>();
        DroneDiscoveryStore.Parse("orbit_blade:5,ricochet:6,bad,x:0,:3,orbit_blade:2", m);
        Check("the log parses (best level per key, junk dropped)", m.Count == 2 && m["orbit_blade"] == 5 && m["ricochet"] == 6);
        Check("serialising is sorted and round-trips", DroneDiscoveryStore.Serialize(m) == "orbit_blade:5,ricochet:6");
        Check("merging keeps the best level of each key", DroneDiscoveryStore.Merge("a:1,b:4", "a:3,c:2") == "a:3,b:4,c:2");
        DroneDiscoveryStore.Clear();
        DroneDiscoveryStore.Note("zeta", 3);
        DroneDiscoveryStore.Note("zeta", 2);
        Check("a lower level never overwrites, and it is saved", DroneDiscoveryStore.Level("zeta") == 3 && PlayerPrefs.GetString(DroneDiscoveryStore.PrefsKey, "").Contains("zeta:3"));
        DroneDiscoveryStore.Clear();
    }

    // ---- the DRONES page on tall, wide, short and square bodies ----

    static Rect Local(RectTransform rt)
    {
        var size = rt.sizeDelta;
        return new Rect(rt.anchoredPosition - size * .5f, size);
    }

    static bool Inside(Rect outer, Rect inner) { return inner.xMin >= outer.xMin - .5f && inner.xMax <= outer.xMax + .5f && inner.yMin >= outer.yMin - .5f && inner.yMax <= outer.yMax + .5f; }

    static bool Scrolled(AtlasLogDronesView view, float w, float h)
    {
        view.ApplyLayout(new Rect(-w * .5f, -h * .5f, w, h));
        return view.Scrolled;
    }

    static void DronesViewLayout()
    {
        DroneRoster.Use(null);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.DeleteKey(DroneDiscoveryStore.PrefsKey);
        DroneDiscoveryStore.Reload();
        PreviewClips.SetIndex("");
        var canvasGo = new GameObject("~pv-canvas", typeof(RectTransform), typeof(Canvas));
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var view = new AtlasLogDronesView((RectTransform)canvasGo.transform, font);
        var bodies = new[]
        {
            new Vector2(716f, 1100f), new Vector2(716f, 760f), new Vector2(900f, 700f), new Vector2(1500f, 640f), new Vector2(2300f, 900f), new Vector2(560f, 900f),
            new Vector2(322f, 760f), new Vector2(322f, 500f), new Vector2(640f, 420f),
        };
        bool fits = true, aspect = true, disjoint = true, rowsOk = true, texts = true;
        view.ApplyLayout(new Rect(-bodies[0].x * .5f, -bodies[0].y * .5f, bodies[0].x, bodies[0].y));
        view.Show();
        Check("the page lists the roster (no hidden entries) and opens on the first found one",
              view.RowCount == DroneClipCatalog.Current.Count && view.Selected >= 0 && view.SelectedEntry == DroneRoster.Find("gunner"));
        foreach (var size in bodies)
        {
            var body = new Rect(-size.x * .5f, -size.y * .5f, size.x, size.y);
            view.ApplyLayout(body);
            var local = new Rect(-size.x * .5f, -size.y * .5f, size.x, size.y);
            // a scrolled body (narrow or short) carries the card at the top of its column: it only has to fit the width
            if (view.Scrolled) fits &= view.CardBounds.width <= size.x + .5f && Inside(local, view.ListBounds);
            else
            {
                fits &= Inside(local, view.CardBounds) && Inside(local, view.ListBounds);
                disjoint &= !view.CardBounds.Overlaps(view.ListBounds);
            }
            texts &= view.StripCount.rectTransform.sizeDelta.x >= 80f && view.StripCount.rectTransform.sizeDelta.y >= 24f &&
                     view.CardLine.rectTransform.sizeDelta.x >= 100f && view.CardLine.rectTransform.sizeDelta.y >= 40f;
            var card = view.CardBounds;
            var vid = Local(view.VideoFrame);
            var cardLocal = new Rect(-card.width * .5f, -card.height * .5f, card.width, card.height);
            fits &= Inside(cardLocal, vid);
            aspect &= Mathf.Abs(vid.width / vid.height - PreviewClips.Aspect) < .02f && vid.width > 40f;
            rowsOk &= view.RowCount > 0 && Inside(new Rect(-view.ListBounds.width * .5f, -2000f, view.ListBounds.width, 4000f), Local(view.RowRect(0)));
        }
        Check("the card and the list stay inside the body and never overlap on every shape", fits && disjoint);
        Check("the header count and the card's text keep a readable box on every shape (narrow cover included)", texts);
        Check("a narrow body scrolls the card with the list", Scrolled(view, 322f, 760f) && !Scrolled(view, 716f, 1100f));
        Check("the clip frame keeps the clip's portrait shape and fits its card on every shape", aspect);
        Check("rows span the list's width", rowsOk);
        view.ApplyLayout(new Rect(-358f, -550f, 716f, 1100f));
        Check("a tall body stacks the card over the list, a wide one puts them side by side", view.HorizontalCard);
        view.ApplyLayout(new Rect(-750f, -320f, 1500f, 640f));
        Check("...wide: card left of the list", !view.HorizontalCard && view.CardBounds.xMax <= view.ListBounds.xMin);
        view.ApplyLayout(new Rect(-358f, -550f, 716f, 1100f));

        // a locked entry: silhouette, "???", how to unlock; no clip asked for
        int locked = -1;
        for (int i = 0; i < view.RowCount; i++) if (!DroneClipCatalog.IsFound(view.RowEntry(i))) { locked = i; break; }
        Check("the roster has locked entries to check", locked >= 0);
        if (locked >= 0)
        {
            view.Select(locked);
            var e = view.SelectedEntry;
            Check("a locked entry shows ??? and how to unlock it", view.CardName.text == AtlasLogDronesView.LockedName && view.CardLine.text == e.howTo);
            Check("a locked entry's art is the ink silhouette and no clip is asked for", AtlasLogUi.IsSilhouette(view.Still) && view.Video.ClipId == null);
            Check("its row reads ??? too", view.RowTitle(locked).text == AtlasLogDronesView.LockedName);
            if (e.recipe.Length > 0) Check("a locked evolution still shows its recipe", view.CardTag.text.Contains(DroneRoster.RecipeText(e)) && view.RowTag(locked).text.Contains(DroneRoster.RecipeText(e)));
        }
        // an unlocked one: its clip id goes to the view, and the step tabs pick L1 / L7
        DroneDiscoveryStore.Note("orbit_blade", DroneTypes.MasteryLevel);
        view.Paint();
        int blade = -1;
        for (int i = 0; i < view.RowCount; i++) if (view.RowEntry(i).id == "orbit_blade") blade = i;
        PreviewClips.SetIndex("form-orbitblade-l1=a.mp4\nform-orbitblade-l7=b.mp4");
        if (blade >= 0)
        {
            view.Select(blade);
            Check("the saw moon row exists", blade >= 0);
        Check("an unlocked entry opens on its best step and asks for that clip", view.Step == 1 && view.Video.ClipId == "form-orbitblade-l7" && view.TabCount == 2 && !AtlasLogUi.IsSilhouette(view.Still));
            view.SelectStep(0);
            Check("the L1 tab asks for the L1 clip", view.Video.ClipId == "form-orbitblade-l1" && view.TabLabel(0).text == "L1");
        }
        view.Hide();
        Check("hiding the page releases the clip (its view is disabled)", !view.Video.isActiveAndEnabled);
        Object.DestroyImmediate(canvasGo);
    }
}
