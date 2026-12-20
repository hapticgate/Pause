using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The codex view, opened from the credits screen: category tabs, a scrollable
// grid of cards (sprite + name) and a detail view (large sprite, name,
// category and lore). Undiscovered entries show as a dark silhouette named
// "???" with no lore.
//
// ENEMIES and HAZARDS are one vertically scrolling list in world sections
// (SPACE, FROST, VERDANT, EMBER, TIDE, STORM, DESERT, then BOSSES for enemies), each under a flat
// cel header bar in that world's enemy light with a found/total counter.
// The current section's header stays pinned to the top of the list while
// you scroll through it (pushed up by the next one), and a row of jump chips
// above the list smooth-scrolls to any section. The BOSSES section lists all
// seven bosses from the start; unmet ones show as the locked silhouette ("???") and the
// counter reads met/7. The codex opens on ACHIEVEMENTS (first tab); LOG is the last tab.
//
// Built entirely at runtime on its own overlay canvas as flat 80s-anime cels
// in the Akira palette (CodexPalette): thick ink outlines, flat fills, hard
// angular corners, Kaneda red for selection. Every rect comes from
// ComputeLayout(safe area), which is what CodexTest checks across aspect
// ratios. All motion runs on unscaled time and nothing allocates per frame.
//
// Every card's art and the detail art play the entry's idle animation
// (CodexAnimator, resolved through the game's own art loaders by
// CodexAnimations); the detail view also plays the occasional attack tell.
// Locked entries animate as the ink silhouette. Only cards inside the list's
// viewport tick, nothing ticks behind the detail view, and a closed panel is
// inactive, so nothing animates at all.
public partial class CodexPanel : MonoBehaviour
{
    // ---- Layout constants (canvas units) ----

    public const float GlowMargin = 0f;    // the cel frame's ink line sits inside the body
    public const float Margin = 12f;       // clear of the safe-area edge
    // The panel's vertical budget is set by the smallest screen (a 1280-unit safe
    // height): header, divider, three tab rows, the COLLECT ALL bar, the chip row, a
    // section header with two card rows, and BACK must all fit at once (CodexTest
    // "a section header and two card rows fit the list"). Width drives the card
    // height (a card is its width plus the name strip), so a tablet-wide panel
    // (MaxWidth) lays its cards out four to a row (MinCard), not three taller ones.
    public const float MaxWidth = 820f;
    public const float Pad = 30f;          // left / right
    public const float PadY = 18f;         // top / bottom
    public const float HeaderHeight = 64f;
    public const float DividerHeight = 16f;
    public const float HeaderDividerGap = 2f, DividerTabsGap = 6f;
    public const float BodyGap = 10f;      // tabs -> body, body -> BACK
    // Nine tabs (ACHIEVEMENTS, five entry categories, MUSIC, COMBOS, then the LOG) in three rows of
    // three. Each tab is drawn TabRowHeight tall and its touch target reaches half of
    // every gap around it: TabRowHeight + TabRowGap = 96 units, >= 48 dp /
    // 44 pt wherever the canvas is >= 0.5 dp per unit (UiScale's floor).
    public const int TabsPerRow = 3, TabRows = 3;
    // Tab order: ACHIEVEMENTS first (what the codex opens on), then ENEMIES..SHIPS (Tabs[1..5]), MUSIC, COMBOS, LOG last.
    public const int AchievementsTab = 0;           // index of the ACHIEVEMENTS tab (first)
    public const int MusicTab = 6;                  // index of the MUSIC tab
    public const int CombosTab = 7;                 // index of the COMBOS tab (the atomic fusions: CodexCombosView)
    public const int LogTab = 8;                    // index of the LOG tab (last)
    public const int TabCount = 9;
    // A discovered world's detail view has a sub-tab row: INFO (the lore) | BACKDROPS (that world's
    // backdrop gallery). Same cel tab look as the head tabs; each button is SubTabHeight tall with the
    // gap added as hit padding (>= 48 dp wherever the canvas is >= 0.5 dp per unit).
    public const int DetailTabInfo = 0, DetailTabBackdrops = 1;
    public const float SubTabHeight = 82f, SubTabGap = 14f, SubTabSplit = 12f;
    public const string InfoLabel = "INFO";
    public const float TabRowHeight = 84f;
    public const float TabRowGap = 12f;
    public const float TabsHeight = TabRows * TabRowHeight + (TabRows - 1) * TabRowGap;
    public const float TabGap = 12f;
    public const int TabLabelSize = 24, TabLabelMinSize = 16;
    public const float Gap = 16f;
    public const float MinCard = 170f;     // 3 columns on a phone (716-unit grid), 4 on a tablet-wide panel
    public const float CardNameHeight = 54f;
    public const float GridInset = 8f;
    public const float ChipsHeight = 52f;
    public const float ChipGap = 8f;
    public const float ChipGapTight = 2f;      // with more than six chips (all seven worlds + bosses) the row is tight
    public static float ChipGapFor(int count) { return count > 6 ? ChipGapTight : ChipGap; }
    public const float CollectBarHeight = 72f, CollectBarGap = 4f;    // the COLLECT ALL row under the tabs (its button is 72 tall)
    public const float ChipsGap = 8f;          // chip row -> list
    public const float SectionHeaderHeight = 56f;
    public const float SectionHeaderGap = 12f; // header -> its first card row
    public const float SectionGap = 28f;       // last card row -> next header
    public const int MaxSections = 9;          // up to eight worlds + bosses (Tide is the fifth; Storm the sixth; Desert the seventh; Spire the eighth, once live)

    // ---- Timing (seconds, unscaled) ----

    public const float OpenDuration = .3f;
    public const float CloseDuration = .2f;
    public const float SwapDuration = .22f;
    public const float TabFadeDuration = .18f;
    public const float JumpDuration = .35f;
    // Cards start this far apart in their loops (seconds x card index), so a
    // row of one family doesn't move in lockstep.
    public const float CardPhaseStep = .37f;

    public static readonly CodexCategory[] Tabs =
    {
        CodexCategory.Log, CodexCategory.Enemies, CodexCategory.Hazards,
        CodexCategory.Atoms, CodexCategory.Worlds, CodexCategory.Ships,
    };

    public const string LockedHint = "Not yet discovered.\nKeep flying - it's out there somewhere.";

    public const string AchievementsLabel = "ACHIEVEMENTS";
    public const string MusicLabel = "MUSIC";
    public const string CombosLabel = "COMBOS";
    public const string BackdropsLabel = "BACKDROPS";   // the sub-tab inside a world's detail

    public static string TabName(int i)
    {
        return i == AchievementsTab ? AchievementsLabel : i == MusicTab ? MusicLabel : i == CombosTab ? CombosLabel : CategoryLabel(CategoryOfTab(i));
    }

    // The entry category behind tab button i (not ACHIEVEMENTS / MUSIC): Tabs[1..5] sit at buttons 1..5, the Log at the end.
    public static CodexCategory CategoryOfTab(int i)
    {
        return i == LogTab ? CodexCategory.Log : Tabs[i];
    }

    // The tab button that shows category c (the Log is the last button, the rest sit at their Tabs index).
    public static int TabOfCategory(CodexCategory c)
    {
        return c == CodexCategory.Log ? LogTab : System.Array.IndexOf(Tabs, c);
    }

