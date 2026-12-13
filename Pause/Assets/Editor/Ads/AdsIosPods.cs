using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;

// The Google Mobile Ads and UMP native SDKs reach the iOS build as CocoaPods. The External Dependency Manager
// writes the Podfile from the plugin's *Dependencies.xml when CocoaPods is available on the build machine. If it
// did not (no `pod` tool installed, resolver disabled), this writes an equivalent Podfile so the Xcode project
// still names the pods: run `pod install` in the export folder and open Unity-iPhone.xcworkspace.
//
// LevelPlay (the default ad provider) adds two pods, the versions the LevelPlay Network Manager installed into
// Assets/LevelPlay/Editor/*Dependencies.xml (IronSourceSDK + the Unity Ads adapter, which brings UnityAds). The Google
// pods stay: UMP is the consent UI for every provider, and the AdMob SDK stays in the build behind AdProviderChoice.
//
// SKAdNetwork: Google's PListProcessor writes Google's IDs into Info.plist; MergeSkAdNetworkIds then adds LevelPlay's
// and Unity Ads' (LevelPlaySKAdNetworkItems.xml, a vendored snapshot), skipping any ID already there.
public static class AdsIosPods
{
    public const string AdsPod = "Google-Mobile-Ads-SDK";
    public const string AdsPodVersion = "~> 13.11";
    public const string UmpPod = "GoogleUserMessagingPlatform";
    public const string UmpPodVersion = "3.1.0";

    // Keep equal to Assets/LevelPlay/Editor/IronSourceSDKDependencies.xml, ISUnityAdsAdapterDependencies.xml and
    // ISAdMobAdapterDependencies.xml.
    public const string LevelPlayPod = "IronSourceSDK";
    public const string LevelPlayPodVersion = "9.7.0.0";
    public const string UnityAdsAdapterPod = "IronSourceUnityAdsAdapter";
    public const string UnityAdsAdapterPodVersion = "5.14.0.0";
    // AdMob as a LevelPlay bidder. 5.20.0.0 pins Google-Mobile-Ads-SDK = 13.13.0, inside AdsPodVersion's "~> 13.11".
    public const string AdMobAdapterPod = "IronSourceAdMobAdapter";
    public const string AdMobAdapterPodVersion = "5.20.0.0";

    public const string SkAdNetworkListPath = "Assets/Editor/Ads/LevelPlaySKAdNetworkItems.xml";

    public const string FirebaseVersion = "12.19.3";   // keep equal to the iosPod versions in Assets/Firebase/Editor/*Dependencies.xml
    public const string MinIos = "15.0";               // Firebase 12 needs iOS 15; also the Player minimum

    // Not `#if UNITY_IOS` / `#if PAUSE_FIREBASE`: on a cold Library the editor assemblies are first compiled for the
    // previous active target (those defines are off), the build then switches to iOS mid-run, and a guarded hook is
    // missing from the first export (no Podfile). Everything here works under any active target.
    static bool FirebaseInProject()
    {
        return File.Exists(Path.Combine(UnityEngine.Application.dataPath, "Firebase/Config/GoogleService-Info.plist"));
    }

    public static string Podfile()
    {
        return "source 'https://github.com/CocoaPods/Specs'\n"
            + "platform :ios, '" + MinIos + "'\n"
            + "use_frameworks! :linkage => :static\n"
            + "target 'UnityFramework' do\n"
            + (FirebaseInProject()
                ? "  pod 'Firebase/Core', '" + FirebaseVersion + "'\n"
                + "  pod 'Firebase/Auth', '" + FirebaseVersion + "'\n"
                + "  pod 'Firebase/Firestore', '" + FirebaseVersion + "'\n"
                + "  pod 'Firebase/AppCheck', '" + FirebaseVersion + "'\n"
                : "")
            + "  pod '" + AdsPod + "', '" + AdsPodVersion + "'\n"
            + "  pod '" + UmpPod + "', '" + UmpPodVersion + "'\n"
            + "  pod '" + LevelPlayPod + "', '" + LevelPlayPodVersion + "'\n"
            + "  pod '" + UnityAdsAdapterPod + "', '" + UnityAdsAdapterPodVersion + "'\n"
            + "  pod '" + AdMobAdapterPod + "', '" + AdMobAdapterPodVersion + "'\n"
            + "end\n"
            + "target 'Unity-iPhone' do\nend\n"
            // Older transitive pods (gRPC, leveldb, GoogleUtilities...) declare iOS 10-12, which current Xcode rejects.
            + "post_install do |installer|\n"
            + "  installer.pods_project.targets.each do |t|\n"
            + "    t.build_configurations.each { |c| c.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '" + MinIos + "' }\n"
            + "  end\n"
            + "end\n";
    }

