using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Writes the boot scene (Assets/Scenes/bootS0.unity: one black camera and the
// BootScene component) and puts it first in the build, before the home screen.
//
//   scripts/unity-batch.sh -executeMethod BootSceneBuilder.Build
//
// Only needed again if the scene is lost or the camera set-up changes.
public static class BootSceneBuilder
{
    public const string Path = "Assets/Scenes/bootS0.unity";

    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();
        new GameObject("Boot").AddComponent<BootScene>();
        EditorSceneManager.SaveScene(scene, Path);

        var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(Path, true) };
        foreach (var s in EditorBuildSettings.scenes)
            if (s.path != Path && System.IO.File.Exists(s.path)) scenes.Add(s);
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[BOOT] wrote " + Path + "; build scenes: " + scenes.Count);
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
