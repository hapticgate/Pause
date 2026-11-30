using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE DENIED CLIMB'S HACK AND THE ALTITUDE HAPTICS (docs/altitude-change.md; AltitudeGlitchText, AltitudeFeel):
//
//   Glyphs     every glyph the hack can show (the decode pool, the noise fragments, fresh hex, both lock lines) is in Orbitron
//              Bold's cmap, read straight from the .ttf (no tofu); the ASCII pools are plain printable ASCII; the banner face
//              gets the Orbitron pools, the built-in face the ASCII ones; every glyph actually shown over a whole run is drawable.
//   Sequence   the hack runs .6-1.0 s, corrupts first (noise up, the line scrambled), thins out, and hands over exactly once,
//              after it has run, with the exact message; its last frames ARE the message (title and subtitle).
//   Fit        on an iPhone 15, 1080x1920, 1080x2520, 1080x2640 and an iPad, both lock lines: at every tick the decoding
//              line is never wider than the settled one and stays inside the safe area (with the ghost split), and every
//              noise fragment and bar is inside the safe area with WorldBanner.SafeMargin to spare; the advance-sum width
//              never under-measures WorldBanner.Measure at another size.
//   Live       on the real backdrop (Desert): the lock starts the hack, and the lock line reaches the banner only once the
//              hack is over (and nothing else is shown meanwhile); Frost and Desert: one haptic pattern on the dive, one on
//              each climb (Desert: the denied pull-up's ignition, cut before the lock, then "ALTITUDE RESTORED"'s), no move's
//              tap while the denied pattern runs; and with OPTIONS > VIBRATION off nothing reaches the device.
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
            Live("Frost", false);
            Live("Desert", false);
        }
        finally
        {
            AltitudeGlitchText.FontOverride = null;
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
            foreach (string w in new[] { "Frost", "Desert" }) BackdropVariants.For(w).Reset();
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

    static void Glyphs()
    {
        string all = AltitudeGlitchText.DecodeGlyphs + string.Concat(AltitudeGlitchText.NoiseTokens) + "0123456789ABCDEFx" +
                     AltitudeTuning.LockBanner("Desert") + AltitudeTuning.LockBanner("Tide");
        string miss = Missing(all);
        Check("every glyph the hack can show is in Orbitron Bold (missing: '" + miss + "')", miss.Length == 0);
        string ascii = AltitudeGlitchText.DecodeAscii + string.Concat(AltitudeGlitchText.NoiseAscii);
        bool plain = true;
        foreach (char c in ascii) if (c < 32 || c > 126 || c == '^') plain = false;
        Check("the fallback pools are plain printable ASCII (and in Orbitron too: '" + Missing(ascii) + "' missing)", plain && Missing(ascii).Length == 0);
        Check("no '^' (the one ASCII glyph Orbitron lacks), no box drawing, no blocks in any pool",
              all.IndexOf('^') < 0 && !HasRange(all, 0x2500, 0x259F) && !HasRange(ascii, 0x2500, 0x259F) && !cmap.Contains('^'));
        Check("the banner face gets the Orbitron pools, the built-in face the ASCII ones",
              AltitudeGlitchText.UsesOrbitronPools(font) && !AltitudeGlitchText.UsesOrbitronPools(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")) &&
              !AltitudeGlitchText.UsesOrbitronPools(null));
        // every glyph actually put on screen over whole runs
        var shown = new HashSet<char>();
        foreach (string w in new[] { "Desert", "Tide" })
            for (int seed = 1; seed <= 6; seed++)
            {
                var p = AltitudeGlitchText.Prepare(AltitudeTuning.LockBanner(w), new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920), font, seed * 31);
                for (float t = 0f; t < AltitudeGlitchText.Seconds; t += 1f / 48f)
                {
                    var f = AltitudeGlitchText.Compose(p, t);
                    foreach (char c in f.Title) shown.Add(c);
                    if (f.Sub != null) foreach (char c in f.Sub) shown.Add(c);
                    for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++) if (f.NoiseOn[i]) foreach (char c in f.Noise[i]) shown.Add(c);
                }
            }
        var s = new System.Text.StringBuilder();
        foreach (char c in shown) s.Append(c);
        Check("every glyph shown over 12 runs (" + shown.Count + " distinct) is drawable (missing: '" + Missing(s.ToString()) + "')", Missing(s.ToString()).Length == 0 && shown.Count > 30);
    }

    static bool HasRange(string s, int lo, int hi) { foreach (char c in s) if (c >= lo && c <= hi) return true; return false; }

    // ------------------------------------------------------------------ the sequence --

    static void Sequence()
    {
        string msg = AltitudeTuning.LockBanner("Desert");
        Check("the hack lasts " + AltitudeGlitchText.Seconds + " s (.6-1.0), decodes in " + AltitudeGlitchText.DecodeFrom + "-" + AltitudeGlitchText.DecodeTo + " and holds clean after",
              AltitudeGlitchText.Seconds >= .6f && AltitudeGlitchText.Seconds <= 1f && AltitudeGlitchText.DecodeTo < AltitudeGlitchText.Seconds &&
              AltitudeGlitchText.NoiseUntil <= AltitudeGlitchText.DecodeTo && AltitudeGlitchText.DecodeFrom > 0f);
        using (ScreenInfo.Override(1080, 1920, new Rect(0, 0, 1080, 1920)))
        {
            AltitudeGlitchText.Reset(); AltitudeGlitchText.ResetCounters();
            var handed = new List<string>();
            float at = -1f, t = 0f;
            AltitudeGlitchText.Play(msg, s => { handed.Add(s); if (at < 0f) at = t; });
            var p = AltitudeGlitchText.Current;
            int noiseEarly = 0, noiseLate = 0, scrambledEarly = 0;
            string first = null;
            bool cleanEnd = true;
            while (t < 1.5f)
            {
                if (AltitudeGlitchText.Active)
                {
                    var f = AltitudeGlitchText.Compose(p, AltitudeGlitchText.Clock);
                    int on = 0; for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++) if (f.NoiseOn[i]) on++;
                    if (f.T < .15f) { noiseEarly = Mathf.Max(noiseEarly, on); if (first == null) first = f.Title; scrambledEarly = Mathf.Max(scrambledEarly, Diff(f.Title, p.Fit.Title)); }
                    if (f.T >= AltitudeGlitchText.NoiseUntil) noiseLate += on;
                    if (f.T >= AltitudeGlitchText.DecodeTo && (f.Title != p.Fit.Title || f.Sub != p.Fit.Subtitle || f.Ghost != 0f || !f.TextShown)) cleanEnd = false;
                }
                t += 1f / 60f;
                AltitudeGlitchText.Step(1f / 60f);
            }
            Check("it corrupts first: " + noiseEarly + " noise fragments up at once, the title scrambled ('" + first + "', " + scrambledEarly + " letters off)",
                  noiseEarly >= AltitudeGlitchText.NoiseSlots / 2 && scrambledEarly >= p.Fit.Title.Replace(" ", "").Length / 2);
            Check("the noise is gone by " + AltitudeGlitchText.NoiseUntil + " s (" + noiseLate + " after)", noiseLate == 0);
            Check("the last frames are the exact message, still (no split, no blink)", cleanEnd && p.Fit.Title + "\n" + p.Fit.Subtitle == msg);
            Check("it hands over once (" + handed.Count + "), after it has run (" + at.ToString("0.000") + " s), with the exact message",
                  handed.Count == 1 && handed[0] == msg && at >= AltitudeGlitchText.Seconds - 1e-4f && at < AltitudeGlitchText.Seconds + .05f && !AltitudeGlitchText.Active &&
                  AltitudeGlitchText.Finished == 1 && AltitudeGlitchText.LastHandedOver == msg);
            // a reset lets go without handing over
            handed.Clear();
            AltitudeGlitchText.Play(msg, s => handed.Add(s));
            AltitudeGlitchText.Step(.2f);
            AltitudeGlitchText.Reset();
            AltitudeGlitchText.Step(1f);
            Check("a reset mid-hack lets go without handing over", handed.Count == 0 && !AltitudeGlitchText.Active);
        }
    }

    static int Diff(string a, string b)
    {
        int n = 0;
        for (int i = 0; i < Mathf.Min(a.Length, b.Length); i++) if (a[i] != b[i]) n++;
        return n + Mathf.Abs(a.Length - b.Length);
    }

    // ------------------------------------------------------------------ the fit --

    static void Fit(Device d, string msg)
    {
        string tag = d.name + " '" + msg.Replace("\n", " / ") + "': ";
        var p = AltitudeGlitchText.Prepare(msg, new Vector2(d.w, d.h), d.safe, font, 4242);
        float s = p.Fit.Scale, m = WorldBanner.SafeMargin * s - .5f;
        Rect safe = d.safe;
        float cx = d.w * .5f + p.Fit.CardOffset.x * s, cy = d.h * .5f + p.Fit.CardOffset.y * s;
        bool lines = true, noise = true, bars = true, wider = false;
        string worst = "";
        for (float t = 0f; t < AltitudeGlitchText.Seconds; t += 1f / 48f)
        {
            var f = AltitudeGlitchText.Compose(p, t);
            for (int L = 0; L < p.Lines.Length; L++)
            {
                string line = L == 0 ? f.Title : f.Sub;
                float w = AltitudeGlitchText.Width(p, line, p.Sizes[L]);
                if (w > p.FinalWidth[L] + .01f) { wider = true; worst = line; }
                float he = AltitudeGlitchText.LineHalfExtent(p, L, w) * s;
                float y = cy + (L == 0 ? p.Fit.TitleY : p.Fit.SubY) * s, hh = (L == 0 ? p.Fit.TitleHeight : p.Fit.SubHeight) * .5f * s;
                if (cx - he < safe.xMin + m || cx + he > safe.xMax - m || y - hh < safe.yMin + m || y + hh > safe.yMax - m) { lines = false; worst = line; }
            }
            for (int i = 0; i < AltitudeGlitchText.NoiseSlots; i++)
                if (f.NoiseOn[i] && !Inside(f.NoisePx[i], safe, m)) { noise = false; worst = f.Noise[i] + " " + f.NoisePx[i]; }
            for (int i = 0; i < AltitudeGlitchText.BarSlots; i++)
                if (f.BarOn[i] && !Inside(f.BarPx[i], safe, m)) { bars = false; worst = "bar " + f.BarPx[i]; }
        }
        Check(tag + "the banner fit under it fits (" + p.Fit.FontSize + "/" + p.Fit.SubFontSize + " units)", p.Fit.Fits && p.Lines.Length == 2);
        Check(tag + "a decoding line is never wider than the settled one" + (wider ? " ('" + worst + "')" : ""), !wider);
        Check(tag + "the decoding lines, ghost split and outline included, stay inside the safe area" + (lines ? "" : " ('" + worst + "')"), lines);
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
        var p = AltitudeGlitchText.Prepare(AltitudeTuning.LockBanner("Tide"), new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920), font, 1);
        float worst = -1f; string which = ""; bool ok = true;
        var samples = new List<string>(AltitudeGlitchText.NoiseTokens) { "ASCENT DENIED", "HULL SNAGGED", "THE SAND HAS US", "0xDEAD", "WÆŒM" };
        foreach (string str in samples)
        {
            float est = AltitudeGlitchText.Width(p, str, 40);
            float real = WorldBanner.Measure(font, str, 40, 1f);
            // (the generator rounds each advance to whole pixels at its size: a hair either way per glyph)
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
            var plan = AltitudeTuning.For(world);
            Level(plan.diveAt - AltitudeTuning.WarnSeconds - .2f);
            autoBoss = true;
            float lockAt = -1f; bool hackAtLock = false; int bannersAtLock = -1, bannersDuringHack = 0;
            int lastPulses = 0;
            StepLive(wb, 160f - clock + 3f, () =>
            {
                if (lockAt < 0f && AltitudeChange.LockJolts > 0) { lockAt = clock - Dt;   // (the clock during the frame it locked on)
                    hackAtLock = AltitudeGlitchText.Active; bannersAtLock = banners.Count; }
                if (lockAt >= 0f && AltitudeGlitchText.Active) bannersDuringHack = banners.Count - bannersAtLock;
                if (AltitudeFeel.Pulses != lastPulses && AltitudeDenied.Active) { deniedOverlap = true; pulsesWhileDenied += AltitudeFeel.Pulses - lastPulses; }
                lastPulses = AltitudeFeel.Pulses;
            });
            bool low = AltitudeTuning.LowBoss(world);
            string tag = world + (vibration ? "" : " (VIBRATION off)") + ": ";
            if (low)
            {
                bossRunning = false; bossNear = false; autoBoss = false; forceClimb = true;
                StepLive(wb, AltitudeTuning.ForcedClimbSeconds + 1f, () =>
                {
                    if (AltitudeFeel.Pulses != lastPulses && AltitudeDenied.Active) { deniedOverlap = true; pulsesWhileDenied += AltitudeFeel.Pulses - lastPulses; }
                    lastPulses = AltitudeFeel.Pulses;
                });
                string lockLine = AltitudeTuning.LockBanner(world);
                int li = banners.FindIndex(b => b.text == lockLine);
                float lag = li >= 0 ? banners[li].at - lockAt : -1f;
                if (vibration)
                {
                    Check(tag + "the lock starts the hack (" + AltitudeGlitchText.Runs + " run) and nothing is shown while it runs (" + bannersDuringHack + ")",
                          hackAtLock && AltitudeGlitchText.Runs == 1 && bannersDuringHack == 0);
                    Check(tag + "the lock line reaches the banner " + lag.ToString("0.000") + " s after the lock (the hack's " + AltitudeGlitchText.Seconds + " s), exactly once, word for word",
                          li >= 0 && lag >= AltitudeGlitchText.Seconds - Dt - 1e-3f && lag <= AltitudeGlitchText.Seconds + 2f * Dt && banners.FindAll(b => b.text == lockLine).Count == 1 &&
                          AltitudeChange.BannerStyle(lockLine) == WorldBanner.Style.Alarm);
                }
                int expect = AltitudeFeel.DivePattern.Length + CountBefore(AltitudeFeel.ClimbPattern, AltitudeFeel.StallCut) + AltitudeFeel.ClimbPattern.Length;
                Check(tag + "one pattern on the dive (" + AltitudeFeel.DivePatterns + "), the denied pull-up's ignition (" + AltitudeFeel.StallPatterns + "), one on the restored climb (" +
                      AltitudeFeel.ClimbPatterns + "): " + AltitudeFeel.Pulses + " taps (" + expect + ")",
                      AltitudeFeel.DivePatterns == 1 && AltitudeFeel.StallPatterns == 1 && AltitudeFeel.ClimbPatterns == 1 && AltitudeFeel.Pulses == expect &&
                      AltitudeChange.Pass.Restores == 1);
                Check(tag + "no move's tap lands while the denied pattern runs (" + pulsesWhileDenied + "); the denied pattern itself still plays (" + AltitudeDenied.Haptic + ")",
                      !deniedOverlap && AltitudeDenied.Haptic >= 6);
            }
            else
            {
                int expect = AltitudeFeel.DivePattern.Length + AltitudeFeel.ClimbPattern.Length;
                Check(tag + "one pattern on the dive (" + AltitudeFeel.DivePatterns + "), one on the climb (" + AltitudeFeel.ClimbPatterns + "): " + AltitudeFeel.Pulses + " taps (" + expect + "), no hack",
                      AltitudeFeel.DivePatterns == 1 && AltitudeFeel.ClimbPatterns == 1 && AltitudeFeel.StallPatterns == 0 && AltitudeFeel.Pulses == expect && AltitudeGlitchText.Runs == 0);
            }
            int fromMoves = AltitudeFeel.Pulses + (low ? AltitudeDenied.Haptic + AltitudeDenied.Slams : 0);
            if (vibration)
                Check(tag + "the device gets the taps (" + played + " pulses through Haptics, " + fromMoves + " asked for by the moves and the denied climb)", played >= AltitudeFeel.Pulses && played > 0);
            else
                Check(tag + "nothing reaches the device (" + played + " pulses) though the moves still ran their patterns (" + AltitudeFeel.Pulses + ")", played == 0 && AltitudeFeel.Pulses > 0);
        }
        finally
        {
            Haptics.Played -= count;
            DeathHaptics.Enabled = true;
        }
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

    static void Level(float at) { clock = at; secondsLeft = Mathf.Max(0f, 160f - at); live = true; forceClimb = false; bossNear = bossRunning = false; }

    static void StepLive(WorldBackdrop wb, float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            if (autoBoss)
            {
                if (!bossNear && secondsLeft <= BossWarningConfig.Lead) bossNear = true;
                if (clock >= 160f) { bossRunning = true; bossNear = true; }
            }
            wb.Step(Dt);
            clock += Dt * Time.timeScale;
            secondsLeft = Mathf.Max(0f, 160f - clock);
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
