using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The cold open's end is not a cut (docs/tutorial.md, "The hand-off"): the ship leaves the cold open through the
// game's own gateway and arrives in the first real run through it, the way every run in Space begins (PortalArrival).
// What would jump if gameS1 simply loaded, and what carries each across:
//
//   the load hitch        gameS1 is preloaded while the cold open plays (ColdOpen.BeginPreload, activation held), so
//                         the hand-off only activates it; the one frame that runs its Awake / Start shows the cold
//                         open's last frame (a screenshot over everything), never a blank or half-built screen
//   the view              the cold open zooms the home camera out to the run's field of view during the bars' drop,
//                         so the sky, the ship and the gateway are already at the run's scale
//   the sky               the run flies the same Space sky (variant and orientation: TakeSky), and each tile layer
//                         starts from the scroll the cold open's had reached (ApplyTiles), at the same speed
//   the gateway           the visible transition. The cold open's side (ColdOpen's exit, the Exit* curves here): the
//                         vortex opens at the ship and the ship dives into it. The run's side: the run's own portal
//                         arrival (WorldEntry, although the run is pinned to Space: EntryDue) stands where the cold
//                         open's gateway stood, already open (TakeArrival), and the ship flies out of it onto the
//                         pilot's finger. One gateway, the scene change inside it; no READY / GO and no second SPACE
//                         banner (movePlayer.SkipCountdown, WorldManager). It plays through on real time (RealTime),
//                         finger or not, as the cold open's side did: only then is the lift the pause again
//   the HUD and rails     they fade in under the screenshot as it dissolves (FadeSeconds); the five pips fly from
//                         where they landed onto the HUD's own pause counter
//   the finger            a finger (or mouse button) that is down at the hand-off is still down in the run: the load
//                         clears Unity's input state, so the hold is carried over it (TouchInput.CarryHold), and the
//                         ship comes out onto the held finger (or its start); once the arrival is through, a lift is
//                         the pause, as ever
//   the music             the cold open has no song of its own: the home music plays on under it and falls away as
//                         the ship dives (ColdOpen), and the run's song rises (WorldMusic's own swap rise,
//                         TakeMusicRise) instead of starting at full
//
// The plan is plain data set by ColdOpen at its last frame and taken piece by piece by the run as it starts; this
// object (DontDestroyOnLoad) only carries the screenshot and the pips across and deletes itself after the fade.
public class ColdOpenHandOff : MonoBehaviour
{
    public const string RunScene = "gameS1";
    public const string PauseCounterName = "PauseCounter";
    public const float FadeSeconds = .55f;        // the screenshot dissolving into the live run
    public const float SettleFrames = 2;          // frames of the run drawn under the cover before it starts to fade
    public const float PipSeconds = .5f;          // the pips' flight onto the pause counter
    // The cold open's side of the gateway: it opens at the ship (the arrival's own opening), the ship dives in, and
    // the run is asked for with the vortex standing open and empty.
    public const float ExitSeconds = 1.1f, ExitDiveFrom = .4f, ExitDiveTo = 1f;
    public const float MaxWaitSeconds = 10f;      // the run never arrived: let go
    public const int SortingOrder = 30000;

    public struct Plan
    {
        public bool valid;
        public bool hasShip;
        public Vector2 shipViewport;      // where the cold open's ship was, 0..1 of the view: the gateway stands there
        public bool portalOpen;           // the ship left through the gateway, which is standing open (not on SKIP)
        public bool sky;
        public int skyVariant;
        public bool skyHalfTurn;
        public string[] tileLayers;       // the backdrop's tile layers, and how far each had scrolled
        public double[] tileTravel;
        public float speed;               // the run speed (moveBackGround.speed) the cold open flew at
        public Vector2[] pipViewport;     // the landed pips
        public Vector2 pipSizeViewport;   // one pip's two bars together
    }

    public static Plan Pending;
    static bool skyDue, tilesDue, countdownDue, musicDue, entryDue;

    // The cold open's last frame: everything the run should pick up.
    public static void Set(Plan plan)
    {
        Pending = plan;
        Pending.valid = true;
        skyDue = plan.sky;
        tilesDue = plan.sky && plan.tileLayers != null && plan.tileTravel != null;
        countdownDue = true;
        musicDue = true;
        entryDue = true;
    }

    public static void Clear()
    {
        Pending = new Plan();
        skyDue = tilesDue = countdownDue = musicDue = entryDue = false;
    }

    public static bool Active { get { return Pending.valid; } }
    // WorldManager.Start: this run begins with the portal arrival although it is pinned to Space (a pin is otherwise a
    // replay, which has no entry).
    public static bool EntryDue { get { return entryDue; } }

