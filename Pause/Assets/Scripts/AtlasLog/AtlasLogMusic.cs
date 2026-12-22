using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// One music track the atlas log MUSIC tab can list and play.
public sealed class AtlasLogTrack
{
    public readonly string id;        // "music_menu", "music_world_ember", "music_boss_ember"
    public readonly string title;     // shown once heard
    public readonly string kind;      // "MENU THEME", "WORLD THEME", "BOSS THEME"
    public readonly string resource;  // Resources path, or null for the menu theme (taken from the home scene)
    public readonly int world;        // WorldManager index, -1 for the menu theme

    public AtlasLogTrack(string id, string title, string kind, string resource, int world)
    {
        this.id = id; this.title = title; this.kind = kind; this.resource = resource; this.world = world;
    }
}

// The atlas log's music list and its unlock rule.
//
// A track unlocks the first time it plays in a real run: a world's song when WorldMusic starts it (WorldMusic.Apply), a boss
// theme when its fight starts (WorldMusic.BeginBoss). The menu theme is always unlocked. Persistence and cloud sync ride on
// AtlasLog.PrefsKey (AtlasLog.HearTrack / IsTrackHeard); the tutorial never counts, developer mode shows everything. Worlds the
// loop cannot reach yet are not listed.
public static class AtlasLogMusic
{
    public const string MenuId = "music_menu";
    public const string CreditsId = "music_credits";
    public const string ThemeId = "music_codex";
    public const string ThemeResource = "AtlasLogMusic/codex_night_calm";
    public const string LockedTitle = "???";
    // Where the menu theme lives: the home scene's own source (the wav is not under Resources).
    public const string MenuSourceName = "MainMenuMusic";

    // Song names, index-aligned with WorldManager.Worlds (see the comments in WorldMusic).
    static readonly string[] WorldSongs =
    {
        "Neon Solitude", "Frozen Pulse", "Jungle Night Pulse", "Anvil Arpeggio",
        "Deep Sonar Ping", "Static Storm", "Dune Circuit", "Ascent Protocol",
    };

    static List<AtlasLogTrack> all;

    // Tests that flip WorldManager.SpireEnabled: the list is built again.
    public static void ResetForTests() { all = null; }
    static int builtVersion = -1;   // WorldManager.SpireVersion when `all` was built (a switch flip after first use rebuilds it)

    public static List<AtlasLogTrack> All
    {
        get { if (all == null || builtVersion != WorldManager.SpireVersion) { builtVersion = WorldManager.SpireVersion; all = Build(); } return all; }
    }

    static List<AtlasLogTrack> Build()
    {
        var list = new List<AtlasLogTrack>
        {
            new AtlasLogTrack(MenuId, "Main Menu", "MENU THEME", null, -1),
            // The Credits song; unlocks when the Credits scene starts it (MenuMusic).
            new AtlasLogTrack(CreditsId, "Boom Boom", "CREDITS THEME", MenuMusic.CreditsSong, -1),
            // The atlas log's own song: plays whenever the atlas log is open (AtlasLogTheme), so it is always unlocked.
            new AtlasLogTrack(ThemeId, "Night Calm", "ATLAS LOG THEME", ThemeResource, -1),
        };
        var worlds = WorldManager.Worlds;
        int listed = WorldManager.LiveWorldCount;   // (a world the loop cannot reach yet is not listed)
        for (int i = 0; i < worlds.Length && i < listed; i++)
        {
            string name = worlds[i].displayName;
            if (string.IsNullOrEmpty(worlds[i].musicResource)) continue;
            list.Add(new AtlasLogTrack(WorldId(name), i < WorldSongs.Length ? WorldSongs[i] : name,
                                    name.ToUpperInvariant() + " THEME", worlds[i].musicResource, i));
        }
        for (int i = 0; i < worlds.Length && i < listed; i++)
        {
            string name = worlds[i].displayName;
            list.Add(new AtlasLogTrack(BossId(name), name + " Boss", name.ToUpperInvariant() + " BOSS",
                                    WorldMusic.BossResourcePrefix + name, i));
        }
        return list;
    }

    public static string WorldId(string displayName) { return "music_world_" + displayName.ToLowerInvariant(); }
    public static string BossId(string displayName) { return "music_boss_" + displayName.ToLowerInvariant(); }

    public static AtlasLogTrack Find(string id)
    {
        foreach (var t in All) if (t.id == id) return t;
        return null;
    }

