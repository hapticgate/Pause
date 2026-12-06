using UnityEngine;

// "LIMIT BREAK AVAILABLE" (1.3.0, user: "right now its not easy to see a ship can be limit broken"): the cue that tells the
// player a ship has something new to buy once it has had its final upgrade (ShipLimitBreak).
//
//   WHEN    ShowsFor(id): the flag is on (FeatureFlags.LimitBreakCue), the ship is Eligible (owned + final upgrade), it has a
//           step left to buy and it is NOT limit broken yet. Once the first step is bought the berth's own crackle
//           (LimitBreakPulse) marks it instead, so the cue retires. Dust is not part of it: the cue says what the ship CAN do;
//           the chips' prices say what the player can afford.
//   BERTH   (DockBay.LimitCue) an electric dashed frame just outside the bay that marches and breathes, and a small
//           "LIMIT BREAK" pill on the bay's lane edge. Crisp: point-filtered procedural pixels, no blur.
//   CARD    (DockPopup.LimitBreak) the LIMIT row is framed in the same electric line, a highlight sweeps across it, and both
//           chips' rings breathe until one is tapped; a previewed first break sweeps the LIMIT BREAK button too.
//   ONCE    TryCallout(): the first time any ship shows the cue in the dock, a "NEW: LIMIT BREAK" bubble (DockLimitCallout)
//           beside that berth explains it, remembered in PlayerPrefs (CalloutSeenKey). Never in developer mode (every ship is at its final upgrade there,
//           so it would spend the player's one callout).
//
// Every animation is a pure function of unscaled time (Breath, Sweep, DashPhase): nothing allocates per frame.
public static class LimitBreakCue
{
    public const string CalloutSeenKey = "limitBreakCueSeen";
    public const string CalloutHeading = "NEW: LIMIT BREAK";
    public const string CalloutText = "TAP THIS SHIP TO GO PAST MAX";
    public const string PillText = ShipLimitBreak.Title;

    // ---- timing (seconds) ----
    public const float BreathPeriod = 1.4f;     // the frame / rings: one slow breath (well under the 3 flashes a second strobe cap)
    public const float DashStep = .12f;         // the frame's dashes march one phase this often
    public const float SweepPeriod = 2.2f;      // a highlight crosses the LIMIT row once per period...
    public const float SweepSeconds = .55f;     // ...taking this long
    public const float BreathLow = .45f, BreathHigh = 1f;
    public const int BreathSteps = 4;           // the breath is quantised (pixel-art style: a few hard levels, no smooth glow)

    public static bool Enabled => FeatureFlags.On(FeatureFlags.LimitBreakCue);

    // The cue is shown for ship `id` (berth and card).
    public static bool ShowsFor(int id)
    {
        if (!Enabled || !ShipLimitBreak.Eligible(id) || ShipLimitBreak.IsBroken(id)) return false;
        return ShipLimitBreak.HeartsLeft(id) > 0 || ShipLimitBreak.DronesLeft(id) > 0;
    }

    // Any ship shows it (the one-time callout).
    public static bool AnyShows()
    {
        for (int id = 1; id < shopingShips.RosterTotal; id++)
            if (ShowsFor(id)) return true;
        return false;
    }

    public static bool CalloutSeen => PlayerPrefs.GetInt(CalloutSeenKey, 0) == 1;

    // The callout is due: never seen, a ship shows the cue, not developer mode.
    public static bool CalloutDue() { return Enabled && !CalloutSeen && !DeveloperUnlocks.Enabled && AnyShows(); }

    // Spends the one-time callout when it is due (the dock calls this whenever its berths refresh): true = show it now
    // (SpaceDock points a DockLimitCallout at FirstShowing()).
    public static bool TryCallout()
    {
        if (!CalloutDue()) return false;
        PlayerPrefs.SetInt(CalloutSeenKey, 1);
        PrefsSaver.SaveNow();
        return true;
    }

    // The first ship (by id) that shows the cue, 0 when none.
    public static int FirstShowing()
    {
        for (int id = 1; id < shopingShips.RosterTotal; id++)
            if (ShowsFor(id)) return id;
        return 0;
    }

    // ---------------------------------------------------------- animation (pure, allocation free)

