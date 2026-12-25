using UnityEngine;

// STAR DUST DROPS FROM ENEMY DEATHS (RunLevel.Active; docs/dust-levelup.md). With the flag on this is the ONLY way star
// dust appears in a run: no dust trails, no flight trickle, no kill crumbs, no elite reward paid straight to the balance.
// The feel asked for is a STREAM OF SMALL PIECES: every kill spills a handful, and the pilot vacuums them up.
//
//   ordinary enemy   a CLUSTER of 8-16 pieces (11.8 on average), MOSTLY FRACTIONS: 0.25 (50%), 0.5 (20%), 0.75 (12%), with a
//                    1 (10%), a 2 (4%), a 3 (3.5%) or, rarely, a 4 (0.5%) among them -- a shower worth what the old one was
//   hazard           a rock, a mine or any other hazard the PILOT destroys: 3-6 pieces, nearly all fractions (a 1 one
//                    time in twenty). Never when it leaves the screen or expires by itself.
//   elite            17 pieces worth 30: four 5s, a 4, a 2 and eleven fractions (DustDropTuning.Elite*)
//   boss             a big burst the pilot flies through: 112 pieces at a run's first boss (4 5s, 3 4s, 14 3s, 6 2s, 30 1s
//                    and 55 fractions; worth 135), +BossGrowthPerBoss (15%) for every boss destroyed before it in the run -- so it grows
//                    world by world and on through the loops -- up to BossGrowthCap (x2)
//   an enemy another enemy shot, a kill while the ship is dead, anything that just despawns: nothing
//
// The 1, 3 and 5 are the same pickups as before (the small / medium / Bright star prefabs, so the catch, the magnet, the
// score popup, the ultimate's charge and the achievements are untouched); the 0.25, 0.5, 0.75, 2 and 4 are DustBitPickup.
// THE VALUES: 0.25 0.5 0.75 1 2 3 4 5, each with its own look and its own pool.
//
// TWO VALUES, ON PURPOSE. A caught piece pays the run's LEVEL its face value (0.25 / 0.5 / 0.75 / 1 / 3 / 5, counted in
// quarters: RunLevel) and pays the WALLET that pickup's usual value (0.5 / 0.75 / 1 star dust for a 1 / 3 / 5:
// collisionDetection's star values) x WalletShare -- 0.30 / 0.45 / 0.60 -- and a fraction its share of a 1's (0.075 /
// 0.15 / 0.225, through the quarter bank below). The shower is thick -- four times the pickups a run used to catch --
// so each piece is worth little and a run's take-home stays about where it was (DustLevelUpTest simulates both).
//
// The squad's perks act here: STARDUST SIPHON adds pieces to a drone kill's cluster, LUCKY STAR turns 1s into 3s. The
// low pass and the gravity run (AltitudeChange.DustRate, x1.71 / x3) used to speed the dust trails: now they add pieces
// to the clusters, at the same rate.
public static class DustDropTuning
{
    // An ordinary cluster's size: the chance of 8, 9 ... 16 pieces (sums to 1; 11.76 on average).
    public static readonly float[] ClusterChance = { .06f, .10f, .14f, .17f, .17f, .14f, .10f, .07f, .05f };
    public const int ClusterMin = 8;
    // What each piece of it is, in the order of MixValues: 0.25, 0.5, 0.75, 1, 2, 3, 4 (sums to 1): mostly fractions, 0.62 a
    // piece on average -- the SAME face value a piece as before the 2 and the 4 came (the 2 and the 4 are paid for by more
    // 0.25s, so a kill pours more pieces for the same dust). The 5 only comes from elites and bosses.
    public static readonly float[] EnemyMix = { .50f, .20f, .12f, .10f, .04f, .035f, .005f };
    public static readonly int[] MixValues = { 1, 2, 3, 4, 8, 12, 16 };   // the worth of each entry of a mix, in quarters
    public const int MixThree = 5;                             // (the index of the 3 in a mix)
    public const float LuckyEnemyScale = .165f / .10f;          // the old share of 1s over today's: Lucky Star's benefit is held
    public const float MediumChance = .035f;                   // (a piece is a 3: EnemyMix[MixThree])
    // A destroyed hazard's (a rock, a mine): the chance of 3, 4, 5 and 6 pieces, and what each is.
    public static readonly float[] HazardChance = { .35f, .35f, .20f, .10f };
    public const int HazardMin = 3;
    public static readonly float[] HazardMix = { .55f, .28f, .12f, .05f, 0f, 0f, 0f };
    // An elite: 120 quarters (30), the same as before the 2 and the 4 -- 17 pieces: four 5s, a 4, a 2 and 11 fractions.
    public const int EliteFives = 4, EliteFours = 1, EliteTwos = 1, EliteOnes = 0, EliteQ1 = 7, EliteQ2 = 3, EliteQ3 = 1;
    // A boss's first burst: 540 quarters (135), 112 pieces: 5s, 4s, 3s, 2s, 1s and the fractions.
    public const int BossFives = 4, BossFours = 3, BossThrees = 14, BossTwos = 6, BossOnes = 30, BossQ1 = 37, BossQ2 = 15, BossQ3 = 3;
    // What a caught piece pays the wallet, as a share of that pickup's usual value (0.5 / 0.75 / 1).
    public const float WalletShare = .60f;
    public const float OneWallet = .5f * WalletShare;          // what a caught 1 pays: a quarter is a fourth of it
    // The 2 and the 4 pay the wallet by their face value, like the fractions and the 1 (a quarter is a fourth of a 1): 0.60 and
    // 1.20. (The 3 and the 5 keep their old discounted 0.45 and 0.60, so the totals of a drop are held by the mixes above.)
    public static float WalletOfWhole(int quarters) { return quarters * OneWallet * .25f; }
    public const float BossGrowthPerBoss = .15f, BossGrowthCap = 2f;         // x (1 + .15 a boss destroyed before it), at most x2
    public static float BossScale(int bossesBefore) { return Mathf.Min(BossGrowthCap, 1f + BossGrowthPerBoss * Mathf.Max(0, bossesBefore)); }
    public const float Spread = .42f, EliteSpread = .7f, BossSpread = 1.8f;   // world units a cluster scatters over
    public const int MaxPieces = 48;                           // of one ordinary cluster, whatever multiplies it

