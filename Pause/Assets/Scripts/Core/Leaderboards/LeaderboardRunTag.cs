using UnityEngine;

// The note kept with a score: which ship the run STARTED with, how many hearts it started and FINISHED with, how many pauses
// it had left, and the skin the ship wore: "s<ship>h<hearts>e<end>p<pauses>k<skin>", e.g. "s7h4e2p3k2" (a run that died ends on
// e0; no k part = default skin). URL-safe and far under Play Games' 64-character tag limit. Everything after the h part is
// optional (older tags still read, with what they lack unknown), and a reader skips "<letter><digits>" fields it does not know
// rather than rejecting the tag.
//
// Run columns, after k: "d<star dust in hundredths>w<worlds cleared>u<power-up bits>r<run score>", e.g. "s7h4e2p3k2d123456w12u3".
// Play Games keeps one sort value per board, so a row's other numbers ride in its tag.
//   - every NORMAL-board run writes d, w and r (so the main leaderboard shows score, dust and worlds from one run); no u.
//   - a POWER-UPS run writes d (all the dust it earned), w and u; no r (its score is the board value). u carries the boosters used
//     (1 dust x2, 2 clear, 4 homing) and 8 = a paid Rez revive. The run boosts of the chests go in a letter of their own, c
//     (1 Chest Haul, 2 Rare Finds): an older reader skips c and still reads u.
// The longest in-range tag is about 46 characters (PowerUpsLeaderboardTest pins it). A tag without the letters reads as
// "not recorded".
//
//   Android  the tag is the Play Games score tag, so every player's row shows their own ship and hearts.
//   iOS      Unity's Social API has no Game Center score context, so other players' rows have no tag; the player's own row
//            is filled from the device-local record LeaderboardService keeps next to the submitted score.
//
public static class LeaderboardRunTag
{
    public const int MaxLength = 64;
    // Most pauses a row can show (two digits); a bigger count reads as unknown.
    public const int MostPauses = 99;
    // Highest skin index a tag carries (two digits); a bigger one reads as the default skin.
    public const int MostSkin = 99;
    // Power-ups board columns. Star dust is in hundredths (9 digits = 9,999,999.99, far past any run); worlds
    // are capped at the store board's upper limit.
    public const long MostDust = 999999999L;
    public const int MostWorlds = 9999;
    // Run score in the r field (10 digits); a bigger one is clamped.
    public const long MostScore = 9999999999L;
    // The bits of the u field: which boosters the run used.
    // PowerRevive: the run used a PAID Rez (the real-money revive, docs/revive-rez.md). It routes the run to the Power-Ups board only,
    // like a booster. An AD revive sets nothing: that run stays on the normal boards.
    public const int PowerDust = 1, PowerClear = 2, PowerHoming = 4, PowerRevive = 8, PowerHaul = 16, PowerFinds = 32,
        PowerAll = PowerDust | PowerClear | PowerHoming | PowerRevive | PowerHaul | PowerFinds;
    // The bits the SHARED board stores: the deployed Firestore rules take run.powerUps 1..15 (firebase/firestore.rules). A run
    // whose only boosts are above that is not written there; it still counts as powered up, so it never reaches a main board.
    public const int SharedPowerAll = PowerDust | PowerClear | PowerHoming | PowerRevive;
    public static bool OnSharedBoard(int powerUps) { return (powerUps & PowerAll) == 0 || (powerUps & SharedPowerAll) != 0; }
    // The HUD / Shop icon name of the Rez. The art is ordered separately (docs/revive-rez.md); without it a row shows the short text.
    public const string RezIconName = "rez";

    // endHearts < 0 = not known: no e part. pauses < 0 = not known: no p part.
    // skin <= 0 (the default skin) writes no k part.
    // The run columns: dust >= 0 = d part, worlds >= 0 = w part, powerUps > 0 = u part (Power-Ups board only),
    // score >= 0 = r part (normal boards only).
    public static string Encode(int ship, int hearts, int endHearts = -1, int pauses = -1, int skin = 0,
                                long dustHundredths = -1, int worlds = -1, int powerUps = 0, long score = -1)
    {
        if (!ShipId.IsValid(ship) || hearts < 1) return "";
        string tag = "s" + ship + "h" + hearts;
        if (endHearts >= 0) tag += "e" + Mathf.Min(endHearts, ShipLives.MostLimitBroken);
        if (pauses >= 0) tag += "p" + Mathf.Min(pauses, MostPauses);
        if (skin > 0) tag += "k" + Mathf.Min(skin, MostSkin);
        if (dustHundredths >= 0) tag += "d" + System.Math.Min(dustHundredths, MostDust);
        if (worlds >= 0) tag += "w" + Mathf.Min(worlds, MostWorlds);
        if ((powerUps & SharedPowerAll) != 0) tag += "u" + (powerUps & SharedPowerAll);
        if ((powerUps & PowerAll) >> 4 != 0) tag += "c" + ((powerUps & PowerAll) >> 4);
        if (score >= 0) tag += "r" + System.Math.Min(score, MostScore);
        return tag;
    }

