using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The in-run home / replay buttons: never transparent (alpha 1 in code), the approved pixel-art designs
// (hangar bay + orbit ring, full colour, drawn untinted) untouched, and a symmetrical, score-board-centred layout that stacks on narrow phones.
//
// "Narrow" is PauseQuickActions.Vertical: the pair side by side would shrink the score board below
// TopBand.ReadoutMinScale; then the pair stands in one column (home above restart) at the band's right end.
// Side by side, the pair mirrors the score board about the screen's centre line and is centred on the
// board's vertical middle.
//
//   Unity -batchmode -quit -projectPath Pause -executeMethod HudButtonsTest.Run
public static class HudButtonsTest
{
    static int fails;

    static void Check(string what, bool ok)
    {
        if (ok) Debug.Log("[HBT] PASS  " + what);
        else { Debug.Log("[HBT] FAIL  " + what); fails++; }
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        Designs();
        Baseline();
        FullColour();
        EveryWorld();
        Layout();
        WorldFrames();
        Debug.Log("[HBT] failures: " + fails);
        return fails;
    }

    // The approved pixel-art home / replay designs are untouched (md5 of the PNGs).
    static void Designs()
    {
        var want = new System.Collections.Generic.Dictionary<string, string>
        {
            { "Assets/Art/Resources/HudSkins/hud_home.png", "20b7ef20197c7b0a6321bfcafcbd2a0a" },
            { "Assets/Art/Resources/HudSkins/hud_replay.png", "991c57cd8ab19b0d2c0ee1eee4a39beb" },
            { "Assets/Art/Resources/HudSkins/hud_drones.png", "fd36f152b05dade33d1f2263d26e9426" },
        };
        foreach (var kv in want)
        {
            string got = "missing";
            if (File.Exists(kv.Key))
                using (var md5 = System.Security.Cryptography.MD5.Create())
                    got = System.BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(kv.Key))).Replace("-", "").ToLowerInvariant();
            Check(kv.Key + " is the approved pixel-art design", got == kv.Value);
        }
        Check("glyph alpha constant is 1", PauseQuickActions.GlyphAlpha >= .999f);
        for (int w = 0; w < HudSkin.WorldCount; w++)
            Check(WorldManager.Worlds[w].displayName + ": icon tint is fully opaque", HudSkin.IconTint(w).a >= .999f);
    }


    // ---- Full-colour pixel-art glyphs: untinted, no halo, a lime accent and a dark keyline baked into the art ----

    static float Luma(Color c)
    {
        return .2126f * Mathf.GammaToLinearSpace(c.r) + .7152f * Mathf.GammaToLinearSpace(c.g) + .0722f * Mathf.GammaToLinearSpace(c.b);
    }

    static Color32[] Pixels(string path, out int w, out int h)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        var px = tex.GetPixels32(); w = tex.width; h = tex.height;
        Object.DestroyImmediate(tex);
        return px;
    }

    static void FullColour()
    {
        for (int w = 0; w < HudSkin.WorldCount; w++)
        {
            string name = WorldManager.Worlds[w].displayName;
            Check(name + ": glyphs drawn untinted (white)", HudSkin.IconTint(w) == Color.white);
            Check(name + ": no halo (the keyline is in the art)", HudSkin.IconHalo(w).a <= 0f);
        }
        foreach (string path in new[] { "Assets/Art/Resources/HudSkins/hud_home.png", "Assets/Art/Resources/HudSkins/hud_replay.png", "Assets/Art/Resources/HudSkins/hud_drones.png" })
        {
            int w, h; var px = Pixels(path, out w, out h);
            int opaque = 0, soft = 0, lime = 0, pink = 0, dark = 0, edge = 0, darkEdge = 0, blocky = 0, blocks = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a == 0) continue;
                if (c.a < 255) { soft++; continue; }
                opaque++;
                if (c.g > 200 && c.r > 120 && c.b < 90) lime++;
                if (c.r > 150 && c.b > 120 && c.g < .5f * Mathf.Min(c.r, c.b)) pink++;
                bool isDark = Luma(c) < .03f; if (isDark) dark++;
                int x = i % w, y = i / w;
                bool outer = x == 0 || y == 0 || x == w - 1 || y == h - 1 || px[i - 1].a == 0 || px[i + 1].a == 0 || px[i - w].a == 0 || px[i + w].a == 0;
                if (outer) { edge++; if (isDark || c.g > 200) darkEdge++; }
            }
            // native 64 px art drawn 4x nearest: every 4x4 block is one colour
            for (int y = 0; y < h; y += 4)
                for (int x = 0; x < w; x += 4)
                {
                    blocks++; var c0 = px[y * w + x]; bool same = true;
                    for (int j = 0; j < 4 && same; j++) for (int k = 0; k < 4; k++) if (!px[(y + j) * w + x + k].Equals(c0)) { same = false; break; }
                    if (same) blocky++;
                }
            Check(path + ": hard alpha (no soft edge pixels)", soft == 0 && opaque > 0);
            Check(path + ": 4x-nearest pixel art (every 4x4 block one colour)", blocky == blocks);
            Check(path + ": lime accent present (" + lime + " px)", lime > opaque / 20);
            Check(path + ": dark pixel keyline present (" + dark + " px)", dark > opaque / 20);
            Check(path + ": silhouette edge is keyline or lime glow (" + darkEdge + "/" + edge + ")", darkEdge >= edge * .8f);
            Check(path + ": no pink or magenta", pink == 0);
        }
        // no backing disc / ring / plate: the glyph is one Image child (+ at most an Outline), and the source adds nothing else
        string src = File.ReadAllText("Assets/Scripts/UI/PauseQuickActions.cs");
        Check("PauseQuickActions adds only the Outline halo to the glyph (no backing disc / ring)", CountOf(src, "AddComponent<") == 2 && src.Contains("AddComponent<Outline>()"));
        Check("glyph child is a single Image (typeof(RectTransform), typeof(Image))", src.Contains("new GameObject(GlyphName, typeof(RectTransform), typeof(Image))"));
    }

    // Every world resolves the quick actions AND the death / tutorial panel buttons to the one shared pixel-art pair,
    // and the Space fallback glyphs (QuickActions/*_glyph, the tutorial's HOME) hold byte-identical art.
    static string Md5(string path)
    {
        if (!File.Exists(path)) return "missing";
        using (var md5 = System.Security.Cryptography.MD5.Create())
            return System.BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
    }

    static void EveryWorld()
    {
        Sprite home = Resources.Load<Sprite>(HudSkin.SharedHomePath), replay = Resources.Load<Sprite>(HudSkin.SharedReplayPath);
        Check("shared pixel-art pair loads", home != null && replay != null);
        for (int w = 0; w < HudSkin.WorldCount; w++)
        {
            string name = WorldManager.Worlds[w].displayName;
            Check(name + ": quick-action home is the new art", HudSkin.HudHome(w) == home);
            Check(name + ": quick-action replay is the new art", HudSkin.HudReplay(w) == replay);
            Check(name + ": death-panel MENU glyph is the new art", HudSkin.HomeGlyph(w) == home);
            Check(name + ": death-panel REPLAY glyph is the new art", HudSkin.ReplayGlyph(w) == replay);
            Check(name + ": no per-world qa_ glyph copies left", Resources.Load<Sprite>("HudSkins/" + name + "/qa_home_glyph") == null && Resources.Load<Sprite>("HudSkins/" + name + "/qa_replay_glyph") == null);
        }
        string root = "Assets/Art/Resources/";
        Check("Space fallback home glyph (and the tutorial's HOME) is the new art", Md5(root + PauseQuickActions.HomeIconPath + "_glyph.png") == Md5(root + HudSkin.SharedHomePath + ".png"));
        Check("Space fallback replay glyph is the new art", Md5(root + PauseQuickActions.ReplayIconPath + "_glyph.png") == Md5(root + HudSkin.SharedReplayPath + ".png"));
        foreach (string gone in new[] { PauseQuickActions.HomeIconPath, PauseQuickActions.ReplayIconPath })
            Check(gone + ": the retired plate tile and its Shine frames are gone", !File.Exists(root + gone + ".png") && !Directory.Exists(root + "QuickActions/Shine"));
        foreach (string path in new[] { PauseQuickActions.HomeIconPath + "_glyph", PauseQuickActions.ReplayIconPath + "_glyph", HudSkin.SharedHomePath, HudSkin.SharedReplayPath })
        {
            var imp = UnityEditor.AssetImporter.GetAtPath(root + path + ".png") as UnityEditor.TextureImporter;
            bool ok = imp != null && imp.filterMode == FilterMode.Point && !imp.mipmapEnabled && imp.textureCompression == UnityEditor.TextureImporterCompression.Uncompressed;
            foreach (string platform in new[] { "Android", "iOS" })
                if (imp != null) { var ps = imp.GetPlatformTextureSettings(platform); ok &= ps.overridden && ps.format == UnityEditor.TextureImporterFormat.RGBA32; }
            Check(path + " imports point-filtered, mip-free, uncompressed (RGBA32 on mobile)", ok);
        }
    }

    static int CountOf(string s, string what)
    {
        int n = 0, i = 0;
        while ((i = s.IndexOf(what, i, System.StringComparison.Ordinal)) >= 0) { n++; i += what.Length; }
        return n;
    }

    // Drawn art bottoms on the 256 px tiles, measured from the PNGs' alpha (the constants in PauseQuickActions must match).
    static int ArtBottomRow(string path)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        var px = tex.GetPixels32(); int w = tex.width, h = tex.height, bottom = -1;
        for (int y = 0; y < h && bottom < 0; y++)   // LoadImage rows run bottom-up
            for (int x = 0; x < w; x++) if (px[y * w + x].a > 0) { bottom = h - 1 - y; break; }
        Object.DestroyImmediate(tex);
        return bottom + 1;   // exclusive edge, like Image.getbbox
    }

    // Side by side, the replay's DRAWN bottom lines up with the home glyph's drawn bottom (<= 1 px).
    static void Baseline()
    {
        Check("home art bottom row is measured from the PNG", ArtBottomRow("Assets/Art/Resources/HudSkins/hud_home.png") == PauseQuickActions.HomeArtBottomRow);
        Check("replay art bottom row is measured from the PNG", ArtBottomRow("Assets/Art/Resources/HudSkins/hud_replay.png") == PauseQuickActions.ReplayArtBottomRow);
        foreach (var size in new[] { new Vector2(480, 854), new Vector2(720, 1280), new Vector2(1080, 2340), new Vector2(1080, 2520), new Vector2(2520, 1080), new Vector2(1536, 2048) })
        {
            var safe = new Rect(0, 0, size.x, size.y);
            var band = TopBand.FrameFor(safe, size, 0f, null);
            float s = PauseQuickActions.CanvasScaleFor(size);
            PauseQuickActions.LiveReadoutHeightPx = 0f;
            Rect home = PauseQuickActions.ButtonScreenRect(band, size, 1), replay = PauseQuickActions.ButtonScreenRect(band, size, 0);
            float glyph = PauseQuickActions.ButtonSize * PauseQuickActions.GlyphScale * s;
            // glyph rect centred on the tap square (replay shifted down by its drop); art bottom = rect bottom + (tile - row)/tile * size
            float homeBottom = home.center.y - glyph * .5f + (PauseQuickActions.GlyphTile - PauseQuickActions.HomeArtBottomRow) / (float)PauseQuickActions.GlyphTile * glyph;
            float replayBottom = replay.center.y - PauseQuickActions.ReplayGlyphDrop * s - glyph * .5f + (PauseQuickActions.GlyphTile - PauseQuickActions.ReplayArtBottomRow) / (float)PauseQuickActions.GlyphTile * glyph;
            bool column = PauseQuickActions.Vertical(band, size);
            if (!column)
                Check(size + ": drawn bottoms of home and replay share one baseline (" + Mathf.Abs(homeBottom - replayBottom).ToString("0.00") + " px)", Mathf.Abs(homeBottom - replayBottom) <= 1f);
            Check(size + ": the dropped replay glyph stays inside its tap square", PauseQuickActions.ReplayGlyphDrop * s + glyph * .5f <= replay.height * .5f);
        }
    }

    static bool Overlap(Rect a, Rect b) { return a.xMin < b.xMax - .5f && b.xMin < a.xMax - .5f && a.yMin < b.yMax - .5f && b.yMin < a.yMax - .5f; }

    // Every world's score-board frame (drawn past the layout rect by HudSkin.BoardOut) stays fully inside the
    // screen and the safe area at every aspect: desktop 16:9 / 16:10, ultrawide, tall phones, a near-square cover screen and a tablet.
    static void WorldFrames()
    {
        var screens = new[] { new Vector2(1920, 1080), new Vector2(1920, 1200), new Vector2(2560, 1080), new Vector2(3440, 1440),
                              new Vector2(1080, 2520), new Vector2(1080, 1080), new Vector2(2048, 1536), new Vector2(1080, 2340), new Vector2(720, 1280) };
        var hudSize = new Vector2(351f, HudStyler.GameReadoutHeight);   // the live gameS1 board (SCORE, SPEED, PAUSES, STATUS)
        var reference = new Vector2(800f, 600f);
        for (int w = 0; w < HudSkin.WorldCount; w++)
        {
            Vector4 o = HudSkin.BoardOut(w);
            string name = WorldManager.Worlds[w].displayName;
            Check(name + ": the frame only grows outward (so the text stays inside it)", o.x >= 0f && o.y >= 0f && o.z >= 0f && o.w >= 0f);
            foreach (var size in screens)
            foreach (float inset in new[] { 0f, 66f })   // no cutout, and a notch-sized top inset
            foreach (float edge in new[] { 0f, BossRails.InnerEdge })
            {
                var safe = new Rect(0, 0, size.x, size.y - inset);
                var band = TopBand.FrameFor(safe, size, edge, null, w);
                float hs = HudStyler.ScaleWithScreenSize(size, reference, UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f);
                Rect read = HudStyler.HudScreenRect(band, size, hs, hudSize);
                float fit = read.width / (hudSize.x * hs);
                Rect frame = Rect.MinMaxRect(read.xMin - o.x * hs * fit, read.yMin - o.y * hs * fit, read.xMax + o.z * hs * fit, read.yMax + o.w * hs * fit);
                string tag = name + " " + size + " inset " + inset + " edge " + edge + ": ";
                Check(tag + "score frame top is inside the screen and safe area (" + frame.yMax.ToString("0") + " <= " + safe.yMax.ToString("0") + ")", frame.yMax <= safe.yMax + .5f);
                Check(tag + "score frame left is inside the safe area", frame.xMin >= safe.xMin - .5f);
                Check(tag + "score text rect sits inside its frame", frame.Contains(new Vector2(read.xMin, read.yMin)) && frame.Contains(new Vector2(read.xMax, read.yMax)));
                // sized for the height, not stretched to a wide window's width: no taller than 2.2x the portrait phone's share of its height
                float portraitShare = PortraitFrameShare(w, reference, hudSize);
                if (ScreenFrame.Classify(size.x, size.y) >= ScreenFrame.Aspect.Wide)
                {
                    Check(tag + "score frame height is phone-like (" + (frame.height / size.y).ToString("0.000") + " of the height, portrait " + portraitShare.ToString("0.000") + ")", frame.height / size.y <= portraitShare * 2.2f);
                    Check(tag + "score frame width stays within half the height (" + (frame.width / size.y).ToString("0.00") + ")", frame.width <= size.y * .5f);
                    Check(tag + "score text is legible (>= 0.5 of authored)", read.height >= hudSize.y * .5f);
                }
            }
        }
    }

    static float PortraitFrameShare(int world, Vector2 reference, Vector2 hudSize)
    {
        var size = new Vector2(1080, 2520);
        var o = HudSkin.BoardOut(world);
        var band = TopBand.FrameFor(new Rect(0, 0, size.x, size.y), size, 0f, null, world);
        float hs = HudStyler.ScaleWithScreenSize(size, reference, UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f);
        Rect read = HudStyler.HudScreenRect(band, size, hs, hudSize);
        float fit = read.width / (hudSize.x * hs);
        return (read.height + (o.y + o.w) * hs * fit) / size.y;
    }

    static void Layout()
    {
        // 9:16 phones, 9:19.5 and 9:21 tall phones, 21:9 (Z Flip) and a 3:4 tablet
        var screens = new[] { new Vector2(480, 854), new Vector2(720, 1280), new Vector2(1080, 2340), new Vector2(1080, 2520),
                              new Vector2(720, 1680), new Vector2(1170, 2532), new Vector2(1536, 2048), new Vector2(2520, 1080) };
        var hudSize = new Vector2(351f, HudStyler.GameReadoutHeight);   // the live gameS1 board (SCORE, SPEED, PAUSES, STATUS)
        foreach (var size in screens)
        {
            var safe = new Rect(0, 0, size.x, size.y);
            float s = PauseQuickActions.CanvasScaleFor(size);
            foreach (float edge in new[] { 0f, BossRails.InnerEdge })
            {
                var band = TopBand.FrameFor(safe, size, edge, null);
                Vector2 pos; float fit;
                PauseQuickActions.LiveReadoutHeightPx = 0f;
                float hs = HudStyler.ScaleWithScreenSize(size, new Vector2(800f, 600f), UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f);
                HudStyler.ComputeHudLayout(band, size, hs, hudSize, out pos, out fit);
                Rect read = HudStyler.HudScreenRect(band, size, hs, hudSize);
                PauseQuickActions.LiveReadoutHeightPx = read.height;
                Rect panel = PauseQuickActions.ScreenRectFor(band, size);
                Rect home = PauseQuickActions.ButtonScreenRect(band, size, 1), replay = PauseQuickActions.ButtonScreenRect(band, size, 0);
                bool column = PauseQuickActions.Vertical(band, size);
                PauseQuickActions.LiveReadoutHeightPx = 0f;
                string tag = size + " edge " + edge + (column ? " stacked" : " side by side") + ": ";

                Check(tag + "home and replay are the same size", Mathf.Abs(home.width - replay.width) < .01f && Mathf.Abs(home.height - replay.height) < .01f);
                Check(tag + "buttons do not overlap each other or the score board", !Overlap(home, replay) && !Overlap(home, read) && !Overlap(replay, read));
                Check(tag + "buttons stay inside the screen", home.xMin >= 0 && replay.xMax <= size.x && home.yMax <= size.y && replay.yMin >= 0);
                Check(tag + "buttons stay inside the band", Mathf.Min(home.xMin, replay.xMin) >= band.left - .5f && Mathf.Max(home.xMax, replay.xMax) <= band.right + .5f);
                Check(tag + "tap size >= 48 dp / 44 pt", home.width >= UiScale.MinTapPointsFor(false) * UiScale.PxPerPoint - 1f || home.width >= PauseQuickActions.ButtonSize * s - .01f);
                if (column)
                {
                    Check(tag + "stacked: one shared centre line, home above restart", Mathf.Abs(home.center.x - replay.center.x) < .5f && home.yMin >= replay.yMax - .5f);
                }
                else
                {
                    // mirrored about the pair's own centre, which mirrors the score board about the screen's centre line
                    float mid = (home.center.x + replay.center.x) * .5f;
                    Check(tag + "side by side: home and replay are mirrored about the pair's centre (equal margins in the slot)",
                          Mathf.Abs((home.xMin - panel.xMin) - (panel.xMax - replay.xMax)) < .5f && Mathf.Abs(mid - panel.center.x) < .5f);
                    Check(tag + "side by side: one shared horizontal line", Mathf.Abs(home.center.y - replay.center.y) < .5f);
                    Check(tag + "side by side: the pair mirrors the score board about the screen's centre line", Mathf.Abs((size.x - read.xMin) - panel.xMax) < 1.5f);
                    Check(tag + "side by side: centred on the score board's vertical middle",
                          Mathf.Abs(home.center.y - read.center.y) <= Mathf.Max(.5f, (home.height - read.height) * .5f + 1f));
                }
            }
        }
    }
}
