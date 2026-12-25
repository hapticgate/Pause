using UnityEngine;

// THE BOSS'S HEALTH BAR (flag enemy_hp_bars): THREE sections with real gaps, so a third gone is plain at a glance.
//   * Each section is exactly a third of the boss's whole health (armour included). Damage drains one section at a time,
//     the right one first. The section being drained is bright; the full ones waiting behind it are dimmed.
//   * An emptied section BREAKS (a flash, its pieces fly off, the boss's own impact burst, a crack) and stays as a dark
//     cracked socket for the rest of the fight.
//   * One bar, one colour rule (the old bar's): the fill wears the outermost armour layer standing (crystal, then blue,
//     then the world cue colour).
//   * It hangs just under the HUD's top elements (score read-out, level bar, quick actions) on every screen shape.
//   * Each section wears its world's HUD score-board frame (HudSkin), nine-sliced; a breaking one comes apart into pieces of it.
//   * PERF: a fixed set of SpriteRenderers (no canvas, no text). Redrawn when the boss is
//     hit; Update runs only while a break beat is playing, and allocates nothing.
public sealed class BossSectionBar : MonoBehaviour
{
    public const int Sections = 3, Shards = 6;
    public const string RootName = "~BossSectionBar";
    // world units (the camera is width fitted: the same share of the width on every phone)
    public const float InnerHeight = .15f;        // the health strip inside the frame
    public const float Frame = .075f;             // the metal around it
    public const float Bleed = .018f;             // the strip runs into the frame art's clear inner margin
    public const float Height = InnerHeight + 2f * Frame, Gap = .08f, MaxWidth = 4.8f;
    public const float LaneShare = .86f;          // of the lane between the rails
    public const float HudGap = .05f;             // under the lowest HUD element (world units)
    public const float TopInset = .1f;            // with no HUD over it: under the safe area's top (the boss's horns are close below)
    public const float BreakSeconds = .6f, FlashSeconds = .14f;
    public const float BurstSize = 1.1f;          // world units across
    public const float Dim = .55f;                // a full section that is not the current one
    public const int SortingOrder = EnemyHpBar.SortingOrder;
    public static readonly Color EmptyFrameTint = new Color(.55f, .52f, .62f, 1f);
    public static readonly Color SocketColour = AkiraPalette.Ink;
    public static readonly Color CrackColour = AkiraPalette.WithAlpha(AkiraPalette.Indigo1, .9f);
    public static readonly Color MetalCrackColour = AkiraPalette.Ink;

    // ---- the frame art -----------------------------------------------------
    // What is cut from a world's 702 x 310 hud_board for a section: the frame without the art's empty margins and stray
    // growth (x, y from the bottom, width, height) and its nine-slice border (left, bottom, right, top).
    static void FrameCut(int world, out Rect cut, out Vector4 border)
    {
        if (world == 0) { cut = new Rect(0, 14, 702, 282); border = new Vector4(44, 46, 44, 46); }
        else if (world == 4) { cut = new Rect(0, 10, 702, 290); border = new Vector4(46, 46, 46, 40); }
        else { cut = new Rect(16, 34, 670, 242); border = new Vector4(50, 46, 50, 44); }
    }

    // ---- pure maths (tested) -----------------------------------------------

    // How full section `section` (0 = left, the last to go) is at `fraction` of the whole health.
    public static float Fill(int section, float fraction)
    {
        float f = Mathf.Clamp01(fraction) * Sections - section;
        return f < 1e-4f ? 0f : Mathf.Min(1f, f);
    }

    // The section being drained (-1: none left).
    public static int Current(float fraction)
    {
        for (int i = Sections - 1; i >= 0; i--) if (Fill(i, fraction) > 0f) return i;
        return -1;
    }

