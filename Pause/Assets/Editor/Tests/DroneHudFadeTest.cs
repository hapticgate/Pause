using UnityEngine;

// The drone strip (ShotAtomHud) NEVER fades (user: "drones shouldn't fade"): the score board goes see-through while the pilot flies
// (ScoreHud), the strip stays at full opacity flying or paused; it is hidden only in the tutorial and when dead.
//   Unity -batchmode -quit -projectPath Pause -executeMethod DroneHudFadeTest.Run
public static class DroneHudFadeTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DRONEFADE] PASS  " : "[DRONEFADE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();

        Check("pure: the strip is full whatever the board does, hidden only in the tutorial and when dead",
              ShotAtomHud.StripAlpha(false, false) == 1f && ShotAtomHud.StripAlpha(true, false) == 0f && ShotAtomHud.StripAlpha(false, true) == 0f);

        var flyingWas = ScoreHud.FlyingSource;
        var blockedWas = ScoreHud.FadeBlocked;
        bool tutWas = startMenu.youAreInTutorial, diedWas = buttonClicks.playerDied;
        startMenu.youAreInTutorial = false; buttonClicks.playerDied = false;
        ShotAtomHud stripToFree = null;
        var root = new GameObject("~DroneFadeRoot", typeof(RectTransform), typeof(Canvas));
        try
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf");
            var panel = new GameObject("Model Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root.transform, false);
            panel.sizeDelta = new Vector2(351f, 91f);
            var rows = new GameObject("PanelTexts", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup)).GetComponent<RectTransform>();
            rows.SetParent(panel, false);
            rows.sizeDelta = new Vector2(323f, 73f);
            System.Func<string, string, UnityEngine.UI.Text> row = (name, text) =>
            {
                var tx = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
                tx.transform.SetParent(rows, false);
                tx.font = font; tx.fontSize = ScoreHud.FontSize; tx.text = text;
                return tx;
            };
            var speed = row("SpeedText", "SPEED  60");
            row(ScoreHud.LoopRowName, "PAUSES  5");
            var hud = ScoreHud.Attach(root, speed);
            ScoreHud.AttachStatusRow(root, speed);
            if (hud == null || hud.BoardGroup == null) Check("the board's fade group exists", false);
            else
            {
                var strip = new GameObject("~ShotAtomHud").AddComponent<ShotAtomHud>();
                stripToFree = strip;
                strip.BuildForTest();
                strip.ClearPulsesForTest();
                bool flying = false;
                ScoreHud.FlyingSource = () => flying;
                ScoreHud.FadeBlocked = () => false;
                const float step = 1f / 60f;
                float t = 80f;
                System.Action<float> run = seconds =>
                {
                    for (float x = 0f; x < seconds - 1e-5f; x += step) { t += step; hud.TickBoardFade(t, step, 3, false); strip.ApplyFadeForTest(); }
                };
                run(.5f);
                Check("paused: board and strip full", hud.BoardGroup.alpha == 1f && strip.GroupAlpha == 1f);
                flying = true;
                bool full = true;
                for (int i = 0; i < 60; i++) { run(step); full &= strip.GroupAlpha == 1f; }
                Check("flying: the board fades to " + ScoreHud.FlyingAlpha + " (" + hud.BoardGroup.alpha.ToString("0.00") + ") and the drone strip stays at full every frame",
                      Mathf.Approximately(hud.BoardGroup.alpha, ScoreHud.FlyingAlpha) && full);
                // FINGER DOWN through the strip's own Update: it comes back to full every frame, whatever dimmed it
                bool finger = true;
                TouchInput.PressedOverride = () => finger;
                strip.ForceAlphaForTest(.2f);
                strip.SendMessage("Update");
                Check("finger down: a strip somehow dimmed is back at full on its next frame", strip.GroupAlpha == 1f);
                ScoreHud.FlyingSource = flyingWas;   // the game's own rule: the finger
                bool allFull = true;
                for (int i = 0; i < 60; i++) { t += step; hud.TickBoardFade(t, step, 3, false); strip.SendMessage("Update"); allFull &= strip.GroupAlpha == 1f; }
                Check("finger down (the game's own flying rule): the board fades to " + ScoreHud.FlyingAlpha + " (" + hud.BoardGroup.alpha.ToString("0.00") + ") and the drone strip stays at alpha 1 every frame",
                      Mathf.Approximately(hud.BoardGroup.alpha, ScoreHud.FlyingAlpha) && allFull);
                finger = false;
                for (int i = 0; i < 20; i++) { t += step; hud.TickBoardFade(t, step, 3, false); strip.SendMessage("Update"); }
                Check("finger lifted: board full, strip full", hud.BoardGroup.alpha == 1f && strip.GroupAlpha == 1f);
                TouchInput.PressedOverride = null;
                string src = System.IO.File.ReadAllText("Assets/Scripts/UI/ShotAtomHud.cs");
                Check("the strip's code reads no board alpha and has no fade", !src.Contains("BoardAlpha") && !src.Contains("FlyingAlpha"));
            }
        }
        finally
        {
            TouchInput.PressedOverride = null;
            ScoreHud.FlyingSource = flyingWas;
            ScoreHud.FadeBlocked = blockedWas;
            startMenu.youAreInTutorial = tutWas; buttonClicks.playerDied = diedWas;
            if (stripToFree != null) Object.DestroyImmediate(stripToFree.gameObject);
            Object.DestroyImmediate(root);
        }
        Debug.Log("[DRONEFADE] failures: " + fails);
        return fails;
    }
}