    // The vendored LevelPlay + Unity Ads SKAdNetwork IDs (lower case, in file order, no duplicates).
    public static List<string> LevelPlaySkAdNetworkIds()
    {
        var ids = new List<string>();
        string path = Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), SkAdNetworkListPath);
        if (!File.Exists(path)) return ids;
        foreach (Match m in Regex.Matches(File.ReadAllText(path), "<SKAdNetworkIdentifier>\\s*([^<\\s]+)\\s*</SKAdNetworkIdentifier>"))
        {
            string id = m.Groups[1].Value.ToLowerInvariant();
            if (!ids.Contains(id)) ids.Add(id);
        }
        return ids;
    }

    // Pure: `existing` (the Info.plist's identifiers, any case) plus every id in `add` not already present.
    public static List<string> MergeSkAdNetworkIds(IEnumerable<string> existing, IEnumerable<string> add)
    {
        var merged = new List<string>();
        var seen = new HashSet<string>();
        foreach (var list in new[] { existing, add })
            foreach (string raw in list)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string id = raw.Trim().ToLowerInvariant();
                if (seen.Add(id)) merged.Add(id);
            }
        return merged;
    }

    [PostProcessBuild(500)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;
        MergeSkAdNetworkIntoPlist(Path.Combine(buildPath, "Info.plist"));
        string podfile = Path.Combine(buildPath, "Podfile");
        if (File.Exists(podfile)) return;   // the dependency manager already wrote it
        File.WriteAllText(podfile, Podfile());
        UnityEngine.Debug.Log("[ADS] iOS: no Podfile from the dependency manager; wrote one at " + podfile + " (run `pod install` there; `make build-ios-sim` does).");
    }

    // Info.plist SKAdNetworkItems: Google's (already written) + LevelPlay's + Unity Ads', deduplicated. Plain text
    // editing of the plist XML so this file needs no iOS-only assembly (see the note on FirebaseInProject).
    static void MergeSkAdNetworkIntoPlist(string plistPath)
    {
        if (!File.Exists(plistPath)) return;
        string plist = File.ReadAllText(plistPath);
        var existing = new List<string>();
        foreach (Match m in Regex.Matches(plist, "<key>SKAdNetworkIdentifier</key>\\s*<string>([^<]+)</string>"))
            existing.Add(m.Groups[1].Value);
        var merged = MergeSkAdNetworkIds(existing, LevelPlaySkAdNetworkIds());
        var sb = new System.Text.StringBuilder();
        sb.Append("<key>SKAdNetworkItems</key>\n\t<array>\n");
        foreach (string id in merged)
            sb.Append("\t\t<dict>\n\t\t\t<key>SKAdNetworkIdentifier</key>\n\t\t\t<string>").Append(id).Append("</string>\n\t\t</dict>\n");
        sb.Append("\t</array>");
        var block = new Regex("<key>SKAdNetworkItems</key>\\s*<array>.*?</array>", RegexOptions.Singleline);
        if (block.IsMatch(plist)) plist = block.Replace(plist, sb.ToString(), 1);
        else
        {
            int end = plist.LastIndexOf("</dict>", System.StringComparison.Ordinal);
            if (end < 0) { UnityEngine.Debug.LogError("[ADS] iOS: Info.plist has no root dict; SKAdNetworkItems not merged"); return; }
            plist = plist.Substring(0, end) + "\t" + sb + "\n" + plist.Substring(end);
        }
        File.WriteAllText(plistPath, plist);
        UnityEngine.Debug.Log("[ADS] iOS: SKAdNetworkItems " + existing.Count + " (Google) -> " + merged.Count + " with LevelPlay + Unity Ads");
    }
}
