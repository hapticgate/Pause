using UnityEngine;
using UnityEngine.UI;

// THE DANGER CARD (user, 2026-12-01, from the boss card mock: "for bosses and warning stuff like ascend and descend we can
// show the warning like this and remove the 100%"): the one banner for real danger.
//
//   +--------+------------------------------------------+
//   |  /!\   |          WARNING // BOSS                 |   kicker: small, the role's text colour
//   |  tab   |       HOARFROST LEVIATHAN                |   title: big BONE type, ink keyline (WorldBanner's face)
//   |        |   ================================       |   bar: a timer that drains while the card holds
//   +--------+-----------------------------------------/    dark navy plate, thin accent border, cut bottom-right corner
//
// The tab, the border and the bar are in the role's accent (TagPalette: DANGER red, or INFO teal for the climb's calm
// card); on a danger card they strobe accent / blood at TagPalette.StrobeHz on a clock that holds while the world is
// frozen -- the card only, never the screen. There is no percentage read-out.
//
// API: DangerCard.Show(kicker, title, seconds[, role, effect]) puts a card up on the banner's spot (WorldBanner's card,
// fitted to every screen by WorldBanner.LayoutCard: the type shrinks, then wraps, then shrinks again, and every pose stays
// inside the safe area). "TITLE\nsub" sets a smaller second line. DangerCard.Kicker("WARNING", "BOSS") builds a kicker.
// The art (DangerCardArt) is shared with the boss warning's banner (BossWarningHud) and the denied climb's hack card
// (AltitudeGlitchText), so all three are one component.
public static class DangerCard
{
    public enum Effect { None = 0, TypeOn = 1 }

    // Orbitron Bold has no middle dot: the kicker's parts are joined by a double slash.
    public const string Sep = " // ";
    public static string Kicker(params string[] parts) { return string.Join(Sep, parts); }

    public const float TypeOnSeconds = .55f;   // Effect.TypeOn: the title types in over this, jittering a few units
    public const float TypeJitter = 3f;

    public static void Show(string kicker, string title, float seconds)
    {
        Show(kicker, title, seconds, TagPalette.Role.Danger, Effect.None);
    }

    public static void Show(string kicker, string title, float seconds, TagPalette.Role role, Effect effect = Effect.None)
    {
        WorldBanner.ShowCard(kicker, title, seconds, role == TagPalette.Role.Danger ? WorldBanner.Style.Alarm : WorldBanner.Style.Classic, role, effect);
        Shows++;
        LastKicker = kicker;
        LastTitle = title;
        LastRole = role;
    }

    // ---- read-outs (tests, the screen-fit tool) ----
    public static int Shows { get; private set; }
    public static string LastKicker { get; private set; }
    public static string LastTitle { get; private set; }
    public static TagPalette.Role LastRole { get; private set; }
    public static bool Up { get { return WorldBanner.CardUp; } }
}

// The card's pieces under one root (sized to the card, centred): drawn plate, border, tab and warning triangle, a bar
// (track + fill) and the kicker. Built once by its owner and re-laid per card; nothing raycastable.
public sealed class DangerCardArt
{
    public RectTransform Root;
    public Text Kicker;
    DangerCardGraphic back, plate, tab, glyph;
    Image barTrack, barFill;
    Color accent = TagPalette.Danger;
    bool lit = true;

    public Color Accent { get { return accent; } }
    public bool Lit { get { return lit; } }
    public float BarFill { get { return barFill != null ? barFill.rectTransform.localScale.x : 0f; } }
    public Color BorderTint { get { return back != null ? back.canvasRenderer.GetColor() : Color.white; } }

    public static DangerCardArt Build(Transform parent, Font font, bool withKicker = true)
    {
        var a = new DangerCardArt();
        var go = new GameObject("DangerCard", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        a.Root = (RectTransform)go.transform;
        a.Root.anchorMin = a.Root.anchorMax = a.Root.pivot = new Vector2(.5f, .5f);
        a.back = Part(a.Root, "Border", DangerCardGraphic.Part.Back);
        a.plate = Part(a.Root, "Plate", DangerCardGraphic.Part.Plate);
        a.tab = Part(a.Root, "Tab", DangerCardGraphic.Part.Tab);
        a.glyph = Part(a.Root, "Warning", DangerCardGraphic.Part.Glyph);
        a.barTrack = Bar(a.Root, "BarTrack", AkiraPalette.WithAlpha(AkiraPalette.Ink, .75f));
        a.barFill = Bar(a.Root, "BarFill", Color.white);
        a.barFill.rectTransform.pivot = new Vector2(0f, .5f);
        if (withKicker)
        {
            var kgo = new GameObject("Kicker", typeof(RectTransform), typeof(Text));
            kgo.transform.SetParent(a.Root, false);
            var t = kgo.GetComponent<Text>();
            if (font != null) t.font = font;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = kgo.AddComponent<Outline>();
            o.effectColor = AkiraPalette.Ink;
            o.effectDistance = new Vector2(1.5f, -1.5f);
            a.Kicker = t;
        }
        a.Tone(TagPalette.Role.Danger);
        return a;
    }

    static DangerCardGraphic Part(RectTransform root, string name, DangerCardGraphic.Part part)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var g = go.AddComponent<DangerCardGraphic>();
        g.part = part;
        g.raycastTarget = false;
        return g;
    }

