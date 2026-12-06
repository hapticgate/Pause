// The decision logic of the "upgrade offer" shown after a second death in a
// row (UpgradeOfferStore wires it to the save, UpgradeOfferCard draws it).
// Plain C#, no Unity types, so UpgradeOfferTest can drive every branch.
//
// WHEN: the player has died in StreakForFirstOffer runs in a row, the Options
// toggle is on, and the backoff allows another offer (below).
//
// WHAT: stardust only, never real money, and only for the ship the player is
// flying: its next upgrade (its next unbought colour, which is also its next
// weapon step and heart, starting with the discounted first colour
// ShipSkins.FirstColourPrice; past the last colour, whatever
// DustOffer.NextUpgradePrice names, e.g. a limit-break step).
//   affordable colour -> BUY / NO THANKS, as always
//   too dear          -> a SHORT card (ShouldOfferAny: affordable = false): the
//                        upgrade, its price, the balance and the shortfall, and
//                        "buy it in the Space Dock". No buy button, no real
//                        money, nothing sold in a run. Its CONTINUE counts as a
//                        decline in the backoff below, so it never nags.
//   a step the card can't buy (no colour: a limit-break step) is only ever
//                        shown as the SHORT card when too dear; when affordable
//                        it is left to the dock (the ship offer may follow).
// If the ship has nothing left, nothing is shown.
// When the flown ship has no colour left at all, the same due offer becomes
// a ship offer instead: the next roster ship (ShipOfferRules / ShipOfferCard),
// sharing this backoff state.
//
// BACKOFF (all numbers live here): offers are spaced exponentially in
// consecutive deaths. Offer 1 comes at the 2nd death in a row, and each
// decline doubles the streak needed for the next one: 4, then 8. After
// MaxDeclines declined offers it stops until the player buys an offer, which
// resets the cycle. Breaking the streak (a run that is not a death) resets
// the streak but keeps the decline count, so a player who keeps saying no
// needs ever longer streaks.
public static class UpgradeOfferRules
{
    public const int StreakForFirstOffer = 2;
    public const int GrowthFactor = 2;
    public const int MaxDeclines = 3;
    // The streak counter stops here; far past the last threshold (8).
    public const int StreakCap = 1000;

    public struct Candidate
    {
        public int shipId;
        public int skin;
        public float price;       // stardust, > 0
        public string title;      // "JADE PHANTOM"...
        public string detail;     // "CRIMSON COLOUR", ...
    }

    public struct State
    {
        public int streak;          // consecutive deaths
        public int declined;        // offers declined this cycle
        public bool lastRunDied;    // the previous counted run ended in a death
    }

    // Streak needed for the next offer: 2, 4, 8; -1 once the cycle is spent.
    public static int ThresholdFor(int declined)
    {
        if (declined < 0) declined = 0;
        if (declined >= MaxDeclines) return -1;
        int t = StreakForFirstOffer;
        for (int i = 0; i < declined; i++) t *= GrowthFactor;
        return t;
    }

    public static bool Due(State s)
    {
        int t = ThresholdFor(s.declined);
        return t > 0 && s.streak >= t;
    }

    // A run is starting: if the last one was not a death the streak is broken.
    public static State OnRunStart(State s)
    {
        if (!s.lastRunDied) s.streak = 0;
        s.lastRunDied = false;
        return s;
    }

    public static State OnDeath(State s)
    {
        if (s.streak < StreakCap) s.streak++;
        s.lastRunDied = true;
        return s;
    }

    public static State OnDeclined(State s)
    {
        if (s.declined < MaxDeclines) s.declined++;
        return s;
    }

    // Buying an offer starts a fresh cycle.
    public static State OnBought(State s)
    {
        s.streak = 0;
        s.declined = 0;
        return s;
    }

    // The upgrade to offer, or false. `selected` is the next upgrade of the
    // flown ship (price <= 0 = none left); offered only when affordable.
    public static bool Choose(float balance, Candidate selected, out Candidate chosen)
    {
        chosen = default(Candidate);
        if (!Valid(selected) || selected.price > balance) return false;
        chosen = selected;
        return true;
    }

    static bool Valid(Candidate c) { return c.price > 0f; }

    // The upgrade to show, affordable or not: false only when there is none.
    // `affordable`: it can be bought from the card (a colour within the
    // balance); otherwise the card is the SHORT kind. An affordable step with
    // no colour (buyable only in the dock) is not shown.
    public static bool ChooseAny(float balance, Candidate selected, out Candidate chosen, out bool affordable)
    {
        chosen = default(Candidate);
        affordable = false;
        if (!Valid(selected)) return false;
        bool withinBalance = selected.price <= balance;
        if (withinBalance && selected.skin <= 0) return false;
        if (!withinBalance && !FeatureFlags.On(FeatureFlags.UpgradeCardShort)) return false;   // (developer FEATURE FLAGS: the affordable card only)
        chosen = selected;
        affordable = withinBalance;
        return true;
    }

    // The death screen's decision: setting on, streak due, a next upgrade at
    // all (affordable -> the BUY card, too dear -> the SHORT card).
    public static bool ShouldOfferAny(bool settingOn, State s, float balance, Candidate selected,
                                      out Candidate chosen, out bool affordable)
    {
        chosen = default(Candidate);
        affordable = false;
        if (!settingOn || !Due(s)) return false;
        return ChooseAny(balance, selected, out chosen, out affordable);
    }

    // The whole decision: setting on, streak due, the next upgrade affordable.
    public static bool ShouldOffer(bool settingOn, State s, float balance, Candidate selected, out Candidate chosen)
    {
        chosen = default(Candidate);
        if (!settingOn || !Due(s)) return false;
        return Choose(balance, selected, out chosen);
    }
}
