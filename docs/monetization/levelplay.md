# Ads on Unity LevelPlay (Unity Ads)

Since December 2026 Pause serves its ads through **Unity LevelPlay**: the "Ads Mediation" package (`com.unity.services.levelplay`), with **Unity Ads** as the network. The AdMob code, SDK and IDs are still in the build, but they are **off**. While AdMob is off, the Google Mobile Ads SDK is never started and never asked for an ad. `LevelPlayProviderTest` proves this.

**Why.** The AdMob account got a 29-day, non-appealable suspension for invalid traffic. Our own test phones had seen and tapped live ads. During the suspension the game must not request or show any AdMob ad, because more invalid traffic could get the account closed for good. There is no second AdMob account and no workaround. Unity's legacy Advertisement package is bidding-only since 31 January 2026, and Unity says new integrations should use LevelPlay ([migration guide](https://docs.unity.com/grow/levelplay/sdk/unity/migrate-from-unity-ads-to-levelplay)).

## What is in the build

| Piece | Where | Version |
|---|---|---|
| Ads Mediation package (LevelPlay Unity plugin) | `Packages/manifest.json` | 9.7.1 (latest on the Unity registry, 2026-12-03) |
| LevelPlay native SDK | `Assets/LevelPlay/Editor/IronSourceSDKDependencies.xml` | 9.7.0 (Android `com.unity3d.ads-mediation:mediation-sdk`, iOS pod `IronSourceSDK 9.7.0.0`) |
| Unity Ads adapter | `Assets/LevelPlay/Editor/ISUnityAdsAdapterDependencies.xml` | 5.18.0.0 (Android adapter 5.17.0, iOS pod 5.14.0.0; Unity Ads SDK 4.22.0) |
| Google UMP (consent) + Google Mobile Ads (off) | `Assets/GoogleMobileAds` | unchanged (plugin 11.6.0) |

- The two XML files are the files the LevelPlay Network Manager (**Ads Mediation > Network Manager**) downloads into `Assets/LevelPlay/Editor/`. The native SDK is pinned to 9.7.0, the version that matches the 9.7.x plugin. The Network Manager offers 9.8.0 as "latest compatible". Update both through the Network Manager, then copy the versions into `AdsIosPods` (pods) and `mainTemplate.gradle` (Android). `LevelPlayProviderTest` fails if these disagree.
- **Dependency manager.** The project keeps its vendored EDM4U 1.2.189: Android dependencies are in `mainTemplate.gradle`, and `AdsIosPods` writes the iOS Podfile. The kotlin-bom line and the `androidx.fragment` 1.6.2 force are unchanged. Two scripting defines, `LEVELPLAY_EDM_INSTALLED` and `LEVELPLAY_DEPENDENCIES_INSTALLED`, are set for Android, iOS and Standalone. They stop the package from adding Unity's EDM package next to EDM4U. **If the editor ever shows "Change Dependency Manager?", choose Close.**
- **SKAdNetwork (iOS).** Google's plist step writes Google's IDs. `AdsIosPods` then merges in LevelPlay's and Unity Ads' IDs from `Assets/Editor/Ads/LevelPlaySKAdNetworkItems.xml` and drops duplicates: 50 Google IDs plus 43 new ones. That file is a snapshot of the two lists the Network Manager would download at build time. `Assets/LevelPlay/Editor/NetworkManagerSettings.asset` turns that download off, so an export never depends on the network. To refresh the snapshot, use the URLs in the file's header.
- **Privacy manifest (iOS).** The package ships its own `PrivacyInfo.xcprivacy`, and so do the IronSourceSDK and UnityAds pods. LevelPlay's iOS privacy docs also ask apps to repeat the SDK's required-reason APIs in the app's own manifest. `IOSReleasePostProcess` now adds DiskSpace E174.1 next to the existing UserDefaults CA92.1 and FileTimestamp C617.1.
- **Android manifest.** `AD_ID` was already declared and stays. LevelPlay also adds `ACCESS_NETWORK_STATE`, which the app already had. When AdMob is not the compiled provider, `AdsManifestGuard` removes Google's `MobileAdsInitProvider` from every build. That provider would otherwise start the Google Mobile Ads SDK at app launch, before any game code runs.

## The four ad spots

| Game spot | AdMob (before) | LevelPlay (now) |
|---|---|---|
| Forced Ad (every 3rd run end / 3rd Replay) | interstitial | interstitial ad unit |
| Double Dust (death panel) | rewarded | rewarded ad unit |
| Quick Dust (Shop, +25) | rewarded interstitial | a **second rewarded** ad unit. LevelPlay has no rewarded interstitial. |
| Pause Banner (results modal, Credits) | 320x50 banner, bottom | 320x50 banner, bottom centre, inside the safe area |

