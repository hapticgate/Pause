using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "The ship locked in in the space dock is the ship that flies."
//
// For every roster ship this drives the real dock (shopS6): tap its berth,
// press the popup's LOCK IN (no take-off), then LIFT-OFF, then opens gameS1 and runs the real
// spawner, and checks the ship that appears is that ship -- by its art, not
// just its index: the hull's texture is the roster ship's own art, the same
// art its dock berth showed, and stays that way once the 2016 prefab's own
// components (lifeControler, the hull Animator) have had their turn. The
// hand-off between the scenes is PlayerPrefs alone ("spawnShip"), so each
// LOCK IN's saved value is replayed into gameS1.
//
// Also: developer mode, partial ownership and the not-owned fallback, the
// tutorial, BACK then PLAY from the start menu, the per-ship tables, and LOCK IN
// itself: no take-off, kept across a dock re-open, LIFT-OFF flying the locked-in
// ship whatever was browsed since, buying locking in, a skin preview never
// locking in.
public static class ShipSelectionTest
{
    static int fails;

    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SS] PASS  " : "[SS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        collisionDetection.MAXLIFE = 3;
        collisionDetection.lifeCounter = 0;
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetFloat("PlayerCurrecny", 0f);

        RosterTables();
        EveryShipLaunchesItself("all owned", Own(AllIds()), devMode: false);
        EveryShipLaunchesItself("developer mode", Own(), devMode: true);
        DeveloperModeOffFallsBack();
        // The premium berth's BUY now routes to the Shop (a home-scene load); stub the load so the dock
        // test does not try to open a scene the edit-mode run has not got in its build list.
        var realLoad = BackNavigator.LoadScene;
        BackNavigator.LoadScene = scene => { };
        try { PartialOwnership(); }
        finally { BackNavigator.LoadScene = realLoad; ShopCatalog.OpenOnHome = false; }
        LiftOffFliesTheLockedInShip();
        LockInKeepsTheShip();
        BackThenPlayKeepsTheSelection();
        Tutorial();

        DeveloperUnlocks.SetEnabled(false);
        Debug.Log("[SS] failures: " + fails);
        return fails;
    }

    // ------------------------------------------------------------- helpers

    static int[] AllIds()
    {
        var ids = new List<int>(ShipId.All);
        return ids.ToArray();
    }

    // Exactly these ships bought (the starter is owned regardless).
    static int[] Own(params int[] ids)
    {
        for (int i = 0; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey(ShipId.OwnedKey(i));
        foreach (int id in ids) PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
        return ids;
    }

    // Runs one component's own Start/Update (SendMessage would also run
    // every other component's on that GameObject).
    static void Call(Component c, string method)
    {
        var m = c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (m == null) return;
        try { m.Invoke(c, null); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    static string Label(int id)
    {
        return "ship" + id + " (" + shopingShips.NameFor(id) + ")";
    }

    // The roster art a sprite was cut from: "NeonComet_intact_idle1" and
    // "Lightning" both name their ship's ShipId.KeyOf.
    static bool IsArtOf(Sprite sprite, int id)
    {
        if (sprite == null || sprite.texture == null) return false;
        string tex = sprite.texture.name, key = ShipId.KeyOf(id);
        return key != null && (tex == key || tex.StartsWith(key + "_"));
    }

    static string ArtName(Sprite sprite)
    {
        return sprite == null ? "null" : sprite.texture == null ? "no texture" : sprite.texture.name;
    }

    static SpaceDock FreshDock()
    {
        if (SpaceDock.Instance != null) Object.DestroyImmediate(SpaceDock.Instance.gameObject);
        foreach (var old in Object.FindObjectsByType<SpaceDock>(FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        ShopSceneExtender.Build();
        var dock = SpaceDock.Instance;
        if (dock != null) dock.Relayout();
        return dock;
    }

    // Tap the ship's berth -- found by its slot in the cheapest-first rack,
    // not by its bay object, so the slot -> ShipId mapping is what's tested --
    // and press the popup button (LOCK IN if owned; LOCKED IN does nothing). Returns the art the berth
    // showed and what LOCK IN saved.
    static int TapAndPress(SpaceDock dock, int id, out Sprite dockArt)
    {
        dockArt = dock.bays[id] != null ? dock.bays[id].hull.sprite : null;
        int slot = SpaceDock.SlotOf(id);
        dock.Tap(dock.rack.TransformPoint(dock.layout.BayCenter(slot)));
        tappedRight = dock.Selected == id && dock.popup.ShipIndex == id;
        if (dock.Selected == id && dock.popup.Visible) dock.popup.Press();
        return PlayerPrefs.GetInt(ShipId.SelectedKey, -1);
    }

    // Runs gameS1's spawner (the scene must be open) and the ship's own
    // Start/Update, then returns the spawned ship.
    static GameObject SpawnInGame()
    {
        foreach (var old in Object.FindObjectsByType<movePlayer>(FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var spawner = Object.FindFirstObjectByType<spawnShips>();
        if (spawner == null) return null;
        Call(spawner, "Start");
        var player = Object.FindFirstObjectByType<movePlayer>();
        if (player == null) return null;
        var ship = player.gameObject;
        var spawnedHull = ship.GetComponent<SpriteRenderer>();
        spawnedArt = spawnedHull != null ? spawnedHull.sprite : null;
        var life = ship.GetComponent<lifeControler>();
        if (life != null)
        {
            Call(life, "Start");
            Call(life, "Update");
        }
        return ship;
    }

    static bool tappedRight;

    // The hull art right after spawn, before the ship's own Start ran.
    static Sprite spawnedArt;

    static bool AnimatesSprite(Animator animator)
    {
        if (animator == null || !animator.enabled || animator.runtimeAnimatorController == null) return false;
        foreach (var clip in animator.runtimeAnimatorController.animationClips)
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                if (binding.propertyName == "m_Sprite") return true;
        return false;
    }

    // Everything that makes "the ship that flies" ship `id`.
    static void CheckIsShip(string context, GameObject ship, int id, Sprite dockArt)
    {
        string who = context + ": " + Label(id);
        Check(who + " spawned", ship != null);
        if (ship == null) return;
        Check(who + " carries its id (" + ship.name + ")", ShipId.Of(ship) == id);
        var hull = ship.GetComponent<SpriteRenderer>();
        if (dockArt != null)
            Check(who + " spawns with the art its berth showed (" + ArtName(dockArt) + " / " + ArtName(spawnedArt) + ")",
                  IsArtOf(dockArt, id) && spawnedArt != null && dockArt.texture == spawnedArt.texture);
        Check(who + " has no 2016 animator repainting its hull",
              !AnimatesSprite(ship.GetComponent<Animator>()));
        // Let any animator on the hull run, as it would in play mode, where it
        // writes after Update -- over the sprite lifeControler just set.
        var animator = ship.GetComponent<Animator>();
        if (animator != null && animator.enabled && animator.runtimeAnimatorController != null)
        {
            animator.Rebind();
            animator.Update(.3f);
        }
        Sprite art = hull != null ? hull.sprite : null;
        Check(who + " flies its own art (" + ArtName(art) + ")", IsArtOf(art, id));
        Check(who + ": the exhaust resolves the same id", ShipExhaust.IndexFor(ship) == id);
        if (art != null)
        {
            // x ShipScale: the main game (gameS1) flies the hull 1.35x (was the bare normalised size)
            float expected = shopingShips.NormalizedHullScale(shopingShips.SpriteFor(id)) * ShipScale.ForScene(ship.scene);
            Check(who + " is sized from its own hull", Mathf.Abs(ship.transform.localScale.x - expected) < .001f);
        }
    }

    // --------------------------------------------------------------- tests

    static void RosterTables()
    {
        Check("roster has 15 dust ships + the premium Paragon", ShipId.Count == 16 && ShipId.Last == 16 && PremiumShips.StandardCount == 15);
        Check("roster, prices and ids agree",
              shopingShips.Roster.Length == shopingShips.shipTotal &&
              shopingShips.Prices.Length == shopingShips.shipTotal);
        Check("the starter is ship 1", ShipId.Starter == 1 && ShipId.IsOwned(1));
        Check("the save keys are the released ones",
              ShipId.SelectedKey == "spawnShip" && ShipId.OwnedKey(7) == "boughtship7");

        var keys = new HashSet<string>();
        foreach (int id in ShipId.All)
        {
            string who = Label(id);
            string key = ShipId.KeyOf(id);
            Check(who + " has a unique art key (" + key + ")", key != null && keys.Add(key));
            Check(who + " key round-trips", ShipId.FromKey(key) == id);
            Check(who + " name matches the roster", ShipId.NameOf(id) == shopingShips.Roster[id]);
            Check(who + " key is its roster name without spaces",
                  key == shopingShips.Roster[id].Replace(" ", ""));
            Check(who + " art is its own (" + ArtName(shopingShips.SpriteFor(id)) + ")",
                  IsArtOf(shopingShips.SpriteFor(id), id));
            Check(who + " idle art is its own", IsArtOf(shopingShips.IdleSpriteFor(id, 0, 1), id));
            Check(who + " has nozzles", ShipNozzles.Has(id));
            Check(who + " has a loadout entry", ShipLoadoutTable.Has(id) && ShipLoadoutTable.For(id).shipId == id);

            var prefab = Resources.Load<GameObject>(spawnShips.PrefabPathFor(id));
            Check(who + " spawns from a gameplay prefab (" + spawnShips.PrefabPathFor(id) + ")",
                  prefab != null && prefab.GetComponent<movePlayer>() != null &&
                  prefab.name == "ship" + (id <= 7 ? id : 1));
        }
        Check("Turtle's art is not shadowed by the Turtle prefab in Resources",
              Resources.Load<Texture2D>(ShipData.HullPath("Turtle")) != null &&
              IsArtOf(shopingShips.SpriteFor(ShipId.FromKey("Turtle")), 15));
        Check("an object's id comes from its name",
              ShipId.Of(new GameObject("ship12(Clone)")) == 12 && ShipId.Of(new GameObject("ship3")) == 3 &&
              ShipId.Of(new GameObject("Shield")) == ShipId.None && ShipId.Of(new GameObject("ship99")) == ShipId.None);
    }

    static void EveryShipLaunchesItself(string context, int[] owned, bool devMode)
    {
        Own(owned);
        DeveloperUnlocks.SetEnabled(devMode);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);

        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var saved = new Dictionary<int, int>();
        var dockArt = new Dictionary<int, Sprite>();
        // Through the rack's own order: cheapest berth first.
        foreach (int id in SpaceDock.BayOrder)
        {
            var dock = FreshDock();
            if (dock == null) { Check(context + ": the dock builds", false); return; }
            Sprite art;
            saved[id] = TapAndPress(dock, id, out art);
            dockArt[id] = art;
            Check(context + ": berth slot " + SpaceDock.SlotOf(id) + " selects " + Label(id), tappedRight);
            Check(context + ": " + Label(id) + " is parked in full colour, not as a silhouette", !dock.bays[id].Silhouetted);
            Check(context + ": LOCK IN on " + Label(id) + " saves it (" + saved[id] + ")", saved[id] == id);
            Check(context + ": LOCK IN on " + Label(id) + " does not take off, the card reads LOCKED IN",
                  !dock.Launching && dock.popup.Visible && dock.popup.CurrentMode == DockPopup.Mode.LockedIn &&
                  dock.popup.ButtonLabel.text == DockPopup.LockedInText);
            dock.LiftOff();
            Check(context + ": LIFT-OFF then flies " + Label(id), dock.Launching && dock.LiftOffIndex() == id);
        }

        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        foreach (int id in SpaceDock.BayOrder)
        {
            PlayerPrefs.SetInt(ShipId.SelectedKey, saved[id]);
            var ship = SpawnInGame();
            CheckIsShip(context, ship, id, dockArt[id]);
            PerShipComponents(context, ship, id);
        }
        DeveloperUnlocks.SetEnabled(false);
    }

    // The flown ship's own components resolve the same id.
    static void PerShipComponents(string context, GameObject ship, int id)
    {
        if (ship == null) return;
        string who = context + ": " + Label(id);

        var hearts = ship.AddComponent<ShipLivesIndicator>();
        int savedMax = collisionDetection.MAXLIFE;
        collisionDetection.MAXLIFE = ShipLives.Max(ShipId.Of(ship));   // as its collisionDetection.Start sets it
        Call(hearts, "Start");
        int count = 0;
        foreach (Transform c in ship.transform) if (c.name.StartsWith("Heart")) count++;
        Check(who + " floats one heart per life (" + count + " of " + ShipLives.Max(id) + ")",
              count == ShipLives.Max(id));
        collisionDetection.MAXLIFE = savedMax;

        var power = ship.AddComponent<ShipPowerController>();
        try { Call(power, "Start"); } catch (System.Exception) { }
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        object i = typeof(ShipPowerController).GetField("shipIndex", flags).GetValue(power);
        Check(who + " gets its own attack, secret power and weapon id",
              power.Loadout.shipId == id && (int)i == id);

        if (!ShipExhaust.UsesWind(id))
        {
            Transform boost = ship.transform.Find("Boost" + id);
            int nozzles = 0;
            if (boost != null) foreach (Transform c in boost) if (c.name.StartsWith("Nozzle")) nozzles++;
            Check(who + " exhaust has its own nozzle count (" + nozzles + ")",
                  nozzles == ShipNozzles.For(id).Length);
        }
    }

    static void DeveloperModeOffFallsBack()
    {
        Own();
        DeveloperUnlocks.SetEnabled(true);
        PlayerPrefs.SetInt(ShipId.SelectedKey, 9);
        Check("developer mode: an unbought ship is equipped as itself", ShipId.Equipped() == 9);
        DeveloperUnlocks.SetEnabled(false);
        Check("developer mode off: the unbought ship falls back to the starter", ShipId.Equipped() == ShipId.Starter);
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        var ship = SpawnInGame();
        CheckIsShip("developer mode off", ship, ShipId.Starter, null);
        PerShipComponents("developer mode off (selection 9 unowned)", ship, ShipId.Starter);
    }

    static void PartialOwnership()
    {
        int[] owned = { 4, 9, 15 };
        Own(owned);
        PlayerPrefs.SetInt(ShipId.SelectedKey, 4);

        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var saved = new Dictionary<int, int>();
        foreach (int id in ShipId.All)
        {
            PlayerPrefs.SetInt(ShipId.SelectedKey, 4);
            var dock = FreshDock();
            Sprite art;
            saved[id] = TapAndPress(dock, id, out art);
            bool isOwned = id == 1 || System.Array.IndexOf(owned, id) >= 0;
            Check("partial: " + Label(id) + (isOwned ? " shows its art" : " is a black silhouette until bought"),
                  tappedRight && dock.bays[id].Silhouetted == !isOwned);
            if (isOwned)
                Check("partial: LOCK IN on owned " + Label(id) + " saves it, no take-off", saved[id] == id && !dock.Launching);
            else
                Check("partial: unowned " + Label(id) + " offers BUY, keeps the selection",
                      saved[id] == 4 && !dock.Launching && !ShipId.IsOwned(id));
        }

        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        foreach (int id in ShipId.All)
        {
            bool isOwned = id == 1 || System.Array.IndexOf(owned, id) >= 0;
            PlayerPrefs.SetInt(ShipId.SelectedKey, saved[id]);
            CheckIsShip("partial", SpawnInGame(), isOwned ? id : 4, null);
        }

        // A stale save pointing at a ship that isn't owned (or isn't a ship)
        // flies the starter -- and only then.
        foreach (int bad in new[] { 7, 0, -3, 16, 99 })
        {
            PlayerPrefs.SetInt(ShipId.SelectedKey, bad);
            var ship = SpawnInGame();
            CheckIsShip("partial, saved " + bad + " (not an owned ship)", ship, ShipId.Starter, null);
            if (bad == 7) PerShipComponents("partial, saved 7 unowned", ship, ShipId.Starter);
        }
        PlayerPrefs.DeleteKey(ShipId.SelectedKey);
        CheckIsShip("partial, nothing saved", SpawnInGame(), ShipId.Starter, null);

        PlayerPrefs.DeleteKey(ShipId.OwnedKey(1));
        PlayerPrefs.SetInt(ShipId.SelectedKey, 1);
        CheckIsShip("starter without a bought key", SpawnInGame(), 1, null);

        PlayerPrefs.SetString(ShipId.OwnedKey(9), "False");
        PlayerPrefs.SetInt(ShipId.SelectedKey, 9);
        CheckIsShip("bought key \"False\"", SpawnInGame(), ShipId.Starter, null);
    }

    // LIFT-OFF flies the locked-in ship. Tapping (browsing) another ship changes nothing that flies.
    static void LiftOffFliesTheLockedInShip()
    {
        Own(9, 12);
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);

        // Locked in 12, tap 9, press LIFT-OFF (menuButton.play): flies 12.
        PlayerPrefs.SetInt(ShipId.SelectedKey, 12);
        var dock = FreshDock();
        dock.Tap(dock.bays[9].transform.position);
        Check("tapping a ship only browses it: its card offers LOCK IN, nothing is saved",
              dock.Selected == 9 && dock.popup.CurrentMode == DockPopup.Mode.LockIn && PlayerPrefs.GetInt(ShipId.SelectedKey) == 12);
        new GameObject("~menu").AddComponent<menuButton>().play();
        Check("LIFT-OFF after tapping another ship flies the locked-in ship",
              dock.Launching && dock.LiftOffIndex() == 12 && PlayerPrefs.GetInt(ShipId.SelectedKey) == 12);

        // The legacy flyOffChecker hand-off does the same.
        PlayerPrefs.SetInt(ShipId.SelectedKey, 12);
        dock = FreshDock();
        dock.Tap(dock.bays[9].transform.position);
        rotateRight.flyOffChecker = true;
        Call(new GameObject("~rr").AddComponent<rotateRight>(), "Update");
        Check("the flyOffChecker hand-off flies the locked-in ship, not the tapped one",
              dock.Launching && PlayerPrefs.GetInt(ShipId.SelectedKey) == 12);

        // Tapping an unowned ship, then LIFT-OFF, flies the locked-in one.
        PlayerPrefs.SetInt(ShipId.SelectedKey, 12);
        dock = FreshDock();
        dock.Tap(dock.bays[5].transform.position);
        new GameObject("~menu2").AddComponent<menuButton>().play();
        Check("LIFT-OFF with an unowned ship tapped flies the locked-in ship",
              dock.Launching && PlayerPrefs.GetInt(ShipId.SelectedKey) == 12);

        // Nothing tapped: the locked-in ship.
        PlayerPrefs.SetInt(ShipId.SelectedKey, 9);
        dock = FreshDock();
        new GameObject("~menu3").AddComponent<menuButton>().play();
        Check("LIFT-OFF with nothing tapped flies the locked-in ship",
              dock.Launching && PlayerPrefs.GetInt(ShipId.SelectedKey) == 9);

        // LOCK IN 9, browse 12, LIFT-OFF: flies 9.
        PlayerPrefs.SetInt(ShipId.SelectedKey, 12);
        dock = FreshDock();
        dock.Tap(dock.bays[9].transform.position);
        dock.popup.Press();
        dock.Tap(dock.bays[12].transform.position);
        Check("after LOCK IN on 9, browsing 12 shows LOCK IN on 12's card",
              dock.Selected == 12 && dock.popup.CurrentMode == DockPopup.Mode.LockIn && dock.popup.ButtonLabel.text == DockPopup.LockInText);
        new GameObject("~menu4").AddComponent<menuButton>().play();
        Check("LIFT-OFF after locking in 9 and browsing 12 flies 9",
              dock.Launching && dock.LiftOffIndex() == 9 && PlayerPrefs.GetInt(ShipId.SelectedKey) == 9);
    }

    // LOCK IN: equips and saves without taking off, moves with the next LOCK IN, survives leaving the dock, is what
    // buying does, and never takes a skin preview.
    static void LockInKeepsTheShip()
    {
        Own(9, 12);
        PlayerPrefs.SetInt(ShipId.SelectedKey, 12);
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var dock = FreshDock();
        Check("the locked-in ship's berth carries the equipped marker", dock.bays[12].Equipped && !dock.bays[9].Equipped);
        dock.Select(12);
        Check("the locked-in ship's card reads LOCKED IN on the dark fill, no EQUIPPED line",
              dock.popup.CurrentMode == DockPopup.Mode.LockedIn && dock.popup.ButtonLabel.text == DockPopup.LockedInText &&
              dock.popup.ButtonFill == DockPopup.LockedInFill && dock.popup.ButtonLabel.color == DockPopup.LockedInLabel);
        int lockIns = dock.LockIns;
        dock.popup.Press();
        Check("pressing LOCKED IN does nothing", dock.LockIns == lockIns && !dock.Launching && dock.popup.CurrentMode == DockPopup.Mode.LockedIn);

        // lock without launch
        dock.Select(9);
        Check("another owned ship's card offers LOCK IN (ink on cyan)",
              dock.popup.CurrentMode == DockPopup.Mode.LockIn && dock.popup.ButtonFill == DockArt.Cyan && dock.popup.ButtonLabel.color == DockArt.Ink);
        int saves = PrefsSaver.SaveCount, sounds = DockLockInSound.Plays;
        dock.popup.Press();
        Check("LOCK IN equips and saves at once", PlayerPrefs.GetInt(ShipId.SelectedKey) == 9 && ShipId.Equipped() == 9 && PrefsSaver.SaveCount > saves);
        Check("LOCK IN never takes off: the dock stays, the card stays up and reads LOCKED IN",
              !dock.Launching && dock.popup.Visible && dock.Selected == 9 && dock.popup.CurrentMode == DockPopup.Mode.LockedIn);
        Check("the lock-in beat: the bay is powered and its clamps take the hull, with a confirm",
              dock.bays[9].Powered && dock.bays[9].LockingIn && DockLockInSound.Plays == sounds + 1);
        dock.bays[9].SendMessage("StepLockIn", .2f);
        Check("the clamp squashes the hull and flashes it", dock.bays[9].LockInScale < 1f && dock.bays[9].FlashAmount > 0f);
        dock.bays[9].EndLockIn();
        Check("the beat settles back to the rest scale", !dock.bays[9].LockingIn && Mathf.Approximately(dock.bays[9].LockInScale, 1f) && dock.bays[9].FlashAmount == 0f);
        Check("the berth markers move to 9", dock.bays[9].Equipped && !dock.bays[12].Equipped);

        // locking another ship moves the lock
        dock.Select(12);
        dock.popup.Press();
        Check("LOCK IN on 12 moves the lock", ShipId.Equipped() == 12 && dock.popup.CurrentMode == DockPopup.Mode.LockedIn && !dock.Launching);
        dock.Select(9);
        Check("and 9's card offers LOCK IN again", dock.popup.CurrentMode == DockPopup.Mode.LockIn);
        dock.popup.Press();

        // persists across a dock re-open (and what PrefsSaver wrote)
        PrefsSaver.SaveNow();
        PlayerPrefs.Save();
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var shop = Object.FindFirstObjectByType<shopingShips>();
        if (shop != null) Call(shop, "Start");
        dock = FreshDock();
        Check("after leaving and coming back, 9 is still locked in", ShipId.Equipped() == 9 && dock.bays[9].Equipped && dock.LiftOffIndex() == 9);
        dock.Select(9);
        Check("and its card reads LOCKED IN", dock.popup.CurrentMode == DockPopup.Mode.LockedIn);
        dock.Select(12);
        dock.Deselect();
        Check("browsing then closing a card keeps 9 locked in", ShipId.Equipped() == 9 && dock.LiftOffIndex() == 9);

        // a skin preview never locks in
        dock.Select(9);
        int locked = 0;
        for (int skin = 1; skin < ShipSkins.CountFor(9); skin++)
            if (!ShipSkins.IsOwned(9, skin)) { locked = skin; break; }
        if (locked > 0)
        {
            dock.popup.TapSwatch(locked);
            Check("previewing an unbought colour offers BUY, not LOCK IN", dock.PreviewingSkin && dock.popup.CurrentMode == DockPopup.Mode.BuySkin);
            int equippedSkin = ShipSkins.Equipped(9);
            dock.Select(12);
            dock.popup.TapSwatch(locked < ShipSkins.CountFor(12) ? locked : 1);
            dock.LockIn(12);
            Check("LOCK IN over a preview drops the preview: the ship locks in with its own colour",
                  ShipId.Equipped() == 12 && !ShipSkins.IsPreviewing(12) && ShipSkins.Shown(12) == ShipSkins.Equipped(12) &&
                  ShipSkins.Equipped(9) == equippedSkin);
            dock.Select(9);
            dock.popup.TapSwatch(locked);
            dock.LiftOff();
            Check("LIFT-OFF with a preview up flies the locked-in ship without the preview",
                  dock.Launching && PlayerPrefs.GetInt(ShipId.SelectedKey) == 12 && !ShipSkins.IsPreviewing(9));
        }
        else Check("ship 9 has an unbought colour to preview", false);

        // buying locks in
        Own(9, 12);
        PlayerPrefs.SetInt(ShipId.SelectedKey, 9);
        int buy = 3;
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, shopingShips.CostFor(buy) + 10f);
        dock = FreshDock();
        dock.Select(buy);
        Check("an unowned ship's card offers BUY", dock.popup.CurrentMode == DockPopup.Mode.Buy && dock.popup.ButtonLabel.text == "BUY");
        dock.popup.Press();
        Check("buying a ship locks it in", ShipId.IsOwned(buy) && ShipId.Equipped() == buy && dock.LiftOffIndex() == buy && !dock.Launching);
        Check("its card reads LOCKED IN at once", dock.popup.CurrentMode == DockPopup.Mode.LockedIn && dock.popup.ButtonLabel.text == DockPopup.LockedInText);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);

        // the locked-in ship is the one PLAY from home and the tutorial fly
        dock.Select(12);
        dock.popup.Press();
        dock.Select(9);   // browse, never lock
        GameStateReset.Clear();
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        CheckIsShip("PLAY from home after LOCK IN on 12 and browsing 9", SpawnInGame(), 12, null);
        Check("the tutorial (ColdOpen) takes the locked-in ship too", ShipId.Equipped() == 12);
    }

    static void BackThenPlayKeepsTheSelection()
    {
        Own(6, 11);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var dock = FreshDock();
        Sprite art;
        TapAndPress(dock, 6, out art);
        Check("back/play: LOCK IN saved ship 6", PlayerPrefs.GetInt(ShipId.SelectedKey) == 6);

        // Back in the dock (statics re-run, shopingShips.Start runs again),
        // tap another ship but leave with BACK instead of launching.
        EditorSceneLoader.Open("shopS6", OpenSceneMode.Single);
        var shop = Object.FindFirstObjectByType<shopingShips>();
        if (shop != null) Call(shop, "Start");
        dock = FreshDock();
        dock.Tap(dock.bays[11].transform.position);
        GameStateReset.Clear();                       // what BACK does
        EditorSceneLoader.Open("startS4", OpenSceneMode.Single);
        Check("back/play: the locked-in ship stays equipped (" + ShipId.Equipped() + ")", ShipId.Equipped() == 6);

        // PLAY on the start menu goes straight to gameS1.
        EditorSceneLoader.Open("gameS1", OpenSceneMode.Single);
        CheckIsShip("back then PLAY", SpawnInGame(), 6, null);
    }

    static void Tutorial()
    {
        PlayerPrefs.SetString("HasDoneTut", "false");
        Check("before the cold open was passed, launch goes to the home screen (which plays it)", SpaceDock.Destination == IntroLaunch.HomeScene);
        PlayerPrefs.SetString("HasDoneTut", "true");
        Check("after it, launch goes to the run", SpaceDock.Destination == "gameS1");
    }
}
