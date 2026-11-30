using System.IO;
using UnityEngine;

// The camera readback the backdrop / boss / pin preview tools share: render the camera into an sRGB ARGB32
// target, read it back as RGB24, restore both targets. Each tool keeps its own Render / Capture wrapper
// (size, downscale and whether the output folder is created are the caller's).
public static class PreviewCapture
{
    // The caller owns (and destroys) the returned texture.
    public static Texture2D Render(Camera cam, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var png = new Texture2D(w, h, TextureFormat.RGB24, false);
        png.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        png.Apply();
        RenderTexture.active = old;
        cam.targetTexture = previous;
        Object.DestroyImmediate(rt);
        return png;
    }

    public static void SavePng(Camera cam, int w, int h, string file, bool createDirectory)
    {
        if (createDirectory) Directory.CreateDirectory(Path.GetDirectoryName(file));
        var png = Render(cam, w, h);
        File.WriteAllBytes(file, png.EncodeToPNG());
        Object.DestroyImmediate(png);
    }
}
