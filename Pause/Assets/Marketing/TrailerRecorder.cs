#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Headless 60 fps video recorder for the trailer (TrailerPreviewCapture / MarketingRunner.Trailer): the main camera renders into a
// fixed-size RenderTexture (no Game view, so it works in -batchmode WITH graphics), Time.captureFramerate pins the simulation to 60
// steps a second, and every frame is piped to ffmpeg as raw RGB (libx264, yuv420p, BT.709). Editor only; nothing here reaches a build.
//
// HUD: the overlay canvases are not drawn into a RenderTexture, so with hud on each root overlay canvas is switched to a second,
// UI-only camera that draws into the same texture on top of the world (layer 31, rescanned every few frames for popups that open
// later: level-up picks, the chest, the pause screen). With hud off the footage is the bare world, no UI at all.
public class TrailerRecorder : MonoBehaviour
{
    public const int Fps = 60, UiLayer = 31;
    public static TrailerRecorder Instance;

    int w, h;
    bool hud;
    int skip;
    RenderTexture rt;
    Texture2D readTex;
    byte[] buf;
    IDisposable screenScope;
    Camera uiCam;
    Process ff;
    Stream ffIn;
    StringBuilder ffErr;
    string outPath;
    int frames, scanTick;
    string ffmpegPath;

    public bool Recording { get { return ff != null; } }
    public int FramesWritten { get { return frames; } }
    public int Failures;
    // UI in the footage (level-up picks, chest, score): per shot, see MarketingRunner.Trailer ("<shot>:<secs>:hud")
    public bool Hud { get { return hud; } set { hud = value; if (uiCam != null) uiCam.enabled = value; } }

    public static TrailerRecorder Install(GameObject host, int w, int h, bool hud)
    {
        var r = host.AddComponent<TrailerRecorder>();
        r.w = w; r.h = h; r.hud = hud;
        r.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        r.readTex = new Texture2D(w, h, TextureFormat.RGB24, false);
        r.buf = new byte[w * h * 3];
        r.screenScope = ScreenInfo.Override(w, h, new Rect(0, 0, w, h));
        r.ffmpegPath = Environment.GetEnvironmentVariable("FFMPEG");
        if (string.IsNullOrEmpty(r.ffmpegPath)) r.ffmpegPath = File.Exists("/opt/homebrew/bin/ffmpeg") ? "/opt/homebrew/bin/ffmpeg" : "ffmpeg";
        Time.captureFramerate = Fps;
        Instance = r;
        r.StartCoroutine(r.Pump());
        // the runner's hooks (MarketingRunner calls these around every clip)
        MarketingRunner.StartVideoHook = (path, ww, hh) => r.Begin(path);
        MarketingRunner.StopVideoHook = () => r.End();
        return r;
    }

    void OnDestroy()
    {
        if (ff != null) { try { ff.Kill(); } catch (Exception) { } ff = null; }
        if (screenScope != null) { screenScope.Dispose(); screenScope = null; }
        Time.captureFramerate = 0;
        if (Instance == this) Instance = null;
    }

    public void Begin(string path)
    {
        if (ff != null) End();
        outPath = path.EndsWith(".mp4") ? path : path + ".mp4";
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        if (File.Exists(outPath)) File.Delete(outPath);
        var psi = new ProcessStartInfo(ffmpegPath,
            "-y -loglevel error -f rawvideo -pix_fmt rgb24 -s " + w + "x" + h + " -r " + Fps +
            " -i - -vf vflip,scale=out_color_matrix=bt709:out_range=tv -c:v libx264 -pix_fmt yuv420p -crf 14 -preset fast" +
            " -colorspace bt709 -color_primaries bt709 -color_trc bt709 -movflags +faststart \"" + outPath + "\"")
        { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true };
        ffErr = new StringBuilder();
        frames = 0;
        skip = 2;   // the first frames after a scene load have not been drawn into the texture yet
        ff = Process.Start(psi);
        ff.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (ffErr) ffErr.AppendLine(e.Data); };
        ff.BeginErrorReadLine();
        ffIn = ff.StandardInput.BaseStream;
        Debug.Log("[TRAILER] recording " + outPath + " " + w + "x" + h + " @" + Fps);
    }

    public void End()
    {
        if (ff == null) return;
        bool ok = false;
        try
        {
            ffIn.Close();
            if (!ff.WaitForExit(180000)) { ff.Kill(); Debug.LogError("[TRAILER] ffmpeg timed out"); }
            else { ff.WaitForExit(); ok = ff.ExitCode == 0 && frames > 0; if (!ok) Debug.LogError("[TRAILER] ffmpeg exit " + ff.ExitCode + ", frames " + frames + ": " + ffErr); }
        }
        catch (Exception e) { Debug.LogError("[TRAILER] ffmpeg: " + e.Message); }
        ff = null; ffIn = null;
        Debug.Log("[TRAILER] clip " + Path.GetFileName(outPath) + " " + frames + " frames (" + (frames / (float)Fps).ToString("F2") + " s) ok=" + ok);
        if (!ok) Failures++;
    }

    // every frame: the scene's camera draws into the texture (a scene load makes a new camera)
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null && cam.targetTexture != rt) cam.targetTexture = rt;
        if (!hud) { if (uiCam != null) uiCam.enabled = false; var flow = GameObject.Find("~AdaptiveFlowOverlay"); if (flow != null && flow.activeSelf) flow.SetActive(false); return; }
        if (cam != null) cam.cullingMask &= ~(1 << UiLayer);
        if (uiCam == null)
        {
            var go = new GameObject("~TrailerUiCamera") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.position = new Vector3(5000f, 5000f, -10f);
            uiCam = go.AddComponent<Camera>();
            uiCam.orthographic = true; uiCam.orthographicSize = 5f; uiCam.nearClipPlane = .1f; uiCam.farClipPlane = 50f;
            uiCam.clearFlags = CameraClearFlags.Depth; uiCam.cullingMask = 1 << UiLayer; uiCam.depth = 100;
            uiCam.targetTexture = rt;
        }
        if (scanTick++ % 3 != 0) return;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas) continue;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = 5f; }
            else if (c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera != uiCam) c.worldCamera = uiCam;
            else if (c.renderMode != RenderMode.ScreenSpaceCamera) continue;
            Layer(c.transform);
        }
        var f = GameObject.Find("~AdaptiveFlowOverlay"); if (f != null && f.activeSelf) f.SetActive(false);
    }

    static void Layer(Transform t)
    {
        if (t.gameObject.layer != UiLayer) t.gameObject.layer = UiLayer;
        for (int i = 0; i < t.childCount; i++) Layer(t.GetChild(i));
    }

    // once per frame: the texture holds the previous frame's picture (WaitForEndOfFrame never fires in -batchmode), one frame to
    // ffmpeg while a clip is open. Time.captureFramerate keeps the simulation at exactly 1/60 s a frame, so none is skipped or doubled.
    IEnumerator Pump()
    {
        while (true)
        {
            yield return null;
            if (ff == null) continue;
            if (skip > 0) { skip--; continue; }
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            readTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = old;
            readTex.GetRawTextureData<byte>().CopyTo(buf);
            try { ffIn.Write(buf, 0, buf.Length); frames++; }
            catch (Exception e) { Debug.LogError("[TRAILER] write: " + e.Message); try { ff.Kill(); } catch (Exception) { } ff = null; Failures++; }
        }
    }
}
#endif
