using UnityEngine;

// The cue's own clock: breathes the frame and the pill ring (quantised levels) and marches the frame's dashes. Runs only while
// the cue's GameObject is active. Unscaled time (the dock's clock); nothing allocates.
public sealed class DockLimitCueBlink : MonoBehaviour
{
    SpriteRenderer frame, ring;
    TextMesh text;
    public int Phase { get; private set; } = -1;
    public float Level { get; private set; }

    public void Bind(SpriteRenderer frameRenderer, SpriteRenderer ringRenderer, TextMesh label)
    {
        frame = frameRenderer; ring = ringRenderer; text = label;
    }

    void Update() { Step(Time.unscaledTime); }

    public void Step(float t)
    {
        float b = LimitBreakCue.Breath(t);
        Level = b;
        int p = LimitBreakCue.DashPhase(t);
        if (frame != null)
        {
            if (p != Phase) frame.sprite = LimitBreakCue.Frame(p);
            Color c = ShipLimitBreak.Electric; c.a = b;
            frame.color = c;
        }
        Phase = p;
        if (ring != null) { Color c = ShipLimitBreak.Electric; c.a = .35f + .65f * b; ring.color = c; }
        if (text != null) { Color c = Color.Lerp(ShipLimitBreak.Electric, ShipLimitBreak.ElectricCore, b); text.color = c; }
    }
}
