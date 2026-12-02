using UnityEngine;
using UnityEngine.UI;

// The card's code-drawn parts, in its rect's units (centred). Back: the ink drop shadow and contour and the accent border;
// Plate: the dark navy body inside the border; Tab: the accent tab with a hazard-striped right edge; Glyph: the bone warning
// triangle with its ink "!". The bottom-right corner is cut at 45 degrees.
public class DangerCardGraphic : MaskableGraphic
{
    public enum Part { Back, Plate, Tab, Glyph }

    public Part part;
    public Color accent = TagPalette.Danger;
    public float tabWidth = 60f;
    public float border = 3f;
    public float cut = 18f;
    public Vector2 shadow = new Vector2(5f, -6f);
    public float contour = 2.5f;

    static readonly Color Navy = AkiraPalette.WithAlpha(AkiraPalette.Card, .96f);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float x0 = r.xMin, y0 = r.yMin, x1 = r.xMax, y1 = r.yMax;
        switch (part)
        {
            case Part.Back:
                Card(vh, AkiraPalette.Ink, x0 + shadow.x - contour, y0 + shadow.y - contour, x1 + shadow.x + contour, y1 + shadow.y + contour, cut + contour);
                Card(vh, AkiraPalette.Ink, x0 - contour, y0 - contour, x1 + contour, y1 + contour, cut + contour);
                Card(vh, accent, x0, y0, x1, y1, cut);
                break;
            case Part.Plate:
                Card(vh, Navy, x0 + border, y0 + border, x1 - border, y1 - border, Mathf.Max(0f, cut - border * .6f));
                break;
            case Part.Tab:
            {
                float tx0 = x0 + border, tx1 = Mathf.Min(x1 - border, x0 + border + tabWidth), ty0 = y0 + border, ty1 = y1 - border;
                Quad(vh, accent, new Vector2(tx0, ty0), new Vector2(tx0, ty1), new Vector2(tx1, ty1), new Vector2(tx1, ty0));
                // the hazard edge: ink stripes leaning 45 degrees down the tab's right edge, then an ink rule
                float band = Mathf.Clamp(tabWidth * .14f, 5f, 9f), sw = band;
                float bx0 = tx1 - band - 2f;
                for (float y = ty0; y < ty1; y += 2f * sw)
                {
                    float ya = y, yb = Mathf.Min(ty1, y + sw);
                    Quad(vh, AkiraPalette.Ink, new Vector2(bx0, ya), new Vector2(bx0 + band, Mathf.Min(ty1, ya + band)),
                         new Vector2(bx0 + band, Mathf.Min(ty1, yb + band)), new Vector2(bx0, yb));
                }
                Quad(vh, AkiraPalette.Ink, new Vector2(tx1 - 2f, ty0), new Vector2(tx1 - 2f, ty1), new Vector2(tx1, ty1), new Vector2(tx1, ty0));
                break;
            }
            case Part.Glyph:
            {
                float cx = x0 + border + (tabWidth - Mathf.Clamp(tabWidth * .14f, 5f, 9f) - 2f) * .5f, cy = (y0 + y1) * .5f;
                float size = Mathf.Min(tabWidth * .62f, (y1 - y0) * .5f);
                if (size <= 4f) break;
                float h = size * .866f, o = Mathf.Max(2f, size * .09f);
                // ink contour, then the bone triangle
                Tri(vh, AkiraPalette.Ink, cx, cy, size + 3f * o, h + 2.6f * o, -o * .3f);
                Tri(vh, AkiraPalette.Bone, cx, cy, size, h, 0f);
                // the "!": a bar and a dot
                float bw = size * .13f, top = cy + h * .5f - h * .3f, bottom = cy - h * .5f + h * .36f;
                Quad(vh, AkiraPalette.Ink, new Vector2(cx - bw * .5f, bottom), new Vector2(cx - bw * .65f, top),
                     new Vector2(cx + bw * .65f, top), new Vector2(cx + bw * .5f, bottom));
                float dy = cy - h * .5f + h * .2f, d = bw * .6f;
                Quad(vh, AkiraPalette.Ink, new Vector2(cx - d, dy - d), new Vector2(cx - d, dy + d), new Vector2(cx + d, dy + d), new Vector2(cx + d, dy - d));
                break;
            }
        }
    }

    // A rectangle with its bottom-right corner cut by `c`, filled (a convex fan).
    void Card(VertexHelper vh, Color col, float x0, float y0, float x1, float y1, float c)
    {
        c = Mathf.Min(c, Mathf.Min(x1 - x0, y1 - y0) * .5f);
        int start = vh.currentVertCount;
        Color32 cc = col * color;
        vh.AddVert(new Vector3(x0, y0), cc, Vector4.zero);
        vh.AddVert(new Vector3(x0, y1), cc, Vector4.zero);
        vh.AddVert(new Vector3(x1, y1), cc, Vector4.zero);
        vh.AddVert(new Vector3(x1, y0 + c), cc, Vector4.zero);
        vh.AddVert(new Vector3(x1 - c, y0), cc, Vector4.zero);
        for (int i = 1; i < 4; i++) vh.AddTriangle(start, start + i, start + i + 1);
    }

    // An upward triangle `w` wide and `h` tall centred on (cx, cy + dy).
    void Tri(VertexHelper vh, Color col, float cx, float cy, float w, float h, float dy)
    {
        int start = vh.currentVertCount;
        Color32 cc = col * color;
        vh.AddVert(new Vector3(cx - w * .5f, cy - h * .5f + dy), cc, Vector4.zero);
        vh.AddVert(new Vector3(cx, cy + h * .5f + dy), cc, Vector4.zero);
        vh.AddVert(new Vector3(cx + w * .5f, cy - h * .5f + dy), cc, Vector4.zero);
        vh.AddTriangle(start, start + 1, start + 2);
    }

    void Quad(VertexHelper vh, Color col, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
    {
        int start = vh.currentVertCount;
        Color32 cc = col * color;
        vh.AddVert(a, cc, Vector4.zero);
        vh.AddVert(b, cc, Vector4.zero);
        vh.AddVert(d, cc, Vector4.zero);
        vh.AddVert(e, cc, Vector4.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }
}
