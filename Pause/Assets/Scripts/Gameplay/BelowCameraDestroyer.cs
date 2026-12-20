using UnityEngine;
using UnityEngine.SceneManagement;

// Keeps gameS1's "Destroyer" (the trigger strip that removes whatever scrolls
// off the bottom, destoryAnything) below whatever the camera currently shows.
//
// CameraFit grows the view on tall phones (bottom edge ~-7.6 on 9:24), so it sits Clearance below CameraFit.ViewBottom
// on every screen (-8 on the authored view), which also keeps a chaser spawned just under the view
// (enmiesOnBoard.TrySpawnChaser, up to ViewBottom - 2) clear of it.
public class BelowCameraDestroyer : MonoBehaviour
{
    public const float Clearance = 3f;

    int lastScreenW = -1, lastScreenH = -1;
    // CameraFit may settle the camera's size after this object's own Start /
    // Update in the same frame; follow the view's edge, not only the screen.
    float lastViewBottom = float.NaN;

    void Start()
    {
        Reposition();
    }

    void Update()
    {
        if (ScreenInfo.Width != lastScreenW || ScreenInfo.Height != lastScreenH
            || !Mathf.Approximately(CameraFit.ViewBottom, lastViewBottom))
            Reposition();
    }

    public void Reposition()
    {
        lastScreenW = ScreenInfo.Width;
        lastScreenH = ScreenInfo.Height;
        lastViewBottom = CameraFit.ViewBottom;
        var p = transform.position;
        transform.position = new Vector3(p.x, CameraFit.ViewBottom - Clearance, p.z);
    }
}

// Attaches to gameS1's Destroyer when the scene loads (no scene edit needed).
public static class BelowCameraDestroyerBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;
        var go = SceneUtil.FindAny("Destroyer");
        if (go == null || go.GetComponent<BelowCameraDestroyer>() != null) return;
        go.AddComponent<BelowCameraDestroyer>();
    }
}
