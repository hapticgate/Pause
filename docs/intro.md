# Home intro: "the seam becomes the bars" (cold start)

On every cold start the HapticGate gate stands shut over the home screen, its red seam
beats, the doors part, the seam travels onto the PAUSE logo's two pause bars, the sign
flickers on like neon, the moon lights, TAP TO START blinks, and the tap hands the
screen over to the normal home screen. It replaces the old HapticGate splash film
(`spashS7`, removed 2026-11-28). It never plays when coming home from a run, the
tutorial or another menu page.

Reference mockups (the CSS timings are the spec): `Pause-N3-SeamBars.dc.html` and
`Pause-N4-SpaceToWorld.dc.html` in the marketing repo,
`hapticgate/marketing/intro-mockups/`.

## Code

| file | what |
|---|---|
| `Scripts/UI/Intro/IntroSim.cs` | `IntroSim`: the clock, the stages, the taps and every curve, pure (no GameObjects, no `Time`), fake-clock tested. `IntroLayout`: where things sit, from the mock's 390 x 844 frame. `IntroLaunch`: cold start only. |
| `Scripts/UI/Intro/HomeIntro.cs` | The MonoBehaviour: builds the sprites over the home scene, feeds the sim unscaled time and presses, places everything each frame, hands over and deletes itself. `HomeIntroBootstrap` starts it. |
| `Scripts/UI/Intro/BootScene.cs` | The boot scene's one component: arms the intro, loads `startS4`. |
| `Shaders/Resources/Intro/IntroNeon.shader` | Sprite shader with a column clip, greyscale and brightness (per renderer). |
| `Scripts/Ship/Haptics.cs`, `Plugins/iOS/PauseHaptics.mm` (`PauseHapticPulse`) | Light / medium / firm one-shot pulses, behind OPTIONS > VIBRATION. |
| `Editor/Tools/BootSceneBuilder.cs` | Re-creates `bootS0.unity` and the build's scene order. |

No tweening library: all motion is hand-written on **unscaled** time (clamped to 0.1 s a
frame), uGUI for the prompt and world-space SpriteRenderers for the rest, zero
allocations per frame.

## Scenes: why there is a boot scene

The build starts with `bootS0` (a black camera and `BootScene`), then `startS4`. The
home screen is dressed by `sceneLoaded` listeners that register in
`[RuntimeInitializeOnLoadMethod]` (`MenuBackdrop`, `MenuStyler`, `MenuMusic`,
`TitleScreenTraffic`, ...). Those register after the first scene is already up
(`CameraFit` says so in its own bootstrap), so a home screen that was the first scene
would never be dressed. One empty frame of `bootS0` keeps `startS4` a loaded scene, as it
always was after the splash.

`BootScene.Awake` calls `IntroLaunch.Arm()`. The first `startS4` load after that plays
the intro (`IntroLaunch.SceneLoaded` returns true exactly once per process). While it is
armed or playing, `IntroLaunch.Holding` is true: `TitleScreenTrafficBootstrap` does not
create the traffic and `MenuStyler` does not flash PLAY. If any other scene arrives
first, the hold is dropped. Opening `startS4` directly in the editor plays no intro.

## Timeline

Intro clock `t`; `open = t - 1.6`. Constants are in `IntroSim`.

