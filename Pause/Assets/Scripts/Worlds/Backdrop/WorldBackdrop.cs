using UnityEngine;
using UnityEngine.SceneManagement;

// The animated, multi-layer parallax background behind gameS1 and the tutorial. The single scrolling star quad's renderer
// is hidden while a set is up; its moveStarsBackground component keeps running because it also owns the PAUSED glow.
//
// Speed coupling: foreground hazards move at moveBackGround.speed * 30 units/s. Every layer moves at
// rate * ScrollVelocity(speed), which adds a small base so the world still drifts at speed 0. Positions are
// *integrated* (offset += velocity * dt), so a speed change (an atom's +0.05 kick, a world reset to 0) changes how fast
// things move, never where they are.
//
// Freezing: everything advances by scaled time only (dt = Time.deltaTime). moveBackGround sets timeScale to 0 whenever
// the world is not running (finger lifted with pauses left, death), so scroll, flipbooks, twinkles, spawn timers and
// cross-fades stop dead. Nothing here uses unscaled time for animation.
public class WorldBackdrop : MonoBehaviour
{
    public const float BaseSpeed = 0.2f;        // added to moveBackGround.speed
    public const float UnitsPerSpeed = 30f;     // matches the hazards' speed * 30
    public const float CrossfadeSeconds = 1.1f;

    static readonly string[] SceneStarfields = { "starsBackground0", "starsBackground" };
    static readonly string[] Walls = { "leftPipe", "rightPipe" };

    public static WorldBackdrop Instance { get; private set; }
    // Multiplies the scroll: a planetfall's swell streaks the stars
    // (Planetfall.BackdropBoost), a lift-off's climb rushes the ground away
    // (Liftoff.BackdropBoost); 1 otherwise.
    public static float ScrollBoost
    {
        get
        {
            if (OrbitSling.Live != null) return OrbitSling.Live.BackdropBoost;   // (over the gateway it swings round)
            if (Planetfall.Live != null) return Planetfall.Live.BackdropBoost;
            if (PortalArrival.Live != null) return PortalArrival.Live.BackdropBoost;
            return Liftoff.Live != null ? Liftoff.Live.BackdropBoost : 1f;
        }
    }

    public BackdropSet Current { get; private set; }
    // The set shown last by any WorldBackdrop (Instance is only set by Awake / Create: a backdrop added in edit mode, as the
    // tests and previews do, never registers); its Root is gone once it is destroyed. Read by BackdropCatalog.CurrentUnderDeck.
    public static BackdropSet LastShown { get; private set; }
    BackdropSet outgoing;
    // The next world's set, being built ahead of its swap a phase a frame (Stage); Show takes it. Null: none.
    BackdropSet staged;
    public BackdropSet StagedSet { get { return staged; } }
    // Sets built whole inside Show / taken ready from the stage (tests).
    public static int BuiltInShow { get; private set; }
    public static int TakenStaged { get; private set; }
    public static void ResetCounters() { BuiltInShow = TakenStaged = 0; }
    float fade = 1f;
    Renderer[] hiddenStarfields;
    Camera cam;
    string defaultWorld;

    public static float ScrollVelocity(float speed)
    {
        return UnitsPerSpeed * (BaseSpeed + Mathf.Max(0f, speed));
    }

    // From WorldManager (gameS1) on start and on every portal transition.
    public static void Apply(WorldTheme theme, bool crossfade)
    {
        if (theme == null) return;
        if (Instance == null) Create(theme.displayName);
        Instance.Show(theme.displayName, crossfade);
    }

    // One more build phase of `theme`'s set, ahead of the swap that will show it (Planetfall, on the frames its clouds
    // already hide the whole view): the set is made under this backdrop, never ticked and not Current, until
    // Show(theme) takes it. True once it is ready (or there is nothing to stage: no backdrop yet, already showing).
    // A swap that comes before it is ready just finishes it, as an unstaged swap builds it whole.
    public static bool Stage(WorldTheme theme)
    {
        if (theme == null || Instance == null) return true;
        return Instance.StageStep(theme.displayName);
    }

    // The staged set is not wanted after all (the transition was aborted): it goes, unseen.
    public static void DropStaged()
    {
        if (Instance != null) Instance.DropStagedSet();
    }

    // THE CLIMB'S BANDS (Spire; AltitudeChange / ClimbPass): the same world's set rebuilt on another ground set (variant), built ahead a phase a
    // frame (StageBand, from the warn) and swapped in under the punch's cloud (SwapBand), cross-faded. The set on its way out is
    // OutgoingSet (the altitude change keeps it on the same ground scale).
    public BackdropSet OutgoingSet { get { return outgoing; } }

