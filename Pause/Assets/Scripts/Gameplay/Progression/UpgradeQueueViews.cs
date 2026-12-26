using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// THE UPGRADE QUEUE'S VIEWS (the rules: UpgradeQueue). Everything drawn here is art the game already has: the chest and
// vault sprites, the themed button plate, a title slab, the pick's lettering and colours. Made once and pooled; nothing is
// rebuilt or allocated while it idles.
//
// THE PAUSE ROW is one block, ALWAYS CENTRED ON THE SCREEN: a gold title over one button plate for each kind waiting. It
// moves up or down to keep off the ship, the pause mark and the HUD (and shrinks before it covers one), never sideways.
//
//   UpgradeQueueRunner  one per scene: reads the claimed press, ticks the queue, plays the cues, draws the pause row, the
//                       boss's "N UPGRADES WAITING", the box going into the queue and the flash on the ship
//   UpgradeBadge        "+N" and the shut chest at the end of the slim flying line (LevelBarHud owns one)
public sealed class UpgradeQueueRunner : MonoBehaviour
{
    public const string ObjectName = "~UpgradeQueue", CanvasName = "~UpgradeRow";
    public const int SortingOrder = 630;   // over the HUD, under the pick (640)
    // canvas units. PlateWidth: the least a button is wide (a lone one, or two, share the title's width)
    public const float PlateWidth = 180f, PlateHeight = 170f, ChipGap = 16f, TitleHeight = 74f, TitleGap = 8f, TitlePad = 34f, EdgeMargin = 14f;
    public const int TitleSize = 40, NameSize = 30, LevelSize = 76, BoxCountSize = 42;
    public const float PopInSeconds = UpgradeQueue.ArmSeconds, PulseSeconds = 1.3f, PulseGrowth = .035f, ShrinkStep = .9f;
    public const string OpenWord = "TAP TO OPEN", ForcedWord = "TAKE ONE TO FLY ON";

    static UpgradeQueueRunner instance;
    public static UpgradeQueueRunner Instance { get { return instance; } }
    public static void Ensure()
    {
        if (instance != null) return;
        instance = new GameObject(ObjectName).AddComponent<UpgradeQueueRunner>();
    }
    void OnDestroy() { if (instance == this) { instance = null; UpgradeQueue.HideChips(); } if (canvas != null) Kill(canvas.gameObject); ghosts.Clear(); flashes.Clear(); }
    static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    Canvas canvas;
    RectTransform row;
    Image title;
    Text caption, waiting;
    sealed class Chip { public RectTransform root; public Image plate, icon; public Text count, label; }
    readonly Chip[] chips = new Chip[UpgradeQueue.MaxChips];
    readonly Rect[] hit = new Rect[UpgradeQueue.MaxChips];
    readonly QueueKind[] kinds = new QueueKind[UpgradeQueue.MaxChips];
    int chipCount, laidVersion = -1, waitingShown = -1;
    bool shown, laidForced;
    float shownSince, laidScale;
    Vector2 laidScreen;
    Rect laidRow, laidSafe;
    int settle;
    int pings, beats;
    static readonly List<Rect> avoid = new List<Rect>(24);

    public bool RowShown { get { return shown; } }
    public Rect RowRect { get { return laidRow; } }   // screen pixels
    public Canvas Ui { get { return canvas; } }

    void Update()
    {
        UpgradeQueue.TickPress(TouchInput.UiHeld, TouchInput.Position);
        UpgradeQueue.Tick();
        Refresh(Time.unscaledTime);
    }

    // One frame of the views (Update's own; tests and captures call it).
    public void Refresh(float now)
    {
        if (canvas == null) Build();
        Cues(now);
        Row(now);
        Waiting();
        StepGhosts(Application.isPlaying ? Time.unscaledDeltaTime : 0f);
        StepFlashes(Application.isPlaying ? Time.unscaledDeltaTime : 0f);
    }

