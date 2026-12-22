using UnityEngine;

// Run-owned drone slots and firing modes. Weapon modifiers remain in ShotAtoms, per slot.
// Slot identity is stable: adding a drone never redistributes an existing build.
public enum DroneMode { Dormant = 0, Straight = 1, Alternating = 2, Aimed = 3 }

public static class DroneSquad
{
    // EVERY RUN HAS 3 DRONE BERTHS BUT STARTS WITH ONE ARMED DRONE (user, 2026-12-21: "the ship is deployed with its default drone already
    // armed ... only after levelling up do they get offers for arming"). BaseStartingSlots is every ship's berth count: slot 1 is lit
    // with its signature drone (DroneStarters, LightStarter), the other berths stay empty until a level-up offer arms them; no popup
    // opens at the start of a run. The colours no longer unlock berths. MaxStartingSlots mirrors it (an unbroken ship's start); MaxSlots is
    // the squad cap of every ship (6: the 3 berths + 3 Recruit cards; bosses recruit nothing in a dust level-up run).
    // LIMIT BREAK (ShipLimitBreak): the first step starts the run with 4, the full break with 5 (LimitStartingSlots), and a run may
    // never grow past the six-drone cap (RunCap = Capacity = 6). Every per-slot array is sized Capacity.
    public const int BaseStartingSlots = 3;
    public const int MaxStartingSlots = BaseStartingSlots, MaxSlots = 6, MaxCoreLevel = 4;
    // HARD CAP: NO RUN FLIES MORE THAN SIX DRONES, Limit Break included (user, 2026-12-22: "max it out at 6"). A broken ship only STARTS with more of
    // the six (4 or 5 of them armed by level-ups); bosses no longer recruit; Recruit cards (level-ups) grow ANY ship's squad up to six.
    public const int LimitStartingSlots = ShipLimitBreak.StartingDroneCap, Capacity = 6;
    public static int StartingSlots { get; private set; } = 1;
    // (kept for the callers that still ask: a ship's weapon level no longer unlocks drones, every ship starts with BaseStartingSlots)
    public static int UnlockedAtLevel(int level) => BaseStartingSlots;
    public static int StartingFor(int ship) => UnlockedAtLevel(ShipWeaponUpgrades.Level(ship)) + ShipLimitBreak.Drones(ship);
    // The most slots this run's squad may reach: the six-drone cap, or (limit broken) twice the starting drones, never past Capacity.
    public static int RunCapFor(int starting) => Mathf.Min(Capacity, Mathf.Max(MaxSlots, 2 * starting));
    public static int RunCap => RunCapFor(StartingSlots);
    // FUSIONS take a new berth only while the squad is under the six-drone cap (at six a fusion merges in place: DroneBuild.FuseLegendary)
    public static int FusionSlots { get; private set; }
    public static int RecruitCap => Mathf.Min(Capacity, RunCap + FusionSlots);
    static readonly DroneMode[] modes = new DroneMode[Capacity];
    static readonly int[] coreLevels = new int[Capacity];
    public static int Slots { get; private set; } = StartingSlots;
    public static int Version { get; private set; }
    // The run's signature drone (DroneStarters) is lit: once a run, the moment it is flying (LightStarter).
    public static bool StarterLit { get; private set; }
    public static int Selected { get; private set; }
    public static DroneMode PreferredMode { get; private set; } = DroneMode.Aimed;
    public static int ActiveCount
    {
        get { int n = 0; for (int i = 0; i < Slots; i++) if (IsActive(i)) n++; return n; }
    }
    public static bool IsActive(int slot) => slot >= 0 && slot < Slots && modes[slot] != DroneMode.Dormant;
    public static DroneMode Mode(int slot) => slot >= 0 && slot < Slots ? modes[slot] : DroneMode.Dormant;
    public static int CoreLevel(int slot) => slot >= 0 && slot < Slots ? coreLevels[slot] : 0;
    // A drone with a FIXED core (Missile Pod, Sentry, Cluster Swarm: DroneTypes.CoreLevelOf) keeps the old +25% a core level in a run too;
    // a form drone whose core is its level takes the run step.
    public static float RateBonus(int slot)
    {
        if (RunLevel.Active && !DroneTypes.CoreIsLevel(DroneBuild.TypeOf(slot))) return Mathf.Max(0, CoreLevel(slot) - 1) * LegacyRateStep;
        return RateBonusAt(CoreLevel(slot));
    }
    // +25% fire rate a core level past 1; in a dust level-up run (L1..L7) a level is worth a third less (RunRateStep: L7 = +100%, what L5 was)
    public const float LegacyRateStep = .25f, RunRateStep = LegacyRateStep * 4f / (DroneTypes.MaxLevel - 1);
    // The run step regardless of the flag: what the Atlas Log lines and the pick cards say (a real run is always on it)
    public static float RunRateBonusAt(int level) => level >= DroneTypes.MasteryLevel ? MasteryRateBonus : Mathf.Max(0, level - 1) * RunRateStep;
    public const float MasteryRateBonus = 1.25f;   // the Mastery keeps the old +125%
    public static float RateBonusAt(int coreLevel) => RunLevel.Active ? RunRateBonusAt(coreLevel) : Mathf.Max(0, coreLevel - 1) * LegacyRateStep;
    public static void BeginRun(int startingSlots = -1)
    {
        // an explicit count (tests, tools) may ask for the limit-break starting cap; the flown ship's is StartingFor
        // (the flagged practice run keeps its single drone: it teaches the basics before the squad)
        StartingSlots = Mathf.Clamp(startingSlots > 0 ? startingSlots : startMenu.youAreInTutorial ? 1 : StartingFor(ShipId.Equipped()), 1, LimitStartingSlots);
        Slots = StartingSlots; Selected = 0; PreferredMode = DroneMode.Aimed; StarterLit = false; FusionSlots = 0;
        for (int i = 0; i < Capacity; i++) { modes[i] = DroneMode.Dormant; lastMode[i] = DroneMode.Dormant; coreLevels[i] = 0; returnIn[i] = 0f; }
        KnockOuts = 0;
        Version++;
    }
    // ShotAtoms and editor fixtures share the same slot limit. Pickups never call this;
    // normal coins cannot grant a locked dock slot.
    public static void SetSlots(int count)
    {
        count = Mathf.Clamp(count, 1, Mathf.Max(RunCap, RecruitCap));
        if (Slots == count) return;
        Slots = count; Selected = Mathf.Clamp(Selected, 0, count - 1); Version++;
    }
    public static void Select(int slot)
    {
        if (slot < 0 || slot >= Slots || Selected == slot) return;
        Selected = slot; Version++;
    }
    public static string Name(DroneMode mode)
    {
        switch (mode)
        {
            case DroneMode.Straight: return "STRAIGHT";
            case DroneMode.Alternating: return "SWEEP";
            case DroneMode.Aimed: return "AIMED";
            default: return "DORMANT";
        }
    }
    public static Color Colour(DroneMode mode)
    {
        switch (mode)
        {
            case DroneMode.Straight: return new Color(.35f, .9f, 1f);
            case DroneMode.Alternating: return new Color(1f, .7f, .25f);
            case DroneMode.Aimed: return new Color(.6f, 1f, .4f);
            default: return new Color(.3f, .37f, .44f);
        }
    }
    public static int EmptySlot()
    {
        for (int i = 0; i < Slots; i++) if (!IsActive(i)) return i;
        return -1;
    }
    public static int CoreRecipient(DroneMode mode)
    {
        if (mode == DroneMode.Dormant) return -1;
        int empty = EmptySlot();
        if (empty >= 0) return empty;
        int best = -1, lowest = int.MaxValue;
        for (int i = 0; i < Slots; i++)
            if (modes[i] == mode && coreLevels[i] < MaxCoreLevel && coreLevels[i] < lowest)
            { best = i; lowest = coreLevels[i]; }
        if (best >= 0) return best;
        // A differently labelled core can explicitly reprogram the weakest nonmatching slot;
        // the pickup preview must show the old/new mode before collection.
        for (int i = 0; i < Slots; i++)
            if (modes[i] != mode && coreLevels[i] < lowest)
            { best = i; lowest = coreLevels[i]; }
        return best;
    }
    public struct CoreCatch
    {
        public int slot, beforeLevel, level;
        public DroneMode beforeMode, mode;
        public bool activated, maxed;
    }
    public static CoreCatch CollectCore(DroneMode mode)
    {
        int slot = CoreRecipient(mode);
        var got = new CoreCatch { slot = slot, mode = mode, maxed = slot < 0 };
        if (slot < 0) return got;
        got.beforeMode = modes[slot]; got.beforeLevel = coreLevels[slot];
        got.activated = !IsActive(slot);
        coreLevels[slot] = modes[slot] == mode ? Mathf.Min(MaxCoreLevel, coreLevels[slot] + 1) : 1;
        modes[slot] = mode; lastMode[slot] = mode; got.level = coreLevels[slot];
        PreferredMode = mode; Selected = slot; Version++;
        return got;
    }
    public static int ModifierRecipient(ShotAtom atom)
    {
        for (int i = 0; i < Slots; i++)
            if (!IsActive(i) && ShotAtoms.Level(i, atom) < ShotAtomTuning.MaxLevel) return i;
        int best = -1, lowest = int.MaxValue;
        for (int i = 0; i < Slots; i++)
        {
            int level = ShotAtoms.Level(i, atom);
            if (level < ShotAtomTuning.MaxLevel && level < lowest) { best = i; lowest = level; }
        }
        return best;
    }
    // THE FIRST DRONE IS STRAIGHT, THE REST RANDOM (user, 1.3.0: "relace the first drone from aimed to straight one and rest
    // all random"). The run's first drone (LightStarter) is its ship's signature drone (DroneStarters); StarterMode is only the
    // plain gun it is in a run without the dust level-ups. A drone that lights up any other way -- a TWIN coin
    // waking a dormant slot, a boss's recruit -- rolls its firing mode (RollMode: STRAIGHT / SWEEP / AIMED, a third each). A
    // knocked-out drone that comes back keeps the mode it had (lastMode). A caught core still sets its own mode (CollectCore).
    public const DroneMode StarterMode = DroneMode.Straight;
    static readonly DroneMode[] lastMode = new DroneMode[Capacity];
    // Tests: the roll (0..1); null = UnityEngine.Random.
    public static System.Func<float> ModeRoll;
    public static DroneMode RollMode(float roll)
    {
        return (DroneMode)(1 + Mathf.Min(2, Mathf.FloorToInt(Mathf.Clamp01(roll) * 3f)));
    }
    public static bool Activate(int slot)
    {
        if (slot < 0 || slot >= Slots || IsActive(slot)) return false;
        var mode = lastMode[slot] != DroneMode.Dormant ? lastMode[slot] : RollMode(ModeRoll != null ? ModeRoll() : Random.value);
        modes[slot] = mode; lastMode[slot] = mode; coreLevels[slot] = 1; Selected = slot; Version++;
        return true;
    }
    // THE SIGNATURE DRONE (DroneStarters): drone 1 lights up on its own once the run is flying, at level 1 -- there is no starter
    // coin any more. In a dust level-up run it is typed (its ship's own drone, DroneBuild); in a run without them it is the
    // plain StarterMode gun. Never in the tutorial, which keeps its own lessons.
    public static void LightStarter()
    {
        if (StarterLit || startMenu.youAreInTutorial || buttonClicks.playerDied || !WorldManager.Flying) return;
        if (!LightStarterNow(ShipId.Equipped())) return;
        var battery = FloatieBattery.Current;
        if (battery != null) { battery.Refresh(); battery.NotifyUpgrade(0); }
    }

