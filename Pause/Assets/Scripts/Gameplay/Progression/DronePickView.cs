using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The pick's screen (DronePicks): a dimmed, frozen run under three cards stacked as rows, a heading over them, the
// banish line and the reroll button under them. Built in code on its own overlay canvas (CodexUi.NewOverlayCanvas: the
// shared 800 x 1280 reference with the physical tap / text floor), laid out inside the safe area every time it shows.
//
// THE GAME'S OWN TEXT AND BUTTON STYLE (user, 2026-12-14: "texts that were outside the realm of our standard"), the same
// as the offer cards (DustOfferCard, UpgradeOfferCard):
//   plates    every card and the REROLL button are the themed cut-corner plate (ThemedButton: DeathPanel/dp_button),
//             tinted with the card's rarity colour / the button's accent
//   type      the HUD's font, ALL CAPS, bold; headings and titles BONE (or a TagPalette role) with an INK stroke
//             (ThemedButton.StyleLabel: 2 units on the 44 heading, 1.5 on a 30 title and the 28 button label), body 20
//             BONE, fine print 16-18 MUTED / the rarity colour. Nothing under 16.
//   colour    only palette colours (DronePickDeck.RarityColour: TagPalette / AkiraPalette); TagPaletteTest keeps raw
//             colours out of every file of this feature
//   words     the catch line's notation (DroneUpgradeView): "LV 2\u21924", parts joined with " \u00b7 "
//
//   LEVEL 4                                  (or ELITE CHEST, BOSS VAULT 2 / 3)
//   PICK ONE UPGRADE
//   [icon]  CRIT                  LV 2>4     one row per card, its plate in the rarity's colour
//           20% OF ITS HITS DO TRIPLE DAMAGE
//           RARE . SHOT . DRONE 2
//   ...
//   SWIPE A NEW CARD SIDEWAYS TO BANISH IT (3 LEFT)
//   [ REROLL  (pause) 1  (dust) 15 ]         both costs, each with its icon: one pause, and this run's star dust
//   1 PAUSE (3 LEFT) + 15 OF THIS RUN'S 212 STAR DUST
//
// The rows shrink with the safe area's height (RowMin..RowMax) and never leave it; every line is fitted to its box
// (best fit, never under MinType) so the longest name and the fusion lines stay inside the card on the narrowest phone.
// The cards land one after another (the reel: LandGap apart, a bone flash on the plate); taps count once they are down.
public sealed class DronePickView : MonoBehaviour
{
    public const string CanvasName = "~DronePick";
    public const int SortingOrder = 640;   // over the HUD and the pause label, under a first-time hint chip (645)
    public const float RowMax = 176f, RowMin = 132f, RowGap = 12f, RowWidthMax = 720f, SideMargin = 16f;
    public const float HeadHeight = 104f, FootHeight = 168f, RerollWidth = 460f, RerollHeight = ThemedButton.ReferenceHeight;
    public const float LandGap = .14f, LandSeconds = .2f, FlashSeconds = .3f;
    public const int HeadSize = 44, SubSize = 22, NameSize = 30, LevelSize = 24, BodySize = 20, MetaSize = 18, HintSize = 16, ButtonSize = 28;
    public const int MinType = 16;
    public const float HeadInk = 2f;

    Canvas canvas;
    RectTransform root;
    Image dim;
    Text head, sub, banishLine, rerollLabel, rerollCost, rerollPauses, rerollNote;
    Image rerollPlate, rerollIcon, rerollPauseIcon;
    RectTransform rerollBox;
    Font font;
    readonly RectTransform[] rows = new RectTransform[DronePickDeck.Cards];
    readonly CanvasGroup[] groups = new CanvasGroup[DronePickDeck.Cards];
    readonly Image[] plates = new Image[DronePickDeck.Cards], icons = new Image[DronePickDeck.Cards];
    readonly Text[] names = new Text[DronePickDeck.Cards], levelLines = new Text[DronePickDeck.Cards], bodies = new Text[DronePickDeck.Cards], metas = new Text[DronePickDeck.Cards];
    readonly Color[] rarityColours = new Color[DronePickDeck.Cards];
    readonly Vector2[] rest = new Vector2[DronePickDeck.Cards];
    int shownVersion = -1;
    // what the footer and the layout last showed: words and layout are redone only when these change, not every frame
    int shownBanishes = -1, shownCost = -1, shownPauses = -1, shownDust = -1, shownCanReroll = -1;
    Rect laidOutSafe;
    float laidOutScale = -1f;
    bool layoutDirty = true;
    float rowHeight = RowMax, rowWidth = RowWidthMax;

