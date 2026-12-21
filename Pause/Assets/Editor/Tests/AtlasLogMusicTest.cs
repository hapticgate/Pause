using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The Atlas Log MUSIC tab: which tracks exist, when one unlocks (heard in a real
// run, persisted with the atlas log's own PrefsKey, never counted in the entry
// totals), locked tracks reading "???", play / stop / now-playing, and that a
// playing track pauses the menu music and gives it back on stop, on leaving
// the tab and on closing the atlas log. Playback runs in AtlasLogMusicPlayer.Simulate
// (no audio device); the ducked source is a real AudioSource on a stand-in
// "MainMenuMusic" object.
public static class AtlasLogMusicTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CMU] PASS  " : "[CMU] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly Rect[] Safes =
    {
        new Rect(-400f, -640f, 800f, 1280f),
        new Rect(-400f, -1067f, 800f, 2133f),
        new Rect(-1138f, -640f, 2276f, 1280f),
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        // Start from a fresh install: the editor shares PlayerPrefs with the Mac player, where Boom Boom's reward may
        // already be collected (codexPaid) and other songs heard. Apply keeps the paid list (it never un-pays), so that
        // goes too. The sandbox puts every one of these keys back on Dispose.
        ProgressSnapshot.Fresh(0).Apply();
        PlayerPrefs.DeleteKey(AtlasLog.PaidKey);
        PlayerPrefs.SetString("HasDoneTut", "true");
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        PlayerPrefs.DeleteKey(SoundSettings.Key);
        PlayerPrefs.DeleteKey(WorldManager.PrefsHighestWorld);
        AtlasLog.Reload();
        bool simulate = AtlasLogMusicPlayer.Simulate;
        var gain = AtlasLogMusicPlayer.Gain;
        AtlasLogMusicPlayer.Simulate = true;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var es = new GameObject("TestEventSystem", typeof(EventSystem));
        AtlasLogPanel panel = null;
        try
        {
            Catalogue();
            Unlocking();
            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            panel.ApplyLayout(Safes[0]);
            Tab(panel);
            Playback(panel);
            Leaving(panel);
            Theme(panel);
            Volume(panel);
            Layouts(panel);
            LostScene(panel);   // last: it destroys the panel
        }
        finally
        {
            AtlasLogMusicPlayer.Stop();
            AtlasLogMusicPlayer.Simulate = simulate;
            AtlasLogMusicPlayer.Gain = gain;
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
            Object.DestroyImmediate(es);
            DeveloperUnlocks.SetEnabled(false);
        }
        Debug.Log("[CMU] failures: " + fails);
        return fails;
    }

    static AtlasLogTrack Ember { get { return AtlasLogMusic.Find(AtlasLogMusic.WorldId("Ember")); } }
    static AtlasLogTrack Frost { get { return AtlasLogMusic.Find(AtlasLogMusic.WorldId("Frost")); } }

    static void Catalogue()
    {
        var all = AtlasLogMusic.All;
        var ids = new System.Collections.Generic.HashSet<string>();
        bool unique = true, clips = true;
        foreach (var t in all)
        {
            unique &= ids.Add(t.id);
            if (t.resource != null) clips &= Resources.Load<AudioClip>(t.resource) != null;
        }
        int worlds = WorldManager.LiveWorldCount, songs = 0;
        for (int wi = 0; wi < worlds; wi++) if (!string.IsNullOrEmpty(WorldManager.Worlds[wi].musicResource)) songs++;
        Check("the menu theme comes first, then the Credits and Atlas Log songs, a theme per world with a song and a boss track per world", all[0].id == AtlasLogMusic.MenuId && all[1].id == AtlasLogMusic.CreditsId && all.Count == 3 + songs + worlds);
        Check("ids are unique and every world / boss resource loads", unique && clips);
        Check("the menu theme and the atlas log song are always unlocked, nothing else is on a fresh profile",
              AtlasLogMusic.IsUnlocked(all[0]) && AtlasLogMusic.IsUnlocked(AtlasLogMusic.Find(AtlasLogMusic.ThemeId)) && AtlasLogMusic.UnlockedCount == 2);
        Check("the Credits song is listed as Boom Boom, locked until Credits plays it",
              AtlasLogMusic.Find(AtlasLogMusic.CreditsId).title == "Boom Boom" && !AtlasLogMusic.IsUnlocked(AtlasLogMusic.Find(AtlasLogMusic.CreditsId)));
        Check("a locked track reads ???", AtlasLogMusic.DisplayTitle(Ember) == "???");
        Check("worlds the loop cannot reach are not listed", AtlasLogMusic.ListedCount == 3 + 2 * WorldManager.LiveWorldCount - (WorldManager.Worlds[WorldManager.LiveWorldCount - 1].musicResource == "" ? 1 : 0));
    }

    static void Unlocking()
    {
        int total = AtlasLog.Total, found = AtlasLog.DiscoveredCount;
        Check("playing a locked track is refused", !AtlasLogMusicPlayer.Play(Ember.id) && !AtlasLogMusicPlayer.IsPlaying);

        AtlasLogMusic.HeardWorld(WorldManager.Worlds[3]);   // Ember
        Check("hearing a world's song unlocks its track", AtlasLogMusic.IsUnlocked(Ember) && AtlasLogMusic.DisplayTitle(Ember) == "Anvil Arpeggio");
        Check("... and only that track", !AtlasLogMusic.IsUnlocked(Frost) && AtlasLogMusic.UnlockedCount == 3);
        Check("... stored in the atlas log's own pref", PlayerPrefs.GetString(AtlasLog.PrefsKey).Contains(Ember.id));
        AtlasLog.Reload();
        Check("... and survives a reload", AtlasLogMusic.IsUnlocked(Ember));
        Check("tracks never count in the entry totals", AtlasLog.Total == total && AtlasLog.DiscoveredCount == found);

        var boss = AtlasLogMusic.Find(AtlasLogMusic.BossId("Ember"));
        Check("a boss theme is locked until its fight plays it", !AtlasLogMusic.IsUnlocked(boss));
        AtlasLogMusic.HeardBoss(WorldManager.Worlds[3]);
        Check("hearing the boss track unlocks it", AtlasLogMusic.IsUnlocked(boss));
        string before = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        float dust = PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey);
        Check("the first Credits visit unlocks Boom Boom and leaves the unlock reward pending (nothing paid yet)",
              AtlasLogMusic.HeardCredits() && AtlasLogMusic.IsUnlocked(AtlasLogMusic.Find(AtlasLogMusic.CreditsId))
              && PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey) == dust && AtlasLog.PendingIds().Contains(AtlasLogMusic.CreditsId));
        Check("a second Credits visit changes nothing",
              !AtlasLogMusic.HeardCredits() && PlayerPrefs.GetFloat(StarDustLedger.CurrencyKey) == dust);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, before);
        AtlasLog.Reload();
        AtlasLogMusic.HeardWorld(WorldManager.Worlds[3]);
        Check("hearing it again changes nothing", PlayerPrefs.GetString(AtlasLog.PrefsKey) == before);

        // a cloud restore / reset reaches it through the same key
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
        AtlasLog.OnExternalChange();
        Check("a reset atlas log locks them again", !AtlasLogMusic.IsUnlocked(Ember));

        DeveloperUnlocks.SetEnabled(true);
        Check("developer mode shows every track without writing", AtlasLogMusic.IsUnlocked(Frost) && PlayerPrefs.GetString(AtlasLog.PrefsKey) == "");
        AtlasLog.HearTrack(Frost.id);
        Check("... and records nothing", PlayerPrefs.GetString(AtlasLog.PrefsKey) == "");
        DeveloperUnlocks.SetEnabled(false);
        Check("turning it off brings the real set back", !AtlasLogMusic.IsUnlocked(Frost));
        AtlasLogMusic.HeardWorld(WorldManager.Worlds[3]);
        AtlasLogMusic.HeardBoss(WorldManager.Worlds[3]);
    }

    static void Tab(AtlasLogPanel panel)
    {
        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        var v = panel.Music;
        Check("the MUSIC tab opens its view and hides the grid", panel.MusicOpen && v.Active && !panel.AchievementsOpen);
        Check("one row per listed track", v.VisibleRows == AtlasLogMusic.ListedCount);
        int ei = v.RowIndexOf(Ember.id), fi = v.RowIndexOf(Frost.id);
        Check("an unlocked row shows its song and PLAY", v.RowTitle(ei).text == "Anvil Arpeggio" && v.RowChip(ei).text == "PLAY" && v.RowButton(ei).interactable);
        Check("a locked row shows ??? and cannot be tapped", v.RowTitle(fi).text == "???" && !v.RowButton(fi).interactable &&
              v.RowSub(fi).text == AtlasLogMusicView.LockedHint);
        Check("the header counts heard tracks", panel.Counter.text.StartsWith(AtlasLogMusic.UnlockedCount + " / " + AtlasLogMusic.ListedCount));
        Check("STOP is disabled while nothing plays", !v.StopButton.interactable);
        Check("the strip invites a tap", v.StripLine.text == AtlasLogMusicView.IdleLine);
    }

    static void Playback(AtlasLogPanel panel)
    {
        var v = panel.Music;
        var menuGo = new GameObject(AtlasLogMusic.MenuSourceName, typeof(AudioSource));
        var menu = menuGo.GetComponent<AudioSource>();
        int ei = v.RowIndexOf(Ember.id), fi = v.RowIndexOf(Frost.id);

        v.RowButton(fi).onClick.Invoke();
        Check("tapping a locked row does nothing", !AtlasLogMusicPlayer.IsPlaying);

        v.RowButton(ei).onClick.Invoke();
        Check("tapping an unlocked row plays it", AtlasLogMusicPlayer.NowPlaying == Ember.id);
        Check("the menu music is paused for it", AtlasLogMusicPlayer.DuckedSource == menu);
        Check("the row reads NOW PLAYING with a STOP chip and a red edge",
              v.RowSub(ei).text == "NOW PLAYING" && v.RowChip(ei).text == "STOP" && v.RowEdge(ei).color == AtlasLogUi.Select);
        Check("the strip names it and STOP is live", v.StripCount.text == "NOW PLAYING" && v.StripLine.text.Contains("Anvil Arpeggio") && v.StopButton.interactable);

        v.RowButton(ei).onClick.Invoke();
        Check("tapping it again stops it and gives the menu music back", !AtlasLogMusicPlayer.IsPlaying && !AtlasLogMusicPlayer.IsDucking);
        Check("the row goes back to PLAY", v.RowChip(ei).text == "PLAY" && v.RowSub(ei).text == Ember.kind);

        v.RowButton(ei).onClick.Invoke();
        v.StopButton.onClick.Invoke();
        Check("the strip's STOP button stops it", !AtlasLogMusicPlayer.IsPlaying && !AtlasLogMusicPlayer.IsDucking && !v.StopButton.interactable);

        // another track while one plays replaces it with a single duck
        AtlasLogMusic.HeardBoss(WorldManager.Worlds[3]);
        panel.Refresh();
        int bi = v.RowIndexOf(AtlasLogMusic.BossId("Ember"));
        v.RowButton(ei).onClick.Invoke();
        v.RowButton(bi).onClick.Invoke();
        Check("starting another track replaces the first, still one duck", AtlasLogMusicPlayer.NowPlaying == AtlasLogMusic.BossId("Ember") &&
              AtlasLogMusicPlayer.DuckedSource == menu && v.RowChip(ei).text == "PLAY" && v.RowChip(bi).text == "STOP");
        AtlasLogMusicPlayer.Stop();
        Object.DestroyImmediate(menuGo);
    }

    // The scene goes away with the MUSIC tab open (no Close, no Hide): the view
    // is still subscribed to the player's Changed, and the player's Stop on the
    // next scene load repaints it, so it must not touch the destroyed root (MissingReferenceException inside
    // SceneManager.sceneLoaded).
    static void LostScene(AtlasLogPanel panel)
    {
        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        Object.DestroyImmediate(panel.gameObject);
        string thrown = null;
        try { AtlasLogMusicPlayer.Stop(); }
        catch (System.Exception e) { thrown = e.GetType().Name; }
        Check("the player's Stop after the atlas log's scene is gone repaints nothing" + (thrown != null ? " (" + thrown + ")" : ""), thrown == null);
    }

    static void Leaving(AtlasLogPanel panel)
    {
        var v = panel.Music;
        var menuGo = new GameObject(AtlasLogMusic.MenuSourceName, typeof(AudioSource));
        int ei = v.RowIndexOf(Ember.id);

        v.RowButton(ei).onClick.Invoke();
        panel.ShowTab(0);
        panel.SkipAnimations();
        Check("leaving the tab stops the track and restores the menu music", !panel.MusicOpen && !AtlasLogMusicPlayer.IsPlaying && !AtlasLogMusicPlayer.IsDucking);

        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        v.RowButton(v.RowIndexOf(Ember.id)).onClick.Invoke();
        Check("playing again after coming back", AtlasLogMusicPlayer.IsPlaying && AtlasLogMusicPlayer.IsDucking);
        panel.Close();
        Check("closing the atlas log stops the track and restores the menu music", !AtlasLogMusicPlayer.IsPlaying && !AtlasLogMusicPlayer.IsDucking);
        panel.SkipAnimations();

        AtlasLogPanel.Open(AtlasLogUi.FindFont());
        panel.SkipAnimations();
        Check("the atlas log reopens on the entries, not the music", !panel.MusicOpen && panel.IsOpen);

        // back from the tab closes the atlas log (the track goes with it)
        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        v.RowButton(v.RowIndexOf(Ember.id)).onClick.Invoke();
        panel.Back();
        panel.SkipAnimations();
        Check("Back from the tab closes the atlas log and ends playback", !panel.IsOpen && !AtlasLogMusicPlayer.IsPlaying && !AtlasLogMusicPlayer.IsDucking);
        AtlasLogPanel.Open(AtlasLogUi.FindFont());
        panel.SkipAnimations();
        Object.DestroyImmediate(menuGo);
    }

    // The atlas log's own song: plays while the atlas log is open (menu theme paused), a preview takes over
    // and gives it back, closing hands the menu theme back.
    static void Theme(AtlasLogPanel panel)
    {
        var menuGo = new GameObject(AtlasLogMusic.MenuSourceName, typeof(AudioSource));
        var menu = menuGo.GetComponent<AudioSource>();
        AtlasLogTheme.Testing = true;
        AtlasLogTheme.Play = src => { };
        try
        {
            panel.Close();
            panel.SkipAnimations();
            Check("closed atlas log: no atlas log song", !AtlasLogTheme.IsOpen && AtlasLogTheme.Source == null);
            AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            var song = AtlasLogTheme.Source;
            Check("opening the atlas log starts its looping song and pauses the menu theme",
                  AtlasLogTheme.IsOpen && song != null && song.loop && song.clip == Resources.Load<AudioClip>(AtlasLogMusic.ThemeResource)
                  && AtlasLogTheme.PausedMenu == menu);

            panel.ShowTab(AtlasLogPanel.MusicTab);
            panel.SkipAnimations();
            var v = panel.Music;
            Check("the atlas log song is listed, always unlocked",
                  v.RowIndexOf(AtlasLogMusic.ThemeId) >= 0 && v.RowTitle(v.RowIndexOf(AtlasLogMusic.ThemeId)).text == "Night Calm");
            v.RowButton(v.RowIndexOf(Ember.id)).onClick.Invoke();
            Check("a preview suspends the atlas log song", AtlasLogTheme.IsSuspended && AtlasLogTheme.IsOpen && AtlasLogTheme.PausedMenu == menu);
            v.StopButton.onClick.Invoke();
            Check("stopping the preview brings the atlas log song back, not the menu theme",
                  !AtlasLogTheme.IsSuspended && AtlasLogTheme.IsOpen && AtlasLogTheme.Source == song && AtlasLogTheme.PausedMenu == menu);
            v.RowButton(v.RowIndexOf(Ember.id)).onClick.Invoke();
            panel.Close();
            Check("closing the atlas log ends the song (preview too) and releases the menu theme",
                  !AtlasLogTheme.IsOpen && !AtlasLogTheme.IsSuspended && AtlasLogTheme.PausedMenu == null && !AtlasLogMusicPlayer.IsPlaying);
            panel.SkipAnimations();
            AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
        }
        finally
        {
            AtlasLogTheme.Reset();
            Object.DestroyImmediate(menuGo);
        }
    }

    static void Volume(AtlasLogPanel panel)
    {
        // the default gain is the music bus (SoundSettings): the MUSIC toggle times the music slider
        SoundSettings.SetMusicOn(true);
        SoundSettings.SetMusicVolume(.5f);
        Check("the default gain follows the music slider (SoundSettings.MusicGain)", Mathf.Abs(AtlasLogMusicPlayer.Gain() - .5f) < .001f);
        SoundSettings.SetMusicOn(false);
        Check("the default gain is 0 with MUSIC off", AtlasLogMusicPlayer.Gain() == 0f);
        SoundSettings.SetMusicOn(true);
        SoundSettings.SetMusicVolume(1f);

        float level = 1f;
        AtlasLogMusicPlayer.Gain = () => level;
        Check("full music gain plays at the base volume", Mathf.Abs(AtlasLogMusicPlayer.CurrentVolume - AtlasLogMusicPlayer.BaseVolume) < .001f);
        level = 0f;
        Check("a music gain of 0 (Music off) silences it", AtlasLogMusicPlayer.CurrentVolume == 0f);
        level = .5f;
        Check("half gain halves it", Mathf.Abs(AtlasLogMusicPlayer.CurrentVolume - AtlasLogMusicPlayer.BaseVolume * .5f) < .001f);
    }

    static void Layouts(AtlasLogPanel panel)
    {
        panel.ShowTab(AtlasLogPanel.MusicTab);
        panel.SkipAnimations();
        var v = panel.Music;
        foreach (var safe in Safes)
        {
            panel.ApplyLayout(safe);
            Canvas.ForceUpdateCanvases();
            bool inside = true;
            for (int i = 0; i < v.VisibleRows; i++)
            {
                var rt = v.RowRect(i);
                inside &= rt.sizeDelta.x <= v.ListRect.width && rt.sizeDelta.y >= 96f;
            }
            bool padded = v.VisibleRows > 0;
            for (int i = 0; i < v.VisibleRows; i++)
            {
                var rt = v.RowRect(i);
                float hw = rt.sizeDelta.x * .5f, hh = rt.sizeDelta.y * .5f;
                foreach (var t in new[] { v.RowTitle(i), v.RowSub(i) })
                {
                    var r = Local(t.rectTransform);
                    padded &= r.xMin >= -hw + AtlasLogMusicView.InsetX - .01f
                           && r.yMax <= hh - AtlasLogMusicView.InsetY + .01f
                           && r.yMin >= -hh + AtlasLogMusicView.InsetY - .01f;
                }
                padded &= Local(v.RowTitle(i).rectTransform).xMax <= hw - AtlasLogMusicView.InsetX + .01f;
                padded &= rt.sizeDelta.y >= 96f;
            }
            Check("row text keeps >= " + AtlasLogMusicView.PadX + " units off the card border horizontally and >= " + AtlasLogMusicView.PadY + " vertically at " + safe.width + "x" + safe.height, padded);
            {
                float hw = v.StripRectLocal.width * .5f, hh = v.StripRectLocal.height * .5f;
                var c = Local(v.StripCount.rectTransform); var ln = Local(v.StripLine.rectTransform);
                Check("strip text keeps its inset off the card border",
                    c.xMin >= -hw + AtlasLogMusicView.InsetX - .01f && ln.xMin >= -hw + AtlasLogMusicView.InsetX - .01f
                    && c.yMax <= hh - AtlasLogMusicView.InsetY + .01f && ln.yMin >= -hh + AtlasLogMusicView.InsetY - .01f);
            }
            Check("rows fit the list width and are >= 96 units tall at " + safe.width + "x" + safe.height, inside);
            Check("the strip sits above the list", v.StripRectLocal.yMin >= v.ListRect.yMax);
            Check("the content is tall enough for every row", v.ContentHeight >= v.VisibleRows * AtlasLogMusicView.RowHeight);
        }
        panel.ApplyLayout(Safes[0]);
    }

    // A child laid out with AtlasLogUi.Place (centre anchors) as a rect in its parent's space.
    static Rect Local(RectTransform rt)
    {
        return new Rect(rt.anchoredPosition - rt.sizeDelta * .5f, rt.sizeDelta);
    }
}
