using UnityEngine;

// THE PULL-BACK TRIGGER, detected (1.3.0, FeatureFlags.PullbackUltimate; docs/pullback-ultimate.md).
//
// A sudden pull of the finger toward the bottom of the screen -- against the flight direction, the way a trigger is
// pulled -- fires a banked ultimate (ShipPowerController) and is the cold open's second lesson (ColdOpenSim). This is
// the detector: pure (no scene, no Time, no input), fed one finger sample a frame in MILLIMETRES (PullBackInput turns
// screen pixels into them, so a pull is the same hand movement on any screen), +y up.
//
// What a pull is, and why each rule is there (every number is a named constant below). Two ways to pull, one pull a
// stroke between them:
//
// THE SPIKE, a sudden pull, fired mid-stroke:
//   A STROKE begins when the finger's downward speed (over the trailing SpeedWindow, so it reads the same at 30, 60
//   and 120 fps and through a repeated touch sample) reaches StrokeStartSpeed, and ends when it falls under
//   StrokeEndSpeed. Inside one stroke the pull fires AT ONCE, on the first frame all of this holds:
//     SPIKE     the speed reached MinSpikeSpeed, and got there within MaxRampSeconds of the stroke's start: an
//               acceleration spike. A drift back that only gets fast late is not one (and is spent for the stroke).
//     DISTANCE  the finger has come down MinDistance since the stroke began (a twitch is not a pull).
//     STRAIGHT  sideways travel is at most MaxSideRatio of the downward travel (a diagonal dodge is not a pull).
//     SHORT     no later than MaxStrokeSeconds into the stroke.
//     FROM CALM in the CalmWindow before the stroke began the finger travelled at most CalmMaxTravel: the trigger is
//               pulled from a steady hand. Mid-weave (zig-zags, circling, a dodge already under way) nothing fires.
//     SETTLED   the stroke began at least PressSettleSeconds after the finger landed (a landing finger slides).
//
// THE TUG, a pull at the hand's own pace (user, 1.3.0: the spike alone "still requires too quick and slightly too long
// of pull back"; then, from a Samsung Flip 7's [PULLDBG] log, "won't fire until we really quickly slide back"), fired
// MID-STROKE, as soon as its speed has peaked. Its measure is a hand's stroke (minimum jerk), which peaks halfway at
// 1.875 times its average speed: twice the way to the peak is its distance, and that over the peak its pace.
//   A TUG begins when the downward speed, over the drift the finger had before it, reaches TugStartSpeed; it starts
//   where the finger was highest in the TugLookBack before that. It is judged once, the frame the speed falls under
//   TugPeakDrop of its best (the peak read off a parabola through the speeds around it), and fires as soon as it has
//   also come TugDistance down:
//     QUICK     a short tug took at most TugPaceSeconds + TugPacePerBit * log2(distance / 8 mm + 1) (an aimed hand's
//               Fitts pace, quicker: 8 mm in 0.12 s); a longer one (TugLongDistance and up) may instead peak at
//               TugLongPeak, plus TugLongPeakPerMm a mm over it (12 mm at 137 mm/s, 20 at 185, 30 at 245).
//     DISTANCE  at least TugDistance down (and, judged, at least that whole).
//     STRAIGHT  as the spike's, sideways (drift taken out) at most MaxSideRatio of down, when it fires.
//     FROM CALM as the spike's, and STEADY: over the TugSteadyWindow (0.345 s) before it the finger held one velocity
//               (still, or a steering drift) within TugSteadyTolerance (35 mm/s); a dodge that has just ended is not steady.
//     SETTLED   as the spike's.
//   What the finger does after does not matter (on the device it always turned back up at once). A stroke too short
//   for its peak to be read off a frame or two (a 6 mm flick at 30 fps) is judged whole when it stops instead, its
//   duration a hand's stroke fitted to its samples. A slower pull than the bound is a slow dodge straight down: each
//   step slower costs false pulls in the dodge simulation (docs/pullback-ultimate.md has the curve).
//
//   One pull a stroke: after a pull the next needs the finger to have been seen slow (under StrokeEndSpeed) or lifted
//   first, so a stroke the tracking lost and picked up again (a hitch frame) can't fire twice. RefractorySeconds is
//   only a short guard behind that (user, 1.3.0: no cooldown between pulls -- two quick pulls fire two banked
//   charges). Both only ever act right after a pull fired, so neither can add a false pull.
//
// It never looks at the ship: a ship held at the floor by its clamp still fires, and nothing the world does to the
// ship (a dash, a shove, the gravity pull) can fire it. The caller drops a pull while nothing is charged.
//
// Nothing here allocates after construction.
public sealed class PullBackDetector
{
    // ---- tuning (millimetres, seconds) ---------------------------------------------------------------------------
    public const float SpeedWindow = .025f;         // the trailing window the downward speed is measured over
    public const float StrokeStartSpeed = 150f;     // mm/s down: a stroke begins
    public const float StrokeEndSpeed = 75f;        // mm/s down: it is over
    public const float MinSpikeSpeed = 400f;        // mm/s down: the spike a pull must reach
    public const float MaxRampSeconds = .04f;       // ... within this long of the stroke's start
    public const float MinDistance = 6f;            // mm down since the stroke began (user, 1.3.0: 12 "takes too much effort": a short, fast flick)
    public const float MaxSideRatio = .5f;          // sideways / downward travel (26.6 degrees off straight down)
    public const float MaxStrokeSeconds = .2f;      // a pull is over in a fifth of a second
    public const float CalmWindow = .12f;           // before the stroke ...
    public const float CalmMaxTravel = 18f;         // ... the finger moved at most this far (150 mm/s on average; 12 before the device log: measured, it barely matters)
    public const float PressSettleSeconds = .05f;   // no stroke counts this soon after the finger lands
    public const float RefractorySeconds = .1f;     // between two pulls (was .3: a cooldown on the second charge)
    public const float MaxSampleGap = .1f;          // a longer frame than this is a hitch: tracking starts over
    public const float MinSpeedWindow = .012f;      // no speed is read from less history than this
    const int FitIterations = 16;
    public const int Capacity = 128;                // samples kept (over half a second at 120 fps)
    // the TUG: a pull at a hand's own pace, judged the moment its speed has peaked (user, 1.3.0: the spike "still
    // requires too quick and slightly too long of pull back"; tuned on the user's own logged pulls, [PULLDBG])
    public const float TugStartSpeed = 50f;         // mm/s down, over the drift before it: a tug begins
    public const float TugEndSpeed = 25f;           // mm/s down, over that drift: it is over
    public const float TugLookBack = .05f;          // its start: the highest the finger was this long before that
    public const float TugPeakDrop = .95f;          // its speed has peaked once it falls under this share of its best (not a jitter)
    public const float TugMinPeak = 100f;           // mm/s: a peak under this is no pull
    public const float TugDistance = 5.5f;          // mm: the whole stroke (twice the way to its peak) at least this
    public const float TugPaceSeconds = .06f;       // its duration (from its peak) at most TugPaceSeconds +
    public const float TugPacePerBit = .06f;        // ... TugPacePerBit * log2(distance / 8 mm + 1): a faster pace than an aimed hand's
    public const float TugLongDistance = 10f;       // or: a longer tug (mm) ...
    public const float TugLongPeak = 125f;          // ... peaking at least this fast (mm/s) (user, 1.3.0: "slid back slightly slower")
    public const float TugLongPeakPerMm = 6f;       // ... plus this for each mm over TugLongDistance
    public const float TugMaxSeconds = .3f;         // a tug still going this long after it began is a drag
    // (user, 2026-12-13: "auto-fire a little less easily". The steady hand is asked for a little longer and a little
    // steadier (.3 s / 40 mm/s before): ~20% fewer false pulls in the brisk and aggressive dodge simulation, and NO
    // pull lost -- every logged device pull, and the 12 mm / 0.15 s relaxed pull, still fire. A step on the TugLong*
    // dial instead costs those pulls first: docs/pullback-ultimate.md)
    public const float TugSteadyWindow = .345f;     // before it the hand held one velocity this long ...
    public const float TugSteadyTolerance = 35f;    // ... every quarter of it within this of the whole's (mm/s)

