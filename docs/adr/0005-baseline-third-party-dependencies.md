# Baseline third-party dependencies

Status: accepted

The solution starts with a fixed set of packages, pinned centrally in `Directory.Packages.props`. The architecture tests hold the same list per project, so any addition fails CI until an ADR accepts it.

| Package | Version | Used by | Why |
|---|---|---|---|
| `Arch` | 2.1.0 | Core | ECS for Entities. |
| `MonoGame.Framework.DesktopGL` | 3.8.5.1 | Game | Window, input, audio and GPU upload. |
| `StbImageSharp` | 2.30.16 | Art | Headless PNG decode for bakes, renders and snapshot tests. Public domain, pure C#, no native code. |
| `StbImageWriteSharp` | 1.16.7 | Art | Headless PNG encode, as above. |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | 5.6.0 | Core, Art (build only) | Enforces the determinism bans in `BannedSymbols.txt` ([ADR 0002](0002-strict-determinism.md)). |
| `xunit.v3` | 4.0.1 | Tests | Test framework, run on Microsoft.Testing.Platform (`global.json`). |
| `NetArchTest.Rules` | 1.3.2 | Tests | Type-level dependency checks for the layering rules. |

## Considered Options

- **SixLabors.ImageSharp for PNG:** rejected. Its split license requires a paid license for commercial use above a revenue threshold, and a Steam release is the target. Only RGBA8 PNG in and out is needed.
- **A hand-written PNG codec in Core:** rejected for now. Fewer dependencies, but more code to own for no gain; the Stb packages are small and stable.
- **ArchUnitNET:** rejected. NetArchTest covers the rules we have with a smaller API.

## Consequences

- PNG IO lives in Art, so Tools and Tests reach it through Art, and Core stays free of image libraries.
- `NetArchTest.Rules` has had no release since 2021. If it breaks on a future .NET, the type-level checks can be replaced with reflection over referenced assemblies.
- `Arch` is also pinned for determinism: an upgrade is a State Hash change (ADR 0002).