    // SpaceSkySelection.BeginRun: fly the sky the cold open flew.
    public static bool TakeSky(out int variant, out bool halfTurn)
    {
        variant = Pending.skyVariant; halfTurn = Pending.skyHalfTurn;
        if (!skyDue) return false;
        skyDue = false;
        return true;
    }

    // WorldBackdrop.Show: each tile layer carries on from the cold open's scroll. Returns how many layers matched.
    public static int ApplyTiles(BackdropSet set)
    {
        if (!tilesDue || set == null || set.Spec == null || set.Spec.world != "Space") return 0;
        tilesDue = false;
        int matched = 0;
        foreach (var tile in set.Tiles)
        {
            int i = System.Array.IndexOf(Pending.tileLayers, tile.layer.name);
            if (i < 0 || i >= Pending.tileTravel.Length) continue;
            tile.travel = Pending.tileTravel[i];
            matched++;
        }
        return matched;
    }

    // movePlayer.Start: no READY / GO on a run that is already being flown.
    public static bool TakeSkipCountdown()
    {
        if (!countdownDue) return false;
        countdownDue = false;
        return true;
    }

    // WorldMusic's first song of the run rises (its swap's own curve) instead of starting at full.
    public static bool TakeMusicRise()
    {
        if (!musicDue) return false;
        musicDue = false;
        return true;
    }

    // Where the run's ship goes: the same place in the view (pure).
    public static Vector3 ShipWorld(Vector2 viewport, Camera cam, float z)
    {
        if (cam == null) return new Vector3(0f, 0f, z);
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        Vector3 c = cam.transform.position;
        return new Vector3(c.x + (viewport.x - .5f) * 2f * hw, c.y + (viewport.y - .5f) * 2f * hh, z);
    }

    // The gateway on the cold open's side, `t` seconds after it began to open: the arrival's own opening, held open.
    // It ends exactly as the run's arrival starts (ArrivalHeadStart), so the two are one gateway.
    public static float ArrivalHeadStart { get { return PortalArrivalTimeline.EmergeFrom; } }
    public static float ExitPortalScale(float t) { return PortalArrivalTimeline.PortalScale(Mathf.Clamp(t, 0f, ArrivalHeadStart)); }
    public static float ExitPortalAlpha(float t) { return PortalArrivalTimeline.PortalAlpha(Mathf.Clamp(t, 0f, ArrivalHeadStart)); }
    // The ship diving in: full size, down to the size the arrival brings it out at, then gone (0).
    public static float ExitShipScale(float t)
    {
        if (t >= ExitDiveTo) return 0f;
        return Mathf.Lerp(1f, PortalArrivalTimeline.ShipFromScale, PortalArrivalTimeline.Ramp(t, ExitDiveFrom, ExitDiveTo));
    }

    // WorldEntry.Begin: the run's portal arrival opens where the cold open's gateway stood, already open when the ship
    // went through it there (after SKIP it opens from nothing, at the ship's place). True once, when it was placed.
    public static bool TakeArrival(PortalArrival arrival, Camera cam)
    {
        if (!entryDue) return false;
        entryDue = false;
        if (arrival == null || cam == null || !Pending.hasShip) return false;
        arrival.OpenAt(ShipWorld(Pending.shipViewport, cam, arrival.Centre.z), Pending.portalOpen ? ArrivalHeadStart : 0f);
        arrival.RealTime = true;   // (the cold open's gateway, played through: no finger needed)
        return true;
    }

    // The cover's alpha `t` seconds into the fade, and pip i's flight (0 where it landed .. 1 on the counter).
    public static float CoverAlpha(float t) { float k = Mathf.Clamp01(t / FadeSeconds); return 1f - k * k * (3f - 2f * k); }
    public static float PipK(float t) { return IntroSim.Ease.Bezier(.4f, 0f, .2f, 1f, Mathf.Clamp01(t / PipSeconds)); }
    public static float PipAlpha(float t) { return 1f - Mathf.Clamp01((t - PipSeconds * .7f) / (PipSeconds * .5f)); }

    // ------------------------------------------------------------------ the live cover

    public static ColdOpenHandOff Live { get; private set; }
    public static System.Func<string> ActiveScene = () => SceneManager.GetActiveScene().name;

    public bool Arrived { get { return arrived; } }
    public float FadeTime { get { return fadeTime; } }
    public RawImage Cover { get { return cover; } }

    Texture2D frame;
    RawImage cover;
    readonly Image[] pips = new Image[ColdOpenSim.Pips * 2];
    readonly Vector2[] pipFrom = new Vector2[ColdOpenSim.Pips];
    Vector2 pipTo, pipSize;
    bool arrived, hasCounter;
    int settle;
    float waited, fadeTime;

