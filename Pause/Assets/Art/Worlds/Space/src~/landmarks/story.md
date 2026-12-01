# Space landmarks: the Old Courier Lane (story v1, approved 2026-11-30)

The concept sheet is `space_landmarks_concept_sheet_v1`. The code is `SpaceLandmarks.cs`, the test is `SpaceLandmarksTest`, and the art is `courier.png`, built by `build_landmarks_atlas.py`.

## The lane
Before the gateways, haulers flew a courier lane from world to world. Most of the traffic is gone. What is left along the lane is a few things that were parked, wrecked or forgotten at each stretch, and a few stubborn people who stayed.

Each landmark sits on the stretch between the two worlds it belongs to and hints at both. Each one is quiet, with one sign of life (a lamp, a lit window, a drone) and at most one thing drifting away from it.

## The six landmarks

### Space level (loop start, toward Frost): the Halvard Ice Tender
- **Story:** an ice freighter out of Port Halvard (Frost v2) broke its back on the run home. It drifted off the inbound lane and lies wrecked in two halves within sight of Frost.
- **On it:** the stern light still blinks, because its reactor never fully died. Frost crusts the hold covers.
- **What moves:** frozen cargo blocks slip from the split hold and drift one way, along its old heading: down and outward off the edge.
- **When:** it enters from the top once 68 % of the level is flown, at the near planets' depth, and is still crossing as Frost arrives.

### Frost to Verdant leg: the Seed Ark "Verity"
- **Story:** a seed-bank barge carrying Frost's cold-stored seed stock to Verdant was parked halfway when the lane closed. Its keeper stayed aboard.
- **On it:** grow-lights breathe under the greenhouse dome, and the keeper's one window is lit. Frost covers the cold end.
- **What moves:** seed husks puff from a cracked vent on the dome's rim and drift out past the edge.

### Verdant to Ember leg: Hearthwell Prospect
- **Story:** the dead mining claim of the Hearthwell Concession, the Ember company whose ore trains stopped when Cinder Lake drowned its railway (Ember v1). A caretaker grows Verdant seedlings in the hab for Anvil.
- **On it:** one green-lit window, and the claim beacon blinking slowly.
- **What moves:** ore dust sifts from the dead conveyor chute's mouth, up and out.

### Ember to Tide leg: the Long Relay
- **Story:** the relay carried Ember's ore orders out to Tide's ports and Tide's weather reports back.
- **On it:** the dish is turned up, toward Tide (the ship flies up, toward the next planet). One beacon still pings. One solar wing is gone.
- **What moves:** a service drone circles the dish on a fixed loop inside the keep-out.

### Tide to Storm leg: the Wanderer
- **Story:** a water-ice comet that Tide's tide charts mark on every return. The gas giant (Storm) bends its orbit through here.
- **On it:** its coma breathes.
- **What moves:** the comet glides slowly down its edge band. Its tail points away from the sun, which on the sun's far side is always out off the edge and never across the lane.

### Storm to Desert leg: the Dust Road buoys
- **Story:** three lane buoys still mark the approach to Desert, rising inward toward where the gateway planet arrives.
- **On them:**
  - The buoy nearest Desert still blinks amber.
  - The middle buoy flickers.
  - The last buoy is dead: Storm's lightning snapped its mast.
  - The lamp man's skiff is moored at the middle buoy, with its cabin light on.

### Desert to Space (the loop's leg): none
It flows straight into the Space level, which has the Ice Tender and its sky's story site.

## Placement rules (why each thing is where it is)
- **Side:** always the edge opposite the run's sun, so the lit face reads and nothing crowds the sun. The art is drawn for the right edge, lit from the upper left, and mirrored on the left.
  - When the sky's story site fills that edge, the landmark goes to the sun's side, below the sun.
  - The comet never goes there: away from the sun would point its tail across the lane.
- **Lane:** every part stays outside the lane (20 to 80 % of the width), apart from the tips.
- **Leg reveal:** a leg landmark is laid out under the lift-off's clouds, at the first anchor in the upper band that keeps clear of the sky's story site, so it is simply there when the clouds break. From then on it rides the sky, like the story sites, and it leaves under the next planetfall's clouds.
- **Keep-out:** every part holds a keep-out disc. The story sites' checks answer for it, so no planet companion, structure, dock, debris or asteroid enters it.
- **Draw order:** the story sites' orders, above every planet and under the cover boulders and all gameplay.
- **Movers:** every drifting thing starts at its source (the hold breach, the vent, the chute mouth) and moves one way, outward, never into the lane.
- **Lamps:** amber, pale green or white, never red (red is the player's colour) and never pink.