    // Where the bar goes, screen px (origin bottom left): centred in the lane, under whatever of the HUD is up there.
    // `readout` / `actions`: the score read-out's and the quick actions' rects (zero-sized when not up). `drones`: the paused
    // screen's DRONES button; where it drops under the pair (a narrow phone) the bar stays put and ends short of it.
    public static Rect ComputeRect(Rect safe, Vector2 screen, Rect readout, Rect actions, float pxPerUnit, Rect drones = default(Rect))
    {
        Rect lane = TopBand.LaneRect(safe, screen);
        float width = Mathf.Min(lane.width * LaneShare, MaxWidth * pxPerUnit);
        float height = Height * pxPerUnit;
        float x = lane.center.x - width * .5f;
        float ceiling = lane.yMax;
        bool under = false;
        under |= Under(ref ceiling, readout, x, x + width);
        under |= Under(ref ceiling, actions, x, x + width);
        float top = ceiling - (under ? HudGap : TopInset) * pxPerUnit;
        if (drones.height > 0f && drones.Overlaps(new Rect(x, top - height, width, height)))
        {
            float half = Mathf.Max(0f, drones.xMin - HudGap * pxPerUnit - lane.center.x);
            width = Mathf.Min(width, 2f * half);
            x = lane.center.x - width * .5f;
        }
        return new Rect(x, top - height, width, height);
    }

    static bool Under(ref float ceiling, Rect r, float x0, float x1)
    {
        if (r.height <= 0f || r.xMax <= x0 || r.xMin >= x1) return false;
        ceiling = Mathf.Min(ceiling, r.yMin);
        return true;
    }

    // ---- the bar -------------------------------------------------------------

    sealed class Section
    {
        public SpriteRenderer frame, socket, fill, shine, flash, burst, crackA, crackB, crackTop, crackBottom;
        public readonly SpriteRenderer[] shards = new SpriteRenderer[Shards];
        public Vector2 centre;
        public float left, width, outer, amount, age = -1f;   // left / width: the health strip; outer: the framed section
    }

    IHpBarSource source;
    int world;
    string artKey;
    Transform root;
    readonly Section[] sections = new Section[Sections];
    Color colour = Color.white;
    Sprite frameSprite;
    readonly Sprite[] chunkSprites = new Sprite[Shards];
    int current = -1;
    bool shown;
    float keyBottom = float.NaN, keyTop, keyBand;
    int keyW, keyH;

    public bool Showing { get { return shown; } }

    // The bar now up, screen px (zero-sized with none): the drone line drops under it (ShotAtomHud).
    static BossSectionBar up;
    Rect screenRect;
    public static Rect ShowingRect { get { return up != null && up.shown ? up.screenRect : default(Rect); } }
    public float LastWidth { get; private set; }
    public Vector3 LastCentre { get; private set; }
    public Color LastFill { get { return colour; } }
    public int CurrentSection { get { return current; } }
    public int BreaksStarted { get; private set; }
    public float SectionFill(int i) { return sections[i] != null ? sections[i].amount : 0f; }
    public bool Breaking(int i) { return sections[i] != null && sections[i].age >= 0f; }
    public bool AnyBreaking { get { for (int i = 0; i < Sections; i++) if (Breaking(i)) return true; return false; } }
    public Transform Root { get { return root; } }

    public static BossSectionBar Attach(GameObject go, IHpBarSource source, int world, string artKey)
    {
        if (go == null || source == null) return null;
        var bar = go.GetComponent<BossSectionBar>();
        if (bar == null) bar = go.AddComponent<BossSectionBar>();
        bar.source = source;
        bar.world = world;
        bar.artKey = artKey;
        bar.Restart();
        return bar;
    }

    // A fresh fight: every section full, nothing breaking.
    void Restart()
    {
        Build();
        for (int i = 0; i < Sections; i++) { var s = sections[i]; s.amount = 1f; s.age = -1f; HideBreak(s); }
        BreaksStarted = 0;
        keyBottom = float.NaN;
        enabled = false;
        Refresh();
    }

