# Rendering runs at display refresh, interpolated, within a render budget

Status: accepted

## Decision

**Rendering is decoupled from the tick.** The simulation stays a fixed 60 Hz ([ADR 0002](0002-strict-determinism.md)). The shell renders once per display refresh (for example 144 Hz):

- A real-time accumulator in the shell releases one 1/60 s tick slot at a time; the Time Scale credit ([ADR 0006](0006-slowed-time-runs-fewer-ticks-and-a-standstill-holds-the-world.md)) turns slots into ticks. Catch-up is capped at a few ticks per frame, and time beyond the cap is dropped rather than spiralling.
- Each frame draws between the last two simulation states, blended by the fraction of the next slot already elapsed: Entity positions, Projectiles, the camera and screen shake. The camera moves by sub-pixels (the GPU upscale offsets the frame); Sprites stay snapped to the art pixel grid.
- Presentation-only animation (particles, shake, flashes, light flicker) advances by frame time. Sprite frame animations such as walk cycles stay stepped by the tick.
- Interpolation state and every presentation effect are never hashed, never replayed and never feed simulation state. Presentation randomness uses its own generator, never a simulation Rng stream.
- Headless renders and Golden Snapshots draw the latest tick exactly (blend fraction 1) and advance presentation time by one tick per tick, so they stay bit-exact.

**Budget** (Ryzen 5 3600 class): the world render of a new tick at most 2.5 ms at p95, and simulation p95 plus 2.4 world renders (144 / 60) at most one tick (16.67 ms), which is 6.94 ms per display frame amortized.

## Considered Options

- **Render once per tick (fixed time step with vsync):** rejected. It judders on high refresh displays, and catch-up updates spiral.
- **Extrapolation instead of interpolation:** rejected. It overshoots on turns and hits; one tick of latency is acceptable.

## Consequences

- Rendering needs the previous tick's positions for Entities, Projectiles and the camera, kept as presentation state beside the simulation.
- Frame cap and vsync are Settings.
- `bench` times the test Room under heavy dynamic light and Materials churn (water, sand, oil and fire scattered over the Room every tick, 12 explosions and 150 drifting lights round the Wizard) and fails when either check fails: the p95 world render of a new tick passes 2.5 ms, or the p95 simulation plus 2.4 p95 world renders passes 16.67 ms. Run it in Release; CI runs it as information only.
- No enemy or Projectile counts are checked yet. The MVP sets them, and `bench` gains them then.
