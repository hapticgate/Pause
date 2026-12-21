using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The atlas log view, part 3: the COLLECT ALL / WATCH REPLAY buttons and the collect sequence (glide, pay, dust).
public partial class AtlasLogPanel
{
    public Button CollectTabButton { get { return collectTabButton; } }
    public Text CollectTabLabel { get { return collectTabLabel; } }
    public Image CollectTabFrame { get { return collectTabFrame; } }
    public Button CollectEntryButton { get { return collectDetailButton; } }
    public Text CollectEntryLabel { get { return collectDetailLabel; } }
    public Image CollectEntryFrame { get { return collectDetailFrame; } }

    void PaintCollect()
    {
        if (collectTabFrame == null) return;
        bool barOn = !achievementsOpen && !inDetail;
        int tabPending = !barOn ? 0 : musicOpen ? AtlasLog.PendingMusicCount : combosOpen ? AtlasLog.PendingComboCount : AtlasLog.PendingIn(category);
        int tabDust = !barOn ? 0 : musicOpen ? AtlasLog.PendingMusicDust : combosOpen ? AtlasLog.PendingComboDust : AtlasLog.PendingDustIn(category);
        bool tabShown = tabPending > 0;
        collectTabFrame.gameObject.SetActive(barOn);
        collectBarText.gameObject.SetActive(barOn);
        collectTabButton.interactable = tabShown;
        collectTabFrame.color = tabShown ? AtlasLogHomeButton.BubbleYellow : AtlasLogUi.Locked;
        collectTabLabel.color = tabShown ? AtlasLogUi.Ink : AtlasLogUi.Muted;
        collectTabLabel.text = tabShown ? "COLLECT ALL +" + tabDust : "COLLECT ALL";
        collectBarText.text = tabShown ? tabPending + " TO COLLECT" : "NOTHING TO COLLECT";

        bool entryShown = inDetail && detailEntry != null && !OtherViewOpen && AtlasLog.IsRewardPending(detailEntry);
        collectDetailFrame.gameObject.SetActive(entryShown);
        if (entryShown) collectDetailLabel.text = "COLLECT +" + AtlasLog.PendingDust(detailEntry);

        bool watch = inDetail && detailEntry != null && !OtherViewOpen && !entryShown &&
                     detailEntry.id == KillCamArchive.AtlasLogId && KillCamArchive.HasRecord;
        if (watchFrame != null) watchFrame.gameObject.SetActive(watch);
    }

    public const string WatchLabel = "WATCH REPLAY";
    public Button WatchButton { get { return watchButton; } }
    public Image WatchFrame { get { return watchFrame; } }

    // LAST STAND's WATCH: the saved kill cam, full screen over the atlas log.
    public AtlasLogReplayViewer OpenReplay()
    {
        if (!inDetail || detailEntry == null || detailEntry.id != KillCamArchive.AtlasLogId || !KillCamArchive.HasRecord) return null;
        return AtlasLogReplayViewer.Open(font);
    }

    void OnCollectTab()
    {
        if (achievementsOpen || inDetail) return;
        // A second tap while the sequence plays skips the rest: everything left is credited at once.
        if (sequence != null && sequence.Active) { FinishSequence(); return; }
        var ids = PendingTabIds();
        if (ids.Count == 0) return;
        sequenceShown = 0;
        sequence = new AtlasLogCollectSequence(ids, AtlasLog.CollectOne);
        sequence.Focused = OnSequenceFocus;
        sequence.Paid = OnSequencePaid;
        sequence.Begin();
        PaintNewDots();
    }

    public float MusicBodyTop { get { return music.TopEdge; } }
    public float CombosBodyTop { get { return combos.TopEdge; } }
    public float CollectBarBottom { get { return layout.collectBar.yMin; } }

    public bool CollectSequenceActive { get { return sequence != null && sequence.Active; } }

    // Credits everything the sequence has not paid yet, then clears the badges. Called on skip, Back, close, tab change, pause.
    public void FinishSequence()
    {
        var seq = sequence;
        if (dustFx != null) dustFx.Stop();   // whatever is still flying just stops: nothing hangs
        if (seq == null) return;
        seq.Finish();
        if (dustFx != null) dustFx.Stop();
        EndSequence(seq);
    }

    void EndSequence(AtlasLogCollectSequence seq)
    {
        if (sequence != seq) return;
        sequence = null;
        if (achievementsOpen) ach.PaintAll();
        AfterCollect(seq.TotalPaid);
    }

