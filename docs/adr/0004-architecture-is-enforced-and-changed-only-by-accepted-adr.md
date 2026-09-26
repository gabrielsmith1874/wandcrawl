# Architecture is enforced by checks and changes only through an accepted ADR

Status: accepted

Many independent AI agents work on this codebase. Written instructions alone do not stop them drifting, so architectural rules are enforced as blocking CI checks: architecture tests, banned-API analyzers, the format check, the Golden State Hash and Golden Snapshots. Every change lands through a PR that has passed an architecture review and CI, and a human merges it. An agent that needs to break a rule opens a PR with an ADR marked `proposed`, and nothing merges until a human accepts that ADR.

## Consequences

- Adding a dependency, changing the layering or relaxing a banned API counts as an architecture change, and needs an accepted ADR.
- The glossary check (`vocab-check`, over the _Avoid_ terms of CONTEXT.md) starts as a warning so that its allow-list can settle.
- Drift audits are run by hand, not on a schedule.
