using UnityEngine;

// STAR DUST NEVER TOUCHES STAR DUST.
//
// Every piece of star dust is a trigger collider on a kinematic body, and so was every pair of them: the physics step
// found, kept and reported a contact for each two pieces that overlapped. Nothing reads those contacts -- the only
// trigger handlers in the game are the ship's (collisionDetection), the planet's and the portal's landing zones and the
// two off-screen sweepers -- but a fused squad in a crowd leaves thousands of pieces lying in heaps, and the pairs grow
// with the square of the heap: measured (PerfScenarioRunner, PS_SCENARIO=dust), the contact search alone was half the
// frame.
//
// Star dust lives on its own layer, which does not collide with itself. Every other pair is untouched: the ship still
// catches dust, queries with no layer mask (the pause line, the blink's blast, the autopilot) still see it, and every
// camera draws it (PerfPassTest pins all of it).
public static class DustPhysics
{
    public const int Layer = 9;
    public const string LayerName = "Dust";

    static bool applied;

    // The project's collision matrix already holds it (ProjectSettings/Physics2DSettings.asset); this makes sure of it
    // before anything is spawned, whatever a stale settings file says.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Apply()
    {
        Physics2D.IgnoreLayerCollision(Layer, Layer, true);
        applied = true;
    }

    // A piece of star dust as it is built (pooled pieces keep the layer for good).
    public static void Put(GameObject go)
    {
        if (!applied) Apply();
        if (go != null && go.layer != Layer) go.layer = Layer;
    }
}
