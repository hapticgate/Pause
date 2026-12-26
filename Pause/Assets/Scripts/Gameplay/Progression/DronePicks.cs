using System.Collections.Generic;
using UnityEngine;

// THE PICK'S FLOW (RunLevel.Active; docs/dust-levelup.md). A pick is QUEUED by a level-up (RunLevel), an elite chest or a
// boss vault (DroneChestPickup; how many it gives: BoxGifts). The runner opens the next one as soon as
// the run is in ordinary flight (never over a scripted entrance, a transition, a hint's self-pause or a death). A BOX's
// rewards (chest or vault) go ahead of banked level-ups and open as soon as its opening is over: no onboarding wait, and
// also on a planet's approach or with a portal open (CanOpen):
//
//   OPEN     the world freezes exactly as on a pause, but FOR FREE (HoldsWorld: moveBackGround; FreePress: no pause is
//            spent on any press while it is up); PAUSED! is stamped over it and the three cards deal as reels (the reveal:
//            DealStart / ReelGap / ReelSeconds); one tap during the reveal skips it WITHOUT picking (SkipReveal)
//   TAP      a card: it is applied to the squad (DronePickDeck.Apply) and the drone that changed flashes
//   REROLL   costs ONE PAUSE and star dust collected THIS RUN (15, 30, 60, 120 ... doubling with no ceiling: RerollCostFor)
//            and deals the same three rarities again; greyed out with no pause left or too little dust collected
//   BANISH   swipe a NEW-type card sideways: that type is out for the rest of the run (3 a run) and the card is redrawn
//   FLY      the card flies into its drone (DronePickView), HOLD TO FLY shows. The finger is up, so the world stays frozen as
//            on a pause; the press that flies on is free too (AwaitingResume), and nothing restarts under a finger: it waits for the press.
//
// Nothing here is ever sold: rerolls cost a pause and the run's own dust, chests and vaults come from kills.
public static class DronePicks
{
    struct Pending
    {
        public PickSource source; public int index, of; public bool box; public BoxTier tier;   // (box: an elite chest's or boss vault's one page)
        // THE UPGRADE QUEUE: a level dealt as the player opened it
        public PickCard[] dealt; public PickRarity[] dealtRarities; public bool dustPick;
    }
    static readonly List<Pending> queue = new List<Pending>();

    public static bool IsOpen { get; private set; }
    // A MAXED-OUT LEVEL-UP: the squad has nothing left to raise, so the three cards are star dust (MaxedReward, 5..25 each) and the
    // player takes one home. No pause is spent, and it cannot be rerolled.
    public static bool IsDustPick { get; private set; }
    public static int DustPicksOpened { get; private set; }
    // A BOX is open, elite chest or boss vault (DroneVaultLineView): ALL its items were rolled and applied when it opened, the fusion and
    // evolutions it could make included (nothing to choose). The popup shows them on ONE page (VaultCards / VaultResults), a tap hands
    // them over (CollectVault).
    public static bool IsVault { get; private set; }
    public static BoxTier VaultTier { get; private set; }
    public static int VaultMax { get { return Boosters.RunHaulActive ? VaultLine.Most : VaultLine.Max; } }   // (CHEST HAUL raises the cap)
    public static PickCard[] VaultCards { get; private set; }
    public static DronePickDeck.Result[] VaultResults { get; private set; }
    // The page on show is not the boss vault's: its heading (null: the vault).
    public static string LineTitle { get; private set; }
    public static int VaultEvolutions { get; private set; }   // fusions the vault's items made and merged on their own
    public static int VaultFusions { get; private set; }      // fusions (two E3 evolutions) the vault made
    public static int VaultDust { get; private set; }         // items that could not be used and paid star dust instead
    static int revealCards = DronePickDeck.Cards;
    // The reveal's length for the cards on show (a one-card gift or an evolution has one reel).
    public static float RevealLength { get { return IsVault ? VaultLine.Length(revealCards) : DealStart + ReelGap * (revealCards - 1) + ReelSeconds + FaceInSeconds; } }
    // A box's rewards go ahead of banked level-ups (their own order kept).
    static int NextIndex
    {
        get
        {
            for (int i = 0; i < queue.Count; i++) if (queue[i].source != PickSource.LevelUp) return i;
            return 0;
        }
    }
    static bool NextIsBox { get { return queue.Count > 0 && queue[NextIndex].source != PickSource.LevelUp; } }
    // A chest's or vault's reward is still queued.
    public static bool BoxPending { get { return RunLevel.Active && (NextIsBox || UpgradeQueue.Draining); } }
    // The gateway waits for this: a pick on screen or awaiting the press, a box's reward, or a level-up about to open.
    public static bool HoldsGateway
    {
        get { return RunLevel.Active && (IsOpen || AwaitingResume || BoxPending || UpgradeQueue.HoldsWorld || (queue.Count > 0 && !HeldForOnboarding)); }
    }
    public static int Gifts { get; private set; }
    public static bool StampCarried { get; private set; }   // PAUSED! is already up (the drain's next card): it does not slam again
    public static PickSource Source { get; private set; }
    public static PickCard[] Cards { get; private set; }
    public static PickRarity[] Rarities { get; private set; }
    public static int VaultIndex { get; private set; }   // 1-based, of VaultOf (0: not a vault)
    public static int VaultOf { get; private set; }
    public static int PendingCount { get { return queue.Count; } }
    public static int Version { get; private set; }      // bumped when the cards on show change

