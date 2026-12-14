# Skin hearts: colours make the ship tougher

Buying hull colours (skins) for a ship already improves its weapon
(`ShipWeaponUpgrades`: weapon level = that ship's non-stock colours owned,
0..4). They now also raise the ship's hearts (lives). One tuning block:
`Pause/Assets/Scripts/Ship/SkinHearts.cs`.

## Rule

Max hearts for a run = hull base (`ShipLives.Base` = the ship's ROW in the dock grid, 1 at the top .. 5)
+ colour hearts (per ship, same tier as the weapon)
+ all-skins bonus (every ship, once every skin of every ship is owned),
never past the ship's heart cap (`ShipLives.Cap`, by dock position):

| dock position (`ShipLives.Position`, cheapest first) | cap |
|---|---|
| 1-2 (Neon Comet, Volt Viper) | 3 |
| 3-4 (Lightning, Ligher) | 4 |
| every other standard ship (`ShipLives.StandardCap`) | 10 |
| Paragon, the premium ship (`ShipLives.PremiumCap`) | 12 |

| colours owned for that ship | 0 | 1 | 2 | 3 | 4 |
|---|---|---|---|---|---|
| extra hearts (`ByColoursOwned`) | 0 | +1 | +1 | +2 | +2 |

All-skins bonus (`AllSkinsBonus`): +2 on every ship once all 60 non-stock
skins (15 ships x 4) are owned. This is the "final skin for all ships is
unlocked" condition.

| dock row (base) | ships (price order, 3 per row) | stock | 1-2 colours | 3-4 colours | + all skins |
|---|---|---|---|---|---|
| 1 | Neon Comet, Volt Viper (cap 3) | 1 | 2 | 3 | 3 |
| 1 | Lightning (cap 4) | 1 | 2 | 3 | 4 |
| 2 | Ligher (cap 4) | 2 | 3 | 4 | 4 |
| 2 | Paranoid, Solar Fang | 2 | 3 | 4 | 6 |
| 3 | Ninja, Saboteur, UFO | 3 | 4 | 5 | 7 |
| 4 | Crimson Halo, Dove, Turtle | 4 | 5 | 6 | 8 |
| 5 | Ion Lancer, Jade Phantom, Gold Warden | 5 | 6 | 7 | 9 |

The row is derived, never listed: `SpaceDock.RowOf(id)` = berth slot / 3 + 1
(berths are laid out cheapest first, `DockLayout`, 3 columns). Moving a
ship's price moves its row and so its hearts. Start speed uses the same
grid: `ShipStartSpeed.BaseHud` = 0 / 5 / 10 for columns 1 / 2 / 3, +5 per
colour on top.

Paragon's hearts come from its skin tiers (`PremiumShips`): 10, 10, 11, 11,
12 for 0..4 skins owned (a heart every second skin; every skin still buys
start speed and warheads).

`ShipLives.Most` (9) is the most hearts any standard ship can have (never
past `StandardCap`, 10). `ShipLives.MostHearts` (12, Paragon's top tier) is
the most any ship can have, and the heart orbit is sized for it.

## Details

- The first colour's +1 replaces the old starter-only rule ("Neon Comet: 3
  once it wears a colour"). That rule now applies to every ship.
- Which skin is equipped doesn't matter. Only ownership counts, as with the
  weapon.
- Nothing extra is saved. The bonus is worked out from the owned-skin keys
  (`skinOwned<id>_<n>`), so old saves, cloud restore and restored purchases
  get it automatically. Developer mode owns every skin, so it gets the full
  bonus.
- Every run starts at full hearts at the new max. Heal atoms and Mending undo
  hits, so they can never go over the max.
- The tutorial uses the bare hull (`ShipLives.TutorialMax` = base), so its
  lessons stay the same. (2026-12-07: `ShipLives.TutorialMax` no longer exists in the code; the run's hearts are
  always `ShipLives.Max` (`collisionDetection`), so this rule is not in force.)
- Dock: the heart badge shows the ship's hearts. While you preview an
  unbought colour that adds hearts, it reads e.g. `3+1` with the gain in
  gold. The line under the weapon row shows `START SPD n` on the left and,
  on the right, `HEARTS 4: 3 +1 COLOURS` (or `... +2 SET`), or
  `HEARTS 3: THIS SHIP'S MAX` once the ship is at its cap. While
  previewing, the right side reads `BUY: +1 HEART`. After a purchase the
  popup says `ACQUIRED  +1 HEART` when the purchase added a heart. The
  purchase that completes the set shows a one-time toast: `EVERY SKIN
  OWNED` / `ALL SKINS: UP TO +2 HEARTS`.
- Every gain shown (dock badge, `BUY:` line, purchase message, the upgrade
  offer card) is worked out after the cap (`SkinHearts.GainIfBought`), so a
  capped ship is never promised a heart it can't get.
- First-death heart offer: on the first death of a streak, when the run
  earned more than 50 star dust (the death panel's `+` figure) and the flown
  ship's next colour adds a heart and is affordable, the upgrade offer card
  comes one death early, led by `+1 HEART` and `YOUR NEXT RUN STARTS WITH
  N HEARTS`. It shares the offer's backoff (a decline pushes the normal
  2/4/8 schedule to 4; only offered while no offer was declined this cycle)
  and its Options toggle. The full rule is the header of
  `Shop/UpgradeOfferRules.cs`.
- Codex: each ship's lore lists its hull hearts, the most its colours can
  reach, the most with every skin (only when the set still adds a heart to
  that ship) and its max, plus the colour-heart and all-skins lines.

## Changing the curve

Edit `ByColoursOwned` (one entry per colour count 0..4, never decreasing)
and `AllSkinsBonus` in `SkinHearts.cs`; the caps are `CapByPosition`,
`StandardCap` and `PremiumCap` in `ShipLives.cs`. `ShipLives.Most`, the dock text and
the codex all update from them. `SkinHeartsTest` pins the current numbers
(the per-row numbers and the 9-heart maximum), `ShipLivesTest` the caps and
the everything-owned hearts per ship, `PremiumShipTest` Paragon's tiers, so
update them to match.

## Limit break

Once a ship owns every colour it can be limit broken ([limit-break.md](limit-break.md)): hearts bought on top of the table above, up to 10 on every standard ship (the 3 / 4 caps of the first berths included) and 20 on Paragon. `ShipLives.Max` adds them (`ShipLimitBreak.MaxHearts`); `ShipLives.Cap` stays the pre-break cap and `ShipLives.CapNow` is the cap in force. `ShipLives.MostHearts` stays 12 (leaderboard tags); the heart orbit has room for `ShipLives.MostLimitBroken` (20) and stops widening past 12 hearts (`HeartOrbit.CrowdCapHearts`).
