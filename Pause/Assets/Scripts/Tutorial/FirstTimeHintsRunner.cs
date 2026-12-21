using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// FIRST FLIGHT, live (FirstTimeHints is the table and the save bits; docs/tutorial.md).
//
// One of these rides along in a real run (gameS1) until every hint has been seen, then deletes itself; an install that
// has seen them all never builds it. It WATCHES the run (the elites' and rail mines' lists, the pause count, hearts lost,
// BOSS INCOMING's beat, the atlas log's discovery event, and 5x a second the pickups and enemies on screen), so nothing in
// the run knows it exists apart from three questions it asks: is the world held (moveBackGround), is this press free
// (score, movePlayer, PauseSlam), is this press on a chip (movePlayer).
//
// THE CHIP is the AtlasLogToast strip (same plate, type and width), one line, in the top band under the HUD; it moves to the
// bottom strip whenever the finger is high. It hides after FirstTimeHints.DwellSeconds; a tap puts it out at once and is
// nothing else: the world holds, no pause is spent, the ship stays put.
//
// ONE AT A TIME: a chip never replaces another before it has been read (only an urgent one may, and the one it cut off
// comes back after it); the next queued chip waits FirstTimeHints.GapSeconds; no chip shows while something else owns the
// screen (Covered: a world banner or danger card, BOSS INCOMING's banner, a boss entrance, the run's entry, a planetfall
// or a lift-off). An urgent hint that comes up then stays unseen and fires again next time; the others wait in the queue.
//
// THE SELF-PAUSE: for a hint that has one, if the world is running it freezes by itself for FirstTimeHints.SelfPauseSeconds,
// a ring marks the thing, and a blink (lift, press elsewhere) ends it early. It is free (no pause is spent), at most
// FirstTimeHints.SelfPauseCap a run.
//
// READING TIME: a chip's 3 s (and a queued chip's wait) count only while the game is running; a pause or self-pause holds
// it at full strength. Only its fade-in and the self-pause itself run on real time.
//
// TIME STOPPED: a chip shown while time is stopped for it (a self-pause, or the Blink hint) wears the PAUSED family's look
// (PausedStyleFor): a "TIME STOPPED" tab in PausedLabel's lettering, PauseGlow bars in the icon slot with
// PausedOverlayAnim's pop-in and glint, a red halo and accent, and PausedLabel's squash/stretch pop-in. The line itself
// keeps the chip's readable type. Same words, place, timing and tap as every other chip.
//
// Unscaled time throughout otherwise; nothing allocated per frame except the 5 Hz scan while a hint it feeds is still unseen.
[DefaultExecutionOrder(-500)]
public class FirstTimeHintsRunner : MonoBehaviour
{
    public const string RunScene = "gameS1";
    public const string ObjectName = "~FirstTimeHints";
    public const float ScanEvery = .2f;
    public const float BlinkRangeShare = 230f / 844f;    // of the view's height: how close the first enemy gets
    public const float BlinkLaneUnits = 1.8f;            // ... and how near the ship's column
    // BOSS INCOMING's chip: after its banner (Covered holds it until the banner is gone). The atlas log chip: after the NEW
    // ATLAS LOG ENTRY toast it explains has been read (AtlasLogToast's in, hold and out), so the two never ask to be read at once.
    public const float BossDelay = .9f, AtlasLogDelay = AtlasLogToast.InDuration + AtlasLogToast.HoldDuration + AtlasLogToast.OutDuration;
    public const int QueueMax = 3;
    public const float Requeue = 1.5f;                   // a chip cut off sooner than this by an urgent one comes back
    public const float HighFingerShare = .46f;           // a finger above this share of the screen: the chip goes down
    public const float InDuration = .2f, OutDuration = .25f;
    public const float RingUnits = 1.15f;
    public const float TapReach = 22f;                   // extra reach of the chip's tap, canvas units (56 + 2 x 22 >= 96)
    public const float BottomLift = TapReach - AtlasLogToast.BottomMargin + 2f;   // the bottom strip, lifted so the tap reach clears the home indicator
    public const int ChipType = 20;                      // the line's largest size, canvas units
    // The PAUSED look: the glow bars' slot (the drawing carries a wide margin, so its slot is bigger than
    // the drawn bars' 32-unit one, ending short of the line), and how far PausedLabel's halo spreads past the chip.
    public const float GlyphX = 2f, GlyphSize = 50f;
    public static readonly Vector2 HaloPad = new Vector2(40f, 30f);

