using UnityEngine;

// STAR DUST VARIETY AND THE MAXED-OUT REWARD (docs/dust-levelup.md):
//
//   1  the pieces: 0.25 0.5 0.75 1 2 3 4 5, each its own worth, pool and look; a drop's total is its total
//   2  a drop splits its dust into a mix that holds the economy (the face value, and the wallet, of the old drops) and every
//      value really falls out over many drops
//   3  a caught 2 and 4 pay the level and the wallet by their face value
//   4  the maxed-out level-up: three star dust cards of 5..25 (MaxedReward), only when the squad is truly maxed, no pause spent,
//      25 the rarest, the table in one place
//   5  nothing is allocated rolling a card
public static class StarDustVarietyTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DUSTVARIETY] PASS  " : "[DUSTVARIETY] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static System.Func<float> Seeded(int seed)
    {
        var rng = new System.Random(seed);
        return () => (float)rng.NextDouble();
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Pieces();
            Mixes();
            MaxedCards();
            Maxed();
            Allocations();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            DronePicks.Roll = null;
            DustDrops.Roll = null; DustDrops.BitOverride = null; DustDrops.SpawnOverride = null; DustDrops.PourOverride = null;
        }
        Debug.Log("[DUSTVARIETY] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // What a caught piece pays the wallet, by its worth in quarters (0.25 .. 1 and the 2 and 4 by face; the 3 and the 5 as ever).
    static float Wallet(int quarters)
    {
        if (quarters == 12) return .75f * DustDropTuning.WalletShare;
        if (quarters == 20) return 1f * DustDropTuning.WalletShare;
        return DustDropTuning.OneWallet * quarters * .25f;
    }

    static int[] CountsOf(DustDrops.Cluster c) { return new[] { c.q1, c.q2, c.q3, c.ones, c.twos, c.threes, c.fours, c.fives }; }
    static readonly int[] Worth = { 1, 2, 3, 4, 8, 12, 16, 20 };

    // ---- 1 ----
    static void Pieces()
    {
        bool bits = true, whole = true;
        foreach (int q in new[] { 1, 2, 3, 8, 16 }) bits &= DustDrops.IsBit(q) && DustBitPickup.IsKind(q);
        foreach (int q in new[] { 4, 12, 20 }) whole &= !DustDrops.IsBit(q);
        Check("the code-built pieces are the 0.25, 0.5, 0.75, 2 and 4; the 1, 3 and 5 stay the star prefabs", bits && whole && DustBitPickup.Kinds == 5);
        var keys = new System.Collections.Generic.HashSet<string>();
        foreach (int q in DustBitPickup.Values) keys.Add(DustBitPickup.Key(q));
        Check("every piece has its own pool (" + keys.Count + " keys) and its face value (0.25 .. 4)", keys.Count == DustBitPickup.Kinds && DustBitPickup.Face(8) == 2f && DustBitPickup.Face(16) == 4f);
        var sheetSprites = Resources.LoadAll<Sprite>(DustBitPickup.Sheet);
        bool oneTexture = sheetSprites.Length == DustBitPickup.Kinds, generated = true, distinct = true;
        var names = new System.Collections.Generic.HashSet<string>();
        foreach (int q in DustBitPickup.Values)
        {
            generated &= DustBitPickup.IsGenerated(q) && DustBitPickup.Art(q) != null;
            if (DustBitPickup.Art(q) != null) { distinct &= names.Add(DustBitPickup.Art(q).name); oneTexture &= DustBitPickup.Art(q).texture == sheetSprites[0].texture; }
        }
        Check("the generated art: all five code-built pieces are cut from ONE sheet (" + sheetSprites.Length + " sprites, one texture, point filtered), each its own sprite",
              oneTexture && generated && distinct && sheetSprites[0].texture.filterMode == FilterMode.Point);
        var two = DustBitPickup.Build(8, Vector3.one, null);
        var four = DustBitPickup.Build(16, Vector3.one, null);
        Check("a built 2 and 4 are catchable pickups carrying their worth (8 / 16 quarters), tagged like the other dust",
              two.GetComponent<DustBitPickup>().quarters == 8 && four.GetComponent<DustBitPickup>().quarters == 16 && two.CompareTag("pickUp") && two.GetComponent<Collider2D>().isTrigger && four.GetComponent<Collider2D>().isTrigger &&
              MagnetPull.IsDust(two) && MagnetPull.IsDust(four));
        Object.DestroyImmediate(two); Object.DestroyImmediate(four);
        var all = new DustDrops.Cluster { q1 = 1, q2 = 1, q3 = 1, ones = 1, twos = 1, threes = 1, fours = 1, fives = 1 };
        Check("all eight values add up: 0.25 + 0.5 + 0.75 + 1 + 2 + 3 + 4 + 5 = 16.5 (66 quarters, " + all.Pieces + " pieces)", all.Quarters == 66 && all.Pieces == 8 && all.Points == 16);
    }

    // ---- 2 ----
    static void Mixes()
    {
        const int N = 200000;
        const float OldQuarters = 2.48f, OldWallet = .17025f;   // a piece's mean worth and wallet before the 2 and the 4 (the mix 36 / 28 / 16 / 16.5 / 3.5)
        var roll = Seeded(5);
        var seen = new long[8];
        long pieces = 0, quarters = 0;
        double wallet = 0;
        for (int i = 0; i < N; i++)
        {
            var c = DustDrops.RollEnemy(roll);
            var n = CountsOf(c);
            for (int k = 0; k < 8; k++) { seen[k] += n[k]; wallet += n[k] * Wallet(Worth[k]); }
            pieces += c.Pieces; quarters += c.Quarters;
        }
        float meanQ = quarters / (float)pieces, meanW = (float)(wallet / pieces);
        Check("an ordinary kill's pieces are worth what they were: " + meanQ.ToString("0.000") + " quarters a piece (was " + OldQuarters + "), the wallet " + meanW.ToString("0.0000") + " (was " + OldWallet + ")",
              Mathf.Abs(meanQ - OldQuarters) < OldQuarters * .01f && Mathf.Abs(meanW - OldWallet) < OldWallet * .01f);
        Check("... the same pieces a kill, 11.76 on average, never a 5 off an ordinary kill", Mathf.Abs(pieces / (float)N - 11.76f) < .06f && seen[7] == 0);
        var e = DustDrops.Elite(); var b = DustDrops.Boss(0);
        double eW = 0, bW = 0;
        var en = CountsOf(e); var bn = CountsOf(b);
        for (int k = 0; k < 8; k++) { eW += en[k] * Wallet(Worth[k]); bW += bn[k] * Wallet(Worth[k]); }
        Check("an elite is still worth 30 and pays the wallet 5.4; a boss's first burst 135 and 30.6 (" + e.Pieces + " and " + b.Pieces + " pieces)",
              e.Quarters == 120 && b.Quarters == 540 && Mathf.Abs((float)eW - 5.4f) < .01f && Mathf.Abs((float)bW - 30.6f) < .01f);
        // every value falls out, over many drops: an ordinary kill, an elite, a boss
        var found = new bool[8];
        for (int k = 0; k < 8; k++) found[k] = seen[k] > 0 || en[k] > 0 || bn[k] > 0;
        bool every = true;
        for (int k = 0; k < 8; k++) every &= found[k];
        Check("all of 0.25, 0.5, 0.75, 1, 2, 3, 4 and 5 fall out over the drops (" + string.Join(" / ", System.Array.ConvertAll(seen, s => s.ToString())) + " from " + N + " kills)", every);
        bool twosFour = seen[4] > N * .3f && seen[6] > N * .03f;
        Check("... the 2 on about one kill in two and the 4 on about one in twenty (" + (seen[4] / (float)N).ToString("0.00") + " and " + (seen[6] / (float)N).ToString("0.000") + " a kill)", twosFour);
        // the pieces of a drop land by value: the placed worths equal the cluster's
        long placedQ = 0; int placed = 0;
        DustDrops.Roll = Seeded(6);
        DustDrops.BitOverride = (q, at, l) => { placedQ += q; placed++; };
        DustDrops.SpawnOverride = (s, at) => { placedQ += DustTally.QuartersOf(s); placed++; };
        var b2 = DustDrops.Boss(2);
        DustDrops.Drop(b2, Vector3.zero, DustPour.Body.Boss);
        Check("a dropped boss burst places every piece at its worth: " + placed + " pieces, " + placedQ + " quarters = the cluster's " + b2.Quarters, placed == b2.Pieces && placedQ == b2.Quarters);
        DustDrops.BitOverride = null; DustDrops.SpawnOverride = null;
    }

    // ---- 4 (the table) ----
    static void MaxedCards()
    {
        int weight = 0, expectMin = MaxedReward.MinDust;
        bool contiguous = true;
        foreach (var t in MaxedReward.Tiers) { weight += t.weight; contiguous &= t.min == expectMin; expectMin = t.max + 1; }
        Check("the reward table is ONE table: " + MaxedReward.Tiers.Length + " tiers cover 5..25 with no gap (weights sum to " + weight + ")", contiguous && expectMin == MaxedReward.MaxDust + 1 && weight == MaxedReward.TotalWeight && weight == 1000);
        var roll = Seeded(7);
        const int N = 300000;
        var count = new int[MaxedReward.MaxDust + 1];
        int below = 0, above = 0;
        for (int i = 0; i < N; i++)
        {
            int d = MaxedReward.RollDust(roll);
            if (d < MaxedReward.MinDust || d > MaxedReward.MaxDust) { below++; continue; }
            count[d]++;
        }
        bool each = below == 0;
        for (int d = MaxedReward.MinDust; d <= MaxedReward.MaxDust; d++) each &= count[d] > 0;
        Check("a card is always 5..25 and every amount from 5 to 25 comes up (" + N + " rolls)", each);
        float p25 = count[25] / (float)N;
        bool rarest = true;
        for (int d = MaxedReward.MinDust; d < MaxedReward.MaxDust; d++) rarest &= count[25] < count[d];
        Check("25 is the rarest amount: " + (p25 * 100f).ToString("0.00") + "% a card (table 1.2%), less often than every other amount", rarest && Mathf.Abs(p25 - .012f) < .003f);
        int common = 0, uncommon = 0, rare = 0;
        for (int d = 5; d <= 10; d++) common += count[d];
        for (int d = 11; d <= 20; d++) uncommon += count[d];
        for (int d = 21; d <= 24; d++) rare += count[d];
        Check("weighted toward the low amounts: 5-10 " + (common * 100f / N).ToString("0") + "%, 11-20 " + (uncommon * 100f / N).ToString("0") + "%, 21-24 " + (rare * 100f / N).ToString("0.0") + "% (table 60 / 32 / 6.8)",
              Mathf.Abs(common / (float)N - .60f) < .01f && Mathf.Abs(uncommon / (float)N - .32f) < .01f && Mathf.Abs(rare / (float)N - .068f) < .006f);
        var card = MaxedReward.Card(25);
        Check("a card's rarity is its tier's: 7 common, 15 uncommon (rare), 22 rare (epic), 25 very rare (legendary)",
              MaxedReward.Card(7).rarity == PickRarity.Common && MaxedReward.Card(15).rarity == PickRarity.Rare && MaxedReward.Card(22).rarity == PickRarity.Epic && card.rarity == PickRarity.Legendary && card.kind == PickKind.Dust && card.dust == 25f);
        var three = MaxedReward.Deal(Seeded(8));
        bool in3 = three.Length == 3;
        foreach (var c in three) in3 &= c.kind == PickKind.Dust && c.dust >= 5f && c.dust <= 25f;
        Check("a deal is three star dust cards within 5..25", in3);
    }

    // ---- 4 (the squad) ----
    static void Setup()
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        PlayerPrefs.SetString("HasDoneTut", "true");
        ShotAtoms.BeginRun(3);
        ShotAtoms.OverchargeEvery = 0;
        DroneSquad.CollectCore(DroneMode.Straight);
        DroneBuild.Sync();
        DronePicks.BeginRun();
    }

    static void MaxOut()
    {
        int max = DroneTypes.MaxLevel;
        DroneBuild.SetType(1, DroneType.Hunter, max);
        DroneBuild.SetType(2, DroneType.Sweeper, max);
        DroneBuild.SetType(0, DroneType.Gunner, max);
        var fill = new[] { DroneType.MissilePod, DroneType.Sentry, DroneType.Lance, DroneType.Burn, DroneType.Corona, DroneType.TeslaCoil };
        int f = 0;
        while (DroneBuild.CanRecruit && f < fill.Length) { DroneBuild.Recruit(); DroneBuild.SetType(DroneBuild.OpenSlot(), fill[f++], max); }
        // every socket full with a module at the max level (the five that no evolution needs: nothing is left waiting to be made)
        var mods = new[] { DroneType.Plating, DroneType.Afterburner, DroneType.PhaseCoil, DroneType.PauseCell, DroneType.Tractor };
        int m = 0;
        for (int s = 0; s < DroneSquad.Slots; s++)
            for (int k = 0; k < DroneBuild.Sockets; k++) DroneBuild.AddModule(s, mods[m++ % mods.Length], max);
    }

    static void Maxed()
    {
        Setup();
        Check("a fresh squad is not maxed out: it has room and levels to raise", !DronePickDeck.SquadMaxed);
        MaxOut();
        Check("every drone and module at DroneTypes.MaxLevel (" + DroneTypes.MaxLevel + "), no room, no recruit: the squad is maxed out", DronePickDeck.SquadMaxed);
        // not maxed: one drone a level short
        var shortModule = DroneBuild.ModuleAt(0, 0);
        DroneBuild.SetModuleLevel(0, shortModule, DroneTypes.MaxLevel - 1);
        Check("one module a level short and it is not maxed out", !DronePickDeck.SquadMaxed);
        DronePicks.BeginRun();
        DronePicks.Roll = Seeded(21);
        DronePicks.Queue(PickSource.LevelUp);
        DronePicks.OpenNext();
        bool notDust = !DronePicks.IsDustPick && DronePicks.Cards != null;
        bool upgrade = false;
        foreach (var c in DronePicks.Cards) upgrade |= c.kind != PickKind.Dust;
        Check("... so its level-up is an ordinary pick with the upgrade on it, not the dust hand", notDust && upgrade);
        DronePicks.Choose(0);
        DroneBuild.SetModuleLevel(0, shortModule, DroneTypes.MaxLevel);

        // maxed: the level-up deals three dust cards
        Check("the same squad back at the top is maxed out again", DronePickDeck.SquadMaxed);
        DronePicks.BeginRun();
        DronePicks.Roll = Seeded(22);
        score.paysRealDust = false; score.tutorialCurrency = 100f;   // (funded well above any reroll's cost: only the maxed-out guard can refuse it)
        score.pauseCounter = 3;
        DronePicks.Queue(PickSource.LevelUp);
        bool opened = DronePicks.OpenNext();
        bool threeCards = DronePicks.Cards != null && DronePicks.Cards.Length == 3 && DronePicks.IsDustPick;
        bool inRange = true;
        foreach (var c in DronePicks.Cards) inRange &= c.kind == PickKind.Dust && c.dust >= 5f && c.dust <= 25f;
        Check("a maxed-out level-up opens THREE star dust cards, each 5..25 (" + (opened && threeCards ? DronePicks.Cards[0].dust + " / " + DronePicks.Cards[1].dust + " / " + DronePicks.Cards[2].dust : "none") + ")", opened && threeCards && inRange);
        bool raritiesMatch = DronePicks.Rarities != null && DronePicks.Rarities.Length == 3;
        for (int i = 0; raritiesMatch && i < 3; i++) raritiesMatch &= DronePicks.Rarities[i] == DronePicks.Cards[i].rarity;
        Check("... their plates carry the tier's rarity, and the world holds frozen as on any pick", raritiesMatch && DronePicks.HoldsWorld);
        var dealt = new[] { DronePicks.Cards[0].dust, DronePicks.Cards[1].dust, DronePicks.Cards[2].dust };
        bool afforded = DronePicks.RerollHasPause && DronePicks.RerollHasDust;
        bool refused = !DronePicks.CanReroll && !DronePicks.Reroll();
        Check("... no reroll even with the pause and the dust to pay for it: the cards and the balances stay as they were", afforded && refused &&
              score.pauseCounter == 3 && Mathf.Approximately(score.tutorialCurrency, 100f) && DronePicks.Cards[0].dust == dealt[0] && DronePicks.Cards[1].dust == dealt[1] && DronePicks.Cards[2].dust == dealt[2]);
        float want = DronePicks.Cards[1].dust;
        int pausesBefore = score.pauseCounter;
        var result = DronePicks.Choose(1);
        Check("taking one banks its dust in the run's take-home (" + want + ") and spends no pause (" + pausesBefore + " -> " + score.pauseCounter + ")",
              result.ok && Mathf.Approximately(score.tutorialCurrency, 100f + want) && score.pauseCounter == pausesBefore && !DronePicks.IsOpen);
        Check("... and only one card is taken", DronePicks.Taken == 1);
        // a real wallet: the run's dust is the ledger's
        string src = System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Progression/DronePickDeck.cs");
        Check("the dust is paid through score.AwardStarDust (the run's take-home, the booster and Season 3 rules as for any run dust)", src.Contains("score.AwardStarDust(card.dust);"));
        // an ordinary pick that runs out of upgrades keeps its rarity's amount (a reroll never changes a card's rarity)
        bool rarityKept = true;
        foreach (var rr in new[] { PickRarity.Common, PickRarity.Rare, PickRarity.Epic })
        {
            var rc = MaxedReward.RollCardOfRarity(rr, Seeded(30 + (int)rr));
            rarityKept &= rc.rarity == rr && MaxedReward.TierOf((int)rc.dust) >= 0 && MaxedReward.Tiers[MaxedReward.TierOf((int)rc.dust)].rarity == rr;
        }
        Check("a card of a given rarity pays that rarity's tier (Common 5-10, Rare 11-20, Epic 21-24)", rarityKept);
        // a chest or vault pick of a maxed squad is not the dust hand
        DronePicks.BeginRun();
        DronePicks.Queue(PickSource.EliteChest);
        DronePicks.OpenNext();
        Check("a maxed squad's elite chest pick is not the three-dust hand (only the level-up is)", !DronePicks.IsDustPick);
    }

    // ---- 5 ----
    static void Allocations()
    {
        var roll = Seeded(9);
        long control;
        if (!TestHarness.AllocMeterWorks(out control)) { Check("the allocation meter sees allocations", false); return; }
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 100; i++) MaxedReward.RollDust(roll); });
        Check("rolling a card's dust allocates nothing (" + bytes + " B for 100)", bytes == 0);
        var mixRoll = Seeded(10);
        DustDrops.Cluster last = default(DustDrops.Cluster);
        long bytes2 = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 100; i++) last = DustDrops.RollEnemy(mixRoll); });
        Check("splitting a kill's dust into pieces allocates nothing (" + bytes2 + " B for 100 kills)", bytes2 == 0 && last.Pieces > 0);
    }
}
