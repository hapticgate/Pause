using System.Collections.Generic;
using UnityEngine;

// SOMETHING INSIDE THE BOX (user: "the elite chests need to be pulled into the player, after they get there shake a bit like there is
// a monster inside then break open, same with the other chests"). Three parts, shared by DroneChestPickup (the pull) and
// DroneChestOpening (the shake and the break):
//   PULL    a dropped box pops in where the enemy died, holds a short beat, then flies to the ship, accelerating and following it.
//           The flight is a fraction of a moving line, so at its end it IS at the ship's spot however the ship moved: no chase.
//   THUMPS  uneven knocks from inside (a jolt, a pause, two quick hard ones with the lid bulging, a bigger one, a strain), still between
//           them. One table, as shares of the opening's charge: the sound (build_chest_open_sounds.py) lands on the same times.
//   BREAK   the box art cut into jagged pieces that fly off. Light through the seam flickers and dust spits out on each knock.
public static class ChestMonster
{
    // ---- the pull ----
    public const float PopBeat = .3f;                            // the box is seen where the enemy died
    public const float PullMin = .42f, PullMax = .7f;            // the flight, seconds (PopBeat + PullMax = 1 s at most)
    public static float PullSeconds(float distance) { return Mathf.Clamp(.36f + .07f * distance, PullMin, PullMax); }
    // `u` of the way through the flight from `from` to where the ship's spot is NOW: slow off the mark, fastest on arrival.
    public static Vector2 PullAt(Vector2 from, Vector2 target, float u)
    {
        u = Mathf.Clamp01(u);
        return Vector2.LerpUnclamped(from, target, u * u);
    }

    // ---- where it sits ----
    public const float HeartRoom = .55f;     // the hearts circle this far past the hull
    public const float TopHud = .9f;         // the view's top band (hearts line, pauses)
    // Just above the ship, clear of the hull and the hearts; with no room there, under it; failing that, beside it. Never on it.
    public static Vector2 Rest(Vector2 ship, Vector2 shipHalf, float half, Rect view)
    {
        float x = Mathf.Clamp(ship.x, view.xMin + half, Mathf.Max(view.xMin + half, view.xMax - half));
        float above = ship.y + shipHalf.y + HeartRoom + half;
        if (above + half <= view.yMax - TopHud) return new Vector2(x, above);
        float below = ship.y - shipHalf.y - HeartRoom - half;
        if (below - half >= view.yMin) return new Vector2(x, below);
        float side = ship.x <= view.center.x ? 1f : -1f;
        return new Vector2(ship.x + side * (shipHalf.x + HeartRoom + half), Mathf.Clamp(ship.y, view.yMin + half, Mathf.Max(view.yMin + half, view.yMax - half)));
    }

