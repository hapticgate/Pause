using System;
using System.Diagnostics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Tapping a ship in the atlas log must show it at once. Times the SHIPS tab and
// selecting every ship (Stopwatch + managed allocation around the tap and its
// first frame), then the worst single frame of the detail view's next
// seconds, cold (the hull's colour sheets freed underneath, as a scene load or
// the home-screen traffic does) and again on a reselect.
//
// The lag was AtlasLogAnimations.Ship decoding (PNG + GPU compress) every colour
// sheet of a ship as it built the animation: for every card of the SHIPS tab,
// and again for the detail's colour round whenever the shared sheets had been
// freed. Now the tap shows the stock idle at once and the colours come in as
// AtlasLogShipColours' small strips, one skin per warm step after the tap. Holds:
//   - selecting a ship (the tap and its first frame) stays within SelectBudgetMs
//     and decodes nothing; the SHIPS tab decodes nothing
//   - the detail view decodes at most one skin in any frame, and the colour
//     round plays with the atlas log's own cut of every skin
//   - reselecting a ship decodes nothing; at most MaxShips ships' strips live
//   - closing the atlas log frees every strip
//   - the shared hull sheets (title traffic, dock, the run's roll) are left alone
public static class AtlasLogShipSelectTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CSS] PASS  " : "[CSS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public const float Frame = 1f / 60f;
    // Past the whole first colour round: it is due 1.5..2.5 s in (ShipColourGap),
    // waits for the loop's key pose, then shows each colour for two idle loops.
    public const float WatchSeconds = 16f;
    // A tap shows the ship within a frame or two. Generous for the CI runner's
    // software GL (the old cold tap decoded four 2304x768 sheets: 100s of ms).
    public const double SelectBudgetMs = 34.0;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetString("HasDoneTut", "true");
        // No last stand on record: the editor shares PlayerPrefs with the Mac player, and a saved run flown in a colour
        // makes the LAST STAND card (AtlasLogCatalogue.LastStandArt) decode that skin's shared sheet as the atlas log opens, which
        // the cold pass's ReleaseUnusedSkins then frees: the shared-sheet count would move for a reason that isn't the
        // ships under test. The sandbox puts the record back on Dispose.
        PlayerPrefs.DeleteKey(KillCamArchive.PrefsKey);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var es = new GameObject("TestEventSystem", typeof(EventSystem));
        DeveloperUnlocks.SetEnabled(true);   // every ship discovered
        AtlasLog.Reload();
        ShipHullArt.ReleaseUnusedSkins();
        AtlasLogPanel panel = null;
        try
        {
            panel = AtlasLogPanel.Open(AtlasLogUi.FindFont());
            panel.SkipAnimations();
            Measure(panel);
        }
        finally
        {
            DeveloperUnlocks.SetEnabled(false);
            AtlasLog.Reload();
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
            Object.DestroyImmediate(es);
            ShipHullArt.ReleaseUnusedSkins();
        }
        Debug.Log("[CSS] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    struct Sample
    {
        public double ms; public long bytes; public double worstMs;
        public int tapDecodes, decodes, mostInAFrame, colourShown;
        public Sprite shownAtTap;
    }

    static void Measure(AtlasLogPanel panel)
    {
        // The tab itself.
        int sharedBefore = ShipHullArt.LoadedSkinSheets;
        int dec0 = AtlasLogShipColours.Decodes;
        var sw = Stopwatch.StartNew();
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        panel.ShowCategory(AtlasLogCategory.Ships);
        panel.SkipAnimations();
        panel.TickAnimations(Frame);
        sw.Stop();
        Debug.Log("[CSS] TIME tab SHIPS: " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, " +
                  (GC.GetAllocatedBytesForCurrentThread() - b0) / 1024 + " KB");
        Check("the SHIPS tab lists every ship", panel.VisibleCards == ShipId.Count);
        Check("the SHIPS tab decodes no colour (" + (AtlasLogShipColours.Decodes - dec0) + " atlas log strips, shared skin sheets " +
              sharedBefore + " -> " + ShipHullArt.LoadedSkinSheets + ")",
              AtlasLogShipColours.Decodes == dec0 && ShipHullArt.LoadedSkinSheets == sharedBefore);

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
                string key = ShipId.KeyOf(AtlasLogCatalogue.ShipIndex(e.id));
                Debug.Log("[CSS] TIME " + (cold ? "cold " : "warm ") + key + ": select " + s.ms.ToString("0.0") + " ms (" +
                          s.bytes / 1024 + " KB), worst frame of the next " + WatchSeconds + " s " + s.worstMs.ToString("0.0") + " ms" +
                          (cold ? "" : "; reselect " + again.ms.ToString("0.0") + " ms, worst " + again.worstMs.ToString("0.0") + " ms"));
                if (cold) { coldTotal += s.ms; coldMax = Math.Max(coldMax, s.ms); }
                else { warmTotal += s.ms; warmMax = Math.Max(warmMax, Math.Max(s.ms, again.ms)); }
                worstAny = Math.Max(worstAny, s.worstMs);

                int id = AtlasLogCatalogue.ShipIndex(e.id);
                int colours = ShipSkins.CountFor(id) - 1;
                Check((cold ? "cold " : "warm ") + key + ": the tap decodes nothing (" + s.tapDecodes + ")", s.tapDecodes == 0);
                Check((cold ? "cold " : "warm ") + key + ": the tap shows the stock idle at once",
                      s.shownAtTap == ShipHullArt.Get(id, ShipSkins.Stock, 0, 0));
                Check((cold ? "cold " : "warm ") + key + ": at most one skin decoded in any frame (" + s.mostInAFrame + ")",
                      s.mostInAFrame <= 1);
                Check((cold ? "cold " : "warm ") + key + ": its colour round played (" + s.colourShown + "/" + colours + " colours)",
                      s.colourShown == colours);
                if (cold) Check("cold " + key + ": every colour decoded once (" + s.decodes + "/" + colours + ")", s.decodes == colours);
                else Check("warm " + key + ": reselect decodes nothing (" + again.decodes + ")", again.decodes == 0 && again.tapDecodes == 0);
                Check(key + ": at most " + AtlasLogShipColours.MaxShips + " ships' colours held (" + AtlasLogShipColours.LoadedShips + ")",
                      AtlasLogShipColours.LoadedShips <= AtlasLogShipColours.MaxShips);
                Check(key + ": the shared skin sheets are untouched (" + ShipHullArt.LoadedSkinSheets + ")",
                      ShipHullArt.LoadedSkinSheets == sharedBefore);
            }
            if (cold)
            {
                // The ships just viewed are kept: going back to the last one decodes nothing.
                var last = panel.CardEntry(n - 1);
                var re = Select(panel, last);
                Check("reselecting the last ship viewed decodes nothing (" + re.decodes + ")", re.decodes == 0);
            }
        }
        Check("cold select within " + SelectBudgetMs + " ms (max " + coldMax.ToString("0.0") + ")", coldMax <= SelectBudgetMs);
        Check("warm select within " + SelectBudgetMs + " ms (max " + warmMax.ToString("0.0") + ")", warmMax <= SelectBudgetMs);
        Debug.Log("[CSS] TIME summary: cold select avg " + (coldTotal / n).ToString("0.0") + " ms max " + coldMax.ToString("0.0") +
                  " ms; warm select avg " + (warmTotal / n).ToString("0.0") + " ms max " + warmMax.ToString("0.0") +
                  " ms; worst detail frame " + worstAny.ToString("0.0") + " ms");

        Check("the atlas log holds colours while open (" + AtlasLogShipColours.LoadedStrips + " strips)", AtlasLogShipColours.LoadedStrips > 0);
        panel.Close();
        panel.SkipAnimations();
        Check("closing the atlas log frees every colour strip (" + AtlasLogShipColours.LoadedStrips + " left, " +
              AtlasLogShipColours.LoadedShips + " ships)", AtlasLogShipColours.LoadedStrips == 0 && AtlasLogShipColours.LoadedShips == 0);
        Check("closing the atlas log leaves the shared skin sheets alone", ShipHullArt.LoadedSkinSheets == sharedBefore);

        CheckStripPixels();
        CheckSharedArtUntouched();
    }

    // The atlas log's strip is the skin's intact idle row: each drawing matches
    // the game's own frame (ShipHullArt.Get, state 0) far closer than the
    // wrecked one (state 2), so the crop took the right row and columns.
    static void CheckStripPixels()
    {
        foreach (int id in new[] { ShipId.Starter, 16 })
        {
            if (ShipSkins.CountFor(id) < 2) continue;
            for (int k = 0; k < ShipSkins.PerShip + 2 && !AtlasLogShipColours.Warm(id); k++) { }
            for (int d = 0; d < ShipHullArt.IdleDrawings; d += 5)
            {
                var mine = AtlasLogShipColours.Drawing(id, 1, d);
                var intact = ShipHullArt.Get(id, 1, 0, d);
                var wreck = ShipHullArt.Get(id, 1, ShipHullArt.States - 1, d);
                float same = Diff(mine, intact), other = Diff(mine, wreck);
                Check(ShipId.KeyOf(id) + " drawing " + d + ": the atlas log strip is the intact frame (diff " + same.ToString("0.000") +
                      " vs wreck " + other.ToString("0.000") + ")", mine != null && same < .03f && same < other);
            }
        }
        AtlasLogShipColours.ReleaseAll();
        ShipHullArt.ReleaseUnusedSkins();
    }

    const int Probe = 64;

    static float Diff(Sprite a, Sprite b)
    {
        if (a == null || b == null) return 1f;
        var pa = Read(a);
        var pb = Read(b);
        double sum = 0;
        for (int i = 0; i < pa.Length; i++)
            sum += Math.Abs(pa[i].r - pb[i].r) + Math.Abs(pa[i].g - pb[i].g) + Math.Abs(pa[i].b - pb[i].b) + Math.Abs(pa[i].a - pb[i].a);
        return (float)(sum / (pa.Length * 4.0 * 255.0));
    }

    // The sprite's rect of its texture, resampled to Probe x Probe on the GPU.
    static Color32[] Read(Sprite s)
    {
        var t = s.texture;
        var r = s.textureRect;
        var rt = RenderTexture.GetTemporary(Probe, Probe, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(t, rt, new Vector2(r.width / t.width, r.height / t.height), new Vector2(r.x / t.width, r.y / t.height));
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var read = new Texture2D(Probe, Probe, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, Probe, Probe), 0, 0);
        read.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var px = read.GetPixels32();
        Object.DestroyImmediate(read);
        return px;
    }

    // The game's own art paths still work beside the atlas log: the flying
    // ship's prewarm (hull + roll), and the title traffic's colourway decode.
    static void CheckSharedArtUntouched()
    {
        int id = ShipId.Starter;
        AtlasLogShipColours.Warm(id);
        ShipHullArt.Prewarm(id);
        Check("the run's prewarm still cuts the hull and its roll beside the atlas log",
              ShipHullArt.Get(id, 0, 0) != null && ShipHullArt.Roll(id, ShipSkins.Shown(id), 0, 3) != null);
        var traffic = ShipHullArt.Get(id, 1, 0, 0);
        Check("a shared skin sheet still decodes beside the atlas log's strips", traffic != null && ShipHullArt.IsSkinLoaded(id, 1));
        AtlasLogShipColours.ReleaseAll();
        Check("the atlas log freeing its strips leaves the shared sheet and its frames alive",
              traffic != null && traffic.texture != null && ShipHullArt.IsSkinLoaded(id, 1));
        ShipHullArt.ReleaseUnusedSkins();
    }

    // Taps ship `e` (detail + its first frame), then plays WatchSeconds of
    // the detail at 60 fps, and goes back to the grid.
    static Sample Select(AtlasLogPanel panel, AtlasLogEntry e)
    {
        var s = new Sample();
        int id = AtlasLogCatalogue.ShipIndex(e.id);
        int dec0 = AtlasLogShipColours.Decodes;
        var sw = Stopwatch.StartNew();
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        panel.ShowDetail(e);
        panel.SkipAnimations();
        panel.TickAnimations(Frame);
        sw.Stop();
        s.ms = sw.Elapsed.TotalMilliseconds;
        s.bytes = GC.GetAllocatedBytesForCurrentThread() - b0;
        s.tapDecodes = AtlasLogShipColours.Decodes - dec0;
        s.shownAtTap = panel.DetailAnimator.Shown;
        var seen = new bool[ShipSkins.PerShip];
        for (float t = 0f; t < WatchSeconds; t += Frame)
        {
            int before = AtlasLogShipColours.Decodes;
            sw.Restart();
            panel.TickAnimations(Frame);
            sw.Stop();
            s.worstMs = Math.Max(s.worstMs, sw.Elapsed.TotalMilliseconds);
            s.mostInAFrame = Math.Max(s.mostInAFrame, AtlasLogShipColours.Decodes - before);
            for (int skin = 1; skin < ShipSkins.CountFor(id); skin++)
                if (panel.DetailAnimator.Shown != null && panel.DetailAnimator.Shown == AtlasLogShipColours.Drawing(id, skin, 0)) seen[skin] = true;
        }
        s.decodes = AtlasLogShipColours.Decodes - dec0;
        for (int skin = 1; skin < seen.Length; skin++) if (seen[skin]) s.colourShown++;
        panel.ShowGrid();
        panel.SkipAnimations();
        return s;
    }
}