    public const int SmallPoints = 1, MediumPoints = 3, LargePoints = 5;
    // Experience toward the run's level: the piece's face value.
    public static int Points(DustSize size) { return size == DustSize.Large ? LargePoints : size == DustSize.Medium ? MediumPoints : SmallPoints; }
}

public static class DustDrops
{
    public struct Cluster
    {
        public int q1, q2, q3;            // the 0.25s, 0.5s, 0.75s
        public int ones, threes, fives;
        public int twos, fours;           // the 2s and the 4s
        public int Bits { get { return q1 + q2 + q3; } }
        public int Pieces { get { return q1 + q2 + q3 + ones + twos + threes + fours + fives; } }
        // Its worth, in quarters of a 1 (exact), and in whole points (rounded down).
        public int Quarters { get { return q1 + 2 * q2 + 3 * q3 + 4 * ones + 8 * twos + 12 * threes + 16 * fours + 20 * fives; } }
        public int Points { get { return Quarters / 4; } }
    }

    // ---- counters (tests, the sim) ----
    public static int Clusters { get; private set; }
    public static int PiecesDropped { get; private set; }
    public static int PointsDropped { get; private set; }
    public static Cluster Last { get; private set; }
    // Tests: where a piece would be placed (null: the scene's spawner, spawnGoodStuff.DropStar).
    public static System.Action<DustSize, Vector3> SpawnOverride;
    // Tests and captures: a fraction (1 / 2 / 3 quarters) with its flight. Unset, a bit goes to the overrides above as a Small.
    public static System.Action<int, Vector3, DustPour.Launch> BitOverride;
    // Tests: the rolls (0..1); null = UnityEngine.Random.
    public static System.Func<float> Roll;
    static float R() { return Roll != null ? Roll() : Random.value; }

