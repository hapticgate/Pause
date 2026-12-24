using UnityEngine;

// THE CHEST / VAULT OPENING SOUND (user, 2026-12-22: "a custom celebration sound for chests opening that can be gamified"): one authored clip
// per box, synced to DroneChestOpening's timeline -- the knocks and muffled growl of something inside (ChestMonster's thump table), the crack and break
// (the clip's CrackAt second), a warm shimmer / mallet tail. The vault's is deeper, longer and carries a fanfare swell; a RARE or better
// reward adds a sparkle layer over the burst. Source: Audio/ChestOpenSrc~/build_chest_open_sounds.py (seeded, mono 44.1 kHz).
// Plays on pooled sources, so it follows the SFX setting and ignores Time.timeScale (the opening runs on unscaled time).
public static class ChestOpenAudio
{
    public const string Folder = "Audio/ChestOpen/";
    public const string Chest = "chest_open", Vault = "vault_open", Sparkle = "sparkle_rare";
    public const float ChestGain = .9f, VaultGain = 1f, SparkleGain = .8f;   // (the clips are levelled; the vault is 2 dB louder in the file)
    public const int Voices = 4;

    public static int Played { get; private set; }
    public static int SparklesPlayed { get; private set; }
    static AudioSource[] voices;
    static int cursor;

    public static string ClipName(PickSource source) { return source == PickSource.BossVault ? Vault : Chest; }
    public static AudioClip Load(string name) { return Resources.Load<AudioClip>(Folder + name); }

    // The opening begins: its clip, and (a rare-or-better reward) the sparkle layer scheduled over the burst at `burstAt` seconds.
    public static void Play(PickSource source, bool rare, float burstAt)
    {
        var clip = Load(ClipName(source));
        if (clip == null) return;
        Played++;
        if (rare) SparklesPlayed++;
        if (!Application.isPlaying || SoundSettings.SfxGain <= 0f) return;
        if (voices == null) voices = AudioSourceFactory.Pool("~ChestOpenAudio", Voices);
        var v = AudioSourceFactory.FreeOrNext(voices, ref cursor);
        v.Stop(); v.clip = clip; v.pitch = 1f; v.volume = (source == PickSource.BossVault ? VaultGain : ChestGain) * SoundSettings.SfxGain;
        v.Play();
        if (!rare) return;
        var spark = Load(Sparkle);
        if (spark == null) return;
        var s = AudioSourceFactory.FreeOrNext(voices, ref cursor);
        s.Stop(); s.clip = spark; s.pitch = 1f; s.volume = SparkleGain * SoundSettings.SfxGain;
        s.PlayScheduled(AudioSettings.dspTime + Mathf.Max(0f, burstAt));
    }

    // The opening ended early (a tap after the no-skip window, or the ship died): its clip and a pending sparkle stop with it.
    public static void StopAll()
    {
        if (voices == null) return;
        for (int i = 0; i < voices.Length; i++) if (voices[i] != null) voices[i].Stop();
    }

    // A chest breaking open in flight holds with the paused world.
    static bool paused;
    public static void SetPaused(bool on)
    {
        if (on == paused || voices == null) return;
        paused = on;
        for (int i = 0; i < voices.Length; i++) if (voices[i] != null) { if (on) voices[i].Pause(); else voices[i].UnPause(); }
    }

    public static void ResetCounts() { Played = 0; SparklesPlayed = 0; }
}
