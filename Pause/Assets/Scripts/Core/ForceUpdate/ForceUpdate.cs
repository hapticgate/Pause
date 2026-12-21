using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// The forced-update check (docs/force-update.md). At launch, quietly: read Firestore `config/app` (FirestoreAppConfigSource)
// with a TimeoutSeconds budget, decide with ForceUpdateRules, keep what the server said in PlayerPrefs.
//
//   build < minBuild[platform]      UPDATE REQUIRED: ForceUpdateCard over everything, one UPDATE button (the store
//                                   page); PLAY and TAP TO START refuse while it is up. Re-checked on resume.
//   build < latestBuild[platform]   a small dismissible chip on the home screen (ForceUpdateChip), once per version.
//
// Fail open: offline, timed out, an error, no document, a missing or mistyped field all let the player play. The cached
// copy can block only if the server once said this build is too old. The editor and PAUSE_DEV builds never block on
// the server's word; DebugKey (Options > developer > UPDATE CHECK) shows the card or the chip on purpose.
//
// While the first read is out (TimeoutSeconds at most) the game holds TAP TO START and PLAY (HoldsStart), so a too-old
// build cannot slip into a run before the answer; a player who is up to date never sees anything.
public sealed class ForceUpdate
{
    public const float TimeoutSeconds = 3.5f;
    // A resume re-reads the document at most this often (the card re-reads on every resume).
    public const float ResumeRecheckSeconds = 300f;
    public const string CacheKey = "force_update_config";
    public const string ChipDismissedKey = "force_update_chip_dismissed";   // the latestBuild the chip was dismissed for
    public const string DebugKey = "force_update_debug";                    // 0 real, 1 chip, 2 card (dev builds only)
    public const string GameScene = "gameS1";

    public static ForceUpdate Instance { get; set; }

    public enum Phase { Idle, Checking, Settled }

    readonly IAppConfigSource source;
    readonly Func<float> clock;

    // Seams (tests replace them).
    public Func<int> Build = () => AppBuild.Current;
    public Func<string> Platform = DefaultPlatform;
    public Func<bool> DevBuild = DefaultDevBuild;

    public Phase State { get; private set; }
    public UpdateNeed Need { get; private set; }
    public ConfigFetch? LastFetch { get; private set; }
    public AppVersionConfig Config { get; private set; }   // the config the decision used (null: none)
    public event Action Changed;

    float startedAt = float.NegativeInfinity, lastCheckAt = float.NegativeInfinity;
    int request;
    AppVersionConfig fresh;

    public ForceUpdate(IAppConfigSource source, Func<float> clock = null)
    {
        this.source = source ?? new NullAppConfigSource();
        this.clock = clock ?? (() => Time.realtimeSinceStartup);
        Recompute();
    }

    public static string DefaultPlatform()
    {
        switch (Application.platform)
        {
            case RuntimePlatform.IPhonePlayer: return ForceUpdateRules.Ios;
            case RuntimePlatform.Android: return ForceUpdateRules.Android;
        }
#if UNITY_EDITOR
#if UNITY_IOS
        return ForceUpdateRules.Ios;
#else
        return ForceUpdateRules.Android;
#endif
#else
        return null;   // Mac / desktop builds: not on a store this check knows
#endif
    }

    public static bool DefaultDevBuild()
    {
#if UNITY_EDITOR || PAUSE_DEV
        return true;
#else
        return false;
#endif
    }

    // ---- what the rest of the game asks ----

    // The first read is out and has not hit its timeout: hold the way into a run (never longer than TimeoutSeconds).
    public bool Pending { get { return State == Phase.Checking && clock() - startedAt < TimeoutSeconds && !LastFetch.HasValue; } }

    // TAP TO START and PLAY wait: the build is blocked, or the launch read is still out.
    public bool HoldsStart { get { return Need == UpdateNeed.Required || (Pending && !checkedOnce); } }

    public static bool BlocksPlay { get { return Instance != null && Instance.HoldsStart; } }
    public static bool Required { get { return Instance != null && Instance.Need == UpdateNeed.Required; } }