    void Build()
    {
        canvas = AtlasLogUi.NewOverlayCanvas(CanvasName, SortingOrder, false);
        row = AtlasLogUi.NewRect("Row", canvas.transform);
        row.anchorMin = row.anchorMax = row.pivot = Vector2.zero;
        var font = AtlasLogUi.FindFont();
        title = AtlasLogUi.NewImage("Title", row, Resources.Load<Sprite>(TagPalette.SlabReward), Color.white);
        if (title.sprite == null) title.color = TagPalette.RewardShade;
        caption = Words("Caption", row, font, TitleSize, AkiraPalette.Bone);
        ThemedButton.StyleLabel(caption, 3f);
        for (int i = 0; i < chips.Length; i++)
        {
            var c = new Chip();
            c.root = AtlasLogUi.NewRect("Chip" + i, row);
            c.plate = ThemedButton.NewPlate("Plate", c.root, TagPalette.Info);
            ThemedButton.FitBorder(c.plate, PlateHeight);
            c.icon = AtlasLogUi.NewImage("Icon", c.root, null, Color.white);
            c.icon.preserveAspect = true;
            c.count = Words("Count", c.root, font, LevelSize, TagPalette.Reward);
            c.label = Words("Label", c.root, font, NameSize, AkiraPalette.Bone);
            chips[i] = c;
        }
        waiting = Words("Waiting", canvas.transform, font, 30, TagPalette.Reward);
        waiting.gameObject.SetActive(false);
        row.gameObject.SetActive(false);
    }

    static Text Words(string name, Transform parent, Font font, int size, Color colour)
    {
        var t = AtlasLogUi.NewText(name, parent, font, "", size, colour, TextAnchor.MiddleCenter, false);
        ThemedButton.StyleLabel(t, 2f);
        t.color = colour;
        return t;
    }

    // ---- the row ----
    void Row(float now)
    {
        var panel = PauseDronePanel.Instance;
        bool want = UpgradeQueue.RowWanted && (panel == null || !panel.Visible);   // (the DRONES panel has the screen while it is open)
        if (!want)
        {
            if (shown) { shown = false; row.gameObject.SetActive(false); UpgradeQueue.HideChips(); }
            return;
        }
        bool forced = UpgradeQueue.ForcedHold;
        float sf = Mathf.Max(canvas.scaleFactor, .0001f);
        Vector2 screen = ScreenInfo.Size;
        Rect safe = ScreenInfo.SafeArea;
        bool fresh = !shown || laidScale != sf || laidScreen != screen || laidSafe != safe;
        if (fresh || laidVersion != UpgradeQueue.Version || laidForced != forced)
        {
            if (!shown) { shown = true; shownSince = now; row.gameObject.SetActive(true); }
            laidVersion = UpgradeQueue.Version; laidForced = forced; laidScale = sf; laidScreen = screen; laidSafe = safe;
            Lay(forced, sf, !fresh);
            // (the HUD, the top buttons and the PAUSED!! slam take a frame or two to arrive: placed once more round them)
            if (fresh) settle = 2;
        }
        else if (settle > 0) { settle--; Lay(forced, sf, false); }
        UpgradeQueue.SetChips(hit, kinds, chipCount, UpgradeQueue.SlopUnits * sf);
        // the buttons swell in while they are not yet tappable, then breathe: something is waiting to be pressed
        float k = Mathf.Clamp01((now - shownSince) / PopInSeconds);
        float s = k < 1f ? .7f + .3f * AtlasLogUi.EaseOutBack(k)
                         : 1f + PulseGrowth * (.5f - .5f * Mathf.Cos((now - shownSince - PopInSeconds) * (2f * Mathf.PI / PulseSeconds)));
        for (int i = 0; i < chipCount; i++) { var v = new Vector3(s, s, 1f); if (chips[i].root.localScale != v) chips[i].root.localScale = v; }
    }

