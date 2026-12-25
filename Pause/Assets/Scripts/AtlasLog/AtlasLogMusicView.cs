using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The MUSIC tab of the atlas log: a header strip (what is playing, a STOP button) above one scrolling list of track cards. A card
// shows the track's name and kind; tapping an unlocked card plays it (tap again to stop) and the playing card reads NOW
// PLAYING with a red edge and a STOP chip. An unheard track reads "???" and does nothing. Playback and the menu-music ducking
// live in AtlasLogMusicPlayer; the panel stops it whenever the tab or the atlas log is left.
public sealed class AtlasLogMusicView
{
    // The cx_card 9-slice border is 28 canvas units (56 px at 200 ppu under a 100 ppu canvas):
    // text must start past it, plus a breathing gap, or it sits on the card's outline.
    public const float CardBorder = 28f;
    public const float PadX = 12f, PadY = 8f;
    public const float InsetX = CardBorder + PadX, InsetY = CardBorder + PadY;
    public const float StripHeight = 128f, StripGap = 12f;
    public const float RowHeight = 132f, RowGap = 12f;
    public const float StopWidth = 200f;
    public const string LockedHint = "Not heard yet.  Keep flying.";
    public const string IdleLine = "Tap a track to listen.";
    public const string SoundOffLine = "Sound is off in Settings.";

    sealed class Row
    {
        public RectTransform rt;
        public Image frame, edge, chip, newDot;
        public Text title, sub, chipLabel;
        public Button button;
        public AtlasLogTrack track;
    }

    readonly AtlasLogPanel panel;
    readonly Font font;
    RectTransform root;
    public float TopEdge { get { return root.anchoredPosition.y + root.sizeDelta.y * .5f; } }
    CanvasGroup rootGroup;
    RectTransform strip;
    Text stripCount, stripLine;
    Image stopFrame;
    Text stopLabel;
    Button stopButton;
    RectTransform grid, viewport, content;
    ScrollRect scroll;
    Row[] rows;
    int shownCount;
    Rect body, stripRect, listRect;

    public AtlasLogMusicView(AtlasLogPanel panel, RectTransform parent, Font font)
    {
        this.panel = panel;
        this.font = font;
        Build(parent);
    }

    // ---- accessors for the tests ----
    public bool Active { get { return root.gameObject.activeSelf; } }
    public int VisibleRows { get { return shownCount; } }
    public AtlasLogTrack RowTrack(int i) { return rows[i].track; }
    public Button RowButton(int i) { return rows[i].button; }
    public Text RowTitle(int i) { return rows[i].title; }
    public Text RowSub(int i) { return rows[i].sub; }
    public Text RowChip(int i) { return rows[i].chipLabel; }
    public Image RowEdge(int i) { return rows[i].edge; }
    public Image RowNewDot(int i) { return rows[i].newDot; }
    public RectTransform RowRect(int i) { return rows[i].rt; }
    public int RowIndexOf(string id)
    {
        for (int i = 0; i < shownCount; i++) if (rows[i].track.id == id) return i;
        return -1;
    }
    readonly AtlasLogGlide glide = new AtlasLogGlide();
    // Smooth-scrolls so the track's row is at the top of the list.
    public void GlideToTrack(string id)
    {
        int i = RowIndexOf(id);
        if (i < 0) return;
        scroll.StopMovement();
        glide.Start(content, AtlasLogGlide.TargetY(-rows[i].rt.anchoredPosition.y, 0f, Mathf.Max(0f, content.sizeDelta.y - viewport.rect.height)));
    }
    public Button StopButton { get { return stopButton; } }
    public Text StripCount { get { return stripCount; } }
    public Text StripLine { get { return stripLine; } }
    public RectTransform StripRect { get { return strip; } }
    public Rect ListRect { get { return listRect; } }
    public Rect StripRectLocal { get { return stripRect; } }
    public float ContentHeight { get { return content.sizeDelta.y; } }
    public RectTransform Viewport { get { return viewport; } }

