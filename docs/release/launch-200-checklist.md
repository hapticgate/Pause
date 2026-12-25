# Pause 2.0.0 launch: what only the owner does

Text to paste is in [store-listing.md](store-listing.md) (block names below). Build: version 2.0.0, code 10044, package `me.hapticgate.pause`.
"Check first" means the console state is not known from the repo: look before you act.

Order: 1 and 2 first (products and build), then 3 (screenshots), then Play (4, 5) and Apple (6, 7). The two stores do not
depend on each other. Press the submit buttons only when everything above them in that store is done.

Do not run `scripts/appstoreconnect/asc.py iap --apply`: `data/iap_products.json` still has the old Remove Ads description
and old star dust pack names, and would write them over the console.

## 1. Build

- [ ] **AAB 10044.** Check first: no staged copy was found under `/Users/sina/Developer/Pause-releases/`. Have it built and verified (release-android playbook). Done: a signed `Pause.aab` with versionCode 10044.
- [ ] **iOS build 10044.** Check first whether it is already in TestFlight; if not, have it uploaded (`docs/release/ios-release.md`). Done: 2.0.0 (10044) shows as processed in TestFlight.
- [ ] **Try both on a phone** (not yet done for #745): a big fight, an upgrade queue, a chest, a revive. Done: you are happy to ship it.

## 2. Products (before attaching them in step 7, and before the release is live)

Google Play Console, Monetize > In-app products:

- [ ] **Rez** (check first). Product id `me.hapticgate.pause.rez`, name `Rez`, description `One revive: fly on after a crash. Can be bought as many times as you like.`, purchase option `buy`, price USD `2.99`, same regions as the dust packs. Done: **Active**.
- [ ] **60,000 pack** (created 2026-12-13; check first). `stardust_60000`, name `60,000 Star Dust`, description `60,000 star dust to spend in the game. Can be bought as many times as you like.`, `buy`, USD `99.99`. Done: **Active**.
- [ ] **Remove Ads** `me.hapticgate.pause.remove_ads` (USD 10.00, leave the price). Description: `No forced ads, ever, and one free revive every run. Yours permanently.` Done: saved and Active.
- [ ] **Other packs** (check first): names should match what the game grants. `support_developer_850` = `1,000 Star Dust`, `support_developer_2500` = `3,000 Star Dust`, `stardust_6000` = `10,000 Star Dust`. Done: names match.

App Store Connect, Monetization > In-App Purchases (check first: Paid Applications Agreement is active):

- [ ] **Rez** (check first). Type Consumable, product id `me.hapticgate.pause.rez`, reference name `Rez`, display name `Rez`, description `One revive: fly on after a crash.`, USD `2.99`, availability as the packs, a screenshot of the crash card or the Shop's REVIVE row, review note `One revive. Shop > REVIVE, the REZ row; also offered on the crash screen. Revived runs rank on the Power-Ups board.` Done: **Ready to Submit**.
- [ ] **60,000 pack** (was "Prepare for Submission" on 2026-12-13; check first). `stardust_60000`, `60,000 Star Dust`, `60,000 star dust to spend in the game.`, USD `99.99`, a screenshot of Shop > STAR DUST with the BEST VALUE row, review note `Grants 60000 star dust. Shop > STAR DUST, the BEST VALUE row.` Done: Ready to Submit, or already Approved.
- [ ] **Remove Ads** `me.hapticgate.pause.remove_ads` (USD 10.00). Description: `No forced ads, plus a free revive every run.` (44 of 45). Done: saved. If it asks for review, include it in step 7.
- [ ] **Other packs** (check first): same three names as on Play. Done: names match.

## 3. Screenshots

- [ ] Take the 8 shots in "Screenshot plan" from the 10044 build, captions as listed. Play: 1080x1920, 2 to 8 images. App Store: iPhone 6.9-inch (1320x2868); iPad 13-inch too if the build supports iPad (check first). Done: files ready, no DEV badge, no personal info.

## 4. Google Play listing

- [ ] Grow > Store listing. Name `Pause: Survivors Space Shooter`; short description and full description from "Paste-ready"; upload the screenshots; check first the icon and 1024x500 feature graphic. Done: saved with no errors.
- [ ] Check first: Data safety, "Contains ads: Yes", privacy policy `https://hapticgategames.com/privacy/`, and the Season 3 boards and achievements are published in Play Games. Done: no open warnings.

## 5. Google Play release

- [ ] Test and release > Production > Create new release. Upload the 10044 `Pause.aab` (and `symbols.zip`). Release name `10044 (2.0.0)`. Release notes: the Google Play block under "2.0.0", inside `<en-US>` tags. Done: review page shows versionCode 10044 and no errors.
- [ ] Press **Send for review** (after steps 2 and 4). Done: status "In review".

## 6. App Store version page

- [ ] Apps > Pause > **+** version `2.0.0` (check first it does not exist). Name, subtitle, promotional text, keywords from "App Store listing"; description = the full description with "Game Center" in place of "Google Play Games"; "What's New" = the App Store block under "2.0.0"; screenshots. Done: saved.

## 7. App Store: attach, choose build, submit

- [ ] On the 2.0.0 page, **In-App Purchases and Subscriptions** > add every product not yet Approved (at least Rez; 60,000 pack if not approved). A first-time purchase is only reviewed with a version, so do this before submitting. Done: they are listed on the version.
- [ ] **Build** > choose `2.0.0 (10044)`. Done: the build shows on the page.
- [ ] Check first: age rating, App Privacy answers (`app-privacy-ios.md`), review notes.
- [ ] **Add for Review**, then **Submit to App Review**. Done: status "Waiting for Review".
