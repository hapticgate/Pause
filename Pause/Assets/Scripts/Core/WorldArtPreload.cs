using System.Collections.Generic;
using UnityEngine;

// The NEXT world's art, loaded before the swap needs it.
//
// When the gateway opens (WorldManager.OpenPortal) the destination's paths (backdrop tiles, fx / anim atlases, wrap shader,
// planetfall textures) are requested with Resources.LoadAsync, MaxInFlight at a time. The loaded objects are HELD so an
// asset sweep (AssetSweep) cannot free them; Load<T>(path) answers from the held set, else a synchronous Resources.Load.
// A key is requested once; a different key, Release or Clear lets go. Out of play, Pump loads the queue synchronously (SyncLoader).
public static class WorldArtPreload
{
    public const int MaxInFlight = 1;

    // Test seam: replaces the synchronous load (type, path) -> object.
    public static System.Func<System.Type, string, Object> SyncLoader;

    // `then`: called with the loaded object (never null) the moment it arrives -- a manifest that names more art to ask for
    // (Frost's site layout -> its decals and strips, Verdant's overlay list -> its strips).
    struct Item { public string path; public System.Type type; public string fallback; public System.Action<Object> then; }

    static readonly Queue<Item> queue = new Queue<Item>();
    static readonly List<ResourceRequest> inFlight = new List<ResourceRequest>(MaxInFlight);
    static readonly List<string> inFlightKey = new List<string>(MaxInFlight);
    static readonly List<Item> inFlightItem = new List<Item>(MaxInFlight);
    static readonly Dictionary<string, Object> held = new Dictionary<string, Object>();
    static readonly HashSet<string> asked = new HashSet<string>();
    static readonly HashSet<string> missing = new HashSet<string>();   // asked for and not installed: answered null from the cache too
    // The atlases (texture + manifest at one path) asked for with RequestAtlas: once the loads are in, each is made a
    // staged BackdropAtlas and cut AtlasCellsPerPump cells a frame, so the swap's BackdropSet takes it whole (TakeAtlas)
    // instead of parsing the manifest and creating every sprite on the swap frame. Not taken: destroyed by Clear.
    public const int AtlasCellsPerPump = 48;
    static readonly List<string> atlasPaths = new List<string>();
    static readonly Dictionary<string, BackdropAtlas> atlases = new Dictionary<string, BackdropAtlas>();
    static int atlasAt;
    static bool AtlasesPending { get { return atlasAt < atlasPaths.Count; } }
    public static int AtlasesReady { get { return atlases.Count; } }
    public static int AtlasesTaken { get; private set; }

    // The planetfall's procedural textures (PlanetfallProc) still being drawn, a fixed pixel budget per Pump.
    static bool warmProc;
    // A run-start hold (BeginRunStart) lives through the menu -> gameS1 scene load.
    public static bool Pinned { get; private set; }
    public const string RunStartPrefix = "start:";

    public static string Key { get; private set; }
    // The backdrop world the held art is for (Next): the swap that shows it lets go of the hold.
    public static string Target { get; private set; }
    public static int Hits { get; private set; }
    public static int SyncLoads { get; private set; }
    public static int AsyncStarted { get; private set; }
    public static int Queued { get { return queue.Count; } }
    public static int InFlight { get { return inFlight.Count; } }
    public static int HeldCount { get { return held.Count; } }
    public static bool Done { get { return queue.Count == 0 && inFlight.Count == 0 && !warmProc && !AtlasesPending && !BackdropPieceStock.Filling; } }
    public static bool Holds(string path, System.Type type) { return held.ContainsKey(K(type, path)); }

    static string K(System.Type t, string path) { return t.Name + ":" + path; }

    // The loader every swap-time site uses: the preloaded object when there is one, else a synchronous load.
    public static T Load<T>(string path) where T : Object
    {
        Object o;
        if (held.TryGetValue(K(typeof(T), path), out o) && o != null) { Hits++; return (T)o; }
        if (missing.Contains(K(typeof(T), path))) { Hits++; return null; }
        SyncLoads++;
        return SyncLoader != null ? SyncLoader(typeof(T), path) as T : Resources.Load<T>(path);
    }