    // ---- the latest boss burst's pieces (the Clean Sweep achievement): every one caught within BurstSeconds ----
    public const float BurstSeconds = 25f;   // after that its pieces are long off the screen (and their pooled objects reused)
    static readonly System.Collections.Generic.HashSet<int> burstIds = new System.Collections.Generic.HashSet<int>();
    static int burstTotal, burstCaught;
    static float burstUntil;
    static bool burstOpen;
    public static int BurstLeft { get { return burstIds.Count; } }
    // Tests: a burst of these pieces.
    public static void TrackBurstForTests(System.Collections.Generic.IEnumerable<GameObject> pieces)
    {
        burstIds.Clear(); burstCaught = 0; burstUntil = Time.unscaledTime + BurstSeconds;
        foreach (var g in pieces) burstIds.Add(g.GetInstanceID());
        burstTotal = burstIds.Count;
    }
    // collisionDetection: this piece of star dust was caught.
    public static void OnPieceCaught(GameObject piece)
    {
        if (burstIds.Count == 0 || piece == null) return;
        if (Time.unscaledTime > burstUntil) { burstIds.Clear(); return; }
        if (!burstIds.Remove(piece.GetInstanceID())) return;
        burstCaught++;
        if (burstIds.Count == 0 && burstCaught == burstTotal && burstTotal > 0) LevelUpAchievements.OnBossBurstCleared();
    }

    // A burst piece is joining another (DustField): it is no longer looked for by itself; whoever takes it counts it.
    public static bool TakeBurstMember(GameObject piece) { return piece != null && burstIds.Count > 0 && burstIds.Remove(piece.GetInstanceID()); }
    public static void OnBurstPartsCaught(int parts)
    {
        if (parts <= 0 || burstTotal <= 0 || Time.unscaledTime > burstUntil) return;
        burstCaught += parts;
        if (burstIds.Count == 0 && burstCaught == burstTotal) LevelUpAchievements.OnBossBurstCleared();
    }

    public static void BeginRun() { bankedQuarters = 0; held.Clear(); builtThisFrame = 0; HazardClusters = 0; burstIds.Clear(); burstTotal = burstCaught = 0; BossesThisRun = 0; Clusters = 0; PiecesDropped = 0; PointsDropped = 0; Last = default(Cluster); }

    // An ordinary enemy's cluster. `siphon`: STARDUST SIPHON's bonus (0..), for a drone's kill; `lucky`: LUCKY STAR's chance
    // that a 1 is a 3; `rate`: the low pass / gravity run multiplier (1 at cruise). `roll` returns 0..1.
    public static Cluster RollEnemy(System.Func<float> roll, float siphon = 0f, float lucky = 0f, float rate = 1f)
    {
        // (an ordinary kill has fewer 1s than before the 2 and the 4, so Lucky Star promotes them at LuckyEnemyScale x the chance:
        // the same share of ALL pieces, 4.2% x 1.65 -> the old 6.9%, as at L5)
        return RollCluster(roll, DustDropTuning.ClusterChance, DustDropTuning.ClusterMin, DustDropTuning.EnemyMix, siphon, Mathf.Min(1f, lucky * DustDropTuning.LuckyEnemyScale), rate);
    }

    // A destroyed hazard's small cluster (the same perks and low-pass rate apply).
    public static Cluster RollHazard(System.Func<float> roll, float siphon = 0f, float lucky = 0f, float rate = 1f)
    {
        return RollCluster(roll, DustDropTuning.HazardChance, DustDropTuning.HazardMin, DustDropTuning.HazardMix, siphon, lucky, rate);
    }

    // How many 1s LUCKY STAR turned into 3s in the last roll (its sparkle, DroneLookFx.Lucky).
    public static int LastLucky { get; private set; }

