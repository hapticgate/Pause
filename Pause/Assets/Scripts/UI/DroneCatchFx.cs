using UnityEngine;
using UnityEngine.UI;

// THE CATCH MOMENT (user, 2026-12-13): a drone upgrade is caught and the pilot SEES where it went. It replaced the old 340x72 upgrade
// card under the score board (ScoreHud's atom card is gone; the two would have doubled up).
//
//   1 FLY   The upgrade's own art (the atom's coin, the core, the boss's drone) leaves the pickup and flies INTO the drone that got it:
//           FlySeconds, easing in (it speeds up as it homes), on a slight curve (Bulge), shrinking from FlyerUnits to FlyerEndShare of it,
//           chasing the drone as it moves. RAPID (every drone's) sends one coin to each active drone.
//   2 FLASH It lands: that drone's notch arc swells and whitens (DroneUpgradeMarks.Flash), on top of the drone's own white flicker
//           (FloatieBattery.NotifyUpgrade, started at the catch).
//   3 LABEL A short line floats over that drone, its effect in plain words (DroneUpgradeView.AtomLabel / CoreLabel / JoinLabel):
//              DRONE 2 · TWIN 3→4 (+1 BULLET)
//           the drone in BONE, the upgrade in its own colour (the atom's, the mode's), the effect in AMBER, OVERCHARGE in the limit
//           break's electric. It pops in (PopSeconds), rises RiseUnits, holds and fades over the last FadeSeconds of LabelSeconds, and
//           follows the drone (a line wider than the screen shrinks to fit). Labels that would overlap stack upward; at most MaxLabels live (the oldest gives way), one per drone (a
//           newer catch on the same drone replaces its line). Catches that went to no drone (maxed: dust) float over the ship.
//
// The world clock: it holds while the world is frozen (a pause), like the score popups. Screen-space overlay canvas, sort SortOrder
// (under the drone strip); every graphic ignores raycasts (CanvasGroup blocksRaycasts off), so the pilot can press anywhere to pause.
public sealed class DroneCatchFx : MonoBehaviour
{
    public const string HostName = "~DroneCatchFx";
    public const int SortOrder = 87;
    public const float FlySeconds = .32f;
    public const float Bulge = .18f;              // the curve's sideways reach, x the flight's length
    public const float FlyerUnits = 30f, FlyerEndShare = .45f;
    public const float LabelSeconds = 1.6f, PopSeconds = .1f, FadeSeconds = .35f;
    public const float LabelFontUnits = 15f, RiseUnits = 14f, LiftUnits = 8f;
    public const int MaxFlyers = DroneSquad.Capacity + 2, MaxLabels = 4;
    public static readonly Color EffectColour = AkiraPalette.Amber;

    sealed class Flyer
    {
        public Image image;
        public int drone;
        public Vector3 from;
        public float age;
        public bool live;
    }

    sealed class Label
    {
        public Text text;
        public int drone;            // -1: over the ship
        public Vector3 from;         // where it was caught (no ship: the label floats there)
        public float age;            // < 0 while its upgrade is still flying
        public bool live;
        public string plain;
        public int serial;
        public Vector2 at;           // screen px, its bottom centre (after stacking)
    }

    readonly Flyer[] flyers = new Flyer[MaxFlyers];
    readonly Label[] labels = new Label[MaxLabels];
    Canvas canvas;
    CanvasGroup group;
    Font font;
    int serial;

    public static DroneCatchFx Current { get; private set; }
    public static int Landed { get; private set; }   // flights that reached their drone (tests)

    public static DroneCatchFx Ensure()
    {
        if (Current != null) return Current;
        var host = GameObject.Find(HostName);
        Current = host != null ? host.GetComponent<DroneCatchFx>() : null;
        if (Current == null) Current = new GameObject(HostName).AddComponent<DroneCatchFx>();
        return Current;
    }

    void OnEnable() { Current = this; }
    void OnDisable() { if (Current == this) Current = null; }

    // ---- what a catch shows ----

