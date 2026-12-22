using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Frames of the dust GATHER (DustGather, MagnetPull.AmbientStep), drawn at 1080x2520 with the game camera's fit: a spill of star
// dust hangs above the lane, the ship swoops through its edge (whatever comes inside the faint ring latches), then sweeps away
// side to side while the latched dust follows it, slowly, strung out behind, until the hull absorbs it.
//
//   DUST_GATHER_OUT=<dir> scripts/unity-batch.sh -executeMethod DustGatherPreview.Run     (frames <dir>/f000.png ...)
public static class DustGatherPreview
{
    const int W = 1080, H = 2520;
    const float Dt = 1f / 60f, Seconds = 8f;
    static Sprite ringSprite;

    public static void Run()
    {
        string dir = System.Environment.GetEnvironmentVariable("DUST_GATHER_OUT");
        if (string.IsNullOrEmpty(dir)) dir = "Logs/dust-gather";
        using var sandbox = new TestHarness.Sandbox();
        try { Render(dir); }
        finally { ClearTarget.Live.Clear(); }
    }

    // Where the ship is at `t`: in from the left and up through the spill's lower edge, then away to the right and back.
    static Vector3 ShipAt(float t)
    {
        if (t < .8f) return new Vector3(Mathf.Lerp(-2.6f, -1.6f, t / .8f), -5.2f, 0f);
        if (t < 2.0f) { float k = Mathf.SmoothStep(0f, 1f, (t - .8f) / 1.2f); return new Vector3(Mathf.Lerp(-1.6f, .1f, k), Mathf.Lerp(-5.2f, -2.2f, k), 0f); }
        if (t < 2.6f) return new Vector3(.1f, -2.2f, 0f);
        if (t < 4.2f) { float k = Mathf.SmoothStep(0f, 1f, (t - 2.6f) / 1.6f); return new Vector3(Mathf.Lerp(.1f, 2.4f, k), Mathf.Lerp(-2.2f, -5.2f, k), 0f); }
        return new Vector3(2.4f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 4.2f) / 2.4f)) * 3.6f, -5.2f, 0f);
    }

    static void Render(string dir)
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
        ship.transform.position = ShipAt(0f);
        var pull = MagnetPull.Ensure(ship);

        var ring = new GameObject("~ring", typeof(SpriteRenderer));
        ring.transform.SetParent(ship.transform, false);
        var rsr = ring.GetComponent<SpriteRenderer>();
        rsr.sprite = Ring();
        rsr.sortingOrder = 5;
        rsr.color = new Color(.5f, .8f, 1f, .3f);
        ring.transform.localScale = Vector3.one * (DustReach.Radius * 2f / rsr.sprite.bounds.size.x / k);

        // the spill: ~48 pieces in a loose cloud above the lane
        var kinds = new[] { PickupKind.DustSmall, PickupKind.Dust, PickupKind.DustMedium };
        var pieces = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < 48; i++)
        {
            var kind = kinds[i % kinds.Length];
            var go = new GameObject("smStar1", typeof(SpriteRenderer));
            go.tag = "pickUp";
            var frames = PickupArt.Frames(PickupArt.IdleName(kind), PickupArt.IdleTicks(kind).Length);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            sr.sortingOrder = 30;
            float width = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            go.transform.localScale = Vector3.one * (.28f * PickupArt.StarDustScale / width);
            float a = i * 2.399963f, r = Mathf.Sqrt((i + .5f) / 48f) * 2.1f;
            go.transform.position = new Vector3(.1f + Mathf.Cos(a) * r, -2.2f + Mathf.Sin(a) * r * .8f, 0f);
            ClearTarget.Ensure(go).SetRadius(.15f);
            pieces.Add(go);
        }
        float reach = ShipHitbox.PickupRadius * ShipScale.Main;
        float t = 0f;
        int frame = 0, shot = 0, absorbed = 0;
        while (t < Seconds)
        {
            t += Dt;
            ship.transform.position = ShipAt(t);
            pull.AmbientStep(Dt);
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (((Vector2)(pieces[i].transform.position - ship.transform.position)).sqrMagnitude <= reach * reach)
                { Object.DestroyImmediate(pieces[i]); pieces.RemoveAt(i); absorbed++; }
            if (frame++ % 3 == 0)
            {
                var tex = PreviewCapture.Render(cam, W, H);
                File.WriteAllBytes(Path.Combine(dir, "f" + (shot++).ToString("000") + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }
        Debug.Log("[DUSTGATHER-PREVIEW] " + dir + ": " + shot + " frames, " + absorbed + " absorbed, " + pieces.Count + " left, radius " + DustReach.Radius);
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
