using System.Collections.Generic;
using UnityEngine;

// The PAUSE PANEL (PauseDronePanel): while time is stopped by a lift, the run's drones and modules are listed with their levels.
//   Unity -batchmode -quit -projectPath Pause -executeMethod PauseDronePanelTest.Run
public static class PauseDronePanelTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PAUSEPANEL] PASS  " : "[PAUSEPANEL] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    // A squad of five DRONES: a Gunner (the open starter) with a Crit module, a Hunter L5 carrying Twin L3 and Pierce L7, an evolution E2, a fusion
    // with an Overclock L5, and a Sweeper. Returns the slot types in order (modules are not rows: they are the chips beside their drone).
    public static DroneType[] StageSquad()
    {
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        buttonClicks.playerDied = false;
        ShotAtoms.BeginRun(5);
        for (int s = 0; s < DroneSquad.Slots; s++) DroneSquad.Activate(s);
        DroneBuild.Sync();
        var evo = DroneTypes.Evolutions[0].type;
        var fusion = DroneTypes.Fusions[0].type;
        DroneBuild.SetType(1, DroneType.Hunter, 5);
        DroneBuild.SetType(2, evo, 2);
        DroneBuild.SetType(3, fusion, 1);
        DroneBuild.SetType(4, DroneType.Sweeper, 2);
        DroneBuild.AddModule(0, DroneType.Crit, 1);
        DroneBuild.AddModule(1, DroneType.Twin, 3);
        DroneBuild.AddModule(1, DroneType.Pierce, DroneTypes.MaxLevel);
        DroneBuild.AddModule(3, DroneType.Overclock, 5);
        return new[] { DroneType.Gunner, DroneType.Hunter, evo, fusion, DroneType.Sweeper };
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        bool tutWas = startMenu.youAreInTutorial, diedWas = buttonClicks.playerDied;
        int pausesWas = score.pauseCounter;
        bool startedWas = score.RunHasStarted;
        GameObject host = null;
        try
        {
            Pure();
            Layouts();
            var want = StageSquad();
            host = new GameObject(PauseDronePanel.HostName);
            var panel = host.AddComponent<PauseDronePanel>();
            panel.SendMessage("OnEnable");
            Live(panel, want);
            Skin(panel);
            WhenItShows();
            Button(panel);
            Source();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            TouchInput.PressedOverride = null;
            startMenu.youAreInTutorial = tutWas; buttonClicks.playerDied = diedWas;
            score.pauseCounter = pausesWas; score.RunHasStarted = startedWas;
            ShotAtoms.BeginRun(3);
            if (host != null) Object.DestroyImmediate(host);
        }
        Debug.Log("[PAUSEPANEL] failures: " + fails);
        return fails;
    }

    static void Pure()
    {
        Check("level words: L3, MASTERY, E2, FUSION",
              PauseDronePanel.LevelLabel(DroneType.Hunter, 3) == "L3" && PauseDronePanel.LevelLabel(DroneType.Hunter, DroneTypes.MasteryLevel) == "MASTERY" &&
              PauseDronePanel.LevelLabel(DroneTypes.Evolutions[0].type, 2) == "E2" && PauseDronePanel.LevelLabel(DroneTypes.Fusions[0].type, 1) == "FUSION");
        bool Show(bool started = true, bool touching = false, int pauses = 3, bool dead = false, bool kill = false, bool crash = false, bool tut = false, bool holds = false)
        { return PauseDronePanel.ShouldShow(started, touching, pauses, dead, kill, crash, tut, holds); }
        Check("shows on a lift that costs a pause", Show());
        Check("not while the finger is down", !Show(touching: true));
        Check("not with no pauses left (a lift stops nothing)", !Show(pauses: 0));
        Check("not while a first-time hint holds the world (ShowNow passes FirstTimeHints.HoldsWorld as holdsWorld)", System.IO.File.ReadAllText("Assets/Scripts/UI/PauseDronePanel.cs").Contains("FirstTimeHints.HoldsWorld"));
        Check("not before the run starts, dead, in the kill cam, the death crash, the tutorial, or while a pick / chest holds the world",
              !Show(started: false) && !Show(dead: true) && !Show(kill: true) && !Show(crash: true) && !Show(tut: true) && !Show(holds: true));
    }

    // Every device (phones, the Flip7 cover, wide / short desktop windows): the panel stays in the safe area, clear of the ship's slam, never over the strip.
    static void Layouts()
    {
        var devices = new List<FitDevice>(FitDevice.Desktops);
        foreach (var id in new[] { "flip7-1080x2520", "and-1080x2340-notch", "and-480x854", "iphone-se", "tab-1600x2560", "flip7-cover-948x1048" }) devices.Add(FitDevice.Find(id));
        int bad = 0, n = 0; string first = null;
        foreach (var d in devices)
        {
            var screen = new Vector2(d.w, d.h);
            var safe = new Rect(0f, 0f, d.w, d.h);
            float top = safe.yMax - screen.y * .3f;   // under the strip
            foreach (int rows in new[] { 1, 3, 5, PauseDronePanel.MaxRows })
                foreach (float shipShare in new[] { .08f, .25f, .5f, .75f, .92f })
                {
                    float shipY = screen.y * shipShare;
                    // (a strip 330 px wide on the left, a board over it: the area beside it is the free right part under the board)
                    var side = new Rect(safe.xMin + screen.x * .3f, safe.yMin, screen.x * .68f, screen.y * .8f);
                    float iconY = screen.y * .5f;
                    var g = PauseDronePanel.Compute(screen, safe, top, shipY, rows, side, iconY);
                    n++;
                    float clear = screen.y * PauseDronePanel.ShipClearShare;
                    bool beside = g.above && g.panel.xMin >= side.xMin - 1f && g.panel.yMax > top;   // taken the area beside the strip: only the board's lane above it limits it
                    bool inside = g.panel.xMin >= safe.xMin - 1f && g.panel.xMax <= safe.xMax + 1f && g.panel.yMin >= safe.yMin - 1f && (g.panel.yMax <= top + 1f || beside);
                    float iconClear = screen.y * PauseDronePanel.IconClearShare;
                    bool apart = g.unit <= .26f || (g.panel.yMax <= shipY - clear + 1f || g.panel.yMin >= shipY + clear - 1f) &&
                                 (g.panel.yMax <= iconY - iconClear + 1f || g.panel.yMin >= iconY + iconClear - 1f);
                    var last = PauseDronePanel.RowRect(g, rows - 1);
                    bool rowsFit = last.yMin >= g.panel.yMin - 1f && last.xMax <= g.panel.xMax + 1f;
                    // the module chips: both inside their row, one over the other, clear of each other and of the picture; the level words inside the row too
                    var textBand = PauseDronePanel.TextRegion(g, last);
                    for (int k = 0; k < DroneBuild.Sockets && rowsFit; k++)
                    {
                        var chip = PauseDronePanel.ChipRect(g, last, k); var lvl = PauseDronePanel.ChipLevelRect(g, last, k);
                        rowsFit &= chip.yMin >= last.yMin - 1f && chip.yMax <= textBand.yMin + 1f && lvl.xMax <= last.xMax + 1f && lvl.width >= 1f && chip.width >= 3f &&
                                   (k == 0 || chip.xMin >= PauseDronePanel.ChipRect(g, last, k - 1).xMax + 1f);   // (inside the row, under the text, side by side)
                    }
                    rowsFit &= textBand.height >= PauseDronePanel.RowHeight(g) * .5f && textBand.xMax <= last.xMax + 1f;
                    if (!inside || !apart || !rowsFit)
                    {
                        bad++;
                        if (first == null) first = d.id + " rows " + rows + " ship " + shipShare + ": panel " + g.panel + " unit " + g.unit + " inside " + inside + " apart " + apart + " rows " + rowsFit;
                    }
                }
        }
        Check("layout: " + n + " cases (" + devices.Count + " screens x rows x ship heights): inside the safe area, under the strip, clear of the ship" + (first != null ? " (first bad: " + first + ")" : ""), bad == 0);
    }

    static void Live(PauseDronePanel panel, DroneType[] want)
    {
        var rows = new List<PauseDronePanel.Row>();
        PauseDronePanel.Collect(rows);
        Check("the panel lists exactly the squad's drones, one row each; modules are not rows (" + rows.Count + " of " + want.Length + ")", rows.Count == want.Length);
        bool same = rows.Count == want.Length;
        for (int i = 0; same && i < rows.Count; i++) same = rows[i].type == want[i] && rows[i].slot == i;
        Check("... in slot order, with their types", same);
        Check("levels: Gunner L1, Hunter L5, the evolution E2, the fusion FUSION, Sweeper L2",
              rows.Count == 5 && rows[0].levelLabel == "L1" && rows[1].levelLabel == "L5" && rows[2].levelLabel == "E2" && rows[3].levelLabel == "FUSION" && rows[4].levelLabel == "L2");
        Check("each row carries its drone's modules and their levels: Gunner Crit L1; Hunter Twin L3 + Pierce L7; fusion Overclock L5; the others none",
              rows.Count == 5 && rows[0].moduleCount == 1 && rows[0].mod0 == DroneType.Crit && rows[0].modLevel0 == 1 &&
              rows[1].moduleCount == 2 && rows[1].mod0 == DroneType.Twin && rows[1].modLevel0 == 3 && rows[1].mod1 == DroneType.Pierce && rows[1].modLevel1 == DroneTypes.MaxLevel &&
              rows[2].moduleCount == 0 && rows[3].moduleCount == 1 && rows[3].mod0 == DroneType.Overclock && rows[3].modLevel0 == 5 && rows[4].moduleCount == 0);

        var ship = new Vector2(540f, 500f);
        panel.StepForTest(true, ship, .02f);
        Check("it shows on the first frame of the pause", panel.Showing && panel.Visible && panel.RowsShown == 5);
        bool texts = panel.RowsShown == 5;
        for (int i = 0; texts && i < 5; i++)
            texts = panel.NameAt(i) == DroneTypes.Name(want[i]) && panel.LevelAt(i) == rows[i].levelLabel && panel.LineAt(i) == PauseDronePanel.FirstSentence(DroneTypes.Line(want[i], rows[i].level)) && panel.PictureAt(i) != null;
        Check("each row: the catalog name, the level, the catalog line (DroneTypes.Name / Line, no hand-typed copy) and a picture", texts);
        bool chips = panel.ChipAt(0, 0) == DroneTypes.Icon(DroneType.Crit) && panel.ChipLevelAt(0, 0) == "L1" && panel.ChipAt(0, 1) == null &&
                     panel.ChipAt(1, 0) == DroneTypes.Icon(DroneType.Twin) && panel.ChipLevelAt(1, 0) == "L3" && panel.ChipAt(1, 1) == DroneTypes.Icon(DroneType.Pierce) && panel.ChipLevelAt(1, 1) == "L7" &&
                     panel.ChipAt(2, 0) == null && panel.ChipAt(3, 0) == DroneTypes.Icon(DroneType.Overclock) && panel.ChipLevelAt(3, 0) == "L5";
        Check("the module chips sit beside their drone: the square chip art and its level, none on a drone with no module", chips);
        Check("it never takes a press (raycasts off): a touch anywhere resumes", !panel.BlocksRaycasts);
        Check("it fades in over " + PauseDronePanel.FadeInSeconds + " s", panel.GroupAlpha > 0f && panel.GroupAlpha < 1f);
        panel.StepForTest(true, ship, .2f);
        Check("... to full", panel.GroupAlpha == 1f);
        var g = panel.CurrentGeometry;
        Check("the panel stays clear of the ship (" + g.panel + " vs ship y " + ship.y + ")",
              g.panel.yMax <= ship.y - ScreenInfo.Height * PauseDronePanel.ShipClearShare + 1f || g.panel.yMin >= ship.y + ScreenInfo.Height * PauseDronePanel.ShipClearShare - 1f || g.unit <= .26f);

        // a pick adds a drone while the panel is up (or between pauses): it re-reads
        DroneBuild.Recruit();
        panel.StepForTest(true, ship, 0f);
        Check("a new drone shows up in the list (version change) and the panel is laid out again for six rows", panel.RowsShown == 6 && panel.CurrentGeometry.rows == 6);

        panel.StepForTest(false, ship, 0f);
        Check("the finger down again: gone the SAME frame (it never delays a resume)", !panel.Showing && !panel.Visible && panel.GroupAlpha == 0f);
    }

    // THE WORLD'S LOOK: every world (Spire included) has its frame; the panel wears the run's world's, scales its border with the panel,
    // follows a world change, and tints nothing pink outside Space.
    static void Skin(PauseDronePanel panel)
    {
        int worlds = WorldManager.Worlds.Length;
        bool all = true; string missing = null;
        for (int w = 0; w < worlds; w++)
        {
            var s = Resources.Load<Sprite>("HudSkins/" + WorldManager.Worlds[w].displayName + "/dp_panel");
            if (s == null || s.border.x < 1f) { all = false; missing = WorldManager.Worlds[w].displayName; }
        }
        Check("every world has its frame art HudSkins/<World>/dp_panel with a sliced border (" + worlds + " worlds)" + (missing != null ? " (missing " + missing + ")" : ""), all);
        bool pink = false;
        for (int w = 0; w < WorldCue.Worlds; w++)
        {
            var c = PauseDronePanel.LineColour(w);
            if (w > 0 && WorldCue.IsPink(c)) pink = true;
            if (c.a < .99f) pink = true;
        }
        Check("the line text colour is in every world's palette, and pink in none outside Space", !pink && PauseDronePanel.LineColour(0) == AkiraPalette.Muted);
        Check("the level colours (rarity) are not pink either",
              !WorldCue.IsPink(DronePickDeck.RarityColour(PickRarity.Common)) && !WorldCue.IsPink(DronePickDeck.RarityColour(PickRarity.Rare)) &&
              !WorldCue.IsPink(DronePickDeck.RarityColour(PickRarity.Epic)) && !WorldCue.IsPink(DronePickDeck.RarityColour(PickRarity.Legendary)));

        int was = WorldManager.CurrentIndex;
        bool spireWas = WorldManager.SpireEnabled;
        try
        {
            WorldManager.SpireEnabled = true;   // (the editor default is off; release has Spire's frame live as world 8)
            var ship = new Vector2(540f, 500f);
            bool ok = true; string bad = null;
            foreach (int w in new[] { 0, 3, 5, 6, 7 })
            {
                WorldManager.CurrentIndex = w;
                panel.StepForTest(false, ship, 0f);
                panel.StepForTest(true, ship, .3f);
                int cw = HudSkin.CurrentWorld;
                bool here = panel.SkinWorld == cw && panel.FrameSprite == HudSkin.DeathPanel(cw) && panel.FrameSprite != null;
                float want = PauseDronePanel.FrameBorderUnits * panel.CurrentGeometry.unit;
                bool border = Mathf.Abs(panel.FrameBorderPx - want) < .5f;   // the sliced border is FrameBorderUnits wide at the panel's scale
                bool tint = panel.RowsShown > 0 && panel.LineColourAt(0) == PauseDronePanel.LineColour(cw);
                if (!(here && border && tint)) { ok = false; if (bad == null) bad = "world " + w + " skin " + here + " border " + border + " (" + panel.FrameBorderPx + " vs " + want + ") tint " + tint; }
            }
            Check("the panel wears the run's world's frame, scales its border with the panel and follows a world change" + (bad != null ? " (" + bad + ")" : ""), ok);
            Check("the pad keeps rows inside the frame's inner edge (pad >= half the border)", PauseDronePanel.PadUnits >= PauseDronePanel.FrameBorderUnits * .5f);
        }
        finally
        {
            WorldManager.SpireEnabled = spireWas;
            WorldManager.CurrentIndex = was;
            panel.StepForTest(false, new Vector2(540f, 500f), 0f);
        }
    }

    static void WhenItShows()
    {
        score.RunHasStarted = true;
        score.pauseCounter = 3;
        buttonClicks.playerDied = false;
        TouchInput.PressedOverride = () => false;
        Check("game rules: finger up, 3 pauses: it shows", PauseDronePanel.ShowNow());
        TouchInput.PressedOverride = () => true;
        Check("game rules: finger down: it does not", !PauseDronePanel.ShowNow());
        TouchInput.PressedOverride = () => false;
        score.pauseCounter = 0;
        Check("game rules: finger up with NO pauses left (the world keeps running): it does not", !PauseDronePanel.ShowNow());
        var open = typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true);
        score.pauseCounter = 3;
        open.Invoke(null, new object[] { true });
        Check("game rules: the REVIVE card open, finger up, 3 pauses: hidden", !PauseDronePanel.ShowNow());
        score.pauseCounter = 0;
        Check("game rules: the REVIVE card open with no pauses left: hidden", !PauseDronePanel.ShowNow());
        open.Invoke(null, new object[] { false });
        score.pauseCounter = 3;
        Check("game rules: the card answered: it shows again", PauseDronePanel.ShowNow());
        score.pauseCounter = 3;
        TouchInput.PressedOverride = null;
    }

    // THE DRONES BUTTON: opens and closes the panel, every pause starts closed, a press on it is not the game's, hidden
    // wherever the panel could not show.
    static void Button(PauseDronePanel panel)
    {
        var made = new List<GameObject>();
        var pressedWas = TouchInput.PressedOverride; var atWas = TouchInput.PositionOverride; var holdWas = TouchInput.UiHoldAt;
        try
        {
            foreach (var name in new[] { "replayWhenPausedButton", "mainMenuWhenPausedButton" })
                if (SceneUtil.FindAny(name) == null) made.Add(new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button)));
            var go = new GameObject("~PauseQuickActions"); made.Add(go);
            var actions = go.AddComponent<PauseQuickActions>();
            bool finger = false;
            Vector2 at = new Vector2(-500f, -500f);
            TouchInput.PressedOverride = () => finger;
            TouchInput.PositionOverride = () => at;
            score.RunHasStarted = true; score.pauseCounter = 3;
            buttonClicks.playerDied = false; startMenu.youAreInTutorial = false;
            _ = TouchInput.IsPressed;   // (a lifted finger)
            actions.SendMessage("Start");
            actions.SendMessage("Update");
            var drones = SceneUtil.FindAny(PauseQuickActions.DronesName);
            if (drones == null) { Check("the DRONES button exists", false); return; }
            made.Add(drones.transform.root.gameObject);
            var button = drones.GetComponent<UnityEngine.UI.Button>();
            Check("paused: the DRONES button shows and the panel starts closed", drones.activeSelf && !panel.Open);
            panel.SendMessage("LateUpdate");
            Check("... closed: nothing drawn", !panel.Showing);
            var glyph = drones.transform.Find("Glyph").GetComponent<UnityEngine.UI.Image>();
            Check("it wears its own glyph, the pair's size, untinted", glyph.sprite == HudSkin.HudDrones() && glyph.sprite != null && glyph.rectTransform.rect.width == PauseQuickActions.ButtonSize * PauseQuickActions.GlyphScale && glyph.color == Color.white);
            button.onClick.Invoke();
            panel.SendMessage("LateUpdate");
            Check("a tap opens the panel", panel.Open && panel.Showing);
            actions.SendMessage("Update");
            Check("open: the button holds its pressed look, no border", glyph.color == PauseQuickActions.PressedTint && glyph.rectTransform.localScale.x == PauseQuickActions.SelectedScale);
            button.onClick.Invoke();
            panel.SendMessage("LateUpdate");
            Check("a second tap closes it", !panel.Open && !panel.Showing);

            // Android Back undoes one level: with the panel open it closes the panel, it does not abandon the run
            var loadWas = BackNavigator.LoadScene;
            int layers = BackNavigator.LayerCount, left = 0;
            BackNavigator.LoadScene = scene => left++;
            try
            {
                button.onClick.Invoke();
                panel.SendMessage("LateUpdate");
                Check("open: the panel is a Back layer", panel.Open && BackNavigator.IsRegistered(panel) && BackNavigator.LayerCount == layers + 1);
                BackNavigator.Back();
                panel.SendMessage("LateUpdate");
                Check("Back closes the panel and the run goes on", !panel.Open && !panel.Showing && left == 0);
                Check("closed: no Back layer is left behind (the next Back is the run's)", !BackNavigator.IsRegistered(panel) && BackNavigator.LayerCount == layers);
                button.onClick.Invoke();
                panel.SendMessage("LateUpdate");
                finger = true; _ = TouchInput.IsPressed;
                panel.SendMessage("LateUpdate");
                Check("a resume closes it and drops the layer too", !panel.Open && !BackNavigator.IsRegistered(panel));
                finger = false; _ = TouchInput.IsPressed;
                panel.SendMessage("LateUpdate");
            }
            finally { BackNavigator.LoadScene = loadWas; BackNavigator.ResetHooks(); }

            // the press on it is the UI's until it lifts: never a finger to the game
            var rt = (RectTransform)drones.transform;
            Canvas.ForceUpdateCanvases();
            at = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            finger = true;
            Check("a press on DRONES is not the game's: no resume, no teleport, no ultimate, no pause spent", PauseQuickActions.IsScreenPointOnAction(at) && !TouchInput.IsPressed);
            at = new Vector2(-500f, -500f);
            Check("... even if it slides off before lifting", !TouchInput.IsPressed);
            finger = false;
            Check("... and lifting it is no new pause", !TouchInput.IsPressed);
            button.onClick.Invoke();
            panel.SendMessage("LateUpdate");
            finger = true;
            Check("a press anywhere else resumes", TouchInput.IsPressed);
            panel.SendMessage("LateUpdate");
            Check("... and closes the panel the same frame", !panel.Open && !panel.Showing);
            finger = false;
            _ = TouchInput.IsPressed;
            panel.SendMessage("LateUpdate");
            Check("the next pause starts closed", !panel.Open && !panel.Showing);

            bool Shown() { actions.SendMessage("Update"); return drones.activeSelf; }
            score.pauseCounter = 0;
            Check("no pauses left (the world keeps running): no button", !Shown());
            score.pauseCounter = 3;
            startMenu.youAreInTutorial = true;
            Check("tutorial: no button", !Shown());
            startMenu.youAreInTutorial = false; buttonClicks.playerDied = true;
            Check("dead / results: no button", !Shown());
            buttonClicks.playerDied = false;
            var open = typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true);
            open.Invoke(null, new object[] { true });
            Check("REVIVE card: no button", !Shown());
            open.Invoke(null, new object[] { false });
            Check("back after it", Shown());
            ShotAtoms.BeginRun(3);
            DroneSquad.BeginRun(0);
            Check("empty squad: no button", PauseDronePanel.AnyDrone() == false && !Shown());
        }
        finally
        {
            TouchInput.PressedOverride = pressedWas; TouchInput.PositionOverride = atWas; TouchInput.UiHoldAt = holdWas;
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        }
    }

    static void Source()
    {
        string src = System.IO.File.ReadAllText("Assets/Scripts/UI/PauseDronePanel.cs");
        Check("the panel hides in the frame the finger is down, and reads the catalog, not its own text",
              src.Contains("group.blocksRaycasts = false") && src.Contains("DroneTypes.Line(type, level)") && src.Contains("DroneTypes.Name(type)"));
        Check("no outline components (no outlines or line boxes on the panel)", !src.Contains("typeof(Outline)") && !src.Contains("GetComponent<Outline>"));
    }
}
