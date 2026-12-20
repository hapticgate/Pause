using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

// LevelPlay as the ad provider (docs/monetization/levelplay.md): the provider choice and its remote override, AdMob
// kept but never initialised while not chosen, Remove Ads, test builds on test IDs only, the placeholder release gate,
// LevelPlay callbacks mapped exactly like AdMob's (through AdController), consent signals, and the build plumbing
// (pods, gradle, SKAdNetwork). No SDK, no network: LevelPlayProvider runs on a fake bridge.
public static class LevelPlayProviderTest
{
    static int failures;

    static void Check(string label, bool condition)
    {
        if (!condition) failures++;
        Debug.Log("[LEVELPLAY] " + (condition ? "PASS " : "FAIL ") + label);
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // ---- fakes ----

    sealed class FakeAd : ILevelPlayFullscreen
    {
        public string unit; public bool rewardedKind;
        public bool ready; public int loads, shows;
        public bool IsReady() { return ready; }
        public void Load() { loads++; }
        public void Show() { shows++; ready = false; }
        public event Action Loaded, Displayed, Closed, Rewarded;
        public event Action<string> LoadFailed, DisplayFailed;
        public void FireLoaded() { ready = true; Loaded?.Invoke(); }
        public void FireLoadFailed() { LoadFailed?.Invoke("no fill"); }
        public void FireDisplayed() { Displayed?.Invoke(); }
        public void FireDisplayFailed() { DisplayFailed?.Invoke("display failed"); }
        public void FireClosed() { Closed?.Invoke(); }
        public void FireRewarded() { Rewarded?.Invoke(); }
    }

    sealed class FakeBanner : ILevelPlayBanner
    {
        public string unit; public int loads; public bool destroyed;
        public void Load() { loads++; }
        public void Destroy() { destroyed = true; }
    }

    sealed class FakeBridge : ILevelPlayBridge
    {
        public readonly List<string> calls = new List<string>();
        public LevelPlayPrivacy privacy;
        public string appKey;
        public Action initOk; public Action<string> initFailed;
        public bool autoInit = true;
        public readonly List<FakeAd> ads = new List<FakeAd>();
        public readonly List<FakeBanner> banners = new List<FakeBanner>();
        public int suites;
        public void SetPrivacy(LevelPlayPrivacy p) { calls.Add("privacy"); privacy = p; }
        public void EnableTestSuite() { calls.Add("testsuite"); }
        public void Init(string key, Action ok, Action<string> failed) { calls.Add("init"); appKey = key; initOk = ok; initFailed = failed; if (autoInit) ok(); }
        public ILevelPlayFullscreen CreateInterstitial(string unit) { calls.Add("create:" + unit); var a = new FakeAd { unit = unit }; ads.Add(a); return a; }
        public ILevelPlayFullscreen CreateRewarded(string unit) { calls.Add("create:" + unit); var a = new FakeAd { unit = unit, rewardedKind = true }; ads.Add(a); return a; }
        public ILevelPlayBanner CreateBanner(string unit) { var b = new FakeBanner { unit = unit }; banners.Add(b); return b; }
        public void LaunchTestSuite() { suites++; }
        public FakeAd Ad(string unit) { foreach (var a in ads) if (a.unit == unit) return a; return null; }
    }

    sealed class FakeConsent : IConsentFlow
    {
        public bool can = true, optionsRequired; public int gathers, tracks, options;
        public void GatherConsent(Action<bool> done) { gathers++; done(can); }
        public bool PrivacyOptionsRequired { get { return optionsRequired; } }
        public bool ConsentFormShowing { get { return false; } }
        public void ShowPrivacyOptions(Action done) { options++; if (done != null) done(); }
        public void RequestTracking(Action done) { tracks++; done(); }
    }

    sealed class FakeEnv : IAdEnvironment
    {
        public int suspends, resumes;
        public void Suspend() { suspends++; }
        public void Resume() { resumes++; }
    }

    sealed class FakeStore : IRewardStore
    {
        public long paid; public int pays, grants; public float total, granted;
        public long LastPaidToken { get { return paid; } }
        public void Pay(long token, float amount) { paid = token; pays++; total += amount; }
        public void Grant(float amount) { grants++; granted += amount; }
    }

    static readonly LevelPlayIds Ids = new LevelPlayIds
    {
        appKey = "appkey123", interstitial = "inter1", rewarded = "rew1", quick = "quick1", banner = "ban1",
    };

    // Unfilled IDs, as a fresh dashboard app would leave them (the release IDs in AdsConfig are real now).
    static readonly LevelPlayIds PlaceholderIds = new LevelPlayIds
    {
        appKey = "APP_KEY_TODO", interstitial = "INTER_TODO", rewarded = "REW_TODO", quick = "QUICK_TODO", banner = "BANNER_TODO",
    };

    sealed class Rig
    {
        public FakeBridge bridge = new FakeBridge();
        public FakeConsent consent = new FakeConsent();
        public FakeEnv env = new FakeEnv();
        public FakeStore store = new FakeStore();
        public LevelPlayProvider provider;
        public AdController controller;
        public float now = 100f;
        public Rig(LevelPlayIds ids = null, bool testSuite = false, string usp = null)
        {
            provider = new LevelPlayProvider(bridge, consent, ids ?? Ids, testSuite, () => usp);
            controller = new AdController(provider, () => now, () => true, env, store);
        }
        public FakeAd Inter { get { return bridge.Ad("inter1"); } }
        public FakeAd Rew { get { return bridge.Ad("rew1"); } }
        public FakeAd Quick { get { return bridge.Ad("quick1"); } }
        // Boot, then answer every load the controller asked for.
        public void BootAndFill()
        {
            controller.Boot();
            controller.Tick();
            foreach (var a in bridge.ads) if (a.loads > 0) a.FireLoaded();
        }
    }

    static AdPolicy.Inputs Good()
    {
        return new AdPolicy.Inputs
        {
            removeAdsOwned = false, playSeconds = AdPolicy.AdFreePlaySeconds + 1f,
            boosterActive = false, secondsSinceLastAd = float.MaxValue,
            watchedRewardedAtDeath = false, tutorialOrPractice = false,
        };
    }

    public static int Execute()
    {
        failures = 0;
        using var sandbox = new TestHarness.Sandbox();
        var savedRemote = AdProviderChoice.RemoteSource;
        try
        {
            Selection();
            RemoteOverride();
            AdMobNeverInitialised();
            TestBuildsUseTestIds();
            ReleaseGate();
            InitOrderAndMapping();
            ControllerFlows();
            RemoveAds();
            Banner();
            TestSuite();
            Consent();
            BuildPlumbing();
        }
        finally
        {
            AdProviderChoice.RemoteSource = savedRemote;
            AdProviderChoice.ResetForTests();
            DeveloperUnlocks.TestAvailableOverride = null;
            AdManager.Reset();
        }
        return failures;
    }

    // ---- provider selection ----

    static void Selection()
    {
        Check("the compiled default is LevelPlay", AdProviderChoice.Compiled == AdProviderKind.LevelPlay);
        Check("Parse: levelplay / admob / stub (any case, spaces trimmed)",
            AdProviderChoice.Parse("LevelPlay") == AdProviderKind.LevelPlay && AdProviderChoice.Parse(" ADMOB ") == AdProviderKind.AdMob
            && AdProviderChoice.Parse("stub") == AdProviderKind.Stub);
        Check("Parse: off / none mean stub", AdProviderChoice.Parse("off") == AdProviderKind.Stub && AdProviderChoice.Parse("None") == AdProviderKind.Stub);
        Check("Parse: unknown, empty, null name nothing",
            AdProviderChoice.Parse("applovin") == null && AdProviderChoice.Parse("") == null && AdProviderChoice.Parse(null) == null);

        var lp = AdProviders.Create(AdProviderKind.LevelPlay, true, Ids, false, () => new StubAdProvider(), ids => new LevelPlayProvider(new FakeBridge(), new FakeConsent(), ids, false));
        Check("device + LevelPlay + real IDs -> LevelPlayProvider", lp is LevelPlayProvider);
        var editor = AdProviders.Create(AdProviderKind.LevelPlay, false, Ids, false, null, null);
        Check("editor / desktop -> the scriptable stub (ads still testable)", editor is StubAdProvider && ((StubAdProvider)editor).canRequestAds);
        var stub = AdProviders.Create(AdProviderKind.Stub, true, Ids, false, null, null) as StubAdProvider;
        Check("device + Stub -> the no-ads stub (consent says no, nothing loads, no banner)",
            stub != null && !stub.canRequestAds && !stub.loadSucceeds && !stub.bannerAvailable);
        var placeholder = AdProviders.Create(AdProviderKind.LevelPlay, true, PlaceholderIds, false, null, ids => { throw new Exception("must not build"); }) as StubAdProvider;
        Check("device + LevelPlay + placeholder IDs -> the no-ads stub, the SDK is never built", placeholder != null && !placeholder.canRequestAds);

        // The no-ads stub really does nothing under the controller.
        var off = StubAdProvider.Off();
        var c = new AdController(off, () => 1f, () => true, new FakeEnv(), new FakeStore());
        c.Boot(); c.Tick(); c.Tick();
        Check("no-ads stub: the controller blocks after consent, never initialises or loads",
            !c.Initialised && off.initCalls == 0 && off.interstitialLoads == 0 && off.rewardedLoads == 0 && off.quickLoads == 0);
        Check("no-ads stub: no forced ad, no banner", c.TryRunEndAd(Good(), null) == AdPolicy.RunEndAd.None && off.bannerShows == 0);
    }

    // ---- the remote override (Firestore config/app, read once at launch) ----

    static void RemoteOverride()
    {
        Check("Resolve: no remote value -> compiled", AdProviderChoice.Resolve(AdProviderKind.LevelPlay, null) == AdProviderKind.LevelPlay);
        Check("Resolve: unknown remote value -> compiled", AdProviderChoice.Resolve(AdProviderKind.LevelPlay, "facebook") == AdProviderKind.LevelPlay);
        Check("Resolve: remote admob wins", AdProviderChoice.Resolve(AdProviderKind.LevelPlay, "admob") == AdProviderKind.AdMob);
        Check("Resolve: remote stub wins over an AdMob default", AdProviderChoice.Resolve(AdProviderKind.AdMob, "stub") == AdProviderKind.Stub);

        // The document parse and the cache it lives in.
        var doc = new Dictionary<string, object> { { "minBuild", new Dictionary<string, object> { { "android", 5L } } }, { "adProvider", "admob" } };
        var cfg = ForceUpdateRules.Parse(doc, 1L);
        Check("config/app: adProvider is read as text", cfg.adProvider == "admob");
        Check("config/app: a non-text adProvider is no value",
            ForceUpdateRules.Parse(new Dictionary<string, object> { { "adProvider", 3L } }, 1L).adProvider == null);
        Check("config/app: an absurdly long adProvider is no value",
            ForceUpdateRules.Parse(new Dictionary<string, object> { { "adProvider", new string('a', 200) } }, 1L).adProvider == null);
        var back = ForceUpdateRules.FromCache(ForceUpdateRules.ToCache(cfg));
        Check("config/app: adProvider survives the PlayerPrefs cache", back != null && back.adProvider == "admob" && back.minAndroid == 5);

        // Active reads ForceUpdate's cache once per launch, only a cache that came from the server.
        AdProviderChoice.RemoteSource = null;
        cfg.fromServer = true;
        PlayerPrefs.SetString(ForceUpdate.CacheKey, ForceUpdateRules.ToCache(cfg));
        AdProviderChoice.ResetForTests();
        Check("Active: a server cache saying admob -> AdMob", AdProviderChoice.Active == AdProviderKind.AdMob);
        PlayerPrefs.SetString(ForceUpdate.CacheKey, ForceUpdateRules.ToCache(new AppVersionConfig { fromServer = true, adProvider = "levelplay" }));
        Check("Active: read once per launch (a newer cache waits for the next launch)", AdProviderChoice.Active == AdProviderKind.AdMob);
        AdProviderChoice.ResetForTests();
        Check("Active: next launch sees the new value", AdProviderChoice.Active == AdProviderKind.LevelPlay);
        PlayerPrefs.SetString(ForceUpdate.CacheKey, ForceUpdateRules.ToCache(new AppVersionConfig { fromServer = false, adProvider = "admob" }));
        AdProviderChoice.ResetForTests();
        Check("Active: a cache not from the server is ignored -> compiled", AdProviderChoice.Active == AdProviderChoice.Compiled);
        PlayerPrefs.DeleteKey(ForceUpdate.CacheKey);
        AdProviderChoice.ResetForTests();
        Check("Active: no cache (document missing / never read) -> compiled", AdProviderChoice.Active == AdProviderChoice.Compiled);
        PlayerPrefs.SetString(ForceUpdate.CacheKey, "{not json");
        AdProviderChoice.ResetForTests();
        Check("Active: a corrupt cache -> compiled", AdProviderChoice.Active == AdProviderChoice.Compiled);
        AdProviderChoice.RemoteSource = () => { throw new Exception("boom"); };
        AdProviderChoice.ResetForTests();
        Check("Active: a throwing reader -> compiled", AdProviderChoice.Active == AdProviderChoice.Compiled);
        AdProviderChoice.RemoteSource = null;
        PlayerPrefs.DeleteKey(ForceUpdate.CacheKey);
        AdProviderChoice.ResetForTests();
    }

    // ---- AdMob stays in the build, never initialised while not chosen ----

    static void AdMobNeverInitialised()
    {
        int admobBuilt = 0, levelPlayBuilt = 0;
        Func<IAdProvider> admob = () => { admobBuilt++; return new StubAdProvider(); };
        Func<LevelPlayIds, IAdProvider> levelPlay = ids => { levelPlayBuilt++; return new StubAdProvider(); };
        AdProviders.Create(AdProviderKind.LevelPlay, true, Ids, false, admob, levelPlay);
        AdProviders.Create(AdProviderKind.Stub, true, Ids, false, admob, levelPlay);
        AdProviders.Create(AdProviderKind.LevelPlay, true, PlaceholderIds, false, admob, levelPlay);
        AdProviders.Create(AdProviderKind.AdMob, false, Ids, false, admob, levelPlay);
        Check("LevelPlay / Stub / editor choices never construct the AdMob provider", admobBuilt == 0 && levelPlayBuilt == 1);
        AdProviders.Create(AdProviderKind.AdMob, true, Ids, false, admob, levelPlay);
        Check("only the AdMob choice constructs it (once)", admobBuilt == 1 && levelPlayBuilt == 1);

        // Source: the Google Mobile Ads SDK is started and asked for ads in AdMobProvider.cs only, and nothing else
        // constructs AdMobProvider except the AdMob branch of AdProviders.
        string ads = Path.Combine(Application.dataPath, "Scripts/Ads");
        var gmaCalls = new Regex(@"\bMobileAds\.|InterstitialAd\.Load|RewardedAd\.Load|RewardedInterstitialAd\.Load|new\s+BannerView|GoogleMobileAds\.Api");
        var offenders = new List<string>();
        foreach (string f in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(f) == "AdMobProvider.cs") continue;
            if (gmaCalls.IsMatch(File.ReadAllText(f))) offenders.Add(Path.GetFileName(f));
        }
        Check("no script but AdMobProvider.cs touches the Google Mobile Ads API" + (offenders.Count > 0 ? ": " + string.Join(", ", offenders) : ""), offenders.Count == 0);
        string manager = File.ReadAllText(Path.Combine(ads, "AdManager.cs"));
        Check("AdManager builds AdMobProvider only through the AdMob factory", Regex.Matches(manager, @"new AdMobProvider\(").Count == 1
            && manager.Contains("case AdProviderKind.AdMob:"));
        string ump = File.ReadAllText(Path.Combine(ads, "UmpConsent.cs"));
        Check("the shared consent flow uses only Google's UMP API", ump.Contains("GoogleMobileAds.Ump.Api") && !ump.Contains("GoogleMobileAds.Api"));

        // Android: the SDK's launch-time auto-start (MobileAdsInitProvider) is removed whenever AdMob is not compiled in.
        Check("manifest guard: the init provider goes for LevelPlay and Stub, stays for AdMob",
            AdsManifestGuard.ShouldStripAdMobInit(AdProviderKind.LevelPlay) && AdsManifestGuard.ShouldStripAdMobInit(AdProviderKind.Stub)
            && !AdsManifestGuard.ShouldStripAdMobInit(AdProviderKind.AdMob) && AdsManifestGuard.ShouldStripAdMobInit(AdProviderChoice.Compiled));
        const string manifest = "<?xml version=\"1.0\" encoding=\"utf-8\"?><manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><uses-permission android:name=\"com.google.android.gms.permission.AD_ID\" /><application /></manifest>";
        string stripped = AdsManifestGuard.StripAdMobInit(manifest);
        Check("manifest guard: StripAdMobInit marks MobileAdsInitProvider tools:node=remove",
            stripped.Contains(AdsManifestGuard.RemovedProvider) && stripped.Contains("node=\"remove\""));
        Check("manifest guard: StripAdMobInit keeps AD_ID (LevelPlay uses the advertising ID)",
            Regex.Matches(stripped, "node=\"remove\"").Count == 1 && stripped.Contains("permission.AD_ID"));
        Check("manifest guard: StripAdMobInit is idempotent", AdsManifestGuard.StripAdMobInit(stripped) == stripped);
    }

