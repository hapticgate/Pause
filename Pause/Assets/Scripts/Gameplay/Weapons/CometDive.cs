using UnityEngine;

// Neon Comet's ultimate, COMET DIVE (user, 2026-12-08: COMET STREAK's two straight bolts looked like the drones' own
// straight shots, so players could not tell whether the ultimate had fired).
//
// Each comet (ShipLoadout shots: 2, more with upgrades, StreakAngle's lanes, Stagger apart) is a huge blazing comet with
// a roaring crimson tail (PixelLab, Resources/Weapons/CometDive.png: Frames drawings of one comet, cycled on 2s so the
// tail flickers like fire). It leaves the nose angled ArcDegrees out to its side, swings back into its lane at
// TurnDegrees a second and DIVES: it starts at StartSpeed of the loadout's speed and accelerates to DiveSpeed of it. It
// crashes through Pierce ordinary enemies in its line (plus the ship's signature pierce, ShipSignatures.CometPierce),
// sheds a burning trail of embers as it goes, and ends in a crash burst. Boss and elite damage are unchanged: a comet
// stops at the first one and delivers its share (1 / shots), as the streak did.
//
// The projectile is AttackProjectile (Kind.Straight with SetDive); this class is its tuning and art.
public static class CometDive
{
    public const float Stagger = .16f;          // seconds between comets (the streak's)
    public const float ArcDegrees = 12f;        // launched this far out to its side, then swings into its lane
    public const float TurnDegrees = 70f;       // ... at this rate
    public const float StartSpeed = .6f, DiveSpeed = 1.25f;   // of the loadout's speed
    public const float Accel = 34f;             // world units / s^2 toward DiveSpeed
    public const int Pierce = 2;                // ordinary enemies a comet crashes through before the next stops it
    public const float WorldHeight = 2.1f;      // the drawing, head to tail tip
    public const float HeadAt = .8f;            // the head's centre, up the drawing (its pivot: the comet IS its head)
    public const float EmberEvery = .035f, EmberSize = .32f, EmberBack = .25f;
    public const float CrashSize = 1.1f;
    public const float Kick = .05f;             // the camera, as the first comet leaves
    public static readonly Color EmberHot = new Color(1f, .55f, .22f, 1f);
    public static readonly Color EmberDeep = AkiraPalette.Hex(0xD8232C);   // fire, not a tag: its own colour (TagPaletteTest)

    public const int Frames = 3;
    public static readonly int[] FrameTicks = { 2, 2, 2 };
    public const string Path = "Weapons/CometDive";

    static Sprite[] frames;

    public static bool Available { get { return Frame(0f) != null; } }

    // The drawing `age` seconds into the flight (null when the art is missing: the projectile falls back to its strip).
    public static Sprite Frame(float age)
    {
        if (frames == null || frames[0] == null)
        {
            var tex = Resources.Load<Texture2D>(Path);
            if (tex == null) return null;
            frames = new Sprite[Frames];
            float w = tex.width / (float)Frames;
            for (int i = 0; i < Frames; i++)
            {
                frames[i] = Sprite.Create(tex, new Rect(i * w, 0f, w, tex.height), new Vector2(.5f, HeadAt), tex.height, 0, SpriteMeshType.FullRect);
                frames[i].name = "CometDive_" + i;
                frames[i].hideFlags = HideFlags.HideAndDontSave;
            }
        }
        return frames[Mathf.Clamp(WeaponArt.FrameAt(FrameTicks, age, true), 0, Frames - 1)];
    }

    // Pure: the heading comet `i` leaves the nose on, and the lane it swings into (degrees clockwise from straight up).
    public static float LaneDegrees(int i) { return ShipAttackRunner.StreakAngle(i); }
    public static float LaunchDegrees(int i) { return LaneDegrees(i) + (i % 2 == 0 ? -1f : 1f) * ArcDegrees; }

    // Pure: the ordinary enemies comet `i` of loadout `l` crashes through.
    public static int PierceFor(ShipLoadout l, int i) { return Pierce + ShipSignatures.CometPierce(l, i); }

    public static Vector3 Heading(float degrees) { return Quaternion.Euler(0f, 0f, -degrees) * Vector3.up; }
}
