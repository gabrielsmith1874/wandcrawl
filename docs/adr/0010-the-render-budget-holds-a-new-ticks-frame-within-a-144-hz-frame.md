# The render budget holds a new tick's frame within a 144 Hz frame

Status: proposed

Amends the budget of [ADR 0007](0007-rendering-runs-at-display-refresh-within-a-render-budget.md). Adds no package and changes no layering.

## Context

ADR 0007 set two checks: the world render of a new tick at most 2.5 ms at p95, and the p95 simulation plus 2.4 p95 world renders (144 / 60) within one tick (16.67 ms). The 2.5 ms figure came with the engine from Grimoire Aeterna, where it was never met either: its own lighting record measured renders past 2.5 ms at p95 with the lighting off.

Measured with `bench` in Release on the development machine (Ryzen 5 3600, the reference class), 4 workers, the default 120 warmup and 600 timed ticks. Other agents were building on the machine throughout, so single runs vary by a millisecond or more; compare pairs run back to back, not absolutes. "Before" is `feat/mvp` at 3047135; "after" adds the kept shade of `CellRenderer` (a Cell whose shade neither follows the tick nor reads a changed Cell is copied from the last shade).

| Scene | Lighting | Workers | New-tick render mean / p95 ms, before | After | Between ticks mean / p95, after | Sim p95, after |
|---|---|---|---|---|---|---|
| `stress` | High | 4 | 3.70 / 4.91 | 3.28 / 5.50, quietest run 2.83 / 3.72 | 1.47 / 2.12 | 1.1 to 1.5 |
| `stress` | Off | 4 | 2.53 / 5.15 | 1.48 / 1.88 | 0.57 / 0.78 | 1.1 |
| `stress` | High | 1 | 10.88 / 15.03 | 8.34 / 11.35 | 4.40 / 6.22 | 3.5 |
| `room` | High | 4 | 3.07 / 4.44 | 2.52 / 4.01 | 1.31 / 2.34 | 0.4 |
| `room` | Off | 4 | 2.32 / 3.66 | 2.01 / 3.81 | 0.85 / 1.50 | 0.9 |
| `floor` | High | 4 | 3.50 / 7.21 | 2.47 / 4.63 | 1.49 / 2.82 | 0.2 |

Where a new tick's render goes (the stress scene on one worker, where the noise is lowest): shading the Cells 2.2 ms, done once a tick (4.0 before the kept shade); then in every frame, of a new tick or between ticks, the lighting apply 3.6 ms, of which composing each pixel through the tone curve and glints is 2.5, the frame's lights readied 0.55 (mostly the sights of the lights that cast shadows, which drift every frame in the stress scene), the Light Field 0.3, the vignette 0.2. On 4 workers the lighting apply alone is about 1 ms a frame. Removing bounds checks from the compose loop gave no gain measurable over the noise and was dropped.

So a lit frame of a new tick does not come under 2.5 ms at p95 on the reference class without cutting the lighting the art direction asks for (the Light Field, moving shadows, haze and glints), while the tick check passes with room: about 8 to 11 ms of 16.67, or 3.3 to 4.5 ms per 144 Hz frame amortized against the 6.94 ms ADR 0007 derives. What the 2.5 ms cap guards in practice is the one frame in each tick that carries both the simulation and a full render: it must not miss its 144 Hz frame.

## Decision

- **Replace the 2.5 ms cap with a frame check:** the p95 simulation plus the p95 world render of a new tick at most 5.5 ms, 80% of a 144 Hz frame (6.94 ms), leaving the rest for the upload, the post and presenting.
- **Keep the tick check** of ADR 0007 (p95 simulation plus 2.4 p95 renders within 16.67 ms) and the slow tick (the same with the p99 simulation).
- **The Encounter cap is the enemy load:** an Encounter holds at most 8 enemies, and `bench --scene floor` fights through Floors with a `FloorPilot` and reports the most enemies, Projectiles and Shots at once. This settles ADR 0007's "no enemy or Projectile counts are checked yet".
- Budgets are confirmed on an idle machine of the reference class; a bench on a shared machine is compared back to back only.

## Considered Options

- **Keep 2.5 ms and cut lighting until it holds:** rejected. It trades the art direction's lighting for a figure that was inherited, not derived, while the frame it protects has room.
- **A plain larger render cap (4.5 ms):** workable, but not tied to anything; the frame check says what must hold (the new tick's frame fits its display frame) and grows or shrinks with the simulation's share.
- **Measure the mean instead of p95:** rejected. Stutter is what the player sees, so the tail stays the measure.

## Consequences

- When accepted: `BenchReport` replaces `RenderWithinBudget` with a frame check (`Sim.P95 + Render.P95 <= 5.5`), `BenchCommandTests` follow it, and AGENTS.md, the Tools README and the perf-reviewer state the new budget. Until then `bench` keeps reporting the 2.5 ms check, which fails.
- Further render work is still worth doing and has a known target: the per-pixel compose of the lighting apply and the sights of drifting shadowed lights.
