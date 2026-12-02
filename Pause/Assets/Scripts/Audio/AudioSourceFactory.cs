using UnityEngine;

// The AudioSource setup the code-made players share (PewSound, AttackAudio, GateAudio, IntroAudio, EnemyDeathAudio, CombatAudio,
// ColdOpenAudio). Every one of them plays plain 2D sounds through sources it adds to its own DontDestroyOnLoad host, so the setup is
// the same everywhere: no play on awake, fully 2D (spatialBlend 0), not looping unless asked. Each caller still owns its host, its
// pool, its round-robin cursor and everything about what and how it plays.
public static class AudioSourceFactory
{
    // A new 2D source on `host`. `ignoreListenerPause` is only set when true (ColdOpen keeps playing under AudioListener.pause).
    public static AudioSource Add(GameObject host, bool loop = false, bool ignoreListenerPause = false)
    {
        var s = host.AddComponent<AudioSource>();
        s.playOnAwake = false; s.spatialBlend = 0f; s.loop = loop;
        if (ignoreListenerPause) s.ignoreListenerPause = true;
        return s;
    }

    // `host` itself, first made (named `name`, kept across scene loads) when it is missing.
    public static GameObject Host(ref GameObject host, string name)
    {
        if (host == null)
        {
            host = new GameObject(name);
            Object.DontDestroyOnLoad(host);
        }
        return host;
    }

    // A fresh host named `name`, kept across scene loads, holding `count` one-shot sources (in index order).
    public static AudioSource[] Pool(string name, int count)
    {
        var host = new GameObject(name);
        Object.DontDestroyOnLoad(host);
        var voices = new AudioSource[count];
        for (int i = 0; i < count; i++) voices[i] = Add(host);
        return voices;
    }

    // A free voice, else the oldest round-robin (`cursor` steps on first, then that voice is reused).
    public static AudioSource FreeOrNext(AudioSource[] voices, ref int cursor)
    {
        for (int i = 0; i < voices.Length; i++) if (!voices[i].isPlaying) return voices[i];
        cursor = (cursor + 1) % voices.Length;
        return voices[cursor];
    }
}
