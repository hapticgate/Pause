using UnityEngine;

// PARAMETRIC SHOT MOTION (the bullet-pattern library's mover): a boss shot's path as a function of its age, so a pattern
// costs no per-bullet MonoBehaviour logic. BossProjectile.Step and PatternSim.Advance both call PatternMotion.Apply after the
// straight-line move, so the sim the tests measure flies the same paths as the game. Plain structs and maths: no allocation.
public enum MotionKind
{
    None,
    Sway,      // sine offset sideways of the heading (a weaving stream); a cos twin is the same with phase +90 / +180
    Bob,       // sine offset straight up and down (a wave wall: the row bobs in a travelling wave)
    Curve,     // the heading turns `a` deg/s for `sec` seconds (a tornado's swirl), speed x `b` over that time
    Accel,     // speed x 1 -> `a` over `sec` seconds (slow then fast)
    Orbit,     // a figure-8 round `anchor` for `sec` seconds, then released outward at speed `a`
    // ---- the trig library (BossTrigPatterns) ----
    Surge,     // sine offset ALONG the heading (amp u, hz): a ring that breathes out, back in, and out again
    Epi,       // an epicycle: the shot circles (amp u, hz, turning the way of `a`'s sign) about its straight line -- a trochoid / spirograph loop
    Lissa,     // a Lissajous offset: x = amp sin(hz t + phase), y = amp * b * sin(hz * a t)
    Fork,      // the heading snaps `a` degrees at the delay and `b` degrees `sec` seconds later (a lightning fork, a branching vine)
    // ---- the 3D formations (BossFormations3D): the shot is a point of a rigid body turning in space; its straight velocity moves
    // the body's centre, the motion adds the point's PROJECTED offset from that centre ----
    Spin3D,    // the fixed body point `p0` (unit-ish), body radius amp + grow t, spun `spin` deg/s about an axis leaning `tilt` (+ tiltRate t) deg, seen from `persp` u away
    Knot3D,    // as Spin3D, but the body point travels a trefoil knot (hz cycles a second, from `phase`)
}

public struct PMotion
{
    public MotionKind kind;
    public float amp;          // sway / bob: u. orbit: radius u
    public float hz;           // cycles a second
    public float phase;        // radians
    public float sec;          // curve / accel: how long it lasts. orbit: seconds held before release
    public float delay;        // seconds before the motion starts (a deploying shot's spray)
    public float a, b;         // see MotionKind
    public Vector2 anchor;     // orbit centre
    public Vector2 last;       // state: the offset already applied
    public float mult;         // state: accel's multiplier so far
    // the 3D formations
    public Vector3 p0;         // the shot's point on its body (body space, about unit length)
    public float grow;         // the body's radius grows this many u a second
    public float spin;         // degrees a second about the body's own axis
    public float tilt, tiltRate;   // degrees the axis leans toward the camera, and how fast that lean turns
    public float persp;        // the camera's distance (u); 0 = orthographic
    public float z;            // state: the point's depth now, -1 (far side) .. 1 (near side): the drawing reads it (BossShotDepth)

    public bool Active => kind != MotionKind.None;
}

public static class PatternMotion
{
    public const float RampSeconds = .45f;   // a sway / bob eases in over this long, so a shot leaves its muzzle straight

    // Is a shot on this motion HELD inside the rails (its offset swings it back: a weave, a bob, a loop), or does it meet a rail
    // like a straight shot (its velocity carries it there: a curve, an accelerating fan, a surge, a fork, an epicycle; it splashes on the rail instead of sliding down it)?
    public static bool HeldInRails(MotionKind k) => k == MotionKind.Sway || k == MotionKind.Bob || k == MotionKind.Orbit || k == MotionKind.Lissa;

    // A shot of a 3D formation leaves play where its PROJECTED position meets a rail (its velocity is only its body's centre's).
    public static bool Is3D(MotionKind k) => k == MotionKind.Spin3D || k == MotionKind.Knot3D;

    // THE PROJECTION of the 3D formations: body point `q` at body radius `r`, the body spun `spinDeg` about its own (y) axis and
    // that axis leaned `tiltDeg` toward the camera (about x), seen from `persp` u in front of the play plane. Returns the offset
    // from the body's centre ON the play plane; `depth` is the point's depth, -1 (far side) .. 1 (near side). The near side is
    // drawn up to MaxNear times as far from the centre (and its neighbours) as the far side: perspective, bounded so no formation
    // can fling a shot.
    public const float MinFar = .72f, MaxNear = 1.45f;
    public static Vector2 Project(Vector3 q, float r, float spinDeg, float tiltDeg, float persp, out float depth)
    {
        float a = spinDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
        float x1 = q.x * ca + q.z * sa, z1 = -q.x * sa + q.z * ca;
        float b = tiltDeg * Mathf.Deg2Rad, cb = Mathf.Cos(b), sb = Mathf.Sin(b);
        float y2 = q.y * cb - z1 * sb, z2 = q.y * sb + z1 * cb;
        depth = Mathf.Clamp(z2, -1f, 1f);
        float f = persp > 0f ? Mathf.Clamp(persp / Mathf.Max(.1f, persp - z2 * r), MinFar, MaxNear) : 1f;
        return new Vector2(x1, y2) * (r * f);
    }