    public string StoreUrl { get { return ForceUpdateRules.StoreUrl(Platform() ?? ForceUpdateRules.Android, Config); } }

    // The build the chip asks for (0: none).
    public int LatestWanted { get { var c = Config; string p = Platform(); return c != null && p != null ? c.Latest(p) : 0; } }

    public bool ChipDismissed { get { int l = LatestWanted; return l > 0 && PlayerPrefs.GetInt(ChipDismissedKey, 0) >= l; } }

    public void DismissChip()
    {
        int l = LatestWanted;
        if (l > 0) { PlayerPrefs.SetInt(ChipDismissedKey, l); PlayerPrefs.Save(); }
        if (Need == UpdateNeed.Available && DebugOverride == UpdateNeed.Available) chipDebugDismissed = true;
        Raise();
    }

    bool chipDebugDismissed, checkedOnce;
    public bool ChipWanted { get { return Need == UpdateNeed.Available && !ChipDismissed && !chipDebugDismissed; } }

    // ---- the developer override ----

    public static UpdateNeed? DebugOverride
    {
        get
        {
            switch (PlayerPrefs.GetInt(DebugKey, 0))
            {
                case 1: return UpdateNeed.Available;
                case 2: return UpdateNeed.Required;
                default: return null;
            }
        }
    }

    // Developer mode switched on or off: the override starts or stops applying at once (DeveloperUnlocks.Changed).
    public static void DeveloperModeChanged()
    {
        if (Instance != null) { Instance.chipDebugDismissed = false; Instance.Recompute(); }
    }

    public static void SetDebugOverride(UpdateNeed? need)
    {
        PlayerPrefs.SetInt(DebugKey, need == UpdateNeed.Available ? 1 : need == UpdateNeed.Required ? 2 : 0);
        PlayerPrefs.Save();
        if (Instance != null) { Instance.chipDebugDismissed = false; Instance.Recompute(); }
    }

    public static string DebugLabel(UpdateNeed? need)
    {
        return "UPDATE CHECK  " + (need == UpdateNeed.Required ? "CARD" : need == UpdateNeed.Available ? "CHIP" : "REAL");
    }

    public static UpdateNeed? NextDebug(UpdateNeed? need)
    {
        return need == null ? UpdateNeed.Available : need == UpdateNeed.Available ? (UpdateNeed?)UpdateNeed.Required : null;
    }

    // ---- the check ----

    public void Check()
    {
        if (State == Phase.Checking && clock() - startedAt < TimeoutSeconds) return;   // one read at a time
        int id = ++request;
        State = Phase.Checking;
        startedAt = lastCheckAt = clock();
        LastFetch = null;
        Recompute();
        try { source.Fetch((status, config) => OnFetched(id, status, config)); }
        catch (Exception e) { Debug.Log("[ForceUpdate] fetch threw: " + e.Message); OnFetched(id, ConfigFetch.Failed, null); }
    }

    void OnFetched(int id, ConfigFetch status, AppVersionConfig config)
    {
        if (id != request) return;   // an older read answering late
        if (status == ConfigFetch.Ok && config == null) status = ConfigFetch.Failed;
        LastFetch = status;
        State = Phase.Settled;
        checkedOnce = true;
        if (status == ConfigFetch.Ok)
        {
            config.fromServer = true;
            fresh = config;
            PlayerPrefs.SetString(CacheKey, ForceUpdateRules.ToCache(config));
            PlayerPrefs.Save();
        }
        else if (status == ConfigFetch.Missing)
        {
            fresh = null;
            PlayerPrefs.DeleteKey(CacheKey);   // the server has no rule any more
        }
        Debug.Log("[ForceUpdate] " + status + ": build " + Build() + " on " + (Platform() ?? "?") + " -> " + Recompute());
    }

    // The timeout: the read keeps going (a late answer still counts), but the game stops waiting for it.
    public void Tick()
    {
        if (State == Phase.Checking && !LastFetch.HasValue && clock() - startedAt >= TimeoutSeconds)
        {
            State = Phase.Settled;
            checkedOnce = true;
            Debug.Log("[ForceUpdate] no answer in " + TimeoutSeconds + " s: using " + (Cached() != null ? "the cached config" : "no config"));
            Recompute();
        }
    }

