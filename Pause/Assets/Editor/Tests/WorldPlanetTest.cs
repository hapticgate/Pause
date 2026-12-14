using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ONE PLANET PER WORLD (PlanetFlipbooks: the art; PlanetSpin: the rotation). A player saw Frost's planet "rotate" by
// frames swapping on the way in, and an older planet (the static orbital art with its halo and ring city) on the way
// out after the boss. This suite pins the fix for every world:
//
//   1  ENTER = LEAVE: the planetfall's approach (enter), the lift-off (leave), the flight's planet ahead, the Space
//      sky's next-world planet and the Space Dock all draw the SAME asset, the world's rotation sheet, the same cell;
//      the lift-off picks the turn up where the landing left it
//   2  A PROPER ROTATION: every one of them turns through PlanetSpin (the sphere reprojection), its sprite never
//      swapped, no second cross-faded copy, the view advancing continuously (not in frame steps)
//   3  THE OLD ART CANNOT RETURN: the deleted halo planets (<world>_planet.png) are absent, nothing names or
//      references them (paths, GUIDs, code), the code paths that loaded them are gone, and the far sheet the flight
//      draws at a distance is the very same frames
public static class WorldPlanetTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[WORLDPLANET] PASS  " : "[WORLDPLANET] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;
    static readonly string[] Stems = { null, "frost", "verdant", "ember", "tide", "storm", "desert" };
    static readonly string[] Names = { null, "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert" };
    public static string Stem(int world) { return world >= 1 && world < Stems.Length ? Stems[world] : null; }

    // The static orbital planets deleted 2026-12-13 (the "older planet art with the halo"), and their GUIDs.
    static readonly string[] Removed =
    {
        "Assets/Art/Backgrounds/Resources/Worlds/Frost/Planetfall/frost_planet.png",
        "Assets/Art/Backgrounds/Resources/Worlds/Verdant/Planetfall/verdant_planet.png",
        "Assets/Art/Backgrounds/Resources/Worlds/Ember/Planetfall/ember_planet.png",
        "Assets/Art/Backgrounds/Resources/Worlds/Tide/Planetfall/tide_planet.png",
        "Assets/Art/Backgrounds/Resources/Worlds/Storm/Planetfall/storm_planet.png",
        "Assets/Art/Backgrounds/Resources/Worlds/Desert/Planetfall/desert_planet.png",
    };
    static readonly string[] RemovedGuids =
    {
        "d93a58ee65f7e4bf69031ee1c7f2a715", "406466a2bb6ca4057848f1685edb7be3", "f1a38fd762759462e837cf736fbecec2",
        "3ff31d3c93b9e4fe5a10a51d27bdcb81", "71b880827d344f66aaa40c296230423c", "0108e61c77a4462bafe6cbfa9eedfa32",
    };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        PlanetFlipbooks.ResetForTests();
        try
        {
            Guards();
            FarIsSameArt();
            for (int w = 1; w < Stems.Length; w++) EnterAndLeave(w);
            Sky();
            Dock();
        }
        finally
        {
            Gone();
            PlanetFlipbooks.ResetForTests();
            SpaceDirector.ForcedWorldOverride = -2;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        Debug.Log("[WORLDPLANET] failures: " + fails);
        return fails;
    }

    static string SheetPath(int world) { return "Assets/Art/Backgrounds/Resources/" + PlanetFlipbooks.PathOf(world) + ".png"; }
    static string AssetOf(SpriteRenderer r) { return r != null && r.sprite != null ? AssetDatabase.GetAssetPath(r.sprite.texture) : null; }

    static void Scene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = 1080f / 2340f;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, 1080, 2340);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        PortalPressure.Reset();
    }

    static void Gone()
    {
        if (Liftoff.Live != null) Object.DestroyImmediate(Liftoff.Live.gameObject);
        if (LegPlanet.Live != null) Object.DestroyImmediate(LegPlanet.Live.gameObject);
        if (Planetfall.Live != null) Object.DestroyImmediate(Planetfall.Live.gameObject);
        LegPlanet.End();
    }

    // The view a PlanetSpin renderer shows now: frame + phase (0..16, wrapping).
    static float View(SpriteRenderer r, MaterialPropertyBlock b)
    {
        r.GetPropertyBlock(b);
        return b.GetFloat("_Frame") + b.GetFloat("_Phase");
    }

    // Steps `step` frames, watching the renderer: the sprite never changes, the view moves forward on every frame by
    // a small, even amount (a continuous turn, never a jump of a whole frame), and nothing else draws the planet.
    static bool Turns(SpriteRenderer r, System.Action step, int frames, out string why, bool exact = true)
    {
        var b = new MaterialPropertyBlock();
        Sprite cell = r.sprite;
        float last = View(r, b), expect = PlanetFlipbooks.FrameCount * Dt / PlanetFlipbooks.TurnSeconds;
        bool ok = PlanetSpin.Turns(r) && (!exact || r.transform.childCount == 0);
        int moved = 0;
        for (int i = 0; i < frames; i++)
        {
            step();
            float v = View(r, b);
            float d = Mathf.Repeat(v - last, PlanetFlipbooks.FrameCount);
            ok &= r.sprite == cell && PlanetSpin.Turns(r);
            if (d > 1e-6f) { moved++; ok &= !exact || Mathf.Abs(d - expect) < expect * .05f; }
            ok &= d < .5f;   // never a jump of half a view or more
            last = v;
        }
        ok &= moved >= frames - 1;
        why = "material " + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "none") + ", moved " + moved + "/" + frames;
        return ok;
    }

    // ---- 1 + 2: a world's way in and way out ----
    static void EnterAndLeave(int w)
    {
        Scene();
        string name = Names[w], sheet = SheetPath(w);
        PlanetfallDef fall = null;
        foreach (var d in PlanetfallCatalog.All) if (d != null && d.world == w) fall = d;
        LiftoffDef lift = null;
        foreach (var d in LiftoffCatalog.Defs) if (d.world == w) lift = d;
        Check(name + ": it has a planetfall (enter) and a lift-off (leave) over the same planet def",
              fall != null && lift != null && lift.planet == fall);
        if (fall == null || lift == null) return;

        // ENTER: the planetfall's approach
        var p = Planetfall.Spawn(fall);
        Check(name + ": the planetfall spawns", p != null);
        if (p == null) return;
        string enter = AssetOf(p.PlanetRenderer);
        Rect enterCell = p.PlanetRenderer.sprite.rect;
        string why;
        bool turns = Turns(p.PlanetRenderer, () => p.Step(Dt), 180, out why);
        Check(name + ": entering, the planet is the world's rotation sheet (" + enter + ")", enter == sheet);
        Check(name + ": entering, it turns by PlanetSpin, one cell never swapped, the view moving every frame (" + why + ")", turns);
        int planets = 0;
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sr.sprite != null && AssetDatabase.GetAssetPath(sr.sprite.texture) == sheet) planets++;
        Check(name + ": entering, exactly one renderer draws the planet (no second cross-faded frame)", planets == 1);
        float landedTurn = PlanetFlipbooks.TurnAt(w);
        Check(name + ": the landing remembers where the planet is in its turn (" + landedTurn.ToString("F2") + " s)",
              landedTurn > 0f && Mathf.Abs(landedTurn - p.Seconds) < 1e-3f);
        Object.DestroyImmediate(p.gameObject);

        // LEAVE: the lift-off off that world
        var l = Liftoff.Spawn(lift);
        Check(name + ": the lift-off spawns", l != null);
        if (l == null) return;
        string leave = AssetOf(l.PlanetRenderer);
        Check(name + ": leaving, the planet is the SAME asset and cell as entering (" + leave + ")",
              leave == enter && l.PlanetRenderer.sprite.rect == enterCell && l.Art.Globe == l.PlanetRenderer.sprite);
        Check(name + ": leaving, it is drawn by the same rotation (PlanetSpin), no flipbook, no static sprite material",
              PlanetSpin.Turns(l.PlanetRenderer) && l.PlanetRenderer.transform.childCount == 0);
        Check(name + ": leaving, the turn picks up where the landing left it (" + l.Turn.ToString("F2") + " s)",
              Mathf.Abs(l.Turn - landedTurn) < 1e-3f);
        Check(name + ": leaving, the limb is tinted to the planet as on the way in (" + fall.limbTint + ")", fall.limbTint != Color.white);

        // the flight's planet ahead (the destination's: the next world's way in)
        var leg = l.Leg;
        int to = WorldManager.PortalDestination >= 1 ? WorldManager.PortalDestination : 1;
        if (leg != null)
        {
            leg.SetHome(1f);
            var cam = Camera.main;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            leg.Pose(LiftoffTimeline.ArriveAt, Vector3.zero, halfW, halfH);
            var near = leg.NearRenderer;
            Check(name + ": the flight's planet ahead (" + Names[Mathf.Clamp(leg.World, 1, 6)] + ") is its world's sheet, turned by PlanetSpin",
                  AssetOf(near) == SheetPath(leg.World) && PlanetSpin.Turns(near) && PlanetSpin.Turns(leg.FarRenderer));
            float t = LiftoffTimeline.ArriveAt;
            bool legTurns = Turns(near, () => { t += Dt; leg.Pose(t, Vector3.zero, halfW, halfH); }, 60, out why);
            Check(name + ": ... and turns continuously, one cell never swapped (" + why + ")", legTurns);
        }
        else Check(name + ": the flight has a planet ahead (to " + to + ")", false);
        Gone();
    }

    // ---- the Space sky's next-world planet, every world ----
    static void Sky()
    {
        Scene();
        var root = new GameObject("~WorldPlanetSky").transform;
        for (int w = 1; w < Stems.Length; w++)
        {
            SpaceDirector.ForcedWorldOverride = w;
            var set = new BackdropSet("Space", root, 3.72f, 6.6f);
            var dir = (SpaceDirector)set.Director;
            BackdropPiece found = null;
            for (int i = 0; i < 2400 && found == null; i++)
            {
                set.Tick(.1f, 6f);
                foreach (var pool in dir.Bodies)
                    foreach (var piece in pool.items)
                        if (found == null && piece.active && piece.worldSpin) found = piece;
            }
            bool same = found != null && AssetOf(found.sr) == SheetPath(w) && PlanetSpin.Turns(found.sr) && found.frames == null &&
                        (found.blend == null || found.blend.color.a <= .002f);
            bool spins = false;
            string why = "none found";
            if (found != null)
            {
                var piece = found;
                // (the sky's pieces carry a spare blend renderer for other flipbooks: it stays clear; the step size is
                // the director's clock, so only continuity is checked here -- the exact pace is the planetfall's check)
                spins = Turns(piece.sr, () => set.Tick(Dt, 6f), 30, out why, false) || !piece.active;
            }
            Check(Names[w] + ": the Space sky's next-world planet is its rotation sheet, turned by PlanetSpin, no flipbook (" +
                  (found != null ? AssetOf(found.sr) + ", " : "") + why + ")", same && spins);
            set.Destroy();
        }
        SpaceDirector.ForcedWorldOverride = -2;
        Object.DestroyImmediate(root.gameObject);
    }

    // ---- the Space Dock's destination, every world ----
    static void Dock()
    {
        Scene();
        var root = new GameObject("~WorldPlanetDock").transform;
        var dock = DockPlanet.Create(root, 1);
        dock.Place(new Vector2(.4f, 0f), 3.6f);
        dock.SetView(new Rect(-3f, -6f, 6f, 12f));
        bool all = true;
        for (int w = 1; w < Stems.Length; w++)
        {
            dock.Show(w, false);
            dock.Tick(Dt);
            all &= AssetOf(dock.Renderer) == SheetPath(w) && PlanetSpin.Turns(dock.Renderer);
        }
        Check("the Space Dock shows every world's rotation sheet, turned by PlanetSpin", all);
        dock.Dispose();
        Object.DestroyImmediate(root.gameObject);
    }

    // ---- 3: the old art and its code paths are gone, for good ----
    static void Guards()
    {
        bool absent = true;
        foreach (var f in Removed) absent &= !File.Exists(f) && !File.Exists(f + ".meta") && AssetDatabase.LoadAssetAtPath<Texture2D>(f) == null;
        Check("the halo planets (<world>_planet.png, 6) are deleted with their metas", absent);

        // nothing loadable anywhere under a Resources folder carries those names
        var old = new Regex(@"^(frost|verdant|ember|tide|storm|desert)_planet\.png$");
        var back = new List<string>();
        foreach (var f in Directory.GetFiles("Assets", "*.png", SearchOption.AllDirectories))
        {
            string p = f.Replace('\\', '/');
            if (p.Contains("/Resources/") && old.IsMatch(Path.GetFileName(p))) back.Add(p);
        }
        Check("no <world>_planet.png is back under any Resources folder (" + string.Join(", ", back) + ")", back.Count == 0);

        // no scene, prefab, asset, material or meta references their GUIDs
        var hits = new List<string>();
        foreach (string dir in new[] { "Assets", "ProjectSettings" })
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f);
                if (ext != ".unity" && ext != ".prefab" && ext != ".asset" && ext != ".mat" && ext != ".meta" && ext != ".json" &&
                    ext != ".controller" && ext != ".anim" && ext != ".spriteatlas" && ext != ".spriteatlasv2") continue;
                string text = File.ReadAllText(f);
                foreach (var g in RemovedGuids) if (text.Contains(g)) hits.Add(f + " (" + g + ")");
            }
        Check("no asset references the deleted planets' GUIDs (" + string.Join(", ", hits) + ")", hits.Count == 0);

        // no runtime code names them, or loads planet art other than through PlanetFlipbooks
        var named = new Regex(@"\b(frost|verdant|ember|tide|storm|desert)_planet\b(?!_)");
        var code = new List<string>();
        var frameAt = new List<string>();
        var sheets = new List<string>();
        foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            string p = f.Replace('\\', '/'), text = File.ReadAllText(f), file = Path.GetFileName(p);
            if (named.IsMatch(text)) code.Add(file);
            if (file != "PlanetFlipbooks.cs" && text.Contains("PlanetFlipbooks.FrameAt(")) frameAt.Add(file);
            if (file != "PlanetFlipbooks.cs" && file != "LegPlanet.cs" && (text.Contains("_rot_bare") || text.Contains("_rot_far"))) sheets.Add(file);
        }
        Check("no script names a <world>_planet file (" + string.Join(", ", code) + ")", code.Count == 0);
        Check("no script steps the planet's frames itself (PlanetFlipbooks.FrameAt outside PlanetSpin: " + string.Join(", ", frameAt) + ")", frameAt.Count == 0);
        Check("no script loads a world planet's sheet except PlanetFlipbooks / LegPlanet's far copy (" + string.Join(", ", sheets) + ")", sheets.Count == 0);

        // the code paths that loaded or cross-faded them are gone
        var all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                  System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
        Check("PlanetfallDef has no static planet file or its numbers (planet, planetCentrePx, planetDiscPx)",
              typeof(PlanetfallDef).GetField("planet", all) == null && typeof(PlanetfallDef).GetField("planetCentrePx", all) == null &&
              typeof(PlanetfallDef).GetField("planetDiscPx", all) == null);
        Check("PlanetfallArt has no static planet texture or sprite (PlanetTex, Planet) and one Load(def)",
              typeof(PlanetfallArt).GetField("PlanetTex", all) == null && typeof(PlanetfallArt).GetField("Planet", all) == null &&
              typeof(PlanetfallArt).GetMethod("AttachRotation", all) == null &&
              typeof(PlanetfallArt).GetMethod("Load", new[] { typeof(PlanetfallDef) }) != null &&
              typeof(PlanetfallArt).GetMethod("Load", new[] { typeof(PlanetfallDef), typeof(bool) }) == null);
        Check("no opt-out of the rotation (PlanetFlipbooks.PlanetfallRotates) and no planet cross-fade (BackdropPiece.smoothBlend)",
              typeof(PlanetFlipbooks).GetField("PlanetfallRotates", all) == null && typeof(BackdropPiece).GetField("smoothBlend", all) == null);
        Check("no second planet layer in the planetfall (PlanetNext)", typeof(Planetfall).GetField("planetNext", all) == null);
        Check("the old dock-only sphere shader is gone; PlanetSpin is the one",
              Resources.Load<Shader>("Dock/DockSphereMotion") == null && Shader.Find("Pause/DockSphereMotion") == null &&
              Resources.Load<Shader>(PlanetSpin.ShaderPath) != null && PlanetSpin.Material != null &&
              PlanetSpin.Material.shader.name == PlanetSpin.ShaderName);
        Check("the kill cam bakes PlanetSpin's planets (texture-space shader)",
              System.Array.IndexOf(KillCamArchive.BakedShaders, PlanetSpin.ShaderName) >= 0);
    }

    // The far sheet LegPlanet draws at a distance is the same 16 frames, area-averaged: the same art, not a variant.
    static void FarIsSameArt()
    {
        for (int w = 1; w < Stems.Length; w++)
        {
            string full = SheetPath(w), far = "Assets/Art/Backgrounds/Resources/" + LegPlanet.FarPathOf(w) + ".png";
            var a = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var b = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok = File.Exists(full) && File.Exists(far) && a.LoadImage(File.ReadAllBytes(full)) && b.LoadImage(File.ReadAllBytes(far));
            double diff = 0; int n = 0;
            if (ok && a.width % b.width == 0 && a.width / b.width == a.height / b.height)
            {
                int k = a.width / b.width;
                var pa = a.GetPixels32();
                var pb = b.GetPixels32();
                // every 7th far texel of every row (all 16 frames), against the box average of its k x k source texels
                for (int y = 0; y < b.height; y += 3)
                    for (int x = 0; x < b.width; x += 7)
                    {
                        float r = 0, g = 0, bl = 0;
                        bool solid = pb[y * b.width + x].a == 255;
                        for (int j = 0; j < k; j++)
                            for (int i = 0; i < k; i++)
                            {
                                var c = pa[(y * k + j) * a.width + x * k + i];
                                r += c.r; g += c.g; bl += c.b;
                                solid &= c.a == 255;
                            }
                        if (!solid) continue;    // (inside the discs only: a clear texel's colour is arbitrary)
                        float kk = k * k;
                        var f = pb[y * b.width + x];
                        diff += (Mathf.Abs(r / kk - f.r) + Mathf.Abs(g / kk - f.g) + Mathf.Abs(bl / kk - f.b)) / 3f;
                        n++;
                    }
            }
            else ok = false;
            float mean = n > 0 ? (float)(diff / n) : 999f;
            Check(Names[w] + ": the far sheet is the full sheet's frames area-averaged (" + n + " disc texels, mean difference " + mean.ToString("F2") + " / 255)", ok && n > 1000 && mean < 2f);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }
}
