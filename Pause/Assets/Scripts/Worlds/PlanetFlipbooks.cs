using System.Collections.Generic;
using UnityEngine;

// Where a flipbook's frames sit in its sheet: row-major from the top-left, frame 1 top-left. The layout is
// DERIVED from the texture's size, so a re-rendered sheet at another resolution (or another packing of the same
// frames: a strip, a grid, a square atlas with unused cells) is a drop-in with no code change.
public static class FlipbookGrid
{
    public struct Layout
    {
        public int cols, rows, frames;
        public float frameW, frameH;
        public bool Valid { get { return cols > 0 && rows > 0 && frameW > 0f; } }
    }

    // `aspect`: a frame's height over its width (1 for a square frame, 1024 / 576 for the warp's portrait strip).
    // The smallest column count whose cells have that aspect and hold `frames` cells.
    public static Layout Find(int texW, int texH, int frames, float aspect = 1f)
    {
        for (int cols = 1; cols <= frames; cols++)
        {
            if (texW % cols != 0) continue;
            float fw = texW / (float)cols, fh = fw * aspect;
            float rows = texH / fh;
            int r = Mathf.RoundToInt(rows);
            if (r < 1 || Mathf.Abs(rows - r) > .02f || cols * r < frames) continue;
            return new Layout { cols = cols, rows = r, frames = frames, frameW = fw, frameH = texH / (float)r };
        }
        return new Layout();
    }

    // One whole-rect sprite per frame (FullRect: never a tight mesh), `ppuOfWidth` pixels per unit = the frame's
    // width, so a sprite is ONE world unit wide and a renderer's scale is its width in units.
    public static Sprite[] Cut(Texture2D tex, Layout l, string name)
    {
        var list = new Sprite[l.frames];
        for (int i = 0; i < l.frames; i++)
        {
            int col = i % l.cols, row = i / l.cols;
            var rect = new Rect(col * l.frameW, tex.height - (row + 1) * l.frameH, l.frameW, l.frameH);
            var s = Sprite.Create(tex, rect, new Vector2(.5f, .5f), l.frameW, 0, SpriteMeshType.FullRect);
            s.name = name + "_" + i.ToString("00");
            list[i] = s;
        }
        return list;
    }
}

// EVERY WORLD PLANET'S ONE SOURCE OF TRUTH: its art and its rotation. Per world, the rotation sheet
// (Worlds/Dock/<world>_rot_bare: 16 views of one full turn in a 4x4 atlas, frame 1 top-left, row-major) is the ONLY
// art a world's planet is drawn with, and PlanetSpin is the ONLY way it turns. Every place that shows a world's
// planet goes through here: the Space Dock's destination (DockBody), the Space sky's next-world planet after a boss
// (SpaceDirector), the lift-off flight's planet ahead (LegPlanet), the planetfall's approach and descent and the
// lift-off's planet left below (PlanetfallArt: Planetfall, Liftoff). The old static orbital planets (<world>_planet,
// with their halo and ring city) were deleted 2026-12-13: entering and leaving a world showed two different planets.
// (LegPlanet's far end draws <world>_rot_far: these very frames area-averaged to 256 px with mips, the same art.)
//
// The FINAL art is 4096x4096 (1024 px frames); the loader reads the frame size from the texture, so a re-render at
// another size needs nothing else.
//
// MEMORY. A sheet is a 4096 ASTC texture (7.5 MB at 6x6 on phones, 16 MB DXT5 on the Mac), so at most MaxLoaded (2)
// are ever resident: the one on show and the one warping in. Users Acquire / Request a world and Release it; the
// last release cuts the sprites loose and unloads the texture. Nothing here allocates per frame.
public static class PlanetFlipbooks
{
    public const int FrameCount = 16, MaxLoaded = 2;
    public const string Folder = "Worlds/Dock/";
    // The drawn disc's share of a frame's width (the art leaves a clear border; measured on the first drop: .92 at
    // 512 px, .91 at 1024 px).
    public const float DiscShare = .91f;
    // Seconds for one whole turn: calm but clearly turning (PlanetSpin reprojects the views: a continuous turn).
    public static float TurnSeconds = 20f;

