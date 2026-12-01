using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Space's landmarks, the Old Courier Lane (SpaceLandmarks.cs; concept space_landmarks_concept_v1, approved 2026-11-30):
//   * STORY: one landmark per stretch -- the Ice Tender on the Space level, the Seed Ark (Frost -> Verdant), Hearthwell Prospect
//     (Verdant -> Ember), the Long Relay (Ember -> Tide), the Wanderer (Tide -> Storm), the Dust Road buoys (Storm -> Desert), none on
//     Desert's loop leg; every part and mover has its cell (and lamp cell, same size and pivot) in courier.json;
//   * ART: hard alpha, no pink, lamps on their part's own pixels, dark like the story sites (mean / p90 luminance limits), small;
//   * PLACE (every landmark x every sky x both orientations x both sides): the landmark goes on the edge opposite the sun, clear of
//     the sky's story site, its parts outside the lane but for the tips;
//   * LIVE: drawn with the story sites' orders; calm (no jump); lamps change (a beacon blinks, a work light breathes, the failing
//     buoy flickers); every drifting thing STARTS AT ITS SOURCE and moves ONE WAY (outward), never into the lane; the drone stays
//     on its dish inside the keep-out; the comet's tail points away from the sun (off the edge); a paused frame is still; NOTHING
//     drifting (planetoids, docks, debris, asteroids) enters a landmark's keep-out disc over a long seeded run; the control: a body
//     put in a disc is caught;
//   * TENDER: enters from the top when its path is clear of the story site, crosses the view, leaves, never touches a site disc;
//   * StepLandmarks allocates nothing; the atlas is preloaded with Space's.
public static class SpaceLandmarksTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[SLT] PASS  " : "[SLT] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 20f;
    const string ArtDir = "Assets/Art/Backgrounds/Resources/Worlds/Space/Backdrop/";
    static readonly SpaceDirector.Landmark[] All =
    {
        SpaceDirector.Landmark.IceTender, SpaceDirector.Landmark.SeedArk, SpaceDirector.Landmark.Prospect,
        SpaceDirector.Landmark.Relay, SpaceDirector.Landmark.Comet, SpaceDirector.Landmark.DustRoad,
    };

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
            var sheet = Png(ArtDir + SpaceDirector.LandmarkAtlas + ".png");
            Story(m);
            Art(m, sheet);
            Place();
            foreach (var l in All)
                if (l != SpaceDirector.Landmark.IceTender)
                    for (int v = 1; v <= SpaceDirector.StoryLayouts; v++) Live(l, v, v % 2 == 0, v <= 2 ? 1f : -1f);
            for (int v = 1; v <= SpaceDirector.StoryLayouts; v++) Tender(v, v % 2 == 1, v <= 2 ? -1f : 1f);
            Opposite();
            Control();
            Preload();
            if (sheet != null) Object.DestroyImmediate(sheet);
        }
        finally
        {
            SpaceDirector.LandmarkSideOverride = 0f;
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[SLT] failures: " + fails);
        return fails;
    }

    static JManifest Manifest()
    {
        string path = ArtDir + SpaceDirector.LandmarkAtlas + ".json";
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

    // ---- story ---------------------------------------------------------------------------------------------------------

    static void Story(JManifest m)
    {
        Check("the courier atlas and its manifest are installed", m != null && m.sprites != null && m.sprites.Length > 0);
        Check("one landmark per leg: Frost -> Seed Ark, Verdant -> Prospect, Ember -> Relay, Tide -> Wanderer, Storm -> Dust Road; " +
              "none on Desert's loop leg or from Space",
              SpaceDirector.LegLandmark(1) == SpaceDirector.Landmark.SeedArk && SpaceDirector.LegLandmark(2) == SpaceDirector.Landmark.Prospect &&
              SpaceDirector.LegLandmark(3) == SpaceDirector.Landmark.Relay && SpaceDirector.LegLandmark(4) == SpaceDirector.Landmark.Comet &&
              SpaceDirector.LegLandmark(5) == SpaceDirector.Landmark.DustRoad && SpaceDirector.LegLandmark(6) == SpaceDirector.Landmark.None &&
              SpaceDirector.LegLandmark(0) == SpaceDirector.Landmark.None);
        bool counts = true;
        foreach (var l in All) counts &= SpaceDirector.LandmarkPartCount(l) >= 1 && SpaceDirector.LandmarkPartCount(l) <= SpaceDirector.LandmarkPartsMax;
        Check("every landmark has its parts (the Dust Road: three buoys and the skiff)", counts && SpaceDirector.LandmarkPartCount(SpaceDirector.Landmark.DustRoad) == 4);
        if (m == null) return;
        bool cells = true; string bad = "";
        foreach (var p in SpaceDirector.LandmarkParts)
        {
            var c = Cell(m, p.cell);
            bool ok = c != null;
            if (ok && p.lamp != SpaceDirector.LampMode.None)
            {
                var l = Cell(m, p.cell + "_lamp");
                ok = l != null && l.w == c.w && l.h == c.h && Mathf.Approximately(l.px, c.px) && Mathf.Approximately(l.py, c.py);
            }
            if (!ok) { cells = false; bad += p.cell + " "; }
        }
        foreach (var mv in SpaceDirector.LandmarkMovers)
            for (int c = 0; c < Mathf.Max(1, mv.cells); c++)
                if (Cell(m, mv.cells > 0 ? mv.cell + "_" + c : mv.cell) == null) { cells = false; bad += mv.cell + " "; }
        Check("every part has its cell (and its lamp cell, same size and pivot); every mover its cells " + bad, cells);
    }

    // ---- art -----------------------------------------------------------------------------------------------------------

    static float Lum(Color c)
    {
        float r = c.r <= .04045f ? c.r / 12.92f : Mathf.Pow((c.r + .055f) / 1.055f, 2.4f);
        float g = c.g <= .04045f ? c.g / 12.92f : Mathf.Pow((c.g + .055f) / 1.055f, 2.4f);
        float b = c.b <= .04045f ? c.b / 12.92f : Mathf.Pow((c.b + .055f) / 1.055f, 2.4f);
        return .2126f * r + .7152f * g + .0722f * b;
    }

    static void Art(JManifest m, Texture2D sheet)
    {
        Check("courier.png loads", sheet != null);
        if (sheet == null || m == null) return;
        int pink = 0, soft = 0, lampOff = 0, lamps = 0;
        var px = sheet.GetPixels32();
        int W = sheet.width;
        foreach (var c in px)
        {
            if (c.a != 0 && c.a != 255) soft++;
            if (c.a > 0 && WorldCue.IsPink(c)) pink++;
        }
        var lum = new List<float>();
        foreach (var r in m.sprites)
        {
            bool isLamp = r.n.EndsWith("_lamp");
            var b = isLamp ? Cell(m, r.n.Substring(0, r.n.Length - 5)) : null;
            for (int y = 0; y < r.h; y++)
                for (int x = 0; x < r.w; x++)
                {
                    var c = px[(r.y + y) * W + r.x + x];
                    if (c.a == 0) continue;
                    if (!isLamp) { lum.Add(Lum(c)); continue; }
                    lamps++;
                    if (b == null || px[(b.y + y) * W + b.x + x].a == 0) lampOff++;
                }
        }
        lum.Sort();
        float mean = 0f; foreach (float f in lum) mean += f; mean /= Mathf.Max(1, lum.Count);
        float p90 = lum.Count > 0 ? lum[Mathf.RoundToInt(.9f * (lum.Count - 1))] : 1f;
        Check("no pink anywhere on the landmarks (" + pink + " px)", pink == 0);
        Check("hard alpha: no halo, no feathered outline (" + soft + " partly transparent px)", soft == 0);
        Check("lamps sit on their part's own pixels (" + lamps + " lamp px, " + lampOff + " off the art)", lamps > 0 && lampOff == 0);
        Check("the landmarks are dark like the story sites (mean " + mean.ToString("F3") + " <= .30, p90 " + p90.ToString("F3") + " <= .62)",
              lum.Count > 0 && mean <= .30f && p90 <= .62f);
        long astc = (long)((W + 5) / 6) * ((sheet.height + 5) / 6) * 16;
        Check("the courier atlas is small: " + W + " x " + sheet.height + ", ~" + astc / 1024 + " KB ASTC 6x6 (<= 384 KB)", astc <= 384 * 1024);
    }

    // ---- scene ---------------------------------------------------------------------------------------------------------

    static WorldBackdrop Fresh(int variant, bool turn, float speed, float side)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = speed;
        SpaceSkySelection.Force(variant, turn);
        SpaceDirector.LandmarkSideOverride = side;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Space");
        wb.Show("Space", false);
        wb.Step(0f);
        return wb;
    }

    static readonly Vector3[] discs = new Vector3[64], marks = new Vector3[8];
    static readonly HashSet<object> exempt = new HashSet<object>();

    // Everything drifting already in the sky when the landmark appeared (it was not asked to fit round a landmark yet).
    static void NoteExempt(SpaceDirector sd)
    {
        exempt.Clear();
        foreach (var pool in sd.Bodies) foreach (var b in pool.items) if (b.active) exempt.Add(b);
        if (sd.Docks != null) foreach (var d in sd.Docks.items) if (d.active) exempt.Add(d);
        if (sd.Debris != null) foreach (var d in sd.Debris.items) if (d.active) exempt.Add(d);
    }

    static int Inside(Vector3[] d, int n, float x, float y, float reach, string what, ref string where)
    {
        for (int i = 0; i < n; i++)
        {
            float dx = x - d[i].x, dy = y - d[i].y, r = d[i].z + reach;
            if (dx * dx + dy * dy < r * r) { if (where.Length < 200) where += what + " "; return 1; }
        }
        return 0;
    }

    static int Intrusions(SpaceDirector sd, ref string where)
    {
        int n = sd.LandmarkDiscs(marks), bad = 0;
        if (n == 0) return 0;
        foreach (var pool in sd.Bodies)
            foreach (var b in pool.items)
            {
                if (!b.active) { exempt.Remove(b); continue; }
                if (b.parent != null || b.sr.sprite == null || exempt.Contains(b) || b.kind == SpaceDirector.Planet) continue;
                bad += Inside(marks, n, b.x, b.y, sd.BodyReach(b), pool.name, ref where);
            }
        if (sd.Docks != null)
            foreach (var d in sd.Docks.items)
            {
                if (!d.active) { exempt.Remove(d); continue; }
                if (!exempt.Contains(d)) bad += Inside(marks, n, d.x, d.y, d.size * SpaceDirector.DockReach, "dock", ref where);
            }
        if (sd.Debris != null)
            foreach (var d in sd.Debris.items)
            {
                if (!d.active) { exempt.Remove(d); continue; }
                if (!exempt.Contains(d)) bad += Inside(marks, n, d.x, d.y, d.size * .5f, "debris", ref where);
            }
        if (sd.AsteroidDrift != null)
            foreach (var r in sd.AsteroidDrift.Rocks)
                if (r.active) bad += Inside(marks, n, r.piece.x, r.piece.y, SpaceAsteroidDrift.Reach(r), "rock", ref where);
        return bad;
    }

    // A landmark disc overlapping a story site disc (both drawn now).
    static int SiteOverlaps(SpaceDirector sd)
    {
        int n = sd.LandmarkDiscs(marks), s = sd.StoryDiscs(discs), bad = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < s; j++)
            {
                float dx = marks[i].x - discs[j].x, dy = marks[i].y - discs[j].y, r = marks[i].z + discs[j].z;
                if (dx * dx + dy * dy < r * r) bad++;
            }
        return bad;
    }

    static float K(WorldBackdrop wb)
    {
        foreach (var t in wb.Current.Tiles) if (t.layer.name == "sky") return t.TileWidth / SpaceDirector.StorySkyW;
        return 7.5f / SpaceDirector.StorySkyW;
    }

    static int First(SpaceDirector.Landmark l)
    {
        for (int i = 0; i < SpaceDirector.LandmarkParts.Length; i++) if (SpaceDirector.LandmarkParts[i].landmark == l) return i;
        return -1;
    }

    // Parts in the lane: a centre inside 20 - 80 %, or an edge more than 16 sky px into it.
    static int LanePokes(SpaceDirector sd, SpaceDirector.Landmark l, float lane, float k)
    {
        int n = 0, first = First(l);
        for (int j = 0; j < SpaceDirector.LandmarkPartCount(l); j++)
        {
            var p = sd.LandmarkPieces.items[j];
            if (!p.active) continue;
            float w = SpaceDirector.LandmarkParts[first + j].w * k;
            if (Mathf.Abs(p.x) < lane || Mathf.Abs(p.x) - w * .5f < lane - 16f * k) n++;
        }
        return n;
    }

    // ---- place: every landmark, sky, orientation and side ---------------------------------------------------------------

    static void Place()
    {
        int combos = 0, placed = 0, side = 0, overlaps = 0, pokes = 0;
        string missed = "";
        for (int v = 1; v <= SpaceDirector.StoryLayouts; v++)
            for (int turn = 0; turn < 2; turn++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var wb = Fresh(v, turn == 1, .2f, s);
                    var sd = wb.Current.Director as SpaceDirector;
                    if (sd == null || !sd.HasLandmarkArt) { Object.DestroyImmediate(wb.gameObject); combos += 5; continue; }
                    float lane = .3f * 2f * wb.Current.HalfWidth, k = K(wb);
                    foreach (var l in All)
                    {
                        if (l == SpaceDirector.Landmark.IceTender) continue;
                        combos++;
                        if (!sd.ShowLandmark(l)) { missed += l + "/v" + v + (turn == 1 ? "t" : "") + " "; continue; }
                        placed++;
                        wb.Step(0f);
                        if (sd.LandmarkSide == s) side++;
                        overlaps += SiteOverlaps(sd);
                        pokes += LanePokes(sd, l, lane, k);
                    }
                    Object.DestroyImmediate(wb.gameObject);
                }
        Check("every leg landmark finds a clear place on every sky, orientation and side (" + placed + " of " + combos + "; " + missed + ")", placed == combos && combos > 0);
        Check("it takes the side it was given (opposite the sun) on " + side + " of " + placed + " (the rest: the sun's side, below it, when the site fills the other)",
              side >= placed * 3 / 4);
        Check("no landmark disc overlaps the story site's (" + overlaps + ")", overlaps == 0);
        Check("the parts stay out of the lane but for the tips (" + pokes + ")", pokes == 0);
    }

    // ---- live ----------------------------------------------------------------------------------------------------------

    static void Live(SpaceDirector.Landmark l, int v, bool turn, float side)
    {
        string tag = l + " v" + v + (turn ? " half-turned" : "") + (side > 0f ? " right" : " left");
        var wb = Fresh(v, turn, .2f, side);
        var sd = wb.Current != null ? wb.Current.Director as SpaceDirector : null;
        if (sd == null || !sd.ShowLandmark(l)) { Check(tag + ": shown", false); if (wb != null) Object.DestroyImmediate(wb.gameObject); return; }
        NoteExempt(sd);
        int parts = SpaceDirector.LandmarkPartCount(l), first = First(l);
        float k = K(wb), lane = .3f * 2f * wb.Current.HalfWidth;
        // orders: the story sites' (above the planets, under the boulders and gameplay); a site part may carry its own small
        // order offset (StoryPart.order), so compare with the site's base: its lamps' order less the lamp offset
        bool orders = sd.StoryLamps == null ||
                      (sd.LandmarkPieces.items[0].sr.sortingOrder ==
                           sd.StoryLamps.items[0].sr.sortingOrder - SpaceDirector.StoryLampOffset + SpaceDirector.StoryPartOffset &&
                       sd.LandmarkLamps.items[0].sr.sortingOrder == sd.StoryLamps.items[0].sr.sortingOrder);
        var lampLo = new float[parts]; var lampHi = new float[parts];
        for (int j = 0; j < parts; j++) { lampLo[j] = 9f; lampHi[j] = -9f; }
        var last = new Vector3[parts];
        float worstStep = 0f;
        int bad = 0, overlaps = 0, pokes = 0, born = 0, offSource = 0, backward = 0, inLane = 0, droneOut = 0, tailIn = 0;
        string where = "";
        var mov = sd.LandmarkMoverPieces;
        var wasOn = new bool[mov.items.Count];
        var prevRel = new Vector2[mov.items.Count];
        const int Steps = 90 * 20;      // a minute and a half (a long leg)
        for (int i = 0; i < Steps; i++)
        {
            moveBackGround.speed = .2f + .2f * Mathf.PingPong(i / (float)Steps * 2f, 1f);
            wb.Step(Dt);
            float anchor = sd.LandmarkAnchorY;
            if (sd.LandmarkShown != l) break;
            bad += Intrusions(sd, ref where);
            overlaps += SiteOverlaps(sd);
            pokes += LanePokes(sd, l, lane, k);
            for (int j = 0; j < parts; j++)
            {
                var p = sd.LandmarkPieces.items[j];
                Vector3 at = p.root.localPosition; at.y -= anchor;      // relative to its anchor (which rides the sky)
                if (i > 0) worstStep = Mathf.Max(worstStep, (at - last[j]).magnitude / Dt);
                last[j] = at;
                var lamp = sd.LandmarkLamps.items[j];
                if (lamp.active) { lampLo[j] = Mathf.Min(lampLo[j], lamp.sr.color.a); lampHi[j] = Mathf.Max(lampHi[j], lamp.sr.color.a); }
            }
            if (l == SpaceDirector.Landmark.Comet)
            {
                // the tail (the art's +x, mirrored on the left) points away from the sun: outward, off the edge
                var p = sd.LandmarkPieces.items[0];
                float a = p.root.localEulerAngles.z * Mathf.Deg2Rad;
                Vector2 tail = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (p.sr.flipX ? -1f : 1f);
                if (tail.x * sd.LandmarkSide < .8f) tailIn++;
            }
            for (int s = 0; s < mov.items.Count; s++)
            {
                var p = mov.items[s];
                if (!p.active) { wasOn[s] = false; continue; }
                int row = sd.LandmarkMoverRow(s);
                var mv = SpaceDirector.LandmarkMovers[row];
                if (mv.orbit)
                {
                    // the drone stays on its dish, inside the relay's keep-out
                    int n = sd.LandmarkDiscs(marks);
                    if (n == 0 || (new Vector2(p.x - marks[0].x, p.y - marks[0].y)).magnitude > marks[0].z) droneOut++;
                    wasOn[s] = true;
                    continue;
                }
                Vector2 rel = new Vector2(p.x, p.y - anchor);
                if (!wasOn[s])
                {
                    born++;
                    // born at its source (one frame of travel allowed)
                    Vector2 src = sd.LandmarkMoverSource(row);
                    if ((new Vector2(p.x, p.y) - src).magnitude > mv.speed * k * Dt * 2f + .02f) offSource++;
                }
                else
                {
                    Vector2 d = rel - prevRel[s], way = sd.LandmarkMoverWay(row);
                    if (Vector2.Dot(d, way) < -1e-4f || Mathf.Abs(d.x * way.y - d.y * way.x) > 1e-3f) backward++;
                }
                if (Mathf.Abs(p.x) < lane) inLane++;
                prevRel[s] = rel; wasOn[s] = true;
            }
        }
        bool lampsMove = true;
        for (int j = 0; j < parts; j++)
        {
            var mode = SpaceDirector.LandmarkParts[first + j].lamp;
            if (mode == SpaceDirector.LampMode.Blink || mode == SpaceDirector.LampMode.Glow || mode == SpaceDirector.LampMode.Flicker)
                lampsMove &= lampHi[j] - lampLo[j] > .2f;
        }
        bool hasMovers = false;
        foreach (var mv in SpaceDirector.LandmarkMovers) hasMovers |= mv.landmark == l && !mv.orbit;
        Check(tag + ": drawn with the story sites' orders", orders);
        Check(tag + ": calm: no part moves faster than .12 u/s against its anchor (worst " + worstStep.ToString("F3") + ")", worstStep <= .12f);
        Check(tag + ": lamps change (beacons blink, work lights breathe, the failing buoy flickers)", lampsMove);
        Check(tag + ": the parts stay out of the lane (" + pokes + " samples)", pokes == 0);
        Check(tag + ": its discs never overlap the story site's (" + overlaps + " samples)", overlaps == 0);
        Check(tag + ": nothing drifting entered a keep-out disc over 90 s (" + bad + " samples: " + where + ")", bad == 0);
        if (hasMovers)
            Check(tag + ": every drifting thing starts at its source and moves one way, outward, never in the lane (" + born + " born, " +
                  offSource + " off source, " + backward + " steps off its way, " + inLane + " in the lane)",
                  born >= 3 && offSource == 0 && backward == 0 && inLane == 0);
        if (l == SpaceDirector.Landmark.Relay) Check(tag + ": the drone circles its dish inside the keep-out (" + droneOut + " samples out)", droneOut == 0);
        if (l == SpaceDirector.Landmark.Comet) Check(tag + ": the tail points away from the sun, off the edge (" + tailIn + " samples not)", tailIn == 0);
        // a paused frame is a still image
        var before = sd.LandmarkPieces.items[0].root.localPosition;
        float a0 = sd.LandmarkLamps.items[0].sr.color.a;
        wb.Step(0f);
        Check(tag + ": dt 0 holds it still", sd.LandmarkPieces.items[0].root.localPosition == before && sd.LandmarkLamps.items[0].sr.color.a == a0);
        if (l == SpaceDirector.Landmark.SeedArk && v == 1)
        {
            long b0 = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 600; i++) sd.StepLandmarks(Dt, 9f);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - b0;
            Check("StepLandmarks allocates nothing over 600 frames (" + used + " B)", used == 0);
        }
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- the Ice Tender: enters from the top on the Space level, crosses, leaves -----------------------------------------

    static void Tender(int v, bool turn, float side)
    {
        string tag = "Ice Tender v" + v + (turn ? " half-turned" : "") + (side > 0f ? " right" : " left");
        var wb = Fresh(v, turn, .3f, side);
        var sd = wb.Current.Director as SpaceDirector;
        if (sd == null || !sd.HasLandmarkArt) { Check(tag + ": art", false); Object.DestroyImmediate(wb.gameObject); return; }
        float k = K(wb), lane = .3f * 2f * wb.Current.HalfWidth, halfH = wb.Current.HalfHeight;
        int tries = 0;
        while (!sd.EnterTender() && tries < 600) { tries++; for (int i = 0; i < 10; i++) wb.Step(Dt); }
        bool entered = sd.LandmarkShown == SpaceDirector.Landmark.IceTender;
        Check(tag + ": enters (after " + tries + " waits for a clear path)", entered);
        if (!entered) { Object.DestroyImmediate(wb.gameObject); return; }
        NoteExempt(sd);
        float startY = sd.LandmarkPieces.items[0].y;
        bool seen = false;
        int bad = 0, overlaps = 0, pokes = 0, born = 0, offSource = 0, inLane = 0, steps = 0;
        string where = "";
        var mov = sd.LandmarkMoverPieces;
        var wasOn = new bool[mov.items.Count];
        while (sd.LandmarkShown == SpaceDirector.Landmark.IceTender && steps < 20 * 400)
        {
            wb.Step(Dt);
            steps++;
            if (sd.LandmarkShown != SpaceDirector.Landmark.IceTender) break;
            var p = sd.LandmarkPieces.items[0];
            seen |= Mathf.Abs(p.y) < halfH * .5f;
            bad += Intrusions(sd, ref where);
            overlaps += SiteOverlaps(sd);
            pokes += LanePokes(sd, SpaceDirector.Landmark.IceTender, lane, k);
            for (int s = 0; s < mov.items.Count; s++)
            {
                var m = mov.items[s];
                if (!m.active) { wasOn[s] = false; continue; }
                if (!wasOn[s])
                {
                    born++;
                    var mv = SpaceDirector.LandmarkMovers[sd.LandmarkMoverRow(s)];
                    if ((new Vector2(m.x, m.y) - sd.LandmarkMoverSource(sd.LandmarkMoverRow(s))).magnitude > mv.speed * k * Dt * 2f + .02f) offSource++;
                }
                if (Mathf.Abs(m.x) < lane) inLane++;
                wasOn[s] = true;
            }
        }
        Check(tag + ": entered above the view, crossed it and left (" + (steps * Dt).ToString("F0") + " s)",
              startY > halfH && seen && sd.LandmarkShown == SpaceDirector.Landmark.None);
        Check(tag + ": the hulk stays out of the lane (" + pokes + ")", pokes == 0);
        Check(tag + ": never over the story site (" + overlaps + ")", overlaps == 0);
        Check(tag + ": nothing drifting entered its keep-out (" + bad + ": " + where + ")", bad == 0);
        Check(tag + ": frozen cargo is born at the split hold and drifts out, never into the lane (" + born + " born, " + offSource + " off source, " + inLane + " in the lane)",
              born >= 3 && offSource == 0 && inLane == 0);
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- the sun's other side -------------------------------------------------------------------------------------------

    static void Opposite()
    {
        SpaceDirector.LandmarkSideOverride = 0f;     // (the other checks force a side)
        Check("a landmark takes the side opposite the sun (sun left -> right, sun right -> left)",
              SpaceDirector.LandmarkSideFor(-1f) == 1f && SpaceDirector.LandmarkSideFor(1f) == -1f);
        var wb = Fresh(1, false, .2f, 0f);
        var sd = wb.Current.Director as SpaceDirector;
        if (sd != null && sd.ShowLandmark(SpaceDirector.Landmark.SeedArk) && wb.Current.Sun != null)
            Check("live: the Seed Ark on the side opposite the run's sun (" + wb.Current.Sun.Side + " -> " + sd.LandmarkSide + ")",
                  sd.LandmarkSide == -wb.Current.Sun.Side || sd.LandmarkAnchorY < 0f);
        Object.DestroyImmediate(wb.gameObject);
    }

    // ---- control: a body on a disc is caught; the director's own checks refuse it ------------------------------------------

    static void Control()
    {
        var wb = Fresh(2, false, .2f, 1f);
        var sd = wb.Current.Director as SpaceDirector;
        int caught = 0; bool refused = false;
        if (sd != null && sd.ShowLandmark(SpaceDirector.Landmark.Relay))
        {
            wb.Step(0f);
            int n = sd.LandmarkDiscs(marks);
            BackdropPiece st = null;
            foreach (var pool in sd.Bodies) foreach (var b in pool.items) if (st == null && !b.active) st = b;
            if (n > 0 && st != null)
            {
                st.Show(true); st.parent = null; st.children = null;
                st.x = marks[0].x; st.y = marks[0].y; st.size = .5f; st.kind = SpaceDirector.Planetoid;
                string dummy = "";
                exempt.Clear();
                caught = Intrusions(sd, ref dummy);
                st.Show(false);
                refused = !sd.StoryClearAt(marks[0].x, marks[0].y, .2f) && !sd.StoryFit(marks[0].x, marks[0].y + 1f, .2f, .05f);
            }
        }
        Check("control: a body forced onto a landmark disc is caught (" + caught + ")", caught > 0);
        Check("control: the Story* checks refuse a spot on a landmark disc", refused);
        Object.DestroyImmediate(wb.gameObject);
    }

    static void Preload()
    {
        Check("the courier atlas is preloaded with Space's", System.Array.IndexOf(WorldArtPreload.AtlasesOf("Space"), SpaceDirector.LandmarkAtlas) >= 0);
    }
}
