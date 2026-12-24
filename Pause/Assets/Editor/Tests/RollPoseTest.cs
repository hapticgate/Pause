using UnityEngine;

// EVERY SHIELD TURNS WITH THE HULL (AltitudeShipFx.Pose / PlaceBubble, ShipShield.FollowRoll, RollRider).
//   one pose     the stand-in hull, the plumes and the shields all read AltitudeShipFx.Pose
//   the shield   on every ship: the blue shield's offset, tilt, lift and pitch equal the drawn hull's at several points of
//                the turn; its width is a bubble's (never under BubbleEdge: no line at the edge-on moment); a glint runs
//                round its rim; upright again the frame the roll ends
//   auras        the Hard Shell's dome and the Phase Cloak's rim (world-space sprites) ride the same pose and get their own
//                scale back exactly
//   protection   the shield's hit zone (a collider on the SHIP) and the ship's own transform never change during a roll
//   scripts/unity-batch.sh -executeMethod AllTests.RunSuites -suites RollPoseTest
public static class RollPoseTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[ROLLPOSE] PASS  " : "[ROLLPOSE] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            TheBubble();
            EveryShip();
            Auras();
            Wiring();
        }
        finally { PauseFunFixture.Cleanup(); }
        Debug.Log("[ROLLPOSE] failures: " + fails);
        return fails;
    }

    static void TheBubble()
    {
        Check("a bubble face on is its full width, edge on still " + AltitudeShipFx.BubbleEdge + " of it, and the same from behind",
              AltitudeShipFx.BubbleAcross(1f) == 1f && Mathf.Approximately(AltitudeShipFx.BubbleAcross(0f), AltitudeShipFx.BubbleEdge) && AltitudeShipFx.BubbleAcross(-1f) == 1f &&
              AltitudeShipFx.BubbleEdge >= .5f && AltitudeShipFx.BubbleEdge < 1f);
        var t = new GameObject("~bubble").transform;
        var rest = new Vector3(0f, 0f, -.01f);
        var pose = new AltitudeShipFx.RollPose { on = true, turning = true, across = 0f, lift = 1.1f, pitchY = .9f, tilt = 12f, offset = new Vector2(.2f, -.1f), degrees = 90f };
        AltitudeShipFx.PlaceBubble(t, pose, rest, Vector3.one);
        Check("placed: the pose's offset (its own depth kept), tilt, lift and pitch; the bubble's width",
              Mathf.Approximately(t.localPosition.x, .2f) && Mathf.Approximately(t.localPosition.y, -.1f) && Mathf.Approximately(t.localPosition.z, -.01f) &&
              Mathf.Abs(Mathf.DeltaAngle(t.localEulerAngles.z, 12f)) < .01f && Mathf.Approximately(t.localScale.y, 1.1f * .9f) &&
              Mathf.Approximately(t.localScale.x, AltitudeShipFx.BubbleEdge * 1.1f));
        AltitudeShipFx.PlaceBubble(t, AltitudeShipFx.Upright, rest, Vector3.one);
        Check("upright: exactly at rest", t.localPosition == rest && t.localRotation == Quaternion.identity && t.localScale == Vector3.one);
        Object.DestroyImmediate(t.gameObject);
    }

    static readonly float[] Points = { .1f, .25f, .4f, .5f, .6f, .75f, .9f };

    static void EveryShip()
    {
        int ships = 0, good = 0;
        string bad = "";
        float narrowest = 1f;
        bool glint = false;
        for (int id = ShipId.First; id <= ShipId.Last; id++)
        {
            PauseFunFixture.Fresh();
            var ship = new GameObject("ship" + id, typeof(SpriteRenderer), typeof(BoxCollider2D));
            spawnShips.ApplyHull(ship, id);
            ship.transform.position = new Vector3(.3f, -2f, 0f);
            var hull = ship.GetComponent<SpriteRenderer>();
            if (hull.sprite == null) { Object.DestroyImmediate(ship); continue; }
            ships++;
            var shield = ShipShield.For(ship);
            shield.remainingOverride = 5f;
            shield.Show();
            shield.Tick(ShipShield.AnticipationTime + ShipShield.ZipTime + .05f);
            var root = shield.Visual.transform;
            var zone = shield.ShieldCollider;
            Bounds zoneBefore = zone != null ? zone.bounds : new Bounds();
            bool zoneOn = zone != null && zone.enabled;
            int points = zone != null ? zone.GetTotalPointCount() : 0;
            Vector3 shipPos = ship.transform.position, shipScale = ship.transform.localScale;
            AltitudeShipFx.ShipOverride = ship;
            string why = "";
            if (!AltitudeShipFx.BeginPerfectRoll(id % 2 == 0 ? 1 : -1)) why += " no roll";
            float at = 0f;
            foreach (float u in Points)
            {
                float step = u * AltitudeShipFx.PerfectRollSeconds - at;
                while (step > 1e-5f) { float d = Mathf.Min(step, .05f); AltitudeShipFx.StepCosmetic(d); step -= d; at += d; }
                shield.FollowRoll();
                var stand = AltitudeShipFx.StandIn;
                var pose = AltitudeShipFx.Pose;
                if (stand == null || !pose.on) { why += " no stand-in at " + u; break; }
                var st = stand.transform;
                bool same = Mathf.Abs(root.localPosition.x - st.localPosition.x) < 1e-4f && Mathf.Abs(root.localPosition.y - st.localPosition.y) < 1e-4f &&
                            Quaternion.Angle(root.localRotation, st.localRotation) < .01f &&
                            Mathf.Abs(root.localScale.y - st.localScale.y) < 1e-4f &&
                            Mathf.Abs(root.localScale.x - AltitudeShipFx.BubbleAcross(pose.across) * pose.lift) < 1e-4f;
                if (!same) why += " pose differs at " + u;
                if (!shield.Rolled) why += " not rolled at " + u;
                narrowest = Mathf.Min(narrowest, root.localScale.x);
                if (shield.SweepArc >= 0f) glint = true;
                // the protection: the zone is the ship's own collider, where and what it was
                if (zone != null && (zone.enabled != zoneOn || zone.GetTotalPointCount() != points || (zone.bounds.center - zoneBefore.center).sqrMagnitude > 1e-8f || (zone.bounds.size - zoneBefore.size).sqrMagnitude > 1e-8f))
                    why += " hit zone changed at " + u;
                if (ship.transform.position != shipPos || ship.transform.localScale != shipScale || ship.transform.rotation != Quaternion.identity) why += " ship moved at " + u;
                if (zone != null && zone.transform != ship.transform) why += " zone not on the ship";
            }
            for (int i = 0; i < 20 && AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None; i++) AltitudeShipFx.StepCosmetic(.05f);
            shield.FollowRoll();
            if (root.localScale != Vector3.one || root.localRotation != Quaternion.identity || Mathf.Abs(root.localPosition.x) > 1e-6f || Mathf.Abs(root.localPosition.y) > 1e-6f || shield.Rolled || shield.SweepArc >= 0f)
                why += " not upright after";
            if (!hull.enabled) why += " hull left hidden";
            if (why.Length == 0) good++; else bad += " [ship " + id + ":" + why + "]";
            shield.Hide();
            AltitudeShipFx.Reset();
            Object.DestroyImmediate(ship);
        }
        Check("every ship has a hull to roll (" + ships + " of " + (ShipId.Last - ShipId.First + 1) + ")", ships == ShipId.Last - ShipId.First + 1);
        Check("on all " + ships + " ships the blue shield's pose equals the drawn hull's at " + Points.Length + " points of the turn, the hit zone and the ship never change, and it is upright after" + bad, good == ships && ships > 0);
        Check("the bubble never collapses: its narrowest through the turn is " + narrowest.ToString("0.00") + " of its width", narrowest >= AltitudeShipFx.BubbleEdge - .001f);
        Check("a glint runs round the rim while it turns", glint);

        // interrupted: the shield let go in the middle of a roll is put back upright
        PauseFunFixture.Fresh();
        var s2 = new GameObject("ship1", typeof(SpriteRenderer), typeof(BoxCollider2D));
        spawnShips.ApplyHull(s2, ShipId.First);
        var sh = ShipShield.For(s2);
        sh.remainingOverride = 5f;
        sh.Show();
        AltitudeShipFx.ShipOverride = s2;
        AltitudeShipFx.BeginPerfectRoll(1);
        AltitudeShipFx.StepCosmetic(.05f); AltitudeShipFx.StepCosmetic(.05f); AltitudeShipFx.StepCosmetic(.05f);
        sh.FollowRoll();
        bool mid = sh.Rolled && sh.Visual.transform.localScale.x < .999f;
        sh.Hide();
        Check("a shield that ends in the middle of a roll is left upright for its next use", mid && !sh.Rolled && sh.Visual.transform.localScale == Vector3.one && sh.Visual.transform.localRotation == Quaternion.identity);
        AltitudeShipFx.Reset();
        Check("... and so is the hull when the roll is cut short", s2.GetComponent<SpriteRenderer>().enabled && AltitudeShipFx.StandIn == null);
        Object.DestroyImmediate(s2);
    }

    static void Auras()
    {
        PauseFunFixture.Fresh();
        var ship = new GameObject("ship1", typeof(SpriteRenderer));
        spawnShips.ApplyHull(ship, ShipId.First);
        ship.transform.position = new Vector3(-.4f, -1f, 0f);
        var aura = new GameObject("~ShellAura").transform;
        aura.position = ship.transform.position;
        aura.localScale = Vector3.one * 1.08f;
        var rider = new RollRider();
        rider.Follow(aura, ship.transform);
        Check("no roll: the aura is left exactly as its own code put it", !rider.Rolled && aura.localScale == Vector3.one * 1.08f);
        AltitudeShipFx.ShipOverride = ship;
        AltitudeShipFx.BeginPerfectRoll(1);
        float narrow = 9f; bool same = true;
        for (int i = 0; i < 9; i++)
        {
            AltitudeShipFx.StepCosmetic(.05f);
            if (AltitudeShipFx.Rolling == AltitudeShipFx.Roll.None) break;
            aura.position = ship.transform.position;   // (its own follow, every frame)
            rider.Follow(aura, ship.transform);
            var pose = AltitudeShipFx.Pose;
            var st = AltitudeShipFx.StandIn.transform;
            same &= rider.Rolled && Quaternion.Angle(aura.rotation, st.rotation) < .01f &&
                    Mathf.Abs(aura.localScale.y - 1.08f * pose.lift * pose.pitchY) < 1e-4f &&
                    Mathf.Abs(aura.localScale.x - 1.08f * AltitudeShipFx.BubbleAcross(pose.across) * pose.lift) < 1e-4f &&
                    ((Vector2)(aura.position - st.position)).sqrMagnitude < 1e-8f;
            narrow = Mathf.Min(narrow, aura.localScale.x / 1.08f);
        }
        Check("the dome / rim rides the same pose every frame: the hull's place, tilt, lift and pitch, a bubble's width (narrowest " + narrow.ToString("0.00") + ")", same && narrow >= AltitudeShipFx.BubbleEdge - .001f && narrow < .95f);
        for (int i = 0; i < 20 && AltitudeShipFx.Rolling != AltitudeShipFx.Roll.None; i++) AltitudeShipFx.StepCosmetic(.05f);
        rider.Follow(aura, ship.transform);
        Check("the roll over: its own scale back exactly, upright", !rider.Rolled && aura.localScale == Vector3.one * 1.08f && aura.rotation == Quaternion.identity);
        AltitudeShipFx.BeginPerfectRoll(1);
        AltitudeShipFx.StepCosmetic(.1f);
        rider.Follow(aura, ship.transform);
        rider.Follow(null, ship.transform);
        Check("the aura ending mid-roll (a pooled sprite going back): upright at its own scale", aura.localScale == Vector3.one * 1.08f && aura.rotation == Quaternion.identity);
        AltitudeShipFx.Reset();
    }

    static void Wiring()
    {
        string fx = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Worlds/Altitude/AltitudeShipFx.cs"));
        Check("the pose is written where the stand-in hull is drawn, once", fx.Contains("Pose = new RollPose") && fx.IndexOf("Pose = new RollPose") == fx.LastIndexOf("Pose = new RollPose"));
        string shield = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/ShipShield.cs"));
        Check("the blue shield follows it after the hull is posed (LateUpdate), on any clock", shield.Contains("void LateUpdate() { FollowRoll(); }") && shield.Contains("AltitudeShipFx.PlaceBubble("));
        string powers = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Gameplay/Weapons/SecretPowers.cs"));
        Check("the Hard Shell's dome and the Phase Cloak's rim follow it too", powers.Contains("shellRoll.Follow(") && powers.Contains("cloakRoll.Follow(") && powers.Contains("void LateUpdate() { FollowRoll(); }"));
        string thruster = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/ShipThruster.cs"));
        Check("the plumes ride the same stand-in (FlameAt), as before", thruster.Contains("AltitudeShipFx.FlameAt("));
        string hit = TestHarness.StripComments(System.IO.File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs"));
        Check("nothing about a hit reads the pose", !hit.Contains("AltitudeShipFx.Pose") && !hit.Contains("PlaceBubble"));
    }
}
