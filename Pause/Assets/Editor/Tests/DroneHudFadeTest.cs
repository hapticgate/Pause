using UnityEngine;

// The drone strip (ShotAtomHud) is hidden while the pilot flies, shown briefly on a gain, full when paused, hidden under the
// REVIVE card, in the tutorial and when dead. The drones round the ship are never touched.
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
        ShotAtoms.BeginRun(3);

        Check("pure: hidden in the tutorial, when dead, and while flying with nothing to show",
              ShotAtomHud.StripAlpha(false, false) == 1f && ShotAtomHud.StripAlpha(true, false) == 0f && ShotAtomHud.StripAlpha(false, true) == 0f &&
              ShotAtomHud.FlyingTarget(true, false, false) == 0f && ShotAtomHud.FlyingTarget(true, false, true) == 1f &&
              ShotAtomHud.FlyingTarget(true, true, false) == 1f && ShotAtomHud.FlyingTarget(false, false, false) == 1f);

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
                System.Action<float> run = seconds => { for (float x = 0f; x < seconds - 1e-5f; x += step) strip.StepFade(step); };
                strip.SendMessage("Update");
                run(.5f);
                Check("paused: the strip is full", strip.GroupAlpha == 1f && strip.PeekLeft == 0f);
                flying = true;
                run(.1f);
                float mid = strip.GroupAlpha;
                run(.2f);
                Check("flying: the strip fades out (" + mid.ToString("0.00") + " half way)", mid > .3f && mid < .7f && strip.GroupAlpha == 0f);

                DroneSquad.CollectCore(DroneMode.Straight);
                DroneSquad.CollectCore(DroneMode.Aimed);
                strip.SendMessage("Update");
                run(.2f);
                Check("a drone gained while flying: the strip shows", strip.GroupAlpha == 1f && strip.PeekLeft > 0f);
                run(ShotAtomHud.PeekSeconds - .4f);
                Check("... for about " + ShotAtomHud.PeekSeconds + " s", strip.GroupAlpha == 1f);
                run(.8f);
                Check("... then fades again", strip.GroupAlpha == 0f);

                ShotAtoms.SetLevel(0, ShotAtom.Twin, 2);
                strip.SendMessage("Update");
                run(.2f);
                Check("an upgrade caught while flying: the strip shows", strip.GroupAlpha == 1f);
                run(2f);
                Check("... then fades", strip.GroupAlpha == 0f);

                flying = false;
                run(.2f);
                Check("finger lifted: full", strip.GroupAlpha == 1f);

                var open = typeof(ReviveOffer).GetProperty("IsOpen").GetSetMethod(true);
                open.Invoke(null, new object[] { true });
                run(step);
                Check("under the REVIVE card: hidden at once", strip.GroupAlpha == 0f);
                open.Invoke(null, new object[] { false });
                run(.3f);
                Check("card gone: full again", strip.GroupAlpha == 1f);

                ScoreHud.FlyingSource = flyingWas;   // the game's own rule: the finger
                bool finger = true;
                TouchInput.PressedOverride = () => finger;
                run(.3f);
                Check("finger down (the game's own flying rule): hidden", strip.GroupAlpha == 0f);
                finger = false;
                run(.2f);
                Check("finger lifted: back", strip.GroupAlpha == 1f);
                TouchInput.PressedOverride = null;
            }
        }
        finally
        {
            TouchInput.PressedOverride = null;
            ScoreHud.FlyingSource = flyingWas;
            ScoreHud.FadeBlocked = blockedWas;
            ShotAtoms.BeginRun(3);
            startMenu.youAreInTutorial = tutWas; buttonClicks.playerDied = diedWas;
            if (stripToFree != null) Object.DestroyImmediate(stripToFree.gameObject);
            Object.DestroyImmediate(root);
        }
        Debug.Log("[DRONEFADE] failures: " + fails);
        return fails;
    }
}
