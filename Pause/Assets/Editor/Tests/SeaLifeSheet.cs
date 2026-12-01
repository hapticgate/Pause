using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The sea life v2 sheets (Backdrop3/sealife, BackdropCatalog.SeaLifeV2; Art/Worlds/Tide/sealife_pixellab~/tools/build.py), read
// from the PNG and its JSON for TidePropsTest and FrostPropsTest: each strip's frames, their drawn share of the canvas, and how much
// of the creature each frame shows (its alpha mass) -- so the suites can hold the "never pops in or out" rule: the first and last
// frames all but empty, no jump between two frames, every frame on its canvas-centre pivot inside the old cell.
public static class SeaLifeSheet
{
    [System.Serializable] class JRect { public string n; public int x, y, w, h; public float px, py; }
    [System.Serializable] class JFile { public int sheetW, sheetH; public JRect[] sprites; }

    public class Strip
    {
        public int frames;
        public float[] mass;          // per frame, its alpha sum
        public float halfExtent;      // the union's half-size from the pivot, in sheet px
        public float first, last, maxStep;   // first / last frame's mass and the biggest frame-to-frame change, as shares of the peak
        public int pink;
    }

    public static string Png(string world) { return "Assets/Art/Backgrounds/Resources/Worlds/" + world + "/Backdrop3/sealife.png"; }

    public static Dictionary<string, Strip> Read(string world)
    {
        var res = new Dictionary<string, Strip>();
        string png = Png(world), json = Path.ChangeExtension(png, ".json");
        if (!File.Exists(png) || !File.Exists(json)) return res;
        var j = JsonUtility.FromJson<JFile>(File.ReadAllText(json));
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(png));
        var by = new Dictionary<string, List<JRect>>();
        foreach (var r in j.sprites)
        {
            int u = r.n.LastIndexOf('_');
            string key = r.n.Substring(0, u);
            if (!by.ContainsKey(key)) by[key] = new List<JRect>();
            by[key].Add(r);
        }
        foreach (var kv in by)
        {
            kv.Value.Sort((a, b) => string.CompareOrdinal(a.n, b.n));
            var s = new Strip { frames = kv.Value.Count, mass = new float[kv.Value.Count] };
            float peak = 0f;
            for (int i = 0; i < kv.Value.Count; i++)
            {
                var r = kv.Value[i];
                var px = tex.GetPixels(r.x, r.y, r.w, r.h);      // (rects are y-up, as the texture)
                float m = 0f;
                foreach (var c in px) { m += c.a; if (c.a > 0f && WorldCue.IsPink(c)) s.pink++; }
                s.mass[i] = m;
                peak = Mathf.Max(peak, m);
                if (m > 0f)
                {
                    // the pivot (px, py: 0..1 of the rect, y up) is the canvas centre: the rect's reach from it on each side
                    float l = r.px * r.w, rt = (1f - r.px) * r.w, b = r.py * r.h, t = (1f - r.py) * r.h;
                    s.halfExtent = Mathf.Max(s.halfExtent, Mathf.Max(Mathf.Max(l, rt), Mathf.Max(b, t)));
                }
            }
            if (peak > 0f)
            {
                s.first = s.mass[0] / peak;
                s.last = s.mass[s.frames - 1] / peak;
                for (int i = 1; i < s.frames; i++) s.maxStep = Mathf.Max(s.maxStep, Mathf.Abs(s.mass[i] - s.mass[i - 1]) / peak);
            }
            res[kv.Key] = s;
        }
        Object.DestroyImmediate(tex);
        return res;
    }

    public static long AstcBytes(string world)
    {
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(Png(world)));
        long b = ((tex.width + 5) / 6) * ((tex.height + 5) / 6) * 16L;
        Object.DestroyImmediate(tex);
        return b;
    }

    public static bool ImportOk(string world)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(Png(world));
        return imp != null && imp.GetPlatformTextureSettings("Android").format == TextureImporterFormat.ASTC_6x6 && !imp.mipmapEnabled && !imp.isReadable &&
               imp.textureCompression != TextureImporterCompression.Uncompressed;
    }

    // the "never pops" rule on one strip
    public const float MaxEnds = .15f, MaxStep = .55f;
    public static bool Smooth(Strip s) { return s != null && s.first <= MaxEnds && s.last <= MaxEnds && s.maxStep <= MaxStep; }
    public static string Describe(Strip s)
    {
        return s == null ? "missing" : s.frames + " frames, first " + s.first.ToString("F2") + ", last " + s.last.ToString("F2") + ", biggest step " + s.maxStep.ToString("F2") +
                                       ", half-extent " + s.halfExtent.ToString("F0") + " px";
    }
}
