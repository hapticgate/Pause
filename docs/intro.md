# Home intro: "the ripple becomes the pause" (cold start)

On every cold start the HapticGate mark (the studio's seven red bars, December 2026) arrives on
black with the brand's tap ripple, HAPTICGATE types itself in under it, a softer tap ripples it
again, and then it folds: the bars line up, the stack turns a quarter as one body while it flies
to the PAUSE logo's pause bars, and the seven bars merge into the logo's two (the top four the
first, the bottom three the second). The black lifts off the home screen's world, the sign
flickers on like neon, the moon lights (Space), TAP TO START blinks, and the tap hands the
screen over to the normal home screen, or, on a first launch, to the cold open (`ColdOpen`,
docs/tutorial.md), which drops those same pause bars to start the first flight. It never plays
when coming home from a run, the tutorial or another menu page.

It replaced the riveted HapticGate gate (its doors, its red seam that became the bars) when the
studio changed its logo. The brand itself (geometry, colours, the tap's spring) is the marketing
repo's `hapticgate/marketing/brand/README.md`; `HapticGateMark` carries it in code. The sign's
ignition and the hand-off still follow the old mockups' CSS timings (`Pause-N3-SeamBars.dc.html`,
`Pause-N4-SpaceToWorld.dc.html`, `hapticgate/marketing/intro-mockups/`), half a second sooner.

Brand README status: its "Not changed yet" list still names Pause's home intro (`HapticGateMark.cs`,
`HomeIntro.cs`) as using the gate. That is done here (the intro and the credits both show the new
mark); the line should come off that list when the marketing repo is next edited.

## Code

