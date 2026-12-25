using UnityEngine;

// GATHERING STAR DUST (user, 2026-12-22: "have it come to player slowly and follow the player so the player can go gather them
// and they follow the player slowly until absorbed if within pick up range"). The ship's reach (DustReach.Radius) no longer
// yanks dust in with a stateless pull: the first moment a piece is inside the reach it LATCHES, and from then on it follows the
// hull -- wherever the hull goes, however far it gets -- at a deliberate pace until the hull's own catch (ShipHitbox) absorbs it.
//
//   PACE     the speed a piece wants is DesiredSpeed: a little over MinSpeed close in, MaxSpeed from a few units out, so a piece
//            1.2 u away arrives in about 0.6 s and one 15 u away (the near-screen tiers) in about a second and a half.
//            The velocity eases toward it (EaseSeconds), so a piece never snaps: it gathers pace, and swings round when the ship
//            moves. MaxSpeed is below the ship's lateral glide (movePlayer.GlideMaxSpeed 60 u/s) and its usual flicks, so a
//            ship that moves away outruns the string and a still ship collects it promptly.
//   SWARM    every piece has a seed: +-25% on its speed and its ease, and a gentle sideways sway that fades out as it closes, so a
//            spill strings out behind the ship as a loose swarm instead of one clump.
//   KEEPS    a latched piece does not age (DustPourPiece: no linger clock, no blink) and does not scroll (its mover is held off
//            like a magnet's); it is not lost to the board's scroll, a boss lock or a world change: Rush (called when the board
//            is cleared for a planetfall or a world change) hurries every latched piece in, and what has not arrived by
//            RushSeconds is collected on the spot.
// Pure and allocation-free: Step moves a point; MagnetPull.AmbientStep walks ClearTarget's registry and calls it.
public static class DustGather
{
    public const float MinSpeed = 1.5f;      // u/s wanted at the hull
    public const float SpeedPerUnit = 2.2f;  // u/s more for every unit of distance ...
    public const float MaxSpeed = 16f;       // ... up to this
    public const float EaseSeconds = .5f;   // time constant of the velocity easing
    public const float Spread = .25f;        // +- share of pace / ease a piece's seed moves
    public const float SwayAmp = 1.6f;       // u/s sideways at most
    public const float SwayHz = 1.1f;        // sway cycles a second (x .8 .. 1.2 by seed)
    public const float SwayFadeIn = .5f, SwayFadeOver = 2f;   // the sway is nothing within SwayFadeIn of the hull, full SwayFadeOver further out
    public const float LateralEase = .08f;   // time constant that damps the sideways speed close to the hull (no slingshot past it)
    public const float MaxStep = .05f;       // longest step taken (a hitch never throws a piece)

    // THE RUSH (the board is cleared: planetfall, world change): every latched piece flies in this much faster and this much
    // sooner, and is collected on the spot after RushSeconds.
    public const float RushSpeedMul = 2.4f, RushMaxSpeed = 36f, RushEaseSeconds = .12f, RushSeconds = 1.5f;

    // A seed in [0,1) for a piece (stable for the piece, different between pieces).
    public static System.Func<int, float> SeedOverride;   // tests: two flights that must match (instance ids differ)
    public static float SeedFor(int id)
    {
        if (SeedOverride != null) return SeedOverride(id);
        uint x = (uint)id * 2654435761u;
        x ^= x >> 15; x *= 2246822519u; x ^= x >> 13;
        return (x & 0xFFFFFFu) / 16777216f;
    }

    // The speed a piece `dist` from the hull wants (u/s).
    public static float DesiredSpeed(float dist, float seed, bool rush)
    {
        float v = Mathf.Min(MaxSpeed, MinSpeed + SpeedPerUnit * Mathf.Max(0f, dist)) * (1f + Spread * (2f * seed - 1f));
        return rush ? Mathf.Min(RushMaxSpeed, v * RushSpeedMul) : v;
    }

    // One step of a piece at `pos` with velocity `vel` toward `target`. Returns its new position (the target itself when this
    // step would reach or pass it). `age`: seconds since it latched (the sway's clock).
    public static Vector2 Step(ref Vector2 vel, Vector2 pos, Vector2 target, float seed, float age, float dt, bool rush)
    {
        if (dt <= 0f) return pos;
        if (dt > MaxStep) dt = MaxStep;
        Vector2 to = target - pos;
        float dist = to.magnitude;
        if (dist < .0001f) { vel = Vector2.zero; return target; }
        Vector2 dir = to / dist;
        float want = DesiredSpeed(dist, seed, rush);
        Vector2 desired = dir * want;
        if (!rush)
        {
            float fade = Mathf.Clamp01((dist - SwayFadeIn) / SwayFadeOver);
            float hz = SwayHz * (.8f + .4f * Mathf.Repeat(seed * 7.31f, 1f));
            float sway = Mathf.Sin(age * hz * 6.2831853f + seed * 6.2831853f) * SwayAmp * fade;
            desired += new Vector2(-dir.y, dir.x) * sway;
        }
        float ease = (rush ? RushEaseSeconds : EaseSeconds) * (1f + Spread * (2f * seed - 1f));
        vel += (desired - vel) * (1f - Mathf.Exp(-dt / ease));
        if (!rush)
        {
            // within SwayFadeIn of the hull the sideways speed the sway left in the velocity is damped away quickly (it only eases
            // out slowly otherwise, and slings a piece past the hull and round it before it settles); the speed toward the hull is untouched
            float near = 1f - Mathf.Clamp01((dist - SwayFadeIn) / SwayFadeOver);
            if (near > 0f)
            {
                Vector2 side = vel - dir * Vector2.Dot(vel, dir);
                vel -= side * ((1f - Mathf.Exp(-dt / LateralEase)) * near);
            }
        }
        Vector2 step = vel * dt;
        if (Vector2.Dot(step, dir) >= dist) { vel = Vector2.zero; return target; }   // (arrived: never overshoots the hull)
        return pos + step;
    }
}
