using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The score board's STATUS strip (ScoreHud.Status) against its frame's own PIXELS (user, 2026-12-13: "nothing may clip";
// the pause icon's orbs had touched the bottom bezel's centre connector). Every icon's DRAWN part (its art's padding
// trimmed: ScoreHud.DrawnShare) and every count's glyphs sit on the frame's flat inside colour -- no bezel piece, corner
// bracket, connector or snow -- with Margin units to spare on every side, and no two of them (the LOOP badge included)
// touch. The LOOP badge on the strip's row is held to the same clearance. The frame is read from its PNG and mapped through its nine-slice, so this checks the art as drawn, not
// HudSkin.BoardClearPx (ScoreHudStatusTest checks that table against the same PNGs).
//
// Run by ScreenFit's BandChecks on every device (ResponsiveLayoutTest), once per device for every world, with the widest
// content: 3-digit hearts, pauses and drones, the ULT lamp and a 3-digit LOOP badge. The strip is never under
// ScoreHud.MinStripScale (the board widens, else the LOOP badge moves under it: ScoreHud.SizeBoard); a badge under the
// board sits fully under the frame's painted bottom edge. The rig's own callback checks the widened board's placement.
public static class StatusStripClear
{
    public const float Margin = 2f;     // units (the strip keeps ScoreHud.ClearMargin, 3)
    public const float Step = .5f;      // sampling step, units (a frame px is half a unit)
    public const int Tolerance = 20;    // per channel, from the inside's own colour (the frame's centre pixel)

    sealed class Mask { public bool[] inside; public int w, h; }
    static readonly Dictionary<string, Mask> masks = new Dictionary<string, Mask>();

    public static string LastSummary;   // the last device's CheckWorstCase summary (BandChecks), for ScoreHudStatusTest
    public static int LastProblems;
    public static float LastMinScale, LastMaxExtra;
    public static bool LastLoopUnder;
    public static float LastNormalWidth, LastRestoredWidth;   // the board's width before the worst case and after it

    public struct Part { public string name; public Rect rect; public bool strip; }

    // The frame PNG's inside: pixels within Tolerance of its centre pixel (the flat inside colour, alpha included).
    static Mask MaskFor(Sprite s)
    {
        if (s == null || s.texture == null) return null;
        string path = AssetDatabase.GetAssetPath(s.texture);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        if (masks.TryGetValue(path, out var m)) return m;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
            var px = tex.GetPixels32();
            m = new Mask { w = tex.width, h = tex.height, inside = new bool[px.Length] };
            var c = px[(tex.height / 2) * tex.width + tex.width / 2];
            for (int i = 0; i < px.Length; i++)
            {
                var p = px[i];
                m.inside[i] = Mathf.Abs(p.r - c.r) <= Tolerance && Mathf.Abs(p.g - c.g) <= Tolerance && Mathf.Abs(p.b - c.b) <= Tolerance && Mathf.Abs(p.a - c.a) <= Tolerance;
            }
            masks[path] = m;
            return m;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    // Is this rectangle of sprite px (from the sprite rect's bottom-left) all inside? (ScoreHudStatusTest: the table.)
    public static bool PxRectInside(Sprite s, float x0, float y0, float x1, float y1, out string why)
    {
        why = null;
        var m = MaskFor(s);
        if (m == null) { why = "no readable PNG"; return false; }
        for (int y = Mathf.FloorToInt(y0); y < Mathf.CeilToInt(y1); y++)
            for (int x = Mathf.FloorToInt(x0); x < Mathf.CeilToInt(x1); x++)
                if (!InsideAt(s, m, x, y)) { why = "frame art at px (" + x + ", " + y + ")"; return false; }
        return true;
    }

    static bool InsideAt(Sprite s, Mask m, float px, float py)
    {
        int ix = Mathf.FloorToInt(s.rect.x + px), iy = Mathf.FloorToInt(s.rect.y + py);
        if (ix < 0 || iy < 0 || ix >= m.w || iy >= m.h) return false;
        return m.inside[iy * m.w + ix];
    }

    // A frame-local coordinate (units from the near edge) -> sprite px from that edge: the inverse of ScoreHud.SliceUnits.
    static float ToPx(float u, float near, float far, float native, float size, float ppu)
    {
        if (near + far <= 0f) return size > 0f ? u * native / size : 0f;
        float borders = (near + far) / ppu;
        if (size < borders)
        {
            float k = size / borders;
            return u <= near / ppu * k ? u / k * ppu : native - (size - u) / k * ppu;
        }
        if (u <= near / ppu) return u * ppu;
        if (u >= size - far / ppu) return native - (size - u) * ppu;
        return near + (u - near / ppu) * (native - near - far) / (size - borders);
    }

    // Is this frame-local rect on the frame's inside, every Step? Out: where it is not.
    public static bool OnInside(Image frame, Rect r, out string why)
    {
        why = null;
        var s = frame.sprite;
        var m = MaskFor(s);
        if (m == null) { why = "no readable frame PNG"; return false; }
        Rect fr = frame.rectTransform.rect;
        float ppu = Mathf.Max(.0001f, frame.pixelsPerUnit * frame.pixelsPerUnitMultiplier);
        Vector4 b = frame.type == Image.Type.Sliced ? s.border : Vector4.zero;
        int nx = Mathf.Max(1, Mathf.CeilToInt(r.width / Step)), ny = Mathf.Max(1, Mathf.CeilToInt(r.height / Step));
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, i / (float)nx) - fr.xMin, y = Mathf.Lerp(r.yMin, r.yMax, j / (float)ny) - fr.yMin;
                if (x < 0f || y < 0f || x > fr.width || y > fr.height) { why = "outside the frame at (" + x.ToString("0.0") + ", " + y.ToString("0.0") + ")"; return false; }
                float px = ToPx(x, b.x, b.z, s.rect.width, fr.width, ppu), py = ToPx(y, b.y, b.w, s.rect.height, fr.height, ppu);
                if (!InsideAt(s, m, Mathf.Min(px, s.rect.width - .01f), Mathf.Min(py, s.rect.height - .01f)))
                {
                    why = "on the frame art at (" + x.ToString("0.0") + ", " + y.ToString("0.0") + ") units = px (" + px.ToString("0") + ", " + py.ToString("0") + ")";
                    return false;
                }
            }
        return true;
    }

    // Every strip element's DRAWN rect, and the LOOP badge's glyphs, in `space`'s local units.
    public static List<Part> Parts(ScoreHud hud, RectTransform space)
    {
        var parts = new List<Part>();
        void Icon(string name, Image img)
        {
            if (img == null || img.sprite == null || !img.isActiveAndEnabled) return;
            Rect r = img.rectTransform.rect, share = ScoreHud.DrawnShare(img.sprite);
            var drawn = new Rect(r.x + share.x * r.width, r.y + share.y * r.height, share.width * r.width, share.height * r.height);
            parts.Add(new Part { name = name, rect = Into(img.rectTransform, drawn, space), strip = true });
        }
        void Glyphs(string name, Text t, bool strip)
        {
            if (t == null || !t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text)) return;
            if (Glyph(t, out Rect g)) parts.Add(new Part { name = name + " \"" + t.text + "\"", rect = Into(t.rectTransform, g, space), strip = strip });
        }
        Icon("heart icon", hud.HeartsIcon);
        Glyphs("hearts count", hud.HeartsText, true);
        Icon("pause icon", hud.PausesIcon);
        Glyphs("pauses count", hud.PausesText, true);
        Icon("drone icon", hud.DronesIcon);
        Glyphs("drones count", hud.DronesText, true);
        Glyphs("ULT lamp", hud.UltimateLamp, true);
        Glyphs("LOOP badge", hud.LoopBadge, false);
        return parts;
    }

    static readonly TextGenerator generator = new TextGenerator();

    // A Text's glyph quads' extent, its local units (as ScreenFitRig.MeasureText).
    static bool Glyph(Text t, out Rect glyphs)
    {
        glyphs = default(Rect);
        if (t.font == null) return false;
        var settings = t.GetGenerationSettings(t.rectTransform.rect.size);
        generator.Invalidate();
        generator.PopulateWithErrors(t.text, settings, t.gameObject);
        float unitsPerPixel = 1f / Mathf.Max(t.pixelsPerUnit, .0001f);
        var verts = generator.verts;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i + 3 < verts.Count; i += 4)
        {
            Vector3 a = verts[i].position, c = verts[i + 2].position;
            if (Mathf.Approximately(a.x, c.x) || Mathf.Approximately(a.y, c.y)) continue;
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = verts[i + k].position * unitsPerPixel;
                x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
            }
        }
        if (x0 > x1) return false;
        glyphs = Rect.MinMaxRect(x0, y0, x1, y1);
        return true;
    }

    static Rect Into(RectTransform from, Rect r, RectTransform to)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var p in new[] { new Vector3(r.xMin, r.yMin), new Vector3(r.xMax, r.yMin), new Vector3(r.xMin, r.yMax), new Vector3(r.xMax, r.yMax) })
        {
            Vector3 q = to.InverseTransformPoint(from.TransformPoint(p));
            x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y);
        }
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    static Image FrameOf(ScoreHud hud)
    {
        var panel = hud != null ? hud.BoardPanel : null;
        var child = panel != null ? panel.Find(HudStyler.SkinFrameName) : null;
        var frame = child != null ? child.GetComponent<Image>() : null;
        return frame != null && frame.sprite != null ? frame : null;
    }

    // The checks, as they stand: each problem as one line. `clearance` is the smallest gap (units) between a strip part
    // and the frame's art (probed up to 8 units out), and `gap` the smallest between two parts.
    public static List<string> Check(ScoreHud hud, out float clearance, out float gap)
    {
        var problems = new List<string>();
        clearance = gap = float.MaxValue;
        var frame = FrameOf(hud);
        if (frame == null) { problems.Add("no board frame art to check against"); return problems; }
        var parts = Parts(hud, frame.rectTransform);
        if (parts.Count < 7) problems.Add("only " + parts.Count + " parts drawn (expected 3 icons, 3 counts, ULT and LOOP)");
        foreach (var p in parts)
        {
            if (!p.strip && hud.LoopUnderBoard) continue;   // (the badge under the board: checked below)
            Rect grown = Rect.MinMaxRect(p.rect.xMin - Margin, p.rect.yMin - Margin, p.rect.xMax + Margin, p.rect.yMax + Margin);
            if (!OnInside(frame, grown, out string why)) problems.Add(p.name + " " + Fmt(p.rect) + " is within " + Margin + " units of the frame art: " + why);
            float c = 0f;
            while (c < 8f && OnInside(frame, Rect.MinMaxRect(p.rect.xMin - c - .25f, p.rect.yMin - c - .25f, p.rect.xMax + c + .25f, p.rect.yMax + c + .25f), out _)) c += .25f;
            clearance = Mathf.Min(clearance, c);
        }
        float k = hud.StatusStrip.localScale.x;
        if (k < ScoreHud.MinStripScale - .001f) problems.Add("the strip is drawn at x" + k.ToString("0.00") + ", under x" + ScoreHud.MinStripScale.ToString("0.0") +
                                                          " (board +" + hud.BoardExtra.ToString("0.0") + ", free " + hud.BoardFree.ToString("0.0") + ", LOOP " + (hud.LoopUnderBoard ? "under" : "on the row") +
                                                          ", room " + hud.StripRoom.ToString("0.0") + ", strip " + hud.StripRight.ToString("0.0") + " of " + hud.StatusStrip.rect.width.ToString("0.0") +
                                                          ", row " + ((RectTransform)hud.StatusStrip.parent).rect.width.ToString("0.0") + ")");
        if (hud.LoopUnderBoard)
            foreach (var p in parts)
            {
                if (p.strip) continue;
                float bottom = ScoreHud.FrameBottom(hud.BoardPanel, frame.rectTransform);
                if (p.rect.yMax > bottom - .5f) problems.Add(p.name + " under the board " + Fmt(p.rect) + " reaches the frame's painted bottom edge (" + bottom.ToString("0.0") + ")");
            }
        for (int i = 0; i < parts.Count; i++)
            for (int j = i + 1; j < parts.Count; j++)
            {
                Rect a = parts[i].rect, b = parts[j].rect;
                float dx = Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax), dy = Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax);
                float d = Mathf.Max(dx, dy);
                gap = Mathf.Min(gap, d);
                if (d < .5f) problems.Add(parts[i].name + " " + Fmt(a) + " touches " + parts[j].name + " " + Fmt(b));
            }
        return problems;
    }

    static string Fmt(Rect r) { return "(" + r.xMin.ToString("0.0") + ".." + r.xMax.ToString("0.0") + ", " + r.yMin.ToString("0.0") + ".." + r.yMax.ToString("0.0") + ")"; }

    // The widest content, every world's frame, then everything put back. Each problem: "world N: ...".
    // `place`: the caller puts the read-out where the device would (and sets hud.BoardFree); `placed`: its own checks of
    // that placement (the widened board inside the safe area, clear of the quick actions and the boosters).
    public static List<string> CheckWorstCase(ScoreHud hud, RectTransform panel, out string summary,
                                              System.Action place = null, System.Func<List<string>> placed = null)
    {
        var problems = new List<string>();
        summary = "";
        if (hud == null || panel == null || hud.StatusStrip == null) { problems.Add("no STATUS strip"); return problems; }
        int maxWas = collisionDetection.MAXLIFE, lifeWas = collisionDetection.lifeCounter, pausesWas = score.pauseCounter;
        var dronesWas = ScoreHud.DronesSource;
        var lampWas = ScoreHud.LampShownSource;
        string loopWas = hud.LoopBadge != null ? hud.LoopBadge.text : null;
        bool hadWorld = PlayerPrefs.HasKey(WorldManager.PrefsCurrentWorld);
        int worldWas = PlayerPrefs.GetInt(WorldManager.PrefsCurrentWorld, 0);
        float minClear = float.MaxValue, minGap = float.MaxValue, minBand = float.MaxValue, minScale = float.MaxValue, maxExtra = 0f;
        bool anyUnder = false;
        LastNormalWidth = panel.rect.width;
        try
        {
            collisionDetection.MAXLIFE = 999; collisionDetection.lifeCounter = 0;
            score.pauseCounter = 999;
            ScoreHud.DronesSource = () => 999;
            ScoreHud.LampShownSource = () => true;
            if (hud.LoopBadge != null) hud.LoopBadge.text = ScoreHud.LoopBadgeLabel(998);
            for (int w = 0; w < HudSkin.WorldCount; w++)
            {
                PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, w);
                if (HudSkin.CurrentWorld != w) { problems.Add("world " + w + ": could not switch the board to it (a run's world is pinned)"); continue; }
                Settle(hud, panel, place);
                var found = Check(hud, out float c, out float g);
                if (placed != null) found.AddRange(placed());
                foreach (var p in found) problems.Add("world " + w + ": " + p);
                minClear = Mathf.Min(minClear, c); minGap = Mathf.Min(minGap, g);
                minBand = Mathf.Min(minBand, hud.StripBand); minScale = Mathf.Min(minScale, hud.StatusStrip.localScale.x);
                maxExtra = Mathf.Max(maxExtra, hud.BoardExtra); anyUnder |= hud.LoopUnderBoard;
            }
            summary = "\"" + hud.HeartsText.text + "\" \"" + hud.PausesText.text + "\" \"" + hud.DronesText.text + "\" ULT, \"" + (hud.LoopBadge != null ? hud.LoopBadge.text : "") +
                      "\": nearest frame art " + minClear.ToString("0.00") + " units, nearest neighbour " + minGap.ToString("0.0") + ", band " + minBand.ToString("0.0") +
                      " (pause icon " + ScoreHud.PauseIconFor(minBand).ToString("0.0") + "), strip x" + minScale.ToString("0.00") +
                      ", board +" + maxExtra.ToString("0") + " wide (free " + hud.BoardFree.ToString("0") + "), LOOP " + (anyUnder ? "under the board" : "on the strip's row");
            LastMinScale = minScale; LastMaxExtra = maxExtra; LastLoopUnder = anyUnder;
        }
        finally
        {
            collisionDetection.MAXLIFE = maxWas; collisionDetection.lifeCounter = lifeWas; score.pauseCounter = pausesWas;
            ScoreHud.DronesSource = dronesWas;
            ScoreHud.LampShownSource = lampWas;
            if (hud.LoopBadge != null) hud.LoopBadge.text = loopWas;
            if (hadWorld) PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, worldWas); else PlayerPrefs.DeleteKey(WorldManager.PrefsCurrentWorld);
            Settle(hud, panel, place);
            LastRestoredWidth = panel.rect.width;
        }
        return problems;
    }

    // Restyle the frame for the current world, lay out, tick (the changes punch at -1000: at rest by now).
    static void Settle(ScoreHud hud, RectTransform panel, System.Action place)
    {
        HudStyler.StylePanel(panel);
        place?.Invoke();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        hud.TickStatus(-1000f);
        for (int i = 0; i < 3; i++)   // the board widens, lays out, the strip re-places in it
        {
            hud.TickStatus(Time.unscaledTime);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        }
        hud.TickStatus(Time.unscaledTime);
        place?.Invoke();
        Canvas.ForceUpdateCanvases();
    }
}