    static Image Bar(RectTransform root, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
        return img;
    }

    // Lays the card out as a WorldBanner card fit says (its Slab is the card).
    public void Lay(WorldBanner.Fit fit)
    {
        Lay(fit.Slab, fit.TabWidth, fit.ContentX, fit.ContentWidth, fit.BarY, fit.BarHeight, fit.KickerY, fit.KickerSize, fit.Kicker);
    }

    // ... or by hand (the boss banner's fixed card): card size, tab width, the type column's centre x and width, the bar's
    // centre y and height, the kicker's centre y and size (0: none), all in the root's units.
    public void Lay(Vector2 size, float tabWidth, float contentX, float contentWidth, float barY, float barHeight,
                    float kickerY, int kickerSize, string kicker)
    {
        Root.sizeDelta = size;
        float border = Mathf.Clamp(size.y * .03f, 2f, 4f);
        float cut = Mathf.Clamp(size.y * .16f, 10f, 26f);
        foreach (var g in new[] { back, plate, tab, glyph })
        {
            if (g.tabWidth != tabWidth || g.border != border || g.cut != cut)
            {
                g.tabWidth = tabWidth;
                g.border = border;
                g.cut = cut;
                g.SetVerticesDirty();
            }
        }
        var tr = barTrack.rectTransform;
        tr.sizeDelta = new Vector2(contentWidth, barHeight);
        tr.anchoredPosition = new Vector2(contentX, barY);
        var fr = barFill.rectTransform;
        fr.sizeDelta = new Vector2(contentWidth, barHeight);
        fr.anchoredPosition = new Vector2(contentX - contentWidth * .5f, barY);
        if (Kicker != null)
        {
            bool on = kickerSize > 0 && !string.IsNullOrEmpty(kicker);
            Kicker.enabled = on;
            if (on)
            {
                Kicker.fontSize = kickerSize;
                Kicker.text = kicker;
                Kicker.rectTransform.sizeDelta = new Vector2(contentWidth + 40f, kickerSize * 1.6f);
                Kicker.rectTransform.anchoredPosition = new Vector2(contentX, kickerY);
            }
        }
    }

    // Swaps the kicker's words in place (the hack's take-over), shrinking it to stay inside the type column.
    public void SetKicker(string text, float columnWidth)
    {
        if (Kicker == null || !Kicker.enabled || Kicker.text == text) return;
        Kicker.text = text;
        float w = Kicker.preferredWidth;
        if (w > columnWidth && w > 0f) Kicker.fontSize = Mathf.Max(8, Mathf.FloorToInt(Kicker.fontSize * columnWidth / w));
    }

    // The card in a role's colours: DANGER red, or INFO teal (the climb's calm card); others use their own accent.
    public void Tone(TagPalette.Role role)
    {
        accent = role == TagPalette.Role.Danger ? TagPalette.Danger
               : role == TagPalette.Role.Info ? TagPalette.InfoPlate
               : role == TagPalette.Role.Warn ? TagPalette.Warn
               : role == TagPalette.Role.Reward ? TagPalette.Reward
               : role == TagPalette.Role.Rare ? TagPalette.Rare : TagPalette.Muted;
        back.accent = tab.accent = accent;
        back.SetVerticesDirty();
        tab.SetVerticesDirty();
        barFill.color = accent;
        if (Kicker != null) Kicker.color = role == TagPalette.Role.Danger ? TagPalette.DangerText : TagPalette.Text(role);
        Strobe(true);
    }

    // The strobe's pose: lit, or the blood pose (border, tab and bar only; the type and the triangle stay as they are).
    public void Strobe(bool on)
    {
        lit = on;
        var c = on ? Color.white : TagPalette.StrobeDim;
        back.canvasRenderer.SetColor(c);
        tab.canvasRenderer.SetColor(c);
        barFill.canvasRenderer.SetColor(c);
    }

    // The timer bar: 1 full, 0 drained.
    public void Bar(float fill01)
    {
        var s = barFill.rectTransform.localScale;
        s.x = Mathf.Clamp01(fill01);
        barFill.rectTransform.localScale = s;
    }

    public void Show(bool on)
    {
        if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
    }
}