| file | what |
|---|---|
| `Scripts/UI/Intro/IntroSim.cs` | `IntroSim`: the clock, the stages, the taps and every curve, pure (no GameObjects, no `Time`), fake-clock tested. `IntroLayout`: where things sit, from the mock's 390 x 844 frame. `IntroLaunch`: cold start only. |
| `Scripts/UI/Intro/HomeIntro.cs` | The MonoBehaviour: builds the sprites over the home scene, feeds the sim unscaled time and presses, places everything each frame, hands over and deletes itself. `HomeIntroBootstrap` starts it. |
| `Scripts/UI/Intro/BootScene.cs` | The boot scene's one component: arms the intro, loads `startS4`. |
| `Scripts/UI/HapticGateMark.cs` | The brand: the mark's geometry (105 x 105 box, seven 81 x 9 bars, 13 apart, left edges 0 / 20.25 / 7.5 / 12 / 16.5 / 3.75 / 24), the red set, the tap's push and spring, the wordmark's resource. Pure. |
| `Scripts/UI/HapticGateLockup.cs` | The mark over HAPTICGATE in uGUI (the credits' head), rippling on arrival and every 4 s. |
| `Scripts/UI/Intro/IntroAudio.cs` | The intro's synthesised sounds: the mark's thump, the neon buzz and tick. |
| `Shaders/Resources/Intro/IntroNeon.shader` | Sprite shader with a column clip, greyscale and brightness (per renderer). |
| `Scripts/Ship/Haptics.cs`, `Plugins/iOS/PauseHaptics.mm` (`PauseHapticPulse`) | Light / medium / firm one-shot pulses, behind SETTINGS > VIBRATION. |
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

Intro clock `t`; `open = t - 1.6` (the fold). Constants are in `IntroSim`.

| when | what |
|---|---|
| t 0 | Black over everything (the world behind waits dimmed to 15 % and pushed out to 1.25). |
| t 0.25 | The mark arrives with the tap: each bar appears (0.08 s) as its push lands, 28 ms after the one above, alternating left and right, hardest in the middle; the brand's spring pulls it back (velocity += -offset x 0.13, then x 0.74, per 60 fps frame, at most 9 mark units). Mark: 132 mock px, centred 368 px down. |
| t 0.5 - 0.9 | HAPTICGATE types itself in under the mark, a letter every 40 ms (214 mock px wide, 470 px down). |
| t 1.05 | A softer tap (0.6) ripples the mark again. |
| open 0 | The fold: a third tap, full strength (the HapticGate clip's latch hit lands here). HAPTICGATE backspaces away in 0.25 s. |
| open 0.08 - 0.34 | The ripple straightens: the bars line up, left edges together, the gaps close from 4 to 1 unit. |
| open 0.1 - 0.66 | The stack flies to the sign's pause bars, shrinking until its seven bars stand side by side in the two bars' footprint, each as long as the pause bars on average, `cubic-bezier(.6,0,.2,1)`. |
| open 0.14 - 0.64 | It turns a quarter, anticlockwise (the top bar ends on the left), `cubic-bezier(.55,0,.25,1)`. |
| open 0.5 + 0.025 k | Bar k slides into its pause bar (0 - 3 the first, 4 - 6 the second) over 0.32 s, taking its exact rect and the logo's red (`#d40d0e`). All seven have landed at 0.97. |
| open 0.15 - 0.9 | The black lifts off the (still dim) world; the world pushes in from 1.25 to 1 over 0.1 - 1.9, `cubic-bezier(.2,.8,.2,1)`. |
| open 1.0 | The lit bars buzz on (0.5 s, stepped: on, off, on, 0.2, on) and the mark's bars are gone: the neon art takes over from the flat red on the same pixels. From 1.5 they hum (+15 % brightness, 1.3 s period). |
| open 1.5 / 1.7 / 1.85 / 2.05 / 2.2 | P, A, U, S, E flicker on (0.45 - 0.55 s each, stepped: on, off, 0.8, off, on, 0.4, on). |
| open 2.5 | Surge: the whole sign's brightness goes to 1.9 and back to 1 over 0.5 s. The moon lights (0.9 s: alpha 0.5 to 1, brightness 0.12 to 1.7 to 1) with a red glow round it, and the dark veil over the backdrop (85 %) lifts over 1.2 s. |
| open 3.2 | TAP TO START fades in (0.3 s), then blinks from 3.5 (1.1 s period, 1 / 0.25). The intro waits here: 4.8 s after launch (the gate took 5.3). |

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

* A tap on the mark folds it at once (the HapticGate clip starts on its latch hit, or jumps
  there if it is already playing). Ripples it skipped are not played late.
* After that a tap never skips: each one raises the playback speed, 1x, 2.5x, 4x
  (capped). Everything still plays, events included; the music still starts at the
  surge, once. At TAP TO START the speed is 1x again.
* Taps in the first 0.15 s (real time) are dropped. Taps during the hand-off do nothing.
* The first launch (the tutorial never passed: `HomeIntro.FirstLaunch`, user 2026-12-13) drops every tap
  before TAP TO START (`IntroSim.noRush`): the mark folds at 1.6 s and the show plays at 1x. TAP TO START still
  starts. A returning pilot keeps both taps above.
* A press is the frame a finger / mouse button / key goes down; several in one frame are
  one. Android Back is a tap too (a `BackNavigator` layer that always consumes it, so the
  home screen's "press back again to quit" cannot fire under the intro).

### Into the cold open (first launch)

TAP TO START on a first launch (or a replay from Options) goes into PLAY: `ColdOpen` takes the
screen over the same lit sign, and its first beat drops the sign's two pause bars (the ones the
mark just became) into the world. So the brand's bars run straight through: ripple, pause bars,
the first pause. A replay starts on the lit sign and TAP TO START, without the mark.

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
  out. The mark's bars only enter the box as they become the pause bars, flat red, and
  are gone the moment the lit bars buzz on (open 1.0). Their targets are `IntroLayout.Bars`
  (x 0.148 - 0.179 / 0.187 - 0.218, y 0.426 - 0.642 / 0.426 - 0.580 of the image), read off
  the stand-in sign as drawn that frame, so they land exactly while the world still pushes in.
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
  sign 0 / 1, the black 2000, HAPTICGATE 2005, the mark's bars 2010 - 2016. The prompt
  is its own overlay canvas (order 50) with PLAY's font and `MenuStyler.StyleLabel`.
* **Layout** (`IntroLayout.Compute`): sizes scale with the smaller of width / 390 and
  height / 844, centres keep the mock's fractions of the screen height; the black covers the whole view.
  The sign is drawn smaller when its letters (which reach 0.425 of the image right of its
  centre) would leave the safe area's sides (`HomeIntro.SignFit`: waterfall edges).

If the logo, the shader or any intro sprite is missing, the intro is skipped and the home
screen shows as it is.

## Art

* **The mark is drawn in code**: seven quads of a 4 x 4 white texture (point filtered), one
  per bar, coloured from the red set (`#ff3b4d` down to `#a3122f`), so each bar moves, turns
  and resizes on its own and its edges stay crisp at any size. Geometry and colours are
  `HapticGateMark`, the brand README's numbers.
* `Resources/HapticGate/hapticgate_wordmark.png`: HAPTICGATE in Martian Mono Bold, ivory
  `#f3eee0`, cut from the brand's `logo/lockup/hapticgate-lockup-for-dark-bg.png` (970 x 123,
  transparent). The crop is ten equal 97 px cells, one letter each, so the neon shader's column
  clip types it in and out a letter at a time (`HomeIntroTest` checks every cell has ink and no
  cell edge does). Martian Mono is SIL OFL 1.1 (Evil Martians); this is a rendering of it from the
  studio's own lockup, no font file ships.
* `Art/Backgrounds/Resources/Worlds/Space/Backdrop/luna_moon.png`: the moon, as is.
* Gone with the gate: the gate frame the doors were cut from (and the credits' whole 69-frame
  gate-opening flipbook, `Art/Resources/HapticGate/GateOpen`, about 20 MB), the red "HapticGate"
  title wordmark and the old static lockup. `Art/UI/Splash/HapticGate.png` (the original mark)
  stays where it is, pinned by `ArtRestyleTest`; nothing ships it.

## Haptics and sound

| when | haptic (`Haptics.Play`) | sound |
|---|---|---|
| each ripple of the mark (t 0.25, 1.05) | Light | the mark's thump (`IntroAudio.PlayTap`, the second at 0.6) |
| t 0.49 s | | the user's HapticGate clip starts (`GateAudio.PlayOpen`, once) |
| the fold (t 1.6 s, or a tap) | Firm | the clip's latch hit (1.11 s into it) lands here; after an early tap it jumps there (`GateAudio.AlignOpen`) |
| bars buzz on (open 1.0) | | neon buzz following the bars' flicker (`IntroAudio.PlayBars`) |
| each letter lights (open 1.5 - 2.2) | Light | a tick and a short buzz following the letter's flicker (`IntroAudio.PlayLetter`) |
| surge (open 2.5), PAUSE fully lit | Medium | the clip fades out over 0.8 s and the home music starts (`MenuMusic.ReleaseIntro`, once) |

* **The HapticGate clip** is `Audio/Resources/Audio/GateOpen/gate_open.wav` (5.6 s), byte for
  byte the user's own `Desktop/pause game audio/haptic gate/Neon Latch opening .wav` (also the
  old brand film's soundtrack). It swells under the mark, its latch hit lands on the fold, and it
  carries the bars and letters until the surge. Its own last hit (5.1 s in) is never reached.
* **The mark's thump** is synthesised once at runtime (`IntroAudio.TapSamples`): a sine falling
  150 to 55 Hz over 0.16 s with a 4 ms knock on top, so a phone speaker still hears the touch.
  Gain 0.5 x the tap's strength, under the clip (0.9). No audio file.
* **The neon** is synthesised the same way: a 120 Hz hum with a soft saw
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
are their own overlay canvases; one firing during the intro draws over the mark (not handled).

Haptics: Android `VibrationEffect.createOneShot` (12 / 22 / 34 ms, amplitude 70 / 150 /
255; the vibrator and effects are fetched once), iOS `UIImpactFeedbackGenerator` light /
medium / heavy. Both obey SETTINGS > VIBRATION (`vibrationEnabled`).

## Tests and previews

* `IntroSimTest` (pure, fake clock): the mark's ripple (the brand's push and spring, the stagger,
  the cap, settling between taps), the fold's three moves and the bars' split, HAPTICGATE's typing,
  the black, the sign's timings, events in order, tap fast-forward and its cap, the 0.15 s lockout,
  never skipping, the hand-off's end state, layout, cold start only, the haptics gate, zero
  allocations.
