using UnityEngine;

// WHERE A WORLD'S ATTACK ART IS LOOKED UP, AND THAT THE LOOK-UPS DON'T ANSWER FOR EACH OTHER (attack-art audit, 2026-11-28):
//
//   B1  AttackArt.PathOf gave Storm (5) and Desert (6) Tide's folder for every file but the laser kit and the mine beam (its world
//       keys clamped to ShotSkins' five): a Tide strike sheet would have drawn Storm's lightning. Every world reads its own folder.
//   B2  AttackHazardArt's "does the world ship this atlas" flags collided (jet / lash at -100 - w, wave / log at -200 - w): whichever
//       was asked first answered for both. Asked in either order, each family answers for itself.
//   B3  The Desert Scorpion Skiff's boulder roll (EliteShots.Kind.Slab) drew Frost's ice block: the Desert's slab is its own
//       sandstone boulder; Frost's floe slabs are unchanged.
public static class AttackArtFolderTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[AAF] PASS  " : "[AAF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using (new TestHarness.Sandbox())
        {
            try { Folders(); Flags(); Slabs(); }
            finally { AttackArt.Clear(); AttackHazardArt.Forget(); }
        }
        Debug.Log("[AAF] failures: " + fails);
        return fails;
    }

    // B1
    static void Folders()
    {
        bool own = true;
        string bad = "";
        for (int w = 0; w < EnemyRoster.WorldKeys.Length; w++)
        {
            string k = EnemyRoster.WorldKeys[w], W = char.ToUpperInvariant(k[0]) + k.Substring(1);
            foreach (var file in new[] { "strike", "ring", "jet", "wave", "shots", "fx", "lash", "beam", "laser", AttackArt.MineBeamFile })
            {
                if (file == AttackArt.MineBeamFile && !AttackArt.HasMineBeam(w)) continue;
                string want = "Attacks/" + W + "/" + k + "_attack_" + file, got = AttackArt.PathOf(w, file);
                if (got != want) { own = false; bad += " " + got; }
            }
        }
        Check("every world's attack files are looked up in its own Attacks/<World> folder (Storm and Desert no longer read Tide's)" + bad, own);
        Check("... Storm's strike is Attacks/Storm/storm_attack_strike, Desert's ring Attacks/Desert/desert_attack_ring",
              AttackArt.PathOf(5, "strike") == "Attacks/Storm/storm_attack_strike" && AttackArt.PathOf(6, "ring") == "Attacks/Desert/desert_attack_ring");
        // Tide's surf wave exists: Storm and Desert must not find it
        AttackHazardArt.Forget();
        Check("... Tide's surf art is Tide's only: Storm's and Desert's scan lines stay their own (no wave atlas found)",
              AttackHazardArt.WaveArt(4) && !AttackHazardArt.WaveArt(5) && !AttackHazardArt.WaveArt(6) && AttackArt.WaveBody(5, 0) == null && AttackArt.WaveBody(6, 0) == null);
    }

    // B2
    static void Flags()
    {
        // Verdant ships a lash and a log, no jet and no wave: asked in either order, each answers for itself
        AttackHazardArt.Forget();
        bool jetFirst = !AttackHazardArt.JetArt(2) && AttackHazardArt.LashArt(2);
        AttackHazardArt.Forget();
        bool lashFirst = AttackHazardArt.LashArt(2) && !AttackHazardArt.JetArt(2);
        Check("jet and lash flags are separate (Verdant: lash yes, jet no, in either order)", jetFirst && lashFirst);
        AttackHazardArt.Forget();
        bool waveFirst = !AttackHazardArt.WaveArt(2) && AttackHazardArt.LogArt(2);
        AttackHazardArt.Forget();
        bool logFirst = AttackHazardArt.LogArt(2) && !AttackHazardArt.WaveArt(2);
        Check("wave and log flags are separate (Verdant: log yes, wave no, in either order)", waveFirst && logFirst);
        // Tide ships a wave, no log: the same the other way round
        AttackHazardArt.Forget();
        bool tide = !AttackHazardArt.LogArt(4) && AttackHazardArt.WaveArt(4);
        Check("... and Tide (wave yes, log no) asked log first", tide);
        int[] bases = { AttackHazardArt.FlagStrike, AttackHazardArt.FlagLash, AttackHazardArt.FlagLog, AttackHazardArt.FlagJet, AttackHazardArt.FlagWave };
        bool apart = true;
        for (int i = 0; i < bases.Length; i++)
            for (int j = i + 1; j < bases.Length; j++) apart &= Mathf.Abs(bases[i] - bases[j]) >= 10;
        Check("... every flag family has its own key range (bases at least 10 apart, worlds 0-7)", apart);
        AttackHazardArt.Forget();
    }

    // B3
    static void Slabs()
    {
        var dune = EnemyRoster.Find("desert_rock_dune");
        var duneArt = dune != null ? EnemyArt.Frame(dune, 0) : null;
        var desert = ShotSkins.Slab(6);
        Check("the Desert's slab is its own sandstone boulder (desert_rock_dune), not Frost's ice block",
              duneArt != null && desert.a == duneArt && desert.a != EliteFxArt.Slab);
        Check("... Frost's slab is still its ice chunk", ShotSkins.Slab(1).a == EliteFxArt.Slab);
        // a launched Desert slab wears it (the Scorpion Skiff's boulder roll)
        EliteCatalog.Reload();
        EliteDef skiff = null;
        foreach (var d in EliteCatalog.All) if (d.WorldIndex == 6 && d.attack == "boulder_roll") skiff = d;
        if (skiff == null) foreach (var d in EliteCatalog.All) if (d.WorldIndex == 6) { skiff = d; break; }
        Check("a Desert elite def is in the catalog", skiff != null);
        if (skiff == null) return;
        var shot = EliteSystem.Shots.Fire(null, skiff, EliteShots.Kind.Slab, Vector2.zero, Vector2.down, false);
        Check("... a slab it launches is drawn as the Desert boulder", shot != null && shot.Skin != null && shot.Skin.a == duneArt);
        EliteSystem.Clear();
    }
}
