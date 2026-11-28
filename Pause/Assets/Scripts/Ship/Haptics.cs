using UnityEngine;

// Short one-shot haptic pulses for moments outside a run (the home intro: the
// gate seam's heartbeat, the doors, each neon letter, the surge). The death
// vibration keeps its own pattern in DeathHaptics; this is the small general
// wrapper beside it. OPTIONS > VIBRATION (DeathHaptics.Enabled) turns both off.
//
//   Android  Vibrator + VibrationEffect.createOneShot (API 26+, with amplitude),
//            else Vibrator.vibrate(ms); the VIBRATE permission is already there
//            (Plugins/Android/HapticsManifest.androidlib). The vibrator and the
//            three effects are fetched once and kept.
//   iOS      Plugins/iOS/PauseHaptics.mm, PauseHapticPulse (UIImpactFeedbackGenerator).
//   other    no-op (Editor, desktop).
public static class Haptics
{
    public enum Pulse { Light = 0, Medium = 1, Firm = 2 }

    // Per pulse: length in ms and Android amplitude (1..255).
    public static readonly int[] Millis = { 12, 22, 34 };
    public static readonly int[] Amplitudes = { 70, 150, 255 };

    // Tests and previews listen here; it is raised for every pulse that passes the gate.
    public static event System.Action<Pulse> Played;
    // Stands in for "is this a phone" (tests).
    public static System.Func<bool> SupportedSource = DefaultSupported;

    static bool DefaultSupported()
    {
        return Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
    }

    // Pure gate: the setting is on and the device can vibrate.
    public static bool ShouldFire(bool enabled, bool platformSupported) { return enabled && platformSupported; }

    // Never throws: a vibration problem must not break what called it.
    public static void Play(Pulse pulse)
    {
        if (!ShouldFire(DeathHaptics.Enabled, SupportedSource != null && SupportedSource())) return;
        if (Played != null) Played(pulse);
        try { Fire(pulse); } catch (System.Exception e) { Debug.Log("[Haptics] pulse failed: " + e.Message); }
    }

    public static void ResetHooks() { SupportedSource = DefaultSupported; Played = null; }

#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject vibrator;
    static AndroidJavaObject[] effects;
    static bool tried, canVibrate;
    static int sdk;

    static void Prepare()
    {
        if (tried) return;
        tried = true;
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
        canVibrate = vibrator != null && vibrator.Call<bool>("hasVibrator");
        if (!canVibrate) return;
        using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
        if (sdk < 26) return;
        effects = new AndroidJavaObject[Millis.Length];
        using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
            for (int i = 0; i < effects.Length; i++)
                effects[i] = effectClass.CallStatic<AndroidJavaObject>("createOneShot", (long)Millis[i], Amplitudes[i]);
    }
#endif

    static void Fire(Pulse pulse)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Prepare();
        if (!canVibrate) return;
        if (effects != null) vibrator.Call("vibrate", effects[(int)pulse]);
        else vibrator.Call("vibrate", (long)Millis[(int)pulse]);
#elif UNITY_IOS && !UNITY_EDITOR
        PauseHapticPulse((int)pulse);
#endif
    }

#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void PauseHapticPulse(int strength);
#endif
}