    // True when the tag is readable; ship / hearts are 0 for what is unknown
    // or out of range (a hearts count a ship can't have).
    public static bool TryParse(string tag, out int ship, out int hearts)
    {
        int end, pauses;
        return TryParse(tag, out ship, out hearts, out end, out pauses);
    }

    // endHearts is -1 when the tag has no (readable) end hearts.
    public static bool TryParse(string tag, out int ship, out int hearts, out int endHearts)
    {
        int pauses;
        return TryParse(tag, out ship, out hearts, out endHearts, out pauses);
    }

    // pauses is -1 when the tag has no (readable) pauses count.
    public static bool TryParse(string tag, out int ship, out int hearts, out int endHearts, out int pauses)
    {
        int skin;
        return TryParse(tag, out ship, out hearts, out endHearts, out pauses, out skin);
    }

    // skin is 0 (the default skin) when the tag has none (an older build) or one that can't be.
    public static bool TryParse(string tag, out int ship, out int hearts, out int endHearts, out int pauses, out int skin)
    {
        long dust;
        int worlds, powerUps;
        return TryParse(tag, out ship, out hearts, out endHearts, out pauses, out skin, out dust, out worlds, out powerUps);
    }

    // dust is -1 and worlds is -1 when the tag has none (every normal-board tag), powerUps is 0 then.
    public static bool TryParse(string tag, out int ship, out int hearts, out int endHearts, out int pauses, out int skin,
                                out long dust, out int worlds, out int powerUps)
    {
        long runScore;
        return TryParse(tag, out ship, out hearts, out endHearts, out pauses, out skin, out dust, out worlds, out powerUps, out runScore);
    }

    // runScore is -1 when the tag has no r field (a Power-Ups tag, or one an older build wrote).
    public static bool TryParse(string tag, out int ship, out int hearts, out int endHearts, out int pauses, out int skin,
                                out long dust, out int worlds, out int powerUps, out long runScore)
    {
        runScore = -1;
        dust = -1;
        worlds = -1;
        powerUps = 0;
        skin = 0;
        ship = 0;
        hearts = 0;
        endHearts = -1;
        pauses = -1;
        if (string.IsNullOrEmpty(tag) || tag.Length > MaxLength || tag[0] != 's') return false;
        int i = 1;
        long s = 0, h = 0;
        int digits = 0;
        while (i < tag.Length && tag[i] >= '0' && tag[i] <= '9' && digits < 4) { s = s * 10 + (tag[i] - '0'); i++; digits++; }
        if (digits == 0 || i >= tag.Length || tag[i] != 'h') return false;
        i++;
        digits = 0;
        while (i < tag.Length && tag[i] >= '0' && tag[i] <= '9' && digits < 4) { h = h * 10 + (tag[i] - '0'); i++; digits++; }
        if (digits == 0) return false;
        long e = -1, p = -1, k = -1, d = -1, w = -1, u = -1, c = -1, r = -1;
        while (i < tag.Length)
        {
            char key = tag[i];
            if (key < 'a' || key > 'z') return false;
            i++;
            long n = 0;
            digits = 0;
            while (i < tag.Length && tag[i] >= '0' && tag[i] <= '9')
            {
                if (digits < 10) n = n * 10 + (tag[i] - '0');   // a longer run is absurd, not an error
                i++; digits++;
            }
            if (digits == 0) return false;   // a field without a number: malformed
            if (key == 'e' && e < 0) e = digits <= 4 ? n : 1000000;
            else if (key == 'p' && p < 0) p = digits <= 4 ? n : 1000000;
            else if (key == 'k' && k < 0) k = digits <= 4 ? n : 1000000;
            else if (key == 'd' && d < 0) d = digits <= 9 ? n : MostDust;
            else if (key == 'w' && w < 0) w = digits <= 4 ? n : 1000000;
            else if (key == 'u' && u < 0) u = digits <= 2 ? n : 0;
            else if (key == 'c' && c < 0) c = digits <= 2 ? n : 0;
            else if (key == 'r' && r < 0) r = digits <= 10 ? n : MostScore;
            // any other letter is a field from a newer build: skipped
        }
        if (ShipId.IsValid((int)s)) ship = (int)s;
        if (h >= 1 && h <= ShipLives.MostLimitBroken) hearts = (int)h;
        if (e >= 0 && e <= ShipLives.MostLimitBroken) endHearts = (int)e;
        if (p >= 0 && p <= MostPauses) pauses = (int)p;
        if (ship != 0 && k >= 1 && k <= MostSkin && ShipSkins.Has(ship, (int)k)) skin = (int)k;
        if (d >= 0 && d <= MostDust) dust = d;
        if (w >= 0 && w <= MostWorlds) worlds = (int)w;
        if (u > 0 && u <= SharedPowerAll) powerUps = (int)u;
        if (c > 0 && c <= PowerAll >> 4) powerUps |= (int)c << 4;
        if (r >= 0 && r <= MostScore) runScore = r;
        return ship != 0 || hearts != 0;
    }

