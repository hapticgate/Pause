using System.Collections.Generic;
using UnityEngine;

// One sky and orientation per run. A half-turn keeps the portrait tile's
// dimensions unchanged while giving each selected sky a second composition.
public static class SpaceSkySelection
{
    public const int VariantCount = 4;
    public static int Variant { get; private set; }
    public static bool HalfTurn { get; private set; }

    public static void BeginRun()
    {
        // The cold open hands its flight over: the run flies the very sky it flew (ColdOpenHandOff).
        int carried; bool carriedTurn;
        if (ColdOpenHandOff.TakeSky(out carried, out carriedTurn)) { Force(carried, carriedTurn); return; }
        Variant = Random.Range(1, VariantCount + 1);
        HalfTurn = Random.Range(0, 2) == 1;
    }

    // Tests and previews: fly this sky (and orientation) until the next BeginRun.
    public static void Force(int variant, bool halfTurn)
    {
        Variant = Mathf.Clamp(variant, 1, VariantCount);
        HalfTurn = halfTurn;
    }

    public static string TextureFor(int variant) { return "sky_0" + Mathf.Clamp(variant, 1, VariantCount); }

    public static string Texture
    {
        get
        {
            if (Variant == 0) BeginRun();
            return "sky_0" + Variant;
        }
    }
}

// One world's complete background: its tile layers, atlases and director,
// under a single root so it can be cross-faded and torn down as a unit.
public class BackdropSet
{
    public readonly BackdropCatalog.Spec Spec;
    public readonly Transform Root;
    public BackdropAtlas Fx { get; private set; }
    public BackdropAtlas Anim { get; private set; }
    public BackdropAtlas Extras { get; private set; }
    public BackdropAtlas NeonFrames { get; private set; }
    public BackdropAtlas AsteroidFx { get; private set; }
    public BackdropDirector Director { get; private set; }
    public SpaceSunLayer Sun { get; private set; }
    // Soft cloud shadows over the ground (CloudShadows.cs); null in Space / Storm, in the menus' tile-only sets and in edit mode.
    public CloudShadowLayer CloudShadows { get; private set; }
    public float SunDim { get; private set; } = 1f;
    // The variant set the tile layers came from (Spec.variantSets; 0 = none).
    public int Variant { get; private set; }
    readonly Dictionary<string, BackdropAtlas> atlases = new Dictionary<string, BackdropAtlas>();
    public readonly List<BackdropTile> Tiles = new List<BackdropTile>();
    public readonly List<Texture> Textures = new List<Texture>();
    // THE GROUND PLANE's holders (Spec.OnGroundPlane: the tiles, the pinned / ground / far pools, the cloud shadows, Frost's ground
    // lights): an ALTITUDE CHANGE (AltitudeChange) scales all of them together, by the same factor, about the set's root -- the view's
    // centre -- so everything on the ground keeps its place on it (pinned, keep-outs, sites) and the near air is left as it is.
    readonly List<Transform> groundHolders = new List<Transform>();
    public IList<Transform> GroundHolders { get { return groundHolders; } }
    // 1 at cruise altitude; > 1 while the ship is down low (AltitudeChange).
    public float GroundScale { get; private set; } = 1f;

    public float Alpha = 1f;
    public float HalfWidth { get; private set; }
    public float HalfHeight { get; private set; }
    public float TileScale { get; private set; }   // world units per tile-art unit (tile art is 6 wide)

    // False when the world's art is missing; the caller then keeps the
    // scene's original background visible.
    public bool Complete { get; private set; }

    float laidOutW = -1f, laidOutH = -1f;

    // The menus' backdrop (MenuBackdrop): a chosen variant, the tile layers
    // only (no atlases, no director: nothing but the world's own scrolling
    // sky / ground), drawn darker by `dim` (1 = as in a run).
    public class MenuOptions
    {
        public int variant;
        public bool halfTurn;
        public float dim = 1f;
        // The atlas log backdrop viewer: the chosen variant WITH its atlases and director (set pieces,
        // ambient loops, weather, lightning under the director's own safety caps), as in a run.
        public bool withDirector;
        // The Space Dock's Space: no backdrop sun (the dock draws its own, in front of the planet slot).
        public bool noSun;
        // The home screen's ALIVE backdrop (MenuBackdrop): withDirector, but without the soft cloud shadows over the ground
        // (their procedural art is a run's cost, and the menu is not to sit under a cloud deck).
        public bool noCloudShadows;
    }

    readonly MenuOptions menu;
    readonly bool tilesOnly;
    int built;   // build phases done (BuildPhases: tiles, director, cover)
    public const int BuildPhases = 3;

