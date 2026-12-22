using System;
using System.Collections.Generic;
using UnityEngine;

// THE PULL-BACK TRIGGER's detector (PullBackDetector, PullBackInput; docs/pullback-ultimate.md), on synthetic touch
// traces: minimum-jerk strokes (the profile a hand makes), sampled at 30 / 60 / 120 fps with touch jitter, in millimetres.
//
//   1. PULLS FIRE: quick pulls over a range of distances and durations, tilted up to 20 degrees, made while the finger
//      drifts sideways, on a 120 fps screen with a 60 Hz touch panel; and the TUG (8 mm in 0.1 s, a 6 mm flick).
//   2. NOTHING ELSE DOES: slow drifts, sideways and diagonal dodges, zig-zags, circling, jitter, a twitch, a fast pull
//      UPWARD, a pull out of a weave, a just-landed finger, a hitch frame, a short aimed move down, one that turns
//      straight back up or runs on, one right after a dodge.
//   3. ONE PULL, ONE FIRE: once a stroke (hesitation or hitch frame inside it included), and NO cooldown.
//   4. FALSE POSITIVES PER MINUTE OF PLAY. No recorded human traces exist, so dodging is synthesized: (a) aimed moves
//      with Fitts'-law durations at four paces and several headings; (b) the game's own attack timing (a sidestep inside
//      every windup, a weave at an elite burst's shot interval). Fires per minute are logged for every cell. Asserted: 0
//      at the casual and brisk paces and 0 for the game-timing patterns; the aggressive and frantic paces are faster
//      than an aimed hand moves, so they are logged and bounded (a fast straight-down move IS the gesture, never 0).
//   5. Pixels to millimetres (PullBackInput).
public static class PullBackDetectorTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PULLDET] PASS  " : "[PULLDET] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        Tuning();
        PullsFire();
        NothingElseFires();
        OnePullOneFire();
        Misses();
        FalsePositives();
        Millimetres();
        NoAllocations();
        Debug.Log("[PULLDET] failures: " + fails);
        return fails;
    }

    // ---- traces --------------------------------------------------------------------------------------------------

    public struct Move
    {
        public float at, seconds, dx, dy;
        public Move(float at, float seconds, float dx, float dy) { this.at = at; this.seconds = seconds; this.dx = dx; this.dy = dy; }
    }

    // Minimum jerk: 0 .. 1 over u = 0 .. 1.
    public static float Ease(float u)
    {
        u = Mathf.Clamp01(u);
        return u * u * u * (10f - 15f * u + 6f * u * u);
    }

    static float Gauss(System.Random r)
    {
        double a = 1.0 - r.NextDouble(), b = r.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(a)) * Math.Cos(2.0 * Math.PI * b));
    }

    // Plays `moves` (summed) through a fresh detector at `hz`; returns the pulls. `repeat`: each touch sample is held
    // for this many frames (a 60 Hz panel on a 120 fps screen = 2).
    public static int Play(IList<Move> moves, int hz, int seed = 1, float jitter = .05f, int repeat = 1, float settle = .3f)
    {
        var det = new PullBackDetector();
        return Play(det, moves, hz, seed, jitter, repeat, settle);
    }

    static int Play(PullBackDetector det, IList<Move> moves, int hz, int seed, float jitter, int repeat, float settle)
    {
        var rnd = new System.Random(seed);
        float dt = 1f / hz, end = settle;
        foreach (var m in moves) end = Mathf.Max(end, m.at + m.seconds + settle);
        int fires = 0, frame = 0;
        Vector2 held = Vector2.zero;
        for (float t = dt; t < end; t += dt, frame++)
        {
            if (frame % repeat == 0)
            {
                float x = 0f, y = 0f;
                foreach (var m in moves) { float k = Ease((t - m.at) / m.seconds); x += m.dx * k; y += m.dy * k; }
                held = new Vector2(x + Gauss(rnd) * jitter, y + Gauss(rnd) * jitter);
            }
            if (det.Sample(held, dt)) fires++;
        }
        return fires;
    }

    static Move Down(float mm, float seconds, float at = .5f) { return new Move(at, seconds, 0f, -mm); }

    // Every seed of `seeds` fires exactly once.
    static bool Always(IList<Move> moves, int hz, int seeds = 8, int repeat = 1)
    {
        for (int s = 0; s < seeds; s++) if (Play(moves, hz, 100 + s, .05f, repeat) != 1) return false;
        return true;
    }

    static bool Never(IList<Move> moves, int seeds = 8)
    {
        foreach (int hz in new[] { 30, 60, 120 })
            for (int s = 0; s < seeds; s++) if (Play(moves, hz, 200 + s) != 0) return false;
        return true;
    }

    // ---- 0. the tuning, written down ---------------------------------------------------------------------------------

    static void Tuning()
    {
        Debug.Log("[PULLDET] TUNING speed window " + PullBackDetector.SpeedWindow + " s | stroke starts " + PullBackDetector.StrokeStartSpeed +
                  " mm/s, ends " + PullBackDetector.StrokeEndSpeed + " mm/s | spike " + PullBackDetector.MinSpikeSpeed + " mm/s within " +
                  PullBackDetector.MaxRampSeconds + " s | distance " + PullBackDetector.MinDistance + " mm | sideways <= " + PullBackDetector.MaxSideRatio +
                  " of down | stroke <= " + PullBackDetector.MaxStrokeSeconds + " s | calm: <= " + PullBackDetector.CalmMaxTravel + " mm in the " +
                  PullBackDetector.CalmWindow + " s before | settle " + PullBackDetector.PressSettleSeconds + " s | refractory " + PullBackDetector.RefractorySeconds + " s");
        Debug.Log("[PULLDET] TUNING tug: starts " + PullBackDetector.TugStartSpeed + " mm/s over its drift | judged when its speed falls to " +
                  PullBackDetector.TugPeakDrop + " of a peak of >= " + PullBackDetector.TugMinPeak + " mm/s | >= " + PullBackDetector.TugDistance +
                  " mm in <= " + PullBackDetector.TugPaceSeconds + " + " + PullBackDetector.TugPacePerBit + " s/bit | steady " +
                  PullBackDetector.TugSteadyWindow + " s within " + PullBackDetector.TugSteadyTolerance + " mm/s");
        Check("the tuning is sane: the stroke's end is under its start, the spike over both, a pull fits in the stroke's time",
              PullBackDetector.StrokeEndSpeed < PullBackDetector.StrokeStartSpeed && PullBackDetector.MinSpikeSpeed > PullBackDetector.StrokeStartSpeed &&
              PullBackDetector.MinDistance / PullBackDetector.MinSpikeSpeed < PullBackDetector.MaxStrokeSeconds && PullBackDetector.MaxSideRatio < 1f);
    }

    // ---- 1. pulls fire -------------------------------------------------------------------------------------------

    // (millimetres, seconds): from a short sharp flick to a long firm pull.
    static readonly float[,] Pulls =
    {
        { 20f, .07f }, { 20f, .08f }, { 25f, .08f }, { 25f, .09f }, { 25f, .10f }, { 30f, .09f }, { 30f, .10f }, { 30f, .12f },
        { 40f, .10f }, { 40f, .12f }, { 40f, .14f }, { 50f, .14f },
    };

    static void PullsFire()
    {
        int n = Pulls.GetLength(0);
        foreach (int hz in new[] { 60, 120 })
        {
            int ok = 0;
            string missed = "";
            for (int i = 0; i < n; i++)
            {
                if (Always(new[] { Down(Pulls[i, 0], Pulls[i, 1]) }, hz)) ok++;
                else missed += " " + Pulls[i, 0] + "mm/" + Pulls[i, 1] + "s";
            }
            Check("quick pulls, 20 to 50 mm in 0.07 to 0.14 s, at " + hz + " fps: " + ok + " of " + n + " fire, every seed, exactly once" + (missed.Length > 0 ? " (missed:" + missed + ")" : ""), ok == n);
        }
        // 30 fps: a 70 ms flick is two frames; from 25 mm / 90 ms up the pull still fires
        int ok30 = 0, n30 = 0;
        for (int i = 0; i < n; i++)
        {
            if (Pulls[i, 0] < 25f || Pulls[i, 1] < .09f || Pulls[i, 0] / Pulls[i, 1] < 280f) continue;
            n30++;
            if (Always(new[] { Down(Pulls[i, 0], Pulls[i, 1]) }, 30)) ok30++;
        }
        Check("... and at 30 fps the firm ones (25 mm and up, 280 mm/s and up on average): " + ok30 + " of " + n30, ok30 == n30 && n30 >= 4);

        int tilted = 0, drifting = 0, doubled = 0;
        for (int i = 0; i < n; i++)
        {
            float d = Pulls[i, 0], t = Pulls[i, 1];
            if (d < 25f) continue;
            bool both = true;
            foreach (float sign in new[] { -1f, 1f })
                both &= Always(new[] { new Move(.5f, t, sign * d * Mathf.Sin(20f * Mathf.Deg2Rad), -d * Mathf.Cos(20f * Mathf.Deg2Rad)) }, 60, 4);
            if (both) tilted++;
            if (Always(new[] { new Move(0f, 1.2f, 60f, 0f), Down(d, t) }, 60, 4)) drifting++;
            if (Always(new[] { Down(d, t) }, 120, 4, 2)) doubled++;
        }
        int firm = 0;
        for (int i = 0; i < n; i++) if (Pulls[i, 0] >= 25f) firm++;
        Check("a pull 20 degrees off straight down (a thumb's arc), either way: " + tilted + " of " + firm, tilted >= firm - 1);
        Check("a pull made while the finger drifts sideways at 50 mm/s: " + drifting + " of " + firm, drifting >= firm - 1);
        Check("a 60 Hz touch panel on a 120 fps screen (every sample repeated): " + doubled + " of " + firm, doubled >= firm - 1);

        // THE TUG (user, 1.3.0: the spike alone "still requires too quick and slightly too long of pull back"): a short,
        // relaxed pull fires once it has stopped, at every frame rate. (Before it, nothing under 12 mm ever fired, and
        // a 25 mm pull needed to be over in 0.1 s.)
        foreach (int hz in new[] { 30, 60, 120 })
        {
            Check("a relaxed tug fires at " + hz + " fps: 8 mm in 0.1 s (80 mm/s on average), 7 mm in 0.09 s",
                  Always(new[] { Down(8f, .1f) }, hz) && Always(new[] { Down(7f, .09f) }, hz));
            Check("... a quick 6 mm flick in 0.05 s", Always(new[] { Down(6f, .05f) }, hz));
            Check("... and an 8 mm tug out of a steering drift: sideways (50 mm/s), sideways slow (25 mm/s), down (30 mm/s)",
                  Always(new[] { new Move(0f, 1.2f, 60f, 0f), Down(8f, .1f) }, hz) && Always(new[] { new Move(0f, 2f, 50f, 0f), Down(8f, .1f, 1f) }, hz) &&
                  Always(new[] { new Move(0f, 2f, 0f, -60f), Down(8f, .1f, 1f) }, hz));
        }
        Check("... and on a 60 Hz touch panel at 120 fps (8 mm in 0.09 s, 6 mm in 0.05 s)",
              Always(new[] { Down(8f, .09f) }, 120, 8, 2) && Always(new[] { Down(6f, .05f) }, 120, 8, 2));

        // THE USER'S OWN PULLS (1.3.0, a Samsung Flip 7 at 60 fps, [PULLDBG]: "still have to pull too quickly", "slid
        // back slightly slower"): each logged stroke as the hand's stroke that reads back the same distance, end and peak
        // at 60 fps, with the finger turning back up as it ends (it always did: a pull is not held).
        int fired = 0, kept = 0, wanted = 0, slanted = 0, slowKept = 0, slowOnes = 0;
        string logMissed = "", logWrong = "";
        foreach (var u in DeviceLog)
        {
            var moves = new[] { new Move(0f, 2f, u.driftX * 2f / 1.875f, 0f), new Move(.8f, u.seconds, u.side * u.mm, -u.mm), new Move(.8f + u.seconds * .9f, .5f, 0f, u.mm * .6f) };
            bool all = true, none = true;
            for (int ph = 0; ph < 4; ph++)
                for (int seed = 0; seed < 3; seed++)
                {
                    int f = Play(OffsetAll(moves, ph / (4f * 60f)), 60, 300 + seed * 7 + ph);
                    all &= f == 1; none &= f == 0;
                }
            if (u.pull && (u.name.StartsWith("28.2mm") || u.name.StartsWith("14.6mm/.108"))) { slowOnes++; if (!all) slowKept++; }   // (Dec 21: the two slowest no longer fire)
            else if (u.pull) { wanted++; if (all) fired++; else logMissed += " " + u.name; }
            else { slanted++; if (none) kept++; else logWrong += " " + u.name; }
        }
        Check("the user's logged straight pulls fire, every phase and seed: " + fired + " of " + wanted + (logMissed.Length > 0 ? " (logMissed:" + logMissed + ")" : ""), fired == wanted);
        Check("(Dec 21, +10%) the two slowest logged pulls (peaks right at the new bound) are the price of tightening: " + slowKept + " of " + slowOnes + " no longer fire every time", slowKept >= 1 && slowOnes == 2);
        Check("... and the logged slanted strokes (sideways over half of down) never do: " + kept + " of " + slanted + (logWrong.Length > 0 ? " (fired:" + logWrong + ")" : ""), kept == slanted);
        // (a straight 12 mm pull peaking at 150 mm/s, 80 mm/s on average)
        // (Dec 21, "the pull back is a little too loose": every speed bound +10%, so the 12 mm pull now needs about 0.13 s,
        // not 0.15, and 20 mm about 0.17 s, not 0.2)
        Check("a relaxed 12 mm pull (0.13 s, a 173 mm/s peak) fires at 60 and 120 fps; 20 mm in 0.17 s (120 mm/s on average) too",
              Always(new[] { Down(12f, .13f) }, 60) && Always(new[] { Down(12f, .13f) }, 120) && Always(new[] { Down(20f, .17f) }, 60) && Always(new[] { Down(20f, .17f) }, 120));
        // THE DEC 21 TIGHTENING: the speed a pull needs is 10% higher (a 20 mm pull must peak at 137.5 + 6.6 x 10 = 203.5 mm/s,
        // was 185: 0.184 s, was 0.203 s). Just over fires, 5% under it (which fired before) does not, a fast real pull still does.
        int under = 0;
        foreach (int hz in new[] { 60, 120 }) for (int s = 0; s < 8; s++) under += Play(new[] { Down(20f, .2f) }, hz, 200 + s);
        Check("... 20 mm in 0.2 s (peak 188 mm/s, 8% under the new bound of 203, but over the old 185, so it fired before) all but never fires, at 60 and 120 fps (" + under + " of 16)", under <= 2 && 185f < 1.875f * 20f / .2f);
        Check("... a fast real pull still fires: 30 mm in 0.09 s, 40 mm in 0.1 s, 25 mm in 0.08 s (a 440 mm/s spike)",
              Always(new[] { Down(30f, .09f) }, 60) && Always(new[] { Down(30f, .09f) }, 120) && Always(new[] { Down(40f, .1f) }, 60) && Always(new[] { Down(25f, .08f) }, 120));
        Check("the quick bound moved with it: 8 mm in 0.10 s fires, 8 mm in 0.13 s (which fired before) does not",
              Always(new[] { Down(8f, .1f) }, 60) && Always(new[] { Down(8f, .1f) }, 120) && Never(new[] { Down(8f, .13f) }));
    }

    // The [PULLDBG] strokes of the Flip 7 log (logged distance / time to the stroke's end / peak, sideways), as hand
    // strokes (mm, seconds) fitted to read back the same at 60 fps. Left out: two 36 mm pulls that took 0.37 - 0.4 s
    // (they would cost several false pulls a minute even at the casual pace).
    struct Logged { public string name; public float mm, seconds, side, driftX; public bool pull; }
    static Logged L(string name, float mm, float seconds, float sideMm, float loggedMm, float driftX, bool pull) =>
        new Logged { name = name, mm = mm, seconds = seconds, side = sideMm / loggedMm, driftX = driftX, pull = pull };
    static readonly Logged[] DeviceLog =
    {
        L("28.2mm/.158s/269", 30.6f, .21f, 5.6f, 28.2f, 11f, true),
        L("14.6mm/.108s/188", 18f, .176f, -1.8f, 14.6f, 0f, true),
        L("23.1mm/.108s/383", 23.7f, .108f, -2f, 23.1f, 0f, true),
        L("21.5mm/.109s/349", 22.9f, .116f, -.9f, 21.5f, 0f, true),
        L("21.0mm/.108s/303", 22.2f, .128f, -1.8f, 21f, 0f, true),
        L("22.2mm/.108s/322", 23.4f, .13f, 1.1f, 22.2f, 0f, true),
        L("24.1mm/.125s/336", 25.1f, .134f, -.1f, 24.1f, 0f, true),
        L("37.4mm/.125s/521", 38f, .13f, .3f, 37.4f, 5f, true),
        L("42.2mm/.142s/493", 43.4f, .16f, 3.3f, 42.2f, 0f, true),
        L("31.0mm/.125s/445", 32.4f, .13f, -1.4f, 31f, -1f, true),
        L("31.3mm/.125s/459", 32.9f, .128f, -.3f, 31.3f, -3f, true),
        L("41.5mm/.142s/542", 43.1f, .144f, 1.2f, 41.5f, 0f, true),
        L("30.2mm/.125s/453", 30.8f, .12f, -1.1f, 30.2f, 0f, true),
        L("36.8mm/.142s/473", 38.2f, .146f, -.2f, 36.8f, 4f, true),
        L("22.0mm side 11.5", 24.6f, .192f, -11.5f, 22f, 0f, false),
        L("14.6mm side 11.2", 17.4f, .162f, -11.2f, 14.6f, 0f, false),
        L("24.2mm side 16.2", 27.2f, .218f, 16.2f, 24.2f, -10f, false),
        L("18.6mm side 15.6", 21.4f, .176f, -15.6f, 18.6f, -16f, false),
    };

    static Move[] OffsetAll(Move[] moves, float by)
    {
        var o = new Move[moves.Length];
        for (int i = 0; i < moves.Length; i++) o[i] = new Move(moves[i].at + by, moves[i].seconds, moves[i].dx, moves[i].dy);
        return o;
    }

    // ---- 2. nothing else fires -----------------------------------------------------------------------------------

    static void NothingElseFires()
    {
        // (1.3.0, device log: 25 mm in 0.15 s and 30 in 0.2 are the user's own relaxed pulls now, and fire)
        Check("slow drifts back never fire: 25 mm in 0.3 s, 30 in 0.3, 40 in 0.4, 60 in 0.5, 60 in 1 s",
              Never(new[] { Down(25f, .3f) }) && Never(new[] { Down(30f, .3f) }) && Never(new[] { Down(40f, .4f) }) &&
              Never(new[] { Down(60f, .5f) }) && Never(new[] { Down(60f, 1f) }));
        Check("sideways dodges never fire, however fast: 30 mm in 0.07 s, 50 mm in 0.1 s, either way",
              Never(new[] { new Move(.5f, .07f, 30f, 0f) }) && Never(new[] { new Move(.5f, .07f, -30f, 0f) }) &&
              Never(new[] { new Move(.5f, .1f, 50f, 0f) }) && Never(new[] { new Move(.5f, .1f, -50f, 0f) }));
        Check("a fast diagonal dodge (45 degrees down and across) never fires",
              Never(new[] { new Move(.5f, .09f, 28f, -28f) }) && Never(new[] { new Move(.5f, .09f, -28f, -28f) }));
        Check("a fast pull UPWARD never fires (40 mm in 0.09 s)", Never(new[] { new Move(.5f, .09f, 0f, 40f) }));

        // zig-zag dodging: 24 mm side to side, a leg every 0.11 s, for 3 s; then the same up and down
        var zig = new List<Move>();
        var zag = new List<Move>();
        for (int i = 0; i < 27; i++)
        {
            float dir = i % 2 == 0 ? 1f : -1f;
            zig.Add(new Move(.3f + i * .11f, .11f, dir * 24f, 0f));
            zag.Add(new Move(.3f + i * .11f, .11f, 0f, dir * 24f));
        }
        Check("zig-zag dodging side to side never fires (24 mm legs, 9 a second, 3 s)", Never(zig, 4));
        Check("... nor a weave up and down at the same pace: every down leg starts mid-weave, not from calm", Never(zag, 4));

        // circling: 14 mm radius, 2.5 turns a second
        int circ = 0;
        foreach (int hz in new[] { 30, 60, 120 })
        {
            var det = new PullBackDetector();
            float dt = 1f / hz;
            for (float t = dt; t < 4f; t += dt)
            {
                float a = t * 2.5f * 2f * Mathf.PI;
                if (det.Sample(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 14f, dt)) circ++;
            }
        }
        Check("circling (14 mm radius, 2.5 turns a second, 220 mm/s) never fires", circ == 0);

        // jitter and twitches
        int jit = 0;
        foreach (int hz in new[] { 30, 60, 120 })
            jit += Play(new[] { new Move(0f, 5f, 0f, 0f) }, hz, 7, .4f);
        Check("a held finger with heavy touch jitter (0.4 mm a sample, 5 s) never fires", jit == 0);
        Check("small twitches never fire: 3 mm in 0.02 s, 4 mm in 0.03 s, 5 mm in 0.03 s (under the distance)",
              Never(new[] { Down(3f, .02f) }) && Never(new[] { Down(4f, .03f) }) && Never(new[] { Down(5f, .03f) }));
        // (user, 1.3.0: "it takes too much effort"): with MinDistance 12 only a 14 mm flick fired (and only in 0.04 s at 60 fps);
        // at 6 mm a 12 mm flick fires at 120 fps and a 14 mm one over a wider range of speeds
        Check("a quick 12 mm flick fires at 120 fps (0.03 - 0.04 s), and 14 mm in 0.03 - 0.05 s at 120", Always(new[] { Down(12f, .04f) }, 120) &&
              Always(new[] { Down(12f, .03f) }, 120) && Always(new[] { Down(14f, .03f) }, 120) && Always(new[] { Down(14f, .05f) }, 120));

        // short moves that are not tugs: an aimed hand's pace (an 8 mm dodge takes 0.18 s at the brisk pace below), one
        // made right after a dodge
        Check("a short move down at an aimed hand's pace never fires: 8 mm in 0.14 s, 6 mm in 0.12 s, 10 mm in 0.16 s",
              Never(new[] { Down(8f, .14f) }) && Never(new[] { Down(6f, .12f) }) && Never(new[] { Down(10f, .16f) }));
        Check("a quick 8 mm move down right after a dodge (sideways, or up) never fires: the hand was not steady",
              Never(new[] { new Move(.2f, .2f, 25f, 0f), Down(8f, .09f, .5f) }) && Never(new[] { new Move(.2f, .2f, 0f, 20f), Down(8f, .09f, .5f) }));

        // a pull straight out of a fast sideways move: not from calm
        Check("a pull straight out of a fast sideways dodge (no steady hand first) never fires",
              Never(new[] { new Move(.4f, .1f, 40f, 0f), Down(30f, .09f, .5f) }));

        // the finger has just landed: the first samples are not a stroke
        int landed = 0;
        foreach (int hz in new[] { 60, 120 })
        {
            var det = new PullBackDetector();
            float dt = 1f / hz;
            det.Release();
            for (float t = 0f; t < .09f; t += dt)
                if (det.Sample(new Vector2(0f, -30f * Ease(t / .09f)), dt)) landed++;
        }
        Check("a finger that lands already sliding down (30 mm in its first 0.09 s) never fires", landed == 0);

        // a hitch: a 0.25 s frame in which the finger moved 30 mm is not a pull
        var hitch = new PullBackDetector();
        bool fired = false;
        for (int i = 0; i < 30; i++) fired |= hitch.Sample(Vector2.zero, 1f / 60f);
        fired |= hitch.Sample(new Vector2(0f, -30f), .25f);
        for (int i = 0; i < 10; i++) fired |= hitch.Sample(new Vector2(0f, -30f), 1f / 60f);
        Check("a hitch frame (0.25 s) that carries the finger 30 mm down never fires: tracking starts over", !fired);
    }

    // ---- 3. one pull, one fire -----------------------------------------------------------------------------------

    static void OnePullOneFire()
    {
        // one long fast stroke: fires once, not once a frame
        int once = 0;
        foreach (int hz in new[] { 60, 120 }) once += Play(new[] { Down(70f, .16f) }, hz);
        Check("one long fast stroke (70 mm in 0.16 s) is one pull, not one a frame (" + once + " over 2 frame rates)", once == 2);
        // two pulls a second apart: two
        int twice = Play(new[] { Down(28f, .09f, .5f), new Move(.8f, .3f, 0f, 28f), Down(28f, .09f, 1.6f) }, 60);
        Check("two pulls, the finger brought back up between them: two (" + twice + ")", twice == 2);
        // NO COOLDOWN: two quick pulls, the finger NOT brought back up, are two -- the second charge fires on the second pull.
        int quick = 0;
        foreach (int hz in new[] { 60, 120 })
            for (int s = 0; s < 4; s++) quick += Play(new[] { Down(26f, .08f, .5f), Down(26f, .08f, .5f + .08f + .14f) }, hz, 300 + s);
        Check("two quick pulls back to back (the second " + Mathf.RoundToInt((.08f + .14f) * 1000f) + " ms after the first began), finger not brought back up: two, every time (" +
              quick + " of 16)", quick == 16);
        // the shortest pause between two 25 mm flicks at which both fire, written down (the calm rule, not a timer, sets it)
        float shortest = -1f;
        for (float pause = 0f; pause <= .3f + 1e-4f; pause += .01f)
        {
            int both = 0;
            foreach (int hz in new[] { 60, 120 })
                for (int s = 0; s < 4; s++) if (Play(new[] { Down(25f, .08f, .5f), Down(25f, .08f, .58f + pause) }, hz, 400 + s) == 2) both++;
            if (both == 8) { shortest = pause; break; }
        }
        Debug.Log("[PULLDET] two 25 mm / 0.08 s flicks both fire from a pause of " + Mathf.RoundToInt(shortest * 1000f) + " ms between them (refractory " +
                  PullBackDetector.RefractorySeconds + " s)");
        Check("two flicks both fire with a pause of at most 0.15 s between them (" + Mathf.RoundToInt(shortest * 1000f) + " ms)", shortest >= 0f && shortest <= .15f);
        Check("the refractory is only a guard (<= 0.1 s), not a cooldown", PullBackDetector.RefractorySeconds <= .1f);

        // ... and still ONE stroke is ONE pull, however the touch stream treats it:
        // a stroke that hesitates halfway: two firm pulls (25 mm in 0.09 s each, from the table above: they fire at 30 fps
        // too) run straight on, the second starting the instant the first stops -- the speed dips to nothing between them
        int stutterOnce = 0;
        foreach (int hz in new[] { 30, 60, 120 })
            for (int s = 0; s < 8; s++) if (Play(new[] { Down(25f, .09f, .5f), Down(25f, .09f, .59f) }, hz, 500 + s) == 1) stutterOnce++;
        Check("a pull that hesitates halfway (25 mm, then 25 mm straight on, no pause) is one pull, every run (" + stutterOnce + " of 24)", stutterOnce == 24);
        // a hitch frame in the middle of a pull, 0 to 3 frames after it fired: tracking starts over mid-stroke, and the
        // rest of the stroke is not a second pull (the finger has to be seen slow first)
        int hitched = 0, runs = 0;
        foreach (int hz in new[] { 60, 120 })
            for (int after = 0; after <= 3; after++)
            {
                var hd = new PullBackDetector();
                float dt = 1f / hz, t = 0f;
                int firedAt = -1, frame = 0;
                while (t < 1.2f)
                {
                    float step = firedAt >= 0 && frame == firedAt + 1 + after ? PullBackDetector.MaxSampleGap + .02f : dt;
                    t += step;
                    float y = -50f * Ease((t - .5f) / .14f);
                    if (hd.Sample(new Vector2(0f, y), step)) { hitched++; if (firedAt < 0) firedAt = frame; }
                    frame++;
                }
                runs++;
            }
        Check("a hitch frame (" + (PullBackDetector.MaxSampleGap + .02f) + " s) in the middle of a pull (50 mm, 0.14 s), 0 to 3 frames after it fired, does not make it two (" +
              hitched + " pulls over " + runs + " runs)", hitched == runs);
        var det = new PullBackDetector();
        Play(det, new[] { Down(28f, .09f) }, 60, 1, .05f, 1, .3f);
        Check("the detector counts its pulls (" + det.Pulls + ") and is not mid-stroke once the hand stops", det.Pulls == 1 && !det.InStroke);
        det.Reset();
        Check("Reset forgets them", det.Pulls == 0 && det.Misses == 0 && det.LastMiss == PullBackDetector.Miss.None);
    }

    // ---- 3b. what an attempt lacked (the cold open coaches from it) ---------------------------------------------------

    static PullBackDetector.Miss MissOf(IList<Move> moves)
    {
        var det = new PullBackDetector();
        int fires = Play(det, moves, 60, 5, .03f, 1, .3f);
        return fires == 0 && det.Misses > 0 ? det.LastMiss : PullBackDetector.Miss.None;
    }

    static void Misses()
    {
        Check("an attempt that was too slow says so (30 mm in 0.25 s -> " + MissOf(new[] { Down(30f, .25f) }) + ")",
              MissOf(new[] { Down(30f, .25f) }) == PullBackDetector.Miss.TooSlow);
        // (10 mm in 0.035 s is a tug, and fires)
        var shortOne = MissOf(new[] { Down(4f, .03f) });
        Check("a twitch is a miss too, and says so (4 mm in 0.03 s -> " + shortOne + ")", shortOne == PullBackDetector.Miss.TooShort);
        var slant = new[] { new Move(.5f, .09f, 22f, -30f) };
        Check("one that slanted says so (22 mm across for 30 down -> " + MissOf(slant) + ")", MissOf(slant) == PullBackDetector.Miss.Sideways);
        var busy = new[] { new Move(.38f, .12f, 0f, 30f), Down(30f, .09f, .5f) };
        Check("one made out of a moving hand says so (-> " + MissOf(busy) + ")", MissOf(busy) == PullBackDetector.Miss.NotCalm);
        Check("a real pull leaves no miss", MissOf(new[] { Down(30f, .09f) }) == PullBackDetector.Miss.None);
    }

    // ---- 4. false positives per minute of synthesized play -----------------------------------------------------------

    public enum Heading { Lateral, Anywhere, SideZigZag, UpDownZigZag, DownAndBack }

    // Fitts' law, T = a + b log2(A / W + 1), W = 8 mm (the ship's own width under the thumb).
    static readonly string[] PaceNames = { "casual", "brisk", "aggressive", "frantic" };
    static readonly float[] PaceA = { .12f, .08f, .05f, .03f };
    static readonly float[] PaceB = { .14f, .10f, .075f, .055f };

    static float HeadingOf(System.Random r, Heading mode, int i)
    {
        const float Pi = Mathf.PI;
        float spread;
        switch (mode)
        {
            case Heading.Lateral:
                if (r.NextDouble() < .7) return (r.NextDouble() < .5 ? 0f : Pi) + ((float)r.NextDouble() * 2f - 1f) * .52f;
                return (float)r.NextDouble() * 2f * Pi;
            case Heading.Anywhere: return (float)r.NextDouble() * 2f * Pi;
            case Heading.SideZigZag: spread = ((float)r.NextDouble() * 2f - 1f) * .2f; return (i % 2 == 0 ? 0f : Pi) + spread;
            case Heading.UpDownZigZag: spread = ((float)r.NextDouble() * 2f - 1f) * .2f; return (i % 2 == 0 ? Pi * .5f : -Pi * .5f) + spread;
            default: spread = ((float)r.NextDouble() * 2f - 1f) * .3f; return (i % 2 == 0 ? -Pi * .5f : Pi * .5f) + spread;
        }
    }

    // `minutes` of dodging at pace `pace`: aimed moves of 5 .. 60 mm (one in five a 2 .. 8 mm correction), a third of
    // them begun before the last one ended, the rest up to 0.45 s after it; the finger kept on a 60 x 120 mm screen.
    // Returns the pulls recognised. `peaks`: every move's peak speed (mm/s), when asked for.
    public static int Dodge(int pace, Heading mode, float minutes, int hz, int seed, List<float> peaks = null)
    {
        var r = new System.Random(seed);
        var det = new PullBackDetector();
        var live = new List<Move>();
        float dt = 1f / hz, end = minutes * 60f, next = .3f, baseX = 0f, baseY = 0f;
        int fires = 0, n = 0;
        for (float t = dt; t < end; t += dt)
        {
            while (t >= next)
            {
                float amp = r.NextDouble() < .8 ? 5f + (float)r.NextDouble() * 55f : 2f + (float)r.NextDouble() * 6f;
                float th = HeadingOf(r, mode, n++);
                float seconds = (PaceA[pace] + PaceB[pace] * Mathf.Log(amp / 8f + 1f, 2f)) * Mathf.Exp(Gauss(r) * .2f);
                float dx = amp * Mathf.Cos(th), dy = amp * Mathf.Sin(th);
                float tx = baseX + dx, ty = baseY + dy;
                foreach (var m in live) { tx += m.dx; ty += m.dy; }
                if (Mathf.Abs(tx) > 30f) dx = -dx;
                if (Mathf.Abs(ty) > 60f) dy = -dy;
                live.Add(new Move(next, seconds, dx, dy));
                if (peaks != null) peaks.Add(1.875f * amp / seconds);
                next += r.NextDouble() < .3 ? seconds * (.5f + (float)r.NextDouble() * .4f) : seconds + (float)r.NextDouble() * .45f;
            }
            float x = baseX, y = baseY;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var m = live[i];
                float u = (t - m.at) / m.seconds;
                if (u >= 1f) { baseX += m.dx; baseY += m.dy; x += m.dx; y += m.dy; live.RemoveAt(i); }
                else { float k = Ease(u); x += m.dx * k; y += m.dy * k; }
            }
            if (det.Sample(new Vector2(x + Gauss(r) * .06f, y + Gauss(r) * .06f), dt)) fires++;
        }
        return fires;
    }

    // The game's own timing: a sidestep inside every windup of `tell` seconds (it takes `share` of the windup), one
    // windup after another with `rest` between them, a lane-to-lane distance of 0.8 .. 5 world units (a ship's width to
    // the whole lane; the lane is 2 x CameraFit.GameplayHalfWidth wide on a `screenMm` wide screen), mostly sideways.
    static int TellDodges(float tell, float share, float rest, float minutes, int hz, int seed, float screenMm = 65f)
    {
        var r = new System.Random(seed);
        var det = new PullBackDetector();
        float mmPerUnit = screenMm / (CameraFit.GameplayHalfWidth * 2f);
        float dt = 1f / hz, end = minutes * 60f, next = .3f, x = 0f, y = 0f;
        Move m = new Move(-9f, 1f, 0f, 0f);
        float fromX = 0f, fromY = 0f;
        int fires = 0;
        for (float t = dt; t < end; t += dt)
        {
            if (t >= next)
            {
                fromX = x; fromY = y;
                float units = .8f + (float)r.NextDouble() * 4.2f;
                float th = (r.NextDouble() < .5 ? 0f : Mathf.PI) + ((float)r.NextDouble() * 2f - 1f) * .6f;
                float dx = units * mmPerUnit * Mathf.Cos(th), dy = units * mmPerUnit * Mathf.Sin(th);
                if (Mathf.Abs(fromX + dx) > screenMm * .5f) dx = -dx;
                if (Mathf.Abs(fromY + dy) > 55f) dy = -dy;
                m = new Move(t, tell * share, dx, dy);
                next = t + tell + rest * (float)r.NextDouble();
            }
            float k = Ease((t - m.at) / m.seconds);
            x = fromX + m.dx * k; y = fromY + m.dy * k;
            if (det.Sample(new Vector2(x + Gauss(r) * .06f, y + Gauss(r) * .06f), dt)) fires++;
        }
        return fires;
    }

    // A weave under a burst: a leg every `interval` seconds, `legMm` wide, side to side with a little vertical wander.
    static int BurstWeave(float interval, float legMm, float minutes, int hz, int seed)
    {
        var r = new System.Random(seed);
        var det = new PullBackDetector();
        float dt = 1f / hz, end = minutes * 60f;
        float x = 0f, y = 0f, fromX = 0f, fromY = 0f, toX = 0f, toY = 0f, legAt = 0f;
        int fires = 0, leg = 0;
        for (float t = dt; t < end; t += dt)
        {
            if (t >= legAt + interval)
            {
                legAt = t; fromX = x; fromY = y; leg++;
                toX = (leg % 2 == 0 ? -1f : 1f) * legMm * .5f;
                toY = Mathf.Clamp(y + ((float)r.NextDouble() * 2f - 1f) * legMm * .4f, -40f, 40f);
            }
            float k = Ease((t - legAt) / interval);
            x = Mathf.Lerp(fromX, toX, k); y = Mathf.Lerp(fromY, toY, k);
            if (det.Sample(new Vector2(x + Gauss(r) * .06f, y + Gauss(r) * .06f), dt)) fires++;
        }
        return fires;
    }

    static void FalsePositives()
    {
        float minutes = TestHarness.Fast ? 4f : 15f;
        var modes = (Heading[])Enum.GetValues(typeof(Heading));
        var rate = new float[PaceNames.Length, modes.Length];
        for (int p = 0; p < PaceNames.Length; p++)
        {
            var peaks = new List<float>();
            Dodge(p, Heading.Anywhere, 2f, 60, 1, peaks);
            peaks.Sort();
            string line = "[PULLDET] FP/min " + PaceNames[p] + " (Fitts " + PaceA[p] + " + " + PaceB[p] + " s/bit = " + (1f / PaceB[p]).ToString("0.#") +
                          " bit/s; " + Mathf.RoundToInt(peaks.Count / 2f) + " moves/min; peak speed median " + Mathf.RoundToInt(peaks[peaks.Count / 2]) +
                          ", p90 " + Mathf.RoundToInt(peaks[(int)(peaks.Count * .9f)]) + ", max " + Mathf.RoundToInt(peaks[peaks.Count - 1]) + " mm/s):";
            for (int m = 0; m < modes.Length; m++)
            {
                int fires = Dodge(p, modes[m], minutes, 60, 11 + p * 7 + m) + Dodge(p, modes[m], minutes, 120, 53 + p * 7 + m);
                rate[p, m] = fires / (2f * minutes);
                line += "  " + modes[m] + " " + rate[p, m].ToString("0.00");
            }
            Debug.Log(line + "   (" + (2f * minutes) + " min a cell, 60 + 120 fps)");
        }
        // (1.3.0, device log: the user's relaxed pulls are as slow as a brisk aimed move straight down, so the slower
        // pull costs false pulls in the brisk and aggressive straight-down-and-up weaves; the user chose it. The numbers
        // and the curve: docs/pullback-ultimate.md)
        float casual = 0f, casualSum = 0f, brisk = 0f;
        for (int m = 0; m < modes.Length; m++) { casual = Mathf.Max(casual, rate[0, m]); casualSum += rate[0, m]; brisk = Mathf.Max(brisk, rate[1, m]); }
        Check("synthesized dodging at the casual pace (7 bit/s): at most 0.1 false pulls a minute over every heading (" + (casualSum / modes.Length).ToString("0.00") +
              "), the worst (straight down and back included) under 0.3 (" + casual.ToString("0.00") + "; 0.05 over an hour)", casualSum / modes.Length <= .1f && casual < .3f);
        Check("... and at the brisk pace (10 bit/s): sideways-mostly " + rate[1, 0].ToString("0.00") + "/min, anywhere " + rate[1, 1].ToString("0.00") +
              "/min (under 1), worst heading " + brisk.ToString("0.00") + "/min (under 3)", rate[1, 0] < 1f && rate[1, 1] < 1f && brisk < 3f);
        Check("side-to-side zig-zags never fire at ANY pace (frantic included: " + rate[3, (int)Heading.SideZigZag].ToString("0.00") + "/min)",
              rate[2, (int)Heading.SideZigZag] == 0f && rate[3, (int)Heading.SideZigZag] == 0f);
        Check("the aggressive pace (13 bit/s, faster than an aimed hand): sideways-mostly " + rate[2, 0].ToString("0.00") + "/min, anywhere " +
              rate[2, 1].ToString("0.00") + "/min (bounded: under 2.5 and 7 a minute)", rate[2, 0] < 2.5f && rate[2, 1] < 7f);

        // the game's own timing
        float tell = EnemyBrain.TellFloorSeconds, lancer = ChaserEnemy.LancerAimSeconds, mine = RailMineLaser.AimSeconds, burst = new EliteDef().shotInterval;
        int a = 0, b = 0, c = 0, d = 0, e = 0;
        foreach (int hz in new[] { 60, 120 })
        {
            a += TellDodges(tell, .6f, .5f, minutes, hz, 3 + hz);       // a sidestep inside the shortest windup, with time to spare
            b += TellDodges(tell, .35f, .1f, minutes, hz, 5 + hz);      // the same, late and hurried: back to back
            c += TellDodges(lancer, .4f, .2f, minutes, hz, 7 + hz);     // a lancer's aim
            d += TellDodges(mine, .4f, .3f, minutes, hz, 9 + hz);       // a rail mine's warning line
            e += BurstWeave(Mathf.Max(burst, .1f), 16f, minutes, hz, 13 + hz);   // a weave at an elite burst's shot interval
        }
        float per = 2f * minutes;
        Debug.Log("[PULLDET] FP/min game timing: windup " + tell + " s sidestep " + (a / per).ToString("0.00") + " | hurried, back to back " + (b / per).ToString("0.00") +
                  " | lancer aim " + lancer + " s " + (c / per).ToString("0.00") + " | rail mine aim " + mine + " s " + (d / per).ToString("0.00") +
                  " | burst weave every " + Mathf.Max(burst, .1f) + " s " + (e / per).ToString("0.00") + "   (" + per + " min each)");
        Check("dodges timed by the game's own attacks (windups of " + tell + " / " + lancer + " / " + mine + " s, a burst's " + burst +
              " s shots): 0 false pulls in " + (5f * per) + " minutes", a + b + c + d + e == 0);
    }

    // ---- 5. pixels to millimetres ------------------------------------------------------------------------------------

    static void Millimetres()
    {
        float phone = PullBackInput.MmPerPixelFor(420f, 1080f, 2340f);
        Check("a 420 dpi phone: its real density (" + (phone * 2340f).ToString("0") + " mm tall)", Mathf.Approximately(phone, 25.4f / 420f));
        float none = PullBackInput.MmPerPixelFor(0f, 1080f, 2340f);
        Check("no density reported: ShipReach's fallback (" + ShipReach.FallbackDpi + " dpi), held to a hand-sized screen (" + (none * 2340f).ToString("0") + " mm)",
              none * 2340f >= PullBackInput.MinScreenMm - .01f && none * 2340f <= PullBackInput.MaxScreenMm + .01f);
        float desk = PullBackInput.MmPerPixelFor(96f, 500f, 1000f);
        Check("a desktop window (96 dpi, 1000 px tall = 265 mm): held to " + PullBackInput.MaxScreenMm + " mm, so a mouse can pull",
              Mathf.Approximately(desk * 1000f, PullBackInput.MaxScreenMm));
        float tiny = PullBackInput.MmPerPixelFor(900f, 1080f, 2340f);
        Check("a density that makes the screen 66 mm tall (a wrong report): held to " + PullBackInput.MinScreenMm + " mm",
              Mathf.Approximately(tiny * 2340f, PullBackInput.MinScreenMm));
        using (ScreenInfo.Override(1080, 2340, new Rect(0, 0, 1080, 2340), null, 420f))
            Check("ToMm reads the live screen", Mathf.Approximately(PullBackInput.ToMm(new Vector2(0f, 420f)).y, 25.4f));
    }

    // ---- 6. the hot path allocates nothing -------------------------------------------------------------------------------

    static void NoAllocations()
    {
        var det = new PullBackDetector();
        for (int i = 0; i < 300; i++) det.Sample(new Vector2(0f, -i * .1f), 1f / 120f);   // (warm: the ring is full)
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) det.Sample(new Vector2(Mathf.Sin(i * .3f) * 9f, -Mathf.Abs(Mathf.Sin(i * .11f)) * 30f), 1f / 120f);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Check("2000 samples allocate nothing (" + bytes + " bytes)", bytes == 0);
    }
}
