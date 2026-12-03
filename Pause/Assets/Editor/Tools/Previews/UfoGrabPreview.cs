using System.IO;
using UnityEngine;

// One still sheet of the UFO's Abduct & Hurl against a boss (ShipAttacksV3.Grab.cs): GRAB (the beam reels a cluster of the boss's
// shots in), HOLD (they swirl over the ship, tractor-tinted) and THROW (the volley landing on the boss), side by side. A real
// world-1 BossEncounter firing its patterns, the ship kept under it (UfoBossTest's rig).
//
//   scripts/unity-batch.sh -projectPath Pause -executeMethod UfoGrabPreview.Run      ($UFOGRAB_DIR: output folder, default Builds/UfoGrab)
public static class UfoGrabPreview
{
    const float Dt = 1f / 60f;
    const int Px = 360, Py = 800;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("UFOGRAB_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/UfoGrab";
        Directory.CreateDirectory(dir);
        int code = 1;
        using (var sandbox = new TestHarness.Sandbox())
        {
            try { code = Sheet(Path.Combine(dir, "ufo-grab-sheet.png")) ? 0 : 1; }
            catch (System.Exception e) { Debug.LogError("[UFOGRAB] " + e); }
            finally
            {
                BossEncounter.ResetRun();
                AttackPool.StopAll();
                EnemyShove.Clear();
            }
        }
        UnityEditor.EditorApplication.Exit(code);
    }

    static bool Sheet(string path)
    {
        var cam = UfoBossTest.FreshScene(UfoBossTest.Tall);
        var c = UfoBossTest.Ship(13, cam, new Vector2(0f, -.6f));
        var hull = ShipHullArt.StockRest(13);
        var sr = c.GetComponent<SpriteRenderer>();
        sr.sprite = hull;
        sr.sortingOrder = 10;
        if (hull != null) c.transform.localScale = Vector3.one * (1.15f / Mathf.Max(.01f, hull.bounds.size.y));
        var e = UfoBossTest.Fight();
        if (e.State != BossEncounter.Phase.Fight) { Debug.LogError("[UFOGRAB] no fight"); return false; }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.04f, .05f, .11f);
        var rt = new RenderTexture(Px, Py, 24);
        cam.targetTexture = rt;
        var sheet = new Texture2D(Px * 3 + 8, Py, TextureFormat.RGB24, false);
        var fill = new Color32[sheet.width * sheet.height];
        for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(20, 20, 28, 255);
        sheet.SetPixels32(fill);
        var label = Label(cam);
        bool ok = false;
        try
        {
            int ready = UfoBossTest.WaitForShots(e, c, cam, 4, 25f);
            int g0 = ShipAttackRunner.ShotsGrabbed, v0 = ShipAttackRunner.VolleyHits;
            c.Runner.Fire();
            int grabbed = ShipAttackRunner.ShotsGrabbed - g0;
            Debug.Log("[UFOGRAB] shots in the column " + ready + ", grabbed " + grabbed);
            for (int i = 0; i < 5; i++) UfoBossTest.Frame(e, c, cam);
            label.text = "GRAB  " + grabbed + " boss shots";
            Panel(cam, rt, sheet, 0);
            for (float t = 5 * Dt; t < ShipAttackRunner.GrabPullSeconds + .2f; t += Dt) UfoBossTest.Frame(e, c, cam);
            label.text = "HOLD  harmless swirl";
            Panel(cam, rt, sheet, 1);
            for (float t = 0f; t < 3f && ShipAttackRunner.VolleyHits == v0; t += Dt) UfoBossTest.Frame(e, c, cam);
            UfoBossTest.Frame(e, c, cam);
            label.text = "THROW  volley hits the boss";
            Panel(cam, rt, sheet, 2);
            ok = grabbed > 0 && ShipAttackRunner.VolleyHits > v0;
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Debug.Log("[UFOGRAB] sheet " + path + (ok ? "" : " (incomplete)"));
        }
        finally
        {
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(label.gameObject);
            UfoBossTest.Teardown(c);
        }
        return ok;
    }

    static TextMesh Label(Camera cam)
    {
        var go = new GameObject("~Label");
        var tm = go.AddComponent<TextMesh>();
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        go.GetComponent<MeshRenderer>().sortingOrder = 200;
        tm.characterSize = .05f;
        tm.fontSize = 44;
        tm.anchor = TextAnchor.LowerCenter;
        tm.color = new Color(.85f, 1f, .9f);
        go.transform.position = new Vector3(0f, -cam.orthographicSize + .25f, -2f);
        return tm;
    }

    static void Panel(Camera cam, RenderTexture rt, Texture2D sheet, int slot)
    {
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, Px, Py), slot * (Px + 4), 0);
        RenderTexture.active = old;
    }
}
