using System;
using System.Collections.Generic;
using UnityEngine;

// The forced-update check's pure half (docs/force-update.md): the Firestore document `config/app`, what it says
// about this build, and the fail-open rules. No Unity scene, no SDK: ForceUpdateTest drives every case.
//
//   config/app = {
//     minBuild:    { ios: 10037, android: 10037 },   // below this the game is blocked (UPDATE REQUIRED)
//     latestBuild: { ios: 10037, android: 10037 },   // below this a dismissible "Update available" chip shows
//     iosUrl:      "https://apps.apple.com/app/id6837574460",                          // the store pages
//     androidUrl:  "https://play.google.com/store/apps/details?id=me.hapticgate.pause", // (the client has them too)
//     adProvider:  "..."         // optional: which ad SDK the NEXT launch uses (AdProviderChoice has the values)
//   }
//
// Anything missing, mistyped or unknown asks nothing of the player: a field that is not a whole number above 0 is
// "no rule", an unknown platform key is ignored, an unknown client platform is never told to update.
public enum UpdateNeed { None, Available, Required }

// How a fetch of the document ended.
public enum ConfigFetch { Ok, Missing, Failed }

[Serializable]
public sealed class AppVersionConfig
{
    public int minIos, minAndroid, latestIos, latestAndroid;   // 0 = no rule
    public string urlIos, urlAndroid;                           // null = the built-in store page
    public string adProvider;                                   // AdProviderChoice remote override (null = compiled default)
    public bool fromServer;                                     // read from Firestore (never made up on the device)
    public long fetchedAtUnix;

    public int Min(string platform) { return platform == ForceUpdateRules.Ios ? minIos : platform == ForceUpdateRules.Android ? minAndroid : 0; }
    public int Latest(string platform) { return platform == ForceUpdateRules.Ios ? latestIos : platform == ForceUpdateRules.Android ? latestAndroid : 0; }
    public string Url(string platform) { return platform == ForceUpdateRules.Ios ? urlIos : platform == ForceUpdateRules.Android ? urlAndroid : null; }
}

public static class ForceUpdateRules
{
    public const string Ios = "ios", Android = "android";
    public const string Collection = "config", Document = "app";
    public const string MinField = "minBuild", LatestField = "latestBuild", IosUrlField = "iosUrl", AndroidUrlField = "androidUrl";

    // The store pages (UPDATE opens these unless the document names another page on the same store).
    public const string IosAppId = "6837574460";
    public const string AndroidPackage = "me.hapticgate.pause";
    public const string IosStoreUrl = "https://apps.apple.com/app/id" + IosAppId;
    public const string AndroidStoreUrl = "https://play.google.com/store/apps/details?id=" + AndroidPackage;

    // A build number above this is not a build number (a typo with extra digits): no rule.
    public const int MaxBuild = 100000000;

    // ---- the decision ----

    // What `build` on `platform` must do under `config` (null: nothing known). Unknown build (<= 0) or platform: None.
    public static UpdateNeed Decide(int build, string platform, AppVersionConfig config)
    {
        if (config == null || build <= 0 || (platform != Ios && platform != Android)) return UpdateNeed.None;
        int min = config.Min(platform), latest = config.Latest(platform);
        if (min > 0 && build < min) return UpdateNeed.Required;
        if (latest > 0 && build < latest) return UpdateNeed.Available;
        return UpdateNeed.None;
    }

    // The config the decision uses. A fresh read wins (a missing document means no rule, whatever was cached). With no
    // answer (offline, timed out, an error, or not answered yet) the cached copy counts, and only if it came from the
    // server: a cache can block only because the server once said this build is too old.
    public static AppVersionConfig Effective(ConfigFetch? status, AppVersionConfig fresh, AppVersionConfig cached)
    {
        if (status == ConfigFetch.Ok) return fresh;
        if (status == ConfigFetch.Missing) return null;
        return cached != null && cached.fromServer ? cached : null;
    }