    // `mix`: the chance a piece is each of MixValues (0.25, 0.5, 0.75, 1, 2, 3, 4).
    static Cluster RollCluster(System.Func<float> roll, float[] chance, int min, float[] mix, float siphon, float lucky, float rate)
    {
        float r = roll(), sum = 0f;
        int n = min + chance.Length - 1;
        for (int i = 0; i < chance.Length; i++)
        {
            sum += chance[i];
            if (r < sum) { n = min + i; break; }
        }
        n = Scaled(n, 1f + Mathf.Max(0f, siphon), roll);
        n = Scaled(n, Mathf.Max(1f, rate), roll);
        n = Mathf.Min(n, DustDropTuning.MaxPieces);
        var c = new Cluster();
        LastLucky = 0;
        for (int i = 0; i < n; i++)
        {
            float m = roll();
            int kind = mix.Length - 1;
            for (int k = 0; k < mix.Length; k++)
            {
                m -= mix[k];
                if (m < 0f) { kind = k; break; }
            }
            switch (kind)
            {
                case 0: c.q1++; break;
                case 1: c.q2++; break;
                case 2: c.q3++; break;
                case 3:
                    // (LUCKY STAR turns a 1 into a 3)
                    if (lucky > 0f && roll() < lucky) { c.threes++; LastLucky++; } else c.ones++;
                    break;
                case 4: c.twos++; break;
                case 5: c.threes++; break;
                default: c.fours++; break;
            }
        }
        return c;
    }

    // n x scale, the fraction decided by a roll (so the average is exact).
    static int Scaled(int n, float scale, System.Func<float> roll)
    {
        if (scale <= 1f) return n;
        float want = n * scale;
        int whole = Mathf.FloorToInt(want);
        return whole + (roll() < want - whole ? 1 : 0);
    }

    public static Cluster Elite()
    {
        return new Cluster { fives = DustDropTuning.EliteFives, fours = DustDropTuning.EliteFours, twos = DustDropTuning.EliteTwos, ones = DustDropTuning.EliteOnes,
                             q1 = DustDropTuning.EliteQ1, q2 = DustDropTuning.EliteQ2, q3 = DustDropTuning.EliteQ3 };
    }
    // The burst of the boss destroyed after `bossesBefore` others in this run (0: the first).
    public static Cluster Boss(int bossesBefore = 0)
    {
        float k = DustDropTuning.BossScale(bossesBefore);
        return new Cluster { fives = Mathf.RoundToInt(DustDropTuning.BossFives * k), fours = Mathf.RoundToInt(DustDropTuning.BossFours * k), threes = Mathf.RoundToInt(DustDropTuning.BossThrees * k),
                             twos = Mathf.RoundToInt(DustDropTuning.BossTwos * k), ones = Mathf.RoundToInt(DustDropTuning.BossOnes * k),
                             q1 = Mathf.RoundToInt(DustDropTuning.BossQ1 * k), q2 = Mathf.RoundToInt(DustDropTuning.BossQ2 * k), q3 = Mathf.RoundToInt(DustDropTuning.BossQ3 * k) };
    }

    // ---- THE QUARTER BANK: fractions reach the wallet as whole 1s, so nothing drifts ----
    static int bankedQuarters;
    public static int BankedQuarters { get { return bankedQuarters; } }
    // `quarters` more caught. Returns how many whole 1s that completes: the caller pays each exactly as a caught 1.
    public static int BankQuarters(int quarters)
    {
        bankedQuarters += Mathf.Max(0, quarters);
        int whole = bankedQuarters / 4;
        bankedQuarters -= whole * 4;
        return whole;
    }
    // The run is over: what is left in the bank, as star dust (its share of a caught 1), and the bank is emptied.
    public static float TakeBankedWallet()
    {
        float owed = bankedQuarters * DustDropTuning.OneWallet / 4f;
        bankedQuarters = 0;
        return owed;
    }

    public static int BossesThisRun { get; private set; }   // destroyed, with a burst dropped

    // Is this kill an ordinary enemy's (not a rock, mine or other hazard, not an elite, not a boss)?
    public static bool IsOrdinaryEnemy(GameObject target)
    {
        if (target == null || !target.CompareTag("Enimey")) return false;
        if (BossNamed(target) || target.TryGetComponent(out EliteShip _)) return false;
        var identity = target.GetComponent<EnemyIdentity>();
        return !(identity != null && identity.Def != null ? identity.Def.IsHazard : PrefabName.Is(target, "mine"));
    }

