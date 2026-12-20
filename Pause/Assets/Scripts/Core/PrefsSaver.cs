using UnityEngine;

// Batches PlayerPrefs.Save().
//
// Save() rewrites the whole prefs file (a plist on iOS, an XML file on
// Android), and achievement counters used to call it on every kill and every
// star pickup -- dozens of disk writes a minute in a busy run. Frequent
// counters now just MarkDirty(); the file is written at most once every
// SaveInterval seconds, plus immediately when the app is backgrounded or
// quit and whenever a caller has something that must not be lost (a purchase,
// the end of a run) and calls SaveNow().
public static class PrefsSaver
{
    public const float SaveInterval = 10f;
    // While the world is moving (a run in flight) a save is held back: the disk write is a main-thread hitch. It goes out when the
    // world freezes (pause, pick popup, level end, menus), or at the latest after this many seconds.
    public const float FlightCeiling = 60f;

    static bool dirty;
    static float lastSaveAt;

    public static bool Dirty { get { return dirty; } }

    // Number of real PlayerPrefs.Save() calls made through here. Lets the
    // tests prove a path saved without being able to observe the disk.
    public static int SaveCount { get; private set; }

    public static void MarkDirty()
    {
        dirty = true;
    }

    public static void SaveNow()
    {
        // Achievement progress reports are batched the same way (AchievementSync).
        AchievementSync.FlushReports();
        PlayerPrefs.Save();
        dirty = false;
        lastSaveAt = Time.unscaledTime;
        SaveCount++;
    }

    // Saves only if something is pending and the last save was long enough
    // ago. Returns true when it actually wrote.
    public static bool SaveIfDue(float now, bool worldFrozen = true)
    {
        if (!dirty) return false;
        float since = now - lastSaveAt;
        if (since < SaveInterval) return false;
        if (!worldFrozen && since < FlightCeiling) return false;
        SaveNow();
        lastSaveAt = now;
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Object.FindFirstObjectByType<PrefsSaverRunner>() != null) return;
        var go = new GameObject("~PrefsSaver");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<PrefsSaverRunner>();
    }
}