| when | what |
|---|---|
| t 0 - 1.6 | Two black door panels cover the screen, each carrying one half of the gate; they meet at the centre. The red seam (the frame's own: 6 mock px wide, as tall as the doors' inner edges, 136.9 mock px; its glow inside the frame's height) beats on the join, cycle 1.1 s (alpha 0.55 / 1 / 0.7 / 1). The HapticGate wordmark fades in under the gate at 0.3 s (0.5 s). |
| open 0 | Doors: 5 px jolt inward in the first 10 %, then off their sides over 0.9 s, `cubic-bezier(.65,0,.3,1)`. Wordmark drops 20 px and fades out in 0.5 s. |
| open 0.1 - 1.9 | The world behind (backdrop, moon, sign) pushes in from scale 1.25 to 1, `cubic-bezier(.2,.8,.2,1)`. |
| open 0 - 0.85 | The seam holds bright where the doors met. |
| open 0.85 - 1.33 | It travels and shrinks onto the logo's first pause bar. A second seam splits off at 0.85 - 0.9 and lands on the second bar at 1.36. |
| open 1.33 - 1.7 | Each flickers once (down to 0.3 and back) and fades out; both are gone at 1.7. |
| open 1.45 | The lit bars buzz on (0.5 s, stepped: on, off, on, 0.2, on). From 2.0 they hum (+15 % brightness, 1.3 s period). |
| open 2.0 / 2.2 / 2.35 / 2.55 / 2.7 | P, A, U, S, E flicker on (0.45 - 0.55 s each, stepped: on, off, 0.8, off, on, 0.4, on). |
| open 3.0 | Surge: the whole sign's brightness goes to 1.9 and back to 1 over 0.5 s. The moon lights (0.9 s: alpha 0.5 to 1, brightness 0.12 to 1.7 to 1) with a red glow round it, and the dark veil over the backdrop (85 %) lifts over 1.2 s. |
| open 3.7 | TAP TO START fades in (0.3 s), then blinks from 4.0 (1.1 s period, 1 / 0.25). The intro waits here. |

The moon (`luna_moon`, 56 % of the width, top centre) turns on its axis like a planet the whole time: the backdrop's sphere shader (`BackdropPlanet`) slides its surface east to west, half a turn of longitude per 40 s, while the outline, rim light and lit side stay fixed.

### The hand-off (the tap on TAP TO START; its own clock, always real time)

| when | what |
|---|---|
| 0 - 0.2 | The prompt fades. |
| 0 - 1.0 | The moon turns a little faster as it drifts away off the top right, shrinking to half and fading, `cubic-bezier(.5,0,.8,.4)`; its glow fades in 0.6 s. |
| (was 0.15 - 1.05) | Nothing wipes any more: the backdrop behind the intro is already the world the game would load into, and it stays. The roll-up only brings the buttons. |
| 0.2 - 1.0 | The sign docks from the centre to the real `menuTitle`'s pose, `cubic-bezier(.2,.9,.25,1)`. |
| 0.55 + 0.07 i | Row i rolls up from below the screen into its place, 0.55 s, `cubic-bezier(.2,1.2,.4,1)` (slight overshoot): the column's rows top to bottom, then the footer (PRIVACY POLICY, SIGN IN, QUIT). |
| last row landed | Done: the intro deletes itself, `TitleScreenTrafficBootstrap.Attach()` starts the traffic, the PLAY flash runs, the buttons are clickable. |

### Taps

* A tap on the shut gate opens it at once (N3: "at 1.6 s, or on a tap, the doors
  part"). The HapticGate clip starts on its latch hit, or jumps there if it is already
  playing.
* After that a tap never skips: each one raises the playback speed, 1x, 2.5x, 4x
  (capped). Everything still plays, events included; the music still starts at the
  surge, once. At TAP TO START the speed is 1x again.
* Taps in the first 0.15 s (real time) are dropped. Taps during the hand-off do nothing.
* The first launch (the tutorial never passed: `HomeIntro.FirstLaunch`, user 2026-12-13) drops every tap
  before TAP TO START (`IntroSim.noRush`): the gate opens at 1.6 s and the show plays at 1x. TAP TO START still
  starts. A returning pilot keeps both taps above.
* A press is the frame a finger / mouse button / key goes down; several in one frame are
  one. Android Back is a tap too (a `BackNavigator` layer that always consumes it, so the
  home screen's "press back again to quit" cannot fire under the intro).

## How it sits on the home screen

Nothing in `startS4.unity` is edited.

* **The logo is protected** (`Art/UI/Title/pause_title_2.png`, byte-pinned). The file is
  never split or recoloured. The real `menuTitle` renderer is only hidden
  (`forceRenderingOff`; its transform, colour, sprite and `enabled` are never written).
  A stand-in plays the ignition: one greyscale copy at brightness 0.28 and six lit
  copies of the same sprite, each clipped to a column range by the shader
  (`IntroLayout.Columns`: bars 0 - 0.221, P - 0.29, A - 0.4355, U - 0.5715, S - 0.7105,
  E - 1; measured on the art's solid pixels, the ranges tile the image). When the whole
  sign is on, the grey copy is gone and the six copies add up to exactly the sprite. The
  dock reads the real logo's pose every frame (the home layout lifts it on tall
  screens), and at the end the stand-in is destroyed and the real renderer shown: same
  sprite, authored position and scale, white, sorting order 0, enabled.
* **Nothing glowing in the logo's box**: the mock's red bloom behind the sign is left
  out. The seams only enter the box as they become the bars; their glow tightens on the
  way and they are gone at 1.7 s. The seam targets are `IntroLayout.Bars` (x 0.148 -
  0.179 / 0.187 - 0.218, y 0.426 - 0.642 / 0.426 - 0.580 of the image).
* **The menu** is held by a `CanvasGroup` on `MainMenuCanvas` (alpha 0, no raycasts)
  until the hand-off; during the roll it is visible but not clickable. The rows keep
  their laid-out positions as the base (the layout group and `startMenu.LayoutHome` stay
  in charge); the intro only adds the roll offset after the layout pass
  (`Canvas.willRenderCanvases`), and a re-layout mid-roll just moves the base.
* **The backdrop** is the home screen's own tiles-only menu backdrop, and on a cold start it is
  not rolled: `MenuBackdropSelection.ColdStart` picks a variant of the world the next run begins
  on (`WorldManager.RunStartWorld`: the START WORLD pick, else the furthest planet reached), or
  Space while the cold open is due. The intro builds no backdrop of its own and no mask; it only
  pushes the menu's set in with the world. The dark veil lifting at the surge is the reveal of
  that world. Later home visits roll a random backdrop as before.
* **The moon** (and its red glow) is Space's: it is built but switched off on any other world
  (`HomeIntro.MoonShown`).
* **Sorting**: backdrops -500 .. -300, veil -350, moon glow -345, moon -340, stand-in
  sign 0 / 1, doors 2000, gate halves 2001, wordmark 2005, seams 2010 / 2011. The prompt
  is its own overlay canvas (order 50) with PLAY's font and `MenuStyler.StyleLabel`.
* **Layout** (`IntroLayout.Compute`): sizes scale with the smaller of width / 390 and
  height / 844, centres keep the mock's fractions of the screen height, the door panels
  are always half the view wide and travel more than their own width.
  The sign is drawn smaller when its letters (which reach 0.425 of the image right of its
  centre) would leave the safe area's sides (`HomeIntro.SignFit`: waterfall edges).

If the logo, the shader or any intro sprite is missing, the intro is skipped and the home
screen shows as it is.

## Art

* The gate is the HapticGate gate: `Art/Resources/HapticGate/GateOpen/gate_open_00.png`, the
  shut frame of the approved gate-opening animation (512 x 512, transparent; the credits play
  the same flipbook). Each door carries one half of it, cut at runtime (`Sprite.Create` on the
  frame's texture), drawn 320 x 320 mock px from 220 px down, exactly the mock's "HapticGate
  gate" image. The live seam sits on the frame's own red seam: `IntroLayout.GateSeamTop` /
  `GateSeamBottom` are the rows where the doors' inner edges (the columns either side of the cut)
  are drawn (87 - 306 of 512), `GateFrameTop` / `GateFrameBottom` the frame's (36 - 359), measured
  on the art's solid pixels and re-measured by `HomeIntroTest`. The seam is placed from the gate
  image's centre in its own scale, so it stays on the frame's seam on every screen shape, and its
  glow (56 mock px of pad) stays inside the frame's height. (The first version cut its
  doors from `Art/HapticGate~/industrial_gate_v3.png`, a different, steampunk vault door; those
  sprites are deleted.)
* `Resources/HapticGate/HapticGate_title_red.png`: the wordmark, moved here from
  `Art/UI/Splash/` (same guid) so it ships without a scene referencing it.
* `Art/Backgrounds/Resources/Worlds/Space/Backdrop/luna_moon.png`: the moon, as is.
* `Art/UI/Splash/HapticGate.png` (the original mark) stays where it is, pinned by
  `ArtRestyleTest`; nothing ships it.

## Haptics and sound

| when | haptic (`Haptics.Play`) | sound |
|---|---|---|
| each seam heartbeat (0.13 s, 1.23 s) | Light | |
| t 0.49 s | | the user's HapticGate clip starts (`GateAudio.PlayOpen`, once) |
| doors open (t 1.6 s, or a tap) | Firm | the clip's latch hit (1.11 s into it) lands here; after an early tap it jumps there (`GateAudio.AlignOpen`) |
| bars buzz on (open 1.45) | | neon buzz following the bars' flicker (`IntroAudio.PlayBars`) |
| each letter lights (open 2.0 - 2.7) | Light | a tick and a short buzz following the letter's flicker (`IntroAudio.PlayLetter`) |
| surge (open 3.0), PAUSE fully lit | Medium | the clip fades out over 0.8 s and the home music starts (`MenuMusic.ReleaseIntro`, once) |

* **The HapticGate clip** is `Audio/Resources/Audio/GateOpen/gate_open.wav` (5.6 s), byte for
  byte the user's own `Desktop/pause game audio/haptic gate/Neon Latch opening .wav` (also the
  old brand film's soundtrack). It plays under the shut gate, the doors and the seams, and
  carries the bars and letters until the surge. Its own last hit (5.1 s in) is never
  reached. `gate_rattle` / `gate_crack` are no longer played by the intro.
* **The neon** is synthesised once at runtime (`IntroAudio`): a 120 Hz hum with a soft saw
  edge and sparse crackle whose level follows the IntroSim step pattern, and a 35 ms glassy
  tick. Gains 0.16 / 0.2, well under the clip (0.9). No audio files.
* **The home music** (`MainMenuMusic`, play-on-awake) is held on a cold start: `MenuMusic`
  stops it the moment it adopts it while `IntroLaunch.Holding`, and the intro starts it at
  the surge. If the intro ends before the surge (could not build, the scene goes) the music
  starts then and the clip is cut in 0.1 s. Coming home later, or opening `startS4` in the
  editor, the music plays as before.
* All of it obeys OPTIONS: EFFECTS off starts no clip / buzz / tick, the EFFECTS slider scales
  them (`AudioListener.volume`), the music stays on the MUSIC bus. `HomeIntro.SoundCue`
  raises every cue's name (tests).

Launch-time overlay toasts (Codex back-pay, the account hint, the pre-registration reward)
are their own overlay canvases; one firing during the intro draws over the gate (not handled).

Haptics: Android `VibrationEffect.createOneShot` (12 / 22 / 34 ms, amplitude 70 / 150 /
255; the vibrator and effects are fetched once), iOS `UIImpactFeedbackGenerator` light /
medium / heavy. Both obey OPTIONS > VIBRATION (`vibrationEnabled`).

## Tests and previews

* `IntroSimTest` (pure, fake clock): the mock's timings, events in order, tap
  fast-forward and its cap, the 0.15 s lockout, never skipping, the hand-off's end
  state, layout fractions, cold start only, the haptics gate, zero allocations.
* `HomeIntroTest` (the real `startS4` on eight devices): the boot scene and scene
  order, doors covering the view, seams landing on the bars, the lit sign, the held menu,
  the hand-off, and the end state (logo at its pose, rows in place and clickable, rolled
  backdrop back, traffic flying, nothing of the intro left), taps and Back, cues and
  pulses, zero allocations per frame.
* ScreenFit screens `intro` (gate shut) and `intro-ready` (sign lit, TAP TO START).
* Stills: `scripts/unity-batch.sh -executeMethod HomeIntroPreview.Render -previewDir <dir>`
  (`-device <FitDevice id>`, `-world <World>`; default Frost on and-1080x2340-notch)
  writes `01_gate_closed.png` .. `08_home.png`.

## The credits' gate

The Credits still head their roll with the animated gate-opening logo (`GateOpenPlayer` +
`GateOpenFrames`, `Art/Resources/HapticGate/GateOpen/gate_open_00..68.png`, 512 px RGBA,
15 fps, 4.6 s, then the last frame). `HapticGateMark.Lockup`
(`Resources/HapticGate/hapticgate_lockup.png`) is its fallback.
