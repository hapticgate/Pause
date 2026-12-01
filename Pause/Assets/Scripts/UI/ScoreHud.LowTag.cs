using UnityEngine;
using UnityEngine.UI;

// THE LOW-ALTITUDE TAG (docs/altitude-change.md): "x1.5 LOW" while the altitude change's low pass pays its score bonus
// (RunScore.LowBonus > 1). It punches in when the bonus starts, blinks out when it ends. Unscaled time, like the rest of the HUD.
//
// WHERE. On the RIGHT-hand side of the HUD, never on the drone row: it used to hang under the read-out's left edge, right where
// ShotAtomHud's coin row (and its mode pips) sit, and covered them. Now it is its own Text on the HUD's root canvas, placed in
// screen px by LowTagSlot (pure, so ResponsiveLayoutTest and AltitudeBannerFitTest check it on every device), at the first of:
//   1. beside the drone row: level with the row's top, as far right as the right-hand stack lets it (the Replay/Home pair, the
//      boss chip, the booster column), and only where that leaves it wholly right of the coins and pips (tablets, wide lanes);
//   2. under the right-hand stack's top (the pair, and the boss chip where a phone hangs it under them), left of the booster
//      column (a phone: the coins reach too far right for 1);
//   3. failing both, under the whole right-hand column, booster slots included.
// The boss chip and every booster slot are reserved whether they are up or not (as BoosterHud does), so the tag never jumps
// or lands on anything when a boss warning starts, a booster runs or the squad grows (the coin row is one row plus the pips
// at any drone count: ShotAtomHud.Place). The slot holds the punch's 1.4x pose: the tag is pivoted at its right-middle, so
// it swells leftwards and both ways vertically inside it. The ultimate's charge and the hearts ride the ship in world space.
// NOT obstacles, like for the coin row: the boss banner / 3-2-1 (2.6 s at T-30, the last 3 s) and PORTAL DANGER's chip
// (after the boss, when the pass is long over) are full-width overlays on canvases drawn above this one (85 / 84), so for
// their few seconds they cover the tag rather than clash with it.
public partial class ScoreHud
{
    public const string LowTagName = "LowTag";
    public const int LowTagFontSize = 17;
    public const float LowTagHeightUnits = 26f;   // HUD canvas units
    public const float LowTagPadUnits = 8f;       // added to the label's measured width
    public const float LowTagPunch = 1.4f;        // the punch-in's biggest pose: the slot holds it
    public const float LowTagGapUnits = 6f;       // quick-action canvas units, kept from every neighbour
    Text lowTag;
    float lowTagAt = -1f;
    bool lowTagOn;

    public Text LowTag { get { return lowTag; } }

    // The label for a bonus factor: "x1.5 LOW" (the HUD font has no multiplication sign at every size; the badges use "x").
    public static string LowTagLabel(float factor)
    {
        return factor > 1f ? "x" + factor.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " LOW" : "";
    }

    // ---- placement (pure, screen px, origin bottom-left) ----

    // Everything the tag keeps clear of, for a band, safe area, screen, read-out rect (`hud`, zero-sized when there is none)
    // and board frame (`world`): the read-out with its painted frame, the coin row and its pips, the Replay/Home pair, the boss
    // chip, then every booster slot (the last BoosterHud.MaxSlots entries).
    public static Rect[] LowTagObstacles(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world)
    {
        var list = new System.Collections.Generic.List<Rect>(8 + BoosterHud.MaxSlots);
        if (hud.height > 0f)
        {
            float bottom = HudStyler.BoardVisibleBottomPx(hud, world), right = HudStyler.BoardRightGrowthPx(hud, world);
            list.Add(Rect.MinMaxRect(hud.xMin, hud.yMin - bottom, hud.xMax + right, hud.yMax));
        }
        var row = ShotAtomHud.Compute(band, safe, screen, hud, world, 1);
        list.Add(ShotAtomHud.BlockRect(row));
        list.Add(ShotAtomHud.PipRowRect(row, screen));
        list.Add(PauseQuickActions.ScreenRectFor(band, screen));
        list.Add(BossWarningHud.ComputeLayout(safe, screen, hud, band).chip);
        for (int i = 0; i < BoosterHud.MaxSlots; i++) list.Add(BoosterHud.SlotRect(band, safe, screen, hud, i));
        return list.ToArray();
    }