    // ---- the ship ----
    static Transform ship;
    static SpriteRenderer shipArt;
    public static Transform ShipForTests;
    public static Transform Ship
    {
        get
        {
            if (ShipForTests != null) return ShipForTests;
            if (ship == null && Application.isPlaying)
            {
                var mover = Object.FindFirstObjectByType<movePlayer>();
                if (mover != null) { ship = mover.transform; shipArt = mover.GetComponent<SpriteRenderer>(); }
            }
            return ship;
        }
    }
    public static Vector2 ShipHalf
    {
        get
        {
            if (ShipForTests != null || shipArt == null || shipArt.sprite == null) return new Vector2(.45f, .55f);
            Vector3 e = shipArt.bounds.extents;
            return new Vector2(Mathf.Clamp(e.x, .3f, 1f), Mathf.Clamp(e.y, .35f, 1.1f));
        }
    }
    public static Rect View
    {
        get
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return new Rect(-3f, -5f, 6f, 10f);
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            Vector3 c = cam.transform.position;
            return new Rect(c.x - w * .5f, c.y - h * .5f, w, h);
        }
    }

    // ---- the knocks ----
    public struct Thump
    {
        public float at;          // share of the charge
        public float x, y;        // which way the box jumps
        public float turn;        // degrees
        public float bulge;       // the lid pushed out (taller, narrower)
        public float strength;
    }
    // (the sound's table is the same: build_chest_open_sounds.py CHEST_THUMPS / VAULT_THUMPS)
    public static readonly Thump[] ChestThumps =
    {
        new Thump { at = .10f, x = -1f, y = 0f, turn = 7f, bulge = 0f, strength = .65f },
        new Thump { at = .38f, x = .6f, y = .4f, turn = -6f, bulge = .11f, strength = .9f },
        new Thump { at = .48f, x = -.7f, y = .4f, turn = 7f, bulge = .14f, strength = .95f },
        new Thump { at = .69f, x = .2f, y = 1f, turn = -11f, bulge = .22f, strength = 1.35f },
    };
    public static readonly Thump[] VaultThumps =
    {
        new Thump { at = .09f, x = -1f, y = 0f, turn = 6f, bulge = 0f, strength = .75f },
        new Thump { at = .27f, x = 1f, y = .1f, turn = -6f, bulge = .05f, strength = .85f },
        new Thump { at = .47f, x = .5f, y = .5f, turn = -5f, bulge = .12f, strength = 1.05f },
        new Thump { at = .56f, x = -.6f, y = .5f, turn = 6f, bulge = .15f, strength = 1.1f },
        new Thump { at = .73f, x = .15f, y = 1f, turn = -10f, bulge = .24f, strength = 1.5f },
    };
    public static Thump[] ThumpsOf(PickSource source) { return source == PickSource.BossVault ? VaultThumps : ChestThumps; }

    public const float ThumpSeconds = .15f;   // a knock is over this fast: the box is STILL until the next
    public const float ThumpPx = 9f;          // of the 128 px art
    public const float StrainFrom = .83f;     // share of the charge: the last push before it gives
    public const float StrainBulge = .15f;

    public struct Kick { public Vector2 px; public float turn, bulge, light; }

    // The box `t` seconds into a charge of `charge` seconds. Pure.
    public static Kick At(PickSource source, float t, float charge)
    {
        var k = new Kick();
        if (t <= 0f || t >= charge) return k;
        var table = ThumpsOf(source);
        for (int i = 0; i < table.Length; i++)
        {
            var th = table[i];
            float u = t - th.at * charge;
            if (u < 0f || u >= ThumpSeconds) continue;
            float e = Mathf.Exp(-u / .055f) * (1f - u / ThumpSeconds), swing = e * Mathf.Cos(u * 40f);
            k.px += new Vector2(th.x, th.y) * (ThumpPx * th.strength * swing);
            k.turn += th.turn * swing;
            k.bulge += th.bulge * e;
            k.light = Mathf.Max(k.light, e * Mathf.Min(1f, th.strength));
        }
        float s = (t / charge - StrainFrom) / (1f - StrainFrom);
        if (s > 0f)
        {
            k.bulge += StrainBulge * s * s;
            k.turn += Mathf.Sin(t * 71f) * 2.5f * s;
            k.light = Mathf.Max(k.light, s);
        }
        return k;
    }

    // ---- the pieces (normalised to the art: 0..1, counter-clockwise round the split point) ----
    static readonly Vector2 Heart = new Vector2(.50f, .52f);
    static readonly Vector2[] Edge = { new Vector2(1f, .58f), new Vector2(.78f, 1f), new Vector2(.34f, 1f), new Vector2(0f, .70f), new Vector2(0f, .28f), new Vector2(.42f, 0f), new Vector2(.82f, 0f) };
    static readonly Vector2[] Kink = { new Vector2(.74f, .52f), new Vector2(.62f, .76f), new Vector2(.45f, .78f), new Vector2(.28f, .63f), new Vector2(.27f, .36f), new Vector2(.43f, .27f), new Vector2(.69f, .31f) };
    public const int Pieces = 7;
    public static List<Vector2> Outline(int i)
    {
        int j = (i + 1) % Pieces;
        var p = new List<Vector2> { Heart, Kink[i], Edge[i] };
        if (i == 0) p.Add(new Vector2(1f, 1f));
        else if (i == 2) p.Add(new Vector2(0f, 1f));
        else if (i == 4) p.Add(new Vector2(0f, 0f));
        else if (i == 6) p.Add(new Vector2(1f, 0f));
        p.Add(Edge[j]); p.Add(Kink[j]);
        return p;
    }
    public static Vector2 Middle(int i)
    {
        var p = Outline(i);
        Vector2 sum = Vector2.zero;
        foreach (var v in p) sum += v;
        return sum / p.Count;
    }

    static float Cross(Vector2 a, Vector2 b, Vector2 c) { return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); }
    // Ear clipping (the outlines are simple polygons, counter-clockwise).
    public static ushort[] Triangles(List<Vector2> p)
    {
        var left = new List<int>();
        for (int i = 0; i < p.Count; i++) left.Add(i);
        var tris = new List<ushort>();
        int guard = 0;
        while (left.Count > 3 && guard++ < 200)
        {
            for (int i = 0; i < left.Count; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                if (Cross(p[a], p[b], p[c]) <= 0f) continue;
                bool inside = false;
                foreach (int o in left)
                    if (o != a && o != b && o != c && Cross(p[a], p[b], p[o]) >= 0f && Cross(p[b], p[c], p[o]) >= 0f && Cross(p[c], p[a], p[o]) >= 0f) { inside = true; break; }
                if (inside) continue;
                tris.Add((ushort)a); tris.Add((ushort)b); tris.Add((ushort)c);
                left.RemoveAt(i);
                break;
            }
        }
        if (left.Count == 3) { tris.Add((ushort)left[0]); tris.Add((ushort)left[1]); tris.Add((ushort)left[2]); }
        return tris.ToArray();
    }

    // The art's pieces as meshes over the sprite's own texture (a sprite's outline cannot be changed at run time), cut once per
    // drawing and kept for the session. Each mesh is centred on the piece's middle, sized in the art's world units.
    static readonly Dictionary<Sprite, Mesh[]> cuts = new Dictionary<Sprite, Mesh[]>();
    public static Mesh[] PiecesOf(Sprite art)
    {
        Mesh[] m;
        if (cuts.TryGetValue(art, out m) && m[0] != null) return m;
        m = new Mesh[Pieces];
        Rect r = art.rect;
        var tex = art.texture;
        for (int i = 0; i < Pieces; i++)
        {
            var outline = Outline(i);
            Vector2 middle = Middle(i);
            var verts = new Vector3[outline.Count];
            var uv = new Vector2[outline.Count];
            var white = new Color32[outline.Count];
            for (int v = 0; v < verts.Length; v++)
            {
                verts[v] = new Vector3((outline[v].x - middle.x) * r.width, (outline[v].y - middle.y) * r.height, 0f) / art.pixelsPerUnit;
                uv[v] = new Vector2((r.x + outline[v].x * r.width) / tex.width, (r.y + outline[v].y * r.height) / tex.height);
                white[v] = Color.white;
            }
            // (clockwise for Unity's front face)
            var tris = Triangles(outline);
            var order = new int[tris.Length];
            for (int t = 0; t < tris.Length; t += 3) { order[t] = tris[t]; order[t + 1] = tris[t + 2]; order[t + 2] = tris[t + 1]; }
            var mesh = new Mesh { name = "chestPiece", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts; mesh.uv = uv; mesh.colors32 = white; mesh.triangles = order;
            m[i] = mesh;
        }
        cuts[art] = m;
        return m;
    }
}

