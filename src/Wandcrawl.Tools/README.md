# Wandcrawl.Tools

Command-line tools for agents and CI: headless renders, replays, the art and sound bake, the Contact Sheet, the performance bench and the glossary lint.

## Allowed dependencies

- `Wandcrawl.Core` and `Wandcrawl.Art`.
- Never MonoGame or `Wandcrawl.Game`. Enforced by `tests/Wandcrawl.Tests/Architecture`.

Adding a dependency is an architecture change (ADR 0004).

## Commands

Run from the repo root.

```sh
dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/room.png
dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/room-x3.png --scale 3 --dump -
dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/menu.png --menu settings
dotnet run --project src/Wandcrawl.Tools -- replay --log artifacts/replays/latest.log --tick 300 --out artifacts/render/replay.png --dump -
dotnet run --project src/Wandcrawl.Tools -- bake
dotnet run --project src/Wandcrawl.Tools -- bake --out artifacts/bake --seed 1 --sheet
dotnet run --project src/Wandcrawl.Tools -- sheet --out artifacts/bake/contact-sheet.png
dotnet run --project src/Wandcrawl.Tools -- vocab-check
dotnet run -c Release --project src/Wandcrawl.Tools -- bench
dotnet run -c Release --project src/Wandcrawl.Tools -- bench --seed 1 --warmup 120 --ticks 600 --workers 4 --out artifacts/bench/stress.png
dotnet run -c Release --project src/Wandcrawl.Tools -- bench --scene room
dotnet run -c Release --project src/Wandcrawl.Tools -- bench --scene stress-heavy --lighting off
dotnet run -c Release --project src/Wandcrawl.Tools -- bench --scene floor --ticks 5000
dotnet run --project src/Wandcrawl.Tools -- floor --seed 1 --out artifacts/render/floor.png
dotnet run -c Release --project src/Wandcrawl.Tools -- floor --seed 1 --room 4 --every 120 --out artifacts/render/walk.png
dotnet run -c Release --project src/Wandcrawl.Tools -- floor --seed 1 --room 4 --mode fight --every 30 --out artifacts/render/fight.png
dotnet run -c Release --project src/Wandcrawl.Tools -- floor --seed 1 --room 11 --mode fight --out artifacts/render/boss.png --log artifacts/replays/boss.log
```

Bad arguments print the usage and the known scenes, and exit with code 2.

### render

`render --scene <name> --seed <n> --ticks <n> --out <png> [--scale <k>] [--dump <txt|->] [--menu <page>]` runs a scene headless for `--ticks` ticks and writes the 480x270 world framebuffer as a PNG, enlarged by `--scale` (nearest neighbor, default 1). `--dump <file>` writes a text State Dump (scene, seed, tick, State Hash, then scene state); `--dump -` prints it. `--menu <page>` draws a page of the Pause Menu at the default Settings over the frame: `pause` (the main page), `settings`, `controls` or `restart` (the confirmation). Unknown scenes and pages list the known ones.

Scenes for checking by eye, and their Golden Snapshots (all at seed 1):

| Scene | What it shows | Goldens |
|---|---|---|
| `test-pattern` | Seeded markers bouncing over a grid. | State Hash at t600, render at t120 |
| `materials` | A pen per Material and a bench per Reaction, kept stocked so all of them show at any tick, and a strip of every Sprite. | State Hash and render at t600 |
| `room` | The Wizard in the hand-built test Room: braziers, statues, water, burning oil, sand, ice, moss and rubble, lit. | State Hash at t600, render at t120; a walk round the Room (`room-walk`): State Hash at t600, render at t150; the Pause Menu main page and its Settings over the Room at t120 (`menu-main-...`, `menu-settings-...`) |
| `crypt` | The example Structure Script, the Flooded Crypt, at night, from the middle of its first Vault. | State Hash at t600, render at t120 |
| `effects` | Every VFX side by side in pens: each Projectile Spell cast, flying and hitting, each Modifier on the first, each Enemy Kind's death, a Shot flying to its splash, a Lob arcing to its landing ring, a body catching fire and one put out, playing again every 60 ticks. | Render at t132 |
| `floor` | The game: the Wizard in the start Room of a generated Floor, with its Hearts, the Wand's corner and the minimap. `render` confirms the Spell Choice the run opens on (taking Spark Bolt) on the first tick; replay an Input Log to see the choice. | State Hash at t600, render at t120 |

Tick Input pans the view in `materials` and `crypt` and walks the Wizard in `room` and `floor`.

### replay

