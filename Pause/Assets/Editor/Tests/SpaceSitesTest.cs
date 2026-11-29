using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Space's story sites (SpaceSites.cs; user-approved 2026-11-28, pl/stories/space_v1..v4.md, mock space_props_v<n> r1):
//   * TABLE: one site per sky, the mock's parts (v1 7, v2 3, v3 6, v4 3) in the mock's arrangement, a tethered part hangs from an
//     earlier one, every part's cell and lamp cell in the sites atlas manifest with its drawn aspect;
//   * ART: hard alpha (no halo, no outline), no pink (WorldCue.IsPink: the props carry none; Space's sky keeps its own), lamps
//     only on the part's own pixels, the atlas small (ASTC 6x6);
//   * LANES: composited on each sky as the mock was (sky tint, lamps on), the lane (20 - 80 %) mean / p90 luminance unchanged,
//     almost no prop pixel inside it, the props' own luminance under the set-piece limits (.34 mean / .72 p90);
//   * LIVE (every sky, both orientations): the director flies its sky's site, every part turns up, floating calmly (never more
//     than a few sky px off its rest pose, never a jump), lamps fading, a paused frame still; NO drifting body (planetoids, docks, debris, asteroids) inside a part's keep-out disc over a long seeded run;
//   * FORCED: docks summoned again and again while a site is in view never land in a disc; and the control: a body put inside a
//     disc IS caught by the same check;
//   * the random grey wrecks are retired; StepStory allocates nothing.
public static class SpaceSitesTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SST] PASS  " : "[SST] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 20f;
    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
    static readonly int[] PartsPerLayout = { 0, 7, 3, 6, 3 };

    [System.Serializable] class JRect { public string n; public int x, y, w, h; public float px, py; }
    [System.Serializable] class JManifest { public JRect[] sprites; public int sheetW, sheetH; }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            var m = Manifest();
            var sheet = Png(ArtDir + "sites.png");
            Table(m);
            Art(m, sheet);
            for (int v = 1; v <= SpaceDirector.StoryLayouts; v++) Lanes(v, m, sheet);
            for (int v = 1; v <= SpaceDirector.StoryLayouts; v++)
                for (int turn = 0; turn < 2; turn++) Live(v, turn == 1);
            Forced();
            Retired();
            if (sheet != null) Object.DestroyImmediate(sheet);
        }
        finally
        {
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[SST] failures: " + fails);
        return fails;
    }

    static JManifest Manifest()
    {
        string path = ArtDir + "sites.json";
        return File.Exists(path) ? JsonUtility.FromJson<JManifest>(File.ReadAllText(path)) : null;
    }

    static Texture2D Png(string path)
    {
        if (!File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    static JRect Cell(JManifest m, string name)
    {
        if (m == null) return null;
        foreach (var r in m.sprites) if (r.n == name) return r;
        return null;
    }

    // ---- table --------------------------------------------------------------------------------------------------------

    static void Table(JManifest m)
    {
        Check("the sites atlas and its manifest are installed", m != null && m.sprites != null && m.sprites.Length > 0);
        if (m == null) return;
        bool counts = true;
        for (int v = 1; v <= 4; v++) counts &= SpaceDirector.StoryPartCount(v) == PartsPerLayout[v];
        Check("one site per sky with the mock's parts (v1 7, v2 3, v3 6, v4 3)", counts);
        string[][] kinds =
        {
            null,
            new[] { "freighter", "tug", "containers", "buoy", "buoy", "buoy", "buoy" },
            new[] { "gasrig", "barges", "mast" },
            new[] { "picket", "buoy", "buoy", "buoy", "buoy", "crashfighter" },
            new[] { "observatory", "habitat", "mast" },
        };
        bool story = true, hang = true, cells = true, aspect = true;
        string bad = "";
        var seen = new int[5];
        foreach (var p in SpaceDirector.StoryParts)
        {
            int j = seen[p.layout]++;
            story &= j < kinds[p.layout].Length && kinds[p.layout][j] == p.kind;
            if (p.parent >= 0) hang &= p.parent < j && p.tether;
            if (p.tether) hang &= p.parent >= 0;
            var c = Cell(m, "s" + p.layout + "_" + j);
            var l = Cell(m, "s" + p.layout + "_" + j + "_lamp");
            bool ok = c != null && l != null && c.w == l.w && c.h == l.h && Mathf.Approximately(c.px, l.px) && Mathf.Approximately(c.py, l.py);
            cells &= ok;
            if (!ok) { bad += p.kind + " "; continue; }
            float drawnH = p.w * c.h / (float)c.w;
            aspect &= Mathf.Abs(drawnH - p.h) <= 1.01f;
        }
        Check("the parts follow the story (v1 freighter, tug, container chain, collection buoy, warning buoys; v2 rig, barges, mast; " +
              "v3 picket, sensor buoys, crashed fighter; v4 observatory, habitat truss, mast)", story);
        Check("a tethered part hangs from an earlier part of its site (the tug from the freighter's bow, the chain from the tug...)", hang);
        Check("every part has its cell and a lamp cell of the same size and pivot " + bad, cells && Cell(m, "tether") != null);
        Check("every part's drawn height matches its cell's aspect", aspect);
    }

    // ---- art -----------------------------------------------------------------------------------------------------------

    static void Art(JManifest m, Texture2D sheet)
    {
        Check("sites.png loads", sheet != null);
        if (sheet == null || m == null) return;
        int pink = 0, soft = 0, lampOff = 0, lamps = 0;
        var px = sheet.GetPixels32();
        int W = sheet.width;
        foreach (var c in px)
        {
            if (c.a != 0 && c.a != 255) soft++;
            if (c.a > 0 && WorldCue.IsPink(c)) pink++;
        }
        foreach (var r in m.sprites)
        {
            if (!r.n.EndsWith("_lamp")) continue;
            var b = Cell(m, r.n.Substring(0, r.n.Length - 5));
            if (b == null) continue;
            for (int y = 0; y < r.h; y++)
                for (int x = 0; x < r.w; x++)
                {
                    if (px[(r.y + y) * W + r.x + x].a == 0) continue;
                    lamps++;
                    if (px[(b.y + y) * W + b.x + x].a == 0) lampOff++;
                }
        }
        Check("no pink anywhere on the props (" + pink + " px)", pink == 0);
        Check("hard alpha: no halo, no feathered outline (" + soft + " partly transparent px)", soft == 0);
        Check("lamps sit on their part's own pixels (" + lamps + " lamp px, " + lampOff + " off the art)", lamps > 0 && lampOff == 0);
        long astc = (long)((W + 5) / 6) * ((sheet.height + 5) / 6) * 16;
        Check("the sites atlas is small: " + W + " x " + sheet.height + ", ~" + astc / 1024 + " KB ASTC 6x6 (<= 512 KB)", astc <= 512 * 1024);
    }

    // ---- lanes ---------------------------------------------------------------------------------------------------------

    static float Lum(Color c)
    {
        float r = c.r <= .04045f ? c.r / 12.92f : Mathf.Pow((c.r + .055f) / 1.055f, 2.4f);
        float g = c.g <= .04045f ? c.g / 12.92f : Mathf.Pow((c.g + .055f) / 1.055f, 2.4f);
        float b = c.b <= .04045f ? c.b / 12.92f : Mathf.Pow((c.b + .055f) / 1.055f, 2.4f);
        return .2126f * r + .7152f * g + .0722f * b;
    }

    static float Pct(List<float> v, float q)
    {
        if (v.Count == 0) return 0f;
        v.Sort();
        return v[Mathf.Clamp(Mathf.RoundToInt(q * (v.Count - 1)), 0, v.Count - 1)];
    }

    // The mock's check: the site composited on its sky at 448 x 896 (the game's sky tint, lamps on, no motion).
    static void Lanes(int v, JManifest m, Texture2D sheet)
    {
        var skyTex = Png(ArtDir + "sky_0" + v + ".png");
        if (skyTex == null || sheet == null || m == null) { Check("sky_0" + v + " and the sites atlas load", false); return; }
        const int W = 448, H = 896;
        var sky = new Color[W * H];     // row 0 = TOP
        var src = skyTex.GetPixels();
        int sw = skyTex.width, sh = skyTex.height;
        var tint = new Color(.84f, .84f, .94f, 1f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color a = Color.clear;
                for (int dy = 0; dy < 2; dy++)
                    for (int dx = 0; dx < 2; dx++)
                        a += src[(sh - 1 - (y * 2 + dy)) * sw + x * 2 + dx];
                a *= .25f;
                sky[y * W + x] = new Color(a.r * tint.r, a.g * tint.g, a.b * tint.b, 1f);
            }
        Object.DestroyImmediate(skyTex);
        var outPx = (Color[])sky.Clone();
        var prop = new bool[W * H];
        var sheetPx = sheet.GetPixels();
        int SW = sheet.width;
        int j = 0;
        foreach (var p in SpaceDirector.StoryParts)
        {
            if (p.layout != v) continue;
            var c = Cell(m, "s" + v + "_" + j);
            var l = Cell(m, "s" + v + "_" + j + "_lamp");
            j++;
            if (c == null) continue;
            float x0 = p.x - p.w * .5f, y0 = p.y - p.h * .5f;
            for (int sy = Mathf.FloorToInt(y0); sy < Mathf.CeilToInt(y0 + p.h); sy++)
                for (int sx = Mathf.FloorToInt(x0); sx < Mathf.CeilToInt(x0 + p.w); sx++)
                {
                    if (sx < 0 || sx >= W || sy < 0 || sy >= H) continue;
                    float u = (sx + .5f - x0) / p.w, t = (sy + .5f - y0) / p.h;
                    if (u < 0f || u >= 1f || t < 0f || t >= 1f) continue;
                    int cx = Mathf.Clamp((int)(u * c.w), 0, c.w - 1), cy = Mathf.Clamp((int)((1f - t) * c.h), 0, c.h - 1);
                    Color b = sheetPx[(c.y + cy) * SW + c.x + cx];
                    if (b.a < .5f) continue;
                    if (l != null) { Color lc = sheetPx[(l.y + cy) * SW + l.x + cx]; if (lc.a > .5f) b = lc; }
                    outPx[sy * W + sx] = new Color(b.r, b.g, b.b, 1f);
                    prop[sy * W + sx] = true;
                }
        }
        int l0 = Mathf.RoundToInt(.2f * W), l1 = Mathf.RoundToInt(.8f * W);
        var before = new List<float>(); var after = new List<float>(); var props = new List<float>();
        int inLane = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (x >= l0 && x < l1) { before.Add(Lum(sky[i])); after.Add(Lum(outPx[i])); if (prop[i]) inLane++; }
                if (prop[i]) props.Add(Lum(outPx[i]));
            }
        float mb = 0f, ma = 0f, mp = 0f;
        foreach (float f in before) mb += f; foreach (float f in after) ma += f; foreach (float f in props) mp += f;
        mb /= Mathf.Max(1, before.Count); ma /= Mathf.Max(1, after.Count); mp /= Mathf.Max(1, props.Count);
        float pb = Pct(before, .9f), pa = Pct(after, .9f), pp = Pct(props, .9f);
        float share = inLane / (float)Mathf.Max(1, before.Count);
        Check("v" + v + " lane mean luminance unchanged (" + mb.ToString("F4") + " -> " + ma.ToString("F4") + ")", Mathf.Abs(ma - mb) <= .002f);
        Check("v" + v + " lane p90 luminance unchanged (" + pb.ToString("F4") + " -> " + pa.ToString("F4") + ")", Mathf.Abs(pa - pb) <= .002f);
        Check("v" + v + " props stay at the edges: " + (share * 100f).ToString("F2") + " % of the lane (the mock's tips only, <= .5 %)", share <= .005f);
        Check("v" + v + " props under the set-piece limits as drawn (mean " + mp.ToString("F3") + " <= .34, p90 " + pp.ToString("F3") + " <= .72)",
              props.Count > 0 && mp <= .34f && pp <= .72f);
    }

    // ---- live ----------------------------------------------------------------------------------------------------------

    static WorldBackdrop Fresh(int variant, bool turn, float speed)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        SpaceSkySelection.Force(variant, turn);
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Space");
        wb.Show("Space", false);
        return wb;
    }

    static readonly Vector3[] discs = new Vector3[64];
    // the run's opening planet (on screen at the start; the one body exempt from the keep-out) until it leaves
    static readonly HashSet<BackdropPiece> openers = new HashSet<BackdropPiece>();

    static void NoteOpeners(SpaceDirector sd)
    {
        openers.Clear();
        foreach (var pool in sd.Bodies)
            foreach (var b in pool.items)
                if (b.active) openers.Add(b);
    }

    // Bodies inside a visible keep-out disc right now (centre distance < disc radius + the body's reach).
    static int Intrusions(SpaceDirector sd, ref string where)
    {
        int n = sd.StoryDiscs(discs), bad = 0;
        if (n == 0) return 0;
        foreach (var pool in sd.Bodies)
            foreach (var b in pool.items)
            {
                if (!b.active) { openers.Remove(b); continue; }
                if (b.parent != null || b.sr.sprite == null || openers.Contains(b)) continue;
                // a planet (and its moon) draws under the sites: it may pass behind one (checked: Planets() below)
                if (b.kind == SpaceDirector.Planet) continue;
                bad += Inside(discs, n, b.x, b.y, sd.BodyReach(b), pool.name, ref where);
            }
        if (sd.Docks != null)
            foreach (var d in sd.Docks.items)
                if (d.active) bad += Inside(discs, n, d.x, d.y, d.size * SpaceDirector.DockReach, "dock", ref where);
        if (sd.Debris != null)
            foreach (var d in sd.Debris.items)
                if (d.active) bad += Inside(discs, n, d.x, d.y, d.size * .5f, "debris", ref where);
        if (sd.AsteroidDrift != null)
            foreach (var r in sd.AsteroidDrift.Rocks)
                if (r.active) bad += Inside(discs, n, r.piece.x, r.piece.y, SpaceAsteroidDrift.Reach(r), "rock", ref where);
        return bad;
    }

    // Planets and their moons (and a turning planet's blend layer) sorted at or above the site's lowest renderer.
    static int PlanetsOver(SpaceDirector sd)
    {
        int lowest = int.MaxValue, over = 0;
        foreach (var pool in new[] { sd.StoryPieces, sd.StoryTethers })
            foreach (var p in pool.items) lowest = System.Math.Min(lowest, p.sr.sortingOrder);
        foreach (var pool in sd.Bodies)
            foreach (var b in pool.items)
            {
                if (!b.active || SpaceDirector.Group(b).kind != SpaceDirector.Planet) continue;
                if (b.sr.sortingOrder >= lowest || (b.blend != null && b.blend.enabled && b.blend.sortingOrder >= lowest)) over++;
            }
        return over;
    }

    static int Inside(Vector3[] d, int n, float x, float y, float reach, string what, ref string where)
    {
        for (int i = 0; i < n; i++)
        {
            float dx = x - d[i].x, dy = y - d[i].y, r = d[i].z + reach;
            if (dx * dx + dy * dy < r * r)
            {
                if (where.Length < 200) where += what + " ";
                return 1;
            }
        }
        return 0;
    }

    static void Live(int v, bool turn)
    {
        string tag = "v" + v + (turn ? " half-turned" : "");
        var wb = Fresh(v, turn, .2f);
        var sd = wb.Current != null ? wb.Current.Director as SpaceDirector : null;
        if (sd == null) { Check(tag + ": Space runs the SpaceDirector", false); Object.DestroyImmediate(wb.gameObject); return; }
        Check(tag + ": the director flies sky_0" + v + "'s site", sd.StoryLayout == v && sd.StoryPieces != null);
        if (sd.StoryLayout != v || sd.StoryPieces == null) { Object.DestroyImmediate(wb.gameObject); return; }
        NoteOpeners(sd);
        int parts = SpaceDirector.StoryPartCount(v);
        var drawn = new bool[parts];
        var lampLo = new float[parts]; var lampHi = new float[parts];
        for (int j = 0; j < parts; j++) { lampLo[j] = 9f; lampHi[j] = -9f; }
        var last = new Vector3[sd.StoryPieces.items.Count];
        var lastOn = new bool[last.Length];
        float worstStep = 0f, worstOff = 0f, k = 0f;
        int bad = 0, framesInView = 0, planetsOver = 0;
        string where = "";
        float halfW = wb.Current.HalfWidth;
        int lanePokes = 0;
        const int Steps = 240 * 20;      // four minutes
        for (int i = 0; i < Steps; i++)
        {
            moveBackGround.speed = .2f + .25f * Mathf.PingPong(i / (float)Steps * 2f, 1f);
            wb.Step(Dt);
            if (i % 2 != 0) continue;
            bad += Intrusions(sd, ref where);
            planetsOver += PlanetsOver(sd);
            bool any = false;
            for (int s = 0; s < last.Length; s++)
            {
                var p = sd.StoryPieces.items[s];
                int j = s / SpaceDirector.StoryCopies;
                if (!p.active) { lastOn[s] = false; continue; }
                any = true;
                drawn[j] = true;
                var lamp = sd.StoryLamps.items[s];
                if (lamp.active) { lampLo[j] = Mathf.Min(lampLo[j], lamp.sr.color.a); lampHi[j] = Mathf.Max(lampHi[j], lamp.sr.color.a); }
                Vector3 at = p.root.localPosition;
                // relative to the sky (which scrolls down at its rate): how far did it move in a frame?
                if (lastOn[s])
                {
                    float sky = wb.Current.Spec.Rate("sky") * WorldBackdrop.ScrollVelocity(moveBackGround.speed) * Dt * 2f;
                    Vector3 d = at - last[s]; d.y += sky;
                    if (d.magnitude < 1f) worstStep = Mathf.Max(worstStep, d.magnitude / (Dt * 2f));
                }
                last[s] = at; lastOn[s] = true;
                // how far from its rest pose (the part's centre at rest = the disc centre, p.x / p.y; the root holds the pivot)
                var sp = SpaceDirector.StoryParts[FirstOf(v) + j];
                if (k == 0f) k = TileW(wb) / SpaceDirector.StorySkyW;
                Vector2 rest = sd.StoryWorld(sp.pivotX, sp.pivotY, 0);
                Vector2 c0 = sd.StoryWorld(sp.x, sp.y, 0);
                Vector2 restAt = new Vector2(rest.x, rest.y + (p.y - c0.y));
                worstOff = Mathf.Max(worstOff, (new Vector2(at.x, at.y) - restAt).magnitude / k);
                // outside the lane but for the mock's tips: the centre outside 20 - 80 %, its edge at most 16 sky px in (the rig's scoop boom)
                float lane = .3f * 2f * halfW;
                if (Mathf.Abs(p.x) < lane || Mathf.Abs(p.x) - sp.w * .5f * k < lane - 16f * k) lanePokes++;
            }
            if (any) framesInView++;
        }
        bool allDrawn = true, lampsMove = true;
        for (int j = 0; j < parts; j++)
        {
            allDrawn &= drawn[j];
            if (sd.StoryLampArt(j) != null && lampHi[j] >= 0f) lampsMove &= lampHi[j] - lampLo[j] > .2f;
        }
        Check(tag + ": every part of the site turned up (" + framesInView + " sampled frames with the site in view)", allDrawn);
        Check(tag + ": floating calmly: never more than 8 sky px off its rest pose (the Salvage Line's three-link chain end swings ~7; worst " + worstOff.ToString("F2") + ")", worstOff <= 8f && worstOff > 0f);
        Check(tag + ": no jitter: at most .08 u/s relative to the sky (worst " + worstStep.ToString("F3") + ")", worstStep <= .08f);
        Check(tag + ": lamps fade on and off (beacons blink, work lights breathe)", lampsMove);
        Check(tag + ": the parts stay out of the lane but for the mock's tips (" + lanePokes + " samples)", lanePokes == 0);
        Check(tag + ": nothing drifting entered a keep-out disc over 4 minutes (" + bad + " samples: " + where + ")", bad == 0);
        Check(tag + ": every planet and moon draws under the site (they pass behind it; " + planetsOver + " samples over)", planetsOver == 0);
        // a paused frame is a still image
        var before = sd.StoryPieces.items[0].root.localPosition;
        float a0 = sd.StoryLamps.items[0].sr.color.a;
        wb.Step(0f);
        Check(tag + ": dt 0 holds the site still", sd.StoryPieces.items[0].root.localPosition == before && sd.StoryLamps.items[0].sr.color.a == a0);
        if (v == 1 && !turn)
        {
            long before0 = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 600; i++) sd.StepStory(Dt, 9f);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - before0;
            Check("StepStory allocates nothing over 600 frames (" + used + " B)", used == 0);
        }
        Object.DestroyImmediate(wb.gameObject);
    }

    static int FirstOf(int v)
    {
        for (int i = 0; i < SpaceDirector.StoryParts.Length; i++) if (SpaceDirector.StoryParts[i].layout == v) return i;
        return 0;
    }

    static float TileW(WorldBackdrop wb)
    {
        foreach (var t in wb.Current.Tiles) if (t.layer.name == "sky") return t.TileWidth;
        return 7.5f;
    }

    // ---- forced --------------------------------------------------------------------------------------------------------

    static void Forced()
    {
        int asked = 0, placed = 0, bad = 0, caught = 0;
        string where = "";
        foreach (int v in new[] { 1, 3 })
        {
            var wb = Fresh(v, false, .3f);
            var sd = wb.Current.Director as SpaceDirector;
            if (sd == null || sd.Docks == null) { Object.DestroyImmediate(wb.gameObject); continue; }
            NoteOpeners(sd);
            for (int round = 0; round < 12; round++)
            {
                foreach (var d in sd.Docks.items) d.Show(false);
                asked++;
                if (sd.BringHome("gantry,carrier,gate,derelict")) placed++;
                for (int i = 0; i < 20 * 25; i++)
                {
                    wb.Step(Dt);
                    if (i % 4 == 0) bad += Intrusions(sd, ref where);
                }
            }
            // the control: a body put right on a disc must be caught by the same check
            int n = sd.StoryDiscs(discs);
            BackdropPiece st = null;
            foreach (var pool in sd.Bodies) foreach (var b in pool.items) if (st == null && !b.active) st = b;
            if (n > 0 && st != null)
            {
                st.Show(true);
                st.parent = null;
                st.children = null;
                st.x = discs[0].x; st.y = discs[0].y; st.size = .5f; st.kind = SpaceDirector.Planetoid;
                string dummy = "";
                openers.Clear();
                caught = Intrusions(sd, ref dummy);
                st.Show(false);
            }
            Object.DestroyImmediate(wb.gameObject);
        }
        Check("summoned docks never land in a keep-out disc (" + placed + " of " + asked + " summons placed, " + bad + " samples: " + where + ")",
              asked > 0 && bad == 0);
        Check("control: a body forced onto a disc is caught by the keep-out check (" + caught + ")", caught > 0);
    }

    static void Retired()
    {
        Check("the random grey wrecks are retired (wrecks.png gone; the story sites carry the wrecks)",
              !File.Exists(ArtDir + "wrecks.png") && !File.Exists(ArtDir + "wrecks.json"));
        bool preload = System.Array.IndexOf(WorldArtPreload.AtlasesOf("Space"), SpaceDirector.StoryAtlas) >= 0 &&
                       System.Array.IndexOf(WorldArtPreload.AtlasesOf("Space"), "wrecks") < 0;
        Check("the sites atlas is preloaded with Space's (and the wrecks no longer)", preload);
    }
}