    // Queues one asset (once per path+type); `fallback` is asked for when the first is not there (anim_hires -> anim).
    public static void Request<T>(string path, string fallback = null, System.Action<Object> then = null) where T : Object
    {
        if (string.IsNullOrEmpty(path) || !asked.Add(K(typeof(T), path))) return;
        queue.Enqueue(new Item { path = path, type = typeof(T), fallback = fallback, then = then });
    }

    // Queues an atlas: its texture and manifest, and (once both are held) its cutting, a few cells a frame.
    public static void RequestAtlas(string path, string fallback = null)
    {
        if (string.IsNullOrEmpty(path)) return;
        Request<Texture2D>(path, fallback);
        Request<TextAsset>(path, fallback);
        if (!atlasPaths.Contains(path)) atlasPaths.Add(path);
        if (fallback != null && !atlasPaths.Contains(fallback)) atlasPaths.Add(fallback);
    }

    // The swap's atlas loader: the preloaded atlas at `path`, already cut (the caller owns and destroys it), or null.
    public static BackdropAtlas TakeAtlas(string path)
    {
        BackdropAtlas a;
        if (path == null || !atlases.TryGetValue(path, out a)) return null;
        atlases.Remove(path);
        AtlasesTaken++;
        Hits += 2;   // its texture and its manifest, neither loaded now
        return a;
    }

    // One frame of atlas cutting, once every load is in (a fallback or a follow-up may still be queueing art).
    static void PumpAtlases(int cells)
    {
        while (cells > 0 && atlasAt < atlasPaths.Count && queue.Count == 0 && inFlight.Count == 0)
        {
            string path = atlasPaths[atlasAt];
            BackdropAtlas a;
            if (!atlases.TryGetValue(path, out a))
            {
                Object tex, json;
                held.TryGetValue(K(typeof(Texture2D), path), out tex);
                held.TryGetValue(K(typeof(TextAsset), path), out json);
                if (tex == null || json == null) { atlasAt++; continue; }   // not installed: nothing to cut
                a = BackdropAtlas.Staged((Texture2D)tex, (TextAsset)json);
                atlases[path] = a;
                cells -= 8;   // the manifest's parse is this frame's share
                continue;
            }
            int before = BackdropAtlas.SpritesCut;
            if (a.SliceStep(cells)) atlasAt++;
            cells -= Mathf.Max(1, BackdropAtlas.SpritesCut - before);
        }
    }

    // Starts preloading under `key` ("backdrop:Desert"). The same key again does nothing (no double loads);
    // another key lets go of the previous hold first. `fill` queues the paths (Request calls).
    public static bool Begin(string key, System.Action fill)
    {
        if (Key == key) return false;
        Clear();
        Key = key;
        fill();
        if (Application.isPlaying) WorldArtPreloadRunner.Ensure(); else Pump();
        return true;
    }

    // One frame: collect finished requests, keep MaxInFlight going.
    public static void Pump()
    {
        BackdropPieceStock.Pump();   // the destination's pooled set pieces, a few a frame, inactive
        if (CloudShadowArt.Pending) CloudShadowArt.Pump(Application.isPlaying ? 1.5f : float.MaxValue);
        for (int i = inFlight.Count - 1; i >= 0; i--)
        {
            var r = inFlight[i];
            if (r != null && !r.isDone) continue;
            if (r != null && r.asset != null)
            {
                held[inFlightKey[i]] = r.asset;
                var then = inFlightItem[i].then;
                if (then != null) Follow(then, r.asset);
            }
            else if (r != null)
            {
                missing.Add(inFlightKey[i]);
                var done = inFlightItem[i];
                if (done.fallback != null) queue.Enqueue(new Item { path = done.fallback, type = done.type });   // anim_hires not installed -> anim
            }
            inFlight.RemoveAt(i);
            inFlightKey.RemoveAt(i);
            inFlightItem.RemoveAt(i);
        }
        if (cloudWarm != null && inFlight.Count == 0 && queue.Count == 0 && AltitudeClouds.WarmEntry(cloudWarm)) cloudWarm = null;
        if (warmProc)
        {
            if (!Application.isPlaying) PlanetfallProc.Ensure();
            if (!PlanetfallProc.Step()) warmProc = false;
        }
        bool sync = !Application.isPlaying || SyncLoader != null;
        while (queue.Count > 0 && (sync || inFlight.Count < MaxInFlight))
        {
            var it = queue.Dequeue();
            string key = K(it.type, it.path);
            if (sync)
            {
                var o = SyncLoader != null ? SyncLoader(it.type, it.path) : Resources.Load(it.path, it.type);
                if (o == null) missing.Add(key);
                if (o == null && it.fallback != null)
                {
                    it = new Item { path = it.fallback, type = it.type };
                    key = K(it.type, it.path);
                    o = SyncLoader != null ? SyncLoader(it.type, it.path) : Resources.Load(it.path, it.type);
                }
                if (o != null) held[key] = o; else missing.Add(key);
                if (o != null && it.then != null) Follow(it.then, o);
            }
            else
            {
                AsyncStarted++;
                inFlight.Add(Resources.LoadAsync(it.path, it.type));
                inFlightKey.Add(key);
                inFlightItem.Add(it);
                break;   // one request per frame
            }
        }
        PumpAtlases(sync ? int.MaxValue : AtlasCellsPerPump);
    }

