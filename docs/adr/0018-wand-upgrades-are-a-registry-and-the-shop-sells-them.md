# Wand Upgrades are a Registry, and the Shop sells them

Status: proposed

Amends [ADR 0008](0008-content-is-typed-data-in-open-registries-and-mods-register-namespaced-content.md) and [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md). Adds no package and changes no layering.

## Context

The Wand Stats of the starting Wand never change during a run, so nothing answers a Wand that runs out of Mana or out of Sockets (see [ADR 0017](0017-spells-have-a-rank-and-two-of-equal-rank-combine-into-the-next.md)). The owner chose Wand Upgrades sold in the Shop and given where a Boss falls.

## Decision

- **A Wand Upgrade is content**: a name, a description and what it does to the Wand Stats (a function from Wand Stats to Wand Stats, and whether it still applies), registered in a new Registry, `Content.WandUpgrades`, by the base game's Mod like any other content (ADR 0008), so a Mod adds its own. The base game registers more Mana, faster Mana Charge Speed, a shorter Recharge Time, one more Socket (up to 4), one more place of Capacity (up to 8, a staff of the Wand Editing Screen) and one more Spell per Cast (up to 3).
- **The Shop sells one Wand Upgrade**, beside its two Spells and its Heart, drawn from those that still apply to the Wand from the Floor's stream of Wares.
- **A Boss's fall lays a Wand Upgrade** free on the Boss Room's floor, as a Ware with no Price.
- **The Wand takes a new Wand Stats whole** (`Wand.Upgrade`): its slots are laid out again for the new Capacity, every Spell and Rank kept in its place, and the Deck refilled.

## Considered Options

- **A closed enum of upgrades switched over in the Shop.** Rejected: ADR 0008 keeps behavior on definitions, and a Mod could add none.
- **Upgrades as Spells.** Rejected: a Spell sits in a slot of the Wand; an upgrade changes the Wand itself and takes no slot.

## Consequences

- `Content.Registries` gains `WandUpgrades`, and the Registry list in AGENTS.md with it.
- The Wand's Wand Stats are simulation state that changes during a run, hashed as before.
- A Ware may give a Wand Upgrade, and one with no Price is drawn with the word FREE.