`replay --log <input log> --out <png> [--tick <n>] [--scale <k>] [--dump <txt|->]` reads an Input Log, re-simulates it from its scene and seed for `--tick` ticks (default: the whole log) and writes the world framebuffer and optional State Dump like `render`. The game writes `artifacts/replays/latest.log` on exit. Logs are plain text and run-length encoded, so scripted input can be written by hand:

```text
input-log 2
scene room
seed 1
# ticks moveX moveY pointerX pointerY actions aim
120 127 0 240 135 - 0
60 0 127 240 135 - 0
1 0 0 240 135 press+held 0
30 0 0 240 135 held 0
1 0 0 240 135 release 0
1 0 0 240 135 confirm 0
90 0 0 330 120 cast 1024
```

Each line is a count of ticks followed by one Tick Input. `moveX`/`moveY` are in [-127, 127] (positive is right and down), the pointer is in world framebuffer cells, actions are `-` or any of `press`, `release`, `held`, `confirm`, `cast`, `edit`, `dodge`, `map` joined by `+`, and `aim` is the Aim in [0, 4095], 1/4096 of a turn from straight up, clockwise (1024 is east). `cast` is held, not an edge: the Wand casts on every tick it is ready. `edit` is an edge that opens or closes the Wand editing screen; `dodge` is an edge that starts a Blink; `map` is an edge that opens or closes the Travel Map. `render` and `replay` draw the Reticle 56 Cells along the Aim; the pointer columns matter to the interface, such as the Pause Menu, and the view leans toward the pointer, so `240 135` keeps it centered. Version 1 logs (`input-log 1`, no aim column) still read, aiming straight up. Pause never reaches a tick, so it has no action name. A bad log, an unknown scene or a `--tick` past its end exits with code 2.

`render` and `replay` draw Sprites from the atlas built in memory from the Art Scripts (the same pixels `bake` writes), so they never depend on a stale bake.

### bake and sheet

