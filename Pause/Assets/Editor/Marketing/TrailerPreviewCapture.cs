using System;
using UnityEditor;
using UnityEngine;

// Headless trailer capture (Season 3 + Spire marketing video): the real game flown by the marketing autopilot, every shot recorded to an
// H.264 mp4 by TrailerRecorder at 60 fps and TRAILER_W x TRAILER_H (default 1080 x 1920; 1920 x 1080 works the same). Editor only.
// Run it through scripts/trailer-capture.sh, which makes the disposable project copy (its own product name, so the developer-unlock
// PlayerPrefs never touch the editor's save) and runs Unity through the one-at-a-time queue (scripts/unity-batch.sh).
//
//   TRAILER_SHOTS="planetfall:16,fly:15,elite:carillon:20,boss:30" scripts/trailer-capture.sh
//
// The shot kinds and the other TRAILER_* options are described in Assets/Marketing/MarketingRunner.Trailer.cs.
// Exit code: 0 only when every clip was encoded whole; 2 for a bad request or a run outside the isolated project.
[InitializeOnLoad]
public static class TrailerPreviewCapture
{
    public const string IsolatedProduct = "Pause-trailer";
    const string ActiveKey = "trailer.active", FailKey = "trailer.exit";

    static TrailerPreviewCapture()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    public static void Run()
    {
        Debug.Log("[TRAILER] start (batch " + Application.isBatchMode + ")");
        if (!PlayerSettings.productName.StartsWith(IsolatedProduct))
        { Debug.LogError("[TRAILER] refusing to run outside the isolated capture project (product '" + PlayerSettings.productName + "'): use scripts/trailer-capture.sh"); EditorApplication.Exit(2); return; }
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MC_OUT")))
        { Debug.LogError("[TRAILER] MC_OUT (the output folder) is not set"); EditorApplication.Exit(2); return; }
        Environment.SetEnvironmentVariable("MC_TRAILER", "1");
        SessionState.SetInt(FailKey, 1);
        SessionState.SetBool(ActiveKey, true);
        EditorApplication.CallbackFunction once = null;
        once = () => { EditorApplication.update -= once; EditorApplication.isPlaying = true; };
        EditorApplication.update += once;
    }

    static int EnvInt(string key, int fallback)
    {
        int v;
        return int.TryParse(Environment.GetEnvironmentVariable(key), out v) && v > 0 ? v : fallback;
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            int w = EnvInt("TRAILER_W", 1080), h = EnvInt("TRAILER_H", 1920);
            var go = new GameObject("~MarketingRunner") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            TrailerRecorder.Install(go, w, h, Environment.GetEnvironmentVariable("TRAILER_HUD") == "1");
            UnityEditor.EditorUtility.audioMasterMute = true;
            go.AddComponent<MarketingRunner>().Begin(new MarketingJob { w = w, h = h, video = true, shotDir = "shots" });
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            var r = TrailerRecorder.Instance;
            SessionState.SetInt(FailKey, r != null && r.Failures == 0 ? 0 : 1);
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(ActiveKey, false);
            int code = SessionState.GetInt(FailKey, 1);
            Debug.Log("[TRAILER] DONE, exit " + code);
            EditorApplication.Exit(code);
        }
    }
}
