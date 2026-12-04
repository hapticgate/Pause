using System;
using System.Threading;
using Unity.Services.LevelPlay;
using UnityEngine;

// The ONLY file that names a LevelPlay SDK type (Unity.Services.LevelPlay, package com.unity.services.levelplay).
// LevelPlayProvider drives it through ILevelPlayBridge. Every SDK callback is re-posted to Unity's main thread (the
// SDK already does this for ad events; init and future events are covered too), so the provider and AdController
// only ever run on the main thread. Constructed only on Android / iOS devices (AdProviders), never in the editor.
public sealed class LevelPlaySdkBridge : ILevelPlayBridge
{
    readonly SynchronizationContext main;

    public LevelPlaySdkBridge()
    {
        main = SynchronizationContext.Current;
    }

    void Post(Action a)
    {
        if (a == null) return;
        if (main == null || SynchronizationContext.Current == main) { Safe(a); return; }
        main.Post(_ => Safe(a), null);
    }

    static void Safe(Action a)
    {
        try { a(); } catch (Exception e) { Debug.LogException(e); }
    }

    public void SetPrivacy(LevelPlayPrivacy privacy)
    {
        LevelPlayPrivacySettings.SetCOPPA(privacy.childDirected);
        if (privacy.doNotSell.HasValue) LevelPlayPrivacySettings.SetCCPA(privacy.doNotSell.Value);
#if UNITY_IOS
        // Like AdMob's SetiOSAppPauseOnBackground(true): Unity pauses while a full-screen ad is up (ad callbacks still run).
        LevelPlay.SetPauseGame(true);
#endif
    }

    public void EnableTestSuite() { LevelPlay.SetMetaData("is_test_suite", "enable"); }

    Action initOk;
    Action<string> initFailed;

    public void Init(string appKey, Action ok, Action<string> failed)
    {
        initOk = ok; initFailed = failed;
        LevelPlay.OnInitSuccess += OnInitSuccess;
        LevelPlay.OnInitFailed += OnInitFailed;
        LevelPlay.Init(appKey);
    }

    void OnInitSuccess(LevelPlayConfiguration config) { Post(initOk); }
    void OnInitFailed(LevelPlayInitError error) { var f = initFailed; string m = error != null ? error.ToString() : "unknown"; Post(() => { if (f != null) f(m); }); }

    public void LaunchTestSuite() { LevelPlay.LaunchTestSuite(); }

    public ILevelPlayFullscreen CreateInterstitial(string adUnitId) { return new Interstitial(this, new LevelPlayInterstitialAd(adUnitId)); }
    public ILevelPlayFullscreen CreateRewarded(string adUnitId) { return new Rewarded(this, new LevelPlayRewardedAd(adUnitId)); }

    public ILevelPlayBanner CreateBanner(string adUnitId)
    {
        var config = new LevelPlayBannerAd.Config.Builder()
            .SetSize(LevelPlayAdSize.BANNER)                       // 320x50, AdsConfig.BannerHeightDp
            .SetPosition(LevelPlayBannerPosition.BottomCenter)
            .SetDisplayOnLoad(true)
            .SetRespectSafeArea(true)
            .Build();
        return new Banner(new LevelPlayBannerAd(adUnitId, config));
    }

    abstract class Fullscreen : ILevelPlayFullscreen
    {
        protected readonly LevelPlaySdkBridge bridge;
        protected Fullscreen(LevelPlaySdkBridge bridge) { this.bridge = bridge; }
        public abstract bool IsReady();
        public abstract void Load();
        public abstract void Show();
        public event Action Loaded, Displayed, Closed, Rewarded;
        public event Action<string> LoadFailed, DisplayFailed;
        protected void OnLoaded(LevelPlayAdInfo i) { bridge.Post(() => { if (Loaded != null) Loaded(); }); }
        protected void OnLoadFailed(LevelPlayAdError e) { string m = e != null ? e.ToString() : "load failed"; bridge.Post(() => { if (LoadFailed != null) LoadFailed(m); }); }
        protected void OnDisplayed(LevelPlayAdInfo i) { bridge.Post(() => { if (Displayed != null) Displayed(); }); }
        protected void OnDisplayFailed(LevelPlayAdInfo i, LevelPlayAdError e) { string m = e != null ? e.ToString() : "display failed"; bridge.Post(() => { if (DisplayFailed != null) DisplayFailed(m); }); }
        protected void OnClosed(LevelPlayAdInfo i) { bridge.Post(() => { if (Closed != null) Closed(); }); }
        protected void OnRewarded(LevelPlayAdInfo i, LevelPlayReward r) { bridge.Post(() => { if (Rewarded != null) Rewarded(); }); }
    }

    sealed class Interstitial : Fullscreen
    {
        readonly LevelPlayInterstitialAd ad;
        public Interstitial(LevelPlaySdkBridge bridge, LevelPlayInterstitialAd ad) : base(bridge)
        {
            this.ad = ad;
            ad.OnAdLoaded += OnLoaded;
            ad.OnAdLoadFailed += OnLoadFailed;
            ad.OnAdDisplayed += OnDisplayed;
            ad.OnAdDisplayFailed += OnDisplayFailed;
            ad.OnAdClosed += OnClosed;
        }
        public override bool IsReady() { return ad.IsAdReady(); }
        public override void Load() { ad.LoadAd(); }
        public override void Show() { ad.ShowAd(); }
    }

    sealed class Rewarded : Fullscreen
    {
        readonly LevelPlayRewardedAd ad;
        public Rewarded(LevelPlaySdkBridge bridge, LevelPlayRewardedAd ad) : base(bridge)
        {
            this.ad = ad;
            ad.OnAdLoaded += OnLoaded;
            ad.OnAdLoadFailed += OnLoadFailed;
            ad.OnAdDisplayed += OnDisplayed;
            ad.OnAdDisplayFailed += OnDisplayFailed;
            ad.OnAdClosed += OnClosed;
            ad.OnAdRewarded += OnRewarded;
        }
        public override bool IsReady() { return ad.IsAdReady(); }
        public override void Load() { ad.LoadAd(); }
        public override void Show() { ad.ShowAd(); }
    }

    sealed class Banner : ILevelPlayBanner
    {
        readonly LevelPlayBannerAd ad;
        public Banner(LevelPlayBannerAd ad) { this.ad = ad; }
        public void Load() { ad.LoadAd(); }
        public void Destroy() { ad.DestroyAd(); }
    }
}
