using UnityEngine;

// THE SHIP'S OWN DUST PULL. Star dust that drifts within a small radius of the hull is drawn in and caught, with no
// magnet atom needed. The flight is MagnetPull's (its dust speeds, its per-pickup dust cache; MagnetPull.AmbientStep
// runs it), this class only decides HOW FAR and HOW FAST.
//
//   RADIUS   Radius = clamp(BaseRadius + the sum of the bonuses below, BaseRadius, MaxRadius), in world units from the
//            hull centre, independent of the ship's scale and of the dust sprite's size. ADDITIVE, one cap.
//              BaseRadius   every ship: 1.2 u (about 1.5 hulls in play: the flown hull is 0.78 u, the catch reach 0.36 u)
//              SCAVENGER    (Magnet drone) its reach ladder (DroneWave2Tuning.MagnetReach) as a bonus: +1.4, +2.1, ... up to
//                           the cap at L5+
//              TRACTOR      (module) +0.35 u a level, up to +2.45 (RosterTexts.TractorReach)
//              SALVAGE FLEET (the Scavenger's evolution) +4.8 u: the whole cap, so evolving never loses reach
//              TOP TIERS    Scavenger L5+ and Salvage Fleet lift the cap to NearScreenRadius: 85% of the view height (14.8 u on
//                           1080x2520, 11.2 u on 1080x1920, 8.5 u on 948x1048 and wide screens)
//              MaxRadius    6.0 u (every other combination): a bit under half the screen's height, wider than the playfield's half width, so even a
//                           full build never hoovers the whole screen (the timed magnet atom and the climb's vacuum do that)
//   SPEED    stateless (no per-dust state): eased by how deep the piece is, EdgeSpeed (8 u/s) at the rim up to MagnetPull's
//            DustSpeedEnd at the hull. The piece accelerates as it falls in.
//   WHAT     star dust only (MagnetPull.IsDust: the three star sizes and the fractional bits). Hearts, atoms, chests and
//            shields are not drawn in by the ship's own pull; the Scavenger and Tractor still draw those in on their own
//            (their old loops), and the timed pulls (magnet atom, Gold Magnet, the climb's vacuum) are unchanged.
public static class DustReach
{
    public const float BaseRadius = 1.2f;
    public const float MaxRadius = 6f;
    public const float EdgeSpeed = MagnetPull.DustSpeedStart;   // u/s at the rim: above the dust's own drift, so no mover wins the tug
    public const float FleetBonus = MaxRadius - BaseRadius;     // SALVAGE FLEET (replaces the Scavenger it evolves from, so it is never weaker: the full cap)

    // Pure: the radius for the given bonuses (a negative one counts as none).
    public static float RadiusFor(float scavenger, float tractor, float fleet)
    {
        float r = BaseRadius + Mathf.Max(0f, scavenger) + Mathf.Max(0f, tractor) + Mathf.Max(0f, fleet);
        return Mathf.Clamp(r, BaseRadius, MaxRadius);
    }

    // ---- the top tiers: NEAR THE WHOLE SCREEN ----
    // The Scavenger's whole-screen tiers (L5+, DroneWave2Tuning.MagnetReach >= 50) and Salvage Fleet pull star dust from almost the
    // whole view instead of stopping at MaxRadius: NearScreenShare of the visible height from the ship (the camera shows 17.4 u
    // at 1080x2520, 13.2 at 1080x1920, 10 u on 948x1048 and on wide screens). The ship sits near the bottom, so dust in the
    // far corners and along the top edge stays put. A view-relative cap, so every aspect ratio covers the same share of it.
    public const float NearScreenShare = .85f;
    // A MagnetReach entry at or above this is the drone's "every pickup on screen" tier (the table holds 99 there).
    public const float WholeScreenReach = 50f;
    // (Sized from the view's HEIGHT only: the playfield is rail-limited to about 7.4 u wide, so a wide window is not chased.)

    public static float NearScreenRadius(float viewHeight)
    {
        return NearScreenShare * Mathf.Clamp(viewHeight, MagnetCombo.MinViewHeight, MagnetCombo.MaxViewHeight);
    }

    public static bool WholeScreenTier(int scavengerLevel)
    {
        return scavengerLevel > 0 && DroneWave2Tuning.MagnetReach[Mathf.Clamp(scavengerLevel, 1, DroneTypes.MasteryLevel)] >= WholeScreenReach;
    }

    // Pure: RadiusFor, lifted to the near-screen radius for a top-tier source (never below what the bonuses give).
    public static float RadiusFor(float scavenger, float tractor, float fleet, bool topTier, float viewHeight)
    {
        float r = RadiusFor(scavenger, tractor, fleet);
        return topTier ? Mathf.Max(r, NearScreenRadius(viewHeight)) : r;
    }

    // Is a top-tier source flying right now?
    public static bool TopTier
    {
        get { return RunLevel.Active && (WholeScreenTier(DroneBuild.ActiveLevel(DroneType.Magnet)) || DroneBuild.ActiveLevel(DroneType.SalvageFleet) > 0); }
    }

    // The Scavenger's bonus at drone level `level` (0 = not flying).
    public static float ScavengerBonus(int level)
    {
        if (level <= 0) return 0f;
        return Mathf.Min(MaxRadius, DroneWave2Tuning.MagnetReach[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)]);
    }

    // The pull radius right now: the base, plus what the squad flies (only while a run is on).
    public static float Radius
    {
        get
        {
            if (!RunLevel.Active) return BaseRadius;
            int scav = DroneBuild.ActiveLevel(DroneType.Magnet);
            bool fleet = DroneBuild.ActiveLevel(DroneType.SalvageFleet) > 0;
            bool top = fleet || WholeScreenTier(scav);
            return RadiusFor(ScavengerBonus(scav), RosterTexts.TractorReach(DroneBuild.ActiveLevel(DroneType.Tractor)),
                             fleet ? FleetBonus : 0f, top, top ? ShipTargets.View().height : 0f);   // (the view is read only for a top tier; cached per frame)
        }
    }

    // How fast a piece `dist` from the hull moves in a pull of `radius` (u/s): smoothstep from the rim to the hull.
    public static float PullSpeed(float dist, float radius)
    {
        float depth = 1f - Mathf.Clamp01(dist / Mathf.Max(.01f, radius));
        float k = depth * depth * (3f - 2f * depth);
        return Mathf.Lerp(EdgeSpeed, MagnetPull.DustSpeedEnd, k);
    }
}
