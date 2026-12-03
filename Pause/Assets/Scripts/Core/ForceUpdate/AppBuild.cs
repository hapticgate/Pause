using UnityEngine;

// This build's number, the one the forced-update check compares (docs/force-update.md):
//   Android  the installed package's versionCode (AndroidBundleVersionCode at build time)
//   iOS      CFBundleVersion from the app's Info.plist (BuildScript.BuildIOSRelease sets it to the Android code,
//            or PAUSE_IOS_BUILD_NUMBER)
// Read from the OS first (what the store installed is the truth), then from Resources/BuildNumber.txt, which
// ForceUpdateBuildStamp writes into every Android / iOS player build. 0 = unknown, and an unknown build is never
// told to update (fail open).
public static class AppBuild
{
    public const string ResourceName = "BuildNumber";   // Assets/Resources/BuildNumber.txt (generated, gitignored)

    static int? current;

    public static int Current
    {
        get
        {
            if (current.HasValue) return current.Value;
            int n = ReadNative();
            if (n <= 0) n = ReadBaked();
            current = n;
            return n;
        }
    }

    // Tests: pretend this build has that number (null: read it again).
    public static void OverrideForTests(int? build) { current = build; }

    // "10037" (whitespace allowed) -> 10037; anything else -> 0.
    public static int Parse(string text)
    {
        int n;
        if (string.IsNullOrEmpty(text) || !int.TryParse(text.Trim(), System.Globalization.NumberStyles.None,
                                                        System.Globalization.CultureInfo.InvariantCulture, out n)) return 0;
        return n > 0 && n <= ForceUpdateRules.MaxBuild ? n : 0;
    }

    public static int ReadBaked()
    {
        try
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            return asset != null ? Parse(asset.text) : 0;
        }
        catch (System.Exception) { return 0; }
    }

#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int PauseBundleVersion();   // Plugins/iOS/PauseBundleInfo.mm
#endif

    static int ReadNative()
    {
        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
            using (var info = pm.Call<AndroidJavaObject>("getPackageInfo", activity.Call<string>("getPackageName"), 0))
                return info.Get<int>("versionCode");
#elif UNITY_IOS && !UNITY_EDITOR
            return PauseBundleVersion();
#endif
        }
        catch (System.Exception e) { Debug.Log("[ForceUpdate] build number unreadable from the OS: " + e.Message); }
        return 0;
    }
}
