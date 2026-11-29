using UnityEditor.SceneManagement;
using UnityEngine;

// Shared fixtures for the themed-hazard suites (AttackHazardTest, AttackFairnessTest) and the
// AttackHazardPreview tool: a clean scene with a camera and a pilot stand-in, the world's clock
// stepped by hand.
public static class AttackTestKit
{
    public const float Dt = 1f / 60f;
    public static Transform Pilot;
    public static Camera Cam;

    // An empty scene, the hostile systems reset, a still board, a camera (view +-5), a pilot at (0, -3).
    public static void Fresh()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EliteSystem.Clear();
        ShotSkins.ResetForTests();
        AttackArt.Clear();
        AttackHazardArt.Forget();
        AttackPools.Forget();
        AttackHazard.ForgetAll();
        AttackPreview.ResetCounters();
        HostileShots.ResetCounters();
        BossEncounter.ResetRun();
        BossRails.Reset();
        FriendlyFire.ClearPending();
        FriendlyFire.ResetCounters();
        FriendlyFire.ResetHostileCounters();
        FriendlyFire.HostileFireEnabled = true;
        FriendlyFire.OnSceneLoaded("gameS1");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = 0f;
        Time.timeScale = 1f;
        PlayerInvuln.Reset();
        ShotOutline.Bold = false;
        EnemyThreat.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        Cam = camGo.GetComponent<Camera>();
        Cam.orthographic = true;
        Cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        Pilot = new GameObject("~Pilot").transform;
        Pilot.position = new Vector3(0f, -3f, 0f);
        EliteSystem.PlayerOverride = Pilot;
        Random.InitState(1357);
    }

    public static void Cleanup()
    {
        EliteSystem.Clear();
        EliteSystem.PlayerOverride = null;
        ShotSkins.ResetForTests();
        AttackArt.Clear();
        AttackHazardArt.Forget();
        AttackPools.Forget();
        AttackPreview.EndAll();
        ShotOutline.Bold = null;
        HostileShots.ResetCounters();
        buttonClicks.playerDied = false;
        moveBackGround.speed = 0f;
        EnemyBehaviours.ClearOverrides();
        EnemyThreat.Reset();
        EnemyThreat.ForceShooting = false;
    }

    // Steps the hostile world (shots, pooled hazards) `seconds` of running frames.
    public static void Advance(float seconds)
    {
        int n = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < n; i++) EliteSystem.Step(Dt);
    }

    // Steps frame by frame until `done` or `limit` seconds; returns the seconds stepped.
    public static float AdvanceUntil(System.Func<bool> done, float limit)
    {
        int n = Mathf.RoundToInt(limit / Dt);
        for (int i = 0; i < n; i++)
        {
            if (done()) return i * Dt;
            EliteSystem.Step(Dt);
        }
        return limit;
    }

    // What a whip shows right now, as world extents: every enabled piece (links, tip, root bud, their rims, the arc's dashes) and
    // its tell's dots, each cut by the whip's lane mask where it is masked (a masked renderer draws only inside a mask whose
    // range holds its order). Widens maxAbsX / minY / maxY; counts pieces shown that the mask does not cut.
    public static void LashShown(AttackLash l, ref float maxAbsX, ref float minY, ref float maxY, ref int unmasked)
    {
        if (l == null || l.State == AttackHazard.Phase.Off) return;
        var m = l.LaneMask;
        bool on = m != null && m.enabled && m.gameObject.activeInHierarchy && m.sprite != null;
        Bounds clip = on ? m.bounds : default;
        foreach (var sr in l.GetComponentsInChildren<SpriteRenderer>(false)) Shown(sr, m, on, clip, ref maxAbsX, ref minY, ref maxY, ref unmasked);
        var pv = l.Preview;
        if (pv != null && pv.Active)
            for (int i = 0; i < pv.DotCount; i++) Shown(pv.DotAt(i), m, on, clip, ref maxAbsX, ref minY, ref maxY, ref unmasked);
    }

    static void Shown(SpriteRenderer sr, SpriteMask m, bool on, Bounds clip, ref float maxAbsX, ref float minY, ref float maxY, ref int unmasked)
    {
        if (sr == null || !sr.enabled || sr.sprite == null || !sr.gameObject.activeInHierarchy) return;
        Bounds b = sr.bounds;
        float x0 = b.min.x, x1 = b.max.x, y0 = b.min.y, y1 = b.max.y;
        bool cut = on && sr.maskInteraction == SpriteMaskInteraction.VisibleInsideMask &&
                   sr.sortingOrder > m.backSortingOrder && sr.sortingOrder <= m.frontSortingOrder;
        if (cut)
        {
            x0 = Mathf.Max(x0, clip.min.x); x1 = Mathf.Min(x1, clip.max.x);
            y0 = Mathf.Max(y0, clip.min.y); y1 = Mathf.Min(y1, clip.max.y);
            if (x0 > x1 || y0 > y1) return;   // (wholly behind a rail or off the view: nothing shows)
        }
        else unmasked++;
        maxAbsX = Mathf.Max(maxAbsX, Mathf.Max(Mathf.Abs(x0), Mathf.Abs(x1)));
        minY = Mathf.Min(minY, y0);
        maxY = Mathf.Max(maxY, y1);
    }
}
