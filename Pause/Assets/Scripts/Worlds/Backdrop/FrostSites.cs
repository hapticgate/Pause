using UnityEngine;

// Frost's DESIGNED SITES (r1, user-approved 2026-11-28: "nice job keep it up with other worlds too"): on a layout with
// Backdrop3/v<n>/sites/layout.json (v2, v3; the WILD v1 / v4 have none since 2026-11-30, FrostTuning.IsWild: nothing human is
// dealt on them, so Load returns null there) the static props are no longer scattered at random (FrostProps.cs). Each designed site -- a
// research station with its radar and snowcat, a runway with a crashed plane, an icebreaker in its lead, a fishing camp, seals
// on a floe, a frozen-in tanker, bears, a flare strip, a crashed heli, the crashed starship -- is a DECAL painted ONCE onto a
// window of the clean installed tile (the mid tile is 448 x 896 and repeats across and down, ~4 copies in view, so a prop baked
// into the tile would show ~4 times a screen):
//   decal_<site>.png   RGBA at tile-texel scale: alpha 1 on every repainted / prop pixel plus 3 px of IDENTICAL ground, 0 elsewhere
//                      (and the clear texels hold the tile's own colour, so the bilinear edge blends into the very ground under it);
//   ov_<site>_<k>.png  8 frames side by side of prop k's ANIMATED pixels only (lamps, smoke, a radar sweep), at screen-px scale
//                      (1080 px reference phone: FrostSites.PxPerTexel screen px a tile texel);
//   layout.json        per site its anchor x0, y0 (tile texels, mod the tile), w, h, props (kind index into FrostPropsTuning,
//                      dx / dy the prop point's texel offset from the anchor, the frame's pivot px / py and size), keep-out discs,
//                      and the ground lamps (FrostGroundLights points) the decal paints over; plus the live creatures' spots.
//                      Written by the install script from the placement lead's decals.json (kept beside it) / install json.
// Drawing (FrostDirector below): one site in view at most, the next of the layout (never the previous one) dealt above the view
// once the last has scrolled off. It is PINNED so its anchor is CONGRUENT to (x0, y0) mod (448, 896) on the tile copy about to
// scroll in -- every pixel of its ring then equals the tile under it, so there is no seam -- and drawn as ground: the mid layer's
// sorting order + 1, the mid tile's own graded material and tint (FrostGround, GroundShade), the same scroll. The overlays sit
// above it, centred on each prop point, UNGRADED and UNSCALED (lamps stay bright), each on its own random phase of
// FrostPropsTuning.FrameMs[kind], advanced from scaled dt (paused = still); `draw: false` ones are skipped.
// KEEP-OUT: the drawn decal's box and its discs are claimed on the GroundPlanner (no landmark or dock is dealt onto them), no
// smoke / steam column rises through it (PlumeHitsProp / PropClear), no dock's launch margin reaches it (SiteHitsProp), and the
// live creatures (whale, orca, narwhal: the only FrostProps kinds left on these layouts) keep out of every site's box and discs
// on every copy of the tile. Nothing is allocated per frame.
public static class FrostSites
{
    public const string Folder = "sites/", Layout = "layout";
    // The mid tile's size in texels, per variant: 448 x 896 (repeated across and down), or the story redo's one two-column
    // 896 x 4096 loop (FrostTuning.IsLoop: v2 Port Halvard; the wild v1 / v4, which have no sites) -- the same texel size on screen
    // either way (PxPerTexel).
    public static float TileW(int variant) { return FrostTuning.TileTexelsW(variant); }
    public static float TileH(int variant) { return FrostTuning.TileTexelsH(variant); }
    public const int Frames = 8;
    // screen px a tile texel on the 1080 px reference phone (the tile is drawn GroundZoom of the view wide: 1.18125): the overlay
    // strips were cut at this scale, so one strip px is one screen px
    public const float ScreenPx = 1080f;
    public static float PxPerTexel => FrostTuning.GroundZoom * ScreenPx / 448f;
    // a ground lamp is hidden while the decal over it is drawn (layout.json `hide`, the install script: repainted by > 24 / 255)

