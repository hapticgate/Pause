using UnityEngine;

// THE DRONE BUILD of a dust level-up run (RunLevel.Active; docs/dust-levelup.md): EACH DRONE HOLDS EXACTLY ONE UPGRADE
// TYPE, up to DroneTypes.MaxLevel (7; a Legendary's Mastery is one more), so the squad's size is how varied a build can be.
//
//   FORM drones    how the drone fires: GUNNER (straight), SWEEPER (25 degrees left / right), HUNTER (aimed)
//   SHOT drones    a straight gun whose bullets carry the effect: TWIN, PIERCE, SPLIT, RICOCHET, ARC, BIG SHOT, CRIT;
//                  RAPID's drone speeds the whole squad
//   PERK drones    a straight gun that gives the squad its perk while it flies: OVERCLOCK, STARDUST SIPHON, LUCKY STAR
//   COMBO drones   two drones fused (DronePickDeck): DEADEYE (Hunter + Crit), HYPERDRIVE (Overclock + Rapid)
//
// A slot is EMPTY (a dock slot not lit yet), OPEN (a fresh Gunner: the starter, a recruit, the drone a fusion freed) or
// TYPED. A new type can only land on an empty or open slot; with none left the squad is FULL and every card is a
// level-up. Room comes back only through Recruit (a new open Gunner, up to DroneSquad.RunCap) or a fusion (two drones
// become one combo drone; the other is a fresh open Gunner).
//
// This class owns the build and WRITES IT THROUGH to the systems that already fly the drones (DroneSquad's firing mode and
// core level, ShotAtoms' per-drone levels and the shared Rapid level), so the guns, the HUD strip, the marks on the
// drones, enemy scaling (ShotAtoms.PowerLevel) and the knock-out all read it without a second code path. Nothing here
// runs with the flag off.
public enum DroneType
{
    None = 0,
    Gunner, Sweeper, Hunter,
    Twin, Pierce, Split, Ricochet, Arc, Rapid, BigShot, Crit,
    Overclock, Siphon, LuckyStar,
    Deadeye, Hyperdrive,
    // WAVE 2 (FeatureFlags.DroneWave2, docs/dust-levelup.md): never dealt with the flag off
    OrbitBlade, Sentry, NovaPulse, ShieldWarden, MissilePod, Lance, TeslaCoil, MineLayer, Magnet, Medic,
    FrostRounds, Burn, Gravity,
    TimeShard, Echo,
    BuzzsawHalo, GlacierPulse, StormCrown, ClusterSwarm, Aegis, Railgun, NapalmField, ChronoLoop,
}

public enum DroneClass { Form, Shot, Perk, Combo }

public static class DroneTypes
{
    public const int Count = 40;
    // THE ONE MAX LEVEL (user, 2026-12-20: drones and modules go L1 -> L7; "start with L7 as max and we'll add more levels if it
    // doesn't feel right"). EVERYTHING reads these two (the pick deck, the HUD notches, the loot boxes, the codex, the drone art):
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

    // Every type a card can deal (the combos come only from a fusion).
    public static readonly DroneType[] Pool =
    {
        DroneType.Gunner, DroneType.Sweeper, DroneType.Hunter,
        DroneType.Twin, DroneType.Pierce, DroneType.Split, DroneType.Ricochet, DroneType.Arc, DroneType.Rapid, DroneType.BigShot, DroneType.Crit,
        DroneType.Overclock, DroneType.Siphon, DroneType.LuckyStar,
    };
    // WAVE 2: the 15 types the flag adds to the deck (DroneWave2.On), and every type a card can deal with it on.
    public static readonly DroneType[] Wave2Pool =
    {
        DroneType.OrbitBlade, DroneType.Sentry, DroneType.NovaPulse, DroneType.ShieldWarden, DroneType.MissilePod, DroneType.Lance,
        DroneType.TeslaCoil, DroneType.MineLayer, DroneType.Magnet, DroneType.Medic,
        DroneType.FrostRounds, DroneType.Burn, DroneType.Gravity,
        DroneType.TimeShard, DroneType.Echo,
    };
    public static readonly DroneType[] FullPool = Join(Pool, Wave2Pool);
    // What the deck deals now: the first 14 with the flag off (exactly as before), all 29 with it on.
    public static DroneType[] DealPool { get { return DroneWave2.On ? FullPool : Pool; } }

