using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AtlasLogTest: the panel's pure layout across screens, the home button and panel, every entry's detail, and the
// world sections.
public static partial class AtlasLogTest
{
    // ---- Pure layout across screens ----

    static readonly (string name, Rect safe)[] Screens =
    {
        ("minimum 800x1280", new Rect(-400f, -640f, 800f, 1280f)),
        ("16:9 phone 1080x1920", new Rect(-400f, -711f, 800f, 1422f)),
        ("tall phone 1080x2340", new Rect(-400f, -866f, 800f, 1733f)),
        ("9:22 phone 1080x2640", new Rect(-400f, -978f, 800f, 1956f)),
        ("9:24 phone 1080x2880", new Rect(-400f, -1067f, 800f, 2133f)),
        ("Z Fold cover 968x2376", new Rect(-400f, -982f, 800f, 1964f)),
        ("notch + home bar", new Rect(-400f, -835f, 800f, 1640f)),
        ("iPad 1536x2048", new Rect(-480f, -640f, 960f, 1280f)),
        ("landscape Mac 1600x900", new Rect(-1138f, -640f, 2276f, 1280f)),
        ("off-centre safe area", new Rect(-380f, -700f, 760f, 1500f)),
        ("extra-tall 9:22 1080x2640", new Rect(-400f, -978f, 800f, 1956f)),
        ("extra-tall 9:24 1080x2880", new Rect(-400f, -1067f, 800f, 2133f)),
        ("Z Flip7 cover 948x1048", new Rect(-474f, -524f, 948f, 1008f)),
        ("Z Fold inner 1812x2176", new Rect(-533f, -640f, 1066f, 1230f)),
    };

    static void CheckLayoutMath()
    {
        foreach (var (name, safe) in Screens)
        {
            var l = AtlasLogPanel.ComputeLayout(safe);
            var visual = Inset(l.panel, -AtlasLogPanel.GlowMargin);
            Check(name + ": panel and glow fit the safe area", Contains(safe, visual));
            Check(name + ": panel is a usable size", l.panel.width >= 680f && l.panel.height >= (l.wide ? 900f : 1100f));

            var local = new Rect(-l.panel.width * .5f, -l.panel.height * .5f, l.panel.width, l.panel.height);
            Check(name + ": the rail layout is for near-square screens only", l.wide == (safe.width / safe.height >= AtlasLogPanel.WideAspect));
            if (l.wide) { CheckWideLayout(name, safe, l, local); continue; }
            var rows = new[] { ("header", l.header), ("divider", l.divider), ("tabs", l.tabs), ("grid", l.body) };
            foreach (var (rn, r) in rows)
                Check(name + ": " + rn + " inside the panel", Contains(local, r));
            for (int i = 0; i < rows.Length; i++)
                for (int j = i + 1; j < rows.Length; j++)
                    Check(name + ": " + rows[i].Item1 + " clear of " + rows[j].Item1, !rows[i].Item2.Overlaps(rows[j].Item2));
            Check(name + ": detail inside the panel", Contains(local, l.detail));
            Check(name + ": detail clear of the header", !l.detail.Overlaps(l.header));

            float gridW = l.body.width - 2f * AtlasLogPanel.GridInset;
            Check(name + ": >= 2 columns (" + l.columns + ")", l.columns >= 2);
            Check(name + ": cards fill the grid width",
                  Mathf.Abs(l.columns * l.cardWidth + (l.columns - 1) * AtlasLogPanel.Gap - gridW) < .5f);
            Check(name + ": cards are tappable (>= 150 wide)", l.cardWidth >= 150f && l.cardHeight >= 150f);
            Check(name + ": at least two rows of cards visible", l.body.height >= 2f * l.cardHeight);
            Check(name + ": tabs are >= 90 wide", l.tabWidth >= 90f);
            // two rows of three; each tab's touch target (its art plus half of
            // every gap around it) is 96 units square or more: 48 dp / 44 pt
            // at UiScale's 0.5 dp-per-unit floor
            bool tabsOk = true;
            for (int i = 0; i < AtlasLogPanel.Tabs.Length; i++)
            {
                Rect t = AtlasLogPanel.TabRect(l, i);
                float hitW = t.width + AtlasLogPanel.TabGap, hitH = t.height + AtlasLogPanel.TabRowGap;
                tabsOk &= Contains(l.tabs, t) && hitW >= 96f && hitH >= 96f;
                for (int j = 0; j < i; j++) tabsOk &= !AtlasLogPanel.TabRect(l, j).Overlaps(t);
            }
            Check(name + ": six tabs in two rows, each a >= 96-unit touch target, inside the tab band", tabsOk);

            // Sectioned tabs: jump chips over the scrolling list, both in the body.
            Check(name + ": COLLECT ALL bar sits under the tabs, above the chips and list, inside the body",
                  Contains(l.body, l.collectBar) && l.collectBar.yMax <= l.tabs.yMin && !l.collectBar.Overlaps(l.chips) && !l.collectBar.Overlaps(l.list) &&
                  l.collectBar.height >= 72f);
            Check(name + ": chip row and list sit in the body", Contains(l.body, l.chips) && Contains(l.body, l.list));
            Check(name + ": chip row clear of the list and the tabs", !l.chips.Overlaps(l.list) && !l.chips.Overlaps(l.tabs));
            // the chips the panel really shows: every world + BOSSES (MaxSections is the allocation cap, 8)
            int shownSections = WorldManager.LiveWorldCount + 1;
            Check(name + ": chips are >= 80 wide (" + shownSections + " sections)",
                  shownSections <= AtlasLogPanel.MaxSections &&
                  (l.chips.width - AtlasLogPanel.ChipGapFor(shownSections) * (shownSections - 1)) / shownSections >= 80f);
            Check(name + ": chips meet a 48-unit tap height", l.chips.height >= 48f);
            Check(name + ": a section header and two card rows fit the list",
                  l.list.height >= AtlasLogPanel.SectionHeaderHeight + AtlasLogPanel.SectionHeaderGap + 2f * l.cardHeight);
        }
    }

