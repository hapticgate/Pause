using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using System.Reflection;

// Covers a batch of six user-reported bugs from 2026-09-07:
//   1. replay/hamburger menu buttons showed whenever pauses ran out, not
//      only on death.
//   2. (the old tutorial level's continue button: retired with it.)
//   3. fixed-Y spawn points let enemies/pickups appear inside the visible
//      area on tall phones where CameraFit grows the camera.
//   4. (the old tutorial ship's engine flame: retired with it.)
//   5. star-dust clusters spawned in a single vertical line (one shared x).
//   6. each planet ran 8 minutes; now 3 (was 5 for a while).
public static class BugBatch0907Test
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BB] PASS  " : "[BB] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();

        ReplayMenuButtonsAreDeathOnly();
        SpawnPointTracksCamera();
        StarClustersSpreadHorizontally();
        WorldLengthIsTwoMinutes();

        Debug.Log("[BB] failures: " + fails);
        return fails;
    }

    // ---- 1: replay/menu buttons ----------------------------------------

    static void ReplayMenuButtonsAreDeathOnly()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);

        // moveBackground() (called from Update) expects a Renderer to scroll,
        // same as the real starfield object it normally runs on.
        var go = new GameObject("~MoveStarsTest", typeof(SpriteRenderer));
        var comp = go.AddComponent<moveStarsBackground>();
        comp.SendMessage("Start");

        // replyB/mainMenuB are public fields on moveStarsBackground.
        var reply = comp.replyB;
        var menu = comp.mainMenuB;

        Check("moveStarsBackground finds the replay button", reply != null);
        Check("moveStarsBackground finds the main-menu button", menu != null);

        if (reply != null && menu != null)
        {
            buttonClicks.playerDied = false;
            score.pauseCounter = 0; // out of pauses, but alive
            comp.SendMessage("Update");
            Check("out of pauses but alive: replay stays hidden", !reply.gameObject.activeSelf);
            Check("out of pauses but alive: menu stays hidden", !menu.gameObject.activeSelf);

            buttonClicks.playerDied = true;
            comp.SendMessage("Update");
            Check("actually dead: template replay stays hidden for the overlay copy", !reply.gameObject.activeSelf);
            Check("actually dead: template menu stays hidden for the overlay copy", !menu.gameObject.activeSelf);

            buttonClicks.playerDied = false;
            score.pauseCounter = 3;
            comp.SendMessage("Update");
            Check("alive with pauses left: replay stays hidden", !reply.gameObject.activeSelf);
            Check("alive with pauses left: menu stays hidden", !menu.gameObject.activeSelf);
        }

        buttonClicks.playerDied = false;
        Object.DestroyImmediate(go);
    }

    // ---- 3: spawn point tracks the camera --------------------------------

    static void SpawnPointTracksCamera()
    {
        foreach (var scenePath in new[] { "Assets/Scenes/gameS1.unity" })
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string scene = "gameS1";

            var spawnGo = SceneUtil.FindAny("Enemey_Item_Position");
            Check(scene + ": spawn point exists", spawnGo != null);
            if (spawnGo == null) continue;

            var comp = spawnGo.GetComponent<SpawnAboveCamera>();
            if (comp == null) comp = spawnGo.AddComponent<SpawnAboveCamera>();

            var cam = Camera.main;
            Check(scene + ": scene has a main camera", cam != null);
            if (cam == null) continue;

            float baseline = cam.orthographicSize;
            cam.orthographicSize = baseline; // default aspect
            comp.SendMessage("Reposition");
            float yAtDefault = spawnGo.transform.position.y;

            // Simulate CameraFit growing the camera for a tall phone.
            cam.orthographicSize = 6.65f;
            comp.SendMessage("Reposition");
            float yAtTallPhone = spawnGo.transform.position.y;

            Check(scene + ": spawn point stays above the camera's visible top edge",
                  yAtTallPhone >= cam.transform.position.y + cam.orthographicSize);
            Check(scene + ": spawn point actually moved for the larger camera size",
                  yAtTallPhone > yAtDefault);

            cam.orthographicSize = baseline;
        }
    }

    // ---- 5: star clusters spread horizontally ----------------------------

    static void StarClustersSpreadHorizontally()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);

        var spawnerGo = new GameObject("~SpawnGoodStuffTest");
        var comp = spawnerGo.AddComponent<spawnGoodStuff>();
        comp.smStar = new GameObject("~smStarPrefab");
        comp.midStar = new GameObject("~midStarPrefab");
        comp.Atom = new GameObject("~atomPrefab");
        comp.redAtom = new GameObject("~redAtomPrefab");

        var method = typeof(spawnGoodStuff).GetMethod("spawnSmStar", BindingFlags.NonPublic | BindingFlags.Instance);
        var vPos = new Vector3(0.4f, 0f, 0f);

        float minX = float.MaxValue, maxX = float.MinValue;
        for (int i = 0; i < 12; i++)
            method.Invoke(comp, new object[] { i, vPos });

        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("~smStarPrefab")) continue;
            minX = Mathf.Min(minX, t.position.x);
            maxX = Mathf.Max(maxX, t.position.x);
        }

        Check("a spawned cluster of stars is not all at the same x (was: shared vPos.x)",
              maxX - minX > 0.05f);

        Object.DestroyImmediate(comp.midStar);
        Object.DestroyImmediate(comp.Atom);
        Object.DestroyImmediate(comp.redAtom);
        // Covers both the original template and every Instantiate()'d "(Clone)".
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("~smStarPrefab"))
                Object.DestroyImmediate(t.gameObject);
        Object.DestroyImmediate(spawnerGo);
    }

    // ---- 6: level length ---------------------------------------------------

    static void WorldLengthIsTwoMinutes()
    {
        var go = new GameObject("~WorldManagerTest");
        var wm = go.AddComponent<WorldManager>();
        Check("a planet runs 190s at the baseline pace (3 minutes, 20 s less on 2026-11-28, then 30 s more: user 2026-12-13)",
              Mathf.Approximately(WorldManager.BaselineWorldSeconds, 190f) && Mathf.Approximately(wm.WorldLength, 190f));
        Object.DestroyImmediate(go);
    }
}
