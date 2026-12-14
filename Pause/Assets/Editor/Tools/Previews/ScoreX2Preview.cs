using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Renders the max-speed streak's HUD cue (ScoreX2Cue) in its four states over
// four world backdrops, on a 1080x2400 phone:
//
//   1-not-started   speed at the cap for 0 s: no cue
//   2-charging-8s   8 s in: the slim bar under the score, half full
//   3-active-x2     the x2 plate beside the score
//   4-just-lost     a heart lost: the plate dimming
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod ScoreX2Preview.Run
//   (writes to $SCORE_X2_PREVIEW_DIR, else Builds/ScoreX2Preview; each state as
//    a full screen and a 2x crop of the read-out)
//
//   SCORE_X2_PREVIEW_DEVICE=<ScreenFit device id>  that device's screen and safe area (e.g. and-480x854, the narrowest)
//   SCORE_X2_PREVIEW_WIDE=1                        the widest STATUS strip: 999 hearts, pauses and drones, ULT, LOOP 999
public static class ScoreX2Preview
{
    const float Dt = 1f / 60f;
    static Vector2Int Size = new Vector2Int(1080, 2400);
    static Rect Safe = new Rect(0, 0, 1080, 2400 - 118);
    static bool wide;
    static FitDevice device;   // SCORE_X2_PREVIEW_DEVICE: its screen, safe area, dpi and cutouts, as ScreenFit stages them

    static readonly string[] Names = { "1-not-started", "2-charging-8s", "3-active-x2", "4-just-lost" };

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("SCORE_X2_PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/ScoreX2Preview";
        Directory.CreateDirectory(dir);
        device = FitDevice.Find(System.Environment.GetEnvironmentVariable("SCORE_X2_PREVIEW_DEVICE") ?? "");
        if (device != null) { Size = new Vector2Int(device.w, device.h); Safe = device.Safe; }
        using var screenScope = device != null ? ScreenInfo.Override(device.w, device.h, device.Safe, device.Cutouts, device.ReportedDpi, device.ios) : null;
        wide = System.Environment.GetEnvironmentVariable("SCORE_X2_PREVIEW_WIDE") == "1";
        int maxWas = collisionDetection.MAXLIFE, lifeWas = collisionDetection.lifeCounter;
        using (var sandbox = new TestHarness.Sandbox())
        {
            try { for (int i = 0; i < Names.Length; i++) Shot(i, i, Path.Combine(dir, Names[i])); }
            finally
            {
                collisionDetection.MAXLIFE = maxWas; collisionDetection.lifeCounter = lifeWas;
                ScoreHud.DronesSource = () => DroneSquad.ActiveCount;
                ScoreHud.LampShownSource = null;
            }
        }
        EditorApplication.Exit(0);
    }