    // A manifest arrived: it asks for the art it names (never fatal: what it would have queued just loads at the swap).
    static void Follow(System.Action<Object> then, Object asset)
    {
        try { then(asset); }
        catch (System.Exception e) { Debug.LogWarning("[WorldArtPreload] follow-up skipped: " + e.Message); }
    }

    // The swap has used the art: let go of the hold (the world's own objects keep what they use; a sweep frees the rest).
    public static void Release(string key)
    {
        if (Key == key) Clear();
    }

    // The backdrop swap to `world` has used what was preloaded: let go of the hold, unless it is for another world
    // (the run's Space sky is swapped in first while the starting planet's art is still on its way).
    public static void Swapped(string world)
    {
        if (Target != null && Target != world) return;
        Clear();
    }

    // A scene finished loading (GameStateReset): the hold goes, except a run-start hold (BeginRunStart) on its way
    // into the game scene, which is kept once and then unpinned.
    public static void SceneLoaded(string scene, bool single)
    {
        if (!single) return;
        if (Pinned && scene == "gameS1") { Pinned = false; return; }
        Clear();
        if (scene == MenuScene && Application.isPlaying) MenuPreload();
    }

    // The home screen preloads the art of the planet the next PLAY will begin on, so the run start does not load it.
    // The start world can change in the menu (hangar START WORLD); WorldManager.Start lets go of a hold that turns
    // out to be for another world, and the game then loads what it needs synchronously, as it always did.
    public const string MenuScene = "startS4";

    static void MenuPreload()
    {
        try { BeginRunStart(WorldManager.RunStartWorld(true)); }
        catch (System.Exception e) { Debug.LogWarning("[WorldArtPreload] menu preload skipped: " + e.Message); }
    }

    public static void Clear()
    {
        Pinned = false;
        queue.Clear();
        inFlight.Clear();
        inFlightKey.Clear();
        inFlightItem.Clear();
        held.Clear();
        asked.Clear();
        missing.Clear();
        foreach (var a in atlases.Values) a.Destroy();   // cut and never taken: an aborted transition, a changed start world
        atlases.Clear();
        atlasPaths.Clear();
        atlasAt = 0;
        Key = null;
        Target = null;
    }

    // The pump's scene is going away: the hold goes with it, except a run-start hold, which keeps what it already has.
    // Its unfinished loads are asked for again in the game scene (RunStarted starts a new pump): requests in flight go
    // back on the queue and their handles are let go (the scene load's own sweep may free an asset nobody holds yet).
    public static void RunnerGone()
    {
        if (!Pinned) { Clear(); return; }
        Requeued += inFlightItem.Count;
        for (int i = 0; i < inFlightItem.Count; i++) queue.Enqueue(inFlightItem[i]);
        inFlight.Clear(); inFlightKey.Clear(); inFlightItem.Clear();
    }

    // Requests a dying pump handed back to the queue (RunnerGone).
    public static int Requeued { get; private set; }

    // Tests.
    public static void ResetCounters() { Hits = SyncLoads = AsyncStarted = AtlasesTaken = Requeued = 0; }

    // ---- what a destination preloads ----

    // The backdrop of world `worldIndex` (its displayName) as a new BackdropSet will ask for it: the variant is
    // reserved now so the set uses the one that was loaded. Missing art is simply not found.
    public static void BackdropFor(string displayName)
    {
        var spec = BackdropCatalog.For(displayName);
        string key = "backdrop:" + spec.world;
        Begin(key, () => { Target = spec.world; QueueBackdrop(spec); });
    }