    public static string CategoryLabel(CodexCategory c)
    {
        switch (c)
        {
            case CodexCategory.Log: return "LOG";
            case CodexCategory.Enemies: return "ENEMIES";
            case CodexCategory.Hazards: return "HAZARDS";
            case CodexCategory.Atoms: return "ATOMS";
            case CodexCategory.Worlds: return "WORLDS";
            default: return "SHIPS";
        }
    }

    public struct Layout
    {
        public Rect panel;      // canvas units, centre-origin
        // The rest are panel-local (origin at the panel centre).
        // (BACK is the shared BackButton, top-left of the safe area: Fit keeps the panel under its band.)
        public Rect header, divider, tabs, body, detail;
        // Sectioned tabs (ENEMIES, HAZARDS): the jump-chip row, and the
        // scrolling list under it (the body less the chips).
        public Rect chips, list;
        // Category tabs: the COLLECT ALL bar under the tab buttons (same look as the Achievements strip), and the body less that bar.
        public Rect collectBar, catBody;
        public int columns;
        public float cardWidth, cardHeight, tabWidth;
        // Wide screens (WideAspect): the tab band is a rail on the left and the body a pane on the right.
        public bool wide;
        public float tabRowHeight;
        public float tabRowGap;   // wide rail: squeezed on a canvas too short for five rows at the full gap
    }

    // Near-square screens (the Z Flip7 cover screen, a foldable's inner screen): safe-area width / height from
    // here up, and at least WideMinWidth units across, lay the panel out as a RAIL of tabs beside the body
    // instead of stacking them (tall phones keep the stack: three tab rows would leave the list a sliver).
    public const float WideAspect = ScreenLayout.WideAspect, WideMinWidth = 700f;
    public const float WideMaxWidth = 1100f;
    public const float RailWidth = 300f, RailGap = 16f;
    public const float WideTabRowHeight = 96f;
    public const float WideMinCard = 156f;     // 3 columns in a 548-unit pane, 4 in a 660-unit one
    public static bool IsWide(Rect safe)
    {
        return safe.width >= WideMinWidth && ScreenLayout.IsWide(safe);
    }

    // Pure: where everything goes for a given safe area (canvas units,
    // centre-origin). The panel fills the safe area (less margin and glow)
    // up to MaxWidth; the grid gets whatever height is left and scrolls.
    public static Layout ComputeLayout(Rect safe)
    {
        var l = new Layout();
        float m = Margin + GlowMargin;
        var avail = Rect.MinMaxRect(safe.xMin + m, safe.yMin + m, safe.xMax - m, safe.yMax - m);
        l.wide = IsWide(safe);
        float w = Mathf.Max(0f, Mathf.Min(avail.width, l.wide ? WideMaxWidth : MaxWidth));
        float h = Mathf.Max(0f, avail.height);
        l.panel = CodexUi.Centered(avail.center.x, avail.center.y, w, h);

        float iw = w - 2f * Pad;
        float left = -w * .5f + Pad, top = h * .5f - PadY, bottom = -h * .5f + PadY;
        l.header = new Rect(left, top - HeaderHeight, iw, HeaderHeight);
        l.divider = CodexUi.Centered(0f, l.header.yMin - HeaderDividerGap - DividerHeight * .5f, iw * .7f, DividerHeight);
        l.tabs = new Rect(left, l.divider.yMin - DividerTabsGap - TabsHeight, iw, TabsHeight);
        l.tabRowHeight = TabRowHeight;
        l.tabRowGap = TabRowGap;
        if (l.wide) return WideLayout(l, iw, left, bottom);
        l.body = Rect.MinMaxRect(left, bottom, left + iw, l.tabs.yMin - BodyGap);
        l.collectBar = new Rect(left, l.body.yMax - CollectBarHeight, iw, CollectBarHeight);
        l.catBody = Rect.MinMaxRect(left, l.body.yMin, left + iw, l.collectBar.yMin - CollectBarGap);
        l.chips = new Rect(left, l.catBody.yMax - ChipsHeight, iw, ChipsHeight);
        l.list = Rect.MinMaxRect(left, l.catBody.yMin, left + iw, l.chips.yMin - ChipsGap);
        l.detail = Rect.MinMaxRect(left, bottom, left + iw, l.divider.yMin - DividerTabsGap);

        float gridW = iw - 2f * GridInset;
        l.columns = Mathf.Clamp(Mathf.FloorToInt((gridW + Gap) / (MinCard + Gap)), 2, 5);
        l.cardWidth = (gridW - Gap * (l.columns - 1)) / l.columns;
        l.cardHeight = l.cardWidth + CardNameHeight - 14f;
        l.tabWidth = (iw - TabGap * (TabsPerRow - 1)) / TabsPerRow;
        return l;
    }

    // The wide variant: header, divider and BACK as above; between them the tabs stand in a rail on the
    // left (ACHIEVEMENTS alone on top, then two to a row) and the body fills the pane to its right, the
    // whole height the stacked tabs used to take.
    static Layout WideLayout(Layout l, float iw, float left, float bottom)
    {
        l.tabRowHeight = WideTabRowHeight;
        float top = l.divider.yMin - DividerTabsGap, floor = bottom;
        // a short canvas (a Z Flip cover screen at a high density) gives the rail less than five rows and four gaps:
        // the gaps give way first (the rows stay finger-sized)
        l.tabRowGap = Mathf.Clamp((top - floor - WideRows * WideTabRowHeight) / (WideRows - 1), 2f, TabRowGap);
        float railH = WideRows * WideTabRowHeight + (WideRows - 1) * l.tabRowGap;
        l.tabs = new Rect(left, top - railH, RailWidth, railH);
        float paneLeft = left + RailWidth + RailGap;
        l.body = Rect.MinMaxRect(paneLeft, floor, left + iw, top);
        l.collectBar = new Rect(paneLeft, l.body.yMax - CollectBarHeight, l.body.width, CollectBarHeight);
        l.catBody = Rect.MinMaxRect(paneLeft, l.body.yMin, left + iw, l.collectBar.yMin - CollectBarGap);
        // the pane is narrow: the jump chips take two rows (up to WideChipRows) so each keeps a readable label
        float chipsH = WideChipRows * ChipsHeight + (WideChipRows - 1) * ChipGap;
        l.chips = new Rect(paneLeft, l.catBody.yMax - chipsH, l.body.width, chipsH);
        l.list = Rect.MinMaxRect(paneLeft, l.catBody.yMin, left + iw, l.chips.yMin - ChipsGap);
        l.detail = Rect.MinMaxRect(left, floor, left + iw, top);
        float gridW = l.body.width - 2f * GridInset;
        l.columns = Mathf.Clamp(Mathf.FloorToInt((gridW + Gap) / (WideMinCard + Gap)), 2, 5);
        l.cardWidth = (gridW - Gap * (l.columns - 1)) / l.columns;
        l.cardHeight = l.cardWidth + CardNameHeight - 14f;
        l.tabWidth = (RailWidth - TabGap) * .5f;
        return l;
    }

    public const int WideRows = 5, WideChipRows = 2, WideChipsOneRow = 4;

