using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AtlasLogTest: the catalogue table, spawner coverage, discovery and inventory, the discovery hooks,
// developer mode and the source checks.
public static partial class AtlasLogTest
{
    // ---- The table itself ----

    static void CheckCatalogue()
    {
        var entries = AtlasLog.Entries;
        Check("catalogue has entries (" + entries.Length + ")", entries.Length > 30);

        var ids = new HashSet<string>();
        foreach (var e in entries)
        {
            Check(e.id + " id is unique", ids.Add(e.id));
            Check(e.id + " has a name", !string.IsNullOrEmpty(e.name) && e.name.Trim().Length > 0);
            Check(e.id + " has lore", !string.IsNullOrEmpty(e.lore) && e.lore.Trim().Length > 20);
            Check(e.id + " lore is short (<= 3 sentences, log excepted)",
                  e.category == AtlasLogCategory.Log || AtlasLogCatalogue.IsBulleted(e) || SentenceCount(e.lore) <= 3);
            Check(e.id + " sprite resolves", e.Sprite != null);
            foreach (string m in e.matches)
                Check(e.id + " match '" + m + "' resolves back to it", AtlasLog.IdForName(m) == e.id);
        }

        // Each entry should show art the player can tell apart: identical
        // image content (even under different file names) means one entry.
        var seenArt = new Dictionary<string, string>();
        foreach (var e in entries)
        {
            var sprite = e.Sprite;
            // The Hunter is defined by behaviour and may share a hull with its family.
            if (sprite == null || e.category == AtlasLogCategory.Ships || e.category == AtlasLogCategory.Log || e.id == "enemy_chaser") continue;
            string path = AssetDatabase.GetAssetPath(sprite.texture);
            string content = string.IsNullOrEmpty(path) ? sprite.texture.GetInstanceID().ToString() : Hash(path);
            string key = content + "|" + sprite.rect;
            string other;
            Check(e.id + " has art distinct from other entries" + (seenArt.TryGetValue(key, out other) ? " (same as " + other + ")" : ""),
                  !seenArt.ContainsKey(key));
            seenArt[key] = e.id;
        }

        foreach (AtlasLogCategory c in Enum.GetValues(typeof(AtlasLogCategory)))
        {
            int total;
            AtlasLog.DiscoveredIn(c, out total);
            Check(c + " category is populated (" + total + ")", total > 0);
        }
        Check("Pilot's Log entry exists", AtlasLog.Find("log_pilot") != null);
        Check("every shop ship has an entry", CountIn(AtlasLogCategory.Ships) == ShipId.Count);
        foreach (int ship in ShipId.All)
        {
            var e = AtlasLog.Find(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ship));
            Check("ship " + ShipId.KeyOf(ship) + " entry uses its roster name and id",
                  e != null && e.name == ShipId.NameOf(ship) && AtlasLogCatalogue.ShipIndex(e.id) == ship);
        }
        {
            // Every world is listed (plus the portal). A stale "highest world" pref changes nothing.
            DeveloperUnlocks.SetEnabled(false);
            int highestWas = PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld, 0);
            try
            {
                PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, highestWas);
                AtlasLog.Reload();
                Check("every world has an entry, plus the portal (" + CountIn(AtlasLogCategory.Worlds) + ")",
                      CountIn(AtlasLogCategory.Worlds) == WorldManager.LiveWorldCount + 1 && WorldManager.LiveWorldCount == 7);
                Check("every world entry is listed", AtlasLog.IsListed(AtlasLog.Find(AtlasLog.WorldId(4))) && CapacityWorlds() == CountIn(AtlasLogCategory.Worlds));
            }
            finally { PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, highestWas); AtlasLog.Reload(); }
        }
        {
            var space = AtlasLog.Find(AtlasLog.WorldId(0));
            var sky = AtlasLogCatalogue.SpaceSkyTexture();
            Check("the Space world entry shows the new Space sky tile (sky_01), not the old scene backdrop",
                  sky != null && sky.name == "sky_01" && space != null && space.Sprite != null && space.Sprite.texture == sky);
            var anim = AtlasLogAnimations.World(0);
            Check("the animated Space atlas log backdrop uses the same sky tile",
                  anim != null && anim.idle != null && anim.idle.Length > 0 && anim.idle[0].texture == sky);
        }
        Check("the portal is an entry", AtlasLog.Find(AtlasLogCatalogue.PortalId) != null);
        Check("Pilot's Log lore tells the premise",
              AtlasLog.Find("log_pilot").lore.Contains("black hole") && AtlasLog.Find("log_pilot").lore.Contains("wormhole") &&
              AtlasLog.Find("log_pilot").lore.Contains("Home"));
        Check("the green atom's lore says it repairs the hull", AtlasLog.Find("atom_green").lore.Contains("hull"));
    }

    // ---- Everything the spawners can produce has an entry ----

    static void CheckSpawnerCoverage()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);
        var spawner = UnityEngine.Object.FindFirstObjectByType<enmiesOnBoard>();
        Check("gameS1 has the enemy spawner", spawner != null);
        // Every alien is the world's roster alien, the Space one keeping the enemy_alien entry
        // (the retired alien1 fallback is held deleted by UnusedAssetGuardTest.OldInvaderAlienStaysDeleted).
        Check("the Space roster alien is the enemy_alien entry",
              EnemyRoster.One(0, EnemyRole.Alien) != null && EnemyRoster.One(0, EnemyRole.Alien).codexId == "enemy_alien");

        // Every world's roster (EnemyRoster) -- what enmiesOnBoard actually
        // spawns -- maps to its own entry, built exactly as the spawner builds
        // it, in all four worlds (aliens and mines share their legacy object
        // names, so the per-world entry comes from EnemyIdentity).
        var built = new List<GameObject>();
        for (int world = 0; world < WorldManager.LiveWorldCount; world++)
        {
            int roles = 0;
            foreach (EnemyRole role in Enum.GetValues(typeof(EnemyRole)))
                foreach (var def in EnemyRoster.For(world, role))
                {
                    roles++;
                    var go = EnemyFactory.Create(def, Vector3.zero, Quaternion.identity);
                    go.name += "(Clone)";
                    built.Add(go);
                    CheckMaps(WorldManager.Worlds[world].displayName + " " + role + " " + def.key, go, def.codexId);
                    var e = AtlasLog.Find(def.codexId);
                    Check(def.codexId + " is named and filed as its roster entry",
                          e != null && e.name == def.displayName &&
                          e.category == (def.IsHazard ? AtlasLogCategory.Hazards : AtlasLogCategory.Enemies));
                }
            Check(WorldManager.Worlds[world].displayName + " roster is covered (" + roles + " enemies)", roles >= 6);
        }
        foreach (var go in built) UnityEngine.Object.DestroyImmediate(go);
        Check("every atlas log enemy/hazard entry is a roster enemy, an elite or a boss",
              Array.TrueForAll(AtlasLog.Entries, e =>
                  (e.category != AtlasLogCategory.Enemies && e.category != AtlasLogCategory.Hazards) ||
                  EnemyRoster.FindByAtlasLogId(e.id) != null ||
                  SpaceHazardRockTypes.FindByAtlasLogId(e.id) != null ||   // Space's four falling hazard rocks
                  EliteCatalog.FindByAtlasLogId(e.id) != null ||   // the elite ships
                  BossCatalog.Find(e.id) != null));   // the secret end-of-level bosses
        foreach (string gone in new[] { "hazard_meteor_tiny", "hazard_meteor_small", "hazard_meteor_med",
                                        "enemy_black", "enemy_blue", "enemy_green", "enemy_red" })
            Check("retired entry " + gone + " is gone", AtlasLog.Find(gone) == null);
        Check("family key drops the variant number", AtlasLogCatalogue.FamilyOf("kn_enemyBlack3(Clone)") == "knenemyblack" &&
              AtlasLogCatalogue.FamilyOf("kn_meteorGrey_big2") == "knmeteorgreybig");
        Check("an unknown family still gets a readable name", AtlasLogCatalogue.FallbackName("kn_enemyPurple2") == "Enemy Purple");

        var goods = UnityEngine.Object.FindFirstObjectByType<spawnGoodStuff>();
        Check("gameS1 has the pickup spawner", goods != null);
        if (goods != null)
        {
            CheckMaps("small star dust", goods.smStar, "atom_stardust");
            CheckMaps("medium star dust", goods.medStar != null ? goods.medStar : Resources.Load<GameObject>(PickupArt.MediumStarPrefab), "atom_medstar");
            CheckMaps("large star", goods.midStar, "atom_bigstar");
            CheckMaps("blue atom", goods.Atom, "atom_blue");
            CheckMaps("red atom", goods.redAtom, "atom_red");
            CheckMaps("violet capacitor atom", goods.cooldownAtom != null ? goods.cooldownAtom : Resources.Load<GameObject>("prefabs/cooldownAtom"),
                      AtlasLogCatalogue.VioletAtomId);
            CheckMaps("magnetic atom", goods.magnetAtom != null ? goods.magnetAtom : Resources.Load<GameObject>("prefabs/magnetAtom"),
                      AtlasLogCatalogue.MagnetAtomId);
        }

        // Runtime-built objects, named exactly as their spawners name them.
        var temp = new List<GameObject>();
        temp.Add(new GameObject(HealAtom.ObjectName));
        CheckMaps("green heal atom", temp[temp.Count - 1], "atom_green");
        temp.Add(new GameObject("mine"));
        CheckMaps("rail mine (enmiesOnBoard.spawnMine)", temp[temp.Count - 1], "hazard_mine");
        temp.Add(new GameObject("~Portal"));
        CheckMaps("portal (Portal.Spawn)", temp[temp.Count - 1], AtlasLogCatalogue.PortalId);
        // A chaser built from any other hull (an inspector override) is still
        // the Space chaser entry.
        var chaser = new GameObject("someHull(Clone)");
        chaser.AddComponent<ChaserEnemy>();
        temp.Add(chaser);
        CheckMaps("chaser (override hull + ChaserEnemy)", chaser, "enemy_chaser");
        var clone = new GameObject("smStar_1(Clone)");
        temp.Add(clone);
        CheckMaps("a (Clone) suffix is ignored", clone, "atom_stardust");
        temp.Add(new GameObject("explosion_0(Clone)"));
        Check("unrelated objects map to nothing", AtlasLog.IdFor(temp[temp.Count - 1]) == null);
        foreach (var go in temp) UnityEngine.Object.DestroyImmediate(go);
    }

    static void CheckMaps(string what, GameObject go, string expected)
    {
        string id = go != null ? AtlasLog.IdFor(go) : null;
        bool ok = id != null && AtlasLog.Find(id) != null && (expected == null || id == expected);
        Check(what + " -> atlas log entry (" + (id ?? "none") + ")", ok);
    }

    // ---- Discovery: persistence, idempotence, derived unlocks, tutorial ----

    static void CheckDiscovery()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        for (int i = 0; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey("boughtship" + i);
        AtlasLog.Reload();

        int events = 0;
        string lastEvent = null;
        Action<AtlasLogEntry> handler = e => { events++; lastEvent = e.id; };
        AtlasLog.Discovered += handler;
        try
        {
            var black = new GameObject("space_fighter_1(Clone)");
            Check("fresh profile: enemy undiscovered", !AtlasLog.IsDiscovered("enemy_space_fighter_1"));
            Check("first contact discovers", AtlasLog.Discover(black));
            Check("discovery raised one event for the right entry", events == 1 && lastEvent == "enemy_space_fighter_1");
            Check("second contact is a no-op", !AtlasLog.Discover(black) && !AtlasLog.Discover("enemy_space_fighter_1"));
            Check("no duplicate event", events == 1);
            UnityEngine.Object.DestroyImmediate(black);

            Check("discovery is written to PlayerPrefs '" + AtlasLog.PrefsKey + "'",
                  PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1");
            Check("discovery marks the batched saver dirty", PrefsSaver.Dirty);
            AtlasLog.Discover("atom_red");
            Check("list is comma separated, in discovery order",
                  PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1,atom_red");

            AtlasLog.Reload();
            Check("discoveries survive a reload", AtlasLog.IsDiscovered("enemy_space_fighter_1") && AtlasLog.IsDiscovered("atom_red"));
            Check("a reload does not duplicate ids", PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1,atom_red");
            Check("still idempotent after a reload", !AtlasLog.Discover("atom_red"));

            PlayerPrefs.SetString(AtlasLog.PrefsKey, "hazard_mine, ,some_future_id,hazard_mine");
            AtlasLog.Reload();
            Check("blank and duplicate ids in the saved list are ignored", AtlasLog.IsDiscovered("hazard_mine"));
            AtlasLog.Discover("atom_blue");
            Check("unknown ids from a newer build are kept",
                  PlayerPrefs.GetString(AtlasLog.PrefsKey) == "hazard_mine,some_future_id,atom_blue");

            Check("unknown ids are ignored", !AtlasLog.Discover("not_a_thing") && !AtlasLog.Discover((string)null));
            Check("a null object is ignored", !AtlasLog.Discover((GameObject)null));

            Check("Pilot's Log is unlocked from the start", AtlasLog.IsDiscovered("log_pilot") && AtlasLog.IsDiscovered("log_wormhole"));
            Check("the starter ship is owned, so discovered", AtlasLog.IsDiscovered(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ShipId.Starter)));
            Check("an unbought ship is not", !AtlasLog.IsDiscovered(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(5)));
            PlayerPrefs.SetString("boughtship5", "True");
            Check("owning a ship discovers it", AtlasLog.IsDiscovered(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(5)));

            Check("Frost undiscovered before reaching it", !AtlasLog.IsDiscovered("world_frost") && !AtlasLog.IsDiscovered(AtlasLogCatalogue.PortalId));
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 2);
            Check("worlds already reached count (progress from before the atlas log)",
                  AtlasLog.IsDiscovered("world_frost") && AtlasLog.IsDiscovered("world_verdant") &&
                  !AtlasLog.IsDiscovered("world_ember") && AtlasLog.IsDiscovered(AtlasLogCatalogue.PortalId));
            Check("entering a world discovers it (WorldManager hook id)", AtlasLog.Discover(AtlasLog.WorldId(3)) && AtlasLog.IsDiscovered("world_ember"));

            int before = AtlasLog.DiscoveredCount;
            AtlasLog.Discover("hazard_rock_dark");
            Check("count goes up by one per discovery", AtlasLog.DiscoveredCount == before + 1);
            Check("count never exceeds the total", AtlasLog.DiscoveredCount <= AtlasLog.Total);

            Check("a contact in a run discovers its entry", AtlasLog.Discover("enemy_space_fighter_2"));

            // Locked entries keep their secrets.
            var locked = AtlasLog.Find("enemy_space_fighter_4");
            Check("undiscovered: name hidden", AtlasLog.DisplayName(locked) == AtlasLog.LockedName && AtlasLog.LockedName == "???");
            Check("undiscovered: lore hidden", AtlasLog.DisplayLore(locked) == string.Empty);
            var found = AtlasLog.Find("enemy_space_fighter_2");
            Check("discovered: real name and lore", AtlasLog.DisplayName(found) == found.name && AtlasLog.DisplayLore(found) == found.lore);
        }
        finally
        {
            AtlasLog.Discovered -= handler;
        }
    }

    // ---- Inventory: everything the game fields or unlocks has an entry ----

    // Walks every source of encounterable / unlockable things -- the enemy
    // roster (fighters, chasers, aliens, heavies, rocks, rail mines in all
    // four worlds), the elite defs, the bosses, every pickup kind, the
    // ships with their colours, the worlds -- and checks each has exactly
    // its entry with live art and up-to-date lore; then that no entry is
    // left over (stale) and nothing is listed twice.
    static void CheckInventory()
    {
        var accounted = new HashSet<string>();
        foreach (string log in new[] { "log_pilot", "log_wormhole", KillCamArchive.AtlasLogId }) accounted.Add(log);
        foreach (var rock in SpaceHazardRockTypes.All) accounted.Add(rock.AtlasLogId);   // Space's falling hazard rocks (SpaceHazardRocksTest covers them)

        // ---- roster enemies and hazards ----
        foreach (var d in EnemyRoster.All)
        {
            if (d.world > WorldManager.LastLiveWorld) continue;   // (Spire's cast is listed once its world is live)
            var e = AtlasLog.Find(d.codexId);
            Check("inventory: roster " + d.key + " -> " + d.codexId,
                  e != null && e.name == d.displayName && !e.secret &&
                  e.category == (d.IsHazard ? AtlasLogCategory.Hazards : AtlasLogCategory.Enemies));
            var frames = EnemyArt.Frames(d);
            Check("inventory: " + d.key + " art has every frame (idle + tell)",
                  frames != null && frames.Length >= EnemyRoster.TellFrame + 2 && Array.TrueForAll(frames, f => f != null));
            accounted.Add(d.codexId);
        }
        // ---- the drifting backdrop rocks are scenery: no atlas log entry ----
        Check("the drift asteroid has no atlas log entry", AtlasLog.Find("hazard_space_drift_asteroid") == null &&
              Array.TrueForAll(AtlasLog.Entries, e => !e.id.Contains("drift_asteroid") && !e.name.Contains("Drift Asteroid")));
        Check("a stale save that still lists the drift asteroid is ignored (not new, not discovered, no pay)",
              !AtlasLog.IsNew("hazard_space_drift_asteroid") && !AtlasLog.IsDiscovered("hazard_space_drift_asteroid") &&
              AtlasLogPayout.ForExtra("hazard_space_drift_asteroid") == 0);

        // ---- elites ----
        Check("elites pay 100 points and 15 star dust by default", ScoreRules.EliteDown == 100 && Mathf.Approximately(ScoreRules.EliteDownDust, 15f));
        foreach (var d in EliteCatalog.All)
        {
            if (d.WorldIndex > WorldManager.LastLiveWorld) continue;   // (a world the loop cannot reach is not listed)
            var e = AtlasLog.Find(d.codexId);
            Check("inventory: elite " + d.key + " -> " + d.codexId,
                  e != null && e.name == d.displayName && !e.secret && e.category == AtlasLogCategory.Enemies &&
                  Array.IndexOf(e.matches, AtlasLog.Normalise(d.key)) >= 0);
            if (e == null) continue;
            Check("elite " + d.key + " belongs to a real world (" + d.world + ")",
                  d.WorldIndex >= 0 && d.WorldIndex < EnemyRoster.WorldKeys.Length);
            var frames = EliteArt.Frames(d);
            Check("elite " + d.key + " strip has every mapped cell",
                  frames != null && frames.Length >= d.cells.Count && Array.TrueForAll(frames, f => f != null));
            Check("elite " + d.key + " lore gives its role, hearts and reward (+" + d.Score + " x chain / +" + d.Dust + ")",
                  e.lore.Contains(d.hearts + " HEARTS") && e.lore.Contains("+" + d.Score + " POINTS x CHAIN") &&
                  e.lore.Contains("+" + Mathf.RoundToInt(d.Dust) + " STAR DUST") &&
                  (string.IsNullOrEmpty(d.role) || e.lore.Contains(d.role.ToUpperInvariant())));
            Check("elite " + d.key + " detail subtitle names its world",
                  d.WorldIndex >= 0 && e.Subtitle == EnemyRoster.WorldKeys[d.WorldIndex].ToUpperInvariant() + " ELITE");
            accounted.Add(d.codexId);
        }

        // ---- bosses: secret until met, attacks by body part ----
        foreach (var b in BossCatalog.LiveBosses)
        {
            var e = AtlasLog.Find(b.id);
            Check("inventory: boss " + b.name + " -> " + b.id + " (listed from the start)",
                  e != null && !e.secret && e.category == AtlasLogCategory.Enemies && e.name == AtlasLogCatalogue.BossDisplayName(b.name));
            if (e == null) continue;
            Check("boss " + b.id + " subtitle is its title", e.Subtitle == b.title);
            bool attacks = true, parts = true;
            string missing = "";
            foreach (var a in b.attacks)
            {
                attacks &= e.lore.Contains(a.name.ToUpperInvariant() + "  ");
                foreach (string em in a.emitters)
                {
                    string word = AtlasLogCatalogue.PartWord(em);
                    if (word == null || !e.lore.Contains(word)) { parts = false; missing += " " + em + "=" + (word ?? "?"); }
                }
            }
            Check("boss " + b.id + " lore lists every attack", attacks);
            Check("boss " + b.id + " lore names the body part each attack fires from" + (parts ? "" : " (missing" + missing + " in: " + e.lore.Replace("\n", " | ") + ")"), parts);
            Check("boss " + b.id + " lore says how the fight ends",
                  (EnemyHp.Bars ? e.lore.Contains("a health bar worth " + BossConfig.HeartsForWorld(b.WorldIndex) + " hearts") : e.lore.Contains(BossConfig.HeartsForWorld(b.WorldIndex) + " weapon hits")) && e.lore.Contains(Mathf.RoundToInt(BossConfig.FightSeconds) + " s"));
            accounted.Add(b.id);
        }

        // ---- pickups: one entry per PickupKind ----
        foreach (PickupKind kind in Enum.GetValues(typeof(PickupKind)))
        {
            string id = null;
            foreach (var e in AtlasLog.Entries)
            {
                PickupKind k;
                if (e.category == AtlasLogCategory.Atoms && AtlasLogAnimations.TryPickupKind(e.id, out k) && k == kind) id = e.id;
            }
            Check("inventory: pickup " + kind + " -> " + (id ?? "none"), id != null);
            var frames = PickupArt.Frames(PickupArt.IdleName(kind), PickupArt.IdleTicks(kind).Length);
            Check("pickup " + kind + " idle art has every frame", Array.TrueForAll(frames, f => f != null));
            if (id != null) accounted.Add(id);
        }
        Check("every atoms entry is a pickup kind (or one of the three enemy heart layers)", Array.TrueForAll(AtlasLog.Entries, e =>
        {
            PickupKind k;
            return e.category != AtlasLogCategory.Atoms || AtlasLogAnimations.TryPickupKind(e.id, out k) || HeartAtlasLog.IsHeartId(e.id);
        }));
        foreach (string id in HeartAtlasLog.Ids) accounted.Add(id);
        // What each pickup does, as the game does it.
        string red = AtlasLog.Find("atom_red").lore, blue = AtlasLog.Find("atom_blue").lore, green = AtlasLog.Find("atom_green").lore;
        var violet = AtlasLog.Find(AtlasLogCatalogue.VioletAtomId);
        Check("red atom lore: two pauses, a free shot and a charge cut",
              red.Contains("two pauses") && red.Contains("free shot"));
        Check("blue atom lore: a shield", blue.Contains("shield"));
        Check("green atom lore: heals a heart", green.Contains("heart") && green.Contains("hull"));
        Check("violet atom entry exists, named and filed", violet != null && violet.name == "Violet Atom" && violet.category == AtlasLogCategory.Atoms);
        // Each atom's lore quotes its own gameplay cut, read off a live controller.
        var pgo = new GameObject("~AtlasLogPower");
        var pc = pgo.AddComponent<ShipPowerController>();
        float redCut = pc.secondsPerRedAtom, atomCut = pc.secondsPerAtom, capCut = pc.secondsPerCooldownAtom;
        UnityEngine.Object.DestroyImmediate(pgo);
        string Cut(float s) => "cuts " + AtlasLogCatalogue.Seconds(s) + " off";
        Check("red atom lore quotes the red atom's cut (" + redCut + " s)",
              red.Contains(Cut(redCut)) && AtlasLogCatalogue.RedAtomCut == AtlasLogCatalogue.Seconds(redCut) && Mathf.Approximately(redCut, 5f));
        Check("blue atom lore quotes the shared atom cut (" + atomCut + " s)",
              blue.Contains(Cut(atomCut)) && AtlasLogCatalogue.BlueAtomCut == AtlasLogCatalogue.Seconds(atomCut));
        Check("green atom lore quotes the shared atom cut (" + atomCut + " s)",
              green.Contains(Cut(atomCut)) && AtlasLogCatalogue.GreenAtomCut == AtlasLogCatalogue.Seconds(atomCut));
        Check("violet atom lore quotes the capacitor's cut (" + capCut + " s)",
              violet != null && violet.lore.Contains("up to " + AtlasLogCatalogue.Seconds(capCut)) &&
              AtlasLogCatalogue.CapacitorCut == AtlasLogCatalogue.Seconds(capCut));
        Check("violet atom lore quotes the per-world count",
              violet != null && violet.lore.Contains(PickupRules.CooldownAtomsPerWorld + " drift"));
        Check("score.incromentPause still adds two pauses (red atom lore)",
              Regex.IsMatch(File.ReadAllText("Assets/Scripts/Core/score.cs"), @"pauseCounter\s*\+=\s*2;"));

        // ---- ships: hearts, weapon + upgrades, colours, start speeds ----
        foreach (int ship in ShipId.All)
        {
            var e = AtlasLog.Find(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ship));
            Check("inventory: ship " + ShipId.KeyOf(ship), e != null);
            if (e == null) continue;
            var l = ShipLoadoutTable.For(ship);
            bool colours = ShipSkins.CountFor(ship) == ShipSkins.PerShip;
            var speeds = new List<string>();
            for (int skin = 0; skin < ShipSkins.CountFor(ship); skin++)
            {
                colours &= e.lore.Contains(ShipSkins.Get(ship, skin).DisplayName);
                speeds.Add(ShipStartSpeed.HudFor(ship, skin).ToString());
            }
            bool upgrades = true;
            for (int level = 1; level <= ShipWeaponUpgrades.MaxLevel; level++)
                upgrades &= e.lore.Contains(ShipWeaponUpgrades.Step(ship, level).label);
            Check("ship " + ShipId.KeyOf(ship) + " lore: attack + secret power", e.lore.Contains(l.attackName) && e.lore.Contains(l.powerName));
            Check("ship " + ShipId.KeyOf(ship) + " lore: " + ShipLives.Base(ship) + " hearts",
                  e.lore.Contains("HULL  " + ShipLives.Base(ship) + " " + SkinHearts.HeartsWord(ShipLives.Base(ship))) &&
                  ShipLives.Base(ship) >= ShipLives.Fewest && ShipLives.Base(ship) <= ShipLives.MostHearts);
            Check("ship " + ShipId.KeyOf(ship) + " lore: all " + ShipSkins.PerShip + " colours", colours);
            Check("ship " + ShipId.KeyOf(ship) + " lore: the weapon upgrade each colour buys", upgrades);
            Check("ship " + ShipId.KeyOf(ship) + " lore: start speed by colour (" + string.Join("/", speeds) + ")",
                  e.lore.Contains("START SPEED  " + string.Join(" / ", speeds)));
            Check("ship " + ShipId.KeyOf(ship) + " subtitle is its loadout", e.Subtitle == ShipLoadoutTable.Summary(ship));
            accounted.Add(e.id);
        }

        // ---- worlds and the portal ----
        for (int w = 0; w < WorldManager.LiveWorldCount; w++)   // Tide's entry exists too; it only stays unlisted until the world is live
        {
            Check("inventory: world " + WorldManager.Worlds[w].displayName, AtlasLog.Find(AtlasLog.WorldId(w)) != null);
            accounted.Add(AtlasLog.WorldId(w));
        }
        accounted.Add(AtlasLogCatalogue.PortalId);

        // ---- nothing stale, nothing twice ----
        var names = new HashSet<string>();
        foreach (var e in AtlasLog.Entries)
        {
            Check(e.id + " is backed by live game data (not a stale entry)", accounted.Contains(e.id));
            Check(e.id + " name '" + e.name + "' is unique", names.Add(e.name));
            Check(e.id + " lore is filled in", !string.IsNullOrEmpty(e.lore) && e.lore.Trim().Length > 40);
            var a = AtlasLogAnimations.For(e);
            bool art = a != null && a.HasArt && Array.TrueForAll(a.idle, s => s != null);
            // (a ship's colour tell is pending until the detail view warms it: checked below)
            if (a != null && a.tells != null && a.warm == null) foreach (var t in a.tells) art &= Array.TrueForAll(t, s => s != null);
            Check(e.id + " art: sprite and every animation frame present", e.Sprite != null && art);
            var kind = AtlasLogAnimations.KindOf(e);
            if (kind == AtlasLogAnimKind.Enemy || kind == AtlasLogAnimKind.Mine || kind == AtlasLogAnimKind.Boss)
                Check(e.id + " detail plays an attack tell (the Steel Hound has none in game)",
                      a != null && (a.HasTell || EnemyRoster.FindByAtlasLogId(e.id)?.key == "space_chaser"));
        }

        // ---- ships show off every colour in the detail view ----
        foreach (int ship in ShipId.All)
        {
            var a = AtlasLogAnimations.For(AtlasLog.Find(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ship)));
            bool ok = a != null && a.HasTell && a.tells.Length == 1 && a.warm != null;
            if (ok)
            {
                // the colours come in a skin a step (AtlasLogShipColours), then the tell is whole
                for (int k = 0; k < ShipSkins.PerShip + 2 && !a.warm(); k++) { }
                ok &= a.EnsureTell(0);
            }
            if (ok)
            {
                var skins = new HashSet<Sprite>(a.tells[0]);
                int d = ShipHullArt.IdleDrawingAt(.5f);
                for (int skin = 1; skin < ShipSkins.CountFor(ship); skin++)
                {
                    var mine = AtlasLogShipColours.Drawing(ship, skin, d);
                    var game = ShipHullArt.Get(ship, skin, 0, d);
                    // the atlas log's own cut of the skin: the game's frame, same size, pivot and scale
                    ok &= mine != null && skins.Contains(mine) && game != null &&
                          mine.texture.name.StartsWith(game.texture.name) &&
                          mine.rect.size == game.rect.size && mine.pixelsPerUnit == game.pixelsPerUnit &&
                          mine.bounds == game.bounds;
                }
            }
            Check("ship " + ShipId.KeyOf(ship) + " detail cycles through its other colours", ok);
        }
        AtlasLogShipColours.ReleaseAll();
        ShipHullArt.ReleaseUnusedSkins();

        // Counts, for the record.
        foreach (AtlasLogCategory c in Enum.GetValues(typeof(AtlasLogCategory)))
        {
            int all = 0, secret = 0;
            foreach (var e in AtlasLog.Entries) if (e.category == c) { all++; if (e.secret) secret++; }
            Debug.Log("[CDX] count " + c + ": " + all + (secret > 0 ? " (" + secret + " secret)" : ""));
        }
        Debug.Log("[CDX] count total: " + AtlasLog.Entries.Length);
    }

    // ---- Discovery hooks: meeting each thing once discovers its entry ----

    // Every entry, through the hook the game fires for it: roster enemies,
    // rocks and mines as the spawner builds them (collisionDetection's
    // first-contact hook and AwardDestroyedTarget's kill hook both call
    // AtlasLog.Discover(the object)), elites as EliteShip names them (joining /
    // being downed), pickups as their prefabs spawn (contact), the portal,
    // bosses (BossEncounter, by id), worlds (WorldManager) and ships (owning).
    static void CheckDiscoveryHooks()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        for (int i = 0; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey(ShipId.OwnedKey(i));
        AtlasLog.Reload();

        var toasts = new List<string>();
        Action<AtlasLogEntry> handler = e => toasts.Add(e.id);
        AtlasLog.Discovered += handler;
        var temp = new List<GameObject>();
        try
        {
            foreach (var d in EnemyRoster.All)
            {
                if (d.world > WorldManager.LastLiveWorld) continue;   // a world whose switch is off has no atlas log entries yet
                var go = EnemyFactory.Create(d, Vector3.zero, Quaternion.identity);
                go.name += "(Clone)";
                temp.Add(go);
                Hook(d.codexId, "first contact with a spawned " + d.key, () => AtlasLog.Discover(go), toasts);
            }
            foreach (var rock in SpaceHazardRockTypes.All)
            {
                var go = new GameObject(rock.ObjectName + "(Clone)");
                temp.Add(go);
                Hook(rock.AtlasLogId, "breaking a " + rock.key + " hazard rock", () => AtlasLog.Discover(go), toasts);
            }
            foreach (var d in EliteCatalog.All)
            {
                if (d.WorldIndex > WorldManager.LastLiveWorld) continue;
                var go = new GameObject(d.key);
                temp.Add(go);
                Hook(d.codexId, "elite " + d.key + " joining", () => AtlasLog.Discover(go), toasts);
            }
            var pickups = new[]
            {
                ("atom_stardust", "prefabs/smStar_1"), ("atom_medstar", PickupArt.MediumStarPrefab), ("atom_bigstar", "prefabs/LargeStar_1"), ("atom_blue", "prefabs/atom3a"),
                ("atom_red", "prefabs/pauseAtom"), (AtlasLogCatalogue.VioletAtomId, "prefabs/cooldownAtom"), (AtlasLogCatalogue.MagnetAtomId, "prefabs/magnetAtom"),
            };
            foreach (var (id, path) in pickups)
            {
                var prefab = Resources.Load<GameObject>(path);
                Check(path + " prefab loads", prefab != null);
                if (prefab == null) continue;
                var go = (GameObject)UnityEngine.Object.Instantiate(prefab);
                temp.Add(go);
                Hook(id, "picking up " + go.name, () => AtlasLog.Discover(go), toasts);
            }
            var heal = new GameObject(HealAtom.ObjectName);
            temp.Add(heal);
            Hook("atom_green", "picking up the heal atom", () => AtlasLog.Discover(heal), toasts);
            for (int sa = 0; sa < ShotAtomTuning.Count; sa++)
            {
                var coin = ShotAtomPickup.Build((ShotAtom)sa, Vector3.zero);
                temp.Add(coin);
                Hook(AtlasLogCatalogue.ShotAtomId((ShotAtom)sa), "catching a shot atom coin", () => AtlasLog.Discover(coin), toasts);
            }
            foreach (var mode in new[] { DroneMode.Straight, DroneMode.Alternating, DroneMode.Aimed })
            {
                var core = DroneCorePickup.Build(mode, Vector3.zero); temp.Add(core);
                Hook(AtlasLogCatalogue.DroneCoreId(mode), "catching a mode core", () => AtlasLog.Discover(core), toasts);
            }
            var recruit = DroneRewardPickup.Spawn(Vector3.zero); temp.Add(recruit);
            Hook("boss_drone", "collecting a boss recruit", () => AtlasLog.Discover(recruit), toasts);
            // the heart layers: red from a plain enemy, then blue, then crystal (each meeting adds one new layer, one toast)
            int[] heartTotals = { 3, 6, 12 };
            bool wasLive = HeartTierRun.Live;
            HeartTierRun.Live = true;
            for (int hl = 0; hl < 3; hl++)
            {
                int heartTotal = heartTotals[hl];
                Hook(HeartAtlasLog.Ids[hl], "meeting an enemy carrying that heart layer", () => HeartAtlasLog.Meet(HeartShell.FromTotal(3, heartTotal)), toasts);
            }
            HeartTierRun.Live = wasLive;
            var portal = new GameObject("~Portal");
            temp.Add(portal);
            Hook(AtlasLogCatalogue.PortalId, "flying through the portal", () => AtlasLog.Discover(portal), toasts);
            foreach (var b in BossCatalog.LiveBosses)
            {
                var e = AtlasLog.Find(b.id);
                Check(b.id + " is listed before it is met (locked silhouette)", AtlasLog.IsListed(e) && !AtlasLog.IsDiscovered(e));
                Hook(b.id, "meeting the boss (BossEncounter)", () => AtlasLog.Discover(b.id), toasts);
                Check(b.id + " is listed once met", AtlasLog.IsListed(e));
            }
            for (int w = 0; w < WorldManager.LiveWorldCount; w++)
            {
                int world = w;
                Hook(AtlasLog.WorldId(w), "entering the world (WorldManager)", () => AtlasLog.Discover(AtlasLog.WorldId(world)), toasts);
            }
            foreach (int ship in ShipId.All)
            {
                string id = AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ship);
                if (ship == ShipId.Starter) { Check(id + " (the starter) is discovered from the start", AtlasLog.IsDiscovered(id)); continue; }
                bool before = AtlasLog.IsDiscovered(id);
                PlayerPrefs.SetString(ShipId.OwnedKey(ship), "True");
                Check(id + ": buying it discovers it", !before && AtlasLog.IsDiscovered(id));
            }
            int liveEntries = AtlasLog.Entries.Length;
            Check("meeting everything once discovers the whole live atlas log (" + AtlasLog.DiscoveredCount + "/" + AtlasLog.Total + ")",
                  AtlasLog.DiscoveredCount == liveEntries && AtlasLog.Total == liveEntries);
        }
        finally
        {
            AtlasLog.Discovered -= handler;
            foreach (var go in temp) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
            for (int i = 0; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey(ShipId.OwnedKey(i));
            AtlasLog.Reload();
        }

        // The hooks themselves are still wired where the game meets things.
        Check("EliteShip discovers an elite as it joins", File.ReadAllText("Assets/Scripts/Gameplay/Elites/EliteShip.Reach.cs").Contains("AtlasLog.Discover(gameObject);"));
        Check("EliteFx discovers an elite as it is downed", File.ReadAllText("Assets/Scripts/Gameplay/Elites/EliteFx.cs").Contains("AtlasLog.Discover(ship.gameObject);"));
        Check("BossEncounter discovers its boss", File.ReadAllText("Assets/Scripts/Bosses/BossEncounter.cs").Contains("AtlasLog.Discover(boss.id);"));
        string collision = File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs");
        Check("collisionDetection collects the violet atom after the contact hook",
              collision.Contains("PrefabName.Is(hit.gameObject, \"cooldownAtom\")") &&
              collision.IndexOf("AtlasLog.Discover(hit.gameObject);", StringComparison.Ordinal) <
              collision.IndexOf("\"cooldownAtom\"", StringComparison.Ordinal));
    }

    static void Hook(string id, string how, Func<bool> hook, List<string> toasts)
    {
        bool before = AtlasLog.IsDiscovered(id);
        int n = toasts.Count;
        bool first = hook();
        Check(id + ": " + how + " discovers it, with one toast",
              !before && first && AtlasLog.IsDiscovered(id) && toasts.Count == n + 1 && toasts[n] == id);
    }

    // ---- Developer mode: everything visible, nothing written ----

    static void CheckDeveloperMode()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "enemy_space_fighter_1,atom_red");
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        for (int i = 0; i <= shopingShips.RosterTotal; i++) PlayerPrefs.DeleteKey("boughtship" + i);
        AtlasLog.Reload();
        int realCount = AtlasLog.DiscoveredCount;
        Check("dev mode off: only the real set is discovered", realCount < AtlasLog.Total && !AtlasLog.IsDiscovered("enemy_space_fighter_4"));

        int events = 0;
        Action<AtlasLogEntry> handler = e => events++;
        AtlasLog.Discovered += handler;
        try
        {
            DeveloperUnlocks.SetEnabled(true);
            bool all = true;
            foreach (var e in AtlasLog.Entries) all &= AtlasLog.IsDiscovered(e) && AtlasLog.DisplayName(e) == e.name && AtlasLog.DisplayLore(e) == e.lore;
            Check("dev mode on: every entry is visible", all);
            Check("dev mode on: counter is N/N", AtlasLog.DiscoveredCount == AtlasLog.Total);
            Check("dev mode on: codexSeen is not rewritten", PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1,atom_red");
            Check("dev mode on: contacts record nothing and toast nothing",
                  !AtlasLog.Discover("enemy_space_fighter_3") && events == 0 && PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1,atom_red");

            DeveloperUnlocks.SetEnabled(false);
            AtlasLog.Reload();
            Check("dev mode off: back to the real discoveries", AtlasLog.DiscoveredCount == realCount &&
                  AtlasLog.IsDiscovered("enemy_space_fighter_1") && !AtlasLog.IsDiscovered("enemy_space_fighter_4") && !AtlasLog.IsDiscovered("enemy_space_fighter_3"));
            Check("dev mode off: codexSeen unchanged by the round trip", PlayerPrefs.GetString(AtlasLog.PrefsKey) == "enemy_space_fighter_1,atom_red");
            Check("dev mode off: discovery works again", AtlasLog.Discover("enemy_space_fighter_3") && events == 1);
        }
        finally
        {
            AtlasLog.Discovered -= handler;
            PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        }
    }

    // ---- The one-line hooks and the animation sources ----

    static void CheckHooksAndSources()
    {
        string collision = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs"));
        Check("collision hook: one line on every trigger", Regex.Matches(collision, @"AtlasLog\.Discover\(hit\.gameObject\);").Count >= 1);
        Check("ultimate-kill hook: one line in AwardDestroyedTarget", Regex.Matches(collision, @"AtlasLog\.Discover\(target\);").Count >= 1);
        string worlds = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs"));
        Check("world hooks on start and on advance",
              Regex.Matches(worlds, @"AtlasLog\.Discover\(AtlasLog\.WorldId\(CurrentIndex\)\);").Count >= 2);

        var scaled = new Regex(@"Time\.(time|deltaTime|fixedDeltaTime|smoothDeltaTime)\b|WaitForSeconds\(");
        foreach (var file in new[] { "AtlasLogPanel.cs", "AtlasLogToast.cs", "AtlasLogHomeButton.cs", "AtlasLogUi.cs",
                                     "AtlasLogAnimator.cs", "AtlasLogAnimations.cs" })
        {
            string src = File.ReadAllText("Assets/Scripts/AtlasLog/" + file);
            Check(file + " never reads scaled time", !scaled.IsMatch(src));
        }
        Check("AtlasLogPanel animates on unscaled time", File.ReadAllText("Assets/Scripts/AtlasLog/AtlasLogPanel.cs").Contains("Time.unscaledTime"));
        Check("AtlasLogToast animates on unscaled time", File.ReadAllText("Assets/Scripts/AtlasLog/AtlasLogToast.cs").Contains("Time.unscaledTime"));
    }
}
