using UnityEngine;

// Keeps a spawn point above whatever the camera currently shows.
//
// "Enemey_Item_Position" (the shared object enmiesOnBoard/spawnGoodStuff spawn from, in gameS1) sat at a fixed world Y
// tuned for the default orthographicSize of 5. CameraFit grows that size on phones, so the spawn point is recomputed as
// the camera's visible top edge plus a 0.5 margin, keeping the off-screen feel at any camera size.
public class SpawnAboveCamera : MonoBehaviour
{
    [Tooltip("Clearance above the camera's actual visible top edge.")]
    public float margin = 0.5f;

    // Upgrade coins enter from beyond the actual camera edge, including kill-earned drops.
    public static Vector3 PickupEntry(Vector3 at, float halfHeight)
    {
        var cam = CameraFit.Main;
        if (cam != null && cam.orthographic)
            at.y = Mathf.Max(at.y, cam.transform.position.y + cam.orthographicSize + Mathf.Max(.05f, halfHeight) + .15f);
        return at;
    }

    int lastScreenW = -1, lastScreenH = -1;
    // CameraFit may settle the camera's size after this object's own Start /
    // Update in the same frame; follow the size itself, not only the screen.
    float lastCamSize = -1f;

    void Start()
    {
        Reposition();
    }

    void Update()
    {
        var cam = CameraFit.Main;
        if (ScreenInfo.Width != lastScreenW || ScreenInfo.Height != lastScreenH
            || (cam != null && cam.orthographic && !Mathf.Approximately(cam.orthographicSize, lastCamSize)))
            Reposition();
    }

    void Reposition()
    {
        var cam = CameraFit.Main;
        if (cam == null || !cam.orthographic) return;

        lastScreenW = ScreenInfo.Width;
        lastScreenH = ScreenInfo.Height;
        lastCamSize = cam.orthographicSize;

        // Camera y is not assumed to be exactly 0 -- add its own position so
        // this is correct even if a scene's camera is not perfectly centred.
        float visibleTop = cam.transform.position.y + cam.orthographicSize;
        transform.position = new Vector3(transform.position.x, visibleTop + margin, transform.position.z);
    }
}

// Attaches to the shared spawn point whenever gameS1 loads, so
// neither scene needed hand-editing.
public static class SpawnAboveCameraBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
                              UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name != "gameS1") return;

        var go = SceneUtil.FindAny("Enemey_Item_Position");
        if (go == null) return;
        if (go.GetComponent<SpawnAboveCamera>() == null)
            go.AddComponent<SpawnAboveCamera>();
    }
}