    // ---- counters (tests) ----
    public static int Opened { get; private set; }
    public static int Taken { get; private set; }
    public static int Rerolls { get; private set; }
    public static int Banishes { get; private set; }
    public static PickCard LastTaken { get; private set; }
    public static DronePickDeck.Result LastResult { get; private set; }
    public static float OpenedAt { get; private set; }      // when the cards were last dealt (open, reroll): the reels run from here
    public static float StampedAt { get; private set; }     // when the pick opened: the PAUSED! stamp runs from here (a reroll does not slam again)

    // THE REVEAL (the PAUSED! popup): the cards deal as three reels, one after another. The rarity colour is on the plate from the
    // start, the face lands after; only what was ALREADY rolled is shown (the reel shows the three dealt cards' icons, never an
    // invented one). One tap during it skips to the end WITHOUT picking (SkipReveal).
    // (the last face slides in for FaceInSeconds after its reel stops: taps and the skip count only once it is all still)
    public const float DealStart = .32f, ReelGap = .2f, ReelSeconds = .38f, FaceInSeconds = .18f;
    public const float RevealSeconds = DealStart + ReelGap * (DronePickDeck.Cards - 1) + ReelSeconds + FaceInSeconds;
    public static bool RevealSkipped { get; private set; }
    public static int Skips { get; private set; }
    // Seconds into the reveal (a skipped one is over).
    public static float RevealSince(float now) { return RevealSkipped ? 60f : (now - OpenedAt) * UpgradeQueue.Speed; }
    public static bool RevealDone(float now) { return RevealSince(now) >= RevealLength; }
    public static bool SkipReveal()
    {
        if (!IsOpen || RevealSkipped || RevealDone(Now)) return false;
        Skips++;
        RevealSkipped = true;
        return true;
    }
    // After a pick closes, the next one waits this long (unscaled): the card's flight into its drone plays out first.
    public const float ResolveGap = .6f;
    static float closedUnscaled = -100f;
    // The last pick's card is still flying: the next one waits (in play, or when a test gives the clock).
    public static bool ResolveHeld { get { return (Application.isPlaying || ResolveClock != null || ClockForTests != null) && (ResolveClock != null ? ResolveClock() : Now) - closedUnscaled < resolveGap / UpgradeQueue.Speed; } }
    static float resolveGap = ResolveGap;   // (a vault's items fly longer than one card: CollectVault lengthens it)
    public static System.Func<float> ResolveClock;   // tests (null: Time.unscaledTime, and only in play: edit-mode time does not advance)

    // The pick screens' real-time clock: deals, holds, flights and the box openings all read it (tests drive it).
    public static System.Func<float> ClockForTests;
    public static float Now { get { return ClockForTests != null ? ClockForTests() : Time.unscaledTime; } }

    // THE FORTUNE METER (docs/drone-v3-design.md 5.3): the deck has no pity yet, so it reads 0 of 0 and the popup draws nothing.
    // The deck's pity PR sets FortuneMax (14) and FortunePips; the popup already draws one pip per count.
    public static int FortuneMax { get; set; }
    public static int FortunePips { get; set; }
    public const int FortuneCap = 14;

    // Tests: the rolls (0..1); null = UnityEngine.Random.
    public static System.Func<float> Roll;
    static float R() { return Roll != null ? Roll() : Random.value; }

    public static void BeginRun()
    {
        queue.Clear();
        LineTitle = null;
        IsVault = false; VaultCards = null; VaultResults = null; VaultEvolutions = VaultFusions = VaultDust = 0; VaultTier = BoxTier.Normal; resolveGap = ResolveGap;
        IsDustPick = false; DustPicksOpened = 0; Gifts = 0; StampCarried = false; revealCards = DronePickDeck.Cards;
        IsOpen = false; Cards = null; Rarities = null; VaultIndex = VaultOf = 0;
        lastClosedAt = -1f;
        Opened = Taken = Rerolls = Banishes = AutoTaken = 0;
        ShotAtomHud.ClearGains();
        RerollDustSpent = 0f; RerollPausesSpent = 0;
        awaitingResume = false; cardPress = false; resumeHeld = false; fingerWasDown = false; revealPress = false; heldSince = -1f;
        RevealSkipped = false; Skips = 0; closedUnscaled = -100f;
        DroneChestOpening.ResetForRun();
        Version++;
    }