    // Seams (tests): the clock, whether the world is running right now, whether a scripted moment owns it.
    public System.Func<float> Now = () => Time.unscaledTime;
    public System.Func<bool> WorldRunning = () => TouchInput.IsPressed || score.pauseCounter <= 0;
    // The game is paused (the finger is up with pauses left, or time is frozen for any other reason): the chip waits.
    public System.Func<bool> Paused = () => Time.timeScale <= 0f;
    public System.Func<bool> Scripted = () =>
        BossEncounter.ScriptedEntrance || WorldEntry.Active || Planetfall.HoldsShip || Liftoff.HoldsShip || PortalArrival.HoldsShip || OrbitSling.HoldsShip;
    // Something else owns the screen: a banner or danger card (WorldBanner), BOSS INCOMING's banner. No chip shows then.
    public System.Func<bool> Covered = DefaultCovered;

    public static bool DefaultCovered()
    {
        if (WorldBanner.Showing) return true;
        var hud = BossWarningHud.Live;
        return hud != null && hud.BannerVisible;
    }

    // No chip may show now: the screen is someone else's.
    public bool Blocked { get { return Scripted() || Covered(); } }

    struct Pending
    {
        public HintId id;
        public float due;
        public Sprite icon;
        public Transform target;
        public bool again;      // shown once already, cut off: show it again whatever its save bit says
    }

    readonly List<Pending> queue = new List<Pending>(QueueMax + 1);
    readonly bool[] seen = new bool[FirstTimeHints.Count];
    bool showing, atBottom, chipPress, freePressHeld, fingerWasDown, subscribed;
    HintId shown;
    float shownAt, shownRead, hideAt, goneAt = float.NegativeInfinity, selfPauseUntil = -1f, nextScan;
    float read, lastTick = -1f;     // reading time: seconds of unpaused game (hideAt and the queue's waits are in it)
    bool paused;
    public float ReadClock { get { return read; } }
    public float ChipAlpha { get { return group != null ? group.alpha : 0f; } }
    int selfPausesUsed, lastLife = -1;
    Transform ringTarget;

    Canvas canvas;
    RectTransform box;
    CanvasGroup group;
    Image icon, barA, barB;
    Text line, close;
    // the PAUSED look (time stopped)
    bool pausedStyle;
    Image halo, glyph;
    PausedOverlayAnim glyphAnim;
    Shadow inkShadow;
    Image accent;
    Text tag;
    Texture2D haloTex;
    Sprite haloSprite;
    BossWarningHud warning;
    SpriteRenderer ring;
    Texture2D ringTex;
    Sprite ringSprite;

    public bool Showing { get { return showing; } }
    public HintId Shown { get { return shown; } }
    public string ShownLine { get { return line != null ? line.text : null; } }
    public bool AtBottom { get { return atBottom; } }
    public int SelfPausesUsed { get { return selfPausesUsed; } }
    public int Queued { get { return queue.Count; } }
    public RectTransform Box { get { return box; } }
    public Canvas Ui { get { return canvas; } }
    public Text Line { get { return line; } }
    public Text CloseMark { get { return close; } }
    // The chip now up wears the PAUSED look (time is stopped for it), its glyph and halo (tests, the preview rig).
    public bool PausedStyle { get { return showing && pausedStyle; } }
    public Image Glyph { get { return glyph; } }
    public PausedOverlayAnim GlyphAnim { get { return glyphAnim; } }
    public Image Halo { get { return halo; } }
    public Image Accent { get { return accent; } }
    public Text Tag { get { return tag; } }

    // The tab over a time-stopped chip, in the PAUSED wordmark's lettering.
    public const string TagCaption = "TIME STOPPED";
    public const int TagType = 18;   // canvas units (AtlasLogUi.TextUnits is the floor)
    // The emphasis of a time-stopped line: the PAUSED logo's red, lifted toward white so it reads on the chip's plate
    // over the brightest backdrops (over 5:1 on the chip's ink, where the logo's own red is under 4.5:1).
    public static readonly Color Emphasis = Color.Lerp(PausedLabel.FillTop, Color.white, .35f);

    // Which chips wear the PAUSED look: one shown while a self-pause holds the world, and the Blink hint, whose line
    // is about time stopping (pure).
    public static bool PausedStyleFor(HintId id, bool held) { return held || id == HintId.Blink; }
    public SpriteRenderer Ring { get { return ring; } }
    public bool SelfPausing { get { return selfPauseUntil >= 0f && Now() < selfPauseUntil; } }
    // Reading time the chip now up has been read for, and the reading time it is owed in all (tests).
    public float ShownFor { get { return showing ? read - shownRead : 0f; } }
    public float ShownDwell { get { return showing ? hideAt - shownRead : 0f; } }

    // ---- what the run asks --------------------------------------------------------------------------------------

    public bool HoldsWorld { get { return SelfPausing || PressOnChip; } }
    public bool FreePress { get { return SelfPausing || freePressHeld || PressOnChip; } }

    // True from the frame a press lands on the chip until it lifts. Whatever the script order: if this runner has
    // not seen the press yet this frame, the question is answered from the live finger.
    public bool PressOnChip
    {
        get
        {
            if (chipPress) return true;
            return showing && !fingerWasDown && TouchInput.IsPressed && ChipContains(TouchInput.Position);
        }
    }