    // Why the last stroke that looked like an attempt (straight down, a few millimetres) was not a pull. The cold
    // open coaches from it; the run ignores it.
    public enum Miss { None, TooSlow, TooShort, Sideways, NotCalm }
    public const float AttemptDistance = 3f;        // a stroke this long, mostly down, was an attempt

    struct Point { public float t, x, y; }

    readonly Point[] ring = new Point[Capacity];
    int head, count;        // ring[head] is the oldest sample
    float now;
    bool tracking, inStroke, valid, ramped, strokeFired, calm;
    bool rearmed = true;    // false from a pull until the finger is seen slow (or lifted)
    float pressAt, strokeAt, strokeX, strokeY, strokePeak, lastFireAt = float.NegativeInfinity;
    readonly float[] crossings = new float[5];
    bool inTug, tugCalm, tugFired, tugJudged, tugPass;
    float tugAt, tugX, tugY, tugDriftX, tugDriftY, tugPeak, tugPeakAt, tugBefore, tugBeforeAt, tugAfter, tugAfterAt, tugLast, tugLastAt;

    public int Pulls { get; private set; }
    public Miss LastMiss { get; private set; }
    public int Misses { get; private set; }
    public bool InStroke { get { return inStroke; } }
    // The downward speed last measured (mm/s; negative while the finger rises).
    public float DownSpeed { get; private set; }

