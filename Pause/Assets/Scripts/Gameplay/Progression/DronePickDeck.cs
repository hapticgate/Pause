using System.Collections.Generic;
using UnityEngine;

// THE PICK: three cards, the player takes exactly one (docs/dust-levelup.md). Rarity sets the size of that one pick:
//
//   COMMON      +1 level, or a new type at L1
//   RARE        +2 levels, or a new type at L2; RECRUIT (a new drone) appears from Rare up
//   EPIC        +3 levels, or a new type at L3; a ready fusion (both parts at the max level, L7) is ALWAYS one of the cards
//   LEGENDARY   a MASTERY (one past the max) for a type at L7; with nothing at L7, a jump straight to L7
//               (both parts held, any level)
//
// RARITY IS PURELY RANDOM: each card rolls its own, from the odds of where the pick came from, and nothing in the run
// raises it (no ripening, no streaks, no luck meter):
//
//                      COMMON  RARE   EPIC  LEGENDARY
//   level-up (Enemy)     72    23.5     4      0.5
//   elite chest (Elite)   0    70      27      3        + at least one of the three is Epic or better
//   boss vault (Boss)     0     0      90     10
//
// ONE DRONE TYPE PER SLOT, A FULL SQUAD ONLY LEVELS UP: a new DRONE card (a form) needs an empty or open slot (DroneBuild.HasRoom) and a
// type the squad does not hold; with no room every drone card is a level-up for a drone already flying (or Recruit, or a
// fusion). While there is room, at least one of the three cards is new. MODULES are not drones (they have sockets: DroneBuild.Sockets a
// drone): a NEW module card goes to a RANDOM flying drone with a free socket (DroneBuild.ModuleTarget: fewest modules first) and is
// dealt only while one can take it; a module LEVEL-UP card levels the lowest copy (DroneBuild.ModuleLevelTarget) and names the drone.
// Everything at the max level and no room: the cards pay star dust, and a Legendary offers a Mastery.
public enum PickRarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3 }
public enum PickSource { LevelUp = 0, EliteChest = 1, BossVault = 2 }
// Combo = an EVOLUTION (a drone at L7 + its module); Fusion = two E3 evolutions open a slot for a Legendary; Mastery is retired (never dealt)
public enum PickKind { NewType, LevelUp, Recruit, Combo, Mastery, Dust, Fusion }

public struct PickCard
{
    public PickRarity rarity;
    public PickKind kind;
    public DroneType type;        // the type gained or levelled (Combo: the fusion)
    public int slot;              // the drone it lands on (-1: Recruit, Dust; a NEW module: the drone is drawn when it is taken)
    public int from, to;          // levels (NewType: from 0)
    public DroneType partA, partB;   // Combo: the two drones that merge
    public int otherSlot;            // Combo: the drone freed back to an open Gunner
    public float dust;               // Dust: the payout

    public bool Banishable { get { return kind == PickKind.NewType; } }
}

public static class DronePickDeck
{
    public const int Cards = 3;

    // Percent, by source then rarity.
    public static readonly float[][] Odds =
    {
        new[] { 72f, 23.5f, 4f, .5f },
        new[] { 0f, 55f, 38f, 7f },
        new[] { 0f, 0f, 80f, 20f },
    };
    // The same table in a RARE FINDS run.
    public static readonly float[][] FindsOdds = { BoostMath.Better(Odds[0]), BoostMath.Better(Odds[1]), BoostMath.Better(Odds[2]) };
    // Levels a level-up card adds / the level a new type starts at.
    public static readonly int[] Step = { 1, 2, 3, DroneTypes.MaxLevel };   // (a Legendary jumps straight to the max level)
    // (A maxed squad's star dust cards: MaxedReward.)

    // THE ELITE CHEST: how often a killed elite drops one (EliteChestPickup), and its promise.
    public const float EliteChestChance = .17f;
    public const PickRarity ChestGuarantee = PickRarity.Epic;
    // THE BOSS VAULT: how many picks it holds (70 / 25 / 5 %), one after another.
    public static readonly int[] VaultPicks = { 2, 4, 5 };   // boxes give MORE picks (roster v3) and lean rare
    public static readonly float[] VaultOdds = { 70f, 25f, 5f };

