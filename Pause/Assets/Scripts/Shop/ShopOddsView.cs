using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// THE ODDS behind CHEST HAUL and RARE FINDS, without and with the boost (store rules: star dust can be bought, and both change
// random rewards). Opened by the ODDS button on the Shop row. Every number is computed here from the tables the run rolls on
// (BoxGifts, DronePickDeck, BoostMath, the roster's rarities); none is typed by hand (docs/economy.md, "Boosters").
public static class ShopOdds
{
    // One line of a table: what, without the boost, with it. A heading has no numbers; a note spans the whole width.
    public struct Line
    {
        public string label, without, with;
        public bool heading, note;
    }

    public static bool Has(Boosters.Kind kind) { return kind == Boosters.Kind.ChestHaul || kind == Boosters.Kind.RareFinds; }
    public static string Title(Boosters.Kind kind) { return Boosters.Name(kind) + " ODDS"; }

    // How many rewards a box holds, percent by count (index), without and with CHEST HAUL.
    public static void CountOdds(PickSource source, out float[] without, out float[] with)
    {
        without = new float[VaultLine.Most + 1];
        with = new float[VaultLine.Most + 1];
        float total = 0f;
        foreach (float o in BoxGifts.TierOdds) total += o;
        for (int t = 0; t < BoxGifts.TierOdds.Length; t++)
        {
            float p = BoxGifts.TierOdds[t] * 100f / total;
            int n = BoxGifts.Count(source, (BoxTier)t);
            without[n] += p;
            int low = BoostMath.Haul(n, 1f), high = BoostMath.Haul(n, 0f);
            with[high] += high == low ? p : p * BoostMath.HaulHalfChance;
            if (high != low) with[low] += p * (1f - BoostMath.HaulHalfChance);
        }
    }

    // The share of each rarity among every drone and module a box can give, without and with RARE FINDS (percent).
    public static void RosterOdds(out float[] without, out float[] with)
    {
        var count = new float[4];
        foreach (var t in DroneTypes.DealPool) count[(int)DroneTypes.RarityOf(t)]++;
        without = new float[4];
        for (int r = 0; r < 4; r++) without[r] = count[r] * 100f / DroneTypes.DealPool.Length;
        with = BoostMath.Better(without);
    }

    public static string Percent(float p) { return p <= 0f ? "-" : p.ToString("0.##", CultureInfo.InvariantCulture) + "%"; }

    static readonly string[] Rarities = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

    public static List<Line> Lines(Boosters.Kind kind)
    {
        var lines = new List<Line>();
        if (kind == Boosters.Kind.ChestHaul)
        {
            Counts(lines, "ELITE CHEST: REWARDS", PickSource.EliteChest);
            Counts(lines, "BOSS VAULT: REWARDS", PickSource.BossVault);
            Note(lines, "Chests and vaults only upgrade what your squad already has; with nothing left to raise they pay star dust. Ready fusions and evolutions are made too, up to " +
                        VaultLine.Max + " items in all (" + VaultLine.Most + " with " + Boosters.Name(Boosters.Kind.ChestHaul) + ").");
            return lines;
        }
        Heading(lines, "EACH LEVEL-UP CARD");
        Table(lines, Rarities, DronePickDeck.Odds[(int)PickSource.LevelUp], DronePickDeck.FindsOdds[(int)PickSource.LevelUp]);
        Heading(lines, "CHEST AND VAULT TIER");
        var tiers = new string[BoxGifts.TierOdds.Length];
        for (int t = 0; t < tiers.Length; t++) tiers[t] = BoxGifts.TierWord((BoxTier)t);
        Table(lines, tiers, BoxGifts.TierOdds, BoxGifts.FindsTierOdds);
        float[] without, with;
        RosterOdds(out without, out with);
        Heading(lines, "EACH CHEST OR VAULT ITEM");
        Table(lines, Rarities, without, with);
        Note(lines, "In a chest or vault, which of your items gets the level is weighted by its rarity: rarities above the lowest count " +
                    BoostMath.RarityFactor.ToString("0.#", CultureInfo.InvariantCulture) + "x. Shown as if your squad held one of each. A higher tier holds more items.");
        return lines;
    }

