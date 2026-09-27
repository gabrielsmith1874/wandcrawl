# The Display frame cap holds to at most 144 Hz

Status: proposed

Amends [ADR 0007](0007-rendering-runs-at-display-refresh-within-a-render-budget.md) (rendering runs at display refresh). Adds no package and changes no layering.

## Context

ADR 0007 renders once per display refresh and derives its budget at 144 Hz: 2.4 world renders per tick (144 / 60), 6.94 ms per display frame amortized. [ADR 0010](0010-the-render-budget-holds-a-new-ticks-frame-within-a-144-hz-frame.md) (proposed) keeps that tick check and adds a frame check at 80% of a 144 Hz frame. Nothing bounds the rate above 144 Hz.

The defaults are frame cap Display and vsync on. With vsync on, `FramePacer.Configure` gives Display no cap of its own (`FrameTicks` 0) and vsync paces the shell, so it renders once per refresh whatever the refresh is. On a 320 Hz display that is 320 renders a second, 5.3 per tick instead of 2.4, and the tick check becomes the p95 simulation plus 5.3 p95 renders. With the between-tick p95 of 2.1 to 2.8 ms ADR 0010 measured on the reference class, that is about 11 to 16 ms of 16.67, near or past the budget on a machine the budget says is enough.

The CPU cost follows the frame rate. A Release build of the shell on a 320 Hz display, defaults, was seen using about 3.4 cores. A throwaway headless driver (not kept) of the `floor` scene as the shell drives it (tick slots from real time, one `Present` a frame, a blocking timer in place of vsync; process cycles, not sampled CPU times) measured on the development machine (Ryzen 5 3600, shared with other work, so compare rows only with each other):

| Frame rate | Scheduler spin | CPU, cores (spread over 2 to 4 runs) |
|---|---|---|
| 320 | 2000 (before) | 2.57 to 2.69 |
| 320 | 200 (now) | 1.21 to 1.53 |
| 144 | 2000 (before) | 1.22 to 1.37 |
| 144 | 200 (now) | 0.66 to 0.74 |

The driver leaves out the texture upload, the GPU post and the driver's own present, so the shell uses more than these; the rows compare with each other only.

The frames above 144 buy little: the simulation moves at 60 Hz and every frame between ticks is an interpolation of the same two states.

Holding to a rate with vsync on is not free of judder. `Hold` runs at the end of the frame and the present then waits for the next refresh, so a frame is shown on refresh boundaries. 144 does not divide 320 (320 / 144 = 2.22), so frames stay up for 2 or 3 refreshes (6.25 or 9.38 ms) in a repeating pattern instead of an even 6.94 ms. On a variable refresh display (G-Sync, FreeSync) the cadence may be even; that is not measured here.

## Decision

- **Display holds to the display's refresh rate, at most 144 Hz.** At or below 144 Hz, Display behaves as now. Above it, the pacer holds each frame to 144 Hz, with vsync on or off.
- The other caps are unchanged. A player who wants every refresh on a fast display picks Uncapped with vsync on (paced by vsync, as Display is today) or 240.
- The budget of ADR 0007 and ADR 0010 then holds for the default Settings on every display: at most 2.4 renders per tick.

## Considered Options

- **Keep Display at the full refresh:** rejected. The default then runs past the budget the ADRs set, on the displays whose owners are most likely to notice a stall, and costs about twice the CPU of 144 Hz (1.2 to 1.5 cores against 0.7) for interpolated frames.
- **Hold to a whole fraction of the refresh rate at or under 144 Hz** (the largest refresh / n, for an even cadence on a fixed refresh display): rejected as the default. It gives 106.7 Hz on 320 Hz and 82.5 Hz on 165 Hz, a visible step down on common displays, to fix a judder of one refresh at 300 Hz and more.
- **The smallest whole fraction at or above 144 Hz** (320 gives 160, 240 gives 240): rejected. It keeps an even cadence but leaves the budget unbounded (240 Hz is 4 renders per tick).
- **Change the default Setting to 144 and leave Display alone:** workable, but a player who picks Display on a 320 Hz display gets the unbounded rate back without knowing it, and Settings already saved as `display` keep it.
- **Leave the rate alone and only stop the scheduler's workers spinning between frames:** that is done anyway (`SpinsBeforeSleep` 2000 to 200), with no ADR since it changes no rule, and halves the CPU at 320 Hz. It does not bound the renders per tick, which is what the budget is.

## Consequences

- `FramePacer.Configure` takes Display as `min(displayHz, 144)` when vsync is off, and 144 when vsync is on and the display is above 144 Hz. The shell's README, where it states what Display does, follows; the setting's name stays `display` in `settings.json` and `DISPLAY` in the Pause Menu. The shell has no tests (tests never reference Game), so the rule is checked by hand in the shell on a display above 144 Hz, counting frames over time.
- A smoke run is forced to Display with vsync on, so on a display above 144 Hz its frames run at 144 Hz too; it plays one tick slot per frame, so it takes longer but stays the same run.
- On a fixed refresh display above 144 Hz whose rate is not a multiple of 144, frames are shown for an uneven number of refreshes. Interpolation hides most of it (the error is under one refresh, 3.1 ms at 320 Hz); a player who minds picks Uncapped.
- `Hold` sleeps while more than 2 ms remain and spins the rest. With vsync on that spin now runs every frame above 144 Hz, up to 2 ms of each 6.94 ms frame on the main thread (about 0.3 of a core). A high resolution waitable timer on Windows, or a shorter spin, would cut it; that is a shell change for later and needs no ADR.
- AGENTS.md and the perf-reviewer, where they say rendering runs at display refresh, add "at most 144 Hz".