    // Lights drone 1 as `ship`'s signature drone (tests and tools call it directly). False when it was lit already.
    public static bool LightStarterNow(int ship)
    {
        if (StarterLit || Slots < 1) return false;
        StarterLit = true;
        if (RunLevel.Active)
        {
            // Drone 1, unless a pick already typed it (a slot some other path lit is an open Gunner by now, which SetType retypes):
            // then the first open slot. A typed slot is never written over (the build and the squad would disagree); with no room,
            // or the type already held, the run keeps the build it has.
            int slot = DroneBuild.IsOpen(0) ? 0 : DroneBuild.OpenSlot();
            if (slot >= 0) DroneBuild.SetType(slot, DroneStarters.TypeFor(ship), 1);
        }
        else if (!IsActive(0)) { SetBuild(0, StarterMode, 1); Select(0); }   // (the legacy flag-off economy: its coins and recruits fill the other berths)
        // The starter used to be the one drone core a dust level-up run could catch, which discovered its Atlas Log entry: still does.
        AtlasLog.Discover(AtlasLogCatalogue.DroneCoreId(StarterMode));
        Version++;
        return true;
    }

    // ---- KNOCK-OUT (a hunter's sniper bolt, DroneHunters). The one drone-loss path: a drone with core level 2+ loses one level and
    // stays in the squad; a level-1 drone goes DORMANT for KnockOutSeconds, then comes back through Activate (its shot atoms were never
    // touched, only its mode: the same way a fresh slot lights up). ----
    public const float KnockOutSeconds = 14f;
    static readonly float[] returnIn = new float[Capacity];
    public static int KnockOuts { get; private set; }
    public static bool IsKnockedOut(int slot) => slot >= 0 && slot < Capacity && returnIn[slot] > 0f;
    public static float ReturnIn(int slot) => slot >= 0 && slot < Capacity ? returnIn[slot] : 0f;