The game rules did not change: `AdController`, `AdPolicy`, Double Dust tokens, the replay counter, the 15 ad-free minutes, boosters, and Remove Ads. Quick Dust still pays only from the reward callback, once, even when the reward arrives after the close. Closing it early pays nothing.

## Switching providers (the flag)

`Scripts/Ads/AdProviderChoice.cs`:

```csharp
public const AdProviderKind Compiled = AdProviderKind.LevelPlay;   // LevelPlay | AdMob | Stub
```

- **Compiled default (one line).** Change `Compiled` and ship a build.
  - `AdMob`: the old AdMob setup comes back exactly as it was.
  - `Stub`: no ad SDK and no ads at all.
- **Remote override (no new build).** Add a string field `adProvider` to the Firestore document `config/app`. That is the document the forced-update check already reads once per launch, and it is publicly readable, so no rules change is needed. Values, any case: `levelplay`, `admob`, `stub` (`off` and `none` also mean stub).
  - The game decides the provider once per launch, before ads start, from the copy the previous launch cached. **A new value takes effect on the second launch after you set it.** Ad start-up never waits on the network.
  - A missing, empty or unknown value, a document that is gone, or a cache that did not come from the server all fall back to the compiled default.
- Release builds refuse to build while `Compiled` is `LevelPlay` and any LevelPlay release ID is still a placeholder. That covers the App Key, all four units, and the Unity Ads Game ID and placements for the platform being built. The gate is `BuildScript.AdsReady`, which uses `AdsConfig.ReleaseProblems`. Development builds have no gate. If their IDs are still placeholders, they run without an ad SDK.

## Test safety (our own phones must never get live ads)

- **The build type decides, not the developer switch.** Editor, development and `PAUSE_DEV` builds (`AdsConfig.TestBuild`) always use test IDs. Release builds always use the real ones. Before this change, AdMob picked test units only while developer mode was on, so a tester could switch it off in a dev build and get live units. That gap is closed for AdMob too.
- **LevelPlay has no "test mode" flag in code and no test-device API.** Test builds therefore use a separate pair of LevelPlay apps, **"Pause DEV"**, which never leave Test Mode. Their IDs are the `LevelPlayTest*` constants. Until they are filled in, test builds run without an ad SDK.
- **Release builds on our own phones** (TestFlight, Play internal testing) use the real App Key. Register every owner and tester phone as a test device in all three dashboards (see step 6 below), and **never tap a live ad.**
- **Settings > DEVELOPER > AD TEST SUITE** (development builds only, with developer mode on) opens the LevelPlay Integration Test Suite. It needs the Pause DEV IDs. Without them it shows "NOT AVAILABLE". In the suite, use the **Test** toggle, never **Live**. Non-bidding line items always show live ads in the suite, so stay on the Unity Ads bidding units.

## Consent

- **Google UMP stays the consent UI for every provider.** UMP is only a consent SDK. It never starts the Google Mobile Ads SDK and never requests an ad, so using it does not create AdMob ad traffic.
  - It shows the GDPR message (EEA, UK, Switzerland) and the US-states message from AdMob > Privacy & messaging.
  - It writes the IAB TCF / GPP strings and Google's Additional Consent string on the device.
- **LevelPlay reads the UMP result by itself.** From the LevelPlay regulation docs: "GDPR consent collected from … Google's CMP solution (Google UMP) … is automatically shared with the LevelPlay SDK" (SDK 7.7.0+). The game therefore does not call `SetGDPRConsent`, because a wrong boolean would override the TCF answer.
- **Before LevelPlay starts:**
  - `SetCOPPA(false)`: Pause is a general-audience game, and both dashboards say so.
  - `SetCCPA(...)`: set only when the device has an IAB US Privacy string (`IABUSPrivacy_String`). The game has no opt-out screen of its own.
- **Why UMP and not a new consent screen.** UMP already works, the PRIVACY OPTIONS row in Options keeps working unchanged (it reopens the UMP form), and the behaviour does not change for players. The cost is that UMP messages are configured in the AdMob console. If the suspension also blocks the Privacy & messaging page, the existing published messages keep serving. A CMP certified for Google's Additional Consent would be the replacement.
- **iOS ATT** runs right after UMP and before LevelPlay starts, exactly as before.
- **Owner action:** add the ad partners to the UMP GDPR message. In AdMob > Privacy & messaging > GDPR message > ad partners, add **ironSource** and **Unity Ads** (or use the full IAB TCF vendor list). Otherwise European players' consent does not cover them.

