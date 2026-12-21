using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Before / after frames for the ship's own dust pull (DustReach), drawn at 1080x2520 with the game camera's fit. The same
// stream of dust falls past a ship that sways side to side; BEFORE only contact collects (a piece within the catch reach),
// AFTER the real MagnetPull.AmbientStep draws in whatever drifts inside the base radius. A faint ring marks that radius.
//
//   DUST_REACH_OUT=<dir> scripts/unity-batch.sh -executeMethod DustReachPreview.Run
//   (frames <dir>/before/f000.png ... and <dir>/after/f000.png; encode with ffmpeg)
public static class DustReachPreview
{
    const int W = 1080, H = 2520;
    const float Dt = 1f / 60f, Seconds = 6.5f, FallSpeed = 3.2f;
    static Sprite ringSprite;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("DUST_REACH_OUT");
        if (string.IsNullOrEmpty(dir)) dir = "Logs/dust-reach";
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Render(Path.Combine(dir, "before"), false);
            Render(Path.Combine(dir, "after"), true);
        }
        finally { ClearTarget.Live.Clear(); }
    }

    static void Render(string dir, bool pulled)
    {
        Directory.CreateDirectory(dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ClearTarget.Live.Clear();
        buttonClicks.playerDied = false;
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.aspect = W / (float)H;
        cam.orthographicSize = CameraFit.ComputeSize(5f, CameraFit.GameplayHalfWidth, W, H);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.04f, .05f, .12f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);

        var ship = new GameObject("~ship", typeof(SpriteRenderer));
        var ssr = ship.GetComponent<SpriteRenderer>();
        ssr.sprite = shopingShips.SpriteFor(ShipId.Starter);
        ssr.sortingOrder = 40;
        float k = shopingShips.NormalizedHullScale(ssr.sprite) * ShipScale.Main;
        ship.transform.localScale = new Vector3(k, k, 1f);
        var pull = MagnetPull.Ensure(ship);

        // the base radius, faintly
        var ring = new GameObject("~ring", typeof(SpriteRenderer));
        ring.transform.SetParent(ship.transform, false);
        var rsr = ring.GetComponent<SpriteRenderer>();
        rsr.sprite = Ring();
        rsr.sortingOrder = 5;
        rsr.color = new Color(.5f, .8f, 1f, .35f);
        float diameter = DustReach.Radius * 2f;
        ring.transform.localScale = Vector3.one * (diameter / rsr.sprite.bounds.size.x / k);

        var kinds = new[] { PickupKind.DustSmall, PickupKind.Dust, PickupKind.DustMedium };
        var pieces = new System.Collections.Generic.List<GameObject>();
        float top = cam.orthographicSize + .5f;
        // ribbons: one just beside the ship (inside the radius when it passes), one wide of it, one far
        float[] lanes = { .75f, -1.7f, 2.6f, -.55f };
        int seq = 0;
        float spawnClock = 0f, t = 0f;
        int frame = 0, shot = 0;
        while (t < Seconds)
        {
            t += Dt;
            spawnClock -= Dt;
            if (spawnClock <= 0f)
            {
                spawnClock = .3f;
                for (int l = 0; l < lanes.Length; l++)
                {
                    if ((seq + l) % 2 != 0) continue;
                    var kind = kinds[(seq + l) % kinds.Length];
                    var go = new GameObject("smStar1", typeof(SpriteRenderer));
                    go.tag = "pickUp";
                    var frames = PickupArt.Frames(PickupArt.IdleName(kind), PickupArt.IdleTicks(kind).Length);
                    var sr = go.GetComponent<SpriteRenderer>();
                    sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                    sr.sortingOrder = 30;
                    float width = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
                    go.transform.localScale = Vector3.one * (.28f * PickupArt.StarDustScale / width);   // (the 0.28 u art, drawn at the in-play dust scale)
                    go.transform.position = new Vector3(lanes[l] + (seq % 3 - 1) * .08f, top, 0f);
                    ClearTarget.Ensure(go).SetRadius(.15f);
                    pieces.Add(go);
                }
                seq++;
            }
            ship.transform.position = new Vector3(Mathf.Sin(t * 1.4f) * .5f, -4.6f, 0f);
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                p.transform.position += Vector3.down * FallSpeed * Dt;
                if (p.transform.position.y < -cam.orthographicSize - 1f) { Object.DestroyImmediate(p); pieces.RemoveAt(i); }
            }
            if (pulled) pull.AmbientStep(Dt);
            // the ordinary catch: a piece inside the hull's pickup reach is collected
            float reach = ShipHitbox.PickupRadius * ShipScale.Main;
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (((Vector2)(pieces[i].transform.position - ship.transform.position)).sqrMagnitude <= reach * reach)
                { Object.DestroyImmediate(pieces[i]); pieces.RemoveAt(i); }
            if (frame++ % 5 == 0)
            {
                var tex = PreviewCapture.Render(cam, W, H);
                File.WriteAllBytes(Path.Combine(dir, "f" + (shot++).ToString("000") + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }
        Debug.Log("[DUSTREACH-PREVIEW] " + dir + ": " + shot + " frames, radius " + DustReach.Radius);
        Object.DestroyImmediate(ship);
        foreach (var p in pieces) Object.DestroyImmediate(p);
        ClearTarget.Live.Clear();
    }

    static Sprite Ring()
    {
        if (ringSprite != null) return ringSprite;
        const int n = 256;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n * .5f, n * .5f)) / (n * .5f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - .985f) / .012f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n / 2f);
        return ringSprite;
    }
}
