using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The atlas log view, part 4: the detail view's layout, its INFO / BACKDROPS sub-tabs, the VERSUS YOU tally and ShowDetail.
public partial class AtlasLogPanel
{
    // The detail art never gives up more than this (units) for the lore.
    public const float MinDetailArt = 112f;

    // Height the sub-tab row takes off the top of the detail (0 when it is not shown).
    float SubRowHeight { get { return subTabsShown ? SubTabHeight + SubTabGap : 0f; } }

    void LayoutDetail()
    {
        var d = layout.detail;
        detailLore.lineSpacing = LoreLineSpacing;
        float art = Mathf.Min(d.width * .5f, (d.height - SubRowHeight) * .34f, 300f);
        // On a short canvas (UiScale's floor on a phone small in points /
        // dp) the lore may not fit even at its smallest type: the art gives
        // up room, a step at a time, until it does (or reaches MinDetailArt).
        float minArt = Mathf.Min(art, MinDetailArt);
        float start = art;
        SetTallySide(false, art);
        float loreTop = PlaceDetail(art);
        while (art > minArt && !LoreReadable(loreTop + d.height * .5f))
        {
            art = Mathf.Max(minArt, art - 16f);
            loreTop = PlaceDetail(art);
        }
        // A long lore on a short, wide canvas (a tablet): the VERSUS YOU table moves
        // beside the art, where there is room, and the lore gets the whole card.
        if (tallyShown && !LoreReadable(loreTop + d.height * .5f) && SideRoom(start) >= TallySideMin)
        {
            art = start;
            SetTallySide(true, art);
            loreTop = PlaceDetail(art);
            while (art > minArt && (!LoreReadable(loreTop + d.height * .5f) || SideRoom(art) < TallySideMin))
            {
                art = Mathf.Max(minArt, art - 16f);
                loreTop = PlaceDetail(art);
            }
            PlaceTallySide(art);
        }
        // Still under the readable size, or even cut off at the lore's smallest type (the longest entries on a short
        // canvas: a Z Flip cover, a phone that reports no density, the atlas log laid out under the shared BACK's band): the
        // art gives up more, down to LastResortArt, before the lore drops under ReadableLore.
        while (art > LastResortArt && (!LoreFits(loreTop + d.height * .5f) || !LoreReadable(loreTop + d.height * .5f)))
        {
            art = Mathf.Max(LastResortArt, art - 16f);
            loreTop = PlaceDetail(art);
            PlaceTallySide(art);
        }
        // ... and when the longest lore is STILL cut off with the art at its floor (a 16:9 phone that reports no density, with a
        // navigation bar): the lines close up. Tighter to read, but all of it is there.
        if (!LoreFits(loreTop + d.height * .5f)) detailLore.lineSpacing = TightLoreLineSpacing;
    }
    public const float LoreLineSpacing = 1.15f, TightLoreLineSpacing = 1f;

    // The art's floor when even the lore's smallest type would be cut off at MinDetailArt.
    public const float LastResortArt = 64f;

    // ---- the table's two homes: the foot of the lore card, or beside the art ----

    public const float TallySideMin = 170f, TallySideGap = 16f;
    bool tallySide;
    float artCentreY;
    public bool TallyBesideArt { get { return tallySide; } }

    // Width free to the right of an art frame `art` units across.
    float SideRoom(float art)
    {
        return layout.detail.width * .5f - (art * .5f + 18f) - TallySideGap - 8f;
    }