    void Build(RectTransform parent)
    {
        root = AtlasLogUi.NewRect("Music", parent);
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();

        strip = AtlasLogUi.NewRect("Strip", root);
        var frame = AtlasLogUi.NewImage("Frame", strip, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        AtlasLogUi.Stretch(frame.rectTransform);
        var edge = AtlasLogUi.NewImage("Edge", strip, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Accent, true);
        AtlasLogUi.Stretch(edge.rectTransform);
        stripCount = Label("Count", strip, 30, 16, AtlasLogUi.Title, TextAnchor.MiddleLeft, 2f);
        stripLine = Label("Line", strip, 18, 11, AtlasLogUi.Body, TextAnchor.MiddleLeft, 1.5f);

        stopFrame = AtlasLogUi.NewImage("Stop", strip, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.SelectFill, true);
        stopFrame.raycastTarget = true;
        stopFrame.raycastPadding = new Vector4(-12f, -12f, -12f, -12f);
        stopButton = stopFrame.gameObject.AddComponent<Button>();
        stopButton.transition = Selectable.Transition.None;
        stopButton.targetGraphic = stopFrame;
        stopButton.onClick.AddListener(AtlasLogMusicPlayer.Stop);
        stopLabel = Label("Label", stopFrame.rectTransform, 24, 13, AtlasLogUi.Body, TextAnchor.MiddleCenter, 2f);
        AtlasLogUi.Stretch(stopLabel.rectTransform);
        stopLabel.text = "STOP";

        var go = new GameObject("Grid", typeof(RectTransform), typeof(ScrollRect));
        go.transform.SetParent(root, false);
        grid = (RectTransform)go.transform;
        viewport = AtlasLogUi.NewRect("Viewport", grid);
        AtlasLogUi.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        content = AtlasLogUi.NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        scroll = go.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.inertia = true;
        scroll.scrollSensitivity = 30f;

        rows = new Row[AtlasLogMusic.All.Count];
        for (int i = 0; i < rows.Length; i++) rows[i] = BuildRow(i);
        root.gameObject.SetActive(false);
    }

    Text Label(string name, Transform parent, int size, int min, Color color, TextAnchor anchor, float outline)
    {
        var t = AtlasLogUi.NewText(name, parent, font, "", size, color, anchor);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        OneSizeText.Apply(t, min, size);
        AtlasLogUi.AddOutline(t.gameObject, AtlasLogUi.Ink, outline);
        return t;
    }

    Row BuildRow(int index)
    {
        var r = new Row();
        r.frame = AtlasLogUi.NewImage("Row" + index, content, AtlasLogUi.AtlasLogSprite("cx_card"), Color.white, true);
        r.frame.raycastTarget = true;
        r.rt = r.frame.rectTransform;
        r.button = r.frame.gameObject.AddComponent<Button>();
        r.button.targetGraphic = r.frame;
        var colors = r.button.colors;
        colors.pressedColor = AtlasLogUi.Select;
        colors.highlightedColor = Color.white;
        colors.fadeDuration = .08f;
        r.button.colors = colors;
        r.button.onClick.AddListener(() => OnRowClicked(index));
        r.edge = AtlasLogUi.NewImage("Edge", r.rt, AtlasLogUi.AtlasLogSprite("cx_card_edge"), AtlasLogUi.Locked, true);
        AtlasLogUi.Stretch(r.edge.rectTransform);
        r.title = Label("Title", r.rt, 28, 14, AtlasLogUi.Body, TextAnchor.MiddleLeft, 2f);
        r.sub = Label("Sub", r.rt, 18, 10, AtlasLogUi.Muted, TextAnchor.MiddleLeft, 1.5f);
        r.chip = AtlasLogUi.NewImage("Chip", r.rt, AtlasLogUi.AtlasLogSprite("cx_tab"), AtlasLogUi.Accent, true);
        r.chipLabel = Label("Label", r.chip.rectTransform, 22, 12, AtlasLogUi.Ink, TextAnchor.MiddleCenter, 0f);
        AtlasLogUi.Stretch(r.chipLabel.rectTransform);
        var o = r.chipLabel.GetComponent<Outline>();
        if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }   // (edit-mode builds: the screen-fit tests)
        r.newDot = AtlasLogPanel.NewDot(r.rt, new Vector2(-AtlasLogPanel.NewDotInset, -AtlasLogPanel.NewDotInset), true);
        return r;
    }

