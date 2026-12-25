using UnityEngine;

// The arithmetic of CHEST HAUL and RARE FINDS (docs/economy.md, "Boosters"). The run and the Shop's odds view both call
// these, so the odds shown are the odds rolled.
public static class BoostMath
{
    public const float HaulHalfChance = .5f;   // an odd count's half reward
    public const float RarityFactor = 1.5f;    // every rarity above the lowest

    // 50% more of n rewards. The roll is read only when n is odd.
    public static int Haul(int n, float roll01) { return n + n / 2 + ((n & 1) != 0 && roll01 < HaulHalfChance ? 1 : 0); }
    public static int HaulMost(int n) { return (n * 3 + 1) / 2; }

    // Weights on any scale (percent, or how many items of each rarity), lowest rarity first -> the boosted weights in `into`,
    // same total: every weight above the lowest rarity present is x1.5 and the lowest gives up the difference. Where the
    // lowest is too small to give it all, it goes to 0 and the rest share the total in proportion. Allocates nothing.
    public static void Better(float[] odds, float[] into)
    {
        float total = 0f, above = 0f;
        int low = -1;
        for (int i = 0; i < odds.Length; i++)
        {
            total += odds[i];
            if (low < 0 && odds[i] > 0f) low = i;
            into[i] = low >= 0 && i != low ? odds[i] * RarityFactor : 0f;
            above += into[i];
        }
        if (low < 0) return;
        if (above <= total) { into[low] = total - above; return; }
        for (int i = 0; i < into.Length; i++) into[i] *= total / above;
    }

    public static float[] Better(float[] odds)
    {
        var into = new float[odds.Length];
        Better(odds, into);
        return into;
    }
}