    // COLLECT ALL of the ACHIEVEMENTS list: the same glide-and-pay sequence, over the claimable badges (the view
    // supplies the ids in list order). Each badge is claimed (and saved) as its step ends.
    public void StartAchievementCollect(List<string> ids)
    {
        if (!achievementsOpen || inDetail || ids == null || ids.Count == 0) return;
        if (sequence != null && sequence.Active) { FinishSequence(); return; }
        sequenceShown = 0;
        sequence = new AtlasLogCollectSequence(ids, id => AchievementStore.Claim(AchievementCatalog.Find(id)));
        sequence.Focused = OnSequenceFocus;
        sequence.Paid = OnSequencePaid;
        sequence.Begin();
        RefreshCounter();
    }

    void OnSequenceFocus(string id)
    {
        if (achievementsOpen) { ach.GlideToCard(id); return; }
        ScrollToFind(id);
        PaintNewDots();
    }

    void OnSequencePaid(string id, int dust)
    {
        sequenceShown += dust;
        if (achievementsOpen) ach.OnSequencePaid(dust);
        SpawnDust(id, dust);
        RefreshCounter();
        PaintNewDots();
    }

    void TickSequence(float dt)
    {
        var seq = sequence;
        if (seq == null) return;
        seq.Tick(dt);
        if (seq.Done) { EndSequence(seq); return; }
        if (seq.Active) RefreshCounter();
    }

    // A burst from the find's card (the middle of the list for a combo / track) to the counter, landing about when the next step starts.
    void SpawnDust(string id, int dust)
    {
        if (dustFx == null || dust <= 0 || sequence == null || !sequence.Active) return;
        dustLayer.SetAsLastSibling();
        Vector2 from = layout.body.center;
        var row = RowOf(id);
        if (row != null) from = LocalInDust(row);
        from.x = Mathf.Clamp(from.x, layout.body.xMin, layout.body.xMax);
        from.y = Mathf.Clamp(from.y, layout.body.yMin, layout.body.yMax);
        Vector2 to = CounterTextCentre();
        LastDustFrom = from; LastDustTo = to;
        dustFx.Spawn(from, to, Mathf.Max(.1f, sequence.StepSeconds * .9f), dust);
    }

    // The on-screen row (card, badge, combo or track row) of a pending id, with its glide landed first so it is read where
    // it rests (a squeezed step can end before the glide does). Null when the row is not in the open view.
    RectTransform RowOf(string id)
    {
        if (achievementsOpen)
        {
            ach.FinishGlide();
            int a = ach.CardIndexOf(id);
            return a >= 0 ? ach.CardRect(a) : null;
        }
        if (combosOpen)
        {
            combos.FinishGlide();
            int c = combos.RowIndexOfPayId(id);
            return c >= 0 ? combos.RowRect(c) : null;
        }
        if (musicOpen)
        {
            music.FinishGlide();
            int m = music.RowIndexOf(id);
            return m >= 0 ? music.RowRect(m) : null;
        }
        var e = AtlasLog.Find(id);
        if (e == null) return null;
        if (jumping) { jumpAt = -100f; UpdateJump(Time.unscaledTime); }
        for (int i = 0; i < shownCount; i++)
            if (cards[i].entry == e) return cards[i].rt;
        return null;
    }

    // The last burst's origin and target in the dust layer's space (tests compare them with the card and the counter).
    public Vector2 LastDustFrom { get; private set; }
    public Vector2 LastDustTo { get; private set; }
    public RectTransform DustLayer { get { return dustLayer; } }
    public string CollectSequenceCurrent { get { return sequence != null ? sequence.Current : null; } }

    // Test hook: the same per-frame work Update does for the collect sequence and its bursts.
    public void TickCollect(float dt) { TickSequence(dt); TickDust(dt); }

    // Where the counter's number really is. The text is right-aligned inside a header rect that spans the whole gap to the
    // title (a few hundred units on a phone, most of the window on a wide screen), so the rect's centre is nowhere near the
    // digits there: the burst lands on the middle of the text's own width, flush with the rect's right edge.
    public Vector2 CounterTextCentre()
    {
        var rt = counter.rectTransform;
        Rect r = rt.rect;
        float w = Mathf.Min(r.width, Mathf.Ceil(counter.preferredWidth));
        return dustLayer.InverseTransformPoint(rt.TransformPoint(new Vector2(r.xMax - w * .5f, r.center.y)));
    }

    // A rect's centre in the dust layer's space, read from the live layout so it holds at every aspect ratio.
    Vector2 LocalInDust(RectTransform rt)
    {
        return dustLayer.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
    }

