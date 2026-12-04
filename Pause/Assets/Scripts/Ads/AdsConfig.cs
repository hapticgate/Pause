using UnityEngine;

// Everything about ads that is a decision or an ID, in ONE file.
//
// PROVIDER. Which SDK serves the ads is AdProviderChoice (LevelPlay by default; AdMob kept in the build, off; a remote
// override in Firestore config/app). The LevelPlay IDs are below the AdMob ones.
//
// MASTER SWITCH. MasterSwitch is TRUE (flipped by the go-live PR): Android release builds
// run UMP consent, initialise the Google SDK and show ads. Set it to false (and ship a new
// release) to turn ads off again; with it false the SDK is never initialised, no consent
// prompt shows, no ad is requested and AdsManifestGuard strips the ad permissions. The
// Play Console declarations (contains ads, Data safety, advertising ID) must match a build
// with this on. Developer mode (DeveloperUnlocks, only
// in editor / development / PAUSE_DEV builds) forces ads on so they can be tested with
// Google's test IDs.
//
// iOS. EnabledOnIos is TRUE (owner decision 2026-11-21): the first App Store release shows ads
// with the same behaviour as Android. StoreKit purchases (Remove Ads + Restore) shipped in
// PR #526, so an iOS player can remove ads. Set it false to turn iOS ads off again; with it
// false an iOS release build never shows ads even with MasterSwitch true.
//
// IDs. The real AdMob IDs (publisher pub-4397064133944218) are the constants without "Test". Google's
// published TEST IDs sit beside them. A real ad unit must never be requested by our own devices (AdMob treats a
// publisher's own traffic as invalid: the December 2026 suspension), so EVERY editor, development and PAUSE_DEV build
// gets the test units (TestBuild: the build kind, not the developer-mode switch, which a tester can turn off);
// release builds get the real ones. Dev builds also carry the test
// App ID in the manifest / Info.plist (Editor/Ads/AdsBuildSync.cs). The Google Mobile Ads settings asset is filled
// from this file at build time, so changing an ID here is the only edit.
public static class AdsConfig
{
    public const bool MasterSwitch = true;
    public const bool EnabledOnIos = true;

    // ---- real IDs (AdMob account, created 2026-11-02) ----
    public const string AndroidAppId = "ca-app-pub-4397064133944218~1721630335";
    public const string AndroidInterstitialUnit = "ca-app-pub-4397064133944218/9827798178";   // "Pause Forced Ad"
    public const string AndroidRewardedUnit = "ca-app-pub-4397064133944218/3137607605";       // "Pause Double Dust"

    public const string AndroidQuickUnit = "ca-app-pub-4397064133944218/7000577403";          // "Pause Quick Dust" (rewarded interstitial)

    // Banner on the results modal. NOT created in AdMob yet: the user must add a "Pause Banner" banner ad unit to each
    // app and paste the IDs here. While an ID still ends in the placeholder suffix, release builds request no banner.
    public const string BannerPlaceholderSuffix = "BANNER_TODO";
    public const string AndroidBannerUnit = "ca-app-pub-4397064133944218/7474385975";        // "Pause Banner"
    public const string IosBannerUnit = "ca-app-pub-4397064133944218/8592026521";            // "Pause Banner"

    public const string IosAppId = "ca-app-pub-4397064133944218~1298571462";
    public const string IosInterstitialUnit = "ca-app-pub-4397064133944218/3266259255";       // "Pause Forced Ad"
    public const string IosRewardedUnit = "ca-app-pub-4397064133944218/8095466996";           // "Pause Double Dust"
    public const string IosQuickUnit = "ca-app-pub-4397064133944218/2869760700";               // "Pause Quick Dust" (rewarded interstitial)

    // The owner's devices (hashed Google Mobile Ads ids). They get test ads even from the real units, so our own
    // TestFlight / device runs never touch live ads. Hashed ids only affect those exact devices; safe to ship.
    public static readonly string[] TestDeviceIds = { "2836cb6a9797dff13c03f14b10cbaff9" };

