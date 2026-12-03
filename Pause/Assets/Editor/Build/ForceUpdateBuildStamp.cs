using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Bakes this build's number into Assets/Resources/BuildNumber.txt (gitignored) before every Android / iOS player
// build, BuildScript's and the editor's Build And Run alike. AppBuild reads the OS first (versionCode, CFBundleVersion)
// and falls back to this file, so the forced-update check (docs/force-update.md) knows the build even where the OS
// read fails. The number is the one the store sees:
//   Android  PlayerSettings.Android.bundleVersionCode
//   iOS      BuildScript.IosReleaseBuildNumber() for a release export (what IOSReleasePostProcess writes into
//            CFBundleVersion: the Android code or PAUSE_IOS_BUILD_NUMBER), PlayerSettings.iOS.buildNumber otherwise
public class ForceUpdateBuildStamp : IPreprocessBuildWithReport
{
    public const string AssetPath = "Assets/Resources/" + AppBuild.ResourceName + ".txt";

    public int callbackOrder { get { return 0; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        int n = NumberFor(report.summary.platform);
        if (n <= 0) return;   // a desktop build: no store build number
        Write(n);
    }

    public static int NumberFor(BuildTarget target)
    {
        switch (target)
        {
            case BuildTarget.Android: return PlayerSettings.Android.bundleVersionCode;
            case BuildTarget.iOS:
                bool release = Environment.GetEnvironmentVariable(BuildScript.IosReleaseMarkerEnv) == "1";
                return AppBuild.Parse(release ? BuildScript.IosReleaseBuildNumber() : PlayerSettings.iOS.buildNumber);
            default: return 0;
        }
    }

    public static void Write(int build)
    {
        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        string text = build.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (File.Exists(full) && File.ReadAllText(full) == text) return;
        File.WriteAllText(full, text);
        AssetDatabase.ImportAsset(AssetPath);
        Debug.Log("[BUILD] build number " + text + " -> " + AssetPath);
    }
}