    // ---- life ----------------------------------------------------------------------------------------------------

    public static FirstTimeHintsRunner Begin()
    {
        if (FirstTimeHints.Runner != null) return FirstTimeHints.Runner;
        var go = new GameObject(ObjectName) { layer = 2 };
        return go.AddComponent<FirstTimeHintsRunner>();
    }

    void Awake()
    {
        FirstTimeHints.Runner = this;
        // (a hint that is not for this pilot counts as seen: FirstTimeHints.Applies)
        for (int i = 0; i < seen.Length; i++)
            seen[i] = FirstTimeHints.Seen(FirstTimeHints.Table[i].id) || !FirstTimeHints.Applies(FirstTimeHints.Table[i].id);
        BuildUi();
    }

    void OnEnable() { Subscribe(true); }
    void OnDisable() { Subscribe(false); }

    void Subscribe(bool on)
    {
        if (on == subscribed) return;
        subscribed = on;
        if (on) { BossWarning.Beat += OnBossBeat; AtlasLog.Discovered += OnDiscovered; }
        else { BossWarning.Beat -= OnBossBeat; AtlasLog.Discovered -= OnDiscovered; }
    }

    void OnDestroy()
    {
        Subscribe(false);
        if (FirstTimeHints.Runner == this) FirstTimeHints.Runner = null;
        BackdropAtlas.Kill(ringSprite); BackdropAtlas.Kill(ringTex);
        BackdropAtlas.Kill(haloSprite); BackdropAtlas.Kill(haloTex);
        if (canvas != null) BackdropAtlas.Kill(canvas.gameObject);
        if (ring != null) BackdropAtlas.Kill(ring.gameObject);
    }

    void OnBossBeat(BossWarningBeat beat) { if (beat == BossWarningBeat.Announce && LiveRun()) Fire(HintId.BossWarning, null, null, BossDelay); }
    void OnDiscovered(AtlasLogEntry entry) { if (entry != null && LiveRun()) Fire(HintId.AtlasLog, null, null, AtlasLogDelay); }

    // A real run, under way: not the run's entry, not a death, not the kill cam.
    public static bool LiveRun()
    {
        return score.paysRealDust && score.RunHasStarted && !WorldEntry.Active && !buttonClicks.playerDied && !KillCam.Playing;
    }

    void Update()
    {
        if (buttonClicks.playerDied || KillCam.Playing)
        {
            // the run is over: nothing holds the world, nothing is on screen, nothing waits
            Clear();
            return;
        }
        float now = Now();
        if (LiveRun()) Poll(now);
        Tick(now, TouchInput.IsPressed, TouchInput.Position);
        if (!showing && queue.Count == 0 && !SelfPausing && AllSeenLocal()) Destroy(gameObject);   // seen them all: done for good
    }

    bool AllSeenLocal()
    {
        for (int i = 0; i < seen.Length; i++) if (!seen[i]) return false;
        return true;
    }

    bool IsSeen(HintId id) { return seen[IndexOf(id)]; }

    static int IndexOf(HintId id)
    {
        for (int i = 0; i < FirstTimeHints.Table.Length; i++) if (FirstTimeHints.Table[i].id == id) return i;
        return 0;
    }

    // Tests and the screen-fit rig: this runner's own copy of a save bit.
    public void SeenForTests(HintId id, bool value) { seen[IndexOf(id)] = value; }

    public void Clear()
    {
        queue.Clear();
        goneAt = float.NegativeInfinity;
        selfPauseUntil = -1f;
        chipPress = freePressHeld = false;
        ringTarget = null;
        if (showing) Hide();
        if (ring != null && ring.enabled) ring.enabled = false;
    }

    // ---- watching the run ----------------------------------------------------------------------------------------