    // ---- editor, development and PAUSE_DEV builds never request a live ad ----

    static void TestBuildsUseTestIds()
    {
        DeveloperUnlocks.TestAvailableOverride = true;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);   // the developer-mode switch OFF in a test build
        Check("a test build is a test build whatever the developer switch says", AdsConfig.TestBuild && !DeveloperUnlocks.Enabled);
        var t = AdsConfig.LevelPlayIds;
        var dev = AdsConfig.LevelPlayFor(AdsConfig.IsIos, true);
        Check("test build: the LevelPlay IDs are the Pause DEV (Test Mode) app's", t.appKey == dev.appKey && t.interstitial == dev.interstitial);
        Check("test build: AdMob units are Google's test units even with developer mode off",
            AdsConfig.InterstitialUnit.StartsWith(AdsConfig.TestPublisher) && AdsConfig.RewardedUnit.StartsWith(AdsConfig.TestPublisher)
            && AdsConfig.QuickUnit.StartsWith(AdsConfig.TestPublisher) && AdsConfig.BannerUnit.StartsWith(AdsConfig.TestPublisher));
        DeveloperUnlocks.TestAvailableOverride = false;
        Check("release build: the release LevelPlay IDs", AdsConfig.LevelPlayIds.appKey == AdsConfig.LevelPlayFor(AdsConfig.IsIos, false).appKey);
        Check("release build: the real AdMob units", !AdsConfig.InterstitialUnit.StartsWith(AdsConfig.TestPublisher));
        DeveloperUnlocks.TestAvailableOverride = null;
        PlayerPrefs.DeleteKey(DeveloperUnlocks.EnabledKey);

