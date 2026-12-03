using UnityEngine;

// THE GEOMETRY LIBRARY (partial of BossPatternRunner): signature streams whose shape is a piece of real maths -- number sequences,
// fractals and star polygons -- thrown in each boss's own style. Like every signature stream (IsSignature) a shot leaves a muzzle,
// flies a path the sim flies too, and is dropped before it is fired if it would cross the guaranteed safe lane (FireM / Fits): so
// however a sequence grows, the ship's rows keep a free run (BossSignatureTest.Fairness), and every count is capped.
//
//   kind         the maths                                                                                 who wears it
//   FiboRing     volley n is a fan of F(n mod count) shots (1, 1, 2, 3, 5, 8, 13), each turned by the golden angle   Bloom Queen, Dune-Eater
//   Factorial    volley n is n! shots (1, 2, 6, 24) -- or petals^n when petals >= 2 (1, 2, 4, 8, 16) -- capped at `burst`, aimed  Bloom Queen, Cinder Drake
//   Star         the star polygon {count/petals}: `burst` shots on each of its edges, expanding as one rigid star, turning   Void Archon, Hoarfrost Leviathan
//   Sierpinski   volley r is row r (mod 2^count) of Pascal's triangle mod 2: a shot where C(r, j) is odd (j & (r - j) == 0)  Hoarfrost Leviathan, Tempest Engine
//   PrimeRow     a fan whose shots stand at the primes of a sliding window: the gaps between them are the prime gaps        Cinder Drake, Tempest Engine
//   Interfere    two rings, one from each muzzle, whose speeds ripple 1 + gain cos(petals theta +- phase): a moire of two sources  Void Archon, Iron Kraken
//   LogSpiral    `count` arms of `burst` shots on the equiangular spiral r = e^(b theta) (outer / inner = gain), winding each volley  Iron Kraken, Dune-Eater
//
// THE BEAT: the volleys land on the song's grid like every signature stream; `swell` adds shots on the bar line, `barTurn` turns the
// shape bar by bar, `barFlip` reverses its winding.
public sealed partial class BossPatternRunner
{
    public static bool IsGeometry(StreamKind k) => k >= StreamKind.FiboRing && k <= StreamKind.LogSpiral;

    // ---- the sequences (pure: the tests check them against the maths) ----
    public static int Fibonacci(int n)
    {
        int a = 1, b = 1;
        for (int i = 0; i < n; i++) { int c = a + b; a = b; b = c; }
        return a;   // F(0) = F(1) = 1, 2, 3, 5, 8, 13 ...
    }

    // n! (or ratio^n when ratio >= 2), never more than `cap`.
    public static int GrowthCapped(int n, float ratio, int cap)
    {
        long v = 1;
        for (int i = 1; i <= n && v < cap; i++) v *= ratio >= 2f ? Mathf.RoundToInt(ratio) : i + 1;
        return (int)System.Math.Min(cap, v);
    }

    // Pascal's triangle mod 2: is C(r, j) odd? (Lucas: exactly when j's bits are a subset of r's)
    public static bool PascalOdd(int r, int j) => j >= 0 && j <= r && (j & (r - j)) == 0;

    public static readonly int[] Primes = { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71, 73, 79, 83, 89, 97, 101, 103, 107, 109, 113 };

