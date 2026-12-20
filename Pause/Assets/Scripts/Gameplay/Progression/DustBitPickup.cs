using UnityEngine;

// FRACTIONAL STAR DUST (RunLevel.Active): the 0.25, 0.5 and 0.75 pieces (and the whole 2 and 4, built the same way) (user, 2026-12-14: "lets create a fractional star
// dusts ... this way we can pour out more dusts and feel cool but not overpay out"). They are most of what a kill pours
// out: a shower of tiny sparkles with the odd 1 or 3 among them, worth their face value and no more.
//
// A bit is a small code-built pickup (no prefab), pooled like the stars (PrefabPool's code-built pools, filled at run
// start by spawnGoodStuff.PrewarmDust). Its art is the small star's own pixels and palette, cut down: a 5 px diamond, a
// 7 px cross, a 9 px cross against the 1's 11 px star (now the generated sheet, Resources/DustFamily), drawn at the same
// size a pixel, so it reads as lesser at a glance.
//
// VALUE, IN QUARTERS (no float drift): a bit is 1, 2 or 3 quarters. The level counts quarters (RunLevel: four 0.25s are
// exactly 1). The wallet is paid through a quarter bank (DustDrops.BankQuarters): every four quarters caught pay exactly
// what catching one 1 pays, and what is left at the run's end is paid as its share of a 1.
public sealed class DustBitPickup : MonoBehaviour
{
    public int quarters;   // 1, 2, 3 (fractions) or 8, 16 (a 2 and a 4)

    // THE CODE-BUILT PIECES, by worth in quarters: the three fractions and the 2 and the 4 (the 1 / 3 / 5 are the star prefabs).
    // Every one has its own pool (Key) and its own look (Art).
    public const int Kinds = 5;
    public static readonly int[] Values = { 1, 2, 3, 8, 16 };
    static readonly string[] keys = { "dustBit25", "dustBit50", "dustBit75", "dustBit200", "dustBit400" };
    // THE GENERATED ART: one shared sheet (Resources/DustFamily/dust_sheet, point filtered: every code-built piece batches on
    // one texture), a sprite per kind by name. Until a kind's sprite is in it, the older fraction art (and for the 2 and 4 the
    // borrowed star: Build's `fallback`) stands in.
    public const string Sheet = "DustFamily/dust_sheet";
    static readonly string[] family = { "dust_025", "dust_050", "dust_075", "dust_2", "dust_4" };
    static readonly string[] art = { null, null, null, null, null };   // (the old hand-cut fraction art is retired: the sheet has them all)
    // The generated sprites are 64-80 px canvases at a finer grain than the 1's 11 px star: each is scaled so its BODY is this many
    // of the 1's texture pixels wide (0.25: 20, 0.5: 28, 0.75: 36, 1: 44, 2: 56, 4: 72; the 1's 11 art pixels are 44 texture pixels), and BodyShare is the body's share of the
    // canvas (the pickup's collider covers the body, not the sparkle's corners).
    public static readonly float[] BodyPixels = { 20f, 28f, 36f, 56f, 72f };   // (the 1's star is 44 texture px: 11 art px x 4)
    public static readonly float[] BodyCanvasPx = { 30f, 54f, 64f, 54f, 66f };    // the body's width in each sprite's own pixels
    public static readonly float[] BodyShare = { .47f, .84f, .8f, .84f, .83f };
    static readonly Sprite[] sprites = new Sprite[Kinds];
    static readonly bool[] generated = new bool[Kinds];
    static bool tried;

    // The kind (0..Kinds-1) of a worth in quarters; -1: not a code-built piece.
    public static int IndexOf(int quarters)
    {
        for (int i = 0; i < Values.Length; i++) if (Values[i] == quarters) return i;
        return -1;
    }
    public static bool IsKind(int quarters) { return IndexOf(quarters) >= 0; }
    static int Index(int quarters) { int i = IndexOf(quarters); return i >= 0 ? i : 0; }

    public static string Key(int quarters) { return keys[Index(quarters)]; }
    // Its sprite; null while no art for it has landed (the 2 and the 4 then borrow the 1's and the 3's star: Build's `fallback`).
    public static Sprite Art(int quarters)
    {
        if (!tried) Load();
        return sprites[Index(quarters)];
    }
    static void Load()
    {
        var all = Resources.LoadAll<Sprite>(Sheet);
        for (int i = 0; i < Kinds; i++)
        {
            sprites[i] = null; generated[i] = false;
            for (int s = 0; s < all.Length; s++) if (all[s] != null && all[s].name == family[i]) { sprites[i] = all[s]; generated[i] = true; break; }
            if (sprites[i] == null && art[i] != null) sprites[i] = Resources.Load<Sprite>(art[i]);
        }
        tried = true;
    }
    // Is this kind drawn from the generated sheet?
    public static bool IsGenerated(int quarters) { if (!tried) Load(); return generated[Index(quarters)]; }
    public static float Face(int quarters) { return quarters * .25f; }
    public static bool Is(GameObject go) { return go != null && go.TryGetComponent(out DustBitPickup _); }

    // Drawn at `scale` (the star it is sized by: one art pixel of a bit is one art pixel of a 1), sorted like `like`. `fallback`
    // is the sprite a piece with no art of its own wears (the 2 and the 4 until their art lands); `sizeScale` sizes that fallback.
    public static GameObject Build(int quarters, Vector3 scale, SpriteRenderer like, Sprite fallback = null, float sizeScale = 1f)
    {
        int kind = Index(quarters);
        var go = new GameObject(keys[kind]);
        go.tag = "pickUp";
        var own = Art(quarters);
        bool gen = IsGenerated(quarters);
        go.transform.localScale = gen ? scale * (BodyPixels[kind] / BodyCanvasPx[kind]) : own != null ? scale : scale * sizeScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = own != null ? own : fallback;
        if (like != null) { sr.sortingLayerID = like.sortingLayerID; sr.sortingOrder = like.sortingOrder; sr.sharedMaterial = like.sharedMaterial; }
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = sr.sprite != null ? sr.sprite.bounds.extents.x * (gen ? BodyShare[kind] : 1f) : .2f;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        go.AddComponent<moveItemEnmInStrightLine>();
        go.AddComponent<DustBitPickup>().quarters = Values[kind];
        DustPourPiece.Ensure(go);
        return go;
    }
}
