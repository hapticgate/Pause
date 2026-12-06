using System;
using System.Collections.Generic;

// The "short on stardust" offer's decisions (DustOffer wires it to the save and the store, DustOfferCard draws it).
// Plain C#, no Unity types, so DustOfferTest can drive every branch.
//
// WHAT. The player tapped BUY on a ship's next upgrade in the Space Dock and is short. The offer recommends ONE of
// the existing star dust packs (SupportPurchase.Packs: 1,000 / 3,000 / 10,000 -- no new store products): the SMALLEST
// pack that covers the shortfall once the offer's bonus is added. Bought through the offer, a pack pays its dust plus
// a +25% bonus (BonusFor, rounded up), granted in game (DustOfferBonus). If no available pack covers the shortfall
// (or the store has no prices: iOS without products, the editor) there is no offer: we never sell a pack that does
// not get the player what they tapped.
//
// HONESTY. The card shows the store's own localized price, the pack's dust and the bonus as separate numbers, what
// the upgrade costs and what the player has, and a NOT NOW that is as big as BUY. Nothing counts down.
//
// PACING (all numbers live here). Never during a run, never in developer mode, never with the Options "offers" toggle
// off (UpgradeOfferStore.Enabled, the same switch as the upgrade offer). At most one offer per CooldownHours; after
// DeclinesForLongCooldown "not now"s in a row the gap becomes LongCooldownHours. Buying through the offer resets the
// decline count. A tap on BUY that finds the offer resting just shows the dock's usual "NEED n MORE".
public static class DustOfferRules
{
    public const int BonusPercent = 25;
    public const int CooldownHours = 24;
    public const int LongCooldownHours = 24 * 7;
    public const int DeclinesForLongCooldown = 3;

    public struct State
    {
        public long lastShownTicks;   // UTC ticks of the last offer shown; 0 = never
        public int declines;          // "not now"s in a row
    }

    // The offer's bonus for a pack of `dust`: 25%, rounded up (1,000 -> 250, 3,000 -> 750, 10,000 -> 2,500).
    public static int BonusFor(int dust)
    {
        if (dust <= 0 || !FeatureFlags.On(FeatureFlags.DustOfferBonus)) return 0;   // (developer FEATURE FLAGS)
        return (int)(((long)dust * BonusPercent + 99) / 100);
    }

    // What the player gets through the offer.
    public static int TotalFor(int dust) { return dust <= 0 ? 0 : dust + BonusFor(dust); }

    // Star dust missing, in whole dust (a fractional balance never hides a missing unit): 0 when affordable.
    public static int Shortfall(float price, float balance)
    {
        double missing = (double)price - Math.Floor(Math.Max(0.0, balance));
        return missing <= 0 ? 0 : (int)Math.Ceiling(missing);
    }

    // The index of the pack to recommend, or -1: the smallest AVAILABLE pack whose dust + bonus covers `shortfall`.
    public static int ChoosePack(int shortfall, IList<int> packDust, IList<bool> available)
    {
        if (shortfall <= 0 || packDust == null) return -1;
        int best = -1;
        for (int i = 0; i < packDust.Count; i++)
        {
            if (available != null && (i >= available.Count || !available[i])) continue;
            if (packDust[i] <= 0 || TotalFor(packDust[i]) < shortfall) continue;
            if (best < 0 || packDust[i] < packDust[best]) best = i;
        }
        return best;
    }

    public static TimeSpan CooldownFor(int declines)
    {
        return TimeSpan.FromHours(declines >= DeclinesForLongCooldown ? LongCooldownHours : CooldownHours);
    }

    // May an offer be shown now? (The pack choice is separate: no covering pack = no offer either.)
    public static bool MayShow(bool settingOn, bool inRun, bool developer, State s, long nowTicks)
    {
        if (!settingOn || inRun || developer) return false;
        if (s.lastShownTicks <= 0) return true;
        if (nowTicks < s.lastShownTicks) return true;   // the clock went backwards: never lock the player out forever
        return nowTicks - s.lastShownTicks >= CooldownFor(s.declines).Ticks;
    }

    public static State OnShown(State s, long nowTicks) { s.lastShownTicks = nowTicks; return s; }

    public static State OnDeclined(State s)
    {
        if (s.declines < 1000) s.declines++;
        return s;
    }

    public static State OnBought(State s) { s.declines = 0; return s; }
}
