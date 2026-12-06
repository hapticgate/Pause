using UnityEngine;
using UnityEngine.UI;

// The LIMIT BREAK purchase, felt: a hammer smash on the dock card every time a step is bought (SpaceDock.BuyLimit).
//
//   1 ANTICIPATION  the previewed chip and the card's ship pull back, the ship trembles harder and harder, an electric ring
//                   implodes onto it, the Storm arc crackle builds (and a light haptic tick).
//   2 IMPACT        HIT-STOP: everything holds on the impact pose for a few frames under a white flash (the flash fades
//                   through the break's electric blue), the heavy gate smash + a louder crackle + the shield's release
//                   whoosh, a firm haptic. Then the camera rattles (a short decaying shake: the dock AND the card, which is a
//                   world-space canvas), shockwave rings and a spark burst blow out from the ship.
//   3 PAYOFF        the purchase lands on screen as the freeze ends (SpaceDock's impact handler: badge, chip price, dust
//                   read-out, the berth's pulse): the header badge (hearts or drones) slams in from big with an overshoot
//                   and settles, the chip punches; once it has settled the berth's LimitBreakPulse is kicked.
//                   Over the card's ship, from the impact: the PixelLab ELECTRIC BURST (LimitBreakFxArt.Burst: bolts blow out
//                   under a white flash) and the CONFETTI (LimitBreakFxArt.Confetti), both at BurstFps / ConfettiFps, whole-number
//                   scales so they stay crisp; the thunder (LimitBreakSmashAudio.Cue.Thunder, a PixelLab clip) lands on every tier.
//
// Three sizes (Choose): STEP (every later buy: a smaller smash so it stays satisfying, not tiring), FIRST (the ship's first
// step, the "breaking the limit" moment: the biggest; the LIMIT row CRACKS: crack lines on the freeze frame, then shards fly
// off it with the gate crack sound and a second haptic thump) and FINALE (the step that maxes a ladder, the 10th heart / the
// last drone: three rings, a double haptic). A first step that also maxes a ladder plays the finale and
// still cracks the row.
//
// Settings: OPTIONS > EFFECTS off (SoundSettings.SfxGain 0) plays no sound; OPTIONS > VIBRATION off (Haptics' own gate) no
// haptics; reduce motion (CalmSource: HitFeedback.Enabled, the game's screen-effects / reduced-motion hook) drops the shake,
// the hit-stop, the tremble, the pull-back and the flying debris (the confetti too) and softens the flash: the rings, the
// electric burst (dimmed) and the badge punch stay so the purchase still reads. Input is held (a full-screen raycast blocker + SpaceDock's guards) only from the tap to the
// end of the hit-stop: BlockSeconds, at most .34 s (InputBudget .6). The rest plays under live input.
//
// Everything is built once (Build); a smash only moves, scales and tints pooled images and the camera: no allocation per
// frame. Unscaled time; Step(dt) is public so tests drive it without a frame loop.
public sealed class LimitBreakSmash : MonoBehaviour
{
    public enum Tier { Step = 0, First = 1, Finale = 2 }

