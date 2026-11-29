using UnityEditor;
using UnityEngine;

// Import settings for the authored combat cues (CombatAudio): the ultimates' (Audio/Resources/Audio/Ultimate) and the
// bosses' attacks (Audio/Resources/Audio/BossAttack). Short mono clips, three takes a cue.
//   one-shots  PCM, decompressed on load and preloaded (Android: ADPCM) -- a hit must not wait on a decode
//   loops      Vorbis (a beam, a flame, a spinning disc: 2 s each), still decompressed on load and preloaded
// A loop is a file whose name holds "_loop_" (beam_loop_v1.wav). Sample rate kept (44.1 kHz), forced mono, 2D.
public class CombatAudioImporter : AssetPostprocessor
{
    public const string UltimateFolder = "Assets/Audio/Resources/Audio/Ultimate/";
    public const string BossFolder = "Assets/Audio/Resources/Audio/BossAttack/";
    public const float LoopVorbisQuality = .7f;

    // Bump to reimport the folders after changing a rule below.
    public override uint GetVersion() { return 1; }

    public static bool Covers(string path) => path.StartsWith(UltimateFolder) || path.StartsWith(BossFolder);
    public static bool IsLoop(string path) => System.IO.Path.GetFileName(path).Contains("_loop_");

    void OnPreprocessAudio()
    {
        if (!Covers(assetPath)) return;
        var importer = (AudioImporter)assetImporter;
        bool loop = IsLoop(assetPath);
        importer.forceToMono = true;
        importer.loadInBackground = false;
        importer.ambisonic = false;
        var s = importer.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
        s.quality = loop ? LoopVorbisQuality : 1f;
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
        var a = s;
        a.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        importer.SetOverrideSampleSettings("Android", a);
    }
}
