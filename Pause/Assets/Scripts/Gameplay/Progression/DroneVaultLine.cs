using UnityEngine;
using UnityEngine.UI;

// THE BOSS VAULT'S LINE (user, 2026-12-20: "for boss vaults all items can show up in a line together with celebration and gamified
// effects ... no need to actually have take and skip anymore, the player just gets all the loots that comes out").
//
// EVERY BOX, ELITE CHEST AND BOSS VAULT ALIKE, IS ONE PAGE: DronePicks rolls ALL of its items when it opens (each one sees the last), applies
// them to the squad at once, makes any fusion or evolution that is ready (nothing to choose) and hands this view the whole list. An item that
// cannot be used (a maxed drone, no free slot) is already star dust by then (DronePickDeck.GiftUpgrade), shown in the line as dust.
//
//   PAUSED! the box's own opening slammed it; the stamp stays, the world is frozen for free
//   FLY OUT every item flies out of the opening and lines up in ONE ROW (two on a narrow screen), left to right, each landing
//           with a pop (overshoot), a burst in its rarity colour, a shine sweep over its plate and a level tag that counts up
//           (LV 3, then LV 3>4); an evolution shows EVOLVED! and a callout under the row (EVOLVED: DEADEYE!)
//   FINAL   a burst of confetti mixed with star dust (the dust sprites and their twinkle frames) and a flash; it grows with the
//           reward (VaultLine.Fx: one table, light for a small vault, a big shower for a legendary one); a tap at any time skips to this end
//   HAND    a tap (or a short hold) flies every item into its drone; HOLD TO FLY waits for the finger like after any pick
//
// Pooled: every Image / Text is made once on the first vault; nothing is allocated per frame (the words are built when the vault shows),
// no pixel is read, every colour is the palette's.
public static class VaultLine
{
    public const int Max = 6;   // the most items in one box (3..6, BoxGifts): the extras (a ready fusion, evolutions) share these slots
    public const int Most = 9;  // a CHEST HAUL box's cap. Always ONE page: past a row's width the tiles wrap, never smaller ones
    public const float Start = .3f, MaxGap = .3f, SpreadSeconds = 1.5f, PopSeconds = .38f, TailSeconds = .5f, HoldSeconds = 1.1f;
    public const float ShineSeconds = .35f, CountDelay = .1f, CountStep = .11f;

    public static float Gap(int n) { return n <= 1 ? MaxGap : Mathf.Min(MaxGap, SpreadSeconds / n); }
    public static float LandAt(int i, int n) { return Start + i * Gap(n); }
    public static float FinalAt(int n) { return LandAt(Mathf.Max(0, n - 1), n) + PopSeconds + .05f; }
    // The reveal's length for n items: about 2 to 3 s (DronePicks.RevealLength).
    public static float Length(int n) { return FinalAt(Mathf.Max(1, n)) + TailSeconds; }

    // THE CELEBRATION SCALES WITH THE REWARD: one table. A vault's points = its items + 1 per Epic, 2 per Legendary item + 3 for a
    // fusion + its box tier (Rare 1, Elite 2, Legendary 3); the points pick the row. Bigger row = more of everything.
    //   dust      star dust pieces in the final shower (shapes and twinkle frames from the dust art)
    //   confetti  flat confetti squares in the same shower
    //   bits      sparks around each item as it lands
    //   sweeps    shine sweeps over each landed plate
    //   boost     extra scale kick on a landing (on top of the pop's overshoot)
    //   flash     the final flash's strength
    //   shower    how long the shower lasts, seconds
    public struct FxRow { public int minPoints, dust, confetti, bits, sweeps; public float boost, flash, shower; }
    public static readonly FxRow[] Fx =
    {
        new FxRow { minPoints = 0,  dust = 8,  confetti = 6,  bits = 4,  sweeps = 1, boost = 0f,   flash = .08f, shower = 1.0f },
        new FxRow { minPoints = 6,  dust = 16, confetti = 10, bits = 6,  sweeps = 1, boost = .08f, flash = .14f, shower = 1.2f },
        new FxRow { minPoints = 9,  dust = 26, confetti = 16, bits = 8,  sweeps = 2, boost = .15f, flash = .22f, shower = 1.5f },
        new FxRow { minPoints = 13, dust = 40, confetti = 24, bits = 10, sweeps = 2, boost = .22f, flash = .32f, shower = 1.8f },
    };
    public const int MaxBits = 10, MaxDust = 40, MaxConfetti = 24;
    public static int Points(PickCard[] cards, BoxTier tier)
    {
        int p = cards.Length + (int)tier;
        foreach (var c in cards)
            p += c.kind == PickKind.Combo || c.kind == PickKind.Fusion ? 3 : c.rarity == PickRarity.Legendary ? 2 : c.rarity == PickRarity.Epic ? 1 : 0;
        return p;
    }
    public static int FxLevel(PickCard[] cards, BoxTier tier)
    {
        int p = Points(cards, tier), level = 0;
        for (int i = 0; i < Fx.Length; i++) if (p >= Fx[i].minPoints) level = i;
        return level;
    }
    public static int Landed(float seconds, int n)
    {
        int k = 0;
        for (int i = 0; i < n; i++) if (seconds >= LandAt(i, n) + PopSeconds * .6f) k++;
        return k;
    }