    // ---- timings, per tier (Step, First, Finale), seconds ----
    public static readonly float[] Windup = { .16f, .24f, .22f };        // anticipation
    public static readonly float[] HitStop = { .05f, .10f, .08f };       // the freeze (3 / 6 / 5 frames at 60 fps)
    public static readonly float[] ShakeSeconds = { .26f, .42f, .36f };
    public static readonly float[] ShakeAmp = { .022f, .045f, .036f };   // x the camera's orthographic half-height
    public const float ShakeHz = 31f;
    public static readonly float[] FlashAlpha = { .42f, .85f, .7f };
    public static readonly float[] FlashSeconds = { .16f, .32f, .26f };  // fade after the freeze
    public static readonly int[] Rings = { 1, 2, 3 };
    public const float RingGap = .07f;
    public static readonly float[] RingSeconds = { .32f, .46f, .40f };
    public static readonly float[] RingReach = { 130f, 280f, 220f };     // final diameter, card units (the card is 300 wide)
    public static readonly int[] Sparks = { 8, 16, 12 };
    public static readonly float[] SparkReach = { 48f, 95f, 78f };
    public const float SparkSeconds = .3f;
    public const int Shards = 12;                                        // FIRST only
    public const float ShardSeconds = .5f;
    public const int Cracks = 5;
    public static readonly float[] SlamSeconds = { .26f, .34f, .34f };
    public static readonly float[] SlamFrom = { 1.6f, 2.2f, 2f };        // the badge lands from this scale
    public const float InputBudget = .6f;
    public const float CalmFlash = .35f;                                 // reduce motion: flash x this
    // the PixelLab sheets over the ship (LimitBreakFxArt), played faster than authored so the smash stays short
    public const float BurstFps = 20f, ConfettiFps = 20f;
    public static readonly int[] BurstScale = { 2, 3, 3 };               // x the sheet's 96 px cell, card units
    public static readonly int[] ConfettiScale = { 2, 2, 2 };            // x the sheet's 128 px cell
    public const float CalmBurst = .6f;                                  // reduce motion: the burst's alpha
    public static float BurstSeconds { get { return LimitBreakFxArt.Burst.Count / BurstFps; } }
    public static float ConfettiSeconds { get { return LimitBreakFxArt.Confetti.Count / ConfettiFps; } }

    // Reduce motion (shake, hit-stop, debris off). The game's screen-effects / reduced-motion hook is HitFeedback.Enabled.
    public static System.Func<bool> CalmSource = () => !HitFeedback.Enabled;

    // ---- pure rules ----

    public static Tier Choose(bool firstBreak, bool ladderMaxed)
    {
        return ladderMaxed ? Tier.Finale : firstBreak ? Tier.First : Tier.Step;
    }

    public static float HitStopFor(Tier tier, bool calm) { return calm ? 0f : HitStop[(int)tier]; }

    // Input is held from the tap to the end of the freeze, never longer.
    public static float BlockSeconds(Tier tier, bool calm) { return Windup[(int)tier] + HitStopFor(tier, calm); }

    // Seconds from the tap to the last image going out.
    public static float TotalSeconds(Tier tier, bool calm, bool shatter)
    {
        int i = (int)tier;
        float tail = Mathf.Max(calm ? 0f : ShakeSeconds[i], FlashSeconds[i], RingSeconds[i] + RingGap * (Rings[i] - 1),
                               SlamSeconds[i], calm ? 0f : SparkSeconds, shatter && !calm ? ShardSeconds : 0f,
                               BurstSeconds, calm ? 0f : ConfettiSeconds);
        return BlockSeconds(tier, calm) + tail;
    }

    // The camera shake's strength 1 -> 0 over its time after the freeze (quadratic: a hard hit, a quick settle).
    public static float ShakeEnvelope(Tier tier, float u)
    {
        float s = ShakeSeconds[(int)tier];
        if (u < 0f || u >= s) return 0f;
        float k = 1f - u / s;
        return k * k;
    }

    // The landing badge's scale at u (0..1 of SlamSeconds): from big, crash under 1, overshoot, settle.
    public static float SlamScale(Tier tier, float u)
    {
        float from = SlamFrom[(int)tier];
        if (u <= 0f) return from;
        if (u >= 1f) return 1f;
        if (u < .3f) { float k = u / .3f; return Mathf.Lerp(from, .82f, k * k); }
        if (u < .6f) return Mathf.Lerp(.82f, 1.14f, DockTween.OutCubic((u - .3f) / .3f));
        return Mathf.Lerp(1.14f, 1f, DockTween.InOutCubic((u - .6f) / .4f));
    }

    // ---- state (tests, previews) ----

