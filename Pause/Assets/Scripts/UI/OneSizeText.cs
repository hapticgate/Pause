using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// A Text that shrinks to fit its box like best-fit, but at ONE size per layout.
//
// Why: best-fit (resizeTextForBestFit) makes the text generator try a run of sizes, each one asking the dynamic font
// for the text's glyphs at that size times the canvas scale. Every device scale adds its own run to the shared
// Orbitron-Bold atlas until it overflows 4096 ("Failed to update dynamic font ... do not fit onto a single texture"):
// glyphs dropped, and under the CI's software GL the rebuild corrupted the heap (ResponsiveLayoutTest's crashes on
// home and the game scene). As for the cold open's sign (ColdOpen.SignSizeFor) and the home rows
// (HomeButtonFit.SizeFor): the text is measured once at MeasureSize on a scale-1 canvas (the same size on every
// device; text extents scale with the size), the fitting size is worked out from that (word wrap included), confirmed
// at the size it will draw at, and set as the Text's fontSize. Best-fit stays off.
//
// The allowed range lives where best-fit kept it: the Text's resizeTextMinSize / resizeTextMaxSize, so a check that
// reads the floor still finds it, and fontSize (what draws) is never under the min. The fit is what best-fit's was,
// with the text kept inside its box: every line (and, wrapped, every word) within the width, all lines within the height.
// Re-fits when the text, its rect, the canvas scale or the range change (a layout controller on the Text).
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Text))]
public class OneSizeText : MonoBehaviour, ILayoutSelfController, ICanvasElement
{
    public const int MeasureSize = 32;

    Text text;
    string fitKey;
    int fitted;
    bool queued;

    public Text Target { get { if (text == null) text = GetComponent<Text>(); return text; } }

    // Use in place of `t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max;`.
    public static Text Apply(Text t, int min, int max)
    {
        if (t == null) return null;
        var had = t.GetComponent<OneSizeText>();
        if (had != null && t.resizeTextMinSize == min && t.resizeTextMaxSize == Mathf.Max(min, max))
        {
            // set up already, same range (a screen that restyles its rows on every refresh): keep the fitted size
            t.resizeTextForBestFit = false;
            return t;
        }
        t.resizeTextForBestFit = false;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = Mathf.Max(min, max);
        t.fontSize = Mathf.Clamp(t.resizeTextMaxSize, t.resizeTextMinSize, t.resizeTextMaxSize);
        var fit = had != null ? had : t.gameObject.AddComponent<OneSizeText>();
        fit.text = t;
        fit.fitKey = null;
        fit.Fit();
        LayoutRebuilder.MarkLayoutForRebuild(t.rectTransform);
        return t;
    }

    // Changes the range of a Text already set up with Apply (or sets it up).
    public static void SetRange(Text t, int min, int max)
    {
        Apply(t, min, max);
    }

    // Fits now (a caller that measures the text right after setting it, before the canvas updates).
    public static void FitNow(Text t)
    {
        var fit = t != null ? t.GetComponent<OneSizeText>() : null;
        if (fit != null) fit.Fit();
    }

    void OnEnable()
    {
        fitKey = null;
        if (Target != null) LayoutRebuilder.MarkLayoutForRebuild(text.rectTransform);
    }

    // The rect changed: inside a layout pass, fit once the pass has placed it (PostLayout); outside one the Text
    // marks the layout dirty itself and SetLayoutVertical fits it.
    void OnRectTransformDimensionsChange()
    {
        if (!isActiveAndEnabled || queued) return;
        queued = CanvasUpdateRegistry.TryRegisterCanvasElementForLayoutRebuild(this);
    }

    public void SetLayoutHorizontal() { }
    public void SetLayoutVertical() { Fit(); }

    public void Rebuild(CanvasUpdate executing) { if (executing == CanvasUpdate.PostLayout) Fit(); }
    public void LayoutComplete() { queued = false; }
    public void GraphicUpdateComplete() { }
    public bool IsDestroyed() { return this == null; }

    public void Fit()
    {
        var t = Target;
        if (t == null || t.font == null || !isActiveAndEnabled) return;
        if (t.resizeTextForBestFit) t.resizeTextForBestFit = false;   // one size, always
        var box = t.rectTransform.rect.size;
        if (box.x <= 0f || box.y <= 0f) return;
        int low = Mathf.Max(1, t.resizeTextMinSize), top = Mathf.Max(low, t.resizeTextMaxSize);
        string key = t.text + "\u0001" + box.x.ToString("F2") + "x" + box.y.ToString("F2") + "\u0001" + t.pixelsPerUnit.ToString("F4") + "\u0001" + low + "-" + top +
                     "\u0001" + t.font.GetInstanceID() + "\u0001" + (int)t.fontStyle + "\u0001" + t.lineSpacing + "\u0001" + (int)t.horizontalOverflow;
        // unchanged: keep the fitted size (also against a caller that set fontSize itself, which best-fit used to ignore)
        if (key == fitKey) { if (t.fontSize != fitted) t.fontSize = fitted; return; }
        fitKey = key;
        fitted = SizeFor(t, low, top, box.x, box.y);
        if (t.fontSize != fitted) t.fontSize = fitted;
    }