    void Build()
    {
        if (root != null) return;
        root = new GameObject(RootName).transform;
        CutArt();
        for (int i = 0; i < Sections; i++)
        {
            var s = sections[i] = new Section();
            s.frame = Piece("Frame" + i, SortingOrder, Color.white);
            Slice(s.frame, frameSprite);
            s.socket = Piece("Socket" + i, SortingOrder + 1, SocketColour);
            s.crackA = Piece("CrackA" + i, SortingOrder + 2, CrackColour);
            s.crackB = Piece("CrackB" + i, SortingOrder + 2, CrackColour);
            s.fill = Piece("Fill" + i, SortingOrder + 3, Color.white);
            s.shine = Piece("Shine" + i, SortingOrder + 4, new Color(1f, 1f, 1f, .28f));
            s.crackTop = Piece("CrackTop" + i, SortingOrder + 5, MetalCrackColour);
            s.crackBottom = Piece("CrackBottom" + i, SortingOrder + 5, MetalCrackColour);
            s.flash = Piece("Flash" + i, SortingOrder + 5, Color.white);
            Slice(s.flash, frameSprite);
            for (int k = 0; k < Shards; k++) { s.shards[k] = Piece("Shard" + i + "_" + k, SortingOrder + 6, Color.white); s.shards[k].sprite = chunkSprites[k]; }
            s.burst = Piece("Burst" + i, SortingOrder + 7, Color.white);
            s.burst.sprite = null;
        }
        GateAudio.Variants("gate_crack");   // (loaded now, not at the first break)
    }

    void CutArt()
    {
        var art = HudSkin.Frame(world);
        if (art == null) return;
        var tex = art.texture;
        float k = tex.width / 702f;
        FrameCut(world, out Rect cut, out Vector4 border);
        cut = new Rect(cut.x * k, cut.y * k, cut.width * k, cut.height * k);
        border *= k;
        float ppu = border.y / Frame;
        var mid = new Vector2(.5f, .5f);
        frameSprite = Sprite.Create(tex, cut, mid, ppu, 0, SpriteMeshType.FullRect, border);
        // the pieces it breaks into: its bottom and top rails in thirds
        float third = cut.width / 3f;
        for (int n = 0; n < Shards; n++)
        {
            bool top = n >= 3;
            var rect = new Rect(cut.x + third * (n % 3), top ? cut.yMax - border.w : cut.y, third, top ? border.w : border.y);
            chunkSprites[n] = Sprite.Create(tex, rect, mid, ppu, 0, SpriteMeshType.FullRect);
        }
    }

    static void Slice(SpriteRenderer sr, Sprite sprite)
    {
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.transform.localScale = Vector3.one;   // (switching the draw mode turns the sprite's own size into a scale)
    }

    SpriteRenderer Piece(string name, int order, Color c)
    {
        var sr = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        sr.transform.SetParent(root, false);
        sr.sprite = EnemyHpBar.White;
        sr.sortingOrder = order;
        sr.color = c;
        sr.enabled = false;
        return sr;
    }

    // (EnemyHpBar.White is one world unit, pivot at its left edge)
    static void Box(SpriteRenderer sr, float left, float y, float width, float height)
    {
        sr.transform.localPosition = new Vector3(left, y, 0f);
        sr.transform.localScale = new Vector3(width, height, 1f);
    }

    // The boss was hit (or the fight ended): the one place the bar is read.
    public void Refresh()
    {
        if (source == null || root == null) return;
        if (!EnemyHp.Bars) { Show(false); return; }
        source.ReadHp(out float red, out float blue, out float crystal, out float max);
        float total = red + blue + crystal;
        bool alive = source.BarAlive;
        bool dead = max > 0f && total <= .01f;
        // gone without dying (it escaped, the run ended): the bar goes with it
        if (!alive && !dead) { Show(false); return; }
        if (max <= 0f || (!alive && !shown)) { Show(false); return; }
        Place();
        float fraction = total / max;
        current = Current(fraction);
        if (total > .01f) colour = crystal > 0f ? EnemyHpBar.Crystal : blue > 0f ? EnemyHpBar.Blue : WorldCue.Body(world);
        bool broke = false;
        for (int i = 0; i < Sections; i++)
        {
            var s = sections[i];
            float amount = Fill(i, fraction);
            if (s.amount > 0f && amount <= 0f) { StartBreak(s); broke = true; }
            else if (amount > 0f && s.age >= 0f) { s.age = -1f; HideBreak(s); }
            s.amount = amount;
        }
        up = this;
        Show(true);
        Draw();
        if (broke) GateAudio.Play("gate_crack");
    }

