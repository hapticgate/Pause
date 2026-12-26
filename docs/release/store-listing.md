# Google Play store listing draft

> **2.0.0 text (refreshed 2026-12-25 against master 911fa365, build 10045).** It is NOT submitted: the owner pastes it into the consoles (order and steps: [launch-200-checklist.md](launch-200-checklist.md)). Pause is free on both stores, with ads and in-app purchases. The store title is "Pause: Survivors Space Shooter" (renamed 2026-12-22; ships with 2.0.0).

Package `me.hapticgate.pause`. Default language: English (US). Where each figure comes from: "Claim sources" below. Not mentioned in listing text: any price, a ship count (a later ship change would make it wrong).

## App title (max 30)

`Pause: Survivors Space Shooter` (30 chars)

## Short description (max 80)

`Ride rails, dodge attacks, build a drone squad and survive eight worlds.` (72 chars)

## Full description (max 4000)

The text is under "Paste-ready" (2360 characters).

Do not add: "multiplayer", "no ads", "no in-app purchases", "pay once", a price, a ship count, any pink wording (pink is only Space's cue colour), "hand-made" or "hand-drawn" (the art is partly AI-assisted: say "pixel art"). "Original soundtrack" is true (audio engineer credited in the README). Say ATLAS LOG, never "Atlas Log".

## Claim sources

Paths are under `Pause/Assets/`.

| Claim | Source |
|---|---|
| Eight worlds, Spire on in release | `Scripts/Worlds/WorldManager.cs:135` (`SpireInRelease = true`), `:160-161` (live world count) |
| A run starts with one drone, the ship's own; no start pick | `Scripts/Gameplay/Progression/DroneStarters.cs:3-6`, `Scripts/Gameplay/Weapons/DroneSquad.cs:10-12` |
| Up to six drones | `Scripts/Gameplay/Weapons/DroneSquad.cs:17` |
| 18 drones, 19 modules, 20 evolutions, 100 fusions | `Editor/Tests/RosterV3Test.cs:69` |
| Fusions boosted past the stronger parent | `Scripts/Gameplay/Roster/FusionPower.cs:3-23` |
| Achievements: 69 in the stores (98 in the catalogue, 96 live in game) | `Editor/Tests/AchievementCatalogTest.cs:40,49,116` |
| Elites: 41 (5 in Spire); no total is claimed | `Art/Resources/Elites/Defs/*.json`; Spire names `Scripts/Gameplay/Elites/SpireElites.cs` |
| Boss health bar in three sections; tougher per world (x2 to x3.5). Boss size is unchanged | `Scripts/Bosses/BossSectionBar.cs:16`, `BossConfig.cs:84-94,166` |
| Upgrade queue, on by default | `Scripts/Gameplay/Progression/UpgradeQueue.cs:37` |
| Random Mode | `Scripts/Core/RandomMode.cs:3-16` |
| Chests shake and break open; elites drop one 17% of the time | `Scripts/Gameplay/Progression/DroneChestOpening.cs:3-7`, `DronePickDeck.cs:63` |
| Chest Haul (+50%, 700 star dust), Rare Finds (+50%, 500) | `Scripts/Boosters/Boosters.cs:14-15,51,53` |
| Perfect Pause (last 0.14 s) | `Scripts/Ship/PerfectPause.cs:3-5,32` |
| Speed carries into the next world | `Scripts/Gameplay/SpeedRamp.cs:81-90` |
| Free revive with Remove Ads, once a run | `Scripts/Gameplay/ReviveRules.cs:27`, `Scripts/Shop/ShopCatalog.cs:56` |
| Rez, US$2.99 (not in listing text) | `Scripts/Billing/RezPurchase.cs:20-22` |
| Season refund: 65% of earned star dust spent, 100% of bought | `Scripts/Core/SeasonConfig.cs:45`, `Season2Migration.cs:165-167`; what resets `SeasonConfig.cs:197` |

"Smoother big fights" rests on PR #745's performance changes (`Scripts/Gameplay/Pickups/spawnGoodStuff.cs:339` and others); #745 says it was not yet run on a phone, so check it on the release build before publishing.

## Paste-ready

Title (30 of 30):

```
Pause: Survivors Space Shooter
```

Short description (72 of 80):

```
Ride rails, dodge attacks, build a drone squad and survive eight worlds.
```

Full description (2360 of 4000):

```
Pause is a survival game about reading danger and staying alive, with a squad of drones at your side.

You fly a ship along glowing rails through space and far beyond. Lift your finger to spend a pause and stop time. Watch for the warnings, slide to safety and keep going. Lift just before a hit and it is a Perfect Pause, which is not spent. When it gets tight, lean on your shield and its shockwave.

EIGHT WORLDS, ONE ENDLESS JOURNEY
Cross Space, Frost, Verdant, Ember, Tide, Storm, Desert and Spire, a tower city above the clouds. Each world has its own look, music, enemies, rails and boss. Land on a planet, fight your way through, lift off and fly on. After the last world the journey loops back to Space. How many loops can you survive?

BUILD A SQUAD OF DRONES
Every run starts with one drone: your ship's own. Level up mid-run to add more, up to six, and make them stronger. 18 drones and 19 modules mix into 20 evolutions, and two maxed evolutions fuse into one of 100 legendary fusions.

UPGRADE ON YOUR TERMS
Level-ups and chests wait for you until you pause. Prefer surprises? Pick Random Mode in the Space Dock and upgrades arrive on the fly.

BOSSES, ELITES AND LOOT
Every world ends in a tough boss with its own attacks and a health bar in three sections. Elite ships hunt you along the way, each with a signature move. Elite chests and boss vaults shake, burst open and hand out upgrades.

SHIPS, SKINS AND STAR DUST
Collect star dust during your runs and spend it in the shop on new ships, hull skins and boosters. Each ship flies and fights a little differently.

THE ATLAS LOG
Enemies, elites, bosses, worlds, drones and the recipes you find are recorded in the ATLAS LOG, with their art and notes.

SEASON 3, ACHIEVEMENTS AND LEADERBOARDS
Season 3 brings fresh leaderboards. Sign in with Google Play Games to unlock achievements, compete on the Top Score and Power-Ups boards, and keep your progress safe with cloud save across devices. Signing in is optional; you can play offline.

NEON PIXEL ART
Pixel art with glowing neon lighting, animated backdrops, planets and cities, and an original soundtrack.

FREE TO PLAY
Pause is free and shows ads. Optional purchases remove the forced ads (and add one free revive every run), give you a Rez to fly on after a crash, add star dust, or unlock the premium Paragon ship.

Made by Sina Serati.
```

## App Store listing (iOS, same facts)

Name (30 of 30):

```
Pause: Survivors Space Shooter
```

Subtitle (28 of 30):

```
Eight worlds. Build a squad.
```

Promotional text (161 of 170):

```
New in 2.0.0: an eighth world, upgrades that wait for you, Random Mode, stronger fusions and chests that burst open. Season 3 is here. Read the warning. Survive.
```

Keywords (82 of 100, comma-separated, no spaces):

```
arcade,space,shooter,drone,survival,pixel,bullet,boss,roguelike,rails,planet,dodge
```

Description: the full description above, with one change. In the SEASON 3 paragraph replace "Google Play Games" with "Game Center".

Apple needs the age rating, privacy answers and review notes from `app-store-connect-setup.md` and `app-privacy-ios.md` (the app shows ads: the nutrition label must say so).

## Graphics assets

| Asset | Size | Source |
|---|---|---|
| App icon | 512x512 PNG (32-bit) | `Pause/Assets/Art/AppIcon/OrbitalRail` master (1024 master, downscale) |
| Feature graphic | 1024x500 | needs a new render: ship on a rail in front of the ringed city planet (Space), title on the left |
| Phone screenshots | 1080x1920 portrait, 2 to 8 | plan below |
| Tablet screenshots (optional) | 1600x2560 (7") / 2000x3200 (10") | same shots re-captured on a tablet frame or ScreenFit tablet entries |

## Screenshot plan (8 shots, 1080x1920 portrait)

| # | Scene | Moment | Caption idea |
|---|---|---|---|
| 1 | Space, gameS1 | Mid-run on the rails, a telegraph visible, drones firing, HUD showing speed | "Read the warning. Dodge." |
| 2 | Space to Frost | Planetfall into the Frost planet, ship above the ice | "Eight worlds, one endless journey" |
| 3 | Frost or Verdant | Elite ship attack with its signature pattern incoming | "Elites with their own moves" |
| 4 | Any world | Boss fight (Hoarfrost Leviathan or Bloom Queen) with its health bar | "Boss at the end of every world" |
| 5 | Ember | Ember backdrop with lava rails, shield shockwave firing | "Shield shockwave pushes danger back" |
| 5b | Any world | An upgrade pick opened from the pause row, or a boss vault bursting open | "Chests burst open. Build your squad." |
| 6 | Shop | Ship dock with several ships and skins | "Collect ships and skins" |
| 7 | ATLAS LOG | ATLAS LOG page with an elite, boss or drone entry discovered | "Fill the ATLAS LOG" |
| 8 | Leaderboard / achievements | Leaderboard panel with Top Score, or the achievements tab | "Climb the leaderboards, unlock 69 achievements" |

Ordering note: shot 1 is what appears first on the store page; make it the clearest gameplay frame.

## Owner shot list (dev APK, no capture done by Claude)

The test phone (R5CY70N4N9D, Galaxy Z Flip7, 1080x2520) was attached when this was written; nothing was installed on it.

Setup:
1. `make android-dev-deploy ANDROID_SERIAL=R5CY70N4N9D` installs the dev build (package `me.hapticgate.pause`; it replaces any installed build of that id, so uninstall first if the signing key differs). Developer mode is on by default: everything unlocked, start world selectable in Settings.
2. Dev mode shows a DEV badge and never reports scores or achievements. Shots 1 to 5 (gameplay) are fine if the badge is cropped or out of frame. If the badge is visible in the frame, re-shoot those from a release build (`make android-release` with the real keystore) instead. Shots 6 to 8 need the real progress state: for the leaderboard / achievements shot use a signed-in release build, not dev.
3. Capture: `adb -s R5CY70N4N9D exec-out screencap -p > shotN.png`. The phone is 1080x2520 (2.33:1) and Play rejects ratios beyond 2:1, so crop each to 1080x2160 (or 1080x1920): `sips -c 1920 1080 shotN.png` crops about the centre; keep the HUD and ship inside the crop. Final files: PNG or JPEG, 1080 wide, 16:9 to 9:16, 2 to 8 images, 8 MB max each.

| # | How to stage it | Frame |
|---|---|---|
| 1 | Settings > start world Space, start a run, wait for the first telegraph | Ship on the rail, the warning visible, HUD readable |
| 2 | Space: let planetfall start (or run until the Frost planet fills the lower half) | Planet approach with ship above it |
| 3 | Settings > start world Frost or Verdant, play to the first elite | Elite mid-attack with its signature pattern |
| 4 | Start world Frost or Verdant, reach the boss | Boss on screen with its health bar |
| 5 | Start world Ember, trigger the shield shockwave near enemies | Lava backdrop, shockwave ring visible |
| 6 | Main menu > Shop (ship dock) | Several ships and skins, owned and locked markers |
| 7 | Main menu > ATLAS LOG | A page with an elite, boss or drone entry discovered |
| 8 | Release build, signed in: Leaderboards panel (Top Score) or the Achievements list | Real name and scores; hide any personal info |

Shoot 2 to 3 candidates of each, pick the cleanest. Shot 1 appears first on the store page.

Optional tablet shots (7" 1600x2560, 10" 2000x3200) and the 1024x500 feature graphic and 512x512 icon (see Graphics assets) are separate jobs. Editor preview tools (`BossThemedPreview`, `ElitePreview`, `AtlasLogPreview`, `DockPreview`, `EmberBackdropPreview`) and the ScreenFit tool (`docs/tools/screen_fit_sheets.py`) can render the ATLAS LOG, shop and leaderboard screens headless if a device capture is awkward.

Store policy: screenshots must show real gameplay or UI, no device frames implying other products, no misleading text.

## Other listing fields

- Category: Games > Arcade (entered). Tags: arcade, survival, pixel art, space.
- Contact email: dev@hapticgategames.com. Privacy policy URL: https://hapticgategames.com/privacy/ (the hosted text needs the replacement paragraph from `privacy-policy.md`).
- Price: Free. Contains ads: Yes. In-app purchases: Yes (Remove Ads, Paragon, Rez, star dust packs).

## What's New (release notes)

The text for each release's "What's New" (Google Play: release notes, max 500 characters per language; App Store:
"What's New in This Version", max 4000). Newest first. Only what is true in the shipping build.

