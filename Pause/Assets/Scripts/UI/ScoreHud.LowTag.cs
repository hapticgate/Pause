using UnityEngine;
using UnityEngine.UI;

// THE LOW-ALTITUDE TAG (docs/altitude-change.md): "x1.5 LOW" while the altitude change's low pass pays its score bonus
// (RunScore.LowBonus > 1). The SCORE, SPEED and PAUSES rows are full (see the header of ScoreHud.cs), so the tag hangs just
// under the read-out's stack, left-aligned with it: it is outside the layout (LayoutElement.ignoreLayout), so no row and no
// panel changes size. It punches in when the bonus starts, blinks out when it ends. Unscaled time, like the rest of the HUD.
public partial class ScoreHud
{
    public const string LowTagName = "LowTag";
    public const int LowTagFontSize = 17;
    Text lowTag;
    float lowTagAt = -1f;
    bool lowTagOn;

    public Text LowTag { get { return lowTag; } }

    // The label for a bonus factor: "x1.5 LOW" (the HUD font has no multiplication sign at every size; the badges use "x").
    public static string LowTagLabel(float factor)
    {
        return factor > 1f ? "x" + factor.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " LOW" : "";
    }

    static Text BuildLowTag(Transform rows, Font font)
    {
        var existing = rows.Find(LowTagName);
        if (existing != null) return existing.GetComponent<Text>();
        var go = new GameObject(LowTagName, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        go.transform.SetParent(rows, false);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(0f, 26f);
        rt.anchoredPosition = new Vector2(0f, -8f);
        var t = go.GetComponent<Text>();
        Style(t, font, LowTagFontSize, AkiraPalette.Amber, TextAnchor.MiddleLeft);
        t.text = "";
        return t;
    }

    // Each frame (Update): shown while the bonus is on.
    public void TickLowTag(float now)
    {
        float k = RunScore.LowBonus;
        bool on = k > 1f;
        if (on == lowTagOn && (!on || lowTag != null)) { if (on && lowTag != null) Punch(lowTag.rectTransform, now - lowTagAt, 1.4f); return; }
        lowTagOn = on;
        if (lowTag == null)
        {
            if (!on || scoreText == null || scoreText.transform.parent == null) return;
            lowTag = BuildLowTag(scoreText.transform.parent, font);
        }
        lowTag.text = on ? LowTagLabel(k) : "";
        lowTagAt = on ? now : -1f;
    }
}
