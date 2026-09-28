# Wandcrawl

A room-based pixel-art dungeon crawler built on Noita's wand system. You aim, you cast, and your Wand's Spells decide what comes out, while the Room's Materials burn, flood and boil around the result. All art and sound are generated from code.

Status: the MVP is built and in the owner's QA. The game plays generated Floors of Rooms: the Wizard casts a Wand built by Noita's rules, finds Spells on Pedestals, edits its Wand between fights and battles enemies through Rooms that lock until cleared, down Floor 1, into the Ember Depths of Floor 2, the Rime Hollows of Floor 3, the Sunken Tombs of Floor 4, the Storm Foundry of Floor 5 and the Blight Gardens of Floor 6, each with Rooms and enemies of its own, until a Game Over or a Victory starts the next run.

- Design: [docs/design/vision.md](docs/design/vision.md)
- Glossary: [CONTEXT.md](CONTEXT.md)
- Decisions: [docs/adr](docs/adr)
- Contributor and agent rules: [AGENTS.md](AGENTS.md)

## Requirements

- .NET 10 SDK
- Windows, Linux or macOS with OpenGL (MonoGame DesktopGL)

## Run

```sh
dotnet build
dotnet test
dotnet run --project src/Wandcrawl.Tools -- bake              # art and sound; again after any art or sound change
dotnet run -c Release --project src/Wandcrawl.Game             # play; always Release, Debug is several times slower
```

On Windows, `play.bat` bakes and then plays (arguments go to the game, as `play --mute`). Without a bake the game draws placeholder Sprites and plays nothing. Baked output goes to `artifacts/` and is never committed.

Shell options: `--scene <name>` (default `prologue`), `--seed <n>` (default 1), `--mute`, `--no-post`, `--smoke-ticks <frames>` with `--screenshot <png>` (an unattended check that exits 0). F2 flips the post in play. Settings are kept in `settings.json` in `%APPDATA%\Wandcrawl` (the app-data folder elsewhere).

## How to QA

- **Replays.** On exit the game writes `artifacts/replays/latest.log`; `dotnet run --project src/Wandcrawl.Tools -- replay --log artifacts/replays/latest.log --out artifacts/render/replay.png [--tick <n>]` renders any tick of it. Attach it to a bug report.
- **Renders** go to `artifacts/render/` (`render`, `replay`, a smoke `--screenshot`).
- **Bench** output goes to `artifacts/bench/`: `dotnet run -c Release --project src/Wandcrawl.Tools -- bench`; exit 1 means over budget. Bench on an idle machine.
- **Bake** output (atlas, Contact Sheet, sounds) goes to `artifacts/bake/`; `sheet` writes the Contact Sheet.
- Golden Snapshot mismatches write `{name}.received.png` and `{name}.diff.png` to `artifacts/snapshots/`.