    // ---------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------

    public void ApplyLayout(Rect bodyRect, AtlasLogPanel.Layout l)
    {
        body = bodyRect;
        AtlasLogUi.Place(root, bodyRect);
        float w = bodyRect.width, h = bodyRect.height;
        stripRect = new Rect(-w * .5f, h * .5f - StripHeight, w, StripHeight);
        listRect = Rect.MinMaxRect(-w * .5f, -h * .5f, w * .5f, stripRect.yMin - StripGap);
        AtlasLogUi.Place(strip, stripRect);
        float btnW = Mathf.Min(StopWidth, w * .34f), btnH = StripHeight - 2f * InsetY;
        AtlasLogUi.Place(stopFrame.rectTransform, AtlasLogUi.Centered(w * .5f - InsetX - btnW * .5f, 0f, btnW, btnH));
        float textW = w - btnW - InsetX * 2f - 12f;
        float lineH = StripHeight * .5f - InsetY - 2f;
        AtlasLogUi.Place(stripCount.rectTransform, new Rect(-w * .5f + InsetX, 2f, textW, lineH));
        AtlasLogUi.Place(stripLine.rectTransform, new Rect(-w * .5f + InsetX, -2f - lineH, textW, lineH));
        AtlasLogUi.Place(grid, listRect);
        LayoutRows();
    }

    void LayoutRows()
    {
        if (rows == null) return;
        float w = listRect.width - 2f * AtlasLogPanel.GridInset;
        float y = 0f;
        for (int i = 0; i < shownCount; i++)
        {
            var r = rows[i];
            r.rt.anchorMin = r.rt.anchorMax = new Vector2(.5f, 1f);
            r.rt.pivot = new Vector2(.5f, 1f);
            r.rt.anchoredPosition = new Vector2(0f, -y);
            r.rt.sizeDelta = new Vector2(w, RowHeight);
            float chipW = Mathf.Min(170f, w * .26f), chipH = RowHeight - 2f * InsetY;
            AtlasLogUi.Place(r.chip.rectTransform, AtlasLogUi.Centered(w * .5f - InsetX - chipW * .5f, 0f, chipW, chipH));
            float textW = w - chipW - InsetX * 2f - 12f;
            float left = -w * .5f + InsetX;
            float lineH = RowHeight * .5f - InsetY - 2f;
            AtlasLogUi.Place(r.title.rectTransform, new Rect(left, 2f, textW, lineH));
            AtlasLogUi.Place(r.sub.rectTransform, new Rect(left, -2f - lineH, textW, lineH));
            y += RowHeight + RowGap;
        }
        float total = Mathf.Max(0f, y - RowGap) + 8f;
        content.sizeDelta = new Vector2(0f, total);
    }

    // ---------------------------------------------------------------------
    // State
    // ---------------------------------------------------------------------

    public void Show()
    {
        root.gameObject.SetActive(true);
        shownCount = 0;
        foreach (var t in AtlasLogMusic.All)
        {
            if (!AtlasLogMusic.IsListed(t) || shownCount >= rows.Length) continue;
            rows[shownCount++].track = t;
        }
        for (int i = 0; i < rows.Length; i++) rows[i].rt.gameObject.SetActive(i < shownCount);
        LayoutRows();
        scroll.velocity = Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        Paint();
        AtlasLogMusicPlayer.Changed -= Paint;
        AtlasLogMusicPlayer.Changed += Paint;
    }