    // (ClearTarget keeps the answer: reading GameObject.name allocates, and this is asked per body per frame)
    static bool BossNamed(GameObject target)
    {
        ClearTarget body;
        return target.TryGetComponent(out body) ? body.IsBossNamed : target.name.StartsWith("Boss", System.StringComparison.Ordinal);
    }

    static bool Counts()
    {
        return RunLevel.Active && !buttonClicks.playerDied && !PortalPressure.EarningsClosed;
    }

    // Is this a HAZARD the pilot can destroy (a rock, a mine, any hazard-flagged body): not an enemy ship, elite or boss?
    public static bool IsHazard(GameObject target)
    {
        if (target == null) return false;
        if (target.CompareTag("Astr")) return true;
        if (!target.CompareTag("Enimey")) return false;
        if (BossNamed(target) || target.TryGetComponent(out EliteShip _)) return false;
        return !IsOrdinaryEnemy(target);
    }

    public static int HazardClusters { get; private set; }   // this run (tests)

    // collisionDetection.AwardDestroyedTarget: the pilot (or a drone) destroyed `target` -- the one place every kill the
    // pilot is paid for ends, so nothing that merely despawns or expires ever gets here.
    public static bool OnEnemyKilled(GameObject target) { return Kill(target, 1f); }

    // A hazard / enemy a hostile weapon destroyed (FRIENDLY FIRE, EliteShip.FriendlyKill): the same roll as the pilot's kill,
    // paid at ScoreRules.FriendlyFireDustShare of its worth (Scale). Never rolls siphon (that is a drone's perk).
    public static bool OnFriendlyKilled(GameObject target) { return Kill(target, ScoreRules.FriendlyFireDustShare); }

    // The cluster at `share` of its worth, in quarters, rounded UP (the smallest piece is a quarter), rebuilt from the
    // biggest pieces down, never with more whole pieces of a kind than the roll had (the rest in fractions). share >= 1 returns it unchanged.
    public static Cluster Scale(Cluster c, float share)
    {
        if (share >= 1f) return c;
        int q = Mathf.CeilToInt(c.Quarters * Mathf.Max(0f, share) - 1e-4f);
        var o = new Cluster();
        // (never more of a whole piece than the roll had, so a cluster of fractions stays fractions: wholes pay differently on pickup)
        o.fives = Mathf.Min(q / 20, c.fives); q -= o.fives * 20;
        o.fours = Mathf.Min(q / 16, c.fours); q -= o.fours * 16;
        o.threes = Mathf.Min(q / 12, c.threes); q -= o.threes * 12;
        o.twos = Mathf.Min(q / 8, c.twos); q -= o.twos * 8;
        o.ones = Mathf.Min(q / 4, c.ones); q -= o.ones * 4;
        o.q3 = q / 3; q %= 3;
        o.q2 = q / 2; q %= 2;
        o.q1 = q;
        return o;
    }

    static bool Kill(GameObject target, float share)
    {
        if (!Counts()) return false;
        bool enemy = IsOrdinaryEnemy(target);
        if (!enemy && !IsHazard(target)) return false;
        bool drone = DroneScoring.InProgress;
        float siphon = drone && share >= 1f ? DroneBuild.SiphonBonus : 0f;
        var c = enemy ? RollEnemy(R, siphon, DroneBuild.LuckyChance, AltitudeChange.DustRate) : RollHazard(R, siphon, DroneBuild.LuckyChance, AltitudeChange.DustRate);
        c = Scale(c, share);
        if (!enemy) HazardClusters++;
        Vector3 at = target.transform.position;
        Drop(c, at, enemy ? DustPour.Body.Enemy : DustPour.Body.Hazard);
        // the perks show where they paid (DroneLooks): SIPHON's motes pour into its drone, LUCKY STAR's 3s sparkle
        if (Application.isPlaying)
        {
            if (siphon > 0f) DroneLookFx.SiphonPour(at);
            if (LastLucky > 0) DroneLookFx.Lucky(at, LastLucky);
        }
        return true;
    }

    public static bool OnEliteKilled(Vector3 at, float share = 1f)
    {
        if (!Counts()) return false;
        Drop(Scale(Elite(), share), at, DustPour.Body.Elite);
        return true;
    }