// The short thin trail behind a box being pulled, in the world's cue colour, out of the chest's own pooled bits. The pull is a
// function of its progress, so the trail is the path a moment back: nothing is remembered.
public sealed class ChestTrail
{
    public const int Links = 6;
    public const float Back = .055f;   // of the flight, per link
    readonly SpriteRenderer[] links = new SpriteRenderer[Links];
    bool released;

    public ChestTrail(int order)
    {
        var white = DroneChestOpening.WhiteSprite();
        for (int i = 0; i < Links; i++) { links[i] = ChestMonsterFx.Take(); links[i].sprite = white; links[i].sortingOrder = order; }
    }

    public void Draw(Vector2 from, Vector2 target, float u, float units, Color tint)
    {
        if (released) return;
        for (int i = 0; i < Links; i++)
        {
            var link = links[i];
            if (link == null) continue;
            Vector2 head = ChestMonster.PullAt(from, target, u - i * Back), tail = ChestMonster.PullAt(from, target, u - (i + 1) * Back);
            Vector2 d = head - tail;
            float length = d.magnitude;
            link.enabled = length > .01f;
            if (!link.enabled) continue;
            float fade = 1f - i / (float)Links;
            link.transform.SetPositionAndRotation((head + tail) * .5f, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
            link.transform.localScale = new Vector3(length, units * .09f * fade, 1f);
            link.color = AkiraPalette.WithAlpha(tint, .75f * fade);
        }
    }

    public void Release()
    {
        if (released) return;
        released = true;
        foreach (var link in links) ChestMonsterFx.Give(link);
    }
}

// The pooled drawing round one opening: the flickering seam, the dust and sparks a knock spits out, and the flying pieces.
// Everything is a function of the seconds since the opening began (seekable); nothing is allocated while it plays.
public sealed class ChestMonsterFx
{
    public const int BitsPerThump = 5, MaxBits = 25;

