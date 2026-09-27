---
name: new-structure
description: Add a kind of Structure to Wandcrawl the standard way, with its Structure Script, its prop Sprites and view, a scene that shows it, tests and a snapshot. Use when asked to add, create or design a new Structure or a hand-built or generated place built from Cells.
---

# New Structure

A Structure is a Structure Script (Core README, Structures): a `StructureScript` subclass whose constructor lays the Structure out once from its `StructureSite` seed, and whose `CellAt(x, y, land)` answers Cell by Cell as a pure function of that layout and the land, never outside the footprint, so a Structure spanning many chunks comes out whole whichever chunk is generated first. A `StructureLayout` stamps Structures over generated land as a scene's `IChunkSource`. Walls and the Ground inside them are Cells of Materials (masonry, flagstone, rubble, moss), never Sprites; only props are Sprites. There is no Structure catalog or Registry yet; a scene lists its Structures in its `StructureLayout`.

The examples: `FloodedCryptScript` (generated from its seed with a `VaultGraph`) and `TestRoomScript` (hand-built, the same at every seed). A new Room kind of a Floor is usually a `RoomMap` added to `RoomMaps.cs` (`src/Wandcrawl.Core/Floors/`; glyph legend in `RoomMap`), which `MappedRoomScript` builds with its lanes and middle dry and passable; one that cannot be drawn is a `RoomScript` that fills the Inside itself, such as `BroodNestScript`. Either is registered as a `RoomKind` in `Content.RoomKinds`; the Floor places it, so it needs no scene of its own.

## 1. Decide

- Name (glossary: a Structure, never a POI, building or prefab), what it offers or challenges, its footprint, Materials and hazards, and its props. Read both example scripts in `src/Wandcrawl.Core/Generation/`.
- Scale: doorways and corridors wide enough for the Wizard and a fight, sized from `Wizard.Width` (the crypt's corridors are three times it), and no impassable Cells narrowing a way through.
- A new domain term goes into CONTEXT.md in the same change.

## 2. Script (Core)

1. Write `src/Wandcrawl.Core/Generation/<Name>Script.cs`, a `public sealed class <Name>Script : StructureScript`. In the constructor: an Rng from `RngFor(site, "<name>")`, a `VaultGraph` for Vaults and corridors if it has any, per-Vault choices, `Props` and `Entrances` (open Cells, in a fixed order). In `CellAt`: `Blend` the edge band back to the land, then walls (`WallTop`), Ground at the Structure's Height (`Base`) and hollows (`Sunk`); decay from `Field` and `Roll` only. No state after construction.
2. A liquid laid by the script must sit lower than every bare Cell beside it, or it runs off; `Generated_pools_and_puddles_lie_still` shows the check.
3. A new Material it needs is the new-material skill first.

## 3. Art (props)

1. Name each new prop Sprite in `SpriteNames` (a `const string` plus its entry in `BuildAll`, beside `Statue`) and add a `PropKind` if it is a new kind of prop.
2. Draw it in `src/Wandcrawl.Art/Scripts/PropScripts.cs` like the statue or brazier: `Palette` Ramps, light from the top left, a dark outline.
3. Draw a new `PropKind` in `StructureView.Queue` (`src/Wandcrawl.Core/Scenes/StructureView.cs`), with its light and footprint if it glows or casts a shadow.

## 4. Test

- In `tests/Wandcrawl.Tests/Core/Generation/StructureTests.cs`, add a test like `A_flooded_crypt_is_walled_in_masonry_and_its_drowned_rooms_hold_deep_water`: count the Materials of the footprint and assert what makes it that Structure. Add the kind to the seam test (`A_structure_comes_out_whole_across_every_chunk_it_spans_in_any_order`) and the prop test (`Every_prop_and_entrance_lies_inside_its_footprint_off_the_walls`).
- `ArtBakeTests` covers the new Sprites.

## 5. Scene and snapshot

1. Show it in a scene: a scene like `CryptScene` registered in `SceneFactory.Register` (then `SceneTests` and `ReplayTests` cover it automatically), or placed in an existing scene's `StructureLayout`.
2. `dotnet build`, bake with `--sheet` and check the props (bake skill), render the scene at 1x and 3x (render skill) and look, against the art direction in `docs/design/vision.md`.
3. Add a golden in `GoldenTests` if its look should be locked. `dotnet test`; goldens of scenes it appears in change by design. Inspect `artifacts/snapshots/*.diff.png`, approve with `WANDCRAWL_APPROVE=1 dotnet test` and commit the goldens with the reason.

## 6. Commit

`feat: add the <Name> Structure`, with goldens and CONTEXT.md in the same commit.
