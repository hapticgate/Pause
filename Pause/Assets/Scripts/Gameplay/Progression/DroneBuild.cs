using UnityEngine;

// THE DRONE BUILD of a dust level-up run (RunLevel.Active; docs/dust-levelup.md). A DRONE SLOT HOLDS ONE DRONE TYPE (a FORM, an
// evolution or a fusion) up to DroneTypes.MaxLevel (7; a Legendary's Mastery is one more), and every drone has SOCKETS (1 at L1, 2 at L4, 3 at L7) for MODULES.
//
//   FORM drones    how the drone fires: GUNNER (straight), SWEEPER (25 degrees left / right), HUNTER (aimed), and the wave-2 forms
//   MODULES        upgrades that ride on a drone (they are NOT drones and take no slot): SHOT modules (TWIN, PIERCE, SPLIT, RICOCHET, ARC,
//                  BIG SHOT, CRIT) change the bullets of the drone that holds them; SQUAD modules (RAPID, OVERCLOCK, STARDUST SIPHON,
//                  LUCKY STAR, AMPLIFIER ...) give the whole squad their perk while the drone that holds them is flying (paused while it is
//                  knocked out). A new module is applied to a RANDOM flying drone with a free socket (ModuleTarget: the drone with the
//                  fewest modules first), and every module levels up L1..L7 like a drone (a level-up card levels one copy).
//   COMBO drones   an EVOLUTION (a drone at L7 holding its matching module at L7) or a FUSION (two evolutions at E3)
//
// A slot is EMPTY (a dock slot not lit yet), OPEN (a fresh Gunner: the starter, a recruit) or TYPED. A new drone type can only land
// on an empty or open slot; with none left the squad is FULL and every drone card is a level-up. Room comes back only through
// Recruit (a new open Gunner, up to DroneSquad.RunCap) or a fusion.
//
// This class owns the build and WRITES IT THROUGH to the systems that already fly the drones (DroneSquad's firing mode and
// core level, ShotAtoms' per-drone levels and the shared Rapid level), so the guns, the HUD strip, the marks on the drones,
// enemy scaling (ShotAtoms.PowerLevel) and the knock-out all read it without a second code path. Nothing here
// runs with the flag off.
public enum DroneClass { Form, Shot, Perk, Evolution, Fusion }

public static class DroneTypes
{
    public static readonly int Count = RosterV3Data.Count;
    // THE ONE MAX LEVEL (user, 2026-12-20: drones and modules go L1 -> L7; "start with L7 as max and we'll add more levels if it
    // doesn't feel right"). EVERYTHING reads these two (the pick deck, the HUD notches, the loot boxes, the atlas log, the drone art):
    // never write 5 or 7 for a level anywhere else. The Mastery (a Legendary's one step past the max) is MaxLevel + 1.
    public const int MaxLevel = 7, MasteryLevel = MaxLevel + 1;
    // EVOLUTIONS NEED BOTH DRONES AT THE MAX LEVEL: the next pick that can offer the fusion is dealt only then.
    public const int ComboPartLevel = MaxLevel;

    // ---- THE LEVEL LADDER (table-driven: add levels by raising MaxLevel) ----
    // The balance tables were written for L1..L5 (+ a Mastery as the sixth). They are STRETCHED over L1..MaxLevel: the first and last
    // levels, and every power step in between, keep their numbers; the levels between are interpolated (stat steps). So at L7 (the
    // new max) a drone is exactly what an L5 drone was, L4 is the old L3 (the middle power step: the new behaviours of the old
    // L3 land here), and the Mastery is the old one. LegacyMax is the length of the old ladder.
    public const int LegacyMax = 5;
    // The new level at which the old level `old` (1..LegacyMax) behaviour starts: 1 -> 1, 2 -> 3, 3 -> 4, 4 -> 6, 5 -> 7.
    // (old Mastery and above: MasteryLevel)
    public static int FromOld(int old)
    {
        if (old <= 0) return 0;
        if (old > LegacyMax) return MasteryLevel;
        return 1 + Mathf.CeilToInt((old - 1) * (MaxLevel - 1) / (float)(LegacyMax - 1) - 1e-4f);
    }
    // The old level (1..LegacyMax) a new level plays as (floor): the line a card reads, a threshold's step.
    public static int ToOld(int level)
    {
        if (level <= 0) return 0;
        if (level >= MasteryLevel) return LegacyMax + 1;
        return 1 + Mathf.FloorToInt((Mathf.Min(level, MaxLevel) - 1) * (LegacyMax - 1) / (float)(MaxLevel - 1) + 1e-4f);
    }
    // A legacy ladder (index 0 = none, 1..5 = L1..L5, 6 = the Mastery) as a MaxLevel ladder (index 0..MasteryLevel). Smooth stats are
    // interpolated; a screen-wide sentinel (a reach of 50 or more) is never blended into a stat: it starts at the level it did before.
    public static float[] Spread(float[] old)
    {
        var r = new float[MasteryLevel + 1];
        r[0] = old[0];
        for (int n = 1; n <= MaxLevel; n++)
        {
            float pos = 1f + (n - 1) * (LegacyMax - 1) / (float)(MaxLevel - 1);
            int i = Mathf.Min(LegacyMax, Mathf.FloorToInt(pos + 1e-4f));
            if (i >= LegacyMax) r[n] = old[LegacyMax];
            else if (old[i + 1] >= 50f && old[i] < 50f) r[n] = old[i];
            else r[n] = Mathf.Lerp(old[i], old[i + 1], pos - i);
        }
        r[MasteryLevel] = old[LegacyMax + 1];
        return r;
    }
    // ... a whole-number ladder (a count, a threshold): a STEP, not a blend, so a second blade or turret appears at the level the old ladder
    // gave it (L7 for the old L5), never a level early. Level n plays as the old level ToOld(n).
    public static int[] SpreadInts(int[] old)
    {
        var r = new int[MasteryLevel + 1];
        r[0] = old[0];
        for (int n = 1; n <= MaxLevel; n++) r[n] = old[ToOld(n)];
        r[MasteryLevel] = old[LegacyMax + 1];
        return r;
    }

    // THE ROSTER (docs/roster-v3.md): 18 drones (one signature drone per ship + Prism Ring and Arc Welder, found only), 19 modules,
    // 20 evolutions (Epic) and 100 fusions (Legendary). RosterV3Data holds the table; this is its view.
    //   a card deals DRONES and MODULES (new, or +1 level); an EVOLUTION comes from a drone at L7 + its module, a FUSION from two
    //   evolutions at E3 (never dealt as a plain card).
    public static readonly DroneType[] Pool = BuildPool();
    // (kept for the callers that still ask for the wider pool: the whole roster is dealt now, nothing is behind a flag)
    public static readonly DroneType[] FullPool = Pool;
    public static DroneType[] DealPool { get { return Pool; } }

    public struct Combo { public DroneType type, a, b; }
    // The 20 evolutions: a = the drone (at L7), b = its module (any level, it stays).
    public static readonly Combo[] Combos = BuildCombos(DroneClass.Evolution);
    public static readonly Combo[] Evolutions = Combos;
    // The 100 fusions: a, b = the two evolutions (both at E3).
    public static readonly Combo[] Fusions = BuildCombos(DroneClass.Fusion);
    public static readonly Combo[] AllCombos = Combos;
    public static Combo[] ActiveCombos { get { return Combos; } }
    // (every type behind the old flag is just in the roster now: the name stays for the drawing and the forms)
    // (everything but the first slice: the wave-1 forms, the shot atoms and the three perks, and Deadeye)
    public static bool IsWave2(DroneType t)
    {
        switch (t)
        {
            case DroneType.None: case DroneType.Gunner: case DroneType.Sweeper: case DroneType.Hunter:
            case DroneType.Twin: case DroneType.Pierce: case DroneType.Split: case DroneType.Ricochet: case DroneType.Arc: case DroneType.Rapid:
            case DroneType.BigShot: case DroneType.Crit: case DroneType.Overclock: case DroneType.Siphon: case DroneType.LuckyStar: case DroneType.Deadeye:
                return false;
        }
        return true;
    }