    // The coin row and its pips (as ShotAtomHud.Place draws them, one row at any drone count): what "right of the drone
    // icons" is measured from.
    public static Rect LowTagDroneBlock(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world)
    {
        var row = ShotAtomHud.Compute(band, safe, screen, hud, world, 1);
        Rect a = ShotAtomHud.BlockRect(row), b = ShotAtomHud.PipRowRect(row, screen);
        return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }

    public static float LowTagGapPx(Vector2 screen)
    {
        return Mathf.Max(1f, Mathf.Round(LowTagGapUnits * PauseQuickActions.CanvasScaleFor(screen)));
    }

    // The tag's reserved slot (its punch pose included) for a resting size `size` (px). See the header for the three spots.
    public static Rect LowTagSlot(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world, Vector2 size)
    {
        LowTagSpot spot;
        return LowTagSlot(band, safe, screen, hud, world, size, out spot);
    }

    public enum LowTagSpot { BesideRow, UnderStack, UnderColumn }

    public static Rect LowTagSlot(TopBand.Frame band, Rect safe, Vector2 screen, Rect hud, int world, Vector2 size, out LowTagSpot spot)
    {
        float w = size.x * LowTagPunch, h = size.y * LowTagPunch;
        float gap = LowTagGapPx(screen);
        var obstacles = LowTagObstacles(band, safe, screen, hud, world);
        var stack = new Rect[obstacles.Length - BoosterHud.MaxSlots];
        System.Array.Copy(obstacles, stack, stack.Length);
        Rect drones = LowTagDroneBlock(band, safe, screen, hud, world);
        float s = PauseQuickActions.CanvasScaleFor(screen);
        Rect actions = PauseQuickActions.ScreenRectFor(band, screen);
        float rightLimit = Mathf.Min(band.right, safe.xMax);
        float columnRight = Mathf.Min(rightLimit, actions.xMax - PauseQuickActions.PanelPad * s);
        float middle = (band.left + band.right) * .5f;

        float rowTop = drones.yMax;
        if (hud.height > 0f) rowTop = Mathf.Min(rowTop, hud.yMin - HudStyler.BoardVisibleBottomPx(hud, world) - gap);
        float stackTop = BoosterHud.ColumnTop(stack, columnRight - w, columnRight, actions.yMax, gap);
        for (int c = 0; c < 2; c++)
        {
            float top = c == 0 ? rowTop : stackTop;
            float right = PushLeft(obstacles, rightLimit, top, w, h, gap);
            var r = new Rect(right - w, top - h, w, h);
            bool clearOfCoins = r.xMin >= drones.xMax + gap || r.yMax <= drones.yMin - gap;
            if (clearOfCoins && r.xMin >= Mathf.Max(band.left, safe.xMin) && r.center.x >= middle && r.yMin >= safe.yMin && r.yMax <= safe.yMax)
            {
                spot = c == 0 ? LowTagSpot.BesideRow : LowTagSpot.UnderStack;
                return r;
            }
        }
        spot = LowTagSpot.UnderColumn;
        float columnTop = BoosterHud.ColumnTop(obstacles, columnRight - w, columnRight, actions.yMax, gap);
        return new Rect(columnRight - w, columnTop - h, w, h);
    }

    // The right edge of a w x h rect topped at `top`, started at `right` and moved left past every obstacle it meets (with `gap`).
    static float PushLeft(Rect[] obstacles, float right, float top, float w, float h, float gap)
    {
        for (int pass = 0; pass <= obstacles.Length; pass++)
        {
            bool moved = false;
            float xMin = right - w, yMin = top - h;
            foreach (var o in obstacles)
            {
                if (o.width <= 0f || o.height <= 0f) continue;
                if (o.xMax + gap <= xMin || o.xMin - gap >= right || o.yMax + gap <= yMin || o.yMin - gap >= top) continue;
                right = o.xMin - gap;
                moved = true;
                break;
            }
            if (!moved) break;
        }
        return right;
    }