    // `keepHeight`: the row is already up and only what it holds changed: it stays where it is if that is still free.
    void Lay(bool forced, float sf, bool keepHeight)
    {
        int n = 0;
        for (var kind = QueueKind.Level; kind <= QueueKind.Vault; kind++) if (UpgradeQueue.CountOf(kind) > 0) n++;
        string word = forced ? ForcedWord : OpenWord;
        if (caption.text != word) caption.text = word;
        float width = Mathf.Max(n * PlateWidth + Mathf.Max(0, n - 1) * ChipGap, Mathf.Ceil(caption.preferredWidth) + 2f * TitlePad);
        float plate = n > 0 ? (width - (n - 1) * ChipGap) / n : width, height = PlateHeight + TitleGap + TitleHeight;
        chipCount = 0;
        for (var kind = QueueKind.Level; kind <= QueueKind.Vault; kind++) AddChip(kind, plate);
        for (int i = chipCount; i < chips.Length; i++) chips[i].root.gameObject.SetActive(false);

        AtlasLogUi.Place(title.rectTransform, new Rect(-width * .5f, height * .5f - TitleHeight, width, TitleHeight));
        AtlasLogUi.Place(caption.rectTransform, new Rect(-width * .5f, height * .5f - TitleHeight, width, TitleHeight));
        float x = -width * .5f;
        for (int i = 0; i < chipCount; i++) { AtlasLogUi.Place(chips[i].root, new Rect(x, -height * .5f, plate, PlateHeight)); x += plate + ChipGap; }

        // the screen's own centre; as wide as the lane (inside the safe area and the side rails) allows either side of it,
        // and no button under a finger's size
        Rect safe = ScreenInfo.SafeArea;
        Rect lane = TopBand.LaneRect(safe, ScreenInfo.Size);
        float centre = ScreenInfo.Width * .5f;
        float room = 2f * Mathf.Min(centre - lane.xMin, lane.xMax - centre) - 2f * EdgeMargin * sf;
        float most = Mathf.Min(1f, room / Mathf.Max(1f, width * sf));
        float finger = UiScale.Active ? UiScale.MinTapPointsFor(ScreenInfo.IsIos) * UiScale.PxPerPoint : 48f * sf;
        float least = Mathf.Min(most, finger / (Mathf.Min(plate, PlateHeight) * sf));
        GatherAvoid(avoid, sf);
        float prefer = keepHeight ? laidRow.y : safe.yMin + safe.height * .62f;
        float scale = most, best = float.MaxValue, at = most;
        for (;;)
        {
            float cover;
            var r = PlaceRow(new Vector2(width, height) * (sf * scale), safe, centre, prefer, avoid, out cover);
            if (cover < best) { best = cover; laidRow = r; at = scale; }
            if (cover <= 0f || scale <= least) break;
            scale = Mathf.Max(least, scale * ShrinkStep);
        }
        float unit = sf * at;
        row.localScale = new Vector3(at, at, 1f);
        row.anchoredPosition = laidRow.position / sf;
        row.sizeDelta = new Vector2(width, height);
        // the whole block is tappable: each button's column, title and half of each gap with it
        float left = 0f;
        for (int i = 0; i < chipCount; i++)
        {
            float right = i == chipCount - 1 ? width : (i + 1) * (plate + ChipGap) - ChipGap * .5f;
            hit[i] = new Rect(laidRow.x + left * unit, laidRow.y, (right - left) * unit, height * unit);
            left = right;
        }
    }

