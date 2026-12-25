using UnityEngine;
using UnityEngine.UI;

// THE NEXT RUN'S MODE, in the hangar (shopS6): one thin line under the start-world picker, "<  MODE  NORMAL  >", and under
// RANDOM what it means. Built like that picker (DockStartWorld): no plate or border, finger-sized invisible targets. It is
// the run's choice, not a ship's: moving between ships leaves it alone, it is remembered, and NORMAL is the default
// (RandomMode). SpaceDock keeps its height in the header like the other lines.
public class DockRunMode : MonoBehaviour
{
    public const string Name = "~DockRunMode";
    public const string RowName = "Row", PrevName = "ModePrev", NextName = "ModeNext", LabelName = "Mode", LineName = "ModeLine";
    public const float Height = DockStartWorld.Height, LineHeight = 24f;
    // Clear space between the picker's art and this row's (their taps meet in the middle of it), and how far each reaches on
    // its far side: with the header scaled down beside BACK, a shorter target than 40 + 18 + 32 units is under 48 dp.
    // (The instruction, START and MODE are evenly spaced: DockStartWorld.Y is as far under the instruction as MODE is under START.)
    public const float Gap = 18f, OuterPad = 38f;

    GameObject row;
    CanvasGroup group;
    Text label, line;
    Graphic[] targets;
    bool shown, underStart;

    public GameObject Row { get { return row; } }
    public Text Line { get { return line; } }

    // The row's centre under the header's top: below the start-world picker, or in its place while that is hidden.
    public static float Y(bool startShown) { return startShown ? DockStartWorld.Y - Height - Gap : DockStartWorld.Y; }

    public static string Label(bool random) { return "MODE  " + (random ? RandomMode.RandomWord : RandomMode.NormalWord); }

    public static DockRunMode Build(Transform canvas)
    {
        var existing = SceneUtil.FindAny(Name);
        if (existing != null) return existing.GetComponent<DockRunMode>();
        var go = new GameObject(Name, typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
        rt.pivot = new Vector2(.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, Y(false));
        rt.sizeDelta = new Vector2(DockStartWorld.MaxWidth, 0f);
        var comp = go.AddComponent<DockRunMode>();
        comp.Construct();
        comp.Refresh();
        return comp;
    }

    void Construct()
    {
        group = gameObject.AddComponent<CanvasGroup>();
        var font = DockArt.FindSceneFont();
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        row = new GameObject(RowName, typeof(RectTransform));
        var rr = (RectTransform)row.transform;
        rr.SetParent(transform, false);
        rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(.5f, .5f);
        rr.anchoredPosition = Vector2.zero;
        rr.sizeDelta = new Vector2(DockStartWorld.MaxWidth, Height);
        float arrow = DockStartWorld.ArrowW, width = DockStartWorld.MaxWidth;
        var prev = Piece(PrevName, font, "<", new Vector2(-(width - arrow) * .5f, 0f), arrow, 26);
        var next = Piece(NextName, font, ">", new Vector2((width - arrow) * .5f, 0f), arrow, 26);
        label = Piece(LabelName, font, "", Vector2.zero, width - 2f * arrow, 20);
        OneSizeText.Apply(label, 12, 20);
        targets = new Graphic[] { prev, next, label };

        var go = new GameObject(LineName, typeof(RectTransform), typeof(Text));
        var lt = (RectTransform)go.transform;
        lt.SetParent(transform, false);
        lt.anchorMin = lt.anchorMax = lt.pivot = new Vector2(.5f, .5f);
        lt.anchoredPosition = new Vector2(0f, -(Height + LineHeight) * .5f);
        lt.sizeDelta = new Vector2(width, LineHeight);
        line = go.GetComponent<Text>();
        line.font = font; line.fontSize = 17; line.alignment = TextAnchor.MiddleCenter;
        line.horizontalOverflow = HorizontalWrapMode.Overflow; line.verticalOverflow = VerticalWrapMode.Overflow;
        line.color = AkiraPalette.WithAlpha(AkiraPalette.Bone, .8f);
        line.raycastTarget = false;
        line.text = RandomMode.Line;
        OneSizeText.Apply(line, 12, 17);
    }

    Text Piece(string name, Font font, string text, Vector2 pos, float width, int size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(row.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, Height);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.color = AkiraPalette.WithAlpha(AkiraPalette.Cyan, .9f);
        t.text = text;
        var b = go.GetComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = t;
        b.onClick.AddListener(Toggle);
        return t;
    }

    // Two modes: the arrows and the word all step to the other one.
    public void Toggle()
    {
        RandomMode.Selected = !RandomMode.Selected;
        Refresh();
        if (SpaceDock.Instance != null) SpaceDock.Instance.Relayout();   // the rack refits under the line
    }

    public void Refresh()
    {
        bool random = RandomMode.Selected;
        var start = SceneUtil.FindAny(DockStartWorld.Name);
        var picker = start != null ? start.GetComponent<DockStartWorld>() : null;
        underStart = picker != null && picker.Row != null && picker.Row.activeSelf;
        shown = random;
        label.text = Label(random);
        label.color = random ? AkiraPalette.Amber : AkiraPalette.Bone;   // (white like the picker above it; amber says it is on)
        line.gameObject.SetActive(random);
        // finger-tall targets; toward the picker above they stop half way
        float top = underStart ? Gap * .5f : DockStartWorld.TapPad, bottom = underStart ? OuterPad : DockStartWorld.TapPad;
        foreach (var t in targets) t.raycastPadding = new Vector4(0f, -bottom, 0f, -top);
    }

    // Stands aside (unseen, untappable) while the ship card is up over it: a near-square screen's card rises past this row.
    public void StepAside()
    {
        if (group == null || row == null) return;
        var lowest = line.gameObject.activeSelf ? line.rectTransform : (RectTransform)row.transform;
        bool covered = SpaceDock.Instance != null && SpaceDock.Instance.CardCovers(lowest);
        if (covered != (group.alpha > 0f)) return;   // already so
        group.alpha = covered ? 0f : 1f;
        group.blocksRaycasts = !covered;
    }

    void Update()
    {
        if (RandomMode.Selected != shown) Refresh();
        StepAside();
    }
}
