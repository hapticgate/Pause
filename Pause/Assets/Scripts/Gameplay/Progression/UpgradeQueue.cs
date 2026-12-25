using System.Collections.Generic;
using UnityEngine;

// THE UPGRADE QUEUE (docs/upgrade-queue.md). Level-ups and chests do not stop the flight: they wait here, the player opens
// them while paused (UpgradeQueueRow), and a boss kill drains what is left (BeginDrain). Settings > Upgrade Queue, latched
// at run start. In Random Mode (RandomMode) everything is taken in flight, so nothing waits except the boss's vault, which
// plays in the drain.
//
// This class is the rules: what waits, what takes itself, what a touch on the row means and what a pause costs. The views
// (UpgradeQueueViews) only draw it, and DronePicks still runs every card, box and vault.
public enum QueueKind { Level = 0, Chest = 1, Vault = 2 }

public sealed class QueuedUpgrade
{
    public QueueKind kind;
    public BoxTier tier;
    public PickCard[] cards;       // a level, once dealt
    public PickRarity[] rarities;
    public bool dustPick;
    public bool Dealt { get { return cards != null; } }
}

public static class UpgradeQueue
{
    public const string PrefKey = "upgradeQueue";
    // the row is not tappable until it has been up this long (a quick lift and tap blinks as ever)
    public const float ArmSeconds = .2f;
    // a tap on a chip: down and up inside this, having moved no more than SlopUnits (canvas units)
    public const float TapSeconds = .3f, SlopUnits = 24f;
    public const float BeatSeconds = .7f;
    public const float PageSpeedStep = .12f, PageSpeedMax = 1.8f, VaultPageSpeed = 1.2f;
    public const int SmallPageMax = VaultLine.Max;