    // A flying piece: a mesh of the box art, tinted through a property block (one material, nothing made per frame).
    sealed class Piece
    {
        public GameObject go;
        public MeshFilter filter;
        public MeshRenderer draw;
    }
    static readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    static readonly List<SpriteRenderer> all = new List<SpriteRenderer>();
    static readonly Stack<Piece> piecePool = new Stack<Piece>();
    static readonly List<Piece> allPieces = new List<Piece>();
    static readonly Dictionary<Texture, Material> materials = new Dictionary<Texture, Material>();   // one per drawing sheet, the session through
    static Shader shader;
    static MaterialPropertyBlock block;
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static Transform host;
    static int generation;
    public static int PoolCreated { get; private set; }

    public static void ResetPool()
    {
        generation++;
        pool.Clear();
        foreach (var sr in all)
        {
            if (sr == null) continue;
            if (Application.isPlaying) Object.Destroy(sr.gameObject); else Object.DestroyImmediate(sr.gameObject);
        }
        all.Clear();
        piecePool.Clear();
        foreach (var p in allPieces)
        {
            if (p.go == null) continue;
            if (Application.isPlaying) Object.Destroy(p.go); else Object.DestroyImmediate(p.go);
        }
        allPieces.Clear();
    }

    static Material MaterialFor(Texture art)
    {
        Material m;
        if (materials.TryGetValue(art, out m) && m != null) return m;
        if (shader == null)
        {
            var probe = new GameObject("~probe").AddComponent<SpriteRenderer>();   // (the pipeline's own sprite shader)
            shader = probe.sharedMaterial.shader;
            if (Application.isPlaying) Object.Destroy(probe.gameObject); else Object.DestroyImmediate(probe.gameObject);
        }
        m = new Material(shader) { hideFlags = HideFlags.DontSave, mainTexture = art };
        materials[art] = m;
        return m;
    }

    static Piece TakePiece(Mesh mesh, Texture art, int order)
    {
        Piece p = null;
        while (piecePool.Count > 0 && (p == null || p.go == null)) p = piecePool.Pop();
        if (p == null || p.go == null)
        {
            var go = new GameObject("chestPiece"); go.transform.SetParent(Host(), false);
            p = new Piece { go = go, filter = go.AddComponent<MeshFilter>(), draw = go.AddComponent<MeshRenderer>() };
            allPieces.Add(p); PoolCreated++;
        }
        p.filter.sharedMesh = mesh;
        p.draw.sharedMaterial = MaterialFor(art);
        p.draw.sortingOrder = order;
        p.draw.enabled = false;
        p.go.SetActive(true);
        return p;
    }

    static Transform Host()
    {
        if (host == null) { var h = new GameObject("~ChestMonster"); h.hideFlags = HideFlags.HideAndDontSave; host = h.transform; }
        return host;
    }

    static void Paint(Piece p, Color colour)
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.SetColor(ColorId, colour);
        p.draw.SetPropertyBlock(block);
    }