    // The app came back to the foreground: the card always re-reads (the player may have updated, or the rule been
    // lowered); otherwise at most every ResumeRecheckSeconds.
    public void OnResume()
    {
        if (Need == UpdateNeed.Required || clock() - lastCheckAt >= ResumeRecheckSeconds)
        {
            if (State == Phase.Checking) State = Phase.Settled;   // a read lost while paused: start a new one
            Check();
        }
    }

    public static AppVersionConfig Cached() { return ForceUpdateRules.FromCache(PlayerPrefs.GetString(CacheKey, "")); }

    UpdateNeed Recompute()
    {
        var was = Need;
        Config = ForceUpdateRules.Effective(LastFetch, fresh, Cached());
        var need = ForceUpdateRules.Decide(Build(), Platform(), Config);
        // The UPDATE CHECK override is a developer-mode tool: with developer mode off (a PAUSE_DEV build switched to player
        // mode) it is ignored like every other developer override, not left forcing the card or the chip.
        Need = ForceUpdateRules.ForBuildKind(need, DevBuild(), DevBuild() && DeveloperUnlocks.Enabled ? DebugOverride : null);
        if (Need != was) Raise();
        return Need;
    }

    void Raise() { if (Changed != null) Changed(); }

    // Decide again now (after a seam changed: tests, a new build number).
    public UpdateNeed ResetDecision() { return Recompute(); }

    // ---- the store ----

    public bool OpenStore()
    {
        string url = StoreUrl;
        Debug.Log("[ForceUpdate] opening " + url);
        return ExternalLinks.Open(url);
    }

    // ---- the app wiring (player only; edit-mode tests build their own instance) ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (!Application.isPlaying) return;
        Instance = new ForceUpdate(AppConfigSources.CreateForPlatform());
        DeveloperUnlocks.Changed -= DeveloperModeChanged;
        DeveloperUnlocks.Changed += DeveloperModeChanged;
        var go = new GameObject("~ForceUpdate");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<ForceUpdateRunner>();
        Instance.Check();
    }

    // In a run (the game scene, or the cold open playing over the home screen) the card waits for the next menu.
    public static bool InRun()
    {
        if (SceneManager.GetActiveScene().name == GameScene) return true;
        return ColdOpen.Instance != null;
    }
}

// Ticks the timeout, re-checks on resume and puts the card / chip up or down.
public sealed class ForceUpdateRunner : MonoBehaviour
{
    void Update()
    {
        var f = ForceUpdate.Instance;
        if (f == null) return;
        f.Tick();
        ForceUpdatePresenter.Sync(f);
    }

    void OnApplicationPause(bool paused)
    {
        if (!paused && ForceUpdate.Instance != null) ForceUpdate.Instance.OnResume();
    }
}

// Which of the card and the chip is up, given the decision and where the player is.
public static class ForceUpdatePresenter
{
    static int syncedScene = int.MinValue;
    static bool syncedHome;

    public static void Sync(ForceUpdate f)
    {
        if (f.Need == UpdateNeed.Required)
        {
            ForceUpdateChip.CloseCurrent();
            if (ForceUpdateCard.Current == null && !ForceUpdate.InRun()) ForceUpdateCard.Show(f);
            return;
        }
        if (ForceUpdateCard.Current != null) ForceUpdateCard.Current.Close();
        // (Scene.name builds a new string on every read, and this runs every frame of the whole session: asked again only when the scene changes)
        var scene = SceneManager.GetActiveScene();
        if (scene.handle != syncedScene) { syncedScene = scene.handle; syncedHome = scene.name == BackNavigator.HomeScene; }
        bool home = syncedHome;
        bool chip = f.ChipWanted && home && !HomeIntro.HoldsMessages && (Season2Popup.Current == null) && ColdOpen.Instance == null;
        if (chip && ForceUpdateChip.Current == null) ForceUpdateChip.Show(f);
        else if (!f.ChipWanted && ForceUpdateChip.Current != null) ForceUpdateChip.CloseCurrent();
    }
}
