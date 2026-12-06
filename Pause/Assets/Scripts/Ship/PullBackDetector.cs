using UnityEngine;

// THE PULL-BACK TRIGGER, detected (1.3.0, FeatureFlags.PullbackUltimate; docs/pullback-ultimate.md).
//
// A sudden pull of the finger toward the bottom of the screen -- against the flight direction, the way a trigger is
// pulled -- fires a banked ultimate (ShipPowerController) and is the cold open's second lesson (ColdOpenSim). This is
// the detector: pure (no scene, no Time, no input), fed one finger sample a frame in MILLIMETRES (PullBackInput turns
// screen pixels into them, so a pull is the same hand movement on any screen), +y up.
//
// What a pull is, and why each rule is there (every number is a named constant below):
//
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
    public const float CalmMaxTravel = 12f;         // ... the finger moved at most this far (100 mm/s on average)
    public const float PressSettleSeconds = .05f;   // no stroke counts this soon after the finger lands
    public const float RefractorySeconds = .1f;     // between two pulls (was .3: a cooldown on the second charge)
    public const float MaxSampleGap = .1f;          // a longer frame than this is a hitch: tracking starts over
    public const float MinSpeedWindow = .012f;      // no speed is read from less history than this
    public const int Capacity = 128;                // samples kept (over half a second at 120 fps)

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
    public bool Sample(Vector2 mm, float dt)
    {
        if (dt <= 0f) return false;
        now += dt;
        if (!tracking || dt > MaxSampleGap)
        {
            tracking = true;
            inStroke = false;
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
            EndStroke(sx, sy);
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
            rearmed = false;
            lastFireAt = now;
            Pulls++;
            LastMiss = Miss.None;
            return true;
        }
        return false;
    }

    void EndStroke(float sx, float sy)
    {
        inStroke = false;
        if (strokeFired || sy < AttemptDistance || Mathf.Abs(sx) > sy) return;   // a pull, or not an attempt at one
        Misses++;
        if (!calm) LastMiss = Miss.NotCalm;
        else if (Mathf.Abs(sx) > MaxSideRatio * sy) LastMiss = Miss.Sideways;
        else if (!ramped || !valid) LastMiss = Miss.TooSlow;
        else LastMiss = Miss.TooShort;
    }

    // ---- the sample ring -----------------------------------------------------------------------------------------

    void Push(float t, float x, float y)
    {
        // keep what the rules look back over, and never fewer than two samples
        float keep = t - (CalmWindow + MaxStrokeSeconds + SpeedWindow + .08f);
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
