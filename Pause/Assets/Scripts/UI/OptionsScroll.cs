using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The Options column (leaderboardS3) as a scroll list when the screen is too short to stack it.
//
// The rows are scene-authored / runtime-built centre-anchored buttons and sliders 100 units apart, from LEADERBOARD
// SETTINGS down to Tutorial, with BACK's empty foot under them. The rows keep their authored spacing; the column as a
// whole moves (see below). On a canvas too short for it -- a Z Flip cover screen at 2.6 px/dp is only ~800 units tall -- the rows sit in a viewport between
// the top safe edge and BACK and scroll, so no row is ever cut off or out of reach.
//
// The column is measured from the rows that actually show (developer mode adds a block of rows) and centred
// vertically in the free band between the BACK band / camera cutout and the safe bottom, on any aspect; when it is
// taller than that band its gaps close first (MinGapScale), and only then does it scroll.
public class OptionsScroll : MonoBehaviour
{
    public const string ViewportName = "OptionsViewport", ContentName = "OptionsContent";

    RectTransform parent, viewport, content;
    ScrollRect scroll;
    RectMask2D mask;
    Image catcher;
    readonly List<RectTransform> rows = new List<RectTransform>();
    readonly List<Vector2> authored = new List<Vector2>();
    bool scrolling, placed;

    public bool IsScrolling { get { return scrolling; } }
    public RectTransform Viewport { get { return viewport; } }

    public static OptionsScroll For(RectTransform canvasRect)
    {
        var s = canvasRect.GetComponent<OptionsScroll>();
        return s != null ? s : canvasRect.gameObject.AddComponent<OptionsScroll>();
    }

    // Where new rows are built: the canvas, never the scroll content (they are adopted into it on the next layout).
    public static Transform RowParent(GameObject template)
    {
        var p = template.transform.parent;
        return p != null && p.name == ContentName && p.parent != null && p.parent.parent != null ? p.parent.parent : p;
    }

    static bool IsRow(RectTransform rt, RectTransform back, float backAuthoredY)
    {
        if (rt == back || rt.name == ViewportName) return false;
        if (rt.GetComponent<BackButton>() != null) return false;   // the shared BACK stays top-left, out of the column
        if (rt.anchorMin != new Vector2(.5f, .5f) || rt.anchorMax != new Vector2(.5f, .5f)) return false;
        if (rt.anchoredPosition.y <= backAuthoredY || rt.sizeDelta.x > 700f) return false;
        if (rt.name.StartsWith("Leaderboard") && rt.name != LeaderboardSettingsOptions.RowName) return false;
        return rt.GetComponentInChildren<Selectable>(true) != null || rt.GetComponent<OptionsHeading>() != null;
    }