    // Near-square screens (Z Flip7 cover, a foldable's inner screen): the tabs stand in a rail on the left, the body fills
    // the pane to its right, header / divider on top (BACK is the shared top-left BackButton, above the panel). Everything inside the panel, clear of everything
    // else, finger-sized, and the extra width bought more columns and a taller list than the stacked layout leaves.
    static void CheckWideLayout(string name, Rect safe, AtlasLogPanel.Layout l, Rect local)
    {
        Check(name + ": wide panel stays inside the safe area and its cap", Contains(safe, l.panel) && l.panel.width <= AtlasLogPanel.WideMaxWidth + .5f);
        var rows = new[] { ("header", l.header), ("divider", l.divider), ("rail", l.tabs), ("pane", l.body) };
        foreach (var (rn, r) in rows) Check(name + ": " + rn + " inside the panel", Contains(local, r));
        for (int i = 0; i < rows.Length; i++)
            for (int j = i + 1; j < rows.Length; j++)
                Check(name + ": " + rows[i].Item1 + " clear of " + rows[j].Item1, !rows[i].Item2.Overlaps(rows[j].Item2));
        Check(name + ": the rail is left of the pane, side by side", l.tabs.xMax <= l.body.xMin && Mathf.Abs(l.tabs.yMax - l.body.yMax) < .5f);
        Check(name + ": detail inside the panel, clear of the header, wider than the pane",
              Contains(local, l.detail) && !l.detail.Overlaps(l.header) && l.detail.width > l.body.width);
        bool tabsOk = true;
        for (int i = 0; i < AtlasLogPanel.TabCount; i++)
        {
            Rect t = AtlasLogPanel.TabRect(l, i);
            tabsOk &= Contains(l.tabs, t) && t.width + AtlasLogPanel.TabGap >= 96f && t.height + AtlasLogPanel.TabRowGap >= 96f && t.width >= 90f;
            for (int j = 0; j < i; j++) tabsOk &= !AtlasLogPanel.TabRect(l, j).Overlaps(t);
        }
        Check(name + ": all nine tabs in the rail, each a >= 96-unit touch target, none overlapping", tabsOk);
        float gridW = l.body.width - 2f * AtlasLogPanel.GridInset;
        Check(name + ": >= 3 columns of >= 150-wide cards filling the pane (" + l.columns + ")",
              l.columns >= 3 && l.cardWidth >= 150f && Mathf.Abs(l.columns * l.cardWidth + (l.columns - 1) * AtlasLogPanel.Gap - gridW) < .5f);
        Check(name + ": the pane is taller than the stacked layout's body (>= 3 card rows under the COLLECT bar)",
              l.catBody.height >= 3f * l.cardHeight);
        Check(name + ": COLLECT ALL bar, chips and list sit in the pane, in order",
              Contains(l.body, l.collectBar) && Contains(l.body, l.chips) && Contains(l.body, l.list) &&
              l.collectBar.yMin >= l.chips.yMax && l.chips.yMin >= l.list.yMax && l.collectBar.height >= 72f &&
              l.chips.height >= AtlasLogPanel.WideChipRows * AtlasLogPanel.ChipsHeight);
        Check(name + ": a section header and two card rows fit the list",
              l.list.height >= AtlasLogPanel.SectionHeaderHeight + AtlasLogPanel.SectionHeaderGap + 2f * l.cardHeight);
    }

    // ---- The home-screen entry point and the real panel ----

