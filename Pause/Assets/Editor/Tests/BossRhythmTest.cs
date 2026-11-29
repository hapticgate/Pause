using System.Collections.Generic;
using UnityEngine;

// THE FAST RHYTHM PATTERNS (BossRhythmPatterns, the last two rows of every boss in BossSignatureTables;
// docs/boss-rhythm-patterns.md): whirls, flip fans, stutter bursts and curtain sweeps counted in sixteenths of the boss song.
//
//   1  table     every boss has two fast patterns (phase 1 and phase 2), every rhythm stream kind is used, each fires a volley a
//                sixteenth, the speeds climb world by world and nothing reaches the ship's rows faster than a reaction time
//   2  mask      the rhythm mask is the string it was written as; a rest fires nothing
//   3  shapes    a whirl steps its angle volley by volley, a flip fan leans left then right, a stutter burst keeps its first hit's
//                aim and opens, a sweep starts on the ship's side and wipes across and back (mirrored: like scissors)
//   4  beat      on a song clock every volley of every boss's fast patterns lands on the sixteenth grid, on a sixteenth of its
//                mask, counted from the song's own bar line; the bar line swells, the phrase line crashes, a drop swells every beat
//   5  pause     a freeze fires nothing; when the song has run on meanwhile the sixteenths slept through are dropped (no catch-up
//                burst), the next volley is on the grid and in the mask again, and a stutter burst cut short re-aims
//   6  lane      THE DODGE WITHOUT A PAUSE: a ship that only walks to the telegraphed lane during the tell (at half the ship's
//                top speed) and stays in it is never hit by any fast pattern, on a phone, a tall phone and a wide screen, from
//                every start, at every phase the pattern is unlocked in, and at loop factor 20
//   7  drops     BossSpecials plays a fast pattern when the song turns into a drop, out of turn, never as the opener
public static class BossRhythmTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[RHYTHM] PASS  " : "[RHYTHM] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly string[] Names = { "Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    static readonly (int w, int h)[] Screens = { (1080, 1920), (1080, 2520), (2400, 1080) };

