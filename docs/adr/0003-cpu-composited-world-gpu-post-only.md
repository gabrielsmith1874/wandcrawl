# The world is composited on the CPU; the GPU does only post effects

Status: accepted

Each frame, the whole 480x270 world (Cells, Sprites, VFX and lighting) is drawn on the CPU into one pixel buffer inside `Wandcrawl.Core`. Core has no reference to MonoGame. The MonoGame shell uploads that buffer, scales it up by an integer factor and applies optional GPU post effects such as bloom, CRT and color grading. Headless tools and CI therefore produce exactly the pixels the game shows, with no graphics device and no driver differences, so snapshot tests are bit-exact.

## Considered Options

- **Full GPU rendering:** rejected. Headless renders would need a GPU context that CI runners do not have, and pixels vary between drivers, so snapshot tests would need fuzzy tolerances.
- **GPU rendering plus a CPU reference renderer:** rejected. Two renderers would have to be kept in sync.

## Consequences

- Snapshot tests cover the world buffer only. Post effects are never snapshotted, so nothing gameplay-relevant may live in them.
- The Light Field and every moving light are computed on the CPU, inside the render budget of [ADR 0007](0007-rendering-runs-at-display-refresh-within-a-render-budget.md).
