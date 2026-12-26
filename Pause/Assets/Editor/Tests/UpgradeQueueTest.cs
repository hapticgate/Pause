using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// THE UPGRADE QUEUE (docs/upgrade-queue.md):
//
//   1  the Settings switch: on by default, latched at run start, cloud-saved; OFF is the old flow exactly
//   2  order (levels, chests, the vault) and banking: nothing stops the flight; plain levels take themselves off the cards
//      as dealt, the deal itself unchanged
//   3  the row's touches: a finger off it blinks on the same read as ever; an early, held or dragged press never picks
//   4  what a pause costs, every case; none left and something waiting
//   5  the boss: the slow motion, then the drain of 0, 1 and 12 items; one gateway
//   6  death, revive, restart; Random Upgrades
//   7  the row and the badge on five screens
//      (PAUSE_UPGRADEQUEUE_STILLS=<dir> writes the stills)
public static class UpgradeQueueTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[UPQUEUE] PASS  " : "[UPQUEUE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Stat = BindingFlags.NonPublic | BindingFlags.Static;
    const float Dt = 1f / 30f;
    static readonly string[] Devices = { "flip7-1080x2520", "flip7-cover-948x1048", "and-480x854", "and-720x1280", "desk-1100x800" };

    static float clock;
    static bool down;
    static Vector2 finger;
    static score board;
    static BlinkKind lastBlink;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Setting();
            Order();
            EveryLevelWaits();
            Chests();
            Touches();
            PauseCosts();
            NoPausesLeft();
            SlowMotion();
            Drains();
            OneLanding();
            DeathAndRestart();
            RandomOn();
            ReviveCard();
            TwoEvolutions();
            BoostSeams();
            SwitchedOff();
            Layout();
            Centred();
            RowTaps();
            string stills = System.Environment.GetEnvironmentVariable("PAUSE_UPGRADEQUEUE_STILLS");
            if (!string.IsNullOrEmpty(stills)) Stills(stills);
            string rows = System.Environment.GetEnvironmentVariable("PAUSE_ROW_STILLS");
            if (!string.IsNullOrEmpty(rows)) RowStills(rows);
        }
        finally
        {
            Gone();
            UpgradeQueue.ForceOffForTests = true;
            UpgradeQueue.ClockOverride = null;
            UpgradeQueue.BeginRun();
            PlayerPrefs.DeleteKey(UpgradeQueue.PrefKey);
            TouchInput.PressedOverride = null; TouchInput.PositionOverride = null; TouchInput.UiHoldAlso = null;
            PerfectPause.FrameOverride = null; PerfectPause.ClockOverride = null; PerfectPause.VulnerableOverride = null;
            Exhale.DeltaOverride = null;
            AltitudeShipFx.ShipOverride = null;
            ChestMonster.ShipForTests = null;
            DroneChestPickup.BoxesGift = true;
            DroneChestPickup.ClearLive();
            DroneChestOpening.ResetForRun();
            DronePicks.Roll = null;
            DronePicks.BeginRun();
            BossEncounter.ResetRun();
            BossSlowMo.Reset();
            RunLoop.Reset();
            PortalPressure.Reset();
            WorldManager.HoldInEditModeForTests = false;
            LiftoffCatalog.Enabled = true;
            RunLevel.ForceForTests = false;
            buttonClicks.playerDied = false;
            score.RunHasStarted = false;
            ScreenFitRunner.Inspect = null;
            Time.timeScale = 1f;
            foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        }
        Debug.Log("[UPQUEUE] failures: " + fails);
        return fails;
    }

    // ---- fixtures --------------------------------------------------------------------------------------------------

    static void Gone()
    {
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        if (Liftoff.Live != null) Object.DestroyImmediate(Liftoff.Live.gameObject);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) Object.DestroyImmediate(p.gameObject);
    }

    // A real run in an empty scene, in flight, the finger down; queueOn: the switch as the run latched it.
    static ShotAtomsTest.Rig2 Fresh(int pauses = 3, bool queueOn = true, int seed = 7)
    {
        Gone();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        RunLoop.Reset();
        PortalPressure.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        Time.timeScale = 1f;
        buttonClicks.playerDied = false;
        startMenu.youAreInTutorial = false;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        PlayerPrefs.SetString("HasDoneTut", "true");
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        FirstFlightRamp.Reset();
        RunLevel.ForceForTests = true;
        DroneChestPickup.BoxesGift = true;
        DroneChestOpening.ResetForRun();
        UpgradeQueue.ForceOffForTests = false;
        UpgradeQueue.Enabled = queueOn;
        clock = 100f;
        UpgradeQueue.ClockOverride = () => clock;
        down = false; finger = new Vector2(20f, 20f);
        TouchInput.PressedOverride = () => down;
        TouchInput.PositionOverride = () => finger;
        bool was = TouchInput.IsPressed;   // (a finger of the test before is let go)
        DronePicks.Roll = Seeded(seed);
        ShotAtoms.BeginRun(3);
        DronePicks.BeginRun();
        DronePicks.Roll = Seeded(seed);
        DroneChestPickup.ClearLive();
        DustDrops.BeginRun();
        PerfectPause.BeginRun();
        Exhale.BeginRun();
        PauseBlink.ResetCounts();
        score.paysRealDust = false;
        score.RunHasStarted = false;
        LiftoffCatalog.Enabled = false;
        WorldManager.HoldInEditModeForTests = true;
        var rig = ShotAtomsTest.SpawnShip();
        rig.ship.transform.position = new Vector3(0f, -3f, 0f);
        ChestMonster.ShipForTests = rig.ship.transform;
        var go = new GameObject("~UpgradeQueueScore");
        board = go.AddComponent<score>();
        board.speedValue = new GameObject("speed").AddComponent<Text>();
        board.pauseCounterText = new GameObject("pauses").AddComponent<Text>();
        down = true;
        Frame();   // the launch: never a spend
        Frame();
        score.pauseCounter = pauses;
        return rig;
    }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    // One frame of the game's own order: the score (spends), the blink, the queue, the picks.
    static void Frame()
    {
        clock += Dt;
        bool began = down;
        typeof(score).GetMethod("Update", Inst).Invoke(board, null);
        if (began && !wasDown && TouchInput.IsPressed) lastBlink = PauseBlink.Current();
        wasDown = down;
        UpgradeQueue.TickPress(TouchInput.UiHeld, TouchInput.Position);
        UpgradeQueue.Tick();
        DronePicks.TryOpen();
        DronePicks.TickFinger(TouchInput.IsPressed);
    }
    static bool wasDown;

    static void Lift() { down = false; Frame(); Frame(); }
    static void Press() { finger = new Vector2(20f, 20f); down = true; Frame(); Frame(); }

    // The row's chips where a view would put them, up long enough to be tapped.
    static readonly Rect[] rects = { new Rect(100f, 600f, 124f, 124f), new Rect(250f, 600f, 124f, 124f), new Rect(400f, 600f, 124f, 124f) };
    static void ShowRow()
    {
        var kinds = new List<QueueKind>();
        foreach (QueueKind k in new[] { QueueKind.Level, QueueKind.Chest, QueueKind.Vault }) if (UpgradeQueue.CountOf(k) > 0) kinds.Add(k);
        UpgradeQueue.HideChips();
        UpgradeQueue.SetChips(rects, kinds.ToArray(), kinds.Count, 24f);
        clock += UpgradeQueue.ArmSeconds + .01f;
    }
    static Vector2 ChipAt(QueueKind kind)
    {
        for (int i = 0; i < UpgradeQueue.ChipCount; i++) if (UpgradeQueue.ChipKind(i) == kind) return UpgradeQueue.Chip(i).center;
        return new Vector2(-500f, -500f);
    }
    static void Tap(QueueKind kind)
    {
        ShowRow();
        finger = ChipAt(kind); down = true; Frame();
        down = false; Frame();
        finger = new Vector2(20f, 20f);
    }

    static void ClosePick()
    {
        if (DronePicks.IsVault) DronePicks.CollectVault();
        else for (int i = 0; i < 3 && DronePicks.IsOpen; i++) DronePicks.Choose(i);
    }

    // Takes whatever is up until the queue's session is over (the finger stays up).
    static void Finish()
    {
        for (int i = 0; i < 60 && UpgradeQueue.Session; i++)
        {
            Frame();
            if (DronePicks.IsOpen) ClosePick();
        }
        Frame();
    }

    // Levels that wait, and boxes with them: each level's cards are dealt when it is opened.
    static void Bank(int levels, int chests, int vaults)
    {
        score.RunHasStarted = false;
        for (int i = 0; i < levels; i++) UpgradeQueue.BankLevel();
        score.RunHasStarted = true;
        for (int i = 0; i < chests; i++) UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Normal);
        for (int i = 0; i < vaults; i++) UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Normal);
    }

    // Every socket of the squad taken, so no new module is on offer either: nothing but levels of what it owns.
    static void FillSockets()
    {
        for (int i = 0; i < 20; i++)
        {
            bool placed = false;
            foreach (var m in DroneTypes.DealPool)
                if (DroneTypes.IsModule(m) && DroneBuild.CanPlaceModule(m))
                {
                    placed = DronePickDeck.Apply(new PickCard { kind = PickKind.NewType, type = m, slot = -1, from = 0, to = 1 }).ok;
                    if (placed) break;
                }
            if (!placed) return;
        }
    }

    // Every card a plain +1 of something the squad has.
    static bool Plain(PickCard[] cards)
    {
        bool plain = cards.Length > 0;
        foreach (var c in cards) plain &= c.kind == PickKind.LevelUp && c.to == c.from + 1;
        return plain;
    }

    // A seed whose first level deals a real choice (a squad with sockets free), or nothing but plain levels (sockets full).
    static int Seed(bool small)
    {
        for (int seed = 1; seed < 600; seed++)
        {
            Fresh(3, true, seed);
            Squad();
            if (small) FillSockets();
            DronePicks.Roll = Seeded(seed);
            PickCard[] cards; PickRarity[] rarities; bool dust;
            DronePicks.DealLevel(out cards, out rarities, out dust);
            if (Plain(cards) == small) return seed;
        }
        return -1;
    }

    // Six drones, so no new one is on offer.
    static void Squad()
    {
        DroneSquad.BeginRun(6);
        DroneBuild.BeginRun();
        int slot = 0;
        foreach (var t in DroneTypes.Pool)
        {
            if (slot >= DroneSquad.Slots) break;
            if (DroneTypes.IsModule(t)) continue;
            DroneBuild.SetType(slot++, t, 1);
        }
    }

    static int choiceSeed, smallSeed;

    static ShotAtomsTest.Rig2 WithSeed(int seed, int pauses = 3, bool small = false)
    {
        var rig = Fresh(pauses, true, seed);
        Squad();
        if (small) FillSockets();
        DronePicks.Roll = Seeded(seed);
        return rig;
    }

    // ---- 1 ----------------------------------------------------------------------------------------------------------

    static void Setting()
    {
        PlayerPrefs.DeleteKey(UpgradeQueue.PrefKey);
        Check("the switch is ON until the player says otherwise, and unsaved", UpgradeQueue.Enabled && UpgradeQueue.SyncChoice == 0);
        UpgradeQueue.ApplySync(1);
        bool off = !UpgradeQueue.Enabled && UpgradeQueue.SyncChoice == 1;
        UpgradeQueue.ApplySync(0);
        bool kept = !UpgradeQueue.Enabled;
        UpgradeQueue.ApplySync(2);
        Check("the cloud choice: 1 off, 2 on, 0 changes nothing", off && kept && UpgradeQueue.Enabled && UpgradeQueue.SyncChoice == 2);
        Fresh();
        UpgradeQueue.Enabled = false;
        bool still = UpgradeQueue.Active;
        UpgradeQueue.BeginRun();
        Check("a change mid-run is the next run's", still && !UpgradeQueue.Active && TouchInput.UiHoldAlso == null);
        UpgradeQueue.Enabled = true;
        UpgradeQueue.BeginRun();
        Check("... and back on with the next", UpgradeQueue.Active);
    }

    // ---- 2 ----------------------------------------------------------------------------------------------------------

    static void Order()
    {
        Fresh();
        score.RunHasStarted = false;
        UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Rare);
        UpgradeQueue.BankLevel();
        UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Normal);
        UpgradeQueue.BankLevel();
        UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Elite);
        score.RunHasStarted = true;
        string order = "";
        for (int i = 0; i < UpgradeQueue.Count; i++) order += UpgradeQueue.At(i).kind.ToString()[0];
        Check("levels first, then chests in the order earned, the vault last (" + order + ")",
              order == "LLCCV" && UpgradeQueue.At(2).tier == BoxTier.Rare && UpgradeQueue.At(3).tier == BoxTier.Elite && UpgradeQueue.Boxes == 3);
    }

    // EVERY LEVEL-UP WAITS FOR THE PLAYER (user: "let player choose"): none takes itself, plain +1s included, and the row's +N
    // is the number of choices that wait.
    static void EveryLevelWaits()
    {
        choiceSeed = Seed(false); smallSeed = Seed(true);
        Check("a squad of six deals both a mixed hand and a hand of plain levels (seeds " + choiceSeed + " / " + smallSeed + ")", choiceSeed > 0 && smallSeed > 0);

        WithSeed(choiceSeed);
        RunLevel.AddXp(RunLevel.Need(1));
        Frame();
        Check("a level-up waits: nothing stops, no pick, the world not held, the finger still flying",
              UpgradeQueue.Count == 1 && !DronePicks.IsOpen && !DronePicks.HoldsWorld && DronePicks.PendingCount == 0 && TouchInput.IsPressed && UpgradeQueue.LevelPings == 1);

        WithSeed(smallSeed, 3, true);
        int before = DroneBuild.Picks, taken = DronePicks.Taken;
        for (int i = 0; i < 4; i++) { RunLevel.AddXp(RunLevel.Need(RunLevel.Level)); Frame(); }
        for (int i = 0; i < 200; i++) Frame();
        Check("plain +1 hands wait too: four level-ups, four waiting, none taken (" + UpgradeQueue.CountOf(QueueKind.Level) + " waiting, " + (DroneBuild.Picks - before) + " taken)",
              UpgradeQueue.CountOf(QueueKind.Level) == 4 && DroneBuild.Picks == before && DronePicks.Taken == taken && !DronePicks.IsOpen);

        // each one opened is three cards and a choice
        Lift();
        int choices = 0;
        while (UpgradeQueue.CountOf(QueueKind.Level) > 0 && choices < 6)
        {
            int left = UpgradeQueue.CountOf(QueueKind.Level);
            Tap(QueueKind.Level);
            for (int i = 0; i < 200 && !DronePicks.IsOpen; i++) Frame();
            if (!DronePicks.IsOpen || DronePicks.IsVault || DronePicks.Cards.Length != DronePickDeck.Cards || UpgradeQueue.CountOf(QueueKind.Level) != left - 1) break;
            choices++;
            Finish();
        }
        Check("... and each of the four is its own three-card choice (" + choices + ")", choices == 4 && DroneBuild.Picks == before + 4 && UpgradeQueue.Count == 0);
    }

    static void Chests()
    {
        var rig = Fresh();
        var box = DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(0f, 1f, 0f)).GetComponent<DroneChestPickup>();
        box.Open();
        Frame();
        Check("a chest reaching the ship goes into the queue still shut", UpgradeQueue.CountOf(QueueKind.Chest) == 1 && DronePicks.PendingCount == 0 && DroneChestOpening.Playing == 0 && !DronePicks.HoldsWorld);
        Lift();
        Tap(QueueKind.Chest);
        Check("opened from the row it shows its rewards", UpgradeQueue.Session && (DronePicks.IsOpen || DronePicks.PendingCount > 0));
        Finish();
        Check("... and the queue is empty, the world waiting for a press", UpgradeQueue.Count == 0 && !UpgradeQueue.Session && DronePicks.AwaitingResume);
    }

    // ---- 3 ----------------------------------------------------------------------------------------------------------

    static void Touches()
    {
        WithSeed(choiceSeed);
        Bank(1, 1, 0);
        Lift();
        ShowRow();
        int pauses = score.pauseCounter;
        finger = new Vector2(20f, 20f); down = true;
        bool seen = TouchInput.IsPressed;
        Check("a finger off the row is the game's on its very first read", seen && !UpgradeQueue.Pressing);
        Frame();
        Check("... it blinks and spends as ever", score.pauseCounter == pauses - 1 && lastBlink == BlinkKind.Paid);

        Lift();
        UpgradeQueue.HideChips();
        UpgradeQueue.SetChips(rects, new[] { QueueKind.Level, QueueKind.Chest }, 2, 24f);
        finger = rects[0].center; down = true;
        Check("a tap on a chip before the row is armed never flies on", !TouchInput.IsPressed && UpgradeQueue.Pressing);
        Frame(); down = false; Frame(); Frame();
        Check("... and takes nothing", UpgradeQueue.Taken == 0 && UpgradeQueue.Count == 2 && score.pauseCounter == pauses - 1 && !UpgradeQueue.HoldsWorld);

        ShowRow();
        finger = rects[0].center; down = true; Frame();
        bool claimed = UpgradeQueue.Pressing && !TouchInput.IsPressed;
        clock += UpgradeQueue.TapSeconds; Frame();
        Check("a finger held on a chip turns into a flight press", claimed && !UpgradeQueue.Pressing && TouchInput.IsPressed && UpgradeQueue.Taken == 0);
        down = false; Frame(); Frame();

        ShowRow();
        finger = rects[0].center; down = true; Frame();
        finger += new Vector2(80f, 0f); Frame();
        Check("... so does one dragged off it", !UpgradeQueue.Pressing && TouchInput.IsPressed && UpgradeQueue.Taken == 0);
        down = false; Frame(); Frame();

        pauses = score.pauseCounter;
        Tap(QueueKind.Level);
        Check("a short tap opens it, and is never a flight press", UpgradeQueue.Taken == 1 && UpgradeQueue.Session && DronePicks.IsOpen && score.pauseCounter == pauses);
        Finish();
        ShowRow();
        Check("the chips are gone while a card is up: nothing is opened twice", UpgradeQueue.Taken == 1);
    }

    // ---- 4 ----------------------------------------------------------------------------------------------------------

    static void PauseCosts()
    {
        WithSeed(choiceSeed, 5);
        Bank(0, 2, 0);
        Lift(); Press();
        Check("a pause with the row untouched costs what it did: 1, and its blink attacks", score.pauseCounter == 4 && lastBlink == BlinkKind.Paid && UpgradeQueue.Count == 2);

        Lift();
        Tap(QueueKind.Chest); Finish();
        Press();
        Check("a pause in which a chest is taken costs nothing, and the flying press does no damage", score.pauseCounter == 4 && lastBlink == BlinkKind.Free && UpgradeQueue.Refunds == 1);

        Lift(); Press();
        Check("the next pause is a paid one again", score.pauseCounter == 3 && lastBlink == BlinkKind.Paid);

        Bank(0, 2, 0);
        Lift();
        Tap(QueueKind.Chest); Finish();
        Tap(QueueKind.Chest); Finish();
        Press();
        Check("two items in one pause: refunded once, the counter never raised", score.pauseCounter == 3 && UpgradeQueue.Refunds == 2 && lastBlink == BlinkKind.Free);

        // the reroll's own pause is still its price
        WithSeed(choiceSeed, 5);
        Bank(1, 0, 0);
        Lift();
        Tap(QueueKind.Level);
        score.tutorialCurrency = 100f;
        bool rerolled = DronePicks.Reroll();
        Finish();
        Press();
        Check("a reroll in a taken pause costs its own pause and no other", rerolled && score.pauseCounter == 4 && lastBlink == BlinkKind.Free);

        // Exhale: a wind-up from the lift is given back
        WithSeed(choiceSeed);
        Bank(0, 1, 0);
        Lift();
        Exhale.DeltaOverride = () => .05f;
        Exhale.Tick(null, FloatieBattery.Hold.Frozen);
        float wound = Exhale.Charge;
        Tap(QueueKind.Chest);
        Exhale.DeltaOverride = null;
        Check("a taken pause takes back what Exhale readied (" + wound.ToString("0.00") + " -> " + Exhale.Charge + ")", wound > 0f && Exhale.Charge == 0f);
        Finish();

        // Perfect Pause
        foreach (int pauses in new[] { 2, 0 })
        {
            var rig = WithSeed(choiceSeed, pauses);
            Bank(0, 1, 0);
            int frame = 10; float pp = 50f;
            PerfectPause.FrameOverride = () => frame;
            PerfectPause.ClockOverride = () => pp;
            PerfectPause.VulnerableOverride = () => true;
            PerfectPause.BeginRun();
            PerfectPause.NotePress(); pp += 1f;
            AltitudeShipFx.ShipOverride = rig.ship;
            var threat = PauseFunFixture.Enemy(rig.ship.transform.position + Vector3.up * 3f);
            threat.GetComponent<ClearTarget>().SetRadius(.3f);
            Vector2 ship = rig.ship.transform.position;
            foreach (float y in new[] { 1.2f + 6f * Dt, 1.2f })
            {
                threat.transform.position = ship + new Vector2(0f, y);
                frame++; pp += Dt;
                PerfectPause.Track(ship, Dt);
            }
            bool perfect = PerfectPause.OnLift();
            Lift();
            Tap(QueueKind.Chest); Finish();
            Object.DestroyImmediate(threat);
            bool gone = !PerfectPause.Armed && PerfectPause.Lent == 0;
            Press();
            Check("PERFECT then taken, " + pauses + " pauses: nothing armed or lent, nothing spent, no damage (perfect " + perfect + ", left " + score.pauseCounter + ", " + lastBlink + ")",
                  perfect && gone && score.pauseCounter == pauses && lastBlink == BlinkKind.Free);
            PerfectPause.FrameOverride = null; PerfectPause.ClockOverride = null; PerfectPause.VulnerableOverride = null;
            AltitudeShipFx.ShipOverride = null;
        }

        // nothing to open: no free freeze
        WithSeed(choiceSeed, 3);
        Lift(); Press(); Lift(); Press();
        Check("with nothing queued a pause costs as ever", score.pauseCounter == 1);
    }

    static void NoPausesLeft()
    {
        WithSeed(choiceSeed, 0);
        Lift();
        Check("no pauses, nothing waiting: the world runs on as before", !UpgradeQueue.ForcedHold && !DronePicks.WaitingForPress);
        Press();
        Bank(0, 2, 0);
        Lift();
        Check("no pauses and something waiting: the lift freezes the world", UpgradeQueue.ForcedHold && DronePicks.WaitingForPress && DronePicks.FreePress && UpgradeQueue.RowWanted);
        down = true; finger = new Vector2(20f, 20f); Frame();
        Check("... a press off the row does not fly on", !TouchInput.IsPressed && DronePicks.WaitingForPress);
        down = false; Frame();
        Check("... still frozen, nothing taken", UpgradeQueue.ForcedHold && UpgradeQueue.Count == 2 && UpgradeQueue.Taken == 0);
        Tap(QueueKind.Chest); Finish();
        Check("one item taken and it lets go (the other stays)", !UpgradeQueue.ForcedHold && UpgradeQueue.Count == 1);
        Press();
        Check("... the press flies, costs nothing, damages nothing", TouchInput.IsPressed && score.pauseCounter == 0 && lastBlink == BlinkKind.Free);
        Lift();
        Check("the next lift freezes again while something waits: one item each time", UpgradeQueue.ForcedHold);
        Tap(QueueKind.Chest); Finish(); Press(); Lift();
        Check("... and never once the queue is empty: no endless freeze", UpgradeQueue.Count == 0 && !UpgradeQueue.ForcedHold && !DronePicks.WaitingForPress);
    }

    // ---- 5 ----------------------------------------------------------------------------------------------------------

    static float RunSlowMotion()
    {
        float scale = 1f, lowest = 1f;
        for (int i = 0; i < 120 && BossSlowMo.Running; i++) { scale = BossSlowMo.Step(Dt); if (BossSlowMo.Running) lowest = Mathf.Min(lowest, scale); }
        return scale;
    }

    static void SlowMotion()
    {
        // two walls in the scene ask in the same frame: the clock runs as long as the doc says, not half of it
        Fresh(3);
        int frame = 0;
        BossSlowMo.FrameOverride = () => frame;
        BossSlowMo.Begin();
        int frames = 0; bool same = true; float last = 1f, biggest = 0f;
        for (; frames < 400 && BossSlowMo.Running; frames++)
        {
            frame++;
            float a = BossSlowMo.Tick(Dt), b = BossSlowMo.Running ? BossSlowMo.Tick(Dt) : a;
            same &= a == b; biggest = Mathf.Max(biggest, Mathf.Abs(a - last)); last = a;
        }
        BossSlowMo.FrameOverride = null;
        Check("asked twice a frame it still lasts " + BossSlowMo.Seconds + " s (" + frames + " frames of " + Dt.ToString("0.000") + " s), both get the same scale, and the scale never jumps (biggest step " + biggest.ToString("0.00") + ")",
              Mathf.Abs(frames * Dt - BossSlowMo.Seconds) <= 2.5f * Dt && same && biggest < .2f);
        BossSlowMo.Reset();

        Check("the curve: 1 -> " + BossSlowMo.Slow + " in " + BossSlowMo.EaseInSeconds + " s, held, then down to the freeze or back to 1",
              Mathf.Approximately(BossSlowMo.ScaleAt(0f, true), 1f) && Mathf.Approximately(BossSlowMo.ScaleAt(.15f, true), .2f) && Mathf.Approximately(BossSlowMo.ScaleAt(.9f, false), .2f) &&
              Mathf.Approximately(BossSlowMo.ScaleAt(BossSlowMo.Seconds, true), 0f) && Mathf.Approximately(BossSlowMo.ScaleAt(BossSlowMo.Seconds, false), 1f));
        Fresh(3);
        BossSlowMo.Begin();
        int pauses = score.pauseCounter;
        Lift();
        Check("in the slow motion the ship cannot be hurt, and a lift is the game's", BossSlowMo.ShieldsShip && PauseBlink.GameFreePress);
        Press();
        Check("... and costs nothing", score.pauseCounter == pauses);
        Check("with nothing queued it ends at full speed", Mathf.Approximately(RunSlowMotion(), 1f) && !UpgradeQueue.Draining && !BossSlowMo.ShieldsShip);
        Fresh(3);
        Bank(0, 1, 0);
        BossSlowMo.Begin();
        float end = RunSlowMotion();
        Check("with something queued it ends in the freeze, the drain already running", end == 0f && UpgradeQueue.Draining && BossSlowMo.ShieldsShip && DronePicks.HoldsWorld);
    }

    // Runs the drain to its end; the pages in order as "source:title".
    static List<string> Drain(int frames = 900)
    {
        var pages = new List<string>();
        for (int i = 0; i < frames && UpgradeQueue.Draining; i++)
        {
            Frame();
            if (!DronePicks.IsOpen) continue;
            pages.Add(DronePicks.Source == PickSource.LevelUp ? "1card" : DronePicks.Source == PickSource.EliteChest ? "2chest" : "3vault");
            ClosePick();
        }
        return pages;
    }

    static void Drains()
    {
        Fresh();
        down = false;
        Check("a drain of nothing does not start", !UpgradeQueue.BeginDrain() && !UpgradeQueue.Draining);

        WithSeed(choiceSeed);
        Bank(1, 0, 0);
        Lift();
        UpgradeQueue.BeginDrain();
        var one = Drain();
        Check("a drain of one: one page, the beat, over, waiting for a press (" + string.Join(" ", one) + ")",
              one.Count >= 1 && !UpgradeQueue.Draining && UpgradeQueue.Count == 0 && UpgradeQueue.Beats == 1 && DronePicks.AwaitingResume);

        WithSeed(choiceSeed);
        Bank(8, 3, 1);
        int pauses = score.pauseCounter;
        Lift();
        UpgradeQueue.BeginDrain();
        var pages = Drain();
        string line = string.Join(" ", pages);
        int rank = 0; bool rising = true;
        foreach (var p in pages) { int r = p[0] - '0'; rising &= r >= rank; rank = r; }
        Check("a drain of twelve: everything opens, rising (" + line + ")", rising && !UpgradeQueue.Draining && UpgradeQueue.Count == 0 && UpgradeQueue.Beats == 1 &&
              pages.FindAll(p => p == "1card").Count == 8 && pages.FindAll(p => p == "2chest").Count == 3 && pages.FindAll(p => p == "3vault").Count == 1 && pages[pages.Count - 1].StartsWith("3"));
        Press();
        Check("... no pause spent, and the press that flies on does no damage", score.pauseCounter == pauses && lastBlink == BlinkKind.Free);

        // MANY LEVELS AFTER A BOSS STAY QUICK: the next cards are dealt as soon as the last item lands -- no box, no beat between
        WithSeed(choiceSeed);
        Bank(12, 0, 0);
        Lift();
        UpgradeQueue.BeginDrain();
        float longest = 0f, gap = 0f;
        int cardsUp = 0, openings = 0, beatsBetween = 0;
        for (int i = 0; i < 2000 && UpgradeQueue.Draining; i++)
        {
            Frame();
            openings = Mathf.Max(openings, DroneChestOpening.Playing);
            if (DronePicks.IsOpen)
            {
                if (cardsUp > 0) longest = Mathf.Max(longest, gap);
                cardsUp++; gap = 0f;
                ClosePick();
                beatsBetween += UpgradeQueue.Count > 0 ? UpgradeQueue.Beats : 0;
            }
            else if (UpgradeQueue.Count > 0) gap += Dt;
        }
        Check("twelve levels drain as twelve choices straight after each other (longest gap " + longest.ToString("0.00") + " s, the item's flight " + DronePicks.ResolveGap + " s), no box, one beat at the end",
              cardsUp == 12 && openings == 0 && beatsBetween == 0 && UpgradeQueue.Beats == 1 && longest <= DronePicks.ResolveGap + .15f);

        WithSeed(choiceSeed);
        var box = DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(1f, 2f, 0f));
        UpgradeQueue.BeginDrain();
        Check("a chest still on its way when the boss dies is not lost", DroneChestPickup.Alive == 0 && UpgradeQueue.Draining && UpgradeQueue.CountOf(QueueKind.Chest) == 1);
        Drain();
    }

    static WorldManager World()
    {
        var wm = new GameObject("~WorldManager").AddComponent<WorldManager>();
        wm.SendMessage("Awake");
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, wm.WorldDistance);
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(wm, true);
        return wm;
    }

    static int Planetfalls() { return Object.FindObjectsByType<Planetfall>(FindObjectsSortMode.None).Length; }

    static void OneLanding()
    {
        WithSeed(choiceSeed);
        var wm = World();
        Bank(2, 1, 1);
        Lift();
        UpgradeQueue.BeginDrain();
        typeof(BossEncounter).GetField("doneWorld", Stat).SetValue(null, WorldManager.CurrentIndex);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(wm, 0f);
        wm.EndLevel();
        Check("the gateway waits for the drain", wm.HoldingForRewards && !wm.PortalIsOpen && Planetfalls() == 0);
        bool early = false;
        for (int i = 0; i < 900 && UpgradeQueue.Draining; i++)
        {
            Frame();
            if (DronePicks.IsOpen) ClosePick();
            wm.StepHold(Dt);
            early |= UpgradeQueue.Draining && Planetfalls() > 0;
        }
        Press();
        for (int i = 0; i < 30; i++) wm.StepHold(Dt);
        wm.EndLevel();
        wm.StepHold(1f);
        Check("... and opens once, after it", !early && Planetfalls() == 1 && Liftoff.Live == null);
    }

    // ---- 6 ----------------------------------------------------------------------------------------------------------

    static void DeathAndRestart()
    {
        WithSeed(choiceSeed);
        Bank(1, 2, 0);
        Check("the death line counts the shut boxes", SoClose.Read(false, false, false, 10, 100, 0f).unopenedChests == 2);
        buttonClicks.playerDied = true;
        Lift(); Frame();
        Check("a death opens nothing and keeps the queue for a revive", !UpgradeQueue.Session && UpgradeQueue.Count == 3 && !UpgradeQueue.ForcedHold && !UpgradeQueue.HasDrain && !UpgradeQueue.BeginDrain());
        buttonClicks.playerDied = false;
        Check("... a revive has it", UpgradeQueue.Count == 3 && UpgradeQueue.Boxes == 2);
        ShotAtoms.BeginRun(3);
        Check("a new run starts empty", UpgradeQueue.Count == 0 && !UpgradeQueue.Session && !UpgradeQueue.Draining && !BossSlowMo.Running);
    }

    // RANDOM MODE (picked in the dock): everything takes itself in flight; only the boss's vault waits, for its pages.
    static void RandomOn()
    {
        WithSeed(choiceSeed);
        RandomMode.InRun = true;
        RunLevel.AddXp(RunLevel.Need(1));
        Check("Random Mode: nothing is banked for a level-up", !UpgradeQueue.Banking && UpgradeQueue.Count == 0 && UpgradeQueue.LevelPings == 0);
        int auto = DronePicks.AutoTaken;
        Press();
        Check("... it is taken the moment it is earned: no card, no hold", DronePicks.PendingCount == 0 && DronePicks.AutoTaken == auto + 1 && !DronePicks.IsOpen && !DronePicks.HoldsWorld);
        BossSlowMo.Begin();
        Check("... with nothing waiting the slow motion ends at full speed", Mathf.Approximately(RunSlowMotion(), 1f) && !UpgradeQueue.Draining);

        // a boss falls: the vault waits for its pages, and a level still owed takes itself inside them
        DroneChestPickup.OnBossDestroyed(Vector3.zero);
        DronePicks.Queue(PickSource.LevelUp);
        Check("the boss's vault waits for its pages", UpgradeQueue.CountOf(QueueKind.Vault) == 1 && UpgradeQueue.HasDrain);
        Lift();
        BossSlowMo.Begin();
        float end = RunSlowMotion();
        Check("the slow motion flows into the drain", end == 0f && UpgradeQueue.Draining);
        var pages = Drain();
        string line = string.Join(" ", pages);
        Check("the vault plays as pages, no level card ever asks, and it ends (" + line + ")",
              !UpgradeQueue.Draining && UpgradeQueue.Count == 0 && DronePicks.PendingCount == 0 && pages.Count > 0 && !line.Contains("card") && line.Contains("vault"));

        // the switch OFF does not take the pages away from Random Mode
        RandomMode.Selected = true;
        UpgradeQueue.Enabled = false;
        RandomMode.BeginRun();
        UpgradeQueue.BeginRun();
        Check("Random Mode has the boss's pages with the Upgrade Queue switched off too", UpgradeQueue.Active && !UpgradeQueue.Banking);
        UpgradeQueue.Enabled = true;
        RandomMode.Selected = false;
        RandomMode.InRun = false;
    }

    // Nothing from the queue opens over the revive card, and no row shows there.
    static void ReviveCard()
    {
        WithSeed(choiceSeed);
        Bank(1, 1, 0);
        Lift();
        DronePicks.Queue(PickSource.LevelUp);
        var card = typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true);
        card.Invoke(null, new object[] { true });
        try
        {
            Check("revive card up: no pick opens over it", !DronePicks.CanOpen && !DronePicks.TryOpen() && !DronePicks.IsOpen);
            Check("... no row, nothing to take from the queue, no forced hold", !UpgradeQueue.RowWanted && !UpgradeQueue.CanTake && !UpgradeQueue.Take(QueueKind.Chest) && !UpgradeQueue.ForcedHold);
        }
        finally { card.Invoke(null, new object[] { false }); }
        Check("... and once it is answered the pick may open", DronePicks.CanOpen);
    }

    // Two evolutions that share a drone, both ready at once: the box makes one, and the other is not left as a dead card.
    static void TwoEvolutions()
    {
        WithSeed(choiceSeed);
        var all = DroneTypes.ActiveCombos;
        int first = -1, second = -1;
        for (int i = 0; i < all.Length && first < 0; i++)
            for (int j = i + 1; j < all.Length; j++)
                if (all[i].a == all[j].a && all[i].b != all[j].b) { first = i; second = j; break; }
        Check("two recipes share a drone", first >= 0);
        if (first < 0) return;
        DroneBuild.BeginRun();
        bool set = DroneBuild.SetType(0, all[first].a, DroneTypes.MaxLevel) && DroneBuild.AddModule(0, all[first].b, DroneTypes.MaxLevel) &&
                   DroneBuild.AddModule(0, all[second].b, DroneTypes.MaxLevel);
        ulong ready = DronePickDeck.ReadyEvolutions();
        Check("both are ready on the one drone", set && (ready & (ready - 1UL)) != 0UL);
        DronePicks.QueueBox(PickSource.EliteChest, 2);
        Lift();
        int made = 0;
        for (int i = 0; i < 120; i++)
        {
            Frame();
            if (!DronePicks.IsOpen) continue;
            if (DronePicks.IsVault) foreach (var c in DronePicks.Cards) if (c.kind == PickKind.Combo) made++;
            ClosePick();
        }
        Check("the chest makes one of them on its page and nothing dead is left up (" + made + " made)",
              made == 1 && !DronePicks.IsOpen && DronePicks.PendingCount == 0 && (DroneBuild.Owns(all[first].type) != DroneBuild.Owns(all[second].type)));
    }

    // CHEST HAUL against the queue: a box banked shut holds 50 % more when it is opened, later in the same run, from the
    // row or as a drain page; a hauled vault drains to the end; Random Mode with both boosts still takes a
    // caught chest in flight.
    static void BoostSeams()
    {
        WithSeed(choiceSeed, 5);
        Boosters.SetRunHaulForTest(true);
        Bank(0, 1, 0);
        Lift();
        Tap(QueueKind.Chest);
        for (int i = 0; i < 200 && !DronePicks.IsOpen; i++) Frame();
        int fromRow = DronePicks.IsOpen && DronePicks.IsVault ? DronePicks.Cards.Length : 0;
        Finish(); Press();
        Check("CHEST HAUL: a banked chest opened from the row holds 3, not 2 (" + fromRow + ")", fromRow == 3);

        foreach (var box in new[] { (kind: PickSource.EliteChest, tier: BoxTier.Normal, want: 3), (kind: PickSource.BossVault, tier: BoxTier.Legendary, want: VaultLine.Most) })
        {
            WithSeed(choiceSeed, 5);
            Boosters.SetRunHaulForTest(true);
            UpgradeQueue.BankBox(box.kind, box.tier);
            Lift();
            UpgradeQueue.BeginDrain();
            int items = 0;
            for (int i = 0; i < 900 && UpgradeQueue.Draining; i++)
            {
                Frame();
                if (!DronePicks.IsOpen) continue;
                if (DronePicks.IsVault) items = Mathf.Max(items, DronePicks.Cards.Length);
                ClosePick();
            }
            Check("CHEST HAUL: the drain page of a " + box.tier + " " + box.kind + " holds " + box.want + " (" + items + ") and the drain ends",
                  items == box.want && !UpgradeQueue.Draining && UpgradeQueue.Count == 0);
        }

        WithSeed(choiceSeed, 5);
        RandomMode.InRun = true;
        Boosters.SetRunHaulForTest(true);
        Boosters.SetRunFindsForTest(true);
        int got = DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(1f, 2f, 0f)).GetComponent<DroneChestPickup>().Open(true);
        Check("Random Mode with both boosts: the caught chest is not banked and holds its hauled count (" + got + ")", got >= 3 && UpgradeQueue.Count == 0);
        RandomMode.InRun = false;
        Boosters.SetRunHaulForTest(false);
        Boosters.SetRunFindsForTest(false);
    }

    static void SwitchedOff()
    {
        Fresh(3, false);
        RunLevel.AddXp(RunLevel.Need(1));
        Check("switched off: a level-up queues its pick as before", UpgradeQueue.Count == 0 && DronePicks.PendingCount + (DronePicks.IsOpen ? 1 : 0) == 1 && TouchInput.UiHoldAlso == null);
        Frame();
        Check("... which opens in flight and holds the world", DronePicks.IsOpen && DronePicks.HoldsWorld);
        ClosePick();
        DroneChestPickup.Spawn(PickSource.EliteChest, new Vector3(0f, 1f, 0f)).GetComponent<DroneChestPickup>().Open();
        Check("... a chest opens where it is caught", UpgradeQueue.Count == 0 && DronePicks.PendingCount > 0);
        Fresh(0, false);
        Lift();
        Check("... no pauses: the world runs on", !DronePicks.WaitingForPress && !UpgradeQueue.ForcedHold && !UpgradeQueue.RowWanted);
        BossSlowMo.Begin();
        Check("... the boss's slow motion stays", Mathf.Approximately(RunSlowMotion(), 1f) && BossSlowMo.Begun > 0);
    }

    // ---- 7 ----------------------------------------------------------------------------------------------------------

    static FitDevice Device(string id)
    {
        var d = FitDevice.Find(id);
        if (d == null) Check("the device " + id + " exists", false);
        return d;
    }

    static Rect Pixels(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    // The game's own board on a device with a queue waiting; flying: the slim line with the badge, else the pause row.
    static FitScreen Screen(string id, bool flying, System.Action<ScreenFitRig, UpgradeQueueRunner> then)
    {
        var paused = ScreenFitScreens.Find("game-paused");
        return new FitScreen
        {
            id = id, scene = paused.scene, title = id, gameplayView = true, fullBleed = true,
            stage = rig =>
            {
                RunLevel.ForceForTests = true;
                UpgradeQueue.ForceOffForTests = false;
                UpgradeQueue.Enabled = true;
                clock = 100f;
                UpgradeQueue.ClockOverride = () => clock;
                TouchInput.PressedOverride = () => false;
                TouchInput.PositionOverride = () => new Vector2(-10f, -10f);
                paused.stage(rig);
                score.RunHasStarted = false;
                buttonClicks.playerDied = false;
                startMenu.youAreInTutorial = false;
                FirstFlightRamp.Reset();
                ShotAtoms.BeginRun(3);
                DronePicks.BeginRun();
                for (int i = 0; i < 2; i++) UpgradeQueue.BankLevel();
                if (rowItems > 1) for (int i = 0; i < 2; i++) UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Normal);
                if (rowItems > 2) UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Normal);
                score.RunHasStarted = true;
                score.pauseCounter = 3;
                // (a real hull, where a ship flies: the fit stage's stand-in has no art)
                var ship = GameObject.Find("~FitShip");
                var art = ShipHullArt.Rest(10);
                if (ship != null && art != null)
                {
                    var hull = ship.GetComponent<SpriteRenderer>();
                    hull.sprite = art; hull.sortingOrder = 0;
                    ship.transform.localScale = Vector3.one * (.9f / art.bounds.size.x);
                    ship.transform.position = new Vector3(0f, rig.WorldView.yMin + rig.WorldView.height * .22f, 0f);
                }
                ChestMonster.ShipForTests = ship != null ? ship.transform : null;
                if (flying)
                {
                    var mark = SceneUtil.FindAny("paused"); if (mark != null) mark.SetActive(false);
                    var hint = SceneUtil.FindAny("placeFingerHereText"); if (hint != null) hint.SetActive(false);
                }
                else
                {
                    // as in play: a pause swaps the scene's placeholder art for one of the bar glyphs (moveStarsBackground)
                    var mark = SceneUtil.FindAny("paused");
                    var glows = PausedOverlayAnim.Glows();
                    if (mark != null && glows.Length > 0) mark.GetComponent<SpriteRenderer>().sprite = glows[0];
                }
                var go = new GameObject("~UpgradeQueue");
                var runner = go.AddComponent<UpgradeQueueRunner>();
                Canvas.ForceUpdateCanvases();
                var bar = Object.FindFirstObjectByType<LevelBarHud>();
                var styler = Object.FindFirstObjectByType<HudStyler>();
                var hud = styler != null ? styler.GetComponent<ScoreHud>() : null;
                if (flying && hud != null)
                {
                    var flyingWas = ScoreHud.FlyingSource; var blockedWas = ScoreHud.FadeBlocked;
                    ScoreHud.FlyingSource = () => true; ScoreHud.FadeBlocked = () => false;
                    for (int i = 0; i < 40; i++) { hud.TickStatus(clock + i * .05f); hud.TickBoardFade(clock + i * .05f, .05f); }
                    ScoreHud.FlyingSource = flyingWas; ScoreHud.FadeBlocked = blockedWas;
                    Canvas.ForceUpdateCanvases();
                }
                if (bar != null) { bar.Refresh(clock, true); Canvas.ForceUpdateCanvases(); bar.Refresh(clock, true); }
                if (!flying)
                {
                    runner.Refresh(clock);
                    rig.Sync();
                    clock += 1f;
                    runner.Refresh(clock);
                }
                Canvas.ForceUpdateCanvases();
                rig.Sync();
                if (then != null) then(rig, runner);
            }
        };
    }

    static void Layout()
    {
        foreach (string id in Devices)
        {
            var device = Device(id);
            if (device == null) continue;
            string why = null;
            var shot = ScreenFitRunner.Run(Screen("upgrade-row", false, (rig, runner) =>
            {
                if (!runner.RowShown) { why = "no row"; return; }
                Rect row = runner.RowRect, safe = ScreenInfo.SafeArea;
                if (row.xMin < safe.xMin - 1f || row.xMax > safe.xMax + 1f || row.yMin < safe.yMin - 1f || row.yMax > safe.yMax + 1f) { why = "off the safe area " + row + " / " + safe; return; }
                if (UpgradeQueue.ChipCount != 3) { why = UpgradeQueue.ChipCount + " chips"; return; }
                var avoid = new List<KeyValuePair<string, Rect>>();
                var board = PickHudClear.Board();
                if (board != null) avoid.Add(new KeyValuePair<string, Rect>("the board", Pixels(board)));
                var buttons = new List<Rect>(); PauseQuickActions.ScreenRects(buttons);
                foreach (var b in buttons) avoid.Add(new KeyValuePair<string, Rect>("a top button", b));
                var hint = SceneUtil.FindAny("placeFingerHereText");
                if (hint != null) avoid.Add(new KeyValuePair<string, Rect>("the finger hint", Pixels(hint.transform as RectTransform)));
                var mark = SceneUtil.FindAny("paused");
                if (mark != null)
                {
                    avoid.Add(new KeyValuePair<string, Rect>("the pause mark", rig.PixelRect(mark.GetComponent<SpriteRenderer>())));
                    foreach (var word in mark.GetComponentsInChildren<Text>()) avoid.Add(new KeyValuePair<string, Rect>("PAUSED", rig.PixelRect(word.rectTransform)));
                }
                var ship = GameObject.Find("~FitShip");
                if (ship != null) avoid.Add(new KeyValuePair<string, Rect>("the ship", rig.PixelRect(ship.GetComponent<SpriteRenderer>())));
                foreach (var a in avoid) if (a.Value.Overlaps(row)) why = "over " + a.Key + " " + a.Value + " / " + row;
                // at the device's own scale: each button a finger or more, inside its tap, and the lot in the middle of the screen
                float finger48 = UiScale.MinTapPointsFor(ScreenInfo.IsIos) * UiScale.PxPerPoint;
                Rect seen = Rect.zero;
                var chips = runner.Ui.transform.Find("Row");
                for (int i = 0; i < UpgradeQueue.ChipCount; i++)
                {
                    if (UpgradeQueue.Chip(i).xMin < -1f || UpgradeQueue.Chip(i).xMax > device.w + 1f) why = "a chip off screen " + UpgradeQueue.Chip(i);
                    var plate = rig.PixelRect(chips.Find("Chip" + i + "/Plate") as RectTransform);
                    if (Mathf.Min(plate.width, plate.height) < finger48 - 1f) why = "a button under a finger " + plate.size + " / " + finger48;
                    if (!UpgradeQueue.Chip(i).Overlaps(plate) || !UpgradeQueue.Chip(i).Contains(plate.center)) why = "a button outside its tap " + plate + " / " + UpgradeQueue.Chip(i);
                }
                foreach (var g in chips.GetComponentsInChildren<Graphic>())
                {
                    if (!(g is Image) || !g.enabled || ((Image)g).preserveAspect) continue;   // (the plates and the title: the block's edges)
                    var r = rig.PixelRect(g.rectTransform);
                    seen = seen.width <= 0f ? r : Rect.MinMaxRect(Mathf.Min(seen.xMin, r.xMin), Mathf.Min(seen.yMin, r.yMin), Mathf.Max(seen.xMax, r.xMax), Mathf.Max(seen.yMax, r.yMax));
                }
                if (Mathf.Abs(seen.center.x - device.w * .5f) > 2f) why = "off the middle " + seen;
                Rect lane = TopBand.LaneRect(safe, ScreenInfo.Size);
                if (seen.xMin < lane.xMin - 1f || seen.xMax > lane.xMax + 1f) why = "over a side rail " + seen + " / " + lane;
                // the chests' "x2": clear of its plate's edge and of the name under it
                int counted = 0;
                for (int i = 0; i < UpgradeQueue.ChipCount; i++)
                {
                    var count = chips.Find("Chip" + i + "/Count").GetComponent<Text>();
                    var label = chips.Find("Chip" + i + "/Label").GetComponent<Text>();
                    if (!count.text.StartsWith("x")) continue;
                    counted++;
                    var plate = rig.PixelRect(chips.Find("Chip" + i + "/Plate") as RectTransform);
                    var box = rig.PixelRect(count.rectTransform);
                    var name = rig.PixelRect(label.rectTransform);
                    float unit = box.width / count.rectTransform.rect.width;
                    float right = box.center.x + count.preferredWidth * unit * .5f, low = box.center.y - count.fontSize * .36f * unit;
                    float nameTop = name.center.y + label.fontSize * .36f * unit;
                    if (plate.xMax - right < 16f * unit) why = count.text + " on the plate's edge " + right + " / " + plate.xMax;
                    if (low - nameTop < 16f * unit) why = count.text + " on the name " + low + " / " + nameTop;
                }
                if (counted == 0) why = "no count to measure";
            }), device, null, 0);
            Check(id + ": the pause row is on the safe area, clear of the board, the top buttons, the finger hint and the ship" + (why != null ? " (" + why + ")" : ""), shot.error == null && why == null);

            why = null;
            shot = ScreenFitRunner.Run(Screen("upgrade-badge", true, (rig, runner) =>
            {
                var bar = Object.FindFirstObjectByType<LevelBarHud>();
                if (bar == null || bar.Badge == null || !bar.Badge.Shown) { why = "no badge on the slim line"; return; }
                Rect badge = Rect.zero; bool any = false;
                foreach (var g in bar.Badge.Root.GetComponentsInChildren<Graphic>())
                {
                    if (!g.enabled) continue;
                    var r = Pixels(g.rectTransform);
                    var t = g as Text;
                    if (t != null) r.xMax = Mathf.Min(r.xMax, r.xMin + t.preferredWidth * g.canvas.scaleFactor);
                    badge = any ? Rect.MinMaxRect(Mathf.Min(badge.xMin, r.xMin), Mathf.Min(badge.yMin, r.yMin), Mathf.Max(badge.xMax, r.xMax), Mathf.Max(badge.yMax, r.yMax)) : r;
                    any = true;
                }
                Rect line = Pixels(bar.Back.rectTransform), safe = ScreenInfo.SafeArea;
                if (badge.xMin < safe.xMin - 1f || badge.xMax > safe.xMax + 1f) why = "off screen " + badge;
                if (line.xMax > badge.xMin + 1f) why = "over the bar " + line + " / " + badge;
                var styler = Object.FindFirstObjectByType<HudStyler>();
                var hud = styler != null ? styler.GetComponent<ScoreHud>() : null;
                if (hud == null) { why = "no HUD"; return; }
                if (hud.UltimateLamp != null && hud.UltimateLamp.isActiveAndEnabled && Pixels(hud.UltimateLamp.rectTransform).Overlaps(badge)) why = "over ULT";
                if (hud.PausesText != null && Pixels(hud.PausesText.rectTransform).Overlaps(badge)) why = "over the pauses";
                if (hud.PauseWindowPlate != null && hud.PauseWindowPlate.enabled && Pixels(hud.PauseWindowPlate.rectTransform).Overlaps(badge)) why = "over KILLS x2";
                if (bar.Back.rectTransform.rect.width < 20f) why = "the bar squeezed to " + bar.Back.rectTransform.rect.width;
            }), device, null, 0);
            Check(id + ": the badge sits at the end of the slim line, clear of the bar, the pauses, ULT and KILLS x2" + (why != null ? " (" + why + ")" : ""), shot.error == null && why == null);
        }
    }

    // What the player sees of the row (its words, plates and icons together), in screen pixels from the screen's corner.
    static Rect Seen(UpgradeQueueRunner runner)
    {
        Canvas.ForceUpdateCanvases();
        var canvas = (RectTransform)runner.Ui.transform;
        var row = canvas.Find("Row");
        float sf = Mathf.Max(runner.Ui.scaleFactor, .0001f);
        Rect all = Rect.zero; bool any = false;
        var four = new Vector3[4];
        if (row == null || !row.gameObject.activeSelf) return all;
        foreach (var g in row.GetComponentsInChildren<Graphic>())
        {
            if (!g.enabled || g.color.a <= 0f) continue;
            var box = g.rectTransform.rect;
            var text = g as Text;
            var image = g as Image;
            if (text != null)
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                box = new Rect(box.center.x - text.preferredWidth * .5f, box.y, text.preferredWidth, box.height);   // (middle-centred words)
            }
            else if (image != null && image.preserveAspect && image.sprite != null)
            {
                float k = Mathf.Min(box.width / image.sprite.rect.width, box.height / image.sprite.rect.height);
                var size = image.sprite.rect.size * k;
                box = new Rect(box.center - size * .5f, size);
            }
            four[0] = new Vector3(box.xMin, box.yMin); four[1] = new Vector3(box.xMin, box.yMax);
            four[2] = new Vector3(box.xMax, box.yMax); four[3] = new Vector3(box.xMax, box.yMin);
            foreach (var corner in four)
            {
                Vector3 p = canvas.InverseTransformPoint(g.rectTransform.TransformPoint(corner));
                var at = new Vector2((p.x - canvas.rect.xMin) * sf, (p.y - canvas.rect.yMin) * sf);
                all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, at.x), Mathf.Min(all.yMin, at.y), Mathf.Max(all.xMax, at.x), Mathf.Max(all.yMax, at.y)) : new Rect(at, Vector2.zero);
                any = true;
            }
        }
        return all;
    }

    static readonly (int w, int h)[] Sizes = { (1080, 2520), (948, 1048), (480, 854), (720, 1280), (1100, 800) };

    static void Refresh(UpgradeQueueRunner runner, int frames = 4)
    {
        // (the canvas takes a new screen's scale first, as it has by the next frame in play)
        for (int i = 0; i < frames; i++) { clock += Dt; Canvas.ForceUpdateCanvases(); runner.Refresh(clock); }
    }

    // A lift: the finger down (the row goes), then up again, and the row long enough to have settled and armed.
    static void Relift(UpgradeQueueRunner runner)
    {
        down = true; Refresh(runner, 1);
        down = false; Refresh(runner);
        clock += 1f; Refresh(runner, 2);
    }

    // THE ROW IS ALWAYS IN THE MIDDLE OF THE SCREEN (user: "it sometimes goes to left of the screen"), whatever waits, wherever
    // the ship was left, however the screen or the camera change under it.
    static void Centred()
    {
        Fresh();
        var cam = Camera.main;
        var ship = ChestMonster.Ship;
        var mark = new GameObject("paused", typeof(SpriteRenderer));
        mark.GetComponent<SpriteRenderer>().sprite = PausedOverlayAnim.Glows()[0];
        var runner = new GameObject("~UpgradeQueue").AddComponent<UpgradeQueueRunner>();
        var wrong = new List<string>();
        var covered = new List<string>();
        int cases = 0;
        float worst = 0f;
        RenderTexture target = null;
        System.IDisposable screen = null;
        System.Action<int, int, Rect> device = (w, h, safe) =>
        {
            if (screen != null) screen.Dispose();
            screen = ScreenInfo.Override(w, h, safe);
            cam.targetTexture = null;
            if (target != null) Object.DestroyImmediate(target);
            target = new RenderTexture(w, h, 16);
            cam.targetTexture = target;
        };
        System.Action<string> measure = what =>
        {
            cases++;
            var seen = Seen(runner);
            if (seen.width <= 0f) { wrong.Add(what + ": no row"); return; }
            float off = seen.center.x - ScreenInfo.Width * .5f;
            worst = Mathf.Max(worst, Mathf.Abs(off));
            var lane = TopBand.LaneRect(ScreenInfo.SafeArea, ScreenInfo.Size);
            if (Mathf.Abs(off) > 2f || seen.xMin < lane.xMin - 1f || seen.xMax > lane.xMax + 1f) wrong.Add(what + ": " + off.ToString("0") + " px off the middle, " + seen + " in the lane " + lane);
        };
        System.Action<int, int, int> bank = (levels, chests, vaults) => { UpgradeQueue.BeginRun(); Bank(levels, chests, vaults); };
        try
        {
            // every set of kinds, at one, a few and a great many of each
            foreach (var size in Sizes)
            {
                device(size.w, size.h, new Rect(0, 0, size.w, size.h));
                for (int set = 1; set < 8; set++)
                    foreach (int n in new[] { 1, 2, 3, 10, 99 })
                    {
                        bank((set & 1) != 0 ? n : 0, (set & 2) != 0 ? n : 0, (set & 4) != 0 ? n : 0);
                        Relift(runner);
                        measure(size.w + "x" + size.h + " set " + set + " of " + n);
                    }
            }
            device(1080, 2520, new Rect(0, 0, 1080, 2424));
            for (int n = 1; n <= 99; n++) { bank(n, n % 4, n % 3); Relift(runner); measure("count " + n); }

            // wherever the ship was left when the finger lifted, on a camera moved and zoomed
            bank(2, 2, 1);
            foreach (var size in Sizes)
            {
                device(size.w, size.h, new Rect(0, 0, size.w, size.h));
                foreach (float zoom in new[] { 5f, 7f })
                    foreach (float pan in new[] { -.6f, 0f, .6f })
                    {
                        cam.orthographicSize = zoom;
                        cam.transform.position = new Vector3(pan, 0f, -10f);
                        foreach (float x in new[] { -2.3f, -1.2f, 0f, 1.2f, 2.3f })
                            foreach (float y in new[] { -3.8f, -2f, -.5f, .6f, 1.4f, 2.4f, 3.4f })
                            {
                                ship.position = new Vector3(x, y, 0f);
                                Relift(runner);
                                string at = size.w + "x" + size.h + " zoom " + zoom + " pan " + pan + " ship " + x + "," + y;
                                measure(at);
                                Vector2 c = cam.WorldToScreenPoint(ship.position);
                                float unit = Mathf.Abs(cam.WorldToScreenPoint(ship.position + Vector3.right).x - c.x);
                                if (Seen(runner).Overlaps(new Rect(c.x - unit * .4f, c.y - unit * .4f, unit * .8f, unit * .8f))) covered.Add(at + " " + Seen(runner));
                            }
                    }
            }
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            ship.position = new Vector3(1.6f, .6f, 0f);

            // one opened: the row that is left
            foreach (var size in Sizes)
            {
                device(size.w, size.h, new Rect(0, 0, size.w, size.h));
                bank(2, 2, 1);
                Relift(runner);
                while (UpgradeQueue.Count > 1)
                {
                    var kind = UpgradeQueue.At(UpgradeQueue.Count - 1).kind;
                    UpgradeQueue.Take(kind);
                    for (int i = 0; i < 80 && UpgradeQueue.Session; i++) { clock += Dt; UpgradeQueue.Tick(); DronePicks.TryOpen(); if (DronePicks.IsOpen) ClosePick(); }
                    Refresh(runner);
                    if (UpgradeQueue.Count > 0) measure(size.w + "x" + size.h + " after a " + kind + " was opened, " + UpgradeQueue.Count + " left");
                }
            }

            // fold and unfold, and safe areas, with the row already up
            bank(3, 2, 1);
            device(1080, 2520, new Rect(0, 0, 1080, 2520));
            Relift(runner);
            foreach (var turn in new[]
            {
                (948, 1048, new Rect(0, 0, 948, 1048)), (1080, 2520, new Rect(0, 0, 1080, 2424)), (948, 1048, new Rect(0, 0, 948, 980)),
                (1080, 2520, new Rect(60, 40, 960, 2380)), (1080, 2520, new Rect(0, 0, 990, 2424)), (1080, 2520, new Rect(90, 0, 990, 2424)),
                (1100, 800, new Rect(80, 0, 1020, 800)), (480, 854, new Rect(0, 0, 480, 854)),
            })
            {
                device(turn.Item1, turn.Item2, turn.Item3);
                Refresh(runner);
                measure("relaid at " + turn.Item1 + "x" + turn.Item2 + " safe " + turn.Item3);
            }

            // the DRONES panel opens over it and closes again
            device(1080, 2520, new Rect(0, 0, 1080, 2520));
            Relift(runner);
            var panel = new GameObject("~DronePanel").AddComponent<PauseDronePanel>();
            panel.SendMessage("OnEnable");
            panel.StepForTest(true, new Vector2(540f, 700f), .5f);
            Refresh(runner);
            bool hidden = !runner.RowShown;
            for (int i = 0; i < 10; i++) panel.StepForTest(false, new Vector2(540f, 700f), .2f);
            Refresh(runner);
            measure("after the drone panel closed");
            Check("the row makes way for the DRONES panel", hidden && runner.RowShown);
            Object.DestroyImmediate(panel.gameObject);
        }
        finally
        {
            cam.targetTexture = null;
            if (target != null) Object.DestroyImmediate(target);
            if (screen != null) screen.Dispose();
            Object.DestroyImmediate(runner.gameObject);
        }
        Check("the pause row is in the middle of the screen in all " + cases + " cases, worst " + worst.ToString("0") + " px off" +
              (wrong.Count > 0 ? " (" + wrong.Count + " wrong: " + string.Join(" | ", wrong.GetRange(0, Mathf.Min(4, wrong.Count)).ToArray()) + ")" : ""), wrong.Count == 0);
        Check("... and never over the ship" + (covered.Count > 0 ? " (" + covered.Count + ": " + string.Join(" | ", covered.GetRange(0, Mathf.Min(3, covered.Count)).ToArray()) + ")" : ""), covered.Count == 0);
    }

    // EVERY BUTTON IS WHOLLY A BUTTON: all of it claimed, and no tap on it ever flies on. (Its size at a device's own scale:
    // Layout.)
    static void RowTaps()
    {
        foreach (var size in Sizes)
        {
            using var screen = ScreenInfo.Override(size.w, size.h, new Rect(0, 0, size.w, size.h));
            string why = null;
            for (int kinds = 1; kinds <= 3; kinds++)
            {
                Fresh();
                var runner = new GameObject("~UpgradeQueue").AddComponent<UpgradeQueueRunner>();
                Bank(1, kinds > 1 ? 1 : 0, kinds > 2 ? 1 : 0);
                down = false; Refresh(runner);
                var row = runner.Ui.transform.Find("Row");
                var canvas = (RectTransform)runner.Ui.transform;
                float sf = Mathf.Max(runner.Ui.scaleFactor, .0001f);
                int pauses = score.pauseCounter;
                for (int i = 0; i < kinds; i++)
                {
                    var plate = row.Find("Chip" + i + "/Plate") as RectTransform;
                    if (plate == null) { why = "no plate"; break; }
                    var four = new Vector3[4];
                    plate.GetWorldCorners(four);
                    Vector3 lo = canvas.InverseTransformPoint(four[0]), hi = canvas.InverseTransformPoint(four[2]);
                    float s = plate.parent.localScale.x;   // (measured as it rests, not mid pulse)
                    Vector2 mid = new Vector2(((lo.x + hi.x) * .5f - canvas.rect.xMin) * sf, ((lo.y + hi.y) * .5f - canvas.rect.yMin) * sf);
                    Vector2 half = new Vector2(hi.x - lo.x, hi.y - lo.y) * (.5f * sf / Mathf.Max(.01f, s));
                    foreach (var at in new[] { mid, mid + new Vector2(half.x - 2f, half.y - 2f), mid - new Vector2(half.x - 2f, half.y - 2f) })
                        if (!UpgradeQueue.Chip(i).Contains(at)) why = "a corner of the plate outside its tap " + at + " / " + UpgradeQueue.Chip(i);
                    // a tap on it before and after the row is armed: never a flight press
                    finger = mid; down = true;
                    if (TouchInput.IsPressed) why = "a tap on a button flew on";
                    UpgradeQueue.TickPress(TouchInput.UiHeld, finger);
                    down = false; bool gone = TouchInput.IsPressed;
                    finger = new Vector2(-10f, -10f);
                    if (score.pauseCounter != pauses || DronePicks.IsOpen) why = "an early tap did something";
                    if (i == kinds - 1) UpgradeQueue.HideChips();
                }
                Object.DestroyImmediate(runner.gameObject);
            }
            Check(size.w + "x" + size.h + ": all of each button is its tap, and a tap never flies on" + (why != null ? " (" + why + ")" : ""), why == null);
        }
    }

    static int rowItems = 3;   // how many kinds wait on the staged row (1: levels; 2: and chests; 3: and the vault)

    // The row with one, two and three kinds, on every test size, over Space, Frost and Desert.
    static void RowStills(string dir)
    {
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var world in new[] { (0, "space"), (1, "frost"), (6, "desert") })
                foreach (string id in Devices)
                {
                    var device = Device(id);
                    if (device == null) continue;
                    for (int n = 1; n <= 3; n++)
                    {
                        rowItems = n;
                        ScreenFitScreens.PausedWorld = world.Item1;
                        ScreenFitRunner.Run(Screen("upgrade-row", false, null), device, Path.Combine(dir, world.Item2 + "-" + id + "-" + n + ".png"), 0);
                    }
                }
        }
        finally { rowItems = 3; ScreenFitScreens.PausedWorld = -1; }
        // a normal and an EPIC elite chest's page, and a boss drain with three levels waiting (one choice after another)
        foreach (string id in new[] { "flip7-1080x2520", "flip7-cover-948x1048" })
        {
            var device = Device(id);
            if (device == null) continue;
            Shoot(device, Path.Combine(dir, "chest-normal-" + id + ".png"), Page(false, 0, 0));
            Shoot(device, Path.Combine(dir, "chest-epic-" + id + ".png"), Page(false, 0, 0, BoxTier.Elite));
            for (int i = 0; i < 3; i++) Shoot(device, Path.Combine(dir, "drain3-" + id + "-" + i + ".png"), Page(true, i, 3));
        }
    }

    static void Stills(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (string id in new[] { "flip7-1080x2520", "flip7-cover-948x1048", "and-480x854" })
        {
            var device = Device(id);
            if (device == null) continue;
            ScreenFitRunner.Run(Screen("upgrade-row", false, null), device, Path.Combine(dir, "row-" + id + ".png"), 0);
            ScreenFitRunner.Run(Screen("upgrade-badge", true, null), device, Path.Combine(dir, "badge-" + id + ".png"), 0);
        }
        foreach (string id in new[] { "flip7-1080x2520", "flip7-cover-948x1048" })
        {
            var device = Device(id);
            if (device == null) continue;
            // a chest opened from the row: the box shaking and breaking, then its rewards
            float[] times = { .1f, .45f, .72f, 1.05f };
            for (int i = 0; i < times.Length; i++) Shoot(device, Path.Combine(dir, "row-chest-" + id + "-" + i + ".png"), Opening(PickSource.EliteChest, times[i]));
            Shoot(device, Path.Combine(dir, "row-chest-" + id + "-4.png"), Page(false, 0, 0));
            // the boss drain: two level choices, a chest's box and page, the vault's box and page
            Shoot(device, Path.Combine(dir, "drain-" + id + "-0.png"), Page(true, 0, 2));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-1.png"), Page(true, 1, 2));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-2.png"), Opening(PickSource.EliteChest, .72f));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-3.png"), Page(true, 2, 2));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-4.png"), Opening(PickSource.BossVault, 1.3f));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-5.png"), Page(true, 3, 2));
        }
    }

    static void Shoot(FitDevice device, string path, System.Action<ScreenFitRig, UpgradeQueueRunner> then)
    {
        DroneChestOpening.ResetForRun();
        var shot = ScreenFitRunner.Run(Screen("upgrade-still", true, then), device, path, 0);
        if (shot.error != null) Check("still " + Path.GetFileName(path) + ": " + shot.error, false);
    }

    static System.Action<ScreenFitRig, UpgradeQueueRunner> Opening(PickSource source, float t)
    {
        return (rig, runner) =>
        {
            var o = DroneChestOpening.Play(source, ChestMonster.ShipForTests.position + Vector3.up * 2f,
                                           source == PickSource.BossVault ? DroneChestPickup.VaultUnits : DroneChestPickup.ChestUnits, null, BoxTier.Normal, false);
            if (o != null) o.Step(t);
            Canvas.ForceUpdateCanvases();
            rig.Sync();
        };
    }

    // The `page`th card screen of a drain (drain: all of a boss's payday; else one chest opened from the row).
    static System.Action<ScreenFitRig, UpgradeQueueRunner> Page(bool drain, int page, int levels, BoxTier tier = BoxTier.Normal)
    {
        return (rig, runner) =>
        {
            Squad();
            UpgradeQueue.BeginRun();
            DronePicks.BeginRun();
            DroneChestPickup.BoxesGift = true;
            DronePicks.Roll = Seeded(choiceSeed > 0 ? choiceSeed : 5);
            if (drain)
            {
                score.RunHasStarted = false;
                for (int i = 0; i < levels; i++) UpgradeQueue.BankLevel();
                score.RunHasStarted = true;
                UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Rare);
                UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Elite);
                UpgradeQueue.BeginDrain();
            }
            else
            {
                UpgradeQueue.BankBox(PickSource.EliteChest, tier);
                UpgradeQueue.Take(QueueKind.Chest);
            }
            int seen = 0;
            for (int i = 0; i < 200 && (UpgradeQueue.Draining || UpgradeQueue.Session); i++)
            {
                clock += Dt;
                UpgradeQueue.Tick();
                DronePicks.TryOpen();
                if (!DronePicks.IsOpen) continue;
                if (seen++ == page) break;
                ClosePick();
            }
            runner.Refresh(clock);
            if (DronePicks.IsOpen)
            {
                var picks = new GameObject("~DronePickRunner").AddComponent<DronePickRunner>();
                picks.Tick();
                rig.Sync();
                foreach (var v in Object.FindObjectsByType<DronePickView>(FindObjectsSortMode.None)) if (v.Shown) { v.Snap(); rig.Sync(); v.Layout(); v.Snap(); }
                foreach (var v in Object.FindObjectsByType<DroneVaultLineView>(FindObjectsSortMode.None)) if (v.Shown) { v.Snap(); rig.Sync(); v.Layout(); v.Snap(); }
            }
            Canvas.ForceUpdateCanvases();
            rig.Sync();
        };
    }
}