    [System.Serializable] public class Prop { public int kind; public string name; public int var; public float x, y, dx, dy, px, py; public int fw, fh; public string strip; public bool draw = true; public bool mirror; }
    [System.Serializable] public class Disc { public float dx, dy, r; }
    [System.Serializable] public class Site { public string name; public int x0, y0, w, h; public Prop[] props; public Disc[] discs; public int[] hide; }
    [System.Serializable] public class Creature { public int kind; public string name; public int var; public float x, y; }
    [System.Serializable] public class LayoutFile { public float S; public Site[] sites; public Creature[] creatures; [System.NonSerialized] public int Dropped; }

    // Tests: build the next directors as if no layout had sites (the random scatter of FrostProps, kept for a layout without them).
    public static bool Off;

    public static string FolderOf(int variant) { return BackdropCatalog.TileFolder("Frost", variant) + Folder; }

    // The next-world preload has the layout's manifest: ask for the decals and overlay strips it names, so BuildSites
    // finds them held instead of loading them inside the swap (WorldArtPreload.QueueLayoutData).
    public static void QueueArt(int variant, TextAsset layout)
    {
        var f = layout != null ? JsonUtility.FromJson<LayoutFile>(layout.text) : null;
        if (f == null || f.sites == null) return;
        string folder = FolderOf(variant);
        foreach (var s in f.sites)
        {
            WorldArtPreload.Request<Texture2D>(folder + "decal_" + s.name);
            if (s.props == null) continue;
            foreach (var p in s.props)
                if (p.draw && !string.IsNullOrEmpty(p.strip)) WorldArtPreload.Request<Texture2D>(folder + p.strip);
        }
    }

    // The layout's sites (null: none installed -- the random scatter of FrostProps then runs as before).
    public static LayoutFile Load(int variant)
    {
        if (variant <= 0 || FrostTuning.IsWild(variant)) return null;     // a wild ground: no sites, nothing loaded (none is preloaded)
        var t = WorldArtPreload.Load<TextAsset>(FolderOf(variant) + Layout);
        if (t == null) return null;
        var f = JsonUtility.FromJson<LayoutFile>(t.text);
        Resources.UnloadAsset(t);
        if (f == null || f.sites == null || f.sites.Length == 0) return null;
        foreach (var s in f.sites)
        {
            if (s.props == null) s.props = new Prop[0];
            if (s.discs == null) s.discs = new Disc[0];
            if (s.hide == null) s.hide = new int[0];
        }
        if (f.creatures == null) f.creatures = new Creature[0];
        // an authored creature spot that falls in a site's box or disc (v1 / v2: a narwhal in the seals' box) is
        // dropped -- the creatures swim on open water only (the same keep-out the live ones are dealt round)
        var open = new System.Collections.Generic.List<Creature>(f.creatures.Length);
        foreach (var c in f.creatures)
        {
            bool inside = false;
            foreach (var s in f.sites) inside |= Inside(s, c.x, c.y, 0f, TileW(variant), TileH(variant));
            if (!inside) open.Add(c);
        }
        f.Dropped = f.creatures.Length - open.Count;
        f.creatures = open.ToArray();
        return f;
    }

    // The live creatures that still swim on a sites layout (FrostProps): the whales, orcas and narwhals.
    public static bool IsCreature(int kind) { return kind == FrostPropsTuning.Whale || kind == FrostPropsTuning.Orca || kind == FrostPropsTuning.Narwhal; }

    static float Wrap(float d, float n) { d %= n; return d < 0f ? d + n : d; }

    // Is tile texel (tx, ty) within r texels of site s's decal box or one of its discs (the tile wraps both ways)?
    public static bool Inside(Site s, float tx, float ty, float r, float TileW, float TileH)
    {
        float dx = Wrap(tx - s.x0, TileW), dy = Wrap(ty - s.y0, TileH);
        if ((dx <= s.w + r || dx >= TileW - r) && (dy <= s.h + r || dy >= TileH - r)) return true;
        for (int i = 0; i < s.discs.Length; i++)
        {
            var d = s.discs[i];
            float ex = Wrap(dx - d.dx + TileW * .5f, TileW) - TileW * .5f, ey = Wrap(dy - d.dy + TileH * .5f, TileH) - TileH * .5f;
            if (ex * ex + ey * ey < (d.r + r) * (d.r + r)) return true;
        }
        return false;
    }

