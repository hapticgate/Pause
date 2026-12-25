using UnityEditor.SceneManagement;
using UnityEngine;

// THE BOSS'S THREE-SECTION BAR (BossSectionBar).
//   * each section is exactly a third; the right one drains first; one big hit can cross (and break) two
//   * an emptied section breaks once, the last one is seen breaking before the bar goes, an escape takes the bar with it
//   * armour is part of the total and shows as the bar's colour
//   * on every screen shape the bar is inside the lane, under the score read-out, the level bar and the quick actions
public static class BossSectionBarTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BOSSBAR] PASS  " : "[BOSSBAR] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Thirds();
            OneThirdAtATime();
            ABigHitCrossesTwo();
            DeathBreaksTheLast();
            EscapeTakesIt();
            ArmourIsPartOfIt();
            Layouts();
        }
        finally
        {
            EnemyHp.PowerOverride = -1f;
            BossEncounter.ResetRun();
            PlayField.Reset();
            Time.timeScale = 1f;
        }
        Debug.Log("[BOSSBAR] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    static bool Near(float a, float b) { return Mathf.Abs(a - b) < 1e-3f; }

    static bool Fills(float f, float a, float b, float c)
    {
        return Near(BossSectionBar.Fill(0, f), a) && Near(BossSectionBar.Fill(1, f), b) && Near(BossSectionBar.Fill(2, f), c);
    }

    static void Thirds()
    {
        Check("full: three full sections, the right one current", Fills(1f, 1f, 1f, 1f) && BossSectionBar.Current(1f) == 2);
        Check("exactly 2/3: the third is empty, the second current", Fills(2f / 3f, 1f, 1f, 0f) && BossSectionBar.Current(2f / 3f) == 1);
        Check("exactly 1/3: two empty, the first current", Fills(1f / 3f, 1f, 0f, 0f) && BossSectionBar.Current(1f / 3f) == 0);
        Check("half: the middle one half drained", Fills(.5f, 1f, .5f, 0f) && BossSectionBar.Current(.5f) == 1);
        Check("nothing left", Fills(0f, 0f, 0f, 0f) && BossSectionBar.Current(0f) == -1);
    }

    static BossEncounter Start(float power = 0f)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        BossRails.Reset();
        PlayField.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
        EnemyHp.PowerOverride = power;
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, 0);
        BossEncounter.Begin(0, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        return e;
    }

    static BossSectionBar Bar(BossEncounter e) { return e.Actor != null ? e.Actor.GetComponent<BossSectionBar>() : null; }

    static void OneThirdAtATime()
    {
        var e = Start();
        var bar = Bar(e);
        Check("the boss wears the three-section bar, full and showing", bar != null && bar.Showing && bar.SectionFill(0) == 1f && bar.SectionFill(1) == 1f && bar.SectionFill(2) == 1f && bar.BreaksStarted == 0);
        if (bar == null) return;
        var a = bar.Root.Find("Frame0").GetComponent<SpriteRenderer>();
        var b = bar.Root.Find("Frame1").GetComponent<SpriteRenderer>();
        Check("each section wears the world's HUD frame, sliced, with a gap between them",
              a.drawMode == SpriteDrawMode.Sliced && a.transform.localScale == Vector3.one && Near(a.size.y, BossSectionBar.Height) && a.sprite.texture == HudSkin.Frame(0).texture &&
              b.transform.localPosition.x - a.transform.localPosition.x - a.size.x > BossSectionBar.Gap - 1e-3f);
        float third = e.MaxHearts / 3f;
        e.OnShipAttackHit(third - .5f);
        Check("just under a third gone: only the right section is drained, not broken", bar.SectionFill(2) > 0f && bar.SectionFill(2) < .2f && bar.SectionFill(1) == 1f && bar.BreaksStarted == 0);
        e.OnShipAttackHit(.75f);
        Check("past a third: it breaks (once), the middle one is current", bar.SectionFill(2) == 0f && bar.Breaking(2) && bar.BreaksStarted == 1 && bar.CurrentSection == 1);
        e.OnShipAttackHit(.25f);
        Check("further hits do not break it again", bar.BreaksStarted == 1);
        bar.Step(BossSectionBar.BreakSeconds + .01f);
        Check("the beat ends and the empty socket stays with the bar", !bar.AnyBreaking && bar.Showing && !bar.enabled);
    }

    static void ABigHitCrossesTwo()
    {
        var e = Start();
        var bar = Bar(e);
        if (bar == null) { Check("(a bar)", false); return; }
        e.OnShipAttackHit(e.MaxHearts * .75f);
        Check("one hit of three quarters breaks two sections and drains into the third",
              bar.BreaksStarted == 2 && bar.Breaking(1) && bar.Breaking(2) && bar.SectionFill(0) > 0f && bar.SectionFill(0) < 1f && bar.CurrentSection == 0);
    }

    static void DeathBreaksTheLast()
    {
        var e = Start();
        var bar = Bar(e);
        if (bar == null) { Check("(a bar)", false); return; }
        e.OnShipAttackHit(e.MaxHearts + 1f);
        Check("a killing blow breaks all three and they are seen breaking", e.Destroyed && bar.BreaksStarted == 3 && bar.Showing && bar.AnyBreaking);
        bar.Step(BossSectionBar.BreakSeconds + .01f);
        Check("... then the bar is gone", !bar.Showing);
    }

    static void EscapeTakesIt()
    {
        var e = Start();
        var bar = Bar(e);
        if (bar == null) { Check("(a bar)", false); return; }
        for (int i = 0; i < 4000 && e.State == BossEncounter.Phase.Fight; i++) e.Step(.1f, 1f);
        Check("an escaping boss takes its bar with it, nothing broken", e.State != BossEncounter.Phase.Fight && !bar.Showing && bar.BreaksStarted == 0);
    }

    static void ArmourIsPartOfIt()
    {
        var e = Start(1f);
        var bar = Bar(e);
        if (bar == null) { Check("(a bar)", false); return; }
        e.ReadHp(out float red, out float blue, out float crystal, out float max);
        Check("an armoured boss: full bar in the armour's colour", blue + crystal > 0f && bar.SectionFill(2) == 1f && bar.LastFill != WorldCue.Body(0));
        e.OnShipAttackHit(e.Shell.QuartersLeft * HeartDamage.Quarter);
        e.ReadHp(out red, out blue, out crystal, out max);
        Check("armour spent: its share came off the right section and the bar wears the cue colour",
              Near(bar.SectionFill(2), BossSectionBar.Fill(2, red / max)) && bar.SectionFill(2) < 1f && bar.LastFill == WorldCue.Body(0));
    }

    // Every screen shape: the bar against the HUD the scene really draws there, flying and paused.
    static void Layouts()
    {
        foreach (string id in new[] { "and-480x854", "and-720x1280", "flip7-1080x2520", "flip7-cover-948x1048", "desk-1100x800" })
        foreach (bool paused in new[] { false, true })
        {
            string where = id + (paused ? " paused" : " flying");
            var screen = new FitScreen { id = "boss-bar", scene = "gameS1", gameplayView = true, fullBleed = false, stage = rig =>
            {
                var styler = ScreenFitScreens.WorldBase(rig, 0, paused);
                PlayField.Reset();
                PlayField.UseHud(styler);
                var host = new GameObject("BarHost");
                var bar = BossSectionBar.Attach(host, new FullSource(), 0, "Space");
                rig.Sync();
                float ppu = rig.PixelsPerWorldUnit;
                var view = rig.WorldView;
                float w = bar.LastWidth * ppu, h = BossSectionBar.Height * ppu;
                var r = new Rect((bar.LastCentre.x - view.center.x) * ppu + rig.W * .5f - w * .5f, (bar.LastCentre.y - view.yMin) * ppu - h * .5f, w, h);
                var size = new Vector2(rig.W, rig.H);
                var lane = TopBand.LaneRect(rig.device.Safe, size);
                Check(where + ": inside the lane and the safe area " + r, r.xMin >= lane.xMin - 1f && r.xMax <= lane.xMax + 1f && r.yMax <= rig.device.Safe.yMax && r.yMin > rig.H * .5f);
                Check(where + ": each section wide enough to read (" + (w / 3f).ToString("0") + " px, " + h.ToString("0") + " px tall)", w / 3f >= Mathf.Min(rig.W, rig.H) * .1f && h >= 10f);
                var board = styler.GetComponent<ScoreHud>();
                if (board != null && board.BoardPanel != null) Clear(where, "the score board", r, rig.PixelRect(board.BoardPanel), HudStyler.BoardVisibleBottomPx(rig.PixelRect(board.BoardPanel)));
                Rect a = PauseQuickActions.ScreenRectFor(TopBand.FrameFor(rig.device.Safe, size, BossRails.InnerEdge, rig.device.Cutouts), size);
                Clear(where, "the quick actions", r, a, 0f);
                if (paused) Clear(where, "the DRONES button", r, PauseQuickActions.DronesRect(TopBand.FrameFor(rig.device.Safe, size, BossRails.InnerEdge, rig.device.Cutouts), size), 0f);
                if (board != null && board.BoardPanel != null)
                    for (int rows = 1; rows <= 3; rows++)
                    {
                        var line = ShotAtomHud.Compute(TopBand.FrameFor(rig.device.Safe, size), rig.device.Safe, size, rig.PixelRect(board.BoardPanel), 0, rows);
                        Clear(where, "the drone line (" + rows + " rows)", r, ShotAtomHud.BlockRect(line), 0f);
                    }
                var level = Object.FindFirstObjectByType<LevelBarHud>();
                if (level != null && level.Plate != null) Clear(where, "the level bar", r, rig.PixelRect(level.Plate.rectTransform), 0f);
                Object.DestroyImmediate(host);
                PlayField.Reset();
            } };
            var shot = ScreenFitRunner.Run(screen, FitDevice.Find(id), null, 0);
            Check(where + ": the screen staged" + (string.IsNullOrEmpty(shot.error) ? "" : " (" + shot.error + ")"), string.IsNullOrEmpty(shot.error));
        }
    }

    static void Clear(string where, string what, Rect bar, Rect hud, float below)
    {
        hud.yMin -= below;
        Check(where + ": clear of " + what + " (bar " + bar + " vs " + hud + ")", !bar.Overlaps(hud));
    }

    sealed class FullSource : IHpBarSource
    {
        public void ReadHp(out float red, out float blue, out float crystal, out float max) { red = max = 1300f; blue = crystal = 0f; }
        public bool BarAlive { get { return true; } }
    }
}
