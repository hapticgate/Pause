using System;

// Which ad SDK serves the game's ads (docs/monetization/levelplay.md).
//
//   LevelPlay  Unity LevelPlay (Ads Mediation package) with Unity Ads as the network. The default.
//   AdMob      The Google Mobile Ads SDK (AdMobProvider). Kept in the build, OFF: the AdMob account got a 29-day,
//              non-appealable invalid-traffic suspension (December 2026). While it is not selected the Google Mobile Ads
//              SDK is never initialised and never asked for an ad (LevelPlayProviderTest proves it).
//   Stub       No ad SDK at all: nothing is ever loaded or shown (an emergency off switch).
//
// TO SWITCH ADMOB BACK ON: change `Compiled` below to AdProviderKind.AdMob and ship a build, or set the string
// field `adProvider: "admob"` in the Firestore document config/app (a remote override, below). Either way, only
// after the suspension has ended. Google's own advice is to add AdMob as a LevelPlay mediation network instead
// (docs/monetization/levelplay.md, "AdMob after the suspension").
//
// The remote override. ForceUpdate reads config/app once per launch and caches it (PlayerPrefs). The ad provider is
// decided ONCE, at the first ad boot of a launch, from that cache, so a new value takes effect on the launch AFTER the
// one that read it (ad init never waits on the network). Accepted values, any case: "levelplay", "admob", "stub"
// ("off" and "none" mean stub). A missing, empty or unknown value, a cache that did not come from the server, or no
// cache at all: the compiled default.
public enum AdProviderKind { LevelPlay, AdMob, Stub }

public static class AdProviderChoice
{
    // THE ONE LINE: the compiled default.
    public const AdProviderKind Compiled = AdProviderKind.LevelPlay;

    public const string RemoteField = "adProvider";

    // Pure: the remote text -> a provider, or null when it names none.
    public static AdProviderKind? Parse(string remote)
    {
        if (string.IsNullOrEmpty(remote)) return null;
        switch (remote.Trim().ToLowerInvariant())
        {
            case "levelplay": case "level_play": case "level play": return AdProviderKind.LevelPlay;
            case "admob": return AdProviderKind.AdMob;
            case "stub": case "off": case "none": return AdProviderKind.Stub;
            default: return null;
        }
    }

    // Pure: the provider for this launch.
    public static AdProviderKind Resolve(AdProviderKind compiled, string remote)
    {
        var r = Parse(remote);
        return r.HasValue ? r.Value : compiled;
    }

    // Test seam: the remote value as this launch sees it (null: read ForceUpdate's cache).
    public static Func<string> RemoteSource;

    static AdProviderKind? active;

    // Read once per launch (the first ad boot) and kept: the provider never changes under a running controller.
    public static AdProviderKind Active
    {
        get
        {
            if (!active.HasValue) active = FeatureFlags.On(FeatureFlags.AdMob) ? AdProviderKind.AdMob : Resolve(Compiled, ReadRemote());   // (FEATURE FLAGS)
            return active.Value;
        }
    }

    // The Shop's QUICK AD exists only on the provider with a short rewarded format (ShopCatalog.QuickAdOffered).
    public static bool HasQuickFormat { get { return Active == AdProviderKind.AdMob; } }

    // Tests: forget the launch decision.
    public static void ResetForTests() { active = null; }

    static string ReadRemote()
    {
        try
        {
            if (RemoteSource != null) return RemoteSource();
            var cached = ForceUpdate.Cached();
            return cached != null && cached.fromServer ? cached.adProvider : null;
        }
        catch (Exception) { return null; }
    }
}
