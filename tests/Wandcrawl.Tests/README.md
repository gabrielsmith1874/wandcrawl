# Wandcrawl.Tests

xUnit v3 tests on Microsoft.Testing.Platform: unit, golden snapshot, determinism and architecture tests.

## Allowed dependencies

- Any Wandcrawl project except `Wandcrawl.Game` (kept out so tests stay headless; its rules are checked from its csproj).
- `xunit.v3` and `NetArchTest.Rules`.

## Layout

| Folder | Holds |
|---|---|
| `Architecture/` | `ArchitectureTests`: layering (NetArchTest), allowed references per project, no `RollForward`, the banned-API list wired into Core and Art and keeping its determinism bans, no platform math outside Audio and Rendering, no floating point in the simulation folders it lists (ADR 0002), every Core folder sorted as simulation or presentation, every project has a README, namespaces match folders. `ContentArchitectureTests`: no simulation code reads `Content.Base` and no static field in Core holds content (ADR 0008). `RegisteredContentTests`: every registered Spell's icon and Projectile looks and every Enemy Kind's frames are drawn by Art Scripts, and no Registry is empty. |
| `Core/` | Unit tests for Core types: `Rng`, `StateHasher`, `IntMath`, `SpatialHash`, `FixedOrderScheduler`, `Framebuffer`, `Run` (system order, streams, hashing registered components), `SimulationHost` (ticks, Time Scale, edges carried over, the blend), `TickInput`, `InputLog` (round trip, run-length lines, malformed logs). Scene determinism (`SceneTests`), replay equivalence (`ReplayTests`), goldens (`GoldenTests`), the Settings never reaching the State Hash (`SettingsDeterminismTests`), `PlaySession` (the Pause Menu freezing the scene, Settings saved at once, Restart on the next seed), `RoomSceneTests` (the test Room walled in with its doorway and props, the Wizard walking and never leaving it, the oil burning out, sounds, any worker count) and `StressSceneTests` (the bench's load, deterministic for any worker count). |
| `Core/Floors/` | `FloorPlanTests` (about a dozen Rooms, every one reachable, apart, Passages straight between Doors, a pure function of the seed, quiet start and exit, every Room Kind turning up and an excluded one never, walls closed but for the doorways, lanes and props on open floor), `FloorTests` (Doors closed behind a slab until approached, a guarded Room locking and clearing, slabs put back after regeneration, discovery and the exit stairs, `MaterialLayer.Fill`), `FloorSceneTests` (the start, a `FloorPilot` fighting through to the exit on seeds 1 to 3 and clearing the Floor into the next with Health refilled, the camera kept in the Room and following along a Passage, the minimap, the Hearts and the Wand's corner still, any worker count), `PedestalTests` (Pedestals in different Rooms, never the start or exit, in the clear middle, by the Floor's seed, only Spells in the random pool) and `FloorWandTests` (a Pedestal's Spell taken by walking up, WAND FULL over it and the Spell left lying when the Wand is full, the Wand Editing Screen holding the world while its changes reach the Wand, refused in a guarded Room and a Passage, opening once a Room's enemies are slain, shut on the Game Over screen, a dropped Spell lying at the Wizard's feet and taken back after stepping away). |
| `Core/Enemies/` | `EnemyTests` (Grace, a chaser's touch and Knockback, Projectile hits and an enemy still spawning, Burning set by fire and put out by water, a burning enemy lighting oil, slain enemies leaving the world, the runner's and the spitter's Telegraphs, Shots dissolved by steam, stopped by walls and passing the Wizard in Grace, every Enemy Kind's Sprite) and `EncounterTests` (safe start and exit Rooms, spawns behind a Telegraph at open Cells away from the Wizard once the Doors lock, a Room cleared for good with Health given back, Game Over holding the world until a fresh press, the session's next run on a new seed, a fight the same on any worker count). |
| `Core/Materials/` | Each Material rule on small hand-made layers (`Layers`): liquids flowing downhill and across chunk edges, fire, sparks, steam, ice; Reactions and their cap; Deposits; Persistence Tiers; worker-count determinism; the catalog's invariants (`MaterialCatalogTests`). |
| `Core/Wands/` | `DrawRuleTests` (the three worked examples of vision.md cast by cast, then each step and decided case of the draw rule), `ShuffleAndSpreadTests`, `WandEditingTests` (a Spell found into the first free place, swaps, drops, the Deck filled again with Mana and the wait kept), `LooseSpellTests` (taken in reach into free Capacity, a full Wand leaving it, a dropped one taken back only after stepping away), `BaseSpellsTests` (the MVP Spells and the starting Wand's round), `ProjectileTests` (flight, walls, bounces, lifetime, Training Dummy hits, Payload release, fire trails, water and oil, on a small `Range`), `WandRoomTests` (casting in the test Room from the held focus along the Aim, hits, sounds, replay, the Wand's corner drawn still). `ExampleSpells` is a test Mod holding the worked examples' Spells with their values exactly. |
| `Core/Movement/` | `BodyTests` (no tunnelling, sliding round boulders and rough walls, standing still head on, `NearestFit`) and `WizardSystemTests` (speed, diagonals, Footing, facing, doorway edges, same inputs same path), with the `Walker` helper. |
| `Core/Generation/` | `StructureTests`: the `VaultGraph` (every Vault joined, walled, a pure function of its Rng), a Structure whole across chunk seams in any order, the land between Structures, the Flooded Crypt's masonry, drowned Vaults and statues, the edge band, props and entrances inside the footprint, generated pools lying still. |
| `Core/Mods/` | Registries and `Content`: namespaced ids and keys, dense indices in registration order, replace and exclude, freezing, the base game registering first, two Contents side by side, and a test Mod adding and replacing a scene that the shell's `PlaySession` plays and replays. |
| `Core/Raster/`, `Core/Rendering/` | The shared primitives, Ramps, `TinyFont`, `Turns`; cell shading (heights, cliffs, shores, raised patches, a renderer kept from tick to tick drawing what a fresh one draws), Sprites and the atlas manifest, the Light Field (walls, low footprints, moonlight, occlusion, bakes kept and redone), lighting (tone curve, flashes, exposure, no allocation per frame), particles, lights, weather and `Motion` between ticks. |
| `Core/Audio/`, `Core/Ui/` | `SoundCuesTests` and `MixerTests` (Voice limits, cooldowns, a cast never building up, priority, ducking, the limiter, panning, Stems fading by mood, the surge only in a thick fight, the Ambience on the sound effects' volume), `FloorSoundTests` (each Spell's impact and a hit on a body, Doors sounding as their slabs move, the fight's Intensity, drips by Room Kind, fire crackling) and `FightMixTests` (a `FloorPilot` fight mixed through the Mixer with every baked sound: under the ceiling without the limiter, the cast sparse, every cue a few a second on average and within its cooldown in any one second, the music rising); `PauseMenuTests`, `WandEditorTests` (opening, refusals, keys and the pointer picking up, swapping and dropping Spells, the pad's A acting on the highlight, the state hashed), `SettingsFileTests` (round trips, defaults, clamping, unreadable files moved aside), `UiArtTests`, `UiTests`. |
| `Art/` | `ArtBakeTests`: same seed, same bytes; the manifest holds exactly `SpriteNames.All`; Sprites visible, hard-edged, non-overlapping and within the palette; hit flashes keep their silhouette; Wizard frames share a size; interface frames tile; a bake loads back and a stale one is refused; the Contact Sheet. `SynthTests` and `MusicTests`: every Sound Cue and Stem at its loudness without clipping, DC or clicks, the loudness rising from footsteps through the cast, every Spell's impact, a hit and a slaying to the biggest moments with the interface under them, the Ambience under the music, no Stem bent by the soft clip, band-limited waves, filters, reverb, deterministic samples, valid WAVs, seamless loops. |
| `Harness/` | `SnapshotAssert`, `DeterminismAssert`, `Approval` (`WANDCRAWL_APPROVE`), `RepoPaths`, `ScriptedInput` (movement, a confirm, a pointer drag and casting as the Aim sweeps round), `CueLog`, `TestArt` (the Art Scripts' atlas, built once, which the Golden Snapshots draw with), and tests of the harness itself. |
| `Tools/` | CLI parsing, render and replay output, the bake command, the bench's statistics and budget verdict, the vocabulary check, and the Claude config (`ClaudeConfigTests`: every agent and skill is named after its file and listed in AGENTS.md, hook scripts exist, the edit guard blocks generated output; the guard cases skip without Git Bash on Windows or `/bin/bash` elsewhere). |

## Golden files

Goldens live in `tests/Snapshots/Golden` and are committed:

- `{scene}-seed{n}-t{ticks}.png`: world framebuffer, compared bit-exact.
- `{scene}-seed{n}-t{ticks}.hash`: approved State Hash after N ticks.

`GoldenTests` holds: State Hashes of `test-pattern`, `materials`, `room`, `crypt` and `floor` at t600 and of a walk round the Room (`room-walk-seed1-t600`); renders of `test-pattern` t120, `materials` t600, `room` t120, `crypt` t120, `floor` t120 and the walk (`room-walk-seed1-t150`); and the Pause Menu main page and Settings over `room` at t120 (`menu-main-room-seed1-t120`, `menu-settings-room-seed1-t120`).

On a snapshot mismatch the test writes `{name}.received.png` and `{name}.diff.png` (differing pixels in magenta) to `artifacts/snapshots/` and fails. Inspect both before approving.

To approve an intended change, rerun with the approval variable and commit the updated goldens with the reason:

```sh
WANDCRAWL_APPROVE=1 dotnet test        # bash
$env:WANDCRAWL_APPROVE=1; dotnet test  # PowerShell, then Remove-Item Env:WANDCRAWL_APPROVE
```

## Conventions

- Test behavior and invariants, not implementation details. Never weaken a test to make it pass.
- Names read as sentences: `Method_or_subject_behavior`.
- Every scene in `Content.Base.Scenes` is run twice per seed by `SceneTests` (no input) and `ReplayTests` (with `ScriptedInput`), which fail at the first tick whose State Hash differs. `ReplayTests` also records a live run, round-trips its Input Log through text and checks the Replay matches hash and pixels.
- Tests run sequentially (`AssemblyInfo.cs`): Arch keeps process-wide static registries that parallel tests could corrupt.
- Add a golden for a scene when its look or behavior should be locked.
- Changing an allow-list in `ArchitectureTests` is an architecture change and needs an accepted ADR.
- Namespaces match folders.