    void AddChip(QueueKind kind, float width)
    {
        int n = UpgradeQueue.CountOf(kind);
        if (n == 0) return;
        var c = chips[chipCount];
        kinds[chipCount++] = kind;
        c.root.gameObject.SetActive(true);
        bool level = kind == QueueKind.Level;
        c.icon.enabled = !level;
        float half = width * .5f, tall = PlateHeight * .5f;
        var top = new Rect(-half, -tall + 52f, width, PlateHeight - 62f);   // (over the name)
        if (level)
        {
            c.count.fontSize = LevelSize;
            c.count.text = "+" + n;
            AtlasLogUi.Place(c.count.rectTransform, top);
        }
        else
        {
            c.icon.sprite = BoxSprite(kind == QueueKind.Vault);
            AtlasLogUi.Place(c.icon.rectTransform, top);
            c.count.fontSize = BoxCountSize;
            c.count.text = n > 1 ? "x" + n : "";
            // over the box's lower right corner, clear of the plate's edge and of the name under it
            AtlasLogUi.Place(c.count.rectTransform, new Rect(4f, top.yMin + 6f, half - 26f, 46f));
        }
        c.label.text = level ? (n > 1 ? "LEVELS" : "LEVEL UP") : kind == QueueKind.Vault ? "VAULT" : n > 1 ? "CHESTS" : "CHEST";
        c.label.fontSize = NameSize;
        float wide = c.label.preferredWidth;
        if (wide > width - 20f) c.label.fontSize = Mathf.FloorToInt(NameSize * (width - 20f) / wide);
        AtlasLogUi.Place(c.label.rectTransform, new Rect(-half, -tall + 12f, width, 40f));
    }

    static Sprite chestSprite, vaultSprite;
    public static Sprite BoxSprite(bool vault)
    {
        if (vault) return vaultSprite != null ? vaultSprite : vaultSprite = Resources.Load<Sprite>(DroneChestPickup.VaultSprite);
        return chestSprite != null ? chestSprite : chestSprite = Resources.Load<Sprite>(DroneChestPickup.ChestSprite);
    }

    // The row's place (screen pixels, pure): ALWAYS centred on `centre`; the free height nearest `prefer`; with none free,
    // the height where it covers least (`cover`: how much, in square pixels).
    public static Rect PlaceRow(Vector2 size, Rect safe, float centre, float prefer, List<Rect> avoid, out float cover)
    {
        float step = Mathf.Max(4f, size.y * .1f);
        float lo = safe.yMin, hi = Mathf.Max(lo, safe.yMax - size.y);
        float x = centre - size.x * .5f;
        Rect best = new Rect(x, Mathf.Clamp(prefer, lo, hi), size.x, size.y);
        cover = float.MaxValue;
        int reach = Mathf.CeilToInt(safe.height / step) + 1;
        for (int i = 0; i <= reach; i++)
            for (int sign = 1; sign >= -1; sign -= 2)
            {
                if (i == 0 && sign < 0) continue;
                var r = new Rect(x, Mathf.Clamp(prefer + sign * i * step, lo, hi), size.x, size.y);
                float over = 0f;
                for (int a = 0; a < avoid.Count; a++)
                {
                    float w = Mathf.Min(r.xMax, avoid[a].xMax) - Mathf.Max(r.xMin, avoid[a].xMin);
                    float h = Mathf.Min(r.yMax, avoid[a].yMax) - Mathf.Max(r.yMin, avoid[a].yMin);
                    if (w > 0f && h > 0f) over += w * h;
                }
                if (over < cover) { cover = over; best = r; }
                if (over <= 0f) return best;
            }
        return best;
    }