    // ---- the size ----------------------------------------------------------------------------------------

    static readonly Regex Tags = new Regex("<[^>]*>");
    static readonly List<string> Paragraphs = new List<string>();
    static readonly List<float> WordW = new List<float>();
    static readonly List<int> ParaStart = new List<int>();

    // The largest size in [low, top] at which `t`'s text fits `width` x `height` (canvas units), `low` when none does.
    public static int SizeFor(Text t, int low, int top, float width, float height)
    {
        string raw = t.text;
        if (top <= low || string.IsNullOrEmpty(raw) || t.font == null) return top <= low ? low : top;
        string plain = t.supportRichText ? Tags.Replace(raw, "") : raw;
        bool wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap;

        // One measurement, at MeasureSize on a scale-1 canvas: word widths, a space, the line heights.
        var s = Settings(t, MeasureSize, 1f, new Vector2(0f, 0f));
        s.richText = false;
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        var gen = t.cachedTextGeneratorForLayout;
        float space = Mathf.Max(0f, gen.GetPreferredWidth("A A", s) - 2f * gen.GetPreferredWidth("A", s));
        float line1 = gen.GetPreferredHeight("A", s), line2 = gen.GetPreferredHeight("A\nA", s);
        float perLine = Mathf.Max(0f, line2 - line1);
        Paragraphs.Clear(); WordW.Clear(); ParaStart.Clear();
        Paragraphs.AddRange(plain.Split('\n'));
        foreach (var p in Paragraphs)
        {
            ParaStart.Add(WordW.Count);
            foreach (var w in p.Split(' '))
                WordW.Add(w.Length == 0 ? 0f : gen.GetPreferredWidth(w, s));
        }
        ParaStart.Add(WordW.Count);

        int size = low;
        for (int k = top; k >= low; k--)
            if (Estimate(k, wrap, width, height, space, line1, perLine)) { size = k; break; }

        // Confirm at the drawn scale (the size the glyphs are drawn at anyway; metrics round per pixel size) and in canvas
        // units at scale 1 (the measure the layout tests use; those sizes are the same on every device).
        while (size > low && !Fits(t, size, wrap, width, height)) size--;
        if (size < top && Fits(t, size + 1, wrap, width, height)) size++;
        return size;
    }

    static bool Fits(Text t, int size, bool wrap, float width, float height)
    {
        float ppu = Mathf.Max(.01f, t.pixelsPerUnit);
        if (!FitsDrawn(t, size, ppu, wrap, width, height)) return false;
        return Mathf.Abs(ppu - 1f) < .001f || FitsDrawn(t, size, 1f, wrap, width, height);
    }

    // Greedy word wrap (Unity's: breaks at spaces and newlines) from the scale-1 widths, scaled to size k.
    static bool Estimate(int k, bool wrap, float width, float height, float space, float line1, float perLine)
    {
        float f = (float)k / MeasureSize;
        int lines = 0;
        for (int p = 0; p + 1 < ParaStart.Count; p++)
        {
            float x = 0f;
            bool any = false;
            lines++;
            for (int i = ParaStart[p]; i < ParaStart[p + 1]; i++)
            {
                float w = WordW[i] * f, gap = any ? space * f : 0f;
                if (wrap)
                {
                    if (w > width + .01f) return false;   // a word never breaks inside itself
                    if (any && x + gap + w > width + .01f) { lines++; x = w; }
                    else x += gap + w;
                }
                else
                {
                    x += gap + w;
                    if (x > width + .01f) return false;
                }
                any = true;
            }
        }
        return (line1 + Mathf.Max(0, lines - 1) * perLine) * f <= height + .01f;
    }

    static bool FitsDrawn(Text t, int size, float ppu, bool wrap, float width, float height)
    {
        var gen = t.cachedTextGeneratorForLayout;
        var s = Settings(t, size, ppu, new Vector2(width, 0f));   // extents in canvas units, as Text.preferredHeight passes them
        if (gen.GetPreferredHeight(t.text, s) / ppu > height + .01f) return false;
        var one = Settings(t, size, ppu, Vector2.zero);
        one.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (!wrap) return gen.GetPreferredWidth(t.text, one) / ppu <= width + .01f;
        string plain = t.supportRichText ? Tags.Replace(t.text, "") : t.text;
        one.richText = false;
        foreach (var w in plain.Split(' ', '\n'))
            if (w.Length > 0 && gen.GetPreferredWidth(w, one) / ppu > width + .01f) return false;
        return true;
    }

    static TextGenerationSettings Settings(Text t, int size, float scale, Vector2 extents)
    {
        var s = t.GetGenerationSettings(extents);
        s.generationExtents = extents;
        s.resizeTextForBestFit = false;
        s.scaleFactor = scale;
        s.fontSize = size;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        s.generateOutOfBounds = true;
        return s;
    }
}