    // File stem by WorldManager index (0 = Space has no planet).
    static readonly string[] Names = { null, "frost", "verdant", "ember", "tide", "storm", "desert", "spire" };

    // The worlds that have a planet and can be seen (WorldManager indexes; Spire's planet is shown only once its world is live:
    // Space's teasers and the dock must not give away a world that is not in the game yet).
    public static int PlanetWorldCount { get { return WorldManager.SpireLive ? Names.Length : Names.Length - 1; } }

    public static string PathOf(int world)
    {
        return world >= 1 && world < Names.Length ? Folder + Names[world] + "_rot_bare" : null;
    }

    sealed class Entry
    {
        public int world, refs;
        public Texture2D tex;
        public ResourceRequest req;
        public Sprite[] sprites;
    }

    static readonly Entry[] entries = new Entry[Names.Length];
    static readonly List<ResourceRequest> dropping = new List<ResourceRequest>();
    static readonly HashSet<int> missing = new HashSet<int>();

    // Resident or loading textures (a request being dropped still counts until it lands).
    public static int LoadedCount
    {
        get
        {
            int n = dropping.Count;
            for (int i = 0; i < entries.Length; i++) if (entries[i] != null) n++;
            return n;
        }
    }

    public static bool Has(int world) { return world >= 1 && world < Names.Length && entries[world] != null && entries[world].refs > 0; }
    public static int Refs(int world) { return Has(world) ? entries[world].refs : 0; }
    public static bool Missing(int world) { return missing.Contains(world); }

    // The art can be used without a stall: resident, or already preloaded (WorldArtPreload).
    public static bool Ready(int world)
    {
        if (world < 1 || world >= Names.Length || missing.Contains(world)) return false;
        var e = entries[world];
        if (e != null) { Finish(e); return e.sprites != null; }
        return WorldArtPreload.Holds(PathOf(world), typeof(Texture2D));
    }

    // Takes a reference and starts loading (asynchronously while playing, at once in edit mode / tests, or a cache
    // hit of the preload). True when the world has art.
    public static bool Request(int world)
    {
        if (world < 1 || world >= Names.Length || missing.Contains(world)) return false;
        var e = entries[world];
        if (e == null)
        {
            e = entries[world] = new Entry { world = world };
            string path = PathOf(world);
            var held = WorldArtPreload.Holds(path, typeof(Texture2D)) ? WorldArtPreload.Load<Texture2D>(path) : null;
            if (held != null) e.tex = held;
            else if (Application.isPlaying) e.req = Resources.LoadAsync<Texture2D>(path);
            else e.tex = Resources.Load<Texture2D>(path);
            Finish(e);
            if (e.req == null && e.tex == null) { entries[world] = null; missing.Add(world); return false; }
        }
        e.refs++;
        return true;
    }

    // The frames when the texture has arrived, else null (call it each frame while waiting).
    public static Sprite[] Frames(int world)
    {
        if (world < 1 || world >= Names.Length) return null;
        var e = entries[world];
        if (e == null || e.refs <= 0) return null;
        Finish(e);
        return e.sprites;
    }

    // Request + a synchronous wait (Resources.Load on a request in flight).
    public static Sprite[] Acquire(int world)
    {
        if (!Request(world)) return null;
        var e = entries[world];
        if (e.sprites == null && e.tex == null)
        {
            // an async load in flight: the synchronous load returns the same asset
            e.tex = WorldArtPreload.Load<Texture2D>(PathOf(world));   // the held preload when there is one
            e.req = null;
        }
        Finish(e);
        if (e.sprites == null) { Release(world); missing.Add(world); return null; }
        return e.sprites;
    }

    static void Finish(Entry e)
    {
        if (e.sprites != null) return;
        if (e.tex == null && e.req != null && e.req.isDone)
        {
            e.tex = e.req.asset as Texture2D;
            e.req = null;
            if (e.tex == null) { missing.Add(e.world); return; }
        }
        if (e.tex == null) return;
        var l = FlipbookGrid.Find(e.tex.width, e.tex.height, FrameCount);
        if (!l.Valid) { Debug.LogWarning("[PlanetFlipbooks] " + e.tex.name + " is not a 4x4 square-frame atlas"); return; }
        e.sprites = FlipbookGrid.Cut(e.tex, l, Names[e.world] + "_rot");
    }

