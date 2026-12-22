using UnityEngine;

// THE LEVEL-UP RESUME (user, Dec 21: "when the player is paused for level up, give invulnerability for .25 seconds just in case, and a
// shield burst to push everything away after the player selected").
//
// The pick popup freezes the world; once a card is taken (or the popup is closed another way: an offer skipped, a gift or vault collected)
// the world waits for the pilot's finger, and the press that flies on is the resume (DronePicks.TickFinger). On that frame:
//   1. SAFE        PlayerInvuln.BeginLevelUpSafe(): the ship cannot be hurt for SafeSeconds (0.25 s of real time of running frames;
//                  the frozen pick does not spend it, the resume slow-mo does not stretch it). Every hit path honours it
//                  (collisionDetection returns before any heart, ram or secret power), and the boss's HitInvulnerableSeconds stays 0.
//   2. BURST       the shield's own pixel ring (ShieldShockwaveFx, pale shield blue, drawn from the ship, ring only) grows to Radius, and
//                  every enemy, rock and mine inside it is shoved away from the hull (ShieldShockwave.Burst): the lane's
//                  mass and rail rules apply, elites in play are kicked, bosses and parked elites do not move. Hostile shots inside the
//                  ring are CLEARED (popped, like Shield Pulse), not pushed: a shot pushed outward would keep its aim and come back once
//                  the window closes, a cleared one cannot. Shots outside the ring are untouched. Pickups (dust, atoms) are never moved.
//                  It kills nothing, scores nothing, pays no dust and raises no achievement event.
// Nothing here allocates: the ring is the shield's prewarmed canvas and the shove list is a fixed array.
public static class LevelUpBurst
{
    public const float SafeSeconds = PlayerInvuln.LevelUpSafeSeconds;
    public const float Radius = 2.8f;                  // world units from the ship's centre (to a body's edge); the shield's own wave is 3.2
    public const float SoundVolume = .4f;              // the shield release's whoosh, a little under its own .7
    public static int Fired { get; private set; }
    public static int LastCleared { get; private set; }   // hostile shots popped by the last burst
    public static int LastMoved { get; private set; }     // bodies shoved / elites kicked by the last burst

    // The press that flies on after a pick (DronePicks.TickFinger).
    public static void OnResume()
    {
        if (buttonClicks.playerDied) return;
        var ship = EliteSystem.Player;
        if (ship == null) { var mover = Object.FindFirstObjectByType<movePlayer>(); ship = mover != null ? mover.transform : null; }   // (the elites' lookup is throttled)
        // like the shield's own wave: not in the tutorial or a world entry (the window still opens)
        if (startMenu.youAreInTutorial || WorldEntry.Active) { PlayerInvuln.BeginLevelUpSafe(); return; }
        Fire(ship);
    }

    public static void Fire(Transform ship)
    {
        PlayerInvuln.BeginLevelUpSafe();
        if (ship == null) return;
        Fired++;
        var hull = ship.GetComponent<SpriteRenderer>();
        float half = hull != null ? hull.bounds.extents.x : .3f;
        Vector2 at = ship.position;
        LastMoved = ShieldShockwave.Burst(at, half, Radius, hull != null ? hull.sortingLayerID : 0, (hull != null ? hull.sortingOrder : 0) + 3);
        LastCleared = HostileShots.ClearWithin(at, Radius);
        EnemyDeathAudio.PlayAuthored(ShieldShockwave.SoundKey, SoundVolume);
    }
}