    public BackdropSet(string world, Transform parent, float halfWidth, float halfHeight, MenuOptions menu = null)
        : this(world, parent, halfWidth, halfHeight, menu, false) { }

    // A set built a phase a call (StageStep) instead of all in its constructor: WorldBackdrop.Stage builds the next
    // world's set over the frames before a planetfall's switch, so the switch frame itself only publishes it. The
    // phases are the constructor's own steps in the constructor's own order, so a staged set is the same set.
    public static BackdropSet Staged(string world, Transform parent, float halfWidth, float halfHeight, int variant = 0)
    {
        return new BackdropSet(world, parent, halfWidth, halfHeight, null, true, variant);
    }

    // A climb world's set is on the ground set of the band it is built for (ClimbBands: Spire's roots / cloud city / crown); 0 = the
    // world's own pick (BackdropVariants).
    readonly int forcedVariant;
    // The ground set this set was asked for (0: the world's own pick); Variant is only known once its tiles are built.
    public int ForcedVariant { get { return forcedVariant; } }

    BackdropSet(string world, Transform parent, float halfWidth, float halfHeight, MenuOptions menu, bool staged, int forcedVariant = 0)
    {
        this.forcedVariant = forcedVariant;
        Spec = BackdropCatalog.For(world);
        Root = new GameObject("Backdrop_" + Spec.world).transform;
        Root.SetParent(parent, false);
        HalfWidth = halfWidth;
        HalfHeight = halfHeight;
        this.menu = menu;
        tilesOnly = menu != null && !menu.withDirector;
        if (!staged) while (!StageStep(true)) { }
    }

    public bool Built { get { return built >= BuildPhases; } }

    // The next build phase; true once the set is whole. `force`: never wait (the swap needs the set now); otherwise the
    // last phase waits for the cloud shadows' procedural art to finish its own slices rather than finishing it in one go.
    public bool StageStep(bool force = false)
    {
        if (Built) return true;
        if (built == 0) BuildTiles();
        else if (built == 1) BuildDirector();
        else
        {
            if (!force && !tilesOnly && Complete && Application.isPlaying && CloudShadowLayer.Enabled && CloudShadowLayer.Has(Spec.world))
                CloudShadowArt.Request();   // (asked for by the preload as a rule; a set staged without one asks now)
            if (!force && CloudShadowArt.Pending) { CloudShadowArt.Pump(1.5f); if (CloudShadowArt.Pending) return false; }
            BuildCover();
        }
        built++;
        return Built;
    }

    void BuildTiles()
    {
        float halfWidth = HalfWidth, halfHeight = HalfHeight;
        string folder = BackdropCatalog.Folder(Spec.world);
        if (!tilesOnly)
        {
            Fx = LoadAtlas(folder, BackdropCatalog.AtlasFx);
            Anim = LoadAnimAtlas(folder);
            if (Anim.texture != null) Textures.Add(Anim.texture);
            if (Spec.world == "Space") Extras = LoadAtlas(folder, "extras");
            if (Spec.world == "Space") NeonFrames = LoadAtlas(folder, "neon_frames");
            if (Spec.world == "Space") AsteroidFx = LoadAtlas(folder, "asteroid_fx");
            Complete = string.IsNullOrEmpty(Spec.keyAtlas) ? Fx.Count > 0 : Atlas(Spec.keyAtlas).Count > 0;
        }
        else
        {
            Fx = new BackdropAtlas(null, null);
            Anim = new BackdropAtlas(null, null);
            Complete = true;
        }

        // A world with variant sets: one per entry, among those installed.
        string tileFolder = folder;
        if (Spec.variantSets > 0)
        {
            Variant = menu != null ? menu.variant : forcedVariant > 0 ? forcedVariant : ClimbTuning.IsClimbWorld(Spec.world) ? ClimbBands.Variant : BackdropVariants.For(Spec.world).Pick(Spec.variantSets);
            tileFolder = BackdropCatalog.TileFolder(Spec.world, Variant);
        }

        foreach (var layer in Spec.layers)
        {
            if (layer.kind == BackdropCatalog.Kind.Pieces) continue;
            bool spaceSky = Spec.world == "Space" && layer.name == "sky";
            string texture = spaceSky ? (menu != null ? SpaceSkySelection.TextureFor(menu.variant) : SpaceSkySelection.Texture) : layer.texture;
            bool turn = spaceSky && (menu != null ? menu.halfTurn : SpaceSkySelection.HalfTurn);
            var sprite = WorldArtPreload.Load<Sprite>(tileFolder + texture);
            if (sprite == null) { Complete = false; continue; }
            Textures.Add(sprite.texture);
            float lift = BackdropGrade.Lift(Spec, layer, Variant);
            float sat = BackdropGrade.Saturation(Spec, lift);
            var tileLayer = layer;
            if (menu != null)
            {
                lift *= menu.dim;
                // a wrap-blended sky has no grade: darken it by its tint
                if (layer.wrapBlend > 0f)
                {
                    Color t = layer.tint;
                    tileLayer.tint = new Color(t.r * menu.dim, t.g * menu.dim, t.b * menu.dim, t.a);
                }
            }
            var tile = new BackdropTile(Root, tileLayer, sprite, Spec.Order(layer.name), DepthZ(layer.name),
                                        turn, lift, sat);
            Tiles.Add(tile);
            AddToGround(tile.Holder);
        }

        laidOutW = laidOutH = -1f;
        Layout(halfWidth, halfHeight);
    }