    void EmitGeometry(int i, PatternStream s, float ts, int k)
    {
        int extra = BossPatternScaling.ExtraArms;
        switch (s.kind)
        {
            case StreamKind.FiboRing:
            {
                var from = Part(s, s.alternate ? k : 0);
                int terms = Mathf.Clamp(s.count, 3, 8);
                int c = Mathf.Min(16, Fibonacci(k % terms) + Swell(s) + extra);
                float step = s.spread / Mathf.Max(1, c);
                float turn = (k * GoldenDeg) % step;   // each ring sits a golden step off the one before
                for (int j = 0; j < c; j++)
                {
                    float h = s.baseDeg + BarSwing(s) - s.spread * .5f + step * (j + .5f) + turn - step * .5f;
                    FireM(i, from, Heading(Wrap(h)) * s.speed, default);
                }
                break;
            }
            case StreamKind.Factorial:
            {
                var from = Part(s, s.alternate ? k : 0);
                int terms = Mathf.Clamp(s.count, 2, 6);
                int c = Mathf.Min(Mathf.Clamp(s.burst, 1, 16), GrowthCapped(k % terms, s.petals, s.burst) + Swell(s) + extra);
                float aim = AimDeg(from, host.Player) + BarSwing(s);
                float spreadNow = Mathf.Min(s.spread, s.amp * (c - 1));
                for (int j = 0; j < c; j++)
                {
                    float off = c == 1 ? 0f : -spreadNow * .5f + spreadNow * j / (c - 1);
                    FireM(i, from, Heading(Wrap(aim + off)) * s.speed, default);
                }
                break;
            }
            case StreamKind.Star:
            {
                var from = Part(s, s.alternate ? k : 0);
                int n = Mathf.Clamp(s.count, 5, 9), step = Mathf.Clamp(Mathf.RoundToInt(s.petals), 2, n / 2);
                int per = Mathf.Clamp(s.burst + (Swell(s) > 0 ? 1 : 0), 1, 5);
                float rot = s.baseDeg + BarSpin(s) + SpinDir(s) * k * s.rotStep;
                for (int m = 0; m < n; m++)
                {
                    var a = Heading(rot + m * 360f / n);
                    var b = Heading(rot + ((m + step) % n) * 360f / n);
                    for (int q = 0; q < per; q++)
                    {
                        var p = Vector2.Lerp(a, b, q / (float)per);   // the star's outline, as a velocity: it expands as one star
                        if (p.y > -.12f) continue;                    // the downward half (the rest would leave the top of the screen)
                        // (the radius is eased .45 + .55 r so the star's inner corners never crawl: the shape keeps its points)
                        float r = p.magnitude;
                        FireM(i, from, p / Mathf.Max(.01f, r) * (s.speed * (.45f + .55f * r)), default);
                    }
                }
                break;
            }
            case StreamKind.Sierpinski:
            {
                var from = Part(s, s.alternate ? k : 0);
                int rows = 1 << Mathf.Clamp(s.count, 2, 4);
                int r = k % rows;
                float centre = s.baseDeg + BarSwing(s);
                for (int j = 0; j <= r; j++)
                {
                    if (!PascalOdd(r, j)) continue;
                    FireM(i, from, Heading(Wrap(centre + (j - r * .5f) * s.amp)) * s.speed, default);
                }
                break;
            }
            case StreamKind.PrimeRow:
            {
                var from = Part(s, s.alternate ? k : 0);
                int c = Mathf.Clamp(s.count + Swell(s), 2, 10);
                int startIdx = (k * Mathf.Max(1, s.burst)) % (Primes.Length - c);
                int p0 = Primes[startIdx], pc = Primes[startIdx + c - 1];
                float centre = s.baseDeg + BarSwing(s);
                for (int j = 0; j < c; j++)
                {
                    float x = Primes[startIdx + j] - p0 - (pc - p0) * .5f;   // the gaps between shots are the prime gaps
                    FireM(i, from, Heading(Wrap(centre + x * s.amp)) * s.speed, default);
                }
                break;
            }
            case StreamKind.Interfere:
            {
                int c = Mathf.Min(BossPatternScaling.RingCap / 2, Mathf.Max(6, s.count) + extra * 2);
                for (int src = 0; src < 2; src++)
                {
                    var from = Part(s, src);
                    float phase = (src == 0 ? 1f : -1f) * k * s.rotStep + src * 180f;
                    for (int j = 0; j < c; j++)
                    {
                        float h = -165f + 150f * j / (c - 1);
                        float sp = s.speed * (1f + s.gain * Mathf.Cos((s.petals * (h + 90f) + phase) * Mathf.Deg2Rad));
                        FireM(i, from, Heading(h) * sp, default);
                    }
                }
                break;
            }
            case StreamKind.LogSpiral:
            {
                var from = Part(s, s.alternate ? k : 0);
                int arms = Mathf.Clamp(s.count + extra, 1, 4), per = Mathf.Clamp(s.burst, 3, 10);
                float wind = SpinDir(s) * (s.mirror && (k & 1) == 1 ? -1f : 1f);
                float lnG = Mathf.Log(Mathf.Max(1.2f, s.gain));
                float rot = s.baseDeg + BarSpin(s) + k * s.rotStep;
                for (int a = 0; a < arms; a++)
                    for (int j = 0; j < per; j++)
                    {
                        float u = j / (float)(per - 1);
                        float h = rot + a * 360f / arms + wind * u * s.amp;   // theta along the arm
                        if (Mathf.Sin(h * Mathf.Deg2Rad) > -.15f) continue;
                        float r = Mathf.Exp(lnG * (u - 1f));                 // r = e^(b theta): 1 / gain at the inner end, 1 at the outer
                        FireM(i, from, Heading(h) * (s.speed * r), default);
                    }
                break;
            }
        }
    }
}
