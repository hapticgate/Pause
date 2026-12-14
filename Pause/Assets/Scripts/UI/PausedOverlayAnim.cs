using UnityEngine;
using UnityEngine.UI;

// Flipbook for the "paused" overlay (moveStarsBackground picks one of the
// PauseGlow variants each time the game freezes). Each time it is shown it
// pops in -- one tick squashed, one tick stretched, then the drawing -- and
// while it stays up a hard BONE glint sweeps across the bars every so often.
// The frames are drawn, not tweened (Art/UI/Pause/src~/build_pause.py), and
// it runs on unscaled time because the world is frozen at timeScale 0.
//
// It drives a SpriteRenderer (the in-run icon) or, with none, a UI Image (the time-stopped hint chip's glyph,
// FirstTimeHintsRunner): the same drawing, pop and glint wherever time is shown stopped.
public class PausedOverlayAnim : MonoBehaviour
{
    public const string GlowRoot = "PauseGlow";
    public const string FxRoot = "PauseGlowFx/";
    static Sprite[] glows;

    // The red-glow PAUSED variants (Resources/PauseGlow), loaded once.
    public static Sprite[] Glows()
    {
        if (glows == null || glows.Length == 0) glows = Resources.LoadAll<Sprite>(GlowRoot);
        return glows;
    }

    // One of the variants at random (null if none are shipped): rolled once each time time is shown stopped.
    public static Sprite PickGlow()
    {
        var all = Glows();
        return all == null || all.Length == 0 ? null : all[Random.Range(0, all.Length)];
    }
    const int Squash = 0, Stretch = 1, ShineFirst = 2, ShineCount = 4;
    // Pop-in tick (squash, stretch, rest). PausedLabel pops on the same one.
    public const float Tick = 1f / 24f;
    const float ShineEvery = 1.6f;

    SpriteRenderer sr;
    Image img;
    Sprite rest;
    Sprite[] frames;
    float clock;
    int step;          // 0 squash, 1 stretch, 2 rest/idle
    int shine = -1;
    float shineClock;
    Sprite lastShown;

    public static PausedOverlayAnim AddTo(GameObject go)
    {
        if (go == null) return null;
        var anim = go.GetComponent<PausedOverlayAnim>();
        return anim != null ? anim : go.AddComponent<PausedOverlayAnim>();
    }

    void Awake() { Bind(); }

    void Bind()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null && img == null) img = GetComponent<Image>();
    }

    bool Bound { get { return sr != null || img != null; } }

    Sprite Current
    {
        get { return sr != null ? sr.sprite : img != null ? img.sprite : null; }
        set { if (sr != null) sr.sprite = value; else if (img != null) img.sprite = value; }
    }

    // The drawing now on screen (tests, the preview rig).
    public Sprite Shown { get { return Current; } }
    public Sprite Rest { get { return rest; } }
    public int PopStep { get { return step; } }

    void OnEnable() { Restart(); }

    void Restart()
    {
        Bind();
        rest = Current;
        frames = rest != null ? FramesFor(rest.name) : null;
        step = 0;
        clock = 0f;
        shine = -1;
        shineClock = 0f;
        Show(frames != null ? frames[Squash] : null);
    }

    void OnDisable()
    {
        // Hand the chosen variant back untouched for the next pick.
        if (Bound && rest != null) Current = rest;
    }

    // pausedGlow_a -> PauseGlowFx/pausedGlow_a_0..5 (null if none drawn).
    public static Sprite[] FramesFor(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName) || !spriteName.StartsWith("pausedGlow_")) return null;
        var list = new Sprite[ShineFirst + ShineCount];
        for (int i = 0; i < list.Length; i++)
        {
            list[i] = Resources.Load<Sprite>(FxRoot + spriteName + "_" + i);
            if (list[i] == null) return null;
        }
        return list;
    }

    void Update()
    {
        if (!Bound) return;
        // Someone else swapped the sprite (a new variant picked while we were
        // already active): start over from that drawing.
        if (Current != lastShown) Restart();
        Step(Time.unscaledDeltaTime);
    }

    // Test hook / preview rig: advance the flipbook by `seconds` of unscaled time, a tick at a time.
    public void Advance(float seconds)
    {
        Bind();
        if (!Bound) return;
        if (Current != lastShown) Restart();
        while (seconds > 0f) { float d = Mathf.Min(seconds, Tick * .5f); Step(d); seconds -= d; }
    }

    void Step(float dt)
    {
        if (frames == null) return;
        if (step < 2)
        {
            clock += dt;
            if (clock < Tick) return;
            clock = 0f;
            step++;
            Show(step == 1 ? frames[Stretch] : rest);
            return;
        }

        if (shine < 0)
        {
            shineClock += dt;
            if (shineClock < ShineEvery) return;
            shineClock = 0f;
            shine = 0;
            Show(frames[ShineFirst]);
            return;
        }
        shineClock += dt;
        if (shineClock < Tick) return;
        shineClock = 0f;
        shine++;
        if (shine >= ShineCount) { shine = -1; Show(rest); }
        else Show(frames[ShineFirst + shine]);
    }

    void Show(Sprite s)
    {
        if (s != null && Bound) Current = s;
        if (Bound) lastShown = Current;
    }
}
