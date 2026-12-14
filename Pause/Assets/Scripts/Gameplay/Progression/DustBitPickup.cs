using UnityEngine;

// FRACTIONAL STAR DUST (RunLevel.Active): the 0.25, 0.5 and 0.75 pieces (user, 2026-12-14: "lets create a fractional star
// dusts ... this way we can pour out more dusts and feel cool but not overpay out"). They are most of what a kill pours
// out: a shower of tiny sparkles with the odd 1 or 3 among them, worth their face value and no more.
//
// A bit is a small code-built pickup (no prefab), pooled like the stars (PrefabPool's code-built pools, filled at run
// start by spawnGoodStuff.PrewarmDust). Its art is the small star's own pixels and palette, cut down: a 5 px diamond, a
// 7 px cross, a 9 px cross against the 1's 11 px star (Resources/DronePicks/dustbit_25 / _50 / _75), drawn at the same
// size a pixel, so it reads as lesser at a glance.
//
// VALUE, IN QUARTERS (no float drift): a bit is 1, 2 or 3 quarters. The level counts quarters (RunLevel: four 0.25s are
// exactly 1). The wallet is paid through a quarter bank (DustDrops.BankQuarters): every four quarters caught pay exactly
// what catching one 1 pays, and what is left at the run's end is paid as its share of a 1.
public sealed class DustBitPickup : MonoBehaviour
{
    public int quarters;   // 1, 2 or 3

    public const int Kinds = 3;
    static readonly string[] keys = { "dustBit25", "dustBit50", "dustBit75" };
    static readonly string[] art = { "DronePicks/dustbit_25", "DronePicks/dustbit_50", "DronePicks/dustbit_75" };
    static readonly Sprite[] sprites = new Sprite[Kinds];

    public static string Key(int quarters) { return keys[Mathf.Clamp(quarters, 1, Kinds) - 1]; }
    public static Sprite Art(int quarters)
    {
        int i = Mathf.Clamp(quarters, 1, Kinds) - 1;
        if (sprites[i] == null) sprites[i] = Resources.Load<Sprite>(art[i]);
        return sprites[i];
    }
    public static float Face(int quarters) { return quarters * .25f; }
    public static bool Is(GameObject go) { return go != null && go.TryGetComponent(out DustBitPickup _); }

    // A new bit, drawn `scale` (the small star's own scale: one art pixel of a bit is one art pixel of a 1), sorted like `like`.
    public static GameObject Build(int quarters, Vector3 scale, SpriteRenderer like)
    {
        var go = new GameObject(Key(quarters));
        go.tag = "pickUp";
        go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art(quarters);
        if (like != null) { sr.sortingLayerID = like.sortingLayerID; sr.sortingOrder = like.sortingOrder; sr.sharedMaterial = like.sharedMaterial; }
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = sr.sprite != null ? sr.sprite.bounds.extents.x : .2f;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        go.AddComponent<moveItemEnmInStrightLine>();
        go.AddComponent<DustBitPickup>().quarters = Mathf.Clamp(quarters, 1, Kinds);
        DustPourPiece.Ensure(go);
        return go;
    }
}