    public struct Combo { public DroneType type, a, b; }
    public static readonly Combo[] Combos =
    {
        new Combo { type = DroneType.Deadeye, a = DroneType.Hunter, b = DroneType.Crit },
        new Combo { type = DroneType.Hyperdrive, a = DroneType.Overclock, b = DroneType.Rapid },
    };
    public static readonly Combo[] Wave2Combos =
    {
        new Combo { type = DroneType.BuzzsawHalo, a = DroneType.OrbitBlade, b = DroneType.Ricochet },
        new Combo { type = DroneType.GlacierPulse, a = DroneType.NovaPulse, b = DroneType.FrostRounds },
        new Combo { type = DroneType.StormCrown, a = DroneType.TeslaCoil, b = DroneType.Arc },
        new Combo { type = DroneType.ClusterSwarm, a = DroneType.MissilePod, b = DroneType.Split },
        new Combo { type = DroneType.Aegis, a = DroneType.ShieldWarden, b = DroneType.Medic },
        new Combo { type = DroneType.Railgun, a = DroneType.Lance, b = DroneType.Pierce },
        new Combo { type = DroneType.NapalmField, a = DroneType.MineLayer, b = DroneType.Burn },
        new Combo { type = DroneType.ChronoLoop, a = DroneType.TimeShard, b = DroneType.Echo },
    };
    public static readonly Combo[] AllCombos = Join(Combos, Wave2Combos);
    // The fusions the deck can offer now (the first two with the flag off).
    public static Combo[] ActiveCombos { get { return DroneWave2.On ? AllCombos : Combos; } }
    public static bool IsWave2(DroneType t) { return t >= DroneType.OrbitBlade; }

    static T[] Join<T>(T[] a, T[] b)
    {
        var r = new T[a.Length + b.Length];
        a.CopyTo(r, 0); b.CopyTo(r, a.Length);
        return r;
    }

    static readonly string[] names =
    {
        "", "GUNNER", "SWEEPER", "HUNTER", "TWIN", "PIERCE", "SPLIT", "RICOCHET", "ARC", "RAPID", "BIG SHOT", "CRIT",
        "OVERCLOCK", "STARDUST SIPHON", "LUCKY STAR", "DEADEYE", "HYPERDRIVE",
        "ORBIT BLADE", "SENTRY", "NOVA PULSE", "SHIELD WARDEN", "MISSILE POD", "LANCE", "TESLA COIL", "MINE LAYER", "MAGNET", "MEDIC",
        "FROST ROUNDS", "BURN", "GRAVITY", "TIME SHARD", "ECHO",
        "BUZZSAW HALO", "GLACIER PULSE", "STORM CROWN", "CLUSTER SWARM", "AEGIS", "RAILGUN", "NAPALM FIELD", "CHRONO LOOP",
    };
    // Resources/DronePicks/<key>
    static readonly string[] keys =
    {
        "", "gunner", "sweeper", "hunter", "twin", "pierce", "split", "ricochet", "arc", "rapid", "big_shot", "crit",
        "overclock", "siphon", "lucky_star", "deadeye", "hyperdrive",
        "orbit_blade", "sentry", "nova_pulse", "shield_warden", "missile_pod", "lance", "tesla_coil", "mine_layer", "magnet", "medic",
        "frost_rounds", "burn", "gravity", "time_shard", "echo",
        "buzzsaw_halo", "glacier_pulse", "storm_crown", "cluster_swarm", "aegis", "railgun", "napalm_field", "chrono_loop",
    };
    static readonly DroneClass[] classes =
    {
        DroneClass.Form,
        DroneClass.Form, DroneClass.Form, DroneClass.Form,
        DroneClass.Shot, DroneClass.Shot, DroneClass.Shot, DroneClass.Shot, DroneClass.Shot, DroneClass.Shot, DroneClass.Shot, DroneClass.Shot,
        DroneClass.Perk, DroneClass.Perk, DroneClass.Perk,
        DroneClass.Combo, DroneClass.Combo,
        DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form, DroneClass.Form,
        DroneClass.Shot, DroneClass.Shot, DroneClass.Shot,
        DroneClass.Perk, DroneClass.Perk,
        DroneClass.Combo, DroneClass.Combo, DroneClass.Combo, DroneClass.Combo, DroneClass.Combo, DroneClass.Combo, DroneClass.Combo, DroneClass.Combo,
    };