    public void Hide()
    {
        AtlasLogMusicPlayer.Changed -= Paint;
        AtlasLogMusicPlayer.Stop();
        root.gameObject.SetActive(false);
    }

    public void SetFade(float alpha) { rootGroup.alpha = alpha; }

    // The yellow dot on every heard track whose star dust still waits for COLLECT (the same dot the entry cards wear).
    public void PaintDots()
    {
        if (rows == null) return;
        for (int i = 0; i < rows.Length; i++)
            rows[i].newDot.gameObject.SetActive(i < shownCount && rows[i].track != null && AtlasLogMusic.IsUnlocked(rows[i].track) && AtlasLog.IsSongPending(rows[i].track.id));
    }

    public void SizeDots(float d)
    {
        if (rows != null) foreach (var r in rows) if (r != null && r.newDot != null) r.newDot.rectTransform.sizeDelta = new Vector2(d, d);
    }

    public void FinishGlide() { glide.Finish(content); }

    public void Tick()
    {
        glide.Tick(content);
        AtlasLogMusicPlayer.Tick();
    }

    // Repaints every row, the strip and the STOP button from the unlock state and the player.
    public void Paint()
    {
        // Still subscribed after the atlas log went with its scene (the tab was
        // open, so Hide never ran): the player's Stop on the scene load fires
        // Changed and this would touch a destroyed root. Let go instead.
        if (root == null) { AtlasLogMusicPlayer.Changed -= Paint; return; }
        if (rows == null || !root.gameObject.activeSelf) return;
        string now = AtlasLogMusicPlayer.NowPlaying;
        for (int i = 0; i < shownCount; i++)
        {
            var r = rows[i];
            bool unlocked = AtlasLogMusic.IsUnlocked(r.track);
            bool playing = unlocked && r.track.id == now;
            r.title.text = AtlasLogMusic.DisplayTitle(r.track);
            r.title.color = unlocked ? AtlasLogUi.Body : AtlasLogUi.Muted;
            r.sub.text = !unlocked ? LockedHint : playing ? "NOW PLAYING" : r.track.kind;
            r.sub.color = playing ? AtlasLogUi.Title : AtlasLogUi.Muted;
            r.edge.color = playing ? AtlasLogUi.Select : unlocked ? AtlasLogUi.Accent : AtlasLogUi.Locked;
            r.frame.color = unlocked ? Color.white : new Color(.7f, .7f, .8f, 1f);
            r.chip.gameObject.SetActive(unlocked);
            r.chip.color = playing ? AtlasLogUi.SelectFill : AtlasLogUi.Accent;
            r.chipLabel.text = playing ? "STOP" : "PLAY";
            r.chipLabel.color = playing ? AtlasLogUi.Body : AtlasLogUi.Ink;
            r.button.interactable = unlocked;
        }
        stripCount.text = now != null
            ? "NOW PLAYING"
            : AtlasLogMusic.UnlockedCount + " / " + AtlasLogMusic.ListedCount + "  HEARD";
        var t = now != null ? AtlasLogMusic.Find(now) : null;
        stripLine.text = t != null ? t.title + "  -  " + t.kind
                       : SoundSettings.Muted ? SoundOffLine : IdleLine;
        stopButton.interactable = now != null;
        stopFrame.color = now != null ? AtlasLogUi.SelectFill : AtlasLogUi.Locked;
        stopLabel.color = now != null ? AtlasLogUi.Body : AtlasLogUi.Muted;
        PaintDots();
    }

    void OnRowClicked(int index)
    {
        var t = rows[index].track;
        if (t == null || !AtlasLogMusic.IsUnlocked(t)) return;
        if (AtlasLogMusicPlayer.NowPlaying == t.id) AtlasLogMusicPlayer.Stop();
        else AtlasLogMusicPlayer.Play(t.id);
    }
}
