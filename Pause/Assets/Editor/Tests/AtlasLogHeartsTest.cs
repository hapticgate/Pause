using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

// The atlas log's three heart entries (HeartAtlasLog, Atoms tab): Red, Blue and Crystal Hearts exist right after the atoms with the real
// heart art and accurate lore; each is discovered once, the first time a REAL run meets an enemy / elite / boss carrying that layer
// (red from the first heart-carrying enemy, crystal also from an elite); the tutorial, fixtures and developer mode discover nothing;
// they pay like every atom (pending for COLLECT); and the Season 2 reset clears them.
public static class AtlasLogHeartsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CXH] PASS  " : "[CXH] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        EnemyHp.ForceLegacyForTests = true;   // (this suite tests the legacy hearts; the health bars have EnemyHpBarsTest)
        try { Entries(); Discovery(); Guards(); Season2(); }
        finally
        {
            HeartTierRun.ForceTier = -1;
            HeartTierRun.Live = false;
            PlayerPower.Override = -1f;
            startMenu.youAreInTutorial = false;
            EliteSystem.PlayerOverride = null;
            EliteSystem.Clear();
            BossEncounter.ResetRun();
            BossRails.Reset();
            PlayField.Reset();
            Time.timeScale = 1f;
            DeveloperUnlocks.SetEnabled(false);
        }
        Debug.Log("[CXH] failures: " + fails);
        return fails;
    }

    static void FreshAtlasLog()
    {
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
        PlayerPrefs.DeleteKey(AtlasLog.NewKey);
        PlayerPrefs.DeleteKey(AtlasLog.PaidKey);
        AtlasLog.Reload();
    }

    static void Scene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.orthographic = true; cam.orthographicSize = 5f; cam.aspect = .5625f;
        cam.transform.position = new Vector3(0, 0, -10);
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        Time.timeScale = 1f;
        RunScore.EndRun(RunScore.RunId); RunScore.BeginRun(true, true);
        var pilot = new GameObject("~HeartPilot").transform;
        pilot.position = new Vector3(0f, -2.5f, 0f);
        EliteSystem.PlayerOverride = pilot;
    }

    static bool Seen(string id) { return ("," + PlayerPrefs.GetString(AtlasLog.PrefsKey, "") + ",").Contains("," + id + ","); }

    static GameObject Enemy(int tier)
    {
        HeartTierRun.ForceTier = tier;
        var go = EnemyFactory.Create(EnemyRoster.One(0, EnemyRole.Fighter), Vector3.up * 2f, Quaternion.identity, 1f, true);
        HeartTierRun.ForceTier = -1;
        return go;
    }

    static void Entries()
    {
        FreshAtlasLog();
        var list = AtlasLog.Entries.ToList();
        int drone = list.FindIndex(e => e.id == "boss_drone");
        string[] names = { "Red Hearts", "Blue Hearts", "Crystal Hearts" };
        for (int l = 0; l < 3; l++)
        {
            var e = AtlasLog.Find(HeartAtlasLog.Ids[l]);
            Check(names[l] + ": an Atoms entry, listed as ??? before discovery (not hidden like a boss)",
                  e != null && e.name == names[l] && e.category == AtlasLogCategory.Atoms && !e.secret && AtlasLog.IsListed(e) &&
                  !AtlasLog.IsDiscovered(e) && AtlasLog.DisplayName(e) == AtlasLog.LockedName);
            Check(names[l] + ": sits right after the atoms, in red / blue / crystal order", list.IndexOf(e) == drone + 1 + l);
            Check(names[l] + ": the card is the real heart pip art", e != null && e.Sprite != null && e.Sprite == HeartArt.Full(l));
            var a = AtlasLogAnimations.For(e);
            Check(names[l] + ": the card loops the heart's idle flipbook", a != null && a.HasArt && a.idle.Length == HeartArt.Frames && a.idle[0] == HeartArt.Idle(l)[0]);
            Check(names[l] + ": a short bullet list", e != null && AtlasLogCatalogue.IsBulleted(e) && e.lore.Split('\n').Length <= 6 && e.lore.Length < 700);
            Check(names[l] + ": the break order and the overflow", e != null && e.lore.Contains("crystal breaks first, then blue, then red") &&
                  e.lore.Contains("red hearts are gone") && e.lore.Contains("leftover damage"));
            Check(names[l] + ": pays like an atom, collected in the Atlas Log", AtlasLogPayout.For(e) == AtlasLogPayout.Atom);
        }
        string blue = AtlasLog.Find(HeartAtlasLog.Ids[1]).lore, crystal = AtlasLog.Find(HeartAtlasLog.Ids[2]).lore;
        Check("blue lore ties toughness to drones, shot atoms and upgrades, with the real growth",
              blue.Contains("drone") && blue.Contains("shot atoms") && blue.Contains("upgrades") &&
              blue.Contains(Mathf.RoundToInt((HeartTierTuning.GEnemy - 1f) * 100f) + "% tougher"));
        Check("crystal lore: one pip can stand for several hearts, and the real caps", crystal.Contains("several hearts") &&
              crystal.Contains("12x") && crystal.Contains("3x") && crystal.Contains("2.5x"));
        Check("ids are not taken by any prefab matcher", HeartAtlasLog.Ids.All(id => AtlasLog.IdForName(id) == null || AtlasLog.IdForName(id) == id));
    }

    static void Discovery()
    {
        FreshAtlasLog();
        Scene();
        int[] hits = new int[3];
        System.Action<AtlasLogEntry> count = e => { int l = e == null ? -1 : HeartAtlasLog.LayerOf(e.id); if (l >= 0) hits[l]++; };
        AtlasLog.Discovered += count;
        try
        {
            HeartTierRun.Live = true;
            var plain = Enemy(0);
            Check("the first heart-carrying enemy discovers Red Hearts only", plain != null && Seen(HeartAtlasLog.Ids[0]) && !Seen(HeartAtlasLog.Ids[1]) && !Seen(HeartAtlasLog.Ids[2]) && hits[0] == 1);
            Check("... and it is NEW, waiting for COLLECT like an atom", AtlasLog.IsNew(HeartAtlasLog.Ids[0]) && AtlasLog.IsRewardPending(HeartAtlasLog.Ids[0]));
            Enemy(0); Enemy(1);
            Check("a blue enemy discovers Blue Hearts; red does not fire again", Seen(HeartAtlasLog.Ids[1]) && !Seen(HeartAtlasLog.Ids[2]) && hits[0] == 1 && hits[1] == 1);
            Enemy(1);
            Check("a second blue enemy fires nothing", hits[1] == 1 && hits[2] == 0);

            // an elite with crystal (a fresh atlas log, so the elite is the first meeting)
            FreshAtlasLog();
            hits[0] = hits[1] = hits[2] = 0;
            HeartTierRun.ForceTier = 2;
            var elite = EliteShip.CreateInPlay(BaseEliteDefs.LegacyInterceptor(), new Vector2(0f, 2f));
            HeartTierRun.ForceTier = -1;
            Check("an elite with crystal hearts discovers all three layers at once, each once",
                  elite != null && elite.Shell.crystalMax > 0 && hits[0] == 1 && hits[1] == 1 && hits[2] == 1 && HeartAtlasLog.Ids.All(Seen));
            HeartTierRun.ForceTier = 2;
            EliteShip.CreateInPlay(BaseEliteDefs.LegacyInterceptor(), new Vector2(1f, 2f));
            Enemy(2);
            HeartTierRun.ForceTier = -1;
            Check("more crystal elites and enemies fire nothing again", hits[0] == 1 && hits[1] == 1 && hits[2] == 1);

            // a boss: discovered when it enters (its intro), with the layers its shell carries
            FreshAtlasLog();
            hits[0] = hits[1] = hits[2] = 0;
            BossEncounter.ResetRun(); BossRails.Reset(); PlayField.Reset();
            score.pauseCounter = 0;
            moveBackGround.speed = .37f;
            PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
            HeartTierRun.ForceTier = 1;
            BossEncounter.Begin(0, null);
            HeartTierRun.ForceTier = -1;
            var boss = BossEncounter.Instance;
            Check("a boss's hearts are not counted before it enters", boss != null && hits[0] == 0);
            if (boss != null) boss.Step(.1f, 1f);
            Check("a boss entering with blue hearts discovers red and blue, not crystal",
                  boss != null && boss.Shell.blueMax > 0 && hits[0] == 1 && hits[1] == 1 && hits[2] == 0 && !Seen(HeartAtlasLog.Ids[2]));
            BossEncounter.ResetRun();
        }
        finally
        {
            AtlasLog.Discovered -= count;
            HeartTierRun.ForceTier = -1;
            EliteSystem.Clear();
        }
    }

    static void Guards()
    {
        // outside a real run (menus, editor fixtures): nothing
        FreshAtlasLog();
        Scene();
        HeartTierRun.Live = false;
        Enemy(2);
        Check("outside a real run (fixtures, menus) no heart entry is discovered", !HeartAtlasLog.Ids.Any(Seen));

        // the tutorial: BeginRun keeps Live off, and Meet refuses on its own too
        startMenu.youAreInTutorial = true;
        HeartTierRun.BeginRun();
        Check("the tutorial never makes a run live", !HeartTierRun.Live);
        HeartTierRun.Live = true;   // even if something left it on
        HeartAtlasLog.Meet(HeartShell.FromTotal(3, 12));
        Check("the tutorial discovers no heart entry", !HeartAtlasLog.Ids.Any(Seen));
        startMenu.youAreInTutorial = false;

        // developer mode: shown as discovered, but nothing is recorded (like every entry)
        DeveloperUnlocks.SetEnabled(true);
        AtlasLog.Reload();
        HeartTierRun.Live = true;
        HeartAtlasLog.Meet(HeartShell.FromTotal(3, 12));
        Check("developer mode records no heart discovery", !HeartAtlasLog.Ids.Any(Seen));
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        AtlasLog.Reload();
        HeartTierRun.Live = false;
    }

    static void Season2()
    {
        FreshAtlasLog();
        HeartTierRun.Live = true;
        HeartAtlasLog.Meet(HeartShell.FromTotal(3, 12));
        HeartTierRun.Live = false;
        Check("(setup) all three heart entries discovered", HeartAtlasLog.Ids.All(Seen));
        var s = ProgressSnapshot.Capture(1000);
        Check("the cloud snapshot carries them", HeartAtlasLog.Ids.All(id => s.codexSeen.Contains(id)));
        Season2Migration.ResetToStock(s);
        Check("the Season 2 reset clears them from the snapshot", !HeartAtlasLog.Ids.Any(id => s.codexSeen.Contains(id) || s.codexNew.Contains(id)));
        s.Apply();
        Season2Migration.WipeLocalAtlasLog();
        AtlasLog.Reload();
        Check("... and once applied they show as ??? again", HeartAtlasLog.Ids.All(id => !AtlasLog.IsDiscovered(id) && AtlasLog.IsListed(AtlasLog.Find(id))));
    }
}