    // Gives a reference back; the last one frees the sprites and unloads the texture.
    public static void Release(int world)
    {
        if (world < 1 || world >= Names.Length) return;
        var e = entries[world];
        if (e == null) return;
        if (--e.refs > 0) return;
        entries[world] = null;
        Free(e);
    }

    static void Free(Entry e)
    {
        if (e.sprites != null) foreach (var s in e.sprites) if (s != null) BossUtil.Kill(s);
        if (e.tex != null) Resources.UnloadAsset(e.tex);
        else if (e.req != null)
        {
            if (e.req.isDone) { if (e.req.asset != null) Resources.UnloadAsset(e.req.asset); }
            else dropping.Add(e.req);   // cannot be cancelled: unloaded when it lands
        }
    }

    // Lets landed, dropped requests go (called each frame by whoever loads: DockPlanet).
    public static void Pump()
    {
        for (int i = dropping.Count - 1; i >= 0; i--)
        {
            var r = dropping[i];
            if (r != null && !r.isDone) continue;
            if (r != null && r.asset != null) Resources.UnloadAsset(r.asset);
            dropping.RemoveAt(i);
        }
    }

    // ---- FAR SHEETS (Space's distant world planets) ----
    // <world>_rot_far: the same 16 frames area-averaged to 256 px (1024x1024, mipmapped, trilinear, ~0.6 MB on a phone).
    // The Space sky shows several worlds' planets at once as small distant bodies (SpaceTeasers), so those share these
    // light sheets instead of the 7.5 MB hi-res ones (at most one hi-res sheet, the next world's, is ever held for them).
    // Reference-counted per world, loaded on first use (one small synchronous load), unloaded with the last release.
    sealed class FarEntry { public Texture2D tex; public Sprite[] sprites; public int refs; }
    static readonly FarEntry[] fars = new FarEntry[Names.Length];
    static readonly HashSet<int> farMissing = new HashSet<int>();   // a far sheet that failed to load is not retried every spawn

    public static string FarPathOf(int world)
    {
        string p = PathOf(world);
        return p != null ? p.Replace("_rot_bare", LegPlanet.FarSuffix) : null;
    }

    public static int FarLoadedCount
    {
        get { int n = 0; for (int i = 0; i < fars.Length; i++) if (fars[i] != null) n++; return n; }
    }
    public static int FarRefs(int world) { return world >= 1 && world < fars.Length && fars[world] != null ? fars[world].refs : 0; }

    // Takes a reference to the world's far frames (null, no reference taken, when the world has no far art).
    public static Sprite[] AcquireFar(int world)
    {
        if (world < 1 || world >= Names.Length || farMissing.Contains(world)) return null;
        var e = fars[world];
        if (e == null)
        {
            var tex = Resources.Load<Texture2D>(FarPathOf(world));
            if (tex == null) { farMissing.Add(world); return null; }
            var l = FlipbookGrid.Find(tex.width, tex.height, FrameCount);
            if (!l.Valid) { Resources.UnloadAsset(tex); farMissing.Add(world); return null; }
            e = fars[world] = new FarEntry { tex = tex, sprites = FlipbookGrid.Cut(tex, l, Names[world] + "_far") };
        }
        e.refs++;
        return e.sprites;
    }

    public static void ReleaseFar(int world)
    {
        if (world < 1 || world >= fars.Length) return;
        var e = fars[world];
        if (e == null) return;
        if (--e.refs > 0) return;
        fars[world] = null;
        FreeFar(e);
    }

    static void FreeFar(FarEntry e)
    {
        if (e.sprites != null) foreach (var s in e.sprites) if (s != null) BossUtil.Kill(s);
        if (e.tex != null) Resources.UnloadAsset(e.tex);
    }

    // Where each world's planet was left in its turn (seconds on the PlanetSpin clock): the planetfall records it
    // every frame it draws the planet, and the lift-off off that world picks the turn up from there, so the planet
    // the ship leaves is the planet it landed on, in the same pose, turning the same way at the same pace.
    static readonly float[] turnAt = new float[Names.Length];
    public static float TurnAt(int world) { return world >= 1 && world < Names.Length ? turnAt[world] : 0f; }
    public static void SetTurn(int world, float seconds) { if (world >= 1 && world < Names.Length) turnAt[world] = seconds; }