    public static string Name(DroneType t) { return names[(int)t]; }
    public static string Key(DroneType t) { return keys[(int)t]; }
    public const string IconRoot = "DronePicks/";
    // ONE ART SET (user, 2026-12-20, option B): a DRONE is its own 1.5 ship sprite (Resources/PickDrones/<key>_L1..L7, a fusion
    // PickDrones/<key>), with no coin or frame behind it; a MODULE is its square chip (Resources/PickChips/<key>, and <key>_locked
    // while it is undiscovered). DronePicks/<key> is only the stand-in for a drone that has no art yet (the removed Shield Warden and
    // Medic, a few fusions); the chest, vault, recruit and the dust bits live there too.
    public const string OwnArtRoot = "PickDrones/", ChipRoot = "PickChips/";
    public static bool IsModule(DroneType t) { var c = ClassOf(t); return c == DroneClass.Shot || c == DroneClass.Perk; }
    static readonly string[] iconPaths = new string[keys.Length];
    // The resource path of the type's picture: ONE answer for the cards, the drone's badge, the dock, the ATLAS LOG and the previews.
    public static string IconPath(DroneType t)
    {
        if (t == DroneType.None) return null;
        int i = (int)t;
        if (iconPaths[i] == null)
        {
            string k = keys[i], p = IsModule(t) ? ChipRoot + k : OwnArtRoot + k + "_L1";
            if (Resources.Load<Sprite>(p) == null) p = OwnArtRoot + k;      // a fusion's sprite
            if (Resources.Load<Sprite>(p) == null) p = IconRoot + k;        // no art yet: the stand-in
            iconPaths[i] = p;
        }
        return iconPaths[i];
    }
    // A module's greyed chip (undiscovered); null for anything else.
    public static Sprite LockedIcon(DroneType t) { return t != DroneType.None && IsModule(t) ? Resources.Load<Sprite>(ChipRoot + keys[(int)t] + "_locked") : null; }
    // The art ladder: a drone's level shown as its sprite (the art has seven, DroneTypes.MaxLevel levels spread across them).
    public static int ArtLevel(int level)
    {
        int max = MaxLevel;
        if (max <= 1) return 1;
        float a = 1f + (Mathf.Clamp(level, 1, max) - 1f) * 6f / (max - 1f);
        return Mathf.Clamp(Mathf.FloorToInt(a + .5f), 1, 7);
    }
    public static Sprite Icon(DroneType t) { return t == DroneType.None ? null : Resources.Load<Sprite>(IconPath(t)); }

    public static DroneClass ClassOf(DroneType t) { return classes[Mathf.Clamp((int)t, 0, classes.Length - 1)]; }
    public static bool IsCombo(DroneType t) { return ClassOf(t) == DroneClass.Combo; }
    // The fusion a combo type is (false: not a combo).
    public static bool ComboOf(DroneType t, out Combo combo)
    {
        foreach (var c in AllCombos) if (c.type == t) { combo = c; return true; }
        combo = default(Combo);
        return false;
    }
    public static string ClassWord(DroneType t)
    {
        switch (ClassOf(t)) { case DroneClass.Form: return "FORM"; case DroneClass.Shot: return "SHOT"; case DroneClass.Perk: return "PERK"; default: return "COMBO"; }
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
        return ClassOf(t) == DroneClass.Form && t != DroneType.MissilePod && t != DroneType.Sentry && t != DroneType.ClusterSwarm && t != DroneType.ChronoLoop;
    }

    public static int CoreLevelOf(DroneType t, int level, int partA)
    {
        switch (t)
        {
            case DroneType.MissilePod: return level >= FromOld(2) ? 2 : 1;
            case DroneType.Sentry: return level >= MasteryLevel ? 3 : level >= FromOld(3) ? 2 : 1;
            case DroneType.Deadeye: return Mathf.Max(1, partA);
            case DroneType.ClusterSwarm: return 2;
            case DroneType.ChronoLoop: return 1;
        }
        if (ClassOf(t) == DroneClass.Combo && IsWave2(t)) return Mathf.Max(1, partA);   // a wave-2 fusion shows its form part's levels
        if (ClassOf(t) == DroneClass.Form) return level;
        return 1;
    }