    public Canvas Ui { get { return canvas; } }
    public RectTransform Row(int i) { return rows[i]; }
    public RectTransform RerollBox { get { return rerollBox; } }
    public Image RerollPlate { get { return rerollPlate; } }
    public Image RowPlate(int i) { return plates[i]; }
    public Text RerollLabel { get { return rerollLabel; } }
    public Text RerollCost { get { return rerollCost; } }
    public Image RerollIcon { get { return rerollIcon; } }
    public Text RerollPauses { get { return rerollPauses; } }
    public Image RerollPauseIcon { get { return rerollPauseIcon; } }
    public Text Head { get { return head; } }
    public Text Name(int i) { return names[i]; }
    public Text Body(int i) { return bodies[i]; }
    public float RowHeight { get { return rowHeight; } }
    public bool Shown { get { return canvas != null && canvas.gameObject.activeSelf; } }
    // Every line of type on the screen (tests: nothing clips, nothing under MinType).
    public IEnumerable<Text> Texts
    {
        get
        {
            yield return head; yield return sub; yield return banishLine; yield return rerollLabel; yield return rerollPauses; yield return rerollCost; yield return rerollNote;
            for (int i = 0; i < rows.Length; i++) { yield return names[i]; yield return levelLines[i]; yield return bodies[i]; yield return metas[i]; }
        }
    }
    // Every card has landed: taps count.
    public static bool Landed(float since) { return since >= LandGap * (DronePickDeck.Cards - 1) + LandSeconds; }

    public static DronePickView Build()
    {
        var c = CodexUi.NewOverlayCanvas(CanvasName, SortingOrder, true);
        var view = c.gameObject.AddComponent<DronePickView>();
        view.canvas = c;
        view.font = CodexUi.FindFont();
        view.Make();
        return view;
    }

    // A line fitted to its box: wraps, never spills, shrinks to MinType at most.
    Text Line(string name, Transform parent, int size, Color colour, TextAnchor align, float ink = 0f)
    {
        var t = CodexUi.NewText(name, parent, font, "", size, colour, align, true);
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = MinType; t.resizeTextMaxSize = size;
        if (ink > 0f) { ThemedButton.StyleLabel(t, ink); t.color = colour; }
        return t;
    }

