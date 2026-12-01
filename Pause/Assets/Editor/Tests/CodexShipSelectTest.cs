using System;
using System.Diagnostics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Tapping a ship in the codex must show it at once. Times the SHIPS tab and
// selecting every ship (Stopwatch + managed allocation around the tap and its
// first frame), then the worst single frame of the detail view's next
// seconds, cold (the hull's colour sheets freed underneath, as a scene load or
// the home-screen traffic does) and again on a reselect.
public static class CodexShipSelectTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CSS] PASS  " : "[CSS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public const float Frame = 1f / 60f;
    public const float WatchSeconds = 4f;     // past the first colour round (tellGap 1.5..2.5 s)

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetString("HasDoneTut", "true");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var es = new GameObject("TestEventSystem", typeof(EventSystem));
        DeveloperUnlocks.SetEnabled(true);   // every ship discovered
        Codex.Reload();
        ShipHullArt.ReleaseUnusedSkins();
        CodexPanel panel = null;
        try
        {
            panel = CodexPanel.Open(CodexUi.FindFont());
            panel.SkipAnimations();
            Measure(panel);
        }
        finally
        {
            DeveloperUnlocks.SetEnabled(false);
            Codex.Reload();
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
            Object.DestroyImmediate(es);
            ShipHullArt.ReleaseUnusedSkins();
        }
        Debug.Log("[CSS] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    struct Sample { public double ms; public long bytes; public double worstMs; }

    static void Measure(CodexPanel panel)
    {
        // The tab itself.
        var sw = Stopwatch.StartNew();
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        panel.ShowCategory(CodexCategory.Ships);
        panel.SkipAnimations();
        panel.TickAnimations(Frame);
        sw.Stop();
        Debug.Log("[CSS] TIME tab SHIPS: " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, " +
                  (GC.GetAllocatedBytesForCurrentThread() - b0) / 1024 + " KB");
        Check("the SHIPS tab lists every ship", panel.VisibleCards == ShipId.Count);

        int n = panel.VisibleCards;
        double coldTotal = 0, warmTotal = 0, coldMax = 0, warmMax = 0, worstAny = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool cold = pass == 0;
            for (int i = 0; i < n; i++)
            {
                var e = panel.CardEntry(i);
                if (cold) ShipHullArt.ReleaseUnusedSkins();   // a scene load / the traffic freed the colours
                var s = Select(panel, e);
                // reselect: the same ship again, straight after going back
                Sample again = default(Sample);
                if (!cold) again = Select(panel, e);
                string key = ShipId.KeyOf(CodexCatalogue.ShipIndex(e.id));
                Debug.Log("[CSS] TIME " + (cold ? "cold " : "warm ") + key + ": select " + s.ms.ToString("0.0") + " ms (" +
                          s.bytes / 1024 + " KB), worst frame of the next " + WatchSeconds + " s " + s.worstMs.ToString("0.0") + " ms" +
                          (cold ? "" : "; reselect " + again.ms.ToString("0.0") + " ms, worst " + again.worstMs.ToString("0.0") + " ms"));
                if (cold) { coldTotal += s.ms; coldMax = Math.Max(coldMax, s.ms); }
                else { warmTotal += s.ms; warmMax = Math.Max(warmMax, Math.Max(s.ms, again.ms)); }
                worstAny = Math.Max(worstAny, s.worstMs);
            }
        }
        Debug.Log("[CSS] TIME summary: cold select avg " + (coldTotal / n).ToString("0.0") + " ms max " + coldMax.ToString("0.0") +
                  " ms; warm select avg " + (warmTotal / n).ToString("0.0") + " ms max " + warmMax.ToString("0.0") +
                  " ms; worst detail frame " + worstAny.ToString("0.0") + " ms");

        panel.Close();
        panel.SkipAnimations();
    }

    // Taps ship `e` (detail + its first frame), then plays WatchSeconds of
    // the detail at 60 fps, and goes back to the grid.
    static Sample Select(CodexPanel panel, CodexEntry e)
    {
        var s = new Sample();
        var sw = Stopwatch.StartNew();
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        panel.ShowDetail(e);
        panel.SkipAnimations();
        panel.TickAnimations(Frame);
        sw.Stop();
        s.ms = sw.Elapsed.TotalMilliseconds;
        s.bytes = GC.GetAllocatedBytesForCurrentThread() - b0;
        for (float t = 0f; t < WatchSeconds; t += Frame)
        {
            sw.Restart();
            panel.TickAnimations(Frame);
            sw.Stop();
            s.worstMs = Math.Max(s.worstMs, sw.Elapsed.TotalMilliseconds);
        }
        panel.ShowGrid();
        panel.SkipAnimations();
        return s;
    }
}
