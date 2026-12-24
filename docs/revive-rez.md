# Revive and the Rez

Added with PR "Revive: watch an ad in loop 1, or use a Rez" (branch `feat/revive-rez`). Code: `ReviveRules` / `ReviveOffer` (Gameplay), `ReviveOfferCard` (UI), `RezStore` / `RezPurchase` (Billing).

## What the player sees

The fatal hit (the one that would take the last heart) is HELD. The world freezes exactly like a drone pick and the REVIVE? card opens over it:

| | Loop 1 (`RunLoop.Index` 0) | Loop 2 and later |
|---|---|---|
| WATCH AD (no Remove Ads) | yes, once a run (rewarded ad, free) | never |
| REVIVE, FREE (Remove Ads owner, in WATCH AD's place) | yes, once a run | yes, if not used yet this run |
| USE A REZ | yes | yes |
| END RUN | yes | yes |

* The Remove Ads perk (`ReviveKind.Perk`): one free revive per run, no ad. It needs only the ownership and an eligible run (not the ad being loaded, the network, the ad shop switch or the 15 ad-free minutes). The card still asks; a held Rez is not touched. Bought or restored mid-run (or arriving from another device) it applies from the next crash, unless that run already had an ad revive. The next run has it again.
* USE A REZ spends one Rez from the inventory. With none held the same button is the store buy (`BUY A REZ  $2.99`, the store's own price) and the run revives the moment the purchase lands.
* END RUN (or Android Back) replays the held hit: the crash goes on as it always did, nothing is spent.
* Nothing is offered in the tutorial or a practice run, when the run is already dead, or when no way exists (loop 2+, no Rez held, no store price).
* A Rez also sells in the Shop (REVIVE section, between BOOSTERS and FREE STAR DUST), with the number held in its title. The Space Dock sells no IAP itself (its GET STAR DUST opens the same Shop), so the Shop is the only store screen.

## What a revive does

Same world, level, loop, score, drones and modules. Full hearts (`collisionDetection.lifeCounter = 0`: the ship's own max, limit breaks included), 2 s of invulnerability (`PlayerInvuln.BeginPostHit`, the lost-heart window), and everything that can hurt the ship in view is cleared (`HazardClear.ReviveWipe`: bodies and hostile shots; bosses and elites stay, the i-frames cover them). The hit still counts as a heart lost: the x2 streak breaks, the hurt tally and boss_no_hit see it. The world then waits for the pilot's finger; the press that flies on spends no pause (`ReviveOffer.FreePress`). Because the offer is raised at the hit, boss fights, elites and every other state a hit can happen in work unchanged; scripted entrances, planetfalls and lift-offs already shield the ship, so no hit (and no offer) happens in them.

## Leaderboards

* The Remove Ads perk is treated exactly like the ad revive below.
* AD revive: the run stays eligible for every normal board. It is counted as nothing special.
* PAID Rez revive: the run is NOT submitted to Top Score (Play Games / Game Center / the shared `main` table). It goes to the existing Power-Ups board (`boosted_runs`) and the shared `power` table instead, exactly like a booster run: `LeaderboardRunTag.PowerRevive` (bit 8) is set on the run, so `PoweredUp` routes it (`LeaderboardService.SubmitRun`, `NewRecordTracker`, `SharedRun`). Rows show `REZ`, `DUST x2 + REZ`, ... (`REZ` / `REZ +n` in the short form; `BOTH` / `ALL 3` stay booster-only); the Power-Ups description reads "Best score in a run that used a booster or a paid Rez revive."
* One caveat inherited from boosters: a run that is backgrounded BEFORE its first Rez use may already have queued its honest pre-revive score on the normal boards; that is the same rule boosters have.
* Achievements, the Atlas Log and local stats are untouched: a revived run counts for them like any run (the hit is recorded as a non-fatal hurt).
* Firestore: `powerUps` on the `power` table is now 1..15 (was 1..7). **Rules must be deployed** (see below); until then a paid-Rez run's shared row is refused by the server (the client keeps it queued) while Play Games / Game Center are unaffected.

## Known limits (decided, not bugs)

* Two devices that each spend a Rez while offline both write `rezUsed = n+1`; the max-merge then reads one spent, so one Rez can come back. That favours the player, never costs them a purchase, and matches how the star dust boosters merge (counters by max). A per-device spend ledger would fix it; not worth the schema for this.
* A pre-revive score can already sit on the normal boards if the app was backgrounded before the Rez was used (see Leaderboards above). It is an honest, lower score of the same run.

## The Rez as a product

* Product id `me.hapticgate.pause.rez` on both stores, consumable, US$2.99.
* `RezStore`: a SET of granted purchase ids (hash of the purchase token / transaction id, like the dust ledger) plus a spent counter. Held = purchases - spent. Cloud save: purchases merge by union, spent by max (`ProgressMerge`), so neither a paid Rez nor a spent one is ever duplicated or lost. A season reset never touches it.
* `RezPurchase.Handle` writes the inventory entry (and saves) BEFORE asking the store to consume, so a kill or a failed consume never pays twice nor loses the Rez; the next owned-purchases query retries the consume. App Store: `AppleStoreRouter` treats it as a consumable (finished after the grant, `AppleStoreLedger`).
* A spend saves before the revive happens, so a kill mid-revive cannot leave "revived, still holding the Rez".
* Not sold for star dust. No cap on how many can be held or used a run.

## Ads

Reuses the one rewarded unit (no new AdMob / LevelPlay unit). `AdController.TryShowRevive`: the revive happens only from the SDK's reward callback (a close alone revives nothing; a reward reported after the close still counts, once). It is not the death token, pays no star dust and does not mark "watched the rewarded ad at this death". A Remove Ads owner is never asked to watch one to revive: the free perk takes its place. Mid-run the rewarded ad is whatever was preloaded before the run started (`AdController` never loads mid-run; the next load starts as soon as a show ends). Not ready / failed / closed early: the card says so and offers the Rez and END RUN.

## Art

The Rez icon `Assets/Art/Resources/ShopIcons/rez.png` (PixelLab, 256x256, a cyan capsule with a lime spark, approved) is in. It shows on the Shop row, the Rez button of the crash card and the Power-Ups rows. Still optional:

* Store icon for the product (optional).

## Console setup (the user does this)

**Google Play Console** (Monetize > In-app products): product id `me.hapticgate.pause.rez`, name "Rez", description "One revive: fly on after a crash. Can be bought as many times as you like.", purchase option `buy`, **Active**, price USD 2.99 (price tier 2.99), same regions as the dust packs. Nothing is marked consumable on Play; the game consumes it after the grant.

**App Store Connect** (In-App Purchases): Consumable, product id `me.hapticgate.pause.rez`, reference name "Rez", display name "Rez", description "One revive: fly on after a crash." (45 characters max), price tier USD 2.99, availability as the packs, a review screenshot (the crash card, or the Shop's REVIVE row), review note from `scripts/appstoreconnect/data/iap_products.json`. Attach it to the 2.0.0 version for review (a first-time IAP is reviewed with a version). `docs/store-products/Pause.storekit` has the local StoreKit test product.

**Firebase**: deploy the updated `firebase/firestore.rules` (`firebase deploy --only firestore:rules`, project of the shared leaderboard). No new indexes. The rules emulator tests (`firebase/rules.test.js`, `test-vectors.json`) cover it.

**Leaderboards**: nothing to create. The Power-Ups board already exists on Play Games and Game Center for Season 3 (`SeasonConfig`); paid-Rez runs use it.

**AdMob / LevelPlay**: nothing (same rewarded unit).

## Tests

`ReviveRezTest` (rules, inventory, purchase, App Store path, cloud merge, board routing, the offer end to end, the card, the Shop row), `AdsTest.ReviveAd`, `ResponsiveLayoutTest` (the card on every device incl. the Flip 7 cover 948x1048 and wide / short windows), `ShopScreenTest`, `PowerUpsLeaderboardTest`, `AppleStoreTest`, firebase `test-vectors.json`. Stills: `ReviveCapture`.
