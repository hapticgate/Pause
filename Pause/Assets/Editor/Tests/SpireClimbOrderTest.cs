using System.Collections.Generic;
using UnityEngine;

// THE ORDER OF EVERY CLIMB (ClimbBands): ground (A | B) -> cloud punch -> Tether Ring -> cloud punch -> high (A | B), at the same
// frames in all four combinations. Drives the same walk the review-frame tool captures (SpireBandFrames.Trace) and reads the set
// on screen at every captured frame.
public static class SpireClimbOrderTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CLIMBORDER] PASS  " : "[CLIMBORDER] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    // seed -> (ground variant, high variant)
    static readonly (int seed, int ground, int high)[] Combos = { (5, 1, 3), (1, 1, 5), (0, 4, 3), (3, 4, 5) };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            int[] swap1 = new int[4], swap2 = new int[4];
            for (int c = 0; c < Combos.Length; c++)
            {
                var cb = Combos[c];
                var rows = SpireBandFrames.Trace(cb.seed);
                string tag = "seed " + cb.seed + " (ground v" + cb.ground + ", high v" + cb.high + ")";
                bool ok = rows.Count == 27;
                int first1 = -1, first2 = -1;
                foreach (var r in rows)
                {
                    string name = r.Substring(0, r.IndexOf(' '));
                    if (r.Contains(" staged ") && !r.Contains("root False")) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " the staged set must stay hidden until its swap"); }
                    int set = Field(r, "set=");
                    int want = name.StartsWith("roots") ? cb.ground : name.StartsWith("cloudcity") ? 2 : name.StartsWith("crown") ? cb.high : -1;
                    if (want > 0 && set != want) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " expected v" + want); }
                    if (name.StartsWith("climb1-"))
                    {
                        int k = int.Parse(name.Substring(7, 2));
                        if (set == 2 && first1 < 0) first1 = k;
                        if (first1 < 0 && set != cb.ground) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " before its swap must be the ground"); }
                        if (first1 >= 0 && set != 2) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " after its swap must be the Tether Ring"); }
                    }
                    if (name.StartsWith("climb2-"))
                    {
                        int k = int.Parse(name.Substring(7, 2));
                        if (set == cb.high && first2 < 0) first2 = k;
                        if (first2 < 0 && set != 2) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " before its swap must be the Tether Ring"); }
                        if (first2 >= 0 && set != cb.high) { ok = false; Debug.Log("[CLIMBORDER] " + tag + ": " + r + " after its swap must be the high set"); }
                    }
                }
                // PIXELS: before its swap a punch still shows the band it leaves (frames 00-02 are nearer, in mean colour, to the band
                // being left than to the one it goes to; a staged next band drawn through the warning is the other way round)
                bool pixels = true;
                var legs = new[] { ("climb1", "roots-40s.png", "cloudcity-10s.png"), ("climb2", "cloudcity-40s.png", "crown-10s.png") };
                foreach (var (p, left, arrive) in legs)
                {
                    var cl = SpireBandFrames.TraceColours[left]; var ca = SpireBandFrames.TraceColours[arrive];
                    float apart = (cl - ca).magnitude;
                    for (int k = 0; k <= 2; k++)
                    {
                        var cf = SpireBandFrames.TraceColours[p + "-0" + k + ".png"];
                        float toLeft = (cf - cl).magnitude, toArrive = (cf - ca).magnitude;
                        Debug.Log("[CLIMBORDER] " + tag + " " + p + "-0" + k + ": colour " + toLeft.ToString("0.0") + " from the band it leaves, " + toArrive.ToString("0.0") + " from the one it goes to (they are " + apart.ToString("0.0") + " apart)");
                        // (only where the two bands differ in mean colour: the roots and the Tether Ring are 4 apart, so that leg is held by the
                        // structural check above -- the staged root stays inactive -- and by the contact sheet)
                        if (apart >= 15f && !(toLeft < toArrive)) pixels = false;
                    }
                }
                Check(tag + ": the rendered frames before each swap still show the band being left (no next band through the warning)", pixels);
                swap1[c] = first1; swap2[c] = first2;
                Check(tag + ": roots show the ground, the city the Tether Ring, the crown the high set, each punch swaps once and in order", ok && first1 > 0 && first2 > 0);
            }
            bool same = true;
            for (int c = 1; c < Combos.Length; c++) same &= swap1[c] == swap1[0] && swap2[c] == swap2[0];
            Check("all four climbs swap at the same frames (" + swap1[0] + " / " + swap2[0] + ")", same);
        }
        finally { ClimbBands.SeedOverride = -1; }
        Debug.Log("[CLIMBORDER] failures: " + fails);
        return fails;
    }

    static float Diff(float[] a, float[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++) s += Mathf.Abs(a[i] - b[i]);
        return (float)(s / a.Length);
    }

    static int Field(string row, string key)
    {
        int i = row.IndexOf(key);
        if (i < 0) return -1;
        i += key.Length;
        int j = i;
        while (j < row.Length && char.IsDigit(row[j])) j++;
        return int.Parse(row.Substring(i, j - i));
    }
}
