using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// THE WING AMMO and THE TRIGGER EFFECT (PULL BACK; WingAmmo, WingAmmoArt, WingHardpoints, UltimateTriggerFx).
//
//   1. MOUNTS: every ship has two, left of its middle and right of it, level, each hovering clear of its wing's leading
//      edge (on the hull's own painted pixels).
//   2. ART: Resources/Weapons/WingAmmo.png has the layout WingAmmoArt reads, and every ship's row has every drawing.
//   3. PURE RULES: the glow's hard levels, the glint beat, the load-in punch, the launch rise, the ring.
//   4. EVERY SHIP, flown: two charges load ahead of its wings (left, then right) at the hull's pixel density, the nose
//      loader is not drawn, a pull chambers the right one (it slides into the firing slot, nothing fired yet), it locks
//      and the ultimate fires there with the trigger burst, the left stays loaded, then it all clears.
public static class WingAmmoTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[WA] PASS  " : "[WA] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using (new TestHarness.Sandbox())
        {
            Mounts();
            Art();
            Pure();
            EveryShip();
        }
        UltimateSettings.Forced = null;
        Debug.Log("[WA] failures: " + fails);
        return fails;
    }

    static void Mounts()
    {
        for (int id = 1; id < shopingShips.shipTotal; id++)
        {
            string name = shopingShips.NameFor(id);
            Check(name + ": wing mounts measured", WingHardpoints.Has(id));
            var hull = shopingShips.SpriteFor(id, 0);
            if (hull == null || !WingHardpoints.Has(id)) { Check(name + ": hull art", false); continue; }
            var m = WingHardpoints.For(id);
            Check(name + ": the table's width is the hull rect's (" + m.width + " vs " + hull.rect.width + ")", Mathf.Approximately(m.width, hull.rect.width));
            Vector2 l = WingHardpoints.Pixel(id, WingHardpoints.Left), r = WingHardpoints.Pixel(id, WingHardpoints.Right);
            Check(name + ": left mount left of the middle, right mount right of it, level", l.x < m.width * .5f && r.x > m.width * .5f && Mathf.Approximately(l.y, r.y));
            Check(name + ": mounts out on the wings (beyond a quarter of the half-width)", m.width * .5f - l.x > m.width * .125f);
            Check(name + ": nine hull columns of mount offsets", m.offsets != null && m.offsets.Length == 18);
            var tex = Readable(hull.texture);
            if (tex == null) { Check(name + ": hull PNG readable", false); continue; }
            Check(name + ": the left wing's leading edge is on painted pixels", Painted(tex, hull.textureRect, new Vector2(l.x, m.wing - .5f)));
            Check(name + ": the right wing's leading edge is on painted pixels", Painted(tex, hull.textureRect, new Vector2(r.x, m.wing - .5f)));
            Check(name + ": the munition hovers clear AHEAD of its wing (centre " + l.y + " over the edge " + m.wing + ")", l.y - m.wing >= 7f);
            Object.DestroyImmediate(tex);
        }
    }

    static void Art()
    {
        var tex = Resources.Load<Texture2D>(WingAmmoArt.Path);
        Check("WingAmmo.png loads from Resources", tex != null);
        if (tex == null) return;
        Check("its size is " + WingAmmoArt.Columns + " x " + WingAmmoArt.Rows + " cells of " + WingAmmoArt.Cell + " px (" + tex.width + " x " + tex.height + ")",
              tex.width == WingAmmoArt.Columns * WingAmmoArt.Cell && tex.height == WingAmmoArt.Rows * WingAmmoArt.Cell);
        var px = Readable(tex);
        if (px == null) { Check("WingAmmo.png readable", false); return; }
        for (int id = 1; id <= WingAmmoArt.Rows; id++)
        {
            bool all = true;
            for (int c = 0; c < WingAmmoArt.Columns; c++) all &= Ink(px, id, c) > 20;
            Check(shopingShips.NameFor(id) + ": every drawing of its row has ink", all);
            int loaded = Ink(px, id, WingAmmoArt.Loaded);
            Check(shopingShips.NameFor(id) + ": the white silhouette is the loaded drawing's shape", Ink(px, id, WingAmmoArt.White) == loaded);
            Check(shopingShips.NameFor(id) + ": the fill steps grow", Lit(px, id, WingAmmoArt.FillAt) < Lit(px, id, WingAmmoArt.FillAt + 1)
                  && Lit(px, id, WingAmmoArt.FillAt + 1) < Lit(px, id, WingAmmoArt.FillAt + 2));
            Check(shopingShips.NameFor(id) + ": the glow ring sits outside the munition (no shared pixel)", !Overlap(px, id, WingAmmoArt.Glow, WingAmmoArt.Loaded));
            Check(shopingShips.NameFor(id) + ": sprites cut, one unit a cell", WingAmmoArt.Get(id, WingAmmoArt.Loaded) != null
                  && Mathf.Approximately(WingAmmoArt.Get(id, WingAmmoArt.Loaded).bounds.size.x, 1f));
        }
        Object.DestroyImmediate(px);
    }

    static void Pure()
    {
        Check("glow: four hard levels, looping", WingAmmo.GlowAlpha(0f) == 1f && WingAmmo.GlowAlpha(WingAmmo.GlowStep * 1.5f) == .7f
              && WingAmmo.GlowAlpha(WingAmmo.GlowStep * 2.5f) == .45f && WingAmmo.GlowAlpha(WingAmmo.GlowStep * 4.5f) == 1f);
        Check("glint: three drawings on 2s at the top of each beat, then none", WingAmmo.GlintFrameAt(0f) == 0 && WingAmmo.GlintFrameAt(2.5f * WeaponArt.Tick) == 1
              && WingAmmo.GlintFrameAt(4.5f * WeaponArt.Tick) == 2 && WingAmmo.GlintFrameAt(.5f) == -1 && WingAmmo.GlintFrameAt(WingAmmo.GlintEvery + .001f) == 0);
        Check("load-in punch: big on the bank, settled by PopSeconds", Mathf.Approximately(WingAmmo.PopScaleAt(0f), 1f + WingAmmo.PopScale)
              && WingAmmo.PopScaleAt(WingAmmo.PopSeconds * .5f) < WingAmmo.PopScaleAt(0f) && WingAmmo.PopScaleAt(WingAmmo.PopSeconds) == 1f && WingAmmo.PopScaleAt(-1f) == 1f);
        Check("launch: rises faster and faster, past the nose (over 1.2 units)", UltimateTriggerFx.LaunchRise(0f) == 0f
              && UltimateTriggerFx.LaunchRise(.2f) - UltimateTriggerFx.LaunchRise(.1f) > UltimateTriggerFx.LaunchRise(.1f)
              && UltimateTriggerFx.LaunchRise(UltimateTriggerFx.LaunchSeconds) > 1.2f);
        Check("ring: opens from RingFrom to RingWorld", Mathf.Approximately(UltimateTriggerFx.RingSize(0f), UltimateTriggerFx.RingFrom)
              && Mathf.Approximately(UltimateTriggerFx.RingSize(UltimateTriggerFx.RingSeconds), UltimateTriggerFx.RingWorld));
        Check("alpha in four hard steps, gone at the end", UltimateTriggerFx.StepAlpha(0f, 1f) == 1f && UltimateTriggerFx.StepAlpha(.3f, 1f) == .75f
              && UltimateTriggerFx.StepAlpha(.99f, 1f) == .25f && UltimateTriggerFx.StepAlpha(1f, 1f) == 0f);
    }

    const float Dt = 1f / 60f;

    static void EveryShip()
    {
        for (int id = 1; id < shopingShips.shipTotal; id++)
        {
            string name = shopingShips.NameFor(id);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera));
            cam.tag = "MainCamera";
            cam.GetComponent<Camera>().orthographic = true;
            cam.GetComponent<Camera>().orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            buttonClicks.playerDied = false;
            Time.timeScale = 1f;
            UltimateSettings.Forced = UltimateMode.PullBack;
            PlayerPrefs.SetInt("spawnShip", id);
            PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");

            var go = new GameObject("ship" + id, typeof(SpriteRenderer));
            go.transform.position = new Vector3(0f, -3f, 0f);
            var hull = go.GetComponent<SpriteRenderer>();
            hull.sprite = ShipHullArt.Get(id, 0, 0);
            var c = go.AddComponent<ShipPowerController>();
            c.SendMessage("Awake");
            c.SendMessage("Start");
            var gun = go.GetComponentInChildren<UltimateGun>();
            if (gun != null) gun.SendMessage("Awake");
            var wing = c.Wing;
            Check(name + ": wing ammo attached", wing != null && wing.Ship == id);
            if (wing == null || hull.sprite == null) { Object.DestroyImmediate(go); continue; }

            c.SetBanked(2);
            for (int i = 0; i < 20; i++) { c.Step(Dt); wing.Step(Dt); c.Indicator.Step(Dt, Dt); }   // (the indicator is LateUpdate-driven in play)
            Bounds hb = hull.bounds;
            Vector3 l = wing.Ammo(0).transform.position, r = wing.Ammo(1).transform.position;
            var shown = wing.Ammo(0).sprite;
            bool loadedDrawing = shown == WingAmmoArt.Get(id, WingAmmoArt.Loaded);
            for (int g = 0; g < WingAmmoArt.GlintFrames; g++) loadedDrawing |= shown == WingAmmoArt.Get(id, WingAmmoArt.GlintAt + g);
            Check(name + ": both wings loaded, with their glow", wing.Loaded(0) && wing.Loaded(1) && wing.GlowRing(0).enabled && wing.GlowRing(1).enabled && loadedDrawing);
            float ppu = hull.sprite.pixelsPerUnit, sy = go.transform.lossyScale.y;
            float wingY = go.transform.position.y + (WingHardpoints.For(id).wing - hull.sprite.pivot.y) / ppu * sy;
            Check(name + ": left one on the left half of the hull, right one on the right, level, ahead of the wings and over them",
                  l.x < hb.center.x && r.x > hb.center.x && Mathf.Abs(l.y - r.y) < .001f && l.y > wingY && l.x > hb.min.x && r.x < hb.max.x);
            Check(name + ": the loader at the nose is not drawn (user: less bloat round the ship)", !c.Indicator.View.GetComponent<SpriteRenderer>().enabled);
            float cell = WingAmmoArt.Cell / hull.sprite.pixelsPerUnit * go.transform.lossyScale.y;
            Check(name + ": drawn at the hull's own pixel density (" + wing.Ammo(0).bounds.size.y.ToString("0.000") + " vs " + cell.ToString("0.000") + ")",
                  Mathf.Abs(wing.Ammo(0).bounds.size.y - cell) < .002f);
            Check(name + ": over the hull, under the charge indicator", wing.Ammo(0).sortingOrder > hull.sortingOrder
                  && wing.Ammo(0).sortingOrder < c.Indicator.View.GetComponent<SpriteRenderer>().sortingOrder && wing.GlowRing(0).sortingOrder < wing.Ammo(0).sortingOrder);

            int firedBefore = c.UltimatesFired;
            int light = 0, medium = 0, other = 0;
            System.Action<Haptics.Pulse> felt = p => { if (p == Haptics.Pulse.Light) light++; else if (p == Haptics.Pulse.Medium) medium++; else other++; };
            Haptics.SupportedSource = () => true;
            Haptics.Played += felt;
            bool fired = c.TryPullFire(true, false);
            wing.Step(0f);
            var mun = wing.Fx.Munition.transform;
            Check(name + ": a pull spends the right wing's charge and CHAMBERS it -- not fired yet, the munition leaving the right wing",
                  fired && c.Banked == 1 && c.Chambering == 1 && c.UltimatesFired == firedBefore && wing.Launches == 1 && wing.Fx.Playing && !wing.Fx.Locked
                  && wing.Fx.Munition.enabled && !wing.Fx.Ring.enabled && !wing.Loaded(1) && wing.Loaded(0)
                  && Mathf.Abs(mun.position.x - r.x) < .02f && Mathf.Abs(mun.position.y - r.y) < .1f);
            Vector3 slot = wing.FiringSlot();
            c.Step(Dt); wing.Step(Dt); c.Step(Dt); wing.Step(Dt);
            Check(name + ": ... sliding toward the firing slot ahead of the nose", c.UltimatesFired == firedBefore && Mathf.Abs(mun.position.x - slot.x) < Mathf.Abs(r.x - slot.x) && slot.y > go.transform.position.y);
            int frames = Mathf.CeilToInt(ShipPowerController.ChamberSeconds / Dt) + 1;
            for (int i = 0; i < frames; i++) { c.Step(Dt); wing.Step(Dt); }
            Haptics.Played -= felt;
            Haptics.ResetHooks();
            Check(name + ": the pull buzzes twice: Light on the pull, Medium at the lock (" + light + " light, " + medium + " medium, " + other + " other)",
                  !DeathHaptics.Enabled || (light == 1 && medium == 1 && other == 0));
            Check(name + ": it locks in the slot and the ultimate fires there, with the trigger burst (fired " + (c.UltimatesFired - firedBefore) + ")",
                  c.Chambering == 0 && c.UltimatesFired == firedBefore + 1 && wing.Fx.Locked && wing.Fx.Ring.enabled && Mathf.Abs(mun.position.x - slot.x) < .02f && mun.position.y >= slot.y - .01f);
            for (int i = 0; i < 90; i++) { c.Step(Dt); wing.Step(Dt); }
            Check(name + ": the trigger effect has finished and hidden itself", !wing.Fx.Playing && !wing.Fx.Munition.enabled && !wing.Fx.Ring.enabled);
            UltimateSettings.Forced = UltimateMode.Auto;
            wing.Step(Dt);
            Check(name + ": AUTO shows nothing under the wings", !wing.Shown && !wing.GlowRing(0).enabled);

            if (c.Runner != null) c.Runner.StopAll();
            c.SendMessage("OnDestroy");
            if (c.Runner != null) c.Runner.SendMessage("OnDestroy");
            if (c.Secret != null) c.Secret.SendMessage("OnDestroy");
            Object.DestroyImmediate(go);
            AttackPool.StopAll();
        }
    }

    // ---- pixels ----------------------------------------------------------------------------------------------------

    static Texture2D Readable(Texture2D texture)
    {
        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        return copy.LoadImage(File.ReadAllBytes(path)) ? copy : null;
    }

    static bool Painted(Texture2D tex, Rect rect, Vector2 p)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = Mathf.FloorToInt(p.x) + dx, y = Mathf.FloorToInt(p.y) + dy;
                if (x < 0 || y < 0 || x >= rect.width || y >= rect.height) continue;
                if (tex.GetPixel((int)rect.x + x, (int)rect.y + y).a > .5f) return true;
            }
        return false;
    }

    static Color Cell(Texture2D t, int ship, int col, int x, int y)
    {
        return t.GetPixel(col * WingAmmoArt.Cell + x, (WingAmmoArt.Rows - ship) * WingAmmoArt.Cell + y);
    }

    static int Ink(Texture2D t, int ship, int col)
    {
        int n = 0;
        for (int y = 0; y < WingAmmoArt.Cell; y++) for (int x = 0; x < WingAmmoArt.Cell; x++) if (Cell(t, ship, col, x, y).a > .5f) n++;
        return n;
    }

    // pixels brighter than the ghost's dim fill: the part revealed so far
    static int Lit(Texture2D t, int ship, int col)
    {
        int n = 0;
        for (int y = 0; y < WingAmmoArt.Cell; y++)
            for (int x = 0; x < WingAmmoArt.Cell; x++)
            {
                var c = Cell(t, ship, col, x, y);
                if (c.a > .5f && c != Cell(t, ship, WingAmmoArt.Empty, x, y)) n++;
            }
        return n;
    }

    static bool Overlap(Texture2D t, int ship, int a, int b)
    {
        for (int y = 0; y < WingAmmoArt.Cell; y++)
            for (int x = 0; x < WingAmmoArt.Cell; x++)
                if (Cell(t, ship, a, x, y).a > .1f && Cell(t, ship, b, x, y).a > .5f) return true;
        return false;
    }
}
