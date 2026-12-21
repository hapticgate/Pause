using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Headless ship preview clips (the in-game training videos): every ship's ultimate at stock and fully upgraded, and its secret
// power, as H.264 master clips (ShipPreviewRunner). Run through scripts/ship-preview-capture.sh, which also makes the GIFs and
// the mobile MP4s. Batch mode WITH graphics (the frames are rendered; no -nographics), one Unity job at a time.
//
//   scripts/ship-preview-capture.sh                        (all ships; the wrapper makes the isolated project and sets the paths)
//   SHIPPREVIEW_SHIPS=14 scripts/ship-preview-capture.sh   (one or more ids, comma separated)
//   SHIPPREVIEW_KINDS=stock,full,power   which clips; SHIPPREVIEW_OUT=<dir> (masters; absolute, the wrapper defaults it under the checkout)
//   SHIPPREVIEW_SKIP_EXISTING=1          keep the masters that are already complete (frame count checked)
// Exit code: 0 only when every requested clip was recorded whole and its ultimate / power fired; 2 for bad input.
[InitializeOnLoad]
public static class ShipPreviewCapture
{
    const string ActiveKey = "shipPreview.active";

    static ShipPreviewCapture()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    public static void CaptureAll()
    {
        Environment.SetEnvironmentVariable("SHIPPREVIEW_SHIPS", null);
        Start();
    }

    // SHIPPREVIEW_SHIPS picks the ships (ids)
    public static void CaptureShip() { Start(); }

    // the roster clips (drones, modules, evolutions, fusions): SHIPPREVIEW_ROSTER=drones,modules,evolutions,fusions,baseline
    // (ShipPreviewRunner.Roster.cs); scripts/ship-preview-capture.sh with SHIPPREVIEW_METHOD=CaptureRoster, then scripts/preview-clips-encode.py
    public static void CaptureRoster() { Start(); }

    static void Start()
    {
        Debug.Log("[SHIPPREVIEW] start (batch " + Application.isBatchMode + ")");
        // validated before Play mode: a bad request exits nonzero at once instead of holding the batch queue
        List<int> ids; List<string> kinds; string outDir, err;
        if (!ShipPreviewRunner.ParseJobs(out ids, out kinds, out outDir, out err)) { Debug.LogError("[SHIPPREVIEW] " + err); EditorApplication.Exit(2); return; }
        // the capture writes PlayerPrefs (ownership, colourways, developer flags): only ever in the disposable profile that
        // scripts/ship-preview-capture.sh makes (its own product name, so its own prefs domain), never the editor's save
        if (!PlayerSettings.productName.StartsWith(ShipPreviewRunner.IsolatedProduct))
        { Debug.LogError("[SHIPPREVIEW] refusing to run outside the isolated capture project (product '" + PlayerSettings.productName + "'): use scripts/ship-preview-capture.sh"); EditorApplication.Exit(2); return; }
        SessionState.SetInt(ShipPreviewRunner.FailKey, 1);
        SessionState.SetBool(ActiveKey, true);
        EditorApplication.CallbackFunction once = null;
        once = () => { EditorApplication.update -= once; EditorApplication.isPlaying = true; };
        EditorApplication.update += once;
    }


    // Writes the review manifest's game-side facts (names, in-game card text, upgrade steps) to $SHIPPREVIEW_OUT/ship-info.json.
    //   UNITY_BATCH_NO_QUIT=0 scripts/unity-batch.sh -executeMethod ShipPreviewCapture.DumpInfo
    public static void DumpInfo()
    {
        string dir = Environment.GetEnvironmentVariable("SHIPPREVIEW_OUT");
        if (string.IsNullOrEmpty(dir) || !System.IO.Path.IsPathRooted(dir)) { Debug.LogError("[SHIPPREVIEW] SHIPPREVIEW_OUT must be an absolute path"); EditorApplication.Exit(2); return; }
        System.IO.Directory.CreateDirectory(dir);
        var sb = new System.Text.StringBuilder("[\n");
        bool first = true;
        foreach (int id in ShipId.All)
        {
            var l = ShipLoadoutTable.For(id);
            var steps = new System.Text.StringBuilder();
            for (int lv = 1; lv <= ShipWeaponUpgrades.MaxLevel; lv++)
                steps.Append(lv > 1 ? "," : "").Append(J(ShipWeaponUpgrades.StepText(id, lv)));
            sb.Append(first ? "" : ",\n").Append("{\"ship_id\":").Append(id)
              .Append(",\"ship_name\":").Append(J(ShipId.NameOf(id)))
              .Append(",\"key\":").Append(J(ShipId.KeyOf(id)))
              .Append(",\"ultimate_name\":").Append(J(l.attackName))
              .Append(",\"ultimate_desc\":").Append(J(l.attackLine))
              .Append(",\"power_name\":").Append(J(l.powerName))
              .Append(",\"power_desc\":").Append(J(l.powerLine))
              .Append(",\"power_trigger\":").Append(J(ShipLoadoutTable.TriggerLine(l)))
              .Append(",\"upgrade_steps\":[").Append(steps).Append("]}");
            first = false;
        }
        sb.Append("\n]\n");
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "ship-info.json"), sb.ToString());
        Debug.Log("[SHIPPREVIEW] ship-info.json written");
        EditorApplication.Exit(0);
    }

    static string J(string s)
    {
        if (s == null) return "null";
        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\"";
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            var go = new GameObject("~ShipPreviewRunner") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<ShipPreviewRunner>().Begin();
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(ActiveKey, false);
            int code = SessionState.GetInt(ShipPreviewRunner.FailKey, 1);
            Debug.Log("[SHIPPREVIEW] DONE, exit " + code);
            EditorApplication.Exit(code);
        }
    }
}