    // Tab `i`'s drawn rect (panel-local): row-major, 3 + 3 + 3 (wide: 1 + 2 + 2 + 2 + 2).
    public static Rect TabRect(Layout l, int i)
    {
        if (l.wide)
        {
            int wrow = (i + 1) / 2, wcol = (i + 1) % 2;
            float rw = i == 0 ? l.tabs.width : l.tabWidth;
            float wx = i == 0 || wcol == 0 ? l.tabs.xMin : l.tabs.xMin + l.tabWidth + TabGap;
            return new Rect(wx, l.tabs.yMax - (wrow + 1) * l.tabRowHeight - wrow * l.tabRowGap, rw, l.tabRowHeight);
        }
        int row = i / TabsPerRow, col = i % TabsPerRow;
        int inRow = Mathf.Min(TabsPerRow, TabCount - row * TabsPerRow);
        float w = (l.tabs.width - TabGap * (inRow - 1)) / inRow;
        float x = l.tabs.xMin + col * (w + TabGap);
        float y = l.tabs.yMax - (row + 1) * TabRowHeight - row * TabRowGap;
        return new Rect(x, y, w, TabRowHeight);
    }

    // ---------------------------------------------------------------------
    // Sections
    // ---------------------------------------------------------------------

    // Tabs shown as world sections rather than one plain grid.
    public static bool IsSectioned(CodexCategory c)
    {
        return c == CodexCategory.Enemies || c == CodexCategory.Hazards;
    }

    public const int BossWorld = -1;

    public sealed class Section
    {
        public string label;
        public Color color;
        public int world;            // WorldManager.Worlds index, or BossWorld
        public readonly List<CodexEntry> entries = new List<CodexEntry>();
        public int discovered;
        // "5/8" for a world; the bosses read met/7.
        public string counter;
    }

    public static string WorldLabel(int world)
    {
        return world == BossWorld ? "BOSSES" : EnemyRoster.WorldKeys[world].ToUpperInvariant();
    }

    // Header accent: each world's signature enemy light; the bosses get
    // the hostile bruise.
    public static Color SectionColor(int world)
    {
        return world == BossWorld ? EnemyPalette.BruiseHi : EnemyPalette.WorldLight(world);
    }

    // Order inside a world: fighters by tier, chaser, alien, big; rocks by
    // tier, then the mine.
    static int RoleRank(EnemyRole role)
    {
        switch (role)
        {
            case EnemyRole.Fighter: case EnemyRole.Rock: return 0;
            case EnemyRole.Chaser: case EnemyRole.Mine: return 1;
            case EnemyRole.Alien: return 2;
            default: return 3;
        }
    }