    // A shot atom was caught at `from` (world). `got` is ShotAtoms.Collect's result.
    public static void Atom(ShotAtoms.Catch got, Vector3 from)
    {
        var fx = Ensure();
        if (got.maxed) { fx.Show(null, -1, from, DroneUpgradeView.MaxedLabel(got.atom), ShotAtoms.Colour(got.atom)); return; }
        Sprite art = DroneUpgradeMarks.BadgeSprite(got.atom);
        string text = DroneUpgradeView.AtomLabel(got.drone, got.atom, got.beforeLevel, got.level, got.activated);
        if (got.drone >= 0) fx.Show(art, got.drone, from, text, ShotAtoms.Colour(got.atom));
        else
        {
            // RAPID: a coin into every active drone, the line over the ship
            fx.Show(null, -1, from, text, ShotAtoms.Colour(got.atom));
            for (int slot = 0; slot < DroneSquad.Slots; slot++) if (DroneSquad.IsActive(slot)) fx.Fly(art, slot, from);
        }
        if (got.overcharged)
        {
            // the LIMIT BREAK bonus level: its own flight and line, in the electric
            string bonus = DroneUpgradeView.AtomLabel(got.bonusDrone, got.atom, got.bonusBefore, got.bonusLevel, got.bonusActivated, true);
            if (got.bonusDrone >= 0) fx.Show(art, got.bonusDrone, from, bonus, ShipLimitBreak.Electric);
            else fx.Show(null, -1, from, bonus, ShipLimitBreak.Electric);
        }
    }

    // A drone core was caught (DroneSquad.CollectCore's result).
    public static void Core(DroneSquad.CoreCatch got, Vector3 from)
    {
        var fx = Ensure();
        string text = DroneUpgradeView.CoreLabel(got);
        if (got.maxed || got.slot < 0) fx.Show(null, -1, from, text, DroneSquad.Colour(got.mode));
        else fx.Show(DronePickupArt.For(got.mode), got.slot, from, text, DroneSquad.Colour(got.mode));
    }

    // A boss's drone joined in `slot` (-1: the squad was full: dust).
    public static void Join(int slot, Vector3 from)
    {
        var fx = Ensure();
        string text = DroneUpgradeView.JoinLabel(slot, DroneSquad.Mode(slot));
        if (slot < 0) fx.Show(null, -1, from, text, Color.yellow);
        else fx.Show(DronePickupArt.Reward, slot, from, text, Color.yellow);
    }

    // The upgrade flies from `from` into drone `drone` (none when `art` is null or `drone` < 0), and `plain` floats over it.
    public void Show(Sprite art, int drone, Vector3 from, string plain, Color accent)
    {
        if (canvas == null) Build();
        bool flies = art != null && drone >= 0;
        if (flies) Fly(art, drone, from);
        var l = TakeLabel(drone);
        l.drone = drone; l.from = from; l.plain = plain; l.live = true; l.serial = ++serial;
        l.age = flies ? -FlySeconds : 0f;
        l.text.text = Rich(plain, accent);
        l.text.fontSize = Mathf.Max(8, Mathf.RoundToInt(LabelFontUnits * Scale()));
        // a long line (a woken drone's OVERCHARGE) shrinks to the safe width rather than run off the screen
        float room = ScreenInfo.SafeArea.width * .94f, wide = l.text.preferredWidth;
        if (wide > room && wide > 0f) l.text.fontSize = Mathf.Max(8, Mathf.FloorToInt(l.text.fontSize * room / wide));
        l.text.gameObject.SetActive(false);
        Step(0f);
    }

    void Fly(Sprite art, int drone, Vector3 from)
    {
        if (canvas == null) Build();
        Flyer f = null;
        foreach (var x in flyers) if (!x.live) { f = x; break; }
        if (f == null) { f = flyers[0]; foreach (var x in flyers) if (x.age > f.age) f = x; Land(f); }
        f.image.sprite = art; f.drone = drone; f.from = from; f.age = 0f; f.live = true;
        f.image.gameObject.SetActive(true);
    }

    Label TakeLabel(int drone)
    {
        // one line per drone (a newer catch replaces it), else a free one, else the oldest gives way
        if (drone >= 0) foreach (var l in labels) if (l.live && l.drone == drone) return l;
        foreach (var l in labels) if (!l.live) return l;
        Label oldest = labels[0];
        foreach (var l in labels) if (l.serial < oldest.serial) oldest = l;
        return oldest;
    }

