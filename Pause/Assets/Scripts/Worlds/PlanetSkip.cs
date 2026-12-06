using UnityEngine;

// PLANET SKIP: the rules and the saved state of the orbit slingshot (OrbitSling; docs/planet-skip.md).
//
// While a gateway waits (the portal, or the next planet on station for its planetfall), PORTAL DANGER climbs
// (PortalPressure). A pilot who SURVIVES PORTAL DANGER 10 (DangerSurvived reaches SlingDanger, the moment the
// Hot Escape achievement unlocks and DANGER 11 would begin) is caught by the waiting planet's gravity and swung
// round it, out of its orbit and on to the planet AFTER it on the roster (WorldManager.Worlds order):
//
//   leaving    gateway leads to     slung into
//   Space      Frost                Verdant          (Frost skipped)
//   Frost      Verdant              Ember
//   Verdant    Ember                Tide
//   Ember      Tide                 Storm
//   Tide       Storm                Desert
//   Storm      Desert (the last)    Space            (Desert skipped; round the end of the chain)
//   Desert     Space (the loop)     Frost            (Space skipped; round the end of the chain)
//
// What a skip is (and is not):
//   - the world LEFT was beaten as usual (its boss is behind the pilot): its world bonus is paid as on any way out
//   - the SKIPPED world is not visited: no boss, no world bonus, no "world reached" achievement, no Codex
//     discovery, it is not a START WORLD choice, and (if it was never reached before) it stays LOCKED: Skipped()
//   - the ship is flung out into Space, into the ORBIT of the world after the skipped one (Space's sky, never the
//     planet's surface): that planet waits like any gateway (OrbitPlanetfall, WorldManager.OrbitWorld) with PORTAL
//     DANGER from the start. Fly into it: it is reached as by any arrival (highestWorld rises, its achievement, its
//     Codex entry). Survive DANGER 10 again: it is skipped too, on to the world after it -- chains are allowed
//   - so a skip only changes the ORDER worlds unlock in: the skipped one unlocks the first time it is really
//     reached (a later run's normal flight or a loop; Reached clears the mark)
//   - loops (LoopRules.SlingCompletesLoop): passing OVER the world the run began on completes the loop, exactly
//     as arriving on it would, so skipping the start world never cheats the loop count nor the loop's difficulty
//   - the end of the chain (a sling from Storm or Desert) goes round to Space and on like the final portal does:
//     every boss comes back (BossEncounter.ForgetDone)
//
// The FIRST skip ever (per account): FirstSkipDust star dust and the Slingshot achievement, once. Only real runs
// (Achievements.Real: not the tutorial, not developer mode) and ranked ones (a premium-ship run waits for a
// ranked skip). The flag is synced and merged by OR, and a flag known only to the side whose balance lost the
// merge pays its dust into the merged balance (ProgressMerge.SkipRewardMissing), so it is paid exactly once.
//
// Saved (PlayerPrefs, synced in ProgressSnapshot):
//   SkippedKey   bit mask of the worlds slung past while never reached        merged by OR
//   ReachedKey   bit mask of the worlds arrived at since this feature         merged by OR
//   RewardKey    1 once the first-skip reward was paid                        merged by OR
//   CountKey     lifetime number of skips                                     merged by max
// A world is skipped (locked) while its Skipped bit is set and its Reached bit is not. Every world at or below
// highestWorld that is not marked skipped was reached the normal way (a skip only marks a world above
// highestWorld), which is what the snapshot sends as Reached (ReachedForSync), so a device that reached a world
// before this feature existed still unlocks it on a device that skipped it.
public static class PlanetSkip
{
    // ---- tunables ----
    // The PORTAL DANGER number that must be survived for the sling (AchievementTracker.EscapeDangerLevel too).
    public static int SlingDanger = 10;
    // Off: no sling (the pressure goes on for ever, as before 1.3.0). Tests / developer switch.
    public static bool Enabled = true;
    // Star dust for the first skip ever (on top of the achievement's own claimable reward).
    public const int FirstSkipDust = 100;
    public const string AchievementId = "skip_slingshot";

    // ---- keys ----
    public const string SkippedKey = "planetSkipSkipped";
    public const string ReachedKey = "planetSkipReached";
    public const string RewardKey = "planetSkipRewarded";
    public const string CountKey = "planetSkipCount";
    public static readonly string[] AllKeys = { SkippedKey, ReachedKey, RewardKey, CountKey };

    // ---- the roster (pure) ----

    static int Last { get { return WorldManager.Worlds.Length - 1; } }

    // The world after `world` on the roster: the next planet, or Space past the last (WorldManager.LoopWorld).
    public static int NextOnRoster(int world)
    {
        return world >= Last ? WorldManager.LoopWorld : Mathf.Max(0, world) + 1;
    }

    // The way on from `current`: the world its gateway leads to (WorldManager.PortalDestination) ...
    public static int GatewayFrom(int current) { return NextOnRoster(current); }

    // ... and where a sling out of that gateway's orbit lands: the world after it.
    public static int SlingFrom(int current) { return NextOnRoster(GatewayFrom(current)); }

