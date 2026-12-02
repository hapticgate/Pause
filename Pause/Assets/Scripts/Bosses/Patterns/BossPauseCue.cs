using UnityEngine;
using UnityEngine.UI;

// THE PAUSE CHECK'S CUE (BossPauseCheck, docs/boss-rhythm-patterns.md): the wall is the boss asking for a pause, and a new player
// does not know that yet. So through the warning -- the tell and the hang, until the wall moves -- the game's own pause icon
// (Resources/PauseGlow/pausedGlow_a / _b, the bars the frozen world shows) and the word PAUSE, lettered like the PAUSED caption
// (PausedLabel: the logo's red, its white contour), sit just under the wall's line, the side the ship is on.
//
// WHEN
//   * only while the player has a pause in hand (IPatternHost.PlayerCanPause): with none the weak spot crumbles by itself and
//     the cue would ask for something the player cannot do, so it shows nothing;
//   * it fades in over the first beat of the tell, pulses on the song's beats (the icon flips between its two glow frames
//     on each), and fades as the wall starts to fall;
//   * it goes the moment it is answered: the player PAUSES (a quick fade on real time -- the world is frozen, and the player
//     is choosing where to blink), or a HOLE opens in the wall (a fade on game time), or the last pause is spent;
//   * a freeze freezes it: no pulse, no fade, no move while the world stands still (a freeze that is not the player's own
//     pause: the cue simply holds its pose);
//   * the first FullWalls walls a player meets get the whole cue; after that it is the icon alone, a little fainter (the
//     count is one PlayerPrefs int, SeenKey; Options > Tutorial resets it with the first-time hints).
//
// WHERE (Place): the cue's box, pulse included, is kept inside the screen's safe area and the rails, clear of the wall's row
// (its shots and its line marker), clear of the weak spot's marker and clear of the ship. It prefers the middle just under the
// line, then the side away from the ship, then lower, then above the line; it stays where it is while that place stays clear
// (no jitter as the ship moves).
//
// The logic is pure (Begin / Step / Place: the tests drive it with no scene); the view (BossPauseCueView) only draws it.
public sealed class BossPauseCue
{
    public const string Caption = "PAUSE";
    public const string SeenKey = "boss_pause_cue_seen";
    public const int FullWalls = 3;               // walls that get the whole cue; after them, the icon alone

    public const float FadeIn = .15f;             // game seconds
    public const float FadeOut = .2f;             // game seconds (a hole, the wall moving)
    public const float DismissSeconds = .12f;     // real seconds (the player paused: the world is frozen)
    public const float CompactAlpha = .8f;
    public const float PulseAmp = .14f;           // the beat's punch, as a share of the size
    public const float LineClear = .42f;          // half-height of the wall's row kept clear: line marker .22, shots .13, creep .12
    public const float WeakClear = .55f;          // half-size of the weak spot's box kept clear (its marker is .52 round)
    public const float Gap = .1f;
    public const float ShipKeep = .62f;           // radius round the ship kept clear (its hull and a margin)
    public const float IconHeight = .6f;          // world units
    public const float CapHeight = .32f;          // world units: the letters' height
    public static readonly Vector2 FullSize = new Vector2(2.7f, .62f);   // icon + PAUSE (the view measures the real width)
    public static readonly Vector2 CompactSize = new Vector2(.56f, .56f);

    // The room the cue may use, world units: the screen's safe area, inside the rails.
    public struct Frame
    {
        public float left, right, bottom, top;
        public bool Contains(Rect r) => r.xMin >= left - 1e-4f && r.xMax <= right + 1e-4f && r.yMin >= bottom - 1e-4f && r.yMax <= top + 1e-4f;
    }

    public enum Look { Off, Full, Compact }

    // ---- state (read by the view and the tests) ----
    public Look Kind { get; private set; }
    public float Alpha { get; private set; }
    public float Pulse { get; private set; } = 1f;
    public int BeatIndex { get; private set; }
    public Vector2 Centre { get; private set; }
    public Vector2 Size { get; private set; }
    public int Slot { get; private set; } = -1;
    public bool Live { get; private set; }            // asking (not yet answered, the wall not yet falling)
    public bool Dismissed { get; private set; }
    public string Why { get; private set; } = "";      // why it went: "pause", "hole", "no pause", "falls", "stop"
    public bool Visible => Alpha > .001f && Kind != Look.Off;
    public int Shown { get; private set; }             // walls it has shown for (since this object was made)
    public Vector2 FullSizeNow = FullSize;             // the view sets the measured size of icon + word