    // The cold open's last frame, held over everything until the run is up. `frame` may be null (no capture): the run
    // is then simply faded in from the plan.
    public static ColdOpenHandOff Begin(Texture2D frame)
    {
        if (Live != null) Live.Finish();
        var go = new GameObject("~ColdOpenHandOff", typeof(RectTransform), typeof(Canvas)) { layer = 5 };
        if (Application.isPlaying) DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var h = go.AddComponent<ColdOpenHandOff>();
        h.frame = frame;
        h.Build(canvas);
        Live = h;
        return h;
    }

    void Build(Canvas canvas)
    {
        var coverGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)) { layer = 5 };
        coverGo.transform.SetParent(canvas.transform, false);
        cover = coverGo.GetComponent<RawImage>();
        cover.texture = frame;
        cover.raycastTarget = false;
        cover.enabled = frame != null;
        var rt = cover.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

        var plan = Pending;
        float w = ScreenInfo.Width, h = ScreenInfo.Height;
        pipSize = new Vector2(plan.pipSizeViewport.x * w, plan.pipSizeViewport.y * h);
        int n = plan.pipViewport != null ? Mathf.Min(ColdOpenSim.Pips, plan.pipViewport.Length) : 0;
        for (int i = 0; i < ColdOpenSim.Pips; i++)
        {
            if (i < n) pipFrom[i] = new Vector2(plan.pipViewport[i].x * w, plan.pipViewport[i].y * h);
            for (int b = 0; b < 2; b++)
            {
                var go = new GameObject("Pip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)) { layer = 5 };
                go.transform.SetParent(canvas.transform, false);
                var img = go.GetComponent<Image>();
                img.color = ColdOpen.Red;
                img.raycastTarget = false;
                img.enabled = i < n;
                var prt = img.rectTransform;
                prt.anchorMin = prt.anchorMax = Vector2.zero;
                prt.pivot = new Vector2(.5f, .5f);
                pips[i * 2 + b] = img;
            }
        }
        pipTo = n > 0 ? pipFrom[0] : Vector2.zero;
        Apply(0f);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (!arrived)
        {
            waited += dt;
            if (ActiveScene() == RunScene) Arrive();
            else if (waited >= MaxWaitSeconds) { TouchInput.EndCarry(); Finish(); }   // (no run to carry the hold into)
            return;
        }
        if (settle < SettleFrames) { settle++; return; }
        fadeTime += dt;
        Apply(fadeTime);
        if (fadeTime >= Mathf.Max(FadeSeconds, PipSeconds * 1.2f)) Finish();
    }

    // The run's scene is up (its portal arrival is already playing under the cover: WorldEntry): the pips learn where
    // the pause counter is.
    public void Arrive()
    {
        if (arrived) return;
        arrived = true;
        var counter = SceneUtil.FindAny(PauseCounterName);
        var crt = counter != null ? counter.transform as RectTransform : null;
        if (crt != null)
        {
            var canvas = crt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            pipTo = RectTransformUtility.WorldToScreenPoint(cam, crt.TransformPoint(crt.rect.center));
            hasCounter = true;
        }
    }

    public void Apply(float t)
    {
        if (cover != null && cover.enabled) cover.color = new Color(1f, 1f, 1f, CoverAlpha(t));
        float k = hasCounter ? PipK(t) : 0f, a = arrived ? PipAlpha(t) : 1f;
        for (int i = 0; i < ColdOpenSim.Pips; i++)
        {
            // they close up as they converge on the counter
            Vector2 to = pipTo + new Vector2((i - 2) * pipSize.x * .6f, 0f);
            Vector2 at = Vector2.LerpUnclamped(pipFrom[i], to, k);
            for (int b = 0; b < 2; b++)
            {
                var img = pips[i * 2 + b];
                if (img == null || !img.enabled) continue;
                img.rectTransform.anchoredPosition = at + new Vector2((b == 0 ? -.3f : .3f) * pipSize.x, 0f);
                img.rectTransform.sizeDelta = new Vector2(pipSize.x * .36f, pipSize.y);
                img.color = new Color(ColdOpen.Red.r, ColdOpen.Red.g, ColdOpen.Red.b, a);
            }
        }
    }

    public void Finish()
    {
        if (Live == this) Live = null;
        Clear();
        if (frame != null) { if (Application.isPlaying) Destroy(frame); else DestroyImmediate(frame); frame = null; }
        if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
    }

    void OnDestroy() { if (Live == this) Live = null; }
}