    static DroneType[] BuildPool()
    {
        var list = new System.Collections.Generic.List<DroneType>();
        foreach (var r in RosterV3Data.Rows)
            if (r.type != DroneType.None && (r.cls == DroneClass.Form || r.cls == DroneClass.Shot || r.cls == DroneClass.Perk)) list.Add(r.type);
        return list.ToArray();
    }
    static Combo[] BuildCombos(DroneClass cls)
    {
        var list = new System.Collections.Generic.List<Combo>();
        foreach (var r in RosterV3Data.Rows) if (r.type != DroneType.None && r.cls == cls) list.Add(new Combo { type = r.type, a = r.a, b = r.b });
        return list.ToArray();
    }

    public const int EvoMaxLevel = 3;                // an evolution levels E1..E3
    public static RosterRow Row(DroneType t) { return RosterV3Data.Rows[Mathf.Clamp((int)t, 0, RosterV3Data.Rows.Length - 1)]; }
    // The fixed rarity of an item (a recruit is Rare; star dust has none).
    public static PickRarity RarityOf(DroneType t) { return (PickRarity)(int)Row(t).rarity; }
    public static bool IsDroneOrModule(DroneType t) { var c = ClassOf(t); return c == DroneClass.Form || c == DroneClass.Shot || c == DroneClass.Perk; }
    public static bool IsEvolution(DroneType t) { return ClassOf(t) == DroneClass.Evolution; }
    public static bool IsFusion(DroneType t) { return ClassOf(t) == DroneClass.Fusion; }
    // The top level of a type: L7 for a drone or module, E3 for an evolution, one tier for a fusion.
    // (a fusion levels F1..F3 since 2026-12-25: it grows from the merge with its own levels, FusionPower)
    public static int MaxOf(DroneType t) { return IsFusion(t) ? FusionPower.MaxLevel : IsEvolution(t) ? EvoMaxLevel : MaxLevel; }

    public static string Name(DroneType t) { return Row(t).name; }
    public static string Key(DroneType t) { return Row(t).key; }
    // The key of the picture: a drone PickDrones/<art>_L1..L7, an evolution or fusion PickDrones/<art>, a module PickChips/<art>.
    public static string ArtKey(DroneType t) { return Row(t).artKey; }
    public const string IconRoot = "DronePicks/";
    // ONE ART SET (user, 2026-12-20, option B): a DRONE is its own 1.5 ship sprite (Resources/PickDrones/<key>_L1..L7, a fusion
    // PickDrones/<key>), with no coin or frame behind it; a MODULE is its square chip (Resources/PickChips/<key>, and <key>_locked
    // while it is undiscovered). DronePicks/<key> is only the stand-in for a drone that has no art yet (the removed Shield Warden and
    // Medic, a few fusions); the chest, vault, recruit and the dust bits live there too.
    public const string OwnArtRoot = "PickDrones/", ChipRoot = "PickChips/";
    public static bool IsModule(DroneType t) { var c = ClassOf(t); return c == DroneClass.Shot || c == DroneClass.Perk; }
    static readonly string[] iconPaths = new string[RosterV3Data.Count];
    // The resource path of the type's picture: ONE answer for the cards, the drone's badge, the dock, the ATLAS LOG and the previews.
    public static string IconPath(DroneType t)
    {
        if (t == DroneType.None) return null;
        int i = (int)t;
        if (iconPaths[i] == null)
        {
            string k = Row(t).artKey, p = IsModule(t) ? ChipRoot + k : OwnArtRoot + k + "_L1";
            if (Resources.Load<Sprite>(p) == null) p = OwnArtRoot + k;      // a fusion's sprite
            if (Resources.Load<Sprite>(p) == null) p = IconRoot + k;        // no art yet: the stand-in
            iconPaths[i] = p;
        }
        return iconPaths[i];
    }
    // A module's greyed chip (undiscovered); null for anything else.
    public static Sprite LockedIcon(DroneType t) { return t != DroneType.None && IsModule(t) ? Resources.Load<Sprite>(ChipRoot + Row(t).artKey + "_locked") : null; }
    // The art ladder: a drone's level shown as its sprite (the art has seven, DroneTypes.MaxLevel levels spread across them).
    public static int ArtLevel(int level)
    {
        int max = MaxLevel;
        if (max <= 1) return 1;
        float a = 1f + (Mathf.Clamp(level, 1, max) - 1f) * 6f / (max - 1f);
        return Mathf.Clamp(Mathf.FloorToInt(a + .5f), 1, 7);
    }
    public static Sprite Icon(DroneType t) { return t == DroneType.None ? null : Resources.Load<Sprite>(IconPath(t)); }

    public static DroneClass ClassOf(DroneType t) { return Row(t).cls; }
    // An evolution or a fusion: not a plain card (evolutions level E1..E3, a fusion has one tier).
    public static bool IsCombo(DroneType t) { var c = ClassOf(t); return c == DroneClass.Evolution || c == DroneClass.Fusion; }
    // The fusion a combo type is (false: not a combo).
    public static bool ComboOf(DroneType t, out Combo combo)
    {
        foreach (var c in AllCombos) if (c.type == t) { combo = c; return true; }
        combo = default(Combo);
        return false;
    }
    public static string ClassWord(DroneType t)
    {
        switch (ClassOf(t)) { case DroneClass.Form: return "DRONE"; case DroneClass.Shot: return "SHOT"; case DroneClass.Perk: return "MODULE"; case DroneClass.Evolution: return "EVOLUTION"; default: return "FUSION"; }
    }

    // The existing shot atom a SHOT type writes through to (false: the type has its own effect).
    public static bool AtomOf(DroneType t, out ShotAtom atom)
    {
        atom = ShotAtom.Twin;
        switch (t)
        {
            case DroneType.Twin: atom = ShotAtom.Twin; return true;
            case DroneType.Pierce: atom = ShotAtom.Pierce; return true;
            case DroneType.Split: atom = ShotAtom.Split; return true;
            case DroneType.Ricochet: atom = ShotAtom.Ricochet; return true;
            case DroneType.Arc: atom = ShotAtom.Arc; return true;
            case DroneType.Rapid: atom = ShotAtom.Rapid; return true;
        }
        return false;
    }

    public static DroneMode ModeOf(DroneType t)
    {
        return t == DroneType.Sweeper ? DroneMode.Alternating : t == DroneType.Hunter || t == DroneType.Deadeye || t == DroneType.Sentry ? DroneMode.Aimed : DroneMode.Straight;
    }

    // The core level the build writes for a drone (its fire-rate step; PlayerPower counts it). A form's level, except where
    // the plan's ladder gives the gun fewer rate steps (MISSILE POD: +25% at L2 only; SENTRY: faster at L3 and the Mastery).
    // Whether the core level IS the drone's level (a plain form: Gunner, Sweeper, Hunter and the wave-2 forms) rather than a fixed rate step.
    public static bool CoreIsLevel(DroneType t)
    {
        return ClassOf(t) == DroneClass.Form && t != DroneType.MissilePod && t != DroneType.Sentry;
    }

    public static int CoreLevelOf(DroneType t, int level, int partA)
    {
        switch (t)
        {
            case DroneType.MissilePod: return level >= FromOld(2) ? 2 : 1;
            case DroneType.Sentry: return level >= MasteryLevel ? 3 : level >= FromOld(3) ? 2 : 1;
            // (an evolution always comes from an L7 drone: armed directly, with no part recorded, it still fires at that rate)
            case DroneType.Deadeye: return partA > 0 ? partA : MaxLevel;
            case DroneType.Vanguard: return partA > 0 ? partA : MaxLevel;   // (it keeps the Picket's gun at the level it evolved from: DroneWave2.IsGun)
            case DroneType.Warhawk: return MaxLevel;               // (a fusion of two guns keeps a gun, at the rate its parents had)
            case DroneType.ClusterSwarm: return 2;
        }
        if (ClassOf(t) == DroneClass.Evolution || ClassOf(t) == DroneClass.Fusion) return 1;
        if (ClassOf(t) == DroneClass.Form) return level;
        return 1;
    }

    // ---- the ladders, by level 0..MasteryLevel (the last = the Mastery), each stretched over L1..L7 (Spread) ----
    public static readonly float[] BigShotDamage = Spread(new[] { 1f, 1.3f, 1.45f, 1.6f, 1.8f, 2f, 2.3f });
    public static readonly float[] CritChance = Spread(new[] { 0f, .10f, .15f, .20f, .25f, .30f, .36f });
    public const float CritDamage = 3f;
    public static readonly float[] OverclockMax = Spread(new[] { 1f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 2.75f });
    public const float OverclockRampSeconds = 6f, OverclockFastRampSeconds = 4f;
    public static readonly float[] SiphonBonus = Spread(new[] { 0f, .25f, .40f, .55f, .75f, 1f, 1.25f });
    public static readonly float[] LuckyChance = Spread(new[] { 0f, .10f, .18f, .26f, .34f, .42f, .50f });

