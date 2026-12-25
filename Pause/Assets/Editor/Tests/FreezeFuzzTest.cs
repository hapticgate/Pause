using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// NO BOSS KILL LEAVES THE WORLD STOPPED (docs/upgrade-queue.md). The perf soak found the world held for minutes after a
// boss vault: a finger that stayed down was never taken for HOLD TO FLY. The two ways there are checked by name, then
// KILLS boss kills are flown over every world with random queues and a random player, each ending with the world flying
// again and exactly one way on.
public static class FreezeFuzzTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FREEZE] PASS  " : "[FREEZE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    const float Dt = 1f / 30f;
    public const int Kills = 208;   // 26 a world

    static float clock;
    static bool down;
    static Vector2 finger;
    static score board;
    static moveBackGround ground;
    static DronePickRunner picks;
    static UpgradeQueueRunner row;
    static WorldManager worlds;
    static System.Random rng;
    static string trace;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            clock = 100f;
            HeldThroughTheVault();
            PressedInTheBeat();
            SafetyNet();
            LeftAlone();
            HeldOverTheCards();
            Fuzz();
        }
        finally
        {
            Gone();
            UpgradeQueue.ForceOffForTests = true;
            UpgradeQueue.ClockOverride = null;
            DronePicks.ClockForTests = null;
            RandomMode.InRun = false;
            UpgradeQueue.BeginRun();
            PlayerPrefs.DeleteKey(UpgradeQueue.PrefKey);
            TouchInput.PressedOverride = null; TouchInput.PositionOverride = null; TouchInput.UiHoldAlso = null;
            ChestMonster.ShipForTests = null;
            DroneChestPickup.OpensForTests = false;
            DroneChestPickup.BoxesGift = true;
            DroneChestPickup.ClearLive();
            DroneChestOpening.ResetForRun();
            DronePicks.Roll = null;
            DronePicks.BeginRun();
            ReviveOffer.Reset();
            BossEncounter.ResetRun();
            BossSlowMo.Reset();
            RunLoop.Reset();
            PortalPressure.Reset();
            WorldManager.HoldInEditModeForTests = false;
            LiftoffCatalog.Enabled = true;
            RunLevel.ForceForTests = false;
            buttonClicks.playerDied = false;
            score.RunHasStarted = false;
            score.pauseCounter = 0;
            Time.timeScale = 1f;
            foreach (string k in FirstTimeHints.AllKeys()) PlayerPrefs.DeleteKey(k);
        }
        Debug.Log("[FREEZE] failures: " + fails);
        return fails;
    }

    // ---- the run ------------------------------------------------------------------------------------------------

    static void Gone()
    {
        foreach (var o in Object.FindObjectsByType<DroneChestOpening>(FindObjectsSortMode.None)) Object.DestroyImmediate(o.gameObject);
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        if (Liftoff.Live != null) Object.DestroyImmediate(Liftoff.Live.gameObject);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) Object.DestroyImmediate(p.gameObject);
    }

    static void Fresh(int world, bool queueOn, bool random, int pauses, int seed, bool openings)
    {
        Gone();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        ReviveOffer.Reset();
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
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        PlayerPrefs.SetString("HasDoneTut", "true");
        foreach (var h in FirstTimeHints.Table) FirstTimeHints.MarkSeen(h.id);
        FirstFlightRamp.Reset();
        RunLevel.ForceForTests = true;
        DroneChestPickup.BoxesGift = true;
        DroneChestPickup.OpensForTests = openings;
        DroneChestOpening.ResetForRun();
        rng = new System.Random(seed);
        clock += 100f;   // (time only goes forward, as in the game: the picks remember when the last card closed)
        UpgradeQueue.ForceOffForTests = false;
        UpgradeQueue.Enabled = queueOn;
        UpgradeQueue.ClockOverride = () => clock;
        DronePicks.ClockForTests = () => clock;
        RandomMode.InRun = random;
        down = false; finger = new Vector2(20f, 20f);
        TouchInput.PressedOverride = () => down;
        TouchInput.PositionOverride = () => finger;
        bool was = TouchInput.IsPressed;   // (a finger of the run before is let go)
        var roll = new System.Random(seed * 7 + 1);
        DronePicks.Roll = () => (float)roll.NextDouble();
        ShotAtoms.BeginRun(3);
        RandomMode.InRun = random;   // (BeginRun latched the dock's choice)
        UpgradeQueue.BeginRun();
        DronePicks.BeginRun();
        DroneChestPickup.ClearLive();
        DustDrops.BeginRun();
        PerfectPause.BeginRun();
        Exhale.BeginRun();
        score.paysRealDust = false;
        score.RunHasStarted = false;
        LiftoffCatalog.Enabled = false;
        WorldManager.HoldInEditModeForTests = true;
        var rig = ShotAtomsTest.SpawnShip();
        rig.ship.transform.position = new Vector3(0f, -3f, 0f);
        ChestMonster.ShipForTests = rig.ship.transform;
        var go = new GameObject("~score");
        board = go.AddComponent<score>();
        board.speedValue = new GameObject("speed").AddComponent<Text>();
        board.pauseCounterText = new GameObject("pauses").AddComponent<Text>();
        var bg = new GameObject("bg", typeof(MeshRenderer));
        bg.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        ground = bg.AddComponent<moveBackGround>();
        picks = new GameObject("~DronePickRunner").AddComponent<DronePickRunner>();
        row = new GameObject("~UpgradeQueue").AddComponent<UpgradeQueueRunner>();
        worlds = new GameObject("~WorldManager").AddComponent<WorldManager>();
        worlds.SendMessage("Awake");
        typeof(WorldManager).GetField("levelBegun", Inst).SetValue(worlds, true);
        down = true;
        Frame(); Frame();
        score.pauseCounter = pauses;
    }

    // One frame of the game: the pauses' spend, the world's clock, the queue, the picks, the safety net, the boss, the gateway.
    static void Frame()
    {
        clock += step;
        if (eachFrame != null) eachFrame();
        typeof(score).GetMethod("Update", Inst).Invoke(board, null);
        if (BossSlowMo.Running && !buttonClicks.playerDied && !ReviveOffer.HoldsWorld && !ReviveOffer.WaitingForPress) BossSlowMo.Step(Dt);
        try { ground.SendMessage("Update"); } catch (System.Exception e) { Debug.LogException(e); fails++; }
        UpgradeQueue.TickPress(TouchInput.UiHeld, TouchInput.Position);
        UpgradeQueue.Tick();
        row.Refresh(clock);
        picks.Tick();
        FreezeWatch.Tick(picks.AnythingShown, clock);
        if (DroneChestOpening.Playing > 0 || DroneChestOpening.InFlight > 0)
            foreach (var o in Object.FindObjectsByType<DroneChestOpening>(FindObjectsSortMode.None)) o.SendMessage("Update");
        var boss = BossEncounter.Instance;
        if (boss != null && BossEncounter.Running) boss.Step(Dt, Time.timeScale);
        worlds.StepHold(Dt);
        // (a box dropped with the queue off flies to the ship while the world runs, as in play)
        if (DroneChestPickup.Alive > 0 && Time.timeScale > 0f)
            foreach (var c in Object.FindObjectsByType<DroneChestPickup>(FindObjectsSortMode.None)) c.Step(Dt);
    }

    static void Frames(int n) { for (int i = 0; i < n; i++) Frame(); }
    static bool Flying { get { return Time.timeScale > 0f; } }
    static bool NeedsChoice { get { return DronePicks.IsOpen && !DronePicks.IsVault && !DronePicks.IsGift; } }

    // The player's tap on the card that is up (once its cards are down).
    static void TakeCard()
    {
        if (!DronePicks.IsOpen || !DronePicks.RevealDone(DronePicks.Now)) return;
        if (DronePicks.IsVault) DronePicks.CollectVault();
        else if (DronePicks.IsOffer) { if (!DronePicks.AcceptOffer().ok) DronePicks.SkipOffer(); }
        else if (DronePicks.IsGift) DronePicks.CollectGift();
        else for (int i = 0; i < 3 && DronePicks.IsOpen; i++) DronePicks.Choose(i);
    }

    static void Squad()
    {
        DroneSquad.BeginRun(6);
        DroneBuild.BeginRun();
        int slot = 0;
        foreach (var t in DroneTypes.Pool)
        {
            if (slot >= DroneSquad.Slots) break;
            if (DroneTypes.IsModule(t)) continue;
            DroneBuild.SetType(slot++, t, 1 + rng.Next(3));
        }
    }

    // The player gets the world flying again (nothing in a fight happens to a stopped world): cards taken, the owed chip
    // tapped, then a lift and a fresh press -- a finger left where an owed chip claimed it steers nothing until it lifts.
    static void TakeOff()
    {
        for (int i = 0; i < 3000; i++)
        {
            if (NeedsChoice) TakeCard();
            else if (UpgradeQueue.ForcedHold) { if (UpgradeQueue.ChipCount > 0 && UpgradeQueue.Armed) TapChip(); else down = false; }
            else if (!Busy && !DronePicks.IsOpen)
            {
                down = false; Frame();
                if (UpgradeQueue.ForcedHold) continue;
                down = true; Frame();
                if (Flying && TouchInput.IsPressed && !DronePicks.IsOpen && !Busy) return;
                continue;
            }
            Frame();
        }
    }

    // The fight up to the last hit, the finger flying. False: no boss came.
    static bool StartBoss()
    {
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(worlds, 0f);
        down = true;
        worlds.EndLevel();
        var boss = BossEncounter.Instance;
        if (boss == null || !BossEncounter.Running) return false;
        boss.Step(.1f, 1f);
        for (int i = 0; i < 600 && boss.State != BossEncounter.Phase.Fight; i++) boss.Step(.1f, 1f);
        Frame(); Frame();
        return boss.State == BossEncounter.Phase.Fight;
    }

    static void Kill()
    {
        var boss = BossEncounter.Instance;
        for (int i = 0; i < 4000 && !boss.Destroyed; i++) boss.OnUltimateHit();
    }

    static void Stock(bool queueOn, bool random, int levels, int chests, bool vault)
    {
        if (queueOn && !random)
        {
            score.RunHasStarted = false;
            for (int i = 0; i < levels; i++) UpgradeQueue.BankLevel();
            score.RunHasStarted = true;
            for (int i = 0; i < chests; i++) UpgradeQueue.BankBox(PickSource.EliteChest, (BoxTier)rng.Next(3));
            if (vault) UpgradeQueue.BankBox(PickSource.BossVault, BoxTier.Normal);
        }
        else
        {
            score.RunHasStarted = true;
            for (int i = 0; i < chests; i++) BoxGifts.Queue(PickSource.EliteChest, (BoxTier)rng.Next(3));
            for (int i = 0; i < levels; i++) DronePicks.Queue(PickSource.LevelUp);
        }
    }

    static string State()
    {
        return "scale=" + Time.timeScale + " open=" + DronePicks.IsOpen + " vault=" + DronePicks.IsVault + " gift=" + DronePicks.IsGift + " offer=" + DronePicks.IsOffer +
               " pending=" + DronePicks.PendingCount + " awaiting=" + DronePicks.AwaitingResume + " waiting=" + DronePicks.WaitingForPress + " holds=" + DronePicks.HoldsWorld +
               " opening=" + DroneChestOpening.Playing + " session=" + UpgradeQueue.Session + " draining=" + UpgradeQueue.Draining + " queued=" + UpgradeQueue.Count +
               " pressed=" + TouchInput.IsPressed + " claimed=" + TouchInput.UiHeld + " revive=" + ReviveOffer.IsOpen + "/" + ReviveOffer.WaitingForPress +
               " hint=" + FirstTimeHints.HoldsWorld + " showing=" + DroneChestOpening.Showing + " canOpen=" + DronePicks.CanOpen + " resolve=" + DronePicks.ResolveHeld +
               " heldSince=" + typeof(DronePicks).GetField("heldSince", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) + " clock=" + clock + " boxes=" + DroneChestPickup.Alive +
               " forced=" + UpgradeQueue.ForcedHold + " slow=" + BossSlowMo.Running + " boss=" + BossEncounter.Running + " finger=" + down + " pauses=" + score.pauseCounter;
    }

    // ---- the two ways in, by name --------------------------------------------------------------------------------

    // As on master (the queue switched off): the finger rests through the vault's line, which hands itself over under it.
    static void HeldThroughTheVault()
    {
        Fresh(0, false, false, 3, 11, false);
        Squad();
        Check("a boss comes", StartBoss());
        Kill();
        bool vault = false;
        for (int i = 0; i < 600 && !(vault && !DronePicks.IsOpen); i++) { Frame(); vault |= DronePicks.IsOpen && DronePicks.IsVault; }
        Check("the vault came up and handed itself over with the finger still down (" + State() + ")", vault && !DronePicks.IsOpen && down);
        Frames(Mathf.CeilToInt(2f / Dt));
        Check("... and the world flies again under that finger (" + State() + ")", Flying && !DronePicks.WaitingForPress);
    }

    // The queue's drain: the finger comes down in the closing beat and stays.
    static void PressedInTheBeat()
    {
        Fresh(1, true, false, 3, 12, false);
        Squad();
        Stock(true, false, 0, 1, false);
        Check("a boss comes", StartBoss());
        down = false; Frame();
        Kill();
        int beats = UpgradeQueue.Beats;
        for (int i = 0; i < 1500 && UpgradeQueue.Beats == beats; i++) { Frame(); if (NeedsChoice) TakeCard(); }
        Check("the drain reaches its beat (" + State() + ")", UpgradeQueue.Draining);
        down = true;
        Frames(Mathf.CeilToInt(3f / Dt));
        Check("a finger put down in the beat and held flies once the drain is over (" + State() + ")", !UpgradeQueue.Draining && Flying);
        Check("... which cost no pause", score.pauseCounter == 3);
    }

    static void SafetyNet()
    {
        Fresh(0, true, false, 3, 13, false);
        Squad();
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.OpenNext();
        float now = 500f;
        for (float t = 0f; t < FreezeWatch.OrphanSeconds - .3f; t += .1f) FreezeWatch.Tick(false, now + t);
        bool early = FreezeWatch.Releases > 0;
        FreezeWatch.Tick(false, now + 3600f);   // (an hour in the background is one frame's worth)
        early |= FreezeWatch.Releases > 0;
        for (float t = 0f; t < .6f; t += .1f) FreezeWatch.Tick(false, now + 3600f + t);
        Check("a card that never came up is let go after " + FreezeWatch.OrphanSeconds + " s, and said (" + FreezeWatch.Last + ")",
              !early && FreezeWatch.Releases == 1 && !DronePicks.IsOpen && !DronePicks.HoldsWorld && !DronePicks.WaitingForPress);
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.OpenNext();
        for (float t = 0f; t < 120f; t += .2f) FreezeWatch.Tick(true, 9000f + t);
        Check("a card on screen is the player's for as long as they like", FreezeWatch.Releases == 1 && DronePicks.IsOpen);
        DronePicks.Release();
        down = false; score.pauseCounter = 3;
        for (float t = 0f; t < 120f; t += .2f) FreezeWatch.Tick(false, 9500f + t);
        Check("the player's own pause is never released", FreezeWatch.Releases == 1);
    }

    // ---- the flights ---------------------------------------------------------------------------------------------

    enum Hand { Held, Lifted, Toggling, AtPageChanges, DownMidway }
    enum Mode { Queue, Random, SwitchOff, NoPauses }
    enum Death { None, BeforeTheKill, CardThenRevive, CardThenEnd }

    // ---- no false alarm -------------------------------------------------------------------------------------------
    // A wrong release starts the flight under a pilot who is not there. Every way the game holds the world for the player is
    // left alone for ten minutes (with an hour in the background in the middle): still frozen, nothing released.

    static float step = Dt;
    static System.Action eachFrame;

    static void Alone(string what, System.Func<bool> stillThere = null)
    {
        int releases = FreezeWatch.Releases;
        bool moved = false, there = true;
        step = .2f;
        for (int i = 0; i < 3000; i++)
        {
            if (i == 1500) clock += 3600f;
            Frame();
            moved |= Time.timeScale > 0f;
            there &= stillThere == null || stillThere();
        }
        step = Dt;
        Check(what + ": ten minutes on, frozen, nothing released (" + (moved || !there || FreezeWatch.Releases != releases ? State() + " releases=" + (FreezeWatch.Releases - releases) + " last=" + FreezeWatch.Last : "ok") + ")",
              !moved && there && FreezeWatch.Releases == releases);
    }

    static void Ready(int pauses, bool queueOn = true)
    {
        Fresh(0, queueOn, false, pauses, 21, false);
        Squad();
    }

    static void LetGo() { down = false; Frames(3); }

    static void LeftAlone()
    {
        Ready(3); LetGo();
        Alone("a plain pause");

        Ready(3); Stock(true, false, 1, 1, false); LetGo();
        Alone("a pause with a queue", () => UpgradeQueue.Count > 0);

        Ready(3); Stock(true, false, 0, 1, false); LetGo();
        var panel = new GameObject("~DronesPanel").AddComponent<PauseDronePanel>();
        eachFrame = () => panel.SendMessage("LateUpdate");
        Frames(2);
        panel.Toggle();
        Alone("the DRONES panel open over a queue", () => panel.Open);
        eachFrame = null;
        Object.DestroyImmediate(panel.gameObject);

        Ready(0); Stock(true, false, 0, 2, false); LetGo();
        Check("(no pauses: the DRONES panel cannot be opened)", !PauseDronePanel.ShowNow());
        Alone("no pauses, a forced item on the row", () => UpgradeQueue.ForcedHold && UpgradeQueue.ChipCount > 0);

        Ready(3); Stock(true, false, 0, 1, false); LetGo(); TapChip(); finger = new Vector2(20f, 20f);
        for (int i = 0; i < 90 && !DronePicks.IsOpen; i++) Frame();
        Alone("a box's rewards opened from the row");

        Ready(3, false); DronePicks.Queue(PickSource.LevelUp); down = false;
        for (int i = 0; i < 90 && !DronePicks.IsOpen; i++) Frame();
        Check("(cards are up)", DronePicks.IsOpen);
        Alone("level cards on show", () => DronePicks.IsOpen);
        Frames(30); TakeCard(); Frames(3);
        Alone("HOLD TO FLY after a pick", () => DronePicks.WaitingForPress);
        down = true; Frames(4);
        Check("... and a press flies it (" + State() + ")", Flying);

        Ready(3); LetGo();
        var card = typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true);
        Stock(true, false, 1, 1, false);
        card.Invoke(null, new object[] { true });
        Alone("the revive card (its ad loading or playing is the same card)", () => ReviveOffer.IsOpen);
        score.pauseCounter = 0;
        Alone("the revive card with no pauses and a queue", () => ReviveOffer.IsOpen);
        var waiting = typeof(ReviveOffer).GetField("awaitingPress", BindingFlags.NonPublic | BindingFlags.Static);
        card.Invoke(null, new object[] { false });
        waiting.SetValue(null, true);
        Alone("revived, waiting for the press, no pauses, a queue", () => ReviveOffer.WaitingForPress);
        waiting.SetValue(null, false);

        foreach (int pauses in new[] { 2, 0 })
        {
            Fresh(0, true, false, pauses, 22, false);
            Squad();
            Stock(true, false, 0, 1, false);
            int frame = 10; float pp = 50f;
            PerfectPause.FrameOverride = () => frame;
            PerfectPause.ClockOverride = () => pp;
            PerfectPause.VulnerableOverride = () => true;
            PerfectPause.BeginRun();
            PerfectPause.NotePress(); pp += 1f;
            var ship = ChestMonster.ShipForTests;
            AltitudeShipFx.ShipOverride = ship.gameObject;
            var threat = PauseFunFixture.Enemy(ship.position + Vector3.up * 3f);
            threat.GetComponent<ClearTarget>().SetRadius(.3f);
            Vector2 at = ship.position;
            foreach (float y in new[] { 1.2f + 6f * Dt, 1.2f })
            {
                threat.transform.position = at + new Vector2(0f, y);
                frame++; pp += Dt;
                PerfectPause.Track(at, Dt);
            }
            bool perfect = PerfectPause.OnLift();
            Object.DestroyImmediate(threat);
            LetGo();
            Alone("a Perfect Pause with " + pauses + " pauses (perfect " + perfect + ")");
            PerfectPause.FrameOverride = null; PerfectPause.ClockOverride = null; PerfectPause.VulnerableOverride = null;
            AltitudeShipFx.ShipOverride = null;
        }

        Ready(3); Stock(true, false, 0, 1, false);
        typeof(WorldManager).GetField("distanceLeft", Inst).SetValue(worlds, 0f);
        worlds.EndLevel();
        var coming = BossEncounter.Instance;
        for (int i = 0; i < 600 && coming != null && !BossEncounter.ScriptedEntrance; i++) coming.Step(.1f, 1f);
        Check("(a boss is coming in)", BossEncounter.ScriptedEntrance);
        LetGo();
        Alone("lifted during the boss's intro", () => BossEncounter.ScriptedEntrance);

        Ready(3); Stock(true, false, 1, 1, false);
        Check("(a boss comes)", StartBoss());
        down = false; Frame();
        Kill();
        for (int i = 0; i < 600 && !(DronePicks.IsOpen && NeedsChoice); i++) Frame();
        if (NeedsChoice) Alone("a choice on show inside the boss drain", () => DronePicks.IsOpen);
        TakeOff();
    }

    // The 0.6 s held-finger resume is for HOLD TO FLY only: never while anything is being read or tapped.
    static void HeldOverTheCards()
    {
        // a finger resting on the glass before the cards come up, and left there
        Ready(3, false); down = true; Frame();
        DronePicks.Queue(PickSource.LevelUp);
        for (int i = 0; i < 90 && !DronePicks.IsOpen; i++) Frame();
        Alone("a finger resting on level cards", () => DronePicks.IsOpen);
        // a press that begins on the cards and is held to read one
        down = false; Frames(3); down = true; finger = new Vector2(300f, 500f);
        Alone("a finger held on a card to read it", () => DronePicks.IsOpen);
        // taps while they are still dealing, and after
        Ready(3, false); down = false; DronePicks.Queue(PickSource.LevelUp);
        for (int i = 0; i < 90 && !DronePicks.IsOpen; i++) Frame();
        bool moved = false;
        for (int i = 0; i < 40; i++) { down = !down; Frames(2); moved |= Flying; }
        Check("taps on the cards never start the flight", !moved && DronePicks.IsOpen);
        // from the queue's row, the finger coming down and staying while the box plays: nothing flies while anything is up
        Ready(3); Stock(true, false, 0, 1, false); LetGo(); TapChip(); finger = new Vector2(20f, 20f);
        bool early = false;
        down = true;
        for (int i = 0; i < 1500 && (UpgradeQueue.Session || DronePicks.IsOpen); i++)
        {
            Frame();
            early |= Flying && (UpgradeQueue.Session || DronePicks.IsOpen);
        }
        Check("a finger held through a box opened from the row: nothing flies while it plays (" + State() + ")", !early && !UpgradeQueue.Session);
    }

    static void Fuzz()
    {
        int killed = 0, stuck = 0, landingFails = 0, revived = 0, ended = 0, slowest = 0, netted = 0;
        var seen = new HashSet<int>();
        FreezeWatch.Reset();   // (the named check above used it on purpose)
        for (int k = 0; k < Kills; k++)
        {
            int seed = 1000 + k;
            var pick = new System.Random(seed * 31);
            int world = k % WorldManager.Worlds.Length;
            var mode = (Mode)(pick.Next(4));
            var hand = (Hand)(pick.Next(5));
            var death = pick.Next(10) < 7 ? Death.None : (Death)(1 + pick.Next(3));
            int items = pick.Next(13), chests = Mathf.Min(items, pick.Next(4)), vaultIn = items > 0 && pick.Next(5) == 0 ? 1 : 0, levels = Mathf.Max(0, items - chests - vaultIn);
            bool queueOn = mode != Mode.SwitchOff, random = mode == Mode.Random;
            int pauses = mode == Mode.NoPauses ? 0 : 1 + pick.Next(3);
            if (FreezeWatch.Releases > 0) Netted(ref netted);
            trace = "kill " + k + " seed " + seed + " world " + world + " " + mode + " " + hand + " " + death + " levels " + levels + " chests " + chests + " vault " + vaultIn;

            Fresh(world, queueOn, random, pauses, seed, pick.Next(3) == 0);
            Squad();
            if (!StartBoss()) { Check("a boss comes (" + trace + ")", false); continue; }
            Stock(queueOn, random, levels, chests, vaultIn == 1);

            if (death == Death.BeforeTheKill)
            {
                // down on the frame of the killing hit (paid, no outro); revived, the level ends again and the boss is back
                Kill();
                buttonClicks.playerDied = true;
                Frames(3);
                buttonClicks.playerDied = false;
                TakeOff();
                if (!StartBoss()) { Check("the boss comes back after a revive (" + trace + " | " + State() + ")", false); continue; }
                TakeOff();
                revived++;
            }

            if (hand == Hand.Lifted) down = false;
            Kill();
            killed++;
            seen.Add(world);

            if (death == Death.CardThenRevive || death == Death.CardThenEnd)
            {
                // a fatal hit the revive card is holding, from the step of the kill
                Card(true);
                Frames(5 + pick.Next(40));
                if (DronePicks.IsOpen) Check("nothing opens over the revive card (" + trace + " | " + State() + ")", false);
                Card(false);
                if (death == Death.CardThenEnd)
                {
                    buttonClicks.playerDied = true;
                    down = false; Frames(60);
                    ended++;
                    if (DronePicks.IsOpen || UpgradeQueue.Draining || Ways(world) != 0) Check("a run ended at the card opens nothing and lands nowhere (" + trace + " | " + State() + ")", false);
                    continue;
                }
                typeof(ReviveOffer).GetField("awaitingPress", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, true);
                Frames(10);
                down = false; Frame(); down = true; Frame();
                ReviveOffer.TickFinger(true);
                ReviveOffer.TickFinger(false);
                revived++;
            }

            // the player does as they please for a while
            int chaos = pick.Next(240), version = DronePicks.Version;
            int downAt = pick.Next(200);
            for (int i = 0; i < chaos; i++)
            {
                if (hand == Hand.Toggling && pick.NextDouble() < .1) down = !down;
                if (hand == Hand.AtPageChanges && (DronePicks.Version != version || pick.NextDouble() < .02)) { down = !down; version = DronePicks.Version; }
                if (hand == Hand.DownMidway && i >= downAt) down = true;
                Frame();
                if (hand != Hand.Held && hand != Hand.Lifted && pick.NextDouble() < .06) TakeCard();
            }

            // ... then plays on: takes the cards that wait, and presses to fly
            bool held = hand == Hand.Held, flew = false;
            int sincePress = -1, took = 0;
            if (held) down = true;
            for (int i = 0; i < 3000 && !flew; i++)
            {
                Frame();
                // (the bound runs from a press with nothing left on screen: a card, a box or the boss's slow motion starts it again)
                if (NeedsChoice) { sincePress = -1; if (++took % 20 == 0) TakeCard(); continue; }
                if (Busy) { sincePress = -1; continue; }
                if (UpgradeQueue.ForcedHold) { sincePress = -1; if (UpgradeQueue.ChipCount > 0 && UpgradeQueue.Armed) TapChip(); else down = false; continue; }
                if (sincePress < 0)
                {
                    // the next press: the finger that never lifted stays where it is, any other lifts and comes down again
                    if (!held) { down = false; Frame(); Frame(); if (Busy || DronePicks.IsOpen || UpgradeQueue.ForcedHold) continue; }
                    down = true; sincePress = 0; continue;
                }
                sincePress++;
                if (Flying && !DronePicks.WaitingForPress) { flew = true; slowest = Mathf.Max(slowest, sincePress); }
                else if (sincePress > Mathf.CeilToInt(2f / Dt)) break;
            }
            if (!flew) { stuck++; if (stuck <= 8) Check("the world flies again (" + trace + " | " + State() + ")", false); continue; }

            // ... and there is one way on, once
            for (int i = 0; i < 4000 && Ways(world) == 0; i++)
            {
                Frame();
                if (NeedsChoice) TakeCard();
                else if (!Flying && !Busy && !DronePicks.IsOpen) { down = false; Frame(); down = true; Frame(); }
            }
            worlds.EndLevel();
            Frames(30);
            int n = Ways(world);
            if (n != 1) { landingFails++; if (landingFails <= 8) Check("exactly one way on (" + n + ") (" + trace + " | " + State() + ")", false); }
        }
        if (FreezeWatch.Releases > 0) Netted(ref netted);
        Debug.Log("[FREEZE] fuzz: " + killed + " kills over " + seen.Count + " worlds, " + revived + " revived, " + ended + " ended at the card, slowest resume " + (slowest * Dt).ToString("F2") + " s, safety net used in " + netted);
        Check(killed + " boss kills flown over " + seen.Count + " worlds", killed >= 200 && seen.Count == WorldManager.Worlds.Length);
        Check("the world flew again after every one (" + stuck + " stuck)", stuck == 0);
        Check("one way on after every one (" + landingFails + " wrong)", landingFails == 0);
        Check("the safety net was never needed (" + netted + ")", netted == 0);
    }

    static void Netted(ref int netted)
    {
        if (++netted <= 8) Debug.Log("[FREEZE] net used in " + trace + " | " + FreezeWatch.Last);
    }

    // The game has the screen for itself: nothing for the player to do but wait.
    static bool Busy
    {
        get { return UpgradeQueue.Draining || UpgradeQueue.Session || BossSlowMo.Running || DroneChestOpening.Playing > 0 || DronePicks.ResolveHeld || (DronePicks.IsOpen && !NeedsChoice); }
    }

    static void Card(bool up)
    {
        typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true).Invoke(null, new object[] { up });
    }

    static int Ways(int from)
    {
        int n = Object.FindObjectsByType<Planetfall>(FindObjectsSortMode.None).Length + Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).Length;
        return n == 0 && WorldManager.CurrentIndex != from ? 1 : n;
    }

    static void TapChip()
    {
        finger = UpgradeQueue.Chip(0).center;
        down = true; Frame();
        down = false; Frame();
        finger = new Vector2(20f, 20f);
    }
}
