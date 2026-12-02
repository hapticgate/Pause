using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Verdant's LIVE BIRDS (VerdantBirds.cs, the alive pass 2026-11-30, user: "have the doves for swamp be props that fly around"):
//   * ART + DATA: v2 Hullhaven and v1 the Highland Edge have flocks (birds.png: 8 cells x 3 rows, no pink; birds.json: every flock 2+ roosts), v3 / v4 none;
//     every roost lies off the flight lane's middle third, clear of every avoid disc (the town, the hull, the karst post, the dyke, the camp)
//     and of every painted keep-out disc of a built kind (hullhaven, karst, paddies; terraces, aqueduct, crown);
//   * RULE (seeded, 10 minutes of 1/30 s steps): every bird flies (3+ flights) and lands; a standing bird is always inside a roost of its own
//     flock, never in an avoid disc or a built keep-out disc; flying, it keeps off the lane (under 10 % of its flying time); it flaps and
//     glides (all 8 flight frames seen); a step allocates nothing;
//   * LIVE: in a run (the director's own flock) with a roost in view the birds are drawn, pinned to the ground, on their own sprites, graded as
//     the mid tile; over 90 s they take off, fly and land, and no landing ever sits inside a built keep-out disc; a paused game holds them.
public static class VerdantBirdsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[VBD] PASS  " : "[VBD] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Verdant/Backdrop3/";
    const float Dt = 1f / 30f;
    static readonly bool[] HasBirds = { true, true, false, false };
    static readonly string[] Built = { "hullhaven", "karst", "paddies", "terraces", "aqueduct", "crown" };
    static BackdropVariants Sel => BackdropVariants.For("Verdant");

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            for (int v = 1; v <= 4; v++) Art(v);
            for (int v = 1; v <= 4; v++) if (HasBirds[v - 1]) Sim(v);
            for (int v = 1; v <= 4; v++) if (HasBirds[v - 1]) Live(v);
        }
        finally
        {
            Time.timeScale = 1f;
            VerdantDirector.SeedOverride = 0;
            moveBackGround.speed = savedSpeed;
            Sel.Reset();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[VBD] failures: " + fails);
        return fails;
    }

    static string Folder(int v) { return "Worlds/Verdant/Backdrop3/v" + v + "/"; }
    static bool InLane(float x) { return x > VerdantBirds.Lane0 && x < VerdantBirds.Lane1; }

    static bool InBuilt(VerdantBaked.Disc[] discs, float x, float y)
    {
        foreach (var c in discs)
            if (System.Array.IndexOf(Built, c.kind) >= 0 && VerdantBaked.Dist(c.x, c.y, x, y) <= c.r) return true;
        return false;
    }

    static void Art(int v)
    {
        var d = VerdantBirds.Load(Folder(v));
        if (!HasBirds[v - 1]) { Check("v" + v + " has no flocks", d == null && !File.Exists(ArtDir + "v" + v + "/birds.png")); return; }
        bool ok = d != null && File.Exists(ArtDir + "v" + v + "/birds.png");
        int pink = 0, opaque = 0;
        if (ok)
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(ArtDir + "v" + v + "/birds.png"));
            ok &= t.width == d.cellW * VerdantBirds.FlightFrames && t.height == d.cellH * 3;
            foreach (var c in t.GetPixels()) { if (c.a > .02f && WorldCue.IsPink(c)) pink++; if (c.a > .5f) opaque++; }
            Object.DestroyImmediate(t);
        }
        Check("v" + v + " bird sheet: 8 flight frames + shadows + standing (" + opaque + " opaque texels), no pink (" + pink + ")", ok && opaque > 200 && pink == 0);
        if (d == null) return;
        var discs = VerdantBaked.LoadDiscs(Folder(v));
        int birds = 0; bool roostsOk = true;
        foreach (var f in d.flocks)
        {
            birds += f.n;
            foreach (var r in f.roosts)
            {
                roostsOk &= !InLane(r.x) && !VerdantBirds.Avoided(d, r.x, r.y);
                foreach (var a in d.avoid) roostsOk &= VerdantBaked.Dist(a.x, a.y, r.x, r.y) > a.r + r.r;
                foreach (var c in discs) if (System.Array.IndexOf(Built, c.kind) >= 0) roostsOk &= VerdantBaked.Dist(c.x, c.y, r.x, r.y) > c.r + r.r;
            }
        }
        Check("v" + v + " " + d.flocks.Length + " flocks of " + birds + " birds: every roost off the lane, clear of the avoid discs and the built keep-outs",
              d.flocks.Length > 0 && birds >= 6 && roostsOk);
    }

    static bool InOwnRoost(VerdantBirds.Data d, VerdantBirds.Bird b)
    {
        foreach (var r in d.flocks[b.flock].roosts) if (VerdantBirds.InDisc(r, b.x, b.y)) return true;
        return false;
    }

    static void Sim(int v)
    {
        var d = VerdantBirds.Load(Folder(v));
        var discs = VerdantBaked.LoadDiscs(Folder(v));
        var fl = new VerdantBirds.Flock(d, 11);
        int standBad = 0, flySamples = 0, laneSamples = 0;
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 30 * 600; i++)
        {
            fl.Step(Dt);
            foreach (var b in fl.birds)
            {
                if (b.flying && b.u >= 0f) { flySamples++; if (InLane(b.x)) laneSamples++; seen.Add(b.frame); }
                else if (!b.flying && (!InOwnRoost(d, b) || VerdantBirds.Avoided(d, b.x, b.y) || InBuilt(discs, b.x, b.y))) standBad++;
            }
        }
        int least = int.MaxValue;
        foreach (var b in fl.birds) least = Mathf.Min(least, b.flights);
        float lane = flySamples > 0 ? laneSamples / (float)flySamples : 1f;
        Check("v" + v + " over 10 min every bird flies and lands (fewest flights " + least + "), flaps and glides (" + seen.Count + " of 8 frames)",
              least >= 3 && seen.Count == VerdantBirds.FlightFrames);
        Check("v" + v + " a standing bird is always in a roost of its flock, never in an avoid disc or a built keep-out (" + standBad + " bad samples)", standBad == 0);
        Check("v" + v + " flying, the birds keep off the lane's middle third (" + (lane * 100f).ToString("F1") + " % of their flying time)", lane < .1f);

        var f2 = new VerdantBirds.Flock(d, 12);
        for (int i = 0; i < 300; i++) f2.Step(Dt);
        long used = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 1800; i++) f2.Step(Dt); });
        Check("v" + v + " a minute of flock steps allocates nothing (" + used + " bytes; -1 = meter unavailable)", used <= 0);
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
        VerdantDirector.SeedOverride = 700 + v;
        var wb = Fresh(v);
        var d = wb.Current != null ? wb.Current.Director as VerdantDirector : null;
        bool ready = d != null && d.Flock != null && d.Birds != null && d.Planner != null && d.Planner.Tile != null;
        Check("v" + v + " the director builds its flocks (" + (ready ? d.Flock.birds.Length : 0) + " birds)", ready);
        if (!ready) { if (wb != null) Object.DestroyImmediate(wb.gameObject); VerdantDirector.SeedOverride = 0; return; }

        // bring the first bird's roost into the middle of the view (the world stands still: speed 0): the keep-out disc nearest it
        var b0 = d.Flock.birds[0];
        int near = 0; float best = float.MaxValue;
        for (int i = 0; i < d.KeepoutCount; i++)
        {
            float dd = VerdantBaked.Dist(d.KeepoutDiscs[i].x, d.KeepoutDiscs[i].y, b0.x, b0.y);
            if (dd < best) { best = dd; near = i; }
        }
        float cx; double cgy;
        d.DiscCentre(near, out cx, out cgy);
        d.Planner.Tile.travel = cgy;
        var discs = new VerdantBaked.Disc[d.KeepoutCount];
        for (int i = 0; i < discs.Length; i++) discs[i] = d.KeepoutDiscs[i];

        int shownMax = 0, flewSeen = 0, landBad = 0; bool pinned = true, own = true, graded = true;
        int flights0 = 0;
        foreach (var b in d.Flock.birds) flights0 += b.flights;
        for (int i = 0; i < 30 * 90; i++)
        {
            wb.Step(Dt);
            int shown = 0;
            foreach (var p in d.Birds.items)
            {
                if (!p.active) continue;
                shown++;
                pinned &= Mathf.Abs((float)(p.y + d.Planner.Travel - p.gy)) < 1e-3f;
                own &= p.sr.sprite != null && p.sr.sprite.name.StartsWith("bird_");
                graded &= p.sr.sharedMaterial == d.BirdMaterial;
            }
            shownMax = Mathf.Max(shownMax, shown);
            foreach (var b in d.Flock.birds)
            {
                if (b.flying && b.u > 0f) flewSeen++;
                if (!b.flying && InBuilt(discs, b.x, b.y)) landBad++;
            }
        }
        int flights1 = 0;
        foreach (var b in d.Flock.birds) flights1 += b.flights;
        Check("v" + v + " in a run the birds are drawn (up to " + shownMax + " pieces): pinned to the ground, their own sprites, graded as the mid tile",
              shownMax > 0 && pinned && own && graded);
        Check("v" + v + " over 90 s they take off, fly and land (" + (flights1 - flights0) + " flights landed, " + flewSeen + " flying samples), never landing in a built keep-out (" + landBad + ")",
              flights1 - flights0 >= 3 && flewSeen > 0 && landBad == 0);

        // paused: nothing moves
        var x = new float[d.Flock.birds.Length]; var y = new float[x.Length];
        for (int a = 0; a < x.Length; a++) { x[a] = d.Flock.birds[a].x; y[a] = d.Flock.birds[a].y; }
        Time.timeScale = 0f;
        for (int i = 0; i < 150; i++) wb.Step(Dt);
        Time.timeScale = 1f;
        bool still = true;
        for (int a = 0; a < x.Length; a++) still &= d.Flock.birds[a].x == x[a] && d.Flock.birds[a].y == y[a];
        Check("v" + v + " a paused game (timeScale 0, 5 s of frames) holds every bird still", still);

        Object.DestroyImmediate(wb.gameObject);
        VerdantDirector.SeedOverride = 0;
    }
}