    // The world whose altitude clouds still need their entry-deck tones (AltitudeClouds.WarmEntry): read on a quiet Pump
    // frame after its art has loaded, never on the swap frame or when the gravity pull's warning comes up.
    static string cloudWarm;
    // (not part of Done: the art is all in; the runner only keeps pumping until the tones are read, a stage a frame)
    public static bool WarmingClouds { get { return cloudWarm != null; } }

    public static void QueueBackdrop(BackdropCatalog.Spec spec)
    {
        cloudWarm = spec.world;
        string folder = BackdropCatalog.Folder(spec.world);
        string tileFolder = folder;
        int variant = 0;
        if (spec.variantSets > 0)
        {
            // (a climb world's first set is its roots' ground set; its other bands are staged by the climb itself: ClimbBands)
            variant = ClimbTuning.IsClimbWorld(spec.world) ? ClimbBands.Variant : BackdropVariants.For(spec.world).Reserve(spec.variantSets);
            tileFolder = BackdropCatalog.TileFolder(spec.world, variant);
        }
        bool wrap = false;
        foreach (var layer in spec.layers)
        {
            if (layer.kind == BackdropCatalog.Kind.Pieces) continue;
            if (layer.wrapBlend > 0f) wrap = true;
            if (spec.world == "Space" && layer.name == "sky") continue;   // the sky is picked by SpaceSkySelection at the swap
            Request<Sprite>(tileFolder + layer.texture);
        }
        if (wrap) Request<Shader>(BackdropTile.WrapShader);
        if (Application.isPlaying && CloudShadowLayer.Enabled && CloudShadowLayer.Has(spec.world))
        {
            Request<Shader>(CloudShadowLayer.ShaderName);
            CloudShadowArt.Request();   // the cloud-shadow masks are procedural: built a slice a frame (Pump), not mid-play
        }
        foreach (var atlas in AtlasesOf(spec.world)) RequestAtlas(folder + atlas);
        foreach (var atlas in VariantAtlasesOf(spec.world)) RequestAtlas(tileFolder + atlas);
        if (spec.world == "Desert" || spec.world == "Spire") Request<TextAsset>(tileFolder + DesertTuning.GradeFileName);   // the layout's grade (its haze), data
        if (spec.world == "Desert" || spec.world == "Spire") Request<TextAsset>(tileFolder + DesertAliveTuning.File);       // a story layout's live loops (DesertAlive.cs; missing elsewhere)
        Request<Shader>(BackdropGrade.ShaderName);
        RequestAtlas(folder + BackdropCatalog.AtlasFx);
        RequestAtlas(folder + BackdropCatalog.AtlasAnimHires, folder + BackdropCatalog.AtlasAnim);
        QueueLayoutData(spec.world, folder, tileFolder, variant);
    }

    // What a planet's director loads beside its atlases while it builds (the reserved ground set's data and loose strips).
    // PlanetfallHitchTest fails when a director loads something that is not queued here.
    static void QueueLayoutData(string world, string folder, string tileFolder, int variant)
    {
        if (world == "Space")
        {
            Request<Shader>(SpaceAsteroidDrift.AdditiveShader);   // the drift's sparks
            // the run's sun (SpaceSunLayer): its disc, corona and 4096 x 2048 flare sheet, else read on the frame Space's
            // set is built -- the lift-off's swap
            string sun = BackdropCatalog.Folder("Space") + "sun_" + SpaceSunPick.Current, flares = BackdropCatalog.Folder("Space") + "flares_" + SpaceSunPick.Current;
            Request<Texture2D>(sun);
            Request<Texture2D>(sun + "_corona");
            Request<Texture2D>(flares);
            return;
        }
        // the ground planner's class grid (GroundMask.Load) and its optional context grid
        Request<TextAsset>(tileFolder + GroundMask.MaskFile);
        Request<TextAsset>(tileFolder + GroundMask.ContextFile);
        // ... and the story's gun ground (GunGround: BackdropDirector.Init loads it for every planet; absent but on the story loops)
        Request<TextAsset>(tileFolder + GunGround.File);
        switch (world)
        {
            case "Frost":
                // the layout's sites: its manifest names the decals and overlay strips (FrostDirector.BuildSites); a wild layout
                // (FrostTuning.IsWild: v1, v4) has none, so nothing is asked for it
                if (variant > 0 && !FrostTuning.IsWild(variant)) Request<TextAsset>(FrostSites.FolderOf(variant) + FrostSites.Layout, null, o => FrostSites.QueueArt(variant, o as TextAsset));
                break;
            case "Verdant":
                Request<TextAsset>(folder + VerdantAmbientCatalog.PointsFile);
                Request<TextAsset>(tileFolder + VerdantBaked.Keepouts);
                Request<TextAsset>(tileFolder + VerdantBaked.Overlays, null, o => VerdantBaked.QueueArt(tileFolder, o as TextAsset));
                Request<TextAsset>(tileFolder + VerdantBeasts.File);
                Request<Texture2D>(tileFolder + VerdantBeasts.File);
                Request<TextAsset>(tileFolder + VerdantBirds.File);
                Request<Texture2D>(tileFolder + VerdantBirds.File);
                break;
            case "Ember": Request<TextAsset>(folder + EmberAmbientCatalog.PointsFile); break;
            case "Tide": Request<TextAsset>(folder + TideAmbientCatalog.PointsFile); break;
            case "Spire":
            case "Desert": Request<TextAsset>(folder + DesertAmbientCatalog.PointsFile); break;
            case "Storm":
                Request<Shader>(SpaceAsteroidDrift.AdditiveShader);                  // the cells' light (StormProps)
                Request<TextAsset>(tileFolder + StormAliveTuning.File);              // a layout's story life (StormAlive.cs)
                break;
        }
    }

