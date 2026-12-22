using UnityEngine;
using UnityEngine.UI;

// The read-out's STATUS strip (ScoreHud.Status): the PAUSES row drawn as large icons with bold counts (hearts, pauses,
// drones) and the ULT lamp. No row is added: the board stays 131 tall (a HEARTS row would make it 171).
//
//   1. Pure: the hearts count (clamped), the lamp's rules (drawn only when the pilot fires the ultimate; LIT only with a
//      charge banked and alive).
//   2. Built on the real read-out's shape (351 x 91 panel, 323 x 73 rows, Orbitron Bold, as ResponsiveLayoutTest builds
//      it, plus SCORE): the strip sits on the PAUSES row, the panel does not grow, the icons use the game's own art and
//      are bigger than the rows' type, counts track hearts / pauses / drones, the PAUSES word is not drawn, nothing
//      overlaps, and the widest strip beside the widest LOOP badge shrinks to fit rather than run into it.
//   3. Nothing clips: HudSkin.BoardClearPx matches every world's frame PNG, and on the built board in every world's art
//      with the widest content (3-digit counts, ULT, LOOP 999) every icon and count sits on the frame's inside with
//      StatusStripClear.Margin to spare and none touches another (ScreenFit runs the same check on every device).
//   4. See-through while flying (ScoreHud.Fade): one CanvasGroup on the panel, 25 % while the world runs, full on PAUSE,
//      on unscaled time; a heart lost or gained and ULT READY lighting bring it back to full for a moment; full in the
//      tutorial and on death.
public static class ScoreHudStatusTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[HUDSTATUS] PASS  " : "[HUDSTATUS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        Pure();
        Built();
        Devices();
        Debug.Log("[HUDSTATUS] failures: " + fails);
        return fails;
    }

    static void Pure()
    {
        Check("the hearts count: \"" + ScoreHud.HeartsLabel(3, 5) + "\", clamped (" + ScoreHud.HeartsLabel(-2, 5) + ", " + ScoreHud.HeartsLabel(9, 5) + ")",
              ScoreHud.HeartsLabel(3, 5) == "3" && ScoreHud.HeartsLabel(-2, 5) == "0" && ScoreHud.HeartsLabel(9, 5) == "5");
        Check("the lamp is drawn only when the pilot fires the ultimate (PULL BACK), never in AUTO",
              ScoreHud.UltimateLampShown(true) && !ScoreHud.UltimateLampShown(false));
        Check("the lamp is LIT only while the ultimate can be fired: pull back, a charge banked, alive",
              ScoreHud.UltimateReady(true, 1, false) && ScoreHud.UltimateReady(true, 2, false) &&
              !ScoreHud.UltimateReady(true, 0, false) && !ScoreHud.UltimateReady(true, 1, true) && !ScoreHud.UltimateReady(false, 2, false));
    }

    static void Built()
    {
        var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
        Check("the HUD face (Orbitron Bold) loads", font != null);
        if (font == null) return;
        var root = new GameObject("~StatusCanvas", typeof(RectTransform), typeof(Canvas));
        int maxWas = collisionDetection.MAXLIFE, lifeWas = collisionDetection.lifeCounter, pausesWas = score.pauseCounter;
        try
        {
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = new GameObject("Model Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.sizeDelta = new Vector2(351f, 91f);
            var rows = new GameObject("PanelTexts", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            rows.SetParent(panel, false);
            rows.sizeDelta = new Vector2(323f, 73f);
            rows.anchoredPosition = new Vector2(6f, -4.5f);
            var vlg = rows.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f; vlg.childControlWidth = vlg.childControlHeight = true; vlg.childForceExpandWidth = vlg.childForceExpandHeight = true;
            System.Func<string, string, Text> row = (name, text) =>
            {
                var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(rows, false);
                t.font = font; t.fontSize = ScoreHud.FontSize; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.text = text;
                return t;
            };
            var speed = row("SpeedText", "SPEED  60");
            var pauseRow = row(ScoreHud.LoopRowName, "PAUSES  5");
            collisionDetection.MAXLIFE = 5;
            collisionDetection.lifeCounter = 2;
            score.pauseCounter = 5;
            DroneSquad.BeginRun(3);
            DroneSquad.Activate(0);
            var hud = ScoreHud.Attach(root, speed);
            float scoreBoard = panel.sizeDelta.y;
            ScoreHud.AttachStatusRow(root, speed);
            Check("the strip is drawn on the PAUSES row: no row added (" + rows.childCount + " rows: SCORE, SPEED, PAUSES)",
                  hud != null && rows.childCount == 3 && rows.GetChild(2).name == ScoreHud.LoopRowName && hud.StatusStrip != null &&
                  hud.StatusStrip.parent == pauseRow.transform);
            Check("the board is smaller than the HEARTS-row board: " + panel.sizeDelta + " (was 351 x 171), no taller than SCORE made it",
                  panel.sizeDelta.y == scoreBoard && Mathf.Approximately(panel.sizeDelta.y, HudStyler.GameReadoutHeight) &&
                  panel.sizeDelta.y < 171f && panel.sizeDelta.y == 91f + ScoreHud.RowStep);
            ScoreHud.AttachStatusRow(root, speed);
            Check("attaching it again adds nothing", rows.childCount == 3 && pauseRow.transform.Find(ScoreHud.StatusRowName).childCount == 7 &&
                  panel.sizeDelta.y == HudStyler.GameReadoutHeight);
            if (hud == null || hud.HeartsText == null) return;

            Check("the icons: the hull hearts' heart, the pause pickup's drawing, a drone drawing",
                  hud.HeartsIcon != null && hud.HeartsIcon.sprite != null && hud.HeartsIcon.sprite == Resources.Load<Sprite>(ScoreHud.HeartIconPath) &&
                  hud.PausesIcon != null && hud.PausesIcon.sprite != null && hud.PausesIcon.sprite == ScoreHud.PauseIcon() && hud.PausesIcon.sprite.name.StartsWith("pausedGlow") &&
                  hud.DronesIcon != null && hud.DronesIcon.sprite != null);
            Check("the icons are bigger than the rows' type (" + ScoreHud.IconUnits + " / " + ScoreHud.PauseIconUnits + " units vs size " + ScoreHud.FontSize +
                  "), the counts bold at " + ScoreHud.CountFontSize,
                  hud.HeartsIcon.rectTransform.rect.height * ScoreHud.DrawnShare(hud.HeartsIcon.sprite).height > ScoreHud.FontSize + .5f &&
                  hud.PausesIcon.rectTransform.rect.height * ScoreHud.DrawnShare(hud.PausesIcon.sprite).height > ScoreHud.FontSize + .5f &&
                  hud.DronesIcon.rectTransform.rect.height * ScoreHud.DrawnShare(hud.DronesIcon.sprite).height > ScoreHud.FontSize + .5f && hud.HeartsText.fontStyle == FontStyle.Bold &&
                  hud.HeartsText.fontSize > ScoreHud.FontSize && hud.PausesText.fontStyle == FontStyle.Bold && hud.DronesText.fontStyle == FontStyle.Bold);
            Check("the PAUSES word itself is not drawn (the strip is): its row keeps its text for the game",
                  pauseRow.canvasRenderer.GetAlpha() == 0f && pauseRow.text == "PAUSES  5");

            hud.TickStatus(10f);
            Check("the counts read the game: hearts " + hud.HeartsText.text + ", pauses " + hud.PausesText.text + ", drones " + hud.DronesText.text,
                  hud.HeartsText.text == "3" && hud.PausesText.text == "5" && hud.DronesText.text == "1");
            collisionDetection.lifeCounter = 3;
            score.pauseCounter = 4;
            DroneSquad.Activate(1);
            hud.TickStatus(10.01f);
            Check("they track: a heart lost (" + hud.HeartsText.text + ", punching " + hud.HeartsText.rectTransform.localScale.x.ToString("0.00") + "), a pause spent (" +
                  hud.PausesText.text + "), a drone more (" + hud.DronesText.text + ")",
                  hud.HeartsText.text == "2" && hud.HeartsText.rectTransform.localScale.x > 1.05f && hud.PausesText.text == "4" && hud.DronesText.text == "2");
            collisionDetection.lifeCounter = 4;
            bool strobes = false;
            for (int i = 0; i < 24; i++) { hud.TickStatus(11f + i / 24f); strobes |= hud.HeartsText.color == TagPalette.DangerText; }
            Check("the last heart strobes danger-red like PAUSES nearly out", strobes);
            pauseRow.color = TagPalette.Neutral;
            hud.TickStatus(12f);
            Check("the pauses count wears the PAUSES row's own colour (HudStyler's strobe)", hud.PausesText.color == TagPalette.Neutral);

            // no pull-back ultimate in play here (no ShipPowerController): the lamp is not drawn
            Check("with nothing to fire by hand the lamp is not drawn, and never lit", hud.UltimateLamp.text == "" && !hud.UltimateLampLit);

            // laid out left to right, never overlapping, inside the row
            hud.UltimateLamp.text = ScoreHud.UltimateLampLabel;
            collisionDetection.lifeCounter = 1;
            hud.TickStatus(13f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
            hud.TickStatus(13.01f);   // (the row's width settled: the strip fits itself to it each tick)
            float rowW = hud.StatusStrip.rect.width;
            // an icon's extent is its DRAWN part (the art's padding trimmed, ScoreHud.DrawnShare); a count's is its box
            System.Func<Graphic, Rect> share = gr => gr is Image im ? ScoreHud.DrawnShare(im.sprite) : new Rect(0f, 0f, 1f, 1f);
            System.Func<Graphic, float> left = gr => gr.rectTransform.anchoredPosition.x + share(gr).x * gr.rectTransform.sizeDelta.x;
            System.Func<Graphic, float> right = gr => left(gr) + share(gr).width * gr.rectTransform.sizeDelta.x;
            bool ordered = right(hud.HeartsIcon) <= left(hud.HeartsText) && right(hud.HeartsText) <= left(hud.PausesIcon) && right(hud.PausesIcon) <= left(hud.PausesText) &&
                           right(hud.PausesText) <= left(hud.DronesIcon) && right(hud.DronesIcon) <= left(hud.DronesText) && right(hud.DronesText) <= left(hud.UltimateLamp);
            string edges = "";
            foreach (var gr in new Graphic[] { hud.HeartsIcon, hud.HeartsText, hud.PausesIcon, hud.PausesText, hud.DronesIcon, hud.DronesText, hud.UltimateLamp })
                edges += " " + left(gr).ToString("0") + ".." + right(gr).ToString("0");
            Check("icon, count, icon, count, icon, count, ULT: left to right, none touching, inside the row (" + hud.StripRight.ToString("0") + " of " + rowW.ToString("0") +
                  "; edges" + edges + "; strip x" + hud.StatusStrip.localScale.x.ToString("0.00") + ")",
                  ordered && rowW > 0f && hud.StripRight <= rowW && Mathf.Approximately(hud.StatusStrip.localScale.x, 1f));

            // the widest strip (a limit-broken 20 hearts, 15 pauses, 9 drones) beside the widest LOOP badge: it shrinks, never overlaps
            collisionDetection.MAXLIFE = 20; collisionDetection.lifeCounter = 0;
            score.pauseCounter = 15;
            DroneSquad.BeginRun(5);
            for (int i = 0; i < 5; i++) DroneSquad.Activate(i);
            hud.LoopBadge.text = "LOOP 99";
            hud.TickStatus(14f);
            float k = hud.StatusStrip.localScale.x;
            float loopLeft = rowW - ScoreHud.BadgeInset - hud.LoopBadge.preferredWidth;
            Check("the widest strip (\"" + hud.HeartsText.text + "\" \"" + hud.PausesText.text + "\" \"" + hud.DronesText.text + "\" ULT) beside \"LOOP 99\": it ends at " +
                  (hud.StripRight * k).ToString("0") + ", the badge starts at " + loopLeft.ToString("0") + " (strip x" + k.ToString("0.00") + ")",
                  hud.StripRight * k + ScoreHud.LoopClear <= loopLeft + .5f && k > .7f);
            hud.LoopBadge.text = "";
            hud.TickStatus(15f);
            Check("... and back to full size when the badge goes", Mathf.Approximately(hud.StatusStrip.localScale.x, 1f) || hud.StripRight <= rowW);

            Clear(hud, panel);
            collisionDetection.MAXLIFE = 5; collisionDetection.lifeCounter = 2;
            hud.TickStatus(16f);
            Fade(hud, panel);
        }
        finally
        {
            score.pauseCounter = pausesWas;
            DroneSquad.BeginRun();
            ScoreHud.FlyingSource = () => ScoreHud.FingerDown;
            ScoreHud.FadeBlocked = () => startMenu.youAreInTutorial || buttonClicks.playerDied || DeathCrash.Running;
            collisionDetection.MAXLIFE = maxWas;
            collisionDetection.lifeCounter = lifeWas;
            Object.DestroyImmediate(root);
        }
    }

    // ---- 3. nothing clips ----

    static void ClearTable()
    {
        for (int w = 0; w < HudSkin.WorldCount; w++)
        {
            var frame = HudSkin.Frame(w);
            if (frame == null) { Check("world " + w + ": its board frame loads", false); continue; }
            var px = HudSkin.BoardClearPx(w);
            float W = frame.rect.width, H = frame.rect.height;
            bool inside = StatusStripClear.PxRectInside(frame, px.x, px.y, W - px.z, H - px.w, out string why);
            Check("world " + w + " (" + WorldManager.Worlds[w].displayName + "): HudSkin.BoardClearPx " + px + " is all the frame's inside" + (inside ? "" : ": " + why), inside);
        }
    }

    static void Clear(ScoreHud hud, RectTransform panel)
    {
        ClearTable();
        var padField = typeof(HudStyler).GetField("basePadLeft", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        object padWas = padField != null ? padField.GetValue(null) : null;
        try
        {
            if (panel.GetComponent<Image>() == null) panel.gameObject.AddComponent<Image>();
            if (padField != null) padField.SetValue(null, -1);   // this board's own padding, not the game's
            var problems = StatusStripClear.CheckWorstCase(hud, panel, out string summary);
            foreach (var p in problems) Debug.Log("[HUDSTATUS]   " + p);
            Check("framed in every world's art with the widest content, nothing on the frame's art or touching (" + summary + ")" +
                  (problems.Count > 0 ? ": " + problems.Count + " problems, listed above" : ""), problems.Count == 0);
            Check("the icons are sized from the band (" + hud.StripBand.ToString("0.0") + "): the pause icon " + ScoreHud.PauseIconFor(hud.StripBand).ToString("0.0") +
                  " drawn, at most " + ScoreHud.PauseIconUnits + ", and still bigger than the rows' type", ScoreHud.PauseIconFor(hud.StripBand) > ScoreHud.FontSize);
        }
        finally
        {
            if (padField != null) padField.SetValue(null, padWas);
            var frame = panel.Find(HudStyler.SkinFrameName);
            if (frame != null) Object.DestroyImmediate(frame.gameObject);
            hud.TickStatus(15.5f);
        }
    }

    // On every ScreenFit device (the phones, the narrowest 480 x 854 included, the tablets, the desktop windows and
    // ResponsiveLayoutTest's own set): the paused game screen, whose BandChecks run StatusStripClear's widest-content check
    // on every world's frame. No STRIP finding, and the check ran.
    static void Devices()
    {
        var screen = ScreenFitScreens.Find("game-paused");
        Check("the paused game screen exists", screen != null);
        if (screen == null) return;
        var devices = new System.Collections.Generic.List<FitDevice>(FitDevice.All);
        devices.AddRange(FitDevice.Desktops);
        devices.AddRange(ResponsiveLayoutTest.Devices);
        ScreenFitScreens.ForgetStripChecks();
        foreach (var device in devices)
        {
            StatusStripClear.LastSummary = null;
            StatusStripClear.LastProblems = -1;
            var shot = ScreenFitRunner.Run(screen, device, null, 0);
            int strip = 0;
            if (shot.findings != null)
                foreach (var f in shot.findings)
                    if (f.kind == "STRIP") { strip++; Debug.Log("[HUDSTATUS]   " + device.id + ": " + f.element + " " + f.detail); }
            Check(device.id + " (" + device.w + "x" + device.h + "): the strip clears the frame's art and itself, at x" + ScoreHud.MinStripScale.ToString("0.0") +
                  " or more, the widened board inside the safe area and clear of the quick actions and boosters" +
                  (shot.error != null ? " -- not staged: " + shot.error : "") + " (" + (StatusStripClear.LastSummary ?? "the check did not run") + ")",
                  shot.error == null && StatusStripClear.LastSummary != null && StatusStripClear.LastProblems == 0 && strip == 0 &&
                  StatusStripClear.LastMinScale >= ScoreHud.MinStripScale - .001f);
            Check(device.id + ": in a normal run the board is " + StatusStripClear.LastNormalWidth.ToString("0.#") + " wide, and back to it after the worst case (" +
                  StatusStripClear.LastRestoredWidth.ToString("0.#") + ")",
                  Mathf.Abs(StatusStripClear.LastNormalWidth - 351f) < .5f && Mathf.Abs(StatusStripClear.LastRestoredWidth - 351f) < .5f);
        }
        ScreenFitScreens.ForgetStripChecks();
    }

    // ---- 4. see-through while flying ----

    static void Fade(ScoreHud hud, RectTransform panel)
    {
        bool flying = false, blocked = false;
        var flyingWas = ScoreHud.FlyingSource;
        var blockedWas = ScoreHud.FadeBlocked;
        ScoreHud.FlyingSource = () => flying;
        ScoreHud.FadeBlocked = () => blocked;
        try
        {
            var g = hud.BoardGroup;
            Check("one CanvasGroup on the board's panel, at full, raycasts and interactable left on",
                  g != null && g.gameObject == panel.gameObject && g.alpha == 1f && g.blocksRaycasts && g.interactable && panel.GetComponents<CanvasGroup>().Length == 1);
            if (g == null) return;
            const float step = 1f / 60f;
            float t = 50f;
            System.Action<float, int, bool> run = (seconds, hearts, lit) =>
            {
                for (float x = 0f; x < seconds - 1e-5f; x += step) { t += step; hud.TickBoardFade(t, step, hearts, lit); }
            };

            run(.5f, 3, false);
            Check("paused (finger up): the board at its full opacity", g.alpha == 1f);
            flying = true;
            run(.1f, 3, false);
            float mid = g.alpha;
            run(.15f, 3, false);
            Check("flying (finger down): it fades to " + ScoreHud.FlyingAlpha + " over " + ScoreHud.FadeOutSeconds + " s (" + mid.ToString("0.00") + " half way, " + g.alpha.ToString("0.00") + ")",
                  mid > .5f && mid < .75f && Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));
            Check("... and touches still go through it as before", g.blocksRaycasts && g.interactable);
            flying = false;
            run(.06f, 3, false);
            mid = g.alpha;
            run(.08f, 3, false);
            Check("the finger lifted (PAUSE): back to full over " + ScoreHud.FadeInSeconds + " s (" + mid.ToString("0.00") + " half way)", mid > .5f && mid < .75f && g.alpha == 1f);

            flying = true;
            run(.3f, 3, false);
            t += step; hud.TickBoardFade(t, step, 2, false);
            Check("a heart lost while faded: the board at full at once", g.alpha == 1f);
            run(ScoreHud.NoticeSeconds - .1f, 2, false);
            Check("... held for about " + ScoreHud.NoticeSeconds + " s", g.alpha == 1f);
            run(.35f, 2, false);
            Check("... then faded again", Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));
            t += step; hud.TickBoardFade(t, step, 3, false);
            Check("a heart gained while faded: full again", g.alpha == 1f);
            run(ScoreHud.NoticeSeconds + .3f, 3, false);
            Check("... and faded after", Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));
            t += step; hud.TickBoardFade(t, step, 3, true);
            Check("ULT READY lights while faded: full at once", g.alpha == 1f);
            run(ScoreHud.NoticeSeconds + .3f, 3, true);
            Check("... then faded again while it stays lit (one notice, not a board stuck at full)", Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));

            blocked = true;
            t += step; hud.TickBoardFade(t, step, 3, true);
            run(.3f, 3, true);
            Check("blocked (the tutorial, death): full, even with the finger down", g.alpha == 1f);
            blocked = false;

            // the game's own rules for "blocked" and "flying"
            ScoreHud.FadeBlocked = blockedWas;
            bool tutWas = startMenu.youAreInTutorial, diedWas = buttonClicks.playerDied;
            startMenu.youAreInTutorial = true;
            bool tut = ScoreHud.FadeBlocked();
            startMenu.youAreInTutorial = false;
            buttonClicks.playerDied = true;
            bool dead = ScoreHud.FadeBlocked();
            buttonClicks.playerDied = diedWas;
            startMenu.youAreInTutorial = tutWas;
            Check("the board stays opaque in the tutorial run and on death (the death panel)", tut && dead);
            Check("full whatever the finger, in the tutorial (pure)", ScoreHud.BoardTarget(true, true, false) == 1f && ScoreHud.BoardTarget(true, false, false) == ScoreHud.FlyingAlpha &&
                  ScoreHud.BoardTarget(false, false, false) == 1f && ScoreHud.BoardTarget(true, false, true) == 1f);

            // OUT OF PAUSES: the world keeps running after a lift (WorldManager.Flying stays true), but the board still comes back
            ScoreHud.FlyingSource = flyingWas;
            ScoreHud.FadeBlocked = () => false;
            int pausesWas = score.pauseCounter;
            score.pauseCounter = 0;
            bool down = true;
            TouchInput.PressedOverride = () => down;
            try
            {
                run(.3f, 3, false);
                Check("0 pauses, finger down: the board fades to " + ScoreHud.FlyingAlpha, Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));
                down = false;
                bool worldRuns = WorldManager.Flying;
                run(.2f, 3, false);
                Check("0 pauses, finger LIFTED (the world still runs: " + worldRuns + "): the board is back at full opacity", worldRuns && g.alpha == 1f);
                down = true;
                run(.3f, 3, false);
                Check("0 pauses, finger down again: it dims again", Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha));
                down = false;
                run(.2f, 3, false);
                Check("0 pauses, lifted again: full again", g.alpha == 1f);
            }
            finally { TouchInput.PressedOverride = null; score.pauseCounter = pausesWas; }

            // unscaled: a PAUSE stops scaled time, so the fade runs on the frame's real time
            float scaleWas = Time.timeScale;
            Time.timeScale = 0f;
            ScoreHud.FlyingSource = () => flying;
            ScoreHud.FadeBlocked = () => false;
            flying = false;
            run(ScoreHud.NoticeSeconds + .1f, 3, true);   // (the lamp is lit from here: its one notice has passed)
            flying = true;
            run(.3f, 3, true);
            bool fadedFrozen = Mathf.Approximately(g.alpha, ScoreHud.FlyingAlpha);
            flying = false;
            run(.2f, 3, true);
            Time.timeScale = scaleWas;
            string src = System.IO.File.ReadAllText("Assets/Scripts/UI/ScoreHud.cs");
            Check("unscaled time: it fades with time scale 0 (" + fadedFrozen + "), and the HUD feeds it the frame's unscaled time",
                  fadedFrozen && g.alpha == 1f && src.Contains("TickDisplay(Mathf.Min(Time.unscaledDeltaTime, .1f))") && src.Contains("TickBoardFade(now, dt);") &&
                  src.Contains("float now = Time.unscaledTime;"));
        }
        finally
        {
            ScoreHud.FlyingSource = flyingWas;
            ScoreHud.FadeBlocked = blockedWas;
        }
    }
}