    static void Counts(List<Line> lines, string heading, PickSource source)
    {
        float[] without, with;
        CountOdds(source, out without, out with);
        Heading(lines, heading);
        float a = 0f, b = 0f;
        for (int n = 0; n < without.Length; n++)
        {
            if (without[n] <= 0f && with[n] <= 0f) continue;
            lines.Add(new Line { label = n + " rewards", without = Percent(without[n]), with = Percent(with[n]) });
            a += n * without[n] / 100f;
            b += n * with[n] / 100f;
        }
        lines.Add(new Line { label = "on average", without = a.ToString("0.0", CultureInfo.InvariantCulture), with = b.ToString("0.0", CultureInfo.InvariantCulture) });
    }

    static void Table(List<Line> lines, string[] names, float[] without, float[] with)
    {
        for (int i = 0; i < names.Length; i++)
            if (without[i] > 0f || with[i] > 0f) lines.Add(new Line { label = names[i], without = Percent(without[i]), with = Percent(with[i]) });
    }

    static void Heading(List<Line> lines, string text) { lines.Add(new Line { label = text, heading = true }); }
    static void Note(List<Line> lines, string text) { lines.Add(new Line { label = text, note = true }); }
}

// The sheet over the Shop. A tap outside it, CLOSE or Back shuts it.
public sealed class ShopOddsView : MonoBehaviour
{
    public const float MaxWidth = 700f, Pad = 28f, TitleH = 56f, HeadH = 46f, LineH = 36f, NoteH = 62f, CloseH = 96f, Edge = 24f, HeadGap = 30f;
    public const string WithoutLabel = "WITHOUT", WithLabel = "WITH BOOST";

    Canvas canvas;
    Font font;
    RectTransform root, sheet;
    Button close;
    Text title, withoutHead, withHead;
    readonly List<Text> texts = new List<Text>();
    readonly List<ShopOdds.Line> lines = new List<ShopOdds.Line>();
    readonly List<Text> labels = new List<Text>(), withouts = new List<Text>(), withs = new List<Text>();

    public bool IsOpen { get { return gameObject.activeSelf; } }
    public Boosters.Kind Kind { get; private set; }
    public RectTransform Sheet { get { return sheet; } }
    public Button CloseButton { get { return close; } }
    public IReadOnlyList<ShopOdds.Line> Lines { get { return lines; } }
    public IEnumerable<Text> Texts { get { foreach (var t in texts) if (t.gameObject.activeSelf) yield return t; } }

    public static ShopOddsView Build(Canvas canvas, Font font)
    {
        var rt = AtlasLogUi.NewRect("Odds", canvas.transform);
        AtlasLogUi.Stretch(rt);
        var view = rt.gameObject.AddComponent<ShopOddsView>();
        view.canvas = canvas;
        view.font = font;
        view.root = rt;
        view.Make();
        rt.gameObject.SetActive(false);
        return view;
    }