    void SetTallySide(bool side, float art)
    {
        if (tallyRoot == null) return;
        tallySide = side && tallyShown;
        var lrt = detailLore.rectTransform;
        lrt.offsetMin = new Vector2(lrt.offsetMin.x, LoreBottom + (tallyShown && !tallySide ? TallyHeight + TallyGap : 0f));
        for (int i = 0; i < TallyColumns; i++)
        {
            var h = tallyHeads[i].rectTransform;
            var v = tallyValues[i].rectTransform;
            if (tallySide)
            {
                float top = 1f - i / (float)TallyColumns, bottom = 1f - (i + 1) / (float)TallyColumns;
                float split = bottom + (top - bottom) * .62f;
                h.anchorMin = new Vector2(0f, split); h.anchorMax = new Vector2(1f, top);
                v.anchorMin = new Vector2(0f, bottom); v.anchorMax = new Vector2(1f, split);
            }
            else
            {
                h.anchorMin = new Vector2(i / (float)TallyColumns, .62f); h.anchorMax = new Vector2((i + 1) / (float)TallyColumns, 1f);
                v.anchorMin = new Vector2(i / (float)TallyColumns, 0f); v.anchorMax = new Vector2((i + 1) / (float)TallyColumns, .62f);
            }
            h.offsetMin = v.offsetMin = new Vector2(4f, 0f);
            h.offsetMax = v.offsetMax = new Vector2(-4f, 0f);
        }
        if (tallySide)
        {
            tallyRoot.SetParent(infoRoot, false);
        }
        else
        {
            tallyRoot.SetParent(detailLoreCard.rectTransform, false);
            tallyRoot.anchorMin = new Vector2(0f, 0f);
            tallyRoot.anchorMax = new Vector2(1f, 0f);
            tallyRoot.pivot = new Vector2(.5f, 0f);
            tallyRoot.offsetMin = new Vector2(30f, LoreBottom);
            tallyRoot.offsetMax = new Vector2(-34f, LoreBottom + TallyHeight);
        }
    }

    void PlaceTallySide(float art)
    {
        if (!tallySide) return;
        float left = art * .5f + 18f + TallySideGap;
        float right = layout.detail.width * .5f - 8f;
        float frame = art + 36f;
        float bottom = artCentreY - frame * .5f;
        float top = artCentreY + frame * .5f - 36f;   // clear of the entry number in the corner
        AtlasLogUi.Place(tallyRoot, Rect.MinMaxRect(left, bottom, right, Mathf.Max(bottom + 120f, top)));
    }

    // The lore size the table must never squeeze the lore below (the atlas log's readable floor).
    public const int ReadableLore = 18;

    // Whether the lore reads at ReadableLore in a lore card this tall: measured in
    // canvas units (scale factor 1, a fresh generator), whatever the canvas's own
    // scale is right now -- the same measure the atlas log's layout tests use -- AND
    // the size OneSizeText will actually draw it at in that box is ReadableLore or
    // more (OneSizeText confirms its size at the drawn scale and with no slack).
    readonly TextGenerator readableGen = new TextGenerator();
    bool LoreReadable(float cardHeight)
    {
        if (string.IsNullOrEmpty(detailLore.text)) return true;
        var lrt = detailLore.rectTransform;
        float width = layout.detail.width + lrt.offsetMax.x - lrt.offsetMin.x;
        float room = cardHeight - lrt.offsetMin.y + lrt.offsetMax.y;
        if (width <= 0f || room <= 0f) return false;
        var settings = detailLore.GetGenerationSettings(new Vector2(width, 100000f));
        settings.scaleFactor = 1f;
        settings.resizeTextForBestFit = false;
        settings.fontSize = ReadableLore;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        settings.generateOutOfBounds = true;
        if (readableGen.GetPreferredHeight(detailLore.text, settings) > room + .5f) return false;
        int low = Mathf.Max(1, detailLore.resizeTextMinSize), top = Mathf.Max(low, detailLore.resizeTextMaxSize);
        if (top < ReadableLore) return true;   // a range that never reaches the floor: the scale-1 measure decides
        return OneSizeText.SizeFor(detailLore, low, top, width, room) >= ReadableLore;
    }

    // Whether the lore, at its best-fit minimum size (or `size`), fits a lore card this tall.
    bool LoreFits(float cardHeight, int size = 0)
    {
        if (string.IsNullOrEmpty(detailLore.text)) return true;
        var lrt = detailLore.rectTransform;
        float width = layout.detail.width + lrt.offsetMax.x - lrt.offsetMin.x;
        float room = cardHeight - lrt.offsetMin.y + lrt.offsetMax.y;
        var settings = detailLore.GetGenerationSettings(new Vector2(width, 0f));
        settings.resizeTextForBestFit = false;
        settings.fontSize = size > 0 ? size : detailLore.resizeTextMinSize;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        float ppu = Mathf.Max(detailLore.pixelsPerUnit, .0001f);
        return detailLore.cachedTextGeneratorForLayout.GetPreferredHeight(detailLore.text, settings) / ppu <= room;
    }

