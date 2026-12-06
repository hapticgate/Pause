using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// The orbit slingshot / planet skip (PlanetSkip, OrbitSling, WorldManager.SlingAdvance; docs/planet-skip.md).
//
//   1  the roster: where every world's sling lands, which worlds go round the end of the chain
//   2  PORTAL DANGER 10 survived -> the next roster world after the gateway's is loaded (and not before)
//   3  the skipped world is not beaten: no world bonus, no boss, no arrival, no achievement, no Codex entry,
//      not a start world; the world left is paid as on any way out; reaching it later unlocks it
//   4  the first skip ever: star dust + the Slingshot achievement, exactly once (and not outside a real run)
//   5  ... also across a cloud merge (the flag ORs, the dust is topped up once, never twice); the masks merge
//   6  the last worlds and loops: Storm -> past Desert -> Space, Desert -> past Space -> Frost, loop counting
//   7  the transition: holds, shields and suspends while it swings, the gateway can't be entered, the hand-off
//   8  the end: flung out into SPACE (the sky stays / becomes Space's, never the planet's surface), the next world's
//      planet comes on station as a gateway (PORTAL DANGER from the start, no forced landing); flying into it is the
//      usual planetfall, whose clouds alone switch the sky to the planet's; a sling into Space arrives through the
//      portal arrival. Chains: DANGER 10 survived again in that orbit slings past that planet too (the bookkeeping,
//      the loops, the end-of-chain wrap and the once-only first-skip reward all hold)
//   9  (PAUSE_SLING_SHEET=<png path>) one still sheet of the sling's moments, through the orbit and the planetfall
public static class PlanetSkipTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SKIP] PASS  " : "[SKIP] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;
    const float Dt = 1f / 30f;
    static int frame;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        AchievementStores.Current = new FakeAchievementStore { available = false };
        try
        {
            Roster();
            SlingAtDangerTen();
            SkippedNotBeaten();
            FirstSkipOnce();
            CloudMerge();
            LastWorlds();
            Transition();
            OrbitEnd();
            string sheet = System.Environment.GetEnvironmentVariable("PAUSE_SLING_SHEET");
            if (!string.IsNullOrEmpty(sheet)) StillSheet(sheet);
        }
        finally
        {
            if (OrbitSling.Live != null) Object.DestroyImmediate(OrbitSling.Live.gameObject);
            if (PortalArrival.Live != null) Object.DestroyImmediate(PortalArrival.Live.gameObject);
            if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
            PlanetfallCatalog.Enabled = true;
            LiftoffCatalog.Enabled = true;
            PortalPressure.Reset();
            ShipStartSpeed.EquippedHudOverride = null;
            SpeedRamp.FrameOverride = null;
            SpeedRamp.DeltaOverride = null;
            SpeedRamp.ResetFrameGuard();
            SpeedRamp.ResetBoost();
            ResumeSlowMo.ClockOverride = null;
            ResumeSlowMo.ResetRun();
            BossEncounter.ResetRun();
            RunLoop.Reset();
            RunScore.EndRun(RunScore.RunId);
            Achievements.ForceReal = null;
            AchievementStores.Current = null;
            AchievementStore.ResetAll();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[SKIP] failures: " + fails);
        return fails;
    }

    // ---- fixtures (as OpenPortalTest's) ---------------------------------------------------

    internal static void FreshScene(int world, int highest)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        PlanetSkip.Enabled = true;
        // the portal is the gateway here (the planetfall / lift-off art paths have their own suites; the sheet uses them)
        PlanetfallCatalog.Enabled = false;
        LiftoffCatalog.Enabled = false;
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.aspect = 9f / 19.5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        score.pauseCounter = 0;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, highest);
        ShipStartSpeed.EquippedHudOverride = () => ShipStartSpeed.StockHud;
        frame = 90000;
        SpeedRamp.FrameOverride = () => frame;
        SpeedRamp.DeltaOverride = () => Dt;
        SpeedRamp.ResetFrameGuard();
        SpeedRamp.ResetBoost();
        ResumeSlowMo.ClockOverride = () => frame * Dt;
        ResumeSlowMo.ResetRun();
    }

    internal static WorldManager World(int runStart = 0)
    {
        var wm = new GameObject("~WorldManager").AddComponent<WorldManager>();
        wm.SendMessage("Awake");
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, wm.WorldDistance);
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(wm, true);
        typeof(WorldManager).GetField("runStartWorld", Inst).SetValue(wm, runStart);
        typeof(WorldManager).GetMethod("ApplyDifficulty", Stat).Invoke(null, new object[] { WorldManager.Current });
        return wm;
    }

    // The level flown and the boss dealt with: the real EndLevel path opens the gateway. The final world's gateway
    // is the portal round to Space that its lift-off's flight opens (OpenGateway flown), as in the game.
    internal static void OpenGateway(WorldManager wm)
    {
        typeof(BossEncounter).GetField("doneWorld", Stat).SetValue(null, WorldManager.CurrentIndex);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, 0f);
        if (WorldManager.HasNext) wm.EndLevel();
        else
        {
            typeof(WorldManager).GetField("portalOpen", Inst).SetValue(wm, true);
            wm.OpenGateway(float.NaN, true);
        }
    }

    static Transform Ship()
    {
        var go = new GameObject("~Ship");
        go.AddComponent<movePlayer>();
        go.AddComponent<SpriteRenderer>().sortingOrder = 0;
        go.transform.position = new Vector3(-.5f, ShipReach.StartY, 0f);
        return go.transform;
    }

    // One flying frame: the level / portal clock, the portal, the sling and the arrival.
    internal static void Fly(WorldManager wm)
    {
        frame++;
        if (WorldManager.Flying) wm.Tick(Dt);
        if (Portal.Live != null) Portal.Live.Step(Dt);
        if (OrbitSling.Live != null) OrbitSling.Live.Step(Dt);
        if (PortalArrival.Live != null) PortalArrival.Live.Step(Dt);
        var fall = Planetfall.Live;
        if (fall != null && fall.State != Planetfall.Stage.Done) fall.Step(Dt);
    }

    // Flies until the sling has begun (or `seconds` of flight are up). Returns the seconds flown.
    internal static float FlyToSling(WorldManager wm, float seconds = 200f)
    {
        float t = 0f;
        for (int i = 0; i < (int)(seconds / Dt) && OrbitSling.Live == null; i++) { Fly(wm); t += Dt; }
        return t;
    }

    internal static void FinishSling()
    {
        if (OrbitSling.Live != null) OrbitSling.Live.Complete();
        for (int i = 0; i < 200 && PortalArrival.Live != null; i++) PortalArrival.Live.Step(Dt);
    }

    internal static void Clean(WorldManager wm)
    {
        if (OrbitSling.Live != null) Object.DestroyImmediate(OrbitSling.Live.gameObject);
        if (PortalArrival.Live != null) Object.DestroyImmediate(PortalArrival.Live.gameObject);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) Object.DestroyImmediate(p.gameObject);
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        if (wm != null) Object.DestroyImmediate(wm.gameObject);
        PortalPressure.Reset();
    }

    internal static void ResetSaves()
    {
        foreach (string k in PlanetSkip.AllKeys) PlayerPrefs.DeleteKey(k);
        AchievementStore.ResetAll();
        Codex.Reload();
    }

    static float Dust { get { return PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey, 0f); } }

    static void BeginRealRun()
    {
        Achievements.ForceReal = true;
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true, false);
    }

    // ---- 1. the roster ------------------------------------------------------------------------

    static void Roster()
    {
        var names = new List<string>();
        foreach (var w in WorldManager.Worlds) names.Add(w.displayName);
        Check("the roster is Space, Frost, Verdant, Ember, Tide, Storm, Desert (" + string.Join(",", names) + ")",
              string.Join(",", names) == "Space,Frost,Verdant,Ember,Tide,Storm,Desert");
        bool ok = true;
        int last = WorldManager.LastLiveWorld;
        for (int w = 0; w <= last; w++)
        {
            int gate = PlanetSkip.GatewayFrom(w), sling = PlanetSkip.SlingFrom(w);
            ok &= gate == (w < last ? w + 1 : WorldManager.LoopWorld);
            ok &= sling == (gate < last ? gate + 1 : WorldManager.LoopWorld);
            Debug.Log("[SKIP] TABLE leaving " + names[w] + " | gateway to " + names[gate] + " | slung into " + names[sling] +
                      (PlanetSkip.WrapsFrom(w) ? " | round the chain" : ""));
        }
        Check("each sling lands on the world after the gateway's: Space->Verdant ... Tide->Desert, Storm->Space, Desert->Frost",
              ok && PlanetSkip.SlingFrom(0) == 2 && PlanetSkip.SlingFrom(4) == 6 && PlanetSkip.SlingFrom(5) == 0 && PlanetSkip.SlingFrom(6) == 1);
        Check("only Storm's and Desert's slings go round the end of the chain",
              !PlanetSkip.WrapsFrom(0) && !PlanetSkip.WrapsFrom(4) && PlanetSkip.WrapsFrom(5) && PlanetSkip.WrapsFrom(6));
        Check("the sling waits for PORTAL DANGER 10 survived (the Hot Escape moment)",
              PlanetSkip.SlingDanger == 10 && AchievementTracker.EscapeDangerLevel == PlanetSkip.SlingDanger);
        Check("loop rule: passing over or arriving on the start world completes the loop",
              LoopRules.SlingCompletesLoop(1, 2, 1) && LoopRules.SlingCompletesLoop(0, 1, 1) && !LoopRules.SlingCompletesLoop(0, 1, 3));
    }

    // ---- 2. danger 10 -> the next roster world -------------------------------------------------------

    static void SlingAtDangerTen()
    {
        ResetSaves();
        FreshScene(0, 0);
        BeginRealRun();
        var wm = World();
        OpenGateway(wm);
        Check("Space's level over: the portal to Frost is open, the pressure on",
              wm.PortalIsOpen && PortalPressure.Active && PortalPressure.Destination == 1 && Portal.Live != null);

        // fly to just inside DANGER 10 (grace + 9.9 levels): nothing yet
        float justBefore = PortalPressure.GraceSeconds + PortalPressure.LevelSeconds * 9.9f;
        for (int i = 0; i < (int)(justBefore / Dt); i++) Fly(wm);
        Check("inside DANGER 10 (" + PortalPressure.Seconds.ToString("F1") + " s, survived " + PortalPressure.DangersSurvived + "): no sling, still in Space",
              OrbitSling.Live == null && WorldManager.CurrentIndex == 0 && wm.PortalIsOpen && PortalPressure.DangersSurvived == 9);

        float t = FlyToSling(wm, 5f);
        var sling = OrbitSling.Live;
        Check("DANGER 10 survived: the slingshot begins at once (" + t.ToString("F2") + " s later)",
              sling != null && OrbitSling.Active && sling.From == 0 && sling.Skipped == 1 && sling.Destination == 2);
        Check("... the pressure is over, the portal can no longer be entered, still in Space until the switch",
              !PortalPressure.Active && Portal.Live != null && !Portal.Live.GetComponent<Collider2D>().enabled && WorldManager.CurrentIndex == 0);
        Check("... a portal touched now changes nothing (Advance refuses mid-sling)", wm.Advance(true) == null && WorldManager.CurrentIndex == 0);

        for (int i = 0; i < 400 && OrbitSling.Active; i++) Fly(wm);
        Check("the switch (" + OrbitSlingTimeline.SwitchAt + " s): Verdant, the roster world after the skipped Frost, is loaded",
              WorldManager.CurrentIndex == 2 && WorldManager.Current.displayName == "Verdant");
        Check("... a fresh Verdant level: stage Level, full distance, gateway closed, the portal gone",
              wm.Stage == WorldManager.LevelStage.Level && !wm.PortalIsOpen && Mathf.Approximately(wm.DistanceLeft, WorldManager.WorldDistanceFor(2)) &&
              Portal.Live == null && Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).Length == 0);
        Check("... the furthest world reached is Verdant", PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld) == 2);
        FinishSling();
        Check("the sling is over and gone", OrbitSling.Live == null && !OrbitSling.Active);
        Check("PlanetSkip off: no sling at DANGER 10 (the pressure goes on, as before 1.3.0)", NoSlingWhenOff());
        Clean(wm);
    }

    static bool NoSlingWhenOff()
    {
        FreshScene(0, 0);
        var wm = World();
        OpenGateway(wm);
        PlanetSkip.Enabled = false;
        FlyToSling(wm, PortalPressure.GraceSeconds + PortalPressure.LevelSeconds * 12f);
        bool ok = OrbitSling.Live == null && WorldManager.CurrentIndex == 0 && wm.PortalIsOpen && PortalPressure.DangersSurvived >= 11;
        PlanetSkip.Enabled = true;
        Clean(wm);
        return ok;
    }

    // ---- 3. the skipped world is not beaten -------------------------------------------------------

    static void SkippedNotBeaten()
    {
        ResetSaves();
        FreshScene(0, 0);
        BeginRealRun();
        var wm = World();
        OpenGateway(wm);
        FlyToSling(wm);
        long dangerPoints = 0;
        for (int n = 1; n <= 10; n++) dangerPoints += ScoreRules.DangerSurvivedPoints(n);
        int bossesBefore = RunScore.Parts.bossCount;
        FinishSling();
        var parts = RunScore.Parts;
        Check("one world counted (Space, the world left), not two (" + parts.worldCount + ")", parts.worldCount == 1);
        Check("the worlds row holds Space's bonus + the ten danger levels, nothing for Frost (" + parts.worlds + " = " +
              ScoreRules.WorldClearedPoints(0) + " + " + dangerPoints + ")",
              parts.worlds == ScoreRules.WorldClearedPoints(0) + dangerPoints);
        Check("no boss for Frost: none fought, none marked done, no Leviathan achievement",
              parts.bossCount == bossesBefore && !BossEncounter.DoneInWorld(1) && !AchievementStore.IsUnlocked(AchievementCatalog.Find("boss_frost")));
        Check("Frost was never entered: no Cold Front achievement, Verdant's Into the Green unlocked",
              !AchievementStore.IsUnlocked(AchievementCatalog.Find("world_frost_reached")) && AchievementStore.IsUnlocked(AchievementCatalog.Find("world_verdant_reached")));
        var frost = Codex.Find(Codex.WorldId(1));
        var verdant = Codex.Find(Codex.WorldId(2));
        Check("the Codex knows Verdant, not Frost", frost != null && verdant != null && !Codex.IsDiscovered(frost) && Codex.IsDiscovered(verdant));
        Check("Frost is marked skipped (locked), Verdant reached", PlanetSkip.IsSkipped(1) && !PlanetSkip.IsSkipped(2) &&
              !PlanetSkip.IsReached(1, 2) && PlanetSkip.IsReached(2, 2) && PlanetSkip.Count == 1);
        Check("START WORLD: Frost is not a choice; stepping goes Verdant -> Space -> Verdant",
              !PlayerStartWorld.Startable(1) && PlayerStartWorld.Startable(0) && PlayerStartWorld.Startable(2) && StepsOverFrost());
        AchievementMigration.Reevaluate();
        Check("a re-evaluation (cloud restore) does not grant Cold Front either", !AchievementStore.IsUnlocked(AchievementCatalog.Find("world_frost_reached")));

        // later: the pilot really reaches Frost (a loop or a fresh flight) -> it unlocks
        WorldManager.CurrentIndex = 1;
        Check("reaching Frost for real unlocks it (no longer skipped, a START WORLD choice)", !PlanetSkip.IsSkipped(1) && PlayerStartWorld.Startable(1));
        Clean(wm);
    }

    static bool StepsOverFrost()
    {
        PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
        int a = PlayerStartWorld.Selected;   // the furthest: Verdant
        PlayerStartWorld.Step(-1);
        int b = PlayerStartWorld.Selected;   // Frost is skipped: Space
        PlayerStartWorld.Step(1);
        int c = PlayerStartWorld.Selected;   // back over Frost: Verdant
        PlayerPrefs.SetInt(PlayerStartWorld.Key, 1);   // a stale pick of Frost (a restore) reads as the world below it
        int d = PlayerStartWorld.Selected;
        PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
        return a == 2 && b == 0 && c == 2 && d == 0;
    }

    // ---- 4. the first skip ever: once ---------------------------------------------------------

    static void FirstSkipOnce()
    {
        ResetSaves();
        var def = AchievementCatalog.Find(PlanetSkip.AchievementId);
        Check("Slingshot is in the catalogue: World group (JOURNEY), Gold, 5 points, a one-shot, in game only (no store row)",
              def != null && def.group == AchievementGroup.World && def.tier == AchievementTier.Gold && def.points == 5 && !def.IsCounter &&
              !AchievementCatalog.InStores(def) && def.Reward == AchievementCatalog.RewardFor(def.points, def.tier) && def.Reward >= AchievementCatalog.RewardFloorHard);
        Check("it is never reported to either store", !AchievementIds.IsReportable(def, false) && !AchievementIds.IsReportable(def, true));

        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 40f);
        int unlocks = 0;
        System.Action<AchievementDef> onUnlocked = d => { if (d.id == PlanetSkip.AchievementId) unlocks++; };
        AchievementStore.Unlocked += onUnlocked;
        try
        {
            // not a real run (tutorial / developer mode): the skip happens, the reward waits
            Achievements.ForceReal = false;
            Check("not a real run: no reward, flag still clear", !PlanetSkip.RecordSkip(3, 2) && !PlanetSkip.Rewarded && Dust == 40f && unlocks == 0);
            Achievements.ForceReal = true;
            RunScore.EndRun(RunScore.RunId);
            RunScore.BeginRun(true, true, true);   // the premium ship: unranked
            Check("an unranked premium-ship run: no reward either", !PlanetSkip.RecordSkip(3, 2) && !PlanetSkip.Rewarded && Dust == 40f);

            // the real thing, through the real sling (the worlds' Codex entries known already: their own discovery dust aside)
            ResetSaves();
            for (int w = 0; w < WorldManager.Worlds.Length; w++) Codex.Discover(Codex.WorldId(w));
            PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 40f);
            FreshScene(1, 1);
            BeginRealRun();
            var wm = World(1);
            OpenGateway(wm);
            FlyToSling(wm);
            FinishSling();
            Check("the first skip (Frost -> past Verdant -> Ember): +" + PlanetSkip.FirstSkipDust + " star dust (" + Dust + ") and Slingshot, once",
                  WorldManager.CurrentIndex == 3 && Mathf.Approximately(Dust, 40f + PlanetSkip.FirstSkipDust) && PlanetSkip.Rewarded &&
                  AchievementStore.IsUnlocked(def) && unlocks == 1);
            Check("... the achievement pays its own claim (" + def.Reward + ") on top, from the Codex", AchievementStore.IsClaimable(def));
            Clean(wm);

            // a second skip: no more
            FreshScene(3, 3);
            wm = World(1);
            OpenGateway(wm);
            FlyToSling(wm);
            FinishSling();
            Check("a second skip (Ember -> past Tide -> Storm): no more dust, no second unlock",
                  WorldManager.CurrentIndex == 5 && Mathf.Approximately(Dust, 40f + PlanetSkip.FirstSkipDust) && unlocks == 1 && PlanetSkip.Count == 2);
            Check("PayFirstSkip again: refused", !PlanetSkip.PayFirstSkip() && Mathf.Approximately(Dust, 40f + PlanetSkip.FirstSkipDust));
            Clean(wm);
        }
        finally { AchievementStore.Unlocked -= onUnlocked; }
    }

    // ---- 5. across a cloud merge -------------------------------------------------------------

    static int Bit(int w) { return 1 << w; }

    static void CloudMerge()
    {
        // device A skipped Frost and was paid; it is OLDER. Device B never skipped, reached Frost the normal way, NEWER.
        var a = new ProgressSnapshot { savedAtUtc = 1000, currency = 300f, highestWorld = 2, skippedWorlds = Bit(1),
                                       reachedWorlds = Bit(0) | Bit(2), skipRewarded = true, planetSkips = 1 };
        var b = new ProgressSnapshot { savedAtUtc = 2000, currency = 50f, highestWorld = 1, skippedWorlds = 0,
                                       reachedWorlds = Bit(0) | Bit(1), skipRewarded = false, planetSkips = 0 };
        var m = ProgressMerge.Merge(b, a);
        Check("merge: the newer balance plus the reward only the older side was paid (50 + " + PlanetSkip.FirstSkipDust + " = " + m.currency + ")",
              Mathf.Approximately(m.currency, 50f + PlanetSkip.FirstSkipDust));
        Check("merge: the flag ORs, the count maxes, the masks OR", m.skipRewarded && m.planetSkips == 1 &&
              m.skippedWorlds == Bit(1) && m.reachedWorlds == (Bit(0) | Bit(1) | Bit(2)));
        Check("merge: Frost, reached on B, is not skipped on the merged save", !PlanetSkip.IsSkipped(1, m.skippedWorlds, m.reachedWorlds));
        var again = ProgressMerge.Merge(m, a);
        var again2 = ProgressMerge.Merge(m, m);
        Check("merging again pays nothing more (" + again.currency + ", " + again2.currency + ")",
              Mathf.Approximately(again.currency, m.currency) && Mathf.Approximately(again2.currency, m.currency));
        var bothPaid = ProgressMerge.Merge(new ProgressSnapshot { savedAtUtc = 5, currency = 10f, highestWorld = 1, skipRewarded = true },
                                           new ProgressSnapshot { savedAtUtc = 9, currency = 20f, highestWorld = 1, skipRewarded = true });
        Check("both sides paid (two devices offline): the newer balance, no top-up (" + bothPaid.currency + ")", Mathf.Approximately(bothPaid.currency, 20f));
        var newerPaid = ProgressMerge.Merge(a, new ProgressSnapshot { savedAtUtc = 500, currency = 1f, highestWorld = 1 });
        Check("the newer side was paid: its balance already holds it (" + newerPaid.currency + ")", Mathf.Approximately(newerPaid.currency, 300f));
        var stillSkipped = ProgressMerge.Merge(a, new ProgressSnapshot { savedAtUtc = 1, currency = 1f, highestWorld = 0, reachedWorlds = Bit(0) });
        Check("merged with a side that never reached Frost: Frost stays skipped", PlanetSkip.IsSkipped(1, stillSkipped.skippedWorlds, stillSkipped.reachedWorlds));

        // through PlayerPrefs: Capture / JSON / Apply
        ResetSaves();
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 3);
        Check("a save from before 1.3.0 (highest Ember, no skip keys) captures Space..Ember as reached",
              ProgressSnapshot.Capture(1).reachedWorlds == (Bit(0) | Bit(1) | Bit(2) | Bit(3)) && ProgressSnapshot.Capture(1).skippedWorlds == 0);
        PlayerPrefs.SetInt(PlanetSkip.SkippedKey, Bit(4));
        PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, 5);
        PlayerPrefs.SetInt(PlanetSkip.RewardKey, 1);
        PlayerPrefs.SetInt(PlanetSkip.CountKey, 2);
        var cap = ProgressSnapshot.Capture(2);
        Check("capture: skipped Tide, reached everything else to Storm, the flag and the count",
              cap.skippedWorlds == Bit(4) && cap.reachedWorlds == (Bit(0) | Bit(1) | Bit(2) | Bit(3) | Bit(5)) && cap.skipRewarded && cap.planetSkips == 2);
        ProgressSnapshot parsed;
        Check("the fields survive JSON", ProgressSnapshot.TryParse(cap.ToJson(), out parsed) == ProgressSnapshot.ParseResult.Ok &&
              parsed.skippedWorlds == cap.skippedWorlds && parsed.reachedWorlds == cap.reachedWorlds && parsed.skipRewarded && parsed.planetSkips == 2);
        ProgressSnapshot old;
        ProgressSnapshot.TryParse("{\"schemaVersion\":1,\"savedAtUtc\":5,\"currency\":3,\"highestWorld\":2}", out old);
        Check("an older blob parses with no skips", old != null && old.skippedWorlds == 0 && old.reachedWorlds == 0 && !old.skipRewarded && old.planetSkips == 0);

        // device B applies the merged save: the flag arrives, so B's own first skip pays nothing
        ResetSaves();
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 0f);
        Achievements.ForceReal = true;
        m.Apply();
        AchievementMigration.AfterCloudApply();
        Check("apply: the flag and masks are restored, and the Slingshot achievement follows the flag (no dust: it came with the balance)",
              PlanetSkip.Rewarded && PlanetSkip.SkippedMask == Bit(1) && AchievementStore.IsUnlocked(AchievementCatalog.Find(PlanetSkip.AchievementId)) &&
              Mathf.Approximately(Dust, m.currency));
        BeginRealRun();
        Check("... and a skip on that device afterwards is not paid again", !PlanetSkip.RecordSkip(3, 2) && Mathf.Approximately(Dust, m.currency));
        var other = new ProgressSnapshot { savedAtUtc = 9999, currency = 7f, highestWorld = 1 };
        other.Apply();
        Check("an Apply without the flag (another account's save) never clears it: the reward stays once-only", PlanetSkip.Rewarded);
    }

    // ---- 6. the last worlds and loops ----------------------------------------------------------

    static void LastWorlds()
    {
        // Storm -> past Desert (the final world) -> Space. The run began in Space: arriving on it completes the loop.
        ResetSaves();
        FreshScene(5, 5);
        BeginRealRun();
        var wm = World(0);
        OpenGateway(wm);
        Check("Storm's gateway leads to Desert", PortalPressure.Destination == 6);
        FlyToSling(wm);
        FinishSling();
        Check("Storm -> past Desert -> Space; the run began in Space: LOOP 2, every boss again",
              WorldManager.CurrentIndex == 0 && RunLoop.Index == 1 && !BossEncounter.DoneInWorld(5) && wm.Stage == WorldManager.LevelStage.Level);
        Check("Desert (never reached) is skipped; highest stays Storm", PlanetSkip.IsSkipped(6) && PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld) == 5 &&
              !AchievementStore.IsUnlocked(AchievementCatalog.Find("world_desert_reached")));
        Clean(wm);

        // Desert -> past Space (its portal round) -> Frost, for runs begun in Space, Frost and Ember
        foreach (var c in new[] { (0, true, "passing over Space, the start: LOOP 2"), (1, true, "arriving on Frost, the start: LOOP 2"),
                                  (3, false, "begun in Ember: round the chain, no loop, every boss again") })
        {
            FreshScene(6, 6);
            BeginRealRun();
            wm = World(c.Item1);
            OpenGateway(wm);
            bool portalToSpace = PortalPressure.Active && PortalPressure.Destination == 0 && Portal.Live != null;
            FlyToSling(wm);
            FinishSling();
            Check("Desert's portal round to Space, outlasted -> Frost; " + c.Item3,
                  portalToSpace && WorldManager.CurrentIndex == 1 && RunLoop.Index == (c.Item2 ? 1 : 0) && !BossEncounter.DoneInWorld(6) &&
                  !PlanetSkip.IsSkipped(0) && wm.Stage == WorldManager.LevelStage.Level);
            Clean(wm);
        }

        // on a later loop: the sling keeps the loop's scaling (Space -> past Frost -> Verdant on loop 2)
        FreshScene(0, 6);
        BeginRealRun();
        wm = World(3);
        RunLoop.Advance();
        OpenGateway(wm);
        FlyToSling(wm);
        FinishSling();
        Check("a sling on loop 2 stays on loop 2 (not the start world) and lands on Verdant", RunLoop.Index == 1 && WorldManager.CurrentIndex == 2 &&
              !PlanetSkip.IsSkipped(1));
        Clean(wm);
    }

    // ---- 7. the transition ------------------------------------------------------------------

    static void Transition()
    {
        ResetSaves();
        FreshScene(0, 0);
        BeginRealRun();
        var wm = World();
        var ship = Ship();
        Vector3 rest = ship.localScale;
        OpenGateway(wm);
        FlyToSling(wm);
        var s = OrbitSling.Live;
        Check("the swing holds, shields and suspends spawning; presses are free; a world transition is in progress",
              s != null && OrbitSling.HoldsShip && OrbitSling.ShieldsShip && OrbitSling.SuspendsSpawning && OrbitSling.FreePress && WorldTransition.InProgress);
        bool round = true, boost = true, inRing = true;
        float prevBoost = 1f;
        Vector3 g = s.GatewayAt;
        for (int i = 0; i < 400 && OrbitSling.Active; i++)
        {
            Fly(wm);
            float tl = s.Seconds;
            if (!OrbitSling.Active) break;
            float r = (new Vector2(ship.position.x, ship.position.y) - new Vector2(g.x, g.y)).magnitude;
            if (tl > OrbitSlingTimeline.CaptureTo && tl < OrbitSlingTimeline.FlingAt) round &= Mathf.Abs(r - s.Orbit) < .02f;
            boost &= s.BackdropBoost >= prevBoost - 1e-4f;
            prevBoost = s.BackdropBoost;
            if (tl > .3f && tl < 1f) inRing &= s.RingRenderer(0).enabled || s.RingRenderer(1).enabled || s.RingRenderer(2).enabled;
        }
        Check("between capture and release the ship rides the orbit (radius " + s.Orbit.ToString("F2") + ")", round);
        Check("the stars streak harder and harder up to the release (x" + OrbitSlingTimeline.BackdropBoost + ")", boost);
        Check("the gravity rings show through the swing", inRing);
        Check("at the switch: the portal ARRIVAL opens in Verdant's colour, holding the ship; the ship is itself again",
              PortalArrival.Live != null && PortalArrival.Active && WorldManager.CurrentIndex == 2 && ship.rotation == Quaternion.identity);
        Check("the sling's own hooks are off after the switch (the arrival's take over)", !OrbitSling.HoldsShip && !OrbitSling.Active && WorldTransition.InProgress);
        FinishSling();
        Check("after the arrival: control returns, the ship at full size, nothing left over",
              PortalArrival.Live == null && OrbitSling.Live == null && !WorldTransition.InProgress && ship.localScale == rest);
        Check("the timeline is ordered: capture < fling < flash < switch < end, full white at the switch",
              OrbitSlingTimeline.CaptureTo < OrbitSlingTimeline.FlingAt && OrbitSlingTimeline.FlingAt < OrbitSlingTimeline.FlashFrom &&
              OrbitSlingTimeline.FlashFrom < OrbitSlingTimeline.SwitchAt && OrbitSlingTimeline.SwitchAt < OrbitSlingTimeline.Seconds &&
              Mathf.Approximately(OrbitSlingTimeline.Flash(OrbitSlingTimeline.SwitchAt), 1f) && OrbitSlingTimeline.Flash(OrbitSlingTimeline.Seconds) <= .001f);
        Check("pixel art: the sling's sprites are point-filtered", SlingArt.Pixel().texture.filterMode == FilterMode.Point && SlingArt.Ring().texture.filterMode == FilterMode.Point);
        Object.DestroyImmediate(ship.gameObject);

        // a developer jump mid-swing tears it down cleanly
        FreshScene(0, 0);
        wm = World();
        ship = Ship();
        OpenGateway(wm);
        FlyToSling(wm);
        for (int i = 0; i < 20; i++) Fly(wm);
        OrbitSling.Live.Abort();
        Check("aborted mid-swing (a developer jump): the ship's rotation and scale come back, no sling left", OrbitSling.Live == null && ship.rotation == Quaternion.identity && ship.localScale == rest);
        Object.DestroyImmediate(ship.gameObject);
        Clean(wm);
    }

    // ---- 8. the end: out into Space, the next world's orbit, its planetfall --------------------------

    static string Sky() { var b = WorldBackdrop.Instance; return b != null && b.Current != null ? b.Current.Spec.world : null; }
    static string SpecOf(int world) { return BackdropCatalog.For(WorldManager.Worlds[world].displayName).world; }

    // A fresh scene whose sky shows `sky` (WorldBackdrop.Instance, the one WorldManager's presentation drives).
    static void ShowSky(int sky)
    {
        WorldBackdrop.Create(WorldManager.Worlds[sky].displayName);
        WorldBackdrop.Instance.Show(WorldManager.Worlds[sky].displayName, false);
    }

    // The planetfall stages the edit-mode kill leaves behind (no OnDestroy outside play): every one but the live one's.
    static void DropStaleStages()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t != null && t.name == "~PlanetfallStage" && t.parent == null && !LiveStage(t)) Object.DestroyImmediate(t.gameObject);
    }

    static bool LiveStage(Transform t)
    {
        var p = Planetfall.Live;
        if (p == null) return false;
        var stage = typeof(Planetfall).GetField("stage", Inst).GetValue(p) as Transform;
        return stage == t;
    }

    // Flies the sling from its switch to the end of the flash; drops the edit-mode leftovers of the gateway it killed.
    static void ThroughSwing(WorldManager wm, ref bool skyHeld, string sky, int dest)
    {
        for (int i = 0; i < 400 && OrbitSling.Active; i++)
        {
            Fly(wm);
            var staged = WorldBackdrop.Instance != null ? WorldBackdrop.Instance.StagedSet : null;
            skyHeld &= staged == null || dest == 0 || staged.Spec.world != SpecOf(dest);
            if (OrbitSling.Active) skyHeld &= Sky() == sky;
        }
        DropStaleStages();
    }

    // The orbit after a sling: a gateway like any other, waiting under Space's sky.
    static bool OrbitGateway(WorldManager wm, int left, int dest)
    {
        var p = Planetfall.Live;
        return Sky() == SpecOf(0) && PortalArrival.Live == null && WorldManager.CurrentIndex == left &&
               WorldManager.OrbitWorld == dest && WorldManager.PortalDestination == dest && WorldManager.OpenGatewayWorld == dest &&
               p != null && !p.IsEntry && p.Def.world == dest && p.State == Planetfall.Stage.Approach &&
               wm.PortalIsOpen && PortalPressure.Active && PortalPressure.Destination == dest && PortalPressure.DangersSurvived == 0 &&
               !WorldEntry.Active && !Planetfall.HoldsShip;
    }

    // The pilot flies into the waiting planet: its descent, Space's sky until its clouds. Returns the planetfall's banner.
    static string LandIn(WorldManager wm, Transform ship, int dest, out bool spaceUntilClouds, out float descent)
    {
        var p = Planetfall.Live;
        p.Commit(ship);
        spaceUntilClouds = true;
        descent = 0f;
        string after = null, banner = null;
        for (int i = 0; i < (int)(12f / Dt) && Planetfall.Live != null; i++)
        {
            bool was = p.Switched;
            Fly(wm);
            descent += Dt;
            if (!was && !p.Switched) spaceUntilClouds &= Sky() == SpecOf(0);
            if (!was && p.Switched)
            {
                after = Sky();
                banner = (string)typeof(Planetfall).GetField("banner", Inst).GetValue(p);
                spaceUntilClouds &= PlanetfallTimeline.Cover(p.Seconds) >= .999f && after == SpecOf(dest);
            }
            if (p.State == Planetfall.Stage.Done || Planetfall.Live == null) break;
        }
        return banner;
    }

    static void OrbitEnd()
    {
        // (from, the sky its gateway waits under, the start world, the case). Space's own sky; Desert's and Tide's after
        // their lift-off's flight (Space's sky), and Tide's again under its own surface (no lift-off art): the sling must
        // fling the ship out into Space from there too.
        var cases = new[]
        {
            (0, 0, 0, "Space -> past Frost -> Verdant"),
            (4, 0, 4, "Tide (after its lift-off) -> past Storm -> Desert"),
            (4, 4, 4, "Tide (under its own sky) -> past Storm -> Desert"),
            (6, 0, 0, "Desert -> past Space (the start) -> Frost, LOOP 2"),
        };
        foreach (var c in cases)
        {
            int from = c.Item1, sky = c.Item2;
            int dest = PlanetSkip.SlingFrom(from);
            string name = c.Item4, destName = WorldManager.Worlds[dest].displayName;
            ResetSaves();
            FreshScene(from, from);
            PlanetfallCatalog.Enabled = true;
            BeginRealRun();
            ShowSky(sky);
            var wm = World(c.Item3);
            var ship = Ship();
            OpenGateway(wm);
            FlyToSling(wm);
            Check(name + ": the sling begins", OrbitSling.Live != null && OrbitSling.Live.Destination == dest);
            bool held = true;
            ThroughSwing(wm, ref held, SpecOf(sky), dest);
            Check("... the sky holds through the swing and the destination's surface is never built under it", held);
            Check("... at the switch the ship is out in SPACE (" + Sky() + ", not " + SpecOf(dest) + "), in " + destName +
                  "'s orbit: its planet a gateway like any other, PORTAL DANGER from the start, no portal arrival",
                  OrbitGateway(wm, from, dest));
            Check("... the skip is booked at the sling (count 1, the skipped world marked if never reached; the world left paid once)",
                  PlanetSkip.Count == 1 && (dest == 1 ? !PlanetSkip.IsSkipped(0) : PlanetSkip.IsSkipped(PlanetSkip.GatewayFrom(from))) &&
                  RunScore.Parts.worldCount == 1);
            if (from == 6) Check("... passing over the start world (Space): LOOP 2 counted at the sling, every boss again",
                                 RunLoop.Index == 1 && !BossEncounter.DoneInWorld(6));

            // the orbit: the pressure climbs as at any gateway, nothing lands by itself, the sky stays Space's
            var p = Planetfall.Live;
            bool waiting = true;
            for (int i = 0; i < (int)(12f / Dt); i++)
            {
                Fly(wm);
                waiting &= Sky() == SpecOf(0) && p.State == Planetfall.Stage.Approach && PortalPressure.Active && !OrbitSling.Active;
            }
            Check("... 12 s in orbit: the pressure climbs (" + PortalPressure.Seconds.ToString("F1") + " s), no forced landing, still Space's sky, still " +
                  WorldManager.Worlds[from].displayName + " until the landing",
                  waiting && p.OnStation && PortalPressure.Seconds > 11f && WorldManager.CurrentIndex == from);

            bool clouds;
            float descent;
            string banner = LandIn(wm, ship, dest, out clouds, out descent);
            Check("... the pilot flies into it: the usual planetfall, Space's sky until its clouds cover the view, then " + SpecOf(dest), clouds);
            Check("... at the usual pace (" + descent.ToString("F2") + " s of " + PlanetfallTimeline.Seconds + ")", Mathf.Abs(descent - PlanetfallTimeline.Seconds) < .2f);
            Check("... and arrives in " + destName + "'s level (banner \"" + banner + "\"): the run on, no pressure, the chain over",
                  Planetfall.Live == null && !WorldTransition.InProgress && WorldManager.CurrentIndex == dest && !wm.PortalIsOpen &&
                  wm.Stage == WorldManager.LevelStage.Level && !PortalPressure.Active && WorldManager.OrbitWorld < 0 &&
                  PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld) >= dest && RunScore.Parts.worldCount == 1 &&
                  banner != null && banner.StartsWith(destName) && (from == 6) == banner.Contains("LOOP"));
            Object.DestroyImmediate(ship.gameObject);
            Clean(wm);
        }

        // Storm -> past Desert -> Space: no planet to wait for; the portal arrival into Space's own level, Space's sky
        ResetSaves();
        FreshScene(5, 5);
        PlanetfallCatalog.Enabled = true;
        BeginRealRun();
        ShowSky(0);
        var w5 = World(0);
        var s5 = Ship();
        OpenGateway(w5);
        bool planetGateway = Planetfall.Live != null && Planetfall.Live.Def.world == 6;
        FlyToSling(w5);
        for (int i = 0; i < 400 && OrbitSling.Active; i++) Fly(w5);
        DropStaleStages();
        Check("Storm (Desert's planet waiting) -> past Desert -> Space: the portal arrival into Space, Space's sky, no orbit to wait in",
              planetGateway && WorldManager.CurrentIndex == 0 && PortalArrival.Live != null && !WorldManager.InSlingOrbit && Sky() == SpecOf(0));
        FinishSling();
        Object.DestroyImmediate(s5.gameObject);
        Clean(w5);

        Chains();
        PlanetfallCatalog.Enabled = false;
    }

    // Flies a sling from the orbit wait: PORTAL DANGER 10 survived again there.
    static bool SlingAgain(WorldManager wm, int skipped, int dest, ref bool space)
    {
        float t = 0f;
        for (int i = 0; i < 100 && OrbitSling.Live != null; i++) { Fly(wm); t += Dt; space &= Sky() == SpecOf(0); }   // (the last sling's flash fading)
        for (int i = 0; i < (int)(200f / Dt) && OrbitSling.Live == null; i++)
        {
            Fly(wm);
            t += Dt;
            space &= Sky() == SpecOf(0);
        }
        var s = OrbitSling.Live;
        bool ok = s != null && s.Skipped == skipped && s.Destination == dest && t > PortalPressure.GraceSeconds;
        ThroughSwing(wm, ref space, SpecOf(0), dest);
        return ok;
    }

    // ---- 8b. chains: skip, skip, skip ----

    static void Chains()
    {
        // Space (begun there) -> past Frost -> Verdant's orbit -> past Verdant -> Ember's orbit -> land on Ember
        ResetSaves();
        FreshScene(0, 0);
        PlanetfallCatalog.Enabled = true;
        BeginRealRun();
        ShowSky(0);
        var wm = World(0);
        var ship = Ship();
        float dust0 = Dust;
        OpenGateway(wm);
        FlyToSling(wm);
        bool space = true;
        ThroughSwing(wm, ref space, SpecOf(0), 2);
        bool first = OrbitGateway(wm, 0, 2);
        bool again = SlingAgain(wm, 2, 3, ref space);
        Check("chain: Space -> past Frost -> Verdant's orbit; DANGER 10 survived there too -> past Verdant -> Ember's orbit",
              first && again && OrbitGateway(wm, 0, 3));
        Check("... both skips booked (count 2, Frost and Verdant locked), the first-skip reward paid once (+" + (Dust - dust0) + "), Space's bonus once, no loop",
              PlanetSkip.Count == 2 && PlanetSkip.IsSkipped(1) && PlanetSkip.IsSkipped(2) && Mathf.Approximately(Dust - dust0, PlanetSkip.FirstSkipDust) &&
              PlanetSkip.Rewarded && RunScore.Parts.worldCount == 1 && RunLoop.Index == 0 && PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld) == 0);
        bool clouds;
        float descent;
        string banner = LandIn(wm, ship, 3, out clouds, out descent);
        Check("... Space's sky through both slings and both orbits; the planetfall lands on Ember (" + banner + "), its sky under the clouds",
              space && clouds && WorldManager.CurrentIndex == 3 && wm.Stage == WorldManager.LevelStage.Level && !PortalPressure.Active &&
              PlayerPrefs.GetInt(WorldManager.PrefsHighestWorld) == 3 && Sky() == SpecOf(3) && banner == "Ember");
        Object.DestroyImmediate(ship.gameObject);
        Clean(wm);

        // round the end: Tide (begun in Space) -> past Storm -> Desert's orbit -> past Desert -> Space: LOOP 2, every boss again
        ResetSaves();
        FreshScene(4, 4);
        PlanetfallCatalog.Enabled = true;
        BeginRealRun();
        ShowSky(0);
        wm = World(0);
        ship = Ship();
        OpenGateway(wm);
        FlyToSling(wm);
        space = true;
        ThroughSwing(wm, ref space, SpecOf(0), 6);
        first = OrbitGateway(wm, 4, 6);
        again = SlingAgain(wm, 6, 0, ref space);
        Check("chain round the end: Tide -> past Storm -> Desert's orbit -> past Desert (the last) -> Space: the portal arrival, LOOP 2, every boss again",
              first && again && WorldManager.CurrentIndex == 0 && PortalArrival.Live != null && !WorldManager.InSlingOrbit && RunLoop.Index == 1 &&
              !BossEncounter.DoneInWorld(4) && PlanetSkip.IsSkipped(5) && PlanetSkip.IsSkipped(6) && PlanetSkip.Count == 2 && space && Sky() == SpecOf(0));
        FinishSling();
        Object.DestroyImmediate(ship.gameObject);
        Clean(wm);

        // past the start world in orbit: Desert (begun in Frost) -> past Space -> Frost's orbit -> past Frost -> Verdant: the loop
        // counts as Frost is passed over (once), every boss again; landing on Verdant says LOOP 2
        ResetSaves();
        FreshScene(6, 6);
        PlanetfallCatalog.Enabled = true;
        BeginRealRun();
        ShowSky(0);
        wm = World(1);
        ship = Ship();
        OpenGateway(wm);
        FlyToSling(wm);
        space = true;
        ThroughSwing(wm, ref space, SpecOf(0), 1);
        bool wrapped = OrbitGateway(wm, 6, 1) && RunLoop.Index == 0 && !BossEncounter.DoneInWorld(6) && !PlanetSkip.IsSkipped(0);
        again = SlingAgain(wm, 1, 2, ref space);
        bool looped = OrbitGateway(wm, 6, 2) && RunLoop.Index == 1;
        banner = LandIn(wm, ship, 2, out clouds, out descent);
        Check("chain past the start world: Desert -> past Space -> Frost's orbit (round the chain, no loop yet) -> past Frost -> Verdant: LOOP 2 once",
              wrapped && again && looped && clouds && space && WorldManager.CurrentIndex == 2 && RunLoop.Index == 1 && banner == "Verdant  LOOP 2");
        Object.DestroyImmediate(ship.gameObject);
        Clean(wm);
    }

    // ---- 9. one still sheet ------------------------------------------------------------------------

    const int CellW = 270, CellH = 585;

    static void StillSheet(string path)
    {
        ResetSaves();
        FreshScene(0, 0);
        PlanetfallCatalog.Enabled = true;   // Frost's planet waits in orbit, as in the game
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.02f, .02f, .06f);
        cam.aspect = CellW / (float)CellH;
        // the sky WorldManager's presentation drives (WorldBackdrop.Instance): Space's, as at Frost's gateway
        WorldBackdrop backdrop = null;
        try { ShowSky(0); backdrop = WorldBackdrop.Instance; for (int i = 0; i < 60; i++) backdrop.Step(Dt); }
        catch (System.Exception e) { Debug.Log("[SKIP] sheet backdrop: " + e.Message); }
        var wm = World();
        var ship = Ship();
        ship.GetComponent<SpriteRenderer>().sprite = ShipArrow();
        ship.localScale = Vector3.one;
        OpenGateway(wm);
        for (int i = 0; i < 200 && Planetfall.Live != null; i++) Planetfall.Live.Step(Dt);
        PortalPressure.Tick(PortalPressure.GraceSeconds + PortalPressure.LevelSeconds * 10f + .01f);
        // capture, swing, fling into the flash, out in Space, Verdant coming on station, waiting in its orbit (the pilot
        // flies in at 7.6 s), the descent's swell (still Space's sky), the clouds breaking over Verdant
        float[] moments = { .5f, 1.3f, 1.9f, 2.45f, 4.6f, 7.5f, 9.2f, 13.2f };
        const float landAt = 7.6f;
        var shots = new List<Texture2D>();
        var rt = new RenderTexture(CellW, CellH, 24);
        cam.targetTexture = rt;
        bool sheetGateway = Planetfall.Live != null;
        var gatewayStage = GameObject.Find("~PlanetfallStage");
        if (OrbitSling.Due) OrbitSling.Begin(wm);
        float t = 0f;
        var skies = new List<string>();
        foreach (float at in moments)
        {
            while (t < at - 1e-4f)
            {
                frame++;
                if (OrbitSling.Live != null) OrbitSling.Live.Step(Dt);
                if (PortalArrival.Live != null) PortalArrival.Live.Step(Dt);
                if (Planetfall.Live != null && Planetfall.Live.State != Planetfall.Stage.Done) Planetfall.Live.Step(Dt);
                if (t >= landAt && WorldManager.InSlingOrbit && Planetfall.Live != null && Planetfall.Live.State == Planetfall.Stage.Approach)
                    Planetfall.Live.Commit(ship);
                // (edit mode calls no OnDestroy: the planet the sling killed leaves its stage behind; play mode tears it down)
                if (gatewayStage != null && !OrbitSling.Active) { Object.DestroyImmediate(gatewayStage); gatewayStage = null; }
                try { if (WorldBackdrop.Instance != null) WorldBackdrop.Instance.Step(Dt); } catch (System.Exception) { }
                t += Dt;
            }
            skies.Add(at + "s " + (Sky() ?? "-"));
            cam.Render();
            var tex = new Texture2D(CellW, CellH, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, CellW, CellH), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            shots.Add(tex);
        }
        cam.targetTexture = null;
        var sheet = new Texture2D(CellW * shots.Count + 4 * (shots.Count + 1), CellH + 8, TextureFormat.RGB24, false);
        var fill = new Color32[sheet.width * sheet.height];
        for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(20, 22, 30, 255);
        sheet.SetPixels32(fill);
        for (int i = 0; i < shots.Count; i++) sheet.SetPixels(4 + i * (CellW + 4), 4, CellW, CellH, shots[i].GetPixels());
        sheet.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Debug.Log("[SKIP] still sheet (" + string.Join(", ", skies) + "; gateway " + (sheetGateway ? "planet" : "portal") + ") -> " + path);
        Object.DestroyImmediate(ship.gameObject);
        if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        rt.Release();
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        Clean(wm);
    }

    static Sprite ShipArrow()
    {
        const int n = 16;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int half = (y * 7) / n;   // wider at the bottom: a nose-up arrow
            bool body = Mathf.Abs(x - 7.5f) <= 7 - half;
            bool core = Mathf.Abs(x - 7.5f) <= 3 - half / 2 && y > 3;
            tex.SetPixel(x, n - 1 - y, body ? (core ? new Color(1f, .95f, .7f) : new Color(.95f, .75f, .3f)) : Color.clear);
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 32f);
    }
}