    // the box it may cover at its largest (the pulse included)
    public Rect Box => BoxAt(Centre, Size * (1f + PulseAmp));

    float age, seconds, lineY, weakX, holdAlpha;
    bool fadeReal;
    Frame frame;

    // The warning starts (the tell's first frame). lineY / weakX: the wall's line and its weak spot (BossPatternRunner.SealFormY,
    // SealWeakX); `warnSeconds`: from now until the wall moves (SealWarning); `wallsSeen`: walls the player has met before.
    public void Begin(float lineY, float weakX, float warnSeconds, bool canPause, int wallsSeen, Frame frame, Vector2 ship)
    {
        this.lineY = lineY; this.weakX = weakX; this.frame = frame;
        seconds = Mathf.Max(.1f, warnSeconds);
        age = 0f; Alpha = 0f; Pulse = 1f; BeatIndex = 0; Slot = -1;
        Dismissed = false; fadeReal = false; Why = "";
        if (!canPause) { Kind = Look.Off; Live = false; Why = "no pause"; return; }
        Kind = wallsSeen < FullWalls ? Look.Full : Look.Compact;
        Size = Kind == Look.Full ? FullSizeNow : CompactSize;
        Live = true;
        Shown++;
        Place(ship);
    }

    // Takes it down at once (the fight ended, the attack was cut).
    public void Stop() { Live = false; Alpha = 0f; Dismissed = true; Why = "stop"; }

    // One frame. dt: game time (0 while the world is frozen); realDt: real time; playerPaused: the world is frozen because the
    // player lifted the finger (their pause); holeOpened: a shot of the wall was shot down; beat: the song's beat now (NaN: none).
    public void Step(float dt, float realDt, bool playerPaused, bool canPause, bool holeOpened, Vector2 ship, double beat)
    {
        if (Kind == Look.Off) return;
        if (Live && playerPaused) Dismiss("pause", true);
        if (Dismissed)
        {
            float step = fadeReal ? realDt / DismissSeconds : dt / FadeOut;
            Alpha = Mathf.Max(0f, Alpha - Mathf.Max(0f, step) * holdAlpha);
            return;
        }
        if (dt <= 0f) return;                       // frozen: hold the pose
        if (holeOpened) { Dismiss("hole", false); return; }
        if (!canPause) { Dismiss("no pause", false); return; }
        age += dt;
        if (age >= seconds) { Dismiss("falls", false); return; }
        float full = Kind == Look.Compact ? CompactAlpha : 1f;
        Alpha = full * Mathf.Clamp01(age / FadeIn);
        double b = !double.IsNaN(beat) && !double.IsInfinity(beat) ? beat : age * 2.0;
        double f = b - System.Math.Floor(b);
        float k = 1f - (float)f;
        Pulse = 1f + PulseAmp * k * k * k;
        BeatIndex = (int)System.Math.Floor(b);
        Place(ship);
    }

    void Dismiss(string why, bool real)
    {
        Live = false; Dismissed = true; fadeReal = real; Why = why;
        holdAlpha = Mathf.Max(.01f, Alpha);
    }

    void Place(Vector2 ship)
    {
        var to = PlaceFor(frame, lineY, weakX, Size * (1f + PulseAmp), ship, ShipKeep, Slot, out int slot);
        Slot = slot; Centre = to;
    }

    public static Rect BoxAt(Vector2 centre, Vector2 size) => new Rect(centre - size * .5f, size);

    // ---- where it goes (pure) ----

