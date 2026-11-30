using UnityEngine;

// Verdant's PROPS (r1, user-approved 2026-11-28, "round 3 ... blending approved"): the static props -- ridge, karst, waterfall, starship wreck, outposts,
// terraces, flowers, stilt villages, rope bridges, crashed plane -- are PAINTED INTO each layout's ground tile (Backdrop3/v<n>/mid.png, 896 x 4096: the
// placement lead baked the approved art into the ground with the ground's own light, shadow and edge; there is no prop sprite to place, no random scatter).
// What stays live is only the ANIMATED pixels (a wreck's fires and sparks, a stilt village's lamps, a crashed plane's beacon): Backdrop3/v<n>/ov_<i>.png,
// 8 frames side by side at screen-px scale, listed in overlays.json (i, kind, tile texel x / y of the site point, px / py the site point's offset in the
// frame, w / h one frame), drawn unscaled and ungraded (lamps stay bright), PINNED to the ground (no parallax, no bob) and repeated every tile height
// and across the tile's columns. Keep-outs: keepout.json, discs {x, y, r} in tile texels (r = 1.25 x half the prop's drawn size): no wildfire, burn
// piece or launch site is placed inside one (VerdantDirector.InKeepout, consulted by Put), and nothing else moves over a prop. The glade's herd
// (the beasts site) is live: VerdantBeasts.cs walks it inside its glade, within the beasts disc.
// v3 "The Swallowed City" (the story loop, 2026-11-29: Art/Worlds/Verdant/backdrop_story_v3~): the whole ground is ONE painted place -- downtown, the
// expressway and its jam, the ring road and its interchanges, the river, the suburbs -- so its keep-outs are a cover of everything painted (85 discs:
// all but the unbroken jungle and the two open meadows, the school field and the mall's car park; measured with the tile's wrap in BOTH axes, as Dist
// does: build_data.cover), and its overlays are the emergency beacon of the last lifter, down on the fairground field, and the ALIVE pass
// (2026-11-30, Art/Worlds/Verdant/backdrop_story_v3~/alive.py): the river's current, sun glints, egrets, flocks, fish rising and the afternoon's steam.
// v2 "Hullhaven, the Landing Delta" (the story loop, 2026-11-30: Art/Worlds/Verdant/backdrop_story_v2~): the swamp delta -- one river round Hullhaven
// Island, the colony ship's wreck and its stilt town, the karst, the paddies, the breached dyke and its drowned polders, the Lily Mere, big reed
// marshes -- is ONE painted place: its keep-outs cover all of it but the low peat backswamp forest (and one clearing in the island's levee forest),
// plus the commons' 'beasts' disc (the herd's glade). Its overlays are the survey mast's beacon on the karst and the town's ALIVE pass (2026-11-30,
// src~/story_sketch/alive.py, every site on a painted thing inside its disc): cook smoke over the Furrow's houses and the hull, the fishing camp's
// smoker and its ember, two fishers paddling, sun glints on the East Arm, the pump's outfall and the breach still running, a low haze breathing
// over the Lily Mere; and three live flocks of egrets (VerdantBirds.cs) flying between the marshes, the polders and the mere's shallows.
// v1 "The Highland Edge" (the story loop, 2026-11-30: Art/Worlds/Verdant/backdrop_story_v1~): the autumn highlands -- the Edge (a tall cliff the
// whole loop), the West Ridge and the Crown, the Upper River from the Tarn over the Great Fall, the Lower River, the Old Ones' weir, aqueduct,
// terraces, stair and shrine -- is ONE painted place: its keep-outs cover all of it but the plateau's and the valley's unbroken forest, plus the
// terraces' 'beasts' disc. Its overlays are the colony stream gauge's beacon on the Great Fall's lip and the alive pass (alive.py verdant1): the
// Great Fall's water and spray, the channel's spill into the Lower River, leaves drifting onto the river, glints on the Tarn; its egrets are live.
public static class VerdantBaked
{
    public const string Overlays = "overlays", Keepouts = "keepout";
    public const float TileW = 896f, TileH = 4096f, ScreenPx = 1080f;
    public const int Frames = 8, FrameMs = 125;
    [System.Serializable] public class Overlay { public int i; public string kind; public float x, y, px, py; public int w, h; }
    [System.Serializable] public class Disc { public string kind; public float x, y, r; }
    [System.Serializable] class OverlayFile { public Overlay[] overlays; }
    [System.Serializable] class DiscFile { public Disc[] keepouts; }

