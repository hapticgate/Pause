using UnityEngine;

// THE LOOT BOXES GIVE UPGRADES (user, 2026-12-20): an elite chest or a boss vault no longer deals cards to choose from -- it GIFTS
// upgrades the squad can use, chosen at random but never wasted: a level for a drone or module that is armed and not maxed
// (DroneTypes.MaxLevel, one constant), or a new one while a slot is open (DronePickDeck.GiftUpgrade); only when nothing is left to
// raise does a maxed squad get star dust. EACH UPGRADE IS ITS OWN CARD, one at a time (DronePicks.QueueBox: "UPGRADE 2 / 3"): it
// deals in with its rarity glow, its icon and level step land, it is held for GiftHoldSeconds (a tap moves on at once), then it flies
// into its drone and the next card deals. SKIP ALL hands the rest over without the show. If an upgrade makes a fusion (evolution)
// possible, the fusion is its own card with TAKE / SKIP (DronePicks.IsOffer) -- never auto-taken, never skipped by SKIP ALL.
//
//   HOW MANY UPGRADES  = the box's base + its tier's bonus. ONE TABLE, TUNE IT HERE:
//
//     box              base          tier        bonus      odds a box is this tier (percent)
//     elite chest       1            NORMAL       +0         70
//     boss vault        3            RARE         +1         22
//                                    ELITE        +2          6
//                                    LEGENDARY    +3          2
//
//   (a legendary boss vault is 3 + 3 = 6 cards, a plain chest 1.) Nothing here costs a pause. The level-up pick (3 cards, choose
//   one) is unchanged. DroneChestPickup.BoxesGift = false brings the old chest picks back (tests).
public enum BoxTier { Normal, Rare, Elite, Legendary }

public static class BoxGifts
{
    public const int ChestBase = 1, VaultBase = 3;
    public static readonly int[] TierBonus = { 0, 1, 2, 3 };
    public static readonly float[] TierOdds = { 70f, 22f, 6f, 2f };

    public static int BaseCount(PickSource source) { return source == PickSource.BossVault ? VaultBase : ChestBase; }
    public static int Count(PickSource source, BoxTier tier) { return BaseCount(source) + TierBonus[(int)tier]; }

    // A box's tier from a roll 0..1, on TierOdds.
    public static BoxTier RollTier(float roll01)
    {
        float total = 0f;
        foreach (float o in TierOdds) total += o;
        float x = Mathf.Clamp01(roll01) * total, acc = 0f;
        for (int i = 0; i < TierOdds.Length; i++) { acc += TierOdds[i]; if (x < acc) return (BoxTier)i; }
        return BoxTier.Normal;
    }

    public static string TierWord(BoxTier t) { return t == BoxTier.Rare ? "RARE" : t == BoxTier.Elite ? "ELITE" : t == BoxTier.Legendary ? "LEGENDARY" : "NORMAL"; }

    // The box is caught: its cards are queued, one reveal each. Returns how many.
    public static int Queue(PickSource source, BoxTier tier) { return DronePicks.QueueBox(source, Count(source, tier), tier); }
}
