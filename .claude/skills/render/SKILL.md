---
name: render
description: Render a Wandcrawl scene or Input Log headless to a PNG and State Dump, then look at it. Use for any change that alters pixels or behavior, before claiming visual work is done, and whenever you need to see the game.
---

# Render

Everything on screen (world, VFX, interface) is drawn by Core into the 480x270 world framebuffer (ADR 0003), so a headless render shows exactly what the game shows, minus the optional GPU post.

## Steps

1. Pick the scene, seed and tick. Scenes come from `Content.Scenes`; an unknown `--scene` prints the list. Golden ticks, a good default: `floor` at 120, `room` at 120, `materials` at 600, `crypt` at 120, `test-pattern` at 120. `floor` is the scene the game plays; `dotnet run --project src/Wandcrawl.Tools -- floor` draws a whole Floor from above.
2. Render from the repo root, at 1x for readability and 3x for pixel detail:

   ```sh
   dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/room.png --dump artifacts/render/room.txt
   dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/room-x3.png --scale 3
   ```

   Add `--menu pause|settings|controls|restart` to draw a Pause Menu page over the frame.
3. For scripted input (walking the Wizard, panning `materials` or `crypt`), write an Input Log under `artifacts/` (format in `src/Wandcrawl.Tools/README.md`) and replay it:

   ```sh
   dotnet run --project src/Wandcrawl.Tools -- replay --log artifacts/render/walk.log --tick 600 --out artifacts/render/walk.png --dump -
   ```

4. Open every PNG with the Read tool and look at it. Read the State Dump (tick, State Hash, the Wizard's position, entity counts, Material counts). For motion, render the same scene at several ticks.
5. Judge against the art direction in `docs/design/vision.md` (Art direction): palette on dithered Ramps, dark outlines, light from the top left, the Light Field's pools and shadows, and the Wizard readable over busy Materials and in dark Rooms. For art, also run the bake skill and check the Contact Sheet.
6. Iterate: change the Art Script, Ramp or renderer rule, render again, look again.

## Notes

- Output goes under `artifacts/` (gitignored). Never commit a render.
- `render` and `replay` draw with the atlas built in memory from the Art Scripts, so they never need a bake.
- A render shows the world before GPU post. For the shell's post, use `dotnet run -c Release --project src/Wandcrawl.Game -- --mute --smoke-ticks 300 --screenshot artifacts/render/shell.png`.
- If a Golden Snapshot test fails, the received and diff images are in `artifacts/snapshots/`. Look at both before approving anything (`WANDCRAWL_APPROVE=1 dotnet test`).