    void BuildDirector()
    {
        Director = tilesOnly ? null : CreateDirector(Spec.world);
        if (Director != null && Complete) Director.Init(this);
    }

    void BuildCover()
    {
        if (!tilesOnly && Complete && !(menu != null && menu.noCloudShadows)) CloudShadows = CloudShadowLayer.TryCreate(this);
        // Space's sun: a backdrop piece the run's palette pick owns (SpaceSunPick); the menu's Space shows it too, dimmed like its tiles.
        if (Spec.world == "Space" && Complete && !(menu != null && menu.noSun))
        {
            SunDim = menu != null ? menu.dim : 1f;
            Sun = new SpaceSunLayer(this);
            Sun.Build();
        }
    }

    // Tests: stands in for an atlas that is not installed yet (Tide's run C loop sheets).
    // Returns a fresh BackdropAtlas per call (the set destroys it), or null for "load it normally".
    public static System.Func<string, string, BackdropAtlas> AtlasOverride;

    // A named atlas from the world's folder, loaded once and kept for the
    // set's life. A missing atlas is an empty one (Count 0, every Get null),
    // so art that has not landed yet just spawns nothing.
    public BackdropAtlas Atlas(string name)
    {
        BackdropAtlas a;
        if (atlases.TryGetValue(name, out a)) return a;
        a = AtlasOverride != null ? AtlasOverride(Spec.world, name) : null;
        if (a == null) a = LoadAtlas(BackdropCatalog.Folder(Spec.world), name);
        atlases[name] = a;
        return a;
    }

    // A layout's OWN atlas (<folder>v<n>/<name>: Desert's living props, cut per ground set -- v4's carries the night grade and only
    // the layouts with a shore carry the skiffs), cached like the shared ones; WorldArtPreload.VariantAtlasesOf queues it.
    public BackdropAtlas VariantAtlas(string name)
    {
        BackdropAtlas a;
        string key = "v:" + name;
        if (atlases.TryGetValue(key, out a)) return a;
        a = AtlasOverride != null ? AtlasOverride(Spec.world, key) : null;
        if (a == null) a = LoadAtlas(BackdropCatalog.TileFolder(Spec.world, Variant), name);
        atlases[key] = a;
        return a;
    }

    BackdropAtlas LoadAtlas(string folder, string name)
    {
        var a = BackdropAtlas.Load(folder + name);   // the preload's, already cut, when it holds one
        if (a.texture != null) Textures.Add(a.texture);
        return a;
    }

    // The world's anim atlas: the high-resolution re-render (anim_hires) when
    // one is installed, else anim. Both carry the same cells under the same
    // names; a body's world size comes from its director (SetSprite), never
    // from the cell's pixel size, so the swap changes sharpness only.
    public static BackdropAtlas LoadAnimAtlas(string folder)
    {
        var ready = WorldArtPreload.TakeAtlas(folder + BackdropCatalog.AtlasAnimHires);
        if (ready != null) return ready;
        var tex = WorldArtPreload.Load<Texture2D>(folder + BackdropCatalog.AtlasAnimHires);
        var json = tex != null ? WorldArtPreload.Load<TextAsset>(folder + BackdropCatalog.AtlasAnimHires) : null;
        if (tex == null || json == null)
        {
            ready = WorldArtPreload.TakeAtlas(folder + BackdropCatalog.AtlasAnim);
            if (ready != null) return ready;
            tex = WorldArtPreload.Load<Texture2D>(folder + BackdropCatalog.AtlasAnim);
            json = WorldArtPreload.Load<TextAsset>(folder + BackdropCatalog.AtlasAnim);
        }
        return new BackdropAtlas(tex, json);
    }