    // Lays the detail out around `art` units of art; returns the lore card's top.
    float PlaceDetail(float art)
    {
        var d = layout.detail;
        float w = d.width, top = d.height * .5f - SubRowHeight;

        // Art frame flush with the top, then name, category pill, the
        // optional subtitle, and the lore card taking whatever is left.
        float y = top - 18f - art * .5f;
        artCentreY = y;
        AtlasLogUi.Place(detailFrame.rectTransform, AtlasLogUi.Centered(0f, y, art + 36f, art + 36f));
        AtlasLogUi.Place(detailArtBox, AtlasLogUi.Centered(0f, 0f, art, art));
        detailAnim.Relayout();
        AtlasLogUi.Place(detailIndex.rectTransform, new Rect(w * .5f - 120f, top - 30f, 120f, 30f));
        y -= art * .5f + 18f;

        y -= 12f + 30f;
        AtlasLogUi.Place(detailName.rectTransform, AtlasLogUi.Centered(0f, y, w - 40f, 60f));
        y -= 30f;

        y -= 10f + 18f;
        AtlasLogUi.Place(detailPill.rectTransform, AtlasLogUi.Centered(0f, y, 200f, 36f));
        // COLLECT sits right of the pill, inside the detail's edge (sides stay clear of the pill at any width)
        float chipW = Mathf.Min(260f, w * .5f - 100f - 16f - 8f);
        AtlasLogUi.Place(collectDetailFrame.rectTransform, Rect.MinMaxRect(100f + 16f, y - 22f, 100f + 16f + chipW, y + 22f));
        AtlasLogUi.Place(watchFrame.rectTransform, Rect.MinMaxRect(100f + 16f, y - 22f, 100f + 16f + chipW, y + 22f));
        y -= 18f;

        if (detailSubtitle.gameObject.activeSelf && detailSubtitle.text.Length > 0)
        {
            y -= 8f + 16f;
            AtlasLogUi.Place(detailSubtitle.rectTransform, AtlasLogUi.Centered(0f, y, w - 40f, 32f));
            y -= 16f;
        }
        AtlasLogUi.Place(detailLoreCard.rectTransform, Rect.MinMaxRect(-w * .5f, -d.height * .5f, w * .5f, y - 16f));
        return y - 16f;
    }

    // A backdrop card was tapped: the full-screen viewer opens over the atlas log (BACK returns to this list).
    public AtlasLogBackdropViewer OpenBackdropViewer(AtlasLogBackdrop b)
    {
        return AtlasLogBackdropViewer.Open(font, b);
    }

    // ---- the world detail's sub-tabs ----

    // Panel-free layout of the sub-tab row and the gallery under it (detail-local coordinates).
    void LayoutSubTabs()
    {
        if (subFrames == null) return;
        var d = layout.detail;
        float w = d.width, top = d.height * .5f;
        float each = (w - SubTabSplit) * .5f;
        for (int i = 0; i < 2; i++)
            AtlasLogUi.Place(subFrames[i].rectTransform, new Rect(-w * .5f + i * (each + SubTabSplit), top - SubTabHeight, each, SubTabHeight));
        var body = Rect.MinMaxRect(-w * .5f, -d.height * .5f, w * .5f, top - SubTabHeight - SubTabGap);
        backdrops.ApplyLayout(body, layout);
        PaintSubTabs();
    }

    void PaintSubTabs()
    {
        if (subFrames == null) return;
        for (int i = 0; i < 2; i++)
        {
            bool shown = subTabsShown;
            subFrames[i].gameObject.SetActive(shown);
            bool active = i == detailTab;
            subFrames[i].color = active ? AtlasLogUi.SelectFill : AtlasLogUi.Idle;
            subLabels[i].color = active ? AtlasLogUi.Body : AtlasLogUi.Muted;
        }
    }

    // Tapping INFO / BACKDROPS (only a discovered world's detail has them).
    public void SelectDetailTab(int tab)
    {
        if (!inDetail || !subTabsShown) return;
        SetDetailTab(tab);
        LayoutDetail();
        swapAt = Time.unscaledTime;
        PaintNewDots();
    }