    // The frame a looping overlay of `kind` shows at time t (s): FrostPropsTuning.FrameMs[kind] (a one-shot keeps its wait frame).
    public static int FrameAt(int kind, float t)
    {
        var ms = FrostPropsTuning.FrameMs[kind];
        int cycle = 0;
        for (int f = 0; f < ms.Length; f++) cycle += ms[f];
        if (cycle <= 0) return 0;
        float c = (t * 1000f) % cycle;
        if (c < 0f) c += cycle;
        for (int f = 0; f < ms.Length; f++)
        {
            if (c < ms[f]) return f;
            c -= ms[f];
        }
        return 0;
    }

    public static int Cycle(int kind) { int n = 0; foreach (int m in FrostPropsTuning.FrameMs[kind]) n += m; return n; }
}

public partial class FrostDirector
{
    FrostSites.Site[] siteDefs;                // the layout's designed sites (null: the random scatter)
    Texture2D[] decalTex;
    Sprite[] decalArt;                          // per site
    Texture2D[][] ovTex;                        // per site, per prop
    Sprite[][][] ovArt;                         // per site, per prop: its 8 frames (null: not drawn)
    BackdropPool decalPool, ovPool;
    BackdropPiece[] ovPiece;                    // per overlay slot
    int[] ovProp;                               // per overlay slot: the prop index of the shown site (-1 off)
    float[] ovPhase;                            // per overlay slot: its random phase (s)
    int[] decalFeet;                            // planner claims of the drawn site: its box, then its discs (-1 none)
    bool[] hideLight;                           // per FrostGroundLights point: painted over by the drawn decal
    int shownSite = -1, lastSite = -1;
    float decalHalfW, decalHalfH;              // the drawn decal's half-size (world units)
    float decalTravel, decalGap;

    public bool HasSites => siteDefs != null && siteDefs.Length > 0;
    public FrostSites.Site[] SiteDefs => siteDefs;
    public int ShownSite => shownSite;
    public BackdropPiece Decal => decalPool != null && shownSite >= 0 ? decalPool.items[0] : null;
    public BackdropPool DecalPool => decalPool;
    public BackdropPool Overlays => ovPool;
    public int OverlayProp(int slot) { return ovProp != null && slot >= 0 && slot < ovProp.Length ? ovProp[slot] : -1; }
    public Sprite[] OverlayFrames(int site, int prop) { return ovArt != null ? ovArt[site][prop] : null; }
    public Sprite DecalSprite(int site) { return decalArt != null ? decalArt[site] : null; }
    public int SitesDealt { get; private set; }
    // one tile texel in world units
    public float Texel => planner != null && planner.Tile != null ? planner.Tile.TileWidth / FrostSites.TileW(set.Variant) : 0f;
    // one overlay strip px in world units (a screen px of the 1080 px reference phone)
    public float OverlayPx => Texel / FrostSites.PxPerTexel;

