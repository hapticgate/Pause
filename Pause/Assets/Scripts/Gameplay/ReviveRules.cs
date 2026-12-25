using UnityEngine;

// REVIVE: what a crashed run may be offered, and how a revive is told apart on the boards (docs/revive-rez.md). Pure rules, so every
// one is tested (ReviveRezTest); ReviveOffer runs them, ReviveOfferCard draws them.
//
//   WHEN     the fatal hit (the one that would take the last heart), before the death sequence starts: the run is frozen and the
//            offer card asks. Never in the tutorial or a practice run.
//   LOOP 1   WATCH AD (a rewarded ad, free) or a REZ. LOOP 2 AND LATER: a REZ only.
//   AD       at most ONE ad revive per run, only in loop 1 (RunLoop.Index 0). The run stays eligible for the normal leaderboards.
//   PERK     a Remove Ads owner gets ONE FREE revive per run, any loop, no ad, instead of WATCH AD (never both in a run). It asks
//            for nothing but the ownership (no ad loaded, no network, no ad switch). Normal leaderboards, like the ad.
//   REZ      a consumable ($2.99, RezStore). Repeatable, one Rez a time, loop 1 or later. A run that used a Rez is NOT submitted to the
//            normal leaderboards: it goes to the Power-Ups board instead (LeaderboardRunTag.PowerRevive).
//   REVIVE   the run goes on where it ended: same world, level, loop, score, drones and modules; full hearts; 2 s of invulnerability
//            and everything that can hurt the ship on screen is cleared (HazardClear.ReviveWipe).
public enum ReviveKind { None, Ad, Rez, Perk }

public static class ReviveRules
{
    public const int MaxAdRevivesPerRun = 1, MaxPerkRevivesPerRun = 1;
    // The same window a lost heart gives (PlayerInvuln.PostHitInvulnSeconds): the hazard that is still there cannot hit again.
    public const float InvulnerableSeconds = PlayerInvuln.PostHitInvulnSeconds;

    // The run's first pass of the worlds (RunLoop.Index 0). Only there is the ad revive offered.
    public static bool InFirstLoop(int loopIndex) { return loopIndex <= 0; }

    // The Remove Ads owner's free revive: once a run, any loop, and not on top of an ad revive this run already had (bought mid-run).
    public static bool PerkOffered(bool adFree, int perkRevivesThisRun, int adRevivesThisRun)
    {
        return adFree && perkRevivesThisRun < MaxPerkRevivesPerRun && adRevivesThisRun == 0;
    }

    // WATCH AD is on offer: loop 1, none used yet this run, and ads are on at all. (Never to a Remove Ads owner: ReviveOffer.)
    public static bool AdOffered(int loopIndex, int adRevivesThisRun, bool adsEnabled)
    {
        return adsEnabled && InFirstLoop(loopIndex) && adRevivesThisRun < MaxAdRevivesPerRun;
    }

    // A Rez can be used right now (one is held) or bought right now (the store has a price).
    public static bool RezOffered(int held, bool storeReady) { return held > 0 || storeReady; }

    // A real run in play: the tutorial and practice runs have nothing at stake, and nothing is offered after the crash started.
    public static bool RunEligible(bool paysRealDust, bool inTutorial, bool scoring, bool alreadyDead)
    {
        return paysRealDust && !inTutorial && scoring && !alreadyDead;
    }

    public static bool ShouldOffer(bool eligible, bool adOffered, bool rezOffered) { return eligible && (adOffered || rezOffered); }

    // The booster bits a run reports to the leaderboards: a run that used a paid Rez also carries PowerRevive, which routes it to the
    // Power-Ups board only. An ad revive adds nothing.
    public static int PowerBits(int powerUps, bool paidRevive)
    {
        return paidRevive ? powerUps | LeaderboardRunTag.PowerRevive : powerUps;
    }

    public static string Heading { get { return "REVIVE?"; } }
    public static string Prompt(bool adOffered, bool rezOffered = true, bool perkOffered = false)
    {
        if (perkOffered) return rezOffered ? "REVIVE FREE OR USE A REZ TO FLY ON" : "REVIVE FREE TO FLY ON";
        return adOffered && rezOffered ? "WATCH AN AD OR USE A REZ TO FLY ON" : adOffered ? "WATCH AN AD TO FLY ON" : "USE A REZ TO FLY ON";
    }
}

// What this run has revived so far. Static and in memory only; score.Awake (BeginRun) clears it with the rest of the run.
public static class ReviveRun
{
    public static int AdRevives { get; private set; }
    public static int RezRevives { get; private set; }
    public static int PerkRevives { get; private set; }
    public static bool Revived { get { return AdRevives + RezRevives + PerkRevives > 0; } }
    // A paid Rez was used: the run's score belongs to the Power-Ups board (LeaderboardRunTag.PowerRevive), never the normal ones.
    public static bool PaidRevive { get { return RezRevives > 0; } }

    public static void BeginRun()
    {
        AdRevives = RezRevives = PerkRevives = 0;
        ReviveOffer.Reset();
    }

    public static void Record(ReviveKind kind)
    {
        if (kind == ReviveKind.Ad) AdRevives++;
        else if (kind == ReviveKind.Rez) RezRevives++;
        else if (kind == ReviveKind.Perk) PerkRevives++;
    }
}