    static void Shot(int state, int world, string path)
    {
        EditorSceneLoader.Open("gameS1");
        if (device != null) UiScaleFloor.ApplyAll();   // UiScale's floors for the device (ScreenFitRig does the same)
        PlayerPrefs.SetString("HasDoneTut", "true");
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        score.pauseCounter = 3;
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        RunScore.EndRun(RunScore.RunId);
        RunScore.BeginRun(true, true);
        moveBackGround.speed = SpeedRamp.Cap;
        var screen = new Vector2(Size.x, Size.y);

        var camera = Camera.main;
        camera.aspect = Size.x / (float)Size.y;
        camera.orthographicSize = CameraFit.ComputeSize(CameraFit.AuthoredSize, CameraFit.GameplayHalfWidth, Size.x, Size.y);
        var theme = WorldManager.Worlds[world];
        var backdrop = new GameObject("~PreviewBackdrop").AddComponent<WorldBackdrop>();
        WorldPainter.Apply(theme);
        backdrop.Show(theme.displayName, false);
        for (int i = 0; i < 40; i++) backdrop.Step(Dt);

        var styler = new GameObject("~HudStyler").AddComponent<HudStyler>();
        styler.SendMessage("Start");
        styler.SendMessage("Update");
        var hud = styler.GetComponent<ScoreHud>();
        if (wide)
        {
            collisionDetection.MAXLIFE = 999; collisionDetection.lifeCounter = 0;
            score.pauseCounter = 999;
            ScoreHud.DronesSource = () => 999;
            ScoreHud.LampShownSource = () => true;
            hud.TickStatus(-1000f);   // the changes punch long ago: at rest
        }

        // some score on the clock, then the streak to the wanted state
        for (int i = 0; i < 40; i++) RunScore.OnDust(true);
        float seconds = state == 0 ? 0f : state == 1 ? 8f : 15.2f;
        int frames = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < frames; i++) RunScore.Tick(Dt, SpeedRamp.Cap);
        var cue = SceneUtil.FindAny(ScoreHud.RowName).GetComponent<ScoreX2Cue>();
        float now = 1000f;
        cue.Refresh(now);
        if (state == 2) cue.Refresh(now += .6f);   // settled
        if (state == 3)
        {
            cue.Refresh(now += .6f);
            ScoreMultiplier.OnHeartLost();
            cue.Refresh(now += .1f);
        }
        for (int i = 0; i < 400; i++) typeof(ScoreHud).GetMethod("TickDisplay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(hud, new object[] { .05f });
        styler.SendMessage("Update");
        // at rest: edit mode's frozen clock would hold the badges' one-tick pop
        foreach (var rt in new[] { hud.SpeedBadge.rectTransform, hud.LoopBadge.rectTransform, hud.ScoreText.rectTransform })
            rt.localScale = Vector3.one;
        var pauseRow = SceneUtil.FindAny(ScoreHud.LoopRowName);   // (the PAUSES row's punch, frozen the same way)
        if (pauseRow != null) pauseRow.transform.localScale = Vector3.one;
        if (wide)
        {
            hud.LoopBadge.text = ScoreHud.LoopBadgeLabel(998);
            hud.LoopBadge.color = AkiraPalette.Magenta;
            hud.TickStatus(-1000f);
            hud.TickStatus(1000f);
        }

        var target = new RenderTexture(Size.x, Size.y, 24);
        camera.targetTexture = target;
        camera.cullingMask = -1;
        var hudCanvas = styler.HudRoot.GetComponentInParent<Canvas>().rootCanvas;
        float hudScale = HudStyler.HudCanvasScale(hudCanvas, hudCanvas.GetComponent<CanvasScaler>(), screen);
        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.renderMode == RenderMode.WorldSpace || !canvas.isRootCanvas) continue;
            var scaler = canvas.GetComponent<CanvasScaler>();
            float scale = HudStyler.HudCanvasScale(canvas, scaler, screen);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            if (scaler != null) scaler.enabled = false;
            canvas.scaleFactor = scale;
        }
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(styler.HudRoot);
        var band = device != null ? TopBand.FrameFor(Safe, screen, BossRails.InnerEdge, device.Cutouts) : TopBand.FrameFor(Safe, screen, 0f, null);
        HudStyler.ComputeHudLayout(band, screen, hudScale, styler.HudRoot.rect.size, out Vector2 at, out float fit);
        styler.HudRoot.anchoredPosition = at;
        styler.HudRoot.localScale = new Vector3(fit, fit, 1f);
        Canvas.ForceUpdateCanvases();
        cue.Remeasure();
        cue.Refresh(now);
        // the strip places itself in the laid-out row (ScoreHud.PlaceStrip) and widens the board if it must (SizeBoard, with
        // the room this device's lane leaves, as HudStyler.PlaceHud gives it): tick it, lay out, place the read-out again
        hud.BoardFree = HudStyler.BoardFreeUnits(band, screen, hudScale, hud.BoardBaseWidth);
        for (int i = 0; i < 3; i++)
        {
            hud.TickStatus(Time.unscaledTime + 100f);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(styler.HudRoot);
        }
        HudStyler.ComputeHudLayout(band, screen, hudScale, styler.HudRoot.rect.size, out at, out fit);
        styler.HudRoot.anchoredPosition = at;
        styler.HudRoot.localScale = new Vector3(fit, fit, 1f);
        hud.TickStatus(Time.unscaledTime + 100f);
        Canvas.ForceUpdateCanvases();
        Debug.Log("[X2PV] board " + styler.HudRoot.rect.width.ToString("0") + " wide (+" + hud.BoardExtra.ToString("0") + ", free " + hud.BoardFree.ToString("0") +
                  "), fit " + fit.ToString("0.000") + ", strip x" + hud.StatusStrip.localScale.x.ToString("0.00") + ", LOOP " + (hud.LoopUnderBoard ? "under" : "on the row"));

        camera.Render();
        var old = RenderTexture.active;
        RenderTexture.active = target;
        var png = new Texture2D(Size.x, Size.y, TextureFormat.RGB24, false);
        png.ReadPixels(new Rect(0, 0, Size.x, Size.y), 0, 0);
        png.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(path + "-" + theme.displayName + ".png", png.EncodeToPNG());

        // a 2x nearest-neighbour crop of the read-out
        Rect r = HudStyler.HudScreenRect(band, screen, hudScale, styler.HudRoot.rect.size);
        int x0 = Mathf.Max(0, Mathf.FloorToInt(r.xMin) - 20), y0 = Mathf.Max(0, Mathf.FloorToInt(r.yMin) - 20 - (hud.LoopUnderBoard ? Mathf.CeilToInt(r.height * .3f) : 0));
        int w = Mathf.Min(Size.x - x0, Mathf.CeilToInt(r.width) + 40), h = Mathf.Min(Size.y - y0, Mathf.CeilToInt(r.height) + 40 + (hud.LoopUnderBoard ? Mathf.CeilToInt(r.height * .3f) : 0));
        var src = png.GetPixels32();
        var crop = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
        var dst = new Color32[w * 2 * h * 2];
        for (int y = 0; y < h * 2; y++)
            for (int x = 0; x < w * 2; x++)
                dst[y * w * 2 + x] = src[(y0 + y / 2) * Size.x + x0 + x / 2];
        crop.SetPixels32(dst);
        crop.Apply();
        File.WriteAllBytes(path + "-crop.png", crop.EncodeToPNG());

        camera.targetTexture = null;
        Object.DestroyImmediate(png);
        Object.DestroyImmediate(crop);
        Object.DestroyImmediate(target);
        Debug.Log("[X2PREVIEW] " + Path.GetFileName(path) + " state " + cue.State + " fill " + cue.Bar.fillAmount.ToString("F2"));
        RunScore.EndRun(RunScore.RunId);
        ScoreMultiplier.Reset();
    }
}
