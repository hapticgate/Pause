using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Playtest bug (user, 2026-12-01): "the warning ... is on the right hand side off screen during boss fight and wide
// screen devices". The boss intro's WARNING slab slid out to x +1000 canvas units and stayed parked there, strobing,
// for the whole fight: off screen on a phone, but on a wide window (the 800x1200 Expand canvas is ~1900 units wide at
// 16:10) its left half sat over the right rail.
//
// Every warning card and chip, at its LARGEST pose, on every screen of the fit matrix (FitDevice.All: phones, tall
// phones, foldables, iPads) and every desktop window (FitDevice.Desktops: 16:9, 16:10 2560x1600, 21:9 2560x1080, 4:3),
// must lie inside the safe area AND the visible lane (TopBand.LaneRect: between the drawn rails):
//   * the danger cards (DangerCard -> WorldBanner.LayoutCard): ASCENT DENIED (the longest lock line), GRAVITY WELL
//     descent, the climb's INFO card -- their footprint over every intro pose (slam, overshoot, jitter)
//   * the boss warning (BossWarningHud): its banner card at its 1.12 snap, the chip at ChipMaxPunch, and the hand-off's
//     1.3 / 1.6-wide burst -- with no read-out and with a read-out so wide the chip drops under the icons
//   * the boss intro's WARNING slab (BossIntroUI.FitWarning) at rest and at its landing overshoot
// and, driven frame by frame, the live slab is where its fit says, and hidden once it has slid out (never parked).
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod WarningCardFitTest.Run
public static class WarningCardFitTest
{
    public static void Run() { TestHarness.Exit(Execute()); }

    static int fails, checks;
    static void Check(string what, bool ok)
    {
        checks++;
        if (!ok) { fails++; Debug.Log("[WARNFIT] FAIL  " + what); }
    }

    static IEnumerable<FitDevice> Devices()
    {
        foreach (var d in FitDevice.All) yield return d;
        foreach (var d in FitDevice.Desktops) yield return d;
    }

    static bool Inside(Rect outer, Rect inner, float tol = .5f)
    {
        return inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;
    }

    static string R(Rect r) { return "x " + r.xMin.ToString("F0") + ".." + r.xMax.ToString("F0") + ", y " + r.yMin.ToString("F0") + ".." + r.yMax.ToString("F0"); }

    static void InLane(string tag, Rect safe, Rect lane, Rect r)
    {
        Check(tag + " " + R(r) + " inside the safe area " + R(safe), Inside(safe, r));
        Check(tag + " " + R(r) + " inside the lane " + R(lane) + " (never under a rail, never off screen)", Inside(lane, r));
    }