    static readonly Vector3[] corners = new Vector3[4];
    static void AddUi(List<Rect> into, RectTransform rt)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return;
        rt.GetWorldCorners(corners);   // (overlay canvases: world corners are screen pixels)
        into.Add(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y));
    }

    // Everything the row must keep off: the ship and the threats round it, the pause board, the top buttons, the pause
    // icon with its PAUSED caption, the PAUSED!! slam, the place-finger hint and HOLD TO FLY.
    static void GatherAvoid(List<Rect> into, float sf)
    {
        into.Clear();
        var cam = Camera.main;
        var ship = ChestMonster.Ship;
        if (cam != null && ship != null)
        {
            Vector2 at = cam.WorldToScreenPoint(ship.position);
            float unit = Mathf.Abs(cam.WorldToScreenPoint(ship.position + Vector3.right).x - at.x);
            float r = unit * 1.1f;
            into.Add(Rect.MinMaxRect(at.x - r, at.y - r, at.x + r, at.y + r * 1.4f));
            var live = ClearTarget.Hazards;
            for (int i = 0; i < live.Count; i++)
            {
                var t = live[i];
                if (t == null || !ShipTargets.IsThreat(t)) continue;
                Vector2 p = t.transform.position;
                if (((Vector2)ship.position - p).sqrMagnitude > 9f) continue;
                Vector2 sp = cam.WorldToScreenPoint(p);
                float tr = unit * Mathf.Max(.3f, t.Radius);
                into.Add(Rect.MinMaxRect(sp.x - tr, sp.y - tr, sp.x + tr, sp.y + tr));
            }
        }
        AddUi(into, PickHudClear.Board());
        PauseQuickActions.ScreenRects(into);
        var icon = SceneUtil.FindAny("paused");
        var mark = icon != null ? icon.GetComponent<SpriteRenderer>() : null;
        if (cam != null && mark != null && mark.sprite != null)
        {
            // (from the sprite, not the renderer's bounds: the icon is still held back while the slam flies to it)
            var b = mark.sprite.bounds;
            Vector3 at = icon.transform.position, size = icon.transform.lossyScale;
            float side = Mathf.Max(b.extents.x * Mathf.Abs(size.x), PausedLabel.HalfWidth(cam));
            Vector2 lo = cam.WorldToScreenPoint(new Vector3(at.x - side, at.y + b.min.y * Mathf.Abs(size.y), at.z));
            Vector2 up = cam.WorldToScreenPoint(new Vector3(at.x + side, at.y + b.max.y * Mathf.Abs(size.y) + PausedLabel.Height(cam), at.z));
            into.Add(Rect.MinMaxRect(lo.x, lo.y, up.x, up.y));
        }
        Rect slam;
        if (PauseSlam.TryLandingRect(out slam)) into.Add(slam);
        var hint = SceneUtil.FindAny("placeFingerHereText");
        if (hint != null) AddUi(into, hint.transform as RectTransform);
        var safe = ScreenInfo.SafeArea;
        if (DronePicks.AwaitingResume)
        {
            float y = safe.yMin + safe.height * .3f, half = ThemedButton.ReferenceHeight * sf * .5f, wide = 215f * sf;
            into.Add(Rect.MinMaxRect(safe.center.x - wide, y - half, safe.center.x + wide, y + half));
        }
    }

    // ---- a boss is coming: what waits ----
    void Waiting()
    {
        int n = UpgradeQueue.Banking && BossEncounter.ScriptedEntrance ? UpgradeQueue.Count : 0;
        if (n == waitingShown) return;
        waitingShown = n;
        waiting.gameObject.SetActive(n > 0);
        if (n <= 0) return;
        waiting.text = WaitingLine(n);
        var safe = PickHudClear.Apply(canvas, AtlasLogUi.SafeAreaUnits(canvas));
        float w = safe.width - 40f;
        AtlasLogUi.Place(waiting.rectTransform, new Rect(safe.center.x - w * .5f, safe.yMax - 44f, w, 40f));
    }
    public static string WaitingLine(int n) { return n == 1 ? "1 UPGRADE WAITING" : n + " UPGRADES WAITING"; }

    // ---- the cues ----
    void Cues(float now)
    {
        if (pings != UpgradeQueue.LevelPings)
        {
            if (UpgradeQueue.LevelPings > pings)
            {
                ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch);   // (the level-up's own sound, as a pick opens)
                Haptics.Play(Haptics.Pulse.Light);
                var ship = ChestMonster.Ship;
                if (ship != null) Flash(ship.GetComponent<SpriteRenderer>(), 0f);
            }
            pings = UpgradeQueue.LevelPings;
        }
        if (beats != UpgradeQueue.Beats)
        {
            if (UpgradeQueue.Beats > beats) PowerUp();
            beats = UpgradeQueue.Beats;
        }
        // the first thing that waits is introduced, once
        if (UpgradeQueue.Banking && UpgradeQueue.Count > 0 && !UpgradeQueue.HoldsWorld && TouchInput.IsPressed && !FirstFlightRamp.Easing && UpgradeQueue.FlightOpen)
        {
            var hints = FirstTimeHints.Runner;
            if (hints != null) hints.Fire(HintId.UpgradeBadge, BoxSprite(false));
        }
    }

    // THE BEAT AT THE END OF A DRAIN: the whole squad flashes, the ship first, one drone after another.
    void PowerUp()
    {
        ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch);
        Haptics.Play(Haptics.Pulse.Firm);
        var ship = ChestMonster.Ship;
        if (ship != null) Flash(ship.GetComponent<SpriteRenderer>(), 0f);
        var battery = FloatieBattery.Current;
        if (battery == null) return;
        battery.Refresh();
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            Flash(battery.DroneRenderer(i), .08f * (i + 1));
            battery.NotifyUpgrade(i);
        }
    }

    // ---- the flash: the sprite's own silhouette, lit and gone ----
    sealed class Glint { public SpriteRenderer sr, of; public float age; }
    readonly List<Glint> flashes = new List<Glint>(10);
    public const float FlashSeconds = .32f;

    public void Flash(SpriteRenderer of, float delay)
    {
        if (of == null || AtlasLogUi.SilhouetteMaterial == null) return;
        Glint g = null;
        for (int i = 0; i < flashes.Count && g == null; i++) if (flashes[i].of == null) g = flashes[i];
        if (g == null)
        {
            var go = new GameObject("~UpgradeFlash");
            go.transform.SetParent(transform, false);
            g = new Glint { sr = go.AddComponent<SpriteRenderer>() };
            g.sr.sharedMaterial = AtlasLogUi.SilhouetteMaterial;
            g.sr.enabled = false;
            flashes.Add(g);
        }
        g.of = of; g.age = -delay;
    }

    void StepFlashes(float dt)
    {
        for (int i = 0; i < flashes.Count; i++)
        {
            var g = flashes[i];
            if (g.of == null) { if (g.sr != null && g.sr.enabled) g.sr.enabled = false; continue; }
            g.age += dt;
            if (g.age >= FlashSeconds || !g.of.gameObject.activeInHierarchy) { g.of = null; g.sr.enabled = false; continue; }
            if (g.age < 0f) continue;
            g.sr.enabled = true;
            g.sr.sprite = g.of.sprite;
            g.sr.flipX = g.of.flipX;
            g.sr.sortingLayerID = g.of.sortingLayerID;
            g.sr.sortingOrder = g.of.sortingOrder + 1;
            float k = g.age / FlashSeconds, grow = 1f + .25f * k;
            var t = g.of.transform;
            g.sr.transform.SetPositionAndRotation(t.position, t.rotation);
            g.sr.transform.localScale = t.lossyScale * grow;
            var c = AkiraPalette.Bone; c.a = .85f * (1f - k);
            g.sr.color = c;
        }
    }

    // ---- a box going into the queue: it shakes shut, shrinks and flies to its icon ----
    sealed class Ghost { public SpriteRenderer sr; public PickSource source; public Vector3 from; public float age, shake, fly, scale; public bool live; }
    readonly List<Ghost> ghosts = new List<Ghost>(4);
    public const float ShakeSeconds = .5f, FlySeconds = .4f, VaultShakeSeconds = .35f, VaultFlySeconds = .7f, ShrinkTo = .25f;
    public static int Flying
    {
        get
        {
            if (instance == null) return 0;
            int n = 0;
            for (int i = 0; i < instance.ghosts.Count; i++) if (instance.ghosts[i].live) n++;
            return n;
        }
    }

    public static void Bank(PickSource source, Vector3 from)
    {
        Ensure();
        instance.Launch(source, from);
    }

    void Launch(PickSource source, Vector3 from)
    {
        Ghost g = null;
        for (int i = 0; i < ghosts.Count && g == null; i++) if (!ghosts[i].live) g = ghosts[i];
        if (g == null)
        {
            var go = new GameObject("~BankedBox");
            go.transform.SetParent(transform, false);
            g = new Ghost { sr = go.AddComponent<SpriteRenderer>() };
            g.sr.sortingOrder = DroneChestPickup.BoxOrder;
            ghosts.Add(g);
        }
        bool vault = source == PickSource.BossVault;
        g.sr.sprite = BoxSprite(vault);
        g.source = source; g.from = from; g.age = 0f; g.live = true;
        g.shake = vault ? VaultShakeSeconds : ShakeSeconds; g.fly = vault ? VaultFlySeconds : FlySeconds;
        float native = g.sr.sprite != null ? g.sr.sprite.bounds.size.x : 1f;
        g.scale = native > 0f ? DroneChestPickup.CarriedUnits(source) / native : 1f;
        g.sr.enabled = true;
        g.sr.transform.position = from;
        g.sr.transform.localScale = Vector3.one * g.scale;
    }

    void StepGhosts(float dt)
    {
        for (int i = 0; i < ghosts.Count; i++)
        {
            var g = ghosts[i];
            if (!g.live) continue;
            g.age += dt;
            var tf = g.sr.transform;
            if (g.age < g.shake)
            {
                var kick = ChestMonster.At(g.source, g.age, g.shake);
                float px = g.scale / Mathf.Max(1f, g.sr.sprite != null ? g.sr.sprite.pixelsPerUnit : 100f);
                tf.position = g.from + new Vector3(kick.px.x * px, kick.px.y * px, 0f);
                tf.rotation = Quaternion.Euler(0f, 0f, kick.turn);
                continue;
            }
            float u = Mathf.Clamp01((g.age - g.shake) / g.fly), ease = u * u * (3f - 2f * u);
            tf.position = Vector3.Lerp(g.from, HomeOf(g), ease);
            tf.rotation = Quaternion.identity;
            tf.localScale = Vector3.one * (g.scale * Mathf.Lerp(1f, ShrinkTo, ease));
            if (u >= 1f) { g.live = false; g.sr.enabled = false; }
        }
    }

    // The icon on the flying line; the ship when the line is not up (a paused or boss-time board).
    static Vector3 HomeOf(Ghost g)
    {
        var cam = Camera.main;
        var ship = ChestMonster.Ship;
        Vector2 icon;
        if (g.source != PickSource.BossVault && cam != null && LevelBarHud.Live != null && LevelBarHud.Live.Badge != null && LevelBarHud.Live.Badge.ScreenPoint(out icon))
        {
            var w = cam.ScreenToWorldPoint(new Vector3(icon.x, icon.y, -cam.transform.position.z));
            return new Vector3(w.x, w.y, g.from.z);
        }
        return ship != null ? ship.position : g.from;
    }
}