    // The menu, for a run that will begin on `world` with its planetfall (WorldEntry): the planet's backdrop and planetfall
    // art load now, a frame apart, and are held through the scene load so Planetfall.SpawnEntry and the swap find them.
    // Skipped on a low-end phone (the hold is tens of MB while the menu is up) and when nothing is to be preloaded.
    // WorldManager.Start lets go of a hold that is for another world.
    public static bool BeginRunStart(int world)
    {
        if (!Application.isPlaying) return false;
        // the planet's song too (a streaming clip: no hold to speak of, so every phone asks): the entry's first frame
        // starts it (Planetfall.StartLandingMusic) and would otherwise open the file there
        if (world >= 0 && world < WorldManager.Worlds.Length && WorldEntry.Plan(world, false) == WorldEntry.Kind.Planetfall)
            WorldMusic.PreloadNext(WorldManager.Worlds[world]);
        return QueueRunStart(world);
    }

    // BeginRunStart without the play-mode guard (edit-mode suites drive it).
    public static bool QueueRunStart(int world)
    {
        if (PerfTier.LowEnd) return false;
        if (WorldEntry.Plan(world, false) != WorldEntry.Kind.Planetfall) return false;
        var def = PlanetfallCatalog.For(world - 1, world, false);
        if (def == null || world < 0 || world >= WorldManager.Worlds.Length) return false;
        string name = WorldManager.Worlds[world].displayName;
        bool started = Begin(RunStartKey(world), () =>
        {
            var spec = BackdropCatalog.For(name);
            Target = spec.world;
            QueuePlanetfall(def);
            QueueRails(WorldManager.Worlds[world]);
            QueueBackdrop(spec);
        });
        if (started) Pinned = true;
        return started;
    }

    // WorldManager.Start: the run begins on `world`. A hold from the menu for another world goes; a planetfall start with
    // no menu hold preloads its own planet now, so the clouds' swap (ShowEntryWorld) is a cache hit.
    // Either way it asks for everything the entry's swap uses: the planetfall art, the rails, the planet's song and its
    // pooled set pieces (BackdropPieceStock), on every phone -- a low-end one skips only the MENU's long hold (QueueRunStart).
    public static void RunStarted(int world, bool planetfall)
    {
        if (Key != null && Key.StartsWith(RunStartPrefix) && Key != RunStartKey(world)) Clear();
        if (!planetfall || !Application.isPlaying) return;
        var theme = WorldManager.Worlds[world];
        var spec = BackdropCatalog.For(theme.displayName);
        WorldMusic.PreloadNext(theme);
        BackdropPieceStock.Want(spec.world);
        if (Key != RunStartKey(world))
        {
            Begin(RunStartKey(world), () =>
            {
                Target = spec.world;
                var def = PlanetfallCatalog.For(world - 1, world, false);
                if (def != null) QueuePlanetfall(def);
                QueueRails(theme);
                QueueBackdrop(spec);
            });
        }
        // a menu hold whose pump died with the menu (RunnerGone put its unfinished requests back), and the stock's build
        WorldArtPreloadRunner.Ensure();
    }

