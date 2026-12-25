using UnityEngine;

// THE SAFETY NET (docs/upgrade-queue.md). The game holds the world still for its cards, boxes and prompts, and each of those
// has something that ends it. Should it hold with nothing that can (a screen that never came up, a queue with nothing left to
// play, a finger on a prompt that nothing answers), this lets go after a few seconds and says what it found.
public static class FreezeWatch
{
    public const float OrphanSeconds = 5f, OpeningSeconds = 20f;
    public static int Releases { get; private set; }
    public static string Last { get; private set; }
    const float MaxStep = .25f;   // (a frame's worth: time the app spent in the background is not time stuck)
    static float stuck, last;
    static Why was;
    static int step;
    enum Why { Nothing, NoChip, NoCard, Opening, Queue, Finger }

    public static void Reset() { stuck = 0f; was = Why.Nothing; Releases = 0; Last = null; }

    // `shown`: a card or vault screen is up; `now`: real seconds.
    public static void Tick(bool shown, float now)
    {
        var why = Orphaned(shown);
        // (each way of being stuck is timed on its own, and anything moving starts it again: a drain passes through several in
        // turn, and in Random Mode it takes its whole list with no card ever up)
        int at = unchecked(DronePicks.Version * 31 + DronePicks.PendingCount * 1009 + UpgradeQueue.Count * 10007 + DronePicks.AutoTaken * 100003 + DroneChestOpening.Playing);
        if (why != was || at != step) { was = why; step = at; stuck = 0f; last = now; return; }
        stuck += Mathf.Clamp(now - last, 0f, MaxStep);
        last = now;
        if (why == Why.Nothing || stuck < (why == Why.Opening ? OpeningSeconds : OrphanSeconds)) return;
        stuck = 0f;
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
    static Why Orphaned(bool shown)
    {
        if (!RunLevel.Active || buttonClicks.playerDied || ReviveOffer.IsOpen || FirstTimeHints.HoldsWorld || BossSlowMo.Running) return Why.Nothing;
        if (UpgradeQueue.ForcedHold) return UpgradeQueue.ChipCount == 0 ? Why.NoChip : Why.Nothing;   // (one item must be taken: there has to be one to tap)
        if (DronePicks.IsOpen) return shown ? Why.Nothing : Why.NoCard;
        if (DroneChestOpening.Showing) return Why.Opening;          // (both pass in seconds: far under their limits)
        if (UpgradeQueue.HoldsWorld) return Why.Queue;
        return DronePicks.WaitingForPress && TouchInput.IsPressed ? Why.Finger : Why.Nothing;
    }
}
