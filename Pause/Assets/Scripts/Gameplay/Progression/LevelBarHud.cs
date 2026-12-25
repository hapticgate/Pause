using UnityEngine;
using UnityEngine.UI;

// THE LEVEL BAR on the score board (RunLevel.Active; docs/dust-levelup.md). It lives on the SPEED row, the board's
// middle row, so nothing is added to the board:
//
//   SPEED  46      LV 4      SPD x1.5
//   [=========-------------]              a slim gold bar along the TOP of the row, filling with the dust caught
//
// WHILE FLYING the board goes (ScoreHud.Fade) and these same three parts slide up with the hearts / pauses strip to
// sit as a thin second deck of the slim line: [LV 12][======----]. One set of parts, moved by ScoreHud.LineAmount, so
// pausing and flying never show two bars.
//
// The row's bottom strip belongs to the resume spool bar (ResumeSpeedRow) and the SCORE row's to the x2 streak
// (ScoreX2Cue). The LV plate sits between the speed figure and the SPD badge's column (ScoreHud.SpeedBadgeReserve).
// On a level-up the bar stays full and flashes bone for FlashSeconds while the plate punches, then drops to the
// overflow. Unscaled time: the HUD lives through a freeze. Redrawn only when RunLevel.Version changes.
public sealed class LevelBarHud : MonoBehaviour
{
    public const string BackName = "LevelBarBack", BarName = "LevelBar", PlateName = "LevelPlate";
    public const float BarTop = 1f, BarBottom = .85f;        // the row's top strip (the bottom one is 0 .. .16)
    public const float PlateWidth = 70f, PlateHeight = 20f, PlateGap = 6f;
    public const int LabelFontSize = 18;   // (7 pt on the narrowest phone, where the read-out is drawn smallest)
    public const float FlashSeconds = .6f;
    public const string GroupName = "LevelGroup";
    // the slim line's deck (units): its gap under the strip, the bar's height, the plate-to-bar gap, the narrowest it runs
    public const float LineGap = 3f, LineBarHeight = 9f, LineBarGap = 5f, LineMinWidth = 220f, LineEdge = 1.5f;

    static readonly Color BarColour = TagPalette.Reward;
    static readonly Color BackColour = AkiraPalette.WithAlpha(AkiraPalette.Indigo1, .9f);
    static readonly Color PlateColour = TagPalette.Reward;

    Image back, bar, plate;
    ScoreHud board;
    public const float ClearMargin = 3f;   // the bar's ends keep this inside the frame's clear inside (ScoreHud.BoardClear)
    Text label;
    int shownVersion = -1, shownLevel = -1;
    CanvasGroup group;
    Outline backEdge, plateEdge;
    float line, badgeWidth;
    Rect lineBar, linePlate;   // where the slim line puts them, in the group's local units
    bool wasFlashing, wasFlashingFill;
    float targetFill, lastNow;
    public const float CreepPerSecond = 1.2f;

    public Image Back { get { return back; } }
    public Image Bar { get { return bar; } }
    public Image Plate { get { return plate; } }
    public Text Label { get { return label; } }

    public static string LabelFor(int level) { return "LV " + level; }

    public static LevelBarHud Live { get; private set; }
    // THE UPGRADE QUEUE'S BADGE ("+N" and the shut chest): at the end of the slim line, which gives it the room.
    public UpgradeBadge Badge { get; private set; }

    // `board`: the read-out's ScoreHud (its BoardPanel carries the frame the bar must stay inside); null: the row's own width.
    public static LevelBarHud Attach(Text speedText, ScoreHud board = null)
    {
        if (speedText == null) return null;
        var hud = speedText.GetComponent<LevelBarHud>() ?? speedText.gameObject.AddComponent<LevelBarHud>();
        hud.board = board;
        hud.Init(speedText);
        Live = hud;
        return hud;
    }