    // 0..1 breath, quantised to BreathSteps levels between BreathLow and BreathHigh.
    public static float Breath(float t)
    {
        float s = .5f - .5f * Mathf.Cos(t * (2f * Mathf.PI / BreathPeriod));
        float q = Mathf.Round(s * (BreathSteps - 1)) / (BreathSteps - 1);
        return Mathf.Lerp(BreathLow, BreathHigh, q);
    }

    // Which of the two dash phases the frame shows.
    public static int DashPhase(float t) { return ((int)Mathf.Floor(t / DashStep)) & 1; }

    // Where the sweep is across its target: 0..1 while it crosses, -1 between sweeps.
    public static float Sweep(float t)
    {
        float u = Mathf.Repeat(t, SweepPeriod);
        return u < SweepSeconds ? u / SweepSeconds : -1f;
    }

    // ---------------------------------------------------------- art (procedural, point-filtered)

    // The berth frame: the bay (96 x 128 kit px, nose up) plus FrameMargin px each side; a 2 px dashed line round the
    // outside, solid L corners. Two sprites, the dashes shifted half a period (the march).
    public const int FrameMargin = 4, DashOn = 6, DashOff = 4;
    static Sprite[] frames;

    public static Sprite Frame(int phase)
    {
        if (frames == null || frames[0] == null || frames[1] == null)
        {
            frames = new Sprite[2];
            for (int p = 0; p < 2; p++) frames[p] = BuildFrame(p);
        }
        return frames[phase & 1];
    }

    public static int FrameWidthPx => DockLayout.BayWpx + 2 * FrameMargin;
    public static int FrameHeightPx => DockLayout.BayLpx + 2 * FrameMargin;

    static Sprite BuildFrame(int phase)
    {
        int w = FrameWidthPx, h = FrameHeightPx;
        var px = new Color32[w * h];
        var dash = new Color32(255, 255, 255, 210);
        var solid = new Color32(255, 255, 255, 255);
        const int thick = 2, corner = 10;
        int period = DashOn + DashOff, shift = phase * (period / 2);
        // walk the perimeter once (clockwise from the bottom-left), so the dashes run on round the corners
        int d = 0;
        for (int x = 0; x < w; x++, d++) Edge(px, w, x, 0, 0, 1, thick, Dash(d, shift, period) ? dash : default(Color32));
        for (int y = 0; y < h; y++, d++) Edge(px, w, w - 1, y, -1, 0, thick, Dash(d, shift, period) ? dash : default(Color32));
        for (int x = w - 1; x >= 0; x--, d++) Edge(px, w, x, h - 1, 0, -1, thick, Dash(d, shift, period) ? dash : default(Color32));
        for (int y = h - 1; y >= 0; y--, d++) Edge(px, w, 0, y, 1, 0, thick, Dash(d, shift, period) ? dash : default(Color32));
        // solid L corners
        for (int k = 0; k < corner; k++)
            for (int t = 0; t < thick; t++)
            {
                Put(px, w, k, t, solid); Put(px, w, t, k, solid);
                Put(px, w, w - 1 - k, t, solid); Put(px, w, w - 1 - t, k, solid);
                Put(px, w, k, h - 1 - t, solid); Put(px, w, t, h - 1 - k, solid);
                Put(px, w, w - 1 - k, h - 1 - t, solid); Put(px, w, w - 1 - t, h - 1 - k, solid);
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "limit_cue_frame_" + phase };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), DockLayout.PixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = tex.name;
        return sprite;
    }

    static bool Dash(int d, int shift, int period) { return (d + shift) % period < DashOn; }

    static void Edge(Color32[] px, int w, int x, int y, int ix, int iy, int thick, Color32 c)
    {
        for (int t = 0; t < thick; t++) Put(px, w, x + ix * t, y + iy * t, c);
    }

    static void Put(Color32[] px, int w, int x, int y, Color32 c)
    {
        int i = y * w + x;
        if (x >= 0 && x < w && i >= 0 && i < px.Length) px[i] = c;
    }

    // A 1 x 1 white sprite (the UI sweep bar and the row frame's fill), point-filtered.
    static Sprite white;
    public static Sprite White
    {
        get
        {
            if (white != null) return white;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "limit_cue_white" };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply(false, true);
            white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f, 0, SpriteMeshType.FullRect);
            white.name = tex.name;
            return white;
        }
    }
}
