using UnityEngine;

// Spire's attack cues (Resources/Audio/Attack/Spire; generator Audio/EnemyDeathSrc~/build_spire_sounds.py): blast (the Carillon's bronze toll), jet (the Steam
// Kettle's hiss + boiler thump), wave (the Gale Vane's rising wind + canvas snap), arc (the Arc Rigger's coil charge + sizzle), strike (the Rivet Press's iron
// thud + riveting stutter). Each has 3 round clips of 0.35-1.4 s, none beepy (spectral + autocorrelation checks on the imported samples), the label -> cue map
// reaches them, and no other world's sound changes.
//
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites AttackAudioTest
public static class AttackAudioTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[AAT] PASS  " : "[AAT] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const int Spire = 7;
    static readonly string[] Cues = { "blast", "jet", "wave", "arc", "strike" };
    static double clock;

    public static int Execute()
    {
        fails = 0;
        bool asim = AttackAudio.Simulate; var c2 = AttackAudio.Clock;
        try
        {
            AttackAudio.Simulate = true; AttackAudio.Clock = () => clock;
            AttackAudio.ClearCache();
            Exist();
            Labels();
            Round();
            Isolation();
        }
        finally { AttackAudio.Simulate = asim; AttackAudio.Clock = c2; AttackAudio.ClearCache(); }
        Debug.Log("[AAT] failures: " + fails);
        return fails;
    }

    static void Exist()
    {
        bool all = true;
        foreach (var c in Cues) all &= AttackAudio.Variants(Spire, c) == 3;
        Check("Spire has 3 variants of each of its five attack cues (" + string.Join(", ", Cues) + ")", all);
        bool dur = true; string bad = "";
        foreach (var c in Cues)
            for (int v = 0; v < 3; v++)
            {
                var clip = AttackAudio.Clip(Spire, c, v);
                bool ok = clip != null && clip.channels == 1 && clip.length >= .35f && clip.length <= 1.4f + .01f;
                if (!ok) { dur = false; bad += c + "_" + v + " "; }
            }
        Check("every Spire cue clip is mono and 0.35-1.4 s " + bad, dur);
        clock += 5;
        Check("a Spire cue plays and a repeat inside the interval is folded in",
              AttackAudio.Play(Spire, "blast") && AttackAudio.Played == 1 && AttackAudio.Play(Spire, "blast") && AttackAudio.Played == 1 && AttackAudio.Dropped == 1);
    }

    static void Labels()
    {
        Check("labels map to Spire's cues (cold blast / blast -> blast, jet, surf wave -> wave, arc span -> arc, strike) without moving the others",
              AttackAudio.CueOf("cold blast") == "blast" && AttackAudio.CueOf("blast") == "blast" && AttackAudio.CueOf("jet") == "jet" && AttackAudio.CueOf("surf wave") == "wave" &&
              AttackAudio.CueOf("arc span") == "arc" && AttackAudio.CueOf("strike") == "strike" && AttackAudio.CueOf("arc") == "arc" && AttackAudio.CueOf("gust") == "gust" &&
              AttackAudio.CueOf("hail") == "hail" && AttackAudio.CueOf("tentacle lash") == "lash" && AttackAudio.CueOf("vine lash") == "" && AttackAudio.CueOf("trunk") == "");
        Check("Spire's cues are its own (no fallback from another world)",
              AttackAudio.Fallback(Spire, "blast") < 0 && AttackAudio.Fallback(Spire, "arc") < 0 && AttackAudio.Fallback(Spire, "strike") < 0 && AttackAudio.Fallback(Spire, "wave") < 0);
    }

    // round, not beepy: low centroid, almost nothing above 4 kHz, no periodic (ringing) run over 80 ms, no clipping
    static void Round()
    {
        int bad = 0, n = 0; string log = "";
        foreach (var c in Cues)
            for (int v = 0; v < 3; v++)
            {
                n++;
                var clip = AttackAudio.Clip(Spire, c, v);
                string why = Why(clip);
                if (why != null) { bad++; log += c + "_" + v + ":" + why + " "; }
            }
        Check("none of the " + n + " Spire cue clips is beepy, harsh or clipped (" + bad + " bad) " + log, bad == 0 && n == 15);
    }

    static string Why(AudioClip clip)
    {
        if (clip == null) return "missing";
        var d = new float[clip.samples * clip.channels];
        if (!clip.GetData(d, 0)) return "unreadable";
        int n = d.Length, size = 882;
        float peak = 0; for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        if (peak >= .9999f) return "clips";
        // spectrum shares from a 4096-point DFT sweep of 20 windows would be heavy; use a one-pole split: energy of the 1st difference approximates the high share
        double eAll = 0, eHi = 0, prev = 0, prev2 = 0;
        for (int i = 0; i < n; i++)
        {
            double s = d[i]; eAll += s * s;
            double hp = s - 2 * prev + prev2;                     // second difference: ~ (2 sin(w/2))^4 weighting, > 4 kHz strongly favoured
            eHi += hp * hp; prev2 = prev; prev = s;
        }
        double ratio = eHi / (eAll + 1e-30);                      // white noise gives 6; a low-passed, round cue gives well under 1
        if (ratio > 1.5) return "bright(" + ratio.ToString("0.00") + ")";
        double peakE = 0;
        for (int i = 0; i + size <= n; i += size) { double e = 0; for (int j = 0; j < size; j++) e += d[i + j] * d[i + j]; if (e > peakE) peakE = e; }
        int run = 0, best = 0;
        for (int i = 0; i + size <= n; i += size)
        {
            double e = 0; for (int j = 0; j < size; j++) e += d[i + j] * d[i + j];
            if (e < peakE * 1e-3) { run = 0; continue; }
            double bestR = 0;
            for (int lag = 20; lag < 400; lag += 3) { double r = 0; for (int j = 0; j + lag < size; j++) r += d[i + j] * d[i + j + lag]; if (r > bestR) bestR = r; }
            if (bestR / e > .85) { run++; best = Mathf.Max(best, run); } else run = 0;
        }
        if (best * size / 44100f > .08f) return "tonal(" + (best * size / 44.1f).ToString("0") + "ms)";
        return null;
    }

    static void Isolation()
    {
        bool silent = true;
        for (int w = 0; w < 7; w++) foreach (var c in new[] { "blast" }) silent &= AttackAudio.Variants(w, c) == 0;
        silent &= AttackAudio.Variants(0, "jet") == 0 && AttackAudio.Variants(1, "arc") == 0 && AttackAudio.Variants(3, "wave") == 0 && AttackAudio.Variants(4, "arc") == 0;
        silent &= AttackAudio.Variants(4, "jet") == 3 && AttackAudio.Variants(4, "wave") == 3 && AttackAudio.Variants(5, "arc") == 3 && AttackAudio.Variants(5, "gust") == 3;
        Check("Spire's cues do not leak: no other world gets 'blast', and Tide / Storm keep their own jet / wave / arc / gust", silent);
    }
}
