using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// EARLY HELP for the healing atom (HealAtomSpawner): in the run's first two worlds a pilot who has lost a heart gets a green atom within
// ~20-30 s of the loss (~12-18 s on the last heart), then every ~35-55 s while still damaged, up to 4 a world; a full-health pilot gets nothing
// extra; from the third world on everything is as before (first chance 60 s, 2 a world).
//   Unity -batchmode -quit -projectPath Pause -executeMethod HealEarlyHelpTest.Run
public static class HealEarlyHelpTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[HEALEARLY] PASS  " : "[HEALEARLY] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = .25f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try { Cases(); }
        finally { TouchInput.PressedOverride = null; BossEncounter.ResetRun(); collisionDetection.lifeCounter = 0; }
        Debug.Log("[HEALEARLY] failures: " + fails);
        return fails;
    }

    // Steps a fresh spawner: returns (seconds of the first atom, atoms in total) over `seconds`.
    static void Fly(int lost, int worldsThisRun, float seconds, out float first, out int total, int seed = 5)
    {
        BossEncounter.ResetRun();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        TouchInput.PressedOverride = () => true;
        collisionDetection.lifeCounter = lost;
        AtomSpacing.Reset();
        Random.InitState(seed);
        var spawner = new GameObject("~HealEarly").AddComponent<HealAtomSpawner>();
        typeof(HealAtomSpawner).GetMethod("Start", Inst).Invoke(spawner, null);
        spawner.WorldsThisRun = worldsThisRun;
        var spawned = typeof(HealAtomSpawner).GetField("spawnedThisWorld", Inst);
        first = -1f; total = 0;
        for (float t = Dt; t <= seconds; t += Dt)
        {
            AtomSpacing.Tick(Dt);
            spawner.Step(Dt);
            int n = (int)spawned.GetValue(spawner);
            if (n > total && first < 0f) first = t;
            total = n;
        }
        foreach (var o in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (o != null && o.parent == null) Object.DestroyImmediate(o.gameObject);
    }

    static void Cases()
    {
        float first; int total;
        int max = ShipLives.RunMax;
        Fly(1, 1, 400f, out first, out total);
        Check("world 1, one heart lost: the first green atom comes after the loss within 30 s (" + first.ToString("F1") + " s)", first > 0f && first <= HealAtomSpawner.NeedFirstSeconds.y + Dt);
        Check("... and up to " + HealAtomSpawner.NeedMaxPerWorld + " in the world (" + total + ")", total == HealAtomSpawner.NeedMaxPerWorld);
        Fly(1, 2, 400f, out first, out total, 9);
        Check("the second world is early help too (" + total + " atoms, first " + first.ToString("F1") + " s)", total == HealAtomSpawner.NeedMaxPerWorld && first <= 30f + Dt);

        if (max >= 2)
        {
            Fly(max - 1, 1, 60f, out first, out total, 7);
            Check("on the last heart it is sooner: within " + HealAtomSpawner.NeedLastHeartSeconds.y + " s (" + first.ToString("F1") + " s)", first > 0f && first <= HealAtomSpawner.NeedLastHeartSeconds.y + Dt);
        }

        Fly(0, 1, 400f, out first, out total, 5);
        Check("full health in world 1: nothing extra, the old rule (" + total + " in 400 s of an undamaged pilot: the old two a world at most)", total <= 2);
        Fly(0, 1, 59f, out first, out total, 5);
        Check("... no atom before 60 s at full health (" + total + ")", total == 0);

        Fly(1, HealAtomSpawner.EarlyHelpWorlds + 1, 30f, out first, out total, 5);
        Check("world 3 behaves as before: no atom in the first 30 s of a damaged pilot (" + total + ")", total == 0);
        Fly(1, HealAtomSpawner.EarlyHelpWorlds + 3, 700f, out first, out total, 5);
        Check("... and never more than the old two a world (" + total + ")", total <= 2);
    }
}
