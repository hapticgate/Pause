using System;
using System.Collections.Generic;
using UnityEngine;

// One store's leaderboard backend.
//
//   Android -> Google Play Games Services v2 (PlayGamesLeaderboards)
//   iOS     -> Game Center (GameCenterLeaderboards)
//   others  -> NullLeaderboards (editor, Mac, ...): never available
//   tests   -> FakeLeaderboards
//
// Every board id passed in here is the PLATFORM id (already resolved from the
// logical id by LeaderboardBoards). Callbacks arrive on the main thread and
// are always called exactly once, also on failure.
public interface ILeaderboardPlatform
{
    string PlatformName { get; }

    // The store exists on this device/build at all. False -> nothing works.
    bool IsAvailable { get; }

    bool IsSignedIn { get; }

    // Interactive sign-in (may show the store's UI).
    void SignIn(Action<bool> done);

    // `tag` is the run's start ship, start and end hearts (LeaderboardRunTag), kept with
    // the score where the store allows it (Play Games score tag); may be empty.
    void Submit(string boardId, long score, string tag, Action<bool> done);

    void LoadTopScores(string boardId, LeaderboardTimeScope timeScope, int count, Action<LeaderboardPage> done);

    void LoadPlayerCentered(string boardId, int count, Action<LeaderboardPage> done);

    // The signed-in player's own entry (page.player); entries may be empty.
    void LoadPlayerScore(string boardId, Action<LeaderboardPage> done);

    // The store's own leaderboard screen; null boardId -> all boards.
    void ShowNativeUI(string boardId);
}

public enum LeaderboardTimeScope { Today, Week, AllTime }

public enum LeaderboardStatus
{
    Ok,
    NotSignedIn,
    Unavailable,   // no store on this device/build
    Error,         // offline, misconfigured board, store error
}

[Serializable]
public struct LeaderboardEntry
{
    public int rank;            // 1-based; 0 or less = unranked
    public string playerId;
    public string playerName;
    public long value;
    public bool isLocalPlayer;
    // The ship the run started with and the hearts it started with, read from
    // the score's tag (LeaderboardRunTag). 0 = unknown (an old entry, a store
    // without tags, a tag we can't read): the row shows nothing for it.
    public int startShip;
    public int startHearts;
    // The skin the ship wore, from the tag (k part); 0 = the default skin (also an older tag).
    public int startSkin;
    // The hearts the run finished with (0 = died); only meaningful when hasEnd.
    public bool hasEnd;
    public int endHearts;
    // The pauses the run finished with, from the tag; only meaningful when hasPauses
    // (an older tag has none: the row shows nothing, never a 0).
    public bool hasPauses;
    public int pauses;
    // The Boosted board's columns, from the score tag (d, w, u fields); only meaningful when hasRunStats.
    // No tag (an older score, a store without tags such as Game Center) leaves them blank.
    public bool hasRunStats;
    public long starDustHundredths;
    public int worlds;
    public int powerUps;
    // The run's own score, from the tag's r field (normal boards): the main leaderboard's SCORE cell on the dust and
    // worlds boards. Only meaningful when hasScore; without it the cell is a dash.
    public bool hasScore;
    public long runScore;
    // The shared board's platform mark: "android", "ios" or empty (native boards, older rows: no mark).
    public string platform;
    // The shared board's season tag: the season that wrote the row (1, 2 ...). 0 = no tag (native boards).
    // The panel marks a row from a past season (S1) so a player who never played this season keeps a labelled score.
    public int season;
    // The shared board's document time (`updatedAt`, epoch ms): when the row's best was last set. 0 = unknown (native
    // boards, older rows). The panel shows it as an age chip on the run line (LeaderboardAge).
    public long updatedAtMs;
    // The shared board's last login of the player (`lastSeen`, epoch ms): the game bumps it on launch / sign-in / resume
    // (SharedLeaderboardService.TouchLastSeen). 0 = the row has none (a player on an older build, a row not touched yet).
    public long lastSeenMs;
    // The time the board shows as "SEEN ...": the last login, else (a row without one) when the row was last updated.
    public long ActivityMs { get { return lastSeenMs > 0 ? lastSeenMs : updatedAtMs; } }
    // The shared board's lifetime rounds played on the row's table (`rounds`); only meaningful when hasRounds (a row
    // written before the field, a native board, an older cached page: none, shown as a dash).
    public bool hasRounds;
    public int rounds;
    // The shared board's highest run LEVEL (the HUD's LV) the player reached (`level`); 0 = unknown (a row written before the field, a
    // native board, an older cached page: shown as a dash).
    public int level;
}

public sealed class LeaderboardPage
{
    public LeaderboardStatus status;
    public readonly List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    public bool hasPlayer;
    public LeaderboardEntry player;

    public bool Ok { get { return status == LeaderboardStatus.Ok; } }

    public static LeaderboardPage Failed(LeaderboardStatus status)
    {
        return new LeaderboardPage { status = status };
    }
}

public static class LeaderboardPlatforms
{
    // Same choice as PlayerAccounts.CreateForPlatform.
    public static ILeaderboardPlatform CreateForPlatform()
    {
        switch (Application.platform)
        {
            case RuntimePlatform.Android: return new PlayGamesLeaderboards();
            case RuntimePlatform.IPhonePlayer: return new GameCenterLeaderboards();
            default: return new NullLeaderboards();
        }
    }
}
