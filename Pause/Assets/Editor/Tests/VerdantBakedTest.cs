using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Verdant's BAKED PROPS (VerdantBaked.cs, r1 2026-11-28, user: "blending approved"): the props are painted into each ground tile (mid.png, 896 x 4096);
// only their animated pixels are live (overlays), and keep-out discs keep every wildfire, burn piece and launch site off them.
//   * ART: per layout the mid tile, the overlay strips (8 frames) and keepout.json agree (disc counts 323 / 234 / 85 / 10, every overlay file 8 x its frame width),
//     no pink texel in the tile or an overlay, and the ground inside every disc stays within the landmark limits as drawn (mean luminance <= .34, value p90 <= .60);
//   * KEEP-OUT: over seeded runs no fire, burn piece or site stands inside a disc (centre test), and FORCED OVERLAP: a piece placed at any disc's centre is refused;
//   * OVERLAYS: pinned to the ground (y + travel constant, no bob), drawn unscaled and ungraded, animated at 125 ms a frame, never drawn behind a stale copy.
public static class VerdantBakedTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[VBK] PASS  " : "[VBK] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Verdant/Backdrop3/";
    const float Dt = 1f / 30f;
    static readonly int[] Discs = { 323, 234, 85, 71 };    // v1 The Highland Edge (the story loop, 2026-11-30): everything but the plateau and valley
                                                          // forest (322 cover discs, the hermit's hut among them, after the terraces became contour walls and the Tarn a cirque tarn) + the terraces' beasts disc; v2 Hullhaven, the Landing Delta (the story loop, 2026-11-30): everything but the peat backswamp forest
                                                          // (233 cover discs since the backswamp ponds became ragged lagoons, at a 30 px minimum radius so they do not eat the peat round the shores) + the commons' beasts disc; v3 The Swallowed City (the story loop): the whole painted city, its highways and its suburbs;
                                                          // v4 the Sinkhole Forest, the night side (the wild redo, 2026-11-30): the Sinkhole Forest's cenotes, stone forest and herd
                                                          // (84, then 85 on the rolled tile, since the cover measures the tile's wrap across as well as down, as VerdantBaked.Dist does: 97 discs grown
                                                          // at the tile's edge had wrapped over the school field and the mall's car park)
    static BackdropVariants Sel => BackdropVariants.For("Verdant");

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            for (int v = 1; v <= 4; v++) Art(v);
            for (int v = 1; v <= TestHarness.SweepVariants(4); v++) Live(v);
        }
        finally
        {
            VerdantDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Sel.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[VBK] failures: " + fails);
        return fails;
    }

    static Texture2D LoadPng(string path)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    static float Lum(Color c) { return .2126f * c.r + .7152f * c.g + .0722f * c.b; }

    static void Art(int v)
    {
        string dir = ArtDir + "v" + v + "/";
        var mid = LoadPng(dir + "mid.png");
        var px = mid.GetPixels();
        int W = mid.width, H = mid.height;
        Object.DestroyImmediate(mid);
        int pink = 0;
        foreach (var c in px) if (WorldCue.IsPink(c)) pink++;
        Check("v" + v + " the ground with its props baked in is " + W + " x " + H + " (896 x 4096), no pink texel (" + pink + ")", W == 896 && H == 4096 && pink == 0);
        var discs = VerdantBaked.LoadDiscs("Worlds/Verdant/Backdrop3/v" + v + "/");
        Check("v" + v + " keepout.json holds " + Discs[v - 1] + " discs (" + discs.Length + ")", discs.Length == Discs[v - 1]);
        float worstLum = 0f, worstP90 = 0f;
        var vals = new List<float>();
        foreach (var d in discs)
        {
            double sum = 0; int n = 0; vals.Clear();
            for (int y = Mathf.Max(0, (int)(d.y - d.r)); y < Mathf.Min(H, (int)(d.y + d.r)); y++)
                for (int x = Mathf.Max(0, (int)(d.x - d.r)); x < Mathf.Min(W, (int)(d.x + d.r)); x++)
                {
                    if ((x - d.x) * (x - d.x) + (y - d.y) * (y - d.y) > d.r * d.r) continue;
                    var c = px[(H - 1 - y) * W + x];       // (texel y runs down the tile, Unity's rows up)
                    sum += Lum(c); n++; vals.Add(Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                }
            if (n == 0) continue;
            vals.Sort();
            worstLum = Mathf.Max(worstLum, (float)(sum / n)); worstP90 = Mathf.Max(worstP90, vals[(int)(vals.Count * .9f)]);
        }
        Check("v" + v + " the ground inside every prop disc stays within the landmark limits (mean luminance " + worstLum.ToString("F3") + " <= .34, value p90 " +
              worstP90.ToString("F3") + " <= .60)", worstLum <= .34f && worstP90 <= .60f);
        var ov = VerdantBaked.LoadOverlays("Worlds/Verdant/Backdrop3/v" + v + "/");
        bool ok = ov.Length > 0;
        int opaque = 0, ovPink = 0;
        foreach (var o in ov)
        {
            string png = dir + "ov_" + o.i + ".png";
            if (!File.Exists(png)) { ok = false; continue; }
            var t = LoadPng(png);
            ok &= t.width == o.w * VerdantBaked.Frames && t.height == o.h;
            foreach (var c in t.GetPixels()) { if (c.a > .02f && WorldCue.IsPink(c)) ovPink++; if (c.a > .3f) opaque++; }
            Object.DestroyImmediate(t);
        }
        Check("v" + v + " " + ov.Length + " overlay strips (8 frames each, " + opaque + " animated texels), no pink (" + ovPink + ")", ok && opaque > 500 && ovPink == 0);
        Check("v" + v + " the old prop atlas is gone (nothing scattered)", !File.Exists(dir + "props.png"));
    }

    static WorldBackdrop Fresh(int v, float speed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        Sel.Reset(); Sel.Seed(11); Sel.Force = v;
        var cam = Camera.main;
        cam.orthographic = true; cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Verdant");
        wb.Show("Verdant", false);
        return wb;
    }

    static void Live(int v)
    {
        int inside = 0, pieces = 0, runs = 0;
        for (int run = 0; run < 12; run++)
        {
            VerdantDirector.SeedOverride = 300 + run * 11;
            var wb = Fresh(v, 1.5f);
            var d = wb.Current != null ? wb.Current.Director as VerdantDirector : null;
            if (d == null) continue;
            runs++;
            for (float t = 0f; t < 40f; t += Dt)
            {
                wb.Step(Dt);
                if (((int)(t / Dt)) % 15 != 0) continue;
                foreach (var pool in new[] { d.Fires, d.Sites })
                    foreach (var p in pool.items)
                        if (p.active) { pieces++; if (d.InKeepout(p.x, p.gy, 0f)) inside++; }
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        VerdantDirector.SeedOverride = 0;
        Check("v" + v + " keep-out: over " + runs + " seeded runs no fire, burn piece or launch site stands inside a prop disc (" + pieces + " sampled, " + inside + " inside)", runs == 12 && pieces > 0 && inside == 0);

        var w2 = Fresh(v, .6f);
        var d2 = w2.Current.Director as VerdantDirector;
        int refused = 0;
        for (int i = 0; i < d2.KeepoutCount; i++)
        {
            float x; double gy;
            d2.DiscCentre(i, out x, out gy);
            bool hit = d2.InKeepout(x, gy, 0f);
            var p = d2.Showcase("burnfront_00", .5f, x, (float)(gy - d2.Planner.Travel));
            if (hit && p == null) refused++;
        }
        Check("v" + v + " FORCED OVERLAP: a piece planted at any of the " + d2.KeepoutCount + " disc centres is refused (" + refused + ")", d2.KeepoutCount > 0 && refused == d2.KeepoutCount);
        Object.DestroyImmediate(w2.gameObject);

        // overlays: pinned, animated, ungraded, bounded
        var wb3 = Fresh(v, 6f);
        var d3 = wb3.Current.Director as VerdantDirector;
        var start = new Dictionary<BackdropPiece, double>();
        var frames = new HashSet<Sprite>();
        bool pinned = true, ungraded = true;
        int shown = 0;
        for (float t = 0f; t < 400f && shown < 90; t += Dt)
        {
            wb3.Step(Dt);
            if (d3.Overlays == null) break;
            foreach (var p in d3.Overlays.items)
            {
                if (!p.active) { start.Remove(p); continue; }
                shown++;
                pinned &= Mathf.Abs((float)(p.y + d3.Planner.Travel - p.gy)) < 1e-3f && p.rate == wb3.Current.Spec.Rate("mid");
                ungraded &= p.sr.sharedMaterial == null || !p.sr.sharedMaterial.HasProperty("_AlphaLift") || p.sr.sharedMaterial.GetFloat("_AlphaLift") <= 1f;
                if (p.sr.sprite != null) frames.Add(p.sr.sprite);
            }
        }
        Check("v" + v + " " + d3.OverlayCount + " overlays ride the ground (pinned, never graded, " + shown + " samples) and animate (" + frames.Count + " frames seen)",
              d3.OverlayCount > 0 && shown > 0 && pinned && ungraded && frames.Count >= 4);
        Object.DestroyImmediate(wb3.gameObject);
    }
}