* `HomeIntroTest` (the real `startS4` on eight devices): the boot scene and scene order, the black
  covering the view, the mark at the brand's geometry and colours inside the safe area, HAPTICGATE
  under it, every frame of the fold on four screen shapes (each bar lands exactly on its pause bar,
  upright, and stays on it as the sign pushes in), the lit sign, the held menu, the hand-off, and the
  end state (logo at its pose, rows in place and clickable, rolled backdrop back, traffic flying,
  nothing of the intro left), taps and Back, cues and pulses, the wordmark's letter cells, zero
  allocations per frame.
* ScreenFit screens `intro` (the mark up) and `intro-ready` (sign lit, TAP TO START).
* Stills: `scripts/unity-batch.sh -executeMethod HomeIntroPreview.Render -previewDir <dir>`
  (`-device <FitDevice id>`, `-world <World>`; default Frost on and-1080x2340-notch)
  writes `01_mark.png` .. `08_home.png`.
* Every frame: `scripts/unity-batch.sh -executeMethod HomeIntroPreview.Frames -previewDir <dir>`
  (`-path home|coldopen`, `-fps 30`, `-height 1170`): the cold start to TAP TO START, the tap,
  then the hand-off home, or the cold open's first seconds (first launch, Space). For a GIF.

## The credits' logo

The Credits head their roll with the same brand: the mark over HAPTICGATE (`HapticGateLockup`,
300 canvas units wide), drawn in uGUI from `HapticGateMark`. It rides with the rising text,
ripples as the screen opens (0.3 s) and softly every 4 s after, on the roll's own clock
(`CreditsMove.Step`). The 69-frame gate-opening flipbook and `GateOpenPlayer` are gone.