    void Make()
    {
        dim = CodexUi.NewImage("Dim", canvas.transform, null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .86f));
        dim.raycastTarget = true;   // nothing under the pick takes a tap (the pause menu's Home / Replay)
        CodexUi.Stretch(dim.rectTransform);
        root = CodexUi.NewRect("Pick", canvas.transform);
        head = Line("Head", root, HeadSize, TagPalette.Reward, TextAnchor.MiddleCenter, HeadInk);
        sub = Line("Sub", root, SubSize, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        sub.text = SubLine;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = CodexUi.NewRect("Card" + i, root);
            groups[i] = rows[i].gameObject.AddComponent<CanvasGroup>();
            groups[i].blocksRaycasts = false;
            plates[i] = ThemedButton.NewPlate("Plate", rows[i], TagPalette.Neutral);
            icons[i] = CodexUi.NewImage("Icon", rows[i], null, Color.white);
            icons[i].preserveAspect = true;
            names[i] = Line("Name", rows[i], NameSize, AkiraPalette.Bone, TextAnchor.MiddleLeft, ThemedButton.LabelInk);
            levelLines[i] = Line("Level", rows[i], LevelSize, AkiraPalette.Bone, TextAnchor.MiddleRight, ThemedButton.LabelInk);
            bodies[i] = Line("Body", rows[i], BodySize, AkiraPalette.Bone, TextAnchor.UpperLeft);
            metas[i] = Line("Meta", rows[i], MetaSize, AkiraPalette.Bone, TextAnchor.MiddleLeft);
        }
        banishLine = Line("Banish", root, HintSize, TagPalette.Muted, TextAnchor.MiddleCenter);
        rerollBox = CodexUi.NewRect("Reroll", root);
        rerollPlate = ThemedButton.NewPlate("Plate", rerollBox, TagPalette.Info);
        rerollLabel = Line("Label", rerollBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        rerollLabel.text = RerollWord;
        // both costs, each with its own icon: the PAUSED icon's slanted red bars (user, 2026-12-14: "instead of the pause atom
        // ... the pause red lines"; the drawing the time-stopped hint chip and the in-run PAUSED icon use) and the star dust
        rerollPauseIcon = CodexUi.NewImage("Pause", rerollBox, PauseBars(), Color.white);
        rerollPauseIcon.preserveAspect = true;
        rerollPauses = Line("Pauses", rerollBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        rerollPauses.text = DronePicks.RerollPauseCost.ToString();
        rerollIcon = CodexUi.NewImage("Dust", rerollBox, StarDustArt.Get(DustSize.Large), Color.white);
        rerollIcon.preserveAspect = true;
        rerollCost = Line("Cost", rerollBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        rerollNote = Line("RerollNote", root, HintSize, TagPalette.Muted, TextAnchor.MiddleCenter);
        canvas.gameObject.SetActive(false);
    }

    public const string SubLine = "PICK ONE UPGRADE", RerollWord = "REROLL";
    public const float PauseBarsScale = 1.35f;

    // The pause cost's icon: the PAUSED icon's red bars (Resources/PauseGlow, the first variant: no new art), the pause
    // pickup's drawing only if that art were ever missing.
    public static Sprite PauseBars()
    {
        return ScoreHud.PauseIcon();   // (the score board's pause icon: one drawing for a pause everywhere)
    }

    public static string HeadFor(PickSource source, int vaultIndex, int vaultOf, int level)
    {
        if (source == PickSource.EliteChest) return "ELITE CHEST";
        if (source == PickSource.BossVault) return vaultOf > 1 ? "BOSS VAULT  " + vaultIndex + " / " + vaultOf : "BOSS VAULT";
        return "LEVEL " + level;
    }

    // Under the REROLL button: what it costs, or why it is greyed out.
    public static string RerollNote(int pauses, int cost, float runDust)
    {
        int have = Mathf.FloorToInt(Mathf.Max(0f, runDust));
        if (pauses < DronePicks.RerollPauseCost) return "NO PAUSES LEFT TO REROLL";
        if (have < cost) return "NOT ENOUGH STAR DUST THIS RUN: " + have + " OF " + cost;
        return "1 PAUSE (" + pauses + " LEFT) + " + cost + " OF THIS RUN'S " + have + " STAR DUST";
    }
    public static string BanishNote(int left) { return left > 0 ? "SWIPE A NEW CARD SIDEWAYS TO BANISH IT (" + left + " LEFT)" : "NO BANISHES LEFT"; }

    // Puts the cards on show (rebuilds the words only when the pick changed). `rerollCostNow`: this run's star dust the next
    // reroll takes; `runDust`: what the run has collected; `pauses`: the pauses left (a reroll takes one).
    public void Show(PickCard[] cards, PickSource source, int vaultIndex, int vaultOf, int level, int version, bool canReroll, int rerollCostNow, float runDust, int pauses)
    {
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
        if (version != shownVersion)
        {
            shownVersion = version;
            layoutDirty = true;
            head.text = HeadFor(source, vaultIndex, vaultOf, level);
            for (int i = 0; i < rows.Length && i < cards.Length; i++)
            {
                var c = cards[i];
                Color rc = DronePickDeck.RarityColour(c.rarity);
                rarityColours[i] = rc;
                plates[i].color = rc;
                icons[i].sprite = c.kind == PickKind.Dust ? StarDustArt.Get(DustSize.Large) : c.kind == PickKind.Recruit ? Resources.Load<Sprite>(DroneTypes.IconRoot + "recruit") : DroneTypes.Icon(c.type);
                icons[i].enabled = icons[i].sprite != null;
                names[i].text = DronePickDeck.Title(c);
                levelLines[i].text = DronePickDeck.LevelLine(c);
                levelLines[i].color = rc;
                bodies[i].text = DronePickDeck.Body(c);
                metas[i].text = DronePickDeck.Meta(c);
                metas[i].color = rc;
            }
        }
        // the footer's words, only when what they say changed (they used to be formatted every frame the pick was open)
        int banishes = DroneBuild.BanishesLeft, have = Mathf.FloorToInt(Mathf.Max(0f, runDust));
        if (banishes != shownBanishes) { shownBanishes = banishes; banishLine.text = BanishNote(banishes); }
        if (rerollCostNow != shownCost || pauses != shownPauses || have != shownDust)
        {
            if (rerollCostNow != shownCost) { rerollCost.text = rerollCostNow.ToString(); layoutDirty = true; }   // (the button's pieces are sized to it)
            shownCost = rerollCostNow; shownPauses = pauses; shownDust = have;
            rerollNote.text = RerollNote(pauses, rerollCostNow, runDust);
        }
        int can = canReroll ? 1 : 0;
        if (can != shownCanReroll)
        {
            shownCanReroll = can;
            // greyed out when this run has not collected enough
            rerollPlate.color = canReroll ? TagPalette.Info : TagPalette.Muted;
            float a = canReroll ? 1f : .45f;
            CodexUi.SetAlpha(rerollLabel, a); CodexUi.SetAlpha(rerollCost, a); CodexUi.SetAlpha(rerollIcon, a);
            CodexUi.SetAlpha(rerollPauses, a); CodexUi.SetAlpha(rerollPauseIcon, a);
        }
        // the layout, only when its geometry changed (the safe area, the canvas's scale, the cost's width)
        Rect safe = CodexUi.SafeAreaUnits(canvas);
        if (layoutDirty || safe != laidOutSafe || canvas.scaleFactor != laidOutScale) Layout();
    }

    public void Hide()
    {
        if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
        shownVersion = -1;
        shownBanishes = shownCost = shownPauses = shownDust = shownCanReroll = -1;
        layoutDirty = true;
    }

    // Inside the safe area, centred; the rows take what height is left between the heading and the footer.
    public void Layout()
    {
        Rect safe = CodexUi.SafeAreaUnits(canvas);
        laidOutSafe = safe; laidOutScale = canvas.scaleFactor;
        if (safe.width < 1f || safe.height < 1f) return;
        layoutDirty = false;
        rowWidth = Mathf.Min(RowWidthMax, safe.width - 2f * SideMargin);
        float room = safe.height - HeadHeight - FootHeight - 2f * SideMargin - RowGap * (rows.Length - 1);
        rowHeight = Mathf.Clamp(room / rows.Length, RowMin, RowMax);
        float total = HeadHeight + rows.Length * rowHeight + RowGap * (rows.Length - 1) + FootHeight;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = safe.center;
        root.sizeDelta = new Vector2(rowWidth, total);
        // a window too short for even the smallest rows (a landscape desktop window): the whole pick is drawn smaller
        float fit = Mathf.Min(1f, (safe.height - 2f * SideMargin) / total);
        root.localScale = new Vector3(fit, fit, 1f);
        float top = total * .5f;
        CodexUi.Place(head.rectTransform, new Rect(-rowWidth * .5f, top - 62f, rowWidth, 58f));
        CodexUi.Place(sub.rectTransform, new Rect(-rowWidth * .5f, top - 96f, rowWidth, 30f));
        float y = top - HeadHeight;
        // (a short row keeps two lines of body: tighter padding and title)
        bool tight = rowHeight < 150f;
        float pad = tight ? 13f : 18f, icon = Mathf.Min(rowHeight - 2f * pad, 116f);
        float textX = -rowWidth * .5f + pad + icon + 14f, textW = rowWidth - (pad + icon + 14f) - pad;
        float levelW = Mathf.Min(150f, textW * .36f);
        for (int i = 0; i < rows.Length; i++)
        {
            rest[i] = new Vector2(0f, y - rowHeight * .5f);
            CodexUi.Place(rows[i], new Rect(-rowWidth * .5f, y - rowHeight, rowWidth, rowHeight));
            ThemedButton.FitBorder(plates[i], ThemedButton.ReferenceHeight);
            CodexUi.Place(icons[i].rectTransform, new Rect(-rowWidth * .5f + pad, -icon * .5f, icon, icon));
            float h = rowHeight - 2f * pad, nameH = tight ? 34f : 38f, metaH = tight ? 22f : 24f, bodyH = h - nameH - metaH - 4f;
            float ty = rowHeight * .5f - pad;
            CodexUi.Place(names[i].rectTransform, new Rect(textX, ty - nameH, textW - levelW - 8f, nameH));
            CodexUi.Place(levelLines[i].rectTransform, new Rect(textX + textW - levelW, ty - nameH, levelW, nameH));
            CodexUi.Place(bodies[i].rectTransform, new Rect(textX, ty - nameH - 2f - bodyH, textW, bodyH));
            CodexUi.Place(metas[i].rectTransform, new Rect(textX, -rowHeight * .5f + pad, textW, metaH));
            y -= rowHeight + RowGap;
        }
        float foot = -total * .5f + FootHeight;
        CodexUi.Place(banishLine.rectTransform, new Rect(-rowWidth * .5f, foot - 34f, rowWidth, 24f));
        float rw = Mathf.Min(RerollWidth, rowWidth);
        var box = new Rect(-rw * .5f, foot - 40f - RerollHeight, rw, RerollHeight);
        CodexUi.Place(rerollBox, box);
        ThemedButton.FitBorder(rerollPlate, RerollHeight);
        // REROLL [pause] 1 [dust] 15, centred as one group, each piece in a box of its own width (so nothing can leave
        // the button); the pieces close up on a narrow button
        float inner = rw - 36f;
        float iconW = inner < 340f ? 30f : 38f, gap = inner < 340f ? 6f : 10f;
        float pausesW = rerollPauses.preferredWidth + 6f;
        float costW = Mathf.Min(rerollCost.preferredWidth + 6f, inner * .34f);
        float wordW = Mathf.Min(rerollLabel.preferredWidth + 6f, inner - costW - pausesW - 2f * iconW - 5f * gap);
        float x = -(wordW + gap * 2f + iconW + pausesW + gap * 2f + iconW + gap + costW) * .5f, lineH = RerollHeight - 20f;
        CodexUi.Place(rerollLabel.rectTransform, new Rect(x, -lineH * .5f, wordW, lineH)); x += wordW + gap * 2f;
        // (the bars fill about three quarters of their sprite: drawn PauseBarsScale bigger, in the same slot, they stand as
        // tall as the dust icon)
        float barsW = iconW * PauseBarsScale;
        CodexUi.Place(rerollPauseIcon.rectTransform, new Rect(x + (iconW - barsW) * .5f, -barsW * .5f, barsW, barsW)); x += iconW;
        CodexUi.Place(rerollPauses.rectTransform, new Rect(x, -lineH * .5f, pausesW, lineH)); x += pausesW + gap * 2f;
        CodexUi.Place(rerollIcon.rectTransform, new Rect(x, -iconW * .5f, iconW, iconW)); x += iconW + gap;
        CodexUi.Place(rerollCost.rectTransform, new Rect(x, -lineH * .5f, costW, lineH));
        CodexUi.Place(rerollNote.rectTransform, new Rect(-rowWidth * .5f, -total * .5f, rowWidth, 24f));
    }

    // The reel: card i lands at i x LandGap, sliding in from the right with a bone flash on its plate.
    public void Animate(float since)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            float t = (since - i * LandGap) / LandSeconds;
            float k = CodexUi.EaseOutCubic(t);
            // (each compared first: a landed card is left alone, frame after frame)
            float alpha = t <= 0f ? 0f : Mathf.Clamp01(k * 1.4f);
            if (groups[i].alpha != alpha) groups[i].alpha = alpha;
            Vector2 at = rest[i] + new Vector2((1f - k) * 60f, 0f);
            if (rows[i].anchoredPosition != at) rows[i].anchoredPosition = at;
            float flash = 1f - Mathf.Clamp01((since - i * LandGap - LandSeconds * .5f) / FlashSeconds);
            Color plate = Color.Lerp(rarityColours[i], AkiraPalette.Bone, t <= 0f ? 0f : flash);
            if (plates[i].color != plate) plates[i].color = plate;
        }
    }

