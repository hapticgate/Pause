using UnityEngine;

// NO SHIP LEAVES A WORLD WITH A BOX STILL CLOSED OR ITS REWARD STILL WAITING. The last check before a planetfall commits,
// a lift-off takes the ship or a portal swallows it: a chest or vault still up is opened for the pilot and its rewards are
// shown first (DroneChestPickup.HoldsCommit), then the ship goes on -- if it is still there. A pilot who flies off the zone
// calls it off (flying in again asks again). The wait only counts while nothing is on screen, so reading a reward never
// runs it down; after DroneChestPickup.MaxHoldSeconds of nothing happening the ship goes anyway (no soft lock).
public struct LandingGate
{
    public const float Slack = .4f;   // how far past the zone the ship may sit and still be "there"
    Transform ship;
    float waited;
    bool waiting;

    public bool Waiting { get { return waiting; } }
    public Transform Ship { get { return ship; } }

    // True: go now. False: rewards first; keep asking (Retry, then TryPass again).
    public bool TryPass(Transform by)
    {
        if (waited >= DroneChestPickup.MaxHoldSeconds || !DroneChestPickup.HoldsCommit()) { waiting = false; waited = 0f; return true; }
        waiting = true;
        ship = by;
        return false;
    }

    // One running frame of a waiting gate: true when it should be tried again (the ship is still in the zone).
    public bool Retry(float dt, Vector2 zone, float reach)
    {
        if (!waiting) return false;
        if (ship != null && ((Vector2)ship.position - zone).magnitude > reach + Slack) { waiting = false; waited = 0f; return false; }
        if (!DroneChestPickup.OnScreen) waited += dt;
        return true;
    }
}
