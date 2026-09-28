# Wandcrawl.Game

The MonoGame DesktopGL shell: window, input devices, audio output, GPU upload of the world framebuffer, integer upscale and optional post. It holds no gameplay and no interface: the Pause Menu and everything else on screen are drawn by Core into the framebuffer.

## Allowed dependencies

- `Wandcrawl.Core`.
- `Wandcrawl.Art`, only to load baked output (`ArtBake.TryLoad`, `ArtBake.LoadSounds`).
- `MonoGame.Framework.DesktopGL`.
- Never `Wandcrawl.Tools`. Enforced by `tests/Wandcrawl.Tests/Architecture`.

Adding a dependency is an architecture change (ADR 0004).

## Entry points

- `Program.cs` parses `ShellOptions`, then creates and runs `WandcrawlShell`. Bad options exit with code 2.
- `WandcrawlShell` (window title `Wandcrawl`) renders once per display frame, decoupled from the 60 Hz simulation (ADR 0007). Each frame it samples the devices, and `FramePacer` releases the 1/60 s tick slots due (at most `FramePacer.MaxCatchUp`, 15, a quarter of a second, per frame; time beyond that is dropped, so a stall never spirals, and plays as slow motion, which the console reports at most once a second). Each slot runs Core's `PlaySession.AdvanceFrame`, which runs the ticks due at the scene's Time Scale. Then `PlaySession.Present` draws the scene (or the open Pause Menu) into a 480x270 `Framebuffer` between its last two ticks (the blend is `SimulationHost.BlendAt` of the slot fraction). The frame is uploaded straight from the framebuffer's array and drawn at the largest integer scale that fits (or the Settings' screen scale, if smaller), letterboxed, with point sampling: shifted by the camera's sub-Cell offset (`IPlayScene.View`), with the pixels the scene marks still (alpha 255, such as the Wizard) drawn unshifted on top, then `GpuPost`. A Debug build says at start that it plays slowly.
- `FramePacer` owns real time: the tick slot accumulator, the blend fraction and the frame cap. The shell applies the Settings' frame cap (Display, 60, 120, 144, 240, Uncapped) and vsync at start and whenever they change; Display holds to the display's refresh rate (read from SDL, 60 when unknown), at most 144 Hz (ADR 0012): with vsync off the pacer holds each frame to it, with vsync on vsync paces a display up to 144 Hz and the pacer holds a faster one to 144. The rule has no test (tests never reference Game); check it by hand on a display above 144 Hz, counting frames over time.
- `DeviceInput` maps devices to one `TickInput` per display frame (table below); the pad cursor moves by real time. Mouse buttons count only while the window has focus, and not until both are up after it gains it, so the click that focuses the window neither casts, blinks nor restarts.
- `GpuPost` is the optional, cosmetic post: a bloom of the brightest pixels and a faint vignette toward the window corners. The bloom is built on the GPU from the uploaded world texture without shaders, so it costs the CPU nothing. No content pipeline. The post effects Setting (F2 flips it and saves it) turns it on or off; `--no-post` keeps it off for the session.
- At start the shell loads the baked atlas from `artifacts/bake/` (relative to the working directory). When it is missing, unreadable or older than the Art Scripts, it prints why (`art: ...`) with the bake command and draws placeholder Sprites instead.
- `ShellAudio` loads the baked sounds from `artifacts/bake/` into Core's `Mixer`, plays through it every Sound Cue the scene raises and, once a display frame, the scene's `Mood` for the music and the Ambience (paused while the Pause Menu is open), and streams its stereo output to a `DynamicSoundEffectInstance` a few short buffers ahead. Volumes come from the Settings: master, sound effects (the Ambience with them) and music. A missing or unreadable sound only silences that sound; no audio device silences everything. `--mute` loads nothing.
- Core's `FileSettingsStore` keeps the Settings at `settings.json` in a `Wandcrawl` folder under the user's app-data folder (`%APPDATA%` on Windows). The shell loads them at start and moves an unreadable file aside to `settings.json.unreadable`. It applies the Settings at start and again whenever they change (from the Pause Menu or F2): volumes, post, fullscreen (borderless, at the desktop's resolution), the window size of a fixed screen scale, the frame cap and vsync. A smoke run is never fullscreen.
- The shell plays one scene through Core's `PlaySession`: `--scene` (default `prologue`) on `--seed` (default 1). Pause opens the Pause Menu, and while it is open no tick runs; Restart makes the scene again on the next seed; a scene asking for another (the Hub's Trapdoor for `floor`, a click or Enter on the Game Over screen for `hub`) is made on the next seed; the shell exits when Quit Game is chosen. Esc never quits on its own.
- On exit the shell writes the current scene's Input Log to `artifacts/replays/latest.log` (relative to the working directory), ready for `replay`. A smoke run writes none.
- `SmokeInput` is the fixed script of a smoke run: walk a square, wobbling, the Aim sweeping round and casting two seconds in every three.

