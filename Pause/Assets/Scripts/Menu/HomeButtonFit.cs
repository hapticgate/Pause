using UnityEngine;
using UnityEngine.UI;

// The home menu's buttons hug their own label: a button's plate (its pressed / highlight border) is as wide as
// its widest text plus a small, equal padding on each side, instead of every row sharing the width of the
// longest label. Sizes come from the text generator's preferred size (so they follow the font, the language
// and the canvas scale); a plate narrower than a finger keeps a larger invisible hit area (raycastPadding).
public static class HomeButtonFit
{
    // Padding between the text and the plate's edge, each side (canvas units). The plate's chamfer is 16 units.
    public const float PadX = 22f;
    // The least tappable width (canvas units), as a multiple of the row height: ~two touch rows.
    public const float MinTouchRows = 2f;

    static float PreferredWidth(Text t, int size)
    {
        var s = t.GetGenerationSettings(Vector2.zero);
        s.resizeTextForBestFit = false;
        s.fontSize = size;
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        return t.cachedTextGeneratorForLayout.GetPreferredWidth(t.text, s) / Mathf.Max(.01f, t.pixelsPerUnit);
    }

    static float PreferredHeight(Text t, int size)
    {
        var s = t.GetGenerationSettings(Vector2.zero);
        s.resizeTextForBestFit = false;
        s.fontSize = size;
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, s) / Mathf.Max(.01f, t.pixelsPerUnit);
    }

    // The widest an effect (outline / drop shadow) pushes the glyphs sideways.
    static float EffectReach(Text t)
    {
        float reach = 0f;
        foreach (var e in t.GetComponents<Shadow>())
            if (e.enabled) reach = Mathf.Max(reach, Mathf.Abs(e.effectDistance.x));
        return reach;
    }

    // ---- the label size, from one measured size ----------------------------------------------------------
    //
    // The labels used to best-fit (and HugWidth tried every size from the max down): each size tried asks the dynamic
    // font for the label's glyphs at that size times the canvas scale, all in one frame. Every device scale added its
    // own run of sizes to Orbitron-Bold's atlas until it overflowed 4096 ("Failed to update dynamic font", glyphs
    // dropped; ResponsiveLayoutTest's home@r-mac-900x1400). As for the cold open's sign (ColdOpen.SignSizeFor), the
    // text is measured once at one small size at scale 1 -- the same size on every device, and text extents scale
    // with the size -- and the label gets one fixed fontSize (no best-fit), checked at the size it will draw at.
    public const int MeasureSize = 32;

    // A label sized here keeps its allowed range in resizeTextMinSize / resizeTextMaxSize, with best-fit off.
    public static void SetRange(Text t, int min, int max)
    {
        if (t == null) return;
        t.resizeTextForBestFit = false;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = Mathf.Max(min, max);
        t.fontSize = Mathf.Clamp(t.fontSize, t.resizeTextMinSize, t.resizeTextMaxSize);
    }

    // The label's size range: its min / max (SetRange, or a legacy best-fit label), else its one fixed size.
    static void Range(Text t, out int low, out int top)
    {
        bool ranged = t.resizeTextForBestFit || (t.resizeTextMinSize > 0 && t.resizeTextMaxSize >= t.resizeTextMinSize);
        top = ranged ? Mathf.Max(t.resizeTextMaxSize, t.resizeTextMinSize) : t.fontSize;
        low = ranged ? t.resizeTextMinSize : top;
    }

    // One line's extent (canvas units) at `size` on a scale-1 canvas: the font is asked for MeasureSize only.
    static Vector2 MeasuredAt(Text t, int size)
    {
        var s = t.GetGenerationSettings(Vector2.zero);
        s.resizeTextForBestFit = false;
        s.scaleFactor = 1f;
        s.fontSize = size;
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        var gen = t.cachedTextGeneratorForLayout;
        return new Vector2(gen.GetPreferredWidth(t.text, s), gen.GetPreferredHeight(t.text, s));
    }

    static bool FitsAt(Text t, int size, float height, float width)
    {
        return PreferredHeight(t, size) <= height && PreferredWidth(t, size) <= width;
    }

    // The largest size in [low, top] whose one line fits `height` x `width` (canvas units), `low` when none does.
    public static int SizeFor(Text t, int low, int top, float height, float width)
    {
        if (top <= low) return low;
        var at = MeasuredAt(t, MeasureSize);
        float k = float.MaxValue;
        if (at.x > 0f) k = Mathf.Min(k, width * MeasureSize / at.x);
        if (at.y > 0f) k = Mathf.Min(k, height * MeasureSize / at.y);
        int size = k >= top ? top : Mathf.Clamp(Mathf.FloorToInt(k), low, top);
        // the estimate is within a size of the answer (glyph metrics round per pixel size): settle it at the drawn scale
        while (size > low && !FitsAt(t, size, height, width)) size--;
        while (size < top && FitsAt(t, size + 1, height, width)) size++;
        return size;
    }

    // The plate width (canvas units) that hugs `button`'s texts, never over `maxWidth`. Each label is also
    // given the size it will draw at (one line, no wrapping, no best-fit), so the plate and the text always agree.
    public static float HugWidth(RectTransform button, float rowHeight, float maxWidth)
    {
        float need = 0f;
        foreach (var t in button.GetComponentsInChildren<Text>(false))
        {
            if (string.IsNullOrEmpty(t.text) || t.font == null) continue;
            var r = t.rectTransform;
            float h = rowHeight * (r.anchorMax.y - r.anchorMin.y) + (r.offsetMax.y - r.offsetMin.y);
            int low, top;
            Range(t, out low, out top);
            float reach = EffectReach(t);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            int size = SizeFor(t, low, top, h, maxWidth - reach - 2f * PadX);
            if (t.resizeTextForBestFit)
            {
                // a legacy best-fit label: its range stays, the size becomes fixed
                t.resizeTextForBestFit = false;
                t.resizeTextMinSize = low;
                t.resizeTextMaxSize = top;
            }
            t.fontSize = size;
            need = Mathf.Max(need, PreferredWidth(t, size) + reach);
        }
        if (need <= 0f) return maxWidth;
        return Mathf.Min(maxWidth, Mathf.Ceil(need + 2f * PadX));
    }

    // The widest text inside `button`, as it will draw (canvas units, effects included): what the plate hugs.
    public static float WidestText(RectTransform button)
    {
        float w = 0f;
        foreach (var t in button.GetComponentsInChildren<Text>(false))
        {
            if (string.IsNullOrEmpty(t.text) || t.font == null) continue;
            int size = t.resizeTextForBestFit ? Mathf.Max(t.resizeTextMaxSize, t.resizeTextMinSize) : t.fontSize;
            w = Mathf.Max(w, PreferredWidth(t, size) + EffectReach(t));
        }
        return w;
    }

    // Widens the hit area (not the plate) up to a finger-sized width, by at most `maxSidePad` a side.
    public static void KeepTouchWidth(RectTransform button, float width, float rowHeight, float maxSidePad)
    {
        var graphic = button.GetComponent<Graphic>();
        var b = button.GetComponent<Button>();
        if (b != null && b.targetGraphic != null) graphic = b.targetGraphic;
        if (graphic == null) return;
        var p = graphic.raycastPadding;
        float side = Mathf.Max(-p.x, Mathf.Clamp((MinTouchRows * rowHeight - width) * .5f, 0f, maxSidePad));
        graphic.raycastPadding = new Vector4(-side, p.y, -side, p.w);
    }

    // The main column: each active row gets its hugging width as a layout width (the column's group centres it).
    public static void FitColumn(Transform panel, float maxWidth)
    {
        foreach (Transform child in panel)
        {
            if (!child.gameObject.activeSelf) continue;
            var element = child.GetComponent<LayoutElement>() ?? child.gameObject.AddComponent<LayoutElement>();
            float rowH = Mathf.Max(1f, element.preferredHeight);
            var rt = (RectTransform)child;
            float w = HugWidth(rt, rowH, maxWidth);
            element.minWidth = element.preferredWidth = w;
            element.flexibleWidth = 0f;
            KeepTouchWidth(rt, w, rowH, float.MaxValue);
        }
    }

    // One column row after its label changed on its own (a longer word, a language): re-hug it now, so a badge that rides the
    // word (the Codex button's) always has the whole word and its padding inside the plate. No-op for a row FitColumn never sized.
    public static void RefitRow(RectTransform button)
    {
        var element = button != null ? button.GetComponent<LayoutElement>() : null;
        var parent = button != null ? button.parent as RectTransform : null;
        if (element == null || parent == null || element.preferredWidth <= 0f) return;
        var canvas = button.GetComponentInParent<Canvas>();
        float canvasW = canvas != null ? ((RectTransform)canvas.rootCanvas.transform).rect.width : 0f;
        if (canvasW <= 0f) return;
        float rowH = Mathf.Max(1f, element.preferredHeight);
        float w = HugWidth(button, rowH, Mathf.Min(520f, canvasW * 0.78f));
        if (Mathf.Abs(w - element.preferredWidth) < .5f) return;
        element.minWidth = element.preferredWidth = w;
        KeepTouchWidth(button, w, rowH, float.MaxValue);
        LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
    }

    // A footer button (already placed): narrows about its centre to hug its text, never wider than placed.
    public static void FitFooter(string name, float rowHeight, float maxSidePad)
    {
        var go = SceneUtil.FindAny(name);
        var rt = go != null ? go.GetComponent<RectTransform>() : null;
        if (rt == null || !go.activeInHierarchy) return;
        float w = HugWidth(rt, rowHeight, rt.sizeDelta.x);
        rt.sizeDelta = new Vector2(Mathf.Min(rt.sizeDelta.x, w), rt.sizeDelta.y);
        KeepTouchWidth(rt, rt.sizeDelta.x, rowHeight, maxSidePad);
    }

    // Changes whenever any menu text changes (language, counters), so the layout can be redone.
    public static int TextStamp(Transform panel)
    {
        int h = 17;
        if (panel == null) return h;
        foreach (var t in panel.GetComponentsInChildren<Text>(false)) h = h * 31 + (t.text != null ? t.text.GetHashCode() : 0);
        return h;
    }
}