    // Tests: forget everything (and free it).
    public static void ResetForTests()
    {
        System.Array.Clear(turnAt, 0, turnAt.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i] == null) continue;
            var e = entries[i];
            entries[i] = null;
            Free(e);
        }
        dropping.Clear();
        missing.Clear();
        farMissing.Clear();
        for (int i = 0; i < fars.Length; i++)
        {
            if (fars[i] == null) continue;
            var f = fars[i];
            fars[i] = null;
            FreeFar(f);
        }
    }

    // The frame (and the next one, and how far between them) a turn clock `seconds` shows.
    public static int FrameAt(float seconds, out int next, out float blend)
    {
        float f = Mathf.Repeat(seconds / Mathf.Max(1f, TurnSeconds), 1f) * FrameCount;
        int i = Mathf.Min(FrameCount - 1, (int)f);
        next = (i + 1) % FrameCount;
        blend = f - i;
        return i;
    }
}

// How every world planet turns (Shaders/Resources/BackdropShaders/PlanetSpin.shader): ONE cell of the world's
// rotation sheet on the renderer, never swapped, and the shader reprojects the two views either side of the turn clock
// onto the moving sphere -- a continuous rotation with a stationary light, never a flipbook (frames swapped, or two
// frames cross-faded, which reads as a frame transition). The clock is PlanetFlipbooks.FrameAt's: one whole turn in
// PlanetFlipbooks.TurnSeconds. One shared material; each renderer carries its own state in a property block.
public static class PlanetSpin
{
    public const string ShaderPath = "BackdropShaders/PlanetSpin";
    public const string ShaderName = "Pause/PlanetSpin";
    static Material material;
    static readonly int FrameId = Shader.PropertyToID("_Frame"), PhaseId = Shader.PropertyToID("_Phase"),
                        ClipId = Shader.PropertyToID("_Clip"), DiscShareId = Shader.PropertyToID("_DiscShare");

    public static Material Material
    {
        get
        {
            if (material == null)
            {
                var shader = WorldArtPreload.Load<Shader>(ShaderPath);   // held by the planetfall / lift-off preload, else loaded now
                if (shader != null)
                {
                    material = new Material(shader) { name = "PlanetSpin", hideFlags = HideFlags.DontSave };
                    material.SetFloat(DiscShareId, PlanetFlipbooks.DiscShare);
                }
            }
            return material;
        }
    }

    // True when `r` draws a world planet's turn (tests, the kill cam).
    public static bool Turns(Renderer r)
    {
        return r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == ShaderName;
    }

    // The renderer shows its planet `seconds` into the turn (optionally clipped to a world circle: x, y, radius, softness).
    public static void Apply(SpriteRenderer renderer, MaterialPropertyBlock block, float seconds)
    {
        Apply(renderer, block, seconds, Vector4.zero);
    }

    public static void Apply(SpriteRenderer renderer, MaterialPropertyBlock block, float seconds, Vector4 clip)
    {
        int next; float phase;
        int frame = PlanetFlipbooks.FrameAt(seconds, out next, out phase);
        Apply(renderer, block, frame, phase, clip);
    }

    // The views directly: `frame` (0..15) and the share of the way to the next.
    public static void Apply(SpriteRenderer renderer, MaterialPropertyBlock block, int frame, float phase)
    {
        Apply(renderer, block, frame, phase, Vector4.zero);
    }

    public static void Apply(SpriteRenderer renderer, MaterialPropertyBlock block, int frame, float phase, Vector4 clip)
    {
        if (renderer == null) return;
        var m = Material;
        if (m != null && renderer.sharedMaterial != m) renderer.sharedMaterial = m;
        block.SetFloat(FrameId, frame);   // (the block is the caller's: anything else it holds is kept)
        block.SetFloat(PhaseId, phase);
        block.SetVector(ClipId, clip);
        renderer.SetPropertyBlock(block);
    }
}