    void EnsureViewport(int siblingIndex)
    {
        if (viewport != null) return;
        var vgo = new GameObject(ViewportName, typeof(RectTransform));
        viewport = (RectTransform)vgo.transform;
        viewport.SetParent(parent, false);
        viewport.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
        viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(.5f, .5f);
        mask = vgo.AddComponent<RectMask2D>();
        catcher = vgo.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);
        catcher.raycastTarget = false;
        var cgo = new GameObject(ContentName, typeof(RectTransform));
        content = (RectTransform)cgo.transform;
        content.SetParent(viewport, false);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
        scroll = vgo.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        scroll.enabled = false;
        mask.enabled = false;
    }

    // How far the gaps between rows may shrink (x their authored size) before a column that still does not fit scrolls;
    // a gap never closes below MinGap units (rows are 102 apart with 88-unit buttons and 6-unit tap pads: their tap
    // rects stay apart). A column that would not fit even then keeps its authored gaps and scrolls.
    public const float MinGapScale = .5f, MinGap = 14f;

    // The column's centre (canvas units, centre origin) after the last layout, and the band it was centred in.
    public float ColumnCentre { get; private set; }
    public float AreaTop { get; private set; }
    public float AreaBottom { get; private set; }
    public float GapScale { get; private set; } = 1f;

    // Which rows show: a row switched on / off (developer mode) changes it, and the column is laid out again.
    public int ShownSignature()
    {
        int sig = rows.Count;
        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != null && rows[i].gameObject.activeSelf) sig = sig * 31 + i + 1;
        return sig;
    }

    // Picks up rows (also ones built later: developer rows, PRIVACY OPTIONS) and lays the column out.
    // safeTop: the highest y (canvas units, centre origin) a row may reach; lift: how far BACK was raised from where it
    // was authored; safeBottom: the lowest y a row may reach (NaN: the old floor, BACK's foot).
    //
    // The column is measured from the rows actually shown (developer mode on or off) and centred between safeTop and
    // the floor. A column taller than that space first closes its gaps (down to MinGapScale), then scrolls.
    public void Layout(RectTransform back, float backAuthoredY, float safeTop, float lift, float safeBottom = float.NaN)
    {
        parent = transform as RectTransform;
        if (parent == null || back == null) return;
        var adopt = new List<RectTransform>();
        int firstIndex = int.MaxValue;
        for (int i = 0; i < parent.childCount; i++)
        {
            var rt = parent.GetChild(i) as RectTransform;
            if (rt != null && IsRow(rt, back, backAuthoredY)) { adopt.Add(rt); firstIndex = Mathf.Min(firstIndex, i); }
        }
        if (adopt.Count > 0)
        {
            EnsureViewport(firstIndex == int.MaxValue ? parent.childCount : firstIndex);
            foreach (var rt in adopt)
            {
                rows.Add(rt);
                authored.Add(rt.anchoredPosition);
                rt.SetParent(content, false);
            }
        }
        if (rows.Count == 0 || viewport == null) return;

        // The shown rows, top first, merged into bands (rows side by side, or touching, share one band).
        var order = new List<int>();
        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != null && rows[i].gameObject.activeSelf) order.Add(i);
        if (order.Count == 0) return;
        order.Sort((a, b) => Top(b).CompareTo(Top(a)));
        var bandOf = new int[rows.Count];
        var bandTop = new List<float>();
        var bandBottom = new List<float>();
        foreach (int i in order)
        {
            int n = bandTop.Count;
            if (n > 0 && Top(i) > bandBottom[n - 1] + .5f)
            {
                bandBottom[n - 1] = Mathf.Min(bandBottom[n - 1], Bottom(i));
                bandOf[i] = n - 1;
            }
            else
            {
                bandTop.Add(Top(i));
                bandBottom.Add(Bottom(i));
                bandOf[i] = n;
            }
        }
        float heights = 0f;
        var gap = new float[bandTop.Count];
        for (int b = 0; b < bandTop.Count; b++)
        {
            heights += bandTop[b] - bandBottom[b];
            if (b > 0) gap[b] = Mathf.Max(0f, bandBottom[b - 1] - bandTop[b]);
        }

        float backTop = back.anchoredPosition.y + (1f - back.pivot.y) * back.rect.height;
        // The scene's BACK left the column (the shared BackButton, top-left): its foot is an empty slot, so the column
        // may use everything down to the safe bottom.
        bool emptyFoot = back.name == BackButton.FootName;
        float floor = emptyFoot ? (float.IsNaN(safeBottom) ? back.anchoredPosition.y - back.pivot.y * back.rect.height : safeBottom) : backTop;
        float vpTop = safeTop, vpBottom = floor;
        float avail = vpTop - vpBottom;

        // Close the gaps just enough to fit (never below MinGapScale / MinGap); if even that cannot fit, keep them.
        float k = 1f;
        if (heights + Gaps(gap, 1f) > avail)
        {
            if (heights + Gaps(gap, MinGapScale) > avail) k = 1f;
            else
            {
                float lo = MinGapScale, hi = 1f;
                for (int it = 0; it < 20; it++)
                {
                    float mid = (lo + hi) * .5f;
                    if (heights + Gaps(gap, mid) <= avail) lo = mid; else hi = mid;
                }
                k = lo;
            }
        }
        GapScale = k;
        // Each band moves up by the gap it lost above it (the top band stays put).
        var bandShift = new float[bandTop.Count];
        for (int b = 1; b < bandTop.Count; b++)
            bandShift[b] = bandShift[b - 1] + gap[b] - Closed(gap[b], k);
        var laid = new Vector2[rows.Count];
        float top = float.MinValue, bottom = float.MaxValue;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] == null) continue;
            bool shown = rows[i].gameObject.activeSelf;
            laid[i] = authored[i] + new Vector2(0f, shown ? bandShift[bandOf[i]] : 0f);
            if (!shown) continue;
            float h = rows[i].rect.height;
            top = Mathf.Max(top, laid[i].y + h * .5f);
            bottom = Mathf.Min(bottom, laid[i].y - h * .5f);
        }
        float cy = (top + bottom) * .5f, span = top - bottom;
        bool fits = span <= avail + .5f;
        bool nowScrolling = !fits && avail > 60f;

        float width = parent.rect.width;
        float vpCentre, columnCentre;
        if (nowScrolling)
        {
            viewport.sizeDelta = new Vector2(width, avail);
            vpCentre = (vpTop + vpBottom) * .5f;
            columnCentre = vpTop - span * .5f;                      // the first row at the top, the rest scroll
        }
        else
        {
            viewport.sizeDelta = new Vector2(width, parent.rect.height);
            vpCentre = 0f;
            columnCentre = fits ? (vpTop + vpBottom) * .5f : cy + lift;   // centred in the free band (or as authored)
        }
        viewport.anchoredPosition = new Vector2(0f, vpCentre);
        content.sizeDelta = new Vector2(width, span);
        content.anchoredPosition = new Vector2(0f, columnCentre - vpCentre);
        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != null) rows[i].anchoredPosition = laid[i] - new Vector2(0f, cy);

        ColumnCentre = columnCentre;
        AreaTop = vpTop;
        AreaBottom = vpBottom;
        scrolling = nowScrolling;
        scroll.enabled = nowScrolling;
        mask.enabled = nowScrolling;
        catcher.raycastTarget = nowScrolling;
        if (nowScrolling) scroll.StopMovement();
        placed = true;
    }

    static float Closed(float g, float k) { return Mathf.Max(g * k, Mathf.Min(g, MinGap)); }
    static float Gaps(float[] gap, float k)
    {
        float sum = 0f;
        for (int b = 1; b < gap.Length; b++) sum += Closed(gap[b], k);
        return sum;
    }

    float Top(int i) { return authored[i].y + rows[i].rect.height * .5f; }
    float Bottom(int i) { return authored[i].y - rows[i].rect.height * .5f; }
}
