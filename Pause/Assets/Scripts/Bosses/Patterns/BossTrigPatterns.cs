using UnityEngine;

// THE TRIG LIBRARY (partial of BossPatternRunner): the parametric bullet-hell streams added on top of the signature library --
// golden-angle spirals, spirographs, Lissajous weaves, breathing rings, forking shots, mirror-symmetric claws and double
// helices. They are signature streams like the others (BossPatternRunner.IsSignature): every shot leaves a muzzle, flies a
// PatternMotion the sim flies too, and is dropped before it is fired if it would cross the guaranteed lane (FireM / Fits).
//
//   kind     the maths                                                                     who wears it
//   Phyllo   heading_n = n * 137.508 deg (the golden angle), constant speed                Bloom Queen, Tempest Engine, Dune-Eater
//   Spiro    rotating arms + an epicycle r (cos wt, sin wt) on every shot: a trochoid      Void Archon, Iron Kraken
//   Lissa    offset (A sin(wt + phi), A g sin(k wt)), phi stepping volley by volley        Void Archon, Iron Kraken, Tempest Engine
//   Pulse    a gapped ring whose radius is v t + A sin(wt): it breathes; squashed = tilted Hoarfrost Leviathan, Iron Kraken
//   Fork     a fan whose shots snap +-a at t1 and +-a/2 at 2 t1: a binary tree             Hoarfrost Leviathan, Bloom Queen, Tempest Engine
//   Hook     two mirrored fans splayed outward that curve back in (turnDeg deg/s)          Bloom Queen, Cinder Drake, Dune-Eater
//   Helix    two arm sets at +theta and -theta about straight down (mirror images)         Void Archon
//
// THE BEAT (BossPatternRunner.BeatContext*): a stream's volleys already land on the song's grid (StepBeats). On top of that a trig
// stream SWELLS on the bar line (`swell` more shots; on every beat of a drop / peak), TURNS bar by bar (`barTurn`) and may
// reverse its spin each bar (`barFlip`). With no song the same shapes are counted on the nominal half-second beat.
//
// DEPTH (drawing only): each shot carries a depth phase (its place round the ring, its strand of the helix, its arm), so the
// renderer (BossShotDepth) can swing it toward and away from the camera; the path and the hitbox never leave the plane.
public sealed partial class BossPatternRunner
{
    public const float GoldenDeg = 137.50776f;
    float depthPhase;

    int Swell(PatternStream s) => downbeat || hot ? s.swell : 0;
    // a heading that keeps turning bar after bar (rotating shapes) ...
    float BarSpin(PatternStream s) => s.barTurn * barIdx;
    // ... or swings centre, one side, centre, the other (shapes that must stay pointed down the lane)
    float BarSwing(PatternStream s) => s.barTurn * Mathf.Sin(barIdx * 1.5707963f);
    float SpinDir(PatternStream s) => s.barFlip && (barIdx & 1) == 1 ? -1f : 1f;

    static float LissaOff(PatternStream s, int j, int c) => c == 1 ? 0f : -s.spread * .5f + s.spread * j / (c - 1);

    static PMotion LissaMotion(PatternStream s, int k, int j, int c, float lane) => new PMotion
    {
        kind = MotionKind.Lissa, amp = s.amp * lane, hz = s.hz, a = Mathf.Max(.1f, s.petals), b = s.gain,
        phase = (s.phaseDeg + k * s.rotStep + j * 360f / c) * Mathf.Deg2Rad,
    };