    public static bool IsListed(AtlasLogTrack t)
    {
        if (t == null) return false;
        return true;
    }

    public static bool IsUnlocked(AtlasLogTrack t)
    {
        if (t == null) return false;
        return t.id == MenuId || t.id == ThemeId || AtlasLog.IsTrackHeard(t.id);
    }

    public static string DisplayTitle(AtlasLogTrack t) { return IsUnlocked(t) ? t.title : LockedTitle; }

    public static int ListedCount
    {
        get { int n = 0; foreach (var t in All) if (IsListed(t)) n++; return n; }
    }

    public static int UnlockedCount
    {
        get { int n = 0; foreach (var t in All) if (IsListed(t) && IsUnlocked(t)) n++; return n; }
    }

    // ---- gameplay hooks (WorldMusic) ----

    // The Credits scene started its song. The first time (a real profile, not the tutorial or developer
    // mode) it also leaves UnlockReward star dust pending for COLLECT in the Atlas Log and raises the "NEW ATLAS LOG ENTRY" toast;
    // the heard flag in AtlasLog.PrefsKey makes that once per profile. Returns true on that first time.
    public static bool HeardCredits()
    {
        if (!AtlasLog.HearTrack(CreditsId)) return false;
        // HearTrack left AtlasLogPayout.Track (= UnlockReward) pending: COLLECT pays it through the paid list.
        PrefsSaver.SaveNow();
        if (Application.isPlaying) AtlasLogToast.Announce(AtlasLogToast.EntryHeading, Find(CreditsId).title, null);
        return true;
    }

    // The world's own song started playing.
    public static void HeardWorld(WorldTheme theme)
    {
        if (theme == null || string.IsNullOrEmpty(theme.musicResource)) return;
        AtlasLog.HearTrack(WorldId(theme.displayName));
    }

    // The boss's own track started playing (not the pitched world-song fallback).
    public static void HeardBoss(WorldTheme theme)
    {
        if (theme == null) return;
        AtlasLog.HearTrack(BossId(theme.displayName));
    }
}

// The atlas log's own song. While the atlas log overlay is open (it lives inside the
// home scene) the menu theme is paused and "Night Calm" loops; closing the codex
// gives the menu theme back where it left off. A MUSIC-tab preview suspends it
// (AtlasLogMusicPlayer.Play) and its Stop brings it back while the atlas log is still
// open. The source is registered as music, so the MUSIC toggle/slider apply.
// It only plays in a running game (edit-mode tests open the panel without audio)
// unless a test sets Testing.
public static class AtlasLogTheme
{
    public const string SourceName = "AtlasLogTheme";

    public static bool Testing;
    public static Action<AudioSource> Play = src => src.Play();

    static AudioSource source;
    static AudioSource menu;       // the menu source this theme paused
    static bool open, suspended;
    static bool hooked;

    public static bool IsOpen { get { return open; } }
    public static bool IsSuspended { get { return suspended; } }
    public static AudioSource Source { get { return source; } }
    public static AudioSource PausedMenu { get { return menu; } }

    public static void Reset()
    {
        Close();
        Testing = false;
        Play = src => src.Play();
    }

    public static void Open()
    {
        if (open || (!Application.isPlaying && !Testing)) return;
        var clip = Resources.Load<AudioClip>(AtlasLogMusic.ThemeResource);
        if (clip == null) return;
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (s, m) => { source = null; menu = null; open = false; suspended = false; };
        }
        open = true;
        suspended = false;
        var go = GameObject.Find(AtlasLogMusic.MenuSourceName);
        var m = go != null ? go.GetComponent<AudioSource>() : null;
        if (m != null && (Testing || m.isPlaying)) { m.Pause(); menu = m; }
        if (source == null)
        {
            var host = new GameObject(SourceName);
            source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            SoundSettings.MarkMusic(source);
            SoundSettings.RegisterMusic(source);
        }
        Play(source);
    }

    // A MUSIC-tab preview takes over.
    public static void Suspend()
    {
        if (!open || suspended) return;
        suspended = true;
        if (source != null) source.Pause();
    }

    // The preview ended; the atlas log is still open.
    public static void Resume()
    {
        if (!open || !suspended) return;
        suspended = false;
        if (source != null) source.UnPause();
    }

    public static void Close()
    {
        if (source != null) UnityEngine.Object.Destroy(source.gameObject);
        source = null;
        if (menu != null) menu.UnPause();
        menu = null;
        open = false;
        suspended = false;
    }
}

