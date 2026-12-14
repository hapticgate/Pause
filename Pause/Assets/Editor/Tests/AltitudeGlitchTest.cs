using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE DENIED CLIMB'S TEXT AND THE ALTITUDE HAPTICS (docs/altitude-change.md; AltitudeGlitchText, AltitudeFeel):
//
//   Glyphs     every glyph the sequence can show (the pools, the noise fragments, fresh hex, "ASCENDING", both lock lines) is
//              in Orbitron Bold's cmap, read straight from the .ttf (no tofu); the ASCII pools are plain printable ASCII; the
//              banner face gets the Orbitron pools, the built-in face the ASCII ones; every glyph actually shown is drawable.
//   Sequence   "ASCENDING" first, exact and still once popped in, no fragments; then the hack (.6-1.0 s) corrupts it and
//              decodes the lock line, clean by its end; the hand-over comes only at the lock (Reveal), once, word for word;
//              a reset lets go without handing over.
//   Fit        on an iPhone 15, 1080x1920, 1080x2520, 1080x2640 and an iPad, both lock lines: at every tick of both stages a
//              line is never wider than its settled self and stays inside the safe area (ghost split and outline included),
//              the slab (jolt included) stays inside, and every fragment and bar is inside the safe area with margin.
//   Live       on the real backdrop (Desert, Tide): "ASCENDING" comes AscendLead before the pull-up, the hack runs through the
//              pull-up, and the lock line reaches the banner ON the lock -- the same frame as the hit (the impact, the shake,
//              the red pulses, the music cut, the haptics); the cannons keep firing and the pass stays hostile (the elites'
//              gate) from "ASCENDING" through the warning, and the dogfight gets its second wave at the lock. Frost and
//              Desert: one haptic pattern on the dive, one on each climb (Desert: the pull-up's ignition, cut before the lock,
//              then "ALTITUDE RESTORED"'s), no move's tap while the denied pattern runs; with OPTIONS > VIBRATION off
//              nothing reaches the device.
//   View       the view itself, built and drawn in edit mode on the real path over the real backdrop (Desert, Tide; user,
//              playtest 2026-11-30 on the Tide: "the weird jibrish didnt show"): during the GLITCH beat the fragments and
//              shade bars are actually spawned (most slots lit early), visible (enabled, alpha > 0, no CanvasGroup fading
//              them), on screen inside the safe area, each held at least HoldTicks ticks, wearing the ink keyline (outline
//              and drop; >= 3:1 against every fragment colour); the canvas is a screen-space overlay sorted above every
//              other canvas in the scene (WorldBanner's 600 included), so no backdrop layer -- the water, its overlays,
//              the alive layers -- can draw over it; nothing in it covers the field (no bar over 6 % of the screen).
//
//   Unity -batchmode -quit -projectPath <abs>/Pause -executeMethod AltitudeGlitchTest.Run
public static class AltitudeGlitchTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[GLITCH] PASS  " : "[GLITCH] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const string FontPath = "Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf";
    const float Dt = 1f / 30f;
    static readonly string Asc = AltitudeTuning.AscendBanner;

    struct Device
    {
        public string name; public int w, h; public Rect safe; public float dpi; public bool ios;
        public Device(string name, int w, int h, Rect safe, float dpi, bool ios) { this.name = name; this.w = w; this.h = h; this.safe = safe; this.dpi = dpi; this.ios = ios; }
    }

    static readonly Device[] Devices =
    {
        new Device("iPhone 15 1179x2556", 1179, 2556, new Rect(0, 102, 1179, 2556 - 177 - 102), 460f, true),
        new Device("1080x1920", 1080, 1920, new Rect(0, 0, 1080, 1920), 420f, false),
        new Device("1080x2520", 1080, 2520, new Rect(0, 0, 1080, 2520 - 96), 400f, false),
        new Device("1080x2640", 1080, 2640, new Rect(0, 63, 1080, 2640 - 63 - 120), 400f, false),
        new Device("iPad 2048x2732", 2048, 2732, new Rect(0, 40, 2048, 2732 - 48 - 40), 264f, true),
    };

    static Font font;
    static HashSet<int> cmap;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        try
        {
            Check("the banner face (Orbitron Bold) loads", font != null);
            if (font == null) return fails;
            cmap = ReadCmap(Path.Combine(Path.GetDirectoryName(Application.dataPath), FontPath));
            Check("Orbitron Bold's cmap reads (" + cmap.Count + " code points)", cmap.Count > 90);
            AltitudeGlitchText.FontOverride = font;
            Glyphs();
            Sequence();
            foreach (var d in Devices) foreach (string w in new[] { "Desert", "Tide" }) Fit(d, AltitudeTuning.LockBanner(w));
            Measured();
            Haptics.SupportedSource = () => true;
            Live("Frost", true);
            Live("Desert", true);
            Live("Tide", true);
            Live("Frost", false);
            Live("Desert", false);
            View("Desert");
            View("Tide");
        }
        finally
        {
            AltitudeGlitchText.FontOverride = null;
            AltitudeGlitchText.ViewInEditMode = false;
            AltitudeGlitchText.Reset();
            Haptics.ResetHooks();
            AltitudeChange.InputOverride = null;
            AltitudeChange.BannerOverride = null;
            GroundCannons.AllowOverride = null;
            AltitudeSpeed.Enabled = true;
            EliteSystem.PlayerOverride = null;
            AltitudeChange.Reset();
            EliteSystem.Clear();
            Time.timeScale = 1f;
            foreach (string w in new[] { "Frost", "Desert", "Tide" }) BackdropVariants.For(w).Reset();
        }
        Debug.Log("[GLITCH] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    // ------------------------------------------------------------------ glyphs --

    static string Missing(string s)
    {
        var miss = new List<char>();
        foreach (char c in s) if (c != '\n' && !cmap.Contains(c) && !miss.Contains(c)) miss.Add(c);
        return new string(miss.ToArray());
    }

    static void Collect(HashSet<char> shown, AltitudeGlitchText.Frame f)
    {
        if (f.Title != null) foreach (char c in f.Title) shown.Add(c);
        if (f.Sub != null) foreach (char c in f.Sub) shown.Add(c);
        for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++) if (f.NoiseOn[i]) foreach (char c in f.Noise[i]) shown.Add(c);
    }

    static void Glyphs()
    {
        string all = AltitudeGlitchText.DecodeGlyphs + string.Concat(AltitudeGlitchText.NoiseTokens) + "0123456789ABCDEFx" + Asc +
                     AltitudeTuning.LockBanner("Desert") + AltitudeTuning.LockBanner("Tide");
        string miss = Missing(all);
        Check("every glyph the sequence can show is in Orbitron Bold (missing: '" + miss + "')", miss.Length == 0);
        string ascii = AltitudeGlitchText.DecodeAscii + string.Concat(AltitudeGlitchText.NoiseAscii);
        bool plain = true;
        foreach (char c in ascii) if (c < 32 || c > 126 || c == '^') plain = false;
        Check("the fallback pools are plain printable ASCII (and in Orbitron too: '" + Missing(ascii) + "' missing)", plain && Missing(ascii).Length == 0);
        Check("no '^' (the one ASCII glyph Orbitron lacks), no box drawing, no blocks in any pool",
              all.IndexOf('^') < 0 && !HasRange(all, 0x2500, 0x259F) && !HasRange(ascii, 0x2500, 0x259F) && !cmap.Contains('^'));
        Check("the banner face gets the Orbitron pools, the built-in face the ASCII ones",
              AltitudeGlitchText.UsesOrbitronPools(font) && !AltitudeGlitchText.UsesOrbitronPools(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")) &&
              !AltitudeGlitchText.UsesOrbitronPools(null));
        var shown = new HashSet<char>();
        foreach (string w in new[] { "Desert", "Tide" })
            for (int seed = 1; seed <= 6; seed++)
            {
                var p = AltitudeGlitchText.Prepare(AltitudeTuning.LockBanner(w), Asc, new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920), font, seed * 31);
                for (float t = 0f; t < AltitudeGlitchText.AscendLead; t += 1f / 24f) Collect(shown, AltitudeGlitchText.Compose(p, AltitudeGlitchText.Stage.Ascend, t));
                for (float t = 0f; t < AltitudeTuning.StallRiseSeconds; t += 1f / 48f) Collect(shown, AltitudeGlitchText.Compose(p, AltitudeGlitchText.Stage.Glitch, t));
            }
        var s = new System.Text.StringBuilder();
        foreach (char c in shown) s.Append(c);
        Check("every glyph shown over 12 runs (" + shown.Count + " distinct) is drawable (missing: '" + Missing(s.ToString()) + "')", Missing(s.ToString()).Length == 0 && shown.Count > 30);
    }

    static bool HasRange(string s, int lo, int hi) { foreach (char c in s) if (c >= lo && c <= hi) return true; return false; }

    // ------------------------------------------------------------------ the sequence --

    static int Diff(string a, string b)
    {
        int n = 0;
        for (int i = 0; i < Mathf.Min(a.Length, b.Length); i++) if (a[i] != b[i]) n++;
        return n + Mathf.Abs(a.Length - b.Length);
    }

    static int NoiseOn(AltitudeGlitchText.Frame f) { int n = 0; for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++) if (f.NoiseOn[i]) n++; return n; }

    static void Sequence()
    {
        string msg = AltitudeTuning.LockBanner("Desert");
        Check("the hack lasts " + AltitudeGlitchText.Seconds + " s (.6-1.0) and is clean before the lock (" + AltitudeTuning.StallRiseSeconds + " s into the pull-up); " +
              "'ASCENDING' is up " + AltitudeGlitchText.AscendLead + " s before it",
              AltitudeGlitchText.Seconds >= .6f && AltitudeGlitchText.Seconds <= 1f && AltitudeGlitchText.DecodeTo <= AltitudeGlitchText.Seconds &&
              AltitudeGlitchText.Seconds < AltitudeTuning.StallRiseSeconds && AltitudeGlitchText.NoiseUntil <= AltitudeGlitchText.DecodeTo &&
              AltitudeGlitchText.CorruptTo <= AltitudeGlitchText.DecodeFrom && AltitudeGlitchText.AscendLead >= .8f && AltitudeGlitchText.AscendLead <= 1.2f);
        using (ScreenInfo.Override(1080, 1920, new Rect(0, 0, 1080, 1920)))
        {
            AltitudeGlitchText.Reset(); AltitudeGlitchText.ResetCounters();
            var handed = new List<string>();
            AltitudeGlitchText.Ascend(Asc, msg);
            var p = AltitudeGlitchText.CurrentPlan;
            // the lie: "ASCENDING", popped in, then still
            bool ascClean = true, ascQuiet = true; int ascShown = 0;
            for (float t = 0f; t < AltitudeGlitchText.AscendLead; t += Dt)
            {
                var f = AltitudeGlitchText.Compose(p, AltitudeGlitchText.Stage.Ascend, AltitudeGlitchText.Clock);
                if (f.Title != Asc || f.Sub != null || f.Target) ascClean = false;
                if (NoiseOn(f) > 0 || f.Ghost != 0f) ascQuiet = false;
                if (f.TextShown && f.SlabShown && f.TextScale == 1f) ascShown++;
                AltitudeGlitchText.Step(Dt);
            }
            Check("the lie: 'ASCENDING' alone on a climb's card, settled for " + (ascShown * Dt).ToString("0.00") + " s of its " + AltitudeGlitchText.AscendLead + " (no fragments, no split)",
                  ascClean && ascQuiet && ascShown * Dt >= .6f && AltitudeGlitchText.Current == AltitudeGlitchText.Stage.Ascend);
            // the hack
            AltitudeGlitchText.Corrupt(msg, s => handed.Add(s));
            Check("the pull-up starts the hack on the same plan", AltitudeGlitchText.CurrentPlan == p && AltitudeGlitchText.Glitching);
            int noiseEarly = 0, noiseLate = 0, ascBroken = 0; bool corruptsFirst = false, cleanEnd = true; string mid = null;
            for (float t = 0f; t < AltitudeTuning.StallRiseSeconds; t += Dt)
            {
                var f = AltitudeGlitchText.Compose(p, AltitudeGlitchText.Stage.Glitch, AltitudeGlitchText.Clock);
                if (f.T < AltitudeGlitchText.CorruptTo && !f.Target) { corruptsFirst = true; ascBroken = Mathf.Max(ascBroken, Diff(f.Title, Asc)); }
                if (f.T < .15f) noiseEarly = Mathf.Max(noiseEarly, NoiseOn(f));
                if (f.T >= AltitudeGlitchText.NoiseUntil) noiseLate += NoiseOn(f);
                if (f.Target && f.T < AltitudeGlitchText.DecodeTo && mid == null && Diff(f.Title, p.Fit.Title) > 0) mid = f.Title;
                if (f.T >= AltitudeGlitchText.DecodeTo && (f.Title != p.Fit.Title || f.Sub != p.Fit.Subtitle || f.Ghost != 0f || !f.TextShown || !f.SlabShown)) cleanEnd = false;
                AltitudeGlitchText.Step(Dt);
            }
            Check("the hack corrupts 'ASCENDING' first (" + ascBroken + " of its letters broken) under " + noiseEarly + " fragments, then decodes the lock line ('" + mid + "')",
                  corruptsFirst && ascBroken >= Asc.Length / 2 && noiseEarly >= AltitudeGlitchText.NoiseSlots / 2 && mid != null);
            Check("the fragments are gone by " + AltitudeGlitchText.NoiseUntil + " s (" + noiseLate + " after)", noiseLate == 0);
            Check("it is the exact lock line, still, before the lock (no split, no blink)", cleanEnd && p.Fit.Title + "\n" + p.Fit.Subtitle == msg);
            Check("nothing is handed over before the lock (" + handed.Count + ")", handed.Count == 0 && AltitudeGlitchText.Glitching);
            AltitudeGlitchText.Reveal();
            Check("the lock hands over once, word for word (" + handed.Count + ": '" + (handed.Count > 0 ? handed[0].Replace("\n", " / ") : "") + "')",
                  handed.Count == 1 && handed[0] == msg && !AltitudeGlitchText.Active && AltitudeGlitchText.Finished == 1 && AltitudeGlitchText.LastHandedOver == msg);
            AltitudeGlitchText.Reveal();
            Check("a second lock hands over nothing more", handed.Count == 1);
            // the pull-up with no card up (arrived late): the hack alone, then the same hand-over
            handed.Clear();
            AltitudeGlitchText.Corrupt(msg, s => handed.Add(s));
            var q = AltitudeGlitchText.CurrentPlan;
            var g = AltitudeGlitchText.Compose(q, AltitudeGlitchText.Stage.Glitch, .05f);
            AltitudeGlitchText.Step(.3f);
            AltitudeGlitchText.Reveal();
            Check("no card up: the hack decodes the lock line from the start and still hands over at the lock (" + handed.Count + ")",
                  q.Source == null && g.Target && handed.Count == 1 && handed[0] == msg);
            // a reset lets go
            handed.Clear();
            AltitudeGlitchText.Ascend(Asc, msg);
            AltitudeGlitchText.Corrupt(msg, s => handed.Add(s));
            AltitudeGlitchText.Step(.2f);
            AltitudeGlitchText.Reset();
            AltitudeGlitchText.Reveal();
            AltitudeGlitchText.Step(3f);
            Check("a reset mid-hack lets go without handing over", handed.Count == 0 && !AltitudeGlitchText.Active);
        }
    }

    // ------------------------------------------------------------------ the fit --

    static void Fit(Device d, string msg)
    {
        string tag = d.name + " '" + msg.Replace("\n", " / ") + "': ";
        var p = AltitudeGlitchText.Prepare(msg, Asc, new Vector2(d.w, d.h), d.safe, font, 4242);
        float s = p.Fit.Scale, m = WorldBanner.SafeMargin * s - .5f;
        Rect safe = d.safe;
        bool lines = true, noise = true, bars = true, slab = true, wider = false;
        string worst = "";
        foreach (var stage in new[] { AltitudeGlitchText.Stage.Ascend, AltitudeGlitchText.Stage.Glitch })
            for (float t = 0f; t < (stage == AltitudeGlitchText.Stage.Ascend ? AltitudeGlitchText.AscendLead : AltitudeTuning.StallRiseSeconds); t += 1f / 48f)
            {
                var f = AltitudeGlitchText.Compose(p, stage, t);
                var lay = f.Target ? p.Target : p.Source;
                float cx = d.w * .5f + lay.Fit.CardOffset.x * s, cy = d.h * .5f + lay.Fit.CardOffset.y * s;
                for (int L = 0; L < lay.Lines.Length; L++)
                {
                    string line = L == 0 ? f.Title : f.Sub;
                    float w = AltitudeGlitchText.Width(p, line, lay.Sizes[L]);
                    if (w > lay.FinalWidth[L] + .01f) { wider = true; worst = line; }
                    float he = (AltitudeGlitchText.LineHalfExtent(lay.Sizes[L], w) * f.TextScale + Mathf.Abs(f.TextX)) * s;
                    float y = cy + lay.Y[L] * f.TextScale * s, hh = lay.Heights[L] * .5f * f.TextScale * s;
                    if (cx - he < safe.xMin + m || cx + he > safe.xMax - m || y - hh < safe.yMin + m || y + hh > safe.yMax - m) { lines = false; worst = stage + " '" + line + "'"; }
                }
                if (f.SlabShown)
                {
                    float hw = f.Slab.x * f.SlabScale.x * .5f * s, hh = f.Slab.y * f.SlabScale.y * .5f * s, x = cx + f.SlabX * s;
                    if (x - hw < safe.xMin + m || x + hw > safe.xMax - m || cy - hh < safe.yMin + m || cy + hh > safe.yMax - m) { slab = false; worst = stage + " slab at " + t.ToString("0.00"); }
                }
                for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++)
                    if (f.NoiseOn[i] && !Inside(f.NoisePx[i], safe, m)) { noise = false; worst = f.Noise[i] + " " + f.NoisePx[i]; }
                for (int i = 0; i < AltitudeGlitchText.BarSlots; i++)
                    if (f.BarOn[i] && !Inside(f.BarPx[i], safe, m)) { bars = false; worst = "bar " + f.BarPx[i]; }
            }
        Check(tag + "the cards under it fit (lock line " + p.Fit.FontSize + "/" + p.Fit.SubFontSize + " units, 'ASCENDING' " + p.Source.Fit.FontSize + ")",
              p.Fit.Fits && p.Source.Fit.Fits && p.Lines.Length == 2 && p.Source.Lines.Length == 1);
        Check(tag + "a corrupting or decoding line is never wider than its settled self" + (wider ? " ('" + worst + "')" : ""), !wider);
        Check(tag + "the lines, ghost split and outline included, stay inside the safe area" + (lines ? "" : " (" + worst + ")"), lines);
        Check(tag + "the slab, jolt and pop included, stays inside the safe area" + (slab ? "" : " (" + worst + ")"), slab);
        Check(tag + "every noise fragment is inside the safe area with margin" + (noise ? "" : " (" + worst + ")"), noise);
        Check(tag + "every shade bar is inside the safe area with margin" + (bars ? "" : " (" + worst + ")"), bars);
    }

    static bool Inside(Rect r, Rect safe, float m)
    {
        return r.xMin >= safe.xMin + m && r.xMax <= safe.xMax - m && r.yMin >= safe.yMin + m && r.yMax <= safe.yMax - m && r.width > 0f && r.height > 0f;
    }

    // The advance sums the fit relies on never under-measure WorldBanner.Measure (the banner's own fit) at another size.
    static void Measured()
    {
        var p = AltitudeGlitchText.Prepare(AltitudeTuning.LockBanner("Tide"), Asc, new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920), font, 1);
        float worst = -1f; string which = ""; bool ok = true;
        var samples = new List<string>(AltitudeGlitchText.NoiseTokens) { "ASCENT DENIED", "HULL SNAGGED", "THE SAND HAS US", Asc, "0xDEAD", "WÆŒM" };
        foreach (string str in samples)
        {
            float est = AltitudeGlitchText.Width(p, str, 40);
            float real = WorldBanner.Measure(font, str, 40, 1f);
            // (each advance is whole pixels at its size: a hair either way per glyph)
            if (real - est > worst) { worst = real - est; which = str; }
            if (real - est > 1f + .03f * real) ok = false;
        }
        Check("the advance sums match WorldBanner.Measure (worst under-measure " + worst.ToString("0.00") + " units" + (which.Length > 0 ? " on '" + which + "'" : "") + ", within 3 % + 1)", ok);
    }

    // ------------------------------------------------------------------ live --

    static float clock, secondsLeft;
    static bool live, forceClimb, bossNear, bossRunning, autoBoss;

    static void Live(string world, bool vibration)
    {
        DeathHaptics.Enabled = vibration;
        int played = 0;
        bool deniedOverlap = false;
        int pulsesWhileDenied = 0;
        var banners = new List<(string text, float at)>();
        System.Action<Haptics.Pulse> count = _ => played++;
        Haptics.Played += count;
        AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
        AltitudeChange.BannerOverride = s => banners.Add((s, clock));
        GroundCannons.AllowOverride = () => true;
        AltitudeSpeed.Enabled = false;
        try
        {
            var wb = Fresh(world);
            AltitudeChange.ResetCounters(); AltitudeFeel.ResetCounters(); AltitudeDenied.ResetCounters();
            AltitudeGlitchText.ResetCounters();
            int waves = EliteDogfight.SecondWaves;
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            autoBoss = true;
            float stallAt = -1f, lockAt = -1f, warnAt = -1f;
            bool hackInStall = true, hitOnLock = false, coldBetween = false, firstStall = true;
            int chargesAtAsc = -1, chargesAtLock = -1, chargesAtWarn = -1, flashesAtLock = 0;
            int lastPulses = 0, played0 = 0;
            float shakeAfter = 0f;
            string lockLine = AltitudeTuning.LockBanner(world);
            System.Action each = () =>
            {
                float now = clock - Dt;   // (the clock during the frame just stepped: the banners are stamped with it)
                var pass = AltitudeChange.Pass;
                if (chargesAtAsc < 0 && banners.Exists(b => b.text == Asc)) chargesAtAsc = GroundCannons.Charges;
                if (pass.Phase == AltitudePhase.Stall && firstStall) { firstStall = false; stallAt = now; }
                if (pass.Phase == AltitudePhase.Stall && lockAt < 0f && !AltitudeGlitchText.Glitching && pass.Locks == 0) hackInStall = false;
                if (lockAt < 0f && AltitudeChange.LockJolts > 0)
                {
                    lockAt = now;
                    hitOnLock = AltitudeDenied.Active && AltitudeDenied.Hits == 1 && AltitudeFeel.Ducked && banners.Exists(b => b.text == lockLine && Mathf.Abs(b.at - now) < 1e-3f);
                    chargesAtLock = GroundCannons.Charges;
                    flashesAtLock = AltitudeDenied.Flashes;
                    played0 = played;
                }
                if (lockAt >= 0f && AltitudeDenied.Active) shakeAfter = Mathf.Max(shakeAfter, AltitudeDenied.Shake);
                if (bossNear && warnAt < 0f) { warnAt = now; chargesAtWarn = GroundCannons.Charges; }
                // the threat stays live from "ASCENDING" to the boss
                if (chargesAtAsc >= 0 && !bossRunning && !AltitudeChange.Hostile) coldBetween = true;
                if (AltitudeFeel.Pulses != lastPulses && AltitudeDenied.Active) { deniedOverlap = true; pulsesWhileDenied += AltitudeFeel.Pulses - lastPulses; }
                lastPulses = AltitudeFeel.Pulses;
            };
            StepLive(wb, WorldManager.BaselineWorldSeconds - clock + 3f, each);
            bool low = AltitudeTuning.LowBoss(world);
            string tag = world + (vibration ? "" : " (VIBRATION off)") + ": ";
            if (low)
            {
                int ascI = banners.FindIndex(b => b.text == Asc), lockI = banners.FindIndex(b => b.text == lockLine);
                float ascAt = ascI >= 0 ? banners[ascI].at : -1f;
                int playedAtLockWindow = played - played0;
                bossRunning = false; bossNear = false; autoBoss = false; forceClimb = true;
                StepLive(wb, AltitudeTuning.ForcedClimbSeconds + 1f, () =>
                {
                    if (AltitudeFeel.Pulses != lastPulses && AltitudeDenied.Active) { deniedOverlap = true; pulsesWhileDenied += AltitudeFeel.Pulses - lastPulses; }
                    lastPulses = AltitudeFeel.Pulses;
                });
                if (vibration)
                {
                    Check(tag + "the order -- 'ASCENDING' at " + ascAt.ToString("0.00") + ", the pull-up at " + stallAt.ToString("0.00") + " (" + (stallAt - ascAt).ToString("0.00") + " s later), DENIED at " +
                          lockAt.ToString("0.00") + ", the warning at " + warnAt.ToString("0.00"),
                          ascI >= 0 && lockI > ascI && Mathf.Abs(stallAt - ascAt - AltitudeGlitchText.AscendLead) <= 2f * Dt && stallAt < lockAt && lockAt < warnAt &&
                          banners.FindAll(b => b.text == Asc).Count == 1 && banners.FindAll(b => b.text == lockLine).Count == 1);
                    Check(tag + "'ASCENDING' is the card's lie (" + AltitudeGlitchText.Ascends + "), the hack runs through the whole pull-up (" + AltitudeGlitchText.Runs + ")",
                          AltitudeGlitchText.Ascends == 1 && AltitudeGlitchText.Runs == 1 && hackInStall && AltitudeGlitchText.Finished == 1);
                    Check(tag + "DENIED lands on the hit: the lock line reaches the banner on the lock's own frame, with the impact, the music cut, " +
                          AltitudeDenied.Flashes + " red pulses, a shake up to " + shakeAfter.ToString("0.000") + " and " + AltitudeDenied.Haptic + " haptic pulses (" + playedAtLockWindow + " through to the device)",
                          hitOnLock && flashesAtLock >= 1 && AltitudeDenied.Flashes == AltitudeTuning.DeniedPulses && shakeAfter > .04f && AltitudeDenied.Haptic >= 6 && playedAtLockWindow >= AltitudeDenied.Haptic);
                    Check(tag + "the bombardment never stops: " + (chargesAtLock - chargesAtAsc) + " cannon charges from 'ASCENDING' to DENIED, " + (chargesAtWarn - chargesAtLock) +
                          " more to the warning; the pass is hostile (the elites' gate) all the way to the boss" + (coldBetween ? " -- it went cold" : ""),
                          chargesAtAsc >= 0 && chargesAtLock - chargesAtAsc >= 1 && !coldBetween);
                    Check(tag + "the dogfight gets a fresh wave at the lock (" + (EliteDogfight.SecondWaves - waves) + ")", EliteDogfight.SecondWaves - waves == 1);
                }
                int expect = AltitudeFeel.DivePattern.Length + CountBefore(AltitudeFeel.ClimbPattern, AltitudeFeel.StallCut) + AltitudeFeel.ClimbPattern.Length;
                Check(tag + "one pattern on the dive (" + AltitudeFeel.DivePatterns + "), the denied pull-up's ignition (" + AltitudeFeel.StallPatterns + "), one on the restored climb (" +
                      AltitudeFeel.ClimbPatterns + "): " + AltitudeFeel.Pulses + " taps (" + expect + ")",
                      AltitudeFeel.DivePatterns == 1 && AltitudeFeel.StallPatterns == 1 && AltitudeFeel.ClimbPatterns == 1 && AltitudeFeel.Pulses == expect &&
                      AltitudeChange.Pass.Restores == 1);
                Check(tag + "no move's tap lands while the denied pattern runs (" + pulsesWhileDenied + ")", !deniedOverlap);
            }
            else
            {
                int expect = AltitudeFeel.DivePattern.Length + AltitudeFeel.ClimbPattern.Length;
                Check(tag + "one pattern on the dive (" + AltitudeFeel.DivePatterns + "), one on the climb (" + AltitudeFeel.ClimbPatterns + "): " + AltitudeFeel.Pulses + " taps (" + expect + "); " +
                      "'ASCENDING' is the ordinary banner, no card, no hack",
                      AltitudeFeel.DivePatterns == 1 && AltitudeFeel.ClimbPatterns == 1 && AltitudeFeel.StallPatterns == 0 && AltitudeFeel.Pulses == expect &&
                      AltitudeGlitchText.Runs == 0 && AltitudeGlitchText.Ascends == 0 && banners.Exists(b => b.text == Asc));
            }
            if (vibration)
                Check(tag + "the device gets the taps (" + played + " pulses through Haptics)", played >= AltitudeFeel.Pulses && played > 0);
            else
                Check(tag + "nothing reaches the device (" + played + " pulses) though the moves and the denial still ran (" + AltitudeFeel.Pulses + " taps, " + AltitudeDenied.Haptic + " denied)",
                      played == 0 && AltitudeFeel.Pulses > 0 && (!low || AltitudeDenied.Haptic > 0));
        }
        finally
        {
            Haptics.Played -= count;
            DeathHaptics.Enabled = true;
        }
    }

    // ------------------------------------------------------------------ the view --

    static void View(string world)
    {
        string tag = world + " (the view, real path, 1080x2400): ";
        AltitudeChange.InputOverride = () => new AltitudeInput { live = live, levelClock = clock, secondsLeft = secondsLeft, forceClimb = forceClimb, bossNear = bossNear, bossRunning = bossRunning };
        AltitudeChange.BannerOverride = _ => { };
        GroundCannons.AllowOverride = () => true;
        AltitudeSpeed.Enabled = false;
        AltitudeGlitchText.ViewInEditMode = true;
        var safe = new Rect(0, 96, 1080, 2400 - 96 - 120);
        try
        {
            using (ScreenInfo.Override(1080, 2400, safe))
            {
                var wb = Fresh(world);
                AltitudeGlitchText.Reset(); AltitudeGlitchText.ResetCounters();
                var plan = AltitudeTuning.For(world);
                Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
                bool low = Until(wb, () => AltitudeChange.Phase == AltitudePhase.Low, AltitudeTuning.WarnSeconds + AltitudeTuning.DiveSeconds + 1f);
                float attempt = WorldManager.BaselineWorldSeconds - AltitudeTuning.LowBossAttemptLead;
                Level(attempt - AltitudeGlitchText.AscendLead + .1f);
                bool asc = Until(wb, () => AltitudeGlitchText.Current == AltitudeGlitchText.Stage.Ascend, 1f);
                bool hack = Until(wb, () => AltitudeGlitchText.Glitching, AltitudeGlitchText.AscendLead + .5f);
                Check(tag + "the real path reaches the hack (low " + low + ", 'ASCENDING' card " + asc + ", the glitch " + hack + ")", low && asc && hack);
                if (!hack) return;
                var v = AltitudeGlitchText.View;
                Check(tag + "the glitch view is built and up", v != null && v.ViewRoot != null && v.ViewRoot.gameObject.activeInHierarchy);
                if (v == null || v.ViewRoot == null) return;

                // the canvas: an overlay, above everything else in the scene
                var cv = v.ViewCanvas;
                int above = int.MinValue; string top = "";
                int renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (c == cv || !c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    if (c.sortingOrder > above) { above = c.sortingOrder; top = c.name; }
                }
                Check(tag + "the glitch canvas is a screen-space overlay sorted " + cv.sortingOrder + ", above WorldBanner (600) and every other overlay (" +
                      (top.Length > 0 ? top + " " + above : "none") + "): nothing of the backdrop's " + renderers + " renderers can draw over it",
                      cv.renderMode == RenderMode.ScreenSpaceOverlay && cv.enabled && cv.sortingOrder > 600 && (top.Length == 0 || cv.sortingOrder > above));
                float groupAlpha = 1f;
                foreach (var g in v.ViewRoot.GetComponentsInParent<CanvasGroup>(true)) groupAlpha *= g.alpha;
                Check(tag + "no CanvasGroup fades the fragments (alpha " + groupAlpha + ")", groupAlpha > .99f);

                // the keyline
                bool keyed = true;
                foreach (var t in v.NoiseTexts) if (!Keyed(t.gameObject, true)) keyed = false;
                foreach (var b in v.BarImages) if (!Keyed(b.gameObject, false)) keyed = false;
                float worstContrast = float.MaxValue;
                foreach (var col in new[] { AkiraPalette.Bone, AkiraPalette.Red, AkiraPalette.Cyan }) worstContrast = Mathf.Min(worstContrast, Contrast(col, AkiraPalette.Ink));
                Check(tag + "every fragment and bar wears the ink keyline (type: outline and drop), " + worstContrast.ToString("0.0") + ":1 at worst against its fill",
                      keyed && worstContrast >= 3f);

                // the beat itself, frame by frame
                var p = AltitudeGlitchText.CurrentPlan;
                float s = p.Fit.Scale;
                Vector2 half = p.Screen * .5f, screen = p.Screen;
                int maxEarly = 0, shownTotal = 0, barsTotal = 0, framesLit = 0;
                bool alpha = true, onScreen = true, noCover = true;
                string worst = "";
                var distinct = new HashSet<string>();
                var runLen = new int[AltitudeGlitchText.NoiseSlots];
                var last = new string[AltitudeGlitchText.NoiseSlots];
                int runs = 0, runFrames = 0;
                float m = WorldBanner.SafeMargin * s - .5f;
                for (int frame = 0; frame < 60 && AltitudeGlitchText.Glitching && AltitudeGlitchText.Clock < AltitudeGlitchText.NoiseUntil + .1f; frame++)
                {
                    float t = AltitudeGlitchText.Clock;
                    int lit = 0;
                    for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++)
                    {
                        var tx = v.NoiseTexts[i];
                        bool on = tx.enabled && tx.gameObject.activeInHierarchy && !string.IsNullOrEmpty(tx.text);
                        string key = on ? tx.text + "@" + tx.rectTransform.anchoredPosition : null;
                        if (key != last[i])
                        {
                            if (last[i] != null) { runs++; runFrames += runLen[i]; }
                            runLen[i] = 0;
                            last[i] = key;
                        }
                        if (!on) continue;
                        runLen[i]++;
                        lit++;
                        distinct.Add(tx.text);
                        if (tx.color.a <= 0f) { alpha = false; worst = "'" + tx.text + "' alpha " + tx.color.a; }
                        var r = PixelRect(tx.rectTransform, half, s);
                        if (!(r.xMin >= 0f && r.yMin >= 0f && r.xMax <= screen.x && r.yMax <= screen.y && Inside(r, safe, m))) { onScreen = false; worst = "'" + tx.text + "' at " + r; }
                    }
                    for (int i = 0; i < AltitudeGlitchText.BarSlots; i++)
                    {
                        var b = v.BarImages[i];
                        if (!b.enabled || !b.gameObject.activeInHierarchy) continue;
                        barsTotal++;
                        if (b.color.a <= 0f) { alpha = false; worst = "bar alpha " + b.color.a; }
                        var r = PixelRect(b.rectTransform, half, s);
                        if (!(r.xMin >= 0f && r.yMin >= 0f && r.xMax <= screen.x && r.yMax <= screen.y && Inside(r, safe, m))) { onScreen = false; worst = "bar at " + r; }
                        if (r.width * r.height > .06f * screen.x * screen.y) noCover = false;
                    }
                    if (t < .15f) maxEarly = Mathf.Max(maxEarly, lit);
                    shownTotal += lit;
                    if (lit > 0) framesLit++;
                    Step(wb, Dt);
                }
                float meanRun = runs > 0 ? runFrames / (float)runs : 0f;
                Check(tag + "the fragments are spawned during the GLITCH beat: up to " + maxEarly + " of " + AltitudeGlitchText.NoiseSlots + " at once early, " + shownTotal +
                      " fragment-frames over " + framesLit + " frames, " + distinct.Count + " distinct, " + barsTotal + " bar-frames",
                      maxEarly >= AltitudeGlitchText.NoiseSlots / 2 && framesLit * Dt >= .4f && distinct.Count >= 10 && barsTotal > 0);
                Check(tag + "every fragment and bar shown is visible (alpha > 0)" + (alpha ? "" : " (" + worst + ")"), alpha);
                Check(tag + "every fragment and bar shown is on screen, inside the safe area" + (onScreen ? "" : " (" + worst + ")"), onScreen);
                Check(tag + "each fragment holds (" + meanRun.ToString("0.0") + " frames of 1/30 s on average, >= " + AltitudeGlitchText.HoldTicks + " ticks of 1/24 s)",
                      meanRun * Dt >= (AltitudeGlitchText.HoldTicks - .5f) / AltitudeGlitchText.Fps);
                Check(tag + "nothing in the view covers the field (no bar over 6 % of the screen)", noCover);
            }
        }
        finally
        {
            AltitudeGlitchText.Reset();
            AltitudeGlitchText.ViewInEditMode = false;
            AltitudeChange.Reset();
        }
    }

    static bool Until(WorldBackdrop wb, System.Func<bool> done, float most)
    {
        for (float t = 0f; t < most; t += Dt)
        {
            if (done()) return true;
            Step(wb, Dt);
        }
        return done();
    }

    static void Step(WorldBackdrop wb, float dt)
    {
        wb.Step(dt);
        clock += dt * Time.timeScale;
        secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
    }

    static Rect PixelRect(RectTransform rt, Vector2 half, float s)
    {
        Vector2 c = rt.anchoredPosition * s + half, size = rt.sizeDelta * s;
        return new Rect(c - size * .5f, size);
    }

    static bool Keyed(GameObject go, bool drop)
    {
        bool outline = false, shadow = false;
        foreach (var e in go.GetComponents<UnityEngine.UI.Shadow>())
        {
            bool ink = e.enabled && e.effectColor.a >= .99f && Contrast(e.effectColor, AkiraPalette.Ink) < 1.1f && e.effectDistance.magnitude >= 1.4f;
            if (e is UnityEngine.UI.Outline) outline |= ink; else shadow |= ink;
        }
        return outline && (!drop || shadow);
    }

    static float Luminance(Color c)
    {
        float L(float u) { return u <= .04045f ? u / 12.92f : Mathf.Pow((u + .055f) / 1.055f, 2.4f); }
        return .2126f * L(c.r) + .7152f * L(c.g) + .0722f * L(c.b);
    }

    static float Contrast(Color a, Color b)
    {
        float la = Luminance(a), lb = Luminance(b);
        return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
    }

    static int CountBefore(AltitudeFeel.Tap[] taps, float cut) { int n = 0; foreach (var t in taps) if (t.at <= cut) n++; return n; }

    static WorldBackdrop Fresh(string world)
    {
        EliteSystem.Clear();
        AltitudeChange.Reset();
        live = false; autoBoss = false; forceClimb = false; bossNear = bossRunning = false;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        var vars = BackdropVariants.For(world);
        vars.Reset();
        vars.Seed(23);
        vars.Force = 1;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var pilot = new GameObject("~Pilot").transform;
        pilot.position = new Vector3(0f, -3.2f, 0f);
        EliteSystem.PlayerOverride = pilot;
        var wb = WorldBackdrop.Create(world);
        wb.Show(world, false);
        wb.Step(0f);
        return wb;
    }

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            if (autoBoss)
            {
                if (!bossNear && secondsLeft <= BossWarningConfig.Lead) bossNear = true;
                if (clock >= WorldManager.BaselineWorldSeconds) { bossRunning = true; bossNear = true; }
            }
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, WorldManager.BaselineWorldSeconds - clock);
            each?.Invoke();
        }
    }

    // ------------------------------------------------------------------ the .ttf's cmap (format 4, Windows Unicode BMP) --

    static HashSet<int> ReadCmap(string path)
    {
        var set = new HashSet<int>();
        if (!File.Exists(path)) return set;
        byte[] b = File.ReadAllBytes(path);
        int U16(int o) { return (b[o] << 8) | b[o + 1]; }
        int U32(int o) { return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]; }
        int numTables = U16(4), cmapAt = -1;
        for (int i = 0; i < numTables; i++)
        {
            int r = 12 + 16 * i;
            if (b[r] == 'c' && b[r + 1] == 'm' && b[r + 2] == 'a' && b[r + 3] == 'p') cmapAt = U32(r + 8);
        }
        if (cmapAt < 0) return set;
        int n = U16(cmapAt + 2), sub = -1;
        for (int i = 0; i < n; i++)
        {
            int r = cmapAt + 4 + 8 * i;
            int plat = U16(r), enc = U16(r + 2), off = U32(r + 4);
            if (U16(cmapAt + off) != 4) continue;
            if ((plat == 3 && enc == 1) || (plat == 0 && sub < 0)) sub = cmapAt + off;
        }
        if (sub < 0) return set;
        int segs = U16(sub + 6) / 2;
        int ends = sub + 14, starts = ends + 2 * segs + 2, deltas = starts + 2 * segs, ranges = deltas + 2 * segs;
        for (int s = 0; s < segs; s++)
        {
            int end = U16(ends + 2 * s), start = U16(starts + 2 * s), delta = U16(deltas + 2 * s), ro = U16(ranges + 2 * s);
            for (int c = start; c <= end && c != 0xFFFF; c++)
            {
                int gid;
                if (ro == 0) gid = (c + delta) & 0xFFFF;
                else
                {
                    int at = ranges + 2 * s + ro + 2 * (c - start);
                    gid = U16(at);
                    if (gid != 0) gid = (gid + delta) & 0xFFFF;
                }
                if (gid != 0) set.Add(c);
            }
        }
        return set;
    }
}