    // One row where it fits (cells of at least MinCell), else the fewest rows that do, items spread evenly over them.
    public const float MinCell = 118f, MaxCell = 150f, CellGap = 10f;
    public static void Grid(int n, float width, out int cols, out int rows)
    {
        int maxCols = Mathf.Max(1, Mathf.FloorToInt((width + CellGap) / (MinCell + CellGap)));
        rows = Mathf.Max(1, Mathf.CeilToInt(n / (float)maxCols));
        cols = Mathf.Max(1, Mathf.CeilToInt(n / (float)rows));
    }
}

public sealed class DroneVaultLineView : MonoBehaviour
{
    public const string CanvasName = "~VaultLine";
    public const int SortingOrder = 641;   // over the pick (640), under a first-time hint chip (645)
    public const float RowWidthMax = 800f, SideMargin = 44f,   // (the rails of the lane are about 40 units wide: tiles never touch them)
         StampH = 104f, HeadH = 44f, CalloutH = 40f, VGap = 14f;
    public const int NameSize = 18, LevelSize = 20, HeadSize = 36, CalloutSize = 30, ButtonSize = 28, MinType = 16;
    // FEW CARDS ARE BIG (user): two to four stand up to half as large again, in the same row, never past the lane's rails.
    public const float BigScale = 1.5f, BigEnough = 1.25f, SmallestScale = .7f, LaneGap = 8f;
    public const int BigCards = 4, NameFloor = 7;   // (a name is one line, shrunk to its tile: THUNDERHEAD never breaks)
    public const float FlySeconds = .4f, FlyGap = .08f, FadeSeconds = .35f;
    public const int BurstBits = VaultLine.MaxBits, ConfettiBits = VaultLine.MaxConfetti, DustBits = VaultLine.MaxDust;
    public const float BurstRadius = 74f, BurstBit = 9f, BurstSeconds = .42f;
    public const string PromptWord = "HOLD TO FLY";
    const float DimBase = .86f;

    Canvas canvas;
    RectTransform root, chrome, stampBox, calloutBox, promptBox;
    CanvasGroup stampGroup, calloutGroup, promptGroup, chromeGroup;
    Image dim, kick, promptPlate;
    Text stamp, head, callout, promptLabel;
    PausedLabelGradient stampGradient;
    Outline stampContour;
    Shadow stampShadow;
    Text fingerHint;
    bool hintHeld;
    Font font;

    readonly RectTransform[] slots = new RectTransform[VaultLine.Most];
    readonly CanvasGroup[] groups = new CanvasGroup[VaultLine.Most];
    readonly Image[] plates = new Image[VaultLine.Most], icons = new Image[VaultLine.Most], shines = new Image[VaultLine.Most];
    readonly RectTransform[] shineMasks = new RectTransform[VaultLine.Most];
    readonly Text[] names = new Text[VaultLine.Most], levels = new Text[VaultLine.Most];
    readonly Image[] bits = new Image[VaultLine.Most * BurstBits];
    static Sprite[][] dustShapes;   // the shower's shapes: the fraction bits, then the star's small / medium / large with their twinkle frames (1 / 3 / 5)
    static readonly int[] twinkles = { 1, 3, 5 };
    readonly Image[] confetti = new Image[ConfettiBits], dust = new Image[DustBits];
    int fxLevel;
    readonly Vector2[] rest = new Vector2[VaultLine.Most], flyTo = new Vector2[VaultLine.Most];
    readonly Color[] rarityColours = new Color[VaultLine.Most];
    readonly string[][] levelStrings = new string[VaultLine.Most][];
    readonly string[] evolvedLines = new string[VaultLine.Most];
    readonly bool[] evolved = new bool[VaultLine.Most];
    Vector2 origin, rootCentre;
    int count, shownVersion = -1, shownCallout = -1;
    float stampMaxScale = 1f, slotW, slotH, lastKick = -1f, cardScale = 1f;
    BoxTier tier;
    Rect laidOutSafe;
    float laidOutScale = -1f;
    bool layoutDirty = true, resolving;
    float flyStart, flyDuration;

    public Canvas Ui { get { return canvas; } }
    public int Count { get { return count; } }
    public RectTransform Slot(int i) { return slots[i]; }
    public Text Name(int i) { return names[i]; }
    public Text Level(int i) { return levels[i]; }
    public Text Stamp { get { return stamp; } }
    public Text Head { get { return head; } }
    public Text Callout { get { return callout; } }
    public int FxLevelNow { get { return fxLevel; } }
    public int ShowerPieces { get { int k = 0; foreach (var im in dust) if (im.enabled) k++; foreach (var im in confetti) if (im.enabled) k++; return k; } }
    public int SparkPieces { get { int k = 0; foreach (var im in bits) if (im.enabled) k++; return k; } }
    public RectTransform CalloutBox { get { return calloutBox; } }
    public Text PromptLabel { get { return promptLabel; } }
    public float StampMaxScale { get { return stampMaxScale; } }
    public bool Shown { get { return canvas != null && canvas.gameObject.activeSelf; } }
    public bool Resolving { get { return resolving; } }
    public bool FlyActive(float now) { return resolving && now - flyStart < flyDuration; }
    public string LevelWord(int i, int step) { return levelStrings[i][Mathf.Clamp(step, 0, levelStrings[i].Length - 1)]; }
    public int LevelSteps(int i) { return levelStrings[i].Length - 1; }
    public bool Evolved(int i) { return evolved[i]; }
    public string EvolvedLine(int i) { return evolvedLines[i]; }
    public System.Collections.Generic.IEnumerable<Text> Texts
    {
        get
        {
            yield return stamp; yield return head; yield return callout; yield return promptLabel;
            for (int i = 0; i < slots.Length; i++) { yield return names[i]; yield return levels[i]; }
        }
    }