    // Developer builds and the editor never block on the server's word (the chip still shows, so the fetch can be
    // seen working); the debug override replaces the decision outright.
    public static UpdateNeed ForBuildKind(UpdateNeed need, bool devBuild, UpdateNeed? debugOverride)
    {
        if (!devBuild) return need;
        if (debugOverride.HasValue) return debugOverride.Value;
        return need == UpdateNeed.Required ? UpdateNeed.Available : need;
    }

    // ---- the store page ----

    public static string StoreUrl(string platform, AppVersionConfig config)
    {
        string fallback = platform == Ios ? IosStoreUrl : AndroidStoreUrl;
        string url = config != null ? config.Url(platform) : null;
        return SafeStoreUrl(platform, url) ? url : fallback;
    }

    // Only an https page on that platform's own store: the document can move the listing, never send players elsewhere.
    public static bool SafeStoreUrl(string platform, string url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > 300) return false;
        string host = platform == Ios ? "https://apps.apple.com/" : platform == Android ? "https://play.google.com/" : null;
        return host != null && url.StartsWith(host, StringComparison.Ordinal) && url.IndexOfAny(new[] { ' ', '\n', '\r', '"', '<', '>' }) < 0;
    }

    // ---- reading the document ----

    // The document as Firestore's ToDictionary() gives it (nested maps are dictionaries, integers are long).
    public static AppVersionConfig Parse(IDictionary<string, object> doc, long nowUnix)
    {
        var c = new AppVersionConfig { fromServer = true, fetchedAtUnix = nowUnix };
        if (doc == null) return c;
        var min = Map(doc, MinField);
        var latest = Map(doc, LatestField);
        c.minIos = Build(min, Ios); c.minAndroid = Build(min, Android);
        c.latestIos = Build(latest, Ios); c.latestAndroid = Build(latest, Android);
        c.urlIos = Text(doc, IosUrlField); c.urlAndroid = Text(doc, AndroidUrlField);
        string ad = Text(doc, AdProviderChoice.RemoteField);
        c.adProvider = ad != null && ad.Length <= 40 ? ad : null;   // AdProviderChoice.Parse decides what it means
        return c;
    }

    static IDictionary<string, object> Map(IDictionary<string, object> d, string key)
    {
        object v;
        return d != null && d.TryGetValue(key, out v) ? v as IDictionary<string, object> : null;
    }

    // A whole number in 1..MaxBuild (a long, an int, or a double with no fraction: the console's "number"), else 0.
    public static int Build(IDictionary<string, object> map, string key)
    {
        object v;
        if (map == null || !map.TryGetValue(key, out v) || v == null) return 0;
        double n;
        if (v is long) n = (long)v;
        else if (v is int) n = (int)v;
        else if (v is double) n = (double)v;
        else return 0;   // a string, a bool, a map: not a build number
        if (double.IsNaN(n) || n != Math.Floor(n) || n < 1 || n > MaxBuild) return 0;
        return (int)n;
    }

    static string Text(IDictionary<string, object> map, string key)
    {
        object v;
        return map != null && map.TryGetValue(key, out v) ? v as string : null;
    }

    // ---- the cache (PlayerPrefs) ----

    public static string ToCache(AppVersionConfig c) { return c == null ? "" : JsonUtility.ToJson(c); }

    public static AppVersionConfig FromCache(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var c = JsonUtility.FromJson<AppVersionConfig>(json);
            if (c == null) return null;
            // the cache is re-checked like the document: nonsense is no rule
            c.minIos = Clean(c.minIos); c.minAndroid = Clean(c.minAndroid);
            c.latestIos = Clean(c.latestIos); c.latestAndroid = Clean(c.latestAndroid);
            return c;
        }
        catch (Exception) { return null; }
    }

    static int Clean(int n) { return n >= 1 && n <= MaxBuild ? n : 0; }
}
