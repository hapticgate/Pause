using System;
using UnityEngine;

// The game's ads on Unity LevelPlay (Ads Mediation package, Unity Ads as the network). Same contract as AdMobProvider
// (IAdProvider), so AdController, AdPolicy, Double Dust, the replay counter and the Credits banner behave identically.
//
//   Forced Ad    -> a LevelPlay interstitial ad unit
//   Double Dust  -> a LevelPlay rewarded ad unit
//   Quick Dust   -> a SECOND LevelPlay rewarded ad unit (AdMob had a rewarded interstitial; LevelPlay has no such
//                   format). Same event contract as before: the dust is paid only from the reward callback, once,
//                   also when the reward arrives after the close; closing early pays nothing.
//   Pause Banner -> a LevelPlay banner (320x50, bottom centre, inside the safe area), created on show, destroyed on hide
//
// No SDK type here: the SDK sits behind ILevelPlayBridge (LevelPlaySdkBridge on devices, a fake in
// LevelPlayProviderTest). Consent and ATT come from IConsentFlow (Google UMP + PauseATT, as before). This file never
// touches the Google Mobile Ads SDK.
public interface ILevelPlayFullscreen
{
    bool IsReady();
    void Load();
    void Show();
    event Action Loaded;
    event Action<string> LoadFailed;
    event Action Displayed;
    event Action<string> DisplayFailed;
    event Action Closed;
    event Action Rewarded;   // rewarded units only
}

public interface ILevelPlayBanner
{
    void Load();      // shows itself once loaded
    void Destroy();
}

public interface ILevelPlayBridge
{
    void SetPrivacy(LevelPlayPrivacy privacy);   // before Init
    void EnableTestSuite();                      // before Init (dev builds only)
    void Init(string appKey, Action ok, Action<string> failed);
    ILevelPlayFullscreen CreateInterstitial(string adUnitId);
    ILevelPlayFullscreen CreateRewarded(string adUnitId);
    ILevelPlayBanner CreateBanner(string adUnitId);
    void LaunchTestSuite();
}

// A provider that can open a mediation test suite (Options > developer).
public interface ITestSuiteProvider
{
    bool TestSuiteAvailable { get; }
    bool LaunchTestSuite();
}

// The IDs one launch uses (AdsConfig.LevelPlayFor).
public sealed class LevelPlayIds
{
    public string appKey, interstitial, rewarded, quick, banner;
}

public sealed class LevelPlayProvider : IAdProvider, ITestSuiteProvider
{
    readonly ILevelPlayBridge sdk;
    readonly IConsentFlow consent;
    readonly LevelPlayIds ids;
    readonly bool testSuite;
    readonly Func<string> usPrivacy;

    bool initialised;
    ILevelPlayFullscreen interstitial, rewarded, quick;
    Action<bool> interstitialLoad, rewardedLoad, quickLoad;
    // The show the next events belong to. Kept after the close (a reward may arrive late) until the next show.
    AdShowEvents interstitialShow, rewardedShow, quickShow;
    ILevelPlayBanner banner;

    public LevelPlayProvider(ILevelPlayBridge sdk, IConsentFlow consent, LevelPlayIds ids, bool testSuite, Func<string> usPrivacy = null)
    {
        this.sdk = sdk; this.consent = consent; this.ids = ids; this.testSuite = testSuite;
        this.usPrivacy = usPrivacy ?? ConsentSignals.ReadUsPrivacy;
    }

    public bool Initialised { get { return initialised; } }

    // ---- consent / tracking: Google UMP + ATT, unchanged ----

    public void GatherConsent(Action<bool> done) { consent.GatherConsent(done); }
    public bool PrivacyOptionsRequired { get { return consent.PrivacyOptionsRequired; } }
    public bool ConsentFormShowing { get { return consent.ConsentFormShowing; } }
    public void ShowPrivacyOptions(Action done) { consent.ShowPrivacyOptions(done); }
    public void RequestTracking(Action done) { consent.RequestTracking(done); }

    // ---- init ----