    public static DroneVaultLineView Build()
    {
        var c = AtlasLogUi.NewOverlayCanvas(CanvasName, SortingOrder, true);
        var view = c.gameObject.AddComponent<DroneVaultLineView>();
        view.canvas = c;
        view.font = AtlasLogUi.FindFont();
        view.Make();
        return view;
    }

    Text Line(string name, Transform parent, int size, Color colour, TextAnchor align, float ink = 0f)
    {
        var t = AtlasLogUi.NewText(name, parent, font, "", size, colour, align, true);
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = MinType; t.resizeTextMaxSize = size;
        if (ink > 0f) { ThemedButton.StyleLabel(t, ink); t.color = colour; }
        return t;
    }

    // THE GAME'S OWN PAUSED!! lettering (PausedLabel.Letter), for the stamp and for ALL YOURS!.
    Text Lettering(string name, Transform parent, string word, out PausedLabelGradient fill, out Outline contour, out Shadow shadow)
    {
        var t = AtlasLogUi.NewText(name, parent, WorldBanner.OrbitronOrBuiltin(), word, Mathf.RoundToInt(PausedLabel.LetterPx), Color.white, TextAnchor.MiddleCenter, false);
        t.fontStyle = FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.supportRichText = false; t.raycastTarget = false;
        PausedLabel.Letter(t, PausedLabel.LetterPx, out fill, out contour, out shadow);
        return t;
    }