    // True when the drone was hit (an active slot). `lost`: it left the squad for a while (false: it only lost a core level).
    public static bool KnockOut(int slot, out bool lost)
    {
        lost = false;
        if (!IsActive(slot)) return false;
        KnockOuts++;
        // (DUST LEVEL-UPS: a drone's level is its build's, DroneBuild: a hit never takes one, it always sits out the timer)
        if (RunLevel.Active) DroneBuild.Sync();
        else if (coreLevels[slot] > 1) { coreLevels[slot]--; Version++; return true; }
        modes[slot] = DroneMode.Dormant; coreLevels[slot] = 0;
        returnIn[slot] = KnockOutSeconds; lost = true; Version++;
        if (RunLevel.Active) DroneBuild.OnKnockedOut(slot);   // (its squad modules pause while it is out)
        return true;
    }

    // Counts the knocked-out drones back in (FloatieBattery.Step, running frames only). A returning drone is a level-1 core.
    public static void TickKnockOuts(float dt)
    {
        if (dt <= 0f) return;
        for (int i = 0; i < Capacity; i++)
        {
            if (returnIn[i] <= 0f) continue;
            returnIn[i] -= dt;
            if (returnIn[i] > 0f) continue;
            returnIn[i] = 0f;
            if (i < Slots && !IsActive(i))
            {
                Activate(i);
                if (RunLevel.Active) DroneBuild.OnReturned(i);
            }
        }
    }

