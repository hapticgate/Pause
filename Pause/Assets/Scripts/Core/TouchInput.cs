using UnityEngine;

// Single source of truth for "is the player holding the screen".
//
// The whole game (movement, scrolling, scoring, spawning, music) is gated on "holding". Input.touchCount is always 0 on
// desktop, so these fall back to the mouse when there is no touchscreen: the same build works on iOS, Android,
// desktop and in Play mode.
public static class TouchInput
{
#if UNITY_EDITOR
    // Editor-only injection point for the marketing capture autopilot
    // (Assets/Editor/Marketing). Compiled out of every player build.
    public static System.Func<bool> PressedOverride;
    public static System.Func<Vector2> PositionOverride;
    public static System.Func<bool> SecondaryOverride;
#endif

    // True while exactly one finger is down, or the left mouse button is held.
    // Matches the original "touchCount > 0 && touchCount <= 1" intent.
    // A hold carried over a scene load (CarryHold) counts as down until it is let go.
    public static bool IsPressed
    {
        get
        {
            bool raw = RawPressed;
            if (carry.Active) raw = carry.Resolve(raw, DeviceReleased);
            if (!raw) { wasDown = uiHeld = false; return false; }
            if (!wasDown)
            {
                wasDown = true;
                uiHeld = UiHoldAt != null && UiHoldAt(Position);
                if (!uiHeld && UiHoldAlso != null) uiHeld = UiHoldAlso(Position);
            }
            return !uiHeld;
        }
    }

    // A press that LANDS on such a button (the pause screen's DRONES) is the UI's until it lifts: the game never sees a
    // finger, so it does not resume, spend a pause, teleport or aim. A finger already down that slides onto it still counts.
    public static System.Func<Vector2, bool> UiHoldAt;
    public static System.Func<Vector2, bool> UiHoldAlso;   // a second owner (the upgrade queue's row), asked after it
    static bool wasDown, uiHeld;

    // The press that is down is the UI's.
    public static bool UiHeld { get { bool seen = IsPressed; return !seen && uiHeld; } }
    // ... and it gives it up: from now on it is a flight press (the game sees a finger land).
    public static void ReleaseUiHold() { uiHeld = false; }

    // What the device says right now.
    static bool RawPressed
    {
        get
        {
#if UNITY_EDITOR
            if (PressedOverride != null) return PressedOverride();
#endif
            if (Input.touchSupported && Input.touchCount > 0)
                return Input.touchCount == 1;

            return Input.GetMouseButton(0);
        }
    }

    // ---- a hold carried over a scene load ------------------------------------------------------------------------
//
// Unity resets input state on a scene load: a mouse button still down reads as up until it is released and pressed
// again. The cold open hands a flight in progress to gameS1 (ColdOpenHandOff), so a holding pilot would find the run
// paused. CarryHold, called on the hand-off frame, remembers the pointer is down; IsPressed then stays true until the
// hold really ends: a release is seen (GetMouseButtonUp, a touch's Ended / Canceled phase, or the IMGUI release event
// TouchHoldCarry), the app loses focus, or the device reads "down" again after the reset (it is then the only truth).
// With no carry (every normal run) IsPressed is the device, exactly.
    static HeldCarry carry;

    public static bool CarryActive { get { return carry.Active; } }

    // Remembers a pointer that is down right now across the scene load that follows. True when there was one.
    public static bool CarryHold()
    {
        bool down = IsPressed;
        carry = new HeldCarry();
        if (!down) return false;
        carry.Begin();
        TouchHoldCarry.Watch();
        return true;
    }

    // The carried hold is over (it was let go, or the run it was carried into never came).
    public static void EndCarry() { carry = new HeldCarry(); }

    // The carried pointer was let go on this frame, as far as the device can still tell.
    static bool DeviceReleased
    {
        get
        {
#if UNITY_EDITOR
            if (PressedOverride != null) return false;
#endif
            if (Input.touchSupported && Input.touchCount > 0)
            {
                if (Input.touchCount > 1) return true;   // the touchscreen is reporting: it decides
                TouchPhase phase = Input.GetTouch(0).phase;
                return phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
            }
            return Input.GetMouseButtonUp(0);
        }
    }

    // A second finger on the screen -- the game's only spare input, used to
    // trigger the active ship's power. Falls back to the right mouse button
    // (or space) so it is reachable on desktop and in the editor.
    public static bool SecondaryPressed
    {
        get
        {
#if UNITY_EDITOR
            if (SecondaryOverride != null) return SecondaryOverride();
#endif
            if (Input.touchSupported && Input.touchCount > 0)
                return Input.touchCount >= 2;

            return Input.GetMouseButton(1) || Input.GetKey(KeyCode.Space);
        }
    }

    // True only on the frame the second finger first lands.
    public static bool SecondaryPressedThisFrame
    {
        get
        {
#if UNITY_EDITOR
            if (SecondaryOverride != null) return SecondaryOverride();
#endif
            if (Input.touchSupported && Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                    if (i >= 1 && Input.GetTouch(i).phase == TouchPhase.Began)
                        return true;
                return false;
            }

            return Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Space);
        }
    }

    // Screen-space position of the active finger, or the mouse cursor.
    public static Vector2 Position
    {
        get
        {
#if UNITY_EDITOR
            if (PositionOverride != null) return PositionOverride();
#endif
            if (Input.touchSupported && Input.touchCount > 0)
                return Input.GetTouch(0).position;

            return Input.mousePosition;
        }
    }
}

// The rule of a carried hold (TouchInput.CarryHold), pure. `raw` is what the device reads, `released` that it saw the
// pointer let go on this frame. Asked any number of times in a frame, it answers the same.
public struct HeldCarry
{
    public bool Active { get; private set; }
    public bool Lost { get; private set; }      // the device has read "up" without a release: the load's reset

    public void Begin() { Active = true; Lost = false; }

    public bool Resolve(bool raw, bool released)
    {
        if (!Active) return raw;
        if (released) { Active = false; Lost = false; return raw; }
        if (raw)
        {
            if (Lost) { Active = false; Lost = false; }   // the device reports again: it takes over, still down
            return true;
        }
        Lost = true;
        return true;
    }
}

// Lives only while a hold is being carried (play mode): it hears the release that the reset input state can no
// longer report (IMGUI's own event queue still delivers the button or finger going up), and ends the carry when the
// app loses focus or is suspended, where a release would never be heard at all.
public class TouchHoldCarry : MonoBehaviour
{
    static TouchHoldCarry live;

    public static void Watch()
    {
        if (!Application.isPlaying || live != null) return;
        var go = new GameObject("~TouchHoldCarry") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        live = go.AddComponent<TouchHoldCarry>();
    }

    void Update()
    {
        // (asked every frame, so a release is seen even on a frame nothing else reads the pointer)
        if (TouchInput.CarryActive) { bool held = TouchInput.IsPressed; if (held && TouchInput.CarryActive) return; }
        if (!TouchInput.CarryActive) Destroy(gameObject);
    }

    void OnGUI()
    {
        Event e = Event.current;
        if (e == null) return;
        EventType type = e.rawType;
        if ((type == EventType.MouseUp && e.button == 0) || type == EventType.TouchUp) TouchInput.EndCarry();
    }

    void OnApplicationFocus(bool focused) { if (!focused) TouchInput.EndCarry(); }
    void OnApplicationPause(bool paused) { if (paused) TouchInput.EndCarry(); }
    void OnDestroy() { if (live == this) live = null; }
}
