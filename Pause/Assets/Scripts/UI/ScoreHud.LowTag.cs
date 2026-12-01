using UnityEngine;
using UnityEngine.UI;

// THE LOW-PASS PLATE (docs/altitude-change.md): while the altitude change's low pass pays its score bonus (RunScore.LowBonus
// > 1) the SCORE row reads what every point is worth, in amber: "x3.5 LOW" with a x2 streak carried into the dive (the two
// ADD, ScoreMultiplier.FactorFor: x2 + x1.5), "x1.5 LOW" without one. A heart lost down low ends the x2: the plate drops to
// "x1.5 LOW" with a small punch. After the climb the x2 plate (ScoreX2Cue) is back if the streak is still held.
//
// WHERE (user: "on low altitude you cannot get 2x for max speed so replacing that spot makes most sense"): in the x2 plate's
// slot, just past the score figure. The streak cannot build down low, so ScoreX2Cue hides its own plate while this shows:
// the two never appear together. It is a child of a row Text (no layout element): the panel and its rows never move or resize.
//   1. the SCORE row at 19 units (the rows' own type), where it fits with its punch before the kill-chain badge;
//   2. else the SCORE row at 17 units, where that is still >= 7 pt / dp on this screen (every phone; not a dense cover
//      screen or a small desktop window, which go straight to 3);
//   3. else, as the NEW tag drops a line when its row is full, the line below that has room: the PAUSES row's right end (the
//      LOOP badge's column; LOOP n yields for the pass -- the loop cannot change down low), at 19 units.
// The NEW tag (PlaceNewTag) sits right of it when there is room, else takes its own drop spot on the SPEED row.
// It punches in when the bonus starts (LowTagPunchInline on the SCORE row, whose slot is tight; LowTagPunch on the PAUSES row)
// and blinks out when it ends. Unscaled time, like the rest of the HUD; nothing is formatted while the factor holds.
public partial class ScoreHud
{
    public const string LowTagName = "LowTag";
    public const int LowTagFontSize = 19;          // the rows' own type
    public const int LowTagSmallFontSize = 17;     // a full SCORE row: one step down, never under
    public const float LowTagHeightUnits = 26f;
    public const float LowTagPunchInline = 1.16f;  // the SCORE row's slot holds this pose (the plate grows rightwards)
    public const float LowTagPunch = 1.4f;         // the PAUSES row's right end holds this one (it grows leftwards)
    public const float LowTagChangePunch = 1.16f;  // x3.5 -> x1.5 when a heart ends the x2

    public enum LowTagSpot { None, ScoreRow, ScoreRowSmall, PausesRow }

    public struct LowTagFit
    {
        public LowTagSpot spot;
        public int size;
        public float x;       // row units: the left edge on the SCORE row, the right edge on the PAUSES row
        public float width;   // at rest
        public float punch;   // the biggest pose the spot holds

        // The slot in row units (x from the row's left edge), its punch included.
        public float SlotMin { get { return spot == LowTagSpot.PausesRow ? x - width * punch : x; } }
        public float SlotMax { get { return spot == LowTagSpot.PausesRow ? x : x + width * punch; } }
        public bool OnScoreRow { get { return spot == LowTagSpot.ScoreRow || spot == LowTagSpot.ScoreRowSmall; } }
    }

    Text lowTag;
    float lowTagAt = -1f, lowTagPunchBig = 1f;
    float lowTagShown = 1f;                 // the factor on the plate (1: none)
    float lowTagWidth19, lowTagWidth17;     // the label's width at each size, measured when it changes
    LowTagFit lowFit;
    string lowMeasuredScore, lowMeasuredChain, lowMeasuredPauses;
    Text pausesRow;

    public Text LowTag { get { return lowTag; } }
    public LowTagFit LowTagPlacement { get { return lowFit; } }

    // "x3.5 LOW" / "x1.5 LOW" for the combined factor; "" at x1.
    public static string LowTagLabel(float factor)
    {
        return factor > 1f ? "x" + factor.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " LOW" : "";
    }