    void EmitTrig(int i, PatternStream s, float ts, int k)
    {
        int extra = BossPatternScaling.ExtraArms;
        float lane = Lane;
        switch (s.kind)
        {
            case StreamKind.Phyllo:
            {
                var from = Part(s, 0);
                int c0 = Mathf.Clamp(s.count, 1, 6);
                int c = Mathf.Min(8, c0 + extra + Swell(s));
                for (int j = 0; j < c; j++)
                {
                    // the swell's extra seeds sit half a golden step off the head's own sequence
                    float n = j < c0 ? k * c0 + j : k * c0 + (j - c0) + .5f;
                    float h = s.baseDeg + BarSpin(s) + n * GoldenDeg;
                    if (Mathf.Sin(h * Mathf.Deg2Rad) > -.15f) continue;
                    depthPhase = n * 2.3999632f;
                    FireM(i, from, Heading(h) * s.speed, default);
                }
                break;
            }
            case StreamKind.Spiro:
            {
                var from = Part(s, 0);
                float theta = s.baseDeg + BarSpin(s) + SpinDir(s) * s.spin * ts;
                int arms = Mathf.Clamp(s.count + extra + Swell(s), 2, 6);
                for (int a = 0; a < arms; a++)
                {
                    float h = theta + a * 360f / arms;
                    if (Mathf.Sin(h * Mathf.Deg2Rad) > -.15f) continue;
                    var m = new PMotion
                    {
                        kind = MotionKind.Epi, amp = s.amp * lane, hz = s.hz, a = (a & 1) == 0 ? 1f : -1f,
                        phase = s.phaseDeg * Mathf.Deg2Rad + a * Mathf.PI,
                    };
                    depthPhase = a * Mathf.PI;
                    FireM(i, from, Heading(h) * s.speed, m);
                }
                break;
            }
            case StreamKind.Lissa:
            {
                var from = Part(s, s.alternate ? k : 0);
                int c = Mathf.Clamp(s.count + Swell(s), 1, 6);
                float h0 = s.baseDeg + BarSwing(s);
                // like the sine weave, the ribbon BENDS ROUND the safe lane: the first of 0, +10, -10, +20 ... degrees off its line
                // for which every shot of the volley clears the lane; none: the volley is skipped (the lane wins)
                for (int d = 0; d < 9; d++)
                {
                    float hh = h0 + ((d + 1) / 2) * 10f * ((d & 1) == 1 ? 1f : -1f);
                    bool ok = true;
                    for (int j = 0; j < c && ok; j++)
                        ok = Fits(from, Heading(Wrap(hh + LissaOff(s, j, c))) * (s.speed * emitSpeed * host.ShotSpeedScale), LissaMotion(s, k, j, c, lane));
                    if (!ok) continue;
                    for (int j = 0; j < c; j++)
                    {
                        var m = LissaMotion(s, k, j, c, lane);
                        depthPhase = m.phase;
                        FireRaw(i, from, Heading(Wrap(hh + LissaOff(s, j, c))) * s.speed, m);
                    }
                    break;
                }
                break;
            }
            case StreamKind.Pulse:
            {
                var from = Part(s, 0);
                float g = HaloGap(s, k);
                int c = Mathf.Min(BossPatternScaling.RingCap, BossPatternScaling.Count(Mathf.Max(8, s.count)) + 2 * Swell(s));
                float turn = BarSpin(s) + ((k & 1) == 1 ? 180f / c : 0f);   // every other ring sits in the last one's spaces
                var m = new PMotion { kind = MotionKind.Surge, amp = s.amp * lane, hz = s.hz, phase = s.phaseDeg * Mathf.Deg2Rad };
                for (int j = 0; j < c; j++)
                {
                    float h = -90f + turn + 360f * j / c;
                    if (Mathf.Sin(h * Mathf.Deg2Rad) > -.1f) continue;
                    if (Mathf.Abs(Mathf.DeltaAngle(h, g)) < s.gap * .5f) continue;
                    var v = Heading(h) * s.speed;
                    v.y *= Mathf.Clamp(s.squash, .4f, 1f);
                    depthPhase = h * Mathf.Deg2Rad;
                    FireM(i, from, v, m);
                }
                break;
            }
            case StreamKind.Fork:
            {
                var from = Part(s, s.alternate ? k : 0);
                int c = Mathf.Clamp(s.count + Swell(s), 1, 6);
                float h0 = s.baseDeg + BarSwing(s) + s.amp * ((k & 1) == 0 ? 1f : -1f);
                int leaves = s.burst >= 4 ? 4 : 2;
                for (int j = 0; j < c; j++)
                {
                    float off = c == 1 ? 0f : -s.spread * .5f + s.spread * j / (c - 1);
                    for (int l = 0; l < leaves; l++)
                    {
                        var m = new PMotion
                        {
                            kind = MotionKind.Fork, delay = s.turnSeconds, sec = leaves == 4 ? s.turnSeconds : 0f,
                            a = ((l & 1) == 0 ? .5f : -.5f) * s.turnDeg, b = leaves == 4 ? ((l & 2) == 0 ? .25f : -.25f) * s.turnDeg : 0f,
                        };
                        depthPhase = l * 1.5707963f;
                        FireM(i, from, Heading(h0 + off) * s.speed, m);
                    }
                }
                break;
            }
            case StreamKind.Hook:
            {
                int nparts = Mathf.Min(2, PartCount(s));
                int c = Mathf.Clamp(s.count + Swell(s), 1, 6);
                int c0 = Mathf.Max(1, s.count);
                float h0 = s.baseDeg + BarSwing(s);
                for (int side = -1; side <= 1; side += 2)
                {
                    var from = nparts == 2 ? Part(s, side < 0 ? 0 : 1) : Part(s, 0);
                    for (int j = 0; j < c; j++)
                    {
                        // (the swell widens the claw at the authored pitch between its talons)
                        float splay = s.angle + (c0 == 1 ? s.spread * j : s.spread * j / (c0 - 1));
                        var m = new PMotion { kind = MotionKind.Curve, a = -side * s.turnDeg, sec = s.turnSeconds, b = s.gain, delay = s.holdSeconds };
                        depthPhase = j * .7f + (side > 0 ? Mathf.PI : 0f);
                        FireM(i, from, Heading(h0 + side * splay) * s.speed, m);
                    }
                }
                break;
            }
            case StreamKind.Helix:
            {
                int nparts = Mathf.Min(2, PartCount(s));
                // a pendulum (angle > 0: the strands cross and re-cross straight down) or a steady spin
                float th = s.angle > 0f
                    ? s.angle * Mathf.Sin(ts / Mathf.Max(.1f, s.period) * 6.2831853f) * SpinDir(s)
                    : SpinDir(s) * s.spin * ts + BarSpin(s);
                int arms = Mathf.Clamp(s.count + extra, 1, 4);
                for (int set = 0; set < 2; set++)
                {
                    var from = nparts == 2 ? Part(s, set) : Part(s, 0);
                    float sgn = set == 0 ? 1f : -1f;
                    for (int a = 0; a < arms; a++)
                    {
                        float h = s.baseDeg + sgn * (th + a * s.armDeg);
                        if (Mathf.Sin(h * Mathf.Deg2Rad) > -.15f) continue;
                        depthPhase = set * Mathf.PI + a * 1.5707963f;
                        FireM(i, from, Heading(h) * s.speed, s.amp > 0f ? Sway(s, s.phaseDeg + set * 180f) : default);
                    }
                }
                // the bar line's rung: a short fan straight down between the strands
                int rung = Swell(s);
                if (rung > 0)
                {
                    var from = Part(s, k);
                    for (int j = 0; j < rung; j++)
                    {
                        float off = rung == 1 ? 0f : -s.spread * .5f + s.spread * j / (rung - 1);
                        depthPhase = 1.5707963f;
                        FireM(i, from, Heading(s.baseDeg + off) * (s.speed * .85f), default);
                    }
                }
                break;
            }
        }
    }
}
