# AGENTS.md

Wandcrawl is a room-based pixel-art dungeon crawler: the Wizard fights through Rooms with a Wand that follows Noita's draw rule, its Modifiers socketed under their Projectile as Path of Exile's supports, aimed by hand, in a world of simulated Materials that burn, flood and boil. All art and sound are authored as code. Design brief: [docs/design/vision.md](docs/design/vision.md).

## Invariants (non-negotiable)

Each is (or will be) enforced by a blocking CI check. Breaking one needs an accepted ADR first.

- **All art and SFX are code** ([ADR 0001](docs/adr/0001-all-art-and-sound-authored-as-code.md)). Change the Art Script or Sound Script, never a baked file. Baked output is gitignored and never committed. Licensed music is the only exemption.
- **Strict determinism** ([ADR 0002](docs/adr/0002-strict-determinism.md)). Fixed 60 Hz tick. One seeded Rng stream per system. In simulation code: no wall clock, no `System.Random`, no dependence on unordered iteration (`Dictionary`/`HashSet` order) or thread scheduling, and no floating point (`float`, `double`, `decimal`, `MathF`, `System.Numerics`, `RngFloats`, the double `Turns`; use `IntMath`), so every machine computes the same ticks. Parallel work runs in a fixed order.
- **CPU-composited world** ([ADR 0003](docs/adr/0003-cpu-composited-world-gpu-post-only.md)). Core draws the whole 480x270 world buffer. The GPU only upscales and applies optional post. Nothing gameplay-relevant lives in post.
- **Core never references MonoGame.** `Wandcrawl.Core` stays headless.
- **Architecture changes go through an ADR** ([ADR 0004](docs/adr/0004-architecture-is-enforced-and-changed-only-by-accepted-adr.md)). New dependency, layering change, or relaxing a banned API: add `docs/adr/NNNN-title.md` with `Status: proposed` and stop. Do not work around the rule.
- **Content is typed C# data in open Registries** ([ADR 0008](docs/adr/0008-content-is-typed-data-in-open-registries-and-mods-register-namespaced-content.md)). The base game registers as the Mod `wandcrawl` into the Registries of a `Content`, which every scene is made with; behavior lives on the definition, never in a switch over content kinds, and no static field holds content. Registries hold Scenes, Spells, Room kinds, Enemy Kinds and Calamities (`Content.Scenes`, `Content.Spells`, `Content.RoomKinds`, `Content.Enemies`, `Content.Calamities`) so far. Materials, their Reactions and Footings still live in static catalogs in Core (`MaterialCatalog`, `FootingCatalog`), Sound Cues in the closed enum `SoundCue`, Sprite names in `SpriteNames` and the kinds of Breakable in `RoomScript.ScatterBreakables`, until they move into Registries. Structure Scripts are code.

## Start here for the MVP