    static BackdropDirector CreateDirector(string world)
    {
        switch (world)
        {
            case "Frost": return new FrostDirector();
            case "Verdant": return new VerdantDirector();
            case "Ember": return new EmberDirector();
            case "Tide": return new TideDirector();
            case "Storm": return new StormDirector();
            case "Desert": return new DesertDirector();
            case "Spire": return new SpireDirector();
            default: return new SpaceDirector();
        }
    }

    // THE GROUND SPACE of the decorative landforms (CoverBoulder): a holder on the ground plane, made on first need. A landform
    // parented here is placed exactly as a pinned piece is (x, its ground coordinate gy - the mid tile's travel, in Root's local
    // units), so whatever moves or scales the ground -- the camera it follows and every shake of it, the altitude change, the
    // scroll -- moves and scales the landform by the same transform.
    public Transform LandformHolder
    {
        get
        {
            if (landforms == null && Root != null)
            {
                landforms = new GameObject("Landforms").transform;
                landforms.SetParent(Root, false);
                landforms.localPosition = new Vector3(0f, 0f, DepthZ("mid") - .01f);
                AddToGround(landforms);
            }
            return landforms;
        }
    }
    Transform landforms;

    // A holder under Root that is part of the ground plane (scaled with it from now on).
    public void AddToGround(Transform holder)
    {
        if (holder == null || groundHolders.Contains(holder)) return;
        groundHolders.Add(holder);
        holder.localScale = new Vector3(GroundScale, GroundScale, 1f);
    }

    // The altitude: the ground plane drawn `k` x its cruise size about the root (the view's centre). Every holder's children
    // keep their local placement, so a ground point at local p is drawn at root + k p: what is clear of a prop at cruise is
    // clear of it at every height, and the ground's own scroll is drawn k x faster (closer ground rushes by).
    public void SetGroundScale(float k)
    {
        k = Mathf.Max(1f, k);
        if (k == GroundScale) return;
        GroundScale = k;
        var s = new Vector3(k, k, 1f);
        foreach (var h in groundHolders) if (h != null) h.localScale = s;
    }

    // Far layers sit deeper; all stay behind the walls (z = 1) and gameplay.
    public float DepthZ(string layer)
    {
        int i = 0;
        for (; i < Spec.layers.Length; i++) if (Spec.layers[i].name == layer) break;
        return 1.9f - 0.05f * i;
    }

    public void Layout(float halfWidth, float halfHeight)
    {
        if (Mathf.Approximately(halfWidth, laidOutW) && Mathf.Approximately(halfHeight, laidOutH)) return;
        laidOutW = HalfWidth = halfWidth;
        laidOutH = HalfHeight = halfHeight;
        // Tiles span the full view width (a little over, so sway never shows an edge).
        float mainWidth = halfWidth * 2f * 1.02f;
        TileScale = mainWidth / 6f;
        foreach (var t in Tiles) t.Layout(mainWidth, halfHeight * 2f, mainWidth, Spec.TileZoom(Variant));   // (< 1: seen from higher up, Spec.groundZoom)
        if (CloudShadows != null) CloudShadows.Layout(halfWidth, halfHeight);
    }

    // dt is already scaled: 0 while paused.
    public void Tick(float dt, float velocity)
    {
        foreach (var t in Tiles) t.Tick(dt, velocity, HalfHeight * 2f, Alpha);
        if (Director != null && Complete) Director.Tick(dt, velocity);
        if (Sun != null) Sun.Step(dt);
        if (CloudShadows != null) CloudShadows.Step(dt, velocity, Alpha);
    }

    public int PieceCount
    {
        get
        {
            int n = 0;
            if (Director != null) foreach (var p in Director.Pools) n += p.Capacity;
            return n;
        }
    }

    // The textures themselves are released by the Resources.UnloadUnusedAssets
    // call WorldBackdrop makes once a cross-fade has finished.
    public void Destroy()
    {
        CoverBoulders.Detach(this);   // a landform standing on this ground goes with it (its pooled object is kept)
        if (Director != null) Director.Teardown();
        if (Sun != null) { Sun.Teardown(); Sun = null; }
        if (CloudShadows != null) { CloudShadows.Teardown(); CloudShadows = null; }
        foreach (var t in Tiles) t.Destroy();
        if (Fx != null) Fx.Destroy();       // (a staged set dropped before its first phase has neither)
        if (Anim != null) Anim.Destroy();
        if (Extras != null) Extras.Destroy();
        if (NeonFrames != null) NeonFrames.Destroy();
        if (AsteroidFx != null) AsteroidFx.Destroy();
        foreach (var a in atlases.Values) a.Destroy();
        atlases.Clear();
        if (Root != null) BackdropAtlas.Kill(Root.gameObject);
        Textures.Clear();
    }
}
