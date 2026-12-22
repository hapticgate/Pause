# Trailer capture (Season 3 + Spire marketing video)

Headless 60 fps gameplay clips for the HapticGate YouTube video and Shorts. Editor only; nothing here reaches a player build.

    TRAILER_SHOTS="planetfall:16,fly:20,elite:carillon:20,boss:30" scripts/trailer-capture.sh

How it works: `TrailerPreviewCapture.Run` (Editor/Marketing) starts Play mode in a disposable project copy (`<checkout>-trailer`, product name
`Pause-trailer`, so developer mode and the capture's PlayerPrefs never touch the editor's save), installs `TrailerRecorder` (main camera into a
RenderTexture, Time.captureFramerate 60, raw frames piped to ffmpeg, H.264 yuv420p BT.709) and runs `MarketingRunner` in its `MC_TRAILER=1` mode
(`MarketingRunner.Trailer.cs`): the autopilot (`MarketingAutopilot`) flies, dodges, blinks, taps level-up cards and refills hearts, so the demo
pilot never dies in a take. Dev unlocks jump straight to a world (`TRAILER_WORLD`, default 7 = Spire).

Elite shots (`elite:carillon|steam_kettle|gale_vane|arc_rigger|rivet_press`) bring the named elite on screen unrecorded, then film the real launch and attack: the run's seed is chosen so the band's ground carries the elite's dock (`ClimbBands.SeedOverride`), the climb is carried to that band with the developer level clock (`WorldManager.DevSetLevelClock`, behind developer mode), the dock is placed with Spire's own site spawner while the backdrop alone is stepped ahead (as SpireEliteCapture does), then the elite is parked on it, launches, and its first scripted attack is forced once it holds station (about 6 to 9 s into the clip). Arc Rigger's pilot flies under a planted pylon and shoots it. Moments logged before a clip rolls carry t = -1.

Shot kinds (each is a fresh run of the scene): `planetfall` (from the scene load), `fly`, `levelup`, `elite:<name>` (carillon, steam_kettle,
gale_vane, arc_rigger, rivet_press; called in with the clip rolling so the dock launch is filmed), `enemy:<roster key>` (spire_big,
spire_fighter_5/6/7), `boss`. Each takes an optional `:seconds`.

Options: `TRAILER_W`/`TRAILER_H` (1080x1920 default, 1920x1080 works), `TRAILER_HUD=1` (overlay canvases drawn into the footage through a second
camera), `TRAILER_HYPE=1` (full drone squad, levelled shot atoms), `TRAILER_WARMUP` (unrecorded flying before the clip, default 15 s),
`TRAILER_SHIP`, `MC_OUT` (clips land in `<MC_OUT>/video/raw/<world>_<shot>.mp4` next to `trailer_moments.jsonl`, every notable event with its time in
the clip). Runs through `scripts/unity-batch.sh` (one Unity job at a time); needs ffmpeg.

The edit (cuts, crossfades, captions, end card, music slot) lives outside the repo with the storyboard.
