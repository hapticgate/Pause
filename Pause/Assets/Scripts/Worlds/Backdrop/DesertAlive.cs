using UnityEngine;

// Desert's STORY LIFE (smoke and life in every environment): the live loops a story layout pins to its painted places, as DATA
// in the layout's folder (Backdrop3/v<n>/alive.json):
//
//   spots     a loop from the shared ambient atlases (DesertAmbientCatalog) or the layout's own atlas (v<n>/life: "spill", ...)
//             PINNED to a tile texel (x, y = the sprite's centre), w texels wide, at its own alpha. r (texels) is its KEEP-OUT: no
//             worm, dust devil or other wanderer is placed in it (DesertDirector.TouchesProp counts it).
//   circles   birds circling a ground point (x, y), r texels out, one turn every `period` seconds, n evenly spaced. Their 8-frame
//             strip (v<n>/life: vulture_00..07, drawn facing UP, turned to their heading) is the layout's own atlas.
//   props     the story's live props PLACED (kind, its centre's tile texel): DesertDirector.StoryProps puts each up once a pass, on
//             level floor clear of the talus (data.py PROPS; BackdropStoryLoopTest holds every footprint on open ground)
//   riders    a loop that rides each live prop of a kind (DesertPropsTuning): the nomad camp's cook smoke, the dig's dust.
//             Positions are fractions of the prop's drawn width from its centre; riders sit in the prop's own keep-out.
// Everything rides the ground (the "ground" layer's rate) one copy at a time (the tile is several screens tall), animated from
// the director's clock (a paused game is a still frame). A layout without alive.json shows none of it. Nothing is allocated per
// frame.
public static class DesertAliveTuning
{
    public const string File = "alive", Atlas = "life", Bird = "vulture";   // (the atlas is a texture + manifest pair: it cannot share the data's name)
    public const float TileW = 896f, TileH = 4096f;
    public const int SpotPool = 16, BirdPool = 8, RiderPool = 6;
    public const int SpireSpotPool = 48, MoverPool = 4;   // (Spire's ground sets pin up to 21 loops a set: v3 lamps, v5 rod tips and drums)
    public const float BirdFps = 6f;

    // fps: the loop's own rate (0: DesertAmbientCatalog.FpsOf, 8 by default). group / phase (Spire): the spots of one group are ONE
    // system on one clock, so they blink together or chase in order: a frame is (clock + phase) * fps, phase in seconds (no group: the
    // old scattered i * 3 frames).
    [System.Serializable] public class Spot { public string loop, name; public float x, y, w, alpha, r, fps; public string group; public float phase; }   // (name: the spot's own id, Spire's loops share micro-loops)
    // A sprite that TRAVELS a measured line (a gondola on its painted cable): from (x0, y0) to (x1, y1) in tile texels and back, speed
    // texels a second; (dx, dy) is the sprite centre's offset from the line point (the cabin hangs below the cable). Its own frames loop at fps.
    [System.Serializable] public class Mover { public string loop, group; public float x0, y0, x1, y1, speed, w, alpha, fps, dx, dy, phase; }
    [System.Serializable] public class Circle { public float x, y, r, w, period; public int n; }
    [System.Serializable] public class Rider { public string kind, loop; public float dx, dy, w, alpha; public float[] tint; }
    [System.Serializable] public class Placed { public string kind; public float x, y, scale; }   // (scale: a story site's size as a share of its drawing's cell, 0 = the table's usual width)
    [System.Serializable] public class Data { public Spot[] spots = new Spot[0]; public Circle[] circles = new Circle[0]; public Rider[] riders = new Rider[0]; public Placed[] props = new Placed[0]; public Placed[] sites = new Placed[0]; public Mover[] movers = new Mover[0]; }

    public static Data Load(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + File);
        var d = t != null ? JsonUtility.FromJson<Data>(t.text) : null;
        if (d == null) return new Data();
        if (d.spots == null) d.spots = new Spot[0];
        if (d.circles == null) d.circles = new Circle[0];
        if (d.riders == null) d.riders = new Rider[0];
        if (d.props == null) d.props = new Placed[0];
        if (d.sites == null) d.sites = new Placed[0];
        if (d.movers == null) d.movers = new Mover[0];
        return d;
    }

    // Where a mover is `seconds` after it set off: ping-pong along its line (texel x, y of the line point; no offset).
    public static void MoverAt(Mover m, float seconds, out float x, out float y)
    {
        float dx = m.x1 - m.x0, dy = m.y1 - m.y0, len = Mathf.Sqrt(dx * dx + dy * dy);
        if (len < 1e-3f || m.speed <= 0f) { x = m.x0; y = m.y0; return; }
        float t = Mathf.Repeat((seconds + m.phase) * m.speed, 2f * len);
        float u = (t < len ? t : 2f * len - t) / len;
        x = m.x0 + dx * u; y = m.y0 + dy * u;
    }
}