`bake [--out <folder>] [--seed <n>] [--sheet]` runs every Art Script and Sound Script and writes `atlas.png`, its manifest `atlas.txt` and every sound, one WAV per variation (`sfx/{cue}-{variation}.wav` mono, `music/{stem}-{variation}.wav` stereo loops), under `--out` (default `artifacts/bake`, where the game looks). `--seed` changes the seeded variation (default 1, the game's art); `--sheet` also writes `contact-sheet.png`. The same seed always writes the same bytes.

`sheet [--out <png>] [--seed <n>]` writes the Contact Sheet: every Sprite at 4x with its name, and at 1x over a dark and a meadow swatch.

### bench

`bench [--seed <n>] [--warmup <n>] [--ticks <n>] [--workers <n>] [--out <png>] [--scene stress|stress-heavy|room|floor] [--lighting high|low|off]` times a scene against the performance budget (ADR 0007). Always run it in Release; a Debug build says so in the report.

- `stress` (default): `StressScene` from Core, the test Room with water, sand, oil and fire scattered over it every tick, so the Material Layer keeps simulating everywhere, 12 explosions flaring and fading and 150 lights drifting round the Wizard, who walks a square by itself.
- `stress-heavy`: the same with 40 explosions and 400 lights, the lighting's worst case. It is past the budget by design, so its timings are information only.
- `room`: the `room` scene as the shell plays it, the Wizard walking a square and casting its starting Wand all the while as the Aim sweeps round, frames drawn as the shell presents them.
- `floor`: the `floor` scene as the shell plays it, the Wizard fighting its way by a `FloorPilot` from the start Room to the exit stairs, Floor after Floor (a run won before the ticks run out times the Victory screen), so chunk generation as the Active Chunks move, Door slabs, Light Field bakes of new Rooms, the fights (enemies, Projectiles, Shots, fire) and the change of Floor are all timed. It also reports the most enemies, Projectiles and Shots at once. A run to the first exit takes about 4000 ticks.

After `--warmup` untimed ticks (default 120, when the scattered Materials have spread) it times `--ticks` ticks (default 600), each one tick of simulation, one world render of the new tick, then one of a display frame between ticks (reusing the shaded Cells). It prints the load (lights queued, awake chunks), the mean, p95, p99 and max milliseconds of each, and what one tick costs at 144 Hz: the p95 simulation, one p95 render of the new tick and 1.4 p95 renders between ticks (2.4 frames per tick), and a slow tick, the same with the p99 simulation, which catches a stall that recurs in 1% of ticks or more. It exits 0 within budget and 1 over it: either tick above 16.67 ms, or the p95 render of a new tick above 2.5 ms. `--workers` sets the chunk worker threads, which also draw the world in bands (default `MaterialLayerOptions.PlayWorkers`, 4, as the game plays); `--out` writes the last frame; `--lighting` sets the lighting quality, so the lighting's share of a render is the difference against `off`. CI runs it as information only, since runner speed varies. The enemy load is the Encounter cap of 8, which `--scene floor` fights through. The 2.5 ms check is not met with the lighting on; proposed ADR 0010 holds the measurements and would replace it with the p95 simulation plus the p95 render of a new tick within 5.5 ms.

`StressScene` is not registered in `Content.Scenes`: it is too heavy for the per-scene determinism theories, and `StressSceneTests` checks it instead.

### floor

`floor --seed <n> --out <png> [--depth <n>] [--room <i> [--every <ticks>] [--mode walk|fight] [--deck <places>] [--edit <slot>] [--log <file>]] [--scale <k>]` looks at a Floor. Without `--room` it writes the overview of Floor `--depth` (default 1, any Floor with Room kinds) of the seed's run: one pixel per Cell as generated, props as dots and Breakables as faint ones, each Room labeled with its index and kind, the start and the exit marked. With `--room i` it plays the `floor` scene, walks the Wizard by the Doors from the start Room to Room i of Floor `--depth` (a `FloorPilot` first fights down to that Floor, or the scene starts on it when a run never reaches it, as Floor 5 while Floor 4 has no Room kinds; on down the stairs, through the Floor Cleared screen onto the next Floor, when i is the exit, or to the Victory screen on the last Floor) and writes the lit frame half a second after it gets there (a second into the next Floor, for the exit), drawn each tick meanwhile as the game draws it; `--every n` also writes a frame every n ticks of the walk and of that half second (the Descent and the Arrival, for the exit), named `<out>-<tick>.png`. The walk (`--mode walk`, the default) does not fight, so the first guarded Room it enters locks it in until its enemies slay it, and the frame written is the Game Over screen; `--mode fight` fights through with a `FloorPilot`. `--deck p1,p2,...` gives the Wand those places in Wand order in place of the starting Deck, each a Projectile's key (such as `spark-bolt`, or `-` for none), then `*` and how many Sockets its place grew by (at most 2) when any, with its Modifiers after `+` and a Trigger's Payload after `/`, such as `spark-bolt*1+damage-plus+fire-trail+trigger/bouncing-burst` (quote a place with `*` in bash); `--edit s` presses the edit input on arrival and rests the pointer on slot s (the places from 0, then each place's Sockets, Sockets + 2 slots a place whether grown or not, then their Payload Sockets; past the last is the drop well; a Socket a place has not grown by shows nothing, so the highlight stays on place 0), so the frame shows the Wand Editing Screen with that slot's tooltip, or its refusal in a guarded Room. Every Room but the start and exit is guarded until cleared (on Floors 1 to 3 the exit too, by its Boss), so use `--edit` with the start Room, or with `--mode fight` for another Room. `--log <file>` writes the Input Log of the whole run, to render any tick of it with `replay --tick`, such as the Boss fight in the exit Room of Floor 1 (Room 11 on seed 1); it cannot be used with `--deck`, since a log replays the Spell Choice a run opens on (the run's first tick confirms, taking Spark Bolt). `render --scene floor --dump -` lists each Room's index, kind, Encounter, Calamity and Doors, and each Breakable standing.

### vocab-check

`vocab-check [--root <repo>]` warns on code identifiers in `src/` and `tests/` that use a term CONTEXT.md lists under _Avoid_ (the `**Term**:` line names the term; the comma-separated `_Avoid_:` list is matched whole-word, plural allowed, with parentheticals ignored). It always exits 0 (ADR 0004). Suppress a false positive in `tools/vocab-check/allowlist.txt` with a reason; prefer renaming.

## Entry points

- `Program.cs`: command dispatch and usage text.
- `RenderCommand`: argument parsing, the render and the State Dump.
- `ReplayCommand`: Input Log loading, replay and render.
- `BakeCommand` and `SheetCommand`: argument parsing; the work is `ArtBake` in Art.
- `FloorCommand`: the Floor overview and the walk to a Room.
- `BenchCommand`: the timing loops; `Timing` and `BenchReport` hold the numbers and the budget verdict.
- `VocabCheck`: glossary parsing, identifier scanning, allow-list.
- `CliArgs`: `--name value` parsing shared by commands; `UsageException` for bad arguments.

## Conventions

- Output goes under `artifacts/` (gitignored) unless a command is explicitly updating committed files.
- Commands are thin: logic that tests or the game also need belongs in Core or Art.
- Wall-clock timing is allowed here (for `bench`), never in Core.
- New commands get a usage line in `Program.cs`, a section here, and the exact command in AGENTS.md.
