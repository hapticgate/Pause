using UnityEngine;

// THE RHYTHM LIBRARY (partial of BossPatternRunner): the FAST signature streams, counted in sixteenths of the boss song rather
// than in seconds. They are signature streams like the trig library's (BossPatternRunner.IsSignature): every shot leaves a
// muzzle, flies straight, and is dropped before it is fired if it would cross the guaranteed lane (FireM / Fits) -- so however
// fast the stream, the telegraphed lane is always a free run through it. docs/boss-rhythm-patterns.md.
//
//   kind      the shape                                                                     who wears it
//   Whirl     `count` arms stepping `rotStep` degrees a volley: a fast spiral whose pitch   Void Archon, Bloom Queen, Tempest Engine
//             is the song's (a sixteenth = one step, at any tempo); barFlip turns it back
//   FlipFan   a fan of `count` leaning `angle` degrees left, then right, then left ...      Bloom Queen, Cinder Drake, Dune-Eater
//   Stutter   an aimed fan on the `mask` sixteenths: each burst keeps its first hit's aim    Void Archon, Hoarfrost Leviathan, Iron Kraken,
//             and opens `amp` degrees a hit; `alternate` swaps the muzzle burst by burst     Tempest Engine
//   Sweep     a stream whose heading wipes `rotStep` degrees a volley across `spread` and    Hoarfrost Leviathan, Cinder Drake, Iron Kraken,
//             back, from the ship's side toward the lane (mirror: two, like scissors)        Dune-Eater
//
// THE BEAT. With the boss song playing a stream's volleys land on the song's sixteenth grid (StepBeats), and on top of that:
//   * `mask`   the sixteenths of the BAR the stream fires on (BossRhythm.Mask("xxx-----xxx-----")): the rests are part of the
//              pattern -- a stutter is its rests -- and they are the song's own bar, not the pattern's clock;
//   * `swell`  more shots on each bar line, and on every beat of a drop / peak (BossTrigPatterns.Swell);
//   * `crash`  a slow ring across the downward arc on a PHRASE line (every PhraseBars bars of the song): the big hit;
//   * barFlip / barTurn as in the trig library.
// With no song (the timed fallback, the tests) the same rhythm is counted on the stream's own volleys: sixteen to a bar.
//
// PAUSE. Nothing here keeps its own clock: a volley exists only when StepBeats (or the timed loop) asks for it. A freeze stops
// both; when the song has moved on meanwhile, StepBeats drops the sixteenths the game slept through (never a catch-up burst)
// and RhythmSkipped opens a fresh burst, so a stutter cut by a pause re-aims at where the ship is now.
public static class BossRhythm
{
    public const int Slots = 16;   // sixteenths in a bar of four

    // "x--x--x-x--x--x-" -> the bit mask of its hits (any character but '-', '.', ' ' is a hit); a short string repeats.
    public static int Mask(string pattern)
    {
        if (string.IsNullOrEmpty(pattern)) return 0;
        int m = 0;
        for (int n = 0; n < Slots; n++)
        {
            char c = pattern[n % pattern.Length];
            if (c != '-' && c != '.' && c != ' ') m |= 1 << n;
        }
        return m;
    }

    // Does a stream with this mask fire on the `slot`-th sixteenth of the bar? (0 = no mask: every sixteenth)
    public static bool Hits(int mask, int slot) => mask == 0 || ((mask >> (((slot % Slots) + Slots) % Slots)) & 1) != 0;

    // Hits a bar (16 with no mask).
    public static int HitsPerBar(int mask)
    {
        if (mask == 0) return Slots;
        int n = 0;
        for (int b = 0; b < Slots; b++) if (((mask >> b) & 1) != 0) n++;
        return n;
    }
}

public sealed partial class BossPatternRunner
{
    public const int PhraseBars = 4;   // a phrase of the song: the crash lands on its first bar line

    // Is `k` a stream of the rhythm library (the fast streams counted in sixteenths)?
    public static bool IsRhythm(StreamKind k) => k >= StreamKind.Whirl && k <= StreamKind.Sweep;