    void Poll(float now)
    {
        int pauses = score.pauseCounter;
        if (pauses <= 0) { if (!IsSeen(HintId.OutOfPauses)) Fire(HintId.OutOfPauses); }
        else if (pauses <= 2 && !IsSeen(HintId.PauseLimit)) Fire(HintId.PauseLimit);

        int life = collisionDetection.lifeCounter;
        if (lastLife >= 0 && life > lastLife && !IsSeen(HintId.FirstHit)) Fire(HintId.FirstHit);
        lastLife = life;

        if (!IsSeen(HintId.Elite))
        {
            var elites = EliteShip.Live;
            for (int i = 0; i < elites.Count; i++)
            {
                var e = elites[i];
                if (e == null || (e.State != EliteState.Follow && e.State != EliteState.Attack)) continue;
                Fire(HintId.Elite, null, e.transform);
                break;
            }
        }
        WatchUltimate();
        var cam = CameraFit.Main;
        WatchMines(cam);

        if (now < nextScan) return;
        nextScan = now + ScanEvery;
        if (cam == null) return;
        bool dust = !IsSeen(HintId.StarDust), shield = !IsSeen(HintId.Shield), shot = !IsSeen(HintId.ShotAtom);
        if (dust || shield || shot)
        {
            foreach (var go in GameObject.FindGameObjectsWithTag("pickUp"))
            {
                if (go == null || !go.activeInHierarchy || !InView(cam, go.transform.position)) continue;
                PickupKind kind;
                ShotAtomPickup shotCoin;
                if (shot && go.TryGetComponent(out shotCoin)) { shot = false; Fire(HintId.ShotAtom, SpriteOf(go)); continue; }
                if (!PickupArt.TryKindOf(go, out kind)) continue;
                if (dust && (kind == PickupKind.Dust || kind == PickupKind.DustSmall || kind == PickupKind.DustMedium)) { dust = false; Fire(HintId.StarDust, SpriteOf(go)); }
                else if (shield && kind == PickupKind.Shield) { shield = false; Fire(HintId.Shield, SpriteOf(go)); }
                else if (shot && PickupArt.IsShot(kind)) { shot = false; Fire(HintId.ShotAtom, SpriteOf(go)); }
            }
        }
        if (!IsSeen(HintId.Blink))
        {
            var ship = ShipSpawn.Live;
            if (ship != null)
            {
                Vector3 at = ship.transform.position;
                float range = cam.orthographicSize * 2f * BlinkRangeShare;
                Transform nearest = null;
                float best = float.MaxValue;
                foreach (var go in GameObject.FindGameObjectsWithTag("Enimey"))
                {
                    if (go == null || !go.activeInHierarchy) continue;
                    Vector3 p = go.transform.position;
                    float dy = p.y - at.y;
                    if (dy <= 0f || dy > range || Mathf.Abs(p.x - at.x) > BlinkLaneUnits || !InView(cam, p)) continue;
                    if (dy < best) { best = dy; nearest = go.transform; }
                }
                if (nearest != null) Fire(HintId.Blink, null, nearest);
            }
        }
    }

    // The pull-back ultimate (1.3.0). PULL BACK: every charge that is banked asks PullBackHint whether "PULL BACK TO
    // FIRE" is due (the first one, then with backoff), and every pull that fires is counted toward "they have it".
    // AUTO, an existing pilot: the first ultimate that goes off by itself brings the offer chip, once.
    int lastBanks = -1, lastPullsFired = -1, lastUltimates = -1;

    public void WatchUltimate()
    {
        var power = ShipPowerController.Instance;
        if (power == null) { lastBanks = lastPullsFired = lastUltimates = -1; return; }
        if (!IsSeen(HintId.PullBack) && power.Manual)
        {
            if (lastPullsFired >= 0) for (int n = lastPullsFired; n < power.PullsFired; n++) PullBackHint.OnPullFired();
            if (lastBanks >= 0 && power.BanksEarned > lastBanks)
            {
                if (PullBackHint.Done) seen[IndexOf(HintId.PullBack)] = true;
                else if (PullBackHint.OnCharged()) Fire(HintId.PullBack);
            }
        }
        if (!IsSeen(HintId.PullBackOffer) && !power.Manual && lastUltimates >= 0 && power.UltimatesFired > lastUltimates)
            Fire(HintId.PullBackOffer);
        lastBanks = power.BanksEarned;
        lastPullsFired = power.PullsFired;
        lastUltimates = power.UltimatesFired;
    }

    // The rail mine hint: the first frame a mine's warning line is drawn on screen, still a warning (every frame, so the
    // freeze lands on the line's first drawn frame). True when it fired.
    public bool WatchMines(Camera cam)
    {
        if (IsSeen(HintId.MineLaser)) return false;
        var mines = RailMineLasers.All;
        for (int i = 0; i < mines.Count; i++)
        {
            var l = mines[i];
            if (!MineWarningShown(l) || (cam != null && !LineInView(cam, l.From, l.To))) continue;
            return Fire(HintId.MineLaser);
        }
        return false;
    }

    // A rail mine's warning, ready to freeze on (pure): the aim line is drawn and stays drawn past the frame the freeze
    // takes hold (MineSightMargin), and at least MineAimShare of the warning is still to come, so after the freeze the
    // pilot still has that long to get off the line before the beam burns. The world (and the windup with it) is frozen
    // for the whole self-pause: the beam can never fire inside it.
    public const float MineSightMargin = .05f, MineAimShare = .5f;

    public static bool MineWarningShown(RailMineLaser l)
    {
        return l != null && l.State == RailMineLaser.Phase.Aim && l.SightShown && l.SightOnLeft >= MineSightMargin &&
               l.AimLeft >= RailMineLaser.AimSeconds * MineAimShare;
    }