    public const float FollowSpeed = 3.5f;       // u/s: half the ship's top speed (DodgeBot.Speed 7)
    public const float MinFlightSeconds = .5f;   // the least time a fast shot takes from its muzzle to the ship's rows (loop 1)

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Table();
            Masks();
            Shapes();
            OnTheBeat();
            Accents();
            Pause();
            Lane();
            Drops();
        }
        finally { BossPatternScaling.LoopFactor = 1f; BossSpecials.PreferFastOnDrops = true; BossPauseCheck.Enabled = true; }
        Debug.Log("[RHYTHM] failures: " + fails);
        return fails;
    }

    static List<BossAttack> FastOf(int world)
    {
        var list = new List<BossAttack>();
        var sig = BossCatalog.ForWorld(world).signatures;
        if (sig != null) foreach (var a in sig) if (BossSpecials.IsFast(a)) list.Add(a);
        return list;
    }

    // ---- 1 ----

    static void Table()
    {
        var kinds = new HashSet<StreamKind>();
        float lastTop = 0f, firstTop = 0f;
        bool climbs = true;
        string speeds = "";
        for (int w = 0; w < 7; w++)
        {
            var sig = BossCatalog.ForWorld(w).signatures;
            var fast = FastOf(w);
            bool tail = sig != null && sig.Length == BossSignatureTables.PerBoss && fast.Count == BossSignatureTables.Fast;
            for (int i = 0; tail && i < sig.Length; i++) tail &= BossSpecials.IsFast(sig[i]) == (i >= sig.Length - BossSignatureTables.Fast);
            bool phases = fast.Count == 2 && fast[0].minPhase == 1 && fast[1].minPhase == 2;
            bool sixteenths = true, straight = true;
            float top = 0f;
            foreach (var a in fast)
                foreach (var st in a.pattern.streams)
                {
                    kinds.Add(st.kind);
                    sixteenths &= BossPatternRunner.IsRhythm(st.kind) && BossPatternRunner.IsSignature(st.kind) && Mathf.Approximately(st.beats, .5f) && st.interval >= BossPatternScaling.MinInterval;
                    straight &= st.rail == BossRailMode.Absorb && st.speed >= 3.5f && st.speed <= 5.2f;
                    top = Mathf.Max(top, st.speed);
                }
            if (w == 0) firstTop = top;
            climbs &= top >= lastTop - 1e-4f;
            lastTop = top;
            speeds += (w > 0 ? ", " : "") + top.ToString("F1");
            Check(Names[w] + ": two fast patterns close its table (" + string.Join(", ", fast.ConvertAll(a => a.name)) + "), unlocked at phase 1 and phase 2, a volley a sixteenth, straight shots at 3.5-5.2 u/s",
                  tail && phases && sixteenths && straight);
        }
        Check("every rhythm stream kind has a boss (" + kinds.Count + " of 4)", kinds.Count == 4);
        Check("the fast speeds never drop from one world to the next (" + speeds + " u/s), and the first boss is no warm-up (4 u/s or more)", climbs && lastTop <= 5.2f && firstTop >= 4f);

        // readable-fast: from a muzzle to the ship's rows is never under MinFlightSeconds on loop 1
        var sim = new PatternSim();
        float fall = Mathf.Min(sim.emitters[0].y, Mathf.Min(sim.emitters[1].y, sim.emitters[3].y)) - sim.zoneTop;
        Check("the fastest loop-1 shot (" + lastTop.ToString("F1") + " u/s) takes " + (fall / lastTop).ToString("F2") + " s from the lowest muzzle to the ship's rows (>= " + MinFlightSeconds + " s, after a " + BossSignatureTables.Tell + " s tell)",
              fall / lastTop >= MinFlightSeconds && BossSignatureTables.Tell >= .5f);
    }

    // ---- 2 ----

    static void Masks()
    {
        int m = BossRhythm.Mask("xxx-----xxx-----");
        bool hits = BossRhythm.Hits(m, 0) && BossRhythm.Hits(m, 2) && !BossRhythm.Hits(m, 3) && !BossRhythm.Hits(m, 7) && BossRhythm.Hits(m, 8) && BossRhythm.Hits(m, 10) && !BossRhythm.Hits(m, 15);
        Check("mask \"xxx-----xxx-----\": sixteenths 0-2 and 8-10 play, the rest are silent (" + BossRhythm.HitsPerBar(m) + " hits a bar); slot 16 is slot 0 again",
              hits && BossRhythm.HitsPerBar(m) == 6 && BossRhythm.Hits(m, 16) && !BossRhythm.Hits(m, 19));
        int tres = BossRhythm.Mask("x--x--x-");
        Check("a short mask repeats across the bar (the tresillo x--x--x- twice: " + BossRhythm.HitsPerBar(tres) + " hits); no mask plays every sixteenth",
              BossRhythm.HitsPerBar(tres) == 6 && BossRhythm.Hits(tres, 11) && !BossRhythm.Hits(tres, 12) && BossRhythm.Mask(null) == 0 && BossRhythm.Hits(0, 5) && BossRhythm.HitsPerBar(0) == 16);

        // a rest fires nothing and is not an emission (timed fallback: the stream's own volleys are the sixteenths)
        var st = Stream(StreamKind.FlipFan);
        st.mask = BossRhythm.Mask("xx--"); st.count = 2; st.spread = 10f; st.duration = 3.2f;
        var sim = Far();
        var runner = new BossPatternRunner();
        runner.Begin(One(st), sim, 1f, 3, 0f);
        var slots = new List<int>();
        for (float t = 0f; t < 3.15f; t += .05f)
        {
            int before = runner.Emissions, fires = sim.fires;
            runner.Step(.05f);
            if (runner.Emissions > before) slots.Add(runner.Slot);
            else if (sim.fires != fires) slots.Add(-1);
            sim.Advance(.05f);
        }
        bool only = slots.Count >= 8;
        foreach (int sl in slots) only &= sl >= 0 && sl % 4 < 2;
        Check("timed fallback: a stream with the mask xx-- fires on sixteenths " + string.Join(",", slots) + " only (two on, two silent), " + sim.fires + " shots", only && sim.fires == slots.Count * 2);
    }

    // ---- helpers ----

    static PatternStream Stream(StreamKind kind) => new PatternStream { kind = kind, parts = new[] { 0 }, duration = 3f, interval = .15f, beats = .5f, speed = 4f };
    static BossPattern One(PatternStream st) => new BossPattern { name = "rhythm", streams = new[] { st } };

    // a stage with no ship rows in view: nothing is dropped for the lane, so a volley's shots are exactly its shape
    static PatternSim Far()
    {
        var sim = new PatternSim { cap = 256 };
        sim.zoneTop = sim.zoneBottom = -90f;   // (out of the lane check's reach at any speed)
        return sim;
    }

    static PatternSim Stage(int sw, int sh)
    {
        var sim = new PatternSim { cap = 256 };
        sim.FitLane(sw, sh);
        return sim;
    }

    // the headings (degrees, -180..0 below the boss) of the shots fired this step
    static List<float> NewHeadings(PatternSim sim)
    {
        var list = new List<float>();
        for (int i = 0; i < sim.cap; i++)
            if (sim.shots[i].alive && sim.shots[i].age <= 0f) list.Add(Mathf.Atan2(sim.shots[i].v.y, sim.shots[i].v.x) * Mathf.Rad2Deg);
        list.Sort();
        return list;
    }

    static float Mean(List<float> v) { float s = 0f; foreach (float x in v) s += x; return v.Count > 0 ? s / v.Count : 0f; }

    // Plays a single-stream pattern on its own timer; returns each volley's headings.
    static List<List<float>> Volleys(PatternStream st, PatternSim sim, float seconds, System.Action<int> beforeStep = null)
    {
        var runner = new BossPatternRunner();
        runner.Begin(One(st), sim, 1f, 3, 0f);
        var volleys = new List<List<float>>();
        int n = 0;
        for (float t = 0f; t < seconds; t += .05f, n++)
        {
            beforeStep?.Invoke(n);
            int before = sim.fires;
            runner.Step(.05f);
            if (sim.fires > before) volleys.Add(NewHeadings(sim));
            sim.Advance(.05f);
        }
        return volleys;
    }

    // ---- 3 ----

    static void Shapes()
    {
        // whirl: one arm, 20 degrees a volley
        var whirl = Stream(StreamKind.Whirl);
        whirl.count = 1; whirl.rotStep = 20f; whirl.duration = 1.4f;
        var v = Volleys(whirl, Far(), .7f);
        bool steps = v.Count >= 4;
        for (int k = 0; steps && k < 4; k++) steps &= v[k].Count == 1 && Mathf.Abs(v[k][0] - (-90f + 20f * k)) < .01f;
        Check("whirl: the arm steps 20 deg every volley (" + string.Join(", ", v.ConvertAll(x => x.Count > 0 ? x[0].ToString("F0") : "-")) + "), whatever the tempo", steps);

        // flip fan: 3 shots 20 wide, leaning 15 left, then right
        var flip = Stream(StreamKind.FlipFan);
        flip.count = 3; flip.spread = 20f; flip.angle = 15f; flip.duration = 1f;
        v = Volleys(flip, Far(), .9f);
        bool alt = v.Count >= 4;
        for (int k = 0; alt && k < 4; k++) alt &= v[k].Count == 3 && Mathf.Abs(Mean(v[k]) - (-90f + (k % 2 == 0 ? 15f : -15f))) < .01f && Mathf.Abs(v[k][2] - v[k][0] - 20f) < .01f;
        Check("flip fan: fans of 3 across 20 deg leaning +15, -15, +15, -15 deg of straight down (" + string.Join(", ", v.ConvertAll(x => Mean(x).ToString("F0"))) + ")", alt);

        // stutter: bursts of three (xxx-----); the ship crosses the lane between the bursts
        var stut = Stream(StreamKind.Stutter);
        stut.mask = BossRhythm.Mask("xxx-----"); stut.count = 2; stut.spread = 10f; stut.amp = 6f; stut.duration = 2.4f;
        var sim = Far();
        sim.player = new Vector2(1.5f, -3.2f);
        v = Volleys(stut, sim, 2f, n => { if (n == 2) sim.player = new Vector2(-1.5f, -3.2f); });
        float aimA = Mathf.Atan2(-3.2f - sim.emitters[0].y, 1.5f - sim.emitters[0].x) * Mathf.Rad2Deg, aimB = Mathf.Atan2(-3.2f - sim.emitters[0].y, -1.5f - sim.emitters[0].x) * Mathf.Rad2Deg;
        bool burst = v.Count >= 6;
        for (int k = 0; burst && k < 6; k++)
        {
            float aim = k < 3 ? aimA : aimB;
            burst &= v[k].Count == 2 && Mathf.Abs(Mean(v[k]) - aim) < .05f && Mathf.Abs(v[k][1] - v[k][0] - (10f + 6f * (k % 3))) < .05f;
        }
        Check("stutter: a burst of three keeps the aim of its first hit although the ship has moved (" + aimA.ToString("F0") + " deg) and opens 10, 16, 22 deg; the next burst re-aims (" + aimB.ToString("F0") + " deg)", burst);

        // sweep: starts on the ship's side, wipes 10 deg a volley across 80 deg and back
        foreach (float px in new[] { 1f, -1f })
        {
            var sweep = Stream(StreamKind.Sweep);
            sweep.spread = 80f; sweep.rotStep = 10f; sweep.duration = 2f;
            var s2 = Far();
            s2.player = new Vector2(px, -3.2f);
            v = Volleys(sweep, s2, 1.9f);
            bool wipes = v.Count >= 12 && s2.marks > 0;
            float side = px > 0f ? 1f : -1f;
            for (int k = 0; wipes && k < 12; k++)
            {
                float off = k <= 8 ? 40f - 10f * k : -40f + 10f * (k - 8);
                wipes &= v[k].Count == 1 && Mathf.Abs(v[k][0] - (-90f + side * off)) < .01f;
            }
            Check("sweep (ship at x " + px + "): the curtain starts on the ship's side (" + (v.Count > 0 && v[0].Count > 0 ? v[0][0].ToString("F0") : "-") + " deg), wipes 10 deg a volley to the far side and comes back; its first line is telegraphed", wipes);
        }
        var scissors = Stream(StreamKind.Sweep);
        scissors.spread = 80f; scissors.rotStep = 10f; scissors.mirror = true; scissors.duration = 1f;
        v = Volleys(scissors, Far(), .9f);
        bool mirrored = v.Count >= 4;
        foreach (var volley in v) mirrored &= volley.Count == 2 && Mathf.Abs(volley[0] + volley[1] + 180f) < .01f;
        Check("mirrored sweep: two curtains, mirror images about straight down, closing like scissors", mirrored);
    }

    // ---- 4 ----

    sealed class Song : IMusicBeatSource
    {
        public double now, spb = .4;
        public System.Func<double, string> kindAt;       // null: "drive" throughout
        public System.Func<double, int> sectionAt;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => spb;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
        public MusicMoment MusicNow => At(now);
        public MusicMoment MusicAhead(double beats) => At(now + beats);
        MusicMoment At(double beat) => new MusicMoment { energy = .5f, bass = .5f, accent = .5f, kind = kindAt != null ? kindAt(beat) : "drive", section = sectionAt != null ? sectionAt(beat) : 0 };
    }

    struct Volley { public double beat; public int shots, slot; }

    // Plays a pattern on a 150 bpm song clock at 60 fps from `startBeat`; `frozen(frame)` = the game is frozen that frame (the
    // song runs on, nothing is stepped). Returns every volley.
    static List<Volley> PlayOnSong(BossPattern pat, PatternSim sim, Song song, float rate, BeatTuning tune, double startBeat, int frames, System.Func<int, bool> frozen, out BossPatternRunner runner, List<int> frameOf = null)
    {
        runner = new BossPatternRunner();
        song.now = startBeat;
        runner.Begin(pat, sim, rate, 7, 0f, song, tune);
        runner.StartOnBeat(startBeat);
        var volleys = new List<Volley>();
        for (int f = 0; f < frames; f++)
        {
            song.now = startBeat + f / 60.0 / song.spb;
            if (frozen != null && frozen(f)) continue;
            int before = runner.Emissions, fires = sim.fires;
            runner.Step(1f / 60f, 1f / 60f);
            if (runner.Emissions > before)
            {
                volleys.Add(new Volley { beat = runner.LastScheduledBeat, shots = sim.fires - fires, slot = runner.Slot });
                frameOf?.Add(f);
            }
            sim.Advance(1f / 60f);
        }
        return volleys;
    }

    static bool OnGrid(double beat) => System.Math.Abs(beat / BossPatternRunner.GridBeats - System.Math.Round(beat / BossPatternRunner.GridBeats)) < 1e-6;
    static int SlotOf(double beat) => (int)(System.Math.Round((beat - System.Math.Floor(beat / 4.0 + 1e-9) * 4.0) / BossPatternRunner.GridBeats)) % 16;

    static void OnTheBeat()
    {
        for (int w = 0; w < 7; w++)
            foreach (var a in FastOf(w))
            {
                var st = a.pattern.streams[0];
                bool ok = a.pattern.streams.Length == 1;
                int worstVolleys = 999; string seen = "";
                // every phase it plays in; a start on a bar line and one two beats into a bar (the mask is the SONG's bar, not the pattern's)
                for (int phase = a.minPhase; phase <= 3; phase++)
                    foreach (double start in new[] { 16.0, 22.0 })
                    {
                        var sim = Far();
                        var vol = PlayOnSong(a.pattern, sim, new Song(), BossSignatureTuning.RateForPhase(phase), BossBeatTuning.For(w), start, 60 * 6, null, out var runner);
                        var slots = new HashSet<int>();
                        double last = double.NaN;
                        foreach (var v in vol)
                        {
                            ok &= OnGrid(v.beat) && v.beat >= start - 1e-6 && v.slot == SlotOf(v.beat) && BossRhythm.Hits(st.mask, v.slot);
                            ok &= double.IsNaN(last) || v.beat - last >= BossPatternRunner.GridBeats - 1e-6;
                            last = v.beat;
                            slots.Add(v.slot);
                        }
                        ok &= runner.LastEmitLateBeats < .1 && slots.Count == BossRhythm.HitsPerBar(st.mask);
                        worstVolleys = Mathf.Min(worstVolleys, vol.Count);
                        if (seen.Length == 0) { var l = new List<int>(slots); l.Sort(); seen = string.Join(",", l); }
                    }
                Check(Names[w] + " / " + a.name + ": on the song every volley is on a sixteenth of the grid and of its mask (sixteenths " + seen + " of the bar, " + BossRhythm.HitsPerBar(st.mask) + " a bar), from a bar line or mid-bar, at every phase (" + worstVolleys + " volleys at least)",
                      ok && worstVolleys >= 12);
            }
    }

    static void Accents()
    {
        // a flip fan of 3, +2 on the bar line, a ring of 6 on the phrase line
        var st = Stream(StreamKind.FlipFan);
        st.count = 3; st.spread = 20f; st.angle = 10f; st.swell = 2; st.crash = 6; st.duration = 9f;
        var vol = PlayOnSong(One(st), Far(), new Song(), 1f, new BeatTuning { beatsScale = .5f }, 0, 60 * 9, null, out _);
        int plain = 0, bars = 0, phrases = 0, wrong = 0;
        foreach (var v in vol)
        {
            bool bar = System.Math.Abs(v.beat % 4) < 1e-6, phrase = System.Math.Abs(v.beat % 16) < 1e-6;
            int want = phrase ? 11 : bar ? 5 : 3;
            if (v.shots != want) wrong++;
            if (phrase) phrases++; else if (bar) bars++; else plain++;
        }
        Check("accents: a sixteenth carries 3 shots (" + plain + " volleys), a bar line 5 (" + bars + "), a phrase line -- every " + BossPatternRunner.PhraseBars + " bars -- 5 and a ring of 6 (" + phrases + "); " + wrong + " volleys off",
              wrong == 0 && plain > 60 && bars >= 3 && phrases >= 2);

        // a drop: every beat swells, not only the bar line
        var drop = new Song { kindAt = b => "drop" };
        vol = PlayOnSong(One(st), Far(), drop, 1f, new BeatTuning { beatsScale = .5f }, 0, 60 * 5, null, out _);
        wrong = 0; int beats = 0;
        foreach (var v in vol)
        {
            bool beat = System.Math.Abs(v.beat - System.Math.Round(v.beat)) < 1e-6, phrase = System.Math.Abs(v.beat % 16) < 1e-6;
            if (beat) beats++;
            if (v.shots != (phrase ? 11 : beat ? 5 : 3)) wrong++;
        }
        Check("the drop steps it up: in a drop every beat carries the swell (" + beats + " beats of 5 shots, the sixteenths between them 3; " + wrong + " volleys off)", wrong == 0 && beats >= 10);
    }

    // ---- 5 ----

    static void Pause()
    {
        const int Freeze0 = 80, Freeze1 = 230;   // frozen for 2.5 s of the song (6.25 beats) from 1.33 s in
        for (int w = 0; w < 7; w++)
            foreach (var a in FastOf(w))
            {
                var st = a.pattern.streams[0];
                float rate = BossSignatureTuning.RateForPhase(3);
                var free = PlayOnSong(a.pattern, Far(), new Song(), rate, BossBeatTuning.For(w), 16, 60 * 9, null, out _);
                var sim = Far();
                var frames = new List<int>();
                var vol = PlayOnSong(a.pattern, sim, new Song(), rate, BossBeatTuning.For(w), 16, 60 * 9, f => f >= Freeze0 && f < Freeze1, out _, frames);
                double resumeBeat = 16 + Freeze1 / 60.0 / .4, frameBeats = 1 / 60.0 / .4;
                int most = 0, mostFree = 0, replayed = 0, off = 0, sameFrame = 0, firstAfter = -1;
                foreach (var v in free) mostFree = Mathf.Max(mostFree, v.shots);
                for (int i = 0; i < vol.Count; i++)
                {
                    most = Mathf.Max(most, vol[i].shots);
                    if (frames[i] >= Freeze1)
                    {
                        if (firstAfter < 0) firstAfter = i;
                        if (vol[i].beat < resumeBeat - frameBeats - 1e-6) replayed++;   // a sixteenth from inside the freeze
                    }
                    if (!OnGrid(vol[i].beat) || !BossRhythm.Hits(st.mask, vol[i].slot) || vol[i].slot != SlotOf(vol[i].beat)) off++;
                    if (i > 0 && frames[i] == frames[i - 1]) sameFrame++;
                }
                // the same pattern in game time: the freeze removed nothing and added nothing (the volleys slept through are simply gone)
                Check(Names[w] + " / " + a.name + ": frozen for 2.5 s of the song, it fires nothing meanwhile and resumes on the grid and its mask (" + vol.Count + " volleys, " + free.Count + " unfrozen; "
                      + replayed + " replayed from the freeze, " + sameFrame + " doubled up in a frame, " + off + " off the grid, the biggest volley " + most + " shots vs " + mostFree + ")",
                      firstAfter > 0 && replayed == 0 && sameFrame == 0 && off == 0 && most <= mostFree + st.crash + st.swell + 2 && Mathf.Abs(vol.Count - free.Count) <= 3 && sim.fires > 0);
            }

        // a stutter burst cut by the freeze re-aims: xxxxxxxx-------- frozen after its third hit, the ship moved meanwhile
        var stut = Stream(StreamKind.Stutter);
        stut.mask = BossRhythm.Mask("xxxxxxxx--------"); stut.count = 1; stut.duration = 6f;
        var s2 = Far();
        s2.player = new Vector2(1.6f, -3.2f);
        var song = new Song();
        var runner = new BossPatternRunner();
        runner.Begin(One(stut), s2, 1f, 3, 0f, song, new BeatTuning { beatsScale = .5f });
        runner.StartOnBeat(0);
        var heads = new List<float>();
        for (int f = 0; f < 60; f++)
        {
            song.now = f / 60.0 / song.spb;
            if (f >= 16 && f < 28) { s2.player = new Vector2(-1.6f, -3.2f); continue; }   // frozen .2 s: two sixteenths of the burst are slept through
            int before = s2.fires;
            runner.Step(1f / 60f, 1f / 60f);
            if (s2.fires > before) heads.AddRange(NewHeadings(s2));
            s2.Advance(1f / 60f);
        }
        float right = Mathf.Atan2(-3.2f - s2.emitters[0].y, 1.6f - s2.emitters[0].x) * Mathf.Rad2Deg, left = Mathf.Atan2(-3.2f - s2.emitters[0].y, -1.6f - s2.emitters[0].x) * Mathf.Rad2Deg;
        bool reaims = heads.Count >= 4 && heads.Count <= 6 && Mathf.Abs(heads[0] - right) < .05f && Mathf.Abs(heads[1] - right) < .05f && Mathf.Abs(heads[heads.Count - 1] - left) < .05f;
        Check("a stutter burst cut short by a freeze does not finish on its old aim: its hits after the freeze are aimed where the ship is now (" + string.Join(", ", heads.ConvertAll(h => h.ToString("F0"))) + " deg; before " + right.ToString("F0") + ", after " + left.ToString("F0") + "), and the two sixteenths slept through never fire",
              reaims);
    }

    // ---- 6 ----

    // The lane follower: during the tell the ship walks (FollowSpeed) from `start` to where the lane is marked, then keeps to the
    // lane's centre. Returns the least clearance between its hull and any shot (negative = a hit), over the pattern and its tail.
    static float Follow(BossPattern pat, PatternSim sim, float startX, float rate, out int fired, out int peak)
    {
        const float dt = .02f;
        sim.Reset();
        var ship = new Vector2(startX, -3.2f);
        sim.player = ship;
        var runner = new BossPatternRunner();
        runner.Begin(pat, sim, rate, 5, BossSignatureTables.Tell);
        float worst = 99f;
        for (float t = 0f; t < BossSignatureTables.Tell; t += dt)
        {
            ship.x = Mathf.MoveTowards(ship.x, runner.SafeLaneX(0f), FollowSpeed * dt);
            sim.player = ship;
        }
        float clock = 0f;
        while (clock < pat.Duration + 3.2f)
        {
            if (clock < pat.Duration) runner.Step(dt);
            sim.Advance(dt);
            clock += dt;
            ship.x = Mathf.MoveTowards(ship.x, runner.SafeLaneX(clock), FollowSpeed * dt);
            sim.player = ship;
            for (int i = 0; i < sim.cap; i++)
            {
                if (!sim.shots[i].alive) continue;
                float d = (sim.shots[i].p - ship).magnitude - sim.shots[i].r - PatternSim.ShipRadius;
                if (d < worst) worst = d;
            }
        }
        fired = sim.fired; peak = sim.maxLive;
        return worst;
    }

    static void Lane()
    {
        foreach (float loop in new[] { 1f, 20f })
        {
            BossPatternScaling.LoopFactor = loop;
            for (int w = 0; w < 7; w++)
                foreach (var a in FastOf(w))
                {
                    float worst = 99f; int shots = 0, peak = 0, runs = 0, off = 0, dropped = 0;
                    string where = "";
                    foreach (var (sw, sh) in Screens)
                        for (int phase = loop > 1f ? 3 : a.minPhase; phase <= 3; phase++)
                        {
                            var sim = Stage(sw, sh);
                            foreach (float share in new[] { -1f, -.6f, 0f, .6f, 1f })
                            {
                                float c = Follow(a.pattern, sim, share * sim.shipHalf, BossSignatureTuning.RateForPhase(phase), out int fired, out int live);
                                if (c < worst) { worst = c; where = sw + "x" + sh + " phase " + phase + " start " + (share * sim.shipHalf).ToString("F1"); }
                                shots += fired; peak = Mathf.Max(peak, live); off += sim.offView; dropped += sim.dropped; runs++;
                            }
                        }
                    Check(Names[w] + " / " + a.name + (loop > 1f ? " at loop factor 20" : "") + ": a ship that walks to the telegraphed lane at " + FollowSpeed + " u/s during the tell and stays in it is never hit -- no pause spent (least clearance "
                          + worst.ToString("F2") + " u, " + where + "; " + runs + " runs on 3 screens, " + shots + " shots, " + peak + " live at most, " + off + " spawned off view)",
                          worst > .05f && shots > 0 && peak <= BossSignatureTuning.MaxLive && off == 0 && dropped == 0);
                }
        }
        BossPatternScaling.LoopFactor = 1f;
    }

    // ---- 7 ----

    static void Drops()
    {
        BossPauseCheck.Enabled = false;   // the rotation alone (the pause check takes a pattern's place: BossPauseCheckTest)
        for (int w = 0; w < 7; w++)
        {
            var boss = BossCatalog.ForWorld(w);
            var fast = FastOf(w);
            // the song: a drive, a drop from beat 44, a breakdown from 96, a second drop from 108
            var song = new Song
            {
                kindAt = b => b < 44 ? "drive" : b < 96 ? "drop" : b < 108 ? "breakdown" : "drop",
                sectionAt = b => b < 44 ? 0 : b < 96 ? 1 : b < 108 ? 2 : 3,
            };
            var fired = new List<string>(); var onDrop = new List<bool>(); var landings = new List<double>();
            var specials = new BossSpecials(boss, w, true);
            specials.Begin(song, 0);
            for (double beat = 0; beat < 150; beat += .05)
            {
                song.now = beat;
                var a = specials.Due(song, .02f, .5f);   // phase 2: both fast patterns are unlocked
                if (a == null) continue;
                if (a.signature) { fired.Add(a.name); onDrop.Add(specials.LastSignatureOnDrop); landings.Add(specials.LastLanding); }
                specials.Done();
            }
            // landings: the opener at beat 12, then 48 (the drop began at 44), 80 (deep in the drop), 112 (the second drop began at 108), 144
            bool shape = fired.Count >= 5 && landings[0] == 12 && landings[1] == 48 && landings[2] == 80 && landings[3] == 112;
            bool picks = shape && !onDrop[0] && !BossSpecials.IsFast(Find(boss, fired[0])) && onDrop[1] && fired[1] == fast[0].name && !onDrop[2] && fired[2] == boss.signatures[1].name
                      && onDrop[3] && fired[3] == fast[1].name && !onDrop[4] && fired[4] == boss.signatures[2].name && specials.FastOnDrops == 2;
            Check(Names[w] + ": where the song turns into a drop the boss plays a fast pattern, out of turn (" + string.Join(" | ", fired) + " at beats " + string.Join(", ", landings) + "); the rotation keeps its place", picks);

            // the opener is never the fast one, even when the song opens on a drop; and with the switch off nothing changes
            var hot = new Song { kindAt = b => b < 8 ? "breakdown" : "drop", sectionAt = b => b < 8 ? 0 : 1 };
            var opener = new BossSpecials(boss, w, true);
            opener.Begin(hot, 0);
            string first = null;
            for (double beat = 0; beat < 20 && first == null; beat += .05)
            {
                hot.now = beat;
                var a = opener.Due(hot, .02f, .5f);
                if (a != null) { if (a.signature) first = a.name; opener.Done(); }
            }
            BossSpecials.PreferFastOnDrops = false;
            var plain = new BossSpecials(boss, w, true);
            plain.Begin(song, 0);
            var order = new List<string>();
            for (double beat = 0; beat < 150; beat += .05)
            {
                song.now = beat;
                var a = plain.Due(song, .02f, .5f);
                if (a == null) continue;
                if (a.signature) order.Add(a.name);
                plain.Done();
            }
            BossSpecials.PreferFastOnDrops = true;
            bool rotation = order.Count >= 4 && plain.FastOnDrops == 0;
            for (int i = 0; rotation && i < 4; i++) rotation &= order[i] == boss.signatures[i].name;
            Check(Names[w] + ": the fight's first pattern is the rotation's first shape even when the song opens on a drop (" + first + "); with PreferFastOnDrops off the rotation is the table's order", first == boss.signatures[0].name && rotation);
        }
    }

    static BossAttack Find(BossDef boss, string name)
    {
        foreach (var a in boss.signatures) if (a.name == name) return a;
        return null;
    }
}