    void SetDetailTab(int tab)
    {
        detailTab = subTabsShown ? tab : DetailTabInfo;
        bool gallery = detailTab == DetailTabBackdrops;
        infoRoot.gameObject.SetActive(!gallery);
        LayoutSubTabs();
        if (gallery)
        {
            int world = AtlasLogCatalogue.WorldIndex(detailEntry.id);
            backdrops.Show(world);
        }
        else HideWorldBackdrops();
    }

    // Leaving the gallery (INFO, BACK, another tab, the atlas log closing): the viewer and the thumbnails go.
    void HideWorldBackdrops()
    {
        if (backdrops == null || !backdrops.Active) { detailTab = DetailTabInfo; return; }
        if (AtlasLogBackdropViewer.IsOpen) AtlasLogBackdropViewer.Current.Close();
        backdrops.Hide();
        detailTab = DetailTabInfo;
        if (infoRoot != null) infoRoot.gameObject.SetActive(true);
    }

    // The detail's text: the lore (LAST STAND describes the saved kill cam instead).
    static string DetailText(AtlasLogEntry entry)
    {
        if (entry.id == KillCamArchive.AtlasLogId) return KillCamArchive.Describe();
        return AtlasLog.DisplayLore(entry);
    }

    // ---- the VERSUS YOU table (hostile entries: enemies, elites, bosses, hazards) ----

    public const float LoreBottom = 24f;
    public const float TallyHeight = 80f, TallyGap = 8f;
    public const int TallyColumns = 3;
    public static readonly string[] TallyHeadings = { "HURT YOU", "KILLED YOU", "OF YOUR DEATHS" };

    public static bool ShowsTally(AtlasLogEntry e)
    {
        return e != null && (e.category == AtlasLogCategory.Enemies || e.category == AtlasLogCategory.Hazards);
    }

    // The table's three cells for an entry: hearts it took, deaths it dealt, its share of every death on record.
    public static string[] TallyCells(string id)
    {
        int share = DamageLog.ShareOfDeaths(id);
        return new[]
        {
            DamageLog.HurtCount(id).ToString("N0"),
            DamageLog.KilledCount(id).ToString("N0"),
            share < 0 ? "-" : share + "%",
        };
    }

    public RectTransform TallyRoot { get { return tallyRoot; } }
    public bool TallyShown { get { return tallyShown; } }
    public Text TallyValue(int column) { return tallyValues[column]; }
    public Text TallyHeading(int column) { return tallyHeads[column]; }

    // Three columns at the foot of the lore card: a small muted heading over a big number.
    // No rules or boxes: spacing, alignment and colour make the table.
    void BuildTally()
    {
        tallyRoot = AtlasLogUi.NewRect("Tally", detailLoreCard.rectTransform);
        tallyRoot.anchorMin = new Vector2(0f, 0f);
        tallyRoot.anchorMax = new Vector2(1f, 0f);
        tallyRoot.pivot = new Vector2(.5f, 0f);
        tallyRoot.offsetMin = new Vector2(30f, LoreBottom);
        tallyRoot.offsetMax = new Vector2(-34f, LoreBottom + TallyHeight);
        tallyValues = new Text[TallyColumns];
        tallyHeads = new Text[TallyColumns];
        for (int i = 0; i < TallyColumns; i++)
        {
            var head = AtlasLogUi.NewText("Head" + i, tallyRoot, font, TallyHeadings[i], 17, AtlasLogUi.Muted, TextAnchor.LowerCenter);
            head.horizontalOverflow = HorizontalWrapMode.Wrap;
            OneSizeText.Apply(head, 11, 17);
            var hrt = head.rectTransform;
            hrt.anchorMin = new Vector2(i / (float)TallyColumns, .62f);
            hrt.anchorMax = new Vector2((i + 1) / (float)TallyColumns, 1f);
            hrt.offsetMin = new Vector2(4f, 0f);
            hrt.offsetMax = new Vector2(-4f, 0f);
            tallyHeads[i] = head;

            var value = AtlasLogUi.NewText("Value" + i, tallyRoot, font, "0", 40, AtlasLogUi.Body, TextAnchor.MiddleCenter);
            value.fontStyle = FontStyle.Bold;
            OneSizeText.Apply(value, 20, 40);
            AtlasLogUi.AddOutline(value.gameObject, AtlasLogUi.Ink, 2f);
            var vrt = value.rectTransform;
            vrt.anchorMin = new Vector2(i / (float)TallyColumns, 0f);
            vrt.anchorMax = new Vector2((i + 1) / (float)TallyColumns, .62f);
            vrt.offsetMin = new Vector2(4f, 0f);
            vrt.offsetMax = new Vector2(-4f, 0f);
            tallyValues[i] = value;
        }
        tallyRoot.gameObject.SetActive(false);
    }