    // One more build phase of the world's set on ground set `variant`. True once it is ready (or already showing / nothing to stage).
    public bool StageBand(string world, int variant)
    {
        if (Current == null) return true;
        if (Current.Variant == variant && Current.Spec.world == BackdropCatalog.For(world).world) return true;
        if (staged != null && (staged.Spec.world != BackdropCatalog.For(world).world || staged.ForcedVariant != variant)) DropStagedSet();
        if (staged == null)
        {
            float hw, hh;
            ViewExtents(out hw, out hh);
            staged = BackdropSet.Staged(world, transform, hw, hh, variant);
            // (unseen until it takes over: its tiles sit at the same order as the set on screen, and which of the two draws on top
            // was down to creation order -- the next band showed through the warning on some climbs)
            staged.Root.gameObject.SetActive(false);
            return false;
        }
        return staged.StageStep();
    }

    // The world's set on ground set `variant` takes over (built now if it was not staged: a hitch under the cloud, never a pop).
    public bool SwapBand(int variant, bool crossfade)
    {
        if (Current == null) return false;
        string world = Current.Spec.world;
        if (Current.Variant == variant) return true;
        float hw, hh;
        ViewExtents(out hw, out hh);
        BackdropSet next;
        if (staged != null && staged.Spec.world == world && staged.ForcedVariant == variant)
        {
            next = staged;
            staged = null;
            while (!next.StageStep(true)) { }
            next.Root.gameObject.SetActive(true);
            next.Layout(hw, hh);
            TakenStaged++;
        }
        else
        {
            DropStagedSet();
            next = BackdropSet.Staged(world, transform, hw, hh, variant);
            while (!next.StageStep(true)) { }
            next.Layout(hw, hh);
            BuiltInShow++;
        }
        if (!next.Complete) { next.Destroy(); return false; }
        if (outgoing != null) { outgoing.Destroy(); AssetSweep.Defer(); }   // (a swap on top of a swap: the older set goes at once, its textures at the next covered moment)
        outgoing = null;
        if (crossfade)
        {
            outgoing = Current;
            fade = 0f;
            next.Alpha = 0f;
        }
        else
        {
            Current.Destroy();
            AssetSweep.Defer();
        }
        Current = next;
        LastShown = next;
        BackdropPieceStock.Learn(next.Spec.world, next);
        WorldArtPreload.Swapped(next.Spec.world);
        if (Application.isPlaying) AtlasLogBackdrops.SeenInPlay(next.Spec.world, next.Variant);
        FixWallQueue();
        float v0 = ScrollVelocity(moveBackGround.speed);
        next.Tick(0f, v0);
        return true;
    }

    bool StageStep(string world)
    {
        string target = BackdropCatalog.For(world).world;
        if (Current != null && Current.Spec.world == target) return true;
        if (staged != null && staged.Spec.world != target) DropStagedSet();
        if (staged == null)
        {
            float hw, hh;
            ViewExtents(out hw, out hh);
            staged = BackdropSet.Staged(world, transform, hw, hh);
            return false;
        }
        return staged.StageStep();
    }

    void DropStagedSet()
    {
        if (staged != null) staged.Destroy();
        staged = null;
    }

    public static WorldBackdrop Create(string defaultWorldName)
    {
        if (Instance != null) return Instance;
        var go = new GameObject("~WorldBackdrop");
        var wb = go.AddComponent<WorldBackdrop>();
        wb.defaultWorld = defaultWorldName;
        Instance = wb;
        return wb;
    }

    void Awake()
    {
        if (Instance == null) Instance = this;
        if (Application.isPlaying) SpaceSkySelection.BeginRun();
    }

    void OnDestroy()
    {
        if (Instance == this) { Instance = null; AltitudeChange.Reset(); }
        if (Current != null) Current.Destroy();
        if (outgoing != null) outgoing.Destroy();
        if (staged != null) staged.Destroy();
        Current = outgoing = staged = null;
    }