    // The finger left the screen (or its press belongs to something else): tracking starts over on the next sample.
    public void Release()
    {
        tracking = false;
        inStroke = false;
        inTug = false;
        count = 0;
        head = 0;
        DownSpeed = 0f;
        rearmed = true;
    }

    public void Reset()
    {
        Release();
        now = 0f;
        lastFireAt = float.NegativeInfinity;
        Pulls = 0;
        Misses = 0;
        LastMiss = Miss.None;
    }

    // One frame with the finger down at `mm` (millimetres, +y up), `dt` seconds after the last one. True on the frame
    // a pull is recognised.
    // Developer builds only: one logcat line per stroke ([PULLDBG]) so a device's real pulls can be tuned against.
    [System.Diagnostics.Conditional("PAUSE_DEV")]
    static void Trace(string s) { if (!Application.isEditor) Debug.Log("[PULLDBG] " + s); }

    public bool Sample(Vector2 mm, float dt)
    {
        if (dt <= 0f) return false;
        now += dt;
        if (!tracking || dt > MaxSampleGap)
        {
            tracking = true;
            inStroke = false;
            inTug = false;
            count = 0;
            head = 0;
            pressAt = now;
            Push(now, mm.x, mm.y);
            DownSpeed = 0f;
            return false;
        }
        Push(now, mm.x, mm.y);

        float window = Mathf.Min(SpeedWindow, now - ring[head].t);
        if (window < MinSpeedWindow) return false;
        float x0, y0;
        At(now - window, out x0, out y0);
        float down = (y0 - mm.y) / window;
        DownSpeed = down;
        if (down < StrokeEndSpeed) rearmed = true;

        bool spike = SpikeStep(mm, x0, y0, down, window), tug = TugStep(mm, x0, y0, down, window);
        if (spike)
        {
            // one pull a stroke: the tug this spike is part of is spent
            tugFired = true;
        }
        return (spike || tug) && Fire();
    }

    bool Fire()
    {
        rearmed = false;
        lastFireAt = now;
        Pulls++;
        LastMiss = Miss.None;
        return true;
    }

    // The SPIKE: a sudden pull, fired at once, mid-stroke.
    bool SpikeStep(Vector2 mm, float x0, float y0, float down, float window)
    {
        if (!inStroke && down >= StrokeStartSpeed)
        {
            float t0 = now - window;
            inStroke = true;
            strokeAt = t0;
            strokeX = x0;
            strokeY = y0;
            strokePeak = 0f;
            ramped = false;
            strokeFired = false;
            calm = Travel(t0 - CalmWindow, t0) <= CalmMaxTravel;
            valid = calm && t0 - pressAt >= PressSettleSeconds;
        }
        if (!inStroke) return false;

        float sy = strokeY - mm.y, sx = mm.x - strokeX;
        if (down < StrokeEndSpeed)
        {
            inStroke = false;
            if (sy >= AttemptDistance) Trace(string.Format("spike end fired={0} dist={1:F1}mm age={2:F3}s peak={3:F0}mm/s ramped={4} calm={5} valid={6} rearmed={7} side={8:F1}",
                strokeFired, sy, now - strokeAt, strokePeak, ramped, calm, valid, rearmed, sx));
            return false;
        }
        float age = now - strokeAt;
        if (down > strokePeak) strokePeak = down;
        if (!ramped && down >= MinSpikeSpeed)
        {
            ramped = true;
            if (age - window > MaxRampSeconds) valid = false;
        }
        if (age > MaxStrokeSeconds) valid = false;
        if (valid && !strokeFired && rearmed && ramped && sy >= MinDistance && Mathf.Abs(sx) <= MaxSideRatio * sy &&
            now - lastFireAt >= RefractorySeconds)
        {
            strokeFired = true;
            return true;
        }
        return false;
    }

