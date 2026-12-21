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
// THE PAUSED! MOMENT (user, 2026-12-19: "when the player levels up enough to get a card, a gamification pop up ... shows
// paused ... a fun pause mechanic"):
//   0.00 s  the run is frozen (the pick holds the world for free: no pause is spent, ever); a big PAUSED! stamps in with the
//           pause bars, the same slam the PAUSE button plays (PauseSlam.BodyScale / Squash / Shake), a short screen kick and ONE
//           sound (DronePickRunner: ColdOpenAudio.Catch)
//   0.32 s  the three cards deal as REELS (DronePicks.DealStart / ReelGap / ReelSeconds): each plate shows its rarity colour
//           first, its icon slot spins through the three cards that were really dealt (nothing invented), then the face lands
//           from the left: a DRONE or MODULE tag, the icon, the level (NEW or LV 2>4), one line of what changes. One tap while
//           they deal skips the reveal; it never picks.
//   pick    the chosen card flies into its drone with a small burst while the rest fade; then HOLD TO FLY pulses. The world
//           stays frozen until the finger goes down (the press that flies on is free); nothing restarts under a finger.
//   the Fortune meter (a row of up to 14 pips under the stamp) shows when the deck has one (DronePicks.FortuneMax > 0).
// Pooled: every Image / Text is made once, nothing is allocated per frame, and a settled screen writes nothing.
public sealed class DronePickView : MonoBehaviour
{
    public const string CanvasName = "~DronePick";
    public const int SortingOrder = 640;   // over the HUD and the pause label, under a first-time hint chip (645)
    public const float HintHeight = 40f, RowMax = 176f + HintHeight, RowMin = 132f + HintHeight, RowGap = 12f, RowWidthMax = 720f, SideMargin = 16f;
    public const float StampHeight = 116f, HeadHeight = 104f + StampHeight, FootHeight = 168f, RerollWidth = 460f, RerollHeight = ThemedButton.ReferenceHeight;
    public const float FlashSeconds = .3f, FaceInSeconds = DronePicks.FaceInSeconds, FaceSlide = 36f;
    public const int HeadSize = 44, SubSize = 22, NameSize = 30, LevelSize = 24, BodySize = 20, MetaSize = 18, HintSize = 16, ButtonSize = 28;
    public const int StampSize = 60, TagSize = 16;
    public const int MinType = 16;
    public const float HeadInk = 2f, StampInk = 3f;
    // the stamp's kick: how far the whole pick jumps on impact (units), the flash over it (alpha)
    public const float KickUnits = 14f, KickFlash = .2f;
    // the pick flies: the card into its drone, the burst after it
    public const float FlySeconds = .4f, BurstSeconds = .38f, BurstRadius = 78f, BurstBit = 9f;
    public const int BurstBits = 10;
    public const string StampWord = PauseSlam.Caption, PromptWord = "HOLD TO FLY", DroneArt = DroneTypes.OwnArtRoot;