    // Whether the tag records the run's score (the r field): the marker of a tag with the main leaderboard's columns.
    public static bool HasRunScore(string tag)
    {
        int ship, hearts, end, pauses, skin, worlds, powerUps;
        long dust, runScore;
        return TryParse(tag, out ship, out hearts, out end, out pauses, out skin, out dust, out worlds, out powerUps, out runScore) && runScore >= 0;
    }

    // The row's short form: one booster's name, "BOTH" for two, "ALL 3" for three, "REZ" / "REZ +n" with a paid Rez (fits under the score at 16 units).
    public static string PowerUpShort(int powerUps)
    {
        powerUps &= PowerAll;
        int n = (powerUps & PowerDust) != 0 ? 1 : 0;
        if ((powerUps & PowerClear) != 0) n++;
        if ((powerUps & PowerHoming) != 0) n++;
        if ((powerUps & PowerHaul) != 0) n++;
        if ((powerUps & PowerFinds) != 0) n++;
        // A paid Rez is not a booster: it leads the short form ("REZ", "REZ +1" with one booster too) so BOTH / ALL 3 keep their meaning.
        if ((powerUps & PowerRevive) != 0) return n == 0 ? "REZ" : "REZ +" + n;
        return n >= 3 ? "ALL " + n : n == 2 ? "BOTH" : (powerUps & PowerHaul) != 0 ? "HAUL" : (powerUps & PowerFinds) != 0 ? "FINDS" : PowerUpLabel(powerUps);
    }

    // The Shop/HUD icon names of the boosters a row used, in the HUD order (dust, homing, clear); empty for none.
    public static string[] PowerUpIcons(int powerUps)
    {
        powerUps &= PowerAll;
        var list = new System.Collections.Generic.List<string>(3);
        if ((powerUps & PowerDust) != 0) list.Add("booster_dust_x2");
        if ((powerUps & PowerHoming) != 0) list.Add("booster_homing_atoms");
        if ((powerUps & PowerHaul) != 0) list.Add("booster_chest_haul");
        if ((powerUps & PowerFinds) != 0) list.Add("booster_rare_finds");
        if ((powerUps & PowerClear) != 0) list.Add("booster_hazard_clear");
        if ((powerUps & PowerRevive) != 0) list.Add(RezIconName);
        return list.ToArray();
    }

    // "DUST x2", "CLEAR", "HOMING", or the used ones joined by " + " ("DUST x2 + CLEAR"); empty for none. The row shows the short form.
    public static string PowerUpLabel(int powerUps)
    {
        powerUps &= PowerAll;
        string label = "";
        if ((powerUps & PowerDust) != 0) label = "DUST x2";
        if ((powerUps & PowerClear) != 0) label += (label.Length > 0 ? " + " : "") + "CLEAR";
        if ((powerUps & PowerHoming) != 0) label += (label.Length > 0 ? " + " : "") + "HOMING";
        if ((powerUps & PowerHaul) != 0) label += (label.Length > 0 ? " + " : "") + "CHEST HAUL";
        if ((powerUps & PowerFinds) != 0) label += (label.Length > 0 ? " + " : "") + "RARE FINDS";
        if ((powerUps & PowerRevive) != 0) label += (label.Length > 0 ? " + " : "") + "REZ";
        return label;
    }
}