## Owner setup checklist

IDs go into `Pause/Assets/Scripts/Ads/AdsConfig.cs`, in the "LevelPlay" section. Replace each `*_TODO` value. (State on master on 2026-12-07: every release App Key, ad unit, Unity Ads Game ID and placement is filled in, and so are the Android `LevelPlayTest*` constants; only the iOS `LevelPlayTestIos*` constants of step 7 are still `*_TODO`. The dashboard side of each step is not verifiable from the repo.)

1. **Account.** Sign in at https://platform.ironsrc.com with the **HapticGate** Unity organisation, the same organisation that owns the Unity Ads projects. Do not use a personal organisation: IDs created in the wrong organisation have to be made again.
2. **Add the apps.** Add two release apps, "Pause" Android (`me.hapticgate.pause`) and "Pause" iOS (App Store id 6837574460). Mark both general audience, not child-directed.
3. **App Keys.** Copy each app's App Key into `LevelPlayAndroidAppKey` and `LevelPlayIosAppKey`.
4. **Ad units.** Create four ad units per app and copy each ID into `AdsConfig`:

   | Ad unit | Type | Android constant | iOS constant |
   |---|---|---|---|
   | Forced Ad | Interstitial | `LevelPlayAndroidInterstitialUnit` | `LevelPlayIosInterstitialUnit` |
   | Double Dust | Rewarded | `LevelPlayAndroidRewardedUnit` | `LevelPlayIosRewardedUnit` |
   | Quick Dust | Rewarded | `LevelPlayAndroidQuickUnit` | `LevelPlayIosQuickUnit` |
   | Pause Banner | Banner | `LevelPlayAndroidBannerUnit` | `LevelPlayIosBannerUnit` |

5. **Unity Ads network on.** In the HapticGate organisation's Unity Ads Monetization dashboard, create the Android and iOS projects (general audience) with an interstitial, a rewarded and a banner placement each. Then in LevelPlay > Setup > SDK Networks, turn on Unity Ads for both apps, enter the Game IDs and map the placements:

   | LevelPlay ad unit | Unity Ads placement | `AdsConfig` constant (Android / iOS) |
   |---|---|---|
   | Forced Ad (interstitial) | interstitial | `UnityAdsAndroidInterstitialPlacement` / `UnityAdsIosInterstitialPlacement` |
   | Double Dust (rewarded) | rewarded | `UnityAdsAndroidRewardedPlacement` / `UnityAdsIosRewardedPlacement` |
   | Quick Dust (2nd rewarded) | rewarded (the same placement) | (as above) |
   | Pause Banner (banner) | banner | `UnityAdsAndroidBannerPlacement` / `UnityAdsIosBannerPlacement` |

   Copy the Game IDs into `UnityAdsAndroidGameId` / `UnityAdsIosGameId` and the placement IDs into the constants above. The game's code never uses them, but release builds refuse to build while any of them is still `*_TODO`, so a store build cannot ship before the network is set up.

6. **Test devices.** Register every owner and tester phone in all three places, using each phone's advertising ID (GAID / IDFA; the LevelPlay Integration Helper shows it):
   - LevelPlay > Settings > **Test devices**: Add test device, then **Test ads** per ad source.
   - ironSource Ads > Setup > **Testing**: Add test device, toggle on.
   - Unity Ads Monetization dashboard > **Testing** / test devices: force test mode for those devices.

   An advertising ID changes if the phone's ad ID is reset, so register the phone again after a reset.
7. **"Pause DEV" test apps (for dev builds).**
   - Add two more LevelPlay apps, "Pause DEV" Android and "Pause DEV" iOS, and **never set them live**. They stay in Test Mode.
   - Create the same four ad units in each.
   - For their Unity Ads instance, use a separate Unity Ads project with **test mode forced ON**.
   - Fill in the `LevelPlayTest*` constants. Until then, dev builds run without ads.