        foreach (bool ios in new[] { false, true })
        {
            var r = AdsConfig.LevelPlayFor(ios, false); var d = AdsConfig.LevelPlayFor(ios, true);
            Check((ios ? "iOS" : "Android") + ": release and test IDs never share a value",
                r.appKey != d.appKey && r.interstitial != d.interstitial && r.rewarded != d.rewarded && r.quick != d.quick && r.banner != d.banner);
            Check((ios ? "iOS" : "Android") + ": Quick Dust is its own rewarded unit", r.quick != r.rewarded && d.quick != d.rewarded);
        }
        Check("placeholder: *_TODO, empty and blank count; a real-looking key does not",
            AdsConfig.IsLevelPlayPlaceholder("X_TODO") && AdsConfig.IsLevelPlayPlaceholder("") && AdsConfig.IsLevelPlayPlaceholder("  ")
            && AdsConfig.IsLevelPlayPlaceholder(null) && !AdsConfig.IsLevelPlayPlaceholder("1f2e3d4c5"));
        Check("Usable: a placeholder full-screen unit makes LevelPlay unusable, a placeholder banner does not",
            AdsConfig.Usable(Ids) && !AdsConfig.Usable(new LevelPlayIds { appKey = "k", interstitial = "i", rewarded = "r", quick = "q_TODO", banner = "b" })
            && AdsConfig.Usable(new LevelPlayIds { appKey = "k", interstitial = "i", rewarded = "r", quick = "q", banner = "b_TODO" }));