    // The TUG: a pull at a hand's own pace, judged once, the frame its speed has peaked. Measured against the finger's
    // own drift before it (a pull made while steering is the pull, not the steering).
    bool TugStep(Vector2 mm, float x0, float y0, float down, float window)
    {
        if (!inTug)
        {
            // the drift down: over a CalmWindow that ended TugLookBack before the speed window
            float t0 = now - window, bx, by, ex, ey;
            At(t0 - TugLookBack - CalmWindow, out bx, out by);
            At(t0 - TugLookBack, out ex, out ey);
            float driftDown = Mathf.Max(0f, (by - ey) / CalmWindow);
            if (down - driftDown < TugStartSpeed) return false;
            // where it began: the highest the finger was (its drift taken out) in the TugLookBack before the speed
            // window (at 30 fps the window starts mid-stroke)
            int n = count - 1;
            float best = float.NegativeInfinity;
            for (int k = count - 1; k >= 0; k--)
            {
                Point a = ring[(head + k) % Capacity];
                if (a.t > t0 + 1e-6f) continue;
                if (t0 - a.t > TugLookBack) break;
                float high = a.y + driftDown * (a.t - t0);
                if (high > best) { best = high; n = k; }
            }
            Point o = ring[(head + n) % Capacity];
            inTug = true;
            tugAt = o.t;
            tugX = o.x;
            tugY = o.y;
            // the drift it is measured against: sideways, the CalmWindow up to its start; down, the earlier window
            // (where none of the stroke can be)
            At(tugAt - CalmWindow, out bx, out by);
            tugDriftX = (o.x - bx) / CalmWindow;
            tugDriftY = driftDown;
            tugFired = !rearmed || tugAt - pressAt < PressSettleSeconds;   // (spent before it begins)
            tugCalm = Travel(tugAt - CalmWindow, tugAt) <= CalmMaxTravel && Steady(tugAt);
            tugJudged = tugPass = false;
            tugPeak = tugLast = tugBefore = 0f;
            tugPeakAt = tugLastAt = tugBeforeAt = tugAfterAt = tugAt;
        }
        float speed = down - tugDriftY, age = now - tugAt;
        float sy = tugY - mm.y - tugDriftY * age, sx = mm.x - tugX - tugDriftX * age;
        if (speed > tugPeak)
        {
            tugBefore = tugLast;
            tugBeforeAt = tugLastAt;
            tugPeak = speed;
            tugPeakAt = now - window * .5f;   // (the speed window's middle)
        }
        else if (tugLastAt <= tugPeakAt + 1e-6f)
        {
            // the speed right after the peak
            tugAfter = speed;
            tugAfterAt = now - window * .5f;
        }
        tugLast = speed;
        tugLastAt = now - window * .5f;
        if (!tugJudged && tugPeak >= TugMinPeak && speed < TugPeakDrop * tugPeak)
        {
            // just past its peak. A hand's stroke (minimum jerk) peaks halfway, at 1.875 times its average speed: the
            // whole of it is twice the way to the peak, in 1.875 * that / the peak. The peak's moment and speed are
            // read off a parabola through the speeds either side of it (frames are coarse next to a stroke), and the
            // speed window's averaging is taken back out.
            tugJudged = true;
            float c = tugPeakAt, v = tugPeak;
            float h1 = tugPeakAt - tugBeforeAt, h2 = tugAfterAt - tugPeakAt;
            if (tugBeforeAt > tugAt && h1 > 1e-4f && h2 > 1e-4f)
            {
                // a parabola through three speeds (before, peak, after) at their windows' middles: its top
                float s1 = (tugPeak - tugBefore) / h1, s2 = (tugAfter - tugPeak) / h2, a = (s2 - s1) / (h1 + h2), b = s1 + a * h1;
                if (a < 0f)
                {
                    float shift = Mathf.Clamp(-b / (2f * a), -h1, h2);
                    c = tugPeakAt + shift;
                    v = tugPeak + b * shift + a * shift * shift;
                }
            }
            float px, py;
            At(c, out px, out py);
            float distance = 2f * (tugY - py - tugDriftY * (c - tugAt)), seconds = 1.875f * distance / v;
            // the speed is an average over the window (at least a frame): it reads a stroke's peak low by this share
            float width = Mathf.Max(window, now - ring[(head + count - 2) % Capacity].t);
            for (int i = 0; i < 2; i++)
            {
                float half = Mathf.Min(.5f, width * .5f / seconds);
                float u1 = .5f - half, u2 = .5f + half;
                float share = half > 1e-4f ? (Ease(u2) - Ease(u1)) / (2f * half * 1.875f) : 1f;
                seconds = 1.875f * distance * share / v;
            }
            bool quick = seconds <= TugPaceSeconds + TugPacePerBit * Mathf.Log(distance / 8f + 1f, 2f) ||
                         distance >= TugLongDistance && 1.875f * distance / seconds >= TugLongPeak + TugLongPeakPerMm * (distance - TugLongDistance);
            tugPass = tugCalm && quick && distance >= TugDistance && tugPeakAt - tugAt <= TugMaxSeconds;
            if (distance >= AttemptDistance)
                Trace(string.Format("tug at peak pass={0} dist={1:F1}mm dur={2:F3}s peak={3:F0}mm/s age={4:F3}s so far={5:F1}mm side={6:F1} calm={7} quick={8} spent={9} drift=({10:F0},{11:F0})mm/s",
                    tugPass, distance, seconds, 1.875f * distance / seconds, age, sy, sx, tugCalm, quick, tugFired, tugDriftX, tugDriftY));
        }
        // it fires once it has come TugDistance down, straight (at once if it has: a short one waits for its travel)
        if (tugPass && !tugFired && sy >= TugDistance && Mathf.Abs(sx) <= MaxSideRatio * sy && now - lastFireAt >= RefractorySeconds)
        {
            Trace(string.Format("tug fired dist={0:F1}mm age={1:F3}s side={2:F1}", sy, age, sx));
            tugFired = true;
            return true;
        }
        if (speed >= TugEndSpeed) return false;

        // it is over: if it looked like an attempt at a pull and was none, say what it lacked (the cold open coaches
        // from it)
        inTug = false;
        if (!tugFired && tugCalm && sy >= TugDistance && Mathf.Abs(sx) <= MaxSideRatio * sy && age <= TugMaxSeconds + SpeedWindow &&
            now - lastFireAt >= RefractorySeconds)
        {
            // a stroke too short for its peak to be read off a frame or two: judged whole now it has stopped, its
            // duration a hand's stroke fitted to its samples (what the finger does next does not matter)
            float seconds = TugDuration(sy);
            bool quick = seconds <= TugPaceSeconds + TugPacePerBit * Mathf.Log(sy / 8f + 1f, 2f);
            Trace(string.Format("tug stopped quick={0} dist={1:F1}mm dur={2:F3}s age={3:F3}s side={4:F1}", quick, sy, seconds, age, sx));
            if (quick) { tugFired = true; return true; }
        }
        if (tugFired || sy < AttemptDistance || Mathf.Abs(sx) > sy) return false;
        Misses++;
        if (!tugCalm) LastMiss = Miss.NotCalm;
        else if (Mathf.Abs(sx) > MaxSideRatio * sy) LastMiss = Miss.Sideways;
        else if (sy < TugDistance) LastMiss = Miss.TooShort;
        else LastMiss = Miss.TooSlow;
        Trace(string.Format("tug over, no pull: {0} dist={1:F1}mm age={2:F3}s side={3:F1}", LastMiss, sy, age, sx));
        return false;
    }