    public static Overlay[] LoadOverlays(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + Overlays);
        var f = t != null ? JsonUtility.FromJson<OverlayFile>(t.text) : null;
        return f != null && f.overlays != null ? f.overlays : new Overlay[0];
    }

    // The next-world preload has the overlay list: ask for the strips it names (WorldArtPreload.QueueLayoutData).
    public static void QueueArt(string folder, TextAsset overlays)
    {
        var f = overlays != null ? JsonUtility.FromJson<OverlayFile>(overlays.text) : null;
        if (f == null || f.overlays == null) return;
        foreach (var o in f.overlays) WorldArtPreload.Request<Texture2D>(folder + "ov_" + o.i);
    }

    public static Disc[] LoadDiscs(string folder)
    {
        var t = WorldArtPreload.Load<TextAsset>(folder + Keepouts);
        var f = t != null ? JsonUtility.FromJson<DiscFile>(t.text) : null;
        return f != null && f.keepouts != null ? f.keepouts : new Disc[0];
    }

    // distance between two tile texels with the tile's wrap in both axes
    public static float Dist(float x0, float y0, float x1, float y1)
    {
        float dx = Mathf.Abs(x0 - x1), dy = Mathf.Abs(y0 - y1);
        dx = Mathf.Min(dx, TileW - dx); dy = Mathf.Min(dy, TileH - dy);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }
}

public partial class VerdantDirector
{
    BackdropPool overlayPool;
    VerdantBaked.Overlay[] overlayDefs = new VerdantBaked.Overlay[0];
    VerdantBaked.Disc[] discs = new VerdantBaked.Disc[0];
    Sprite[][] overlayFrames = new Sprite[0][];
    Texture2D[] overlayTex = new Texture2D[0];
    BackdropPiece[] overlayPieces = new BackdropPiece[0];     // [overlay * 6 + column * 2 + slot]
    int overlayFrame = -1;

    public BackdropPool Overlays => overlayPool;
    public int OverlayCount => overlayDefs.Length;
    public int KeepoutCount => discs.Length;
    public VerdantBaked.Disc[] KeepoutDiscs => discs;

    // The keep-out discs (a ground point's tile texel, wrapped) a piece of world radius `r` at (x, gy) would touch.
    public bool InKeepout(float x, double gy, float r)
    {
        if (discs.Length == 0 || planner == null || planner.Tile == null) return false;
        var uv = planner.UV(x, gy);
        float tx = uv.x * VerdantBaked.TileW, ty = (1f - uv.y) * VerdantBaked.TileH;
        float rt = r * VerdantBaked.TileW / Mathf.Max(.01f, planner.Tile.TileWidth);
        for (int i = 0; i < discs.Length; i++)
            if (VerdantBaked.Dist(tx, ty, discs[i].x, discs[i].y) < discs[i].r + rt) return true;
        return false;
    }

    // A disc's centre as a ground point of the copy nearest the view: x, gy (tests, previews).
    public void DiscCentre(int i, out float x, out double gy)
    {
        var d = discs[i];
        float h = planner.Tile.TileHeight;
        x = (d.x / VerdantBaked.TileW - .5f) * planner.Tile.TileWidth;
        double v = 1.0 - d.y / VerdantBaked.TileH;
        double g0 = v * h - set.HalfHeight;
        gy = g0 + System.Math.Round((planner.Travel - g0) / h) * h;
    }