The repo holds the engine, the Hub (`hub`, the Wizard's throne hall where the Hero beat it; `prologue` is the Hub opening with the Prologue, the scene the game starts in; the Wizard hops down its Trapdoor into a run, and a run over returns to the Hub) and the playable `floor` scene: the Wizard crossing a generated Floor of Rooms joined by Passages and Doors, down the exit stairs to the next Floor, with a minimap (`Wandcrawl.Core.Floors`). A run opens on the Spell Choice, where the player picks the one Starting Spell (Fireball, Spark Bolt or Lightning) the Wizard's starting Wand begins with. The Wizard casts its Wand there, takes Spells from the Floor's Pedestals and edits its Wand on the Wand Editing Screen, and fights through every Room but the start and exit Rooms and the Shop: entering one locks its Doors and spawns its enemies, and it opens when the last is slain (`Wandcrawl.Core.Enemies`). Slain enemies, and now and then a broken Breakable, drop Gold as Coins, kept for the run, spent in the Shop of each Floor on two Spells and a Heart. On Floors 1 to 6 the exit Room is the Boss Room: the Brood Mother fights there on Floor 1, the Cinder Colossus on Floor 2, the Rime Lich on Floor 3, the Hollow Pharaoh on Floor 4, the Tempest Engine on Floor 5, the Carrion Bloom on Floor 6, and the stairs lead down only once it has fallen. Floor 2 is the Ember Depths, Floor 3 the Rime Hollows, Floor 4 the Sunken Tombs, Floor 5 the Storm Foundry and Floor 6 the Blight Gardens, each with Room Maps and Enemy Kinds of its own (each Room kind and Enemy Kind names its `Floor`); a run goes down through every Floor that has Room kinds (`Content.LastFloor`), so the foot of Floor 6's stairs wins it and the Victory screen starts the next. The Wizard has five Hearts of Health; when they run out the Game Over screen starts the next run. The hand-built test Room (`room`) stays for goldens and the bench; there the Wizard casts at Training Dummies.

- The MVP is built on the branch `feat/mvp`: every item of the MVP scope in [vision.md](docs/design/vision.md) (MVP scope, Wands, Rooms and Floors). What is left is the owner's QA, balance (the owner's; keep the game winnable, do not tune for long) and the performance budget, which [ADR 0010](docs/adr/0010-the-render-budget-holds-a-new-ticks-frame-within-a-144-hz-frame.md) (accepted) holds to a frame check, with the measurements. The weapon model is [ADR 0009](docs/adr/0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md).
- Wand evaluation lives in the Core folder `Wands` (`Wandcrawl.Core.Wands`), with the Projectiles and the Training Dummies they hit. It is simulation code: integer math only (`IntMath`, angles in `Turns.Whole` units), and each Wand draws Shuffle and Spread from its own seeded Rng stream (`run.Stream(...)`). Spells are a Registry on `Content`; the two Spell kinds (Projectile and Modifier) are a closed enum, and each Modifier sits in a Socket of one Projectile ([ADR 0013](docs/adr/0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md)) and reaches its Payloads ([ADR 0014](docs/adr/0014-a-payload-takes-its-projectiles-modifiers-and-flies-on-through-the-body-it-is-released-on.md)). A Projectile holds one Modifier of each Family, and two of a Modifier combine into its stronger form ([ADR 0015](docs/adr/0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md)); two of a Projectile combine and grow the place put on by a Socket, twice at most ([ADR 0016](docs/adr/0016-two-of-a-projectile-combine-and-grow-its-place-by-a-socket.md)). What a Projectile does where it hits (Chains, Pierces, Forks, Homing, a Blast that may ignite, Area) is data on its `ProjectileStats`. `Wands` is in `SimulationFolders`, so the float ban covers it.
- `TickInput` carries the Aim as an integer angle (1/4096 of a turn, 0 straight up, clockwise), the held cast action and the dodge edge (a Blink, `WizardSystem`); the Input Log is version 2 and still reads version 1. `InputActions` has no free bit left.
- The `floor` scene wires the Wand as `RoomScene` does (`WandSystem`, `ProjectileSystem`, `WandView`, `WandHud`, and `FeelView` for the game feel: lean, shake, recoil, trails, damage numbers, the Reticle's answers), plus the Pedestals of each Floor (`Pedestal.Of`) laid as Loose Spells (`LooseSpellSystem`, `LooseSpellView`), the Breakables its Room Maps scatter by their walls (`RoomScript.Breakables`, broken by `ProjectileSystem`, drawn by `BreakableView`), the Shop's Wares (`Shop.Of`, `ShopSystem` in `Floors`) and the Coins slain enemies and broken Breakables drop (`CoinSystem` in `Enemies`), both drawn by `GoldView`, the Spell Choice a run opens on (`SpellChoice`, `SpellChoiceView` in `Ui`), and the Wand Editing Screen (`WandEditor`, `WandEditorView` in `Ui`), which the `edit` action (Tab, pad Back) opens in a Room without enemies (not `Floor.IsGuarded`) and which holds the world in a Standstill (ADR 0006).
- Combat lives in the Core folder `Enemies` (simulation code, under the float ban): `Health` (the Wizard's and each enemy's, with Grace, the hit flash, Knockback and Burning), the `Content.Enemies` Registry of Enemy Kinds, each fighting by its `EnemyBrain` (chase, dash, keep distance and shoot on Floor 1; weave, lob and burst a ring on Floor 2; skate, circle and lob ice on Floor 3; rise again from their wrappings, swim Buried through sand and fire Walls then vanish on Floor 4; hop, sweep and pull on Floor 5; burst, root and lunge on Floor 6), `EnemySystem`, `ShotSystem`, `HealthSystem` (Materials underfoot: fire sets Burning, water puts it out, moss and grass heal a kind with Regrowth; a husk Splits into puffballs; a Boss heals by its Tethered enemies; a lit brazier's flame sets an enemy Burning; charged water shocks an enemy, never the Wizard) and `EncounterSystem` (rolls each Room's enemies and its rare Calamity from the `Content.Calamities` Registry, guards the Room with `Floor.Guard`, spawns them once its Doors lock, and `Floor.Clear`s it when the last is slain). `FloorPilot` fights through a Floor for the bench, the tools and tests.
- Tests catch drift: `ArchitectureTests` (layering, banned APIs, the float ban over the simulation folders, every Core folder sorted as simulation or presentation), `ContentArchitectureTests` (no static field holds content, simulation never reads `Content.Base`), `RegisteredContentTests` (every registered Spell and Enemy Kind is drawn by Art Scripts), `ArtBakeTests` and `SynthTests` (every Sprite name and Sound Cue has its script) and `ClaudeConfigTests` (the `.claude` config below is real).
- Every new term (Wand, Deck, Room, Enemy Kind and the rest are already in CONTEXT.md) goes into [CONTEXT.md](CONTEXT.md) in the same change. An Encounter holds at most 8 enemies, the count the budget is set for; `bench --scene floor` fights through and reports the most enemies, Projectiles and Shots at once.

## Dev loop

Run from the repo root. Warnings are errors. Tests run on Microsoft.Testing.Platform (set in `global.json`). Build and test in Release, as CI and the hooks do, so nothing is compiled twice. While iterating, run only the tests you touched (`dotnet test -c Release --filter-class <full name>` or `--filter-method "*<name>*"`); the Stop hook runs the whole suite.

```sh
dotnet build -c Release                        # must be green
dotnet test -c Release                         # unit, snapshot, determinism, architecture
dotnet format --verify-no-changes              # format check (CI blocking); `dotnet format` fixes
dotnet run -c Release --project src/Wandcrawl.Game -- --mute   # play (always Release; agents always add --mute)
dotnet run -c Release --project src/Wandcrawl.Game -- --mute --smoke-ticks 300 --screenshot artifacts/render/shell.png   # launch check, exits 0
```

The Claude Code cloud environment has no .NET SDK: paste `tools/cloud-setup.sh` into its Setup script field (it installs `dotnet-sdk-10.0` from the Ubuntu archive, as the .NET download hosts are denied by default).

Golden Snapshots live in `tests/Snapshots/Golden`. On mismatch, `artifacts/snapshots/` gets `{name}.received.png` and `{name}.diff.png`. Approve an intended change with `WANDCRAWL_APPROVE=1 dotnet test` (PowerShell: `$env:WANDCRAWL_APPROVE=1; dotnet test`, then `Remove-Item Env:WANDCRAWL_APPROVE`) and commit the goldens.

Tools CLI (`src/Wandcrawl.Tools`, details in its README):

```sh
dotnet run --project src/Wandcrawl.Tools -- render --scene room --seed 1 --ticks 120 --out artifacts/render/frame.png [--scale 3] [--dump artifacts/render/frame.txt | --dump -] [--menu pause|settings|controls|restart]
dotnet run --project src/Wandcrawl.Tools -- vocab-check   # glossary lint, warning only
dotnet run --project src/Wandcrawl.Tools -- bake [--out artifacts/bake] [--seed 1] [--sheet]   # Art Scripts -> atlas.png + atlas.txt, Sound Scripts -> sfx/*.wav + music/*.wav
dotnet run --project src/Wandcrawl.Tools -- sheet [--out artifacts/bake/contact-sheet.png] [--seed 1]   # Contact Sheet: every Sprite at 4x and 1x
dotnet run --project src/Wandcrawl.Tools -- replay --log artifacts/replays/latest.log --out artifacts/render/replay.png [--tick <n>] [--scale 3] [--dump -]
dotnet run -c Release --project src/Wandcrawl.Tools -- bench [--seed 1] [--warmup 120] [--ticks 600] [--workers 4] [--out artifacts/bench/stress.png] [--scene stress|stress-heavy|room|floor] [--lighting high|low|off]   # budget check, exit 1 when over
dotnet run --project src/Wandcrawl.Tools -- floor --seed 1 --out artifacts/render/floor.png [--depth 1] [--room <i> [--every <ticks>] [--mode walk|fight] [--deck <places>] [--edit <slot>] [--log <file>]] [--scale 3]   # Floor overview, or a walk (or a fight) to Room i of Floor --depth (and the Wand Editing Screen, or its Input Log for replay)
```

Scenes are registered in `Content.Scenes` in Core: `test-pattern`, `materials`, `room`, `crypt`, `floor` (a run), `effects` (every VFX side by side, for review), `hub` (the Hub) and `prologue` (the Hub opening with the Prologue, the scene the game starts in). An unknown `--scene` prints the known ones. The interface (the Pause Menu) is drawn by Core, so `render --menu` shows it headless; the shell's GPU post shows only in a smoke `--screenshot`. For scripted input, write an Input Log by hand (format in the Tools README) and render it with `replay`. The game writes `artifacts/replays/latest.log` on exit.

Art: `render`, `replay` and the Golden Snapshots draw with the atlas built in memory from the Art Scripts, exactly as `bake` writes it. The game loads the baked files from `artifacts/bake/` and falls back to placeholder Sprites, with a message, when they are missing or older than the Art Scripts, so run `bake` after changing art or sound. Review art on the Contact Sheet (`sheet`) and in a render.

Art references: before writing a new Sprite's Art Script, you may have the Codex CLI generate a reference image with `codex exec --skip-git-repo-check "<prompt>"`. It saves to `~/.codex/generated_images/<session>/`; copy it to `artifacts/reference/` yourself. A reference only guides the Art Script: never commit, trace or load it (ADR 0001). A vague prompt returns a painted illustration that is no use, so pin the game's look in every prompt:

- One Sprite alone on a flat background, not a scene, with its facing and its frame (pose, hit flash, fallen).
- Its exact frame size in art pixels (the Wizard is 17x23, the Brood Mother 46x32, the world 480x270), drawn as a grid of solid square pixels, enlarged with no smoothing. No anti-aliasing, blur, gradients or sub-pixel detail.
- Only the colors of `Palette` (`src/Wandcrawl.Art/Scripts/Palette.cs`), given by hex: the Ramps it uses and `Outline` (#0e0a16). Shading steps along those Ramps with ordered dither, never blended into new colors. Hot pink (`Threat`) is for enemy fire only.
- A one-pixel dark outline and light from the top left.

Generators rarely hold the frame size or the palette. Read silhouette, proportions and pose from a reference, never its colors or detail, and prompt again when it breaks the resolution.

Performance budget (Ryzen 5 3600 class, [ADR 0007](docs/adr/0007-rendering-runs-at-display-refresh-within-a-render-budget.md)): the simulation ticks at 60 Hz; rendering runs at display refresh, at most 144 Hz ([ADR 0012](docs/adr/0012-the-display-frame-cap-holds-to-at-most-144-hz.md)), interpolated between the last two ticks. The p95 simulation plus the p95 world render of a new tick at most 5.5 ms, 80% of a 144 Hz frame ([ADR 0010](docs/adr/0010-the-render-budget-holds-a-new-ticks-frame-within-a-144-hz-frame.md)); the p95 simulation plus 2.4 p95 world renders (144 / 60: one of the new tick, 1.4 between ticks, which reuse the shaded Cells) within one tick (16.67 ms). Interpolation and presentation effects (shake, particles, flashes, audio) are never hashed and never feed simulation state. The machine is shared with other builds: compare bench runs back to back, never against old absolutes.

`bench` times `StressScene` in Core (bench only, not a registered scene): the test Room with Materials scattered over it every tick, 12 explosions and 150 drifting lights round the Wizard walking a square. It exits 1 when either check fails. `--scene stress-heavy` (40 explosions, 400 lights) is past the budget by design and information only; `--scene room` times the Room as the shell plays it, against the same checks, and `--scene floor` the Floor, the Wizard fighting from the start Room to the exit stairs, Floor after Floor, with the most enemies, Projectiles and Shots at once reported. Run it in Release; CI runs it as information only.

## Where things go

| Path | Purpose | May reference |
|---|---|---|
| `src/Wandcrawl.Core` | Simulation, Entities (Arch ECS), movement, the Material Layer, Structures, Registries, scenes, the CPU renderer, the Mixer, the Pause Menu and Settings, shared raster primitives (`Wandcrawl.Core.Raster`) | Arch and the BCL only. Never MonoGame. |
| `src/Wandcrawl.Art` | Art Scripts, Sound Scripts and the synthesizer, the bake (atlas, manifest, WAVs, Contact Sheet), PNG encode and decode | Core, Stb image packages |
| `src/Wandcrawl.Game` | MonoGame DesktopGL shell: window, input devices, audio output, GPU upload, post | Core, Art (baked output only), MonoGame |
| `src/Wandcrawl.Tools` | CLI: render, replay, bake, sheet, bench, vocab-check | Core, Art |
| `tests/Wandcrawl.Tests` | xUnit: unit, golden snapshot, determinism hash, architecture tests | Any project except Game |
| `tests/Snapshots/Golden` | Golden Snapshots (committed) | |
| `tools/vocab-check` | Glossary lint allow-list | |
| `docs/adr` | Architecture decisions | |
| `docs/design` | Design docs (the vision brief) | |
| `CONTEXT.md` | Glossary | |
| `artifacts/` | Build and bake output (gitignored) | |
| `.claude/` | Claude config: hooks, review agents, skills (see Claude config) | |

Each project folder has a README: purpose, allowed dependencies, entry points, conventions. Read it before touching the project and keep it accurate.

Committed: Golden Snapshots. Not committed: anything baked.

## Naming

- Use the terms in [CONTEXT.md](CONTEXT.md) exactly, in code, docs and commits. Never use a term listed as _Avoid_.
- A new domain term goes into CONTEXT.md (definition only, no implementation detail) in the same change that introduces it.
- The glossary lint (`vocab-check`) only warns for now (ADR 0004). False positives go in `tools/vocab-check/allowlist.txt` with a reason; prefer renaming.

## Change policy

- Every change is a PR on a conventional branch (`feat/`, `fix/`, `refactor/`, `test/`, `docs/`, `chore/`).
- Commits use conventional messages (`feat:`, `fix:`, `test:`, `docs:`, `chore:`, `refactor:`). Concise, no AI attribution.
- A PR merges only after CI is green and the architecture-reviewer agent has passed it. A human merges.
- Architecture changes need an ADR accepted by the human before the implementing PR merges (ADR 0004).
- Write behavior-focused xUnit tests for logic you add. Never weaken a test to make it pass.
- Smallest complete change. If something is out of scope, leave a clean seam and note it.
- Drift audits are run by hand (audit-drift skill), not on a schedule.

## Verifying visual work

Tests passing is not enough for anything that changes pixels.

1. Render headless with the `render` command (fixed scene, seed, ticks) to a PNG.
2. Look at the PNG yourself. Iterate until it looks right.
3. For art, bake and check the Contact Sheet.
4. Compare against the art direction in [vision.md](docs/design/vision.md) (Art direction): limited palette on dithered Ramps, dark outlines, light from the top left, the Light Field, and the Wizard, enemies and Projectiles readable over busy Materials and in dark Rooms.
5. If a Golden Snapshot changes on purpose, update it in the same PR and say why. On failure the test writes a diff image; inspect it before updating anything.

## Claude config

Project config lives in `.claude/` (hooks in `settings.json`, scripts in `.claude/hooks/`, which need bash and git; on Windows, Git Bash). Personal overrides go in `.claude/settings.local.json`, which is gitignored.

- Hooks: before an edit, writes to baked or build output (`artifacts/`, `bin/`, `obj/`, `TestResults/`, `out/`, `Baked/`) and to Golden Snapshots are blocked. After an edit to a `.cs` or `.csproj` file, its project is built in Release and errors come back at once. The edit guard uses Bash built-ins only, as it runs before every edit and starting a process is slow on Windows. On stop, the full Release build and test run (as CI) must be green or the agent is sent back to fix it; a green tree is remembered, so an unchanged tree is not re-run.
- Agents (`.claude/agents`), review only: `architecture-reviewer` (a diff against AGENTS.md, the ADRs, CONTEXT.md and the READMEs), `art-reviewer` (renders and the Contact Sheet against the art direction in vision.md, crop by crop), `feel-reviewer` (the `room` scene, replays and State Dumps for game feel and clarity), `perf-reviewer` (the bench and the hot paths).
- Skills (`.claude/skills`): `render` (headless render and look), `bake` (atlas, sounds, Contact Sheet), `polish` (render, art and feel review in parallel, fix, re-render), `new-material` (catalog row, test and snapshot, the same way every time), `new-structure` (Structure Script, props, test and snapshot), `audit-drift` (manual drift audit, report and issues list).
