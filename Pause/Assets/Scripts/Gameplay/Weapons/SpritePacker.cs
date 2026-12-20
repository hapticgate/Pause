using System.Collections.Generic;
using UnityEngine;

// Code-drawn sprites share a few textures instead of one each, so the renderer can batch them: the sprites on one sorting order
// that share a texture (and material) are drawn as ONE call, and every bolt of a squad flies on the same order (DroneLooks).
// A shelf packer over 512 x 512 pages with a 1 px clear gutter round every sprite (point filtered, so nothing bleeds). It is
// meant for the small drawings built once at prewarm; a page is uploaded again each time a sprite is added to it.
public static class SpritePacker
{
    public const int PageSize = 512;

    sealed class Page
    {
        public Texture2D tex;
        public int x, y, shelf;   // the cursor, and the tallest sprite on the current shelf
    }

    static readonly List<Page> pages = new List<Page>();

    public static int Pages => pages.Count;
    public static int SpritesPacked { get; private set; }

    // pivot is normalised within the sprite, as Sprite.Create takes it. Anything too big for a page gets a texture of its own.
    public static Sprite Pack(Color32[] px, int w, int h, Vector2 pivot, float pixelsPerUnit, string name, FilterMode filter = FilterMode.Point)
    {
        Texture2D tex;
        int ox = 0, oy = 0;
        if (w + 2 > PageSize || h + 2 > PageSize)
        {
            tex = NewTexture(w, h, name, filter);
            tex.SetPixels32(px);
            tex.Apply(false, false);
        }
        else
        {
            if (px == null || px.Length != w * h) throw new System.ArgumentException("pixels do not match " + w + "x" + h, nameof(px));
            var page = Place(w + 2, h + 2, filter);
            tex = page.tex;
            ox = page.x + 1; oy = page.y + 1;
            tex.SetPixels32(ox, oy, w, h, px);
            tex.Apply(false, false);
            page.x += w + 2;
            page.shelf = Mathf.Max(page.shelf, h + 2);
        }
        var s = Sprite.Create(tex, new Rect(ox, oy, w, h), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.name = name;
        s.hideFlags = HideFlags.HideAndDontSave;
        SpritesPacked++;
        return s;
    }

    // The sprite's own pixels (a packed sprite is a window of its page).
    public static Color32[] PixelsOf(Sprite s)
    {
        var r = s.rect;
        return ToColor32(s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height));
    }

    static Color32[] ToColor32(Color[] c)
    {
        var o = new Color32[c.Length];
        for (int i = 0; i < c.Length; i++) o[i] = c[i];
        return o;
    }

    static Page Place(int w, int h, FilterMode filter)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            var p = pages[i];
            if (p == null || p.tex == null || p.tex.filterMode != filter) continue;
            if (p.x + w > PageSize) { p.y += p.shelf; p.x = 0; p.shelf = 0; }
            if (p.y + h <= PageSize) return p;
        }
        var page = new Page { tex = NewTexture(PageSize, PageSize, "packed_sprites_" + pages.Count, filter) };
        var clear = new Color32[PageSize * PageSize];
        page.tex.SetPixels32(clear);
        pages.Add(page);
        return page;
    }

    static Texture2D NewTexture(int w, int h, string name, FilterMode filter)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp, name = name };
        tex.hideFlags = HideFlags.HideAndDontSave;   // (kept readable: a few hundred bytes a drawing, and the tests read them)
        return tex;
    }
}
