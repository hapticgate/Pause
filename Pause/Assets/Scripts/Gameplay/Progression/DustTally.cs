using UnityEngine;

// THE "+N" OF CAUGHT STAR DUST (RunLevel.Active; user, 2026-12-14: "when picking up fractional stardusts show + numbers so
// it can feel like something's being picked up"). Every piece caught -- the 0.25 / 0.5 / 0.75 fractions and the 1 / 3 / 5
// alike -- adds its face value to ONE running total over the ship ("+0.25", "+0.75", "+1.75" ... ticking up and punching
// with each catch), in the dust's own amber, instead of a number per piece: a pour vacuumed up in a sweep reads as one
// rising figure, not a cloud of clutter. After QuietSeconds with nothing caught the figure rises and fades
// (FadeSeconds, stepped), and the next catch starts a new total.
//
// Counted in quarters (exact, like RunLevel). The figure drops trailing zeros: +0.25, +0.5, +1.25, +3. It is the pieces'
// face value -- what the level bar counts -- not the wallet's share and not score points (the per-piece "+N" score popup
// of a 1 / 3 / 5 is off while this runs: the points still count, only their number over the piece is not drawn).
//
// ScoreHud draws it (ScoreHud.DustTally.cs); this is the pure part: the event, the merging and the text.
public static class DustTally
{
    public const float QuietSeconds = .4f;   // nothing caught for this long: the total is done (it fades; the next starts anew)
    public const float FadeSeconds = .45f;   // its rise and stepped fade after that
    public const int CachedQuarters = 1024;  // "+0" .. "+256" are made once each and kept (a capped boss burst is ~150)

    // collisionDetection: a piece worth `quarters` (1 / 2 / 3, or 4 / 12 / 20 for a 1 / 3 / 5) was caught by the ship at `ship`.
    public static event System.Action<int, Vector3> Caught;

    public static void OnCaught(int quarters, Vector3 ship)
    {
        if (quarters <= 0) return;
        var handler = Caught;
        if (handler == null) return;
        try { handler(quarters, ship); }
        catch (System.Exception e) { Debug.LogException(e); }   // a HUD problem never costs a catch
    }

    // A piece's face value in quarters: a fraction's own (DustBitPickup.quarters), a 1 / 3 / 5 by its size.
    public static int QuartersOf(DustSize size) { return size == DustSize.Large ? 20 : size == DustSize.Medium ? 12 : 4; }

    static readonly string[] cache = new string[CachedQuarters + 1];
    static readonly string[] fractions = { "", ".25", ".5", ".75" };

    // "+0.25", "+0.5", "+0.75", "+1", "+1.25", "+3" ... (invariant: always a point, never a comma).
    public static string Format(int quarters)
    {
        if (quarters < 0) quarters = 0;
        if (quarters <= CachedQuarters)
        {
            var s = cache[quarters];
            if (s == null) cache[quarters] = s = Build(quarters);
            return s;
        }
        return Build(quarters);
    }

    static string Build(int quarters)
    {
        return "+" + (quarters / 4).ToString(System.Globalization.CultureInfo.InvariantCulture) + fractions[quarters % 4];
    }

    // Makes every cached string now (ScoreHud's warm-up), so a catch never builds one.
    public static void Prewarm() { for (int q = 0; q <= CachedQuarters; q++) Format(q); }

    // ONE running total: catches within QuietSeconds of each other add up; a catch after that starts a new one.
    // Stepped on the world's clock (it freezes with the world). A struct: no allocation.
    public struct Run
    {
        public int Quarters;     // the total showing
        public float Since;      // s since the last catch; < 0: nothing yet
        public int Catches;      // pieces in this total

        public bool Live { get { return Since >= 0f && Since < QuietSeconds; } }
        // Drawn: live, or rising and fading after it.
        public bool Showing { get { return Since >= 0f && Since < QuietSeconds + FadeSeconds; } }

        // Adds a catch. True when it started a NEW total (none was live).
        public bool Add(int quarters)
        {
            bool fresh = !Live;
            if (fresh) { Quarters = 0; Catches = 0; }
            Quarters += Mathf.Max(0, quarters);
            Catches++;
            Since = 0f;
            return fresh;
        }

        public void Step(float dt)
        {
            if (Since < 0f) return;
            if (dt < 0f) { Clear(); return; }   // the run is over
            Since += dt;
            if (!Showing) Clear();
        }

        public void Clear() { Quarters = 0; Catches = 0; Since = -1f; }

        // 0..1 of its fade (0 while live).
        public float Fade01 { get { return Since <= QuietSeconds ? 0f : Mathf.Clamp01((Since - QuietSeconds) / FadeSeconds); } }

        // Its opacity: full while live and into its rise, then stepped (1 -> .6 -> .3) like the other popups.
        public float Alpha { get { float f = Fade01; return f < .35f ? 1f : f < .7f ? .6f : .3f; } }
    }

    public static Run NewRun() { return new Run { Since = -1f }; }
}