    Canvas canvas;
    RectTransform root, chrome, body, foot, stampBox, promptBox;
    CanvasGroup chromeGroup, bodyGroup, footGroup, stampGroup, promptGroup;
    Image dim, kick, promptPlate;
    PausedLabelGradient stampGradient;
    Outline stampContour;
    Shadow stampShadow;
    Text fingerHint;
    bool hintHeld;
    Text stamp, promptLabel;
    readonly Image[] pips = new Image[DronePicks.FortuneCap];
    RectTransform offerBox, takeBox, skipBox, skipAllBox;
    CanvasGroup offerGroup, skipAllGroup;
    Image takePlate, skipPlate, skipAllPlate;
    Text takeLabel, skipLabel, skipAllLabel;
    bool offerMode, skipAllShown;
    readonly Image[] bits = new Image[BurstBits * DronePickDeck.Cards];   // BurstBits per flying card
    readonly Vector2[] flyFrom = new Vector2[DronePickDeck.Cards], flyTo = new Vector2[DronePickDeck.Cards];
    readonly bool[] flies = new bool[DronePickDeck.Cards];
    readonly float[] flyDelay = new float[DronePickDeck.Cards];
    float flyDuration;
    bool giftMode;
    int cardCount = DronePickDeck.Cards;
    readonly RectTransform[] faces = new RectTransform[DronePickDeck.Cards];
    readonly CanvasGroup[] faceGroups = new CanvasGroup[DronePickDeck.Cards];
    readonly Image[] catPlates = new Image[DronePickDeck.Cards];
    readonly Text[] cats = new Text[DronePickDeck.Cards];
    readonly Sprite[] faceSprites = new Sprite[DronePickDeck.Cards];
    readonly Vector2[] iconRest = new Vector2[DronePickDeck.Cards];
    Vector2 rootCentre;
    float stampMaxScale = 1f;   // the slam's biggest scale that still keeps the pause bars and the word inside the safe area
    float lastKick = -1f;
    int shownFortune = -1;
    // the flight
    bool resolving;
    float flyStart;
    float dimBase = .86f;
    Text head, sub, banishLine, rerollLabel, rerollCost, rerollPauses, rerollNote;
    Image rerollPlate, rerollIcon, rerollPauseIcon;
    RectTransform rerollBox;
    Font font;
    readonly RectTransform[] rows = new RectTransform[DronePickDeck.Cards];
    readonly CanvasGroup[] groups = new CanvasGroup[DronePickDeck.Cards];
    readonly Image[] plates = new Image[DronePickDeck.Cards], icons = new Image[DronePickDeck.Cards];
    readonly Text[] names = new Text[DronePickDeck.Cards], levelLines = new Text[DronePickDeck.Cards], bodies = new Text[DronePickDeck.Cards], metas = new Text[DronePickDeck.Cards];
    readonly Text[] hints = new Text[DronePickDeck.Cards];            // roster v3: what the card leads to (RosterHints)
    readonly Image[] hintIcons = new Image[DronePickDeck.Cards];
    readonly Color[] rarityColours = new Color[DronePickDeck.Cards];
    readonly Vector2[] rest = new Vector2[DronePickDeck.Cards];
    int shownVersion = -1;
    // what the footer and the layout last showed: words and layout are redone only when these change, not every frame
    int shownStart = -1, shownBanishes = -1, shownCost = -1, shownPauses = -1, shownDust = -1, shownCanReroll = -1;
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
    public Text Sub { get { return sub; } }
    public bool OfferMode { get { return offerMode; } }
    public Text TakeLabel { get { return takeLabel; } }
    public Text SkipLabel { get { return skipLabel; } }
    public Text SkipAllLabel { get { return skipAllLabel; } }
    public RectTransform TakeBox { get { return takeBox; } }
    public RectTransform SkipBox { get { return skipBox; } }
    public RectTransform SkipAllBox { get { return skipAllBox; } }
    public Text Stamp { get { return stamp; } }
    public float StampMaxScale { get { return stampMaxScale; } }
    public Text PromptLabel { get { return promptLabel; } }
    public Text Cat(int i) { return cats[i]; }
    public Sprite FaceSprite(int i) { return faceSprites[i]; }
    public bool Resolving { get { return resolving; } }
    public bool FlyActive(float now) { return resolving && now - flyStart < flyDuration; }
    public Text Name(int i) { return names[i]; }
    public Text Body(int i) { return bodies[i]; }
    public Text Hint(int i) { return hints[i]; }
    public Image HintIcon(int i) { return hintIcons[i]; }
    public float RowHeight { get { return rowHeight; } }
    public bool Shown { get { return canvas != null && canvas.gameObject.activeSelf; } }
    // Every line of type on the screen (tests: nothing clips, nothing under MinType).
    public IEnumerable<Text> Texts
    {
        get
        {
            yield return stamp; yield return promptLabel; yield return takeLabel; yield return skipLabel; yield return skipAllLabel;
            yield return head; yield return sub; yield return banishLine; yield return rerollLabel; yield return rerollPauses; yield return rerollCost; yield return rerollNote;
            for (int i = 0; i < rows.Length; i++) { yield return names[i]; yield return levelLines[i]; yield return bodies[i]; yield return metas[i]; yield return cats[i]; yield return hints[i]; }
        }
    }
    // Every card has landed: taps count. (`since`: seconds since the cards were dealt.)
    public static bool Landed(float since) { return since >= DronePicks.RevealSeconds; }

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
        kick = CodexUi.NewImage("Kick", canvas.transform, null, AkiraPalette.WithAlpha(AkiraPalette.Bone, 0f));   // the impact's flash: one thin bone wash, a few frames
        kick.raycastTarget = false;
        CodexUi.Stretch(kick.rectTransform);
        kick.enabled = false;
        root = CodexUi.NewRect("Pick", canvas.transform);
        // everything that is not a card (stamp, heading, footer) lives under one centred, point-sized group, so the flight can fade it as one
        chrome = CodexUi.NewRect("Chrome", root);
        chrome.anchorMin = chrome.anchorMax = chrome.pivot = new Vector2(.5f, .5f);
        chrome.anchoredPosition = Vector2.zero; chrome.sizeDelta = Vector2.zero;
        chromeGroup = chrome.gameObject.AddComponent<CanvasGroup>();
        chromeGroup.blocksRaycasts = false;
        // the heading and the Fortune pips (body) and the banish / reroll footer (foot) fade on their own: a stamp alone, a gift (no footer)
        body = CodexUi.NewRect("Body", chrome); foot = CodexUi.NewRect("Foot", chrome);
        foreach (var grp in new[] { body, foot })
        {
            grp.anchorMin = grp.anchorMax = grp.pivot = new Vector2(.5f, .5f);
            grp.anchoredPosition = Vector2.zero; grp.sizeDelta = Vector2.zero;
        }
        bodyGroup = body.gameObject.AddComponent<CanvasGroup>(); bodyGroup.blocksRaycasts = false;
        footGroup = foot.gameObject.AddComponent<CanvasGroup>(); footGroup.blocksRaycasts = false;
        stampBox = CodexUi.NewRect("Stamp", chrome);
        stampGroup = stampBox.gameObject.AddComponent<CanvasGroup>();
        stampGroup.blocksRaycasts = false;
        // THE GAME'S OWN PAUSED!! (user, 2026-12-20: "use the same paused from the pause screen when player lifts the finger, dont reinvent"):
        // the pause slam's caption in its Orbitron lettering, PausedLabel's fill gradient, contour and shadow (PauseSlam builds it the same way)
        stamp = CodexUi.NewText("StampWord", stampBox, WorldBanner.OrbitronOrBuiltin(), PauseSlam.Caption, Mathf.RoundToInt(PausedLabel.LetterPx), Color.white, TextAnchor.MiddleCenter, false);
        stamp.fontStyle = FontStyle.Normal;
        stamp.horizontalOverflow = HorizontalWrapMode.Overflow;
        stamp.verticalOverflow = VerticalWrapMode.Overflow;
        stamp.supportRichText = false;
        stamp.raycastTarget = false;
        PausedLabel.Letter(stamp, PausedLabel.LetterPx, out stampGradient, out stampContour, out stampShadow);
        for (int i = 0; i < pips.Length; i++)
        {
            pips[i] = CodexUi.NewImage("Pip" + i, body, null, TagPalette.Muted);   // the Fortune meter (a hook until the deck has pity)
            pips[i].raycastTarget = false;
            pips[i].gameObject.SetActive(false);
        }
        head = Line("Head", body, HeadSize, TagPalette.Reward, TextAnchor.MiddleCenter, HeadInk);
        sub = Line("Sub", body, SubSize, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        sub.text = SubLine;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = CodexUi.NewRect("Card" + i, root);
            groups[i] = rows[i].gameObject.AddComponent<CanvasGroup>();
            groups[i].blocksRaycasts = false;
            plates[i] = ThemedButton.NewPlate("Plate", rows[i], TagPalette.Neutral);
            icons[i] = CodexUi.NewImage("Icon", rows[i], null, Color.white);
            icons[i].preserveAspect = true;
            // the face (everything but the plate and the icon) lands after the reel stops, sliding in from the left
            faces[i] = CodexUi.NewRect("Face", rows[i]);
            faces[i].anchorMin = faces[i].anchorMax = faces[i].pivot = new Vector2(.5f, .5f);
            faces[i].anchoredPosition = Vector2.zero; faces[i].sizeDelta = Vector2.zero;
            faceGroups[i] = faces[i].gameObject.AddComponent<CanvasGroup>();
            faceGroups[i].blocksRaycasts = false;
            names[i] = Line("Name", faces[i], NameSize, AkiraPalette.Bone, TextAnchor.MiddleLeft, ThemedButton.LabelInk);
            levelLines[i] = Line("Level", faces[i], LevelSize, AkiraPalette.Bone, TextAnchor.MiddleRight, ThemedButton.LabelInk);
            bodies[i] = Line("Body", faces[i], BodySize, AkiraPalette.Bone, TextAnchor.UpperLeft);
            metas[i] = Line("Meta", faces[i], MetaSize, AkiraPalette.Bone, TextAnchor.MiddleLeft);
            hints[i] = Line("Hint", faces[i], HintSize, TagPalette.Muted, TextAnchor.MiddleLeft);
            hintIcons[i] = CodexUi.NewImage("HintIcon", faces[i], null, Color.white);
            hintIcons[i].preserveAspect = true; hintIcons[i].raycastTarget = false;
            catPlates[i] = CodexUi.NewImage("TagPlate", faces[i], null, AkiraPalette.WithAlpha(AkiraPalette.Night0, .92f));   // DRONE / MODULE, on the icon's foot
            catPlates[i].raycastTarget = false;
            cats[i] = Line("Tag", faces[i], TagSize, AkiraPalette.Bone, TextAnchor.MiddleCenter);
        }
        for (int i = 0; i < bits.Length; i++)
        {
            bits[i] = CodexUi.NewImage("Bit" + i, root, null, Color.white);   // the arrival burst, pooled
            bits[i].raycastTarget = false;
            bits[i].enabled = false;
        }
        banishLine = Line("Banish", foot, HintSize, TagPalette.Muted, TextAnchor.MiddleCenter);
        rerollBox = CodexUi.NewRect("Reroll", foot);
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
        rerollNote = Line("RerollNote", foot, HintSize, TagPalette.Muted, TextAnchor.MiddleCenter);
        // an evolution's TAKE / SKIP, and a box's SKIP ALL: the footer's other faces (one shows at a time)
        offerBox = CodexUi.NewRect("Offer", chrome);
        offerBox.anchorMin = offerBox.anchorMax = offerBox.pivot = new Vector2(.5f, .5f);
        offerBox.anchoredPosition = Vector2.zero; offerBox.sizeDelta = Vector2.zero;
        offerGroup = offerBox.gameObject.AddComponent<CanvasGroup>(); offerGroup.blocksRaycasts = false; offerGroup.alpha = 0f;
        takeBox = CodexUi.NewRect("Take", offerBox);
        takePlate = ThemedButton.NewPlate("Plate", takeBox, TagPalette.Reward);
        takeLabel = Line("Label", takeBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        takeLabel.text = TakeWord;
        skipBox = CodexUi.NewRect("Skip", offerBox);
        skipPlate = ThemedButton.NewPlate("Plate", skipBox, TagPalette.Info);
        skipLabel = Line("Label", skipBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        skipLabel.text = SkipWord;
        skipAllBox = CodexUi.NewRect("SkipAll", chrome);
        skipAllGroup = skipAllBox.gameObject.AddComponent<CanvasGroup>(); skipAllGroup.blocksRaycasts = false; skipAllGroup.alpha = 0f;
        skipAllPlate = ThemedButton.NewPlate("Plate", skipAllBox, TagPalette.Info);
        skipAllLabel = Line("Label", skipAllBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        skipAllLabel.text = SkipAllWord;
        // HOLD TO FLY: the last word, under the flown card, until the finger goes down
        promptBox = CodexUi.NewRect("Prompt", canvas.transform);
        promptGroup = promptBox.gameObject.AddComponent<CanvasGroup>();
        promptGroup.blocksRaycasts = false;
        promptPlate = ThemedButton.NewPlate("Plate", promptBox, TagPalette.Reward);
        promptLabel = Line("Label", promptBox, ButtonSize, AkiraPalette.Bone, TextAnchor.MiddleCenter, ThemedButton.LabelInk);
        promptLabel.text = PromptWord;
        promptBox.gameObject.SetActive(false);
        canvas.gameObject.SetActive(false);
    }

    public const string SubLine = "PICK ONE UPGRADE", GiftLine = "A GIFT FOR YOUR SQUAD", StartLine = "PICK A DRONE TO FLY WITH", StartNote = "NO PAUSE SPENT", StartRerollNote = "REROLLS ARE FOR LEVEL-UPS", OfferLine = "EVOLUTION: MERGE THEM NOW?", RerollWord = "REROLL", DustLine = "MAXED OUT: TAKE ONE HOME", DustRerollNote = "NO REROLL WHEN MAXED OUT";
    public const string TakeWord = "TAKE", SkipWord = "SKIP", SkipAllWord = "SKIP ALL";
    public bool GiftMode { get { return giftMode; } }
    public int CardCount { get { return cardCount; } }
    // A gift (one upgrade card of a loot box, nothing to choose: no banish, no reroll, the card centred) or an evolution offer (TAKE / SKIP).
    // `skipAll`: a box with more cards behind this one shows SKIP ALL. Set before Show.
    public void SetGift(bool gift, int count, bool offer = false, bool skipAll = false)
    {
        count = Mathf.Clamp(count, 1, DronePickDeck.Cards);
        if (!gift && !offer) count = DronePickDeck.Cards;
        if (giftMode == gift && offerMode == offer && skipAllShown == (gift && skipAll) && cardCount == count) return;
        giftMode = gift; offerMode = offer; skipAllShown = gift && skipAll; cardCount = count;
        shownVersion = -1;   // (words and the layout are redone)
        ApplyModeGroups();
    }

    // The footer's faces for the mode: the reroll footer, TAKE / SKIP, or SKIP ALL.
    void ApplyModeGroups()
    {
        float foot0 = giftMode || offerMode ? 0f : 1f, offer0 = offerMode ? 1f : 0f, all0 = giftMode && skipAllShown ? 1f : 0f;
        if (footGroup.alpha != foot0) footGroup.alpha = foot0;
        if (offerGroup.alpha != offer0) offerGroup.alpha = offer0;
        if (skipAllGroup.alpha != all0) skipAllGroup.alpha = all0;
    }

    // The card's art: a drone's own generated sprite for its level (L1 / L3 / L5) where it has one, else the pick icon.
    public static Sprite IconFor(PickCard c)
    {
        if (c.kind == PickKind.Dust) return StarDustArt.Get(DustSize.Large);
        if (c.kind == PickKind.Recruit) return Resources.Load<Sprite>(DroneArt + "recruit");
        if (DronePickDeck.CategoryOf(c) == DronePickDeck.Category.Drone && DroneTypes.ClassOf(c.type) == DroneClass.Form)
        {
            var own = Resources.Load<Sprite>(DroneArt + DroneTypes.ArtKey(c.type) + "_L" + ArtLevel(c.to));
            if (own != null) return own;
        }
        return DroneTypes.Icon(c.type);
    }

    // The art ladder (DroneTypes.ArtLevel: the item's own max level spread over the sprite's seven levels).
    public static int ArtLevel(int level) { return DroneTypes.ArtLevel(level); }

    public const float PauseBarsScale = 1.35f;

    // The pause cost's icon: the PAUSED icon's red bars (Resources/PauseGlow, the first variant: no new art), the pause
    // pickup's drawing only if that art were ever missing.
    public static Sprite PauseBars()
    {
        return ScoreHud.PauseIcon();   // (the score board's pause icon: one drawing for a pause everywhere)
    }

    public static string HeadFor(PickSource source, int vaultIndex, int vaultOf, int level)
    {
        if (source == PickSource.EliteChest) return vaultOf > 1 ? "ELITE CHEST  " + vaultIndex + " / " + vaultOf : "ELITE CHEST";
        if (source == PickSource.BossVault) return vaultOf > 1 ? "BOSS VAULT  " + vaultIndex + " / " + vaultOf : "BOSS VAULT";
        if (source == PickSource.RunStart) return vaultOf > 1 ? "ARM YOUR DRONES  " + vaultIndex + " / " + vaultOf : "ARM YOUR DRONE";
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
        HoldHint(true);
        if (stampOnly)
        {
            stampOnly = false;   // (the opening is over: the cards take the stamp's place, its slam already played)
            bodyGroup.alpha = 1f; ApplyModeGroups();
            dim.color = AkiraPalette.WithAlpha(AkiraPalette.Night0, dimBase); dim.raycastTarget = true;
        }
        if (version != shownVersion)
        {
            shownVersion = version;
            layoutDirty = true;
            if (resolving) ClearResolve();   // (a vault's next pick opens while the last card's flight or prompt is up)
            head.text = HeadFor(source, vaultIndex, vaultOf, level);
            sub.text = offerMode ? OfferLine : giftMode ? GiftLine : source == PickSource.RunStart ? StartLine : DronePicks.IsDustPick ? DustLine : SubLine;
            shownCost = -1;   // (the note under REROLL is written again: a maxed-out pick has none)
            for (int i = 0; i < rows.Length && i < cards.Length; i++)
            {
                var c = cards[i];
                Color rc = DronePickDeck.RarityColour(c.rarity);
                rarityColours[i] = rc;
                plates[i].color = rc;
                faceSprites[i] = IconFor(c);
                icons[i].sprite = faceSprites[i];
                icons[i].enabled = icons[i].sprite != null;
                cats[i].text = DronePickDeck.CategoryWord(c);
                names[i].text = DronePickDeck.Title(c);
                levelLines[i].text = DronePickDeck.LevelLine(c);
                levelLines[i].color = rc;
                bodies[i].text = DronePickDeck.Body(c);
                metas[i].text = DronePickDeck.Meta(c);
                metas[i].color = rc;
                var hint = RosterHints.For(c);
                hints[i].text = hint.text;
                hints[i].color = hint.own ? TagPalette.Reward : TagPalette.Muted;
                var hintArt = hint.icon != DroneType.None ? DroneTypes.Icon(hint.icon) : null;
                hintIcons[i].sprite = hintArt; hintIcons[i].enabled = hintArt != null;
                hintIcons[i].color = hint.own ? Color.white : AkiraPalette.WithAlpha(Color.white, .55f);
            }
        }
        // the footer's words, only when what they say changed (they used to be formatted every frame the pick was open)
        int banishes = DroneBuild.BanishesLeft, have = Mathf.FloorToInt(Mathf.Max(0f, runDust));
        // a start pick has no banish and no reroll: its footer says what it costs (nothing)
        int startNow = source == PickSource.RunStart ? 1 : 0;
        if (startNow != shownStart) { shownStart = startNow; shownBanishes = shownCost = shownPauses = shownDust = -1; }
        if (banishes != shownBanishes) { shownBanishes = banishes; banishLine.text = startNow == 1 ? StartNote : BanishNote(banishes); }
        if (rerollCostNow != shownCost || pauses != shownPauses || have != shownDust)
        {
            if (rerollCostNow != shownCost) { rerollCost.text = rerollCostNow.ToString(); layoutDirty = true; }   // (the button's pieces are sized to it)
            shownCost = rerollCostNow; shownPauses = pauses; shownDust = have;
            rerollNote.text = startNow == 1 ? StartRerollNote : DronePicks.IsDustPick ? DustRerollNote : RerollNote(pauses, rerollCostNow, runDust);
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
        // the Fortune meter: one pip per count, drawn only when the deck has a meter (a hook until its pity lands)
        int fortune = DronePicks.FortuneMax > 0 ? Mathf.Min(DronePicks.FortuneMax, DronePicks.FortuneCap) * 100 + Mathf.Clamp(DronePicks.FortunePips, 0, DronePicks.FortuneCap) : 0;
        if (fortune != shownFortune)
        {
            shownFortune = fortune;
            int max = fortune / 100, lit = fortune % 100;
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < max);
                pips[i].color = i < lit ? TagPalette.Reward : AkiraPalette.WithAlpha(AkiraPalette.Bone, .28f);
            }
            layoutDirty = true;
        }
        // the layout, only when its geometry changed (the safe area, the canvas's scale, the cost's width)
        Rect safe = CodexUi.SafeAreaUnits(canvas);
        if (layoutDirty || safe != laidOutSafe || canvas.scaleFactor != laidOutScale) Layout();
    }

    public void Hide()
    {
        if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
        HoldHint(false);
        if (resolving) ClearResolve();
        giftMode = false; offerMode = false; skipAllShown = false; cardCount = DronePickDeck.Cards; stampOnly = false;
        if (footGroup != null) { ApplyModeGroups(); bodyGroup.alpha = 1f; dim.color = AkiraPalette.WithAlpha(AkiraPalette.Night0, dimBase); dim.raycastTarget = true; }
        shownVersion = -1;
        shownStart = shownBanishes = shownCost = shownPauses = shownDust = shownCanReroll = shownFortune = -1;
        layoutDirty = true;
    }

    // Inside the safe area, centred; the rows take what height is left between the heading and the footer.
    public void Layout()
    {
        Rect safe = CodexUi.SafeAreaUnits(canvas);
        laidOutSafe = safe; laidOutScale = canvas.scaleFactor;
        safe = PickHudClear.Apply(canvas, safe);   // (never under the score board)
        if (safe.width < 1f || safe.height < 1f) return;
        layoutDirty = false;
        rowWidth = Mathf.Min(RowWidthMax, safe.width - 2f * SideMargin);
        float room = safe.height - HeadHeight - FootHeight - 2f * SideMargin - RowGap * (rows.Length - 1);
        rowHeight = Mathf.Clamp(room / rows.Length, RowMin, RowMax);
        float total = HeadHeight + rows.Length * rowHeight + RowGap * (rows.Length - 1) + FootHeight;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = rootCentre = safe.center;
        root.sizeDelta = new Vector2(rowWidth, total);
        // a window too short for even the smallest rows (a landscape desktop window): the whole pick is drawn smaller
        float fit = Mathf.Min(1f, (safe.height - 2f * SideMargin) / total);
        root.localScale = new Vector3(fit, fit, 1f);
        float top = total * .5f;
        // the stamp: the game's PAUSED!! lettering, as big as its box and the screen allow; the Fortune pips under it
        float stampH = StampHeight - 12f;
        float stampPx = stampH * .85f, availW = rowWidth - 2f * SideMargin;
        stamp.fontSize = Mathf.RoundToInt(stampPx);
        float stampPw = stamp.preferredWidth;
        if (stampPw > availW) { stampPx *= availW / stampPw; stamp.fontSize = Mathf.RoundToInt(stampPx); stampPw = stamp.preferredWidth; }
        PausedLabel.ScaleLettering(stampContour, stampShadow, stampPx);
        float groupW = Mathf.Min(availW, stampPw + 24f);
        CodexUi.Place(stampBox, new Rect(-rowWidth * .5f, top - 2f - stampH, rowWidth, stampH));
        CodexUi.Place(stamp.rectTransform, new Rect(-groupW * .5f, -stampH * .5f, groupW, stampH));
        stampMaxScale = Mathf.Max(1f, (safe.width - 2f * SideMargin) / Mathf.Max(1f, groupW * fit));
        const float pip = 8f, pipGap = 6f;
        int pipCount = shownFortune > 0 ? shownFortune / 100 : 0;
        float pipX = -(pipCount * pip + Mathf.Max(0, pipCount - 1) * pipGap) * .5f;
        for (int i = 0; i < pips.Length; i++)
            CodexUi.Place(pips[i].rectTransform, new Rect(pipX + i * (pip + pipGap), top - StampHeight + 1f, pip, pip));
        float base0 = top - StampHeight;
        CodexUi.Place(head.rectTransform, new Rect(-rowWidth * .5f, base0 - 62f, rowWidth, 58f));
        CodexUi.Place(sub.rectTransform, new Rect(-rowWidth * .5f, base0 - 96f, rowWidth, 30f));
        // fewer cards (a box's upgrade, an evolution): centred in the room the three would take
        float y = top - HeadHeight - (rows.Length - cardCount) * (rowHeight + RowGap) * .5f;
        // (a short row keeps two lines of body: tighter padding and title)
        bool tight = rowHeight < 150f;
        float pad = tight ? 13f : 18f, icon = Mathf.Min(rowHeight - 2f * pad, 116f);
        float lead = icon;
        float iconX = -rowWidth * .5f + pad;
        float textX = -rowWidth * .5f + pad + lead + 14f, textW = rowWidth - (pad + lead + 14f) - pad;
        float levelW = Mathf.Min(150f, textW * .36f);
        for (int i = 0; i < rows.Length; i++)
        {
            rest[i] = new Vector2(0f, y - rowHeight * .5f);
            CodexUi.Place(rows[i], new Rect(-rowWidth * .5f, y - rowHeight, rowWidth, rowHeight));
            ThemedButton.FitBorder(plates[i], ThemedButton.ReferenceHeight);
            CodexUi.Place(icons[i].rectTransform, new Rect(iconX, -icon * .5f, icon, icon));
            iconRest[i] = icons[i].rectTransform.anchoredPosition;
            // DRONE / MODULE on the icon's foot (in a frame: on the frame's lower inside, a little wider than the icon); a module's chip on its shoulder
            const float tagH = 22f;
            float tagW = icon, tagX = iconX, tagY = -icon * .5f;
            CodexUi.Place(catPlates[i].rectTransform, new Rect(tagX, tagY, tagW, tagH));
            CodexUi.Place(cats[i].rectTransform, new Rect(tagX, tagY, tagW, tagH));
            float h = rowHeight - 2f * pad, nameH = tight ? 34f : 38f, metaH = tight ? 22f : 24f, hintH = HintHeight, bodyH = h - nameH - metaH - hintH - 6f;
            float ty = rowHeight * .5f - pad;
            CodexUi.Place(names[i].rectTransform, new Rect(textX, ty - nameH, textW - levelW - 8f, nameH));
            CodexUi.Place(levelLines[i].rectTransform, new Rect(textX + textW - levelW, ty - nameH, levelW, nameH));
            CodexUi.Place(bodies[i].rectTransform, new Rect(textX, ty - nameH - 2f - bodyH, textW, bodyH));
            CodexUi.Place(metas[i].rectTransform, new Rect(textX, -rowHeight * .5f + pad, textW, metaH));
            float miniIcon = 26f;
            CodexUi.Place(hintIcons[i].rectTransform, new Rect(textX, -rowHeight * .5f + pad + metaH + 2f + (hintH - miniIcon) * .5f, miniIcon, miniIcon));
            CodexUi.Place(hints[i].rectTransform, new Rect(textX + miniIcon + 6f, -rowHeight * .5f + pad + metaH + 2f, textW - miniIcon - 6f, hintH));
            y -= rowHeight + RowGap;
        }
        float foot = -total * .5f + FootHeight;
        CodexUi.Place(banishLine.rectTransform, new Rect(-rowWidth * .5f, foot - 34f, rowWidth, 24f));
        float rw = Mathf.Min(RerollWidth, rowWidth);
        var box = new Rect(-rw * .5f, foot - 40f - RerollHeight, rw, RerollHeight);
        CodexUi.Place(rerollBox, box);
        // TAKE | SKIP side by side, or SKIP ALL, on the reroll button's footprint (one footer face shows at a time)
        float half = (rw - 12f) * .5f;
        CodexUi.Place(takeBox, new Rect(box.x, box.y, half, RerollHeight));
        CodexUi.Place(skipBox, new Rect(box.x + half + 12f, box.y, half, RerollHeight));
        CodexUi.Place(skipAllBox, box);
        ThemedButton.FitBorder(takePlate, RerollHeight); ThemedButton.FitBorder(skipPlate, RerollHeight); ThemedButton.FitBorder(skipAllPlate, RerollHeight);
        CodexUi.Place(takeLabel.rectTransform, new Rect(-half * .5f + 12f, -RerollHeight * .5f + 10f, half - 24f, RerollHeight - 20f));
        CodexUi.Place(skipLabel.rectTransform, new Rect(-half * .5f + 12f, -RerollHeight * .5f + 10f, half - 24f, RerollHeight - 20f));
        CodexUi.Place(skipAllLabel.rectTransform, new Rect(-rw * .5f + 18f, -RerollHeight * .5f + 10f, rw - 36f, RerollHeight - 20f));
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
        // HOLD TO FLY: low on the safe area, over the frozen world (the canvas, not the pick: it is not scaled with the cards)
        float pw = Mathf.Min(420f, safe.width - 2f * SideMargin), ph = RerollHeight;
        CodexUi.Place(promptBox, new Rect(safe.center.x - pw * .5f, safe.yMin + safe.height * .3f - ph * .5f, pw, ph));
        CodexUi.Place(promptLabel.rectTransform, new Rect(-pw * .5f + 18f, -ph * .5f + 10f, pw - 36f, ph - 20f));
        ThemedButton.FitBorder(promptPlate, ph);
    }

    // One frame of the popup. `since`: seconds since the pick opened (the stamp's clock); `dealSince`: seconds since the cards were
    // last dealt (the reels' clock; a skipped reveal passes a large number). Each value is compared before it is written: a
    // settled screen touches nothing and allocates nothing.
    public void Animate(float since, float dealSince)
    {
        // the stamp: PauseSlam's own slam curve, held at its settled pose; the kick shakes the whole pick, then it is still
        float st = Mathf.Min(since, PauseSlam.Settled);
        float sc = PauseSlam.BodyScale(st);
        Vector2 sq = PauseSlam.Squash(st);
        var scale = new Vector3(Mathf.Min(sc * sq.x, stampMaxScale), Mathf.Min(sc * sq.y, stampMaxScale), 1f);   // (never wider than the screen: a narrow phone's slam is smaller)
        if (stampBox.localScale != scale) stampBox.localScale = scale;
        float sa = since <= 0f ? 0f : Mathf.Clamp01(since / .03f);
        if (stampGroup.alpha != sa) stampGroup.alpha = sa;
        float shake = PauseSlam.Shake(since);
        Vector2 at = shake > 0f ? rootCentre + new Vector2(Mathf.Sin(since * 97f), Mathf.Cos(since * 83f)) * (KickUnits * shake) : rootCentre;
        if (root.anchoredPosition != at) root.anchoredPosition = at;
        float ka = since >= PauseSlam.SlamIn && since < PauseSlam.SlamIn + .12f ? KickFlash * (1f - (since - PauseSlam.SlamIn) / .12f) : 0f;
        if (ka != lastKick)
        {
            lastKick = ka;
            kick.enabled = ka > 0f;
            if (ka > 0f) kick.color = AkiraPalette.WithAlpha(AkiraPalette.Bone, ka);
        }
        for (int i = 0; i < rows.Length; i++)
        {
            // the reel: slides in a beat before it spins, spins through the three REAL cards, lands, and the face follows
            float t = (dealSince - DronePicks.DealStart - i * DronePicks.ReelGap) / DronePicks.ReelSeconds;
            float k = CodexUi.EaseOutCubic((t + .35f) / .35f);
            float alpha = t <= -.35f || i >= cardCount ? 0f : Mathf.Clamp01(k * 1.4f);
            if (groups[i].alpha != alpha) groups[i].alpha = alpha;
            Vector2 slide = rest[i] + new Vector2((1f - k) * 60f, 0f);
            if (rows[i].anchoredPosition != slide) rows[i].anchoredPosition = slide;
            bool spinning = t >= 0f && t < 1f;
            Sprite face = faceSprites[i];
            Vector2 iconAt = iconRest[i];
            if (spinning)
            {
                float turn = dealSince * 16f;
                face = faceSprites[(i + (int)turn) % faceSprites.Length] ?? faceSprites[i];
                iconAt += new Vector2(0f, (turn - Mathf.Floor(turn) - .5f) * 22f);
            }
            if (icons[i].sprite != face) { icons[i].sprite = face; icons[i].enabled = face != null; }
            if (icons[i].rectTransform.anchoredPosition != iconAt) icons[i].rectTransform.anchoredPosition = iconAt;
            float landed = (t - 1f) * DronePicks.ReelSeconds;   // seconds since this reel stopped
            float fk = t < 1f ? 0f : CodexUi.EaseOutCubic(landed / FaceInSeconds);
            if (faceGroups[i].alpha != fk) faceGroups[i].alpha = fk;
            var fat = new Vector2(-FaceSlide * (1f - fk), 0f);   // left to right
            if (faces[i].anchoredPosition != fat) faces[i].anchoredPosition = fat;
            // the rarity colour is on the plate from the start; a bone flash as the reel stops
            float flash = t < 1f ? 0f : 1f - Mathf.Clamp01(landed / FlashSeconds);
            Color plate = Color.Lerp(rarityColours[i], AkiraPalette.Bone, flash);
            if (plates[i].color != plate) plates[i].color = plate;
        }
    }
    public void Animate(float since) { Animate(since, since); }

    // The pick is taken: card `row` flies into `targetScreen` (its drone, in screen pixels), the rest fade, a burst follows.
    public void BeginFly(int row, Vector2 targetScreen, float now)
    {
        if (row < 0 || row >= rows.Length) return;
        StartFly(now);
        SetFly(row, targetScreen, 0f);
        flyDuration = FlySeconds + BurstSeconds;
    }

    // A gift is handed over: every row flies to its own target, one after another (`targets`: screen pixels, one per row).
    public void BeginFlyAll(Vector2[] targets, int count, float now)
    {
        StartFly(now);
        count = Mathf.Min(count, Mathf.Min(targets.Length, rows.Length));
        for (int i = 0; i < count; i++) SetFly(i, targets[i], i * GiftFlyGap);
        flyDuration = FlySeconds + BurstSeconds + Mathf.Max(0, count - 1) * GiftFlyGap;
    }
    public const float GiftFlyGap = .14f;

    // An evolution was skipped: the card fades, the prompt follows.
    public void BeginDismiss(float now)
    {
        StartFly(now);
        flyDuration = FlySeconds + BurstSeconds;
    }

    void StartFly(float now)
    {
        resolving = true; flyStart = now;
        dim.raycastTarget = false;   // the world under it is the pause's again (its Home / Replay take taps)
        for (int i = 0; i < flies.Length; i++) { flies[i] = false; flyDelay[i] = 0f; }
    }

    void SetFly(int row, Vector2 targetScreen, float delay)
    {
        flies[row] = true; flyDelay[row] = delay;
        flyFrom[row] = rest[row];
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, targetScreen, null, out local)) local = rest[row] + new Vector2(0f, -rowHeight);
        flyTo[row] = local;
        for (int b = 0; b < BurstBits; b++) bits[row * BurstBits + b].color = AkiraPalette.WithAlpha(b % 2 == 0 ? rarityColours[row] : AkiraPalette.Bone, 1f);
    }

    // One frame of the flight and the prompt after it. `prompt`: the world still waits for the finger (HOLD TO FLY).
    public void AnimateResolve(float now, bool prompt)
    {
        if (!resolving) return;
        float t = now - flyStart, kAll = Mathf.Clamp01(t / Mathf.Max(.01f, flyDuration - BurstSeconds));
        var d = AkiraPalette.WithAlpha(AkiraPalette.Night0, dimBase * (prompt ? Mathf.Lerp(1f, .25f, kAll) : 1f - kAll));
        if (dim.color != d) dim.color = d;
        chromeGroup.alpha = 1f - Mathf.Clamp01(kAll * 3f);
        if (kick.enabled) kick.enabled = false;
        for (int i = 0; i < rows.Length; i++)
        {
            float ti = t - flyDelay[i];
            if (!flies[i]) { groups[i].alpha = i >= cardCount ? 0f : 1f - Mathf.Clamp01(kAll * 2.5f); continue; }
            float k = Mathf.Clamp01(ti / FlySeconds), ease = k * k * (3f - 2f * k);
            Vector2 p = Vector2.Lerp(flyFrom[i], flyTo[i], ease);
            p.y += Mathf.Sin(k * Mathf.PI) * 70f;   // a short arc, not a straight line
            rows[i].anchoredPosition = p;
            float s2 = Mathf.Lerp(1f, .16f, ease);
            rows[i].localScale = new Vector3(s2, s2, 1f);
            groups[i].alpha = 1f - Mathf.Clamp01((k - .8f) / .2f);
            // the burst: thin bone and rarity-coloured squares, out and gone
            float bt = (ti - FlySeconds) / BurstSeconds;
            for (int b = 0; b < BurstBits; b++)
            {
                var bit = bits[i * BurstBits + b];
                bool on = bt >= 0f && bt < 1f;
                if (bit.enabled != on) bit.enabled = on;
                if (!on) continue;
                float ang = (b + .5f) / BurstBits * Mathf.PI * 2f, r = BurstRadius * CodexUi.EaseOutCubic(bt) * (b % 2 == 0 ? 1f : .62f);
                CodexUi.Place(bit.rectTransform, new Rect(flyTo[i].x + Mathf.Cos(ang) * r - BurstBit * .5f, flyTo[i].y + Mathf.Sin(ang) * r - BurstBit * .5f, BurstBit, BurstBit));
                var c = bit.color; c.a = 1f - bt; bit.color = c;
            }
        }
        bool showPrompt = prompt && t > flyDuration - BurstSeconds - FlySeconds * .4f;
        if (promptBox.gameObject.activeSelf != showPrompt) promptBox.gameObject.SetActive(showPrompt);
        if (showPrompt) promptGroup.alpha = .72f + .28f * Mathf.Sin(now * 6f);
    }

    // Back to a clean pick (the next card of a vault opens; the popup hides).
    // THE PAUSED SCREEN'S OWN "Place finger on screen." is not part of this moment: held off while the popup is up, given back when it goes.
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

    void ClearResolve()
    {
        resolving = false;
        dim.raycastTarget = true;
        dim.color = AkiraPalette.WithAlpha(AkiraPalette.Night0, dimBase);
        chromeGroup.alpha = 1f;
        bodyGroup.alpha = 1f;
        for (int i = 0; i < rows.Length; i++) { rows[i].localScale = Vector3.one; groups[i].alpha = 1f; flies[i] = false; }
        for (int i = 0; i < bits.Length; i++) bits[i].enabled = false;
        if (promptBox.gameObject.activeSelf) promptBox.gameObject.SetActive(false);
    }

    // THE BOX IS OPENING (DroneChestOpening holds the world): the PAUSED! stamp alone, over the box -- no dim, no cards yet.
    // `since`: seconds since the opening began. Hide() when the opening is over.
    public void ShowStamp(float since)
    {
        if (!canvas.gameObject.activeSelf) { canvas.gameObject.SetActive(true); layoutDirty = true; }
        HoldHint(true);
        Rect safe = CodexUi.SafeAreaUnits(canvas);
        if (layoutDirty || safe != laidOutSafe || canvas.scaleFactor != laidOutScale) Layout();
        if (bodyGroup.alpha != 0f) bodyGroup.alpha = 0f;
        if (footGroup.alpha != 0f) footGroup.alpha = 0f;
        if (offerGroup.alpha != 0f) offerGroup.alpha = 0f;
        if (skipAllGroup.alpha != 0f) skipAllGroup.alpha = 0f;
        var clear = AkiraPalette.WithAlpha(AkiraPalette.Night0, 0f);
        if (dim.color != clear) dim.color = clear;
        if (dim.raycastTarget) dim.raycastTarget = false;
        stampOnly = true;
        Animate(since, -10f);
    }
    bool stampOnly;
    public bool StampOnly { get { return stampOnly; } }

    // Everything landed (stills, tests).
    public void Snap() { Animate(60f, 60f); }

    // Which card is under this screen point (-1: none; RerollIndex: the reroll button).
    public const int RerollIndex = -2, TakeIndex = -3, SkipIndex = -4, SkipAllIndex = -5;
    public int Hit(Vector2 screen)
    {
        for (int i = 0; i < cardCount; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(rows[i], screen, null)) return i;
        if (offerMode)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(takeBox, screen, null)) return TakeIndex;
            if (RectTransformUtility.RectangleContainsScreenPoint(skipBox, screen, null)) return SkipIndex;
        }
        else if (giftMode) { if (skipAllShown && RectTransformUtility.RectangleContainsScreenPoint(skipAllBox, screen, null)) return SkipAllIndex; }
        else if (RectTransformUtility.RectangleContainsScreenPoint(rerollBox, screen, null)) return RerollIndex;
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
    DroneVaultLineView vaultView;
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
        if (DroneChestOpening.Playing == 0) stamping = false;
        if (DronePicks.TryOpen())
        {
            // the one sound: the PAUSED! stamp's slam (a box's opening already played it over the box)
            if (!DronePicks.StampCarried) { ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch); Haptics.Play(Haptics.Pulse.Medium); }
            else Haptics.Play(Haptics.Pulse.Light);
            stamping = false; holdStart = -1f;
            landedTicks = 0;
            downOn = -1;
        }
        if (DronePicks.IsOpen && buttonClicks.playerDied) DronePicks.BeginRun();   // (a death under the pick: it goes with the run)
        if (DronePicks.IsOpen && DronePicks.IsVault) UpdateVault(pressed);
        else if (DronePicks.IsOpen)
        {
            if (vaultView != null && vaultView.Shown) vaultView.Hide();
            if (view == null) view = DronePickView.Build();
            view.SetGift(DronePicks.IsGift, DronePicks.Cards.Length, DronePicks.IsOffer, DronePicks.VaultOf > 1 && DronePicks.VaultIndex < DronePicks.VaultOf);
            view.Show(DronePicks.Cards, DronePicks.Source, DronePicks.VaultIndex, DronePicks.VaultOf, RunLevel.Level, DronePicks.Version, DronePicks.CanReroll, DronePicks.RerollCost, score.RunDust, score.pauseCounter);
            float now = Time.unscaledTime, dealt = DronePicks.RevealSince(now);
            view.Animate(now - DronePicks.StampedAt, dealt);
            // a tick as each reel stops, left to right (a skipped reveal ticks none: it is already over)
            int shown = DronePicks.Cards.Length;
            int landed = DronePicks.RevealSkipped ? shown : Mathf.Clamp(Mathf.FloorToInt((dealt - DronePicks.DealStart - DronePicks.ReelSeconds) / DronePicks.ReelGap) + 1, 0, shown);
            if (DronePicks.RevealSkipped) landedTicks = landed;
            while (landedTicks < landed) { landedTicks++; IntroAudio.PlayTick(); }
            // (taps count once the cards are down; a tap while they deal is the skip, read in DronePicks.TickFinger, and never a pick)
            if (DronePicks.IsGift)
            {
                // a box's upgrade card has nothing to choose: it deals in, is HELD for GiftHoldSeconds (a tap moves on at once, SKIP ALL hands over the
                // rest), then flies into its drone and the next card deals. A tap during the deal only finishes the deal (DronePicks.TickFinger).
                if (DronePicks.RevealDone(now))
                {
                    if (holdStart < 0f) holdStart = now;
                    Finger(pressed, at);
                    if (DronePicks.IsGift && now - holdStart >= DronePicks.GiftHoldSeconds) HandOverGift(false);
                }
            }
            else if (dealt >= DronePicks.RevealLength) Finger(pressed, at);
        }
        else if (DroneChestOpening.Playing > 0 && RunLevel.Active && !buttonClicks.playerDied)
        {
            // THE BOX IS OPENING: PAUSED! slams over it (the world is already held for free), one sound, then its cards / gift
            if (vaultView != null && vaultView.Shown) vaultView.Hide();
            if (view == null) view = DronePickView.Build();
            if (!stamping) { stamping = true; ColdOpenAudio.Play(ColdOpenAudio.Sound.Catch); Haptics.Play(Haptics.Pulse.Medium); }
            view.ShowStamp(Time.unscaledTime - DroneChestOpening.StampAt);
        }
        else if (vaultView != null && vaultView.Shown)
        {
            // the vault's items are flying into their drones, then HOLD TO FLY waits for the finger
            float now = Time.unscaledTime;
            if (vaultView.Resolving && (vaultView.FlyActive(now) || DronePicks.AwaitingResume)) vaultView.AnimateResolve(now, DronePicks.AwaitingResume);
            else vaultView.Hide();
        }
        else if (view != null && view.Shown)
        {
            // the picked card is flying into its drone, then HOLD TO FLY waits for the finger
            float now = Time.unscaledTime;
            if (view.Resolving && (view.FlyActive(now) || DronePicks.AwaitingResume)) view.AnimateResolve(now, DronePicks.AwaitingResume);
            else view.Hide();
        }
        wasDown = pressed;
        if (pressed) lastAt = at;
        DronePicks.TickFinger(pressed);
    }

    bool stamping;
    static readonly Vector2[] giftTargets = new Vector2[DronePickDeck.Cards];

    float holdStart = -1f;
    bool downValid;

    // THE BOSS VAULT'S LINE: everything is already the squad's; the items fly out and line up (DroneVaultLineView), a tap during it skips to
    // the end (DronePicks.TickFinger), a NEW tap after it (or VaultLine.HoldSeconds) flies them into their drones.
    int vaultTicks = -1, vaultVersion = -1;
    bool vaultDown;
    void UpdateVault(bool pressed)
    {
        if (view != null && view.Shown) view.Hide();
        if (vaultView == null) vaultView = DroneVaultLineView.Build();
        if (vaultVersion != DronePicks.Version) { vaultVersion = DronePicks.Version; vaultTicks = 0; holdStart = -1f; }
        vaultView.Show(DronePicks.Cards, DronePicks.VaultTier, DronePicks.Version);
        float now = Time.unscaledTime, dealt = DronePicks.RevealSince(now);
        vaultView.Animate(now - DronePicks.StampedAt, dealt);
        int n = DronePicks.Cards.Length, landed = DronePicks.RevealSkipped ? n : VaultLine.Landed(dealt, n);
        if (DronePicks.RevealSkipped) vaultTicks = landed;
        while (vaultTicks < landed) { vaultTicks++; IntroAudio.PlayTick(); }
        if (!DronePicks.RevealDone(now)) { vaultDown = false; return; }
        if (holdStart < 0f) { holdStart = now; Haptics.Play(Haptics.Pulse.Firm); }
        // handed over on RELEASE (a press that began now is not the HOLD TO FLY press: DronePicks.TickFinger would take it for the resume)
        if (pressed && !wasDown) vaultDown = true;
        bool tapped = !pressed && wasDown && vaultDown;
        if (!pressed) vaultDown = false;
        if (tapped || now - holdStart >= VaultLine.HoldSeconds) HandOverVault();
    }

    void HandOverVault()
    {
        int n = DronePicks.CollectVault();
        holdStart = -1f;
        if (n == 0) return;
        Haptics.Play(Haptics.Pulse.Firm);
        var results = DronePicks.VaultResults;
        var targets = new Vector2[n];   // (once per vault)
        for (int i = 0; i < n; i++) targets[i] = DroneScreenPoint(results[i].slot);
        vaultView.BeginFlyAll(targets, n, Time.unscaledTime);
    }

    void HandOverGift(bool all)
    {
        int n = DronePicks.CollectGift(all);
        holdStart = -1f;
        if (n == 0) return;
        Haptics.Play(Haptics.Pulse.Firm);
        for (int i = 0; i < n; i++) giftTargets[i] = DroneScreenPoint(DronePicks.GiftResults[i].slot);
        view.BeginFlyAll(giftTargets, n, Time.unscaledTime);
    }

    void Finger(bool pressed, Vector2 at)
    {
        if (pressed && !wasDown) { downOn = view.Hit(at); downValid = true; downAt = at; lastAt = at; return; }
        if (pressed || !wasDown) return;
        // released
        int on = downOn;
        bool began = downValid;   // (the press began after the cards were down: one that began during the deal is the skip, not a tap)
        downOn = -1; downValid = false;
        if (DronePicks.IsGift)
        {
            if (!began) return;
            // a tap on the card (or anywhere but SKIP ALL) moves on to its flight; SKIP ALL hands the rest over
            if (on == DronePickView.SkipAllIndex) { if (view.Hit(lastAt) == DronePickView.SkipAllIndex) HandOverGift(true); }
            else HandOverGift(false);
            return;
        }
        if (DronePicks.IsOffer)
        {
            // an evolution: the player decides. A tap anywhere else does nothing.
            if (on == DronePickView.TakeIndex && view.Hit(lastAt) == DronePickView.TakeIndex)
            {
                var merged = DronePicks.AcceptOffer();
                if (merged.ok) { Haptics.Play(Haptics.Pulse.Firm); view.BeginFly(0, DroneScreenPoint(merged.slot), Time.unscaledTime); }
            }
            else if (on == DronePickView.SkipIndex && view.Hit(lastAt) == DronePickView.SkipIndex && DronePicks.SkipOffer())
            {
                Haptics.Play(Haptics.Pulse.Light);
                view.BeginDismiss(Time.unscaledTime);
            }
            return;
        }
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
        var result = DronePicks.Choose(on);
        if (!result.ok) return;
        Haptics.Play(Haptics.Pulse.Firm);
        view.BeginFly(on, DroneScreenPoint(result.slot), Time.unscaledTime);
    }

    // Where the changed drone is on the screen (the card's flight ends there); low centre when it cannot be found.
    static Vector2 DroneScreenPoint(int slot)
    {
        var cam = Camera.main;
        var battery = FloatieBattery.Current;
        if (slot < 0) return new Vector2(Screen.width * .5f, Screen.height * .9f);   // star dust and the like: up to the score board
        if (cam == null || battery == null) return new Vector2(Screen.width * .5f, Screen.height * .25f);
        // the squad's slot (0 = the ship's own barrel, 1.. = the extra drones): BodyAt knows both; no drone (a reward) = the ship
        Vector3 world = battery.BodyAt(slot);
        return cam.WorldToScreenPoint(world);
    }
}