    // ---- the setting ----
    public static bool Enabled
    {
        get { return PlayerPrefs.GetInt(PrefKey, 1) != 0; }
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // ---- the cloud save: the switch (0 never touched, 1 off, 2 on; the newer side's unless it has none) ----
    public static int SyncChoice { get { return !PlayerPrefs.HasKey(PrefKey) ? 0 : Enabled ? 2 : 1; } }
    public static void ApplySync(int choice) { if (choice == 1 || choice == 2) PlayerPrefs.SetInt(PrefKey, choice - 1); }
    public static int MergeChoice(int newer, int other) { return newer != 0 ? newer : other; }

    // Edit-mode test seam: TestHarness.Sandbox pins this on, so the suites written for the old flow keep it.
    public static bool ForceOffForTests;
    static bool runOn;   // latched at run start: a change in Settings is the next run's

    public static bool Active { get { return runOn && RunLevel.Active; } }
    // Level-ups and chests wait (Random Mode takes them in flight).
    public static bool Banking { get { return Active && !RandomMode.InRun; } }

    // ---- what waits ----
    static readonly List<QueuedUpgrade> items = new List<QueuedUpgrade>(32);
    public static int Count { get { return items.Count; } }
    public static QueuedUpgrade At(int i) { return items[i]; }
    public static int CountOf(QueueKind kind)
    {
        int n = 0;
        for (int i = 0; i < items.Count; i++) if (items[i].kind == kind) n++;
        return n;
    }
    public static int Boxes { get { return CountOf(QueueKind.Chest) + CountOf(QueueKind.Vault); } }
    public static int Version { get; private set; }

    // ---- what is going on ----
    public static bool Session { get; private set; }    // an opened item is on screen (cards, a box, its rewards)
    public static bool Draining { get; private set; }   // a boss is down: everything opens in turn
    public static bool HoldsWorld { get { return Session || Draining; } }
    static bool tookThisPause;
    public static bool TookThisPause { get { return tookThisPause; } }

    // counters (the views poll them; the tests read them)
    public static int LevelPings { get; private set; }  // level-ups banked or taken by themselves
    public static int Taken { get; private set; }
    public static int SmallTaken { get; private set; }
    public static int Refunds { get; private set; }
    public static int Beats { get; private set; }
    public static int Pages { get; private set; }       // pages of the drain that is running

    static float speed = 1f, beatAt = -1f;
    public static float Speed { get { return Draining ? speed : 1f; } }

    public static System.Func<float> ClockOverride;     // tests (null: Time.unscaledTime)
    static float Now { get { return ClockOverride != null ? ClockOverride() : Time.unscaledTime; } }

    public static void BeginRun()
    {
        items.Clear();
        Version++;
        Session = Draining = false;
        tookThisPause = false;
        LevelPings = Taken = SmallTaken = Refunds = Beats = Pages = 0;
        speed = 1f; beatAt = -1f;
        HideChips();
        pressing = false;
        BossSlowMo.Reset();
        FreezeWatch.Reset();
        runOn = !ForceOffForTests && (Enabled || RandomMode.InRun);   // (Random Mode always has the boss's pages)
        TouchInput.UiHoldAlso = runOn ? (System.Func<Vector2, bool>)ClaimPress : null;
        if (runOn && Application.isPlaying) UpgradeQueueRunner.Ensure();
    }

    // ---- banking ----
    public static void BankLevel()
    {
        Insert(new QueuedUpgrade { kind = QueueKind.Level });
        LevelPings++;
        Settle();
    }

    public static void BankBox(PickSource source, BoxTier tier)
    {
        Insert(new QueuedUpgrade { kind = source == PickSource.BossVault ? QueueKind.Vault : QueueKind.Chest, tier = tier });
    }

    // levels first, then chests, the vault last; each kind in the order it was earned
    static void Insert(QueuedUpgrade item)
    {
        int at = items.Count;
        while (at > 0 && items[at - 1].kind > item.kind) at--;
        items.Insert(at, item);
        Version++;
    }

    static int IndexOf(QueueKind kind)
    {
        for (int i = 0; i < items.Count; i++) if (items[i].kind == kind) return i;
        return -1;
    }

    // ---- small upgrades ----
    // Every card is a plain +1 level of something the squad already owns: it takes itself (pure).
    public static bool IsSmall(PickCard[] cards)
    {
        if (cards == null || cards.Length == 0) return false;
        for (int i = 0; i < cards.Length; i++)
            if (cards[i].kind != PickKind.LevelUp || cards[i].to != cards[i].from + 1) return false;
        return true;
    }

    static void Deal(QueuedUpgrade item) { DronePicks.DealLevel(out item.cards, out item.rarities, out item.dustPick); }

    static bool CanSettle
    {
        get
        {
            return Banking && !Session && !DronePicks.IsOpen && !buttonClicks.playerDied && score.RunHasStarted && !Held && !ReviveOffer.IsOpen;
        }
    }

    // The front of the queue is dealt; while it is all plain levels it takes itself. A level with a real choice waits,
    // and the ones behind it stay undealt until it has been taken (their cards are rolled on the squad as it is then).
    public static void Settle()
    {
        while (items.Count > 0 && items[0].kind == QueueKind.Level && !items[0].Dealt && CanSettle)
        {
            var item = items[0];
            Deal(item);
            if (!IsSmall(item.cards)) break;
            items.RemoveAt(0);
            Version++;
            PickCard card; DronePickDeck.Result result;
            DronePicks.TakeSmall(item.cards, true, out card, out result);
            SmallTaken++;
        }
    }

    // A dealt card the squad has since outgrown (a box raised that drone) is drawn again at its own rarity. A card that
    // still stands is never changed: opening a box is no free reroll.
    static void Repair(QueuedUpgrade item)
    {
        DroneBuild.Sync();
        for (int i = 0; i < item.cards.Length; i++)
        {
            if (StillStands(ref item.cards[i])) continue;
            var rarity = item.rarities != null && i < item.rarities.Length ? item.rarities[i] : item.cards[i].rarity;
            item.cards[i] = DronePickDeck.Redraw(rarity, item.cards, i, DronePicks.NextRoll);
            if (item.rarities != null && i < item.rarities.Length && (item.cards[i].kind == PickKind.Combo || item.cards[i].kind == PickKind.Fusion))
                item.rarities[i] = item.cards[i].rarity;
        }
    }

    public static bool StillStands(ref PickCard card)
    {
        switch (card.kind)
        {
            case PickKind.NewType:
                if (DroneBuild.IsBanished(card.type)) return false;
                if (DroneTypes.IsModule(card.type)) return DroneBuild.CanPlaceModule(card.type);
                if (DroneBuild.Owns(card.type)) return false;
                if (!DroneBuild.IsOpen(card.slot)) card.slot = DroneBuild.OpenSlot();   // (the same drone, the next free place)
                return card.slot >= 0;
            case PickKind.LevelUp:
            case PickKind.Mastery:
                if (DroneTypes.IsModule(card.type)) return card.slot >= 0 && DroneBuild.ModuleLevelOn(card.slot, card.type) == card.from;
                return DroneBuild.IsTyped(card.slot) && DroneBuild.TypeOf(card.slot) == card.type && DroneBuild.LevelOf(card.slot) == card.from;
            case PickKind.Recruit: return DroneBuild.CanRecruit;
            case PickKind.Combo:
                foreach (var c in DroneTypes.Evolutions) if (c.type == card.type) return DroneBuild.CanFuse(c, false);
                return false;
            case PickKind.Fusion:
                foreach (var f in DroneTypes.Fusions) if (f.type == card.type) return DroneBuild.CanFuseLegendary(f);
                return false;
            default: return true;
        }
    }

    // ---- when the flight is the pilot's to stop ----
    // The game's own teaching comes first: the eased first flight, and a hint holding the world.
    static bool Held
    {
        get
        {
            if (FirstFlightRamp.Easing) return true;
            var hints = FirstTimeHints.Runner;
            return hints != null && hints.SelfPausing;
        }
    }

    // Ordinary flight (paused or not): no cinematic, hint, offer or death has the screen.
    public static bool FlightOpen
    {
        get
        {
            return score.RunHasStarted && !buttonClicks.playerDied && !KillCam.Playing && !WorldTransition.InProgress && !WorldEntry.Active &&
                   !BossEncounter.ScriptedEntrance && !BossSlowMo.Running && !DronePicks.ScriptedFlight && !FirstTimeHints.HoldsWorld &&
                   !ReviveOffer.IsOpen && !ReviveOffer.HoldsWorld && !ReviveOffer.WaitingForPress && !Held;
        }
    }

    // NO PAUSES LEFT and something waiting: a lift still freezes the world, and one item is taken before flying on.
    // (Not asked of the finger: ClaimPress is inside TouchInput's own read.)
    static bool ForcedEligible
    {
        get
        {
            return Banking && items.Count > 0 && !tookThisPause && !Session && !Draining && score.pauseCounter <= 0 && !DronePicks.IsOpen && FlightOpen;
        }
    }
    public static bool ForcedHold { get { return ForcedEligible && !TouchInput.IsPressed; } }

    // The row is wanted: the world is stopped by the pilot and something waits.
    public static bool RowWanted
    {
        get
        {
            if (!Banking || items.Count == 0 || Session || Draining || DronePicks.IsOpen || DroneChestOpening.Playing > 0 || !FlightOpen) return false;
            if (TouchInput.IsPressed) return false;
            return score.pauseCounter > 0 || AtomFusions.StasisFreeLeft > 0 || DronePicks.AwaitingResume || ForcedEligible;
        }
    }

    // ---- the row's touches ----
    public const int MaxChips = 3;
    static readonly Rect[] chips = new Rect[MaxChips];      // screen pixels
    static readonly QueueKind[] chipKinds = new QueueKind[MaxChips];
    static int chipCount;
    static float shownAt = -1f, slopPx = SlopUnits;
    static bool pressing, pressForced;
    static int pressKind = -1;
    static float downAt;
    static Vector2 downPos, lastPos;
    public static bool Pressing { get { return pressing; } }
    public static int ChipCount { get { return chipCount; } }
    public static Rect Chip(int i) { return chips[i]; }
    public static QueueKind ChipKind(int i) { return chipKinds[i]; }
    public static bool Armed { get { return shownAt >= 0f && Now - shownAt >= ArmSeconds; } }

    // The view says where the chips are (screen pixels). The first call after they were hidden starts the arming clock.
    public static void SetChips(Rect[] rects, QueueKind[] kinds, int n, float slopPixels)
    {
        chipCount = Mathf.Min(n, MaxChips);
        for (int i = 0; i < chipCount; i++) { chips[i] = rects[i]; chipKinds[i] = kinds[i]; }
        slopPx = slopPixels;
        if (shownAt < 0f) shownAt = Now;
    }

    public static void HideChips() { chipCount = 0; shownAt = -1f; }

    static int HitChip(Vector2 at)
    {
        for (int i = 0; i < chipCount; i++) if (chips[i].Contains(at)) return (int)chipKinds[i];
        return -1;
    }

    // TouchInput.UiHoldAlso: does this new press belong to the queue? (Then the game never sees a finger: no blink, no
    // spent pause.) Off the row, never: that press flies on, this same frame. On the row it is always claimed, so a tap
    // there never flies on; one that came before the row was armed takes nothing. Held or dragged, it is a flight press.
    public static bool ClaimPress(Vector2 at)
    {
        if (!Banking) return false;
        bool forced = ForcedEligible;
        int kind = HitChip(at);
        if (!forced && (kind < 0 || !RowStillUp)) return false;
        pressing = true; pressForced = forced; pressKind = Armed ? kind : -1;
        downAt = Now; downPos = lastPos = at;
        return true;
    }

    // (the chips were placed on an earlier frame: the screen may have changed hands since)
    static bool RowStillUp { get { return !Session && !Draining && !DronePicks.IsOpen && FlightOpen; } }

    // One frame of a claimed press (`held`: TouchInput.UiHeld).
    public static void TickPress(bool held, Vector2 at)
    {
        if (!pressing) return;
        if (held)
        {
            lastPos = at;
            // held or dragged off: it is a flight press after all
            if (!pressForced && (Now - downAt > TapSeconds || (at - downPos).magnitude > slopPx)) { pressing = false; TouchInput.ReleaseUiHold(); }
            return;
        }
        pressing = false;
        if (pressKind < 0 || (!pressForced && Now - downAt > TapSeconds) || (lastPos - downPos).magnitude > slopPx || HitChip(lastPos) != pressKind) return;
        Take((QueueKind)pressKind);
    }

    // ---- taking ----
    public static bool CanTake
    {
        get { return Banking && !Session && !Draining && !DronePicks.IsOpen && DroneChestOpening.Playing == 0 && !buttonClicks.playerDied && !ReviveOffer.IsOpen && items.Count > 0; }
    }

    // The player opens the oldest item of this kind.
    public static bool Take(QueueKind kind) { return CanTake && IndexOf(kind) >= 0 && Open(IndexOf(kind)); }

    static bool Open(int index)
    {
        var item = items[index];
        items.RemoveAt(index);
        Version++;
        if (!Draining) NoteTaken();
        Session = true;
        Taken++;
        HideChips();
        DronePicks.HoldForSession();
        if (Draining) NextPage(item.kind);
        if (item.kind == QueueKind.Level)
        {
            if (!item.Dealt) Deal(item);
            else Repair(item);
            if (IsSmall(item.cards))
            {
                PickCard card; DronePickDeck.Result result;
                DronePicks.TakeSmall(item.cards, true, out card, out result);
                SmallTaken++;
            }
            else DronePicks.QueueDealt(item.cards, item.rarities, item.dustPick);
            return true;
        }
        var source = item.kind == QueueKind.Vault ? PickSource.BossVault : PickSource.EliteChest;
        if (source == PickSource.EliteChest) LevelUpAchievements.OnEliteChestOpened();
        // in the drain a chest hands its items over as one page; opened from the row it shows them as it always has
        if (Draining && item.kind == QueueKind.Chest) DronePicks.QueueLine(source, BoxGifts.Hauled(source, item.tier), item.tier);
        else BoxGifts.Queue(source, item.tier);
        if (Application.isPlaying || DroneChestPickup.OpensForTests)
        {
            var ship = ChestMonster.Ship;
            DroneChestOpening.Play(source, ship != null ? ship.position : Vector3.zero,
                                   source == PickSource.BossVault ? DroneChestPickup.VaultUnits : DroneChestPickup.ChestUnits, null, item.tier, false);
        }
        return true;
    }

    // A pause in which something is taken costs nothing, once: the spend happens on the resume, and that press is free from
    // here on. Whatever the lift had already given goes back, so a free pause never also attacks.
    static void NoteTaken()
    {
        if (!tookThisPause) Refunds++;
        tookThisPause = true;
        PauseSlam.CancelSpend();
        PerfectPause.Refund();
        Exhale.Revoke();
    }

    // ---- every frame (UpgradeQueueRunner; tests) ----
    public static void Tick()
    {
        if (!runOn) return;
        if (buttonClicks.playerDied) { Session = Draining = false; pressing = false; return; }   // (what waits is kept: a revive has it)
        // flying again: the next pause is a new one
        if (tookThisPause && !HoldsWorld && !DronePicks.HoldsWorld && !DronePicks.AwaitingResume && TouchInput.IsPressed) tookThisPause = false;
        if (Session && !DronePicks.IsOpen && DronePicks.PendingCount == 0 && DroneChestOpening.Playing == 0)
        {
            Session = false;
            DronePicks.AwaitPress();   // nothing restarts under a finger
        }
        if (Session) return;
        if (Draining) DrainStep();
        else Settle();
    }

    // THE SAFETY NET (FreezeWatch): the queue gives the screen back. What waits is kept; this pause forces nothing more.
    public static void Release()
    {
        Session = Draining = false;
        speed = 1f; beatAt = -1f;
        tookThisPause = true;
        pressing = false;
        TouchInput.ReleaseUiHold();
        HideChips();
    }

    // ---- the boss drain ----
    public static bool HasDrain { get { return Active && !buttonClicks.playerDied && (items.Count > 0 || DroneChestPickup.Alive > 0); } }

    public static bool BeginDrain()
    {
        if (!Active || buttonClicks.playerDied) return false;
        DroneChestPickup.BankAll();   // (a chest still on its way is not lost)
        if (items.Count == 0) return false;
        Draining = true;
        Pages = 0; speed = 1f; beatAt = -1f;
        pressing = false;
        HideChips();
        PauseSlam.CancelSpend();
        DronePicks.HoldForSession();
        return true;
    }

    static void NextPage(QueueKind kind)
    {
        Pages++;
        speed = kind == QueueKind.Vault ? VaultPageSpeed : Mathf.Min(PageSpeedMax, 1f + PageSpeedStep * (Pages - 1));
    }

    static readonly PickCard[] smallCards = new PickCard[SmallPageMax];
    static readonly DronePickDeck.Result[] smallResults = new DronePickDeck.Result[SmallPageMax];

    // Rising: the plain levels together on one page, then the choices, the chests, the vault, the beat.
    static void DrainStep()
    {
        int n = 0;
        for (int i = 0; i < items.Count && n < SmallPageMax; i++)
        {
            var item = items[i];
            if (item.kind != QueueKind.Level || item.Dealt) continue;
            Deal(item);
            if (!IsSmall(item.cards)) continue;
            items.RemoveAt(i--);
            Version++;
            if (DronePicks.TakeSmall(item.cards, false, out smallCards[n], out smallResults[n])) n++;
            SmallTaken++;
        }
        if (n > 0)
        {
            Session = true;
            NextPage(QueueKind.Level);
            DronePicks.QueueList(smallCards, smallResults, n);
            return;
        }
        int at = IndexOf(QueueKind.Level);
        if (at >= 0) { if (!DronePicks.ResolveHeld) Open(at); return; }   // (the last card lands before the next deals)
        at = IndexOf(QueueKind.Chest);
        if (at >= 0) { Open(at); return; }                                // (the next box comes in while the items fly)
        at = IndexOf(QueueKind.Vault);
        if (at >= 0) { Open(at); return; }
        if (DronePicks.ResolveHeld) return;
        if (beatAt < 0f) { beatAt = Now; Beats++; return; }
        if (Now - beatAt < BeatSeconds) return;
        Draining = false; speed = 1f;
        DronePicks.AwaitPress();
    }
}