    // DUST LEVEL-UPS (DroneBuild): the build writes a slot's firing mode and core level straight in (an empty slot lights up).
    public static void SetBuild(int slot, DroneMode mode, int coreLevel)
    {
        if (slot < 0 || slot >= Slots || mode == DroneMode.Dormant) return;
        coreLevel = Mathf.Max(1, coreLevel);
        if (modes[slot] == mode && coreLevels[slot] == coreLevel) return;
        modes[slot] = mode; lastMode[slot] = mode; coreLevels[slot] = coreLevel; Version++;
    }

    // DUST LEVEL-UPS (the RECRUIT card): one more drone with no upgrades, a plain STRAIGHT gun. -1 at the run cap.
    public static int AddPlainDrone() { return AddDrone(RecruitCap); }

    // A FUSION opens a slot of its own (roster v3): up to Capacity, past the run cap a recruit stops at.
    public static int AddFusionSlot()
    {
        if (Slots >= Capacity) return -1;
        FusionSlots++;
        int slot = AddDrone(Capacity);
        if (slot < 0) FusionSlots--;
        return slot;
    }

    static int AddDrone(int cap)
    {
        if (Slots >= cap) return -1;
        int added = Slots;
        for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++) ShotAtoms.SetLevel(added, (ShotAtom)a, 0);
        Slots++; ShotAtoms.SetDroneCount(Slots);
        modes[added] = DroneMode.Straight; lastMode[added] = DroneMode.Straight; coreLevels[added] = 1; returnIn[added] = 0f;
        Selected = added; Version++;
        return added;
    }

    public static int AddBossDrone()
    {
        if (RunLevel.Active) return -1;   // (BOSSES NO LONGER RECRUIT: the dust level-ups' drones come from Recruit cards)
        if (Slots >= RecruitCap) return -1;
        int added = Slots;
        // Give the recruit a useful catch-up floor without weakening or copying the strongest gun.
        for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++)
        {
            int total = 0, active = 0;
            for (int i = 0; i < Slots; i++) if (IsActive(i)) { total += ShotAtoms.Level(i, (ShotAtom)a); active++; }
            int inherited = active == 0 ? 0 : total / (active * 2);
            ShotAtoms.SetLevel(added, (ShotAtom)a, inherited);
        }
        Slots++; ShotAtoms.SetDroneCount(Slots); Activate(added);
        return added;
    }
}