    // ---- Google's published test IDs (safe to ship and to click) ----
    public const string TestAndroidAppId = "ca-app-pub-3940256099942544~3347511713";
    public const string TestAndroidInterstitialUnit = "ca-app-pub-3940256099942544/1033173712";
    public const string TestAndroidRewardedUnit = "ca-app-pub-3940256099942544/5224354917";
    public const string TestIosAppId = "ca-app-pub-3940256099942544~1458002511";
    public const string TestIosInterstitialUnit = "ca-app-pub-3940256099942544/4411468910";
    public const string TestIosRewardedUnit = "ca-app-pub-3940256099942544/1712485313";
    public const string TestAndroidQuickUnit = "ca-app-pub-3940256099942544/5354046379";   // Google's rewarded interstitial test unit
    public const string TestIosQuickUnit = "ca-app-pub-3940256099942544/6978759866";
    public const string TestAndroidBannerUnit = "ca-app-pub-3940256099942544/6300978111";
    public const string TestIosBannerUnit = "ca-app-pub-3940256099942544/2934735716";

    // The shown text for the iOS App Tracking Transparency system prompt (NSUserTrackingUsageDescription).
    public const string TrackingUsageDescription =
        "This lets Pause show you ads that are more relevant to you. You can say no and still play.";

    // Google publishes every test ID under this publisher number.
    public const string TestPublisher = "ca-app-pub-3940256099942544";

    public static bool IsIos { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }

    // The live answer. True in Android release builds; iOS release builds follow EnabledOnIos.
    public static bool Enabled
    {
        get { return Resolve(MasterSwitch, EnabledOnIos, IsIos, DeveloperUnlocks.Enabled); }
    }

    // Pure form of Enabled, for tests.
    public static bool Resolve(bool masterSwitch, bool enabledOnIos, bool isIos, bool developerMode)
    {
        if (developerMode) return true;
        if (!masterSwitch) return false;
        return !isIos || enabledOnIos;
    }

    // Pure choice, for tests: developer mode (or a dev build) gets the test ID, release the real one.
    public static string Pick(bool useTest, string real, string test) { return useTest ? test : real; }

    // The App ID a build carries (AdsBuildSync): dev builds the test one.
    public static string AppIdFor(bool ios, bool devBuild)
    {
        return ios ? Pick(devBuild, IosAppId, TestIosAppId) : Pick(devBuild, AndroidAppId, TestAndroidAppId);
    }

    // Editor, development and PAUSE_DEV builds: never a live ad unit, whatever the developer-mode switch says.
    public static bool TestBuild { get { return DeveloperUnlocks.Available; } }

    public static string AppId { get { return AppIdFor(IsIos, TestBuild); } }
    public static string InterstitialUnit
    {
        get { return IsIos ? Pick(TestBuild, IosInterstitialUnit, TestIosInterstitialUnit) : Pick(TestBuild, AndroidInterstitialUnit, TestAndroidInterstitialUnit); }
    }
    public static string RewardedUnit
    {
        get { return IsIos ? Pick(TestBuild, IosRewardedUnit, TestIosRewardedUnit) : Pick(TestBuild, AndroidRewardedUnit, TestAndroidRewardedUnit); }
    }

    public static string QuickUnit
    {
        get { return IsIos ? Pick(TestBuild, IosQuickUnit, TestIosQuickUnit) : Pick(TestBuild, AndroidQuickUnit, TestAndroidQuickUnit); }
    }

    public static string BannerUnit
    {
        get { return IsIos ? Pick(TestBuild, IosBannerUnit, TestIosBannerUnit) : Pick(TestBuild, AndroidBannerUnit, TestAndroidBannerUnit); }
    }

    // True while a banner ID is empty or still a TODO placeholder: nothing may be requested with it.
    public static bool IsPlaceholder(string unit)
    {
        return string.IsNullOrEmpty(unit) || unit.EndsWith(BannerPlaceholderSuffix, System.StringComparison.Ordinal);
    }

    // Whether a banner may be requested at all: false only if a unit ID is empty or a placeholder.
    public static bool BannerRequestable { get { return !IsPlaceholder(BannerUnit); } }

    // The standard banner is 320x50 density-independent pixels.
    public const float BannerHeightDp = 50f;

    // Its height in screen pixels at a screen density (a missing density counts as 160 dpi = 1 px per dp).
    public static float BannerHeightPx(float dpi)
    {
        float d = dpi > 20f && dpi < 1000f ? dpi : 160f;
        return BannerHeightDp * d / 160f;
    }

    // True when the IDs the running game uses are Google test IDs (a test build).
    public static bool UsingTestIds
    {
        get { return InterstitialUnit.StartsWith(TestPublisher, System.StringComparison.Ordinal) && RewardedUnit.StartsWith(TestPublisher, System.StringComparison.Ordinal); }
    }