    void BuildSites()
    {
        var file = FrostSites.Off ? null : FrostSites.Load(set.Variant);
        siteDefs = file != null ? file.sites : null;
        if (!HasSites) return;
        if (planner != null) planner.KeepOut = DockPad;
        string folder = FrostSites.FolderOf(set.Variant);
        int n = siteDefs.Length, most = 0, discs = 0;
        decalTex = new Texture2D[n];
        decalArt = new Sprite[n];
        ovTex = new Texture2D[n][];
        ovArt = new Sprite[n][][];
        for (int s = 0; s < n; s++)
        {
            var def = siteDefs[s];
            most = Mathf.Max(most, def.props.Length);
            discs = Mathf.Max(discs, def.discs.Length);
            var tex = WorldArtPreload.Load<Texture2D>(folder + "decal_" + def.name);
            decalTex[s] = tex;
            if (tex != null)
            {
                // one sprite unit a texel, pivot at the centre: drawn at the tile's texel size (SetSprite)
                decalArt[s] = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(.5f, .5f), 1f, 0, SpriteMeshType.FullRect);
                decalArt[s].name = "decal_" + def.name;
            }
            ovTex[s] = new Texture2D[def.props.Length];
            ovArt[s] = new Sprite[def.props.Length][];
            for (int k = 0; k < def.props.Length; k++)
            {
                var p = def.props[k];
                if (!p.draw || string.IsNullOrEmpty(p.strip)) continue;
                var ot = WorldArtPreload.Load<Texture2D>(folder + p.strip);
                ovTex[s][k] = ot;
                if (ot == null) continue;
                float fw = ot.width / (float)FrostSites.Frames;
                var fr = new Sprite[FrostSites.Frames];
                var pivot = new Vector2(p.px / fw, 1f - p.py / ot.height);
                for (int f = 0; f < fr.Length; f++)
                {
                    fr[f] = Sprite.Create(ot, new Rect(f * fw, 0f, fw, ot.height), pivot, 1f, 0, SpriteMeshType.FullRect);
                    fr[f].name = p.strip + "_" + f;
                }
                ovArt[s][k] = fr;
            }
        }
        // the decal on the mid layer's sorting + 1 (it is ground), the overlays above it
        decalPool = Pool("mid", 1, false, 1);
        ovPool = Pool("mid", Mathf.Max(1, most), false, 2);
        var midMat = planner.Tile != null ? planner.Tile.GradeMaterial : null;
        foreach (var p in decalPool.items) if (midMat != null) p.sr.sharedMaterial = midMat;
        ovPiece = ovPool.items.ToArray();
        ovProp = new int[ovPiece.Length];
        ovPhase = new float[ovPiece.Length];
        for (int i = 0; i < ovProp.Length; i++) ovProp[i] = -1;
        decalFeet = new int[1 + discs];
        for (int i = 0; i < decalFeet.Length; i++) decalFeet[i] = -1;
        hideLight = new bool[groundLights != null ? groundLights.PointCount : 0];
        decalGap = PRand(FrostPropsTuning.GapMin, FrostPropsTuning.GapMax);
    }

    void TeardownSites()
    {
        if (decalArt != null) foreach (var s in decalArt) if (s != null) BackdropAtlas.Kill(s);
        if (ovArt != null) foreach (var site in ovArt) foreach (var fr in site) if (fr != null) foreach (var s in fr) BackdropAtlas.Kill(s);
        if (decalTex != null) foreach (var t in decalTex) if (t != null) Resources.UnloadAsset(t);
        if (ovTex != null) foreach (var site in ovTex) foreach (var t in site) if (t != null) Resources.UnloadAsset(t);
        decalArt = null; ovArt = null; decalTex = null; ovTex = null;
    }

    // The drawn decal's box (centre x, gy; half-sizes), false when none is drawn.
    public bool DecalBox(out float x, out double gy, out float hx, out float hy)
    {
        var p = Decal;
        x = p != null ? p.x : 0f; gy = p != null ? p.gy : 0.0; hx = decalHalfW; hy = decalHalfH;
        return p != null && p.active;
    }

    // Disc j of the drawn site in ground space (false past the last / none drawn).
    public bool DecalDisc(int j, out float x, out double gy, out float r)
    {
        x = 0f; gy = 0.0; r = 0f;
        float cx, hx, hy; double cy;
        if (!DecalBox(out cx, out cy, out hx, out hy)) return false;
        var def = siteDefs[shownSite];
        if (j < 0 || j >= def.discs.Length) return false;
        float t = Texel;
        x = cx - hx + def.discs[j].dx * t;
        gy = cy + hy - def.discs[j].dy * t;
        r = def.discs[j].r * t;
        return true;
    }

    // The planner's keep-out while a dock is searched for (FrostBackdrop.SpawnSite sets the pads, its SiteKeepOut margin
    // past the dock's own footprint): a spot whose margin would touch the drawn decal is never offered.
    float decalPadX, decalPadY;
    bool DockPad(float x, double gy, float rx, float ry) { return decalPadX > 0f && DecalHit(x, gy, rx + decalPadX, ry + decalPadY); }

    // Does a box (centre, half-sizes) touch the drawn decal's box or one of its discs?
    bool DecalHit(float x, double gy, float hx, float hy)
    {
        float cx, bx, by; double cy;
        if (!DecalBox(out cx, out cy, out bx, out by)) return false;
        if (Hit(x, gy, hx, hy, cx, cy, bx, by)) return true;
        float dx, r; double dy;
        for (int j = 0; DecalDisc(j, out dx, out dy, out r); j++)
            if (Hit(x, gy, hx, hy, dx, dy, r, r)) return true;
        return false;
    }

    // Is a ground point (radius r, world units) inside any site's box or disc on ANY copy of the tile (the live creatures' rule)?
    public bool InSiteKeepout(float x, double gy, float r)
    {
        if (!HasSites || planner == null || !planner.Ready) return false;
        var uv = planner.UV(x, gy);
        float TW = FrostSites.TileW(set.Variant), TH = FrostSites.TileH(set.Variant);
        float tx = uv.x * TW, ty = (1f - uv.y) * TH, rt = r / Mathf.Max(1e-4f, Texel);
        for (int s = 0; s < siteDefs.Length; s++) if (FrostSites.Inside(siteDefs[s], tx, ty, rt, TW, TH)) return true;
        return DecalHit(x, gy, r, r);
    }

    // The ground coordinate of site s's decal centre on tile copy (row, column): congruent to its anchor (x0, y0) mod the tile.
    void DecalAt(int s, long row, int col, out float x, out double gy)
    {
        var def = siteDefs[s];
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        x = ((def.x0 + def.w * .5f) / FrostSites.TileW(set.Variant) - .5f + col) * tw;
        gy = (1.0 - (def.y0 + def.h * .5) / FrostSites.TileH(set.Variant) + row) * th - set.HalfHeight;
    }

    // Site s on the tile copy whose decal centre is nearest `want` (row) at or above `lo` (its bottom edge) when `above`, in the
    // column that shows it whole (the nearest the middle when none does), where its box is free and no plume / dock reaches it.
    bool PlaceDecal(int s, double want, bool above, double lo)
    {
        if (decalArt[s] == null) return false;
        var def = siteDefs[s];
        float t = Texel, hw = def.w * t * .5f, hh = def.h * t * .5f;
        float th = planner.Tile.TileHeight, tw = planner.Tile.TileWidth;
        float x0; double g0;
        DecalAt(s, 0, 0, out x0, out g0);
        long r0 = above ? (long)System.Math.Ceiling((lo + hh - g0) / th) : (long)System.Math.Round((want - g0) / th);
        int cMax = Mathf.CeilToInt(HalfW / tw) + 1, nc = 2 * cMax + 1;
        for (int k = 0; k < 3; k++)
        {
            long row = above ? r0 + k : r0 + (k == 0 ? 0 : k == 1 ? -1 : 1);
            // the columns that show it whole, from a random start (else the one nearest the middle)
            int start = propRng.Next(nc), bestCol = 0;
            float bestX = float.MaxValue, x;
            double gy;
            bool any = false;
            for (int j = 0; j < nc; j++)
            {
                int col = (start + j) % nc - cMax;
                DecalAt(s, row, col, out x, out gy);
                if (Mathf.Abs(x) < Mathf.Abs(bestX)) { bestX = x; bestCol = col; }
                if (Mathf.Abs(x) > HalfW - hw) continue;
                any = true;
                if (DecalClear(x, gy, hw, hh)) { ShowDecal(s, x, gy, hw, hh); if (shownSite >= 0) return true; }
            }
            if (any) continue;
            DecalAt(s, row, bestCol, out x, out gy);
            if (DecalClear(x, gy, hw, hh)) { ShowDecal(s, x, gy, hw, hh); if (shownSite >= 0) return true; }
        }
        return false;
    }

    // Room for a decal box: free on the planner, no plume column or dock margin in it, no live creature on it.
    bool DecalClear(float x, double gy, float hw, float hh)
    {
        return planner.Free(x, gy, hw, hh) && PropClear(x, gy, hw, hh) && !PropOverlap(x, gy, hw, hh);
    }

    // Does a box touch a live creature's claimed box?
    bool PropOverlap(float x, double gy, float hx, float hy)
    {
        if (props == null) return false;
        foreach (var p in props.items)
        {
            if (!p.active) continue;
            float h = FrostPropsTuning.ClaimHalf(p.size);
            if (Hit(x, gy, hx, hy, p.x, p.gy, h, h * .8f)) return true;
        }
        return false;
    }

    void ShowDecal(int s, float x, double gy, float hw, float hh)
    {
        HideDecal();
        var def = siteDefs[s];
        var p = decalPool.Spawn();
        if (p == null) return;
        SetSprite(p, decalArt[s], def.w * Texel);
        p.x = x; p.gy = gy; p.y = planner.Y(gy);
        p.rate = set.Spec.Rate("mid");
        p.color = set.Spec.Find("mid").tint;
        p.dockTint = Color.white;
        p.kind = s;
        Place(p);
        PaintDecal(p);
        decalHalfW = hw; decalHalfH = hh;
        shownSite = s;
        lastSite = s;
        // keep-out: the box and every disc claimed on the planner (landmarks and docks are dealt round them)
        for (int i = 0; i < decalFeet.Length; i++) decalFeet[i] = -1;
        decalFeet[0] = planner.Claim(x, gy, hw, hh);
        float dx, r; double dy;
        for (int j = 0; j + 1 < decalFeet.Length && DecalDisc(j, out dx, out dy, out r); j++) decalFeet[j + 1] = planner.Claim(dx, dy, r, r);
        // the overlays: centred on each prop point (anchor + its texel offset), unscaled (one strip px a reference screen px)
        float t = Texel, k = OverlayPx;
        int used = 0;
        for (int j = 0; j < def.props.Length && used < ovPiece.Length; j++)
        {
            var fr = ovArt[s][j];
            if (fr == null) continue;
            var o = ovPiece[used];
            ovProp[used] = j;
            ovPhase[used] = PRand(0f, FrostSites.Cycle(def.props[j].kind) / 1000f);
            o.Show(true);
            o.age = 0f;
            o.sr.sprite = fr[0];
            o.root.localScale = new Vector3(k, k, 1f);
            o.body.localScale = Vector3.one;
            o.x = x - hw + def.props[j].dx * t;
            o.gy = gy + hh - def.props[j].dy * t;
            o.size = def.props[j].fw * k;
            o.rate = p.rate;
            used++;
        }
        for (int i = used; i < ovPiece.Length; i++) { ovProp[i] = -1; if (ovPiece[i].active) ovPiece[i].Show(false); }
        for (int i = 0; i < hideLight.Length; i++) hideLight[i] = false;
        foreach (int i in def.hide) if (i >= 0 && i < hideLight.Length) hideLight[i] = true;
        if (groundLights != null) groundLights.Mask(hideLight, x, hw, gy, hh);
        SitesDealt++;
        StepDecal(0f);
    }

    void PaintDecal(BackdropPiece p)
    {
        Color c = p.color;
        c.a *= set.Alpha;
        p.sr.color = c;
    }

    void HideDecal()
    {
        if (decalPool == null) return;
        foreach (var p in decalPool.items) if (p.active) Despawn(p);
        if (decalFeet != null)
            for (int i = 0; i < decalFeet.Length; i++)
            {
                if (decalFeet[i] >= 0) planner.Release(decalFeet[i]);
                decalFeet[i] = -1;
            }
        if (ovPiece != null)
            for (int i = 0; i < ovPiece.Length; i++) { ovProp[i] = -1; if (ovPiece[i].active) ovPiece[i].Show(false); }
        if (groundLights != null) groundLights.Mask(null, 0f, 0f, 0.0, 0f);
        shownSite = -1;
    }

    // A site of the layout other than the last one (random among them), -1 none.
    int NextSite(int not)
    {
        int n = 0;
        for (int s = 0; s < siteDefs.Length; s++) if (s != lastSite && s != not && decalArt[s] != null) n++;
        if (n == 0) return siteDefs.Length == 1 && decalArt[0] != null && not != 0 ? 0 : -1;
        int r = propRng.Next(n);
        for (int s = 0; s < siteDefs.Length; s++)
        {
            if (s == lastSite || s == not || decalArt[s] == null) continue;
            if (r-- == 0) return s;
        }
        return -1;
    }

    // The opening view: one site already standing in the upper middle of the view (the landmarks are dealt around it).
    void OpeningDecal()
    {
        if (!HasSites || !planner.Ready) return;
        double t = planner.Travel;
        int not = -1;
        for (int k = 0; k < siteDefs.Length; k++)
        {
            int s = NextSite(not);
            if (s < 0) return;
            // (a short, wide view -- a desktop window -- has a tile copy taller than the view: the copy nearest may hold
            // the site wholly below it, and ShowDecal's first step has already taken it down again)
            if (PlaceDecal(s, t + HalfH * .2f, false, 0.0) && Decal != null && Mathf.Abs(Decal.y) < HalfH * .7f) { decalTravel = 0f; return; }
            if (shownSite >= 0) HideDecal();
            not = s;
        }
    }

    // The next site entering at the top: above the band the landmarks are being dealt in, so they and the docks are dealt round
    // its keep-out afterwards; only once the last one has scrolled off (one in view at most).
    void DealDecal(float scrolled)
    {
        decalTravel += scrolled;
        if (shownSite >= 0 || decalTravel < decalGap || !planner.Ready) return;
        double lo = planner.Travel + HalfH + FrostTuning.SpawnAbove + FrostTuning.SpawnBand + .05;
        int not = -1;
        for (int k = 0; k < 3; k++)
        {
            int s = NextSite(not);
            if (s < 0) break;
            if (PlaceDecal(s, 0.0, true, lo)) { decalTravel = 0f; decalGap = PRand(FrostPropsTuning.GapMin, FrostPropsTuning.GapMax); return; }
            not = s;
        }
        decalGap = decalTravel + FrostTuning.SpawnRetry;
    }

    // Tests / previews: site s drawn on the tile copy whose decal centre is nearest screen y. Where the ground there is taken (the
    // view is full of landmarks), the pieces on its box and discs are cleared first, in the column nearest the middle.
    public bool ShowSiteAt(int s, float y)
    {
        if (!HasSites || s < 0 || s >= siteDefs.Length || decalArt[s] == null || !planner.Ready) return false;
        HideDecal();
        double want = planner.GroundY(y);
        // (always the copy nearest y, in the column nearest the middle: a test / preview wants the site where it asked)
        var def = siteDefs[s];
        float t = Texel, hw = def.w * t * .5f, hh = def.h * t * .5f, x0;
        double g0;
        DecalAt(s, 0, 0, out x0, out g0);
        long row = (long)System.Math.Round((want - g0) / planner.Tile.TileHeight);
        int col = Mathf.RoundToInt(-x0 / planner.Tile.TileWidth);
        float x; double gy;
        DecalAt(s, row, col, out x, out gy);
        // A story loop (FrostTuning.IsLoop: one tile ~2 screens long) has its nearest copy of the site up to a screen away from y, where
        // StepDecal drops it at once as "wholly below the view" (the 448 px tiles always have a copy within half a screen). The ground is
        // brought to the site instead: the tile's own scroll is moved so that copy lies at y, as the caller asked.
        if (FrostTuning.IsLoop(set.Variant) && planner.Tile != null && System.Math.Abs(gy - want) > 1e-4)
            planner.Tile.travel += gy - want;
        foreach (var pool in new[] { ground, sites, props })
            if (pool != null)
                foreach (var p in pool.items)
                {
                    if (!p.active) continue;
                    float q = p.size * .5f;
                    if (Mathf.Abs(p.x - x) < hw + q && System.Math.Abs(p.gy - gy) < hh + q)
                    {
                        planner.Release(p.footprint);
                        p.footprint = -1;
                        Despawn(p);
                    }
                }
        ShowDecal(s, x, gy, hw, hh);
        return shownSite >= 0;
    }

    // Tests / previews: the drawn site gone, its ground released.
    public void ClearSites() { HideDecal(); decalTravel = 0f; }

    void StepDecal(float dt)
    {
        if (shownSite < 0) return;
        var p = decalPool.items[0];
        if (!p.active) { HideDecal(); return; }
        p.age += dt;
        p.y = planner.Y(p.gy);
        Place(p);
        PaintDecal(p);
        var def = siteDefs[shownSite];
        float a = set.Alpha;
        for (int i = 0; i < ovPiece.Length; i++)
        {
            int j = ovProp[i];
            if (j < 0) continue;
            var o = ovPiece[i];
            o.age += dt;
            o.y = planner.Y(o.gy);
            Place(o);
            var want = ovArt[shownSite][j][FrostSites.FrameAt(def.props[j].kind, o.age + ovPhase[i])];
            if (o.sr.sprite != want) o.sr.sprite = want;
            o.sr.color = new Color(1f, 1f, 1f, a);
        }
        if (p.y + decalHalfH < -HalfH - .05f) HideDecal();     // wholly below the view: the next may come
    }
}