    // Both ends of a line across the lane are on screen (the far end lies on the rail's face, at the view's edge).
    public static bool LineInView(Camera cam, Vector3 a, Vector3 b)
    {
        Vector3 u = cam.WorldToViewportPoint(a), v = cam.WorldToViewportPoint(b);
        return u.y > .05f && u.y < .97f && v.y > .05f && v.y < .97f && u.x > 0f && u.x < 1f && v.x > -.01f && v.x < 1.01f;
    }

    static bool InView(Camera cam, Vector3 world)
    {
        Vector3 v = cam.WorldToViewportPoint(world);
        return v.x > .02f && v.x < .98f && v.y > .05f && v.y < .97f;
    }

    static Sprite SpriteOf(GameObject go)
    {
        var sr = go.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }

    // ---- hints -----------------------------------------------------------------------------------------------------

    // The thing a hint is about has just shown up. False when the hint was seen already (or cannot be taken now).
    public bool Fire(HintId id, Sprite iconSprite = null, Transform target = null, float delay = 0f)
    {
        if (IsSeen(id)) return false;
        if (showing && shown == id) return false;
        for (int i = 0; i < queue.Count; i++) if (queue[i].id == id) return false;
        var def = FirstTimeHints.Def(id);
        var p = new Pending { id = id, due = read + Mathf.Max(0f, delay), icon = iconSprite, target = target };
        bool urgent = def.selfPause > 0f;
        if (urgent && delay <= 0f)
        {
            // Something to read before reacting -- but never over a moment that owns the screen: then it is not taken
            // (still unseen, it fires again the next time its moment comes).
            if (Blocked) return false;
            // It takes the chip now. A chip it cuts off before it was read comes back after it.
            if (showing && FirstTimeHints.Def(shown).selfPause <= 0f &&
                (Now() - shownAt < Requeue || read - shownRead < FirstTimeHints.ReadSeconds(shown)))
                queue.Insert(0, new Pending { id = shown, due = read, again = true });
            Show(p);
            return true;
        }
        if (!showing && delay <= 0f && !Blocked && Now() >= goneAt + FirstTimeHints.GapSeconds) { Show(p); return true; }
        if (queue.Count >= QueueMax) return false;   // a flood of firsts: it stays unseen and fires another time
        queue.Add(p);
        return true;
    }

    void Show(Pending p)
    {
        var def = FirstTimeHints.Def(p.id);
        float now = Now();
        showing = true;
        shown = p.id;
        shownAt = now;
        shownRead = read;
        hideAt = read + FirstTimeHints.DwellSeconds(p.id);
        if (FirstTimeHints.Repeats(p.id))
        {
            // shown again on a later charge, until PullBackHint has had enough (it sets the save bit then)
            PullBackHint.Shown();
            seen[IndexOf(p.id)] = PullBackHint.Done;
        }
        else
        {
            seen[IndexOf(p.id)] = true;
            FirstTimeHints.MarkSeen(p.id);
            if (p.id == HintId.PullBackOffer) UltimateSettings.OfferShown();
        }

        // The free freeze: only when the world is actually running, never over a scripted moment, a few a run.
        ringTarget = null;
        bool held = !p.again && FirstTimeHints.MaySelfPause(selfPausesUsed, def.selfPause) && WorldRunning() && !Scripted();
        if (held)
        {
            selfPausesUsed++;
            selfPauseUntil = now + def.selfPause;
            if (def.ring) ringTarget = p.target;
            ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch);
            Haptics.Play(Haptics.Pulse.Light);
        }

