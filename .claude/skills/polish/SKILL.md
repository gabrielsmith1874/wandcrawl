---
name: polish
description: Run a polish loop on how the game looks and plays by rendering the scenes, having the art-reviewer and feel-reviewer critique them in parallel, fixing the top findings, re-rendering and repeating. Use when asked to polish, improve the look or feel, or before calling visual or gameplay work finished.
---

# Polish

A loop of evidence, critique and small fixes. Each round ends with fresh renders, so every claim is checked against pixels.

## Steps

1. **Scope.** Note what is being polished (a scene, a Sprite group, a system) and the scenes that show it. Default set: `floor` 120, `room` 120 and 600, `materials` 600, `crypt` 120, a replay of the Wizard walking and casting in the Room (render skill, step 3), and a fight frame from `floor --seed 1 --room 4 --mode fight` (Tools README).
2. **Render.** With the render skill, write each scene at 1x and 3x plus a State Dump under `artifacts/polish/round-<n>/`. Bake with `--sheet` (bake skill) when Sprites are in scope. Look at every image yourself first.
3. **Critique in parallel.** In one message, start both reviewers as subagents:
   - `art-reviewer`: give it the image paths and the Contact Sheet, and ask for a crop-by-crop critique against the art direction in `docs/design/vision.md`.
   - `feel-reviewer`: give it the scenes, seeds, ticks, Input Logs and dump paths, and ask for responsiveness, feedback and readability findings.
4. **Choose.** Merge both reports. Take the top three findings by impact that are in scope and fit a small change. Drop any that would break an invariant (ADR 0001 to 0003) or need an architecture change; list those as deferred instead.
5. **Fix.** Change the Art Script, Palette or Material Ramp, renderer rule or catalog data. Keep each fix small and determinism-safe. Run `dotnet build`.
6. **Re-render** into `artifacts/polish/round-<n+1>/` and compare with the previous round side by side. Keep a fix only if the image is clearly better; revert it otherwise.
7. **Repeat** steps 3 to 6 until the reviewers report no high-impact finding or three rounds have run.
8. **Close.** Run `dotnet test`. Golden Snapshots that changed on purpose: inspect `artifacts/snapshots/*.diff.png`, approve with `WANDCRAWL_APPROVE=1 dotnet test`, and commit the goldens saying why. Report what changed per round, with before and after image paths, and what was deferred.

## Rules

- Never edit a baked file or a golden by hand.
- Do not tune one scene at the cost of another; check the whole default set every round.
- Gameplay tuning goes into catalog rows and options, not special cases. Balance is deferred to owner QA (vision.md); do not spend rounds on it.
