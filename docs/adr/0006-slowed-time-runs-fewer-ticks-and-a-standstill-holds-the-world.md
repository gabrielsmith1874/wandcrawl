# Slowed time runs fewer ticks per frame, and a Standstill holds the world

Status: accepted

## Decision

**Every tick is a full, identical 1/60 s step.** Slowed time only means the host runs fewer ticks per real 1/60 s. The **Time Scale** is simulation state (a percent), set by systems and covered by the State Hash. `SimulationHost.AdvanceFrame` turns it into ticks with an integer credit counter, so the pacing never reads a clock. An Input Log records one Tick Input per tick, not per frame, so a Replay does not need to know the Time Scale at all. Time Scales above 100% (fast forward) use the same mechanism.

**A Standstill holds the world still while ticks keep running.** On a Standstill tick the interface and Tick Inputs still run, are recorded in the Input Log and are covered by the State Hash, but the world does not advance: no Wand casts or charges Mana, no Projectile, enemy, Material step, VFX or Sound Cue runs. A Standstill is not a Time Scale of 0: at 0 no tick would run, so nothing could end it or be done during it. Its length is set and counted in ticks.

Uses:

- **Hitstop:** a Standstill of a few ticks on a heavy hit, so the blow lands.
- **Slow motion:** a Time Scale below 100% for a few ticks, for moments such as a Room cleared.
- The **Pause Menu** lies outside the simulation. While it is open the host runs no ticks at all, so it never reaches the Input Log, the State Hash or a Replay.

Which moments get a Hitstop, slow motion or a Standstill, and for how long, is a feel decision made with the content, not by this ADR.

## Considered Options

- **Scaled time per tick** (fixed 60 Hz ticks, each advancing the world by a fraction): rejected. Every system would have to multiply by the scale, integer math would need fractional steps, and "all simulation time is counted in ticks" would stop being true.
- **Gating world systems while interface systems tick every frame:** rejected. It splits time into world ticks and interface ticks that every system must choose between. A Standstill gives the same effect on ordinary ticks.
- **Hitstop as a Time Scale of 0 for N frames:** rejected. Nothing would tick to count it down, and the count would live in host state outside the State Hash.

## Consequences

- While slowed, a Tick Input reaches the simulation up to a few frames after it was sampled. Edges (a press or release of the cast input) sampled on frames that run no tick are carried to the next tick, so none are lost.
- The frame credit counter is presentation state, like wall-clock frame scheduling. It is neither hashed nor replayed.
- Anything that must stop during a Standstill is gated on it, including Sound Cues and the events they are raised from.