    // The screen and the HUD on it decide where it sits: worked out again only when they change.
    void Place()
    {
        var f = PlayField.Live;
        int w = ScreenInfo.Width, h = ScreenInfo.Height;
        if (f.bottom == keyBottom && f.top == keyTop && f.bandBottom == keyBand && w == keyW && h == keyH) return;
        keyBottom = f.bottom; keyTop = f.top; keyBand = f.bandBottom; keyW = w; keyH = h;

        float ppu = f.Height > 0f ? h / f.Height : 100f;
        var screen = new Vector2(w, h);
        Rect safe = ScreenInfo.SafeArea;
        Rect readout = PlayField.ReadoutRect(screen, safe);
        Rect actions = default(Rect), drones = default(Rect);
        if (readout.height > 0f)
        {
            var cutouts = ScreenInfo.Overridden ? ScreenInfo.Cutouts : TopBand.CutoutsFor(safe, screen);
            var band = TopBand.FrameFor(safe, screen, BossRails.InnerEdge, cutouts);
            actions = PauseQuickActions.ScreenRectFor(band, screen);
            drones = PauseQuickActions.DronesRect(band, screen);
        }
        Rect r = ComputeRect(safe, screen, readout, actions, ppu, drones);
        screenRect = r; up = this;
        float left = (r.xMin - w * .5f) / ppu, width = r.width / ppu, height = r.height / ppu;
        float y = f.bottom + r.center.y / ppu;
        root.position = new Vector3(0f, y, 0f);
        LastWidth = width;
        LastCentre = new Vector3(left + width * .5f, y, 0f);

        float each = (width - Gap * (Sections - 1)) / Sections;
        float inner = each - 2f * Frame;
        for (int i = 0; i < Sections; i++)
        {
            var s = sections[i];
            s.outer = each;
            s.left = left + i * (each + Gap) + Frame - Bleed;
            s.width = inner + 2f * Bleed;
            s.centre = new Vector2(s.left + s.width * .5f, 0f);
            s.frame.transform.localPosition = s.centre;
            s.frame.size = new Vector2(each, height);
            s.frame.transform.localScale = s.flash.transform.localScale = Vector3.one;
            Box(s.socket, s.left, 0f, s.width, InnerHeight + 2f * Bleed);
            // the crack an empty socket was left with: through the dark inside and on through the metal
            float rail = (InnerHeight + Frame) * .5f;
            Crack(s.crackA, new Vector2(s.centre.x - inner * .08f, 0f), InnerHeight * 1.05f, InnerHeight * .16f, 58f);
            Crack(s.crackB, new Vector2(s.centre.x + inner * .1f, 0f), InnerHeight * .75f, InnerHeight * .14f, -46f);
            Crack(s.crackTop, new Vector2(s.centre.x - inner * .01f, rail), Frame * 1.6f, Frame * .3f, 64f);
            Crack(s.crackBottom, new Vector2(s.centre.x + inner * .03f, -rail), Frame * 1.6f, Frame * .3f, 112f);
        }
    }

    static void Crack(SpriteRenderer sr, Vector2 centre, float length, float thickness, float angle)
    {
        var q = Quaternion.Euler(0f, 0f, angle);
        sr.transform.localRotation = q;
        sr.transform.localPosition = (Vector3)centre - q * new Vector3(length * .5f, 0f, 0f);
        sr.transform.localScale = new Vector3(length, thickness, 1f);
    }

    void Show(bool on)
    {
        if (!on)
        {
            enabled = false;
            for (int i = 0; i < Sections; i++) if (sections[i] != null) sections[i].age = -1f;
        }
        shown = on;
        if (root != null) root.gameObject.SetActive(on);
    }

    void Draw()
    {
        float height = sections[0].socket.transform.localScale.y;
        for (int i = 0; i < Sections; i++)
        {
            var s = sections[i];
            bool full = s.amount > 0f;
            s.frame.enabled = s.socket.enabled = true;
            s.frame.color = full ? Color.white : EmptyFrameTint;
            s.crackA.enabled = s.crackB.enabled = s.crackTop.enabled = s.crackBottom.enabled = !full;
            s.fill.enabled = s.shine.enabled = full;
            if (!full) continue;
            float w = s.width * s.amount;
            Box(s.fill, s.left, 0f, w, height);
            Box(s.shine, s.left, height * .3f, w, height * .24f);
            Color c = colour;
            if (i != current) { c.r *= Dim; c.g *= Dim; c.b *= Dim; }
            s.fill.color = c;
            s.shine.enabled = i == current;
        }
    }