    // ================= LevelPlay (the default provider, AdProviderChoice) =================
    //
    // The LevelPlay dashboard (platform.ironsrc.com) gives one App Key per app and one ad unit ID per ad unit.
    // docs/monetization/levelplay.md has the owner's setup steps. Until the real values replace the *_TODO
    // placeholders, a release build refuses to build while LevelPlay is selected (BuildScript, ReleaseProblems), and
    // a build that runs anyway requests nothing (Usable is false: no SDK, no ads).
    //
    // TWO SETS OF IDS, so our own phones never see a live ad:
    //   Release  the "Pause" apps. Store builds only.
    //   Test     the "Pause DEV" apps, which stay in LevelPlay Test Mode forever (never set live in the dashboard), with
    //            the Unity Ads instance pointing at a Unity Ads project whose test mode is forced ON. Every editor,
    //            development and PAUSE_DEV build uses these (TestBuild). With them still placeholders, test builds
    //            run with no ad SDK at all (no ads, no test suite).
    // LevelPlay has no client-side "test mode" flag and no test-device API: test devices are registered in the
    // dashboards (LevelPlay > Settings > Test devices, ironSource Ads > Testing, Unity Ads > Monetization > Testing).
    public const string LevelPlayPlaceholderSuffix = "_TODO";

    // ---- release ("Pause" apps) ----
    public const string LevelPlayAndroidAppKey = "2a2fcaebd";
    public const string LevelPlayAndroidInterstitialUnit = "76tsl88vnerikm9g";   // "Forced Ad"
    public const string LevelPlayAndroidRewardedUnit = "0ozmu4w4jcfbcdj7";           // "Double Dust"
    public const string LevelPlayAndroidQuickUnit = "j0oz66o47doeiw8g";        // "Quick Dust" (2nd rewarded unit)
    public const string LevelPlayAndroidBannerUnit = "00514954nlm0a7u9";               // "Pause Banner"
    public const string LevelPlayIosAppKey = "2a2fd5b55";
    public const string LevelPlayIosInterstitialUnit = "em5esxqy6runucav";
    public const string LevelPlayIosRewardedUnit = "g5l1vxb3kizewjcq";
    public const string LevelPlayIosQuickUnit = "5dl9u9sfmpztvlzo";
    public const string LevelPlayIosBannerUnit = "d5rc2axw8ov09d44";

    // ---- test ("Pause DEV" apps, Test Mode forever) ----
    public const string LevelPlayTestAndroidAppKey = "LEVELPLAY_DEV_ANDROID_APP_KEY_TODO";
    public const string LevelPlayTestAndroidInterstitialUnit = "LEVELPLAY_DEV_ANDROID_INTERSTITIAL_TODO";
    public const string LevelPlayTestAndroidRewardedUnit = "LEVELPLAY_DEV_ANDROID_REWARDED_TODO";
    public const string LevelPlayTestAndroidQuickUnit = "LEVELPLAY_DEV_ANDROID_QUICK_REWARDED_TODO";
    public const string LevelPlayTestAndroidBannerUnit = "LEVELPLAY_DEV_ANDROID_BANNER_TODO";
    public const string LevelPlayTestIosAppKey = "LEVELPLAY_DEV_IOS_APP_KEY_TODO";
    public const string LevelPlayTestIosInterstitialUnit = "LEVELPLAY_DEV_IOS_INTERSTITIAL_TODO";
    public const string LevelPlayTestIosRewardedUnit = "LEVELPLAY_DEV_IOS_REWARDED_TODO";
    public const string LevelPlayTestIosQuickUnit = "LEVELPLAY_DEV_IOS_QUICK_REWARDED_TODO";
    public const string LevelPlayTestIosBannerUnit = "LEVELPLAY_DEV_IOS_BANNER_TODO";

    // ---- Unity Ads network: the Game IDs and placements of the HapticGate organisation's Unity Ads projects. They are
    // entered in the LevelPlay dashboard as the Unity Ads instance and are not used by the game's code; they are
    // recorded here so a release cannot ship before the network is set up (ReleaseProblems). Placements map:
    // interstitial -> Forced Ad, rewarded -> Double Dust and Quick Dust, banner -> Pause Banner. ----
    public const string UnityAdsAndroidGameId = "800487647";   // me.hapticgate.pause
    public const string UnityAdsIosGameId = "800487650";           // App Store id 6837574460
    public const string UnityAdsAndroidInterstitialPlacement = "BP_Interstitial_Android";
    public const string UnityAdsAndroidRewardedPlacement = "BP_Rewarded_Android";
    public const string UnityAdsAndroidBannerPlacement = "BP_Banner_Android";
    public const string UnityAdsIosInterstitialPlacement = "BP_Interstitial_iOS";
    public const string UnityAdsIosRewardedPlacement = "BP_Rewarded_iOS";
    public const string UnityAdsIosBannerPlacement = "BP_Banner_iOS";

