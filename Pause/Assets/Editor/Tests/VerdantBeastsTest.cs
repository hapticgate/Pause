using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Verdant's LIVE BEASTS (VerdantBeasts.cs, missing props r1 2026-11-28, user: "approve just animate them to move around"):
//   * ART: v1 / v2 / v4 have a herd (v3 none): beasts.png is 8 frames x the cell wide and a row a walker, no pink texel, every walker a speed and stride;
//   * HERD (the rule alone, seeded, 10 minutes of 1/30 s steps): every animal stays in its glade (inside the walk polygon, outside the pond / hut
//     discs, its feet inside the beasts keep-out disc: the glade is its own; v1's touches the outpost's disc, the herd grazing beside the huts as drawn), walks (and its frame follows the distance: all 8 seen),
//     grazes on frame 0, never outruns its speed, never turns mid-walk; a step allocates nothing;
//   * LIVE: with the glade in view the herd is drawn pinned to the ground (y + travel = its ground point), on its own sprites, graded as the mid
//     tile, the lower animal in front; a PAUSED game (timeScale 0) holds every animal and frame still; running again, they move.
public static class VerdantBeastsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[VBS] PASS  " : "[VBS] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Verdant/Backdrop3/";
    const float Dt = 1f / 30f;
    static readonly bool[] HasHerd = { true, true, false, true };
    static BackdropVariants Sel => BackdropVariants.For("Verdant");

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            for (int v = 1; v <= 4; v++) Art(v);
            for (int v = 1; v <= 4; v++) if (HasHerd[v - 1]) Sim(v);
            for (int v = 1; v <= 4; v++) if (HasHerd[v - 1]) Live(v);
        }
        finally
        {
            Time.timeScale = 1f;
            VerdantDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Sel.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[VBS] failures: " + fails);
        return fails;
    }

    static string Folder(int v) { return "Worlds/Verdant/Backdrop3/v" + v + "/"; }

    static void Art(int v)
    {
        var d = VerdantBeasts.Load(Folder(v));
        if (!HasHerd[v - 1]) { Check("v" + v + " has no glade, so no herd", d == null && !File.Exists(ArtDir + "v" + v + "/beasts.png")); return; }
        bool ok = d != null && File.Exists(ArtDir + "v" + v + "/beasts.png");
        int pink = 0, opaque = 0;
        if (ok)
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(ArtDir + "v" + v + "/beasts.png"));
            ok &= t.width == d.cellW * VerdantBeasts.Frames && t.height == d.cellH * d.walkers.Length;
            foreach (var c in t.GetPixels()) { if (c.a > .02f && WorldCue.IsPink(c)) pink++; if (c.a > .5f) opaque++; }
            Object.DestroyImmediate(t);
            foreach (var w in d.walkers) ok &= w.speed > 0f && w.speed <= 10f && w.stride > 0f && w.px > 0f && w.px < d.cellW && w.py > 0f && w.py < d.cellH;
        }
        Check("v" + v + " herd art: " + (d != null ? d.walkers.Length : 0) + " walkers, 8 frames each (" + opaque + " opaque texels), no pink (" + pink + ")",
              ok && d.walkers.Length >= 3 && opaque > 2000 && pink == 0);
    }

    static VerdantBaked.Disc[] Discs(int v) { return VerdantBaked.LoadDiscs(Folder(v)); }

    // inside, or within 1.5 texels of a point inside (the path is sampled every 3 texels, so a corner of the polygon may be cut by a hair)
    static bool NearInside(VerdantBeasts.Data d, float x, float y)
    {
        if (VerdantBeasts.Inside(d, x, y)) return true;
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.PI / 8f;
            if (VerdantBeasts.Inside(d, x + Mathf.Cos(a) * 1.5f, y + Mathf.Sin(a) * 1.5f)) return true;
        }
        return false;
    }

    static void Sim(int v)
    {
        var d = VerdantBeasts.Load(Folder(v));
        var discs = Discs(v);
        int beasts = -1;
        for (int i = 0; i < discs.Length; i++) if (discs[i].kind == "beasts") beasts = i;
        Check("v" + v + " the glade has its beasts keep-out disc", beasts >= 0);
        if (d == null || beasts < 0) return;

        int outside = 0, offDisc = 0, fast = 0, turned = 0, grazeFrame = 0, samples = 0;
        var walked = new float[d.walkers.Length];
        var seen = new HashSet<int>[d.walkers.Length];
        for (int i = 0; i < seen.Length; i++) seen[i] = new HashSet<int>();
        foreach (int seed in new[] { 7, 1990, 4242 })
        {
            var h = new VerdantBeasts.Herd(d, seed + v);
            var px = new float[h.animals.Length]; var py = new float[h.animals.Length]; var pw = new bool[h.animals.Length]; var pf = new int[h.animals.Length];
            for (int a = 0; a < h.animals.Length; a++) { px[a] = h.animals[a].x; py[a] = h.animals[a].y; pf[a] = h.animals[a].face; }
            for (float t = 0f; t < 600f; t += Dt)
            {
                h.Step(Dt);
                for (int a = 0; a < h.animals.Length; a++)
                {
                    var b = h.animals[a];
                    samples++;
                    if (!NearInside(d, b.x, b.y)) outside++;
                    if (VerdantBaked.Dist(b.x, b.y, discs[beasts].x, discs[beasts].y) > discs[beasts].r) offDisc++;
                    float step = Mathf.Sqrt((b.x - px[a]) * (b.x - px[a]) + (b.y - py[a]) * (b.y - py[a]));
                    if (step > b.vmax * Dt + 1e-3f) fast++;
                    walked[a] += step;
                    if (b.walking) seen[a].Add(b.frame);
                    else if (b.frame != 0) grazeFrame++;
                    if (b.walking && pw[a] && b.face != pf[a]) turned++;
                    px[a] = b.x; py[a] = b.y; pw[a] = b.walking; pf[a] = b.face;
                }
            }
        }
        float least = float.MaxValue; int frames = 8;
        for (int a = 0; a < walked.Length; a++) { least = Mathf.Min(least, walked[a]); frames = Mathf.Min(frames, seen[a].Count); }
        Check("v" + v + " the herd stays in its glade over 3 x 10 min (" + samples + " samples: " + outside + " outside the walk polygon / in the pond or huts, " +
              offDisc + " off the beasts disc)", samples > 0 && outside == 0 && offDisc == 0);
        Check("v" + v + " every animal walks (least " + least.ToString("F0") + " texels) on all 8 frames (fewest " + frames + "), grazes on frame 0 (" + grazeFrame +
              " off), never outruns its speed (" + fast + ") and never turns mid-walk (" + turned + ")",
              least > 100f && frames == 8 && grazeFrame == 0 && fast == 0 && turned == 0);

        var herd = new VerdantBeasts.Herd(d, 11);
        for (int i = 0; i < 300; i++) herd.Step(Dt);
        long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 1800; i++) herd.Step(Dt); });
        Check("v" + v + " a minute of herd steps allocates nothing (" + used + " bytes; -1 = meter unavailable)", used <= 0);
    }

    static WorldBackdrop Fresh(int v)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = 0f;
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
        VerdantDirector.SeedOverride = 500 + v;
        var wb = Fresh(v);
        var d = wb.Current != null ? wb.Current.Director as VerdantDirector : null;
        bool ready = d != null && d.Herd != null && d.Beasts != null && d.Planner != null && d.Planner.Tile != null;
        Check("v" + v + " the director builds the herd (" + (ready ? d.Herd.animals.Length : 0) + " animals)", ready);
        if (!ready) { if (wb != null) Object.DestroyImmediate(wb.gameObject); VerdantDirector.SeedOverride = 0; return; }

        // bring the glade into the middle of the view (the world stands still: speed 0)
        int beasts = -1;
        for (int i = 0; i < d.KeepoutCount; i++) if (d.KeepoutDiscs[i].kind == "beasts") beasts = i;
        float cx; double cgy;
        d.DiscCentre(beasts, out cx, out cgy);
        d.Planner.Tile.travel = cgy;
        for (int i = 0; i < 90; i++) wb.Step(Dt);

        int shown = 0; bool pinned = true, own = true, graded = true, sorted = true;
        var animals = d.Herd.animals;
        foreach (var p in d.Beasts.items)
        {
            if (!p.active) continue;
            shown++;
            pinned &= Mathf.Abs((float)(p.y + d.Planner.Travel - p.gy)) < 1e-3f && p.rate == wb.Current.Spec.Rate("mid");
            own &= p.sr.sprite != null && p.sr.sprite.name.StartsWith("beast_");
            graded &= p.sr.sharedMaterial == d.BeastMaterial;
            foreach (var q in d.Beasts.items)
                if (q.active && q.kind != p.kind && animals[q.kind].y > animals[p.kind].y && q.sr.sortingOrder <= p.sr.sortingOrder) sorted = false;
        }
        Check("v" + v + " with the glade in view the herd is drawn (" + shown + " pieces): pinned to the ground, its own sprites, graded as the mid tile, the lower animal in front",
              shown >= animals.Length && pinned && own && graded && sorted);

        // paused: nothing moves
        var x = new float[animals.Length]; var y = new float[animals.Length]; var f = new int[animals.Length];
        for (int a = 0; a < animals.Length; a++) { x[a] = animals[a].x; y[a] = animals[a].y; f[a] = animals[a].frame; }
        var pos = new Dictionary<BackdropPiece, Vector3>();
        foreach (var p in d.Beasts.items) if (p.active) pos[p] = p.root.localPosition;
        Time.timeScale = 0f;
        for (int i = 0; i < 150; i++) wb.Step(Dt);
        Time.timeScale = 1f;
        bool still = true;
        for (int a = 0; a < animals.Length; a++) still &= animals[a].x == x[a] && animals[a].y == y[a] && animals[a].frame == f[a];
        foreach (var kv in pos) still &= kv.Key.active && kv.Key.root.localPosition == kv.Value;
        Check("v" + v + " a paused game (timeScale 0, 5 s of frames) holds every animal, frame and sprite still", still && pos.Count > 0);

        for (int i = 0; i < 30 * 30; i++) wb.Step(Dt);
        float moved = 0f;
        for (int a = 0; a < animals.Length; a++) moved = Mathf.Max(moved, Mathf.Abs(animals[a].x - x[a]) + Mathf.Abs(animals[a].y - y[a]));
        Check("v" + v + " running again, the herd moves (" + moved.ToString("F1") + " texels in 30 s)", moved > 5f);

        Object.DestroyImmediate(wb.gameObject);
        VerdantDirector.SeedOverride = 0;
    }
}