| Intent | Keyboard and mouse | Gamepad |
|---|---|---|
| Move | WASD or arrows | Left stick or D-pad |
| Aim | Mouse (from the Wizard toward the pointer) | Right stick |
| Cast (hold) | Left mouse button | Right trigger |
| Blink | Space or right mouse button | Left trigger or left shoulder |
| Confirm (take a menu entry) | Enter or Space | A |
| Pause (open the Pause Menu, or back one level in it) | Escape | Start, or B in the menu |
| Edit the Wand (open or close the Wand Editing Screen) | Tab | Back, or B on the screen |
| Travel Map (open or close it) | M | Y, or B on the map |
| Pointer (menu entries) | Mouse, left button | Right stick moves a pad cursor, A presses it |
| Post on or off | F2 | |

The pointer follows the mouse until the right stick moves, then the pad cursor until the mouse moves again. In play the right stick aims by its tilt and puts the pointer (and so the Reticle) that way from the Wizard; in the Pause Menu, on the Wand Editing Screen, on the Travel Map and on the Spell Choice (`IPlayScene.Editing`) it moves the pad cursor. The mouse's Aim runs from `IPlayScene.AimOrigin`, the Wizard's chest on the last frame drawn, which its Wand floats round. The pad's A both confirms and presses the pointer. In the Pause Menu, movement steps the highlight (up and down) and the Settings (left and right). On the Wand Editing Screen, left and right step the highlight along the Wand's places, Confirm picks a Spell up and puts it down, and the pointer drags one. On the Travel Map, movement steps the highlight to the nearest Room that way, Confirm or a click travels. On the Spell Choice a run opens on, left and right step the highlight, Enter, pad A or a click chooses; Space alone chooses nothing, as on the Game Over screen. The Pause Menu's Controls page lists the same bindings; keep it in step with this table. 

## Running

```sh
dotnet run -c Release --project src/Wandcrawl.Game -- --mute                          # play (always Release: Debug is several times slower)
dotnet run -c Release --project src/Wandcrawl.Game -- --seed 7 --no-post --mute       # options
dotnet run -c Release --project src/Wandcrawl.Game -- --mute --smoke-ticks 300        # smoke run, exits 0
dotnet run -c Release --project src/Wandcrawl.Game -- --mute --smoke-ticks 300 --screenshot artifacts/render/shell.png
```

Options: `--scene <name>`, `--seed <n>`, `--smoke-ticks <frames>` with `--screenshot <png>`, `--no-post`, `--mute`.

A smoke run opens the window, plays `SmokeInput` for the given number of frames, one tick slot per frame at the latest tick (no blend), so it is the same run on any display, with throwaway Settings in memory (`MemorySettingsStore`) and no sound. It prints its frame count, tick count and State Hash, and exits 0. `--screenshot` saves its last window frame, post included, as a PNG: the one way to look at the post, which snapshots never cover.

## Conventions

- The shell owns wall-clock time; the simulation only sees ticks, and drawing only a blend between the last two. Never pass real time into Core.
- Devices map to `TickInput` here; Core sees only Tick Inputs, never devices. Edge detection (pressed this frame) happens here; the shell carries edges over display frames that run no tick slot, and the host over slots that run no tick.
- The runtime is pinned: the project sets no `RollForward`, and release builds are published self-contained, so every machine runs the same .NET runtime and JIT (ADR 0002).
- Post effects are optional and cosmetic. Nothing gameplay-relevant lives in post (ADR 0003), because snapshots only cover the CPU framebuffer.
- No gameplay rules, randomness, content or interface drawing here. If logic affects state or the framebuffer's pixels, it belongs in Core.
- The OS mouse cursor is hidden; Core draws the pointer into the framebuffer.
- The shell chooses the Settings store (`FileSettingsStore.InAppData()` to play, `MemorySettingsStore` for a smoke run) and hands it to `PlaySession`. The simulation never does file IO.
- `--scene` accepts only a registered scene that is an `IPlayScene` (today `floor` and `room`); any other name exits with code 2 and the reason.