    int slot;                 // the sixteenth of the bar the volley being emitted falls on (0..15)
    bool phraseLine;          // ... and whether it is the first of a phrase
    readonly int[] tick = new int[MaxStreams];        // timed fallback: volleys counted (rests included), sixteen to a bar
    readonly int[] run = new int[MaxStreams];         // hits so far in the burst being fired (0: the next hit opens one)
    readonly int[] bursts = new int[MaxStreams];
    readonly float[] turnNow = new float[MaxStreams]; // a whirl's angle, a sweep's offset from straight down (degrees)
    readonly float[] turnDir = new float[MaxStreams];
    readonly float[] aimNow = new float[MaxStreams];  // the heading a stutter burst is locked on

    // (tests) where in the bar the last volley fell, and the guaranteed lane every signature stream leaves free
    public int Slot => slot;
    public bool OnPhraseLine => phraseLine;
    public float SafeLaneX(float patternSeconds) => CorrX(patternSeconds);
    public float SafeLaneHalf => corrHalf;

    void ResetRhythm()
    {
        slot = 0; phraseLine = false;
        for (int i = 0; i < MaxStreams; i++) { tick[i] = run[i] = bursts[i] = 0; turnNow[i] = turnDir[i] = aimNow[i] = 0f; }
        ResetSeal();
    }

    // The song's bar: `rel` beats past the map's first bar line, `inBar` of them into the current bar (BeatContextMusic).
    void RhythmContextMusic(double rel, int bar, double inBar)
    {
        slot = (int)(System.Math.Round(inBar / GridBeats) % BossRhythm.Slots);
        long barNo = (long)System.Math.Floor(rel / bar + 1e-6);
        phraseLine = downbeat && ((barNo % PhraseBars) + PhraseBars) % PhraseBars == 0;
    }

    // The timed fallback counts the stream's own volleys as sixteenths (sixteen to a bar, the first on a phrase line). Returns
    // true when this one is a rest.
    bool RhythmRestTimed(int i, PatternStream s)
    {
        int t = tick[i]++;
        slot = t % BossRhythm.Slots;
        barIdx = t / BossRhythm.Slots;
        downbeat = slot == 0;
        hot = false;
        phraseLine = downbeat && barIdx % PhraseBars == 0;
        return RhythmRest(i, s);
    }

    bool RhythmRest(int i, PatternStream s)
    {
        if (BossRhythm.Hits(s.mask, slot)) return false;
        run[i] = 0;   // the burst is over
        return true;
    }

    void RhythmSkipped(int i) { run[i] = 0; }

    // A shot down the lane side of the boss: nothing is fired upward or along the boss's own row.
    bool Down(int i, Vector2 from, float deg, float speed)
    {
        if (Mathf.Sin(deg * Mathf.Deg2Rad) > -.15f) return false;
        FireM(i, from, Heading(deg) * speed, default);
        return true;
    }

    void StartSweep(int i, PatternStream s)
    {
        // from the rail on the ship's side, toward the middle: the curtain drives the ship to the lane, then passes over it
        turnDir[i] = host.Player.x >= 0f ? -1f : 1f;
        turnNow[i] = -turnDir[i] * SweepLimit(s);
    }

    static float SweepLimit(PatternStream s) => Mathf.Clamp(s.spread * .5f, 1f, 75f);

    void PlanRhythm(int i, PatternStream s, Vector2 from, float tell)
    {
        if (s.kind == StreamKind.Stutter)
        {
            host.Mark(from, from + Heading(AimDeg(from, host.Player)) * 7f, .09f, tell);
            return;
        }
        StartSweep(i, s);
        host.Mark(from, from + Heading(s.baseDeg + turnNow[i]) * 7f, .09f, tell);
        if (s.mirror)
        {
            var other = PartCount(s) >= 2 ? Part(s, 1) : from;
            host.Mark(other, other + Heading(s.baseDeg - turnNow[i]) * 7f, .09f, tell);
        }
    }

