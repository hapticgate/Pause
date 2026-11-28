using UnityEngine;

// WHERE A WORLD'S ATTACK ART IS LOOKED UP, AND THAT THE LOOK-UPS DON'T ANSWER FOR EACH OTHER (attack-art audit, 2026-11-28):
//
//   B1  AttackArt.PathOf gave Storm (5) and Desert (6) Tide's folder for every file but the laser kit and the mine beam (its world
//       keys clamped to ShotSkins' five): a Tide strike sheet would have drawn Storm's lightning. Every world reads its own folder.
//   B2  AttackHazardArt's "does the world ship this atlas" flags collided (jet / lash at -100 - w, wave / log at -200 - w): whichever
//       was asked first answered for both. Asked in either order, each family answers for itself.
//   B3  The Desert Scorpion Skiff's boulder roll (EliteShots.Kind.Slab) drew Frost's ice block: the Desert's slab is its own
//       sandstone boulder; Frost's floe slabs are unchanged.
//   Painted  the user-approved Storm / Tide lane strikes and the Desert ring of grit load from their own folders, in the
//       documented cells, with Tide's splash foot under its column (no borders: the art carries no outline ring).
//   Misc  the user-approved Frost freezing fog (frost_attack_jet), glacier plates (frost_attack_plate) and every world's impact
//       burst (<w>_attack_impact): the fog cone is drawn over its unchanged hit cone (1x .. 2x at the far end, at least the hit at the
//       nozzle), the plates hang from their apex, and EliteFx.Sparks throws the world's burst under its spark pixels.
//   Pools the user-approved landed pools (Ember kiln pool, Tide tide pool, Storm static cloud, Desert quicksand) are the shots atlas's
//       pool cells 8 / 9; Space and Frost keep the puddle; a landed glob's hit radius is unchanged by the art.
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
            try { Folders(); Flags(); Slabs(); Painted(); Misc(); Pools(); }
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
        ShotSkins.ResetForTests();
        var desert = ShotSkins.Slab(6);
        var boulder = AttackArt.Cell(6, ShotSkins.BoulderFile, 0, 0);
        Check("the Desert's slab is its own painted sandstone boulder (desert_attack_boulder, drawn " + ShotSkins.OrbDrawScale + "x), not Frost's ice block",
              boulder != null && desert.a == boulder && desert.a != EliteFxArt.Slab && Mathf.Approximately(desert.drawScale, ShotSkins.OrbDrawScale));
        Check("... and without the painted file it falls back to the Desert's rock (desert_rock_dune), still not ice", duneArt != null && EliteFxArt.SlabFor(6) == duneArt);
        Check("... Frost's slab is still its ice chunk", ShotSkins.Slab(1).a == EliteFxArt.Slab);
        // a launched Desert slab wears it (the Scorpion Skiff's boulder roll)
        EliteCatalog.Reload();
        EliteDef skiff = null;
        foreach (var d in EliteCatalog.All) if (d.WorldIndex == 6 && d.attack == "boulder_roll") skiff = d;
        if (skiff == null) foreach (var d in EliteCatalog.All) if (d.WorldIndex == 6) { skiff = d; break; }
        Check("a Desert elite def is in the catalog", skiff != null);
        if (skiff == null) return;
        var shot = EliteSystem.Shots.Fire(null, skiff, EliteShots.Kind.Slab, Vector2.zero, Vector2.down, false);
        Check("... a slab it launches is drawn as the Desert boulder", shot != null && shot.Skin != null && shot.Skin.a == boulder);
        EliteSystem.Clear();
    }

    // the approved painted strikes and ring (Nov 28)
    static void Painted()
    {
        AttackArt.Clear(); AttackHazardArt.Forget();
        Check("Storm and Tide ship their own strike sheets (768 x 512), Desert its ring strip (1024 x 128)",
              Size(AttackArt.Atlas(5, "strike"), 768, 512) && Size(AttackArt.Atlas(4, "strike"), 768, 512) && Size(AttackArt.Atlas(6, "ring"), 1024, 128));
        Check("... and the strike draws them: StrikeArt(Storm) and StrikeArt(Tide), Frost and Desert still procedural",
              AttackHazardArt.StrikeArt(5) && AttackHazardArt.StrikeArt(4) && !AttackHazardArt.StrikeArt(1) && !AttackHazardArt.StrikeArt(6));
        var sb = AttackArt.StrikeBody(5, 0); var tb = AttackArt.StrikeBody(4, 0);
        Check("... column frames are 1 x 3 u tiles from each world's own sheet",
              sb != null && tb != null && sb.texture == AttackArt.Atlas(5, "strike") && tb.texture == AttackArt.Atlas(4, "strike") && Mathf.Abs(sb.bounds.size.y - 3f) < .01f);
        var foot = AttackArt.StrikeFoot(4);
        Check("Tide's column stands on its splash foot (1 u cell, pivot at its foot); Storm has none",
              foot != null && Mathf.Abs(foot.pivot.y) < .01f && Mathf.Abs(foot.bounds.size.y - 1f) < .01f && AttackArt.StrikeFoot(5) == null &&
              AttackHazardArt.ColumnTip(4, StrikeStyle.Thunder, false) == foot && AttackHazardArt.ColumnTip(5, StrikeStyle.Thunder, false) == null);
        var ring = AttackArt.Atlas(6, "ring");
        Check("Desert's ring bars, crack markers and glyph are its painted cells",
              AttackHazardArt.RingBar(6, 0, false).texture == ring && AttackHazardArt.GapMarker(6, 0, false).texture == ring && AttackHazardArt.RingGlyph(6, 0, false).texture == ring);
        // a live Tide strike: the foot drawn at the hit's foot, the body tiled above it, the hit rectangle unchanged
        AttackTestKit.Fresh();   // a clean scene, pools and camera (the hazard suites' fixture)
        foot = AttackArt.StrikeFoot(4);
        var spec = StrikeSpec.Standard(4);
        var st = AttackStrike.Arm(spec, 0f, -1.5f, 1f, null);
        Check("a Tide strike arms", st != null);
        if (st == null) return;
        var hit = st.Footprint.Bounds();
        st.Ignite();
        var tip = st.transform.Find("Tip").GetComponent<SpriteRenderer>();
        Check("... live, its splash foot is drawn at the hit's foot (" + tip.bounds.min.y.ToString("F2") + " vs " + hit.yMin.ToString("F2") + ") and the column tiles on above it",
              tip.enabled && tip.sprite == foot && Mathf.Abs(tip.bounds.min.y - hit.yMin) < .06f && st.TilesShown >= 1 && st.BodyRenderer(0).bounds.min.y >= tip.bounds.max.y - .01f);
        Check("... the hit rectangle is the standard one (.36 u wide)", Mathf.Abs(hit.width - .36f) < .02f);
        st.Cancel();
        EliteSystem.Clear(); AttackPools.Forget(); AttackHazard.ForgetAll();
        AttackArt.Clear(); AttackHazardArt.Forget();
    }

    // the approved fog, plates and impact bursts (Nov 28)
    static void Misc()
    {
        AttackArt.Clear(); AttackHazardArt.Forget();
        Check("Frost ships its fog jet (768 x 448) and plate rims (384 x 128); every world its 128 x 128 impact burst",
              Size(AttackArt.Atlas(1, "jet"), 768, 448) && Size(AttackArt.Atlas(1, AttackArt.PlateFile), 384, 128) && AllImpacts());
        Check("... the fog jet is seen (JetArt(Frost), a 320 px body = 2.5 u) and Ember still draws its procedural flame",
              AttackHazardArt.JetArt(1) && AttackArt.JetBodyPx(1) == 320 && !AttackHazardArt.JetArt(3));
        bool rims = true;
        for (int i = 0; i < 3; i++)
        {
            var r = AttackArt.PlateRim(1, i);
            rims &= r != null && Mathf.Abs(r.pivot.y - r.rect.height) < .01f && Mathf.Abs(r.bounds.size.x - 1f) < .01f;
        }
        Check("... the three plate rims are 1 u cells hung from their apex (pivot at the top, as the chevron's)", rims && AttackArt.PlateRim(2, 0) == null);
        // the Tender's fog, live: its painted body over the unchanged hit cone
        AttackTestKit.Fresh();
        var spec = TenderRigAttack.FogSpec(1);
        var fog = AttackJet.Arm(spec, new Vector2(0f, 3f), new Vector2(0f, 3f - TenderRigAttack.FogLength), 1f, null);
        Check("a Frost fog jet arms", fog != null);
        if (fog != null)
        {
            fog.Ignite();
            AttackTestKit.Advance(.05f);
            var body = fog.BodyRenderer;
            float sx = body.transform.lossyScale.x, len = body.sprite != null ? body.sprite.bounds.size.y * body.transform.lossyScale.y : 0f;
            // (the painted cone is 64 px across at its far end and 26 at the nozzle, of a 128 px cell)
            float tipW = 64f / AttackArt.PixelsPerUnit * sx, baseW = 26f / AttackArt.PixelsPerUnit * sx;
            Check("... live, it wears frost_attack_jet: " + len.ToString("F2") + " u long on a " + fog.Length.ToString("F2") + " hit, " + tipW.ToString("F2") + " u at the far end on a " +
                  (fog.TipHalf * 2f).ToString("F2") + " hit (1x .. 2x), " + baseW.ToString("F2") + " at the nozzle on a " + (TenderRigAttack.FogBase * 2f).ToString("F2"),
                  body.sprite != null && body.sprite.texture == AttackArt.Atlas(1, "jet") && Mathf.Abs(len - fog.Length) < .06f &&
                  tipW >= fog.TipHalf * 2f && tipW <= fog.TipHalf * 4f + .02f && baseW >= TenderRigAttack.FogBase * 2f && baseW <= TenderRigAttack.FogBase * 4f + .02f);
            fog.Cancel();
        }
        // a spark burst throws the world's painted impact
        int was = WorldManager.CurrentIndex;
        WorldManager.CurrentIndex = 5;
        int n0 = EliteSystem.Fx.ImpactBursts;
        EliteSystem.Fx.Sparks(Vector2.zero, Color.white, 6);
        Check("EliteFx.Sparks in Storm throws Storm's painted impact burst under its sparks (" + (EliteSystem.Fx.ImpactBursts - n0) + ")", EliteSystem.Fx.ImpactBursts == n0 + 1);
        WorldManager.CurrentIndex = was;
        EliteSystem.Clear(); AttackPools.Forget(); AttackHazard.ForgetAll();
        AttackArt.Clear(); AttackHazardArt.Forget();
    }

    // the approved pools (Nov 28)
    static void Pools()
    {
        AttackArt.Clear(); ShotSkins.ResetForTests();
        bool own = true; string bad = "";
        for (int w = 0; w < ShotSkins.Worlds; w++) ShotSkins.Enable(w);
        for (int w = 3; w <= 6; w++)
        {
            Sprite b; var a = ShotSkins.PoolSprite(w, out b);
            bool ok = a != null && a != EliteFxArt.Pool && a.texture == AttackArt.Atlas(w, "shots") && b != null && b.texture == a.texture &&
                      a == AttackArt.ShotCell(w, AttackArt.ShotCellName.PoolA) && b == AttackArt.ShotCell(w, AttackArt.ShotCellName.PoolB);
            if (!ok) { own = false; bad += " " + AttackArt.KeyOf(w); }
        }
        Sprite b0, b1; var space = ShotSkins.PoolSprite(0, out b0); var frost = ShotSkins.PoolSprite(1, out b1);
        Check("Ember, Tide, Storm and Desert land their globs as their own painted pools (shots cells 8 / 9, two frames)" + bad, own);
        Check("... Space and Frost keep the puddle", space == EliteFxArt.Pool && frost == EliteFxArt.Pool && b0 == null && b1 == null);
        // a landed Storm glob (the Anvil Cloud's static cloud): the painted cloud, the hit radius the size's as before
        EliteCatalog.Reload();
        EliteDef anvil = null;
        foreach (var d in EliteCatalog.All) if (d.WorldIndex == 5 && d.attack == "static_field") anvil = d;
        Check("a Storm static_field elite def is in the catalog", anvil != null);
        if (anvil != null)
        {
            var shot = EliteSystem.Shots.Fire(null, anvil, EliteShots.Kind.Glob, new Vector2(0f, 1f), Vector2.zero, false);
            Check("... its glob fires", shot != null);
            if (shot != null)
            {
                shot.Lob(new Vector2(0f, 0f), .2f);
                for (int i = 0; i < 30 && shot.Airborne; i++) EliteSystem.Shots.Step(1f / 30f);
                var sr = shot.GetComponent<SpriteRenderer>();
                Check("... and lands as the painted static cloud, its hit radius .42 x its drawn size (" + shot.Radius.ToString("F3") + ")",
                      shot.Pooled && sr.sprite != null && sr.sprite.texture == AttackArt.Atlas(5, "shots") &&
                      Mathf.Abs(shot.Radius - shot.PoolRadius) < 1e-4f);
            }
        }
        EliteSystem.Clear();
        ShotSkins.ResetForTests(); AttackArt.Clear();
    }

    static bool AllImpacts()
    {
        for (int w = 0; w < EnemyRoster.WorldKeys.Length; w++) if (!Size(AttackArt.Atlas(w, AttackArt.ImpactFile), 128, 128) || AttackArt.Impact(w) == null) return false;
        return true;
    }

    static bool Size(Texture2D t, int w, int h) => t != null && t.width == w && t.height == h;
}
