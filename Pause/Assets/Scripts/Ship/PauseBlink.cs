using UnityEngine;

// WHAT A BLINK IS WORTH. The pause attack (TeleportFx.Strike: ordinary enemies erased, an elite's share, a boss's share,
// the x2 kill window, the safe quarter second) belongs to a PAUSE THAT WAS PAID FOR. Before this, every blink struck:
// with no pauses left the ship could still blink once a second (movePlayer.CanTeleport), and each of those landings
// took PauseAttackTuning.BossShare of a boss's health for nothing; the game's own free presses (the first press of a
// boss fight, the press after a pick, a revive, a landing) struck for free too.
//
//   Paid     the press spends a pause (or a STASIS free freeze), or follows a PERFECT lift, or is a first-time hint's
//            own lesson (the blink hint and the elite hint teach exactly this blink; once per save each): the full
//            pause attack.
//   Free     a press the GAME made free (BossEncounter / Planetfall / Liftoff / PortalArrival / OrbitSling / DronePicks /
//            ReviveOffer .FreePress): the ship is put where the finger is and is safe for the usual quarter second (the
//            pilot did not choose this freeze), but nothing is damaged and no x2 window opens.
//   Unpaid   no pause left, the once-a-second blink: a reposition and nothing else. No damage, no safe window, no x2.
//
// No damage cap and no boss i-frames are involved: a paid blink hits exactly as before.
public enum BlinkKind { Unpaid, Free, Paid }

public static class PauseBlink
{
    // The last blink movePlayer made, and how many of each (tests, diagnostics).
    public static BlinkKind Last { get; private set; } = BlinkKind.Paid;
    public static int PaidCount { get; private set; }
    public static int FreeCount { get; private set; }
    public static int UnpaidCount { get; private set; }

    // Pure: the kind of the blink being made on this press.
    //   pauseLeft      a pause (or STASIS free freeze) is in hand: score.Update will spend it on this press if it has not yet
    //   spentThisFrame score.Update already spent one on this very frame (script order; it may have been the last)
    //   gameFree       one of the game's own free presses holds
    //   hintFree       a first-time hint's self-pause holds (its blink is the lesson)
    //   perfect        the lift was a PERFECT PAUSE (PerfectPause.Armed)
    public static BlinkKind Classify(bool pauseLeft, bool spentThisFrame, bool gameFree, bool hintFree, bool perfect)
    {
        if (perfect || hintFree) return BlinkKind.Paid;
        if (gameFree) return BlinkKind.Free;
        return pauseLeft || spentThisFrame ? BlinkKind.Paid : BlinkKind.Unpaid;
    }

    public static bool Damages(BlinkKind kind) { return kind == BlinkKind.Paid; }
    public static bool Safe(BlinkKind kind) { return kind != BlinkKind.Unpaid; }

    // The game's own free presses (never a first-time hint's: see Classify).
    public static System.Func<bool> GameFreeOverride;   // tests / review stills: stand in for the game's state
    public static bool GameFreePress
    {
        get
        {
            if (GameFreeOverride != null) return GameFreeOverride();
            return BossEncounter.FreePress || Planetfall.FreePress || Liftoff.FreePress || PortalArrival.FreePress ||
                   OrbitSling.FreePress || DronePicks.FreePress || ReviveOffer.FreePress || BossSlowMo.Running;
        }
    }

    // movePlayer: the blink of this press, as the run stands right now.
    public static BlinkKind Current()
    {
        bool left = score.pauseCounter > 0 || AtomFusions.StasisFreeLeft > 0;
        return Classify(left, RunScore.PauseUsedThisFrame, GameFreePress, FirstTimeHints.FreePress, PerfectPause.Armed);
    }

    public static void Note(BlinkKind kind)
    {
        Last = kind;
        if (kind == BlinkKind.Paid) PaidCount++; else if (kind == BlinkKind.Free) FreeCount++; else UnpaidCount++;
    }

    public static void ResetCounts() { Last = BlinkKind.Paid; PaidCount = FreeCount = UnpaidCount = 0; }
}