public partial class DesertDirector
{
    DesertAliveTuning.Data alive = new DesertAliveTuning.Data();
    BackdropPool spotPool, birdPool, riderPool, moverPool;
    BackdropPiece[] spotPieces = new BackdropPiece[0], birdPieces = new BackdropPiece[0], riderPieces = new BackdropPiece[0], moverPieces = new BackdropPiece[0];
    Sprite[][] spotFrames = new Sprite[0][], riderFrames = new Sprite[0][], moverFrames = new Sprite[0][];
    float[] spotFps = new float[0], riderFps = new float[0], moverFps = new float[0];

    // How many pinned loops a layout may carry (Spire's sets pin up to 21: lamps, rod tips, drums).
    protected virtual int SpotLimit { get { return DesertAliveTuning.SpotPool; } }
    int[] riderKind = new int[0];
    Sprite[] birdFrames = new Sprite[0];

    public DesertAliveTuning.Data Alive => alive;
    public BackdropPool AliveSpots => spotPool;
    public BackdropPool AliveBirds => birdPool;
    public BackdropPool AliveRiders => riderPool;
    public BackdropPool AliveMovers => moverPool;
    // the pinned loops whose frames are missing from their atlas (tests: 0)
    public int AliveSpotsWithoutArt { get { int n = 0; foreach (var f in spotFrames) if (f == null || f.Length == 0) n++; foreach (var f in moverFrames) if (f == null || f.Length == 0) n++; return n; } }   // (movers count too)

    void BuildAlive()
    {
        alive = DesertAliveTuning.Load(BackdropCatalog.TileFolder(set.Spec.world, set.Variant));
        int ns = Mathf.Min(alive.spots.Length, SpotLimit);
        spotFrames = new Sprite[ns][]; spotFps = new float[ns]; spotPieces = new BackdropPiece[ns];
        for (int i = 0; i < ns; i++) { spotFrames[i] = LoopFrames(alive.spots[i].loop); spotFps[i] = alive.spots[i].fps > 0f ? alive.spots[i].fps : DesertAmbientCatalog.FpsOf(alive.spots[i].loop); }
        int nm = Mathf.Min(alive.movers.Length, DesertAliveTuning.MoverPool);
        moverFrames = new Sprite[nm][]; moverFps = new float[nm]; moverPieces = new BackdropPiece[nm];
        for (int i = 0; i < nm; i++) { moverFrames[i] = LoopFrames(alive.movers[i].loop); moverFps[i] = alive.movers[i].fps > 0f ? alive.movers[i].fps : DesertAmbientCatalog.FpsOf(alive.movers[i].loop); }
        int nr = alive.riders.Length;
        riderFrames = new Sprite[nr][]; riderFps = new float[nr]; riderKind = new int[nr];
        for (int i = 0; i < nr; i++)
        {
            riderFrames[i] = LoopFrames(alive.riders[i].loop); riderFps[i] = DesertAmbientCatalog.FpsOf(alive.riders[i].loop);
            riderKind[i] = -1;
            for (int k = 0; k < DesertPropsTuning.Kinds.Length; k++) if (DesertPropsTuning.Kinds[k].name == alive.riders[i].kind) riderKind[i] = k;
        }
        int nb = 0;
        foreach (var c in alive.circles) nb += Mathf.Max(0, c.n);
        nb = Mathf.Min(nb, DesertAliveTuning.BirdPool);
        if (nb > 0) birdFrames = set.VariantAtlas(DesertAliveTuning.Atlas).Frames(DesertAliveTuning.Bird);
        if (birdFrames.Length == 0) nb = 0;
        if (ns > 0) { spotPool = Pool("ground", ns, false, -2); Grade(spotPool, "ground", 1f, 0f); spotPieces = Take(spotPool, ns); }
        if (nm > 0) { moverPool = Pool("ground", nm, false, -1); Grade(moverPool, "ground", 1f, 0f); moverPieces = Take(moverPool, nm); }
        if (nr > 0) { riderPool = Pool("ground", DesertAliveTuning.RiderPool, false, -1); Grade(riderPool, "ground", 1f, 0f); riderPieces = Take(riderPool, DesertAliveTuning.RiderPool); }
        if (nb > 0) { birdPool = Pool("ground", nb, false, 4); Grade(birdPool, "ground", 1f, 0f); birdPieces = Take(birdPool, nb); }
    }