    // True while a LevelPlay key or unit is empty or still a *_TODO placeholder.
    public static bool IsLevelPlayPlaceholder(string id)
    {
        return string.IsNullOrEmpty(id) || id.Trim().Length == 0 || id.EndsWith(LevelPlayPlaceholderSuffix, System.StringComparison.Ordinal);
    }

    // Pure: the IDs for a platform and build kind.
    public static LevelPlayIds LevelPlayFor(bool ios, bool testBuild)
    {
        if (ios)
            return testBuild
                ? new LevelPlayIds { appKey = LevelPlayTestIosAppKey, interstitial = LevelPlayTestIosInterstitialUnit, rewarded = LevelPlayTestIosRewardedUnit, quick = LevelPlayTestIosQuickUnit, banner = LevelPlayTestIosBannerUnit }
                : new LevelPlayIds { appKey = LevelPlayIosAppKey, interstitial = LevelPlayIosInterstitialUnit, rewarded = LevelPlayIosRewardedUnit, quick = LevelPlayIosQuickUnit, banner = LevelPlayIosBannerUnit };
        return testBuild
            ? new LevelPlayIds { appKey = LevelPlayTestAndroidAppKey, interstitial = LevelPlayTestAndroidInterstitialUnit, rewarded = LevelPlayTestAndroidRewardedUnit, quick = LevelPlayTestAndroidQuickUnit, banner = LevelPlayTestAndroidBannerUnit }
            : new LevelPlayIds { appKey = LevelPlayAndroidAppKey, interstitial = LevelPlayAndroidInterstitialUnit, rewarded = LevelPlayAndroidRewardedUnit, quick = LevelPlayAndroidQuickUnit, banner = LevelPlayAndroidBannerUnit };
    }

    public static LevelPlayIds LevelPlayIds { get { return LevelPlayFor(IsIos, TestBuild); } }

    // The SDK may start only with a real App Key and the three full-screen units (a placeholder banner just means
    // no banner). Otherwise the provider is the no-ads stub.
    public static bool Usable(LevelPlayIds ids)
    {
        return ids != null && !IsLevelPlayPlaceholder(ids.appKey) && !IsLevelPlayPlaceholder(ids.interstitial)
            && !IsLevelPlayPlaceholder(ids.rewarded) && !IsLevelPlayPlaceholder(ids.quick);
    }

    // The release gate (BuildScript): a store build of `ios` / Android while LevelPlay is the compiled provider must
    // carry every release ID (banner included). Empty = ready.
    public static System.Collections.Generic.List<string> ReleaseProblems(AdProviderKind compiled, bool ios)
    {
        var problems = new System.Collections.Generic.List<string>();
        if (compiled != AdProviderKind.LevelPlay) return problems;
        var ids = LevelPlayFor(ios, false);
        string p = ios ? "iOS" : "Android";
        if (IsLevelPlayPlaceholder(ids.appKey)) problems.Add(p + " LevelPlay App Key is a placeholder (" + ids.appKey + ")");
        if (IsLevelPlayPlaceholder(ids.interstitial)) problems.Add(p + " LevelPlay interstitial ad unit is a placeholder (" + ids.interstitial + ")");
        if (IsLevelPlayPlaceholder(ids.rewarded)) problems.Add(p + " LevelPlay rewarded ad unit is a placeholder (" + ids.rewarded + ")");
        if (IsLevelPlayPlaceholder(ids.quick)) problems.Add(p + " LevelPlay quick rewarded ad unit is a placeholder (" + ids.quick + ")");
        if (IsLevelPlayPlaceholder(ids.banner)) problems.Add(p + " LevelPlay banner ad unit is a placeholder (" + ids.banner + ")");
        foreach (string unity in ios
            ? new[] { UnityAdsIosGameId, UnityAdsIosInterstitialPlacement, UnityAdsIosRewardedPlacement, UnityAdsIosBannerPlacement }
            : new[] { UnityAdsAndroidGameId, UnityAdsAndroidInterstitialPlacement, UnityAdsAndroidRewardedPlacement, UnityAdsAndroidBannerPlacement })
            if (IsLevelPlayPlaceholder(unity)) problems.Add(p + " Unity Ads network ID is a placeholder (" + unity + ")");
        return problems;
    }
}