    public void Show(string world, bool crossfade)
    {
        if (Current != null && Current.Spec.world == BackdropCatalog.For(world).world) return;

        float hw, hh;
        ViewExtents(out hw, out hh);
        BackdropSet next;
        if (staged != null && staged.Spec.world == BackdropCatalog.For(world).world)
        {
            // built ahead, under the clouds: only what is left of it (nothing, as a rule) is built now
            next = staged;
            staged = null;
            while (!next.StageStep(true)) { }
            next.Layout(hw, hh);
            TakenStaged++;
        }
        else
        {
            DropStagedSet();   // staged for another world: the transition changed its mind
            next = new BackdropSet(world, transform, hw, hh);
            BuiltInShow++;
        }
        if (!next.Complete)
        {
            // Missing art: keep (or restore) the scene's own background.
            Debug.LogWarning("[Backdrop] incomplete art for " + world + "; keeping the scene background");
            next.Destroy();
            return;
        }

        if (outgoing != null) outgoing.Destroy();
        outgoing = null;
        if (crossfade && Current != null)
        {
            outgoing = Current;
            fade = 0f;
            next.Alpha = 0f;
        }
        else if (Current != null)
        {
            Current.Destroy();
            // its textures go at the next covered moment (a planetfall's clouds, a few frames on), as after a cross-fade
            AssetSweep.Defer();
        }
        Current = next;
        LastShown = next;
        BackdropPieceStock.Learn(next.Spec.world, next);   // remembers the piece count; the stock's leftovers drain a few a frame
        WorldArtPreload.Swapped(next.Spec.world);   // the swap used what was preloaded (or fell back to loading): let go of the hold
        // The atlas log BACKDROPS tab: this backdrop was shown in play (the tutorial and developer mode record nothing).
        if (Application.isPlaying)
            AtlasLogBackdrops.SeenInPlay(next.Spec.world, next.Spec.world == "Space" ? SpaceSkySelection.Variant : next.Variant);
        HideSceneStarfield();
        FixWallQueue();
        ColdOpenHandOff.ApplyTiles(next);   // (the cold open's sky carries on from where it had scrolled to)
        next.Tick(0f, ScrollVelocity(moveBackGround.speed));
    }

    void Update()
    {
        // Applied after every Start() has run, so WorldManager's choice of
        // world (dev picker, saved progress) wins over this default.
        if (Current == null && !string.IsNullOrEmpty(defaultWorld))
        {
            string w = defaultWorld;
            defaultWorld = null;
            Show(w, false);
        }
        Step(Time.unscaledDeltaTime);
    }

    // One frame. `unscaledDt` is scaled here, so a paused game passes 0 down.
    public void Step(float unscaledDt)
    {
        float dt = Mathf.Min(unscaledDt, Time.maximumDeltaTime) * Time.timeScale;
        BackdropPieceStock.Tick();
        FollowCamera();
        float v = ScrollVelocity(moveBackGround.speed) * ScrollBoost;

        if (outgoing != null)
        {
            fade = Mathf.Min(1f, fade + dt / CrossfadeSeconds);
            outgoing.Alpha = 1f - fade;
            Current.Alpha = fade;
            outgoing.Tick(dt, v);
            if (fade >= 1f)
            {
                outgoing.Destroy();
                outgoing = null;
                // its textures go at the next covered moment (the clouds), not as a hitch in play
                AssetSweep.Defer();
            }
        }
        // the altitude change (a dive toward the ground mid-level and the climb back): the ground plane's scale for this frame
        AltitudeChange.Step(this, dt);
        if (Current != null) Current.Tick(dt, v);
        // decorative landforms (CoverBoulders) are placed on the ground tile's travel as it is NOW, not a frame ago
        CoverBoulders.AnchorToBackdrop();
    }

    void FollowCamera()
    {
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            Vector3 p = cam.transform.position;
            // (the camera's every shake with it: everything on the ground -- the landforms too, BackdropSet.LandformHolder -- rides it)
            transform.position = new Vector3(p.x, p.y, 0f);
        }
        float hw, hh;
        ViewExtents(out hw, out hh);
        if (Current != null) Current.Layout(hw, hh);
        if (outgoing != null) outgoing.Layout(hw, hh);
    }

    void ViewExtents(out float halfW, out float halfH)
    {
        if (cam == null) cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            halfH = cam.orthographicSize;
            halfW = halfH * cam.aspect;
        }
        else
        {
            halfW = CameraFit.GameplayHalfWidth;   // the gameplay view's minimum half-width
            halfH = halfW * 19.5f / 9f;            // a 9:19.5 phone at that width
        }
    }

    void HideSceneStarfield()
    {
        if (hiddenStarfields != null) return;
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (string n in SceneStarfields)
        {
            var go = GameObject.Find(n);
            var r = go != null ? go.GetComponent<Renderer>() : null;
            if (r == null) continue;
            r.enabled = false;
            list.Add(r);
        }
        hiddenStarfields = list.ToArray();
    }

    // The walls' materials sit in the opaque queue; move them to the
    // transparent queue so sorting order (0, above every backdrop layer)
    // decides, independent of whether their shader writes depth.
    static void FixWallQueue()
    {
        foreach (string n in Walls)
        {
            var go = SceneLookup.Active(n);
            var r = go != null ? go.GetComponent<Renderer>() : null;
            if (r == null) continue;
            var m = Application.isPlaying ? r.material : r.sharedMaterial;
            if (m != null && Application.isPlaying && m.renderQueue < 3000) m.renderQueue = 3000;
        }
    }
}

// gameS1 gets its world from WorldManager.
public static class WorldBackdropBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "gameS1")
        {
            SpaceSunPick.NewRun();   // the Space sun's palette is one pick per run, made before any backdrop is built
            WorldBackdrop.Create(WorldManager.Current.displayName);
        }
    }
}
