# Forced update

1.2.2 (build 10037) is the first version that can be told to update. Older builds have no check and never block.

## How it works

At launch the game reads one Firestore document, `config/app`, in the background. The read has no sign-in and times out after 3.5 s (`ForceUpdate.TimeoutSeconds`). The game compares its own build number with the document:

| This build | What the player sees |
|---|---|
| below `minBuild.<platform>` | **UPDATE REQUIRED**: a full-screen card with one UPDATE button that opens the store page. PLAY, TAP TO START, the dock and every other way into a run are refused while it is up. Android Back does nothing. |
| at or above `minBuild`, below `latestBuild.<platform>` | A small **UPDATE AVAILABLE** chip on the home screen, with UPDATE and X. X hides it until `latestBuild` goes up again. It sits in the free band between the menu column and PRIVACY POLICY. If there is no such band, it goes at the top of the safe area when that clears the logo; otherwise it stays hidden (on short or wide screens such as the Flip cover screen, 4:3 tablets and desktop windows). The chip is optional; the card is not. |
| at or above both | Nothing. |

The build number is the Android `versionCode` (`AndroidBundleVersionCode`) and the iOS `CFBundleVersion`. `BuildIOSRelease` sets the iOS number to the Android code, or to `PAUSE_IOS_BUILD_NUMBER`. The game reads it from the OS: the package manager on Android, `Plugins/iOS/PauseBundleInfo.mm` on iOS. If that read fails it uses `Resources/BuildNumber.txt`, which `ForceUpdateBuildStamp` writes into every Android and iOS build (the file is gitignored). See `AppBuild`.

While the launch read is out, TAP TO START and PLAY wait for it, for 3.5 s at most. The intro takes longer than that to reach TAP TO START, so an up-to-date player never notices. The card shows only when the answer says the build is too old, so it never flashes up for anyone else. If a block arrives late (after the timeout, during a run), the card waits for the next menu screen.

When the app comes back from the background, it reads the document again. With the card up it does this on every resume, otherwise at most every 5 minutes. If the rule was lowered, the card goes away.

Code: `Scripts/Core/ForceUpdate/` (`ForceUpdateRules` holds the pure decision, `ForceUpdate` the service and presenter, `AppConfigSource` the Firestore read, `AppBuild` the build number), `Scripts/UI/ForceUpdateCard.cs` and `ForceUpdateChip.cs`. Firebase starts once in `Scripts/Core/FirebaseCore.cs`, App Check first, shared with the leaderboard.

## The document

Collection `config`, document `app`:

```json
{
  "minBuild":    { "ios": 10037, "android": 10037 },
  "latestBuild": { "ios": 10037, "android": 10037 },
  "iosUrl":      "https://apps.apple.com/app/id6837574460",
  "androidUrl":  "https://play.google.com/store/apps/details?id=me.hapticgate.pause"
}
```

In the Firebase console, create the build numbers as **number** fields, not strings. A string is ignored, so nobody is blocked. The URLs are optional. The game has the same two URLs built in, and it uses a URL from the document only if it is an `https://apps.apple.com/` or `https://play.google.com/` page, so the document cannot send players anywhere else.

With 10037 everywhere, nobody running 1.2.2 or later is blocked or shown the chip. Builds older than 1.2.2 do not read the document at all. The numbers above are the ones from the first deploy; the live document moves with every forced update (read on 2026-12-07: `minBuild` and `latestBuild` both at `android: 10040`, `ios: 10039`).

## How to force an update

1. Ship the new build to the store, and **wait until it is live and installable on that store**. Check the store page from a phone. A player sent to a store page that still serves the old version is stuck.
2. Raise `minBuild` **for that platform only**. iOS review lags behind Android, so Android usually goes first: for example `minBuild.android: 10040` while `minBuild.ios` stays at 10037 until the iOS build is live.
3. To nudge players without blocking them, raise `latestBuild` instead (or first). They see the dismissible chip.
4. To lift a block, lower `minBuild` again. Players see the change the next time they open or resume the game.

Never raise `minBuild` above a build that is not yet live on that platform's store.

## Fail-open rules

The player always plays normally when:

* the device is offline, the read times out, or Firestore returns an error;
* the document is missing (this also clears the cached copy);
* a field is missing, is not a whole number from 1 to 100,000,000, or sits under an unknown platform key (`iOS`, `Android`, `web`, …);
* the build number cannot be read (0), or the device is not Android or iOS (the Mac build).

The last answer from the server is cached in PlayerPrefs (`force_update_config`). **The cache can block only if it came from the server and says this build is too old.** So a player whose build was blocked stays blocked while offline. A player who updates is above the cached rule and plays.

The Editor and `PAUSE_DEV` builds never block on the server's word. In those builds a block shows as the chip instead.

## Rules

In `firebase/firestore.rules`, anyone can `get` `config/app`, and no client can list, create, update or delete it. The Firebase console and the Admin SDK bypass rules. App Check enforcement is a console setting, as it is for the boards (see `docs/shared-leaderboard.md`); on 2026-12-07 it was not enforced for Cloud Firestore (a read of `config/app` with no App Check token succeeded). The read goes through `FirebaseCore`, which registers the App Check provider before Firestore is touched, so it carries a token and keeps working once enforcement is turned on. `firebase/rules.test.js` covers the new block (run with `npm test` in `firebase/`, which needs Java for the emulator; CI runs it in `.github/workflows/firestore-rules.yml`).

Deploy (the user does this, never an agent):

```sh
cd firebase && npx firebase deploy --only firestore:rules --project euphoric-glass-511212-m2
```

## How to test

* **EditMode:** `make test-fast SUITES=ForceUpdateTest` (the suite name is the same in `make test`). It covers every decision case, the timeout and cache, the dev override, the build number, the store URLs, PLAY / TAP TO START / MenuNav being blocked, contrast, and the card and chip on a range of devices through the screen-fit rig. With `PAUSE_FORCE_UPDATE_SHEET=<dir>` it also writes PNGs of the card and the chip over the home screen.
* **Dev build on a device (or the Editor):** turn on Settings > DEVELOPER, then tap **UPDATE CHECK** to cycle REAL, CHIP and CARD (`force_update_debug`). CARD shows the blocking card. In dev builds, a tap outside the card or Back closes it and sets the override back to REAL.
* **Release build against the real document:** temporarily set `latestBuild.<platform>` one above the installed build to see the chip, or `minBuild` to see the card. Then put it back. Do this with a test device, and only for a few minutes, because it affects every player on that platform.
* **Offline:** with a block cached, turn on airplane mode and relaunch: the card stays. Clear the app's data and relaunch offline: no card.
