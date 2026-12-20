using UnityEditor.SceneManagement;
using UnityEngine;

// Player attacks that visibly connect to what they affect (branch fx-links-b):
//   UFO "Abduct & Hurl": the beam narrows onto the lifted body, which shakes; with no enemy in reach it takes a rock
//   (then scenery / debris) and hurls that, and the hurled body damages what it hits.
// No line is ever drawn on an enemy or parented to one (no outlines).
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod FxLinksBTest.Run
public static class FxLinksBTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FXB] PASS  " : "[FXB] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();

        AbductNarrowsAndShakes();
        AbductFallsBackToRocks();
        AbductFallsBackToScenery();
        AbductPrefersEnemies();

        AttackPool.StopAll();
        Debug.Log("[FXB] failures: " + fails);
        return fails;
    }

    // ---- fixtures ------------------------------------------------------

    static void FreshScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.aspect = .5625f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        collisionDetection.cloakTimer = 0f;
        collisionDetection.atomCheck = false;
        collisionDetection.lifeCounter = 0;
    }

    static GameObject Hazard(float x, float y, string tag = "Enimey")
    {
        var go = new GameObject("hazard");
        go.tag = tag;
        go.transform.position = new Vector3(x, y, 0f);
        ClearTarget.Ensure(go).SetRadius(.3f);
        return go;
    }

    static ShipPowerController Ship(int id)
    {
        PlayerPrefs.SetInt("spawnShip", id);
        var go = new GameObject("ship" + id, typeof(SpriteRenderer));
        go.transform.position = new Vector3(0f, -3f, 0f);
        var c = go.AddComponent<ShipPowerController>();
        c.SendMessage("Awake");
        c.SendMessage("Start");
        var gun = go.GetComponentInChildren<UltimateGun>();
        if (gun != null) gun.SendMessage("Awake");
        return c;
    }

    static void Teardown(ShipPowerController c)
    {
        if (c == null) return;
        c.SendMessage("OnDestroy");
        if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
        if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
        Object.DestroyImmediate(c.gameObject);
        AttackPool.StopAll();
        EnemyShove.Clear();
        collisionDetection.cloakTimer = 0f;
        collisionDetection.lifeCounter = 0;
    }

    static void Steps(ShipAttackRunner r, float seconds, float dt = .02f)
    {
        for (float t = 0f; t < seconds; t += dt) { r.Step(dt); EnemyShove.Step(dt); }
    }

    static GameObject NearestTo(Vector3 p, params GameObject[] set)
    {
        GameObject best = null;
        float bd = float.MaxValue;
        foreach (var g in set)
        {
            if (g == null) continue;
            float d = ((Vector2)(g.transform.position - p)).sqrMagnitude;
            if (d < bd) { bd = d; best = g; }
        }
        return best;
    }

    static int CountLinks()
    {
        int n = 0;
        foreach (var go in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (go.gameObject.name == "~attackLink") n++;
        return n;
    }

    static void AbductNarrowsAndShakes()
    {
        FreshScene();
        var c = Ship(13);
        // the hold point is 1.5 u above the nose, so a body just above the nose is lifted (one higher up is drawn down to it)
        var grabbed = Hazard(0f, c.Runner.Nose.y + .2f);
        grabbed.AddComponent<BoxCollider2D>();
        c.Runner.Fire();
        Steps(c.Runner, .1f);
        Vector3 early = grabbed.transform.position;
        Steps(c.Runner, .2f);
        Check("the lifted body rises", grabbed != null && grabbed.transform.position.y > early.y);
        var link = LinkNamed();
        Check("a thin tractor core joins the ship to the body", link != null && link.activeInHierarchy && link.transform.localScale.x < .08f);
        var linkSr = link != null ? link.GetComponent<SpriteRenderer>() : null;
        Check("... drawn with the tiled tractor beam art", linkSr != null && linkSr.drawMode == SpriteDrawMode.Tiled && linkSr.sprite != null && linkSr.sprite.texture != null && linkSr.sprite.texture.name == "UFO_tractor_core");
        float w1 = link != null ? link.transform.localScale.x : 0f;
        Steps(c.Runner, .12f);
        float w2 = link != null && grabbed != null ? link.transform.localScale.x : 0f;
        Check("the core narrows as the body is drawn in (" + w1.ToString("0.000") + " -> " + w2.ToString("0.000") + ")", w2 < w1);
        Teardown(c);
        if (grabbed != null) Object.DestroyImmediate(grabbed);
    }

    static GameObject LinkNamed()
    {
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (sr.gameObject.name == "~attackLink") return sr.gameObject;
        return null;
    }

    static void AbductFallsBackToRocks()
    {
        FreshScene();
        var c = Ship(13);
        var rock = Hazard(0f, 0f, "Astr");
        var box = rock.AddComponent<BoxCollider2D>();
        var other = Hazard(1f, 2.5f, "Astr");
        int kills = ShipAttackHits.Kills;
        c.Runner.Fire();
        Steps(c.Runner, .25f);
        Check("with no enemy in reach the beam lifts a rock instead", rock != null && rock.transform.position.y < -.1f && !box.enabled);
        Steps(c.Runner, 2f);
        Check("the hurled rock damages what it hits (kills " + (ShipAttackHits.Kills - kills) + ")", other == null && rock == null && ShipAttackHits.Kills - kills == 2);
        Check("the run is over", c.Runner.ActiveRuns == 0);
        Teardown(c);
        if (other != null) Object.DestroyImmediate(other);
    }

    static void AbductFallsBackToScenery()
    {
        FreshScene();
        var c = Ship(13);
        var debris = Hazard(0f, 0f, "Astr");
        debris.GetComponent<ClearTarget>().Scenery = true;
        var box = debris.AddComponent<BoxCollider2D>();
        c.Runner.Fire();
        Steps(c.Runner, .25f);
        Check("with only backdrop debris around it is lifted", debris != null && debris.transform.position.y < -.1f && !box.enabled);
        Teardown(c);
        if (debris != null) Object.DestroyImmediate(debris);
    }

    static void AbductPrefersEnemies()
    {
        FreshScene();
        var c = Ship(13);
        var nearRock = Hazard(0f, 0f, "Astr");
        var enemy = Hazard(1f, 1.2f);
        enemy.AddComponent<BoxCollider2D>();
        nearRock.AddComponent<BoxCollider2D>();
        c.Runner.Fire();
        Steps(c.Runner, .25f);
        Check("an enemy is grabbed before a nearer rock", enemy.transform.position.y < 1.1f && Mathf.Approximately(nearRock.transform.position.y, 0f));
        Teardown(c);
        if (enemy != null) Object.DestroyImmediate(enemy);
        if (nearRock != null) Object.DestroyImmediate(nearRock);
    }
}
