using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The home intro built over the real home scene (startS4) on phone-shaped
// screens (ScreenFitRig), driven by a fake clock: the HapticGate mark on black
// (the brand's geometry and red set, HAPTICGATE under it), its seven bars
// folding onto the logo's two pause bars (exactly, frame by frame), the lit
// sign being the logo itself, the menu held until the hand-off, and the end
// state: the logo exactly at its authored / laid-out pose, the buttons in place
// and clickable, the rolled backdrop back, nothing of the intro left. Also the
// boot scene and the build's scene order, the sound (the mark's thumps, the
// user's HapticGate clip exactly once with its hit on the fold, the neon buzz
// and ticks, the home music held through the mark and started once at the
// surge, taps included) and the haptics.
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
            MarkFoldsOntoTheBars();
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

            // ---- the mark on black
            ScreenFitScreens.IntroRunTo(intro, 1.2f);
            Check(tag + "the real logo is only hidden: enabled, white, its transform where the home layout put it",
                  logo.forceRenderingOff && logo.enabled && logo.color == Color.white && Close(logo.transform.position, want.logoPos) && Close(logo.transform.localScale, want.logoScale));
            Check(tag + "the menu is held: invisible and not clickable", intro.MenuGroup != null && intro.MenuGroup.alpha == 0f && !intro.MenuGroup.blocksRaycasts);
            Bounds black = intro.Curtain.bounds;
            Check(tag + "black covers the whole view, over the world and the sign",
                  intro.Curtain.enabled && intro.Curtain.color == Color.black && black.min.x <= view.xMin && black.max.x >= view.xMax && black.min.y <= view.yMin && black.max.y >= view.yMax &&
                  intro.Curtain.sortingOrder > intro.UnlitLogo.sortingOrder);
            Rect safe = rig.WorldSafe;
            float mu = intro.Layout.markUnit;
            Vector2 markAt = new Vector2(view.center.x, view.center.y) + intro.Layout.markCentre;
            bool geometry = true, colours = true, inside = true;
            for (int k = 0; k < IntroSim.MarkBars; k++)
            {
                var bar = intro.MarkBar(k);
                Rect r = intro.MarkBarRect(k);
                float left = markAt.x - IntroSim.MarkBox * .5f * mu + (IntroSim.MarkLeft[k] + intro.Sim.BarOffset(k)) * mu;
                float top = markAt.y + IntroSim.MarkBox * .5f * mu - IntroSim.MarkTop[k] * mu;
                geometry &= bar.enabled && bar.transform.localRotation == Quaternion.identity && Near(r.width, IntroSim.MarkBarW * mu, 1e-4f) &&
                            Near(r.height, IntroSim.MarkBarH * mu, 1e-4f) && Near(r.xMin, left, 1e-4f) && Near(r.yMax, top, 1e-4f) && bar.sortingOrder > intro.Curtain.sortingOrder;
                colours &= bar.color == (Color)IntroSim.MarkRed[k];
                inside &= r.xMin >= safe.xMin && r.xMax <= safe.xMax;
            }
            Check(tag + "the HapticGate mark: seven 81 x 9 bars at the brand's offsets (plus the ripple), 13 apart, upright, over the black", geometry);
            Check(tag + "... in Pause's red set, each a step darker", colours);
            Check(tag + "... centred, inside the safe area (" + intro.MarkBarRect(0).ToString("F3") + ")", inside && Near(markAt.x, view.center.x, 1e-4f));
            Check(tag + "HAPTICGATE is typed out in full under the mark, inside the safe area",
                  intro.Wordmark.enabled && intro.Sim.WordShown == IntroSim.WordLetters && intro.Wordmark.bounds.max.y < intro.MarkBarRect(IntroSim.MarkBars - 1).yMin &&
                  intro.Wordmark.bounds.min.x >= safe.xMin && intro.Wordmark.bounds.max.x <= safe.xMax && intro.Wordmark.sortingOrder > intro.Curtain.sortingOrder);
            if (detailed)
                Check(tag + "1.2 s, the mark up: it rippled twice (two thumps), the HapticGate clip is playing (it began at 0.49 s), the home music is not",
                      Count(heard, HomeIntro.MarkTapCue) == 2 && GateAudio.OpenStarts == 1 && GateAudio.OpenActive && musicPlays == 0 && MenuMusic.IntroHeld && Count(heard, HomeIntro.GateCue) == 1 &&
                      IntroAudio.Taps == 2);
            Check(tag + "the prompt is hidden", intro.Prompt.canvasRenderer.GetAlpha() == 0f && intro.Prompt.text == "TAP TO START" && !intro.Prompt.raycastTarget);
            Check(tag + "the backdrop behind the black is the home screen's own " + world + ": shown, no second set over it, no mask",
                  intro.World == world && mb.Set.Root.gameObject.activeSelf && mb.Pick.world == world &&
                  GameObject.Find("IntroSpace") == null && Object.FindFirstObjectByType<SpriteMask>() == null);
            Check(tag + "the moon belongs to Space: " + (spaceRolled ? "it is here" : "there is none on " + world),
                  intro.MoonShown == spaceRolled && intro.Moon.enabled == spaceRolled);
            if (spaceRolled)
                Check(tag + "the moon is a dark silhouette at the top centre",
                      Near(intro.Moon.color.a, .5f, .001f) && Near(intro.Moon.bounds.center.x, view.center.x, 1e-3f) && intro.Moon.bounds.center.y > view.center.y + view.height * .2f);

            // ---- the ripple becomes the pause
            RunTo(intro, IntroSim.MergeAt0(IntroSim.MarkBars - 1) + IntroSim.MergeSeconds + .01f);
            Rect sign = intro.SignRect;
            float eps = sign.width * .004f;
            bool landed = true;
            for (int k = 0; k < IntroSim.MarkBars; k++)
                landed &= intro.MarkBar(k).enabled && RectNear(intro.MarkBarRect(k), IntroLayout.BarRect(IntroSim.Target(k), sign.center, sign.size), eps) && intro.MarkBar(k).color == HomeIntro.LogoBarRed;
            Check(tag + "every mark bar has landed exactly on its pause bar (the top four the first, the bottom three the second), in the logo's red", landed);
            Check(tag + "HAPTICGATE has backspaced away; the black is lifting", !intro.Wordmark.enabled && intro.Curtain.color.a < .2f);
            RunTo(intro, IntroSim.BarsAt + .3f);
            bool gone = true;
            for (int k = 0; k < IntroSim.MarkBars; k++) gone &= !intro.MarkBar(k).enabled;
            Check(tag + "the lit bars have taken over: the mark is gone, the black too, the letters still dark",
                  gone && !intro.Curtain.enabled && intro.LitPart(0).enabled && intro.LitPart(0).color.a == 1f && !intro.LitPart(1).enabled);

            // ---- the sign
            RunTo(intro, 2.0f);
            Check(tag + "half lit at open 2.0 s: bars and P on, E still dark, the unlit copy under them",
                  intro.LitPart(1).enabled && intro.LitPart(1).color.a == 1f && !intro.LitPart(5).enabled && intro.UnlitLogo.enabled && intro.UnlitLogo.color.a == 1f);
            if (detailed)
            {
                RunTo(intro, 2.45f);
                Check(tag + "open 2.45 s, PAUSE lit letter by letter: the HapticGate clip still carries it, no music yet",
                      GateAudio.OpenActive && GateAudio.OpenStops == 0 && musicPlays == 0 && MenuMusic.IntroHeld && Count(heard, HomeIntro.NeonTickCue) == 5);
                RunTo(intro, IntroSim.SurgeAt + 1.5f / 60f);
                Check(tag + "open 2.5 s, the surge: the home music starts (once) and the HapticGate clip fades out under it",
                      musicPlays == 1 && !MenuMusic.IntroHeld && MenuMusic.IntroReleases == 1 && GateAudio.OpenStops == 1 &&
                      Near(GateAudio.OpenLastFade, HomeIntro.GateFadeSeconds, 1e-4f) && Count(heard, HomeIntro.MusicCue) == 1);
            }
            RunTo(intro, IntroSim.SurgeAt + IntroSim.SurgeSeconds + .1f);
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
                Check("cues in order: the mark's thump, the HapticGate clip, the second thump, the bars' buzz, a tick per letter, the clip fading, the music (" + order + ")",
                      order == string.Join(",", new[] { HomeIntro.MarkTapCue, HomeIntro.GateCue, HomeIntro.MarkTapCue, HomeIntro.NeonBuzzCue, HomeIntro.NeonTickCue, HomeIntro.NeonTickCue, HomeIntro.NeonTickCue,
                                                       HomeIntro.NeonTickCue, HomeIntro.NeonTickCue, HomeIntro.GateFadeCue, HomeIntro.MusicCue }));
                Check("the HapticGate clip played exactly once, from its start, never moved (its hit fell on the fold), no other gate cue",
                      GateAudio.OpenStarts == 1 && GateAudio.Played == 1 && GateAudio.OpenSeeks == 0 && GateAudio.OpenLastFrom < Dt * 1.01f);
                Check("the neon: one buzz for the bars and one per letter, a tick per letter", IntroAudio.Buzzes == 6 && IntroAudio.Ticks == 5);
                Check("the home music started once in the whole intro, hand-off included", musicPlays == 1 && MenuMusic.IntroReleases == 1 && music != null);
                int light = 0, medium = 0, firm = 0;
                foreach (var p in pulses) { if (p == Haptics.Pulse.Light) light++; else if (p == Haptics.Pulse.Medium) medium++; else firm++; }
                Check("haptics: a light pulse per ripple of the mark (2) and per letter (5), a firm one on the fold, one medium pulse on the surge",
                      light == 7 && firm == 1 && medium == 1 && pulses[0] == Haptics.Pulse.Light && pulses[1] == Haptics.Pulse.Light && pulses[2] == Haptics.Pulse.Firm &&
                      pulses[pulses.Count - 1] == Haptics.Pulse.Medium);
                Check("the mark's thump played twice, the arrival louder than the second", IntroAudio.Taps == 2 && IntroSim.TapStrength[0] > IntroSim.TapStrength[1]);
            }
        }
        finally
        {
            HomeIntro.SoundCue -= cueHook;
            Haptics.Played -= pulseHook;
            Haptics.ResetHooks();
        }
    }

    // ---- the fold, frame by frame --------------------------------------------------------------

    // Every frame of the fold on four screen shapes: the bars leave the mark as one stack, make their quarter turn
    // on the way, and each lands exactly on its pause bar of the stand-in sign as drawn that frame (the sign is still
    // pushing in), and stays exactly on it until the lit bars take over. Nothing leaves the view.
    static void MarkFoldsOntoTheBars()
    {
        foreach (string device in new[] { "iphone-13", "and-1080x1920", "ipad-9", "flip7-cover-948x1048" })   // 9:19.5, 9:16, 3:4, ~1:1
        {
            string tag = device + " / the fold: ";
            EditorSceneLoader.Open("startS4");
            using (var rig = new ScreenFitRig(FitDevice.Find(device), 2.85f))
            {
                UiScaleFloor.AttachScene();
                rig.Sync();
                var intro = ScreenFitScreens.IntroStage(rig, "Ember");
                clockIntro = intro;
                Rect view = rig.WorldView;
                ScreenFitScreens.IntroRunTo(intro, IntroSim.OpenAt - .02f);
                int frames = 0, flying = 0, onBar = 0;
                string worst = null;
                bool[] lifted = new bool[IntroSim.MarkBars];
                while (intro.Sim.Open < IntroSim.BarsAt && frames < 600)
                {
                    intro.Step(Dt);
                    frames++;
                    Rect sign = intro.SignRect;
                    float eps = sign.width * .002f;
                    for (int k = 0; k < IntroSim.MarkBars; k++)
                    {
                        if (!intro.MarkBar(k).enabled) continue;
                        Rect r = intro.MarkBarRect(k), target = IntroLayout.BarRect(IntroSim.Target(k), sign.center, sign.size);
                        float fly = intro.Sim.GroupMove;
                        bool ok = r.xMin >= view.xMin - 1e-3f && r.xMax <= view.xMax + 1e-3f && r.yMin >= view.yMin - 1e-3f && r.yMax <= view.yMax + 1e-3f;
                        if (fly > 0f) lifted[k] = true;
                        if (intro.Sim.Landed(k))
                        {
                            onBar++;
                            float z = intro.MarkBar(k).transform.eulerAngles.z;
                            ok &= RectNear(r, target, eps) && Mathf.Abs(Mathf.Abs(Mathf.DeltaAngle(0f, z)) - 90f) < 1e-3f;
                        }
                        else if (fly > 0f) flying++;
                        if (!ok && worst == null)
                            worst = "open " + intro.Sim.Open.ToString("F3") + " bar " + k + " at " + r.ToString("F4") + " target " + target.ToString("F4") + " fly " + fly.ToString("F3");
                    }
                }
                bool all = true;
                foreach (bool b in lifted) all &= b;
                Check(tag + "every bar flies (" + flying + " bar-frames in flight), lands exactly on its pause bar, upright, and stays on it as the sign pushes in (" + onBar +
                      " bar-frames), inside the view" + (worst != null ? ": " + worst : ""), worst == null && all && flying > 30 && onBar > 7);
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
                    Check(name + ": dark behind the mark, then at the surge the dark lifts off " + name + " itself (the real backdrop, shown, pushed back to rest)",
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
            Check("a tap on the mark folds it at once: the black is still up, the menu stays held",
                  intro.Tap() && intro.Sim.stage == IntroSim.Stage.Open && intro.Sim.Speed == 1f && intro.MenuGroup.alpha == 0f && intro.Curtain.enabled);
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
            Check("a tap at 1.0 s folds the mark; the clip already playing jumps to its hit instead of a second one starting",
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
            Check("no allocation per frame with the mark up (" + shut + " B / 40 frames) or through the ignition (" + open + "B / 260 frames)",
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
        Check("the intro's art is installed: HAPTICGATE, the moon, the neon shader",
              Resources.Load<Sprite>(HomeIntro.WordmarkPath) != null &&
              Resources.Load<Sprite>(BackdropCatalog.Folder("Space") + HomeIntro.MoonName) != null && Resources.Load<Shader>(HomeIntro.ShaderPath) != null);
        var word = Resources.Load<Sprite>(HomeIntro.WordmarkPath);
        if (word != null)
        {
            // the neon shader types it by uv column, so the sprite is the whole texture and each tenth holds one letter
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(word.texture)));
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            bool cells = true;
            for (int i = 0; i < IntroSim.WordLetters; i++)
            {
                int x0 = i * w / IntroSim.WordLetters, x1 = (i + 1) * w / IntroSim.WordLetters, ink = 0;
                for (int x = x0; x < x1; x++) for (int y = 0; y < h; y++) if (px[y * w + x].a > 128) ink++;
                cells &= ink > (x1 - x0) * h / 12;                                  // a letter in every cell
                for (int y = 0; y < h; y++) cells &= px[y * w + x0].a < 16;          // and nothing on a cell's edge
            }
            Check("HAPTICGATE is one whole texture of ten letter cells, nothing across a cell edge (" + w + " x " + h + ")",
                  word.rect.width == word.texture.width && word.rect.height == word.texture.height && cells);
            var ivory = px[(h / 2) * w + w / 20];
            Check("... in the brand's ivory (" + ivory + ")", Mathf.Abs(ivory.r - 0xf3) <= 6 && Mathf.Abs(ivory.g - 0xee) <= 6 && Mathf.Abs(ivory.b - 0xe0) <= 6);
            Object.DestroyImmediate(tex);
        }
        Check("the old gate doors and the old red wordmark are gone",
              !File.Exists("Assets/Resources/HapticGate/gate_door_left.png") && !File.Exists("Assets/Resources/HapticGate/gate_door_right.png") &&
              !File.Exists("Assets/Resources/HapticGate/HapticGate_title_red.png"));
        Check("the mark is the brand's: 105-unit box, 81 x 9 bars 13 apart, left edges 0 20.25 7.5 12 16.5 3.75 24, the red set",
              IntroSim.MarkBox == 105f && IntroSim.MarkBarW == 81f && IntroSim.MarkBarH == 9f && IntroSim.MarkTop[0] == 9f && IntroSim.MarkTop[6] == 87f &&
              IntroSim.MarkLeft[1] == 20.25f && IntroSim.MarkLeft[6] == 24f && IntroSim.MarkRed[0].Equals(new Color32(0xff, 0x3b, 0x4d, 0xff)) &&
              IntroSim.MarkRed[6].Equals(new Color32(0xa3, 0x12, 0x2f, 0xff)));

        var clip = GateAudio.OpenClip();
        Check("the user's HapticGate clip is installed (gate_open.wav, 5.6 s) and its hit is the intro's",
              clip != null && Mathf.Abs(clip.length - 5.6f) < .1f && IntroSim.GateHit == GateAudio.OpenImpactSeconds &&
              Mathf.Abs(IntroSim.GateSoundAt - .49f) < 1e-4f && IntroSim.GateSoundAt + clip.length > IntroSim.OpenAt + IntroSim.SurgeAt + HomeIntro.GateFadeSeconds);
        bool neon = true;
        foreach (var c in new[] { IntroAudio.BarsBuzz, IntroAudio.LetterBuzz, IntroAudio.Tick, IntroAudio.Tap })
        {
            neon &= c != null && c.channels == 1 && c.frequency == IntroAudio.Rate && c.length <= .5f + 1e-3f;
            if (c == null) continue;
            var d = new float[c.samples];
            c.GetData(d, 0);
            float peak = 0f;
            foreach (float v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            neon &= peak > .2f && peak <= 1f && Mathf.Abs(d[0]) < .05f && Mathf.Abs(d[d.Length - 1]) < .05f;
        }
        Check("the neon buzz, the tick and the mark's thump are short, mono, not silent, unclipped, start and end at rest (no click)", neon);
        Check("... and quiet under the HapticGate clip", IntroAudio.BuzzGain <= .25f && IntroAudio.TickGain <= .25f && IntroAudio.BuzzGain < GateAudio.OpenGain && IntroAudio.TapGain < GateAudio.OpenGain);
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