    // The factor the plate shows right now: the streak and the pass added, or 1 outside the pass.
    public static float LowTagFactor()
    {
        float low = RunScore.LowBonus;
        return low > 1f ? ScoreMultiplier.FactorWith(low) : 1f;
    }

    // ---- placement (pure, row units) ----

    // `rowWidth`: the rows' width; `scoreWidth`: the SCORE row's text; `chainWidth`: the kill-chain badge's text (0: no chain);
    // `width19` / `width17`: the label at each size; `pausesWidth`: the PAUSES row's text.
    // `smallReadable`: 17 units is still >= UiScale.MinTextPt on this screen (SmallTypeReadable); where it is not (a dense cover
    // screen, a small desktop window) the SCORE row never steps down: a full row drops the plate a line at 19 instead.
    public static LowTagFit FitLowTag(float rowWidth, float scoreWidth, float chainWidth, float width19, float width17, float pausesWidth)
    {
        return FitLowTag(rowWidth, scoreWidth, chainWidth, width19, width17, pausesWidth, true);
    }

    public static bool SmallTypeReadable(float pxPerUnit, float pxPerPoint)
    {
        return pxPerPoint <= 0f || LowTagSmallFontSize * pxPerUnit / pxPerPoint >= UiScale.MinTextPt;
    }

    public static LowTagFit FitLowTag(float rowWidth, float scoreWidth, float chainWidth, float width19, float width17, float pausesWidth, bool smallReadable)
    {
        float left = Mathf.Round(Mathf.Max(0f, scoreWidth) + ScoreX2Cue.PlateGap);
        float right = rowWidth - BadgeInset - (chainWidth > 0f ? chainWidth + NewTagGap : 0f);
        if (left + width19 * LowTagPunchInline <= right)
            return new LowTagFit { spot = LowTagSpot.ScoreRow, size = LowTagFontSize, x = left, width = width19, punch = LowTagPunchInline };
        if (smallReadable && left + width17 * LowTagPunchInline <= right)
            return new LowTagFit { spot = LowTagSpot.ScoreRowSmall, size = LowTagSmallFontSize, x = left, width = width17, punch = LowTagPunchInline };
        float end = rowWidth - BadgeInset;
        bool big = end - width19 * LowTagPunch >= pausesWidth + NewTagClear;
        return new LowTagFit { spot = LowTagSpot.PausesRow, size = big ? LowTagFontSize : LowTagSmallFontSize, x = end,
                               width = big ? width19 : width17, punch = big ? LowTagPunch : LowTagPunchInline };
    }

    // Is there room for the NEW tag (`newWidth`) on the SCORE row, right-aligned before the chain, past `left`?
    public static bool NewTagFits(float rowWidth, float left, float chainWidth, float newWidth)
    {
        float right = rowWidth - BadgeInset - (chainWidth > 0f ? chainWidth + NewTagGap : 0f);
        return right - newWidth >= left + NewTagClear;
    }

    // ---- live ----

