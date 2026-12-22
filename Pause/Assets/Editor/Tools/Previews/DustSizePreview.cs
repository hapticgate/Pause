using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Before / after frames for the star dust size boost (PickupArt.StarDustBoost, 1.375x now, from 1.25x): every in-run dust piece (the 0.25, 0.5,
// 0.75, 1, 2, 3, 4 and 5 pieces) spawned through the real spawner in gameS1, rendered on a 1080x2520 view. "Before" is the same
// pieces with the last boost put back (scale / (StarDustBoost / PreviousBoost)), "after" is as the game draws them, and compare.png has before on
// the left and after on the right in one frame. The drawn width of each piece in screen px is logged ([DUSTSIZE] ...).
//
//   scripts/unity-batch.sh -executeMethod DustSizePreview.Run    (writes to $DUSTSIZE_DIR, else Builds/DustSizePreview)
public static class DustSizePreview
{
    const int W = 1080, H = 2520;
    // the boost the build before the Dec 21 "another 10%" ask drew (before = that; after = StarDustBoost now)
    const float PreviousBoost = 1.25f;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("DUSTSIZE_DIR");
        if (string.IsNullOrEmpty(dir)) dir = "Builds/DustSizePreview";
        Directory.CreateDirectory(dir);
        using (new TestHarness.Sandbox())
        {
            try { Capture(dir); }
            catch (System.Exception e) { Debug.LogError("[DUSTSIZE] FAIL " + e); EditorApplication.Exit(1); }
            finally { ScreenInfo.ClearOverride(); BossRails.Reset(); PlayField.Reset(); }
        }
        EditorApplication.Exit(0);
    }

    static void Capture(string dir)
    {
        EditorSceneLoader.Open("gameS1");
        var d = FitDevice.Find("flip7-1080x2520");
        ScreenInfo.ClearOverride();
        ScreenInfo.Override(d.w, d.h, d.Safe, d.Cutouts, d.ReportedDpi, d.ios);
        var cam = Camera.main;
        cam.aspect = W / (float)H;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, W, H);
        BossRails.Reset(); PlayField.Reset();
        WorldPainter.Apply(WorldManager.Worlds[0]);
        float pxPerUnit = H / (2f * cam.orthographicSize);
        Debug.Log("[DUSTSIZE] view " + W + "x" + H + ", ortho " + cam.orthographicSize.ToString("F3") + ", " + pxPerUnit.ToString("F1") + " px per world unit, boost " + PickupArt.StarDustBoost);

        var spawner = Object.FindFirstObjectByType<spawnGoodStuff>();
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        if (spawner == null) throw new System.InvalidOperationException("gameS1 has no spawnGoodStuff");
        var medField = typeof(spawnGoodStuff).GetField("medStar", Inst);
        if (medField.GetValue(spawner) == null) medField.SetValue(spawner, Resources.Load<GameObject>(PickupArt.MediumStarPrefab));

        // (label, quarters): the three fractions, the 1, the 2, the 3, the 4, the 5
        var kinds = new (string, int)[] { ("0.25", 1), ("0.5", 2), ("0.75", 3), ("1", 4), ("2", 8), ("3", 12), ("4", 16), ("5", 20) };
        var pieces = new List<GameObject>[2] { new List<GameObject>(), new List<GameObject>() };
        var smalls = new List<float>[2] { new List<float>(), new List<float>() };
        for (int side = 0; side < 2; side++)   // 0 = before (left), 1 = after (right)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                var at = new Vector3((side == 0 ? -1.15f : 1.15f), 2.2f - i * .75f, 0f);
                int q = kinds[i].Item2;
                GameObject go = DustDrops.IsBit(q) ? spawner.DropBit(q, at) : spawner.DropStar(DustDrops.SizeOf(q), at);
                if (go == null) { Debug.Log("[DUSTSIZE] FAIL no piece for " + kinds[i].Item1); continue; }
                foreach (var pour in go.GetComponents<DustPourPiece>()) pour.enabled = false;
                go.transform.position = at;
                pieces[side].Add(go);
            }
        }
        for (int i = 0; i < pieces[0].Count; i++)   // before: the boost taken back out (art and trigger together)
            pieces[0][i].transform.localScale /= PickupArt.StarDustBoost / PreviousBoost;
        Physics2D.SyncTransforms();
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < pieces[side].Count; i++)
            {
                var sr = pieces[side][i].GetComponent<SpriteRenderer>();
                var cc = pieces[side][i].GetComponent<Collider2D>();
                float body = sr.sprite.bounds.size.x * pieces[side][i].transform.lossyScale.x;
                float reach = cc != null ? cc.bounds.extents.x : 0f;
                Debug.Log("[DUSTSIZE] " + (side == 0 ? "before" : "after ") + " dust " + kinds[i].Item1 + ": sprite " + (body * pxPerUnit).ToString("F1") + " px wide, trigger radius " + (reach * pxPerUnit).ToString("F1") + " px");
            }

        var rt = new RenderTexture(W, H, 24);
        var png = new Texture2D(W, H, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        // compare: both sides in one frame
        Shoot(cam, rt, png, Path.Combine(dir, "compare-before-left-after-right.png"));
        // before only / after only
        foreach (var go in pieces[1]) go.SetActive(false);
        Shoot(cam, rt, png, Path.Combine(dir, "before.png"));
        foreach (var go in pieces[1]) go.SetActive(true);
        foreach (var go in pieces[0]) go.SetActive(false);
        Shoot(cam, rt, png, Path.Combine(dir, "after.png"));
        cam.targetTexture = null;
    }

    static void Shoot(Camera cam, RenderTexture rt, Texture2D png, string file)
    {
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        png.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        png.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(file, png.EncodeToPNG());
        Debug.Log("[DUSTSIZE] wrote " + file);
    }
}