    void Make()
    {
        dim = AtlasLogUi.NewImage("Dim", canvas.transform, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, 0f));
        dim.raycastTarget = true;   // nothing under the vault takes a tap
        AtlasLogUi.Stretch(dim.rectTransform);
        kick = AtlasLogUi.NewImage("Kick", canvas.transform, null, AkiraPalette.WithAlpha(AkiraPalette.Bone, 0f));
        AtlasLogUi.Stretch(kick.rectTransform);
        kick.enabled = false;
        root = AtlasLogUi.NewRect("Vault", canvas.transform);
        chrome = AtlasLogUi.NewRect("Chrome", root);
        chrome.anchorMin = chrome.anchorMax = chrome.pivot = new Vector2(.5f, .5f);
        chrome.anchoredPosition = Vector2.zero; chrome.sizeDelta = Vector2.zero;
        chromeGroup = chrome.gameObject.AddComponent<CanvasGroup>(); chromeGroup.blocksRaycasts = false;
        stampBox = AtlasLogUi.NewRect("Stamp", chrome);
        stampGroup = stampBox.gameObject.AddComponent<CanvasGroup>(); stampGroup.blocksRaycasts = false;
        stamp = Lettering("StampWord", stampBox, PauseSlam.Caption, out stampGradient, out stampContour, out stampShadow);
        head = Line("Head", chrome, HeadSize, TagPalette.Reward, TextAnchor.MiddleCenter, 2f);
        // THE SHOWER AND THE SPARKS ARE DRAWN BEHIND THE TILES (made before them, so they sit under them): a sparkle never covers a tile's words
        for (int i = 0; i < confetti.Length; i++) { confetti[i] = AtlasLogUi.NewImage("Confetti" + i, root, null, Color.white); confetti[i].enabled = false; }
        for (int i = 0; i < dust.Length; i++) { dust[i] = AtlasLogUi.NewImage("Dust" + i, root, null, Color.white); dust[i].preserveAspect = true; dust[i].enabled = false; }
        for (int i = 0; i < bits.Length; i++) { bits[i] = AtlasLogUi.NewImage("Bit" + i, root, null, Color.white); bits[i].enabled = false; }
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = AtlasLogUi.NewRect("Slot" + i, root);
            groups[i] = slots[i].gameObject.AddComponent<CanvasGroup>(); groups[i].blocksRaycasts = false;
            plates[i] = ThemedButton.NewPlate("Plate", slots[i], TagPalette.Neutral);
            icons[i] = AtlasLogUi.NewImage("Icon", slots[i], null, Color.white); icons[i].preserveAspect = true;
            shineMasks[i] = AtlasLogUi.NewRect("ShineMask", slots[i]);
            shineMasks[i].gameObject.AddComponent<RectMask2D>();
            shines[i] = AtlasLogUi.NewImage("Shine", shineMasks[i], null, AkiraPalette.WithAlpha(AkiraPalette.Bone, .5f));
            shines[i].enabled = false;
            names[i] = Line("Name", slots[i], NameSize, AkiraPalette.Bone, TextAnchor.UpperCenter, ThemedButton.LabelInk);
            names[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            levels[i] = Line("Level", slots[i], LevelSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        }
        calloutBox = AtlasLogUi.NewRect("Callout", chrome);
        calloutGroup = calloutBox.gameObject.AddComponent<CanvasGroup>(); calloutGroup.blocksRaycasts = false; calloutGroup.alpha = 0f;
        callout = Line("CalloutText", calloutBox, CalloutSize, TagPalette.Reward, TextAnchor.MiddleCenter, 2f);
        promptBox = AtlasLogUi.NewRect("Prompt", canvas.transform);
        promptGroup = promptBox.gameObject.AddComponent<CanvasGroup>(); promptGroup.blocksRaycasts = false;
        promptPlate = ThemedButton.NewPlate("Plate", promptBox, TagPalette.Reward);
        promptLabel = Line("Label", promptBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        promptLabel.text = PromptWord;
        promptBox.gameObject.SetActive(false);
        canvas.gameObject.SetActive(false);
    }

    // The vault's words are built here, once per vault: the line's counting tags, the evolution callouts.
    public void Show(PickCard[] cards, BoxTier boxTier, int version)
    {
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
        HoldHint(true);
        if (version != shownVersion)
        {
            shownVersion = version;
            if (resolving) ClearResolve();
            count = Mathf.Clamp(cards.Length, 0, DronePicks.VaultMax);
            tier = boxTier; shownCallout = -1; lastKick = -1f;
            fxLevel = VaultLine.FxLevel(cards, boxTier);
            for (int b = 0; b < bits.Length; b++) if (bits[b].enabled) bits[b].enabled = false;   // (nothing of the last vault stays lit)
            for (int s = 0; s < shines.Length; s++) if (shines[s].enabled) shines[s].enabled = false;
            for (int d = 0; d < dust.Length; d++) if (dust[d].enabled) dust[d].enabled = false;
            for (int c = 0; c < confetti.Length; c++) if (confetti[c].enabled) confetti[c].enabled = false;
            string title = DronePicks.LineTitle ?? (boxTier == BoxTier.Normal ? "" : BoxGifts.TierWord(boxTier) + " ") + "BOSS VAULT";
            head.text = title;
            for (int i = 0; i < slots.Length; i++)
            {
                bool on = i < count;
                if (slots[i].gameObject.activeSelf != on) slots[i].gameObject.SetActive(on);
                if (!on) continue;
                var c = cards[i];
                Color rc = DronePickDeck.RarityColour(c.rarity);
                rarityColours[i] = rc;
                plates[i].color = rc;
                icons[i].sprite = DronePickView.IconFor(c);
                icons[i].enabled = icons[i].sprite != null;
                names[i].text = DronePickDeck.Title(c);
                levels[i].color = rc;
                evolved[i] = c.kind == PickKind.Combo || c.kind == PickKind.Fusion;
                evolvedLines[i] = evolved[i] ? (c.kind == PickKind.Fusion ? "FUSED: " : "EVOLVED: ") + DroneTypes.Name(c.type).ToUpperInvariant() + "!" : null;
                levelStrings[i] = LevelWords(c);
                levels[i].text = levelStrings[i][0];
            }
            callout.text = "";
            layoutDirty = true;
        }
        Rect safe = AtlasLogUi.SafeAreaUnits(canvas);
        if (layoutDirty || safe != laidOutSafe || canvas.scaleFactor != laidOutScale) Layout();
    }

    // The tag's words, step by step: LV 3 then LV 3>4; NEW then NEW . LV 2; the dust counting up; a fusion EVOLVED!
    static string[] LevelWords(PickCard c)
    {
        switch (c.kind)
        {
            case PickKind.LevelUp:
            {
                int steps = Mathf.Max(1, c.to - c.from);
                var w = new string[steps + 1];
                for (int s = 0; s < steps; s++) w[s] = "LV " + (c.from + s);
                w[steps] = DronePickDeck.LevelLine(c);
                return w;
            }
            case PickKind.NewType: return new[] { "NEW", DronePickDeck.LevelLine(c) };
            case PickKind.Combo: return new[] { "EVOLVED!" };
            case PickKind.Fusion: return new[] { "FUSED!" };
            case PickKind.Dust:
            {
                int total = Mathf.RoundToInt(c.dust);
                var w = new string[5];
                for (int s = 0; s < 5; s++) w[s] = "+" + (total * s / 4);
                return w;
            }
            default: return new[] { DronePickDeck.LevelLine(c) };
        }
    }

    public void Hide()
    {
        if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
        HoldHint(false);
        if (resolving) ClearResolve();
        shownVersion = -1; layoutDirty = true;
    }

    public void Layout()
    {
        Rect safe = AtlasLogUi.SafeAreaUnits(canvas);
        laidOutSafe = safe; laidOutScale = canvas.scaleFactor;
        safe = PickHudClear.Apply(canvas, safe);
        if (safe.width < 1f || safe.height < 1f) return;
        layoutDirty = false;
        int n = Mathf.Max(1, count), cols, rows;
        float width = Mathf.Min(RowWidthMax, safe.width - 2f * SideMargin);
        cardScale = 1f;
        if (n <= BigCards)
        {
            // one row where the cards stay clearly large in it, else two abreast; always between the rails
            Rect screenSafe = ScreenInfo.SafeArea;
            float room = Mathf.Min(width, safe.width * TopBand.LaneRect(screenSafe, ScreenInfo.Size).width / Mathf.Max(1f, screenSafe.width) - 2f * LaneGap);
            cols = n;
            cardScale = CardScale(room, cols);
            if (cardScale < BigEnough && n > 2) { cols = 2; cardScale = CardScale(room, cols); }
            rows = Mathf.CeilToInt(n / (float)cols);
            slotW = VaultLine.MaxCell * cardScale;
        }
        else
        {
            VaultLine.Grid(n, width, out cols, out rows);
            slotW = Mathf.Min(VaultLine.MaxCell, (width - (cols - 1) * VaultLine.CellGap) / cols);
        }
        float pad = 10f * cardScale, icon = slotW * .55f, nameH = 50f * cardScale, levelH = 28f * cardScale, inset = 7f * cardScale;
        slotH = pad + icon + 4f + levelH + nameH + pad;
        float lineH = rows * slotH + (rows - 1) * VaultLine.CellGap;
        float total = StampH + HeadH + VGap + lineH + VGap + CalloutH;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = rootCentre = safe.center;
        root.sizeDelta = new Vector2(width, total);
        float fit = Mathf.Min(1f, (safe.height - 2f * SideMargin) / total);
        root.localScale = new Vector3(fit, fit, 1f);
        float top = total * .5f;
        // the stamp: PAUSED!! as big as its box and the screen allow
        float stampH = StampH - 12f, stampPx = stampH * .85f, availW = width - 2f * SideMargin;
        stamp.fontSize = Mathf.RoundToInt(stampPx);
        float pw = stamp.preferredWidth;
        if (pw > availW) { stampPx *= availW / pw; stamp.fontSize = Mathf.RoundToInt(stampPx); pw = stamp.preferredWidth; }
        PausedLabel.ScaleLettering(stampContour, stampShadow, stampPx);
        float groupW = Mathf.Min(availW, pw + 24f);
        AtlasLogUi.Place(stampBox, new Rect(-width * .5f, top - 2f - stampH, width, stampH));
        AtlasLogUi.Place(stamp.rectTransform, new Rect(-groupW * .5f, -stampH * .5f, groupW, stampH));
        stampMaxScale = Mathf.Max(1f, (safe.width - 2f * SideMargin) / Mathf.Max(1f, groupW * fit));
        AtlasLogUi.Place(head.rectTransform, new Rect(-width * .5f, top - StampH - HeadH, width, HeadH - 4f));
        // the row(s), each centred
        float y = top - StampH - HeadH - VGap;
        origin = new Vector2(0f, y - lineH * .5f);
        for (int i = 0; i < count; i++)
        {
            int r = i / cols, inRow = Mathf.Min(cols, n - r * cols), c = i - r * cols;
            float rowW = inRow * slotW + (inRow - 1) * VaultLine.CellGap;
            float x = -rowW * .5f + c * (slotW + VaultLine.CellGap), yy = y - r * (slotH + VaultLine.CellGap);
            rest[i] = new Vector2(x + slotW * .5f, yy - slotH * .5f);
            AtlasLogUi.Place(slots[i], new Rect(x, yy - slotH, slotW, slotH));
            ThemedButton.FitBorder(plates[i], slotH);
            AtlasLogUi.Place(icons[i].rectTransform, new Rect(-icon * .5f, slotH * .5f - pad - icon, icon, icon));
            AtlasLogUi.Place(levels[i].rectTransform, new Rect(-slotW * .5f + inset, -slotH * .5f + pad + nameH, slotW - 2f * inset - 6f, levelH));
            // (inside the plate's face, which stops short of its cut corner and edge on the right)
            AtlasLogUi.Place(names[i].rectTransform, new Rect(-slotW * .465f, -slotH * .5f + pad, slotW * .91f, nameH));
            OneSizeText.Apply(names[i], NameFloor, Mathf.RoundToInt(NameSize * cardScale));
            OneSizeText.FitNow(names[i]);
            levels[i].resizeTextMaxSize = levels[i].fontSize = Mathf.RoundToInt(LevelSize * cardScale);
            AtlasLogUi.Place(shineMasks[i], new Rect(-slotW * .5f + 5f, -slotH * .5f + 5f, slotW - 10f, slotH - 10f));
            AtlasLogUi.Place(shines[i].rectTransform, new Rect(-12f * cardScale, -slotH * .7f, 24f * cardScale, slotH * 1.4f));
            shines[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        }
        float ly = y - lineH - VGap;
        AtlasLogUi.Place(calloutBox, new Rect(-width * .5f, ly - CalloutH, width, CalloutH));
        AtlasLogUi.Place(callout.rectTransform, new Rect(-width * .5f + 8f, -CalloutH * .5f, width - 16f, CalloutH));
        // HOLD TO FLY: low on the safe area (the canvas, not the vault: it is not scaled with it)
        float ph = ThemedButton.ReferenceHeight, ppw = Mathf.Min(420f, safe.width - 2f * SideMargin);
        AtlasLogUi.Place(promptBox, new Rect(safe.center.x - ppw * .5f, safe.yMin + safe.height * .3f - ph * .5f, ppw, ph));
        AtlasLogUi.Place(promptLabel.rectTransform, new Rect(-ppw * .5f + 18f, -ph * .5f + 10f, ppw - 36f, ph - 20f));
        ThemedButton.FitBorder(promptPlate, ph);
    }

    // How large `cols` cards abreast can stand in `room` canvas units, against a full tile.
    static float CardScale(float room, int cols) { return Mathf.Clamp((room - (cols - 1) * VaultLine.CellGap) / (cols * VaultLine.MaxCell), SmallestScale, BigScale); }

    // Allocation-free 0..1 noise for the confetti.
    static float Noise(int i, int k) { float s = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.5453f; return s - Mathf.Floor(s); }

    // One frame. since: seconds since PAUSED! slammed (the stamp); deal: seconds since the vault opened (the line; a skipped reveal passes a large number).
    public void Animate(float since, float deal)
    {
        float st = Mathf.Min(since, PauseSlam.Settled);
        float sc = PauseSlam.BodyScale(st);
        Vector2 sq = PauseSlam.Squash(st);
        var scale = new Vector3(Mathf.Min(sc * sq.x, stampMaxScale), Mathf.Min(sc * sq.y, stampMaxScale), 1f);
        if (stampBox.localScale != scale) stampBox.localScale = scale;
        float sa = since <= 0f ? 0f : Mathf.Clamp01(since / .03f);
        if (stampGroup.alpha != sa) stampGroup.alpha = sa;
        var d = AkiraPalette.WithAlpha(AkiraPalette.Night0, DimBase * Mathf.Clamp01(deal / .2f));
        if (!resolving && dim.color != d) dim.color = d;
        int n = count;
        float finalAt = VaultLine.FinalAt(n);
        var fx = VaultLine.Fx[Mathf.Clamp(fxLevel, 0, VaultLine.Fx.Length - 1)];
        int lastEvolved = -1;
        float lastEvolvedAt = -1f;
        for (int i = 0; i < n; i++)
        {
            float t = deal - VaultLine.LandAt(i, n), u = t / VaultLine.PopSeconds;
            float alpha = Mathf.Clamp01(u * 5f);
            if (groups[i].alpha != alpha) groups[i].alpha = alpha;
            if (u <= 0f)
            {
                // (not landed yet: nothing of it is lit, however the clock got here)
                if (shines[i].enabled) shines[i].enabled = false;
                for (int b = 0; b < BurstBits; b++) { var off = bits[i * BurstBits + b]; if (off.enabled) off.enabled = false; }
                continue;
            }
            // out of the opening and into its place, with an overshoot
            float k = AtlasLogUi.EaseOutCubic(u), s = Mathf.LerpUnclamped(.25f, 1f, AtlasLogUi.EaseOutBack(u));
            if (t >= VaultLine.PopSeconds) s += fx.boost * Mathf.Max(0f, 1f - (t - VaultLine.PopSeconds) / .2f);   // (a bigger reward kicks harder as it lands)
            var at = Vector2.LerpUnclamped(origin, rest[i], k);
            if (slots[i].anchoredPosition != at) slots[i].anchoredPosition = at;
            var ss = new Vector3(s, s, 1f);
            if (slots[i].localScale != ss) slots[i].localScale = ss;
            float landed = t - VaultLine.PopSeconds;   // seconds since it landed
            // the rarity colour is on the plate; a bone flash as it lands
            float flash = landed < 0f ? 1f : 1f - Mathf.Clamp01(landed / .25f);
            var plate = Color.Lerp(rarityColours[i], AkiraPalette.Bone, flash * .8f);
            if (plates[i].color != plate) plates[i].color = plate;
            // the shine sweeps once across the plate
            float shAll = landed / VaultLine.ShineSeconds, sh = shAll - Mathf.Floor(shAll);
            bool shining = landed >= 0f && shAll < fx.sweeps;
            if (shines[i].enabled != shining) shines[i].enabled = shining;
            if (shining)
            {
                var p = new Vector2(Mathf.Lerp(-slotW * .7f, slotW * .7f, AtlasLogUi.EaseOutCubic(sh)), 0f);
                if (shines[i].rectTransform.anchoredPosition != p) shines[i].rectTransform.anchoredPosition = p;
            }
            // the tag counts up
            int steps = levelStrings[i].Length - 1;
            int step = landed < VaultLine.CountDelay ? 0 : Mathf.Min(steps, Mathf.FloorToInt((landed - VaultLine.CountDelay) / VaultLine.CountStep) + 1);
            string word = levelStrings[i][step];
            if (levels[i].text != word) levels[i].text = word;
            // the burst, in its rarity colour and bone
            float bt = landed / BurstSeconds;
            for (int b = 0; b < BurstBits; b++)
            {
                var bit = bits[i * BurstBits + b];
                bool on = landed >= 0f && bt < 1f && b < fx.bits;
                if (bit.enabled != on) bit.enabled = on;
                if (!on) continue;
                float ang = (b + .5f) / fx.bits * Mathf.PI * 2f + i, r = BurstRadius * cardScale * AtlasLogUi.EaseOutCubic(bt) * (b % 2 == 0 ? 1f : .62f);
                var c0 = rest[i];
                AtlasLogUi.Place(bit.rectTransform, new Rect(c0.x + Mathf.Cos(ang) * r - BurstBit * .5f, c0.y + Mathf.Sin(ang) * r - BurstBit * .5f, BurstBit, BurstBit));
                var col = b % 2 == 0 ? rarityColours[i] : AkiraPalette.Bone; col.a = 1f - bt;
                if (bit.color != col) bit.color = col;
            }
            if (evolved[i] && landed >= 0f && VaultLine.LandAt(i, n) > lastEvolvedAt) { lastEvolved = i; lastEvolvedAt = VaultLine.LandAt(i, n); }
        }
        // EVOLVED: NAME! under the row, popping in as the fusion lands
        if (lastEvolved != shownCallout)
        {
            shownCallout = lastEvolved;
            callout.text = lastEvolved >= 0 ? evolvedLines[lastEvolved] : "";
        }
        float ca = lastEvolved >= 0 ? 1f : 0f, cs = 1f;
        if (lastEvolved >= 0) { float ct = (deal - VaultLine.LandAt(lastEvolved, n) - VaultLine.PopSeconds) / .25f; cs = Mathf.Lerp(1.35f, 1f, AtlasLogUi.EaseOutCubic(ct)); }
        if (calloutGroup.alpha != ca) calloutGroup.alpha = ca;
        var csv = new Vector3(cs, cs, 1f);
        if (calloutBox.localScale != csv) calloutBox.localScale = csv;
        // THE FINAL BURST: a flash and a shower of star dust (its shapes, its twinkle frames) mixed with confetti; the bigger the reward the more
        float ft = deal - finalAt;
        float fa = deal >= finalAt && deal < finalAt + .14f ? fx.flash * (1f - (deal - finalAt) / .14f) : 0f;
        if (fa != lastKick)
        {
            lastKick = fa; kick.enabled = fa > 0f;
            if (fa > 0f) kick.color = AkiraPalette.WithAlpha(fxLevel >= 2 ? TagPalette.Reward : AkiraPalette.Bone, fa);
        }
        if (dustShapes == null) LoadShapes();
        for (int i = 0; i < confetti.Length; i++)
        {
            float life = fx.shower * (.7f + .3f * Noise(i, 3));
            bool on = ft >= 0f && ft < life && i < fx.confetti;
            if (confetti[i].enabled != on) confetti[i].enabled = on;
            if (!on) continue;
            Shower(confetti[i].rectTransform, i, 11, ft, 360f, 420f);
            var rt = confetti[i].rectTransform;
            rt.localRotation = Quaternion.Euler(0f, 0f, Noise(i, 5) * 360f + ft * 420f);
            float size = 8f + 6f * Noise(i, 4);
            rt.sizeDelta = new Vector2(size, size);
            var col = i % 3 == 0 ? TagPalette.Reward : i % 3 == 1 ? TagPalette.Info : AkiraPalette.VioletHi;
            col.a = 1f - Mathf.Clamp01((ft - life * .7f) / (life * .3f));
            if (confetti[i].color != col) confetti[i].color = col;
        }
        for (int i = 0; i < dust.Length; i++)
        {
            float life = fx.shower * (.75f + .25f * Noise(i, 13));
            bool on = ft >= 0f && ft < life && i < fx.dust;
            if (on && dustShapes != null) { var frames = dustShapes[i % dustShapes.Length]; on = frames != null && frames.Length > 0; }
            if (dust[i].enabled != on) dust[i].enabled = on;
            if (!on) continue;
            var fr = dustShapes[i % dustShapes.Length];
            var sprite = fr[(i + Mathf.FloorToInt(ft * 14f)) % fr.Length];   // (the twinkle: 1 / 3 / 5 frames by size)
            if (dust[i].sprite != sprite) dust[i].sprite = sprite;
            Shower(dust[i].rectTransform, i, 23, ft, 300f, 380f);
            float pop = Mathf.Min(1f, ft / .12f), size = (26f + 16f * Noise(i, 14)) * pop;
            dust[i].rectTransform.sizeDelta = new Vector2(size, size);
            var col = Color.white; col.a = 1f - Mathf.Clamp01((ft - life * .7f) / (life * .3f));
            if (dust[i].color != col) dust[i].color = col;
        }
    }

    // One piece of the shower: out of the row's middle in a wide fan, up first, then falling.
    void Shower(RectTransform rt, int i, int salt, float ft, float minSpeed, float spread)
    {
        float ang = Mathf.PI * .5f + (Noise(i, salt) - .5f) * 2.8f, speed = minSpeed + spread * Noise(i, salt + 1);
        var o = origin + new Vector2(0f, 20f);
        var p = o + new Vector2(Mathf.Cos(ang) * speed * ft, Mathf.Sin(ang) * speed * ft - 560f * ft * ft);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = p;
    }

    // The shower's shapes, loaded once: the three fraction bits, then the star's small / medium / large with 1 / 3 / 5 twinkle frames
    // of their idle flipbooks (the dust art of the pickups).
    static void LoadShapes()
    {
        var list = new System.Collections.Generic.List<Sprite[]>();
        foreach (int q in new[] { 1, 2, 3 }) { var s = DustBitPickup.Art(q); if (s != null) list.Add(new[] { s }); }
        string[] roots = { "dustsm_idle_", "dustmd_idle_", "dust_idle_" };
        for (int k = 0; k < roots.Length; k++)
        {
            var frames = new System.Collections.Generic.List<Sprite>();
            for (int f = 0; f < twinkles[k]; f++)
            {
                var s = Resources.Load<Sprite>(PickupArt.Root + roots[k] + (f * 10 / twinkles[k]));
                if (s != null) frames.Add(s);
            }
            if (frames.Count == 0) { var s = StarDustArt.Get((DustSize)k); if (s != null) frames.Add(s); }
            if (frames.Count > 0) list.Add(frames.ToArray());
        }
        dustShapes = list.ToArray();
    }

    // Everything landed (stills, tests).
    public void Snap() { Animate(60f, VaultLine.Length(count) + 5f); }

    // Every item flies into its own drone, one after another (targets: screen pixels, one per item).
    public void BeginFlyAll(Vector2[] targets, int n, float now)
    {
        resolving = true; flyStart = now;
        dim.raycastTarget = false;
        n = Mathf.Min(n, Mathf.Min(count, targets.Length));
        for (int i = 0; i < count; i++)
        {
            Vector2 local;
            if (i >= n || !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, targets[i], null, out local)) local = rest[i] + new Vector2(0f, -slotH);
            flyTo[i] = local;
        }
        flyDuration = FlySeconds + Mathf.Max(0, n - 1) * FlyGap + FadeSeconds;
    }

    public void AnimateResolve(float now, bool prompt)
    {
        if (!resolving) return;
        float t = now - flyStart, kAll = Mathf.Clamp01(t / Mathf.Max(.01f, flyDuration));
        var d = AkiraPalette.WithAlpha(AkiraPalette.Night0, DimBase * (prompt ? Mathf.Lerp(1f, .25f, kAll) : 1f - kAll));
        if (dim.color != d) dim.color = d;
        chromeGroup.alpha = 1f - Mathf.Clamp01(kAll * 3f);
        if (kick.enabled) kick.enabled = false;
        for (int i = 0; i < count; i++)
        {
            float k = Mathf.Clamp01((t - i * FlyGap) / FlySeconds), ease = k * k * (3f - 2f * k);
            var p = Vector2.Lerp(rest[i], flyTo[i], ease);
            p.y += Mathf.Sin(k * Mathf.PI) * 60f;
            slots[i].anchoredPosition = p;
            float s2 = Mathf.Lerp(1f, .16f, ease);
            slots[i].localScale = new Vector3(s2, s2, 1f);
            groups[i].alpha = 1f - Mathf.Clamp01((k - .8f) / .2f);
            for (int b = 0; b < BurstBits; b++) { var bit = bits[i * BurstBits + b]; if (bit.enabled) bit.enabled = false; }
        }
        for (int i = 0; i < confetti.Length; i++) if (confetti[i].enabled) confetti[i].enabled = false;
        for (int i = 0; i < dust.Length; i++) if (dust[i].enabled) dust[i].enabled = false;
        bool showPrompt = prompt && t > flyDuration - FadeSeconds - FlySeconds * .4f;
        if (promptBox.gameObject.activeSelf != showPrompt) promptBox.gameObject.SetActive(showPrompt);
        if (showPrompt) promptGroup.alpha = .72f + .28f * Mathf.Sin(now * 6f);
    }

    void ClearResolve()
    {
        resolving = false;
        dim.raycastTarget = true;
        chromeGroup.alpha = 1f;
        for (int i = 0; i < slots.Length; i++) { slots[i].localScale = Vector3.one; groups[i].alpha = 1f; }
        for (int i = 0; i < bits.Length; i++) bits[i].enabled = false;
        if (promptBox.gameObject.activeSelf) promptBox.gameObject.SetActive(false);
    }

    // THE PAUSED SCREEN'S OWN "Place finger on screen." is held off while the vault is up, given back when it goes.
    void HoldHint(bool hold)
    {
        if (hold == hintHeld) return;
        hintHeld = hold;
        if (hold && fingerHint == null)
        {
            var go = SceneUtil.FindAny("placeFingerHereText");
            fingerHint = go != null ? go.GetComponent<Text>() : null;
        }
        if (fingerHint != null) fingerHint.enabled = !hold;
    }
    void OnDestroy() { if (hintHeld) HoldHint(false); }
}

// THE POPUPS STAY UNDER THE HUD (user, 2026-12-20: the PAUSED!! title must never overlap the score board, on any aspect): the pick's and the
// vault's layouts take the safe area below the score board (HudStyler.HudRoot), never less than its lower 40 percent.
public static class PickHudClear
{
    public const float Gap = 10f;
    static readonly Vector3[] corners = new Vector3[4];
    // The score board's root (HudStyler.HudRoot), null when the scene has none.
    public static RectTransform Board()
    {
        var styler = Object.FindFirstObjectByType<HudStyler>();
        return styler != null ? styler.HudRoot : null;
    }
    public static Rect Apply(Canvas canvas, Rect safe)
    {
        var board = Board();
        if (board == null || !board.gameObject.activeInHierarchy) return safe;
        float sf = Mathf.Max(canvas.scaleFactor, .0001f), half = ((RectTransform)canvas.transform).rect.height * .5f;
        float bottom = float.MaxValue;
        board.GetWorldCorners(corners);   // (an overlay canvas: world corners are screen pixels)
        bottom = Mathf.Min(bottom, Mathf.Min(corners[0].y, corners[1].y) / sf - half);
        if (bottom == float.MaxValue) return safe;
        float yMax = Mathf.Max(bottom - Gap, safe.yMin + safe.height * .4f);
        return yMax >= safe.yMax ? safe : Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, yMax);
    }
}
