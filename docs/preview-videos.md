# Preview videos (training clips) -- scaffolding

Looping, muted clips that show a player what they are buying or unlocking:

* **Space Dock ship card**: the preview area of the ship card plays the ship's ultimate and secret power. Tabs: **ULT** (stock
  ultimate), **ULT MAX** (fully upgraded), **POWER** (secret power), each with its card text.
* **Codex, COMBOS tab, DRONES page** (the DRONES > / < ATOMS button on the header strip): every drone weapon, module, drone evolution
  and atom fusion as a clip, shown only once the pilot has found it. Locked entries show the ink silhouette and how to unlock them
  (an evolution always shows its recipe, e.g. ORBIT BLADE + RICOCHET).

v1 (scaffolding) shipped the 48 ship clips; **v2.0.0 ships the whole set: 243 clips** -- 16 ships x ult stock / full / power (Gold Warden's two are the Crown of Wardens chain, recorded with five ships owned), 18 drones x L1 / L7, 19 modules, 20 evolutions x E1 / E3 and 100 fusions (the legendary attack, set directly on a slot). All recorded headless by `scripts/ship-preview-capture.sh` (`SHIPPREVIEW_METHOD=CaptureRoster`, `ShipPreviewRunner.Roster.cs`) and encoded by `scripts/preview-clips-encode.py` (loop, review GIF, in-game MP4, per-clip attack check against a no-drone baseline). Roster clips are 288x404 (shown in the 360x504 frame), ~50-60 KB; the whole folder is ~20 MB (cap 30 MB, enforced by GameMediaTest).

## Adding clips (a drop-in)

Copy MP4 files into `Pause/Assets/StreamingAssets/PreviewVideos/`. Nothing else: `PreviewVideoIndexBuilder` (Editor) rewrites
`Resources/PreviewVideoIndex.txt` when a file is imported and before every build (menu: Pause > Rebuild preview video index).

Format: MP4, H.264 (Main or Baseline), **no audio track**, ~360x504 portrait (the frame is ~0.714 wide:high), cut to loop cleanly,
~100-300 KB each. The 48 shipped ship clips (v2) are 4.5-9.3 s long and use B-frames (Main profile, fine for the Android MediaCodec and
iOS AVFoundation hardware decoders, but **not yet played on a device**: do a first-frame / tab-switch / hide smoke test on one Android and
one iOS device before release, and re-encode without B-frames if either shows a stall).

Names are the clip ids, lower case (a file's own case is kept; ids match case-insensitively):

| what | id |
|---|---|
| ship ultimate, stock | `ult-<key>-stock` (key = `ShipId` key lower-cased: neoncomet, voltviper, solarfang, crimsonhalo, ionlancer, jadephantom, goldwarden, lightning, ligher, paranoid, ninja, saboteur, ufo, dove, turtle, paragon) |
| ship ultimate, fully upgraded | `ult-<key>-full` |
| ship secret power | `power-<key>` |
| drone (v3, 18) | `form-orbitblade-l1`, `form-orbitblade-l7` (L7 is the max level) |
| module (19, shots and perks) | `module-echo` (one clip: a host drone's shot wearing it) |
| drone evolution (fusion) | `fusion-buzzsawhalo` |
| atom fusion | `atomfusion-bloom` |

The ids come from one place each: `PreviewClips` (ships) and `DroneRoster` (drones, atoms).

## The code

* `Scripts/Preview/PreviewClips.cs`: the single registry, id -> file (from the index; the Editor also scans the folder), and the ship id builders.
* `PreviewVideoPlayer`: ONE shared `VideoPlayer` + ONE `RenderTexture` (360x504) for the whole game, lent to the visible view.
  Muted (audio output off), looping, created on first use, stopped and the texture freed the moment the view hides, paused with the app.
* `PreviewVideoView`: a `RawImage` that plays its clip **only while active** (enable starts it, disable releases the player) and
  shows its `fallback` object until the first video frame is in, and whenever the clip is missing, fails or another view took the player.
* `Shop/DockPopup.Preview.cs`: the dock card's preview (frame + three tabs + the tab's text); a tab with no clip plays the old
  flipbook (`PowerPreview`) exactly as before. The card is 31 units shorter than before (140 vs 171).
* `DroneRoster` / `DroneEntry`: **the atlas log's drone list is data**: id, name, category (Weapon / Module / Evolution / Atom), story,
  how-to-unlock, recipe ids, clip per step (L1 / L3 / L5 / EVOLVED ...), `wave2`, `hidden`. `DroneRoster.Build` writes today's roster
  (wave 2 only with the `drone_wave2` flag; Medic, Shield Warden and Aegis `hidden`). The 1.5 roster drops in with `DroneRoster.Use(list)`
  (or by editing `Build`); no screen names a drone.
* `DroneDiscoveryStore` (`droneLog` pref, key -> best level, set when a pick card is taken in a real run, Limit Break overcharges included; older saves' mastery / fusion flags count too).
  A new roster calls `DroneDiscoveryStore.Note(key, level)` with its own keys. It is part of the account snapshot (`ProgressSnapshot.droneLog`), so it follows the account and cannot leak to another one on the same device.
* `AtlasLogDronesView` + `AtlasLogPanel.Drones.cs`: the page. A tall body stacks the clip card over the list, a wide one puts them side by side.

## App size and delivery (recommendation)

**StreamingAssets, plain small MP4s, in the build.** No Addressables, no remote host: nothing to run or pay for, works offline, and a
clip is a file you can swap. VideoPlayer plays them straight from the APK / app bundle by URL
(`Application.streamingAssetsPath`, `jar:file://...` on Android) with no copy and no `VideoClip` import (so no import cost or editor transcode).

Budget: ~130 clips (16 ships x 3 = 48; ~30 drone weapons / modules x 2 + ~10 evolutions + 12 atom fusions = ~80) x ~150 KB = **~20 MB**;
**hard cap 30 MB** for all preview clips. That fits the AAB base module's 200 MB limit with room. Past the cap (or if the base
module gets tight) move the codex's drone clips to a Play Asset Delivery install-time pack / on-demand Addressables group; the
registry's `UrlOf` is the only place that would change.

Platform support: Unity's VideoPlayer decodes H.264 MP4 with the platform decoder on **Android** (MediaCodec) and **iOS**
(AVFoundation). Keep to Main / Baseline profile, 24-30 fps, no audio, 360x504 (a hardware-decodable size on every device we support).
Not verified on a device in this PR (no clips exist yet): on the first real clip check that Android plays from the APK without stutter;
if Unity packs `.mp4` in the compressed section of the bundle, add `mp4` to the Android `noCompress` list.

## Tests

`PreviewVideoTest` (registry + ids + parse, the view's fallback, the dock tabs, the roster data, locked / unlocked steps, the store, the
DRONES page's layout on six body shapes) and the `codex-drones` screen in `ResponsiveLayoutTest` (every device, the wide ones too).
`GameMediaTest` still forbids gameplay video anywhere else: clips only under `StreamingAssets/PreviewVideos`, `VideoPlayer` only in `Scripts/Preview`.