    static int L(int level) { return Mathf.Clamp(level, 0, MasteryLevel); }
    static string Pct(float f) { return Mathf.RoundToInt(f * 100f).ToString(); }

    // What the type does at `level`, in one line (the card, the catch line).
    public static string Line(DroneType t, int level)
    {
        int l = L(level);
        switch (t)
        {
            case DroneType.Gunner: return l <= 1 ? "STRAIGHT SHOTS UP ITS LANE" : "STRAIGHT SHOTS, FIRE RATE +" + Pct(DroneSquad.RunRateBonusAt(l)) + "%";
            case DroneType.Sweeper: return l <= 1 ? "SHOTS FAN 25 DEG LEFT AND RIGHT" : "FANNED SHOTS, FIRE RATE +" + Pct(DroneSquad.RunRateBonusAt(l)) + "%";
            case DroneType.Hunter: return l <= 1 ? "AIMS AT THE NEAREST ENEMY" : "AIMED SHOTS, FIRE RATE +" + Pct(DroneSquad.RunRateBonusAt(l)) + "%";
            case DroneType.Twin: return ShotAtomTuning.TwinShots[l] + " BULLETS A VOLLEY";
            case DroneType.Pierce: return "SHOTS PASS THROUGH " + ShotAtomTuning.PierceThrough[l] + (l == 1 ? " ENEMY" : " ENEMIES");
            case DroneType.Split: return "HITS BURST INTO " + ShotAtomTuning.SplitShards[l] + " SHARDS";
            case DroneType.Ricochet: return "SHOTS BOUNCE " + ShotAtomTuning.Bounces[l] + (l == 1 ? " TIME" : " TIMES");
            case DroneType.Arc: return "HITS ARC TO " + ShotAtomTuning.ArcJumps[l] + " MORE, REACH " + ShotAtomTuning.ArcRange[l].ToString("0.##");
            case DroneType.Rapid: return "GUNS FIRE +" + Pct(ShotAtomTuning.RapidBonus[l]) + "% FASTER, OTHERS +" + Pct(ModuleFit.RateStep * l) + "%";
            case DroneType.BigShot: return "SHOTS ARE +" + Pct(BigShotDamage[l] - 1f) + "% BIGGER, HIT WIDER";
            case DroneType.Crit: return Pct(CritChance[l]) + "% OF ITS HITS DO TRIPLE DAMAGE";
            case DroneType.Overclock: return "HOLD: GUNS RAMP TO x" + OverclockMax[l].ToString("0.##") + ", OTHERS +" + Pct(ModuleFit.RateStep * l) + "%";
            case DroneType.Siphon: return "DRONE KILLS DROP +" + Pct(SiphonBonus[l]) + "% STAR DUST";
            case DroneType.LuckyStar: return Pct(LuckyChance[l]) + "% OF DROPPED 1s ARE 3s";
        }
        return RosterTexts.Line(t, l);
    }

    public static string LevelWord(int level) { return level >= MasteryLevel ? "MASTERY" : "L" + level; }
}

public static class DroneBuild
{
    static readonly DroneType[] types = new DroneType[DroneSquad.Capacity];
    static readonly int[] levels = new int[DroneSquad.Capacity];
    static readonly bool[] open = new bool[DroneSquad.Capacity];
    // A combo drone keeps its two parts' levels as they were at the fusion.
    static readonly int[] partA = new int[DroneSquad.Capacity], partB = new int[DroneSquad.Capacity];
    static readonly bool[] banished = new bool[DroneTypes.Count];
    // MODULE SOCKETS: a drone has up to Sockets modules, [slot * Sockets + k]; HOW MANY IT HAS GROWS WITH ITS LEVEL (SocketLevels: 1 socket at L1,
    // a 2nd at L4, a 3rd at L7; an evolution or a fusion has all three). A module is never held twice by one drone; two drones may hold the same SHOT
    // module, but a PERK module is once per run (after the first copy only level-ups are dealt).
    public const int Sockets = 3;
    public static readonly int[] SocketLevels = { 1, 4, 7 };
    // The sockets drone `slot` has now.
    public static int SocketsFor(int slot)
    {
        if (slot < 0 || slot >= DroneSquad.Slots) return 0;
        if (DroneTypes.IsCombo(types[slot])) return Sockets;
        int n = 0;
        for (int i = 0; i < SocketLevels.Length; i++) if (levels[slot] >= SocketLevels[i] || (i == 0)) n++;
        return Mathf.Min(n, Sockets);
    }
    // The drone level that opens socket `index` (0-based): 1, 4, 7.
    public static int LevelForSocket(int index) { return SocketLevels[Mathf.Clamp(index, 0, SocketLevels.Length - 1)]; }
    // (RAPID speeds the whole squad, so it is once per run like a perk, though it is a shot module by class)
    public static bool IsPerkModule(DroneType m) { return DroneTypes.ClassOf(m) == DroneClass.Perk || m == DroneType.Rapid; }
    static readonly DroneType[] modTypes = new DroneType[DroneSquad.Capacity * Sockets];
    static readonly int[] modLevels = new int[DroneSquad.Capacity * Sockets];
    static readonly int[] modStamp = new int[DroneSquad.Capacity * Sockets];   // when a module was added (the tie-break of BoltModule: the newest)
    static int stampCounter;
    static readonly DroneType[] boltModule = new DroneType[DroneSquad.Capacity];
    // ENEMY TOUGHNESS NEVER DROPS WHEN A DRONE EVOLVES: the core level the drone had when it evolved (its L7) keeps counting for the power
    // sums (PowerCore), though the evolution itself starts again at E1.
    static readonly int[] coreFloor = new int[DroneSquad.Capacity];
    // THE BOOST OF A MERGED DRONE (FusionPower). A fusion: fixed at the merge, x1.25 its stronger parent as that parent stood. An evolution:
    // the floor it is held to (x1.15 what the drone landed with its modules), as the power it must reach, on which arena, and what its
    // kept modules multiplied at the merge; the boost is worked out again when its level changes (RefreshBoost) and fades to 1.
    static readonly float[] boost = new float[DroneSquad.Capacity], floorPower = new float[DroneSquad.Capacity], floorMods = new float[DroneSquad.Capacity],
                            supportFloor = new float[DroneSquad.Capacity];
    static readonly bool[] floorCrowd = new bool[DroneSquad.Capacity], shielded = new bool[DroneSquad.Capacity];
    public static float Boost(int slot) { return !NoBoostForTests && slot >= 0 && slot < DroneSquad.Slots && boost[slot] > 0f ? boost[slot] : 1f; }
    // (tests, the calibrator, the boss report: fly the merged drones as they were before the boost; and was the fusion on a slot RAISED by the table?)
    public static bool NoBoostForTests;
    static readonly bool[] raised = new bool[DroneSquad.Capacity];
    public static bool Raised(int slot) { return slot >= 0 && slot < DroneSquad.Capacity && raised[slot]; }
    public static float SupportFloor(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? supportFloor[slot] : 0f; }
    public static bool Shielded(int slot) { return slot >= 0 && slot < DroneSquad.Slots && shielded[slot]; }
    static void ClearBoost(int slot) { boost[slot] = 1f; raised[slot] = false; floorPower[slot] = 0f; floorMods[slot] = 1f; supportFloor[slot] = 0f; floorCrowd[slot] = false; shielded[slot] = false; }
    static void RefreshBoost(int slot)
    {
        if (slot < 0 || slot >= DroneSquad.Capacity || !DroneTypes.IsEvolution(types[slot]) || floorPower[slot] <= 0f) return;
        boost[slot] = FusionPower.EvolutionBoost(floorPower[slot], FusionPower.Base(types[slot], levels[slot], floorCrowd[slot], true) * floorMods[slot]);
    }
    // What the drone on a slot lands now, on one target or in a crowd: the measured table x its modules x its boost.
    // (low: on the worse of the two berths it was flown on -- a merged drone's own measure; else the better -- a parent's)
    public static float PowerOf(int slot, bool crowd, bool low = false)
    {
        if (!IsTyped(slot)) return 0f;
        float mods = FusionPower.ModMul(types[slot], levels[slot], ModuleFit.ModsAs(slot, types[slot]), crowd);
        if (!low) mods = 1f + (mods - 1f) * FusionPower.ModuleMargin;   // (a parent's modules are a model: taken a little high, so the merged drone is not left short)
        return FusionPower.Base(types[slot], levels[slot], crowd, low) * mods * Boost(slot);
    }
    // The fusion a pair would make now, as its card says it: x its stronger parent on the job it is built for (and which parent that is).
    public static float FusionGain(DroneTypes.Combo f, out DroneType stronger)
    {
        stronger = f.a;
        int a = SlotOf(f.a), b = SlotOf(f.b);
        if (a < 0 || b < 0) return FusionPower.Target;
        bool crowd = FusionPower.CrowdJob(f.type);
        float ps = Mathf.Max(PowerOf(a, false), PowerOf(b, false)), pc = Mathf.Max(PowerOf(a, true), PowerOf(b, true));
        bool inPlace = DroneSquad.Slots >= DroneSquad.Capacity;
        var mods = inPlace ? ModuleFit.ModsAs(a, f.type) : ModuleFit.ModsAs(-1, f.type);
        float fs = FusionPower.Base(f.type, 1, false, true) * FusionPower.ModMul(f.type, 1, mods, false), fc = FusionPower.Base(f.type, 1, true, true) * FusionPower.ModMul(f.type, 1, mods, true);
        int strongSlot = PowerOf(b, crowd) > PowerOf(a, crowd) ? b : a;
        float bst = FusionPower.FusionBoost(crowd, fs, fc, ps, pc) *
                    FusionPower.Trim(f.type, types[strongSlot], levels[strongSlot], FusionPower.ModMul(types[strongSlot], levels[strongSlot], ModuleFit.ModsAs(strongSlot, types[strongSlot]), crowd), crowd);
        float job = crowd ? fc : fs, parent = crowd ? pc : ps;
        if (job <= 1e-4f || parent <= 1e-4f) { crowd = !crowd; job = crowd ? fc : fs; parent = crowd ? pc : ps; }
        stronger = PowerOf(b, crowd) > PowerOf(a, crowd) ? f.b : f.a;
        // (a fusion the table raises is trimmed in flight to FusionPower.Aim: that is what it lands; one that is above it by itself keeps its own)
        if (job <= 1e-4f || parent <= 1e-4f || FusionPower.FusionBoost(FusionPower.CrowdJob(f.type), fs, fc, ps, pc) > 1.001f) return FusionPower.Aim;
        return Mathf.Clamp(bst * job / parent, FusionPower.Aim, FusionPower.NaturalTop);
    }
    // Sockets freed because their module could not act on the drone's new form (an evolution, a fusion, a new type on an open drone).
    public static int SocketsFreed { get; private set; }
    // The weight a drone gets in the random placement when the module is the one its evolution needs (1 = plain random, no pull).
    public static float RecipeWeight = 3f;   // (a field so the placement tests can ask for pure random)

