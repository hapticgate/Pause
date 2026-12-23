using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Spire's five elites as mini-boss fights (Carillon, Steam Kettle, Gale Vane, Arc Rigger, Rivet Press; SpireElites.cs): the roster, the
// art contract (cells, lights, death, muzzles and nozzles on the hull), the launch docks, the rules (5 armoured / 3 hearts, tells >= .7 s,
// footprints shown >= .4 s before they burn, a corridor >= 1.4 u down the whole board, hazards locked when the tell starts and never
// following the pilot, one scripted rota, no allocation per frame), and each one's own attack run in simulation: a ring blast whose crack
// walks, twin steam cones, a wind band with a gap that shifts a lane, an arc span between two shootable posts, three lane strikes with one
// lane left free.
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites SpireEliteTest
public static class SpireEliteTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SPE] PASS  " : "[SPE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    static Transform pilot;

    static readonly (string key, string brain, string attack, LandingKind from, int hearts, bool armored)[] Expected =
    {
        ("spire_elite_carillon", "belfry", "toll", LandingKind.SpireHubCradle, 5, true),
        ("spire_elite_steam_kettle", "boiler", "steam_vent", LandingKind.SpireTankLid, 5, true),
        ("spire_elite_gale_vane", "windvane", "gust_band", LandingKind.SpireDeckHangar, 3, false),
        ("spire_elite_arc_rigger", "rigger", "arc_span", LandingKind.SpireDrumBay, 3, false),
        ("spire_elite_rivet_press", "presser", "rivet_stamp", LandingKind.SpireYardLift, 3, false),
    };

    // the move tokens each brain reads (every scripted step of a def must use one of them)
    static readonly Dictionary<string, string[]> Tokens = new Dictionary<string, string[]>
    {
        { "belfry", new[] { "L", "C", "R" } }, { "rigger", new[] { "L", "C", "R" } }, { "presser", new[] { "L", "C", "R" } },
        { "boiler", new[] { "L", "R" } }, { "windvane", new[] { "up", "low" } },
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EliteCatalog.Reload();
            Roster();
            Scripts();
            Rules();
            Sites();
            AtlasLogEntries();
            Toll();
            Vent();
            SteamArt();
            Gust();
            Span();
            Stamp();
            Determinism();
            Allocations();
        }
        finally
        {
            EliteSystem.Clear();
            EliteSystem.PlayerOverride = null;
            LandingSites.Override = null;
            AttackPools.ClearAll();
            RunScore.EndRun(RunScore.RunId);
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
            startMenu.youAreInTutorial = false;
        }
        Debug.Log("[SPE] failures: " + fails);
        return fails;
    }

    // ---- fixtures ---------------------------------------------------------------------

    static void Fresh(float speed = .05f)
    {
        EliteSystem.Clear();
        AttackPools.ClearAll();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = speed;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -2.5f, 0f);
        EliteSystem.PlayerOverride = pilot;
        LandingSites.Override = null;
        AttackPreview.ResetCounters();
        Random.InitState(1357);
    }

    static EliteShip InPlay(string key, Vector2 at)
    {
        var e = EliteShip.CreateInPlay(EliteCatalog.Find(key), at);
        e.AttackCooldown = 99f;
        e.EscapeLeft = 0f;
        e.EngageLeft = 999f;
        return e;
    }

    static void Step(float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += Dt)
        {
            if (each != null) each();
            EliteSystem.Step(Dt);
        }
    }

    static void StartTell(EliteShip e)
    {
        e.SetSeen(pilot.position);
        e.ForceAttack();
        EliteSystem.Step(Dt);
    }

    // (a ship that is neither winding up nor acting is held from starting a second attack: the casts under test are the forced ones)
    static void Hold()
    {
        foreach (var s in EliteShip.Live) if (s != null && !s.Telling && !s.Acting) s.AttackCooldown = 99f;
    }

    static bool StepUntil(System.Func<bool> done, float seconds)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            if (done()) return true;
            Hold();
            EliteSystem.Step(Dt);
        }
        return done();
    }

    static void Kill(EliteShip e) { e.TakeHit(EliteDamage.Teleport, e.transform.position, 99); }

    // The widest stretch of x (edge to edge, a point pilot) at height y that the footprint leaves free, between the rails.
    static float WidestFree(AttackShape s, float y, float rail)
    {
        float best = 0f, run = 0f;
        for (float x = -rail; x <= rail + 1e-4f; x += .05f)
        {
            if (s.Touches(new Vector2(x, y), 0f)) run = 0f;
            else { run += .05f; if (run > best) best = run; }
        }
        return best;
    }

    // ---- roster ------------------------------------------------------------------------

    static void Roster()
    {
        var spire = new List<EliteDef>();
        Check("Spire has five elites (" + EliteCatalog.ForWorld(7, spire) + ")", spire.Count == 5);
        var brains = new HashSet<string>();
        var attacks = new HashSet<string>();
        foreach (var x in Expected)
        {
            var d = EliteCatalog.Find(x.key);
            Check(x.key + ": defined for Spire with its own brain / attack (" + (d != null ? d.brain + " / " + d.attack : "missing") + ")",
                  d != null && d.WorldIndex == 7 && d.brain == x.brain && d.attack == x.attack && brains.Add(d.brain) && attacks.Add(d.attack));
            if (d == null) continue;
            Check(x.key + ": launches from its own dock (" + d.launchFrom + ") and from no other Spire dock, atlas log id elite_spire_*",
                  LandingSite.Accepts(d.launchFrom, x.from) && d.codexId.StartsWith("elite_spire_") && !LandingSite.Accepts(d.launchFrom, LandingKind.Station));
            var c = d.cells;
            var frames = EliteArt.Frames(d);
            Check(x.key + ": the strip is 10 cells: idle 0-3, tell 4, action 5, hit 6, banks 7 / 8, damaged 9 (" + (frames != null ? frames.Length : 0) + ")",
                  frames != null && frames.Length == 10 && c.flight.Length == 4 && c.tell == 4 && c.action == 5 && c.hit == 6 && c.bankLeft == 7 && c.bankRight == 8 && c.damaged == 9 &&
                  Mathf.Approximately(frames[0].rect.width, 192f) && EliteHdResolution.CellOk(d));
            var lights = EliteArt.ExtraFrames(d, EliteArt.Extra.Lights);
            var death = EliteArt.ExtraFrames(d, EliteArt.Extra.Death);
            Check(x.key + ": lights cover every cell (" + (lights != null ? lights.Length : 0) + ") and the death strip is 3 cells (" + (death != null ? death.Length : 0) + ")",
                  lights != null && lights.Length == 10 && death != null && death.Length == 3);
            Check(x.key + ": hearts " + d.hearts + " (5 armoured / 3), armoured " + d.armored, d.hearts == x.hearts && d.armored == x.armored);
            Check(x.key + ": " + d.muzzles.Length + " muzzles and " + d.nozzles.Length + " nozzles, hearts orbit tighter than the player's",
                  d.muzzles.Length >= 3 && d.nozzles.Length == 2 && d.hullRadius * d.heartOrbit + d.heartSize * 1.05f < .52f);
            Check(x.key + ": lore is three sentences or fewer", d.lore.Split(new[] { ". " }, System.StringSplitOptions.RemoveEmptyEntries).Length <= 3);
            Check(x.key + ": shots in the cobalt cue, never pink, never the player's red", !WorldCue.IsPink(d.ShotColor) && !WorldCue.IsPink(d.ShotCore) && WorldCue.InFamily(WorldCue.Body(7), 7) &&
                  !HostileGlow.IsPlayerRed(d.ShotColor) && !HostileGlow.IsPlayerRed(d.ShotCore));
        }
        Check("five different brains and five different attacks inside Spire", brains.Count == 5 && attacks.Count == 5);
        Check("only the Carillon and the Steam Kettle are armoured (a belfry and a boiler: the slow, heavy two)", EliteCatalog.Find("spire_elite_carillon").armored && EliteCatalog.Find("spire_elite_steam_kettle").armored &&
              !EliteCatalog.Find("spire_elite_gale_vane").armored && !EliteCatalog.Find("spire_elite_arc_rigger").armored && !EliteCatalog.Find("spire_elite_rivet_press").armored);
    }

    static bool HasVariant(EliteScriptDef sd, string name)
    {
        if (string.IsNullOrEmpty(name) || name == "-") return true;
        if (sd.variants != null) foreach (var v in sd.variants) if (v.name == name) return true;
        return false;
    }

    static bool Differ(ElitePhaseDef a, ElitePhaseDef b)
    {
        if (a.loop.Length != b.loop.Length) return true;
        for (int i = 0; i < a.loop.Length; i++)
            if (a.loop[i].move != b.loop[i].move || a.loop[i].attack != b.loop[i].attack || !Mathf.Approximately(a.loop[i].wait, b.loop[i].wait)) return true;
        return a.set != null && b.set != null && a.set.Length > 0;
    }

    static void Scripts()
    {
        var kinds = new HashSet<string>();
        foreach (var x in Expected)
        {
            var d = EliteCatalog.Find(x.key);
            var sd = d.script;
            bool loops = sd.phase1 != null && sd.phase2 != null && sd.last != null && sd.phase1.loop.Length >= 2 && sd.phase2.loop.Length >= 2 && sd.last.loop.Length >= 2;
            bool tokensOk = true, variantsOk = true;
            foreach (var p in new[] { sd.phase1, sd.phase2, sd.last })
                foreach (var st in p.loop)
                {
                    tokensOk &= st.move == "" || System.Array.IndexOf(Tokens[d.brain], st.move) >= 0;
                    variantsOk &= HasVariant(sd, st.attack);
                }
            Check(x.key + ": a three-phase script (" + sd.phase1.loop.Length + " / " + sd.phase2.loop.Length + " / " + sd.last.loop.Length + " steps), every move token one its brain reads", loops && tokensOk && variantsOk);
            Check(x.key + ": phase 2 and the last heart each differ from the phase before", Differ(sd.phase1, sd.phase2) && Differ(sd.phase2, sd.last));
            kinds.Add(sd.entrance.kind);
            Check(x.key + ": tempo " + sd.tempo + ", engages " + d.engageSeconds + " s, leaves only by its warned exit (hurtHide " + d.hurtHide + ", last exit '" + sd.lastExit + "')",
                  sd.tempo > 0f && d.engageSeconds >= 42f && !d.hurtHide && sd.exitTell >= 1.4f);
        }
        Check("the five entrances are five different signatures (" + string.Join(",", kinds) + ")", kinds.Count == 5);
    }

    // ---- the rules the user set for every elite -------------------------------------------

    static void Rules()
    {
        foreach (var x in Expected)
        {
            var d = EliteCatalog.Find(x.key);
            if (d == null) continue;
            var atk = EliteAttacks.Create(d.attack);
            Check(x.key + ": its tell is " + d.tellSeconds + " s (an instant hit warns >= .7 s)", d.tellSeconds >= AttackHazard.MinTellSeconds - 1e-4f);
            Check(x.key + ": no pink, no green shot colours; the def's shot colour reads cobalt-white (" + ColorUtility.ToHtmlStringRGB(d.ShotColor) + ")",
                  Hue(d.ShotColor) > 205f && Hue(d.ShotColor) < 235f);
            float drawn = ShipTierTest.DrawnLongSide(d);
            Check(x.key + ": drawn " + drawn.ToString("0.00") + " u clears the " + (d.Heavy ? "armoured" : "elite") + " floor " + d.TierFloorUnits.ToString("0.00") + " u and the boss tier", drawn >= d.TierFloorUnits * .97f && drawn < 2.4f);
            Check(x.key + ": its hazard is locked at the start of the tell (no Aimed follow)", !atk.Aimed);
        }
        Check("brains do not roam (always a target, between the rails)", !EliteBrains.Create("belfry").Roams && !EliteBrains.Create("boiler").Roams && !EliteBrains.Create("windvane").Roams &&
              !EliteBrains.Create("rigger").Roams && !EliteBrains.Create("presser").Roams);
    }

    static float Hue(Color c) { float h, s, v; Color.RGBToHSV(c, out h, out s, out v); return h * 360f; }

    // ---- docks ---------------------------------------------------------------------------

    static LandingSite Pad(Vector2 at, LandingKind kind, int id)
    {
        var anchor = new GameObject("~Pad" + id).transform;
        anchor.position = at;
        return new LandingSite { anchor = anchor, local = Vector3.zero, scale = .3f, order = -300, id = id, kind = kind };
    }

    static void Sites()
    {
        Fresh();
        var pads = new List<LandingSite>
        {
            Pad(new Vector2(-1.6f, 3f), LandingKind.SpireHubCradle, 1), Pad(new Vector2(-.8f, 3.3f), LandingKind.SpireTankLid, 2), Pad(new Vector2(0f, 3f), LandingKind.SpireDeckHangar, 3),
            Pad(new Vector2(.8f, 3.3f), LandingKind.SpireDrumBay, 4), Pad(new Vector2(1.6f, 3f), LandingKind.SpireYardLift, 5),
        };
        LandingSites.Override = list => list.AddRange(pads);
        var dir = new GameObject("~Dir").AddComponent<EliteDirector>();
        int spawned = 0;
        var seen = new HashSet<string>();
        bool match = true;
        for (int i = 0; i < 40; i++)
        {
            EliteSystem.Clear();
            spawned += dir.SpawnGroup(7, 1);
            foreach (var e in EliteShip.Live) { match &= LandingSite.Accepts(e.Def.launchFrom, e.Site.kind); seen.Add(e.Def.key); }
        }
        Check("each Spire elite launches from its own dock (" + spawned + " launches)", spawned == 40 && match);
        Check("all five Spire elites turn up (" + seen.Count + ")", seen.Count == 5);
        Object.DestroyImmediate(dir.gameObject);
        LandingSites.Override = null;

        // each band deals the elite whose home it carries first
        for (int v = 1; v <= 5; v++)
        {
            Fresh();
            var wb = NewSpireBand(v, out SpireDirector sd);
            if (sd == null) { Check("v" + v + ": Spire is up", false); continue; }
            for (int i = 0; i < 30 * 4; i++) wb.Step(Dt);
            var d2 = new GameObject("~Dir2").AddComponent<EliteDirector>();
            bool right = true, missed = false; string got = "";
            for (int n = 0; n < 10; n++)
            {
                var next = d2.NextDef(7);
                bool carried = false;
                foreach (string dock in SpireDockTuning.ByVariant[v])
                    carried |= LandingSite.Accepts(next.launchFrom, SpireDockTuning.Kinds[System.Array.IndexOf(SpireDockTuning.Names, dock)]);
                got += next.key.Substring(12) + (carried ? "+ " : " ");
                if (n % 5 == 0) missed = false;
                if (!carried) missed = true; else if (missed) right = false;   // (inside one deck of five the carried ones come before the others)
            }
            Check("ground set v" + v + " (" + string.Join("/", SpireDockTuning.ByVariant[v]) + "): the first elites dealt launch from a dock it carries (" + got + ")", right);
            Object.DestroyImmediate(d2.gameObject);
            Object.DestroyImmediate(wb.gameObject);
        }
    }

    static WorldBackdrop NewSpireBand(int variant, out SpireDirector dir)
    {
        int band = variant == 1 || variant == 4 ? 0 : variant == 2 ? 1 : 2;
        int seed = 0;
        while (seed < 64 && ClimbBands.VariantFor(band, seed) != variant) seed++;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .8f;
        ClimbBands.Begin(); ClimbBands.SeedOverride = seed; ClimbBands.Show(band);
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2520f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2520);
        var wb = WorldBackdrop.Create("Spire");
        wb.Show("Spire", false);
        dir = wb.Current != null ? wb.Current.Director as SpireDirector : null;
        return wb;
    }

    // ---- atlas log ---------------------------------------------------------------------------

    static void AtlasLogEntries()
    {
        bool was = WorldManager.SpireEnabled;
        try
        {
            WorldManager.SpireEnabled = false;
            AtlasLogCatalogue.ResetForTests();
            global::AtlasLog.Reload();
            bool hidden = true;
            foreach (var x in Expected) hidden &= global::AtlasLog.Find(EliteCatalog.Find(x.key).codexId) == null;
            Check("until Spire is live its elites are not listed in the atlas log (a world the loop cannot reach is not listed)", hidden);
            WorldManager.SpireEnabled = true;
            AtlasLogCatalogue.ResetForTests();
            global::AtlasLog.Reload();
            foreach (var x in Expected)
            {
                var d = EliteCatalog.Find(x.key);
                var entry = global::AtlasLog.Find(d.codexId);
                Check(x.key + ": an atlas log entry in Enemies once Spire is live, with a picture, its name and its lore",
                      entry != null && entry.category == AtlasLogCategory.Enemies && entry.Sprite != null && entry.name == d.displayName && d.lore.Length > 40);
                var anim = entry != null ? AtlasLogAnimations.For(entry) : null;
                Check(x.key + ": the atlas log animates its idle loop (" + (anim != null ? anim.idle.Length : 0) + " drawings)", anim != null && anim.HasArt && anim.idle.Length == d.cells.AtlasLogLoop.Length);
                Check(x.key + ": an elite object resolves to its entry", global::AtlasLog.IdForName(d.key) == d.codexId);
            }
        }
        finally { WorldManager.SpireEnabled = was; AtlasLogCatalogue.ResetForTests(); global::AtlasLog.Reload(); }
    }

    // ---- Carillon: the toll ------------------------------------------------------------------

    // The widest free stretch of the circle of radius r round o (a crack), between the rails, as the straight line across it.
    static float CrackChord(AttackShape s, Vector2 o, float r, float rail)
    {
        float best = 0f; Vector2 first = default, last = default; bool run = false;
        for (int a = 0; a <= 360; a++)
        {
            float rad = a * Mathf.Deg2Rad;
            Vector2 p = o + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r;
            bool free = Mathf.Abs(p.x) <= rail && !s.Touches(p, 0f);
            if (free) { if (!run) { first = p; run = true; } last = p; best = Mathf.Max(best, Vector2.Distance(first, last)); }
            else run = false;
        }
        return best;
    }

    static void Toll()
    {
        Fresh();
        var e = InPlay("spire_elite_carillon", new Vector2(0f, 3.2f));
        var toll = (TollAttack)e.Attack;
        Check("Carillon: it holds still through the wind-up and the toll", toll.HoldsDuringTell && toll.HoldsDuringAction && e.Def.tellSeconds >= 1f);
        var gaps = new List<float>();
        float rail = BossRails.DrawnInnerEdge;
        float worstChord = 99f;
        for (int cast = 0; cast < 3; cast++)
        {
            e.AttackCooldown = 99f;
            Step(.3f);
            StartTell(e);
            var ring = toll.Ring(0);
            Check("Carillon cast " + (cast + 1) + ": one ring is armed with the crack set at the first frame of the tell and its outline dotted",
                  e.Telling && toll.Rings == 1 && ring != null && ring.State == AttackHazard.Phase.Tell && AttackPreview.ActiveCount >= 1 && ring.TellSeconds >= 1f - 1e-3f);
            float gap = ring.GapRad * Mathf.Rad2Deg;
            gaps.Add(gap);
            float locked = ring.GapRad;
            pilot.position = new Vector3(1.5f, -4.8f, 0f);   // (the pilot steps about: the crack does not follow)
            Step(.4f);
            Check("... the crack is locked (it did not turn with the pilot)", Mathf.Approximately(locked, ring.GapRad));
            StepUntil(() => ring.State == AttackHazard.Phase.Live, 2f);
            for (int k = 0; k < 40 && ring.State == AttackHazard.Phase.Live; k++)
            {
                Hold();
                EliteSystem.Step(Dt);
                if (ring.Radius >= ring.Spec.startRadius && ring.Radius <= ring.Spec.reach - .2f) worstChord = Mathf.Min(worstChord, CrackChord(ring.Footprint, ring.Origin, ring.Radius, rail));
            }
            StepUntil(() => !e.Acting && ring.State != AttackHazard.Phase.Live, 5f);
            pilot.position = new Vector3(0f, -2.5f, 0f);
        }
        Check("the crack walks: three casts, three different cracks (" + string.Join(", ", gaps.ConvertAll(g => g.ToString("0"))) + " deg), all pointing down the board",
              gaps.Count == 3 && Mathf.Abs(gaps[0] - gaps[1]) > 10f && Mathf.Abs(gaps[1] - gaps[2]) > 10f && Mathf.Abs(gaps[0] - gaps[2]) > 10f && gaps.TrueForAll(g => g < -20f && g > -160f));
        Check("a corridor of >= 1.4 u through the ring at every radius from 1.8 u to its reach (worst " + worstChord.ToString("0.00") + " u)", worstChord >= 1.4f);
        Check("the FR1 lead was shown (" + AttackPreview.TooShort + " too short)", AttackPreview.TooShort == 0);
        Check("the ring reaches a pilot at the bottom of the board (" + TollAttack.Reach + " u)", TollAttack.Reach >= 7f);

        // phase 2: two rings, the second ring's crack on the other side and later
        Fresh();
        e = InPlay("spire_elite_carillon", new Vector2(0f, 3.2f));
        toll = (TollAttack)e.Attack;
        e.TakeHit(EliteDamage.Teleport, e.Position, 2);
        Step(.5f);
        Check("Carillon at 3 hearts is in phase 2 (" + e.Script.Phase + ")", e.Script.Phase == 2);
        e.AttackCooldown = 99f;
        StartTell(e);
        var r0 = toll.Ring(0); var r1 = toll.Ring(1);
        Check("phase 2: two rings, the second tells " + TollAttack.SecondDelay + " s longer with its crack on the other side (" + (r0 != null ? (r0.GapRad * Mathf.Rad2Deg).ToString("0") : "-") + " / " + (r1 != null ? (r1.GapRad * Mathf.Rad2Deg).ToString("0") : "-") + ")",
              toll.Rings == 2 && r0 != null && r1 != null && Mathf.Abs(r1.TellSeconds - r0.TellSeconds - TollAttack.SecondDelay) < .02f && Mathf.Abs(Mathf.DeltaAngle(r0.GapRad * Mathf.Rad2Deg, r1.GapRad * Mathf.Rad2Deg)) > 20f);
        StepUntil(() => !e.Acting && r0.State == AttackHazard.Phase.Off && r1.State == AttackHazard.Phase.Off, 9f);

        // the last heart adds the four corner bells' slow bolts
        Fresh();
        e = InPlay("spire_elite_carillon", new Vector2(0f, 3.2f));
        toll = (TollAttack)e.Attack;
        e.TakeHit(EliteDamage.Teleport, e.Position, 4);
        Step(.5f);
        if (e != null && e.State != EliteState.Dead)
        {
            Check("Carillon on its last heart is in the last phase (" + e.Script.Phase + ")", e.Script.Phase == 3);
            e.AttackCooldown = 99f;
            int before = EliteSystem.Shots.Launched;
            StartTell(e);
            StepUntil(() => EliteSystem.Shots.Launched >= before + 4, 4f);
            Check("... and the four corner bells fire slow bolts between tolls (" + (EliteSystem.Shots.Launched - before) + " bolts)", EliteSystem.Shots.Launched - before >= 4);
        }

        // killed in its tell: the ring goes with it
        Fresh();
        e = InPlay("spire_elite_carillon", new Vector2(0f, 3.2f));
        StartTell(e);
        Kill(e);
        Step(.2f);
        Check("a Carillon killed in its tell takes its ring with it", AttackPreview.ActiveCount == 0 && AttackHazard.ActiveCount == 0);
    }

    // ---- Steam Kettle: the vent -----------------------------------------------------------------

    static void Vent()
    {
        float rail = BossRails.DrawnInnerEdge;
        string worstAt = "";
        float worstCorridor = 99f;
        float endX = SpireFlight.Edge(EliteCatalog.Find("spire_elite_steam_kettle"), BoilerBrain.EndMargin);
        foreach (float kx in new[] { -endX, -1.6f, 0f, 1.6f, endX })
            foreach (string phase in new[] { "full", "p2", "last" })
            {
                Fresh();
                var e = InPlay("spire_elite_steam_kettle", new Vector2(kx, 3.2f));
                if (phase != "full") { e.TakeHit(EliteDamage.Teleport, e.Position, phase == "p2" ? 2 : 4); Step(.5f); }
                var vent = (SteamVentAttack)e.Attack;
                e.AttackCooldown = 99f;
                StartTell(e);
                if (kx == 0f && phase == "full")
                    Check("Steam Kettle: two dotted cones from the first frame of the tell (" + vent.Jets + "), tell " + vent.TellSeconds.ToString("0.0") + " s, held still",
                          vent.Jets == 2 && e.Telling && vent.Jet(0) != null && vent.Jet(1) != null && vent.TellSeconds >= .7f && vent.HoldsDuringTell && AttackPreview.ActiveCount >= 2);
                var j0 = vent.Jet(0); var j1 = vent.Jet(1);
                if (j0 == null || j1 == null) { Check("Steam Kettle jets armed at x " + kx + " " + phase, false); continue; }
                float aim0 = j0.Footprint.Bounds().center.x;
                pilot.position = new Vector3(1.2f, -4.8f, 0f);
                Step(.3f);
                if (kx == 0f && phase == "full") Check("... the cones are locked (the footprint did not move with the pilot)", Mathf.Approximately(aim0, j0.Footprint.Bounds().center.x));
                StepUntil(() => j0.State == AttackHazard.Phase.Live, 2f);
                float yTop = e.Position.y - 1.8f;   // (under the hull: the nozzles sit a hull's width apart, nobody flies in the kettle)
                for (int k = 0; k < 25 && (j0.State == AttackHazard.Phase.Live || j1.State == AttackHazard.Phase.Live); k++)
                {
                    Hold();
                    EliteSystem.Step(Dt);
                    // the corridor between the cones: the widest free stretch at every row under the nozzles that holds the cones
                    for (float y = yTop; y > EliteSystem.ViewBottom; y -= .5f)
                    {
                        float w = Free2(j0.Footprint, j1.Footprint, y, rail);
                        if (w < worstCorridor) { worstCorridor = w; worstAt = "kx " + kx + " " + phase + " y " + y.ToString("0.0") + " nozzles " + e.MuzzleWorld(1).x.ToString("0.00") + "/" + e.MuzzleWorld(2).x.ToString("0.00") + " k " + k; }
                    }
                }
                pilot.position = new Vector3(0f, -2.5f, 0f);
                StepUntil(() => !e.Acting, 3f);
                EliteSystem.Clear();
            }
        Check("a corridor of >= 1.6 u runs between the two cones down the whole board, at every kettle position, in every phase (worst " + worstCorridor.ToString("0.00") + " u: " + worstAt + ")", worstCorridor >= 1.6f);
        Check("the FR1 lead was shown (" + AttackPreview.TooShort + " too short)", AttackPreview.TooShort == 0);
    }


    // ---- Steam Kettle: the steam art (smooth loop, nothing cut off) ------------------------------------

    // Decodes a PNG under Assets (the atlas is not readable at run time).
    static Texture2D LoadPng(string path)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        return tex;
    }

    // Per-cell stats of the jet atlas: the plume's rows, its widest row, how clear the cell's borders are.
    static float CellDiff(Color32[] px, int w, int cell, int other, int height)
    {
        float sum = 0f;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < 128; x++)
            {
                var a = px[y * w + cell * 128 + x]; var b = px[y * w + other * 128 + x];
                sum += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a);
            }
        return sum / (height * 128f * 4f);
    }

    static void SteamArt()
    {
        string path = "Assets/Art/Resources/Attacks/Spire/spire_attack_jet.png";
        var tex = LoadPng(path);
        int w = tex.width, h = tex.height, body = h - 128, frames = AttackArt.JetBodyFrames(EnemyRoster.SpireWorld);
        Check("Spire steam atlas: " + w + " x " + h + ", " + frames + " body frames (>= 8: a smooth loop), the low row of nozzle x3 + tip x3", w >= 1024 && h == 384 && frames >= 8);
        var px = FromTop(tex);
        // no cell touches its border: nothing visible (alpha > 24) within 6 px of an edge, in the body frames or the nozzle / tip cells
        string clipped = "";
        for (int c = 0; c < frames + 0; c++) { string s = Clipped(px, w, c * 128, 0, 128, body); if (s != "") clipped += " body" + c + ":" + s; }
        for (int c = 0; c < 6; c++) { string s = Clipped(px, w, c * 128, body, 128, 128); if (s != "") clipped += " low" + c + ":" + s; }
        Check("... no cell has art within 6 px of its border (no cut-off plume)" + clipped, clipped == "");
        // every frame differs from the next, and no two frames are the same picture (a 6-frame loop of near copies was the 'low frame' bug)
        float worstNeighbour = 999f, worstAny = 999f;
        var steps = new List<float>();
        for (int a = 0; a < frames; a++)
            for (int b = a + 1; b < frames; b++)
            {
                float d = CellDiff(px, w, a, b, body);
                if (d < worstAny) worstAny = d;
                if (b == (a + 1) % frames || (a == 0 && b == frames - 1)) { worstNeighbour = Mathf.Min(worstNeighbour, d); steps.Add(d); }
            }
        Check("... the " + frames + " frames are distinct (closest pair differs by " + worstAny.ToString("0.0") + " / 255, closest neighbours " + worstNeighbour.ToString("0.0") + ")", worstAny >= 3f && worstNeighbour >= 3f);
        steps.Sort();
        float medianStep = steps[steps.Count / 2], maxStep = steps[steps.Count - 1];
        Check("... no step between neighbouring frames (the loop's joins included) is a pop: biggest " + maxStep.ToString("0.0") + " <= 1.6 x the median " + medianStep.ToString("0.0"), maxStep <= 1.6f * medianStep);
        // the plume's far end is ragged (no flat chopped edge): the last 4 plume rows are far narrower than the widest row
        string flat = "";
        int content = 0; float tipSum = 0f;
        for (int c = 0; c < frames; c++)
        {
            int last = -1, widest = 0;
            var width = new int[body];
            for (int y = 0; y < body; y++)
            {
                int lo = 999, hi = -1;
                for (int x = 0; x < 128; x++) if (px[y * w + c * 128 + x].a > 24) { if (x < lo) lo = x; hi = x; }
                width[y] = hi < 0 ? 0 : hi - lo + 1;
                if (hi >= 0) last = y;
                if (width[y] > widest) widest = width[y];
            }
            content = Mathf.Max(content, last + 1);
            float s = 0f; int n = 0;
            for (int y = Mathf.RoundToInt((last + 1) * .78f); y < Mathf.RoundToInt((last + 1) * .92f); y++) { s += width[y]; n++; }
            tipSum += s / Mathf.Max(1, n);
            for (int y = last - 3; y <= last; y++) if (width[y] > widest * .6f) flat += " f" + c;
        }
        Check("... the far end of every frame is ragged, not a flat edge" + flat, flat == "");
        float tipU = tipSum / frames / 100f;
        Check("... the drawing's measured size matches the constants (" + content + " px long vs " + AttackArt.SpireJetContentPx + ", " + tipU.ToString("0.00") + " u wide vs " + AttackArt.SpireJetTipWidth + ")",
              Mathf.Abs(content - AttackArt.SpireJetContentPx) <= 2 && Mathf.Abs(tipU - AttackArt.SpireJetTipWidth) <= .04f);
        // The plume is drawn alone (no splash sprite on its far end), so its own billow must cover the hit cone: the art is laid with
        // SteamBillowShare of its length on the hit length and its mean width at 78-92 % on the hit tip's width x DrawFactor. Sampled across
        // the hit cone (its half width at the art's apex is ~ the nozzle's, at the far end the tip's): the share of it with steam on it.
        float coverAll = 1f, coverEnd = 1f;
        for (int c = 0; c < frames; c++)
        {
            int n = 0, hit = 0, nEnd = 0, hitEnd = 0;
            float rows = AttackArt.SpireJetContentPx * AttackJet.SteamBillowShare;       // art rows on the hit length
            var cone = SteamVentAttack.Spec(EnemyRoster.SpireWorld, 0f);
            for (int y = 6; y < rows; y++)
            {
                float k = y / rows;                                                      // 0 at the nozzle, 1 at the hit shape's far edge
                float halfPx = Mathf.Lerp(cone.baseHalf / cone.tipHalf, 1f, k) * AttackArt.SpireJetTipWidth * AttackArt.PixelsPerUnit * .5f / AttackJet.DrawFactor;   // the hit half width in art pixels (the drawing puts SpireJetTipWidth on the hit tip's width x DrawFactor)
                for (int s = -10; s <= 10; s++)
                {
                    int x = Mathf.Clamp(Mathf.FloorToInt(64f + halfPx * s / 10f), 0, 127);
                    bool on = px[y * w + c * 128 + x].a > 24;
                    n++; if (on) hit++;
                    if (k >= .9f) { nEnd++; if (on) hitEnd++; }
                }
            }
            coverAll = Mathf.Min(coverAll, hit / (float)Mathf.Max(1, n));
            coverEnd = Mathf.Min(coverEnd, hitEnd / (float)Mathf.Max(1, nEnd));
        }
        Check("... every frame's own billow covers the hit cone with no splash sprite: " + coverAll.ToString("0.00") + " of the cone (>= .8), " + coverEnd.ToString("0.00") + " of its last tenth (>= .65; .12 when the art's thin wisps sat there)", coverAll >= .8f && coverEnd >= .65f);
        Object.DestroyImmediate(tex);

        // in play: the live cone cycles through the frames, is not squashed, ends inside the rail, and is ONE drawing (no splash sprite; the vent puff under the plume)
        var def = EliteCatalog.Find("spire_elite_steam_kettle");
        foreach (float side in new[] { -1f, 0f, 1f })
        {
            Fresh();
            float kx = side * SpireFlight.Edge(def, BoilerBrain.EndMargin);
            var e = InPlay("spire_elite_steam_kettle", new Vector2(kx, 3.2f));
            var vent = (SteamVentAttack)e.Attack;
            e.AttackCooldown = 99f;
            StartTell(e);
            var j0 = vent.Jet(0); var j1 = vent.Jet(1);
            if (j0 == null || j1 == null) { Check("Steam Kettle jets armed at the rail (x " + kx + ")", false); continue; }
            StepUntil(() => j0.State == AttackHazard.Phase.Live, 2f);
            var seen = new HashSet<Sprite>();
            string where = side < 0 ? "left rail" : side > 0 ? "right rail" : "middle";
            float worstSquash = 0f, railPast = 0f, puffWide = 0f, tellFlare = 0f, reach = 9f;
            bool tipDrawn = false, puffUnder = true;
            tellFlare = AttackJet.FlareSize * 1.1f;   // the tell's last, biggest flare (stage 2 of an art jet: PlaceNozzle)
            var fade = new List<float>(); bool fadeEnabled = true;
            for (int k = 0; k < 60 && (j0.State != AttackHazard.Phase.Off); k++)
            {
                Hold();
                EliteSystem.Step(Dt);
                if (j0.State == AttackHazard.Phase.Off) break;
                foreach (var j in new[] { j0, j1 })
                {
                    tipDrawn |= j.TipRenderer.enabled;
                    if (j.BodyRenderer.enabled && j.NozzleRenderer.enabled) puffUnder &= j.NozzleRenderer.sortingOrder < j.BodyRenderer.sortingOrder;
                }
                if (j0.State == AttackHazard.Phase.After) { fade.Add(j0.BodyRenderer.color.a); fadeEnabled &= j0.BodyRenderer.enabled; }
                var spr = j0.BodyRenderer.sprite;
                if (spr != null && j0.BodyRenderer.enabled) seen.Add(spr);
                if (j0.State == AttackHazard.Phase.Live && k == 3)
                {
                    foreach (var j in new[] { j0, j1 })
                    {
                        var sc = j.BodyRenderer.transform.localScale;
                        worstSquash = Mathf.Max(worstSquash, Mathf.Max(sc.x / sc.y, sc.y / sc.x));
                        if (j.NozzleRenderer.sprite != null) puffWide = Mathf.Max(puffWide, j.NozzleRenderer.sprite.bounds.size.x * j.NozzleRenderer.transform.localScale.x);
                        // how far the art's billow (SteamBillowShare of its length) reaches along the jet, as a share of the hit length
                        reach = Mathf.Min(reach, AttackArt.SpireJetContentPx / AttackArt.PixelsPerUnit * AttackJet.SteamBillowShare * sc.y / j.Length);
                        Vector2 end = j.Origin + AttackJet.Dir(j.AimDirection) * j.Length;
                        if (k == 3 && j == j0) Debug.Log("[SPE] info steam at " + where + ": kettle x " + kx.ToString("0.00") + ", rail " + BossRails.DrawnInnerEdge.ToString("0.00") + ", cone ends x " + end.x.ToString("0.00") + " / " + (j1.Origin.x + AttackJet.Dir(j1.AimDirection).x * j1.Length).ToString("0.00") + ", length " + j.Length.ToString("0.00"));
                        railPast = Mathf.Max(railPast, Mathf.Abs(end.x) - BossRails.DrawnInnerEdge);
                    }
                }
            }
            Check("Steam Kettle at the " + where + ": the live steam plays " + seen.Count + " different frames (>= 7 in .6 s)", seen.Count >= 7);
            Check("... its plume is not squashed (x:y scale " + worstSquash.ToString("0.00") + " <= 1.6) and its billow reaches the hit shape's far edge (" + reach.ToString("0.00") + " of the hit length, 1 +- .02)", worstSquash <= 1.6f && Mathf.Abs(reach - 1f) <= .02f);
            Check("... it is one drawing: no splash sprite on the far end, live or fading (" + (tipDrawn ? "drawn" : "never drawn") + "), and the vent puff sits UNDER the plume (" + puffUnder + "), smaller than the tell's last flare (" + puffWide.ToString("0.00") + " u < " + tellFlare.ToString("0.00") + " u)",
                  !tipDrawn && puffUnder && puffWide > .1f && puffWide < tellFlare * .8f);
            Check("... no cone's centre line ends more than " + SteamVentAttack.RailSlack.ToString("0.00") + " u past the rail (" + railPast.ToString("0.00") + " u past it)", railPast <= SteamVentAttack.RailSlack + .02f);
            bool falling = fade.Count >= 5 && fade[0] >= .4f && fade[0] <= .65f && fade[fade.Count - 1] < fade[0];
            for (int i = 1; i < fade.Count; i++) if (fade[i] > fade[i - 1] + 1e-4f) falling = false;
            Check("... it thins out over " + AttackJet.SteamFadeSeconds.ToString("0.00") + " s: " + fade.Count + " samples falling smoothly from " + (fade.Count > 0 ? fade[0].ToString("0.00") : "-") + " to " + (fade.Count > 0 ? fade[fade.Count - 1].ToString("0.00") : "-") + ", drawn throughout (no blink)", falling && fadeEnabled);
            StepUntil(() => j0.State == AttackHazard.Phase.Off, 1f);
            Check("... and when it ends the renderers are off and the colour is back to opaque white (the pool reuses them)", !j0.BodyRenderer.enabled && j0.BodyRenderer.color.a > .99f && !j0.TipRenderer.enabled && !j0.NozzleRenderer.enabled);
            EliteSystem.Clear();
        }
    }

    // The texture's pixels with row 0 at the TOP of the picture (GetPixels32 starts at the bottom row).
    static Color32[] FromTop(Texture2D tex)
    {
        var src = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        var dst = new Color32[src.Length];
        for (int y = 0; y < h; y++) System.Array.Copy(src, (h - 1 - y) * w, dst, y * w, w);
        return dst;
    }

    // Opaque-ish pixels (alpha > 24) within 6 px of the rect's border, as a short label ("" when clear).
    static string Clipped(Color32[] px, int w, int x0, int y0, int cw, int ch)
    {
        string s = "";
        for (int y = 0; y < ch && s.Length < 3; y++)
            for (int x = 0; x < cw; x++)
            {
                bool edge = x < 6 || x >= cw - 6 || y < 6 || y >= ch - 6;
                if (edge && px[(y0 + y) * w + x0 + x].a > 24) { s += (x < 6 ? "L" : x >= cw - 6 ? "R" : y < 6 ? "T" : "B"); break; }
            }
        return s;
    }

    // The widest free stretch at height y of two footprints together.
    static float Free2(AttackShape a, AttackShape b, float y, float rail)
    {
        float best = 0f, run = 0f;
        for (float x = -rail; x <= rail + 1e-4f; x += .05f)
        {
            var p = new Vector2(x, y);
            if (a.Touches(p, 0f) || b.Touches(p, 0f)) run = 0f;
            else { run += .05f; if (run > best) best = run; }
        }
        return best;
    }

    // ---- Gale Vane: the gust band ------------------------------------------------------------------

    static void Gust()
    {
        Fresh();
        string castLog = "";
        var e = InPlay("spire_elite_gale_vane", new Vector2(0f, 3.2f));
        var gust = (GustBandAttack)e.Attack;
        float rail = BossRails.DrawnInnerEdge;
        var lanes = new List<float>();
        float worstGap = 99f;
        bool hitOutside = true, hitInGap = true, crossed = true;
        for (int cast = 0; cast < 4; cast++)
        {
            e.AttackCooldown = 99f;
            Step(.3f);
            StartTell(e);
            var band = gust.Band(0);
            if (band == null) { Check("Gale Vane cast " + cast + " armed", false); break; }
            lanes.Add(band.GapX);
            bool rowSeen = false;
            castLog += gust.Casts + " ";
            if (cast == 0) Check("Gale Vane: the band's outline is dotted from the first frame of the tell (" + gust.TellSeconds.ToString("0.0") + " s), the gap is " + band.GapWidth.ToString("0.0") + " u",
                                 e.Telling && band.State == AttackHazard.Phase.Tell && gust.TellSeconds >= .85f && band.GapWidth >= AttackWave.MinGap && AttackPreview.ActiveCount >= 1);
            StepUntil(() => band.State == AttackHazard.Phase.Live, 3f);
            for (int k = 0; k < 120 && band.State == AttackHazard.Phase.Live; k++)
            {
                Hold();
                EliteSystem.Step(Dt);
                worstGap = Mathf.Min(worstGap, WidestFree(band.Footprint, band.Y, rail));
                if (Mathf.Abs(band.Y - pilot.position.y) < .12f)
                {
                    rowSeen = true;
                    bool offGap = Mathf.Abs(pilot.position.x - band.GapX) > band.GapWidth * .5f + .4f;
                    hitOutside &= !offGap || band.Footprint.Touches(pilot.position, .3f);
                    hitInGap &= Mathf.Abs(pilot.position.x - band.GapX) > band.GapWidth * .5f - .4f || !band.Footprint.Touches(pilot.position, .3f);
                    if (cast == 0 || cast == 1) { var p0 = pilot.position; pilot.position = new Vector3(band.GapX, p0.y, 0f); hitInGap &= !band.Footprint.Touches(pilot.position, .3f); pilot.position = p0; }
                }
            }
            StepUntil(() => !e.Acting && band.State == AttackHazard.Phase.Off, 6f);
            crossed &= rowSeen;
        }
        Check("the gap walks a lane a cast: left, centre, right, centre (" + string.Join(", ", lanes.ConvertAll(x => x.ToString("0.0"))) + "; casts " + castLog + ")",
              lanes.Count == 4 && lanes[0] < -.5f && Mathf.Abs(lanes[1]) < .1f && lanes[2] > .5f && Mathf.Abs(lanes[3]) < .1f);
        Check("a free gap of >= 1.4 u through the band (worst " + worstGap.ToString("0.00") + " u)", worstGap >= 1.4f);
        Check("the band falls through the pilot's row (" + crossed + "): it hits a pilot who stands off the gap and spares one in it", crossed && hitOutside && hitInGap);
        Check("the FR1 lead was shown (" + AttackPreview.TooShort + " too short)", AttackPreview.TooShort == 0);

        Fresh();
        e = InPlay("spire_elite_gale_vane", new Vector2(0f, 3.2f));
        gust = (GustBandAttack)e.Attack;
        e.TakeHit(EliteDamage.Teleport, e.Position, 1);
        Step(.5f);
        e.AttackCooldown = 99f;
        StartTell(e);
        Check("phase 2: two bands, the second " + GustBandAttack.GustDelay + " s later with its gap in line (" + gust.Bands + ")",
              gust.Bands == 2 && gust.Band(1) != null && Mathf.Approximately(gust.Gap(0), gust.Gap(1)) && Mathf.Abs(gust.Band(1).TellSeconds - gust.Band(0).TellSeconds - GustBandAttack.GustDelay) < .02f);
        StepUntil(() => !e.Acting, 8f);
        Fresh();
        e = InPlay("spire_elite_gale_vane", new Vector2(0f, 3.2f));
        gust = (GustBandAttack)e.Attack;
        e.TakeHit(EliteDamage.Teleport, e.Position, 2);
        Step(.5f);
        if (e != null && e.State != EliteState.Dead)
        {
            e.AttackCooldown = 99f;
            StartTell(e);
            Check("last heart: the second band's gap is one lane over (" + (gust.Bands == 2 ? gust.Gap(0).ToString("0.0") + " -> " + gust.Gap(1).ToString("0.0") : "-") + ")",
                  gust.Bands == 2 && Mathf.Abs(gust.Gap(0) - gust.Gap(1)) > .8f && GustBandAttack.GustDelay >= 1.1f);
        }
        Fresh();
        e = InPlay("spire_elite_gale_vane", new Vector2(0f, 3.2f));
        StartTell(e);
        Kill(e);
        Step(.2f);
        Check("a Gale Vane killed in its tell takes its band with it", AttackPreview.ActiveCount == 0 && AttackHazard.ActiveCount == 0);
    }

    // ---- Arc Rigger: the span -----------------------------------------------------------------------

    // The widest free stretch of x where NEITHER footprint reaches, each read at its own row.
    static float FreeBoth(AttackShape a, float ya, AttackShape b, float yb, float rail)
    {
        float best = 0f, run = 0f;
        for (float x = -rail; x <= rail + 1e-4f; x += .05f)
        {
            if (a.Touches(new Vector2(x, ya), 0f) || b.Touches(new Vector2(x, yb), 0f)) run = 0f;
            else { run += .05f; if (run > best) best = run; }
        }
        return best;
    }

    static void Span()
    {
        float rail = BossRails.DrawnInnerEdge;
        Fresh();
        var e = InPlay("spire_elite_arc_rigger", new Vector2(0f, 3.2f));
        var arc = (ArcSpanAttack)e.Attack;
        pilot.position = new Vector3(.4f, -2.5f, 0f);
        StartTell(e);
        var span = arc.Span(0);
        Check("Arc Rigger: a span is armed, its footprint dotted from the first frame of the tell (" + arc.TellSeconds.ToString("0.0") + " s), held still",
              e.Telling && span != null && span.State == AttackHazard.Phase.Tell && arc.TellSeconds >= .85f && arc.HoldsDuringTell && AttackPreview.ActiveCount >= 1);
        float cx = (span.PostA.x + span.PostB.x) * .5f;
        Check("the span hangs over the lane the pilot was in when the tell started (centre " + cx.ToString("0.00") + ", pilot at .4)", Mathf.Abs(cx - .25f) < .6f && span.Length >= 1.5f);
        Vector2 a0 = span.PostA, b0 = span.PostB;
        pilot.position = new Vector3(-1.5f, -4f, 0f);
        for (int k = 0; k < 15; k++) { Hold(); EliteSystem.Step(Dt); }
        Check("... and it does not follow him (the posts are where they were)", Mathf.Approximately(span.PostA.x, a0.x) && Mathf.Approximately(span.PostB.x, b0.x));
        StepUntil(() => span.State == AttackHazard.Phase.Live, 3f);
        bool posts = span.PostPlanted(0) && span.PostPlanted(1);
        float lane = 99f, leftFree = 99f, rightFree = 99f;
        for (int k = 0; k < 15; k++)
        {
            Hold(); EliteSystem.Step(Dt);
            float yy = span.PostA.y;
            lane = Mathf.Min(lane, WidestFree(span.Footprint, yy, rail));
            leftFree = Mathf.Min(leftFree, Mathf.Min(span.PostA.x, span.PostB.x) - span.Spec.postRadius + rail);
            rightFree = Mathf.Min(rightFree, rail - Mathf.Max(span.PostA.x, span.PostB.x) - span.Spec.postRadius);
        }
        Check("live: both posts planted and the arc burns between them (" + (posts ? "planted" : "not planted") + "); a lane of " + leftFree.ToString("0.00") + " u on its left and " + rightFree.ToString("0.00") + " u on its right stays free (>= 1.55)",
              span.State == AttackHazard.Phase.Live && posts && lane >= 1.5f && leftFree >= 1.54f && rightFree >= 1.54f);
        Check("a post is a shootable target on a trigger collider (its hit body carries the hazard's marker)", span.PostCollider(0).isTrigger && span.PostCollider(0).GetComponent<AttackHazardHitbox>() != null &&
              span.PostCollider(0).GetComponent<IShipAttackTarget>() != null && span.PostCollider(0).CompareTag("Enimey"));
        span.PostCollider(1).GetComponent<IShipAttackTarget>().TakeShipAttack(0, 1f, span.PostB);
        EliteSystem.Step(Dt);
        Check("shooting a post cuts the arc (cut " + span.Cut + ", " + span.State + ") and both posts are gone", span.Cut && span.State != AttackHazard.Phase.Live && !span.PostPlanted(0) && !span.PostPlanted(1));
        StepUntil(() => !e.Acting && AttackHazard.ActiveCount == 0, 6f);
        Check("the FR1 lead was shown (" + AttackPreview.TooShort + " too short)", AttackPreview.TooShort == 0);

        // a pilot who just stands there is caught by the span on his row
        Fresh(.25f);
        e = InPlay("spire_elite_arc_rigger", new Vector2(0f, 3.2f));
        arc = (ArcSpanAttack)e.Attack;
        pilot.position = new Vector3(.2f, -3.2f, 0f);
        StartTell(e);
        span = arc.Span(0);
        bool caught = false;
        float yAt = span.PostA.y;
        for (int k = 0; k < 150 && span != null && span.State != AttackHazard.Phase.Off; k++)
        {
            Hold(); EliteSystem.Step(Dt);
            if (span.State == AttackHazard.Phase.Live && span.Footprint.Touches(pilot.position, .3f)) caught = true;
        }
        Check("a pilot who stands still in the lane is caught by the span on his row (scroll " + EliteSystem.Scroll.ToString("0.0") + " u/s, span first at y " + yAt.ToString("0.0") + ")", caught);

        // phase 2: a second span a row lower, shifted to the side with more room: the far side stays free in BOTH rows
        Fresh();
        e = InPlay("spire_elite_arc_rigger", new Vector2(0f, 3.2f));
        arc = (ArcSpanAttack)e.Attack;
        e.TakeHit(EliteDamage.Teleport, e.Position, 1);
        Step(.5f);
        e.AttackCooldown = 99f;
        StartTell(e);
        bool two = arc.Spans == 2 && arc.Span(0) != null && arc.Span(1) != null;
        float both = two ? FreeBoth(arc.Span(0).Footprint, arc.Span(0).PostA.y, arc.Span(1).Footprint, arc.Span(1).PostA.y, rail) : 0f;
        Check("phase 2: two spans (" + arc.Spans + "), one row lower and to the other side; a lane of " + both.ToString("0.00") + " u is free of BOTH", two && both >= 1.5f &&
              arc.Span(0).PostA.y > arc.Span(1).PostA.y && Mathf.Abs((arc.Span(0).PostA.x + arc.Span(0).PostB.x) - (arc.Span(1).PostA.x + arc.Span(1).PostB.x)) > .2f);
        StepUntil(() => !e.Acting && AttackHazard.ActiveCount == 0, 9f);
        Fresh();
        e = InPlay("spire_elite_arc_rigger", new Vector2(0f, 3.2f));
        StartTell(e);
        Kill(e);
        Step(.2f);
        Check("an Arc Rigger killed in its tell takes its posts with it", AttackPreview.ActiveCount == 0 && AttackHazard.ActiveCount == 0);
    }

    // ---- Rivet Press: the stamp ---------------------------------------------------------------------

    static void Stamp()
    {
        float rail = BossRails.DrawnInnerEdge;
        Fresh();
        var e = InPlay("spire_elite_rivet_press", new Vector2(0f, 3.2f));
        var st = (RivetStampAttack)e.Attack;
        var used = new List<string>();
        float worst = 99f;
        for (int cast = 0; cast < 4; cast++)
        {
            e.AttackCooldown = 99f;
            Step(.3f);
            StartTell(e);
            if (cast == 0)
                Check("Rivet Press: " + st.Armed + " lane strikes armed in the first frame of the tell, each glyph and column outline shown (" + AttackPreview.ActiveCount + " outlines), tell " + st.TellSeconds.ToString("0.0") + " s",
                      e.Telling && st.Armed == 3 && st.Lanes >= 2 && AttackPreview.ActiveCount >= 3 && st.TellSeconds >= .85f && st.HoldsDuringTell);
            var xs = new List<float>();
            var lockedX = new List<float>();
            for (int i = 0; i < st.Armed; i++) { xs.Add(st.Stamp(i).LaneX); lockedX.Add(st.Stamp(i).LaneX); }
            pilot.position = new Vector3(-1.8f, -4.8f, 0f);
            Step(.4f);
            bool still = true;
            for (int i = 0; i < st.Armed; i++) still &= Mathf.Approximately(st.Stamp(i).LaneX, lockedX[i]);
            if (cast == 0) Check("... the lanes are locked (they did not move with the pilot)", still);
            var order = new List<float>();
            var seen = new HashSet<int>();
            for (float t = 0f; t < 6f && e.Acting || t < 3f; t += Dt)
            {
                Hold();
                EliteSystem.Step(Dt);
                for (int i = 0; i < st.Armed; i++)
                {
                    var s = st.Stamp(i);
                    if (s != null && s.State == AttackHazard.Phase.Live && seen.Add(i)) order.Add(s.LaneX);
                }
                if (seen.Count >= st.Armed && !e.Acting) break;
            }
            var distinct = new HashSet<int>();
            foreach (float x in lockedX) distinct.Add(Mathf.RoundToInt(x * 10f));
            // the corridor between two struck lanes' columns: lane spacing minus a column's width
            var lanesUsed = new List<float>(); foreach (float x in lockedX) if (!lanesUsed.Exists(l => Mathf.Abs(l - x) < .05f)) lanesUsed.Add(x);
            lanesUsed.Sort();
            for (int i = 1; i < lanesUsed.Count; i++) worst = Mathf.Min(worst, lanesUsed[i] - lanesUsed[i - 1] - 2f * StrikeSpec.Standard(7).hitHalf);
            used.Add(string.Join("/", lockedX.ConvertAll(x => x.ToString("0.0"))) + " struck " + order.Count + " free " + (st.Lanes - lanesUsed.Count));
            Check("cast " + (cast + 1) + ": " + order.Count + " columns, in the order the tell ticked, from " + lanesUsed.Count + " of " + st.Lanes + " lanes: one lane is never struck", order.Count == 3 && lanesUsed.Count <= st.Lanes - 1);
            StepUntil(() => !e.Acting, 5f);
            pilot.position = new Vector3(0f, -2.5f, 0f);
        }
        Check("the casts rotate (" + string.Join(" | ", used) + ")", used.Count == 4 && new HashSet<string>(used).Count >= 3);
        Check("the corridor between struck columns is >= 1.4 u (worst " + worst.ToString("0.00") + " u), a stamp's gap " + st.Gap.ToString("0.00") + " s >= " + SpireFlight.MinGap, worst >= 1.4f && st.Gap >= SpireFlight.MinGap);
        Check("the FR1 lead was shown (" + AttackPreview.TooShort + " too short)", AttackPreview.TooShort == 0);
        Fresh();
        e = InPlay("spire_elite_rivet_press", new Vector2(0f, 3.2f));
        e.TakeHit(EliteDamage.Teleport, e.Position, 1);
        Step(.5f);
        e.AttackCooldown = 99f;
        StartTell(e);
        st = (RivetStampAttack)e.Attack;
        Check("phase 2: four stamps (" + st.Armed + ")", st.Armed == 4);
        StepUntil(() => !e.Acting, 8f);
        Fresh();
        e = InPlay("spire_elite_rivet_press", new Vector2(0f, 3.2f));
        StartTell(e);
        Kill(e);
        Step(.2f);
        Check("a Rivet Press killed in its tell takes its stamps with it", AttackPreview.ActiveCount == 0 && AttackHazard.ActiveCount == 0);
    }

    // ---- no coin flips: the same sequence whatever the seed ----------------------------------------------

    static List<int> TellLog(string key, int seed, float seconds, System.Func<EliteShip, int> read)
    {
        Fresh(.25f);
        Random.InitState(seed);
        var e = EliteShip.CreateInPlay(EliteCatalog.Find(key), new Vector2(0f, 3f));
        e.EscapeLeft = 0f;
        e.EngageLeft = 9999f;
        var log = new List<int>();
        bool was = false;
        for (float t = 0f; t < seconds; t += Dt)
        {
            pilot.position = new Vector3(0f, -2.5f, 0f);
            EliteSystem.Step(Dt);
            if (e == null || e.State == EliteState.Dead) break;
            bool tell = e.Telling;
            if (tell && !was) log.Add(read(e));
            was = tell;
        }
        return log;
    }

    static bool Same(List<int> a, List<int> b, int atLeast)
    {
        int n = Mathf.Min(a.Count, b.Count);
        if (n < atLeast) return false;
        for (int i = 0; i < n; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static void Determinism()
    {
        var a = TellLog("spire_elite_carillon", 11, 70f, e => Mathf.RoundToInt(((TollAttack)e.Attack).GapAngle(0)));
        var b = TellLog("spire_elite_carillon", 987, 70f, e => Mathf.RoundToInt(((TollAttack)e.Attack).GapAngle(0)));
        Check("Carillon: the same cracks in the same order whatever the seed (" + string.Join(",", a) + " / " + string.Join(",", b) + ")", Same(a, b, 4));
        a = TellLog("spire_elite_gale_vane", 5, 50f, e => Mathf.RoundToInt(((GustBandAttack)e.Attack).Gap(0) * 10f));
        b = TellLog("spire_elite_gale_vane", 4242, 50f, e => Mathf.RoundToInt(((GustBandAttack)e.Attack).Gap(0) * 10f));
        Check("Gale Vane: the same gap lanes in the same order whatever the seed (" + string.Join(",", a) + " / " + string.Join(",", b) + ")", Same(a, b, 4));
        a = TellLog("spire_elite_rivet_press", 3, 50f, e => Mathf.RoundToInt(((RivetStampAttack)e.Attack).Stamp(0).LaneX * 10f));
        b = TellLog("spire_elite_rivet_press", 777, 50f, e => Mathf.RoundToInt(((RivetStampAttack)e.Attack).Stamp(0).LaneX * 10f));
        Check("Rivet Press: the same first lanes in the same order whatever the seed (" + string.Join(",", a) + " / " + string.Join(",", b) + ")", Same(a, b, 4));
    }

    // ---- allocations ------------------------------------------------------------------------------------

    static void Allocations()
    {
        string[][] groups =
        {
            new[] { "spire_elite_gale_vane", "spire_elite_arc_rigger", "spire_elite_rivet_press" },
            new[] { "spire_elite_carillon", "spire_elite_steam_kettle" },
        };
        foreach (var g in groups)
        {
            Fresh(.1f);
            pilot.position = new Vector3(0f, -2.5f, 0f);
            var ships = new List<EliteShip>();
            for (int i = 0; i < g.Length; i++) ships.Add(InPlay(g[i], new Vector2(-1.4f + i * 1.4f, .5f + i * .4f)));
            foreach (var s in ships) s.AttackCooldown = 0f;
            Step(10f);
            foreach (var s in ships) s.AttackCooldown = 0f;
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 90; i++)
            {
                pilot.position = new Vector3(Mathf.Sin(i * .05f), -2.5f, 0f);
                EliteSystem.Step(Dt);
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Check("zero per-frame allocations stepping " + string.Join(", ", g) + " (" + allocated + " bytes over 90 frames)", allocated == 0);
        }
    }
}