    // ---- the break -----------------------------------------------------------

    void StartBreak(Section s)
    {
        s.age = 0f;
        BreaksStarted++;
        enabled = true;
        DrawBreak(s);
    }

    static void HideBreak(Section s)
    {
        s.frame.transform.localPosition = s.centre;
        s.flash.enabled = false;
        s.burst.enabled = false;
        for (int k = 0; k < Shards; k++) s.shards[k].enabled = false;
    }

    void Update() { Step(Mathf.Min(Time.unscaledDeltaTime, .1f)); }

    // One frame of whatever is breaking (tests and captures call it).
    public void Step(float dt)
    {
        bool any = false;
        for (int i = 0; i < Sections; i++)
        {
            var s = sections[i];
            if (s.age < 0f) continue;
            s.age += dt;
            if (s.age >= BreakSeconds) { s.age = -1f; HideBreak(s); continue; }
            DrawBreak(s);
            any = true;
        }
        if (any) return;
        enabled = false;
        if (current < 0) Show(false);   // the last section has broken: nothing left to show
    }

    void DrawBreak(Section s)
    {
        float k = s.age / BreakSeconds;

        // the socket jolts, and a ghost of its frame jumps off it
        float jolt = Mathf.Max(0f, 1f - s.age / (FlashSeconds * 1.5f));
        s.frame.transform.localPosition = new Vector3(s.centre.x + Mathf.Sin(s.age * 95f) * .035f * jolt, 0f, 0f);
        float flash = 1f - s.age / FlashSeconds;
        s.flash.enabled = flash > 0f;
        if (s.flash.enabled)
        {
            float grow = (1f - flash) * Height * .5f;
            s.flash.transform.localPosition = s.centre;
            s.flash.size = new Vector2(s.outer + 2f * grow, Height + 2f * grow);
            s.flash.color = new Color(1f, 1f, 1f, flash);
        }

        // the frame's rails come apart in thirds: the pieces fly off, turn and fall
        float cw = s.outer / 3f, rail = (InnerHeight + Frame) * .5f;
        for (int n = 0; n < Shards; n++)
        {
            int col = n % 3, row = n / 3;
            var sr = s.shards[n];
            if (sr.sprite == null) continue;
            sr.enabled = true;
            float vx = (col - 1) * .9f + (row == 0 ? -.15f : .2f);
            float vy = (row == 0 ? .2f : .9f) + (col == 1 ? .35f : 0f);
            float t = s.age;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, (col - 1 + (row == 0 ? -.5f : .5f)) * -220f * t);
            sr.transform.localPosition = new Vector3(s.centre.x + cw * (col - 1) + vx * t, (row == 0 ? -rail : rail) + vy * t - 3.2f * t * t, 0f);
            float shrink = 1f - .4f * k;
            sr.transform.localScale = new Vector3(cw * .85f / sr.sprite.bounds.size.x * shrink, 1.5f * shrink, 1f);
            sr.color = new Color(1f, 1f, 1f, 1f - k * k);
        }

        // the boss's own impact burst over it
        float age = s.age / BossImpact.BurstSeconds;
        var cell = age < 1f && !string.IsNullOrEmpty(artKey) ? BossImpact.Cell(artKey, BossImpact.BurstCell(s.age)) : null;
        s.burst.enabled = cell != null;
        if (cell == null) return;
        s.burst.sprite = cell;
        float size = BurstSize / Mathf.Max(.01f, cell.bounds.size.x);
        s.burst.transform.localPosition = new Vector3(s.centre.x, 0f, 0f);
        s.burst.transform.localScale = new Vector3(size, size, 1f);
    }

    void OnDestroy()
    {
        if (root != null) BossUtil.Kill(root.gameObject);
        root = null;
        if (frameSprite != null) BossUtil.Kill(frameSprite);
        for (int n = 0; n < Shards; n++) if (chunkSprites[n] != null) BossUtil.Kill(chunkSprites[n]);
        shown = false;
    }
}