    // The candidate places, in order of preference for a ship on the `shipSide` (-1 left, +1 right): under the line in the
    // middle, then away from the ship, then toward it; the same a row lower; then above the line.
    static readonly int[] OrderLeftShip = { 0, 2, 1, 3, 5, 4, 6, 8, 7 };    // ship on the left: the right side first
    static readonly int[] OrderRightShip = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };

    public static Vector2 SlotCentre(int slot, Frame fr, float lineY, Vector2 size)
    {
        int row = slot / 3, col = slot % 3;
        // (a row's whole width is clear of the weak spot's box as well as the line: the cue never needs to dodge it sideways)
        float clear = Mathf.Max(LineClear, WeakClear);
        float below = lineY - clear - Gap - size.y * .5f;
        float y = row == 0 ? below : row == 1 ? below - size.y - Gap : lineY + clear + Gap + size.y * .5f;
        float mid = (fr.left + fr.right) * .5f;
        float x = col == 0 ? mid : col == 1 ? fr.left + size.x * .5f : fr.right - size.x * .5f;
        // inside the frame (a short screen pushes it up or down; Clear then decides whether that is still a good place)
        x = Mathf.Clamp(x, fr.left + size.x * .5f, Mathf.Max(fr.left + size.x * .5f, fr.right - size.x * .5f));
        y = Mathf.Clamp(y, fr.bottom + size.y * .5f, Mathf.Max(fr.bottom + size.y * .5f, fr.top - size.y * .5f));
        return new Vector2(x, y);
    }

    // Is a box clear of the wall's row, the weak spot and the ship, and inside the frame?
    public static bool Clear(Rect box, Frame fr, float lineY, float weakX, Vector2 ship, float shipKeep)
    {
        if (!fr.Contains(box)) return false;
        if (box.yMin < lineY + LineClear && box.yMax > lineY - LineClear) return false;
        var weak = new Rect(weakX - WeakClear, lineY - WeakClear, WeakClear * 2f, WeakClear * 2f);
        if (box.Overlaps(weak)) return false;
        return ShipGap(box, ship) >= shipKeep;
    }

    // From the ship's centre to the nearest point of the box (0 inside it).
    public static float ShipGap(Rect box, Vector2 ship)
    {
        // (nested two-argument calls: the three-argument Mathf.Max is the params overload, an array a call, every frame the cue is up)
        float dx = Mathf.Max(Mathf.Max(box.xMin - ship.x, 0f), ship.x - box.xMax);
        float dy = Mathf.Max(Mathf.Max(box.yMin - ship.y, 0f), ship.y - box.yMax);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // The place for the cue: the one it is in while that stays clear, else the first clear one; if none is (a ship hugging the
    // line on a tiny screen), the one furthest from the ship.
    public static Vector2 PlaceFor(Frame fr, float lineY, float weakX, Vector2 size, Vector2 ship, float shipKeep, int current, out int slot)
    {
        if (current >= 0)
        {
            var c = SlotCentre(current, fr, lineY, size);
            if (Clear(BoxAt(c, size), fr, lineY, weakX, ship, shipKeep)) { slot = current; return c; }
        }
        var order = ship.x < (fr.left + fr.right) * .5f ? OrderLeftShip : OrderRightShip;
        int best = order[0]; float bestGap = -1f;
        foreach (int s in order)
        {
            var c = SlotCentre(s, fr, lineY, size);
            var box = BoxAt(c, size);
            if (Clear(box, fr, lineY, weakX, ship, shipKeep)) { slot = s; return c; }
            float g = ShipGap(box, ship);
            if (g > bestGap) { bestGap = g; best = s; }
        }
        slot = best;
        return SlotCentre(best, fr, lineY, size);
    }

    // The frame on a screen: its safe area (screen px) through the gameplay camera (orthographic `size`, centred at camY), inside
    // the rails' inner edge.
    public static Frame FrameFor(Vector2 screen, Rect safe, float orthoSize, float camY, float railEdge)
    {
        float upp = 2f * orthoSize / Mathf.Max(1f, screen.y);
        float halfW = orthoSize * screen.x / Mathf.Max(1f, screen.y);
        const float Inset = .05f;
        return new Frame
        {
            left = Mathf.Max(-railEdge, -halfW + safe.xMin * upp) + Inset,
            right = Mathf.Min(railEdge, -halfW + safe.xMax * upp) - Inset,
            bottom = camY - orthoSize + safe.yMin * upp + Inset,
            top = camY - orthoSize + safe.yMax * upp - Inset,
        };
    }

    // ---- the save: walls the player has met with a pause in hand ----
    public static int WallsSeen => PlayerPrefs.GetInt(SeenKey, 0);
    public static void CountWall()
    {
        int n = WallsSeen;
        if (n >= FullWalls) return;                  // nothing more to learn: stop writing
        PlayerPrefs.SetInt(SeenKey, n + 1);
        PrefsSaver.MarkDirty();
    }
    public static void ResetSeen() { PlayerPrefs.DeleteKey(SeenKey); }
}

// Draws a BossPauseCue: the pause icon (its two glow frames, one a beat) and PAUSE beside it, at the cue's place and pulse, on its
// own object (under the boss, but placed in world space: the boss's sway does not move it). Built on first use; nothing is made or looked up per frame. It has no
// raycaster and nothing raycastable: it can never take a touch.
public sealed class BossPauseCueView
{
    public const string ObjectName = "~BossPauseCue";
    public const int SortingOrder = 40;           // over the boss's shots (30-32) and its markers (24)
    const int FontSize = 64;
    const float CapRatio = .72f;                  // Orbitron's cap height as a share of the font size

