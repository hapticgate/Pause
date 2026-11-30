using UnityEditor.SceneManagement;
using UnityEngine;

// Frost's ground lights (FrostGroundLights): the lamps the mid tiles paint glow, flicker, pulse and blink.
//   * every variant has its lamps (FrostGroundLightsTuning.Points, frost_redraw/ground_lights.py), all of known kinds,
//     inside the tile;
//   * PINNED: every light drawn sits on its own spot of the mid tile (GroundPlanner.UV of where it is drawn = its point),
//     through scrolling, every frame, on every copy of the tile;
//   * small: drawn 3..16 px wide on a 1080 px phone; under its alpha cap; never pink (WorldCue.IsPink) -- pink is the
//     hostile cue outside Space;
//   * photosensitivity: no light swings by more than .3 of its range faster than MaxHz; a strobe flashes at most
//     every StrobeEveryMin s;
//   * a paused game (dt 0) is a still frame; the pool holds what a phone sees; no allocation per frame.
// ... and the story loop's ALIVE overlays (FrostAlive, v2 Port Halvard's smoke, steam, beacons and beam; Art/Worlds/Frost/backdrop_story_v2~/alive.py):
//   * only a layout with Backdrop3/v<n>/overlays.json has them (v2), every overlay with its 8 frames, a frame time no faster than 100 ms, no pink;
//   * PINNED: every copy drawn sits on its own tile texel (GroundPlanner.UV), through scrolling; UNSCALED: one strip px is one screen px;
//   * they animate; dt 0 is a still frame; the pool holds a phone's view; no allocation per frame.
public static class FrostGroundLightsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[FGL] PASS  " : "[FGL] FAIL  ") + what);
        if (!ok) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        float savedSpeed = moveBackGround.speed;
        try
        {
            Table();
            for (int v = 1; v <= 4; v++) Live(v);
            Rates();
            for (int v = 1; v <= 4; v++) Alive(v);
        }
        finally
        {
            moveBackGround.speed = savedSpeed;
            Time.timeScale = 1f;
            FrostBackdropSelection.Reset();
            EliteSystem.Clear();
            if (WorldBackdrop.Instance != null) Object.DestroyImmediate(WorldBackdrop.Instance.gameObject);
        }
        Debug.Log("[FGL] failures: " + fails);
        return fails;
    }

    static WorldBackdrop Fresh(int variant)
    {
        EliteSystem.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Time.timeScale = 1f;
        moveBackGround.speed = .6f;
        FrostBackdropSelection.Reset();
        FrostBackdropSelection.Seed(11);
        FrostBackdropSelection.Force = variant;
        var cam = Camera.main;
        cam.orthographic = true;
        cam.aspect = 1080f / 2400f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2400);
        var wb = WorldBackdrop.Create("Frost");
        wb.Show("Frost", false);
        return wb;
    }

    static void Table()
    {
        var pts = FrostGroundLightsTuning.Points;
        Check("a lamp table for every variant (" + pts.Length + " entries, index 0 unused)", pts.Length == 5);
        for (int v = 1; v < pts.Length; v++)
        {
            int n = FrostGroundLights.Count(v);
            bool ok = true;
            foreach (var it in pts[v].Split(';'))
            {
                var f = it.Split(',');
                ok &= f.Length == 3 && FrostGroundLightsTuning.Kinds.IndexOf(f[2]) >= 0;
                if (f.Length == 3)
                {
                    float x = float.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture);
                    float y = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture);
                    ok &= x >= 0f && x < 896f && y >= 0f && y < (FrostTuning.IsLoop(v) ? FrostTuning.TileTexelsH(v) : 1792f);
                }
            }
            if (FrostTuning.IsWild(v))     // (a wild loop, 2026-11-30: its one human trace -- v1 the survey beacon on the Old Floe, v4 the buried radio mast)
                Check("v" + v + " (wild): one painted lamp, its one human trace's beacon (" + n + ", kind '" + pts[v] + "'), inside the loop's 896 x 4096 texels", n == 1 && pts[v].EndsWith(",b") && ok);
            else
                Check("v" + v + ": " + n + " painted lamps (>= 10), each of a known kind, inside the tile's master (896 x 1792; a story loop 896 x 4096)", n >= 10 && ok);
        }
        bool pink = false;
        foreach (char k in FrostGroundLightsTuning.Kinds) pink |= WorldCue.IsPink(FrostGroundLightsTuning.ColorOf(k));
        Check("no light is drawn in the hostile pink", !pink);
        Check("photosensitivity: flicker / pulse rates <= MaxHz " + FrostGroundLightsTuning.MaxHz + ", strobes >= 2 s apart",
              FrostGroundLightsTuning.FireHz <= FrostGroundLightsTuning.MaxHz && FrostGroundLightsTuning.WindowHz <= FrostGroundLightsTuning.MaxHz &&
              FrostGroundLightsTuning.BeaconHzMax <= FrostGroundLightsTuning.MaxHz && 1f / FrostGroundLightsTuning.RimPeriod <= FrostGroundLightsTuning.MaxHz &&
              FrostGroundLightsTuning.StrobeEveryMin >= 2f);
    }

    static void Live(int v)
    {
        var wb = Fresh(v);
        var d = wb.Current != null ? wb.Current.Director as FrostDirector : null;
        if (d == null || d.GroundLights == null || d.Planner == null) { Check("v" + v + ": Frost director with its ground lights", false); return; }
        var gl = d.GroundLights;
        var planner = d.Planner;
        if (FrostTuning.IsWild(v) && planner.Tile != null && planner.Tile.TileHeight > 0f)
        {
            // a wild loop's one lamp may lie a screen or two up the 4096-texel loop: the ground is brought to it (the tile's own scroll moved
            // forward a whole number of loops plus the step that puts the lamp in the middle of the view, as FrostSites.ShowSiteAt does)
            var f = FrostGroundLightsTuning.Points[v].Split(';')[0].Split(',');
            float tv = 1f - (float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture) + .5f) / FrostTuning.TileTexelsH(v);
            double h = planner.Tile.TileHeight, want = -wb.Current.HalfHeight + tv * h;
            planner.Tile.travel = want + System.Math.Ceiling((planner.Tile.travel - want) / h) * h;
        }
        float pxPerUnit = 1080f / (2f * wb.Current.HalfWidth);
        int peak = 0, offSpot = 0, frames = 0, overflow = 0;
        float minPx = float.MaxValue, maxPx = 0f, maxA = 0f;
        bool pink = false;
        for (float t = 0f; t < 20f; t += Dt)
        {
            wb.Step(Dt);
            frames++;
            peak = Mathf.Max(peak, gl.Live);
            overflow = Mathf.Max(overflow, gl.Overflow);
            for (int i = 0; i < gl.Capacity; i++)
            {
                Vector2 uv; Vector3 local; Color c; float w; char k;
                if (!gl.Probe(i, out uv, out local, out c, out w, out k)) continue;
                // where it is drawn, read back as a spot of the tile, is its own point (both wrap)
                var at = planner.UV(local.x, planner.GroundY(local.y));
                float du = Mathf.Abs(at.x - uv.x), dv = Mathf.Abs(at.y - uv.y);
                du = Mathf.Min(du, 1f - du); dv = Mathf.Min(dv, 1f - dv);
                if (du * planner.Tile.TileWidth > .002f || dv * planner.Tile.TileHeight > .002f) offSpot++;
                if (c.a > 0f)
                {
                    minPx = Mathf.Min(minPx, w * pxPerUnit);
                    maxPx = Mathf.Max(maxPx, w * pxPerUnit);
                    maxA = Mathf.Max(maxA, c.a);
                    pink |= WorldCue.IsPink(c);
                }
            }
        }
        Check("v" + v + ": the painted lamps light up (peak " + peak + " in view, " + gl.PointCount + " a tile)", peak >= (FrostTuning.IsLoop(v) ? gl.PointCount : gl.PointCount * 2) && peak > 0);     // (448 px tiles: >= 2 copies of every lamp in view; a story loop is one tile across: every lamp of the port, once)
        Check("v" + v + ": every light stays pinned on its lamp of the mid tile (" + offSpot + " off over " + frames + " frames)", offSpot == 0);
        Check("v" + v + ": small, never a blob or a speck (" + minPx.ToString("F1") + " .. " + maxPx.ToString("F1") + " px on a 1080 px phone, 3 .. 16)",
              minPx >= 3f && maxPx <= 16f);
        Check("v" + v + ": alpha capped (" + maxA.ToString("F2") + " <= .9), no pink", maxA <= .9f && !pink);
        Check("v" + v + ": the pool holds a phone's view (" + overflow + " lights without a renderer)", overflow == 0);

        // a paused game is a still frame
        float clock = gl.Clock;
        var before = new Color[gl.Capacity];
        for (int i = 0; i < gl.Capacity; i++) { Vector2 uv; Vector3 l; float w; char k; gl.Probe(i, out uv, out l, out before[i], out w, out k); }
        wb.Step(0f);
        bool still = Mathf.Approximately(clock, gl.Clock);
        for (int i = 0; i < gl.Capacity && still; i++) { Vector2 uv; Vector3 l; Color c; float w; char k; gl.Probe(i, out uv, out l, out c, out w, out k); still &= c == before[i]; }
        Check("v" + v + ": dt 0 is a still frame (no light changes)", still);

        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 60; i++) gl.Step(Dt); });
        Check("v" + v + ": no allocation per frame (" + bytes + " B over 60 steps)", bytes == 0);
        Object.DestroyImmediate(wb.gameObject);
    }

    static void Alive(int v)
    {
        bool has = System.IO.File.Exists("Assets/Art/Backgrounds/Resources/Worlds/Frost/Backdrop3/v" + v + "/" + FrostAlive.Atlas + ".json");
        var wb = Fresh(v);
        var d = wb.Current != null ? wb.Current.Director as FrostDirector : null;
        if (d == null || d.Alive == null || d.Planner == null) { Check("v" + v + ": Frost director with its alive overlays", false); return; }
        var al = d.Alive;
        if (!has)
        {
            Check("v" + v + ": no alive overlays on a layout without overlays.json (" + al.Count + ")", al.Count == 0 && al.Capacity == 0);
            Object.DestroyImmediate(wb.gameObject);
            return;
        }
        bool frames = true, pink = false;
        int slowest = int.MaxValue;
        for (int o = 0; o < al.Count; o++)
        {
            var f = al.FramesOf(o);
            frames &= f.Length == FrostAlive.Frames;
            slowest = Mathf.Min(slowest, al.Def(o).ms);
        }
        var sheet = new Texture2D(2, 2);
        sheet.LoadImage(System.IO.File.ReadAllBytes("Assets/Art/Backgrounds/Resources/Worlds/Frost/Backdrop3/v" + v + "/" + FrostAlive.Atlas + ".png"));
        foreach (var c in sheet.GetPixels()) if (c.a > .02f && WorldCue.IsPink(c)) { pink = true; break; }
        Object.DestroyImmediate(sheet);
        Check("v" + v + ": " + al.Count + " alive overlays (>= 8), each with its 8 frames, none faster than 100 ms a frame (" + slowest + "), no pink",
              al.Count >= 8 && frames && slowest >= 100 && !pink);
        var planner = d.Planner;
        float pxPerUnit = 1080f / (2f * wb.Current.HalfWidth);
        int offSpot = 0, badScale = 0, peak = 0, overflow = 0, samples = 0;
        var seen = new System.Collections.Generic.HashSet<Sprite>();
        for (float t = 0f; t < 20f; t += Dt)
        {
            wb.Step(Dt);
            peak = Mathf.Max(peak, al.Live);
            overflow = Mathf.Max(overflow, al.Overflow);
            for (int i = 0; i < al.Capacity; i++)
            {
                SpriteRenderer sr;
                int o = al.Probe(i, out sr);
                if (o < 0 || !sr.enabled) continue;
                samples++;
                seen.Add(sr.sprite);
                var def = al.Def(o);
                var local = sr.transform.localPosition;
                var at = planner.UV(local.x, planner.GroundY(local.y));
                float du = Mathf.Abs(at.x - def.x / al.TileTexelsW), dv = Mathf.Abs(at.y - (1f - def.y / al.TileTexelsH));
                du = Mathf.Min(du, 1f - du); dv = Mathf.Min(dv, 1f - dv);
                if (du * planner.Tile.TileWidth > .002f || dv * planner.Tile.TileHeight > .002f) offSpot++;
                // one strip px = one px of the ground's screen scale (the strips are cut at the tile's 1080 x .98 / 896 px a texel; the
                // ground is laid 2 % wider than the view -- BackdropSet's 1.02 overscan -- so a strip px is that ground px, as TideBakedTest
                // holds its overlays: at the cruise altitude, the set root's ground scale 1 here)
                float drawnUnits = sr.sprite.rect.width * sr.transform.localScale.x / sr.sprite.pixelsPerUnit;
                if (Mathf.Abs(drawnUnits / al.UnitsPerPx - sr.sprite.rect.width) > .6f || Mathf.Abs(al.UnitsPerPx * pxPerUnit - 1f) > .03f) badScale++;
            }
        }
        Check("v" + v + ": every alive overlay stays pinned on its tile texel (" + offSpot + " off over " + samples + " samples)", samples > 0 && offSpot == 0);
        Check("v" + v + ": drawn unscaled, one strip px a ground screen px (within 3 % of a phone px; " + badScale + " off)", badScale == 0);
        Check("v" + v + ": they animate (" + seen.Count + " distinct frames seen) and the pool holds a phone's view (peak " + peak + ", " + overflow + " without a renderer)",
              seen.Count >= 16 && overflow == 0);

        var before = new Sprite[al.Capacity];
        for (int i = 0; i < al.Capacity; i++) { SpriteRenderer sr; al.Probe(i, out sr); before[i] = sr != null && sr.enabled ? sr.sprite : null; }
        wb.Step(0f);
        bool still = true;
        for (int i = 0; i < al.Capacity; i++) { SpriteRenderer sr; al.Probe(i, out sr); still &= (sr != null && sr.enabled ? sr.sprite : null) == before[i]; }
        Check("v" + v + ": dt 0 is a still frame (no overlay changes frame)", still);
        long bytes = TestHarness.AllocatedBytes(() => { for (int i = 0; i < 60; i++) al.Step(Dt); });
        Check("v" + v + ": alive overlays allocate nothing per frame (" + bytes + " B over 60 steps)", bytes == 0);
        Object.DestroyImmediate(wb.gameObject);
    }

    // Every kind, many seeds: count the big swings (rising through the middle of a >= .3 range) per second.
    static void Rates()
    {
        float worst = 0f, strobeGap = float.MaxValue;
        for (int kind = 0; kind < FrostGroundLightsTuning.Kinds.Length; kind++)
            for (uint seed = 1; seed < 40; seed++)
            {
                int rises = 0;
                float lastFlash = -10f;
                bool high = false;
                const float T = 20f;
                for (float t = 0f; t < T; t += 1f / 120f)
                {
                    float l = FrostGroundLights.Level(kind, seed * 2654435761u, t, .3f, .6f);
                    if (!high && l > .65f) { high = true; rises++; if (FrostGroundLightsTuning.Kinds[kind] == 's') { if (lastFlash >= 0f) strobeGap = Mathf.Min(strobeGap, t - lastFlash); lastFlash = t; } }
                    else if (high && l < .35f) high = false;
                }
                worst = Mathf.Max(worst, rises / T);
            }
        Check("no light swings faster than " + FrostGroundLightsTuning.MaxHz + " Hz (worst " + worst.ToString("F2") + " Hz)", worst <= FrostGroundLightsTuning.MaxHz);
        Check("strobes flash >= " + FrostGroundLightsTuning.StrobeEveryMin + " s apart (closest " + strobeGap.ToString("F2") + " s)",
              strobeGap >= FrostGroundLightsTuning.StrobeEveryMin - .02f);
    }
}