    public static PickRarity RollRarity(PickSource source, float roll01)
    {
        var odds = Boosters.RunFindsActive ? FindsOdds[(int)source] : Odds[(int)source];
        float at = Mathf.Clamp01(roll01) * 100f, sum = 0f;
        for (int r = 0; r < odds.Length; r++)
        {
            sum += odds[r];
            if (at < sum) return (PickRarity)r;
        }
        return PickRarity.Legendary;
    }

    public static int RollVaultPicks(float roll01)
    {
        float at = Mathf.Clamp01(roll01) * 100f, sum = 0f;
        for (int i = 0; i < VaultOdds.Length; i++) { sum += VaultOdds[i]; if (at < sum) return VaultPicks[i]; }
        return VaultPicks[VaultPicks.Length - 1];
    }

    public static bool RollEliteChest(float roll01) { return roll01 < EliteChestChance; }

    // The three rarities of a pick from `source` (each its own roll); the chest's guarantee lifts one card to Epic when
    // none rolled Epic or better (which one: a roll).
    public static PickRarity[] RollRarities(PickSource source, System.Func<float> roll)
    {
        var r = new PickRarity[Cards];
        bool met = false;
        for (int i = 0; i < Cards; i++) { r[i] = RollRarity(source, roll()); met |= r[i] >= ChestGuarantee; }
        if (source == PickSource.EliteChest && !met) r[Mathf.Min(Cards - 1, Mathf.FloorToInt(roll() * Cards))] = ChestGuarantee;
        return r;
    }

    // Deals the pick for the squad as it is now.
    public static PickCard[] Deal(PickSource source, System.Func<float> roll)
    {
        return Fill(RollRarities(source, roll), roll, source == PickSource.EliteChest || source == PickSource.BossVault);
    }

    // THE SQUAD IS MAXED OUT: nothing left to raise -- every armed drone and module is at DroneTypes.MaxLevel, no open slot a new
    // type could take, no room for a recruit, and no evolution or fusion waiting to be made (ReadyCard: with one waiting the level-up
    // still deals cards, and it is one of them). A level-up then deals three star dust cards (MaxedReward) instead of upgrades.
    public static bool SquadMaxed
    {
        get
        {
            DroneBuild.Sync();
            PickCard waiting;
            if (ReadyCard(out waiting)) return false;
            for (int s = 0; s < DroneSquad.Slots; s++)
                if (DroneBuild.IsTyped(s) && DroneBuild.LevelOf(s) < DroneTypes.MaxOf(DroneBuild.TypeOf(s))) return false;
            if (DroneBuild.CanRecruit) return false;
            int room = DroneBuild.OpenSlot();
            foreach (var t in DroneTypes.DealPool)
            {
                if (DroneBuild.IsBanished(t)) continue;
                if (DroneTypes.IsModule(t))
                {
                    if (DroneBuild.CanLevelModule(t)) return false;
                    if (DroneBuild.CanPlaceModule(t) && DroneWave2.CanDeal(t, -1)) return false;
                    continue;
                }
                if (room < 0 || DroneBuild.Owns(t)) continue;
                if (!DroneWave2.CanDeal(t, room)) continue;
                return false;
            }
            return true;
        }
    }

    // The three cards of a maxed-out level-up: star dust, 5..25 each (MaxedReward).
    public static PickCard[] DealMaxed(System.Func<float> roll) { return MaxedReward.Deal(roll); }