    // (A run opens with NO pick: the ship flies its own signature drone, DroneStarters; every later drone, module, evolution and
    //  fusion is offered by a level-up, a chest or a vault.)

    public static void Queue(PickSource source)
    {
        if (!RunLevel.Active) return;
        queue.Add(new Pending { source = source });
        DronePickRunner.Ensure();
    }

    // A loot box was caught: `count` upgrades, ALL ON ONE PAGE (Deal rolls and applies them). Returns count.
    public static int QueueBox(PickSource source, int count, BoxTier tier = BoxTier.Normal)
    {
        if (!RunLevel.Active || count <= 0) return 0;
        queue.Add(new Pending { source = source, index = 1, of = count, box = true, tier = tier });
        DronePickRunner.Ensure();
        return count;
    }

    // A boss vault: 1, 3 or 5 picks (70 / 25 / 5 %), each on the Boss odds. Returns how many.
    public static int QueueVault(float roll = -1f)
    {
        if (!RunLevel.Active) return 0;
        int n = DronePickDeck.RollVaultPicks(roll >= 0f ? roll : R());
        for (int i = 0; i < n; i++) queue.Add(new Pending { source = PickSource.BossVault, index = i + 1, of = n });
        DronePickRunner.Ensure();
        return n;
    }

    // The next queued pick may take the screen. A level-up: the run is in ordinary flight. A box's reward: the same, but
    // the onboarding does not hold it, and neither does a portal or a planet that is only waiting for the pilot.
    public static bool CanOpen
    {
        get
        {
            bool free = RunLevel.Active && !buttonClicks.playerDied && score.RunHasStarted && !WorldEntry.Active && !ScriptedFlight &&
                        !BossEncounter.ScriptedEntrance && !FirstTimeHints.HoldsWorld && DroneChestOpening.Playing == 0 &&
                        !ReviveOffer.IsOpen && !ReviveOffer.WaitingForPress;   // (the revive card has the screen: nothing opens over it)
            return free && (NextIsBox || (!WorldTransition.InProgress && !HeldForOnboarding));
        }
    }

    // A sequence is flying the ship (a lift-off's beat counts, unless it is standing still for these very rewards).
    public static bool ScriptedFlight
    {
        get
        {
            if (Planetfall.HoldsShip || PortalArrival.Active || OrbitSling.Active) return true;
            var lift = Liftoff.Live;
            if (lift == null) return false;
            return lift.State == Liftoff.Stage.Rise || (lift.State == Liftoff.Stage.Beat && !lift.AwaitingRewards);
        }
    }

    // LEVEL-UPS NEVER INTERRUPT THE FIRST FLIGHT'S TEACHING (user, 2026-12-14: "make sure the tutoral is not intrupted by
    // level ups for the first time else its jaring"). The picks are BANKED (they stay queued; dust still drops and the
    // bar still fills) while the game's own onboarding state says it is teaching -- no flag of this feature's own:
    //   * a flagged practice run (startMenu.youAreInTutorial): RunLevel.Active is false, nothing levels at all;
    //   * the first real run after the cold open, while it is still eased (FirstFlightRamp.Easing: its 75 s in World 1,
    //     the stretch the blink, star dust, shot atom and mine hints are spread over) -- and dust counts for less there, so
    //     at most one level-up is banked (RunLevel.FirstFlightXpShare / FirstFlightLevelUps);
    //   * for the rest of that first run, FirstRunPickGap after the last pick closed (FirstRunGapHolds);
    //   * any first-time hint chip on screen, waiting its turn, or holding the world (FirstTimeHints.Runner: Showing,
    //     Queued, SelfPausing) -- in every run, so a pick never stacks on a hint.
    // When none of that holds they open one after another, none lost.
    public static bool HeldForOnboarding
    {
        get
        {
            if (FirstFlightRamp.Easing) return true;
            if (FirstRunGapHolds) return true;
            var hints = FirstTimeHints.Runner;
            return hints != null && (hints.Showing || hints.Queued > 0 || hints.SelfPausing);
        }
    }

    // ON THE FIRST-EVER RUN, NEVER TWO PICK SCREENS IN A ROW (user: "dont hit the player with 3 upgrade offer the first time
    // they are playing back to back"). For the whole of that run (FirstFlightRamp.Active: the first real run after the cold
    // open, the game's own mark) a pick opens only FirstRunPickGap seconds of flight after the one before it closed --
    // banked level-ups, a chest's and a vault's picks alike. Flight time (Time.time): a pause does not run it down.
    // Every later run: picks open as soon as the run is in ordinary flight.
    public const float FirstRunPickGap = 20f;
    public static System.Func<float> ClockOverride;   // tests (null: Time.time)
    static float Clock { get { return ClockOverride != null ? ClockOverride() : Time.time; } }
    static float lastClosedAt = -1f;
    public static bool FirstRunGapHolds { get { return FirstFlightRamp.Active && lastClosedAt >= 0f && Clock - lastClosedAt < FirstRunPickGap; } }

