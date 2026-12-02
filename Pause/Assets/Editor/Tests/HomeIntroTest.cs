using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The home intro built over the real home scene (startS4) on phone-shaped
// screens (ScreenFitRig), driven by a fake clock: what is on screen while the
// gate is shut, the seams landing on the logo's pause bars, the lit sign being
// the logo itself, the menu held until the hand-off, and the end state: the
// logo exactly at its authored / laid-out pose, the buttons in place and
// clickable, the rolled backdrop back, nothing of the intro left. Also the
// boot scene and the build's scene order, the gate (the HapticGate gate's own
// art), the sound on the N3 timeline (the user's HapticGate clip exactly once,
// the neon buzz and ticks, the home music held through the gate and started
// once at the surge, taps included) and the haptics.
// Replaces the old splash suites (SplashLayoutTest, SplashViolentGateTest).
public static class HomeIntroTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[INTRO] PASS  " : "[INTRO] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    const string LogoPath = "Assets/Art/UI/Title/pause_title_2.png";

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool simWas = GateAudio.Simulate;
        var muteWas = GateAudio.MutedSource;
        var clockWas = GateAudio.Clock;
        var loadWas = BootScene.LoadScene;
        try
        {
            GateAudio.Simulate = true;
            GateAudio.MutedSource = () => false;
            GateAudio.Clock = () => clockIntro != null ? clockIntro.Sim.real : 0.0;
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, WorldManager.Worlds.Length - 1);
            PlayerPrefs.SetString("HasDoneTut", "true");
            BuildAndBoot();
            FullRun("and-1080x2340-notch", "Frost", true);
            FullRun("and-1080x2340-notch", "Space", false);
            foreach (string device in new[] { "and-1080x1920", "and-1080x2340-waterfall", "flip7-1080x2520", "iphone-13", "tab-1600x2560", "flip7-cover-948x1048", "mac-1100x800-dpi144" })
                FullRun(device, "Ember", false);
            SeamInsideTheGate();
            FastForwardOnTheScene();
            LoadsIntoTheRunWorld();
            Allocations();
            Sources();
        }
        finally
        {
            GateAudio.Simulate = simWas; GateAudio.MutedSource = muteWas; GateAudio.Clock = clockWas; GateAudio.Reset();
            IntroAudio.Reset();
            MenuMusic.Reset();
            clockIntro = null;
            BootScene.LoadScene = loadWas;
            Haptics.ResetHooks();
            IntroLaunch.Reset();
            MenuBackdropSelection.ResetForTests();
        }
        Debug.Log("[INTRO] failures: " + fails);
        return fails;
    }

    // ---- the build: boot scene first, the old splash gone ---------------------------

    static void BuildAndBoot()
    {
        var scenes = EditorBuildSettings.scenes;
        Check("bootS0 is the first scene of the build, the home screen the second",
              scenes.Length >= 2 && scenes[0].enabled && scenes[0].path == "Assets/Scenes/bootS0.unity" &&
              scenes[1].enabled && scenes[1].path == "Assets/Scenes/startS4.unity");
        bool splash = false;
        foreach (var s in scenes) splash |= s.path.Contains("spashS7");
        Check("the old splash scene is out of the build and deleted", !splash && !File.Exists("Assets/Scenes/spashS7.unity"));

        EditorSceneLoader.Open("bootS0");
        var boot = Object.FindFirstObjectByType<BootScene>();
        var cam = Camera.main;
        Check("the boot scene is a black camera and the boot component, nothing else",
              boot != null && cam != null && cam.clearFlags == CameraClearFlags.SolidColor && cam.backgroundColor == Color.black &&
              UnityEngine.SceneManagement.SceneManager.GetActiveScene().rootCount == 2);
        if (boot == null) return;
        var loads = new List<string>();
        BootScene.LoadScene = loads.Add;
        boot.Go(); boot.Go();
        Check("it loads the home screen, once", loads.Count == 1 && loads[0] == "startS4" && boot.LoadCount == 1);
    }

    // ---- staging ----------------------------------------------------------------------

    struct Reference
    {
        public Vector3 logoPos, logoScale;
        public Vector2[] rows;
        public string[] names;
    }

    // The home screen as it is with no intro at all: where the logo and every row belong.
    static Reference Plain(string device)
    {
        EditorSceneLoader.Open("startS4");
        var r = new Reference();
        using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            ScreenFitScreens.HomeLayout(rig);
            rig.Sync();
            var logo = GameObject.Find("menuTitle").transform;
            r.logoPos = logo.position; r.logoScale = logo.localScale;
            var list = Rows();
            r.rows = new Vector2[list.Count]; r.names = new string[list.Count];
            for (int i = 0; i < list.Count; i++) { r.rows[i] = list[i].anchoredPosition; r.names[i] = list[i].name; }
        }
        return r;
    }

    static List<RectTransform> Rows()
    {
        var list = new List<RectTransform>();
        var panel = GameObject.Find("UIPanel");
        foreach (Transform child in panel.transform) if (child.gameObject.activeSelf) list.Add((RectTransform)child);
        foreach (string name in HomeIntro.FooterRows)
        {
            var go = SceneUtil.FindAny(name);
            if (go != null && go.activeInHierarchy) list.Add((RectTransform)go.transform);
        }
        return list;
    }

    static bool Close(Vector3 a, Vector3 b, float eps = 1e-4f) { return (a - b).sqrMagnitude <= eps * eps; }
    static bool Near(float a, float b, float eps) { return Mathf.Abs(a - b) <= eps; }
    static bool RectNear(Rect a, Rect b, float eps)
    {
        return Near(a.xMin, b.xMin, eps) && Near(a.xMax, b.xMax, eps) && Near(a.yMin, b.yMin, eps) && Near(a.yMax, b.yMax, eps);
    }

    static void RunTo(HomeIntro intro, float open) { ScreenFitScreens.IntroRunTo(intro, IntroSim.OpenAt + open); }

    // GateAudio's clock is the intro's own (so "in step" is measured on the intro's timeline).
    static HomeIntro clockIntro;

    // A cold start's music: the boot scene armed the intro, the home scene's MainMenuMusic arrives (MenuMusic adopts
    // it and holds it). Plays are counted instead of reaching an audio device.
    static int musicPlays;
    static AudioSource HoldMusic()
    {
        IntroLaunch.Reset();
        IntroLaunch.Arm();
        MenuMusic.Reset();
        MenuMusic.Persist = go => { };
        musicPlays = 0;
        MenuMusic.Play = src => musicPlays++;
        MenuMusic.Handle("startS4", UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
        return MenuMusic.Keeper;
    }

    // ---- one whole intro on one device ---------------------------------------------------

    static void FullRun(string device, string world, bool detailed)
    {
        string tag = device + " / " + world + ": ";
        var want = Plain(device);

        EditorSceneLoader.Open("startS4");
        var heard = new List<string>();
        var pulses = new List<Haptics.Pulse>();
        System.Action<string> cueHook = heard.Add;
        System.Action<Haptics.Pulse> pulseHook = pulses.Add;
        HomeIntro.SoundCue += cueHook;
        Haptics.Played += pulseHook;
        Haptics.SupportedSource = () => true;
        DeathHaptics.Enabled = true;
        GateAudio.Reset();
        IntroAudio.Reset();
        AudioSource music = detailed ? HoldMusic() : null;
        if (detailed)
            Check(tag + "cold start: the home music is adopted and held, not playing under the gate",
                  music != null && MenuMusic.IntroHeld && musicPlays == 0 && IntroLaunch.Holding);
        using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
        try
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            var intro = ScreenFitScreens.IntroStage(rig, world);
            clockIntro = intro;
            TestHarness.Send(intro, "Start");   // the first frame (Build is idempotent)
            var logo = GameObject.Find("menuTitle").GetComponent<SpriteRenderer>();
            var canvas = GameObject.Find("MainMenuCanvas");
            var mb = intro.backdrop;
            Rect view = rig.WorldView;
            bool spaceRolled = world == "Space";

            // ---- the gate shut
            ScreenFitScreens.IntroRunTo(intro, 1.0f);
            Check(tag + "the real logo is only hidden: enabled, white, its transform where the home layout put it",
                  logo.forceRenderingOff && logo.enabled && logo.color == Color.white && Close(logo.transform.position, want.logoPos) && Close(logo.transform.localScale, want.logoScale));
            Check(tag + "the menu is held: invisible and not clickable", intro.MenuGroup != null && intro.MenuGroup.alpha == 0f && !intro.MenuGroup.blocksRaycasts);
            Bounds l = intro.Door(0).bounds, r = intro.Door(1).bounds;
            Check(tag + "the two door panels cover the whole view and meet at its centre",
                  l.min.x <= view.xMin && r.max.x >= view.xMax && l.min.y <= view.yMin && l.max.y >= view.yMax && r.min.y <= view.yMin && r.max.y >= view.yMax &&
                  Near(l.max.x, view.center.x, 1e-3f) && Near(r.min.x, view.center.x, 1e-3f));
            Bounds gl = intro.DoorArt(0).bounds, gr = intro.DoorArt(1).bounds;
            Check(tag + "the gate's halves meet at the centre, level with each other, inside the view",
                  Near(gl.max.x, view.center.x, 1e-3f) && Near(gr.min.x, view.center.x, 1e-3f) && Near(gl.center.y, gr.center.y, 1e-4f) &&
                  gl.min.x >= view.xMin - 1e-3f && gr.max.x <= view.xMax + 1e-3f && Near(gl.size.x + gr.size.x, intro.Layout.gateWidth, 1e-3f));
            var frame = Resources.Load<Sprite>(HomeIntro.GateFramePath);
            Check(tag + "the doors carry the HapticGate gate: the two halves of the gate-opening animation's closed frame",
                  frame != null && intro.DoorArt(0).sprite.texture == frame.texture && intro.DoorArt(1).sprite.texture == frame.texture &&
                  intro.DoorArt(0).sprite.rect.xMax == intro.DoorArt(1).sprite.rect.xMin && intro.DoorArt(0).sprite.rect.width * 2f == frame.rect.width &&
                  intro.DoorArt(0).sprite.rect.height == frame.rect.height);
            Check(tag + "the gate frame sits where the mock's gate image does (320 x 320 mock px, centred 380 px down)",
                  Near((view.yMax - gl.center.y) / view.height, 380f / 844f, .002f) && Near(gl.size.y, 320f * intro.Layout.unit, 1e-3f));
            if (detailed)
                Check(tag + "1.0 s, the gate shut: the HapticGate clip is playing (it began at 0.49 s), the home music is not",
                      GateAudio.OpenStarts == 1 && GateAudio.OpenActive && musicPlays == 0 && MenuMusic.IntroHeld && Count(heard, HomeIntro.GateCue) == 1);
            Rect seam = intro.SeamRect(0);
            Check(tag + "the red seam stands on the join, beating; the second seam is not there yet",
                  intro.Seam(0).enabled && Near(seam.center.x, view.center.x, 1e-3f) && Near(seam.height, intro.Layout.seamSize.y, 1e-3f) &&
                  intro.Seam(0).color.a >= .55f && !intro.Seam(1).enabled && seam.yMin >= gl.min.y && seam.yMax <= gl.max.y);
            Rect safe = rig.WorldSafe;
            Bounds w = intro.Wordmark.bounds;
            Check(tag + "the HapticGate wordmark is up, under the gate, inside the safe area",
                  intro.Wordmark.enabled && intro.Wordmark.color.a == 1f && w.max.y < gl.min.y && w.min.x >= safe.xMin && w.max.x <= safe.xMax && w.min.y >= safe.yMin);
            Check(tag + "the prompt is hidden", intro.Prompt.canvasRenderer.GetAlpha() == 0f && intro.Prompt.text == "TAP TO START" && !intro.Prompt.raycastTarget);
            Check(tag + "the backdrop behind the gate is the home screen's own " + world + ": shown, no second set over it, no mask",
                  intro.World == world && mb.Set.Root.gameObject.activeSelf && mb.Pick.world == world &&
                  GameObject.Find("IntroSpace") == null && Object.FindFirstObjectByType<SpriteMask>() == null);
            Check(tag + "the moon belongs to Space: " + (spaceRolled ? "it is here" : "there is none on " + world),
                  intro.MoonShown == spaceRolled && intro.Moon.enabled == spaceRolled);
            if (spaceRolled)
                Check(tag + "the moon is a dark silhouette at the top centre",
                      Near(intro.Moon.color.a, .5f, .001f) && Near(intro.Moon.bounds.center.x, view.center.x, 1e-3f) && intro.Moon.bounds.center.y > view.center.y + view.height * .2f);

            // ---- the seams become the bars
            RunTo(intro, 1.33f);
            Rect sign = intro.SignRect;
            float eps = sign.width * .004f;
            Check(tag + "at 1.33 s the seam lies exactly on the logo's first pause bar",
                  RectNear(intro.SeamRect(0), IntroLayout.BarRect(0, sign.center, sign.size), eps) && intro.Seam(0).enabled);
            RunTo(intro, 1.37f);
            sign = intro.SignRect;
            Check(tag + "at 1.36 s the second seam lies on the second bar",
                  RectNear(intro.SeamRect(1), IntroLayout.BarRect(1, sign.center, sign.size), eps) && intro.Seam(1).enabled);
            Check(tag + "the doors are off the screen and switched off", !intro.Door(0).enabled && !intro.Door(1).enabled && !intro.DoorArt(0).enabled && !intro.Wordmark.enabled);
            RunTo(intro, 1.75f);
            Check(tag + "by 1.7 s both seams are gone and the lit bars have taken over",
                  !intro.Seam(0).enabled && !intro.Seam(1).enabled && intro.LitPart(0).enabled && intro.LitPart(0).color.a == 1f && !intro.LitPart(1).enabled);

            // ---- the sign
            RunTo(intro, 2.5f);
            Check(tag + "half lit at 2.5 s: bars and P on, E still dark, the unlit copy under them",
                  intro.LitPart(1).enabled && intro.LitPart(1).color.a == 1f && !intro.LitPart(5).enabled && intro.UnlitLogo.enabled && intro.UnlitLogo.color.a == 1f);
            if (detailed)
            {
                RunTo(intro, 2.95f);
                Check(tag + "open 2.95 s, PAUSE lit letter by letter: the gate clip still carries it, no music yet",
                      GateAudio.OpenActive && GateAudio.OpenStops == 0 && musicPlays == 0 && MenuMusic.IntroHeld && Count(heard, HomeIntro.NeonTickCue) == 5);
                RunTo(intro, 3.0f + 1.5f / 60f);
                Check(tag + "open 3.0 s, the surge: the home music starts (once) and the gate clip fades out under it",
                      musicPlays == 1 && !MenuMusic.IntroHeld && MenuMusic.IntroReleases == 1 && GateAudio.OpenStops == 1 &&
                      Near(GateAudio.OpenLastFade, HomeIntro.GateFadeSeconds, 1e-4f) && Count(heard, HomeIntro.MusicCue) == 1);
            }
            RunTo(intro, 3.6f);
            bool same = !intro.UnlitLogo.enabled;
            for (int i = 0; i <= IntroSim.Letters; i++)
            {
                var part = intro.LitPart(i);
                same &= part.enabled && part.color == Color.white && part.sprite == logo.sprite && part.sortingOrder == 1 &&
                        Close(part.transform.position, intro.LitPart(0).transform.position) && Close(part.transform.localScale, intro.LitPart(0).transform.localScale);
            }
            Check(tag + "lit: six clipped copies of the one protected sprite, all on, white, in one pose; the unlit copy is gone",
                  same && AssetDatabase.GetAssetPath(logo.sprite) == LogoPath && intro.Sim.SignBrightness == 1f);
            sign = intro.SignRect;
            Check(tag + "the sign sits at the centre of the screen, inside the view",
                  Near(sign.center.x, view.center.x, 1e-3f) && Near((view.yMax - sign.center.y) / view.height, 390f / 844f, .002f) &&
                  sign.xMin + sign.width * .148f >= safe.xMin && sign.xMin + sign.width * .925f <= safe.xMax);
            if (spaceRolled)
            {
                Check(tag + "the moon is lit", intro.Moon.enabled && intro.Moon.color.a == 1f);
                var moonBlock = new MaterialPropertyBlock();
                intro.Moon.GetPropertyBlock(moonBlock);
                Check(tag + "the moon turns on its axis like a planet (sphere shader, surface at the sim's turn), not as a spinning disc",
                      intro.MoonMaterial != null && intro.MoonMaterial.shader.name == "Pause/BackdropPlanet" &&
                      intro.Moon.transform.localRotation == Quaternion.identity &&
                      Near(moonBlock.GetFloat("_Spin"), intro.Sim.MoonTurn, .01f) && moonBlock.GetVector("_Disc") == SpaceDirector.DiscOf(intro.Moon.sprite));
            }
            else Check(tag + "still no moon, and no glow, over " + world, !intro.Moon.enabled && !intro.MoonShown);

            // ---- TAP TO START
            RunTo(intro, IntroSim.BlinkAt + .05f);
            rig.Sync();
            Check(tag + "TAP TO START is up, in the home label style, and the menu is still held",
                  intro.Sim.stage == IntroSim.Stage.Ready && intro.Prompt.canvasRenderer.GetAlpha() == 1f && intro.Prompt.color == AkiraPalette.Bone &&
                  intro.Prompt.GetComponent<Outline>() != null && intro.MenuGroup.alpha == 0f && logo.forceRenderingOff);
            if (detailed)
            {
                Rect glyphs; float fontPx; bool truncated;
                bool measured = rig.MeasureText(intro.Prompt, out glyphs, out fontPx, out truncated);
                Rect sp = rig.PixelRect(Rect.MinMaxRect(sign.xMin + sign.width * .148f, sign.yMax - sign.height * .642f, sign.xMin + sign.width * .925f, sign.yMax - sign.height * .342f));
                Check(tag + "the prompt fits the screen, under the sign (" + glyphs + ")",
                      measured && !truncated && glyphs.xMin >= 0f && glyphs.xMax <= rig.W && glyphs.yMax < sp.yMin && glyphs.yMin > rig.H * .1f);
            }

            // ---- the hand-off
            Check(tag + "the tap starts the hand-off", intro.Tap() && intro.Sim.stage == IntroSim.Stage.HandOff);
            Canvas.ForceUpdateCanvases();
            intro.ApplyRows();
            float rollPx = ((RectTransform)canvas.transform).rect.height * HomeIntro.RollShare;
            bool below = intro.RowCount == want.rows.Length && intro.RowCount >= 6;
            for (int i = 0; below && i < intro.RowCount; i++)
                below &= intro.Row(i).name == want.names[i] && Near(intro.Row(i).anchoredPosition.y, want.rows[i].y - rollPx, .5f) && Near(intro.Row(i).anchoredPosition.x, want.rows[i].x, .01f);
            Check(tag + "the menu is visible again but not clickable, every row (" + intro.RowCount + ") waits a roll below its place",
                  below && intro.MenuGroup.alpha == 1f && !intro.MenuGroup.blocksRaycasts);
            bool tinted = false;
            foreach (var row in Rows()) { var b = row.GetComponent<Button>(); if (b != null) tinted |= !b.IsInteractable(); }
            Check(tag + "... and no button is drawn in its Disabled tint while it rolls", !tinted);
            Check(tag + "the backdrop does not change at the tap: the same " + world + " stays, nothing wipes over it",
                  mb.Set.Root.gameObject.activeSelf && intro.World == world && Object.FindFirstObjectByType<SpriteMask>() == null);

            for (int i = 0; i < 36; i++) intro.Step(Dt);   // 0.6 s in
            Canvas.ForceUpdateCanvases();
            intro.ApplyRows();
            Debug.Log("[INTRO] mid: row0 " + intro.Row(0).anchoredPosition.y + " want " + want.rows[0].y + " roll " + rollPx + " last " + intro.Row(intro.RowCount - 1).anchoredPosition.y + " / " + want.rows[intro.RowCount - 1].y
                      + " sign " + intro.SignRect.center.y + " from " + sign.center.y + " moon a " + intro.Moon.color.a + " x " + intro.Moon.bounds.center.x + " h " + intro.Sim.handOff);
            Check(tag + "mid hand-off: the first row is rolling, the last has not started, the logo is on its way up, the moon is leaving",
                  intro.Row(0).anchoredPosition.y > want.rows[0].y - rollPx + 1f && Near(intro.Row(intro.RowCount - 1).anchoredPosition.y, want.rows[intro.RowCount - 1].y - rollPx, .5f) &&
                  intro.SignRect.center.y > sign.center.y + 1e-3f && (!spaceRolled || (intro.Moon.color.a < 1f && intro.Moon.bounds.center.x > view.center.x)) && !logo.enabled == false && logo.forceRenderingOff);

            // a re-layout in the middle of the roll must not strand a row
            Object.FindFirstObjectByType<startMenu>().LayoutHome();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)GameObject.Find("UIPanel").transform);
            Canvas.ForceUpdateCanvases();

            for (int i = 0; i < 600 && !intro.Ended; i++) { intro.Step(Dt); }
            Check(tag + "the intro ended and deleted itself", intro == null && Object.FindFirstObjectByType<HomeIntro>() == null && HomeIntro.Instance == null);

            // ---- the home screen is itself again
            Check(tag + "the logo is today's menuTitle: shown, same sprite, authored position and scale, white, sorting 0, enabled",
                  !logo.forceRenderingOff && logo.enabled && logo.color == Color.white && logo.sortingOrder == 0 && logo.sortingLayerID == 0 &&
                  AssetDatabase.GetAssetPath(logo.sprite) == LogoPath && logo.sharedMaterial != null && logo.sharedMaterial.shader.name == "Sprites/Default" &&
                  Close(logo.transform.position, want.logoPos) && Close(logo.transform.localScale, want.logoScale) && logo.transform.rotation == Quaternion.identity);
            var now = Rows();
            bool placed = now.Count == want.rows.Length;
            for (int i = 0; placed && i < now.Count; i++) placed &= now[i].name == want.names[i] && Close(now[i].anchoredPosition, want.rows[i], .01f);
            for (int i = 0; i < now.Count && i < want.rows.Length; i++)
                if (!Close(now[i].anchoredPosition, want.rows[i], .01f)) Debug.Log("[INTRO] row " + now[i].name + " at " + now[i].anchoredPosition.ToString("F3") + " want " + want.rows[i].ToString("F3"));
            Check(tag + "every row is exactly where the home layout puts it", placed);
            bool clickable = canvas.GetComponent<CanvasGroup>() == null;
            foreach (var row in now)
            {
                var button = row.GetComponent<Button>();
                if (button != null) clickable &= button.IsInteractable();
            }
            Check(tag + "the buttons are clickable (the hold is gone)", clickable);
            Check(tag + "the menu's backdrop is the rolled " + world + ", shown, unscaled; no intro backdrop, mask, veil or prompt is left",
                  mb.Set != null && mb.Pick.world == world && mb.Set.Root.gameObject.activeSelf && mb.transform.localScale == Vector3.one &&
                  GameObject.Find("IntroSpace") == null && Object.FindFirstObjectByType<SpriteMask>() == null && GameObject.Find("~HomeIntroPrompt") == null);
            Check(tag + "the home screen is released: the traffic may start", !IntroLaunch.Holding);
            TitleScreenTrafficBootstrap.Attach();
            var traffic = Object.FindFirstObjectByType<TitleScreenTraffic>();
            Check(tag + "... and it does: ships fly in", traffic != null);
            if (traffic != null)
            {
                traffic.plungeInterval = new Vector2(1e6f, 1e6f);
                traffic.Init();
                for (int i = 0; i < 30 * 8; i++) traffic.Step(1f / 30f);
                Check(tag + "... " + traffic.ActiveCount + " in the air, the logo still untouched",
                      traffic.ActiveCount > 0 && Close(logo.transform.position, want.logoPos) && logo.color == Color.white && logo.enabled && !logo.forceRenderingOff);
                traffic.Shutdown();
            }

            if (detailed)
            {
                string order = string.Join(",", heard);
                Check("cues in order: the HapticGate clip, the bars' buzz, a tick per letter, the clip fading, the music (" + order + ")",
                      order == string.Join(",", new[] { HomeIntro.GateCue, HomeIntro.NeonBuzzCue, HomeIntro.NeonTickCue, HomeIntro.NeonTickCue, HomeIntro.NeonTickCue,
                                                       HomeIntro.NeonTickCue, HomeIntro.NeonTickCue, HomeIntro.GateFadeCue, HomeIntro.MusicCue }));
                Check("the HapticGate clip played exactly once, from its start, never moved (its hit fell on the doors), no other gate cue",
                      GateAudio.OpenStarts == 1 && GateAudio.Played == 1 && GateAudio.OpenSeeks == 0 && GateAudio.OpenLastFrom < Dt * 1.01f);
                Check("the neon: one buzz for the bars and one per letter, a tick per letter", IntroAudio.Buzzes == 6 && IntroAudio.Ticks == 5);
                Check("the home music started once in the whole intro, hand-off included", musicPlays == 1 && MenuMusic.IntroReleases == 1 && music != null);
                int light = 0, medium = 0, firm = 0;
                foreach (var p in pulses) { if (p == Haptics.Pulse.Light) light++; else if (p == Haptics.Pulse.Medium) medium++; else firm++; }
                Check("haptics: a light pulse per heartbeat (2) and per letter (5), a firm thud for the doors, one medium pulse on the surge",
                      light == 7 && firm == 1 && medium == 1 && pulses[0] == Haptics.Pulse.Light && pulses[2] == Haptics.Pulse.Firm && pulses[pulses.Count - 1] == Haptics.Pulse.Medium);
            }
        }
        finally
        {
            HomeIntro.SoundCue -= cueHook;
            Haptics.Played -= pulseHook;
            Haptics.ResetHooks();
        }
    }

    // ---- the seam fits the gate ------------------------------------------------------------

    // The gate frame's solid pixels (alpha >= 0.5), measured on the PNG itself, as fractions of the image from its
    // top: the doors' inner edges (the two columns either side of the cut, through the frame's middle row) and the
    // whole frame's rows and columns.
    struct GateArt { public float seamTop, seamBottom, frameTop, frameBottom, frameLeft, frameRight; }
    static GateArt MeasureGate()
    {
        var frame = Resources.Load<Sprite>(HomeIntro.GateFramePath);
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(frame.texture)));
        int w = tex.width, h = tex.height;
        var px = tex.GetPixels32();
        System.Func<int, int, bool> solid = (x, row) => px[(h - 1 - row) * w + x].a >= 128;   // row from the top
        int top = h, bottom = -1, left = w, right = -1;
        for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
                if (solid(x, row)) { top = Mathf.Min(top, row); bottom = Mathf.Max(bottom, row); left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
        int mid = (top + bottom) / 2, seamTop = 0, seamBottom = h;
        foreach (int x in new[] { w / 2 - 1, w / 2 })
        {
            int a = mid, b = mid;
            while (a > 0 && solid(x, a - 1)) a--;
            while (b < h - 1 && solid(x, b + 1)) b++;
            seamTop = Mathf.Max(seamTop, a); seamBottom = Mathf.Min(seamBottom, b + 1);
        }
        Object.DestroyImmediate(tex);
        return new GateArt { seamTop = seamTop / (float)h, seamBottom = seamBottom / (float)h, frameTop = top / (float)h,
                             frameBottom = (bottom + 1) / (float)h, frameLeft = left / (float)w, frameRight = (right + 1) / (float)w };
    }

    // The red seam (and its glow) is the frame's own seam: from the closed beat through the doors parting it stays
    // inside the gate -- between the doors' drawn inner edges and inside the frame's drawn height -- and once it
    // leaves for the bars the doors have already parted past it. It still lands exactly on the bars.
    static void SeamInsideTheGate()
    {
        var art = MeasureGate();
        Check("the gate art's measured seam and frame are IntroLayout's (seam rows " + art.seamTop * 512f + " - " + art.seamBottom * 512f +
              ", frame rows " + art.frameTop * 512f + " - " + art.frameBottom * 512f + ")",
              Near(art.seamTop, IntroLayout.GateSeamTop, 1e-6f) && Near(art.seamBottom, IntroLayout.GateSeamBottom, 1e-6f) &&
              Near(art.frameTop, IntroLayout.GateFrameTop, 1e-6f) && Near(art.frameBottom, IntroLayout.GateFrameBottom, 1e-6f));
        foreach (string device in new[] { "iphone-13", "and-1080x1920", "ipad-9" })   // 9:19.5, 9:16, 3:4
        {
            string tag = device + " / the seam: ";
            EditorSceneLoader.Open("startS4");
            using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
            {
                UiScaleFloor.AttachScene();
                rig.Sync();
                var intro = ScreenFitScreens.IntroStage(rig, "Ember");
                clockIntro = intro;
                const float e = 1e-4f;
                int frames = 0, closed = 0, parting = 0, leaving = 0;
                string worst = null;
                for (int f = 0; f < 600 && intro.Sim.Open < IntroSim.DoorSeconds; f++)
                {
                    intro.Step(Dt);
                    if (!intro.Door(0).enabled) break;
                    // the doors' drawn pixels (their sprite rects carry transparent margins)
                    Bounds l = intro.DoorArt(0).bounds, r = intro.DoorArt(1).bounds;
                    float H = l.size.y, top = l.max.y;
                    float innerL = l.max.x, innerR = r.min.x;
                    float outerL = l.min.x + art.frameLeft * (l.size.x + r.size.x), outerR = r.max.x - (1f - art.frameRight) * (l.size.x + r.size.x);
                    float seamTop = top - art.seamTop * H, seamBottom = top - art.seamBottom * H;
                    float frameTop = top - art.frameTop * H, frameBottom = top - art.frameBottom * H;
                    for (int i = 0; i < 2; i++)
                    {
                        if (!intro.Seam(i).enabled) continue;
                        frames++;
                        Rect s = intro.SeamRect(i), g = intro.SeamGlowRect(i);
                        bool ok;
                        if (intro.Sim.SeamTravel(i) == 0f)
                        {
                            if (intro.Sim.Open <= 0f) closed++; else parting++;
                            ok = s.yMax <= seamTop + e && s.yMin >= seamBottom - e && g.yMax <= frameTop + e && g.yMin >= frameBottom - e &&
                                 s.xMin >= outerL - e && s.xMax <= outerR + e && g.xMin >= outerL - e && g.xMax <= outerR + e &&
                                 Near(s.center.x, (innerL + innerR) * .5f, e) && Near(s.center.y, (seamTop + seamBottom) * .5f, e);
                        }
                        else
                        {
                            leaving++;
                            ok = s.xMin >= innerL - e && s.xMax <= innerR + e && g.xMin >= innerL - e && g.xMax <= innerR + e;
                        }
                        if (!ok && worst == null)
                            worst = "t " + intro.Sim.time.ToString("F3") + " seam " + i + " " + s.ToString("F3") + " glow " + g.ToString("F3") +
                                    " inner " + innerL.ToString("F3") + " / " + innerR.ToString("F3") + " seam rows " + seamTop.ToString("F3") + " / " + seamBottom.ToString("F3") +
                                    " frame " + frameTop.ToString("F3") + " / " + frameBottom.ToString("F3");
                    }
                }
                Check(tag + "the seam and its glow stay inside the gate, shut (" + closed + " frames), parting (" + parting + ") and leaving (" + leaving + ")" +
                      (worst != null ? ": " + worst : ""),
                      worst == null && closed > 0 && parting > 0 && leaving > 0 && frames == closed + parting + leaving);
                RunTo(intro, 1.33f);
                Rect sign = intro.SignRect;
                float eps = sign.width * .004f;
                Check(tag + "the travel still ends on the first pause bar", intro.Seam(0).enabled && RectNear(intro.SeamRect(0), IntroLayout.BarRect(0, sign.center, sign.size), eps));
                RunTo(intro, 1.37f);
                sign = intro.SignRect;
                Check(tag + "... and the second seam on the second", intro.Seam(1).enabled && RectNear(intro.SeamRect(1), IntroLayout.BarRect(1, sign.center, sign.size), eps));
                intro.Finish();
                clockIntro = null;
            }
        }
    }

    static int Count(List<string> l, string s) { int n = 0; foreach (var x in l) if (x == s) n++; return n; }

    // ---- taps on the built intro ---------------------------------------------------------

    // The sign lights up over the world the game would load into (not a random one, not always Space), with the moon
    // on Space only, and the hand-off leaves that backdrop alone: the roll-up only brings the buttons.
    static void LoadsIntoTheRunWorld()
    {
        var dueWas = MenuBackdropSelection.ColdOpenDue;
        int last = WorldManager.Worlds.Length - 1;
        try
        {
            MenuBackdropSelection.ColdOpenDue = () => false;
            DeveloperUnlocks.SetEnabled(false);
            WorldManager.ClearReplayWorld();
            TestHarness.SeeAllBackdrops();   // every backdrop flown: the menus may show any of them
            var rng = new System.Random(7);
            for (int w = 0; w <= last; w++)
            {
                string name = WorldManager.Worlds[w].displayName;
                PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, w);
                PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
                MenuBackdropSelection.ResetForTests();
                IntroLaunch.Reset();
                IntroLaunch.Arm();
                var pick = MenuBackdropSelection.Enter("startS4", rng);
                Check("furthest world " + name + ": the cold start's home backdrop is " + name + " (got " + pick + "), the world a run begins on",
                      MenuBackdropSelection.RunWorld() == w && WorldManager.RunStartWorld(true) == w && pick.Valid && pick.world == name && MenuBackdropSelection.Rolls == 1);
                IntroLaunch.Finish();
            }

            // the START WORLD pick wins over the furthest planet, as it does for the run
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, last);
            PlayerPrefs.SetInt(PlayerStartWorld.Key, 1);
            MenuBackdropSelection.ResetForTests();
            IntroLaunch.Reset(); IntroLaunch.Arm();
            Check("START WORLD set to " + WorldManager.Worlds[1].displayName + " with every world reached: the backdrop is that world, the one the pilot will fly",
                  PlayerStartWorld.Chosen() == 1 && MenuBackdropSelection.Enter("startS4", rng).world == WorldManager.Worlds[1].displayName);
            PlayerPrefs.DeleteKey(PlayerStartWorld.Key);

            // the cold open is flown in Space, whatever the save says
            MenuBackdropSelection.ColdOpenDue = () => true;
            MenuBackdropSelection.ResetForTests();
            IntroLaunch.Reset(); IntroLaunch.Arm();
            Check("the cold open is due: Space, even with every world reached", MenuBackdropSelection.RunWorld() == 0 && MenuBackdropSelection.Enter("startS4", rng).world == "Space");
            MenuBackdropSelection.ColdOpenDue = () => false;

            // only the cold start: any later home visit rolls as before (never the same backdrop twice in a row)
            IntroLaunch.Finish();
            MenuBackdropSelection.Leave("gameS1");
            var before = MenuBackdropSelection.Current;
            var rolled = MenuBackdropSelection.Enter("startS4", rng);
            Check("coming home from a run still rolls a new backdrop", rolled.Valid && !rolled.Same(before) && MenuBackdropSelection.Rolls == 2);

            // on the scene, every world: the dark lifts off that world at the surge, the moon only over Space, and the
            // hand-off leaves the backdrop alone while the buttons roll up
            for (int w = 0; w <= last; w++)
            {
                string name = WorldManager.Worlds[w].displayName;
                EditorSceneLoader.Open("startS4");
                using (var rig = new ScreenFitRig(FitDevice.Find("and-1080x2340-notch"), 2.85f))
                {
                    UiScaleFloor.AttachScene();
                    rig.Sync();
                    var intro = ScreenFitScreens.IntroStage(rig, name);
                    clockIntro = intro;
                    var mb = intro.backdrop;
                    ScreenFitScreens.IntroRunTo(intro, 1.0f);
                    bool dark = Near(intro.Sim.VeilAlpha, IntroSim.VeilDark, 1e-3f);
                    RunTo(intro, IntroSim.SurgeAt + IntroSim.VeilSeconds + .05f);
                    Check(name + ": dark behind the gate, then at the surge the dark lifts off " + name + " itself (the real backdrop, shown, pushed back to rest)",
                          dark && intro.Sim.VeilAlpha == 0f && intro.World == name && mb.Set != null && mb.Pick.world == name && mb.Set.Root.gameObject.activeSelf &&
                          Near(mb.transform.localScale.x, 1f, 1e-3f));
                    Check(name + ": " + (w == 0 ? "the moon is lit over Space" : "no moon and no glow"),
                          intro.MoonShown == (w == 0) && intro.Moon.enabled == (w == 0) && (w != 0 || intro.Moon.color.a == 1f));
                    RunTo(intro, IntroSim.BlinkAt + .05f);
                    var rowsWant = Rows();
                    var home = new Vector2[rowsWant.Count];
                    for (int i = 0; i < home.Length; i++) home[i] = rowsWant[i].anchoredPosition;
                    intro.Tap();
                    for (int i = 0; i < 24; i++) intro.Step(Dt);
                    Canvas.ForceUpdateCanvases();
                    intro.ApplyRows();
                    bool below = intro.RowCount == home.Length && intro.RowCount > 0;
                    for (int i = 0; below && i < intro.RowCount; i++) below &= intro.Row(i).anchoredPosition.y < home[i].y - 1f;
                    Check(name + ": the roll-up is only the buttons coming up from below; the backdrop is the same " + name + ", nothing wipes",
                          below && intro.World == name && mb.Set.Root.gameObject.activeSelf && Object.FindFirstObjectByType<SpriteMask>() == null && GameObject.Find("IntroSpace") == null);
                    for (int i = 0; i < 600 && !intro.Ended; i++) intro.Step(Dt);
                    var rowsNow = Rows();
                    bool placed = rowsNow.Count == home.Length;
                    for (int i = 0; placed && i < rowsNow.Count; i++) placed &= Close(rowsNow[i].anchoredPosition, home[i], .01f);
                    Check(name + ": the buttons end in place over " + name + ", the backdrop unscaled",
                          placed && mb.Pick.world == name && mb.Set.Root.gameObject.activeSelf && mb.transform.localScale == Vector3.one);
                }
            }
        }
        finally
        {
            MenuBackdropSelection.ColdOpenDue = dueWas;
            PlayerPrefs.DeleteKey(PlayerStartWorld.Key);
            PlayerPrefs.SetInt(WorldManager.PrefsHighestWorld, last);
            MenuBackdropSelection.ResetForTests();
            IntroLaunch.Reset();
            clockIntro = null;
        }
    }

    static void FastForwardOnTheScene()
    {
        EditorSceneLoader.Open("startS4");
        GateAudio.Reset();
        IntroAudio.Reset();
        var music = HoldMusic();
        using (var rig = new ScreenFitRig(FitDevice.Find("and-1080x2340-notch"), 2.85f))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            var intro = ScreenFitScreens.IntroStage(rig, "Verdant");
            clockIntro = intro;
            var logo = GameObject.Find("menuTitle").GetComponent<SpriteRenderer>();
            for (int i = 0; i < 6; i++) intro.Step(Dt);   // 0.1 s
            Check("a tap in the first 0.15 s does nothing", !intro.Tap() && intro.Sim.Speed == 1f && intro.Sim.stage == IntroSim.Stage.Closed);
            for (int i = 0; i < 6; i++) intro.Step(Dt);
            Check("a tap on the shut gate opens it at once (N3): the doors start to part, the menu stays held",
                  intro.Tap() && intro.Sim.stage == IntroSim.Stage.Open && intro.Sim.Speed == 1f && intro.MenuGroup.alpha == 0f && intro.Door(0).enabled);
            Check("... the HapticGate clip starts there, on its latch hit, once; no music",
                  GateAudio.OpenStarts == 1 && GateAudio.OpenLastFrom == IntroSim.GateHit && GateAudio.OpenSeeks == 0 && musicPlays == 0 && music != null);
            intro.Step(Dt);
            Check("taps after that speed it up (2.5x, 4x, capped) and never open the menu",
                  intro.Tap() && intro.Sim.Speed == 2.5f && intro.Tap() && intro.Tap() && intro.Sim.Speed == 4f && intro.MenuGroup.alpha == 0f);
            Check("Android Back is a tap too, and is consumed (no 'press back again to quit')", intro.OnBackPressed() && intro.Sim.Speed == 4f);
            float real = 0f;
            bool everLit = false, musicEarly = false;
            while (intro.Sim.stage != IntroSim.Stage.Ready && real < 10f)
            {
                intro.Step(Dt); real += Dt;
                everLit |= intro.LitPart(3).enabled && !intro.LitPart(5).enabled;
                musicEarly |= musicPlays > 0 && !intro.Sim.SurgeFired;
            }
            Check("fast-forwarded it reaches TAP TO START in " + real.ToString("F2") + " s, having lit the letters one by one",
                  intro.Sim.stage == IntroSim.Stage.Ready && real < 1.2f && real > .7f && everLit && intro.MenuGroup.alpha == 0f && logo.forceRenderingOff);
            Check("skipped ahead, the sound stays in step: one clip (never restarted), faded at the surge; the music started once, at the surge",
                  GateAudio.OpenStarts == 1 && GateAudio.OpenStops == 1 && GateAudio.Played == 1 && musicPlays == 1 && !musicEarly &&
                  MenuMusic.IntroReleases == 1 && IntroAudio.Buzzes == 6 && IntroAudio.Ticks == 5);
            Check("Back on TAP TO START starts the hand-off like a tap", intro.OnBackPressed() && intro.Sim.stage == IntroSim.Stage.HandOff);
            Check("taps during the hand-off are ignored", !intro.Tap());

            // the scene going away mid-intro lets go of everything it held
            TestHarness.Send(intro, "OnDestroy");   // edit mode does not call it by itself
            Object.DestroyImmediate(intro.gameObject);
            var canvas = GameObject.Find("MainMenuCanvas");
            var group = canvas.GetComponent<CanvasGroup>();
            Check("destroyed mid hand-off: the logo shows, the menu is usable, the hold is released",
                  !logo.forceRenderingOff && (group == null || (group.blocksRaycasts && group.alpha == 1f)) && !IntroLaunch.Holding && HomeIntro.Instance == null);
            Check("... and the music is not started a second time", musicPlays == 1 && MenuMusic.IntroReleases == 1);
        }
        LateTapAndEarlyEnd();
    }

    // A tap after the clip has begun moves it to the hit (no second clip); an intro that goes away before the
    // surge still starts the music, once, and leaves no gate sound ringing.
    static void LateTapAndEarlyEnd()
    {
        EditorSceneLoader.Open("startS4");
        GateAudio.Reset();
        HoldMusic();
        using (var rig = new ScreenFitRig(FitDevice.Find("and-1080x2340-notch"), 2.85f))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            var intro = ScreenFitScreens.IntroStage(rig, "Frost");
            clockIntro = intro;
            ScreenFitScreens.IntroRunTo(intro, 1.0f);
            Check("a tap at 1.0 s opens the gate; the clip already playing jumps to its hit instead of a second one starting",
                  GateAudio.OpenStarts == 1 && intro.Tap() && intro.Sim.stage == IntroSim.Stage.Open && GateAudio.OpenStarts == 1 && GateAudio.OpenSeeks == 1 &&
                  Near(GateAudio.OpenPosition(), IntroSim.GateHit, .01f));
            for (int i = 0; i < 30; i++) intro.Step(Dt);
            Check("no music before the surge", musicPlays == 0 && MenuMusic.IntroHeld);
            intro.Finish();
            Check("ended before the surge: the clip is stopped, the music starts once", GateAudio.OpenStops == 1 && musicPlays == 1 && MenuMusic.IntroReleases == 1 && !MenuMusic.IntroHeld);
        }
        MenuMusic.Reset();
    }

    static void Allocations()
    {
        EditorSceneLoader.Open("startS4");
        using (var rig = new ScreenFitRig(FitDevice.Find("and-1080x2340-notch"), 2.85f))
        {
            UiScaleFloor.AttachScene();
            rig.Sync();
            var intro = ScreenFitScreens.IntroStage(rig, "Frost");
            clockIntro = intro;
            for (int i = 0; i < 30; i++) intro.Step(Dt);
            long control;
            bool meter = TestHarness.AllocMeterWorks(out control);
            long shut = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 40; i++) intro.Step(Dt); });
            long open = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 260; i++) intro.Step(Dt); });
            Check("the allocation meter works (control " + control + " B)", meter);
            Check("no allocation per frame with the gate shut (" + shut + " B / 40 frames) or through the ignition (" + open + "B / 260 frames)",
                  meter && shut == 0 && open == 0 && intro.Sim.stage == IntroSim.Stage.Ready);
            intro.Tap();
            for (int i = 0; i < 5; i++) intro.Step(Dt);
            long handOff = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 40; i++) intro.Step(Dt); });
            Check("... or during the hand-off (" + handOff + " B / 40 frames)", meter && handOff == 0 && intro.Sim.stage == IntroSim.Stage.HandOff);
            intro.Finish();
        }
    }

    // ---- what must stay true in the files ---------------------------------------------------

    static void Sources()
    {
        Check("the intro's art is installed: the HapticGate gate frame, the wordmark, the moon, the neon shader",
              Resources.Load<Sprite>(HomeIntro.GateFramePath) != null && Resources.Load<Sprite>(HomeIntro.WordmarkPath) != null &&
              Resources.Load<Sprite>(BackdropCatalog.Folder("Space") + HomeIntro.MoonName) != null && Resources.Load<Shader>(HomeIntro.ShaderPath) != null);
        var frame = Resources.Load<Sprite>(HomeIntro.GateFramePath);
        var frames = GateOpenFrames.Load();
        Check("the gate is the HapticGate gate: frame 0 (shut) of the approved gate-opening animation, square, whole texture",
              frame != null && frames != null && frames[0] == frame && frame.rect.width == frame.rect.height && frame.rect.width == frame.texture.width);
        Check("the first doors (industrial gate halves) are gone",
              !File.Exists("Assets/Resources/HapticGate/gate_door_left.png") && !File.Exists("Assets/Resources/HapticGate/gate_door_right.png"));

        var clip = GateAudio.OpenClip();
        Check("the user's HapticGate clip is installed (gate_open.wav, 5.6 s) and its hit is the intro's",
              clip != null && Mathf.Abs(clip.length - 5.6f) < .1f && IntroSim.GateHit == GateAudio.OpenImpactSeconds &&
              Mathf.Abs(IntroSim.GateSoundAt - .49f) < 1e-4f && IntroSim.GateSoundAt + clip.length > IntroSim.OpenAt + IntroSim.SurgeAt + HomeIntro.GateFadeSeconds);
        bool neon = true;
        foreach (var c in new[] { IntroAudio.BarsBuzz, IntroAudio.LetterBuzz, IntroAudio.Tick })
        {
            neon &= c != null && c.channels == 1 && c.frequency == IntroAudio.Rate && c.length <= .5f + 1e-3f;
            if (c == null) continue;
            var d = new float[c.samples];
            c.GetData(d, 0);
            float peak = 0f;
            foreach (float v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            neon &= peak > .2f && peak <= 1f && Mathf.Abs(d[0]) < .05f && Mathf.Abs(d[d.Length - 1]) < .05f;
        }
        Check("the neon buzz and tick are short, mono, not silent, unclipped, start and end at rest (no click)", neon);
        Check("... and quiet under the HapticGate clip", IntroAudio.BuzzGain <= .25f && IntroAudio.TickGain <= .25f && IntroAudio.BuzzGain < GateAudio.OpenGain);
        string music = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/Audio/MenuMusic.cs"));
        Check("the home music is held only while the cold start's intro holds the home screen", music.Contains("if (IntroLaunch.Holding)") && music.Contains("src.Stop();"));
        string intro = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/Intro/HomeIntro.cs"));
        Check("the intro never writes the real logo's transform, colour, sprite or enabled flag",
              !System.Text.RegularExpressions.Regex.IsMatch(intro, @"realLogo\.(transform\.(position|localPosition|localScale|rotation)|color|sprite|enabled|sortingOrder|sharedMaterial|material)\s*=[^=]"));
        Check("it reads no Escape itself (BackNavigatorRunner is the only reader) and uses unscaled time only",
              !intro.Contains("KeyCode.Escape") && !intro.Contains("Time.deltaTime") && !intro.Contains("Time.time "));
        string sim = TestHarness.StripComments(File.ReadAllText("Assets/Scripts/UI/Intro/IntroSim.cs"));
        Check("the sim is pure: no Time, no GameObject, no scene", !sim.Contains("Time.") && !sim.Contains("GameObject") && !sim.Contains("SceneManager"));
        Check("iOS has the pulse entry point next to the death haptic",
              File.ReadAllText("Assets/Plugins/iOS/PauseHaptics.mm").Contains("void PauseHapticPulse(int strength)") &&
              File.ReadAllText("Assets/Plugins/iOS/PauseHaptics.mm").Contains("void PauseHapticDeath(void)"));
    }
}