    // Developer FEATURE FLAGS: off = a purchase lands at once with no smash (SpaceDock.BuyLimit).
    public static bool Enabled { get { return FeatureFlags.On(FeatureFlags.LimitBreakSmash); } }
    public static System.Action<Tier> Played;     // every smash that starts
    public bool Active { get; private set; }
    public Tier Current { get; private set; }
    public bool Shatter { get; private set; }
    public bool Calm { get; private set; }
    public float Elapsed { get { return t; } }
    public bool BlocksInput { get { return Active && t < BlockSeconds(Current, Calm); } }
    public bool Impacted { get; private set; }
    public bool Settled { get; private set; }
    public bool Frozen { get { return Active && t >= Windup[(int)Current] && t < BlockSeconds(Current, Calm); } }
    public Vector3 ShakeOffset { get { return applied; } }
    public float FlashNow { get { return flash != null && flash.enabled ? flash.color.a : 0f; } }
    public float BadgeScale { get { return badge != null ? badge.localScale.x : 1f; } }
    public int ShardsFlying { get; private set; }
    public int SparksFlying { get; private set; }
    public int RingsShown { get; private set; }
    public int HapticsFired { get; private set; }
    public int CuesFired { get; private set; }
    public int BurstFrames { get; private set; }      // distinct sheet frames shown this smash (the electric burst)
    public int ConfettiFrames { get; private set; }
    public bool BurstLive { get { return burst != null && burst.enabled; } }
    public bool ConfettiLive { get { return confetti != null && confetti.enabled; } }
    public bool FxArtLoaded { get { return LimitBreakFxArt.Burst.Loaded && LimitBreakFxArt.Confetti.Loaded; } }
    public static int Plays { get; private set; }

    System.Action onImpact, onSettle;

    // ---- built once ----
    DockPopup popup;
    Camera cam;
    RectTransform fx;
    Image[] rings, sparks, shards, cracks;
    Vector2[] sparkDir, shardVel;
    float[] shardSpin;
    Canvas overlay;
    Image flash, blocker;
    Image burst, confetti;
    int burstAt = -1, confettiAt = -1;

    // ---- per smash ----
    float t;
    Vector3 applied;
    float phase;
    RectTransform chip, art, badge, row, title;
    Vector2 artBase;
    Vector2 origin, rowCentre;
    float rowWidth;
    int sparkCount;

    static Sprite ringSprite, dotSprite, shardSprite;

    public static LimitBreakSmash Create(Transform parent, DockPopup popup, Camera cam)
    {
        var go = new GameObject("~LimitBreakSmash");
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<LimitBreakSmash>();
        s.Build(popup, cam);
        return s;
    }

    void Build(DockPopup popup, Camera cam)
    {
        this.popup = popup;
        this.cam = cam;
        MakeSprites();
        fx = new GameObject("SmashFx", typeof(RectTransform)).GetComponent<RectTransform>();
        fx.SetParent(popup.Root, false);
        fx.anchorMin = fx.anchorMax = fx.pivot = new Vector2(.5f, .5f);
        fx.sizeDelta = Vector2.zero;
        burst = Pool("Burst", 1, null)[0];
        rings = Pool("Ring", 3, ringSprite);
        sparks = Pool("Spark", 16, dotSprite);
        shards = Pool("Shard", Shards, shardSprite);
        cracks = Pool("Crack", Cracks, dotSprite);
        confetti = Pool("Confetti", 1, null)[0];
        LimitBreakFxArt.Warm();   // the sheets cut once, up front
        sparkDir = new Vector2[sparks.Length];
        shardVel = new Vector2[Shards];
        shardSpin = new float[Shards];
        fx.gameObject.SetActive(false);

        // the flash and the input blocker: a screen overlay over everything (the card, the header, BACK)
        var o = new GameObject("~LimitBreakFlash", typeof(RectTransform));
        o.transform.SetParent(transform, false);
        overlay = o.AddComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 500;
        o.AddComponent<GraphicRaycaster>();
        flash = FullScreen(o.transform, "Flash", false);
        blocker = FullScreen(o.transform, "Blocker", true);
        blocker.color = new Color(0f, 0f, 0f, 0f);
        flash.enabled = blocker.enabled = false;
        o.SetActive(false);
    }

