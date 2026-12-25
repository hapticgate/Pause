using UnityEditor.SceneManagement;
using UnityEngine;

// RANDOM UPGRADES (docs/dust-levelup.md): who gets it and for how long, the one-time message, the cloud merge, and that
// with it on no level-up, chest, evolution or fusion ever stops the flight.
public static class RandomUpgradesTest
{
    static int fails;
    static float clock;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[RANDOMUP] PASS  " : "[RANDOMUP] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Handover();
            Message();
            Cloud();
            InFlight();
        }
        finally
        {
            if (UpgradeChoicePopup.Current != null) UpgradeChoicePopup.Current.Close(false);
            DronePicks.ResolveClock = null;
            DronePicks.BeginRun();
            DroneChestPickup.ClearLive();
            PlayTime.ResetPending();
        }
        Debug.Log("[RANDOMUP] failures: " + fails);
        return fails;
    }

    static void Fresh(float played = 0f)
    {
        PlayTime.ResetPending();
        PlayerPrefs.DeleteKey(RandomUpgrades.ChoiceKey);
        PlayerPrefs.DeleteKey(RandomUpgrades.StageKey);
        PlayerPrefs.SetFloat(PlayTime.Key, played);
    }

    static void Handover()
    {
        Fresh();
        Check("a new pilot starts with random upgrades on, nothing chosen, nothing owed",
              RandomUpgrades.Default && RandomUpgrades.Enabled && !RandomUpgrades.Chosen && !RandomUpgrades.NoticeDue && RandomUpgrades.Stage == RandomUpgrades.StageRandom);
        Fresh(RandomUpgrades.CardsAfterPlaySeconds - 1f);
        RandomUpgrades.OnRunEnd();
        Check("a run ending at 14:59 changes nothing", RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);
        PlayTime.Add(.5f); PlayTime.Add(.5f);
        Check("crossing 15:00 mid-run changes nothing until the run ends", RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);
        RandomUpgrades.OnRunEnd();
        Check("a run ending at 15:00 owes the message; no cards before it is read", RandomUpgrades.NoticeDue && RandomUpgrades.Enabled);
        Check("... and it is still owed after a quit", PlayerPrefs.GetInt(RandomUpgrades.StageKey) == RandomUpgrades.StageOwed);
        RandomUpgrades.NoticeSeen();
        Check("read: the cards are the pilot's, and it is never owed again", !RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);
        RandomUpgrades.OnRunEnd();
        Check("... not even after another run", !RandomUpgrades.NoticeDue);
        RandomUpgrades.Enabled = true;
        Check("a choice made after the change is kept", RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);

        foreach (bool mine in new[] { true, false })
        {
            Fresh();
            var stage = RandomUpgrades.Stage;
            RandomUpgrades.Enabled = mine;
            PlayerPrefs.SetFloat(PlayTime.Key, 2000f);
            RandomUpgrades.OnRunEnd();
            Check("a pilot who set the switch (" + mine + ") before 15 minutes is never changed or told", RandomUpgrades.Enabled == mine && !RandomUpgrades.NoticeDue);
        }

        Fresh(2000f);
        Check("a save that already had 15 minutes goes straight to the cards, silently", !RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);
        var snapshot = ProgressSnapshot.Capture(1);
        Season2Migration.ResetToStock(snapshot);
        Check("a season reset keeps the flight time and the stage", snapshot.playTimeSeconds == 2000 && snapshot.randomUpgradesStage == RandomUpgrades.StageCards);
    }

    static void Message()
    {
        Fresh();
        var stage = RandomUpgrades.Stage;
        Check("nothing owed: no card is queued", UpgradeChoicePopup.TryQueue() == null);
        PlayerPrefs.SetFloat(PlayTime.Key, RandomUpgrades.CardsAfterPlaySeconds);
        RandomUpgrades.OnRunEnd();
        var popup = UpgradeChoicePopup.TryQueue();
        Check("owed: one card is queued, hidden", popup != null && !popup.Showing && UpgradeChoicePopup.TryQueue() == popup);
        for (int i = 0; i < 40; i++) popup.Step(.1f, false);
        Check("... and stays hidden while the screen is busy", !popup.Showing);
        for (int i = 0; i < 20; i++) popup.Step(.1f, true);
        Check("... then shows", popup.Showing);
        popup.OkButton.onClick.Invoke();
        Check("OK: read once, never again", !RandomUpgrades.NoticeDue && !RandomUpgrades.Enabled && UpgradeChoicePopup.Current == null && UpgradeChoicePopup.TryQueue() == null);
    }

    static ProgressSnapshot Save(int choice, int stage, int played)
    {
        return new ProgressSnapshot { savedAtUtc = 1, randomUpgradesChoice = choice, randomUpgradesStage = stage, playTimeSeconds = played };
    }

    static void Cloud()
    {
        var m = ProgressMerge.Merge(Save(0, RandomUpgrades.StageRandom, 10), Save(0, RandomUpgrades.StageCards, 1000));
        Check("merge: the later stage wins (the change never runs twice)", m.randomUpgradesStage == RandomUpgrades.StageCards);
        m = ProgressMerge.Merge(Save(0, RandomUpgrades.StageRandom, 10), Save(0, 0, 1000));
        Check("merge: an older save with 15 minutes counts as already on the cards", m.randomUpgradesStage == RandomUpgrades.StageCards);
        m = ProgressMerge.Merge(Save(2, RandomUpgrades.StageRandom, 10), Save(0, RandomUpgrades.StageCards, 1000));
        Check("merge: a choice survives a side that never made one", m.randomUpgradesChoice == 2);

        Fresh();
        var stage = RandomUpgrades.Stage;
        RandomUpgrades.ApplySync(0, 0, 1000);
        Check("apply: a veteran's old save hands over the cards, silently", !RandomUpgrades.Enabled && !RandomUpgrades.NoticeDue);
        RandomUpgrades.ApplySync(0, RandomUpgrades.StageRandom, 10);
        Check("apply: never back to an earlier stage", RandomUpgrades.Stage == RandomUpgrades.StageCards);
        RandomUpgrades.Enabled = true;
        RandomUpgrades.ApplySync(0, RandomUpgrades.StageCards, 1000);
        Check("apply: a save without a choice leaves the pilot's", RandomUpgrades.Enabled && RandomUpgrades.SyncChoice == 2);
        RandomUpgrades.ApplySync(1, 0, 0);
        Check("apply: the other device's choice arrives", !RandomUpgrades.Enabled);
    }

    static void Run_(bool on)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        Time.timeScale = 1f;
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        foreach (var h in FirstTimeHints.Table) if (h.id != HintId.LevelUp) FirstTimeHints.MarkSeen(h.id);
        FirstFlightRamp.Reset();
        RunLevel.ForceForTests = true;
        ShotAtoms.BeginRun(3);
        DronePicks.BeginRun();
        DroneBuild.BeginRun();
        DroneChestPickup.ClearLive();
        score.RunHasStarted = true;
        score.paysRealDust = false;
        score.pauseCounter = 3;
        ShotAtomsTest.SpawnShip();
        RandomUpgrades.Enabled = on;
        clock = 100f;
        DronePicks.ResolveClock = () => clock;
    }

    static void Drain()
    {
        for (int i = 0; i < 20 && DronePicks.PendingCount > 0; i++) { clock += 2f; DronePicks.TryOpen(); }
    }

    static bool Untouched()
    {
        return !DronePicks.IsOpen && !DronePicks.HoldsWorld && !DronePicks.WaitingForPress && !DronePicks.FreePress && score.pauseCounter == 3;
    }

    static void InFlight()
    {
        Run_(true);
        Check("random: the first-ever level-up hint does not apply", !FirstTimeHints.Applies(HintId.LevelUp));
        DronePicks.Queue(PickSource.LevelUp);
        bool opened = DronePicks.TryOpen();
        Check("random: a level-up takes a card in flight: no popup, no hold, no pause, no press",
              !opened && DronePicks.PendingCount == 0 && DronePicks.AutoTaken == 1 && DronePicks.Taken == 1 && Untouched());
        Check("... and the hint is not used up", !FirstTimeHints.Seen(HintId.LevelUp));

        Run_(true);
        DroneChestPickup.Spawn(PickSource.EliteChest, Vector3.zero).GetComponent<DroneChestPickup>().Open();
        Drain();
        Check("random: an elite chest is taken in flight, all of it", DronePicks.PendingCount == 0 && !DronePicks.BoxPending && DronePicks.AutoTaken >= 1 && Untouched());

        Run_(true);
        var combo = DroneTypes.ActiveCombos[0];
        bool set = DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel) && DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        DronePicks.QueueBox(PickSource.EliteChest, 1);
        Drain();
        Check("random: a ready evolution is taken, never offered", set && DroneBuild.Owns(combo.type) && DronePicks.OffersTaken == 1 && Untouched());

        Run_(true);
        DronePicks.QueueBox(PickSource.BossVault, 1);
        Check("random: a boss vault still opens as ever", DronePicks.TryOpen() && DronePicks.IsOpen && DronePicks.HoldsWorld);

        Run_(false);
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.Queue(PickSource.LevelUp);
        FirstTimeHints.MarkSeen(HintId.LevelUp);
        Check("off: the cards come up as ever", DronePicks.TryOpen() && DronePicks.IsOpen && DronePicks.HoldsWorld && DronePicks.AutoTaken == 0);
        RandomUpgrades.Enabled = true;
        Check("switched on with a card up: the card stays", !DronePicks.TryOpen() && DronePicks.IsOpen);
        DronePicks.Choose(0);
        DronePicks.TickFinger(false); DronePicks.TickFinger(true); DronePicks.TickFinger(false);
        Drain();
        Check("... and the queued one is taken in flight", DronePicks.PendingCount == 0 && DronePicks.AutoTaken == 1 && !DronePicks.IsOpen && !DronePicks.HoldsWorld);
    }
}
