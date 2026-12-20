using UnityEngine;
using UnityEngine.UI;

// A RawImage that shows one preview clip, looping and muted, ONLY WHILE IT IS ACTIVE: enabling the GameObject starts the
// clip, disabling (the panel hid, the tab changed, the card closed) releases the shared player. Until the first video frame
// is in (and for good if the clip is missing, fails to open or the player is taken by another view) the `fallback` object --
// the flipbook, the still art -- is what shows. SetClip(null) or an id with no file just shows the fallback.
[ExecuteAlways, RequireComponent(typeof(RawImage))]
public sealed class PreviewVideoView : MonoBehaviour
{
    public enum Status { NoClip, Loading, Playing, Failed }

    // Shown while the clip is not playing (inactive while it is).
    public GameObject fallback;
    // Tests / the host: told when the status changes.
    public System.Action<Status> onStatus;

    RawImage raw;
    string clipId;

    public string ClipId { get { return clipId; } }
    public Status Current { get; private set; }
    public bool Playing { get { return Current == Status.Playing; } }
    public bool HasClip { get { return PreviewClips.Has(clipId); } }
    public bool ShowsFallback { get { return fallback != null && fallback.activeSelf; } }
    public string LastError { get; private set; }
    public RawImage Raw { get { if (raw == null) raw = GetComponent<RawImage>(); return raw; } }

    public static PreviewVideoView Create(Transform parent, string name, GameObject fallbackObject)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(PreviewVideoView));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var view = go.GetComponent<PreviewVideoView>();
        view.Raw.raycastTarget = false;
        view.Raw.enabled = false;
        view.fallback = fallbackObject;
        return view;
    }

    public void SetClip(string id)
    {
        if (id == clipId && Current != Status.NoClip) return;
        Release();
        clipId = id;
        Begin();
    }

    void OnEnable() { Begin(); }
    void OnDisable() { Release(); }

    void Begin()
    {
        if (!isActiveAndEnabled) return;
        Set(Status.NoClip);
        LastError = null;
        if (PreviewVideoPlayer.Play(this, clipId)) Set(Status.Loading);
    }

    void Release()
    {
        PreviewVideoPlayer.Release(this);
        Set(Status.NoClip);
    }

    // ---- the shared player's calls (public so a test can stand in for the decoder) ----

    public void OnReady(Texture texture)
    {
        Raw.texture = texture;
        Raw.enabled = true;
        Set(Status.Playing);
    }

    public void OnFailed(string message)
    {
        LastError = message;
        Set(Status.Failed);
    }

    // Another view took the player.
    public void OnLost() { Set(Status.NoClip); }

    void Set(Status s)
    {
        bool changed = Current != s;
        Current = s;
        bool playing = s == Status.Playing;
        if (raw != null && raw.enabled != playing) { raw.enabled = playing; if (!playing) raw.texture = null; }
        if (fallback != null && fallback.activeSelf == playing) fallback.SetActive(!playing);
        if (changed && onStatus != null) onStatus(s);
    }
}
