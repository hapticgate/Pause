using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// The elites' boosted exits (EliteShip.Exit.cs; docs/enemy-behaviours.md, "Escape boost"):
//   * every exit of every elite of every world: the spool-up plays (the nozzle flares, the squash, the spool SFX), then it is
//     off the screen within the exit's ExitSeconds, no contact from ignition and a target only while on screen, never over the HUD band but on the straight
//     climb off the top, never under the view's bottom; ESCAPED once, the flat penalty once;
//   * a blow-by never touches the pilot (its hull stays clear, nothing hits them, the pilot's hearts are untouched);
//   * a PAUSE (no step) holds the exit where it is, and it picks up and finishes on time;
//   * the pick follows the personality (heavy hulls never loop or blow by; agile ones vary; a danger card leaves only ToCamera);
//   * a dive on a ground world brings its shadow in under it (Space has none);
//   * nothing allocates while it flies.
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites EliteExitTest
//   Preview (unity-tests.yml preview=EliteExitTest.Strip): elite_boost_exits_v1.png, 4 key frames of each exit, to $SHOWCASE_DIR.
public static class EliteExitTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[EXT] PASS  " : "[EXT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 30f;
    static Transform pilot;
    static readonly EliteExit[] Kinds = { EliteExit.ToCamera, EliteExit.BlowBy, EliteExit.DiveLoop, EliteExit.Afterburner };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            EliteCatalog.Reload();
            EveryExitEveryElite();
            BlowByNeverTouchesThePilot();
            PauseHolds();
            EscapedOnce();
            PicksByPersonality();
            DiveShadow();
            NoAllocations();
        }
        finally { Cleanup(); }
        Debug.Log("[EXT] failures: " + fails);
        return fails;
    }

    static void Cleanup()
    {
        EliteShip.ForcedExit = EliteExit.None;
        EliteDirector.WorldOverride = -1;
        EliteFight.Reset();
        EliteSystem.Clear();
        EliteSystem.PlayerOverride = null;
        LandingSites.Override = null;
        RunScore.EndRun(RunScore.RunId);
        buttonClicks.playerDied = false;
        moveBackGround.speed = 0f;
    }

    static Camera Fresh(int world = 1)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RunScore.EndRun(RunScore.RunId);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .05f;
        collisionDetection.lifeCounter = 0;
        collisionDetection.atomCheck = false;
        collisionDetection.cloakTimer = 0f;
        PlayerInvuln.Reset();
        RunScore.BeginRun(true, true);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.5f;
        cam.aspect = 9f / 19.5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        LandingSites.Override = null;
        EliteFight.Reset();
        EliteShip.ForcedExit = EliteExit.None;
        Random.InitState(4242);
        return cam;
    }

    static bool Alive(EliteShip e) => e != null && e.State != EliteState.Dead;

    static EliteShip Launch(EliteDef def, EliteExit kind, Vector2 at)
    {
        EliteShip.ForcedExit = kind;
        RunScore.OnElite(Vector3.zero, ScoreRules.EliteEscapePenalty * 3);
        var e = EliteShip.CreateInPlay(def, at);
        e.AttackCooldown = 999f;
        e.EngageLeft = 0f;
        return e;
    }

    // ---- 1. every exit, every elite -----------------------------------------------------

    struct Flight
    {
        public bool spooled, squashed, stretched, reachable, overBand, underView, rail, escaped;
        public float boostSeconds, minPilot, zoneTop;
        public int escapes, cb;
        public long lost;
    }

    static Flight Fly(EliteShip e, EliteExit kind)
    {
        var f = new Flight { minPilot = 99f, boostSeconds = -1f, zoneTop = e.ZoneTop };
        int escapes = EliteShip.Escapes, cbs = 0;
        System.Action<EliteShip, int> cb = (s, n) => { if (s == e) cbs++; };
        EliteShip.EscapedCb += cb;
        long before = RunScore.Total;
        float boostT = 0f;
        var def = e.Def;
        float half = EliteSystem.ViewHalfWidth, top = EliteSystem.ViewTop, bottom = EliteSystem.ViewBottom;
        for (int i = 0; i < 30 * 6 && Alive(e); i++)
        {
            EliteSystem.Step(Dt);
            if (!Alive(e)) break;
            Vector2 p = e.Position;
            if (e.EscapeSpooling)
            {
                f.spooled = true;
                if (e.ExitAlong < .95f) f.squashed = true;
            }
            else if (e.EscapeBoosting)
            {
                if (boostT == 0f && e.ExitAlong > 1.1f) f.stretched = true;
                boostT += Dt;
                // (never a body to fly into or crash; a target only while on screen at play size: EliteHittableTest kills it there)
                if (e.ContactLive || e.Collider.enabled != e.Hittable) f.reachable = true;
                int q = e.QuartersLeft;
                if (!e.Hittable && (e.TakeHit(EliteDamage.PlayerWeapon, p) || e.QuartersLeft != q)) f.reachable = true;
                bool onScreen = Mathf.Abs(p.x) < half && p.y < top;
                // over the HUD band only on a straight climb off the top
                if (onScreen && p.y > f.zoneTop + .05f)
                {
                    bool climb = (kind == EliteExit.Afterburner || kind == EliteExit.DiveLoop) && Mathf.Abs(e.Velocity.x) <= .25f * Mathf.Abs(e.Velocity.y) && e.Velocity.y > 0f;
                    if (!climb) f.overBand = true;
                }
                if (p.y < bottom) f.underView = true;
                f.minPilot = Mathf.Min(f.minPilot, Vector2.Distance(p, pilot.position));
            }
        }
        EliteShip.EscapedCb -= cb;
        f.escaped = !Alive(e);
        f.boostSeconds = boostT;
        f.escapes = EliteShip.Escapes - escapes;
        f.cb = cbs;
        f.lost = before - RunScore.Total;
        return f;
    }

    static void EveryExitEveryElite()
    {
        var worlds = new HashSet<int>();
        int runs = 0, bad = 0;
        float[] xs = { -1.3f, 0f, 1.5f };
        foreach (var def in EliteCatalog.All)
        {
            worlds.Add(def.WorldIndex);
            for (int k = 0; k < Kinds.Length; k++)
            {
                var kind = Kinds[k];
                Fresh(Mathf.Max(0, def.WorldIndex));
                int spools = EliteShip.Spools, flares = EliteShip.SpoolFlares, sfxSpool = EliteExitSfx.Spools, sfxWhoosh = EliteExitSfx.Whooshes;
                var e = Launch(def, kind, new Vector2(xs[(runs + k) % xs.Length], 1.2f));
                int nozzles = Mathf.Min(e.NozzleCount, 4);
                var f = Fly(e, kind);
                runs++;
                string w = def.key + " " + kind + ": ";
                float bound = EliteShip.ExitSeconds(kind) + Dt * 1.5f;
                bool ok = f.spooled && f.squashed && f.stretched && EliteShip.Spools == spools + 1 && EliteShip.SpoolFlares - flares == nozzles
                          && EliteExitSfx.Spools == sfxSpool + 1 && EliteExitSfx.Whooshes == sfxWhoosh + 1
                          && f.escaped && f.boostSeconds <= bound && !f.reachable && !f.overBand && !f.underView
                          && f.escapes == 1 && f.cb == 1 && f.lost == ScoreRules.EliteEscapePenalty;
                if (!ok)
                {
                    bad++;
                    Check(w + "spool " + f.spooled + "/squash " + f.squashed + "/stretch " + f.stretched + " (spools +" + (EliteShip.Spools - spools) + ", flares +" + (EliteShip.SpoolFlares - flares) + " of " + nozzles +
                          ", sfx +" + (EliteExitSfx.Spools - sfxSpool) + "/+" + (EliteExitSfx.Whooshes - sfxWhoosh) + "); off in " + f.boostSeconds.ToString("0.00") + " s (bound " + bound.ToString("0.00") +
                          ", gone " + f.escaped + "); reachable " + f.reachable + "; over the band " + f.overBand + "; under the view " + f.underView +
                          "; escapes " + f.escapes + ", callbacks " + f.cb + ", lost " + f.lost, false);
                }
            }
        }
        Check("every exit of every elite (" + runs + " flights, " + worlds.Count + " worlds incl. Space): spool-up, off the screen in time, out of reach, clear of the HUD band, ESCAPED once (" + bad + " bad)",
              bad == 0 && worlds.Contains(0) && worlds.Count >= 7);
        foreach (var kind in Kinds)
            Check(kind + " takes " + EliteShip.ExitSeconds(kind) + " s (0.8 - 1.4)", EliteShip.ExitSeconds(kind) >= .8f && EliteShip.ExitSeconds(kind) <= 1.4f);
        Check("the spool-up is a short beat (" + EliteShip.EscapeSpoolSeconds + " s)", EliteShip.EscapeSpoolSeconds >= .2f && EliteShip.EscapeSpoolSeconds <= .3f);
    }

    // ---- 2. the blow-by never touches the pilot ---------------------------------------------

    static void BlowByNeverTouchesThePilot()
    {
        int checkedRuns = 0;
        float worst = 99f;
        bool hurt = false, allBlowBy = true;
        foreach (var key in new[] { "verdant_elite_leafblade", "ember_elite_coalrunner", "space_elite_rift_lancer", "desert_elite_scorpion_walker", "storm_elite_rod_dancer" })
        {
            var def = EliteCatalog.Find(key);
            if (def == null) continue;
            foreach (float px in new[] { -2f, 0f, 2f })
                foreach (float ex in new[] { -1.5f, 0f, 1.5f })
                {
                    Fresh(Mathf.Max(0, def.WorldIndex));
                    pilot.position = new Vector3(px, -3.2f, 0f);
                    int lives = collisionDetection.lifeCounter;
                    var e = Launch(def, EliteExit.BlowBy, new Vector2(ex, 1.6f));
                    var f = Fly(e, EliteExit.BlowBy);
                    allBlowBy &= e.Exit == EliteExit.BlowBy;
                    float clear = def.hullRadius + EliteShip.PilotRadius + .3f;
                    worst = Mathf.Min(worst, f.minPilot - clear);
                    hurt |= collisionDetection.lifeCounter != lives || f.reachable;
                    checkedRuns++;
                }
        }
        Check("a blow-by passes the pilot's side and never touches them (" + checkedRuns + " passes, closest margin " + worst.ToString("0.00") + " u past both hulls + .3)", checkedRuns > 0 && worst >= 0f && allBlowBy);
        Check("... the pilot loses nothing and nothing can hit it on the way", !hurt);
    }

    // ---- 3. PAUSE holds it ------------------------------------------------------------------

    static void PauseHolds()
    {
        foreach (var kind in Kinds)
        {
            Fresh(1);
            var def = EliteCatalog.Find("frost_elite_rimebreaker") ?? EliteCatalog.All[0];
            var e = Launch(def, kind, new Vector2(.4f, 1.2f));
            for (int i = 0; i < 60 && Alive(e) && e.ExitClock < EliteShip.ExitSeconds(kind) * .35f; i++) EliteSystem.Step(Dt);
            Vector2 at = e.Position;
            float clock = e.ExitClock, scale = e.ExitScale, rot = e.ArtRotation;
            int live = EliteSystem.Fx.LiveCount, spawned = EliteSystem.Fx.Spawned;
            // the PAUSE: the world's clock stands still (Time.deltaTime 0: EliteDirector does not step, or steps 0)
            for (int i = 0; i < 45; i++) EliteSystem.Step(0f);
            bool held = Alive(e) && e.Position == at && e.ExitClock == clock && e.ExitScale == scale && e.ArtRotation == rot &&
                        EliteSystem.Fx.LiveCount == live && EliteSystem.Fx.Spawned == spawned;
            Check(kind + ": a PAUSE holds it mid-exit (at " + at + ", " + clock.ToString("0.00") + " s in, its streaks frozen)", held);
            float t = 0f;
            for (int i = 0; i < 90 && Alive(e); i++) { EliteSystem.Step(Dt); t += Dt; }
            Check(kind + ": ... and it picks up and is gone on time (" + (clock + t).ToString("0.00") + " s of boost)", !Alive(e) && clock + t <= EliteShip.ExitSeconds(kind) + Dt * 1.5f);
        }
    }

    // ---- 4. ESCAPED once ------------------------------------------------------------------------

    static void EscapedOnce()
    {
        Fresh(2);
        var def = EliteCatalog.Find("verdant_elite_resin_warden") ?? EliteCatalog.All[0];
        var popups = new List<int>();
        System.Action<int, Vector3, RunScore.Source> sc = (p, at, s) => { if (s == RunScore.Source.Escape) popups.Add(p); };
        RunScore.Scored += sc;
        int escapes = EliteShip.Escapes;
        var e = Launch(def, EliteExit.DiveLoop, new Vector2(0f, 1f));
        long before = RunScore.Total;
        for (int i = 0; i < 30 * 4; i++) EliteSystem.Step(Dt);
        RunScore.Scored -= sc;
        Check("ESCAPED is awarded once (" + (EliteShip.Escapes - escapes) + " escapes, " + popups.Count + " popups, -" + (before - RunScore.Total) + ")",
              !Alive(e) && EliteShip.Escapes == escapes + 1 && popups.Count == 1 && before - RunScore.Total == ScoreRules.EliteEscapePenalty);
        // a boss arriving mid-spool does not charge it twice
        Fresh(2);
        var b = Launch(def, EliteExit.Afterburner, new Vector2(0f, 1f));
        EliteSystem.Step(Dt);
        long b0 = RunScore.Total;
        b.DismissForBoss();
        for (int i = 0; i < 30 * 3; i++) EliteSystem.Step(Dt);
        Check("... a boss arriving through the spool does not restart or double it", !Alive(b) && b0 - RunScore.Total == ScoreRules.EliteEscapePenalty);
    }

    // ---- 5. the pick ------------------------------------------------------------------------------

    static void PicksByPersonality()
    {
        Fresh(1);
        Vector2 at = new Vector2(.5f, 1.5f), pp = new Vector2(0f, -3.2f);
        int heavyBad = 0, heavies = 0, agiles = 0, agileVaried = 0, cardBad = 0, abovePilotBad = 0;
        var seen = new HashSet<EliteExit>();
        foreach (var def in EliteCatalog.All)
        {
            var style = EliteShip.StyleOf(def);
            seen.Clear();
            for (int i = 0; i < 400; i++)
            {
                var k = EliteShip.PickExit(def, at, true, pp, false, i / 400f);
                seen.Add(k);
                if (style == EliteExitStyle.Heavy && (k == EliteExit.BlowBy || k == EliteExit.DiveLoop)) heavyBad++;
                if (EliteShip.PickExit(def, at, true, pp, true, i / 400f) != EliteExit.ToCamera) cardBad++;
                if (EliteShip.PickExit(def, new Vector2(0f, -3.5f), true, pp, false, i / 400f) == EliteExit.BlowBy) abovePilotBad++;
            }
            if (style == EliteExitStyle.Heavy) heavies++;
            if (style == EliteExitStyle.Agile) { agiles++; if (seen.Count >= 4) agileVaried++; }
            Check(def.key + " (" + style + ", " + def.brain + "): picks " + string.Join("/", seen), seen.Count >= 2);
        }
        Check("heavy hulls (" + heavies + ") never loop or blow by", heavies > 0 && heavyBad == 0);
        Check("agile ones (" + agiles + ") use every exit", agiles > 0 && agileVaried == agiles);
        Check("a danger card on screen leaves only ToCamera (it keeps to its own height)", cardBad == 0);
        Check("no blow-by from beside or under the pilot", abovePilotBad == 0);
        // the coin is a real coin: the same agile elite escaping twenty times does not always go the same way
        var agile = EliteCatalog.Find("verdant_elite_leafblade");
        var kinds = new HashSet<EliteExit>();
        for (int i = 0; i < 20 && agile != null; i++)
        {
            Fresh(2);
            Random.InitState(1000 + i * 7919);
            var e = EliteShip.CreateInPlay(agile, new Vector2(0f, 1.5f));
            e.AttackCooldown = 999f;
            e.EngageLeft = 0f;
            EliteSystem.Step(Dt);
            kinds.Add(e.Exit);
            EliteSystem.Clear();
        }
        Check("twenty escapes of one agile elite vary (" + string.Join("/", kinds) + ")", kinds.Count >= 3);
    }

    // ---- 6. the dive's shadow --------------------------------------------------------------------

    static void DiveShadow()
    {
        Fresh(3);
        var def = EliteCatalog.Find("ember_elite_sunstoke") ?? EliteCatalog.All[0];
        var e = Launch(def, EliteExit.DiveLoop, new Vector2(0f, 1.5f));
        float minScale = 9f, bestAlpha = 0f, closest = 99f;
        for (int i = 0; i < 30 * 3 && Alive(e); i++)
        {
            EliteSystem.Step(Dt);
            if (!Alive(e) || e.ExitShadow == null || !e.ExitShadow.enabled) continue;
            minScale = Mathf.Min(minScale, e.ExitScale);
            if (e.ExitShadow.color.a > bestAlpha) { bestAlpha = e.ExitShadow.color.a; closest = e.ExitShadow.transform.localPosition.magnitude; }
        }
        Check("a dive on a ground world: down by the ground it is drawn small (" + minScale.ToString("0.00") + ") and its shadow comes in under it (alpha " +
              bestAlpha.ToString("0.00") + ", " + closest.ToString("0.00") + " u off)", minScale <= EliteShip.DiveScale + .05f && bestAlpha >= AltitudeTuning.ShadowAlphaLow * .8f && closest <= AltitudeTuning.ShadowOffsetLow + .2f);
        Fresh(0);
        var s = Launch(EliteCatalog.Find("space_elite_orbit_reaver") ?? def, EliteExit.DiveLoop, new Vector2(0f, 1.5f));
        bool shadow = false;
        for (int i = 0; i < 30 * 3 && Alive(s); i++) { EliteSystem.Step(Dt); if (Alive(s) && s.ExitShadow != null && s.ExitShadow.enabled) shadow = true; }
        Check("... in Space there is no ground: no shadow, the dive still reads by its scale", !shadow && !Alive(s));
    }

    // ---- 7. no allocation ---------------------------------------------------------------------------

    static void NoAllocations()
    {
        foreach (var kind in Kinds)
        {
            Fresh(1);
            var def = EliteCatalog.Find("frost_elite_rimebreaker") ?? EliteCatalog.All[0];
            var e = Launch(def, kind, new Vector2(.3f, 1.2f));
            // (warm: the spool, the ignition, the shadow made once)
            for (int i = 0; i < 12 && Alive(e); i++) EliteSystem.Step(Dt);
            long control = Allocated(() => { for (int i = 0; i < 200; i++) sink = new byte[32]; });
            long worst = Allocated(() =>
            {
                for (int i = 0; i < 12 && Alive(e) && e.ExitClock < EliteShip.ExitSeconds(kind) - Dt * 2f; i++) EliteSystem.Step(Dt);
            });
            Check(kind + ": the allocation meter sees a deliberate allocation (" + control + ")", control > 0);
            Check(kind + ": twelve frames of the exit allocate nothing (" + worst + " B)", worst == 0);
        }
    }

    static object sink;

    // (GC.GetAllocatedBytesForCurrentThread reads 0 under this Unity Mono: the profiler's GC.Alloc recorder is the meter, EliteEvasionTest)
    static long Allocated(System.Action work)
    {
        using (var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC.Alloc", 1,
                   Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame | Unity.Profiling.ProfilerRecorderOptions.StartImmediately))
        {
            if (!rec.Valid) return -1;
            long before = rec.CurrentValue;
            work();
            return rec.CurrentValue - before;
        }
    }

    // ---- the still strip (preview) ----------------------------------------------------------------------

    // Four key frames of each exit (rows: ToCamera, BlowBy, DiveLoop, Afterburner; columns: the spool-up, then a third, two thirds
    // and nearly all of the way out), the pilot a cyan marker, the HUD band's zone top a thin line.
    public static void Strip()
    {
        string dir = System.Environment.GetEnvironmentVariable("SHOWCASE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/Showcase";
        Directory.CreateDirectory(dir);
        const int W = 360, H = 780;
        var sheet = new Texture2D(W * 4, H * 4, TextureFormat.RGBA32, false);
        string[] keys = { "frost_elite_whiteout_sentinel", "verdant_elite_leafblade", "ember_elite_sunstoke", "space_elite_eventide_bastion" };
        Color[] grounds = { new Color(.16f, .2f, .27f), new Color(.12f, .2f, .14f), new Color(.24f, .13f, .1f), new Color(.04f, .04f, .09f) };
        using (new TestHarness.Sandbox())
        {
            try
            {
                EliteCatalog.Reload();
                for (int row = 0; row < 4; row++)
                {
                    var def = EliteCatalog.Find(keys[row]) ?? EliteCatalog.All[row];
                    var kind = Kinds[row];
                    var cam = Fresh(Mathf.Max(0, def.WorldIndex));
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = grounds[row];
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    var mark = new GameObject("~PilotMark").AddComponent<SpriteRenderer>();
                    mark.sprite = EliteFxArt.Shard;
                    mark.color = new Color(.3f, 1f, 1f, 1f);
                    mark.sortingOrder = 10;
                    mark.transform.SetParent(pilot, false);
                    mark.transform.localScale = Vector3.one * .7f / Mathf.Max(.01f, mark.sprite.bounds.size.y);
                    var e = Launch(def, kind, new Vector2(row == 2 ? -.6f : .9f, 1.6f));
                    var line = new GameObject("~ZoneTop").AddComponent<SpriteRenderer>();
                    line.sprite = EliteFxArt.Glow;
                    line.color = new Color(1f, 1f, 1f, .25f);
                    line.transform.position = new Vector3(0f, e.ZoneTop + e.Def.cellWorldSize * .32f, 0f);
                    line.transform.localScale = new Vector3(40f, .2f, 1f);
                    float T = EliteShip.ExitSeconds(kind);
                    float[] at = { EliteShip.EscapeSpoolSeconds * .8f, EliteShip.EscapeSpoolSeconds + T * .3f, EliteShip.EscapeSpoolSeconds + T * .62f, EliteShip.EscapeSpoolSeconds + T * .88f };
                    float t = 0f;
                    for (int col = 0; col < 4; col++)
                    {
                        while (t < at[col] - 1e-4f && Alive(e)) { EliteSystem.Step(Dt * .5f); t += Dt * .5f; }
                        cam.Render();
                        var prev = RenderTexture.active;
                        RenderTexture.active = rt;
                        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        tex.Apply();
                        RenderTexture.active = prev;
                        sheet.SetPixels(col * W, (3 - row) * H, W, H, tex.GetPixels());
                        Object.DestroyImmediate(tex);
                    }
                    cam.targetTexture = null;
                    Object.DestroyImmediate(rt);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, "elite_boost_exits_v1.png"), sheet.EncodeToPNG());
                Debug.Log("[EXT] strip written: " + Path.Combine(dir, "elite_boost_exits_v1.png"));
            }
            finally
            {
                Object.DestroyImmediate(sheet);
                Cleanup();
            }
        }
    }
}