    void BuildProps()
    {
        string folder = BackdropCatalog.TileFolder("Verdant", set.Variant);
        discs = VerdantBaked.LoadDiscs(folder);
        // the planner looks for room outside the discs too (as TideBaked / EmberBaked / StormBaked do), so a wildfire or launch site is searched for
        // on the free ground and not only refused by Put after the search picked a spot inside one: on the story loop (v3), where the discs cover
        // all but the jungle and the two open meadows, a search blind to them nearly always picked the city and no launch site ever came
        // (EliteTest: "Verdant: its backdrop reports elite landing sites"). The same radius Put refuses with.
        planner.KeepOut = (x, gy, rx, ry) => InKeepout(x, gy, Mathf.Max(rx, ry) * 1.2f);
        overlayDefs = VerdantBaked.LoadOverlays(folder);
        BuildBeasts(folder);      // the glade's live herd (VerdantBeasts.cs)
        BuildBirds(folder);       // the layout's live birds (VerdantBirds.cs)
        int n = overlayDefs.Length;
        overlayFrames = new Sprite[n][];
        overlayTex = new Texture2D[n];
        overlayPieces = new BackdropPiece[n * 6];
        if (n == 0) return;
        overlayPool = Pool("ground", n * 6, false, -3);
        for (int o = 0; o < n; o++)
        {
            var def = overlayDefs[o];
            var tex = WorldArtPreload.Load<Texture2D>(folder + "ov_" + def.i);
            overlayTex[o] = tex;
            overlayFrames[o] = new Sprite[0];
            if (tex == null) continue;
            var fr = new Sprite[VerdantBaked.Frames];
            float fw = tex.width / (float)VerdantBaked.Frames;
            // the import's 4096 px cap shrinks the 4480 px starship strip: the manifest's pivot and drawn size are in the
            // strip's own pixels (def.w a frame), so scale both back (1 for every strip that imports at full size)
            float ovScale = def.w > 0f ? fw / def.w : 1f;
            var pivot = new Vector2(def.px * ovScale / fw, 1f - def.py * ovScale / tex.height);
            for (int f = 0; f < fr.Length; f++)
            {
                fr[f] = Sprite.Create(tex, new Rect(f * fw, 0f, fw, tex.height), pivot, 100f * ovScale, 0, SpriteMeshType.FullRect);
                fr[f].name = "ov_" + def.i + "_" + f;
            }
            overlayFrames[o] = fr;
        }
        InitOverlayCopies(overlayPool, overlayPieces, overlayFrames, "ground");
    }

    void DestroyProps()
    {
        foreach (var fr in overlayFrames) if (fr != null) foreach (var s in fr) BackdropAtlas.Kill(s);
        foreach (var t in overlayTex) if (t != null) Resources.UnloadAsset(t);
        overlayFrames = new Sprite[0][]; overlayTex = new Texture2D[0];
        DestroyBeasts();
        DestroyBirds();
    }

    // Each frame: the overlays ride the ground (their ground coordinate is constant), repeated every tile height and in the tile's columns.
    void StepProps(float dt, float scrolled)
    {
        StepBeasts(dt);
        StepBirds(dt);
        if (overlayDefs.Length == 0 || planner == null || !planner.Ready) return;
        float tw = planner.Tile.TileWidth, th = planner.Tile.TileHeight;
        int frame = (int)(clock * 1000f / VerdantBaked.FrameMs) % VerdantBaked.Frames;
        double travel = planner.Travel;
        float k = 2f * HalfW * 1.02f / VerdantBaked.ScreenPx * 100f;      // the sprites are 100 ppu: one screen px (2 HalfW x 1.02 / 1080 u) is k x their px
        for (int o = 0; o < overlayDefs.Length; o++)
        {
            var def = overlayDefs[o];
            var fr = overlayFrames[o];
            if (fr.Length == 0) continue;
            float x0 = (def.x / VerdantBaked.TileW - .5f) * tw;
            double g0 = (1.0 - def.y / VerdantBaked.TileH) * th - set.HalfHeight;
            float reach = def.h * k * .01f;
            PlaceOverlayCopies(overlayPieces, o, tw, th, travel, x0, g0, reach, def.w * k * .01f, k, fr, frame, true);
        }
    }
}