    public const int BanishesPerRun = 3;
    public static int BanishesLeft { get; private set; } = BanishesPerRun;
    public static int Picks { get; private set; }        // cards taken this run
    public static int Version { get; private set; }

    public static void BeginRun()
    {
        for (int i = 0; i < DroneSquad.Capacity; i++) { types[i] = DroneType.None; levels[i] = 0; open[i] = false; partA[i] = partB[i] = 0; coreFloor[i] = 0; ClearBoost(i); }
        for (int i = 0; i < modTypes.Length; i++) { modTypes[i] = DroneType.None; modLevels[i] = 0; modStamp[i] = 0; }
        SocketsFreed = 0;
        for (int i = 0; i < boltModule.Length; i++) boltModule[i] = DroneType.None;
        for (int i = 0; i < banished.Length; i++) banished[i] = false;
        BanishesLeft = BanishesPerRun;
        Picks = 0; heldSeconds = 0f;
        for (int i = 0; i < lastTarget.Length; i++) lastTarget[i] = null;
        Version++;
    }

    // A drone that lit up outside a pick (the starter core, a returning knock-out): a fresh, OPEN Gunner.
    public static void Sync()
    {
        for (int i = 0; i < DroneSquad.Slots; i++)
            if (types[i] == DroneType.None && DroneSquad.IsActive(i)) { types[i] = DroneType.Gunner; levels[i] = 1; open[i] = true; Version++; }
    }

    // ---- reading ----
    public static DroneType TypeOf(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? types[slot] : DroneType.None; }
    public static int LevelOf(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? levels[slot] : 0; }
    // A combo drone's two parts' levels at the fusion (0: not a combo).
    public static int PartALevel(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? partA[slot] : 0; }
    public static int PartBLevel(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? partB[slot] : 0; }
    // The type flying on `slot` that has a job of its own (typed, active, not knocked out); None for an open Gunner.
    public static DroneType ActiveType(int slot)
    {
        return slot >= 0 && slot < DroneSquad.Slots && !open[slot] && DroneSquad.IsActive(slot) ? types[slot] : DroneType.None;
    }
    public static bool IsOpenGunner(int slot) { return slot >= 0 && slot < DroneSquad.Slots && open[slot]; }
    // No drone yet (a dock slot waiting), or a knocked-out one's place does not count: it is coming back with its type.
    public static bool IsEmpty(int slot) { return slot >= 0 && slot < DroneSquad.Slots && types[slot] == DroneType.None && !DroneSquad.IsKnockedOut(slot); }
    public static bool IsOpen(int slot) { return slot >= 0 && slot < DroneSquad.Slots && (IsEmpty(slot) || open[slot]); }
    public static bool IsTyped(int slot) { return slot >= 0 && slot < DroneSquad.Slots && types[slot] != DroneType.None && !open[slot]; }

    // The slot a NEW type would land on: an empty dock slot first, then a fresh Gunner; -1 = the squad is full.
    public static int OpenSlot()
    {
        for (int i = 0; i < DroneSquad.Slots; i++) if (IsEmpty(i)) return i;
        for (int i = 0; i < DroneSquad.Slots; i++) if (open[i]) return i;
        return -1;
    }
    public static bool HasRoom { get { return OpenSlot() >= 0; } }
    public static bool Full { get { return !HasRoom; } }
    public static bool CanRecruit { get { return DroneSquad.Slots < DroneSquad.RecruitCap; } }

    // The typed drone of this type (-1: none). A type is never held twice.
    // (a MODULE: the first drone that holds it, flying or not)
    public static int SlotOf(DroneType t)
    {
        if (t == DroneType.None) return -1;
        if (DroneTypes.IsModule(t)) { for (int i = 0; i < DroneSquad.Slots; i++) if (ModuleLevelOn(i, t) > 0) return i; return -1; }
        for (int i = 0; i < DroneSquad.Slots; i++) if (types[i] == t && !open[i]) return i;
        return -1;
    }
    public static bool Owns(DroneType t) { return SlotOf(t) >= 0; }
    public static bool IsBanished(DroneType t) { return banished[(int)t]; }

    // Every typed drone is at the max level or more (a combo drone counts) and there is no room: picks pay star dust.
    public static bool AllMaxed
    {
        get
        {
            if (HasRoom) return false;
            for (int i = 0; i < DroneSquad.Slots; i++)
            {
                if (IsTyped(i) && levels[i] < DroneTypes.MaxOf(types[i])) return false;
                for (int k = 0; k < Sockets; k++) if (modTypes[i * Sockets + k] != DroneType.None && modLevels[i * Sockets + k] < DroneTypes.MaxLevel) return false;
            }
            return true;
        }
    }

    // The type's level while its drone is flying (0: not held, or knocked out). A MODULE reads as the best copy on a FLYING drone:
    // a squad perk is paused while the drone that holds it is knocked out, and a second copy never stacks (the highest level counts).
    public static int ActiveLevel(DroneType t)
    {
        if (DroneTypes.IsModule(t)) return ActiveModuleLevel(t);
        int s = SlotOf(t);
        return s >= 0 && DroneSquad.IsActive(s) ? levels[s] : 0;
    }