    // The cards for these rarities (a reroll keeps the rarities and deals again).
    public static PickCard[] Fill(PickRarity[] rarities, System.Func<float> roll, bool boxed = false)
    {
        DroneBuild.Sync();
        var cards = new PickCard[rarities.Length];
        var used = new List<DroneType>();
        bool recruitUsed = false, newDealt = false;
        // the Epic and Legendary cards first: a ready fusion is promised on one of them, before a lesser card can take a part
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < cards.Length; i++)
            {
                if ((rarities[i] >= PickRarity.Epic) != (pass == 0)) continue;
                cards[i] = One(rarities[i], roll, used, ref recruitUsed, false);
                newDealt |= cards[i].kind == PickKind.NewType;
            }
        // room in the squad: at least one card is a new type (the weakest card gives way)
        if (!newDealt && DroneBuild.HasRoom)
        {
            int swap = 0;
            for (int i = 1; i < cards.Length; i++) if (cards[i].rarity < cards[swap].rarity || cards[swap].kind == PickKind.Combo) swap = i;
            if (cards[swap].kind != PickKind.Combo)
            {
                used.Remove(cards[swap].type);
                if (cards[swap].kind == PickKind.Recruit) recruitUsed = false;
                var fresh = One(cards[swap].rarity, roll, used, ref recruitUsed, true);
                if (fresh.kind == PickKind.NewType) cards[swap] = fresh;
            }
        }
        // NOTHING ELSE TO OFFER (every card came out as star dust) while an evolution or a fusion is ready: it is the first card. Without
        // this a squad with everything else at the top could only ever roll it on an Epic / Legendary card, and never once it was the
        // last thing left (SquadMaxed dealt dust for good).
        {
            bool allDust = cards.Length > 0;
            for (int i = 0; i < cards.Length; i++) allDust &= cards[i].kind == PickKind.Dust;
            PickCard waiting;
            if (allDust && ReadyCard(out waiting)) cards[0] = waiting;
        }
        // A BOX also holds a READY FUSION (two E3 evolutions) so it is never left waiting for a Legendary roll
        if (boxed)
            foreach (var f in DroneTypes.Fusions)
            {
                if (!DroneBuild.CanFuseLegendary(f) || used.Contains(f.type)) continue;
                bool dealt = false;
                for (int i = 0; i < cards.Length; i++) dealt |= cards[i].kind == PickKind.Fusion;
                if (dealt) break;
                int weak = 0;
                for (int i = 1; i < cards.Length; i++) if (cards[i].rarity < cards[weak].rarity) weak = i;
                if (cards[weak].kind == PickKind.Combo) break;
                cards[weak] = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Fusion, type = f.type, slot = -1, otherSlot = -1, partA = f.a, partB = f.b, from = 0, to = 1 };
                used.Add(f.type);
                break;
            }
        // A BOX (elite chest, boss vault) always holds a level for an evolution that is not at E3 yet (the drops that level evolutions)
        if (boxed)
        {
            bool has = false;
            for (int i = 0; i < cards.Length; i++) has |= cards[i].kind == PickKind.LevelUp && DroneTypes.IsEvolution(cards[i].type);
            if (!has)
                for (int s = 0; s < DroneSquad.Slots && !has; s++)
                {
                    var t = DroneBuild.TypeOf(s);
                    // (an evolution first; a fusion that is not at F3 yet when there is none)
                    if (!DroneBuild.IsTyped(s) || !DroneTypes.IsCombo(t) || DroneBuild.LevelOf(s) >= DroneTypes.MaxOf(t) || used.Contains(t)) continue;
                    if (DroneTypes.IsFusion(t) && EvolutionToLevel(used)) continue;
                    int swap = 0;
                    for (int i = 1; i < cards.Length; i++) if (cards[i].rarity < cards[swap].rarity) swap = i;
                    if (cards[swap].kind == PickKind.Combo || cards[swap].kind == PickKind.Fusion) continue;
                    cards[swap] = new PickCard { rarity = DroneTypes.RarityOf(t), kind = PickKind.LevelUp, type = t, slot = s, from = DroneBuild.LevelOf(s), to = DroneBuild.LevelOf(s) + 1 };
                    has = true;
                }
        }
        return cards;
    }

    // One replacement card of `rarity` that repeats none of `others` (a banished card's place).
    public static PickCard Redraw(PickRarity rarity, PickCard[] others, int skip, System.Func<float> roll)
    {
        DroneBuild.Sync();
        var used = new List<DroneType>();
        bool recruitUsed = false;
        for (int i = 0; i < others.Length; i++)
        {
            if (i == skip) continue;
            if (others[i].kind == PickKind.Recruit) recruitUsed = true;
            else if (others[i].kind != PickKind.Dust) used.Add(others[i].type);
        }
        return One(rarity, roll, used, ref recruitUsed, false);
    }

    static readonly List<PickCard> options = new List<PickCard>(32);

    // ONE CARD. Every item has a FIXED rarity (RosterV3Data) and every card is exactly +1 level (or a new item at L1, or an evolution's
    // next E-level): the rolled rarity picks which items can be offered. A ready FUSION is promised on a Legendary roll, a ready
    // EVOLUTION on an Epic or better one. With nothing of that rarity the nearest rarity below (then above) is used.
    static PickCard One(PickRarity rarity, System.Func<float> roll, List<DroneType> used, ref bool recruitUsed, bool newOnly, bool anyRarity = false, bool ownedOnly = false)
    {
        if (!newOnly && rarity == PickRarity.Legendary)
            foreach (var f in DroneTypes.Fusions)
            {
                if (used.Contains(f.type) || !DroneBuild.CanFuseLegendary(f)) continue;
                used.Add(f.type);
                return new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Fusion, type = f.type, slot = -1, otherSlot = -1, partA = f.a, partB = f.b, from = 0, to = 1 };
            }
        if (!newOnly && rarity >= PickRarity.Epic)
            foreach (var c in DroneTypes.Evolutions)
            {
                if (used.Contains(c.type) || used.Contains(c.a) || !DroneBuild.CanFuse(c, false)) continue;
                used.Add(c.type); used.Add(c.a);
                return new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = c.type, slot = DroneBuild.SlotOf(c.a), otherSlot = -1,
                                      partA = c.a, partB = c.b, from = 0, to = 1 };
            }

        options.Clear();
        if (!newOnly)
        {
            for (int s = 0; s < DroneSquad.Slots; s++)
                if (Levelable(s, used) && DroneBuild.LevelOf(s) < DroneTypes.MaxOf(DroneBuild.TypeOf(s)))
                {
                    var t = DroneBuild.TypeOf(s);
                    options.Add(new PickCard { rarity = DroneTypes.RarityOf(t), kind = PickKind.LevelUp, type = t, slot = s, from = DroneBuild.LevelOf(s), to = DroneBuild.LevelOf(s) + 1 });
                }
            // a module that a flying or knocked-out drone holds below the max: the copy it levels is drawn once the card is picked (below)
            foreach (var t in DroneTypes.DealPool)
                if (DroneTypes.IsModule(t) && !used.Contains(t) && DroneBuild.CanLevelModule(t))
                    options.Add(new PickCard { rarity = DroneTypes.RarityOf(t), kind = PickKind.LevelUp, type = t, slot = -1, from = 0, to = 1 });
            if (!recruitUsed && DroneBuild.CanRecruit)
                options.Add(new PickCard { rarity = PickRarity.Rare, kind = PickKind.Recruit, type = DroneType.Gunner, slot = -1, from = 0, to = 1 });
        }
        // a new item: only with room, only one the squad does not hold (`ownedOnly`: a chest, which never brings one)
        int room = DroneBuild.OpenSlot();
        foreach (var t in DroneTypes.DealPool)
        {
            if (ownedOnly) break;
            if (used.Contains(t) || DroneBuild.IsBanished(t)) continue;
            if (DroneTypes.IsModule(t))
            {
                // a module: only while a flying drone has a free socket for it (and, for the ones that work on the squad's bullets, a gun flies)
                if (!DroneBuild.CanPlaceModule(t) || !DroneWave2.CanDeal(t, -1)) continue;
                options.Add(new PickCard { rarity = DroneTypes.RarityOf(t), kind = PickKind.NewType, type = t, slot = -1, from = 0, to = 1 });
                continue;
            }
            if (room < 0 || DroneBuild.Owns(t)) continue;
            if (!DroneWave2.CanDeal(t, room)) continue;   // (a gun-bound form only while the squad keeps a gun)
            options.Add(new PickCard { rarity = DroneTypes.RarityOf(t), kind = PickKind.NewType, type = t, slot = room, from = 0, to = 1 });
        }

        if (options.Count == 0)
            return MaxedReward.RollCardOfRarity(rarity, roll);
        var pick = !anyRarity ? Choose(rarity, roll) : Boosters.RunFindsActive ? ChooseRarer(roll())
                 : options[Mathf.Min(options.Count - 1, Mathf.FloorToInt(Mathf.Clamp01(roll()) * options.Count))];
        if (pick.kind == PickKind.Recruit) recruitUsed = true; else used.Add(pick.type);
        // a module level-up names its drone now: the lowest copy (a tie is random)
        if (pick.kind == PickKind.LevelUp && DroneTypes.IsModule(pick.type))
        {
            pick.slot = DroneBuild.ModuleLevelTarget(pick.type, roll);
            pick.from = DroneBuild.ModuleLevelOn(pick.slot, pick.type);
            pick.to = pick.from + 1;
        }
        return pick;
    }

    // RARE FINDS on a box's gift (otherwise any usable item, all alike): the items of each rarity above the lowest on offer
    // weigh 1.5x together, the lowest rarity gives up the difference. One roll, as without the boost.
    static readonly float[] rarityCount = new float[4], rarityShare = new float[4];
    static PickCard ChooseRarer(float roll01)
    {
        for (int r = 0; r < 4; r++) rarityCount[r] = 0f;
        for (int i = 0; i < options.Count; i++) rarityCount[(int)options[i].rarity]++;
        BoostMath.Better(rarityCount, rarityShare);
        float at = Mathf.Clamp01(roll01) * options.Count, sum = 0f;
        int last = 0;
        for (int i = 0; i < options.Count; i++)
        {
            int r = (int)options[i].rarity;
            float w = rarityShare[r] / rarityCount[r];
            if (w <= 0f) continue;
            last = i;
            sum += w;
            if (at < sum) return options[i];
        }
        return options[last];
    }

    // a random option of the rolled rarity; none: the nearest rarity below, then above
    static PickCard Choose(PickRarity want, System.Func<float> roll)
    {
        for (int d = 0; d < 4; d++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (d == 0 && sign == 1) continue;
                int r = (int)want + sign * d;
                if (r < 0 || r > 3) continue;
                int n = 0;
                for (int i = 0; i < options.Count; i++) if ((int)options[i].rarity == r) n++;
                if (n == 0) continue;
                int at = Mathf.Min(n - 1, Mathf.FloorToInt(Mathf.Clamp01(roll()) * n));
                for (int i = 0; i < options.Count; i++)
                    if ((int)options[i].rarity == r && at-- == 0) return options[i];
            }
        return options[0];
    }

    static bool EvolutionToLevel(List<DroneType> used)
    {
        for (int s = 0; s < DroneSquad.Slots; s++)
        {
            var t = DroneBuild.TypeOf(s);
            if (DroneBuild.IsTyped(s) && DroneTypes.IsEvolution(t) && DroneBuild.LevelOf(s) < DroneTypes.EvoMaxLevel && !used.Contains(t)) return true;
        }
        return false;
    }

    static bool Levelable(int slot, List<DroneType> used)
    {
        var t = DroneBuild.TypeOf(slot);
        return DroneBuild.IsTyped(slot) && !used.Contains(t);   // (a fusion levels too: F1..F3)
    }

    public struct Result
    {
        public bool ok;
        public int slot;          // the drone that changed (-1: none)
        public int otherSlot;     // a fusion's freed drone
        public bool overcharged;  // LIMIT BREAK: this pick also gave +1 level to the lowest drone
        public int bonusSlot, bonusLevel;
        public DroneType bonusType;   // what the overcharge levelled (a drone's type or a module)
    }

    // The player took `card`.
    public static Result Apply(PickCard card, bool counts = true)
    {
        var r = new Result { slot = -1, otherSlot = -1, bonusSlot = -1 };
        switch (card.kind)
        {
            case PickKind.NewType:
                if (DroneTypes.IsModule(card.type))
                {
                    // THE RANDOM DRONE: a module goes to a flying drone with a free socket, fewest modules first (a tie: random)
                    int target = card.slot >= 0 && DroneBuild.CanHold(card.slot, card.type) ? card.slot : DroneBuild.ModuleTarget(card.type);
                    r.ok = target >= 0 && DroneBuild.AddModule(target, card.type, card.to); r.slot = r.ok ? target : -1;
                    break;
                }
                r.ok = DroneBuild.SetType(card.slot, card.type, card.to); r.slot = card.slot; break;
            case PickKind.LevelUp:
            case PickKind.Mastery:
                if (DroneTypes.IsModule(card.type))
                {
                    int copy = card.slot >= 0 && DroneBuild.ModuleLevelOn(card.slot, card.type) > 0 && DroneBuild.ModuleLevelOn(card.slot, card.type) < DroneTypes.MaxLevel ? card.slot : DroneBuild.ModuleLevelTarget(card.type);
                    r.ok = copy >= 0 && DroneBuild.SetModuleLevel(copy, card.type, DroneBuild.ModuleLevelOn(copy, card.type) + 1); r.slot = r.ok ? copy : -1;
                    break;
                }
                r.ok = DroneBuild.SetLevel(card.slot, card.to); r.slot = card.slot; break;
            case PickKind.Recruit: r.slot = DroneBuild.Recruit(); r.ok = r.slot >= 0; break;
            case PickKind.Combo:
                foreach (var c in DroneTypes.Evolutions)
                    if (c.type == card.type) { r.ok = DroneBuild.Fuse(c, out r.slot, out r.otherSlot); break; }
                break;
            case PickKind.Fusion:
                foreach (var c in DroneTypes.Fusions)
                    if (c.type == card.type) { r.ok = DroneBuild.FuseLegendary(c, out r.slot, out r.otherSlot); break; }
                break;
            case PickKind.Dust:
                score.AwardStarDust(card.dust);
                r.ok = true;
                break;
        }
        if (!r.ok || !counts) return r;   // (counts false: a run's free start pick, no pick counted, no overcharge)
        DroneBuild.NotePick();
        // LIMIT BREAK overcharge (ShipLimitBreak): every OverchargeEvery-th pick also lifts the lowest drone one level
        int every = ShotAtoms.OverchargeEvery;
        if (every > 0 && card.kind != PickKind.Dust && DroneBuild.Picks % every == 0)
        {
            // the lowest drone or module copy (a drone first on a tie), one level up
            int low = -1, lowModule = -1, lowLevel = int.MaxValue;
            DroneType lowType = DroneType.None;
            for (int s = 0; s < DroneSquad.Slots; s++)
            {
                if (DroneBuild.IsTyped(s) && DroneTypes.IsDroneOrModule(DroneBuild.TypeOf(s)) && DroneBuild.LevelOf(s) < DroneTypes.MaxLevel && DroneBuild.LevelOf(s) < lowLevel)
                { low = s; lowModule = -1; lowType = DroneBuild.TypeOf(s); lowLevel = DroneBuild.LevelOf(s); }
                for (int k = 0; k < DroneBuild.Sockets; k++)
                {
                    int ml = DroneBuild.ModuleLevelAt(s, k);
                    if (ml > 0 && ml < DroneTypes.MaxLevel && ml < lowLevel) { low = s; lowModule = k; lowType = DroneBuild.ModuleAt(s, k); lowLevel = ml; }
                }
            }
            bool lifted = low >= 0 && (lowModule >= 0 ? DroneBuild.SetModuleLevel(low, lowType, lowLevel + 1) : DroneBuild.SetLevel(low, lowLevel + 1));
            if (lifted)
            {
                r.overcharged = true; r.bonusSlot = low; r.bonusLevel = lowLevel + 1; r.bonusType = lowType;
            }
        }
        return r;
    }

    // ---- a loot box's gifts (BoxGifts) ----
    // A CHEST GIVES ONLY UPGRADES (user): +1 level for a drone, evolution, fusion or module the squad ALREADY HAS and can still raise.
    // Never a new drone, a new module or a recruit (those come from level-ups). `given`: what this box has raised already, so its
    // items are spread over different things; with everything raised once it starts over. Nothing left to raise: star dust.
    public static PickCard GiftUpgrade(System.Func<float> roll, List<DroneType> given = null)
    {
        DroneBuild.Sync();
        var used = given ?? new List<DroneType>();
        if (used.Count > 0 && !CanRaise(used)) used.Clear();
        bool recruitUsed = true;
        var gift = One(PickRarity.Common, roll, used, ref recruitUsed, false, true, true);   // (a gift is any item the squad can raise: its rarity is not rolled)
        // nothing left to raise: the box pays the full weighted 5..25 card (MaxedReward), not the Common one
        return gift.kind == PickKind.Dust ? MaxedReward.RollCard(roll) : gift;
    }

    // Is there a level a chest could still hand out, outside the types in `but`?
    static bool CanRaise(List<DroneType> but)
    {
        for (int s = 0; s < DroneSquad.Slots; s++)
            if (Levelable(s, but) && DroneBuild.LevelOf(s) < DroneTypes.MaxOf(DroneBuild.TypeOf(s))) return true;
        foreach (var t in DroneTypes.DealPool)
            if (DroneTypes.IsModule(t) && !but.Contains(t) && DroneBuild.CanLevelModule(t)) return true;
        return false;
    }

    // A FUSION that can be made now (two E3 evolutions of a kept pair, a slot left for it), as its card. False: none.
    public static bool ReadyFusion(out PickCard card)
    {
        DroneBuild.Sync();
        foreach (var f in DroneTypes.Fusions)
        {
            if (!DroneBuild.CanFuseLegendary(f)) continue;
            card = new PickCard { rarity = PickRarity.Legendary, kind = PickKind.Fusion, type = f.type, slot = -1, otherSlot = -1, partA = f.a, partB = f.b, from = 0, to = 1 };
            return true;
        }
        card = default(PickCard);
        return false;
    }

    // What is waiting to be made: a ready fusion first, else the first ready evolution. False: nothing.
    public static bool ReadyCard(out PickCard card)
    {
        if (ReadyFusion(out card)) return true;
        ulong ready = ReadyEvolutions();
        if (ready == 0UL) return false;
        int bit = 0;
        while ((ready & (1UL << bit)) == 0UL) bit++;
        card = EvolutionCard(bit);
        return true;
    }

    // The fusions that are ready to merge now (a bit per DroneTypes.ActiveCombos entry).
    public static ulong ReadyEvolutions()
    {
        DroneBuild.Sync();
        ulong mask = 0;
        var combos = DroneTypes.ActiveCombos;
        for (int i = 0; i < combos.Length && i < 64; i++) if (DroneBuild.CanFuse(combos[i], false)) mask |= 1UL << i;
        return mask;
    }

    // The fusion `index` of DroneTypes.ActiveCombos as the card that offers it.
    public static PickCard EvolutionCard(int index)
    {
        var c = DroneTypes.ActiveCombos[index];
        return new PickCard { rarity = PickRarity.Epic, kind = PickKind.Combo, type = c.type, slot = DroneBuild.SlotOf(c.a), otherSlot = -1, partA = c.a, partB = c.b, from = 0, to = 1 };
    }

    // ---- what kind of card it is (the popup's DRONE / MODULE label) ----
    // A FORM drone, a fusion and a recruit are DRONES; a SHOT or PERK upgrade is a MODULE that rides on a drone. Star dust is
    // neither. (docs/drone-v3-design.md: the module rack; until it lands a module is written through to its drone's slot.)
    public enum Category { Drone, Module, Dust }
    public static Category CategoryOf(PickCard c)
    {
        if (c.kind == PickKind.Dust) return Category.Dust;
        if (c.kind == PickKind.Recruit || c.kind == PickKind.Combo || c.kind == PickKind.Fusion) return Category.Drone;
        DroneClass k = DroneTypes.ClassOf(c.type);
        return k == DroneClass.Shot || k == DroneClass.Perk ? Category.Module : Category.Drone;
    }
    public static string CategoryWord(PickCard c)
    {
        Category k = CategoryOf(c);
        return k == Category.Module ? "MODULE" : k == Category.Dust ? "DUST" : "DRONE";
    }

    // ---- the card's words ----
    public static string RarityWord(PickRarity r) { return r == PickRarity.Common ? "COMMON" : r == PickRarity.Rare ? "RARE" : r == PickRarity.Epic ? "EPIC" : "LEGENDARY"; }

    // The rarity colours are the palette's (no colour of its own): BONE, the info CYAN, VIOLET, the reward GOLD.
    public static Color RarityColour(PickRarity r)
    {
        switch (r)
        {
            case PickRarity.Common: return TagPalette.Neutral;
            case PickRarity.Rare: return TagPalette.Info;
            case PickRarity.Epic: return AkiraPalette.VioletHi;
            default: return TagPalette.Reward;
        }
    }

    public static string Title(PickCard c)
    {
        switch (c.kind)
        {
            case PickKind.Recruit: return "RECRUIT";
            case PickKind.Dust: return "STAR DUST";
            default: return DroneTypes.Name(c.type);
        }
    }

    // The catch line's notation (DroneUpgradeView): "NEW \u00b7 LV 2", "LV 2\u21924", "MASTERY", "FUSION", "+1 DRONE", "+25"
    public const string Arrow = DroneUpgradeView.Arrow, Dot = DroneUpgradeView.Dot;
    public static string LevelLine(PickCard c)
    {
        switch (c.kind)
        {
            case PickKind.NewType: return "NEW" + Dot + "LV " + c.to;
            case PickKind.LevelUp: return DroneTypes.IsEvolution(c.type) ? "E" + c.from + Arrow + "E" + c.to : DroneTypes.IsFusion(c.type) ? "F" + c.from + Arrow + "F" + c.to : "LV " + c.from + Arrow + c.to;
            case PickKind.Mastery: return "MASTERY";
            case PickKind.Combo: return "EVOLVE";
            case PickKind.Fusion: return "FUSION";
            case PickKind.Recruit: return "+1 DRONE";
            default: return "+" + Mathf.RoundToInt(c.dust);
        }
    }

    // "RARE \u00b7 SHOT \u00b7 DRONE 2"
    public static string Meta(PickCard c)
    {
        string target = Target(c);
        return RarityWord(c.rarity) + (c.kind == PickKind.Dust || c.kind == PickKind.Recruit ? "" : Dot + DroneTypes.ClassWord(c.type)) + (target.Length > 0 ? Dot + target : "");
    }

    public static string Body(PickCard c)
    {
        switch (c.kind)
        {
            case PickKind.Recruit: return "A NEW " + DroneTypes.Name(DroneType.Gunner) + " JOINS: ROOM FOR ONE MORE TYPE";   // (the roster's name for it: PICKET)
            case PickKind.Dust: return "SQUAD MAXED: PAID IN STAR DUST";
            case PickKind.Combo: return DroneTypes.Line(c.type, c.to);   // (the title and the hint carry the recipe: the line is authored to fit two lines on any card)
            case PickKind.Fusion:
            {
                // THE GAIN, AS MEASURED (FusionPower): x its stronger parent as that parent stands now, and where it goes
                DroneType stronger = c.partA;
                float gain = FusionPower.Target;
                foreach (var f in DroneTypes.Fusions) if (f.type == c.type) { gain = DroneBuild.FusionGain(f, out stronger); break; }
                return FusionPower.Gain(gain, stronger) + (DroneSquad.Slots >= DroneSquad.Capacity ? "; FREES A SLOT" : "; A NEW SLOT");
            }
            default:
                // A MODULE'S LINE SAYS WHAT IT DOES ON THE DRONE IT GOES TO (ModuleFit: balls, lasers, mines ... not always bullets): a level-up
                // names its drone; a new module lands on a random one, so its line is the one true for every drone it could land on
                if (DroneTypes.IsModule(c.type)) return c.slot >= 0 ? ModuleFit.Line(ModuleFit.TypeAt(c.slot), c.type, c.to) : ModuleFit.NewLine(c.type, c.to);
                // (a fusion's own level: its Atlas Log text is a paragraph, the card says what the level gives against F1)
                if (c.kind == PickKind.LevelUp && DroneTypes.IsFusion(c.type)) return FusionLevelLine(c.to);
                return DroneTypes.Line(c.type, c.to);
        }
    }

    public static string FusionLevelLine(int level)
    {
        int f = Mathf.Clamp(level, 1, FusionPower.MaxLevel) - 1;
        return "DAMAGE +" + Mathf.RoundToInt(FusionPower.LevelDamage * f * 100f) + "%, BEATS " + Mathf.RoundToInt(FusionPower.LevelBeat * f * 100f) + "% QUICKER THAN AT F1";
    }

    public const string RandomDroneWord = "RANDOM DRONE";
    // "DRONE 2", "ON DRONE 2", "RANDOM DRONE", "NEW SLOT"
    public static string Target(PickCard c)
    {
        switch (c.kind)
        {
            case PickKind.Combo: return "DRONE " + (c.slot + 1);
            case PickKind.Fusion: return DroneSquad.Slots >= DroneSquad.Capacity ? "MERGES IN PLACE" : "NEW SLOT";
            case PickKind.Recruit: return "DRONE " + (DroneSquad.Slots + 1);
            case PickKind.Dust: return "";
            default:
                // a module is not a drone: a new one goes to a random drone, a level-up names the drone it levels
                if (DroneTypes.IsModule(c.type)) return c.slot >= 0 ? "ON DRONE " + (c.slot + 1) : RandomDroneWord;
                return "DRONE " + (c.slot + 1);
        }
    }
}