    void Make()
    {
        var scrim = AtlasLogUi.NewImage("Scrim", root, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .94f));
        scrim.raycastTarget = true;
        AtlasLogUi.Stretch(scrim.rectTransform);
        var away = scrim.gameObject.AddComponent<Button>();
        away.transition = Selectable.Transition.None;
        away.onClick.AddListener(Close);
        var plate = AtlasLogUi.NewImage("Sheet", root, AtlasLogUi.AtlasLogSprite("cx_panel"), Color.white, true);
        plate.raycastTarget = true;   // a tap on the sheet itself does not shut it
        sheet = plate.rectTransform;
        title = Label("Title", 34, AtlasLogUi.Title, TextAnchor.MiddleCenter);
        withoutHead = Label("WithoutHead", 20, AtlasLogUi.Muted, TextAnchor.MiddleRight);
        withHead = Label("WithHead", 20, AkiraPalette.Amber, TextAnchor.MiddleRight);
        withoutHead.text = WithoutLabel;
        withHead.text = WithLabel;
        var frame = AtlasLogUi.NewImage("Close", sheet, AtlasLogUi.AtlasLogSprite("cx_button"), Color.white, true);
        frame.raycastTarget = true;
        var edge = AtlasLogUi.NewImage("Edge", frame.rectTransform, AtlasLogUi.AtlasLogSprite("cx_button_edge"), AkiraPalette.Amber, true);
        AtlasLogUi.Stretch(edge.rectTransform);
        close = frame.gameObject.AddComponent<Button>();
        close.targetGraphic = frame;
        close.onClick.AddListener(Close);
        var label = AtlasLogUi.NewText("Label", frame.rectTransform, font, "CLOSE", 28, AtlasLogUi.Body, TextAnchor.MiddleCenter);
        AtlasLogUi.AddOutline(label.gameObject, AtlasLogUi.Ink, 2f);
        AtlasLogUi.Stretch(label.rectTransform);
        texts.Add(label);
    }

    Text Label(string name, int size, Color colour, TextAnchor align, bool wrap = false)
    {
        var t = AtlasLogUi.NewText(name, sheet, font, "", size, colour, align, wrap);
        AtlasLogUi.AddOutline(t.gameObject, AtlasLogUi.Ink, 2f);
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = size;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        texts.Add(t);
        return t;
    }

    public void Open(Boosters.Kind kind)
    {
        Kind = kind;
        lines.Clear();
        lines.AddRange(ShopOdds.Lines(kind));
        title.text = ShopOdds.Title(kind);
        for (int i = 0; i < Mathf.Max(lines.Count, labels.Count); i++)
        {
            if (i >= labels.Count)
            {
                labels.Add(Label("Line" + i, 26, AtlasLogUi.Body, TextAnchor.MiddleLeft, true));
                withouts.Add(Label("Without" + i, 26, AtlasLogUi.Muted, TextAnchor.MiddleRight));
                withs.Add(Label("With" + i, 26, AkiraPalette.Amber, TextAnchor.MiddleRight));
            }
            bool on = i < lines.Count, numbers = on && !lines[i].heading && !lines[i].note;
            labels[i].gameObject.SetActive(on);
            withouts[i].gameObject.SetActive(numbers);
            withs[i].gameObject.SetActive(numbers);
            if (!on) continue;
            var line = lines[i];
            labels[i].text = line.label;
            int size = line.heading ? 26 : line.note ? 20 : 24;
            labels[i].fontSize = size; labels[i].resizeTextMaxSize = size;
            labels[i].color = line.heading ? AtlasLogUi.Accent : line.note ? AtlasLogUi.Muted : AtlasLogUi.Body;
            labels[i].alignment = line.heading ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
            if (numbers) { withouts[i].text = line.without; withs[i].text = line.with; }
        }
        gameObject.SetActive(true);
        root.SetAsLastSibling();
        BackNavigator.Register(this, OnBack);
        Layout();
    }

    public void Close()
    {
        BackNavigator.Unregister(this);
        gameObject.SetActive(false);
    }

    bool OnBack()
    {
        if (!IsOpen) return false;
        Close();
        return true;
    }

    void OnDestroy() { BackNavigator.Unregister(this); }

    public void Layout()
    {
        if (!IsOpen) return;
        Rect safe = AtlasLogUi.SafeAreaUnits(canvas);
        float width = Mathf.Min(MaxWidth, safe.width - 2f * Edge);
        float height = Pad + TitleH + LineH + CloseH + Pad + 8f;
        foreach (var l in lines) height += l.heading ? HeadH : l.note ? NoteH : LineH;
        AtlasLogUi.Place(sheet, new Rect(safe.center.x - width * .5f, safe.center.y - height * .5f, width, height));
        // (a short screen: the whole sheet scales down, nothing is cut)
        float fit = Mathf.Min(1f, (safe.height - 2f * Edge) / height);
        sheet.localScale = new Vector3(fit, fit, 1f);
        float inner = width - 2f * Pad, column = Mathf.Min(180f, inner * .28f), labelW = inner - 2f * column;
        float y = height * .5f - Pad, left = -inner * .5f;
        AtlasLogUi.Place(title.rectTransform, new Rect(left, y - TitleH, inner, TitleH));
        y -= TitleH;
        // (inset: the two column heads never run into each other)
        AtlasLogUi.Place(withoutHead.rectTransform, new Rect(left + labelW + HeadGap, y - LineH, column - HeadGap, LineH));
        AtlasLogUi.Place(withHead.rectTransform, new Rect(left + labelW + column + HeadGap, y - LineH, column - HeadGap, LineH));
        y -= LineH;
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            float h = l.heading ? HeadH : l.note ? NoteH : LineH;
            AtlasLogUi.Place(labels[i].rectTransform, new Rect(left, y - h, l.heading || l.note ? inner : labelW, h - (l.heading ? 4f : 0f)));
            if (!l.heading && !l.note)
            {
                AtlasLogUi.Place(withouts[i].rectTransform, new Rect(left + labelW, y - h, column, h));
                AtlasLogUi.Place(withs[i].rectTransform, new Rect(left + labelW + column, y - h, column, h));
            }
            y -= h;
        }
        float bw = Mathf.Min(260f, inner);
        AtlasLogUi.Place((RectTransform)close.transform, new Rect(-bw * .5f, -height * .5f + Pad, bw, CloseH));
    }
}