    // Everything landed (stills, tests).
    public void Snap() { Animate(60f); }

    // Which card is under this screen point (-1: none; RerollIndex: the reroll button).
    public const int RerollIndex = -2;
    public int Hit(Vector2 screen)
    {
        for (int i = 0; i < rows.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(rows[i], screen, null)) return i;
        if (RectTransformUtility.RectangleContainsScreenPoint(rerollBox, screen, null)) return RerollIndex;
        return -1;
    }

    // A row's width in screen pixels (the banish swipe is a share of it).
    public float RowPixels { get { return rowWidth * root.localScale.x * Mathf.Max(.0001f, canvas.scaleFactor); } }
}

// Opens the queued picks and reads the finger for the one on screen. One per scene, made on the first queued pick.
public sealed class DronePickRunner : MonoBehaviour
{
    public const string ObjectName = "~DronePickRunner";
    public const float BanishSwipeShare = .22f;   // of a row's width, sideways, and more sideways than up
    static DronePickRunner instance;
    DronePickView view;
    bool wasDown;
    int downOn = -1;
    Vector2 downAt, lastAt;
    int landedTicks;

    public static void Ensure()
    {
        if (instance != null || !Application.isPlaying) return;
        instance = new GameObject(ObjectName).AddComponent<DronePickRunner>();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        bool pressed = TouchInput.IsPressed;
        Vector2 at = TouchInput.Position;
        if (DronePicks.TryOpen())
        {
            ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch);
            Haptics.Play(Haptics.Pulse.Medium);
            landedTicks = 0;
            downOn = -1;
        }
        if (DronePicks.IsOpen && buttonClicks.playerDied) DronePicks.BeginRun();   // (a death under the pick: it goes with the run)
        if (DronePicks.IsOpen)
        {
            if (view == null) view = DronePickView.Build();
            view.Show(DronePicks.Cards, DronePicks.Source, DronePicks.VaultIndex, DronePicks.VaultOf, RunLevel.Level, DronePicks.Version, DronePicks.CanReroll, DronePicks.RerollCost, score.RunDust, score.pauseCounter);
            float since = Time.unscaledTime - DronePicks.OpenedAt;
            view.Animate(since);
            int landed = Mathf.Clamp(Mathf.FloorToInt(since / DronePickView.LandGap) + 1, 0, DronePickDeck.Cards);
            while (landedTicks < landed) { landedTicks++; IntroAudio.PlayTick(); }
            if (DronePickView.Landed(since)) Finger(pressed, at);
        }
        else if (view != null && view.Shown) view.Hide();
        wasDown = pressed;
        if (pressed) lastAt = at;
        DronePicks.TickFinger(pressed);
    }

    void Finger(bool pressed, Vector2 at)
    {
        if (pressed && !wasDown) { downOn = view.Hit(at); downAt = at; lastAt = at; return; }
        if (pressed || !wasDown) return;
        // released
        int on = downOn;
        downOn = -1;
        if (on == DronePickView.RerollIndex)
        {
            if (view.Hit(lastAt) == DronePickView.RerollIndex && DronePicks.Reroll()) { landedTicks = 0; Haptics.Play(Haptics.Pulse.Light); }
            return;
        }
        if (on < 0) return;
        Vector2 d = lastAt - downAt;
        if (Mathf.Abs(d.x) > view.RowPixels * BanishSwipeShare && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.5f)
        {
            if (DronePicks.Banish(on)) Haptics.Play(Haptics.Pulse.Light);
            return;
        }
        if (view.Hit(lastAt) != on) return;
        if (DronePicks.Choose(on).ok) Haptics.Play(Haptics.Pulse.Firm);
    }
}
