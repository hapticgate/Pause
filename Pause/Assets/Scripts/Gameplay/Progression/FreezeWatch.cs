using UnityEngine;

// THE SAFETY NET (docs/upgrade-queue.md). The game holds the world still for its cards, boxes and prompts, and each of those
// has something that ends it. Should it hold with nothing that can (a screen that never came up, a queue with nothing left to
// play, a finger on a prompt that nothing answers), this lets go after a few seconds and says what it found.
public static class FreezeWatch
{
    public const float OrphanSeconds = 5f, OpeningSeconds = 20f;
    public static int Releases { get; private set; }
    public static string Last { get; private set; }
    static float since = -1f;

    public static void Reset() { since = -1f; Releases = 0; Last = null; }

    // `shown`: a card or vault screen is up; `now`: real seconds.
    public static void Tick(bool shown, float now)
    {
        if (!Orphaned(shown)) { since = -1f; return; }
        if (since < 0f) since = now;
        if (now - since < (DroneChestOpening.Showing ? OpeningSeconds : OrphanSeconds)) return;
        since = -1f;
        Releases++;
        Last = "open=" + DronePicks.IsOpen + " shown=" + shown + " pending=" + DronePicks.PendingCount + " awaiting=" + DronePicks.AwaitingResume +
               " opening=" + DroneChestOpening.Playing + " session=" + UpgradeQueue.Session + " draining=" + UpgradeQueue.Draining +
               " queued=" + UpgradeQueue.Count + " forced=" + UpgradeQueue.ForcedHold + " finger=" + TouchInput.IsPressed;
        Debug.LogWarning("[Freeze] the world was held with nothing to end it: released (" + Last + ")");
        UpgradeQueue.Release();
        DronePicks.Release();
        DroneChestOpening.ResetForRun();
    }

    // Held by the game, and nothing on screen or under way that would let go. (The player's own pause is never this.)
    static bool Orphaned(bool shown)
    {
        if (!RunLevel.Active || buttonClicks.playerDied || ReviveOffer.IsOpen || FirstTimeHints.HoldsWorld || BossSlowMo.Running) return false;
        if (UpgradeQueue.ForcedHold) return UpgradeQueue.ChipCount == 0;   // (one item must be taken: there has to be one to tap)
        if (DronePicks.IsOpen) return !shown;
        if (DroneChestOpening.Showing || UpgradeQueue.HoldsWorld) return true;   // (both pass in seconds: far under their limits)
        return DronePicks.WaitingForPress && TouchInput.IsPressed;
    }
}