    public static SpriteRenderer Take()
    {
        SpriteRenderer sr = null;
        while (pool.Count > 0 && sr == null) sr = pool.Pop();
        if (sr == null)
        {
            var go = new GameObject("chestBit"); go.transform.SetParent(Host(), false);
            sr = go.AddComponent<SpriteRenderer>();
            all.Add(sr); PoolCreated++;
        }
        sr.gameObject.SetActive(true);
        sr.enabled = false;
        sr.transform.rotation = Quaternion.identity;
        return sr;
    }

    readonly int gen = generation;
    readonly PickSource source;
    readonly Transform box;
    readonly float charge, burstAt, endAt, seamX, y0, y1, ppu, artPx;
    readonly Color tint;
    readonly bool calm;
    readonly SpriteRenderer core, halo;
    readonly SpriteRenderer[] bits = new SpriteRenderer[MaxBits];
    readonly Piece[] shards = new Piece[ChestMonster.Pieces], tints = new Piece[ChestMonster.Pieces];
    bool released;

    public int ShardsShown { get; private set; }
    public int BitsShown { get; private set; }

    public ChestMonsterFx(PickSource source, Transform box, Sprite art, Sprite tintArt, ChestGap gap, Color tint, float charge, float burstAt, float endAt, int order, bool calm)
    {
        this.source = source; this.box = box; this.tint = tint; this.charge = charge; this.burstAt = burstAt; this.endAt = endAt; this.calm = calm;
        ppu = art.pixelsPerUnit;
        artPx = art.rect.width;
        float k = artPx / gap.width;
        seamX = (gap.seam - gap.width * .5f) * k / ppu;
        y0 = (gap.bottom - gap.height * .5f) * k / ppu;
        y1 = (gap.top + 1 - gap.height * .5f) * k / ppu;
        var white = DroneChestOpening.WhiteSprite();
        core = Take(); core.sprite = white; core.sortingOrder = order + 2;
        halo = Take(); halo.sprite = white; halo.sortingOrder = order + 2;
        for (int i = 0; i < bits.Length; i++) { bits[i] = Take(); bits[i].sprite = white; bits[i].sortingOrder = order + 3; }
        var pieces = ChestMonster.PiecesOf(art);
        var tinted = tintArt != null ? ChestMonster.PiecesOf(tintArt) : null;
        for (int i = 0; i < shards.Length; i++)
        {
            shards[i] = TakePiece(pieces[i], art.texture, order);
            if (tinted != null) tints[i] = TakePiece(tinted[i], tintArt.texture, order + 1);
        }
    }

