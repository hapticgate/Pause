using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The atlas log: catalogue completeness, discovery persistence, the hidden state
// of undiscovered entries, the home-screen entry point and the panel's layout on
// a range of screens. Edit mode only -- the panel and button are built
// directly, the same way Awake would build them in Play mode.
public static partial class AtlasLogTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CDX] PASS  " : "[CDX] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run()
    {
        TestHarness.Exit(Execute());
    }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
        AtlasLog.Reload();

        CheckCatalogue();
        CheckLastStandIcon();
        CheckInventory();
        CheckAnimationCatalogue();
        CheckMirageMineStill();
        CheckIdleParity();
        CheckSpawnerCoverage();
        CheckDiscovery();
        CheckDiscoveryHooks();
        CheckDeveloperMode();
        CheckHooksAndSources();
        CheckLayoutMath();
        CheckHomeAndPanel();

        Debug.Log("[CDX] failures: " + fails);
        return fails;
    }

    // ---- Animated art in the real panel ----

    static int IndexOf(AtlasLogPanel panel, string id)
    {
        for (int i = 0; i < panel.VisibleCards; i++) if (panel.CardEntry(i).id == id) return i;
        return -1;
    }

    static void ScrollTo(AtlasLogPanel panel, int card)
    {
        float centre = -panel.CardRect(card).anchoredPosition.y;
        panel.SetScrollY(Mathf.Clamp(centre - panel.Viewport.rect.height * .5f, 0f, panel.MaxScroll));
    }

    static void Tick(AtlasLogPanel panel, float seconds, float dt = 1f / 30f)
    {
        for (float t = 0f; t < seconds; t += dt) panel.TickAnimations(dt);
    }

    static bool Ink(Graphic g) { return g == null || !g.enabled || (g.color.r < .1f && g.color.g < .1f && g.color.b < .2f); }

    // ---- Rendered silhouettes ("who's that Pokemon?") ----

    public struct ArtRender
    {
        public int covered;      // pixels the art touches at all
        public int opaque;       // pixels it covers completely (same over black and white)
        public int colours;      // distinct colours among the opaque pixels
        public Color32 first;    // one of them
        public bool rendered;
    }

    // Renders only `show` (plus the masks that clip it) from the panel's own
    // canvas, once over black and once over white. A pixel that comes out the
    // same over both is fully inside the drawing's alpha mask; a flat
    // silhouette has exactly one colour across all of those.
    public static ArtRender RenderArt(AtlasLogPanel panel, Graphic[] show, string savePath = null)
    {
        var result = new ArtRender();
        var canvas = panel.GetComponent<Canvas>();
        if (canvas == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return result;

        var keep = new HashSet<Graphic>();
        foreach (var g in show) if (g != null && g.enabled && g.gameObject.activeInHierarchy) keep.Add(g);
        if (keep.Count == 0) return result;
        var hidden = new List<Graphic>();
        foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
        {
            if (!g.enabled || keep.Contains(g)) continue;
            var mask = g.GetComponent<Mask>();
            if (mask != null && mask.enabled) continue;   // writes the stencil the art is clipped by
            g.enabled = false;
            hidden.Add(g);
        }

        var mode = canvas.renderMode;
        var oldCam = canvas.worldCamera;
        float plane = canvas.planeDistance;
        var camGo = new GameObject("~AtlasLogArtCam");
        camGo.transform.position = new Vector3(5000f, 5000f, -10f);   // away from every world sprite
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.enabled = false;
        const int W = 800, H = 1280;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        Canvas.ForceUpdateCanvases();

        var shots = new Color32[2][];
        var colours = new[] { Color.black, Color.white };
        for (int k = 0; k < 2; k++)
        {
            cam.backgroundColor = colours[k];
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            shots[k] = tex.GetPixels32();
            if (k == 0 && savePath != null) File.WriteAllBytes(savePath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        canvas.renderMode = mode;
        canvas.worldCamera = oldCam;
        canvas.planeDistance = plane;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        foreach (var g in hidden) g.enabled = true;
        Canvas.ForceUpdateCanvases();

        var seen = new HashSet<int>();
        for (int i = 0; i < shots[0].Length; i++)
        {
            Color32 b = shots[0][i], w = shots[1][i];
            bool onBlack = b.r > 0 || b.g > 0 || b.b > 0;
            bool onWhite = w.r < 255 || w.g < 255 || w.b < 255;
            if (!onBlack && !onWhite) continue;
            result.covered++;
            if (Mathf.Abs(b.r - w.r) > 1 || Mathf.Abs(b.g - w.g) > 1 || Mathf.Abs(b.b - w.b) > 1) continue;
            result.opaque++;
            if (seen.Add((b.r << 16) | (b.g << 8) | b.b) && seen.Count == 1) result.first = b;
        }
        result.colours = seen.Count;
        result.rendered = true;
        return result;
    }

    static bool Flat(ArtRender r, out string why)
    {
        Color32 ink = (Color)AtlasLogUi.Silhouette;
        bool inkOk = Mathf.Abs(r.first.r - ink.r) <= 1 && Mathf.Abs(r.first.g - ink.g) <= 1 && Mathf.Abs(r.first.b - ink.b) <= 1;
        why = r.opaque + "/" + r.covered + " px opaque, " + r.colours + " colour(s), first " + r.first;
        return r.rendered && r.opaque >= 200 && r.colours == 1 && inkOk;
    }

    static void CheckRenderedSilhouettes(AtlasLogPanel panel)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            Check("rendered silhouettes need a graphics device (run without -nographics)", false);
            return;
        }
        Check("the silhouette shader ships in Resources and is supported",
              Resources.Load<Shader>(AtlasLogUi.SilhouetteShaderPath) != null && AtlasLogUi.SilhouetteMaterial != null &&
              AtlasLogUi.SilhouetteMaterial.shader.isSupported);

        // Locked cards: one flat ink colour inside the alpha mask -- every
        // locked card (so no art with a translucent body slips through), and
        // every frame of the idle loop for the first few.
        foreach (var tab in new[] { AtlasLogCategory.Enemies, AtlasLogCategory.Hazards, AtlasLogCategory.Atoms, AtlasLogCategory.Ships })
        {
            panel.ShowCategory(tab);
            panel.SkipAnimations();
            int tested = 0;
            for (int i = 0; i < panel.VisibleCards; i++)
            {
                var e = panel.CardEntry(i);
                if (AtlasLog.IsDiscovered(e)) continue;
                tested++;
                ScrollTo(panel, i);
                var a = panel.CardAnimator(i);
                Check(tab + " " + e.id + ": locked art draws through the silhouette material",
                      AtlasLogUi.IsSilhouette(a.Image) && (a.Overlay == null || !a.Overlay.enabled || AtlasLogUi.IsSilhouette(a.Overlay)));
                bool flat = true;
                string why = "";
                for (int frame = 0, frames = tested <= 3 ? 3 : 1; frame < frames; frame++)
                {
                    var r = RenderArt(panel, new Graphic[] { a.Image, a.Overlay });
                    string w;
                    flat &= Flat(r, out w);
                    why += (frame > 0 ? " | " : "") + w;
                    Tick(panel, .25f);
                }
                Check(tab + " " + e.id + ": locked card renders one flat colour, no interior detail (" + why + ")", flat);
            }
            Check(tab + ": rendered some locked cards", tested > 0);
        }

        // Sanity: the same measurement sees the detail of a discovered card.
        panel.ShowCategory(AtlasLogCategory.Enemies);
        panel.SkipAnimations();
        int found = -1;
        for (int i = 0; i < panel.VisibleCards; i++) if (AtlasLog.IsDiscovered(panel.CardEntry(i))) { found = i; break; }
        if (found >= 0)
        {
            ScrollTo(panel, found);
            var a = panel.CardAnimator(found);
            Check("a discovered card uses the default material", !AtlasLogUi.IsSilhouette(a.Image));
            var r = RenderArt(panel, new Graphic[] { a.Image, a.Overlay });
            if (r.opaque <= 1 && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("GITHUB_ACTIONS")))
                Debug.Log("[CDX] SKIP a discovered card renders its full detail (blank pixel readback under CI software GL: " + r.colours + " colours over " + r.opaque + " px)");
            else
                Check("a discovered card renders its full detail (" + r.colours + " colours over " + r.opaque + " px)",
                  r.rendered && r.colours > 8);
        }

        // The locked detail view: the same silhouette, overlay included.
        panel.ShowCategory(AtlasLogCategory.Atoms);
        panel.SkipAnimations();
        panel.ShowDetail(AtlasLog.Find("atom_green"));
        panel.SkipAnimations();
        bool dflat = true;
        string dwhy = "";
        for (int frame = 0; frame < 3; frame++)
        {
            var r = RenderArt(panel, new Graphic[] { panel.DetailArt, panel.DetailAnimator.Overlay });
            string w;
            dflat &= Flat(r, out w);
            dwhy += (frame > 0 ? " | " : "") + w;
            Tick(panel, .25f);
        }
        Check("the locked detail view renders one flat colour (" + dwhy + ")", dflat);
        Check("the locked detail draws through the silhouette material",
              AtlasLogUi.IsSilhouette(panel.DetailArt) &&
              (panel.DetailAnimator.Overlay == null || !panel.DetailAnimator.Overlay.enabled || AtlasLogUi.IsSilhouette(panel.DetailAnimator.Overlay)));
        panel.ShowGrid();
        panel.SkipAnimations();

        CheckNearSolidSilhouette(panel);
    }

    // Regression: painted art often has a near-solid body (alpha 250, not
    // 255), a coloured interior and a soft low-alpha glow halo. Its locked
    // silhouette must still be one solid ink shape -- the body never lets
    // the backdrop through, and the halo doesn't smear into a grey fog.
    static void CheckNearSolidSilhouette(AtlasLogPanel panel)
    {
        const int S = 64;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int d = Mathf.Max(Mathf.Abs(x - S / 2), Mathf.Abs(y - S / 2));
                Color32 c = new Color32(0, 0, 0, 0);
                if (d < 20) c = (x / 4 + y / 4) % 2 == 0 ? new Color32(230, 40, 200, 250) : new Color32(40, 220, 240, 252);
                else if (d < 28) c = new Color32(255, 80, 220, 60);   // glow halo
                px[y * S + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(.5f, .5f), 100f);

        var go = new GameObject("~NearSolidSilhouette", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(panel.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(320f, 320f);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        AtlasLogUi.PaintArt(img, true);
        Canvas.ForceUpdateCanvases();

        var r = RenderArt(panel, new Graphic[] { img });
        string why;
        bool flat = Flat(r, out why);
        // The body is 40/64 of the quad's side; nearly all of it must be solid.
        Check("a near-solid body (alpha 250) renders a solid one-colour silhouette (" + why + ")",
              flat && r.opaque >= .8f * r.covered);

        UnityEngine.Object.DestroyImmediate(go);
        UnityEngine.Object.DestroyImmediate(sprite);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    // The drawing (and overlay) inside the art box at any angle it turns
    // to; a world's cover art fills the box instead (the round mask clips it).
    static bool ArtFits(AtlasLogAnimator a, RectTransform box)
    {
        var anim = a.Animation;
        if (anim == null || anim.fit == AtlasLogAnimation.FitMode.Stretch) return true;
        float side = Mathf.Min(box.rect.width, box.rect.height);
        bool ok = true;
        foreach (var g in new Graphic[] { a.Image, a.Overlay })
        {
            if (g == null || !g.enabled) continue;
            var rt = g.rectTransform;
            if (anim.fit == AtlasLogAnimation.FitMode.Cover)
            {
                ok &= rt.sizeDelta.x >= side - .5f && rt.sizeDelta.y >= side - .5f &&
                      Mathf.Abs(rt.anchoredPosition.y) <= (rt.sizeDelta.y - side) * .5f + .5f;
                continue;
            }
            Vector2 c = rt.anchoredPosition, h = rt.sizeDelta * .5f;
            if (anim.spinDegreesPerSecond != 0f)
                ok &= c.magnitude + h.magnitude <= side * .5f * Mathf.Sqrt(2f) + .5f && UnionDiagonalFits(anim, rt, side);
            else ok &= Mathf.Abs(c.x) + h.x <= side * .5f + .5f && Mathf.Abs(c.y) + h.y <= side * .5f + .5f;
        }
        if (!ok) Debug.Log("[CDX] art outside its box: " + anim.kind + " " + a.Image.rectTransform.sizeDelta + " in " + side);
        return ok;
    }

    // A turning drawing is scaled by its diagonal, so its circle fits the box.
    static bool UnionDiagonalFits(AtlasLogAnimation anim, RectTransform rt, float side)
    {
        var s = rt.GetComponent<Image>().sprite;
        if (s == null) return true;
        float scale = rt.sizeDelta.x / Mathf.Max(.0001f, s.bounds.size.x);
        float diag = new Vector2(anim.union.size.x, anim.union.size.y).magnitude * scale;
        return diag <= side + .5f;
    }

    // ---- helpers ----

    // True when the text, at the size best-fit would choose, shows every
    // character in its rect and that size is at least minSize.
    // Measured in canvas units (scale factor 1), the way best fit sizes it:
    // the largest size from the max down whose wrapped height fits the rect
    // and whose longest word fits a line. Passes when that size is >= minSize.
    static bool FitsAt(Text t, int minSize)
    {
        var rect = t.rectTransform.rect.size;
        if (rect.x <= 0f || rect.y <= 0f) return false;
        int max = t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize;
        int min = t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize;
        int chosen = -1;
        for (int size = max; size >= min; size--)
        {
            if (Fits(t, size, rect)) { chosen = size; break; }
        }
        bool ok = chosen >= minSize;
        if (!ok) Debug.Log("[CDX] '" + t.text.Replace("\n", " ") + "' does not fit at >= " + minSize + " in " + rect);
        return ok;
    }

    static bool Fits(Text t, int size, Vector2 rect)
    {
        var gen = new TextGenerator();
        var s = Settings(t, size, new Vector2(rect.x, 100000f));
        if (t.horizontalOverflow == HorizontalWrapMode.Overflow)
        {
            var one = Settings(t, size, new Vector2(100000f, 100000f));
            one.horizontalOverflow = HorizontalWrapMode.Overflow;
            return gen.GetPreferredWidth(t.text, one) <= rect.x + .5f && gen.GetPreferredHeight(t.text, one) <= rect.y + .5f;
        }
        if (gen.GetPreferredHeight(t.text, s) > rect.y + .5f) return false;
        var word = Settings(t, size, new Vector2(100000f, 100000f));
        word.horizontalOverflow = HorizontalWrapMode.Overflow;
        foreach (string w in t.text.Split(' ', '\n'))
            if (w.Length > 0 && gen.GetPreferredWidth(w, word) > rect.x + .5f) return false;
        return true;
    }

    static TextGenerationSettings Settings(Text t, int size, Vector2 extents)
    {
        var s = t.GetGenerationSettings(extents);
        s.scaleFactor = 1f;
        s.resizeTextForBestFit = false;
        s.fontSize = size;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        s.generateOutOfBounds = true;
        return s;
    }

    // Content hash of an image file on disk.
    static string Hash(string assetPath)
    {
        using (var md5 = System.Security.Cryptography.MD5.Create())
            return BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(assetPath)));
    }

    static int CapacityWorlds() { return AtlasLog.CapacityIn(AtlasLogCategory.Worlds); }

    static int CountIn(AtlasLogCategory c)
    {
        int total;
        AtlasLog.DiscoveredIn(c, out total);
        return total;
    }

    static int SentenceCount(string s)
    {
        return Regex.Matches(s, @"[.!?](\s|$)").Count;
    }

    static GameObject Find(GameObject[] all, string name)
    {
        foreach (var go in all) if (go != null && go.name == name) return go;
        return null;
    }

    static Rect CanvasRect(RectTransform rt)
    {
        return new Rect(rt.anchoredPosition - rt.sizeDelta * .5f, rt.sizeDelta);
    }

    static Rect PanelSpace(RectTransform panel, RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector2 min = panel.InverseTransformPoint(corners[0]);
        Vector2 max = panel.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    static void CheckMirageMineStill()
    {
        var sprite = AtlasLogCatalogue.StillArtFor(AtlasLogCatalogue.MirageMineId);
        Check("Mirage Mine has its own atlas log still (desert_mine_codex)", sprite != null && sprite.texture.width == 314 && sprite.texture.height == 314);
        var entry = AtlasLog.Find(AtlasLogCatalogue.MirageMineId);
        Check("Mirage Mine entry uses the still, not the dormant frame", entry != null && entry.Sprite == sprite);
        var anim = AtlasLogAnimations.For(entry);
        Check("Mirage Mine's arming tell ends on the firing still", anim != null && anim.HasTell && Array.IndexOf(anim.tells[0], sprite) == anim.tells[0].Length - 1);
    }

    static Rect Inset(Rect r, float by) { return Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by); }

    static bool Contains(Rect outer, Rect inner)
    {
        return inner.xMin >= outer.xMin - .01f && inner.xMax <= outer.xMax + .01f &&
               inner.yMin >= outer.yMin - .01f && inner.yMax <= outer.yMax + .01f;
    }
}