    Text BuildLowTag()
    {
        var existing = scoreText.transform.Find(LowTagName);
        if (existing != null) return existing.GetComponent<Text>();
        var go = new GameObject(LowTagName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(scoreText.transform, false);
        var t = go.GetComponent<Text>();
        Style(t, font, LowTagFontSize, AkiraPalette.Amber, TextAnchor.MiddleLeft);
        t.text = "";
        return t;
    }

    float LabelWidth(int size)
    {
        lowTag.fontSize = size;
        return lowTag.preferredWidth;
    }

    // Each frame (Update), before CheckRecords places the NEW tag.
    public void TickLowTag(float now)
    {
        float factor = LowTagFactor();
        if (factor <= 1f)
        {
            if (lowTagShown > 1f) HideLowTag();
            return;
        }
        if (lowTag == null)
        {
            if (scoreText == null) return;
            lowTag = BuildLowTag();
        }
        bool force = false;
        if (factor != lowTagShown)
        {
            lowTagPunchBig = lowTagShown > 1f ? LowTagChangePunch : -1f;   // -1: the spot's own punch-in, set by PlaceLowTag
            lowTag.text = LowTagLabel(factor);
            lowTagWidth19 = LabelWidth(LowTagFontSize);
            lowTagWidth17 = LabelWidth(LowTagSmallFontSize);
            lowTagShown = factor;
            lowTagAt = now;
            lowTag.enabled = true;
            force = true;
        }
        PlaceLowTag(force);
        Punch(lowTag.rectTransform, now - lowTagAt, lowTagPunchBig > 0f ? lowTagPunchBig : 1f);
    }

    void HideLowTag()
    {
        lowTagShown = 1f;
        lowTagAt = -1f;
        lowFit = default(LowTagFit);
        if (lowTag != null) { lowTag.text = ""; lowTag.enabled = false; }
        if (loopBadge != null) loopBadge.enabled = true;
    }

    // Re-fit only when the score, the chain or the PAUSES row's text changed (or the label did).
    void PlaceLowTag(bool force)
    {
        if (pausesRow == null && scoreText.transform.parent != null)
        {
            var row = scoreText.transform.parent.Find(LoopRowName);
            if (row != null) pausesRow = row.GetComponent<Text>();
        }
        string score = scoreText.text, chain = chainText != null ? chainText.text : "", pauses = pausesRow != null ? pausesRow.text : "";
        if (!force && ReferenceEquals(score, lowMeasuredScore) && ReferenceEquals(chain, lowMeasuredChain) && ReferenceEquals(pauses, lowMeasuredPauses)) return;
        float rowW = scoreText.rectTransform.rect.width;
        if (rowW <= 0f) return;   // not laid out yet: next frame
        lowMeasuredScore = score; lowMeasuredChain = chain; lowMeasuredPauses = pauses;
        float chainW = string.IsNullOrEmpty(chain) ? 0f : chainText.preferredWidth;
        // px per row unit where the rows are drawn (the canvas scale x the panel's lane fit; the rows themselves never punch)
        var rows = scoreText.transform.parent;
        float unitPx = rows != null ? Mathf.Abs(rows.lossyScale.x) : 1f;
        bool small = !Application.isPlaying && !ScreenInfo.Overridden || SmallTypeReadable(unitPx, UiScale.PxPerPoint);
        var fit = FitLowTag(rowW, scoreText.preferredWidth, chainW, lowTagWidth19, lowTagWidth17, pausesRow != null ? pausesRow.preferredWidth : 0f, small);
        if (pausesRow == null && fit.spot == LowTagSpot.PausesRow) fit.spot = LowTagSpot.ScoreRowSmall;   // no PAUSES row: stay put
        bool moved = fit.spot != lowFit.spot || force;
        lowFit = fit;
        if (lowTagPunchBig < 0f) lowTagPunchBig = fit.punch;
        var rt = lowTag.rectTransform;
        lowTag.fontSize = fit.size;
        if (fit.OnScoreRow)
        {
            if (rt.parent != scoreText.transform) rt.SetParent(scoreText.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, .5f);
            lowTag.alignment = TextAnchor.MiddleLeft;
        }
        else
        {
            if (rt.parent != pausesRow.transform) rt.SetParent(pausesRow.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, .5f);
            lowTag.alignment = TextAnchor.MiddleRight;
        }
        rt.sizeDelta = new Vector2(fit.width, LowTagHeightUnits);
        rt.anchoredPosition = fit.OnScoreRow ? new Vector2(fit.x, 0f) : new Vector2(-BadgeInset, 0f);
        if (loopBadge != null) loopBadge.enabled = fit.OnScoreRow;   // LOOP n yields its column for the pass
        if (moved && newTag != null && !string.IsNullOrEmpty(newTag.text)) PlaceNewTag();
    }
}