    // THE FIRST PICK EVER IS INTRODUCED: one first-time hint chip (HintId.LevelUp, "Level up! Pick one upgrade", the
    // standard chip), shown once per install just before it; the pick waits for the chip like for any other.
    public static bool IntroDue { get { return RunLevel.Active && !FirstTimeHints.Seen(HintId.LevelUp); } }

    // One step of opening (DronePickRunner, every frame): the intro chip first if it is owed, else the next queued pick.
    // True when a pick opened.
    public static bool TryOpen()
    {
        if (IsOpen || queue.Count == 0 || ReviveOffer.IsOpen || ReviveOffer.WaitingForPress) return false;
        // something the player opened from the queue (or the drain): nothing else holds it back
        bool session = UpgradeQueue.HoldsWorld;
        if (session ? buttonClicks.playerDied || DroneChestOpening.Playing > 0 : !CanOpen) return false;
        if (ResolveHeld) return false;   // (the last card is still flying into its drone)
        bool random = RandomMode.InRun;
        // a box on its way to the ship goes first: a level-up due at the same moment waits until the box is finished
        if (!session && !NextIsBox && !random && DroneChestPickup.Incoming) return false;
        // RANDOM MODE: taken the moment it is earned, no popup and no stop (also what was still waiting when a boss fell). A
        // boss vault keeps its show: that fight is over.
        if (random && queue[NextIndex].source != PickSource.BossVault)
        {
            if (DroneChestOpening.InFlight > 0 && NextIsBox) return false;   // (its items land when the chest breaks open)
            if (!ReviveOffer.IsOpen && !ReviveOffer.HoldsWorld && !ReviveOffer.WaitingForPress) TakeNext();
            return false;
        }
        if (session) return OpenNext();
        if (IntroDue && !NextIsBox)
        {
            var hints = FirstTimeHints.Runner;
            if (hints != null && hints.Fire(HintId.LevelUp)) return false;   // (the chip is up or queued: HeldForOnboarding now)
            FirstTimeHints.MarkSeen(HintId.LevelUp);                        // (no chip can be shown: never hold the pick for it)
        }
        return OpenNext();
    }

    // Deals the next queued pick and puts it up. False: nothing queued, or one is already up.
    public static bool OpenNext()
    {
        if (IsOpen || queue.Count == 0) return false;
        Deal();
        IsOpen = true; OpenedAt = StampedAt = Now;
        // PAUSED! slams as the page comes up (never over the box as it opens); in the drain, levels one after another carry it, settled
        StampCarried = UpgradeQueue.Draining && Source == PickSource.LevelUp && UpgradeQueue.Pages > 1;
        if (StampCarried) StampedAt = OpenedAt - 60f;
        DroneChestOpening.HandedOver();
        RevealSkipped = false; revealPress = false;
        cardPress = fingerWasDown = TouchInput.IsPressed;   // (one input sample for both: a finger already down is not a NEW press when the runner first sees it)   // the finger that was flying is not a tap on a card, and never steers under it
        Version++;
        return true;
    }

    public static int AutoTaken { get; private set; }   // upgrades RANDOM UPGRADES took (tests)