    void EmitRhythm(int i, PatternStream s, float ts, int k)
    {
        int extra = BossPatternScaling.ExtraArms;
        switch (s.kind)
        {
            case StreamKind.Whirl:
            {
                var from = Part(s, s.alternate ? k : 0);
                if (k > 0) turnNow[i] += SpinDir(s) * s.rotStep;
                int arms = Mathf.Clamp(s.count + extra, 1, 6);
                float theta = s.baseDeg + turnNow[i], pitch = 360f / arms;
                for (int a = 0; a < arms; a++) Down(i, from, theta + a * pitch, s.speed);
                // the bar line (every beat of a drop): slower arms in the spaces of the first
                int more = Swell(s);
                for (int a = 0; a < arms && more > 0; a++)
                    if (Down(i, from, theta + (a + .5f) * pitch, s.speed * .8f)) more--;
                break;
            }
            case StreamKind.FlipFan:
            {
                var from = Part(s, s.alternate ? k : 0);
                int c0 = Mathf.Max(2, s.count), c = Mathf.Min(8, c0 + Swell(s));
                float pitch = s.spread / (c0 - 1);   // the swell widens the fan at its authored pitch
                float centre = s.baseDeg + BarSwing(s) + ((k & 1) == 0 ? s.angle : -s.angle);
                for (int j = 0; j < c; j++) Down(i, from, centre + (j - (c - 1) * .5f) * pitch, s.speed);
                break;
            }
            case StreamKind.Stutter:
            {
                bool opens = run[i] == 0;
                if (opens) bursts[i]++;
                var from = Part(s, s.alternate ? bursts[i] - 1 : 0);
                if (opens) aimNow[i] = AimDeg(from, host.Player);
                int hit = run[i]++;
                int c = Mathf.Clamp(s.count + Swell(s), 1, 6);
                float spread = s.spread + s.amp * hit;   // the burst opens hit by hit
                float aim = aimNow[i] + BarSwing(s);
                for (int j = 0; j < c; j++) Down(i, from, aim + (c == 1 ? 0f : -spread * .5f + spread * j / (c - 1)), s.speed);
                break;
            }
            case StreamKind.Sweep:
            {
                if (turnDir[i] == 0f) StartSweep(i, s);
                float lim = SweepLimit(s);
                if (k > 0)
                {
                    turnNow[i] += turnDir[i] * s.rotStep;
                    if (turnNow[i] > lim) { turnNow[i] = 2f * lim - turnNow[i]; turnDir[i] = -1f; }
                    else if (turnNow[i] < -lim) { turnNow[i] = -2f * lim - turnNow[i]; turnDir[i] = 1f; }
                }
                int c = Mathf.Clamp(s.count, 1, 3), more = Mathf.Min(2, Swell(s));
                int curtains = s.mirror ? 2 : 1;
                for (int n = 0; n < curtains; n++)
                {
                    var from = n == 1 && PartCount(s) >= 2 ? Part(s, 1) : Part(s, 0);
                    float h = s.baseDeg + (n == 0 ? turnNow[i] : -turnNow[i]);
                    for (int j = 0; j < c; j++) Down(i, from, h + (j - (c - 1) * .5f) * s.armDeg, s.speed);
                    // the bar line thickens the curtain: slower shots just behind its edge
                    float back = (n == 0 ? -turnDir[i] : turnDir[i]) * 5f;
                    for (int j = 0; j < more; j++) Down(i, from, h + back * (j + 1), s.speed * .85f);
                }
                break;
            }
        }
        // the phrase line: a slow ring across the downward arc under whatever the stream is doing
        if (phraseLine && s.crash > 0)
        {
            var from = Part(s, 0);
            int c = Mathf.Min(12, s.crash);
            for (int j = 0; j < c; j++) Down(i, from, -165f + 150f * (j + .5f) / c, s.speed * .6f);
        }
    }
}