8. **app-ads.txt.** On `https://hapticgategames.com/app-ads.txt`:
   - Add the LevelPlay / ironSource lines from LevelPlay (the app-ads.txt page lists the lines for every active network).
   - Add the Unity Ads lines from the Unity Monetization dashboard > Setup > Organization Settings > App-ads.txt (Unity Ads needs app-ads.txt to serve banners).
   - Keep the existing Google line, which is still needed if AdMob returns.
   - Copy the lines from the dashboards: do not type them by hand.
   - Read on 2026-12-07: the site repo (`hapticgate/hapticgate-games-site`, PR #27, merged 2026-12-06) holds the full file (175 lines), but that merge's `deploy` run failed, and the live `https://hapticgategames.com/app-ads.txt` still serves only the one Google line.
9. **UMP partners.** Add ironSource and Unity Ads to the UMP GDPR message (see Consent).
10. **Build.** Once every release `*_TODO` is gone, `make android-release` and `make ios-release` build again.

## AdMob after the suspension

**Option A (recommended): add AdMob as a LevelPlay network.**
- In LevelPlay > SDK Networks, add "Google (AdMob and Ad Manager)" and give it the existing AdMob ad units.
- In the Network Manager, install the AdMob adapter. It adds `ISAdMobAdapterDependencies.xml` next to the other two files.
- Copy its versions into `AdsIosPods` / `mainTemplate.gradle` as above.
- The game code stays as it is: AdMob then bids inside LevelPlay with the same test-device rules.
- When the adapter is installed, turn AdMob on in **Ads Mediation > Developer Settings > Mediated Network Settings** with the AdMob App IDs. LevelPlay's own post-process writes `GADApplicationIdentifier` and the Android `APPLICATION_ID`, which must stay equal to `AdsConfig.AndroidAppId` / `IosAppId`.

**Option B: the old AdMob provider.**
- Set `AdProviderChoice.Compiled = AdProviderKind.AdMob` (one line), or set `adProvider: "admob"` in `config/app`. Ads switch on the second launch after that.
- Everything AdMob-specific is unchanged: IDs, test IDs in test builds, the test device hash, banners. The difference: a dev build now always gets Google's test units.
- With `Compiled` set to AdMob, `AdsManifestGuard` keeps Google's init provider again.

**Both options:**
- Do not turn anything on before the suspension has ended.
- Register the test phones in AdMob (the hashed ID in `AdsConfig.TestDeviceIds`).
- Never tap a live ad.

## Store forms that change

The app gains a second ad stack: the LevelPlay SDK and the Unity Ads SDK. Google Mobile Ads and UMP stay in the binary. Re-derive the forms with these sources:
- LevelPlay [Google data safety questionnaire](https://docs.unity.com/en-us/grow/levelplay/platform/legal-resources/google-data-safety-questionnaire) and [Apple privacy questionnaire](https://docs.unity.com/en-us/grow/levelplay/platform/legal-resources/apple-privacy-questionnaire).
- Unity Ads [Google Play data safety](https://docs.unity.com/grow/ads/privacy/google-data-safety) and [Apple privacy survey](https://docs.unity.com/en-us/grow/ads/privacy/apple-privacy-survey).

**Google Play > Data safety.** Each row below is collected and shared, and required. Add or confirm each:

| Play data type | Purposes | Source |
|---|---|---|
| Location > **Approximate location** | Analytics; Advertising or marketing; Fraud prevention, security and compliance; App functionality (Unity Ads) | LevelPlay, Unity Ads |
| App activity > **Other actions** (ad interactions), **Page views and taps in app** (during ads only), **Other app activity** (app usage times) | Analytics; Advertising or marketing; Fraud prevention | LevelPlay, Unity Ads |
| App activity > **Purchase history** | Advertising or marketing; Analytics | Unity Ads lists this |
| App info and performance > **Diagnostics** | Analytics; Fraud prevention | LevelPlay (collected, not shared), Unity Ads |
| **Device or other IDs** | Analytics; Advertising or marketing; Fraud prevention; App functionality | LevelPlay, Unity Ads |
| Personal info > **User IDs** (Unity's "personal identifiers") | App functionality | Unity Ads (confirm the mapping at submission) |

- Both SDKs: data is encrypted in transit, and users can ask for deletion. Unity's privacy pages say how.
- "Contains ads" stays **Yes**. The "Advertising ID" declaration stays **Yes**, now for LevelPlay / Unity Ads.

**App Store Connect > App Privacy.** Merge these rows with `docs/release/app-privacy-ios.md`, which has the AdMob rows. AdMob stays in the binary, so keep those rows too.
- Identifiers > Device ID: tracking, after ATT.
- Usage Data > Product Interaction and Advertising Data.
- Location > Coarse Location.
- Diagnostics.
- Purchases > Purchase History: Unity Ads lists it. Confirm against the Apple survey page.
- Tracking stays **Yes**.

**Privacy policy (site).** Name Unity (LevelPlay / ironSource and Unity Ads) as an ad partner next to Google, and link Unity's privacy policy. (Read on 2026-12-07: site PR #27 does this and is merged, but its deploy failed; the live policy at `https://hapticgategames.com/privacy/` still reads "Last updated: 2026-11-21" and names only AdMob.)