### 2.0.0 (Android version code 10045)

Season 3. Covers what changed since 1.4.0 (10041, the last store release), including #744 and #745. The 1.5.0 notes below never
shipped. Not yet approved by the owner.

Google Play (416 of 500 characters):

```
NEW IN 2.0.0
• New world: SPIRE, a tower city above the clouds
• Upgrades wait until you pause
• Random Mode: every upgrade a surprise
• Stronger fusions
• Chests shake and burst open
• Chest Haul and Rare Finds boosters
• Perfect Pause: lift just before a hit
• Tougher bosses, three-part health bars
• Smoother big fights
• Revive: watch an ad in loop 1 or use a Rez
• Season 3: fresh boards and a star dust refund
```

App Store (1866 of 4000 characters):

```
NEW IN 2.0.0

NEW WORLD: SPIRE
• The eighth world: a tower city above the clouds, with its own enemies, boss and music.
• Five new elites to hunt: Carillon, Steam Kettle, Gale Vane, Arc Rigger and Rivet Press.

UPGRADES ON YOUR TERMS
• Level-ups and chests wait for you. Pause and tap to open them, and cash in what is left when a boss falls. You can turn this off in Settings.
• Random Mode, picked in the Space Dock: every upgrade is a surprise.
• A run starts with your ship's own drone. The rest come from upgrades, up to six drones.

STRONGER FUSIONS AND MORE LOOT
• Fusions hit harder: each is built to beat the drones that made it.
• 18 drones, 19 modules, 20 evolutions and 100 legendary fusions.
• Elite chests and boss vaults shake, burst open and hand out upgrades.
• New boosters, bought with star dust for one run: Chest Haul (50% more in chests and vaults) and Rare Finds (rarer upgrades 50% likelier).

BIGGER FIGHTS
• Tougher bosses, with a health bar in three sections.
• Enemies and elites have health bars too.
• Smoother big fights.
• Perfect Pause: lift your finger just before a hit and the pause is not spent.
• Your speed carries into the next world.
• While you fly, the score panel clears to a slim line of hearts, pauses, ULT and your level bar.

REVIVE
• Crashed? Watch an ad in your first loop, or use a Rez, and fly on.
• Remove Ads owners get one free revive every run, no ad.
• Runs that used a Rez rank on the Power-Ups board.

SEASON 3
• New leaderboards on Game Center.
• A fresh start: your journey begins again from Space, and ships, colours, upgrades, boosters and the ATLAS LOG reset. You get back 65% of the earned star dust you spent, and bought star dust in full. Paragon, Remove Ads, your star dust and your achievements stay.

ALSO NEW
• The Codex is now the ATLAS LOG.
• Preview clips in the Space Dock and the ATLAS LOG.
```

