using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE LANDFALL'S SWITCH FRAME DOES NOT HITCH.
//
// "When we land fall there is a bit of jerk": everything piled onto the one frame the planetfall's clouds hide the world
// change on (PlanetfallTimeline.SwitchAt). The whole next BackdropSet was built there (every atlas's manifest parsed and
// every cell cut into a sprite, the director's pools and lights, direct Resources.Loads the preload never saw), an asset
// sweep ran on that same frame and again when the 1.1 s cross-fade nobody could see ended, and the saved world was
// written to disk. This suite flies the real Planetfall.Step frame by frame through a mid-run arrival and a run-start
// entry on the three story-loop layouts (Frost v2, Verdant v3, Tide v3) and pins, on the switch frame and its neighbours:
//
//   1  the timeline: the backdrop is staged only under total cloud cover, with frames to spare before the switch
//   2  no backdrop build file loads with Resources.Load directly (a source ban: the preload's seam must see every load)
//   3  after the preload is done, staging and switching load NOTHING synchronously
//   4  the set is built over the frames BEFORE the switch (a phase a frame) and only taken on it: no atlas cell is cut and
//      next to no backdrop object is created on the switch frame; nothing is cross-faded (the old set is gone at once)
//   5  exactly ONE asset sweep per descent, SweepDelayFrames after the switch, still under the clouds, never on it
//   6  the saved world is not written to disk on the switch frame (PrefsSaver has it)
//   7  an allocation budget that INCLUDES the switch frame (PlanetfallTest.NoAllocations skips SwitchAt +- .1)
//   8  an aborted descent, and a swap to another world, leave no staged set and no cut atlas behind
//   9  a staged atlas is the same atlas as one cut whole; a run-start hold whose pump dies keeps its unfinished requests
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod PlanetfallHitchTest.Run
public static class PlanetfallHitchTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PFHITCH] PASS  " : "[PFHITCH] FAIL  ") + what);
        if (!ok) fails++;
    }
    static void Info(string what) { Debug.Log("[PFHITCH] INFO  " + what); }

    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;
    const float Dt = 1f / 60f;
    static int frame;

    // Budgets. The switch frame still does the world change itself (rails, music, score, the old set's teardown, the
    // lazy art queue); what it must no longer do is build the backdrop.
    public const int SwitchFrameBackdropObjects = 8;       // GameObjects made under the backdrop on the switch frame
    // Measured on CI: the switch frame 23..27 KB (760 KB the first time a world change runs in the process: one-time
    // statics), a staging frame 250..500 KB (the director's own build, on a frame of its own).
    public const long SwitchFrameBytes = 1024 * 1024;      // managed allocation on the switch frame
    public const long WarmSwitchFrameBytes = 96 * 1024;    // ... once a world change has run before (every arrival after the first)
    public const long StageFrameBytes = 1024 * 1024;       // ... and on any one staging frame (the build, spread out)

    public static int Execute()
    {
        fails = 0;
        arrivals = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            PerfTier.Force(false);
            Timeline();
            SourceBan();
            StagedAtlasIsTheSameAtlas();
            RunStartHoldSurvivesItsPump();
            // (world index, the story-loop layout)
            Arrival(1, 2, false);
            Arrival(1, 2, true);
            Arrival(2, 3, false);
            Arrival(2, 3, true);
            Arrival(4, 3, false);
            Arrival(4, 3, true);
            Aborted();
        }
        finally
        {
            if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
            ArtWarm.SyncLoader = null;
            WorldArtPreload.SyncLoader = null;
            WorldArtPreload.Clear();
            AssetSweep.Reset();
            PerfTier.Force(null);
            foreach (var w in BackdropVariants.ShippedWorlds) BackdropVariants.For(w).Reset();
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
            WorldArtCaches.Release();
            WorldArtCaches.Reset();
            ArtWarm.Forget();
            buttonClicks.playerDied = false;
            moveBackGround.speed = 0f;
        }
        Debug.Log("[PFHITCH] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // ---- 1 ----
    static void Timeline()
    {
        float from = PlanetfallTimeline.StageFrom, to = PlanetfallTimeline.SwitchAt;
        bool covered = true;
        for (float t = from; t <= PlanetfallTimeline.SwitchAt + Planetfall.SweepDelayFrames * Planetfall.MaxStep + .2f; t += .01f)
            covered &= PlanetfallTimeline.Cover(t) >= .999f;
        Check("the backdrop is staged, switched and swept under total cloud cover (" + from + " s .. " + to + " s and on)", covered && from < to);
        // even at the step clamp (10 fps) the phases fit before the switch: the root, then BuildPhases
        int slowFrames = Mathf.FloorToInt((to - from) / Planetfall.MaxStep);
        Check("... with frames to spare at the slowest step (" + slowFrames + " >= " + (BackdropSet.BuildPhases + 1) + ")", slowFrames >= BackdropSet.BuildPhases + 1);
        Check("the sweep waits a few frames and still lands before the clouds part",
              Planetfall.SweepDelayFrames >= 2 && PlanetfallTimeline.SwitchAt + (Planetfall.SweepDelayFrames + 1) * Planetfall.MaxStep < PlanetfallTimeline.CloudsOutFrom);
    }

    // ---- 2 ----
    // Space's own pieces (its sun, stations, rocks) still load directly: Space is never a landfall's destination.
    static readonly HashSet<string> DirectLoadAllowed = new HashSet<string>
    {
        "MenuBackdrop.cs", "SpaceSun.cs", "SpaceExtras.cs", "SpaceStationLights.cs", "SpaceRockTypes.cs", "BackdropDirectors.cs",
        "AltitudeVeil.cs",   // the altitude change's own cloud veil (mid-level, not a backdrop build)
    };

    static void SourceBan()
    {
        var bad = new List<string>();
        int files = 0;
        var direct = new Regex(@"Resources\s*\.\s*Load\s*[<(]");
        foreach (string path in Directory.GetFiles("Assets/Scripts/Worlds/Backdrop", "*.cs", SearchOption.AllDirectories))
        {
            files++;
            string name = Path.GetFileName(path);
            if (DirectLoadAllowed.Contains(name)) continue;
            int n = direct.Matches(TestHarness.StripComments(File.ReadAllText(path))).Count;
            if (n > 0) bad.Add(name + " x" + n);
        }
        Check("no backdrop build file calls Resources.Load directly (" + files + " files; they ask WorldArtPreload.Load, which the preload answers): " +
              string.Join(", ", bad), bad.Count == 0 && files > 40);
        string wm = File.ReadAllText("Assets/Scripts/Worlds/WorldManager.cs");
        int setter = wm.IndexOf("public static int CurrentIndex", System.StringComparison.Ordinal);
        string body = wm.Substring(setter, wm.IndexOf("int spaceLegWorld", setter, System.StringComparison.Ordinal) - setter);
        Check("the saved world is handed to PrefsSaver, not written on the world change's frame",
              body.Contains("PrefsSaver.MarkDirty()") && !TestHarness.StripComments(body).Contains("PlayerPrefs.Save()"));
        string pf = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Worlds/Planetfall/Planetfall.cs"));
        Check("the planetfall swaps without a cross-fade under cover and never sweeps on the switch frame",
              pf.Contains("wm.Advance(false, crossfade)") && pf.Contains("wm.ShowEntryWorld(crossfade)") &&
              pf.Contains("++sinceSwitch >= SweepDelayFrames") && pf.Contains("else if (switched"));
    }

    // ---- 9 ----
    static void StagedAtlasIsTheSameAtlas()
    {
        string path = BackdropCatalog.Folder("Frost") + "props";
        var tex = Resources.Load<Texture2D>(path);
        var json = Resources.Load<TextAsset>(path);
        Check("Frost's props atlas is installed", tex != null && json != null);
        if (tex == null || json == null) return;
        var whole = new BackdropAtlas(tex, json);
        BackdropAtlas.ResetCounters();
        var staged = BackdropAtlas.Staged(tex, json);
        Check("a staged atlas parses its manifest and cuts nothing (" + staged.Count + " cells)",
              staged.Count == whole.Count && staged.Count > 100 && !staged.Sliced && BackdropAtlas.SpritesCut == 0);
        string probe = null;
        foreach (var name in new[] { "whale_00", "station_00", "lab_00" }) if (probe == null && whole.Has(name)) probe = name;
        if (probe == null) probe = FirstName(json);
        var early = staged.Get(probe);
        Check("... a cell asked for before its turn is cut on the spot, once (" + probe + ")",
              early != null && BackdropAtlas.SpritesCut == 1 && staged.Get(probe) == early && BackdropAtlas.SpritesCut == 1 && staged.Has(probe));
        bool stepped = staged.SliceStep(40);
        Check("... a step cuts its budget and no more (" + BackdropAtlas.SpritesCut + ")", !stepped && BackdropAtlas.SpritesCut == 41);
        int guard = 0;
        while (!staged.SliceStep(40) && guard++ < 1000) { }
        Check("... and the steps end with every cell cut exactly once (" + BackdropAtlas.SpritesCut + " of " + staged.Count + ")",
              staged.Sliced && BackdropAtlas.SpritesCut == staged.Count);
        var a = whole.Get(probe);
        Check("... the same sprite as the atlas cut whole (rect, pivot, pixels per unit)",
              a != null && a.rect == early.rect && a.pivot == early.pivot && Mathf.Approximately(a.pixelsPerUnit, early.pixelsPerUnit) &&
              a.name == early.name && Mathf.Approximately(whole.PixelScale, staged.PixelScale));
        Check("... and a name the atlas does not have is null either way", staged.Get("no_such_cell") == null && !staged.Has("no_such_cell") && staged.Get(null) == null);
        staged.Destroy();
        whole.Destroy();
        Check("... destroyed: nothing left", staged.Count == 0 && staged.Get(probe) == null && early == null);
    }

    static string FirstName(TextAsset json)
    {
        var m = Regex.Match(json.text, "\"n\"\\s*:\\s*\"([^\"]+)\"");
        return m.Success ? m.Groups[1].Value : "";
    }

    static void RunStartHoldSurvivesItsPump()
    {
        WorldArtPreload.Clear();
        WorldArtPreload.ResetCounters();
        BackdropVariants.For("Frost").Reset();
        bool started = WorldArtPreload.QueueRunStart(1);
        Check("the menu's run-start hold begins, pinned, with its atlases cut ahead (" + WorldArtPreload.AtlasesReady + " atlases, " + WorldArtPreload.HeldCount + " assets)",
              started && WorldArtPreload.Pinned && WorldArtPreload.Done && WorldArtPreload.AtlasesReady >= 8);
        // PLAY pressed while the menu's preload is still asking: the rest waits on the queue for the game's pump
        WorldArtPreload.Request<Texture2D>("Worlds/Frost/Backdrop3/not_loaded_yet");
        int queued = WorldArtPreload.Queued, held = WorldArtPreload.HeldCount;
        WorldArtPreload.RunnerGone();
        Check("its pump dying with the menu keeps the hold AND the unfinished requests (" + WorldArtPreload.Queued + " queued)",
              queued == 1 && WorldArtPreload.Queued == 1 && WorldArtPreload.HeldCount == held && WorldArtPreload.Key == WorldArtPreload.RunStartKey(1) && !WorldArtPreload.Done);
        WorldArtPreload.Pump();
        Check("... which the next pump finishes", WorldArtPreload.Done);
        string src = File.ReadAllText("Assets/Scripts/Core/WorldArtPreload.cs");
        int at = src.IndexOf("public static void RunStarted(", System.StringComparison.Ordinal);
        string body = src.Substring(at, src.IndexOf("public static string RunStartKey", at, System.StringComparison.Ordinal) - at);
        Check("the run's start asks for the planetfall art, the rails, the song and the set pieces, and restarts the pump",
              body.Contains("QueuePlanetfall(def)") && body.Contains("QueueRails(theme)") && body.Contains("WorldMusic.PreloadNext(theme)") &&
              body.Contains("BackdropPieceStock.Want(spec.world)") && body.Contains("WorldArtPreloadRunner.Ensure()"));
        // an unpinned hold still goes with its pump, and takes its cut atlases with it
        WorldArtPreload.Clear();
        WorldArtPreload.BackdropFor("Frost");
        int ready = WorldArtPreload.AtlasesReady;
        WorldArtPreload.RunnerGone();
        Check("an unpinned hold goes with its pump, cut atlases and all (" + ready + " -> " + WorldArtPreload.AtlasesReady + ")",
              ready >= 8 && WorldArtPreload.AtlasesReady == 0 && WorldArtPreload.Key == null && WorldArtPreload.HeldCount == 0);
        BackdropVariants.For("Frost").Reset();
    }

    // ---- 3 .. 7 ----
    static int arrivals;
    struct FrameLog { public float t; public long bytes; public int synced, cut, made, swept; public bool staged, switched; }

    static void Arrival(int to, int variant, bool entry)
    {
        string name = WorldManager.Worlds[to].displayName;
        string what = name + " v" + variant + (entry ? " (run-start entry)" : " (mid-run arrival)") + ": ";
        var spec = BackdropCatalog.For(name);
        LiftoffCatalog.Enabled = false;
        FreshScene(entry ? to : to - 1);
        WorldArtPreload.SyncLoader = null;
        WorldArtPreload.Clear();
        WorldArtCaches.Release();
        WorldArtCaches.Reset();
        ArtWarm.Forget();
        var variants = BackdropVariants.For(spec.world);
        variants.Reset();
        variants.Force = variant;
        var wm = World();
        var ship = Ship();

        // the sky the ship comes in through
        SpaceSkySelection.Force(1, false);
        WorldBackdrop.Apply(WorldManager.Worlds[0], false);
        var wb = WorldBackdrop.Instance;
        Check(what + "the Space sky is up before the descent", wb != null && wb.Current != null && wb.Current.Spec.world == "Space");
        if (wb == null || wb.Current == null) return;

        // the preload, as the game asks for it (out of play its queue is loaded at once)
        Planetfall p;
        if (entry)
        {
            bool held = WorldArtPreload.QueueRunStart(to);
            ArtWarm.Begin(to);   // WorldManager.Start
            var kind = WorldEntry.Begin(WorldEntry.Kind.Planetfall, to);
            p = Planetfall.Live;
            Check(what + "the menu's hold is in and the entry plays", held && kind == WorldEntry.Kind.Planetfall && p != null);
        }
        else
        {
            ArtWarm.Begin(to - 1);
            WorldArtPreload.QueueNext(to - 1, to, false, name);
            FinishLevel(wm);
            p = Planetfall.Live;
            for (int i = 0; i < 60 && p != null; i++) Fly(wm, p, wb);
            Check(what + "the planet is approached and the commit taken", p != null && p.Commit(ship));
        }
        if (p == null) { Cleanup(wm, ship); return; }
        Check(what + "the preload is done before the descent needs it (" + WorldArtPreload.HeldCount + " assets held, " + WorldArtPreload.AtlasesReady + " atlases cut)",
              WorldArtPreload.Done && WorldArtPreload.Key != null && WorldArtPreload.AtlasesReady >= 4);

        // (out of play ArtWarm loads its whole queue the moment the world changes; in the game that is a few a frame,
        // off the main thread: keep it off the switch frame's measurement, as it is in play)
        ArtWarm.SyncLoader = path => null;
        var synced = new List<string>();
        WorldArtPreload.SyncLoader = (t, path) => { synced.Add(t.Name + ":" + path); return Resources.Load(path, t); };
        WorldArtPreload.ResetCounters();
        WorldBackdrop.ResetCounters();
        AssetSweep.Reset();
        int swept = 0;
        AssetSweep.Unload = () => swept++;
        int saves = PrefsSaver.SaveCount;

        // fly to just before the staging window, then log every frame through the sweep
        while (p.State == Planetfall.Stage.Descent && p.Seconds < PlanetfallTimeline.StageFrom - 3f * Dt) Fly(wm, p, wb);
        Check(what + "nothing is staged, loaded or swept before the clouds have closed (" + synced.Count + " loads)",
              wb.StagedSet == null && synced.Count == 0 && swept == 0 && wb.Current.Spec.world == "Space");
        var log = new List<FrameLog>();
        var known = new HashSet<int>();
        int switchAt = -1, guard = 0, savesAtSwitch = -1;
        bool dirtyAtSwitch = false;
        while (p.State == Planetfall.Stage.Descent && p.Seconds < PlanetfallTimeline.SwitchAt + 1f && guard++ < 600)
        {
            known.Clear();
            foreach (var tr in wb.GetComponentsInChildren<Transform>(true)) known.Add(tr.GetInstanceID());
            int s0 = synced.Count, c0 = BackdropAtlas.SpritesCut, w0 = swept;
            long bytes = TestHarness.AllocatedBytesSingle(() => Fly(wm, p, wb));
            int made = 0;
            foreach (var tr in wb.GetComponentsInChildren<Transform>(true)) if (!known.Contains(tr.GetInstanceID())) made++;
            bool switched = wb.Current != null && wb.Current.Spec.world == spec.world;
            if (switched && switchAt < 0) { switchAt = log.Count; savesAtSwitch = PrefsSaver.SaveCount; dirtyAtSwitch = PrefsSaver.Dirty; }
            log.Add(new FrameLog { t = p.Seconds, bytes = bytes, synced = synced.Count - s0, cut = BackdropAtlas.SpritesCut - c0, made = made, swept = swept - w0,
                                   staged = wb.StagedSet != null, switched = switched });
        }
        Check(what + "the world switches under the clouds", switchAt > 0 && log[switchAt].t >= PlanetfallTimeline.SwitchAt && log[switchAt].t < PlanetfallTimeline.SwitchAt + .06f);
        if (switchAt <= 0) { Cleanup(wm, ship); return; }

        // 3. nothing loads synchronously
        Check(what + "staging and switching load nothing synchronously (" + synced.Count + ": " + string.Join(", ", synced) + ")", synced.Count == 0);

        // 4. built before, taken on
        int stageFrames = 0, firstStage = -1, builtFrames = 0, madeBefore = 0, cutBefore = 0;
        long worstStage = 0;
        for (int i = 0; i < switchAt; i++)
        {
            if (!log[i].staged) continue;
            if (firstStage < 0) firstStage = i;
            stageFrames++;
            if (log[i].made > 0) builtFrames++;
            madeBefore += log[i].made;
            cutBefore += log[i].cut;
            worstStage = System.Math.Max(worstStage, log[i].bytes);
        }
        var sw = log[switchAt];
        Info(what + "staged over " + stageFrames + " frames from " + (firstStage >= 0 ? log[firstStage].t.ToString("F2") : "-") + " s (" + madeBefore +
             " objects in " + builtFrames + " frames, worst frame " + worstStage + " B); switch frame at " + sw.t.ToString("F3") + " s: " + sw.made + " objects, " +
             sw.cut + " cells cut, " + sw.bytes + " B");
        Check(what + "the set is built over the frames before the switch (" + builtFrames + " building frames, first at " +
              (firstStage >= 0 ? log[firstStage].t.ToString("F2") : "-") + " s)",
              firstStage >= 0 && log[firstStage].t >= PlanetfallTimeline.StageFrom && builtFrames >= BackdropSet.BuildPhases && madeBefore > 20);
        Check(what + "... and only taken on it: built whole in the swap " + WorldBackdrop.BuiltInShow + " times, taken staged " + WorldBackdrop.TakenStaged,
              WorldBackdrop.BuiltInShow == 0 && WorldBackdrop.TakenStaged == 1 && wb.StagedSet == null);
        Check(what + "the switch frame cuts no atlas cell and makes at most " + SwitchFrameBackdropObjects + " backdrop objects (" + sw.cut + " cells, " + sw.made + " objects)",
              sw.cut == 0 && sw.made <= SwitchFrameBackdropObjects);
        Check(what + "the preload had cut the atlases: none is cut while staging either (" + cutBefore + " cells), " + WorldArtPreload.AtlasesTaken + " taken ready",
              cutBefore == 0 && WorldArtPreload.AtlasesTaken >= 4);
        Check(what + "no cross-fade nobody can see: the planet is up whole and the sky is gone on the switch frame (variant " + wb.Current.Variant + ")",
              wb.Current.Spec.world == spec.world && wb.Current.Variant == variant && Mathf.Approximately(wb.Current.Alpha, 1f) && wb.Current.Complete &&
              wb.transform.Find("Backdrop_Space") == null);

        // 5. one sweep, after, under cover
        int sweptAt = -1, sweeps = 0;
        for (int i = 0; i < log.Count; i++) if (log[i].swept > 0) { sweeps += log[i].swept; if (sweptAt < 0) sweptAt = i; }
        Check(what + "exactly one asset sweep, " + Planetfall.SweepDelayFrames + " frames after the switch and never on it (swept " + sweeps + "x, frame +" + (sweptAt - switchAt) + ")",
              sweeps == 1 && sw.swept == 0 && sweptAt == switchAt + Planetfall.SweepDelayFrames && log[sweptAt].t < PlanetfallTimeline.CloudsOutFrom);

        // 6. the save
        Check(what + "the saved world is not written on the switch frame (PrefsSaver has it" + (entry ? "" : ": dirty") + ")",
              savesAtSwitch == saves && (entry || dirtyAtSwitch));

        // 7. allocation, the switch frame included
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long around = 0;
        for (int i = switchAt + 1; i < log.Count && i <= switchAt + 6; i++) around = System.Math.Max(around, log[i].bytes);
        Info(what + "allocation: switch frame " + sw.bytes + " B, worst staging frame " + worstStage + " B, worst of the six frames after " + around + " B");
        Check(what + "the allocation meter works", meter && sw.bytes >= 0);
        long budget = arrivals++ == 0 ? SwitchFrameBytes : WarmSwitchFrameBytes;
        Check(what + "the switch frame allocates no more than " + budget + " B (" + sw.bytes + ")", sw.bytes >= 0 && sw.bytes <= budget);
        Check(what + "no staging frame allocates more than " + StageFrameBytes + " B (" + worstStage + ")", worstStage <= StageFrameBytes);

        // the rest of the descent: one sweep in all, control back, nothing synchronous on the way
        for (int i = 0; i < 900 && Planetfall.Live != null && p.State != Planetfall.Stage.Done; i++) Fly(wm, p, wb);
        Check(what + "the descent ends with that one sweep and no synchronous load (" + swept + " sweeps, " + synced.Count + " loads)",
              swept == 1 && !AssetSweep.Pending && synced.Count == 0 && wb.StagedSet == null);
        WorldArtPreload.SyncLoader = null;
        ArtWarm.SyncLoader = null;
        Cleanup(wm, ship);
    }

    // ---- 8 ----
    static void Aborted()
    {
        LiftoffCatalog.Enabled = false;
        FreshScene(0);
        WorldArtPreload.SyncLoader = null;
        WorldArtPreload.Clear();
        var variants = BackdropVariants.For("Frost");
        variants.Reset();
        variants.Force = 2;
        var wm = World();
        var ship = Ship();
        SpaceSkySelection.Force(1, false);
        WorldBackdrop.Apply(WorldManager.Worlds[0], false);
        var wb = WorldBackdrop.Instance;
        WorldArtPreload.QueueNext(0, 1, false, "Frost");
        FinishLevel(wm);
        var p = Planetfall.Live;
        for (int i = 0; i < 60; i++) Fly(wm, p, wb);
        p.Commit(ship);
        int guard = 0;
        while (p.Seconds < PlanetfallTimeline.StageFrom + 1.5f * Dt && guard++ < 600) Fly(wm, p, wb);
        Check("aborted: the descent was staging Frost's backdrop (a part-built set under the sky)",
              wb.StagedSet != null && !wb.StagedSet.Built && wb.transform.Find("Backdrop_Frost") != null && wb.Current.Spec.world == "Space");
        // a developer jump / the scene going kills the planetfall before its switch
        p.SendMessage("OnDestroy");
        Object.DestroyImmediate(p.gameObject);
        Check("aborted: the staged set goes with the descent; the sky is untouched",
              wb.StagedSet == null && wb.transform.Find("Backdrop_Frost") == null && wb.Current != null && wb.Current.Spec.world == "Space" && wb.Current.Complete);
        // ... and a set staged for one world is dropped by a swap to another
        WorldBackdrop.Stage(WorldManager.Worlds[1]);
        WorldBackdrop.Stage(WorldManager.Worlds[1]);
        bool was = wb.StagedSet != null;
        WorldBackdrop.ResetCounters();
        WorldBackdrop.Apply(WorldManager.Worlds[2], false);
        Check("a swap to another world drops the staged one and builds its own",
              was && wb.StagedSet == null && wb.transform.Find("Backdrop_Frost") == null && wb.Current.Spec.world == "Verdant" && WorldBackdrop.BuiltInShow == 1 && WorldBackdrop.TakenStaged == 0);
        // staging the world already showing is a no-op
        Check("staging the world already up does nothing", WorldBackdrop.Stage(WorldManager.Worlds[2]) && wb.StagedSet == null);
        WorldArtPreload.Clear();
        Check("... and letting go of the hold leaves no cut atlas behind", WorldArtPreload.AtlasesReady == 0 && WorldArtPreload.HeldCount == 0);
        Cleanup(wm, ship);
    }

    // ---- fixtures (PlanetfallTest's) ----------------------------------------

    static void Cleanup(WorldManager wm, Transform ship)
    {
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        foreach (var portal in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) Object.DestroyImmediate(portal.gameObject);
        var backdrop = WorldBackdrop.Instance;
        if (backdrop != null) { backdrop.SendMessage("OnDestroy"); Object.DestroyImmediate(backdrop.gameObject); }
        if (ship != null) Object.DestroyImmediate(ship.gameObject);
        if (wm != null) Object.DestroyImmediate(wm.gameObject);
        WorldArtPreload.SyncLoader = null;
        WorldArtPreload.Clear();
        AssetSweep.Reset();
        LiftoffCatalog.Enabled = true;
    }

    static void FreshScene(int world)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = 1080f / 2340f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2340);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        score.pauseCounter = 0;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        ShipStartSpeed.EquippedHudOverride = () => ShipStartSpeed.StockHud;
        frame = 90000;
        SpeedRamp.FrameOverride = () => frame;
        SpeedRamp.DeltaOverride = () => Dt;
        SpeedRamp.ResetFrameGuard();
        SpeedRamp.ResetBoost();
        ResumeSlowMo.ClockOverride = () => frame * Dt;
        ResumeSlowMo.ResetRun();
    }

    static WorldManager World()
    {
        var wm = new GameObject("~WorldManager").AddComponent<WorldManager>();
        wm.SendMessage("Awake");
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, wm.WorldDistance);
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(wm, true);
        return wm;
    }

    static void FinishLevel(WorldManager wm)
    {
        typeof(BossEncounter).GetField("doneWorld", Stat).SetValue(null, WorldManager.CurrentIndex);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, 0f);
        wm.EndLevel();
    }

    static Transform Ship()
    {
        var go = new GameObject("~Ship");
        go.AddComponent<movePlayer>();
        go.AddComponent<SpriteRenderer>().sortingOrder = 0;
        var child = new GameObject("Plume");
        child.transform.SetParent(go.transform, false);
        child.AddComponent<SpriteRenderer>().sortingOrder = -1;
        go.transform.position = new Vector3(-1f, -3f, 0f);
        return go.transform;
    }

    // One frame the way the game runs it: the world's clock, the planetfall, then the backdrop.
    static void Fly(WorldManager wm, Planetfall p, WorldBackdrop wb)
    {
        frame++;
        if (!WorldManager.Flying) return;
        if (wm != null) wm.Tick(Dt);
        if (p != null && p.State != Planetfall.Stage.Done) p.Step(Dt);
        if (wb != null) wb.Step(Dt);
    }
}
