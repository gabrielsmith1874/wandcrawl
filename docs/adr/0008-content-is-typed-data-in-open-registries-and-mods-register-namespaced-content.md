# Content is typed C# data in open Registries, and Mods register namespaced content

Status: accepted

Touches [ADR 0001](0001-all-art-and-sound-authored-as-code.md) (art as code), [ADR 0002](0002-strict-determinism.md) (determinism) and [ADR 0004](0004-architecture-is-enforced-and-changed-only-by-accepted-adr.md) (enforced architecture). Adds no package.

## Decision

Content (Spells, enemy kinds, Materials and their Reactions, Room kinds, Sound Cues, Sprites) is typed C# data, registered into open Registries. A **Mod** is a folder with a manifest, optional .NET assemblies (code) and optional assets. Code Mods get the same power as the base game: they register content, systems, scenes, interface panels, Art Scripts and Sound Scripts through the same API the base game uses. **The base game is itself the Mod `wandcrawl`**, registered through that API first, so the API is never weaker than what the base game needs.

### Mod shape

```
mods/<mod-id>/
  mod.json
  bin/*.dll          (optional: code)
  assets/**          (optional: PNG, WAV, OGG, text)
```

```json
{
  "id": "frostworks",
  "name": "Frostworks",
  "version": "1.4.0",
  "wandcrawl": ">=1.0 <2.0",
  "side": "both",
  "dependencies": { "spelllib": ">=2.1" },
  "loadAfter": ["morerooms"],
  "assemblies": ["bin/Frostworks.dll"]
}
```

- `id`: lowercase `[a-z0-9-]`, unique, never `wandcrawl`. It is the namespace of everything the Mod registers.
- `version` and every range are SemVer. `wandcrawl` is the range of the game's **Mod API** version.
- `side`: `both` (changes the simulation) or `client` (presentation only: art, sound, interface skins, post). A `client` Mod that registers anything the simulation reads is refused at load.

### Loading

The loader is its own project, `src/Wandcrawl.Mods`, referencing Core and Art and no package; Game and Tools reference it, so the game, `render`, `replay` and `bench` load Mods the same way (`--mods <dir>`). It is added by the change that first loads a Mod from disk; until then the base game registers alone, through the same API.

1. Read every manifest from `mods/`. Refuse a Mod whose `wandcrawl` range excludes this build, whose dependency is missing or out of range, or that is in a dependency cycle, and say why. A "load anyway" switch overrides the version check and is recorded in the Mod Set.
2. **Load Order** is a total order: a topological sort over `dependencies` and `loadAfter` / `loadBefore`, ties broken by `id` in ordinal order, with `wandcrawl` always first. It never depends on file system order.
3. Each code Mod's assemblies load into their own non-collectible `AssemblyLoadContext`. `Wandcrawl.Core`, `Wandcrawl.Art`, `Arch` and the BCL resolve from the default context so types are shared; anything else a Mod ships stays in its context. Mods are not unloaded; changing the Mod Set restarts the game.
4. Each Mod's public types implementing `IMod` are created in metadata order, and `IMod.Register(ModBuilder)` is called in Load Order.
5. The **Mod Set** hash is SHA-256 (BCL) over the ordered ids, versions and file contents of the `side: both` Mods. It names the set in the Input Log; a Replay with a different set is refused.
6. The Registries are then frozen. Nothing registers after the first scene is created.

### Namespaced Ids and open Registries

Every kind of content gets a **Registry**. An entry has a **Namespaced Id** (`wandcrawl:spark-bolt`, `frostworks:rime-lance`) and a definition record. There are no closed enums or `switch` statements over content kinds.

- **Runtime handles** are small typed structs (`SpellId`, `EnemyKindId`, `MaterialId`, `SoundCueId`, ...) holding a dense index into their Registry: the entry's position in (Load Order, registration order).
- **Indices are never persisted.** The Input Log, saves and every file use Namespaced Ids.
- **Behavior lives on the definition**, not in a switch. A Spell carries its draw behavior and its effect; a Material its Footing, rules and Reactions (Reactions have their own Registry, keyed by the pair of Materials); a Sound Cue its Sound Script, loudness and Voice rules; a Sprite its Art Script. Adding a Spell is a registration, never an edit to a switch in Wand evaluation.
- **Overrides:** a Mod may `Replace` an entry registered by an earlier Mod (by id; the last in Load Order wins, and the loader logs it) and may `Exclude` one from random pools (Spell finds, spawn tables, Room kinds). Entries are never removed, so nothing else's references dangle.
- **Engine concepts stay closed enums:** the Spell kinds of the draw rule (Projectile, Modifier, Multicast, Trigger; [ADR 0009](0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md)), the Tick Input actions. The test: if a designer could want one more, it is a Registry; if a new one would change how the engine works, it is an enum, and a Mod that must change it patches the engine.
- **`Cell` stays 4 bytes.** `MaterialId` is a one-byte handle, so a Mod Set may hold at most 255 Materials (the loader refuses more with a clear message). Widening it later is a change to that struct alone, measured on the bench.
- **Content is an instance, not statics.** The frozen Registries form one `Content` object, which every scene is created with. No static field holds content. Tests and tools build `Content` for the base game alone or with test Mods, side by side in one process.