    public static int Execute()
    {
        fails = 0; checks = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Check("the matrix has a 21:9 desktop window (desk-2560x1080)", FitDevice.Find("desk-2560x1080") != null);
            Check("the matrix has the 16:10 desk the user saw it on (desk-2560x1600)", FitDevice.Find("desk-2560x1600") != null);
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/Orbitron/Orbitron-Bold.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var d in Devices())
            {
                using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
                {
                    Cards(d, font);
                    BossHud(d);
                    IntroSlab(d);
                }
            }
            foreach (var id in new[] { "desk-2560x1600", "desk-2560x1080", "desk-1920x1080", "flip7-1080x2520", "r-1536x2048", "tab-1024x768" })
                IntroLive(FitDevice.Find(id) ?? FitDevice.Find("flip7-1080x2520"));
        }
        finally
        {
            Time.timeScale = 1f;
        }
        Debug.Log("[WARNFIT] " + checks + " checks, " + fails + " failed");
        return fails;
    }

    // ---- the danger cards ----
    static void Cards(FitDevice d, Font font)
    {
        var screen = new Vector2(d.w, d.h);
        Rect safe = d.Safe, lane = TopBand.LaneRect(safe, screen);
        string longest = AltitudeTuning.LockBanner(null);
        foreach (var w in WorldManager.Worlds)
        {
            string l = AltitudeTuning.LockBanner(w.displayName);
            if (l.Length > longest.Length) longest = l;
        }
        var cards = new[]
        {
            ("ASCENT DENIED card", AltitudeTuning.LockKickerFor(longest), longest, WorldBanner.Style.Alarm),
            ("GRAVITY WELL card", AltitudeTuning.DescentKicker, AltitudeTuning.DescentTitle, WorldBanner.Style.Alarm),
            ("climb INFO card", AltitudeTuning.ClimbKicker, AltitudeTuning.AscendBanner, WorldBanner.Style.Classic),
        };
        foreach (var c in cards)
        {
            var fit = WorldBanner.LayoutCard(c.Item2, c.Item3, c.Item4, screen, safe, font);
            string tag = d.id + ": " + c.Item1;
            Check(tag + " fits (type " + fit.FontSize + ")", fit.Fits);
            InLane(tag + " at its largest pose", safe, lane, fit.CardScreenRect);
        }
    }

    // ---- the boss warning's banner and chip ----
    static void BossHud(FitDevice d)
    {
        var screen = new Vector2(d.w, d.h);
        Rect safe = d.Safe, lane = TopBand.LaneRect(safe, screen);
        var band = TopBand.FrameFor(safe, screen);
        float s = PauseQuickActions.CanvasScaleFor(screen);
        Rect act = PauseQuickActions.ScreenRectFor(band, screen);
        var reads = new[]
        {
            ("no read-out", new Rect(band.left, band.top, 0f, 0f)),
            ("a read-out filling the band", new Rect(band.left, band.top - 177f * s, Mathf.Max(0f, act.xMin - band.left - 4f), 177f * s)),
        };
        foreach (var r in reads)
        {
            var l = BossWarningHud.ComputeLayout(safe, screen, r.Item2);
            string tag = d.id + " (" + r.Item1 + "): boss ";
            InLane(tag + "chip at its largest punch", safe, lane, l.chip);
            float burst = Mathf.Min(BossWarningHud.ChipBurst, l.chipBurst), wide = Mathf.Min(BossWarningHud.ChipBurstWide, l.chipBurst);
            InLane(tag + "chip's hand-off burst", safe, lane, l.ChipAt(burst, BossWarningHud.ChipBurst));
            InLane(tag + "chip's hand-off smear", safe, lane, l.ChipAt(wide, .4f));
            Check(tag + "chip's burst is never smaller than its punch (" + l.chipBurst.ToString("F2") + ")", l.chipBurst >= BossWarningHud.ChipMaxPunch - .001f);
            // the banner card snaps in at 1.12 wide (BossWarningHud.Animate), and leans 1.05 as it collapses
            float k = 1.12f;
            Rect snap = new Rect(l.banner.center.x - l.banner.width * k * .5f, l.banner.yMin, l.banner.width * k, l.banner.height);
            InLane(tag + "banner card at its 1.12 snap", safe, lane, snap);
        }
    }

    // ---- the boss intro's WARNING slab ----
    static void IntroSlab(FitDevice d)
    {
        var screen = new Vector2(d.w, d.h);
        Rect safe = d.Safe;
        var f = BossIntroUI.FitWarning(screen, safe);
        Rect lane = TopBand.LaneRect(safe, screen);
        InLane(d.id + ": boss intro WARNING slab at rest and overshoot (slab x" + f.SlabScale.ToString("F2") + ")", safe, lane, f.MaxScreenRect);
        float halfW = BossIntroUI.WarningSize.x * .5f * f.SlabScale * f.Scale;
        Check(d.id + ": the slab parks wholly off screen (centre " + (screen.x * .5f + f.OffX * f.Scale).ToString("F0") + " px)",
              screen.x * .5f + f.OffX * f.Scale - halfW >= screen.x && screen.x * .5f - f.OffX * f.Scale + halfW <= 0f);
        Check(d.id + ": the slab stays readable (x" + f.SlabScale.ToString("F2") + ", " + (BossIntroUI.WarningSize.x * f.SlabScale * f.Scale).ToString("F0") + " px wide)",
              f.SlabScale >= .5f);
    }

    // ---- the live intro: where its fit says, and gone (not parked) once it has slid out ----
    static void IntroLive(FitDevice d)
    {
        using (ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios))
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CameraFit.ComputeSize(5f, 2.85f, d.w, d.h);
            cam.aspect = (float)d.w / d.h;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            Time.timeScale = 0f;
            var ui = BossIntroUI.Play(BossCatalog.ForWorld(0));
            try
            {
                var screen = new Vector2(d.w, d.h);
                var f = BossIntroUI.FitWarning(screen, d.Safe);
                Rect lane = TopBand.LaneRect(d.Safe, screen);
                float settled = BossConfig.WarningAt + 3f * BossArt.Tick + .01f, outAt = BossConfig.NameCardAt;
                bool restOk = true, landOk = true;
                int restFrames = 0;
                string bad = "";
                const float Dt = 1f / 60f;
                for (int i = 0; i < 100000 && ui.Clock + Dt < outAt - .001f; i++)   // (stop before the frame that starts the exit slide)
                {
                    ui.Step(Dt);
                    if (ui.Clock < BossConfig.WarningAt + 2f * BossArt.Tick || !ui.WarningShown) continue;
                    var rt = ui.WarningRect;
                    Vector2 c = new Vector2(d.w * .5f, d.h * .5f) + rt.anchoredPosition * f.Scale;
                    Vector2 half = BossIntroUI.WarningSize * .5f * rt.localScale.x * f.Scale;
                    var r = Rect.MinMaxRect(c.x - half.x, c.y - half.y, c.x + half.x, c.y + half.y);
                    if (!Inside(lane, r) || !Inside(d.Safe, r)) { landOk = false; bad = R(r); }
                    if (ui.Clock >= settled)
                    {
                        restFrames++;
                        restOk &= (rt.anchoredPosition - f.Rest).sqrMagnitude < .01f && Mathf.Abs(rt.localScale.x - f.SlabScale) < .001f;
                    }
                }
                Check(d.id + ": live, the slab holds its fitted rest place (" + restFrames + " frames)", restFrames > 0 && restOk);
                Check(d.id + ": live, the slab's landing and hold stay inside the lane and safe area" + (landOk ? "" : " (" + bad + ")"), landOk);
                bool parkedHidden = true;
                for (int i = 0; i < 100000 && ui.Clock < BossIntroUI.FinishedAt + .5f; i++)
                {
                    ui.Step(Dt);
                    if (ui.Clock > BossConfig.NameCardAt + 3f * BossArt.Tick && ui.WarningShown) parkedHidden = false;
                }
                Check(d.id + ": once slid out the slab is hidden for the rest of the fight (never parked over a rail)", parkedHidden && !ui.WarningShown);
            }
            finally
            {
                ui.Close();
                Time.timeScale = 1f;
            }
        }
    }
}
