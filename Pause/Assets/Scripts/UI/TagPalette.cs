using UnityEngine;

// The semantic colours of every on-screen tag, banner, badge, chip, popup and plate (user, 2026-12-01: "i really
// wanna do something about all the 'red' themed tags" -> red_tags_proposal_v1, approved). A tag says what it MEANS
// by its colour, so the eye learns one rule:
//
//   DANGER   red      real, immediate danger to the player only: a hit, a lethal hazard, a boss arriving, the denied
//                     climb, death, a destructive button. Used sparingly; the loud ones strobe (Strobe*).
//   WARN     amber    warnings and modifiers: the x3.5 LOW plate (the anchor), ESCAPED, ENTER THE PORTAL, a store
//                     that cannot be reached.
//   INFO     cyan / teal on indigo   system and world messages, tutorial emphasis, selection, primary non-buy actions.
//   REWARD   gold     score, combos, records, NEW. Tags are a gold capsule with ink letters (the death panel's NEW
//                     BEST); text is gold with an ink outline. Gold is yellower than amber (hue ~47 vs ~37).
//   RARE     magenta  elite kills, loops, mega domino (unchanged).
//   NEUTRAL  bone on card     plain labels, titles, ordinary menu buttons (BACK, MENU, NO THANKS).
//
// Kaneda red stays the game's hero / brand colour, but only through Brand / BrandHi, and only for the logo-derived
// pieces (the PAUSED caption, the home menu's cel drop, the pause bars) and the red pause atom's own identity: never
// as a tag's meaning. TagPaletteTest keeps AkiraPalette's reds out of every other script, and keeps Danger to the
// files that draw real danger.
public static class TagPalette
{
    public enum Role { Danger, Warn, Info, Reward, Rare, Neutral }

    // ---- danger ----
    public static readonly Color Danger = AkiraPalette.Red;              // #D8232C: plates, slabs, buttons
    public static readonly Color DangerText = AkiraPalette.RedHi;        // #FF5B45: type on the night sky
    public static readonly Color DangerShade = AkiraPalette.RedShadow;   // #86121F: a plate's foot, the strobe's off pose

    // ---- warn ----
    public static readonly Color Warn = AkiraPalette.Amber;              // #FFB43C
    public static readonly Color WarnShade = AkiraPalette.SodiumShadow;  // #A9481A

    // ---- info ----
    public static readonly Color Info = AkiraPalette.Cyan;               // #6EF2EE: type, selection
    public static readonly Color InfoPlate = AkiraPalette.Teal;          // #1FB5B9: a filled button / band
    public static readonly Color InfoSlab = AkiraPalette.Indigo1;        // #2A2E6B: a title slab's body
    public static readonly Color InfoDeep = AkiraPalette.TealShadow;     // #0F5E6A: a selected row / tab / filled action under bone type

    // ---- reward ----
    public static readonly Color Reward = AkiraPalette.Hex(0xFFD84A);
    public static readonly Color RewardShade = AkiraPalette.Hex(0xB7790F);

    // ---- rare ----
    public static readonly Color Rare = AkiraPalette.Magenta;            // #FF2E88

    // ---- neutral ----
    public static readonly Color Neutral = AkiraPalette.Bone;            // #F4EAD4
    public static readonly Color NeutralPlate = AkiraPalette.Card;       // #151B30
    public static readonly Color Muted = AkiraPalette.Muted;             // #8C93B8: unavailable, locked
    public static readonly Color Ink = AkiraPalette.Ink;                 // every tag's outline

    // ---- brand / identity (not a tag meaning) ----
    public static readonly Color Brand = AkiraPalette.Red;
    public static readonly Color BrandHi = AkiraPalette.RedHi;

    public static Color Text(Role role)
    {
        switch (role)
        {
            case Role.Danger: return DangerText;
            case Role.Warn: return Warn;
            case Role.Info: return Info;
            case Role.Reward: return Reward;
            case Role.Rare: return Rare;
            default: return Neutral;
        }
    }

    // ---- title slabs: DeathPanel/dp_slab and its exact palette swaps ----
    // (dp_slab is painted in exactly three colours, RedHi top band, Red body, Ink; each variant swaps the first two)
    public const string SlabDanger = "DeathPanel/dp_slab";          // RedHi / Red
    public const string SlabInfo = "DeathPanel/dp_slab_info";       // Teal / Indigo1 (also the neutral title slab)
    public const string SlabWarn = "DeathPanel/dp_slab_warn";       // Amber / SodiumShadow
    public const string SlabReward = "DeathPanel/dp_slab_reward";   // Reward / RewardShade

    public static string Slab(Role role)
    {
        switch (role)
        {
            case Role.Danger: return SlabDanger;
            case Role.Warn: return SlabWarn;
            case Role.Reward: return SlabReward;
            default: return SlabInfo;
        }
    }

    // The colour a slab is drawn in when its sprite is missing (a stripped build, a test without Resources).
    public static Color SlabFallback(Role role)
    {
        switch (role)
        {
            case Role.Danger: return Danger;
            case Role.Warn: return WarnShade;
            case Role.Reward: return RewardShade;
            default: return InfoSlab;
        }
    }

    // ---- the danger strobe ----
    // Only a plate and its type strobe, never the screen. StrobeHz full on/off cycles a second: under the 3 flashes a
    // second photosensitivity limit (WCAG 2.3.1), with margin. On a clock that holds while the world is paused.
    public const float StrobeHz = 2.5f;
    public static bool StrobeOn(float seconds)
    {
        if (seconds < 0f) return true;
        return Mathf.FloorToInt(seconds * StrobeHz * 2f) % 2 == 0;
    }

    // A CanvasRenderer multiplier that takes Danger to DangerShade (the "blood" pose) and leaves ink near ink.
    public static readonly Color StrobeDim = new Color(DangerShade.r / Danger.r, DangerShade.g / Danger.g, DangerShade.b / Danger.b, 1f);

    public static Color StrobeTint(float seconds) { return StrobeOn(seconds) ? Color.white : StrobeDim; }

    // The strobe's clock step: real time, but none while the world is frozen (a PAUSE holds the strobe in its pose,
    // as BossEncounter.WorldRealDt holds the boss intro).
    public static float StrobeDt(float unscaledDt) { return StrobeDt(unscaledDt, Time.timeScale); }
    public static float StrobeDt(float unscaledDt, float timeScale) { return timeScale > .0001f ? unscaledDt : 0f; }

    // ---- tests ----
    public static bool IsDangerRed(Color c)
    {
        return Near(c, Danger) || Near(c, DangerText) || Near(c, DangerShade);
    }

    static bool Near(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < .02f && Mathf.Abs(a.g - b.g) < .02f && Mathf.Abs(a.b - b.b) < .02f;
    }
}