### The Mod API

- The public types of `Wandcrawl.Core` and `Wandcrawl.Art` are the **Mod API**, with a SemVer version. A public API listing (types and member signatures, produced by reflection) is committed under `docs/api/`, and a test fails when the surface changes without the listing being updated. Adding is a minor version; removing or changing a public member is a major version.
- `internal` stays internal and unsupported. A Mod that must go deeper uses reflection or brings its own patching library in its own load context, at its own risk.
- `ModBuilder` covers every Registry; systems, each placed before or after a named system and ordered deterministically at freeze; event hooks (a hit, a kill, a cast, a Reaction, a Room cleared), run in registration order; components (a live component that is not registered is refused, so a Mod's state cannot escape the State Hash); Rng streams, whose names start with the Mod's id; scenes; interface panels; Art Scripts and Sound Scripts; raw assets; Settings pages.

### Art and sound in Mods

- Mods register Art Scripts and Sound Scripts with the same Art API the base game uses. The shell bakes them at start, after the loader, into a cache keyed by the build id and the Mod's content hash. Base content is baked by `bake`.
- Every Art Script and Sound Script draws from its own Rng stream. Mod scripts' streams and baked file names are prefixed by the Mod id; `wandcrawl` content keeps bare names.
- Mods may also ship raw PNG, WAV and OGG assets. ADR 0001 governs the first-party content of this repo, not Mod authors.

### Determinism rules for Mod code

Mod simulation code follows ADR 0002: integer math only, no wall clock, no `System.Random`, no unordered iteration, no threads other than Core's fixed-order scheduler, no static mutable state read by the simulation, Rng only from its own named streams, state only in registered components. These cannot be forced on code compiled elsewhere, so they are enforced in three layers:

1. **The Mod template** (`dotnet new wandcrawl-mod`) applies the same `BannedSymbols.txt` through the banned-API analyzer, so authors see the rules while writing.
2. **A load-time scan** of each Mod assembly's IL (`System.Reflection.Metadata`, BCL) lists references to banned members and floating-point use in the types it registers as systems, hooks or components. It warns in the Mod list and never blocks.
3. **Replays and State Hashes.** A Replay of a run with the Mod must reproduce its State Hashes; one that does not names the tick where it diverged.

### Security

A code Mod runs arbitrary code with the player's rights. .NET has no sandbox (an `AssemblyLoadContext` isolates versions, not rights), and we do not pretend otherwise. The game warns once, the first time each code Mod (by content hash) is enabled, and the Mod list marks code Mods. Asset-only Mods run no code.

### ADR 0004 and the architecture tests

The architecture tests guard this repository, not Mods. Mods are loaded at run time, never referenced at build time.

- `src/Wandcrawl.Mods` may reference `Wandcrawl.Core` and `Wandcrawl.Art` and no package. Game and Tools may reference it. Core and Art never depend on it, and it never depends on MonoGame or the shell.
- No static field in Core holds content, and every Registry's frozen order is a function of the Mod Set alone (the same set loaded from folders listed in different orders gives equal index tables).
- The public API listing test above.

## Considered Options

- **Data-only Mods (JSON definitions that reference built-in behaviors):** rejected as the model. Every new behavior would need the base game to ship it first. A data tier can still be written later, as a Mod that reads JSON and registers content.
- **An embedded scripting language (Lua, JavaScript):** rejected. A new package, a second language, a boundary every API must be bound across, and floating-point numbers by default, which breaks determinism.
- **Roslyn compiling C# Mod sources at load:** rejected for now. It ships a compiler to do what the author's own `dotnet build` does.
- **A separate, thin Mod API assembly over Core:** rejected. Every piece of content would be declared twice, and the facade would always lag what Core can do.
- **Collectible load contexts (unload and reload Mods in play):** rejected. Arch component types and static caches from a Mod's assembly outlive a scene; a restart on a Mod Set change is simple and safe.
- **Widening `MaterialId` to two bytes now:** rejected for now. It makes every Cell larger in the hottest loops for a limit no Mod Set has reached.
- **Keeping enums and letting Mods append values:** rejected. Numeric values would collide between Mods, and anything persisted by number would change meaning with the Mod Set.
- **Blocking Mods that fail the IL scan:** rejected. It cannot catch every nondeterminism anyway; Replays and State Hashes are the real check.

## Consequences

- Every content kind is a Registry and a definition from the start. The base game registers as `wandcrawl`.
- A test Mod (under `tests/`) adds a Spell, an enemy kind, a Material with a Reaction, a Sound Cue with its Sound Script and a Sprite with its Art Script, and proves each works in a headless scene, replays exactly and hashes the same across two loads.
- CONTEXT.md holds Mod, Registry, Content, Namespaced Id, Load Order, Mod Set and Mod API.
