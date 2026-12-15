using UnityEngine;
using UnityEngine.UI;

// The HapticGate mark over HAPTICGATE as a uGUI lockup (the credits' head; HapticGateMark is the brand). The seven
// bars are Images drawn from the brand's geometry in its red set; the name is the wordmark texture, the lockup's
// whole width, under the mark. It ripples on arrival (ArriveAt) and softly every IdleEvery seconds after, as the
// brand's page does. Driven by Step(dt) from its owner's clock (CreditsMove), so it never reads Time itself.
public class HapticGateLockup : MonoBehaviour
{
    public const float ArriveAt = .3f, IdleEvery = 4f, IdleStrength = .6f;
    // The mark's box is MarkShare of the lockup's width; the name is the whole width, WordGap of it under the mark.
    public const float MarkShare = .62f, WordGap = .08f;

    readonly Image[] bars = new Image[HapticGateMark.Bars];
    readonly float[] x = new float[HapticGateMark.Bars], v = new float[HapticGateMark.Bars];
    readonly float[] kickAt = new float[HapticGateMark.Bars], kickStrength = new float[HapticGateMark.Bars];
    Image word;
    float clock, frameClock, nextTap;
    int taps;

    public float Clock { get { return clock; } }
    public int Taps { get { return taps; } }
    public Image Bar(int k) { return bars[k]; }
    public Image Word { get { return word; } }
    public float Offset(int k) { return x[k]; }       // mark units, + right
    // Canvas units per mark unit.
    public float Unit { get { return ((RectTransform)transform).rect.width * MarkShare / HapticGateMark.Box; } }

    // Builds the lockup `width` canvas units wide under `parent`, anchored by the caller; null without the name's art.
    public static HapticGateLockup Create(Transform parent, string name, float width)
    {
        var sprite = HapticGateMark.Wordmark();
        if (sprite == null) return null;
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        float unit = width * MarkShare / HapticGateMark.Box;
        float wordH = width * sprite.rect.height / sprite.rect.width;
        rt.sizeDelta = new Vector2(width, HapticGateMark.Box * unit + width * WordGap + wordH);
        var lockup = go.AddComponent<HapticGateLockup>();
        for (int k = 0; k < HapticGateMark.Bars; k++)
        {
            var img = NewImage("bar " + k, rt, null, HapticGateMark.Red[k]);
            var b = img.rectTransform;
            b.anchorMin = b.anchorMax = new Vector2(.5f, 1f);
            b.pivot = new Vector2(.5f, .5f);
            b.sizeDelta = new Vector2(HapticGateMark.BarW, HapticGateMark.BarH) * unit;
            lockup.bars[k] = img;
        }
        lockup.word = NewImage("HAPTICGATE", rt, sprite, Color.white);
        var w = lockup.word.rectTransform;
        w.anchorMin = w.anchorMax = new Vector2(.5f, 0f);
        w.pivot = new Vector2(.5f, 0f);
        w.sizeDelta = new Vector2(width, wordH);
        w.anchoredPosition = Vector2.zero;
        lockup.Play();
        return lockup;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = colour;
        img.raycastTarget = false;
        return img;
    }

    // From the top: still, the arrival ripple at ArriveAt, then the idle ones.
    public void Play()
    {
        clock = frameClock = 0f;
        taps = 0;
        nextTap = ArriveAt;
        for (int k = 0; k < x.Length; k++) { x[k] = v[k] = 0f; kickAt[k] = -1f; }
        Place();
    }

    // A ripple now, of this strength (each bar's push lands TapStagger after the one above).
    public void Tap(float strength)
    {
        taps++;
        for (int k = 0; k < x.Length; k++) { kickAt[k] = clock + k * HapticGateMark.TapStagger; kickStrength[k] = strength; }
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        clock += dt;
        if (clock >= nextTap) { Tap(taps == 0 ? 1f : IdleStrength); nextTap += IdleEvery; }
        // the page's spring, on its own 60 fps frames
        while (frameClock + HapticGateMark.SpringFrame <= clock)
        {
            frameClock += HapticGateMark.SpringFrame;
            for (int k = 0; k < x.Length; k++)
            {
                if (kickAt[k] >= 0f && kickAt[k] <= frameClock) { v[k] += kickStrength[k] * HapticGateMark.Push(k); kickAt[k] = -1f; }
                HapticGateMark.Spring(ref x[k], ref v[k]);
            }
        }
        Place();
    }

    void Place()
    {
        float unit = Unit;
        float top = -HapticGateMark.Box * unit * .5f;   // the box's centre, from the lockup's top
        for (int k = 0; k < bars.Length; k++)
        {
            if (bars[k] == null) continue;
            Vector2 c = HapticGateMark.BarCentre(k);
            bars[k].rectTransform.anchoredPosition = new Vector2((c.x + x[k]) * unit, top + c.y * unit);
        }
    }
}