    // "DRONE 2 · TWIN 3→4 (+1 BULLET)" coloured: the drone BONE, the upgrade `accent`, the effect AMBER, OVERCHARGE electric.
    public static string Rich(string plain, Color accent)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        string tail = "";
        string over = DroneUpgradeView.Dot + ShipLimitBreak.OverchargeTag;
        if (plain.EndsWith(over, System.StringComparison.Ordinal)) { plain = plain.Substring(0, plain.Length - over.Length); tail = Paint(over, ShipLimitBreak.Electric); }
        int dot = plain.IndexOf(DroneUpgradeView.Dot, System.StringComparison.Ordinal);
        string who = dot >= 0 ? plain.Substring(0, dot + DroneUpgradeView.Dot.Length) : "";
        string rest = dot >= 0 ? plain.Substring(dot + DroneUpgradeView.Dot.Length) : plain;
        int paren = rest.IndexOf(" (", System.StringComparison.Ordinal);
        string what = paren >= 0 ? rest.Substring(0, paren) : rest;
        string effect = paren >= 0 ? rest.Substring(paren) : "";
        return Paint(who, AkiraPalette.Bone) + Paint(what, Brighten(accent)) + (effect.Length > 0 ? Paint(effect, EffectColour) : "") + tail;
    }

    static string Paint(string s, Color c) { return s.Length == 0 ? "" : "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + s + "</color>"; }
    static Color Brighten(Color c) { return Color.Lerp(c, Color.white, .15f); }

    // ---- tests ----
    public int LiveLabels { get { int n = 0; foreach (var l in labels) if (l != null && l.live) n++; return n; } }
    public int LiveFlyers { get { int n = 0; foreach (var f in flyers) if (f != null && f.live) n++; return n; } }
    // The newest live label for drone `drone` (-1: the ship's), or null.
    public string LabelFor(int drone)
    {
        Label best = null;
        foreach (var l in labels) if (l != null && l.live && l.drone == drone && (best == null || l.serial > best.serial)) best = l;
        return best != null ? best.plain : null;
    }
    public bool LabelShownFor(int drone)
    {
        foreach (var l in labels) if (l != null && l.live && l.drone == drone && l.text.gameObject.activeSelf) return true;
        return false;
    }
    public Rect LabelRectFor(int drone)
    {
        foreach (var l in labels) if (l != null && l.live && l.drone == drone) return RectOf(l);
        return default(Rect);
    }
    public Canvas Canvas => canvas;
    public void Clear()
    {
        foreach (var f in flyers) if (f != null) { f.live = false; f.image.gameObject.SetActive(false); }
        foreach (var l in labels) if (l != null) { l.live = false; l.text.gameObject.SetActive(false); }
    }
    public static void ResetCounters() { Landed = 0; }

    // ---- build ----

    void Build()
    {
        var holder = new GameObject("DroneCatchCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        holder.transform.SetParent(transform, false);
        canvas = holder.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortOrder;
        canvas.pixelPerfect = true;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;   // 1 unit = 1 px
        scaler.scaleFactor = 1f;
        group = holder.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        font = AtlasLogUi.FindFont();
        for (int i = 0; i < flyers.Length; i++)
        {
            var image = new GameObject("Flyer" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(holder.transform, false);
            image.raycastTarget = false; image.preserveAspect = true;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            image.rectTransform.pivot = new Vector2(.5f, .5f);
            image.gameObject.SetActive(false);
            flyers[i] = new Flyer { image = image };
        }
        for (int i = 0; i < labels.Length; i++)
        {
            var go = new GameObject("Label" + i, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(holder.transform, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.supportRichText = true; t.raycastTarget = false;
            t.alignment = TextAnchor.LowerCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, 0f);
            var o = go.GetComponent<Outline>(); o.effectColor = AkiraPalette.WithAlpha(AkiraPalette.Ink, .95f); o.effectDistance = new Vector2(1.5f, -1.5f);
            go.SetActive(false);
            labels[i] = new Label { text = t, drone = -1 };
        }
    }

    // ---- the clock ----

    void Update()
    {
        if (canvas == null) return;
        if (buttonClicks.playerDied) { Clear(); return; }
        Step(TargetExplosion.WorldScrolling ? Time.unscaledDeltaTime : 0f);
    }

    static float Scale() { return PauseQuickActions.CanvasScaleFor(ScreenInfo.Size); }

    // Where a drone (or, -1, the ship) is on screen, and its drawn half height in px. False when there is nothing to anchor to.
    static bool Anchor(int drone, out Vector2 screen, out float half)
    {
        screen = Vector2.zero; half = 0f;
        var battery = FloatieBattery.Current;
        var cam = Camera.main;
        if (battery == null || cam == null) return false;
        Vector3 at;
        float size;
        if (drone >= 0)
        {
            var sr = battery.DroneRenderer(drone);
            at = sr != null ? sr.bounds.center : battery.BodyAt(drone);
            size = DroneUpgradeMarks.DroneSize(sr) * DroneUpgradeMarks.RingShare;
        }
        else
        {
            var hull = battery.GetComponent<SpriteRenderer>();
            at = hull != null ? hull.bounds.center : battery.transform.position;
            size = hull != null ? hull.bounds.size.y : 1f;
        }
        screen = cam.WorldToScreenPoint(at);
        Vector2 top = cam.WorldToScreenPoint(at + Vector3.up * size * .5f);
        half = Mathf.Abs(top.y - screen.y);
        return true;
    }

    static Vector2 ScreenOf(Vector3 world)
    {
        var cam = Camera.main;
        return cam != null ? (Vector2)cam.WorldToScreenPoint(world) : (Vector2)ScreenInfo.SafeArea.center;
    }

    // One step of `dt` world seconds (public: tests drive it).
    public void Step(float dt)
    {
        if (canvas == null) return;
        dt = Mathf.Max(0f, dt);
        float s = Scale();
        foreach (var f in flyers)
        {
            if (!f.live) continue;
            f.age += dt;
            Vector2 a = ScreenOf(f.from), b;
            float half;
            if (!Anchor(f.drone, out b, out half)) b = a;
            float u = Mathf.Clamp01(f.age / FlySeconds);
            if (u >= 1f) { Land(f); continue; }
            float e = u * u;
            Vector2 d = b - a, side = new Vector2(-d.y, d.x);
            Vector2 p = a + d * e + side * (Bulge * Mathf.Sin(Mathf.PI * u));
            float size = FlyerUnits * s * Mathf.Lerp(1f, FlyerEndShare, e);
            var rt = f.image.rectTransform;
            rt.anchoredPosition = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
            rt.sizeDelta = new Vector2(size, size);
        }

        Rect safe = ScreenInfo.SafeArea;
        foreach (var l in labels)
        {
            if (!l.live) continue;
            l.age += dt;
            if (l.age >= LabelSeconds) { l.live = false; l.text.gameObject.SetActive(false); continue; }
            if (l.age < 0f) { if (l.text.gameObject.activeSelf) l.text.gameObject.SetActive(false); continue; }
            if (!l.text.gameObject.activeSelf) l.text.gameObject.SetActive(true);
            Vector2 at;
            float half;
            if (!Anchor(l.drone, out at, out half)) { at = ScreenOf(l.from); half = 0f; }
            float rise = RiseUnits * s * Mathf.Min(1f, l.age / (LabelSeconds - FadeSeconds));
            l.at = new Vector2(at.x, at.y + half + LiftUnits * s + rise);
            float pop = l.age < PopSeconds ? 1.15f - .15f * (l.age / PopSeconds) : 1f;
            l.text.rectTransform.localScale = new Vector3(pop, pop, 1f);
            var c = l.text.color;
            c.a = l.age > LabelSeconds - FadeSeconds ? Mathf.Clamp01((LabelSeconds - l.age) / FadeSeconds) : 1f;
            l.text.color = c;
        }
        // overlapping lines stack upward (older ones keep their place), then everything stays on screen
        for (int pass = 0; pass < MaxLabels; pass++)
            foreach (var l in labels)
            {
                if (!l.live || l.age < 0f) continue;
                foreach (var o in labels)
                {
                    if (o == l || !o.live || o.age < 0f || o.serial > l.serial) continue;
                    Rect a = RectOf(l), b = RectOf(o);
                    if (a.Overlaps(b)) l.at.y = b.yMax + 2f;
                }
            }
        foreach (var l in labels)
        {
            if (!l.live || l.age < 0f) continue;
            float w = l.text.preferredWidth * .5f + 4f, h = l.text.preferredHeight;
            float x = safe.width > 2f * w ? Mathf.Clamp(l.at.x, safe.xMin + w, safe.xMax - w) : safe.center.x;
            float y = Mathf.Clamp(l.at.y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - h));
            l.text.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
            l.text.rectTransform.sizeDelta = new Vector2(l.text.preferredWidth + 8f, h);
        }
    }

    static Rect RectOf(Label l)
    {
        float w = l.text.preferredWidth + 8f, h = Mathf.Max(1f, l.text.preferredHeight);
        return new Rect(l.at.x - w * .5f, l.at.y, w, h);
    }

    void Land(Flyer f)
    {
        f.live = false;
        f.image.gameObject.SetActive(false);
        Landed++;
        var marks = DroneUpgradeMarks.Current;
        if (marks != null) marks.Flash(f.drone);
    }
}