    // ---- the ladders, by level 0..MasteryLevel (the last = the Mastery), each stretched over L1..L7 (Spread) ----
    public static readonly float[] BigShotDamage = Spread(new[] { 1f, 1.3f, 1.45f, 1.6f, 1.8f, 2f, 2.3f });
    public static readonly float[] CritChance = Spread(new[] { 0f, .10f, .15f, .20f, .25f, .30f, .36f });
    public const float CritDamage = 3f;
    public static readonly float[] OverclockMax = Spread(new[] { 1f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 2.75f });
    public const float OverclockRampSeconds = 6f, OverclockFastRampSeconds = 4f, HyperdriveMax = 3f;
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
            case DroneType.Rapid: return "WHOLE SQUAD FIRES +" + Pct(ShotAtomTuning.RapidBonus[l]) + "% FASTER";
            case DroneType.BigShot: return "ITS SHOTS HIT +" + Pct(BigShotDamage[l] - 1f) + "% HARDER";
            case DroneType.Crit: return Pct(CritChance[l]) + "% OF ITS HITS DO TRIPLE DAMAGE";
            case DroneType.Overclock: return "HOLD: SQUAD FIRE RAMPS TO x" + OverclockMax[l].ToString("0.##");
            case DroneType.Siphon: return "DRONE KILLS DROP +" + Pct(SiphonBonus[l]) + "% STAR DUST";
            case DroneType.LuckyStar: return Pct(LuckyChance[l]) + "% OF DROPPED 1s ARE 3s";
            case DroneType.Deadeye: return "FIRST SHOT AT EACH NEW TARGET CRITS";
            case DroneType.Hyperdrive: return "HOLD: SQUAD FIRE RAMPS TO x" + HyperdriveMax.ToString("0.##");
        }
        return DroneWave2Tuning.Line(t, l);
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

    public const int BanishesPerRun = 3;
    public static int BanishesLeft { get; private set; } = BanishesPerRun;
    public static int Picks { get; private set; }        // cards taken this run
    public static int Version { get; private set; }

    public static void BeginRun()
    {
        for (int i = 0; i < DroneSquad.Capacity; i++) { types[i] = DroneType.None; levels[i] = 0; open[i] = false; partA[i] = partB[i] = 0; }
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
    public static bool CanRecruit { get { return DroneSquad.Slots < DroneSquad.RunCap; } }

    // The typed drone of this type (-1: none). A type is never held twice.
    public static int SlotOf(DroneType t)
    {
        if (t == DroneType.None) return -1;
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
                if (IsTyped(i) && !DroneTypes.IsCombo(types[i]) && levels[i] < DroneTypes.MaxLevel) return false;
            return true;
        }
    }

    // The type's level while its drone is flying (0: not held, or knocked out).
    public static int ActiveLevel(DroneType t)
    {
        int s = SlotOf(t);
        return s >= 0 && DroneSquad.IsActive(s) ? levels[s] : 0;
    }

    // ---- writing ----

    // A new type lands on `slot` (empty or open) at `level`.
    public static bool SetType(int slot, DroneType t, int level)
    {
        if (slot < 0 || slot >= DroneSquad.Slots || t == DroneType.None || !IsOpen(slot) || Owns(t)) return false;
        types[slot] = t; levels[slot] = Mathf.Clamp(level, 1, DroneTypes.MasteryLevel); open[slot] = false; partA[slot] = partB[slot] = 0;
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    public static bool SetLevel(int slot, int level)
    {
        if (!IsTyped(slot) || DroneTypes.IsCombo(types[slot])) return false;
        levels[slot] = Mathf.Clamp(level, 1, DroneTypes.MasteryLevel);
        Apply(slot);
        DroneSquad.Select(slot);
        Version++;
        return true;
    }

    // RECRUIT: one more drone, a fresh open Gunner. -1 at the run cap.
    public static int Recruit()
    {
        int slot = DroneSquad.AddPlainDrone();
        if (slot < 0) return -1;
        types[slot] = DroneType.Gunner; levels[slot] = 1; open[slot] = true; partA[slot] = partB[slot] = 0;
        Apply(slot);
        Version++;
        return slot;
    }

    public static bool CanFuse(DroneTypes.Combo c, bool early)
    {
        if (Owns(c.type)) return false;
        int a = SlotOf(c.a), b = SlotOf(c.b);
        if (a < 0 || b < 0) return false;
        // EVOLUTIONS NEED BOTH DRONES AT THE MAX LEVEL (L7), whatever the pick's rarity: `early` (the old Legendary shortcut) no longer lowers it
        return levels[a] >= DroneTypes.ComboPartLevel && levels[b] >= DroneTypes.ComboPartLevel;
    }

    // The two drones become one combo drone (on the first part's slot); the other goes back to a fresh open Gunner.
    public static bool Fuse(DroneTypes.Combo c, out int comboSlot, out int freedSlot)
    {
        comboSlot = SlotOf(c.a); freedSlot = SlotOf(c.b);
        if (comboSlot < 0 || freedSlot < 0 || Owns(c.type)) return false;
        partA[comboSlot] = levels[comboSlot]; partB[comboSlot] = levels[freedSlot];
        types[comboSlot] = c.type; levels[comboSlot] = DroneTypes.MaxLevel; open[comboSlot] = false;
        types[freedSlot] = DroneType.Gunner; levels[freedSlot] = 1; open[freedSlot] = true; partA[freedSlot] = partB[freedSlot] = 0;
        Apply(comboSlot); Apply(freedSlot);
        DroneSquad.Select(comboSlot);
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
        for (int a = 0; a < ShotAtomTuning.PerDroneAtoms; a++)
        {
            ShotAtom own;
            int want = DroneTypes.AtomOf(t, out own) && (int)own == a ? levels[slot] : 0;
            if (ShotAtoms.Level(slot, (ShotAtom)a) != want) ShotAtoms.SetLevel(slot, (ShotAtom)a, want);
        }
        int rapid = 0;
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            if (open[i]) continue;
            if (types[i] == DroneType.Rapid) rapid = Mathf.Max(rapid, levels[i]);
            else if (types[i] == DroneType.Hyperdrive) rapid = Mathf.Max(rapid, partB[i]);
        }
        if (ShotAtoms.Level(ShotAtom.Rapid) != rapid) ShotAtoms.SetLevel(ShotAtom.Rapid, rapid);
    }

    // A knocked-out drone is back (DroneSquad.TickKnockOuts): it keeps its type and level.
    public static void OnReturned(int slot) { Apply(slot); }

    // ---- what the guns and the drops read ----

    // x a drone's bullet damage: BIG SHOT.
    public static float DamageScale(int slot)
    {
        return TypeOf(slot) == DroneType.BigShot && !open[slot] ? DroneTypes.BigShotDamage[Mathf.Clamp(levels[slot], 0, DroneTypes.MasteryLevel)] : 1f;
    }

    // The chance one of this drone's bullets is a crit: CRIT (a DEADEYE keeps its Crit part's chance).
    public static float CritChance(int slot)
    {
        var t = TypeOf(slot);
        if (open[Mathf.Clamp(slot, 0, DroneSquad.Capacity - 1)]) return 0f;
        if (t == DroneType.Crit) return DroneTypes.CritChance[Mathf.Clamp(levels[slot], 0, DroneTypes.MasteryLevel)];
        if (t == DroneType.Deadeye) return DroneTypes.CritChance[Mathf.Clamp(partB[slot], 0, DroneTypes.MasteryLevel)];
        return 0f;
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
            int hyper = ActiveLevel(DroneType.Hyperdrive), over = ActiveLevel(DroneType.Overclock);
            if (hyper <= 0 && over <= 0) return 1f;
            float max = hyper > 0 ? DroneTypes.HyperdriveMax : DroneTypes.OverclockMax[Mathf.Clamp(over, 0, DroneTypes.MasteryLevel)];
            float ramp = hyper > 0 || over >= DroneTypes.FromOld(4) ? DroneTypes.OverclockFastRampSeconds : DroneTypes.OverclockRampSeconds;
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
                if (IsTyped(i) && DroneSquad.IsActive(i) && DroneSquad.CoreLevel(i) > 1) sum += DroneSquad.CoreLevel(i) - 1;
            return sum;
        }
    }
    public static int HiddenPowerAtoms
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < DroneSquad.Slots; i++)
            {
                if (!IsTyped(i) || !DroneSquad.IsActive(i)) continue;
                switch (types[i])
                {
                    case DroneType.BigShot: case DroneType.Crit: case DroneType.Overclock: sum += levels[i]; break;
                    case DroneType.Siphon: case DroneType.LuckyStar: sum += levels[i] * PerkPowerShare; break;
                    case DroneType.Deadeye: sum += partB[i] + FusionPowerBonus; break;
                    case DroneType.Hyperdrive: sum += partA[i] + FusionPowerBonus; break;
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
        if (open[slot]) return "GUNNER (OPEN)";
        return DroneTypes.Name(t) + (DroneTypes.IsCombo(t) ? "" : " " + DroneTypes.LevelWord(levels[slot]));
    }
}
