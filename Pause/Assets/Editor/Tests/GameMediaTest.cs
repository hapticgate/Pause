using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// No gameplay video ships -- one exception: the PREVIEW CLIPS (the dock's ship previews and the atlas log's drone videos,
// Scripts/Preview, docs/preview-videos.md). They live only in StreamingAssets/PreviewVideos, play only through
// PreviewVideoPlayer, and no scene carries a video component.
// The title-menu loop (TitleVideo, title_loop.mp4) and the Options "HOW TO PLAY" clip (HowToPlayClip, tutorial_demo.mp4),
// both played by LoopingClip from StreamingAssets/Video, were rejected: the home backdrop is the real in-game backdrop
// layers (MenuBackdrop) and Options has no clip. This keeps them from coming back.
public static class GameMediaTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[MEDIA] PASS  " : "[MEDIA] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        Files();
        Code();
        Scenes();
        Debug.Log("[MEDIA] failures: " + fails);
        return fails;
    }

    static void Files()
    {
        int clips = 0;
        foreach (string ext in new[] { "*.mp4", "*.webm", "*.mov", "*.m4v" })
            foreach (string f in Directory.GetFiles("Assets", ext, SearchOption.AllDirectories))
                if (!f.Replace('\\', '/').StartsWith("Assets/StreamingAssets/PreviewVideos/")) clips++;
        Check("no video files under Assets outside StreamingAssets/PreviewVideos (" + clips + " found)", clips == 0);
        Check("no StreamingAssets/Video folder", !Directory.Exists("Assets/StreamingAssets/Video"));
        // the preview clips stay inside the budget (docs/preview-videos.md: hard cap 30 MB for all of them)
        long bytes = 0;
        if (Directory.Exists("Assets/StreamingAssets/PreviewVideos"))
            foreach (string f in Directory.GetFiles("Assets/StreamingAssets/PreviewVideos", "*.mp4")) bytes += new FileInfo(f).Length;
        Check("the preview clips total at most 30 MB (" + (bytes / 1048576f).ToString("0.0") + " MB)", bytes <= 30L * 1048576);
    }

    static void Code()
    {
        foreach (string type in new[] { "TitleVideo", "HowToPlayClip", "LoopingClip" })
        {
            bool found = false;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                if (asm.GetType(type) != null) found = true;
            Check("no " + type + " type", !found);
        }
        int users = 0;
        foreach (string f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            if (f.Replace('\\', '/').Contains("/Scripts/Preview/")) continue;   // the preview clips' own player
            string text = File.ReadAllText(f);
            if (text.Contains("VideoPlayer") || text.Contains("UnityEngine.Video"))
            {
                users++;
                Debug.Log("[MEDIA]   video use in " + f);
            }
        }
        Check("no game script plays video outside Scripts/Preview", users == 0);
        Check("the home screen rolls the in-game backdrop (MenuBackdrop)", MenuBackdropSelection.IsMenuScene("startS4"));
    }

    static void Scenes()
    {
        foreach (string scene in new[] { "startS4", "leaderboardS3" })
        {
            EditorSceneLoader.Open(scene, OpenSceneMode.Single);
            bool none = true;
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b != null && b.GetType().Namespace == "UnityEngine.Video") none = false;
            Check(scene + " has no video component", none);
        }
    }
}