    static void CheckHomeAndPanel()
    {
        // The atlas log lives on the home page; credits must not carry a second entry point.
        EditorSceneManager.OpenScene("Assets/Scenes/creditsS7.unity", OpenSceneMode.Single);
        Check("creditsS7 has no ATLAS LOG button",
              UnityEngine.Object.FindFirstObjectByType<AtlasLogHomeButton>() == null && SceneUtil.FindAny("AtlasLogButton") == null);

        PlayerPrefs.SetString(AtlasLog.PrefsKey, "enemy_space_fighter_1,atom_stardust,hazard_mine");
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        AtlasLog.Reload();

        EditorSceneManager.OpenScene("Assets/Scenes/startS4.unity", OpenSceneMode.Single);
        var entry = UnityEngine.Object.FindFirstObjectByType<AtlasLogHomeButton>();
        Check("startS4 has the ATLAS LOG button", entry != null);
        if (entry == null) return;
        var uiPanel = entry.transform.parent;
        Check("ATLAS LOG is a row of the home menu (UIPanel)", uiPanel != null && uiPanel.name == "UIPanel");
        Check("ATLAS LOG sits right under Credits",
              uiPanel.Find("LeaderboardButton") != null &&
              entry.transform.GetSiblingIndex() == uiPanel.Find("LeaderboardButton").GetSiblingIndex() + 1);

        // The title logo must not move, resize or recolour.
        var logo = SceneUtil.FindAny("menuTitle");
        var logoSr = logo != null ? logo.GetComponent<SpriteRenderer>() : null;
        Vector3 logoPos = logo != null ? logo.transform.position : Vector3.zero;
        Vector3 logoScale = logo != null ? logo.transform.localScale : Vector3.zero;
        Color logoColor = logoSr != null ? logoSr.color : Color.clear;
        Sprite logoSprite = logoSr != null ? logoSr.sprite : null;

        var menu = UnityEngine.Object.FindFirstObjectByType<startMenu>();
        menu.LayoutHome();
        var uiRect = (RectTransform)uiPanel;
        float top = uiRect.anchoredPosition.y + uiRect.sizeDelta.y * .5f;
        float h = ((RectTransform)SceneUtil.FindAny("MainMenuCanvas").transform).rect.height;
        float oldTop = -h * .08f + Mathf.Min(330f, h * .5f) * .5f;   // 330 units on any canvas of 660+ (startMenu.LayoutHome)
        Check("home menu keeps its top edge under the logo (" + top + " vs " + oldTop + ")",
              Mathf.Abs(top - oldTop) < .5f);
        var quit = (RectTransform)SceneUtil.FindAny("QuitButton").transform;
        Check("the 6-row menu (Shop row included) stays clear of Quit",
              uiRect.anchoredPosition.y - uiRect.sizeDelta.y * .5f > quit.anchoredPosition.y + quit.sizeDelta.y * .5f - h * .5f);

        entry.Build();
        entry.Build();   // idempotent
        Check("ATLAS LOG button is built once", entry.GetComponentsInChildren<Button>(true).Length == 1);
        Check("button reads Atlas Log, like its neighbours", entry.Label != null && entry.Label.text == "Atlas Log");
        var creditsText = uiPanel.Find("LeaderboardButton").GetComponentInChildren<Text>(true);
        Check("label matches the home buttons' font and colour",
              entry.Label.font == creditsText.font && entry.Label.color == creditsText.color);
        Check("counter shows discovered/total ('" + entry.Counter.text + "')",
              Regex.IsMatch(entry.Counter.text, @"^\d+/\d+ DISCOVERED$") &&
              entry.Counter.text == AtlasLog.DiscoveredCount + "/" + AtlasLog.Total + " DISCOVERED");

        Check("the logo did not move", logo != null && logo.transform.position == logoPos && logo.transform.localScale == logoScale);
        Check("the logo kept its art and colour", logoSr != null && logoSr.sprite == logoSprite && logoSr.color == logoColor);

        entry.Button.onClick.Invoke();
        var panel = AtlasLogPanel.Current;
        Check("pressing ATLAS LOG opens the panel", panel != null && panel.IsOpen && panel.gameObject.activeSelf);
        if (panel == null) return;
        panel.SkipAnimations();
        Check("panel is fully shown after its intro", panel.IsOpen && panel.Panel.GetComponent<CanvasGroup>().alpha > .99f);
        Check("the open atlas log owns Back (top BackNavigator layer), not home's quit", BackNavigator.Top == (object)panel);
        Check("panel uses the cel frame",
              panel.Panel.Find("Frame").GetComponent<Image>().sprite != null &&
              panel.Panel.Find("Frame").GetComponent<Image>().sprite.name == "cx_panel");
        Check("panel opens on ACHIEVEMENTS (the first tab)", panel.AchievementsOpen && AtlasLogPanel.AchievementsTab == 0);
        Check("LOG is the last tab", AtlasLogPanel.LogTab == AtlasLogPanel.TabCount - 1 && panel.TabLabel(AtlasLogPanel.LogTab).text == "LOG" && panel.TabLabel(0).text == "ACHIEVEMENTS");
        panel.ShowCategory(AtlasLogCategory.Log);
        Check("the LOG tab shows the Pilot's Log", panel.Category == AtlasLogCategory.Log && panel.VisibleCards == 3);
        Check("panel counter matches", panel.Counter.text.StartsWith(AtlasLog.DiscoveredCount + " / " + AtlasLog.Total));

        // Locked vs discovered cards.
        panel.ShowCategory(AtlasLogCategory.Enemies);
        panel.SkipAnimations();
        int lockedSeen = 0, foundSeen = 0;
        for (int i = 0; i < panel.VisibleCards; i++)
        {
            var e = panel.CardEntry(i);
            bool found = AtlasLog.IsDiscovered(e);
            if (found)
            {
                foundSeen++;
                Check("discovered card " + e.id + " shows its name", panel.CardName(i).text == e.name);
                Check("discovered card " + e.id + " shows full-colour art", panel.CardArt(i).color == Color.white);
            }
            else
            {
                lockedSeen++;
                Check("locked card " + e.id + " shows ???", panel.CardName(i).text == "???");
                Check("locked card " + e.id + " is a dark silhouette",
                      panel.CardArt(i).sprite != null && panel.CardArt(i).color.r < .1f && panel.CardArt(i).color.g < .1f);
            }
        }
        Check("enemies tab mixes locked and discovered", lockedSeen > 0 && foundSeen > 0);

        // Developer mode on with the panel open: it redraws with everything revealed.
        string realSeen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        DeveloperUnlocks.SetEnabled(true);
        bool allNamed = true;
        for (int i = 0; i < panel.VisibleCards; i++)
            allNamed &= panel.CardName(i).text == panel.CardEntry(i).name && panel.CardArt(i).color == Color.white;
        Check("dev mode: the open panel refreshes to show every entry", allNamed);
        Check("dev mode: panel counter reads N/N", panel.Counter.text.StartsWith(AtlasLog.Total + " / " + AtlasLog.Total));
        entry.Refresh();
        Check("dev mode: home counter reads N/N", entry.Counter.text == AtlasLog.Total + "/" + AtlasLog.Total + " DISCOVERED");
        DeveloperUnlocks.SetEnabled(false);
        int relocked = 0;
        for (int i = 0; i < panel.VisibleCards; i++) if (panel.CardName(i).text == "???") relocked++;
        Check("dev mode off: the open panel returns to the real discoveries", relocked == lockedSeen);
        Check("dev mode round trip leaves codexSeen untouched", PlayerPrefs.GetString(AtlasLog.PrefsKey) == realSeen);

        // Detail view, locked: no name, no lore.
        int lockedIndex = -1;
        for (int i = 0; i < panel.VisibleCards; i++) if (!AtlasLog.IsDiscovered(panel.CardEntry(i))) { lockedIndex = i; break; }
        panel.CardButton(lockedIndex).onClick.Invoke();
        panel.SkipAnimations();
        var lockedEntry = panel.DetailEntry;
        Check("tapping a card opens its detail", panel.InDetail && lockedEntry == panel.CardEntry(lockedIndex));
        Check("locked detail hides the name", panel.DetailName.text == "???");
        Check("locked detail hides the lore", !panel.DetailLore.text.Contains(lockedEntry.lore) &&
                                              !panel.DetailLore.text.Contains(lockedEntry.name));
        Check("locked detail art is a silhouette", panel.DetailArt.color.r < .1f);
        panel.Back();
        panel.SkipAnimations();
        Check("BACK from detail returns to the grid", !panel.InDetail && panel.IsOpen);

        // Detail view, discovered.
        panel.ShowDetail(AtlasLog.Find("enemy_space_fighter_1"));
        panel.SkipAnimations();
        Check("discovered detail shows the name", panel.DetailName.text == "Needle");
        Check("discovered detail shows the lore", panel.DetailLore.text == AtlasLog.Find("enemy_space_fighter_1").lore);
        panel.ShowGrid();
        CheckTapDeath(panel);
        CheckPointerTapDeath(panel);
        CheckPointerTapDeathEliteBoss(panel);

        // Layout of the real panel across screens: everything inside, text fits.
        foreach (var (name, safe) in Screens)
        {
            panel.ApplyLayout(safe);
            foreach (var c in AtlasLogPanel.Tabs)
            {
                panel.ShowCategory(c);
                panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                var l = panel.CurrentLayout;
                bool inside = true, names = true;
                for (int i = 0; i < panel.VisibleCards; i++)
                {
                    var r = PanelSpace(panel.Panel, panel.CardRect(i));
                    // Cards scroll vertically; horizontally they must sit in the grid.
                    inside &= r.xMin >= l.body.xMin - .5f && r.xMax <= l.body.xMax + .5f;
                    names &= FitsAt(panel.CardName(i), 11);
                }
                Check(name + " / " + c + ": cards sit inside the grid", inside);
                Check(name + " / " + c + ": card names fit", names);
                if (!AtlasLogPanel.IsSectioned(c)) continue;

                bool headers = true, headerText = true, chipsOk = true;
                var list = l.list;
                for (int s = 0; s < panel.SectionCount; s++)
                {
                    var r = PanelSpace(panel.Panel, panel.SectionHeaderRect(s));
                    headers &= r.xMin >= list.xMin - .5f && r.xMax <= list.xMax + .5f;
                    headerText &= FitsAt(panel.SectionLabel(s), 18) && FitsAt(panel.SectionCounter(s), 22);
                    var chip = PanelSpace(panel.Panel, panel.ChipRect(s));
                    chipsOk &= Contains(Inset(l.chips, -.5f), chip) && FitsAt(panel.ChipLabel(s), 13);
                }
                Check(name + " / " + c + ": section headers sit inside the list", headers);
                Check(name + " / " + c + ": section header label and counter fit", headerText);
                Check(name + " / " + c + ": jump chips fit their row and labels fit at >= 13px", chipsOk);
                var cards = PanelSpace(panel.Panel, panel.CardRect(0));
                Check(name + " / " + c + ": list clear of the chips", !Inset(cards, .5f).Overlaps(l.chips) &&
                      PanelSpace(panel.Panel, panel.Viewport).yMax <= l.chips.yMin + .5f);
                panel.SetScrollY(panel.SectionTop(1) + 1f);
                var pinned = PanelSpace(panel.Panel, panel.StickyRect);
                var view = PanelSpace(panel.Panel, panel.Viewport);
                Check(name + " / " + c + ": pinned header sits at the top of the list",
                      panel.StickySection == 1 && Mathf.Abs(pinned.yMax - view.yMax) < .5f &&
                      pinned.xMin >= view.xMin - .5f && pinned.xMax <= view.xMax + .5f);
                panel.SetScrollY(0f);
            }
            panel.ShowTab(AtlasLogPanel.MusicTab);
            panel.SkipAnimations();
            Canvas.ForceUpdateCanvases();
            {
                var m = panel.Music;
                bool padded = true;
                for (int i = 0; i < m.VisibleRows; i++)
                {
                    var rt = m.RowRect(i);
                    var t = m.RowTitle(i).rectTransform;
                    var sub = m.RowSub(i).rectTransform;
                    float hw = rt.sizeDelta.x * .5f, hh = rt.sizeDelta.y * .5f;
                    padded &= t.anchoredPosition.x - t.sizeDelta.x * .5f >= -hw + AtlasLogMusicView.InsetX - .01f
                           && t.anchoredPosition.y + t.sizeDelta.y * .5f <= hh - AtlasLogMusicView.InsetY + .01f
                           && sub.anchoredPosition.y - sub.sizeDelta.y * .5f >= -hh + AtlasLogMusicView.InsetY - .01f
                           && rt.sizeDelta.y >= 96f;
                }
                Check(name + ": music rows keep their text clear of the card border", padded);
            }
            for (int i = 0; i < AtlasLogPanel.Tabs.Length; i++)
                Check(name + ": tab " + panel.TabLabel(i).text + " fits at >= 13px", FitsAt(panel.TabLabel(i), 13));

            // The wordiest entry's lore must fit its card at a readable size.
            AtlasLogEntry wordiest = null;
            foreach (var e in AtlasLog.Entries)
                if (AtlasLog.IsDiscovered(e) && (wordiest == null || e.lore.Length > wordiest.lore.Length)) wordiest = e;
            panel.ShowDetail(wordiest);
            panel.SkipAnimations();
            Canvas.ForceUpdateCanvases();
            Check(name + ": longest lore (" + wordiest.id + ") fits at >= 18px", FitsAt(panel.DetailLore, 18));
            Check(name + ": detail name fits", FitsAt(panel.DetailName, 24));
            var lore = PanelSpace(panel.Panel, (RectTransform)panel.DetailLore.transform.parent);
            Check(name + ": lore card inside the detail area", Contains(Inset(panel.CurrentLayout.detail, -.5f), lore));
            var artFrame = PanelSpace(panel.Panel, (RectTransform)panel.DetailArt.transform.parent.parent);
            Check(name + ": detail art clear of the lore card", !artFrame.Overlaps(lore));
            panel.ShowGrid();
            panel.SkipAnimations();
        }

        CheckSections(panel, entry);
        CheckPanelAnimation(panel);
        CheckEveryEntry(panel);

        panel.Close();
        panel.SkipAnimations();
        Check("closing hides the panel", !panel.IsOpen && !panel.gameObject.activeSelf);
        bool anyTicking = panel.DetailAnimator.Ticking;
        for (int i = 0; i < panel.VisibleCards; i++) anyTicking |= panel.CardAnimator(i).Ticking;
        Check("closing pauses every animation (panel inactive, nothing ticking)", !anyTicking && !panel.isActiveAndEnabled);
        Check("closing hands Back back to the home screen", !BackNavigator.IsRegistered(panel));

        // Reopening reuses the same panel.
        entry.OpenAtlasLog();
        Check("reopening reuses the panel", AtlasLogPanel.Current == panel && panel.IsOpen);
        panel.Close();
        panel.SkipAnimations();

        // The toast builds and shows a name without any raycast targets.
        var toast = AtlasLogToast.Build();
        toast.Enqueue(AtlasLog.Find("enemy_space_fighter_1"));
        Check("toast shows the entry name", toast.Showing && toast.ShowingName == "Needle");
        bool blocks = toast.GetComponent<GraphicRaycaster>() != null;
        foreach (var g in toast.GetComponentsInChildren<Graphic>(true)) blocks |= g.raycastTarget;
        Check("toast can never block a touch", !blocks);
        UnityEngine.Object.DestroyImmediate(toast.gameObject);
    }

