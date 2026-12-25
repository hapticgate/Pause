using System.Collections.Generic;
using UnityEngine;

// NOTHING OF THE WORLD LEFT COMES ALONG (player report: "the mines left behind, dusts, power ups etc are all still on
// screen"). Planetfall.ClearBoard calls Run on every way between worlds (a planetfall's commit and switch, the lift-off's
// take and swap, the orbit slingshot, a portal's world change), after the hazards, elites and hostile shots are gone:
//
//   star dust        on screen or already poured: hurries into the ship and is credited (MagnetPull.Rush); the pieces a
//                    pour still holds back are credited unbuilt (DustDrops.CreditHeld). Settle (the world change) collects
//                    at once whatever is still on its way.
//   one-off rewards  drone cores, the boss's drone, shot atoms: collected as if caught. A chest or vault still up (they are
//                    normally opened before the ship leaves: LandingGate) is opened without its animation.
//   other pickups    atoms, hearts, power-ups (refunds too): shrink and fade out, nothing paid.
//   the ship's own   attacks, mines, bullets, drone mines / missiles / traps / zones / pools / sentries, a power's black
//                    hole, decoy or burning ring: shrink and fade out. Charges, timers, drones, hearts, score and combos
//                    carry on.
//   the world's      rail mine lasers and bursts, field rocks, boulders, cannon shells, weather, friendly-fire bits.
//
// The real objects are gone on the frame Run is called; what fades for FadeSeconds is a pooled drawing of each
// (Ghost), so nothing collectible or deadly survives and nothing pops.
public static class BoardSweep
{
    public const float FadeSeconds = .25f;
    public const int MaxGhosts = 128;

    struct Fading { public SpriteRenderer sr; public Vector3 scale; public float alpha, age; public bool on; }
    static readonly Fading[] ghosts = new Fading[MaxGhosts];
    static Transform root;
    static readonly List<ClearTarget> targets = new List<ClearTarget>(512);
    static readonly List<SpriteRenderer> parts = new List<SpriteRenderer>(16);

    public static int Ghosts
    {
        get { int n = 0; if (root != null) for (int i = 0; i < MaxGhosts; i++) if (ghosts[i].on) n++; return n; }
    }

