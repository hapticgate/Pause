using UnityEngine;
using UnityEngine.UI;

// The game's themed button look, in one place: the cut-corner dp_button plate (DeathPanel/dp_button: an ink rim round a
// night fill, top-left and bottom-right chamfered) tinted with the button's accent, and a BOLD BONE label with an INK
// stroke. REPLAY / MENU / SPACE DOCK on Flight Complete, the upgrade / ship / dust offers' BUY and NO THANKS, Season 2's
// OK and the force-update chip are drawn this way; the shared BACK (BackButton), the popups' corner X
// (BackButton.StyleClose) and the cold open's SKIP draw through here too (user, 2026-12-14: "bring backbutton and skip
// button in theme with our other buttons").
//
// The plate is 9-sliced; on a small button (BACK is 52 dp tall, a popup X 28 units) the slice border is scaled with the
// button's height (FitBorder) so its rim and chamfer keep the proportions they have on the 96-unit offer buttons.
public static class ThemedButton
{
    public const string PlateSprite = "dp_button";       // Resources/DeathPanel/dp_button
    public const float ReferenceHeight = 96f;             // the offer buttons' height, units: the plate's native proportions
    public const float LabelInk = 1.5f;                   // the label's ink stroke at ReferenceHeight-ish sizes, units
    public static readonly Color Neutral = TagPalette.Neutral;   // a plain (back / skip / decline / menu) button's accent: BONE

    public static Sprite PlateArt() { return Resources.Load<Sprite>("DeathPanel/" + PlateSprite); }

    // `img` becomes the themed plate, tinted `accent`.
    public static Image StylePlate(Image img, Color accent)
    {
        if (img == null) return null;
        img.sprite = PlateArt();
        img.type = Image.Type.Sliced;
        img.preserveAspect = false;
        img.fillCenter = true;
        img.color = accent;
        return img;
    }

    // A new themed plate under `parent`, stretched over it (not a raycast target: the button's own hit graphic is).
    public static Image NewPlate(string name, RectTransform parent, Color accent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return StylePlate(img, accent);
    }

    // Scales the plate's slice border so a plate `heightUnits` tall (in the image's own units) keeps the rim and chamfer
    // proportions of a ReferenceHeight one.
    public static void FitBorder(Image img, float heightUnits)
    {
        if (img == null || img.sprite == null || heightUnits <= 0f) return;
        float borderPx = Mathf.Max(img.sprite.border.y, img.sprite.border.w);
        float ppu = img.pixelsPerUnit;   // sprite ppu / the canvas's reference ppu
        if (borderPx <= 0f || ppu <= 0f) return;
        float native = borderPx / ppu;                                        // the border here at multiplier 1, units
        // the border on the offer cards' 96-unit buttons (a 100-ppu reference canvas, multiplier 1), scaled to this height
        float want = borderPx / (img.sprite.pixelsPerUnit / 100f) * heightUnits / ReferenceHeight;
        if (want <= 0f) return;
        // (compared first: uGUI's setter dirties the mesh even when the value is unchanged, and a screen that lays out on
        // every frame would rebuild its plates every frame)
        float multiplier = Mathf.Max(.01f, native / want);
        if (img.pixelsPerUnitMultiplier != multiplier) img.pixelsPerUnitMultiplier = multiplier;
    }

    // The themed label: BOLD BONE with an INK stroke `ink` units wide.
    public static Text StyleLabel(Text t, float ink = LabelInk)
    {
        if (t == null) return null;
        t.color = AkiraPalette.Bone;
        t.fontStyle = FontStyle.Bold;
        var o = t.GetComponent<Outline>();
        if (o == null) o = t.gameObject.AddComponent<Outline>();
        o.effectColor = AkiraPalette.Ink;
        o.effectDistance = new Vector2(ink, -ink);
        return t;
    }

    // True when `plate` and `label` wear the themed look (tests, the screen-fit rig).
    public static bool IsThemed(Image plate, Text label)
    {
        if (plate == null || label == null) return false;
        var o = label.GetComponent<Outline>();
        return plate.sprite != null && plate.sprite.name == PlateSprite && plate.type == Image.Type.Sliced &&
               label.color == AkiraPalette.Bone && label.fontStyle == FontStyle.Bold &&
               o != null && o.enabled && o.effectColor == AkiraPalette.Ink;
    }
}