    // The listed entries of a tab, in display sections. A plain tab is one
    // unlabelled section. Built on Populate only, never per frame.
    public static List<Section> SectionsFor(CodexCategory c)
    {
        var sections = new List<Section>();
        var entries = Codex.Entries;
        if (!IsSectioned(c))
        {
            var all = new Section { label = CategoryLabel(c), color = CodexUi.Accent, world = 0 };
            foreach (var e in entries)
            {
                if (e.category != c || !Codex.IsListed(e)) continue;
                all.entries.Add(e);
            }
            Finish(all);
            sections.Add(all);
            return sections;
        }

        int worlds = Mathf.Min(EnemyRoster.WorldKeys.Length, WorldManager.LiveWorldCount);   // (a world the loop cannot reach has no section)
        var keys = new List<int>[worlds];
        for (int w = 0; w < worlds; w++)
        {
            sections.Add(new Section { label = WorldLabel(w), color = SectionColor(w), world = w });
            keys[w] = new List<int>();
        }
        var bosses = new Section { label = WorldLabel(BossWorld), color = SectionColor(BossWorld), world = BossWorld };
        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            if (e.category != c || !Codex.IsListed(e)) continue;
            if (BossCatalog.Find(e.id) != null) { bosses.entries.Add(e); continue; }
            var def = EnemyRoster.FindByCodexId(e.id);
            var elite = def == null ? EliteCatalog.FindByCodexId(e.id) : null;
            // elite ships close their own world's section
            int w = def != null ? Mathf.Clamp(def.world, 0, worlds - 1) :
                    elite != null ? Mathf.Clamp(elite.WorldIndex, 0, worlds - 1) : 0;
            // (an entry with no roster def: an elite closes its section; Space's four hazard-rock types (no roster def) sit after the roster rocks, before the mine)
            int key = def != null ? RoleRank(def.role) * 100 + def.tier :
                      elite == null && c == CodexCategory.Hazards ? RoleRank(EnemyRole.Rock) * 100 + 50 : 999;
            // Ties keep catalogue order.
            InsertSorted(sections[w].entries, keys[w], e, key * 1000 + i);
        }
        for (int w = 0; w < worlds; w++) Finish(sections[w]);
        if (bosses.entries.Count > 0)
        {
            Finish(bosses);
            sections.Add(bosses);
        }
        return sections;
    }

    static void InsertSorted(List<CodexEntry> list, List<int> keys, CodexEntry e, int key)
    {
        int at = keys.Count;
        while (at > 0 && keys[at - 1] > key) at--;
        keys.Insert(at, key);
        list.Insert(at, e);
    }

    static void Finish(Section s)
    {
        s.discovered = 0;
        foreach (var e in s.entries) if (Codex.IsDiscovered(e)) s.discovered++;
        s.counter = s.discovered + "/" + s.entries.Count;
    }

    // ---------------------------------------------------------------------
    // Opening
    // ---------------------------------------------------------------------

    static CodexPanel instance;
    public static CodexPanel Current { get { return instance; } }

    public static event Action Closed;

    public static CodexPanel Open(Font font)
    {
        if (instance == null) instance = Build(font);
        instance.Show();
        return instance;
    }

    // ---- Built state (cached; nothing is looked up per frame) ----

    Font font;
    Canvas canvas;
    Image scrim;
    RectTransform panel;
    CanvasGroup panelGroup;
    Text title, counter;
    RectTransform marker;
    Image divider;
    RectTransform tabsRoot;
    CanvasGroup tabsGroup;
    Image[] tabFrames;
    Text[] tabLabels;
    Image[] tabDots;
    // Unlock-reward collecting: COLLECT ALL for the open tab (header, right of the counter) and COLLECT for the open
    // entry (detail, beside the category pill). Both hide when nothing is waiting.
    Image collectTabFrame, collectDetailFrame;
    Button collectTabButton, collectDetailButton;
    Text collectTabLabel, collectDetailLabel, collectBarText;
    // LAST STAND (KillCamArchive.CodexId): WATCH opens the saved kill cam (CodexReplayViewer), in the COLLECT slot.
    Image watchFrame;
    Button watchButton;
    Text watchLabel;
    // The hostile entries' VERSUS YOU table at the foot of the lore card (DamageLog): hurt you / killed you / share.
    RectTransform tallyRoot;
    Text[] tallyValues, tallyHeads;
    bool tallyShown;
    float feedbackUntil;
    string feedbackText;
    CodexCollectSequence sequence;      // COLLECT ALL's glide-and-pay sequence while it plays
    CodexDustFx dustFx;                 // the Shop's star-dust burst, one per find, flying to the counter
    RectTransform dustLayer;
    public CodexDustFx DustFx { get { return dustFx; } }
    int sequenceShown;                  // dust paid so far by the running sequence (the counter ticks up)
    RectTransform grid, viewport, content;
    CanvasGroup gridGroup;
    ScrollRect scroll;
    Card[] cards;
    RectTransform detail;
    CanvasGroup detailGroup;
    Image detailFrame, detailFrameEdge, detailMask, detailArt;
    CodexAnimator detailAnim;
    Mask detailMaskComp;
    CodexBulletMarks loreMarks;
    const float LoreLeft = 30f;
    public const int LoreMaxSize = 26, BulletLoreMaxSize = 30;
    Text detailName, detailPillLabel, detailSubtitle, detailLore, detailIndex;
    Image detailPill, detailLoreCard, detailLoreEdge;
    RectTransform detailArtBox;
    global::BackButton backButton;
    RectTransform chipsRoot;
    CanvasGroup chipsGroup;
    CodexAchievementsView ach;
    CodexMusicView music;
    CodexCombosView combos;
    CodexDronesView drones;                 // the DRONES page inside the COMBOS tab (combosOpen stays true while it shows)
    bool dronesOpen;
    CodexBackdropsView backdrops;           // the gallery inside a world's detail (BACKDROPS sub-tab)
    RectTransform infoRoot;                 // the detail's art / name / lore (hidden while the gallery shows)
    Image[] subFrames;
    Text[] subLabels;
    int detailTab;                          // DetailTabInfo | DetailTabBackdrops
    bool subTabsShown;                      // a discovered world's detail
    bool achievementsOpen, musicOpen, combosOpen;
    Chip[] chips;
    SectionBar[] headers;
    SectionBar sticky;

    Layout layout;
    CodexCategory category = CodexCategory.Log;
    CodexEntry[] shown = new CodexEntry[0];
    int shownCount;
    CodexEntry detailEntry;
    List<Section> sections = new List<Section>();
    readonly float[] sectionTop = new float[MaxSections];   // content-space y of each header's top edge
    readonly int[] sectionStart = new int[MaxSections];     // first card index of each section
    bool sectioned;
    Rect gridRect;
    int stickySection = -2, activeChip = -2;
    int jumpTarget = -1;      // chip highlighted after a jump, until the player scrolls
    bool jumping;
    float jumpAt, jumpFrom, jumpTo, lastSetY;

    enum Phase { Hidden, Opening, Open, Closing }
    Phase phase = Phase.Hidden;
    float phaseAt;
    bool inDetail;
    float swapAt = -10f, tabAt = -10f;
    int lastW, lastH;
    Rect lastSafe;

    class SectionBar
    {
        public RectTransform rt;
        public Image frame;
        public Text label, counter;
    }

    class Chip
    {
        public RectTransform rt;
        public Image frame;
        public Text label;
        public Button button;
    }

    class Card
    {
        public RectTransform rt;
        public Button button;
        public Image frame, edge, mask, art, lockIcon, newDot;
        public Mask maskComp;
        public RectTransform artBox;
        public Text name;
        public CodexEntry entry;
        public CodexAnimator anim;
    }

    public bool IsOpen { get { return phase == Phase.Opening || phase == Phase.Open; } }
    // The ACHIEVEMENTS tab (not a CodexCategory: its cards are achievements, not entries).
    public CodexAchievementsView Achievements { get { return ach; } }
    public bool AchievementsOpen { get { return achievementsOpen; } }
    // The MUSIC tab (not a CodexCategory: its cards are tracks).
    public CodexMusicView Music { get { return music; } }
    public bool MusicOpen { get { return musicOpen; } }
    public CodexCombosView Combos { get { return combos; } }
    public bool CombosOpen { get { return combosOpen; } }
    // The BACKDROPS sub-tab of a discovered world's detail (its cards are backdrops, opened in CodexBackdropViewer).
    public CodexBackdropsView Backdrops { get { return backdrops; } }
    public bool BackdropsOpen { get { return inDetail && detailTab == DetailTabBackdrops && backdrops.Active; } }
    public bool SubTabsShown { get { return inDetail && subTabsShown; } }
    public int DetailTab { get { return detailTab; } }
    public Text SubTabLabel(int i) { return subLabels[i]; }
    public Image SubTabFrame(int i) { return subFrames[i]; }
    bool OtherViewOpen { get { return achievementsOpen || musicOpen || combosOpen; } }
    public bool InDetail { get { return inDetail; } }
    public CodexCategory Category { get { return category; } }
    public CodexEntry DetailEntry { get { return detailEntry; } }
    public RectTransform Panel { get { return panel; } }
    public Layout CurrentLayout { get { return layout; } }
    public Button BackButton { get { return backButton != null ? backButton.Button : null; } }
    public global::BackButton BackControl { get { return backButton; } }
    public Text DetailName { get { return detailName; } }
    public Image DetailPill { get { return detailPill; } }
    public Image DetailLoreCard { get { return detailLoreCard; } }
    public Text DetailLore { get { return detailLore; } }
    public Image DetailArt { get { return detailArt; } }
    public Text DetailSubtitle { get { return detailSubtitle; } }
    public Text Counter { get { return counter; } }
    public int VisibleCards { get { return shownCount; } }

    public Button CardButton(int i) { return cards[i].button; }
    public Text CardName(int i) { return cards[i].name; }
    public Image CardArt(int i) { return cards[i].art; }
    public CodexEntry CardEntry(int i) { return cards[i].entry; }
    public CodexAnimator CardAnimator(int i) { return cards[i].anim; }
    public CodexAnimator DetailAnimator { get { return detailAnim; } }
    public RectTransform CardArtBox(int i) { return cards[i].artBox; }
    public RectTransform CardRect(int i) { return cards[i].rt; }
    public Text TabLabel(int i) { return tabLabels[i]; }

    // Sections of the current tab (one unlabelled section on a plain tab).
    public bool Sectioned { get { return sectioned; } }
    public int SectionCount { get { return sections.Count; } }
    public Section SectionAt(int i) { return sections[i]; }
    public int SectionStart(int i) { return sectionStart[i]; }
    public float SectionTop(int i) { return sectionTop[i]; }
    public Text SectionLabel(int i) { return headers[i].label; }
    public Text SectionCounter(int i) { return headers[i].counter; }
    public RectTransform SectionHeaderRect(int i) { return headers[i].rt; }
    public Button ChipButton(int i) { return chips[i].button; }
    public Text ChipLabel(int i) { return chips[i].label; }
    public RectTransform ChipRect(int i) { return chips[i].rt; }
    public int ActiveChip { get { return activeChip; } }
    public RectTransform ChipsRoot { get { return chipsRoot; } }
    // The pinned header: which section it shows (-1 = none pinned) and its label.
    public int StickySection { get { return stickySection; } }
    public Text StickyLabel { get { return sticky.label; } }
    public Text StickyCounter { get { return sticky.counter; } }
    public RectTransform StickyRect { get { return sticky.rt; } }
    public RectTransform Viewport { get { return viewport; } }
    public RectTransform Content { get { return content; } }
    public float ScrollY { get { return content.anchoredPosition.y; } }
    public float MaxScroll { get { return Mathf.Max(0f, content.sizeDelta.y - viewport.rect.height); } }

    // ---------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------

    void Fit()
    {
        lastW = ScreenInfo.Width;
        lastH = ScreenInfo.Height;
        lastSafe = ScreenInfo.SafeArea;
        Canvas.ForceUpdateCanvases();
        ApplyLayout(PageSafeUnits(canvas));
    }

    // The safe area the panel lays out in (canvas units): the screen's, under the shared BACK's band (top-left).
    public static Rect PageSafeUnits(Canvas canvas)
    {
        return global::BackButton.BelowBand(CodexUi.SafeAreaUnits(canvas), canvas);
    }

    // Public so tests can lay the panel out for any safe area.
    public void ApplyLayout(Rect safeUnits)
    {
        layout = ComputeLayout(safeUnits);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = layout.panel.center;
        panel.sizeDelta = layout.panel.size;

        var h = layout.header;
        title.text = "ATLAS LOG";
        float titleW = Mathf.Ceil(title.preferredWidth) + 4f;
        CodexUi.Place(title.rectTransform, new Rect(h.xMin + 40f, h.yMin, titleW, h.height));
        CodexUi.Place(marker, CodexUi.Centered(h.xMin + 14f, h.center.y, 28f, 28f));
        headerTitleW = titleW;
        PlaceHeader();
        CodexUi.Place(divider.rectTransform, layout.divider);

        CodexUi.Place(tabsRoot, layout.tabs);
        for (int i = 0; i < TabCount; i++)
        {
            Rect t = TabRect(layout, i);   // panel-local -> the tab band's own centre-origin space
            t.center -= layout.tabs.center;
            CodexUi.Place(tabFrames[i].rectTransform, t);
            // the hit area spans half the gap actually left between the rows (a short wide rail squeezes it)
            tabFrames[i].raycastPadding = new Vector4(-TabGap * .5f, -layout.tabRowGap * .5f, -TabGap * .5f, -layout.tabRowGap * .5f);
        }

        gridRect = sectioned ? layout.list : layout.catBody;
        CodexUi.Place(grid, gridRect);
        CodexUi.Place(chipsRoot, layout.chips);
        CodexUi.Place(detail, layout.detail);
        if (backButton != null) backButton.Place();

        SizeDots();
        LayoutCards();
        LayoutDetail();
        ach.ApplyLayout(layout.body, layout);
        music.ApplyLayout(layout.catBody, layout);   // below the COLLECT ALL bar, never under it
        combos.ApplyLayout(layout.catBody);
        drones.ApplyLayout(layout.catBody);
        LayoutSubTabs();
    }

    float headerTitleW;
    public const float CollectTabWidth = 230f;

    // The header's counter (COLLECT ALL now lives in the bar under the tabs, like the Achievements strip).
    void PlaceHeader()
    {
        var h = layout.header;
        float left = h.xMin + 40f + headerTitleW + 16f;
        CodexUi.Place(counter.rectTransform, new Rect(left, h.yMin, Mathf.Max(0f, h.xMax - left), h.height));
        PlaceCollectBar();
    }

    // COLLECT ALL: right end of the bar, the Achievements button's size; "N TO COLLECT" on the left.
    void PlaceCollectBar()
    {
        if (collectTabFrame == null) return;
        var r = layout.collectBar;
        float btnW = Mathf.Min(CodexAchievementsView.CollectAllWidth, r.width * .42f), btnH = 72f;
        CodexUi.Place(collectTabFrame.rectTransform, CodexUi.Centered(r.xMax - 20f - btnW * .5f, r.center.y, btnW, btnH));
        if (collectBarText != null)
            CodexUi.Place(collectBarText.rectTransform, new Rect(r.xMin + 28f, r.yMin, Mathf.Max(0f, r.width - btnW - 68f), r.height));
    }

    void SizeDots()
    {
        float d = DotUnits();
        if (tabDots != null) foreach (var dot in tabDots) if (dot != null) dot.rectTransform.sizeDelta = new Vector2(d, d);
        if (cards != null) foreach (var c in cards) if (c != null && c.newDot != null) c.newDot.rectTransform.sizeDelta = new Vector2(d, d);
    }

    void LayoutCards()
    {
        float w = layout.cardWidth, h = layout.cardHeight;
        float gridW = layout.body.width - 2f * GridInset;
        float art = Mathf.Min(w - 36f, h - CardNameHeight - 14f);
        int cols = layout.columns;

        // Sections stack down the content: header bar, its card rows, a gap.
        float y = GridInset;
        int sectionCount = Mathf.Min(sections.Count, MaxSections);
        for (int s = 0; s < sectionCount; s++)
        {
            if (s > 0) y += SectionGap;
            sectionTop[s] = y;
            if (sectioned)
            {
                var hr = headers[s].rt;
                hr.anchorMin = hr.anchorMax = new Vector2(.5f, 1f);
                hr.pivot = new Vector2(.5f, 1f);
                hr.anchoredPosition = new Vector2(0f, -y);
                hr.sizeDelta = new Vector2(gridW, SectionHeaderHeight);
                y += SectionHeaderHeight + SectionHeaderGap;
            }
            int n = sections[s].entries.Count;
            for (int k = 0; k < n; k++)
            {
                int i = sectionStart[s] + k;
                if (i >= cards.Length) break;
                int col = k % cols, row = k / cols;
                var c = cards[i];
                c.rt.anchorMin = c.rt.anchorMax = new Vector2(.5f, 1f);
                c.rt.pivot = new Vector2(.5f, .5f);
                c.rt.anchoredPosition = new Vector2(-gridW * .5f + w * .5f + col * (w + Gap), -(y + h * .5f + row * (h + Gap)));
                c.rt.sizeDelta = new Vector2(w, h);
            }
            int rows = (n + cols - 1) / cols;
            if (rows > 0) y += rows * h + (rows - 1) * Gap;
        }
        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            CodexUi.Place(c.artBox, CodexUi.Centered(0f, h * .5f - 14f - art * .5f, art, art));
            c.anim.Relayout();
            CodexUi.Place(c.name.rectTransform, CodexUi.Centered(0f, -h * .5f + 8f + CardNameHeight * .5f, w - 20f, CardNameHeight));
            CodexUi.Place(c.lockIcon.rectTransform, CodexUi.Centered(w * .5f - 24f, h * .5f - 24f, 24f, 24f));
        }
        float height = shownCount <= 0 && !sectioned ? 0f : y + GridInset;
        content.sizeDelta = new Vector2(0f, height);

        // Jump chips share the row evenly (wide: two rows once there are more than WideChipsOneRow).
        int chipCount = sectioned ? sectionCount : 0;
        if (chipCount > 0)
        {
            float gap = ChipGapFor(chipCount);
            int chipRows = layout.wide && chipCount > WideChipsOneRow ? WideChipRows : 1;
            int perRow = (chipCount + chipRows - 1) / chipRows;
            if (chipRows > 1) gap = ChipGap;
            float cw = (layout.chips.width - gap * (perRow - 1)) / perRow;
            for (int i = 0; i < chipCount; i++)
            {
                int r = i / perRow, c = i % perRow;
                float x = -layout.chips.width * .5f + cw * .5f + c * (cw + gap);
                float cy = layout.chips.height * .5f - ChipsHeight * .5f - r * (ChipsHeight + ChipGap);
                CodexUi.Place(chips[i].rt, CodexUi.Centered(x, cy, cw, ChipsHeight));
            }
        }
        // A resize can move the headers under the pinned one.
        stickySection = -2;
        UpdateSticky();
    }

    // ---------------------------------------------------------------------
    // State
    // ---------------------------------------------------------------------

    void Show()
    {
        gameObject.SetActive(true);
        // Old progress becomes achievements the first time (and derived ones are current).
        AchievementMigration.RunIfNeeded();
        Codex.Reload();
        AchievementTracker.RefreshCodex();
        if (achievementsOpen) HideAchievements();
        if (musicOpen) HideMusic();
        if (combosOpen) HideCombos();
        HideWorldBackdrops();
        RefreshCounter();
        // The codex owns Back/Escape while it is up (BackNavigator layer), so
        // the home screen's back-to-quit never sees those presses.
        BackNavigator.Register(this, OnBackPressed);
        CodexTheme.Open();

        inDetail = false;
        detailEntry = null;
        Fit();
        Populate(category);
        ShowAchievements();   // the codex always opens on ACHIEVEMENTS (the first tab)
        PaintNewDots();
        phase = Phase.Opening;
        phaseAt = Time.unscaledTime;
        swapAt = tabAt = -10f;
        ApplyFrame(0f);
    }

    public void Close()
    {
        FinishSequence();
        if (phase == Phase.Hidden || phase == Phase.Closing) return;
        if (CodexBackdropViewer.IsOpen) CodexBackdropViewer.Current.Close();
        if (CodexReplayViewer.IsOpen) CodexReplayViewer.Current.Close();
        CodexMusicPlayer.Stop();
        CodexTheme.Close();   // the codex song ends and the menu music comes back as the codex closes
        phase = Phase.Closing;
        phaseAt = Time.unscaledTime;
    }

    // BackNavigator layer: consumes every press until fully hidden (a press
    // during the close animation must not fall through to quit).
    bool OnBackPressed()
    {
        if (phase == Phase.Hidden) return false;
        Back();
        return true;
    }

    // Back button / Escape: detail -> grid -> closed.
    public void Back()
    {
        if (sequence != null) { FinishSequence(); return; }
        if (phase != Phase.Open && phase != Phase.Opening) return;
        if (achievementsOpen && ach.InDetail) ach.CloseDetail();
        else if (inDetail && detailTab == DetailTabBackdrops) SelectDetailTab(DetailTabInfo);   // gallery -> world detail
        else if (inDetail) ShowGrid();
        else Close();
    }

    public void ShowCategory(CodexCategory c)
    {
        ShowCategoryInner(c);
        Codex.AckTab(c);   // the tab was interacted with: its dot (and home count share) goes
        PaintNewDots();
    }

    void ShowCategoryInner(CodexCategory c)
    {
        if (inDetail) ShowGrid();
        if (OtherViewOpen)
        {
            HideAchievements();
            HideMusic();
            HideCombos();
            Populate(c);
            tabAt = Time.unscaledTime;
            return;
        }
        if (c == category && shownCount > 0) return;
        Populate(c);
        tabAt = Time.unscaledTime;
    }

    // A tab button: AchievementsTab, 1-5 the entry categories, MusicTab, LogTab.
    public void ShowTab(int i)
    {
        if (sequence != null) FinishSequence();
        feedbackUntil = 0f;
        if (i == AchievementsTab) ShowAchievements();
        else if (i == MusicTab) ShowMusic();
        else if (i == CombosTab) ShowCombos();
        else if (i == LogTab || (i > AchievementsTab && i < Tabs.Length)) ShowCategory(CategoryOfTab(i));
    }

    public void ShowAchievements()
    {
        if (inDetail) ShowGrid();
        if (achievementsOpen) { ach.CloseDetail(); Codex.AckAchievements(); PaintNewDots(); return; }
        HideMusic();
        HideCombos();
        achievementsOpen = true;
        grid.gameObject.SetActive(false);
        chipsRoot.gameObject.SetActive(false);
        ach.ApplyLayout(layout.body, layout);
        ach.Show();
        PaintTabs();
        RefreshCounter();
        tabAt = Time.unscaledTime;
        Codex.AckAchievements();
        PaintNewDots();
    }

    public void ShowMusic()
    {
        if (inDetail) ShowGrid();
        if (musicOpen) return;
        if (achievementsOpen) HideAchievements();
        HideCombos();
        musicOpen = true;
        grid.gameObject.SetActive(false);
        chipsRoot.gameObject.SetActive(false);
        music.ApplyLayout(layout.catBody, layout);
        music.Show();
        PaintTabs();
        RefreshCounter();
        tabAt = Time.unscaledTime;
        PaintNewDots();
    }

    // The COMBOS tab: every atomic fusion, found or not (CodexCombosView).
    public void ShowCombos()
    {
        if (inDetail) ShowGrid();
        if (combosOpen) { if (dronesOpen) ShowAtoms(); return; }
        if (achievementsOpen) HideAchievements();
        HideMusic();
        combosOpen = true;
        grid.gameObject.SetActive(false);
        chipsRoot.gameObject.SetActive(false);
        combos.ApplyLayout(layout.catBody);
        combos.Show();   // clears its NEW dot
        PaintTabs();
        RefreshCounter();
        tabAt = Time.unscaledTime;
        PaintNewDots();
    }

    void HideCombos()
    {
        if (!combosOpen) return;
        combosOpen = false;
        if (dronesOpen) { dronesOpen = false; drones.Hide(); }
        combos.Hide();
        grid.gameObject.SetActive(true);
        chipsRoot.gameObject.SetActive(sectioned);
        RefreshCounter();
    }

    void HideMusic()
    {
        if (!musicOpen) return;
        musicOpen = false;
        music.Hide();   // stops the track, which gives the menu music back
        grid.gameObject.SetActive(true);
        chipsRoot.gameObject.SetActive(sectioned);
        RefreshCounter();
    }

    void HideAchievements()
    {
        if (!achievementsOpen) return;
        achievementsOpen = false;
        ach.Hide();
        grid.gameObject.SetActive(true);
        chipsRoot.gameObject.SetActive(sectioned);
        RefreshCounter();
    }

    // The tab row's selection colours (deep teal marks the selection: CodexUi.SelectFill).
    void PaintTabs()
    {
        for (int i = 0; i < TabCount; i++)
        {
            bool active = i == MusicTab ? musicOpen : i == CombosTab ? combosOpen : i == AchievementsTab ? achievementsOpen : (!OtherViewOpen && CategoryOfTab(i) == category);
            tabFrames[i].color = active ? CodexUi.SelectFill : CodexUi.Idle;
            tabLabels[i].color = active ? CodexUi.Body : CodexUi.Muted;
        }
    }

    // After a claim: the counter and the open view are current.
    public void OnAchievementsChanged()
    {
        RefreshCounter();
        PaintNewDots();
    }

    public void ShowGrid()
    {
        artTaps = 0;
        if (!inDetail) return;
        inDetail = false;
        HideWorldBackdrops();
        swapAt = Time.unscaledTime;
        PaintNewDots();
        // Unlocks can't change while the panel is open, but names can be
        // re-read cheaply here if they ever do.
    }

    void OnCardClicked(int index)
    {
        if (index < 0 || index >= shownCount || inDetail) return;
        ShowDetail(cards[index].entry);
    }

    void Populate(CodexCategory c, bool keepScroll = false)
    {
        float keepY = content.anchoredPosition.y;
        category = c;
        sectioned = IsSectioned(c);
        sections = SectionsFor(c);
        shownCount = 0;
        for (int s = 0; s < sections.Count && s < MaxSections; s++)
        {
            sectionStart[s] = shownCount;
            foreach (var e in sections[s].entries)
            {
                if (shownCount >= cards.Length) break;
                var card = cards[shownCount++];
                card.entry = e;
                bool found = Codex.IsDiscovered(e);
                card.name.text = Codex.DisplayName(e);
                card.name.color = found ? CodexUi.Body : CodexUi.Muted;
                card.edge.color = found ? CodexUi.Accent : CodexUi.Locked;
                card.lockIcon.gameObject.SetActive(!found);
                ApplyArt(card.art, card.mask, card.maskComp, e, found);
                card.anim.Bind(CodexAnimations.For(e), !found, false, (shownCount - 1) * CardPhaseStep);
            }
        }
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].rt.gameObject.SetActive(i < shownCount);
            cards[i].anim.Ticking = false;
        }

        for (int i = 0; i < MaxSections; i++)
        {
            bool on = sectioned && i < sections.Count;
            headers[i].rt.gameObject.SetActive(on);
            chips[i].rt.gameObject.SetActive(on);
            if (!on) continue;
            PaintBar(headers[i], sections[i]);
            chips[i].label.text = sections[i].label;
        }
        chipsRoot.gameObject.SetActive(sectioned);

        PaintTabs();
        PaintNewDots();

        gridRect = sectioned ? layout.list : layout.catBody;
        CodexUi.Place(grid, gridRect);
        jumping = false;
        jumpTarget = -1;
        activeChip = -2;   // repaint the chips
        LayoutCards();
        scroll.velocity = Vector2.zero;
        SetScrollY(keepScroll ? Mathf.Clamp(keepY, 0f, MaxScroll) : 0f);
    }

    // ---------------------------------------------------------------------
    // Scrolling: pinned header and jump chips
    // ---------------------------------------------------------------------

    // Smooth-scrolls (unscaled time) so the section's header sits at the top
    // of the list, or as close as the end of the list allows.
    public void JumpToSection(int s)
    {
        if (!sectioned || s < 0 || s >= sections.Count || s >= MaxSections || inDetail) return;
        scroll.StopMovement();
        jumpFrom = content.anchoredPosition.y;
        jumpTo = JumpTargetY(s);
        jumpAt = Time.unscaledTime;
        lastSetY = jumpFrom;
        jumping = true;
        jumpTarget = s;
        UpdateSticky();
    }

    // Where a jump to the section lands: its header at the top of the list.
    public float JumpTargetY(int s)
    {
        return Mathf.Clamp(s == 0 ? 0f : sectionTop[s], 0f, MaxScroll);
    }

    public void SetScrollY(float y)
    {
        var p = content.anchoredPosition;
        p.y = y;
        content.anchoredPosition = p;
        lastSetY = y;
        UpdateSticky();
    }

    void UpdateJump(float now)
    {
        if (!jumping) return;
        // The player grabbed the list mid-jump: let go of it.
        if (Mathf.Abs(content.anchoredPosition.y - lastSetY) > .5f) { jumping = false; return; }
        float t = (now - jumpAt) / JumpDuration;
        SetScrollY(Mathf.LerpUnclamped(jumpFrom, jumpTo, CodexUi.EaseOutCubic(t)));
        if (t >= 1f) jumping = false;
    }

    void OnScrolled(Vector2 normalized)
    {
        // Moved by a drag or inertia rather than a jump: the chip follows
        // the list again.
        if (!jumping && Mathf.Abs(content.anchoredPosition.y - lastSetY) > .5f)
        {
            jumpTarget = -1;
            lastSetY = content.anchoredPosition.y;
        }
        UpdateSticky();
    }

    // The section whose header has reached the top of the list, or -1.
    public int SectionAtScroll(float y)
    {
        int s = -1;
        if (!sectioned) return s;
        for (int i = 0; i < sections.Count && i < MaxSections; i++)
            if (sectionTop[i] <= y + .01f) s = i;
        return s;
    }

    // Arithmetic and, only when the section changes, a repaint: nothing
    // allocates while scrolling.
    void UpdateSticky()
    {
        if (sticky == null) return;
        float y = content.anchoredPosition.y;
        int s = SectionAtScroll(y);
        if (s != stickySection)
        {
            stickySection = s;
            sticky.rt.gameObject.SetActive(s >= 0);
            if (s >= 0) PaintBar(sticky, sections[s]);
        }
        if (s >= 0)
        {
            // The next header pushes the pinned one up and out.
            float push = 0f;
            if (s + 1 < sections.Count && s + 1 < MaxSections)
                push = Mathf.Max(0f, SectionHeaderHeight - (sectionTop[s + 1] - y));
            if (!Mathf.Approximately(sticky.rt.anchoredPosition.y, push))
                sticky.rt.anchoredPosition = new Vector2(0f, push);
        }

        int chip = !sectioned ? -1 : jumpTarget >= 0 ? jumpTarget : Mathf.Max(s, 0);
        if (chip != activeChip)
        {
            activeChip = chip;
            for (int i = 0; i < sections.Count && i < MaxSections; i++)
            {
                bool on = i == chip;
                chips[i].frame.color = on ? sections[i].color : CodexUi.Idle;
                chips[i].label.color = on ? CodexUi.Ink : sections[i].color;
            }
        }
    }

    static void ApplyArt(Image art, Image mask, Mask maskComp, CodexEntry e, bool found)
    {
        art.sprite = e.Sprite;
        art.enabled = art.sprite != null;
        // Locked: "who's that Pokemon?" -- the sprite's own shape as one
        // flat ink colour (CodexUi.SilhouetteMaterial), no interior detail.
        CodexUi.PaintArt(art, !found);
        maskComp.enabled = e.round;
        mask.enabled = e.round;
    }

    // Developer mode reveals (or hides again) every entry; an open panel
    // redraws in place, keeping the tab and any open detail.
    static void OnDeveloperModeChanged()
    {
        if (instance != null) instance.Refresh();
    }

    public void Refresh()
    {
        if (phase == Phase.Hidden) return;
        RefreshCounter();
        if (achievementsOpen) { ach.Show(true); PaintNewDots(); return; }   // the other tabs' dots stay current
        if (musicOpen) { music.Paint(); PaintNewDots(); return; }
        if (combosOpen) { if (dronesOpen) drones.Paint(); else combos.Paint(); PaintNewDots(); return; }
        var open = inDetail ? detailEntry : null;
        int tab = detailTab;
        Populate(category, true);
        if (open != null)
        {
            ShowDetail(open);
            if (subTabsShown && tab == DetailTabBackdrops) SelectDetailTab(tab);
            swapAt = -100f;
        }
        ApplyFrame(Time.unscaledTime);
    }

    void RefreshCounter()
    {
        if (sequence != null && sequence.Active) { counter.text = "+" + Mathf.Max(0, sequenceShown - (dustFx != null ? dustFx.InFlightDust : 0)) + " STAR DUST"; return; }
        if (Time.unscaledTime < feedbackUntil && !musicOpen && !achievementsOpen && !combosOpen) { counter.text = feedbackText; return; }
        counter.text = musicOpen
            ? CodexMusic.UnlockedCount + " / " + CodexMusic.ListedCount + "  HEARD"
            : combosOpen && dronesOpen
            ? DroneClipCatalog.FoundCount(DroneWave2.On) + " / " + DroneClipCatalog.Current.Count + "  FOUND"
            : combosOpen
            ? FusionDiscoveryStore.DiscoveredCount + " / " + FusionDiscoveryStore.Total + "  FOUND"
            : achievementsOpen
            ? AchievementStore.UnlockedCount + " / " + AchievementCatalog.ActiveCount + "  UNLOCKED"
            : Codex.DiscoveredCount + " / " + Codex.Total + "  DISCOVERED";
    }

    // ---------------------------------------------------------------------
    // Animation
    // ---------------------------------------------------------------------

    // Leaving the app or the scene mid-sequence: everything still waiting is credited and saved first.
    void OnApplicationPause(bool paused) { if (paused) FinishSequence(); }
    void OnDisable() { FinishSequence(); }
    void OnDestroy() { CodexShipColours.ReleaseAll(); }

    void Update()
    {
        if (ScreenInfo.Width != lastW || ScreenInfo.Height != lastH || ScreenInfo.SafeArea != lastSafe) Fit();
        TickSequence(Time.unscaledDeltaTime);
        TickDust(Time.unscaledDeltaTime);
        if (feedbackUntil > 0f && Time.unscaledTime >= feedbackUntil) { feedbackUntil = 0f; RefreshCounter(); }
        UpdateJump(Time.unscaledTime);
        ApplyFrame(Time.unscaledTime);
        UpdatePulse();
        if (achievementsOpen) ach.Tick(Time.unscaledTime);
        if (musicOpen) music.Tick();
        if (combosOpen && !dronesOpen) combos.Tick();
        if (phase != Phase.Hidden) TickAnimations(Time.unscaledDeltaTime);
    }

    // ---------------------------------------------------------------------
    // Art animation
    // ---------------------------------------------------------------------

    // Advances the art by dt seconds (unscaled; timeScale never enters it):
    // the cards inside the list's viewport while the grid shows, and the
    // detail art while the detail view shows. Everything else holds its
    // drawing and is marked not ticking. Arithmetic only, no allocation.
    public void TickAnimations(float dt)
    {
        bool gridShown = phase != Phase.Hidden && gridGroup.alpha > .001f;
        float top = content.anchoredPosition.y;
        float bottom = top + viewport.rect.height;
        for (int i = 0; i < cards.Length; i++)
        {
            var a = cards[i].anim;
            bool on = gridShown && i < shownCount && CardInView(i, top, bottom);
            a.Ticking = on && a.Animates;
            if (a.Ticking) a.Advance(dt);
        }
        detailAnim.Ticking = phase != Phase.Hidden && detailEntry != null && detailGroup.alpha > .001f &&
                             (detailAnim.Animates || detailAnim.Dying);
        if (detailAnim.Ticking) detailAnim.Advance(dt);
    }

    // Is any part of card i inside the viewport (content-space y, from the top)?
    public bool CardOnScreen(int i)
    {
        float top = content.anchoredPosition.y;
        return i >= 0 && i < shownCount && CardInView(i, top, top + viewport.rect.height);
    }

    bool CardInView(int i, float top, float bottom)
    {
        var rt = cards[i].rt;
        float centre = -rt.anchoredPosition.y;
        float half = rt.sizeDelta.y * .5f;
        return centre + half > top && centre - half < bottom;
    }

    void StopAnimations()
    {
        for (int i = 0; i < cards.Length; i++) cards[i].anim.Ticking = false;
        detailAnim.Ticking = false;
    }

    // Jump every running transition to its end (tests, and a tap mid-intro
    // never has to wait).
    public void SkipAnimations()
    {
        phaseAt = -100f;
        swapAt = tabAt = -100f;
        if (jumping) { jumpAt = -100f; UpdateJump(Time.unscaledTime); }
        if (achievementsOpen) ach.SkipAnimations();
        ApplyFrame(Time.unscaledTime);
    }

    void ApplyFrame(float now)
    {
        float open;
        if (phase == Phase.Opening)
        {
            float p = Mathf.Clamp01((now - phaseAt) / OpenDuration);
            open = p;
            if (p >= 1f) phase = Phase.Open;
        }
        else if (phase == Phase.Closing)
        {
            float p = Mathf.Clamp01((now - phaseAt) / CloseDuration);
            open = 1f - p;
            if (p >= 1f)
            {
                phase = Phase.Hidden;
                CodexMusicPlayer.Stop();
                CodexTheme.Close();
                HideWorldBackdrops();   // the thumbnails go with the panel
                StopAnimations();
                CodexShipColours.ReleaseAll();   // the ships' colour strips live for one codex session
                BackNavigator.Unregister(this);
                gameObject.SetActive(false);
                var handler = Closed;
                if (handler != null) handler();
                return;
            }
        }
        else open = phase == Phase.Open ? 1f : 0f;

        CodexUi.SetAlpha(scrim, CodexPalette.Scrim.a * CodexUi.EaseOutCubic(open));
        panelGroup.alpha = CodexUi.EaseOutCubic(open * 1.4f);
        float s = phase == Phase.Closing
            ? Mathf.Lerp(.94f, 1f, open)
            : Mathf.LerpUnclamped(.9f, 1f, CodexUi.EaseOutBack(open));
        panel.localScale = new Vector3(s, s, 1f);
        panelGroup.interactable = phase == Phase.Open || phase == Phase.Opening;
        panelGroup.blocksRaycasts = phase != Phase.Hidden;
        if (backButton != null)
        {
            backButton.Group.alpha = panelGroup.alpha;
            backButton.Group.interactable = panelGroup.interactable;
            backButton.Group.blocksRaycasts = panelGroup.blocksRaycasts;
        }

        // Grid <-> detail cross-slide.
        float swap = CodexUi.EaseOutCubic((now - swapAt) / SwapDuration);
        float d = inDetail ? swap : 1f - swap;   // 1 = detail fully shown
        detailGroup.alpha = d;
        detailGroup.interactable = inDetail;
        detailGroup.blocksRaycasts = inDetail;
        detail.anchoredPosition = layout.detail.center + new Vector2((1f - d) * 48f, 0f);

        float tab = CodexUi.EaseOutCubic((now - tabAt) / TabFadeDuration);
        gridGroup.alpha = OtherViewOpen ? 0f : (1f - d) * tab;
        gridGroup.interactable = !inDetail && !OtherViewOpen;
        gridGroup.blocksRaycasts = !inDetail && !OtherViewOpen;
        if (achievementsOpen) ach.SetFade(tab);
        if (musicOpen) music.SetFade(tab);
        if (combosOpen) combos.SetFade(tab);
        if (dronesOpen) drones.SetFade(tab);
        grid.anchoredPosition = gridRect.center + new Vector2(-d * 48f, (1f - tab) * -18f);
        chipsGroup.alpha = OtherViewOpen ? 0f : (1f - d) * tab;
        chipsGroup.interactable = !inDetail && !OtherViewOpen;
        chipsGroup.blocksRaycasts = !inDetail && !OtherViewOpen;
        // The detail view takes over the tab row's space too.
        tabsGroup.alpha = 1f - d;
        tabsGroup.interactable = !inDetail;
        tabsGroup.blocksRaycasts = !inDetail;

    }
}

// Forwards a tap on the detail art box to the panel (triple tap = death).
public class CodexArtTap : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
{
    public CodexPanel panel;
    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) { if (panel != null) panel.TapDetailArt(); }
}