    static Vector2 Turn(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static float Ramp(float t) { float x = Mathf.Clamp01(t / RampSeconds); return x * x * (3f - 2f * x); }

    // One step: `p` is the position after the straight move, `v` the velocity, `age` the shot's age after this step.
    // Returns true when `v` changed (the caller turns the art).
    public static bool Apply(ref PMotion m, ref Vector2 p, ref Vector2 v, float age, float dt)
    {
        float t = age - m.delay;
        if (m.kind == MotionKind.None || t <= 0f) return false;
        switch (m.kind)
        {
            case MotionKind.Sway:
            case MotionKind.Bob:
            {
                float off = m.amp * Ramp(t) * Mathf.Sin(6.2831853f * m.hz * t + m.phase);
                Vector2 axis;
                if (m.kind == MotionKind.Bob) axis = Vector2.up;
                else
                {
                    float sp = v.magnitude;
                    axis = sp > 1e-4f ? new Vector2(-v.y, v.x) / sp : Vector2.right;
                }
                var now = axis * off;
                p += now - m.last;
                m.last = now;
                return false;
            }
            case MotionKind.Surge:
            {
                float off = m.amp * Ramp(t) * Mathf.Sin(6.2831853f * m.hz * t + m.phase);
                float sp = v.magnitude;
                var now = (sp > 1e-4f ? v / sp : Vector2.down) * off;
                p += now - m.last;
                m.last = now;
                return false;
            }
            case MotionKind.Epi:
            {
                float th = (m.a < 0f ? -1f : 1f) * 6.2831853f * m.hz * t + m.phase;
                var now = new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (m.amp * Ramp(t));
                p += now - m.last;
                m.last = now;
                return false;
            }
            case MotionKind.Lissa:
            {
                float w = 6.2831853f * m.hz * t, r = m.amp * Ramp(t);
                var now = new Vector2(r * Mathf.Sin(w + m.phase), r * m.b * Mathf.Sin(w * m.a));
                p += now - m.last;
                m.last = now;
                return false;
            }
            case MotionKind.Fork:
            {
                // m.mult counts the snaps made (0, 1, 2)
                bool turned = false;
                if (m.mult < .5f) { v = Turn(v, m.a); m.mult = 1f; turned = true; }
                if (m.mult < 1.5f && m.sec > 0f && t >= m.sec) { v = Turn(v, m.b); m.mult = 2f; turned = true; }
                return turned;
            }
            case MotionKind.Spin3D:
            case MotionKind.Knot3D:
            {
                var q = m.p0;
                if (m.kind == MotionKind.Knot3D)
                {
                    // the trefoil: (sin u + 2 sin 2u, cos u - 2 cos 2u, -sin 3u) / 3
                    float u = 6.2831853f * m.hz * t + m.phase;
                    q = new Vector3((Mathf.Sin(u) + 2f * Mathf.Sin(2f * u)) / 3f, (Mathf.Cos(u) - 2f * Mathf.Cos(2f * u)) / 3f, -Mathf.Sin(3f * u) / 3f);
                }
                var now = Project(q, m.amp * Ramp(t) + m.grow * t, m.spin * t, m.tilt + m.tiltRate * t, m.persp, out m.z);
                p += now - m.last;
                m.last = now;
                return false;
            }
            case MotionKind.Curve:
            {
                if (t - dt >= m.sec) return false;
                float ease = Mathf.Clamp01((m.sec - t) / .3f);
                float turn = m.a * dt * ease * Mathf.Deg2Rad;
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                v = new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
                if (m.b > 0f && m.b != 1f && m.sec > 0f) v *= Mathf.Pow(m.b, Mathf.Min(dt, m.sec) / m.sec);
                return true;
            }
            case MotionKind.Accel:
            {
                float x = Mathf.Clamp01(t / Mathf.Max(.05f, m.sec));
                float now = Mathf.Lerp(1f, m.a, x * x * (3f - 2f * x));
                float prev = m.mult <= 0f ? 1f : m.mult;
                if (Mathf.Abs(now - prev) > 1e-5f) v *= now / prev;
                m.mult = now;
                return true;
            }
            case MotionKind.Orbit:
            {
                if (t < m.sec)
                {
                    float th = 6.2831853f * m.hz * t + m.phase;
                    float r = m.amp * Ramp(t * 1.6f);
                    p = m.anchor + new Vector2(r * Mathf.Sin(th), r * m.b * Mathf.Sin(2f * th));
                    v = Vector2.zero;
                    return false;
                }
                var out_ = p - m.anchor;
                out_.y = -(Mathf.Abs(out_.y) + .45f * Mathf.Max(.2f, m.amp));
                v = out_.normalized * m.a;
                m.kind = MotionKind.None;
                return true;
            }
        }
        return false;
    }
}
