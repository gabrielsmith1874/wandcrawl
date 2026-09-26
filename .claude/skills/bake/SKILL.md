---
name: bake
description: Bake the Art Scripts and Sound Scripts into the atlas, manifest, sound effects, Stems and Contact Sheet, then review the sheet. Use after changing any Art Script, Palette, Sound Script or SpriteNames, and before playing the game to see new art.
---

# Bake

Art and sound are code (ADR 0001). The bake turns the scripts into build output under `artifacts/bake/`, which is gitignored, never committed and never edited by hand.

## Steps

1. Bake from the repo root, with the Contact Sheet:

   ```sh
   dotnet run --project src/Wandcrawl.Tools -- bake --sheet
   ```

   This writes `artifacts/bake/atlas.png`, `atlas.txt` (the manifest), `sfx/{cue}-{variation}.wav` per Sound Cue variation, `music/{stem}-{variation}.wav` per Stem variation and `contact-sheet.png`. `--seed <n>` changes the seeded variation (default 1, the game's art); `--out <folder>` writes elsewhere.
2. Open `artifacts/bake/contact-sheet.png` with the Read tool. Check each Sprite at 4x and at 1x over both swatches against the art direction in `docs/design/vision.md`: readable silhouette, light from the top left, dark outline, no stray or semi-transparent pixels, hit flashes with the same silhouette, walk frames that differ.
3. See the Sprites in play with the render skill (for example `room` at 120 and `materials` at 600, whose strip shows every Sprite).
4. Run `dotnet test`. `ArtBakeTests` checks that the same seed bakes the same bytes, the manifest holds exactly `SpriteNames.All`, Sprites are opaque or empty, within the palette and non-overlapping, and a stale bake is refused.
5. To change art or sound, edit the script (`src/Wandcrawl.Art/Scripts`, `src/Wandcrawl.Art/Synth/SoundScripts.cs`, `src/Wandcrawl.Art/Synth/MusicScripts.cs`) and bake again. Never touch a file under `artifacts/`; the edit hook blocks it.

## Notes

- `sheet` alone writes only the Contact Sheet: `dotnet run --project src/Wandcrawl.Tools -- sheet --out artifacts/bake/contact-sheet.png`.
- The game loads `artifacts/bake/` and falls back to placeholder Sprites, with a message, when the bake is missing or older than the Art Scripts. Tools and tests never need a bake.
