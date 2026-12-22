using System;
using System.IO;
using UnityEngine;

// Spire popups + the atlas log's WORLDS list, 1080 x 2520 (flip7-1080x2520):
//   spire_elite_down.png   in a Spire run: "+N  ELITE DOWN x2", the DEATH COMBO / DOMINO banners and a CHAIN word in the world's cobalt cue
//   space_elite_down.png   the same popup in Space (the one world that keeps pink), for contrast
//   atlas_worlds_spire.png the WORLDS tab scrolled to the Spire card, with the Spire switch flipped AFTER the catalogue was first built
//   SPIRE_POPUP_DIR = output folder (default Builds/SpirePopupAtlas)
//   scripts/unity-batch.sh -executeMethod SpirePopupAtlasCapture.Run   (needs a GPU: no -nographics)
public static class SpirePopupAtlasCapture
{
    public static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("SPIRE_POPUP_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/SpirePopupAtlas";
        Directory.CreateDirectory(dir);
        var device = FitDevice.Find("flip7-1080x2520");
        // the staleness the capture rigs hit: the catalogue is built with Spire OFF, the switch is flipped afterwards
        WorldManager.SpireEnabled = false;
        Debug.Log("[SPIREPOP] catalogue built with Spire off: world_spire listed = " + (AtlasLog.Find("world_spire") != null));
        WorldManager.SpireEnabled = true;
        try
        {
            using (new TestHarness.Sandbox())
            {
                Shoot(device, dir, "spire_elite_down", s => ElitePopups(s, 7));
                Shoot(device, dir, "space_elite_down", s => ElitePopups(s, 0));
                Shoot(device, dir, "atlas_worlds_spire", AtlasWorlds);
            }
        }
        finally { WorldManager.SpireEnabled = false; AtlasLogCatalogue.ResetForTests(); }
        UnityEditor.EditorApplication.Exit(0);
    }

    static void Shoot(FitDevice device, string dir, string name, Action<ScreenFitRig> stage)
    {
        var screen = new FitScreen { id = name, scene = name.Contains("atlas") ? "startS4" : "gameS1", fullBleed = true, title = name, gameplayView = !name.Contains("atlas"), stage = stage };
        try
        {
            var shot = ScreenFitRunner.Run(screen, device, Path.Combine(dir, name + ".png"), 0);
            Debug.Log("[SPIREPOP] " + name + " err=" + shot.error);
        }
        catch (Exception e) { Debug.Log("[SPIREPOP] " + name + " failed: " + e); }
    }

    static void ElitePopups(ScreenFitRig rig, int world)
    {
        ScreenFitScreens.HudVet(world).stage(rig);
        var hud = ScoreHud.Current ?? UnityEngine.Object.FindFirstObjectByType<ScoreHud>();
        var cam = Camera.main;
        float h = cam.orthographicSize, w = h * cam.aspect;
        hud.ShowPopup(400, new Vector3(w * .2f, -h * .4f, 0f), RunScore.Source.Elite);
        hud.ShowPopup(60, new Vector3(-w * .5f, -h * .1f, 0f), RunScore.Source.Kill);
        hud.ShowBanner(ScoreHud.DeathComboLabel(1800), WorldCue.Accent(world), 54 /* (a MEGA combo: an ordinary one is amber) */, 1.4f, .05f);
        hud.ShowBanner(ScoreHud.MegaDominoLabel, WorldCue.Accent(world), 54, 1.4f, .16f);
        for (int i = 0; i < 12; i++) hud.StepPopups(1f / 30f);
        Canvas.ForceUpdateCanvases();
        rig.Ignore("MainMenuCanvas");
    }

    static void AtlasWorlds(ScreenFitRig rig)
    {
        ScreenFitScreens.Find("codex-world-detail").stage(rig);
        var panel = AtlasLogPanel.Current;
        panel.ShowTab(4);   // WORLDS (as AtlasLogThumbCapture)
        panel.SkipAnimations();
        panel.ApplyLayout(AtlasLogPanel.PageSafeUnits(panel.GetComponent<Canvas>()));
        panel.SkipAnimations();
        for (int i = 0; i < panel.VisibleCards; i++)
            if (panel.CardEntry(i).id == "world_spire")
            {
                float centre = -panel.CardRect(i).anchoredPosition.y;
                panel.SetScrollY(Mathf.Clamp(centre - panel.Viewport.rect.height * .5f, 0f, panel.MaxScroll));
            }
        panel.SkipAnimations();
        Canvas.ForceUpdateCanvases();
        rig.Ignore("MainMenuCanvas");
    }
}