    public static string RunStartKey(int world) { return RunStartPrefix + world; }

    // The piece atlases (sprite sheet + manifest) each world's directors ask for when the backdrop is built.
    // PerfPass2Test.EveryWorldSwapIsPreloaded fails when a director asks for one that is not listed here. An atlas
    // listed but not installed is simply remembered as missing. (The fx / anim atlases are queued by QueueBackdrop itself.)
    // The sea life v2 sheet is added only while it plays (BackdropCatalog.SeaLifeV2): off, the director never asks for it.
    static string[] SeaLife(string[] atlases, string sea)
    {
        if (!BackdropCatalog.SeaLifeV2) return atlases;
        var all = new string[atlases.Length + 1];
        atlases.CopyTo(all, 0);
        all[atlases.Length] = sea;
        return all;
    }

    public static string[] AtlasesOf(string world)
    {
        switch (world)
        {
            case "Space": return new[] { "extras", "neon_frames", "asteroid_fx", "twinkle", "nebula", "debris", "outposts", "docks", SpaceDirector.StoryAtlas, SpaceDirector.LandmarkAtlas,
                                         SpaceAsteroidDrift.AtlasName, SpaceAsteroidDrift.FxAtlasName };
            case "Frost": return SeaLife(new[] { "landmarks", "sites", "weather", "smoke", "steam", "fire_lights", "beacons", "aurora", "docks", "props", FrostPropsTuning.ScarAtlas }, FrostPropsTuning.SeaLifeAtlas);
            case "Verdant": return new[] { "fires", "sites", "weather", "lights", "smoke", "wildfire", "firesmoke", "leaks" };
            case "Ember": return new[] { "fires", "sites", "weather", "lights", "smoke", "lavafire", "eruption", "leaks", "docks", EmberPropsTuning.ScarAtlas };
            case "Tide": return SeaLife(new[] { "landmarks", "pipes", "fires", "sites", "weather", "smoke", "smoke_2", "flames", "flames_2", "leaks", "leaks_2", "lights", "lights_2", "surf", "surf_2", "surf_3", "surf_4", "docks", TidePropsTuning.Atlas, TidePropsTuning.DiveAtlas }, TidePropsTuning.SeaLifeAtlas);
            case "Storm": return new[] { "landmarks", "sites", "weather", "lightning", "docks", "rotors", StormPropsTuning.Atlas, StormPropsTuning.AloftAtlas };
            case "Spire":   // (Desert's atlases until its own)
            case "Desert": return new[] { "sites", "docks", "weather", "smoke", "dust", "dust_2", "shimmer", "worm", "worm_giant" };
            default: return new string[0];
        }
    }

    // The atlases a world keeps PER GROUND SET (<folder>v<n>/<name>, BackdropSet.VariantAtlas), queued from the reserved set's folder.
    // (Ember: a layout holds either a scattered props atlas or its baked props' overlays (EmberBaked); the other is missing.)
    public static string[] VariantAtlasesOf(string world)
    {
        return world == "Desert" || world == "Spire" ? new[] { DesertPropsTuning.Atlas, DesertAliveTuning.Atlas } : world == "Ember" ? new[] { EmberPropsTuning.Atlas, EmberBaked.Atlas } :
               world == "Tide" ? new[] { TideBaked.Atlas } :     // (Tide: a baked layout's overlays, TideBaked; v3's are its alive pass)
               world == "Storm" ? new[] { StormBaked.Atlas, StormAliveTuning.Atlas } :     // (Storm: its baked sites' overlays, StormBaked; its story life, StormAlive)
               world == "Frost" ? new[] { FrostAlive.Atlas } : new string[0];   // (Frost: a story loop's live overlays, FrostAlive: v1, v2, v3, v4)
    }

    // A planetfall onto, or a lift-off off, `def`'s planet: both draw the world's one planet (its rotation sheet, turned by
    // PlanetSpin) over the same descent art.
    public static void QueuePlanetfall(PlanetfallDef def)
    {
        warmProc = true;   // the ring / reticle / vignette / plume textures, drawn in slices alongside the loads
        string f = def.folder;
        foreach (var n in new[] { def.limb, def.deck, def.deckDark, def.entryFx, def.burst, def.streaks })
            if (n != null) Request<Texture2D>(f + n);
        Request<Shader>(Planetfall.ShaderPath);
        // the planet: its rotation sheet (PlanetFlipbooks takes it from the hold) and the shader that turns it
        Request<Texture2D>(PlanetFlipbooks.PathOf(def.world));
        Request<Shader>(PlanetSpin.ShaderPath);
    }

