using UnityEngine;

// THE 3D FORMATIONS (partial of BossPatternRunner; user, 2026-11-28: "the bullets i want still be 2d art ... i meant the attack
// pattern to feel 3d"). The BULLETS are flat 2D sprites; the PATTERN is a rigid body of bullets turning in space -- a tilted
// hoop, a globe, a funnel, a knot, a cube -- whose points are PROJECTED onto the play plane (PatternMotion.Project):
//
//   body point q (unit-ish)  ->  spun `spin` deg/s about the body's own axis  ->  that axis leaned `tilt` degrees toward the
//   camera (tumbling `tiltRate` deg/s)  ->  scaled to the body's radius R(t) = orbitR + grow t (it starts small and far and
//   swells as it comes)  ->  perspective from `persp` u away (the near side wider and faster than the far side)
//
// and the body's centre flies the shot's own straight velocity down the lane. So the far side of a hoop crawls and bunches
// while its near side sweeps wide and fast, a globe's meridians cross, a funnel opens toward the ship: depth read from MOTION.
// The projected position IS the shot -- its path, its hit circle (the style's world radius, unchanged), the place the fairness
// tests and the guaranteed lane measure (BossPatternRunner.Fits flies the same PatternMotion before a shot is fired and drops
// it if it would cross the lane). The drawing only adds what the projection already says: a shot on the near side is drawn a
// little larger and in front, one on the far side at its authored size, a touch dimmer and behind (BossShotDepth) -- never
// smaller than authored, so no hit circle is ever larger than the art that carries it.
//
//   kind     the body                                                     who wears it
//   Ring3D   `count` points on a circle (a hoop; successive hoops a torus)  Void Archon, Iron Kraken
//   Globe    `count` Fibonacci-sphere points                                Hoarfrost Leviathan, Tempest Engine
//   Vortex   a stream wound round a widening cone (rotStep deg a shot)      Cinder Drake, Dune-Eater
//   Knot     a stream travelling a trefoil knot                             Bloom Queen
//   Cube     8 corners + 12 edge midpoints, tumbling on two axes            Void Archon
public sealed partial class BossPatternRunner
{
    const float GoldenRad = 2.3999632f;

    PMotion Body(PatternStream s, Vector3 q, float lane, float spinSign = 1f, float tiltSign = 1f) => new PMotion
    {
        kind = MotionKind.Spin3D, p0 = q, amp = s.orbitR * lane, grow = s.grow * lane, spin = s.spin * spinSign,
        tilt = s.tilt * tiltSign, tiltRate = s.tiltRate, persp = s.persp * lane,
    };

    // the cube's points: 8 corners on the unit sphere, then the middles of its 12 edges
    static readonly Vector3[] CubePoints = BuildCube();
    static Vector3[] BuildCube()
    {
        const float u = .57735027f;   // 1 / sqrt 3
        var pts = new Vector3[20];
        int n = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        int zeros = (x == 0 ? 1 : 0) + (y == 0 ? 1 : 0) + (z == 0 ? 1 : 0);
                        if (zeros == pass) pts[n++] = new Vector3(x * u, y * u, z * u);
                    }
        return pts;
    }

    // How many shots a volley of `s` is made of; `probe`: the points a STREAM's whole body is judged by (a turn of its cone, a
    // lap of its knot) when its course is chosen.
    const int ProbePoints = 8;
    int Points3D(PatternStream s, bool probe)
    {
        switch (s.kind)
        {
            case StreamKind.Ring3D: return Mathf.Clamp(s.count + 2 * Swell(s), 6, 32);
            case StreamKind.Globe: return Mathf.Clamp(s.count, 8, 32);
            case StreamKind.Cube: return s.count >= 20 ? 20 : 8;
            default: return probe ? ProbePoints : Mathf.Clamp(s.count + Swell(s), 1, 4);   // Vortex, Knot
        }
    }

    // The j-th of `n` shots of volley k: its point on the body, as the motion that flies it.
    PMotion Point3D(PatternStream s, int j, int n, int k, float lane, bool probe)
    {
        float dir = SpinDir(s);
        switch (s.kind)
        {
            case StreamKind.Ring3D:
            {
                // `mirror`: every other hoop leans the other way (two hoops make a gyroscope)
                float lean = s.mirror && (k & 1) == 1 ? -1f : 1f;
                float a = (360f * j / n + k * s.rotStep) * Mathf.Deg2Rad;
                return Body(s, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), lane, dir, lean);
            }
            case StreamKind.Globe:
            {
                float y = 1f - 2f * (j + .5f) / n, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = j * GoldenRad + k * s.rotStep * Mathf.Deg2Rad;
                return Body(s, new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)), lane, dir);
            }
            case StreamKind.Cube:
                return Body(s, CubePoints[j % CubePoints.Length], lane, dir);
            case StreamKind.Knot:
            {
                var m = Body(s, Vector3.zero, lane, dir);
                m.kind = MotionKind.Knot3D; m.hz = s.hz;
                m.phase = (probe ? 360f * j / n : s.phaseDeg + k * s.rotStep + 360f * j / n) * Mathf.Deg2Rad;
                return m;
            }
            default:   // Vortex
            {
                float a = (probe ? 360f * j / n : k * s.rotStep + 360f * j / n) * Mathf.Deg2Rad;
                return Body(s, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), lane, dir);
            }
        }
    }

    // THE BODY'S COURSE. A formation is one body: dropping the shots of it that would cross the guaranteed lane would leave a
    // ring with a bite out of it. Instead the whole body is steered PAST the lane: its centre takes the first of 0, +8, -8, +16
    // ... degrees off its line on which the most of its points clear the lane (all of them, whenever the lane leaves room beside
    // it). A hoop, globe or cube picks its course volley by volley; a stream (funnel, knot) keeps one course a bar, so the cone
    // or knot it is winding stays one shape. Whatever is still in the way after that is dropped shot by shot as ever (FireM):
    // the lane always wins.
    const int Courses = 13;
    const float CourseStep = 8f;
    readonly float[] courseDeg = new float[MaxStreams];
    readonly int[] courseBar = new int[MaxStreams];

    float Course3D(int i, PatternStream s, Vector2 from, int k, float lane)
    {
        bool stream = s.kind == StreamKind.Vortex || s.kind == StreamKind.Knot;
        if (stream && k > 0 && courseBar[i] == barIdx) return courseDeg[i];
        float h0 = s.baseDeg + BarSwing(s), best = Wrap(h0);
        int n = Points3D(s, stream), bestFit = -1;
        float scale = s.speed * emitSpeed * host.ShotSpeedScale;
        for (int d = 0; d < Courses && bestFit < n; d++)
        {
            float h = Wrap(h0 + ((d + 1) / 2) * CourseStep * ((d & 1) == 1 ? 1f : -1f));
            int fit = 0;
            for (int j = 0; j < n; j++) if (Fits(from, Heading(h) * scale, Point3D(s, j, n, k, lane, stream))) fit++;
            if (fit > bestFit) { bestFit = fit; best = h; }
        }
        courseDeg[i] = best; courseBar[i] = barIdx;
        return best;
    }

    void Emit3D(int i, PatternStream s, float ts, int k)
    {
        float lane = Lane;
        var from = Part(s, s.alternate ? k : 0);
        var v = Heading(Course3D(i, s, from, k, lane)) * s.speed;
        int n = Points3D(s, false);
        for (int j = 0; j < n; j++) FireM(i, from, v, Point3D(s, j, n, k, lane, false));
    }
}