    void Init(Text speedText)
    {
        if (plate != null) return;
        var holder = new GameObject(GroupName, typeof(RectTransform), typeof(CanvasGroup));
        holder.transform.SetParent(speedText.transform, false);
        var row = (RectTransform)holder.transform;
        row.anchorMin = Vector2.zero; row.anchorMax = Vector2.one; row.offsetMin = row.offsetMax = Vector2.zero;
        group = holder.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false; group.interactable = false;
        back = Strip(row, BackName, BackColour, 1f);
        bar = Strip(row, BarName, BarColour, 0f);
        var go = new GameObject(PlateName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(row, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, .5f);
        rt.pivot = new Vector2(1f, .5f);
        rt.sizeDelta = new Vector2(PlateWidth, PlateHeight);
        // right-aligned against the SPD badge's column
        rt.anchoredPosition = new Vector2(-(ScoreHud.SpeedBadgeReserve + PlateGap), -2f);
        plate = go.GetComponent<Image>();
        plate.color = PlateColour;
        plate.raycastTarget = false;
        var t = new GameObject("Label", typeof(RectTransform), typeof(Text));
        t.transform.SetParent(go.transform, false);
        var lrt = (RectTransform)t.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        label = t.GetComponent<Text>();
        if (speedText.font != null) label.font = speedText.font;
        label.fontSize = LabelFontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = AkiraPalette.Ink;
        backEdge = Edge(back); plateEdge = Edge(plate);
        Badge = new UpgradeBadge(row, label.font != null ? label.font : AtlasLogUi.FindFont());
        Refresh(Time.unscaledTime, true);
    }

    // The ink edge the bar and plate wear in the slim line (no board behind them there).
    static Outline Edge(Image img)
    {
        var o = img.gameObject.AddComponent<Outline>();
        o.effectColor = AkiraPalette.Ink;
        o.effectDistance = new Vector2(LineEdge, -LineEdge);
        o.enabled = false;
        return o;
    }

    // Where the slim line's deck sits: right under the hearts / pauses / ULT strip, from its left edge.
    void PlaceLine()
    {
        var strip = board != null ? board.StatusStrip : null;
        line = strip != null ? Mathf.SmoothStep(0f, 1f, board.LineAmount) : 0f;
        bool slim = line > 0f;
        if (group.ignoreParentGroups != slim) group.ignoreParentGroups = slim;
        if (backEdge.enabled != slim) { backEdge.enabled = slim; plateEdge.enabled = slim; }
        if (!slim) return;
        var own = (RectTransform)group.transform;
        Vector2 foot = own.InverseTransformPoint(strip.TransformPoint(new Vector3(strip.rect.xMin, strip.rect.yMin)));
        float width = Mathf.Max(LineMinWidth, board.StripRight);
        if (board.BoardPanel != null) width = Mathf.Min(width, board.BoardPanel.rect.width - 2f * ScoreHud.LineInset);
        float top = foot.y - LineGap;
        linePlate = new Rect(foot.x, top - PlateHeight, PlateWidth, PlateHeight);
        float reserve = badgeWidth > 0f ? badgeWidth + UpgradeBadge.Gap : 0f;
        lineBar = new Rect(linePlate.xMax + LineBarGap, linePlate.center.y - LineBarHeight * .5f,
                           Mathf.Max(0f, width - PlateWidth - LineBarGap - reserve), LineBarHeight);
    }

    // A flat strip along the row's top (crisp pixel edges, like the plate): the dark track, and the gold fill over it,
    // whose right edge is the fill (SetFill).
    Image Strip(Transform row, string name, Color colour, float fill)
    {
        var holder = new GameObject(name, typeof(RectTransform), typeof(Image));
        holder.transform.SetParent(row, false);
        var img = holder.GetComponent<Image>();
        img.raycastTarget = false;
        img.color = colour;
        SetFill(img, fill);
        return img;
    }

    // The strip spans the row, cut to the frame's clear inside less ClearMargin (and the right inset); `fill` 0..1 of that span.
    void SetFill(Image img, float fill)
    {
        var rt = img.rectTransform;
        var row = rt.parent as RectTransform;
        if (row == null) return;
        Rect r = row.rect;
        float left = r.xMin, right = r.xMax - ScoreHud.BadgeInset;
        if (board != null && board.BoardPanel != null && r.width > 1f)
        {
            Rect clear = ScoreHud.BoardClear(board.BoardPanel, row);
            if (clear.width > 8f) { left = Mathf.Max(left, clear.xMin + ClearMargin); right = Mathf.Min(right, clear.xMax - ClearMargin); }
        }
        float span = Mathf.Max(0f, right - left);
        float x0 = left, x1 = left + span, lift = 0f, drop = 0f;
        if (line > 0f)
        {
            x0 = Mathf.Lerp(x0, lineBar.xMin, line);
            x1 = Mathf.Lerp(x1, lineBar.xMax, line);
            lift = (lineBar.yMin - (r.yMin + BarBottom * r.height)) * line;
            drop = (lineBar.yMax - (r.yMin + BarTop * r.height)) * line;
        }
        rt.anchorMin = new Vector2(0f, BarBottom);
        rt.anchorMax = new Vector2(0f, BarTop);
        rt.pivot = new Vector2(0f, .5f);
        rt.offsetMin = new Vector2(x0 - r.xMin, lift);
        rt.offsetMax = new Vector2(x0 - r.xMin + (x1 - x0) * Mathf.Clamp01(fill), drop);
    }

    public float ShownFill { get; private set; }

    void LateUpdate() { Refresh(Time.unscaledTime, false); }

    public void Refresh(float now, bool force)
    {
        if (plate == null) return;
        float since = RunLevel.LevelledAt >= 0f ? now - RunLevel.LevelledAt : float.MaxValue;
        bool flashing = since >= 0f && since < FlashSeconds;
        if (force || RunLevel.Version != shownVersion || flashing != wasFlashing)
        {
            shownVersion = RunLevel.Version;
            wasFlashing = flashing;
            // the level-up: the bar stays FULL through the flash, then drops to what carried over
            targetFill = flashing ? 1f : RunLevel.Fill;
            // (a level-up snaps: full for the flash, then down to what carried over; a catch creeps)
            if (force || flashing != wasFlashingFill || targetFill < ShownFill) ShownFill = targetFill;
            wasFlashingFill = flashing;
            if (force || RunLevel.Level != shownLevel) { shownLevel = RunLevel.Level; label.text = LabelFor(shownLevel); }
        }
        // the bar CREEPS up to a catch instead of jumping (CreepPerSecond of the bar a second, unscaled)
        if (ShownFill < targetFill) ShownFill = Mathf.Min(targetFill, ShownFill + CreepPerSecond * Mathf.Max(0f, now - lastNow));
        lastNow = now;
        // (every frame: the row's width settles with the layout, the board can widen, and the line slides)
        badgeWidth = 0f;
        if (Badge != null)
        {
            // (a box still flying to its icon is not counted until it lands)
            int boxes = UpgradeQueue.Banking ? Mathf.Max(0, UpgradeQueue.Boxes - UpgradeQueueRunner.Flying) : 0;
            badgeWidth = Badge.Set(UpgradeQueue.Banking ? UpgradeQueue.CountOf(QueueKind.Level) : 0, boxes, boxes > 0 && UpgradeQueue.CountOf(QueueKind.Chest) == 0);
        }
        PlaceLine();
        var at = new Vector2(-(ScoreHud.SpeedBadgeReserve + PlateGap), -2f);
        if (line > 0f)
        {
            Rect r = ((RectTransform)group.transform).rect;
            // (the plate is anchored at the row's right middle, its pivot the same)
            at = Vector2.Lerp(at, new Vector2(linePlate.xMax - r.xMax, linePlate.center.y - r.center.y), line);
        }
        plate.rectTransform.anchoredPosition = at;
        if (Badge != null)
        {
            Vector2 end = line > 0f ? new Vector2(lineBar.xMax + UpgradeBadge.Gap, lineBar.center.y) - ((RectTransform)group.transform).rect.center : Vector2.zero;
            Badge.Place(end, line >= 1f, now);
        }
        SetFill(back, 1f);
        SetFill(bar, ShownFill);
        bar.color = flashing ? Color.Lerp(AkiraPalette.Bone, BarColour, since / FlashSeconds) : BarColour;
        float punch = flashing ? 1f + .25f * (1f - since / FlashSeconds) : 1f;
        plate.rectTransform.localScale = new Vector3(punch, punch, 1f);
    }
}