    Image[] Pool(string name, int n, Sprite sprite)
    {
        var pool = new Image[n];
        for (int i = 0; i < n; i++)
        {
            var rt = new GameObject(name + i, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(fx, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.enabled = false;
            pool[i] = img;
        }
        return pool;
    }

    static Image FullScreen(Transform parent, string name, bool raycast)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = raycast;
        return img;
    }

    // Crisp procedural pieces (point-filtered, whole texels): a 3-texel ring, a solid dot, a jagged shard.
    static void MakeSprites()
    {
        if (ringSprite != null) return;
        const int R = 48;
        var ring = new Texture2D(R, R, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[R * R];
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(R * .5f, R * .5f));
                byte a = d <= R * .5f && d >= R * .5f - 3f ? (byte)255 : d < R * .5f - 3f && d >= R * .5f - 5f ? (byte)90 : (byte)0;
                px[y * R + x] = new Color32(255, 255, 255, a);
            }
        ring.SetPixels32(px); ring.Apply(false, true);
        ringSprite = Sprite.Create(ring, new Rect(0, 0, R, R), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);

        var dot = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        dot.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        dot.Apply(false, true);
        dotSprite = Sprite.Create(dot, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);

        const int S = 8;
        var shard = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var sp = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                sp[y * S + x] = new Color32(255, 255, 255, (byte)(x <= S - 1 - y / 2 && x >= y / 3 ? 255 : 0));
        shard.SetPixels32(sp); shard.Apply(false, true);
        shardSprite = Sprite.Create(shard, new Rect(0, 0, S, S), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // ---- play ----

    // A step was bought. onImpact runs as the freeze ends (the purchase lands on screen); onSettle once the badge has settled.
    public void Begin(Tier tier, ShipLimitBreak.Kind kind, bool shatter, System.Action impact, System.Action settle)
    {
        if (Active) Finish();
        Current = tier; Shatter = shatter; Calm = CalmSource != null && CalmSource();
        onImpact = impact; onSettle = settle;
        Active = true; Impacted = false; Settled = false;
        t = 0f; ShardsFlying = SparksFlying = RingsShown = HapticsFired = CuesFired = BurstFrames = ConfettiFrames = 0;
        burstAt = confettiAt = -1;
        phase = (Plays * 2.399f) % 6.283f;
        Plays++;
        if (Played != null) Played(tier);

        var c = popup.LimitChipFor(kind);
        chip = c != null ? c.root : null;
        art = popup.PreviewArtRect;
        badge = popup.LimitBadge(kind);
        row = popup.LimitRowRect;
        title = popup.LimitTitleRect;
        artBase = art != null ? art.anchoredPosition : Vector2.zero;
        origin = art != null ? Local(art) : Vector2.zero;
        rowCentre = row != null ? Local(row) : Vector2.zero;
        rowWidth = row != null ? row.rect.width : 200f;

        fx.SetAsLastSibling();
        fx.gameObject.SetActive(true);
        overlay.gameObject.SetActive(true);
        blocker.enabled = true;
        flash.enabled = false;
        int i0 = (int)tier;
        sparkCount = Calm ? 0 : Sparks[i0];
        for (int i = 0; i < sparks.Length; i++)
        {
            float a = (i + .5f) / Mathf.Max(1, sparkCount) * 6.283f + Hash(i, 1) * .5f;
            sparkDir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (.7f + .3f * Hash(i, 2));
        }
        for (int i = 0; i < Shards; i++)
        {
            float side = (i + .5f) / Shards - .5f;
            shardVel[i] = new Vector2(side * 260f + (Hash(i, 3) - .5f) * 80f, 120f + Hash(i, 4) * 160f);
            shardSpin[i] = (Hash(i, 5) - .5f) * 1400f;
        }
        Cue(0f);   // the crackle starts building
        Apply();
    }

    void Update() { if (Active) Step(Time.unscaledDeltaTime); }

    void OnDisable() { if (Active) Finish(); }

    // Ends at once: whatever has not run yet (the impact, the settle) runs now and everything is put back.
    public void Finish()
    {
        if (!Active) return;
        if (!Impacted) { Impacted = true; if (onImpact != null) onImpact(); }
        if (!Settled) { Settled = true; if (onSettle != null) onSettle(); }
        Stop();
    }

    void Stop()
    {
        Active = false;
        if (cam != null) cam.transform.position -= applied;
        applied = Vector3.zero;
        if (chip != null) chip.localScale = Vector3.one;
        if (art != null) { art.localScale = Vector3.one; art.anchoredPosition = artBase; }
        if (badge != null) badge.localScale = Vector3.one;
        if (title != null) title.localScale = Vector3.one;
        Hide(rings); Hide(sparks); Hide(shards); Hide(cracks);
        if (burst != null) burst.enabled = false;
        if (confetti != null) confetti.enabled = false;
        if (fx != null) fx.gameObject.SetActive(false);
        if (flash != null) flash.enabled = false;
        if (blocker != null) blocker.enabled = false;
        if (overlay != null) overlay.gameObject.SetActive(false);
        onImpact = onSettle = null;
    }

    public void Step(float dt)
    {
        if (!Active) return;
        float prev = t;
        t += Mathf.Max(0f, dt);
        int i = (int)Current;
        float w = Windup[i], h = HitStopFor(Current, Calm);
        FireBetween(prev, t, w, h);
        if (t >= w + h && !Impacted)
        {
            if (art != null) art.anchoredPosition = artBase;
            Impacted = true;
            if (onImpact != null) onImpact();
            blocker.enabled = false;
        }
        if (Impacted && !Settled && t >= w + h + SlamSeconds[i])
        {
            Settled = true;
            if (onSettle != null) onSettle();
        }
        if (t >= TotalSeconds(Current, Calm, Shatter)) { Stop(); return; }
        Apply();
    }

    // The sound and haptic beats crossed in (a, b].
    void FireBetween(float a, float b, float w, float h)
    {
        if (Crossed(a, b, w)) Cue(w);
        float after = w + h;
        if (Current == Tier.First && Crossed(a, b, after + .1f)) Hit(Haptics.Pulse.Firm);
        if (Current == Tier.Finale && Crossed(a, b, after + .08f)) Hit(Haptics.Pulse.Medium);
        if (Current == Tier.Finale && Crossed(a, b, after + .18f)) Hit(Haptics.Pulse.Firm);
    }

    static bool Crossed(float a, float b, float at) { return a < at && b >= at; }

    void Cue(float at)
    {
        float pitch = Current == Tier.First ? .9f : Current == Tier.Finale ? .95f : 1.06f;
        if (at <= 0f)
        {
            Sound(LimitBreakSmashAudio.Cue.Arc, .45f, 1f);
            Hit(Haptics.Pulse.Light);
            return;
        }
        // the PixelLab thunder carries the impact; the old layers sit under it (the sum stays under full scale)
        Sound(LimitBreakSmashAudio.Cue.Thunder, Current == Tier.Step ? .7f : .95f, Current == Tier.Step ? 1.08f : 1f);
        Sound(LimitBreakSmashAudio.Cue.Smash, Current == Tier.Step ? .5f : .65f, pitch);
        Sound(LimitBreakSmashAudio.Cue.Arc, .6f, pitch);
        Sound(LimitBreakSmashAudio.Cue.Whoosh, .5f, pitch);
        if (Shatter) Sound(LimitBreakSmashAudio.Cue.Crack, .7f, 1f);
        Hit(Haptics.Pulse.Firm);
    }

    void Sound(LimitBreakSmashAudio.Cue cue, float gain, float pitch) { if (LimitBreakSmashAudio.Play(cue, gain, pitch)) CuesFired++; }
    void Hit(Haptics.Pulse pulse) { HapticsFired++; Haptics.Play(pulse); }

    // Poses every pooled piece and the camera for the current time.
    void Apply()
    {
        int i = (int)Current;
        float w = Windup[i], h = HitStopFor(Current, Calm);
        bool calm = Calm;
        Color electric = ShipLimitBreak.Electric;

        // ---- camera ----
        float u = t - w - h;   // the clock after the freeze (negative before it)
        Vector3 shake = Vector3.zero;
        if (!calm && cam != null && u >= 0f)
        {
            float k = ShakeEnvelope(Current, u) * ShakeAmp[i] * cam.orthographicSize;
            float p = phase + u * ShakeHz * 6.283f;
            shake = new Vector3(Mathf.Sin(p) * k, Mathf.Sin(p * 1.37f + 1.1f) * k * .8f, 0f);
        }
        if (cam != null) cam.transform.position += shake - applied;
        applied = shake;

        // ---- anticipation / the impact pose ----
        if (t < w)
        {
            float k = t / w, kk = k * k;
            if (chip != null) chip.localScale = Vector3.one * (calm ? 1f : 1f - .14f * kk);
            if (art != null)
            {
                art.localScale = Vector3.one * (calm ? 1f : 1f - .12f * kk);
                art.anchoredPosition = artBase + (calm ? Vector2.zero : new Vector2(Mathf.Sin(t * 97f), Mathf.Sin(t * 131f + 2f)) * (2.2f * k));
            }
            // the implosion: a ring collapses onto the ship
            Ring(0, Mathf.Lerp(RingReach[i] * .6f, 40f, DockTween.OutCubic(k)), .25f + .55f * k, electric);
        }
        else if (u < 0f)
        {
            // HIT-STOP: hold the impact frame
            if (chip != null) chip.localScale = Vector3.one * 1.18f;
            if (art != null) { art.localScale = new Vector3(1.3f, 1.18f, 1f); art.anchoredPosition = artBase; }
            Ring(0, 40f, 1f, Color.white);
            for (int r = 1; r < rings.Length; r++) rings[r].enabled = false;
        }
        else
        {
            float settle = Mathf.Clamp01(u / .2f);
            if (chip != null) chip.localScale = Vector3.one * Mathf.Lerp(1.18f, 1f, DockTween.OutBack(settle));
            if (art != null) art.localScale = Vector3.one * Mathf.Lerp(calm ? 1.08f : 1.3f, 1f, DockTween.OutBack(settle));
            int shown = 0;
            for (int r = 0; r < rings.Length; r++)
            {
                float ru = (u - r * RingGap) / RingSeconds[i];
                if (r >= Rings[i] || ru < 0f || ru >= 1f) { rings[r].enabled = false; continue; }
                Ring(r, Mathf.Lerp(40f, RingReach[i] * (1f - .18f * r), DockTween.OutCubic(ru)), (1f - ru) * (1f - ru),
                     Color.Lerp(Color.white, electric, ru * 2f));
                shown++;
            }
            RingsShown = Mathf.Max(RingsShown, shown);
        }

        // ---- flash ----
        float fa = 0f;
        Color fc = Color.white;
        if (u < 0f && t >= w) fa = FlashAlpha[i];
        else if (u >= 0f && u < FlashSeconds[i]) { float f = 1f - u / FlashSeconds[i]; fa = FlashAlpha[i] * f * f; fc = Color.Lerp(electric, Color.white, f); }
        if (calm) fa *= CalmFlash;
        flash.enabled = fa > .001f;
        fc.a = fa; flash.color = fc;

        // ---- sparks (from the freeze on; they fly once it ends) ----
        int flying = 0;
        for (int s = 0; s < sparks.Length; s++)
        {
            var img = sparks[s];
            if (s >= sparkCount || t < w || u >= SparkSeconds) { img.enabled = false; continue; }
            float su = Mathf.Max(0f, u) / SparkSeconds;
            float d = 18f + SparkReach[i] * DockTween.OutCubic(su);
            Vector2 dir = sparkDir[s];
            var rt = img.rectTransform;
            rt.anchoredPosition = origin + dir * d;
            rt.sizeDelta = new Vector2(Mathf.Lerp(14f, 3f, su), 2f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            Color sc = s % 3 == 0 ? Color.white : electric; sc.a = 1f - su;
            img.color = sc; img.enabled = true;
            flying++;
        }
        SparksFlying = Mathf.Max(SparksFlying, flying);

        // ---- the LIMIT row cracks (the freeze frame), then shatters ----
        bool shatter = Shatter && !calm && row != null;
        for (int c = 0; c < cracks.Length; c++)
        {
            var img = cracks[c];
            if (!shatter || t < w || u >= .22f) { img.enabled = false; continue; }
            var rt = img.rectTransform;
            float x = (c + .5f) / cracks.Length - .5f;
            rt.anchoredPosition = rowCentre + new Vector2(x * rowWidth * .9f, (Hash(c, 6) - .5f) * DockPopup.LimitRowH * .28f);
            rt.sizeDelta = new Vector2(18f + 10f * Hash(c, 7), 2f);
            rt.localRotation = Quaternion.Euler(0f, 0f, (Hash(c, 8) - .5f) * 150f);
            Color cc = Color.white; cc.a = u < 0f ? 1f : 1f - u / .22f;
            img.color = cc; img.enabled = true;
        }
        if (title != null) title.localScale = Vector3.one * (shatter && t >= w ? Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(Mathf.Max(0f, u) / .25f)) : 1f);
        int shardsOut = 0;
        for (int s = 0; s < shards.Length; s++)
        {
            var img = shards[s];
            if (!shatter || u < 0f || u >= ShardSeconds) { img.enabled = false; continue; }
            var rt = img.rectTransform;
            float x = (s + .5f) / Shards - .5f;
            rt.anchoredPosition = rowCentre + new Vector2(x * rowWidth * .9f, 0f) + shardVel[s] * u + new Vector2(0f, -620f * u * u);
            rt.sizeDelta = Vector2.one * (6f + 4f * Hash(s, 9)) * (DockPopup.LimitChipH / 24f);
            rt.localRotation = Quaternion.Euler(0f, 0f, shardSpin[s] * u);
            Color sc = s % 2 == 0 ? electric : ShipLimitBreak.ElectricCore; sc.a = 1f - DockTween.InCubic(u / ShardSeconds);
            img.color = sc; img.enabled = true;
            shardsOut++;
        }
        ShardsFlying = Mathf.Max(ShardsFlying, shardsOut);

        // ---- the PixelLab electric burst and confetti over the ship (from the impact) ----
        Sheet(burst, LimitBreakFxArt.Burst, u >= 0f ? LimitBreakFxArt.Burst.FrameAt(u, BurstFps, false) : -1, BurstScale[i],
              calm ? CalmBurst : 1f, ref burstAt, true);
        Sheet(confetti, LimitBreakFxArt.Confetti, u >= 0f && !calm ? LimitBreakFxArt.Confetti.FrameAt(u, ConfettiFps, false) : -1,
              ConfettiScale[i], 1f, ref confettiAt, false);

        // ---- payoff: the badge slams in ----
        if (badge != null)
        {
            float bs = u < 0f ? 1f : SlamScale(Current, u / SlamSeconds[i]);
            if (calm && u >= 0f) bs = 1f + (bs - 1f) * .3f;
            badge.localScale = Vector3.one * bs;
        }
    }

    // One sheet frame on its pooled image (the sprite swaps only when the frame changes: no allocation).
    void Sheet(Image img, LimitBreakFxArt.Sheet sheet, int frame, int scale, float alpha, ref int shownAt, bool isBurst)
    {
        var frames = sheet.Frames;
        if (img == null || frames == null || frame < 0) { if (img != null) img.enabled = false; return; }
        if (frame != shownAt)
        {
            shownAt = frame;
            img.sprite = frames[frame];
            if (isBurst) BurstFrames++; else ConfettiFrames++;
        }
        var rt = img.rectTransform;
        rt.anchoredPosition = origin;
        rt.sizeDelta = new Vector2(sheet.Cell * scale, sheet.Cell * scale);
        img.color = new Color(1f, 1f, 1f, alpha);
        img.enabled = true;
    }

    void Ring(int r, float diameter, float alpha, Color colour)
    {
        var img = rings[r];
        img.rectTransform.anchoredPosition = origin;
        img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
        colour.a = alpha;
        img.color = colour;
        img.enabled = alpha > .001f;
    }

    static void Hide(Image[] pool) { if (pool == null) return; for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].enabled = false; }

    // A rect's centre in the FX layer's space (the card root's).
    Vector2 Local(RectTransform rt)
    {
        Vector3 world = rt.TransformPoint(rt.rect.center);
        return fx.InverseTransformPoint(world);
    }

    // Deterministic 0..1 noise (no UnityEngine.Random: the same smash every time, testable).
    static float Hash(int i, int salt)
    {
        float v = Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.547f;
        return v - Mathf.Floor(v);
    }
}

// The smash's sound. The impact's THUNDER is the PixelLab clip (Audio/LimitBreak/limit_break_thunder_0: a close crack and a
// rolling rumble, mono 44.1 kHz, peak -1 dBFS); under it the existing layers: the gate smash (the home intro's), the Storm
// world's arc crackle, the shield's release whoosh and, on the FIRST break, the gate crack. CRACKLE (the PixelLab
// limit_break_crackle_0, a short zap and thunder pop) is the in-run pulse's kick (LimitBreakPulse). A few pooled voices on one
// kept host; OPTIONS > EFFECTS off starts nothing (and the effects volume is the listener's, SoundSettings). Edit mode counts only.
public static class LimitBreakSmashAudio
{
    public enum Cue { Arc = 0, Smash = 1, Whoosh = 2, Crack = 3, Thunder = 4, Crackle = 5 }
    public static readonly string[] Paths = { "Audio/Attack/Storm/arc_", "Audio/Gate/gate_smash_", "Audio/Shockwave/shield_release_", "Audio/Gate/gate_crack_",
                                              "Audio/LimitBreak/limit_break_thunder_", "Audio/LimitBreak/limit_break_crackle_" };
    public static readonly int[] Variants = { 3, 2, 3, 2, 1, 1 };
    public const int Voices = 6;

