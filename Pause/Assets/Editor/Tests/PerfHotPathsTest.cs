using UnityEngine;

// The 1.5 performance pass: the hazards-only target list (pickups never in it), the held dust burst, and the prefs save held back
// while the world is moving. Edit mode, no scene.
public static class PerfHotPathsTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[PERF] PASS  " : "[PERF] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        HazardsOnly();
        PrefsOnlyWhenFrozen();
        BoltsShareATexture();
        Debug.Log("[PERF] failures: " + fails);
        return fails;
    }

    static ClearTarget Body(string tag, System.Collections.Generic.List<GameObject> made)
    {
        var go = new GameObject("~perf" + tag);
        go.tag = tag;
        made.Add(go);
        return go.AddComponent<ClearTarget>();
    }

    static void HazardsOnly()
    {
        var made = new System.Collections.Generic.List<GameObject>();
        try
        {
            var enemy = Body("Enimey", made);
            var rock = Body("Astr", made);
            var dust = Body("pickUp", made);
            var elite = Body("Untagged", made);   // (a parked elite: kept, the callers' own tag check decides)
            var h = ClearTarget.Hazards;
            Check("an enemy is in the hazards list", h.Contains(enemy));
            Check("a rock is in the hazards list", h.Contains(rock));
            Check("a pickup (star dust) is never in the hazards list", !h.Contains(dust));
            Check("... but it is still in the full registry", ClearTarget.Live.Contains(dust) && ClearTarget.Live.Contains(enemy));
            Check("a body with another tag stays in (the list is a superset of the hazards)", h.Contains(elite));
            Check("every hazard of the registry is in the list", AllHazardsListed());

            enemy.enabled = false;
            Check("a disabled hazard leaves the list", !h.Contains(enemy));
            enemy.enabled = true;
            Check("... and joins again once enabled", h.Contains(enemy) && !h.Contains(dust));
            enemy.enabled = true;
            int n = h.Count;
            enemy.enabled = false; enemy.enabled = true;
            Check("it is never listed twice", h.Count == n);

            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                int seen = 0;
                long bytes = TestHarness.AllocatedBytes(() =>
                {
                    var l = ClearTarget.Hazards;
                    for (int i = 0; i < l.Count; i++) if (l[i] != null && l[i].CompareTag("Enimey")) seen++;
                });
                Check("walking the hazards allocates nothing (" + bytes + " B)", bytes == 0 && seen > 0);
            }
        }
        finally
        {
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
        }
        Check("destroyed bodies leave both lists", !ListHasNull(ClearTarget.Hazards) && !ListHasNull(ClearTarget.Live));
    }

    static void BoltsShareATexture()
    {
        var a = DroneLooks.Bolt(DroneType.Gunner, false, false);
        var b = DroneLooks.Bolt(DroneType.Hyperdrive, false, false);
        var c = DroneLooks.Bolt(DroneType.Gunner, true, true);
        Check("bolts of different types share one texture (one draw call a squad, not one a type)", a.texture == b.texture && b.texture == c.texture);
        Check("... each in its own window of it, not overlapping", !a.rect.Overlaps(b.rect) && !a.rect.Overlaps(c.rect) && !b.rect.Overlaps(c.rect));
        var px = PackedPixels.Of(a);
        int opaque = 0;
        foreach (var p in px) if (p.a > 0) opaque++;
        Check("a packed bolt keeps its drawing", px.Length == (int)(a.rect.width * a.rect.height) && opaque > 0);
        var tiny = SpritePacker.Pack(new Color32[4], 2, 2, new Vector2(.5f, .5f), 100f, "~perf_tiny");
        var big = SpritePacker.Pack(new Color32[(SpritePacker.PageSize + 8) * 4], SpritePacker.PageSize + 8, 4, new Vector2(.5f, .5f), 100f, "~perf_big");
        Check("a sprite wider than a page gets a texture of its own", big.texture != tiny.texture && tiny.texture == a.texture);
        Object.DestroyImmediate(tiny);
        Object.DestroyImmediate(big.texture);
        Object.DestroyImmediate(big);
    }

    static bool ListHasNull(System.Collections.Generic.List<ClearTarget> l)
    {
        for (int i = 0; i < l.Count; i++) if (l[i] == null) return true;
        return false;
    }

    static bool AllHazardsListed()
    {
        var live = ClearTarget.Live;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && ClearTarget.IsHazard(live[i].gameObject) && !ClearTarget.Hazards.Contains(live[i])) return false;
        return true;
    }

    static void PrefsOnlyWhenFrozen()
    {
        PrefsSaver.SaveNow();
        float t0 = Time.unscaledTime;
        int saves = PrefsSaver.SaveCount;
        PrefsSaver.MarkDirty();
        Check("nothing is written before the interval, frozen or not", !PrefsSaver.SaveIfDue(t0 + 1f, true) && !PrefsSaver.SaveIfDue(t0 + 1f, false));
        Check("mid-flight the save is held past the interval", !PrefsSaver.SaveIfDue(t0 + PrefsSaver.SaveInterval + 1f, false) && PrefsSaver.SaveCount == saves);
        Check("... and goes out the moment the world is frozen", PrefsSaver.SaveIfDue(t0 + PrefsSaver.SaveInterval + 2f, true) && PrefsSaver.SaveCount == saves + 1);
        Check("a clean prefs file is never written", !PrefsSaver.SaveIfDue(t0 + 500f, true) && !PrefsSaver.SaveIfDue(t0 + 500f, false));
        PrefsSaver.SaveNow();
        t0 = Time.unscaledTime;
        PrefsSaver.MarkDirty();
        Check("the flight ceiling (" + PrefsSaver.FlightCeiling + " s) still saves a player who never pauses", PrefsSaver.SaveIfDue(t0 + PrefsSaver.FlightCeiling + 1f, false));
        PrefsSaver.SaveNow();
        PrefsSaver.MarkDirty();
        Check("the default call (menus, tests) keeps the old timing", PrefsSaver.SaveIfDue(Time.unscaledTime + PrefsSaver.SaveInterval + 1f));
    }
}

// A packed sprite's own pixels (a window of its page). Tests only: the game never reads pixels back (PerfHitchTest).
public static class PackedPixels
{
    public static Color32[] Of(Sprite s)
    {
        var r = s.rect;
        var c = s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
        var o = new Color32[c.Length];
        for (int i = 0; i < c.Length; i++) o[i] = c[i];
        return o;
    }
}
