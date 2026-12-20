using System.Collections.Generic;
using UnityEngine;

// What a health bar reads: the HP left in each armour layer and the HP it began with.
public interface IHpBarSource
{
    // red = the base bar (the world cue colour), blue / crystal = the armour segments in front of it. All in HP.
    void ReadHp(out float red, out float blue, out float crystal, out float max);
    // False once it is dead, gone or not in play: the bar is released.
    bool BarAlive { get; }
}

public enum HpBarKind { Ordinary, Elite, Boss }

// THE HEALTH BAR (flag enemy_hp_bars). One thin bar over an ordinary enemy, an elite or the boss.
//   * No outline or border on the enemy: the bar is only its own thin dark BACK and a FILL. The fill is the world cue colour (WorldCue.Body: pink only in
//     Space) while the red bar stands, and turns blue, then pale crystal, while that armour layer is the outermost one (the outer layer is lost first).
//   * An ordinary enemy shows it only once it is DAMAGED (a buried burrower never); an elite and the boss always while in play.
//   * PERF: each bar is exactly TWO SpriteRenderers (back + fill) on ONE shared white sprite and the default sprite material, so all bars batch. There is
//     NO per-frame work: a bar is drawn by Refresh(), which its owner calls when it is hit (and once when it joins); the fill is a scale. The two
//     renderers come from one shared pool (at most MaxBars alive, the rest are skipped), are parented to their owner while it shows (so they follow it for free,
//     sized against its scale) and go back to the pool when it is released or dies. No Canvas, no Text.
public sealed class EnemyHpBar : MonoBehaviour
{
    public const int MaxBars = 24;
    public const int SortingOrder = 72;
    public const float OrdinaryHeight = .07f, EliteHeight = .1f, BossHeight = .14f;
    public const float OrdinaryMinWidth = .45f, OrdinaryMaxWidth = 1.1f, Gap = .1f;
    public const float EliteMinWidth = 1f, EliteMaxWidth = 1.8f;
    public const float BossWidthShare = .6f, BossMaxWidth = 4.2f, BossTopInset = .55f;
    public static readonly Color Track = new Color(0f, 0f, 0f, .55f);
    public static readonly Color Blue = new Color(.35f, .75f, 1f, 1f);
    public static readonly Color Crystal = new Color(.86f, .88f, 1f, 1f);

    // ---- the shared drawing pool: one back + one fill ----
    sealed class Visual
    {
        public Transform root, fillT;
        public SpriteRenderer back, fill;
    }

    static readonly System.Collections.Generic.List<Visual> free = new System.Collections.Generic.List<Visual>(MaxBars);
    static int live;
    static Transform container;
    static Sprite white;

    // Bars showing right now (tests).
    public static int Live { get { return live; } }

