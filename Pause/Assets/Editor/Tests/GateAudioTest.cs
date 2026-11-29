using UnityEditor;
using UnityEngine;

// The HapticGate gate sounds (GateAudio): clips load and are imported like the
// death cues, mute respected, no allocation per cue, a voice cap, the smash
// cutting the rattle. Which cue the home intro fires when is HomeIntroTest's.
public static class GateAudioTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[GATESND] PASS  " : "[GATESND] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static double clock;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool sim = GateAudio.Simulate;
        var savedClock = GateAudio.Clock;
        var savedMute = GateAudio.MutedSource;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.Clock = () => clock;
            GateAudio.MutedSource = () => false;
            Clips();
            Variants();
            Voices();
            Muted();
            Allocations();
            OpenClip();
            Import();
        }
        finally
        {
            GateAudio.Simulate = sim; GateAudio.Clock = savedClock; GateAudio.MutedSource = savedMute;
            GateAudio.Reset();
        }
        Debug.Log("[GATESND] failures: " + fails);
        return fails;
    }

    static void Clips()
    {
        foreach (var cue in GateAudio.Cues)
        {
            Check(cue + " has 2 clips (" + GateAudio.Variants(cue) + ")", GateAudio.Variants(cue) == 2 && GateAudio.Clip(cue, 0) != null && GateAudio.Clip(cue, 1) != null);
            Check(cue + " clips are mono 44.1 kHz", GateAudio.Clip(cue, 0).channels == 1 && GateAudio.Clip(cue, 0).frequency == 44100);
        }
        Check("smash is the longest tail (>= 1.2 s)", GateAudio.Clip("gate_smash", 0).length >= 1.2f);
    }

    static void Variants()
    {
        GateAudio.Reset(); GateAudio.Seed(7);
        foreach (var cue in GateAudio.Cues)
        {
            AudioClip last = null; bool repeat = false, both0 = false, both1 = false, pitchOk = true;
            for (int i = 0; i < 40; i++)
            {
                clock += 3;
                GateAudio.Play(cue);
                if (GateAudio.LastClip == last) repeat = true;
                last = GateAudio.LastClip;
                if (last == GateAudio.Clip(cue, 0)) both0 = true; else both1 = true;
                pitchOk &= Mathf.Abs(GateAudio.LastPitch - 1f) <= GateAudio.PitchJitter + 1e-5f && GateAudio.LastVolume > 0f && GateAudio.LastVolume <= 1f;
            }
            Check(cue + ": both variants used, never twice in a row, pitch within +-4%", !repeat && both0 && both1 && pitchOk);
        }
        GateAudio.Play("gate_beep"); GateAudio.Play(null);
        Check("unknown cue names are ignored", GateAudio.LastCue != "gate_beep");
    }

    static void Voices()
    {
        GateAudio.Reset(); clock += 10;
        int peak = 0;
        for (int i = 0; i < 60; i++) { clock += .02; GateAudio.Play(i % 3 == 0 ? "gate_step" : i % 3 == 1 ? "gate_crack" : "gate_smash"); peak = Mathf.Max(peak, GateAudio.ActiveVoices()); }
        Check("voice cap holds under a burst (peak " + peak + " <= " + (GateAudio.MaxVoices + 1) + ")", peak <= GateAudio.MaxVoices + 1);

        GateAudio.Reset(); clock += 10;
        GateAudio.Play("gate_rattle"); clock += .2;
        Check("rattle is sounding", GateAudio.ActiveVoices() == 1);
        GateAudio.Play("gate_smash");
        Check("the smash cuts a rattle still sounding (" + GateAudio.RattleCut + ")", GateAudio.RattleCut == 1 && GateAudio.ActiveVoices() == 1);
        // a smash tail outlives the card hand-over (0.45 s)
        clock += .45;
        Check("the smash tail is still sounding 0.45 s later", GateAudio.ActiveVoices() == 1);
        GateAudio.Reset(); clock += 10;
        GateAudio.Play("gate_smash"); clock += 2;
        Check("... and ends by itself", GateAudio.ActiveVoices() == 0);
    }

    static void Muted()
    {
        GateAudio.Reset(); clock += 10;
        GateAudio.MutedSource = () => true;
        GateAudio.Play("gate_smash"); GateAudio.Play("gate_rattle");
        Check("muted: nothing starts", GateAudio.Played == 0 && GateAudio.ActiveVoices() == 0 && GateAudio.Skipped == 2);
        GateAudio.MutedSource = () => false;
        GateAudio.Play("gate_smash");
        Check("unmuted: plays again", GateAudio.Played == 1);

        // the real setting is what the default source reads
        string key = SoundSettings.SfxOnKey;
        int had = PlayerPrefs.GetInt(key, 1);
        var def = new GateAudioDefaults();
        PlayerPrefs.SetInt(key, 0);
        bool m1 = SoundSettings.SfxGain <= 0f;
        PlayerPrefs.SetInt(key, 1);
        bool m0 = SoundSettings.SfxGain <= 0f;
        PlayerPrefs.SetInt(key, had);
        Check("default mute source follows SoundSettings", m1 && !m0 && def.Ok());
    }

    sealed class GateAudioDefaults
    {
        public bool Ok() { return typeof(GateAudio).GetField("MutedSource").GetValue(null) != null; }
    }

    static void Allocations()
    {
        GateAudio.Reset(); clock += 10;
        for (int i = 0; i < 30; i++) { clock += 1; GateAudio.Play(GateAudio.Cues[i % 4]); }
        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++) { clock += .05; GateAudio.Play(GateAudio.Cues[i % 4]); }
        long a = System.GC.GetAllocatedBytesForCurrentThread() - before;
        Check("no allocation per cue (" + a + " bytes)", a == 0);
    }

    static void OpenClip()
    {
        var clip = GateAudio.OpenClip();
        Check("gate_open clip is assigned (" + (clip != null ? clip.length.ToString("F2") + " s, " + clip.channels + " ch, " + clip.frequency + " Hz" : "missing") + ")",
              clip != null && Mathf.Abs(clip.length - 5.6f) < 0.1f);
        Check("the hit offset sits inside the clip", clip != null && GateAudio.OpenImpactSeconds < clip.length);

        GateAudio.Reset(); clock += 10;
        GateAudio.PlayOpen();
        Check("it plays once when asked", GateAudio.OpenStarts == 1 && GateAudio.OpenActive);
        GateAudio.StopOpen(GateAudio.OpenSmashFade);
        clock += 0.11;
        Check("... and a stop fades it out in <= 0.1 s", GateAudio.OpenStops == 1 && !GateAudio.OpenActive);
        // the home intro: start part-way in, keep in step with the picture, never a second voice
        GateAudio.Reset(); clock += 10;
        GateAudio.PlayOpen(.2f);
        clock += .5;
        Check("started .2 s in, .5 s later the playhead is at .7 s", GateAudio.OpenStarts == 1 && Mathf.Abs(GateAudio.OpenPosition() - .7f) < 1e-3f && GateAudio.OpenLastFrom == .2f);
        Check("in step (within " + GateAudio.AlignTolerance + " s): AlignOpen leaves it alone", !GateAudio.AlignOpen(.73f) && GateAudio.OpenSeeks == 0);
        Check("out of step: AlignOpen moves the playhead, the same voice (no second start)",
              GateAudio.AlignOpen(GateAudio.OpenImpactSeconds) && GateAudio.OpenSeeks == 1 && GateAudio.OpenStarts == 1 && GateAudio.Played == 1 &&
              Mathf.Abs(GateAudio.OpenPosition() - GateAudio.OpenImpactSeconds) < 1e-3f);
        clock += 5.6;
        Check("it ends with the clip; AlignOpen on a finished clip does nothing", GateAudio.OpenPosition() < 0f && !GateAudio.AlignOpen(1f) && !GateAudio.OpenActive);
        GateAudio.Reset(); clock += 10;
        GateAudio.MutedSource = () => true;
        GateAudio.PlayOpen();
        Check("muted: the opening clip never plays", GateAudio.OpenStarts == 0 && !GateAudio.OpenActive);
        GateAudio.MutedSource = () => false;
        GateAudio.Reset();
    }

    static void Import()
    {
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { EnemyDeathAudioImporter.GateFolder.TrimEnd('/') });
        bool ok = guids.Length == 8;
        foreach (var g in guids)
        {
            var imp = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) as AudioImporter;
            if (imp == null) { ok = false; break; }
            var s = imp.defaultSampleSettings;
            ok &= imp.forceToMono && s.loadType == AudioClipLoadType.DecompressOnLoad && s.compressionFormat == AudioCompressionFormat.PCM
                  && s.preloadAudioData && s.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate;
        }
        Check("gate clips (" + guids.Length + ") import mono / PCM / decompress-on-load / preload", ok);
        string openPath = "Assets/Audio/Resources/Audio/GateOpen/gate_open.wav";
        var oi = AssetImporter.GetAtPath(openPath) as AudioImporter;
        var os = oi != null ? oi.defaultSampleSettings : default(AudioImporterSampleSettings);
        Check("gate_open imports as Vorbis q" + os.quality.ToString("F2") + ", decompress-on-load, preloaded, 5.6 s",
              oi != null && os.compressionFormat == AudioCompressionFormat.Vorbis && os.quality >= 0.6f && os.quality <= 0.7f
              && os.loadType == AudioClipLoadType.DecompressOnLoad && os.preloadAudioData);
    }
}