    public void Initialize(Action done)
    {
        try
        {
            // Privacy signals go in before init (LevelPlay regulation docs). GDPR: UMP's TCF / Additional Consent
            // strings, which LevelPlay reads itself.
            string usp = null;
            try { usp = usPrivacy(); } catch (Exception) { }
            sdk.SetPrivacy(ConsentSignals.ForLevelPlay(usp));
            if (testSuite) sdk.EnableTestSuite();
            sdk.Init(ids.appKey, () =>
            {
                if (initialised) return;
                initialised = true;
                // Ad objects only after init success (LevelPlay requirement); one per unit, reused for every load.
                interstitial = Wire(sdk.CreateInterstitial(ids.interstitial), () => interstitialLoad, a => interstitialLoad = a, () => interstitialShow);
                rewarded = Wire(sdk.CreateRewarded(ids.rewarded), () => rewardedLoad, a => rewardedLoad = a, () => rewardedShow);
                quick = Wire(sdk.CreateRewarded(ids.quick), () => quickLoad, a => quickLoad = a, () => quickShow);
                done();
            }, error => Debug.Log("[ADS] LevelPlay init failed: " + error));   // the controller's init timeout blocks ads
        }
        catch (Exception e) { Debug.Log("[ADS] LevelPlay init threw: " + e.Message); }
    }

    static ILevelPlayFullscreen Wire(ILevelPlayFullscreen ad, Func<Action<bool>> pending, Action<Action<bool>> setPending, Func<AdShowEvents> show)
    {
        if (ad == null) return null;
        ad.Loaded += () => { var cb = pending(); setPending(null); if (cb != null) cb(true); };
        ad.LoadFailed += message =>
        {
            Debug.Log("[ADS] LevelPlay load failed: " + message);
            var cb = pending(); setPending(null); if (cb != null) cb(false);
        };
        ad.Displayed += () => { var e = show(); if (e != null && e.opened != null) e.opened(); };
        ad.Rewarded += () => { var e = show(); if (e != null && e.earned != null) e.earned(); };
        ad.Closed += () => { var e = show(); if (e != null && e.closed != null) e.closed(); };
        ad.DisplayFailed += message => { var e = show(); Fail(e, message); };
        return ad;
    }

    // ---- readiness / loads ----

    static bool Ready(ILevelPlayFullscreen ad)
    {
        try { return ad != null && ad.IsReady(); } catch (Exception) { return false; }
    }

    public bool InterstitialReady { get { return Ready(interstitial); } }
    public bool RewardedReady { get { return Ready(rewarded); } }
    public bool QuickReady { get { return Ready(quick); } }

    public void LoadInterstitial(Action<bool> done) { Load(interstitial, done, a => interstitialLoad = a); }
    public void LoadRewarded(Action<bool> done) { Load(rewarded, done, a => rewardedLoad = a); }
    public void LoadQuick(Action<bool> done) { Load(quick, done, a => quickLoad = a); }

    static void Load(ILevelPlayFullscreen ad, Action<bool> done, Action<Action<bool>> setPending)
    {
        if (ad == null) { if (done != null) done(false); return; }
        try
        {
            setPending(done);
            ad.Load();
        }
        catch (Exception e)
        {
            Debug.Log("[ADS] LevelPlay load threw: " + e.Message);
            setPending(null);
            if (done != null) done(false);
        }
    }

    // ---- shows ----

    public void ShowInterstitial(AdShowEvents events) { interstitialShow = events; Show(interstitial, events); }
    public void ShowRewarded(AdShowEvents events) { rewardedShow = events; Show(rewarded, events); }
    public void ShowQuick(AdShowEvents events) { quickShow = events; Show(quick, events); }

    static void Show(ILevelPlayFullscreen ad, AdShowEvents events)
    {
        if (!Ready(ad)) { Fail(events, "not loaded"); return; }
        try { ad.Show(); }
        catch (Exception e) { Fail(events, e.Message); }
    }

    // ---- banner ----

    // No real banner unit (placeholder): nothing is requested.
    public bool BannerAvailable { get { return initialised && !AdsConfig.IsLevelPlayPlaceholder(ids.banner); } }

    public void ShowBanner()
    {
        if (!BannerAvailable) return;
        try
        {
            HideBanner();
            banner = sdk.CreateBanner(ids.banner);
            if (banner != null) banner.Load();
        }
        catch (Exception e) { Debug.Log("[ADS] LevelPlay banner threw: " + e.Message); banner = null; }
    }

    public void HideBanner()
    {
        var b = banner;
        banner = null;
        if (b == null) return;
        try { b.Destroy(); } catch (Exception) { }
    }

    // ---- test suite (dev builds) ----

    public bool TestSuiteAvailable { get { return testSuite && initialised; } }

    public bool LaunchTestSuite()
    {
        if (!TestSuiteAvailable) return false;
        try { sdk.LaunchTestSuite(); return true; }
        catch (Exception e) { Debug.Log("[ADS] LevelPlay test suite threw: " + e.Message); return false; }
    }

    static void Fail(AdShowEvents events, string message)
    {
        Debug.Log("[ADS] show failed: " + message);
        if (events != null && events.failed != null) events.failed(message);
    }
}
