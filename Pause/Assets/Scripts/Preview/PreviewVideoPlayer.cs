using UnityEngine;
using UnityEngine.Video;

// THE SHARED PLAYER behind every PreviewVideoView: ONE VideoPlayer and ONE RenderTexture (ClipWidth x ClipHeight) for the
// whole game, lent to whichever view is visible. Only one preview is ever on screen, so a new Play takes the player from the
// previous view (which falls back to its still), and Release frees the decoder and the texture the moment its view hides.
// Muted (no audio track is ever opened), looping, no frame skipping beyond what the decoder drops itself. Nothing exists
// until the first clip plays; nothing runs while no view holds it.
public sealed class PreviewVideoPlayer : MonoBehaviour
{
    // Tests and headless runs: no decoder is ever created (every clip then counts as missing to the views).
    public static bool Suppressed;

    static PreviewVideoPlayer instance;
    VideoPlayer player;
    RenderTexture texture;
    PreviewVideoView owner;
    bool firstFrame, prepared, appPaused;

    public static PreviewVideoView Owner { get { return instance != null ? instance.owner : null; } }
    public static bool Active { get { return instance != null && instance.owner != null; } }
    public static int Plays { get; private set; }
    public static int Releases { get; private set; }

    // Starts `id` for `view`. False: no such clip (or Suppressed), the view keeps its fallback.
    public static bool Play(PreviewVideoView view, string id)
    {
        if (Suppressed || !Application.isPlaying || view == null || !PreviewClips.Has(id)) return false;
        if (instance == null)
        {
            var go = new GameObject("~PreviewVideo");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PreviewVideoPlayer>();
        }
        instance.Begin(view, id);
        return true;
    }

    // The view hid (or changed clip): free the decoder and the texture if it still holds the player.
    public static void Release(PreviewVideoView view)
    {
        if (instance != null && instance.owner == view) instance.End();
    }

    void Begin(PreviewVideoView view, string id)
    {
        if (owner != null && owner != view) { var old = owner; owner = null; old.OnLost(); }
        if (owner != null) StopPlayer();
        owner = view;
        firstFrame = false;
        prepared = false;
        Plays++;
        if (player == null)
        {
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.source = VideoSource.Url;
            player.prepareCompleted += OnPrepared;
            player.frameReady += OnFrame;
            player.errorReceived += OnError;
        }
        if (texture == null)
        {
            texture = new RenderTexture(PreviewClips.ClipWidth, PreviewClips.ClipHeight, 0, RenderTextureFormat.ARGB32);
            texture.name = "PreviewVideo";
            texture.Create();
        }
        player.targetTexture = texture;
        player.url = PreviewClips.UrlOf(id);
        player.sendFrameReadyEvents = true;
        player.Prepare();
    }

    void OnPrepared(VideoPlayer vp)
    {
        if (owner == null) return;
        prepared = true;
        if (!appPaused) vp.Play();   // the phone locked while it opened: it plays when the app comes back
    }

    // The first decoded frame is in the texture: only now does the view swap its fallback for the video.
    void OnFrame(VideoPlayer vp, long frame)
    {
        if (firstFrame || owner == null) return;
        firstFrame = true;
        vp.sendFrameReadyEvents = false;
        owner.OnReady(texture);
    }

    void OnError(VideoPlayer vp, string message)
    {
        var view = owner;
        End();
        if (view != null) view.OnFailed(message);
    }

    void StopPlayer()
    {
        if (player == null) return;
        player.sendFrameReadyEvents = false;
        player.Stop();
    }

    void End()
    {
        StopPlayer();
        if (player != null) player.targetTexture = null;
        if (texture != null)
        {
            texture.Release();
            Destroy(texture);
            texture = null;
        }
        owner = null;
        firstFrame = prepared = false;
        Releases++;
    }

    // A call, the lock screen or the app switcher: nothing plays, nothing decodes.
    void OnApplicationPause(bool paused)
    {
        appPaused = paused;
        if (player == null || owner == null || !prepared) return;
        if (paused) player.Pause(); else player.Play();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (texture != null) { texture.Release(); Destroy(texture); }
    }
}