    // a shared ambient loop's frames, else the layout's own (v<n>/life)
    Sprite[] LoopFrames(string loop)
    {
        string atlas = DesertAmbientCatalog.AtlasOf(loop);
        return atlas != null ? set.Atlas(atlas).Frames(loop) : set.VariantAtlas(DesertAliveTuning.Atlas).Frames(loop);
    }

    // every piece of a pool, taken before any is hidden (Spawn hands out the first idle one)
    static BackdropPiece[] Take(BackdropPool pool, int n)
    {
        var a = new BackdropPiece[n];
        for (int i = 0; i < n; i++) a[i] = pool.Spawn();
        foreach (var p in a) if (p != null) p.Show(false);
        return a;
    }

    // A tile texel's ground point: the copy nearest the ground point `near` (the view: planner.Travel).
    void TexelGround(float tx, float ty, double near, out float x, out double gy)
    {
        GroundSpace.FromTexel(planner.Tile, set.HalfHeight, tx, ty, DesertAliveTuning.TileW, DesertAliveTuning.TileH, near, out x, out gy);
    }

    float TexelUnits { get { return planner.Tile.TileWidth / DesertAliveTuning.TileW; } }

    // ---- the story's elite launch sites (alive.json "sites": each kind where its story puts it, never dealt) ----
    // Is this layout's every launch site placed by its story?
    bool StorySites { get { return alive != null && alive.sites.Length > 0; } }

    // Put up a story site: `want` (a DesertTuning.SiteNames index, -1 any) at the next copy of its spot ahead of the view. A regular
    // spawn (`soon`) takes only a spot whose copy is in the usual spawn band; an elite's call takes the nearest spot ahead, of a kind it
    // names if there is one, else any.
    bool StorySite(int want, bool soon)
    {
        double lo = planner.Travel + HalfH + DesertTuning.SpawnAbove, hi = lo + DesertTuning.SpawnBand;
        double loop = planner.Tile.TileHeight;
        int best = -1; float bx = 0f; double bgy = double.MaxValue;
        for (int pass = 0; pass < 2 && best < 0; pass++)
            for (int i = 0; i < alive.sites.Length; i++)
            {
                int kind = System.Array.IndexOf(Docks.names, alive.sites[i].kind);
                if (kind < 0 || siteClosed[kind] == null || siteOpen[kind] == null) continue;
                if (pass == 0 && want >= 0 && kind != want) continue;
                float x; double gy;
                TexelGround(alive.sites[i].x, alive.sites[i].y, soon ? (lo + hi) * .5 : lo + loop * .5, out x, out gy);
                if (gy < lo || (soon && gy > hi)) continue;
                if (gy < bgy) { best = i; bx = x; bgy = gy; }
            }
        if (best < 0) return false;
        int k = System.Array.IndexOf(Docks.names, alive.sites[best].kind);
        // (a table with a cell size draws each story site at its own scale of the tile: Spire's; else the usual width)
        float size = Docks.cellPx > 0f && alive.sites[best].scale > 0f ? Docks.cellPx * alive.sites[best].scale * TexelUnits
                                                                       : .5f * (DesertTuning.SiteMin + DesertTuning.SiteMax) * Docks.widthK[k];
        var rule = DesertTuning.Rule(Docks.closed[k]);
        float rx = GroundPlanner.HalfX(rule, size), ry = GroundPlanner.HalfY(rule, size);
        if (TouchesProp(bx, bgy, rx, ry)) return false;
        var p = Put(sites, siteLaunch[k] != null ? dockArt : siteArt, Docks.closed[k], size, bx, bgy, false);
        if (p == null) return false;
        p.dockTint = dockTints[k];
        Tinted(p, 1f);
        p.kind = k;
        p.tier = 0;
        p.life = 0f;
        SitesSpawned++;
        return true;
    }

    void ShowAt(BackdropPiece p, Sprite s, float x, float y, float w, Color c)
    {
        if (p == null) return;
        if (s == null || Mathf.Abs(y) > HalfH + w || Mathf.Abs(x) > HalfW + w) { if (p.active) p.Show(false); return; }
        if (!p.active) p.Show(true);
        SetSprite(p, s, w);
        p.x = x; p.y = y; p.color = c;
        Place(p);
        Paint(p, 1f);
    }

