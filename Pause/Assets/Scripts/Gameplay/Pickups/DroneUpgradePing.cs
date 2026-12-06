using UnityEngine;

// The DRONE UPGRADE PING (1.3.0, user: "whenever new drone upgrade shows up add a unique sound to notify the player").
//
// WHEN. A drone upgrade comes into the run: a drone CORE (DroneCorePickup.Spawn: the starter core, a core released from the
// atom queue) or the boss's NEW DRONE (DroneRewardPickup.Spawn). It pings when the pickup first comes INTO VIEW, not when it
// spawns (user, 1.3.0: "sometimes it plays the sound when its spawned outside the players view"): WhenInView puts a
// watcher on it, and one that leaves or is caught unseen never pings. Not on the catch: catching keeps its own sound. Shot
// atoms are not drone upgrades and stay silent here (they come far too often).
//
// THE SOUND. Its own clip, made for it with PixelLab (Audio/DroneUpgrade/drone_upgrade_ping_0: a gun RELOAD -- a magazine
// sliding in with a metal click, then the charging handle's clack; user, 1.3.0: "i dont like the drone bell, i want something
// like a reload sound" -- the first take's chime is gone; mono 44.1 kHz, peak -1 dBFS, trimmed and faded with ffmpeg, importer
// normalize off), unlike anything else in the run.
//
// NOT SPAMMY. At most one ping every MinGapSeconds (real time): a boss's reward and a core that land together ping once.
// OPTIONS > EFFECTS off starts nothing; the effects volume is the listener's (SoundSettings), like every effect.
// One kept voice. Edit mode counts only.
public static class DroneUpgradePing
{
    public const string ClipPath = "Audio/DroneUpgrade/drone_upgrade_ping_0";
    public const float MinGapSeconds = 1.5f;
    public const float Gain = .7f;

    // Test seams.
    public static System.Func<bool> MutedSource = () => SoundSettings.SfxGain <= 0f;
    public static System.Func<float> Clock = () => Time.unscaledTime;

    public static int Played { get; private set; }   // pings started (or, in edit mode, that would have)
    public static int Muted { get; private set; }    // asked for with the effects off
    public static int Held { get; private set; }     // asked for inside the gap after the last ping

    static float last = float.NegativeInfinity;
    static AudioClip clip;
    static AudioSource voice;

    // A drone upgrade just came into the run. True when the ping started.
    public static bool Notify()
    {
        float now = Clock != null ? Clock() : 0f;
        if (now - last < MinGapSeconds && now >= last) { Held++; return false; }
        if (MutedSource != null && MutedSource()) { Muted++; return false; }
        last = now;
        Played++;
        if (!Application.isPlaying) return true;
        try
        {
            if (clip == null) clip = Resources.Load<AudioClip>(ClipPath);
            if (clip == null) return true;
            if (voice == null) voice = AudioSourceFactory.Pool("~DroneUpgradePing", 1)[0];
            voice.Stop();
            voice.pitch = 1f;
            voice.volume = Gain;
            voice.clip = clip;
            voice.Play();
        }
        catch (System.Exception e) { Debug.Log("[DroneUpgradePing] failed: " + e.Message); }
        return true;
    }

    // Inside the camera's view by this much (world units) counts as seen: the pickup's body is on screen, not just its edge.
    public const float ViewInset = .2f;
    // Test seam: is this point in the player's view?
    public static System.Func<Vector3, bool> InView = p => ShipTargets.View(-ViewInset).Contains(p);

    // The pickup `go` pings the first frame it is in view (rate-limited by Notify like any ping).
    public static DroneUpgradePingWatch WhenInView(GameObject go)
    {
        if (go == null) return null;
        var w = go.GetComponent<DroneUpgradePingWatch>();
        if (w == null) w = go.AddComponent<DroneUpgradePingWatch>();
        w.Tick();   // already on screen: at once
        return w;
    }

    public static void Reset()
    {
        Played = Muted = Held = 0;
        last = float.NegativeInfinity;
    }
}

// Waits on a drone upgrade pickup until it is in view, then pings once (DroneUpgradePing.WhenInView).
public sealed class DroneUpgradePingWatch : MonoBehaviour
{
    public bool Done { get; private set; }

    void Update() { Tick(); }

    // Public so edit-mode tests can step it.
    public void Tick()
    {
        if (Done) return;
        if (DroneUpgradePing.InView == null || !DroneUpgradePing.InView(transform.position)) return;
        Done = true;
        DroneUpgradePing.Notify();
        enabled = false;
    }
}
