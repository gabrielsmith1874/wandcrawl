---
name: audit-drift
description: Run a manual drift audit of the Wandcrawl codebase against its docs (AGENTS.md, ADRs, CONTEXT.md, project READMEs, the vision) and output a report with an issues list. Use when asked to audit drift or check that docs and code still agree. Drift audits are run by hand, never on a schedule (ADR 0004).
---

# Audit drift

Find every place where the code and the docs disagree, or where the code has drifted from a rule. Report; fix nothing unless asked.

## Steps

1. **Baseline.** Note `git rev-parse --short HEAD` and the branch. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` and `dotnet run --project src/Wandcrawl.Tools -- vocab-check`; record the results.
2. **Commands.** Run every command listed in AGENTS.md and in `src/Wandcrawl.Tools/README.md` with its documented flags (outputs under `artifacts/audit/`). Each must exist, accept those flags and do what the text says. Check that `Program.cs` usage lines, the Tools README and AGENTS.md list the same commands, and that the shell options in `src/Wandcrawl.Game/README.md` match `ShellOptions`.
3. **Claude config.** Every agent and skill named in AGENTS.md exists under `.claude/agents` and `.claude/skills`, and each file names only real commands, scenes, files, types and tests. The hooks in `.claude/settings.json` point at scripts that exist.
4. **Layout.** The "Where things go" table in AGENTS.md matches the folders, and each project's allowed dependencies match its csproj and `tests/Wandcrawl.Tests/Architecture`. Every Core folder is in `SimulationFolders` or `PresentationFolders` in `ArchitectureTests` (a test fails otherwise), and each simulation folder really is simulation code, so the float ban covers it.
5. **READMEs.** For each project README: every type, folder, entry point and convention it names exists and holds; every public type of note in the project is mentioned where the README claims to list them.
6. **Glossary.** Every term in CONTEXT.md is used as defined. Grep code, docs and commit messages since the last audit (`git log`) for _Avoid_ terms and for domain words that are not in the glossary. Entries in `tools/vocab-check/allowlist.txt` still match code and still have a reason.
7. **ADRs.** For each ADR, check its consequences still hold in code (for example ADR 0002: banned symbols applied to Core and Art, no floating point in simulation code, `FixedOrderScheduler` for parallel work, the determinism tests; ADR 0003: nothing gameplay-relevant in `GpuPost`; ADR 0008: no static field holding content). Check that code comments cite the right ADR numbers. List ADRs still `proposed` that code already depends on.
8. **Vision.** Compare the vision's MVP scope with what exists, and the performance budget of ADR 0007 with `dotnet run -c Release --project src/Wandcrawl.Tools -- bench` (and `-- bench --scene room`, `-- bench --scene floor`).
9. **Committed files.** `git ls-files` holds no baked output (PNG, WAV, atlas manifests) outside `tests/Snapshots/Golden`, and every golden belongs to a test in `GoldenTests`.

## Output

Write the report to `artifacts/audit/drift-<yyyy-mm-dd>.md` (gitignored) and give it in your reply:

- **Summary:** commit, date, build, test, format and vocab-check results, bench numbers.
- **Issues:** a numbered list, most severe first. Each: `file:line` (or command), which doc says what, what the code does, severity (**blocking** if it breaks an invariant or makes a documented command wrong; **drift** if docs and code disagree; **nit**), and the suggested fix (change the code, or change the doc). Phrase each so it can be filed as an issue as is.
- **Clean:** the areas checked that had no drift.

Do not open GitHub issues or push anything; the owner files them.