    void StepAlive()
    {
        if (planner == null || !planner.Ready) return;
        float k = TexelUnits;
        for (int i = 0; i < spotPieces.Length; i++)
        {
            var s = alive.spots[i]; var fr = spotFrames[i];
            float x; double gy;
            TexelGround(s.x, s.y, planner.Travel, out x, out gy);
            Sprite f = fr.Length > 0 ? fr[SpotFrame(s, clock, spotFps[i], i, fr.Length)] : null;
            ShowAt(spotPieces[i], f, x, planner.Y(gy), s.w * k, new Color(1f, 1f, 1f, s.alpha));
        }
        for (int i = 0; i < moverPieces.Length; i++)
        {
            var m = alive.movers[i]; var fr = moverFrames[i];
            float mx, my, x; double gy;
            DesertAliveTuning.MoverAt(m, clock, out mx, out my);
            TexelGround(mx + m.dx, my + m.dy, planner.Travel, out x, out gy);
            Sprite f = fr.Length > 0 ? fr[Mathf.Max(0, Mathf.FloorToInt((clock + m.phase) * moverFps[i])) % fr.Length] : null;
            ShowAt(moverPieces[i], f, x, planner.Y(gy), m.w * k, new Color(1f, 1f, 1f, m.alpha));
        }
        int b = 0;
        foreach (var c in alive.circles)
        {
            float cx; double cgy;
            TexelGround(c.x, c.y, planner.Travel, out cx, out cgy);
            float cy = planner.Y(cgy);
            for (int j = 0; j < c.n && b < birdPieces.Length; j++, b++)
            {
                float a = 2f * Mathf.PI * (clock / Mathf.Max(1f, c.period) + j / (float)c.n);
                float x = cx + Mathf.Cos(a) * c.r * k, y = cy + Mathf.Sin(a) * c.r * k * .8f;
                var p = birdPieces[b];
                ShowAt(p, birdFrames[(int)(clock * DesertAliveTuning.BirdFps + j * 3) % birdFrames.Length], x, y, c.w * k, Color.white);
                // heading: the circle's tangent (counter-clockwise); the strip faces up
                if (p != null && p.active) p.body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(Mathf.Cos(a) * .8f, -Mathf.Sin(a)) * Mathf.Rad2Deg - 90f);
            }
        }
        int r = 0;
        if (props != null && riderPieces.Length > 0)
            foreach (var p in props.items)
            {
                if (!p.active || r >= riderPieces.Length) continue;
                for (int i = 0; i < riderKind.Length && r < riderPieces.Length; i++)
                {
                    if (riderKind[i] != p.kind || riderFrames[i].Length == 0) continue;
                    var d = alive.riders[i];
                    var t = d.tint != null && d.tint.Length >= 3 ? new Color(d.tint[0], d.tint[1], d.tint[2], d.alpha) : new Color(1f, 1f, 1f, d.alpha);
                    var fr = riderFrames[i];
                    ShowAt(riderPieces[r++], fr[(int)((p.age + p.phase) * riderFps[i]) % fr.Length], p.x + d.dx * p.size, p.y + d.dy * p.size, d.w * p.size, t);
                }
            }
        for (; r < riderPieces.Length; r++) if (riderPieces[r] != null && riderPieces[r].active) riderPieces[r].Show(false);
    }

    // A spot's frame: a grouped spot is one system's lamp (every spot of the group on the same clock + its own phase in seconds), an
    // ungrouped one (Desert) keeps the old scatter of three frames a spot.
    public static int SpotFrame(DesertAliveTuning.Spot s, float clock, float fps, int index, int frames)
    {
        if (frames <= 0) return 0;
        if (!string.IsNullOrEmpty(s.group)) return Mathf.Max(0, Mathf.FloorToInt((clock + s.phase) * fps)) % frames;
        return (int)(clock * fps + index * 3) % frames;
    }

    // Does the box (x, gy, rx, ry) meet a pinned spot's keep-out?
    public bool TouchesAlive(float x, double gy, float rx, float ry)
    {
        if (planner == null || !planner.Ready || alive.spots.Length == 0) return false;
        float k = TexelUnits;
        foreach (var s in alive.spots)
        {
            if (s.r <= 0f) continue;
            float sx; double sgy;
            TexelGround(s.x, s.y, gy, out sx, out sgy);
            float rr = s.r * k;
            if (Mathf.Abs(sx - x) < rx + rr && System.Math.Abs(sgy - gy) < ry + rr) return true;
        }
        return false;
    }
}