    // ---- Every entry in the real panel: locked, unlocked, scrolled to ----

    static void CheckEveryEntry(AtlasLogPanel panel)
    {
        bool render = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        string realSeen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        panel.ApplyLayout(Screens[1].safe);
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
        AtlasLog.Reload();
        panel.Refresh();

        // Locked: every card that isn't discovered on a fresh profile opens
        // to a solid silhouette with no name, lore or subtitle.
        int lockedChecked = 0;
        foreach (var tab in AtlasLogPanel.Tabs)
        {
            if (tab == AtlasLogCategory.Log) continue;
            panel.ShowCategory(tab);
            panel.SkipAnimations();
            for (int i = 0; i < panel.VisibleCards; i++)
            {
                var e = panel.CardEntry(i);
                if (AtlasLog.IsDiscovered(e)) continue;
                if (!TestHarness.FullLane && i % 2 != 0) continue;   // gate lane: every other card of each tab
                lockedChecked++;
                bool card = panel.CardName(i).text == AtlasLog.LockedName && AtlasLogUi.IsSilhouette(panel.CardArt(i)) && panel.CardArt(i).sprite != null;
                panel.ShowDetail(e);
                panel.SkipAnimations();
                bool ok = card && panel.DetailName.text == AtlasLog.LockedName && panel.DetailLore.text == AtlasLogPanel.LockedHint &&
                          !panel.DetailSubtitle.gameObject.activeSelf && panel.DetailArt.sprite != null &&
                          AtlasLogUi.IsSilhouette(panel.DetailArt);
                string why = "";
                if (render)
                {
                    var r = RenderArt(panel, new Graphic[] { panel.DetailArt, panel.DetailAnimator.Overlay });
                    ok &= Flat(r, out why);
                }
                Check(e.id + ": locked card and detail are a solid silhouette, nothing revealed " + why, ok);
                panel.ShowGrid();
                panel.SkipAnimations();
            }
        }
        Check("checked the locked view of every undiscovered entry (" + lockedChecked + ")", lockedChecked >= (TestHarness.FullLane ? AtlasLog.Total - 10 : (AtlasLog.Total - 10) / 2 - AtlasLogPanel.Tabs.Length));

        // Unlocked (developer mode reveals every entry, the bosses too): full
        // name, lore, subtitle and colour art, and its animation plays.
        DeveloperUnlocks.SetEnabled(true);
        int unlockedChecked = 0;
        foreach (var tab in AtlasLogPanel.Tabs)
        {
            panel.ShowCategory(tab);
            panel.SkipAnimations();
            for (int i = 0; i < panel.VisibleCards; i++)
            {
                var e = panel.CardEntry(i);
                if (!TestHarness.FullLane && i % 2 != 0) continue;   // gate lane: every other card of each tab
                unlockedChecked++;
                panel.ShowDetail(e);
                panel.SkipAnimations();
                string sub = e.Subtitle;
                var d = panel.DetailAnimator;
                bool ok = panel.CardName(i).text == e.name && panel.DetailName.text == e.name &&
                          panel.DetailLore.text == (e.id == KillCamArchive.AtlasLogId ? KillCamArchive.Describe() : e.lore) &&
                          panel.DetailSubtitle.gameObject.activeSelf == (sub != null) && (sub == null || panel.DetailSubtitle.text == sub) &&
                          panel.DetailArt.sprite != null && !AtlasLogUi.IsSilhouette(panel.DetailArt) &&
                          d.Animation == AtlasLogAnimations.For(e);
                if (d.Animation != null && d.Animation.Animates)
                {
                    float clock = d.Clock;
                    Tick(panel, 2f);
                    ok &= d.FrameChanges > 0 || d.Clock > clock + 1.9f;
                }
                string why = "";
                if (render)
                {
                    var r = RenderArt(panel, new Graphic[] { panel.DetailArt, d.Overlay });
                    string flat;
                    // not the silhouette: the art's own colours over its whole shape
                    ok &= r.rendered && r.covered >= 200 && !Flat(r, out flat);
                    why = "(" + r.colours + " opaque colours, " + r.covered + " px)";
                }
                Check(e.id + ": unlocked detail shows name, lore, subtitle and animated full-colour art " + why, ok);
                panel.ShowGrid();
                panel.SkipAnimations();
            }
        }
        Check("checked the unlocked view of every entry (" + unlockedChecked + "/" + AtlasLog.Entries.Length + ")",
              TestHarness.FullLane ? unlockedChecked == AtlasLog.Entries.Length : unlockedChecked >= AtlasLog.Entries.Length / 2 - AtlasLogPanel.Tabs.Length);

        // Every screen: each tab scrolls to its very last card (the full,
        // developer-mode count), and every lore fits at a readable size.
        int screenNo = 0;
        foreach (var (name, safe) in Screens)
        {
            if (!TestHarness.FullLane && screenNo++ % 3 != 1) continue;   // gate lane: two of the six screen shapes
            panel.ApplyLayout(safe);
            foreach (var tab in AtlasLogPanel.Tabs)
            {
                panel.ShowCategory(tab);
                panel.SkipAnimations();
                panel.SetScrollY(panel.MaxScroll);
                Canvas.ForceUpdateCanvases();
                var view = PanelSpace(panel.Panel, panel.Viewport);
                var last = PanelSpace(panel.Panel, panel.CardRect(panel.VisibleCards - 1));
                Check(name + " / " + tab + ": scrolls to its last card (" + panel.VisibleCards + " cards)",
                      last.yMin >= view.yMin - .5f && last.yMax <= view.yMax + .5f && panel.CardOnScreen(panel.VisibleCards - 1));
                panel.SetScrollY(0f);
            }
            var tooLong = new List<string>();
            foreach (var e in AtlasLog.Entries)
            {
                panel.ShowDetail(e);
                Canvas.ForceUpdateCanvases();
                if (!FitsAt(panel.DetailLore, 18)) tooLong.Add(e.id);
                panel.ShowGrid();
            }
            panel.SkipAnimations();
            Check(name + ": every entry's lore fits at >= 18px" + (tooLong.Count > 0 ? " (not: " + string.Join(", ", tooLong) + ")" : ""),
                  tooLong.Count == 0);
        }

        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, realSeen);
        AtlasLog.Reload();
        panel.Refresh();
        panel.ApplyLayout(Screens[1].safe);
    }

    // ---- ENEMIES / HAZARDS: world sections, secret bosses, chips, pinned header ----

    static readonly string[] WorldLabels = { "SPACE", "FROST", "VERDANT", "EMBER", "TIDE", "STORM", "DESERT" };
    const string AllWorldLabels = "SPACE,FROST,VERDANT,EMBER,TIDE,STORM,DESERT";

    static void CheckSections(AtlasLogPanel panel, AtlasLogHomeButton home)
    {
        panel.ApplyLayout(Screens[1].safe);
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "enemy_space_fighter_1,enemy_frost_alien,hazard_mine,hazard_ember_mine");
        AtlasLog.Reload();
        panel.Refresh();
        panel.ShowCategory(AtlasLogCategory.Log);
        panel.ShowCategory(AtlasLogCategory.Enemies);
        panel.SkipAnimations();

        // Order and contents: one section per world, nothing secret.
        Check("ENEMIES is sectioned", panel.Sectioned);
        Check("no boss met: ENEMIES shows every world SPACE .. DESERT, then BOSSES (" + Labels(panel) + ")",
              Labels(panel) == AllWorldLabels + ",BOSSES");
        CheckWorldSections(panel, false);
        {
            var lockedBosses = panel.SectionCount == 8 ? panel.SectionAt(7) : null;
            bool allSeven = lockedBosses != null && lockedBosses.entries.Count == BossCatalog.LiveBosses.Length && BossCatalog.LiveBosses.Length == 7;
            for (int b = 0; allSeven && b < BossCatalog.LiveBosses.Length; b++)
            {
                int ci = panel.SectionStart(7) + b;
                allSeven &= lockedBosses.entries[b].id == BossCatalog.LiveBosses[b].id && panel.CardName(ci).text == AtlasLog.LockedName && panel.CardArt(ci).color.r < .1f;
            }
            Check("no boss met: all seven bosses are listed as locked ??? silhouettes", allSeven);
            Check("no boss met: BOSSES counter reads 0/7 ('" + (lockedBosses == null ? "" : panel.SectionCounter(7).text) + "')",
                  lockedBosses != null && panel.SectionCounter(7).text == "0/7");
        }
        Check("SPACE counter is found/total ('" + panel.SectionCounter(0).text + "')",
              panel.SectionCounter(0).text == "1/" + panel.SectionAt(0).entries.Count);
        Check("FROST counter counts its own discoveries", panel.SectionCounter(1).text == "1/" + panel.SectionAt(1).entries.Count);
        Check("headers use each world's enemy light",
              panel.SectionAt(0).color == EnemyPalette.WorldLight(0) && panel.SectionAt(3).color == EnemyPalette.WorldLight(3));
        bool locked = true;
        for (int i = panel.SectionStart(2); i < panel.SectionStart(2) + panel.SectionAt(2).entries.Count; i++)
            locked &= panel.CardName(i).text == AtlasLog.LockedName && panel.CardArt(i).color.r < .1f;
        Check("locked entries in a world section stay ??? silhouettes", locked);
        int fighters = 0, rosterCount = 0;
        bool elitesLast = true;
        var space = panel.SectionAt(0).entries;
        for (int i = 0; i < space.Count; i++)
        {
            var def = EnemyRoster.FindByAtlasLogId(space[i].id);
            // (the world's elite ships come after its roster enemies)
            if (def == null) { elitesLast &= EliteCatalog.FindByAtlasLogId(space[i].id) != null; continue; }
            elitesLast &= rosterCount == i;
            rosterCount++;
            if (def.role == EnemyRole.Fighter) { fighters++; if (def.tier != i + 1) fighters = -100; }
        }
        Check("a world section lists fighters by tier first, then chaser, alien and big, then its elite ships",
              fighters == 4 && rosterCount >= 7 && elitesLast && EnemyRoster.FindByAtlasLogId(space[4].id).role == EnemyRole.Chaser &&
              EnemyRoster.FindByAtlasLogId(space[5].id).role == EnemyRole.Alien &&
              EnemyRoster.FindByAtlasLogId(space[rosterCount - 1].id).role == EnemyRole.Big);
        Check("one jump chip per section (BOSSES included, always listed)", ActiveChips(panel) == 8 && panel.ChipLabel(6).text == "DESERT" && panel.ChipLabel(7).text == "BOSSES");

        // One boss met: the BOSSES section appears last with just that boss.
        var boss = BossCatalog.ForWorld(1);
        int totalBefore = AtlasLog.Total;
        int discBefore = AtlasLog.DiscoveredCount;
        PlayerPrefs.SetString(AtlasLog.PrefsKey, PlayerPrefs.GetString(AtlasLog.PrefsKey) + "," + boss.id);
        AtlasLog.Reload();
        panel.Refresh();
        panel.SkipAnimations();
        Check("one boss met: BOSSES is the last section (" + Labels(panel) + ")", Labels(panel) == AllWorldLabels + ",BOSSES");
        var bosses = panel.SectionCount == 8 ? panel.SectionAt(7) : null;
        int metIdx = System.Array.IndexOf(BossCatalog.LiveBosses, boss);
        Check("one boss met: all seven stay listed, only that one is named",
              bosses != null && bosses.entries.Count == 7 && panel.VisibleCards == panel.SectionStart(7) + 7 &&
              panel.CardName(panel.SectionStart(7) + metIdx).text == AtlasLog.Find(boss.id).name &&
              panel.CardName(panel.SectionStart(7) + (metIdx + 1) % 7).text == AtlasLog.LockedName);
        Check("one boss met: BOSSES counter reads 1/7 ('" + panel.SectionCounter(7).text + "')",
              panel.SectionCounter(7).text == "1/7");
        CheckWorldSections(panel, true);
        Check("one boss met: the atlas log total is unchanged, discovered grows by one", AtlasLog.Total == totalBefore && AtlasLog.DiscoveredCount == discBefore + 1);
        home.Refresh();
        Check("one boss met: home counter includes it", home.Counter.text == AtlasLog.DiscoveredCount + "/" + AtlasLog.Total + " DISCOVERED");
        Check("one boss met: a BOSSES jump chip", ActiveChips(panel) == 8 && panel.ChipLabel(7).text == "BOSSES");

        // Developer mode: all four bosses and the header, nothing written.
        string seen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        DeveloperUnlocks.SetEnabled(true);
        panel.SkipAnimations();
        // (dev mode discovers everything, so Tide's and Storm's sections are listed too: SPACE..DESERT, then BOSSES)
        int bi = WorldManager.LiveWorldCount;
        bool allBosses = panel.SectionCount == bi + 1 && panel.SectionAt(bi).entries.Count == BossCatalog.LiveBosses.Length;
        for (int b = 0; allBosses && b < BossCatalog.LiveBosses.Length; b++)
            allBosses &= panel.SectionAt(bi).entries[b].id == BossCatalog.LiveBosses[b].id &&
                         panel.CardName(panel.SectionStart(bi) + b).text == AtlasLog.Find(BossCatalog.LiveBosses[b].id).name;
        Check("dev mode: BOSSES shows all seven bosses, named, after Desert's section", allBosses && BossCatalog.LiveBosses.Length == 7 && panel.ChipLabel(bi - 1).text == "DESERT");
        Check("dev mode: BOSSES counter reads " + BossCatalog.LiveBosses.Length, panel.SectionCounter(bi).text == BossCatalog.LiveBosses.Length + "/" + BossCatalog.LiveBosses.Length);
        CheckWorldSections(panel, true);
        DeveloperUnlocks.SetEnabled(false);
        panel.SkipAnimations();
        Check("dev mode off: back to the one met boss, codexSeen untouched",
              panel.SectionCount == 8 && panel.SectionAt(7).entries.Count == 7 && panel.SectionCounter(7).text == "1/7" && PlayerPrefs.GetString(AtlasLog.PrefsKey) == seen);

        // Pinned header: follows the section at the top, pushed by the next.
        panel.SetScrollY(0f);
        Check("at the top nothing is pinned (the first header is in place)", panel.StickySection == -1);
        panel.SetScrollY(panel.SectionTop(2) + 40f);
        Check("inside VERDANT its header is pinned", panel.StickySection == 2 && panel.StickyLabel.text == "VERDANT" &&
              panel.StickyCounter.text == panel.SectionCounter(2).text);
        panel.SetScrollY(panel.SectionTop(2) - 20f);
        Check("the next header pushes the pinned one up",
              panel.StickySection == 1 && Mathf.Abs(panel.StickyRect.anchoredPosition.y - (AtlasLogPanel.SectionHeaderHeight - 20f)) < .5f);
        panel.SetScrollY(panel.SectionTop(1) + 100f);
        Check("well inside a section the pinned header sits flush", Mathf.Abs(panel.StickyRect.anchoredPosition.y) < .01f);

        // Scrolling allocates nothing.
        for (int k = 0; k < 50; k++) panel.SetScrollY(k * 40f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 400; k++) panel.SetScrollY((k % 100) * (panel.MaxScroll / 100f));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Check("scrolling through every section allocates nothing (" + allocated + " bytes)", allocated == 0);

        // Jump chips.
        for (int s = 0; s < panel.SectionCount; s++)
        {
            panel.SetScrollY(s == 0 ? panel.MaxScroll : 0f);
            panel.ChipButton(s).onClick.Invoke();
            Check(panel.ChipLabel(s).text + " chip highlights at once", panel.ActiveChip == s);
            panel.SkipAnimations();
            float target = panel.JumpTargetY(s);
            var header = PanelSpace(panel.Panel, panel.SectionHeaderRect(s));
            var view = PanelSpace(panel.Panel, panel.Viewport);
            bool atTop = Mathf.Abs(header.yMax - view.yMax) < 1f || (s == 0 && Mathf.Abs(header.yMax - (view.yMax - AtlasLogPanel.GridInset)) < 1f);
            bool clamped = Mathf.Abs(target - panel.MaxScroll) < .5f;
            Check(panel.ChipLabel(s).text + " chip scrolls to its section (y " + panel.ScrollY + ", target " + target + ")",
                  Mathf.Abs(panel.ScrollY - target) < .5f && header.yMax <= view.yMax + 1f && header.yMin >= view.yMin - 1f &&
                  (atTop || clamped) && (clamped || s == 0 || panel.StickySection == s) && panel.ActiveChip == s);
        }
        Check("jumps animate over unscaled time", AtlasLogPanel.JumpDuration > .1f && AtlasLogPanel.JumpDuration < .6f &&
              File.ReadAllText("Assets/Scripts/AtlasLog/AtlasLogPanel.cs").Contains("jumpAt = Time.unscaledTime"));

        // Back from a detail returns to the list where it was.
        float y = Mathf.Min(panel.SectionTop(2) + 30f, panel.MaxScroll);
        panel.SetScrollY(y);
        int card = panel.SectionStart(2) + 1;
        panel.CardButton(card).onClick.Invoke();
        panel.SkipAnimations();
        Check("a card in a section opens its detail", panel.InDetail && panel.DetailEntry == panel.CardEntry(card));
        panel.Back();
        panel.SkipAnimations();
        Check("Back from detail keeps the list's scroll position (" + panel.ScrollY + " vs " + y + ")",
              !panel.InDetail && panel.IsOpen && Mathf.Abs(panel.ScrollY - y) < .01f && panel.StickySection == 2);
        panel.CardButton(card).onClick.Invoke();
        panel.SkipAnimations();
        BackNavigator.Back();
        panel.SkipAnimations();
        Check("system Back from detail keeps it too", !panel.InDetail && panel.IsOpen && Mathf.Abs(panel.ScrollY - y) < .01f);
        DeveloperUnlocks.SetEnabled(true);
        DeveloperUnlocks.SetEnabled(false);
        Check("a dev-mode redraw keeps the scroll position", Mathf.Abs(panel.ScrollY - Mathf.Min(y, panel.MaxScroll)) < .01f);

        // HAZARDS: the same world sections, rocks then the mine.
        panel.ShowCategory(AtlasLogCategory.Hazards);
        panel.SkipAnimations();
        Check("HAZARDS is grouped by world (" + Labels(panel) + ")", panel.Sectioned && Labels(panel) == AllWorldLabels);
        bool grouped = true, mineLast = true;
        for (int w = 0; w < 4 && panel.SectionCount == 4; w++)
        {
            var want = new HashSet<string>();
            foreach (var d in EnemyRoster.All) if (d.world == w && d.IsHazard) want.Add(d.codexId);
            if (w == 0) foreach (var rock in SpaceHazardRockTypes.All) want.Add(rock.AtlasLogId);   // Space's four falling rock types
            var got = new HashSet<string>();
            for (int i = 0; i < panel.SectionAt(w).entries.Count; i++) got.Add(panel.CardEntry(panel.SectionStart(w) + i).id);
            grouped &= want.SetEquals(got) && got.Count == panel.SectionAt(w).entries.Count;
            var es = panel.SectionAt(w).entries;
            mineLast &= EnemyRoster.FindByAtlasLogId(es[es.Count - 1].id).role == EnemyRole.Mine;
        }
        Check("each HAZARDS world section holds exactly that world's rocks and mine", grouped);
        Check("rocks come before the mine", mineLast);
        Check("HAZARDS counters ('" + panel.SectionCounter(0).text + "', '" + panel.SectionCounter(3).text + "')",
              panel.SectionCounter(0).text == "1/" + panel.SectionAt(0).entries.Count &&
              panel.SectionCounter(3).text == "1/" + panel.SectionAt(3).entries.Count);

        // Plain tabs keep the plain grid.
        panel.ShowCategory(AtlasLogCategory.Ships);
        panel.SkipAnimations();
        Check("other tabs stay a plain grid without chips", !panel.Sectioned && !panel.ChipsRoot.gameObject.activeSelf &&
              panel.StickySection == -1);
    }

    // Each world section holds exactly that world's roster enemies.
    static void CheckWorldSections(AtlasLogPanel panel, bool bossesShown)
    {
        bool ok = panel.SectionCount >= 7;
        for (int w = 0; ok && w < 7; w++)
        {
            var want = new HashSet<string>();
            foreach (var d in EnemyRoster.All) if (d.world == w && !d.IsHazard) want.Add(d.codexId);
            foreach (var d in EliteCatalog.All) if (d.WorldIndex == w) want.Add(d.codexId);   // its elite ships
            var got = new HashSet<string>();
            var section = panel.SectionAt(w);
            for (int i = 0; i < section.entries.Count; i++)
            {
                var e = panel.CardEntry(panel.SectionStart(w) + i);
                ok &= e == section.entries[i];
                got.Add(e.id);
            }
            ok &= want.SetEquals(got) && got.Count == section.entries.Count && section.world == w;
        }
        Check("each world section holds exactly that world's roster enemies and elites" + (bossesShown ? " (bosses shown)" : ""), ok);
    }

    static string Labels(AtlasLogPanel panel)
    {
        var parts = new List<string>();
        for (int i = 0; i < panel.SectionCount; i++)
            parts.Add(panel.SectionLabel(i).gameObject.activeInHierarchy ? panel.SectionLabel(i).text : "(hidden)");
        return string.Join(",", parts);
    }

    static int ActiveChips(AtlasLogPanel panel)
    {
        int n = 0;
        for (int i = 0; i < AtlasLogPanel.MaxSections; i++) if (panel.ChipRect(i).gameObject.activeSelf) n++;
        return panel.ChipsRoot.gameObject.activeSelf ? n : 0;
    }
}