// Plays atlas log tracks and gets the menu music out of the way.
//
// While a track plays, the home scene's menu music source is paused; leaving (Stop, the atlas log closing, a scene change)
// un-pauses it. Only a source this class paused is ever resumed.
//
// Volume: BaseVolume x Gain(), the music bus (SoundSettings.MusicGain). The source is marked as music
// (SoundSettings.MarkMusic) so the effects gain does not apply; Tick() re-reads Gain every frame, so a slider takes effect at once.
public static class AtlasLogMusicPlayer
{
    public const float BaseVolume = .8f;

    // Tests: track the state without touching real audio devices.
    public static bool Simulate;
    // Music gain 0..1 (see the integration note above).
    public static Func<float> Gain = () => SoundSettings.MusicGain;
    // Raised whenever the playing track changes or ends, so the open view repaints.
    public static event Action Changed;
    // Raised when a real AudioSource is created (already marked as music).
    public static event Action<AudioSource> Created;

    static AudioSource source;
    static AudioSource ducked;
    static string nowPlaying;
    static bool hooked;

    public static string NowPlaying { get { return nowPlaying; } }
    public static bool IsPlaying { get { return nowPlaying != null; } }
    public static AudioSource Source { get { return source; } }
    public static AudioSource DuckedSource { get { return ducked; } }
    public static bool IsDucking { get { return ducked != null; } }
    public static float CurrentVolume { get { return source != null ? source.volume : BaseVolume * Mathf.Clamp01(Gain()); } }

    // True when the track can be started right now (unlocked and its clip is available).
    public static bool CanPlay(AtlasLogTrack t)
    {
        return t != null && AtlasLogMusic.IsUnlocked(t) && (Simulate || Resolve(t) != null);
    }

    static AudioClip Resolve(AtlasLogTrack t)
    {
        if (t.resource != null) return Resources.Load<AudioClip>(t.resource);
        var go = GameObject.Find(AtlasLogMusic.MenuSourceName);
        var menu = go != null ? go.GetComponent<AudioSource>() : null;
        return menu != null ? menu.clip : null;
    }

    // Starts the track (replacing any other). Returns false for a locked track or a missing clip.
    public static bool Play(string id)
    {
        var t = AtlasLogMusic.Find(id);
        if (!CanPlay(t)) return false;
        var clip = Simulate ? null : Resolve(t);

        Hook();
        Duck();
        AtlasLogTheme.Suspend();
        nowPlaying = id;
        if (!Simulate)
        {
            if (source == null)
            {
                var go = new GameObject("~AtlasLogMusic");
                UnityEngine.Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                SoundSettings.MarkMusic(source);
                var created = Created;
                if (created != null) created(source);
            }
            source.Stop();
            source.clip = clip;
            source.loop = false;
            source.volume = BaseVolume * Mathf.Clamp01(Gain());
            source.time = 0f;
            source.Play();
        }
        Raise();
        return true;
    }

    // Stops the track and gives the menu music back. Safe to call any time.
    public static void Stop()
    {
        bool was = nowPlaying != null;
        nowPlaying = null;
        if (source != null) source.Stop();
        Unduck();
        AtlasLogTheme.Resume();
        if (was) Raise();
    }

    // Per frame while the MUSIC tab is open: follows the music gain, notices a track that ran out.
    public static void Tick()
    {
        if (nowPlaying == null) return;
        if (source != null)
        {
            source.volume = BaseVolume * Mathf.Clamp01(Gain());
            if (!Simulate && !source.isPlaying) Stop();
        }
    }

    static void Duck()
    {
        if (ducked != null) return;
        var go = GameObject.Find(AtlasLogMusic.MenuSourceName);
        var menu = go != null ? go.GetComponent<AudioSource>() : null;
        if (menu == null) return;
        if (!Simulate && !menu.isPlaying) return;   // nothing to pause; never un-pause a source we did not pause
        menu.Pause();
        ducked = menu;
    }

    static void Unduck()
    {
        if (ducked == null) return;
        if (!Simulate) ducked.UnPause();
        ducked = null;
    }

    static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += (s, m) => { if (nowPlaying != null || ducked != null) Stop(); };
    }

    static void Raise()
    {
        var h = Changed;
        if (h != null) h();
    }
}