    static Sprite White
    {
        get
        {
            if (white == null)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.filterMode = FilterMode.Point;
                t.hideFlags = HideFlags.HideAndDontSave;
                t.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
                t.Apply();
                white = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0f, .5f), 2f, 0, SpriteMeshType.FullRect);   // 1 world unit wide and tall; pivot at the left edge
                white.hideFlags = HideFlags.HideAndDontSave;
            }
            return white;
        }
    }

    // Visuals whose owner was disabled or destroyed: they cannot be reparented while the owner is deactivating (Unity refuses), so they wait here
    // (inactive) and go back under the shared holder the next time a bar is drawn.
    static readonly System.Collections.Generic.List<Visual> pending = new System.Collections.Generic.List<Visual>(8);
    public const int OrdinaryCap = MaxBars - 4;   // the last slots are kept for elites and the boss

    static void Flush()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var v = pending[i];
            pending.RemoveAt(i);
            if (v.root == null) continue;   // (its owner's pool took it with it)
            v.root.SetParent(container, false);
            free.Add(v);
        }
    }

    static Visual Take(bool priority)
    {
        Flush();
        if (live >= (priority ? MaxBars : OrdinaryCap)) return null;
        Visual v = null;
        for (int i = free.Count - 1; i >= 0; i--)
        {
            var f = free[i];
            free.RemoveAt(i);
            if (f.root != null) { v = f; break; }
        }
        if (v == null)
        {
            if (container == null)
            {
                container = new GameObject("~EnemyHpBars").transform;
                if (Application.isPlaying) DontDestroyOnLoad(container.gameObject);
            }
            v = new Visual();
            var go = new GameObject("~hpBar", typeof(SpriteRenderer));
            v.root = go.transform;
            v.root.SetParent(container, false);
            v.back = go.GetComponent<SpriteRenderer>();
            v.back.sprite = White;
            v.back.sortingOrder = SortingOrder;
            v.back.color = Track;
            var fillGo = new GameObject("Fill", typeof(SpriteRenderer));
            v.fillT = fillGo.transform;
            v.fillT.SetParent(v.root, false);
            v.fill = fillGo.GetComponent<SpriteRenderer>();
            v.fill.sprite = White;
            v.fill.sortingOrder = SortingOrder + 1;
        }
        v.root.gameObject.SetActive(true);
        live++;
        return v;
    }

    static void Give(Visual v, bool ownerGoing)
    {
        if (v == null) return;
        live = Mathf.Max(0, live - 1);
        if (v.root == null) return;
        v.root.gameObject.SetActive(false);
        if (ownerGoing) { pending.Add(v); return; }   // (reparented later: see pending)
        v.root.SetParent(container, false);
        free.Add(v);
    }

    // Edit-mode tests and a fresh play session: forget every visual (their objects went with the scene).
    public static void ResetPool() { free.Clear(); pending.Clear(); live = 0; container = null; }

    // ---- one bar ----
    IHpBarSource source;
    HpBarKind kind;
    int world;
    float halfSize;                  // ordinary / elite: the hull's half extents (world)
    SpriteRenderer body;             // ordinary: the hull
    ChaserEnemy chaser;
    Visual visual;

    public bool Showing { get { return visual != null; } }
    public HpBarKind Kind { get { return kind; } }
    public float LastWidth { get; private set; }
    public Vector3 LastCentre { get; private set; }
    public Color LastFill { get; private set; }

    public static EnemyHpBar Attach(GameObject go, IHpBarSource source, HpBarKind kind, int world, float hullRadius = 0f)
    {
        if (go == null || source == null) return null;
        var bar = go.GetComponent<EnemyHpBar>();
        if (bar == null) bar = go.AddComponent<EnemyHpBar>();
        bar.source = source;
        bar.kind = kind;
        bar.world = world;
        bar.halfSize = Mathf.Max(0f, hullRadius);
        bar.body = go.GetComponent<SpriteRenderer>();
        bar.chaser = go.GetComponent<ChaserEnemy>();
        if (kind != HpBarKind.Ordinary) bar.Refresh();   // an elite and the boss show from the start
        return bar;
    }

    void OnDisable() { Hide(true); }
    void OnDestroy() { Hide(true); }

    void Hide(bool ownerGoing = false)
    {
        if (visual == null) return;
        Give(visual, ownerGoing);
        visual = null;
    }

    // The owner calls this when it is hit (and the elite / boss once on joining): the one place the bar is drawn. (tests: Step)
    public void Step() { Refresh(); }

    public void Refresh()
    {
        if (source == null || !source.BarAlive || !EnemyHp.Bars) { Hide(); return; }
        source.ReadHp(out float red, out float blue, out float crystal, out float max);
        float total = red + blue + crystal;
        bool damaged = max > 0f && total < max - .01f;
        bool show = max > 0f && (kind != HpBarKind.Ordinary || damaged);
        if (show && chaser != null && chaser.Buried) show = false;   // a burrower under the sand shows nothing
        if (!show) { Hide(); return; }
        if (visual == null)
        {
            visual = Take(kind != HpBarKind.Ordinary);
            if (visual == null) return;   // over the cap: the rest are skipped
        }
        Layout(visual, total, max, crystal > 0f ? Crystal : blue > 0f ? Blue : WorldCue.Body(world));
    }

    void Layout(Visual v, float total, float max, Color fill)
    {
        float width, height;
        Vector3 centre;   // world
        bool follow = kind != HpBarKind.Boss;
        switch (kind)
        {
            case HpBarKind.Boss:
            {
                Rect view = ShipTargets.View();
                bool open = float.IsInfinity(view.width) || float.IsNaN(view.width) || view.width > 1000f;
                float vw = open ? 6f : view.width;
                width = Mathf.Min(vw * BossWidthShare, BossMaxWidth);
                height = BossHeight;
                centre = open ? new Vector3(transform.position.x, transform.position.y + 1.5f, 0f)
                              : new Vector3(view.center.x, view.yMax - BossTopInset, 0f);
                break;
            }
            case HpBarKind.Elite:
                width = Mathf.Clamp(halfSize * 2f, EliteMinWidth, EliteMaxWidth);
                height = EliteHeight;
                centre = transform.position + Vector3.up * (halfSize + Gap + height * .5f);
                break;
            default:
            {
                float hw = .3f, top = transform.position.y + .3f;
                if (body != null && body.sprite != null) { Bounds b = body.bounds; hw = b.extents.x; top = b.max.y; }
                width = Mathf.Clamp(hw * 1.8f, OrdinaryMinWidth, OrdinaryMaxWidth);
                height = OrdinaryHeight;
                centre = new Vector3(transform.position.x, top + Gap + height * .5f, 0f);
                break;
            }
        }
        LastWidth = width;
        LastCentre = centre;
        LastFill = fill;

        // Parented to its owner (so it follows it with no per-frame work), with the owner's scale and turn cancelled; the boss's bar is left in the world.
        var rt = v.root;
        if (follow)
        {
            if (rt.parent != transform) rt.SetParent(transform, false);
            // the owner's turn, scale and flip are cancelled: world position and rotation are set directly, the local scale divides its lossy scale (signed)
            Vector3 ls = transform.lossyScale;
            float sx = Mathf.Abs(ls.x) > 1e-4f ? 1f / ls.x : 1f, sy = Mathf.Abs(ls.y) > 1e-4f ? 1f / ls.y : 1f;
            rt.rotation = Quaternion.identity;
            rt.position = new Vector3(centre.x - width * .5f, centre.y, 0f);
            rt.localScale = new Vector3(sx * width, sy * height, 1f);
        }
        else
        {
            if (rt.parent != container) rt.SetParent(container, false);
            rt.position = new Vector3(centre.x - width * .5f, centre.y, 0f);
            rt.localScale = new Vector3(width, height, 1f);
        }
        v.fillT.localPosition = Vector3.zero;
        v.fillT.localScale = new Vector3(max > 0f ? Mathf.Clamp01(total / max) : 0f, 1f, 1f);
        v.fill.color = fill;
    }
}