    // ---- MODULE SOCKETS (reading) ----
    public static DroneType ModuleAt(int slot, int k) { return slot >= 0 && slot < DroneSquad.Slots && k >= 0 && k < Sockets ? modTypes[slot * Sockets + k] : DroneType.None; }
    public static int ModuleLevelAt(int slot, int k) { return slot >= 0 && slot < DroneSquad.Slots && k >= 0 && k < Sockets ? modLevels[slot * Sockets + k] : 0; }
    public static int ModuleCount(int slot)
    {
        int n = 0;
        for (int k = 0; k < Sockets; k++) if (ModuleAt(slot, k) != DroneType.None) n++;
        return n;
    }
    // The level of `m` on drone `slot` (0: it does not hold it).
    public static int ModuleLevelOn(int slot, DroneType m)
    {
        if (m == DroneType.None || slot < 0 || slot >= DroneSquad.Slots) return 0;
        for (int k = 0; k < Sockets; k++) if (modTypes[slot * Sockets + k] == m) return modLevels[slot * Sockets + k];
        return 0;
    }
    public static bool HoldsModule(int slot, DroneType m) { return ModuleLevelOn(slot, m) > 0; }
    // The first FLYING drone that holds `m` (-1: none): where a squad module's effects are drawn.
    public static int ActiveHolder(DroneType m)
    {
        for (int i = 0; i < DroneSquad.Slots; i++) if (DroneSquad.IsActive(i) && ModuleLevelOn(i, m) > 0) return i;
        return -1;
    }
    public static bool HasFreeSocket(int slot) { return slot >= 0 && slot < DroneSquad.Slots && ModuleCount(slot) < SocketsFor(slot); }
    // The best level of `m` over the drones that are flying (knocked-out and dormant drones' modules are paused).
    public static int ActiveModuleLevel(DroneType m)
    {
        int best = 0;
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            if (!DroneSquad.IsActive(i)) continue;
            int l = ModuleLevelOn(i, m);
            if (l > best) best = l;
        }
        return best;
    }
    // Every module a drone holds, as a list of (type, level): the UIs (pause panel, HUD strip). Fills `types` / `lvls`; returns how many.
    public static int ModulesOf(int slot, DroneType[] into, int[] lvls)
    {
        int n = 0;
        for (int k = 0; k < Sockets && n < into.Length; k++)
        {
            var m = ModuleAt(slot, k);
            if (m == DroneType.None) continue;
            into[n] = m; lvls[n] = ModuleLevelAt(slot, k); n++;
        }
        return n;
    }

    // ---- MODULE SOCKETS (where a module goes) ----
    // Tests: the roll (0..1); null = UnityEngine.Random.
    public static System.Func<float> PlaceRoll;
    static float Roll01(System.Func<float> roll)
    {
        var r = roll ?? PlaceRoll;
        return Mathf.Clamp01(r != null ? r() : Random.value);
    }
    // Can drone `slot` take a NEW `m`: flying (not knocked out), a free socket, and not holding it already.
    // ... AND THE MODULE DOES SOMETHING ON THAT DRONE (Fits: the one table, ModuleFit).
    public static bool CanHold(int slot, DroneType m) { return DroneSquad.IsActive(slot) && HasFreeSocket(slot) && !HoldsModule(slot, m) && Fits(slot, m); }
    // THE RULE (ModuleFit): a module lands on a drone only where the pilot will SEE it act. A drone's own evolution module always fits it. And the
    // LAST socket a drone will ever have is kept for that module while it holds none of them (KeepsRecipeSocket): three other modules could
    // otherwise lock its evolution out for the whole run, since nothing ever frees a socket.
    public static bool Fits(int slot, DroneType m)
    {
        if (!DroneTypes.IsModule(m) || slot < 0 || slot >= DroneSquad.Slots) return false;
        if (IsRecipeFor(slot, m)) return true;
        return ModuleFit.ActsOn(slot, m) && !KeepsRecipeSocket(slot);
    }
    public static bool KeepsRecipeSocket(int slot)
    {
        if (!IsTyped(slot) || DroneTypes.IsCombo(types[slot]) || ModuleCount(slot) < Sockets - 1) return false;
        bool wanted = false;
        foreach (var e in DroneTypes.Evolutions)
        {
            if (e.a != types[slot]) continue;
            if (HoldsModule(slot, e.b)) return false;   // (it holds one of its evolution modules already)
            wanted |= !banished[(int)e.b];
        }
        return wanted;
    }
    // A PERK module is once per run: held anywhere, it is not dealt as a new one again (its level-ups are) -- EXCEPT to a drone whose own evolution needs it
    // (otherwise a perk that landed on the wrong drone would block that evolution for the whole run).
    public static bool PerkTaken(DroneType m) { return IsPerkModule(m) && SlotOf(m) >= 0; }
    static bool Wants(int slot, DroneType m, bool onlyRecipe) { return CanHold(slot, m) && (!onlyRecipe || IsRecipeFor(slot, m)); }
    public static bool CanPlaceModule(DroneType m)
    {
        bool onlyRecipe = PerkTaken(m);
        Sync();
        for (int i = 0; i < DroneSquad.Slots; i++) if (Wants(i, m, onlyRecipe)) return true;
        return false;
    }
    // Is `m` the module the drone on `slot` evolves with (not yet evolved)?
    static bool IsRecipeFor(int slot, DroneType m)
    {
        if (!IsTyped(slot) || DroneTypes.IsCombo(types[slot])) return false;
        foreach (var e in DroneTypes.Evolutions) if (e.a == types[slot] && e.b == m) return true;
        return false;
    }
    static readonly int[] cand = new int[DroneSquad.Capacity];
    // THE RANDOM DRONE a new `m` lands on: among the flying drones with a free socket that do not hold it, the ones with the FEWEST
    // modules; a tie is random (a drone whose evolution needs `m` counts RecipeWeight times). -1: no drone can take it.
    public static int ModuleTarget(DroneType m, System.Func<float> roll = null)
    {
        bool onlyRecipe = PerkTaken(m);
        Sync();
        int fewest = Sockets + 1;
        for (int i = 0; i < DroneSquad.Slots; i++) if (Wants(i, m, onlyRecipe)) fewest = Mathf.Min(fewest, ModuleCount(i));
        if (fewest > Sockets) return -1;
        int n = 0;
        float total = 0f;
        // (the drone whose evolution needs the module is ALWAYS in the draw, even when another drone holds fewer modules: fewest-first used to
        //  shut it out whenever it already held one)
        for (int i = 0; i < DroneSquad.Slots; i++)
            if (Wants(i, m, onlyRecipe) && (ModuleCount(i) == fewest || IsRecipeFor(i, m))) { cand[n++] = i; total += IsRecipeFor(i, m) ? RecipeWeight : 1f; }
        float at = Roll01(roll) * total;
        for (int c = 0; c < n; c++)
        {
            at -= IsRecipeFor(cand[c], m) ? RecipeWeight : 1f;
            if (at < 0f) return cand[c];
        }
        return cand[n - 1];
    }
    // THE COPY a level-up card levels: among the drones holding `m` below the max ON WHICH IT IS ALIVE (ModuleFit.Alive: a copy that does
    // nothing is never levelled, so a card is never spent on one), the LOWEST level; a tie is random. -1: none.
    // (a squad or ship module has ONE level for all its copies: SetModuleLevel lifts them together, so "the lowest" is all of them)
    public static int ModuleLevelTarget(DroneType m, System.Func<float> roll = null)
    {
        int lowest = int.MaxValue;
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            int l = ModuleLevelOn(i, m);
            if (l > 0 && l < DroneTypes.MaxLevel && ModuleFit.Alive(i, m)) lowest = Mathf.Min(lowest, l);
        }
        if (lowest == int.MaxValue) return -1;
        int n = 0;
        for (int i = 0; i < DroneSquad.Slots; i++) if (ModuleLevelOn(i, m) == lowest && ModuleFit.Alive(i, m)) cand[n++] = i;
        return cand[Mathf.Min(n - 1, Mathf.FloorToInt(Roll01(roll) * n))];
    }
    public static bool CanLevelModule(DroneType m) { return ModuleLevelTarget(m) >= 0; }

    // ---- writing ----

    // A new type lands on `slot` (empty or open) at `level`.
    public static bool SetType(int slot, DroneType t, int level)
    {
        if (slot < 0 || slot >= DroneSquad.Slots || t == DroneType.None || DroneTypes.IsModule(t) || !IsOpen(slot) || Owns(t)) return false;   // (a module has AddModule)
        types[slot] = t; levels[slot] = Mathf.Clamp(level, 1, DroneTypes.MasteryLevel); open[slot] = false; partA[slot] = partB[slot] = 0; coreFloor[slot] = 0; ClearBoost(slot);
        FreeDeadSockets(slot);   // (an open drone can carry modules from the evolution it was: the ones the new type cannot use go)
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    // NO DEAD MODULE SITS IN A SOCKET (user, 2026-12-24): after a drone changes form (it evolves, fuses, or a new type lands on an open drone),
    // every module that cannot act on the new form by the one table (ModuleFit.Alive) leaves, and its socket is free again. A squad module
    // stays while it still acts on some flying drone; a ship module always stays. Returns how many sockets it freed.
    static int FreeDeadSockets(int slot)
    {
        int freed = 0;
        for (int k = 0; k < Sockets; k++)
        {
            var m = modTypes[slot * Sockets + k];
            if (m == DroneType.None || ModuleFit.Alive(slot, m)) continue;
            modTypes[slot * Sockets + k] = DroneType.None; modLevels[slot * Sockets + k] = 0; modStamp[slot * Sockets + k] = 0;
            freed++;
        }
        SocketsFreed += freed;
        return freed;
    }

    public static bool SetLevel(int slot, int level)
    {
        if (!IsTyped(slot)) return false;
        levels[slot] = Mathf.Clamp(level, 1, DroneTypes.MaxOf(types[slot]));
        RefreshBoost(slot);
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    // A MODULE lands on drone `slot` (a free socket, not held yet) at `level`. The caller picks the drone (ModuleTarget).
    public static bool AddModule(int slot, DroneType m, int level)
    {
        if (!DroneTypes.IsModule(m) || slot < 0 || slot >= DroneSquad.Slots || !HasFreeSocket(slot) || HoldsModule(slot, m)) return false;
        for (int k = 0; k < Sockets; k++)
            if (modTypes[slot * Sockets + k] == DroneType.None)
            {
                // (a squad or ship module has ONE level: a second copy -- dealt only to the drone whose evolution needs it -- arrives at the level
                //  the squad already has, so it is never a dead L1 copy that costs six more cards)
                if (IsPerkModule(m)) level = Mathf.Max(level, BestCopyLevel(m));
                modTypes[slot * Sockets + k] = m; modLevels[slot * Sockets + k] = Mathf.Clamp(level, 1, DroneTypes.MaxLevel); modStamp[slot * Sockets + k] = ++stampCounter;   // (a module has no Mastery)
                break;
            }
        ModuleLanded = m; ModuleLandedSlot = slot; ModuleLandedStamp++;
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    // The highest level of `m` on any drone, flying or not (0: nobody holds it).
    public static int BestCopyLevel(DroneType m)
    {
        int best = 0;
        for (int i = 0; i < modTypes.Length; i++) if (modTypes[i] == m && modLevels[i] > best) best = modLevels[i];
        return best;
    }

    // The drone's copy of `m` goes to `level` (up to MaxLevel). A squad or ship module's other copies rise with it (one level for all).
    public static bool SetModuleLevel(int slot, DroneType m, int level)
    {
        if (slot < 0 || slot >= DroneSquad.Slots) return false;
        for (int k = 0; k < Sockets; k++)
            if (modTypes[slot * Sockets + k] == m)
            {
                modLevels[slot * Sockets + k] = Mathf.Clamp(level, 1, DroneTypes.MaxLevel);
                if (IsPerkModule(m))
                    for (int o = 0; o < modTypes.Length; o++)
                        if (modTypes[o] == m && o / Sockets != slot && o / Sockets < DroneSquad.Slots) { modLevels[o] = modLevels[slot * Sockets + k]; Apply(o / Sockets); }
                ModuleLanded = m; ModuleLandedSlot = slot; ModuleLandedStamp++;
                Apply(slot);
                DroneSquad.Select(slot);
                Version++;
                return true;
            }
        return false;
    }
    // The last module to land (a new one or a level): the drone's flash and chip pop read it. The stamp counts them.
    public static DroneType ModuleLanded { get; private set; }
    public static int ModuleLandedSlot { get; private set; } = -1;
    public static int ModuleLandedStamp { get; private set; }

    // RECRUIT: one more drone, a fresh open Gunner. -1 at the run cap.
    public static int Recruit()
    {
        int slot = DroneSquad.AddPlainDrone();
        if (slot < 0) return -1;
        types[slot] = DroneType.Gunner; levels[slot] = 1; open[slot] = true; partA[slot] = partB[slot] = 0; coreFloor[slot] = 0; ClearBoost(slot);
        for (int k = 0; k < Sockets; k++) { modTypes[slot * Sockets + k] = DroneType.None; modLevels[slot * Sockets + k] = 0; }
        Apply(slot);
        Version++;
        return slot;
    }

    // EVOLVE: a drone at the max level (L7) that HOLDS its matching module at the max level (L7) too, both flying, becomes the evolution on
    // its own slot. The module stays in its socket (the evolved drone keeps it).
    public static bool CanFuse(DroneTypes.Combo c, bool early)
    {
        if (Owns(c.type)) return false;
        int a = SlotOf(c.a);
        if (a < 0 || !DroneSquad.IsActive(a)) return false;
        return levels[a] >= DroneTypes.MaxLevel && ModuleLevelOn(a, c.b) >= DroneTypes.MaxLevel;
    }

    // The drone's slot becomes the evolution at E1; its module stays in the socket (moduleSlot is -1: no other drone is touched).
    public static bool Fuse(DroneTypes.Combo c, out int comboSlot, out int moduleSlot)
    {
        comboSlot = SlotOf(c.a); moduleSlot = -1;
        if (comboSlot < 0 || Owns(c.type) || ModuleLevelOn(comboSlot, c.b) <= 0) return false;
        partA[comboSlot] = levels[comboSlot]; partB[comboSlot] = ModuleLevelOn(comboSlot, c.b);
        coreFloor[comboSlot] = Mathf.Max(coreFloor[comboSlot], DroneSquad.CoreLevel(comboSlot));   // (toughness keeps counting the drone it was)
        // what the drone lands now, with its modules: the evolution is held to FusionPower.EvolutionFloor x that (a gun with TWIN lost damage here)
        float wasSingle = PowerOf(comboSlot, false), wasCrowd = PowerOf(comboSlot, true);
        types[comboSlot] = c.type; levels[comboSlot] = 1; open[comboSlot] = false;
        FreeDeadSockets(comboSlot);   // (the modules keep working on the new form by the one table; one that cannot leaves its socket)
        ClearBoost(comboSlot);
        if (RosterAttacks.Has(c.type) && !DroneWave2.IsGun(c.type))
        {
            var kept = ModuleFit.ModsAs(comboSlot, c.type);
            bool crowd = !(wasSingle > 1e-4f && FusionPower.Base(c.type, 1, false, true) > 1e-4f);
            floorCrowd[comboSlot] = crowd;
            floorPower[comboSlot] = FusionPower.EvolutionTarget * FusionPower.EvolutionTrim(c.type) * (crowd ? wasCrowd : wasSingle);
            floorMods[comboSlot] = FusionPower.ModMul(c.type, 1, kept, crowd);
            RefreshBoost(comboSlot);
            raised[comboSlot] = boost[comboSlot] > 1.001f;
        }
        Apply(comboSlot);
        DroneSquad.Select(comboSlot);
        Version++;
        return true;
    }

    // FUSION (Legendary): two evolutions, both at E3, and a pair of the kept 100. The fusion OPENS a new slot (both evolutions stay).
    public static bool CanFuseLegendary(DroneTypes.Combo f)
    {
        if (Owns(f.type)) return false;
        int a = SlotOf(f.a), b = SlotOf(f.b);
        if (a < 0 || b < 0) return false;
        return levels[a] >= DroneTypes.EvoMaxLevel && levels[b] >= DroneTypes.EvoMaxLevel && DroneSquad.IsActive(a) && DroneSquad.IsActive(b);
    }

    // With room under the six-drone cap the fusion takes a NEW slot and both evolutions stay; with the squad at six it MERGES IN PLACE: the fusion takes
    // the first evolution's slot and the second one's slot is freed as a fresh open drone (it keeps its modules), so a fusion never needs a seventh berth.
    public static bool FuseLegendary(DroneTypes.Combo f, out int slot) { int freed; return FuseLegendary(f, out slot, out freed); }
    public static bool FuseLegendary(DroneTypes.Combo f, out int slot, out int freedSlot)
    {
        slot = -1; freedSlot = -1;
        if (!CanFuseLegendary(f)) return false;
        int a = SlotOf(f.a), b = SlotOf(f.b);
        int la = levels[a], lb = levels[b];
        // the parents as they stand, with their levels and modules: the fusion is measured against the stronger of the two (FusionPower)
        float parentSingle = Mathf.Max(PowerOf(a, false), PowerOf(b, false)), parentCrowd = Mathf.Max(PowerOf(a, true), PowerOf(b, true));
        // (which parent is the stronger on the fusion's job, and what its modules multiply: the fusion's trim is flown for empty and for full sockets)
        bool jobCrowd = FusionPower.CrowdJob(f.type);
        int strong = PowerOf(b, jobCrowd) > PowerOf(a, jobCrowd) ? b : a;
        DroneType strongType = types[strong]; int strongLevel = levels[strong];
        float strongMods = FusionPower.ModMul(strongType, strongLevel, ModuleFit.ModsAs(strong, strongType), jobCrowd);
        float parentSupport = 0f;
        if (DroneTypes.Row(f.a).spec.kind == AtKind.Support) parentSupport = Mathf.Max(parentSupport, RosterAttacks.SupportBonus(a, f.a, la));
        if (DroneTypes.Row(f.b).spec.kind == AtKind.Support) parentSupport = Mathf.Max(parentSupport, RosterAttacks.SupportBonus(b, f.b, lb));
        if (DroneSquad.Slots < DroneSquad.Capacity) slot = DroneSquad.AddFusionSlot();
        else
        {
            slot = a; freedSlot = b;
            types[b] = DroneType.Gunner; levels[b] = 1; open[b] = true; partA[b] = partB[b] = 0; coreFloor[b] = 0; ClearBoost(b);   // (the freed drone returns as an open one: room for a new type)
            Apply(b);
        }
        if (slot < 0) return false;
        if (slot != a) { coreFloor[slot] = 0; for (int k = 0; k < Sockets; k++) { modTypes[slot * Sockets + k] = DroneType.None; modLevels[slot * Sockets + k] = 0; modStamp[slot * Sockets + k] = 0; } }   // (a new berth starts with empty sockets)
        types[slot] = f.type; levels[slot] = 1; open[slot] = false; partA[slot] = la; partB[slot] = lb;
        FreeDeadSockets(slot);   // (merged in place it inherits the first evolution's modules: the ones a fusion of its kind cannot use go)
        ClearBoost(slot);
        {
            var own = ModuleFit.ModsAs(slot, f.type);
            boost[slot] = FusionPower.FusionBoost(FusionPower.CrowdJob(f.type),
                                                  FusionPower.Base(f.type, 1, false, true) * FusionPower.ModMul(f.type, 1, own, false), FusionPower.Base(f.type, 1, true, true) * FusionPower.ModMul(f.type, 1, own, true),
                                                  parentSingle, parentCrowd);
            raised[slot] = boost[slot] > 1.001f;
            boost[slot] *= FusionPower.Trim(f.type, strongType, strongLevel, strongMods, jobCrowd);
            if (DroneTypes.Row(f.type).spec.kind == AtKind.Support) supportFloor[slot] = FusionPower.SupportGain * parentSupport;
            shielded[slot] = f.a == DroneType.Pulsar || f.b == DroneType.Pulsar;
        }
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    public static bool Banish(DroneType t)
    {
        if (BanishesLeft <= 0 || t == DroneType.None || DroneTypes.IsCombo(t) || Owns(t) || banished[(int)t]) return false;
        banished[(int)t] = true; BanishesLeft--; Version++;
        return true;
    }

    public static void NotePick() { Picks++; }

    // ---- write-through ----

    // Slot `slot`'s type and level into the squad: its firing mode and core level, its own shot atom, the shared Rapid.
    public static void Apply(int slot)
    {
        if (slot < 0 || slot >= DroneSquad.Slots) return;
        var t = types[slot];
        if (t != DroneType.None && !DroneSquad.IsKnockedOut(slot))
        {
            int core = DroneTypes.CoreLevelOf(t, levels[slot], partA[slot]);
            DroneSquad.SetBuild(slot, DroneTypes.ModeOf(t), core);
        }
        // the drone's own shot modules: only ITS bullets carry them (a module's level on this drone)
        // (ONLY A GUN HAS SHOT ATOMS: the gun's volley is their one reader. Every other drone reads its modules through ModuleFit.For, so an
        //  atom written here would only be a look part that lies and a toughness point for nothing.)
        bool gun = ModuleFit.ShapeAt(slot) == FitShape.Gun;
        for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++)
        {
            int want = 0;
            for (int k = 0; k < Sockets && gun; k++)
            {
                ShotAtom own;
                var m = modTypes[slot * Sockets + k];
                if (m != DroneType.None && DroneTypes.AtomOf(m, out own) && (int)own == a) want = Mathf.Max(want, modLevels[slot * Sockets + k]);
            }
            if (ShotAtoms.Level(slot, (ShotAtom)a) != want) ShotAtoms.SetLevel(slot, (ShotAtom)a, want);
        }
        RefreshBolt(slot);
        RefreshShared();
    }

    // THE BOLT A DRONE FIRES (user, 2026-12-22: "mods should change the bullet look"): its strongest SHOT module's look (highest level; a tie: the one added last).
    // Perk modules and the squad-wide RAPID never change it; an evolution or a fusion keeps its own bolt, and so does a form that draws its own art
    // (the wave-2 forms). Resolved here when a module lands, levels or a drone returns, never per shot. None: the form's own bolt.
    public static DroneType BoltModule(int slot) { return slot >= 0 && slot < DroneSquad.Capacity ? boltModule[slot] : DroneType.None; }
    static void RefreshBolt(int slot)
    {
        var best = DroneType.None;
        var form = types[slot];
        if (!DroneTypes.IsCombo(form) && (form == DroneType.None || DroneLooks.Has(form)))
        {
            int bestLevel = 0, bestStamp = -1;
            for (int k = 0; k < Sockets; k++)
            {
                var m = modTypes[slot * Sockets + k];
                if (m == DroneType.None || DroneTypes.ClassOf(m) != DroneClass.Shot || m == DroneType.Rapid || !DroneLooks.Has(m)) continue;
                int lv = modLevels[slot * Sockets + k], stamp = modStamp[slot * Sockets + k];
                if (lv > bestLevel || (lv == bestLevel && stamp > bestStamp)) { best = m; bestLevel = lv; bestStamp = stamp; }
            }
        }
        boltModule[slot] = best;
    }

    // The squad-wide RAPID level is the best copy on a FLYING drone (a knocked-out holder pauses it; the drone coming back lights it again).
    public static void RefreshShared()
    {
        int rapid = ActiveModuleLevel(DroneType.Rapid);
        if (ShotAtoms.Level(ShotAtom.Rapid) != rapid) ShotAtoms.SetLevel(ShotAtom.Rapid, rapid);
    }

    // A drone was knocked out (DroneSquad.KnockOut): its squad perks pause.
    public static void OnKnockedOut(int slot) { RefreshShared(); Version++; }

    // A knocked-out drone is back (DroneSquad.TickKnockOuts): it keeps its type and level.
    public static void OnReturned(int slot) { Apply(slot); Version++; }

    // ---- what the guns and the drops read ----

    // x a drone's bullet damage: BIG SHOT.
    public static float DamageScale(int slot)
    {
        // AMPLIFIER (+10% a level) and a VANGUARD's support lift EVERY drone's damage; BIG SHOT is size and area only now (SizeScale)
        // (a gun that is a merged drone -- WARHAWK -- carries its boost and its own levels in its bullets)
        float merged = DroneTypes.IsFusion(TypeOf(slot)) ? Boost(slot) * (1f + FusionPower.LevelDamage * (Mathf.Clamp(LevelOf(slot), 1, FusionPower.MaxLevel) - 1)) : 1f;
        return (1f + RosterAttacks.AmplifierBonus() + Mathf.Max(0f, RosterAttacks.SquadBonus)) * (TypeOf(slot) == DroneType.Deadeye ? EvoStep(slot) : 1f) * merged;
    }

    // AN EVOLUTION'S OWN LEVELS ARE REAL FOR THE FIVE THAT RUN ON THE OLDER CODE (they used to read only the level of the drone they came from, so E2
    // and E3 gave nothing): x damage, +35% a step for BUZZSAW HALO, STORM FRONT, RAILGUN and CLUSTER SWARM, like every other evolution; +15% a
    // step for DEADEYE (a gun: its bullets). 1 for anything else.
    public const float LegacyEvoStep = .35f, DeadeyeEvoStep = .15f;
    public static float EvoStep(int slot)
    {
        var t = TypeOf(slot);
        int e = Mathf.Clamp(LevelOf(slot), 1, DroneTypes.EvoMaxLevel) - 1;
        switch (t)
        {
            case DroneType.BuzzsawHalo: case DroneType.StormFront: case DroneType.Railgun: case DroneType.ClusterSwarm: return 1f + LegacyEvoStep * e;
            case DroneType.Deadeye: return 1f + DeadeyeEvoStep * e;
        }
        return 1f;
    }

    // x the size of a drone's bolt and its blast: BIG SHOT.
    public static float SizeScale(int slot)
    {
        int l = ModuleLevelOn(slot, DroneType.BigShot);
        return l > 0 ? DroneTypes.BigShotDamage[Mathf.Clamp(l, 0, DroneTypes.MasteryLevel)] : 1f;
    }

    // The chance one of this drone's bullets is a crit: CRIT (a DEADEYE keeps its Crit part's chance).
    public static float CritChance(int slot)
    {
        var t = TypeOf(slot);
        int crit = ModuleLevelOn(slot, DroneType.Crit);
        if (t == DroneType.Deadeye && !open[Mathf.Clamp(slot, 0, DroneSquad.Capacity - 1)]) crit = Mathf.Max(crit, partB[slot]);   // (it keeps its Crit part's level; the socket's copy is the same one)
        return crit > 0 ? DroneTypes.CritChance[Mathf.Clamp(crit, 0, DroneTypes.MasteryLevel)] : 0f;
    }

    // DEADEYE: is this lock a NEW target for the drone (its first shot at it is a crit)? Remembers the target.
    static readonly Object[] lastTarget = new Object[DroneSquad.Capacity];
    public static bool DeadeyeFirstShot(int slot, Object target)
    {
        if (TypeOf(slot) != DroneType.Deadeye || target == null) return false;
        bool first = lastTarget[slot] != target;
        lastTarget[slot] = target;
        return first;
    }

    // OVERCLOCK / HYPERDRIVE: the squad fires faster the longer the finger has been down since the last pause.
    static float heldSeconds;
    public static float HeldSeconds { get { return heldSeconds; } }
    public static void TickHold(float dt, bool frozen)
    {
        if (frozen) heldSeconds = 0f;
        else if (dt > 0f) heldSeconds += dt;
    }
    public static void SetHeldForTests(float seconds) { heldSeconds = seconds; }

    public static float FireRate
    {
        get
        {
            if (!RunLevel.Active) return 1f;
            int over = ActiveLevel(DroneType.Overclock);
            if (over <= 0) return 1f;
            float max = DroneTypes.OverclockMax[Mathf.Clamp(over, 0, DroneTypes.MasteryLevel)];
            float ramp = over >= DroneTypes.FromOld(4) ? DroneTypes.OverclockFastRampSeconds : DroneTypes.OverclockRampSeconds;
            return 1f + (max - 1f) * Mathf.Clamp01(heldSeconds / ramp);
        }
    }

    public static float SiphonBonus { get { return DroneTypes.SiphonBonus[Mathf.Clamp(ActiveLevel(DroneType.Siphon), 0, DroneTypes.MasteryLevel)]; } }
    public static float LuckyChance { get { return DroneTypes.LuckyChance[Mathf.Clamp(ActiveLevel(DroneType.LuckyStar), 0, DroneTypes.MasteryLevel)]; } }

    // ---- ENEMIES GET TOUGHER WITH THE SQUAD (HeartTiers' PlayerPower.Levels, PowerCreep's ShotAtoms.PowerLevel) ----
    // Both already read what the build writes through: the active drones, a form drone's core level, a shot drone's own
    // atom level and the shared Rapid level. What they cannot see is counted here, in SHOT-ATOM LEVELS (the unit both
    // use): a level of BIG SHOT, CRIT or OVERCLOCK is one atom level (firepower, like a level of Twin); a level of
    // STARDUST SIPHON or LUCKY STAR is half (PerkPowerShare: economy, not firepower); a fusion counts the part it does
    // not already show (DEADEYE's Crit levels, HYPERDRIVE's Overclock levels) plus FusionPowerBonus. A Mastery is its
    // Mastery level, counted like any other.
    public const float PerkPowerShare = .5f;
    public const int FusionPowerBonus = 2;
    // A form drone's core levels past the first, which ShotAtoms.PowerLevel never counted (PlayerPower counts cores itself).
    public static int FormCoreLevels
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < DroneSquad.Slots; i++)
                if (IsTyped(i) && DroneSquad.IsActive(i) && PowerCore(i) > 1) sum += PowerCore(i) - 1;
            return sum;
        }
    }
    // The core level a drone counts for in the power sums: its own, or (an evolution) the level of the drone it came from, whichever is higher.
    public static int PowerCore(int slot) { return slot >= 0 && slot < DroneSquad.Slots ? Mathf.Max(DroneSquad.CoreLevel(slot), coreFloor[slot]) : 0; }
    // ONLY MODULES THAT ACT ARE COUNTED (the one table, ModuleFit): a DRONE module on the drone it acts on (on a gun, TWIN / PIERCE / SPLIT /
    // RICOCHET / ARC are already counted as that drone's shot atoms); a SQUAD or SHIP module ONCE, at its best flying copy, and a squad module
    // only while some flying drone uses it. A DEADEYE's Crit is counted once (its socket copy, or the part it was made from).
    public static int HiddenPowerAtoms
    {
        get
        {
            float sum = 0f;
            // the squad and ship modules, once each (RAPID is the shared shot atom: counted there)
            foreach (var m in DroneTypes.Pool)
            {
                if (!DroneTypes.IsModule(m) || ModuleFit.IsDroneModule(m) || m == DroneType.Rapid) continue;
                int lv = ActiveModuleLevel(m);
                if (lv <= 0 || (ModuleFit.IsSquadModule(m) && !ModuleFit.ActsInSquad(m))) continue;
                sum += m == DroneType.Siphon || m == DroneType.LuckyStar ? lv * PerkPowerShare : lv;
            }
            for (int i = 0; i < DroneSquad.Slots; i++)
            {
                if (!DroneSquad.IsActive(i)) continue;
                // the drone modules it carries (a knocked-out drone's are paused with it)
                var shape = ModuleFit.ShapeAt(i);
                for (int k = 0; k < Sockets; k++)
                {
                    var m = modTypes[i * Sockets + k];
                    if (m == DroneType.None || !ModuleFit.IsDroneModule(m) || !ModuleFit.Acts(shape, m)) continue;
                    ShotAtom atom;
                    if (shape == FitShape.Gun && DroneTypes.AtomOf(m, out atom)) continue;   // (a gun's shot atoms: PlayerPower and ShotAtoms.PowerLevel count them)
                    sum += modLevels[i * Sockets + k];
                }
                if (!IsTyped(i)) continue;
                switch (types[i])
                {
                    case DroneType.Deadeye: sum += (HoldsModule(i, DroneType.Crit) ? 0 : partB[i]) + FusionPowerBonus; break;
                    default: sum += DroneWave2Tuning.HiddenPower(types[i], levels[i], partA[i], partB[i]); break;
                }
            }
            return Mathf.FloorToInt(sum);
        }
    }

    // "DRONE 2  CRIT L3" (the HUD strip, the catch line).
    public static string Label(int slot)
    {
        var t = TypeOf(slot);
        if (t == DroneType.None) return "EMPTY";
        if (open[slot]) return DroneTypes.Name(DroneType.Gunner) + " (OPEN)";   // (the roster's name: PICKET, as on its card and in the ATLAS LOG)
        return DroneTypes.Name(t) + (DroneTypes.IsCombo(t) ? "" : " " + DroneTypes.LevelWord(levels[slot]));
    }
}
