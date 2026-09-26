# Strict determinism

Status: accepted

## Decision

The simulation runs on a fixed 60 Hz tick. All randomness comes from seeded Rng streams, one per system. Simulation code never reads wall-clock time and never depends on unordered iteration or thread scheduling. The same build, seed and Input Log always produce the same world, bit for bit, on every machine and operating system. This is what makes headless renders reproducible, Replays exact, snapshot tests stable and runs shareable by seed. Adding determinism later is close to impossible.

Replays and State Hashes must match across machines and operating systems, not only on one machine, so:

- **No floating point in simulation.** `float`, `double`, `decimal`, `MathF`, `System.Numerics` vector types and `Rng.NextFloat` are banned in simulation code: combat, Wand evaluation, Materials, Room and Floor generation, Entities, the simulation host, the determinism code, and every scene tick path, including interface hit-testing that runs on ticks. `Math.Sin`, `Atan2`, `Pow` and `Exp` go to the platform libm and differ between Windows, Linux and macOS. Even where basic operations would agree, "no floating types in simulation" can be checked by a test and stated to Mod authors, while "basic operations only" cannot.
- **`IntMath` is the simulation's math:** fixed point with `One = 1 << 16`, an integer sine and cosine table over `Turns.Whole` (4096 units per turn), an integer square root and floor division.
- **Presentation may keep floats.** Rendering, raster drawing, interface drawing, audio, feel and particles compute nothing that feeds state.
- **Iteration order** depends only on the history of creates and destroys. `Arch` stays pinned in `Directory.Packages.props`, and an Arch upgrade is treated as a State Hash change.
- **Parallel work** runs in a fixed order, and its result does not depend on the number of workers.
- **Runtime.** Builds ship self-contained on one .NET runtime; release builds do not roll forward to other runtimes.
- **Settings never feed the simulation.**

## Considered Options

- **Determinism on one machine only:** rejected. Replays and State Hashes shared between machines, and CI on a second operating system, would disagree.
- **Floats limited to correctly rounded basic operations:** rejected. The result is very likely reproducible, but the rule cannot be enforced by a test.

## Consequences

- Architecture tests ban platform math in Core and floating types in simulation folders. The banned-API analyzer bans the wall clock, `System.Random`, unordered scheduling and per-process hash codes (`BannedSymbols.txt`).
- A test hashes the full world state after N ticks for a fixed seed and inputs, and fails on any change that has not been approved (the Golden State Hash). Tests assert equal State Hashes for 1, 2 and 4 workers, and for runs that differ only in Settings.
- CI runs the Golden State Hash and Replay tests on a Linux runner as well as Windows, and both must match the same goldens. It is the cheapest cross-machine check there is.
- Wand evaluation, including Shuffle and Spread, is simulation code under these rules ([ADR 0009](0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md)).
- A simulation that computes the same ticks on every machine keeps the door open to lockstep multiplayer, where every machine steps the same ticks from the same inputs. Nothing here commits to multiplayer.
