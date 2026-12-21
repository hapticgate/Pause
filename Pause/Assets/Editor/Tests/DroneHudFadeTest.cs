using UnityEngine;

// The drone strip (ShotAtomHud) is see-through exactly like the score board: faded while the pilot flies, full when paused.
// It reads ScoreHud.BoardAlpha, the alpha the board's own CanvasGroup was just given by ScoreHud.TickBoardFade (the same
// constants, steps and notice rules), so the two can never drift apart.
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

        // pure: the strip's alpha is the board's, hidden only in the tutorial and on death
        foreach (float a in new[] { ScoreHud.FlyingAlpha, .5f, 1f })
            Check("strip alpha follows the board at " + a, ShotAtomHud.StripAlpha(false, false, a) == a);
        Check("hidden in the tutorial and when dead", ShotAtomHud.StripAlpha(true, false, 1f) == 0f && ShotAtomHud.StripAlpha(false, true, 1f) == 0f);

        // built: a board and a strip, driven through flying / paused / a notice
        var root = new GameObject("~DroneFadeRoot", typeof(RectTransform), typeof(Canvas));
        var flyingWas = ScoreHud.FlyingSource;
        bool tutWas = startMenu.youAreInTutorial, diedWas = buttonClicks.playerDied;
        startMenu.youAreInTutorial = false; buttonClicks.playerDied = false;
        ShotAtomHud stripToFree = null;
        var blockedWas = ScoreHud.FadeBlocked;
        try
        {
            // the board built on the real read-out's shape, as ScoreHudStatusTest builds it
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
            if (hud == null || hud.BoardGroup == null)
            {
                Check("the board's fade group exists", false);
            }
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
                System.Action<float, int> run = (seconds, hearts) =>
                {
                    for (float x = 0f; x < seconds - 1e-5f; x += step) { t += step; hud.TickBoardFade(t, step, hearts, false); strip.ApplyFadeForTest(); }
                };
                System.Func<string> both = () => "board " + hud.BoardGroup.alpha.ToString("0.00") + " strip " + strip.GroupAlpha.ToString("0.00");

                run(.5f, 3);
                Check("paused: strip and board at full (" + both() + ")", hud.BoardGroup.alpha == 1f && strip.GroupAlpha == 1f);
                flying = true;
                bool same = true;
                for (int i = 0; i < 30; i++) { run(step, 3); same &= Mathf.Approximately(strip.GroupAlpha, hud.BoardGroup.alpha); }
                Check("flying: the strip fades in lockstep with the board, frame by frame, to " + ScoreHud.FlyingAlpha + " (" + both() + ")",
                      same && Mathf.Approximately(strip.GroupAlpha, ScoreHud.FlyingAlpha));
                flying = false;
                run(.06f, 3);
                float mid = strip.GroupAlpha;
                run(.1f, 3);
                Check("paused again: the strip returns to full over " + ScoreHud.FadeInSeconds + " s like the board (" + mid.ToString("0.00") + " half way)",
                      mid > .5f && mid < .9f && strip.GroupAlpha == 1f && hud.BoardGroup.alpha == 1f);

                flying = true;
                run(.4f, 3);
                run(step, 2);
                Check("a heart lost while flying lifts the board and the strip together", strip.GroupAlpha == 1f && hud.BoardGroup.alpha == 1f);
                run(ScoreHud.NoticeSeconds + .3f, 2);
                Check("... then both fade again (" + both() + ")", Mathf.Approximately(strip.GroupAlpha, ScoreHud.FlyingAlpha) && Mathf.Approximately(hud.BoardGroup.alpha, ScoreHud.FlyingAlpha));
                Check("a drone flash on the strip (pure): the strip alone is full, the board untouched", ShotAtomHud.StripAlpha(false, false, ScoreHud.FlyingAlpha, true) == 1f &&
                      hud.BoardGroup.alpha == ScoreHud.FlyingAlpha);

                ScoreHud.FadeBlocked = () => true;
                run(.2f, 3);
                Check("blocked (tutorial run / death): both full (" + both() + ")", strip.GroupAlpha == 1f && hud.BoardGroup.alpha == 1f);

                string src = System.IO.File.ReadAllText("Assets/Scripts/UI/ShotAtomHud.cs");
                Check("the strip reads the board's alpha and has no fade of its own", src.Contains("ScoreHud.BoardAlpha") && !src.Contains("StepBoardAlpha") && !src.Contains("FlyingAlpha"));
            }
        }
        finally
        {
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