    // The reinforced rails WorldPainter.Apply draws at the swap (texture + shader), held so the swap does not load them.
    static void QueueRails(WorldTheme theme)
    {
        string rail = WorldPainter.RailPath(theme);
        if (rail == null) return;
        Request<Texture2D>(rail);
        Request<Shader>(WorldPainter.RailShader);
    }

    // WorldManager.OpenPortal: leaving `from` for `to` (loop: the way round to Space).
    public static void Next(int from, int to, bool loop, string toDisplayName)
    {
        if (!Application.isPlaying) return;   // edit-mode suites drive QueueNext / Begin / QueueBackdrop themselves
        QueueNext(from, to, loop, toDisplayName);
    }

    // Next without the play-mode guard (edit-mode suites drive it; the queue is then loaded synchronously).
    public static void QueueNext(int from, int to, bool loop, string toDisplayName)
    {
        var def = PlanetfallCatalog.For(from, to, loop);
        var lift = LiftoffCatalog.For(from, to, loop);
        string key = "next:" + to + (def != null ? ":pf" : "");
        Begin(key, () =>
        {
            var spec = BackdropCatalog.For(toDisplayName);
            Target = spec.world;
            // the lift-off (the planet being LEFT) and its interlude: its art, its Space backdrop and the rails are
            // asked for first, because they are the first things the transition shows and swaps in
            if (lift != null && lift.planet != null) QueuePlanetfall(lift.planet);
            if (lift != null && lift.interludeWorld >= 0 && lift.interludeWorld < WorldManager.Worlds.Length)
            {
                var interlude = WorldManager.Worlds[lift.interludeWorld];
                if (interlude.displayName != toDisplayName)
                {
                    var ispec = BackdropCatalog.For(interlude.displayName);
                    QueueBackdrop(ispec);
                    // Space's sky is the run's pick (SpaceSkySelection), skipped by QueueBackdrop: ask for the chosen one
                    if (ispec.world == "Space" && ispec.variantSets == 0)
                        Request<Sprite>(BackdropCatalog.Folder("Space") + SpaceSkySelection.Texture);
                }
                QueueRails(interlude);
            }
            QueueRails(WorldManager.Worlds[Mathf.Clamp(to, 0, WorldManager.Worlds.Length - 1)]);
            // ... and Space's run sky when the way on ends in Space itself (round the chain: the lift-off's interlude is then
            // the destination, so the branch above asks for nothing, and QueueBackdrop leaves Space's sky out): unasked, the
            // 4096 px sky loaded on the swap frame
            var toSpec = BackdropCatalog.For(toDisplayName);
            if (toSpec.world == "Space" && toSpec.variantSets == 0)
                Request<Sprite>(BackdropCatalog.Folder("Space") + SpaceSkySelection.Texture);
            if (def != null) QueuePlanetfall(def);
            // the Space sky's next-world planet (SpaceDirector: after a boss the planet turning there is the next
            // world's): its sheet is held before the director asks for it, so the first spawn is not a load
            if (!loop && to >= 1) Request<Texture2D>(PlanetFlipbooks.PathOf(to));
            QueueBackdrop(spec);
            BackdropPieceStock.Want(spec.world);   // its director pools' pieces are built under the boss fight, not at the swap
        });
    }
}

// Pumps the preload each frame while something is loading.
public sealed class WorldArtPreloadRunner : MonoBehaviour
{
    static WorldArtPreloadRunner live;

    public static void Ensure()
    {
        if (live != null) { live.enabled = true; return; }
        live = new GameObject("~WorldArtPreload").AddComponent<WorldArtPreloadRunner>();   // dies with its scene (and lets go of the hold)
    }

    void Update()
    {
        WorldArtPreload.Pump();
        if (WorldArtPreload.Done && !CloudShadowArt.Pending && !WorldArtPreload.WarmingClouds) enabled = false;
    }

    void OnDestroy()
    {
        if (live != this) return;
        live = null;
        WorldArtPreload.RunnerGone();
    }
}