    public static bool OnBossDestroyed(Vector3 at)
    {
        if (!Counts()) return false;
        burstIds.Clear(); burstCaught = 0; burstUntil = Time.unscaledTime + BurstSeconds; burstOpen = true;
        Drop(Boss(BossesThisRun), at, DustPour.Body.Boss);
        burstOpen = false; burstTotal = Last.Pieces;   // (every piece of it, the ones still held back for a later frame too)
        BossesThisRun++;
        return true;
    }

    // Tests and captures: every piece with its flight (the death point, and how it pours from it).
    public static System.Action<DustSize, Vector3, DustPour.Launch> PourOverride;

    // The cluster POURS OUT OF `at`, the spot the body died on (DustPour): every piece starts exactly there. `spread` is
    // kept for the callers' sake; the pour's own rings place the pieces.
    public static void Drop(Cluster c, Vector3 at, float spread) { Drop(c, at, DustPour.Body.Enemy); }

    public static void Drop(Cluster c, Vector3 at, DustPour.Body body)
    {
        Clusters++; Last = c;
        PiecesDropped += c.Pieces; PointsDropped += c.Points;
        int n = c.Pieces, k = 0;
        // the fractions pour first (low and quick), then the 1s, the 3s after them, the 5s last: the prize
        for (int i = 0; i < c.q1; i++) Place(1, at, body, n, k++);
        for (int i = 0; i < c.q2; i++) Place(2, at, body, n, k++);
        for (int i = 0; i < c.q3; i++) Place(3, at, body, n, k++);
        for (int i = 0; i < c.ones; i++) Place(4, at, body, n, k++);
        for (int i = 0; i < c.twos; i++) Place(8, at, body, n, k++);
        for (int i = 0; i < c.threes; i++) Place(12, at, body, n, k++);
        for (int i = 0; i < c.fours; i++) Place(16, at, body, n, k++);
        for (int i = 0; i < c.fives; i++) Place(20, at, body, n, k++);
        // a soft pop on the spot as they emerge (the guns' own kill spark: pooled pixel particles)
        if (Application.isPlaying && SpawnOverride == null && PourOverride == null && BitOverride == null) FloatieFx.Spark(FloatieFx.Kind.Kill, at, Vector3.up, TagPalette.Reward);
    }

    // A piece by its worth in quarters: 1 / 2 / 3 are the fractions, 4 / 12 / 20 the 1 / 3 / 5 (the star prefabs), 8 / 16 the 2 / 4.
    // "Bit" = a code-built pickup (DustBitPickup): the fractions, the 2 and the 4.
    public static bool IsBit(int quarters) { return quarters != 4 && quarters != 12 && quarters != 20; }
    public static DustSize SizeOf(int quarters) { return quarters >= 20 ? DustSize.Large : quarters >= 12 ? DustSize.Medium : DustSize.Small; }
    // How big it flies: a fraction low and quick (it lands first), the bigger ones higher and slower (they land last).
    public static float Weight(int quarters)
    {
        return quarters >= 20 ? 1f : quarters >= 16 ? .78f : quarters >= 12 ? .55f : quarters >= 8 ? .28f : quarters >= 4 ? 0f : -.38f;
    }