    // The tag at rest inside its slot: right-aligned, vertically centred (its pivot, so the punch grows into the slot).
    public static Rect LowTagRestRect(Rect slot, Vector2 size)
    {
        return new Rect(slot.xMax - size.x, slot.center.y - size.y * .5f, size.x, size.y);
    }

    // ---- live ----

    Vector2 lowTagScreen;
    Rect lowTagSafe, lowTagHud;
    TopBand.Frame lowTagBand;
    int lowTagWorld = -1;
    float lowTagWidth;   // the label's width + pad, HUD canvas units (measured once per label)
    RectTransform lowTagHudRoot;

    Text BuildLowTag()
    {
        var existing = canvasRect.Find(LowTagName);
        if (existing != null) return existing.GetComponent<Text>();
        var go = new GameObject(LowTagName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvasRect, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
        rt.pivot = new Vector2(1f, .5f);
        rt.sizeDelta = new Vector2(0f, LowTagHeightUnits);
        var t = go.GetComponent<Text>();
        Style(t, font, LowTagFontSize, AkiraPalette.Amber, TextAnchor.MiddleRight);
        t.text = "";
        return t;
    }

    // The read-out's panel (the root canvas's child holding the SCORE row) and its drawn screen rect.
    Rect LowTagHudRect(TopBand.Frame band, Vector2 screen)
    {
        if (lowTagHudRoot == null && scoreText != null && canvas != null)
        {
            Transform cur = scoreText.transform;
            while (cur.parent != null && cur.parent != canvas.transform) cur = cur.parent;
            if (cur.parent == canvas.transform) lowTagHudRoot = cur as RectTransform;
        }
        if (lowTagHudRoot == null || !lowTagHudRoot.gameObject.activeInHierarchy) return new Rect(band.left, band.top, 0f, 0f);
        return ShotAtomHud.DrawnRect(lowTagHudRoot, canvas);
    }

    // Re-placed only when the screen, safe area, band, read-out or world changes (and as the tag comes on: its label's width).
    void PlaceLowTag(bool force)
    {
        if (lowTag == null || canvas == null || canvasRect == null) return;
        var screen = ScreenInfo.Size;
        Rect safe = ScreenInfo.SafeArea;
        var band = TopBand.FrameFor(safe, screen);
        Rect hud = LowTagHudRect(band, screen);
        int world = HudSkin.CurrentWorld;
        if (!force && screen == lowTagScreen && safe == lowTagSafe && band.Same(lowTagBand) && hud == lowTagHud && world == lowTagWorld) return;
        lowTagScreen = screen; lowTagSafe = safe; lowTagBand = band; lowTagHud = hud; lowTagWorld = world;
        float units = lowTagWidth;

        float k = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;   // px per HUD canvas unit
        var size = new Vector2(units * k, LowTagHeightUnits * k);
        Rect rest = LowTagRestRect(LowTagSlot(band, safe, screen, hud, world, size), size);
        var rt = lowTag.rectTransform;
        rt.sizeDelta = new Vector2(units, LowTagHeightUnits);
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(rest.xMax, rest.center.y), cam, out local))
            rt.anchoredPosition = local - canvasRect.rect.center;
        rt.SetAsLastSibling();
    }

    // Each frame (Update): shown while the bonus is on.
    public void TickLowTag(float now)
    {
        float k = RunScore.LowBonus;
        bool on = k > 1f;
        if (on == lowTagOn && (!on || lowTag != null))
        {
            if (on && lowTag != null) { PlaceLowTag(false); Punch(lowTag.rectTransform, now - lowTagAt, LowTagPunch); }
            return;
        }
        lowTagOn = on;
        if (lowTag == null)
        {
            if (!on || canvasRect == null || scoreText == null) return;
            lowTag = BuildLowTag();
        }
        lowTag.text = on ? LowTagLabel(k) : "";
        lowTagAt = on ? now : -1f;
        if (on)
        {
            lowTagWidth = lowTag.preferredWidth + LowTagPadUnits;
            PlaceLowTag(true);
        }
    }
}