    // A drawing of `sr` as it is this frame, shrinking and fading where it stands.
    public static void Ghost(SpriteRenderer sr)
    {
        if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null || sr.color.a <= 0f) return;
        if (root == null)
        {
            root = new GameObject("~BoardSweep").AddComponent<BoardSweepFade>().transform;
            for (int i = 0; i < MaxGhosts; i++) ghosts[i] = default(Fading);
        }
        for (int i = 0; i < MaxGhosts; i++)
        {
            if (ghosts[i].on) continue;
            var g = ghosts[i].sr;
            if (g == null)
            {
                var go = new GameObject("~sweepGhost");
                go.transform.SetParent(root, false);
                g = go.AddComponent<SpriteRenderer>();
            }
            var from = sr.transform;
            g.transform.SetPositionAndRotation(from.position, from.rotation);
            g.transform.localScale = from.lossyScale;
            g.sprite = sr.sprite; g.color = sr.color; g.flipX = sr.flipX; g.flipY = sr.flipY;
            g.sortingLayerID = sr.sortingLayerID; g.sortingOrder = sr.sortingOrder; g.sharedMaterial = sr.sharedMaterial;
            g.enabled = true;
            ghosts[i] = new Fading { sr = g, scale = from.lossyScale, alpha = sr.color.a, on = true };
            return;
        }
    }

    // Every renderer of `go` (a pickup and its glow, a shot and its trail).
    public static void Ghost(GameObject go)
    {
        if (go == null) return;
        go.GetComponentsInChildren(false, parts);
        for (int i = 0; i < parts.Count; i++) Ghost(parts[i]);
        parts.Clear();
    }

    public static void StepGhosts(float dt)
    {
        if (dt <= 0f) return;
        for (int i = 0; i < MaxGhosts; i++)
        {
            if (!ghosts[i].on) continue;
            var f = ghosts[i];
            if (f.sr == null) { ghosts[i].on = false; continue; }
            f.age += dt;
            float k = 1f - f.age / FadeSeconds;
            if (k <= 0f) { f.sr.enabled = false; f.on = false; }
            else
            {
                f.sr.transform.localScale = f.scale * k;
                var c = f.sr.color; c.a = f.alpha * k; f.sr.color = c;
            }
            ghosts[i] = f;
        }
    }

    public static void Run()
    {
        if (buttonClicks.playerDied) return;
        var catcher = Object.FindFirstObjectByType<collisionDetection>();
        SweepPickups(catcher);
        DustDrops.CreditHeld(catcher);
        SweepShip(catcher);
        SweepWorld();
    }

    // The world is changing now: the dust still flying to the ship is collected on the spot.
    public static void Settle()
    {
        var pull = Object.FindFirstObjectByType<MagnetPull>();
        if (pull != null) pull.FinishRush();
    }

    static void SweepPickups(collisionDetection catcher)
    {
        var pull = catcher != null ? MagnetPull.Ensure(catcher.gameObject) : null;   // (before Rush: a new pull starts with none)
        MagnetPull.Rush();
        Rect view = ShipTargets.View();
        targets.Clear();
        targets.AddRange(ClearTarget.Live);
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled) continue;
            var go = t.gameObject;
            if (!go.CompareTag(ClearTarget.PickupTag)) continue;
            if (go.TryGetComponent(out PooledObject pooled) && (pooled.IsFree || pooled.IsPending)) continue;   // (already taken this frame)
            if (go.TryGetComponent(out DroneChestPickup box)) { box.Open(true); continue; }
            go.TryGetComponent(out Collider2D body);
            if (go.TryGetComponent(out DroneCorePickup _) || go.TryGetComponent(out DroneRewardPickup _) || go.TryGetComponent(out ShotAtomPickup _))
            {
                if (catcher != null && body != null)
                {
                    body.enabled = true;
                    catcher.CollectPickup(body);
                    ClearTarget.Release(go);   // (its destroy waits for the frame's end: never granted twice)
                }
                continue;
            }
            if (MagnetPull.IsDust(go))
            {
                bool poured = go.TryGetComponent(out DustPourPiece piece) && (piece.Pouring || piece.Lingering);
                bool managed = piece != null && piece.Managed;   // (no collider: DustField)
                if (pull != null && (body != null || managed) && (poured || view.Contains(go.transform.position)))
                {
                    if (poured) piece.SettleNow();
                    if (managed) piece.Catchable = true; else body.enabled = true;
                    pull.Latch(t);
                    continue;
                }
            }
            Ghost(go);
            if (body != null) body.enabled = false;
            ClearTarget.Release(go);
            Pooled.Remove(go);
        }
        targets.Clear();
    }

    static void SweepShip(collisionDetection catcher)
    {
        AttackPool.FadeAttacks();
        var bullets = FloatieBullets.All;
        for (int i = 0; i < bullets.Count; i++) if (bullets[i].Active) Ghost(bullets[i].gameObject);
        var runner = catcher != null ? catcher.GetComponent<ShipAttackRunner>() : null;
        if (runner != null) runner.StopAll();
        FloatieBullets.ReleaseAll();
        DroneMissiles.Fade();
        DroneMines.Fade();
        DroneAfflictions.Fade();
        RosterAttacks.ClearWorld();
        if (DroneForms.Current != null) DroneForms.Current.ClearWorld();
        var powers = catcher != null ? catcher.GetComponent<SecretPowerController>() : null;
        if (powers != null) powers.EndWorldEffects();
        DroneLookFx.Clear();
        FloatieFx.Clear();
    }

    static void SweepWorld()
    {
        RailMineLasers.Clear();
        var bursts = Object.FindObjectsByType<RailMineBurst>(FindObjectsSortMode.None);
        for (int i = 0; i < bursts.Length; i++) BossUtil.Kill(bursts[i].gameObject);
        SpaceAsteroidField.ClearAll();
        CoverBoulders.Clear();
        GroundCannons.ClearFire();
        WorldHazards.ClearAll();
        FriendlyFire.ClearPending();
        if (HazardRuntime.Instance != null) HazardRuntime.Instance.ClearAll();
    }
}

// Ticks the fading drawings; lives on their root (a scene load takes both).
public sealed class BoardSweepFade : MonoBehaviour
{
    void Update() { BoardSweep.StepGhosts(Time.deltaTime); }
}