    // A sling from `current` goes round the end of the chain (from the last world, or past it).
    public static bool WrapsFrom(int current) { return current >= Last || GatewayFrom(current) >= Last; }

    // A sling past `skipped` goes round the end of the chain: past the last world (to Space), or past Space itself
    // (the portal round from the last world, to Frost). The same as WrapsFrom for a sling from a level's gateway, and
    // what a sling from a slingshot's orbit (WorldManager.OrbitWorld) is judged by.
    public static bool WrapsPast(int skipped) { return skipped >= Last || skipped == WorldManager.LoopWorld; }

    // How a sling ENDS: it flings the ship out into Space (the sky stays Space's) and the world slung into comes on
    // station there, a gateway waiting for the ship -- that world's own planetfall approach, with its pressure, which
    // takes the pilot down into it the usual way (or slings them on again). Null: no planet to wait in orbit of (a sling
    // INTO Space -- from Storm or Desert's orbit -- arrives in Space itself; planetfalls off): the ship comes out of the
    // portal arrival straight into the world.
    public static PlanetfallDef OrbitPlanetfall(int destination)
    {
        return destination == WorldManager.LoopWorld ? null : PlanetfallCatalog.Into(destination);
    }

    // ---- the saved state ----

    static int Bit(int world) { return world >= 0 && world < 31 ? 1 << world : 0; }

    public static int SkippedMask { get { return PlayerPrefs.GetInt(SkippedKey, 0); } }
    public static int ReachedMask { get { return PlayerPrefs.GetInt(ReachedKey, 0); } }
    public static bool Rewarded { get { return PlayerPrefs.GetInt(RewardKey, 0) != 0; } }
    public static int Count { get { return PlayerPrefs.GetInt(CountKey, 0); } }

    // Skipped and never reached: locked (not a start world, no Codex entry, no world-reached achievement).
    public static bool IsSkipped(int world) { return IsSkipped(world, SkippedMask, ReachedMask); }

    public static bool IsSkipped(int world, int skippedMask, int reachedMask)
    {
        int b = Bit(world);
        return b != 0 && (skippedMask & b) != 0 && (reachedMask & b) == 0;
    }

    // Saved progress counts this world as reached: at or below highestWorld and not skipped.
    public static bool IsReached(int world, int highestWorld)
    {
        return world >= 0 && world <= highestWorld && !IsSkipped(world);
    }

    // What the snapshot sends as the reached mask: the recorded arrivals plus every world at or below `highest`
    // that is not marked skipped (reached the normal way, possibly before this feature recorded arrivals).
    public static int ReachedForSync(int reachedMask, int skippedMask, int highest)
    {
        int below = 0;
        for (int w = 0; w <= Mathf.Min(highest, 30); w++) below |= Bit(w);
        return reachedMask | (below & ~skippedMask);
    }

    // Saved progress is only touched by a run that counts (not developer mode, which parks the real progress).
    static bool Writes { get { return !DeveloperUnlocks.Enabled; } }

    // WorldManager.CurrentIndex: the run is now in `world` (any arrival, a run start). Clears a skip mark.
    public static void Reached(int world)
    {
        if (!Writes) return;
        int b = Bit(world);
        if (b == 0 || (SkippedMask & b) == 0 || (ReachedMask & b) != 0) return;   // only a skipped world needs the mark
        PlayerPrefs.SetInt(ReachedKey, ReachedMask | b);
        PrefsSaver.MarkDirty();
    }

    // WorldManager.SlingAdvance, before the arrival: `skipped` was slung past. `highestBefore` is highestWorld
    // before the sling (a world above it was never reached: it is marked, and stays locked until reached).
    // Returns true when this was the account's first skip and its reward was paid now.
    public static bool RecordSkip(int skipped, int highestBefore)
    {
        if (!Writes) return false;
        if (skipped > highestBefore && (ReachedMask & Bit(skipped)) == 0)
            PlayerPrefs.SetInt(SkippedKey, SkippedMask | Bit(skipped));
        PlayerPrefs.SetInt(CountKey, Count + 1);
        PrefsSaver.MarkDirty();
        return PayFirstSkip();
    }

    // The first skip ever: the star dust and the achievement, exactly once per account (RewardKey, synced by OR).
    // Not in the tutorial / developer mode (Achievements.Real) nor a premium-ship run (RunScore.Unranked): those
    // leave it for a run that counts.
    public static bool PayFirstSkip()
    {
        if (Rewarded || !Achievements.Real || RunScore.Unranked) return false;
        PlayerPrefs.SetInt(RewardKey, 1);
        StarDustLedger.Grant(FirstSkipDust);
        AchievementStore.Unlock(AchievementCatalog.Find(AchievementId));
        PrefsSaver.MarkDirty();
        return true;
    }

    // A restore whose merged flag says paid, with the achievement not yet unlocked locally: unlock it (no dust,
    // that came with the balance). Called by AchievementMigration.Reevaluate.
    public static void Reevaluate()
    {
        if (Rewarded) AchievementStore.Unlock(AchievementCatalog.Find(AchievementId));
    }

    public static string FirstSkipToast { get { return "FIRST SLINGSHOT  +" + FirstSkipDust + " STAR DUST"; } }
}