    // Runs every frame: bursts outlive the sequence by a moment, and the counter pulses as the pieces land.
    void TickDust(float dt)
    {
        if (dustFx == null) return;
        if (dustFx.Active)
        {
            dustFx.Step(Mathf.Min(dt, .1f));
            if (sequence != null && sequence.Active) RefreshCounter();
        }
        float s = dustFx.Active ? dustFx.Pulse : 1f;
        if (!Mathf.Approximately(counter.rectTransform.localScale.x, s)) counter.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    // What the open tab's COLLECT ALL pays, in the order its list shows the rows, so the glide walks down the list (the
    // ENEMIES / HAZARDS sections sort by world, not by catalogue). Exactly the ids the bar counts: a pending id the list
    // does not show (it should not happen) is still collected, last.
    public List<string> PendingTabIds()
    {
        if (musicOpen) return PendingTrackIds();
        if (combosOpen) return PendingComboIds();
        var pending = AtlasLog.PendingIdsIn(category);
        var list = new List<string>();
        for (int i = 0; i < shownCount; i++)
        {
            var e = cards[i].entry;
            if (e != null && pending.Contains(e.id) && !list.Contains(e.id)) list.Add(e.id);
        }
        foreach (string id in pending) if (!list.Contains(id)) list.Add(id);
        return list;
    }

    // The bar's "N TO COLLECT" line (tests read it).
    public Text CollectBarLine { get { return collectBarText; } }

    static List<string> PendingTrackIds()
    {
        var pending = AtlasLog.PendingIds();
        var list = new List<string>();
        foreach (var t in AtlasLogMusic.All) if (pending.Contains(t.id)) list.Add(t.id);
        return list;
    }

    static List<string> PendingComboIds()
    {
        var pending = AtlasLog.PendingIds();
        var list = new List<string>();
        foreach (var f in AtomFusionTable.All)
        {
            string id = AtlasLogPayout.FusionPayId(f);
            if (pending.Contains(id)) list.Add(id);
        }
        return list;
    }

    // Opens the tab holding a find and glides its list to it. The id is a AtlasLogEntry id, "fusion_<key>" (a
    // combo) or "music_..." (a track), i.e. the ids kept in AtlasLog.PaidKey.
    public void ScrollToFind(string id)
    {
        if (string.IsNullOrEmpty(id) || inDetail) return;
        if (id.StartsWith(AtlasLogPayout.FusionPrefix, System.StringComparison.Ordinal))
        {
            if (dronesOpen) ShowAtoms();
            if (!combosOpen) ShowTab(CombosTab);
            combos.GlideToCombo(id);
            return;
        }
        if (id.StartsWith("music_", System.StringComparison.Ordinal))
        {
            if (!musicOpen) ShowTab(MusicTab);
            music.GlideToTrack(id);
            return;
        }
        var e = AtlasLog.Find(id);
        if (e == null) return;
        if (OtherViewOpen || category != e.category) ShowTab(TabOfCategory(e.category));
        for (int i = 0; i < shownCount; i++)
            if (cards[i].entry == e) { ScrollToCard(i); return; }
    }

    // Index (into the shown cards) of the first entry whose dust is still pending, or -1.
    public int FirstPendingCard()
    {
        for (int i = 0; i < shownCount; i++)
            if (cards[i].entry != null && AtlasLog.IsRewardPending(cards[i].entry)) return i;
        return -1;
    }

    // Smooth-scrolls so the card's row sits just under the pinned header (or the top of the list).
    public void ScrollToCard(int i)
    {
        if (i < 0 || i >= shownCount || inDetail) return;
        float top = -cards[i].rt.anchoredPosition.y - layout.cardHeight * .5f;
        ScrollTo(CardScrollY(top, sectioned ? SectionHeaderHeight + SectionHeaderGap : 0f, MaxScroll));
    }

    // Content y that puts a row whose top edge is cardTop just under the pinned header, kept inside the list.
    public static float CardScrollY(float cardTop, float pinnedHeight, float maxScroll)
    {
        return Mathf.Clamp(cardTop - pinnedHeight - GridInset, 0f, Mathf.Max(0f, maxScroll));
    }

    void ScrollTo(float y)
    {
        scroll.StopMovement();
        jumpFrom = content.anchoredPosition.y;
        jumpTo = y;
        jumpAt = Time.unscaledTime;
        lastSetY = jumpFrom;
        jumping = true;
        jumpTarget = -1;
    }

    void OnCollectDetail()
    {
        if (!inDetail || detailEntry == null) return;
        AfterCollect(AtlasLog.CollectReward(detailEntry.id));
    }

    // The counter flashes what was paid for a moment (the same star dust the shop spends).
    void AfterCollect(int dust)
    {
        if (dust <= 0) return;
        feedbackText = "+" + dust + " STAR DUST";
        feedbackUntil = Time.unscaledTime + 2.2f;
        RefreshCounter();
        PaintNewDots();
    }
}