    static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * u * (10f - 15f * u + 6f * u * u); }

    // The hand was steady before `t`: over the TugSteadyWindow before it the finger held one velocity (still, or a
    // steering drift), within TugSteadyTolerance on every quarter of it. A dodge that has just ended is not steady.
    bool Steady(float t)
    {
        const int Parts = 4;
        float step = TugSteadyWindow / Parts, px, py, mx = 0f, my = 0f;
        At(t - TugSteadyWindow, out px, out py);
        float sx0, sy0;
        At(t, out sx0, out sy0);
        mx = (sx0 - px) / TugSteadyWindow; my = (sy0 - py) / TugSteadyWindow;
        for (int i = 1; i <= Parts; i++)
        {
            float x, y;
            At(t - TugSteadyWindow + i * step, out x, out y);
            float vx = (x - px) / step - mx, vy = (y - py) / step - my;
            if (vx * vx + vy * vy > TugSteadyTolerance * TugSteadyTolerance) return false;
            px = x; py = y;
        }
        return true;
    }

    // A tug's duration is read from when it crossed each of these shares of its distance: a hand's stroke (minimum
    // jerk) crosses share k at Progress(k) of its time, so the times against Progress line up, and their slope is the
    // stroke's duration. Its slow ends never count.
    static readonly float[] Levels = { .2f, .35f, .5f, .65f, .8f };
    static readonly float[] LevelAt = { Progress(.2f), Progress(.35f), Progress(.5f), Progress(.65f), Progress(.8f) };

    // When (0 .. 1) a minimum-jerk stroke is `k` of the way.
    static float Progress(float k)
    {
        float lo = 0f, hi = 1f;
        for (int i = 0; i < 30; i++)
        {
            float u = (lo + hi) * .5f;
            if (u * u * u * (10f - 15f * u + 6f * u * u) < k) lo = u; else hi = u;
        }
        return (lo + hi) * .5f;
    }

    // How long the tug took, `sy` mm down (drift taken out): the least-squares slope of its crossing times against
    // LevelAt. The crossings are read on a smooth curve through the samples (a cubic through each pair, sloped by its
    // neighbours), so a stroke only four frames long (30 fps) reads true.
    float TugDuration(float sy)
    {
        float mp = 0f, mt = 0f;
        int n = Levels.Length;
        for (int i = 0; i < n; i++)
        {
            float t = Crossing(Levels[i] * sy);
            if (t < 0f) return float.PositiveInfinity;
            crossings[i] = t;
            mp += LevelAt[i];
            mt += t;
        }
        mp /= n; mt /= n;
        float num = 0f, den = 0f;
        for (int i = 0; i < n; i++) { num += (LevelAt[i] - mp) * (crossings[i] - mt); den += (LevelAt[i] - mp) * (LevelAt[i] - mp); }
        float T0 = num / den, T = T0, ts = mt - mp * T;
        if (T0 <= 0f) return float.PositiveInfinity;
        // refine: fit a hand's stroke, sy * Ease((t - ts) / T), to every sample (Gauss-Newton on ts and T)
        for (int it = 0; it < FitIterations; it++)
        {
            float a11 = 0f, a12 = 0f, a22 = 0f, b1 = 0f, b2 = 0f;
            for (int k = 0; k < count; k++)
            {
                Point p = ring[(head + k) % Capacity];
                if (p.t < tugAt - TugLookBack) continue;
                float u = (p.t - ts) / T;
                if (u <= 0f || u >= 1f) continue;
                float e = u * u * u * (10f - 15f * u + 6f * u * u), de = 30f * u * u * (1f - u) * (1f - u);
                float r = Tugged(k) - sy * e;
                float g1 = -sy * de / T, g2 = -sy * de * u / T;   // d(model)/d(ts), d(model)/d(T)
                a11 += g1 * g1; a12 += g1 * g2; a22 += g2 * g2; b1 += g1 * r; b2 += g2 * r;
            }
            float det = a11 * a22 - a12 * a12;
            if (det <= 1e-9f) break;
            // (each step held to a third of the duration: few samples make for a long, wrong first step)
            float dts = (a22 * b1 - a12 * b2) / det, dT = (a11 * b2 - a12 * b1) / det, cap = T / 3f;
            ts += Mathf.Clamp(dts, -cap, cap);
            T += Mathf.Clamp(dT, -cap, cap);
            if (T < .25f * T0 || T > 2f * T0) return T0;   // no fit (too few samples): the crossings' word
        }
        return T;
    }

    // How far down the tug had come (drift taken out) at the ring's n-th sample.
    float Tugged(int n) { Point p = ring[(head + n) % Capacity]; return tugY - p.y - tugDriftY * (p.t - tugAt); }

    // When the tug first came `d` mm down; -1 if it never did.
    float Crossing(float d)
    {
        int first = 0;
        while (first < count - 1 && ring[(head + first) % Capacity].t < tugAt - 1e-6f) first++;
        for (int n = first + 1; n < count; n++)
        {
            float d1 = Tugged(n - 1), d2 = Tugged(n);
            if (d2 < d) continue;
            float t1 = ring[(head + n - 1) % Capacity].t, t2 = ring[(head + n) % Capacity].t, h = Mathf.Max(1e-6f, t2 - t1);
            if (d1 >= d) return t1;
            // slopes at both ends from the neighbours (the secant where there is none), as a share of this segment
            float sec = d2 - d1;
            float m1 = n - 2 >= 0 ? (d2 - Tugged(n - 2)) / Mathf.Max(1e-6f, t2 - ring[(head + n - 2) % Capacity].t) * h : sec;
            float m2 = n + 1 < count ? (Tugged(n + 1) - d1) / Mathf.Max(1e-6f, ring[(head + n + 1) % Capacity].t - t1) * h : sec;
            float a = 0f, b = 1f;
            for (int i = 0; i < 16; i++)
            {
                float u = (a + b) * .5f, u2 = u * u, u3 = u2 * u;
                float v = (2f * u3 - 3f * u2 + 1f) * d1 + (u3 - 2f * u2 + u) * m1 + (-2f * u3 + 3f * u2) * d2 + (u3 - u2) * m2;
                if (v < d) a = u; else b = u;
            }
            return t1 + h * (a + b) * .5f;
        }
        return -1f;
    }

    // ---- the sample ring -----------------------------------------------------------------------------------------

    void Push(float t, float x, float y)
    {
        // keep what the rules look back over, and never fewer than two samples
        float keep = t - (Mathf.Max(CalmWindow, TugSteadyWindow) + Mathf.Max(MaxStrokeSeconds, TugMaxSeconds + TugLookBack) + SpeedWindow + .08f);
        while (count > 2 && ring[(head + 1) % Capacity].t < keep) { head = (head + 1) % Capacity; count--; }
        if (count == Capacity) { head = (head + 1) % Capacity; count--; }
        int i = (head + count) % Capacity;
        ring[i].t = t; ring[i].x = x; ring[i].y = y;
        count++;
    }

    // Where the finger was at time `t` (between two samples: on the line between them).
    void At(float t, out float x, out float y)
    {
        Point first = ring[head];
        if (t <= first.t || count < 2) { x = first.x; y = first.y; return; }
        for (int n = count - 1; n > 0; n--)
        {
            Point a = ring[(head + n - 1) % Capacity];
            if (a.t > t) continue;
            Point b = ring[(head + n) % Capacity];
            float k = (t - a.t) / Mathf.Max(1e-6f, b.t - a.t);
            x = a.x + (b.x - a.x) * k;
            y = a.y + (b.y - a.y) * k;
            return;
        }
        x = first.x; y = first.y;
    }

    // How far the finger travelled (its path, not its displacement) between `from` and `to`.
    float Travel(float from, float to)
    {
        float path = 0f;
        for (int n = 1; n < count; n++)
        {
            Point a = ring[(head + n - 1) % Capacity], b = ring[(head + n) % Capacity];
            float lo = Mathf.Max(a.t, from), hi = Mathf.Min(b.t, to);
            if (hi <= lo) continue;
            float dx = b.x - a.x, dy = b.y - a.y;
            path += Mathf.Sqrt(dx * dx + dy * dy) * (hi - lo) / Mathf.Max(1e-6f, b.t - a.t);
        }
        return path;
    }
}

// Screen pixels to the detector's millimetres.
//
// The screen's density turns pixels into millimetres (ScreenInfo.Dpi; ShipReach.FallbackDpi when the OS reports none).
// A density that makes the screen implausibly small or large for something held in a hand -- a desktop window, the
// editor, a wrong report -- is held to MinScreenMm .. MaxScreenMm on the screen's long side, so the gesture stays
// possible with a mouse and never needs more travel than a phone has.
public static class PullBackInput
{
    public const float MinScreenMm = 110f, MaxScreenMm = 200f;

    public static float MmPerPixel { get { return MmPerPixelFor(ScreenInfo.Dpi, ScreenInfo.Width, ScreenInfo.Height); } }

    public static float MmPerPixelFor(float dpi, float widthPx, float heightPx)
    {
        if (dpi < 1f) dpi = ShipReach.FallbackDpi;
        float mm = 25.4f / dpi;
        float longSide = Mathf.Max(widthPx, heightPx);
        if (longSide < 1f) return mm;
        return Mathf.Clamp(mm, MinScreenMm / longSide, MaxScreenMm / longSide);
    }

    public static Vector2 ToMm(Vector2 screenPx) { return screenPx * MmPerPixel; }
}