    GameObject root;
    Transform body;
    SpriteRenderer icon;
    Sprite glowA, glowB;
    CanvasGroup word;
    RectTransform wordBox;
    float wordWidth;                              // world units

    public GameObject Root => root;

    // `parent`: the boss (the cue goes with it when the fight is torn down; it is placed in world space, so the sway does not move it)
    public void Build(BossPauseCue cue, Transform parent = null)
    {
        if (root != null) return;
        root = new GameObject(ObjectName);
        if (parent != null) root.transform.SetParent(parent, false);
        body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);

        glowA = Resources.Load<Sprite>("PauseGlow/pausedGlow_a");
        glowB = Resources.Load<Sprite>("PauseGlow/pausedGlow_b");
        var ig = new GameObject("Icon", typeof(SpriteRenderer));
        ig.transform.SetParent(body, false);
        icon = ig.GetComponent<SpriteRenderer>();
        icon.sprite = glowA;
        icon.sortingOrder = SortingOrder;
        float ih = glowA != null ? glowA.bounds.size.y : 1.28f;
        ig.transform.localScale = Vector3.one * (BossPauseCue.IconHeight / Mathf.Max(.01f, ih));

        var wg = new GameObject("Word", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        wg.transform.SetParent(body, false);
        var canvas = wg.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = SortingOrder;
        word = wg.GetComponent<CanvasGroup>();
        word.blocksRaycasts = false; word.interactable = false;
        float unit = BossPauseCue.CapHeight / (FontSize * CapRatio);   // world units per canvas unit
        wg.transform.localScale = new Vector3(unit, unit, 1f);

        var tg = new GameObject("Text", typeof(RectTransform), typeof(Text));
        tg.transform.SetParent(wg.transform, false);
        var text = tg.GetComponent<Text>();
        text.font = WorldBanner.OrbitronOrBuiltin();
        text.fontSize = FontSize;
        text.fontStyle = FontStyle.Normal;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.color = Color.white;
        text.text = BossPauseCue.Caption;
        // the PAUSED caption's lettering (the logo's red, its white contour), with an ink drop so it reads on a hot backdrop
        tg.AddComponent<PausedLabelGradient>().Set(PausedLabel.FillTop, PausedLabel.FillBottom);
        var contour = tg.AddComponent<Outline>();
        contour.effectColor = PausedLabel.Contour;
        contour.effectDistance = new Vector2(2.4f, 2.4f);
        var shadow = tg.AddComponent<Shadow>();
        shadow.effectColor = AkiraPalette.Ink;
        shadow.effectDistance = new Vector2(4f, -5f);

        float w = text.preferredWidth + 10f, h = FontSize * CapRatio + 14f;
        wordBox = (RectTransform)wg.transform;
        wordBox.sizeDelta = new Vector2(w, h);
        wordBox.pivot = new Vector2(0f, .5f);
        var tr = (RectTransform)tg.transform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, .5f);
        tr.sizeDelta = new Vector2(w, h);
        tr.anchoredPosition = Vector2.zero;
        wordWidth = w * unit;
        // the measured width (a font that failed to load measures 0: keep the estimate)
        if (wordWidth > .3f)
            cue.FullSizeNow = new Vector2(BossPauseCue.IconHeight + BossPauseCue.Gap + wordWidth, Mathf.Max(BossPauseCue.IconHeight, h * unit));
        root.SetActive(false);
    }

    public void Render(BossPauseCue cue)
    {
        if (root == null) return;
        bool on = cue.Visible;
        if (root.activeSelf != on) root.SetActive(on);
        if (!on) return;
        root.transform.position = new Vector3(cue.Centre.x, cue.Centre.y, 0f);
        body.localScale = Vector3.one * cue.Pulse;
        bool full = cue.Kind == BossPauseCue.Look.Full;
        float left = -cue.Size.x * .5f;
        icon.transform.localPosition = new Vector3(full ? left + BossPauseCue.IconHeight * .5f : 0f, 0f, 0f);
        icon.sprite = (cue.BeatIndex & 1) == 0 || glowB == null ? glowA : glowB;
        var c = icon.color; c.a = cue.Alpha; icon.color = c;
        if (word.gameObject.activeSelf != full) word.gameObject.SetActive(full);
        if (full)
        {
            word.alpha = cue.Alpha;
            wordBox.localPosition = new Vector3(left + BossPauseCue.IconHeight + BossPauseCue.Gap, 0f, 0f);
        }
    }

    public void Dispose()
    {
        if (root == null) return;
        if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
        root = null;
    }
}