### 1.5.0 - never shipped, folded into 2.0.0

Dust level-ups ship ON by default in 1.5.0 (`FeatureFlags.DustLevelUp`, [dust-levelup.md](../dust-levelup.md)). The
other items are the player-facing changes merged since 1.4.0 (10041): #631-#645.

Google Play (460 of 500 characters):

```
NEW IN 1.5.0
• Star dust now pours from every kill. Catch it to fill your level bar.
• Level up mid-run and pick 1 of 3 drone upgrades. Bad hand? Reroll for a pause and some star dust.
• Elites can drop a chest. Bosses leave a vault.
• Longer levels: more fight before every boss.
• A lighter tutorial: fewer hints, shorter freezes.
• Leaderboards show rounds played, with a full View all.
• Earn 50+ star dust and go down? Your first death can offer +1 heart.
```

App Store (1021 of 4000 characters):

```
NEW IN 1.5.0

LEVEL UP MID-RUN
• Star dust now pours from every kill. Catch it to fill the level bar on your board.
• Every level-up stops time: pick 1 of 3 drone upgrades. Bad hand? Reroll for a pause and some star dust.
• Elites can drop a chest, and every boss leaves a vault packed with upgrades.
• 24 new achievements for leveling, fusing and mastering your drones.

ALSO NEW
• Longer levels: about 30 seconds more fight before every boss.
• A lighter tutorial: hints show once, the obvious ones are gone, and freezes are shorter.
• Your drones show their upgrades, on the ship and in a bigger HUD strip.
• Every hit costs exactly one heart.
• Earn 50+ star dust and go down? Your first death can offer your ship's next color for +1 heart.
• Leaderboards show lifetime rounds played, with a full-screen View all.
• Ion Lancer's ultimate now clears half the enemy shots on screen.
• Planets turn for real as you enter and leave a world.
• Ships fly in at random on the home screen.
• A 60,000 star dust pack in the Dock.
```