    public static System.Func<bool> MutedSource = () => SoundSettings.SfxGain <= 0f;
    public static readonly int[] Played = new int[6];
    public static int Muted { get; private set; }

    static AudioClip[][] clips;
    static readonly int[] next = new int[6];
    static AudioSource[] voices;
    static int voice;

    public static void Reset() { for (int i = 0; i < Played.Length; i++) Played[i] = 0; Muted = 0; }

    // True when the cue started (or would have, in edit mode).
    public static bool Play(Cue cue, float gain, float pitch)
    {
        if (MutedSource != null && MutedSource()) { Muted++; return false; }
        int c = (int)cue;
        Played[c]++;
        if (!Application.isPlaying) return true;
        try
        {
            if (clips == null)
            {
                clips = new AudioClip[Paths.Length][];
                for (int i = 0; i < Paths.Length; i++)
                {
                    clips[i] = new AudioClip[Variants[i]];
                    for (int v = 0; v < Variants[i]; v++) clips[i][v] = Resources.Load<AudioClip>(Paths[i] + v);
                }
            }
            if (voices == null) voices = AudioSourceFactory.Pool("~LimitBreakSmashVoices", Voices);
            var clip = clips[c][next[c]];
            next[c] = (next[c] + 1) % clips[c].Length;
            if (clip == null) return true;
            var src = voices[voice];
            voice = (voice + 1) % voices.Length;
            src.Stop();
            src.pitch = pitch;
            src.volume = gain;
            src.clip = clip;
            src.Play();
        }
        catch (System.Exception e) { Debug.Log("[LimitBreakSmashAudio] failed: " + e.Message); }
        return true;
    }
}
