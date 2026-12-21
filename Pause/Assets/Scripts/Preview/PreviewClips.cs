using System.Collections.Generic;
using UnityEngine;

// THE ONE REGISTRY OF PREVIEW CLIPS (docs/preview-videos.md): every "training video" the game can play -- a ship's ultimate
// (stock and fully upgraded) and secret power in the Space Dock, a drone form / shot / perk / fusion and an atom fusion in the
// Atlas Log -- is named by a clip id, and this table says which of those ids have a file shipped.
//
// FILES. MP4 (H.264, no audio, ~360x504 portrait, a few seconds, looping) in Assets/StreamingAssets/PreviewVideos/<id>.mp4.
// Adding a clip is a drop-in: copy the file there. PreviewVideoIndexBuilder (Editor) rewrites Resources/PreviewVideoIndex.txt
// (one "id=file.mp4" line per clip) on import and before every build; on Android a StreamingAssets folder is inside the APK
// and cannot be listed at runtime, which is why the index exists. In the Editor the folder is also scanned directly.
//
// IDS (all lower case; ids match files case-insensitively, the index keeps each file's own spelling):
//   ships      ult-<key>-stock   ult-<key>-full   power-<key>      <key> = ShipId.KeyOf(id), e.g. ult-neoncomet-stock
//   drones     form-orbitblade-l1   form-orbitblade-l7   module-echo   fusion-buzzsawhalo (E1)   fusion-buzzsawhalo-e3   fusion-<legendary>
//   atoms      atomfusion-bloom
// A missing clip is not an error: the view shows its fallback (the dock's flipbook, the atlas log's still art).
public static class PreviewClips
{
    public const string Folder = "PreviewVideos";
    public const string IndexResource = "PreviewVideoIndex";
    public const string Extension = ".mp4";
    public const int ClipWidth = 360, ClipHeight = 504;
    public const float Aspect = ClipWidth / (float)ClipHeight;

    // ---- ids ----

    public static string ShipUltimate(int ship, bool full)
    {
        string key = ShipId.ArtKeyOf(ship);
        return key == null ? null : "ult-" + key.ToLowerInvariant() + (full ? "-full" : "-stock");
    }

    public static string ShipPower(int ship)
    {
        string key = ShipId.ArtKeyOf(ship);
        return key == null ? null : "power-" + key.ToLowerInvariant();
    }

    // Drone clip ids are not built here: each Atlas Log drone entry names its own (DroneEntry.steps, DroneRoster).

    // ---- the table ----

    static Dictionary<string, string> files;   // lower-case id -> file name as shipped

    static Dictionary<string, string> Files
    {
        get
        {
            if (files == null) Load();
            return files;
        }
    }

    public static int Count { get { return Files.Count; } }
    public static bool Has(string id) { return !string.IsNullOrEmpty(id) && Files.ContainsKey(id.ToLowerInvariant()); }

    // The path VideoPlayer.url takes (a file path on iOS and desktop, jar:file://... inside the APK on Android).
    public static string UrlOf(string id)
    {
        string file;
        if (string.IsNullOrEmpty(id) || !Files.TryGetValue(id.ToLowerInvariant(), out file)) return null;
        return Application.streamingAssetsPath + "/" + Folder + "/" + file;
    }

    public static IEnumerable<string> Ids { get { return Files.Keys; } }

    // Tests and the Editor's importer: replace the table with an index text ("id=file.mp4" or just "file.mp4" per line,
    // '#' starts a comment), or forget it so the next lookup loads it again.
    public static void SetIndex(string text)
    {
        files = new Dictionary<string, string>();
        Parse(text, files);
    }

    public static void Reload() { files = null; }

    public static void Parse(string text, Dictionary<string, string> into)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string id, file;
            int eq = line.IndexOf('=');
            if (eq == 0) continue;
            if (eq > 0) { id = line.Substring(0, eq).Trim(); file = line.Substring(eq + 1).Trim(); }
            else { file = line; id = System.IO.Path.GetFileNameWithoutExtension(line); }
            if (id.Length == 0 || file.Length == 0) continue;
            into[id.ToLowerInvariant()] = file;
        }
    }

    static void Load()
    {
        files = new Dictionary<string, string>();
        var index = Resources.Load<TextAsset>(IndexResource);
        if (index != null) Parse(index.text, files);
#if UNITY_EDITOR
        // a clip just dropped in the folder plays without waiting for the index to be rewritten
        string dir = System.IO.Path.Combine(Application.streamingAssetsPath, Folder);
        if (System.IO.Directory.Exists(dir))
            foreach (string path in System.IO.Directory.GetFiles(dir, "*" + Extension))
            {
                string file = System.IO.Path.GetFileName(path);
                files[System.IO.Path.GetFileNameWithoutExtension(file).ToLowerInvariant()] = file;
            }
#endif
    }
}