        // time stopped for this chip: the PAUSED look
        pausedStyle = PausedStyleFor(p.id, held);
        Restyle(pausedStyle);
        // emphasis is information (TagPalette); time stopped, it is the PAUSED red (lifted so it reads)
        line.text = FirstTimeHints.Rich(def.line, pausedStyle ? Emphasis : TagPalette.Info);
        // the pause bars also mark a chip that is holding the world: time has stopped, and this is why
        bool bars = def.icon == HintIcon.PauseBars || held;
        bool thing = !bars && def.icon == HintIcon.Thing && p.icon != null;
        // time stopped: the in-run PAUSED icon's own drawing in place of the drawn bars, a variant rolled for this chip,
        // popping in and glinting as the icon does (off and on again, so its pop starts over)
        Sprite glow = bars && pausedStyle ? PausedOverlayAnim.PickGlow() : null;
        bool glyphOn = glow != null;
        glyph.gameObject.SetActive(false);
        if (glyphOn) glyph.sprite = glow;
        barA.enabled = barB.enabled = bars && !glyphOn;
        icon.enabled = thing;
        if (thing) icon.sprite = p.icon;
        LayoutLine(bars || thing);
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
        if (glyphOn) glyph.gameObject.SetActive(true);
        IntroAudio.PlayTick();
        ApplyChip(now);
    }

    void Hide()
    {
        showing = false;
        goneAt = Now();
        if (group != null) group.alpha = 0f;
        if (canvas != null && queue.Count == 0) canvas.gameObject.SetActive(false);
    }

    // A tap on the chip (or anything else that wants it gone).
    public void Dismiss()
    {
        if (!showing) return;
        Hide();
        goneAt = float.NegativeInfinity;   // (put out by the pilot: read, and no need for air before the next)
    }

    // One frame: the finger, the self-pause, the chip's life and place.
    public void Tick(float now, bool pressed, Vector2 screen)
    {
        // reading time only runs while the game does
        float dt = lastTick >= 0f ? Mathf.Max(0f, now - lastTick) : 0f;
        lastTick = now;
        paused = Paused();
        bool blocked = Blocked;
        if (!paused) read += dt;
        else if (showing && read > hideAt) hideAt = read;   // paused mid fade-out: back to full, the fade starts over on resume
        // something else took the screen while a chip is up: the chip's reading time waits for it (the queue's waits run on)
        if (showing && blocked && !paused && read <= hideAt) hideAt += dt;

        bool began = pressed && !fingerWasDown;
        if (began)
        {
            if (showing && ChipContains(screen)) { chipPress = true; Dismiss(); }
            else if (selfPauseUntil >= 0f && now < selfPauseUntil)
            {
                // the blink that ends the free freeze early; this press stays free until it lifts
                selfPauseUntil = -1f;
                freePressHeld = true;
            }
        }
        if (!pressed) { chipPress = false; freePressHeld = false; }
        fingerWasDown = pressed;

        if (selfPauseUntil >= 0f && now >= selfPauseUntil) selfPauseUntil = -1f;
        if (selfPauseUntil < 0f) ringTarget = null;

        if (showing && !paused && read >= hideAt + OutDuration) Hide();
        if (!showing && queue.Count > 0 && !blocked && Now() >= goneAt + FirstTimeHints.GapSeconds)
        {
            for (int i = 0; i < queue.Count; i++)
            {
                if (queue[i].due > read) continue;
                var p = queue[i];
                queue.RemoveAt(i);
                if (p.again || !IsSeen(p.id)) Show(p);
                break;
            }
        }

        // The chip leaves the top band while the finger is high (and stays where it was once the finger lifts).
        if (pressed) atBottom = ScreenInfo.Height > 0 && screen.y > ScreenInfo.Height * (1f - HighFingerShare);
        if (showing) ApplyChip(now);
        ApplyRing(now);
    }

    // ---- the chip ----------------------------------------------------------------------------------------------------

    void BuildUi()
    {
        canvas = AtlasLogUi.NewOverlayCanvas("~FirstTimeHint", 645, false, AtlasLogUi.TapUnits, AtlasLogUi.TextUnits);
        canvas.transform.SetParent(transform, false);
        Font font = AtlasLogUi.FindFont();

        var go = new GameObject("Chip", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas.transform, false);
        box = (RectTransform)go.transform;
        box.anchorMin = box.anchorMax = new Vector2(.5f, 1f);
        box.pivot = new Vector2(.5f, 1f);
        box.sizeDelta = new Vector2(AtlasLogToast.Width, AtlasLogToast.Height);
        group = go.GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        // PausedLabel's soft red halo, under the plate: on only while time is stopped for the chip (the PAUSED look).
        haloTex = PausedLabel.BuildHaloTexture();
        haloSprite = Sprite.Create(haloTex, new Rect(0, 0, haloTex.width, haloTex.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        haloSprite.hideFlags = HideFlags.HideAndDontSave;
        halo = AtlasLogUi.NewImage("Halo", box, haloSprite, PausedLabel.Halo);
        halo.raycastTarget = false;
        AtlasLogUi.Stretch(halo.rectTransform);
        halo.rectTransform.offsetMin = new Vector2(-HaloPad.x, -HaloPad.y);
        halo.rectTransform.offsetMax = HaloPad;
        halo.enabled = false;

        // AtlasLogToast's own plate, drawn the same way.
        var bg = AtlasLogUi.NewImage("Background", box, AtlasLogUi.AtlasLogSprite("cx_toast"), new Color(1f, 1f, 1f, AtlasLogToast.PlateAlpha), true);
        bg.pixelsPerUnitMultiplier = 1.5f;
        bg.raycastTarget = false;
        AtlasLogUi.Stretch(bg.rectTransform);

        icon = AtlasLogUi.NewImage("Icon", box, null, Color.white);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Left(icon.rectTransform, 12f, 32f, 32f);
        // the pause bars, drawn: two red bars in the icon's slot
        barA = AtlasLogUi.NewImage("BarA", box, null, HomeIntro.SeamRed); barA.raycastTarget = false;
        barB = AtlasLogUi.NewImage("BarB", box, null, HomeIntro.SeamRed); barB.raycastTarget = false;
        Left(barA.rectTransform, 19f, 7f, 26f);
        Left(barB.rectTransform, 30f, 7f, 26f);
        // ... or, while time is stopped, the PAUSED icon's red-glow bars with its pop and glint (PausedOverlayAnim)
        glyph = AtlasLogUi.NewImage("PausedGlyph", box, null, Color.white);
        glyph.preserveAspect = true;
        glyph.raycastTarget = false;
        Left(glyph.rectTransform, GlyphX, GlyphSize, GlyphSize);
        glyph.gameObject.SetActive(false);
        glyphAnim = glyph.gameObject.AddComponent<PausedOverlayAnim>();

        line = AtlasLogUi.NewText("Line", box, font, "", ChipType, AtlasLogUi.Title, TextAnchor.MiddleLeft, true);
        line.supportRichText = true;
        line.color = Color.white;
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        line.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(line, AtlasLogToast.MinType, ChipType);
        line.raycastTarget = false;
        AtlasLogUi.AddOutline(line.gameObject, AtlasLogUi.Ink, 1.5f);
        // time stopped: a solid ink drop shadow under the outline as well, for the busiest backdrops behind the plate
        inkShadow = line.gameObject.AddComponent<Shadow>();
        inkShadow.effectColor = AtlasLogUi.Ink;
        inkShadow.effectDistance = new Vector2(1.5f, -2f);

        // time stopped: a red accent along the chip's foot (PausedLabel's red, its halo's glow around it) ...
        accent = AtlasLogUi.NewImage("PausedAccent", box, null, PausedLabel.FillTop);
        accent.raycastTarget = false;
        var art = accent.rectTransform;
        art.anchorMin = new Vector2(0f, 0f); art.anchorMax = new Vector2(1f, 0f);
        art.pivot = new Vector2(.5f, 0f);
        art.offsetMin = new Vector2(10f, 0f); art.offsetMax = new Vector2(-10f, 2f);
        // ... and the "TIME STOPPED" tab sitting on its top edge, in the PAUSED wordmark's lettering
        tag = AtlasLogUi.NewText("PausedTag", box, WorldBanner.OrbitronOrBuiltin(), TagCaption, TagType, Color.white, TextAnchor.LowerLeft);
        tag.supportRichText = false;
        tag.raycastTarget = false;
        tag.horizontalOverflow = HorizontalWrapMode.Overflow;
        tag.verticalOverflow = VerticalWrapMode.Overflow;
        PausedLabelGradient tagFill; Outline tagContour; Shadow tagShadow;
        PausedLabel.Letter(tag, TagType, out tagFill, out tagContour, out tagShadow);
        var trt = tag.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 0f);
        trt.anchoredPosition = new Vector2(54f, -3f);
        trt.sizeDelta = new Vector2(220f, TagType * 1.3f);
        Restyle(false);

        close = AtlasLogUi.NewText("Close", box, font, "X", AtlasLogToast.MinType, AkiraPalette.Muted, TextAnchor.MiddleCenter);
        close.resizeTextForBestFit = false;
        close.raycastTarget = false;
        var crt = close.rectTransform;
        crt.anchorMin = crt.anchorMax = new Vector2(1f, .5f);
        crt.pivot = new Vector2(1f, .5f);
        crt.anchoredPosition = new Vector2(-10f, 0f);
        crt.sizeDelta = new Vector2(22f, 28f);

        LayoutLine(true);
        canvas.gameObject.SetActive(false);

        const int n = 64;
        ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + .5f) / n - .5f, fy = (y + .5f) / n - .5f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(ColdOpen.RingAlpha(Mathf.Sqrt(fx * fx + fy * fy) * 2f) * 255f));
            }
        ringTex.SetPixels32(px); ringTex.Apply(false, true);
        ringSprite = Sprite.Create(ringTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        ringSprite.hideFlags = HideFlags.HideAndDontSave;
        var ringGo = new GameObject("~FirstTimeHintRing") { layer = 2 };
        ringGo.transform.SetParent(transform, false);
        ring = ringGo.AddComponent<SpriteRenderer>();
        ring.sprite = ringSprite;
        ring.sortingOrder = 900;
        ring.enabled = false;
    }

    // The PAUSED look on (time stopped) or off. The line keeps the chip's own type either way.
    void Restyle(bool paused)
    {
        inkShadow.enabled = paused;
        halo.enabled = accent.enabled = paused;
        tag.gameObject.SetActive(paused);
        if (!paused && glyph.gameObject.activeSelf) glyph.gameObject.SetActive(false);
    }

    static void Left(RectTransform rt, float x, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, .5f);
        rt.pivot = new Vector2(0f, .5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(w, h);
    }

    void LayoutLine(bool hasIcon)
    {
        var rt = line.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(.5f, .5f);
        rt.offsetMin = new Vector2(hasIcon ? 54f : 16f, 4f);
        rt.offsetMax = new Vector2(-38f, -4f);
    }

    void ApplyChip(float now)
    {
        float t = now - shownAt;
        float a = t < InDuration ? AtlasLogUi.EaseOutCubic(t / InDuration) : paused || read <= hideAt ? 1f : 1f - Mathf.Clamp01((read - hideAt) / OutDuration);
        group.alpha = a * AtlasLogToast.PeakAlpha;
        // time stopped: the whole chip pops in on the PAUSED caption's own squash and stretch ticks
        Vector2 pose = pausedStyle ? PausedLabel.PopPose(PausedLabel.PopStepAt(t)) : Vector2.one;
        box.localScale = new Vector3(pose.x, pose.y, 1f);
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);
        float ease = AtlasLogUi.EaseOutCubic(Mathf.Clamp01(t / InDuration));
        float width = Mathf.Min(AtlasLogToast.Width, Mathf.Max(0f, ScreenInfo.SafeArea.width / sf - 2f * AtlasLogToast.SideMargin));
        if (atBottom)
        {
            // AtlasLogToast's own bottom strip; over it when a NEW ATLAS LOG ENTRY is sitting there.
            Rect r = AtlasLogToast.StripUnits(ScreenInfo.Size, ScreenInfo.SafeArea, sf, AdManager.BannerReserveUnits(sf));
            var toast = AtlasLogToast.Current;
            float lift = toast != null && toast.Showing && toast.AtBottom ? AtlasLogToast.Height + 8f : 0f;
            SetAnchor(0f);
            box.sizeDelta = new Vector2(r.width, AtlasLogToast.Height);
            // (a little higher than the toast's own strip: the chip's tap reach stays inside the safe area too)
            box.anchoredPosition = new Vector2(r.center.x, r.yMin + BottomLift + lift - (1f - ease) * AtlasLogToast.Rise);
            return;
        }
        // The top band, under the HUD and under whatever warning is hanging there (AtlasLogToast's own rule).
        if (warning == null) warning = BossWarningHud.Live != null ? BossWarningHud.Live : FindFirstObjectByType<BossWarningHud>();
        bool warn = warning != null;
        var portal = PortalPressureHud.Instance;
        float safeTop = (ScreenInfo.Height - ScreenInfo.SafeArea.yMax) / sf;
        float top = AtlasLogToast.TopOffset(safeTop, ScreenInfo.Height, sf,
            warn && warning.BannerVisible ? warning.CurrentLayout.banner : default(Rect),
            warn && warning.ChipVisible ? warning.CurrentLayout.chip : default(Rect),
            portal != null && portal.Showing ? portal.ChipRect : default(Rect));
        SetAnchor(1f);
        box.sizeDelta = new Vector2(width, AtlasLogToast.Height);
        box.anchoredPosition = new Vector2(0f, -AtlasLogToast.UnderCard(top, ScreenInfo.Height, sf, WorldBanner.ScreenRect) + (1f - ease) * 24f);
    }

    void SetAnchor(float y)
    {
        if (box.anchorMin.y == y) return;
        box.anchorMin = box.anchorMax = new Vector2(.5f, y);
        box.pivot = new Vector2(.5f, y);
    }

    // The chip's rect on screen (pixels), with its extra tap reach.
    public bool ChipContains(Vector2 screen)
    {
        if (!showing || box == null) return false;
        // (a screen-space overlay's rects are laid out in screen pixels: the point is already in their world)
        Vector2 p = box.InverseTransformPoint(new Vector3(screen.x, screen.y, box.position.z));
        Rect r = box.rect;
        r.yMin -= TapReach; r.yMax += TapReach; r.xMin -= TapReach; r.xMax += TapReach;
        return r.Contains(p);
    }

    void ApplyRing(float now)
    {
        bool on = ringTarget != null && selfPauseUntil >= 0f;
        if (ring.enabled != on) ring.enabled = on;
        if (!on) return;
        float phase = Mathf.Repeat(now, 1f);
        Vector3 at = ringTarget.position;
        ring.transform.position = new Vector3(at.x, at.y, 0f);
        float k = RingUnits * (1f + .25f * phase);
        ring.transform.localScale = new Vector3(k, k, 1f);
        ring.color = new Color(1f, 1f, 1f, 1f - .6f * phase);
    }
}

// Rides along in every real run until the last hint has been seen.
public static class FirstTimeHintsBootstrap
{
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != FirstTimeHintsRunner.RunScene || !Application.isPlaying) return;
        if (FirstTimeHints.AllSeen) return;
        FirstTimeHintsRunner.Begin();
    }
}
