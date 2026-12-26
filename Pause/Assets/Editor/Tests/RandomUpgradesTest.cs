using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// RANDOM MODE (docs/dust-levelup.md; it replaced the Random Upgrades setting): NORMAL for everyone until the dock says
// otherwise, the old setting's saved and cloud fields load and decide nothing, the mode is latched at the run's start, in
// it no level-up, chest or evolution ever stops the flight, and where it is picked (the dock's MODE row) and shown.
// PAUSE_RANDOMMODE_STILLS=<dir> also writes stills of the dock, the home screen and the paused board.
public static class RandomUpgradesTest
{
    static int fails;
    static float clock;
    static readonly string[] Devices = { "flip7-1080x2520", "flip7-cover-948x1048", "and-480x854", "and-720x1280", "desk-1100x800" };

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
            Defaults();
            OldSaves();
            Latched();
            InFlight();
            DockRow();
            Wording();
            Screens();
        }
        finally
        {
            DronePicks.ResolveClock = null;
            DronePicks.BeginRun();
            DroneChestPickup.ClearLive();
            RandomMode.InRun = false;
            PlayTime.ResetPending();
        }
        Debug.Log("[RANDOMUP] failures: " + fails);
        return fails;
    }

    static void Fresh(float played = 0f)
    {
        PlayTime.ResetPending();
        PlayerPrefs.DeleteKey(RandomMode.Key);
        PlayerPrefs.DeleteKey("randomUpgrades");
        PlayerPrefs.DeleteKey("randomUpgradesStage");
        PlayerPrefs.SetFloat(PlayTime.Key, played);
        RandomMode.InRun = false;
    }

    static void Defaults()
    {
        Fresh();
        RandomMode.BeginRun();
        Check("a new pilot flies NORMAL: they choose", !RandomMode.Selected && !RandomMode.InRun);
        Fresh(5000f);
        RandomMode.BeginRun();
        Check("an old pilot too", !RandomMode.Selected && !RandomMode.InRun);
    }

    static ProgressSnapshot Save(int choice, int stage, int played)
    {
        return new ProgressSnapshot { savedAtUtc = 1, randomUpgradesChoice = choice, randomUpgradesStage = stage, playTimeSeconds = played };
    }

    static void OldSaves()
    {
        foreach (int old in new[] { 0, 1 })
        {
            Fresh();
            PlayerPrefs.SetInt("randomUpgrades", old);
            PlayerPrefs.SetInt("randomUpgradesStage", 1);
            RandomMode.BeginRun();
            Check("the old setting left " + (old == 1 ? "ON" : "OFF") + " on this device decides nothing", !RandomMode.Selected && !RandomMode.InRun);
        }

        // a cloud blob written by 1.4.0 or an earlier 2.0.0 test build
        var blob = JsonUtility.FromJson<ProgressSnapshot>("{\"savedAtUtc\":1,\"randomUpgradesChoice\":2,\"randomUpgradesStage\":2,\"playTimeSeconds\":900}");
        Check("an older cloud save loads", blob != null && blob.randomUpgradesChoice == 2 && blob.randomUpgradesStage == 2 && blob.playTimeSeconds == 900);
        Fresh();
        blob.Apply();
        Check("... and applying it leaves the mode NORMAL", !RandomMode.Selected);
        RandomMode.Selected = true;
        Save(1, 3, 10).Apply();
        Check("... and a pilot's RANDOM as it was", RandomMode.Selected);
        var now = ProgressSnapshot.Capture(1);
        Check("this build writes nothing into the old fields", now.randomUpgradesChoice == 0 && now.randomUpgradesStage == 0);
        var m = ProgressMerge.Merge(Save(0, 1, 10), Save(2, 3, 1000));
        Check("a merge carries an older device's values through", m.randomUpgradesChoice == 2 && m.randomUpgradesStage == 3);
    }

    static void Latched()
    {
        Fresh();
        RandomMode.Selected = true;
        Check("the dock's choice is remembered", PlayerPrefs.GetInt(RandomMode.Key) == 1 && RandomMode.Selected);
        Check("... and changes nothing before a run starts", !RandomMode.InRun);
        RandomMode.BeginRun();
        RandomMode.Selected = false;
        Check("the run keeps the mode it started in (a revive too)", RandomMode.InRun);
        RandomMode.Selected = true;
        RandomMode.BeginRun();
        Check("a replay starts in the same mode", RandomMode.InRun);
        RandomMode.Selected = false;
        RandomMode.BeginRun();
        Check("the next run takes the new choice", !RandomMode.InRun);
        Check("a run start reads the mode before the queue does", File.ReadAllText("Assets/Scripts/Gameplay/Pickups/ShotAtoms.cs").IndexOf("RandomMode.BeginRun()", StringComparison.Ordinal) > 0 &&
              File.ReadAllText("Assets/Scripts/Gameplay/Pickups/ShotAtoms.cs").IndexOf("RandomMode.BeginRun()", StringComparison.Ordinal) < File.ReadAllText("Assets/Scripts/Gameplay/Pickups/ShotAtoms.cs").IndexOf("UpgradeQueue.BeginRun()", StringComparison.Ordinal));
    }

    static void StartRun(bool random)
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
        PlayerPrefs.DeleteKey(FirstTimeHints.KeyOf(HintId.LevelUp));   // (this Mac's editor may have seen it)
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
        RandomMode.InRun = random;
        clock = 100f;
        DronePicks.ResolveClock = () => clock;
    }

    static void TakeAll()
    {
        for (int i = 0; i < 20 && DronePicks.PendingCount > 0; i++) { clock += 2f; DronePicks.TryOpen(); }
    }

    static bool Untouched()
    {
        return !DronePicks.IsOpen && !DronePicks.HoldsWorld && !DronePicks.WaitingForPress && !DronePicks.FreePress && score.pauseCounter == 3;
    }

    static void InFlight()
    {
        StartRun(true);
        Check("random: the first-pick and queue hints do not apply", !FirstTimeHints.Applies(HintId.LevelUp) && !FirstTimeHints.Applies(HintId.UpgradeBadge));
        DronePicks.Queue(PickSource.LevelUp);
        bool opened = DronePicks.TryOpen();
        Check("random: a level-up takes a card in flight: no popup, no hold, no pause, no press",
              !opened && DronePicks.PendingCount == 0 && DronePicks.AutoTaken == 1 && DronePicks.Taken == 1 && Untouched());
        Check("... and the hint is not used up", !FirstTimeHints.Seen(HintId.LevelUp));

        StartRun(true);
        DroneChestPickup.Spawn(PickSource.EliteChest, Vector3.zero).GetComponent<DroneChestPickup>().Open();
        TakeAll();
        Check("random: an elite chest is taken in flight, all of it", DronePicks.PendingCount == 0 && !DronePicks.BoxPending && DronePicks.AutoTaken >= 1 && Untouched());

        StartRun(true);
        var combo = DroneTypes.ActiveCombos[0];
        bool set = DroneBuild.SetType(0, combo.a, DroneTypes.MaxLevel) && DroneBuild.AddModule(0, combo.b, DroneTypes.MaxLevel);
        DronePicks.QueueBox(PickSource.EliteChest, 1);
        TakeAll();
        Check("random: a ready evolution is made by the chest", set && DroneBuild.Owns(combo.type) && Untouched());

        // a chest in Random Mode gives upgrades only too: open slots and free sockets, and nothing new arrives
        StartRun(true);
        var chested = new System.Collections.Generic.HashSet<DroneType>();
        foreach (DroneType t in System.Enum.GetValues(typeof(DroneType))) if (t != DroneType.None && DroneBuild.Owns(t)) chested.Add(t);
        int slots = DroneSquad.Slots;
        for (int i = 0; i < 6; i++) { DronePicks.QueueBox(PickSource.EliteChest, 4); TakeAll(); }
        bool nothingNew = DroneSquad.Slots == slots;
        foreach (DroneType t in System.Enum.GetValues(typeof(DroneType))) if (t != DroneType.None && DroneBuild.Owns(t)) nothingNew &= chested.Contains(t);
        Check("random: six chests raise what the squad has and add no drone or module", nothingNew && Untouched());

        StartRun(true);
        DronePicks.QueueBox(PickSource.BossVault, 1);
        Check("random: a boss vault still opens as a show", DronePicks.TryOpen() && DronePicks.IsOpen && DronePicks.HoldsWorld);

        StartRun(false);
        DronePicks.Queue(PickSource.LevelUp);
        FirstTimeHints.MarkSeen(HintId.LevelUp);
        Check("normal: the cards come up and the pilot chooses", DronePicks.TryOpen() && DronePicks.IsOpen && DronePicks.HoldsWorld && DronePicks.AutoTaken == 0);
    }

    static void DockRow()
    {
        Fresh();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var canvas = new GameObject("Canvas", typeof(Canvas));
        var row = DockRunMode.Build(canvas.transform);
        var label = row.Row.transform.Find(DockRunMode.LabelName).GetComponent<Text>();
        Check("dock: the row reads '" + DockRunMode.Label(false) + "' with no line under it", label.text == "MODE  NORMAL" && !row.Line.gameObject.activeSelf);
        foreach (string name in new[] { DockRunMode.NextName, DockRunMode.PrevName, DockRunMode.LabelName })
        {
            bool before = RandomMode.Selected;
            row.Row.transform.Find(name).GetComponent<Button>().onClick.Invoke();
            Check("dock: a tap on " + name + " changes the mode", RandomMode.Selected != before);
        }
        Check("dock: under RANDOM the word and its line", RandomMode.Selected && label.text == "MODE  RANDOM" && row.Line.gameObject.activeSelf && row.Line.text == "Every upgrade is a surprise.");
        Object.DestroyImmediate(row.gameObject);
        row = DockRunMode.Build(canvas.transform);
        Check("dock: remembered", row.Row.transform.Find(DockRunMode.LabelName).GetComponent<Text>().text == "MODE  RANDOM");
    }

    // No words in the game send anyone to the old setting.
    static void Wording()
    {
        string bad = "";
        foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            string code = TestHarness.StripComments(File.ReadAllText(path));
            foreach (Match m in Regex.Matches(code, "\"[^\"\n]*\""))
                if (m.Value.IndexOf("RANDOM UPGRADES", StringComparison.OrdinalIgnoreCase) >= 0 || m.Value.IndexOf("YOU CHOOSE NOW", StringComparison.OrdinalIgnoreCase) >= 0)
                    bad += Path.GetFileName(path) + " " + m.Value + "; ";
        }
        Check("no text names the old setting or its hand-over (" + bad + ")", bad.Length == 0);
    }

    // The dock, the home screen and the paused board with the mode on, on the five sizes.
    static void Screens()
    {
        string stills = Environment.GetEnvironmentVariable("PAUSE_RANDOMMODE_STILLS");
        foreach (string id in Devices)
        {
            var device = FitDevice.Find(id);
            if (device == null) { Check("the device " + id + " exists", false); continue; }
            // the ship card up: where it rises over the MODE row, the row is out of the way (never read or tapped through it)
            RandomMode.Selected = false;
            string under = null;
            var card = Shot("dock-popup-owned", rig =>
            {
                var mode = Object.FindFirstObjectByType<DockRunMode>();
                var popup = SpaceDock.Instance != null ? SpaceDock.Instance.popup : null;
                if (mode == null || popup == null || !popup.Visible) { under = "no row or no card"; return; }
                mode.StepAside();
                bool covers = SpaceDock.Instance.CardCovers((RectTransform)mode.Row.transform), up = mode.GetComponent<CanvasGroup>().alpha > 0f;
                if (covers == up) under = covers ? "the row draws over the card" : "the row is gone though the card is below it";
                if (id == "flip7-cover-948x1048" && !covers) under = "the card no longer reaches the row here (check the test)";
            }, device, null);
            Check(id + ": the MODE row never draws over the ship card" + (under != null ? " (" + under + ")" : ""), card.error == null && under == null);

            foreach (bool random in new[] { false, true })
            {
                string tag = id + (random ? " RANDOM" : " NORMAL");
                RandomMode.Selected = random;
                string Png(string name) { return string.IsNullOrEmpty(stills) ? null : Path.Combine(stills, name + "-" + id + (random ? "-random" : "-normal") + ".png"); }

                string why = null;
                var dock = Shot("dock", rig =>
                {
                    var mode = Object.FindFirstObjectByType<DockRunMode>();
                    if (mode == null) { why = "no MODE row"; return; }
                    if (mode.Line.gameObject.activeSelf != random) why = "the line is " + (random ? "missing" : "showing");
                    var back = SceneUtil.FindAny(BackButton.ObjectName);
                    var play = SceneUtil.FindAny("PlayButton");
                    var parts = new[] { rig.PixelRect(mode.Row.transform.Find(DockRunMode.LabelName) as RectTransform), rig.PixelRect(mode.Row.transform.Find(DockRunMode.PrevName) as RectTransform), rig.PixelRect(mode.Row.transform.Find(DockRunMode.NextName) as RectTransform) };
                    foreach (var p in parts)
                    {
                        if (back != null && rig.PixelRect(back.transform as RectTransform).Overlaps(p)) why = "under BACK";
                        if (play != null && rig.PixelRect(play.transform as RectTransform).Overlaps(p)) why = "on LIFT-OFF";
                        if (p.xMin < -1f || p.xMax > device.w + 1f || p.yMax > device.h + 1f) why = "off the screen " + p;
                    }
                }, device, Png("dock"));
                string lot = "";
                foreach (var f in dock.findings) if (f.kind == "DOCKLOT") lot += f.element + " " + f.detail + "; ";
                Check(tag + ": the dock's MODE row is clear of BACK, LIFT-OFF and the lot" + (why != null || lot.Length > 0 ? " (" + why + " " + lot + ")" : ""), dock.error == null && why == null && lot.Length == 0);

                why = null;
                var home = Shot("home", rig =>
                {
                    var menu = Object.FindFirstObjectByType<startMenu>();
                    if (menu == null) { why = "no menu"; return; }
                    menu.LayoutHome();
                    rig.Sync();
                    var play = SceneUtil.FindAny("PlayButton");
                    var word = play != null ? play.transform.Find(startMenu.RandomTagName) : null;
                    bool shown = word != null && word.gameObject.activeSelf;
                    if (shown != random) { why = random ? "no RANDOM word" : "a word under NORMAL"; return; }
                    if (!shown) return;
                    var t = word.GetComponent<Text>();
                    var r = rig.PixelRect(word as RectTransform);
                    r.xMax = r.xMin + t.preferredWidth * t.canvas.scaleFactor;
                    if (r.xMax > device.w) why = "off the screen " + r;
                    foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                        if (b.gameObject != play && b.isActiveAndEnabled && rig.PixelRect(b.transform as RectTransform).Overlaps(r)) why = "over " + b.name;
                }, device, Png("home"));
                Check(tag + ": home shows " + (random ? "a small RANDOM beside PLAY" : "nothing extra") + (why != null ? " (" + why + ")" : ""), home.error == null && why == null);

                why = null;
                var paused = Shot("game-paused", rig =>
                {
                    RandomMode.BeginRun();
                    var hud = Object.FindFirstObjectByType<ScoreHud>();
                    if (hud == null) { why = "no HUD"; return; }
                    hud.TickBoardFade(Time.unscaledTime, 1f);
                    Canvas.ForceUpdateCanvases();
                    bool shown = hud.ModeTag != null && hud.ModeTag.gameObject.activeSelf;
                    if (shown != random) why = random ? "no RANDOM on the board" : "a word under NORMAL";
                }, device, Png("paused"));
                Check(tag + ": the paused board " + (random ? "says RANDOM" : "says nothing extra") + (why != null ? " (" + why + ")" : ""), paused.error == null && why == null);
                RandomMode.InRun = false;
            }
        }
        RandomMode.Selected = false;
    }

    static ScreenFitRunner.Shot Shot(string screen, Action<ScreenFitRig> then, FitDevice device, string png)
    {
        var real = ScreenFitScreens.Find(screen);
        return ScreenFitRunner.Run(new FitScreen
        {
            id = real.id, scene = real.scene, title = real.title, gameplayView = real.gameplayView, fullBleed = real.fullBleed,
            stage = rig => { real.stage(rig); rig.Sync(); then(rig); },
        }, device, png, 0);
    }
}
