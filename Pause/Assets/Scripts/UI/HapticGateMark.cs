using UnityEngine;

// The HapticGate brand (December 2026; the marketing repo's hapticgate/marketing/brand/README.md): the mark is seven
// horizontal bars, each nudged sideways from the one above like a haptic ripple, in Pause's red set; with it the
// name, HAPTICGATE, in Martian Mono Bold, ivory on black. It replaced the riveted gate.
//
// The mark is drawn in code from the brand's geometry (a 105 x 105 box, seven 81 x 9 bars, 13 apart), so each bar
// can move on its own and stays crisp at any size; the name is one texture (Resources/HapticGate/hapticgate_wordmark,
// cut from the brand's lockup for dark backgrounds: ten equal letter cells, so it can be typed by column).
//
// The tap: each bar is pushed sideways, TapStagger after the one above, alternating left and right and hardest in the
// middle; a spring pulls it back (velocity += -offset * SpringPull, then * SpringKeep, per 60 fps frame, at most
// SpringCap units off line). The home intro (IntroSim) and the credits (HapticGateLockup) both ripple it.
// Pure: no scene, no Time.
public static class HapticGateMark
{
    public const string WordmarkSlot = "HapticGate/hapticgate_wordmark";

    public const int Bars = 7;
    public const float Box = 105f, BarW = 81f, BarH = 9f;
    public static readonly float[] Left = { 0f, 20.25f, 7.5f, 12f, 16.5f, 3.75f, 24f };
    public static readonly float[] Top = { 9f, 22f, 35f, 48f, 61f, 74f, 87f };
    // The red set (HapticGate, hapticgategames.com, Pause), top to bottom, each a step darker.
    public static readonly Color32[] Red =
    {
        new Color32(0xff, 0x3b, 0x4d, 0xff), new Color32(0xf0, 0x34, 0x4a, 0xff), new Color32(0xe0, 0x2d, 0x45, 0xff),
        new Color32(0xd1, 0x26, 0x40, 0xff), new Color32(0xc2, 0x1f, 0x3a, 0xff), new Color32(0xb2, 0x19, 0x35, 0xff),
        new Color32(0xa3, 0x12, 0x2f, 0xff),
    };
    public static readonly Color32 Ivory = new Color32(0xf3, 0xee, 0xe0, 0xff);
    public const int Letters = 10;   // H A P T I C G A T E

    public const float TapStagger = .028f, SpringPull = .13f, SpringKeep = .74f, SpringCap = 9f, SpringFrame = 1f / 60f;

    // Bar k's push from a tap of strength 1: alternating left (k even) and right, hardest in the middle.
    public static float Push(int k) { return (k % 2 == 1 ? 1f : -1f) * (6f - Mathf.Abs(k - (Bars - 1) * .5f) * .45f); }

    // One 60 fps frame of the spring.
    public static void Spring(ref float x, ref float v)
    {
        v += -x * SpringPull;
        v *= SpringKeep;
        x = Mathf.Clamp(x + v, -SpringCap, SpringCap);
    }

    // Bar k's centre relative to the box's centre, in mark units (x right, y up).
    public static Vector2 BarCentre(int k)
    {
        return new Vector2(Left[k] + BarW * .5f - Box * .5f, Box * .5f - (Top[k] + BarH * .5f));
    }

    public static Sprite Wordmark() { return Resources.Load<Sprite>(WordmarkSlot); }
}
