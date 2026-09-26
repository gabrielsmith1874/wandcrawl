---
name: new-material
description: Add a Material to Wandcrawl the standard way, with its MaterialId, MaterialCatalog row with its Ramp and flags, Reaction rules, Footing, a rule test and the materials snapshot. Use when asked to add, create or design a new Material or Reaction.
---

# New Material

Materials and Reactions are rows in `MaterialCatalog`, not code (Core README, Material Layer). They are still a static catalog in Core until they move into a Registry (ADR 0008). The cell renderer draws a Material from its `Shades` Ramp and flags, so a Material has no Art Script. A behavior the existing flags and phases cannot express is a change to `ChunkSimulator`, which is a separate, larger change that must keep the chunk update limits.

## 1. Decide

- Name (glossary: a Material), phase (Solid, Liquid, Gas, Energy), how it moves, burns, ages and reacts, how it feels to walk on, and whether it can be Ground. Compare with the rows in `src/Wandcrawl.Core/Materials/MaterialCatalog.cs` and read `Material` for the flags that exist.
- The Ramp follows the art direction in `docs/design/vision.md`: a limited palette, darkest first, dithered between steps and never blended into new colors; colored darks, low saturation in large areas.
- A new domain term goes into CONTEXT.md in the same change.

## 2. Data (Core)

1. Append the id to `MaterialId` (`src/Wandcrawl.Core/Materials/MaterialId.cs`). Append, never insert: it is the byte stored in every Cell.
2. Add the row to `MaterialCatalog.All`: `new(MaterialId.X, MaterialPhase.Liquid, Ramp.Of(0x..., ...)) { MovePercent = ..., ... }`.
3. Add each Reaction as a `ReactionRule` in `MaterialCatalog.Reactions`, keyed on the side that updates (fire, spark): `new(active, other, activeBecomes, otherBecomes, percent)`. One rule per pair.
4. If it is not open ground to walk on, add a `Footing` row to `FootingCatalog` (`src/Wandcrawl.Core/Movement/Footing.cs`): slowing or impassable.
5. If a Structure lays it, set it in that Structure Script (`src/Wandcrawl.Core/Generation/`). If it makes a sound when it reacts, map the Reaction to a `SoundCue` in `SoundCues` (Core Audio).

## 3. Test

- `MaterialCatalogTests` covers ids, lifetimes, move chances and rule uniqueness automatically. Update `The_slice_materials_are_all_present` to include it.
- Add one test per behavior and per Reaction to `tests/Wandcrawl.Tests/Core/Materials/MaterialRuleTests.cs` on a hand-made layer from `Layers.Create` or `Layers.Flat`, like `Water_meeting_fire_makes_steam_and_puts_it_out`: it flows, burns, ages out or reacts as intended, and conserves what it should.
- For a Footing, add a case to `WizardSystemTests` (as `Footing_slows_the_wizard_in_water`).

## 4. Snapshot

1. `dotnet build`, then render `materials` 600 at 1x and 3x (render skill). The scene is built from the catalog, so the new Material gets its own pen and each new Reaction its own bench automatically. Check its Ramp against the art direction and its neighbors.
2. Render `room` 120 or `crypt` 120 if a Structure lays it.
3. `dotnet test`. The `materials` Golden Snapshot and State Hash change by design; others change only if a Structure uses it. Inspect `artifacts/snapshots/*.diff.png`, approve with `WANDCRAWL_APPROVE=1 dotnet test` and commit the goldens with the reason.

## 5. Commit

`feat: add the <Name> Material`, with goldens and CONTEXT.md in the same commit.