    // Fills the table for `entry` (shown only for a discovered hostile entry) and
    // makes room for it under the lore.
    void PaintTally(AtlasLogEntry entry, bool found)
    {
        tallyShown = found && ShowsTally(entry);
        tallyRoot.gameObject.SetActive(tallyShown);
        var lrt = detailLore.rectTransform;
        lrt.offsetMin = new Vector2(lrt.offsetMin.x, LoreBottom + (tallyShown ? TallyHeight + TallyGap : 0f));
        if (!tallyShown) return;
        var cells = TallyCells(entry.id);
        int hurt = DamageLog.HurtCount(entry.id), killed = DamageLog.KilledCount(entry.id);
        for (int i = 0; i < TallyColumns; i++) tallyValues[i].text = cells[i];
        tallyValues[0].color = hurt > 0 ? AtlasLogUi.Title : AtlasLogUi.Muted;
        tallyValues[1].color = killed > 0 ? AtlasLogUi.Select : AtlasLogUi.Muted;
        tallyValues[2].color = killed > 0 ? AtlasLogUi.Body : AtlasLogUi.Muted;
    }

    // A bullet list (ships): the lore text is inset by the marker gutter and the markers follow its lines.
    void SetLoreBulleted(bool on)
    {
        var lrt = detailLore.rectTransform;
        lrt.offsetMin = new Vector2(LoreLeft + (on ? AtlasLogBulletMarks.Gutter : 0f), lrt.offsetMin.y);
        // A bullet list reads a step larger where there is room (best fit still shrinks it to fit a narrow phone, never below the floor).
        OneSizeText.SetRange(detailLore, detailLore.resizeTextMinSize, on ? BulletLoreMaxSize : LoreMaxSize);
        loreMarks.SetBulleted(on);
    }

    public AtlasLogBulletMarks LoreMarks { get { return loreMarks; } }

    public void ShowDetail(AtlasLogEntry entry)
    {
        if (entry == null) return;
        detailEntry = entry;
        bool found = AtlasLog.IsDiscovered(entry);
        subTabsShown = found && entry.category == AtlasLogCategory.Worlds && AtlasLogCatalogue.WorldIndex(entry.id) >= 0;
        SetDetailTab(DetailTabInfo);
        if (found) AtlasLog.MarkSeen(entry.id);   // opening the entry clears its NEW dot

        detailName.text = AtlasLog.DisplayName(entry);
        detailPillLabel.text = CategoryLabel(entry.category);
        detailPill.color = found ? AtlasLogUi.Accent : AtlasLogUi.Locked;
        detailPillLabel.color = found ? AtlasLogUi.Ink : AtlasLogUi.Muted;
        string sub = found ? entry.Subtitle : null;
        detailSubtitle.text = sub ?? string.Empty;
        detailSubtitle.gameObject.SetActive(sub != null);
        SetLoreBulleted(found && AtlasLogCatalogue.IsBulleted(entry));
        detailLore.text = found ? DetailText(entry) : LockedHint;
        PaintTally(entry, found);
        detailLore.color = found ? AtlasLogUi.Body : AtlasLogUi.Muted;
        detailLore.alignment = found ? TextAnchor.UpperLeft : TextAnchor.MiddleCenter;
        detailLoreEdge.color = found ? AtlasLogUi.Accent : AtlasLogUi.Locked;
        detailFrameEdge.color = found ? AtlasLogUi.Accent : AtlasLogUi.Locked;

        int number = Array.IndexOf(AtlasLog.Entries, entry) + 1;
        detailIndex.text = "No. " + number.ToString("00");

        ApplyArt(detailArt, detailMask, detailMaskComp, entry, found);
        detailAnim.Bind(AtlasLogAnimations.For(entry), !found, true);
        artTaps = 0;
        tapKey = null;
        pulsing = false;
        detailArtBox.localScale = Vector3.one;
        LayoutDetail();

        inDetail = true;
        swapAt = Time.unscaledTime;
        PaintNewDots();
    }
}
