// Keeps the real game's atoms apart: no two pickup atoms -- blue shield, red pause, violet capacitor
// (spawnGoodStuff) or green heal (HealAtomSpawner) -- are released within Gap seconds of each other.
//
// Why: the two spawners run independent timers, so nothing stopped them coming due together (the blue atom's
// end-of-level guarantee, the green atom's first chance and the capacitor's first one all land near 60 s of flight;
// AtomSpacingTest).
//
// An atom that comes due inside the gap simply waits (its timer stays run out) and goes as soon as the gap has
// passed; budgets and delays are otherwise untouched. The clock is spawnGoodStuff's: it ticks on running spawn
// frames only, so a pause, a planetfall's descent or a lift-off doesn't count. The boss fight's three free-shot
// atoms (BossFreeShotAtoms) are spaced too. Star dust is not an atom and is not spaced.
public static class AtomSpacing
{
    public const float Gap = 4f;

    static float since = Gap;

    // Has the gap since the last atom passed?
    public static bool Ready => since >= Gap;
    public static float SinceLast => since;

    // spawnGoodStuff, each running spawn frame.
    public static void Tick(float dt) { if (dt > 0f) since += dt; }

    // An atom just went out.
    public static void Released() { since = 0f; }

    // A new run (spawnGoodStuff.Start): the first atom needn't wait.
    public static void Reset() { since = Gap; }
}