        // The Unity Ads network IDs (entered in the LevelPlay dashboard, not used in code) are placeholders too.
        Check("Unity Ads Game IDs: placeholder or a plain number",
            (AdsConfig.IsLevelPlayPlaceholder(AdsConfig.UnityAdsAndroidGameId) || Regex.IsMatch(AdsConfig.UnityAdsAndroidGameId, @"^\d+$"))
            && (AdsConfig.IsLevelPlayPlaceholder(AdsConfig.UnityAdsIosGameId) || Regex.IsMatch(AdsConfig.UnityAdsIosGameId, @"^\d+$")));
    }

    // ---- release builds refuse placeholders ----

    static void ReleaseGate()
    {
        var android = AdsConfig.ReleaseProblems(AdProviderKind.LevelPlay, false);
        var ios = AdsConfig.ReleaseProblems(AdProviderKind.LevelPlay, true);
        bool androidPlaceholders = AdsConfig.IsLevelPlayPlaceholder(AdsConfig.LevelPlayAndroidAppKey);
        Check("release gate: Android problems listed exactly while Android placeholders remain",
            androidPlaceholders ? android.Count > 0 && android[0].Contains("Android") : android.Count == 0);
        Check("release gate: iOS problems listed exactly while iOS placeholders remain",
            AdsConfig.IsLevelPlayPlaceholder(AdsConfig.LevelPlayIosAppKey) ? ios.Count > 0 && ios[0].Contains("iOS") : ios.Count == 0);
        Check("release gate: a placeholder banner alone blocks too",
            AdsConfig.ReleaseProblems(AdProviderKind.LevelPlay, false).Exists(p => p.Contains("banner")) == AdsConfig.IsLevelPlayPlaceholder(AdsConfig.LevelPlayAndroidBannerUnit));
        Check("release gate: a placeholder Unity Ads Game ID blocks too",
            android.Exists(p => p.Contains(AdsConfig.UnityAdsAndroidGameId)) == AdsConfig.IsLevelPlayPlaceholder(AdsConfig.UnityAdsAndroidGameId)
            && ios.Exists(p => p.Contains(AdsConfig.UnityAdsIosGameId)) == AdsConfig.IsLevelPlayPlaceholder(AdsConfig.UnityAdsIosGameId));
        Check("release gate: nothing to check while AdMob or Stub is compiled in",
            AdsConfig.ReleaseProblems(AdProviderKind.AdMob, false).Count == 0 && AdsConfig.ReleaseProblems(AdProviderKind.Stub, true).Count == 0);
        string build = File.ReadAllText(Path.Combine(Application.dataPath, "Editor/Build/BuildScript.cs"));
        Check("BuildScript: Android and iOS store builds run the ads gate", Regex.Matches(build, @"if \(!AdsReady\((true|false)\)\) \{ EditorApplication\.Exit\(1\); return; \}").Count == 2
            && build.Contains("AdsConfig.ReleaseProblems(AdProviderChoice.Compiled, ios)"));
        Check("BuildScript: dev builds have no ads gate", !Regex.IsMatch(build, @"BuildAndroidDev\(\)\s*\{[^}]*AdsReady"));
    }

    // ---- init order and callback mapping ----

    static void InitOrderAndMapping()
    {
        var r = new Rig(testSuite: true, usp: "1YYN");
        bool ready = false;
        r.provider.Initialize(() => ready = true);
        Check("init: privacy first, then the test-suite flag, then init, then the ad objects",
            r.bridge.calls.Count >= 4 && r.bridge.calls[0] == "privacy" && r.bridge.calls[1] == "testsuite" && r.bridge.calls[2] == "init"
            && r.bridge.calls[3].StartsWith("create:"));
        Check("init: the App Key passed through, done() after success", r.bridge.appKey == "appkey123" && ready && r.provider.Initialised);
        Check("init: interstitial + 2 rewarded units (Double Dust, Quick Dust)",
            r.Inter != null && !r.Inter.rewardedKind && r.Rew != null && r.Rew.rewardedKind && r.Quick != null && r.Quick.rewardedKind);
        Check("init: privacy carried the US opt-out and COPPA false", r.bridge.privacy.doNotSell == true && !r.bridge.privacy.childDirected);

        var pending = new Rig(); pending.bridge.autoInit = false;
        bool ok = false;
        pending.provider.Initialize(() => ok = true);
        Check("init: no ad objects before init success", pending.bridge.ads.Count == 0 && !ok);
        pending.bridge.initFailed("bad key");
        Check("init: failure never reports ready (the controller's init timeout blocks ads)", !ok && pending.bridge.ads.Count == 0 && !pending.provider.InterstitialReady);
        pending.bridge.initOk(); pending.bridge.initOk();
        Check("init: a late / repeated success is handled once", ok && pending.bridge.ads.Count == 3);

        // loads
        int okLoads = 0, badLoads = 0;
        r.provider.LoadInterstitial(x => { if (x) okLoads++; else badLoads++; });
        Check("load: asks the SDK, not ready until it answers", r.Inter.loads == 1 && !r.provider.InterstitialReady);
        r.Inter.FireLoaded();
        Check("load: OnAdLoaded -> done(true) and ready", okLoads == 1 && r.provider.InterstitialReady);
        r.provider.LoadRewarded(x => { if (x) okLoads++; else badLoads++; });
        r.Rew.FireLoadFailed();
        Check("load: OnAdLoadFailed -> done(false), not ready", badLoads == 1 && !r.provider.RewardedReady);
        r.Rew.FireLoaded();
        Check("load: a stray OnAdLoaded with no load pending calls nothing", okLoads == 1 && badLoads == 1);

        // shows
        int opened = 0, earned = 0, closed = 0, failed = 0;
        var ev = new AdShowEvents { opened = () => opened++, earned = () => earned++, closed = () => closed++, failed = m => failed++ };
        r.provider.ShowInterstitial(ev);
        Check("show: ShowAd called once", r.Inter.shows == 1);
        r.Inter.FireDisplayed(); r.Inter.FireClosed();
        Check("show: OnAdDisplayed -> opened, OnAdClosed -> closed", opened == 1 && closed == 1 && earned == 0 && failed == 0);
        r.provider.ShowInterstitial(ev);
        Check("show: not loaded -> failed at once, ShowAd not called", failed == 1 && r.Inter.shows == 1);

        opened = earned = closed = failed = 0;
        r.provider.ShowRewarded(ev);
        r.Rew.FireDisplayed(); r.Rew.FireClosed(); r.Rew.FireRewarded();
        Check("rewarded: a reward after the close still reaches that show", opened == 1 && closed == 1 && earned == 1);
        r.Quick.FireLoaded();
        opened = earned = closed = failed = 0;
        r.provider.ShowQuick(ev);
        r.Quick.FireDisplayFailed();
        Check("quick: OnAdDisplayFailed -> failed", failed == 1 && opened == 0);
        Check("quick and double dust are separate units", r.Quick.shows == 1 && r.Rew.shows == 1);
    }

    // ---- the same flows through AdController as AdsTest drives on the stub ----

    static void ControllerFlows()
    {
        var r = new Rig();
        r.BootAndFill();
        var c = r.controller;
        Check("boot: consent, tracking, init in order; all three units requested",
            r.consent.gathers == 1 && r.consent.tracks == 1 && c.Initialised && r.Inter.loads == 1 && r.Rew.loads == 1 && r.Quick.loads == 1);
        Check("boot: everything ready after the loads", c.InterstitialReady && c.RewardedReady && c.QuickReady);

        // Shop full rewarded: +55, once, reward before close.
        float paid = 0f; bool done = false;
        Check("shop ad starts on the rewarded unit", c.TryShowShopReward(x => paid = x, () => done = true) && r.Rew.shows == 1);
        r.Rew.FireDisplayed();
        Check("opened: the game is muted and frozen", r.env.suspends == 1);
        r.Rew.FireRewarded(); r.Rew.FireClosed();
        Check("shop: reward then close -> +55 once, done, environment back", r.store.grants == 1 && Mathf.Approximately(paid, AdController.ShopAdDust) && done && r.env.resumes == 1);
        Check("shop: after the close the next ad is requested", r.Rew.loads == 2);

        // Quick Dust: close then the late reward -> +25 once.
        r.Quick.ready = true; paid = 0f; done = false;
        Check("quick ad starts on the second rewarded unit", c.TryShowQuickReward(x => paid = x, () => done = true) && r.Quick.shows == 1);
        r.Quick.FireDisplayed(); r.Quick.FireClosed(); r.Quick.FireRewarded(); r.Quick.FireRewarded();
        Check("quick: close then reward (twice) -> exactly +25 once", r.store.grants == 2 && Mathf.Approximately(r.store.granted, AdController.ShopAdDust + AdController.QuickAdDust) && Mathf.Approximately(paid, AdController.QuickAdDust) && done);

        // Quick closed early without a reward: nothing paid (same skip rule as AdMob's rewarded interstitial).
        r.Quick.ready = true; paid = 0f; done = false;
        c.TryShowQuickReward(x => paid = x, () => done = true);
        r.Quick.FireDisplayed(); r.Quick.FireClosed();
        Check("quick: skipped (closed, no reward) -> nothing paid, flow ends", r.store.grants == 2 && paid == 0f && done);

        // Double dust: one death token, paid once.
        r.Rew.ready = true; paid = 0f; done = false;
        Check("double dust starts", c.TryShowRewarded(9001L, 100f, x => paid = x, () => done = true));
        r.Rew.FireDisplayed(); r.Rew.FireRewarded(); r.Rew.FireClosed();
        Check("double dust: paid once for the token", r.store.pays == 1 && r.store.paid == 9001L && paid > 0f && done);
        r.Rew.ready = true;
        Check("double dust: the same token cannot be claimed twice", !c.TryShowRewarded(9001L, 100f, null, null));

        // A full-screen ad that fails to display never blocks the game. (Each run end follows a run start, which also
        // clears "watched the rewarded ad at this death".)
        r.Inter.ready = true;
        int proceeded = 0;
        r.now += 1000f;
        for (int i = 0; i < 3 && proceeded == 0; i++)
        {
            c.OnRunStart(); c.OnRunEnd(true);
            var choice = c.TryRunEndAd(Good(), () => proceeded++);
            if (choice == AdPolicy.RunEndAd.Interstitial) { r.Inter.FireDisplayFailed(); break; }
        }
        Check("forced ad: the 3rd run end shows it; a display failure carries on exactly once", r.Inter.shows == 1 && proceeded == 1 && !c.Busy);

        // An ad that never opens is abandoned after the open timeout.
        r.Inter.ready = true; proceeded = 0;
        r.now += 1000f;
        bool took = false;
        for (int i = 0; i < 3 && !took; i++) { c.OnRunStart(); c.OnRunEnd(true); took = c.TryRunEndAd(Good(), () => proceeded++) == AdPolicy.RunEndAd.Interstitial; }
        r.now += AdController.OpenTimeoutSeconds + 1f;
        c.Tick();
        Check("forced ad: never opened -> abandoned after the timeout, continues once", took && proceeded == 1 && !c.Busy);

        // Replay: every 3rd press.
        ReplayAdCounter.Reset();
        r.Inter.ready = true; r.now += 1000f; proceeded = 0;
        c.OnRunStart(); c.OnRunEnd(true);
        bool a1 = c.TryReplayAd(Good(), () => proceeded++), a2 = c.TryReplayAd(Good(), () => proceeded++), a3 = c.TryReplayAd(Good(), () => proceeded++);
        Check("replay: the 3rd press shows the interstitial first", !a1 && !a2 && a3 && r.Inter.shows == 3);
        r.Inter.FireDisplayed(); r.Inter.FireClosed();
        Check("replay: the new run starts once the ad closes", proceeded == 1 && !c.Busy);
        ReplayAdCounter.Reset();
    }

    // ---- Remove Ads suppresses every LevelPlay ad (the Shop's opt-in reward stays, as with AdMob) ----

    static void RemoveAds()
    {
        var r = new Rig();
        r.BootAndFill();
        var c = r.controller;
        var owner = Good(); owner.removeAdsOwned = true;
        ReplayAdCounter.Reset();
        int forced = 0;
        for (int i = 0; i < 6; i++) if (c.TryRunEndAd(owner, null) != AdPolicy.RunEndAd.None) forced++;
        for (int i = 0; i < 6; i++) if (c.TryReplayAd(owner, null)) forced++;
        Check("REMOVE ADS: no run-end interstitial, no banner, no replay ad on LevelPlay",
            forced == 0 && r.Inter.shows == 0 && r.bridge.banners.Count == 0 && !c.BannerShowing);
        Check("REMOVE ADS: no menu banner (Credits)", !AdPolicy.MenuBannerAllowed(owner));
        Check("REMOVE ADS: the Shop's opt-in reward still works", c.TryShowShopReward(null, null) && r.Rew.shows == 1);
        ReplayAdCounter.Reset();
    }

    // ---- banner ----

    static void Banner()
    {
        var r = new Rig();
        Check("banner: not offered before init", !r.provider.BannerAvailable);
        r.BootAndFill();
        Check("banner: offered with a real unit", r.provider.BannerAvailable);
        r.controller.ShowBanner();
        Check("banner: created on the banner unit and loaded (displays on load)", r.bridge.banners.Count == 1 && r.bridge.banners[0].unit == "ban1" && r.bridge.banners[0].loads == 1 && r.controller.BannerShowing);
        r.controller.ShowBanner();
        Check("banner: a second show replaces the first", r.bridge.banners.Count == 2 && r.bridge.banners[0].destroyed && !r.bridge.banners[1].destroyed);
        r.controller.HideBanner();
        Check("banner: hide destroys it at once", r.bridge.banners[1].destroyed && !r.controller.BannerShowing);
        r.controller.OnRunStart();
        Check("banner: a run start with none up does nothing", r.bridge.banners.Count == 2);

        var p = new Rig(new LevelPlayIds { appKey = "k", interstitial = "i", rewarded = "r", quick = "q", banner = "BANNER_TODO" });
        p.BootAndFill();
        p.controller.ShowBanner();
        Check("banner: a placeholder unit requests nothing", !p.provider.BannerAvailable && p.bridge.banners.Count == 0);
        Check("banner: 320x50 like AdMob's (the layout reserve is unchanged)", AdsConfig.BannerHeightDp == 50f);
    }

    // ---- test suite (Options > developer) ----

    static void TestSuite()
    {
        var dev = new Rig(testSuite: true);
        Check("test suite: unavailable before init", !dev.provider.TestSuiteAvailable && !dev.provider.LaunchTestSuite());
        dev.BootAndFill();
        Check("test suite: launches in a test build after init", dev.provider.TestSuiteAvailable && dev.provider.LaunchTestSuite() && dev.bridge.suites == 1);
        var rel = new Rig(testSuite: false);
        rel.BootAndFill();
        Check("test suite: never in a release build (no metadata, no launch)", !rel.bridge.calls.Contains("testsuite") && !rel.provider.LaunchTestSuite() && rel.bridge.suites == 0);

        AdManager.Reset();
        Check("AdManager: no controller -> no test suite", !AdManager.TestSuiteAvailable && !AdManager.LaunchTestSuite());
        var r = new Rig(testSuite: true);
        AdManager.Install(r.controller);
        r.controller.Tick();
        foreach (var a in r.bridge.ads) if (a.loads > 0) a.FireLoaded();
        Check("AdManager: launches the provider's test suite", AdManager.TestSuiteAvailable && AdManager.LaunchTestSuite() && r.bridge.suites == 1);
        AdManager.Install(new AdController(new StubAdProvider(), () => 0f, () => true, new FakeEnv(), new FakeStore()));
        Check("AdManager: a provider without one says no", !AdManager.TestSuiteAvailable && !AdManager.LaunchTestSuite());
        AdManager.Reset();
        string options = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/DeveloperMenuPanel.cs"));
        Check("Options > DEVELOPER MENU has the AD TEST SUITE control", options.Contains("\"DeveloperAdTestSuite\"") && options.Contains("AdManager.LaunchTestSuite()")
            && DeveloperMenuPanel.AdSuiteCaption == "AD TEST SUITE");
    }

    // ---- consent ----

    static void Consent()
    {
        Check("US privacy: 1YYN -> opted out", ConsentSignals.DoNotSellFromUsPrivacy("1YYN") == true);
        Check("US privacy: 1YNN -> not opted out", ConsentSignals.DoNotSellFromUsPrivacy("1YNN") == false);
        Check("US privacy: 1--- / empty / junk -> unknown (not set)",
            ConsentSignals.DoNotSellFromUsPrivacy("1---") == null && ConsentSignals.DoNotSellFromUsPrivacy("") == null
            && ConsentSignals.DoNotSellFromUsPrivacy(null) == null && ConsentSignals.DoNotSellFromUsPrivacy("2YYN") == null && ConsentSignals.DoNotSellFromUsPrivacy("1YY") == null);
        Check("LevelPlay privacy: general audience (COPPA false)", !ConsentSignals.ForLevelPlay(null).childDirected && ConsentSignals.ForLevelPlay(null).doNotSell == null);

        var r = new Rig();
        r.consent.can = false;
        r.controller.Boot(); r.controller.Tick();
        Check("consent says no -> LevelPlay is never initialised", !r.controller.Initialised && r.bridge.calls.Count == 0);

        var o = new Rig();
        o.consent.optionsRequired = true;
        o.BootAndFill();
        o.controller.ShowPrivacyOptions(null);
        Check("PRIVACY OPTIONS: required -> the UMP form opens through LevelPlayProvider", o.controller.PrivacyOptionsRequired && o.consent.options == 1);
    }

    // ---- build plumbing: package, pods, gradle, SKAdNetwork ----

    static void BuildPlumbing()
    {
        string project = Path.GetDirectoryName(Application.dataPath);
        string manifest = File.ReadAllText(Path.Combine(project, "Packages/manifest.json"));
        Check("Packages: the Ads Mediation (LevelPlay) package is installed", manifest.Contains("\"com.unity.services.levelplay\""));

        string sdkXml = Path.Combine(Application.dataPath, "LevelPlay/Editor/IronSourceSDKDependencies.xml");
        string uaXml = Path.Combine(Application.dataPath, "LevelPlay/Editor/ISUnityAdsAdapterDependencies.xml");
        Check("LevelPlay SDK + Unity Ads adapter dependency files are installed", File.Exists(sdkXml) && File.Exists(uaXml));
        if (File.Exists(sdkXml) && File.Exists(uaXml))
        {
            string sdk = File.ReadAllText(sdkXml), ua = File.ReadAllText(uaXml);
            Check("iOS pods: AdsIosPods versions equal the dependency files",
                sdk.Contains("name=\"" + AdsIosPods.LevelPlayPod + "\" version=\"" + AdsIosPods.LevelPlayPodVersion + "\"")
                && ua.Contains("name=\"" + AdsIosPods.UnityAdsAdapterPod + "\" version=\"" + AdsIosPods.UnityAdsAdapterPodVersion + "\""));
            string gradle = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins/Android/mainTemplate.gradle"));
            var sdkSpec = Regex.Match(sdk, "spec=\"(com\\.unity3d\\.ads-mediation:mediation-sdk:[^\"]+)\"").Groups[1].Value;
            var uaSpec = Regex.Match(ua, "spec=\"(com\\.unity3d\\.ads-mediation:unityads-adapter:[^\"]+)\"").Groups[1].Value;
            Check("Android gradle: the LevelPlay SDK and Unity Ads adapter from the dependency files",
                sdkSpec.Length > 0 && uaSpec.Length > 0 && gradle.Contains("'" + sdkSpec + "'") && gradle.Contains("'" + uaSpec + "'")
                && gradle.Contains("play-services-ads-identifier"));
            string admobXml = Path.Combine(Application.dataPath, "LevelPlay/Editor/ISAdMobAdapterDependencies.xml");
            Check("AdMob adapter dependency file is installed", File.Exists(admobXml));
            if (File.Exists(admobXml))
            {
                string am = File.ReadAllText(admobXml);
                var amSpec = Regex.Match(am, "spec=\"(com\\.unity3d\\.ads-mediation:admob-adapter:[^\"]+)\"").Groups[1].Value;
                Check("AdMob adapter: gradle and AdsIosPods equal the dependency file",
                    amSpec.Length > 0 && gradle.Contains("'" + amSpec + "'")
                    && am.Contains("name=\"" + AdsIosPods.AdMobAdapterPod + "\" version=\"" + AdsIosPods.AdMobAdapterPodVersion + "\"")
                    && AdsIosPods.Podfile().Contains("pod '" + AdsIosPods.AdMobAdapterPod + "', '" + AdsIosPods.AdMobAdapterPodVersion + "'"));
            }
            // The LevelPlay AdMob adapter (>= 5.10) is built on Google's Next-Gen SDK (ads-mobile-sdk);
            // the legacy play-services-ads has the same classes, so Gradle's checkReleaseDuplicateClasses
            // fails if both are present. The GMA Unity plugin must be on its Next-Gen option instead.
            bool nextGen = gradle.Contains("com.google.android.libraries.ads.mobile.sdk:ads-mobile-sdk:");
            bool legacy = Regex.IsMatch(gradle, "com\\.google\\.android\\.gms:play-services-ads(-lite)?:");
            Check("Android gradle: exactly one Google Mobile Ads SDK (Next-Gen, never beside legacy play-services-ads)", nextGen && !legacy);
            bool legacyInXml = false;
            var depFiles = new List<string>(Directory.GetFiles(Application.dataPath, "*Dependencies.xml", SearchOption.AllDirectories));
            depFiles.Add(Path.Combine(project, "ProjectSettings/AndroidResolverDependencies.xml")); // what EDM4U last resolved
            foreach (var xml in depFiles)
                if (File.Exists(xml) && Regex.IsMatch(File.ReadAllText(xml), "com\\.google\\.android\\.gms:play-services-ads(-lite)?:")) legacyInXml = true;
            Check("EDM4U dependency files: none asks for legacy play-services-ads (the resolver would put it back)", !legacyInXml);
            string gma = File.ReadAllText(Path.Combine(Application.dataPath, "GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset"));
            Check("GMA plugin settings: Android SDK is overridden to Next-Gen (the build pre-processor would otherwise swap it back)",
                Regex.IsMatch(gma, @"^\s*overrideDefaultGmaAndroidSdk: 1\s*$", RegexOptions.Multiline)
                && Regex.IsMatch(gma, @"^\s*selectedGmaAndroidSdk: 1\s*$", RegexOptions.Multiline)
                && File.Exists(Path.Combine(Application.dataPath, "Plugins/Android/GoogleMobileAdsPlugin.androidlib/next_gen_exclusions.gradle")));
            Check("Android gradle: the kotlin-bom line and the androidx.fragment 1.6.2 force stay",
                gradle.Contains("implementation platform('org.jetbrains.kotlin:kotlin-bom:1.8.22')")
                && File.ReadAllText(Path.Combine(Application.dataPath, "Editor/AndroidxFragmentDependencies.xml")).Contains("androidx.fragment:fragment:1.6.2"));
        }
        string pod = AdsIosPods.Podfile();
        Check("Podfile: LevelPlay + Unity Ads adapter beside the Google pods (UMP needed for consent)",
            pod.Contains("pod 'IronSourceSDK', '" + AdsIosPods.LevelPlayPodVersion + "'") && pod.Contains("pod 'IronSourceUnityAdsAdapter'")
            && pod.Contains("pod '" + AdsIosPods.UmpPod + "'") && pod.Contains("pod '" + AdsIosPods.AdsPod + "'"));

        var lp = AdsIosPods.LevelPlaySkAdNetworkIds();
        Check("SKAdNetwork: the vendored list has ironSource's and Unity Ads' own IDs",
            lp.Count > 40 && lp.Contains("su67r6k2v3.skadnetwork") && lp.Contains("4dzt52r2t5.skadnetwork"));
        var merged = AdsIosPods.MergeSkAdNetworkIds(new[] { "cstr6suwn9.skadnetwork", "SU67R6K2V3.skadnetwork" }, new[] { "su67r6k2v3.skadnetwork", "4dzt52r2t5.skadnetwork", "4dzt52r2t5.skadnetwork" });
        Check("SKAdNetwork: merge keeps Google's first, adds the rest once (case-insensitive)",
            merged.Count == 3 && merged[0] == "cstr6suwn9.skadnetwork" && merged[1] == "su67r6k2v3.skadnetwork" && merged[2] == "4dzt52r2t5.skadnetwork");
        string google = File.ReadAllText(Path.Combine(Application.dataPath, "GoogleMobileAds/Editor/GoogleMobileAdsSKAdNetworkItems.xml"));
        var gIds = new List<string>();
        foreach (Match m in Regex.Matches(google, "<SKAdNetworkIdentifier>([^<]+)</SKAdNetworkIdentifier>")) gIds.Add(m.Groups[1].Value);
        var all = AdsIosPods.MergeSkAdNetworkIds(gIds, lp);
        Check("SKAdNetwork: Google + LevelPlay + Unity Ads, no duplicates (" + all.Count + ")", all.Count == new HashSet<string>(all).Count && all.Count > gIds.Count);
    }
}