    static float Rand(int a, int b)
    {
        unchecked { uint h = (uint)(a * 374761393 + b * 668265263 + 977); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
    }

    public void Step(float t)
    {
        if (released || gen != generation || box == null) return;
        float size = box.lossyScale.x;
        float px = size / ppu;   // one art pixel, world units
        // the seam: a thin light that gutters while the thing is quiet and flares on every knock
        bool shut = t < burstAt;
        core.enabled = halo.enabled = shut && t > 0f;
        if (core.enabled)
        {
            var kick = ChestMonster.At(source, t, charge);
            float gutter = Rand(Mathf.FloorToInt(t * 18f), 3);
            float light = Mathf.Clamp01(.18f + .22f * gutter + .8f * kick.light + (t >= charge ? 1f : 0f));
            Vector3 mid = box.TransformPoint(new Vector3(seamX, (y0 + y1) * .5f, 0f));
            float tall = (y1 - y0) * size;
            float wide = 2f + 3f * kick.light + (t >= charge ? 6f * (t - charge) / Mathf.Max(.01f, burstAt - charge) : 0f);
            core.transform.SetPositionAndRotation(mid, box.rotation);
            core.transform.localScale = new Vector3(wide * px, tall, 1f);
            core.color = AkiraPalette.WithAlpha(Color.Lerp(tint, AkiraPalette.Bone, .55f), light);
            halo.transform.SetPositionAndRotation(mid, box.rotation);
            halo.transform.localScale = new Vector3(wide * 4f * px, tall * 1.04f, 1f);
            halo.color = AkiraPalette.WithAlpha(tint, light * .28f);
        }
        // dust and sparks out of the seam on each knock
        BitsShown = 0;
        var table = ChestMonster.ThumpsOf(source);
        for (int i = 0; i < bits.Length; i++)
        {
            var b = bits[i];
            int n = i / BitsPerThump;
            float u = n < table.Length ? t - table[n].at * charge : -1f;
            float life = .16f + .14f * Rand(i, 1);
            if (calm || !shut || u < 0f || u > life) { b.enabled = false; continue; }
            float side = i % 2 == 0 ? 1f : -1f;
            float yy = Mathf.Lerp(y0, y1, Rand(i, 2));
            float sx = seamX + side * (6f + 260f * Rand(i, 3) * u * table[n].strength) / ppu;
            float sy = yy + ((Rand(i, 4) - .3f) * 120f * u - 160f * u * u) / ppu;
            b.enabled = true; BitsShown++;
            b.transform.position = box.TransformPoint(new Vector3(sx, sy, 0f));
            float sz = (i % 3 == 0 ? 4f : 2.5f) * px;
            b.transform.localScale = new Vector3(sz, sz, 1f);
            var c = i % 3 == 0 ? AkiraPalette.Amber : i % 3 == 1 ? AkiraPalette.Bone : tint;
            c.a = 1f - u / life;
            b.color = c;
        }
        // the break: the pieces fly off, tumbling and falling
        ShardsShown = 0;
        float tau = t - burstAt, span = Mathf.Max(.1f, endAt - burstAt);
        for (int i = 0; i < shards.Length; i++)
        {
            var s = shards[i];
            bool on = tau >= 0f && tau < span;
            s.draw.enabled = on;
            if (tints[i] != null) tints[i].draw.enabled = on;
            if (!on) continue;
            ShardsShown++;
            Vector2 mid = ChestMonster.Middle(i);
            Vector2 local = (mid - new Vector2(.5f, .5f)) * (artPx / ppu);
            Vector2 away = (mid - new Vector2(.5f, .52f)).normalized;
            float speed = (calm ? .8f : 1.7f + 1.3f * Rand(i, 5)) * (artPx / ppu) * size;
            float eased = tau * (1f - .35f * tau / span);
            Vector3 pos = box.TransformPoint(new Vector3(local.x, local.y, 0f))
                        + new Vector3(away.x * speed * eased, (away.y * speed + .6f * speed) * eased - 2.4f * (artPx / ppu) * size * tau * tau, 0f);
            var rot = box.rotation * Quaternion.Euler(0f, 0f, (Rand(i, 6) - .5f) * (calm ? 200f : 900f) * tau);
            float shrink = 1f - .25f * tau / span;
            float alpha = Mathf.Clamp01((1f - tau / span) / .45f);
            float heat = Mathf.Clamp01(1f - tau / .12f);   // lit from inside as it gives
            s.go.transform.SetPositionAndRotation(pos, rot);
            s.go.transform.localScale = Vector3.one * (size * shrink);
            Paint(s, AkiraPalette.WithAlpha(Color.Lerp(Color.white, Color.Lerp(tint, Color.white, .7f), heat), alpha));
            if (tints[i] == null) continue;
            tints[i].go.transform.SetPositionAndRotation(pos, rot);
            tints[i].go.transform.localScale = s.go.transform.localScale;
            Paint(tints[i], AkiraPalette.WithAlpha(tint, alpha));
        }
    }

    public void Release()
    {
        if (released) return;
        released = true;
        if (gen != generation) return;
        Give(core); Give(halo);
        foreach (var b in bits) Give(b);
        foreach (var s in shards) Give(s);
        foreach (var s in tints) Give(s);
    }
    static void Give(Piece p)
    {
        if (p == null || p.go == null) return;
        p.draw.enabled = false; p.go.SetActive(false); piecePool.Push(p);
    }
    public static void Give(SpriteRenderer sr)
    {
        if (sr == null) return;
        sr.enabled = false; sr.gameObject.SetActive(false); pool.Push(sr);
    }
}
