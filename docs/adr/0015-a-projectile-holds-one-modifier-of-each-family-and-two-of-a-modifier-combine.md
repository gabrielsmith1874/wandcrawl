# A Projectile holds one Modifier of each Family, and two of a Modifier combine

Status: accepted

Amends [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md) and [ADR 0014](0014-a-payload-takes-its-projectiles-modifiers-and-flies-on-through-the-body-it-is-released-on.md). Adds no package and changes no layering.

## Context

ADR 0013 lets a Projectile hold any Modifiers in its Sockets, two of the same included, and names Double Spell as the Modifier that adds a copy. The owner wants Modifiers in the way of Path of Exile's supports: a set of "+" Modifiers (Projectile+, Damage+, Area+, Chain+, Ricochet+, Fork+, Homing+, Explode+, Pierce+, Speed+, Duration+), each with a slightly stronger "++" form made by combining two of it, and never two of one Modifier under one Projectile. The owner also wants Lightning, which chains by default, and a Fireball, which explodes and ignites, so Chains, Pierces, Forks, Homing, a Blast, igniting and Area become what a Projectile carries rather than what one Spell does.

The owner chose, in order: combining by putting one Modifier down on the same Modifier in the Wand Editing Screen; a stronger form that is slightly stronger than one Modifier; no form past "++"; the rule held per Projectile, not per Wand; and the rule covering every Modifier, the Trigger included.

## Decision

- **A Modifier's Family** is its own, or, for a stronger form, the Modifier it is the stronger form of. A Projectile holds at most one Modifier of each Family. A Socket accepts a Modifier only when no other Socket of its place holds that Family; a Spell found skips such a place; a swap that would break the rule changes nothing; a Deck that breaks it is refused.
- **Two of a Modifier combine.** A Modifier put down on the same Modifier in another Socket of the Wand makes that Socket hold the Modifier the two combine into, and empties the Socket it came from. Which Modifier a Modifier combines into, and the Family of a stronger form, are typed data on its definition (ADR 0008), so a Mod adds its own. A stronger form combines into nothing, so combining stops at "++"; one put on another swaps as any Spells do.
- **Stronger forms are excluded from random pools**, so no Pedestal holds one: only combining makes them.
- **Double Spell is renamed Projectile+**, a Modifier of this kind; Damage Plus is renamed Damage+. Neither changes what it does.
- **Hit behavior is data on the Projectile's stats**, hashed with them: Chains, Pierces, Forks, Homing, a Blast radius (at most 24 Cells however grown), whether it ignites, and Area. Modifiers add to them and Projectiles may start with them, so no code asks which Spell it is. Since every Modifier of a place reaches its Payloads (ADR 0014), a Payload carries them too. Presentation follows from the hits: an arc for each Chain and an explosion for each Blast.
- **Through a body.** A Projectile never meets a body it pierced again, and neither do the Forks it splits into. Forks pass through the body they split on as a Payload released on it does (ADR 0014): not again until out of its reach and flying away. Forks carry no Payload and split no more. The bodies pierced are kept with the Projectile and hashed.
- **Two Triggers on one Projectile are no longer possible**, as ADR 0013 and the vision allowed; with ADR 0014 a Payload still takes every other Modifier of its place.

## Considered Options

- **Stacking two of a Modifier under one Projectile** (ADR 0013 as it stands). Rejected by the owner.
- **One of each Family per Wand**, combining a found Modifier into the one in the Wand as it is taken. Rejected by the owner: it leaves no place for the combining gesture and forbids two Projectiles the same support.
- **Exempting the Trigger** so two Payloads stay possible. Rejected by the owner.
- **A stronger form worth exactly two of the Modifier.** Rejected by the owner in favor of slightly stronger than one.
- **Hit behavior as code on each Spell** (a Lightning or Fireball switch). Rejected: ADR 0008 keeps behavior on the definition, and Modifiers must reach it on any Projectile.

## Consequences

- The Wand Editing Screen's put down tries combining before swapping, with the chime of a Spell found.
- `Wand.Fits` checks the Family of the other Sockets of the place; a swap checks it with both slots emptied, so a Modifier moves freely among its own Projectile's Sockets.
- The Pedestal pool grows to 4 Projectiles and 13 Modifiers, so Projectiles lie on Pedestals less often. Weighting the pool is left for later.
- Decks, tests and docs that spelled `double-spell` spell `projectile-plus`. Replays that cast a Modifier, open the Wand Editing Screen, or pass a Floor with a Pedestal diverge: the Spell registry, the Pedestal pool and what a Projectile hashes all changed.
