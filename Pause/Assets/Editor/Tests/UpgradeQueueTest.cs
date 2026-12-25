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
            SmallUpgrades();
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
            string stills = System.Environment.GetEnvironmentVariable("PAUSE_UPGRADEQUEUE_STILLS");
            if (!string.IsNullOrEmpty(stills)) Stills(stills);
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
        else if (DronePicks.IsOffer) DronePicks.AcceptOffer();
        else if (DronePicks.IsGift) DronePicks.CollectGift();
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

    // Levels that wait: banked while nothing may settle (before the run), so their cards are dealt when opened or settled.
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
            if (UpgradeQueue.IsSmall(cards) == small) return seed;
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

    // How often a level-up is small in a run that takes its cards at random (the deal as it is: printed, not judged).
    static void Measure()
    {
        const int runs = 200, levels = 30;
        int[] small = new int[3], all = new int[3];
        for (int run = 0; run < runs; run++)
        {
            Fresh(3, true, 1000 + run);
            DroneSquad.CollectCore(DroneMode.Straight);
            var roll = Seeded(5000 + run);
            for (int p = 0; p < levels; p++)
            {
                PickCard[] cards; PickRarity[] rarities; bool dust;
                DronePicks.DealLevel(out cards, out rarities, out dust);
                int third = Mathf.Min(2, p / 10);
                all[third]++;
                if (UpgradeQueue.IsSmall(cards)) small[third]++;
                DronePickDeck.Apply(cards[Mathf.Min(cards.Length - 1, Mathf.FloorToInt(roll() * cards.Length))]);
            }
        }
        Debug.Log("[UPQUEUE] MEASURE level-ups that apply themselves: levels 1-10 " + small[0] + "/" + all[0] + ", 11-20 " + small[1] + "/" + all[1] + ", 21-30 " + small[2] + "/" + all[2]);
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

    static void SmallUpgrades()
    {
        Measure();
        choiceSeed = Seed(false); smallSeed = Seed(true);
        Check("a squad of six deals both kinds of level (seeds " + choiceSeed + " / " + smallSeed + ")", choiceSeed > 0 && smallSeed > 0);

        var plain = new PickCard { kind = PickKind.LevelUp, from = 1, to = 2 };
        var jump = new PickCard { kind = PickKind.LevelUp, from = 1, to = 3 };
        var fresh = new PickCard { kind = PickKind.NewType, to = 1 };
        Check("small = every card a plain +1; a new drone, a jump or an empty hand waits",
              UpgradeQueue.IsSmall(new[] { plain, plain, plain }) && !UpgradeQueue.IsSmall(new[] { plain, jump }) && !UpgradeQueue.IsSmall(new[] { plain, fresh }) && !UpgradeQueue.IsSmall(new PickCard[0]));

        WithSeed(choiceSeed);
        PickCard[] dealt; PickRarity[] rarities; bool dust;
        DronePicks.DealLevel(out dealt, out rarities, out dust);
        WithSeed(choiceSeed);
        RunLevel.AddXp(RunLevel.Need(1));
        Frame();
        bool same = UpgradeQueue.Count == 1 && UpgradeQueue.At(0).Dealt && UpgradeQueue.At(0).cards.Length == dealt.Length;
        for (int i = 0; same && i < dealt.Length; i++) same = UpgradeQueue.At(0).cards[i].kind == dealt[i].kind && UpgradeQueue.At(0).cards[i].type == dealt[i].type && UpgradeQueue.At(0).cards[i].to == dealt[i].to;
        Check("a level-up with a real choice waits, its cards the deal's own", same);
        Check("... and nothing stops: no pick, the world not held, the finger still flying", !DronePicks.IsOpen && !DronePicks.HoldsWorld && DronePicks.PendingCount == 0 && TouchInput.IsPressed && UpgradeQueue.LevelPings == 1);

        WithSeed(smallSeed, 3, true);
        int before = DroneBuild.Picks;
        RunLevel.AddXp(RunLevel.Need(1));
        Frame();
        Check("a level-up of plain levels takes itself in flight", UpgradeQueue.Count == 0 && UpgradeQueue.SmallTaken == 1 && DroneBuild.Picks == before + 1 && !DronePicks.IsOpen && !DronePicks.HoldsWorld);

        WithSeed(choiceSeed);
        Bank(2, 0, 0);
        UpgradeQueue.Settle();
        Check("only the front level is dealt while it waits", UpgradeQueue.Count == 2 && UpgradeQueue.At(0).Dealt && !UpgradeQueue.At(1).Dealt);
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
        UpgradeQueue.Settle();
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
        Check("a finger on a chip before the row is armed flies", TouchInput.IsPressed && !UpgradeQueue.Pressing);
        Frame(); down = false; Frame(); Frame();
        Check("... and takes nothing", UpgradeQueue.Taken == 0 && UpgradeQueue.Count == 2);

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
        UpgradeQueue.Settle();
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
            pages.Add((DronePicks.Source == PickSource.LevelUp ? (DronePicks.IsVault ? "0small" : "1card") : DronePicks.Source == PickSource.EliteChest ? "2chest" : "3vault") + (DronePicks.IsOffer ? "?" : ""));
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
        // (an evolution's offer may come between a box's pages: it is the box's own)
        int rank = 0; bool rising = true;
        foreach (var p in pages)
        {
            if (p.EndsWith("?")) continue;
            int r = p[0] - '0';
            if (r == 0) { rising &= rank <= 1; continue; }   // (plain levels dealt after a choice go up with it)
            rising &= r >= rank; rank = r;
        }
        Check("a drain of twelve: everything opens, rising (" + line + ")", rising && !UpgradeQueue.Draining && UpgradeQueue.Count == 0 && UpgradeQueue.Beats == 1 &&
              pages.FindAll(p => p == "2chest").Count == 3 && pages.FindAll(p => p == "3vault").Count >= 1 && pages[pages.Count - 1].StartsWith("3"));
        Press();
        Check("... no pause spent, and the press that flies on does no damage", score.pauseCounter == pauses && lastBlink == BlinkKind.Free);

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

    // Two evolutions that share a drone, both ready at once: after the first is taken the second is dropped, never a card
    // whose TAKE cannot work.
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
        typeof(DronePicks).GetMethod("QueueNewEvolutions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            .Invoke(null, new object[] { 0UL, PickSource.EliteChest });
        int offered = DronePicks.PendingCount;
        Lift();
        for (int i = 0; i < 120; i++) { Frame(); if (DronePicks.IsOpen) ClosePick(); }
        Check("two offers were queued; one is taken and no dead card is left up (" + offered + " offered)",
              offered == 2 && !DronePicks.IsOpen && DronePicks.PendingCount == 0 && (DroneBuild.Owns(all[first].type) || DroneBuild.Owns(all[second].type)));
    }

    // CHEST HAUL against the queue: a box banked shut holds 50 % more when it is opened, later in the same run, from the
    // row or as a drain page; a hauled vault's two pages drain to the end; Random Mode with both boosts still takes a
    // caught chest in flight.
    static void BoostSeams()
    {
        WithSeed(choiceSeed, 5);
        Boosters.SetRunHaulForTest(true);
        Bank(0, 1, 0);
        Lift();
        Tap(QueueKind.Chest);
        int fromRow = DronePicks.PendingCount + (DronePicks.IsOpen ? 1 : 0);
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
                for (int i = 0; i < 2; i++) UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Normal);
                UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Normal);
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
                var ship = GameObject.Find("~FitShip");
                if (ship != null) avoid.Add(new KeyValuePair<string, Rect>("the ship", rig.PixelRect(ship.GetComponent<SpriteRenderer>())));
                foreach (var a in avoid) if (a.Value.Overlaps(row)) why = "over " + a.Key + " " + a.Value + " / " + row;
                for (int i = 0; i < UpgradeQueue.ChipCount; i++)
                    if (UpgradeQueue.Chip(i).xMin < -1f || UpgradeQueue.Chip(i).xMax > device.w + 1f) why = "a chip off screen " + UpgradeQueue.Chip(i);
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
            Shoot(device, Path.Combine(dir, "row-chest-" + id + "-4.png"), Page(false, 0, 0, false));
            // the boss drain: the plain levels on one page, a choice, a chest's box and page, the vault's box and page
            Shoot(device, Path.Combine(dir, "drain-" + id + "-0.png"), Page(true, 0, 4, true));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-1.png"), Page(true, 0, 1, false));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-2.png"), Opening(PickSource.EliteChest, .72f));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-3.png"), Page(true, 1, 1, false));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-4.png"), Opening(PickSource.BossVault, 1.3f));
            Shoot(device, Path.Combine(dir, "drain-" + id + "-5.png"), Page(true, 2, 1, false));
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
    static System.Action<ScreenFitRig, UpgradeQueueRunner> Page(bool drain, int page, int levels, bool plain)
    {
        return (rig, runner) =>
        {
            Squad();
            if (plain) FillSockets();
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
                UpgradeQueue.BankBox(PickSource.EliteChest, BoxTier.Normal);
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