    static void Place(int quarters, Vector3 at, DustPour.Body body, int n, int k)
    {
        var launch = DustPour.Roll(body, Weight(quarters), k, n, R);
        // (its place in the ring stays inside the lane)
        if (at.x + launch.land.x > RailInset.PickupLaneHalf) launch.land.x = RailInset.PickupLaneHalf - at.x;
        if (at.x + launch.land.x < -RailInset.PickupLaneHalf) launch.land.x = -RailInset.PickupLaneHalf - at.x;
        if (IsBit(quarters) && BitOverride != null) { BitOverride(quarters, at, launch); return; }
        if (PourOverride != null) { PourOverride(SizeOf(quarters), at, launch); return; }
        if (SpawnOverride != null) { SpawnOverride(SizeOf(quarters), at); return; }
        if (spawnGoodStuff.Current == null) return;
        // NO PILE OF NEW OBJECTS IN ONE FRAME: a piece comes out of the prewarmed pool (spawnGoodStuff.PrewarmDust). Should
        // a pool ever run dry, at most MaxBuildsPerFrame pieces are built in a frame and the rest of the burst follows on
        // the next frames (Pump).
        if (!spawnGoodStuff.Current.DustPooled(quarters))
        {
            if (builtThisFrame >= MaxBuildsPerFrame) { held.Add(new Held { quarters = quarters, at = at, burst = burstOpen, launch = launch }); return; }
            builtThisFrame++;
        }
        // a boss burst is 124-248 pieces: no more than MaxActivationsPerFrame switch on in one frame, the rest follow in order (Pump)
        if (held.Count > 0 || (CapActive && ActivationsSpent()))
        {
            if (!spawnGoodStuff.Current.DustPooled(quarters)) builtThisFrame--;   // (it is built later, when it is released)
            held.Add(new Held { quarters = quarters, at = at, burst = burstOpen, launch = launch });
            return;
        }
        Spawn(quarters, at, burstOpen, launch);
    }

    public const int MaxBuildsPerFrame = 6;
    public const int MaxActivationsPerFrame = 40;
    static int activatedThisFrame, activationFrame = -1;
    // edit-mode tests drop whole bursts without a frame loop: the cap only applies in play (or when a test asks for it)
    public static bool CapInEditMode;
    static bool CapActive { get { return Application.isPlaying || CapInEditMode; } }
    // (the counter also restarts on a new frame by itself: Pump only runs while a level is active)
    static bool ActivationsSpent()
    {
        if (activationFrame != Time.frameCount) { activationFrame = Time.frameCount; activatedThisFrame = 0; }
        return activatedThisFrame >= MaxActivationsPerFrame;
    }
    public static int ActivatedThisFrame { get { return activatedThisFrame; } }
    struct Held { public int quarters; public Vector3 at; public bool burst; public DustPour.Launch launch; }
    static readonly System.Collections.Generic.List<Held> held = new System.Collections.Generic.List<Held>(64);
    static int builtThisFrame;
    public static int HeldPieces { get { return held.Count; } }

    static void Spawn(int quarters, Vector3 at, bool burst, DustPour.Launch launch)
    {
        activatedThisFrame++;
        var piece = IsBit(quarters) ? spawnGoodStuff.Current.DropBit(quarters, at) : spawnGoodStuff.Current.DropStar(SizeOf(quarters), at);
        if (piece == null) return;
        DustPourPiece.Ensure(piece).Begin(launch);
        if (burst) burstIds.Add(piece.GetInstanceID());
    }

    // The world is being left (BoardSweep): the pieces a pour still holds back are credited as caught, never built.
    public static int CreditHeld(collisionDetection catcher)
    {
        if (held.Count == 0) return 0;
        int n = 0;
        if (catcher != null && Counts())
            for (; n < held.Count; n++)
            {
                catcher.CreditDust(held[n].quarters);
                if (held[n].burst) burstCaught++;
            }
        held.Clear();
        if (n > 0 && burstIds.Count == 0 && burstTotal > 0 && burstCaught == burstTotal) LevelUpAchievements.OnBossBurstCleared();
        return n;
    }

    // Once a frame (spawnGoodStuff.Update): a new build budget, and the held pieces it now covers.
    public static void Pump()
    {
        builtThisFrame = 0;
        activatedThisFrame = 0;
        if (held.Count == 0) return;
        if (spawnGoodStuff.Current == null || !Counts()) { held.Clear(); return; }
        int n = 0;
        activationFrame = Time.frameCount;
        while (n < held.Count && (!CapActive || activatedThisFrame < MaxActivationsPerFrame))
        {
            var h = held[n];
            if (!spawnGoodStuff.Current.DustPooled(h.quarters))
            {
                if (builtThisFrame >= MaxBuildsPerFrame) break;
                builtThisFrame++;
            }
            Spawn(h.quarters, h.at, h.burst, h.launch);
            n++;
        }
        held.RemoveRange(0, n);
    }
}