public sealed class UpgradeBadge
{
    public const float LevelWidth = 44f, IconSize = 34f, CountWidth = 34f, Gap = 6f;
    public const float RattleEvery = 2.8f, RattleSeconds = .45f, RattleDegrees = 16f;

    readonly RectTransform root, icon;
    readonly Text levels, boxes;
    readonly Image art;
    int shownLevels = -1, shownBoxes = -1;
    bool shownVault, rattling;
    float nextRattle;

    public float Width { get; private set; }
    public RectTransform Root { get { return root; } }
    public RectTransform Icon { get { return icon; } }
    public Text Levels { get { return levels; } }
    public Text Boxes { get { return boxes; } }
    public bool Shown { get { return root.gameObject.activeSelf; } }

    public UpgradeBadge(RectTransform parent, Font font)
    {
        root = AtlasLogUi.NewRect("UpgradeBadge", parent);
        AtlasLogUi.Isolate(root.gameObject);   // (the rattle rebuilds these few quads, not the board's batch)
        levels = Words("Levels", font, 20, TagPalette.Reward);
        art = AtlasLogUi.NewImage("Chest", root, null, Color.white);
        art.preserveAspect = true;
        icon = art.rectTransform;
        boxes = Words("Count", font, 19, AkiraPalette.Bone);
        root.gameObject.SetActive(false);
    }

