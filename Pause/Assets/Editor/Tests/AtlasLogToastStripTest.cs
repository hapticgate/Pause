using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// "NEW ATLAS LOG ENTRY" in a run is a low, see-through strip at the BOTTOM of the screen,
// and since the finger usually sits right there it must never change
// what that finger does:
//   - placement (pure, every FitDevice phone and tablet): inside the safe area, BottomMargin over its bottom (the
//     home indicator / gesture bar), clear of the gesture pill and the rounded corners, never under MinFromEdge from
//     the screen's edge, centred, narrower than the safe area, low (Height) and in the bottom of the screen; over a
//     banner ad when one is up;
//   - the live toast in gameS1 takes exactly that rect, translucent, in 2.5 s or less; outside a run it keeps the
//     top slot;
//   - touch passthrough: no GraphicRaycaster, no raycast target, no CanvasGroup that blocks raycasts or is
//     interactable, no Selectable; the UI raycast rules find nothing of it under a finger on the strip (while the same
//     probe does find a deliberately raycastable copy, so the probe is real); and the steering inputs -- TouchInput's
//     press and position, PauseQuickActions' "finger on an action" test, the finger's world point through the main
//     camera, the time scale and the EventSystem's selection -- read the same with the strip up as without it.
public static class AtlasLogToastStripTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[CTS] PASS  " : "[CTS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        AtlasLog.Reload();

        Timing();
        Placement();
        InRun();
        OutsideRun();

        Debug.Log("[CTS] failures: " + fails);
        return fails;
    }

    static void Timing()
    {
        float total = AtlasLogToast.InDuration + AtlasLogToast.HoldDuration + AtlasLogToast.OutDuration;
        Check("the toast is no longer on screen than before (" + total + " s <= 2.8 s)", total <= 2.8f + 1e-4f);
        Check("it is a low strip (" + AtlasLogToast.Height + " units, was 76)", AtlasLogToast.Height <= 56f);
        Check("it is translucent at rest (" + AtlasLogToast.PeakAlpha + " x plate " + AtlasLogToast.PlateAlpha + ")",
              AtlasLogToast.PeakAlpha < 1f && AtlasLogToast.PlateAlpha < 1f && AtlasLogToast.PeakAlpha * AtlasLogToast.PlateAlpha >= .4f);
    }

    // ---- the strip's rect on every phone / tablet ----

    static void Placement()
    {
        int n = 0, bad = 0;
        foreach (var d in FitDevice.All)
        {
            Vector2 screen = new Vector2(d.w, d.h);
            Rect safe = d.Safe;
            // the overlay canvas's Expand scale, and UiScale's floor raising it on a small phone
            float expand = Mathf.Min(d.w / AtlasLogUi.Reference.x, d.h / AtlasLogUi.Reference.y);
            foreach (float sf in new[] { expand, expand * 1.3f })
                foreach (float reserve in new[] { 0f, 60f })
                {
                    n++;
                    Rect r = AtlasLogToast.StripScreenRect(screen, safe, sf, reserve);
                    string why = Why(d, r, safe, sf, reserve);
                    if (why != null)
                    {
                        bad++;
                        Check(d.id + " sf " + sf.ToString("F2") + " reserve " + reserve + ": " + why + " " + r, false);
                    }
                }
        }
        Check("the run's strip sits at the bottom inside the safe area on every device (" + n + " cases, " + bad + " bad)", bad == 0 && n > 0);

        // units and pixels agree, and a banner ad lifts it by exactly its reserve
        var dev = FitDevice.Find("and-1080x2400-gesture");
        Rect u0 = AtlasLogToast.StripUnits(new Vector2(dev.w, dev.h), dev.Safe, 1.35f, 0f);
        Rect u1 = AtlasLogToast.StripUnits(new Vector2(dev.w, dev.h), dev.Safe, 1.35f, 50f);
        Check("a banner ad lifts the strip by its reserve (" + u0.yMin + " -> " + u1.yMin + ")", Mathf.Abs(u1.yMin - u0.yMin - 50f) < .01f);
        Check("the strip is centred on the safe area (x " + u0.center.x + ")", Mathf.Abs(u0.center.x) < .01f);
    }

    static string Why(FitDevice d, Rect r, Rect safe, float sf, float reserve)
    {
        const float eps = .5f;
        if (r.width <= 0f || r.height <= 0f) return "empty";
        if (r.xMin < safe.xMin - eps || r.xMax > safe.xMax + eps) return "leaves the safe area's sides";
        if (r.xMin < safe.xMin + AtlasLogToast.SideMargin * sf - eps || r.xMax > safe.xMax - AtlasLogToast.SideMargin * sf + eps) return "closer than SideMargin to the sides";
        if (r.yMin < safe.yMin + AtlasLogToast.BottomMargin * sf + reserve * sf - eps) return "not BottomMargin (+ the banner) over the safe area's bottom";
        if (r.yMin < AtlasLogToast.MinFromEdge * sf - eps) return "under MinFromEdge from the screen's edge";
        if (r.yMax > safe.yMax) return "leaves the safe area's top";
        if (Mathf.Abs(r.height - AtlasLogToast.Height * sf) > eps) return "not Height tall";
        if (Mathf.Abs(r.center.x - safe.center.x) > eps) return "not centred on the safe area";
        if (r.yMax > d.h * .2f + reserve * sf) return "not in the bottom fifth of the screen (top " + r.yMax + " of " + d.h + ")";
        if (d.homeBar && d.HomeBarRect.Overlaps(r)) return "over the home indicator / gesture pill";
        if (InCorner(r.xMin, r.yMin, d) || InCorner(d.w - r.xMax, r.yMin, d)) return "clipped by a rounded corner (r " + d.cornerRadius + ")";
        return null;
    }

    // A point `x` in from a bottom corner's side and `y` up from the bottom, outside that corner's arc (or within
    // 4 px of it) -- the rounded display corner cuts it.
    static bool InCorner(float x, float y, FitDevice d)
    {
        float rc = d.cornerRadius;
        if (rc <= 0f || x >= rc || y >= rc) return false;
        float dx = rc - x, dy = rc - y;
        float margin = 4f;
        return dx * dx + dy * dy > (rc - margin) * (rc - margin);
    }

    // ---- the live toast in a run ----

    static void InRun()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/gameS1.unity", OpenSceneMode.Single);
        var esGo = EventSystem.current == null ? new GameObject("~CtsEventSystem", typeof(EventSystem)) : null;
        var old = AtlasLogToast.Current;
        if (old != null) Object.DestroyImmediate(old.gameObject);
        AtlasLogToast toast = null;
        GameObject control = null;
        try
        {
            Vector2 finger = new Vector2(ScreenInfo.Width * .5f, ScreenInfo.Height * .08f);
            var before = Steering(finger);

            toast = AtlasLogToast.Build();
            var entry = AtlasLog.Find("enemy_space_fighter_1");
            toast.Enqueue(entry);
            toast.ApplyAt(AtlasLogToast.InDuration + .5f);
            Canvas.ForceUpdateCanvases();

            var canvas = toast.GetComponent<Canvas>();
            float sf = Mathf.Max(canvas.scaleFactor, .0001f);
            Rect want = AtlasLogToast.StripUnits(ScreenInfo.Size, ScreenInfo.SafeArea, sf, AdManager.BannerReserveUnits(sf));
            var box = toast.Box;
            Check("in a run the toast is the bottom strip", toast.Showing && toast.AtBottom && toast.ShowingName == entry.name);
            Check("anchored to the screen's bottom centre (anchor " + box.anchorMin + " pivot " + box.pivot + ")",
                  box.anchorMin == new Vector2(.5f, 0f) && box.anchorMax == new Vector2(.5f, 0f) && box.pivot == new Vector2(.5f, 0f));
            Check("at rest on the strip's rect (" + box.anchoredPosition + " " + box.sizeDelta + " vs " + want + ")",
                  (box.anchoredPosition - new Vector2(want.center.x, want.yMin)).sqrMagnitude < .01f && (box.sizeDelta - want.size).sqrMagnitude < .01f);
            var group = box.GetComponent<CanvasGroup>();
            Check("translucent at rest (alpha " + group.alpha + ")", group.alpha > .5f && group.alpha < 1f);
            toast.ApplyAt(0f);
            Check("it rises into place from below (y " + box.anchoredPosition.y + " < " + want.yMin + ") and fades in",
                  box.anchoredPosition.y < want.yMin && group.alpha < .05f);
            toast.ApplyAt(AtlasLogToast.InDuration + .5f);
            Canvas.ForceUpdateCanvases();

            Passthrough(toast);

            // type never under the canvas's text floor (>= 7 dp by UiScaleFloor): 6.7 dp at 480x854 once
            var headingText = box.Find("Heading").GetComponent<Text>();
            var nameLine = box.Find("Name").GetComponent<Text>();
            Check("the heading is a fixed line at the text floor (" + headingText.fontSize + " >= " + AtlasLogUi.TextUnits + ", best fit " + headingText.resizeTextForBestFit + ")",
                  headingText.fontSize >= AtlasLogUi.TextUnits && (!headingText.resizeTextForBestFit || headingText.resizeTextMinSize >= AtlasLogUi.TextUnits));
            Check("the name never shrinks under the text floor (min " + nameLine.resizeTextMinSize + ")",
                  !nameLine.resizeTextForBestFit || nameLine.resizeTextMinSize >= AtlasLogUi.TextUnits);

            // a finger on the strip: the UI raycast rules see nothing of it ...
            var corners = new Vector3[4];
            box.GetWorldCorners(corners);
            Vector2 onStrip = (corners[0] + corners[2]) * .5f;
            Check("a finger on the strip hits nothing of it", HitAt(toast.gameObject, onStrip) == null);
            // ... and the same probe does find a raycastable copy there, so it is a real probe
            control = Object.Instantiate(toast.gameObject);
            control.name = "~CtsControl";
            control.AddComponent<GraphicRaycaster>();
            foreach (var g in control.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = true;
            foreach (var cg in control.GetComponentsInChildren<CanvasGroup>(true)) cg.blocksRaycasts = true;
            Canvas.ForceUpdateCanvases();
            var controlBox = (RectTransform)control.transform.Find("Toast");
            controlBox.GetWorldCorners(corners);
            Vector2 onControl = (corners[0] + corners[2]) * .5f;
            Check("(control: the probe does hit a raycastable copy of the strip)", HitAt(control, onControl) != null);
            Object.DestroyImmediate(control);
            control = null;

            // ... and steering reads the same as with no toast up
            var after = Steering(finger);
            var onIt = Steering(onStrip);
            toast.gameObject.SetActive(false);
            var hiddenOnIt = Steering(onStrip);
            Check("steering is unaffected by the strip (" + before + " / " + after + ")", before.Equals(after));
            Check("a finger right on the strip steers as with no strip (" + onIt + " / " + hiddenOnIt + ")", onIt.Equals(hiddenOnIt));
        }
        finally
        {
            TouchInput.PressedOverride = null;
            TouchInput.PositionOverride = null;
            if (control != null) Object.DestroyImmediate(control);
            if (toast != null) Object.DestroyImmediate(toast.gameObject);
            if (esGo != null) Object.DestroyImmediate(esGo);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    // Everything the run's steering reads for a finger at `p` (movePlayer: TouchInput, PauseQuickActions'
    // rect, the main camera's ScreenToWorldPoint), plus the clock and the UI's selection.
    struct Reading
    {
        public bool pressed, onAction;
        public Vector2 position;
        public Vector3 world;
        public float timeScale;
        public GameObject selected;
        public override string ToString()
        {
            return "pressed " + pressed + " pos " + position + " onAction " + onAction + " world " + world + " ts " + timeScale;
        }
    }

    static Reading Steering(Vector2 p)
    {
        TouchInput.PressedOverride = () => true;
        TouchInput.PositionOverride = () => p;
        var cam = Camera.main;
        var es = EventSystem.current;
        return new Reading
        {
            pressed = TouchInput.IsPressed,
            position = TouchInput.Position,
            onAction = PauseQuickActions.IsScreenPointOnAction(TouchInput.Position),
            world = cam != null ? cam.ScreenToWorldPoint(new Vector3(TouchInput.Position.x, TouchInput.Position.y, 0f)) : Vector3.zero,
            timeScale = Time.timeScale,
            selected = es != null ? es.currentSelectedGameObject : null,
        };
    }

    static void Passthrough(AtlasLogToast toast)
    {
        Check("no GraphicRaycaster in the toast", toast.GetComponentsInChildren<GraphicRaycaster>(true).Length == 0);
        Check("no BaseRaycaster of any kind in the toast", toast.GetComponentsInChildren<BaseRaycaster>(true).Length == 0);
        int targets = 0, graphics = 0;
        foreach (var g in toast.GetComponentsInChildren<Graphic>(true)) { graphics++; if (g.raycastTarget) targets++; }
        Check("no Graphic in the toast is a raycast target (" + graphics + " graphics, " + targets + " targets)", graphics > 0 && targets == 0);
        bool groupsOk = true;
        foreach (var cg in toast.GetComponentsInChildren<CanvasGroup>(true)) groupsOk &= !cg.blocksRaycasts && !cg.interactable;
        Check("no CanvasGroup in the toast blocks raycasts or is interactable", groupsOk);
        Check("nothing in the toast is a Selectable (no button)", toast.GetComponentsInChildren<Selectable>(true).Length == 0);
        Check("nothing in the toast handles pointer events",
              toast.GetComponentsInChildren<IEventSystemHandler>(true).Length == 0);
    }

    // The GraphicRaycaster's rules at a screen point (as AtlasLogAchievementsTabTest.Tap): a raycast-target graphic under
    // `pos`, on a canvas with a GraphicRaycaster, under no CanvasGroup that blocks raycasts. Null when nothing is hit.
    static Graphic HitAt(GameObject root, Vector2 pos)
    {
        foreach (var g in root.GetComponentsInChildren<Graphic>(false))
        {
            if (!g.raycastTarget || !g.enabled || g.canvas == null) continue;
            if (g.canvas.GetComponent<GraphicRaycaster>() == null) continue;
            if (!RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, pos, null)) continue;
            bool blocked = false;
            for (var t = g.transform; t != null; t = t.parent)
            {
                var cg = t.GetComponent<CanvasGroup>();
                if (cg != null && !cg.blocksRaycasts) { blocked = true; break; }
                if (cg != null && cg.ignoreParentGroups) break;
            }
            if (!blocked) return g;
        }
        return null;
    }

    // ---- outside a run: the top slot, as before ----

    static void OutsideRun()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var old = AtlasLogToast.Current;
        if (old != null) Object.DestroyImmediate(old.gameObject);
        AtlasLogToast.Announce(AtlasLogToast.EntryHeading, "NEW BACKDROP", null);
        var toast = AtlasLogToast.Current;
        try
        {
            Check("outside a run the toast keeps the top slot",
                  toast != null && toast.Showing && !toast.AtBottom && toast.Box.anchorMin == new Vector2(.5f, 1f));
            if (toast != null) Passthrough(toast);
        }
        finally { if (toast != null) Object.DestroyImmediate(toast.gameObject); }
    }
}
