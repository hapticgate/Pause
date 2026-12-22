using System.IO;
using UnityEditor;
using UnityEngine;

// The Tide / Storm / Desert release flags are gone (all three worlds are live): the loop is
// Space -> Frost -> Verdant -> Ember -> Tide -> Storm -> Desert -> Space, and everything those worlds need at run time
// ships IN the build (runtime art under Resources, never in a ~ staging folder).
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites WorldFlagsTest
public static class WorldFlagsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FLAGS] PASS  " : "[FLAGS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Ember = 3, Tide = 4, Storm = 5, Desert = 6;
    static readonly string[] StormRoster =
    {
        "storm_rock_hail", "storm_rock_ore", "storm_rock_slag", "storm_rock_islet", "storm_big", "storm_fighter_1", "storm_fighter_2",
        "storm_fighter_3", "storm_fighter_4", "storm_chaser", "storm_alien",
    };
    static readonly string[] StormElites =
    {
        "storm_elite_skyhook_harrier", "storm_elite_refinery_tender", "storm_elite_rod_dancer", "storm_elite_anvil_cloud", "storm_elite_static_bastion",
    };

    static readonly string[] DesertRoster =
    {
        "desert_rock_dune", "desert_rock_spire", "desert_rock_husk", "desert_rock_slab", "desert_big", "desert_fighter_1", "desert_fighter_2",
        "desert_fighter_3", "desert_fighter_4", "desert_chaser", "desert_alien",
    };
    static readonly string[] DesertElites =
    {
        "desert_elite_dune_stalker", "desert_elite_caravan_hauler", "desert_elite_lens_matriarch", "desert_elite_glass_cannon",
        "desert_elite_scorpion_walker", "desert_elite_mirror_bastion",
    };

    public static int Execute()
    {
        fails = 0;
        int current = WorldManager.CurrentIndex, highest = PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld, 0);
        bool dev = DeveloperUnlocks.Enabled;
        try
        {
            DeveloperUnlocks.SetEnabled(false);
            Chain(); SpireOff(); SpireDevDefault(); ArtShips();
        }
        finally
        {
            WorldManager.CurrentIndex = current; PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, highest);
            DeveloperUnlocks.SetEnabled(dev);
            AtlasLog.Reload();
        }
        Debug.Log("[FLAGS] failures: " + fails);
        return fails;
    }

    // Spire (World 8) is behind WorldManager.SpireEnabled: with it off nothing of it is reachable or listed.
    static void SpireOff()
    {
        bool was = WorldManager.SpireEnabled;
        try
        {
            WorldManager.SpireEnabled = false;
            AtlasLogCatalogue.ResetForTests(); AtlasLogMusic.ResetForTests();
            bool turns = true;
            for (int w = 1; w < WorldManager.Worlds.Length; w++)
                turns &= PlanetFlipbooks.PathOf(w) != null && Exists("Assets/Art/Backgrounds/Resources/" + PlanetFlipbooks.PathOf(w) + ".png");
            Check("every world's planet has a rotation flipbook (Spire turns Desert's until its own sheet: PlanetFlipbooks.Names)", turns);
            Check("Spire is the eighth world, off by default and not live", WorldManager.Worlds.Length == 8 && WorldManager.Worlds[7].displayName == "Spire" && !WorldManager.SpireLive && !was);
            Check("Desert stays the last live world: 7 live, no next world after it, the portal / loop destination is Space",
                  WorldManager.LastLiveWorld == Desert && WorldManager.LiveWorldCount == 7 && PortalToSpace());
            Check("Desert's lift-off and planetfall are unchanged (no Spire planetfall asked for, Desert's lift-off still loops)",
                  PlanetfallCatalog.For(Desert, 7, false) != null && !HasNextFrom(Desert));
            AtlasLog.Reload();
            bool listed = AtlasLog.Find(AtlasLog.WorldId(7)) == null && AtlasLog.Find(BossCatalog.AtlasLogPrefix + "spire") == null;
            Check("the atlas log lists no Spire world, boss or backdrop", listed && AtlasLogBackdrops.Find("Spire", 1) == null);
            Check("no Spire music is listed", !HasTrack(AtlasLogMusic.BossId("Spire")));
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 7);
            Check("a saved furthest world past Desert is clamped to it while Spire is off (no start choice, no sling target)", PlayerStartWorld.Highest == Desert);
            bool devWas = DeveloperUnlocks.Enabled;
            if (devWas) DeveloperUnlocks.SetEnabled(false);
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 7);
            Check("... and a run that starts at the furthest world starts on Desert, never on Spire (a development build's save in a release build)",
                  DeveloperUnlocks.StartWorld(true) == Desert && DeveloperUnlocks.StartWorld(false) == 0);
            if (devWas) DeveloperUnlocks.SetEnabled(true);
            WorldManager.SpireEnabled = true;
            AtlasLogCatalogue.ResetForTests(); AtlasLogMusic.ResetForTests();
            AtlasLog.Reload();
            Check("the switch on: Spire is live, the eighth, the last; Desert has a next world", WorldManager.SpireLive && WorldManager.LastLiveWorld == 7 && WorldManager.LiveWorldCount == 8 && HasNextFrom(Desert) && !HasNextFrom(7));
            Check("... and the atlas log lists its world and boss", AtlasLog.Find(AtlasLog.WorldId(7)) != null && AtlasLog.Find(BossCatalog.AtlasLogPrefix + "spire") != null);
        }
        finally
        {
            WorldManager.SpireEnabled = was;
            AtlasLogCatalogue.ResetForTests(); AtlasLogMusic.ResetForTests();
        }
    }

    // The default of the Spire switch (no explicit setting): 2.0.0 launches with Spire, so it is ON in a release player (SpireInRelease),
    // a PAUSE_DEV player and a Unity development player, and OFF only in the editor / test runs. With SpireInRelease false a release
    // player drops it again while the development players keep it. SpireFlipped (the boards' world count) follows SpireLive. And the atlas
    // log lists the world and the boss whenever SpireLive.
    static void SpireDevDefault()
    {
        Check("Spire default: ON in a PAUSE_DEV player (isDebugBuild false, as on the dev APK)", WorldManager.SpireDefault(false, false, true));
        Check("Spire default: ON in a Unity development player", WorldManager.SpireDefault(false, true, false));
        Check("Spire default: a release player follows SpireInRelease, which is ON for 2.0.0 (launches with Spire)", WorldManager.SpireInRelease && WorldManager.SpireDefault(false, false, false));
        Check("SpireInRelease is the single switch: the dev players keep Spire on whatever it says", WorldManager.SpireDefault(false, true, false) && WorldManager.SpireDefault(false, false, true));
        Check("Spire default: OFF in the editor and test runs, whatever the build flags", !WorldManager.SpireDefault(true, false, true) && !WorldManager.SpireDefault(true, true, true) && !WorldManager.SpireDefault(true, false, false));
        // The getter and the define cannot be exercised in the editor (no PAUSE_DEV), so pin them at source level (as SharedLeaderboardTest does).
        string src = File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs");
        int dev = src.IndexOf("#if PAUSE_DEV");
        Check("SpireEnabled's default passes PauseDevPlayer, and the const is true only under #if PAUSE_DEV",
              src.Contains("SpireDefault(Application.isEditor, Debug.isDebugBuild, PauseDevPlayer)") && dev >= 0 &&
              src.IndexOf("PauseDevPlayer = true;", dev) > dev && src.IndexOf("PauseDevPlayer = true;", dev) < src.IndexOf("#else", dev) &&
              src.IndexOf("PauseDevPlayer = false;", dev) > src.IndexOf("#else", dev));
        bool was = WorldManager.SpireEnabled;
        try
        {
            WorldManager.SpireEnabled = true;
            AtlasLogCatalogue.ResetForTests(); AtlasLogMusic.ResetForTests(); AtlasLog.Reload();
            Check("the boards' world count follows SpireLive (a release build with Spire live counts eight worlds a pass)", WorldManager.SpireFlipped == WorldManager.SpireLive && LeaderboardBoards.WorldsPerLoop == WorldManager.LiveWorldCount);
            Check("SpireLive: the atlas log lists world_spire and the Spire boss", WorldManager.SpireLive && AtlasLog.Find("world_spire") != null && AtlasLog.Find(BossCatalog.AtlasLogPrefix + "spire") != null);
            // The catalogue follows the switch with no reset: flipping it after first use (a capture rig, a dev toggle) still lists / drops Spire.
            WorldManager.SpireEnabled = false;
            bool offListed = AtlasLog.Find("world_spire") != null;
            bool offWorlds = System.Array.Exists(AtlasLog.Entries, e => e.id == "world_spire");
            WorldManager.SpireEnabled = true;
            bool onWorlds = System.Array.Exists(AtlasLog.Entries, e => e.id == "world_spire" && e.category == AtlasLogCategory.Worlds && !string.IsNullOrEmpty(e.lore));
            Check("the Worlds list follows SpireLive without a reset (off: no Spire card; flipped on later: the Spire card, with its lore)", !offListed && !offWorlds && onWorlds && AtlasLog.Find("world_spire") != null);
        }
        finally
        {
            WorldManager.SpireEnabled = was;
            AtlasLogCatalogue.ResetForTests(); AtlasLogMusic.ResetForTests();
        }
    }

    static bool HasNextFrom(int world) { WorldManager.CurrentIndex = world; return WorldManager.HasNext; }

    static bool HasTrack(string id)
    {
        foreach (var t in AtlasLogMusic.All) if (t.id == id) return true;
        return false;
    }

    static bool PortalToSpace()
    {
        WorldManager.CurrentIndex = Desert;
        return !WorldManager.HasNext && WorldManager.PortalDestination == WorldManager.LoopWorld;
    }

    static void Chain()
    {
        Check("seven live worlds (Spire, the eighth, is behind its switch), Desert is the last", WorldManager.Worlds.Length == 8 && WorldManager.LastLiveWorld == Desert && WorldManager.LiveWorldCount == 7 &&
              WorldManager.Worlds[Tide].displayName == "Tide" && WorldManager.Worlds[Storm].displayName == "Storm" && WorldManager.Worlds[Desert].displayName == "Desert");
        bool loop = true;
        for (int w = 0; w < Desert; w++) { WorldManager.CurrentIndex = w; loop &= WorldManager.HasNext && WorldManager.PortalDestination == w + 1; }
        WorldManager.CurrentIndex = Desert;
        loop &= !WorldManager.HasNext;
        Check("the loop is Space -> Frost -> Verdant -> Ember -> Tide -> Storm -> Desert -> (loop) Space", loop);
        AtlasLog.Reload();
        bool listed = AtlasLog.IsListed(AtlasLog.Find(AtlasLog.WorldId(Tide))) && AtlasLog.IsListed(AtlasLog.Find(AtlasLog.WorldId(Storm))) && AtlasLog.IsListed(AtlasLog.Find(AtlasLog.WorldId(Desert)));
        Check("the Tide, Storm and Desert world entries are listed in the atlas log", listed);
    }

    // Everything the later worlds need at run time sits under a Resources folder (not in a ~ staging folder).
    static void ArtShips()
    {
        foreach (string k in StormRoster)
        {
            Check("Storm art in the build: " + k + " strip + death flipbook",
                  Exists("Assets/Art/Resources/Enemies/" + k + ".png") && Exists("Assets/Art/Resources/Enemies/Death/" + k + ".png"));
        }
        Check("Storm art in the build: rod mine atlas + death strip",
              Exists("Assets/Art/Resources/Enemies/Mines/rail_mines_neon_storm.png") && Exists("Assets/Art/Resources/Enemies/Death/storm_mine.png"));
        Check("Storm art in the build: rail", Exists("Assets/Art/Resources/Worlds/Storm/rail_storm_wide_v1.png"));
        bool boss = true;
        foreach (string f in new[] { "Storm", "Storm_shots", "Storm_card", "Storm_damage", "Storm_damage_fx", "Storm_death" })
            boss &= Exists("Assets/Art/Resources/Bosses/" + f + ".png");
        Check("Storm art in the build: boss atlas, shots, card, damage, damage fx, death", boss);
        foreach (string k in StormElites)
            Check("Storm art in the build: " + k + " flight + death strips",
                  Exists("Assets/Art/Resources/Elites/Storm/" + k + ".png") && Exists("Assets/Art/Resources/Elites/Storm/" + k + "_death.png") &&
                  Exists("Assets/Art/Resources/Elites/Defs/" + k + ".json"));
        Check("Storm art in the build: planetfall + lift-off set", Exists("Assets/Art/Backgrounds/Resources/Worlds/Storm/Planetfall/storm_planet_limb.png") &&
              Exists("Assets/Art/Backgrounds/Resources/Worlds/Dock/storm_rot_bare.png"));
        foreach (string k in DesertRoster)
            Check("Desert art in the build: " + k + " strip + death flipbook",
                  Exists("Assets/Art/Resources/Enemies/" + k + ".png") && Exists("Assets/Art/Resources/Enemies/Death/" + k + ".png"));
        Check("Desert art in the build: Mirage Mine atlas + death strip",
              Exists("Assets/Art/Resources/Enemies/Mines/rail_mines_neon_desert.png") && Exists("Assets/Art/Resources/Enemies/Death/desert_mine.png"));
        bool dboss = true;
        foreach (string f in new[] { "Desert", "Desert_shots", "Desert_card", "Desert_damage", "Desert_damage_fx", "Desert_death" }) dboss &= Exists("Assets/Art/Resources/Bosses/" + f + ".png");
        Check("Desert art in the build: Dune-Eater atlas, shots, card, damage, damage fx, death", dboss);
        Check("Desert art in the build: attack fx row (boss_attack_fx.png has 7 rows)", Exists("Assets/Art/Resources/BossAttackFx/boss_attack_fx.png") && BossAttackFx.Rows == 7);
        foreach (string k in DesertElites)
            Check("Desert elite in the build: " + k + " flight + death strips and def (stand-in art, see Art/Enemies/Elite/Desert/STAND_IN.md)",
                  Exists("Assets/Art/Resources/Elites/Desert/" + k + ".png") && Exists("Assets/Art/Resources/Elites/Desert/" + k + "_death.png") &&
                  Exists("Assets/Art/Resources/Elites/Defs/" + k + ".json"));
        foreach (string f in new[] { "desert_planet_limb", "desert_cloud_deck", "desert_cloud_deck_dark", "desert_entry_fx", "desert_entry_streaks", "desert_breakthrough" })
            Check("Desert art in the build: planetfall " + f, Exists("Assets/Art/Backgrounds/Resources/Worlds/Desert/Planetfall/" + f + ".png"));
        Check("Tide art in the build: roster, rail, boss",
              Exists("Assets/Art/Resources/Enemies/tide_big.png") && Exists("Assets/Art/Resources/Worlds/Tide/rail_tide_wide_v1.png") && Exists("Assets/Art/Resources/Bosses/Tide.png"));
    }

    static bool Exists(string p) { return AssetDatabase.LoadAssetAtPath<Object>(p) != null || File.Exists(p); }
}
