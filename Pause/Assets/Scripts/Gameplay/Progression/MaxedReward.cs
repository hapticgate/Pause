using UnityEngine;

// THE MAXED-OUT LEVEL-UP: when the squad has NOTHING left to raise (every armed drone and module at DroneTypes.MaxLevel, no
// open slot a new type or a recruit could fill) and the run earns another level, the PAUSED! popup deals THREE STAR DUST cards
// and the player takes ONE home (user, 2026-12-20: "3 choices as cards anywhere between 5 to 25 random star dust they can pick to
// take home, 25 should be more rare"). Each card is its own roll. The dust is banked like any run dust (score.AwardStarDust: the
// run's take-home, so the dust booster and the Season 3 rules treat it as they treat every kill's dust).
//
// ONE TABLE, TUNE IT HERE. A card's value is drawn by tier (Weight out of the table's total), then evenly inside the tier:
//
//     tier        values   weight   per card    the card's rarity (plate colour)
//     COMMON       5-10      600     60.0 %     Common
//     UNCOMMON    11-20      320     32.0 %     Rare
//     RARE        21-24       68      6.8 %     Epic
//     VERY RARE     25        12      1.2 %     Legendary     (one popup in about 28 has a 25 on it)
//
// A loot box with nothing left to raise pays one such card straight away (DronePickDeck.GiftUpgrade). No pause is spent, and
// the cards cannot be rerolled (it would turn a free choice into a slot machine): the reroll button stays greyed out.
public static class MaxedReward
{
    public struct Tier
    {
        public string name;
        public int min, max, weight;
        public PickRarity rarity;
    }

    public const int MinDust = 5, MaxDust = 25;
    public static readonly Tier[] Tiers =
    {
        new Tier { name = "COMMON",    min = 5,  max = 10, weight = 600, rarity = PickRarity.Common },
        new Tier { name = "UNCOMMON",  min = 11, max = 20, weight = 320, rarity = PickRarity.Rare },
        new Tier { name = "RARE",      min = 21, max = 24, weight = 68,  rarity = PickRarity.Epic },
        new Tier { name = "VERY RARE", min = 25, max = 25, weight = 12,  rarity = PickRarity.Legendary },
    };

    public static int TotalWeight
    {
        get { int t = 0; foreach (var tier in Tiers) t += tier.weight; return t; }
    }

    // The tier a roll (0..1) lands in.
    public static int TierAt(float roll01)
    {
        float at = Mathf.Clamp01(roll01) * TotalWeight, sum = 0f;
        for (int i = 0; i < Tiers.Length; i++) { sum += Tiers[i].weight; if (at < sum) return i; }
        return Tiers.Length - 1;
    }

    // The tier a dust value belongs to (-1: outside 5..25).
    public static int TierOf(int dust)
    {
        for (int i = 0; i < Tiers.Length; i++) if (dust >= Tiers[i].min && dust <= Tiers[i].max) return i;
        return -1;
    }

    // One card's dust: two rolls (0..1), the tier and the value inside it.
    public static int RollDust(System.Func<float> roll)
    {
        var tier = Tiers[TierAt(roll())];
        int span = tier.max - tier.min + 1;
        return tier.min + Mathf.Min(span - 1, Mathf.FloorToInt(Mathf.Clamp01(roll()) * span));
    }

    // A STAR DUST card of `dust` (its rarity is its tier's).
    public static PickCard Card(int dust)
    {
        int t = Mathf.Max(0, TierOf(dust));
        return new PickCard { rarity = Tiers[t].rarity, kind = PickKind.Dust, type = DroneType.None, slot = -1, dust = dust };
    }

    public static PickCard RollCard(System.Func<float> roll) { return Card(RollDust(roll)); }

    // A card of the tier that carries `rarity` (an ordinary pick that ran out of upgrades keeps the rarity it was dealt).
    public static PickCard RollCardOfRarity(PickRarity rarity, System.Func<float> roll)
    {
        int t = 0;
        for (int i = 0; i < Tiers.Length; i++) if (Tiers[i].rarity == rarity) { t = i; break; }
        int span = Tiers[t].max - Tiers[t].min + 1;
        return Card(Tiers[t].min + Mathf.Min(span - 1, Mathf.FloorToInt(Mathf.Clamp01(roll()) * span)));
    }

    // The three cards of a maxed-out level-up.
    public static PickCard[] Deal(System.Func<float> roll)
    {
        var cards = new PickCard[DronePickDeck.Cards];
        for (int i = 0; i < cards.Length; i++) cards[i] = RollCard(roll);
        return cards;
    }
}