    // RANDOM UPGRADES: the next queued pick is dealt exactly as ever and taken for the pilot: a level-up's (or an old chest's)
    // card is one of the three at even odds; a box's items are the squad's as it is dealt (Deal). Nothing is held, no pause is
    // spent and no press is waited for.
    static void TakeNext()
    {
        Deal();
        var cards = Cards;
        if (IsVault)
        {
            int got = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                if (!VaultResults[i].ok) continue;
                got++; AutoTaken++;
                Celebrate(cards[i], VaultResults[i]);
                ShotAtomHud.Announce(cards[i], VaultResults[i]);
            }
            if (got > 0) Haptics.Play(Haptics.Pulse.Light);
        }
        else
        {
            int first = Mathf.Clamp(Mathf.FloorToInt(R() * cards.Length), 0, cards.Length - 1);
            bool taken = false;
            // a ready evolution or fusion among the cards is taken before anything else
            for (int k = 0; !taken && k < cards.Length; k++)
            {
                var c = cards[(first + k) % cards.Length];
                if (c.kind == PickKind.Combo || c.kind == PickKind.Fusion) taken = AutoApply(c, true);
            }
            for (int k = 0; !taken && k < cards.Length; k++) taken = AutoApply(cards[(first + k) % cards.Length], true);
        }
        IsVault = false; IsDustPick = false; Cards = null; Rarities = null;
        lastClosedAt = Clock;
        closedUnscaled = ResolveClock != null ? ResolveClock() : Now;
        Version++;
    }

    static bool AutoApply(PickCard card, bool counts)
    {
        var result = DronePickDeck.Apply(card, counts);
        if (!result.ok) return false;
        Record(card, result);
        AutoTaken++;
        Celebrate(card, result);
        ShotAtomHud.Announce(card, result);
        Haptics.Play(Haptics.Pulse.Light);
        return true;
    }

    // A card the squad took: the counters, the achievements and the Atlas Log.
    static void Record(PickCard card, DronePickDeck.Result result)
    {
        LastTaken = card; LastResult = result; Taken++;
        LevelUpAchievements.OnCardTaken(card, Source);
        if (Achievements.Real)   // a developer-mode run never writes the real Atlas Log's discoveries
        {
            DroneDiscoveryStore.OnCardTaken(card);
            // LIMIT BREAK: the overcharge also raised another drone, which counts as reaching that level
            if (result.overcharged) DroneDiscoveryStore.Note(result.bonusType, result.bonusLevel);
        }
    }

    // The next queued pick is dealt: its cards are rolled (a box: rolled and applied).
    static void Deal()
    {
        int at = NextIndex;
        var p = queue[at];
        queue.RemoveAt(at);
        Source = p.source; VaultIndex = p.index; VaultOf = p.of; resolveGap = ResolveGap;
        IsDustPick = false;
        IsVault = p.box;
        LineTitle = null;
        if (p.dealt != null)
        {
            Cards = p.dealt; Rarities = p.dealtRarities; IsDustPick = p.dustPick;
            if (IsDustPick) DustPicksOpened++;
        }
        else if (p.box)
        {
            RollBox(p.of, p.tier);
            Rarities = null; Cards = VaultCards; Gifts++;
            if (p.source == PickSource.EliteChest) LineTitle = (p.tier == BoxTier.Normal ? "" : p.tier == BoxTier.Elite ? "EPIC " : BoxGifts.TierWord(p.tier) + " ") + "ELITE CHEST";   // (never "ELITE ELITE CHEST")
        }
        else if (p.source == PickSource.LevelUp)
        {
            PickCard[] cards; PickRarity[] rarities; bool dust;
            DealLevel(out cards, out rarities, out dust);
            Cards = cards; Rarities = rarities; IsDustPick = dust;
            if (dust) DustPicksOpened++;
        }
        else
        {
            Rarities = DronePickDeck.RollRarities(p.source, R);
            Cards = DronePickDeck.Fill(Rarities, R, p.source == PickSource.EliteChest || p.source == PickSource.BossVault);
            // (an evolution or a fusion wears its own rarity, whatever its place rolled)
            for (int i = 0; i < Cards.Length && i < Rarities.Length; i++)
                if (Cards[i].kind == PickKind.Combo || Cards[i].kind == PickKind.Fusion) Rarities[i] = Cards[i].rarity;
        }
        revealCards = Cards.Length;
        Opened++;
    }

    // ---- THE UPGRADE QUEUE (docs/upgrade-queue.md) ----
    public static float NextRoll() { return R(); }

    // A level-up's three cards on the squad as it is now (a maxed squad's: star dust, MaxedReward).
    public static void DealLevel(out PickCard[] cards, out PickRarity[] rarities, out bool dustPick)
    {
        dustPick = DronePickDeck.SquadMaxed;
        if (dustPick)
        {
            cards = DronePickDeck.DealMaxed(R);
            rarities = new PickRarity[cards.Length];
            for (int i = 0; i < cards.Length; i++) rarities[i] = cards[i].rarity;
            return;
        }
        rarities = DronePickDeck.RollRarities(PickSource.LevelUp, R);
        cards = DronePickDeck.Fill(rarities, R, false);
        // (an evolution or a fusion wears its own rarity, whatever its place rolled)
        for (int i = 0; i < cards.Length && i < rarities.Length; i++)
            if (cards[i].kind == PickKind.Combo || cards[i].kind == PickKind.Fusion) rarities[i] = cards[i].rarity;
    }

    // A dealt level the player opened: it goes up as dealt.
    public static void QueueDealt(PickCard[] cards, PickRarity[] rarities, bool dustPick)
    {
        queue.Add(new Pending { source = PickSource.LevelUp, dealt = cards, dealtRarities = rarities, dustPick = dustPick });
        DronePickRunner.Ensure();
    }

    // The queue takes the screen: a pick's press that is still owed is over.
    public static void HoldForSession() { awaitingResume = false; cardPress = false; resumeHeld = false; revealPress = false; }
    // It gives the screen back: the world waits for a new press, as after any pick.
    public static void AwaitPress() { if (!resumeHeld) awaitingResume = true; }

    // The player took card `i`.
    public static DronePickDeck.Result Choose(int i)
    {
        if (!IsOpen || IsVault || Cards == null || i < 0 || i >= Cards.Length) return default(DronePickDeck.Result);
        var card = Cards[i];
        var result = DronePickDeck.Apply(card, true);
        if (!result.ok) return result;
        Record(card, result);
        IsOpen = false; Cards = null;
        lastClosedAt = Clock;
        closedUnscaled = ResolveClock != null ? ResolveClock() : Now;
        awaitingResume = true;
        Version++;
        Celebrate(card, result);
        return result;
    }

    // A BOX'S ROLL: count upgrades, each rolled on the squad as the last one left it, spread over different items, and applied at once;
    // then every fusion and evolution that is ready is made on its own (a callout on the page). With nothing left to raise an item is
    // star dust (DronePickDeck.GiftUpgrade), so nothing is lost and nothing is refused.
    static readonly PickCard[] vaultBuf = new PickCard[VaultLine.Most];
    static readonly DronePickDeck.Result[] vaultResBuf = new DronePickDeck.Result[VaultLine.Most];
    static readonly List<DroneType> boxGiven = new List<DroneType>(16);
    static void RollBox(int count, BoxTier tier)
    {
        boxGiven.Clear();
        VaultTier = tier; VaultEvolutions = 0; VaultFusions = 0; VaultDust = 0;
        int n = 0;
        // THE CAP: a vault holds at most VaultMax (6; 9 in a CHEST HAUL run) items in all. Whatever is ready to be made (a fusion, evolutions: up to 3, the ones
        // waiting AND the ones the last item made possible) keeps its room, so the rolled items fill what is left (one item that readies several at once can still leave a surplus evolution for the next vault).
        for (int k = 0; k < count && n + ReadyExtras() < VaultMax; k++)
        {
            var card = DronePickDeck.GiftUpgrade(R, boxGiven);
            if (AddVaultItem(card, ref n) && vaultBuf[n - 1].kind == PickKind.Dust) VaultDust++;   // (what was added: an item nothing could use became dust)
        }
        // THE VAULT MAKES EVERYTHING THAT IS READY, up to three more items (and never past VaultMax in all): a ready fusion first (two E3 evolutions), then every ready
        // evolution -- the ones its own items made possible AND the ones that were already waiting (a drone that reached L7 on a
        // level-up card with its module flying). Before, only the fresh ones merged, so a waiting evolution was never made by a vault.
        int extra = 0;
        PickCard fusion;
        if (n < VaultMax && DronePickDeck.ReadyFusion(out fusion) && AddVaultItem(fusion, ref n)) { VaultFusions++; extra++; }
        ulong tried = 0UL;
        while (extra < 3 && n < VaultMax)
        {
            ulong ready = DronePickDeck.ReadyEvolutions() & ~tried;
            if (ready == 0UL) break;
            int bit = 0;
            while ((ready & (1UL << bit)) == 0UL) bit++;
            tried |= 1UL << bit;
            if (AddVaultItem(DronePickDeck.EvolutionCard(bit), ref n) && vaultBuf[n - 1].kind == PickKind.Combo) { VaultEvolutions++; extra++; }
        }
        VaultCards = new PickCard[n]; VaultResults = new DronePickDeck.Result[n];
        System.Array.Copy(vaultBuf, VaultCards, n); System.Array.Copy(vaultResBuf, VaultResults, n);
    }

    // How many extra items the vault is about to make from the squad as it stands (a ready fusion, then ready evolutions; at most 3).
    static int ReadyExtras()
    {
        int k = 0;
        PickCard fusion;
        if (DronePickDeck.ReadyFusion(out fusion)) k++;
        for (ulong ready = DronePickDeck.ReadyEvolutions(); ready != 0UL; ready &= ready - 1UL) k++;
        return Mathf.Min(3, k);
    }

    static bool AddVaultItem(PickCard card, ref int n)
    {
        var r = DronePickDeck.Apply(card);
        if (!r.ok && card.kind != PickKind.Dust)
        {
            // (never fewer items than the box promised: what cannot be applied pays star dust instead)
            card = MaxedReward.RollCard(R);
            r = DronePickDeck.Apply(card);
        }
        if (!r.ok) return false;
        vaultBuf[n] = card; vaultResBuf[n] = r; n++;
        Taken++;
        LevelUpAchievements.OnCardTaken(card, Source);
        if (Achievements.Real)   // (a developer-mode run never writes the real Atlas Log's discoveries, as in Choose)
        {
            DroneDiscoveryStore.OnCardTaken(card);
            if (r.overcharged) DroneDiscoveryStore.Note(r.bonusType, r.bonusLevel);
        }
        return true;
    }

    // The line is handed over: the drones that changed flash (the items were applied when the vault opened), the popup closes and the
    // world waits for the pilot's press like after any pick. Returns how many items. Never costs a pause.
    public static int CollectVault()
    {
        if (!IsOpen || !IsVault || VaultCards == null) return 0;
        int n = VaultCards.Length;
        Close();
        resolveGap = Mathf.Max(ResolveGap, DroneVaultLineView.FlySeconds + Mathf.Max(0, n - 1) * DroneVaultLineView.FlyGap + DroneVaultLineView.FadeSeconds + .15f);
        for (int i = 0; i < n; i++) if (VaultResults[i].ok) Celebrate(VaultCards[i], VaultResults[i]);
        return n;
    }

    static void Close()
    {
        IsOpen = false; IsVault = false; Cards = null;
        lastClosedAt = Clock;
        closedUnscaled = ResolveClock != null ? ResolveClock() : Now;
        awaitingResume = true;
        resolveGap = ResolveGap;
        Version++;
    }

    // REROLL COSTS ONE PAUSE AND THE RUN'S OWN STAR DUST (user, 2026-12-14: "reroll should cost a pause + stardust and the
    // cost for star dust should go be higher and higher"):
    //   the pause   one of the run's pauses, through the pause's own spend path (score.SpendPauseForPick: the HUD count, the
    //               out-of-pauses flash, the pause achievements). The last one may be spent, as a resume may.
    //   the dust    RerollBaseCost for the run's first reroll, x RerollCostGrowth for every one after, WITH NO CEILING:
    //               15, 30, 60, 120, 240, 480, 960 ... (only clamped short of an int overflow). Paid out of what THIS
    //               RUN has collected (score.SpendRunDust), so the end-of-run total shows less; never the saved wallet,
    //               never below zero.
    // Both are needed: with no pause left, or less dust collected than the cost, the reroll is refused and the button is
    // greyed out. Neither is taken unless both can be.
    public const int RerollBaseCost = 15, RerollCostGrowth = 2, RerollPauseCost = 1;
    public const int RerollCostMax = int.MaxValue / RerollCostGrowth;   // (the overflow guard only: about a billion)
    public static int RerollCostFor(int rerollsSoFar)
    {
        long cost = RerollBaseCost;
        for (int i = 0; i < rerollsSoFar && cost < RerollCostMax; i++) cost *= RerollCostGrowth;
        return (int)System.Math.Min(cost, (long)RerollCostMax);
    }
    public static int RerollCost { get { return RerollCostFor(Rerolls); } }
    public static float RerollDustSpent { get; private set; }   // this run
    public static int RerollPausesSpent { get; private set; }   // this run

    // (a pause lent for a PERFECT lift is not the pilot's to spend)
    public static bool RerollHasPause { get { return score.pauseCounter - PerfectPause.Lent >= RerollPauseCost; } }
    public static bool RerollHasDust { get { return score.RunDust + 1e-4f >= RerollCost; } }
    public static bool CanReroll { get { return IsOpen && !IsVault && !IsDustPick && RerollHasPause && RerollHasDust; } }

    // Spend a pause and the dust, deal the same rarities again.
    public static bool Reroll()
    {
        if (!CanReroll) return false;
        int cost = RerollCost;
        if (!score.SpendPauseForPick()) return false;
        if (!score.SpendRunDust(cost)) { score.pauseCounter += RerollPauseCost; return false; }   // (CanReroll checked both: not reached)
        RerollDustSpent += cost;
        RerollPausesSpent += RerollPauseCost;
        Rerolls++;
        LevelUpAchievements.OnReroll();
        Cards = DronePickDeck.Fill(Rarities, R, Source == PickSource.EliteChest || Source == PickSource.BossVault);
        OpenedAt = Now;
        RevealSkipped = false; revealPress = false;
        Version++;
        return true;
    }

    // Banish card `i`'s type for the run; the card is dealt again at the same rarity.
    public static bool Banish(int i)
    {
        if (!IsOpen || IsVault || Cards == null || i < 0 || i >= Cards.Length || !Cards[i].Banishable) return false;
        if (!DroneBuild.Banish(Cards[i].type)) return false;
        Banishes++;
        LevelUpAchievements.OnBanish();
        Cards[i] = DronePickDeck.Redraw(Rarities[i], Cards, i, R);
        Version++;
        return true;
    }

    // The drone that changed flashes and fires its three bright volleys; a recruit flies in.
    static void Celebrate(PickCard card, DronePickDeck.Result r)
    {
        var battery = FloatieBattery.Current;
        if (battery == null) return;
        battery.Refresh();
        if ((card.kind == PickKind.Recruit || (card.kind == PickKind.Fusion && r.otherSlot < 0)) && r.slot >= 0) battery.JoinDrone(r.slot, battery.transform.position + Vector3.up * 2f);   // (a fusion that merged in place has no new drone: it flashes)
        else if (r.slot >= 0) battery.NotifyUpgrade(r.slot);
        if (r.otherSlot >= 0) battery.NotifyUpgrade(r.otherSlot);
        // A MODULE LANDED: its chip pops onto the drone that took it (the drone's flash above is the landing)
        if (DroneTypes.IsModule(card.type) && r.slot >= 0 && (card.kind == PickKind.NewType || card.kind == PickKind.LevelUp)) DroneModuleLooks.PopOn(r.slot, card.type);
        if (r.overcharged && r.bonusSlot >= 0) { battery.NotifyUpgrade(r.bonusSlot); LimitBreakPulse.Kick(battery.gameObject); }
        RosterMoments.Play(card, r);
    }

    // ---- what the run asks (beside FirstTimeHints' own three, at the same six places) ----

    static bool awaitingResume, cardPress, resumeHeld, fingerWasDown, revealPress;

    // The pick is chosen and the world waits for the pilot's finger: the popup shows HOLD TO FLY. It is a resume exactly like a
    // pause's -- the press that flies on is free (FreePress) and spends no pause -- and nothing restarts under a finger: it waits for the press.
    public static bool AwaitingResume { get { return awaitingResume && !IsOpen; } }   // (false from the press that flies on: the prompt is gone while the pilot flies)

    // The world is held frozen: a pick is on screen.
    // (... or a chest / vault is splitting open, just before its pick: DroneChestOpening)
    public static bool HoldsWorld { get { return IsOpen || (DroneChestOpening.Showing && RunLevel.Active) || UpgradeQueue.HoldsWorld; } }
    // A press right now never spends a pause: any press while a pick is up, and the one that flies on after it.
    public static bool FreePress { get { return HoldsWorld || cardPress || awaitingResume || resumeHeld || UpgradeQueue.ForcedHold; } }
    // The pick is taken and the pilot has not pressed yet: the world stays frozen however many pauses are left (with none,
    // time would otherwise run under the flying card). The press that ends it is the resume.
    public static bool WaitingForPress { get { return (awaitingResume && !IsOpen && !resumeHeld) || UpgradeQueue.ForcedHold; } }
    // The press that is down belongs to the pick (it began while it was up): the ship stays where it is.
    public static bool PressOnCard { get { return cardPress || (IsOpen && TouchInput.IsPressed); } }

    // HOLD TO FLY is meant literally. A press that was already down when the world began to wait (put there while a page was
    // still playing, or rested there through the vault's line) is no new press, and nothing else would ever answer it: once it
    // has stayed this long under the prompt it flies on.
    public const float HeldResumeSeconds = .6f;
    static float heldSince = -1f;

    static void TickHeld(bool pressed, bool began)
    {
        // (queued picks that are about to open are not waited through; one held back for a box still flying in is)
        bool waiting = awaitingResume && !IsOpen && !HoldsWorld && !ReviveOffer.HoldsWorld && !FirstTimeHints.HoldsWorld &&
                       (queue.Count == 0 || !CanOpen || (!NextIsBox && DroneChestPickup.Incoming));
        if (!pressed || began || !waiting) { heldSince = -1f; return; }
        if (heldSince < 0f) { heldSince = Now; return; }
        if (Now - heldSince < HeldResumeSeconds) return;
        heldSince = -1f;
        cardPress = false; revealPress = false;
        resumeHeld = true; awaitingResume = false;
        LevelUpBurst.OnResume();
    }

    // THE SAFETY NET (FreezeWatch): whatever is up is finished with the least harm (nothing earned is thrown away) and no
    // press is owed any more.
    public static void Release()
    {
        if (IsOpen)
        {
            if (IsVault) CollectVault();
            else for (int i = 0; i < DronePickDeck.Cards && IsOpen; i++) Choose(i);
            if (IsOpen) Close();
        }
        awaitingResume = false; cardPress = false; resumeHeld = false; revealPress = false; heldSince = -1f;
    }

    // One frame of the finger (DronePickRunner; tests call it too).
    public static void TickFinger(bool pressed)
    {
        bool began = pressed && !fingerWasDown, ended = !pressed && fingerWasDown;
        fingerWasDown = pressed;
        TickHeld(pressed, began);
        if (IsOpen && began) { cardPress = true; if (!RevealDone(Now)) revealPress = true; }
        else if (!IsOpen && began && awaitingResume && !cardPress && !UpgradeQueue.HoldsWorld) { resumeHeld = true; awaitingResume = false; LevelUpBurst.OnResume(); }
        // a tap that began AND ended while the cards were still dealing skips the reveal; it never picks
        if (ended && revealPress) { revealPress = false; if (IsOpen) SkipReveal(); }
        if (ended)
        {
            if (cardPress) cardPress = false;
            else if (resumeHeld) resumeHeld = false;   // (the free press ends with the finger)
        }
    }
}