    Text Words(string name, Font font, int size, Color colour)
    {
        var t = AtlasLogUi.NewText(name, root, font, "", size, colour, TextAnchor.MiddleLeft, false);
        ThemedButton.StyleLabel(t, 1.5f);
        t.color = colour;
        return t;
    }

    // What it holds now: rebuilt only when a number changes. Returns the width it wants on the line (0: nothing waits).
    public float Set(int levelCount, int boxCount, bool vault)
    {
        if (levelCount == shownLevels && boxCount == shownBoxes && vault == shownVault) return Width;
        shownLevels = levelCount; shownBoxes = boxCount; shownVault = vault;
        float x = 0f;
        levels.gameObject.SetActive(levelCount > 0);
        if (levelCount > 0)
        {
            levels.text = "+" + levelCount;
            Put(levels.rectTransform, x, LevelWidth, IconSize);
            x += Mathf.Min(LevelWidth, Mathf.Ceil(levels.preferredWidth) + 4f);
        }
        art.enabled = boxCount > 0;
        boxes.gameObject.SetActive(boxCount > 1);
        if (boxCount > 0)
        {
            art.sprite = UpgradeQueueRunner.BoxSprite(vault);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, .5f);
            icon.pivot = new Vector2(.5f, .5f);
            icon.sizeDelta = new Vector2(IconSize, IconSize);
            icon.anchoredPosition = new Vector2(x + IconSize * .5f, 0f);
            x += IconSize + 2f;
            if (boxCount > 1)
            {
                boxes.text = "x" + boxCount;
                Put(boxes.rectTransform, x, CountWidth, IconSize);
                x += Mathf.Min(CountWidth, Mathf.Ceil(boxes.preferredWidth) + 2f);
            }
        }
        Width = x;
        return Width;
    }

    static void Put(RectTransform rt, float x, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, .5f);
        rt.pivot = new Vector2(0f, .5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, 0f);
    }

    // `at`: its left middle, as the parent's centre-relative position; `show`: the slim flying line is up.
    public void Place(Vector2 at, bool show, float now)
    {
        show &= Width > 0f;
        if (root.gameObject.activeSelf != show) { root.gameObject.SetActive(show); if (show) nextRattle = now + .6f; }
        if (!show) return;
        root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
        root.pivot = new Vector2(0f, .5f);
        var size = new Vector2(Width, IconSize);
        if (root.sizeDelta != size) root.sizeDelta = size;
        if (root.anchoredPosition != at) root.anchoredPosition = at;
        Rattle(now);
    }

    // Something is still inside: now and then it shakes.
    void Rattle(float now)
    {
        float t = now - nextRattle;
        if (shownBoxes <= 0 || t < 0f) return;
        if (t >= RattleSeconds)
        {
            if (rattling) { rattling = false; icon.localRotation = Quaternion.identity; }
            nextRattle = now + RattleEvery;
            return;
        }
        rattling = true;
        icon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 45f) * RattleDegrees * (1f - t / RattleSeconds));
    }

    public bool ScreenPoint(out Vector2 at)
    {
        at = default(Vector2);
        if (!root.gameObject.activeInHierarchy) return false;
        at = icon.position;
        return true;
    }
}
