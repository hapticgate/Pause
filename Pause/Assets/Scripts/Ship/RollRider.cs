using UnityEngine;

// A POWER'S AURA RIDES THE ROLL TOO. The Hard Shell's dome and the Phase Cloak's rim are pooled attack sprites that follow
// the hull in WORLD space (AttackSprite), not children of the ship, so they are put on the rolled hull's pose here
// (AltitudeShipFx.Pose: the one roll pose the hull, the plumes and the blue shield read): the same offset, tilt, lift and
// pitch, the width a bubble's. Its own scale is remembered as the roll takes it and given back exactly when the roll ends.
// Drawing only: what protects the ship is collisionDetection's cloak / the shell's hit zone on the ship itself.
public struct RollRider
{
    Transform rider;
    Vector3 restScale;
    bool rolled;

    public bool Rolled { get { return rolled; } }

    // After the hull is posed (LateUpdate). `fx`: the aura's transform, null when it is not up.
    public void Follow(Transform fx, Transform ship)
    {
        if (fx != rider)
        {
            // another aura (or none): the old one is a pooled sprite again, upright at its own scale
            if (rolled && rider != null) { rider.localScale = restScale; rider.rotation = Quaternion.identity; }
            rider = fx;
            rolled = false;
        }
        if (fx == null || ship == null) return;
        AltitudeShipFx.RollPose pose;
        bool on = AltitudeShipFx.PoseFor(ship, out pose);
        if (!on)
        {
            if (rolled) { fx.localScale = restScale; fx.rotation = Quaternion.identity; rolled = false; }
            return;
        }
        if (!rolled) { restScale = fx.localScale; rolled = true; }
        Vector3 ls = ship.lossyScale;
        Vector3 at = ship.position;
        fx.position = new Vector3(at.x + pose.offset.x * Mathf.Abs(ls.x), at.y + pose.offset.y * Mathf.Abs(ls.y), fx.position.z);
        fx.rotation = Quaternion.Euler(0f, 0f, pose.tilt);
        fx.localScale = new Vector3(restScale.x * AltitudeShipFx.BubbleAcross(pose.across) * pose.lift, restScale.y * pose.lift * pose.pitchY, restScale.z);
    }
}
